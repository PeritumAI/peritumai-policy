namespace Peritum.Policy.Core.Model;

/// <summary>
/// Machine-readable study result written to run.json.
/// Dates are ISO strings. Lists are already ordered.
/// </summary>
public sealed record StudyReport
{
    public string CompanyId { get; init; } = "";
    public string CompanyName { get; init; } = "";
    public bool Fictional { get; init; }
    public string AsOf { get; init; } = "";
    public string PackId { get; init; } = "";
    public string PackVersion { get; init; } = "";
    public string PackHash { get; init; } = "";
    public string PackLawAsOf { get; init; } = "";
    public string Disclaimer { get; init; } = "";
    public bool AiLiteracyApplies { get; init; }
    public string LiteracyLine { get; init; } = "";
    public bool GpaiDuties { get; init; }
    public string GpaiLine { get; init; } = "";
    public string RiskAppetite { get; init; } = "";
    public int AppetiteThreshold { get; init; }
    public int SystemCount { get; init; }
    public int TierProhibited { get; init; }
    public int TierHigh { get; init; }
    public int TierLimited { get; init; }
    public int TierMinimal { get; init; }
    public int TierOutOfScope { get; init; }
    public int TierReview { get; init; }
    public int FrameworksMandatory { get; init; }
    public int FrameworksVoluntary { get; init; }
    public int FrameworksReview { get; init; }
    public string FrameworkLine { get; init; } = "";
    public int ObligationsInForce { get; init; }
    public int ObligationsUpcoming { get; init; }
    public string NextDate { get; init; } = "";
    public string NextDateLabel { get; init; } = "";
    public int ControlsMet { get; init; }
    public int ControlsPartial { get; init; }
    public int ControlsGap { get; init; }
    public int ControlsTotal { get; init; }
    public int ControlMetWidth { get; init; }
    public int ControlPartialWidth { get; init; }
    public int ControlGapWidth { get; init; }
    public string ControlLine { get; init; } = "";
    public int RisksAboveAppetite { get; init; }
    public int BandCritical { get; init; }
    public int BandHigh { get; init; }
    public int BandMedium { get; init; }
    public int BandLow { get; init; }
    public int ReviewNeeds { get; init; }
    public int ReviewVerify { get; init; }
    public int ReviewDiffer { get; init; }
    public bool AnyDraft { get; init; }
    public IReadOnlyList<string> ControlDomains { get; init; } = [];
    public IReadOnlyList<string> ControlFrameworks { get; init; } = [];
    public IReadOnlyList<StudySystem> Systems { get; init; } = [];
    public IReadOnlyList<StudyFramework> Frameworks { get; init; } = [];
    public IReadOnlyList<StudyObligation> Obligations { get; init; } = [];
    public IReadOnlyList<StudyLawSource> LawSources { get; init; } = [];
    public IReadOnlyList<StudyLawText> LawTexts { get; init; } = [];
    public IReadOnlyList<StudyPolicy> Policies { get; init; } = [];
    public IReadOnlyList<StudyControlRow> Controls { get; init; } = [];
    public IReadOnlyList<StudyRiskRow> Risks { get; init; } = [];
    public StudyHeat Heat { get; init; } = new();
    public IReadOnlyList<StudySoaRow> Iso27001Soa { get; init; } = [];
    public IReadOnlyList<StudySoaRow> Iso42001Soa { get; init; } = [];
    public IReadOnlyList<StudyEvidenceRow> Evidence { get; init; } = [];
    public IReadOnlyList<StudyRaciRow> Raci { get; init; } = [];
    public IReadOnlyList<StudyRoadmapRow> Roadmap { get; init; } = [];
    public IReadOnlyList<StudyRoadmapRow> FirstSteps { get; init; } = [];
    public IReadOnlyList<StudyCoverageRow> Coverage { get; init; } = [];
    public IReadOnlyList<StudyRiskRow> Disagreements { get; init; } = [];
    public IReadOnlyList<StudyReviewItem> Review { get; init; } = [];
    public IReadOnlyList<StudyCrosswalkRow> Crosswalk { get; init; } = [];
}

public sealed record StudyResult(StudyReport Report, IReadOnlyList<TraceEntry> Trace);

