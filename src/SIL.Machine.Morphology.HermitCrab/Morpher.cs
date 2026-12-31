using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SIL.Extensions;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;
using SIL.Machine.Rules;
using SIL.ObjectModel;
#if OUTPUT_ANALYSES
using System.IO;
#endif

namespace SIL.Machine.Morphology.HermitCrab
{
    public class Morpher : IMorphologicalAnalyzer, IMorphologicalGenerator
    {
        internal bool EdgePrefilterEnabled { get; set; } = true;

        // Called from analysis threads, so a handler must be thread-safe.
        internal Action EdgePrefilterRejected { get; set; }

        private readonly Language _lang;
        private readonly IRule<Word, ShapeNode> _analysisRule;
        private readonly IRule<Word, ShapeNode> _synthesisRule;
        private readonly Dictionary<Stratum, RootAllomorphTrie> _allomorphTries;
        private readonly ITraceManager _traceManager;
        private readonly ReadOnlyObservableCollection<Morpheme> _morphemes;
        private readonly IList<RootAllomorph> _lexicalPatterns = new List<RootAllomorph>();
        private static readonly AllomorphFunctionalEqualityComparer AllomorphComparer =
            new AllomorphFunctionalEqualityComparer();

        public Morpher(ITraceManager traceManager, Language lang, int maxDegreeOfParallelism = 0)
            : this(traceManager, lang, maxDegreeOfParallelism, 0, true) { }

        public Morpher(ITraceManager traceManager, Language lang, int maxDegreeOfParallelism, int maxAlternatives)
            : this(traceManager, lang, maxDegreeOfParallelism, maxAlternatives, true) { }

        public Morpher(
            ITraceManager traceManager,
            Language lang,
            int maxDegreeOfParallelism,
            int maxAlternatives,
            bool removeRedundantDeletionUnapplications
        )
        {
            MaxAlternatives = maxAlternatives;
            _lang = lang;
            _traceManager = traceManager;
            // Must be set before CompileAnalysisRule: AnalysisStratumRule picks a sequential vs. parallel
            // cascade for Unordered-order analysis strata at construction time based on this value.
            MaxDegreeOfParallelism = maxDegreeOfParallelism;
            RemoveRedundantDeletionUnapplications = removeRedundantDeletionUnapplications;
            _allomorphTries = new Dictionary<Stratum, RootAllomorphTrie>();
            var morphemes = new ObservableList<Morpheme>();
            foreach (Stratum stratum in _lang.Strata)
            {
                var allomorphs = new HashSet<RootAllomorph>(stratum.Entries.SelectMany(entry => entry.Allomorphs));
                var trie = new RootAllomorphTrie(ann => ann.Type() == HCFeatureSystem.Segment);
                foreach (RootAllomorph allomorph in allomorphs)
                {
                    if (allomorph.IsPattern)
                        _lexicalPatterns.Add(allomorph);
                    else
                        trie.Add(allomorph);
                }
                _allomorphTries[stratum] = trie;

                morphemes.AddRange(stratum.Entries);
                morphemes.AddRange(stratum.MorphologicalRules.OfType<AffixProcessRule>());
                morphemes.AddRange(stratum.AffixTemplates.SelectMany(t => t.Slots).SelectMany(s => s.Rules).Distinct());
            }
            _analysisRule = lang.CompileAnalysisRule(this);
            _synthesisRule = lang.CompileSynthesisRule(this);
            MaxStemCount = 2;
            PruneDisagreeingCopies = true;
            LexEntrySelector = SelectAllLexEntries;
            RuleSelector = SelectAllRules;

            _morphemes = new ReadOnlyObservableCollection<Morpheme>(morphemes);
            HasPartialRules = GetPartialMorphemes().Any(morpheme => !(morpheme is LexEntry));
            MergeEquivalentAllomorphs();
        }

        public readonly Func<LexEntry, bool> SelectAllLexEntries = entry => true;

        public readonly Func<IHCRule, bool> SelectAllRules = rule => true;

        public IEnumerable<Morpheme> GetPartialMorphemes()
        {
            var morphemes = new HashSet<Morpheme>();
            foreach (Morpheme morpheme in _morphemes)
            {
                if (morpheme.IsPartial)
                    morphemes.Add(morpheme);
            }
            return morphemes;
        }

        public ITraceManager TraceManager
        {
            get { return _traceManager; }
        }

        /// <summary>
        /// Gets or sets the number of times deletions are reapplied.
        /// </summary>
        public int DeletionReapplications { get; set; }

        /// <summary>
        /// Should we remove redundant deletion applications?
        /// Defaults to true in the constructor even though it changes the analyses returned in rare cases.
        /// </summary>
        public bool RemoveRedundantDeletionUnapplications { get; }

        /// <summary>
        /// Whether affix template walks drop partials in which a required slot can no longer unapply because
        /// the material it inserts is absent. See <see cref="RequiredSlotMaterial"/>.
        /// </summary>
        internal RequiredSlotLookaheadMode RequiredSlotLookahead { get; set; } = RequiredSlotLookaheadMode.On;

        /// <summary>
        /// Enable required-slot pruning during affix template analysis. On by default, also while
        /// <see cref="ITraceManager.IsTracing"/> is set: each pruned partial is traced as
        /// <see cref="FailureReason.UnreachableRequiredSlot"/> with the slot. Set it before parsing; changing it
        /// during a parse alters how much is pruned, not the analyses returned.
        /// </summary>
        public bool PruneRequiredSlots
        {
            get { return RequiredSlotLookahead != RequiredSlotLookaheadMode.Off; }
            set { RequiredSlotLookahead = value ? RequiredSlotLookaheadMode.On : RequiredSlotLookaheadMode.Off; }
        }

