using NUnit.Framework;

namespace SIL.Machine.Morphology.HermitCrab;

public class MprFeatureSetTests
{
    private static MprFeature[] AddGroup(MprFeatureGroupMatchType matchType, params string[] names)
    {
        var group = new MprFeatureGroup { Name = "group", MatchType = matchType };
        var features = new MprFeature[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            features[i] = new MprFeature { Name = names[i] };
            group.MprFeatures.Add(features[i]);
        }
        return features;
    }

    [Test]
    public void IsMatchExcluded_AnyGroupTwoMembers_ExcludesWordWithOne()
    {
        MprFeature[] classes = AddGroup(MprFeatureGroupMatchType.Any, "A", "B", "C");
        var excluded = new MprFeatureSet(new[] { classes[0], classes[1] });

        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(new[] { classes[0] }), out _), Is.False);
        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(new[] { classes[1] }), out _), Is.False);
        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(new[] { classes[0], classes[1] }), out _), Is.False);
        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(new[] { classes[2] }), out _), Is.True);
        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(), out _), Is.True);
    }

    [Test]
    public void IsMatchExcluded_AnyGroupParentExpansion_ExcludesParentAndSubclassStems()
    {
        MprFeature[] classes = AddGroup(MprFeatureGroupMatchType.Any, "P", "P1", "P2", "Other");
        var excludedParent = new MprFeatureSet(new[] { classes[0], classes[1], classes[2] });

        Assert.That(
            excludedParent.IsMatchExcluded(new MprFeatureSet(new[] { classes[0] }), out MprFeatureGroup g),
            Is.False
        );
        Assert.That(g, Is.SameAs(classes[0].Group));
        Assert.That(excludedParent.IsMatchExcluded(new MprFeatureSet(new[] { classes[1] }), out _), Is.False);
        Assert.That(excludedParent.IsMatchExcluded(new MprFeatureSet(new[] { classes[2] }), out _), Is.False);
        Assert.That(excludedParent.IsMatchExcluded(new MprFeatureSet(new[] { classes[3] }), out _), Is.True);
    }

    [Test]
    public void IsMatchExcluded_AllGroupAndUngrouped_ExcludesWordWithAny()
    {
        MprFeature[] grouped = AddGroup(MprFeatureGroupMatchType.All, "X", "Y", "Z");
        var ungrouped = new MprFeature { Name = "U" };
        var excluded = new MprFeatureSet(new[] { grouped[0], grouped[1], ungrouped });

        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(new[] { grouped[0] }), out _), Is.False);
        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(new[] { grouped[1] }), out _), Is.False);
        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(new[] { ungrouped }), out MprFeatureGroup g), Is.False);
        Assert.That(g, Is.Null);
        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(new[] { grouped[2] }), out _), Is.True);
        Assert.That(excluded.IsMatchExcluded(new MprFeatureSet(), out _), Is.True);
    }

    [Test]
    public void IsMatchRequired_AnyAndAllGroups_Unchanged()
    {
        MprFeature[] any = AddGroup(MprFeatureGroupMatchType.Any, "A", "B", "C");
        MprFeature[] all = AddGroup(MprFeatureGroupMatchType.All, "X", "Y", "Z");
        var requiredAny = new MprFeatureSet(new[] { any[0], any[1] });
        var requiredAll = new MprFeatureSet(new[] { all[0], all[1] });

        Assert.That(requiredAny.IsMatchRequired(new MprFeatureSet(new[] { any[1] }), out _), Is.True);
        Assert.That(requiredAny.IsMatchRequired(new MprFeatureSet(new[] { any[2] }), out _), Is.False);
        Assert.That(requiredAny.IsMatchRequired(new MprFeatureSet(), out _), Is.False);
        Assert.That(requiredAll.IsMatchRequired(new MprFeatureSet(new[] { all[0], all[1] }), out _), Is.True);
        Assert.That(requiredAll.IsMatchRequired(new MprFeatureSet(new[] { all[0] }), out _), Is.False);
    }
}
