using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using Peritum.Policy.App.Services;
using Peritum.Policy.App.Views;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Output;

namespace Peritum.Policy.App.ViewModels;

public sealed class MainViewModel : Notify
{
    private readonly List<ControlRowModel> _controls = [];
    private readonly List<RiskRowModel> _risks = [];
    private readonly List<ReviewRow> _review = [];
    private readonly List<QueueItem> _queue = [];
    private readonly List<CrossNode> _cross = [];
    private string _page = "companies";
    private string _pageTitle = "Companies";
    private string _contextLine = "No company open";
    private string _runSummary = "";
    private string _runBlockReason = "Open a company before running.";
    private string _packLine = "Content pack not loaded";
    private string _reviewLine = "";
    private string _packAccess = "Content pack not loaded";
    private bool _sidebarCollapsed;
    private bool _hasCompany;
    private bool _hasResult;
    private bool _dirty;
    private string _openName = "";
    private string _validationBanner = "";
    private string _editorTab = "profile";
    private string _libraryTab = "frameworks";
    private string _reviewTab = "needs_review";
    private string _filterFramework = "All";
    private string _filterDomain = "All";
    private string _filterStatus = "All";
    private string _queueFilter = "All";
    private string _heatCaption = "";
    private string _validateOutput = "";
    private int? _heatLikelihood;
    private int? _heatImpact;
    private string _heatSource = "";
    private string? _openPath;
    private CompanyDraft? _draft;
    private SystemDraft? _selectedSystem;
    private PolicyModel? _selectedPolicy;
    private CrossNode? _selectedCross;
    private ContentPack? _pack;
    private string _packProblem = "";
    private StudyReport? _result;
    private IReadOnlyList<TraceEntry> _trace = [];

    public MainViewModel(WorkspaceSettings settings)
    {
        Settings = settings;
        Companies = [];
        ValidationErrors = [];
        Systems = [];
        Frameworks = [];
        Policies = [];
        ControlRows = [];
        ControlFrameworks = [];
        ControlDomains = [];
        RiskRows = [];
        ResidualHeat = [];
        EffectiveHeat = [];
        ReviewItems = [];
        LibraryFrameworks = [];
        LibraryControls = [];
        LibraryRisks = [];
        Queue = [];
        CrossRequirements = [];
        CrossControls = [];
        CrossRelated = [];
        NavigateCommand = new Relay(parameter => Navigate(parameter as string ?? "companies"));
        RunCommand = new Relay(Run, () => RunBlockReason.Length == 0);
        SaveCommand = new Relay(() => Save());
        NewCompanyCommand = new Relay(NewCompany);
        OpenCompanyCommand = new Relay(parameter => { if (parameter is CompanyCard card) Open(card.Path); });
        DuplicateCommand = new Relay(parameter => { if (parameter is CompanyCard card) Duplicate(card.Path); });
        RevealCommand = new Relay(parameter => { if (parameter is CompanyCard card) ShellLaunch.Reveal(card.Path); });
        ExportCommand = new Relay(parameter => Export(parameter as string ?? ""));
        OpenDocxCommand = new Relay(parameter => OpenDocx(parameter as string ?? ""));
        RevealOutputCommand = new Relay(RevealOutput);
        OpenResultsCommand = new Relay(parameter => { if (parameter is CompanyCard card) OpenResults(card.Id); });
        OpenReviewQueueCommand = new Relay(OpenReviewQueue);
        WhySystemCommand = new Relay(parameter => { if (parameter is SystemRowModel row) ShowWhy(row.System.Why, row.System.Name); }, _ => ShowTrace);
        WhyReviewCommand = new Relay(parameter => { if (parameter is ReviewRow row) ShowReviewWhy(row); }, _ => ShowTrace);
        HeatCommand = new Relay(parameter => { if (parameter is HeatCellModel cell) SelectHeat(cell); });
        ClearHeatCommand = new Relay(ClearHeat);
        MarkReviewedCommand = new Relay(parameter => { if (parameter is QueueItem item) MarkReviewed(item); }, parameter => parameter is QueueItem item && item.CanMark && Settings.ReviewerInitials.Trim().Length > 0);
        BrowseCompaniesCommand = new Relay(() => BrowseFolder(value => CompaniesFolder = value));
        BrowseOutputCommand = new Relay(() => BrowseFolder(value => OutputFolder = value));
        BrowseContentCommand = new Relay(() => BrowseFolder(value => ContentFolder = value));
        OpenContentFolderCommand = new Relay(OpenContentFolder);
        ValidateCommand = new Relay(ValidatePack);
        SetThemeCommand = new Relay(parameter => SetTheme(parameter as string ?? "system"));
        SetModeCommand = new Relay(parameter => SetMode(parameter as string ?? ""));
        ToggleExplanationsCommand = new Relay(() => ExplanationsOn = !ExplanationsOn);
        AddSystemCommand = new Relay(AddSystem);
        RemoveSystemCommand = new Relay(RemoveSystem);
        AddOverrideCommand = new Relay(AddOverride);
        RemoveOverrideCommand = new Relay(parameter => { if (parameter is OverrideDraft item) RemoveOverride(item); });
        ShowContentCommand = new Relay(parameter => ShowContent(parameter as string ?? ""));
        OpenSiteCommand = new Relay(() => ShellLaunch.Browse("https://peritumai.com"));
        ToggleRowCommand = new Relay(parameter =>
        {
            switch (parameter)
            {
                case SystemRowModel system:
                    system.Open = !system.Open;
                    break;
                case FrameworkRowModel framework:
                    framework.Open = !framework.Open;
                    break;
                case ControlRowModel control:
                    control.Open = !control.Open;
                    break;
                case RiskRowModel risk:
                    risk.Open = !risk.Open;
                    break;
            }
        });
        LoadPack();
        RefreshCompanies();
        UpdateRunState();
    }

