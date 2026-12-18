using System.Globalization;
using System.Text;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.App.Services;

/// <summary>Writes a company file the parser accepts. Same input yields the same text.</summary>
public static class CompanyYaml
{
    public static string Write(Company company)
    {
        var builder = new StringBuilder();
        builder.Append("# Company file for PeritumAI Policy.\n");
        Line(builder, 0, "id", Scalar(company.Id));
        Line(builder, 0, "name", Scalar(company.Name));
        Line(builder, 0, "fictional", Bool(company.Fictional));
        Line(builder, 0, "as_of", Date(company.AsOf));
        builder.Append("profile:\n");
        WriteProfile(builder, company.Profile);
        WriteSystems(builder, company.AiSystems);
        WriteControls(builder, company.Controls);
        WriteOverrides(builder, company.RiskOverrides);
        return builder.ToString();
    }

    private static void WriteProfile(StringBuilder builder, CompanyProfile profile)
    {
        Line(builder, 1, "hq_country", Scalar(profile.HqCountry));
        Line(builder, 1, "employees", Whole(profile.Employees));
        Line(builder, 1, "annual_turnover_eur", Whole(profile.AnnualTurnoverEur));
        Line(builder, 1, "balance_sheet_eur", Whole(profile.BalanceSheetEur));
        ListLine(builder, 1, "sectors", profile.Sectors);
        ListLine(builder, 1, "markets", profile.Markets);
        ListLine(builder, 1, "establishments", profile.Establishments);
        Line(builder, 1, "public_body", Bool(profile.PublicBody));
        Line(builder, 1, "provides_public_service", Bool(profile.ProvidesPublicService));
        Line(builder, 1, "financial_entity_type", Scalar(profile.FinancialEntityType));
        if (profile.Data is { } data)
        {
            builder.Append("  data:\n");
            Line(builder, 2, "personal_data", Bool(data.PersonalData));
            Line(builder, 2, "special_category", Bool(data.SpecialCategory));
            Line(builder, 2, "children", Bool(data.Children));
            ListLine(builder, 2, "data_subjects_in", data.DataSubjectsIn);
            Line(builder, 2, "consumer_records_count", Whole(data.ConsumerRecordsCount));
        }

        Line(builder, 1, "risk_appetite", Scalar(profile.RiskAppetite));
        ListLine(builder, 1, "voluntary_frameworks", profile.VoluntaryFrameworks);
        if (profile.Roles.Count > 0)
        {
            builder.Append("  roles:\n");
            foreach (var pair in profile.Roles.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                Line(builder, 2, pair.Key, Scalar(pair.Value));
        }
    }

    private static void WriteSystems(StringBuilder builder, IReadOnlyList<AiSystem> systems)
    {
        if (systems.Count == 0)
        {
            builder.Append("ai_systems: []\n");
            return;
        }

        builder.Append("ai_systems:\n");
        foreach (var system in systems)
        {
            builder.Append("  - id: ").Append(Scalar(system.Id)).Append('\n');
            Line(builder, 2, "name", Scalar(system.Name));
            Line(builder, 2, "description", Scalar(system.Description));
            Line(builder, 2, "status", Scalar(system.Status));
            Line(builder, 2, "role", Scalar(system.Role));
            Line(builder, 2, "origin", Scalar(system.Origin));
            Line(builder, 2, "vendor", Scalar(system.Vendor));
            ListLine(builder, 2, "placed_on_market_in", system.PlacedOnMarketIn);
            ListLine(builder, 2, "output_used_in", system.OutputUsedIn);
            Line(builder, 2, "annex_i_product", Scalar(system.AnnexIProduct));
            Line(builder, 2, "third_party_conformity", Bool(system.ThirdPartyConformity));
            ListLine(builder, 2, "annex_iii", system.AnnexIii);
            Line(builder, 2, "art6_3_derogation_claimed", Bool(system.Art63DerogationClaimed));
            Line(builder, 2, "profiling", Bool(system.Profiling));
            Line(builder, 2, "interacts_with_natural_persons", Bool(system.InteractsWithNaturalPersons));
            Line(builder, 2, "generates_synthetic_content", Bool(system.GeneratesSyntheticContent));
            Line(builder, 2, "deepfake", Bool(system.Deepfake));
            Line(builder, 2, "emotion_recognition", Bool(system.EmotionRecognition));
            Line(builder, 2, "biometric", Scalar(system.Biometric));
            ListLine(builder, 2, "context", system.Context);
            Line(builder, 2, "gpai_model_provider", Bool(system.GpaiModelProvider));
            Line(builder, 2, "gpai_systemic_risk", Bool(system.GpaiSystemicRisk));
            Line(builder, 2, "open_source_licence", Bool(system.OpenSourceLicence));
            ListLine(builder, 2, "affected_persons", system.AffectedPersons);
            Line(builder, 2, "decision_impact", Scalar(system.DecisionImpact));
            Line(builder, 2, "human_oversight", Scalar(system.HumanOversight));
            Line(builder, 2, "personal_data", Bool(system.PersonalData));
            Line(builder, 2, "special_category", Bool(system.SpecialCategory));
            Line(builder, 2, "children", Bool(system.Children));
            ListLine(builder, 2, "art5_flags", system.Art5Flags);
            Line(builder, 2, "military_defence_or_national_security", Bool(system.MilitaryDefenceOrNationalSecurity));
            Line(builder, 2, "scientific_research_only", Bool(system.ScientificResearchOnly));
            Line(builder, 2, "personal_non_professional", Bool(system.PersonalNonProfessional));
            Line(builder, 2, "safety_component", Bool(system.SafetyComponent));
            Line(builder, 2, "ai_is_the_product", Bool(system.AiIsTheProduct));
            Line(builder, 2, "substantial_modification", Bool(system.SubstantialModification));
            Line(builder, 2, "intended_purpose_changed", Bool(system.IntendedPurposeChanged));
            Line(builder, 2, "rebranded", Bool(system.Rebranded));
            Line(builder, 2, "emotion_medical_or_safety", Bool(system.EmotionMedicalOrSafety));
        }
    }

    private static void WriteControls(StringBuilder builder, CompanyControls controls)
    {
        builder.Append("controls:\n");
        Line(builder, 1, "default", Scalar(controls.Default));
        if (controls.Status.Count == 0)
        {
            builder.Append("  status: {}\n");
            return;
        }

        builder.Append("  status:\n");
        foreach (var pair in controls.Status.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            Line(builder, 2, pair.Key, Scalar(pair.Value));
    }

    private static void WriteOverrides(StringBuilder builder, IReadOnlyList<RiskOverride> overrides)
    {
        if (overrides.Count == 0)
        {
            builder.Append("risk_overrides: []\n");
            return;
        }

        builder.Append("risk_overrides:\n");
        foreach (var item in overrides)
        {
            builder.Append("  - risk: ").Append(Scalar(item.Risk)).Append('\n');
            Line(builder, 2, "system", Scalar(item.System));
            var inherent = Score(item.Inherent);
            if (inherent is not null)
                Line(builder, 2, "inherent", inherent);
            var residual = Score(item.Residual);
            if (residual is not null)
                Line(builder, 2, "residual", residual);
            Line(builder, 2, "decision", Scalar(item.Decision));
            Line(builder, 2, "reason", Scalar(item.Reason));
            Line(builder, 2, "reviewer", Scalar(item.Reviewer));
            Line(builder, 2, "date", Date(item.Date));
        }
    }

    private static void Line(StringBuilder builder, int indent, string key, string yaml)
    {
        builder.Append(' ', indent * 2);
        builder.Append(key);
        builder.Append(": ");
        builder.Append(yaml);
        builder.Append('\n');
    }

    private static void ListLine(StringBuilder builder, int indent, string key, IReadOnlyList<string>? values)
    {
        if (values is null)
            return;
        Line(builder, indent, key, Flow(values));
    }

    private static string Flow(IReadOnlyList<string> values)
    {
        if (values.Count == 0)
            return "[]";
        return "[" + string.Join(", ", values.Select(Scalar)) + "]";
    }

    private static string? Score(ScorePair? pair)
    {
        if (pair is null || (pair.Likelihood is null && pair.Impact is null))
            return null;
        var parts = new List<string>();
        if (pair.Likelihood is int likelihood)
            parts.Add("likelihood: " + likelihood.ToString(CultureInfo.InvariantCulture));
        if (pair.Impact is int impact)
            parts.Add("impact: " + impact.ToString(CultureInfo.InvariantCulture));
        return "{ " + string.Join(", ", parts) + " }";
    }

    private static string Scalar(string? value)
    {
        if (value is null)
            return "null";
        var escaped = value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
        return "\"" + escaped + "\"";
    }

    private static string Bool(bool? value) => value switch
    {
        true => "true",
        false => "false",
        _ => "null"
    };

    private static string Whole(long? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? "null";

    private static string Date(DateOnly? value) =>
        value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "null";
}
