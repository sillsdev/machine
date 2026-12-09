namespace SIL.Machine.Corpora;

using NUnit.Framework;
using SIL.Machine.Tokenization;
using SIL.Machine.Translation;

[TestFixture]
public class PlaceMarkersUsfmUpdateBlockHandlerTests
{
    private static readonly LatinWordTokenizer Tokenizer = new LatinWordTokenizer();

    [Test]
    public void UpdateUsfm_ParagraphMarkers()
    {
        string source = "This is the first paragraph. This text is in English, and this test is for paragraph markers.";
        string updateRows =
            "Este es el primer párrafo. Este texto está en inglés y esta prueba es para marcadores de párrafo.";
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(updateRows).ToList(),
            alignment: ToWordAlignmentMatrix(
                "0-0 1-1 2-2 3-3 4-4 5-5 6-6 7-7 8-8 9-9 10-10 12-11 13-12 14-13 15-14 16-15 17-18 18-16 19-19"
            ),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                updateRows,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 This is the first paragraph.
\p This text is in English,
\p and this test is for paragraph markers.
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 Este es el primer párrafo.
\p Este texto está en inglés
\p y esta prueba es para marcadores de párrafo.
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_StyleMarkers()
    {
        string source = "This is the first sentence. This text is in English, and this test is for style markers.";
        string updateRows =
            "Esta es la primera oración. Este texto está en inglés y esta prueba es para marcadores de estilo.";
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(updateRows).ToList(),
            alignment: ToWordAlignmentMatrix(
                "0-0 1-1 2-2 3-3 4-4 5-5 6-6 7-7 8-8 9-9 10-10 12-11 13-12 14-13 15-14 16-15 17-18 18-16 19-19"
            ),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                updateRows,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 This is the \w first\w* sentence. This text is in \w English\w*, and this test is \w for\w* style markers.
";

        string target = UpdateUsfm(
            rows,
            usfm,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 Esta es la \w primera\w* oración. Este texto está en \w inglés\w* y esta prueba es \w para\w* marcadores de estilo.
";

        AssertUsfmEquals(target, result);

        alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(updateRows).ToList(),
            alignment: ToWordAlignmentMatrix(
                "0-0 1-1 2-2 3-3 4-4 5-5 6-6 7-7 8-8 9-9 10-10 12-11 13-12 14-13 15-14 16-15 17-18 18-16 19-19"
            ),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                updateRows,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];

        target = UpdateUsfm(
            rows,
            usfm,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        result =
            @"\id MAT
\c 1
\v 1 Esta es la primera oración. Este texto está en inglés y esta prueba es para marcadores de estilo.
";

        AssertUsfmEquals(target, result);
    }

    // NOTE: Not currently updating embeds, will need to change test when we do
    [Test]
    public void UpdateUsfm_EmbedMarkers()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(ScrRef("MAT 1:1"), "New verse 1"),
            new UpdateUsfmRow(ScrRef("MAT 1:2"), "New verse 2"),
            new UpdateUsfmRow(ScrRef("MAT 1:3"), "New verse 3"),
            new UpdateUsfmRow(ScrRef("MAT 1:4"), "New verse 4"),
            new UpdateUsfmRow(ScrRef("MAT 1:4/1:f"), "New embed text"),
            new UpdateUsfmRow(ScrRef("MAT 1:5"), "New verse 5"),
            new UpdateUsfmRow(ScrRef("MAT 1:6"), "New verse 6"),
            new UpdateUsfmRow(ScrRef("MAT 1:6/1:f"), "New verse 6 embed text"),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 \f \fr 1.1 \ft Some note \f*Start of sentence embed
\v 2 Middle of sentence \f \fr 1.2 \ft Some other note \f*embed
\v 3 End of sentence embed\f \fr 1.3 \ft A third note \f*
\v 4 Updated embed\f \fr 1.4 \ft A fourth note \f*
\v 5 Embed with style markers \f \fr 1.5 \ft A \+w stylish\+w* note \f*
\v 6 Updated embed with style markers \f \fr 1.6 \ft Another \+w stylish\+w* note \f*
";

        string target = UpdateUsfm(
            rows,
            usfm,
            embedBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 New verse 1 \f \fr 1.1 \ft Some note \f*
\v 2 New verse 2 \f \fr 1.2 \ft Some other note \f*
\v 3 New verse 3 \f \fr 1.3 \ft A third note \f*
\v 4 New verse 4 \f \fr 1.4 \ft A fourth note \f*
\v 5 New verse 5 \f \fr 1.5 \ft A \+w stylish\+w* note \f*
\v 6 New verse 6 \f \fr 1.6 \ft Another \+w stylish\+w* note \f*
";

        AssertUsfmEquals(target, result);

        target = UpdateUsfm(
            rows,
            usfm,
            embedBehavior: UpdateUsfmMarkerBehavior.Strip,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        result =
            @"\id MAT
\c 1
\v 1 New verse 1
\v 2 New verse 2
\v 3 New verse 3
\v 4 New verse 4
\v 5 New verse 5
\v 6 New verse 6
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_TrailingEmptyParagraphs()
    {
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: ["Verse", "1"],
            translationTokens: ["New", "verse", "1"],
            alignment: ToWordAlignmentMatrix("0-1 1-2"),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "New verse 1",
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 \f embed 1 \f*Verse 1
\p
\b
\q1 \f embed 2 \f*
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 New verse 1 \f embed 1 \f*\f embed 2 \f*
\p
\b
\q1
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_Headers()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "X Y Z",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["A", "B", "C"],
                            translationTokens: ["X", "Y", "Z"],
                            alignment: ToWordAlignmentMatrix("0-0 1-1 2-2"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
            new UpdateUsfmRow(
                ScrRef("MAT 1:2"),
                "X",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["A"],
                            translationTokens: ["X"],
                            alignment: ToWordAlignmentMatrix("0-0"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
            new UpdateUsfmRow(ScrRef("MAT 1:3"), "Y"),
            new UpdateUsfmRow(ScrRef("MAT 1:3/1:s1"), "Updated header"),
        ];
        string usfm =
            @"\id MAT
\c 1
\s1 Start of chapter header
\p
\v 1 A
\p B
\s1 Mid-verse header
\p C
\s1 Header between verse text and empty end-of-verse paragraphs
\p
\p
\p
\s1 Header after all verse paragraphs
\p
\v 2 A
\s1 Header followed by a reference
\r (reference)
\p
\v 3 B
\s1 Header to be updated
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\s1 Start of chapter header
\p
\v 1 X
\p Y
\s1 Mid-verse header
\p Z
\s1 Header between verse text and empty end-of-verse paragraphs
\p
\p
\p
\s1 Header after all verse paragraphs
\p
\v 2 X
\s1 Header followed by a reference
\r (reference)
\p
\v 3 Y
\s1 Updated header
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_ConsecutiveMarkers()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "New verse 1 WORD",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["Old", "verse", "1", "word"],
                            translationTokens: ["New", "verse", "1", "WORD"],
                            alignment: ToWordAlignmentMatrix("0-0 1-1 2-2 3-3"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
                        )
                    },
                }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 Old verse 1
\p \qt \+w word\+w*\qt*
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 New verse 1
\p \qt \+w WORD\+w*\qt*
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_VerseRanges()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                [.. Enumerable.Range(1, 5).Select(i => ScriptureRef.Parse($"MAT 1:{i}"))],
                "New verse range text new paragraph 2",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["Verse", "range", "old", "paragraph", "2"],
                            translationTokens: ["New", "verse", "range", "text", "new", "paragraph", "2"],
                            alignment: ToWordAlignmentMatrix("0-1 1-2 2-4 3-5 4-6"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1-5 Verse range
\p old paragraph 2
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1-5 New verse range text
\p new paragraph 2
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_NoUpdate()
    {
        //Strip paragraphs
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "New paragraph 1 New paragraph 2",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["Old", "paragraph", "1", "Old", "paragraph", "2"],
                            translationTokens: ["New", "paragraph", "1", "New", "paragraph", "2"],
                            alignment: ToWordAlignmentMatrix("0-0 1-1 2-2 3-3 4-4 5-5"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Strip,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 Old paragraph 1
\p Old paragraph 2
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Strip,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 New paragraph 1 New paragraph 2
";

        AssertUsfmEquals(target, result);

        //No alignment
        rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "New paragraph 1 New paragraph 2",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: [],
                            translationTokens: [],
                            alignment: ToWordAlignmentMatrix(""),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
        ];

        target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        result =
            @"\id MAT
\c 1
\v 1 New paragraph 1 New paragraph 2
\p
";

        AssertUsfmEquals(target, result);

        // No text update
        rows = [];
        target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        result =
            @"\id MAT
\c 1
\v 1 Old paragraph 1
\p Old paragraph 2
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_SplitTokens()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "words split words split words split",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["words", "split", "words", "split", "words", "split"],
                            translationTokens: ["words", "split", "words", "split", "words", "split"],
                            alignment: ToWordAlignmentMatrix("0-0 1-1 2-2 3-3 4-4 5-5"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 words spl
\p it words spl
\p it words split
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 words split
\p words split
\p words split
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_NoText()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: [],
                            translationTokens: [],
                            alignment: ToWordAlignmentMatrix(""),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
                        )
                    },
                }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 \w \w*
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1  \w \w*
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_ConsecutiveSubstring()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "string ring",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["string", "ring"],
                            translationTokens: ["string", "ring"],
                            alignment: ToWordAlignmentMatrix("0-0 1-1"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 string
\p ring
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 string
\p ring
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_VersesOutOfOrder()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "new verse 1 new paragraph 2",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["verse", "1", "paragraph", "2"],
                            translationTokens: ["new", "verse", "1", "new", "paragraph", "2"],
                            alignment: ToWordAlignmentMatrix("0-1 1-2 2-4 3-5"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
            new UpdateUsfmRow(
                ScrRef("MAT 1:2"),
                "new verse 2",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["verse", "2"],
                            translationTokens: ["new", "verse", "2"],
                            alignment: ToWordAlignmentMatrix("0-1 1-2"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                            styleBehavior: UpdateUsfmMarkerBehavior.Strip
                        )
                    },
                }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 2 verse 2
\v 1 verse 1
\p paragraph 2
";

        IReadOnlyList<PlaceMarkersAlignmentInfo> alignInfo = [];

        string target = UpdateUsfm(
            rows,
            usfm,
            textBehavior: UpdateUsfmTextBehavior.StripExisting,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 2 new verse 2
\v 1 new verse 1
\p new paragraph 2
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_StripParagraphsWithHeaders()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "new verse 1 new paragraph 2",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        new PlaceMarkersAlignmentInfo(
                            sourceTokens: ["verse", "1", "paragraph", "2"],
                            translationTokens: ["new", "verse", "1", "new", "paragraph", "2"],
                            alignment: ToWordAlignmentMatrix("0-1 1-2 2-4 3-5"),
                            paragraphBehavior: UpdateUsfmMarkerBehavior.Strip,
                            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
                        )
                    },
                }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 verse 1
\s header
\p paragraph 2
\v 2 verse 2
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Strip,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 new verse 1 new paragraph 2
\s header
\p
\v 2 verse 2
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_SupportVerseZero()
    {
        // Note: Verse 0 has an empty paragraph as the paragraph occurs before verse text,
        // so is not included in the verse text as it is for the paragraphs for the other verses.
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(ScrRef("MAT 1:0"), "New verse 0"),
            new UpdateUsfmRow(ScrRef("MAT 1:0/1:mt"), "New book header"),
            new UpdateUsfmRow(ScrRef("MAT 1:0/2:s"), "New chapter header"),
            new UpdateUsfmRow(ScrRef("MAT 1:0/3:p"), ""),
            new UpdateUsfmRow(ScrRef("MAT 1:0/4:ms"), "New major section header"),
            new UpdateUsfmRow(ScrRef("MAT 1:0/5:s"), "New section header 1"),
            new UpdateUsfmRow(ScrRef("MAT 1:1"), "New verse 1"),
            new UpdateUsfmRow(ScrRef("MAT 1:1/1:s"), "New section header 2"),
            new UpdateUsfmRow(ScrRef("MAT 1:2"), "New verse 2"),
            new UpdateUsfmRow(ScrRef("MAT 1:3"), "New verse 3"),
        ];
        string usfm =
            @"\id MAT
\mt Old book header
\c 1
\s Old chapter header
\p
\v 0 Old verse 0
\ms Old major section header
\s Old section header 1
\p
\v 1 Old verse 1
\s Old section header 2
\p
\v 2 Old verse 2
\v 3 Old verse 3
";

        string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

        string result =
            @"\id MAT
\mt New book header
\c 1
\s New chapter header
\p
\v 0 New verse 0
\ms New major section header
\s New section header 1
\p
\v 1 New verse 1
\s New section header 2
\p
\v 2 New verse 2
\v 3 New verse 3
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_AdjustmentOfPlacedParagraphMarker()
    {
        string source = "This is the first paragraph. This text is in English and this test is for paragraph markers.";
        string updateRows =
            "Este es el primer párrafo. Este texto está en inglés, y esta prueba es para marcadores de párrafo.";
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(updateRows).ToList(),
            alignment: ToWordAlignmentMatrix(
                "0-0 1-1 2-2 3-3 4-4 5-5 6-6 7-7 8-8 9-9 10-10 11-11 11-12 12-13 13-14 14-15 15-16 16-19 17-17 18-20"
            ),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                updateRows,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 This is the first paragraph.
\p This text is in English
\p and this test is for paragraph markers.
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 Este es el primer párrafo.
\p Este texto está en inglés,
\p y esta prueba es para marcadores de párrafo.
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_UnclosedStyleMarkerInNonVerseParagraph()
    {
        string source = "(A)";
        string pretranslation = "(A translated)";
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(pretranslation).ToList(),
            alignment: ToWordAlignmentMatrix("0-0 1-1 2-2"),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("PSA 119:0/1:d"),
                pretranslation,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
            new UpdateUsfmRow(ScrRef("PSA 119:1"), "New verse 1"),
        ];
        string usfm =
            @"\id PSA
\c 119
\d \bd (A)
\q1
\v 1 Verse 1
";

        string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

        string result =
            @"\id PSA
\c 119
\d (A translated)
\q1
\v 1 New verse 1
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_UnmatchedEndMarker()
    {
        string source = "Section header";
        string pretranslation = "New section header";
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(pretranslation).ToList(),
            alignment: ToWordAlignmentMatrix("0-1 1-2"),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:0/1:s"),
                pretranslation,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
            new UpdateUsfmRow(ScrRef("MAT 1:1"), "New verse 1"),
        ];
        string usfm =
            @"\id MAT
\c 1
\s Section header\it*
\p
\v 1 Verse 1
";

        string target = UpdateUsfm(
            rows,
            usfm,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\s New section header
\p
\v 1 New verse 1
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_MultipleTextRowsInVerseRangesAreUpdated()
    {
        PlaceMarkersAlignmentInfo firstAlignInfo = CreateAlignmentInfo(
            "This is the first part.",
            "Esta es la primera parte.",
            "0-0 1-1 2-2 3-3 4-4 5-5"
        );
        PlaceMarkersAlignmentInfo secondAlignInfo = CreateAlignmentInfo(
            "This is the second part.",
            "Esta es la segunda parte.",
            "0-0 1-1 2-2 3-3 4-4 5-5"
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "Esta es la primera parte.",
                new Dictionary<string, object> { { "alignment_info", firstAlignInfo } }
            ),
            new UpdateUsfmRow(
                ScrRef("MAT 1:2"),
                "Esta es la segunda parte.",
                new Dictionary<string, object> { { "alignment_info", secondAlignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1-2 This is the first part.
\p This is the second part.
";

        string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

        string result =
            @"\id MAT
\c 1
\v 1-2 Esta es la primera parte.
\p Esta es la segunda parte.
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_MarkerBehaviorDisagreesWithAlignmentInfo()
    {
        string source = "Section header";
        string pretranslation = "New section header";
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(pretranslation).ToList(),
            alignment: ToWordAlignmentMatrix("0-1 1-2"),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:0/1:s"),
                pretranslation,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
            new UpdateUsfmRow(ScrRef("MAT 1:1"), "New verse 1"),
        ];
        string usfm =
            @"\id MAT
\c 1
\s Section \it header\it*
\p
\v 1 Verse 1
";

        string target = UpdateUsfm(
            rows,
            usfm,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\s New section header
\p
\v 1 New verse 1
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_OtherElementsDoNotAffectEmbedPlacement()
    {
        string source = "This is the first part. This is the second part.";
        string pretranslation = "Esta es la primera parte. Esta es la segunda parte.";
        string result =
            @"\id MAT
\c 1
\v 1 Esta es la primera parte. Esta es la segunda parte. \f + \ft Footnote\f*
\q1
\q2
";
        foreach (string milestone in new[] { "", @" \ts-s\*" })
        {
            PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
                sourceTokens: Tokenizer.Tokenize(source).ToList(),
                translationTokens: Tokenizer.Tokenize(pretranslation).ToList(),
                alignment: ToWordAlignmentMatrix("0-0 1-1 2-2 3-3 4-4 5-5 6-6 7-7 8-8 9-9 10-10"),
                paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
                styleBehavior: UpdateUsfmMarkerBehavior.Strip
            );
            IReadOnlyList<UpdateUsfmRow> rows =
            [
                new UpdateUsfmRow(
                    ScrRef("MAT 1:1"),
                    pretranslation,
                    new Dictionary<string, object> { { "alignment_info", alignInfo } }
                ),
            ];
            string usfm =
                "\\id MAT\n\\c 1\n"
                + "\\v 1 This is the first part. This is the second part.\\f + \\ft Footnote\\f*\n"
                + $"\\q1{milestone}\n\\q2\n";

            string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

            AssertUsfmEquals(target, result);
        }
    }

    [Test]
    public void UpdateBlock_AnusvaraTokenization()
    {
        // The anusvara ("ं") is the third to last character in the update rows string
        string source =
            "Like the crushing of my bones, my enemies taunt me, while they say to me all day long, “Where is your God?”";
        string updateRows =
            "\"कब च तेरु परमेश्वर?\" इन सवालों के मेरे दूसरे ताना मि पर मरदिन, हर बगत इन लगदु जन व मेरे सर पे ते कटदिन नह ं। ";
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: [.. Tokenizer.Tokenize(source)],
            translationTokens: [.. Tokenizer.Tokenize(updateRows)],
            alignment: ToWordAlignmentMatrix(
                "0-0 1-1 2-2 3-3 4-4 5-5 6-6 7-7 8-8 9-9 10-10 11-11 12-12 13-13 14-14 15-15 16-16 17-17 18-18 19-19 20-20 21-21 22-22 23-23 24-24 24-25 25-26 26-27 26-28 26-29 27-30"
            ),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("PSA 42:10"),
                updateRows,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id PSA
\c 42
\q1
\v 10 Like the crushing of my bones, my enemies taunt me,
\q2 while they say to me all day long, “Where is your God?”
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id PSA
\c 42
\q1
\v 10 ""कब च तेरु परमेश्वर?"" इन सवालों के मेरे दूसरे
\q2 ताना मि पर मरदिन, हर बगत इन लगदु जन व मेरे सर पे ते कटदिन नह ं।
";

        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_VerseRangeWithEmptyTrailingRow()
    {
        PlaceMarkersAlignmentInfo alignInfo = CreateAlignmentInfo(
            "This is the first part. This is the second part.",
            "Esta es la primera parte. Esta es la segunda parte.",
            "0-0 1-1 2-2 3-3 4-4 5-5 6-6 7-7 8-8 9-9 10-10 11-11"
        );
        PlaceMarkersAlignmentInfo emptyAlignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: [],
            translationTokens: [],
            alignment: ToWordAlignmentMatrix(""),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        string usfm =
            @"\id MAT
\c 1
\v 1-2 This is the first part.
\p This is the second part.
";
        string result =
            @"\id MAT
\c 1
\v 1-2 Esta es la primera parte.
\p Esta es la segunda parte.
";

        foreach (
            UpdateUsfmRow emptyRow in new[]
            {
                new UpdateUsfmRow(
                    ScrRef("MAT 1:2"),
                    "",
                    new Dictionary<string, object> { { "alignment_info", emptyAlignInfo } }
                ),
                new UpdateUsfmRow(ScrRef("MAT 1:2"), ""),
            }
        )
        {
            IReadOnlyList<UpdateUsfmRow> rows =
            [
                new UpdateUsfmRow(
                    ScrRef("MAT 1:1"),
                    "Esta es la primera parte. Esta es la segunda parte.",
                    new Dictionary<string, object> { { "alignment_info", alignInfo } }
                ),
                emptyRow,
            ];
            string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);
            AssertUsfmEquals(target, result);
        }
    }

    [Test]
    public void UpdateUsfm_RowsWithTheSameAlignmentInfoAreEachMerged()
    {
        PlaceMarkersAlignmentInfo alignInfo = CreateAlignmentInfo("Amen.", "Amén.", "0-0 1-1");
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "Amén.",
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
            new UpdateUsfmRow(
                ScrRef("MAT 1:2"),
                "Amén.",
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1-2 Amen.
\p Amen.
";

        string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

        string result =
            @"\id MAT
\c 1
\v 1-2 Amén.
\p Amén.
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_RowWithoutAlignmentInfoIsNotPlaced()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "Esta es la primera parte.",
                new Dictionary<string, object>
                {
                    {
                        "alignment_info",
                        CreateAlignmentInfo(
                            "This is the first part.",
                            "Esta es la primera parte.",
                            "0-0 1-1 2-2 3-3 4-4 5-5"
                        )
                    },
                }
            ),
            new UpdateUsfmRow(ScrRef("MAT 1:2"), "Esta es la segunda parte."),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1-2 This is the first part.
\p This is the second part.
";

        string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

        string result =
            @"\id MAT
\c 1
\v 1-2 Esta es la primera parte. Esta es la segunda parte.
\p
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_EndStyleMarkerFollowsStartMarker()
    {
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize("This is the big dog.").ToList(),
            translationTokens: Tokenizer.Tokenize("Este es el perro grande.").ToList(),
            alignment: ToWordAlignmentMatrix("0-0 1-1 2-2 3-4 4-3 5-5"),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "Este es el perro grande.",
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 This is the \w big\w* dog.
";

        string target = UpdateUsfm(
            rows,
            usfm,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result =
            @"\id MAT
\c 1
\v 1 Este es el \w perro\w* grande.
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void GetBlockAlignmentInfo_ShiftsLaterRowsByTokenCounts()
    {
        var block = new UsfmUpdateBlock(
            ScrRef("MAT 1:1", "MAT 1:2", "MAT 1:3"),
            rows:
            [
                new UsfmUpdateBlockRow(
                    "x y .",
                    new Dictionary<string, object>
                    {
                        { "alignment_info", CreateAlignmentInfo("a b", "x y .", "0-0 1-1") },
                    }
                ),
                new UsfmUpdateBlockRow(""),
                new UsfmUpdateBlockRow(
                    "z w v",
                    new Dictionary<string, object>
                    {
                        { "alignment_info", CreateAlignmentInfo("c d", "z w v", "0-0 1-2") },
                    }
                ),
            ]
        );

        PlaceMarkersAlignmentInfo info = PlaceMarkersUsfmUpdateBlockHandler.GetBlockAlignmentInfo(
            block,
            PlaceMarkersUsfmUpdateBlockHandler.GetRowAlignmentInfos(block)
        );

        Assert.That(info.SourceTokens, Is.EqualTo(new[] { "a", "b", "c", "d" }));
        Assert.That(info.TranslationTokens, Is.EqualTo(new[] { "x", "y", ".", "z", "w", "v" }));
        Assert.That(
            info.Alignment.ValueEquals(new WordAlignmentMatrix(4, 6, new[] { (0, 0), (1, 1), (2, 3), (3, 5) })),
            Is.True
        );
    }

    [Test]
    public void GetBlockAlignmentInfo_RejectsAlignedWordPairOutsideRowTokens()
    {
        var block = new UsfmUpdateBlock(
            ScrRef("MAT 1:1"),
            rows:
            [
                new UsfmUpdateBlockRow(
                    "x y",
                    new Dictionary<string, object>
                    {
                        { "alignment_info", CreateAlignmentInfo("a b", "x y", "0-0 1-5") },
                    }
                ),
            ]
        );

        Assert.Throws<UsfmUpdateBlockHandlerException>(() =>
            PlaceMarkersUsfmUpdateBlockHandler.GetBlockAlignmentInfo(
                block,
                PlaceMarkersUsfmUpdateBlockHandler.GetRowAlignmentInfos(block)
            )
        );
    }

    [Test]
    public void UpdateUsfm_AlignmentIsNotCheckedWhenAlignmentInfoBehaviorsLeaveNothingToPlace()
    {
        // The updater keeps the paragraph marker that the info strips, and pair 1-9 is outside the tokens
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize("One two. Three.").ToList(),
            translationTokens: Tokenizer.Tokenize("Uno dos. Tres.").ToList(),
            alignment: ToWordAlignmentMatrix("0-0 1-9"),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Strip,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "Uno dos. Tres.",
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 One two.
\p Three.
";

        string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

        string result =
            @"\id MAT
\c 1
\v 1 Uno dos. Tres.
\p
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void GetBlockAlignmentInfo_ShiftsLaterRowsPastEarlierTokens()
    {
        var block = new UsfmUpdateBlock(
            ScrRef("MAT 1:1", "MAT 1:2"),
            rows:
            [
                new UsfmUpdateBlockRow("x y", AlignmentMetadata("a b", "x y", "0-0 1-1")),
                new UsfmUpdateBlockRow("z w v", AlignmentMetadata("c d", "z w v", "0-0 1-2")),
            ]
        );

        PlaceMarkersAlignmentInfo? info = GetAlignmentInfo(block);

        Assert.That(info, Is.Not.Null);
        Assert.That(info!.SourceTokens, Is.EqualTo(new[] { "a", "b", "c", "d" }));
        Assert.That(info.TranslationTokens, Is.EqualTo(new[] { "x", "y", "z", "w", "v" }));
        Assert.That(
            info.Alignment.ValueEquals(new WordAlignmentMatrix(4, 5, new[] { (0, 0), (1, 1), (2, 2), (3, 4) })),
            Is.True
        );
    }

    [Test]
    public void GetBlockAlignmentInfo_ShiftsByTokenCountRatherThanMatrixSize()
    {
        // The first row's matrix omits its unaligned final token, so it is narrower than the row's tokens
        var block = new UsfmUpdateBlock(
            ScrRef("MAT 1:1", "MAT 1:2"),
            rows:
            [
                new UsfmUpdateBlockRow("x y .", AlignmentMetadata("a b", "x y .", "0-0 1-1")),
                new UsfmUpdateBlockRow("z w v", AlignmentMetadata("c d", "z w v", "0-0 1-2")),
            ]
        );

        PlaceMarkersAlignmentInfo? info = GetAlignmentInfo(block);

        Assert.That(info, Is.Not.Null);
        Assert.That(info!.TranslationTokens, Is.EqualTo(new[] { "x", "y", ".", "z", "w", "v" }));
        Assert.That(
            info.Alignment.ValueEquals(new WordAlignmentMatrix(4, 6, new[] { (0, 0), (1, 1), (2, 3), (3, 5) })),
            Is.True
        );
    }

    [Test]
    public void GetBlockAlignmentInfo_IgnoresRowsWithoutText()
    {
        var block = new UsfmUpdateBlock(
            ScrRef("MAT 1:1", "MAT 1:2", "MAT 1:3"),
            rows:
            [
                new UsfmUpdateBlockRow("x y", AlignmentMetadata("a b", "x y", "0-0 1-1")),
                new UsfmUpdateBlockRow(""),
                new UsfmUpdateBlockRow("z w v", AlignmentMetadata("c d", "z w v", "0-0 1-2")),
            ]
        );

        PlaceMarkersAlignmentInfo? info = GetAlignmentInfo(block);

        Assert.That(info, Is.Not.Null);
        Assert.That(info!.SourceTokens, Is.EqualTo(new[] { "a", "b", "c", "d" }));
        Assert.That(info.TranslationTokens, Is.EqualTo(new[] { "x", "y", "z", "w", "v" }));
        Assert.That(
            info.Alignment.ValueEquals(new WordAlignmentMatrix(4, 5, new[] { (0, 0), (1, 1), (2, 2), (3, 4) })),
            Is.True
        );
    }

    [Test]
    public void GetBlockAlignmentInfo_ShiftsLaterRowsPastRowsWithoutAlignedWords()
    {
        var block = new UsfmUpdateBlock(
            ScrRef("MAT 1:1", "MAT 1:2", "MAT 1:3"),
            rows:
            [
                new UsfmUpdateBlockRow("x y", AlignmentMetadata("a b", "x y", "0-0 1-1")),
                new UsfmUpdateBlockRow("u t", AlignmentMetadata("e f", "u t", "")),
                new UsfmUpdateBlockRow("z w v", AlignmentMetadata("c d", "z w v", "0-0 1-2")),
            ]
        );

        PlaceMarkersAlignmentInfo? info = GetAlignmentInfo(block);

        Assert.That(info, Is.Not.Null);
        Assert.That(info!.SourceTokens, Is.EqualTo(new[] { "a", "b", "e", "f", "c", "d" }));
        Assert.That(info.TranslationTokens, Is.EqualTo(new[] { "x", "y", "u", "t", "z", "w", "v" }));
        Assert.That(
            info.Alignment.ValueEquals(new WordAlignmentMatrix(6, 7, new[] { (0, 0), (1, 1), (4, 4), (5, 6) })),
            Is.True
        );
    }

    [Test]
    public void GetBlockAlignmentInfo_RejectsAlignedWordPairOutsideTokensOfSingleRow()
    {
        var block = new UsfmUpdateBlock(
            ScrRef("MAT 1:1"),
            rows: [new UsfmUpdateBlockRow("x y", AlignmentMetadata("a b", "x y", "0-0 1-5"))]
        );

        var ex = Assert.Throws<UsfmUpdateBlockHandlerException>(() => GetAlignmentInfo(block));
        Assert.That(ex!.Message, Does.Contain("1-5"));
    }

    [Test]
    public void GetBlockAlignmentInfo_RejectsAlignedWordPairOutsideTokensOfMergedRow()
    {
        var block = new UsfmUpdateBlock(
            ScrRef("MAT 1:1", "MAT 1:2"),
            rows:
            [
                new UsfmUpdateBlockRow("x y", AlignmentMetadata("a b", "x y", "0-0 2-1")),
                new UsfmUpdateBlockRow("z w", AlignmentMetadata("c d", "z w", "0-0 1-1")),
            ]
        );

        var ex = Assert.Throws<UsfmUpdateBlockHandlerException>(() => GetAlignmentInfo(block));
        Assert.That(ex!.Message, Does.Contain("2-1"));
    }

    [Test]
    public void UpdateUsfm_SingleRowWithoutAlignmentInfoIsNotPlaced()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(ScrRef("MAT 1:1"), "Esta es la primera parte. Esta es la segunda parte."),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 This is the first part.
\p This is the second part.
";

        string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

        string result =
            @"\id MAT
\c 1
\v 1 Esta es la primera parte. Esta es la segunda parte.
\p
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_AlignedRowsWithRowWithoutAlignmentInfoAreNotPlaced()
    {
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                "Esta es la primera parte.",
                AlignmentMetadata("This is the first part.", "Esta es la primera parte.", "0-0 1-1 2-2 3-3 4-4 5-5")
            ),
            new UpdateUsfmRow(
                ScrRef("MAT 1:2"),
                "Esta es la segunda parte.",
                AlignmentMetadata("This is the second part.", "Esta es la segunda parte.", "0-0 1-1 2-2 3-3 4-4 5-5")
            ),
            new UpdateUsfmRow(ScrRef("MAT 1:3"), "Esta es la tercera parte."),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1-3 This is the first part.
\p This is the second part. This is the third part.
";

        string target = UpdateUsfm(rows, usfm, usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]);

        string result =
            @"\id MAT
\c 1
\v 1-3 Esta es la primera parte. Esta es la segunda parte. Esta es la tercera parte.
\p
";
        AssertUsfmEquals(target, result);
    }

    [Test]
    public void UpdateUsfm_SingleRowWithoutAlignedWordsPlacesMarkersAtEnd()
    {
        string source = "This is the first part. This is the second part.";
        string pretranslation = "Esta es la primera parte. Esta es la segunda parte.";
        List<string> sourceTokens = Tokenizer.Tokenize(source).ToList();
        List<string> translationTokens = Tokenizer.Tokenize(pretranslation).ToList();
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: sourceTokens,
            translationTokens: translationTokens,
            alignment: new WordAlignmentMatrix(sourceTokens.Count, translationTokens.Count),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
        );

        AssertMarkersPlacedAtEnd(
            "\\v 1 This is the first part. \\f + \\ft note\\f*",
            "\\v 1 Esta es la primera parte. Esta es la segunda parte.",
            [new UpdateUsfmRow(ScrRef("MAT 1:1"), pretranslation, AlignmentMetadata(alignInfo))]
        );
    }

    [Test]
    public void UpdateUsfm_SingleRowWithEmptyAlignmentMatrixPlacesMarkersAtEnd()
    {
        string source = "This is the first part. This is the second part.";
        string pretranslation = "Esta es la primera parte. Esta es la segunda parte.";
        PlaceMarkersAlignmentInfo alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(pretranslation).ToList(),
            alignment: ToWordAlignmentMatrix(""),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
        );

        AssertMarkersPlacedAtEnd(
            "\\v 1 This is the first part. \\f + \\ft note\\f*",
            "\\v 1 Esta es la primera parte. Esta es la segunda parte.",
            [new UpdateUsfmRow(ScrRef("MAT 1:1"), pretranslation, AlignmentMetadata(alignInfo))]
        );
    }

    [Test]
    public void UpdateUsfm_MergedRowsWithoutAlignedWordsPlaceMarkersAtEnd()
    {
        PlaceMarkersAlignmentInfo firstAlignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize("This is the first part.").ToList(),
            translationTokens: Tokenizer.Tokenize("Esta es la primera parte.").ToList(),
            alignment: ToWordAlignmentMatrix(""),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
        );
        PlaceMarkersAlignmentInfo secondAlignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize("This is the second part.").ToList(),
            translationTokens: Tokenizer.Tokenize("Esta es la segunda parte.").ToList(),
            alignment: ToWordAlignmentMatrix(""),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve
        );

        AssertMarkersPlacedAtEnd(
            "\\v 1-2 This is the first part. \\f + \\ft note\\f*",
            "\\v 1-2 Esta es la primera parte. Esta es la segunda parte.",
            [
                new UpdateUsfmRow(ScrRef("MAT 1:1"), "Esta es la primera parte.", AlignmentMetadata(firstAlignInfo)),
                new UpdateUsfmRow(ScrRef("MAT 1:2"), "Esta es la segunda parte.", AlignmentMetadata(secondAlignInfo)),
            ]
        );
    }

    [Test]
    public void UpdateUsfm_TableCells()
    {
        string source =
            "One Two Three Four Five Six Seven Eight Nine Ten Eleven Twelve Thirteen Fourteen Fifteen "
            + "Sixteen Seventeen Eighteen Nineteen";
        var alignInfo = new PlaceMarkersAlignmentInfo(
            sourceTokens: [.. Tokenizer.Tokenize(source)],
            translationTokens: [.. Tokenizer.Tokenize(source)],
            alignment: ToWordAlignmentMatrix(
                "0-0 1-1 2-2 3-3 4-4 5-5 6-6 7-7 8-8 9-9 10-10 11-11 12-12 13-13 14-14 15-15 16-16 17-17 18-18"
            ),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
        IReadOnlyList<UpdateUsfmRow> rows =
        [
            new UpdateUsfmRow(
                ScrRef("MAT 1:1"),
                source,
                new Dictionary<string, object> { { "alignment_info", alignInfo } }
            ),
        ];
        string usfm =
            @"\id MAT
\c 1
\v 1 One
\tr \th1 Two \th2 Three
\tr \tc1 Four \tc2 Five
\tr \tc1 Six \tc2 Seven
\tr \tc1 Eight \tc2 Nine
\tr \tc1 Ten \tc2 Eleven
\tr \th1 Twelve \th2 Thirteen
\tr \tc1 Fourteen \tc2 Fifteen
\tr \tc1 Sixteen \tc2 Seventeen
\tr \tc1 Eighteen \tc2 Nineteen
";

        string target = UpdateUsfm(
            rows,
            usfm,
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        AssertUsfmEquals(target, usfm);
    }

    private static void AssertMarkersPlacedAtEnd(
        string sourceVerseLine,
        string resultVerseLine,
        IReadOnlyList<UpdateUsfmRow> rows
    )
    {
        string usfm = $"\\id MAT\n\\c 1\n{sourceVerseLine}\n\\p This is \\w the\\w* second part.\n";

        string target = UpdateUsfm(
            rows,
            usfm,
            styleBehavior: UpdateUsfmMarkerBehavior.Preserve,
            usfmUpdateBlockHandlers: [new PlaceMarkersUsfmUpdateBlockHandler()]
        );

        string result = $"\\id MAT\n\\c 1\n{resultVerseLine}\n\\p \\w \\w*\\f + \\ft note\\f*\n";
        AssertUsfmEquals(target, result);
    }

    private static PlaceMarkersAlignmentInfo? GetAlignmentInfo(UsfmUpdateBlock block)
    {
        List<PlaceMarkersAlignmentInfo> rowAlignmentInfos = PlaceMarkersUsfmUpdateBlockHandler.GetRowAlignmentInfos(
            block
        );
        return rowAlignmentInfos == null
            ? null
            : PlaceMarkersUsfmUpdateBlockHandler.GetBlockAlignmentInfo(block, rowAlignmentInfos);
    }

    private static Dictionary<string, object> AlignmentMetadata(PlaceMarkersAlignmentInfo alignInfo)
    {
        return new Dictionary<string, object> { { "alignment_info", alignInfo } };
    }

    private static Dictionary<string, object> AlignmentMetadata(string source, string translation, string alignment)
    {
        return AlignmentMetadata(CreateAlignmentInfo(source, translation, alignment));
    }

    private static PlaceMarkersAlignmentInfo CreateAlignmentInfo(string source, string translation, string alignment)
    {
        return new PlaceMarkersAlignmentInfo(
            sourceTokens: Tokenizer.Tokenize(source).ToList(),
            translationTokens: Tokenizer.Tokenize(translation).ToList(),
            alignment: ToWordAlignmentMatrix(alignment),
            paragraphBehavior: UpdateUsfmMarkerBehavior.Preserve,
            styleBehavior: UpdateUsfmMarkerBehavior.Strip
        );
    }

    private static ScriptureRef[] ScrRef(params string[] refs)
    {
        return refs.Select(r => ScriptureRef.Parse(r)).ToArray();
    }

    private static WordAlignmentMatrix ToWordAlignmentMatrix(string alignment)
    {
        IReadOnlyList<AlignedWordPair> wordPairs = AlignedWordPair.Parse(alignment).ToList();
        int rowCount = 0;
        int columnCount = 0;
        foreach (AlignedWordPair pair in wordPairs)
        {
            if (pair.SourceIndex + 1 > rowCount)
                rowCount = pair.SourceIndex + 1;
            if (pair.TargetIndex + 1 > columnCount)
                columnCount = pair.TargetIndex + 1;
        }
        return new WordAlignmentMatrix(rowCount, columnCount, wordPairs.Select(wp => (wp.SourceIndex, wp.TargetIndex)));
    }

    private static string UpdateUsfm(
        IReadOnlyList<UpdateUsfmRow> rows,
        string source,
        string? idText = null,
        UpdateUsfmTextBehavior textBehavior = UpdateUsfmTextBehavior.PreferNew,
        UpdateUsfmMarkerBehavior paragraphBehavior = UpdateUsfmMarkerBehavior.Preserve,
        UpdateUsfmMarkerBehavior embedBehavior = UpdateUsfmMarkerBehavior.Preserve,
        UpdateUsfmMarkerBehavior styleBehavior = UpdateUsfmMarkerBehavior.Strip,
        IEnumerable<string>? preserveParagraphStyles = null,
        IEnumerable<IUsfmUpdateBlockHandler>? usfmUpdateBlockHandlers = null
    )
    {
        source = source.Trim().ReplaceLineEndings("\r\n") + "\r\n";
        var updater = new UpdateUsfmParserHandler(
            rows,
            idText,
            textBehavior,
            paragraphBehavior,
            embedBehavior,
            styleBehavior,
            preserveParagraphStyles,
            usfmUpdateBlockHandlers
        );
        UsfmParser.Parse(source, updater);
        return updater.GetUsfm();
    }

    private static void AssertUsfmEquals(string target, string truth)
    {
        Assert.That(target, Is.Not.Null);
        var target_lines = target.Split(["\n"], StringSplitOptions.None);
        var truth_lines = truth.Split(["\n"], StringSplitOptions.None);
        for (int i = 0; i < truth_lines.Length; i++)
        {
            Assert.That(target_lines[i].Trim(), Is.EqualTo(truth_lines[i].Trim()), message: $"Line {i}");
        }
    }
}
