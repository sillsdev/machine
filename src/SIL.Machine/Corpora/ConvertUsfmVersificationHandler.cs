using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SIL.Scripture;

namespace SIL.Machine.Corpora
{
    public class ConvertUsfmVersificationHandler : ScriptureRefUsfmParserHandlerBase
    {
        private static readonly Regex TrailingParagraphMarkerPatterns = new Regex(
            @"^(?:mte?\d*|ms\d*|sd?\d*|mr|sr|sp|d|r)$",
            RegexOptions.Compiled
        );
        private static readonly UsfmTokenReferenceComparer UsfmTokenComparer = new UsfmTokenReferenceComparer();
        private readonly List<UsfmToken> _tokens;
        private readonly Dictionary<(int BookNum, int ChapterNum), VerseRef> _relocatedChapterRefs;
        private readonly Dictionary<(int BookNum, int ChapterNum, int VerseNum), VerseRef> _relocatedSegmentRefs;
        private readonly Dictionary<
            (int BookNum, int ChapterNum, int VerseNum),
            (VerseRef VerseRef, List<UsfmToken> Tokens)
        > _relocatedSegmentTokens;
        private readonly Dictionary<UsfmToken, ScriptureRef> _tokenScriptureRefs;
        private List<(int Index, UsfmToken Token)> _trailingVerseTokens;
        private VerseRef _prevVerseRef;
        private int _verseBoundary;
        private readonly ScrVers _targetVersification;
        private int _insertChapterIndex;
        private bool _skip;

        public ConvertUsfmVersificationHandler(ScrVers targetVersification)
        {
            _verseBoundary = 0;
            _insertChapterIndex = -1;
            _tokens = new List<UsfmToken>();
            _relocatedChapterRefs = new Dictionary<(int BookNum, int ChapterNum), VerseRef>();
            _relocatedSegmentRefs = new Dictionary<(int BookNum, int ChapterNum, int VerseNum), VerseRef>();
            _relocatedSegmentTokens =
                new Dictionary<
                    (int BookNum, int ChapterNum, int VerseNum),
                    (VerseRef VerseRef, List<UsfmToken> Tokens)
                >();
            _tokenScriptureRefs = new Dictionary<UsfmToken, ScriptureRef>(UsfmTokenComparer);
            _trailingVerseTokens = new List<(int Index, UsfmToken Token)>();
            _prevVerseRef = new VerseRef();
            _targetVersification = targetVersification;
            _skip = false;
        }

        public IReadOnlyList<UsfmToken> Tokens => _tokens;

        public IReadOnlyDictionary<UsfmToken, ScriptureRef> TokenScriptureRefs => _tokenScriptureRefs;

        public IReadOnlyDictionary<(int BookNum, int ChapterNum), VerseRef> RelocatedChapterRefs =>
            _relocatedChapterRefs;

        public IReadOnlyDictionary<(int BookNum, int ChapterNum, int VerseNum), VerseRef> RelocatedSegmentRefs =>
            _relocatedSegmentRefs;

        public IReadOnlyDictionary<
            (int BookNum, int ChapterNum, int VerseNum),
            (VerseRef VerseRef, List<UsfmToken> Tokens)
        > RelocatedSegmentTokens => _relocatedSegmentTokens;

        protected override void StartNonVerseText(UsfmParserState state, ScriptureRef scriptureRef)
        {
            _tokenScriptureRefs[state.Token] = scriptureRef;
        }

        protected override void StartEmbedText(UsfmParserState state, ScriptureRef scriptureRef)
        {
            _tokenScriptureRefs[state.Token] = scriptureRef;
        }

