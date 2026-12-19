using System;
using System.Collections.Generic;
using System.Linq;
using SIL.Extensions;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;

namespace SIL.Machine.Morphology.HermitCrab.PhonologicalRules
{
    public class FeatureSynthesisRewriteSubruleSpec : SynthesisRewriteSubruleSpec
    {
        private readonly Pattern<Word, ShapeNode> _rhs;

        public FeatureSynthesisRewriteSubruleSpec(
            MatcherSettings<ShapeNode> matcherSettings,
            bool isIterative,
            RewriteSubrule subrule,
            int index
        )
            : base(matcherSettings, isIterative, subrule, index)
        {
            _rhs = subrule.Rhs;
        }

        public override void ApplyRhs(
            Match<Word, ShapeNode> targetMatch,
            Range<ShapeNode> range,
            VariableBindings varBindings
        )
        {
            ApplyRhs(targetMatch, GetVisibleNodes(targetMatch.Input, range), varBindings);
        }

        // A simultaneous rule passes the nodes visible when it collected the match, so a node that an overlapping
        // match of the same rule deletes first still takes its RHS slot.
        internal void ApplyRhs(
            Match<Word, ShapeNode> targetMatch,
            IEnumerable<ShapeNode> targetNodes,
            VariableBindings varBindings
        )
        {
            foreach (Tuple<ShapeNode, PatternNode<Word, ShapeNode>> tuple in targetNodes.Zip(_rhs.Children))
            {
                var constraints = (Constraint<Word, ShapeNode>)tuple.Item2;
                tuple.Item1.Annotation.FeatureStruct.PriorityUnion(constraints.FeatureStruct, varBindings);
                if (IsIterative)
                    tuple.Item1.SetDirty(true);
            }

            MarkSuccessfulApply(targetMatch.Input);
        }

        internal static IEnumerable<ShapeNode> GetVisibleNodes(Word input, Range<ShapeNode> range)
        {
            return input.Shape.GetNodes(range).Where(node => !node.IsDeleted());
        }
    }
}
