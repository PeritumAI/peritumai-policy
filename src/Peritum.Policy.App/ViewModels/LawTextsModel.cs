using System.Collections.ObjectModel;
using System.Text;
using Peritum.Policy.App.Services;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.App.ViewModels;

public sealed record LawSourceOption(string Id, string Title);

public sealed record LawUnitRow(string Id, string Label, string Heading, SourceUnit Unit);

public sealed record LawRequirementLink(string Id, string Title);

/// <summary>
/// Library › Law texts (backlog B2): the imported official texts, offline. Browse articles, annexes, recitals,
/// subcategories or risks; search finds paragraphs and points too. Shows which requirements quote the open unit.
/// </summary>
public sealed class LawTextsModel : Notify
{
    private const int MaxSearchResults = 300;
    private static readonly HashSet<string> BrowseKinds = ["article", "annex", "recital", "function", "category", "subcategory", "risk", "section"];

    private ContentPack? _pack;
    private LawSourceOption? _selectedSource;
    private LawUnitRow? _selectedUnit;
    private string _search = "";
    private string _detailTitle = "";
    private string _detailText = "";
    private string _resultLine = "";

    public LawTextsModel()
    {
        OpenOfficialCommand = new Relay(() =>
        {
            var url = Source?.Document.OfficialUrl;
            if (!string.IsNullOrWhiteSpace(url))
                ShellLaunch.Browse(url);
        }, () => Source is not null);
    }

    public ObservableCollection<LawSourceOption> Sources { get; } = [];
    public ObservableCollection<LawUnitRow> Units { get; } = [];
    public ObservableCollection<LawRequirementLink> QuotedBy { get; } = [];
    public Relay OpenOfficialCommand { get; }

    public bool HasSources => Sources.Count > 0;
    public bool HasDetail => _selectedUnit is not null;
    public bool HasQuotedBy => QuotedBy.Count > 0;

    public LawSourceOption? SelectedSource
    {
        get => _selectedSource;
        set
        {
            if (!Set(ref _selectedSource, value))
                return;
            SelectedUnit = null;
            Refill();
            Raise(nameof(Attribution));
            Raise(nameof(Edition));
            OpenOfficialCommand.Raise();
        }
    }

    public string Search
    {
        get => _search;
        set
        {
            if (Set(ref _search, value ?? ""))
                Refill();
        }
    }

    public LawUnitRow? SelectedUnit
    {
        get => _selectedUnit;
        set
        {
            if (!Set(ref _selectedUnit, value))
                return;
            ShowDetail();
            Raise(nameof(HasDetail));
        }
    }

    public string DetailTitle { get => _detailTitle; private set => Set(ref _detailTitle, value); }
    public string DetailText { get => _detailText; private set => Set(ref _detailText, value); }
    public string ResultLine { get => _resultLine; private set => Set(ref _resultLine, value); }
    public string Attribution => Source?.Document.Attribution ?? "";
    public string Edition => Source is null ? "" : $"{Source.Document.Edition} · retrieved {Source.Document.Retrieved}";

    private SourceBundle? Source => _pack?.Sources.FirstOrDefault(item => item.Folder == _selectedSource?.Id);

    public void Load(ContentPack? pack)
    {
        _pack = pack;
        Sources.Clear();
        foreach (var source in pack?.Sources ?? [])
            Sources.Add(new LawSourceOption(source.Folder, source.Document.Title));
        Raise(nameof(HasSources));
        SelectedSource = Sources.FirstOrDefault();
        Refill();
    }

    /// <summary>Opens the unit a requirement quotes (euaia:art-26-1 → EU AI Act, Article 26(1)).</summary>
    public bool Open(string requirementId)
    {
        var parts = requirementId.Split(':', 2);
        if (parts.Length != 2)
            return false;
        var option = Sources.FirstOrDefault(item => item.Id == parts[0]);
        var unit = _pack?.Sources.FirstOrDefault(item => item.Folder == parts[0])?.Find(parts[1]);
        if (option is null || unit is null)
            return false;
        SelectedSource = option;
        Search = "";
        SelectedUnit = Row(unit);
        return true;
    }

    private void Refill()
    {
        Units.Clear();
        var source = Source;
        if (source is null)
        {
            ResultLine = "";
            return;
        }

        var query = _search.Trim();
        var shown = 0;
        var matches = 0;
        foreach (var unit in source.Units)
        {
            var hit = query.Length == 0
                ? BrowseKinds.Contains(unit.Kind)
                : unit.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                  || unit.Text.Contains(query, StringComparison.OrdinalIgnoreCase)
                  || (unit.Heading?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
            if (!hit)
                continue;
            matches++;
            if (shown < MaxSearchResults || query.Length == 0)
            {
                Units.Add(Row(unit));
                shown++;
            }
        }

        ResultLine = query.Length == 0
            ? $"{Units.Count} items. Search finds paragraphs and points too."
            : matches > shown ? $"{matches} matches, showing the first {shown}." : $"{matches} matches.";
    }

    private static LawUnitRow Row(SourceUnit unit) => new(unit.Id, Label(unit), unit.Heading ?? "", unit);

    private static string Label(SourceUnit unit)
    {
        var parts = unit.Id.Split('-');
        return unit.Kind switch
        {
            "article" => "Article " + unit.Number,
            "paragraph" => $"Article {parts[1]}({unit.Number})",
            "point" when parts.Length >= 4 => $"Article {parts[1]}({parts[2]})({unit.Number})",
            "point" => $"Article {parts[1]}({unit.Number})",
            "annex" => "Annex " + unit.Number,
            "recital" => "Recital " + unit.Number,
            "example" => "Example " + unit.Id,
            "risk" => unit.Heading ?? unit.Id,
            "section" => string.IsNullOrEmpty(unit.Heading) ? unit.Number : unit.Number + " · " + unit.Heading,
            _ => unit.Id.Replace('-', ' '),
        };
    }

    private void ShowDetail()
    {
        QuotedBy.Clear();
        var unit = _selectedUnit?.Unit;
        if (unit is null)
        {
            DetailTitle = "";
            DetailText = "";
            Raise(nameof(HasQuotedBy));
            return;
        }

        DetailTitle = string.IsNullOrEmpty(unit.Heading) || unit.Kind == "risk" ? _selectedUnit!.Label : $"{_selectedUnit!.Label} · {unit.Heading}";
        var text = new StringBuilder();
        if (!string.IsNullOrEmpty(unit.Lead))
            text.Append(unit.Lead).Append('\n');
        text.Append(unit.Text);
        if (unit.Kind is "subcategory" or "category" or "function" && Source is { } source)
        {
            foreach (var child in source.Units.Where(item => item.Parent == unit.Id && item.Kind == "example"))
                text.Append("\n\nImplementation example ").Append(child.Id).Append(": ").Append(child.Text);
        }

        DetailText = text.ToString();
        var framework = _pack?.Frameworks.FirstOrDefault(item => item.Framework.Id == _selectedSource?.Id);
        foreach (var requirement in framework?.Requirements ?? [])
        {
            var suffix = requirement.Id.Split(':', 2).Last();
            if (suffix == unit.Id || suffix.StartsWith(unit.Id + "-", StringComparison.Ordinal) || unit.Id.StartsWith(suffix + "-", StringComparison.Ordinal))
                QuotedBy.Add(new LawRequirementLink(requirement.Id, requirement.Title));
        }

        Raise(nameof(HasQuotedBy));
    }
}