        public override void Chapter(
            UsfmParserState state,
            string number,
            string marker,
            string altNumber,
            string pubNumber
        )
        {
            base.Chapter(state, number, marker, altNumber, pubNumber);
            ProcessTokens(state);
            if (_prevVerseRef.IsDefault)
                AddTrailingTokens();
            VerseRef vr = state.VerseRef;
            // The versification of verse 0 cannot properly be changed
            vr.Verse = "1";
            VerseRef targetVerseRef = vr.ChangeVersificationWithSegments(_targetVersification);
            if (!_prevVerseRef.IsDefault && targetVerseRef.BookNum == _prevVerseRef.BookNum)
            {
                if (targetVerseRef.ChapterNum == _prevVerseRef.ChapterNum)
                {
                    _relocatedChapterRefs[(state.VerseRef.BookNum, state.VerseRef.ChapterNum)] = _prevVerseRef;
                }
                else if (targetVerseRef.ChapterNum != state.VerseRef.ChapterNum)
                {
                    _relocatedChapterRefs[(state.VerseRef.BookNum, state.VerseRef.ChapterNum)] = new VerseRef(
                        $"{targetVerseRef.Book} {targetVerseRef.Chapter}:0",
                        _targetVersification
                    );
                }
            }

            if (!_prevVerseRef.IsDefault && (targetVerseRef.Book != _prevVerseRef.Book || vr.ChapterNum == -1))
            {
                _skip = true;
            }
            _insertChapterIndex = _tokens.Count;
        }

