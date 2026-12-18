using System.Globalization;
using System.Text;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tools;

/// <summary>
/// Draft items and items flagged verify, for the human reviewer.
/// Items with no reviewed_on come first. Dated items follow, oldest date first.
/// </summary>
public static class ReviewQueue
{
    public static bool TryList(ContentPack pack, string? framework, out IReadOnlyList<ReviewQueueItem> items, out string error)
    {
        items = [];
        error = "";
        var filter = string.IsNullOrWhiteSpace(framework) ? "" : framework.Trim();
        if (filter.Length > 0 && !KnownFramework(pack, filter))
        {
            error = "Unknown framework '" + filter + "'.";
            return false;
        }

        var controlFrameworks = ControlFrameworks(pack);
        var list = new List<ReviewQueueItem>();
        foreach (var bundle in pack.Frameworks)
        {
            var frameworkId = bundle.Framework.Id.Length > 0 ? bundle.Framework.Id : bundle.Folder;
            foreach (var requirement in bundle.Requirements)
            {
                var verify = requirement.Verify || AnyVerify(requirement.Sources);
                if (!Queued(requirement.Status, verify))
                    continue;
                Add(list, "requirement", requirement.Id, requirement.Status, verify, requirement.ReviewedOn, frameworkId, requirement.SourceFile, Note(requirement.Verify, requirement.VerifyNote, requirement.Sources), filter);
            }

            foreach (var entry in bundle.Timeline)
            {
                if (!entry.Verify)
                    continue;
                Add(list, "timeline", entry.Id, "", true, "", frameworkId, entry.SourceFile, entry.VerifyNote ?? "", filter);
            }
        }

        foreach (var control in pack.Controls)
        {
            var verify = control.Verify || AnyVerify(control.Sources);
            if (!Queued(control.Status, verify))
                continue;
            controlFrameworks.TryGetValue(control.Id, out var frameworks);
            Add(list, "control", control.Id, control.Status, verify, control.ReviewedOn, Join(frameworks), control.SourceFile, Note(control.Verify, control.VerifyNote, control.Sources), filter);
        }

        foreach (var mapping in pack.Mappings)
        {
            var verify = mapping.Verify;
            if (!Queued(mapping.Status, verify))
                continue;
            Add(list, "mapping", mapping.Requirement, mapping.Status, verify, mapping.ReviewedOn, Prefix(mapping.Requirement), mapping.SourceFile, mapping.Verify ? mapping.VerifyNote ?? "" : "", filter);
        }

        foreach (var policy in pack.Policies)
        {
            var policyFrameworks = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var clause in policy.Sections.SelectMany(section => section.Clauses))
            {
                var clauseFrameworks = FrameworksOf(clause.Sources);
                foreach (var id in clauseFrameworks)
                    policyFrameworks.Add(id);
                var verify = clause.Verify;
                if (!Queued(clause.Status, verify))
                    continue;
                Add(list, "clause", clause.Id, clause.Status, verify, clause.ReviewedOn, Join(clauseFrameworks), policy.SourceFile, clause.Verify ? clause.VerifyNote ?? "" : "", filter);
            }

            if (Queued(policy.Status, policy.Verify))
                Add(list, "policy", policy.Id, policy.Status, policy.Verify, "", Join(policyFrameworks), policy.SourceFile, policy.Verify ? policy.VerifyNote ?? "" : "", filter);
        }

        foreach (var risk in pack.Risks)
        {
            var verify = risk.Verify || AnyVerify(risk.Sources);
            if (!Queued(risk.Status, verify))
                continue;
            Add(list, "risk", risk.Id, risk.Status, verify, risk.ReviewedOn, Join(FrameworksOf(risk.Frameworks)), risk.SourceFile, Note(risk.Verify, risk.VerifyNote, risk.Sources), filter);
        }

        foreach (var item in pack.Evidence)
        {
            var verify = item.Verify || AnyVerify(item.Sources);
            if (!Queued(item.Status, verify))
                continue;
            var frameworks = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var control in item.Controls)
            {
                if (!controlFrameworks.TryGetValue(control, out var ids))
                    continue;
                foreach (var id in ids)
                    frameworks.Add(id);
            }

