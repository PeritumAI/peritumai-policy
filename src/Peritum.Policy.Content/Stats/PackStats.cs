using System.Globalization;
using System.Text;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Stats;

public static class PackStats
{
    public static string Format(ContentPack pack)
    {
        var requirements = pack.Frameworks.SelectMany(bundle => bundle.Requirements).ToArray();
        var clauses = pack.Policies.SelectMany(policy => policy.Sections).SelectMany(section => section.Clauses).ToArray();
        var mapped = pack.Mappings.Select(mapping => mapping.Requirement).ToHashSet(StringComparer.Ordinal);
        var statuses = requirements.Select(item => item.Status)
            .Concat(pack.Controls.Select(item => item.Status))
            .Concat(pack.Mappings.Select(item => item.Status))
            .Concat(pack.Policies.Select(item => item.Status).Where(status => status.Length > 0))
            .Concat(clauses.Select(item => item.Status))
            .Concat(pack.Risks.Select(item => item.Status))
            .Concat(pack.Evidence.Select(item => item.Status))
            .ToArray();

        var builder = new StringBuilder();
        builder.Append("pack: ").Append(pack.Info.Id).Append(' ').Append(pack.Info.Version).AppendLine();
        builder.Append("law_as_of: ").Append(pack.Info.LawAsOf).AppendLine();
        builder.Append("hash: ").Append(pack.Hash).AppendLine();
        Line(builder, "frameworks", pack.Frameworks.Count);
        Line(builder, "requirements", requirements.Length);
        Line(builder, "controls", pack.Controls.Count);
        Line(builder, "mappings", pack.Mappings.Count);
        builder.Append("mapping_coverage: ")
            .Append(requirements.Count(item => mapped.Contains(item.Id)).ToString(CultureInfo.InvariantCulture))
            .Append('/')
            .Append(requirements.Length.ToString(CultureInfo.InvariantCulture))
            .AppendLine();
        Line(builder, "policies", pack.Policies.Count);
        Line(builder, "clauses", clauses.Length);
        Line(builder, "risks", pack.Risks.Count);
        Line(builder, "evidence", pack.Evidence.Count);
        Line(builder, "verify_flags", CountVerify(pack));
        Line(builder, "status_draft", statuses.Count(status => status == Schema.Draft));
        Line(builder, "status_reviewed", statuses.Count(status => status == Schema.Reviewed));
        Line(builder, "status_approved", statuses.Count(status => status == Schema.Approved));

        foreach (var bundle in pack.Frameworks.OrderBy(bundle => bundle.Framework.Id, StringComparer.Ordinal))
        {
            var reqs = bundle.Requirements;
            var covered = reqs.Count(item => mapped.Contains(item.Id));
            builder.Append("framework ").Append(bundle.Framework.Id)
                .Append(" requirements=").Append(reqs.Count.ToString(CultureInfo.InvariantCulture))
                .Append(" draft=").Append(reqs.Count(item => item.Status == Schema.Draft).ToString(CultureInfo.InvariantCulture))
                .Append(" reviewed=").Append(reqs.Count(item => item.Status == Schema.Reviewed).ToString(CultureInfo.InvariantCulture))
                .Append(" approved=").Append(reqs.Count(item => item.Status == Schema.Approved).ToString(CultureInfo.InvariantCulture))
                .Append(" mapped=").Append(covered.ToString(CultureInfo.InvariantCulture))
                .Append(" complete=").Append(bundle.Framework.Complete ? "true" : "false")
                .AppendLine();
        }

        return builder.ToString();
    }

    public static string FormatValidation(ContentPack pack, IReadOnlyList<ValidationError> errors)
    {
        var builder = new StringBuilder();
        builder.Append("pack: ").Append(pack.Info.Id).Append(' ').Append(pack.Info.Version).AppendLine();
        builder.Append("hash: ").Append(pack.Hash).AppendLine();
        builder.Append("errors: ").Append(errors.Count.ToString(CultureInfo.InvariantCulture)).AppendLine();
        foreach (var error in errors)
        {
            builder.Append(error.File).Append(" | ").Append(error.Id).Append(" | ").Append(error.Message).AppendLine();
        }

        return builder.ToString();
    }

    private static int CountVerify(ContentPack pack)
    {
        var count = 0;
        foreach (var bundle in pack.Frameworks)
        {
            count += bundle.Timeline.Count(entry => entry.Verify);
            foreach (var requirement in bundle.Requirements)
                count += Flag(requirement.Verify) + requirement.Sources.Count(source => source.Verify);
        }

        foreach (var control in pack.Controls)
            count += Flag(control.Verify) + control.Sources.Count(source => source.Verify);
        foreach (var mapping in pack.Mappings)
            count += Flag(mapping.Verify);
        foreach (var policy in pack.Policies)
        {
            count += Flag(policy.Verify);
            count += policy.Sections.SelectMany(section => section.Clauses).Count(clause => clause.Verify);
        }

        foreach (var risk in pack.Risks)
            count += Flag(risk.Verify) + risk.Sources.Count(source => source.Verify);
        foreach (var item in pack.Evidence)
            count += Flag(item.Verify) + item.Sources.Count(source => source.Verify);
        return count;
    }

    private static int Flag(bool verify) => verify ? 1 : 0;

    private static void Line(StringBuilder builder, string name, int value) =>
        builder.Append(name).Append(": ").Append(value.ToString(CultureInfo.InvariantCulture)).AppendLine();
}
