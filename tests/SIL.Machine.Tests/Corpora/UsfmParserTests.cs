using NUnit.Framework;

namespace SIL.Machine.Corpora;

[TestFixture]
public class UsfmParserTests
{
    [TestCase("\\v")]
    [TestCase("\\v ")]
    [TestCase("\\v x y")]
    [TestCase("\\p\\v \u200e2\u200e-\u200e1 x")]
    [TestCase("\\c 1\\p\\v 1 a\\v x b")]
    public void Parse_VerseWithoutAValidNumber_DoesNotThrow(string usfm)
    {
        Assert.DoesNotThrow(() => UsfmParser.Parse(usfm, new UsfmParserHandlerBase()));
    }

    [Test]
    public void Parse_VerseWithoutAValidNumber_KeepsThePreviousVerse()
    {
        var handler = new VerseRecorder();
        UsfmParser.Parse("\\id GEN\\c 1\\p\\v 1 a\\v x b", handler);
        Assert.That(handler.Verses, Is.EqualTo(new[] { "GEN 1:1", "GEN 1:1" }));
    }

    [Test]
    public void Parse_LeadingVerseWithoutAValidNumber_UsesVerseZeroAndEmitsText()
    {
        var handler = new VerseRecorder();
        UsfmParser.Parse("\\v x a\\v 1 b", handler);
        Assert.That(handler.VerseNums, Is.EqualTo(new[] { 0, 1 }));
        Assert.That(handler.IsVerseTexts, Is.EqualTo(new[] { false, true }));
        Assert.That(handler.Texts, Is.EqualTo(new[] { "a ", "b" }));
    }

    [TestCase("\\v x a", new[] { "\\v x a" })]
    [TestCase("\\v x a\\c 1\\p\\v 1 b", new[] { "\\v x a", "\\v 1 b" })]
    [TestCase("\\p\\v x a\\v 1 b", new[] { "\\v x a", "\\v 1 b" })]
    [TestCase("\\c 1\\p\\v x a\\v 1 b", new[] { "\\v x a", "\\v 1 b" })]
    [TestCase("\\id GEN\\v x a\\c 1\\p\\v 1 b", new[] { "\\id GEN", "\\v x a", "\\v 1 b" })]
    public void UpdateUsfm_LeadingVerseWithoutAValidNumber_PreservesText(string usfm, string[] expected)
    {
        var handler = new UpdateUsfmParserHandler();
        UsfmParser.Parse(usfm, handler);
        string updated = handler.GetUsfm();
        foreach (string part in expected)
            Assert.That(updated, Does.Contain(part), $"actual: {updated}");

        var refHandler = new ScriptureRefRecorder();
        UsfmParser.Parse(usfm, refHandler);
        Assert.That(refHandler.OpenVerseBlocks, Is.EqualTo(0));
        Assert.That(refHandler.OpenNonVerseBlocks, Is.EqualTo(0));
    }

    [Test]
    public void UpdateUsfm_LeadingVerseWithoutAValidNumberAfterDuplicateVerse_PreservesText()
    {
        var handler = new UpdateUsfmParserHandler();
        UsfmParser.Parse("\\id GEN\\c 1\\p\\v 1 a\\v 1 b\\c 2\\p\\v x c", handler);
        string updated = handler.GetUsfm();
        Assert.That(updated, Does.Contain("\\v x c"), $"actual: {updated}");
    }

    private class VerseRecorder : UsfmParserHandlerBase
    {
        public List<string> Verses { get; } = new List<string>();
        public List<int> VerseNums { get; } = new List<int>();
        public List<bool> IsVerseTexts { get; } = new List<bool>();
        public List<string> Texts { get; } = new List<string>();

        public override void Verse(
            UsfmParserState state,
            string number,
            string marker,
            string altNumber,
            string pubNumber
        )
        {
            Verses.Add(state.VerseRef.ToString());
            VerseNums.Add(state.VerseRef.VerseNum);
            IsVerseTexts.Add(state.IsVerseText);
        }

        public override void Text(UsfmParserState state, string text)
        {
            Texts.Add(text);
        }
    }

    private class ScriptureRefRecorder : ScriptureRefUsfmParserHandlerBase
    {
        public int OpenVerseBlocks { get; private set; }
        public int OpenNonVerseBlocks { get; private set; }

        protected override void StartVerseText(UsfmParserState state, IReadOnlyList<ScriptureRef> scriptureRefs)
        {
            OpenVerseBlocks++;
        }

        protected override void EndVerseText(UsfmParserState state, IReadOnlyList<ScriptureRef> scriptureRefs)
        {
            OpenVerseBlocks--;
        }

        protected override void StartNonVerseText(UsfmParserState state, ScriptureRef scriptureRef)
        {
            OpenNonVerseBlocks++;
        }

        protected override void EndNonVerseText(UsfmParserState state, ScriptureRef scriptureRef)
        {
            OpenNonVerseBlocks--;
        }
    }
}
