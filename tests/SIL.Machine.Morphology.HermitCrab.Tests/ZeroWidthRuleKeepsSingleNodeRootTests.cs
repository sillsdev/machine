using NUnit.Framework;

namespace SIL.Machine.Morphology.HermitCrab;

/// <summary>
/// A zero-width rule (a metathesis here) must not take the only node of the root morph it wraps: the
/// next compounding step rebuilds morphs from node parents and would drop the root, leaving
/// <see cref="WordAnalysis.RootMorphemeIndex"/> at -1.
/// </summary>
[TestFixture]
public class ZeroWidthRuleKeepsSingleNodeRootTests
{
    private const string LanguageXml = """
        <?xml version="1.0" encoding="utf-8"?>
        <HermitCrabInput>
          <Language>
            <Name>fuzz403090</Name>
            <PartsOfSpeech><PartOfSpeech id="posV"><Name>v</Name></PartOfSpeech></PartsOfSpeech>
            <PhonologicalFeatureSystem>
              <SymbolicFeature id="featCons"><Name>cons</Name><Symbols><Symbol id="featConsP">+</Symbol><Symbol id="featConsM">-</Symbol></Symbols></SymbolicFeature>
              <SymbolicFeature id="featVoice"><Name>voice</Name><Symbols><Symbol id="featVoiceP">+</Symbol><Symbol id="featVoiceM">-</Symbol></Symbols></SymbolicFeature>
              <SymbolicFeature id="featCont"><Name>cont</Name><Symbols><Symbol id="featContP">+</Symbol><Symbol id="featContM">-</Symbol></Symbols></SymbolicFeature>
              <SymbolicFeature id="featBack"><Name>back</Name><Symbols><Symbol id="featBackP">+</Symbol><Symbol id="featBackM">-</Symbol></Symbols></SymbolicFeature>
            </PhonologicalFeatureSystem>
            <CharacterDefinitionTable id="t1">
              <Name>t1</Name>
              <SegmentDefinitions>
                <SegmentDefinition id="c_a_t1"><Representations><Representation>a</Representation></Representations><FeatureValue feature="featCons" symbolValues="featConsM" /><FeatureValue feature="featVoice" symbolValues="featVoiceP" /><FeatureValue feature="featBack" symbolValues="featBackP" /></SegmentDefinition>
                <SegmentDefinition id="c_p_t1"><Representations><Representation>p</Representation></Representations><FeatureValue feature="featCons" symbolValues="featConsP" /><FeatureValue feature="featVoice" symbolValues="featVoiceM" /><FeatureValue feature="featCont" symbolValues="featContM" /></SegmentDefinition>
                <SegmentDefinition id="c_t_t1"><Representations><Representation>t</Representation></Representations><FeatureValue feature="featCons" symbolValues="featConsP" /><FeatureValue feature="featVoice" symbolValues="featVoiceP" /><FeatureValue feature="featCont" symbolValues="featContM" /></SegmentDefinition>
                <SegmentDefinition id="c_s_t1"><Representations><Representation>s</Representation></Representations><FeatureValue feature="featCons" symbolValues="featConsP" /><FeatureValue feature="featVoice" symbolValues="featVoiceM" /><FeatureValue feature="featCont" symbolValues="featContP" /></SegmentDefinition>
              </SegmentDefinitions>
              <BoundaryDefinitions><BoundaryDefinition id="bnd_t1"><Representations><Representation>+</Representation></Representations></BoundaryDefinition></BoundaryDefinitions>
            </CharacterDefinitionTable>
            <NaturalClasses>
              <FeatureNaturalClass id="ncAny"><Name>Any</Name></FeatureNaturalClass>
              <FeatureNaturalClass id="ncC"><Name>ncC</Name><FeatureValue feature="featCons" symbolValues="featConsP" /></FeatureNaturalClass>
              <FeatureNaturalClass id="ncV"><Name>ncV</Name><FeatureValue feature="featCons" symbolValues="featConsM" /></FeatureNaturalClass>
              <FeatureNaturalClass id="ncStop"><Name>ncStop</Name><FeatureValue feature="featCons" symbolValues="featConsP" /><FeatureValue feature="featCont" symbolValues="featContM" /></FeatureNaturalClass>
              <FeatureNaturalClass id="ncFric"><Name>ncFric</Name><FeatureValue feature="featCons" symbolValues="featConsP" /><FeatureValue feature="featCont" symbolValues="featContP" /></FeatureNaturalClass>
              <FeatureNaturalClass id="ncVoiced"><Name>ncVoiced</Name><FeatureValue feature="featCons" symbolValues="featConsP" /><FeatureValue feature="featVoice" symbolValues="featVoiceP" /></FeatureNaturalClass>
              <FeatureNaturalClass id="ncBack"><Name>ncBack</Name><FeatureValue feature="featBack" symbolValues="featBackP" /></FeatureNaturalClass>
              <FeatureNaturalClass id="ncFront"><Name>ncFront</Name><FeatureValue feature="featBack" symbolValues="featBackM" /></FeatureNaturalClass>
              <SegmentNaturalClass id="sC"><Name>sC</Name><Segment segment="c_p_t1" /><Segment segment="c_t_t1" /><Segment segment="c_s_t1" /></SegmentNaturalClass>
              <SegmentNaturalClass id="sV"><Name>sV</Name><Segment segment="c_a_t1" /></SegmentNaturalClass>
              <SegmentNaturalClass id="sStop"><Name>sStop</Name><Segment segment="c_p_t1" /><Segment segment="c_t_t1" /></SegmentNaturalClass>
              <SegmentNaturalClass id="sFric"><Name>sFric</Name><Segment segment="c_s_t1" /></SegmentNaturalClass>
              <SegmentNaturalClass id="sVoiced"><Name>sVoiced</Name><Segment segment="c_t_t1" /></SegmentNaturalClass>
              <SegmentNaturalClass id="sBack"><Name>sBack</Name><Segment segment="c_a_t1" /></SegmentNaturalClass>
              <SegmentNaturalClass id="sFront"><Name>sFront</Name></SegmentNaturalClass>
            </NaturalClasses>
            <PhonologicalRuleDefinitions>
            </PhonologicalRuleDefinitions>
            <Strata>
              <Stratum characterDefinitionTable="t1" morphologicalRuleOrder="unordered" morphologicalRules="mr10 mr16 cr23"><Name>S0</Name><MorphologicalRuleDefinitions>
                  <MorphologicalRule id="mr10" requiredPartsOfSpeech="posV" outputPartOfSpeech="posV"><Name>mr10</Name><MorphologicalSubrules><MorphologicalSubrule id="sub9"><MorphologicalInput><PhoneticSequence id="p6"><SimpleContext naturalClass="ncAny" /></PhoneticSequence><PhoneticSequence id="p7"><SimpleContext naturalClass="ncAny" /></PhoneticSequence><PhoneticSequence id="rest8"><OptionalSegmentSequence min="0" max="-1"><SimpleContext naturalClass="ncAny" /></OptionalSegmentSequence></PhoneticSequence></MorphologicalInput><MorphologicalOutput><CopyFromInput index="p7" /><CopyFromInput index="p6" /><CopyFromInput index="rest8" /></MorphologicalOutput></MorphologicalSubrule></MorphologicalSubrules><MorphemeId>Mmr10</MorphemeId></MorphologicalRule>
                  <MorphologicalRule id="mr16" requiredPartsOfSpeech="posV" outputPartOfSpeech="posV"><Name>mr16</Name><MorphologicalSubrules><MorphologicalSubrule id="sub15"><MorphologicalInput><PhoneticSequence id="pc12"><SimpleContext naturalClass="ncC" /></PhoneticSequence><PhoneticSequence id="pv13"><SimpleContext naturalClass="ncV" /></PhoneticSequence><PhoneticSequence id="rest14"><OptionalSegmentSequence min="0" max="-1"><SimpleContext naturalClass="ncAny" /></OptionalSegmentSequence></PhoneticSequence></MorphologicalInput><MorphologicalOutput><CopyFromInput index="pc12" /><ModifyFromInput index="pv13"><SimpleContext naturalClass="ncV" /></ModifyFromInput><CopyFromInput index="rest14" /></MorphologicalOutput></MorphologicalSubrule></MorphologicalSubrules><MorphemeId>Mmr16</MorphemeId></MorphologicalRule>
                  <CompoundingRule id="cr23" blockable="false" multipleApplication="2" headPartsOfSpeech="posV" nonHeadPartsOfSpeech="posV"><Name>cr23</Name><CompoundingSubrules><CompoundingSubrule><HeadMorphologicalInput><PhoneticSequence id="h24"><OptionalSegmentSequence min="1" max="-1"><SimpleContext naturalClass="ncAny" /></OptionalSegmentSequence></PhoneticSequence></HeadMorphologicalInput><NonHeadMorphologicalInput><PhoneticSequence id="n25"><OptionalSegmentSequence min="1" max="-1"><SimpleContext naturalClass="ncAny" /></OptionalSegmentSequence></PhoneticSequence></NonHeadMorphologicalInput><MorphologicalOutput><CopyFromInput index="h24" /><InsertSegments><PhoneticShape>+</PhoneticShape></InsertSegments><CopyFromInput index="n25" /></MorphologicalOutput></CompoundingSubrule></CompoundingSubrules></CompoundingRule></MorphologicalRuleDefinitions><LexicalEntries>
                  <LexicalEntry id="e2" partOfSpeech="posV"><Allomorphs><Allomorph id="e2a0"><PhoneticShape>pa</PhoneticShape></Allomorph></Allomorphs><MorphemeId>Re2</MorphemeId></LexicalEntry>
                  <LexicalEntry id="e3" partOfSpeech="posV"><Allomorphs><Allomorph id="e3a0"><PhoneticShape>sa</PhoneticShape></Allomorph></Allomorphs><MorphemeId>Re3</MorphemeId></LexicalEntry></LexicalEntries></Stratum>
            </Strata>
          </Language>
        </HermitCrabInput>
        """;

