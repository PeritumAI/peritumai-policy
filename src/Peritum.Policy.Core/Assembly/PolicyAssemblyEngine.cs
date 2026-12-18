using System.Globalization;
using System.Text;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Markdown;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Core.Assembly;

/// <summary>
/// Assembles one document per policy whose clauses survive their conditions, and fills <c>{{variables}}</c>.
/// A clause is rendered only when the policy, section, and clause conditions all hold.
/// A condition that reads <c>system.*</c> is decided on each system. Organisation facts are still visible there.
/// A clause that uses a system variable is rendered once per matching system, in system id order.
/// Any other included clause is rendered once. Policies are ordered by id. Sections and clauses keep authored order.
/// </summary>
public static class PolicyAssemblyEngine
{
    public static PolicyAssemblyRun Assemble(IReadOnlyList<PolicyDocument>? policies, PolicyAssemblyInput input)
    {
        if (input is null)
            throw new PolicyAssemblyException("Assembly input is required.");
        if (string.IsNullOrEmpty(input.CompanyId))
            throw new PolicyAssemblyException("Company id is required.");
        if (input.Organisation is null)
            throw new PolicyAssemblyException("Organisation facts are required.");

        var registry = new HashSet<string>(input.Variables ?? [], StringComparer.Ordinal);
        var ordered = (policies ?? []).OrderBy(policy => policy.Id, StringComparer.Ordinal).ToArray();
        Validate(ordered, registry, input.Plain);

        var systems = OrderedSystems(input.Systems);
        var trace = new List<TraceEntry>();
        var documents = new List<AssembledPolicy>();

        foreach (var policy in ordered)
        {
            var policyOutcome = DecideCondition(policy.AppliesWhen, input.Organisation, systems);
            trace.Add(Entry(input.CompanyId, policy.Id, policyOutcome.Holds, policyOutcome.Facts));

            var sections = new List<AssembledSection>();
            foreach (var section in policy.Sections ?? [])
            {
                var sectionWhen = SectionCondition(policy, section);
                var sectionOutcome = DecideSection(policy.AppliesWhen, sectionWhen, input.Organisation, systems);
                trace.Add(Entry(input.CompanyId, policy.Id + "/" + section.Id, sectionOutcome.Holds, sectionOutcome.Facts));

                var clauses = new List<AssembledClause>();
                foreach (var clause in section.Clauses ?? [])
                    AssembleClause(policy.AppliesWhen, sectionWhen, clause, input, input.Plain, systems, clauses, trace);

                if (clauses.Count > 0)
                {
                    sections.Add(new AssembledSection
                    {
                        Id = section.Id,
                        Heading = section.Heading,
                        Clauses = clauses,
                    });
                }
            }

            if (sections.Count == 0)
                continue;

            documents.Add(new AssembledPolicy
            {
                Id = policy.Id,
                Title = policy.Title,
                OwnerRole = policy.OwnerRole,
                OwnerName = OwnerName(policy, input.Organisation),
                ReviewCycleMonths = policy.ReviewCycleMonths,
                Status = policy.Status,
                Verify = policy.Verify,
                VerifyNote = policy.VerifyNote,
                Sections = sections,
            });
        }

        return new PolicyAssemblyRun
        {
            Policies = documents,
            Trace = trace,
        };
    }

    private static void Validate(IReadOnlyList<PolicyDocument> policies, HashSet<string> registry, bool plain)
    {
        foreach (var policy in policies)
        {
            foreach (var section in policy.Sections ?? [])
            {
                if (section.AppliesWhen is not null && section.When is not null)
                {
                    throw new PolicyAssemblyException(
                        $"Section '{policy.Id}/{section.Id}' has both applies_when and when.");
                }

                foreach (var clause in section.Clauses ?? [])
                {
                    var body = ClauseBody(clause, plain);
                    var issues = MarkdownSubset.Validate(body);
                    if (issues.Count > 0)
                    {
                        throw new PolicyAssemblyException(
                            $"Clause '{clause.Id}' is outside the Markdown subset: {string.Join("; ", issues)}");
                    }

                    var (names, errors) = TemplateVariables.Scan(body);
                    foreach (var issue in errors)
                        throw new PolicyAssemblyException($"Clause '{clause.Id}': {issue}");

                    foreach (var name in names)
                    {
                        if (!registry.Contains(name))
                        {
                            throw new PolicyAssemblyException(
                                $"Clause '{clause.Id}' uses variable '{{{{{name}}}}}', which is not in the variable registry.");
                        }
                    }
                }
            }
        }
    }

