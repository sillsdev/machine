using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SIL.Machine.Morphology.HermitCrab.Conformance;

public class RunReport
{
    public List<FixtureResult> Results { get; } = new();
    public int FixtureCount { get; set; }
    public int ExcludedPathologicalCount { get; set; }

    public int Passed => Results.Count(r => r.Outcome == FixtureOutcome.Passed);
    public int Failed => Results.Count(r => r.Outcome == FixtureOutcome.Failed);
    public int Skipped => Results.Count(r => r.Outcome == FixtureOutcome.Skipped);
}

/// <summary>
/// Runs fixtures under conformance/languages and conformance/edge-cases. Self-check mode is a
/// custom, in-process loop (it needs per-word signature-SET comparison against words.yaml and
/// traced-rules verification, neither of which <see cref="MaterializedRunner"/> does). Adapter mode instead
/// materializes each fixture onto disk and hands it to
/// <see cref="MaterializedRunner"/> + <see cref="AdapterEngine"/> -- see <see cref="FixtureMaterializer"/>.
/// </summary>
public static class Runner
{
    /// <summary>The capabilities the C# engine declares. A fixture that <c>requires</c> another is skipped.</summary>
    public static readonly IReadOnlySet<string> DefaultCapabilities = new HashSet<string>
    {
        "phonology",
        MorpherSettings.Capability,
    };

    public static RunReport RunSelfCheck(
        List<Fixture> fixtures,
        bool includePathological,
        IReadOnlySet<string> engineCapabilities,
        bool propose,
        TextWriter proposeOutput,
        UpstreamResolver upstream = null
    )
    {
        upstream ??= UpstreamResolver.CreateDefault();
        var report = new RunReport();
        report.FixtureCount = fixtures.Count;
        foreach (Fixture fixture in fixtures)
        {
            foreach (WordRun run in fixture.Words.Runs)
            {
                FixtureResult result = RunOneSelfCheck(
                    fixture,
                    run,
                    includePathological,
                    engineCapabilities,
                    propose,
                    proposeOutput,
                    upstream
                );
                if (result == null)
                    report.ExcludedPathologicalCount++;
                else
                    report.Results.Add(result);
            }
        }
        return report;
    }

