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

    [Test]
    public void Parse_Bmn_GivesAllThreeRootsAndEachGeneratesBack()
    {
        Morpher morpher = LoadMorpher(out _);
        Word[] words = morpher.ParseWord("bmn").ToArray();
        string[] roots = words.Select(w => w.RootAllomorph.Morpheme.Id).OrderBy(s => s).ToArray();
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

    // The target [p][+][p] mixes segments and a boundary, so pairing the raw range (p, deleted x, +, p) with the
    // target would compare the deleted x's type with the boundary and reject the match: CheckTarget must skip it.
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
}
