namespace Peritum.Policy.Core.Model;

public sealed record TraceEntry
{
    public string Step { get; init; } = "";
    public string Subject { get; init; } = "";
    public string RuleId { get; init; } = "";
    public string Result { get; init; } = "";
    public IReadOnlyList<string> FactsUsed { get; init; } = [];
}

public sealed record ClassificationRule
{
    public string Id { get; init; } = "";
    public string Step { get; init; } = "";
    public string Level { get; init; } = "";
    public ConditionNode? When { get; init; }
    public string? Tier { get; init; }
    public bool Stop { get; init; }
    public string? Confidence { get; init; }
    public string? Reason { get; init; }
    public IReadOnlyList<string> Transparency { get; init; } = [];
    public IReadOnlyList<string> Roles { get; init; } = [];
    public IReadOnlyList<string> Gpai { get; init; } = [];
    public string? AddRoleFromFact { get; init; }
    public bool Literacy { get; init; }
    public bool Verify { get; init; }
    public string? VerifyNote { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record DerivedFactRule
{
    public string Id { get; init; } = "";
    public string Fact { get; init; } = "";
    public ConditionNode? When { get; init; }
    public bool? Value { get; init; }
    public bool? Otherwise { get; init; }
    public string? Compute { get; init; }
    public string? Source { get; init; }
    public string? Description { get; init; }
    public string SourceFile { get; init; } = "";
}

public sealed record SystemClassification
{
    public string SystemId { get; init; } = "";
    public string Tier { get; init; } = "";
    public IReadOnlyList<string> Transparency { get; init; } = [];
    public IReadOnlyList<string> Gpai { get; init; } = [];
    public IReadOnlyList<string> Roles { get; init; } = [];
    public string Confidence { get; init; } = Schema.Confidences[0];
    public IReadOnlyList<string> Reasons { get; init; } = [];
}

public sealed record ClassificationRun
{
    public bool AiLiteracyApplies { get; init; }
    public bool GpaiDuties { get; init; }
    public IReadOnlyList<SystemClassification> Systems { get; init; } = [];
    public IReadOnlyList<TraceEntry> Trace { get; init; } = [];

    public SystemClassification System(string id)
    {
        foreach (var system in Systems)
        {
            if (string.Equals(system.SystemId, id, StringComparison.Ordinal))
                return system;
        }

        throw new KeyNotFoundException($"No classification for system '{id}'.");
    }
}