    public WorkspaceSettings Settings { get; }

    public string CompaniesFolder
    {
        get => Settings.CompaniesFolder;
        set
        {
            Settings.CompaniesFolder = value ?? "";
            Settings.Save();
            RefreshCompanies();
            Raise();
        }
    }

    public string OutputFolder
    {
        get => Settings.OutputFolder;
        set
        {
            Settings.OutputFolder = value ?? "";
            Settings.Save();
            RefreshCompanies();
            Raise();
            UpdateRunState();
        }
    }

    public string ContentFolder
    {
        get => Settings.ContentFolder;
        set
        {
            Settings.ContentFolder = value ?? "";
            Settings.Save();
            LoadPack();
            Raise();
        }
    }

    public string AsOfMode
    {
        get => Settings.AsOfMode;
        set
        {
            Settings.AsOfMode = value ?? "today";
            Settings.Save();
            Raise();
            Raise(nameof(AsOfToday));
            Raise(nameof(AsOfFixed));
            RefreshContext();
            UpdateRunState();
        }
    }

    public string FixedAsOf
    {
        get => Settings.FixedAsOf;
        set
        {
            Settings.FixedAsOf = value ?? "";
            Settings.Save();
            Raise();
            RefreshContext();
            UpdateRunState();
        }
    }

    public string ReviewerInitials
    {
        get => Settings.ReviewerInitials;
        set
        {
            Settings.ReviewerInitials = value ?? "";
            Settings.Save();
            Raise();
            MarkReviewedCommand.Raise();
        }
    }

    public bool WriteDocx { get => Settings.WriteDocx; set => Format(value, v => Settings.WriteDocx = v); }
    public bool WriteXlsx { get => Settings.WriteXlsx; set => Format(value, v => Settings.WriteXlsx = v); }
    public bool WriteHtml { get => Settings.WriteHtml; set => Format(value, v => Settings.WriteHtml = v); }
    public bool WriteJson { get => Settings.WriteJson; set => Format(value, v => Settings.WriteJson = v); }
    public bool WriteMarkdown { get => Settings.WriteMarkdown; set => Format(value, v => Settings.WriteMarkdown = v); }

    public bool SpecialistOnly
    {
        get => Settings.SpecialistOnly;
        set
        {
            Settings.SpecialistOnly = value;
            Settings.Save();
            Raise();
        }
    }

    public bool AsOfToday { get => Settings.AsOfMode != "fixed"; set { if (value) AsOfMode = "today"; } }
    public bool AsOfFixed { get => Settings.AsOfMode == "fixed"; set { if (value) AsOfMode = "fixed"; } }
    public bool ThemeSystem { get => Settings.Theme != "light" && Settings.Theme != "dark"; set { if (value) SetTheme("system"); } }
    public bool ThemeLight { get => Settings.Theme == "light"; set { if (value) SetTheme("light"); } }
    public bool ThemeDark { get => Settings.Theme == "dark"; set { if (value) SetTheme("dark"); } }
    public bool IsSimpleMode => string.Equals(Settings.Mode, "simple", StringComparison.Ordinal);
    public bool IsExpertMode => !IsSimpleMode;
    public bool ShowExplanations => Settings.Explanations;
    public bool ShowTrace => IsExpertMode && ShowExplanations;

    /// <summary>Header label for the current explanations state (SIMPLE-MODE §3).</summary>
    public string ExplanationsToggleText => ShowExplanations ? "Show explanations" : "Hide explanations";

    public string SimpleSegmentTag => IsSimpleMode ? "Active" : "Idle";
    public string ExpertSegmentTag => IsExpertMode ? "Active" : "Idle";

    public bool ModeSimple
    {
        get => IsSimpleMode;
        set { if (value) SetMode("simple"); }
    }

    public bool ModeExpert
    {
        get => IsExpertMode;
        set { if (value) SetMode("expert"); }
    }

    public bool ExplanationsOn
    {
        get => Settings.Explanations;
        set
        {
            if (value == Settings.Explanations)
                return;
            Settings.Explanations = value;
            Settings.Save();
            RaiseExplanations();
        }
    }
    public ObservableCollection<CompanyCard> Companies { get; }
    public ObservableCollection<string> ValidationErrors { get; }
    public ObservableCollection<SystemRowModel> Systems { get; }
    public ObservableCollection<FrameworkRowModel> Frameworks { get; }
    public ObservableCollection<PolicyModel> Policies { get; }
    public ObservableCollection<ControlRowModel> ControlRows { get; }
    public ObservableCollection<string> ControlFrameworks { get; }
    public ObservableCollection<string> ControlDomains { get; }
    public ObservableCollection<RiskRowModel> RiskRows { get; }
    public ObservableCollection<HeatRowModel> ResidualHeat { get; }
    public ObservableCollection<HeatRowModel> EffectiveHeat { get; }
    public ObservableCollection<ReviewRow> ReviewItems { get; }
    public ObservableCollection<LibraryRow> LibraryFrameworks { get; }
    public ObservableCollection<LibraryRow> LibraryControls { get; }
    public ObservableCollection<LibraryRow> LibraryRisks { get; }
    public LawTextsModel LawTexts { get; } = new();
    public ObservableCollection<QueueItem> Queue { get; }
    public ObservableCollection<CrossNode> CrossRequirements { get; }
    public ObservableCollection<LibraryRow> CrossControls { get; }
    public ObservableCollection<CrossNode> CrossRelated { get; }

