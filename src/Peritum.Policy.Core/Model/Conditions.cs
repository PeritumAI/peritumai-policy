namespace Peritum.Policy.Core.Model;

public abstract record ConditionNode;

/// <summary>A missing <c>when</c> is this node: always true, no facts read.</summary>
public sealed record TrueCondition : ConditionNode;

public sealed record AllCondition(IReadOnlyList<ConditionNode> Children) : ConditionNode;

public sealed record AnyCondition(IReadOnlyList<ConditionNode> Children) : ConditionNode;

public sealed record NotCondition(ConditionNode Child) : ConditionNode;

public sealed record FactCondition(string Fact, ConditionOperator Operator, IReadOnlyList<ConditionScalar> Arguments) : ConditionNode;

public sealed record EvaluationResult(bool Result, IReadOnlyList<string> FactsUsed);

public sealed class ConditionSyntaxException : Exception
{
    public ConditionSyntaxException(string message) : base(message)
    {
    }
}

public sealed class MissingFactException : Exception
{
    public MissingFactException(string fact)
        : base($"Missing fact '{fact}'.")
    {
        Fact = fact;
    }

    public string Fact { get; }
}

public sealed class ConditionEvaluationException : Exception
{
    public ConditionEvaluationException(string message) : base(message)
    {
    }
}
