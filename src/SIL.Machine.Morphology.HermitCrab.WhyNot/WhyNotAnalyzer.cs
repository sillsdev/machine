using System;
using System.Collections.Generic;
using System.Linq;
using SIL.Machine.FeatureModel;

namespace SIL.Machine.Morphology.HermitCrab.WhyNot;

public enum WhyNotOutcome
{
    Accepted,
    Rejected,
    Unknown,
}

public record ExpectedMorph(string MorphemeId, int? AllomorphIndex, string AllomorphId = null);

public record Failure(
    string Kind,
    string Plain,
    int? Position,
    string HcReason,
    string Provenance,
    IReadOnlyList<MorphRef> Morphs,
    MorphRef EnvironmentAllomorph,
    StemName StemName,
    IReadOnlyList<FeatureMismatch> Features
);

/// <summary>
/// <paramref name="Partial"/> is true when analysis pruned the word before it was complete. <paramref name="Morphs"/>
/// then lists only the morphs the failed rule involves, not a whole derivation.
/// </summary>
public record DerivationResult(IReadOnlyList<MorphRef> Morphs, Failure Failure, int Rank, bool Partial = false);

public record WhyNotResult(
    string Word,
    IReadOnlyList<ExpectedMorph> Expect,
    WhyNotOutcome Outcome,
    IReadOnlyList<MorphRef> Analysis,
    IReadOnlyList<DerivationResult> Results,
    string StopReason
);

/// <summary>
/// Runs a normal parse with a capturing trace manager, then reports the first validity failure of each derivation
/// whose morphs are exactly the expected ones. HermitCrab short-circuits validity, so only one failing check per
/// derivation is visible. Failures raised before a word is fully synthesized (rule gates) are not attributed, except
/// the co-occurrence prohibitions that analysis checks on a partial word (see <see cref="PartialRejection"/>).
/// </summary>
public static class WhyNotAnalyzer
{
    public static WhyNotResult Analyze(Language language, string word, IReadOnlyList<ExpectedMorph> expected) =>
        new WhyNotSession(language).Analyze(word, expected);

