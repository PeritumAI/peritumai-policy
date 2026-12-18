using System.Collections.ObjectModel;
using System.Globalization;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.App.ViewModels;

public enum FieldKind
{
    Text,
    Multiline,
    Number,
    Date,
    Choice,
    Tri,
    Multi,
    Comma
}

public sealed record FieldSpec(string Key, string Label, string Group, FieldKind Kind, string? Vocab, string FactPath, string Fallback);

public sealed class OptionToggle : Notify
{
    private bool _isOn;
    private bool _mute;

    public OptionToggle(string value, DraftField parent)
    {
        Value = value;
        Parent = parent;
    }

    public string Value { get; }
    public DraftField Parent { get; }
    public string Label => Chips.Pretty(Value);

    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (!Set(ref _isOn, value))
                return;
            if (value && !_mute)
                Parent.ClearUnknown();
            Parent.Bubble();
        }
    }

    public void SetOff()
    {
        _mute = true;
        IsOn = false;
        _mute = false;
    }
}

public sealed class DraftField : Notify
{
    private string _text = "";
    private bool _unknown;
    private bool _mute;

    public DraftField(FieldSpec spec)
    {
        Spec = spec;
        Options = [];
        Choices = [];
    }

    public FieldSpec Spec { get; }
    public ObservableCollection<OptionToggle> Options { get; }
    public List<string> Choices { get; }
    public event Action? Changed;

    public string Text
    {
        get => _text;
        set
        {
            if (!Set(ref _text, value))
                return;
            Bubble();
        }
    }

    public bool Unknown
    {
        get => _unknown;
        set
        {
            if (!Set(ref _unknown, value))
                return;
            if (value)
            {
                foreach (var option in Options)
                    option.SetOff();
            }

            Bubble();
        }
    }

    public void Bubble()
    {
        if (!_mute)
            Changed?.Invoke();
    }

    public void ClearUnknown()
    {
        if (!_unknown)
            return;
        _unknown = false;
        Raise(nameof(Unknown));
    }

    public void Mute(Action fill)
    {
        _mute = true;
        fill();
        _mute = false;
    }

    public string? OptionalText() => string.IsNullOrWhiteSpace(Text) ? null : Text.Trim();

    public bool? OptionalBool() => Text switch
    {
        "true" => true,
        "false" => false,
        _ => null
    };

    public long? OptionalLong(List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(Text))
            return null;
        if (long.TryParse(Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            return value;
        errors.Add(Spec.Label + " must be an integer.");
        return null;
    }

    public DateOnly? OptionalDate(List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(Text))
            return null;
        if (IsoDate.TryParse(Text.Trim(), out var date))
            return date;
        errors.Add(Spec.Label + " must be YYYY-MM-DD.");
        return null;
    }

    public IReadOnlyList<string>? OptionalList()
    {
        if (Unknown)
            return null;
        return Options.Where(option => option.IsOn).Select(option => option.Value).ToArray();
    }

    public IReadOnlyList<string>? CommaList()
    {
        if (Unknown)
            return null;
        if (string.IsNullOrWhiteSpace(Text))
            return [];
        return Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}

public sealed class RoleDraft : Notify
{
    private string _person = "";

    public RoleDraft(string key)
    {
        Key = key;
    }

    public string Key { get; }
    public string Label => Chips.Pretty(Key);
    public event Action? Changed;

    public string Person
    {
        get => _person;
        set
        {
            if (!Set(ref _person, value))
                return;
            Changed?.Invoke();
        }
    }
}

public sealed class SystemDraft : Notify
{
    public SystemDraft(IReadOnlyList<DraftField> fields)
    {
        Fields = fields;
        Map = fields.ToDictionary(field => field.Spec.Key, StringComparer.Ordinal);
        foreach (var field in fields)
        {
            field.Changed += () =>
            {
                RaiseLabel();
                Changed?.Invoke();
            };
        }
    }

    public IReadOnlyList<DraftField> Fields { get; }
    public Dictionary<string, DraftField> Map { get; }
    public event Action? Changed;

    public string ListLabel
    {
        get
        {
            var name = Map["name"].Text.Trim();
            var id = Map["id"].Text.Trim();
            if (name.Length == 0 && id.Length == 0)
                return "(new system)";
            if (name.Length == 0)
                return id;
            if (id.Length == 0)
                return name;
            return name + " · " + id;
        }
    }

