using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Peritum.Policy.App.ViewModels;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.App.Views;

public partial class QuestionsView : UserControl
{
    private const string SeedHelp =
        "A new tool starts as a bought tool you plan to use, in the same places as your customers. Personal data starts from your earlier answer. Unusual uses start as No. Use Expert mode to change one of those.";

    private static readonly string[] BoolSeeds =
    [
        "third_party_conformity", "art6_3_derogation_claimed", "profiling", "interacts_with_natural_persons",
        "generates_synthetic_content", "deepfake", "emotion_recognition", "gpai_model_provider", "gpai_systemic_risk",
        "open_source_licence", "personal_data", "special_category", "children", "military_defence_or_national_security",
        "scientific_research_only", "personal_non_professional", "safety_component", "ai_is_the_product",
        "substantial_modification", "intended_purpose_changed", "rebranded", "emotion_medical_or_safety"
    ];

    private static readonly string[] RoleOrder = ["executive_owner", "ai_governance_lead", "dpo", "ciso"];

    private MainViewModel? _model;
    private CompanyDraft? _draft;
    private List<WizardStep> _steps = [];
    private int _index;
    private bool _adding;
    private bool _rendering;
    private string _sitesBaseline = "";
    private string _previousName = "";
    private string? _seededId;

    public QuestionsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
                Render();
        };
        Loaded += (_, _) => Hook();
    }

    private void Hook()
    {
        if (_model is not null)
            _model.PropertyChanged -= OnModel;
        _model = DataContext as MainViewModel;
        if (_model is null)
            return;
        _model.PropertyChanged += OnModel;
        Watch(_model.Draft);
    }

    private void OnModel(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Draft))
            Watch(_model?.Draft);
    }

    private void Watch(CompanyDraft? draft)
    {
        if (_draft is not null)
            _draft.Systems.CollectionChanged -= OnSystems;
        _draft = draft;
        _index = 0;
        _seededId = null;
        _steps = Build(draft);
        if (_draft is not null)
            _draft.Systems.CollectionChanged += OnSystems;
        if (IsVisible)
            Render();
    }

    private void OnSystems(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_draft is null)
            return;
        var current = _index >= 0 && _index < _steps.Count ? _steps[_index] : null;
        if (_adding && e.Action == NotifyCollectionChangedAction.Add && _draft.Systems.Count > 0)
            SeedNewTool(_draft, _draft.Systems[^1]);
        _steps = Build(_draft);
        if (_adding && _draft.Systems.Count > 0)
            _index = Find("tool-basics", _draft.Systems.Count - 1);
        else if (current is not null)
            _index = Find(current.Key, current.SystemIndex);
        else if (_index >= _steps.Count)
            _index = Math.Max(0, _steps.Count - 1);
        if (IsVisible)
            Render();
    }

    private void OnBack(object sender, RoutedEventArgs e)
    {
        if (_index <= 0)
            return;
        _index--;
        Note.Text = "";
        Render();
    }

    private void OnNext(object sender, RoutedEventArgs e)
    {
        if (_index >= _steps.Count - 1)
            return;
        _index++;
        Note.Text = "";
        Render();
    }

    private void OnSaveLater(object sender, RoutedEventArgs e)
    {
        if (_model is null)
            return;
        Note.Text = _model.SaveProgress()
            ? "Saved. You can close this and continue later."
            : _model.ValidationBanner;
    }

    private void OnCreatePack(object sender, RoutedEventArgs e)
    {
        if (_model is null)
            return;
        if (!_model.Save())
        {
            Note.Text = _model.ValidationBanner.Length > 0
                ? _model.ValidationBanner
                : "Fix the answers before creating the pack.";
            return;
        }

        if (_model.RunBlockReason.Length > 0)
        {
            Note.Text = _model.RunBlockReason;
            return;
        }

        _model.Run();
        Note.Text = _model.RunSummary;
    }

    private void Render()
    {
        if (!IsVisible || _rendering)
            return;
        _rendering = true;
        try
        {
            Body.Children.Clear();
            if (_model is null || _draft is null)
            {
                Body.Children.Add(Message("Open a company to answer the questions."));
                Bar.Visibility = Visibility.Collapsed;
                return;
            }

            if (_steps.Count == 0)
                _steps = Build(_draft);
            if (_index >= _steps.Count)
                _index = Math.Max(0, _steps.Count - 1);
            Bar.Visibility = Visibility.Visible;
            var step = _steps[_index];
            var progress = new TextBlock
            {
                Text = "Question " + (_index + 1).ToString(CultureInfo.InvariantCulture) + " of " + _steps.Count.ToString(CultureInfo.InvariantCulture),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 6)
            };
            progress.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            AutomationProperties.SetAutomationId(progress, "WizardProgress");
            Body.Children.Add(progress);
            var bar = new ProgressBar
            {
                Height = 8,
                Minimum = 0,
                Maximum = _steps.Count,
                Value = _index + 1,
                Margin = new Thickness(0, 0, 0, 12)
            };
            bar.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "Accent");
            Body.Children.Add(bar);

            var title = new TextBlock
            {
                Text = Title(step),
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4)
            };
            AutomationProperties.SetAutomationId(title, "WizardQuestion");
            Body.Children.Add(title);
            Body.Children.Add(Help(HelpFor(step.Key)));
            if (step.SystemIndex is int toolIndex)
            {
                var which = new TextBlock
                {
                    Text = "Tool " + (toolIndex + 1).ToString(CultureInfo.InvariantCulture) + " of " + _draft.Systems.Count.ToString(CultureInfo.InvariantCulture),
                    FontSize = 12,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                which.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                AutomationProperties.SetAutomationId(which, "WizardToolLabel");
                Body.Children.Add(which);
            }

            switch (step.Key)
            {
                case "business":
                    FillBusiness();
                    break;
                case "markets":
                    FillMarkets();
                    break;
                case "size":
                    FillSize();
                    break;
                case "sector":
                    FillSector();
                    break;
                case "public":
                    FillPublic();
                    break;
                case "data":
                    FillData();
                    break;
                case "tool-intro":
                    Body.Children.Add(AddToolButton("Add a tool"));
                    break;
                case "tool-basics":
                    FillToolBasics(SystemAt(step));
                    break;
                case "tool-decisions":
                    FillToolDecisions(SystemAt(step));
                    break;
                case "tool-content":
                    FillToolContent(SystemAt(step));
                    break;
                case "tool-oversight":
                    FillToolOversight(SystemAt(step));
                    break;
                case "roles":
                    FillRoles();
                    break;
                case "controls":
                    FillControls();
                    break;
                case "appetite":
                    FillAppetite();
                    break;
                case "standards":
                    FillStandards();
                    break;
                case "summary":
                    FillSummary();
                    break;
            }

            var last = _index == _steps.Count - 1;
            BackButton.Visibility = _index == 0 ? Visibility.Collapsed : Visibility.Visible;
            NextButton.Visibility = last ? Visibility.Collapsed : Visibility.Visible;
            CreateButton.Visibility = last ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _rendering = false;
        }
    }

    private void FillBusiness()
    {
        var draft = _draft!;
        _previousName = draft.Map["name"].Text;
        Ask("Business name", FactHelp("name", system: false), FieldBox(draft.Map["name"], "Business name", "BusinessName", multiline: false, onText: SyncId));
        var country = FieldBox(draft.Map["hq_country"], "Country based in", "Country", multiline: false, onText: null);
        _sitesBaseline = draft.Map["hq_country"].Text.Trim();
        country.TextChanged += (_, _) => SyncSites();
        Ask("Country", FactHelp("hq_country", system: false), WithUnknown(draft.Map["hq_country"], country, "Country based in"));
        Ask("Other places you have a site", FactHelp("establishments", system: false), SitesInput(draft.Map["establishments"]));
    }

    private void FillMarkets()
    {
        var panel = new StackPanel();
        AddChecks(panel, _draft!.Map["markets"], "Customers", Chips.Pretty);
        Body.Children.Add(panel);
    }

    private void FillSize()
    {
        Ask("People who work for you", FactHelp("employees", system: false), Number(_draft!.Map["employees"], "Employees", "Employees"));
        Ask("Yearly turnover in euros", FactHelp("annual_turnover_eur", system: false), Number(_draft.Map["annual_turnover_eur"], "Yearly turnover", "Turnover"));
        Ask("Balance sheet in euros", FactHelp("balance_sheet_eur", system: false), Number(_draft.Map["balance_sheet_eur"], "Balance sheet", "BalanceSheet"));
    }

    private void FillSector()
    {
        var panel = new StackPanel();
        AddChecks(panel, _draft!.Map["sectors"], "Sector", Chips.Pretty);
        Body.Children.Add(panel);
        Ask("Are you a bank, insurer, payment firm, or investment firm?", FactHelp("financial_entity_type", system: false), Combo("Financial firm", _draft.Map["financial_entity_type"],
        [
            ("", "I don't know"),
            ("none", "No"),
            ("credit_institution", "A bank or credit firm"),
            ("payment", "A payment firm"),
            ("insurance", "An insurer"),
            ("investment", "An investment firm")
        ]));
    }

    private void FillPublic()
    {
        Ask("Public body", FactHelp("public_body", system: false), YesNo("Public body", _draft!.Map["public_body"]));
        Ask("Public service", FactHelp("provides_public_service", system: false), YesNo("Public service", _draft.Map["provides_public_service"]));
    }

    private void FillData()
    {
        Ask("Personal data", FactHelp("data.personal_data", system: false), YesNo("Personal data", _draft!.Map["data.personal_data"]));
        Ask("Health data or other sensitive data", FactHelp("data.special_category", system: false), YesNo("Sensitive data", _draft.Map["data.special_category"]));
        Ask("Children's data", FactHelp("data.children", system: false), YesNo("Children's data", _draft.Map["data.children"]));
        var places = new StackPanel();
        AddChecks(places, _draft.Map["data.data_subjects_in"], "Data subjects", Chips.Pretty);
        Ask("Where are the people whose data you hold?", FactHelp("data.data_subjects_in", system: false), places);
        Ask("Roughly how many consumer records?", FactHelp("data.consumer_records_count", system: false), Number(_draft.Map["data.consumer_records_count"], "Consumer records", "ConsumerRecords"));
    }

    private void FillToolBasics(SystemDraft system)
    {
        Ask("Name", FactHelp("name", system: true), FieldBox(system.Map["name"], "Tool name", "ToolName", multiline: false, onText: null));
        Ask("What it is for", FactHelp("description", system: true), FieldBox(system.Map["description"], "What it is for", "ToolPurpose", multiline: true, onText: null));
        Ask("Bought or built in-house", FactHelp("origin", system: true), Combo("Bought or built", system.Map["origin"],
        [
            ("", "I don't know"),
            ("vendor", "Bought"),
            ("in_house", "Built in-house"),
            ("vendor_finetuned", "Bought and adapted"),
            ("open_source", "Open source")
        ]));
        Ask("Using it now, or planning to?", FactHelp("status", system: true), Combo("Use or plan", system.Map["status"],
        [
            ("", "I don't know"),
            ("production", "In use"),
            ("planned", "Planned"),
            ("pilot", "Trying it out"),
            ("retired", "No longer used")
        ]));
        Ask("Are you using someone else's tool, or offering your own?", FactHelp("role", system: true), Combo("Your part", system.Map["role"],
        [
            ("", "I don't know"),
            ("deployer", "We use it"),
            ("provider", "We built it and offer it"),
            ("importer", "We import it"),
            ("distributor", "We distribute it"),
            ("product_manufacturer", "We put it in a product we make")
        ]));
        Ask("Supplier name, if you bought it", FactHelp("vendor", system: true), FieldBox(system.Map["vendor"], "Supplier", "Supplier", multiline: false, onText: null));
        if (string.Equals(system.Map["id"].Text, _seededId, StringComparison.Ordinal))
            Body.Children.Add(Help(SeedHelp));
        Body.Children.Add(AddToolButton("Add another tool"));
    }

    private void FillToolDecisions(SystemDraft system)
    {
        var areas = new StackPanel();
        AddChecks(areas, system.Map["annex_iii"], "Decisions", AnnexLabel);
        Ask("Tick any area that fits. Leave them off if none do.", FactHelp("annex_iii", system: true), areas);
        Ask("How serious is the effect on a person?", FactHelp("decision_impact", system: true), Combo("Decision impact", system.Map["decision_impact"],
        [
            ("", "I don't know"),
            ("minor", "It does not change someone's rights or access"),
            ("significant", "It has a real effect on someone"),
            ("consequential", "It can decide hiring, credit, insurance, school, or benefits")
        ]));
        var people = new StackPanel();
        AddChecks(people, system.Map["affected_persons"], "People", Chips.Pretty);
        Ask("Who does it affect?", FactHelp("affected_persons", system: true), people);
        Ask("Does it profile people?", FactHelp("profiling", system: true), YesNo("Profiling", system.Map["profiling"]));
    }

    private void FillToolContent(SystemDraft system)
    {
        Ask("Does it talk to customers?", FactHelp("interacts_with_natural_persons", system: true), YesNo("Talks to customers", system.Map["interacts_with_natural_persons"]));
        Ask("Does it create images, video, voice, or text?", FactHelp("generates_synthetic_content", system: true), YesNo("Creates images or text", system.Map["generates_synthetic_content"]));
        Ask("Does it make a deepfake?", FactHelp("deepfake", system: true), YesNo("Makes a deepfake", system.Map["deepfake"]));
        Ask("Does it read emotions?", FactHelp("emotion_recognition", system: true), YesNo("Reads emotions", system.Map["emotion_recognition"]));
        var places = new StackPanel();
        AddChecks(places, system.Map["context"], "Place", Chips.Pretty);
        Ask("Where is it used?", FactHelp("context", system: true), places);
    }

    private void FillToolOversight(SystemDraft system)
    {
        Ask("Does a person check the output before it affects someone?", FactHelp("human_oversight", system: true), Combo("Person checks first", system.Map["human_oversight"],
        [
            ("", "I don't know"),
            ("review_before_decision", "Yes, a person checks it first"),
            ("review_after", "A person looks afterwards"),
            ("human_decides", "A person decides"),
            ("none", "No one checks it")
        ]));
    }

    private void FillRoles()
    {
        if (_draft is null)
            return;
        var ordered = RoleOrder
            .Select(key => _draft.Roles.FirstOrDefault(role => role.Key == key))
            .Where(role => role is not null)
            .Cast<RoleDraft>()
            .Concat(_draft.Roles.Where(role => !RoleOrder.Contains(role.Key, StringComparer.Ordinal)).OrderBy(role => role.Key, StringComparer.Ordinal));
        foreach (var role in ordered)
        {
            var label = RoleLabel(role.Key);
            var box = new TextBox { Margin = new Thickness(0, 0, 0, 8) };
            box.SetBinding(TextBox.TextProperty, new Binding(nameof(RoleDraft.Person))
            {
                Source = role,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            AutomationProperties.SetName(box, label);
            AutomationProperties.SetAutomationId(box, "Role-" + role.Key);
            Ask(label, "Name the person or team. The policy names this role.", box);
        }
    }

    private void FillControls()
    {
        var pack = _model?.Pack;
        if (pack is null || _draft is null)
        {
            Body.Children.Add(Message("Load a content pack to set safety measures."));
            return;
        }

        var fallback = string.IsNullOrWhiteSpace(_draft.DefaultStatus) ? "not set" : StatusLabel(_draft.DefaultStatus);
        Body.Children.Add(Help("Topics you have not set stay at " + fallback + "."));
        foreach (var group in pack.Controls.GroupBy(item => item.Domain).OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            var ids = group.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            var domain = group.Key;
            var state = DomainState(ids);
            var heading = new TextBlock
            {
                Text = Chips.Pretty(domain),
                FontWeight = FontWeights.SemiBold,
                FontSize = 15,
                Margin = new Thickness(0, 12, 0, 4)
            };
            Body.Children.Add(heading);
            if (state == "mixed")
            {
                var mixed = new TextBlock { Text = "Mixed", FontSize = 12, Margin = new Thickness(0, 0, 0, 4) };
                mixed.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                Body.Children.Add(mixed);
            }

            foreach (var (value, label) in new[] { ("none", "Not yet"), ("partial", "Partly"), ("implemented", "In place") })
            {
                var radio = new RadioButton
                {
                    Content = label,
                    GroupName = "domain-" + domain,
                    Margin = new Thickness(0, 0, 12, 4)
                };
                var status = value;
                var hold = true;
                radio.Checked += (_, _) =>
                {
                    if (!hold && _draft is not null)
                        _draft.SetDomain(ids, status);
                };
                radio.IsChecked = string.Equals(state, status, StringComparison.Ordinal);
                hold = false;
                AutomationProperties.SetName(radio, Chips.Pretty(domain) + " " + label);
                Body.Children.Add(radio);
            }
        }
    }

    private void FillAppetite()
    {
        Radios(_draft!.Map["risk_appetite"], "appetite",
        [
            ("low", "Careful", "Careful"),
            ("moderate", "Balanced", "Balanced"),
            ("high", "Relaxed", "Relaxed"),
            ("", "I don't know", "Risk I don't know")
        ]);
    }

    private void FillStandards()
    {
        var field = _draft!.Map["voluntary_frameworks"];
        var none = new CheckBox { Content = "None", Margin = new Thickness(0, 0, 0, 4) };
        AutomationProperties.SetName(none, "No extra standard");
        var show = new HashSet<string>(StringComparer.Ordinal) { "iso42001", "iso27001", "nist-ai-rmf" };
        var panel = new StackPanel();
        panel.Children.Add(none);
        foreach (var option in field.Options)
        {
            if (!show.Contains(option.Value) && !option.IsOn)
                continue;
            var check = new CheckBox
            {
                Content = StandardLabel(option.Value),
                Margin = new Thickness(0, 0, 16, 4)
            };
            check.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(OptionToggle.IsOn))
            {
                Source = option,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            check.SetBinding(IsEnabledProperty, new Binding(nameof(DraftField.Unknown))
            {
                Source = field,
                Converter = new InvertBoolConverter()
            });
            AutomationProperties.SetName(check, StandardLabel(option.Value));
            option.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(OptionToggle.IsOn) && option.IsOn)
                    none.IsChecked = false;
            };
            panel.Children.Add(check);
        }

        var unknown = new CheckBox { Content = "I don't know", Margin = new Thickness(0, 4, 0, 4) };
        unknown.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(DraftField.Unknown))
        {
            Source = field,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(unknown, "Standards, I don't know");
        unknown.Checked += (_, _) => none.IsChecked = false;
        panel.Children.Add(unknown);
        none.Checked += (_, _) =>
        {
            field.Unknown = false;
            foreach (var option in field.Options)
                option.SetOff();
        };
        none.IsChecked = !field.Unknown && field.Options.All(option => !option.IsOn);
        Body.Children.Add(panel);
    }

    private void FillSummary()
    {
        for (var i = 0; i < _steps.Count - 1; i++)
        {
            var step = _steps[i];
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = new StackPanel();
            text.Children.Add(new TextBlock
            {
                Text = Short(step),
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            var answer = new TextBlock
            {
                Text = Answer(step),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 8, 0)
            };
            answer.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
            text.Children.Add(answer);
            Grid.SetColumn(text, 0);
            row.Children.Add(text);
            var edit = new Button { Content = "Edit", VerticalAlignment = VerticalAlignment.Top };
            var go = i;
            edit.Click += (_, _) =>
            {
                _index = go;
                Note.Text = "";
                Render();
            };
            AutomationProperties.SetAutomationId(edit, "WizardEdit-" + i.ToString(CultureInfo.InvariantCulture));
            AutomationProperties.SetName(edit, "Edit " + Short(step));
            Grid.SetColumn(edit, 1);
            row.Children.Add(edit);
            Body.Children.Add(row);
        }
    }

    private void AddTool()
    {
        if (_model is null)
            return;
        _adding = true;
        try
        {
            _model.AddSystemCommand.Execute(null);
        }
        finally
        {
            _adding = false;
        }
    }

    private void SeedNewTool(CompanyDraft draft, SystemDraft system)
    {
        SetIfEmpty(system, "status", "planned");
        SetIfEmpty(system, "role", "deployer");
        SetIfEmpty(system, "origin", "vendor");
        SetIfEmpty(system, "annex_i_product", "none");
        SetIfEmpty(system, "biometric", "none");
        SetIfEmpty(system, "decision_impact", "minor");
        SetIfEmpty(system, "human_oversight", "review_before_decision");
        foreach (var key in BoolSeeds)
            SetIfEmpty(system, key, "false");
        CopyBool(draft, system, "data.personal_data", "personal_data");
        CopyBool(draft, system, "data.special_category", "special_category");
        CopyBool(draft, system, "data.children", "children");
        CopyMarkets(draft.Map["markets"], system.Map["placed_on_market_in"]);
        CopyMarkets(draft.Map["markets"], system.Map["output_used_in"]);
        _seededId = system.Map["id"].Text;
    }

    private static void SetIfEmpty(SystemDraft system, string key, string value)
    {
        var field = system.Map[key];
        if (!string.IsNullOrWhiteSpace(field.Text))
            return;
        field.Text = value;
    }

    private static void CopyBool(CompanyDraft draft, SystemDraft system, string orgKey, string systemKey)
    {
        var value = draft.Map[orgKey].Text;
        if (value is "true" or "false")
            system.Map[systemKey].Text = value;
    }

    private static void CopyMarkets(DraftField source, DraftField target)
    {
        if (target.Unknown || target.Options.Any(option => option.IsOn))
            return;
        if (source.Unknown)
        {
            target.Unknown = true;
            return;
        }

        foreach (var option in target.Options)
        {
            if (source.Options.Any(item => item.IsOn && string.Equals(item.Value, option.Value, StringComparison.Ordinal)))
                option.IsOn = true;
        }
    }

    private Button AddToolButton(string caption)
    {
        var button = new Button
        {
            Content = caption,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 8, 0, 0)
        };
        AutomationProperties.SetAutomationId(button, "WizardAddTool");
        AutomationProperties.SetName(button, caption);
        button.Click += (_, _) => AddTool();
        return button;
    }

    private void SyncId(TextBox box)
    {
        if (_draft is null)
            return;
        var previous = _previousName;
        _previousName = box.Text;
        var slug = IdText.Normalize("", box.Text);
        if (slug.Length == 0)
            return;
        var id = _draft.Map["id"];
        var followsName = string.Equals(id.Text, IdText.Normalize("", previous), StringComparison.Ordinal);
        var generated = id.Text.Length == 0 || id.Text.StartsWith("new-company", StringComparison.Ordinal) || followsName;
        if (!generated || string.Equals(id.Text, slug, StringComparison.Ordinal))
            return;
        id.Mute(() => id.Text = slug);
    }

    private void SyncSites()
    {
        if (_draft is null)
            return;
        var country = _draft.Map["hq_country"].Text.Trim();
        var sites = _draft.Map["establishments"];
        if (!sites.Unknown)
        {
            var current = sites.Text.Trim();
            if (current.Length == 0 || string.Equals(current, _sitesBaseline, StringComparison.OrdinalIgnoreCase))
                sites.Text = country;
        }

        _sitesBaseline = country;
    }

    private UIElement SitesInput(DraftField field)
    {
        var box = FieldBox(field, "Other sites", "Sites", multiline: false, onText: null);
        box.TextChanged += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(field.Text))
                field.ClearUnknown();
        };
        var unknown = new CheckBox { Content = "I don't know", Margin = new Thickness(0, 0, 0, 4) };
        unknown.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(DraftField.Unknown))
        {
            Source = field,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        unknown.Checked += (_, _) => field.Text = "";
        AutomationProperties.SetName(unknown, "Other sites, I don't know");
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(box);
        panel.Children.Add(unknown);
        return panel;
    }

    private void Ask(string label, string help, UIElement input)
    {
        var caption = new TextBlock
        {
            Text = label,
            FontWeight = FontWeights.SemiBold,
            FontSize = 15,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 2)
        };
        Body.Children.Add(caption);
        Body.Children.Add(Help(help));
        Body.Children.Add(input);
    }

    private TextBlock Help(string text)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 4),
            TextWrapping = TextWrapping.Wrap
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        AutomationProperties.SetAutomationId(block, "FieldHelp");
        if (_model is not null)
        {
            block.SetBinding(VisibilityProperty, new Binding(nameof(MainViewModel.ShowExplanations))
            {
                Source = _model,
                Converter = new BoolVisibilityConverter()
            });
        }

        return block;
    }

    private static TextBlock Message(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap
    };

    private TextBox FieldBox(DraftField field, string name, string automationId, bool multiline, Action<TextBox>? onText)
    {
        var box = new TextBox
        {
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multiline ? 72 : 0,
            Margin = new Thickness(0, 0, 0, 4)
        };
        box.SetBinding(TextBox.TextProperty, new Binding(nameof(DraftField.Text))
        {
            Source = field,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(box, name);
        AutomationProperties.SetAutomationId(box, automationId);
        if (onText is not null)
            box.TextChanged += (_, _) => onText(box);
        return box;
    }

    private UIElement Number(DraftField field, string name, string automationId) =>
        WithUnknown(field, FieldBox(field, name, automationId, multiline: false, onText: null), name);

    private static UIElement WithUnknown(DraftField field, TextBox box, string name)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(box);
        var unknown = new CheckBox { Content = "I don't know", Margin = new Thickness(0, 0, 0, 4) };
        unknown.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(DraftField.Text))
        {
            Source = field,
            Mode = BindingMode.OneWay,
            Converter = EmptyTextConverter.Instance
        });
        unknown.Checked += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(field.Text))
                field.Text = "";
        };
        AutomationProperties.SetName(unknown, name + ", I don't know");
        panel.Children.Add(unknown);
        return panel;
    }

    private ComboBox YesNo(string name, DraftField field) => Combo(name, field,
    [
        ("", "I don't know"),
        ("true", "Yes"),
        ("false", "No")
    ]);

    private static ComboBox Combo(string name, DraftField field, IReadOnlyList<(string Value, string Label)> items)
    {
        var box = new ComboBox
        {
            DisplayMemberPath = nameof(Pick.Label),
            SelectedValuePath = nameof(Pick.Value),
            Margin = new Thickness(0, 0, 0, 8)
        };
        foreach (var item in items)
            box.Items.Add(new Pick(item.Value, item.Label));
        box.SetBinding(ComboBox.SelectedValueProperty, new Binding(nameof(DraftField.Text))
        {
            Source = field,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(box, name);
        return box;
    }

    private static void AddChecks(Panel panel, DraftField field, string prefix, Func<string, string> label)
    {
        var unknown = new CheckBox { Content = "I don't know", Margin = new Thickness(0, 0, 0, 4) };
        unknown.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(DraftField.Unknown))
        {
            Source = field,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(unknown, prefix + ", I don't know");
        panel.Children.Add(unknown);
        foreach (var option in field.Options)
        {
            var check = new CheckBox
            {
                Content = label(option.Value),
                Margin = new Thickness(0, 0, 16, 4)
            };
            check.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(OptionToggle.IsOn))
            {
                Source = option,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            check.SetBinding(IsEnabledProperty, new Binding(nameof(DraftField.Unknown))
            {
                Source = field,
                Converter = new InvertBoolConverter()
            });
            AutomationProperties.SetName(check, prefix + " " + option.Value);
            panel.Children.Add(check);
        }
    }

    private void Radios(DraftField field, string group, IReadOnlyList<(string Value, string Label, string Name)> items)
    {
        var panel = new StackPanel();
        foreach (var item in items)
        {
            var radio = new RadioButton
            {
                Content = item.Label,
                GroupName = group,
                Margin = new Thickness(0, 0, 0, 4)
            };
            var value = item.Value;
            var hold = true;
            radio.Checked += (_, _) =>
            {
                if (!hold)
                    field.Text = value;
            };
            radio.IsChecked = string.Equals(field.Text, value, StringComparison.Ordinal);
            hold = false;
            AutomationProperties.SetName(radio, item.Name);
            panel.Children.Add(radio);
        }

        Body.Children.Add(panel);
    }

    private string DomainState(IReadOnlyList<string> ids)
    {
        if (_draft is null || ids.Count == 0)
            return "";
        var values = ids.Select(id => _draft.Effective(id)).Distinct(StringComparer.Ordinal).ToArray();
        return values.Length == 1 ? values[0] : "mixed";
    }

    private List<WizardStep> Build(CompanyDraft? draft)
    {
        var steps = new List<WizardStep>();
        if (draft is null)
            return steps;
        steps.Add(new WizardStep("business", null));
        steps.Add(new WizardStep("markets", null));
        steps.Add(new WizardStep("size", null));
        steps.Add(new WizardStep("sector", null));
        steps.Add(new WizardStep("public", null));
        steps.Add(new WizardStep("data", null));
        if (draft.Systems.Count == 0)
            steps.Add(new WizardStep("tool-intro", null));
        else
        {
            for (var i = 0; i < draft.Systems.Count; i++)
            {
                steps.Add(new WizardStep("tool-basics", i));
                steps.Add(new WizardStep("tool-decisions", i));
                steps.Add(new WizardStep("tool-content", i));
                steps.Add(new WizardStep("tool-oversight", i));
            }
        }

        steps.Add(new WizardStep("roles", null));
        steps.Add(new WizardStep("controls", null));
        steps.Add(new WizardStep("appetite", null));
        steps.Add(new WizardStep("standards", null));
        steps.Add(new WizardStep("summary", null));
        return steps;
    }

    private int Find(string key, int? systemIndex)
    {
        for (var i = 0; i < _steps.Count; i++)
        {
            if (_steps[i].Key == key && _steps[i].SystemIndex == systemIndex)
                return i;
        }

        return 0;
    }

    private SystemDraft SystemAt(WizardStep step) => _draft!.Systems[step.SystemIndex!.Value];

    private string Title(WizardStep step)
    {
        var who = ToolWho(step);
        return step.Key switch
        {
            "business" => "What is your business called, and in which country is it based?",
            "markets" => "Where are your customers?",
            "size" => "How many people work for you, and roughly your yearly turnover?",
            "sector" => "What does your business do?",
            "public" => "Are you a public body, or do you provide a public service?",
            "data" => "Do you handle personal data?",
            "tool-intro" or "tool-basics" => "Which AI tools do you use or plan to use?",
            "tool-decisions" => "Does " + who + " make or help make decisions about people (hiring, credit, insurance, school, benefits)?",
            "tool-content" => "Does " + who + " talk to customers, create images, video, voice or text, or read emotions?",
            "tool-oversight" => "Does a person check the output of " + who + " before it affects someone?",
            "roles" => "Who is responsible?",
            "controls" => "Which safety measures do you already have?",
            "appetite" => "How cautious do you want to be with risk?",
            "standards" => "Do you want to follow a standard as well?",
            "summary" => "Check your answers",
            _ => "Questions"
        };
    }

    private string HelpFor(string key) => key switch
    {
        "business" => "The name is what your policy uses. The country is the two-letter code of the headquarters, such as DE.",
        "markets" => "Tick every place you sell or offer services.",
        "size" => "Headcount, yearly turnover in euros, and balance-sheet total. I don't know is allowed.",
        "sector" => "Tick the closest fit. You can tick more than one.",
        "public" => "Yes or no. I don't know leaves the answer open.",
        "data" => "Personal data, health or other sensitive data, and children's data.",
        "tool-intro" or "tool-basics" => "One tool at a time: its name, what it is for, and whether you bought it or built it.",
        "tool-decisions" => "Hiring, credit, insurance, school, or benefits. Tick any that fit.",
        "tool-content" => "Talking to people, making images or text, and reading emotions.",
        "tool-oversight" => "Say whether a person checks the output before it affects someone.",
        "roles" => "Name the owner, the AI lead, the data protection contact, and the IT or security contact.",
        "controls" => "Each topic starts as not yet. Set a topic when you already do that work.",
        "appetite" => "Careful, balanced, or relaxed. This is how cautious the risk results are.",
        "standards" => "ISO 42001, ISO 27001, and NIST AI RMF are optional. None is fine.",
        "summary" => "Edit any answer, then create the policy pack.",
        _ => ""
    };

    private string ToolWho(WizardStep step)
    {
        if (step.SystemIndex is not int index || _draft is null || index < 0 || index >= _draft.Systems.Count)
            return "this tool";
        var name = _draft.Systems[index].Map["name"].Text.Trim();
        return name.Length == 0 ? "this tool" : name;
    }

    private string Short(WizardStep step) => step.Key switch
    {
        "business" => "Business",
        "markets" => "Customers",
        "size" => "Size",
        "sector" => "Work",
        "public" => "Public body",
        "data" => "Personal data",
        "tool-intro" => "Tools",
        "tool-basics" => ToolShort(step, "Tool"),
        "tool-decisions" => ToolShort(step, "Decisions"),
        "tool-content" => ToolShort(step, "Content"),
        "tool-oversight" => ToolShort(step, "Checking the output"),
        "roles" => "People",
        "controls" => "Safety measures",
        "appetite" => "Caution",
        "standards" => "Standards",
        _ => "Answer"
    };

    private string ToolShort(WizardStep step, string label)
    {
        var who = ToolWho(step);
        return who == "this tool" ? label : label + ": " + who;
    }

    private string Answer(WizardStep step)
    {
        if (_draft is null)
            return "";
        return step.Key switch
        {
            "business" => Join(_draft.Map["name"].Text.Trim(), CountryAnswer(), SitesAnswer()),
            "markets" => Multi(_draft.Map["markets"], Chips.Pretty),
            "size" => "People: " + NumberText(_draft.Map["employees"]) + ". Turnover: " + NumberText(_draft.Map["annual_turnover_eur"]) + ". Balance sheet: " + NumberText(_draft.Map["balance_sheet_eur"]) + ".",
            "sector" => Multi(_draft.Map["sectors"], Chips.Pretty) + ". Financial firm: " + ChoiceAnswer(_draft.Map["financial_entity_type"], FinancialLabel) + ".",
            "public" => "Public body: " + YesNoText(_draft.Map["public_body"]) + ". Public service: " + YesNoText(_draft.Map["provides_public_service"]) + ".",
            "data" => "Personal data: " + YesNoText(_draft.Map["data.personal_data"]) + ". Sensitive data: " + YesNoText(_draft.Map["data.special_category"]) + ". Children's data: " + YesNoText(_draft.Map["data.children"]) + ".",
            "tool-intro" => "No tools yet.",
            "tool-basics" => ToolBasicsAnswer(SystemAt(step)),
            "tool-decisions" => ToolDecisionsAnswer(SystemAt(step)),
            "tool-content" => ToolContentAnswer(SystemAt(step)),
            "tool-oversight" => ChoiceAnswer(SystemAt(step).Map["human_oversight"], OversightLabel),
            "roles" => string.Join(" ", _draft.Roles.OrderBy(role => role.Key, StringComparer.Ordinal).Select(role => RoleLabel(role.Key) + ": " + (string.IsNullOrWhiteSpace(role.Person) ? "Not named" : role.Person.Trim()) + ".")),
            "controls" => ControlsAnswer(),
            "appetite" => ChoiceAnswer(_draft.Map["risk_appetite"], AppetiteLabel),
            "standards" => Multi(_draft.Map["voluntary_frameworks"], StandardLabel),
            _ => ""
        };
    }

    private string CountryAnswer()
    {
        var text = _draft!.Map["hq_country"].Text.Trim();
        return text.Length == 0 ? "Country: I don't know" : "Country: " + text;
    }

    private string SitesAnswer()
    {
        var field = _draft!.Map["establishments"];
        if (field.Unknown)
            return "Sites: I don't know";
        var text = field.Text.Trim();
        return text.Length == 0 ? "Sites: none" : "Sites: " + text;
    }

    private static string ToolBasicsAnswer(SystemDraft system) =>
        Join(system.Map["name"].Text.Trim(), ChoiceAnswer(system.Map["origin"], OriginLabel), ChoiceAnswer(system.Map["status"], StatusLabel));

    private static string ToolDecisionsAnswer(SystemDraft system) =>
        Multi(system.Map["annex_iii"], AnnexLabel) + ". Effect: " + ChoiceAnswer(system.Map["decision_impact"], ImpactLabel) + ". Profiling: " + YesNoText(system.Map["profiling"]) + ".";

    private static string ToolContentAnswer(SystemDraft system) =>
        "Talks to customers: " + YesNoText(system.Map["interacts_with_natural_persons"]) + ". Creates images or text: " + YesNoText(system.Map["generates_synthetic_content"]) + ". Reads emotions: " + YesNoText(system.Map["emotion_recognition"]) + ".";

    private string ControlsAnswer()
    {
        var pack = _model?.Pack;
        if (pack is null || _draft is null)
            return "Content pack not loaded.";
        var changed = 0;
        foreach (var group in pack.Controls.GroupBy(item => item.Domain))
        {
            var ids = group.Select(item => item.Id).ToArray();
            if (DomainState(ids) != "none")
                changed++;
        }

        return changed == 0
            ? "Not yet, for every topic."
            : changed.ToString(CultureInfo.InvariantCulture) + " topics are set to partly, in place, or mixed.";
    }

    private string FactHelp(string key, bool system)
    {
        var specs = system ? FieldCatalog.System : FieldCatalog.Company;
        var spec = specs.First(item => item.Key == key);
        return FieldCatalog.Help(_model?.Pack, spec);
    }

    private static string Multi(DraftField field, Func<string, string> label)
    {
        if (field.Unknown)
            return "I don't know";
        var values = field.Options.Where(option => option.IsOn).Select(option => label(option.Value)).ToArray();
        return values.Length == 0 ? "None" : string.Join(", ", values);
    }

    private static string YesNoText(DraftField field) => field.Text switch
    {
        "true" => "Yes",
        "false" => "No",
        _ => "I don't know"
    };

    private static string NumberText(DraftField field) =>
        string.IsNullOrWhiteSpace(field.Text) ? "I don't know" : field.Text.Trim();

    private static string ChoiceAnswer(DraftField field, Func<string, string> label) =>
        string.IsNullOrWhiteSpace(field.Text) ? "I don't know" : label(field.Text.Trim());

    private static string Join(params string[] parts) =>
        string.Join(". ", parts.Where(part => part.Length > 0));

    private static string RoleLabel(string key) => key switch
    {
        "executive_owner" => "Owner",
        "ai_governance_lead" => "AI lead",
        "dpo" => "Data protection contact",
        "ciso" => "IT or security contact",
        _ => Chips.Pretty(key)
    };

    private static string StatusLabel(string value) => value switch
    {
        "none" => "not yet",
        "partial" => "partly",
        "implemented" => "in place",
        "production" => "In use",
        "planned" => "Planned",
        "pilot" => "Trying it out",
        "retired" => "No longer used",
        _ => Chips.Pretty(value)
    };

    private static string OriginLabel(string value) => value switch
    {
        "vendor" => "Bought",
        "in_house" => "Built in-house",
        "vendor_finetuned" => "Bought and adapted",
        "open_source" => "Open source",
        _ => Chips.Pretty(value)
    };

    private static string FinancialLabel(string value) => value switch
    {
        "none" => "No",
        "credit_institution" => "A bank or credit firm",
        "payment" => "A payment firm",
        "insurance" => "An insurer",
        "investment" => "An investment firm",
        _ => Chips.Pretty(value)
    };

    private static string ImpactLabel(string value) => value switch
    {
        "minor" => "It does not change someone's rights or access",
        "significant" => "It has a real effect on someone",
        "consequential" => "It can decide hiring, credit, insurance, school, or benefits",
        _ => Chips.Pretty(value)
    };

    private static string OversightLabel(string value) => value switch
    {
        "review_before_decision" => "Yes, a person checks it first",
        "review_after" => "A person looks afterwards",
        "human_decides" => "A person decides",
        "none" => "No one checks it",
        _ => Chips.Pretty(value)
    };

    private static string AppetiteLabel(string value) => value switch
    {
        "low" => "Careful",
        "moderate" => "Balanced",
        "high" => "Relaxed",
        _ => Chips.Pretty(value)
    };

    private static string StandardLabel(string value) => value switch
    {
        "iso42001" => "ISO 42001",
        "iso27001" => "ISO 27001",
        "nist-ai-rmf" => "NIST AI RMF",
        _ => Chips.Pretty(value)
    };

    private static string AnnexLabel(string value) => value switch
    {
        "biometrics" => "Biometrics",
        "critical_infrastructure" => "Critical infrastructure",
        "education_vocational_training" => "Education or vocational training",
        "employment_recruitment" => "Hiring or employment",
        "essential_private_public_services" => "Essential public or private services",
        "essential_services_credit" => "Credit",
        "essential_services_life_health_insurance" => "Life or health insurance",
        "law_enforcement" => "Law enforcement",
        "migration_asylum_border" => "Migration, asylum, or border control",
        "administration_of_justice" => "Justice",
        _ => Chips.Pretty(value)
    };

    private sealed record WizardStep(string Key, int? SystemIndex);

    private sealed class Pick(string value, string label)
    {
        public string Value { get; } = value;
        public string Label { get; } = label;
        public override string ToString() => Label;
    }

    private sealed class EmptyTextConverter : IValueConverter
    {
        public static readonly EmptyTextConverter Instance = new();

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is not string text || string.IsNullOrWhiteSpace(text);

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            Binding.DoNothing;
    }
}
