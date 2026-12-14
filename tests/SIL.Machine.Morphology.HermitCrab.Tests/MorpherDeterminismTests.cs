using NUnit.Framework;

namespace SIL.Machine.Morphology.HermitCrab;

// sillsdev/machine#506: annotations with equal ranges had no total order, so the result of a parse depended on the
// random skip-list levels of each fresh Morpher.
[TestFixture]
public class MorpherDeterminismTests
{
    private const int Repeats = 20;

    private static string FixturePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestData", "FpcDeterminism", name + ".xml");

    private static string Signature(string name, string[] words)
    {
        Language lang = XmlLanguageLoader.Load(FixturePath(name));
        var morpher = new Morpher(new TraceManager(), lang, maxDegreeOfParallelism: 1);
        var rows = new List<string>();
        foreach (string word in words)
        {
            IEnumerable<string> analyses = morpher
                .ParseWord(word)
                .Select(w =>
                    string.Join("+", w.AllomorphsInMorphOrder.Select(a => a.Morpheme.Id))
                    + "|"
                    + w.Shape.ToRegexString(w.Stratum.CharacterDefinitionTable, true)
                )
                .OrderBy(s => s, StringComparer.Ordinal);
            rows.Add(word + " => " + string.Join(" ; ", analyses));
        }
        return string.Join("\n", rows);
    }

    private static void AssertStable(string name, string[] words)
    {
        string first = Signature(name, words);
        for (int i = 1; i < Repeats; i++)
            Assert.That(Signature(name, words), Is.EqualTo(first), $"{name}: run {i} differs from run 0");
    }

    [Test]
    public void ParseWord_TruncateMorphotacticCopyU_SameAnalysesInEveryFreshMorpher() =>
        AssertStable(
            "truncate-morphotactic-copy-u",
            new[]
            {
                "gau",
                "au",
                "sagu",
                "bau",
                "dh",
                "kdh",
                "hdh",
                "fdh",
                "qmo",
                "qmq",
                "m",
                "om",
                "nmo",
                "xpv",
                "xpx",
                "rzrwrw",
                "xp",
                "pv",
                "px",
                "vrzrwrw",
                "vpx",
                "p",
                "vp",
                "rpv",
            }
        );

    [Test]
    public void ParseWord_ZeroWidthMorphemeIdentity_SameAnalysesInEveryFreshMorpher() =>
        AssertStable("zero-width-morpheme-identity", new[] { "sag", "sagu", "sagi", "sagui" });
}
