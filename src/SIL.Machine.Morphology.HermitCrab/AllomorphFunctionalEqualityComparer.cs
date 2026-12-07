using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;
using SIL.ObjectModel;

namespace SIL.Machine.Morphology.HermitCrab
{
    internal sealed class AllomorphFunctionalEqualityComparer : IEqualityComparer<Allomorph>
    {
        public bool Equals(Allomorph x, Allomorph y)
        {
            return AllomorphEquals(x, y);
        }

        public int GetHashCode(Allomorph allomorph)
        {
            return AllomorphHashCode(allomorph);
        }

        private static bool AllomorphEquals(Allomorph x, Allomorph y)
        {
            if (ReferenceEquals(x, y))
                return true;
            if (x == null || y == null || x.GetType() != y.GetType())
                return false;

            if (
                x.Guessed != y.Guessed
                || !MorphemeEquals(x.Morpheme, y.Morpheme)
                || !new HashSet<AllomorphEnvironment>(x.Environments).SetEquals(y.Environments)
                || !PropertiesEqual(x.Properties, y.Properties)
                || !AllomorphCoOccurrenceRulesEqual(x.AllomorphCoOccurrenceRules, y.AllomorphCoOccurrenceRules)
            )
            {
                return false;
            }

            if (x is RootAllomorph xRoot)
            {
                RootAllomorph yRoot = (RootAllomorph)y;
                return SegmentsEqual(xRoot.Segments, yRoot.Segments)
                    && StemNamesEqual(xRoot.StemName, yRoot.StemName)
                    && xRoot.IsBound == yRoot.IsBound
                    && xRoot.IsPattern == yRoot.IsPattern;
            }

            if (x is AffixProcessAllomorph xAffix)
            {
                AffixProcessAllomorph yAffix = (AffixProcessAllomorph)y;
                return xAffix.ReduplicationHint == yAffix.ReduplicationHint
                    && xAffix.Lhs.SequenceEqual(yAffix.Lhs, FreezableEqualityComparer<Pattern<Word, ShapeNode>>.Default)
                    && xAffix.Rhs.Count == yAffix.Rhs.Count
                    && xAffix.Rhs.Zip(yAffix.Rhs, OutputActionsEqual).All(equal => equal)
                    && MprFeaturesEqual(xAffix.RequiredMprFeatures, yAffix.RequiredMprFeatures)
                    && MprFeaturesEqual(xAffix.ExcludedMprFeatures, yAffix.ExcludedMprFeatures)
                    && MprFeaturesEqual(xAffix.OutMprFeatures, yAffix.OutMprFeatures)
                    && FeatureStructsEqual(
                        xAffix.RequiredSyntacticFeatureStruct,
                        yAffix.RequiredSyntacticFeatureStruct
                    );
            }

            return false;
        }

        private static int AllomorphHashCode(Allomorph allomorph)
        {
            if (allomorph == null)
                return 0;

            int hashCode = allomorph.GetType().GetHashCode();
            hashCode = CombineHashCodes(hashCode, allomorph.Guessed.GetHashCode());
            hashCode = CombineHashCodes(hashCode, MorphemeHashCode(allomorph.Morpheme));
            hashCode = CombineHashCodes(
                hashCode,
                UnorderedHashCode(allomorph.Environments, item => item.GetHashCode())
            );
            hashCode = CombineHashCodes(hashCode, PropertiesHashCode(allomorph.Properties));
            hashCode = CombineHashCodes(
                hashCode,
                AllomorphCoOccurrenceRulesHashCode(allomorph.AllomorphCoOccurrenceRules)
            );

            if (allomorph is RootAllomorph root)
            {
                hashCode = CombineHashCodes(hashCode, SegmentsHashCode(root.Segments));
                hashCode = CombineHashCodes(hashCode, StemNameHashCode(root.StemName));
                hashCode = CombineHashCodes(hashCode, root.IsBound.GetHashCode());
                hashCode = CombineHashCodes(hashCode, root.IsPattern.GetHashCode());
            }
            else if (allomorph is AffixProcessAllomorph affix)
            {
                hashCode = CombineHashCodes(hashCode, affix.ReduplicationHint.GetHashCode());
                hashCode = CombineHashCodes(
                    hashCode,
                    SequenceHashCode(
                        affix.Lhs,
                        pattern => FreezableEqualityComparer<Pattern<Word, ShapeNode>>.Default.GetHashCode(pattern)
                    )
                );
                hashCode = CombineHashCodes(hashCode, SequenceHashCode(affix.Rhs, OutputActionHashCode));
                hashCode = CombineHashCodes(hashCode, MprFeaturesHashCode(affix.RequiredMprFeatures));
                hashCode = CombineHashCodes(hashCode, MprFeaturesHashCode(affix.ExcludedMprFeatures));
                hashCode = CombineHashCodes(hashCode, MprFeaturesHashCode(affix.OutMprFeatures));
                hashCode = CombineHashCodes(hashCode, FeatureStructHashCode(affix.RequiredSyntacticFeatureStruct));
            }

            return hashCode;
        }

