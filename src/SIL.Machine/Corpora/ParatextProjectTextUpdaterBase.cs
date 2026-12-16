using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SIL.Scripture;

namespace SIL.Machine.Corpora
{
    public abstract class ParatextProjectTextUpdaterBase
    {
        private readonly ParatextProjectSettings _settings;
        private readonly IParatextProjectFileHandler _paratextProjectFileHandler;

        protected ParatextProjectTextUpdaterBase(
            IParatextProjectFileHandler paratextProjectFileHandler,
            ParatextProjectSettings settings
        )
        {
            _settings = settings;
            _paratextProjectFileHandler = paratextProjectFileHandler;
        }

        public string UpdateUsfm(
            string bookId,
            IReadOnlyList<UpdateUsfmRow> rows,
            IReadOnlyList<int> chapters = null,
            string fullName = null,
            UpdateUsfmTextBehavior textBehavior = UpdateUsfmTextBehavior.PreferExisting,
            UpdateUsfmMarkerBehavior paragraphBehavior = UpdateUsfmMarkerBehavior.Preserve,
            UpdateUsfmMarkerBehavior embedBehavior = UpdateUsfmMarkerBehavior.Preserve,
            UpdateUsfmMarkerBehavior styleBehavior = UpdateUsfmMarkerBehavior.Strip,
            IEnumerable<string> preserveParagraphStyles = null,
            IEnumerable<IUsfmUpdateBlockHandler> updateBlockHandlers = null,
            IEnumerable<(int, string)> remarks = null,
            Func<UsfmUpdateBlockHandlerException, bool> errorHandler = null,
            bool compareSegments = false
        )
        {
            string fileName = _settings.GetBookFileName(bookId);
            if (!Exists(fileName))
                return null;

            string usfm;
            using (var reader = new StreamReader(Open(fileName)))
            {
                usfm = reader.ReadToEnd();
            }

            try
            {
                var tokenizer = new UsfmTokenizer(_settings.Stylesheet);
                IReadOnlyList<UsfmToken> tokens = tokenizer.Tokenize(usfm);
                tokens = FilterTokensByChapter(tokens, chapters);

                ScrVers rowsVersification = UpdateUsfmParserHandler.GetRowsVersification(rows);
                ScrVers parseVersification = _settings.Versification;
                if (!rowsVersification.IsEquivalentTo(_settings.Versification))
                {
                    var converter = new ConvertUsfmVersificationHandler(rowsVersification);
                    UsfmParser.Parse(
                        tokens,
                        converter,
                        _settings.Stylesheet,
                        _settings.Versification,
                        allowInvisibleChars: _settings.AllowInvisibleChars
                    );
                    tokens = converter.Tokens;
                    var relocatedSegmentRefs = GetRelocatedSegmentRefs(
                        tokens,
                        rowsVersification,
                        converter.RelocatedSegmentTokens,
                        converter.RelocatedChapterRefs,
                        converter.TokenScriptureRefs,
                        _settings.Stylesheet,
                        _settings.AllowInvisibleChars
                    );
                    rows = RelocateRows(rows, converter.RelocatedChapterRefs, relocatedSegmentRefs);
                    parseVersification = rowsVersification;
                }
                var handler = new UpdateUsfmParserHandler(
                    rows,
                    fullName is null ? null : $"- {fullName}",
                    textBehavior,
                    paragraphBehavior,
                    embedBehavior,
                    styleBehavior,
                    preserveParagraphStyles,
                    updateBlockHandlers,
                    remarks,
                    errorHandler,
                    compareSegments
                );
                UsfmParser.Parse(
                    tokens,
                    handler,
                    _settings.Stylesheet,
                    parseVersification,
                    allowInvisibleChars: _settings.AllowInvisibleChars
                );
                return handler.GetUsfm(_settings.Stylesheet);
            }
            catch (Exception ex)
            {
                var sb = new StringBuilder();
                sb.Append($"An error occurred while parsing the usfm for '{bookId}`");
                if (!string.IsNullOrEmpty(_settings.Name))
                    sb.Append($" in project '{_settings.Name}'");
                sb.Append($". Error: '{ex.Message}'");
                throw new InvalidOperationException(sb.ToString(), ex);
            }
        }

