using System.Text;
using NUnit.Framework;
using SIL.Machine.Utils;

namespace SIL.Machine.Corpora;

[TestFixture]
public class UsfmStylesheetTests
{
    [TestCase("ef", "ef*")]
    [TestCase("efe", "efe*")]
    [TestCase("ex", "ex*")]
    public void GetTag_ExtendedNote(string marker, string endMarker)
    {
        foreach (string sheet in new[] { "usfm.sty", "usfm_sb.sty" })
        {
            UsfmTag tag = new UsfmStylesheet(sheet).GetTag(marker);
            Assert.That(tag.StyleType, Is.EqualTo(UsfmStyleType.Note), sheet);
            Assert.That(tag.TextType, Is.EqualTo(UsfmTextType.NoteText), sheet);
            Assert.That(tag.EndMarker, Is.EqualTo(endMarker), sheet);
        }
    }

    [TestCase("efm")]
    [TestCase("cat")]
    public void GetTag_ExtendedCharacter(string marker)
    {
        foreach (string sheet in new[] { "usfm.sty", "usfm_sb.sty" })
        {
            UsfmTag tag = new UsfmStylesheet(sheet).GetTag(marker);
            Assert.That(tag.StyleType, Is.EqualTo(UsfmStyleType.Character), sheet);
            Assert.That(tag.EndMarker, Is.EqualTo(marker + "*"), sheet);
        }
    }

    [TestCase("esb")]
    [TestCase("esbe")]
    [TestCase("ipc")]
    [TestCase("mi1")]
    [TestCase("mi2")]
    [TestCase("mi3")]
    [TestCase("mi4")]
    public void GetTag_ExtendedParagraph(string marker)
    {
        foreach (string sheet in new[] { "usfm.sty", "usfm_sb.sty" })
            Assert.That(new UsfmStylesheet(sheet).GetTag(marker).StyleType, Is.EqualTo(UsfmStyleType.Paragraph), sheet);
    }

    [TestCase("usfm3_1.sty", "liv5", true)]
    [TestCase("usfm3_1.sty", "erq", false)]
    [TestCase("usfm_sb3_1.sty", "erq", true)]
    [TestCase("usfm_sb3_1.sty", "liv5", false)]
    public void Constructor_Usfm31NameLoadsBundledSheet(string sheet, string marker, bool expected)
    {
        Assert.That(new UsfmStylesheet(sheet).GetTag(marker).StyleType != UsfmStyleType.Unknown, Is.EqualTo(expected));
    }

    [Test]
    public void GetTag_CentredIntroductionAndMarginParagraphTextTypes()
    {
        var stylesheet = new UsfmStylesheet("usfm.sty");
        Assert.That(stylesheet.GetTag("ipc").TextType, Is.EqualTo(UsfmTextType.Other));
        Assert.That(stylesheet.GetTag("mi3").TextType, Is.EqualTo(UsfmTextType.VerseText));
        Assert.That(stylesheet.GetTag("esb").TextType, Is.EqualTo(UsfmTextType.Other));
    }

    [Test]
    public void GetTag_TableCellsSixToTwelve()
    {
        foreach (string sheet in new[] { "usfm.sty", "usfm_sb.sty" })
        {
            var stylesheet = new UsfmStylesheet(sheet);
            foreach (string family in new[] { "th", "thr", "thc", "tc", "tcr", "tcc" })
            {
                for (int column = 6; column <= 12; column++)
                {
                    UsfmTag tag = stylesheet.GetTag(family + column);
                    Assert.That(tag.StyleType, Is.EqualTo(UsfmStyleType.Character), sheet + " " + family + column);
                    Assert.That(tag.TextType, Is.EqualTo(UsfmTextType.VerseText), sheet + " " + family + column);
                }
            }
        }
    }

    [Test]
    public void GetTag_Milestones()
    {
        foreach (string sheet in new[] { "usfm.sty", "usfm_sb.sty" })
        {
            var stylesheet = new UsfmStylesheet(sheet);
            Assert.That(stylesheet.GetTag("ts").StyleType, Is.EqualTo(UsfmStyleType.Milestone), sheet);
            UsfmTag start = stylesheet.GetTag("ts-s");
            Assert.That(start.StyleType, Is.EqualTo(UsfmStyleType.Milestone), sheet);
            Assert.That(start.EndMarker, Is.EqualTo("ts-e"), sheet);
            Assert.That(
                start.Attributes.Select(a => a.Name).Distinct(),
                Is.EquivalentTo(new[] { "sid", "eid" }),
                sheet
            );
            UsfmTag quote = stylesheet.GetTag("qt3-s");
            Assert.That(quote.EndMarker, Is.EqualTo("qt3-e"), sheet);
            Assert.That(quote.DefaultAttributeName, Is.EqualTo("who"), sheet);
            Assert.That(
                quote.Attributes.Select(a => a.Name).Distinct(),
                Is.EquivalentTo(new[] { "who", "sid", "eid" }),
                sheet
            );
        }
    }

