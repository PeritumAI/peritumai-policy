using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Core.Applicability;

/// <summary>
/// Framework applicability, then requirement selection.
/// The first matching rule for a framework wins. Thresholds stay in the rules.
/// A requirement is <c>in_force</c> when <c>applies_from &lt;= as-of</c> and, if set, <c>as-of &lt;= applies_until</c>.
/// An earlier as-of is <c>upcoming</c>. A later as-of is not selected.
/// </summary>
public static class ApplicabilityEngine
{
    public static ApplicabilityRun Evaluate(
        Company company,
        IReadOnlyList<DerivedFactRule> derived,
        IReadOnlyList<ApplicabilityRuleSet> rules,
        ClassificationRun classification,
        IReadOnlyList<FrameworkBundle> catalogues,
        DateOnly asOf)
    {
        foreach (var system in OrderedSystems(company))
        {
            if (!HasClassification(classification, system.Id))
                throw new ConditionEvaluationException($"System '{system.Id}' has no classification.");
        }

        var trace = new List<TraceEntry>();
        var bags = DerivedFactEngine.Apply(company, derived, trace);
        var frameworks = new List<FrameworkApplicability>();
        var selected = new List<SelectedRequirement>();

        foreach (var set in (rules ?? []).OrderBy(set => set.Id, StringComparer.Ordinal))
        {
            var decision = DecideFramework(set, bags.Organisation, trace);
            frameworks.Add(decision);
            if (!SelectsRequirements(decision.Result))
                continue;

            var bundle = FindCatalogue(catalogues, set.Id);
            if (bundle is null)
                continue;

            SelectRequirements(company, bags, classification, bundle, decision, asOf, selected, trace);
        }

        selected.Sort(static (left, right) =>
        {
            var byRequirement = string.CompareOrdinal(left.RequirementId, right.RequirementId);
            return byRequirement != 0 ? byRequirement : string.CompareOrdinal(left.SystemId, right.SystemId);
        });

        return new ApplicabilityRun
        {
            Frameworks = frameworks,
            Requirements = selected,
            Trace = trace,
        };
    }

    private static FrameworkApplicability DecideFramework(
        ApplicabilityRuleSet set,
        FactBag organisation,
        List<TraceEntry> trace)
    {
        foreach (var rule in set.Rules ?? [])
        {
            var eval = Decide(rule.When, organisation, rule.Id);
            if (!eval.Result)
            {
                trace.Add(Entry("applicability", set.Id, rule.Id, "not_matched", eval.FactsUsed));
                continue;
            }

            trace.Add(Entry("applicability", set.Id, rule.Id, rule.Result, eval.FactsUsed));
            return new FrameworkApplicability
            {
                FrameworkId = set.Id,
                Result = rule.Result,
                Reason = rule.Reason,
                RuleId = rule.Id,
                FactsUsed = eval.FactsUsed,
            };
        }

        trace.Add(Entry("applicability", set.Id, "", "needs_review", []));
        return new FrameworkApplicability
        {
            FrameworkId = set.Id,
            Result = "needs_review",
            Reason = "No applicability rule matched. The engine does not guess.",
            RuleId = "",
            FactsUsed = [],
        };
    }

    private static void SelectRequirements(
        Company company,
        DerivedFactSet bags,
        ClassificationRun classification,
        FrameworkBundle bundle,
        FrameworkApplicability decision,
        DateOnly asOf,
        List<SelectedRequirement> selected,
        List<TraceEntry> trace)
    {
        var timeline = IndexTimeline(bundle);
        foreach (var requirement in bundle.Requirements.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            var temporal = Temporal(requirement, timeline, asOf);
            if (temporal is null)
            {
                trace.Add(Entry("requirement", company.Id, requirement.Id, "not_selected", []));
                continue;
            }

            if (IsOrganisational(requirement))
            {
                var eval = Decide(requirement.AppliesWhen, bags.Organisation, requirement.Id);
                if (!eval.Result)
                {
                    trace.Add(Entry("requirement", company.Id, requirement.Id, "not_selected", eval.FactsUsed));
                    continue;
                }

                selected.Add(Chosen(requirement, bundle.Framework.Id, "", temporal, decision.RuleId, eval.FactsUsed));
                trace.Add(Entry("requirement", company.Id, requirement.Id, temporal, eval.FactsUsed));
                continue;
            }

            foreach (var system in OrderedSystems(company))
            {
                var classified = ClassificationOf(classification, system.Id);
                if (!Matches(requirement.AppliesTo, classified))
                    continue;

                var eval = Decide(requirement.AppliesWhen, bags.System(system.Id), requirement.Id);
                if (!eval.Result)
                {
                    trace.Add(Entry("requirement", system.Id, requirement.Id, "not_selected", eval.FactsUsed));
                    continue;
                }

                selected.Add(Chosen(requirement, bundle.Framework.Id, system.Id, temporal, decision.RuleId, eval.FactsUsed));
                trace.Add(Entry("requirement", system.Id, requirement.Id, temporal, eval.FactsUsed));
            }
        }
    }

