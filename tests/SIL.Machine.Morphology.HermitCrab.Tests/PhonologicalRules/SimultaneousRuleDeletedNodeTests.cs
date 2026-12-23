using NUnit.Framework;
using SIL.Machine.FeatureModel;

namespace SIL.Machine.Morphology.HermitCrab.PhonologicalRules;

// A simultaneous feature rule over three p's must pair its RHS with the three visible p's even when an earlier
// deletion rule left a deleted node inside the matched range. PanGloss#1245.
public class SimultaneousRuleDeletedNodeTests
{
    private static Morpher LoadMorpher(out Language language, string fixture = "DeletedNodeInRange.xml")
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestData", "SimultaneousRule", fixture);
        language = XmlLanguageLoader.Load(path);
        return new Morpher(new TraceManager(), language);
    }

    [TestCase("Rplain")]
    [TestCase("Rdel")]
    [TestCase("Rdel2")]
    public void Generate_DeletedNodeInsideRange_DoesNotShiftRhs(string morphemeId)
    {
        Morpher morpher = LoadMorpher(out Language language);
        LexEntry entry = language.Strata.SelectMany(s => s.Entries).Single(e => e.Id == morphemeId);
        Assert.That(
            morpher.GenerateWords(entry, Array.Empty<Morpheme>(), new FeatureStruct()),
            Is.EquivalentTo(new[] { "bmn" })
        );
    }

    [TestCase("Rplain")]
    [TestCase("Rdel")]
    [TestCase("Rdel2")]
    public void Generate_DeletedNodeInsideRangeOfIterativeRule_DoesNotShiftRhs(string morphemeId)
    {
        LoadMorpher(out Language language);
        RewriteRule rule = language
            .Strata.SelectMany(s => s.PhonologicalRules)
            .OfType<RewriteRule>()
            .Single(r => r.Name == "feat3");
        rule.ApplicationMode = RewriteApplicationMode.Iterative;
        var morpher = new Morpher(new TraceManager(), language);
        LexEntry entry = language.Strata.SelectMany(s => s.Entries).Single(e => e.Id == morphemeId);
        Assert.That(
            morpher.GenerateWords(entry, Array.Empty<Morpheme>(), new FeatureStruct()),
            Is.EquivalentTo(new[] { "bmn" })
        );
    }

    [Test]
    public void Parse_Bmn_GivesAllThreeRootsAndEachGeneratesBack()
    {
        Morpher morpher = LoadMorpher(out _);
        Word[] words = morpher.ParseWord("bmn").ToArray();
        string[] roots = words
            .Select(w => w.RootAllomorph.Morpheme.Id)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
        Assert.That(roots, Is.EqualTo(new[] { "Rdel", "Rdel2", "Rplain" }));
        foreach (Word word in words)
        {
            var root = (LexEntry)word.RootAllomorph.Morpheme;
            Assert.That(
                morpher.GenerateWords(root, Array.Empty<Morpheme>(), new FeatureStruct()),
                Is.EquivalentTo(new[] { "bmn" }),
                root.Id
            );
        }
    }

    // Target [p][+][p] mixes types, so CheckTarget must skip the deleted x or it compares x with the boundary.
    [TestCase("Bplain")]
    [TestCase("Bdel")]
    public void Generate_DeletedNodeInsideMixedTypeTarget_RuleStillApplies(string morphemeId)
    {
        Morpher morpher = LoadMorpher(out Language language, "DeletedNodeBoundaryTarget.xml");
        LexEntry entry = language.Strata.SelectMany(s => s.Entries).Single(e => e.Id == morphemeId);
        Assert.That(
            morpher.GenerateWords(entry, Array.Empty<Morpheme>(), new FeatureStruct()),
            Is.EquivalentTo(new[] { "bb" })
        );
    }

    // Matches pp(p) and p(pp) overlap: the first deletes both nodes, the second must still pair [+voice] with its
    // first p and [+nasal] with its second, so ppp gives m, not b.
    [Test]
    public void Generate_OverlappingMatchDeletesSharedNode_RhsKeepsCollectedPairing()
    {
        Morpher morpher = LoadMorpher(out Language language, "OverlappingDeletionMatch.xml");
        LexEntry entry = language.Strata.SelectMany(s => s.Entries).Single(e => e.Id == "Rplain");
        Assert.That(
            morpher.GenerateWords(entry, Array.Empty<Morpheme>(), new FeatureStruct()),
            Is.EquivalentTo(new[] { "m" })
        );
    }
}
