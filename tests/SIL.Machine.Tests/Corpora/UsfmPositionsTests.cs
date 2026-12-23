using System.Text.Json;
using NUnit.Framework;

namespace SIL.Machine.Corpora;

/// <summary>
/// Checks that token and text positions point at the source. The cases are in usfm/positions-cases.json, a file
/// shared unchanged with machine.js and machine.py.
/// </summary>
[TestFixture]
public class UsfmPositionsTests
{
    private static readonly UsfmStylesheet Stylesheet = new UsfmStylesheet("usfm.sty");

    public static IEnumerable<TestCaseData> Cases()
    {
        string path = Path.Combine(CorporaTestHelpers.TestDataPath, "usfm", "positions-cases.json");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (JsonElement c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            yield return new TestCaseData(c.GetProperty("usfm").GetString()).SetArgDisplayNames(
                c.GetProperty("id").GetString()!
            );
        }
    }

    [TestCaseSource(nameof(Cases))]
    public void Tokens_PointAtTheirSource(string usfm)
    {
        foreach (bool preserve in new[] { true, false })
        {
            IReadOnlyList<UsfmToken> tokens = new UsfmTokenizer(Stylesheet).Tokenize(usfm, preserve);
            int previousEnd = 0;
            foreach (UsfmToken token in tokens)
            {
                Assert.That(
                    token.Offset,
                    Is.GreaterThanOrEqualTo(previousEnd),
                    $"{token} starts before the last ended"
                );
                Assert.That(token.EndOffset, Is.GreaterThanOrEqualTo(token.Offset));
                Assert.That(token.EndOffset, Is.LessThanOrEqualTo(usfm.Length));
                string source = usfm.Substring(token.Offset, token.EndOffset - token.Offset);
                switch (token.Type)
                {
                    case UsfmTokenType.Text:
                        if (preserve && token.EndOffset - token.Offset > 0 && !IsUnclosedMilestone(token, source))
                        {
                            // The legacy figure caption is replaced by one of its fields
                            if (!IsLegacyFigure(tokens, token, source))
                                Assert.That(token.Text, Is.EqualTo(source));
                        }
                        break;
                    case UsfmTokenType.Attribute:
                        Assert.That(source, Does.StartWith("|"));
                        break;
                    default:
                        Assert.That(source, Does.StartWith("\\"));
                        break;
                }
                previousEnd = token.EndOffset;
            }

            if (preserve)
            {
                // Every character of the source belongs to exactly one token
                int covered = 0;
                foreach (UsfmToken token in tokens)
                {
                    Assert.That(token.Offset, Is.EqualTo(covered), "gap or overlap before " + token);
                    covered = token.EndOffset;
                }
                Assert.That(covered, Is.EqualTo(usfm.Length));
            }
        }
    }

    public static IEnumerable<TestCaseData> CasesWithRanges()
    {
        string path = Path.Combine(CorporaTestHelpers.TestDataPath, "usfm", "positions-cases.json");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (JsonElement c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (!c.TryGetProperty("tokens", out JsonElement tokens))
                continue;
            yield return new TestCaseData(
                c.GetProperty("usfm").GetString(),
                tokens.EnumerateArray().Select(r => (r[0].GetInt32(), r[1].GetInt32())).ToArray(),
                c.GetProperty("textPieces").EnumerateArray().Select(r => (r[0].GetInt32(), r[1].GetInt32())).ToArray()
            ).SetArgDisplayNames(c.GetProperty("id").GetString()!);
        }
    }

    [TestCaseSource(nameof(CasesWithRanges))]
    public void Positions_MatchTheSharedRanges(string usfm, (int, int)[] tokenRanges, (int, int)[] pieceRanges)
    {
        IReadOnlyList<UsfmToken> tokens = new UsfmTokenizer(Stylesheet).Tokenize(usfm, preserveWhitespace: true);
        Assert.That(tokens.Select(t => (t.Offset, t.EndOffset)), Is.EqualTo(tokenRanges));

        var handler = new RecordingHandler(usfm);
        UsfmParser.Parse(usfm, handler, Stylesheet, preserveWhitespace: true);
        Assert.That(handler.Pieces.Select(p => (p.Item2, p.Item3)), Is.EqualTo(pieceRanges));
    }

    [TestCaseSource(nameof(Cases))]
    public void ParserText_PointsAtItsSource(string usfm)
    {
        var handler = new RecordingHandler(usfm);
        UsfmParser.Parse(usfm, handler, Stylesheet, preserveWhitespace: true);
        Assert.That(handler.Problems, Is.Empty);
    }