    [Test]
    public void Tokenize_ExtendedNotesCloseExplicitly()
    {
        IReadOnlyList<UsfmToken> tokens = Tokenize(
            @"\p \v 1 Before \ef + \fr 1.1 \ft Study text\ef* middle \ex - \xo 1.1 \xt Gen 1.2\ex* after"
        );

        UsfmToken[] notes = [.. tokens.Where(t => t.Type == UsfmTokenType.Note)];
        Assert.That(notes.Select(t => t.Marker), Is.EqualTo(new[] { "ef", "ex" }));
        Assert.That(notes.Select(t => t.EndMarker), Is.EqualTo(new[] { "ef*", "ex*" }));
        Assert.That(tokens.Where(t => t.Type == UsfmTokenType.End).Select(t => t.Marker), Does.Contain("ef*"));
        Assert.That(tokens.Where(t => t.Type == UsfmTokenType.End).Select(t => t.Marker), Does.Contain("ex*"));
    }

    [Test]
    public void GetRows_ExtendedNoteTextIsNotVerseText()
    {
        TextRow[] rows = GetRows(
            @"\id MAT - Test
\c 1
\p
\v 1 Before \ef + \fr 1.1 \ft Study text\ef* middle \efe - \ft Study end text\efe* \ex + \xo 1.1 \xt Gen 1.2\ex* after
"
        );

        Assert.That(rows, Has.Length.EqualTo(1));
        Assert.That(rows[0].Text, Is.EqualTo("Before middle after"));
    }

    [Test]
    public void GetRows_MilestonesWithAttributes()
    {
        TextRow[] rows = GetRows(
            @"\id MAT - Test
\c 1
\p
\v 1 \ts-s |sid=""t1""\*First \qt2-s |sid=""q1"" who=""Jesus""\*said\qt2-e |eid=""q1""\* it.\ts-e |eid=""t1""\*
\ts\*
\v 2 Second.
"
        );

        Assert.That(rows.Select(r => r.Text), Is.EqualTo(new[] { "First said it.", "Second." }));

        IReadOnlyList<UsfmToken> tokens = Tokenize(
            @"\p \v 1 \qt2-s |sid=""q1"" who=""Jesus""\*said\qt2-e |eid=""q1""\* \ts\*"
        );
        UsfmToken start = tokens.Single(t => t.Marker == "qt2-s");
        Assert.That(start.Type, Is.EqualTo(UsfmTokenType.Milestone));
        Assert.That(start.Attributes.Select(a => a.Name + "=" + a.Value), Is.EqualTo(new[] { "sid=q1", "who=Jesus" }));
        Assert.That(tokens.Single(t => t.Marker == "qt2-e").Type, Is.EqualTo(UsfmTokenType.MilestoneEnd));
        Assert.That(tokens.Single(t => t.Marker == "ts").Type, Is.EqualTo(UsfmTokenType.Milestone));
    }

    [Test]
    public void GetRows_Sidebar()
    {
        TextRow[] rows = GetRows(
            @"\id MAT - Test
\c 1
\p
\v 1 Verse text.
\esb \cat people\cat*
\ms Sidebar heading
\p Sidebar text.
\esbe
\p
\v 2 More text.
"
        );

        Assert.That(rows.Select(r => r.Text), Is.EqualTo(new[] { "Verse text.", "More text." }));
    }

    [Test]
    public void GetRows_TableCellsSixToTwelve()
    {
        TextRow[] rows = GetRows(
            @"\id MAT - Test
\c 1
\p
\v 1 Intro
\tr \th6 a \thr7 b \thc8 c \th12 d
\tr \tc6 e \tcr9 f \tcc10 g \tc11 h \tcc12 i
\p
\v 2 Next
"
        );

        Assert.That(rows.Select(r => r.Text), Is.EqualTo(new[] { "Intro a b c d e f g h i", "Next" }));
        Assert.That(
            Tokenize(@"\tr \th6 a \tc12 b").Where(t => t.Type == UsfmTokenType.Character).Select(t => t.Marker),
            Is.EqualTo(new[] { "th6", "tc12" })
        );
    }