            Add(list, "evidence", item.Id, item.Status, verify, "", Join(frameworks), item.SourceFile, Note(item.Verify, item.VerifyNote, item.Sources), filter);
        }

        foreach (var set in pack.Applicability)
        {
            foreach (var rule in set.Rules)
            {
                if (!rule.Verify)
                    continue;
                Add(list, "applicability", rule.Id, "", true, "", set.Id, rule.SourceFile, rule.VerifyNote ?? "", filter);
            }
        }

        foreach (var rule in pack.ClassificationRules)
        {
            if (!rule.Verify)
                continue;
            Add(list, "classification", rule.Id, "", true, "", "euaia", rule.SourceFile, rule.VerifyNote ?? "", filter);
        }

        list.Sort(Compare);
        items = list;
        return true;
    }

    public static string Format(IReadOnlyList<ReviewQueueItem> items)
    {
        var builder = new StringBuilder();
        builder.Append("queue: ").Append(items.Count.ToString(CultureInfo.InvariantCulture)).AppendLine();
        foreach (var item in items)
        {
            builder.Append(item.ReviewedOn.Length == 0 ? "-" : item.ReviewedOn)
                .Append(" | ").Append(item.Kind)
                .Append(" | ").Append(item.Id)
                .Append(" | ").Append(item.Status.Length == 0 ? "-" : item.Status)
                .Append(" | ").Append(item.Verify ? "verify" : "-")
                .Append(" | ").Append(item.Frameworks.Length == 0 ? "-" : item.Frameworks)
                .Append(" | ").Append(item.File);
            if (item.Note.Length > 0)
                builder.Append(" | ").Append(item.Note.Replace("\r\n", " ", StringComparison.Ordinal).Replace('\n', ' ').Replace('\r', ' '));
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static bool KnownFramework(ContentPack pack, string id) =>
        pack.Vocab.Sets.TryGetValue("frameworks", out var values) && values.Contains(id, StringComparer.Ordinal);

    private static bool Queued(string status, bool verify) =>
        string.Equals(status, Schema.Draft, StringComparison.Ordinal) || verify;

    private static void Add(
        List<ReviewQueueItem> list,
        string kind,
        string id,
        string status,
        bool verify,
        string? reviewedOn,
        string frameworks,
        string file,
        string note,
        string filter)
    {
        if (filter.Length > 0 && !ContainsFramework(frameworks, filter))
            return;
        list.Add(new ReviewQueueItem
        {
            Kind = kind,
            Id = id,
            Status = status ?? "",
            Verify = verify,
            ReviewedOn = reviewedOn ?? "",
            Frameworks = frameworks,
            File = file ?? "",
            Note = note ?? "",
        });
    }

    private static bool ContainsFramework(string frameworks, string filter)
    {
        if (frameworks.Length == 0)
            return false;
        foreach (var part in frameworks.Split(','))
        {
            if (string.Equals(part, filter, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static int Compare(ReviewQueueItem left, ReviewQueueItem right)
    {
        var byDate = string.CompareOrdinal(left.ReviewedOn, right.ReviewedOn);
        if (byDate != 0)
            return byDate;
        var byId = string.CompareOrdinal(left.Id, right.Id);
        if (byId != 0)
            return byId;
        var byKind = string.CompareOrdinal(left.Kind, right.Kind);
        if (byKind != 0)
            return byKind;
        return string.CompareOrdinal(left.File, right.File);
    }

    private static Dictionary<string, SortedSet<string>> ControlFrameworks(ContentPack pack)
    {
        var map = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var mapping in pack.Mappings)
        {
            var framework = Prefix(mapping.Requirement);
            if (framework.Length == 0)
                continue;
            foreach (var control in mapping.Controls)
            {
                if (!map.TryGetValue(control, out var set))
                {
                    set = new SortedSet<string>(StringComparer.Ordinal);
                    map[control] = set;
                }

                set.Add(framework);
            }
        }

        return map;
    }

    private static SortedSet<string> FrameworksOf(IReadOnlyList<string>? ids)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var id in ids ?? [])
        {
            var framework = Prefix(id);
            if (framework.Length > 0)
                set.Add(framework);
        }

        return set;
    }

    private static string Join(IEnumerable<string>? ids)
    {
        if (ids is null)
            return "";
        return string.Join(",", ids);
    }

    private static string Prefix(string id)
    {
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 ? id[..colon] : "";
    }

    private static bool AnyVerify(IReadOnlyList<SourceRef>? sources)
    {
        if (sources is null)
            return false;
        foreach (var source in sources)
        {
            if (source.Verify)
                return true;
        }

        return false;
    }

    private static string Note(bool verify, string? verifyNote, IReadOnlyList<SourceRef>? sources)
    {
        var notes = new List<string>();
        if (verify && !string.IsNullOrWhiteSpace(verifyNote))
            notes.Add(verifyNote.Trim());
        if (sources is not null)
        {
            foreach (var source in sources.OrderBy(item => item.Cite, StringComparer.Ordinal))
            {
                if (!source.Verify || string.IsNullOrWhiteSpace(source.VerifyNote))
                    continue;
                var text = source.VerifyNote.Trim();
                if (!notes.Contains(text, StringComparer.Ordinal))
                    notes.Add(text);
            }
        }

        return string.Join("; ", notes);
    }
}

public sealed record ReviewQueueItem
{
    public string Kind { get; init; } = "";
    public string Id { get; init; } = "";
    public string Status { get; init; } = "";
    public bool Verify { get; init; }
    public string ReviewedOn { get; init; } = "";
    public string Frameworks { get; init; } = "";
    public string File { get; init; } = "";
    public string Note { get; init; } = "";
}
