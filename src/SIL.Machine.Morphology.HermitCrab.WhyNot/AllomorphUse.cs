using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SIL.Machine.Morphology.HermitCrab.WhyNot;

/// <summary>
/// Counts, per allomorph, how many words use it. A word uses the allomorphs of each of its successful parses.
/// A word with no parse uses the allomorph that a DisjunctiveAllomorph failure names as the blocker and the
/// allomorph whose Environments rejected it, because deleting either changes that word's verdict. Merely
/// visiting an allomorph during lexical lookup is not a use.
/// </summary>
public class AllomorphUse
{
    public const string SchemaName = "allomorph-use.v1";

    private readonly CapturingTraceManager _trace = new CapturingTraceManager();
    private readonly Morpher _morpher;
    private readonly GrammarIds _ids;
    private readonly Dictionary<(string Morpheme, string Allomorph), int> _parsed = new();
    private readonly Dictionary<(string Morpheme, string Allomorph), int> _blocked = new();
    private int _words;

    public AllomorphUse(Language language, GrammarIds ids)
    {
        _morpher = new Morpher(_trace, language, 1);
        _ids = ids;
    }

    public void AddWord(string word)
    {
        _trace.Clear();
        List<Word> parses = _morpher.ParseWord(word).ToList();
        _words++;
        var parsedHere = new HashSet<(string, string)>();
        var blockedHere = new HashSet<(string, string)>();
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
                    blockedHere.Add(Key(failed.Allomorph));
            }
        }
        foreach ((string, string) key in parsedHere)
            _parsed[key] = _parsed.GetValueOrDefault(key) + 1;
        foreach ((string, string) key in blockedHere)
            _blocked[key] = _blocked.GetValueOrDefault(key) + 1;
    }

    private (string, string) Key(Allomorph a)
    {
        string morpheme = MorphemeIds.Of(a.Morpheme);
        return (morpheme, _ids.AllomorphId(morpheme, a.Index));
    }

    /// <summary>
    /// The allomorph-use.v1 document: every mapped allomorph in grammar-id order with its counts, then the
    /// morphemes that could not be mapped. Output depends only on the grammar and the word list.
    /// </summary>
    public string ToJson(bool indented = true)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = indented }))
        {
            w.WriteStartObject();
            w.WriteString("schema", SchemaName);
            w.WriteNumber("words", _words);
            w.WriteStartArray("allomorphs");
            var unused = new List<(string, string)>();
            foreach (KeyValuePair<string, IReadOnlyList<string>> morpheme in _ids.MappedMorphemes())
            {
                foreach (string allomorph in morpheme.Value.OrderBy(a => a, StringComparer.Ordinal))
                {
                    int parsed = _parsed.GetValueOrDefault((morpheme.Key, allomorph));
                    int blocked = _blocked.GetValueOrDefault((morpheme.Key, allomorph));
                    w.WriteStartObject();
                    w.WriteString("morpheme", morpheme.Key);
                    w.WriteString("allomorph", allomorph);
                    w.WriteNumber("parsed_words", parsed);
                    w.WriteNumber("blocking_words", blocked);
                    w.WriteBoolean("used", parsed + blocked > 0);
                    w.WriteEndObject();
                    if (parsed + blocked == 0)
                        unused.Add((morpheme.Key, allomorph));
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
