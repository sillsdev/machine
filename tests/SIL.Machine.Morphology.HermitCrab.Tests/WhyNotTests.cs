using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SIL.Machine.Annotations;
using SIL.Machine.FeatureModel;
using SIL.Machine.Matching;
using SIL.Machine.Morphology.HermitCrab.MorphologicalRules;
using SIL.Machine.Morphology.HermitCrab.WhyNot;

namespace SIL.Machine.Morphology.HermitCrab;

public class WhyNotTests
{
    private sealed class LanguageFixture
    {
        public Language Language = default!;
        public Stratum Stratum = default!;
        public CharacterDefinitionTable Table = default!;
        public SyntacticFeatureSystem Syntax = default!;
        public ComplexFeature Head = default!;

        public FeatureStruct Verb(string? person = null)
        {
            var builder = FeatureStruct.New(Syntax).Symbol("V");
            return person == null
                ? builder.Value
                : builder.Feature(Head).EqualTo(head => head.Feature("pers").EqualTo(person)).Value;
        }

        public LexEntry AddEntry(string id, FeatureStruct fs, params string[] forms)
        {
            var entry = new LexEntry
            {
                Id = id,
                Gloss = id,
                SyntacticFeatureStruct = fs,
            };
            foreach (string form in forms)
                entry.Allomorphs.Add(new RootAllomorph(new Segments(Table, form, true)));
            Stratum.Entries.Add(entry);
            return entry;
        }

        public AffixProcessRule AddSuffix(string id, string text) =>
            AddAffix(id, new CopyFromInput("1"), new InsertSegments(Table, "+" + text));

        public AffixProcessRule AddPrefix(string id, string text) =>
            AddAffix(id, new InsertSegments(Table, text + "+"), new CopyFromInput("1"));

        private AffixProcessRule AddAffix(string id, params MorphologicalOutputAction[] rhs)
        {
            var any = FeatureStruct.New().Symbol(HCFeatureSystem.Segment).Value;
            var rule = new AffixProcessRule
            {
                Id = id,
                Name = id,
                Gloss = id,
                RequiredSyntacticFeatureStruct = Verb(),
            };
            var allomorph = new AffixProcessAllomorph
            {
                Lhs = { Pattern<Word, ShapeNode>.New("1").Annotation(any).OneOrMore.Value },
            };
            foreach (MorphologicalOutputAction action in rhs)
                allomorph.Rhs.Add(action);
            rule.Allomorphs.Add(allomorph);
            Stratum.MorphologicalRules.Add(rule);
            return rule;
        }
    }

    private static LanguageFixture NewLanguageFixture()
    {
        var phonology = new FeatureSystem
        {
            new SymbolicFeature("cons", new FeatureSymbol("cons+", "+"), new FeatureSymbol("cons-", "-")),
        };
        phonology.Freeze();
        var syntax = new SyntacticFeatureSystem
        {
            new SymbolicFeature("pers", new FeatureSymbol("1"), new FeatureSymbol("2"), new FeatureSymbol("3")),
        };
        syntax.AddPartsOfSpeech(new FeatureSymbol("N", "Noun"), new FeatureSymbol("V", "Verb"));
        ComplexFeature head = syntax.AddHeadFeature();
        syntax.AddFootFeature();
        syntax.Freeze();

        var table = new CharacterDefinitionTable { Name = "table" };
        foreach (string consonant in new[] { "k", "t", "s" })
        {
            var fs = new FeatureStruct();
            fs.AddValue(phonology.GetSymbol("cons+").Feature, new SymbolicFeatureValue(phonology.GetSymbol("cons+")));
            table.AddSegment(consonant, fs);
        }
        var vowel = new FeatureStruct();
        vowel.AddValue(phonology.GetSymbol("cons-").Feature, new SymbolicFeatureValue(phonology.GetSymbol("cons-")));
        table.AddSegment("a", vowel);
        table.AddBoundary("+");

        var stratum = new Stratum(table)
        {
            Name = "Surface",
            MorphologicalRuleOrder = MorphologicalRuleOrder.Unordered,
        };
        return new LanguageFixture
        {
            Stratum = stratum,
            Table = table,
            Syntax = syntax,
            Head = head,
            Language = new Language
            {
                Name = "WhyNot",
                PhonologicalFeatureSystem = phonology,
                SyntacticFeatureSystem = syntax,
                Strata = { stratum },
            },
        };
    }

    private static WhyNotResult Why(LanguageFixture g, string word, params ExpectedMorph[] expected) =>
        WhyNotAnalyzer.Analyze(g.Language, word, expected);

    [Test]
    public void MorphemeCoOccurrence_ReportsAdhocProhibitionWithBothMorphs()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat");
        AffixProcessRule plural = g.AddSuffix("PL", "s");
        kat.MorphemeCoOccurrenceRules.Add(
            new MorphemeCoOccurrenceRule(
                ConstraintType.Exclude,
                new Morpheme[] { plural },
                MorphCoOccurrenceAdjacency.Anywhere
            )
        );