    private static Morpher LoadMorpher()
    {
        string path = Path.Combine(Path.GetTempPath(), "hc-zero-width-root-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, LanguageXml);
        try
        {
            return new Morpher(new TraceManager(), XmlLanguageLoader.Load(path), maxDegreeOfParallelism: 1);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void Aspa_NoAnalysisLosesItsRoot()
    {
        Morpher morpher = LoadMorpher();
        List<WordAnalysis> analyses = morpher.AnalyzeWord("aspa").ToList();
        Assert.That(analyses, Is.Not.Empty);
        Assert.That(analyses.Select(a => a.RootMorphemeIndex), Has.None.LessThan(0));
    }

    [Test]
    public void Aspa_EveryAnalysisGeneratesTheWord()
    {
        Morpher morpher = LoadMorpher();
        foreach (WordAnalysis analysis in morpher.AnalyzeWord("aspa"))
        {
            Assert.That(
                morpher.GenerateWords(analysis),
                Does.Contain("aspa"),
                string.Join("+", analysis.Morphemes.Select(m => m.Id))
            );
        }
    }

    [Test]
    public void Aspa_HasTheFourIntendedSignatures()
    {
        Morpher morpher = LoadMorpher();
        List<Word> parsed = morpher.ParseWord("aspa", out _, false).ToList();
        // Mmr16+Re3+Re2+Mmr10 comes from two derivations; the duplicate is existing behaviour, not new.
        Assert.That(parsed, Has.Count.EqualTo(5));
        List<string> signatures = parsed
            .Select(w =>
                string.Join("+", w.AllomorphsInMorphOrder.Select(a => a.Morpheme.Id))
                + "|"
                + w.Shape.ToRegexString(w.Stratum.CharacterDefinitionTable, true)
            )
            .Distinct()
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();
        Assert.That(
            signatures,
            Is.EqualTo(
                new[]
                {
                    "Mmr16+Re3+Mmr10+Re2|as+?pa",
                    "Mmr16+Re3+Re2+Mmr10|a+?spa",
                    "Re3+Mmr10+Re2|as+?pa",
                    "Re3+Re2+Mmr10|a+?spa",
                }
            )
        );
    }
}
