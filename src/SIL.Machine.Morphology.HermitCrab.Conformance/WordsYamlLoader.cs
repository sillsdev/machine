using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace SIL.Machine.Morphology.HermitCrab.Conformance;

/// <summary>
/// Strict parser for a fixture's <c>words.yaml</c>: enforces a fixed key vocabulary (unknown keys
/// are hard errors) and a plain YAML 1.2 subset only -- no anchors, aliases, merge keys, or custom
/// tags.
/// </summary>
public static class WordsYamlLoader
{
    // The complete, fixed key vocabulary at each of the three mapping levels. Anything else
    // encountered is a hard parse error -- this is the mechanism behind "unknown keys are errors".
    private static readonly HashSet<string> FrontMatterKeys = new(StringComparer.Ordinal)
    {
        "language",
        "inspired_by",
        "sources",
        "requires",
        "budget_ms",
        "expect_crash",
        "fieldworks_producible_notes",
        "morpher",
        "words",
        "generated_no_parse",
        "variants",
    };

    private static readonly HashSet<string> GeneratedNoParseKeys = new(StringComparer.Ordinal)
    {
        "alphabet",
        "min_length",
        "max_length",
        "note",
        "exercises",
    };

    // The suite's limit on the words one generated_no_parse rule may span.
    private const long MaxGeneratedSpace = 100_000;

    // The morpher: block's keys are FieldWorks <ParserParameters><HC> element names (HCParser.LoadParser),
    // limited to the settings whose only effect is which analyses a parse returns.
    private static readonly HashSet<string> MorpherKeys = new(StringComparer.Ordinal)
    {
        "DelReapps",
        "MaxRoots",
        "MergeAnalyses",
        "MakePartialsFinal",
        "GuessRoots",
    };
    private static readonly HashSet<string> WordKeys = new(StringComparer.Ordinal)
    {
        "word",
        "note",
        "provenance",
        "expect_fail",
        "expect_skip",
        "blocked_by",
        "neutralizes",
        "exercises",
        "parses",
        "claims",
    };
    private static readonly HashSet<string> ParseKeys = new(StringComparer.Ordinal)
    {
        "signature",
        "gloss",
        "guess",
        "rules",
        "exercises",
    };
    private static readonly HashSet<string> ClaimKeys = new(StringComparer.Ordinal)
    {
        "cell",
        "severing",
        "before",
        "after",
        "distinct_from",
        "proof",
    };

