namespace Peritum.Policy.Core.Model;

public sealed record ControlAssessment
{
    public string ControlId { get; init; } = "";
    public string Status { get; init; } = "";
    public string RuleId { get; init; } = "";
}

public sealed record RequirementGap
{
    public string RequirementId { get; init; } = "";
    public string FrameworkId { get; init; } = "";
    public string SystemId { get; init; } = "";
    public string Result { get; init; } = "";
    public string MappingCoverage { get; init; } = "";
    public IReadOnlyList<string> Controls { get; init; } = [];
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
}

public sealed record FrameworkCoverage
{
    public string FrameworkId { get; init; } = "";
    public int Met { get; init; }
    public int Partial { get; init; }
    public int Gap { get; init; }
    public int Total { get; init; }
    public int Percent { get; init; }
}

public sealed record GapRun
{
    public IReadOnlyList<ControlAssessment> Controls { get; init; } = [];
    public IReadOnlyList<RequirementGap> Requirements { get; init; } = [];
    public IReadOnlyList<FrameworkCoverage> Frameworks { get; init; } = [];
    public IReadOnlyList<TraceEntry> Trace { get; init; } = [];
}
