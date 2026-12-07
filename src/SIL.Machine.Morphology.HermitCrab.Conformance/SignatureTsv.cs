using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SIL.Machine.Morphology.HermitCrab.Conformance;

public readonly struct TsvRow(string word, string status, string signature)
{
    public readonly string Word = word;
    public readonly string Status = status;
    public readonly string Signature = signature;
}

public static class SignatureTsv
{
    /// <summary>Reads a batch TSV file, silently skipping malformed/sentinel lines.</summary>
    public static List<TsvRow> ReadFile(string path)
    {
        var rows = new List<TsvRow>();
        foreach (string line in File.ReadAllLines(path))
        {
            if (TryParseRow(line, out TsvRow row))
                rows.Add(row);
        }
        return rows;
    }

    public static bool TryParseRow(string line, out TsvRow row)
    {
        row = default;
        if (string.IsNullOrEmpty(line))
            return false;
        string[] cols = line.Split('\t');
        // A well-formed row has exactly 5 columns (idx, word, ms, status, signature). The
        // 3-column "STARTED" sentinel and any other malformed line is not comparison data.
        if (cols.Length != 5)
            return false;
        if (!int.TryParse(cols[0], out _))
            return false;
        if (!long.TryParse(cols[2], out _))
            return false;

        if (cols[3] != "ok" && cols[3] != "SKIPPED")
            return false;
        row = new TsvRow(cols[1], cols[3], cols[4]);
        return true;
    }

    /// <summary>The ";"-separated signature entries as a multiset (sorted list, for equality/diff display).</summary>
    public static List<string> SplitSignature(string signature)
    {
        if (signature == "-")
            return new List<string>();
        return signature.Split(';').OrderBy(s => s, StringComparer.Ordinal).ToList();
    }

    private static readonly Regex BracketClass = new(@"\[(\^?)([^\[\]]*)\]", RegexOptions.Compiled);

    /// <summary>
    /// <see cref="SplitSignature"/> with the members of every bracketed class sorted, so "[ea]" equals "[ae]".
    /// HermitCrab renders class members in character-table insertion order, which FieldWorks fills from an
    /// unordered collection (sillsdev/machine#573).
    /// </summary>
    public static List<string> SplitComparableSignature(string signature) =>
        SplitSignature(signature).Select(CanonicalizeBracketClasses).OrderBy(s => s, StringComparer.Ordinal).ToList();

    /// <summary>One signature entry with the members of every bracketed class sorted. A member is one character
    /// or one parenthesized group, as HermitCrab wraps every representation longer than one character.</summary>
    public static string CanonicalizeBracketClasses(string entry) =>
        BracketClass.Replace(
            entry,
            m =>
                "["
                + m.Groups[1].Value
                + string.Concat(ClassMembers(m.Groups[2].Value).OrderBy(s => s, StringComparer.Ordinal))
                + "]"
        );

    private static IEnumerable<string> ClassMembers(string body)
    {
        int i = 0;
        while (i < body.Length)
        {
            int close = body[i] == '(' ? body.IndexOf(')', i + 1) : -1;
            int end = close >= 0 ? close + 1 : i + 1;
            yield return body[i..end];
            i = end;
        }
    }
}
