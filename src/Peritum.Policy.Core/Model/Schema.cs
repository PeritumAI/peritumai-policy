namespace Peritum.Policy.Core.Model;

/// <summary>Closed schema enumerations from SPEC §4 and RISK-METHOD. Company vocabularies live in content/vocab.yaml.</summary>
public static class Schema
{
    public const string Draft = "draft";
    public const string Reviewed = "reviewed";
    public const string Approved = "approved";

    public static readonly string[] Statuses = [Draft, Reviewed, Approved];

    public static readonly string[] FrameworkTypes = ["law", "standard", "framework", "criteria", "principles"];

    public static readonly string[] Licences = ["public", "public_domain", "proprietary", "summary_only"];

    public static readonly string[] RestrictedLicences = ["proprietary", "summary_only"];

    public static readonly string[] ControlTypes = ["preventive", "detective", "corrective", "directive"];

    public static readonly string[] Coverages = ["full", "partial"];

    public static readonly string[] RiskLevels = ["org", "system"];

    public static readonly string[] RiskCategories =
    [
        "fairness", "privacy", "security", "safety", "transparency", "accountability",
        "reliability", "ip", "legal", "third_party", "operational", "information_integrity", "environmental",
    ];

    public static readonly string[] RiskDecisions = ["mitigate", "accept", "transfer", "avoid"];

    public static readonly string[] Tiers = ["prohibited", "high", "limited", "minimal", "out_of_scope"];

    public static readonly string[] Confidences = ["determined", "needs_review"];

    public static readonly string[] ApplicabilityResults = ["mandatory", "voluntary", "not_applicable", "needs_review"];

    public static readonly string[] TemporalStatuses = ["in_force", "upcoming"];

    public static readonly string[] ClassificationSteps =
    [
        "scope", "role", "prohibited", "annex_i", "annex_iii", "transparency", "gpai", "residual", "literacy",
    ];

    public static readonly string[] DerivedComputes =
    [
        "any_ai_system", "any_non_retired_system", "list_nonempty", "org_eu_nexus",
    ];

    public static readonly string[] FactTypes = ["boolean", "integer", "string", "date", "list"];

    public static readonly string[] FactScopes = ["org", "system"];

    /// <summary>Prohibited-practice risk. The engine score is fixed at 5×5 and cannot be overridden downward.</summary>
    public const string ProhibitedPracticeRiskId = "RSK-LEGAL-00";

    public const int ProhibitedPracticeScore = 5;

    /// <summary>Domain folder name → control id abbreviation (CONTENT-GUIDE §4).</summary>
    public static readonly IReadOnlyDictionary<string, string> ControlDomains =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["governance"] = "GOV",
            ["risk"] = "RSK",
            ["inventory"] = "INV",
            ["data"] = "DAT",
            ["development"] = "DEV",
            ["oversight"] = "OVS",
            ["transparency"] = "TRN",
            ["third_party"] = "TPM",
            ["incident"] = "INC",
            ["literacy"] = "LIT",
            ["monitoring"] = "MON",
            ["security"] = "SEC",
            ["privacy"] = "PRV",
            ["resilience"] = "RES",
            ["access"] = "ACC",
            ["audit"] = "AUD",
            ["hr"] = "HR",
        };

    public static bool IsKnown(string[] allowed, string? value) =>
        value is not null && Array.IndexOf(allowed, value) >= 0;

    public static bool IsRestrictedLicence(string? licence) =>
        licence is not null && Array.IndexOf(RestrictedLicences, licence) >= 0;
}