        /// <summary>
        /// Called in <see cref="RequiredSlotLookaheadMode.Shadow"/> with a kind and the template and slot it is about:
        /// "fired" (the test is true for a required slot), "violated" (a rule of a fired slot then unapplied under
        /// that partial) and "completed-under-fired" (the template walk completed with a fired slot on its path).
        /// Any "violated" or "completed-under-fired" is a soundness failure.
        /// </summary>
        internal Action<string, AffixTemplate, int> RequiredSlotShadow { get; set; }

        /// <summary>
        /// Called after each required-slot check that unified, with the number of unifications it performed.
        /// Null unless a diagnostic sets it; it may be called from several threads.
        /// </summary>
        internal Action<long> RequiredSlotCheckObserver { get; set; }

        public int MaxStemCount { get; set; }

        /// <summary>
        /// MaxAlternatives limits the number of alternatives considered.
        /// If the limit is exceeded, then MaxAlternativesExceededException is thrown.
        /// Set this value with the constructor.
        /// </summary>
        public int MaxAlternatives { get; }

        // No longer used.
        public bool MergeEquivalentAnalyses { get; set; }

        /// <summary>
        /// True if any morpheme other than a <see cref="LexEntry"/> is partial. Analysis may prune a final
        /// template that follows a non-template rule only when this is false or
        /// <see cref="AlwaysEnforceFinalTemplates"/> is set.
        /// </summary>
        public bool HasPartialRules { get; }

        /// <summary>
        /// Enforce final templates even if some of the morphemes were partial.
        /// </summary>
        public bool AlwaysEnforceFinalTemplates { get; set; }

        /// <summary>
        /// When unapplying an affix-process or compounding rule that copies a part more than once
        /// (reduplication), skip matches whose copies cannot unify segment by segment. Such a match can never
        /// survive synthesis, so this removes only doomed analyses. On by default, including while tracing.
        /// </summary>
        public bool PruneDisagreeingCopies { get; set; }

        /// <summary>
        /// Caps concurrency within a parse or generation, including the analysis cascade, affix-template
        /// unapplication, and synthesis. A value of 1 runs the work sequentially; values below 1 leave
        /// concurrency unbounded. This is constructor-only because it determines how the analysis rules compile
        /// (a value of 1 compiles the sequential cascade for unordered strata). It must remain a performance
        /// knob only: nothing that changes which analyses a parse returns, or whether
        /// <see cref="MaxAlternatives"/> is exceeded, may depend on it.
        /// <see cref="ParseWords"/> throws unless this value is 1.
        /// </summary>
        public int MaxDegreeOfParallelism { get; }

        /// <summary>
        /// <see cref="MaxDegreeOfParallelism"/> in <see cref="ParallelOptions"/> form.
        /// </summary>
        /// <param name="uncappedDegree">
        /// What to use when no cap is configured, so that a call site which already had a narrower
        /// default than TPL's -1 keeps it.
        /// </param>
        internal ParallelOptions CreateParallelOptions(int uncappedDegree = -1)
        {
            return new ParallelOptions
            {
                MaxDegreeOfParallelism = MaxDegreeOfParallelism >= 1 ? MaxDegreeOfParallelism : uncappedDegree,
            };
        }

        public Func<LexEntry, bool> LexEntrySelector { get; set; }
        public Func<IHCRule, bool> RuleSelector { get; set; }

        public Language Language
        {
            get { return _lang; }
        }

        /// <summary>
        /// Parses the specified surface form.
        /// </summary>
        public IEnumerable<Word> ParseWord(string word)
        {
            return ParseWord(word, out _, false);
        }

        public IEnumerable<Word> ParseWord(string word, out object trace)
        {
            return ParseWord(word, out trace, false);
        }

        /// <summary>
        /// Parse the specified surface form, possibly tracing the parse.
        /// If there are no analyses and guessRoot is true, then guess the root.
        /// </summary>
        public IEnumerable<Word> ParseWord(string word, out object trace, bool guessRoot)
        {
            // convert the word to its phonetic shape
            Shape shape = _lang.SurfaceStratum.CharacterDefinitionTable.Segment(word);

            var input = new Word(_lang.SurfaceStratum, shape);
            input.MergeAllomorphs = LexEntrySelector == SelectAllLexEntries && RuleSelector == SelectAllRules;
            input.Freeze();
            if (_traceManager.IsTracing)
                _traceManager.AnalyzeWord(_lang, input);
            trace = input.CurrentTrace;

            // Unapply rules
            var analyses = new ConcurrentQueue<Word>(_analysisRule.Apply(input));

#if OUTPUT_ANALYSES
            var lines = new List<string>();
            foreach (Word w in analyses)
            {
                string shapeStr = w.ToString();
                string rulesStr = string.Join(", ", w.MorphologicalRules.Select(r => r.Name));
                lines.Add(string.Format("{0} : {1}", shapeStr, rulesStr));
            }

            File.WriteAllLines("analyses.txt", lines.OrderBy(l => l));
#endif
            IList<Word> origAnalyses = guessRoot ? analyses.ToList() : null;
            IList<Word> syntheses = Synthesize(word, analyses).SelectMany(ExpandEquivalentAllomorphs).ToList();
            if (guessRoot && syntheses.Count == 0)
            {
                // Guess roots when there are no results.
                List<Word> matches = new List<Word>();
                foreach (Word analysisWord in origAnalyses)
                {
                    var lexicalGuesses = LexicalGuess(analysisWord).Distinct();
                    foreach (Word synthesisWord in lexicalGuesses)
                    {
                        foreach (Word validWord in _synthesisRule.Apply(synthesisWord).Where(IsWordValid))
                        {
                            if (IsMatch(word, validWord))
                                matches.Add(validWord);
                        }
                    }
                }

                matches.Sort((x, y) => y.Morphs.Count().CompareTo(x.Morphs.Count()));

                return matches.SelectMany(ExpandEquivalentAllomorphs);
            }
            return syntheses;
        }

