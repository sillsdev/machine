using NUnit.Framework;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public class EquivalentAllomorphTests : HermitCrabTestBase
{
    private readonly List<LexEntry> _addedEntries = [];

    private static FeatureStruct Any => FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

    [TearDown]
    public void RemoveAddedEntries()
    {
        foreach (LexEntry entry in _addedEntries)
            entry.Stratum.Entries.Remove(entry);
        _addedEntries.Clear();
    }

    [Test]
    public void ParseWord_HomographsExcludeDifferentMorphemes_KeepsEachExclusion()
    {
        LexEntry first = AddHomograph("mA", Morphophonemic);
        LexEntry second = AddHomograph("mB", Morphophonemic);
        AffixProcessRule c = AddRule("C", Suffix("d"));
        AffixProcessRule d = AddRule("D", Suffix("s"));
        first.MorphemeCoOccurrenceRules.Add(
            new MorphemeCoOccurrenceRule(ConstraintType.Exclude, [c], MorphCoOccurrenceAdjacency.Anywhere)
        );
        second.MorphemeCoOccurrenceRules.Add(
            new MorphemeCoOccurrenceRule(ConstraintType.Exclude, [d], MorphCoOccurrenceAdjacency.Anywhere)
        );

        Assert.Multiple(() =>
        {
            AssertParses("magd", "mB C (root mB)");
            AssertParses("mags", "mA D (root mA)");
        });
    }

    [Test]
    public void ParseWord_HomographsExcludeDifferentAllomorphs_KeepsEachExclusion()
    {
        LexEntry first = AddHomograph("mA", Morphophonemic);
        LexEntry second = AddHomograph("mB", Morphophonemic);
        AffixProcessRule c = AddRule("C", Suffix("d"));
        AffixProcessRule d = AddRule("D", Suffix("s"));
        first.PrimaryAllomorph.AllomorphCoOccurrenceRules.Add(
            new AllomorphCoOccurrenceRule(
                ConstraintType.Exclude,
                [c.Allomorphs[0]],
                MorphCoOccurrenceAdjacency.Anywhere
            )
        );
        second.PrimaryAllomorph.AllomorphCoOccurrenceRules.Add(
            new AllomorphCoOccurrenceRule(
                ConstraintType.Exclude,
                [d.Allomorphs[0]],
                MorphCoOccurrenceAdjacency.Anywhere
            )
        );

        Assert.Multiple(() =>
        {
            AssertParses("magd", "mB C (root mB)");
            AssertParses("mags", "mA D (root mA)");
        });
    }

    [Test]
    public void ParseWord_HomographsHaveSameNamedMprFeatures_KeepsFeaturesDistinct()
    {
        var firstFeature = new MprFeature { Name = "1" };
        var secondFeature = new MprFeature { Name = "1" };
        AddHomograph("mA", Morphophonemic).MprFeatures.Add(firstFeature);
        AddHomograph("mB", Morphophonemic).MprFeatures.Add(secondFeature);
        AffixProcessAllomorph suffix = Suffix("d");
        suffix.RequiredMprFeatures.Add(secondFeature);
        AddRule("C", suffix);

        AssertParses("magd", "mB C (root mB)");
    }

    [Test]
    public void ParseWord_RepeatedSuffixLosesMorphToTruncation_MatchesUnmergedParses()
    {
        AddRule("A", Suffix("d"), maxApplicationCount: 2);
        AddTruncationOfFinalD();

        AssertMergingKeepsParses("sagd");
    }

    [Test]
    public void ParseWord_EquivalentSuffixLosesMorphToTruncation_MatchesUnmergedParses()
    {
        AddRule("A", Suffix("d"));
        AddRule("B", Suffix("d"));
        AddTruncationOfFinalD();

        AssertMergingKeepsParses("sagd");
    }

    [Test]
    public void ParseWord_InfixSplitsHomograph_ReplacesEveryPieceOfRoot()
    {
        AddHomograph("mA", Morphophonemic);
        AddHomograph("mB", Morphophonemic);
        AddRule("INF", Infix("u"));

        AssertParses("muag", "mA INF mA (root mA)", "mB INF mB (root mB)");
    }

    [Test]
    public void AnalyzeWord_InfixSplitsHomograph_ListsEachRootOnce()
    {
        AddHomograph("mA", Morphophonemic);
        AddHomograph("mB", Morphophonemic);
        AddRule("INF", Infix("u"));

        var morpher = new Morpher(TraceManager, Language);
        IEnumerable<string> analyses = morpher
            .AnalyzeWord("muag")
            .Select(analysis => string.Join(" ", analysis.Morphemes.Cast<Morpheme>().Select(m => m.Gloss)));
        Assert.That(analyses, Is.EquivalentTo(new[] { "mA INF", "mB INF" }));
    }

    [Test]
    public void ParseWord_EquivalentCircumfixesBothApply_KeepsPiecesOfEachTogether()
    {
        AddRule("A", Circumfix("u", "d"));
        AddRule("B", Circumfix("u", "d"));

        AssertParses("uusagdd", "A B 32 B A (root 32)", "B A 32 A B (root 32)");
    }

    [Test]
    public void ParseWord_CompoundOfHomographs_ReplacesHeadAndNonHeadIndependently()
    {
        AddHomograph("mA", Allophonic);
        AddHomograph("mB", Allophonic);
        var compounding = new CompoundingRule { Name = "compounding" };
        compounding.Subrules.Add(
            new CompoundingSubrule
            {
                HeadLhs = { Pattern<Word, ShapeNode>.New("head").Annotation(Any).OneOrMore.Value },
                NonHeadLhs = { Pattern<Word, ShapeNode>.New("nonHead").Annotation(Any).OneOrMore.Value },
                Rhs = { new CopyFromInput("nonHead"), new InsertSegments(Table3, "+"), new CopyFromInput("head") },
            }
        );
        Allophonic.MorphologicalRules.Add(compounding);

        AssertParses("magmag", "mA mA (root mA)", "mA mB (root mB)", "mB mA (root mA)", "mB mB (root mB)");
    }

    private void AssertParses(string word, params string[] expected)
    {
        Assert.That(Parses(word, merge: false), Is.EquivalentTo(expected), $"{word}, merging off");
        Assert.That(Parses(word, merge: true), Is.EquivalentTo(expected), $"{word}, merging on");
    }

    private void AssertMergingKeepsParses(string word)
    {
        string[] unmerged = Parses(word, merge: false);
        Assert.That(unmerged, Is.Not.Empty);
        Assert.That(Parses(word, merge: true), Is.EquivalentTo(unmerged));
    }

    private string[] Parses(string word, bool merge)
    {
        var morpher = new Morpher(TraceManager, Language);
        // Any selector other than the default turns merging off.
        if (!merge)
            morpher.LexEntrySelector = _ => true;
        return [.. morpher.ParseWord(word).Select(Describe)];
    }

    private static string Describe(Word word)
    {
        IEnumerable<string> glosses = word.Morphs.Select(morph => word.GetAllomorph(morph).Morpheme.Gloss);
        return $"{string.Join(" ", glosses)} (root {word.RootAllomorph.Morpheme.Gloss})";
    }

    // The entry has no Id, as in grammars FieldWorks loads.
    private LexEntry AddHomograph(string gloss, Stratum stratum)
    {
        var entry = new LexEntry
        {
            Gloss = gloss,
            SyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        entry.Allomorphs.Add(new RootAllomorph(new Segments(stratum.CharacterDefinitionTable, "mag")));
        stratum.Entries.Add(entry);
        _addedEntries.Add(entry);
        return entry;
    }

    private AffixProcessRule AddRule(string gloss, AffixProcessAllomorph allomorph, int maxApplicationCount = 1)
    {
        var rule = new AffixProcessRule
        {
            Name = gloss,
            Gloss = gloss,
            MaxApplicationCount = maxApplicationCount,
        };
        rule.Allomorphs.Add(allomorph);
        Morphophonemic.MorphologicalRules.Add(rule);
        return rule;
    }

    private void AddTruncationOfFinalD()
    {
        AddRule(
            "TR",
            new AffixProcessAllomorph
            {
                Lhs =
                {
                    Pattern<Word, ShapeNode>.New("1").Annotation(Any).OneOrMore.Value,
                    Pattern<Word, ShapeNode>.New("2").Annotation(Character(Table3, "d")).Value,
                },
                Rhs = { new CopyFromInput("1") },
            }
        );
    }

    private AffixProcessAllomorph Suffix(string segments)
    {
        return new AffixProcessAllomorph
        {
            Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(Any).OneOrMore.Value },
            Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, segments) },
        };
    }

    private AffixProcessAllomorph Infix(string segments)
    {
        return new AffixProcessAllomorph
        {
            Lhs =
            {
                Pattern<Word, ShapeNode>.New("1").Annotation(Any).Value,
                Pattern<Word, ShapeNode>.New("2").Annotation(Any).OneOrMore.Value,
            },
            Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, segments), new CopyFromInput("2") },
        };
    }

    private AffixProcessAllomorph Circumfix(string prefix, string suffix)
    {
        return new AffixProcessAllomorph
        {
            Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(Any).OneOrMore.Value },
            Rhs = { new InsertSegments(Table3, prefix), new CopyFromInput("1"), new InsertSegments(Table3, suffix) },
        };
    }
}
