using System.Text;
using System.Text.RegularExpressions;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Render.Output;

/// <summary>
/// One topic in the combined AI policy. Shared closings (purpose, roles, exceptions, enforcement,
/// review, document control) are one section. Other topics keep the original headings underneath.
/// </summary>
public sealed class AiPolicyTopic
{
    public required string Id { get; init; }
    public required string Heading { get; init; }
    public List<AssembledClause> Clauses { get; } = [];
    public List<AiPolicyPart> Parts { get; } = [];
}

public sealed class AiPolicyPart
{
    public required string Heading { get; init; }
    public List<AssembledClause> Clauses { get; } = [];
}

/// <summary>A clause left out because another included clause already states that rule.</summary>
public sealed record AiPolicyDrop(string ClauseId, string KeptClauseId);

/// <summary>
/// Builds the combined AI policy: merges sections that cover the same topic, and drops a clause
/// when another included clause states the same rule. The stricter wording is kept. A clause that
/// is the only one implementing an applicable obligation is never dropped.
/// </summary>
public static class AiPolicyOutline
{
    public sealed record Result(IReadOnlyList<AiPolicyTopic> Topics, IReadOnlyList<AiPolicyDrop> Dropped);

    private static readonly Regex IssueLine = new(
        @"\bmust issue this (policy|procedure|charter)\b",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex PeriodicReview = new(
        @"\bmust review this (policy|procedure|charter) at least every [a-z0-9]+ months\b",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly string[] TopicOrder =
    [
        "purpose", "roles", "use", "data", "transparency", "oversight", "buying",
        "incidents", "training", "decisions", "inventory", "build", "impact",
        "monitoring", "risk", "gpai", "exceptions", "enforcement", "review", "document-control",
    ];

    private static readonly HashSet<string> FlatTopics = new(StringComparer.Ordinal)
    {
        "purpose", "roles", "exceptions", "enforcement", "review", "document-control",
    };

    public static Result Combine(IReadOnlyList<AssembledPolicy> policies, StudyReport report)
    {
        var placed = Place(policies);
        var covered = CoveredKeys(placed, report.Obligations);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var keys in covered.Values)
        {
            foreach (var key in keys)
                counts[key] = counts.TryGetValue(key, out var count) ? count + 1 : 1;
        }

        var protectedClauses = new HashSet<AssembledClause>();
        foreach (var item in placed)
        {
            if (!covered.TryGetValue(item.Clause, out var keys))
                continue;
            if (keys.Any(key => counts[key] == 1))
                protectedClauses.Add(item.Clause);
        }

        var dropped = new List<AiPolicyDrop>();
        var drop = new HashSet<AssembledClause>();
        foreach (var family in placed.GroupBy(item => Family(item.Clause.Text), StringComparer.Ordinal))
        {
            var members = family.ToList();
            if (members.Count < 2)
                continue;
            var keeper = members
                .OrderByDescending(item => Strictness(item.Clause.Text))
                .ThenBy(item => item.Order)
                .First();
            foreach (var item in members)
            {
                if (ReferenceEquals(item.Clause, keeper.Clause) || protectedClauses.Contains(item.Clause))
                    continue;
                drop.Add(item.Clause);
                dropped.Add(new AiPolicyDrop(item.Clause.Id, keeper.Clause.Id));
            }
        }

        dropped.Sort(static (left, right) =>
        {
            var id = string.CompareOrdinal(left.ClauseId, right.ClauseId);
            return id != 0 ? id : string.CompareOrdinal(left.KeptClauseId, right.KeptClauseId);
        });

        var topics = new Dictionary<string, AiPolicyTopic>(StringComparer.Ordinal);
        var parts = new Dictionary<string, AiPolicyPart>(StringComparer.Ordinal);
        foreach (var item in placed)
        {
            if (drop.Contains(item.Clause))
                continue;
            var topicId = TopicId(item.PolicyId, item.SectionId);
            if (!topics.TryGetValue(topicId, out var topic))
            {
                topics[topicId] = topic = new AiPolicyTopic
                {
                    Id = topicId,
                    Heading = TopicHeading(topicId, item.SectionHeading),
                };
            }

            if (FlatTopics.Contains(topicId))
            {
                topic.Clauses.Add(item.Clause);
                continue;
            }

            var partKey = topicId + "\u001f" + item.SectionHeading;
            if (!parts.TryGetValue(partKey, out var part))
            {
                parts[partKey] = part = new AiPolicyPart { Heading = item.SectionHeading };
                topic.Parts.Add(part);
            }

            part.Clauses.Add(item.Clause);
        }

        var ordered = new List<AiPolicyTopic>();
        foreach (var id in TopicOrder)
        {
            if (topics.Remove(id, out var topic))
                ordered.Add(topic);
        }

        foreach (var id in topics.Keys.OrderBy(key => key, StringComparer.Ordinal))
            ordered.Add(topics[id]);
        return new Result(ordered, dropped);
    }

    private static List<Placed> Place(IReadOnlyList<AssembledPolicy> policies)
    {
        var placed = new List<Placed>();
        var order = 0;
        foreach (var policy in (policies ?? []).OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            foreach (var section in policy.Sections)
            {
                foreach (var clause in section.Clauses)
                {
                    placed.Add(new Placed(policy.Id, section.Id, section.Heading, clause, order));
                    order++;
                }
            }
        }

        return placed;
    }

    private static Dictionary<AssembledClause, HashSet<string>> CoveredKeys(
        IReadOnlyList<Placed> placed,
        IReadOnlyList<StudyObligation> obligations)
    {
        var map = new Dictionary<AssembledClause, HashSet<string>>();
        foreach (var item in placed)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var obligation in obligations)
            {
                if (obligation.Temporal is not ("in_force" or "upcoming"))
                    continue;
                if (!Covers(item.Clause, obligation))
                    continue;
                keys.Add(obligation.RequirementId + "\u001f" + obligation.SystemId);
            }

            map[item.Clause] = keys;
        }

