using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;

namespace SIL.Machine.Corpora;

/// <summary>
/// Runs the official USFM test cases (https://github.com/usfm-bible/tcdocs, folder "tests") through the parser and
/// compares each result with the committed baseline. Skipped unless USFM_TCDOCS_DIR names a local copy of tcdocs.
/// The baseline belongs to tcdocs commit 48a991e (main, a 3.2 draft): git clone https://github.com/usfm-bible/tcdocs,
/// git -C tcdocs checkout 48a991e, then set USFM_TCDOCS_DIR to the clone. Another commit may report differences.
/// To update the baseline, run the test with the variable set, then copy the lines it reports as "regression" or
/// "changed" into baseline.tsv (with a one-line reason) and delete the lines it reports as "unexpected improvement".
/// </summary>
[TestFixture]
public class UsfmConformanceTests
{
    private const string EnvironmentVariable = "USFM_TCDOCS_DIR";

    private static readonly Regex WhiteSpaceRegex = new(@"[\s\u00a0\u200b-\u200f\u2028\u2029\ufeff]+");
    private static readonly Regex MarkerRegex = new(@"\\\+?[A-Za-z0-9\-]+\*?");
    private static readonly Regex AttributeRegex = new(@"\|[^\\\n]*");

    [Test]
    public void OfficialCasesMatchBaseline()
    {
        string? root = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (string.IsNullOrEmpty(root))
            Assert.Ignore($"Set {EnvironmentVariable} to a local copy of usfm-bible/tcdocs to run the official cases.");

        string testsDir = Path.Combine(root!, "tests");
        Assert.That(Directory.Exists(testsDir), Is.True, $"{testsDir} does not exist");

        var actual = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int cases = 0;
        foreach (string metadataFile in Directory.EnumerateFiles(testsDir, "metadata.xml", SearchOption.AllDirectories))
        {
            string dir = Path.GetDirectoryName(metadataFile)!;
            string? usfmFile = new[] { "origin.usfm", "origin.sfm" }
                .Select(n => Path.Combine(dir, n))
                .FirstOrDefault(File.Exists);
            if (usfmFile is null)
                continue;
            cases++;
            string id = Path.GetRelativePath(testsDir, dir).Replace('\\', '/');
            string? result = Evaluate(dir, usfmFile, File.ReadAllText(metadataFile, Encoding.UTF8));
            if (result is not null)
                actual[id] = result;
        }
        Assert.That(cases, Is.GreaterThan(0), "no test cases found");

        SortedDictionary<string, string> expected = ReadBaseline();
        var problems = new List<string>();
        foreach (var (id, result) in actual)
        {
            if (!expected.TryGetValue(id, out string? known))
                problems.Add($"regression: {id} now '{result}' (baseline: matches)");
            else if (known != result)
                problems.Add($"changed: {id} now '{result}' (baseline: '{known}')");
        }
        foreach (string id in expected.Keys.Where(id => !actual.ContainsKey(id)))
            problems.Add($"unexpected improvement or missing case: {id} (baseline: '{expected[id]}')");

        Assert.That(problems, Is.Empty, string.Join("\n", problems));
    }

