using System.Globalization;
using System.Net;
using System.Text;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Markdown;
using Scriban.Runtime;

namespace Peritum.Policy.Render.Html;

public static class HtmlFns
{
    public static string Text(object? value) => WebUtility.HtmlEncode(value?.ToString() ?? "");

    public static string Md(object? markdown) => MarkdownBlocks.ToHtml(markdown?.ToString());

    public static string HeatClass(int likelihood, int impact)
    {
        var score = likelihood * impact;
        if (score >= 20)
            return "c-danger";
        if (score >= 10)
            return "c-warn";
        if (score >= 5)
            return "c-sec";
        return "c-ok";
    }

    public static string Chip(string kind, object? value, object? extra = null)
    {
        var token = value?.ToString() ?? "";
        var second = extra?.ToString() ?? "";
        return kind switch
        {
            "tier" => Tier(token, second),
            "applicability" => Applicability(token),
            "gap" or "control" => Control(token),
            "band" => Band(token),
            "content" => Content(token),
            "temporal" => Temporal(token),
            "type" => TypeChip(token),
            "verify" => token is "true" or "True" ? ChipHtml("c-warn", "E7C1", "Verify source") : "",
            "differ" => token is "true" or "True" ? ChipHtml("c-acc", "E8AB", "You differ") : "",
            "fictional" => token is "true" or "True" ? ChipHtml("c-neu", "E8F1", OutputCopy.Fictional) : "",
            _ => "",
        };
    }

    public static string Heat(object? rows, string map)
    {
        if (rows is not ScriptArray list)
            return "";

        var builder = new StringBuilder();
        builder.Append("<div class=\"hm\">");
        foreach (var rowObject in list)
        {
            if (rowObject is not ScriptObject row)
                continue;
            builder.Append("<div class=\"ax\">").Append(Number(row["impact"])).Append("</div>");
            if (row["cells"] is not ScriptArray cells)
                continue;
            foreach (var cellObject in cells)
            {
                if (cellObject is not ScriptObject cell)
                    continue;
                var likelihood = Number(cell["likelihood"]);
                var impact = Number(cell["impact"]);
                var count = Number(cell["count"]);
                builder.Append("<div class=\"").Append(HeatClass(likelihood, impact)).Append(" heat-cell\" data-map=\"")
                    .Append(WebUtility.HtmlEncode(map))
                    .Append("\" data-l=\"").Append(likelihood.ToString(CultureInfo.InvariantCulture))
                    .Append("\" data-i=\"").Append(impact.ToString(CultureInfo.InvariantCulture))
                    .Append("\" style=\"opacity:").Append(count > 0 ? "1" : "0.35").Append("\">");
                if (count > 0)
                    builder.Append(count.ToString(CultureInfo.InvariantCulture));
                builder.Append("</div>");
            }
        }

        builder.Append("<div class=\"ax\"></div>");
        for (var axis = 1; axis <= 5; axis++)
            builder.Append("<div class=\"ax\">").Append(axis.ToString(CultureInfo.InvariantCulture)).Append("</div>");
        builder.Append("</div>");
        return builder.ToString();
    }

    public static string Footer(string disclaimer, string packId, string version, string hash, string asOf, bool fictional, bool draft)
    {
        var builder = new StringBuilder();
        builder.Append("<div class=\"foot\">");
        builder.Append(WebUtility.HtmlEncode(disclaimer));
        builder.Append(" · Pack <span class=\"mono\">");
        builder.Append(WebUtility.HtmlEncode(packId));
        builder.Append(' ');
        builder.Append(WebUtility.HtmlEncode(version));
        builder.Append(' ');
        builder.Append(WebUtility.HtmlEncode(hash));
        builder.Append("</span> · as of ");
        builder.Append(WebUtility.HtmlEncode(asOf));
        if (fictional)
            builder.Append(" · ").Append(ChipHtml("c-neu", "E8F1", OutputCopy.Fictional));
        if (draft)
            builder.Append("<br>").Append(WebUtility.HtmlEncode(OutputCopy.Draft));
        builder.Append("<br>").Append(WebUtility.HtmlEncode(OutputCopy.Privacy));
        builder.Append("</div>");
        return builder.ToString();
    }

    private static string Tier(string tier, string confidence)
    {
        if (confidence == "needs_review")
            return ChipHtml("c-acc", "E897", "Needs review");
        return tier switch
        {
            "prohibited" => ChipHtml("c-danger", "E733", "Prohibited"),
            "high" => ChipHtml("c-warn", "E7BA", "High-risk"),
            "limited" => ChipHtml("c-sec", "E946", "Transparency"),
            "minimal" => ChipHtml("c-neu", "E8FB", "Minimal"),
            "out_of_scope" => ChipHtml("c-neu", "E738", "Not applicable"),
            _ => "",
        };
    }

    private static string Applicability(string result) => result switch
    {
        "mandatory" => ChipHtml("c-acc", "E8F1", "Applies"),
        "voluntary" => ChipHtml("c-neu", "E8F1", "Chosen"),
        "not_applicable" => ChipHtml("c-neu", "E738", "Not applicable"),
        "needs_review" => ChipHtml("c-acc", "E897", "Needs review"),
        _ => "",
    };

    private static string Control(string status) => status switch
    {
        "met" or "implemented" => ChipHtml("c-ok", "E8FB", "Met"),
        "partial" => ChipHtml("c-warn", "E91A", "Partial"),
        "gap" or "none" => ChipHtml("c-danger", "E711", "Gap"),
        "needs_review" => ChipHtml("c-acc", "E897", "Needs review"),
        _ => "",
    };

    private static string Band(string band) => band switch
    {
        "Critical" => ChipHtml("c-danger", "E733", "Critical"),
        "High" => ChipHtml("c-warn", "E7BA", "High"),
        "Medium" => ChipHtml("c-sec", "E946", "Medium"),
        "Low" => ChipHtml("c-ok", "E8FB", "Low"),
        _ => "",
    };

    private static string Content(string status) => status switch
    {
        "draft" => ChipHtml("c-neu", "E70F", "Draft"),
        "reviewed" => ChipHtml("c-sec", "E890", "Reviewed"),
        "approved" => ChipHtml("c-ok", "E73E", "Approved"),
        _ => "",
    };

    private static string Temporal(string temporal) => temporal switch
    {
        "in_force" => ChipHtml("c-sec", "E946", "In force"),
        "upcoming" => ChipHtml("c-warn", "E7BA", "Upcoming"),
        _ => "",
    };

    private static string TypeChip(string type) => type switch
    {
        "law" => ChipHtml("c-acc", "E8F1", "Law"),
        "standard" => ChipHtml("c-neu", "E8F1", "Standard"),
        "framework" => ChipHtml("c-neu", "E8F1", "Framework"),
        "criteria" => ChipHtml("c-neu", "E8F1", "Criteria"),
        "principles" => ChipHtml("c-neu", "E8F1", "Principles"),
        _ => "",
    };

    private static string ChipHtml(string tone, string icon, string label) =>
        "<span class=\"chip " + tone + "\"><i>&#x" + icon + ";</i>" + WebUtility.HtmlEncode(label) + "</span>";

    private static int Number(object? value) => value switch
    {
        int number => number,
        long number => (int)number,
        _ => int.TryParse(value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0,
    };
}
