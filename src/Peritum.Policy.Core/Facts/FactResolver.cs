using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Facts;

/// <summary>
/// Reads org.* and system.* facts off a company file.
/// List fields are always present (an empty list is a value). Nullable scalars are absent until set.
/// Derived facts are not filled here.
/// </summary>
public static class FactResolver
{
    public static FactBag ResolveOrganisation(Company company)
    {
        var bag = new FactBag();
        SetText(bag, "org.id", company.Id);
        SetText(bag, "org.name", company.Name);
        SetBool(bag, "org.fictional", company.Fictional);
        if (company.AsOf is DateOnly date)
            bag.Set("org.as_of", FactValue.Text(date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));

        var profile = company.Profile;
        SetText(bag, "org.hq_country", profile.HqCountry);
        SetNumber(bag, "org.employees", profile.Employees);
        SetNumber(bag, "org.annual_turnover_eur", profile.AnnualTurnoverEur);
        SetNumber(bag, "org.balance_sheet_eur", profile.BalanceSheetEur);
        SetList(bag, "org.sectors", profile.Sectors);
        SetList(bag, "org.markets", profile.Markets);
        SetList(bag, "org.establishments", profile.Establishments);
        SetBool(bag, "org.public_body", profile.PublicBody);
        SetBool(bag, "org.provides_public_service", profile.ProvidesPublicService);
        SetText(bag, "org.financial_entity_type", profile.FinancialEntityType);
        SetList(bag, "org.voluntary_frameworks", profile.VoluntaryFrameworks);
        SetText(bag, "org.risk_appetite", profile.RiskAppetite);

        var data = profile.Data;
        SetBool(bag, "org.data.personal_data", data?.PersonalData);
        SetBool(bag, "org.data.special_category", data?.SpecialCategory);
        SetBool(bag, "org.data.children", data?.Children);
        SetList(bag, "org.data.data_subjects_in", data?.DataSubjectsIn);
        SetNumber(bag, "org.data.consumer_records_count", data?.ConsumerRecordsCount);

        foreach (var role in profile.Roles.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            SetText(bag, "org.roles." + role.Key, role.Value);

        return bag;
    }

    public static FactBag ResolveSystem(Company company, AiSystem system)
    {
        var bag = ResolveOrganisation(company);
        SetText(bag, "system.id", system.Id);
        SetText(bag, "system.name", system.Name);
        SetText(bag, "system.description", system.Description);
        SetText(bag, "system.status", system.Status);
        SetText(bag, "system.role", system.Role);
        SetText(bag, "system.origin", system.Origin);
        SetText(bag, "system.vendor", system.Vendor);
        SetList(bag, "system.placed_on_market_in", system.PlacedOnMarketIn);
        SetList(bag, "system.output_used_in", system.OutputUsedIn);
        SetText(bag, "system.annex_i_product", system.AnnexIProduct);
        SetBool(bag, "system.third_party_conformity", system.ThirdPartyConformity);
        SetList(bag, "system.annex_iii", system.AnnexIii);
        SetBool(bag, "system.art6_3_derogation_claimed", system.Art63DerogationClaimed);
        SetBool(bag, "system.profiling", system.Profiling);
        SetBool(bag, "system.interacts_with_natural_persons", system.InteractsWithNaturalPersons);
        SetBool(bag, "system.generates_synthetic_content", system.GeneratesSyntheticContent);
        SetBool(bag, "system.deepfake", system.Deepfake);
        SetBool(bag, "system.emotion_recognition", system.EmotionRecognition);
        SetText(bag, "system.biometric", system.Biometric);
        SetList(bag, "system.context", system.Context);
        SetBool(bag, "system.gpai_model_provider", system.GpaiModelProvider);
        SetBool(bag, "system.gpai_systemic_risk", system.GpaiSystemicRisk);
        SetBool(bag, "system.open_source_licence", system.OpenSourceLicence);
        SetList(bag, "system.affected_persons", system.AffectedPersons);
        SetText(bag, "system.decision_impact", system.DecisionImpact);
        SetText(bag, "system.human_oversight", system.HumanOversight);
        SetBool(bag, "system.personal_data", system.PersonalData);
        SetBool(bag, "system.special_category", system.SpecialCategory);
        SetBool(bag, "system.children", system.Children);
        SetList(bag, "system.art5_flags", system.Art5Flags);
        SetBool(bag, "system.military_defence_or_national_security", system.MilitaryDefenceOrNationalSecurity);
        SetBool(bag, "system.scientific_research_only", system.ScientificResearchOnly);
        SetBool(bag, "system.personal_non_professional", system.PersonalNonProfessional);
        SetBool(bag, "system.safety_component", system.SafetyComponent);
        SetBool(bag, "system.ai_is_the_product", system.AiIsTheProduct);
        SetBool(bag, "system.substantial_modification", system.SubstantialModification);
        SetBool(bag, "system.intended_purpose_changed", system.IntendedPurposeChanged);
        SetBool(bag, "system.rebranded", system.Rebranded);
        SetBool(bag, "system.emotion_medical_or_safety", system.EmotionMedicalOrSafety);
        return bag;
    }

    private static void SetText(FactBag bag, string path, string? value)
    {
        if (!string.IsNullOrEmpty(value))
            bag.Set(path, FactValue.Text(value));
    }

    private static void SetBool(FactBag bag, string path, bool? value)
    {
        if (value is bool boolean)
            bag.Set(path, FactValue.Bool(boolean));
    }

    private static void SetNumber(FactBag bag, string path, long? value)
    {
        if (value is long number)
            bag.Set(path, FactValue.Number(number));
    }

    // A list the file leaves out means "none recorded", the same as an empty list. Editors drop empty lists when saving.
    private static void SetList(FactBag bag, string path, IReadOnlyList<string>? values)
    {
        bag.Set(path, FactValue.List((values ?? []).Select(FactValue.Text).ToArray()));
    }
}