    public void RaiseLabel() => Raise(nameof(ListLabel));
}

public sealed class OverrideDraft : Notify
{
    private string _risk = "";
    private string _system = "";
    private string _inherentLikelihood = "";
    private string _inherentImpact = "";
    private string _residualLikelihood = "";
    private string _residualImpact = "";
    private string _decision = "";
    private string _reason = "";
    private string _reviewer = "";
    private string _date = "";
    private string _engineText = "Run to see the engine score.";

    public event Action? Changed;

    public string Risk { get => _risk; set => Edit(ref _risk, value, nameof(Risk)); }
    public string System { get => _system; set => Edit(ref _system, value, nameof(System)); }
    public string InherentLikelihood { get => _inherentLikelihood; set => Edit(ref _inherentLikelihood, value, nameof(InherentLikelihood)); }
    public string InherentImpact { get => _inherentImpact; set => Edit(ref _inherentImpact, value, nameof(InherentImpact)); }
    public string ResidualLikelihood { get => _residualLikelihood; set => Edit(ref _residualLikelihood, value, nameof(ResidualLikelihood)); }
    public string ResidualImpact { get => _residualImpact; set => Edit(ref _residualImpact, value, nameof(ResidualImpact)); }
    public string Decision { get => _decision; set => Edit(ref _decision, value, nameof(Decision)); }
    public string Reason { get => _reason; set => Edit(ref _reason, value, nameof(Reason)); }
    public string Reviewer { get => _reviewer; set => Edit(ref _reviewer, value, nameof(Reviewer)); }
    public string Date { get => _date; set => Edit(ref _date, value, nameof(Date)); }
    public string EngineText { get => _engineText; set => Set(ref _engineText, value); }

    public void SetEngine(string text) => EngineText = text;

    private void Edit(ref string field, string value, string name)
    {
        if (!Set(ref field, value, name))
            return;
        Changed?.Invoke();
    }
}

public sealed class CompanyDraft
{
    private CompanyDraft(IReadOnlyList<DraftField> fields, IReadOnlyList<RoleDraft> roles)
    {
        Fields = fields;
        Map = fields.ToDictionary(field => field.Spec.Key, StringComparer.Ordinal);
        Roles = new ObservableCollection<RoleDraft>(roles);
        Systems = [];
        Overrides = [];
        ExplicitStatus = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public IReadOnlyList<DraftField> Fields { get; }
    public Dictionary<string, DraftField> Map { get; }
    public ObservableCollection<RoleDraft> Roles { get; }
    public ObservableCollection<SystemDraft> Systems { get; }
    public ObservableCollection<OverrideDraft> Overrides { get; }
    public Dictionary<string, string> ExplicitStatus { get; }
    public string DefaultStatus { get; set; } = "none";

    public void SetDefault(string status)
    {
        if (string.Equals(DefaultStatus, status, StringComparison.Ordinal))
            return;
        DefaultStatus = status;
        if (!Mute)
            Changed?.Invoke();
    }
    public event Action? Changed;
    public bool Mute { get; set; }

    public static CompanyDraft Load(Company company, ContentPack? pack)
    {
        var draft = new CompanyDraft(Make(FieldCatalog.Company, pack), MakeRoles(company, pack));
        draft.Mute = true;
        FillCompany(draft, company);
        foreach (var system in company.AiSystems)
            draft.Systems.Add(LoadSystem(system, pack));
        draft.DefaultStatus = company.Controls.Default ?? "";
        foreach (var pair in company.Controls.Status)
            draft.ExplicitStatus[pair.Key] = pair.Value;
        foreach (var item in company.RiskOverrides)
            draft.Overrides.Add(LoadOverride(item));
        draft.Wire();
        draft.Mute = false;
        return draft;
    }

    public static SystemDraft BlankSystem(ContentPack? pack, string id)
    {
        var draft = new SystemDraft(Make(FieldCatalog.System, pack));
        draft.Map["id"].Mute(() => draft.Map["id"].Text = id);
        return draft;
    }

    public bool TryToCompany(out Company company, out IReadOnlyList<string> errors)
    {
        var messages = new List<string>();
        var roles = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var role in Roles)
        {
            if (!string.IsNullOrWhiteSpace(role.Person))
                roles[role.Key] = role.Person.Trim();
        }

        ProfileData? data = null;
        if (Map.ContainsKey("data.personal_data"))
        {
            data = new ProfileData
            {
                PersonalData = Map["data.personal_data"].OptionalBool(),
                SpecialCategory = Map["data.special_category"].OptionalBool(),
                Children = Map["data.children"].OptionalBool(),
                DataSubjectsIn = Map["data.data_subjects_in"].OptionalList(),
                ConsumerRecordsCount = Map["data.consumer_records_count"].OptionalLong(messages)
            };
        }

        var profile = new CompanyProfile
        {
            HqCountry = Map["hq_country"].OptionalText(),
            Employees = Map["employees"].OptionalLong(messages),
            AnnualTurnoverEur = Map["annual_turnover_eur"].OptionalLong(messages),
            BalanceSheetEur = Map["balance_sheet_eur"].OptionalLong(messages),
            Sectors = Map["sectors"].OptionalList(),
            Markets = Map["markets"].OptionalList(),
            Establishments = Map["establishments"].CommaList(),
            PublicBody = Map["public_body"].OptionalBool(),
            ProvidesPublicService = Map["provides_public_service"].OptionalBool(),
            FinancialEntityType = Map["financial_entity_type"].OptionalText(),
            Data = data,
            RiskAppetite = Map["risk_appetite"].OptionalText(),
            VoluntaryFrameworks = Map["voluntary_frameworks"].OptionalList(),
            Roles = roles
        };

        var systems = new List<AiSystem>();
        foreach (var system in Systems)
            systems.Add(ToSystem(system, messages));

        var overrides = new List<RiskOverride>();
        foreach (var item in Overrides)
            overrides.Add(ToOverride(item, messages));

        company = new Company
        {
            Id = IdText.Normalize(Map["id"].Text, Map["name"].Text),
            Name = Map["name"].Text.Trim(),
            Fictional = Map["fictional"].OptionalBool(),
            AsOf = Map["as_of"].OptionalDate(messages),
            Profile = profile,
            AiSystems = systems,
            Controls = new CompanyControls
            {
                Default = string.IsNullOrWhiteSpace(DefaultStatus) ? null : DefaultStatus,
                Status = ExplicitStatus.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
            },
            RiskOverrides = overrides
        };
        if (company.Id.Length == 0)
            messages.Add("id is required.");
        if (company.Name.Length == 0)
            messages.Add("name is required.");
        errors = messages;
        return messages.Count == 0;
    }