    private static string? Temporal(
        Requirement requirement,
        IReadOnlyDictionary<string, TimelineEntry> timeline,
        DateOnly asOf)
    {
        if (string.IsNullOrEmpty(requirement.TimelineGroup))
            return "in_force";

        if (!timeline.TryGetValue(requirement.TimelineGroup, out var entry))
            throw new ConditionEvaluationException(
                $"Requirement '{requirement.Id}' names unknown timeline group '{requirement.TimelineGroup}'.");

        if (!IsoDate.TryParse(entry.AppliesFrom, out var from))
            throw new ConditionEvaluationException(
                $"Timeline group '{entry.Id}' has an invalid applies_from '{entry.AppliesFrom}'.");

        if (asOf < from)
            return "upcoming";

        if (!string.IsNullOrEmpty(entry.AppliesUntil))
        {
            if (!IsoDate.TryParse(entry.AppliesUntil, out var until))
                throw new ConditionEvaluationException(
                    $"Timeline group '{entry.Id}' has an invalid applies_until '{entry.AppliesUntil}'.");
            if (asOf > until)
                return null;
        }

        return "in_force";
    }

    private static Dictionary<string, TimelineEntry> IndexTimeline(FrameworkBundle bundle)
    {
        var timeline = new Dictionary<string, TimelineEntry>(StringComparer.Ordinal);
        foreach (var entry in bundle.Timeline ?? [])
        {
            if (!timeline.TryAdd(entry.Id, entry))
                throw new ConditionEvaluationException($"Timeline group '{entry.Id}' is duplicated.");
        }

        return timeline;
    }

    private static bool Matches(AppliesTo? applies, SystemClassification system)
    {
        var roles = applies?.Roles ?? [];
        if (roles.Count > 0)
        {
            var matched = false;
            foreach (var role in roles)
            {
                if (system.Roles.Contains(role, StringComparer.Ordinal))
                {
                    matched = true;
                    break;
                }
            }

            if (!matched)
                return false;
        }

        var tiers = applies?.Tiers ?? [];
        return tiers.Count == 0 || tiers.Contains(system.Tier, StringComparer.Ordinal);
    }

    private static bool IsOrganisational(Requirement requirement)
    {
        var roles = requirement.AppliesTo?.Roles ?? [];
        var tiers = requirement.AppliesTo?.Tiers ?? [];
        return roles.Count == 0 && tiers.Count == 0;
    }

    private static bool SelectsRequirements(string result) =>
        result is "mandatory" or "voluntary" or "needs_review";

    private static SelectedRequirement Chosen(
        Requirement requirement,
        string frameworkId,
        string systemId,
        string temporal,
        string applicabilityRuleId,
        IReadOnlyList<string> facts) => new()
    {
        RequirementId = requirement.Id,
        FrameworkId = frameworkId,
        SystemId = systemId,
        Temporal = temporal,
        ApplicabilityRuleId = applicabilityRuleId,
        FactsUsed = facts,
    };

    private static EvaluationResult Decide(ConditionNode? when, FactBag bag, string ruleId)
    {
        try
        {
            return ConditionEvaluator.Evaluate(when, bag);
        }
        catch (MissingFactException ex)
        {
            throw new ConditionEvaluationException($"Rule '{ruleId}' reads missing fact '{ex.Fact}'.");
        }
    }

    private static FrameworkBundle? FindCatalogue(IReadOnlyList<FrameworkBundle>? catalogues, string id)
    {
        if (catalogues is null)
            return null;
        foreach (var bundle in catalogues)
        {
            if (string.Equals(bundle.Framework.Id, id, StringComparison.Ordinal))
                return bundle;
        }

        return null;
    }

    private static SystemClassification ClassificationOf(ClassificationRun classification, string systemId)
    {
        foreach (var system in classification.Systems)
        {
            if (string.Equals(system.SystemId, systemId, StringComparison.Ordinal))
                return system;
        }

        throw new ConditionEvaluationException($"System '{systemId}' has no classification.");
    }

    private static bool HasClassification(ClassificationRun classification, string systemId)
    {
        foreach (var system in classification.Systems)
        {
            if (string.Equals(system.SystemId, systemId, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static IEnumerable<AiSystem> OrderedSystems(Company company) =>
        company.AiSystems.OrderBy(system => system.Id, StringComparer.Ordinal);

    private static TraceEntry Entry(string step, string subject, string ruleId, string result, IReadOnlyList<string> facts) =>
        new()
        {
            Step = step,
            Subject = subject,
            RuleId = ruleId,
            Result = result,
            FactsUsed = facts,
        };
}
