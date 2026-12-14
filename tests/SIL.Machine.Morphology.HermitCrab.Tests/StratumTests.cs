using NUnit.Framework;
using SIL.Machine.FeatureModel;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;

namespace SIL.Machine.Morphology.HermitCrab;

public class StratumTests : HermitCrabTestBase
{
    private (LexEntry, AffixProcessRule, AffixTemplate) AddItems(Stratum stratum)
    {
        var entry = new LexEntry
        {
            Id = "moved",
            SyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        var rule = new AffixProcessRule { Name = "moved_rule", Gloss = "MV" };
        var template = new AffixTemplate { Name = "moved_template" };
        stratum.Entries.Add(entry);
        stratum.MorphologicalRules.Add(rule);
        stratum.AffixTemplates.Add(template);
        return (entry, rule, template);
    }

    [Test]
    public void MoveBetweenStrata_AddToNewThenRemoveFromOld_KeepsNewStratum()
    {
        var (entry, rule, template) = AddItems(Morphophonemic);
        Assert.That(entry.Stratum, Is.SameAs(Morphophonemic));

        // the order HCLoader.MoveMatchingItems uses: add to the target, then remove from the source
        Allophonic.Entries.Add(entry);
        Morphophonemic.Entries.Remove(entry);
        Allophonic.MorphologicalRules.Add(rule);
        Morphophonemic.MorphologicalRules.Remove(rule);
        Allophonic.AffixTemplates.Add(template);
        Morphophonemic.AffixTemplates.Remove(template);

        Assert.That(entry.Stratum, Is.SameAs(Allophonic));
        Assert.That(rule.Stratum, Is.SameAs(Allophonic));
        Assert.That(template.Stratum, Is.SameAs(Allophonic));
    }

    [Test]
    public void Remove_FromOwningStratum_ClearsStratum()
    {
        var (entry, rule, template) = AddItems(Morphophonemic);

        Morphophonemic.Entries.Remove(entry);
        Morphophonemic.MorphologicalRules.Remove(rule);
        Morphophonemic.AffixTemplates.Remove(template);

        Assert.That(entry.Stratum, Is.Null);
        Assert.That(rule.Stratum, Is.Null);
        Assert.That(template.Stratum, Is.Null);
    }
}
