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

    private class VerseRecorder : UsfmParserHandlerBase
    {
        public List<string> Verses { get; } = new List<string>();

        public override void Verse(
            UsfmParserState state,
            string number,
            string marker,
            string altNumber,
            string pubNumber
        )
        {
            Verses.Add(state.VerseRef.ToString());
        }
    }
}