    private static void AssembleClause(
        ConditionNode? policyWhen,
        ConditionNode? sectionWhen,
        PolicyClause clause,
        PolicyAssemblyInput input,
        bool plain,
        List<SystemFacts> systems,
        List<AssembledClause> clauses,
        List<TraceEntry> trace)
    {
        var body = ClauseBody(clause, plain);
        var (names, _) = TemplateVariables.Scan(body);
        var systemText = false;
        foreach (var name in names)
        {
            if (name.StartsWith("system.", StringComparison.Ordinal))
            {
                systemText = true;
                break;
            }
        }

        var perSystem = systemText
            || ReferencesSystem(policyWhen)
            || ReferencesSystem(sectionWhen)
            || ReferencesSystem(clause.When);

        if (!perSystem)
        {
            var decision = DecideClause(policyWhen, sectionWhen, clause.When, input.Organisation);
            var facts = decision.Facts;
            if (decision.Holds)
            {
                var text = Fill(body, name => Resolve(name, input, null, clause.Id));
                facts = Sorted(facts.Concat(FactNames(names)));
                clauses.Add(Built(clause, "", text, facts));
            }

            trace.Add(Entry(input.CompanyId, clause.Id, decision.Holds, facts));
            return;
        }

        // A per-system clause has one copy per AI system, so a company with no AI systems yet gets none.
        if (systems.Count == 0)
        {
            trace.Add(Entry(input.CompanyId, clause.Id, false, []));
            return;
        }

        var collapseFacts = new List<string>();
        foreach (var system in systems)
        {
            var decision = DecideClause(policyWhen, sectionWhen, clause.When, Merge(input.Organisation, system.Bag));
            if (!decision.Holds)
            {
                trace.Add(Entry(system.Id, clause.Id, false, decision.Facts));
                continue;
            }

            var facts = Sorted(decision.Facts.Concat(FactNames(names)));
            trace.Add(Entry(system.Id, clause.Id, true, facts));
            if (systemText)
            {
                var text = Fill(body, name => Resolve(name, input, system.Bag, clause.Id));
                clauses.Add(Built(clause, system.Id, text, facts));
            }
            else
            {
                collapseFacts.AddRange(facts);
            }
        }

        if (!systemText && collapseFacts.Count > 0)
        {
            var text = Fill(body, name => Resolve(name, input, null, clause.Id));
            clauses.Add(Built(clause, "", text, Sorted(collapseFacts)));
        }
    }

    private static Outcome DecideCondition(ConditionNode? condition, FactBag organisation, List<SystemFacts> systems)
    {
        if (!ReferencesSystem(condition))
        {
            var eval = Eval(condition, organisation);
            return new Outcome(eval.Result, Sorted(eval.FactsUsed));
        }

        if (systems.Count == 0)
            return new Outcome(false, []);

        var facts = new List<string>();
        var holds = false;
        foreach (var system in systems)
        {
            var eval = Eval(condition, Merge(organisation, system.Bag));
            facts.AddRange(eval.FactsUsed);
            if (eval.Result)
                holds = true;
        }

        return new Outcome(holds, Sorted(facts));
    }