    public string Effective(string controlId) =>
        ExplicitStatus.TryGetValue(controlId, out var value) ? value : DefaultStatus;

    public void SetStatus(string controlId, string status)
    {
        if (string.Equals(status, DefaultStatus, StringComparison.Ordinal))
            ExplicitStatus.Remove(controlId);
        else
            ExplicitStatus[controlId] = status;
        if (!Mute)
            Changed?.Invoke();
    }

    public void SetDomain(IEnumerable<string> ids, string status)
    {
        Mute = true;
        foreach (var id in ids)
            SetStatus(id, status);
        Mute = false;
        Changed?.Invoke();
    }

    private void Wire()
    {
        foreach (var field in Fields)
            field.Changed += Bubble;
        foreach (var role in Roles)
            role.Changed += Bubble;
        foreach (var system in Systems)
            system.Changed += Bubble;
        foreach (var item in Overrides)
            item.Changed += Bubble;
    }

    public void Watch(SystemDraft system) => system.Changed += Bubble;

    public void Watch(OverrideDraft item) => item.Changed += Bubble;

    private void Bubble()
    {
        if (!Mute)
            Changed?.Invoke();
    }

    private static void FillCompany(CompanyDraft draft, Company company)
    {
        SetText(draft.Map["id"], company.Id);
        SetText(draft.Map["name"], company.Name);
        SetTri(draft.Map["fictional"], company.Fictional);
        SetDate(draft.Map["as_of"], company.AsOf);
        SetText(draft.Map["hq_country"], company.Profile.HqCountry);
        SetLong(draft.Map["employees"], company.Profile.Employees);
        SetLong(draft.Map["annual_turnover_eur"], company.Profile.AnnualTurnoverEur);
        SetLong(draft.Map["balance_sheet_eur"], company.Profile.BalanceSheetEur);
        SetMulti(draft.Map["sectors"], company.Profile.Sectors);
        SetMulti(draft.Map["markets"], company.Profile.Markets);
        SetComma(draft.Map["establishments"], company.Profile.Establishments);
        SetTri(draft.Map["public_body"], company.Profile.PublicBody);
        SetTri(draft.Map["provides_public_service"], company.Profile.ProvidesPublicService);
        SetChoice(draft.Map["financial_entity_type"], company.Profile.FinancialEntityType);
        SetTri(draft.Map["data.personal_data"], company.Profile.Data?.PersonalData);
        SetTri(draft.Map["data.special_category"], company.Profile.Data?.SpecialCategory);
        SetTri(draft.Map["data.children"], company.Profile.Data?.Children);
        SetMulti(draft.Map["data.data_subjects_in"], company.Profile.Data?.DataSubjectsIn);
        SetLong(draft.Map["data.consumer_records_count"], company.Profile.Data?.ConsumerRecordsCount);
        SetChoice(draft.Map["risk_appetite"], company.Profile.RiskAppetite);
        SetMulti(draft.Map["voluntary_frameworks"], company.Profile.VoluntaryFrameworks);
        foreach (var role in draft.Roles)
        {
            if (company.Profile.Roles.TryGetValue(role.Key, out var person))
                role.Person = person;
        }
    }

