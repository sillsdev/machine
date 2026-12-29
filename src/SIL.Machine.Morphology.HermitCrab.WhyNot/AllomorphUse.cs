using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SIL.Machine.Morphology.HermitCrab.WhyNot;

/// <summary>
/// Counts, per allomorph, how many words use it. Allomorphs are keyed by the id of their element in the grammar file,
/// so no MorphemeId is needed. A word uses the allomorphs of each of its successful parses. A word with no parse also
/// uses the allomorph that blocked another one, because the word was blocked by it: the DisjunctiveAllomorph named by a
/// failure, or the sibling root allomorphs whose stem name excludes the failed one. Other failures may remain once a
/// blocker is deleted, as validity stops at the first failing allomorph. An allomorph that a no-parse word failed on is
/// only recorded as rejecting: deleting it leaves the word unparsed, so it is weak evidence and does not count as used.
/// That covers the allomorph a blocker blocked, its Environments, a co-occurrence rule (the owner, and the partners the
/// rule names that the word holds), a bound root standing alone, a required or excluded stem name, required syntactic
/// features, and a lexical lookup whose features do not unify. Failures raised with no allomorph (partial parse,
/// obligatory features, surface form mismatch) are not counted. Blockers are inspected on no-parse words only, so a
/// blocker that merely removes one reading of a word that does parse is not seen. Merely visiting an allomorph during
/// lexical lookup is not a use.
/// </summary>
public class AllomorphUse
{
    public const string SchemaName = "allomorph-use.v1";

    private readonly CapturingTraceManager _trace = new CapturingTraceManager();
    private readonly Morpher _morpher;
    private readonly List<Allomorph> _all;
    private readonly List<XmlLoadWarning> _dropped;
    private readonly bool _guessRoots;
    private readonly Dictionary<string, int> _parsed = new();
    private readonly Dictionary<string, int> _blocked = new();
    private readonly Dictionary<string, int> _rejected = new();
    private readonly List<(string Word, string Error)> _skipped = new();
    private int _words;