        private static bool MorphemicRuleValuesEqual(MorphemicMorphologicalRule x, MorphemicMorphologicalRule y)
        {
            return x.IsTemplateRule == y.IsTemplateRule && x.IsCliticRule == y.IsCliticRule;
        }

        private static int MorphemicRuleHashCode(MorphemicMorphologicalRule rule)
        {
            int hashCode = StringHashCode(rule.Name);
            hashCode = CombineHashCodes(hashCode, rule.IsTemplateRule.GetHashCode());
            return CombineHashCodes(hashCode, rule.IsCliticRule.GetHashCode());
        }

        private static bool StrataEqual(Stratum x, Stratum y)
        {
            return ReferenceEquals(x, y)
                || (
                    x != null
                    && y != null
                    && StringComparer.Ordinal.Equals(x.Name, y.Name)
                    && x.Depth == y.Depth
                    && x.MorphologicalRuleOrder == y.MorphologicalRuleOrder
                    && StringComparer.Ordinal.Equals(x.CharacterDefinitionTable.Name, y.CharacterDefinitionTable.Name)
                );
        }

        private static int StratumHashCode(Stratum stratum)
        {
            if (stratum == null)
                return 0;

            int hashCode = StringHashCode(stratum.Name);
            hashCode = CombineHashCodes(hashCode, stratum.Depth.GetHashCode());
            hashCode = CombineHashCodes(hashCode, stratum.MorphologicalRuleOrder.GetHashCode());
            return CombineHashCodes(hashCode, StringHashCode(stratum.CharacterDefinitionTable.Name));
        }

        private static bool PropertiesEqual(IDictionary<string, object> x, IDictionary<string, object> y)
        {
            return x.Count == y.Count
                && x.All(kvp =>
                    y.TryGetValue(kvp.Key, out object value) && (kvp.Key == "ID" || Equals(kvp.Value, value))
                );
        }

        private static int PropertiesHashCode(IDictionary<string, object> properties)
        {
            return UnorderedHashCode(
                properties,
                kvp => CombineHashCodes(StringHashCode(kvp.Key), kvp.Key == "ID" ? 0 : kvp.Value?.GetHashCode() ?? 0)
            );
        }

        private static bool FeatureStructsEqual(FeatureStruct x, FeatureStruct y)
        {
            return ReferenceEquals(x, y) || (x != null && y != null && x.ValueEquals(y));
        }

        private static int FeatureStructHashCode(FeatureStruct featureStruct)
        {
            if (featureStruct == null)
                return 0;
            featureStruct.Freeze();
            return FreezableEqualityComparer<FeatureStruct>.Default.GetHashCode(featureStruct);
        }

        private static bool SegmentsEqual(Segments x, Segments y)
        {
            return ReferenceEquals(x, y)
                || (
                    x != null
                    && y != null
                    && StringComparer.Ordinal.Equals(x.Representation, y.Representation)
                    && StringComparer.Ordinal.Equals(x.CharacterDefinitionTable.Name, y.CharacterDefinitionTable.Name)
                    && x.Shape.ValueEquals(y.Shape)
                );
        }

        private static int SegmentsHashCode(Segments segments)
        {
            if (segments == null)
                return 0;

            int hashCode = StringHashCode(segments.Representation);
            hashCode = CombineHashCodes(hashCode, StringHashCode(segments.CharacterDefinitionTable.Name));
            return CombineHashCodes(hashCode, FreezableEqualityComparer<Shape>.Default.GetHashCode(segments.Shape));
        }

        private static bool StemNamesEqual(StemName x, StemName y)
        {
            if (ReferenceEquals(x, y))
                return true;
            if (
                x == null
                || y == null
                || !StringComparer.Ordinal.Equals(x.Name, y.Name)
                || x.Regions.Count != y.Regions.Count
            )
                return false;

            return x.Regions.All(region => y.Regions.Any(other => region.ValueEquals(other)));
        }

        private static int StemNameHashCode(StemName stemName)
        {
            if (stemName == null)
                return 0;

            int hashCode = StringHashCode(stemName.Name);
            return CombineHashCodes(
                hashCode,
                UnorderedHashCode(
                    stemName.Regions,
                    region => FreezableEqualityComparer<FeatureStruct>.Default.GetHashCode(region)
                )
            );
        }

