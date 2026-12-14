using NUnit.Framework;
using SIL.Machine.Morphology.HermitCrab.Conformance;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public sealed class ConformanceHarnessTests
{
    private sealed class AlwaysCrashingEngine(IEnumerable<string> capabilities) : IEngine
    {
        public string Name => "always-crashing";
        public IReadOnlySet<string> Capabilities { get; } = new HashSet<string>(capabilities, StringComparer.Ordinal);

        public List<TsvRow> Run(MaterializedFixture fixture) =>
            throw new EngineCrashException($"stub crash for '{fixture.Id}'");
    }

    // A copy of the slow fixture with a 1 ms budget, so the self-check watchdog fires after its 1 s margin while
    // the fast first word has already finished and the 924-parse second word has not.
    private static FixtureResult RunSlowFixtureOverBudget(string extraFrontMatter)
    {
        string root = Path.Combine(Path.GetTempPath(), $"slow-fixture-{Guid.NewGuid():N}");
        string source = Path.Combine(ConformanceSuite.Root(), "edge-cases", "deep-optional-affix-nesting");
        string target = Path.Combine(root, "edge-cases", "deep-optional-affix-nesting");
        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        string wordsPath = Path.Combine(target, "words.yaml");
        string words = File.ReadAllText(wordsPath);
        Assert.That(words, Does.Contain("budget_ms: 15000"));
        File.WriteAllText(wordsPath, words.Replace("budget_ms: 15000", "budget_ms: 1" + extraFrontMatter));
        try
        {
            RunReport report = Runner.RunSelfCheck(
                Fixture.DiscoverAll(root),
                includePathological: true,
                engineCapabilities: new HashSet<string>(StringComparer.Ordinal),
                propose: false,
                proposeOutput: TextWriter.Null
            );
            return report.Results.Single();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static List<TsvRow> OneRow(string signature) => [new TsvRow("bat", "ok", signature)];

    [Test]
    public void Diff_ClassMembersInDifferentOrder_Passes()
    {
        FixtureDiff diff = Diff.Compare(OneRow("|b[ae]t"), OneRow("|b[ea]t"));

        Assert.That(diff.AllPassed, Is.True);
    }

    [Test]
    public void Diff_DifferentClassMembers_Fails()
    {
        FixtureDiff diff = Diff.Compare(OneRow("|b[ae]t"), OneRow("|b[ao]t"));

        Assert.That(diff.AllPassed, Is.False);
    }

    [TestCase("|b[(ts)a]t", "|b[a(ts)]t", true)]
    [TestCase("|b[(ts)a]t", "|b[(as)t]t", false)]
    [TestCase("|b[(á)e]t", "|b[a(é)]t", false)]
    public void Diff_MultiCharacterClassMembersCompareWhole(string expected, string actual, bool passes)
    {
        Assert.That(Diff.Compare(OneRow(expected), OneRow(actual)).AllPassed, Is.EqualTo(passes));
    }

    [Test]
    public void Diff_NegatedClassMembersInDifferentOrder_PassesButNegationStillMatters()
    {
        Assert.That(Diff.Compare(OneRow("|b[^ae]t"), OneRow("|b[^ea]t")).AllPassed, Is.True);
        Assert.That(Diff.Compare(OneRow("|b[^ae]t"), OneRow("|b[ae]t")).AllPassed, Is.False);
    }

    [Test]
    public void CompareRuleTraceMultisets_SameSignatureWithDistinctTraces_PassesRegardlessOfOrder()
    {
        const string Signature = "DAK+IMO|dakimo";
        var expected = new (string Signature, IEnumerable<string> RuleIds)[]
        {
            (Signature, new[] { "crLeftHead", "crShared" }),
            (Signature, new[] { "crRightHead" }),
        };
        var actual = new (string Signature, IEnumerable<string> RuleIds)[]
        {
            (Signature, new[] { "crRightHead" }),
            (Signature, new[] { "crShared", "crLeftHead" }),
        };

        Assert.That(Runner.CompareRuleTraceMultisets(expected, actual), Is.Empty);
    }

    [Test]
    public void CompareRuleTraceMultisets_WrongTraceForSameSignature_Fails()
    {
        const string Signature = "DAK+IMO|dakimo";
        var expected = new (string Signature, IEnumerable<string> RuleIds)[] { (Signature, new[] { "crLeftHead" }) };
        var actual = new (string Signature, IEnumerable<string> RuleIds)[] { (Signature, new[] { "crWrongHead" }) };

        List<string> details = Runner.CompareRuleTraceMultisets(expected, actual);

        Assert.That(details, Has.Count.EqualTo(2));
        Assert.That(details, Has.Some.Contains("rules [crLeftHead]: declared 1, traced 0"));
        Assert.That(details, Has.Some.Contains("rules [crWrongHead]: declared 0, traced 1"));
    }

    [Test]
    public void CompareRuleTraceMultisets_DuplicateTraceMultiplicityMustMatch()
    {
        const string Signature = "DAK+IMO|dakimo";
        var expected = new (string Signature, IEnumerable<string> RuleIds)[]
        {
            (Signature, new[] { "crLeftHead" }),
            (Signature, new[] { "crLeftHead" }),
        };
        var actual = new (string Signature, IEnumerable<string> RuleIds)[]
        {
            (Signature, new[] { "crLeftHead" }),
            (Signature, new[] { "crRightHead" }),
        };

        List<string> details = Runner.CompareRuleTraceMultisets(expected, actual);

        Assert.That(details, Has.Count.EqualTo(2));
        Assert.That(details, Has.Some.Contains("rules [crLeftHead]: declared 2, traced 1"));
        Assert.That(details, Has.Some.Contains("rules [crRightHead]: declared 0, traced 1"));
    }

    [Test]
    public void CompareRuleTraceMultisets_BracketClassMembersInDifferentOrder_Passes()
    {
        var expected = new (string Signature, IEnumerable<string> RuleIds)[] { ("|b[ea]t", new[] { "crLeftHead" }) };
        var actual = new (string Signature, IEnumerable<string> RuleIds)[] { ("|b[ae]t", new[] { "crLeftHead" }) };

        Assert.That(Runner.CompareRuleTraceMultisets(expected, actual), Is.Empty);
    }

    [Test]
    public void RunSelfCheck_ExpectCrashFixtureThatTimesOut_Fails()
    {
        FixtureResult result = RunSlowFixtureOverBudget("\nexpect_crash: true");

        Assert.That(result.Outcome, Is.EqualTo(FixtureOutcome.Failed), result.Reason);
    }

    [Test]
    public void RunSelfCheck_TimedOutFixture_ReportsNoWordResults()
    {
        FixtureResult result = RunSlowFixtureOverBudget("");

        Assert.Multiple(() =>
        {
            Assert.That(result.Outcome, Is.EqualTo(FixtureOutcome.Failed), result.Reason);
            Assert.That(result.WordResults, Is.Empty);
        });
    }

    [Test]
    public void RunSelfCheck_ExpectCrashFixtureWhoseGrammarTheHarnessRejects_Fails()
    {
        string root = Path.Combine(Path.GetTempPath(), $"harness-failure-{Guid.NewGuid():N}");
        string source = Path.Combine(ConformanceSuite.Root(), "edge-cases", "epenthesis-fed-merge");
        string target = Path.Combine(root, "edge-cases", "epenthesis-fed-merge");
        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        string wordsPath = Path.Combine(target, "words.yaml");
        string words = File.ReadAllText(wordsPath);
        Assert.That(words, Does.Contain("\nwords:\n"));
        File.WriteAllText(wordsPath, words.Replace("\nwords:\n", "\nexpect_crash: true\nwords:\n"));
        // The engine loads this grammar, but the harness's rule index rejects two rules with one name.
        string grammarPath = Path.Combine(target, "grammar.xml");
        string grammar = File.ReadAllText(grammarPath);
        Assert.That(grammar, Does.Contain("<Name>mergeTi</Name>"));
        File.WriteAllText(grammarPath, grammar.Replace("<Name>mergeTi</Name>", "<Name>insertTiAfterBAtEnd</Name>"));
        try
        {
            RunReport report = Runner.RunSelfCheck(
                Fixture.DiscoverAll(root),
                includePathological: true,
                engineCapabilities: Runner.DefaultCapabilities,
                propose: false,
                proposeOutput: TextWriter.Null
            );

            FixtureResult result = report.Results.Single();
            Assert.That(result.Outcome, Is.EqualTo(FixtureOutcome.Failed), result.Reason);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void RunAdapter_ExpectCrashFixture_FailsWhenTheEngineAlsoCrashesOnAnOrdinaryFixture()
    {
        List<Fixture> all = Fixture.DiscoverAll(ConformanceSuite.Root());
        Fixture crash = all.First(fixture => fixture.Words.ExpectCrash);
        Fixture ordinary = all.First(fixture => !fixture.Words.ExpectCrash && fixture.Words.BudgetMs is null);
        var engine = new AlwaysCrashingEngine(crash.Words.Requires.Concat(ordinary.Words.Requires));

        RunReport report = Runner.RunAdapter(new List<Fixture> { crash, ordinary }, engine, includePathological: true);

        FixtureResult crashResult = report.Results.Single(result => result.FixtureId == crash.Id);
        Assert.That(crashResult.Outcome, Is.EqualTo(FixtureOutcome.Failed), crashResult.Reason);
        Assert.That(crashResult.Reason, Does.Contain(ordinary.Id));
    }

    [Test]
    public void FixtureMaterializer_DefaultRunWithOnlyGuessedWords_Throws()
    {
        var words = new WordsYaml();
        var word = new WordEntry { Word = "bat" };
        word.Parses.Add(new ParseEntry { Signature = "BAT|bat", Guess = true });
        words.Words.Add(word);
        var fixture = new Fixture("edge-cases/guessed", Path.GetTempPath(), words);

        var ex = Assert.Catch<InvalidOperationException>(() => FixtureMaterializer.Materialize(fixture))!;
        Assert.That(ex.Message, Does.Contain("run 'default'"));
    }

    [Test]
    public void WordsYamlLoader_NonNumericBudget_ThrowsWordsYamlException()
    {
        string path = Path.Combine(Path.GetTempPath(), $"words-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(path, "language: Probe\nbudget_ms: 5s\nwords: []\n");
        try
        {
            WordsYamlException ex = Assert.Throws<WordsYamlException>(() => WordsYamlLoader.Load(path))!;
            Assert.That(ex.Message, Does.Contain("budget_ms"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void GrammarRuleIndex_TwoRulesWithTheSameName_Throws()
    {
        string path = Path.Combine(Path.GetTempPath(), $"grammar-{Guid.NewGuid():N}.xml");
        File.WriteAllText(
            path,
            """
            <HermitCrabInput>
              <PhonologicalRule id="pr1"><Name>Epenthesis</Name></PhonologicalRule>
              <PhonologicalRule id="pr2"><Name>Epenthesis</Name></PhonologicalRule>
            </HermitCrabInput>
            """
        );
        try
        {
            InvalidDataException ex = Assert.Throws<InvalidDataException>(() => GrammarRuleIndex.Load(path))!;
            Assert.That(ex.Message, Does.Contain("pr1").And.Contain("pr2"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