    public Relay NavigateCommand { get; }
    public Relay RunCommand { get; }
    public Relay SaveCommand { get; }
    public Relay NewCompanyCommand { get; }
    public Relay OpenCompanyCommand { get; }
    public Relay DuplicateCommand { get; }
    public Relay RevealCommand { get; }
    public Relay ExportCommand { get; }
    public Relay OpenDocxCommand { get; }
    public Relay RevealOutputCommand { get; }
    public Relay OpenResultsCommand { get; }
    public Relay OpenReviewQueueCommand { get; }
    public Relay WhySystemCommand { get; }
    public Relay WhyReviewCommand { get; }
    public Relay HeatCommand { get; }
    public Relay ClearHeatCommand { get; }
    public Relay MarkReviewedCommand { get; }
    public Relay BrowseCompaniesCommand { get; }
    public Relay BrowseOutputCommand { get; }
    public Relay BrowseContentCommand { get; }
    public Relay OpenContentFolderCommand { get; }
    public Relay ValidateCommand { get; }
    public Relay SetThemeCommand { get; }
    public Relay SetModeCommand { get; }
    public Relay ToggleExplanationsCommand { get; }
    public Relay AddSystemCommand { get; }
    public Relay RemoveSystemCommand { get; }
    public Relay AddOverrideCommand { get; }
    public Relay RemoveOverrideCommand { get; }
    public Relay ShowContentCommand { get; }
    public Relay OpenSiteCommand { get; }
    public Relay ToggleRowCommand { get; }

    public string Page { get => _page; private set => Set(ref _page, value); }
    public string PageTitle { get => _pageTitle; private set => Set(ref _pageTitle, value); }
    public string ContextLine { get => _contextLine; private set => Set(ref _contextLine, value); }
    public string RunSummary { get => _runSummary; private set => Set(ref _runSummary, value); }
    public string RunBlockReason
    {
        get => _runBlockReason;
        private set
        {
            if (Set(ref _runBlockReason, value))
                Raise(nameof(HasRunBlock));
        }
    }

    public bool HasRunBlock => _runBlockReason.Length > 0;
    public string PackLine { get => _packLine; private set => Set(ref _packLine, value); }
    public string ReviewLine { get => _reviewLine; private set => Set(ref _reviewLine, value); }
    public string PackAccess { get => _packAccess; private set => Set(ref _packAccess, value); }
    public bool SidebarCollapsed { get => _sidebarCollapsed; set => Set(ref _sidebarCollapsed, value); }
    public bool HasCompany { get => _hasCompany; private set => Set(ref _hasCompany, value); }
    public bool HasResult { get => _hasResult; private set => Set(ref _hasResult, value); }
    public bool HasPack => _pack is not null;
    public bool CompaniesFolderMissing => string.IsNullOrWhiteSpace(Settings.CompaniesFolder) || !Directory.Exists(Settings.CompaniesFolder);
    public bool Dirty { get => _dirty; private set => Set(ref _dirty, value); }
    public string OpenName { get => _openName; private set => Set(ref _openName, value); }
    public string ValidationBanner { get => _validationBanner; private set => Set(ref _validationBanner, value); }
    public string EditorTab { get => _editorTab; set => Set(ref _editorTab, value); }
    public string LibraryTab { get => _libraryTab; set => Set(ref _libraryTab, value); }
    public string ReviewTab { get => _reviewTab; set { if (Set(ref _reviewTab, value)) ApplyReviewFilter(); } }
    public string FilterFramework { get => _filterFramework; set { if (Set(ref _filterFramework, value)) ApplyControlFilter(); } }
    public string FilterDomain { get => _filterDomain; set { if (Set(ref _filterDomain, value)) ApplyControlFilter(); } }
    public string FilterStatus { get => _filterStatus; set { if (Set(ref _filterStatus, value)) ApplyControlFilter(); } }
    public string QueueFilter { get => _queueFilter; set { if (Set(ref _queueFilter, value)) ApplyQueueFilter(); } }
    public string HeatCaption { get => _heatCaption; private set => Set(ref _heatCaption, value); }
    public string ValidateOutput { get => _validateOutput; private set => Set(ref _validateOutput, value); }
    public bool HeatFiltered => _heatLikelihood is not null;
    public CompanyDraft? Draft { get => _draft; private set => Set(ref _draft, value); }
    public ContentPack? Pack => _pack;
    public StudyReport? Result { get => _result; private set => Set(ref _result, value); }

    public SystemDraft? SelectedSystem
    {
        get => _selectedSystem;
        set => Set(ref _selectedSystem, value);
    }

    public PolicyModel? SelectedPolicy
    {
        get => _selectedPolicy;
        set => Set(ref _selectedPolicy, value);
    }

    public CrossNode? SelectedCross
    {
        get => _selectedCross;
        set
        {
            if (!Set(ref _selectedCross, value))
                return;
            FillCross(value);
        }
    }

    public IReadOnlyList<string> StatusFilters { get; } = ["All", "Met", "Partial", "Gap"];
    public IReadOnlyList<string> QueueFilters { get; } = ["All", "Draft", "Verify"];

