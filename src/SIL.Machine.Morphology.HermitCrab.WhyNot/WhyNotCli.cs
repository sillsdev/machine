using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SIL.Machine.Morphology.HermitCrab.WhyNot;

public static class WhyNotCli
{
    private const string Usage =
        "Usage: hc-whynot why-not <grammar.xml> <queries.jsonl> <output.jsonl>\n"
        + "  Each query is {\"word\": ..., \"expect\": [{\"morpheme\": ..., \"allomorph\": ...}, ...]}; one whynot.v1\n"
        + "  object is written per query. Exit 0 when the batch ran, 2 for bad arguments, 1 for an unreadable grammar\n"
        + "  or queries file or an unwritable output file.\n"
        + "       hc-whynot <grammar.xml> <word> --expect <morpheme[:allomorph],...>\n"
        + "  Prints one whynot.v1 object for a single word.\n"
        + "       hc-whynot allomorph-use <grammar.xml> <words.txt> <output.json> [--max-roots N] [--guess-roots]\n"
        + "  words.txt holds one word per line; a word listed twice counts twice. Writes one allomorph-use.v1 object\n"
        + "  listing every allomorph by grammar id with parsed_words (words that parse through it), blocking_words\n"
        + "  (no-parse words where it blocks another allomorph: the DisjunctiveAllomorph blocker, or a root allomorph whose\n"
        + "  stem name excludes a sibling; blockers are not looked for on words that parse) and rejecting_words (no-parse\n"
        + "  words it failed on: being blocked, Environments, a co-occurrence rule or a partner of one present in the word,\n"
        + "  bound root, stem name, required syntactic features, lexical lookup features). used = parsed or blocking.\n"
        + "  \"unused\" lists allomorphs with no evidence at all, \"rejected_only\" those with only rejections.\n"
        + "  --max-roots N sets the morpher's MaxStemCount (default 2, as in the conformance run settings); match\n"
        + "  the fixture's setting or compounding allomorphs read as unused. --guess-roots parses with root guessing,\n"
        + "  crediting a lexical-pattern allomorph that guesses a root. Words that throw go in \"skipped\" and\n"
        + "  the exit code is then 3. Allomorphs are keyed by the id of their element in the grammar file, so no\n"
        + "  MorphemeId is needed (\"morpheme\" is printed when present). An allomorph with no such id goes in\n"
        + "  \"unmapped\" and the exit code is 3 too. An allomorph the loader dropped, for example because it refers to a\n"
        + "  skipped segment, goes in \"dropped\" with the reason, also with exit code 3. \"unused\" is not authoritative\n"
        + "  while any of the three is non-empty.";

    public static int Run(string[] args)
    {
        if (args.Length == 1 && (args[0] == "-h" || args[0] == "--help"))
        {
            Console.WriteLine(Usage);
            return 0;
        }
        if (args.Length == 4 && args[0] == "why-not")
            return Batch(args[1], args[2], args[3]);
        if (args.Length >= 4 && args[0] == "allomorph-use")
        {
            int roots = 2;
            bool guess = false;
            for (int i = 4; i < args.Length; i++)
            {
                bool rootsOption =
                    args[i] == "--max-roots"
                    && i + 1 < args.Length
                    && int.TryParse(args[i + 1], out roots)
                    && roots >= 1;
                if (rootsOption)
                {
                    i++;
                }
                else if (args[i] == "--guess-roots")
                {
                    guess = true;
                }
                else
                {
                    Console.Error.WriteLine(Usage);
                    return 2;
                }
            }
            return AllomorphUseReport(args[1], args[2], args[3], roots, guess);
        }
        if (args.Length == 4 && args[2] == "--expect")
            return Single(args[0], args[1], args[3]);
        Console.Error.WriteLine(Usage);
        return 2;
    }

    private static bool TryLoad(string grammar, out Language language, out GrammarIds ids)
    {
        language = null;
        ids = null;
        try
        {
            language = XmlLanguageLoader.Load(grammar);
            ids = GrammarIds.Load(grammar, language);
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // The loader also throws InvalidShapeException, KeyNotFoundException and FormatException on bad input.
            Console.Error.WriteLine($"cannot load grammar: {e.Message}");
            return false;
        }
    }

    private static bool TryCompile(Language language, out WhyNotSession session)
    {
        session = null;
        try
        {
            session = new WhyNotSession(language);
            return true;
        }
        catch (CompileException e)
        {
            Console.Error.WriteLine($"cannot compile grammar: {e.Message}");
            return false;
        }
    }

