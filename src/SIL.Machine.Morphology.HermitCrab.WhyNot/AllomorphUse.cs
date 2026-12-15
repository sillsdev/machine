using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SIL.Machine.Morphology.HermitCrab.WhyNot;

/// <summary>
/// Counts, per allomorph, how many words use it. A word uses the allomorphs of each of its successful parses.
/// A word with no parse also uses the allomorph that a DisjunctiveAllomorph failure names as the blocker, because
/// deleting that blocker lets the word parse. An allomorph whose Environments rejected a no-parse word is only
/// recorded as rejecting: deleting it leaves the word unparsed, so it is weak evidence and does not count as
/// used. Blockers are inspected on no-parse words only, so a blocker that merely removes one reading of a word
/// that does parse is not seen. Merely visiting an allomorph during lexical lookup is not a use.
/// </summary>
public class AllomorphUse
{
    public const string SchemaName = "allomorph-use.v1";

    private readonly CapturingTraceManager _trace = new CapturingTraceManager();
    private readonly Morpher _morpher;
    private readonly GrammarIds _ids;
    private readonly Dictionary<(string Morpheme, string Allomorph), int> _parsed = new();
    private readonly Dictionary<(string Morpheme, string Allomorph), int> _blocked = new();
    private readonly Dictionary<(string Morpheme, string Allomorph), int> _rejected = new();
    private readonly List<(string Word, string Error)> _skipped = new();
    private int _words;

    public AllomorphUse(Language language, GrammarIds ids, int maxStemCount = 2)
    {
        _morpher = new Morpher(_trace, language, 1) { MaxStemCount = maxStemCount };
        _ids = ids;
    }

    /// <summary>
    /// Words that threw while parsing, with the error. Their allomorphs are missing from the counts, so a
    /// consumer must not treat "unused" as authoritative while this is non-empty.
    /// </summary>
    public IReadOnlyList<(string Word, string Error)> Skipped => _skipped;

    /// <summary>
    /// True when "unused" can be trusted: no word was skipped and every entry or rule with allomorphs has a
    /// MorphemeId, so none of the allomorphs went unlisted.
    /// </summary>
    public bool Complete => _skipped.Count == 0 && _ids.NoMorphemeId.Count == 0;

    public void AddWord(string word)
    {
        _words++;
        _trace.Clear();
        List<Word> parses;
        try
        {
            parses = _morpher.ParseWord(word).ToList();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _skipped.Add((word, e.GetType().Name + ": " + e.Message));
            return;
        }
        var parsedHere = new HashSet<(string, string)>();
        var blockedHere = new HashSet<(string, string)>();
        var rejectedHere = new HashSet<(string, string)>();
        if (parses.Count > 0)
        {
            foreach (Allomorph a in parses.SelectMany(w => w.AllomorphsInMorphOrder))
                parsedHere.Add(Key(a));
        }
        else
        {
            foreach (FailedEvent failed in _trace.Failures)
            {
                if (failed.Reason == FailureReason.DisjunctiveAllomorph && failed.FailureObject is Allomorph blocker)
                    blockedHere.Add(Key(blocker));
                else if (failed.Reason == FailureReason.Environments && failed.Allomorph != null)
                    rejectedHere.Add(Key(failed.Allomorph));
            }
        }
        foreach ((string, string) key in parsedHere)
            _parsed[key] = _parsed.GetValueOrDefault(key) + 1;
        foreach ((string, string) key in blockedHere)
            _blocked[key] = _blocked.GetValueOrDefault(key) + 1;
        foreach ((string, string) key in rejectedHere)
            _rejected[key] = _rejected.GetValueOrDefault(key) + 1;
    }

    private (string, string) Key(Allomorph a)
    {
        string morpheme = MorphemeIds.Of(a.Morpheme);
        return (morpheme, _ids.AllomorphId(morpheme, a.Index));
    }

    /// <summary>
    /// The allomorph-use.v1 document: every mapped allomorph in grammar-id order with its counts, the unused and
    /// rejected-only lists, skipped words, entries without a MorphemeId, then the morphemes that could not be mapped.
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
            var unused = new List<(string, string)>();
            var rejectedOnly = new List<(string, string)>();
            foreach (KeyValuePair<string, IReadOnlyList<string>> morpheme in _ids.MappedMorphemes())
            {
                foreach (string allomorph in morpheme.Value.OrderBy(a => a, StringComparer.Ordinal))
                {
                    int parsed = _parsed.GetValueOrDefault((morpheme.Key, allomorph));
                    int blocked = _blocked.GetValueOrDefault((morpheme.Key, allomorph));
                    int rejected = _rejected.GetValueOrDefault((morpheme.Key, allomorph));
                    w.WriteStartObject();
                    w.WriteString("morpheme", morpheme.Key);
                    w.WriteString("allomorph", allomorph);
                    w.WriteNumber("parsed_words", parsed);
                    w.WriteNumber("blocking_words", blocked);
                    w.WriteNumber("rejecting_words", rejected);
                    w.WriteBoolean("used", parsed + blocked > 0);
                    w.WriteEndObject();
                    if (parsed + blocked == 0)
                        (rejected > 0 ? rejectedOnly : unused).Add((morpheme.Key, allomorph));
                }
            }
            w.WriteEndArray();
            w.WriteStartArray("unused");
            foreach ((string morpheme, string allomorph) in unused)
            {
                w.WriteStartObject();
                w.WriteString("morpheme", morpheme);
                w.WriteString("allomorph", allomorph);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("rejected_only");
            foreach ((string morpheme, string allomorph) in rejectedOnly)
            {
                w.WriteStartObject();
                w.WriteString("morpheme", morpheme);
                w.WriteString("allomorph", allomorph);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("skipped");
            foreach ((string word, string error) in _skipped)
            {
                w.WriteStartObject();
                w.WriteString("word", word);
                w.WriteString("error", error);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("no_morpheme_id");
            foreach ((string element, string id, IReadOnlyList<string> allomorphs) in _ids.NoMorphemeId)
            {
                w.WriteStartObject();
                w.WriteString("element", element);
                w.WriteString("id", id);
                w.WriteStartArray("allomorphs");
                foreach (string allomorph in allomorphs)
                    w.WriteStringValue(allomorph);
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("unmapped");
            foreach (KeyValuePair<string, string> morpheme in _ids.UnmappedMorphemes())
            {
                w.WriteStartObject();
                w.WriteString("morpheme", morpheme.Key);
                w.WriteString("reason", morpheme.Value);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return new UTF8Encoding(false).GetString(stream.ToArray());
    }
}
