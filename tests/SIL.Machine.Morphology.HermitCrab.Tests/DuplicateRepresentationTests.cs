using NUnit.Framework;

namespace SIL.Machine.Morphology.HermitCrab;

[TestFixture]
public class DuplicateRepresentationTests
{
    [Test]
    public void AddBoundary_DuplicateRepresentation_KeepsFirstAndRecordsSkipped()
    {
        var table = new CharacterDefinitionTable();
        CharacterDefinition first = table.AddBoundary("+");
        CharacterDefinition second = table.AddBoundary(new[] { "-", "+" });

        Assert.That(second, Is.Null);
        Assert.That(table.Count, Is.EqualTo(1));
        Assert.That(table.Contains("-"), Is.False);
        Assert.That(table.SkippedDefinitions, Has.Count.EqualTo(1));
        Assert.That(table.SkippedDefinitions[0].Representations, Is.EqualTo(new[] { "-", "+" }));
        Assert.That(table.SkippedDefinitions[0].Type, Is.EqualTo(HCFeatureSystem.Boundary));
        Assert.That(table.SkippedDefinitions[0].Existing, Is.SameAs(first));
        Assert.That(table.Segment("+", true).Count, Is.EqualTo(1));
    }

    [Test]
    public void AddSegment_DuplicateRepresentation_KeepsFirstAndParses()
    {
        var table = new CharacterDefinitionTable();
        CharacterDefinition first = table.AddSegment("a");
        table.AddSegment("b");
        // "á" and the precomposed form normalize to the same representation
        CharacterDefinition acute = table.AddSegment("á");
        CharacterDefinition dup = table.AddSegment(new[] { "c", "á" });

        Assert.That(dup, Is.Null);
        Assert.That(table.Count, Is.EqualTo(3));
        Assert.That(table.SkippedDefinitions, Has.Count.EqualTo(1));
        Assert.That(table.SkippedDefinitions[0].Type, Is.EqualTo(HCFeatureSystem.Segment));
        Assert.That(table.SkippedDefinitions[0].Representations, Is.EqualTo(new[] { "c", "á" }));
        Assert.That(table.Contains("c"), Is.False);
        Assert.That(table.Segment("abá", false).Count, Is.EqualTo(3));
        Assert.That(first.CharacterDefinitionTable, Is.SameAs(table));
    }

    [Test]
    public void AddBoundary_CollidesWithSegment_IsSkipped()
    {
        var table = new CharacterDefinitionTable();
        CharacterDefinition segment = table.AddSegment("x");
        Assert.That(table.AddBoundary("x"), Is.Null);
        Assert.That(table.SkippedDefinitions[0].Type, Is.EqualTo(HCFeatureSystem.Boundary));
        Assert.That(table.SkippedDefinitions[0].Existing, Is.SameAs(segment));
    }

