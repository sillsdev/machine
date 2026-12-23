using NUnit.Framework;
using SIL.Extensions;
using SIL.Machine.Annotations;
using SIL.Machine.DataStructures;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;

namespace SIL.Machine.Morphology.HermitCrab;

public class LexEntryTests : HermitCrabTestBase
{
    [Test]
    public void DisjunctiveAllomorphs()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        var edSuffix = new AffixProcessRule
        {
            Name = "ed_suffix",
            Gloss = "PAST",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        edSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+ɯd") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("bazɯd"), "disj PAST");
        Assert.That(morpher.ParseWord("batɯd"), Is.Empty);
        Assert.That(morpher.ParseWord("badɯd"), Is.Empty);
        Assert.That(morpher.ParseWord("basɯd"), Is.Empty);
        AssertMorphsEqual(morpher.ParseWord("bas"), "disj");
    }

    [Test]
    public void FreeFluctuation()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var d = FeatureStruct
            .New(Language.PhonologicalFeatureSystem)
            .Symbol(HCFeatureSystem.Segment)
            .Symbol("cons+")
            .Symbol("strident-")
            .Symbol("del_rel-")
            .Symbol("alveolar")
            .Symbol("nasal-")
            .Symbol("vd+")
            .Value;

        var edSuffix = new AffixProcessRule
        {
            Name = "ed_suffix",
            Gloss = "PAST",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        edSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+t") },
            }
        );
        edSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+"), new InsertSimpleContext(d) },
            }
        );
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("tazd"), "free PAST");
        AssertMorphsEqual(morpher.ParseWord("tast"), "free PAST");
        AssertMorphsEqual(morpher.ParseWord("tazt"), "free PAST");
        AssertMorphsEqual(morpher.ParseWord("tasd"), "free PAST");
    }

    [Test]
    public void StemNames()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        var edSuffix = new AffixProcessRule
        {
            Name = "ed_suffix",
            Gloss = "1",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
            OutSyntacticFeatureStruct = FeatureStruct
                .New(Language.SyntacticFeatureSystem)
                .Feature(Head)
                .EqualTo(head => head.Feature("pers").EqualTo("1"))
                .Value,
        };
        edSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+ɯd") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        var tSuffix = new AffixProcessRule
        {
            Name = "t_suffix",
            Gloss = "2",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
            OutSyntacticFeatureStruct = FeatureStruct
                .New(Language.SyntacticFeatureSystem)
                .Feature(Head)
                .EqualTo(head => head.Feature("pers").EqualTo("2"))
                .Value,
        };
        tSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+t") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(tSuffix);

        var sSuffix = new AffixProcessRule
        {
            Name = "s_suffix",
            Gloss = "3",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
            OutSyntacticFeatureStruct = FeatureStruct
                .New(Language.SyntacticFeatureSystem)
                .Feature(Head)
                .EqualTo(head => head.Feature("pers").EqualTo("3"))
                .Value,
        };
        sSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+s") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(sSuffix);

        var morpher = new Morpher(TraceManager, Language);

        AssertMorphsEqual(morpher.ParseWord("sanɯd"));
        AssertMorphsEqual(morpher.ParseWord("sant"));
        AssertMorphsEqual(morpher.ParseWord("sans"));
        AssertMorphsEqual(morpher.ParseWord("san"), "stemname");

        AssertMorphsEqual(morpher.ParseWord("sadɯd"), "stemname 1");
        AssertMorphsEqual(morpher.ParseWord("sadt"), "stemname 2");
        AssertMorphsEqual(morpher.ParseWord("sads"));
        AssertMorphsEqual(morpher.ParseWord("sad"));

        AssertMorphsEqual(morpher.ParseWord("sapɯd"), "stemname 1");
        AssertMorphsEqual(morpher.ParseWord("sapt"));
        AssertMorphsEqual(morpher.ParseWord("saps"), "stemname 3");
        AssertMorphsEqual(morpher.ParseWord("sap"));
    }

    [Test]
    public void BoundRootAllomorph()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        var edSuffix = new AffixProcessRule
        {
            Name = "ed_suffix",
            Gloss = "PAST",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        Morphophonemic.MorphologicalRules.Add(edSuffix);
        edSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+ɯd") },
            }
        );

        var morpher = new Morpher(TraceManager, Language);
        Assert.That(morpher.ParseWord("dag"), Is.Empty);
        AssertMorphsEqual(morpher.ParseWord("dagɯd"), "bound PAST");
    }

    [Test]
    public void CoOccurrenceRules()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        // Create co-occurence rule blocking sag +d
        // get sag root
        LexEntry sag = Language.Strata[0].Entries.ElementAt(6);
        // create +ed suffix
        Pattern<Word, ShapeNode> leftAnchor = Pattern<Word, ShapeNode>
            .New()
            .Annotation(HCFeatureSystem.LeftSideAnchor)
            .Value;
        var leftEnv = new AllomorphEnvironment(ConstraintType.Require, leftAnchor, null);
        sag.PrimaryAllomorph.Environments.Add(leftEnv);

        var edSuffix = new AffixProcessRule
        {
            Id = "PAST",
            Name = "ed_suffix",
            Gloss = "PAST",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        edSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+d") },
            }
        );
        Pattern<Word, ShapeNode> rightAnchor = Pattern<Word, ShapeNode>
            .New()
            .Annotation(HCFeatureSystem.RightSideAnchor)
            .Value;
        var rightEnv = new AllomorphEnvironment(ConstraintType.Require, null, rightAnchor);
        edSuffix.Allomorphs.First().Environments.Add(rightEnv);
        Morphophonemic.MorphologicalRules.Add(edSuffix);
        Allomorph sagAllo = sag.GetAllomorph(0);

        try
        {
            var morpher = new Morpher(TraceManager, Language);
            IEnumerable<Word> words = morpher.ApplyAnalysisAndLookup("sagd");
            Assert.That(words, Is.Not.Empty);

            // create co-occurence rule which blocks the analysis
            Allomorph edAllo = edSuffix.GetAllomorph(0);
            var other1 = new List<Allomorph> { edAllo };
            var rule1 = new AllomorphCoOccurrenceRule(
                ConstraintType.Exclude,
                other1,
                MorphCoOccurrenceAdjacency.Anywhere
            );
            sagAllo.AllomorphCoOccurrenceRules.Add(rule1);
            words = morpher.ApplyAnalysisAndLookup("sagd");
            Assert.That(words, Is.Empty);
        }
        finally
        {
            // Cleanup.
            sagAllo.AllomorphCoOccurrenceRules.Clear();
            sag.PrimaryAllomorph.Environments.Clear();
            edSuffix.Allomorphs.First().Environments.Clear();
        }
    }

    [Test]
    public void BoundAllomorphBeforeFreeAllomorph_FreeAllomorphStillParsesAndGenerates()
    {
        LexEntry entry = Entries["bound"];
        var dig = new RootAllomorph(new Segments(Table3, "dig"));
        entry.Allomorphs.Add(dig);
        try
        {
            var morpher = new Morpher(TraceManager, Language);
            AssertMorphsEqual(morpher.ParseWord("dig"), "bound");
            Assert.That(morpher.ParseWord("dag"), Is.Empty);
            Assert.That(
                morpher.GenerateWords(entry, System.Array.Empty<Morpheme>(), new FeatureStruct()),
                Is.EquivalentTo(new[] { "dig" })
            );
        }
        finally
        {
            entry.Allomorphs.Remove(dig);
        }
    }

    [Test]
    public void AllomorphEnvironments()
    {
        var vowel = FeatureStruct.New(Language.PhonologicalFeatureSystem).Symbol("voc+").Value;

        LexEntry headEntry = Entries["32"];
        Pattern<Word, ShapeNode> envPattern = Pattern<Word, ShapeNode>.New().Annotation(Character(Table3, "p")).Value;
        var env = new AllomorphEnvironment(ConstraintType.Require, null, envPattern);
        headEntry.PrimaryAllomorph.Environments.Add(env);

        var word = new Word(headEntry.PrimaryAllomorph, FeatureStruct.New().Value);

        ShapeNode node = word.Shape.Last;
        LexEntry nonHeadEntry = Entries["40"];
        word.Shape.AddRange(nonHeadEntry.PrimaryAllomorph.Segments.Shape.AsEnumerable().CloneItems());
        Annotation<ShapeNode> nonHeadMorph = word.MarkMorph(
            word.Shape.GetNodes(node.Next, word.Shape.Last),
            nonHeadEntry.PrimaryAllomorph,
            Word.RootMorphID
        );

        Assert.That(env.IsWordValid(word, word.GetMorphs(headEntry.PrimaryAllomorph).First()), Is.False);

        word.RemoveMorph(nonHeadMorph);

        nonHeadEntry = Entries["41"];
        word.Shape.AddRange(nonHeadEntry.PrimaryAllomorph.Segments.Shape.AsEnumerable().CloneItems());
        nonHeadMorph = word.MarkMorph(
            word.Shape.GetNodes(node.Next, word.Shape.Last),
            nonHeadEntry.PrimaryAllomorph,
            Word.RootMorphID
        );

        Assert.That(env.IsWordValid(word, word.GetMorphs(headEntry.PrimaryAllomorph).First()), Is.True);

        headEntry.PrimaryAllomorph.Environments.Clear();

        env = new AllomorphEnvironment(ConstraintType.Require, envPattern, null);
        headEntry.PrimaryAllomorph.Environments.Add(env);

        word.RemoveMorph(nonHeadMorph);

        node = word.Shape.First;
        nonHeadEntry = Entries["40"];
        word.Shape.AddRangeAfter(
            word.Shape.Begin,
            nonHeadEntry.PrimaryAllomorph.Segments.Shape.AsEnumerable().CloneItems()
        );
        nonHeadMorph = word.MarkMorph(
            word.Shape.GetNodes(word.Shape.First, node.Prev),
            nonHeadEntry.PrimaryAllomorph,
            Word.RootMorphID
        );

        Assert.That(env.IsWordValid(word, word.GetMorphs(headEntry.PrimaryAllomorph).First()), Is.False);

        word.RemoveMorph(nonHeadMorph);

        nonHeadEntry = Entries["41"];
        word.Shape.AddRangeAfter(
            word.Shape.Begin,
            nonHeadEntry.PrimaryAllomorph.Segments.Shape.AsEnumerable().CloneItems()
        );
        word.MarkMorph(
            word.Shape.GetNodes(word.Shape.First, node.Prev),
            nonHeadEntry.PrimaryAllomorph,
            Word.RootMorphID
        );

        Assert.That(env.IsWordValid(word, word.GetMorphs(headEntry.PrimaryAllomorph).First()), Is.True);

        headEntry.PrimaryAllomorph.Environments.Clear();
    }

    [Test]
    public void PartialEntry()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var nominalizer = new AffixProcessRule
        {
            Name = "nominalizer",
            Gloss = "NOM",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
            OutSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("N").Value,
        };
        nominalizer.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "v") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(nominalizer);

        var morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("pi"), "54");
        AssertMorphsEqual(morpher.ParseWord("piv"), "54 NOM");

        Morphophonemic.MorphologicalRules.Clear();

        var sSuffix = new AffixProcessRule
        {
            Name = "s_suffix",
            Gloss = "PAST",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        sSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "s") },
            }
        );

        var verbTemplate = new AffixTemplate
        {
            Name = "verb",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        verbTemplate.Slots.Add(new AffixTemplateSlot(sSuffix) { Optional = true });
        Morphophonemic.AffixTemplates.Add(verbTemplate);

        morpher = new Morpher(TraceManager, Language);
        AssertMorphsEqual(morpher.ParseWord("pi"), "54");
        AssertMorphsEqual(morpher.ParseWord("pis"));
    }
}