        private static bool MprFeaturesEqual(IEnumerable<MprFeature> x, IEnumerable<MprFeature> y)
        {
            List<MprFeature> xFeatures = x.ToList();
            List<MprFeature> yFeatures = y.ToList();
            return xFeatures.Count == yFeatures.Count
                && xFeatures.All(feature => yFeatures.Any(other => MprFeaturesEqual(feature, other)));
        }

        private static bool MprFeaturesEqual(MprFeature x, MprFeature y)
        {
            return StringComparer.Ordinal.Equals(x.Name, y.Name)
                && StringComparer.Ordinal.Equals(x.Group?.Name, y.Group?.Name)
                && (x.Group == null) == (y.Group == null)
                && (x.Group == null || (x.Group.MatchType == y.Group.MatchType && x.Group.Output == y.Group.Output));
        }

        private static int MprFeaturesHashCode(IEnumerable<MprFeature> features)
        {
            return UnorderedHashCode(features, MprFeatureHashCode);
        }

        private static bool FeaturesEqual(IEnumerable<Feature> x, IEnumerable<Feature> y)
        {
            List<Feature> xFeatures = x.ToList();
            List<Feature> yFeatures = y.ToList();
            return xFeatures.Count == yFeatures.Count
                && xFeatures.All(feature =>
                    yFeatures.Any(other => StringComparer.Ordinal.Equals(feature.ID, other.ID))
                );
        }

        private static int FeaturesHashCode(IEnumerable<Feature> features)
        {
            return UnorderedHashCode(features, feature => StringHashCode(feature.ID));
        }

        private static int MprFeatureHashCode(MprFeature feature)
        {
            int hashCode = StringHashCode(feature.Name);
            if (feature.Group != null)
            {
                hashCode = CombineHashCodes(hashCode, StringHashCode(feature.Group.Name));
                hashCode = CombineHashCodes(hashCode, feature.Group.MatchType.GetHashCode());
                hashCode = CombineHashCodes(hashCode, feature.Group.Output.GetHashCode());
            }
            return hashCode;
        }

        private static bool OutputActionsEqual(MorphologicalOutputAction x, MorphologicalOutputAction y)
        {
            if (ReferenceEquals(x, y))
                return true;
            if (
                x == null
                || y == null
                || x.GetType() != y.GetType()
                || !StringComparer.Ordinal.Equals(x.PartName, y.PartName)
            )
                return false;

            if (x is CopyFromInput)
                return true;
            if (x is InsertSegments xInsert)
                return SegmentsEqual(xInsert.Segments, ((InsertSegments)y).Segments);
            if (x is InsertSimpleContext xSimpleContext)
                return FeatureStructsEqual(
                    xSimpleContext.SimpleContext.FeatureStruct,
                    ((InsertSimpleContext)y).SimpleContext.FeatureStruct
                );
            if (x is ModifyFromInput xModify)
                return FeatureStructsEqual(
                    xModify.SimpleContext.FeatureStruct,
                    ((ModifyFromInput)y).SimpleContext.FeatureStruct
                );
            return false;
        }

        private static int OutputActionHashCode(MorphologicalOutputAction action)
        {
            if (action == null)
                return 0;

            int hashCode = action.GetType().GetHashCode();
            hashCode = CombineHashCodes(hashCode, StringHashCode(action.PartName));
            if (action is InsertSegments insert)
                return CombineHashCodes(hashCode, SegmentsHashCode(insert.Segments));
            if (action is InsertSimpleContext insertSimpleContext)
                return CombineHashCodes(
                    hashCode,
                    FeatureStructHashCode(insertSimpleContext.SimpleContext.FeatureStruct)
                );
            if (action is ModifyFromInput modify)
                return CombineHashCodes(hashCode, FeatureStructHashCode(modify.SimpleContext.FeatureStruct));
            return hashCode;
        }

        private static bool AllomorphCoOccurrenceRulesEqual(
            IEnumerable<AllomorphCoOccurrenceRule> x,
            IEnumerable<AllomorphCoOccurrenceRule> y
        )
        {
            List<AllomorphCoOccurrenceRule> xRules = x.ToList();
            List<AllomorphCoOccurrenceRule> yRules = y.ToList();
            return xRules.Count == yRules.Count
                && xRules.All(rule => yRules.Any(other => AllomorphCoOccurrenceRulesEqual(rule, other)));
        }