    [TestCaseSource(nameof(Cases))]
    public void Parser_CutAtAMarker_GivesTheSameTextAndPositions(string usfm)
    {
        var whole = new RecordingHandler(usfm);
        UsfmParser.Parse(usfm, whole, Stylesheet, preserveWhitespace: true);
        foreach (int cut in whole.Cuts)
        {
            var before = new RecordingHandler(usfm.Substring(0, cut));
            UsfmParser.Parse(usfm.Substring(0, cut), before, Stylesheet, preserveWhitespace: true);
            // The caller adds the offset of the cut to what the parser reports for the part it was given
            string part = usfm.Substring(cut);
            var after = new RecordingHandler(part);
            UsfmParser.Parse(part, after, Stylesheet, preserveWhitespace: true);
            var joined = before.Pieces.Concat(after.Pieces.Select(p => (p.Item1, p.Item2 + cut, p.Item3 + cut)));
            Assert.That(joined, Is.EqualTo(whole.Pieces), $"cut at {cut}");
        }
    }

    [Test]
    public void Positions_ConvertedFigure_OnlyTheCaptionDiffersFromItsSource()
    {
        string usfm = "\\p \\fig a|b|c|d|e|f|g|h\\fig* after";
        IReadOnlyList<UsfmToken> tokens = new UsfmTokenizer(Stylesheet).Tokenize(usfm, preserveWhitespace: true);
        IEnumerable<string> excused = tokens
            .Where(t =>
                t.Type == UsfmTokenType.Text
                && IsLegacyFigure(tokens, t, usfm.Substring(t.Offset, t.EndOffset - t.Offset))
            )
            .Select(t => t.Text);
        Assert.That(excused, Is.EqualTo(new[] { " f" }));
    }

    [Test]
    public void Positions_UnclosedMilestone_TextIsOneCharacterLonger()
    {
        string usfm = "\\p a\\ts-e\r\nb";
        IReadOnlyList<UsfmToken> tokens = new UsfmTokenizer(Stylesheet).Tokenize(usfm, preserveWhitespace: true);
        UsfmToken text = tokens.Single(t =>
            t.Type == UsfmTokenType.Text && t.Text.StartsWith("\\ts-e", StringComparison.Ordinal)
        );
        Assert.That(usfm.Substring(text.Offset, text.EndOffset - text.Offset), Is.Not.EqualTo(text.Text));
        Assert.That(text.EndOffset, Is.EqualTo(usfm.Length));
    }

    [Test]
    public void Positions_TextBeforeAnAttributeOfAMilestone_LeavesTheAttributeInNoToken()
    {
        string usfm = "\\ts-s a|b\\*";
        IReadOnlyList<UsfmToken> tokens = new UsfmTokenizer(Stylesheet).Tokenize(usfm, preserveWhitespace: true);
        int bar = usfm.IndexOf('|');
        Assert.That(tokens.Any(t => t.Offset <= bar && bar < t.EndOffset), Is.False);
    }

    [Test]
    public void ParserText_UnclosedMilestoneWithOptBreak_EveryPieceGetsTheWholeRange()
    {
        string usfm = "\\p a\\ts-e\nb//c";
        var handler = new RecordingHandler(usfm);
        UsfmParser.Parse(usfm, handler, Stylesheet, preserveWhitespace: true);
        // The first piece is the text before the milestone
        var pieces = handler.Pieces.Skip(1).ToList();
        Assert.That(pieces.Count, Is.GreaterThan(1));
        Assert.That(pieces.Select(p => (p.Item2, p.Item3)).Distinct().Count(), Is.EqualTo(1));
        Assert.That(pieces.Any(p => p.Item1 == "//"), Is.True);
    }

    [Test]
    public void ParserText_NoBreakSpace()
    {
        var handler = new RecordingHandler("\\p a~b//c");
        UsfmParser.Parse("\\p a~b//c", handler, Stylesheet, preserveWhitespace: true);
        Assert.That(handler.Pieces, Is.EqualTo(new[] { (" a\u00A0b", 2, 6), ("//", 6, 8), ("c", 8, 9) }));
    }

    [Test]
    public void ParserText_PreserveWhitespaceFalse_SameLengthNormalizedTextWithOptBreak_GetsWholeTokenRange()
    {
        // "a  b//c" (length 7) collapses to "a b//c" (length 6) and gets a trailing space before \v 2 (length 7).
        // Because the text was modified, every piece gets the whole token range instead of shifted slices.
        string usfm = "\\v 1 a  b//c\\v 2";
        var handler = new RecordingHandler(usfm);
        UsfmParser.Parse(usfm, handler, Stylesheet, preserveWhitespace: false);
        Assert.That(handler.Pieces, Is.EqualTo(new[] { ("a b", 5, 12), ("//", 5, 12), ("c ", 5, 12) }));
    }

    [Test]
    public void ParserText_LegacyFigureSameLengthCaptionWithOptBreak_GetsWholeTokenRange()
    {
        // UsfmToken.SetAttributes enters its legacy figure branch when there are 6 '|' after the first '|'.
        string usfm = "\\p \\fig 12345|s|z|l|c|a//bc|r|\\fig*";
        var handler = new RecordingHandler(usfm);
        UsfmParser.Parse(usfm, handler, Stylesheet, preserveWhitespace: true);
        // The caption token spans " 12345" (offsets 7..13) and is replaced by " a//bc" (also length 6).
        Assert.That(handler.Pieces.Skip(1), Is.EqualTo(new[] { (" a", 7, 13), ("//", 7, 13), ("bc", 7, 13) }));
    }

