using System.Globalization;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.App.ViewModels;

public sealed class ObligationRow
{
    public ObligationRow(StudyObligation item)
    {
        Item = item;
        Temporal = Chips.Temporal(item.Temporal);
        Gap = Chips.Gap(item.Gap);
        Content = Chips.ContentStatus(item.ContentStatus);
        Verify = item.Verify || item.MappingVerify ? Chips.Verify() : null;
        Ref = item.Ref.Length == 0 ? item.RequirementId : item.Ref;
    }

    public StudyObligation Item { get; }
    public ChipModel Temporal { get; }
    public ChipModel Gap { get; }
    public ChipModel Content { get; }
    public ChipModel? Verify { get; }
    public string Ref { get; }
    public bool HasVerify => Verify is not null;
}

public sealed class SystemRowModel : Notify
{
    private bool _open;

    public SystemRowModel(StudySystem system, IReadOnlyList<ObligationRow> obligations)
    {
        System = system;
        Tier = Chips.Tier(system.Tier, system.Confidence);
        Glyph = Tier.Glyph;
        Tone = Tier.Tone;
        Obligations = obligations;
        Transparency = system.Transparency.Count == 0 ? "" : string.Join(", ", system.Transparency.Select(Chips.Pretty));
        Gpai = system.Gpai.Count == 0 ? "" : string.Join(", ", system.Gpai.Select(Chips.Pretty));
    }

    public StudySystem System { get; }
    public ChipModel Tier { get; }
    public string Glyph { get; }
    public string Tone { get; }
    public IReadOnlyList<ObligationRow> Obligations { get; }
    public string Transparency { get; }
    public string Gpai { get; }
    public bool HasTransparency => Transparency.Length > 0;
    public bool HasGpai => Gpai.Length > 0;

    public bool Open
    {
        get => _open;
        set => Set(ref _open, value);
    }
}

public sealed class FrameworkRowModel : Notify
{
    private bool _open;

    public FrameworkRowModel(StudyFramework item, IReadOnlyList<ObligationRow> obligations)
    {
        Item = item;
        Chip = Chips.Applicability(item.Result);
        Type = Chips.FrameworkType(item.Type);
        Obligations = obligations;
        Coverage = item.Met.ToString(CultureInfo.InvariantCulture) + " met, " +
                   item.Partial.ToString(CultureInfo.InvariantCulture) + " partial, " +
                   item.Gap.ToString(CultureInfo.InvariantCulture) + " gaps out of " +
                   item.Total.ToString(CultureInfo.InvariantCulture) + " requirements.";
    }

    public StudyFramework Item { get; }
    public ChipModel Chip { get; }
    public ChipModel Type { get; }
    public IReadOnlyList<ObligationRow> Obligations { get; }
    public string Coverage { get; }

    public bool Open
    {
        get => _open;
        set => Set(ref _open, value);
    }
}

public sealed class ClauseModel
{
    public ClauseModel(StudyClause clause)
    {
        Clause = clause;
        Status = Chips.ContentStatus(clause.Status);
        Verify = clause.Verify ? Chips.Verify() : null;
        var controls = clause.Implements.Count == 0 ? "No controls" : string.Join(", ", clause.Implements);
        var sources = clause.Sources.Count == 0 ? "No sources" : string.Join(", ", clause.Sources);
        Hover = "Controls: " + controls + "\nSources: " + sources;
        Implements = controls;
        Sources = sources;
    }

    public StudyClause Clause { get; }
    public ChipModel Status { get; }
    public ChipModel? Verify { get; }
    public bool HasVerify => Verify is not null;
    public string Hover { get; }
    public string Implements { get; }
    public string Sources { get; }
}

public sealed class SectionModel
{
    public SectionModel(string heading, IReadOnlyList<ClauseModel> clauses)
    {
        Heading = heading;
        Clauses = clauses;
    }

    public string Heading { get; }
    public IReadOnlyList<ClauseModel> Clauses { get; }
}

public sealed class PolicyModel
{
    public PolicyModel(StudyPolicy policy)
    {
        Policy = policy;
        Status = Chips.ContentStatus(policy.Status);
        Verify = policy.Verify ? Chips.Verify() : null;
        Sections = policy.Sections.Select(section => new SectionModel(
            section.Heading,
            section.Clauses.Select(clause => new ClauseModel(clause)).ToArray())).ToArray();
    }

    public StudyPolicy Policy { get; }
    public ChipModel Status { get; }
    public ChipModel? Verify { get; }
    public bool HasVerify => Verify is not null;
    public IReadOnlyList<SectionModel> Sections { get; }
    public string CountText => Policy.ClauseCount.ToString(CultureInfo.InvariantCulture) + " clauses";
}

public sealed class ControlRowModel : Notify
{
    private bool _open;

    public ControlRowModel(StudyControlRow row)
    {
        Row = row;
        Status = Chips.Gap(row.Status);
        Content = Chips.ContentStatus(row.ContentStatus);
        Verify = row.Verify ? Chips.Verify() : null;
        Frameworks = row.Frameworks;
        FrameworkText = row.Frameworks.Count == 0 ? "None" : string.Join(", ", row.Frameworks);
        EvidenceText = row.Evidence.Count.ToString(CultureInfo.InvariantCulture);
        Requirements = row.Requirements.Count == 0 ? "None" : string.Join(", ", row.Requirements);
        EvidenceList = row.Evidence.Count == 0 ? "None" : string.Join(", ", row.Evidence);
    }