    private static FixtureResult RunOneSelfCheck(
        Fixture fixture,
        WordRun run,
        bool includePathological,
        IReadOnlySet<string> engineCapabilities,
        bool propose,
        TextWriter proposeOutput,
        UpstreamResolver upstream
    )
    {
        string runId = run.Name == "default" ? fixture.Id : $"{fixture.Id} [variant {run.Name}]";
        var result = new FixtureResult { FixtureId = runId };

        List<string> derivedRequires = RequiresDerivation.Derive(
            fixture.GrammarPath,
            fixture.Words.Runs.Select(r => r.Morpher)
        );
        if (
            !new HashSet<string>(derivedRequires, StringComparer.Ordinal).SetEquals(
                new HashSet<string>(fixture.Words.Requires, StringComparer.Ordinal)
            )
        )
        {
            result.Outcome = FixtureOutcome.Failed;
            result.Reason =
                $"words.yaml error: requires [{string.Join(",", fixture.Words.Requires)}] does not match "
                + $"grammar-derived [{string.Join(",", derivedRequires)}]";
            return result;
        }

        bool isPathological = fixture.Words.BudgetMs.HasValue;
        if (isPathological && !includePathological)
            return null;

        FixtureResult upstreamSkip = UpstreamSkip(fixture, runId, upstream);
        if (upstreamSkip != null)
            return upstreamSkip;

        List<string> missingCapabilities = fixture.Words.Requires.Where(r => !engineCapabilities.Contains(r)).ToList();
        if (missingCapabilities.Count > 0)
        {
            result.Outcome = FixtureOutcome.Skipped;
            result.Reason =
                $"requires [{string.Join(",", fixture.Words.Requires)}], missing [{string.Join(",", missingCapabilities)}]";
            return result;
        }

        var sw = Stopwatch.StartNew();
        try
        {
            RunWithBudget(fixture, run, result, propose, proposeOutput);
            sw.Stop();
            result.ElapsedMs = sw.ElapsedMilliseconds;

            if (fixture.Words.ExpectCrash)
            {
                result.Outcome = FixtureOutcome.Failed;
                result.Reason = "expected crash, engine produced output";
            }
            else
            {
                bool overBudget = fixture.Words.BudgetMs.HasValue && result.ElapsedMs > fixture.Words.BudgetMs.Value;
                if (overBudget)
                {
                    result.Outcome = FixtureOutcome.Failed;
                    result.Reason = $"exceeded wall-clock budget ({result.ElapsedMs}ms > {fixture.Words.BudgetMs}ms)";
                }
                else if (result.WordResults.All(w => w.Passed))
                {
                    result.Outcome = FixtureOutcome.Passed;
                }
                else
                {
                    result.Outcome = FixtureOutcome.Failed;
                    // Name the words. A bare count cannot be diagnosed from a CI log on a machine you cannot reach.
                    WordResult[] mismatched = result.WordResults.Where(word => !word.Passed).ToArray();
                    int total = result.WordResults.Count;
                    string named = string.Join(
                        "; ",
                        mismatched.Take(5).Select(word => $"{word.Word}: {Truncate(word.Detail)}")
                    );
                    string more = mismatched.Length > 5 ? $"; and {mismatched.Length - 5} more" : "";
                    result.Reason = $"{mismatched.Length}/{total} word(s) mismatched: {named}{more}";
                }
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            result.ElapsedMs = sw.ElapsedMilliseconds;
            // As in adapter mode, only the engine's own crash matches expect_crash; a timeout or a harness
            // failure is a failure.
            if (fixture.Words.ExpectCrash && ex is EngineCrashException)
            {
                result.Outcome = FixtureOutcome.Passed;
                result.Reason = $"engine crashed as expected (words.yaml expect_crash: true): {ex.Message}";
            }
            else
            {
                result.Outcome = FixtureOutcome.Failed;
                result.Reason = $"engine crashed in run '{run.Name}': {ex.Message}";
            }
        }

        return result;
    }

    /// <summary>A SKIPPED result when the fixture has an <c>affects: engine</c> upstream entry this build does not
    /// satisfy, else null. Such a fixture's expectations come from a change this build lacks.</summary>
    private static FixtureResult UpstreamSkip(Fixture fixture, string runId, UpstreamResolver upstream)
    {
        string reason = upstream.SkipReason(fixture.Words);
        return reason.Length == 0
            ? null
            : new FixtureResult
            {
                FixtureId = runId,
                Outcome = FixtureOutcome.Skipped,
                Reason = reason,
                UpstreamPending = true,
            };
    }

    // Mirrors MaterializedRunner.RunWithBudget's watchdog shape (see that method's doc comment) -- a
    // budgeted fixture gets the same "background thread + Task.Wait" timeout enforcement.
    private static void RunWithBudget(
        Fixture fixture,
        WordRun run,
        FixtureResult result,
        bool propose,
        TextWriter proposeOutput
    )
    {
        if (!fixture.Words.BudgetMs.HasValue)
        {
            RunAllWords(fixture, run, result.WordResults, propose, proposeOutput, CancellationToken.None);
            return;
        }

        long budgetMs = fixture.Words.BudgetMs.Value;
        // The task fills its own list, so a task abandoned on timeout cannot mutate the reported result.
        var wordResults = new List<WordResult>();
        using var cancellation = new CancellationTokenSource();
        Task task = Task.Run(() => RunAllWords(fixture, run, wordResults, propose, proposeOutput, cancellation.Token));
        long marginMs = Math.Max(budgetMs / 5, 1000);
        bool completed;
        try
        {
            completed = task.Wait((int)(budgetMs + marginMs));
        }
        catch (AggregateException ex) when (ex.InnerException != null)
        {
            throw ex.InnerException;
        }
        if (!completed)
        {
            cancellation.Cancel();
            throw new TimeoutException("watchdog timed out waiting for self-check engine");
        }
        result.WordResults.AddRange(wordResults);
    }

    private static void RunAllWords(
        Fixture fixture,
        WordRun run,
        List<WordResult> wordResults,
        bool propose,
        TextWriter proposeOutput,
        CancellationToken cancellationToken
    )
    {
        // Only a failure of the engine itself is an EngineCrashException, so expect_crash cannot excuse a
        // harness failure such as the rule index rejecting a grammar.
        Morpher morpher;
        Language language;
        // Untraced, so MergeEquivalentAnalyses applies as in FieldWorks batch parsing; tracing skips the merge.
        // A second, tracing morpher below only attributes rules.
        try
        {
            language = XmlLanguageLoader.Load(fixture.GrammarPath, out _);
            morpher = ConformanceMorpherFactory.Create(language, run.Morpher);
        }
        catch (Exception ex)
        {
            throw new EngineCrashException($"engine failed to load '{fixture.GrammarPath}': {ex.Message}", ex);
        }
        GrammarRuleIndex ruleIndex = GrammarRuleIndex.Load(fixture.GrammarPath);
        Morpher tracingMorpher = null;

        foreach (WordEntry word in run.Words)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool guessRoot = run.Morpher.GuessRootsFor(word);
            List<Word> results;
            bool wasSkipped = false;
            try
            {
                results = ParseVerdict(morpher, word.Word, guessRoot);
            }
            catch (InvalidShapeException)
            {
                wasSkipped = true;
                results = new List<Word>();
            }
            catch (Exception ex)
            {
                throw new EngineCrashException($"engine failed to parse '{word.Word}': {ex.Message}", ex);
            }

            string actualSignature = SignatureFormat.BuildSignature(results);
            string expectedSignature = FixtureMaterializer.BuildExpectedSignature(word);
            List<string> actualEntries = SignatureTsv.SplitSignature(actualSignature);
            List<string> expectedEntries = SignatureTsv.SplitSignature(expectedSignature);
            List<string> actualComparable = SignatureTsv.SplitComparableSignature(actualSignature);

            bool signatureMatches = actualComparable.SequenceEqual(
                SignatureTsv.SplitComparableSignature(expectedSignature),
                StringComparer.Ordinal
            );

            StatusException deviation = fixture.Words.Exceptions.FirstOrDefault(e =>
                e.Kind == StatusException.EngineDeviation
                && e.Engine == "hermitcrab"
                && e.Word == word.Word
                && ((e.Variant == "" && run.Name == "default") || e.Variant == run.Name)
            );
            if (deviation != null)
            {
                if (signatureMatches)
                {
                    wordResults.Add(
                        new WordResult
                        {
                            Word = word.Word,
                            Passed = false,
                            Detail = "XPASS: HermitCrab now matches words.yaml contract",
                        }
                    );
                    continue;
                }

                List<string> expectedDeviation =
                    deviation.Actual == "no parse"
                        ? new List<string>()
                        : deviation
                            .Actual.Split("; ", StringSplitOptions.None)
                            .Select(SignatureTsv.CanonicalizeBracketClasses)
                            .OrderBy(s => s, StringComparer.Ordinal)
                            .ToList();
                bool matchesDeviation = actualComparable.SequenceEqual(expectedDeviation, StringComparer.Ordinal);
                wordResults.Add(
                    new WordResult
                    {
                        Word = word.Word,
                        Passed = matchesDeviation,
                        Detail = matchesDeviation
                            ? "ok (tracked hermitcrab deviation)"
                            : $"expected hermitcrab deviation [{deviation.Actual}] got [{string.Join(" | ", actualEntries)}]",
                    }
                );
                continue;
            }

            if (!signatureMatches)
            {
                wordResults.Add(
                    new WordResult
                    {
                        Word = word.Word,
                        Passed = false,
                        Detail =
                            $"expected [{string.Join(" | ", expectedEntries)}] got [{string.Join(" | ", actualEntries)}]",
                    }
                );
                if (propose && run.Name == "default")
                {
                    ProposePatchWriter.WriteSignatureProposal(proposeOutput, fixture, word, actualEntries, wasSkipped);
                }
                else if (propose)
                {
                    proposeOutput.WriteLine(
                        $"# --propose cannot safely patch variant '{run.Name}' in {fixture.Id}; edit that variant's complete words list by hand."
                    );
                }
                continue;
            }

            if (word.ExpectSkip)
            {
                wordResults.Add(
                    new WordResult
                    {
                        Word = word.Word,
                        Passed = wasSkipped,
                        Detail = wasSkipped
                            ? "ok (skipped: InvalidShapeException)"
                            : "declared expect_skip but engine produced a zero-parse 'ok' without skipping",
                    }
                );
                continue;
            }

            if (word.ExpectFail)
            {
                wordResults.Add(
                    new WordResult
                    {
                        Word = word.Word,
                        Passed = !wasSkipped,
                        Detail = !wasSkipped
                            ? "ok (0 parses)"
                            : "declared expect_fail (status ok) but engine SKIPPED it (InvalidShapeException) -- use expect_skip",
                    }
                );
                continue;
            }

            // Word-level rule ids need the trace, so re-parse with tracing now that the verdict is fixed, unless
            // the grammar has no rule kind the trace supplies. Signatures still come from the untraced results.
            HashSet<string> wordLevelRuleIds = new(StringComparer.Ordinal);
            if (results.Count > 0 && ruleIndex.HasTraceAttributedRules)
            {
                tracingMorpher ??= ConformanceMorpherFactory.CreateTracing(language, run.Morpher);
                List<Word> tracedResults;
                object trace;
                try
                {
                    tracedResults = tracingMorpher.ParseWord(word.Word, out trace, guessRoot).ToList();
                }
                catch (Exception ex)
                {
                    throw new EngineCrashException(
                        $"engine failed to parse '{word.Word}' while tracing: {ex.Message}",
                        ex
                    );
                }
                string difference = DistinctSignatureDifference(results, tracedResults);
                if (difference.Length > 0)
                {
                    wordResults.Add(
                        new WordResult
                        {
                            Word = word.Word,
                            Passed = false,
                            Detail =
                                "the traced re-parse used for rule attribution returned different distinct "
                                + $"signatures from the untraced verdict ({difference}), so its rules do not "
                                + "describe the verdict's parses",
                        }
                    );
                    continue;
                }
                wordLevelRuleIds = TraceRuleAttributor.WordLevelRuleIds(trace, ruleIndex);
            }

            List<string> ruleDetails = CompareRuleTraceMultisets(
                word.Parses.Select(parse => (parse.Signature, (IEnumerable<string>)parse.Rules)),
                results.Select(match =>
                {
                    string signature = SignatureFormat.BuildSignature(new[] { match });
                    HashSet<string> actualRuleIds = TraceRuleAttributor.MorphologicalRuleIds(match, ruleIndex);
                    actualRuleIds.UnionWith(wordLevelRuleIds);
                    return (signature, (IEnumerable<string>)actualRuleIds);
                })
            );
            bool wordRulesOk = ruleDetails.Count == 0;
            wordResults.Add(
                new WordResult
                {
                    Word = word.Word,
                    Passed = wordRulesOk,
                    Detail = wordRulesOk ? "ok" : string.Join("; ", ruleDetails),
                }
            );
        }
    }