    public string VersionText
    {
        get
        {
            var version = typeof(MainViewModel).Assembly.GetName().Version;
            return version is null ? "0.1.0" : version.ToString(3);
        }
    }

    public void Navigate(string page)
    {
        Page = page;
        PageTitle = page switch
        {
            "questions" => "Questions",
            "editor" => "Company editor",
            "overview" => IsSimpleMode ? "Your policy pack" : "Overview",
            "systems" => "AI systems",
            "frameworks" => "Frameworks",
            "policies" => "Policies",
            "controls" => IsSimpleMode ? "Controls" : "Controls & gaps",
            "risks" => "Risks",
            "review" => "Review",
            "library" => "Library",
            "settings" => "Settings",
            "help" => "Help",
            _ => "Companies"
        };
    }

    public void SetMode(string mode)
    {
        if (mode is not ("simple" or "expert"))
            return;
        if (string.Equals(Settings.Mode, mode, StringComparison.Ordinal))
            return;
        Settings.Mode = mode;
        Settings.Save();
        RaiseMode();
        Navigate(LandingPage(Page, mode));
    }

    private static string LandingPage(string page, string mode)
    {
        if (mode == "expert")
            return page == "questions" ? "editor" : page;

        return page switch
        {
            "editor" => "questions",
            "systems" or "frameworks" => "overview",
            "review" => "risks",
            "library" => "settings",
            "questions" or "companies" or "overview" or "policies" or "controls" or "risks" or "help" or "settings" => page,
            _ => "companies"
        };
    }

    private void RaiseMode()
    {
        Raise(nameof(IsSimpleMode));
        Raise(nameof(IsExpertMode));
        Raise(nameof(ModeSimple));
        Raise(nameof(ModeExpert));
        Raise(nameof(ShowTrace));
        Raise(nameof(SimpleSegmentTag));
        Raise(nameof(ExpertSegmentTag));
        WhySystemCommand.Raise();
        WhyReviewCommand.Raise();
        RefreshPackAccess();
    }

    private void RefreshPackAccess()
    {
        if (_pack is null)
            return;
        PackAccess = IsSimpleMode
            ? PackLine + ", " + ReviewLine + "."
            : PackLine + ", " + ReviewLine + ". Open the review queue.";
    }

    private void RaiseExplanations()
    {
        Raise(nameof(ExplanationsOn));
        Raise(nameof(ShowExplanations));
        Raise(nameof(ShowTrace));
        Raise(nameof(ExplanationsToggleText));
        WhySystemCommand.Raise();
        WhyReviewCommand.Raise();
    }

    public bool Save()
    {
        if (Draft is null || _openPath is null)
            return false;
        RefreshValidation();
        if (ValidationErrors.Count > 0)
            return false;
        if (!Draft.TryToCompany(out var company, out _))
            return false;
        StudyService.Save(_openPath, company);
        OpenName = company.Name;
        Dirty = false;
        RefreshCompanies();
        RefreshContext();
        return true;
    }

    /// <summary>
    /// Writes the company file when it is structurally valid. Unlike <see cref="Save"/>, open yes/no answers
    /// do not block it, so the questions wizard can save and continue later.
    /// </summary>
    public bool SaveProgress()
    {
        if (Draft is null || _openPath is null)
            return false;
        if (!Draft.TryToCompany(out var company, out var buildErrors))
        {
            ShowProblems(buildErrors);
            return false;
        }

        if (_pack is not null)
        {
            var relative = "companies/" + Path.GetFileName(_openPath);
            var errors = CompanyValidator.Validate(company, _pack, relative);
            if (errors.Count > 0)
            {
                ShowProblems(errors.Select(error => string.IsNullOrEmpty(error.Id) ? error.Message : error.Id + ": " + error.Message).ToArray());
                return false;
            }
        }

        StudyService.Save(_openPath, company);
        OpenName = company.Name;
        Dirty = false;
        RefreshCompanies();
        RefreshValidation();
        RefreshContext();
        return true;
    }

    private void ShowProblems(IReadOnlyList<string> messages)
    {
        ValidationErrors.Clear();
        foreach (var message in messages)
            ValidationErrors.Add(message);
        ValidationBanner = messages.Count switch
        {
            0 => "",
            1 => "1 thing to fix before running.",
            _ => messages.Count.ToString(CultureInfo.InvariantCulture) + " things to fix before running."
        };
        UpdateRunState();
    }

    public void Open(string path)
    {
        var (company, _) = StudyService.ReadCompany(path);
        var draft = CompanyDraft.Load(company, _pack);
        draft.Changed += OnDraftChanged;
        Draft = draft;
        _openPath = path;
        OpenName = company.Name.Length == 0 ? Path.GetFileName(path) : company.Name;
        HasCompany = true;
        SelectedSystem = draft.Systems.FirstOrDefault();
        Dirty = false;
        var (report, trace) = StudyService.ReadLast(Settings.OutputFolder, company.Id);
        ApplyResult(report, trace);
        RefreshValidation();
        RefreshContext();
        Raise(nameof(CompaniesFolderMissing));
        Navigate(report is null ? (IsSimpleMode ? "questions" : "editor") : "overview");
    }

    private void OnDraftChanged()
    {
        Dirty = true;
        RefreshValidation();
    }