        private static bool AllomorphCoOccurrenceRulesEqual(AllomorphCoOccurrenceRule x, AllomorphCoOccurrenceRule y)
        {
            return x.Type == y.Type
                && x.Adjacency == y.Adjacency
                && x.Others.Count() == y.Others.Count()
                && x.Others.Zip(y.Others, (left, right) => AllomorphReferencesEqual(left, right)).All(equal => equal);
        }

        private static bool AllomorphReferencesEqual(Allomorph x, Allomorph y)
        {
            return ReferenceEquals(x, y)
                || (
                    x != null
                    && y != null
                    && x.Index == y.Index
                    && StringComparer.Ordinal.Equals(x.Morpheme?.Id, y.Morpheme?.Id)
                );
        }

        private static int AllomorphCoOccurrenceRulesHashCode(IEnumerable<AllomorphCoOccurrenceRule> rules)
        {
            return UnorderedHashCode(
                rules,
                rule =>
                {
                    int hashCode = CombineHashCodes(rule.Type.GetHashCode(), rule.Adjacency.GetHashCode());
                    return CombineHashCodes(hashCode, SequenceHashCode(rule.Others, AllomorphReferenceHashCode));
                }
            );
        }

        private static int AllomorphReferenceHashCode(Allomorph allomorph)
        {
            return allomorph == null
                ? 0
                : CombineHashCodes(StringHashCode(allomorph.Morpheme?.Id), allomorph.Index.GetHashCode());
        }

        internal sealed class MorphemeFunctionalEqualityComparer : IEqualityComparer<Morpheme>
        {
            public bool Equals(Morpheme x, Morpheme y)
            {
                return MorphemeEquals(x, y);
            }

            public int GetHashCode(Morpheme morpheme)
            {
                return MorphemeHashCode(morpheme);
            }
        }

        private static bool MorphemeEquals(Morpheme x, Morpheme y)
        {
            if (ReferenceEquals(x, y))
                return true;
            if (x == null || y == null || x.GetType() != y.GetType())
                return false;

            if (
                !StringComparer.Ordinal.Equals(x.Category, y.Category)
                || x.IsPartial != y.IsPartial
                || x.MorphemeType != y.MorphemeType
                || !StrataEqual(x.Stratum, y.Stratum)
                || !PropertiesEqual(x.Properties, y.Properties)
                || !MorphemeCoOccurrenceRulesEqual(x.MorphemeCoOccurrenceRules, y.MorphemeCoOccurrenceRules)
            )
            {
                return false;
            }

            if (x is LexEntry xEntry)
            {
                LexEntry yEntry = (LexEntry)y;
                return MprFeaturesEqual(xEntry.MprFeatures, yEntry.MprFeatures)
                    && FeatureStructsEqual(xEntry.SyntacticFeatureStruct, yEntry.SyntacticFeatureStruct)
                    && StringComparer.Ordinal.Equals(xEntry.Family?.Name, yEntry.Family?.Name);
            }

            if (x is AffixProcessRule xRule)
            {
                AffixProcessRule yRule = (AffixProcessRule)y;
                return MorphemicRuleValuesEqual(xRule, yRule)
                    && xRule.MaxApplicationCount == yRule.MaxApplicationCount
                    && FeatureStructsEqual(xRule.RequiredSyntacticFeatureStruct, yRule.RequiredSyntacticFeatureStruct)
                    && FeatureStructsEqual(xRule.OutSyntacticFeatureStruct, yRule.OutSyntacticFeatureStruct)
                    && StemNamesEqual(xRule.RequiredStemName, yRule.RequiredStemName)
                    && FeaturesEqual(xRule.ObligatorySyntacticFeatures, yRule.ObligatorySyntacticFeatures)
                    && xRule.Blockable == yRule.Blockable;
            }

            if (x is RealizationalAffixProcessRule xRealizationalRule)
            {
                RealizationalAffixProcessRule yRealizationalRule = (RealizationalAffixProcessRule)y;
                return MorphemicRuleValuesEqual(xRealizationalRule, yRealizationalRule)
                    && xRealizationalRule.Blockable == yRealizationalRule.Blockable
                    && FeatureStructsEqual(
                        xRealizationalRule.RequiredSyntacticFeatureStruct,
                        yRealizationalRule.RequiredSyntacticFeatureStruct
                    )
                    && FeatureStructsEqual(
                        xRealizationalRule.RealizationalFeatureStruct,
                        yRealizationalRule.RealizationalFeatureStruct
                    );
            }

            return false;
        }

