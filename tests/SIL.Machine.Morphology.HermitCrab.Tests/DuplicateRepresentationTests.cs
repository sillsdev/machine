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

        Assert.That(second, Is.SameAs(first));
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

        Assert.That(dup, Is.SameAs(acute));
        Assert.That(table.Count, Is.EqualTo(3));
        Assert.That(table.SkippedDefinitions, Has.Count.EqualTo(1));
        Assert.That(table.SkippedDefinitions[0].Type, Is.EqualTo(HCFeatureSystem.Segment));
        Assert.That(table.SkippedDefinitions[0].Representations, Is.EqualTo(new[] { "c", "á" }));
        Assert.That(table.Contains("c"), Is.False);
        Assert.That(table.Segment("abá", false).Count, Is.EqualTo(3));
        Assert.That(first.CharacterDefinitionTable, Is.SameAs(table));
    }

    [Test]
    public void XmlLanguageLoader_DuplicateRepresentations_LoadsAndRecordsSkipped()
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
        string path = Path.Combine(Path.GetTempPath(), "DuplicateRepresentationTests.xml");
        try
        {
            File.WriteAllText(path, xml);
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
}
