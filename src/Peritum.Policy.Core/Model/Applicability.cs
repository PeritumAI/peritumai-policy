namespace Peritum.Policy.Core.Model;

public sealed record ApplicabilityRuleSet
{
    public string Id { get; init; } = "";
    public IReadOnlyList<ApplicabilityRule> Rules { get; init; } = [];
}

public sealed record ApplicabilityRule
{
    public string Id { get; init; } = "";
    public string FrameworkId { get; init; } = "";
    public ConditionNode? When { get; init; }
    public string Result { get; init; } = "";
    public string Reason { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record FrameworkApplicability
{
    public string FrameworkId { get; init; } = "";
    public string Result { get; init; } = "";
    public string Reason { get; init; } = "";
    public string RuleId { get; init; } = "";
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
}

public sealed record SelectedRequirement
{
    public string RequirementId { get; init; } = "";
    public string FrameworkId { get; init; } = "";
    public string SystemId { get; init; } = "";
    public string Temporal { get; init; } = "";
    public string ApplicabilityRuleId { get; init; } = "";
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
}

public sealed record ApplicabilityRun
{
    public IReadOnlyList<FrameworkApplicability> Frameworks { get; init; } = [];
    public IReadOnlyList<SelectedRequirement> Requirements { get; init; } = [];
    public IReadOnlyList<TraceEntry> Trace { get; init; } = [];
}