    internal static WhyNotResult Analyze(
        Morpher morpher,
        CapturingTraceManager trace,
        string word,
        IReadOnlyList<ExpectedMorph> expected
    )
    {
        List<Word> accepted = morpher.ParseWord(word).ToList();

        foreach (Word w in accepted)
        {
            IReadOnlyList<MorphRef> morphs = CapturingTraceManager.MorphsOf(w);
            if (Matches(morphs, expected))
            {
                return new WhyNotResult(
                    word,
                    expected,
                    WhyNotOutcome.Accepted,
                    morphs,
                    Array.Empty<DerivationResult>(),
                    null
                );
            }
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var results = new List<DerivationResult>();
        foreach (FailedEvent failed in trace.Failures)
        {
            DerivationResult result = IsPartial(failed) ? PartialRejection(failed, expected) : null;
            if (result == null && !IsPartial(failed) && !IsHalfBuilt(failed) && Matches(failed.Morphs, expected))
            {
                Failure failure = Classify(failed);
                result = new DerivationResult(failed.Morphs, failure, Rank(failed));
            }
            if (result == null)
                continue;
            string key = string.Join("|", result.Morphs) + "#" + result.Failure.HcReason + "#" + result.Failure.Plain;
            if (seen.Add(key))
                results.Add(result);
        }

        if (results.Count == 0)
        {
            return new WhyNotResult(
                word,
                expected,
                WhyNotOutcome.Unknown,
                null,
                results,
                "no_derivation_reached_validation"
            );
        }

        results = results
            .OrderByDescending(r => r.Rank)
            .ThenBy(r => string.Join(",", r.Morphs.Select(m => m.MorphemeId)), StringComparer.Ordinal)
            .ToList();
        return new WhyNotResult(word, expected, WhyNotOutcome.Rejected, null, results, null);
    }

    private static bool IsPartial(FailedEvent failed) => failed.Word.IsTerminatedEarly;

    /// <summary>
    /// Analysis prunes a word that holds only some of the morphs, and the one that triggers the prune may not be in it
    /// yet, so the event cannot be matched against the expected morphs by comparing lists. It does not need to be:
    /// analysis prunes only an Exclude rule with Anywhere adjacency, which fails once the key and every other morph
    /// of the rule are in the word. Adding morphs cannot undo that, so it holds for every completion. The expected
    /// analysis is rejected if it contains the key and all the others; otherwise the event says nothing about it.
    /// </summary>
    private static DerivationResult PartialRejection(FailedEvent failed, IReadOnlyList<ExpectedMorph> expected)
    {
        (ConstraintType type, MorphCoOccurrenceAdjacency adjacency, List<MorphRef> involved, bool exact) = Involved(
            failed
        );
        if (type != ConstraintType.Exclude || adjacency != MorphCoOccurrenceAdjacency.Anywhere)
            return null;

        var unused = expected.ToList();
        int? position = null;
        foreach (MorphRef morph in involved)
        {
            // An allomorph-level rule names allomorphs; a morpheme-level rule holds for all of a morpheme's.
            bool Fits(ExpectedMorph e) =>
                string.Equals(e.MorphemeId, morph.MorphemeId, StringComparison.Ordinal)
                && (!exact || e.AllomorphIndex == null || e.AllomorphIndex == morph.AllomorphIndex);
            ExpectedMorph match =
                unused.FirstOrDefault(e => Fits(e) && e.AllomorphIndex != null) ?? unused.FirstOrDefault(Fits);
            if (match == null)
                return null;
            // As in HermitCrab, the key's own morph can also be one of the others, when a rule names its own key.
            if (position != null)
                unused.Remove(match);
            // the expected morphs are in morph order, like Word.AllomorphsInMorphOrder
            position ??= expected.ToList().IndexOf(match);
        }

        MorphRef culprit = involved[0];
        string verb = string.Join(" and ", involved.Skip(1).Select(Label));
        string plain =
            $"{Label(culprit)} excludes {verb} ({adjacency}) in this word. Analysis stopped early, so the morphs listed are "
            + "only those the rule involves.";
        string reason = failed.Reason.ToString();
        var failure = new Failure(
            "adhoc_prohibition",
            plain,
            position,
            reason,
            "hc_reported",
            involved,
            null,
            null,
            Array.Empty<FeatureMismatch>()
        );
        return new DerivationResult(involved, failure, 5, true);
    }

    private static (ConstraintType, MorphCoOccurrenceAdjacency, List<MorphRef>, bool) Involved(FailedEvent failed)
    {
        var morphs = new List<MorphRef> { RefOf(failed.Allomorph) };
        switch (failed.FailureObject)
        {
            case AllomorphCoOccurrenceRule rule:
                morphs.AddRange(rule.Others.Select(RefOf));
                return (rule.Type, rule.Adjacency, morphs, true);
            case MorphemeCoOccurrenceRule rule:
                morphs.AddRange(rule.Others.Select(o => new MorphRef(MorphemeIds.Of(o), -1, o.Gloss)));
                return (rule.Type, rule.Adjacency, morphs, false);
            default:
                throw new InvalidOperationException("Unexpected co-occurrence failure object.");
        }
    }

    public static bool Matches(IReadOnlyList<MorphRef> morphs, IReadOnlyList<ExpectedMorph> expected)
    {
        if (morphs.Count != expected.Count)
            return false;
        for (int i = 0; i < morphs.Count; i++)
        {
            if (!string.Equals(morphs[i].MorphemeId, expected[i].MorphemeId, StringComparison.Ordinal))
                return false;
            if (expected[i].AllomorphIndex is int index && index != morphs[i].AllomorphIndex)
                return false;
        }
        return true;
    }

    // Lookup or PartialParse failures on a word missing a planned application belong to a longer derivation.
    // Head and non-head roots share Word.RootMorphID.
    private static bool IsHalfBuilt(FailedEvent failed)
    {
        if (failed.Reason != FailureReason.PartialParse && failed.Reason != FailureReason.LexicalLookupFeatures)
            return false;
        Word word = failed.Word;
        Dictionary<Morpheme, int> applied = word
            .Morphs.Select(
                (m, i) =>
                {
                    var application = (string)m.FeatureStruct.GetValue(HCFeatureSystem.MorphID);
                    return (
                        Allomorph: (string)m.FeatureStruct.GetValue(HCFeatureSystem.Allomorph),
                        Application: application == Word.RootMorphID ? application + "#" + i : application,
                        Morpheme: word.GetAllomorph(m).Morpheme
                    );
                }
            )
            .GroupBy(m => (m.Allomorph, m.Application))
            .GroupBy(g => g.First().Morpheme)
            .ToDictionary(g => g.Key, g => g.Count());
        return word
            .MorphemesInApplicationOrder.GroupBy(m => m)
            .Any(g => !applied.TryGetValue(g.Key, out int count) || count < g.Count());
    }

    // Higher means more checks survived. Morpher.IsWordValid runs the word checks, then every check of one
    // allomorph before the next, in Word.Allomorphs order; the surface match comes last.
    private static int Rank(FailedEvent failed)
    {
        int stage = failed.Reason switch
        {
            FailureReason.PartialParse => 1,
            FailureReason.ObligatorySyntacticFeatures => 2,
            FailureReason.SurfaceFormMismatch => int.MaxValue,
            FailureReason.BoundRoot
            or FailureReason.RequiredStemName
            or FailureReason.ExcludedStemName
            or FailureReason.RequiredSyntacticFeatureStruct => 3,
            FailureReason.AllomorphCoOccurrenceRules => 4,
            FailureReason.MorphemeCoOccurrenceRules => 5,
            FailureReason.Environments => 6,
            FailureReason.DisjunctiveAllomorph => 7,
            _ => 0,
        };
        if (stage < 3 || stage == int.MaxValue)
            return stage;
        int allomorph = failed.Allomorph == null ? -1 : failed.Word.Allomorphs.ToList().IndexOf(failed.Allomorph);
        return 10 * (allomorph + 2) + stage;
    }

    private static int? PositionOf(FailedEvent failed)
    {
        if (failed.Allomorph == null)
            return null;
        int index = failed.Word.AllomorphsInMorphOrder.ToList().IndexOf(failed.Allomorph);
        return index < 0 ? (int?)null : index;
    }

    private static MorphRef RefOf(Allomorph allomorph) =>
        new MorphRef(MorphemeIds.Of(allomorph.Morpheme), allomorph.Index, allomorph.Morpheme.Gloss);

    private static string Label(MorphRef morph) =>
        morph.AllomorphIndex < 0
            ? $"{morph.Gloss ?? morph.MorphemeId} ({morph.MorphemeId})"
            : $"{morph.Gloss ?? morph.MorphemeId} ({morph.MorphemeId}/{morph.AllomorphIndex})";

    private static Failure Classify(FailedEvent failed)
    {
        Allomorph allomorph = failed.Allomorph;
        int? position = PositionOf(failed);
        MorphRef culprit = allomorph == null ? null : RefOf(allomorph);
        IReadOnlyList<MorphRef> culpritList = culprit == null ? Array.Empty<MorphRef>() : new[] { culprit };
        string reason = failed.Reason.ToString();
        IReadOnlyList<FeatureMismatch> none = Array.Empty<FeatureMismatch>();

        switch (failed.Reason)
        {
            case FailureReason.AllomorphCoOccurrenceRules:
            case FailureReason.MorphemeCoOccurrenceRules:
            {
                (ConstraintType type, MorphCoOccurrenceAdjacency adjacency, List<MorphRef> others, List<bool> present) =
                    CoOccurrence(failed);
                // Prefer the partner that makes the rule fail (present for Exclude, absent for Require). A non-Anywhere
                // adjacency can fail with the opposite partner state, so fall back to any partner of the rule.
                List<MorphRef> partners = others
                    .Where((o, i) => present[i] == (type == ConstraintType.Exclude))
                    .ToList();
                if (partners.Count == 0)
                    partners = others;
                string verb = type == ConstraintType.Exclude ? "excludes" : "requires";
                string plain =
                    $"{Label(culprit)} {verb} {string.Join(" and ", others.Select(Label))} ({adjacency}) in this word.";
                return new Failure(
                    "adhoc_prohibition",
                    plain,
                    position,
                    reason,
                    "hc_reported",
                    new[] { culprit, partners[0] },
                    null,
                    null,
                    none
                );
            }
            case FailureReason.BoundRoot:
                return new Failure(
                    "stem_name",
                    $"{Label(culprit)} is a bound root and cannot stand alone.",
                    position,
                    reason,
                    "hc_reported",
                    culpritList,
                    null,
                    null,
                    none
                );
            case FailureReason.RequiredStemName:
            {
                var stemName = (StemName)failed.FailureObject;
                IReadOnlyList<FeatureMismatch> diff = stemName
                    .Regions.Select(r => FeatureStructDiff.Diff(r, failed.Word.SyntacticFeatureStruct))
                    .OrderBy(d => d.Count)
                    .First();
                return new Failure(
                    "stem_name",
                    $"{Label(culprit)} requires stem name {stemName}, but the word's features match none of its regions.",
                    position,
                    reason,
                    "hc_reported",
                    culpritList,
                    null,
                    stemName,
                    diff
                );
            }
            case FailureReason.ExcludedStemName:
            {
                var stemName = (StemName)failed.FailureObject;
                return new Failure(
                    "stem_name",
                    $"Another allomorph of the same entry has stem name {stemName}, which fits the word and excludes {Label(culprit)}.",
                    position,
                    reason,
                    "hc_reported",
                    culpritList,
                    null,
                    stemName,
                    none
                );
            }
            case FailureReason.RequiredSyntacticFeatureStruct:
            {
                var required = (FeatureStruct)failed.FailureObject;
                return new Failure(
                    "feature_clash",
                    $"{Label(culprit)} requires syntactic features that the word does not have.",
                    position,
                    reason,
                    "hc_reported",
                    culpritList,
                    null,
                    null,
                    FeatureStructDiff.Diff(required, failed.Word.SyntacticFeatureStruct)
                );
            }
            case FailureReason.ObligatorySyntacticFeatures:
            {
                var feature = (Feature)failed.FailureObject;
                failed.Word.SyntacticFeatureStruct.TryGetValue(feature, out FeatureValue actual);
                return new Failure(
                    "feature_clash",
                    $"The word must specify obligatory feature {feature.ID}.",
                    null,
                    reason,
                    "hc_reported",
                    Array.Empty<MorphRef>(),
                    null,
                    null,
                    new[] { new FeatureMismatch(feature.ID, "specified", actual?.ToString()) }
                );
            }
            case FailureReason.Environments:
                return new Failure(
                    "environment_unmet",
                    $"{Label(culprit)} occurs in none of its {((ICollection<AllomorphEnvironment>)failed.FailureObject).Count} allowed environment(s).",
                    position,
                    reason,
                    "hc_reported",
                    culpritList,
                    culprit,
                    null,
                    none
                );
            case FailureReason.SurfaceFormMismatch:
                return Other(
                    "surface_mismatch",
                    "The synthesized surface form differs from the word.",
                    failed,
                    position
                );
            // RequiredMprFeatures and ExcludedMprFeatures never arrive as Failed events: HermitCrab reports them
            // through MorphologicalRuleNotApplied, which carries no completed derivation, so they stay other_gate.
            default:
                return Other("other_gate", $"The word failed the {failed.Reason} check.", failed, position);
        }
    }

    private static Failure Other(string kind, string plain, FailedEvent failed, int? position)
    {
        MorphRef culprit = failed.Allomorph == null ? null : RefOf(failed.Allomorph);
        return new Failure(
            kind,
            plain,
            position,
            failed.Reason.ToString(),
            "hc_reported",
            culprit == null ? Array.Empty<MorphRef>() : new[] { culprit },
            null,
            null,
            Array.Empty<FeatureMismatch>()
        );
    }

    // The rule's type and adjacency, and per named partner every allomorph of the failed word that fills it
    // (empty when none does).
    internal static (
        ConstraintType Type,
        MorphCoOccurrenceAdjacency Adjacency,
        List<(Allomorph Named, Morpheme NamedMorpheme, IReadOnlyList<Allomorph> InWord)> Partners
    ) CoOccurrencePartners(FailedEvent failed)
    {
        IReadOnlyList<Allomorph> inWord = failed.Word.AllomorphsInMorphOrder.ToList();
        var partners = new List<(Allomorph, Morpheme, IReadOnlyList<Allomorph>)>();
        switch (failed.FailureObject)
        {
            case AllomorphCoOccurrenceRule rule:
                foreach (Allomorph other in rule.Others)
                    partners.Add((other, null, inWord.Where(a => a == other).ToList()));
                return (rule.Type, rule.Adjacency, partners);
            case MorphemeCoOccurrenceRule rule:
                foreach (Morpheme other in rule.Others)
                    partners.Add((null, other, inWord.Where(a => a.Morpheme == other).ToList()));
                return (rule.Type, rule.Adjacency, partners);
            default:
                throw new InvalidOperationException("Unexpected co-occurrence failure object.");
        }
    }

    private static (ConstraintType, MorphCoOccurrenceAdjacency, List<MorphRef>, List<bool>) CoOccurrence(
        FailedEvent failed
    )
    {
        (ConstraintType type, MorphCoOccurrenceAdjacency adjacency, var partners) = CoOccurrencePartners(failed);
        var others = new List<MorphRef>();
        var present = new List<bool>();
        foreach ((Allomorph named, Morpheme namedMorpheme, IReadOnlyList<Allomorph> all) in partners)
        {
            Allomorph inWord = all.FirstOrDefault();
            if (named != null)
            {
                others.Add(RefOf(named));
            }
            else
            {
                others.Add(
                    inWord != null
                        ? RefOf(inWord)
                        : new MorphRef(MorphemeIds.Of(namedMorpheme), -1, namedMorpheme.Gloss)
                );
            }
            present.Add(inWord != null);
        }
        return (type, adjacency, others, present);
    }
}