        private static int MorphemeHashCode(Morpheme morpheme)
        {
            if (morpheme == null)
                return 0;

            int hashCode = morpheme.GetType().GetHashCode();
            hashCode = CombineHashCodes(hashCode, StringHashCode(morpheme.Category));
            hashCode = CombineHashCodes(hashCode, morpheme.IsPartial.GetHashCode());
            hashCode = CombineHashCodes(hashCode, morpheme.MorphemeType.GetHashCode());
            hashCode = CombineHashCodes(hashCode, StratumHashCode(morpheme.Stratum));
            hashCode = CombineHashCodes(hashCode, PropertiesHashCode(morpheme.Properties));
            hashCode = CombineHashCodes(
                hashCode,
                MorphemeCoOccurrenceRulesHashCode(morpheme.MorphemeCoOccurrenceRules)
            );

            if (morpheme is LexEntry entry)
            {
                hashCode = CombineHashCodes(hashCode, MprFeaturesHashCode(entry.MprFeatures));
                hashCode = CombineHashCodes(hashCode, FeatureStructHashCode(entry.SyntacticFeatureStruct));
                hashCode = CombineHashCodes(hashCode, StringHashCode(entry.Family?.Name));
            }
            else if (morpheme is AffixProcessRule rule)
            {
                hashCode = CombineHashCodes(hashCode, MorphemicRuleHashCode(rule));
                hashCode = CombineHashCodes(hashCode, rule.MaxApplicationCount.GetHashCode());
                hashCode = CombineHashCodes(hashCode, FeatureStructHashCode(rule.RequiredSyntacticFeatureStruct));
                hashCode = CombineHashCodes(hashCode, FeatureStructHashCode(rule.OutSyntacticFeatureStruct));
                hashCode = CombineHashCodes(hashCode, StemNameHashCode(rule.RequiredStemName));
                hashCode = CombineHashCodes(hashCode, FeaturesHashCode(rule.ObligatorySyntacticFeatures));
                hashCode = CombineHashCodes(hashCode, rule.Blockable.GetHashCode());
            }
            else if (morpheme is RealizationalAffixProcessRule realizationalRule)
            {
                hashCode = CombineHashCodes(hashCode, MorphemicRuleHashCode(realizationalRule));
                hashCode = CombineHashCodes(hashCode, realizationalRule.Blockable.GetHashCode());
                hashCode = CombineHashCodes(
                    hashCode,
                    FeatureStructHashCode(realizationalRule.RequiredSyntacticFeatureStruct)
                );
                hashCode = CombineHashCodes(
                    hashCode,
                    FeatureStructHashCode(realizationalRule.RealizationalFeatureStruct)
                );
            }

            return hashCode;
        }

        private static bool MorphemeCoOccurrenceRulesEqual(
            IEnumerable<MorphemeCoOccurrenceRule> x,
            IEnumerable<MorphemeCoOccurrenceRule> y
        )
        {
            List<MorphemeCoOccurrenceRule> xRules = x.ToList();
            List<MorphemeCoOccurrenceRule> yRules = y.ToList();
            return xRules.Count == yRules.Count
                && xRules.All(rule => yRules.Any(other => MorphemeCoOccurrenceRulesEqual(rule, other)));
        }

        private static bool MorphemeCoOccurrenceRulesEqual(MorphemeCoOccurrenceRule x, MorphemeCoOccurrenceRule y)
        {
            return x.Type == y.Type
                && x.Adjacency == y.Adjacency
                && x.Others.Count() == y.Others.Count()
                && x.Others.Zip(y.Others, (left, right) => StringComparer.Ordinal.Equals(left?.Id, right?.Id))
                    .All(equal => equal);
        }

        private static int MorphemeCoOccurrenceRulesHashCode(IEnumerable<MorphemeCoOccurrenceRule> rules)
        {
            return UnorderedHashCode(
                rules,
                rule =>
                {
                    int hashCode = CombineHashCodes(rule.Type.GetHashCode(), rule.Adjacency.GetHashCode());
                    return CombineHashCodes(
                        hashCode,
                        SequenceHashCode(rule.Others, morpheme => StringHashCode(morpheme?.Id))
                    );
                }
            );
        }

        private static int SequenceHashCode<T>(IEnumerable<T> values, Func<T, int> getHashCode)
        {
            int hashCode = 17;
            foreach (T value in values)
                hashCode = CombineHashCodes(hashCode, getHashCode(value));
            return hashCode;
        }

        private static int UnorderedHashCode<T>(IEnumerable<T> values, Func<T, int> getHashCode)
        {
            int hashCode = 0;
            foreach (T value in values)
                hashCode ^= getHashCode(value);
            return hashCode;
        }

        private static int CombineHashCodes(int left, int right)
        {
            return left * 31 + right;
        }

        private static int StringHashCode(string value)
        {
            return value == null ? 0 : StringComparer.Ordinal.GetHashCode(value);
        }
    }
}