        return map;
    }

    private static bool Covers(AssembledClause clause, StudyObligation obligation)
    {
        if (clause.SystemId.Length > 0 &&
            !string.Equals(clause.SystemId, obligation.SystemId, StringComparison.Ordinal))
            return false;
        if (clause.Sources.Any(source => string.Equals(source, obligation.RequirementId, StringComparison.Ordinal)))
            return true;
        foreach (var control in clause.Implements)
        {
            if (obligation.Controls.Any(id => string.Equals(id, control, StringComparison.Ordinal)))
                return true;
        }

        return false;
    }

    private static string Family(string? text)
    {
        var norm = Normalize(text);
        if (IssueLine.IsMatch(norm))
            return "issue-document";
        if (PeriodicReview.IsMatch(norm))
            return "periodic-review";
        return "text:" + FoldKind(norm);
    }

    private static int Strictness(string? text)
    {
        var norm = Normalize(text);
        var score = norm.Length;
        if (norm.Contains("sooner", StringComparison.Ordinal))
            score += 2000;
        if (norm.Contains("after each", StringComparison.Ordinal) || norm.Contains("after a serious", StringComparison.Ordinal))
            score += 2000;
        score += Count(norm, "must not") * 400;
        if (norm.Contains("issue this policy", StringComparison.Ordinal))
            score += 50;
        return score;
    }

    private static string FoldKind(string norm) =>
        norm.Replace("this procedure", "this policy", StringComparison.Ordinal)
            .Replace("this charter", "this policy", StringComparison.Ordinal);

    private static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";
        var flat = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\n', ' ').Trim().ToLowerInvariant();
        var builder = new StringBuilder(flat.Length);
        var space = false;
        foreach (var ch in flat)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!space && builder.Length > 0)
                {
                    builder.Append(' ');
                    space = true;
                }

                continue;
            }

            space = false;
            builder.Append(ch);
        }

        return builder.ToString();
    }

    private static int Count(string text, string part)
    {
        var count = 0;
        var start = 0;
        while (start < text.Length)
        {
            var found = text.IndexOf(part, start, StringComparison.Ordinal);
            if (found < 0)
                break;
            count++;
            start = found + part.Length;
        }

        return count;
    }

    private static string TopicId(string policyId, string sectionId)
    {
        var shared = sectionId switch
        {
            "purpose" => "purpose",
            "roles" => "roles",
            "exceptions" => "exceptions",
            "enforcement" => "enforcement",
            "review" => "review",
            "document-control" => "document-control",
            _ => null,
        };
        if (shared is not null)
            return shared;

        return (policyId, sectionId) switch
        {
            ("POL-AI-AUP", "permitted-use" or "prohibited-use" or "people-facing" or "employment") => "use",
            ("POL-AI-AUP", "data-in-tools") => "data",
            ("POL-AI-DATA", "fitness" or "personal-data") => "data",
            ("POL-AI-TRN", "interaction" or "decisions" or "deployers" or "records") => "transparency",
            ("POL-AI-OVS", "review-points" or "authority" or "readiness") => "oversight",
            ("POL-AI-TPM", "before-purchase" or "open-source" or "during-use" or "exit") => "buying",
            ("POL-AI-INC", "report" or "serious" or "learning") => "incidents",
            ("POL-AI-PMM", "harm") => "incidents",
            ("POL-AI-LIT", "who" or "records") => "training",
            ("POL-AI-GOV", "accountability" or "decision-rights" or "cadence") => "decisions",
            ("POL-AI-INV", "record" or "classification" or "upkeep") => "inventory",
            ("POL-AI-DEV", "specification" or "testing" or "high-risk-provider" or "outside-union" or "local-developer") => "build",
            ("POL-AI-IA", "people" or "dpia" or "fria" or "local-assessments") => "impact",
            ("POL-AI-PMM", "plan" or "operate") => "monitoring",
            ("POL-AI-RISK", "assessment" or "prohibited" or "high-risk" or "treatment") => "risk",
            ("POL-AI-GPAI", "all-models" or "systemic" or "outside-union" or "open-source") => "gpai",
            _ => policyId + "/" + sectionId,
        };
    }

    private static string TopicHeading(string topicId, string fallback) => topicId switch
    {
        "purpose" => "Purpose and scope",
        "roles" => "Roles",
        "use" => "Allowed and forbidden uses",
        "data" => "Data",
        "transparency" => "Transparency",
        "oversight" => "Human oversight",
        "buying" => "Buying AI tools",
        "incidents" => "Incidents",
        "training" => "Training",
        "decisions" => "Who decides",
        "inventory" => "AI inventory",
        "build" => "Building AI systems",
        "impact" => "Impact on people",
        "monitoring" => "After a system is in use",
        "risk" => "Risk",
        "gpai" => "General-purpose AI",
        "exceptions" => "Exceptions",
        "enforcement" => "Enforcement",
        "review" => "Review",
        "document-control" => "Document control",
        _ => fallback.Length == 0 ? topicId : fallback,
    };

    private sealed record Placed(string PolicyId, string SectionId, string SectionHeading, AssembledClause Clause, int Order);
}
