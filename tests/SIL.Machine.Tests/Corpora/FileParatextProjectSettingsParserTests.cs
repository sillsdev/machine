using NUnit.Framework;
using SIL.Scripture;

namespace SIL.Machine.Corpora;

public class FileParatextProjectSettingsParserTests
{
    [Test]
    public void Parse()
    {
        FileParatextProjectSettingsParser parser = new(CorporaTestHelpers.UsfmTestProjectPath);
        ParatextProjectSettings settings = parser.Parse();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(settings.Guid, Is.EqualTo("a7e0b3ce0200736062f9f810a444dbfbe64aca35"));
            Assert.That(settings.Name, Is.EqualTo("Tes"));
            Assert.That(settings.FullName, Is.EqualTo("Test"));
            Assert.That(settings.Encoding, Is.EqualTo(System.Text.Encoding.UTF8));
            Assert.That(settings.Versification.BaseVersification, Is.EqualTo(ScrVers.English));
            Assert.That(settings.FileNamePrefix, Is.EqualTo(string.Empty));
            Assert.That(settings.FileNameForm, Is.EqualTo("41MAT"));
            Assert.That(settings.FileNameSuffix, Is.EqualTo("Tes.SFM"));
            Assert.That(settings.BiblicalTermsListType, Is.EqualTo("Project"));
            Assert.That(settings.BiblicalTermsProjectName, Is.EqualTo("Tes"));
            Assert.That(settings.BiblicalTermsFileName, Is.EqualTo("ProjectBiblicalTerms.xml"));
            Assert.That(settings.LanguageCode, Is.EqualTo("en"));
            Assert.That(settings.TranslationType, Is.EqualTo("Standard"));
            Assert.That(settings.NormalizationForm, Is.EqualTo("NFC"));
            Assert.That(settings.Language, Is.EqualTo("English"));
            Assert.That(settings.Visibility, Is.EqualTo("Public"));
            Assert.That(settings.AllowInvisibleChars, Is.False);
        }
    }

    [Test]
    public void Parse_CustomStylesheet()
    {
        FileParatextProjectSettingsParser parser = new(CorporaTestHelpers.UsfmTestProjectPath);
        ParatextProjectSettings settings = parser.Parse();
        UsfmTag testTag = settings.Stylesheet.GetTag("test");
        Assert.That(testTag.StyleType, Is.EqualTo(UsfmStyleType.Character));
        Assert.That(testTag.TextType, Is.EqualTo(UsfmTextType.Other));
    }

    [TestCase("usfm.sty")]
    [TestCase("mystyle.sty")]
    public void Parse_ProjectStylesheetInProjectFolder(string stylesheetFileName)
    {
        string projectDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(projectDir);
        try
        {
            string settingsXml = File.ReadAllText(Path.Combine(CorporaTestHelpers.UsfmTestProjectPath, "Settings.xml"))
                .Replace("<StyleSheet>usfm.sty</StyleSheet>", $"<StyleSheet>{stylesheetFileName}</StyleSheet>");
            File.WriteAllText(Path.Combine(projectDir, "Settings.xml"), settingsXml);
            File.Copy(
                Path.Combine(CorporaTestHelpers.UsfmTestProjectPath, "Custom.vrs"),
                Path.Combine(projectDir, "Custom.vrs")
            );
            File.WriteAllText(
                Path.Combine(projectDir, stylesheetFileName),
                "\\Marker zown\n\\Name zown - project copy\n\\StyleType Character\n\\TextType Other\n"
            );

            ParatextProjectSettings settings = new FileParatextProjectSettingsParser(projectDir).Parse();

            Assert.That(settings.Stylesheet.GetTag("zown").StyleType, Is.EqualTo(UsfmStyleType.Character));
        }
        finally
        {
            Directory.Delete(projectDir, true);
        }
    }

    [Test]
    public void Parse_ParentProject()
    {
        FileParatextProjectSettingsParser parser = new(CorporaTestHelpers.UsfmTestProjectPath);
        ParatextProjectSettings settings = parser.Parse();

        Assert.That(settings.TranslationType, Is.EqualTo("Standard"));
        Assert.That(settings.Visibility, Is.EqualTo("Public"));
        Assert.That(settings.AllowInvisibleChars, Is.False);

        Assert.That(settings.HasParent);
        Assert.That(settings.IsDaughterProjectOf(settings));
        Assert.That(settings.Parent, Is.Null);

        parser = new(CorporaTestHelpers.UsfmTestProjectPath, parentSettings: settings);
        settings = parser.Parse();
        Assert.That(settings.HasParent);
        Assert.That(settings.IsDaughterProjectOf(settings));
        Assert.That(settings.Parent, Is.Not.Null);
    }
}
