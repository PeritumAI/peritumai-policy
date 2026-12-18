using System.Globalization;
using Peritum.Policy.Content.Yaml;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Content.Loading;

public static class CompanyParser
{
    private static readonly string[] RootKeys = ["id", "name", "fictional", "as_of", "profile", "ai_systems", "controls", "risk_overrides"];
    private static readonly string[] ProfileKeys =
    [
        "hq_country", "employees", "annual_turnover_eur", "balance_sheet_eur", "sectors", "markets",
        "establishments", "public_body", "provides_public_service", "financial_entity_type", "data",
        "risk_appetite", "voluntary_frameworks", "roles",
    ];
    private static readonly string[] DataKeys =
    [
        "personal_data", "special_category", "children", "data_subjects_in", "consumer_records_count",
    ];
    private static readonly string[] SystemKeys =
    [
        "id", "name", "description", "status", "role", "origin", "vendor", "placed_on_market_in",
        "output_used_in", "annex_i_product", "third_party_conformity", "annex_iii", "art6_3_derogation_claimed",
        "profiling", "interacts_with_natural_persons", "generates_synthetic_content", "deepfake",
        "emotion_recognition", "biometric", "context", "gpai_model_provider", "gpai_systemic_risk",
        "open_source_licence", "affected_persons", "decision_impact", "human_oversight", "personal_data",
        "special_category", "children", "art5_flags", "military_defence_or_national_security",
        "scientific_research_only", "personal_non_professional", "safety_component", "ai_is_the_product",
        "substantial_modification", "intended_purpose_changed", "rebranded", "emotion_medical_or_safety",
    ];
    private static readonly string[] OverrideKeys =
    [
        "risk", "system", "inherent", "residual", "decision", "reason", "reviewer", "date",
    ];

    public static Company Parse(string yaml, string sourceFile, List<ValidationError> errors)
    {
        object? graph;
        try
        {
            graph = YamlSerializers.Objects.Deserialize<object?>(yaml);
        }
        catch (Exception ex)
        {
            errors.Add(new ValidationError(sourceFile, "", ex.Message));
            return new Company { SourceFile = sourceFile };
        }

        var map = YamlNodes.AsMap(graph);
        if (map is null)
        {
            errors.Add(new ValidationError(sourceFile, "", "Company file must be a mapping."));
            return new Company { SourceFile = sourceFile };
        }

        RejectUnknown(map, RootKeys, sourceFile, "", errors);
        var id = OptionalString(map, "id", sourceFile, "", errors) ?? "";
        var name = OptionalString(map, "name", sourceFile, id, errors) ?? "";
        if (id.Length == 0)
            errors.Add(new ValidationError(sourceFile, "", "id is required."));
        if (name.Length == 0)
            errors.Add(new ValidationError(sourceFile, id, "name is required."));

        return new Company
        {
            Id = id,
            Name = name,
            Fictional = OptionalBool(map, "fictional", sourceFile, id, errors),
            AsOf = OptionalDate(map, "as_of", sourceFile, id, errors),
            Profile = ParseProfile(map, sourceFile, id, errors),
            AiSystems = ParseSystems(map, sourceFile, id, errors),
            Controls = ParseControls(map, sourceFile, id, errors),
            RiskOverrides = ParseOverrides(map, sourceFile, id, errors),
            SourceFile = sourceFile,
        };
    }