    [Test]
    public void Constructor_ProjectSheetWinsOverBundledSheet()
    {
        using var folder = new TempDirectory("UsfmStylesheetTests-" + Path.GetRandomFileName());
        string projectSheet = WriteFile(
            folder,
            "usfm.sty",
            @"\Marker p
\Name p - Paragraph
\StyleType Paragraph
\TextType VerseText
\TextProperties paragraph publishable vernacular

\Marker ef
\Endmarker ef*
\Name ef - project copy
\StyleType Character
\TextType VerseText
\TextProperties publishable vernacular
"
        );

        var stylesheet = new UsfmStylesheet(projectSheet);

        Assert.That(stylesheet.GetTag("ef").StyleType, Is.EqualTo(UsfmStyleType.Character));
        Assert.That(stylesheet.GetTag("ef").TextType, Is.EqualTo(UsfmTextType.VerseText));
        Assert.That(stylesheet.GetTag("esb").StyleType, Is.EqualTo(UsfmStyleType.Unknown));
        Assert.That(stylesheet.GetTag("th6").StyleType, Is.EqualTo(UsfmStyleType.Unknown));
    }

    [Test]
    public void Constructor_CustomSheetOverridesAddedEntries()
    {
        using var folder = new TempDirectory("UsfmStylesheetTests-" + Path.GetRandomFileName());
        string customSheet = WriteFile(
            folder,
            "custom.sty",
            @"\Marker ef
\TextType VerseText

\Marker mi1 -

\Marker esb
\StyleType Character
\Endmarker esb*

\Marker zproject
\StyleType Paragraph
\TextType Other
"
        );

        var stylesheet = new UsfmStylesheet("usfm.sty", customSheet);

        UsfmTag ef = stylesheet.GetTag("ef");
        Assert.That(ef.TextType, Is.EqualTo(UsfmTextType.VerseText));
        Assert.That(ef.StyleType, Is.EqualTo(UsfmStyleType.Note));
        Assert.That(ef.EndMarker, Is.EqualTo("ef*"));
        Assert.That(stylesheet.GetTag("mi1").StyleType, Is.EqualTo(UsfmStyleType.Unknown));
        Assert.That(stylesheet.GetTag("esb").StyleType, Is.EqualTo(UsfmStyleType.Character));
        Assert.That(stylesheet.GetTag("mi2").StyleType, Is.EqualTo(UsfmStyleType.Paragraph));
        Assert.That(stylesheet.GetTag("zproject").StyleType, Is.EqualTo(UsfmStyleType.Paragraph));
    }

    [TestCase(@"\ts \v 2 Second.", "First.", "\\ts\\*\r\n\\v 2 Second.")]
    [TestCase(@"\ts\v 2 Second.", "First.", "\\ts\\*\r\n\\v 2 Second.")]
    [TestCase("\\ts\r\n\\p\r\n\\v 2 Second.", "First.", "\\ts\\*\r\n\\p\r\n\\v 2 Second.")]
    [TestCase(@"\ts Third. \v 2 Second.", "First. Third.", "\\ts\\*Third.\r\n\\v 2 Second.")]
    [TestCase(@"\ts\* \v 2 Second.", "First.", "\\ts\\*\r\n\\v 2 Second.")]
    [TestCase(@"\ts-s\* \v 2 Second.", "First.", "\\ts-s\\*\r\n\\v 2 Second.")]
    [TestCase(@"\ts-s |sid=""x""\* \v 2 Second.", "First.", "\\ts-s |x\\*\r\n\\v 2 Second.")]
    public void Tokenize_TranslatorSectionBreakIsNotVerseText(string body, string first, string written)
    {
        const string Head = "\\id MAT\r\n\\c 1\r\n\\p\r\n\\v 1 First. ";
        foreach (string sheet in new[] { "usfm.sty", "usfm_sb.sty" })
        {
            var tokenizer = new UsfmTokenizer(new UsfmStylesheet(sheet));

            TextRow[] rows = GetRows(Head + body, sheet);

            Assert.That(rows.Select(r => r.Text), Is.EqualTo(new[] { first, "Second." }), sheet);
            Assert.That(
                tokenizer.Detokenize(tokenizer.Tokenize(Head + body)),
                Is.EqualTo(Head + written + "\r\n"),
                sheet
            );
        }
    }