    private static string DuplicatedXml()
    {
        string source = Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "TestData",
            "XmlLanguageSerializationTests.xml"
        );
        string xml = File.ReadAllText(source);
        const string TableEnd =
            "      </BoundaryDefinitions>\n    </CharacterDefinitionTable>\n    <CharacterDefinitionTable id=\"table2\">";
        xml = xml.Replace("\r\n", "\n");
        Assert.That(xml, Does.Contain(TableEnd));
        xml = xml.Replace(
            "      </SegmentDefinitions>\n      <BoundaryDefinitions>",
            "        <SegmentDefinition id=\"dupseg\"><Representations><Representation>A</Representation></Representations></SegmentDefinition>\n      </SegmentDefinitions>\n      <BoundaryDefinitions>"
        );
        xml = xml.Replace(
            TableEnd,
            "        <BoundaryDefinition id=\"dupbd\"><Representations><Representation>+</Representation></Representations></BoundaryDefinition>\n"
                + TableEnd
        );
        return xml;
    }

    [Test]
    public void XmlLanguageLoader_DuplicateRepresentations_LoadsAndRecordsSkipped()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            File.WriteAllText(path, DuplicatedXml());
            Language lang = XmlLanguageLoader.Load(path);
            CharacterDefinitionTable table = lang.CharacterDefinitionTables.Single(t => t.Name == "table 1");
            Assert.That(table.SkippedDefinitions, Has.Count.EqualTo(2));
            Assert.That(table.SkippedDefinitions[0].Type, Is.EqualTo(HCFeatureSystem.Segment));
            Assert.That(table.SkippedDefinitions[0].Representations, Is.EqualTo(new[] { "A" }));
            Assert.That(table.SkippedDefinitions[1].Type, Is.EqualTo(HCFeatureSystem.Boundary));
            Assert.That(table.SkippedDefinitions[1].Representations, Is.EqualTo(new[] { "+" }));
            Assert.That(table.Segment("a+A", true).Count, Is.EqualTo(3));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static Language LoadWithHandler(string xml, Action<Exception, string>? errorHandler)
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            File.WriteAllText(path, xml);
            return XmlLanguageLoader.Load(path, errorHandler);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static Language LoadWarning(string xml, out IReadOnlyList<XmlLoadWarning> warnings)
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            File.WriteAllText(path, xml);
            return XmlLanguageLoader.Load(path, out warnings);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void XmlLanguageLoader_NaturalClassWithSkippedSegment_IsDroppedWithWarning()
    {
        string xml = DuplicatedXml()
            .Replace(
                "<Segment segment=\"char1\" />\n        <Segment segment=\"char3\" />\n      </SegmentNaturalClass>",
                "<Segment segment=\"char1\" />\n        <Segment segment=\"dupseg\" />\n      </SegmentNaturalClass>"
            );
        Language lang = LoadWarning(xml, out IReadOnlyList<XmlLoadWarning> warnings);

        Assert.That(lang.NaturalClasses.Select(nc => nc.Name), Does.Not.Contain("natural class 2"));
        Assert.That(warnings.Where(w => w.Kind == "NaturalClass").Select(w => w.Id), Is.EqualTo(new[] { "nc2" }));
        Assert.That(warnings.Single(w => w.Kind == "NaturalClass").Reason, Does.Contain("dupseg"));
        // the rule that used nc2 loses that context node and the rest of the grammar still loads
        Assert.That(warnings.Any(w => w.Kind == "SimpleContext" && w.Id == "prule2"), Is.True);
        // a rule that used nc2 in its input loses its allomorph, and the co-occurrence rules naming it are dropped
        Assert.That(warnings.Any(w => w.Kind == "AffixProcessAllomorph"), Is.True);
        Assert.That(warnings.Any(w => w.Kind == "MorphemeCoOccurrenceRule"), Is.True);
        Assert.That(warnings.Any(w => w.Kind == "AllomorphCoOccurrenceRule"), Is.True);
        Assert.That(lang.PhonologicalRules.Count, Is.EqualTo(2));
        CharacterDefinitionTable table = lang.CharacterDefinitionTables.Single(t => t.Name == "table 1");
        Assert.That(table.Segment("a+A", true).Count, Is.EqualTo(3));
    }

    [Test]
    public void XmlLanguageLoader_RuleWithSkippedSegment_DropsThatNodeWithWarning()
    {
        string xml = DuplicatedXml()
            .Replace(
                "<PhoneticSequence>\n                <Segment segment=\"char2\" />",
                "<PhoneticSequence>\n                <Segment segment=\"dupseg\" />"
            );
        Language lang = LoadWarning(xml, out IReadOnlyList<XmlLoadWarning> warnings);

        Assert.That(warnings.Where(w => w.Kind == "Segment").Select(w => w.Id), Is.EqualTo(new[] { "prule1" }));
        Assert.That(lang.PhonologicalRules.Count, Is.EqualTo(2));
        var rule = lang.PhonologicalRules.OfType<PhonologicalRules.RewriteRule>().Single();
        Assert.That(rule.Subrules[0].Rhs.Children.Count, Is.EqualTo(0));
    }

    [Test]
    public void XmlLanguageLoader_MetathesisRuleWithSkippedBoundary_IsDroppedWithWarning()
    {
        string xml = DuplicatedXml()
            .Replace(
                "<Segment id=\"prule2_l\" segment=\"char1\" />",
                "<BoundaryMarker id=\"prule2_l\" boundary=\"dupbd\" />"
            );
        Language lang = LoadWarning(xml, out IReadOnlyList<XmlLoadWarning> warnings);

        Assert.That(lang.PhonologicalRules.OfType<PhonologicalRules.MetathesisRule>(), Is.Empty);
        Assert.That(lang.PhonologicalRules.Count, Is.EqualTo(1));
        Assert.That(warnings.Any(w => w.Kind == "BoundaryMarker" && w.Reason.Contains("dupbd")), Is.True);
        Assert.That(warnings.Any(w => w.Kind == "MetathesisRule" && w.Id == "prule2"), Is.True);
        Assert.That(
            warnings.Count(w => w.Kind == "SegmentDefinition" || w.Kind == "BoundaryDefinition"),
            Is.EqualTo(2)
        );
    }

    // A small grammar whose duplicate "a" (dupseg) and duplicate "+" (dupbd) are skipped, so ncV loses a segment and is
    // dropped. The root "ta" surfaces as "da" through prule1.
    private static string SmallGrammar(
        string rewriteEnvironment,
        string morphologicalSubrules,
        string dSymbol = "sym1",
        string extraEntries = "",
        string extraRules = ""
    )
    {
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <HermitCrabInput>
              <Language>
                <Name>small</Name>
                <PartsOfSpeech><PartOfSpeech id="pos1"><Name>W</Name></PartOfSpeech></PartsOfSpeech>
                <PhonologicalFeatureSystem>
                  <SymbolicFeature id="feat1"><Name>syl</Name>
                    <Symbols><Symbol id="sym1">-</Symbol><Symbol id="sym2">+</Symbol></Symbols>
                  </SymbolicFeature>
                </PhonologicalFeatureSystem>
                <HeadFeatures />
                <CharacterDefinitionTable id="table1">
                  <Name>t1</Name>
                  <SegmentDefinitions>
                    <SegmentDefinition id="char1"><Representations><Representation>t</Representation></Representations><FeatureValue feature="feat1" symbolValues="sym1" /></SegmentDefinition>
                    <SegmentDefinition id="char2"><Representations><Representation>d</Representation></Representations><FeatureValue feature="feat1" symbolValues="{dSymbol}" /></SegmentDefinition>
                    <SegmentDefinition id="char3"><Representations><Representation>a</Representation></Representations><FeatureValue feature="feat1" symbolValues="sym2" /></SegmentDefinition>
                    <SegmentDefinition id="dupseg"><Representations><Representation>a</Representation></Representations><FeatureValue feature="feat1" symbolValues="sym2" /></SegmentDefinition>
                  </SegmentDefinitions>
                  <BoundaryDefinitions>
                    <BoundaryDefinition id="bd1"><Representations><Representation>+</Representation></Representations></BoundaryDefinition>
                    <BoundaryDefinition id="dupbd"><Representations><Representation>+</Representation></Representations></BoundaryDefinition>
                  </BoundaryDefinitions>
                </CharacterDefinitionTable>
                <NaturalClasses>
                  <SegmentNaturalClass id="ncV"><Name>V</Name><Segment segment="char3" /><Segment segment="dupseg" /></SegmentNaturalClass>
                  <FeatureNaturalClass id="ncAll"><Name>all</Name></FeatureNaturalClass>
                </NaturalClasses>
                <PhonologicalRuleDefinitions>
                  <PhonologicalRule id="prule1" multipleApplicationOrder="simultaneous">
                    <Name>t to d</Name>
                    <PhoneticInput><PhoneticSequence><Segment segment="char1" /></PhoneticSequence></PhoneticInput>
                    <PhonologicalSubrules>
                      <PhonologicalSubrule>
                        <PhoneticOutput><PhoneticSequence><Segment segment="char2" /></PhoneticSequence></PhoneticOutput>
                        <Environment><RightEnvironment><PhoneticTemplate><PhoneticSequence>{rewriteEnvironment}</PhoneticSequence></PhoneticTemplate></RightEnvironment></Environment>
                      </PhonologicalSubrule>
                    </PhonologicalSubrules>
                  </PhonologicalRule>
                </PhonologicalRuleDefinitions>
                <Strata>
                  <Stratum characterDefinitionTable="table1" morphologicalRuleOrder="unordered" phonologicalRules="prule1" morphologicalRules="mrule1{(
                extraRules == "" ? "" : " real1"
            )}">
                    <Name>s1</Name>
                    <MorphologicalRuleDefinitions>
                      <MorphologicalRule id="mrule1" outputPartOfSpeech="pos1">
                        <Name>affix</Name>
                        <MorphologicalSubrules>
                          <MorphologicalSubrule id="ms_ok">
                            <MorphologicalInput><PhoneticSequence id="ok_1"><OptionalSegmentSequence min="0" max="-1"><SimpleContext naturalClass="ncAll" /></OptionalSegmentSequence></PhoneticSequence></MorphologicalInput>
                            <MorphologicalOutput><CopyFromInput index="ok_1" /><InsertSegments><PhoneticShape>a</PhoneticShape></InsertSegments></MorphologicalOutput>
                          </MorphologicalSubrule>
                          {morphologicalSubrules}
                        </MorphologicalSubrules>
                      </MorphologicalRule>
                      {extraRules}
                    </MorphologicalRuleDefinitions>
                    <LexicalEntries>
                      <LexicalEntry id="entry1" partOfSpeech="pos1">
                        <Allomorphs><Allomorph id="allo1"><PhoneticShape>ta</PhoneticShape></Allomorph></Allomorphs>
                        <Gloss>root</Gloss>
                      </LexicalEntry>
                      {extraEntries}
                    </LexicalEntries>
                  </Stratum>
                </Strata>
              </Language>
            </HermitCrabInput>
            """;
    }

    private static string[] Analyses(Language lang, string surface)
    {
        var morpher = new Morpher(new TraceManager(), lang);
        return morpher
            .ParseWord(surface)
            .Select(w => string.Join(" ", w.AllomorphsInMorphOrder.Select(m => m.Morpheme.Gloss)))
            .ToArray();
    }

    [Test]
    public void XmlLanguageLoader_RewriteRuleLosesNodes_StillParsesWord()
    {
        Language lang = LoadWarning(
            SmallGrammar("<Segment segment=\"char3\" /><Segment segment=\"dupseg\" />", "", "sym2"),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Where(w => w.Kind == "NaturalClass").Select(w => w.Id), Is.EqualTo(new[] { "ncV" }));
        Assert.That(warnings.Single(w => w.Kind == "Segment").Id, Is.EqualTo("prule1"));
        // the rule kept its "a" context, so "da" still comes from the root "ta"
        Assert.That(Analyses(lang, "da"), Does.Contain("root"));
        // d differs from t here, so the rule really changes t to d and "ta" cannot surface unchanged
        Assert.That(Analyses(lang, "ta"), Is.Empty);
    }

    [Test]
    public void XmlLanguageLoader_RewriteRuleWithSkippedBoundary_DropsNodeAndStillParses()
    {
        Language lang = LoadWarning(
            SmallGrammar("<BoundaryMarker boundary=\"dupbd\" />", ""),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        XmlLoadWarning w = warnings.Single(x => x.Kind == "BoundaryMarker");
        Assert.That(w.Id, Is.EqualTo("prule1"));
        Assert.That(w.Reason, Does.Contain("dupbd"));
        Assert.That(Analyses(lang, "da"), Does.Contain("root"));
    }

    [Test]
    public void XmlLanguageLoader_AffixProcessInputWithDroppedClass_DropsAllomorph()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                """
                <MorphologicalSubrule id="ms_lhs">
                  <MorphologicalInput><PhoneticSequence id="lhs_1"><SimpleContext naturalClass="ncV" /></PhoneticSequence></MorphologicalInput>
                  <MorphologicalOutput><CopyFromInput index="lhs_1" /></MorphologicalOutput>
                </MorphologicalSubrule>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Any(w => w.Kind == "AffixProcessAllomorph" && w.Id == "ms_lhs"), Is.True);
        Assert.That(warnings.Any(w => w.Kind == "SimpleContext" && w.Id == "mrule1"), Is.True);
        var rule = lang.Strata[0].MorphologicalRules.OfType<MorphologicalRules.AffixProcessRule>().Single();
        Assert.That(rule.Allomorphs.Count, Is.EqualTo(1));
    }

    [Test]
    public void XmlLanguageLoader_AffixProcessOutputWithDroppedClass_DropsAllomorph()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                """
                <MorphologicalSubrule id="ms_ins">
                  <MorphologicalInput><PhoneticSequence id="ins_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                  <MorphologicalOutput><CopyFromInput index="ins_1" /><InsertSimpleContext><SimpleContext naturalClass="ncV" /></InsertSimpleContext></MorphologicalOutput>
                </MorphologicalSubrule>
                <MorphologicalSubrule id="ms_mod">
                  <MorphologicalInput><PhoneticSequence id="mod_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                  <MorphologicalOutput><ModifyFromInput index="mod_1"><SimpleContext naturalClass="ncV" /></ModifyFromInput></MorphologicalOutput>
                </MorphologicalSubrule>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(
            warnings.Where(w => w.Kind == "AffixProcessAllomorph").Select(w => w.Id),
            Is.EqualTo(new[] { "ms_ins", "ms_mod" })
        );
        var rule = lang.Strata[0].MorphologicalRules.OfType<MorphologicalRules.AffixProcessRule>().Single();
        Assert.That(rule.Allomorphs.Count, Is.EqualTo(1));
        Assert.That(Analyses(lang, "da"), Is.Not.Null);
    }

    [Test]
    public void XmlLanguageLoader_AllomorphEnvironmentWithDroppedClass_DropsWholeEnvironment()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                """
                <MorphologicalSubrule id="ms_env">
                  <MorphologicalInput><PhoneticSequence id="env_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                  <MorphologicalOutput><CopyFromInput index="env_1" /></MorphologicalOutput>
                  <RequiredEnvironments>
                    <Environment><LeftEnvironment><PhoneticTemplate><PhoneticSequence><SimpleContext naturalClass="ncV" /></PhoneticSequence></PhoneticTemplate></LeftEnvironment></Environment>
                  </RequiredEnvironments>
                </MorphologicalSubrule>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Any(w => w.Kind == "Environment" && w.Id == "mrule1"), Is.True);
        var rule = lang.Strata[0].MorphologicalRules.OfType<MorphologicalRules.AffixProcessRule>().Single();
        Assert.That(rule.Allomorphs.Count, Is.EqualTo(2));
        Assert.That(rule.Allomorphs.Last().Environments, Is.Empty);
    }

    [Test]
    public void XmlLanguageLoader_NodeInNestedOptionalSequence_NamesTheRule()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "<OptionalSegmentSequence id=\"opt1\" min=\"0\" max=\"1\"><Segment segment=\"dupseg\" /></OptionalSegmentSequence>",
                ""
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Where(w => w.Kind == "Segment").Select(w => w.Id), Is.EqualTo(new[] { "prule1" }));
        Assert.That(warnings.Any(w => w.Kind == "OptionalSegmentSequence" && w.Id == "prule1"), Is.True);
        Assert.That(lang.PhonologicalRules.Count, Is.EqualTo(1));
    }

    [Test]
    public void XmlLanguageLoader_AffixAllomorphWithOneBrokenEnvironment_AlsoAppliesWithNoEnvironment()
    {
        // HCLoader.GetValidEnvironments yields a blank environment beside the valid ones when any is invalid.
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                """
                <MorphologicalSubrule id="ms_env2">
                  <MorphologicalInput><PhoneticSequence id="env2_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                  <MorphologicalOutput><CopyFromInput index="env2_1" /></MorphologicalOutput>
                  <RequiredEnvironments>
                    <Environment><LeftEnvironment><PhoneticTemplate><PhoneticSequence><Segment segment="char1" /></PhoneticSequence></PhoneticTemplate></LeftEnvironment></Environment>
                    <Environment><LeftEnvironment><PhoneticTemplate><PhoneticSequence><SimpleContext naturalClass="ncV" /></PhoneticSequence></PhoneticTemplate></LeftEnvironment></Environment>
                  </RequiredEnvironments>
                </MorphologicalSubrule>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Any(w => w.Kind == "Environment" && w.Id == "mrule1"), Is.True);
        Assert.That(
            warnings.Single(w => w.Kind == "AffixProcessAllomorph" && w.Id == "ms_env2").Reason,
            Does.Contain("no required environment")
        );
        var rule = lang.Strata[0].MorphologicalRules.OfType<MorphologicalRules.AffixProcessRule>().Single();
        Assert.That(rule.Allomorphs.Count, Is.EqualTo(2));
        // the valid environment ("t" on the left) is not kept: the allomorph applies anywhere
        Assert.That(rule.Allomorphs.Last().Environments, Is.Empty);
    }

    [Test]
    public void XmlLanguageLoader_AffixAllomorphWithAllValidEnvironments_KeepsThem()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                """
                <MorphologicalSubrule id="ms_env3">
                  <MorphologicalInput><PhoneticSequence id="env3_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                  <MorphologicalOutput><CopyFromInput index="env3_1" /></MorphologicalOutput>
                  <RequiredEnvironments>
                    <Environment><LeftEnvironment><PhoneticTemplate><PhoneticSequence><Segment segment="char1" /></PhoneticSequence></PhoneticTemplate></LeftEnvironment></Environment>
                  </RequiredEnvironments>
                </MorphologicalSubrule>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Any(w => w.Id == "ms_env3"), Is.False);
        var rule = lang.Strata[0].MorphologicalRules.OfType<MorphologicalRules.AffixProcessRule>().Single();
        Assert.That(rule.Allomorphs.Last().Environments.Count, Is.EqualTo(1));
    }

    [Test]
    public void XmlLanguageLoader_UnsegmentableAllomorph_DropsOnlyThatAllomorph()
    {
        // HCLoader.LoadLexEntry catches InvalidShapeException and leaves that allomorph out.
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                "",
                extraEntries: """
                <LexicalEntry id="entry2" partOfSpeech="pos1">
                  <Allomorphs>
                    <Allomorph id="allo2a"><PhoneticShape>tq</PhoneticShape></Allomorph>
                    <Allomorph id="allo2b"><PhoneticShape>d</PhoneticShape></Allomorph>
                  </Allomorphs>
                  <Gloss>two</Gloss>
                </LexicalEntry>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        XmlLoadWarning w = warnings.Single(x => x.Kind == "Allomorph");
        Assert.That(w.Id, Is.EqualTo("allo2a"));
        Assert.That(w.Reason, Does.Contain("tq"));
        LexEntry entry = lang.Strata[0].Entries.Single(e => e.Gloss == "two");
        Assert.That(entry.Allomorphs.Count, Is.EqualTo(1));
        Assert.That(Analyses(lang, "d"), Does.Contain("two"));
    }

    [Test]
    public void XmlLanguageLoader_EntryWhoseOnlyAllomorphIsUnsegmentable_IsDropped()
    {
        // HCLoader.AddEntry adds an entry only when it has an allomorph.
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                "",
                extraEntries: """
                <LexicalEntry id="entry3" partOfSpeech="pos1">
                  <Allomorphs><Allomorph id="allo3"><PhoneticShape>q</PhoneticShape></Allomorph></Allomorphs>
                  <Gloss>three</Gloss>
                </LexicalEntry>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Single(x => x.Kind == "Allomorph").Id, Is.EqualTo("allo3"));
        Assert.That(lang.Strata[0].Entries.Any(e => e.Gloss == "three"), Is.False);
        Assert.That(lang.Strata[0].Entries.Count, Is.EqualTo(1));
    }

    [Test]
    public void XmlLanguageLoader_AffixAllomorphWithAllRequiredEnvironmentsBroken_AppliesWithNoEnvironment()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                """
                <MorphologicalSubrule id="ms_env4">
                  <MorphologicalInput><PhoneticSequence id="env4_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                  <MorphologicalOutput><CopyFromInput index="env4_1" /></MorphologicalOutput>
                  <RequiredEnvironments>
                    <Environment><LeftEnvironment><PhoneticTemplate><PhoneticSequence><SimpleContext naturalClass="ncV" /></PhoneticSequence></PhoneticTemplate></LeftEnvironment></Environment>
                    <Environment><RightEnvironment><PhoneticTemplate><PhoneticSequence><SimpleContext naturalClass="ncV" /></PhoneticSequence></PhoneticTemplate></RightEnvironment></Environment>
                  </RequiredEnvironments>
                </MorphologicalSubrule>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Count(w => w.Kind == "Environment"), Is.EqualTo(2));
        Assert.That(
            warnings.Single(w => w.Kind == "AffixProcessAllomorph" && w.Id == "ms_env4").Reason,
            Does.Contain("no required environment")
        );
        var rule = lang.Strata[0].MorphologicalRules.OfType<MorphologicalRules.AffixProcessRule>().Single();
        Assert.That(rule.Allomorphs.Last().Environments, Is.Empty);
    }

    [Test]
    public void XmlLanguageLoader_UnsegmentableAffixProcessAllomorph_DropsOnlyThatAllomorph()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                """
                <MorphologicalSubrule id="ms_badshape">
                  <MorphologicalInput><PhoneticSequence id="bs_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                  <MorphologicalOutput><CopyFromInput index="bs_1" /><InsertSegments><PhoneticShape>q</PhoneticShape></InsertSegments></MorphologicalOutput>
                </MorphologicalSubrule>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        XmlLoadWarning warning = warnings.Single(w => w.Kind == "AffixProcessAllomorph");
        Assert.That(warning.Id, Is.EqualTo("ms_badshape"));
        Assert.That(warning.Reason, Does.Contain("phonetic shape \"q\" in it"));
        var rule = lang.Strata[0].MorphologicalRules.OfType<MorphologicalRules.AffixProcessRule>().Single();
        Assert.That(rule.Allomorphs.Count, Is.EqualTo(1));
    }

    [Test]
    public void XmlLanguageLoader_UnsegmentableRealizationalAllomorph_DropsOnlyThatAllomorph()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                "",
                extraRules: """
                <RealizationalRule id="real1">
                  <Name>real</Name>
                  <MorphologicalSubrules>
                    <MorphologicalSubrule id="rs_ok">
                      <MorphologicalInput><PhoneticSequence id="rok_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                      <MorphologicalOutput><CopyFromInput index="rok_1" /></MorphologicalOutput>
                    </MorphologicalSubrule>
                    <MorphologicalSubrule id="rs_bad">
                      <MorphologicalInput><PhoneticSequence id="rbad_1"><SimpleContext naturalClass="ncAll" /></PhoneticSequence></MorphologicalInput>
                      <MorphologicalOutput><CopyFromInput index="rbad_1" /><InsertSegments><PhoneticShape>q</PhoneticShape></InsertSegments></MorphologicalOutput>
                    </MorphologicalSubrule>
                  </MorphologicalSubrules>
                </RealizationalRule>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        Assert.That(warnings.Single(w => w.Kind == "AffixProcessAllomorph").Id, Is.EqualTo("rs_bad"));
        var rule = lang.Strata[0]
            .MorphologicalRules.OfType<MorphologicalRules.RealizationalAffixProcessRule>()
            .Single();
        Assert.That(rule.Allomorphs.Count, Is.EqualTo(1));
    }

    private static string UnsegmentableGrammar()
    {
        return SmallGrammar(
            "",
            "",
            extraEntries: """
            <LexicalEntry id="entry2" partOfSpeech="pos1">
              <Allomorphs>
                <Allomorph id="allo2a"><PhoneticShape>tq</PhoneticShape></Allomorph>
                <Allomorph id="allo2b"><PhoneticShape>d</PhoneticShape></Allomorph>
              </Allomorphs>
              <Gloss>two</Gloss>
            </LexicalEntry>
            """
        );
    }

    [Test]
    public void XmlLanguageLoader_UnsegmentableAllomorphWithNoErrorHandler_Throws()
    {
        Assert.Throws<InvalidShapeException>(() => LoadWithHandler(UnsegmentableGrammar(), null));
    }

    [Test]
    public void XmlLanguageLoader_UnsegmentableAllomorphWithErrorHandler_ReportsToHandler()
    {
        var reported = new List<string>();
        Language lang = LoadWithHandler(
            UnsegmentableGrammar(),
            (e, id) =>
            {
                Assert.That(e, Is.TypeOf<InvalidShapeException>());
                reported.Add(id);
            }
        );

        Assert.That(reported, Is.EqualTo(new[] { "entry2" }));
        Assert.That(lang.Strata[0].Entries.Single(e => e.Gloss == "two").Allomorphs.Count, Is.EqualTo(1));
    }

    [Test]
    public void XmlLanguageLoader_AllBoundaryAllomorph_WarnsThatShapeIsOnlyBoundaries()
    {
        Language lang = LoadWarning(
            SmallGrammar(
                "",
                "",
                extraEntries: """
                <LexicalEntry id="entry4" partOfSpeech="pos1">
                  <Allomorphs>
                    <Allomorph id="allo4a"><PhoneticShape>+</PhoneticShape></Allomorph>
                    <Allomorph id="allo4b"><PhoneticShape>d</PhoneticShape></Allomorph>
                  </Allomorphs>
                  <Gloss>four</Gloss>
                </LexicalEntry>
                """
            ),
            out IReadOnlyList<XmlLoadWarning> warnings
        );

        XmlLoadWarning w = warnings.Single(x => x.Kind == "Allomorph");
        Assert.That(w.Id, Is.EqualTo("allo4a"));
        Assert.That(w.Reason, Does.Contain("only boundary markers"));
        Assert.That(lang.Strata[0].Entries.Single(e => e.Gloss == "four").Allomorphs.Count, Is.EqualTo(1));
    }
}
