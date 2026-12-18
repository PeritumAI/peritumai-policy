using Peritum.Policy.Core.Facts;

namespace Peritum.Policy.Core.Model;

public sealed record PolicyAssemblyInput
{
    public string CompanyId { get; init; } = "";
    public FactBag Organisation { get; init; } = new();
    public IReadOnlyDictionary<string, FactBag> Systems { get; init; } =
        new Dictionary<string, FactBag>(StringComparer.Ordinal);
    public IReadOnlyList<string> Variables { get; init; } = [];
    public DateOnly AsOf { get; init; }
    public string PackId { get; init; } = "";
    public string PackVersion { get; init; } = "";
    public string PackLawAsOf { get; init; } = "";

    /// <summary>When true, a clause uses <c>plain</c> if it has one, otherwise <c>text</c>.</summary>
    public bool Plain { get; init; }
}

public sealed record PolicyAssemblyRun
{
    public IReadOnlyList<AssembledPolicy> Policies { get; init; } = [];
    public IReadOnlyList<TraceEntry> Trace { get; init; } = [];
}

public sealed record AssembledPolicy
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string? OwnerRole { get; init; }
    public string? OwnerName { get; init; }
    public int? ReviewCycleMonths { get; init; }
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public IReadOnlyList<AssembledSection> Sections { get; init; } = [];
}

public sealed record AssembledSection
{
    public string Id { get; init; } = "";
    public string Heading { get; init; } = "";
    public IReadOnlyList<AssembledClause> Clauses { get; init; } = [];
}

public sealed record AssembledClause
{
    public string Id { get; init; } = "";
    public string SystemId { get; init; } = "";
    public string Text { get; init; } = "";
    public IReadOnlyList<string> Implements { get; init; } = [];
    public IReadOnlyList<string> Sources { get; init; } = [];
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string RuleId { get; init; } = "";
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
}

public sealed class PolicyAssemblyException : Exception
{
    public PolicyAssemblyException(string message) : base(message)
    {
    }
}