    private static int Single(string grammar, string word, string expectArg)
    {
        if (!TryLoad(grammar, out Language language, out GrammarIds ids))
            return 1;
        var expect = new List<(string, string)>();
        foreach (string part in expectArg.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pieces = part.Trim().Split(':');
            expect.Add((pieces[0], pieces.Length > 1 ? pieces[1] : null));
        }
        Console.OutputEncoding = new UTF8Encoding(false);
        if (!TryCompile(language, out WhyNotSession session))
            return 1;
        Console.WriteLine(Answer(session, ids, word, expect, indented: true));
        return 0;
    }

    private static int Batch(string grammar, string queriesPath, string outputPath)
    {
        if (!TryLoad(grammar, out Language language, out GrammarIds ids))
            return 1;
        if (!TryCompile(language, out WhyNotSession session))
            return 1;
        // Read every query before opening the output, so a bad queries path never truncates the output file.
        string[] queries;
        try
        {
            queries = File.ReadAllLines(queriesPath).Where(l => l.Trim().Length > 0).ToArray();
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"cannot read queries: {e.Message}");
            return 1;
        }
        var answers = queries.Select(line => AnswerLine(session, ids, line)).ToList();
        try
        {
            File.WriteAllLines(outputPath, answers, new UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"cannot write output: {e.Message}");
            return 1;
        }
        return 0;
    }

    private static int AllomorphUseReport(
        string grammar,
        string wordsPath,
        string outputPath,
        int maxRoots,
        bool guessRoots
    )
    {
        Language language;
        IReadOnlyList<XmlLoadWarning> warnings;
        try
        {
            language = XmlLanguageLoader.Load(grammar, out warnings);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"cannot load grammar: {e.Message}");
            return 1;
        }
        string[] words;
        try
        {
            words = File.ReadAllLines(wordsPath).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"cannot read words: {e.Message}");
            return 1;
        }
        AllomorphUse use;
        try
        {
            use = new AllomorphUse(language, maxRoots, guessRoots, warnings);
        }
        catch (CompileException e)
        {
            Console.Error.WriteLine($"cannot compile grammar: {e.Message}");
            return 1;
        }
        foreach (string word in words)
            use.AddWord(word);
        try
        {
            File.WriteAllText(outputPath, use.ToJson() + "\n", new UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"cannot write output: {e.Message}");
            return 1;
        }
        return use.Complete ? 0 : 3;
    }

    private static string AnswerLine(WhyNotSession session, GrammarIds ids, string line)
    {
        string word = "";
        var expect = new List<(string, string)>();
        try
        {
            using JsonDocument query = JsonDocument.Parse(line);
            word = query.RootElement.GetProperty("word").GetString();
            foreach (JsonElement morph in query.RootElement.GetProperty("expect").EnumerateArray())
            {
                string allomorph = morph.TryGetProperty("allomorph", out JsonElement a) ? a.GetString() : null;
                string morpheme = morph.GetProperty("morpheme").GetString();
                if (morpheme == null)
                    throw new JsonException("every expect entry needs a string \"morpheme\"");
                expect.Add((morpheme, allomorph));
            }
            return Answer(session, ids, word, expect, indented: false);
        }
        catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException)
        {
            return Unknown(
                ids,
                word,
                expect.Select(x => new ExpectedMorph(x.Item1, null, x.Item2)).ToArray(),
                "error: " + e.GetType().Name + ": " + e.Message,
                false
            );
        }
    }

    private static string Unknown(
        GrammarIds ids,
        string word,
        IReadOnlyList<ExpectedMorph> expect,
        string reason,
        bool indented
    ) =>
        WhyNotJson.Serialize(
            new WhyNotResult(word, expect, WhyNotOutcome.Unknown, null, Array.Empty<DerivationResult>(), reason),
            ids,
            indented
        );

    private static string Answer(
        WhyNotSession session,
        GrammarIds ids,
        string word,
        List<(string Morpheme, string Allomorph)> expect,
        bool indented
    )
    {
        var echoed = expect.Select(e => new ExpectedMorph(e.Morpheme, null, e.Allomorph)).ToArray();
        var expected = new List<ExpectedMorph>();
        foreach ((string morpheme, string allomorph) in expect)
        {
            int? index = allomorph == null ? null : ids.AllomorphIndex(morpheme, allomorph);
            if (allomorph != null && index == null)
                return Unknown(ids, word, echoed, ids.UnmappedReason(morpheme) ?? "unknown_allomorph_id", indented);
            expected.Add(new ExpectedMorph(morpheme, index, allomorph));
        }
        try
        {
            return WhyNotJson.Serialize(session.Analyze(word, expected), ids, indented);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // A word HermitCrab cannot process fails this query only, never the batch.
            return Unknown(ids, word, echoed, "error: " + e.GetType().Name + ": " + e.Message, indented);
        }
    }
}