    private static CompanyProfile ParseProfile(Dictionary<string, object?> root, string file, string id, List<ValidationError> errors)
    {
        if (!root.ContainsKey("profile"))
        {
            errors.Add(new ValidationError(file, id, "profile is required."));
            return new CompanyProfile();
        }

        var map = RequireMap(root["profile"], file, id, "profile", errors);
        if (map is null)
            return new CompanyProfile();

        RejectUnknown(map, ProfileKeys, file, id, errors);
        ProfileData? data = null;
        if (map.ContainsKey("data"))
        {
            var dataMap = RequireMap(map["data"], file, id, "profile.data", errors);
            if (dataMap is not null)
            {
                RejectUnknown(dataMap, DataKeys, file, id, errors);
                data = new ProfileData
                {
                    PersonalData = OptionalBool(dataMap, "personal_data", file, id, errors),
                    SpecialCategory = OptionalBool(dataMap, "special_category", file, id, errors),
                    Children = OptionalBool(dataMap, "children", file, id, errors),
                    DataSubjectsIn = OptionalStringList(dataMap, "data_subjects_in", file, id, errors),
                    ConsumerRecordsCount = OptionalLong(dataMap, "consumer_records_count", file, id, errors),
                };
            }
        }

        return new CompanyProfile
        {
            HqCountry = OptionalString(map, "hq_country", file, id, errors),
            Employees = OptionalLong(map, "employees", file, id, errors),
            AnnualTurnoverEur = OptionalLong(map, "annual_turnover_eur", file, id, errors),
            BalanceSheetEur = OptionalLong(map, "balance_sheet_eur", file, id, errors),
            Sectors = OptionalStringList(map, "sectors", file, id, errors),
            Markets = OptionalStringList(map, "markets", file, id, errors),
            Establishments = OptionalStringList(map, "establishments", file, id, errors),
            PublicBody = OptionalBool(map, "public_body", file, id, errors),
            ProvidesPublicService = OptionalBool(map, "provides_public_service", file, id, errors),
            FinancialEntityType = OptionalString(map, "financial_entity_type", file, id, errors),
            Data = data,
            RiskAppetite = OptionalString(map, "risk_appetite", file, id, errors),
            VoluntaryFrameworks = OptionalStringList(map, "voluntary_frameworks", file, id, errors),
            Roles = ParseRoles(map, file, id, errors),
        };
    }

    private static IReadOnlyList<AiSystem> ParseSystems(Dictionary<string, object?> root, string file, string id, List<ValidationError> errors)
    {
        if (!root.TryGetValue("ai_systems", out var node) || node is null)
            return [];
        var list = YamlNodes.AsList(node);
        if (list is null)
        {
            errors.Add(new ValidationError(file, id, "ai_systems must be a list."));
            return [];
        }

        var systems = new List<AiSystem>(list.Count);
        foreach (var item in list)
        {
            var map = RequireMap(item, file, id, "ai_systems", errors);
            if (map is null)
                continue;
            RejectUnknown(map, SystemKeys, file, id, errors);
            var systemId = OptionalString(map, "id", file, id, errors) ?? "";
            if (systemId.Length == 0)
                errors.Add(new ValidationError(file, id, "ai system id is required."));
            systems.Add(new AiSystem
            {
                Id = systemId,
                Name = OptionalString(map, "name", file, systemId, errors) ?? "",
                Description = OptionalString(map, "description", file, systemId, errors),
                Status = OptionalString(map, "status", file, systemId, errors),
                Role = OptionalString(map, "role", file, systemId, errors),
                Origin = OptionalString(map, "origin", file, systemId, errors),
                Vendor = OptionalString(map, "vendor", file, systemId, errors),
                PlacedOnMarketIn = OptionalStringList(map, "placed_on_market_in", file, systemId, errors),
                OutputUsedIn = OptionalStringList(map, "output_used_in", file, systemId, errors),
                AnnexIProduct = OptionalString(map, "annex_i_product", file, systemId, errors),
                ThirdPartyConformity = OptionalBool(map, "third_party_conformity", file, systemId, errors),
                AnnexIii = OptionalStringList(map, "annex_iii", file, systemId, errors),
                Art63DerogationClaimed = OptionalBool(map, "art6_3_derogation_claimed", file, systemId, errors),
                Profiling = OptionalBool(map, "profiling", file, systemId, errors),
                InteractsWithNaturalPersons = OptionalBool(map, "interacts_with_natural_persons", file, systemId, errors),
                GeneratesSyntheticContent = OptionalBool(map, "generates_synthetic_content", file, systemId, errors),
                Deepfake = OptionalBool(map, "deepfake", file, systemId, errors),
                EmotionRecognition = OptionalBool(map, "emotion_recognition", file, systemId, errors),
                Biometric = OptionalString(map, "biometric", file, systemId, errors),
                Context = OptionalStringList(map, "context", file, systemId, errors),
                GpaiModelProvider = OptionalBool(map, "gpai_model_provider", file, systemId, errors),
                GpaiSystemicRisk = OptionalBool(map, "gpai_systemic_risk", file, systemId, errors),
                OpenSourceLicence = OptionalBool(map, "open_source_licence", file, systemId, errors),
                AffectedPersons = OptionalStringList(map, "affected_persons", file, systemId, errors),
                DecisionImpact = OptionalString(map, "decision_impact", file, systemId, errors),
                HumanOversight = OptionalString(map, "human_oversight", file, systemId, errors),
                PersonalData = OptionalBool(map, "personal_data", file, systemId, errors),
                SpecialCategory = OptionalBool(map, "special_category", file, systemId, errors),
                Children = OptionalBool(map, "children", file, systemId, errors),
                Art5Flags = OptionalStringList(map, "art5_flags", file, systemId, errors),
                MilitaryDefenceOrNationalSecurity = OptionalBool(map, "military_defence_or_national_security", file, systemId, errors),
                ScientificResearchOnly = OptionalBool(map, "scientific_research_only", file, systemId, errors),
                PersonalNonProfessional = OptionalBool(map, "personal_non_professional", file, systemId, errors),
                SafetyComponent = OptionalBool(map, "safety_component", file, systemId, errors),
                AiIsTheProduct = OptionalBool(map, "ai_is_the_product", file, systemId, errors),
                SubstantialModification = OptionalBool(map, "substantial_modification", file, systemId, errors),
                IntendedPurposeChanged = OptionalBool(map, "intended_purpose_changed", file, systemId, errors),
                Rebranded = OptionalBool(map, "rebranded", file, systemId, errors),
                EmotionMedicalOrSafety = OptionalBool(map, "emotion_medical_or_safety", file, systemId, errors),
            });
        }

        return systems;
    }