    private void LoadPack()
    {
        var (pack, problem, draft, verify) = StudyService.LoadPack(Settings.ContentFolder);
        _pack = pack;
        _packProblem = problem;
        if (problem.Length > 0)
            ErrorLog.Write("content", problem);
        if (pack is null)
        {
            PackLine = "Content pack not loaded";
            ReviewLine = "";
            PackAccess = "Content pack not loaded. Open Settings.";
        }
        else
        {
            PackLine = "Content pack " + pack.Info.Version;
            ReviewLine = draft.ToString(CultureInfo.InvariantCulture) + " draft · " + verify.ToString(CultureInfo.InvariantCulture) + " to verify";
            RefreshPackAccess();
        }

        Raise(nameof(HasPack));
        FillLibrary();
        LawTexts.Load(pack);
        RefreshContext();
        UpdateRunState();
    }

    private void RefreshCompanies()
    {
        Companies.Clear();
        foreach (var card in StudyService.ListCompanies(Settings.CompaniesFolder, Settings.OutputFolder))
            Companies.Add(card);
        Raise(nameof(CompaniesFolderMissing));
    }

    private void RefreshValidation()
    {
        ValidationErrors.Clear();
        if (Draft is null || _openPath is null)
        {
            ValidationBanner = "";
            UpdateRunState();
            return;
        }

        if (!Draft.TryToCompany(out var company, out var buildErrors))
        {
            foreach (var error in buildErrors)
                ValidationErrors.Add(error);
        }
        else
        {
            foreach (var error in StudyService.Check(company, _pack, _openPath))
                ValidationErrors.Add(string.IsNullOrEmpty(error.Id) ? error.Message : error.Id + ": " + error.Message);
        }

        ValidationBanner = ValidationErrors.Count switch
        {
            0 => "",
            1 => "1 thing to fix before running.",
            _ => ValidationErrors.Count.ToString(CultureInfo.InvariantCulture) + " things to fix before running."
        };
        UpdateRunState();
    }

    private void UpdateRunState()
    {
        string reason;
        if (_pack is null || _packProblem.Length > 0)
            reason = _pack is null ? "Content pack not found (no content/pack.yaml)." : "The content pack has errors. Run validate in Settings.";
        else if (!HasCompany)
            reason = "Open a company before running.";
        else if (!Settings.TryAsOf(out _, out var dateError))
            reason = dateError;
        else if (Settings.Formats().Count == 0)
            reason = "Choose at least one output format in Settings.";
        else if (ValidationErrors.Count > 0)
            reason = ValidationBanner;
        else
            reason = "";
        RunBlockReason = reason;
        RunCommand.Raise();
        MarkReviewedCommand.Raise();
    }

    private void RefreshContext()
    {
        var pack = _pack is null ? "pack not loaded" : "pack " + _pack.Info.Version;
        if (!HasCompany)
        {
            ContextLine = "No company open · " + pack;
            return;
        }

        var date = _result?.AsOf ?? NextAsOfText();
        var fictional = Draft?.Map["fictional"].Text == "true" ? " · " + OutputCopy.Fictional : "";
        ContextLine = "Company: " + OpenName + " · as of " + date + " · " + pack + fictional;
    }

    private string NextAsOfText() =>
        Settings.TryAsOf(out var date, out _) ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : Settings.FixedAsOf;

    public void Run()
    {
        if (RunBlockReason.Length > 0 || Draft is null || _pack is null)
            return;
        if (Dirty && !Save())
            return;
        if (!Draft.TryToCompany(out var company, out _))
            return;
        var outcome = StudyService.Run(Settings, company, _pack);
        RunSummary = outcome.Message;
        if (!outcome.Ok || outcome.Report is null)
            return;
        ApplyResult(outcome.Report, outcome.Trace);
        RefreshCompanies();
        RefreshEngineScores();
        RefreshContext();
        Navigate("overview");
    }

    private void ApplyResult(StudyReport? report, IReadOnlyList<TraceEntry>? trace)
    {
        _trace = trace ?? [];
        Result = report;
        HasResult = report is not null;
        FillStudy(report);
        RefreshEngineScores();
    }

    private void FillStudy(StudyReport? report)
    {
        Systems.Clear();
        Frameworks.Clear();
        Policies.Clear();
        _controls.Clear();
        _risks.Clear();
        _review.Clear();
        ResidualHeat.Clear();
        EffectiveHeat.Clear();
        SelectedPolicy = null;
        ClearHeat();
        if (report is null)
        {
            ApplyControlFilter();
            ApplyReviewFilter();
            return;
        }

        var obligations = report.Obligations.Select(item => new ObligationRow(item)).ToArray();
        foreach (var system in report.Systems)
        {
            var rows = obligations.Where(row => string.Equals(row.Item.SystemId, system.Id, StringComparison.Ordinal)).ToArray();
            Systems.Add(new SystemRowModel(system, rows));
        }

        foreach (var framework in report.Frameworks)
        {
            var rows = obligations.Where(row => string.Equals(row.Item.FrameworkId, framework.Id, StringComparison.Ordinal)).ToArray();
            Frameworks.Add(new FrameworkRowModel(framework, rows));
        }

        foreach (var policy in report.Policies)
            Policies.Add(new PolicyModel(policy));
        SelectedPolicy = Policies.FirstOrDefault();
        foreach (var control in report.Controls)
            _controls.Add(new ControlRowModel(control));
        foreach (var risk in report.Risks)
            _risks.Add(new RiskRowModel(risk));
        foreach (var item in report.Review)
            _review.Add(new ReviewRow(item));
        foreach (var row in Heat(report.Heat.EngineResidual, "residual"))
            ResidualHeat.Add(row);
        foreach (var row in Heat(report.Heat.Effective, "effective"))
            EffectiveHeat.Add(row);
        FillFilterChoices(report);
        ApplyControlFilter();
        ApplyRiskFilter();
        ApplyReviewFilter();
    }