        WhyNotResult result = Why(g, "kats", new ExpectedMorph("kat", null), new ExpectedMorph("PL", null));

        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Rejected));
        Failure failure = result.Results[0].Failure;
        Assert.That(failure.Kind, Is.EqualTo("adhoc_prohibition"));
        Assert.That(failure.HcReason, Is.EqualTo("MorphemeCoOccurrenceRules"));
        Assert.That(failure.Provenance, Is.EqualTo("hc_reported"));
        Assert.That(failure.Morphs.Select(m => m.MorphemeId), Is.EqualTo(new[] { "kat", "PL" }));
        Assert.That(failure.Position, Is.EqualTo(0));
    }

    private static MorphemeCoOccurrenceRule Excludes(Morpheme other) =>
        new MorphemeCoOccurrenceRule(ConstraintType.Exclude, new[] { other }, MorphCoOccurrenceAdjacency.Anywhere);

    private static void AssertProhibitionRejects(WhyNotResult result, params string[] morphs)
    {
        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Rejected));
        Failure failure = result.Results[0].Failure;
        Assert.That(failure.HcReason, Is.EqualTo("MorphemeCoOccurrenceRules"));
        Assert.That(failure.Morphs.Select(m => m.MorphemeId), Is.EqualTo(morphs));
        Assert.That(result.Results[0].Partial, Is.True);
        Assert.That(failure.Plain, Does.Contain("stopped early"));
    }

    private static LanguageFixture RootExcludingOuterSuffix()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat");
        g.AddSuffix("DIM", "a");
        kat.MorphemeCoOccurrenceRules.Add(Excludes(g.AddSuffix("PL", "s")));
        return g;
    }

    private static LanguageFixture RootExcludingPrefix()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat");
        kat.MorphemeCoOccurrenceRules.Add(Excludes(g.AddPrefix("PFX", "s")));
        return g;
    }

    private static LanguageFixture SuffixExcludingSuffix()
    {
        LanguageFixture g = NewLanguageFixture();
        g.AddEntry("kat", g.Verb(), "kat");
        AffixProcessRule diminutive = g.AddSuffix("DIM", "a");
        g.AddSuffix("PL", "s").MorphemeCoOccurrenceRules.Add(Excludes(diminutive));
        return g;
    }

    [Test]
    public void MorphemeCoOccurrence_RootExcludingTheOuterOfTwoSuffixesIsRejected()
    {
        LanguageFixture g = RootExcludingOuterSuffix();

        WhyNotResult result = Why(
            g,
            "katas",
            new ExpectedMorph("kat", null),
            new ExpectedMorph("DIM", null),
            new ExpectedMorph("PL", null)
        );

        AssertProhibitionRejects(result, "kat", "PL");
    }

    [Test]
    public void MorphemeCoOccurrence_RootExcludingAPrefixIsRejected()
    {
        LanguageFixture g = RootExcludingPrefix();

        WhyNotResult result = Why(g, "skat", new ExpectedMorph("PFX", null), new ExpectedMorph("kat", null));

        AssertProhibitionRejects(result, "kat", "PFX");
    }

    [Test]
    public void MorphemeCoOccurrence_SuffixExcludingAnotherSuffixIsRejected()
    {
        LanguageFixture g = SuffixExcludingSuffix();

        WhyNotResult result = Why(
            g,
            "katas",
            new ExpectedMorph("kat", null),
            new ExpectedMorph("DIM", null),
            new ExpectedMorph("PL", null)
        );

        AssertProhibitionRejects(result, "PL", "DIM");
    }

    [Test]
    public void MorphemeCoOccurrence_PartialFailureIsNotTheReasonForADifferentAnalysis()
    {
        LanguageFixture g = SuffixExcludingSuffix();

        // PL excludes DIM prunes the word before DIM is known to be absent from this analysis, so the failure
        // belongs to analyses that hold both. This one holds only PL.
        WhyNotResult result = Why(g, "katas", new ExpectedMorph("kat", null), new ExpectedMorph("PL", null));

        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Unknown));
        Assert.That(result.Results, Is.Empty);
    }

    [Test]
    public void AllomorphCoOccurrence_PartialFailureNeedsTheNamedAllomorphs()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat", "kat");
        AffixProcessRule diminutive = g.AddSuffix("DIM", "a");
        g.AddSuffix("PL", "s");
        kat.Allomorphs[1]
            .AllomorphCoOccurrenceRules.Add(
                new AllomorphCoOccurrenceRule(
                    ConstraintType.Exclude,
                    new[] { diminutive.Allomorphs[0] },
                    MorphCoOccurrenceAdjacency.Anywhere
                )
            );

        WhyNotResult rejected = Why(
            g,
            "katas",
            new ExpectedMorph("kat", 1),
            new ExpectedMorph("DIM", 0),
            new ExpectedMorph("PL", 0)
        );
        WhyNotResult otherAllomorph = Why(
            g,
            "katas",
            new ExpectedMorph("kat", 0),
            new ExpectedMorph("DIM", 0),
            new ExpectedMorph("PL", 0)
        );

        Assert.That(rejected.Outcome, Is.EqualTo(WhyNotOutcome.Rejected));
        Assert.That(rejected.Results[0].Partial, Is.True);
        Assert.That(rejected.Results[0].Failure.HcReason, Is.EqualTo("AllomorphCoOccurrenceRules"));
        Assert.That(otherAllomorph.Outcome, Is.EqualTo(WhyNotOutcome.Accepted));
    }

    [Test]
    public void MorphemeCoOccurrence_AnalysisPruneKeepsItsReasonAndIsMarkedPartial()
    {
        LanguageFixture g = RootExcludingOuterSuffix();
        var trace = new CapturingTraceManager();

        new Morpher(trace, g.Language, 1).ParseWord("katas").ToList();

        FailedEvent[] failures = trace
            .Failures.Where(f => f.Reason == FailureReason.MorphemeCoOccurrenceRules)
            .ToArray();
        Assert.That(failures, Is.Not.Empty);
        Assert.That(failures.All(f => f.Word.IsTerminatedEarly), Is.True);
    }

    [Test]
    public void MorphemeCoOccurrence_SynthesisFailureIsNotMarkedPartial()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat");
        AffixProcessRule other = g.AddSuffix("OTHER", "t");
        g.AddSuffix("PL", "s");
        kat.MorphemeCoOccurrenceRules.Add(
            new MorphemeCoOccurrenceRule(ConstraintType.Require, new[] { other }, MorphCoOccurrenceAdjacency.Anywhere)
        );
        var trace = new CapturingTraceManager();

        new Morpher(trace, g.Language, 1).ParseWord("kats").ToList();

        FailedEvent[] failures = trace
            .Failures.Where(f => f.Reason == FailureReason.MorphemeCoOccurrenceRules)
            .ToArray();
        Assert.That(failures, Is.Not.Empty);
        Assert.That(failures.Any(f => f.Word.IsTerminatedEarly), Is.False);
    }

    [Test]
    public void Json_PartialFailureSaysSo()
    {
        var failure = new Failure(
            "adhoc_prohibition",
            "x",
            null,
            "MorphemeCoOccurrenceRules",
            "hc_reported",
            Array.Empty<MorphRef>(),
            null,
            null,
            Array.Empty<FeatureMismatch>()
        );
        var result = new WhyNotResult(
            "w",
            new[] { new ExpectedMorph("a", null) },
            WhyNotOutcome.Rejected,
            null,
            new[] { new DerivationResult(Array.Empty<MorphRef>(), failure, 0, true) },
            null
        );

        using JsonDocument doc = JsonDocument.Parse(WhyNotJson.Serialize(result, GrammarIds.Empty));

        Assert.That(doc.RootElement.GetProperty("failure").GetProperty("partial").GetBoolean(), Is.True);
    }

    [Test]
    public void MorphemeCoOccurrence_TracedAndUntracedParsesAgree()
    {
        (Func<LanguageFixture> Build, string Word, bool Prunes)[] cases =
        {
            (RootExcludingOuterSuffix, "katas", true),
            (RootExcludingOuterSuffix, "kata", false),
            (RootExcludingPrefix, "skat", true),
            (RootExcludingPrefix, "kat", false),
            (SuffixExcludingSuffix, "katas", true),
            // the PL rule is pruned before its pattern is tried, because DIM is already unapplied
            (SuffixExcludingSuffix, "kata", true),
        };
        foreach ((Func<LanguageFixture> build, string word, bool prunes) in cases)
        {
            foreach (int degree in new[] { 1, 0 })
            {
                var untraced = new Morpher(new TraceManager(), build().Language, degree);
                var capture = new CapturingTraceManager();
                var traced = new Morpher(capture, build().Language, degree);

                string[] expected = untraced.ParseWord(word).Select(Describe).OrderBy(d => d).ToArray();
                string[] actual = traced.ParseWord(word).Select(Describe).OrderBy(d => d).ToArray();

                Assert.That(actual, Is.EqualTo(expected), $"{word}, degree {degree}");
                // a traced run that skipped the prune would show no event for the word it should have cut short
                bool pruned = capture.Failures.Any(f => f.Word.IsTerminatedEarly);
                Assert.That(pruned, Is.EqualTo(prunes), $"{word}, degree {degree}");
            }
        }
    }

    [Test]
    public void MorphemeCoOccurrence_RepeatedMorphemeIsRejectedByTheRuleItBreaks()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat");
        AffixProcessRule plural = g.AddSuffix("PL", "s");
        plural.MaxApplicationCount = 2;
        kat.MorphemeCoOccurrenceRules.Add(Excludes(plural));

        WhyNotResult result = Why(
            g,
            "katss",
            new ExpectedMorph("kat", null),
            new ExpectedMorph("PL", null),
            new ExpectedMorph("PL", null)
        );

        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Rejected));
        Assert.That(result.Results[0].Partial, Is.True);
        Assert.That(result.Results[0].Failure.Morphs.Select(m => m.MorphemeId), Is.EqualTo(new[] { "kat", "PL" }));
    }

    [Test]
    public void MorphemeCoOccurrence_AMorphemeThatExcludesItselfIsRejected()
    {
        // HermitCrab counts the key's own morph as one of the others, so a single PL breaks the rule.
        LanguageFixture g = NewLanguageFixture();
        g.AddEntry("kat", g.Verb(), "kat");
        AffixProcessRule plural = g.AddSuffix("PL", "s");
        plural.MorphemeCoOccurrenceRules.Add(Excludes(plural));

        WhyNotResult result = Why(g, "kats", new ExpectedMorph("kat", null), new ExpectedMorph("PL", null));

        AssertProhibitionRejects(result, "PL", "PL");
    }

    private static string Describe(Word word) =>
        string.Join("+", CapturingTraceManager.MorphsOf(word).Select(m => m.MorphemeId))
        + " "
        + word.Shape.ToString(word.Stratum.CharacterDefinitionTable, true);

    [Test]
    public void AllomorphCoOccurrence_ReportsTheRequiredPartnerThatIsMissing()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat");
        AffixProcessRule plural = g.AddSuffix("PL", "s");
        AffixProcessRule other = g.AddSuffix("OTHER", "t");
        kat.Allomorphs[0]
            .AllomorphCoOccurrenceRules.Add(
                new AllomorphCoOccurrenceRule(
                    ConstraintType.Require,
                    new[] { other.Allomorphs[0] },
                    MorphCoOccurrenceAdjacency.Anywhere
                )
            );

        WhyNotResult result = Why(g, "kats", new ExpectedMorph("kat", 0), new ExpectedMorph("PL", 0));

        Failure failure = result.Results[0].Failure;
        Assert.That(failure.Kind, Is.EqualTo("adhoc_prohibition"));
        Assert.That(failure.HcReason, Is.EqualTo("AllomorphCoOccurrenceRules"));
        Assert.That(failure.Morphs.Select(m => m.MorphemeId), Is.EqualTo(new[] { "kat", "OTHER" }));
        Assert.That(plural.Allomorphs.Count, Is.EqualTo(1));
    }

    [Test]
    public void RequiredStemName_ReportsTheFeatureDiff()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry entry = g.AddEntry("sak", g.Verb("2"), "sak", "sat");
        entry.Allomorphs[1].StemName = new StemName(g.Verb("1")) { Name = "first" };

        WhyNotResult result = Why(g, "sat", new ExpectedMorph("sak", 1));

        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Rejected));
        Failure failure = result.Results[0].Failure;
        Assert.That(failure.Kind, Is.EqualTo("stem_name"));
        Assert.That(failure.HcReason, Is.EqualTo("RequiredStemName"));
        Assert.That(failure.StemName!.Name, Is.EqualTo("first"));
        Assert.That(
            failure.Features.Select(f => (f.Path, f.Required, f.Actual)),
            Is.EqualTo(new[] { ("head/pers", "1", "2") })
        );
    }

    [Test]
    public void ExcludedStemName_NamesTheOtherAllomorphsStemName()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry entry = g.AddEntry("sak", g.Verb("1"), "sak", "sat");
        entry.Allomorphs[1].StemName = new StemName(g.Verb("1")) { Name = "first" };

        WhyNotResult result = Why(g, "sak", new ExpectedMorph("sak", 0));

        Failure failure = result.Results[0].Failure;
        Assert.That(failure.Kind, Is.EqualTo("stem_name"));
        Assert.That(failure.HcReason, Is.EqualTo("ExcludedStemName"));
        Assert.That(failure.StemName!.Name, Is.EqualTo("first"));
        Assert.That(failure.Morphs.Single().AllomorphIndex, Is.EqualTo(0));
    }

    [Test]
    public void BoundRoot_ReportsStemNameKind()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry entry = g.AddEntry("sak", g.Verb());
        entry.Allomorphs.Add(new RootAllomorph(new Segments(g.Table, "sak", true)) { IsBound = true });

        WhyNotResult result = Why(g, "sak", new ExpectedMorph("sak", null));

        Failure failure = result.Results[0].Failure;
        Assert.That(failure.Kind, Is.EqualTo("stem_name"));
        Assert.That(failure.HcReason, Is.EqualTo("BoundRoot"));
    }

    [Test]
    public void RootLookupFailureOfALongerDerivation_IsNotAttributedToTheBareRoot()
    {
        LanguageFixture g = NewLanguageFixture();
        g.AddEntry("kat", FeatureStruct.New(g.Syntax).Symbol("N").Value, "kat");
        g.AddSuffix("PL", "s");

        WhyNotResult result = Why(g, "kats", new ExpectedMorph("kat", null));

        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Unknown));
        Assert.That(result.StopReason, Is.EqualTo("no_derivation_reached_validation"));
    }

    [Test]
    public void ValidAnalysis_IsAccepted()
    {
        LanguageFixture g = NewLanguageFixture();
        g.AddEntry("kat", g.Verb(), "kat");
        g.AddSuffix("PL", "s");

        WhyNotResult result = Why(g, "kats", new ExpectedMorph("kat", null), new ExpectedMorph("PL", null));

        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Accepted));
        Assert.That(result.Analysis!.Select(m => m.MorphemeId), Is.EqualTo(new[] { "kat", "PL" }));
    }

    [Test]
    public void UnrelatedExpectation_IsUnknownNotRejected()
    {
        LanguageFixture g = NewLanguageFixture();
        g.AddEntry("kat", g.Verb(), "kat");

        WhyNotResult result = Why(g, "kat", new ExpectedMorph("nope", null));

        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Unknown));
        Assert.That(result.StopReason, Is.EqualTo("no_derivation_reached_validation"));
    }

    private static readonly string AdhocGrammar = Path.Combine(
        AppContext.BaseDirectory,
        "..",
        "..",
        "..",
        "TestData",
        "WhyNotAdhocProhibition.xml"
    );

    private static GrammarIds IdsFromXml(Language language, string xml)
    {
        string path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"whynot-{Guid.NewGuid():N}.xml");
        File.WriteAllText(path, xml);
        return GrammarIds.Load(path, language);
    }

    private const string KatXml =
        @"<Language><Stratum>
  <LexicalEntry id='e1'><MorphemeId>kat</MorphemeId>
    <Allomorphs><Allomorph id='a-gone' isActive='no'/><Allomorph id='a-kat'/><Allomorph id='a-kas'/></Allomorphs>
  </LexicalEntry>
  <LexicalEntry id='e2'><MorphemeId>other</MorphemeId>
    <Allomorphs><Allomorph id='o1'/><Allomorph id='o2'/></Allomorphs>
  </LexicalEntry>
  <StemName id='sn1' partsOfSpeech='V'><Name>first</Name></StemName>
  <StemName id='sn2' partsOfSpeech='V'><Name>dup</Name></StemName>
  <StemName id='sn3' partsOfSpeech='V'><Name>dup</Name></StemName>