    private static CompanyControls ParseControls(Dictionary<string, object?> root, string file, string id, List<ValidationError> errors)
    {
        if (!root.ContainsKey("controls") || root["controls"] is null)
            return new CompanyControls();
        var map = RequireMap(root["controls"], file, id, "controls", errors);
        if (map is null)
            return new CompanyControls();
        RejectUnknown(map, ["default", "status"], file, id, errors);
        var status = new Dictionary<string, string>(StringComparer.Ordinal);
        if (map.TryGetValue("status", out var statusNode) && statusNode is not null)
        {
            var statusMap = RequireMap(statusNode, file, id, "controls.status", errors);
            if (statusMap is not null)
            {
                foreach (var pair in statusMap.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    if (pair.Value is not string value)
                        errors.Add(new ValidationError(file, id, $"controls.status.{pair.Key} must be a string."));
                    else
                        status[pair.Key] = value;
                }
            }
        }

        return new CompanyControls
        {
            Default = OptionalString(map, "default", file, id, errors),
            Status = status,
        };
    }

    private static IReadOnlyList<RiskOverride> ParseOverrides(Dictionary<string, object?> root, string file, string id, List<ValidationError> errors)
    {
        if (!root.TryGetValue("risk_overrides", out var node) || node is null)
            return [];
        var list = YamlNodes.AsList(node);
        if (list is null)
        {
            errors.Add(new ValidationError(file, id, "risk_overrides must be a list."));
            return [];
        }

        var overrides = new List<RiskOverride>(list.Count);
        var index = 0;
        foreach (var item in list)
        {
            index++;
            var map = RequireMap(item, file, id, "risk_overrides", errors);
            if (map is null)
                continue;
            RejectUnknown(map, OverrideKeys, file, id, errors);
            var risk = OptionalString(map, "risk", file, id, errors) ?? "";
            var label = risk.Length == 0 ? $"risk_overrides[{index.ToString(CultureInfo.InvariantCulture)}]" : risk;
            overrides.Add(new RiskOverride
            {
                Risk = risk,
                System = OptionalString(map, "system", file, label, errors),
                Inherent = ParseScore(map, "inherent", file, label, errors),
                Residual = ParseScore(map, "residual", file, label, errors),
                Decision = OptionalString(map, "decision", file, label, errors),
                Reason = OptionalString(map, "reason", file, label, errors),
                Reviewer = OptionalString(map, "reviewer", file, label, errors),
                Date = OptionalDate(map, "date", file, label, errors),
            });
        }

        return overrides;
    }

    private static ScorePair? ParseScore(Dictionary<string, object?> map, string key, string file, string id, List<ValidationError> errors)
    {
        if (!map.ContainsKey(key) || map[key] is null)
            return null;
        var score = RequireMap(map[key], file, id, key, errors);
        if (score is null)
            return null;
        RejectUnknown(score, ["likelihood", "impact"], file, id, errors);
        return new ScorePair
        {
            Likelihood = OptionalInt(score, "likelihood", file, id, errors),
            Impact = OptionalInt(score, "impact", file, id, errors),
        };
    }

