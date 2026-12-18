namespace Peritum.Policy.Core.Model;

public sealed record AppliedModifier
{
    public int Likelihood { get; init; }
    public int Impact { get; init; }
    public string Reason { get; init; } = "";
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
}

public sealed record AppliedMitigation
{
    public string Control { get; init; } = "";
    public string Reduces { get; init; } = "";
    public int By { get; init; }
    public string Status { get; init; } = "";
    public decimal Credit { get; init; }
}

public sealed record HeatCell
{
    public int Likelihood { get; init; }
    public int Impact { get; init; }
    public int Count { get; init; }
}

/// <summary>
/// One register row. Engine scores stay filled when the reviewer disagrees.
/// A reviewer-added row leaves the engine columns empty.
/// </summary>
public sealed record RiskAssessment
{
    public string RiskId { get; init; } = "";
    public string Title { get; init; } = "";
    public string Level { get; init; } = "";
    public string SystemId { get; init; } = "";
    public string Category { get; init; } = "";
    public bool ReviewerAdded { get; init; }
    public bool ProhibitedOverride { get; init; }

    public int? InherentLikelihood { get; init; }
    public int? InherentImpact { get; init; }
    public int? InherentScore { get; init; }
    public string? InherentBand { get; init; }

    public IReadOnlyList<AppliedModifier> Modifiers { get; init; } = [];
    public IReadOnlyList<AppliedMitigation> Mitigations { get; init; } = [];

    public int? ResidualLikelihood { get; init; }
    public int? ResidualImpact { get; init; }
    public int? ResidualScore { get; init; }
    public string? ResidualBand { get; init; }

    public int? ReviewerInherentLikelihood { get; init; }
    public int? ReviewerInherentImpact { get; init; }
    public int? ReviewerInherentScore { get; init; }
    public string? ReviewerInherentBand { get; init; }

    public int? ReviewerResidualLikelihood { get; init; }
    public int? ReviewerResidualImpact { get; init; }
    public int? ReviewerResidualScore { get; init; }
    public string? ReviewerResidualBand { get; init; }

    public int? EffectiveLikelihood { get; init; }
    public int? EffectiveImpact { get; init; }
    public int? EffectiveScore { get; init; }
    public string? EffectiveBand { get; init; }

    public string? Decision { get; init; }
    public string? ReviewerReason { get; init; }
    public string? Reviewer { get; init; }
    public DateOnly? ReviewerDate { get; init; }
    public bool Disagreement { get; init; }
    public int? ScoreDifference { get; init; }

    public bool AboveAppetite { get; init; }
    public string? ProposedTreatment { get; init; }
    public IReadOnlyList<AppliedMitigation> ProposedControls { get; init; } = [];
    public string? OwnerRole { get; init; }
    public string? OwnerName { get; init; }
    public int? RoadmapDays { get; init; }
    public int? TargetLikelihood { get; init; }
    public int? TargetImpact { get; init; }
    public int? TargetScore { get; init; }
    public string? TargetBand { get; init; }

    public IReadOnlyList<string> Frameworks { get; init; } = [];
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
}

public sealed record RiskRun
{
    public string Appetite { get; init; } = "";
    public int AppetiteThreshold { get; init; }
    public IReadOnlyList<RiskAssessment> Register { get; init; } = [];
    public IReadOnlyList<RiskAssessment> Treatment { get; init; } = [];
    public IReadOnlyList<RiskAssessment> Disagreements { get; init; } = [];
    public IReadOnlyList<RiskAssessment> TriggerGaps { get; init; } = [];
    public IReadOnlyList<HeatCell> InherentHeat { get; init; } = [];
    public IReadOnlyList<HeatCell> EngineResidualHeat { get; init; } = [];
    public IReadOnlyList<HeatCell> EffectiveHeat { get; init; } = [];
    public IReadOnlyList<TraceEntry> Trace { get; init; } = [];
}