        internal static IReadOnlyList<UpdateUsfmRow> RelocateRows(
            IReadOnlyList<UpdateUsfmRow> rows,
            IReadOnlyDictionary<(int BookNum, int ChapterNum), VerseRef> relocatedChapterRefs,
            IReadOnlyDictionary<
                (int BookNum, int ChapterNum, int VerseNum),
                List<(ScriptureRef SourceRef, ScriptureRef TargetRef)>
            > relocatedSegmentRefs
        )
        {
            if (rows == null || !rows.Any() || (!relocatedChapterRefs.Any() && !relocatedSegmentRefs.Any()))
            {
                return rows;
            }

            var relocatedRows = new List<UpdateUsfmRow>(rows.Count);
            bool anyRowsRelocated = false;
            foreach (UpdateUsfmRow row in rows)
            {
                bool rowRelocated = false;
                ScriptureRef[] refs = row
                    .Refs.Select(r =>
                    {
                        if (
                            r.Path.Count > 0
                            && relocatedSegmentRefs.TryGetValue(
                                (r.BookNum, r.ChapterNum, r.VerseNum),
                                out var segmentRelocations
                            )
                        )
                        {
                            var segmentRelocation = segmentRelocations
                                .Where(relocation =>
                                    relocation.SourceRef.Path.Count <= r.Path.Count
                                    && relocation.SourceRef.Path.SequenceEqual(
                                        r.Path.Take(relocation.SourceRef.Path.Count)
                                    )
                                )
                                .OrderByDescending(relocation => relocation.SourceRef.Path.Count)
                                .FirstOrDefault();
                            if (segmentRelocation.TargetRef != null)
                            {
                                rowRelocated = true;
                                return new ScriptureRef(
                                    segmentRelocation.TargetRef.VerseRef,
                                    segmentRelocation.TargetRef.Path.Concat(
                                        r.Path.Skip(segmentRelocation.SourceRef.Path.Count)
                                    )
                                );
                            }
                        }

                        if (
                            r.VerseNum == 0
                            && r.Path.Count == 0
                            && relocatedChapterRefs.TryGetValue((r.BookNum, r.ChapterNum), out VerseRef verseRef)
                        )
                        {
                            rowRelocated = true;
                            return new ScriptureRef(verseRef, r.Path);
                        }
                        return r;
                    })
                    .ToArray();
                anyRowsRelocated |= rowRelocated;
                relocatedRows.Add(rowRelocated ? new UpdateUsfmRow(refs, row.Text, row.Metadata) : row);
            }

            return anyRowsRelocated
                ? relocatedRows.Where(row => row.Refs.Any()).OrderBy(row => row.Refs[0]).ToList()
                : rows;
        }

        internal static IReadOnlyDictionary<
            (int BookNum, int ChapterNum, int VerseNum),
            List<(ScriptureRef SourceRef, ScriptureRef TargetRef)>
        > GetRelocatedSegmentRefs(
            IReadOnlyList<UsfmToken> tokens,
            ScrVers versification,
            IReadOnlyDictionary<
                (int BookNum, int ChapterNum, int VerseNum),
                (VerseRef VerseRef, List<UsfmToken> Tokens)
            > relocatedSegmentTokens,
            IReadOnlyDictionary<(int BookNum, int ChapterNum), VerseRef> relocatedChapterRefs,
            IReadOnlyDictionary<UsfmToken, ScriptureRef> tokenScriptureRefs,
            UsfmStylesheet stylesheet,
            bool allowInvisibleChars
        )
        {
            if (!relocatedChapterRefs.Any() && !relocatedSegmentTokens.Any())
            {
                return new Dictionary<
                    (int BookNum, int ChapterNum, int VerseNum),
                    List<(ScriptureRef SourceRef, ScriptureRef TargetRef)>
                >();
            }

            var handler = new RelocatedSegmentRefUsfmParserHandler(
                relocatedChapterRefs,
                relocatedSegmentTokens,
                tokenScriptureRefs
            );
            UsfmParser.Parse(tokens, handler, stylesheet, versification, allowInvisibleChars: allowInvisibleChars);
            return handler.RelocatedSegmentRefs;
        }

        private sealed class RelocatedSegmentRefUsfmParserHandler : ScriptureRefUsfmParserHandlerBase
        {
            private readonly IReadOnlyDictionary<
                (int BookNum, int ChapterNum, int VerseNum),
                (VerseRef VerseRef, List<UsfmToken> Tokens)
            > _relocatedSegmentTokens;
            private readonly IReadOnlyDictionary<(int BookNum, int ChapterNum), VerseRef> _relocatedChapterRefs;
            private readonly IReadOnlyDictionary<UsfmToken, ScriptureRef> _tokenScriptureRefs;