    /// <param name="loadWarnings">
    /// The warnings the loader gave for this language, used to list the allomorphs it dropped.
    /// </param>
    public AllomorphUse(
        Language language,
        int maxStemCount = 2,
        bool guessRoots = false,
        IReadOnlyList<XmlLoadWarning> loadWarnings = null
    )
    {
        _guessRoots = guessRoots;
        _morpher = new Morpher(_trace, language, 1) { MaxStemCount = maxStemCount };
        var morphemes = new List<Morpheme>();
        foreach (Stratum stratum in language.Strata)
        {
            morphemes.AddRange(stratum.Entries);
            morphemes.AddRange(stratum.MorphologicalRules.OfType<Morpheme>());
            morphemes.AddRange(stratum.AffixTemplates.SelectMany(t => t.Slots).SelectMany(s => s.Rules));
        }
        _all = morphemes
            .Distinct()
            .SelectMany(m => Enumerable.Range(0, m.AllomorphCount).Select(m.GetAllomorph))
            .ToList();
        // An allomorph can be warned about and still load, so only the ids that are not in the language were dropped.
        var loaded = new HashSet<string>(_all.Where(a => a.XmlId != null).Select(a => a.XmlId));
        _dropped = (loadWarnings ?? Array.Empty<XmlLoadWarning>())
            .Where(w => (w.Kind == "Allomorph" || w.Kind == "AffixProcessAllomorph") && !loaded.Contains(w.Id))
            .GroupBy(w => w.Id)
            .Select(g => g.Last())
            .OrderBy(w => w.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Words that threw while parsing, with the error. Their allomorphs are missing from the counts, so a
    /// consumer must not treat "unused" as authoritative while this is non-empty.
    /// </summary>
    public IReadOnlyList<(string Word, string Error)> Skipped => _skipped;

    /// <summary>
    /// True when "unused" can be trusted: no word was skipped, the loader dropped no allomorph and every allomorph
    /// has a grammar-file id.
    /// </summary>
    public bool Complete => _skipped.Count == 0 && _dropped.Count == 0 && _all.All(a => a.XmlId != null);

    public void AddWord(string word)
    {
        _words++;
        _trace.Clear();
        List<Word> parses;
        try
        {
            parses = _morpher.ParseWord(word, out _, _guessRoots).ToList();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _skipped.Add((word, e.GetType().Name + ": " + e.Message));
            return;
        }
        var parsedHere = new HashSet<string>();
        var blockedHere = new HashSet<string>();
        var rejectedHere = new HashSet<string>();
        if (parses.Count > 0)
        {
            foreach (Allomorph a in parses.SelectMany(w => w.AllomorphsInMorphOrder))
                AddKey(parsedHere, a);
        }
        else
        {
            foreach (FailedEvent failed in _trace.Failures)
            {
                if (failed.Reason == FailureReason.DisjunctiveAllomorph && failed.FailureObject is Allomorph blocker)
                {
                    AddKey(blockedHere, blocker);
                    AddKey(rejectedHere, failed.Allomorph);
                }
                else if (failed.Allomorph != null)
                {
                    AddRejected(rejectedHere, failed);
                    if (failed.Reason == FailureReason.ExcludedStemName && failed.FailureObject is StemName stemName)
                    {
                        // The siblings whose stem name excluded this allomorph block it, as a disjunctive one does.
                        foreach (Allomorph sibling in StemNameBlockers(failed.Allomorph, stemName))
                            AddKey(blockedHere, sibling);
                    }
                }
            }
        }
        foreach (string key in parsedHere)
            _parsed[key] = _parsed.GetValueOrDefault(key) + 1;
        foreach (string key in blockedHere)
            _blocked[key] = _blocked.GetValueOrDefault(key) + 1;
        foreach (string key in rejectedHere)
            _rejected[key] = _rejected.GetValueOrDefault(key) + 1;
    }

    private static IEnumerable<Allomorph> StemNameBlockers(Allomorph blocked, StemName stemName)
    {
        return Enumerable
            .Range(0, blocked.Morpheme.AllomorphCount)
            .Select(blocked.Morpheme.GetAllomorph)
            .OfType<RootAllomorph>()
            .Where(a => a != blocked && a.StemName == stemName);
    }

    // Each reason raised against an allomorph fails that owner. Reasons raised with no allomorph say nothing
    // about one and are not counted.
    private static void AddRejected(HashSet<string> keys, FailedEvent failed)
    {
        switch (failed.Reason)
        {
            case FailureReason.Environments:
            case FailureReason.BoundRoot:
            case FailureReason.RequiredStemName:
            case FailureReason.ExcludedStemName:
            case FailureReason.RequiredSyntacticFeatureStruct:
            case FailureReason.LexicalLookupFeatures:
                AddKey(keys, failed.Allomorph);
                break;
            case FailureReason.AllomorphCoOccurrenceRules:
            case FailureReason.MorphemeCoOccurrenceRules:
                // The owner failed the rule. Partners count only when the word holds them: an absent partner of a
                // Require rule, or a sibling allomorph of a named morpheme, was not reached.
                AddKey(keys, failed.Allomorph);
                (ConstraintType type, _, var partners) = WhyNotAnalyzer.CoOccurrencePartners(failed);
                foreach ((Allomorph named, Morpheme namedMorpheme, IReadOnlyList<Allomorph> inWord) in partners)
                {
                    bool prunedInAnalysis = type == ConstraintType.Exclude && inWord.Count == 0;
                    IEnumerable<Allomorph> reached = prunedInAnalysis
                        ? AnalysisPartners(failed.Word, named, namedMorpheme)
                        : inWord;
                    foreach (Allomorph a in reached)
                        AddKey(keys, a);
                }
                break;
        }
    }

    // An Exclude rule fails only once it reached all partners, but the affix that analysis is trying is not in the
    // word yet. All its allomorphs then count, as calling a reached one unused is worse.
    private static IEnumerable<Allomorph> AnalysisPartners(Word word, Allomorph named, Morpheme namedMorpheme)
    {
        if (named != null)
            return new[] { named };
        List<Allomorph> unapplied = word.UnappliedAllomorphs.Where(a => a?.Morpheme == namedMorpheme).ToList();
        return unapplied.Count > 0
            ? unapplied
            : Enumerable.Range(0, namedMorpheme.AllomorphCount).Select(namedMorpheme.GetAllomorph);
    }

    // An allomorph with no grammar-file id cannot be reported; it is listed under "unmapped" when it is part of
    // the language, and otherwise ignored.
    private static void AddKey(HashSet<string> keys, Allomorph a)
    {
        if (a.XmlId != null)
            keys.Add(a.XmlId);
    }

    /// <summary>
    /// The allomorph-use.v1 document: every mapped allomorph in grammar-id order with its counts, the unused and
    /// rejected-only lists, skipped words, the allomorphs that have no grammar-file id, then those the loader dropped.
    /// Output depends only on the grammar and the word list.
    /// </summary>
    public string ToJson(bool indented = true)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = indented, NewLine = "\n" }))
        {
            w.WriteStartObject();
            w.WriteString("schema", SchemaName);
            w.WriteNumber("words", _words);
            w.WriteStartArray("allomorphs");
            var unused = new List<Allomorph>();
            var rejectedOnly = new List<Allomorph>();
            var unmapped = new List<Allomorph>();
            foreach (Allomorph a in _all.Where(a => a.XmlId != null).OrderBy(a => a.XmlId, StringComparer.Ordinal))
            {
                int parsed = _parsed.GetValueOrDefault(a.XmlId);
                int blocked = _blocked.GetValueOrDefault(a.XmlId);
                int rejected = _rejected.GetValueOrDefault(a.XmlId);
                w.WriteStartObject();
                w.WriteString("allomorph", a.XmlId);
                WriteMorpheme(w, a);
                w.WriteNumber("parsed_words", parsed);
                w.WriteNumber("blocking_words", blocked);
                w.WriteNumber("rejecting_words", rejected);
                w.WriteBoolean("used", parsed + blocked > 0);
                w.WriteEndObject();
                if (parsed + blocked == 0)
                    (rejected > 0 ? rejectedOnly : unused).Add(a);
            }
            unmapped.AddRange(_all.Where(a => a.XmlId == null));
            w.WriteEndArray();
            WriteList(w, "unused", unused);
            WriteList(w, "rejected_only", rejectedOnly);
            w.WriteStartArray("skipped");
            foreach ((string word, string error) in _skipped)
            {
                w.WriteStartObject();
                w.WriteString("word", word);
                w.WriteString("error", error);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("unmapped");
            foreach (Allomorph a in unmapped)
            {
                w.WriteStartObject();
                WriteMorpheme(w, a);
                w.WriteNumber("index", a.Index);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("dropped");
            foreach (XmlLoadWarning warning in _dropped)
            {
                w.WriteStartObject();
                w.WriteString("allomorph", warning.Id);
                w.WriteString("reason", warning.Reason);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return new UTF8Encoding(false).GetString(stream.ToArray());
    }

    // MorphemeId is optional in a grammar; the morpheme is named only when it has one.
    private static void WriteMorpheme(Utf8JsonWriter w, Allomorph a)
    {
        if (a.Morpheme.Id != null)
            w.WriteString("morpheme", a.Morpheme.Id);
    }

    private static void WriteList(Utf8JsonWriter w, string name, List<Allomorph> list)
    {
        w.WriteStartArray(name);
        foreach (Allomorph a in list)
        {
            w.WriteStartObject();
            w.WriteString("allomorph", a.XmlId);
            WriteMorpheme(w, a);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }
}