public sealed record StudyWhy
{
    public string RuleId { get; init; } = "";
    public string Result { get; init; } = "";
    public string Reason { get; init; } = "";
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
}

public sealed record StudySystem
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Tier { get; init; } = "";
    public string Confidence { get; init; } = "";
    public IReadOnlyList<string> Roles { get; init; } = [];
    public string RoleText { get; init; } = "";
    public IReadOnlyList<string> Transparency { get; init; } = [];
    public IReadOnlyList<string> Gpai { get; init; } = [];
    public IReadOnlyList<string> Reasons { get; init; } = [];
    public string Summary { get; init; } = "";
    public IReadOnlyList<StudyWhy> Why { get; init; } = [];
}

public sealed record StudyFramework
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Type { get; init; } = "";
    public string Result { get; init; } = "";
    public string Reason { get; init; } = "";
    public string RuleId { get; init; } = "";
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
    public string Sentence { get; init; } = "";
    public int Met { get; init; }
    public int Partial { get; init; }
    public int Gap { get; init; }
    public int Total { get; init; }
    public int Percent { get; init; }
    public int MetWidth { get; init; }
    public int PartialWidth { get; init; }
    public int GapWidth { get; init; }
}

/// <summary>An official text quoted in this run, with where it came from (backlog B2).</summary>
public sealed record StudyLawSource
{
    public string FrameworkId { get; init; } = "";
    public string Title { get; init; } = "";
    public string Edition { get; init; } = "";
    public string OfficialUrl { get; init; } = "";
    public string Attribution { get; init; } = "";
}

/// <summary>The official wording of one requirement this company has to meet.</summary>
public sealed record StudyLawText
{
    public string RequirementId { get; init; } = "";
    public string FrameworkId { get; init; } = "";
    public string Ref { get; init; } = "";
    public string Title { get; init; } = "";
    public string Text { get; init; } = "";
}

public sealed record StudyObligation
{
    public string RequirementId { get; init; } = "";
    public string FrameworkId { get; init; } = "";
    public string FrameworkName { get; init; } = "";
    public string SystemId { get; init; } = "";
    public string Title { get; init; } = "";
    public string Ref { get; init; } = "";
    public string Temporal { get; init; } = "";
    public string AppliesFrom { get; init; } = "";
    public string Gap { get; init; } = "";
    public string MappingCoverage { get; init; } = "";
    public string MappingStatus { get; init; } = "";
    public bool MappingVerify { get; init; }
    public string ContentStatus { get; init; } = "";
    public bool Verify { get; init; }
    public string VerifyNote { get; init; } = "";
    public IReadOnlyList<string> Controls { get; init; } = [];
    public IReadOnlyList<string> Sources { get; init; } = [];
}

public sealed record StudyPolicy
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string OwnerRole { get; init; } = "";
    public string OwnerName { get; init; } = "";
    public string Owner { get; init; } = "";
    public int? ReviewCycleMonths { get; init; }
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string VerifyNote { get; init; } = "";
    public int ClauseCount { get; init; }
    public IReadOnlyList<StudySection> Sections { get; init; } = [];
}

public sealed record StudySection
{
    public string Id { get; init; } = "";
    public string Heading { get; init; } = "";
    public IReadOnlyList<StudyClause> Clauses { get; init; } = [];
}

public sealed record StudyClause
{
    public string Id { get; init; } = "";
    public string SystemId { get; init; } = "";
    public string Text { get; init; } = "";
    public IReadOnlyList<string> Implements { get; init; } = [];
    public IReadOnlyList<string> Sources { get; init; } = [];
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string VerifyNote { get; init; } = "";
}

public sealed record StudyControlRow
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Domain { get; init; } = "";
    public string Type { get; init; } = "";
    public string Objective { get; init; } = "";
    public string TestProcedure { get; init; } = "";
    public string Status { get; init; } = "";
    public string ContentStatus { get; init; } = "";
    public bool Verify { get; init; }
    public IReadOnlyList<string> Evidence { get; init; } = [];
    public IReadOnlyList<string> Frameworks { get; init; } = [];
    public IReadOnlyList<string> Requirements { get; init; } = [];
}

