using System.Collections.Generic;
using System.Linq;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;

namespace SIL.Machine.Morphology.HermitCrab.PhonologicalRules
{
    /// <summary>
    /// How many equal stars the unapplication of a one-segment deletion may leave at one place. A morphological
    /// rule matches a star at most once, so this is the number of deleted copies at a place that affixes can
    /// claim; a root can claim any number. It is 2 when the grammar has a compounding rule, whose members can
    /// each claim a copy at their boundary, or when a segment that some affix or realizational affix inserts
    /// could unify with the deletion target, after any feature changes by any rewrite rule of the grammar in
    /// any order, and 1 otherwise. Whatever cannot be summarised counts as unifying.
    /// </summary>
    internal class DeletionStarBound
    {
        public const int AffixCopies = 2;

        // Feature changes can combine into many variants; past this many the bound gives up and returns 2.
        private const int MaxInsertedVariants = 512;

        private readonly List<FeatureStruct> _inserted = new List<FeatureStruct>();
        private readonly List<(FeatureStruct Lhs, FeatureStruct Rhs, bool Replaces)> _changes =
            new List<(FeatureStruct, FeatureStruct, bool)>();
        private bool _unknown;
        private bool _compounds;

        public DeletionStarBound(Language lang)
        {
            foreach (Stratum stratum in lang.Strata)
            {
                IEnumerable<IMorphologicalRule> rules = stratum
                    .MorphologicalRules.Concat(stratum.AffixTemplates.SelectMany(t => t.Slots).SelectMany(s => s.Rules))
                    .Distinct();
                foreach (IMorphologicalRule rule in rules)
                    AddInsertedSegments(rule);
            }

            IEnumerable<IPhonologicalRule> prules = lang
                .Strata.SelectMany(s => s.PhonologicalRules)
                .Concat(lang.PhonologicalRules)
                .Distinct();
            foreach (IPhonologicalRule prule in prules)
                AddFeatureChanges(prule);

            if (!_unknown)
                CloseOverFeatureChanges();
        }

        public int GetStarsPerPlace(FeatureStruct target)
        {
            if (_unknown || _compounds)
                return AffixCopies;
            FeatureStruct general = WithoutVariables(target);
            return _inserted.Any(fs => fs.IsUnifiable(general)) ? AffixCopies : 1;
        }

        private void AddInsertedSegments(IMorphologicalRule rule)
        {
            IEnumerable<IList<MorphologicalOutputAction>> rhss;
            switch (rule)
            {
                case AffixProcessRule affixRule:
                    rhss = affixRule.Allomorphs.Select(a => a.Rhs);
                    break;
                case RealizationalAffixProcessRule realizationalRule:
                    rhss = realizationalRule.Allomorphs.Select(a => a.Rhs);
                    break;
                case CompoundingRule _:
                    _compounds = true;
                    return;
                default:
                    _unknown = true;
                    return;
            }

            foreach (MorphologicalOutputAction action in rhss.SelectMany(rhs => rhs))
            {
                switch (action)
                {
                    case InsertSegments insertSegments:
                        foreach (ShapeNode node in insertSegments.Segments.Shape)
                            AddInserted(node.Annotation.FeatureStruct);
                        break;
                    case InsertSimpleContext insertContext:
                        AddInserted(insertContext.SimpleContext.FeatureStruct);
                        break;
                    case CopyFromInput _:
                    case ModifyFromInput _:
                        break;
                    default:
                        _unknown = true;
                        break;
                }
            }
        }

        private void AddInserted(FeatureStruct fs)
        {
            if (!fs.TryGetValue(HCFeatureSystem.Type, out SymbolicFeatureValue type))
                _unknown = true;
            else if ((FeatureSymbol)type == HCFeatureSystem.Segment)
                AddVariant(WithoutVariables(fs));
        }

        private void AddFeatureChanges(IPhonologicalRule prule)
        {
            switch (prule)
            {
                case RewriteRule rule:
                    List<FeatureStruct> lhs = SegmentConstraints(rule.Lhs);
                    if (lhs == null)
                        return;
                    foreach (RewriteSubrule subrule in rule.Subrules)
                    {
                        List<FeatureStruct> rhs = SegmentConstraints(subrule.Rhs);
                        // Deletion adds no segment and epenthesis changes none that an affix inserted.
                        if (rhs == null || rhs.Count == 0 || lhs.Count == 0)
                            continue;
                        if (rhs.Count == lhs.Count)
                        {
                            for (int i = 0; i < lhs.Count; i++)
                                _changes.Add((lhs[i], rhs[i], false));
                        }
                        else
                        {
                            foreach (FeatureStruct l in lhs)
                            {
                                foreach (FeatureStruct r in rhs)
                                    _changes.Add((l, r, true));
                            }
                        }
                    }
                    break;
                case MetathesisRule _:
                    break;
                default:
                    _unknown = true;
                    break;
            }
        }

        private List<FeatureStruct> SegmentConstraints(Pattern<Word, ShapeNode> pattern)
        {
            var constraints = new List<FeatureStruct>();
            foreach (PatternNode<Word, ShapeNode> node in pattern.Children)
            {
                if (!(node is Constraint<Word, ShapeNode> constraint))
                {
                    _unknown = true;
                    return null;
                }
                if (constraint.Type() == HCFeatureSystem.Segment)
                    constraints.Add(constraint.FeatureStruct);
            }
            return constraints;
        }

        // A changed segment keeps every feature the change does not set, and loses its string representation
        // and any feature bound to a variable. A segment that a rule replaces becomes the rule's segment.
        private void CloseOverFeatureChanges()
        {
            for (int i = 0; i < _inserted.Count; i++)
            {
                FeatureStruct segment = _inserted[i];
                foreach ((FeatureStruct lhs, FeatureStruct rhs, bool replaces) in _changes)
                {
                    if (!segment.IsUnifiable(WithoutVariables(lhs)))
                        continue;

                    if (replaces)
                    {
                        AddVariant(WithoutVariables(rhs));
                        if (_unknown)
                            return;
                        continue;
                    }

                    FeatureStruct changed = segment.Clone();
                    changed.RemoveValue(HCFeatureSystem.StrRep);
                    foreach (Feature feature in rhs.Features)
                    {
                        if (rhs.GetValue(feature) is SimpleFeatureValue value && value.IsVariable)
                            changed.RemoveValue(feature);
                    }
                    changed.PriorityUnion(WithoutVariables(rhs));
                    AddVariant(changed);
                    if (_unknown)
                        return;
                }
            }
        }

        private void AddVariant(FeatureStruct fs)
        {
            if (_inserted.Any(existing => existing.ValueEquals(fs)))
                return;
            if (_inserted.Count >= MaxInsertedVariants)
            {
                _unknown = true;
                return;
            }
            fs.Freeze();
            _inserted.Add(fs);
        }

        private static FeatureStruct WithoutVariables(FeatureStruct fs)
        {
            FeatureStruct copy = fs.Clone();
            copy.RemoveVariables();
            return copy;
        }
    }
}
