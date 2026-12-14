using System.Text;
using SIL.Scripture;

namespace SIL.Machine.Corpora;

public class DefaultParatextProjectSettings(
    string id = "Id",
    string name = "Test",
    string fullName = "TestProject",
    Encoding? encoding = null,
    ScrVers? versification = null,
    UsfmStylesheet? stylesheet = null,
    string fileNamePrefix = "",
    string fileNameForm = "41MAT",
    string fileNameSuffix = "Test.SFM",
    string biblicalTermsListType = "Project",
    string biblicalTermsProjectName = "Test",
    string biblicalTermsFileName = "ProjectBiblicalTerms.xml",
    string languageCode = "en",
    string translationType = "Standard",
    string normalizationForm = "Undefined",
    string language = "",
    string visibility = "",
    bool allowInvisibleChars = false,
    string? parentGuid = null,
    string? parentName = null,
    ParatextProjectSettings? parentSettings = null
)
    : ParatextProjectSettings(
        guid: id,
        name: name,
        fullName: fullName,
        encoding: encoding ?? Encoding.UTF8,
        versification: versification ?? ScrVers.English,
        stylesheet: stylesheet ?? new UsfmStylesheet("usfm.sty"),
        fileNamePrefix: fileNamePrefix,
        fileNameForm: fileNameForm,
        fileNameSuffix: fileNameSuffix,
        biblicalTermsListType: biblicalTermsListType,
        biblicalTermsProjectName: biblicalTermsProjectName,
        biblicalTermsFileName: biblicalTermsFileName,
        languageCode: languageCode,
        translationType: translationType,
        normalizationForm: normalizationForm,
        language: language,
        visibility: visibility,
        allowInvisibleChars: allowInvisibleChars,
        parentGuid: parentGuid,
        parentName: parentName,
        parentSettings: parentSettings
    );
