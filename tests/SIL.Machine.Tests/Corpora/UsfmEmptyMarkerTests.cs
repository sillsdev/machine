using NUnit.Framework;

namespace SIL.Machine.Corpora;

[TestFixture]
public class UsfmEmptyMarkerTests
{
    private static IEnumerable<TestCaseData> HalfTypedMarkerCases()
    {
        yield return new TestCaseData(
            "\\|\\*",
            new (UsfmTokenType, string?, string?)[]
            {
                (UsfmTokenType.Unknown, "", null),
                (UsfmTokenType.Text, null, "|"),
                (UsfmTokenType.End, "*", null),
            }
        );
        yield return new TestCaseData(
            "\\|",
            new (UsfmTokenType, string?, string?)[]
            {
                (UsfmTokenType.Unknown, "", null),
                (UsfmTokenType.Text, null, "|"),
            }
        );
        yield return new TestCaseData(
            "\\p \\| x",
            new (UsfmTokenType, string?, string?)[]
            {
                (UsfmTokenType.Paragraph, "p", null),
                (UsfmTokenType.Unknown, "", null),
                (UsfmTokenType.Text, null, "| x"),
            }
        );
        yield return new TestCaseData(
            "\\\\",
            new (UsfmTokenType, string?, string?)[]
            {
                (UsfmTokenType.Unknown, "", null),
                (UsfmTokenType.Unknown, "", null),
            }
        );
        yield return new TestCaseData(
            "\\ ",
            new (UsfmTokenType, string?, string?)[] { (UsfmTokenType.Unknown, "", null) }
        );
        yield return new TestCaseData(
            " \\*",
            new (UsfmTokenType, string?, string?)[] { (UsfmTokenType.Text, null, " "), (UsfmTokenType.End, "*", null) }
        );
        yield return new TestCaseData(
            "\t\\*",
            new (UsfmTokenType, string?, string?)[] { (UsfmTokenType.Text, null, " "), (UsfmTokenType.End, "*", null) }
        );
        yield return new TestCaseData(
            "\n|\\*",
            new (UsfmTokenType, string?, string?)[] { (UsfmTokenType.Text, null, " |"), (UsfmTokenType.End, "*", null) }
        );
        yield return new TestCaseData(
            "\\|\\\\fig*",
            new (UsfmTokenType, string?, string?)[]
            {
                (UsfmTokenType.Unknown, "", null),
                (UsfmTokenType.Text, null, "|"),
                (UsfmTokenType.Unknown, "", null),
                (UsfmTokenType.End, "fig*", null),
            }
        );
    }

    [TestCaseSource(nameof(HalfTypedMarkerCases))]
    public void Tokenize_HalfTypedMarker_ProducesExpectedTokens(
        string usfm,
        (UsfmTokenType Type, string? Marker, string? Text)[] expectedTokens
    )
    {
        var tokenizer = new UsfmTokenizer();
        IReadOnlyList<UsfmToken> tokens = tokenizer.Tokenize(usfm);

        Assert.That(tokens.Select(t => (t.Type, t.Marker, t.Text)), Is.EqualTo(expectedTokens));
        Assert.That(tokens.Where(t => t.Marker == "").Select(t => t.NestlessMarker), Is.All.EqualTo(""));

        IReadOnlyList<UsfmToken> preservedTokens = tokenizer.Tokenize(usfm, preserveWhitespace: true);
        Assert.That(
            preservedTokens.Where(t => t.Type != UsfmTokenType.Text).Select(t => (t.Type, t.Marker)),
            Is.EqualTo(expectedTokens.Where(t => t.Type != UsfmTokenType.Text).Select(t => (t.Type, t.Marker)))
        );
        Assert.That(preservedTokens.Where(t => t.Marker == "").Select(t => t.NestlessMarker), Is.All.EqualTo(""));

        Assert.DoesNotThrow(() => UsfmParser.Parse(usfm, new UsfmParserHandlerBase()));
    }

    [Test]
    public void NestlessMarker_EmptyMarker_ReturnsEmpty()
    {
        var token = new UsfmToken(UsfmTokenType.Unknown, "", null, "*");
        Assert.That(token.NestlessMarker, Is.EqualTo(""));
    }
}