    private static SystemDraft LoadSystem(AiSystem system, ContentPack? pack)
    {
        var draft = new SystemDraft(Make(FieldCatalog.System, pack));
        SetText(draft.Map["id"], system.Id);
        SetText(draft.Map["name"], system.Name);
        SetText(draft.Map["description"], system.Description);
        SetChoice(draft.Map["status"], system.Status);
        SetChoice(draft.Map["role"], system.Role);
        SetChoice(draft.Map["origin"], system.Origin);
        SetText(draft.Map["vendor"], system.Vendor);
        SetMulti(draft.Map["placed_on_market_in"], system.PlacedOnMarketIn);
        SetMulti(draft.Map["output_used_in"], system.OutputUsedIn);
        SetChoice(draft.Map["annex_i_product"], system.AnnexIProduct);
        SetTri(draft.Map["third_party_conformity"], system.ThirdPartyConformity);
        SetMulti(draft.Map["annex_iii"], system.AnnexIii);
        SetTri(draft.Map["art6_3_derogation_claimed"], system.Art63DerogationClaimed);
        SetTri(draft.Map["profiling"], system.Profiling);
        SetTri(draft.Map["interacts_with_natural_persons"], system.InteractsWithNaturalPersons);
        SetTri(draft.Map["generates_synthetic_content"], system.GeneratesSyntheticContent);
        SetTri(draft.Map["deepfake"], system.Deepfake);
        SetTri(draft.Map["emotion_recognition"], system.EmotionRecognition);
        SetChoice(draft.Map["biometric"], system.Biometric);
        SetMulti(draft.Map["context"], system.Context);
        SetTri(draft.Map["gpai_model_provider"], system.GpaiModelProvider);
        SetTri(draft.Map["gpai_systemic_risk"], system.GpaiSystemicRisk);
        SetTri(draft.Map["open_source_licence"], system.OpenSourceLicence);
        SetMulti(draft.Map["affected_persons"], system.AffectedPersons);
        SetChoice(draft.Map["decision_impact"], system.DecisionImpact);
        SetChoice(draft.Map["human_oversight"], system.HumanOversight);
        SetTri(draft.Map["personal_data"], system.PersonalData);
        SetTri(draft.Map["special_category"], system.SpecialCategory);
        SetTri(draft.Map["children"], system.Children);
        SetMulti(draft.Map["art5_flags"], system.Art5Flags);
        SetTri(draft.Map["military_defence_or_national_security"], system.MilitaryDefenceOrNationalSecurity);
        SetTri(draft.Map["scientific_research_only"], system.ScientificResearchOnly);
        SetTri(draft.Map["personal_non_professional"], system.PersonalNonProfessional);
        SetTri(draft.Map["safety_component"], system.SafetyComponent);
        SetTri(draft.Map["ai_is_the_product"], system.AiIsTheProduct);
        SetTri(draft.Map["substantial_modification"], system.SubstantialModification);
        SetTri(draft.Map["intended_purpose_changed"], system.IntendedPurposeChanged);
        SetTri(draft.Map["rebranded"], system.Rebranded);
        SetTri(draft.Map["emotion_medical_or_safety"], system.EmotionMedicalOrSafety);
        return draft;
    }