</Stratum></Language>";

    [Test]
    public void GrammarIds_MapsOnlyMorphemesWhoseAllomorphCountsAgreeWithTheLoader()
    {
        LanguageFixture g = NewLanguageFixture();
        g.AddEntry("kat", g.Verb(), "kat", "kas");
        g.AddEntry("other", g.Verb(), "kat");

        GrammarIds ids = IdsFromXml(g.Language, KatXml);

        Assert.That(ids.AllomorphId("kat", 1), Is.EqualTo("a-kas"));
        Assert.That(ids.AllomorphIndex("kat", "a-kat"), Is.EqualTo(0));
        Assert.That(ids.AllomorphIndex("kat", "nope"), Is.Null);
        Assert.That(ids.AllomorphId("other", 0), Is.Null, "two active allomorph elements, one loaded: unmapped");
        Assert.That(ids.StemNameId(new StemName(FeatureStruct.New().Value) { Name = "first" }), Is.EqualTo("sn1"));
        Assert.That(ids.StemNameId(new StemName(FeatureStruct.New().Value) { Name = "dup" }), Is.Null);
    }

    [Test]
    public void Json_WritesGrammarIdsAndNeverGuids()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat", "kas");
        AffixProcessRule plural = g.AddSuffix("PL", "s");
        kat.MorphemeCoOccurrenceRules.Add(
            new MorphemeCoOccurrenceRule(
                ConstraintType.Exclude,
                new Morpheme[] { plural },
                MorphCoOccurrenceAdjacency.Anywhere
            )
        );
        GrammarIds ids = IdsFromXml(g.Language, KatXml);

        string json = WhyNotJson.Serialize(
            Why(g, "kats", new ExpectedMorph("kat", 0), new ExpectedMorph("PL", null)),
            ids
        );

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        Assert.That(root.GetProperty("schema").GetString(), Is.EqualTo("whynot.v1"));
        Assert.That(root.GetProperty("result").GetString(), Is.EqualTo("rejected"));
        JsonElement failure = root.GetProperty("failure");
        Assert.That(failure.GetProperty("kind").GetString(), Is.EqualTo("adhoc_prohibition"));
        JsonElement morphs = failure.GetProperty("morphs");
        Assert.That(morphs[0].GetProperty("allomorph").GetString(), Is.EqualTo("a-kat"));
        Assert.That(morphs[1].GetProperty("morpheme").GetString(), Is.EqualTo("PL"));
        Assert.That(morphs[1].TryGetProperty("allomorph", out _), Is.False, "PL has no mapped id in the snippet");
        Assert.That(root.GetProperty("notes").GetArrayLength(), Is.GreaterThan(0));
        Assert.That(json, Does.Not.Contain("guid").IgnoreCase);
    }

    [Test]
    public void Environment_ReportsTheAllomorphWithoutAnIndex()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat", "kas");
        var vowel = FeatureStruct.New(g.Language.PhonologicalFeatureSystem).Symbol("cons-").Value;
        kat.Allomorphs[0]
            .Environments.Add(
                new AllomorphEnvironment(
                    ConstraintType.Require,
                    null,
                    Pattern<Word, ShapeNode>.New().Annotation(vowel).Value
                )
            );

        WhyNotResult result = Why(g, "kat", new ExpectedMorph("kat", 0));

        Assert.That(result.Results[0].Failure.Kind, Is.EqualTo("environment_unmet"));
        Assert.That(result.Results[0].Failure.HcReason, Is.EqualTo("Environments"));
        string json = WhyNotJson.Serialize(result, IdsFromXml(g.Language, KatXml));
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement environment = doc.RootElement.GetProperty("failure").GetProperty("environment");
        Assert.That(environment.GetProperty("allomorph_id").GetString(), Is.EqualTo("a-kat"));
        Assert.That(environment.TryGetProperty("index", out _), Is.False);
    }

    [Test]
    public void FailureWhoseRequiredFieldHasNoId_BecomesAnUnknownRow()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat", "kas");
        var vowel = FeatureStruct.New(g.Language.PhonologicalFeatureSystem).Symbol("cons-").Value;
        kat.Allomorphs[0]
            .Environments.Add(
                new AllomorphEnvironment(
                    ConstraintType.Require,
                    null,
                    Pattern<Word, ShapeNode>.New().Annotation(vowel).Value
                )
            );
        WhyNotResult result = Why(g, "kat", new ExpectedMorph("kat", 0));
        Assert.That(result.Results[0].Failure.Kind, Is.EqualTo("environment_unmet"));

        using JsonDocument doc = JsonDocument.Parse(WhyNotJson.Serialize(result, GrammarIds.Empty));

        JsonElement root = doc.RootElement;
        Assert.That(root.GetProperty("result").GetString(), Is.EqualTo("unknown"));
        Assert.That(root.TryGetProperty("failure", out _), Is.False);
        Assert.That(root.GetProperty("stop").GetProperty("reason").GetString(), Is.EqualTo("failure_not_expressible"));
        Assert.That(root.GetProperty("notes").GetArrayLength(), Is.EqualTo(1));
    }

    [Test]
    public void RequireWithAdjacencyFailingOnTheWrongSide_DoesNotThrow()
    {
        LanguageFixture g = NewLanguageFixture();
        LexEntry kat = g.AddEntry("kat", g.Verb(), "kat");
        AffixProcessRule plural = g.AddSuffix("PL", "s");
        kat.Allomorphs[0]
            .AllomorphCoOccurrenceRules.Add(
                new AllomorphCoOccurrenceRule(
                    ConstraintType.Require,
                    new[] { plural.Allomorphs[0] },
                    MorphCoOccurrenceAdjacency.SomewhereToLeft
                )
            );

        WhyNotResult result = Why(g, "kats", new ExpectedMorph("kat", 0), new ExpectedMorph("PL", 0));

        Failure failure = result.Results[0].Failure;
        Assert.That(failure.Kind, Is.EqualTo("adhoc_prohibition"));
        Assert.That(failure.Morphs.Select(m => m.MorphemeId), Is.EqualTo(new[] { "kat", "PL" }));
    }

    [Test]
    public void AllomorphRequiredSyntacticFeatures_ReportFeatureClashWithTheDiff()
    {
        LanguageFixture g = NewLanguageFixture();
        g.AddEntry("kat", g.Verb(), "kat");
        AffixProcessRule plural = g.AddSuffix("PL", "s");
        plural.Allomorphs[0].RequiredSyntacticFeatureStruct = FeatureStruct.New(g.Syntax).Symbol("N").Value;

        WhyNotResult result = Why(g, "kats", new ExpectedMorph("kat", 0), new ExpectedMorph("PL", 0));

        Assert.That(result.Outcome, Is.EqualTo(WhyNotOutcome.Rejected));
        Failure failure = result.Results[0].Failure;
        Assert.That(failure.Kind, Is.EqualTo("feature_clash"));
        Assert.That(failure.HcReason, Is.EqualTo("RequiredSyntacticFeatureStruct"));
        Assert.That(failure.Features, Is.Not.Empty);
        Assert.That(failure.Morphs.Single().MorphemeId, Is.EqualTo("PL"));
    }

    [Test]
    public void Json_UnspecifiedActualValueIsMarked()
    {
        var failure = new Failure(
            "feature_clash",
            "x",
            null,
            "ObligatorySyntacticFeatures",
            "hc_reported",
            Array.Empty<MorphRef>(),
            null,
            null,
            new[] { new FeatureMismatch("head/tense", "specified", null) }
        );
        var result = new WhyNotResult(
            "w",
            new[] { new ExpectedMorph("a", null) },
            WhyNotOutcome.Rejected,
            null,
            new[] { new DerivationResult(Array.Empty<MorphRef>(), failure, 0) },
            null
        );

        using JsonDocument doc = JsonDocument.Parse(WhyNotJson.Serialize(result, GrammarIds.Empty));

        JsonElement feature = doc.RootElement.GetProperty("failure").GetProperty("features")[0];
        Assert.That(feature.GetProperty("actual").GetString(), Is.EqualTo("(unspecified)"));
    }

    [Test]
    public void Cli_BatchAnswersEveryQueryAndTurnsBadOnesIntoUnknownRows()
    {
        string dir = TestContext.CurrentContext.WorkDirectory;
        string queries = Path.Combine(dir, $"whynot-q-{Guid.NewGuid():N}.jsonl");
        string output = Path.Combine(dir, $"whynot-o-{Guid.NewGuid():N}.jsonl");
        File.WriteAllLines(
            queries,
            new[]
            {
                @"{""word"":""tada"",""expect"":[{""morpheme"":""TA1"",""allomorph"":""subTa1a""},{""morpheme"":""DA"",""allomorph"":""aDa""}]}",
                @"{""word"":""da"",""expect"":[{""morpheme"":""DA"",""allomorph"":""aDa""}]}",
                @"{""word"":""da"",""expect"":[{""morpheme"":""DA"",""allomorph"":""nope""}]}",
                @"{""word"":""da""}",
                "not json",
                @"{""word"":""ba"",""expect"":[{""morpheme"":""BA"",""allomorph"":""aBa""}]}",
            }
        );

        int exit = WhyNotCli.Run(new[] { "why-not", AdhocGrammar, queries, output });

        Assert.That(exit, Is.EqualTo(0));
        JsonElement[] rows = File.ReadAllLines(output).Select(l => JsonDocument.Parse(l).RootElement).ToArray();
        Assert.That(rows, Has.Length.EqualTo(6));
        Assert.That(rows[0].GetProperty("result").GetString(), Is.EqualTo("rejected"));
        JsonElement failure = rows[0].GetProperty("failure");
        Assert.That(failure.GetProperty("kind").GetString(), Is.EqualTo("adhoc_prohibition"));
        Assert.That(failure.GetProperty("hc_reason").GetString(), Is.EqualTo("AllomorphCoOccurrenceRules"));
        Assert.That(
            failure.GetProperty("morphs").EnumerateArray().Select(m => m.GetProperty("allomorph").GetString()),
            Is.EqualTo(new[] { "subTa1a", "aDa" })
        );
        Assert.That(rows[1].GetProperty("result").GetString(), Is.EqualTo("accepted"));
        Assert.That(rows[2].GetProperty("result").GetString(), Is.EqualTo("unknown"));
        Assert.That(rows[2].GetProperty("stop").GetProperty("reason").GetString(), Is.EqualTo("unknown_allomorph_id"));
        Assert.That(rows[2].GetProperty("expect")[0].GetProperty("allomorph").GetString(), Is.EqualTo("nope"));
        Assert.That(rows[3].GetProperty("stop").GetProperty("reason").GetString(), Does.StartWith("error:"));
        Assert.That(rows[4].GetProperty("stop").GetProperty("reason").GetString(), Does.StartWith("error:"));
    }

    [Test]
    public void Cli_AllomorphUseListsTheAllomorphsNoWordReaches()
    {
        string dir = TestContext.CurrentContext.WorkDirectory;
        string words = Path.Combine(dir, $"whynot-w-{Guid.NewGuid():N}.txt");
        string output = Path.Combine(dir, $"whynot-u-{Guid.NewGuid():N}.json");
        File.WriteAllLines(words, new[] { "ga", "", "taga", "tada" });

        int exit = WhyNotCli.Run(new[] { "allomorph-use", AdhocGrammar, words, output });

        Assert.That(exit, Is.EqualTo(0));
        string text = File.ReadAllText(output);
        JsonElement root = JsonDocument.Parse(text).RootElement;
        Assert.That(root.GetProperty("schema").GetString(), Is.EqualTo("allomorph-use.v1"));
        Assert.That(root.GetProperty("words").GetInt32(), Is.EqualTo(3));
        string[] all = root.GetProperty("allomorphs")
            .EnumerateArray()
            .Select(a => a.GetProperty("allomorph").GetString()!)
            .ToArray();
        Assert.That(all, Is.EqualTo(new[] { "aBa", "aDa", "aGa", "subTa1a", "subTa1b", "subTa2a", "subTa2b" }));
        // ba occurs in no word. tada fails only on the exclusion of aDa, so aDa and the prefix copies that carry
        // the exclusion are rejected rather than unused.
        string[] unused = root.GetProperty("unused")
            .EnumerateArray()
            .Select(a => a.GetProperty("allomorph").GetString()!)
            .ToArray();
        Assert.That(unused, Is.EqualTo(new[] { "aBa" }));
        string[] rejectedOnly = root.GetProperty("rejected_only")
            .EnumerateArray()
            .Select(a => a.GetProperty("allomorph").GetString()!)
            .ToArray();
        Assert.That(rejectedOnly, Is.EqualTo(new[] { "aDa", "subTa1a", "subTa2a" }));
        JsonElement ga = root.GetProperty("allomorphs")
            .EnumerateArray()
            .First(a => a.GetProperty("allomorph").GetString() == "aGa");
        Assert.That(ga.GetProperty("parsed_words").GetInt32(), Is.EqualTo(2));
        Assert.That(ga.GetProperty("used").GetBoolean(), Is.True);

        string second = Path.Combine(dir, $"whynot-u-{Guid.NewGuid():N}.json");
        Assert.That(WhyNotCli.Run(new[] { "allomorph-use", AdhocGrammar, words, second }), Is.EqualTo(0));
        Assert.That(File.ReadAllText(second), Is.EqualTo(text));
    }

    [Test]
    public void AllomorphUse_AnAdHocProhibitionRejectionIsNotUnused()
    {
        // tada has no parse only because subTa1a and subTa2a exclude aDa, so aDa is rejected, not unused.
        JsonElement report = AllomorphUseReport(AdhocGrammar, new[] { "tada" }, out _);

        Assert.That(Entry(report, "aDa").GetProperty("rejecting_words").GetInt32(), Is.EqualTo(1));
        Assert.That(Entry(report, "aDa").GetProperty("used").GetBoolean(), Is.False);
        Assert.That(Ids(report, "rejected_only"), Does.Contain("aDa"));
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aDa"));
    }

    [Test]
    public void AllomorphUse_AMorphemeProhibitionRejectionIsNotUnused()
    {
        string xml = File.ReadAllText(AdhocGrammar);
        xml = Regex.Replace(
            xml,
            @"<AllomorphCoOccurrenceRules>.*?</AllomorphCoOccurrenceRules>",
            "",
            RegexOptions.Singleline
        );
        xml = xml.Replace(
            "</Strata>",
            "</Strata><MorphemeCoOccurrenceRules>"
                + "<MorphemeCoOccurrenceRule type=\"exclude\" primaryMorpheme=\"mrTa1\" otherMorphemes=\"eDa\" adjacency=\"anywhere\" />"
                + "<MorphemeCoOccurrenceRule type=\"exclude\" primaryMorpheme=\"mrTa2\" otherMorphemes=\"eDa\" adjacency=\"anywhere\" />"
                + "</MorphemeCoOccurrenceRules>"
        );
        string grammar = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"whynot-{Guid.NewGuid():N}.xml");
        File.WriteAllText(grammar, xml);

        JsonElement report = AllomorphUseReport(grammar, new[] { "tada" }, out _);

        Assert.That(Ids(report, "rejected_only"), Does.Contain("aDa"));
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aDa"));
    }

    private static string AdhocGrammarWith(string allomorphRules, string morphemeRules, string extraSubrule)
    {
        string xml = File.ReadAllText(AdhocGrammar);
        xml = Regex.Replace(
            xml,
            @"<AllomorphCoOccurrenceRules>.*?</AllomorphCoOccurrenceRules>",
            allomorphRules.Length == 0
                ? ""
                : "<AllomorphCoOccurrenceRules>" + allomorphRules + "</AllomorphCoOccurrenceRules>",
            RegexOptions.Singleline
        );
        if (morphemeRules.Length > 0)
        {
            xml = xml.Replace(
                "</Strata>",
                "</Strata><MorphemeCoOccurrenceRules>" + morphemeRules + "</MorphemeCoOccurrenceRules>"
            );
        }
        if (extraSubrule.Length > 0)
        {
            xml = Regex.Replace(
                xml,
                @"</MorphologicalSubrules>(\s*<MorphemeId>TA2)",
                extraSubrule + "</MorphologicalSubrules>$1"
            );
        }
        string grammar = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"whynot-{Guid.NewGuid():N}.xml");
        File.WriteAllText(grammar, xml);
        return grammar;
    }

    [Test]
    public void AllomorphUse_ARequiredPartnerThatNeverAppearsStaysUnused()
    {
        // Every ta- allomorph requires aBa, which tada lacks: the owners are rejected, aBa was never reached.
        string rules = string.Concat(
            new[] { "subTa1a", "subTa1b", "subTa2a", "subTa2b" }.Select(id =>
                $"<AllomorphCoOccurrenceRule type=\"require\" primaryAllomorph=\"{id}\" otherAllomorphs=\"aBa\" adjacency=\"anywhere\" />"
            )
        );

        JsonElement report = AllomorphUseReport(AdhocGrammarWith(rules, "", ""), new[] { "tada" }, out _);

        Assert.That(Ids(report, "rejected_only"), Is.EqualTo(new[] { "subTa1a", "subTa1b", "subTa2a", "subTa2b" }));
        Assert.That(Ids(report, "unused"), Does.Contain("aBa"));
        Assert.That(Ids(report, "unused"), Does.Not.Contain("subTa1b"));
    }

    [Test]
    public void AllomorphUse_AMorphemeExclusionCreditsOnlyTheAllomorphInTheWord()
    {
        // subTa2c can never apply to tada (its stem must start with g), so it is a sibling that is not in any
        // failed word and stays unused.
        string sibling =
            "<MorphologicalSubrule id=\"subTa2c\"><MorphologicalInput><PhoneticSequence id=\"stem_subTa2c\">"
            + "<SimpleContext naturalClass=\"ncG\" /><OptionalSegmentSequence min=\"0\" max=\"-1\">"
            + "<SimpleContext naturalClass=\"ncAny\" /></OptionalSegmentSequence></PhoneticSequence></MorphologicalInput>"
            + "<MorphologicalOutput><InsertSegments><PhoneticShape>ta</PhoneticShape></InsertSegments>"
            + "<CopyFromInput index=\"stem_subTa2c\" /></MorphologicalOutput></MorphologicalSubrule>";
        string rules =
            "<MorphemeCoOccurrenceRule type=\"exclude\" primaryMorpheme=\"eDa\" otherMorphemes=\"mrTa1\" adjacency=\"anywhere\" />"
            + "<MorphemeCoOccurrenceRule type=\"exclude\" primaryMorpheme=\"eDa\" otherMorphemes=\"mrTa2\" adjacency=\"anywhere\" />";
        string grammar = AdhocGrammarWith("", rules, sibling);
        string xml = File.ReadAllText(grammar)
            .Replace(
                "</NaturalClasses>",
                "<SegmentNaturalClass id=\"ncG\"><Name>G</Name><Segment segment=\"cG\" /></SegmentNaturalClass></NaturalClasses>"
            );
        File.WriteAllText(grammar, xml);

        JsonElement report = AllomorphUseReport(grammar, new[] { "tada" }, out _);

        Assert.That(Ids(report, "rejected_only"), Is.SupersetOf(new[] { "aDa", "subTa1a", "subTa2a" }));
        Assert.That(Ids(report, "unused"), Does.Contain("subTa2c"));
        Assert.That(Ids(report, "rejected_only"), Does.Not.Contain("subTa2c"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AllomorphUse_AnExcludedSuffixPrunedInAnalysisIsRejected(bool morphemeRule)
    {
        // Analysis unapplies PL, then prunes on DIM, which the traced word does not hold yet.
        LanguageFixture f = NewLanguageFixture();
        f.AddEntry("kat", f.Verb(), "kat");
        AffixProcessRule dim = f.AddSuffix("DIM", "a");
        AffixProcessRule pl = f.AddSuffix("PL", "s");
        dim.Allomorphs[0].XmlId = "aDim";
        pl.Allomorphs[0].XmlId = "aPl";
        if (morphemeRule)
        {
            pl.MorphemeCoOccurrenceRules.Add(
                new MorphemeCoOccurrenceRule(ConstraintType.Exclude, new[] { dim }, MorphCoOccurrenceAdjacency.Anywhere)
            );
        }
        else
        {
            pl.Allomorphs[0]
                .AllomorphCoOccurrenceRules.Add(
                    new AllomorphCoOccurrenceRule(
                        ConstraintType.Exclude,
                        new[] { dim.Allomorphs[0] },
                        MorphCoOccurrenceAdjacency.Anywhere
                    )
                );
        }

        var use = new AllomorphUse(f.Language);
        use.AddWord("katas");
        JsonElement report = JsonDocument.Parse(use.ToJson()).RootElement;

        Assert.That(Ids(report, "rejected_only"), Is.EqualTo(new[] { "aDim", "aPl" }));
        Assert.That(Ids(report, "unused"), Is.Empty);
    }

    [Test]
    public void AllomorphUse_AStemNameThatExcludesASiblingCountsAsABlocker()
    {
        // tamom is inside snP1: aDefault has no stem name and is excluded by aRestricted's, so aRestricted blocks it.
        JsonElement report = AllomorphUseReport(TestDataFile("WhyNotStemName.xml"), new[] { "tamom" }, out _);

        Assert.That(Entry(report, "aDefault").GetProperty("rejecting_words").GetInt32(), Is.EqualTo(1));
        Assert.That(Entry(report, "aRestricted").GetProperty("blocking_words").GetInt32(), Is.EqualTo(1));
        Assert.That(Entry(report, "aRestricted").GetProperty("used").GetBoolean(), Is.True);
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aRestricted"));
        Assert.That(Ids(report, "rejected_only"), Does.Contain("aDefault"));
    }

    [TestCase("kap", "aRestricted")]
    [TestCase("tok", "aBound")]
    [TestCase("tamuk", "subReq")]
    [TestCase("tupom", "aNoun")]
    public void AllomorphUse_AnAllomorphTheWordFailedOnIsRejectedNotUnused(string word, string allomorph)
    {
        // kap needs its stem name, tok is a bound root, tamuk lacks the features subReq requires, and the noun
        // tup cannot take a verb suffix.
        JsonElement report = AllomorphUseReport(TestDataFile("WhyNotStemName.xml"), new[] { word }, out _);

        Assert.That(Ids(report, "rejected_only"), Does.Contain(allomorph));
        Assert.That(Ids(report, "unused"), Does.Not.Contain(allomorph));
    }

    private static readonly string DisjunctiveGrammar = Path.Combine(
        AppContext.BaseDirectory,
        "..",
        "..",
        "..",
        "TestData",
        "WhyNotDisjunctive.xml"
    );

    private static JsonElement AllomorphUseReport(string grammar, string[] words, out int exit, params string[] extra)
    {
        string dir = TestContext.CurrentContext.WorkDirectory;
        string wordsPath = Path.Combine(dir, $"whynot-w-{Guid.NewGuid():N}.txt");
        string output = Path.Combine(dir, $"whynot-u-{Guid.NewGuid():N}.json");
        File.WriteAllLines(wordsPath, words);
        exit = WhyNotCli.Run(new[] { "allomorph-use", grammar, wordsPath, output }.Concat(extra).ToArray());
        return JsonDocument.Parse(File.ReadAllText(output)).RootElement;
    }

    private static JsonElement Entry(JsonElement report, string allomorph) =>
        report
            .GetProperty("allomorphs")
            .EnumerateArray()
            .First(a => a.GetProperty("allomorph").GetString() == allomorph);

    private static string[] Ids(JsonElement report, string list) =>
        report.GetProperty(list).EnumerateArray().Select(a => a.GetProperty("allomorph").GetString()!).ToArray();

    [Test]
    public void AllomorphUse_ADisjunctiveBlockerCountsAsUsedWithoutAParse()
    {
        // wakta has no parse because aWok, passed over, would also have matched before -ta.
        JsonElement report = AllomorphUseReport(DisjunctiveGrammar, new[] { "wakta" }, out int exit);

        Assert.That(exit, Is.EqualTo(0));
        JsonElement wok = Entry(report, "aWok");
        Assert.That(wok.GetProperty("parsed_words").GetInt32(), Is.EqualTo(0));
        Assert.That(wok.GetProperty("blocking_words").GetInt32(), Is.EqualTo(1));
        Assert.That(wok.GetProperty("used").GetBoolean(), Is.True);
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aWok"));
        Assert.That(Ids(report, "rejected_only"), Does.Not.Contain("aWok"));
        // The allomorph that aWok blocked is rejected, as a stem-name-blocked allomorph is.
        Assert.That(Ids(report, "rejected_only"), Does.Contain("aWak"));
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aWak"));
    }

    [Test]
    public void AllomorphUse_AnEnvironmentRejectionAloneIsNotUse()
    {
        // wok has no parse: aWok needs a following t. That rejection must not make aWok look used.
        JsonElement report = AllomorphUseReport(DisjunctiveGrammar, new[] { "wok" }, out _);

        JsonElement wok = Entry(report, "aWok");
        Assert.That(wok.GetProperty("rejecting_words").GetInt32(), Is.EqualTo(1));
        Assert.That(wok.GetProperty("blocking_words").GetInt32(), Is.EqualTo(0));
        Assert.That(wok.GetProperty("used").GetBoolean(), Is.False);
        Assert.That(Ids(report, "rejected_only"), Is.EqualTo(new[] { "aWok" }));
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aWok"));
        Assert.That(Ids(report, "unused"), Does.Contain("aPit"));
    }

    private static string WithoutMorphemeIds()
    {
        string xml = Regex.Replace(File.ReadAllText(DisjunctiveGrammar), @"\s*<MorphemeId>\w+</MorphemeId>", "");
        string grammar = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"whynot-{Guid.NewGuid():N}.xml");
        File.WriteAllText(grammar, xml);
        return grammar;
    }

    [Test]
    public void AllomorphUse_NeedsNoMorphemeId()
    {
        string grammar = WithoutMorphemeIds();

        JsonElement report = AllomorphUseReport(grammar, new[] { "wakta", "pit", "grey" }, out int exit);

        Assert.That(exit, Is.EqualTo(0));
        Assert.That(report.GetProperty("unmapped").GetArrayLength(), Is.EqualTo(0));
        Assert.That(
            report.GetProperty("allomorphs").EnumerateArray().Any(a => a.TryGetProperty("morpheme", out _)),
            Is.False
        );
        JsonElement wok = Entry(report, "aWok");
        Assert.That(wok.GetProperty("blocking_words").GetInt32(), Is.EqualTo(1));
        Assert.That(wok.GetProperty("used").GetBoolean(), Is.True);
        Assert.That(Entry(report, "aPit").GetProperty("parsed_words").GetInt32(), Is.EqualTo(1));
        Assert.That(Entry(report, "aGrey").GetProperty("used").GetBoolean(), Is.True);
        Assert.That(Ids(report, "unused"), Does.Contain("aPak"));
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aPit"));
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aWok"));

        JsonElement rejected = AllomorphUseReport(grammar, new[] { "wok" }, out _);
        Assert.That(Ids(rejected, "rejected_only"), Is.EqualTo(new[] { "aWok" }));
        Assert.That(Entry(rejected, "aWok").GetProperty("used").GetBoolean(), Is.False);
    }

    [Test]
    public void AllomorphUse_NamesTheMorphemeWhenItHasAnId()
    {
        JsonElement report = AllomorphUseReport(DisjunctiveGrammar, new[] { "pit" }, out _);

        Assert.That(Entry(report, "aPit").GetProperty("morpheme").GetString(), Is.EqualTo("PIT"));
    }

    private static string TestDataFile(string name) =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestData", name);

    [Test]
    public void AllomorphUse_RealFpcGrammarWithoutMorphemeIdsIsComplete()
    {
        // fpc edge-cases/disjunctive-recheck/grammar.xml, unchanged: it has no MorphemeId at all.
        JsonElement report = AllomorphUseReport(
            TestDataFile("WhyNotDisjunctiveFpc.xml"),
            new[] { "wokta", "wakta", "wok", "pit", "grey" },
            out int exit
        );

        Assert.That(exit, Is.EqualTo(0));
        Assert.That(report.GetProperty("unmapped").GetArrayLength(), Is.EqualTo(0));
        JsonElement wok = Entry(report, "aWok");
        Assert.That(wok.GetProperty("parsed_words").GetInt32(), Is.EqualTo(1));
        Assert.That(wok.GetProperty("blocking_words").GetInt32(), Is.EqualTo(1));
        Assert.That(wok.GetProperty("rejecting_words").GetInt32(), Is.EqualTo(1));
        Assert.That(Ids(report, "unused"), Does.Contain("aPak"));
        Assert.That(Ids(report, "unused"), Does.Not.Contain("aWok"));
    }

    [Test]
    public void AllomorphUse_GuessedRootCreditsTheLexicalPatternAllomorph()
    {
        // fpc edge-cases/guess-roots-settings: takuvuq has no lexical root, only the pattern entry can guess it.
        string grammar = TestDataFile("WhyNotGuessRoots.xml");

        JsonElement without = AllomorphUseReport(grammar, new[] { "takuvuq" }, out int exitWithout);
        JsonElement with = AllomorphUseReport(grammar, new[] { "takuvuq" }, out int exitWith, "--guess-roots");

        Assert.That(exitWithout, Is.EqualTo(0));
        Assert.That(Ids(without, "unused"), Does.Contain("aGuessPat"));
        Assert.That(exitWith, Is.EqualTo(0));
        Assert.That(Entry(with, "aGuessPat").GetProperty("used").GetBoolean(), Is.True);
        Assert.That(Ids(with, "unused"), Does.Not.Contain("aGuessPat"));
    }

    [Test]
    public void XmlId_IsSetOnRootAffixAndRealizationalAllomorphs()
    {
        Language lang = XmlLanguageLoader.Load(TestDataFile("XmlLanguageSerializationTests.xml"));
        var morphemes = new List<Morpheme>();
        foreach (Stratum stratum in lang.Strata)
        {
            morphemes.AddRange(stratum.Entries);
            morphemes.AddRange(stratum.MorphologicalRules.OfType<Morpheme>());
            morphemes.AddRange(stratum.AffixTemplates.SelectMany(t => t.Slots).SelectMany(sl => sl.Rules));
        }
        Allomorph[] all = morphemes
            .Distinct()
            .SelectMany(m => Enumerable.Range(0, m.AllomorphCount).Select(m.GetAllomorph))
            .ToArray();

        Assert.That(all.Select(a => a.XmlId), Has.None.Null);
        Assert.That(all.OfType<RootAllomorph>(), Is.Not.Empty);
        Assert.That(all.Where(a => a.Morpheme is AffixProcessRule).Select(a => a.XmlId), Does.Contain("msubrule1"));
        Assert.That(
            all.Where(a => a.Morpheme is RealizationalAffixProcessRule).Select(a => a.XmlId),
            Does.Contain("msubrule2")
        );
    }

    [Test]
    public void AllomorphUse_AHandBuiltLanguageHasNoGrammarIdsAndIsIncomplete()
    {
        LanguageFixture f = NewLanguageFixture();
        f.AddEntry("e1", f.Verb(), "kat");

        var use = new AllomorphUse(f.Language);
        use.AddWord("kat");
        JsonElement report = JsonDocument.Parse(use.ToJson()).RootElement;

        Assert.That(use.Complete, Is.False);
        Assert.That(report.GetProperty("allomorphs").GetArrayLength(), Is.EqualTo(0));
        Assert.That(report.GetProperty("unmapped").GetArrayLength(), Is.EqualTo(1));
    }

    [Test]
    public void AllomorphUse_AWordThatThrowsIsListedAsSkippedAndFailsTheRun()
    {
        // A segment outside the character definition table makes the morpher throw.
        JsonElement report = AllomorphUseReport(DisjunctiveGrammar, new[] { "pit", "pit#?" }, out int exit);

        Assert.That(exit, Is.EqualTo(3));
        JsonElement skipped = report.GetProperty("skipped").EnumerateArray().Single();
        Assert.That(skipped.GetProperty("word").GetString(), Is.EqualTo("pit#?"));
        Assert.That(skipped.GetProperty("error").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("words").GetInt32(), Is.EqualTo(2));
    }

    [Test]
    public void AllomorphUse_AnAllomorphTheLoaderDroppedIsListedAndFailsTheRun()
    {
        // The second definition of k is skipped, which drops ncK and then msubD0, whose input uses ncK.
        string xml = File.ReadAllText(DisjunctiveGrammar);
        Match k = Regex.Match(xml, "<SegmentDefinition id=\"charK\">.*?</SegmentDefinition>");
        xml = xml.Insert(k.Index + k.Length, k.Value.Replace("charK", "charK2"))
            .Replace("<Segment segment=\"charK\" />", "<Segment segment=\"charK2\" />");
        string grammar = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"whynot-{Guid.NewGuid():N}.xml");
        File.WriteAllText(grammar, xml);

        JsonElement report = AllomorphUseReport(grammar, new[] { "pit" }, out int exit);

        Assert.That(exit, Is.EqualTo(3));
        Assert.That(Ids(report, "dropped"), Is.EqualTo(new[] { "msubD0" }));
        Assert.That(report.GetProperty("dropped")[0].GetProperty("reason").GetString(), Is.Not.Empty);
        Assert.That(Ids(report, "allomorphs"), Does.Not.Contain("msubD0"));
        Assert.That(Ids(report, "allomorphs"), Does.Contain("msubD1"));
    }

    [Test]
    public void AllomorphUse_AnUnsegmentableRootIsListedAsDropped()
    {
        string xml = File.ReadAllText(DisjunctiveGrammar)
            .Replace("<PhoneticShape>pak</PhoneticShape>", "<PhoneticShape>paq</PhoneticShape>");
        string grammar = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"whynot-{Guid.NewGuid():N}.xml");
        File.WriteAllText(grammar, xml);

        JsonElement report = AllomorphUseReport(grammar, new[] { "pit" }, out int exit);

        Assert.That(exit, Is.EqualTo(3));
        Assert.That(Ids(report, "dropped"), Is.EqualTo(new[] { "aPak" }));
        Assert.That(Entry(report, "aPit").GetProperty("parsed_words").GetInt32(), Is.EqualTo(1));
    }

    [Test]
    public void AllomorphUse_MaxRootsSetsTheStemCount()
    {
        // kata is a compound of two roots: it parses with two stems and has no parse with one.
        string grammar = TestDataFile("WhyNotCompound.xml");

        JsonElement two = AllomorphUseReport(grammar, new[] { "kata" }, out _, "--max-roots", "2");
        JsonElement one = AllomorphUseReport(grammar, new[] { "kata" }, out _, "--max-roots", "1");

        Assert.That(Entry(two, "aKa").GetProperty("parsed_words").GetInt32(), Is.EqualTo(1));
        Assert.That(Ids(two, "unused"), Is.Empty);
        Assert.That(Entry(one, "aKa").GetProperty("parsed_words").GetInt32(), Is.EqualTo(0));
        Assert.That(Ids(one, "unused"), Is.EqualTo(new[] { "aKa", "aTa" }));
    }

    [Test]
    public void AllomorphUse_BadMaxRootsIsABadArgument()
    {
        int exit = WhyNotCli.Run(new[] { "allomorph-use", DisjunctiveGrammar, "w.txt", "o.json", "--max-roots", "0" });
        Assert.That(exit, Is.EqualTo(2));
    }

    [Test]
    public void Cli_BadArgumentsAndMissingGrammarHaveDistinctExitCodes()
    {
        Assert.That(WhyNotCli.Run(new[] { "why-not" }), Is.EqualTo(2));
        Assert.That(WhyNotCli.Run(new[] { "why-not", "missing.xml", "q", "o" }), Is.EqualTo(1));
    }

    [Test]
    public void Cli_NullMorphemeIdBecomesAnUnknownRow()
    {
        string dir = TestContext.CurrentContext.WorkDirectory;
        string queries = Path.Combine(dir, $"whynot-q-{Guid.NewGuid():N}.jsonl");
        string output = Path.Combine(dir, $"whynot-o-{Guid.NewGuid():N}.jsonl");
        File.WriteAllLines(
            queries,
            new[]
            {
                @"{""word"":""da"",""expect"":[{""morpheme"":null,""allomorph"":""aDa""}]}",
                @"{""word"":""da"",""expect"":[{""morpheme"":""DA"",""allomorph"":""aDa""}]}",
            }
        );

        int exit = WhyNotCli.Run(new[] { "why-not", AdhocGrammar, queries, output });

        Assert.That(exit, Is.EqualTo(0));
        JsonElement[] rows = File.ReadAllLines(output).Select(l => JsonDocument.Parse(l).RootElement).ToArray();
        Assert.That(rows, Has.Length.EqualTo(2));
        Assert.That(rows[0].GetProperty("result").GetString(), Is.EqualTo("unknown"));
        Assert.That(rows[0].GetProperty("stop").GetProperty("reason").GetString(), Does.StartWith("error:"));
        Assert.That(rows[1].GetProperty("result").GetString(), Is.EqualTo("accepted"));
    }

    [Test]
    public void Cli_MissingQueriesFileLeavesTheOutputFileAlone()
    {
        string dir = TestContext.CurrentContext.WorkDirectory;
        string output = Path.Combine(dir, $"whynot-o-{Guid.NewGuid():N}.jsonl");
        File.WriteAllText(output, "keep");

        int exit = WhyNotCli.Run(new[] { "why-not", AdhocGrammar, Path.Combine(dir, "missing.jsonl"), output });

        Assert.That(exit, Is.EqualTo(1));
        Assert.That(File.ReadAllText(output), Is.EqualTo("keep"));
    }

    [Test]
    public void Cli_DuplicatedMorphemeIdIsReportedAsAmbiguousNotAsAWrongAllomorph()
    {
        string dir = TestContext.CurrentContext.WorkDirectory;
        string grammar = Path.Combine(dir, $"whynot-g-{Guid.NewGuid():N}.xml");
        string queries = Path.Combine(dir, $"whynot-q-{Guid.NewGuid():N}.jsonl");
        string output = Path.Combine(dir, $"whynot-o-{Guid.NewGuid():N}.jsonl");
        File.WriteAllText(
            grammar,
            File.ReadAllText(AdhocGrammar).Replace("<MorphemeId>BA</MorphemeId>", "<MorphemeId>DA</MorphemeId>")
        );
        File.WriteAllLines(
            queries,
            new[] { @"{""word"":""da"",""expect"":[{""morpheme"":""DA"",""allomorph"":""aDa""}]}" }
        );

        int exit = WhyNotCli.Run(new[] { "why-not", grammar, queries, output });

        Assert.That(exit, Is.EqualTo(0));
        JsonElement row = JsonDocument.Parse(File.ReadAllLines(output).Single()).RootElement;
        Assert.That(row.GetProperty("result").GetString(), Is.EqualTo("unknown"));
        Assert.That(row.GetProperty("stop").GetProperty("reason").GetString(), Is.EqualTo("ambiguous_id"));
    }

    [Test]
    public void GrammarIds_NullMorphemeIdHasNoAllomorphIds()
    {
        Assert.That(GrammarIds.Empty.AllomorphId(null!, 0), Is.Null);
        Assert.That(GrammarIds.Empty.AllomorphIndex(null!, "a"), Is.Null);
        Assert.That(GrammarIds.Empty.UnmappedReason(null!), Is.Null);
    }
}
