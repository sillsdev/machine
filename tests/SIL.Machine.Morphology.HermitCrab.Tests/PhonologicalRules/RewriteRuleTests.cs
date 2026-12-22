using NUnit.Framework;
using SIL.Machine.Annotations;
using SIL.Machine.DataStructures;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;

namespace SIL.Machine.Morphology.HermitCrab.PhonologicalRules;

public class RewriteRuleTests : HermitCrabTestBase
{
    [Test]
    public void SimpleRules()
    {
        var asp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("asp+")
            .Value;
        var nonCons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "t")).Value,
        };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(nonCons).Value,
            }
        );

        var rule2 = new RewriteRule
        {
            Name = "rule2",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "p")).Value,
        };
        Allophonic.PhonologicalRules.Add(rule2);
        Morphophonemic.PhonologicalRules.Add(rule2);
        rule2.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                // the following should be a NOOP because it accepts the empty string.
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(nonCons)
                    .Optional.Annotation(nonCons)
                    .Optional.Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(nonCons).Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("pʰitʰ"), "1", "2");
        AssertMorphsEqual(morpher.ParseWord("datʰ"), "8", "9");
        AssertMorphsEqual(morpher.ParseWord("gab"), "11", "12");
    }

    [Test]
    public void LongDistanceRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var rndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("round+")
            .Value;
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Value;
        var lowVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("low+")
            .Value;
        var vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Value;

        var rule3 = new RewriteRule
        {
            Name = "rule3",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule3);
        rule3.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(rndVowel)
                    .Annotation(cons)
                    .Annotation(lowVowel)
                    .Annotation(cons)
                    .Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubabu"), "13", "14");

        rule3.Subrules.Clear();
        rule3.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(cons)
                    .Annotation(lowVowel)
                    .Annotation(cons)
                    .Annotation(rndVowel)
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubabu"), "13", "15");

        rule3.Subrules.Clear();
        rule3.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(highVowel)
                    .Annotation(cons)
                    .Optional.Annotation(Character(Table3, "+"))
                    .Annotation(cons)
                    .Optional.Annotation(vowel)
                    .Optional.Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("mimuu"), "55");
    }

    [Test]
    public void AnchorRules()
    {
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Value;
        var vlUnasp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("vd-")
            .Symbol("asp-")
            .Value;
        var vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Value;

        var rule3 = new RewriteRule { Name = "rule3", Lhs = Pattern<Word, ShapeNode>.New().Annotation(cons).Value };
        rule3.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(vlUnasp).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.RightSideAnchor).Value,
            }
        );
        Allophonic.PhonologicalRules.Add(rule3);

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("gap"), "10", "11", "12");

        rule3.Subrules.Clear();
        rule3.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(vlUnasp).Value,
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(vowel)
                    .Annotation(cons)
                    .Annotation(HCFeatureSystem.RightSideAnchor)
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("kab"), "11", "12");

        rule3.Subrules.Clear();
        rule3.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(vlUnasp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.LeftSideAnchor).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("kab"), "11", "12");

        rule3.Subrules.Clear();
        rule3.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(vlUnasp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(HCFeatureSystem.LeftSideAnchor)
                    .Annotation(cons)
                    .Annotation(vowel)
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("gap"), "10", "11", "12");
    }

    [Test]
    public void QuantifierRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Value;
        var lowVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("low+")
            .Value;
        var rndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("round+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;

        var rule3 = new RewriteRule
        {
            Name = "rule3",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule3);
        rule3.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Group(g => g.Annotation(cons).Annotation(lowVowel))
                    .LazyRange(1, 2)
                    .Annotation(cons)
                    .Annotation(rndVowel)
                    .Value,
            }
        );

        var rule4 = new RewriteRule
        {
            Name = "rule4",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule4);
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(rndVowel)
                    .Group(g => g.Annotation(cons).Annotation(lowVowel))
                    .LazyRange(1, 2)
                    .Annotation(cons)
                    .Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubu"), "19");
        AssertMorphsEqual(morpher.ParseWord("bubabu"), "13", "14", "15");
        AssertMorphsEqual(morpher.ParseWord("bubababu"), "20", "21");
        Assert.That(morpher.ParseWord("bubabababu"), Is.Empty);

        Allophonic.PhonologicalRules.Clear();

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(backRndVowel)
                    .Annotation(highVowel)
                    .LazyRange(0, 2)
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buuubuuu"), "27");
    }

    [Test]
    public void MultipleSegmentRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var t = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("alveolar")
            .Symbol("del_rel-")
            .Symbol("asp-")
            .Symbol("vd-")
            .Symbol("strident-")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Annotation(highVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(backRndVowel).Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buuubuuu"), "27");

        var rule2 = new RewriteRule { Name = "rule2", Lhs = Pattern<Word, ShapeNode>.New().Annotation(t).Value };
        Allophonic.PhonologicalRules.Add(rule2);
        rule2.Subrules.Add(
            new RewriteSubrule { RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(backRndVowel).Value }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buuubuuu"), "27");
    }

    [Test]
    public void MultipleDeletionRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Annotation(highVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule { LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(backRndVowel).Value }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubu"), "27", "19");
    }

    [Test]
    public void MergeRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var t = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("alveolar")
            .Symbol("del_rel-")
            .Symbol("asp-")
            .Symbol("vd-")
            .Symbol("strident-")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Annotation(highVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(t).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(backRndVowel).Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("butbut"), "27");
    }

    [Test]
    public void MultipleMergeRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var t = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("alveolar")
            .Symbol("del_rel-")
            .Symbol("asp-")
            .Symbol("vd-")
            .Symbol("strident-")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>
                .New()
                .Annotation(backRndVowel)
                .Annotation(highVowel)
                .Annotation(highVowel)
                .Value,
        };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(t).Annotation(t).Value }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bttbtt"), "27");
    }

    [Test]
    public void MergeWithBoundary()
    {
        var merge = new RewriteRule
        {
            Name = "merge",
            Lhs = Pattern<Word, ShapeNode>
                .New()
                .Annotation(Character(Table3, "b"))
                .Annotation(Character(Table3, "+"))
                .Annotation(Character(Table3, "b"))
                .Value,
        };
        merge.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Character(Table3, "p"))
                    .Annotation(Character(Table3, "i"))
                    .Value,
            }
        );
        Morphophonemic.PhonologicalRules.Add(merge);

        var morpher = new Morpher(TraceManager, Language, 1);
        AssertMorphsEqual(morpher.ParseWord("apia"), "39");
    }

    [Test]
    public void AlphaAgreementMergeFindsAbbaFromApa()
    {
        FeatureStruct alphaVoicedConsonant = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Feature("vd")
            .EqualToVariable("a")
            .Value;
        var merge = new RewriteRule
        {
            Name = "alphaMerge",
            Lhs = Pattern<Word, ShapeNode>
                .New()
                .Annotation(alphaVoicedConsonant)
                .Annotation(alphaVoicedConsonant)
                .Value,
        };
        merge.Subrules.Add(
            new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "p")).Value }
        );
        Morphophonemic.PhonologicalRules.Add(merge);

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("apa"), "40");
    }

    [Test]
    public void ExpandRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(backRndVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Annotation(highVowel).Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("biiiibiiii"), "27");
    }

    [Test]
    public void ExpandRuleUnappliesAcrossInterposedOptionalSegment()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;

        var expand = new RewriteRule
        {
            Name = "expand",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(backRndVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(expand);
        expand.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Annotation(highVowel).Value,
            }
        );

        // Ordered after the expansion, so it unapplies first and leaves an optional z between the two i's.
        var deletion = new RewriteRule
        {
            Name = "deletion",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "z")).Value,
        };
        Allophonic.PhonologicalRules.Add(deletion);
        deletion.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "i")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "i")).Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("biiiibiiii"), "27");
    }

    [Test]
    public void MergeRuleUnappliesAcrossInterposedOptionalSegment()
    {
        var merge = new RewriteRule
        {
            Name = "merge",
            Lhs = Pattern<Word, ShapeNode>
                .New()
                .Annotation(Character(Table3, "s"))
                .Annotation(Character(Table3, "a"))
                .Annotation(Character(Table3, "g"))
                .Value,
        };
        Morphophonemic.PhonologicalRules.Add(merge);
        merge.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Character(Table3, "n"))
                    .Annotation(Character(Table3, "i"))
                    .Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("ni"), "32");

        // Ordered after the merge, so it unapplies first and leaves an optional z inside the span n..i.
        var deletion = new RewriteRule
        {
            Name = "deletion",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "z")).Value,
        };
        Morphophonemic.PhonologicalRules.Add(deletion);
        deletion.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "n")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("ni"), "32");
    }

    [Test]
    public void RightToLeftMergeRuleUnappliesAcrossInterposedOptionalSegment()
    {
        var merge = new RewriteRule
        {
            Name = "merge",
            Direction = Direction.RightToLeft,
            Lhs = Pattern<Word, ShapeNode>
                .New()
                .Annotation(Character(Table3, "s"))
                .Annotation(Character(Table3, "a"))
                .Annotation(Character(Table3, "g"))
                .Value,
        };
        Morphophonemic.PhonologicalRules.Add(merge);
        merge.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Character(Table3, "n"))
                    .Annotation(Character(Table3, "i"))
                    .Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("ni"), "32");

        // Ordered after the merge, so it unapplies first and leaves an optional z inside the span n..i.
        var deletion = new RewriteRule
        {
            Name = "deletion",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "z")).Value,
        };
        Morphophonemic.PhonologicalRules.Add(deletion);
        deletion.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "n")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("ni"), "32");
    }

    [Test]
    public void MergeRuleUnappliesAcrossInterposedOptionalBoundary()
    {
        var merge = new RewriteRule
        {
            Name = "merge",
            Lhs = Pattern<Word, ShapeNode>
                .New()
                .Annotation(Character(Table3, "s"))
                .Annotation(Character(Table3, "a"))
                .Annotation(Character(Table3, "g"))
                .Value,
        };
        Morphophonemic.PhonologicalRules.Add(merge);
        merge.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Character(Table3, "n"))
                    .Annotation(Character(Table3, "i"))
                    .Value,
            }
        );

        // Ordered after the merge, so it unapplies first and leaves an optional boundary inside the span n..i.
        var deletion = new RewriteRule
        {
            Name = "deletion",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "+")).Value,
        };
        Morphophonemic.PhonologicalRules.Add(deletion);
        deletion.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "n")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("ni"), "32");
    }

    [Test]
    public void MergeRuleWithOptionalReplacementSegmentSkipsEmptyCapture()
    {
        var merge = new RewriteRule
        {
            Name = "merge",
            Lhs = Pattern<Word, ShapeNode>
                .New()
                .Annotation(Character(Table3, "s"))
                .Annotation(Character(Table3, "a"))
                .Annotation(Character(Table3, "g"))
                .Value,
        };
        Morphophonemic.PhonologicalRules.Add(merge);
        merge.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Character(Table3, "p"))
                    .Annotation(Character(Table3, "i"))
                    .Optional.Value,
            }
        );

        // The optional i captures nothing in "pu"; this checks that the empty capture is skipped rather than throwing.
        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("pu"), "52");
    }

    [Test]
    public void BoundaryRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var backRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var unbackUnrnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back-")
            .Symbol("round-")
            .Value;
        var unbackUnrndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back-")
            .Symbol("round-")
            .Value;
        var backVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Value;
        var unrndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("round-")
            .Value;
        var lowBack = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("low+")
            .Symbol("high-")
            .Value;
        var bilabialCons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Symbol("bilabial")
            .Value;
        var unvdUnasp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("vd-")
            .Symbol("asp-")
            .Value;
        var vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Value;
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Value;
        var asp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("asp+")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
        };
        Morphophonemic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(backRndVowel)
                    .Annotation(Character(Table3, "+"))
                    .Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buub"), "30");

        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(unbackUnrnd).Value,
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Character(Table3, "+"))
                    .Annotation(unbackUnrndVowel)
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("biib"), "30");

        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(backRndVowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buub"), "30", "31");

        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(unbackUnrnd).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(unbackUnrndVowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("biib"), "30", "31");

        rule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value;
        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "b")).Value,
            }
        );

        var rule2 = new RewriteRule
        {
            Name = "rule2",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(backVowel).Value,
        };
        rule2.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "a")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Group(group => group.Annotation(Character(Table3, "+")).Annotation(Character(Table3, "b")))
                    .Value,
            }
        );
        Morphophonemic.PhonologicalRules.Add(rule2);

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bab"), "30");

        rule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "u")).Value;
        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "b")).Value,
            }
        );

        rule2.Lhs = Pattern<Word, ShapeNode>.New().Annotation(unrndVowel).Value;
        rule2.Subrules.Clear();
        rule2.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(lowBack).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Character(Table3, "b"))
                    .Annotation(Character(Table3, "+"))
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bab"), "30");

        Morphophonemic.PhonologicalRules.Remove(rule2);

        rule1.Lhs = Pattern<Word, ShapeNode>
            .New()
            .Annotation(bilabialCons)
            .Annotation(Character(Table3, "+"))
            .Annotation(bilabialCons)
            .Value;
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(unvdUnasp)
                    .Annotation(Character(Table3, "+"))
                    .Annotation(unvdUnasp)
                    .Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("appa"), "39");

        rule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(bilabialCons).Annotation(bilabialCons).Value;
        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(unvdUnasp).Annotation(unvdUnasp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("appa"), "40");

        rule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(cons).Value;
        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "+")).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        Assert.That(morpher.ParseWord("pʰipʰ"), Is.Empty);

        Morphophonemic.PhonologicalRules.Clear();

        rule1 = new RewriteRule { Name = "rule1" };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Character(Table1, "t"))
                    .Annotation(Character(Table1, "a"))
                    .Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.LeftSideAnchor).Value,
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(cons)
                    .Annotation(vowel)
                    .Annotation(HCFeatureSystem.RightSideAnchor)
                    .Value,
                RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("N").Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("taba"), "pos2");
        AssertMorphsEqual(morpher.ParseWord("ba"), "pos1");

        RewriteSubrule subrule = rule1.Subrules[0];
        subrule.RequiredSyntacticFeatureStruct = FeatureStruct.New().Value;
        subrule.RequiredMprFeatures.Add(Latinate);

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("taba"), "pos1");

        subrule.RequiredMprFeatures.Clear();
        subrule.ExcludedMprFeatures.Add(Latinate);

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("taba"), "pos2");
    }

    [Test]
    public void CommonFeatureRules()
    {
        var vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Value;
        var vdLabFric = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("labiodental")
            .Symbol("vd+")
            .Symbol("strident+")
            .Symbol("cont+")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "p")).Value,
        };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(vdLabFric).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buvu"), "46");

        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "v")).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buvu"), "46");
    }

    [Test]
    public void AlphaVariableRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Value;
        var nasalCons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Symbol("nasal+")
            .Value;
        var voicelessStop = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("vd-")
            .Symbol("cont-")
            .Value;
        var asp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("asp+")
            .Value;
        var vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Value;
        var unasp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("asp-")
            .Value;
        var k = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Symbol("velar")
            .Symbol("vd-")
            .Symbol("cont-")
            .Symbol("nasal-")
            .Value;
        var g = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Symbol("velar")
            .Symbol("vd+")
            .Symbol("cont-")
            .Symbol("nasal-")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
        };
        Morphophonemic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem)
                            .Symbol(HCFeatureSystem.Segment)
                            .Feature("back")
                            .EqualToVariable("a")
                            .Feature("round")
                            .EqualToVariable("b")
                            .Value
                    )
                    .Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, highVowel)
                            .Feature("back")
                            .EqualToVariable("a")
                            .Feature("round")
                            .EqualToVariable("b")
                            .Value
                    )
                    .Annotation(cons)
                    .Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bububu"), "42", "43");

        rule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(nasalCons).Value;
        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem)
                            .Symbol(HCFeatureSystem.Segment)
                            .Feature("poa")
                            .EqualToVariable("a")
                            .Value
                    )
                    .Value,
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, cons)
                            .Feature("poa")
                            .EqualToVariable("a")
                            .Value
                    )
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("mbindiŋg"), "45");

        Morphophonemic.PhonologicalRules.Clear();
        Allophonic.PhonologicalRules.Add(rule1);

        rule1.Lhs = Pattern<Word, ShapeNode>
            .New()
            .Annotation(
                FeatureStruct
                    .New(Language.PhonologicalFeatureSystem, voicelessStop)
                    .Feature("poa")
                    .EqualToVariable("a")
                    .Value
            )
            .Value;
        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, voicelessStop)
                            .Feature("poa")
                            .EqualToVariable("a")
                            .Value
                    )
                    .Annotation(vowel)
                    .Value,
            }
        );
        rule1.Subrules.Add(new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(unasp).Value });

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("pipʰ"), "41");

        rule1.Lhs = Pattern<Word, ShapeNode>.New().Value;
        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "f")).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, vowel)
                            .Feature("high")
                            .EqualToVariable("a")
                            .Feature("back")
                            .EqualToVariable("b")
                            .Feature("round")
                            .EqualToVariable("c")
                            .Value
                    )
                    .Value,
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, vowel)
                            .Feature("high")
                            .EqualToVariable("a")
                            .Feature("back")
                            .EqualToVariable("b")
                            .Feature("round")
                            .EqualToVariable("c")
                            .Value
                    )
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buifibuifi"), "27");

        Allophonic.PhonologicalRules.Clear();
        Morphophonemic.PhonologicalRules.Add(rule1);

        rule1.Subrules.Clear();
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, k)
                            .Feature("asp")
                            .EqualToVariable("a")
                            .Value
                    )
                    .Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, g)
                            .Feature("asp")
                            .EqualToVariable("a")
                            .Value
                    )
                    .Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.RightSideAnchor).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        Assert.That(morpher.ParseWord("sagk"), Is.Empty);
    }

    [Test]
    public void EpenthesisRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var highFrontUnrndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Symbol("back-")
            .Symbol("round-")
            .Value;
        var highBackRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Value;
        var vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Value;
        var highBackRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("high+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;

        var rule4 = new RewriteRule { Name = "rule4", ApplicationMode = RewriteApplicationMode.Simultaneous };
        Allophonic.PhonologicalRules.Add(rule4);
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highFrontUnrndVowel).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("buibui"), "19");

        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "i")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("biubiu"), "19");

        rule4.ApplicationMode = RewriteApplicationMode.Iterative;
        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highFrontUnrndVowel).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.LeftSideAnchor).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(cons).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("ipʰit"), "1");

        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highFrontUnrndVowel).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(cons).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.RightSideAnchor).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("pʰiti"), "1");

        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highFrontUnrndVowel).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(cons).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highBackRndVowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("biubiu"), "19");

        rule4.ApplicationMode = RewriteApplicationMode.Simultaneous;
        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, highVowel)
                            .Feature("back")
                            .EqualToVariable("a")
                            .Feature("round")
                            .EqualToVariable("b")
                            .Value
                    )
                    .Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, highVowel)
                            .Feature("back")
                            .EqualToVariable("a")
                            .Feature("round")
                            .EqualToVariable("b")
                            .Value
                    )
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("biibuu"), "18");

        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(highFrontUnrndVowel)
                    .Annotation(highFrontUnrndVowel)
                    .Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("biiibuii"), "18");

        rule4.ApplicationMode = RewriteApplicationMode.Iterative;
        rule4.Direction = Direction.RightToLeft;
        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highFrontUnrndVowel).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.LeftSideAnchor).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        Assert.That(() => morpher.ParseWord("ipʰit"), Throws.TypeOf<InfiniteLoopException>());

        Allophonic.PhonologicalRules.Clear();

        var rule1 = new RewriteRule { Name = "rule1", Lhs = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value };
        Allophonic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highBackRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highBackRndVowel).Value,
            }
        );

        var rule2 = new RewriteRule { Name = "rule2" };
        Allophonic.PhonologicalRules.Add(rule2);
        rule2.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "t")).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("butubu"), "25");
    }

    [Test]
    public void DeletionRules()
    {
        var highFrontUnrndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Symbol("low-")
            .Symbol("back-")
            .Symbol("round-")
            .Value;
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Value;
        var highBackRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var asp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("asp+")
            .Value;
        var nonCons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Value;
        var vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Value;
        var voiced = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("vd+")
            .Value;

        var rule4 = new RewriteRule
        {
            Name = "rule4",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highFrontUnrndVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule4);
        rule4.Subrules.Add(
            new RewriteSubrule { LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value }
        );

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubu"), "24", "25", "26", "19");

        morpher = new Morpher(TraceManager, Language) { DeletionReapplications = 1 };
        AssertMorphsEqual(morpher.ParseWord("bubu"), "24", "25", "26", "27", "19");

        morpher = new Morpher(TraceManager, Language) { DeletionReapplications = 2 };
        AssertMorphsEqual(morpher.ParseWord("bubu"), "24", "25", "26", "27", "19");

        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule { RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(cons).Value }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubu"), "25", "19");

        rule4.Lhs = Pattern<Word, ShapeNode>
            .New()
            .Annotation(highFrontUnrndVowel)
            .Annotation(highFrontUnrndVowel)
            .Value;

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubu"), "29", "19");

        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule { LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highBackRndVowel).Value }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubu"), "27", "19");

        Allophonic.PhonologicalRules.Clear();
        Morphophonemic.PhonologicalRules.Add(rule4);

        rule4.Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "b")).Value;
        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.LeftSideAnchor).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "+")).Value,
            }
        );

        var rule5 = new RewriteRule
        {
            Name = "rule5",
            Lhs = Pattern<Word, ShapeNode>
                .New()
                .Annotation(Character(Table3, "u"))
                .Annotation(Character(Table3, "b"))
                .Annotation(Character(Table3, "u"))
                .Value,
        };
        Morphophonemic.PhonologicalRules.Add(rule5);
        rule5.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "+")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.RightSideAnchor).Value,
            }
        );

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
        };
        Morphophonemic.PhonologicalRules.Add(rule1);
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(nonCons).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        Assert.That(morpher.ParseWord("b"), Is.Empty);

        Morphophonemic.PhonologicalRules.Clear();
        Allophonic.PhonologicalRules.Add(rule4);
        Allophonic.PhonologicalRules.Add(rule5);
        Allophonic.PhonologicalRules.Add(rule1);

        rule4.Subrules[0].LeftEnvironment = Pattern<Word, ShapeNode>.New().Value;

        rule5.Lhs = Pattern<Word, ShapeNode>
            .New()
            .Annotation(Character(Table3, "u"))
            .Annotation(Character(Table3, "b"))
            .Annotation(Character(Table3, "i"))
            .Value;
        rule5.Subrules[0].RightEnvironment = Pattern<Word, ShapeNode>.New().Value;

        morpher = new Morpher(TraceManager, Language);
        Assert.That(morpher.ParseWord("b"), Is.Empty);

        Allophonic.PhonologicalRules.Clear();
        Allophonic.PhonologicalRules.Add(rule4);
        Morphophonemic.PhonologicalRules.Add(rule5);

        rule4.Lhs = Pattern<Word, ShapeNode>
            .New()
            .Annotation(
                FeatureStruct
                    .New(Language.PhonologicalFeatureSystem, cons)
                    .Feature("poa")
                    .EqualToVariable("a")
                    .Feature("vd")
                    .EqualToVariable("b")
                    .Feature("cont")
                    .EqualToVariable("c")
                    .Feature("nasal")
                    .EqualToVariable("d")
                    .Value
            )
            .Value;
        rule4.Subrules.Clear();
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(
                        FeatureStruct
                            .New(Language.PhonologicalFeatureSystem, cons)
                            .Feature("poa")
                            .EqualToVariable("a")
                            .Feature("vd")
                            .EqualToVariable("b")
                            .Feature("cont")
                            .EqualToVariable("c")
                            .Feature("nasal")
                            .EqualToVariable("d")
                            .Value
                    )
                    .Value,
            }
        );

        rule5.Lhs = Pattern<Word, ShapeNode>.New().Annotation(cons).Value;
        rule5.Subrules.Clear();
        rule5.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(voiced).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("aba"), "39", "40");
    }

    [TestCase(true, true, 0, "ba?u?i?b")]
    [TestCase(true, false, 0, "ba?u?i?b")]
    [TestCase(false, true, 0, "bi?u?a?b")]
    [TestCase(false, false, 0, "ba?u?a?i?a?u?a?b")]
    [TestCase(true, true, 2, "ba*a*u*u*i*i*b")]
    [TestCase(true, false, 2, "ba*a*u*u*i*i*b")]
    [TestCase(false, true, 2, "bi*i*u*u*a*a*b")]
    [TestCase(false, false, 2, "ba*a*u*a*a*u*a*a*i*a*a*u*a*a*u*a*a*i*a*a*u*a*a*u*a*a*b")]
    public void CascadedDeletionRules(bool left, bool right, int deletionReapplications, string target)
    {
        AddCascadedDeletionRule("rule1", "a", RewriteApplicationMode.Iterative, left, right);
        AddCascadedDeletionRule("rule2", "u", RewriteApplicationMode.Simultaneous, left, right);
        AddCascadedDeletionRule("rule3", "i", RewriteApplicationMode.Iterative, left, right);
        var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = deletionReapplications };
        Word word = morpher.ApplyAnalysis("bb").Last();
        Assert.That(word.ToString(), Is.EqualTo(target));
        AssertMorphsEqual(morpher.ParseWord("sg"), "32");

        // Test with epenthesis rule.
        Morphophonemic.PhonologicalRules.Clear();
        AddCascadedDeletionRule("rule1", "a", RewriteApplicationMode.Iterative, left, right);
        var rule4 = new RewriteRule { Name = "rule4" };
        Morphophonemic.PhonologicalRules.Add(rule4);
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "o")).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(NonVocalicConsonant).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(NonVocalicConsonant).Value,
            }
        );
        morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = deletionReapplications };
        AssertMorphsEqual(morpher.ParseWord("sog"), "32");
    }

    private FeatureStruct NonVocalicConsonant =>
        FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Value;

    private void AddCascadedDeletionRule(
        string name,
        string insert,
        RewriteApplicationMode applicationMode,
        bool left,
        bool right
    )
    {
        FeatureStruct anySegment = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Value;
        var rule = new RewriteRule
        {
            Name = name,
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, insert)).Value,
            ApplicationMode = applicationMode,
        };
        Morphophonemic.PhonologicalRules.Add(rule);
        rule.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = left
                    ? Pattern<Word, ShapeNode>.New().Annotation(NonVocalicConsonant).Value
                    : Pattern<Word, ShapeNode>.New().Annotation(anySegment).Value,
                RightEnvironment = right
                    ? Pattern<Word, ShapeNode>.New().Annotation(NonVocalicConsonant).Value
                    : Pattern<Word, ShapeNode>.New().Annotation(anySegment).Value,
            }
        );
    }

    [Test]
    public void DeletionElsewherePairRootRecovery()
    {
        var delT = new RewriteRule
        {
            Name = "delT",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
        };
        delT.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
            }
        );
        delT.Subrules.Add(new RewriteSubrule());

        var delP = new RewriteRule
        {
            Name = "delP",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "p")).Value,
        };
        delP.Subrules.Add(new RewriteSubrule());

        Morphophonemic.PhonologicalRules.Add(delT);
        Morphophonemic.PhonologicalRules.Add(delP);

        LexEntry ipttRoot = AddEntry("RIPTT", Pos("N"), Morphophonemic, "iptt");
        LexEntry iaRoot = AddEntry("RIA", Pos("N"), Morphophonemic, "ia");
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1);
            Assert.That(Glosses(morpher.ParseWord("i")), Does.Contain("RIPTT"));
            Assert.That(Glosses(morpher.ParseWord("ia")), Does.Contain("RIA"));
        }
        finally
        {
            RemoveEntry(ipttRoot);
            RemoveEntry(iaRoot);
        }
    }

    private FeatureStruct Consonant =>
        FeatureStruct.New(Language.PhonologicalFeatureSystem).Symbol(HCFeatureSystem.Segment).Symbol("cons+").Value;

    private FeatureStruct Vowel =>
        FeatureStruct.New(Language.PhonologicalFeatureSystem).Symbol(HCFeatureSystem.Segment).Symbol("cons-").Value;

    private IEnumerable<string> ParseGlosses(string word, params (string gloss, string form)[] roots)
    {
        var entries = roots.Select(r => AddEntry(r.gloss, Pos("N"), Morphophonemic, r.form)).ToList();
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = 2 };
            return Glosses(morpher.ParseWord(word)).Where(g => roots.Any(r => r.gloss == g)).ToList();
        }
        finally
        {
            foreach (LexEntry e in entries)
                RemoveEntry(e);
        }
    }

    // i -> 0 / n _ V deletes two i's in a row (the second once the first is gone); analysis must put both back
    // without any other rule that happens to leave optional nodes at that place.
    [Test]
    public void DeletionStar_TwoDeletedSegmentsInOnePlace()
    {
        var prDelI = new RewriteRule
        {
            Name = "prDelI",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
        };
        prDelI.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "n")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Vowel).Value,
            }
        );
        Morphophonemic.PhonologicalRules.Add(prDelI);

        IEnumerable<string> glosses = ParseGlosses("kana", ("R6", "kaniia"), ("R7", "kania"), ("R8", "kanaa"));
        Assert.That(glosses, Is.EquivalentTo(new[] { "R6", "R7" }));
    }

    // b -> 0 / C _ (simultaneous) deletes a run of b's; every root with a run of b's is a reading of "k".
    [Test]
    public void DeletionStar_SimultaneousRunOfSegments()
    {
        var prJ = new RewriteRule
        {
            Name = "prJ",
            ApplicationMode = RewriteApplicationMode.Simultaneous,
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "b")).Value,
        };
        prJ.Subrules.Add(
            new RewriteSubrule { LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Consonant).Value }
        );
        Morphophonemic.PhonologicalRules.Add(prJ);

        IEnumerable<string> glosses = ParseGlosses(
            "k",
            ("RK", "k"),
            ("RKB", "kb"),
            ("RKBB", "kbb"),
            ("RKBBB", "kbbb"),
            ("RKA", "ka")
        );
        Assert.That(glosses, Is.EquivalentTo(new[] { "RK", "RKB", "RKBB", "RKBBB" }));
    }

    // delT deletes t after i, and its second subrule deletes t anywhere. The two t's of iptt go back after the p,
    // whether or not another rule (delP) leaves an optional p there.
    [TestCase(true, "i")]
    [TestCase(false, "ip")]
    public void DeletionStar_TrailingStarAtEndOfWord(bool withDelP, string word)
    {
        var delT = new RewriteRule
        {
            Name = "delT",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
        };
        delT.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
            }
        );
        delT.Subrules.Add(new RewriteSubrule());
        Morphophonemic.PhonologicalRules.Add(delT);
        if (withDelP)
        {
            var delP = new RewriteRule
            {
                Name = "delP",
                Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "p")).Value,
            };
            delP.Subrules.Add(new RewriteSubrule());
            Morphophonemic.PhonologicalRules.Add(delP);
        }

        IEnumerable<string> glosses = ParseGlosses(word, ("RIPTT", "iptt"), ("RIA", "ia"));
        Assert.That(glosses, Is.EquivalentTo(new[] { "RIPTT" }));
    }

    // CC -> dd then d -> 0 makes "pa" from pa, pad and patt, and both targets of the voicing can take one d star.
    // patd and pat surface as "pat".
    [TestCase(Direction.LeftToRight)]
    [TestCase(Direction.RightToLeft)]
    public void DeletionStar_FeatureChangeWithTwoTargetsOnOneStar(Direction direction)
    {
        FeatureStruct voiceless = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("vd-")
            .Value;
        FeatureStruct voiced = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("vd+")
            .Value;
        var voicing = new RewriteRule
        {
            Name = "voicing",
            Direction = direction,
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(voiceless).Annotation(voiceless).Value,
        };
        voicing.Subrules.Add(
            new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(voiced).Annotation(voiced).Value }
        );
        Morphophonemic.PhonologicalRules.Add(voicing);
        AddDeleteDRule();

        IEnumerable<string> glosses = ParseGlosses(
            "pa",
            ("RPA", "pa"),
            ("RPAD", "pad"),
            ("RPATT", "patt"),
            ("RPATD", "patd"),
            ("RPAT", "pat")
        );
        Assert.That(glosses, Is.EquivalentTo(new[] { "RPA", "RPAD", "RPATT" }));
    }

    // Swapping two consonants then d -> 0 makes "pa" from padd; both switch groups can take one d star.
    [Test]
    public void DeletionStar_MetathesisOfTwoGroupsOnOneStar()
    {
        var swap = new MetathesisRule
        {
            Name = "swap",
            Pattern = Pattern<Word, ShapeNode>
                .New()
                .Group("1", group => group.Annotation(Consonant))
                .Group("2", group => group.Annotation(Consonant))
                .Value,
            LeftSwitchName = "2",
            RightSwitchName = "1",
        };
        Morphophonemic.PhonologicalRules.Add(swap);
        AddDeleteDRule();

        IEnumerable<string> glosses = ParseGlosses("pa", ("RPADD", "padd"), ("RPAT", "pat"));
        Assert.That(glosses, Is.EquivalentTo(new[] { "RPADD" }));
    }

    private void AddDeleteDRule()
    {
        var delD = new RewriteRule
        {
            Name = "delD",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "d")).Value,
        };
        delD.Subrules.Add(new RewriteSubrule());
        Morphophonemic.PhonologicalRules.Add(delD);
    }

    // A place gets two t stars: the suffix takes one and the root keeps the other for any
    // number of t's, so pat-t and patt-t are readings of "pa".
    [Test]
    public void DeletionStar_RootAndAffixShareDeletedCopies()
    {
        var delT = new RewriteRule
        {
            Name = "delT",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
        };
        delT.Subrules.Add(new RewriteSubrule());
        Morphophonemic.PhonologicalRules.Add(delT);

        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var tSuffix = new AffixProcessRule
        {
            Id = "T",
            Name = "t_suffix",
            Gloss = "T",
        };
        tSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs =
                {
                    Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value,
                    Pattern<Word, ShapeNode>.New("2").Annotation(Character(Table3, "t")).Value,
                },
                Rhs = { new CopyFromInput("1"), new CopyFromInput("2"), new InsertSegments(Table3, "t") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(tSuffix);

        string[] roots = { "RPA", "RPAT", "RPATT" };
        var entries = new[]
        {
            AddEntry("RPA", Pos("N"), Morphophonemic, "pa"),
            AddEntry("RPAT", Pos("N"), Morphophonemic, "pat"),
            AddEntry("RPATT", Pos("N"), Morphophonemic, "patt"),
        };
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = 2 };
            IEnumerable<string> glosses = Glosses(morpher.ParseWord("pa"))
                .Where(g => roots.Contains(g.Split(' ')[0]))
                .ToList();
            Assert.That(glosses, Is.EquivalentTo(new[] { "RPA", "RPAT", "RPATT", "RPAT T", "RPATT T" }));
        }
        finally
        {
            foreach (LexEntry e in entries)
                RemoveEntry(e);
        }
    }

    // i -> 0 / _ C i turns aitiki into atki. The first pass puts back the i before k; only then does the i
    // before t have its environment, so a star still needs a second pass.
    [TestCase(0, ExpectedResult = false)]
    [TestCase(1, ExpectedResult = true)]
    [TestCase(2, ExpectedResult = true)]
    public bool DeletionStar_EnvironmentNeedsRestoredCopy(int deletionReapplications)
    {
        var delI = new RewriteRule
        {
            Name = "delI",
            ApplicationMode = RewriteApplicationMode.Simultaneous,
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
        };
        delI.Subrules.Add(
            new RewriteSubrule
            {
                RightEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(Consonant)
                    .Annotation(Character(Table3, "i"))
                    .Value,
            }
        );
        Morphophonemic.PhonologicalRules.Add(delI);
        LexEntry root = AddEntry("RAITIKI", Pos("N"), Morphophonemic, "aitiki");
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = deletionReapplications };
            Assert.That(
                morpher.GenerateWords(root, System.Array.Empty<Morpheme>(), new FeatureStruct()),
                Is.EquivalentTo(new[] { "atki" })
            );
            return Glosses(morpher.ParseWord("atki")).Contains("RAITIKI");
        }
        finally
        {
            RemoveEntry(root);
        }
    }

    // Every t is deleted. At 1 a place stacks up to three optional t's; from 2 on it holds at most two t stars, so
    // affixes can take two deleted t's there and a suffix -ttt is lost.
    [TestCase("tt", 1, ExpectedResult = true)]
    [TestCase("tt", 2, ExpectedResult = true)]
    [TestCase("tt", 3, ExpectedResult = true)]
    [TestCase("ttt", 1, ExpectedResult = true)]
    [TestCase("ttt", 2, ExpectedResult = false)]
    public bool DeletionStar_AffixOfDeletedSegments(string suffix, int deletionReapplications)
    {
        var delT = new RewriteRule
        {
            Name = "delT",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
        };
        delT.Subrules.Add(new RewriteSubrule());
        Morphophonemic.PhonologicalRules.Add(delT);
        AddSuffix(suffix);
        LexEntry root = AddEntry("RPA", Pos("N"), Morphophonemic, "pa");
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = deletionReapplications };
            return Glosses(morpher.ParseWord("pa")).Contains("RPA " + suffix.ToUpperInvariant());
        }
        finally
        {
            RemoveEntry(root);
        }
    }

    private void AddSuffix(string segments)
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var suffix = new AffixProcessRule
        {
            Id = segments.ToUpperInvariant(),
            Name = segments + "_suffix",
            Gloss = segments.ToUpperInvariant(),
        };
        suffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, segments) },
            }
        );
        Morphophonemic.MorphologicalRules.Add(suffix);
    }

    // A suffix whose Lhs ends in two t's needs two deleted copies at one place: t -> 0 makes "paa" from patt-a.
    [TestCase(1)]
    [TestCase(2)]
    public void DeletionStar_AffixLhsNeedsTwoDeletedCopies(int deletionReapplications)
    {
        var delT = new RewriteRule
        {
            Name = "delT",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
        };
        delT.Subrules.Add(new RewriteSubrule());
        Morphophonemic.PhonologicalRules.Add(delT);

        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var aSuffix = new AffixProcessRule
        {
            Id = "A",
            Name = "a_suffix",
            Gloss = "A",
        };
        aSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs =
                {
                    Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value,
                    Pattern<Word, ShapeNode>.New("2").Annotation(Character(Table3, "t")).Value,
                    Pattern<Word, ShapeNode>.New("3").Annotation(Character(Table3, "t")).Value,
                },
                Rhs =
                {
                    new CopyFromInput("1"),
                    new CopyFromInput("2"),
                    new CopyFromInput("3"),
                    new InsertSegments(Table3, "a"),
                },
            }
        );
        Morphophonemic.MorphologicalRules.Add(aSuffix);

        LexEntry root = AddEntry("RPATT", Pos("N"), Morphophonemic, "patt");
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = deletionReapplications };
            Assert.That(Glosses(morpher.ParseWord("paa")), Does.Contain("RPATT A"));
        }
        finally
        {
            RemoveEntry(root);
        }
    }

    // A suffix devoices the root's final dd to tt, which t -> 0 / a _ then deletes: padd-DEV surfaces as "pa".
    [TestCase(1)]
    [TestCase(2)]
    public void DeletionStar_AffixFeatureChangeMakesDeletedCopies(int deletionReapplications)
    {
        FeatureStruct voicelessAlveolarStop = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("alveolar")
            .Symbol("vd-")
            .Symbol("cont-")
            .Value;
        var delT = new RewriteRule
        {
            Name = "delT",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(voicelessAlveolarStop).Value,
        };
        delT.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "a")).Value,
            }
        );
        Morphophonemic.PhonologicalRules.Add(delT);

        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        FeatureStruct voiceless = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("vd-")
            .Value;
        var devoice = new AffixProcessRule
        {
            Id = "DEV",
            Name = "devoice_suffix",
            Gloss = "DEV",
        };
        devoice.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs =
                {
                    Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value,
                    Pattern<Word, ShapeNode>.New("2").Annotation(Character(Table3, "d")).Value,
                    Pattern<Word, ShapeNode>.New("3").Annotation(Character(Table3, "d")).Value,
                },
                Rhs =
                {
                    new CopyFromInput("1"),
                    new ModifyFromInput("2", voiceless),
                    new ModifyFromInput("3", voiceless),
                },
            }
        );
        Morphophonemic.MorphologicalRules.Add(devoice);

        LexEntry root = AddEntry("RPADD", Pos("N"), Morphophonemic, "padd");
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = deletionReapplications };
            Assert.That(Glosses(morpher.ParseWord("pa")), Does.Contain("RPADD DEV"));
        }
        finally
        {
            RemoveEntry(root);
        }
    }

    // patt + tak needs deleted t's on both sides of the compound boundary in "paak", and the compounding rule
    // matches each star once, so the place needs a star for each member.
    [TestCase(1)]
    [TestCase(2)]
    public void DeletionStar_CompoundMembersShareDeletedCopies(int deletionReapplications)
    {
        var delT = new RewriteRule
        {
            Name = "delT",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
        };
        delT.Subrules.Add(new RewriteSubrule());
        Morphophonemic.PhonologicalRules.Add(delT);

        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var compound = new CompoundingRule { Name = "compound" };
        compound.Subrules.Add(
            new CompoundingSubrule
            {
                HeadLhs = { Pattern<Word, ShapeNode>.New("head").Annotation(any).OneOrMore.Value },
                NonHeadLhs = { Pattern<Word, ShapeNode>.New("nonHead").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("head"), new CopyFromInput("nonHead") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(compound);

        var entries = new[]
        {
            AddEntry("RPATT", Pos("V"), Morphophonemic, "patt"),
            AddEntry("RTAK", Pos("N"), Morphophonemic, "tak"),
        };
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = deletionReapplications };
            Assert.That(Glosses(morpher.ParseWord("paak")), Does.Contain("RPATT RTAK"));
        }
        finally
        {
            foreach (LexEntry e in entries)
                RemoveEntry(e);
        }
    }

    // From 2 on, a one-segment deletion is unapplied with a star, so the number of deleted i's is unbounded.
    private static IEnumerable<TestCaseData> DeletionReapplicationCases()
    {
        yield return new TestCaseData(0, new[] { "TUKI" }).SetName("DeletionReapplicationsZero");
        yield return new TestCaseData(1, new[] { "TUKI", "TUIIKI", "TUIIIKI" }).SetName("DeletionReapplicationsOne");
        string[] all = { "TUKI", "TUIIKI", "TUIIIKI", "TUIIIIKI", "TUIIIIIIKI" };
        yield return new TestCaseData(2, all).SetName("DeletionReapplicationsTwo");
    }

    [TestCaseSource(nameof(DeletionReapplicationCases))]
    public void DeletionReapplicationsLimitHiatusDeletion(int deletionReapplications, string[] expected)
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("high+")
            .Value;
        var rule = new RewriteRule
        {
            Name = "prHiatusI",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "i")).Value,
        };
        rule.Subrules.Add(
            new RewriteSubrule { LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value }
        );
        Morphophonemic.PhonologicalRules.Add(rule);

        LexEntry tuki = AddEntry("TUKI", Pos("N"), Morphophonemic, "tuki");
        LexEntry tuiiki = AddEntry("TUIIKI", Pos("N"), Morphophonemic, "tuiiki");
        LexEntry tuiiiki = AddEntry("TUIIIKI", Pos("N"), Morphophonemic, "tuiiiki");
        LexEntry tuiiiiki = AddEntry("TUIIIIKI", Pos("N"), Morphophonemic, "tuiiiiki");
        LexEntry tuiiiiiiki = AddEntry("TUIIIIIIKI", Pos("N"), Morphophonemic, "tuiiiiiiki");
        LexEntry taiki = AddEntry("TAIKI", Pos("N"), Morphophonemic, "taiki");
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1) { DeletionReapplications = deletionReapplications };

            Assert.That(Glosses(morpher.ParseWord("tuki")), Is.EquivalentTo(expected));
            Assert.That(Glosses(morpher.ParseWord("tuiiki")), Is.Empty);
            Assert.That(Glosses(morpher.ParseWord("taiki")), Is.EquivalentTo(new[] { "TAIKI" }));
        }
        finally
        {
            RemoveEntry(tuki);
            RemoveEntry(tuiiki);
            RemoveEntry(tuiiiki);
            RemoveEntry(tuiiiiki);
            RemoveEntry(tuiiiiiiki);
            RemoveEntry(taiki);
        }
    }

    // RemoveRedundantDeletionUnapplications changes the outcome if a deletion rule
    // can apply to adjacent segments.
    [Test]
    public void DeletionNextToOptionalNode_WithRunOfDeletedSegments()
    {
        FeatureStruct vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Value;

        var r0 = new RewriteRule
        {
            Name = "r0",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "a")).Value,
        };
        r0.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
            }
        );
        var r1 = new RewriteRule
        {
            Name = "r1",
            ApplicationMode = RewriteApplicationMode.Simultaneous,
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "p")).Value,
        };
        r1.Subrules.Add(
            new RewriteSubrule
            {
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
            }
        );
        Morphophonemic.PhonologicalRules.Add(r0);

        LexEntry root = AddEntry("taai", Pos("N"), Morphophonemic, "taai");
        IEnumerable<string> Parse(int deletionReapplications, bool removeRedundant)
        {
            var morpher = new Morpher(TraceManager, Language, 1, 0, removeRedundant)
            {
                DeletionReapplications = deletionReapplications,
            };
            IEnumerable<string> glosses = Glosses(morpher.ParseWord("ti"));
            TestContext.Out.WriteLine("ANALYSES ti: " + string.Join(", ", glosses.OrderBy(g => g)));
            return glosses;
        }
        try
        {
            Assert.That(Parse(0, true), Does.Not.Contain("taai"));
            // A star stands for both a's whether or not r1 leaves an optional p between them.
            Assert.That(Parse(2, true), Does.Contain("taai"));
            Assert.That(Parse(2, false), Does.Contain("taai"));

            Morphophonemic.PhonologicalRules.Add(r1);
            // Accepted: the default drops taai here; deletion of adjacent segments is rare according to Andy Black.
            Assert.That(Parse(0, true), Does.Not.Contain("taai"));
            Assert.That(Parse(0, false), Does.Contain("taai"));
            Assert.That(Parse(2, true), Does.Contain("taai"));
            Assert.That(Parse(2, false), Does.Contain("taai"));
        }
        finally
        {
            RemoveEntry(root);
        }
    }

    [Test]
    public void DeletionNextToOptionalNode_KeepsVariableBindingFromLeftContext()
    {
        FeatureStruct cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Value;
        FeatureStruct alphaCons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Feature("vd")
            .EqualToVariable("a")
            .Value;

        var prD = new RewriteRule { Name = "prD", Lhs = Pattern<Word, ShapeNode>.New().Annotation(alphaCons).Value };
        prD.Subrules.Add(
            new RewriteSubrule
            {
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(cons).Optional.Annotation(alphaCons).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
            }
        );
        var prE = new RewriteRule
        {
            Name = "prE",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "g")).Value,
        };
        prE.Subrules.Add(
            new RewriteSubrule
            {
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "i")).Value,
            }
        );
        Morphophonemic.PhonologicalRules.Add(prD);
        Morphophonemic.PhonologicalRules.Add(prE);

        LexEntry tapti = AddEntry("tapti", Pos("N"), Morphophonemic, "tapti");
        LexEntry tapgi = AddEntry("tapgi", Pos("N"), Morphophonemic, "tapgi");
        try
        {
            var morpher = new Morpher(TraceManager, Language, 1);
            IEnumerable<string> glosses = Glosses(morpher.ParseWord("tapi"));
            TestContext.Out.WriteLine("ANALYSES tapi: " + string.Join(", ", glosses.OrderBy(g => g)));
            Assert.That(glosses, Does.Contain("tapti").And.Contain("tapgi"));
        }
        finally
        {
            RemoveEntry(tapti);
            RemoveEntry(tapgi);
        }
    }

    private FeatureStruct Pos(string symbol) => FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol(symbol).Value;

    private static IEnumerable<string> Glosses(IEnumerable<Word> words) =>
        words.Select(w => string.Join(" ", w.AllomorphsInMorphOrder.Select(a => a.Morpheme.Gloss))).ToList();

    private void RemoveEntry(LexEntry entry)
    {
        Morphophonemic.Entries.Remove(entry);
        Entries.Remove(entry.Gloss);
    }

    [Test]
    public void DisjunctiveRules()
    {
        var stop = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("cont-")
            .Value;
        var asp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("asp+")
            .Value;
        var unasp = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("asp-")
            .Value;
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var backRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Value;
        var highFrontVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Symbol("back-")
            .Value;
        var frontRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back-")
            .Symbol("round+")
            .Value;
        var frontRndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back-")
            .Symbol("round+")
            .Value;
        var backUnrnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("round-")
            .Value;
        var backUnrndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back+")
            .Symbol("round-")
            .Value;
        var frontUnrnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back-")
            .Symbol("round-")
            .Value;
        var frontUnrndVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("back-")
            .Symbol("round-")
            .Value;
        var p = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("cont-")
            .Symbol("vd-")
            .Symbol("asp-")
            .Symbol("bilabial")
            .Value;
        var vd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("vd+")
            .Value;
        var vowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Value;
        var voicelessStop = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("vd-")
            .Symbol("cont-")
            .Value;

        var disrule1 = new RewriteRule
        {
            Name = "disrule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(stop).Value,
        };
        Allophonic.PhonologicalRules.Add(disrule1);
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.LeftSideAnchor).Value,
            }
        );
        disrule1.Subrules.Add(new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(unasp).Value });

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("pʰip"), "41");

        disrule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value;
        disrule1.Subrules.Clear();
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(backRndVowel)
                    .Group(g => g.Annotation(cons).Annotation(highFrontVowel))
                    .LazyZeroOrMore.Annotation(cons)
                    .Value,
            }
        );
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(frontRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(frontRndVowel)
                    .Group(g => g.Annotation(cons).Annotation(highFrontVowel))
                    .LazyZeroOrMore.Annotation(cons)
                    .Value,
            }
        );
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backUnrnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(backUnrndVowel)
                    .Group(g => g.Annotation(cons).Annotation(highFrontVowel))
                    .LazyZeroOrMore.Annotation(cons)
                    .Value,
            }
        );
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(frontUnrnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>
                    .New()
                    .Annotation(frontUnrndVowel)
                    .Group(g => g.Annotation(cons).Annotation(highFrontVowel))
                    .LazyZeroOrMore.Annotation(cons)
                    .Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bububu"), "42", "43");

        disrule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(stop).Value;
        disrule1.Subrules.Clear();
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.LeftSideAnchor).Value,
            }
        );
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(unasp).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.RightSideAnchor).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("pʰip"), "41");

        disrule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(p).Value;
        disrule1.Subrules.Clear();
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(vd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(vowel).Value,
            }
        );
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                RightEnvironment = Pattern<Word, ShapeNode>.New().Annotation(HCFeatureSystem.RightSideAnchor).Value,
            }
        );

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bubu"), "46", "19");

        disrule1.Lhs = Pattern<Word, ShapeNode>.New().Annotation(voicelessStop).Value;
        disrule1.Subrules.Clear();
        disrule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(asp).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(voicelessStop).Value,
            }
        );
        disrule1.Subrules.Add(new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(unasp).Value });

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("ktʰb"), "49");
    }

    [Test]
    public void MultipleApplicationRules()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("round+")
            .Value;
        var i = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Symbol("back-")
            .Symbol("round-")
            .Value;
        var cons = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("voc-")
            .Value;

        var rule1 = new RewriteRule
        {
            Name = "rule1",
            ApplicationMode = RewriteApplicationMode.Simultaneous,
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
        };
        rule1.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(i).Annotation(cons).Value,
            }
        );
        Allophonic.PhonologicalRules.Add(rule1);

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("gigugu"), "44");

        rule1.ApplicationMode = RewriteApplicationMode.Iterative;

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("gigugi"), "44");
    }

    // Constraint<TData, TOffset> and Quantifier<TData, TOffset> are both direct subclasses of
    // PatternNode<TData, TOffset> (siblings, not related by inheritance). The DTD permits an
    // OptionalSegmentSequence (loaded as a Quantifier) anywhere a plain Segment/SimpleContext is
    // permitted in a PhoneticSequence, including as the target (Lhs) or replacement (Rhs) of a rewrite
    // rule -- not just in its environments. Before the fix, the rule specs assumed every top-level
    // Lhs/Rhs child was a Constraint and cast accordingly, so a DTD-legal Quantifier there crashed with
    // an unhandled InvalidCastException deep inside Morpher construction. These tests build such rules
    // directly (bypassing the XML loader, like the rest of this file) and confirm that constructing a
    // Morpher over them now fails fast with a clear, typed CompileException instead.
    [Test]
    public void QuantifierInTargetIsRejectedWithClearError()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;

        var rule = new RewriteRule
        {
            Name = "quantifierInLhs",
            // The Lhs is a single top-level Quantifier (an optional segment). The subrule has no Rhs
            // (a deletion, 0 children), so the Lhs/Rhs child counts intentionally differ: this steers
            // the analysis side to NarrowAnalysisRewriteRuleSpec, which does not cast its Lhs/Rhs
            // children eagerly, isolating the crash to SynthesisRewriteRuleSpec, which always validates
            // every Lhs child up front regardless of subrule shape.
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Optional.Value,
        };
        Allophonic.PhonologicalRules.Add(rule);
        rule.Subrules.Add(new RewriteSubrule());

        CompileException ex = Assert.Throws<CompileException>(() => new Morpher(TraceManager, Language));
        Exception innermost = Innermost(ex);
        Assert.That(innermost, Is.TypeOf<CompileException>());
        Assert.That(innermost.Message, Does.Contain("Quantifier"));
    }

    [Test]
    public void QuantifierInReplacementIsRejectedWithClearError()
    {
        var highVowel = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons-")
            .Symbol("voc+")
            .Symbol("high+")
            .Value;
        var backRnd = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("back+")
            .Symbol("round+")
            .Value;

        var rule = new RewriteRule
        {
            Name = "quantifierInRhs",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rule);
        rule.Subrules.Add(
            // Lhs and Rhs child counts match (1 == 1), so this exercises FeatureAnalysisRewriteRuleSpec,
            // which casts both the Lhs and Rhs children eagerly.
            new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(backRnd).Optional.Value }
        );

        // Before the fix, this already surfaced as a CompileException at the top level (an unrelated,
        // pre-existing catch-all in AnalysisStratumRule wraps *any* exception from compiling a
        // phonological rule), but its InnerException was a raw, uninformative InvalidCastException. The
        // fix replaces that with a clear, typed CompileException naming the unsupported construct.
        CompileException ex = Assert.Throws<CompileException>(() => new Morpher(TraceManager, Language));
        Exception innermost = Innermost(ex);
        Assert.That(innermost, Is.TypeOf<CompileException>());
        Assert.That(innermost.Message, Does.Contain("Quantifier"));
    }

    // Rewrite environments share DeepCloneExceptBoundaries with metathesis. A boundary-only alternative must
    // stay an empty one, so the environment still matches the boundary-free surface.
    [TestCase(1)]
    [TestCase(2)]
    public void BoundaryOnlyAlternativeInEnvironment_AnalysisUndoesSynthesis(int maxDegreeOfParallelism)
    {
        var rule = new RewriteRule
        {
            Name = "t-voicing",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "t")).Value,
        };
        Morphophonemic.PhonologicalRules.Add(rule);
        var alternatives = new Alternation<Word, ShapeNode>(
            new PatternNode<Word, ShapeNode>[]
            {
                new Constraint<Word, ShapeNode>(Character(Table3, "+")),
                new Constraint<Word, ShapeNode>(Character(Table3, "i")),
            }
        );
        rule.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "d")).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "a")).Value,
                RightEnvironment = new Pattern<Word, ShapeNode>(
                    new PatternNode<Word, ShapeNode>[] { new Quantifier<Word, ShapeNode>(1, 1, alternatives) }
                ),
            }
        );
        FeatureStruct noun = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("N").Value;
        LexEntry boundaryEntry = AddEntry("boundary", noun, Morphophonemic, "at+ka");
        LexEntry vowelEntry = AddEntry("vowel", noun, Morphophonemic, "atika");

        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism);
        Assert.That(
            morpher.GenerateWords(boundaryEntry, System.Array.Empty<Morpheme>(), new FeatureStruct()),
            Is.EquivalentTo(new[] { "adka" })
        );
        Assert.That(
            morpher.GenerateWords(vowelEntry, System.Array.Empty<Morpheme>(), new FeatureStruct()),
            Is.EquivalentTo(new[] { "adika" })
        );
        AssertMorphsEqual(morpher.ParseWord("adka"), "boundary");
        AssertMorphsEqual(morpher.ParseWord("adika"), "vowel");
    }

    private static Exception Innermost(Exception ex)
    {
        while (ex.InnerException != null)
            ex = ex.InnerException;
        return ex;
    }
}