    private static Outcome DecideSection(
        ConditionNode? policyWhen,
        ConditionNode? sectionWhen,
        FactBag organisation,
        List<SystemFacts> systems)
    {
        if (!ReferencesSystem(policyWhen) && !ReferencesSystem(sectionWhen))
            return DecideBoth(policyWhen, sectionWhen, organisation);

        if (systems.Count == 0)
        {
            if (!ReferencesSystem(policyWhen))
            {
                var policyEval = Eval(policyWhen, organisation);
                if (!policyEval.Result)
                    return new Outcome(false, Sorted(policyEval.FactsUsed));
            }

            return new Outcome(false, []);
        }

        var facts = new List<string>();
        var holds = false;
        foreach (var system in systems)
        {
            var outcome = DecideBoth(policyWhen, sectionWhen, Merge(organisation, system.Bag));
            facts.AddRange(outcome.Facts);
            if (outcome.Holds)
                holds = true;
        }

        return new Outcome(holds, Sorted(facts));
    }

    private static Outcome DecideBoth(ConditionNode? outer, ConditionNode? inner, FactBag bag)
    {
        var facts = new List<string>();
        var outerEval = Eval(outer, bag);
        facts.AddRange(outerEval.FactsUsed);
        if (!outerEval.Result)
            return new Outcome(false, Sorted(facts));

        var innerEval = Eval(inner, bag);
        facts.AddRange(innerEval.FactsUsed);
        return new Outcome(innerEval.Result, Sorted(facts));
    }

    private static Outcome DecideClause(
        ConditionNode? policyWhen,
        ConditionNode? sectionWhen,
        ConditionNode? clauseWhen,
        FactBag bag)
    {
        var gate = DecideBoth(policyWhen, sectionWhen, bag);
        if (!gate.Holds)
            return gate;

        var clauseEval = Eval(clauseWhen, bag);
        var facts = new List<string>(gate.Facts);
        facts.AddRange(clauseEval.FactsUsed);
        return new Outcome(clauseEval.Result, Sorted(facts));
    }

    private static ConditionNode? SectionCondition(PolicyDocument policy, PolicySection section)
    {
        if (section.AppliesWhen is not null && section.When is not null)
        {
            throw new PolicyAssemblyException(
                $"Section '{policy.Id}/{section.Id}' has both applies_when and when.");
        }

        return section.AppliesWhen ?? section.When;
    }

    private static EvaluationResult Eval(ConditionNode? condition, FactBag bag)
    {
        try
        {
            return ConditionEvaluator.Evaluate(condition, bag);
        }
        catch (MissingFactException ex)
        {
            throw new PolicyAssemblyException($"Missing fact '{ex.Fact}'.");
        }
    }

    private static bool ReferencesSystem(ConditionNode? node) => node switch
    {
        null or TrueCondition => false,
        AllCondition all => AnySystem(all.Children),
        AnyCondition any => AnySystem(any.Children),
        NotCondition not => ReferencesSystem(not.Child),
        FactCondition fact => fact.Fact.StartsWith("system.", StringComparison.Ordinal),
        _ => throw new PolicyAssemblyException($"Unknown condition node '{node.GetType().Name}'."),
    };

    private static bool AnySystem(IReadOnlyList<ConditionNode>? children)
    {
        if (children is null)
            return false;
        foreach (var child in children)
        {
            if (ReferencesSystem(child))
                return true;
        }

        return false;
    }

    private static string ClauseBody(PolicyClause clause, bool plain) =>
        plain && !string.IsNullOrWhiteSpace(clause.Plain) ? clause.Plain : clause.Text ?? "";

    private static string Fill(string? text, Func<string, string> resolve)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? "";

        var builder = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            var open = text.IndexOf("{{", index, StringComparison.Ordinal);
            if (open < 0)
            {
                builder.Append(text, index, text.Length - index);
                break;
            }

            builder.Append(text, index, open - index);
            var close = text.IndexOf("}}", open + 2, StringComparison.Ordinal);
            if (close < 0)
                throw new PolicyAssemblyException("Unclosed '{{'.");

