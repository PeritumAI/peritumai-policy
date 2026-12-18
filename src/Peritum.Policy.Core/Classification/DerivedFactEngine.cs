using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Classification;

public sealed class DerivedFactSet
{
    public DerivedFactSet(FactBag organisation, IReadOnlyDictionary<string, FactBag> systems)
    {
        Organisation = organisation;
        Systems = systems;
    }

    public FactBag Organisation { get; }
    public IReadOnlyDictionary<string, FactBag> Systems { get; }

    public FactBag System(string id)
    {
        if (Systems.TryGetValue(id, out var bag))
            return bag;
        throw new KeyNotFoundException($"No fact bag for system '{id}'.");
    }
}

public static class DerivedFactEngine
{
    public static DerivedFactSet Apply(Company company, IReadOnlyList<DerivedFactRule> rules, List<TraceEntry> trace)
    {
        var org = FactResolver.ResolveOrganisation(company);
        var systems = new Dictionary<string, FactBag>(StringComparer.Ordinal);
        foreach (var system in company.AiSystems.OrderBy(item => item.Id, StringComparer.Ordinal))
            systems[system.Id] = FactResolver.ResolveSystem(company, system);

        foreach (var rule in rules)
        {
            if (rule.Compute == "org_eu_nexus" || !rule.Fact.StartsWith("org.", StringComparison.Ordinal))
                continue;
            ApplyRule(rule, org, company, system: null, systems, trace);
        }

        foreach (var system in company.AiSystems.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            var bag = systems[system.Id];
            CopyPrefix(org, bag, "org.");
            foreach (var rule in rules)
            {
                if (!rule.Fact.StartsWith("system.", StringComparison.Ordinal))
                    continue;
                ApplyRule(rule, bag, company, system, systems, trace);
            }
        }

        foreach (var rule in rules)
        {
            if (rule.Compute != "org_eu_nexus")
                continue;
            ApplyRule(rule, org, company, system: null, systems, trace);
        }

        foreach (var bag in systems.Values)
            CopyPrefix(org, bag, "org.");

        return new DerivedFactSet(org, systems);
    }

    private static void ApplyRule(
        DerivedFactRule rule,
        FactBag bag,
        Company company,
        AiSystem? system,
        IReadOnlyDictionary<string, FactBag> systems,
        List<TraceEntry> trace)
    {
        bool value;
        IReadOnlyList<string> used;
        if (!string.IsNullOrEmpty(rule.Compute))
        {
            (value, used) = Compute(rule, bag, company, systems);
        }
        else
        {
            EvaluationResult eval;
            try
            {
                eval = ConditionEvaluator.Evaluate(rule.When, bag);
            }
            catch (MissingFactException ex)
            {
                throw new ConditionEvaluationException($"Rule '{rule.Id}' reads missing fact '{ex.Fact}'.");
            }

            if (rule.Value is null || rule.Otherwise is null)
                throw new ConditionEvaluationException($"Rule '{rule.Id}' needs value and otherwise.");
            value = eval.Result ? rule.Value.Value : rule.Otherwise.Value;
            used = eval.FactsUsed;
        }

        bag.Set(rule.Fact, FactValue.Bool(value));
        trace.Add(new TraceEntry
        {
            Step = "derive",
            Subject = system?.Id ?? company.Id,
            RuleId = rule.Id,
            Result = value ? "true" : "false",
            FactsUsed = used,
        });
    }

    private static (bool Value, IReadOnlyList<string> FactsUsed) Compute(
        DerivedFactRule rule,
        FactBag bag,
        Company company,
        IReadOnlyDictionary<string, FactBag> systems)
    {
        switch (rule.Compute)
        {
            case "any_ai_system":
                return (company.AiSystems.Count > 0, []);
            case "any_non_retired_system":
                foreach (var system in company.AiSystems)
                {
                    if (!string.Equals(system.Status, "retired", StringComparison.Ordinal))
                        return (true, []);
                }

                return (false, []);
            case "list_nonempty":
                if (string.IsNullOrEmpty(rule.Source) || !bag.TryGet(rule.Source, out var listValue) || listValue is not ListFact list)
                    return (false, []);
                return (list.Items.Count > 0, [rule.Source]);
            case "org_eu_nexus":
                return OrgEuNexus(bag, company, systems);
            default:
                throw new ConditionEvaluationException($"Rule '{rule.Id}' has unknown compute '{rule.Compute}'.");
        }
    }

    private static (bool Value, IReadOnlyList<string> FactsUsed) OrgEuNexus(
        FactBag org,
        Company company,
        IReadOnlyDictionary<string, FactBag> systems)
    {
        var used = new List<string>();
        var value = false;
        if (org.TryGet("org.established_in_eu", out var established) && established is BoolFact establishedFact)
        {
            used.Add("org.established_in_eu");
            if (establishedFact.Value)
                value = true;
        }

        if (org.TryGet("org.markets", out var markets) && markets is ListFact marketList)
        {
            used.Add("org.markets");
            foreach (var item in marketList.Items)
            {
                if (item is StringFact text && string.Equals(text.Value, "EU", StringComparison.Ordinal))
                    value = true;
            }
        }

        var sawSystem = false;
        foreach (var system in company.AiSystems.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            if (!systems.TryGetValue(system.Id, out var bag))
                continue;
            if (!bag.TryGet("system.eu_nexus", out var nexus) || nexus is not BoolFact nexusFact)
                continue;
            if (!sawSystem)
            {
                used.Add("system.eu_nexus");
                sawSystem = true;
            }

            if (nexusFact.Value)
                value = true;
        }

        return (value, used);
    }

    private static void CopyPrefix(FactBag source, FactBag target, string prefix)
    {
        foreach (var path in source.Paths.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            if (source.TryGet(path, out var value) && value is not null)
                target.Set(path, value);
        }
    }
}
