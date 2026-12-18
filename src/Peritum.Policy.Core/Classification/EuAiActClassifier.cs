using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Classification;

/// <summary>
/// EU AI Act classification for one company. Rules run in file order.
/// A prohibited tier is kept when a later rule would set high, limited, or minimal.
/// Transparency is recorded with high or minimal risk, and is not added to a prohibited system.
/// <c>needs_review</c> is never replaced by <c>determined</c>.
/// </summary>
public static class EuAiActClassifier
{
    public static ClassificationRun Classify(
        Company company,
        IReadOnlyList<DerivedFactRule> derived,
        IReadOnlyList<ClassificationRule> rules)
    {
        var trace = new List<TraceEntry>();
        var bags = DerivedFactEngine.Apply(company, derived, trace);
        var systems = new List<SystemClassification>();
        foreach (var system in OrderSystems(company))
            systems.Add(ClassifySystem(system, bags.System(system.Id), rules, trace));

        var literacy = ApplyOrganisation(company, bags.Organisation, systems, rules, trace);
        var gpai = false;
        foreach (var system in systems)
        {
            if (system.Gpai.Count > 0)
                gpai = true;
        }

        return new ClassificationRun
        {
            AiLiteracyApplies = literacy,
            GpaiDuties = gpai,
            Systems = systems,
            Trace = trace,
        };
    }

    private static SystemClassification ClassifySystem(
        AiSystem system,
        FactBag bag,
        IReadOnlyList<ClassificationRule> rules,
        List<TraceEntry> trace)
    {
        string? tier = null;
        var confidence = "determined";
        var roles = new List<string>();
        var transparency = new List<string>();
        var gpai = new List<string>();
        var reasons = new List<string>();
        var stopped = false;

        foreach (var rule in rules)
        {
            if (stopped)
                break;
            if (string.Equals(rule.Level, "organisation", StringComparison.Ordinal))
                continue;

            EvaluationResult eval;
            try
            {
                eval = ConditionEvaluator.Evaluate(rule.When, bag);
            }
            catch (MissingFactException ex)
            {
                throw new ConditionEvaluationException($"Rule '{rule.Id}' reads missing fact '{ex.Fact}'.");
            }

            if (!eval.Result)
            {
                trace.Add(Entry(rule, system.Id, "not_matched", eval.FactsUsed));
                continue;
            }

            if (IsResidualOnly(rule) && tier is not null)
            {
                trace.Add(Entry(rule, system.Id, "already_classified", eval.FactsUsed));
                continue;
            }

            if (tier == "prohibited" && rule.Transparency.Count > 0 && rule.Tier is null or "limited")
            {
                trace.Add(Entry(rule, system.Id, "not_applied", eval.FactsUsed));
                continue;
            }

            tier = MergeTier(tier, rule.Tier);
            if (string.Equals(rule.Confidence, "needs_review", StringComparison.Ordinal))
                confidence = "needs_review";
            AddUnique(roles, rule.Roles);
            AddRoleFromFact(bag, rule, roles);
            AddUnique(transparency, rule.Transparency);
            AddUnique(gpai, rule.Gpai);
            if (!string.IsNullOrWhiteSpace(rule.Reason))
                reasons.Add(rule.Reason);

            trace.Add(Entry(rule, system.Id, rule.Stop ? "matched_stop" : "matched", eval.FactsUsed));
            if (rule.Stop)
                stopped = true;
        }

        return new SystemClassification
        {
            SystemId = system.Id,
            Tier = tier ?? "minimal",
            Transparency = Sorted(transparency),
            Gpai = Sorted(gpai),
            Roles = Sorted(roles),
            Confidence = confidence,
            Reasons = reasons,
        };
    }

    private static bool ApplyOrganisation(
        Company company,
        FactBag org,
        IReadOnlyList<SystemClassification> systems,
        IReadOnlyList<ClassificationRule> rules,
        List<TraceEntry> trace)
    {
        var literacy = false;
        var inScope = false;
        foreach (var system in systems)
        {
            if (!string.Equals(system.Tier, "out_of_scope", StringComparison.Ordinal))
                inScope = true;
        }

        foreach (var rule in rules)
        {
            if (!string.Equals(rule.Level, "organisation", StringComparison.Ordinal))
                continue;

            EvaluationResult eval;
            try
            {
                eval = ConditionEvaluator.Evaluate(rule.When, org);
            }
            catch (MissingFactException ex)
            {
                throw new ConditionEvaluationException($"Rule '{rule.Id}' reads missing fact '{ex.Fact}'.");
            }

            var matched = eval.Result && (!rule.Literacy || inScope);
            if (matched && rule.Literacy)
                literacy = true;
            trace.Add(Entry(rule, company.Id, matched ? "matched" : "not_matched", eval.FactsUsed));
        }

        return literacy;
    }

    private static string? MergeTier(string? current, string? incoming)
    {
        if (string.IsNullOrEmpty(incoming))
            return current;
        if (incoming == "out_of_scope")
            return "out_of_scope";
        if (current == "out_of_scope")
            return current;
        if (incoming == "prohibited")
            return "prohibited";
        if (current == "prohibited")
            return current;
        if (incoming == "high" && current is null or "minimal" or "limited")
            return "high";
        if (incoming == "limited" && current is null or "minimal")
            return "limited";
        if (incoming == "minimal" && current is null)
            return "minimal";
        return current;
    }

    private static bool IsResidualOnly(ClassificationRule rule) =>
        rule.Tier == "minimal" &&
        rule.Transparency.Count == 0 &&
        rule.Roles.Count == 0 &&
        rule.Gpai.Count == 0 &&
        string.IsNullOrEmpty(rule.AddRoleFromFact);

    private static void AddRoleFromFact(FactBag bag, ClassificationRule rule, List<string> roles)
    {
        if (string.IsNullOrEmpty(rule.AddRoleFromFact))
            return;
        if (!bag.TryGet(rule.AddRoleFromFact, out var value) || value is not StringFact text || text.Value.Length == 0)
            return;
        AddUnique(roles, [text.Value]);
    }

    private static void AddUnique(List<string> target, IReadOnlyList<string> incoming)
    {
        foreach (var item in incoming)
        {
            if (item.Length == 0)
                continue;
            if (!target.Contains(item, StringComparer.Ordinal))
                target.Add(item);
        }
    }

    private static IReadOnlyList<string> Sorted(List<string> values)
    {
        values.Sort(StringComparer.Ordinal);
        return values;
    }

    private static TraceEntry Entry(ClassificationRule rule, string subject, string result, IReadOnlyList<string> facts) =>
        new()
        {
            Step = rule.Step,
            Subject = subject,
            RuleId = rule.Id,
            Result = result,
            FactsUsed = facts,
        };

    private static IEnumerable<AiSystem> OrderSystems(Company company) =>
        company.AiSystems.OrderBy(system => system.Id, StringComparer.Ordinal);
}