    private static IReadOnlyDictionary<string, string> ParseRoles(Dictionary<string, object?> map, string file, string id, List<ValidationError> errors)
    {
        var roles = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!map.TryGetValue("roles", out var node) || node is null)
            return roles;
        var roleMap = RequireMap(node, file, id, "profile.roles", errors);
        if (roleMap is null)
            return roles;
        foreach (var pair in roleMap)
        {
            if (pair.Value is not string value || string.IsNullOrWhiteSpace(value))
                errors.Add(new ValidationError(file, id, $"profile.roles.{pair.Key} must be a non-empty string."));
            else
                roles[pair.Key] = value;
        }

        return roles;
    }

    private static string? OptionalString(Dictionary<string, object?> map, string key, string file, string id, List<ValidationError> errors)
    {
        if (!map.TryGetValue(key, out var node) || node is null)
            return null;
        if (node is string text)
            return text;
        errors.Add(new ValidationError(file, id, $"{key} must be a string."));
        return null;
    }

    private static bool? OptionalBool(Dictionary<string, object?> map, string key, string file, string id, List<ValidationError> errors)
    {
        if (!map.TryGetValue(key, out var node) || node is null)
            return null;
        if (node is bool value)
            return value;
        errors.Add(new ValidationError(file, id, $"{key} must be a boolean."));
        return null;
    }

    private static long? OptionalLong(Dictionary<string, object?> map, string key, string file, string id, List<ValidationError> errors)
    {
        if (!map.TryGetValue(key, out var node) || node is null)
            return null;
        if (YamlNodes.TryWholeNumber(node, out var value))
            return value;
        errors.Add(new ValidationError(file, id, $"{key} must be an integer."));
        return null;
    }

    private static int? OptionalInt(Dictionary<string, object?> map, string key, string file, string id, List<ValidationError> errors)
    {
        var number = OptionalLong(map, key, file, id, errors);
        if (number is null)
            return null;
        if (number.Value is < int.MinValue or > int.MaxValue)
        {
            errors.Add(new ValidationError(file, id, $"{key} must be an integer."));
            return null;
        }

        return (int)number.Value;
    }

    private static DateOnly? OptionalDate(Dictionary<string, object?> map, string key, string file, string id, List<ValidationError> errors)
    {
        if (!map.TryGetValue(key, out var node) || node is null)
            return null;
        if (node is DateTime dateTime)
            return DateOnly.FromDateTime(dateTime);
        if (node is DateTimeOffset dateTimeOffset)
            return DateOnly.FromDateTime(dateTimeOffset.DateTime);
        if (node is not string text)
        {
            errors.Add(new ValidationError(file, id, $"{key} must be a yyyy-MM-dd date."));
            return null;
        }

        if (!IsoDate.TryParse(text, out var date))
        {
            errors.Add(new ValidationError(file, id, $"{key} '{text}' is not a yyyy-MM-dd date."));
            return null;
        }

        return date;
    }

    private static IReadOnlyList<string>? OptionalStringList(Dictionary<string, object?> map, string key, string file, string id, List<ValidationError> errors)
    {
        if (!map.ContainsKey(key))
            return null;
        if (map[key] is null)
        {
            errors.Add(new ValidationError(file, id, $"{key} must be a list."));
            return null;
        }

        var list = YamlNodes.AsList(map[key]);
        if (list is null)
        {
            errors.Add(new ValidationError(file, id, $"{key} must be a list."));
            return null;
        }

        var values = new List<string>(list.Count);
        foreach (var item in list)
        {
            if (item is not string text)
                errors.Add(new ValidationError(file, id, $"{key} entries must be strings."));
            else
                values.Add(text);
        }

        return values;
    }

    private static Dictionary<string, object?>? RequireMap(object? node, string file, string id, string label, List<ValidationError> errors)
    {
        var map = YamlNodes.AsMap(node);
        if (map is not null)
            return map;
        errors.Add(new ValidationError(file, id, $"{label} must be a mapping."));
        return null;
    }

    private static void RejectUnknown(Dictionary<string, object?> map, IReadOnlyList<string> known, string file, string id, List<ValidationError> errors)
    {
        foreach (var key in map.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            if (!known.Contains(key, StringComparer.Ordinal))
                errors.Add(new ValidationError(file, id, $"Unknown field '{key}'."));
        }
    }
}