    private static IEnumerable<HeatRowModel> Heat(IReadOnlyList<StudyHeatRow> rows, string source)
    {
        foreach (var row in rows)
        {
            var cells = row.Cells.Select(cell => new HeatCellModel(source, cell.Likelihood, cell.Impact, cell.Count)).ToArray();
            yield return new HeatRowModel(row.Impact, cells);
        }
    }

    private void FillFilterChoices(StudyReport report)
    {
        ControlFrameworks.Clear();
        ControlFrameworks.Add("All");
        foreach (var id in report.ControlFrameworks)
            ControlFrameworks.Add(id);
        ControlDomains.Clear();
        ControlDomains.Add("All");
        foreach (var domain in report.ControlDomains)
            ControlDomains.Add(domain);
        _filterFramework = "All";
        _filterDomain = "All";
        _filterStatus = "All";
        Raise(nameof(FilterFramework));
        Raise(nameof(FilterDomain));
        Raise(nameof(FilterStatus));
    }

    private void ApplyControlFilter()
    {
        ControlRows.Clear();
        foreach (var row in _controls)
        {
            if (_filterFramework != "All" && !row.Frameworks.Contains(_filterFramework, StringComparer.Ordinal))
                continue;
            if (_filterDomain != "All" && !string.Equals(row.Row.Domain, _filterDomain, StringComparison.Ordinal))
                continue;
            if (_filterStatus != "All" && !string.Equals(row.Status.Text, _filterStatus, StringComparison.Ordinal))
                continue;
            ControlRows.Add(row);
        }
    }

    private void ApplyRiskFilter()
    {
        RiskRows.Clear();
        foreach (var row in _risks)
        {
            if (row.Matches(_heatLikelihood, _heatImpact, _heatSource))
                RiskRows.Add(row);
        }

        HeatCaption = _heatLikelihood is null
            ? RiskRows.Count.ToString(CultureInfo.InvariantCulture) + " risks"
            : RiskRows.Count.ToString(CultureInfo.InvariantCulture) + " risks in this cell";
        Raise(nameof(HeatFiltered));
    }

    private void ApplyReviewFilter()
    {
        ReviewItems.Clear();
        foreach (var row in _review)
        {
            if (string.Equals(row.Item.Kind, _reviewTab, StringComparison.Ordinal))
                ReviewItems.Add(row);
        }
    }

    private void SelectHeat(HeatCellModel cell)
    {
        foreach (var row in ResidualHeat.SelectMany(item => item.Cells).Concat(EffectiveHeat.SelectMany(item => item.Cells)))
            row.Selected = ReferenceEquals(row, cell);
        _heatLikelihood = cell.Likelihood;
        _heatImpact = cell.Impact;
        _heatSource = cell.Source;
        ApplyRiskFilter();
    }

    private void ClearHeat()
    {
        foreach (var row in ResidualHeat.SelectMany(item => item.Cells).Concat(EffectiveHeat.SelectMany(item => item.Cells)))
            row.Selected = false;
        _heatLikelihood = null;
        _heatImpact = null;
        _heatSource = "";
        ApplyRiskFilter();
    }

    private void RefreshEngineScores()
    {
        if (Draft is null)
            return;
        foreach (var item in Draft.Overrides)
            item.SetEngine(EngineText(item));
    }

    private string EngineText(OverrideDraft item)
    {
        if (_result is null)
            return "Run to see the engine score.";
        var row = _result.Risks.FirstOrDefault(risk =>
            string.Equals(risk.RiskId, item.Risk, StringComparison.Ordinal) &&
            string.Equals(risk.SystemId, item.System.Trim(), StringComparison.Ordinal));
        if (row is null)
            return "This risk is not in the last run.";
        return "Engine residual " + Pair(row.ResidualLikelihood, row.ResidualImpact, row.ResidualBand) +
               ". Effective " + Pair(row.EffectiveLikelihood, row.EffectiveImpact, row.EffectiveBand) + ".";
    }

    private static string Pair(int? likelihood, int? impact, string band)
    {
        var left = likelihood?.ToString(CultureInfo.InvariantCulture) ?? "–";
        var right = impact?.ToString(CultureInfo.InvariantCulture) ?? "–";
        var name = band.Length == 0 ? "no band" : band;
        return left + " × " + right + " (" + name + ")";
    }

