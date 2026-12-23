using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
using SIL.Machine.Utils;

namespace SIL.Machine.Corpora;

/// <summary>
/// Runs the official USFM test cases (https://github.com/usfm-bible/tcdocs, folder "tests") through the parser and
/// compares each result with the committed baseline. Skipped unless USFM_TCDOCS_DIR names a local copy of tcdocs.
/// The baseline belongs to tcdocs commit 48a991e (main, a 3.2 draft): git clone https://github.com/usfm-bible/tcdocs,
/// git -C tcdocs checkout 48a991e, then set USFM_TCDOCS_DIR to the clone. Another commit may report differences.
/// To update the baseline, run the test with the variable set. Copy each tab-separated line it prints under
/// "regression" or "changed" into baseline.tsv (replacing the case's old line) without the indentation the test runner
/// adds, write the reason in place of TODO, and delete the lines of the cases it reports as "unexpected improvement".
/// </summary>
[TestFixture]
public class UsfmConformanceTests
{
    private const string EnvironmentVariable = "USFM_TCDOCS_DIR";

    private static readonly Regex WhiteSpaceRegex = new(@"[\s\u00a0\u200b-\u200f\u2028\u2029\ufeff]+");
    private static readonly Regex MarkerRegex = new(@"\\\+?[A-Za-z0-9\-]+\*?");
    private static readonly Regex AttributeRegex = new(@"\|[^\\]*");

    // USX elements that start a word, as the parser's Start events for them do. A verse starts one too, which
    // matters when a source repeats a verse number and the two texts are joined.
    private static readonly HashSet<string> BlockElements = new(StringComparer.Ordinal) { "para", "row", "cell" };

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

