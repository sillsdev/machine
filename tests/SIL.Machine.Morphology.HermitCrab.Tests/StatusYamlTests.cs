using NUnit.Framework;
using SIL.Machine.Morphology.HermitCrab.Conformance;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public sealed class StatusYamlTests
{
    private static readonly string Head = new('b', 40);

    private static string MiniSuite(string statusYaml)
    {
        string root = Path.Combine(Path.GetTempPath(), $"status-suite-{Guid.NewGuid():N}");
        string source = Path.Combine(ConformanceSuite.Root(), "edge-cases", "deep-optional-affix-nesting");
        string target = Path.Combine(root, "edge-cases", "tagged");
        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        if (statusYaml.Length > 0)
            File.WriteAllText(Path.Combine(root, "status.yaml"), statusYaml);
        return root;
    }

    private static string Row(string extra = "") =>
        "version: 1\nexceptions:\n"
        + "  - case: edge-cases/tagged\n    kind: pending-upstream\n    ref: sillsdev/machine#615\n"
        + $"    ref_type: pr\n    head: {Head}\n    affects: engine\n    reason: waits for the engine change\n{extra}";

    [Test]
    public void AWholeCaseRowBecomesTheTestCasesUpstreamEntry()
    {
        string root = MiniSuite(Row());
        try
        {
            Fixture fixture = Fixture.DiscoverAll(root).Single();
            Assert.That(fixture.Words.Exceptions, Has.Count.EqualTo(1));
            UpstreamEntry entry = fixture.Words.Upstream.Single();
            Assert.That(entry.Ref, Is.EqualTo("sillsdev/machine#615"));
            Assert.That(entry.Kind, Is.EqualTo("pr"));
            Assert.That(entry.Head, Is.EqualTo(Head));
            Assert.That(entry.IsEngine, Is.True);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void AbsentStatusYamlMeansNoExceptions()
    {
        string root = MiniSuite("");
        try
        {
            Fixture fixture = Fixture.DiscoverAll(root).Single();
            Assert.That(fixture.Words.Exceptions, Is.Empty);
            Assert.That(fixture.Words.Upstream, Is.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void ARowNamingNoTestCaseIsAnError()
    {
        string root = MiniSuite(Row().Replace("edge-cases/tagged", "edge-cases/missing"));
        try
        {
            Assert.That(
                () => Fixture.DiscoverAll(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("names no test case")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void AWordRowNeedsAnExistingWordAndAnIntendedAnswer()
    {
        string root = MiniSuite(Row("    word: nonexistent\n    intended: R0\n"));
        try
        {
            Assert.That(
                () => Fixture.DiscoverAll(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("has no word")
            );
            File.WriteAllText(Path.Combine(root, "status.yaml"), Row("    word: x\n"));
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("intended")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void AWordRowIsAnExceptionButNotAnUpstreamEntry()
    {
        string root = MiniSuite(Row("    word: k\n    intended: R0\n"));
        try
        {
            Fixture fixture = Fixture.DiscoverAll(root).Single();
            Assert.That(fixture.Words.Exceptions.Single().Word, Is.EqualTo("k"));
            Assert.That(fixture.Words.Upstream, Is.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void DuplicateRowsAndAnIssueWithAHeadAreErrors()
    {
        string duplicate = Row() + Row().Replace("version: 1\nexceptions:\n", "");
        string root = MiniSuite(duplicate);
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("duplicate exception")
            );
            File.WriteAllText(Path.Combine(root, "status.yaml"), Row().Replace("ref_type: pr", "ref_type: issue"));
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("only a pr has a 'head'")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void UnknownKeysAndBadKindsAreErrors()
    {
        string root = MiniSuite(Row("    surprise: 1\n"));
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("unknown key")
            );
            File.WriteAllText(Path.Combine(root, "status.yaml"), Row().Replace("pending-upstream", "aspirational"));
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("kind must be")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Gives the one test case a variant that repeats its words, with no parses.</summary>
    private static void AddVariant(string root, string name)
    {
        string path = Path.Combine(root, "edge-cases", "tagged", "words.yaml");
        string text = File.ReadAllText(path).Replace("requires: []", "requires: [morpher-settings]");
        IEnumerable<string> words = text.Split('\n')
            .Where(line => line.StartsWith("  - word: ", StringComparison.Ordinal))
            .Select(line => $"  - word: {line["  - word: ".Length..]}\n    note: n\n    expect_fail: true\n");
        File.WriteAllText(
            path,
            text + $"variants:\n- name: {name}\n  morpher:\n    DelReapps: 1\n  words:\n{string.Concat(words)}"
        );
    }

    private static string LoaderRow(string extra) =>
        "version: 1\nexceptions:\n"
        + "  - case: edge-cases/tagged\n    kind: pending-upstream\n    ref: jira:LT-22922\n"
        + $"    ref_type: issue\n    affects: loader\n    reason: the loader lacks it\n{extra}";

    [Test]
    public void AWordRowMayNameAVariantAndItIsKept()
    {
        string root = MiniSuite(Row("    word: k\n    intended: R0\n    variant: other\n"));
        try
        {
            Assert.That(StatusYamlLoader.LoadIfPresent(root).Single().Variant, Is.EqualTo("other"));
            File.WriteAllText(Path.Combine(root, "status.yaml"), Row("    word: k\n    intended: R0\n"));
            Assert.That(StatusYamlLoader.LoadIfPresent(root).Single().Variant, Is.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void AVariantNeedsAWordRow()
    {
        string root = MiniSuite(Row("    variant: other\n"));
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("'variant' belongs to a word exception")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void AVariantMustNameAVariantOfTheTestCase()
    {
        string root = MiniSuite(Row("    word: k\n    intended: R0\n    variant: nonexistent\n"));
        try
        {
            Assert.That(
                () => Fixture.DiscoverAll(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("has no variant 'nonexistent'")
            );
            AddVariant(root, "nonexistent");
            Assert.That(
                Fixture.DiscoverAll(root).Single().Words.Exceptions.Single().Variant,
                Is.EqualTo("nonexistent")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void TheSameWordRowForTwoVariantsIsNotADuplicate()
    {
        string one = Row("    word: k\n    intended: R0\n    variant: a\n");
        string two = Row("    word: k\n    intended: R0\n    variant: b\n").Replace("version: 1\nexceptions:\n", "");
        string root = MiniSuite(one + two);
        try
        {
            Assert.That(StatusYamlLoader.LoadIfPresent(root), Has.Count.EqualTo(2));
            File.WriteAllText(Path.Combine(root, "status.yaml"), one + one.Replace("version: 1\nexceptions:\n", ""));
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("duplicate exception")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void ALoaderRowCarriesItsShapesOnTheUpstreamEntry()
    {
        string root = MiniSuite(LoaderRow("    shapes:\n      - derivational-rule/subrule/RequiredEnvironments\n"));
        try
        {
            Fixture fixture = Fixture.DiscoverAll(root).Single();
            Assert.That(
                fixture.Words.Upstream.Single().Shapes,
                Is.EqualTo(new[] { "derivational-rule/subrule/RequiredEnvironments" })
            );
            File.WriteAllText(Path.Combine(root, "status.yaml"), LoaderRow(""));
            Assert.That(StatusYamlLoader.LoadIfPresent(root).Single().Upstream.Shapes, Is.Null.Or.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestCase("    shapes:\n      - a/b\n", "affects 'loader'", true)]
    [TestCase("    shapes: []\n", "non-empty sequence", false)]
    [TestCase("    shapes: a/b\n", "non-empty sequence", false)]
    [TestCase("    shapes:\n      - a/b\n      - a/b\n", "twice", false)]
    [TestCase("    shapes:\n      - \"\"\n", "non-empty scalar", false)]
    [TestCase("    word: k\n    intended: R0\n    shapes:\n      - a/b\n", "affects 'loader'", false)]
    public void ShapesAreOnlyForAWholeCaseLoaderRowAndMustBeADistinctList(string extra, string message, bool engineRow)
    {
        string root = MiniSuite(engineRow ? Row(extra) : LoaderRow(extra));
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain(message)
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string V2Row(string extra = "", bool wholeCase = false) =>
        "version: 2\nexceptions:\n"
        + "  - case: edge-cases/tagged\n"
        + (wholeCase ? "    kind: pending-upstream\n" : "    kind: engine-deviation\n")
        + "    ref: sillsdev/machine#615\n"
        + $"    ref_type: pr\n    head: {Head}\n    affects: engine\n    reason: tracks engine behavior\n{extra}";

    private static string DeviationSuite(string statusYaml, string wordsYamlBody)
    {
        string root = Path.Combine(Path.GetTempPath(), $"status-v2-suite-{Guid.NewGuid():N}");
        string source = Path.Combine(ConformanceSuite.Root(), "edge-cases", "deep-optional-affix-nesting");
        string target = Path.Combine(root, "edge-cases", "tagged");
        Directory.CreateDirectory(target);
        File.Copy(Path.Combine(source, "grammar.xml"), Path.Combine(target, "grammar.xml"));
        File.WriteAllText(
            Path.Combine(target, "words.yaml"),
            "language: DeviationTest\ninspired_by: [test]\nsources:\n  - test\nrequires: []\nwords:\n" + wordsYamlBody
        );
        if (statusYaml.Length > 0)
            File.WriteAllText(Path.Combine(root, "status.yaml"), statusYaml);
        return root;
    }

    [Test]
    public void V2WholeCasePendingUpstreamRowBecomesUpstreamEntry()
    {
        string root = MiniSuite(V2Row(wholeCase: true));
        try
        {
            Fixture fixture = Fixture.DiscoverAll(root).Single();
            Assert.That(fixture.Words.Exceptions, Has.Count.EqualTo(1));
            Assert.That(fixture.Words.Upstream, Has.Count.EqualTo(1));
            Assert.That(fixture.Words.Upstream.Single().Ref, Is.EqualTo("sillsdev/machine#615"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void V2WordEngineDeviationRowKeepsEngineAndActualAndIsNotUpstream()
    {
        string root = MiniSuite(V2Row("    word: k\n    engine: hermitcrab\n    actual: no parse\n"));
        try
        {
            Fixture fixture = Fixture.DiscoverAll(root).Single();
            StatusException ex = fixture.Words.Exceptions.Single();
            Assert.That(ex.Kind, Is.EqualTo(StatusException.EngineDeviation));
            Assert.That(ex.Engine, Is.EqualTo("hermitcrab"));
            Assert.That(ex.Actual, Is.EqualTo("no parse"));
            Assert.That(ex.Intended, Is.Empty);
            Assert.That(fixture.Words.Upstream, Is.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestCase("    word: k\n    engine: hermitcrab\n    actual: R0\n    intended: R0\n", "intended")]
    [TestCase("    word: k\n    actual: R0\n", "missing required key 'engine'")]
    [TestCase("    word: k\n    engine: hermitcrab\n", "missing required key 'actual'")]
    public void V2WordRowValidationErrors(string extra, string expectedMessage)
    {
        string root = MiniSuite(V2Row(extra));
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain(expectedMessage)
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void V2WordRowMustHaveKindEngineDeviation()
    {
        string yaml = V2Row("    word: k\n    engine: hermitcrab\n    actual: R0\n", wholeCase: true);
        string root = MiniSuite(yaml);
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("engine-deviation")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestCase("    engine: hermitcrab\n", "'engine' belongs to a word exception")]
    [TestCase("    actual: R0\n", "'actual' belongs to a word exception")]
    [TestCase("    intended: R0\n", "'intended' is not allowed in status.yaml version 2")]
    public void V2WholeCaseRowDisallowsWordFields(string extra, string expectedMessage)
    {
        string root = MiniSuite(V2Row(extra, wholeCase: true));
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain(expectedMessage)
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void V2WholeCaseRowMustHaveKindPendingUpstream()
    {
        string root = MiniSuite(V2Row());
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("pending-upstream")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestCase("    word: k\n    intended: R0\n    engine: hermitcrab\n", "only allowed in status.yaml version 2")]
    [TestCase("    word: k\n    intended: R0\n    actual: R0\n", "only allowed in status.yaml version 2")]
    public void V1DisallowsEngineAndActual(string extra, string expectedMessage)
    {
        string root = MiniSuite(Row(extra));
        try
        {
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain(expectedMessage)
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void V2SameWordForTwoEnginesIsNotADuplicate()
    {
        string one = V2Row("    word: k\n    engine: hermitcrab\n    actual: no parse\n");
        string two = V2Row("    word: k\n    engine: other\n    actual: no parse\n")
            .Replace("version: 2\nexceptions:\n", "");
        string root = MiniSuite(one + two);
        try
        {
            Assert.That(StatusYamlLoader.LoadIfPresent(root), Has.Count.EqualTo(2));
            File.WriteAllText(Path.Combine(root, "status.yaml"), one + one.Replace("version: 2\nexceptions:\n", ""));
            Assert.That(
                () => StatusYamlLoader.LoadIfPresent(root),
                Throws.TypeOf<WordsYamlException>().With.Message.Contain("duplicate exception")
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void Runner_EngineDeviationMatchingActual_Passes()
    {
        string words =
            "  - word: \"k\"\n"
            + "    note: contract differs from HC\n"
            + "    provenance: test\n"
            + "    expect_fail: true\n";
        string status = V2Row("    word: k\n    engine: hermitcrab\n    actual: \"K|k\"\n");
        string root = DeviationSuite(status, words);
        try
        {
            RunReport report = Runner.RunSelfCheck(
                Fixture.DiscoverAll(root),
                includePathological: false,
                engineCapabilities: Runner.DefaultCapabilities,
                propose: false,
                proposeOutput: TextWriter.Null
            );
            WordResult word = report.Results.Single().WordResults.Single();
            Assert.That(word.Passed, Is.True);
            Assert.That(word.Detail, Is.EqualTo("ok (tracked hermitcrab deviation)"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void Runner_EngineDeviationNoParseMatchingActual_Passes()
    {
        string words =
            "  - word: \"x\"\n"
            + "    note: contract expects parse but HC returns none\n"
            + "    provenance: test\n"
            + "    parses:\n"
            + "      - signature: \"X|x\"\n"
            + "        rules: []\n";
        string status = V2Row("    word: x\n    engine: hermitcrab\n    actual: no parse\n");
        string root = DeviationSuite(status, words);
        try
        {
            RunReport report = Runner.RunSelfCheck(
                Fixture.DiscoverAll(root),
                includePathological: false,
                engineCapabilities: Runner.DefaultCapabilities,
                propose: false,
                proposeOutput: TextWriter.Null
            );
            WordResult word = report.Results.Single().WordResults.Single();
            Assert.That(word.Passed, Is.True);
            Assert.That(word.Detail, Is.EqualTo("ok (tracked hermitcrab deviation)"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void Runner_EngineDeviationMatchesContract_FailsWithXPassAndSkipsPropose()
    {
        string words =
            "  - word: \"k\"\n"
            + "    note: matches HC now\n"
            + "    provenance: test\n"
            + "    parses:\n"
            + "      - signature: \"K|k\"\n"
            + "        rules: []\n";
        string status = V2Row("    word: k\n    engine: hermitcrab\n    actual: no parse\n");
        string root = DeviationSuite(status, words);
        using var propose = new StringWriter();
        try
        {
            RunReport report = Runner.RunSelfCheck(
                Fixture.DiscoverAll(root),
                includePathological: false,
                engineCapabilities: Runner.DefaultCapabilities,
                propose: true,
                proposeOutput: propose
            );
            WordResult word = report.Results.Single().WordResults.Single();
            Assert.That(word.Passed, Is.False);
            Assert.That(word.Detail, Does.StartWith("XPASS: HermitCrab now matches words.yaml contract"));
            Assert.That(propose.ToString(), Is.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void Runner_EngineDeviationMismatchingActual_FailsWithDeviationDetails()
    {
        string words =
            "  - word: \"k\"\n"
            + "    note: contract differs from HC\n"
            + "    provenance: test\n"
            + "    expect_fail: true\n";
        string status = V2Row("    word: k\n    engine: hermitcrab\n    actual: no parse\n");
        string root = DeviationSuite(status, words);
        try
        {
            RunReport report = Runner.RunSelfCheck(
                Fixture.DiscoverAll(root),
                includePathological: false,
                engineCapabilities: Runner.DefaultCapabilities,
                propose: false,
                proposeOutput: TextWriter.Null
            );
            WordResult word = report.Results.Single().WordResults.Single();
            Assert.That(word.Passed, Is.False);
            Assert.That(word.Detail, Is.EqualTo("expected hermitcrab deviation [no parse] got [K|k]"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