    private static AiSystem ToSystem(SystemDraft draft, List<string> errors)
    {
        var map = draft.Map;
        return new AiSystem
        {
            Id = IdText.Normalize(map["id"].Text, map["name"].Text),
            Name = map["name"].Text.Trim(),
            Description = map["description"].OptionalText(),
            Status = map["status"].OptionalText(),
            Role = map["role"].OptionalText(),
            Origin = map["origin"].OptionalText(),
            Vendor = map["vendor"].OptionalText(),
            PlacedOnMarketIn = map["placed_on_market_in"].OptionalList(),
            OutputUsedIn = map["output_used_in"].OptionalList(),
            AnnexIProduct = map["annex_i_product"].OptionalText(),
            ThirdPartyConformity = map["third_party_conformity"].OptionalBool(),
            AnnexIii = map["annex_iii"].OptionalList(),
            Art63DerogationClaimed = map["art6_3_derogation_claimed"].OptionalBool(),
            Profiling = map["profiling"].OptionalBool(),
            InteractsWithNaturalPersons = map["interacts_with_natural_persons"].OptionalBool(),
            GeneratesSyntheticContent = map["generates_synthetic_content"].OptionalBool(),
            Deepfake = map["deepfake"].OptionalBool(),
            EmotionRecognition = map["emotion_recognition"].OptionalBool(),
            Biometric = map["biometric"].OptionalText(),
            Context = map["context"].OptionalList(),
            GpaiModelProvider = map["gpai_model_provider"].OptionalBool(),
            GpaiSystemicRisk = map["gpai_systemic_risk"].OptionalBool(),
            OpenSourceLicence = map["open_source_licence"].OptionalBool(),
            AffectedPersons = map["affected_persons"].OptionalList(),
            DecisionImpact = map["decision_impact"].OptionalText(),
            HumanOversight = map["human_oversight"].OptionalText(),
            PersonalData = map["personal_data"].OptionalBool(),
            SpecialCategory = map["special_category"].OptionalBool(),
            Children = map["children"].OptionalBool(),
            Art5Flags = map["art5_flags"].OptionalList(),
            MilitaryDefenceOrNationalSecurity = map["military_defence_or_national_security"].OptionalBool(),
            ScientificResearchOnly = map["scientific_research_only"].OptionalBool(),
            PersonalNonProfessional = map["personal_non_professional"].OptionalBool(),
            SafetyComponent = map["safety_component"].OptionalBool(),
            AiIsTheProduct = map["ai_is_the_product"].OptionalBool(),
            SubstantialModification = map["substantial_modification"].OptionalBool(),
            IntendedPurposeChanged = map["intended_purpose_changed"].OptionalBool(),
            Rebranded = map["rebranded"].OptionalBool(),
            EmotionMedicalOrSafety = map["emotion_medical_or_safety"].OptionalBool()
        };
    }

    private static OverrideDraft LoadOverride(RiskOverride item)
    {
        return new OverrideDraft
        {
            Risk = item.Risk,
            System = item.System ?? "",
            InherentLikelihood = item.Inherent?.Likelihood?.ToString(CultureInfo.InvariantCulture) ?? "",
            InherentImpact = item.Inherent?.Impact?.ToString(CultureInfo.InvariantCulture) ?? "",
            ResidualLikelihood = item.Residual?.Likelihood?.ToString(CultureInfo.InvariantCulture) ?? "",
            ResidualImpact = item.Residual?.Impact?.ToString(CultureInfo.InvariantCulture) ?? "",
            Decision = item.Decision ?? "",
            Reason = item.Reason ?? "",
            Reviewer = item.Reviewer ?? "",
            Date = item.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""
        };
    }

    private static RiskOverride ToOverride(OverrideDraft item, List<string> errors)
    {
        return new RiskOverride
        {
            Risk = item.Risk.Trim(),
            System = string.IsNullOrWhiteSpace(item.System) ? null : item.System.Trim(),
            Inherent = Pair(item.InherentLikelihood, item.InherentImpact, "Inherent", errors),
            Residual = Pair(item.ResidualLikelihood, item.ResidualImpact, "Residual", errors),
            Decision = string.IsNullOrWhiteSpace(item.Decision) ? null : item.Decision.Trim(),
            Reason = string.IsNullOrWhiteSpace(item.Reason) ? null : item.Reason.Trim(),
            Reviewer = string.IsNullOrWhiteSpace(item.Reviewer) ? null : item.Reviewer.Trim(),
            Date = ParseDate(item.Date, errors)
        };
    }

    private static ScorePair? Pair(string likelihood, string impact, string label, List<string> errors)
    {
        var left = Score(likelihood, label + " likelihood", errors);
        var right = Score(impact, label + " impact", errors);
        if (left is null && right is null && string.IsNullOrWhiteSpace(likelihood) && string.IsNullOrWhiteSpace(impact))
            return null;
        if (errors.Count > 0 && (left is null && likelihood.Trim().Length > 0 || right is null && impact.Trim().Length > 0))
            return new ScorePair { Likelihood = left, Impact = right };
        return new ScorePair { Likelihood = left, Impact = right };
    }

