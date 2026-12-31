using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace SIL.Machine.Morphology.HermitCrab.Conformance;

/// <summary>
/// One row of the suite's <c>status.yaml</c>: a tracked departure from the reference (version 1) or from the
/// contract (version 2). A row without a <see cref="Word"/> concerns the whole test case, and its
/// <see cref="Upstream"/> entry is what the runner and the FieldWorks-producible gate resolve. In version 1, a row
/// with a word records the intended answer the reference does not yet give. In version 2, a row with a word is an
/// <see cref="EngineDeviation"/> naming the <see cref="Engine"/> and its <see cref="Actual"/> output. A word row's
/// <see cref="Variant"/>, when set, names the settings variant of <c>words.yaml</c> whose run of the word the row
/// grades instead of the default run.
/// </summary>
public sealed record StatusException(
    string Case,
    string Word,
    string Kind,
    UpstreamEntry Upstream,
    string Reason,
    string Intended,
    string Variant = "",
    string Engine = "",
    string Actual = ""
)
{
    public const string ReferenceDefect = "reference-defect";
    public const string PendingUpstream = "pending-upstream";
    public const string EngineDeviation = "engine-deviation";
}

/// <summary>Strict reader for the suite's <c>status.yaml</c>; unknown keys are hard errors, like
/// <c>words.yaml</c>.</summary>
public static class StatusYamlLoader
{
    public const string FileName = "status.yaml";

    private static readonly HashSet<string> TopKeys = new(StringComparer.Ordinal) { "version", "exceptions" };
    private static readonly HashSet<string> RowKeys = new(StringComparer.Ordinal)
    {
        "case",
        "word",
        "kind",
        "ref",
        "ref_type",
        "head",
        "affects",
        "reason",
        "intended",
        "variant",
        "shapes",
        "engine",
        "actual",
    };

    /// <summary>The rows of <c>status.yaml</c> under <paramref name="suiteRoot"/>; empty when the file does not
    /// exist.</summary>
    public static List<StatusException> LoadIfPresent(string suiteRoot)
    {
        string path = Path.Combine(suiteRoot, FileName);
        return File.Exists(path) ? Load(path) : new List<StatusException>();
    }

