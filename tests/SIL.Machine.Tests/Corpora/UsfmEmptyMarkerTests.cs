using NUnit.Framework;

namespace SIL.Machine.Corpora;

[TestFixture]
public class UsfmEmptyMarkerTests
{
    [TestCase("\\|\\*")]
    [TestCase("\\|")]
    [TestCase("\\p \\| x")]
    [TestCase("\\\\")]
    [TestCase("\\ ")]
    public void Tokenize_EmptyMarker_DoesNotThrow(string usfm)
    {
        Assert.DoesNotThrow(() => new UsfmTokenizer().Tokenize(usfm));
        Assert.DoesNotThrow(() => new UsfmTokenizer().Tokenize(usfm, preserveWhitespace: true));
        Assert.DoesNotThrow(() => UsfmParser.Parse(usfm, new UsfmParserHandlerBase()));
    }
}
