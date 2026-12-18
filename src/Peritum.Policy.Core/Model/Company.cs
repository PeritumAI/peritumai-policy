namespace Peritum.Policy.Core.Model;

public sealed record Company
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public bool? Fictional { get; init; }
    public DateOnly? AsOf { get; init; }
    public CompanyProfile Profile { get; init; } = new();
    public IReadOnlyList<AiSystem> AiSystems { get; init; } = [];
    public CompanyControls Controls { get; init; } = new();
    public IReadOnlyList<RiskOverride> RiskOverrides { get; init; } = [];
    public string SourceFile { get; init; } = "";
}

public sealed record CompanyProfile
{
    public string? HqCountry { get; init; }
    public long? Employees { get; init; }
    public long? AnnualTurnoverEur { get; init; }
    public long? BalanceSheetEur { get; init; }
    public IReadOnlyList<string>? Sectors { get; init; }
    public IReadOnlyList<string>? Markets { get; init; }
    public IReadOnlyList<string>? Establishments { get; init; }
    public bool? PublicBody { get; init; }
    public bool? ProvidesPublicService { get; init; }
    public string? FinancialEntityType { get; init; }
    public ProfileData? Data { get; init; }
    public string? RiskAppetite { get; init; }
    public IReadOnlyList<string>? VoluntaryFrameworks { get; init; }
    public IReadOnlyDictionary<string, string> Roles { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

public sealed record ProfileData
{
    public bool? PersonalData { get; init; }
    public bool? SpecialCategory { get; init; }
    public bool? Children { get; init; }
    public IReadOnlyList<string>? DataSubjectsIn { get; init; }
    public long? ConsumerRecordsCount { get; init; }
}

public sealed record AiSystem
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public string? Status { get; init; }
    public string? Role { get; init; }
    public string? Origin { get; init; }
    public string? Vendor { get; init; }
    public IReadOnlyList<string>? PlacedOnMarketIn { get; init; }
    public IReadOnlyList<string>? OutputUsedIn { get; init; }
    public string? AnnexIProduct { get; init; }
    public bool? ThirdPartyConformity { get; init; }
    public IReadOnlyList<string>? AnnexIii { get; init; }
    public bool? Art63DerogationClaimed { get; init; }
    public bool? Profiling { get; init; }
    public bool? InteractsWithNaturalPersons { get; init; }
    public bool? GeneratesSyntheticContent { get; init; }
    public bool? Deepfake { get; init; }
    public bool? EmotionRecognition { get; init; }
    public string? Biometric { get; init; }
    public IReadOnlyList<string>? Context { get; init; }
    public bool? GpaiModelProvider { get; init; }
    public bool? GpaiSystemicRisk { get; init; }
    public bool? OpenSourceLicence { get; init; }
    public IReadOnlyList<string>? AffectedPersons { get; init; }
    public string? DecisionImpact { get; init; }
    public string? HumanOversight { get; init; }
    public bool? PersonalData { get; init; }
    public bool? SpecialCategory { get; init; }
    public bool? Children { get; init; }
    public IReadOnlyList<string>? Art5Flags { get; init; }
    public bool? MilitaryDefenceOrNationalSecurity { get; init; }
    public bool? ScientificResearchOnly { get; init; }
    public bool? PersonalNonProfessional { get; init; }
    public bool? SafetyComponent { get; init; }
    public bool? AiIsTheProduct { get; init; }
    public bool? SubstantialModification { get; init; }
    public bool? IntendedPurposeChanged { get; init; }
    public bool? Rebranded { get; init; }
    public bool? EmotionMedicalOrSafety { get; init; }
}

public sealed record CompanyControls
{
    public string? Default { get; init; }
    public IReadOnlyDictionary<string, string> Status { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

public sealed record RiskOverride
{
    public string Risk { get; init; } = "";
    public string? System { get; init; }
    public ScorePair? Inherent { get; init; }
    public ScorePair? Residual { get; init; }
    public string? Decision { get; init; }
    public string? Reason { get; init; }
    public string? Reviewer { get; init; }
    public DateOnly? Date { get; init; }
}

/// <summary>A score pair may name only likelihood or only impact. The other side is taken from the engine.</summary>
public sealed record ScorePair
{
    public int? Likelihood { get; init; }
    public int? Impact { get; init; }
}