            builder.Append(resolve(text[(open + 2)..close].Trim()));
            index = close + 2;
        }

        return builder.ToString();
    }

    private static string Resolve(string name, PolicyAssemblyInput input, FactBag? system, string clauseId)
    {
        if (TrySpecial(name, input, out var special))
            return special;

        var bag = name.StartsWith("system.", StringComparison.Ordinal) ? system : input.Organisation;
        if (bag is null || !bag.TryGet(name, out var value) || value is null or NullFact)
        {
            throw new PolicyAssemblyException(
                $"Clause '{clauseId}' uses variable '{{{{{name}}}}}', which is not set.");
        }

        if (value is StringFact text)
            return text.Value;

        throw new PolicyAssemblyException(
            $"Clause '{clauseId}' uses variable '{{{{{name}}}}}', which is not text.");
    }

    private static bool TrySpecial(string name, PolicyAssemblyInput input, out string value)
    {
        switch (name)
        {
            case "as_of":
                value = input.AsOf.ToString(IsoDate.Format, CultureInfo.InvariantCulture);
                return true;
            case "pack.id":
                value = input.PackId ?? "";
                return true;
            case "pack.version":
                value = input.PackVersion ?? "";
                return true;
            case "pack.law_as_of":
                value = input.PackLawAsOf ?? "";
                return true;
            default:
                value = "";
                return false;
        }
    }

    private static IEnumerable<string> FactNames(IReadOnlyList<string> names)
    {
        foreach (var name in names)
        {
            if (name is "as_of" or "pack.id" or "pack.version" or "pack.law_as_of")
                continue;
            yield return name;
        }
    }

    private static string? OwnerName(PolicyDocument policy, FactBag organisation)
    {
        if (string.IsNullOrEmpty(policy.OwnerRole))
            return null;

        var path = "org.roles." + policy.OwnerRole;
        if (organisation.TryGet(path, out var value) && value is StringFact text)
            return text.Value;
        return null;
    }

    private static AssembledClause Built(PolicyClause clause, string systemId, string text, string[] facts) =>
        new()
        {
            Id = clause.Id,
            SystemId = systemId,
            Text = text,
            Implements = SortedIds(clause.Implements),
            Sources = SortedIds(clause.Sources),
            Status = clause.Status,
            Verify = clause.Verify,
            VerifyNote = clause.VerifyNote,
            RuleId = clause.Id,
            FactsUsed = facts,
        };

    private static FactBag Merge(FactBag organisation, FactBag system)
    {
        var merged = new FactBag();
        Copy(organisation, merged);
        Copy(system, merged);
        return merged;
    }

    private static void Copy(FactBag source, FactBag target)
    {
        foreach (var path in source.Paths)
        {
            if (source.TryGet(path, out var value) && value is not null)
                target.Set(path, value);
        }
    }

    private static List<SystemFacts> OrderedSystems(IReadOnlyDictionary<string, FactBag>? systems)
    {
        var list = new List<SystemFacts>();
        if (systems is null)
            return list;

        foreach (var pair in systems.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            if (pair.Value is null)
                throw new PolicyAssemblyException($"System '{pair.Key}' has no facts.");
            list.Add(new SystemFacts(pair.Key, pair.Value));
        }

        return list;
    }

    private static string[] SortedIds(IReadOnlyList<string>? values)
    {
        var copy = (values ?? []).ToArray();
        Array.Sort(copy, StringComparer.Ordinal);
        return copy;
    }

    private static string[] Sorted(IEnumerable<string> facts)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fact in facts)
        {
            if (fact.Length > 0)
                set.Add(fact);
        }

        var list = set.ToList();
        list.Sort(StringComparer.Ordinal);
        return list.ToArray();
    }

    private static TraceEntry Entry(string subject, string ruleId, bool included, IReadOnlyList<string> facts) =>
        new()
        {
            Step = "policy",
            Subject = subject,
            RuleId = ruleId,
            Result = included ? "included" : "excluded",
            FactsUsed = facts as string[] ?? Sorted(facts),
        };

    private readonly record struct Outcome(bool Holds, string[] Facts);

    private readonly record struct SystemFacts(string Id, FactBag Bag);
}