    private static int? Score(string text, string label, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        if (int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            return value;
        errors.Add(label + " must be an integer from 1 to 5.");
        return null;
    }

    private static DateOnly? ParseDate(string text, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        if (IsoDate.TryParse(text.Trim(), out var date))
            return date;
        errors.Add("Override date must be YYYY-MM-DD.");
        return null;
    }

    private static List<DraftField> Make(IReadOnlyList<FieldSpec> specs, ContentPack? pack)
    {
        var fields = new List<DraftField>();
        foreach (var spec in specs)
        {
            var field = new DraftField(spec);
            if (spec.Kind is FieldKind.Multi && spec.Vocab is not null)
            {
                foreach (var value in Vocab(pack, spec.Vocab))
                    field.Options.Add(new OptionToggle(value, field));
            }

            if (spec.Kind is FieldKind.Choice && spec.Vocab is not null)
                field.Choices.AddRange(Vocab(pack, spec.Vocab));
            fields.Add(field);
        }

        return fields;
    }

    private static List<RoleDraft> MakeRoles(Company company, ContentPack? pack)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        if (pack?.Vocab.Sets.TryGetValue("roles", out var vocab) == true)
        {
            foreach (var key in vocab)
                keys.Add(key);
        }

        foreach (var key in company.Profile.Roles.Keys)
            keys.Add(key);
        return keys.Select(key => new RoleDraft(key)).ToList();
    }

    private static IReadOnlyList<string> Vocab(ContentPack? pack, string name)
    {
        if (pack is not null && pack.Vocab.Sets.TryGetValue(name, out var values))
            return values;
        return [];
    }

    private static void SetText(DraftField field, string? value) => field.Mute(() => field.Text = value ?? "");

    private static void SetLong(DraftField field, long? value) =>
        field.Mute(() => field.Text = value?.ToString(CultureInfo.InvariantCulture) ?? "");

    private static void SetDate(DraftField field, DateOnly? value) =>
        field.Mute(() => field.Text = value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "");

    private static void SetTri(DraftField field, bool? value) =>
        field.Mute(() => field.Text = value switch { true => "true", false => "false", _ => "" });

    private static void SetChoice(DraftField field, string? value)
    {
        field.Mute(() =>
        {
            field.Text = value ?? "";
            if (!string.IsNullOrEmpty(value) && !field.Choices.Contains(value, StringComparer.Ordinal))
                field.Choices.Add(value);
        });
    }

    private static void SetMulti(DraftField field, IReadOnlyList<string>? values)
    {
        field.Mute(() =>
        {
            field.Unknown = values is null;
            if (values is null)
                return;
            var known = field.Options.Select(option => option.Value).ToHashSet(StringComparer.Ordinal);
            foreach (var value in values)
            {
                if (known.Add(value))
                    field.Options.Add(new OptionToggle(value, field));
            }

            foreach (var option in field.Options)
            {
                if (values.Contains(option.Value, StringComparer.Ordinal))
                    option.IsOn = true;
            }
        });
    }

