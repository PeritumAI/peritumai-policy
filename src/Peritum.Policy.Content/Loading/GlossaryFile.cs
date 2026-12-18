using Peritum.Policy.Content.Yaml;
using Peritum.Policy.Core.Model;
using YamlDotNet.Core;

namespace Peritum.Policy.Content.Loading;

public sealed class GlossaryFormatException : Exception
{
    public GlossaryFormatException(string message) : base(message)
    {
    }
}

/// <summary>Reads content/glossary.yaml when it exists. A missing file is an empty glossary.</summary>
public static class GlossaryFile
{
    public static IReadOnlyList<GlossaryTerm> Read(string? contentRoot)
    {
        if (string.IsNullOrWhiteSpace(contentRoot))
            return [];

        var path = Path.Combine(contentRoot, "glossary.yaml");
        if (!File.Exists(path))
            return [];

        object? node;
        try
        {
            node = YamlSerializers.Objects.Deserialize(File.ReadAllText(path));
        }
        catch (YamlException ex)
        {
            throw new GlossaryFormatException("glossary.yaml: " + ex.Message);
        }

        var list = YamlNodes.AsList(node);
        if (list is null && YamlNodes.AsMap(node) is { } map && map.TryGetValue("terms", out var terms))
            list = YamlNodes.AsList(terms);
        if (list is null)
            throw new GlossaryFormatException("glossary.yaml: expected a list of terms.");

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<GlossaryTerm>();
        foreach (var item in list)
        {
            var row = YamlNodes.AsMap(item) ?? throw new GlossaryFormatException("glossary.yaml: each term must be a map.");
            var term = Text(row, "term");
            var definition = Text(row, "definition");
            var source = Text(row, "source");
            if (term.Length == 0 || definition.Length == 0 || source.Length == 0)
                throw new GlossaryFormatException("glossary.yaml: term, definition, and source are required.");
            if (!seen.Add(term))
                throw new GlossaryFormatException("glossary.yaml: duplicate term '" + term + "'.");
            items.Add(new GlossaryTerm { Term = term, Definition = definition, Source = source });
        }

        items.Sort(static (left, right) => string.CompareOrdinal(left.Term, right.Term));
        return items;
    }

    private static string Text(IReadOnlyDictionary<string, object?> row, string key)
    {
        if (!row.TryGetValue(key, out var value) || value is null)
            return "";
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? "";
    }
}