        internal IEnumerable<Word> ExpandEquivalentAllomorphs(Word word)
        {
            if (!word.MergeAllomorphs)
            {
                return new[] { word };
            }
            IEnumerable<Annotation<ShapeNode>> morphs = word.Morphs;
            IReadOnlyDictionary<IMorphologicalRule, int> appliedRuleCounts = word.AppliedRuleCounts;
            IDictionary<Morpheme, int> morphCounts = new Dictionary<Morpheme, int>();
            IList<Morpheme> rules = new List<Morpheme>();
            rules.Add(word.RootAllomorph.Morpheme);
            morphCounts[word.RootAllomorph.Morpheme] = 1;
            int applicationCount = 0;
            foreach (IMorphologicalRule rule in appliedRuleCounts.Keys)
            {
                applicationCount += appliedRuleCounts[rule];
                if (rule is Morpheme morpheme)
                {
                    rules.Add(morpheme);
                    morphCounts[morpheme] = morphs.Count(m => word.GetAllomorph(m).Morpheme == morpheme);
                }
            }
            Morpheme[] applications = new Morpheme[Morphemes.Count + applicationCount];
            IEnumerable<Word> newWords = ExpandEquivalentAllomorphs(
                word,
                morphs,
                morphCounts,
                rules,
                appliedRuleCounts,
                applications,
                0,
                0,
                0
            );
            newWords = newWords.ToList();
            foreach (Word newWord in newWords)
            {
                if (!newWord.IsFrozen)
                {
                    newWord.CleanUpAllomorphs();
                    newWord.Freeze();
                }
            }
            return newWords;
        }

        private IEnumerable<Word> ExpandEquivalentAllomorphs(
            Word word,
            IEnumerable<Annotation<ShapeNode>> morphs,
            IDictionary<Morpheme, int> morphCounts,
            IList<Morpheme> rules,
            IReadOnlyDictionary<IMorphologicalRule, int> appliedRuleCounts,
            Morpheme[] applications,
            int appIndex,
            int ruleIndex,
            int ruleAppIndex
        )
        {
            if (appIndex > 0)
            {
                // Check unmerged MaxApplicationCount on previous AffixProcessRule.
                Morpheme previous = applications[appIndex - 1];
                if (previous is AffixProcessRule apRule)
                {
                    int applicationCount = 0;
                    for (int i = 0; i < appIndex; i++)
                    {
                        if (applications[i] == previous)
                            applicationCount++;
                    }
                    if (applicationCount > apRule.MaxApplicationCount)
                        yield break;
                }
            }

            if (ruleIndex == rules.Count)
            {
                yield return word;
                yield break;
            }

            Morpheme rule = rules[ruleIndex];

            // Get the allomorph for this rule application.
            int ruleAppCount = rule is MorphemicMorphologicalRule morphRule ? appliedRuleCounts[morphRule] : 1;
            Annotation<ShapeNode> ruleMorph = GetRuleMorph(word, morphs, rule, ruleAppIndex);
            string morphId = ruleMorph != null ? word.GetMorphID(ruleMorph) : null;
            Allomorph allomorph = ruleMorph != null ? word.GetAllomorph(ruleMorph) : null;

            // Increment rule indices for the next recursive call.
            ruleAppIndex++;
            if (ruleAppIndex == ruleAppCount)
            {
                ruleIndex++;
                ruleAppIndex = 0;
            }

            applications[appIndex] = rule;
            foreach (
                Word expansion in ExpandEquivalentAllomorphs(
                    word,
                    morphs,
                    morphCounts,
                    rules,
                    appliedRuleCounts,
                    applications,
                    appIndex + 1,
                    ruleIndex,
                    ruleAppIndex
                )
            )
            {
                yield return expansion;
            }

            if (allomorph == null)
                yield break;

            foreach (Allomorph equivalent in allomorph.Equivalents)
            {
                Word equivalentWord = word.Clone();
                ReplaceRuleAllomorphs(equivalentWord, morphs, morphId, allomorph, equivalent);
                applications[appIndex] = equivalent.Morpheme;
                foreach (
                    Word expansion in ExpandEquivalentAllomorphs(
                        equivalentWord,
                        morphs,
                        morphCounts,
                        rules,
                        appliedRuleCounts,
                        applications,
                        appIndex + 1,
                        ruleIndex,
                        ruleAppIndex
                    )
                )
                {
                    yield return expansion;
                }
            }
        }

        private Annotation<ShapeNode> GetRuleMorph(
            Word word,
            IEnumerable<Annotation<ShapeNode>> morphs,
            Morpheme rule,
            int ruleAppIndex
        )
        {
            HashSet<string> morphIds = null;
            int ruleAppCount = 0;
            foreach (Annotation<ShapeNode> morph in morphs)
            {
                Allomorph allomorph = word.GetAllomorph(morph);
                if (allomorph.Morpheme == rule)
                {
                    string morphId = word.GetMorphID(morph);
                    if (morphId == Word.NonHeadMorphID)
                        continue;
                    if (ruleAppIndex == 0)
                        return morph;
                    if (morphIds == null)
                        morphIds = new HashSet<string>();
                    if (morphIds.Contains(morphId))
                        continue;
                    if (ruleAppIndex == ruleAppCount)
                        return morph;
                    morphIds.Add(morphId);
                    ruleAppCount++;
                }
            }
            return null;
        }

        private void ReplaceRuleAllomorphs(
            Word word,
            IEnumerable<Annotation<ShapeNode>> morphs,
            string morphId,
            Allomorph allomorph,
            Allomorph equivalent
        )
        {
            int morphIndex = 0;
            foreach (Annotation<ShapeNode> morph in morphs)
            {
                if (word.GetMorphID(morph) == morphId)
                {
                    Annotation<ShapeNode> newMorph = word.Morphs.ToList()[morphIndex];
                    word.ReplaceAllomorph(newMorph, allomorph, equivalent);
                }
                morphIndex++;
            }
        }

