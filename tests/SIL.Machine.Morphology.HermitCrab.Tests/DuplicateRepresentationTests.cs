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
        string path = Path.Combine(Path.GetTempPath(), "DuplicateRepresentationTests.xml");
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

    private static Language LoadWarning(string xml, out IReadOnlyList<XmlLoadWarning> warnings)
    {
        string path = Path.Combine(Path.GetTempPath(), "DuplicateRepresentationRefTests-" + Guid.NewGuid() + ".xml");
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
}
