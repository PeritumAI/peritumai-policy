using System.Text;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tools;

/// <summary>
/// One requirement, the controls it maps to, and requirements in other frameworks that share those controls.
/// </summary>
public static class CrosswalkReport
{
    public static bool TryFormat(ContentPack pack, string requirementId, out string text, out string error)
    {
        text = "";
        error = "";
        if (string.IsNullOrWhiteSpace(requirementId))
        {
            error = "requirement id is required.";
            return false;
        }

        var id = requirementId.Trim();
        Requirement? requirement = null;
        foreach (var bundle in pack.Frameworks)
        {
            foreach (var item in bundle.Requirements)
            {
                if (!string.Equals(item.Id, id, StringComparison.Ordinal))
                    continue;
                requirement = item;
                break;
            }

            if (requirement is not null)
                break;
        }

        if (requirement is null)
        {
            error = "Unknown requirement '" + id + "'.";
            return false;
        }

        ControlMapping? mapping = null;
        foreach (var item in pack.Mappings)
        {
            if (!string.Equals(item.Requirement, id, StringComparison.Ordinal))
                continue;
            mapping = item;
            break;
        }

        var controls = (mapping?.Controls ?? []).OrderBy(control => control, StringComparer.Ordinal).ToArray();
        var sourceFramework = Prefix(id);
        var builder = new StringBuilder();
        builder.Append("requirement: ").Append(id).AppendLine();
        builder.Append("title: ").Append(requirement.Title).AppendLine();
        if (controls.Length == 0)
        {
            builder.AppendLine("controls: none");
            text = builder.ToString();
            return true;
        }

        foreach (var control in controls)
        {
            builder.Append(control).AppendLine();
            var others = OtherRequirements(pack, id, sourceFramework, control);
            if (others.Count == 0)
            {
                builder.AppendLine("  none");
                continue;
            }

            foreach (var other in others)
            {
                builder.Append("  ").Append(other.Id)
                    .Append(" | ").Append(other.Framework)
                    .Append(" | ").Append(other.Title)
                    .AppendLine();
            }
        }

        text = builder.ToString();
        return true;
    }

    private static List<OtherRequirement> OtherRequirements(ContentPack pack, string sourceId, string sourceFramework, string control)
    {
        var list = new List<OtherRequirement>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mapping in pack.Mappings.OrderBy(item => item.Requirement, StringComparer.Ordinal))
        {
            if (string.Equals(mapping.Requirement, sourceId, StringComparison.Ordinal))
                continue;
            if (!mapping.Controls.Contains(control, StringComparer.Ordinal))
                continue;
            var framework = Prefix(mapping.Requirement);
            if (framework.Length == 0 || string.Equals(framework, sourceFramework, StringComparison.Ordinal))
                continue;
            if (!seen.Add(mapping.Requirement))
                continue;

            var title = "";
            foreach (var bundle in pack.Frameworks)
            {
                foreach (var requirement in bundle.Requirements)
                {
                    if (!string.Equals(requirement.Id, mapping.Requirement, StringComparison.Ordinal))
                        continue;
                    title = requirement.Title;
                    break;
                }

                if (title.Length > 0)
                    break;
            }

            list.Add(new OtherRequirement(mapping.Requirement, framework, title));
        }

        list.Sort(static (left, right) =>
        {
            var byFramework = string.CompareOrdinal(left.Framework, right.Framework);
            return byFramework != 0 ? byFramework : string.CompareOrdinal(left.Id, right.Id);
        });
        return list;
    }

    private static string Prefix(string id)
    {
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 ? id[..colon] : "";
    }

    private readonly record struct OtherRequirement(string Id, string Framework, string Title);
}