        /// <summary>
        /// Eagerly parses surface forms in input order, capturing each parse's exception and trace in its result.
        /// Requires a Morpher constructed with maxDegreeOfParallelism: 1. Tracing runs the batch serially.
        /// Keep the Language, settings, and tracing fixed until completion; selectors and custom rules must
        /// support concurrent calls when maxWordConcurrency is greater than 1 and tracing is disabled.
        /// Do not overlap traced calls sharing a trace manager. Failed parses have empty analyses.
        /// Progress receives the input index and surface form, with a null result at the start and the
        /// completed result at the finish. It runs on parsing threads (the calling thread for serial batches),
        /// possibly concurrently, and must be fast and thread-safe. Progress exceptions are not caught: they end the
        /// batch and propagate to the caller (wrapped in an AggregateException when words run concurrently).
        /// Batch argument validation and input enumeration errors propagate to the caller.
        /// </summary>
        public IReadOnlyList<WordParseResult> ParseWords(
            IEnumerable<string> words,
            int maxWordConcurrency = 4,
            bool guessRoot = false,
            Action<int, string, WordParseResult> progress = null
        )
        {
            if (words == null)
                throw new ArgumentNullException(nameof(words));
            if (maxWordConcurrency < 1)
                throw new ArgumentOutOfRangeException(nameof(maxWordConcurrency));
            if (MaxDegreeOfParallelism != 1)
            {
                throw new InvalidOperationException(
                    "ParseWords requires a Morpher constructed with maxDegreeOfParallelism: 1."
                );
            }

            string[] inputs = words.ToArray();
            var results = new WordParseResult[inputs.Length];
            void Parse(int index)
            {
                object trace = null;
                progress?.Invoke(index, inputs[index], null);
                try
                {
                    var analyses = ParseWord(inputs[index], out trace, guessRoot).ToList().AsReadOnly();
                    results[index] = new WordParseResult(inputs[index], analyses, trace, null);
                }
                catch (Exception error)
                {
                    results[index] = new WordParseResult(inputs[index], Array.Empty<Word>(), trace, error);
                }
                progress?.Invoke(index, inputs[index], results[index]);
            }

            if (_traceManager.IsTracing || maxWordConcurrency == 1)
            {
                for (int i = 0; i < inputs.Length; i++)
                    Parse(i);
            }
            else
            {
                Parallel.For(
                    0,
                    inputs.Length,
                    new ParallelOptions { MaxDegreeOfParallelism = maxWordConcurrency },
                    Parse
                );
            }

            return Array.AsReadOnly(results);
        }

        /// <summary>
        /// Generates surface forms from the specified word synthesis information.
        /// </summary>
        public IEnumerable<string> GenerateWords(
            LexEntry rootEntry,
            IEnumerable<Morpheme> otherMorphemes,
            FeatureStruct realizationalFS
        )
        {
            return GenerateWords(rootEntry, otherMorphemes, realizationalFS, out _);
        }

        public IEnumerable<string> GenerateWords(
            LexEntry rootEntry,
            IEnumerable<Morpheme> otherMorphemes,
            FeatureStruct realizationalFS,
            out object trace
        )
        {
            Stack<Tuple<IMorphologicalRule, RootAllomorph>>[] rulePermutations = PermuteRules(otherMorphemes.ToArray())
                .ToArray();

            object rootTrace = _traceManager.IsTracing ? _traceManager.GenerateWords(_lang) : null;
            trace = rootTrace;

            var words = new ConcurrentBag<string>();

            Exception exception = null;
            Parallel.ForEach(
                rootEntry.Allomorphs.SelectMany(
                    a => rulePermutations,
                    (a, p) => new { Allomorph = a, RulePermutation = p }
                ),
                CreateParallelOptions(),
                (synthesisInfo, state) =>
                {
                    try
                    {
                        var synthesisWord = new Word(synthesisInfo.Allomorph, realizationalFS);
                        foreach (Tuple<IMorphologicalRule, RootAllomorph> rule in synthesisInfo.RulePermutation)
                        {
                            synthesisWord.MorphologicalRuleUnapplied(rule.Item1);
                            if (rule.Item2 != null)
                                synthesisWord.NonHeadUnapplied(new Word(rule.Item2, new FeatureStruct()));
                        }

                        synthesisWord.CurrentTrace = rootTrace;

                        if (_traceManager.IsTracing)
                            _traceManager.SynthesizeWord(_lang, synthesisWord);

                        synthesisWord.Freeze();

                        foreach (Word validWord in _synthesisRule.Apply(synthesisWord).Where(IsWordValid))
                        {
                            if (_traceManager.IsTracing)
                                _traceManager.Successful(_lang, validWord);
                            words.Add(validWord.Shape.ToString(_lang.SurfaceStratum.CharacterDefinitionTable, false));
                        }
                    }
                    catch (Exception e)
                    {
                        state.Stop();
                        exception = e;
                    }
                }
            );

            if (exception != null)
                throw exception;

            return words.Distinct();
        }

        private IEnumerable<Stack<Tuple<IMorphologicalRule, RootAllomorph>>> PermuteRules(
            Morpheme[] morphemes,
            int index = 0
        )
        {
            if (index == morphemes.Length)
            {
                yield return new Stack<Tuple<IMorphologicalRule, RootAllomorph>>();
            }
            else
            {
                if (morphemes[index] is LexEntry entry)
                {
                    foreach (RootAllomorph allo in entry.Allomorphs)
                    {
                        foreach (
                            Stack<Tuple<IMorphologicalRule, RootAllomorph>> permutation in PermuteRules(
                                morphemes,
                                index + 1
                            )
                        )
                        {
                            permutation.Push(Tuple.Create((IMorphologicalRule)null, allo));
                            yield return permutation;
                        }
                    }
                }
                else
                {
                    foreach (
                        Stack<Tuple<IMorphologicalRule, RootAllomorph>> permutation in PermuteRules(
                            morphemes,
                            index + 1
                        )
                    )
                    {
                        permutation.Push(Tuple.Create((IMorphologicalRule)morphemes[index], (RootAllomorph)null));
                        yield return permutation;
                    }
                }
            }
        }