        List<string> problems = ReportProblems(actual, ReadBaseline());
        if (problems.Count > 0)
            Assert.Fail(string.Join("\n", problems));
    }

    private static List<string> ReportProblems(
        SortedDictionary<string, string> actual,
        SortedDictionary<string, string> expected
    )
    {
        var problems = new List<string>();
        foreach (var (id, result) in actual)
        {
            if (!expected.TryGetValue(id, out string? known))
                problems.Add($"# regression (baseline: matches)\n{id}\t{result}\tTODO");
            else if (known != result)
                problems.Add($"# changed (baseline: '{known}')\n{id}\t{result}\tTODO");
        }
        foreach (string id in expected.Keys.Where(id => !actual.ContainsKey(id)))
            problems.Add($"# unexpected improvement or missing case: {id} (baseline: '{expected[id]}')");
        return problems;
    }

    [Test]
    public void ReadBaseline_ValidatesCommittedFileAndRejectsInvalidLines()
    {
        Assert.That(ReadBaseline(), Is.Not.Empty);
        Assert.Throws<FormatException>(() => ReadBaseline(["missing-tab"], "test.tsv"));
        Assert.Throws<FormatException>(() => ReadBaseline(["\tdiffers: verse text"], "test.tsv"));
        Assert.Throws<FormatException>(() => ReadBaseline(["case/a\t"], "test.tsv"));
        Assert.Throws<FormatException>(() => ReadBaseline(["case/a\tthrows"], "test.tsv"));
        Assert.Throws<FormatException>(() => ReadBaseline(["case/a\tthrows\treason\textra"], "test.tsv"));
        Assert.Throws<FormatException>(() =>
            ReadBaseline(["case/a\tdiffers: verse text\treason", "case/a\tdiffers: note text\treason"], "test.tsv")
        );
    }

    [Test]
    public void Evaluate_ReportsInvalidMetadataAndMissingOriginXml()
    {
        using var tempDir = new TempDirectory("usfm-conformance-" + Guid.NewGuid().ToString("N"));
        string usfmFile = Path.Combine(tempDir.Path, "origin.usfm");
        File.WriteAllText(usfmFile, "\\id GEN\n\\c 1\n\\p\n\\v 1 Text\n", Encoding.UTF8);

        Assert.That(
            Evaluate(tempDir.Path, usfmFile, "<test-metadata></test-metadata>"),
            Is.EqualTo("invalid metadata: missing <validated>")
        );
        Assert.That(
            Evaluate(tempDir.Path, usfmFile, "<test-metadata><validated>maybe</validated></test-metadata>"),
            Is.EqualTo("invalid metadata: unexpected <validated> 'maybe'")
        );
        Assert.That(
            Evaluate(tempDir.Path, usfmFile, "<test-metadata><validated>pass</validated></test-metadata>"),
            Is.EqualTo("missing origin.xml")
        );
    }

    [Test]
    public void Compare_ReportsAllDifferences()
    {
        var expected = new Reduced { Book = "GEN" };
        expected.Sequence.Add("c1");
        expected.Notes.Add(new ReducedNote("f", "+", "catA", "noteA"));
        expected.AddText("1", "1", "expected");

        var singleDiff = new Reduced { Book = "GEN" };
        singleDiff.Sequence.Add("c1");
        singleDiff.Notes.Add(new ReducedNote("f", "+", "catA", "noteA"));
        singleDiff.AddText("1", "1", "actual");
        Assert.That(Compare(expected, singleDiff), Is.EqualTo("differs: verse text"));

        var multiDiff = new Reduced { Book = "EXO" };
        multiDiff.Sequence.Add("c2");
        multiDiff.Notes.Add(new ReducedNote("f", "-", "catB", "noteB"));
        multiDiff.AddText("1", "1", "actual");
        Assert.That(
            Compare(expected, multiDiff),
            Is.EqualTo("differs: book code; chapter/verse sequence; note caller; note category; note text; verse text")
        );
    }

    [Test]
    public void Compare_ReportsALostWordBreak()
    {
        var expected = new Reduced();
        expected.AddText("1", "1", " one\n  two ");
        expected.Notes.Add(new ReducedNote("f", "+", null, "three four"));
        var actual = new Reduced();
        actual.AddText("1", "1", "one two");
        actual.Notes.Add(new ReducedNote("f", "+", null, "three  four"));
        Assert.That(Compare(expected, actual), Is.Null);

        var joined = new Reduced();
        joined.AddText("1", "1", "onetwo");
        joined.Notes.Add(new ReducedNote("f", "+", null, "threefour"));
        Assert.That(Compare(expected, joined), Is.EqualTo("differs: note text; verse text"));
    }

    [Test]
    public void Blocks_BreakWordsInParserAndUsxText()
    {
        string usfm = "\\id GEN\n\\c 1\n\\p\n\\v 1 one\n\\p two\n\\tr \\tc1 three\\tc2 four\n";
        var handler = new RecordingHandler();
        new UsfmParser(usfm, handler, new UsfmStylesheet("usfm.sty")).ProcessTokens();

        using var tempDir = new TempDirectory("usfm-conformance-" + Guid.NewGuid().ToString("N"));
        string xmlFile = Path.Combine(tempDir.Path, "origin.xml");
        File.WriteAllText(
            xmlFile,
            "<usx><book code=\"GEN\"/><chapter number=\"1\"/><para><verse number=\"1\"/>one</para><para>two</para>"
                + "<table><row><cell>three</cell><cell>four</cell></row></table></usx>",
            Encoding.UTF8
        );
        var expected = ReadExpected(xmlFile).NormalizedText().ToList();

        Assert.That(expected.Single().Value, Is.EqualTo("one two three four"));
        Assert.That(handler.Result.NormalizedText(), Is.EqualTo(expected));
    }

    [Test]
    public void ReportProblems_PrintsLinesThatLoadAsABaseline()
    {
        var actual = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["case/a"] = "throws",
            ["case/b"] = "text lost",
        };
        var known = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["case/b"] = "throws",
            ["case/c"] = "throws",
        };

        string report = string.Join("\n", ReportProblems(actual, known));

        Assert.That(ReadBaseline(report.Split('\n'), "test.tsv"), Is.EqualTo(actual));
    }

    [Test]
    public void RecordingHandler_RecordsRefDisplayText()
    {
        string usfm = "\\id GEN\n\\c 1\n\\p\n\\v 1 See\\f + \\ft Also \\ref 1:3|GEN 1:3\\ref*\\f*.\n";
        var handler = new RecordingHandler();
        new UsfmParser(usfm, handler, new UsfmStylesheet("usfm.sty")).ProcessTokens();

        Assert.That(Normalize(handler.Result.Text["1|1"]), Is.EqualTo("See."));
        Assert.That(Normalize(handler.Result.Notes[0].Text), Is.EqualTo("Also 1:3"));
        Assert.That(LostLetters(usfm, handler), Is.False);

        handler.Ref(null!, "ref", " verse 2", "GEN 1:2");
        Assert.That(Normalize(handler.Result.Text["1|1"]), Is.EqualTo("See. verse 2"));
    }

    [Test]
    public void LostLetters_AccountsForCallbackArguments()
    {
        string usfm =
            "\\id GEN\n"
            + "\\c 1\\ca 1a\\ca*\n"
            + "\\cp I\n"
            + "\\p\n"
            + "\\v 2a\\va 3b\\va*\\vp 4c\\vp* Hello\\f + \\cat noteCat\\cat*\\ft note\\f*\n"
            + "\\esb\\cat sideCat\\cat*\n"
            + "\\p side\n"
            + "\\esbe\n";
        var handler = new RecordingHandler();
        new UsfmParser(usfm, handler, new UsfmStylesheet("usfm.sty")).ProcessTokens();

        Assert.That(LostLetters(usfm, handler), Is.False);
        Assert.That(LostLetters(usfm + " missingword", handler), Is.True);
    }

    [Test]
    public void LostLetters_AllowsMultilineMilestoneAttributesParsedByUsfmParser()
    {
        string usfm = "\\id GEN\n\\c 1\n\\p\n\\v 22 Before \\qt1-s |sid=\"qt1_ACT_17:22\"\nwho=\"Paul\"\\*After\n";
        var handler = new RecordingHandler();
        new UsfmParser(usfm, handler, new UsfmStylesheet("usfm.sty")).ProcessTokens();

        var spy = new MilestoneAttributeSpy();
        new UsfmParser(usfm, spy, new UsfmStylesheet("usfm.sty")).ProcessTokens();

        Assert.That(spy.Attributes, Is.EqualTo(new[] { ("sid", "qt1_ACT_17:22"), ("who", "Paul") }));
        Assert.That(Normalize(handler.Result.Text["1|22"]), Is.EqualTo("Before After"));
        Assert.That(LostLetters(usfm, handler), Is.False);
    }

    private static SortedDictionary<string, string> ReadBaseline() =>
        ReadBaseline(Path.Combine(CorporaTestHelpers.TestDataPath, "usfm-conformance", "baseline.tsv"));

    private static SortedDictionary<string, string> ReadBaseline(string path) =>
        ReadBaseline(File.ReadLines(path, Encoding.UTF8), path);

    private static SortedDictionary<string, string> ReadBaseline(IEnumerable<string> lines, string source)
    {
        var baseline = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int lineNumber = 0;
        foreach (string line in lines)
        {
            lineNumber++;
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] parts = line.Split('\t');
            if (parts.Length != 3 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
            {
                throw new FormatException(
                    $"Malformed baseline line {lineNumber} in {source}: expected 'case<TAB>result<TAB>reason'."
                );
            }
            if (!baseline.TryAdd(parts[0], parts[1]))
                throw new FormatException($"Duplicate baseline entry '{parts[0]}' at line {lineNumber} in {source}.");
        }
        return baseline;
    }

    /// <summary>Returns null when the case is as expected, otherwise a short description of the difference.</summary>
    private static string? Evaluate(string dir, string usfmFile, string metadata)
    {
        Match validated = Regex.Match(metadata, "<validated>(.*?)</validated>", RegexOptions.Singleline);
        if (!validated.Success)
            return "invalid metadata: missing <validated>";
        string status = validated.Groups[1].Value.Trim();
        if (status is not ("pass" or "fail"))
            return $"invalid metadata: unexpected <validated> '{status}'";
        bool shouldPass = status == "pass";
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
            return "missing origin.xml";
        return Compare(ReadExpected(xmlFile), handler.Result);
    }

    private static string? Compare(Reduced expected, Reduced actual)
    {
        var diffs = new List<string>();
        if (!string.Equals(expected.Book, actual.Book, StringComparison.Ordinal))
            diffs.Add("book code");
        if (!expected.Sequence.SequenceEqual(actual.Sequence, StringComparer.Ordinal))
            diffs.Add("chapter/verse sequence");
        if (
            !expected
                .Notes.Select(n => (n.Style, n.Caller))
                .SequenceEqual(actual.Notes.Select(n => (n.Style, n.Caller)))
        )
        {
            diffs.Add(
                expected.Notes.Count != actual.Notes.Count
                || !expected
                    .Notes.Select(n => n.Style)
                    .SequenceEqual(actual.Notes.Select(n => n.Style), StringComparer.Ordinal)
                    ? "note count/style/caller"
                    : "note caller"
            );
        }
        if (
            !expected
                .Notes.Select(n => n.Category)
                .SequenceEqual(actual.Notes.Select(n => n.Category), StringComparer.Ordinal)
        )
        {
            diffs.Add("note category");
        }
        if (
            !expected
                .Notes.Select(n => Normalize(n.Text))
                .SequenceEqual(actual.Notes.Select(n => Normalize(n.Text)), StringComparer.Ordinal)
        )
        {
            diffs.Add("note text");
        }
        var expectedText = expected.NormalizedText();
        var actualText = actual.NormalizedText();
        if (!expectedText.SequenceEqual(actualText))
            diffs.Add("verse text");
        return diffs.Count == 0 ? null : "differs: " + string.Join("; ", diffs);
    }

    private static Reduced ReadExpected(string xmlFile)
    {
        var reduced = new Reduced();
        string chapter = "0",
            verse = "0";
        XElement root = XDocument.Load(xmlFile, LoadOptions.PreserveWhitespace).Root!;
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
                        reduced.AddText(chapter, verse, " ");
                        break;
                }
                if (BlockElements.Contains(element.Name.LocalName))
                    reduced.AddText(chapter, verse, " ");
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
                    note.Value
                )
            );
        }
        return reduced;
    }

    private static bool LostLetters(string usfm, RecordingHandler handler)
    {
        // Strip attribute spans before markers so multiline attributes end at the closing backslash.
        string source = MarkerRegex.Replace(AttributeRegex.Replace(usfm, " "), " ").ToLowerInvariant();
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

    private static string Normalize(string text) => WhiteSpaceRegex.Replace(text, " ").Trim();

    private sealed record ReducedNote(string? Style, string? Caller, string? Category, string Text);

    private sealed class Reduced
    {
        public string? Book { get; set; }
        public List<string> Sequence { get; } = [];
        public Dictionary<string, string> Text { get; } = [];
        public List<ReducedNote> Notes { get; } = [];

        public IEnumerable<KeyValuePair<string, string>> NormalizedText() =>
            Text.Select(p => KeyValuePair.Create(p.Key, Normalize(p.Value)))
                .Where(p => p.Value.Length > 0)
                .OrderBy(p => p.Key, StringComparer.Ordinal);

        public void AddText(string chapter, string verse, string text)
        {
            string key = chapter + "|" + verse;
            Text[key] = Text.GetValueOrDefault(key, "") + text;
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
            AddLetters(code);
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
            AddLetters(number, altNumber, pubNumber);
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
            AddLetters(number, altNumber, pubNumber);
            BreakWord();
        }

        public override void StartPara(
            UsfmParserState state,
            string marker,
            bool unknown,
            IReadOnlyList<UsfmAttribute> attributes
        ) => BreakWord();

        public override void StartRow(UsfmParserState state, string marker) => BreakWord();

        public override void StartCell(UsfmParserState state, string marker, string align, int colspan) => BreakWord();

        public override void StartNote(UsfmParserState state, string marker, string caller, string category)
        {
            Result.Notes.Add(new ReducedNote(marker, caller, NullIfEmpty(category), ""));
            _noteIndex = Result.Notes.Count - 1;
            AddLetters(caller, category);
        }

        public override void EndNote(UsfmParserState state, string marker, bool closed) => _noteIndex = -1;

        public override void StartSidebar(UsfmParserState state, string marker, string category) =>
            AddLetters(category);

        public override void Ref(UsfmParserState state, string marker, string display, string target)
        {
            if (!string.IsNullOrEmpty(display))
                RecordText(display);
        }

        public override void Text(UsfmParserState state, string text) => RecordText(text);

        private void RecordText(string text)
        {
            Letters.Add(text);
            if (_noteIndex >= 0)
            {
                ReducedNote note = Result.Notes[_noteIndex];
                Result.Notes[_noteIndex] = note with { Text = note.Text + text };
            }
            else
            {
                Result.AddText(_chapter, _verse, text);
            }
        }

        private void BreakWord()
        {
            if (_noteIndex < 0)
                Result.AddText(_chapter, _verse, " ");
        }

        private void AddLetters(params string?[] values)
        {
            foreach (string? value in values)
            {
                if (!string.IsNullOrEmpty(value))
                    Letters.Add(value);
            }
        }
    }

    private sealed class MilestoneAttributeSpy : UsfmParserHandlerBase
    {
        public List<(string Name, string Value)> Attributes { get; } = [];

        public override void Milestone(
            UsfmParserState state,
            string marker,
            bool startMilestone,
            IReadOnlyList<UsfmAttribute> attributes
        )
        {
            if (attributes is null)
                return;
            foreach (UsfmAttribute attribute in attributes)
                Attributes.Add((attribute.Name, attribute.Value));
        }
    }
}
