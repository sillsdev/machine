using NUnit.Framework;

namespace SIL.Machine.Morphology.HermitCrab;

// sillsdev/machine#506: a parse must not depend on the random skip-list levels of a fresh Morpher.
[TestFixture]
public class MorpherDeterminismTests
{
    private const int Repeats = 20;

    private static string FixturePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestData", "FpcDeterminism", name + ".xml");

    // Some fixture morphemes have no MorphemeId; their glosses are unique within each fixture.
    private static string AllomorphKey(Allomorph a) => (a.Morpheme.Id ?? a.Morpheme.Gloss) + "/" + a.Index;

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
                    string.Join("+", w.AllomorphsInMorphOrder.Select(AllomorphKey))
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
        Assert.That(first, Does.Contain("|"), $"{name}: no word parsed");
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
