using NUnit.Framework;
using SIL.Machine.Tokenization;

namespace SIL.Machine.Translation;

[TestFixture]
public class TranslationResultBuilderTests
{
    [Test]
    public void ToResult_NoError_ErrorIsNull()
    {
        var builder = new TranslationResultBuilder(new[] { "a" })
        {
            TargetDetokenizer = WhitespaceDetokenizer.Instance,
        };
        Assert.That(builder.ToResult().Error, Is.Null);
    }

    [Test]
    public void ToResult_Error_ErrorIsPropagated()
    {
        var builder = new TranslationResultBuilder(new[] { "a" })
        {
            TargetDetokenizer = WhitespaceDetokenizer.Instance,
        };
        Assert.That(builder.ToResult(error: "boom").Error, Is.EqualTo("boom"));
    }

    [Test]
    public void LlmSource_IsDistinctFlag()
    {
        Assert.That((int)TranslationSources.Llm, Is.EqualTo(0x10));
    }
}
