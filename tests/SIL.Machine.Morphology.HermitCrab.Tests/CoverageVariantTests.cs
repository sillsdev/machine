using NUnit.Framework;
using SIL.Machine.Morphology.HermitCrab.Conformance;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public sealed class CoverageVariantTests
{
    [Test]
    public void RuleUsedOnlyByVariantWordIsNotDead()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"hc-variant-cov-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(
                Path.Combine(dir, "grammar.xml"),
                "<HermitCrabInput><MorphologicalRule id=\"r_default\"/><MorphologicalRule id=\"r_variant\"/>"
                    + "<MorphologicalRule id=\"r_blocked\"/><MorphologicalRule id=\"r_dead\"/></HermitCrabInput>"
            );

            var words = new WordsYaml { Language = "xx" };
            var defaultWord = new WordEntry { Word = "a" };
            var defaultParse = new ParseEntry { Signature = "s" };
            defaultParse.Rules.Add("r_default");
            defaultWord.Parses.Add(defaultParse);
            words.Words.Add(defaultWord);

            var variantWords = new List<WordEntry>();
            var variantWord = new WordEntry { Word = "b" };
            var variantParse = new ParseEntry { Signature = "t" };
            variantParse.Rules.Add("r_variant");
            variantParse.Exercises.Add("construct-only-in-variant");
            variantWord.Parses.Add(variantParse);
            variantWords.Add(variantWord);
            var failWord = new WordEntry { Word = "c", ExpectFail = true };
            failWord.BlockedBy.Add("r_blocked");
            variantWords.Add(failWord);
            words.Variants.Add(new WordRun("v", words.Morpher, variantWords));

            string coverage = Path.Combine(dir, "coverage.csv");
            CoverageReport.CoverageResult result = CoverageReport.WriteCsvs(
                new List<Fixture> { new("edge-cases/x", dir, words) },
                coverage,
                Path.Combine(dir, "rules.csv")
            );

            Assert.That(result.DeadRules.Select(d => d.RuleId), Is.EqualTo(new[] { "r_dead" }));
            Assert.That(File.ReadAllText(Path.Combine(dir, "rules.csv")), Does.Contain("xx,r_variant,b"));
            Assert.That(File.ReadAllText(Path.Combine(dir, "rules.csv")), Does.Contain("xx,r_blocked,!c"));
            Assert.That(File.ReadAllText(coverage), Does.Not.Contain("construct-only-in-variant"));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