    private static void SetComma(DraftField field, IReadOnlyList<string>? values)
    {
        field.Mute(() =>
        {
            field.Unknown = values is null;
            field.Text = values is null ? "" : string.Join(", ", values);
        });
    }
}

public static class FieldCatalog
{
    public static IReadOnlyList<FieldSpec> Company { get; } =
    [
        new("id", "Id", "Organisation", FieldKind.Text, null, "org.id", "Short id such as calisi-hotel. Capitals and spaces are converted when you save."),
        new("name", "Name", "Organisation", FieldKind.Text, null, "org.name", "Company name used in policy text."),
        new("fictional", "Fictional", "Organisation", FieldKind.Tri, null, "org.fictional", "True when the company file describes a fictional organisation."),
        new("as_of", "As-of date on the file", "Organisation", FieldKind.Date, null, "org.as_of", "Date written on the company file."),
        new("hq_country", "Headquarters country", "Organisation", FieldKind.Text, null, "org.hq_country", "Two-letter country code of the headquarters."),
        new("employees", "Employees", "Organisation", FieldKind.Number, null, "org.employees", "Headcount of the organisation."),
        new("annual_turnover_eur", "Annual turnover (EUR)", "Organisation", FieldKind.Number, null, "org.annual_turnover_eur", "Annual turnover in euros."),
        new("balance_sheet_eur", "Balance sheet (EUR)", "Organisation", FieldKind.Number, null, "org.balance_sheet_eur", "Balance-sheet total in euros."),
        new("sectors", "Sectors", "Organisation", FieldKind.Multi, "sectors", "org.sectors", "Sectors the organisation operates in."),
        new("markets", "Markets", "Organisation", FieldKind.Multi, "markets", "org.markets", "Markets where products or services are offered."),
        new("establishments", "Establishments", "Organisation", FieldKind.Comma, null, "org.establishments", "Two-letter country codes, separated by commas."),
        new("public_body", "Public body", "Organisation", FieldKind.Tri, null, "org.public_body", "Whether the organisation is a public body."),
        new("provides_public_service", "Provides a public service", "Organisation", FieldKind.Tri, null, "org.provides_public_service", "Whether the organisation provides a public service."),
        new("financial_entity_type", "Financial entity", "Organisation", FieldKind.Choice, "financial_entity_type", "org.financial_entity_type", "Kind of financial entity, or none."),
        new("data.personal_data", "Personal data", "Data", FieldKind.Tri, null, "org.data.personal_data", "Whether the organisation processes personal data."),
        new("data.special_category", "Special-category data", "Data", FieldKind.Tri, null, "org.data.special_category", "Whether the organisation processes special-category personal data."),
        new("data.children", "Children's data", "Data", FieldKind.Tri, null, "org.data.children", "Whether the organisation processes children's data."),
        new("data.data_subjects_in", "Data subjects in", "Data", FieldKind.Multi, "markets", "org.data.data_subjects_in", "Where the data subjects are."),
        new("data.consumer_records_count", "Consumer records", "Data", FieldKind.Number, null, "org.data.consumer_records_count", "Count of consumer records."),
        new("risk_appetite", "Risk appetite", "Risk", FieldKind.Choice, "risk_appetite", "org.risk_appetite", "Appetite used when scoring risks."),
        new("voluntary_frameworks", "Voluntary frameworks", "Frameworks", FieldKind.Multi, "voluntary_frameworks", "org.voluntary_frameworks", "Standards and frameworks the company chooses to follow.")
    ];

