using System.Reflection;
using NUnit.Framework;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public class FunctionalEqualityComparerTests : HermitCrabTestBase
{
    private static readonly AllomorphFunctionalEqualityComparer AllomorphComparer = new();
    private static readonly AllomorphFunctionalEqualityComparer.MorphemeFunctionalEqualityComparer MorphemeComparer =
        new();

    [Test]
    public void AllomorphComparer_ChangesEqualityAndHashCodeForComparedProperties()
    {
        AssertAllomorphProperties(typeof(RootAllomorph), new[] { "Index" });
        AssertAllomorphProperties(typeof(AffixProcessAllomorph), new[] { "Index" });
    }

    [Test]
    public void MorphemeComparer_ChangesEqualityAndHashCodeForComparedProperties()
    {
        string[] excludedMorphemeProperties =
        {
            "Id",
            "Gloss",
            "Category",
            "MorphemeType",
            "AllomorphCount",
            "Allomorphs",
        };
        AssertMorphemeProperties(
            typeof(LexEntry),
            excludedMorphemeProperties.Concat(new[] { "PrimaryAllomorph" }).ToArray()
        );
        AssertMorphemeProperties(
            typeof(AffixProcessRule),
            excludedMorphemeProperties.Concat(new[] { "Name" }).ToArray()
        );
        AssertMorphemeProperties(
            typeof(RealizationalAffixProcessRule),
            excludedMorphemeProperties.Concat(new[] { "Name" }).ToArray()
        );
    }

    private void AssertAllomorphProperties(Type type, string[] excludedPropertyNames)
    {
        PropertyInfo[] properties = EnumerateProperties(type, excludedPropertyNames);
        foreach (PropertyInfo property in properties)
        {
            (Allomorph left, Allomorph right) = CreateAllomorphPair(type, property.Name);
            Assert.That(
                AllomorphComparer.Equals(left, right),
                Is.False,
                $"Changing {type.Name}.{property.Name} should make allomorphs unequal."
            );
            Assert.That(
                AllomorphComparer.GetHashCode(left),
                Is.Not.EqualTo(AllomorphComparer.GetHashCode(right)),
                $"Changing {type.Name}.{property.Name} should change the hash code."
            );
        }
    }

    private void AssertMorphemeProperties(Type type, string[] excludedPropertyNames)
    {
        PropertyInfo[] properties = EnumerateProperties(type, excludedPropertyNames);
        foreach (PropertyInfo property in properties)
        {
            (Morpheme left, Morpheme right) = CreateMorphemePair(type, property.Name);
            Assert.That(
                MorphemeComparer.Equals(left, right),
                Is.False,
                $"Changing {type.Name}.{property.Name} should make morphemes unequal."
            );
            Assert.That(
                MorphemeComparer.GetHashCode(left),
                Is.Not.EqualTo(MorphemeComparer.GetHashCode(right)),
                $"Changing {type.Name}.{property.Name} should change the hash code."
            );
        }
    }

    private static PropertyInfo[] EnumerateProperties(Type type, string[] excludedPropertyNames)
    {
        PropertyInfo[] allProperties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);
        string[] missingExcludedProperties = excludedPropertyNames
            .Except(allProperties.Select(property => property.Name))
            .ToArray();
        Assert.That(missingExcludedProperties, Is.Empty, $"Every excluded property for {type.Name} must exist.");
        return allProperties.Where(property => !excludedPropertyNames.Contains(property.Name)).ToArray();
    }

    private (Allomorph Left, Allomorph Right) CreateAllomorphPair(Type type, string propertyName)
    {
        if (type == typeof(RootAllomorph))
        {
            var left = NewRootAllomorph();
            RootAllomorph right = NewRootAllomorph();
            switch (propertyName)
            {
                case "Guessed":
                    right.Guessed = true;
                    break;
                case "Morpheme":
                    right.Morpheme = new LexEntry();
                    break;
                case "Environments":
                    right.Environments.Add(new AllomorphEnvironment(ConstraintType.Require, null, null));
                    break;
                case "Properties":
                    right.Properties["property"] = "value";
                    break;
                case "AllomorphCoOccurrenceRules":
                    right.AllomorphCoOccurrenceRules.Add(
                        new AllomorphCoOccurrenceRule(
                            ConstraintType.Require,
                            Array.Empty<Allomorph>(),
                            MorphCoOccurrenceAdjacency.Anywhere
                        )
                    );
                    break;
                case "Segments":
                    right = NewRootAllomorph("b");
                    break;
                case "StemName":
                    right.StemName = NewStemName();
                    break;
                case "IsBound":
                    right.IsBound = true;
                    break;
                case "IsPattern":
                    typeof(RootAllomorph).GetProperty(propertyName)!.SetValue(right, true);
                    break;
                default:
                    Assert.Fail($"No allomorph variant is defined for {propertyName}.");
                    break;
            }

            return (left, right);
        }

        var leftAffix = new AffixProcessAllomorph();
        var rightAffix = new AffixProcessAllomorph();
        switch (propertyName)
        {
            case "Morpheme":
                rightAffix.Morpheme = new LexEntry();
                break;
            case "Guessed":
                rightAffix.Guessed = true;
                break;
            case "Environments":
                rightAffix.Environments.Add(new AllomorphEnvironment(ConstraintType.Require, null, null));
                break;
            case "Properties":
                rightAffix.Properties["property"] = "value";
                break;
            case "AllomorphCoOccurrenceRules":
                rightAffix.AllomorphCoOccurrenceRules.Add(
                    new AllomorphCoOccurrenceRule(
                        ConstraintType.Require,
                        Array.Empty<Allomorph>(),
                        MorphCoOccurrenceAdjacency.Anywhere
                    )
                );
                break;
            case "ReduplicationHint":
                rightAffix.ReduplicationHint = ReduplicationHint.Prefix;
                break;
            case "Lhs":
                rightAffix.Lhs.Add(Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "a")).Value);
                break;
            case "Rhs":
                rightAffix.Rhs.Add(new InsertSegments(Table1, "a"));
                break;
            case "RequiredMprFeatures":
                rightAffix.RequiredMprFeatures.Add(Latinate);
                break;
            case "ExcludedMprFeatures":
                rightAffix.ExcludedMprFeatures.Add(Latinate);
                break;
            case "OutMprFeatures":
                rightAffix.OutMprFeatures.Add(Latinate);
                break;
            case "RequiredSyntacticFeatureStruct":
                rightAffix.RequiredSyntacticFeatureStruct = NewSyntacticFeatureStruct("N");
                break;
            default:
                Assert.Fail($"No allomorph variant is defined for {propertyName}.");
                break;
        }

        return (leftAffix, rightAffix);
    }

    private (Morpheme Left, Morpheme Right) CreateMorphemePair(Type type, string propertyName)
    {
        if (type == typeof(LexEntry))
        {
            var left = new LexEntry();
            LexEntry right = new();
            switch (propertyName)
            {
                case "IsPartial":
                    right.IsPartial = true;
                    break;
                case "Stratum":
                    right.Stratum = Surface;
                    break;
                case "Properties":
                    right.Properties["property"] = "value";
                    break;
                case "MorphemeCoOccurrenceRules":
                    right.MorphemeCoOccurrenceRules.Add(
                        new MorphemeCoOccurrenceRule(
                            ConstraintType.Require,
                            new[] { new LexEntry { Id = "other" } },
                            MorphCoOccurrenceAdjacency.Anywhere
                        )
                    );
                    break;
                case "MprFeatures":
                    right.MprFeatures.Add(Latinate);
                    break;
                case "SyntacticFeatureStruct":
                    right.SyntacticFeatureStruct = NewSyntacticFeatureStruct("N");
                    break;
                case "Family":
                    right.Family = new LexFamily { Name = "family" };
                    break;
                default:
                    Assert.Fail($"No morpheme variant is defined for {propertyName}.");
                    break;
            }

            return (left, right);
        }

        if (type == typeof(AffixProcessRule))
        {
            var left = new AffixProcessRule();
            AffixProcessRule right = new();
            switch (propertyName)
            {
                case "Blockable":
                    right.Blockable = false;
                    break;
                case "IsCliticRule":
                    right.IsCliticRule = true;
                    break;
                case "IsPartial":
                    right.IsPartial = true;
                    break;
                case "IsTemplateRule":
                    right.IsTemplateRule = true;
                    break;
                case "MaxApplicationCount":
                    right.MaxApplicationCount = 2;
                    break;
                case "MorphemeCoOccurrenceRules":
                    right.MorphemeCoOccurrenceRules.Add(
                        new MorphemeCoOccurrenceRule(
                            ConstraintType.Require,
                            new[] { new LexEntry { Id = "different" } },
                            MorphCoOccurrenceAdjacency.Anywhere
                        )
                    );
                    break;
                case "Name":
                    right.Name = "different";
                    break;
                case "ObligatorySyntacticFeatures":
                    right.ObligatorySyntacticFeatures.Add(Language.SyntacticFeatureSystem.GetFeature("foo"));
                    break;
                case "OutSyntacticFeatureStruct":
                    right.OutSyntacticFeatureStruct = NewSyntacticFeatureStruct("N");
                    break;
                case "Properties":
                    right.Properties["property"] = "value";
                    break;
                case "RequiredStemName":
                    right.RequiredStemName = NewStemName();
                    break;
                case "RequiredSyntacticFeatureStruct":
                    right.RequiredSyntacticFeatureStruct = NewSyntacticFeatureStruct("N");
                    break;
                case "Stratum":
                    right.Stratum = new Stratum(new CharacterDefinitionTable()) { Name = "different" };
                    break;
                default:
                    Assert.Fail($"No morpheme variant is defined for {propertyName}.");
                    break;
            }

            return (left, right);
        }

        var leftRealizational = new RealizationalAffixProcessRule();
        RealizationalAffixProcessRule rightRealizational = new();
        switch (propertyName)
        {
            case "Blockable":
                rightRealizational.Blockable = false;
                break;
            case "IsCliticRule":
                rightRealizational.IsCliticRule = true;
                break;
            case "IsPartial":
                rightRealizational.IsPartial = true;
                break;
            case "IsTemplateRule":
                rightRealizational.IsTemplateRule = true;
                break;
            case "MorphemeCoOccurrenceRules":
                rightRealizational.MorphemeCoOccurrenceRules.Add(
                    new MorphemeCoOccurrenceRule(
                        ConstraintType.Require,
                        new[] { new LexEntry { Id = "different" } },
                        MorphCoOccurrenceAdjacency.Anywhere
                    )
                );
                break;
            case "Properties":
                rightRealizational.Properties["property"] = "value";
                break;
            case "RealizationalFeatureStruct":
                rightRealizational.RealizationalFeatureStruct = NewSyntacticFeatureStruct("N");
                break;
            case "RequiredSyntacticFeatureStruct":
                rightRealizational.RequiredSyntacticFeatureStruct = NewSyntacticFeatureStruct("N");
                break;
            case "Stratum":
                rightRealizational.Stratum = new Stratum(new CharacterDefinitionTable()) { Name = "different" };
                break;
            default:
                Assert.Fail($"No morpheme variant is defined for {propertyName}.");
                break;
        }

        return (leftRealizational, rightRealizational);
    }

    private RootAllomorph NewRootAllomorph(string representation = "a") => new(new Segments(Table1, representation));

    private static StemName NewStemName() => new(FeatureStruct.New().Value) { Name = "stem" };

    private FeatureStruct NewSyntacticFeatureStruct(string partOfSpeech) =>
        FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol(partOfSpeech).Value;
}
