using System.Globalization;
using System.Text;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Render.Markdown;

public static class PolicyMarkdown
{
    public static string Render(StudyReport report, StudyPolicy policy)
    {
        var builder = new StringBuilder();
        builder.Append("# ").Append(policy.Title).Append('\n');
        builder.Append('\n');
        builder.Append("**Policy ID:** ").Append(policy.Id).Append('\n');
        builder.Append('\n');
        builder.Append("**Company:** ").Append(report.CompanyName).Append('\n');
        builder.Append('\n');
        builder.Append("| Owner | Version | Effective date | Review cycle | Status | Content pack |\n");
        builder.Append("| --- | --- | --- | --- | --- | --- |\n");
        builder.Append("| ")
            .Append(Cell(policy.Owner))
            .Append(" | ")
            .Append(Cell(report.PackVersion))
            .Append(" | ")
            .Append(Cell(report.AsOf))
            .Append(" | ")
            .Append(Cell(Cycle(policy.ReviewCycleMonths)))
            .Append(" | ")
            .Append(Cell(Labels.Content(policy.Status)))
            .Append(" | ")
            .Append(Cell(report.PackId + " " + report.PackVersion + " " + report.PackHash))
            .Append(" |\n");
        builder.Append('\n');
        if (policy.Verify)
        {
            builder.Append("**Verify source:** ").Append(policy.VerifyNote.Length == 0 ? "Verify source." : policy.VerifyNote).Append('\n');
            builder.Append('\n');
        }

        foreach (var section in policy.Sections)
        {
            builder.Append("## ").Append(section.Heading).Append('\n');
            builder.Append('\n');
            foreach (var clause in section.Clauses)
            {
                builder.Append("### ").Append(clause.Id);
                if (clause.SystemId.Length > 0)
                    builder.Append(" · ").Append(clause.SystemId);
                builder.Append(" · ").Append(Labels.Content(clause.Status));
                if (clause.Verify)
                    builder.Append(" · Verify source");
                builder.Append('\n');
                builder.Append('\n');
                builder.Append(clause.Text).Append('\n');
                builder.Append('\n');
                if (clause.Implements.Count > 0)
                {
                    builder.Append("Implements: ").Append(string.Join(", ", clause.Implements)).Append('\n');
                    builder.Append('\n');
                }

                if (clause.Sources.Count > 0)
                {
                    builder.Append("Sources: ").Append(string.Join(", ", clause.Sources)).Append('\n');
                    builder.Append('\n');
                }
            }
        }

        builder.Append(OutputCopy.Disclaimer).Append('\n');
        builder.Append('\n');
        builder.Append("Pack ").Append(report.PackId).Append(' ').Append(report.PackVersion).Append(' ').Append(report.PackHash);
        builder.Append(" · as of ").Append(report.AsOf).Append('\n');
        return builder.ToString();
    }

    private static string Cycle(int? months) =>
        months is int value ? value.ToString(CultureInfo.InvariantCulture) + " months" : "";

    private static string Cell(string? value) => (value ?? "").Replace("|", "/", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
}
