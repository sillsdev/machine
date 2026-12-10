using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace SIL.Machine.Morphology.HermitCrab.Conformance;

/// <summary>
/// Independently re-parses a fixture's <c>grammar.xml</c> (not via <see cref="XmlLanguageLoader"/>,
/// whose runtime rule objects lose the XML <c>id</c> attribute for several rule kinds -- see below)
/// to answer two questions the harness needs for the "rules:" coverage dimension: (1) every rule id
/// the grammar declares (for dead-rule detection), and (2) how to translate a *runtime* rule
/// identity (what <see cref="Word.MorphologicalRules"/> or a <see cref="Trace"/> node's
/// <c>Source</c> actually expose at parse time) back to that XML <c>id</c> attribute, so a traced
/// rule application can be compared against a <c>words.yaml</c> "rules:" entry.
///
/// <b>Why this indirection is needed</b> (see <c>XmlLanguageLoader.TryLoadAffixProcessRule</c> /
/// <c>TryLoadCompoundingRule</c> / <c>LoadRewriteRule</c> / <c>LoadMetathesisRule</c>): the XML
/// <c>id</c> attribute on a <c>MorphologicalRule</c>/<c>RealizationalRule</c> element is used only
/// as the loader's own lookup key while building the <see cref="Language"/> graph -- the *runtime*
/// object's <see cref="Morpheme.Id"/> is loaded from the separate <c>&lt;MorphemeId&gt;</c> child
/// element instead (the short code that appears in a parse's morph-chain signature, e.g. "PL").
/// A <c>CompoundingRule</c>, <c>PhonologicalRule</c>, and <c>MetathesisRule</c> element has no
/// <c>MorphemeId</c> at all; their runtime objects expose only <see cref="IHCRule.Name"/> (from the
/// element's <c>&lt;Name&gt;</c> child). None of the four runtime rule kinds retains the XML
/// <c>id</c> attribute itself anywhere the harness can read it back after loading. This class
/// rebuilds that lost mapping straight from the XML.
/// </summary>
public class GrammarRuleIndex
{
    /// <summary>Every rule id declared by the grammar (MorphologicalRule/RealizationalRule/CompoundingRule/
    /// PhonologicalRule/MetathesisRule ids, plus the co-occurrence-rule pseudo-ids below), in document
    /// order.</summary>
    public List<string> AllRuleIds { get; } = new();

    private readonly Dictionary<string, string> _ruleIdByMorphemeId = new(StringComparer.Ordinal);

    // <Name> text -> XML id attribute, for CompoundingRule/PhonologicalRule/MetathesisRule: the only
    // identity these three retain at runtime is IHCRule.Name.
    private readonly Dictionary<string, string> _ruleIdByRuleName = new(StringComparer.Ordinal);

    public HashSet<string> CoOccurrencePseudoIds { get; } = new(StringComparer.Ordinal);

    /// <summary>True when the grammar declares a phonological, metathesis or realizational rule, the only kinds
    /// <see cref="TraceRuleAttributor.WordLevelRuleIds"/> reads from a trace.</summary>
    public bool HasTraceAttributedRules { get; private set; }

    public static GrammarRuleIndex Load(string grammarPath)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore };
        using XmlReader reader = XmlReader.Create(grammarPath, settings);
        XDocument doc = XDocument.Load(reader);

        var index = new GrammarRuleIndex();
        foreach (XElement el in doc.Descendants())
        {
            switch (el.Name.LocalName)
            {
                case "MorphologicalRule":
                case "RealizationalRule":
                {
                    if (el.Name.LocalName == "RealizationalRule")
                        index.HasTraceAttributedRules = true;
                    string id = (string)el.Attribute("id");
                    string morphemeId = (string)el.Element("MorphemeId");
                    if (id == null)
                        continue;
                    index.AllRuleIds.Add(id);
                    if (morphemeId != null)
                    {
                        AddUnique(index._ruleIdByMorphemeId, morphemeId, id, grammarPath, "MorphemeId");
                    }
                    else
                    {
                        string name = (string)el.Element("Name");
                        if (name != null)
                            AddUnique(index._ruleIdByRuleName, name, id, grammarPath, "Name");
                    }
                    break;
                }
                case "CompoundingRule":
                case "PhonologicalRule":
                case "MetathesisRule":
                {
                    string id = (string)el.Attribute("id");
                    string name = (string)el.Element("Name");
                    if (id == null)
                        continue;
                    if (el.Name.LocalName != "CompoundingRule")
                        index.HasTraceAttributedRules = true;
                    index.AllRuleIds.Add(id);
                    if (name != null)
                        AddUnique(index._ruleIdByRuleName, name, id, grammarPath, "Name");
                    break;
                }
                case "MorphemeCoOccurrenceRule":
                case "AllomorphCoOccurrenceRule":
                {
                    string primary = (string)(el.Attribute("primaryMorpheme") ?? el.Attribute("primaryAllomorph"));
                    if (primary == null)
                        continue;
                    index.AllRuleIds.Add(primary);
                    index.CoOccurrencePseudoIds.Add(primary);
                    break;
                }
            }
        }
        return index;
    }

    /// <summary>Records <paramref name="id"/> under <paramref name="key"/>, throwing if a different rule already
    /// claimed that key: a fired rule is resolved by key, so a shared key would credit the wrong rule.</summary>
    private static void AddUnique(
        Dictionary<string, string> map,
        string key,
        string id,
        string grammarPath,
        string keyKind
    )
    {
        if (map.TryGetValue(key, out string existing) && !string.Equals(existing, id, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"{grammarPath}: rules '{existing}' and '{id}' share the {keyKind} '{key}', so a fired rule cannot be attributed"
            );
        }
        map[key] = id;
    }

    /// <summary>
    /// Translates a fired <see cref="IMorphologicalRule"/> (from <see cref="Word.MorphologicalRules"/>,
    /// or a RealizationalAffixProcessRule taken from a MorphologicalRuleSynthesis trace node -- see
    /// <see cref="TraceRuleAttributor"/>) back to its grammar.xml rule id. Returns null (rather than
    /// throwing) for a rule kind this index cannot attribute.
    /// </summary>
    public string ResolveMorphologicalRuleId(IMorphologicalRule rule)
    {
        if (
            rule is Morpheme morpheme
            && morpheme.Id != null
            && _ruleIdByMorphemeId.TryGetValue(morpheme.Id, out string byMorphemeId)
        )
        {
            return byMorphemeId;
        }
        if (rule.Name != null && _ruleIdByRuleName.TryGetValue(rule.Name, out string byName))
            return byName;
        return null;
    }

    /// <summary>Translates a fired phonological rule (from a trace node's Source) back to its grammar.xml
    /// rule id, by IHCRule.Name -- see the class doc comment.</summary>
    public string ResolvePhonologicalRuleId(IPhonologicalRule rule)
    {
        return rule.Name != null && _ruleIdByRuleName.TryGetValue(rule.Name, out string id) ? id : null;
    }
}
