using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Risk;

namespace Peritum.Policy.App.ViewModels;

public sealed class ChipModel
{
    public ChipModel(string text, string tone, string glyph)
    {
        Text = text;
        Tone = tone;
        Glyph = glyph;
    }

    public string Text { get; }
    public string Tone { get; }
    public string Glyph { get; }
}

public static class Glyphs
{
    public const string Blocked = "\uE733";
    public const string Warning = "\uE7BA";
    public const string Info = "\uE946";
    public const string Accept = "\uE8FB";
    public const string Remove = "\uE738";
    public const string Help = "\uE897";
    public const string Library = "\uE8F1";
    public const string Cancel = "\uE711";
    public const string Edit = "\uE70F";
    public const string View = "\uE890";
    public const string Completed = "\uE930";
    public const string Flag = "\uE7C1";
    public const string Switch = "\uE8AB";
    public const string Half = "\uE73A";
    public const string Home = "\uE80F";
    public const string Chart = "\uE9D2";
    public const string Robot = "\uE99A";
    public const string Document = "\uE8A5";
    public const string Checklist = "\uE9D5";
    public const string Reading = "\uE736";
    public const string Settings = "\uE713";
}

public static class Chips
{
    public static ChipModel Tier(string tier, string confidence)
    {
        if (confidence == Schema.Confidences[1])
            return new ChipModel("Needs review", "accent", Glyphs.Help);
        return tier switch
        {
            "prohibited" => new ChipModel("Prohibited", "danger", Glyphs.Blocked),
            "high" => new ChipModel("High-risk", "warning", Glyphs.Warning),
            "limited" => new ChipModel("Transparency", "secondary", Glyphs.Info),
            "minimal" => new ChipModel("Minimal", "neutral", Glyphs.Accept),
            "out_of_scope" => new ChipModel("Not applicable", "neutral", Glyphs.Remove),
            _ => new ChipModel(Pretty(tier), "neutral", Glyphs.Help)
        };
    }

    public static ChipModel Applicability(string result) => result switch
    {
        "mandatory" => new ChipModel("Applies", "accent", Glyphs.Library),
        "voluntary" => new ChipModel("Chosen", "neutral", Glyphs.Library),
        "not_applicable" => new ChipModel("Not applicable", "neutral", Glyphs.Remove),
        "needs_review" => new ChipModel("Needs review", "accent", Glyphs.Help),
        _ => new ChipModel(Pretty(result), "neutral", Glyphs.Help)
    };

    public static ChipModel Gap(string status) => status switch
    {
        "met" or "implemented" => new ChipModel("Met", "success", Glyphs.Accept),
        "partial" => new ChipModel("Partial", "warning", Glyphs.Half),
        "gap" or "none" => new ChipModel("Gap", "danger", Glyphs.Cancel),
        "needs_review" => new ChipModel("Needs review", "accent", Glyphs.Help),
        _ => new ChipModel(Pretty(status), "neutral", Glyphs.Help)
    };

    public static ChipModel Band(string band) => band switch
    {
        "Critical" => new ChipModel("Critical", "danger", Glyphs.Blocked),
        "High" => new ChipModel("High", "warning", Glyphs.Warning),
        "Medium" => new ChipModel("Medium", "secondary", Glyphs.Info),
        "Low" => new ChipModel("Low", "success", Glyphs.Accept),
        _ => new ChipModel(band.Length == 0 ? "No band" : band, "neutral", Glyphs.Help)
    };

    public static string ToneForBand(string band) => band switch
    {
        "Critical" => "danger",
        "High" => "warning",
        "Medium" => "secondary",
        "Low" => "success",
        _ => "neutral"
    };

    public static string ToneForScore(int likelihood, int impact) =>
        ToneForBand(RiskEngine.Band(likelihood * impact));

    public static ChipModel ContentStatus(string status) => status switch
    {
        "draft" => new ChipModel("Draft", "neutral", Glyphs.Edit),
        "reviewed" => new ChipModel("Reviewed", "secondary", Glyphs.View),
        "approved" => new ChipModel("Approved", "success", Glyphs.Completed),
        _ => new ChipModel(Pretty(status), "neutral", Glyphs.Help)
    };

    public static ChipModel Verify() => new("Verify source", "warning", Glyphs.Flag);

    public static ChipModel Differ() => new("You differ", "accent", Glyphs.Switch);

    public static ChipModel Temporal(string temporal) => temporal switch
    {
        "in_force" => new ChipModel("In force", "success", Glyphs.Accept),
        "upcoming" => new ChipModel("Upcoming", "warning", Glyphs.Flag),
        _ => new ChipModel(Pretty(temporal), "neutral", Glyphs.Info)
    };

    public static ChipModel FrameworkType(string type) => new(Pretty(type), "neutral", Glyphs.Library);

    public static string Pretty(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";
        var text = value.Replace('_', ' ').Trim();
        if (text.Length == 0)
            return "";
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