    [Test]
    public void Tokenize_BareTranslatorSectionBreakAtEndOfFile()
    {
        const string Usfm = "\\id MAT\r\n\\c 1\r\n\\p\r\n\\v 1 First.\r\n\\ts";
        var tokenizer = new UsfmTokenizer();

        Assert.That(GetRows(Usfm).Select(r => r.Text), Is.EqualTo(new[] { "First." }));
        Assert.That(tokenizer.Tokenize(Usfm)[^1].Type, Is.EqualTo(UsfmTokenType.Milestone));
        Assert.That(
            tokenizer.Detokenize(tokenizer.Tokenize(Usfm)),
            Is.EqualTo("\\id MAT\r\n\\c 1\r\n\\p\r\n\\v 1 First. \\ts\\*\r\n")
        );
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Tokenize_UnclosedTranslatorSectionBreakWithAttributesStaysText(bool preserveWhitespace)
    {
        const string Usfm = "\\id MAT\r\n\\c 1\r\n\\p\r\n\\v 1 First. \\ts |sid=\"x\"\r\n\\v 2 Second.\r\n";
        var tokenizer = new UsfmTokenizer();

        IReadOnlyList<UsfmToken> tokens = tokenizer.Tokenize(Usfm, preserveWhitespace);

        Assert.That(tokens.Where(t => t.Type == UsfmTokenType.Milestone), Is.Empty);
        Assert.That(GetRows(Usfm).Select(r => r.Text), Is.EqualTo(new[] { "First. \\ts|sid=\"x\"", "Second." }));
        Assert.That(tokenizer.Detokenize(tokens, preserveWhitespace), Does.Not.Contain("\\*"));
    }

    [Test]
    public void Tokenize_BareTranslatorSectionBreakRoundTripsWithPreservedWhitespace()
    {
        const string Usfm = "\\id MAT\r\n\\c 1\r\n\\p\r\n\\v 1 First. \\ts\r\n\\v 2 Second.\r\n";
        var tokenizer = new UsfmTokenizer();

        string result = tokenizer.Detokenize(
            tokenizer.Tokenize(Usfm, preserveWhitespace: true),
            tokensHaveWhitespace: true
        );

        Assert.That(result, Is.EqualTo(Usfm.Replace("\\ts", "\\ts\\*")));
    }

    [Test]
    public void GetRows_OtherUnclosedMilestoneStaysText()
    {
        TextRow[] rows = GetRows("\\id MAT\n\\c 1\n\\p\n\\v 1 First. \\qt-s who\n\\v 2 Second.");

        Assert.That(rows.Select(r => r.Text), Is.EqualTo(new[] { "First. \\qt-s who", "Second." }));
    }

    [TestCase(@"\ef + \ft Note \v 2 Second.", "First.")]
    [TestCase(@"\ef + \ef* After. \v 2 Second.", "First. After.")]
    public void GetRows_UnclosedAndEmptyStudyFootnotesKeepTheNextVerse(string body, string first)
    {
        string usfm = "\\id MAT\r\n\\c 1\r\n\\p\r\n\\v 1 First. " + body;
        var tokenizer = new UsfmTokenizer();

        Assert.That(GetRows(usfm).Select(r => r.Text), Is.EqualTo(new[] { first, "Second." }));
        Assert.That(tokenizer.Detokenize(tokenizer.Tokenize(usfm)), Does.Contain("\\v 2 Second."));
    }

    [Test]
    public void GetRows_UnclosedSidebarRunsToTheNextChapter()
    {
        const string Head = "\\id MAT\n\\c 1\n\\p\n\\v 1 First.\n\\esb\n\\p Side.\n";

        TextRow[] inChapter = GetRows(Head + "\\v 2 Second.");
        TextRow[] acrossChapters = GetRows(Head + "\\c 2\n\\p\n\\v 1 Next.");

        Assert.That(inChapter.Select(r => (r.Ref.ToString(), r.Text)), Is.EqualTo(new[] { ("MAT 1:2", "") }));
        Assert.That(
            acrossChapters.Select(r => (r.Ref.ToString(), r.Text)),
            Is.EqualTo(new[] { ("MAT 1:1", "First."), ("MAT 2:1", "Next.") })
        );
    }

    private static string WriteFile(TempDirectory folder, string fileName, string contents)
    {
        string file = Path.Combine(folder.Path, fileName);
        File.WriteAllText(file, contents);
        return file;
    }

    private static IReadOnlyList<UsfmToken> Tokenize(string usfm) => new UsfmTokenizer().Tokenize(usfm);

    private static TextRow[] GetRows(string usfm, string sheet = "usfm.sty")
    {
        var text = new UsfmMemoryText(
            new UsfmStylesheet(sheet),
            Encoding.UTF8,
            "MAT",
            usfm.Trim().ReplaceLineEndings("\r\n") + "\r\n"
        );
        return [.. text.GetRows()];
    }
}
