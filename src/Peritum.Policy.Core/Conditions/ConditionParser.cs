using System.Collections;
using System.Globalization;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Conditions;

public static class ConditionParser
{
    private static readonly string[] Operators = ["eq", "ne", "in", "contains", "gte", "lte", "exists"];
    private static readonly string[] Combinators = ["all", "any", "not"];

    public static ConditionNode Parse(object? node)
    {
        if (node is null)
            return new TrueCondition();

        var map = AsMap(node) ?? throw new ConditionSyntaxException("A condition must be a mapping.");
        if (map.Count == 0)
            throw new ConditionSyntaxException("A condition mapping is empty.");

        if (map.ContainsKey("all"))
            return ParseCombinator(map, "all", list => new AllCondition(list));
        if (map.ContainsKey("any"))
            return ParseCombinator(map, "any", list => new AnyCondition(list));
        if (map.ContainsKey("not"))
        {
            if (map.Count != 1)
                throw new ConditionSyntaxException("'not' cannot be combined with other keys.");
            return new NotCondition(Parse(map["not"]));
        }

        if (!map.TryGetValue("fact", out var factNode))
            throw new ConditionSyntaxException("A condition needs 'fact', 'all', 'any', or 'not'.");

        if (factNode is not string fact || string.IsNullOrWhiteSpace(fact))
            throw new ConditionSyntaxException("'fact' must be a path string.");

        var opKeys = map.Keys.Where(k => Array.IndexOf(Operators, k) >= 0).ToList();
        if (opKeys.Count != 1)
            throw new ConditionSyntaxException($"Fact '{fact}' must have exactly one operator ({string.Join(' ', Operators)}).");

        var extra = map.Keys.Where(k => k != "fact" && k != opKeys[0]).ToList();
        if (extra.Count > 0)
            throw new ConditionSyntaxException($"Fact '{fact}' has unknown keys: {string.Join(", ", extra)}.");

        var op = opKeys[0];
        var raw = map[op];
        var arguments = ReadArguments(fact, op, raw);
        return new FactCondition(fact, ParseOperator(op), arguments);
    }

    public static IEnumerable<FactCondition> Leaves(ConditionNode? node)
    {
        switch (node)
        {
            case null:
            case TrueCondition:
                yield break;
            case FactCondition fact:
                yield return fact;
                yield break;
            case NotCondition not:
                foreach (var leaf in Leaves(not.Child))
                    yield return leaf;
                yield break;
            case AllCondition all:
                foreach (var child in all.Children)
                foreach (var leaf in Leaves(child))
                    yield return leaf;
                yield break;
            case AnyCondition any:
                foreach (var child in any.Children)
                foreach (var leaf in Leaves(child))
                    yield return leaf;
                yield break;
            default:
                throw new ConditionSyntaxException($"Unknown condition node '{node.GetType().Name}'.");
        }
    }

    private static ConditionNode ParseCombinator(
        IReadOnlyDictionary<string, object?> map,
        string key,
        Func<IReadOnlyList<ConditionNode>, ConditionNode> build)
    {
        if (map.Count != 1)
            throw new ConditionSyntaxException($"'{key}' cannot be combined with other keys.");
        if (map[key] is not IList list)
            throw new ConditionSyntaxException($"'{key}' expects a list.");

        var children = new List<ConditionNode>(list.Count);
        foreach (var item in list)
            children.Add(Parse(item));
        return build(children);
    }

    private static IReadOnlyList<ConditionScalar> ReadArguments(string fact, string op, object? raw)
    {
        if (op == "in")
        {
            if (raw is not IList list || list.Count == 0)
                throw new ConditionSyntaxException($"Fact '{fact}' operator 'in' expects a non-empty list.");
            var values = new List<ConditionScalar>(list.Count);
            foreach (var item in list)
            {
                if (item is IList or IDictionary<string, object?> || IsMap(item))
                    throw new ConditionSyntaxException($"Fact '{fact}' operator 'in' expects scalar values.");
                values.Add(ConditionScalar.FromObject(item));
            }

            return values;
        }

        if (raw is IList)
            throw new ConditionSyntaxException($"Fact '{fact}' operator '{op}' expects a single value.");

        if (op == "exists" && raw is not bool)
            throw new ConditionSyntaxException($"Fact '{fact}' operator 'exists' expects true or false.");

        if ((op is "gte" or "lte") && !IsNumber(raw))
            throw new ConditionSyntaxException($"Fact '{fact}' operator '{op}' expects a number or an ISO date.");

        return [ConditionScalar.FromObject(raw)];
    }

    private static ConditionOperator ParseOperator(string op) => op switch
    {
        "eq" => ConditionOperator.Eq,
        "ne" => ConditionOperator.Ne,
        "in" => ConditionOperator.In,
        "contains" => ConditionOperator.Contains,
        "gte" => ConditionOperator.Gte,
        "lte" => ConditionOperator.Lte,
        "exists" => ConditionOperator.Exists,
        _ => throw new ConditionSyntaxException($"Unknown operator '{op}'."),
    };

    private static bool IsNumber(object? raw) =>
        raw is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal
        || raw is string text && IsIsoDate(text);

    internal static bool IsIsoDate(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static bool IsMap(object? node) => node is IDictionary;

    private static Dictionary<string, object?>? AsMap(object? node)
    {
        if (node is not IDictionary untyped)
            return null;

        var map = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in untyped)
        {
            var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(key))
                throw new ConditionSyntaxException("A condition key must be a string.");
            map[key] = entry.Value;
        }

        return map;
    }
}
