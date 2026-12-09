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
}