    private void FillLibrary()
    {
        LibraryFrameworks.Clear();
        LibraryControls.Clear();
        LibraryRisks.Clear();
        _queue.Clear();
        _cross.Clear();
        CrossRequirements.Clear();
        if (_pack is null)
        {
            ApplyQueueFilter();
            return;
        }

        foreach (var bundle in _pack.Frameworks.OrderBy(item => item.Framework.Id, StringComparer.Ordinal))
        {
            var count = bundle.Requirements.Count.ToString(CultureInfo.InvariantCulture) + " requirements";
            LibraryFrameworks.Add(new LibraryRow(bundle.Framework.Id, bundle.Framework.Name, count, Chips.FrameworkType(bundle.Framework.Type)));
        }

        foreach (var control in _pack.Controls.OrderBy(item => item.Id, StringComparer.Ordinal))
            LibraryControls.Add(new LibraryRow(control.Id, control.Title, Chips.Pretty(control.Domain), Chips.ContentStatus(control.Status)));
        foreach (var risk in _pack.Risks.OrderBy(item => item.Id, StringComparer.Ordinal))
            LibraryRisks.Add(new LibraryRow(risk.Id, risk.Title, Chips.Pretty(risk.Level) + " · " + Chips.Pretty(risk.Category), Chips.ContentStatus(risk.Status)));

        var titles = new Dictionary<string, (string Title, string Framework)>(StringComparer.Ordinal);
        foreach (var bundle in _pack.Frameworks)
        {
            foreach (var requirement in bundle.Requirements)
            {
                titles[requirement.Id] = (requirement.Title, bundle.Framework.Id);
                _queue.Add(new QueueItem("Requirement", requirement.Id, requirement.Title, requirement.Status, requirement.Verify, requirement.VerifyNote, requirement.SourceFile, "id"));
            }
        }

        foreach (var control in _pack.Controls)
            _queue.Add(new QueueItem("Control", control.Id, control.Title, control.Status, control.Verify, control.VerifyNote, control.SourceFile, "id"));
        foreach (var mapping in _pack.Mappings)
            _queue.Add(new QueueItem("Mapping", mapping.Requirement, mapping.Requirement, mapping.Status, mapping.Verify, mapping.VerifyNote, mapping.SourceFile, "requirement"));
        foreach (var policy in _pack.Policies)
        {
            _queue.Add(new QueueItem("Policy", policy.Id, policy.Title, policy.Status, policy.Verify, policy.VerifyNote, policy.SourceFile, "id"));
            foreach (var clause in policy.Sections.SelectMany(section => section.Clauses))
                _queue.Add(new QueueItem("Clause", clause.Id, clause.Id, clause.Status, clause.Verify, clause.VerifyNote, policy.SourceFile, "id"));
        }

        foreach (var risk in _pack.Risks)
            _queue.Add(new QueueItem("Risk", risk.Id, risk.Title, risk.Status, risk.Verify, risk.VerifyNote, risk.SourceFile, "id"));
        foreach (var evidence in _pack.Evidence)
            _queue.Add(new QueueItem("Evidence", evidence.Id, evidence.Title, evidence.Status, evidence.Verify, evidence.VerifyNote, evidence.SourceFile, "id"));

        foreach (var mapping in _pack.Mappings.OrderBy(item => item.Requirement, StringComparer.Ordinal))
        {
            titles.TryGetValue(mapping.Requirement, out var info);
            _cross.Add(new CrossNode(mapping.Requirement, info.Title, info.Framework, mapping.Controls));
        }

        foreach (var node in _cross)
            CrossRequirements.Add(node);
        SelectedCross = _cross.FirstOrDefault();
        ApplyQueueFilter();
    }

    private void ApplyQueueFilter()
    {
        Queue.Clear();
        foreach (var item in _queue.OrderBy(item => item.Kind, StringComparer.Ordinal).ThenBy(item => item.Id, StringComparer.Ordinal))
        {
            if (_queueFilter == "Draft" && item.Status != Schema.Draft)
                continue;
            if (_queueFilter == "Verify" && !item.Verify)
                continue;
            if (_queueFilter == "All" && item.Status != Schema.Draft && !item.Verify)
                continue;
            Queue.Add(item);
        }
    }

