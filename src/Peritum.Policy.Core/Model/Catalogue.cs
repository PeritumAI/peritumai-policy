namespace Peritum.Policy.Core.Model;

public sealed record ValidationError(string File, string Id, string Message);

public sealed record PackInfo
{
    public string Id { get; init; } = "";
    public string Version { get; init; } = "";
    public string LawAsOf { get; init; } = "";
    public string Description { get; init; } = "";
    public string SourceFile { get; init; } = "";
}

public sealed record FactDefinition
{
    public string Path { get; init; } = "";
    public string Type { get; init; } = "";
    public string? ItemType { get; init; }
    public string? Vocabulary { get; init; }
    public string Scope { get; init; } = "";
    public bool Derived { get; init; }
    public string Description { get; init; } = "";
    public string SourceFile { get; init; } = "";
}

public sealed record FactRegistry
{
    public IReadOnlyList<FactDefinition> Facts { get; init; } = [];
    public IReadOnlyList<string> Variables { get; init; } = [];

    public FactDefinition? Find(string path)
    {
        foreach (var fact in Facts)
        {
            if (string.Equals(fact.Path, path, StringComparison.Ordinal))
                return fact;
        }

        return null;
    }
}

public sealed record Vocabulary
{
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Sets { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    public bool Contains(string set, string value) =>
        Sets.TryGetValue(set, out var values) && values.Contains(value, StringComparer.Ordinal);
}

public sealed record SourceRef
{
    public string Type { get; init; } = "";
    public string Cite { get; init; } = "";
    public string? Url { get; init; }
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
}

public sealed record ReviewFields
{
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string? ReviewedBy { get; init; }
    public string? ReviewedOn { get; init; }
    public string? ReviewNote { get; init; }
}

public sealed record Framework
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Type { get; init; } = "";
    public string Licence { get; init; } = "";
    public string? Version { get; init; }
    public string? Url { get; init; }
    public bool Complete { get; init; }
    public int? ExpectedCount { get; init; }
    public string? Description { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record AppliesTo
{
    public IReadOnlyList<string> Roles { get; init; } = [];
    public IReadOnlyList<string> Tiers { get; init; } = [];
}

public sealed record Requirement
{
    public string Id { get; init; } = "";
    public string? Ref { get; init; }
    public string Title { get; init; } = "";
    public string? Text { get; init; }
    public string? Summary { get; init; }
    public AppliesTo? AppliesTo { get; init; }
    public ConditionNode? AppliesWhen { get; init; }
    public string? TimelineGroup { get; init; }
    // YamlDotNet 18 does not deserialize IReadOnlyList<T>, so this stays a List.
    public List<SourceRef> Sources { get; init; } = [];
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string? ReviewedBy { get; init; }
    public string? ReviewedOn { get; init; }
    public string? ReviewNote { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record TimelineEntry
{
    public string Id { get; init; } = "";
    public string AppliesFrom { get; init; } = "";
    public string? AppliesUntil { get; init; }
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string? ProposedChange { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record FrameworkBundle
{
    public Framework Framework { get; init; } = new();
    public IReadOnlyList<Requirement> Requirements { get; init; } = [];
    public IReadOnlyList<TimelineEntry> Timeline { get; init; } = [];
    public string Folder { get; init; } = "";
}

public sealed record Control
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Objective { get; init; } = "";
    public string Domain { get; init; } = "";
    public string Type { get; init; } = "";
    public ConditionNode? AppliesWhen { get; init; }
    public string? TestProcedure { get; init; }
    public IReadOnlyList<string> Evidence { get; init; } = [];
    public IReadOnlyList<SourceRef> Sources { get; init; } = [];
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string? ReviewedBy { get; init; }
    public string? ReviewedOn { get; init; }
    public string? ReviewNote { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record ControlMapping
{
    public string Requirement { get; init; } = "";
    public IReadOnlyList<string> Controls { get; init; } = [];
    public string Coverage { get; init; } = "";
    public string? Rationale { get; init; }
    public string Source { get; init; } = "";
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string? ReviewedBy { get; init; }
    public string? ReviewedOn { get; init; }
    public string? ReviewNote { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record PolicyDocument
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public ConditionNode? AppliesWhen { get; init; }
    public string? OwnerRole { get; init; }
    public int? ReviewCycleMonths { get; init; }
    public IReadOnlyList<PolicySection> Sections { get; init; } = [];
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record PolicySection
{
    public string Id { get; init; } = "";
    public string Heading { get; init; } = "";
    public ConditionNode? AppliesWhen { get; init; }
    public ConditionNode? When { get; init; }
    public IReadOnlyList<PolicyClause> Clauses { get; init; } = [];
}

public sealed record PolicyClause
{
    public string Id { get; init; } = "";
    public string Text { get; init; } = "";

    /// <summary>Less formal wording. When missing, assembly uses <see cref="Text"/>.</summary>
    public string? Plain { get; init; }

    public IReadOnlyList<string> Implements { get; init; } = [];
    public IReadOnlyList<string> Sources { get; init; } = [];
    public ConditionNode? When { get; init; }
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string? ReviewedBy { get; init; }
    public string? ReviewedOn { get; init; }
    public string? ReviewNote { get; init; }
}

public sealed record RiskScenario
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Level { get; init; } = "";
    public string Category { get; init; } = "";
    public string? Description { get; init; }
    public ConditionNode? Trigger { get; init; }
    public RiskBase? Base { get; init; }
    public IReadOnlyList<RiskModifier> Modifiers { get; init; } = [];
    public IReadOnlyList<RiskMitigation> Mitigations { get; init; } = [];
    public IReadOnlyList<string> Frameworks { get; init; } = [];
    public string? OwnerRole { get; init; }
    public IReadOnlyList<SourceRef> Sources { get; init; } = [];
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string? ReviewedBy { get; init; }
    public string? ReviewedOn { get; init; }
    public string? ReviewNote { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record RiskBase
{
    public int Likelihood { get; init; }
    public int Impact { get; init; }
}

public sealed record RiskModifier
{
    public ConditionNode? When { get; init; }
    public int Likelihood { get; init; }
    public int Impact { get; init; }
    public string? Reason { get; init; }
}

public sealed record RiskMitigation
{
    public string Control { get; init; } = "";
    public string Reduces { get; init; } = "";
    public int By { get; init; }
}

public sealed record RiskScaleLevel
{
    public int Score { get; init; }
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
}

public sealed record RiskScales
{
    public IReadOnlyList<RiskScaleLevel> Likelihood { get; init; } = [];
    public IReadOnlyList<RiskScaleLevel> Impact { get; init; } = [];
    public string SourceFile { get; init; } = "";
}

public sealed record EvidenceItem
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string? Description { get; init; }
    public IReadOnlyList<string> Controls { get; init; } = [];
    public IReadOnlyList<SourceRef> Sources { get; init; } = [];
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record RaciRow
{
    public string Domain { get; init; } = "";
    public string Responsible { get; init; } = "";
    public string Accountable { get; init; } = "";
    public IReadOnlyList<string> Consulted { get; init; } = [];
    public IReadOnlyList<string> Informed { get; init; } = [];
    public string SourceFile { get; init; } = "";
}

public sealed record RuleFile
{
    public string SourceFile { get; init; } = "";
    public IReadOnlyList<ConditionNode> Conditions { get; init; } = [];
}

/// <summary>An official text imported by tools/import_sources.py (content/sources/&lt;framework&gt;/source.yaml).</summary>
public sealed record SourceDocument
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Edition { get; init; } = "";
    public string OfficialUrl { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public string Retrieved { get; init; } = "";
    public string Sha256 { get; init; } = "";
    public string Licence { get; init; } = "";
    public string Attribution { get; init; } = "";
    public int Units { get; init; }
    public string SourceFile { get; init; } = "";
}

/// <summary>One article, paragraph, point, annex or recital of an official text, in document order.</summary>
public sealed record SourceUnit
{
    public string Id { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Number { get; init; } = "";
    public string? Heading { get; init; }
    public string? Parent { get; init; }
    public string? Lead { get; init; }
    public string Text { get; init; } = "";
}

public sealed record SourceBundle
{
    public SourceDocument Document { get; init; } = new();
    public IReadOnlyList<SourceUnit> Units { get; init; } = [];
    public string Folder { get; init; } = "";

    public SourceUnit? Find(string unitId)
    {
        foreach (var unit in Units)
        {
            if (string.Equals(unit.Id, unitId, StringComparison.Ordinal))
                return unit;
        }

        return null;
    }
}

/// <summary>One glossary row from content/glossary.yaml, when that file is present.</summary>
public sealed record GlossaryTerm
{
    public string Term { get; init; } = "";
    public string Definition { get; init; } = "";
    public string Source { get; init; } = "";
}

public sealed record ContentPack
{
    public PackInfo Info { get; init; } = new();
    public FactRegistry Facts { get; init; } = new();
    public Vocabulary Vocab { get; init; } = new();
    public IReadOnlyList<RuleFile> Rules { get; init; } = [];
    public IReadOnlyList<ClassificationRule> ClassificationRules { get; init; } = [];
    public IReadOnlyList<DerivedFactRule> DerivedFactRules { get; init; } = [];
    public IReadOnlyList<ApplicabilityRuleSet> Applicability { get; init; } = [];
    public IReadOnlyList<FrameworkBundle> Frameworks { get; init; } = [];
    public IReadOnlyList<Control> Controls { get; init; } = [];
    public IReadOnlyList<ControlMapping> Mappings { get; init; } = [];
    public IReadOnlyList<PolicyDocument> Policies { get; init; } = [];
    public IReadOnlyList<RiskScenario> Risks { get; init; } = [];
    public RiskScales? Scales { get; init; }
    public IReadOnlyList<EvidenceItem> Evidence { get; init; } = [];
    public IReadOnlyList<RaciRow> Raci { get; init; } = [];
    public IReadOnlyList<SourceBundle> Sources { get; init; } = [];
    public IReadOnlyList<GlossaryTerm> Glossary { get; init; } = [];
    public string Hash { get; init; } = "";
    public string RootPath { get; init; } = "";
}
