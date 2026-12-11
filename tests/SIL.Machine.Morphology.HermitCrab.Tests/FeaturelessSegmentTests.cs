using NUnit.Framework;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public class FeaturelessSegmentTests
{
    // A segment with no <FeatureValue> must be loaded the way HCLoader loads a featureless phoneme (fs = null,
    // HCLoader.cs:2725-2727), so the table keys it by its own spelling (StrRep) and two such letters stay distinct.
    private const string Xml =
        @"<?xml version=""1.0"" encoding=""utf-8""?>
<HermitCrabInput>
  <Language>
    <Name>Featureless</Name>
    <PartsOfSpeech><PartOfSpeech id=""posN""><Name>N</Name></PartOfSpeech></PartsOfSpeech>
    <PhonologicalFeatureSystem>
      <SymbolicFeature id=""voc""><Name>voc</Name><Symbols><Symbol id=""vocP"">+</Symbol><Symbol id=""vocM"">-</Symbol></Symbols></SymbolicFeature>
    </PhonologicalFeatureSystem>
    <CharacterDefinitionTable id=""t1""><Name>Main</Name><SegmentDefinitions>
      <SegmentDefinition id=""cP""><Representations><Representation>p</Representation></Representations><FeatureValue feature=""voc"" symbolValues=""vocM""/></SegmentDefinition>
      <SegmentDefinition id=""cA""><Representations><Representation>a</Representation></Representations><FeatureValue feature=""voc"" symbolValues=""vocP""/></SegmentDefinition>
      <SegmentDefinition id=""cQ""><Representations><Representation>q</Representation></Representations></SegmentDefinition>
      <SegmentDefinition id=""cG""><Representations><Representation>g</Representation></Representations></SegmentDefinition>
    </SegmentDefinitions></CharacterDefinitionTable>
    <Strata><Stratum characterDefinitionTable=""t1""><Name>Main</Name><LexicalEntries>
      <LexicalEntry id=""e1"" partOfSpeech=""posN""><Allomorphs><Allomorph id=""a1""><PhoneticShape>pqp</PhoneticShape></Allomorph></Allomorphs><MorphemeId>R_pqp</MorphemeId><Gloss>pqp</Gloss></LexicalEntry>
    </LexicalEntries></Stratum></Strata>
  </Language>
</HermitCrabInput>";

    private static Language Load()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            File.WriteAllText(path, Xml);
            return XmlLanguageLoader.Load(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string[] Parse(Language language, string word)
    {
        var morpher = new Morpher(new TraceManager(), language);
        return morpher.ParseWord(word, out _).Select(w => w.ToString()).ToArray();
    }

    [Test]
    public void TwoFeaturelessSegments_StayDistinct()
    {
        Language language = Load();
        Assert.That(Parse(language, "pqp"), Has.Length.EqualTo(1));
        Assert.That(Parse(language, "pgp"), Is.Empty);
    }

    [Test]
    public void FeaturelessSegment_StillUnifiesWithFeaturedSegment()
    {
        Language language = Load();
        Assert.That(Parse(language, "pap"), Has.Length.EqualTo(1));
    }
}
