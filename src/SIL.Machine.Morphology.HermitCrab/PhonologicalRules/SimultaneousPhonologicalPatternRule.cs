using System;
using System.Collections.Generic;
using System.Linq;
using SIL.Extensions;
using SIL.Machine.Annotations;
using SIL.Machine.Matching;

namespace SIL.Machine.Morphology.HermitCrab.PhonologicalRules
{
    public class SimultaneousPhonologicalPatternRule : PhonologicalPatternRule
    {
        private readonly IPhonologicalPatternRuleSpec _ruleSpec;

        public SimultaneousPhonologicalPatternRule(
            IPhonologicalPatternRuleSpec ruleSpec,
            MatcherSettings<ShapeNode> matcherSettings
        )
            : base(ruleSpec, matcherSettings)
        {
            _ruleSpec = ruleSpec;
        }

        public override IEnumerable<Word> Apply(Word input)
        {
            var matches = new List<(Match<Word, ShapeNode>, PhonologicalSubruleMatch, ShapeNode[])>();
            foreach (Match<Word, ShapeNode> targetMatch in Matcher.AllMatches(input))
            {
                PhonologicalSubruleMatch srMatch;
                if (_ruleSpec.MatchSubrule(this, targetMatch, out srMatch))
                {
                    // A subclass may override the range-based ApplyRhs, so it must not take the node overload.
                    ShapeNode[] targetNodes =
                        srMatch.SubruleSpec.GetType() == typeof(FeatureSynthesisRewriteSubruleSpec)
                            ? FeatureSynthesisRewriteSubruleSpec.GetVisibleNodes(input, srMatch.Range).ToArray()
                            : null;
                    matches.Add((targetMatch, srMatch, targetNodes));
                }
            }

            foreach (
                (
                    Match<Word, ShapeNode> targetMatch,
                    PhonologicalSubruleMatch srMatch,
                    ShapeNode[] targetNodes
                ) in matches
            )
            {
                if (targetNodes != null)
                {
                    ((FeatureSynthesisRewriteSubruleSpec)srMatch.SubruleSpec).ApplyRhs(
                        targetMatch,
                        targetNodes,
                        srMatch.VariableBindings
                    );
                }
                else
                {
                    srMatch.SubruleSpec.ApplyRhs(targetMatch, srMatch.Range, srMatch.VariableBindings);
                }
            }

            return input.ToEnumerable();
        }
    }
}
