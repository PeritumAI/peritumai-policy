using System.Globalization;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Conditions;

/// <summary>
/// Evaluates a condition against a fact bag.
/// <c>all</c> and <c>any</c> stop at the first decisive child, so <c>factsUsed</c> lists only facts actually read.
/// A missing fact is an error for every operator except <c>exists</c>, which is false when the fact is absent.
/// </summary>
public static class ConditionEvaluator
{
    public static EvaluationResult Evaluate(ConditionNode? condition, FactBag facts)
    {
        if (condition is null or TrueCondition)
            return new EvaluationResult(true, []);

        var used = new List<string>();
        var result = EvaluateNode(condition, facts, used);
        return new EvaluationResult(result, used);
    }

    private static bool EvaluateNode(ConditionNode node, FactBag facts, List<string> used)
    {
        switch (node)
        {
            case TrueCondition:
                return true;
            case AllCondition all:
                foreach (var child in all.Children)
                {
                    if (!EvaluateNode(child, facts, used))
                        return false;
                }

                return true;
            case AnyCondition any:
                foreach (var child in any.Children)
                {
                    if (EvaluateNode(child, facts, used))
                        return true;
                }

                return false;
            case NotCondition not:
                return !EvaluateNode(not.Child, facts, used);
            case FactCondition fact:
                return EvaluateFact(fact, facts, used);
            default:
                throw new ConditionEvaluationException($"Unknown condition node '{node.GetType().Name}'.");
        }
    }

    private static bool EvaluateFact(FactCondition condition, FactBag facts, List<string> used)
    {
        Remember(used, condition.Fact);
        var present = facts.TryGet(condition.Fact, out var value);

        if (condition.Operator == ConditionOperator.Exists)
        {
            var mustExist = ((BoolScalar)condition.Arguments[0]).Value;
            var exists = present && value is not NullFact;
            return exists == mustExist;
        }

        if (!present || value is null)
            throw new MissingFactException(condition.Fact);

        return condition.Operator switch
        {
            ConditionOperator.Eq => Equal(condition.Fact, value, condition.Arguments[0]),
            ConditionOperator.Ne => !Equal(condition.Fact, value, condition.Arguments[0]),
            ConditionOperator.In => In(condition.Fact, value, condition.Arguments),
            ConditionOperator.Contains => Contains(condition.Fact, value, condition.Arguments[0]),
            ConditionOperator.Gte => Compare(condition.Fact, value, condition.Arguments[0], greater: true),
            ConditionOperator.Lte => Compare(condition.Fact, value, condition.Arguments[0], greater: false),
            _ => throw new ConditionEvaluationException($"Operator '{condition.Operator}' is not evaluated here."),
        };
    }

    private static bool Equal(string fact, FactValue value, ConditionScalar expected)
    {
        if (value is NullFact || expected is NullScalar)
            return value is NullFact && expected is NullScalar;
        EnsureCompatible(fact, value, expected);
        return expected.Matches(value);
    }

    private static bool In(string fact, FactValue value, IReadOnlyList<ConditionScalar> options)
    {
        if (value is ListFact)
            throw new ConditionEvaluationException($"Fact '{fact}' is a list. Use 'contains', not 'in'.");

        var matched = false;
        foreach (var option in options)
        {
            if (value is NullFact || option is NullScalar)
            {
                if (value is NullFact && option is NullScalar)
                    matched = true;
                continue;
            }

            EnsureCompatible(fact, value, option);
            if (option.Matches(value))
                matched = true;
        }

        return matched;
    }

    private static bool Contains(string fact, FactValue value, ConditionScalar expected)
    {
        if (value is not ListFact list)
            throw new ConditionEvaluationException($"Fact '{fact}' is not a list. 'contains' requires a list fact.");

        foreach (var item in list.Items)
        {
            if (item is NullFact || expected is NullScalar)
            {
                if (item is NullFact && expected is NullScalar)
                    return true;
                continue;
            }

            EnsureCompatible(fact, item, expected);
            if (expected.Matches(item))
                return true;
        }

        return false;
    }

    private static bool Compare(string fact, FactValue value, ConditionScalar expected, bool greater)
    {
        if (value is NumberFact number && expected is NumberScalar threshold)
            return greater ? number.Value >= threshold.Value : number.Value <= threshold.Value;

        if (value is StringFact text && expected is StringScalar date &&
            ConditionParser.IsIsoDate(text.Value) && ConditionParser.IsIsoDate(date.Value))
        {
            var comparison = string.CompareOrdinal(text.Value, date.Value);
            return greater ? comparison >= 0 : comparison <= 0;
        }

        throw new ConditionEvaluationException(
            $"Fact '{fact}' cannot be compared with '{Describe(expected)}'. 'gte' and 'lte' need a number or an ISO date.");
    }

    private static void EnsureCompatible(string fact, FactValue value, ConditionScalar expected)
    {
        var ok = (value, expected) switch
        {
            (StringFact, StringScalar) => true,
            (BoolFact, BoolScalar) => true,
            (NumberFact, NumberScalar) => true,
            (NullFact, NullScalar) => true,
            _ => false,
        };
        if (!ok)
            throw new ConditionEvaluationException(
                $"Fact '{fact}' is {Describe(value)} and cannot be compared with {Describe(expected)}.");
    }

    private static void Remember(List<string> used, string fact)
    {
        if (!used.Contains(fact, StringComparer.Ordinal))
            used.Add(fact);
    }

    private static string Describe(FactValue value) => value switch
    {
        StringFact => "a string",
        BoolFact => "a boolean",
        NumberFact => "a number",
        ListFact => "a list",
        NullFact => "null",
        _ => value.GetType().Name,
    };

    private static string Describe(ConditionScalar value) => value switch
    {
        StringScalar text => $"'{text.Value}'",
        BoolScalar boolean => boolean.Value ? "true" : "false",
        NumberScalar number => number.Value.ToString(CultureInfo.InvariantCulture),
        NullScalar => "null",
        _ => value.GetType().Name,
    };
}