    public static List<StatusException> Load(string path)
    {
        try
        {
            var stream = new YamlStream();
            using (var reader = new StringReader(File.ReadAllText(path)))
                stream.Load(reader);
            if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode root)
                throw new WordsYamlException(path, "expected one YAML document holding a mapping");

            Dictionary<string, YamlNode> top = Keys(root, TopKeys, path, "status.yaml");
            string version = Scalar(top, "version", path, "status.yaml");
            if (version is not ("1" or "2"))
                throw new WordsYamlException(path, $"status.yaml: version must be 1 or 2, got '{version}'");
            if (!top.TryGetValue("exceptions", out YamlNode rowsNode) || rowsNode is not YamlSequenceNode rows)
                throw new WordsYamlException(path, "status.yaml: 'exceptions' must be a sequence");

            var result = new List<StatusException>();
            var seen = new HashSet<(string, string, string, string, string)>();
            foreach (YamlNode rowNode in rows.Children)
            {
                if (rowNode is not YamlMappingNode rowMap)
                    throw new WordsYamlException(path, "each exception must be a mapping");
                StatusException row = ParseRow(Keys(rowMap, RowKeys, path, "exceptions[]"), path, version);
                if (!seen.Add((row.Case, row.Word, row.Variant, row.Engine, row.Upstream.Ref)))
                {
                    throw new WordsYamlException(
                        path,
                        $"duplicate exception for {row.Case} {row.Word} {row.Variant} {row.Engine} {row.Upstream.Ref}"
                    );
                }
                result.Add(row);
            }
            return result;
        }
        catch (YamlException ex)
        {
            throw new WordsYamlException(path, $"YAML syntax error at {ex.Start}-{ex.End}: {ex.Message}", ex);
        }
    }

    private static StatusException ParseRow(Dictionary<string, YamlNode> row, string path, string version)
    {
        const string Context = "exceptions[]";
        string testCase = Scalar(row, "case", path, Context);
        string word = row.ContainsKey("word") ? Scalar(row, "word", path, Context) : "";
        string kind = Scalar(row, "kind", path, Context);
        string reference = Scalar(row, "ref", path, Context);
        string refType = Scalar(row, "ref_type", path, Context);
        string affects = Scalar(row, "affects", path, Context);
        string head = row.ContainsKey("head") ? Scalar(row, "head", path, Context) : "";
        string reason = Scalar(row, "reason", path, Context);
        bool hasIntended = row.ContainsKey("intended");
        bool hasEngine = row.ContainsKey("engine");
        bool hasActual = row.ContainsKey("actual");
        string variant = row.ContainsKey("variant") ? Scalar(row, "variant", path, Context) : "";
        List<string> shapes = row.TryGetValue("shapes", out YamlNode shapesNode)
            ? Shapes(shapesNode, path, testCase)
            : new List<string>();

        string intended = "";
        string engine = "";
        string actual = "";

        if (version == "1")
        {
            if (hasEngine)
                throw new WordsYamlException(path, $"{testCase}: 'engine' is only allowed in status.yaml version 2");
            if (hasActual)
                throw new WordsYamlException(path, $"{testCase}: 'actual' is only allowed in status.yaml version 2");
            if (kind is not (StatusException.ReferenceDefect or StatusException.PendingUpstream))
            {
                throw new WordsYamlException(
                    path,
                    $"{testCase}: kind must be 'reference-defect' or 'pending-upstream', got '{kind}'"
                );
            }
            intended = hasIntended ? Scalar(row, "intended", path, Context) : "";
            if (word.Length != 0 && intended.Length == 0)
            {
                throw new WordsYamlException(
                    path,
                    $"{testCase} {word}: a word exception records the intended answer in 'intended'"
                );
            }
            if (word.Length == 0 && intended.Length != 0)
                throw new WordsYamlException(path, $"{testCase}: 'intended' belongs to a word exception");
        }
        else
        {
            if (hasIntended)
                throw new WordsYamlException(path, $"{testCase}: 'intended' is not allowed in status.yaml version 2");
            if (word.Length != 0)
            {
                if (kind != StatusException.EngineDeviation)
                {
                    throw new WordsYamlException(
                        path,
                        $"{testCase} {word}: word row kind must be 'engine-deviation' in status.yaml version 2, got '{kind}'"
                    );
                }
                engine = Scalar(row, "engine", path, Context);
                actual = Scalar(row, "actual", path, Context);
            }
            else
            {
                if (kind != StatusException.PendingUpstream)
                {
                    throw new WordsYamlException(
                        path,
                        $"{testCase}: whole-case row kind must be 'pending-upstream' in status.yaml version 2, got '{kind}'"
                    );
                }
                if (hasEngine)
                    throw new WordsYamlException(path, $"{testCase}: 'engine' belongs to a word exception");
                if (hasActual)
                    throw new WordsYamlException(path, $"{testCase}: 'actual' belongs to a word exception");
            }
        }

        if (!UpstreamResolver.TryParseRef(reference, out string repo, out _))
        {
            throw new WordsYamlException(
                path,
                $"{testCase}: ref '{reference}' is not owner/repo#number or jira:KEY-123"
            );
        }
        if (refType is not ("pr" or "issue"))
            throw new WordsYamlException(path, $"{testCase}: ref_type must be 'pr' or 'issue', got '{refType}'");
        if (affects is not ("engine" or "loader"))
            throw new WordsYamlException(path, $"{testCase}: affects must be 'engine' or 'loader', got '{affects}'");
        bool fullHead = head.Length == 40 && head.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
        if (refType == "pr" && !fullHead)
            throw new WordsYamlException(path, $"{testCase}: a pr needs a full 40-hex 'head'");
        if (refType == "issue" && head.Length != 0)
            throw new WordsYamlException(path, $"{testCase}: only a pr has a 'head'");
        if (repo == "jira" && refType != "issue")
            throw new WordsYamlException(path, $"{testCase}: a Jira key is an issue");
        if (variant.Length != 0 && word.Length == 0)
            throw new WordsYamlException(path, $"{testCase}: 'variant' belongs to a word exception");
        if (shapes.Count != 0 && (affects != "loader" || word.Length != 0))
        {
            throw new WordsYamlException(
                path,
                $"{testCase}: 'shapes' belongs to a whole-test-case row with affects 'loader'"
            );
        }

        return new StatusException(
            testCase,
            word,
            kind,
            new UpstreamEntry(reference, refType, head, affects, reason, shapes),
            reason,
            intended,
            variant,
            engine,
            actual
        );
    }

    /// <summary>The <c>shapes</c> list of a loader row: census keys, each <c>&lt;kind&gt;/&lt;member&gt;</c> as the
    /// suite's <c>fieldworks-writable-shapes.tsv</c> names them. A non-empty list of distinct non-empty
    /// scalars.</summary>
    private static List<string> Shapes(YamlNode node, string path, string testCase)
    {
        if (node is not YamlSequenceNode sequence || sequence.Children.Count == 0)
            throw new WordsYamlException(path, $"{testCase}: 'shapes' must be a non-empty sequence");
        var shapes = new List<string>();
        foreach (YamlNode item in sequence.Children)
        {
            if (item is not YamlScalarNode { Value: { Length: > 0 } value })
                throw new WordsYamlException(path, $"{testCase}: each of 'shapes' must be a non-empty scalar");
            if (shapes.Contains(value))
                throw new WordsYamlException(path, $"{testCase}: 'shapes' lists '{value}' twice");
            shapes.Add(value);
        }
        return shapes;
    }

    private static Dictionary<string, YamlNode> Keys(
        YamlMappingNode node,
        HashSet<string> allowed,
        string path,
        string context
    )
    {
        var map = new Dictionary<string, YamlNode>(StringComparer.Ordinal);
        foreach (KeyValuePair<YamlNode, YamlNode> entry in node.Children)
        {
            if (entry.Key is not YamlScalarNode key || key.Value == null)
                throw new WordsYamlException(path, $"{context}: mapping keys must be plain scalars");
            if (!allowed.Contains(key.Value))
            {
                throw new WordsYamlException(
                    path,
                    $"{context}: unknown key '{key.Value}' (allowed: {string.Join(", ", allowed.OrderBy(k => k, StringComparer.Ordinal))})"
                );
            }
            if (!map.TryAdd(key.Value, entry.Value))
                throw new WordsYamlException(path, $"{context}: duplicate key '{key.Value}'");
        }
        return map;
    }

    private static string Scalar(Dictionary<string, YamlNode> map, string key, string path, string context)
    {
        if (!map.TryGetValue(key, out YamlNode node))
            throw new WordsYamlException(path, $"{context}: missing required key '{key}'");
        if (node is not YamlScalarNode scalar || string.IsNullOrEmpty(scalar.Value))
            throw new WordsYamlException(path, $"{context}.{key}: expected a non-empty scalar value");
        return scalar.Value;
    }
}