public sealed record StudyRiskRow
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
    public string InherentBand { get; init; } = "";
    public string Modifiers { get; init; } = "";
    public string Mitigations { get; init; } = "";
    public int? ResidualLikelihood { get; init; }
    public int? ResidualImpact { get; init; }
    public int? ResidualScore { get; init; }
    public string ResidualBand { get; init; } = "";
    public int? ReviewerInherentLikelihood { get; init; }
    public int? ReviewerInherentImpact { get; init; }
    public int? ReviewerInherentScore { get; init; }
    public string ReviewerInherentBand { get; init; } = "";
    public int? ReviewerResidualLikelihood { get; init; }
    public int? ReviewerResidualImpact { get; init; }
    public int? ReviewerResidualScore { get; init; }
    public string ReviewerResidualBand { get; init; } = "";
    public int? EffectiveLikelihood { get; init; }
    public int? EffectiveImpact { get; init; }
    public int? EffectiveScore { get; init; }
    public string EffectiveBand { get; init; } = "";
    public string Decision { get; init; } = "";
    public string ReviewerReason { get; init; } = "";
    public string Reviewer { get; init; } = "";
    public string ReviewerDate { get; init; } = "";
    public bool Disagreement { get; init; }
    public int? ScoreDifference { get; init; }
    public bool AboveAppetite { get; init; }
    public string ProposedTreatment { get; init; } = "";
    public string ProposedControls { get; init; } = "";
    public string Owner { get; init; } = "";
    public int? RoadmapDays { get; init; }
    public int? TargetLikelihood { get; init; }
    public int? TargetImpact { get; init; }
    public int? TargetScore { get; init; }
    public string TargetBand { get; init; } = "";
    public string Frameworks { get; init; } = "";
}

public sealed record StudyHeat
{
    public IReadOnlyList<StudyHeatRow> Inherent { get; init; } = [];
    public IReadOnlyList<StudyHeatRow> EngineResidual { get; init; } = [];
    public IReadOnlyList<StudyHeatRow> Effective { get; init; } = [];
}

public sealed record StudyHeatRow
{
    public int Impact { get; init; }
    public IReadOnlyList<StudyHeatCell> Cells { get; init; } = [];
}

public sealed record StudyHeatCell
{
    public int Likelihood { get; init; }
    public int Impact { get; init; }
    public int Count { get; init; }
}

public sealed record StudySoaRow
{
    public string RequirementId { get; init; } = "";
    public string Ref { get; init; } = "";
    public string Title { get; init; } = "";
    public bool Applicable { get; init; }
    public string Reason { get; init; } = "";
    public string Systems { get; init; } = "";
    public string Controls { get; init; } = "";
    public string Implementation { get; init; } = "";
    public string ContentStatus { get; init; } = "";
    public bool Verify { get; init; }
}

public sealed record StudyEvidenceRow
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Controls { get; init; } = "";
    public string ContentStatus { get; init; } = "";
    public bool Verify { get; init; }
}

public sealed record StudyRaciRow
{
    public string Domain { get; init; } = "";
    public string Responsible { get; init; } = "";
    public string Accountable { get; init; } = "";
    public string Consulted { get; init; } = "";
    public string Informed { get; init; } = "";
}

public sealed record StudyRoadmapRow
{
    public int Days { get; init; }
    public string RiskId { get; init; } = "";
    public string SystemId { get; init; } = "";
    public string Title { get; init; } = "";
    public string Band { get; init; } = "";
    public int? Score { get; init; }
    public string Treatment { get; init; } = "";
    public string Owner { get; init; } = "";
    public int? TargetScore { get; init; }
    public string TargetBand { get; init; } = "";
}

public sealed record StudyCoverageRow
{
    public string FrameworkId { get; init; } = "";
    public string Name { get; init; } = "";
    public int Met { get; init; }
    public int Partial { get; init; }
    public int Gap { get; init; }
    public int Total { get; init; }
    public int Percent { get; init; }
}

public sealed record StudyReviewItem
{
    public string Kind { get; init; } = "";
    public string Subject { get; init; } = "";
    public string Detail { get; init; } = "";
    public string RuleId { get; init; } = "";
    public string SourceFile { get; init; } = "";
}

public sealed record StudyCrosswalkRow
{
    public string RequirementId { get; init; } = "";
    public string FrameworkId { get; init; } = "";
    public string Title { get; init; } = "";
    public IReadOnlyList<string> Controls { get; init; } = [];
}