            public RelocatedSegmentRefUsfmParserHandler(
                IReadOnlyDictionary<(int BookNum, int ChapterNum), VerseRef> relocatedChapterRefs,
                IReadOnlyDictionary<
                    (int BookNum, int ChapterNum, int VerseNum),
                    (VerseRef VerseRef, List<UsfmToken> Tokens)
                > relocatedSegmentTokens,
                IReadOnlyDictionary<UsfmToken, ScriptureRef> tokenScriptureRefs
            )
            {
                _relocatedChapterRefs = relocatedChapterRefs;
                _relocatedSegmentTokens = relocatedSegmentTokens;
                _tokenScriptureRefs = tokenScriptureRefs;
            }

            public Dictionary<
                (int BookNum, int ChapterNum, int VerseNum),
                List<(ScriptureRef SourceRef, ScriptureRef TargetRef)>
            > RelocatedSegmentRefs { get; } =
                new Dictionary<
                    (int BookNum, int ChapterNum, int VerseNum),
                    List<(ScriptureRef SourceRef, ScriptureRef TargetRef)>
                >();

            protected override void StartNonVerseText(UsfmParserState state, ScriptureRef scriptureRef)
            {
                AddSegmentRef(state.Token, scriptureRef);
            }

            protected override void StartEmbedText(UsfmParserState state, ScriptureRef scriptureRef)
            {
                AddSegmentRef(state.Token, scriptureRef);
            }

            private void AddSegmentRef(UsfmToken token, ScriptureRef scriptureRef)
            {
                if (!_tokenScriptureRefs.TryGetValue(token, out ScriptureRef sourceRef))
                {
                    return;
                }

                var key = (sourceRef.BookNum, sourceRef.ChapterNum, sourceRef.VerseNum);
                bool isChapterRelocation =
                    sourceRef.VerseNum == 0
                    && _relocatedChapterRefs.ContainsKey((sourceRef.BookNum, sourceRef.ChapterNum));
                bool isSegmentRelocation =
                    _relocatedSegmentTokens.TryGetValue(key, out var relocatedSegment)
                    && relocatedSegment.Tokens.Any(t => ReferenceEquals(t, token));
                if (!isChapterRelocation && !isSegmentRelocation)
                {
                    return;
                }

                VerseRef targetVerseRef = isChapterRelocation
                    ? _relocatedChapterRefs[(sourceRef.BookNum, sourceRef.ChapterNum)]
                    : relocatedSegment.VerseRef;
                var targetRef = new ScriptureRef(targetVerseRef, scriptureRef.Path);
                if (!RelocatedSegmentRefs.TryGetValue(key, out var segmentRelocations))
                {
                    segmentRelocations = new List<(ScriptureRef SourceRef, ScriptureRef TargetRef)>();
                    RelocatedSegmentRefs.Add(key, segmentRelocations);
                }

                if (
                    !segmentRelocations.Any(relocation =>
                        relocation.SourceRef.Equals(sourceRef) && relocation.TargetRef.Equals(targetRef)
                    )
                )
                {
                    segmentRelocations.Add((sourceRef, targetRef));
                }
            }
        }

        /// <summary>
        /// Filters tokens by the specified chapters.
        /// </summary>
        /// <param name="tokens">The tokens.</param>
        /// <param name="chapters">The chapters. If null, all tokens are returned.</param>
        /// <returns>The filtered tokens.</returns>
        /// <remarks>This is marked internal so test classes can use it.</remarks>
        internal static IReadOnlyList<UsfmToken> FilterTokensByChapter(
            IReadOnlyList<UsfmToken> tokens,
            IReadOnlyList<int> chapters = null
        )
        {
            if (chapters is null)
                return tokens;

            var tokensWithinChapters = new List<UsfmToken>();
            bool inChapter = false;
            bool inIdMarker = false;

            for (int index = 0; index < tokens.Count; index++)
            {
                UsfmToken token = tokens[index];
                if (index == 0 && token.Marker == "id")
                {
                    inIdMarker = true;
                    if (chapters.Contains(1))
                        inChapter = true;
                }
                else if (inIdMarker && token.Marker != null && token.Marker != "id")
                {
                    inIdMarker = false;
                }
                else if (token.Type == UsfmTokenType.Chapter)
                {
                    inChapter =
                        !string.IsNullOrEmpty(token.Data)
                        && int.TryParse(token.Data, out int chapter)
                        && chapters.Contains(chapter);
                }

                if (inIdMarker || inChapter)
                    tokensWithinChapters.Add(token);
            }

            return tokensWithinChapters;
        }

        private bool Exists(string fileName) => _paratextProjectFileHandler.Exists(fileName);

        private Stream Open(string fileName) => _paratextProjectFileHandler.Open(fileName);
    }
}
