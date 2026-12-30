using System.Collections.Concurrent;
using NUnit.Framework;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;
using SIL.Machine.Morphology.HermitCrab.PhonologicalRules;
using SIL.Machine.Rules;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public class MorpherTests : HermitCrabTestBase
{
    [Test]
    public void AnalyzeWord_CanAnalyze_ReturnsCorrectAnalysis()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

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
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        var morpher = new Morpher(TraceManager, Language);

        Assert.That(
            morpher.AnalyzeWord("sagd"),
            Is.EquivalentTo(new[] { new WordAnalysis(new IMorpheme[] { Entries["32"], edSuffix }, 0, "V") })
        );
    }

    [Test]
    public void AnalyzeWord_MaxAlternatives()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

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
        Morphophonemic.MorphologicalRules.Add(edSuffix);
        var gSuffix = new AffixProcessRule
        {
            Id = "PAST",
            Name = "g_suffix",
            Gloss = "PAST",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        gSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+g") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(gSuffix);

        var morpher = new Morpher(TraceManager, Language, 0, 1);

        Assert.Throws<MaxAlternativesExceededException>(() => morpher.AnalyzeWord("sagd"));
    }

    [Test]
    public void AnalyzeWord_CanAnalyzeLinear_ReturnsCorrectAnalysis()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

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
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        // Adding rules shouldn't block sagd analysis when Linear.
        var tSuffix = new AffixProcessRule
        {
            Id = "PLURAL",
            Name = "t_suffix",
            Gloss = "PLURAL",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("N").Value,
        };
        tSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+t") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(tSuffix);

        // Add a phonological rule so that "sagd" becomes "sag[dt]" during unapplication.
        // This is to verify that unapplication works correctly.
        var rule1 = new RewriteRule
        {
            Name = "rule1",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "t")).Value,
        };
        rule1.Subrules.Add(
            new RewriteSubrule { Rhs = Pattern<Word, ShapeNode>.New().Annotation(Character(Table1, "d")).Value }
        );
        Morphophonemic.PhonologicalRules.Add(rule1);

        SetRuleOrder(MorphologicalRuleOrder.Linear);
        var morpher = new Morpher(TraceManager, Language);

        Assert.That(
            morpher.AnalyzeWord("sagd"),
            Is.EquivalentTo(new[] { new WordAnalysis(new IMorpheme[] { Entries["32"], edSuffix }, 0, "V") })
        );
    }

    [Test]
    public void ParseWord_UnblockedRealizationalRuleMatchesOwnOutput_DoesNotHang()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        LexEntry entry = AddEntry(
            "realtest",
            FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
            Morphophonemic,
            "zag"
        );
        entry.MprFeatures.Add(Latinate);

        var realRule = new RealizationalAffixProcessRule { Name = "real_rule", Gloss = "REAL" };
        realRule.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "d") },
            }
        );
        realRule.Allomorphs[0].RequiredMprFeatures.Add(Latinate);
        Morphophonemic.MorphologicalRules.Add(realRule);

        SetRuleOrder(MorphologicalRuleOrder.Linear);
        var morpher = new Morpher(TraceManager, Language);

        Word[]? output = null;
        bool completed = Task.Run(() => output = morpher.ParseWord("zag").ToArray()).Wait(TimeSpan.FromSeconds(10));

        Assert.That(
            completed,
            Is.True,
            "ParseWord did not return: the realizational rule reapplied to its own output without bound."
        );
        AssertMorphsEqual(output!, "realtest");
    }

    [Test]
    public void AnalyzeWord_CannotAnalyze_ReturnsEmptyEnumerable()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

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
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        var morpher = new Morpher(TraceManager, Language);

        Assert.That(morpher.AnalyzeWord("sagt"), Is.Empty);
    }

    [Test]
    public void AnalyzeWord_CannotAnalyzeDueToAllomorphCooccurenceFailure_ReturnsEmptyEnumerable()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        // Create co-occurence rule blocking sag +d
        // get sag root
        var sag = Language.Strata[0].Entries.ElementAt(6);
        // create +ed suffix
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
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        var edAllo = edSuffix.GetAllomorph(0);

        // create co-occurence rule which blocks the analysis
        var other1 = new List<Allomorph> { edAllo };
        var rule1 = new AllomorphCoOccurrenceRule(ConstraintType.Exclude, other1, MorphCoOccurrenceAdjacency.Anywhere);
        var sagAllo = sag.GetAllomorph(0);
        sagAllo.AllomorphCoOccurrenceRules.Add(rule1);
        var morpher = new Morpher(TraceManager, Language);

        Assert.That(morpher.AnalyzeWord("sagd"), Is.Empty);

        // In FLEx, clitics occur as both a stem and an affix.
        // LT-22156 notes that they can be ignored when they occur in a co-occurrence rule
        // FLEx produces two rules for the key morpheme, one with the "other" using an affix and one using a stem
        // Now create co-occurence rule blocking sag =d
        var syntacticFeatSys = new SyntacticFeatureSystem();
        syntacticFeatSys.AddPartsOfSpeech(
            new FeatureSymbol("N", "Noun"),
            new FeatureSymbol("V", "Verb"),
            new FeatureSymbol("TV", "Transitive Verb"),
            new FeatureSymbol("IV", "Intransitive Verb"),
            new FeatureSymbol("A", "Adjective")
        );
        syntacticFeatSys.Freeze();
        AddEntry("dEnclitic", FeatureStruct.New(syntacticFeatSys).Symbol("V").Value, Morphophonemic, "d");
        var edEnclitic = Language.Strata[0].Entries.ElementAt(42);
        var edEncliticAllo = edEnclitic.GetAllomorph(0);
        var other2 = new List<Allomorph> { edEncliticAllo };
        var rule2 = new AllomorphCoOccurrenceRule(ConstraintType.Exclude, other2, MorphCoOccurrenceAdjacency.Anywhere);
        sagAllo.AllomorphCoOccurrenceRules.Add(rule2);

        Assert.That(morpher.AnalyzeWord("sagd"), Is.Empty);
    }

    [Test]
    public void AnalyzeWord_CannotAnalyzeDueToMorphemeCooccurenceFailure_ReturnsEmptyEnumerable()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        // Create co-occurence rule blocking sag +d
        // get sag root
        var sag = Language.Strata[0].Entries.ElementAt(6);
        // create +ed suffix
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
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        // create co-occurence rule which blocks the analysis
        var other1 = new List<Morpheme> { edSuffix };
        var rule1 = new MorphemeCoOccurrenceRule(ConstraintType.Exclude, other1, MorphCoOccurrenceAdjacency.Anywhere);
        sag.MorphemeCoOccurrenceRules.Add(rule1);
        var morpher = new Morpher(TraceManager, Language);

        Assert.That(morpher.AnalyzeWord("sagd"), Is.Empty);

        // In FLEx, clitics occur as both a stem and an affix.
        // LT-22156 notes that they can be ignored when they occur in a co-occurrence rule
        // FLEx produces two rules for the key morpheme, one with the "other" using an affix and one using a stem
        // Now create co-occurence rule blocking sag =d
        var syntacticFeatSys = new SyntacticFeatureSystem();
        syntacticFeatSys.AddPartsOfSpeech(
            new FeatureSymbol("N", "Noun"),
            new FeatureSymbol("V", "Verb"),
            new FeatureSymbol("TV", "Transitive Verb"),
            new FeatureSymbol("IV", "Intransitive Verb"),
            new FeatureSymbol("A", "Adjective")
        );
        syntacticFeatSys.Freeze();
        AddEntry("dEnclitic", FeatureStruct.New(syntacticFeatSys).Symbol("V").Value, Morphophonemic, "d");
        var edEnclitic = Language.Strata[0].Entries.ElementAt(42);
        var other2 = new List<Morpheme> { edEnclitic };
        var rule2 = new MorphemeCoOccurrenceRule(ConstraintType.Exclude, other2, MorphCoOccurrenceAdjacency.Anywhere);
        sag.MorphemeCoOccurrenceRules.Add(rule2);

        Assert.That(morpher.AnalyzeWord("sagd"), Is.Empty);
    }

    [Test]
    public void AnalyzeWord_CanGuess_ReturnsCorrectAnalysis()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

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
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        var naturalClass = new NaturalClass(new FeatureStruct()) { Name = "Any" };
        Morphophonemic.CharacterDefinitionTable.AddNaturalClass(naturalClass);
        AddEntry("pattern", new FeatureStruct(), Morphophonemic, "[Any]*");

        var morpher = new Morpher(TraceManager, Language);

        Assert.That(morpher.AnalyzeWord("gag"), Is.Empty);
        Assert.That(morpher.AnalyzeWord("gagd"), Is.Empty);
        var analyses = morpher.AnalyzeWord("gag", true).ToList();
        Assert.That(analyses[0].ToString(), Is.EquivalentTo("[*gag]"));
        var analyses2 = morpher.AnalyzeWord("gagd", true).ToList();
        Assert.That(analyses2[0].ToString(), Is.EquivalentTo("[*gag ed_suffix]"));
    }

    [Test]
    public void GenerateWords_CanGenerate_ReturnsCorrectWord()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        var siPrefix = new AffixProcessRule
        {
            Id = "3SG",
            Name = "si_prefix",
            Gloss = "3SG",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        siPrefix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new InsertSegments(Table3, "si+"), new CopyFromInput("1") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(siPrefix);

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
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+ɯd") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(edSuffix);

        var morpher = new Morpher(TraceManager, Language);

        var analysis = new WordAnalysis(new IMorpheme[] { siPrefix, Entries["33"], edSuffix }, 1, "V");

        string[] words = morpher.GenerateWords(analysis).ToArray();
        Assert.That(words, Is.EquivalentTo(new[] { "sisasɯd" }));
    }

    [TestCase(0, "32 PL PAST", "sagds")]
    [TestCase(2, "1SG 3SG 32", "disisag")]
    [TestCase(2, "1SG 3SG 32 PL PAST", "disisagds")]
    [TestCase(2, "1SG INF1 32", "duisag")]
    [TestCase(0, "32 INF1 INF2", "suiag")]
    [TestCase(0, "32 INF2 INF1", "siuag")]
    [TestCase(1, "CIRC 32 PAST", "kisagds", "kisagsd")]
    [TestCase(1, "1SG 32 RED", "disagdisag", "disagsag")]
    public void GenerateWords_AnalyzedWord_GeneratesEveryWordWithThatAnalysis(
        int rootIndex,
        string morphemes,
        params string[] words
    )
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes(morphemes);
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(morphemes.Split(' ').Select(m => lookup[m]), rootIndex, "V");

        foreach (string word in words)
            Assert.That(morpher.AnalyzeWord(word), Does.Contain(analysis));
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(words));
    }

    [Test]
    public void GenerateWords_MetathesisSwapsPrefixes_GeneratesAnalyzedWord()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("S D 32");
        Morphophonemic.PhonologicalRules.Add(
            new MetathesisRule
            {
                Pattern = Pattern<Word, ShapeNode>
                    .New()
                    .Group("1", group => group.Annotation(Character(Table3, "d")))
                    .Annotation(Character(Table3, "+"))
                    .Range(0, 1)
                    .Group("2", group => group.Annotation(Character(Table3, "s")))
                    .Value,
                LeftSwitchName = "2",
                RightSwitchName = "1",
            }
        );
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(new[] { lookup["S"], lookup["D"], lookup["32"] }, 2, "V");

        Assert.That(morpher.AnalyzeWord("sdsag"), Does.Contain(analysis));
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sdsag" }));
    }

    [TestCase(1, "Z 32", "sag")]
    [TestCase(1, "TRUNC 32", "sa")]
    [TestCase(0, "32 1SG", "disag")]
    [TestCase(1, "PL 32 1SG", "disagd")]
    public void GenerateWords_NeitherOrderFits_GeneratesAsBefore(int rootIndex, string morphemes, string word)
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes(morphemes);
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(morphemes.Split(' ').Select(m => lookup[m]), rootIndex, "V");

        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { word }));
    }

    [Test]
    public void GenerateWords_TruncationFitsBothOrders_GeneratesBothWords()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("TRUNC PL");
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(new[] { lookup["32"], lookup["TRUNC"], lookup["PL"] }, 0, "V");

        Assert.That(morpher.AnalyzeWord("sag"), Does.Contain(analysis));
        Assert.That(morpher.AnalyzeWord("sad"), Does.Contain(analysis));
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sag", "sad" }));
    }

    [Test]
    public void GenerateWords_BlockedAffix_GeneratesTheRelative()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("PAST");
        var past = (AffixProcessRule)lookup["PAST"];
        past.OutSyntacticFeatureStruct = FeatureStruct
            .New(Language.SyntacticFeatureSystem)
            .Feature(Head)
            .EqualTo(head => head.Feature("tense").EqualTo("past"))
            .Value;
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(new IMorpheme[] { Entries["bl1"], past }, 0, "V");

        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sau" }));
    }

    [TestCase("32 RZERO", "sag")]
    [TestCase("32 PL PAST RZERO", "sagds")]
    public void GenerateWords_RealizationalAffixDoesNotApply_IsNotRequired(string morphemes, string word)
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes(morphemes);
        var realizational = new RealizationalAffixProcessRule
        {
            Name = "RZERO",
            Gloss = "RZERO",
            RealizationalFeatureStruct = FeatureStruct
                .New(Language.SyntacticFeatureSystem)
                .Feature(Head)
                .EqualTo(head => head.Feature("tense").EqualTo("past"))
                .Value,
        };
        realizational.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs =
                {
                    Pattern<Word, ShapeNode>
                        .New("1")
                        .Annotation(FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value)
                        .OneOrMore.Value,
                },
                Rhs = { new CopyFromInput("1") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(realizational);
        lookup.Add("RZERO", realizational);
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(morphemes.Split(' ').Select(m => lookup[m]), 0, "V");

        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { word }));
    }

    [Test]
    public void GenerateWords_InnerAffixBlocksAndNeitherOrderFits_GeneratesAsBefore()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("PL PAST");
        var past = (AffixProcessRule)lookup["PAST"];
        past.OutSyntacticFeatureStruct = FeatureStruct
            .New(Language.SyntacticFeatureSystem)
            .Feature(Head)
            .EqualTo(head => head.Feature("tense").EqualTo("past"))
            .Value;
        // Applied first, PL gives the stem a feature the relative lacks, so PAST would not block.
        var plural = (AffixProcessRule)lookup["PL"];
        plural.Blockable = false;
        plural.OutSyntacticFeatureStruct = FeatureStruct
            .New(Language.SyntacticFeatureSystem)
            .Feature(Head)
            .EqualTo(head => head.Feature("pers").EqualTo("2"))
            .Value;
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(new[] { Entries["bl1"], past, lookup["PL"] }, 0, "V");

        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sids" }));
    }

    [Test]
    public void GenerateWords_AffixListedTwice_DropsUnparsedOutermostAndFallsBackToEarlier()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("32 PL PAST");
        ((AffixProcessRule)lookup["PL"]).MaxApplicationCount = 2;
        var counting = new CountingTraceManager();
        var morpher = new Morpher(counting, Language);
        var analysis = new WordAnalysis(new[] { lookup["32"], lookup["PL"], lookup["PL"], lookup["PAST"] }, 0, "V");

        // AllomorphsInMorphOrder deduplicates PL, so neither sagsdd nor sagdds parses back to this analysis.
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sagsdd" }));
        Assert.That(counting.AnalyzeWordCalls, Is.EqualTo(2));
    }

    [TestCase(3, "1SG Z INF1 32 Y PL")]
    [TestCase(3, "1SG Y INF1 32 Z PL")]
    public void GenerateWords_ZeroAffixesAroundInfix_KeepsBothParsedWords(int rootIndex, string morphemes)
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("1SG INF1 PL Z");
        var zeroY = new AffixProcessRule
        {
            Id = "Y",
            Name = "Y",
            Gloss = "Y",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
        };
        zeroY.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs =
                {
                    Pattern<Word, ShapeNode>
                        .New("1")
                        .Annotation(FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value)
                        .OneOrMore.Value,
                },
                Rhs = { new CopyFromInput("1") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(zeroY);
        lookup["Y"] = zeroY;
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(morphemes.Split(' ').Select(m => lookup[m]), rootIndex, "V");

        Assert.That(morpher.AnalyzeWord("duisagd"), Does.Contain(analysis));
        Assert.That(morpher.AnalyzeWord("disuagd"), Does.Contain(analysis));
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "duisagd", "disuagd" }));
    }

    [TestCase("33 PAST TRUNC PL")]
    [TestCase("33 PL TRUNC PAST")]
    public void GenerateWords_TruncatedSuffixPair_KeepsBothParsedWords(string morphemes)
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("PAST TRUNC PL");
        lookup["33"] = Entries["33"];
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(morphemes.Split(' ').Select(m => lookup[m]), 0, "V");

        Assert.That(morpher.AnalyzeWord("sass"), Does.Contain(analysis));
        Assert.That(morpher.AnalyzeWord("sasd"), Does.Contain(analysis));
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sass", "sasd" }));
    }

    [Test]
    public void GenerateWords_TruncatedSuffixBeforeSuffix_KeepsParsedWord()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        AffixProcessRule AddSuffix(string name, bool truncate, string insert)
        {
            var allo = new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1") },
            };
            if (truncate)
                allo.Lhs.Add(Pattern<Word, ShapeNode>.New("2").Annotation(any).Value);
            else
                allo.Rhs.Add(new InsertSegments(Table3, insert));
            var rule = new AffixProcessRule
            {
                Id = name,
                Name = name,
                Gloss = name,
                RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
            };
            rule.Allomorphs.Add(allo);
            Morphophonemic.MorphologicalRules.Add(rule);
            return rule;
        }

        AffixProcessRule d = AddSuffix("D", false, "+d");
        AffixProcessRule cut = AddSuffix("CUT", true, "");
        AffixProcessRule s = AddSuffix("S", false, "+s");
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(new IMorpheme[] { Entries["32"], d, cut, s }, 0, "V");

        Assert.That(morpher.AnalyzeWord("sags"), Does.Contain(analysis));
        Assert.That(morpher.GenerateWords(analysis), Does.Contain("sags"));
    }

    [Test]
    public void GenerateWords_NonZeroRealizationalAffix_AppliesInOutermostAndDropsUnparsedEarlier()
    {
        var realizational = new RealizationalAffixProcessRule
        {
            Id = "RSUF",
            Name = "RSUF",
            Gloss = "RSUF",
            RealizationalFeatureStruct = FeatureStruct
                .New(Language.SyntacticFeatureSystem)
                .Feature(Head)
                .EqualTo(head => head.Feature("tense").EqualTo("past"))
                .Value,
        };
        realizational.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs =
                {
                    Pattern<Word, ShapeNode>
                        .New("1")
                        .Annotation(FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value)
                        .OneOrMore.Value,
                },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+d") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(realizational);
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(new IMorpheme[] { Entries["32"], realizational }, 0, "V");

        Assert.That(morpher.AnalyzeWord("sagd"), Does.Contain(analysis));
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sagd" }));
    }

    [Test]
    public void GenerateWords_NonZeroRealizationalAffixWithPrefix_AppliesInOutermostAndKeepsParsedWord()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("1SG");
        var realizational = new RealizationalAffixProcessRule
        {
            Id = "RSUF",
            Name = "RSUF",
            Gloss = "RSUF",
            RealizationalFeatureStruct = FeatureStruct
                .New(Language.SyntacticFeatureSystem)
                .Feature(Head)
                .EqualTo(head => head.Feature("tense").EqualTo("past"))
                .Value,
        };
        realizational.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs =
                {
                    Pattern<Word, ShapeNode>
                        .New("1")
                        .Annotation(FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value)
                        .OneOrMore.Value,
                },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+d") },
            }
        );
        Morphophonemic.MorphologicalRules.Add(realizational);
        var morpher = new Morpher(TraceManager, Language);
        var analysis = new WordAnalysis(new IMorpheme[] { lookup["1SG"], Entries["32"], realizational }, 1, "V");

        Assert.That(morpher.AnalyzeWord("disagd"), Does.Contain(analysis));
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "disagd" }));
    }

    [Test]
    public void GenerateWords_HeadFirstCompoundWrongOrder_DropsOutermostAndFallsBackToEarlier()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var compounding = new CompoundingRule { Name = "compound", MaxApplicationCount = 2 };
        compounding.Subrules.Add(
            new CompoundingSubrule
            {
                HeadLhs = { Pattern<Word, ShapeNode>.New("head").Annotation(any).OneOrMore.Value },
                NonHeadLhs = { Pattern<Word, ShapeNode>.New("nonHead").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("head"), new InsertSegments(Table3, "+"), new CopyFromInput("nonHead") },
            }
        );
        Allophonic.MorphologicalRules.Add(compounding);
        var counting = new CountingTraceManager();
        var morpher = new Morpher(counting, Language) { MaxStemCount = 3 };
        var analysis = new WordAnalysis(new IMorpheme[] { Entries["8"], Entries["5"], Entries["41"] }, 2, "V");

        // Head-first compounding puts root 41 (pip) first, so Earlier gives pipdatpʰut and Outermost gives pippʰutdat.
        // Neither parses back to [8 5 *41], so pippʰutdat is dropped and fallback returns Earlier.
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "pipdatpʰut" }));
        Assert.That(counting.AnalyzeWordCalls, Is.EqualTo(2));
    }

    [Test]
    public void GenerateWords_SinglePassFastPath_DoesNotParseBack()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("1SG PL");
        var counting = new CountingTraceManager();
        var morpher = new Morpher(counting, Language);

        var singleSuffix = new WordAnalysis(new[] { lookup["32"], lookup["PL"] }, 0, "V");
        Assert.That(morpher.GenerateWords(singleSuffix), Is.EquivalentTo(new[] { "sagd" }));
        Assert.That(counting.GenerateWordsCalls, Is.EqualTo(1));
        Assert.That(counting.AnalyzeWordCalls, Is.EqualTo(0));

        counting.Reset();
        var oneEach = new WordAnalysis(new[] { lookup["1SG"], lookup["32"], lookup["PL"] }, 1, "V");
        Assert.That(morpher.GenerateWords(oneEach), Is.EquivalentTo(new[] { "disagd" }));
        Assert.That(counting.GenerateWordsCalls, Is.EqualTo(2));
        Assert.That(counting.AnalyzeWordCalls, Is.EqualTo(0));
    }

    [Test]
    public void GenerateWords_OutermostSubsetOfEarlier_DoesNotParseBack()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("PL");
        ((AffixProcessRule)lookup["PL"]).MaxApplicationCount = 2;
        var counting = new CountingTraceManager();
        var morpher = new Morpher(counting, Language);
        var analysis = new WordAnalysis(new[] { lookup["32"], lookup["PL"], lookup["PL"] }, 0, "V");

        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sagdd" }));
        Assert.That(counting.GenerateWordsCalls, Is.EqualTo(2));
        Assert.That(counting.AnalyzeWordCalls, Is.EqualTo(0));
    }

    [Test]
    public void GenerateWords_ParseBackHitsMaxAlternatives_KeepsCandidates()
    {
        Dictionary<string, IMorpheme> lookup = AddAffixes("PL PAST");
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1, maxAlternatives: 1);
        var analysis = new WordAnalysis(new[] { lookup["32"], lookup["PL"], lookup["PAST"] }, 0, "V");

        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { "sagsd", "sagds" }));
    }

    private sealed class CountingTraceManager : ITraceManager
    {
        public bool IsTracing { get; set; } = true;
        public int GenerateWordsCalls { get; private set; }
        public int AnalyzeWordCalls { get; private set; }

        public void Reset()
        {
            GenerateWordsCalls = 0;
            AnalyzeWordCalls = 0;
        }

        public object GenerateWords(Language lang)
        {
            GenerateWordsCalls++;
            return new object();
        }

        public void AnalyzeWord(Language lang, Word input)
        {
            AnalyzeWordCalls++;
        }

        public void BeginUnapplyStratum(Stratum stratum, Word input) { }

        public void EndUnapplyStratum(Stratum stratum, Word output) { }

        public void PhonologicalRuleUnapplied(IPhonologicalRule rule, int subruleIndex, Word input, Word output) { }

        public void PhonologicalRuleNotUnapplied(IPhonologicalRule rule, int subruleIndex, Word input) { }

        public void BeginUnapplyTemplate(AffixTemplate template, Word input) { }

        public void EndUnapplyTemplate(
            AffixTemplate template,
            Word output,
            bool unapplied,
            FailureReason reason,
            object failureObj
        ) { }

        public void MorphologicalRuleUnapplied(IMorphologicalRule rule, int subruleIndex, Word input, Word output) { }

        public void MorphologicalRuleNotUnapplied(IMorphologicalRule rule, int subruleIndex, Word input) { }

        public void CompoundingRuleNotUnapplied(
            IMorphologicalRule rule,
            int subruleIndex,
            Word input,
            FailureReason reason,
            object failureObj
        ) { }

        public void CompoundingRuleNotApplied(
            IMorphologicalRule rule,
            int subruleIndex,
            Word input,
            FailureReason reason,
            object failureObj
        ) { }

        public void LexicalLookup(Stratum stratum, Word input) { }

        public void SynthesizeWord(Language lang, Word input) { }

        public void BeginApplyStratum(Stratum stratum, Word input) { }

        public void NonFinalTemplateAppliedLast(Stratum stratum, Word word) { }

        public void ApplicableTemplatesNotApplied(Stratum stratum, Word word) { }

        public void EndApplyStratum(Stratum stratum, Word output) { }

        public void PhonologicalRuleApplied(IPhonologicalRule rule, int subruleIndex, Word input, Word output) { }

        public void PhonologicalRuleNotApplied(
            IPhonologicalRule rule,
            int subruleIndex,
            Word input,
            FailureReason reason,
            object failureObj
        ) { }

        public void BeginApplyTemplate(AffixTemplate template, Word input) { }

        public void EndApplyTemplate(AffixTemplate template, Word output, bool applied) { }

        public void MorphologicalRuleApplied(IMorphologicalRule rule, int subruleIndex, Word input, Word output) { }

        public void MorphologicalRuleNotApplied(
            IMorphologicalRule rule,
            int subruleIndex,
            Word input,
            FailureReason reason,
            object failureObj
        ) { }

        public void Blocked(IHCRule rule, Word output) { }

        public void Successful(Language lang, Word word) { }

        public void Failed(Language lang, Word word, FailureReason reason, Allomorph allomorph, object failureObj) { }
    }

    [TestCase("pʰutdatpip", 0, "5 8 41")]
    [TestCase("datpʰutpip", 2, "8 5 41", true)]
    [TestCase("pʰutdatpips", 0, "5 8 41 PAST")]
    [TestCase("pʰutpips", 0, "5 41 PAST")]
    public void GenerateWords_Compound_GeneratesOnlyThatWord(
        string word,
        int rootIndex,
        string morphemes,
        bool headLast = false
    )
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var head = new CopyFromInput("head");
        var nonHead = new CopyFromInput("nonHead");
        var compounding = new CompoundingRule { Name = "compound", MaxApplicationCount = 2 };
        compounding.Subrules.Add(
            new CompoundingSubrule
            {
                HeadLhs = { Pattern<Word, ShapeNode>.New("head").Annotation(any).OneOrMore.Value },
                NonHeadLhs = { Pattern<Word, ShapeNode>.New("nonHead").Annotation(any).OneOrMore.Value },
                Rhs = { headLast ? nonHead : head, new InsertSegments(Table3, "+"), headLast ? head : nonHead },
            }
        );
        Allophonic.MorphologicalRules.Add(compounding);
        var suffix = new AffixProcessRule { Name = "PAST", Gloss = "PAST" };
        suffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+s") },
            }
        );
        Allophonic.MorphologicalRules.Add(suffix);
        var morpher = new Morpher(TraceManager, Language) { MaxStemCount = 3 };
        var analysis = new WordAnalysis(
            morphemes.Split(' ').Select(m => m == "PAST" ? (IMorpheme)suffix : Entries[m]),
            rootIndex,
            "N"
        );

        Assert.That(morpher.AnalyzeWord(word).Select(a => a.ToString()), Does.Contain(analysis.ToString()));
        Assert.That(morpher.GenerateWords(analysis), Is.EquivalentTo(new[] { word }));
    }

    private Dictionary<string, IMorpheme> AddAffixes(string morphemes)
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        // In a right-hand side a number copies that part of the stem and a string is inserted.
        var affixes = new (string Gloss, int Parts, object[] Rhs)[]
        {
            ("1SG", 1, new object[] { "di+", 1 }),
            ("3SG", 1, new object[] { "si+", 1 }),
            ("PL", 1, new object[] { 1, "+d" }),
            ("PAST", 1, new object[] { 1, "+s" }),
            ("INF1", 2, new object[] { 1, "u", 2 }),
            ("INF2", 2, new object[] { 1, "i", 2 }),
            ("CIRC", 1, new object[] { "ki+", 1, "+d" }),
            ("RED", 1, new object[] { 1, "+", 1 }),
            ("D", 1, new object[] { "d+", 1 }),
            ("S", 1, new object[] { "s+", 1 }),
            ("B", 1, new object[] { "bu+", 1 }),
            ("Z", 1, new object[] { 1 }),
            ("TRUNC", -2, new object[] { 1 }),
        };

        var lookup = new Dictionary<string, IMorpheme> { ["32"] = Entries["32"] };
        foreach ((string gloss, int parts, object[] rhs) in affixes)
        {
            if (!morphemes.Split(' ').Contains(gloss))
                continue;
            var allomorph = new AffixProcessAllomorph();
            if (parts == 2)
                allomorph.Lhs.Add(Pattern<Word, ShapeNode>.New("1").Annotation(any).Value);
            string stem = parts == 2 ? "2" : "1";
            allomorph.Lhs.Add(Pattern<Word, ShapeNode>.New(stem).Annotation(any).OneOrMore.Value);
            // A negative part count is a truncation of the last segment.
            if (parts < 0)
                allomorph.Lhs.Add(Pattern<Word, ShapeNode>.New("2").Annotation(any).Value);
            foreach (object action in rhs)
            {
                allomorph.Rhs.Add(
                    action is int part ? new CopyFromInput(part.ToString()) : new InsertSegments(Table3, (string)action)
                );
            }
            var rule = new AffixProcessRule
            {
                Id = gloss,
                Name = gloss,
                Gloss = gloss,
                RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
            };
            rule.Allomorphs.Add(allomorph);
            Morphophonemic.MorphologicalRules.Add(rule);
            lookup.Add(gloss, rule);
        }
        return lookup;
    }

    [Test]
    public void GenerateWords_CannotGenerate_ReturnsEmptyEnumerable()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;

        var edSuffix = new AffixProcessRule
        {
            Id = "PL",
            Name = "ed_suffix",
            Gloss = "PL",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("N").Value,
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

        var analysis = new WordAnalysis(new IMorpheme[] { Entries["32"], edSuffix }, 0, "V");
        Assert.That(morpher.GenerateWords(analysis), Is.Empty);
    }

    [Test]
    public void TestMatchNodesWithPattern()
    {
        Morpher morpher = new Morpher(TraceManager, Language);
        Feature feat1 = new StringFeature("1");
        Feature feat2 = new StringFeature("2");
        FeatureValue valueA = new StringFeatureValue("A");
        FeatureValue valueB = new StringFeatureValue("B");
        FeatureStruct fs1A = new FeatureStruct();
        FeatureStruct fs2B = new FeatureStruct();
        fs1A.AddValue(feat1, valueA);
        fs2B.AddValue(feat2, valueB);

        // Test feature matching.
        List<ShapeNode> nodesfs1A = new List<ShapeNode> { new ShapeNode(fs1A) };
        List<ShapeNode> nodesfs2B = new List<ShapeNode> { new ShapeNode(fs2B) };
        var fs1A2B = morpher.MatchNodesWithPattern(nodesfs1A, nodesfs2B);
        Assert.That(
            fs1A2B.ToList()[0][0].Annotation.FeatureStruct.GetValue(feat1).ToString(),
            Is.EqualTo(valueA.ToString())
        );
        Assert.That(
            fs1A2B.ToList()[0][0].Annotation.FeatureStruct.GetValue(feat2).ToString(),
            Is.EqualTo(valueB.ToString())
        );

        IList<ShapeNode> noNodes = GetNodes("");
        IList<ShapeNode> oneNode = GetNodes("a");
        IList<ShapeNode> twoNodes = GetNodes("aa");
        IList<ShapeNode> threeNodes = GetNodes("aaa");
        IList<ShapeNode> fourNodes = GetNodes("aaaa");
        var naturalClass = new NaturalClass(new FeatureStruct()) { Name = "Any" };
        Table2.AddNaturalClass(naturalClass);

        // Test sequences.
        Assert.That(morpher.MatchNodesWithPattern(oneNode, GetNodes("i")), Is.Empty);
        Assert.That(
            morpher.MatchNodesWithPattern(oneNode, oneNode),
            Is.EqualTo(new List<IList<ShapeNode>> { oneNode })
        );
        Assert.That(
            morpher.MatchNodesWithPattern(twoNodes, twoNodes),
            Is.EquivalentTo(new List<IList<ShapeNode>> { twoNodes })
        );
        Assert.That(
            morpher.MatchNodesWithPattern(threeNodes, threeNodes),
            Is.EquivalentTo(new List<IList<ShapeNode>> { threeNodes })
        );

        // Test optionality.
        IList<ShapeNode> optionalPattern = GetNodes("([Any])");
        Assert.That(
            morpher.MatchNodesWithPattern(noNodes, optionalPattern),
            Is.EquivalentTo(new List<IList<ShapeNode>> { noNodes })
        );
        Assert.That(
            morpher.MatchNodesWithPattern(oneNode, optionalPattern),
            Is.EquivalentTo(new List<IList<ShapeNode>> { oneNode })
        );
        Assert.That(morpher.MatchNodesWithPattern(twoNodes, optionalPattern), Is.Empty);

        // Test ambiguity.
        // (It is up to the caller to eliminate duplicates.)
        IList<ShapeNode> optionalPattern2 = GetNodes("([Any])([Any])");
        Assert.That(
            morpher.MatchNodesWithPattern(noNodes, optionalPattern2),
            Is.EquivalentTo(new List<IList<ShapeNode>> { noNodes })
        );
        Assert.That(
            morpher.MatchNodesWithPattern(oneNode, optionalPattern2),
            Is.EquivalentTo(new List<IList<ShapeNode>> { oneNode, oneNode })
        );
        Assert.That(
            morpher.MatchNodesWithPattern(twoNodes, optionalPattern2),
            Is.EquivalentTo(new List<IList<ShapeNode>> { twoNodes })
        );
        Assert.That(morpher.MatchNodesWithPattern(threeNodes, optionalPattern2), Is.Empty);

        // Test Kleene star.
        IList<ShapeNode> starPattern = GetNodes("[Any]*");
        Assert.That(
            morpher.MatchNodesWithPattern(noNodes, starPattern),
            Is.EquivalentTo(new List<IList<ShapeNode>> { noNodes })
        );
        Assert.That(
            morpher.MatchNodesWithPattern(oneNode, starPattern),
            Is.EquivalentTo(new List<IList<ShapeNode>> { oneNode })
        );
        Assert.That(
            morpher.MatchNodesWithPattern(twoNodes, starPattern),
            Is.EquivalentTo(new List<IList<ShapeNode>> { twoNodes })
        );

        // Test Kleene plus look alike ("+" is a boundary marker).
        IList<ShapeNode> plusPattern = GetNodes("[Any]+");
        Assert.That(morpher.MatchNodesWithPattern(noNodes, plusPattern), Is.Empty);
        Assert.That(
            morpher.MatchNodesWithPattern(oneNode, plusPattern),
            Is.EquivalentTo(new List<IList<ShapeNode>> { oneNode })
        );
        Assert.That(morpher.MatchNodesWithPattern(twoNodes, plusPattern), Is.Empty);
    }

    IList<ShapeNode> GetNodes(string pattern)
    {
        // Use Table2 because it has boundaries defined.
        Shape shape = new Segments(Table2, pattern, true).Shape;
        return shape.GetNodes(shape.Range).ToList();
    }

    // Keeps compound and affix unapplication on the same unordered cascade.
    private void AddCompoundingAndPrefixRules()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var crule = new CompoundingRule { Name = "rule1" };
        Allophonic.MorphologicalRules.Add(crule);
        crule.Subrules.Add(
            new CompoundingSubrule
            {
                HeadLhs = { Pattern<Word, ShapeNode>.New("head").Annotation(any).OneOrMore.Value },
                NonHeadLhs = { Pattern<Word, ShapeNode>.New("nonHead").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("head"), new InsertSegments(Table3, "+"), new CopyFromInput("nonHead") },
            }
        );

        var prefix = new AffixProcessRule
        {
            Id = "PREFIX",
            Name = "prefix",
            Gloss = "PAST",
            RequiredSyntacticFeatureStruct = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value,
            OutSyntacticFeatureStruct = FeatureStruct
                .New(Language.SyntacticFeatureSystem)
                .Feature(Head)
                .EqualTo(head => head.Feature("tense").EqualTo("past"))
                .Value,
        };
        Allophonic.MorphologicalRules.Insert(0, prefix);
        prefix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new InsertSegments(Table3, "di+"), new CopyFromInput("1") },
            }
        );
    }

    [Test]
    public void ParseWord_SingleThreaded_MatchesParallel_WithCompounding()
    {
        // Both rule types exercise the sequential and parallel cascade paths.
        AddCompoundingAndPrefixRules();

        string[] words = { "pʰutdidat", "pʰutdat" };
        AssertSingleThreadedMatchesParallel(words);
        // Absolute, so a bug that empties both sides identically is still caught. pʰutdidat has no parse here,
        // so only pʰutdat (two compound analyses) is compared non-trivially.
        Assert.That(new Morpher(TraceManager, Language).ParseWord("pʰutdat"), Is.Not.Empty);
    }

    [Test]
    public void ParseWord_SingleThreaded_MatchesParallel_ForSelfOpaquingSimultaneousEpenthesis()
    {
        // AnalysisRewriteRule compiles a Simultaneous-mode epenthesis rule as ReapplyType.SelfOpaquing, a
        // repeat-until-fixpoint loop. No fixture here drives the loop past one iteration.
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

        var rule4 = new RewriteRule { Name = "rule4", ApplicationMode = RewriteApplicationMode.Simultaneous };
        Allophonic.PhonologicalRules.Add(rule4);
        rule4.Subrules.Add(
            new RewriteSubrule
            {
                Rhs = Pattern<Word, ShapeNode>.New().Annotation(highFrontUnrndVowel).Value,
                LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value,
            }
        );

        AssertSingleThreadedMatchesParallel("buibui", "bubu", "bibu");
        // Absolute, so a bug that empties both sides identically is still caught.
        Assert.That(new Morpher(TraceManager, Language).ParseWord("buibui").Count(), Is.EqualTo(1));
    }

    [Test]
    public void ParseWord_SingleThreaded_MatchesParallel_WithAffixTemplate()
    {
        AddAffixTemplateAndCommutingPrefixes();

        AssertSingleThreadedMatchesParallel("digusagd", "disagd", "gusagd", "sagd", "sag");
        Assert.That(new Morpher(TraceManager, Language).ParseWord("digusagd"), Is.Not.Empty);
    }

    [Test]
    public void ParseWord_SingleThreaded_MatchesParallel_OnLinearStratumWithAffixTemplate()
    {
        AddAffixTemplateAndCommutingPrefixes();
        SetRuleOrder(MorphologicalRuleOrder.Linear);

        AssertSingleThreadedMatchesParallel("digusagd", "gudisagd", "disagd", "gusagd", "sagd", "sag");
        // With the Linear order the di and gu prefixes apply only in rule order, so gudisagd parses and
        // digusagd has no parse. The parity check on digusagd is only an empty-equals-empty comparison.
        var parallel = new Morpher(TraceManager, Language);
        Assert.That(parallel.ParseWord("digusagd"), Is.Empty);
        foreach (string word in new[] { "gudisagd", "disagd", "gusagd", "sagd", "sag" })
            Assert.That(parallel.ParseWord(word), Is.Not.Empty, $"'{word}' must parse");
    }

    [TestCase(MorphologicalRuleOrder.Unordered, 0)]
    [TestCase(MorphologicalRuleOrder.Unordered, 100)]
    [TestCase(MorphologicalRuleOrder.Linear, 0)]
    [TestCase(MorphologicalRuleOrder.Linear, 100)]
    public void ParseWords_PreservesInputOrderAndSingleWordAnalysisSets(MorphologicalRuleOrder ruleOrder, int limit)
    {
        AddAffixTemplateAndCommutingPrefixes();
        SetRuleOrder(ruleOrder);
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1, maxAlternatives: limit);
        string[] words = { "gudisagd", "sag", "digusagd", "sagt", "disagd", "sag" };
        string[][] expected = words
            .Select(w => morpher.ParseWord(w).Select(BatchAnalysisSignature).ToArray())
            .ToArray();

        foreach (int concurrency in new[] { 1, 4 })
        {
            IReadOnlyList<WordParseResult> results = morpher.ParseWords(words, concurrency);

            Assert.That(results.Select(r => r.SurfaceForm), Is.EqualTo(words));
            for (int i = 0; i < words.Length; i++)
            {
                Assert.That(results[i].Error, Is.Null);
                Assert.That(results[i].Trace, Is.Null);
                Assert.That(results[i].Analyses.Select(BatchAnalysisSignature), Is.EquivalentTo(expected[i]));
            }
            Assert.That(results[1].Analyses, Is.Not.Empty);
        }
    }

    [Test]
    public void MaxAlternatives_HasNoSetter()
    {
        Assert.That(typeof(Morpher).GetProperty(nameof(Morpher.MaxAlternatives))!.SetMethod, Is.Null);
    }

    [TestCase(MorphologicalRuleOrder.Unordered, 0)]
    [TestCase(MorphologicalRuleOrder.Unordered, 1)]
    [TestCase(MorphologicalRuleOrder.Unordered, 2)]
    [TestCase(MorphologicalRuleOrder.Linear, 0)]
    [TestCase(MorphologicalRuleOrder.Linear, 1)]
    [TestCase(MorphologicalRuleOrder.Linear, 2)]
    public void ParseWord_MaxAlternativesIsFixedForEachMorpher(MorphologicalRuleOrder ruleOrder, int degree)
    {
        AddAffixTemplateAndCommutingPrefixes();
        SetRuleOrder(ruleOrder);
        var morpher = new Morpher(TraceManager, Language, degree);
        string[] expected = morpher.ParseWord("gudisagd").Select(BatchAnalysisSignature).ToArray();
        Assert.That(expected, Is.Not.Empty);

        foreach (int limit in new[] { 1, 100, 1, 0 })
        {
            morpher = new Morpher(TraceManager, Language, degree, limit);
            Assert.That(morpher.MaxAlternatives, Is.EqualTo(limit));
            if (limit == 1)
                Assert.Throws<MaxAlternativesExceededException>(() => morpher.ParseWord("gudisagd"));
            else
                Assert.That(morpher.ParseWord("gudisagd").Select(BatchAnalysisSignature), Is.EquivalentTo(expected));
        }
    }

    [Test]
    public void CompileAnalysisRule_DirectStratumInvocationRemainsUncapped()
    {
        AddAffixTemplateAndCommutingPrefixes();
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1, maxAlternatives: 1);
        IRule<Word, ShapeNode> rule = Morphophonemic.CompileAnalysisRule(morpher);
        var input = new Word(Morphophonemic, Table3.Segment("gudisagd"));
        input.Freeze();

        Assert.That(rule.Apply(input), Is.Not.Empty);
        Assert.Throws<MaxAlternativesExceededException>(() => morpher.ParseWord("gudisagd"));
    }

    [Test]
    public void ParseWords_MatchesSingleWordAnalysisSetsWithCompounding()
    {
        AddCompoundingAndPrefixRules();
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
        string[] words = { "pʰutdidat", "pʰutdat", "pʰutdat" };

        foreach (int concurrency in new[] { 1, 4 })
        {
            IReadOnlyList<WordParseResult> results = morpher.ParseWords(words, concurrency);
            Assert.That(results.Select(r => r.SurfaceForm), Is.EqualTo(words));
            for (int i = 0; i < words.Length; i++)
            {
                Assert.That(results[i].Error, Is.Null);
                Assert.That(
                    results[i].Analyses.Select(BatchAnalysisSignature),
                    Is.EquivalentTo(morpher.ParseWord(words[i]).Select(BatchAnalysisSignature))
                );
            }
            Assert.That(results[1].Analyses, Has.Count.EqualTo(2));
        }
    }

    [TestCase(2)]
    [TestCase(4)]
    public void ParseWords_UsesBoundedWordConcurrency(int concurrency)
    {
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
        using var entered = new CountdownEvent(concurrency);
        int calls = 0;
        int active = 0;
        int peak = 0;
        object sync = new();
        morpher.LexEntrySelector = _ =>
        {
            int current = Interlocked.Increment(ref active);
            try
            {
                lock (sync)
                    peak = Math.Max(peak, current);
                if (Interlocked.Increment(ref calls) <= concurrency)
                    entered.Signal();
                if (!entered.Wait(TimeSpan.FromSeconds(10)))
                    throw new TimeoutException("The requested word workers did not enter lexical lookup.");
                return true;
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        };
        string[] words = Enumerable.Repeat("sag", 8).ToArray();

        IReadOnlyList<WordParseResult> results =
            concurrency == 4 ? morpher.ParseWords(words) : morpher.ParseWords(words, concurrency);

        Assert.That(results.Select(r => r.Error), Is.All.Null);
        Assert.That(results.Select(r => r.Analyses.Count), Is.All.GreaterThan(0));
        Assert.That(peak, Is.EqualTo(concurrency));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(4)]
    public void ParseWords_ReportsProgressInOrderWithinConcurrencyLimit(int concurrency)
    {
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
        string[] words = { "sag", "sag$", "sagt", "sag", "sag", "sag" };
        var events = new List<(int Index, string Word, WordParseResult Result)>();
        object sync = new();
        int active = 0;
        int peak = 0;
        IReadOnlyList<WordParseResult> results = morpher.ParseWords(
            words,
            concurrency,
            progress: (index, word, result) =>
            {
                lock (sync)
                {
                    events.Add((index, word, result));
                    active += result == null ? 1 : -1;
                    peak = Math.Max(peak, active);
                }
            }
        );

        Assert.That(events, Has.Count.EqualTo(words.Length * 2));
        Assert.That(active, Is.Zero);
        Assert.That(peak, Is.InRange(1, concurrency));
        for (int i = 0; i < words.Length; i++)
        {
            var perWord = events.Where(e => e.Index == i).ToArray();
            Assert.That(perWord, Has.Length.EqualTo(2));
            Assert.That(perWord.Select(e => e.Word), Is.EqualTo(new[] { words[i], words[i] }));
            Assert.That(perWord[0].Result, Is.Null);
            Assert.That(perWord[1].Result, Is.SameAs(results[i]));
        }
        Assert.That(results[1].Error, Is.TypeOf<InvalidShapeException>());
    }

    [TestCase(1)]
    [TestCase(4)]
    public void ParseWords_PropagatesProgressErrors(int concurrency)
    {
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
        string[] words = { "sag", "sag", "sag", "sag" };
        Exception error = Assert.Catch(() =>
            morpher.ParseWords(
                words,
                concurrency,
                progress: (index, word, result) =>
                {
                    if (index == 2 && result != null)
                        throw new InvalidOperationException("finish");
                }
            )
        );

        if (concurrency > 1)
            error = ((AggregateException)error).InnerExceptions.Single();
        Assert.That(error, Is.TypeOf<InvalidOperationException>());
        Assert.That(error.Message, Is.EqualTo("finish"));
    }

    [TestCase(1)]
    [TestCase(4)]
    public void ParseWords_CapturesInvalidShapesWithoutLosingOtherResults(int concurrency)
    {
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
        string[] words = { "sag", "sag$", "sagt", "sag" };

        IReadOnlyList<WordParseResult> results = morpher.ParseWords(words, concurrency);

        Assert.That(results.Select(r => r.SurfaceForm), Is.EqualTo(words));
        Assert.That(results[1].Error, Is.TypeOf<InvalidShapeException>());
        Assert.That(results[1].Analyses, Is.Empty);
        Assert.That(results[1].Trace, Is.Null);
        Assert.That(results[2].Error, Is.Null);
        Assert.That(results[2].Analyses, Is.Empty);
        foreach (int index in new[] { 0, 3 })
        {
            Assert.That(results[index].Error, Is.Null);
            Assert.That(results[index].Analyses, Is.Not.Empty);
        }
    }

    [TestCase(1)]
    [TestCase(4)]
    public void ParseWords_CapturesMaxAlternativesPerWord(int concurrency)
    {
        AddAffixTemplateAndCommutingPrefixes();
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1, maxAlternatives: 1);

        IReadOnlyList<WordParseResult> results = morpher.ParseWords(
            new[] { "gudisagd", "sag", "digusagd", "sag" },
            concurrency
        );

        foreach (int index in new[] { 0, 2 })
        {
            Assert.That(results[index].Error, Is.TypeOf<MaxAlternativesExceededException>());
            Assert.That(results[index].Analyses, Is.Empty);
        }
        foreach (int index in new[] { 1, 3 })
        {
            Assert.That(results[index].Error, Is.Null);
            Assert.That(results[index].Analyses, Is.Not.Empty);
        }

        Assert.That(morpher.MaxAlternatives, Is.EqualTo(1));
        Assert.That(
            morpher.ParseWords(new[] { "gudisagd" }, concurrency)[0].Error,
            Is.TypeOf<MaxAlternativesExceededException>()
        );
        var unlimited = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
        Assert.That(unlimited.ParseWords(new[] { "gudisagd" }, concurrency)[0].Analyses, Is.Not.Empty);
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(2)]
    public void ParseWords_RequiresSequentialMorpher(int degree)
    {
        var morpher = new Morpher(TraceManager, Language, degree);

        var error = Assert.Throws<InvalidOperationException>(() => morpher.ParseWords(new[] { "sag" }));

        Assert.That(error!.Message, Does.Contain("maxDegreeOfParallelism: 1"));
        Assert.That(morpher.ParseWord("sag"), Is.Not.Empty);
    }

    [Test]
    public void ParseWords_ValidatesBatchArguments()
    {
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);

        Assert.Throws<ArgumentNullException>(() => morpher.ParseWords(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => morpher.ParseWords(new[] { "sag" }, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => morpher.ParseWords(new[] { "sag" }, -1));
        Assert.That(morpher.ParseWords(Array.Empty<string>()), Is.Empty);
    }

    [Test]
    public void ParseWords_EnumeratesInputOnceAndPropagatesEnumerationErrors()
    {
        var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
        int enumerations = 0;
        IEnumerable<string> Inputs()
        {
            enumerations++;
            yield return "sag";
            yield return "sag";
        }
        var error = new InvalidOperationException("Input enumeration failed.");
        IEnumerable<string> BrokenInputs()
        {
            yield return "sag";
            throw error;
        }

        Assert.That(morpher.ParseWords(Inputs()), Has.Count.EqualTo(2));
        Assert.That(enumerations, Is.EqualTo(1));
        Assert.That(
            Assert.Throws<InvalidOperationException>(() => morpher.ParseWords(BrokenInputs())),
            Is.SameAs(error)
        );
    }

    [Test]
    public void ParseWords_GuessesRootsWhenRequested()
    {
        var naturalClass = new NaturalClass(new FeatureStruct()) { Name = "BatchAny" };
        Morphophonemic.CharacterDefinitionTable.AddNaturalClass(naturalClass);
        LexEntry pattern = AddEntry("batch_pattern", new FeatureStruct(), Morphophonemic, "[BatchAny]*");
        try
        {
            var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
            string[] words = { "gag", "sag", "gug" };
            Assert.That(morpher.ParseWords(words)[0].Analyses, Is.Empty);

            foreach (int concurrency in new[] { 1, 4 })
            {
                IReadOnlyList<WordParseResult> results = morpher.ParseWords(words, concurrency, guessRoot: true);
                for (int i = 0; i < words.Length; i++)
                {
                    Assert.That(results[i].Error, Is.Null);
                    Assert.That(results[i].Analyses, Is.Not.Empty);
                    Assert.That(
                        results[i].Analyses.Select(BatchAnalysisSignature),
                        Is.EquivalentTo(morpher.ParseWord(words[i], out _, true).Select(BatchAnalysisSignature))
                    );
                }
                Assert.That(results[0].Analyses.All(w => w.RootAllomorph.Guessed), Is.True);
            }
        }
        finally
        {
            Morphophonemic.Entries.Remove(pattern);
            Entries.Remove("batch_pattern");
        }
    }

    [Test]
    public void ParseWords_TracingRunsOnCallingThreadAndRetainsPerWordTraces()
    {
        AddAffixTemplateAndCommutingPrefixes();
        TraceManager.IsTracing = true;
        try
        {
            var morpher = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);
            var error = new InvalidOperationException("First parse failed.");
            int callingThread = Environment.CurrentManagedThreadId;
            int offThreadCalls = 0;
            int calls = 0;
            morpher.RuleSelector = _ =>
            {
                if (Environment.CurrentManagedThreadId != callingThread)
                    Interlocked.Increment(ref offThreadCalls);
                if (Interlocked.Increment(ref calls) == 1)
                    throw error;
                return true;
            };

            IReadOnlyList<WordParseResult> results = morpher.ParseWords(new[] { "sag", "digusagd", "sag" }, 4);

            Assert.That(offThreadCalls, Is.Zero);
            Assert.That(results[0].Error, Is.SameAs(error));
            Assert.That(results[0].Analyses, Is.Empty);
            Assert.That(results.Select(r => r.Trace), Is.All.InstanceOf<Trace>());
            Assert.That(results.Select(r => r.Trace).Distinct().Count(), Is.EqualTo(3));
            foreach (int index in new[] { 1, 2 })
            {
                Assert.That(results[index].Error, Is.Null);
                Assert.That(results[index].Analyses, Is.Not.Empty);
                Assert.That(
                    results[index].Analyses.Select(BatchAnalysisSignature),
                    Is.EquivalentTo(morpher.ParseWord(results[index].SurfaceForm).Select(BatchAnalysisSignature))
                );
            }
        }
        finally
        {
            TraceManager.IsTracing = false;
        }
    }

    private string BatchAnalysisSignature(Word word)
    {
        static string AllomorphKey(Allomorph allomorph) => $"{allomorph.Morpheme.Id}:{allomorph.Index}";
        return string.Join(
            "|",
            new[]
            {
                AllomorphKey(word.RootAllomorph),
                string.Join(",", word.MorphologicalRules.Select(r => r.Name)),
                string.Join(",", word.Allomorphs.Select(AllomorphKey).OrderBy(s => s, StringComparer.Ordinal)),
                string.Join(",", word.AllomorphsInMorphOrder.Select(AllomorphKey)),
                word.Shape.ToString(Language.SurfaceStratum.CharacterDefinitionTable, false),
                word.SyntacticFeatureStruct.ToString(),
                word.RealizationalFeatureStruct.ToString(),
            }
        );
    }

    private void AssertSingleThreadedMatchesParallel(params string[] words)
    {
        var parallel = new Morpher(TraceManager, Language);
        var singleThreaded = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 1);

        foreach (string word in words)
        {
            List<Word> singleResult = singleThreaded.ParseWord(word).ToList();
            List<Word> parallelResult = parallel.ParseWord(word).ToList();
            Assert.That(
                singleResult.Select(WordAnalysisSignature).OrderBy(s => s, StringComparer.Ordinal),
                Is.EqualTo(parallelResult.Select(WordAnalysisSignature).OrderBy(s => s, StringComparer.Ordinal)),
                $"single-threaded parse of '{word}' must match the parallel parse"
            );
        }
    }

    // Two prefixes that commute on an Unordered stratum, so one word is reached by more than one unapplication
    // order. On a Linear stratum they apply only in rule order, so only gudisagd parses.
    private void AddAffixTemplateAndCommutingPrefixes()
    {
        var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
        var verb = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value;

        var edSuffix = new AffixProcessRule
        {
            Id = "TPAST",
            Name = "template_ed_suffix",
            Gloss = "PAST",
            RequiredSyntacticFeatureStruct = verb,
        };
        edSuffix.Allomorphs.Add(
            new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                Rhs = { new CopyFromInput("1"), new InsertSegments(Table3, "+d") },
            }
        );
        var verbTemplate = new AffixTemplate { Name = "verb_template", RequiredSyntacticFeatureStruct = verb };
        verbTemplate.Slots.Add(new AffixTemplateSlot(edSuffix) { Optional = true });
        Morphophonemic.AffixTemplates.Add(verbTemplate);

        foreach (
            (string id, string name, string gloss, string prefix) in new[]
            {
                ("TDI", "template_di_prefix", "DI", "di+"),
                ("TGU", "template_gu_prefix", "GU", "gu+"),
            }
        )
        {
            var prefixRule = new AffixProcessRule
            {
                Id = id,
                Name = name,
                Gloss = gloss,
                RequiredSyntacticFeatureStruct = verb,
            };
            prefixRule.Allomorphs.Add(
                new AffixProcessAllomorph
                {
                    Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
                    Rhs = { new InsertSegments(Table3, prefix), new CopyFromInput("1") },
                }
            );
            Morphophonemic.MorphologicalRules.Add(prefixRule);
        }
    }

    [Test]
    public void ParseWord_HonorsMaxDegreeOfParallelismAsACap_WithoutChangingResults()
    {
        // The value is a resource knob, never a semantic one, so an intermediate cap must not shift results.
        AddCompoundingAndPrefixRules();

        var unbounded = new Morpher(TraceManager, Language);
        var capped = new Morpher(TraceManager, Language, maxDegreeOfParallelism: 2);

        foreach (string word in new[] { "pʰutdidat", "pʰutdat" })
        {
            List<Word> cappedResult = capped.ParseWord(word).ToList();
            List<Word> unboundedResult = unbounded.ParseWord(word).ToList();
            Assert.That(
                cappedResult.Select(WordAnalysisSignature).OrderBy(s => s, StringComparer.Ordinal),
                Is.EqualTo(unboundedResult.Select(WordAnalysisSignature).OrderBy(s => s, StringComparer.Ordinal)),
                $"a parallelism cap must not change the analysis set for '{word}'"
            );
        }

        // Absolute, so a bug that empties both capped and unbounded results identically is still caught.
        // pʰutdidat has no parse here, so only pʰutdat (two analyses) is compared non-trivially.
        Assert.That(unbounded.ParseWord("pʰutdat"), Is.Not.Empty);
    }

    [Test]
    public void CreateParallelOptions_MapsTheCapOntoEveryParallelCallSite()
    {
        // The test above shows the cap does not change results, not that it reaches the Parallel.ForEach
        // call sites at all. Observing real thread counts would be flaky, so pin the mapping instead.
        Assert.Multiple(() =>
        {
            Assert.That(
                new Morpher(TraceManager, Language, maxDegreeOfParallelism: 2)
                    .CreateParallelOptions()
                    .MaxDegreeOfParallelism,
                Is.EqualTo(2),
                "a configured cap must reach the call sites, not just gate the sequential path"
            );
            Assert.That(
                new Morpher(TraceManager, Language).CreateParallelOptions().MaxDegreeOfParallelism,
                Is.EqualTo(-1),
                "the default of 0 means unbounded, which is TPL's -1"
            );
            // Synthesize's loop had ProcessorCount as its default before the cap existed; keep it.
            Assert.That(
                new Morpher(TraceManager, Language)
                    .CreateParallelOptions(Environment.ProcessorCount)
                    .MaxDegreeOfParallelism,
                Is.EqualTo(Environment.ProcessorCount)
            );
            Assert.That(
                new Morpher(TraceManager, Language, maxDegreeOfParallelism: 2)
                    .CreateParallelOptions(Environment.ProcessorCount)
                    .MaxDegreeOfParallelism,
                Is.EqualTo(2),
                "a configured cap must win over a call site's own uncapped default"
            );
        });
    }

    [Test]
    public void SearchRootAllomorphs_CacheHitReturnsCachedAllomorphs()
    {
        LexEntry entry = AddEntry("cached", FeatureStruct.New().Value, Morphophonemic, "pup");
        try
        {
            var morpher = new Morpher(TraceManager, Language);
            var searchCache =
                new ConcurrentDictionary<Stratum, ConcurrentDictionary<Shape, IEnumerable<RootAllomorph>>>();
            Shape firstShape = Table3.Segment("pup");
            firstShape.Freeze();
            Shape secondShape = Table3.Segment("pup");
            secondShape.Freeze();

            IEnumerable<RootAllomorph> first = morpher.SearchRootAllomorphs(Morphophonemic, firstShape, searchCache);
            IEnumerable<RootAllomorph> cached = morpher.SearchRootAllomorphs(Morphophonemic, secondShape, searchCache);

            Assert.That(cached, Is.SameAs(first));
            Assert.That(cached, Is.EquivalentTo(new[] { entry.PrimaryAllomorph }));
        }
        finally
        {
            Morphophonemic.Entries.Remove(entry);
            Entries.Remove("cached");
        }
    }

    [Test]
    public void LexicalLookup_OnlyUsesAllomorphsInSearchRootAllomorphs()
    {
        LexEntry entry = AddEntry("lookup", FeatureStruct.New().Value, Morphophonemic, "pup");
        try
        {
            var sibling = new RootAllomorph(new Segments(Table3, "fuf", true));
            entry.Allomorphs.Add(sibling);
            var morpher = new Morpher(TraceManager, Language);

            var input = new Word(Morphophonemic, Table3.Segment("fuf"));
            Word[] results = morpher.LexicalLookup(input).ToArray();

            Assert.That(results, Has.Length.EqualTo(1));
            Assert.That(results[0].RootAllomorph, Is.SameAs(sibling));
        }
        finally
        {
            Morphophonemic.Entries.Remove(entry);
            Entries.Remove("lookup");
        }
    }

    [Test]
    public void ParseWord_OnlyUsesAllomorphsInSearchRootAllomorphs()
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
            .Value;

        var rewriteRule = new RewriteRule
        {
            Name = "rewriteRule",
            Lhs = Pattern<Word, ShapeNode>.New().Annotation(highFrontUnrndVowel).Value,
        };
        Allophonic.PhonologicalRules.Add(rewriteRule);
        rewriteRule.Subrules.Add(
            new RewriteSubrule { LeftEnvironment = Pattern<Word, ShapeNode>.New().Annotation(highVowel).Value }
        );

        LexEntry entry = AddEntry("BU", FeatureStruct.New().Value, Morphophonemic, "buii");
        var sibling = new RootAllomorph(new Segments(Table3, "bui", true));
        sibling.Environments.Add(
            new AllomorphEnvironment(
                ConstraintType.Require,
                null,
                Pattern<Word, ShapeNode>.New().Annotation(cons).Value
            )
        );
        entry.Allomorphs.Add(sibling);
        Morphophonemic.Entries.Add(entry);

        var morpher = new Morpher(TraceManager, Language);
        var result = morpher.ParseWord("bu").ToArray();
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void LexicalLookup_FiltersAllomorphsByEntrySyntacticFeatureStruct()
    {
        FeatureStruct noun = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("N").Value;
        FeatureStruct verb = FeatureStruct.New(Language.SyntacticFeatureSystem).Symbol("V").Value;
        LexEntry nounEntry = AddEntry("nounLookup", noun, Morphophonemic, "tup");
        LexEntry verbEntry = AddEntry("verbLookup", verb, Morphophonemic, "tup");
        var morpher = new Morpher(TraceManager, Language);

        var input = new Word(Morphophonemic, Table3.Segment("tup")) { SyntacticFeatureStruct = verb };
        Word[] results = morpher.LexicalLookup(input).ToArray();

        Assert.That(results, Has.Length.EqualTo(1));
        Assert.That(results[0].RootAllomorph, Is.SameAs(verbEntry.PrimaryAllomorph));
    }

    // Include allomorph identity, application order, and root identity in result comparisons.
    internal static string WordAnalysisSignature(Word word)
    {
        return string.Join("+", word.AllomorphsInMorphOrder.Select(a => a.Morpheme.Id))
            + "|"
            + string.Join("+", word.MorphemesInApplicationOrder.Select(m => m.Id))
            + "|root="
            + word.RootAllomorph.Morpheme.Id;
    }
}