        private IEnumerable<Word> Synthesize(string word, ConcurrentQueue<Word> analyses)
        {
            if (MaxDegreeOfParallelism == 1)
                return SynthesizeSequential(word, analyses);
            return SynthesizeParallel(word, analyses);
        }

        private IEnumerable<Word> SynthesizeSequential(string word, IEnumerable<Word> analyses)
        {
            var matches = new HashSet<Word>(FreezableEqualityComparer<Word>.Default);
            int alternativeCount = 0;
            var searchCache =
                new ConcurrentDictionary<Stratum, ConcurrentDictionary<Shape, IEnumerable<RootAllomorph>>>();
            foreach (Word analysisWord in analyses)
            {
                foreach (Word synthesisWord in LexicalLookup(analysisWord, searchCache))
                {
                    alternativeCount++;
                    if (MaxAlternatives > 0 && alternativeCount > MaxAlternatives)
                        throw new MaxAlternativesExceededException("MaxAlternatives exceeded");
                    foreach (Word validWord in _synthesisRule.Apply(synthesisWord).Where(IsWordValid))
                    {
                        if (IsMatch(word, validWord))
                            matches.Add(validWord);
                    }
                }
            }
            return matches;
        }

        private IEnumerable<Word> SynthesizeParallel(string word, ConcurrentQueue<Word> analyses)
        {
            var matches = new ConcurrentBag<Word>();
            int alternativeCount = 0;
            Exception exception = null;
            var searchCache =
                new ConcurrentDictionary<Stratum, ConcurrentDictionary<Shape, IEnumerable<RootAllomorph>>>();
            Parallel.ForEach(
                Partitioner.Create(0, analyses.Count),
                CreateParallelOptions(Environment.ProcessorCount),
                (range, state) =>
                {
                    try
                    {
                        for (int i = 0; i < range.Item2 - range.Item1; i++)
                        {
                            analyses.TryDequeue(out Word analysisWord);
                            foreach (Word synthesisWord in LexicalLookup(analysisWord, searchCache))
                            {
                                if (
                                    MaxAlternatives > 0
                                    && Interlocked.Increment(ref alternativeCount) > MaxAlternatives
                                )
                                {
                                    throw new MaxAlternativesExceededException("MaxAlternatives exceeded");
                                }
                                foreach (Word validWord in _synthesisRule.Apply(synthesisWord).Where(IsWordValid))
                                {
                                    if (IsMatch(word, validWord))
                                        matches.Add(validWord);
                                }
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        state.Stop();
                        exception = e;
                    }
                }
            );
            if (exception != null)
                throw exception;
            return matches.Distinct(FreezableEqualityComparer<Word>.Default);
        }

        internal IEnumerable<Word> SynthesizeWord(Word input)
        {
            return _synthesisRule.Apply(input).Where(IsWordValid);
        }

        internal IEnumerable<RootAllomorph> SearchRootAllomorphs(
            Stratum stratum,
            Shape shape,
            ConcurrentDictionary<Stratum, ConcurrentDictionary<Shape, IEnumerable<RootAllomorph>>> searchCache = null
        )
        {
            RootAllomorphTrie alloSearcher;
            if (searchCache == null)
            {
                alloSearcher = _allomorphTries[stratum];
                return alloSearcher.Search(shape).Distinct();
            }
            searchCache.GetOrAdd(
                stratum,
                _ => new ConcurrentDictionary<Shape, IEnumerable<RootAllomorph>>(
                    FreezableEqualityComparer<Shape>.Default
                )
            );
            ConcurrentDictionary<Shape, IEnumerable<RootAllomorph>> shapeCache = searchCache[stratum];
            IEnumerable<RootAllomorph> allomorphs;
            if (shapeCache.TryGetValue(shape, out allomorphs))
            {
                return allomorphs;
            }
            alloSearcher = _allomorphTries[stratum];
            allomorphs = alloSearcher.Search(shape).Distinct().ToArray();
            if (shapeCache.Count() < 10000) // Arbitrary limit to avoid unbounded memory growth.
                shapeCache[shape] = allomorphs;
            return allomorphs;
        }

        internal IEnumerable<Word> LexicalLookup(
            Word input,
            ConcurrentDictionary<Stratum, ConcurrentDictionary<Shape, IEnumerable<RootAllomorph>>> searchCache = null
        )
        {
            if (_traceManager.IsTracing)
                _traceManager.LexicalLookup(input.Stratum, input);
            foreach (RootAllomorph allomorph in SearchRootAllomorphs(input.Stratum, input.Shape, searchCache))
            {
                if (allomorph.Equivalent != null && input.MergeAllomorphs)
                    continue;
                if ((allomorph.Morpheme is LexEntry entry) && LexEntrySelector(entry))
                {
                    if (
                        entry.SyntacticFeatureStruct != null
                        && !entry.SyntacticFeatureStruct.IsUnifiable(input.SyntacticFeatureStruct)
                    )
                    { // Lookup fails because syntactic features don't match.
                        if (_traceManager.IsTracing)
                        {
                            Word traceWord = input.Clone();
                            traceWord.RootAllomorph = allomorph;
                            traceWord.Freeze();
                            _traceManager.SynthesizeWord(_lang, traceWord);
                            // the Failed trace must follow a SynthesizeWord trace
                            // to avoid problems in the next iteration of the loop.
                            _traceManager.Failed(
                                Language,
                                traceWord,
                                FailureReason.LexicalLookupFeatures,
                                allomorph,
                                input.SyntacticFeatureStruct
                            );
                        }
                        continue;
                    }
                    Word newWord = input.Clone();
                    newWord.RootAllomorph = allomorph;
                    if (_traceManager.IsTracing)
                        _traceManager.SynthesizeWord(_lang, newWord);
                    newWord.Freeze();
                    if (!newWord.CheckAnalysisCoOccurrenceRules(this))
                        continue;
                    yield return newWord;
                }
            }
        }

        /// <summary>
        /// Match the input against lexical patterns and return matches.
        /// </summary>
        private IEnumerable<Word> LexicalGuess(Word input)
        {
            if (_traceManager.IsTracing)
                _traceManager.LexicalLookup(input.Stratum, input);
            CharacterDefinitionTable table = input.Stratum.CharacterDefinitionTable;
            IEnumerable<ShapeNode> shapeNodes = input.Shape.GetNodes(input.Range);
            foreach (RootAllomorph lexicalPattern in _lexicalPatterns)
            {
                HashSet<string> shapeSet = new HashSet<string>();
                IEnumerable<ShapeNode> shapePattern = lexicalPattern.Segments.Shape.GetNodes(
                    lexicalPattern.Segments.Shape.Range
                );
                foreach (List<ShapeNode> match in MatchNodesWithPattern(shapeNodes.ToList(), shapePattern.ToList()))
                {
                    IEnumerable<string> shapeStrings = new List<string>() { match.ToString(table, false) };
                    // We could set shapeStrings to GetShapeStrings(match, table),
                    // but that produces spurious ambiguities that don't seem to have any value.
                    foreach (string shapeString in shapeStrings)
                    {
                        if (shapeSet.Contains(shapeString))
                            // Avoid duplicates caused by multiple paths through pattern (e.g. ([Seg])([Seg])).
                            continue;
                        shapeSet.Add(shapeString);
                        // Create a root allomorph for the guess.
                        var root = new RootAllomorph(new Segments(table, shapeString)) { Guessed = true };
                        root.AllomorphCoOccurrenceRules.AddRange(lexicalPattern.AllomorphCoOccurrenceRules);
                        root.Environments.AddRange(lexicalPattern.Environments);
                        root.Properties.AddRange(lexicalPattern.Properties);
                        root.StemName = lexicalPattern.StemName;
                        root.IsBound = lexicalPattern.IsBound;
                        // Create a lexical entry to hold the root allomorph.
                        // (The root's Morpheme will point to the lexical entry.)
                        var lexEntry = new LexEntry
                        {
                            Id = shapeString,
                            Gloss = shapeString,
                            IsPartial = input.SyntacticFeatureStruct.IsEmpty,
                            SyntacticFeatureStruct = input.SyntacticFeatureStruct,
                            Stratum = input.Stratum,
                        };
                        lexEntry.Allomorphs.Add(root);
                        // Point the root allomorph to the lexical pattern in FieldWorks.
                        if (lexicalPattern.Morpheme != null)
                        {
                            // Copy Morpheme fields.
                            Morpheme morpheme = lexicalPattern.Morpheme;
                            lexEntry.MorphemeCoOccurrenceRules.AddRange(morpheme.MorphemeCoOccurrenceRules);
                            lexEntry.Properties.AddRange(morpheme.Properties);
                            lexEntry.Stratum = morpheme.Stratum;
                            LexEntry patternEntry = (LexEntry)morpheme;
                            if (patternEntry != null)
                            {
                                // Copy LexEntry fields.
                                lexEntry.MprFeatures = patternEntry.MprFeatures;
                                lexEntry.SyntacticFeatureStruct = patternEntry.SyntacticFeatureStruct;
                                lexEntry.IsPartial = patternEntry.IsPartial;
                            }
                        }
                        // Create a new word that uses the root allomorph.
                        Word newWord = input.Clone();
                        newWord.RootAllomorph = root;
                        if (_traceManager.IsTracing)
                            _traceManager.SynthesizeWord(_lang, newWord);
                        newWord.Freeze();
                        yield return newWord;
                    }
                }
            }
        }

        /// <summary>
        /// Match the shape nodes against the shape pattern.
        /// This can produce multiple outputs if there is more than one path.
        /// The outputs can be different because it unifies the nodes.
        /// </summary>
        public IEnumerable<List<ShapeNode>> MatchNodesWithPattern(
            IList<ShapeNode> nodes,
            IList<ShapeNode> pattern,
            int n = 0,
            int p = 0,
            bool obligatory = false,
            List<ShapeNode> prefix = null
        )
        {
            var results = new List<List<ShapeNode>>();
            if (prefix == null)
                prefix = new List<ShapeNode>();
            if (pattern.Count == p)
            {
                if (nodes.Count == n)
                    // We match because we are at the end of both the pattern and the nodes.
                    results.Add(prefix);
                return results;
            }
            if (pattern[p].Annotation.Optional && !obligatory)
                // Try skipping this item in the pattern.
                results.AddRange(MatchNodesWithPattern(nodes, pattern, n, p + 1, false, prefix));
            if (nodes.Count == n)
            {
                // We fail to match because we are at the end of the nodes but not the pattern.
                return results;
            }
            ShapeNode newNode = UnifyShapeNodes(nodes[n], pattern[p]);
            if (newNode == null)
                // We fail because the pattern didn't match the node here.
                return results;
            // Make a copy of prefix to avoid crosstalk and add newNode.
            prefix = new List<ShapeNode>(prefix) { newNode };
            if (pattern[p].Annotation.Iterative)
                // Try using this item in the pattern again.
                results.AddRange(MatchNodesWithPattern(nodes, pattern, n + 1, p, true, prefix));
            // Try the remainder of the nodes against the remainder of the pattern.
            results.AddRange(MatchNodesWithPattern(nodes, pattern, n + 1, p + 1, false, prefix));
            return results;
        }

        ShapeNode UnifyShapeNodes(ShapeNode node, ShapeNode pattern)
        {
            FeatureStruct fs = null;
            node.Annotation.FeatureStruct.Unify(pattern.Annotation.FeatureStruct, out fs);
            if (fs == null)
                return null;
            if (fs.ValueEquals(node.Annotation.FeatureStruct))
                return node;
            return new ShapeNode(fs);
        }

        private IEnumerable<string> GetShapeStrings(IList<ShapeNode> nodes, CharacterDefinitionTable table)
        {
            IList<string> strings = new List<string>();
            if (nodes.Count == 0)
            {
                // We are at the end of the nodes.
                strings.Add("");
                return strings;
            }

            // Pop the first node.
            ShapeNode node = nodes[0];
            nodes.RemoveAt(0);

            // Get suffixes.
            IEnumerable<string> suffixes = GetShapeStrings(nodes, table);
            if ((node.Annotation.Type() == HCFeatureSystem.Boundary) || node.IsDeleted())
                // Skip this node.
                return suffixes;
            IEnumerable<string> strReps = table.GetMatchingStrReps(node);
            if (strReps.Count() == 0)
                // Skip this node;
                return suffixes;

            // Get string reps with unique feature structures.
            IList<string> uniqueStrReps = new List<string>();
            foreach (string strRep in strReps)
            {
                CharacterDefinition cd = table[strRep];
                bool found = false;
                foreach (string uniqueStrRep in uniqueStrReps)
                {
                    CharacterDefinition uniqueCd = table[uniqueStrRep];
                    if (uniqueCd.FeatureStruct.ValueEquals(cd.FeatureStruct))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                    uniqueStrReps.Add(strRep);
            }

            // take the cross-product of uniqueStrReps and suffixes.
            foreach (string uniqueStrRep in uniqueStrReps)
            {
                foreach (string suffix in suffixes)
                    strings.Add(uniqueStrRep + suffix);
            }
            return strings;
        }

        private bool IsWordValid(Word word)
        {
            if (
                !word.RealizationalFeatureStruct.IsUnifiable(word.SyntacticFeatureStruct)
                || !word.IsAllMorphologicalRulesApplied
            )
            {
                if (_traceManager.IsTracing)
                    _traceManager.Failed(_lang, word, FailureReason.PartialParse, null, null);
                return false;
            }

            Feature feature = word.ObligatorySyntacticFeatures.FirstOrDefault(f =>
                !ContainsFeature(
                    word.SyntacticFeatureStruct,
                    f,
                    new HashSet<FeatureStruct>(new ReferenceEqualityComparer<FeatureStruct>())
                )
            );
            if (feature != null)
            {
                if (_traceManager.IsTracing)
                    _traceManager.Failed(_lang, word, FailureReason.ObligatorySyntacticFeatures, null, feature);
                return false;
            }

            return word.Allomorphs.All(allo => allo.IsWordValid(this, word));
        }

        private bool IsMatch(string word, Word validWord)
        {
            if (_lang.SurfaceStratum.CharacterDefinitionTable.IsMatch(word, validWord.Shape))
            {
                if (_traceManager.IsTracing)
                    _traceManager.Successful(_lang, validWord);
                return true;
            }
            else if (_traceManager.IsTracing)
            {
                _traceManager.Failed(_lang, validWord, FailureReason.SurfaceFormMismatch, null, word);
            }
            return false;
        }

        private bool ContainsFeature(FeatureStruct fs, Feature feature, ISet<FeatureStruct> visited)
        {
            if (visited.Contains(fs))
                return false;

            if (fs.ContainsFeature(feature))
                return true;

            if (fs.Features.OfType<ComplexFeature>().Any(cf => ContainsFeature(fs.GetValue(cf), feature, visited)))
                return true;

            return false;
        }

        public IEnumerable<WordAnalysis> AnalyzeWord(string word)
        {
            try
            {
                return ParseWord(word).Select(CreateWordAnalysis);
            }
            catch (InvalidShapeException)
            {
                return Enumerable.Empty<WordAnalysis>();
            }
        }

        public IEnumerable<WordAnalysis> AnalyzeWord(string word, bool guessRoot)
        {
            try
            {
                return ParseWord(word, out _, guessRoot).Select(CreateWordAnalysis);
            }
            catch (InvalidShapeException)
            {
                return Enumerable.Empty<WordAnalysis>();
            }
        }

        private WordAnalysis CreateWordAnalysis(Word result)
        {
            int rootMorphemeIndex = -1;
            var morphemes = new List<IMorpheme>();
            int i = 0;
            foreach (Allomorph allo in result.AllomorphsInMorphOrder)
            {
                morphemes.Add(allo.Morpheme);
                if (allo == result.RootAllomorph)
                    rootMorphemeIndex = i;
                i++;
            }

            FeatureSymbol pos = result.SyntacticFeatureStruct.PartsOfSpeech().FirstOrDefault();
            return new WordAnalysis(morphemes, rootMorphemeIndex, pos?.ID);
        }

        internal IEnumerable<Word> ApplyAnalysisAndLookup(string word)
        {
            // convert the word to its phonetic shape
            Shape shape = _lang.SurfaceStratum.CharacterDefinitionTable.Segment(word);

            var input = new Word(_lang.SurfaceStratum, shape);
            input.Freeze();

            // Unapply rules
            foreach (Word analysis in _analysisRule.Apply(input))
            {
                foreach (Word lexicalWord in LexicalLookup(analysis))
                {
                    yield return lexicalWord;
                }
            }
        }

        internal IEnumerable<Word> ApplyAnalysis(string word)
        {
            // convert the word to its phonetic shape
            Shape shape = _lang.SurfaceStratum.CharacterDefinitionTable.Segment(word);

            var input = new Word(_lang.SurfaceStratum, shape);
            input.Freeze();

            return new ConcurrentQueue<Word>(_analysisRule.Apply(input));
        }

        public IReadOnlyObservableCollection<IMorpheme> Morphemes
        {
            get { return _morphemes; }
        }

        public IEnumerable<string> GenerateWords(WordAnalysis wordAnalysis)
        {
            if (wordAnalysis.Morphemes.Count == 0)
                return Enumerable.Empty<string>();

            List<Morpheme> morphemes = wordAnalysis.Morphemes.Cast<Morpheme>().ToList();
            var rootEntry = (LexEntry)morphemes[wordAnalysis.RootMorphemeIndex];
            var realizationalFS = new FeatureStruct();
            var results = new HashSet<string>();
            foreach (
                Stack<Morpheme> otherMorphemes in PermuteOtherMorphemes(
                    morphemes,
                    wordAnalysis.RootMorphemeIndex - 1,
                    wordAnalysis.RootMorphemeIndex + 1
                )
            )
            {
                results.UnionWith(GenerateWords(rootEntry, otherMorphemes, realizationalFS));
            }
            return results;
        }

        private IEnumerable<Stack<Morpheme>> PermuteOtherMorphemes(
            List<Morpheme> morphemes,
            int leftIndex,
            int rightIndex
        )
        {
            if (leftIndex == -1 && rightIndex == morphemes.Count)
            {
                yield return new Stack<Morpheme>();
            }
            else
            {
                if (rightIndex < morphemes.Count)
                {
                    foreach (Stack<Morpheme> p in PermuteOtherMorphemes(morphemes, leftIndex, rightIndex + 1))
                    {
                        p.Push(morphemes[rightIndex]);
                        yield return p;
                    }
                }

                if (leftIndex > -1)
                {
                    foreach (Stack<Morpheme> p in PermuteOtherMorphemes(morphemes, leftIndex - 1, rightIndex))
                    {
                        p.Push(morphemes[leftIndex]);
                        yield return p;
                    }
                }
            }
        }

        /// <summary>
        /// Does this stratum block final templates?
        /// </summary>
        internal bool IsBlockingStratum(Stratum stratum)
        {
            if (stratum.PhonologicalRules.Count > 0)
                return true;
            for (int i = _lang.Strata.Count - 1; i >= 0; i--)
            {
                if (RuleSelector(_lang.Strata[i]))
                    return stratum == _lang.Strata[i];
            }
            return false;
        }

        /// <summary>
        /// Merge equivalent allomorphs that are not involved in co-occurrence rules.
        /// </summary>
        private void MergeEquivalentAllomorphs()
        {
            // Clear all equivalences.
            foreach (Morpheme morpheme in _morphemes)
            {
                for (int i = 0; i < morpheme.AllomorphCount; i++)
                {
                    Allomorph allomorph = morpheme.GetAllomorph(i);
                    allomorph.Equivalent = null;
                    allomorph.Equivalents.Clear();
                }
            }

            // Find all other morphemes and allomorphs that are involved in co-occurrence rules.
            var otherAllomorphs = new HashSet<Allomorph>();
            var otherMorphemes = new HashSet<Morpheme>();
            foreach (Morpheme morpheme in _morphemes)
            {
                foreach (MorphemeCoOccurrenceRule rule in morpheme.MorphemeCoOccurrenceRules)
                {
                    foreach (Morpheme other in rule.Others)
                    {
                        otherMorphemes.Add(other);
                    }
                }
                for (int i = 0; i < morpheme.AllomorphCount; i++)
                {
                    Allomorph allomorph = morpheme.GetAllomorph(i);
                    foreach (AllomorphCoOccurrenceRule rule in allomorph.AllomorphCoOccurrenceRules)
                    {
                        foreach (Allomorph other in rule.Others)
                        {
                            otherAllomorphs.Add(other);
                        }
                    }
                }
            }

            // Merge equivalent allomorphs that are not involved in co-occurrence rules.
            var equivalentAllomorph = new Dictionary<Allomorph, Allomorph>(AllomorphComparer);
            var duplicateAllomorphs = new HashSet<Allomorph>();
            foreach (Morpheme morpheme in _morphemes)
            {
                if (morpheme is MorphemicMorphologicalRule mmRule && mmRule.Slots.Count > 0)
                    continue;
                if (otherMorphemes.Contains(morpheme))
                    continue;
                for (int i = 0; i < morpheme.AllomorphCount; i++)
                {
                    Allomorph allomorph = morpheme.GetAllomorph(i);
                    if (IsDisjunctiveAllomorph(allomorph))
                        continue;
                    if (otherAllomorphs.Contains(allomorph))
                        continue;
                    if (equivalentAllomorph.TryGetValue(allomorph, out Allomorph equivalent))
                    {
                        allomorph.Equivalent = equivalent;
                        equivalent.Equivalents.Add(allomorph);
                        duplicateAllomorphs.Add(equivalent);
                        continue;
                    }
                    equivalentAllomorph[allomorph] = allomorph;
                }
            }

            // Compute MergedMaxApplicationCount for equivalent AffixProcessRules.
            foreach (Allomorph allomorph in duplicateAllomorphs)
            {
                if (allomorph.Morpheme is AffixProcessRule apRule)
                {
                    var morphemes = new HashSet<Morpheme> { apRule };
                    foreach (Allomorph equivalent in allomorph.Equivalents)
                    {
                        morphemes.Add(equivalent.Morpheme);
                    }
                    int maxCountSum = morphemes.Sum(m => (m as AffixProcessRule)?.MaxApplicationCount ?? 1);
                    apRule.MergedMaxApplicationCount = Math.Max(maxCountSum, apRule.MergedMaxApplicationCount);
                }
            }
        }

        private bool IsDisjunctiveAllomorph(Allomorph allomorph)
        {
            for (int i = 0; i < allomorph.Morpheme.AllomorphCount; i++)
            {
                Allomorph other = allomorph.Morpheme.GetAllomorph(i);
                if (other != allomorph && !other.FreeFluctuatesWith(allomorph))
                    return true;
            }
            return false;
        }
    }
}
