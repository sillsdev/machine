using NUnit.Framework;
using SIL.Machine.Morphology.HermitCrab.Conformance;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public sealed class ConformanceMorpherFactoryTests
{
    [Test]
    public void DefaultMorpherIsSequentialAndUntraced()
    {
        Fixture fixture = Fixture.DiscoverAll(ConformanceSuite.Root()).First();
        Language language = XmlLanguageLoader.Load(fixture.GrammarPath);

        Morpher morpher = ConformanceMorpherFactory.Create(language, fixture.Words.Morpher);

        Assert.Multiple(() =>
        {
            Assert.That(morpher.MaxDegreeOfParallelism, Is.EqualTo(1));
            Assert.That(morpher.TraceManager.IsTracing, Is.False);
        });
    }

    [Test]
    public void TracingMorpherCanBeCreatedSequentially()
    {
        Fixture fixture = Fixture.DiscoverAll(ConformanceSuite.Root()).First();
        Language language = XmlLanguageLoader.Load(fixture.GrammarPath);

        Morpher morpher = ConformanceMorpherFactory.CreateTracing(language, fixture.Words.Morpher);

        Assert.Multiple(() =>
        {
            Assert.That(morpher.MaxDegreeOfParallelism, Is.EqualTo(1));
            Assert.That(morpher.TraceManager.IsTracing, Is.True);
        });
    }

    [Test]
    public void VerdictParseRefusesATracingMorpher()
    {
        Fixture fixture = Fixture.DiscoverAll(ConformanceSuite.Root()).First();
        Language language = XmlLanguageLoader.Load(fixture.GrammarPath);
        Morpher tracing = ConformanceMorpherFactory.CreateTracing(language, fixture.Words.Morpher);

        Assert.That(
            () => Runner.ParseVerdict(tracing, fixture.Words.Words[0].Word, guessRoot: false),
            Throws.InvalidOperationException
        );
    }

    [Test]
    public void VerdictParseRunsOnAMorpherThatMergesEquivalentAnalyses()
    {
        Fixture fixture = Fixture.DiscoverAll(ConformanceSuite.Root()).First();
        Language language = XmlLanguageLoader.Load(fixture.GrammarPath);
        Morpher untraced = ConformanceMorpherFactory.Create(language, fixture.Words.Morpher);

        Assert.Multiple(() =>
        {
            Assert.That(untraced.TraceManager.IsTracing, Is.False);
            Assert.That(untraced.MergeEquivalentAnalyses, Is.True);
            Assert.That(
                () => Runner.ParseVerdict(untraced, fixture.Words.Words[0].Word, guessRoot: false),
                Throws.Nothing
            );
        });
    }

    [TestCase("<PhonologicalRule id=\"p1\"><Name>p1</Name></PhonologicalRule>", true)]
    [TestCase("<MetathesisRule id=\"m1\"><Name>m1</Name></MetathesisRule>", true)]
    [TestCase("<RealizationalRule id=\"r1\"><Name>r1</Name></RealizationalRule>", true)]
    [TestCase("<MorphologicalRule id=\"a1\"><MorphemeId>a1</MorphemeId></MorphologicalRule>", false)]
    [TestCase("<CompoundingRule id=\"c1\"><Name>c1</Name></CompoundingRule>", false)]
    public void RuleIndexSaysWhetherATraceSuppliesAnyRuleId(string rule, bool expected)
    {
        string path = Path.Combine(Path.GetTempPath(), $"rules-{Guid.NewGuid():N}.xml");
        File.WriteAllText(path, $"<HermitCrabInput>{rule}</HermitCrabInput>");
        try
        {
            Assert.That(GrammarRuleIndex.Load(path).HasTraceAttributedRules, Is.EqualTo(expected));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