    private void FillCross(CrossNode? node)
    {
        CrossControls.Clear();
        CrossRelated.Clear();
        if (node is null || _pack is null)
            return;
        foreach (var id in node.Controls)
        {
            var control = _pack.Controls.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.Ordinal));
            CrossControls.Add(new LibraryRow(id, control?.Title ?? id, control is null ? "" : Chips.Pretty(control.Domain), null));
        }

        var mine = node.Controls.ToHashSet(StringComparer.Ordinal);
        foreach (var other in _cross)
        {
            if (string.Equals(other.Id, node.Id, StringComparison.Ordinal))
                continue;
            if (other.Controls.Any(mine.Contains))
                CrossRelated.Add(other);
        }
    }

    private void NewCompany()
    {
        if (CompaniesFolderMissing)
            return;
        var path = StudyService.CreateFromTemplate(Settings.CompaniesFolder);
        RefreshCompanies();
        Open(path);
    }

    private void Duplicate(string path)
    {
        var copy = StudyService.Duplicate(path, Settings.CompaniesFolder);
        RefreshCompanies();
        Open(copy);
    }

    private void Export(string format)
    {
        if (_result is null || string.IsNullOrWhiteSpace(Settings.OutputFolder) || _result.CompanyId.Length == 0)
        {
            RunSummary = "Run first.";
            return;
        }

        var located = StudyService.FindResults(Settings.OutputFolder, _result.CompanyId);
        if (located is null)
        {
            RunSummary = "Run first.";
            return;
        }

        var specialist = Path.Combine(located, PackLayout.SpecialistFolder);
        var directory = Directory.Exists(specialist) ? specialist : located;
        StudyService.Export(_result, _trace, directory, format, Settings.Explanations);
        RunSummary = "Wrote " + format + ".";
    }

    private void OpenDocx(string policyId)
    {
        if (_result is null)
        {
            RunSummary = "Run first.";
            return;
        }

        var located = StudyService.FindResults(Settings.OutputFolder, _result.CompanyId);
        if (located is null)
        {
            RunSummary = "Run first.";
            return;
        }

        var specialist = Path.Combine(located, PackLayout.SpecialistFolder, "policies", policyId + ".docx");
        var legacy = Path.Combine(located, "policies", policyId + ".docx");
        var path = File.Exists(specialist) ? specialist : legacy;
        if (!File.Exists(path))
        {
            RunSummary = "DOCX was not written. Turn it on in Settings and run again.";
            return;
        }

        ShellLaunch.Open(path);
    }

    /// <summary>Opens the policy pack and selects 00 Start here.docx.</summary>
    private void OpenResults(string companyId) => Reveal(companyId);

    private void RevealOutput()
    {
        if (_result is null)
        {
            RunSummary = "Run first.";
            return;
        }

        Reveal(_result.CompanyId);
    }

    private void Reveal(string companyId)
    {
        var target = StudyService.ResultsTarget(Settings.OutputFolder, companyId);
        if (target is null)
        {
            RunSummary = "No results yet for this company. Open it and press Run.";
            return;
        }

        if (target.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
            ShellLaunch.Reveal(target);
        else
            ShellLaunch.Open(target);
    }

    private void OpenReviewQueue()
    {
        if (IsSimpleMode)
            return;
        LibraryTab = "queue";
        Navigate("library");
    }

    private void ShowWhy(IReadOnlyList<StudyWhy> steps, string title)
    {
        if (!ShowTrace)
            return;
        var window = new WhyWindow(title, steps.Select((step, index) =>
            (index + 1).ToString(CultureInfo.InvariantCulture) + ". " + step.RuleId + "\n" +
            (step.Reason.Length == 0 ? "" : step.Reason + "\n") +
            "Facts: " + (step.FactsUsed.Count == 0 ? "none" : string.Join(", ", step.FactsUsed)) + "\n" +
            "Result: " + step.Result).ToArray());
        window.Show();
    }

    private void ShowReviewWhy(ReviewRow row)
    {
        if (!ShowTrace)
            return;
        var matches = _trace.Where(entry =>
            (row.Item.RuleId.Length > 0 && string.Equals(entry.RuleId, row.Item.RuleId, StringComparison.Ordinal)) ||
            (row.Item.Subject.Length > 0 && string.Equals(entry.Subject, row.Item.Subject, StringComparison.Ordinal))).ToArray();
        var lines = matches.Length == 0
            ? new[] { "This run has no trace entry for " + row.Item.Subject + "." }
            : matches.Select((entry, index) =>
                (index + 1).ToString(CultureInfo.InvariantCulture) + ". " + entry.RuleId + "\n" +
                "Facts: " + (entry.FactsUsed.Count == 0 ? "none" : string.Join(", ", entry.FactsUsed)) + "\n" +
                "Result: " + entry.Result).ToArray();
        new WhyWindow(row.Item.Subject, lines).Show();
    }

    private void MarkReviewed(QueueItem item)
    {
        if (_pack is null || !item.CanMark)
            return;
        var path = Path.Combine(_pack.RootPath, item.SourceFile.Replace('/', Path.DirectorySeparatorChar));
        var date = NextAsOfText();
        ReviewPatch.MarkReviewed(path, item.IdKey, item.Id, Settings.ReviewerInitials.Trim(), date);
        RunSummary = "Marked " + item.Id + " reviewed.";
        LoadPack();
    }

    private void ShowContent(string relative)
    {
        if (_pack is null || relative.Length == 0)
            return;
        var path = Path.Combine(_pack.RootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(path))
            ShellLaunch.Reveal(path);
    }

    private void AddSystem()
    {
        if (Draft is null)
            return;
        var n = Draft.Systems.Count + 1;
        var system = CompanyDraft.BlankSystem(_pack, "system-" + n.ToString(CultureInfo.InvariantCulture));
        Draft.Watch(system);
        Draft.Systems.Add(system);
        SelectedSystem = system;
        Dirty = true;
        RefreshValidation();
    }

    private void RemoveSystem()
    {
        if (Draft is null || SelectedSystem is null)
            return;
        var system = SelectedSystem;
        Draft.Systems.Remove(system);
        SelectedSystem = Draft.Systems.FirstOrDefault();
        Dirty = true;
        RefreshValidation();
    }

    private void AddOverride()
    {
        if (Draft is null)
            return;
        var item = new OverrideDraft
        {
            Reviewer = Settings.ReviewerInitials.Trim(),
            Date = NextAsOfText()
        };
        item.SetEngine(EngineText(item));
        Draft.Watch(item);
        Draft.Overrides.Add(item);
        Dirty = true;
        RefreshValidation();
    }

    private void RemoveOverride(OverrideDraft item)
    {
        Draft?.Overrides.Remove(item);
        Dirty = true;
        RefreshValidation();
    }

    private void ValidatePack()
    {
        if (string.IsNullOrWhiteSpace(Settings.ContentFolder))
        {
            ValidateOutput = "Content pack not found (no content/pack.yaml).";
            return;
        }

        ValidateOutput = StudyService.ValidateText(Settings.ContentFolder);
        LoadPack();
    }

    private void OpenContentFolder()
    {
        if (Directory.Exists(Settings.ContentFolder))
            ShellLaunch.Open(Settings.ContentFolder);
    }

    private void SetTheme(string theme)
    {
        Settings.Theme = theme;
        Settings.Save();
        App.ApplyTheme?.Invoke(theme);
        Raise(nameof(ThemeSystem));
        Raise(nameof(ThemeLight));
        Raise(nameof(ThemeDark));
    }

    private void Format(bool value, Action<bool> apply)
    {
        apply(value);
        Settings.Save();
        UpdateRunState();
    }

    private static void BrowseFolder(Action<string> apply)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder" };
        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
            apply(dialog.FolderName);
    }
}