    private static SortedDictionary<string, string> ReadBaseline()
    {
        var baseline = new SortedDictionary<string, string>(StringComparer.Ordinal);
        string path = Path.Combine(CorporaTestHelpers.TestDataPath, "usfm-conformance", "baseline.tsv");
        foreach (string line in File.ReadLines(path, Encoding.UTF8))
        {
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] parts = line.Split('\t');
            baseline[parts[0]] = parts[1];
        }
        return baseline;
    }

    /// <summary>Returns null when the case is as expected, otherwise a short description of the difference.</summary>
    private static string? Evaluate(string dir, string usfmFile, string metadata)
    {
        Match validated = Regex.Match(metadata, "<validated>(.*?)</validated>", RegexOptions.Singleline);
        bool shouldPass = validated.Success && validated.Groups[1].Value.Trim() == "pass";
        string usfm = new UTF8Encoding(false, false).GetString(File.ReadAllBytes(usfmFile)).TrimStart('\ufeff');

        var handler = new RecordingHandler();
        try
        {
            new UsfmParser(usfm, handler, new UsfmStylesheet("usfm.sty")).ProcessTokens();
        }
        catch (Exception)
        {
            return "throws";
        }

        if (!shouldPass)
            return LostLetters(usfm, handler) ? "text lost" : null;

        string xmlFile = Path.Combine(dir, "origin.xml");
        if (!File.Exists(xmlFile))
            return null;
        return Compare(ReadExpected(xmlFile), handler.Result);
    }

    private static string? Compare(Reduced expected, Reduced actual)
    {
        if (expected.Book != actual.Book)
            return "differs: book code";
        if (!expected.Sequence.SequenceEqual(actual.Sequence))
            return "differs: chapter/verse sequence";
        if (
            !expected
                .Notes.Select(n => (n.Style, n.Caller))
                .SequenceEqual(actual.Notes.Select(n => (n.Style, n.Caller)))
        )
        {
            return
                expected.Notes.Count != actual.Notes.Count
                || !expected.Notes.Select(n => n.Style).SequenceEqual(actual.Notes.Select(n => n.Style))
                ? "differs: note count/style/caller"
                : "differs: note caller";
        }
        if (!expected.Notes.Select(n => n.Category).SequenceEqual(actual.Notes.Select(n => n.Category)))
            return "differs: note category";
        if (!expected.Notes.Select(n => n.Text).SequenceEqual(actual.Notes.Select(n => n.Text)))
            return "differs: note text";
        var expectedText = expected.Text.Where(p => p.Value.Length > 0).OrderBy(p => p.Key, StringComparer.Ordinal);
        var actualText = actual.Text.Where(p => p.Value.Length > 0).OrderBy(p => p.Key, StringComparer.Ordinal);
        if (!expectedText.SequenceEqual(actualText))
            return "differs: verse text";
        return null;
    }

    private static Reduced ReadExpected(string xmlFile)
    {
        var reduced = new Reduced();
        string chapter = "0",
            verse = "0";
        XElement root = XDocument.Load(xmlFile).Root!;
        foreach (XNode node in root.DescendantNodesAndSelf())
        {
            if (node is XElement element && !element.Ancestors("note").Any())
            {
                string? number = (string?)element.Attribute("number");
                switch (element.Name.LocalName)
                {
                    case "book":
                        reduced.Book = (string?)element.Attribute("code");
                        break;
                    case "chapter" when !string.IsNullOrEmpty(number):
                        chapter = number!;
                        verse = "0";
                        reduced.Sequence.Add("c" + number);
                        break;
                    case "verse" when !string.IsNullOrEmpty(number):
                        verse = number!;
                        reduced.Sequence.Add("v" + number);
                        break;
                }
            }
            else if (node is XText text && !text.Ancestors("note").Any())
            {
                reduced.AddText(chapter, verse, text.Value);
            }
        }
        foreach (XElement note in root.Descendants("note"))
        {
            reduced.Notes.Add(
                new ReducedNote(
                    (string?)note.Attribute("style"),
                    (string?)note.Attribute("caller"),
                    NullIfEmpty((string?)note.Attribute("category")),
                    Normalize(note.Value)
                )
            );
        }
        return reduced;
    }

    private static bool LostLetters(string usfm, RecordingHandler handler)
    {
        string source = AttributeRegex.Replace(MarkerRegex.Replace(usfm, " "), " ").ToLowerInvariant();
        var counts = new Dictionary<string, int>();
        foreach (string letter in Letters(source))
            counts[letter] = counts.GetValueOrDefault(letter) + 1;
        foreach (string letter in handler.Letters.SelectMany(s => Letters(s.ToLowerInvariant())))
            counts[letter] = counts.GetValueOrDefault(letter) - 1;
        return counts.Values.Any(c => c > 0);
    }

    private static IEnumerable<string> Letters(string text)
    {
        foreach (char c in text)
        {
            if (char.IsLetter(c))
                yield return c.ToString();
        }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static string Normalize(string text) => WhiteSpaceRegex.Replace(text, "");

    private sealed record ReducedNote(string? Style, string? Caller, string? Category, string Text);

    private sealed class Reduced
    {
        public string? Book { get; set; }
        public List<string> Sequence { get; } = [];
        public Dictionary<string, string> Text { get; } = [];
        public List<ReducedNote> Notes { get; } = [];

        public void AddText(string chapter, string verse, string text)
        {
            string key = chapter + "|" + verse;
            Text[key] = Text.GetValueOrDefault(key, "") + Normalize(text);
        }
    }

    private sealed class RecordingHandler : UsfmParserHandlerBase
    {
        private string _chapter = "0";
        private string _verse = "0";
        private int _noteIndex = -1;

        public Reduced Result { get; } = new();
        public List<string> Letters { get; } = [];

        public override void StartBook(UsfmParserState state, string marker, string code)
        {
            Result.Book = code;
            Letters.Add(code);
        }

        public override void Chapter(
            UsfmParserState state,
            string number,
            string marker,
            string altNumber,
            string pubNumber
        )
        {
            _chapter = number;
            _verse = "0";
            Result.Sequence.Add("c" + number);
        }

        public override void Verse(
            UsfmParserState state,
            string number,
            string marker,
            string altNumber,
            string pubNumber
        )
        {
            _verse = number;
            Result.Sequence.Add("v" + number);
        }

        public override void StartNote(UsfmParserState state, string marker, string caller, string category)
        {
            Result.Notes.Add(new ReducedNote(marker, caller, NullIfEmpty(category), ""));
            _noteIndex = Result.Notes.Count - 1;
            if (caller is not null)
                Letters.Add(caller);
        }

        public override void EndNote(UsfmParserState state, string marker, bool closed) => _noteIndex = -1;

        public override void Text(UsfmParserState state, string text)
        {
            Letters.Add(text);
            if (_noteIndex >= 0)
            {
                ReducedNote note = Result.Notes[_noteIndex];
                Result.Notes[_noteIndex] = note with { Text = note.Text + Normalize(text) };
            }
            else
            {
                Result.AddText(_chapter, _verse, text);
            }
        }
    }
}