    public static WordsYaml Load(string path)
    {
        string text = File.ReadAllText(path);
        try
        {
            RejectNonPlainConstructs(text, path);

            var yamlStream = new YamlStream();
            using (var reader = new StringReader(text))
                yamlStream.Load(reader);

            if (yamlStream.Documents.Count != 1)
                throw new WordsYamlException(path, "expected exactly one YAML document");

            if (yamlStream.Documents[0].RootNode is not YamlMappingNode root)
                throw new WordsYamlException(path, "top-level YAML node must be a mapping");

            return ParseFrontMatter(root, path);
        }
        catch (YamlException ex)
        {
            throw new WordsYamlException(path, $"YAML syntax error at {ex.Start}-{ex.End}: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Scans the raw parser event stream (not the composed node tree -- by the time
    /// <see cref="YamlStream"/> composes a tree, an alias has already been resolved into a shared
    /// node reference and is no longer visible as such) for anchors, aliases, and non-core tags,
    /// which words.yaml forbids along with merge keys and custom tags. Merge keys ("&lt;&lt;")
    /// are a mapping-key convention layered on plain scalars, not a distinct event type, so those
    /// are rejected in <see cref="RequireMapping"/> instead, where key strings are actually read.
    /// </summary>
    private static void RejectNonPlainConstructs(string text, string path)
    {
        var parser = new Parser(new StringReader(text));
        while (parser.MoveNext())
        {
            ParsingEvent evt = parser.Current;
            if (evt is AnchorAlias)
                throw new WordsYamlException(path, "YAML aliases (*name) are not allowed in words.yaml");

            if (evt is NodeEvent nodeEvent)
            {
                if (!nodeEvent.Anchor.IsEmpty)
                    throw new WordsYamlException(path, "YAML anchors (&name) are not allowed in words.yaml");
                if (
                    !nodeEvent.Tag.IsEmpty
                    && !nodeEvent.Tag.Value.StartsWith("tag:yaml.org,2002:", StringComparison.Ordinal)
                )
                {
                    throw new WordsYamlException(
                        path,
                        $"custom YAML tag '{nodeEvent.Tag.Value}' is not allowed in words.yaml"
                    );
                }
            }
        }
    }

    private static WordsYaml ParseFrontMatter(YamlMappingNode root, string path)
    {
        var doc = new WordsYaml();
        Dictionary<string, YamlNode> map = RequireMapping(root, FrontMatterKeys, path, "front matter");

        doc.Language = RequireScalar(map, "language", path, "front matter");
        AppendScalarList(map, "inspired_by", doc.InspiredBy, path, "front matter");
        AppendScalarList(map, "sources", doc.Sources, path, "front matter");
        AppendScalarList(map, "requires", doc.Requires, path, "front matter");
        if (map.TryGetValue("budget_ms", out YamlNode budgetNode))
        {
            string budget = RequireScalarNode(budgetNode, path, "front matter.budget_ms");
            if (!long.TryParse(budget, NumberStyles.None, CultureInfo.InvariantCulture, out long budgetMs))
            {
                throw new WordsYamlException(
                    path,
                    $"front matter.budget_ms: expected a whole number of milliseconds, got '{budget}'"
                );
            }
            doc.BudgetMs = budgetMs;
        }
        if (map.TryGetValue("expect_crash", out YamlNode crashNode))
            doc.ExpectCrash = ParseBool(RequireScalarNode(crashNode, path, "front matter.expect_crash"), path);
        if (map.TryGetValue("fieldworks_producible_notes", out YamlNode fwNotesNode))
        {
            doc.FieldworksProducibleNotes = RequireScalarNode(
                fwNotesNode,
                path,
                "front matter.fieldworks_producible_notes"
            );
        }
        if (map.TryGetValue("morpher", out YamlNode morpherNode))
            ParseMorpher(morpherNode, doc.Morpher, path);

        if (!map.TryGetValue("words", out YamlNode wordsNode) || wordsNode is not YamlSequenceNode wordsSeq)
            throw new WordsYamlException(path, "front matter must have a 'words' sequence");
        if (wordsSeq.Children.Count == 0)
            throw new WordsYamlException(path, "'words' must contain at least one word entry");

        foreach (YamlNode wordNode in wordsSeq.Children)
            doc.Words.Add(ParseWord(wordNode, path));

        if (map.TryGetValue("generated_no_parse", out YamlNode generatedNode))
        {
            // A variant must repeat the default word list, and the suite does not say whether that list includes the
            // generated words, so the combination is refused rather than guessed.
            if (map.ContainsKey("variants"))
                throw new WordsYamlException(path, "front matter: generated_no_parse cannot be combined with variants");
            ExpandGeneratedNoParse(generatedNode, doc, path);
        }

        if (map.TryGetValue("variants", out YamlNode variantsNode))
            ParseVariants(variantsNode, doc, path);

        bool requiresSettings = !doc.Morpher.IsEmpty || doc.Variants.Count > 0;
        if (doc.Requires.Contains(MorpherSettings.Capability) != requiresSettings)
        {
            throw new WordsYamlException(
                path,
                $"front matter: requires must {(requiresSettings ? "contain" : "not contain")} '{MorpherSettings.Capability}' "
                    + "when a run declares morpher settings"
            );
        }

        return doc;
    }

    /// <summary>
    /// Appends the no-parse words a <c>generated_no_parse</c> rule list expands to, the same multiset the suite's
    /// own expansion produces: rules in file order, lengths ascending, the alphabet's order within a length with
    /// its first entry varying slowest. A word already listed, or produced
    /// by an earlier rule, is skipped. Every generated word is an <c>expect_fail</c> word carrying the rule's note.
    /// </summary>
    private static void ExpandGeneratedNoParse(YamlNode node, WordsYaml doc, string path)
    {
        if (node is not YamlSequenceNode rules || rules.Children.Count == 0)
            throw new WordsYamlException(path, "front matter.generated_no_parse: expected a non-empty sequence");
        var seen = new HashSet<string>(doc.Words.Select(w => w.Word), StringComparer.Ordinal);
        foreach (YamlNode ruleNode in rules.Children)
        {
            if (ruleNode is not YamlMappingNode ruleMap)
                throw new WordsYamlException(path, "each 'generated_no_parse' entry must be a mapping");
            Dictionary<string, YamlNode> fields = RequireMapping(
                ruleMap,
                GeneratedNoParseKeys,
                path,
                "generated_no_parse rule"
            );
            var alphabet = new List<string>();
            AppendScalarList(fields, "alphabet", alphabet, path, "generated_no_parse rule");
            if (
                alphabet.Count == 0
                || alphabet.Any(a => a.Length == 0)
                || alphabet.Distinct().Count() != alphabet.Count
            )
            {
                throw new WordsYamlException(
                    path,
                    "generated_no_parse rule: 'alphabet' must be a non-empty list of distinct non-empty strings"
                );
            }
            int minLength = fields.TryGetValue("min_length", out YamlNode minNode)
                ? ParseCount(minNode, 1, path, "generated_no_parse rule.min_length")
                : 1;
            if (!fields.TryGetValue("max_length", out YamlNode maxNode))
                throw new WordsYamlException(path, "generated_no_parse rule: missing required key 'max_length'");
            int maxLength = ParseCount(maxNode, 1, path, "generated_no_parse rule.max_length");
            if (minLength > maxLength)
                throw new WordsYamlException(path, "generated_no_parse rule: min_length exceeds max_length");
            string note = RequireScalar(fields, "note", path, "generated_no_parse rule");
            var exercises = new List<string>();
            AppendScalarList(fields, "exercises", exercises, path, "generated_no_parse rule");

            // Exact integer arithmetic with an early exit: a power above the limit means the rule reaches at least that
            // many words by length minLength at the latest, so it is refused before anything can overflow.
            long space = 0;
            long power = 1;
            for (int length = 1; length <= maxLength; length++)
            {
                power *= alphabet.Count;
                if (power > MaxGeneratedSpace)
                {
                    throw new WordsYamlException(
                        path,
                        $"generated_no_parse rule spans more than {MaxGeneratedSpace} words"
                    );
                }
                if (length >= minLength)
                {
                    space += power;
                }
                if (space > MaxGeneratedSpace)
                {
                    throw new WordsYamlException(
                        path,
                        $"generated_no_parse rule spans more than {MaxGeneratedSpace} words"
                    );
                }
            }

            for (int length = minLength; length <= maxLength; length++)
            {
                var index = new int[length];
                while (true)
                {
                    string text = string.Concat(index.Select(i => alphabet[i]));
                    if (seen.Add(text))
                    {
                        var entry = new WordEntry
                        {
                            Word = text,
                            Note = note,
                            ExpectFail = true,
                        };
                        entry.Exercises.AddRange(exercises);
                        doc.Words.Add(entry);
                    }
                    int place = length - 1;
                    while (place >= 0 && ++index[place] == alphabet.Count)
                        index[place--] = 0;
                    if (place < 0)
                        break;
                }
            }
        }
    }

    private static void ParseVariants(YamlNode node, WordsYaml doc, string path)
    {
        if (node is not YamlSequenceNode variants)
            throw new WordsYamlException(path, "front matter.variants: expected a sequence");
        if (variants.Children.Count == 0)
            throw new WordsYamlException(path, "front matter.variants: expected at least one named run");
        var names = new HashSet<string>(StringComparer.Ordinal) { "default" };
        foreach (YamlNode variantNode in variants.Children)
        {
            if (variantNode is not YamlMappingNode variantMap)
                throw new WordsYamlException(path, "each 'variants' entry must be a mapping");
            Dictionary<string, YamlNode> fields = RequireMapping(
                variantMap,
                new HashSet<string>(StringComparer.Ordinal) { "name", "morpher", "words" },
                path,
                "variant"
            );
            string name = RequireScalar(fields, "name", path, "variant");
            if (name.Any(c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')))
                throw new WordsYamlException(path, $"variant name '{name}' must match [a-z0-9-]+");
            if (!names.Add(name))
                throw new WordsYamlException(path, $"duplicate variant name '{name}' (default is reserved)");
            if (!fields.TryGetValue("morpher", out YamlNode morpherNode))
                throw new WordsYamlException(path, $"variant '{name}': missing required key 'morpher'");
            var settings = new MorpherSettings();
            ParseMorpher(morpherNode, settings, path);
            if (
                !fields.TryGetValue("words", out YamlNode wordListNode) || wordListNode is not YamlSequenceNode wordList
            )
            {
                throw new WordsYamlException(path, $"variant '{name}': expected a 'words' sequence");
            }
            List<WordEntry> words = wordList.Children.Select(word => ParseWord(word, path)).ToList();
            if (
                words.Count != doc.Words.Count
                || !words.Select(w => w.Word).SequenceEqual(doc.Words.Select(w => w.Word), StringComparer.Ordinal)
            )
            {
                throw new WordsYamlException(
                    path,
                    $"variant '{name}': words must contain exactly the default word list in the same order"
                );
            }
            foreach (WordEntry word in words)
            {
                if (
                    word.BlockedBy.Count > 0
                    || word.Neutralizes.Count > 0
                    || word.Exercises.Count > 0
                    || word.Claims.Count > 0
                    || word.Parses.Any(p => p.Exercises.Count > 0)
                )
                {
                    throw new WordsYamlException(
                        path,
                        $"variant '{name}', word '{word.Word}': coverage metadata is default-only"
                    );
                }
            }
            doc.Variants.Add(new WordRun(name, settings, words));
        }
    }

    /// <summary>
    /// Reads the <c>morpher:</c> mapping into <paramref name="settings"/>. An empty block, an unknown key,
    /// a non-integer or out-of-range count, or a non-boolean flag is an error: a setting the harness
    /// cannot apply must not silently fall back to the default it was meant to override.
    /// </summary>
    private static void ParseMorpher(YamlNode node, MorpherSettings settings, string path)
    {
        if (node is not YamlMappingNode mapNode)
            throw new WordsYamlException(path, "front matter.morpher: expected a mapping");
        Dictionary<string, YamlNode> map = RequireMapping(mapNode, MorpherKeys, path, "front matter.morpher");
        if (map.Count == 0)
        {
            throw new WordsYamlException(
                path,
                "front matter.morpher: an empty block means the defaults; omit it instead"
            );
        }
        if (map.TryGetValue("DelReapps", out YamlNode delReappsNode))
            settings.DelReapps = ParseCount(delReappsNode, 0, path, "front matter.morpher.DelReapps");
        if (map.TryGetValue("MaxRoots", out YamlNode maxRootsNode))
            settings.MaxRoots = ParseCount(maxRootsNode, 1, path, "front matter.morpher.MaxRoots");
        if (map.TryGetValue("MergeAnalyses", out YamlNode mergeNode))
        {
            settings.MergeAnalyses = ParseBool(
                RequireScalarNode(mergeNode, path, "front matter.morpher.MergeAnalyses"),
                path
            );
        }
        if (map.TryGetValue("MakePartialsFinal", out YamlNode partialsNode))
        {
            settings.MakePartialsFinal = ParseBool(
                RequireScalarNode(partialsNode, path, "front matter.morpher.MakePartialsFinal"),
                path
            );
        }
        if (map.TryGetValue("GuessRoots", out YamlNode guessRootsNode))
        {
            settings.GuessRoots = ParseBool(
                RequireScalarNode(guessRootsNode, path, "front matter.morpher.GuessRoots"),
                path
            );
        }
    }

    private static int ParseCount(YamlNode node, int minimum, string path, string context)
    {
        string text = RequireScalarNode(node, path, context);
        if (
            !int.TryParse(
                text,
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out int value
            )
            || value < minimum
        )
        {
            throw new WordsYamlException(
                path,
                $"{context}: expected a whole number of at least {minimum}, got '{text}'"
            );
        }
        return value;
    }

    private static WordEntry ParseWord(YamlNode node, string path)
    {
        if (node is not YamlMappingNode mapNode)
            throw new WordsYamlException(path, "each 'words' entry must be a mapping");
        Dictionary<string, YamlNode> map = RequireMapping(mapNode, WordKeys, path, "word");

        var entry = new WordEntry
        {
            Word = RequireScalar(map, "word", path, "word"),
            Note = RequireScalar(map, "note", path, "word"),
        };
        if (map.TryGetValue("provenance", out YamlNode provNode))
            entry.Provenance = RequireScalarNode(provNode, path, $"word '{entry.Word}'.provenance");
        if (map.TryGetValue("expect_fail", out YamlNode failNode))
            entry.ExpectFail = ParseBool(RequireScalarNode(failNode, path, $"word '{entry.Word}'.expect_fail"), path);
        if (map.TryGetValue("expect_skip", out YamlNode skipNode))
            entry.ExpectSkip = ParseBool(RequireScalarNode(skipNode, path, $"word '{entry.Word}'.expect_skip"), path);
        AppendScalarList(map, "blocked_by", entry.BlockedBy, path, $"word '{entry.Word}'");
        AppendScalarList(map, "neutralizes", entry.Neutralizes, path, $"word '{entry.Word}'");
        AppendScalarList(map, "exercises", entry.Exercises, path, $"word '{entry.Word}'");
        if (map.TryGetValue("claims", out YamlNode claimsNode))
        {
            if (claimsNode is not YamlSequenceNode claimsSeq)
                throw new WordsYamlException(path, $"word '{entry.Word}'.claims: expected a sequence");
            foreach (YamlNode claimNode in claimsSeq.Children)
                entry.Claims.Add(ParseClaim(claimNode, entry.Word, path));
        }

        if (entry.ExpectFail && entry.ExpectSkip)
        {
            throw new WordsYamlException(
                path,
                $"word '{entry.Word}': 'expect_fail' and 'expect_skip' are mutually exclusive "
                    + "(a word is either a genuine zero-parse 'ok' or a SKIPPED InvalidShapeException, not both)"
            );
        }
        if (entry.BlockedBy.Count > 0 && !entry.ExpectFail)
        {
            throw new WordsYamlException(
                path,
                $"word '{entry.Word}': 'blocked_by' is only meaningful on an 'expect_fail' word"
            );
        }

        bool hasParses = map.TryGetValue("parses", out YamlNode parsesNode);
        if (entry.ExpectFail || entry.ExpectSkip)
        {
            if (hasParses)
            {
                throw new WordsYamlException(
                    path,
                    $"word '{entry.Word}': expect_fail/expect_skip words must not have 'parses'"
                );
            }
        }
        else
        {
            if (!hasParses || parsesNode is not YamlSequenceNode parsesSeq || parsesSeq.Children.Count == 0)
            {
                throw new WordsYamlException(
                    path,
                    $"word '{entry.Word}': non-expect_fail words must have at least one entry under 'parses'"
                );
            }
            foreach (YamlNode parseNode in parsesSeq.Children)
                entry.Parses.Add(ParseParse(parseNode, entry.Word, path));
        }

        return entry;
    }

    private static ParseEntry ParseParse(YamlNode node, string word, string path)
    {
        if (node is not YamlMappingNode mapNode)
            throw new WordsYamlException(path, $"word '{word}': each 'parses' entry must be a mapping");
        Dictionary<string, YamlNode> map = RequireMapping(mapNode, ParseKeys, path, $"word '{word}'.parses[]");

        var parse = new ParseEntry { Signature = RequireScalar(map, "signature", path, $"word '{word}'.parses[]") };
        if (map.TryGetValue("gloss", out YamlNode glossNode))
            parse.Gloss = RequireScalarNode(glossNode, path, $"word '{word}'.parses[].gloss");
        if (map.TryGetValue("guess", out YamlNode guessNode))
            parse.Guess = ParseBool(RequireScalarNode(guessNode, path, $"word '{word}'.parses[].guess"), path);
        if (!map.ContainsKey("rules"))
            throw new WordsYamlException(path, $"word '{word}': every parse requires a 'rules' list (may be empty [])");
        AppendScalarList(map, "rules", parse.Rules, path, $"word '{word}'.parses[]");
        AppendScalarList(map, "exercises", parse.Exercises, path, $"word '{word}'.parses[]");

        return parse;
    }

    private static string ParseClaim(YamlNode node, string word, string path)
    {
        if (node is not YamlMappingNode mapNode)
            throw new WordsYamlException(path, $"word '{word}'.claims[]: each entry must be a mapping");
        Dictionary<string, YamlNode> map = RequireMapping(mapNode, ClaimKeys, path, $"word '{word}'.claims[]");
        return RequireScalar(map, "cell", path, $"word '{word}'.claims[]");
    }

    /// <summary>
    /// Reads a mapping node's keys into a dictionary, hard-failing on any key not in
    /// <paramref name="allowedKeys"/> (the "unknown keys are hard errors" rule) and on any
    /// non-scalar key (which would indicate a merge key or other non-plain construct).
    /// </summary>
    private static Dictionary<string, YamlNode> RequireMapping(
        YamlMappingNode node,
        HashSet<string> allowedKeys,
        string path,
        string context
    )
    {
        var map = new Dictionary<string, YamlNode>(StringComparer.Ordinal);
        foreach (KeyValuePair<YamlNode, YamlNode> entry in node.Children)
        {
            if (entry.Key is not YamlScalarNode keyScalar || keyScalar.Value == null)
                throw new WordsYamlException(path, $"{context}: mapping keys must be plain scalars");
            string key = keyScalar.Value;
            if (key == "<<")
                throw new WordsYamlException(path, $"{context}: YAML merge keys ('<<') are not allowed");
            if (!allowedKeys.Contains(key))
            {
                throw new WordsYamlException(
                    path,
                    $"{context}: unknown key '{key}' (allowed: {string.Join(", ", allowedKeys.OrderBy(k => k, StringComparer.Ordinal))})"
                );
            }
            if (map.ContainsKey(key))
                throw new WordsYamlException(path, $"{context}: duplicate key '{key}'");
            map[key] = entry.Value;
        }
        return map;
    }

    private static string RequireScalar(Dictionary<string, YamlNode> map, string key, string path, string context)
    {
        if (!map.TryGetValue(key, out YamlNode node))
            throw new WordsYamlException(path, $"{context}: missing required key '{key}'");
        return RequireScalarNode(node, path, $"{context}.{key}");
    }

    private static string RequireScalarNode(YamlNode node, string path, string context)
    {
        if (node is not YamlScalarNode scalar || scalar.Value == null || scalar.Value.Length == 0)
            throw new WordsYamlException(path, $"{context}: expected a non-empty scalar value");
        return scalar.Value;
    }

    private static void AppendScalarList(
        Dictionary<string, YamlNode> map,
        string key,
        List<string> target,
        string path,
        string context
    )
    {
        if (!map.TryGetValue(key, out YamlNode node))
            return;
        if (node is not YamlSequenceNode seq)
            throw new WordsYamlException(path, $"{context}.{key}: expected a sequence");
        foreach (YamlNode child in seq.Children)
            target.Add(RequireScalarNode(child, path, $"{context}.{key}[]"));
    }

    private static bool ParseBool(string value, string path)
    {
        return value switch
        {
            "true" => true,
            "false" => false,
            _ => throw new WordsYamlException(path, $"expected 'true' or 'false', got '{value}'"),
        };
    }
}

public class WordsYamlException(string path, string message, Exception inner = null)
    : Exception($"{path}: {message}", inner) { }