    public static IReadOnlyList<FieldSpec> System { get; } =
    [
        new("id", "Id", "Basics", FieldKind.Text, null, "system.id", "Short id such as booking-bot. Capitals and spaces are converted when you save."),
        new("name", "Name", "Basics", FieldKind.Text, null, "system.name", "System name."),
        new("description", "Purpose", "Basics", FieldKind.Multiline, null, "system.description", "What the system does."),
        new("status", "Status", "Basics", FieldKind.Choice, "system_status", "system.status", "Lifecycle status."),
        new("role", "Role", "Basics", FieldKind.Choice, "ai_role", "system.role", "Role under the EU AI Act."),
        new("origin", "Origin", "Basics", FieldKind.Choice, "system_origin", "system.origin", "Where the system comes from."),
        new("vendor", "Vendor", "Basics", FieldKind.Text, null, "system.vendor", "Vendor name, or leave empty when there is none."),
        new("placed_on_market_in", "Placed on the market in", "EU AI Act facts", FieldKind.Multi, "markets", "system.placed_on_market_in", "Markets where the system is placed."),
        new("output_used_in", "Output used in", "EU AI Act facts", FieldKind.Multi, "markets", "system.output_used_in", "Markets where the output is used."),
        new("annex_i_product", "Annex I product", "EU AI Act facts", FieldKind.Choice, "annex_i_product", "system.annex_i_product", "Product type under Annex I, or none. Machinery is Annex I Section B, not a Section A high-risk product."),
        new("third_party_conformity", "Third-party conformity", "EU AI Act facts", FieldKind.Tri, null, "system.third_party_conformity", "Whether a third party assessed conformity."),
        new("annex_iii", "Annex III", "EU AI Act facts", FieldKind.Multi, "annex_iii", "system.annex_iii", "Annex III areas, if any."),
        new("art6_3_derogation_claimed", "Art. 6(3) derogation claimed", "EU AI Act facts", FieldKind.Tri, null, "system.art6_3_derogation_claimed", "Whether an Article 6(3) derogation is claimed."),
        new("profiling", "Profiling", "EU AI Act facts", FieldKind.Tri, null, "system.profiling", "Whether the system profiles people."),
        new("interacts_with_natural_persons", "Interacts with people", "EU AI Act facts", FieldKind.Tri, null, "system.interacts_with_natural_persons", "Whether people interact with the system."),
        new("generates_synthetic_content", "Generates synthetic content", "EU AI Act facts", FieldKind.Tri, null, "system.generates_synthetic_content", "Whether the system generates synthetic content."),
        new("deepfake", "Deepfake", "EU AI Act facts", FieldKind.Tri, null, "system.deepfake", "Whether the system makes deepfakes."),
        new("emotion_recognition", "Emotion recognition", "EU AI Act facts", FieldKind.Tri, null, "system.emotion_recognition", "Whether the system recognises emotion."),
        new("biometric", "Biometric", "EU AI Act facts", FieldKind.Choice, "biometric", "system.biometric", "Biometric use, or none."),
        new("context", "Context", "EU AI Act facts", FieldKind.Multi, "context", "system.context", "Where the system is used."),
        new("gpai_model_provider", "GPAI model provider", "EU AI Act facts", FieldKind.Tri, null, "system.gpai_model_provider", "Whether the company provides a general-purpose AI model."),
        new("gpai_systemic_risk", "GPAI systemic risk", "EU AI Act facts", FieldKind.Tri, null, "system.gpai_systemic_risk", "Whether a general-purpose model is treated as systemic risk."),
        new("open_source_licence", "Open-source licence", "EU AI Act facts", FieldKind.Tri, null, "system.open_source_licence", "Whether an open-source licence applies."),
        new("art5_flags", "Article 5 flags", "EU AI Act facts", FieldKind.Multi, "prohibited_practice", "system.art5_flags", "Prohibited-practice flags, if any."),
        new("military_defence_or_national_security", "Military, defence, or national security", "EU AI Act facts", FieldKind.Tri, null, "system.military_defence_or_national_security", "Whether the use is military, defence, or national security."),
        new("scientific_research_only", "Scientific research only", "EU AI Act facts", FieldKind.Tri, null, "system.scientific_research_only", "Whether the system is only for scientific research."),
        new("personal_non_professional", "Personal, non-professional", "EU AI Act facts", FieldKind.Tri, null, "system.personal_non_professional", "Whether the use is personal and non-professional."),
        new("safety_component", "Safety component", "EU AI Act facts", FieldKind.Tri, null, "system.safety_component", "Whether the system is a safety component."),
        new("ai_is_the_product", "AI is the product", "EU AI Act facts", FieldKind.Tri, null, "system.ai_is_the_product", "Whether the AI system itself is the product."),
        new("substantial_modification", "Substantial modification", "EU AI Act facts", FieldKind.Tri, null, "system.substantial_modification", "Whether the system was substantially modified."),
        new("intended_purpose_changed", "Intended purpose changed", "EU AI Act facts", FieldKind.Tri, null, "system.intended_purpose_changed", "Whether the intended purpose changed."),
        new("rebranded", "Rebranded", "EU AI Act facts", FieldKind.Tri, null, "system.rebranded", "Whether the system was rebranded."),
        new("emotion_medical_or_safety", "Emotion recognition for medical or safety use", "EU AI Act facts", FieldKind.Tri, null, "system.emotion_medical_or_safety", "Whether emotion recognition is for a medical or safety use."),
        new("affected_persons", "Affected persons", "Data", FieldKind.Multi, "affected_persons", "system.affected_persons", "Who is affected."),
        new("personal_data", "Personal data", "Data", FieldKind.Tri, null, "system.personal_data", "Whether this system processes personal data."),
        new("special_category", "Special-category data", "Data", FieldKind.Tri, null, "system.special_category", "Whether this system processes special-category data."),
        new("children", "Children's data", "Data", FieldKind.Tri, null, "system.children", "Whether this system processes children's data."),
        new("decision_impact", "Decision impact", "Oversight", FieldKind.Choice, "decision_impact", "system.decision_impact", "How serious the decision is."),
        new("human_oversight", "Human oversight", "Oversight", FieldKind.Choice, "human_oversight", "system.human_oversight", "How a person oversees the system.")
    ];

    public static string Help(ContentPack? pack, FieldSpec spec)
    {
        var fact = pack?.Facts.Find(spec.FactPath);
        if (fact is not null && fact.Description.Length > 0)
            return fact.Description;
        return spec.Fallback;
    }
}

/// <summary>Turns a typed id (or the name, when the id is empty) into the lowercase-dash form the validator expects.</summary>
public static class IdText
{
    public static string Normalize(string id, string name)
    {
        var source = string.IsNullOrWhiteSpace(id) ? name : id;
        var slug = System.Text.RegularExpressions.Regex.Replace(source.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        return slug;
    }
}