    /// <summary>Parses one word with the verdict morpher, which must not trace.</summary>
    /// <exception cref="InvalidShapeException">The word cannot be segmented.</exception>
    internal static List<Word> ParseVerdict(Morpher untraced, string word, bool guessRoot)
    {
        if (untraced.TraceManager.IsTracing)
            throw new InvalidOperationException("The verdict parse must run untraced so equivalent analyses merge.");
        return untraced.ParseWord(word, out _, guessRoot).ToList();
    }

    /// <summary>Names the distinct signatures found in only one of the two result lists, or an empty string when
    /// their distinct sets agree. Multiplicity is not compared: merging equivalent analyses changes it.</summary>
    private static string DistinctSignatureDifference(IReadOnlyList<Word> verdict, IReadOnlyList<Word> traced)
    {
        static HashSet<string> Distinct(IEnumerable<Word> words) =>
            SignatureTsv
                .SplitComparableSignature(SignatureFormat.BuildSignature(words))
                .ToHashSet(StringComparer.Ordinal);

        HashSet<string> verdictSet = Distinct(verdict);
        HashSet<string> tracedSet = Distinct(traced);
        IEnumerable<string> verdictOnly = verdictSet
            .Except(tracedSet)
            .OrderBy(s => s, StringComparer.Ordinal)
            .Select(s => $"untraced only {s}");
        IEnumerable<string> tracedOnly = tracedSet
            .Except(verdictSet)
            .OrderBy(s => s, StringComparer.Ordinal)
            .Select(s => $"traced only {s}");
        return string.Join("; ", verdictOnly.Concat(tracedOnly));
    }