        public override void Verse(
            UsfmParserState state,
            string number,
            string marker,
            string altNumber,
            string pubNumber
        )
        {
            base.Verse(state, number, marker, altNumber, pubNumber);

            VerseRef verseRef = state.VerseRef;

            ProcessTokens(state);

            List<VerseRef> verseRefs = state
                .VerseRef.AllVerses()
                .Select(vr => vr.ChangeVersificationWithSegments(_targetVersification))
                .ToList();
            if (
                !_prevVerseRef.IsDefault
                && _prevVerseRef.BookNum == verseRefs[0].BookNum
                && _prevVerseRef.ChapterNum != verseRefs[0].ChapterNum
                && verseRef.ChapterNum != verseRefs[0].ChapterNum
                && verseRefs[0].ChapterNum != -1
                && _trailingVerseTokens.Count > 0
            )
            {
                (int BookNum, int ChapterNum, int VerseNum) key = (
                    _prevVerseRef.BookNum,
                    _prevVerseRef.ChapterNum,
                    _prevVerseRef.VerseNum
                );
                var relocatedVerseRef = new VerseRef(
                    verseRefs[0].BookNum,
                    verseRefs[0].ChapterNum,
                    0,
                    _targetVersification
                );
                _relocatedSegmentRefs[key] = relocatedVerseRef;
                if (
                    !_relocatedSegmentTokens.TryGetValue(
                        key,
                        out (VerseRef VerseRef, List<UsfmToken> Tokens) relocatedSegmentRef
                    )
                )
                {
                    relocatedSegmentRef = (relocatedVerseRef, new List<UsfmToken>());
                    _relocatedSegmentTokens.Add(key, relocatedSegmentRef);
                }

                foreach (UsfmToken token in _trailingVerseTokens.Select(tup => tup.Token))
                {
                    if (!relocatedSegmentRef.Tokens.Any(t => ReferenceEquals(t, token)))
                    {
                        relocatedSegmentRef.Tokens.Add(token);
                    }
                }
            }

            if (
                (
                    _prevVerseRef.IsDefault
                    || (
                        verseRefs[0].BookNum == _prevVerseRef.BookNum
                        && verseRefs[0].ChapterNum != _prevVerseRef.ChapterNum
                    )
                ) && (verseRefs[0].ChapterNum != -1)
            )
            {
                UsfmToken newChapterToken = new UsfmToken(UsfmTokenType.Chapter, "c", "", "", verseRefs[0].Chapter);

                if (_insertChapterIndex == -1)
                {
                    int chapterIndex = _tokens.Count;
                    _tokens.Add(newChapterToken);
                    List<UsfmToken> trailingAtChapter = _trailingVerseTokens
                        .Where(tup => tup.Index == chapterIndex)
                        .Select(tup => tup.Token)
                        .ToList();
                    if (trailingAtChapter.Count == 0)
                    {
                        // The chapter break falls mid-paragraph, so the paragraph continues across it.
                        _tokens.Add(new UsfmToken(UsfmTokenType.Paragraph, "nb", "", "", ""));
                    }
                    else
                    {
                        // The trailing markers follow the new chapter and break the paragraph. If
                        // they do not open a paragraph of their own, the verse still needs one.
                        UsfmToken lastParagraph = trailingAtChapter.LastOrDefault(t =>
                            t.Type == UsfmTokenType.Paragraph
                        );
                        if (lastParagraph == null || TrailingParagraphMarkerPatterns.IsMatch(lastParagraph.Marker))
                        {
                            _trailingVerseTokens.Add(
                                (chapterIndex, new UsfmToken(UsfmTokenType.Paragraph, "nb", "", "", ""))
                            );
                        }
                        _trailingVerseTokens = _trailingVerseTokens
                            .Select(tup => tup.Index == chapterIndex ? (tup.Index + 1, tup.Token) : tup)
                            .ToList();
                    }
                }
                else
                {
                    _tokens.Insert(_insertChapterIndex, newChapterToken);
                    _trailingVerseTokens = _trailingVerseTokens
                        .Select(tup => tup.Index >= _insertChapterIndex ? (tup.Index + 1, tup.Token) : tup)
                        .ToList();
                }
            }

            bool addedVerseText = false;
            bool duplicateVerse = false;

            string start = null;
            for (int i = 0; i < verseRefs.Count; i++)
            {
                if (
                    (!_prevVerseRef.IsDefault && verseRefs[i].Book != _prevVerseRef.Book)
                    || verseRefs[i].ChapterNum == -1
                )
                {
                    continue;
                }
                if (start != null)
                {
                    string end = start != _prevVerseRef.Verse ? "-" + _prevVerseRef.Verse : "";
                    if (
                        _prevVerseRef.BookNum == verseRefs[i].BookNum
                        && _prevVerseRef.ChapterNum != verseRefs[i].ChapterNum
                    )
                    {
                        AddTrailingTokens();
                        if (!duplicateVerse)
                            _tokens.Add(new UsfmToken(UsfmTokenType.Verse, "v", "", "", start + end));
                        if (!addedVerseText && state.Index + 1 < state.Tokens.Count)
                        {
                            UsfmToken nextToken = state.Tokens[state.Index + 1];
                            if (nextToken.Type == UsfmTokenType.Text)
                            {
                                _tokens.Add(nextToken);
                                _verseBoundary++;
                                addedVerseText = true;
                            }
                        }
                        _tokens.Add(new UsfmToken(UsfmTokenType.Chapter, "c", "", "", verseRefs[i].Chapter));
                        _tokens.Add(new UsfmToken(UsfmTokenType.Paragraph, "nb", "", "", ""));
                        start = verseRefs[i].Verse;
                        duplicateVerse = false;
                        _prevVerseRef = verseRefs[i];
                    }
                    else if (_prevVerseRef.VerseNum + 1 != verseRefs[i].VerseNum)
                    {
                        AddTrailingTokens();
                        if (!duplicateVerse)
                            _tokens.Add(new UsfmToken(UsfmTokenType.Verse, "v", "", "", start + end));
                        if (!addedVerseText && state.Index + 1 < state.Tokens.Count)
                        {
                            UsfmToken nextToken = state.Tokens[state.Index + 1];
                            if (nextToken.Type == UsfmTokenType.Text)
                            {
                                _tokens.Add(nextToken);
                                _verseBoundary++;
                                addedVerseText = true;
                            }
                        }
                        start = verseRefs[i].Verse;
                        duplicateVerse = false;
                        _prevVerseRef = verseRefs[i];
                    }
                    else
                    {
                        // The duplicated verse was already written, so the range starts after it.
                        if (duplicateVerse)
                        {
                            start = verseRefs[i].Verse;
                            duplicateVerse = false;
                        }
                        _prevVerseRef = verseRefs[i];
                    }
                }
                else
                {
                    start = verseRefs[i].Verse;
                    duplicateVerse = verseRefs[i].Equals(_prevVerseRef);
                    _prevVerseRef = verseRefs[i];
                }
                verseRef = verseRefs[i];
            }

            if (start != null)
            {
                AddTrailingTokens();
                string end = start != _prevVerseRef.Verse ? "-" + _prevVerseRef.Verse : "";
                if (!duplicateVerse)
                    _tokens.Add(new UsfmToken(UsfmTokenType.Verse, "v", "", "", start + end));
                _skip = false;
                _insertChapterIndex = -1;
                _prevVerseRef = verseRef;
            }
            else
            {
                _skip = true;
                // Markers that introduce a dropped verse would otherwise be flushed at the next kept verse.
                _trailingVerseTokens.Clear();
            }
        }

