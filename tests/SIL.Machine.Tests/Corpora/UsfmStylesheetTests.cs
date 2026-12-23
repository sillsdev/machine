using System.Text;
using NUnit.Framework;

namespace SIL.Machine.Corpora;

public class UsfmStylesheetTests
{
    [TestCase("iso-8859-1")]
    [TestCase("utf-8")]
    [TestCase("utf-8-no-bom")]
    [TestCase("utf-16")]
    [TestCase("utf-16BE")]
    public void Load_NonAsciiName(string encodingName)
    {
        // Latin-1 writes the same byte as cp1252 for é; the other UTF cases write a byte order mark
        string fileName = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".sty");
        File.WriteAllText(
            fileName,
            "\\Marker zown\n\\Name versión\n\\StyleType Character\n\\TextType Other\n",
            encodingName == "utf-8-no-bom" ? new UTF8Encoding(false) : Encoding.GetEncoding(encodingName)
        );
        try
        {
            UsfmTag tag = new UsfmStylesheet(fileName).GetTag("zown");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tag.Name, Is.EqualTo("versión"));
                Assert.That(tag.StyleType, Is.EqualTo(UsfmStyleType.Character));
            }
        }
        finally
        {
            File.Delete(fileName);
        }
    }
}