    internal static List<string> CompareRuleTraceMultisets(
        IEnumerable<(string Signature, IEnumerable<string> RuleIds)> expected,
        IEnumerable<(string Signature, IEnumerable<string> RuleIds)> actual
    )
    {
        static string CanonicalRuleIds(IEnumerable<string> ruleIds) =>
            string.Join(
                '\u001f',
                ruleIds.Distinct(StringComparer.Ordinal).OrderBy(ruleId => ruleId, StringComparer.Ordinal)
            );

        static Dictionary<(string Signature, string RuleIds), int> CountTraces(
            IEnumerable<(string Signature, IEnumerable<string> RuleIds)> traces
        )
        {
            var counts = new Dictionary<(string Signature, string RuleIds), int>();
            foreach ((string signature, IEnumerable<string> ruleIds) in traces)
            {
                var key = (SignatureTsv.CanonicalizeBracketClasses(signature), CanonicalRuleIds(ruleIds));
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
            return counts;
        }

        Dictionary<(string Signature, string RuleIds), int> expectedCounts = CountTraces(expected);
        Dictionary<(string Signature, string RuleIds), int> actualCounts = CountTraces(actual);
        var details = new List<string>();
        foreach (
            (string Signature, string RuleIds) key in expectedCounts
                .Keys.Union(actualCounts.Keys)
                .OrderBy(key => key.Signature, StringComparer.Ordinal)
                .ThenBy(key => key.RuleIds, StringComparer.Ordinal)
        )
        {
            int declaredCount = expectedCounts.GetValueOrDefault(key);
            int tracedCount = actualCounts.GetValueOrDefault(key);
            if (declaredCount == tracedCount)
                continue;

            string declaredRuleIds = string.Join(
                ',',
                key.RuleIds.Length == 0 ? Array.Empty<string>() : key.RuleIds.Split('\u001f')
            );
            details.Add(
                $"parse '{key.Signature}': rules [{declaredRuleIds}]: declared {declaredCount}, "
                    + $"traced {tracedCount}"
            );
        }

        return details;
    }

    // ---- Adapter mode: materialize onto disk + reuse MaterializedRunner/AdapterEngine, unmodified. ----

    public static RunReport RunAdapter(
        List<Fixture> fixtures,
        IEngine engine,
        bool includePathological,
        UpstreamResolver upstream = null
    )
    {
        upstream ??= UpstreamResolver.CreateDefault();
        var report = new RunReport();
        report.FixtureCount = fixtures.Count;
        // One call over every run of every fixture, so an expect_crash fixture has an ordinary fixture to use
        // as its control.
        var materialized = new List<MaterializedFixture>();
        try
        {
            foreach (Fixture fixture in fixtures)
            {
                foreach (WordRun run in fixture.Words.Runs)
                {
                    FixtureResult upstreamSkip = UpstreamSkip(
                        fixture,
                        run.Name == "default" ? fixture.Id : $"{fixture.Id} [variant {run.Name}]",
                        upstream
                    );
                    if (upstreamSkip != null)
                    {
                        report.Results.Add(upstreamSkip);
                        continue;
                    }
                    try
                    {
                        materialized.Add(FixtureMaterializer.Materialize(fixture, run));
                    }
                    catch (RunHasNoAdapterVisibleWordsException ex)
                    {
                        report.Results.Add(
                            new FixtureResult
                            {
                                FixtureId = run.Name == "default" ? fixture.Id : $"{fixture.Id} [variant {run.Name}]",
                                Outcome = FixtureOutcome.Failed,
                                Reason = ex.Message,
                            }
                        );
                    }
                }
            }

            MaterializedRunReport runReport = MaterializedRunner.Run(materialized, engine, includePathological);
            report.ExcludedPathologicalCount = runReport.ExcludedPathologicalCount;
            report.Results.AddRange(runReport.Results);
        }
        finally
        {
            foreach (MaterializedFixture fixture in materialized)
                FixtureMaterializer.Cleanup(fixture);
        }
        return report;
    }

    /// <summary>Shortens a per-word detail so a fixture reason stays readable in a log.</summary>
    /// <param name="detail">The word detail, which may carry every expected and actual parse.</param>
    private static string Truncate(string detail)
    {
        const int Limit = 160;
        if (string.IsNullOrEmpty(detail) || detail.Length <= Limit)
        {
            return detail;
        }

        return detail[..Limit] + "...";
    }
}