        public override void EndUsfm(UsfmParserState state)
        {
            base.EndUsfm(state);
            ProcessTokens(state);
            if (!_skip && !(state.Token.Type == UsfmTokenType.Chapter || state.Token.Type == UsfmTokenType.Verse))
                _tokens.Add(state.Token);
        }

        public string GetUsfm(UsfmStylesheet stylesheet)
        {
            var tokenizer = new UsfmTokenizer(stylesheet);
            return tokenizer.Detokenize(_tokens);
        }

        private void ProcessTokens(UsfmParserState state)
        {
            int offset = 0;
            bool inPreservedParagraph = false;
            while (_verseBoundary + offset < state.Index)
            {
                UsfmToken token = state.Tokens[_verseBoundary + offset];
                if (IsPreservedTrailingParagraphMarker(state.Tokens, _verseBoundary + offset))
                {
                    inPreservedParagraph = true;
                }
                else if (inPreservedParagraph)
                {
                    inPreservedParagraph = token.Type != UsfmTokenType.Paragraph;
                }
                else
                {
                    inPreservedParagraph = false;
                }

                if (inPreservedParagraph)
                {
                    _trailingVerseTokens.Add((_tokens.Count, token));
                }
                else if (!_skip)
                {
                    _tokens.Add(token);
                }

                offset++;
            }
            _verseBoundary = state.Index + 1;
        }

        private void AddTrailingTokens()
        {
            foreach (
                (int index, List<UsfmToken> tokens) in _trailingVerseTokens
                    .GroupBy(tup => tup.Index)
                    .Select(g => (g.Key, g.Select(tup => tup.Token).ToList()))
                    .OrderBy(tup => -tup.Key)
            )
            {
                _tokens.InsertRange(index, tokens);
            }
            _trailingVerseTokens.Clear();
        }

        private bool IsPreservedTrailingParagraphMarker(IReadOnlyList<UsfmToken> tokens, int index)
        {
            UsfmToken token = tokens[index];
            UsfmToken nextToken = index + 1 >= tokens.Count ? null : tokens[index + 1];
            return (
                    token.Type == UsfmTokenType.Paragraph
                    && nextToken != null
                    && (nextToken.Type == UsfmTokenType.Verse || IsPreservedTrailingParagraphMarker(tokens, index + 1))
                )
                || token.Type == UsfmTokenType.Paragraph && TrailingParagraphMarkerPatterns.IsMatch(token.Marker);
        }

        private sealed class UsfmTokenReferenceComparer : IEqualityComparer<UsfmToken>
        {
            public bool Equals(UsfmToken x, UsfmToken y) => ReferenceEquals(x, y);

            public int GetHashCode(UsfmToken obj) => obj.GetHashCode();
        }
    }
}
