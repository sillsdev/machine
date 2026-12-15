using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace SIL.Machine.Morphology.HermitCrab.WhyNot;

/// <summary>
/// Maps HermitCrab's (morpheme, allomorph position) pairs to the allomorph and stem-name ids written in
/// grammar.xml, which the loaded object model does not keep. A morpheme is mapped only when the active
/// allomorph elements in the file equal the allomorphs the loader produced, so a skipped allomorph can never
/// shift an index; anything uncertain stays unmapped and the caller omits the id. Compounding subrules are not
/// mapped.
/// </summary>
public class GrammarIds
{
    private readonly Dictionary<string, List<string>> _allomorphIds = new Dictionary<string, List<string>>(
        StringComparer.Ordinal
    );
    private readonly Dictionary<string, string> _unmapped = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _stemNameIds = new Dictionary<string, string>(StringComparer.Ordinal);

    private readonly List<(string Element, string Id, IReadOnlyList<string> Allomorphs)> _noMorphemeId = new();

    public static GrammarIds Empty { get; } = new GrammarIds();

    public static GrammarIds Load(string grammarPath, Language language)
    {
        var ids = new GrammarIds();
        XDocument doc = XDocument.Load(grammarPath);

        foreach (
            XElement noId in doc.Descendants()
                .Where(e =>
                    e.Element("MorphemeId") == null
                    && IsLive(e)
                    && (e.Element("Allomorphs") != null || e.Element("MorphologicalSubrules") != null)
                )
        )
        {
            ids._noMorphemeId.Add(
                (
                    noId.Name.LocalName,
                    (string)noId.Attribute("id"),
                    noId.Elements("Allomorphs")
                        .Elements("Allomorph")
                        .Concat(noId.Elements("MorphologicalSubrules").Elements("MorphologicalSubrule"))
                        .Where(IsActive)
                        .Select(e => (string)e.Attribute("id"))
                        .ToList()
                )
            );
        }

        Dictionary<string, int> loaded = LoadedAllomorphCounts(language);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        foreach (XElement morpheme in doc.Descendants().Where(e => e.Element("MorphemeId") != null && IsLive(e)))
        {
            var morphemeId = (string)morpheme.Element("MorphemeId");
            List<string> allomorphIds = morpheme
                .Elements("Allomorphs")
                .Elements("Allomorph")
                .Concat(morpheme.Elements("MorphologicalSubrules").Elements("MorphologicalSubrule"))
                .Where(IsActive)
                .Select(e => (string)e.Attribute("id"))
                .ToList();
            if (ids._allomorphIds.ContainsKey(morphemeId))
                ambiguous.Add(morphemeId);
            ids._allomorphIds[morphemeId] = allomorphIds;
        }
        foreach (string morphemeId in ids._allomorphIds.Keys.ToList())
        {
            bool countsAgree =
                loaded.TryGetValue(morphemeId, out int count) && count == ids._allomorphIds[morphemeId].Count;
            if (ambiguous.Contains(morphemeId) || count == -1)
                ids._unmapped[morphemeId] = "ambiguous_id";
            else if (!countsAgree)
                ids._unmapped[morphemeId] = "unmapped_morpheme";
            if (ids._unmapped.ContainsKey(morphemeId))
                ids._allomorphIds.Remove(morphemeId);
        }

        var stemNameCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        // The loader loads every stem name whatever its isActive, so inactive ones count toward duplicates too.
        foreach (XElement stemName in doc.Descendants("StemName").Where(e => e.Attribute("partsOfSpeech") != null))
        {
            var name = (string)stemName.Element("Name");
            if (name == null)
                continue;
            stemNameCounts[name] = stemNameCounts.TryGetValue(name, out int seen) ? seen + 1 : 1;
            ids._stemNameIds[name] = (string)stemName.Attribute("id");
        }
        foreach (string duplicate in stemNameCounts.Where(p => p.Value > 1).Select(p => p.Key))
            ids._stemNameIds.Remove(duplicate);
        return ids;
    }

    public string AllomorphId(string morphemeId, int index) =>
        morphemeId != null
        && _allomorphIds.TryGetValue(morphemeId, out List<string> list)
        && index >= 0
        && index < list.Count
            ? list[index]
            : null;

    /// <summary>
    /// Every mapped morpheme with its active allomorph ids in loader order, sorted by morpheme id.
    /// </summary>
    public IEnumerable<KeyValuePair<string, IReadOnlyList<string>>> MappedMorphemes() =>
        _allomorphIds
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new KeyValuePair<string, IReadOnlyList<string>>(p.Key, p.Value));

    /// <summary>
    /// Morphemes the loaded grammar cannot map to allomorph ids, with the reason, sorted by morpheme id.
    /// </summary>
    public IEnumerable<KeyValuePair<string, string>> UnmappedMorphemes() =>
        _unmapped.OrderBy(p => p.Key, StringComparer.Ordinal);

    /// <summary>
    /// Live entries and rules that have allomorphs but no MorphemeId element, so none of their allomorphs can be
    /// mapped. Each is the element name, its id attribute and its active allomorph ids, in file order.
    /// </summary>
    public IReadOnlyList<(string Element, string Id, IReadOnlyList<string> Allomorphs)> NoMorphemeId => _noMorphemeId;

    public int? AllomorphIndex(string morphemeId, string allomorphId)
    {
        if (morphemeId == null || !_allomorphIds.TryGetValue(morphemeId, out List<string> list))
            return null;
        int index = list.IndexOf(allomorphId);
        return index < 0 ? (int?)null : index;
    }

    // "ambiguous_id" when the id names several morphemes, "unmapped_morpheme" when the file and the loaded
    // allomorphs disagree, null when the morpheme is mapped or absent.
    public string UnmappedReason(string morphemeId) =>
        morphemeId != null && _unmapped.TryGetValue(morphemeId, out string reason) ? reason : null;

    public string StemNameId(StemName stemName) =>
        stemName.Name != null && _stemNameIds.TryGetValue(stemName.Name, out string id) ? id : null;

    private static Dictionary<string, int> LoadedAllomorphCounts(Language language)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Stratum stratum in language.Strata)
        {
            var morphemes = new List<Morpheme>(stratum.Entries);
            morphemes.AddRange(stratum.MorphologicalRules.OfType<Morpheme>());
            morphemes.AddRange(stratum.AffixTemplates.SelectMany(t => t.Slots).SelectMany(s => s.Rules));
            foreach (Morpheme morpheme in morphemes.Distinct())
            {
                string id = MorphemeIds.Of(morpheme);
                if (id == null)
                    continue;
                counts[id] = counts.ContainsKey(id) ? -1 : morpheme.AllomorphCount;
            }
        }
        return counts;
    }

    private static bool IsActive(XElement element) => ((string)element.Attribute("isActive") ?? "yes") == "yes";

    private static bool IsLive(XElement element) => element.AncestorsAndSelf().All(IsActive);
}