    [Test]
    public void ParserText_EditedToken_EveryPieceGetsTheWholeRange()
    {
        string usfm = "\\v 1 a//b";
        IReadOnlyList<UsfmToken> tokens = new UsfmTokenizer(Stylesheet).Tokenize(usfm, preserveWhitespace: true);
        tokens.Single(t => t.Type == UsfmTokenType.Text).Text = " aaaa//bbbb";
        var handler = new RecordingHandler(usfm);
        new UsfmParser(tokens, handler, Stylesheet, tokensPreserveWhitespace: true).ProcessTokens();
        Assert.That(handler.Pieces, Is.EqualTo(new[] { (" aaaa", 4, 9), ("//", 4, 9), ("bbbb", 4, 9) }));
    }

    [Test]
    public void ParserText_TextOffsetsResetOutsideTextAndOptBreak()
    {
        string usfm = "\\p \\v 1 \\nd a//b\\nd*\\v 2";
        var handler = new RecordingHandler(usfm);
        UsfmParser.Parse(usfm, handler, Stylesheet, preserveWhitespace: true);
        Assert.That(handler.OutsideTextOffsets, Is.Not.Empty);
        Assert.That(handler.OutsideTextOffsets, Has.All.EqualTo((-1, -1)));
    }

    // A milestone with no closing \* is read as text that starts with its marker; a space is added after the marker
    private static bool IsUnclosedMilestone(UsfmToken token, string source)
    {
        return source.StartsWith("\\", StringComparison.Ordinal)
            && token.Text.StartsWith("\\", StringComparison.Ordinal);
    }

    // Converting a legacy figure moves the caption to the "alt" attribute and gives the text token another field
    private static bool IsLegacyFigure(IReadOnlyList<UsfmToken> tokens, UsfmToken token, string source)
    {
        return tokens
            .SkipWhile(t => !ReferenceEquals(t, token))
            .Skip(1)
            .Take(1)
            .Any(t => t.Type == UsfmTokenType.Attribute && t.GetAttribute("alt") == source.Trim());
    }

    private class RecordingHandler(string usfm) : UsfmParserHandlerBase
    {
        private readonly string _usfm = usfm;

        public List<(string, int, int)> Pieces { get; } = new List<(string, int, int)>();
        public List<string> Problems { get; } = new List<string>();
        public List<int> Cuts { get; } = new List<int>();
        public List<(int, int)> OutsideTextOffsets { get; } = new List<(int, int)>();

        public override void GotMarker(UsfmParserState state, string marker)
        {
            // A paragraph, chapter or book marker with no note or character style open
            UsfmTokenType type = state.Token.Type;
            if (
                (type == UsfmTokenType.Paragraph || type == UsfmTokenType.Chapter || type == UsfmTokenType.Book)
                && !state.Stack.Any(e => e.Type == UsfmElementType.Note || e.Type == UsfmElementType.Char)
            )
            {
                Cuts.Add(state.Token.Offset);
            }
        }

        public override void Text(UsfmParserState state, string text)
        {
            Pieces.Add((text, state.TextOffset, state.TextEndOffset));
            string? source =
                state.TextOffset >= 0
                    ? _usfm.Substring(state.TextOffset, state.TextEndOffset - state.TextOffset)
                    : null;
            bool legacyFigure = state.CharTag?.Marker == "fig";
            if (source == null || (source.Replace('~', '\u00A0') != text && !legacyFigure))
                Problems.Add($"text '{text}' at {state.TextOffset}-{state.TextEndOffset} is '{source}'");
        }

        public override void StartPara(
            UsfmParserState state,
            string marker,
            bool unknown,
            IReadOnlyList<UsfmAttribute> attributes
        )
        {
            OutsideTextOffsets.Add((state.TextOffset, state.TextEndOffset));
        }

        public override void Verse(
            UsfmParserState state,
            string number,
            string marker,
            string altNumber,
            string pubNumber
        )
        {
            OutsideTextOffsets.Add((state.TextOffset, state.TextEndOffset));
        }

        public override void EndChar(
            UsfmParserState state,
            string marker,
            IReadOnlyList<UsfmAttribute> attributes,
            bool closed
        )
        {
            OutsideTextOffsets.Add((state.TextOffset, state.TextEndOffset));
        }

        public override void OptBreak(UsfmParserState state)
        {
            Pieces.Add(("//", state.TextOffset, state.TextEndOffset));
            if (_usfm.Substring(state.TextOffset, state.TextEndOffset - state.TextOffset) != "//")
                Problems.Add($"optbreak at {state.TextOffset}-{state.TextEndOffset}");
        }
    }
}