    public StudyControlRow Row { get; }
    public ChipModel Status { get; }
    public ChipModel Content { get; }
    public ChipModel? Verify { get; }
    public bool HasVerify => Verify is not null;
    public IReadOnlyList<string> Frameworks { get; }
    public string FrameworkText { get; }
    public string EvidenceText { get; }
    public string Requirements { get; }
    public string EvidenceList { get; }
    public string DomainLabel => Chips.Pretty(Row.Domain);

    public bool Open
    {
        get => _open;
        set => Set(ref _open, value);
    }
}

public sealed class RiskRowModel : Notify
{
    private bool _open;

    public RiskRowModel(StudyRiskRow row)
    {
        Row = row;
        Inherent = Chips.Band(row.InherentBand);
        Residual = Chips.Band(row.ResidualBand);
        Effective = Chips.Band(row.EffectiveBand);
        Differ = row.Disagreement ? Chips.Differ() : null;
        Scores = Score(row.InherentScore) + " → " + Score(row.ResidualScore) + " → " + Score(row.EffectiveScore);
        Subject = string.IsNullOrEmpty(row.SystemId) ? row.RiskId : row.RiskId + " · " + row.SystemId;
    }

    public StudyRiskRow Row { get; }
    public ChipModel Inherent { get; }
    public ChipModel Residual { get; }
    public ChipModel Effective { get; }
    public ChipModel? Differ { get; }
    public bool HasDiffer => Differ is not null;
    public string Scores { get; }
    public string Subject { get; }

    public bool Open
    {
        get => _open;
        set => Set(ref _open, value);
    }

    public bool Matches(int? likelihood, int? impact, string source)
    {
        if (likelihood is null || impact is null)
            return true;
        if (source == "effective")
            return Row.EffectiveLikelihood == likelihood && Row.EffectiveImpact == impact;
        return Row.ResidualLikelihood == likelihood && Row.ResidualImpact == impact;
    }

    private static string Score(int? score) => score?.ToString(CultureInfo.InvariantCulture) ?? "–";
}

public sealed class HeatCellModel : Notify
{
    private bool _selected;

    public HeatCellModel(string source, int likelihood, int impact, int count)
    {
        Source = source;
        Likelihood = likelihood;
        Impact = impact;
        Count = count;
        Tone = Chips.ToneForScore(likelihood, impact);
        var band = Peritum.Policy.Core.Risk.RiskEngine.Band(likelihood * impact);
        var label = source == "effective" ? "Effective" : "Engine residual";
        AccessibleName = label + ", impact " + impact.ToString(CultureInfo.InvariantCulture) +
                         ", likelihood " + likelihood.ToString(CultureInfo.InvariantCulture) +
                         ", " + band + ", " + count.ToString(CultureInfo.InvariantCulture) + " risks";
    }

    public string Source { get; }
    public int Likelihood { get; }
    public int Impact { get; }
    public int Count { get; }
    public string CountText => Count.ToString(CultureInfo.InvariantCulture);
    public string Tone { get; }
    public string AccessibleName { get; }

    public bool Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }
}

public sealed class HeatRowModel
{
    public HeatRowModel(int impact, IReadOnlyList<HeatCellModel> cells)
    {
        Impact = impact.ToString(CultureInfo.InvariantCulture);
        Cells = cells;
    }

    public string Impact { get; }
    public IReadOnlyList<HeatCellModel> Cells { get; }
}

public sealed class ReviewRow
{
    public ReviewRow(StudyReviewItem item)
    {
        Item = item;
        Kind = Chips.Pretty(item.Kind);
    }

    public StudyReviewItem Item { get; }
    public string Kind { get; }
    public bool HasFile => Item.SourceFile.Length > 0;
}

public sealed class QueueItem
{
    public QueueItem(string kind, string id, string title, string status, bool verify, string? note, string sourceFile, string idKey)
    {
        Kind = kind;
        Id = id;
        Title = title;
        Status = status;
        Verify = verify;
        Note = note ?? "";
        SourceFile = sourceFile;
        IdKey = idKey;
        StatusChip = status.Length == 0 ? null : Chips.ContentStatus(status);
        VerifyChip = verify ? Chips.Verify() : null;
        CanMark = status == Schema.Draft;
    }

    public string Kind { get; }
    public string Id { get; }
    public string Title { get; }
    public string Status { get; }
    public bool Verify { get; }
    public string Note { get; }
    public string SourceFile { get; }
    public string IdKey { get; }
    public ChipModel? StatusChip { get; }
    public ChipModel? VerifyChip { get; }
    public bool HasStatus => StatusChip is not null;
    public bool HasVerify => VerifyChip is not null;
    public bool CanMark { get; }
}

public sealed class CrossNode
{
    public CrossNode(string id, string title, string framework, IReadOnlyList<string> controls)
    {
        Id = id;
        Title = title;
        Framework = framework;
        Controls = controls;
    }

    public string Id { get; }
    public string Title { get; }
    public string Framework { get; }
    public IReadOnlyList<string> Controls { get; }
    public string Label => Framework.Length == 0 ? Id : Id + " · " + Framework;
}

public sealed class LibraryRow
{
    public LibraryRow(string id, string title, string detail, ChipModel? chip)
    {
        Id = id;
        Title = title;
        Detail = detail;
        Chip = chip;
    }

    public string Id { get; }
    public string Title { get; }
    public string Detail { get; }
    public ChipModel? Chip { get; }
    public bool HasChip => Chip is not null;
}
