using NUnit.Framework;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;

namespace SIL.Machine.Morphology.HermitCrab.PhonologicalRules;

public class SimultaneousRuleSubclassTests : HermitCrabTestBase
{
    [Test]
    public void Apply_SubclassOverridesApplyRhs_CallsTheOverride()
    {
        var settings = new MatcherSettings<ShapeNode>
        {
            Filter = ann => ann.Type() == HCFeatureSystem.Segment && !ann.IsDeleted(),
            UseDefaults = true,
        };
        FeatureStruct anySegment = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var subrule = new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(anySegment).Value };
        var subruleSpec = new RecordingSubruleSpec(settings, subrule);
        var rule = new SimultaneousPhonologicalPatternRule(
            new SingleSubruleSpec(Pattern<Word, ShapeNode>.New().Annotation(anySegment).Value, subruleSpec),
            settings
        );

        rule.Apply(new Word(Surface, Surface.CharacterDefinitionTable.Segment("sag"))).ToArray();

        Assert.That(subruleSpec.ApplyRhsCalls, Is.EqualTo(3));
    }

    private class RecordingSubruleSpec(MatcherSettings<ShapeNode> settings, RewriteSubrule subrule)
        : FeatureSynthesisRewriteSubruleSpec(settings, false, subrule, 0)
    {
        public int ApplyRhsCalls { get; private set; }

        public override void ApplyRhs(
            Match<Word, ShapeNode> targetMatch,
            Range<ShapeNode> range,
            VariableBindings varBindings
        )
        {
            ApplyRhsCalls++;
        }
    }

    private class SingleSubruleSpec(Pattern<Word, ShapeNode> pattern, IPhonologicalPatternSubruleSpec subruleSpec)
        : IPhonologicalPatternRuleSpec
    {
        public Pattern<Word, ShapeNode> Pattern { get; } = pattern;

        public bool MatchSubrule(
            PhonologicalPatternRule rule,
            Match<Word, ShapeNode> match,
            out PhonologicalSubruleMatch subruleMatch
        )
        {
            subruleMatch = new PhonologicalSubruleMatch(subruleSpec, match.Range, match.VariableBindings);
            return true;
        }
    }
}
