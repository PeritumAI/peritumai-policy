using Peritum.Policy.Core.Assembly;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Tests;

public class PolicyAssemblyEngineTests
{
    private static readonly string[] Registry =
    [
        "as_of",
        "org.as_of",
        "org.id",
        "org.name",
        "org.roles.ai_governance_lead",
        "org.roles.ciso",
        "org.roles.dpo",
        "org.roles.executive_owner",
        "pack.id",
        "pack.law_as_of",
        "pack.version",
        "system.id",
        "system.name",
    ];

    [Fact]
    public void Only_clauses_whose_conditions_hold_are_rendered()
    {
        var policy = Policy(sections:
        [
            Section(clauses:
            [
                Clause("POL-AI-AUP-001", "This clause is out.", Eq("org.has_ai_use", false)),
                Clause("POL-AI-AUP-002", "Staff at **{{org.name}}** must follow the rules."),
            ]),
        ]);

        var run = Run(policy);
        var clause = OnlyClause(run);
        var document = Assert.Single(run.Policies);

        Assert.Equal("POL-AI-AUP-002", clause.Id);
        Assert.Equal("", clause.SystemId);
        Assert.Equal("Staff at **Northwind** must follow the rules.", clause.Text);
        Assert.Equal(["PAI-GOV-01", "PAI-GOV-02"], clause.Implements);
        Assert.Equal(["euaia:art-4", "nist-ai-rmf:GOVERN-2.2"], clause.Sources);
        Assert.Equal("draft", clause.Status);
        Assert.True(clause.Verify);
        Assert.Equal("Check the citation.", clause.VerifyNote);
        Assert.Equal("POL-AI-AUP-002", clause.RuleId);
        Assert.Equal(["org.name"], clause.FactsUsed);

        Assert.Equal("AI Acceptable Use Policy", document.Title);
        Assert.Equal("ai_governance_lead", document.OwnerRole);
        Assert.Equal("Head of Risk", document.OwnerName);
        Assert.Equal(12, document.ReviewCycleMonths);
        Assert.Equal("draft", document.Status);
        Assert.Equal("Purpose and scope", Assert.Single(document.Sections).Heading);

        var included = Assert.Single(run.Trace, entry => entry.RuleId == "POL-AI-AUP-002");
        Assert.Equal("policy", included.Step);
        Assert.Equal("co", included.Subject);
        Assert.Equal("included", included.Result);
        Assert.Equal(["org.name"], included.FactsUsed);

        var excluded = Assert.Single(run.Trace, entry => entry.RuleId == "POL-AI-AUP-001");
        Assert.Equal("co", excluded.Subject);
        Assert.Equal("excluded", excluded.Result);
        Assert.Equal(["org.has_ai_use"], excluded.FactsUsed);

        Assert.Equal("included", PolicyTrace(run, "POL-AI-AUP").Result);
        Assert.Empty(PolicyTrace(run, "POL-AI-AUP").FactsUsed);
        Assert.Equal("included", SectionTrace(run, "POL-AI-AUP/purpose").Result);
    }

    [Fact]
    public void A_false_policy_condition_leaves_the_policy_out()
    {
        var run = Run(Policy(applies: Eq("org.has_ai_use", false)));

        Assert.Empty(run.Policies);
        Assert.Equal("excluded", PolicyTrace(run, "POL-AI-AUP").Result);
        Assert.Equal(["org.has_ai_use"], PolicyTrace(run, "POL-AI-AUP").FactsUsed);
        Assert.Equal("excluded", SectionTrace(run, "POL-AI-AUP/purpose").Result);
        Assert.Equal(["org.has_ai_use"], SectionTrace(run, "POL-AI-AUP/purpose").FactsUsed);

        var clause = Assert.Single(run.Trace, entry => entry.RuleId == "POL-AI-AUP-001");
        Assert.Equal("excluded", clause.Result);
        Assert.Equal(["org.has_ai_use"], clause.FactsUsed);
    }

    [Fact]
    public void A_false_section_condition_leaves_its_clauses_out()
    {
        var org = Org();
        org.Set("org.data.children", FactValue.Bool(false));
        var policy = Policy(sections:
        [
            Section(applies: Eq("org.data.children", true)),
        ]);

        var run = Run(policy, org);

        Assert.Empty(run.Policies);
        Assert.Equal("included", PolicyTrace(run, "POL-AI-AUP").Result);
        Assert.Equal("excluded", SectionTrace(run, "POL-AI-AUP/purpose").Result);
        Assert.Equal(["org.data.children"], SectionTrace(run, "POL-AI-AUP/purpose").FactsUsed);
        var clause = Assert.Single(run.Trace, entry => entry.RuleId == "POL-AI-AUP-001");
        Assert.Equal("excluded", clause.Result);
        Assert.Equal(["org.data.children"], clause.FactsUsed);
        Assert.DoesNotContain("org.name", clause.FactsUsed);
    }

    [Fact]
    public void A_section_when_field_gates_its_clauses()
    {
        var run = Run(Policy(sections: [Section(when: Eq("org.has_ai_use", false))]));

        Assert.Empty(run.Policies);
        Assert.Equal("excluded", SectionTrace(run, "POL-AI-AUP/purpose").Result);
        Assert.Equal(["org.has_ai_use"], Assert.Single(run.Trace, entry => entry.RuleId == "POL-AI-AUP-001").FactsUsed);
    }

    [Fact]
    public void A_section_cannot_set_both_conditions()
    {
        var policy = Policy(sections:
        [
            Section(applies: Eq("org.has_ai_use", true), when: Eq("org.has_ai_use", true)),
        ]);

        var error = Assert.Throws<PolicyAssemblyException>(() => Run(policy));

        Assert.Contains("POL-AI-AUP/purpose", error.Message, StringComparison.Ordinal);
        Assert.Contains("both applies_when and when", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_variable_fails_validation()
    {
        var policy = Policy(sections:
        [
            Section(clauses: [Clause(text: "Hello {{nope}}.", when: Eq("org.has_ai_use", false))]),
        ]);

        var error = Assert.Throws<PolicyAssemblyException>(() => Run(policy));

        Assert.Contains("POL-AI-AUP-001", error.Message, StringComparison.Ordinal);
        Assert.Contains("{{nope}}", error.Message, StringComparison.Ordinal);
        Assert.Contains("not in the variable registry", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Disallowed_markdown_fails_validation()
    {
        var policy = Policy(sections:
        [
            Section(clauses: [Clause(text: "# Title", when: Eq("org.has_ai_use", false))]),
        ]);

        var error = Assert.Throws<PolicyAssemblyException>(() => Run(policy));

        Assert.Contains("POL-AI-AUP-001", error.Message, StringComparison.Ordinal);
        Assert.Contains("Headings are not allowed.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_variable_value_fails()
    {
        var policy = Policy(sections:
        [
            Section(clauses: [Clause(text: "The DPO is {{org.roles.dpo}}.")]),
        ]);

        var error = Assert.Throws<PolicyAssemblyException>(() => Run(policy));

        Assert.Contains("POL-AI-AUP-001", error.Message, StringComparison.Ordinal);
        Assert.Contains("{{org.roles.dpo}}", error.Message, StringComparison.Ordinal);
        Assert.Contains("not set", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Variables_may_have_inner_whitespace()
    {
        var policy = Policy(sections: [Section(clauses: [Clause(text: "Hello {{ org.name }}.")])]);

        Assert.Equal("Hello Northwind.", OnlyClause(Run(policy)).Text);
    }

    [Fact]
    public void Run_date_and_pack_variables_resolve_without_using_the_company_date()
    {
        var org = Org();
        org.Set("org.as_of", FactValue.Text("2020-01-01"));
        var policy = Policy(sections:
        [
            Section(clauses:
            [
                Clause(text: "{{org.roles.ai_governance_lead}} on {{as_of}} vs {{org.as_of}}; {{pack.id}} {{pack.version}} law {{pack.law_as_of}}."),
            ]),
        ]);

        var clause = OnlyClause(Run(policy, org));

        Assert.Equal("Head of Risk on 2026-10-01 vs 2020-01-01; peritum-core 0.1.0 law 2026-10-01.", clause.Text);
        Assert.Equal(["org.as_of", "org.roles.ai_governance_lead"], clause.FactsUsed);
    }

    [Fact]
    public void A_system_scoped_clause_is_included_when_any_system_matches()
    {
        var policy = Policy(
            "POL-AI-DEV",
            Eq("system.role", "provider"),
            [
                Section(clauses: [Clause("POL-AI-DEV-001", "Providers keep a file.")]),
            ]);

        var run = Run(policy, systems: Systems(("b", "deployer", "Beta"), ("a", "provider", "Alpha")));
        var clause = OnlyClause(run);

        Assert.Equal("Providers keep a file.", clause.Text);
        Assert.Equal("", clause.SystemId);
        Assert.Equal(["system.role"], clause.FactsUsed);

        var traces = run.Trace.Where(entry => entry.RuleId == "POL-AI-DEV-001").ToArray();
        Assert.Equal(["a", "b"], traces.Select(entry => entry.Subject).ToArray());
        Assert.Equal(["included", "excluded"], traces.Select(entry => entry.Result).ToArray());
        Assert.Equal(["system.role"], traces[0].FactsUsed);
        Assert.Equal(["system.role"], traces[1].FactsUsed);
        Assert.Equal("included", PolicyTrace(run, "POL-AI-DEV").Result);
        Assert.Equal("co", PolicyTrace(run, "POL-AI-DEV").Subject);
    }

    [Fact]
    public void A_system_condition_can_also_read_organisation_facts()
    {
        var policy = Policy(
            applies: new AllCondition(
            [
                Eq("org.has_ai_use", true),
                Eq("system.role", "provider"),
            ]),
            sections:
            [
                Section(clauses: [Clause(text: "Keep a file.")]),
            ]);
        var systems = new Dictionary<string, FactBag>(StringComparer.Ordinal)
        {
            ["a"] = RoleOnly("provider"),
        };

        var run = Run(policy, systems: systems);
        var clause = OnlyClause(run);
        var trace = Assert.Single(run.Trace, entry => entry.RuleId == "POL-AI-AUP-001");

        Assert.Equal("", clause.SystemId);
        Assert.Equal("a", trace.Subject);
        Assert.Equal("included", trace.Result);
        Assert.Equal(["org.has_ai_use", "system.role"], trace.FactsUsed);
        Assert.Equal(["org.has_ai_use", "system.role"], clause.FactsUsed);
    }

    [Fact]
    public void System_variables_render_once_per_matching_system_in_id_order()
    {
        var policy = Policy(
            "POL-AI-DEV",
            Eq("system.role", "provider"),
            [
                Section(clauses: [Clause("POL-AI-DEV-001", "{{system.name}} is in scope.")]),
            ]);

        var run = Run(
            policy,
            systems: Systems(
                ("b", "provider", "Beta"),
                ("a", "provider", "Alpha"),
                ("c", "deployer", "Gamma")));
        var clauses = Assert.Single(Assert.Single(run.Policies).Sections).Clauses;

        Assert.Equal(["a", "b"], clauses.Select(item => item.SystemId).ToArray());
        Assert.Equal(["Alpha is in scope.", "Beta is in scope."], clauses.Select(item => item.Text).ToArray());
        Assert.Equal(["system.name", "system.role"], clauses[0].FactsUsed);

        var traces = run.Trace.Where(entry => entry.RuleId == "POL-AI-DEV-001").ToArray();
        Assert.Equal(["a", "b", "c"], traces.Select(entry => entry.Subject).ToArray());
        Assert.Equal(["included", "included", "excluded"], traces.Select(entry => entry.Result).ToArray());
        Assert.Equal(["system.role"], traces[2].FactsUsed);
    }

    [Fact]
    public void A_system_variable_with_no_systems_gives_no_clause()
    {
        // A company described before its AI systems are listed still gets its policies; per-system clauses have no copies yet.
        var policy = Policy(sections: [Section(clauses: [Clause(text: "System {{system.name}}.")])]);

        var result = Run(policy);

        Assert.DoesNotContain(result.Policies.SelectMany(item => item.Sections).SelectMany(section => section.Clauses), clause => clause.Id == "POL-AI-AUP-001");
    }

    [Fact]
    public void Empty_sections_are_omitted()
    {
        var policy = Policy(sections:
        [
            Section(id: "dropped", heading: "Dropped", applies: Eq("org.has_ai_use", false), clauses: [Clause("POL-AI-AUP-001", "No.")]),
            Section(id: "kept", heading: "Kept", clauses: [Clause("POL-AI-AUP-002", "Yes.")]),
        ]);

        var section = Assert.Single(Assert.Single(Run(policy).Policies).Sections);

        Assert.Equal("kept", section.Id);
        Assert.Equal("Kept", section.Heading);
    }

    [Fact]
    public void Sections_and_clauses_keep_authored_order()
    {
        var policy = Policy(sections:
        [
            Section(
                "scope",
                "Scope",
                clauses:
                [
                    Clause("POL-AI-AUP-002", "Second."),
                    Clause("POL-AI-AUP-001", "First."),
                ]),
            Section("purpose", "Purpose", clauses: [Clause("POL-AI-AUP-003", "Third.")]),
        ]);

        var run = Run(policy);
        var sections = Assert.Single(run.Policies).Sections;

        Assert.Equal(["scope", "purpose"], sections.Select(section => section.Id).ToArray());
        Assert.Equal(["POL-AI-AUP-002", "POL-AI-AUP-001"], sections[0].Clauses.Select(clause => clause.Id).ToArray());
        Assert.Equal(
            ["POL-AI-AUP", "POL-AI-AUP/scope", "POL-AI-AUP-002", "POL-AI-AUP-001", "POL-AI-AUP/purpose", "POL-AI-AUP-003"],
            run.Trace.Select(entry => entry.RuleId).ToArray());
        Assert.All(run.Trace, entry => Assert.Equal("co", entry.Subject));
    }

    [Fact]
    public void Policies_are_ordered_by_id()
    {
        var security = Policy("POL-SEC-ISP", sections: [Section(clauses: [Clause("POL-SEC-ISP-001", "Security.")])]);
        var acceptableUse = Policy(sections: [Section(clauses: [Clause(text: "Use.")])]);

        var run = PolicyAssemblyEngine.Assemble([security, acceptableUse], Input());

        Assert.Equal(["POL-AI-AUP", "POL-SEC-ISP"], run.Policies.Select(policy => policy.Id).ToArray());
        Assert.Equal("POL-AI-AUP", run.Trace[0].RuleId);
        Assert.Equal("co", run.Trace[0].Subject);
    }

    [Fact]
    public void Plain_option_uses_plain_when_present_and_text_otherwise()
    {
        var policy = Policy(sections:
        [
            Section(clauses:
            [
                Clause("POL-AI-AUP-001", "Formal {{org.name}}.", plain: "Plain {{org.name}}."),
                Clause("POL-AI-AUP-002", "Only formal {{org.name}}.", plain: "   "),
            ]),
        ]);

        var plain = PolicyAssemblyEngine.Assemble([policy], Input() with { Plain = true });
        var formal = PolicyAssemblyEngine.Assemble([policy], Input());
        var plainClauses = plain.Policies[0].Sections[0].Clauses;
        var formalClauses = formal.Policies[0].Sections[0].Clauses;

        Assert.Equal("Plain Northwind.", plainClauses[0].Text);
        Assert.Equal("Only formal Northwind.", plainClauses[1].Text);
        Assert.Equal("Formal Northwind.", formalClauses[0].Text);
        Assert.Equal(["org.name"], plainClauses[0].FactsUsed);
    }

    [Fact]
    public void Plain_option_rejects_markdown_outside_the_subset()
    {
        var policy = Policy(sections:
        [
            Section(clauses: [Clause("POL-AI-AUP-001", "Formal text.", plain: "Use `code`.")]),
        ]);

        var error = Assert.Throws<PolicyAssemblyException>(() => PolicyAssemblyEngine.Assemble([policy], Input() with { Plain = true }));
        Assert.Contains("POL-AI-AUP-001", error.Message, StringComparison.Ordinal);
        Assert.Contains("Markdown subset", error.Message, StringComparison.Ordinal);
        var formal = PolicyAssemblyEngine.Assemble([policy], Input());
        Assert.Equal("Formal text.", Assert.Single(Assert.Single(Assert.Single(formal.Policies).Sections).Clauses).Text);
    }

    private static PolicyAssemblyRun Run(
        PolicyDocument policy,
        FactBag? org = null,
        IReadOnlyDictionary<string, FactBag>? systems = null) =>
        PolicyAssemblyEngine.Assemble([policy], Input(org, systems));

    private static PolicyAssemblyInput Input(
        FactBag? org = null,
        IReadOnlyDictionary<string, FactBag>? systems = null) =>
        new()
        {
            CompanyId = "co",
            Organisation = org ?? Org(),
            Systems = systems ?? new Dictionary<string, FactBag>(StringComparer.Ordinal),
            Variables = Registry,
            AsOf = new DateOnly(2026, 10, 1),
            PackId = "peritum-core",
            PackVersion = "0.1.0",
            PackLawAsOf = "2026-10-01",
        };

    private static FactBag Org()
    {
        var bag = new FactBag();
        bag.Set("org.name", FactValue.Text("Northwind"));
        bag.Set("org.has_ai_use", FactValue.Bool(true));
        bag.Set("org.roles.ai_governance_lead", FactValue.Text("Head of Risk"));
        return bag;
    }

    private static Dictionary<string, FactBag> Systems(params (string Id, string Role, string Name)[] items)
    {
        var map = new Dictionary<string, FactBag>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var bag = new FactBag();
            bag.Set("system.id", FactValue.Text(item.Id));
            bag.Set("system.role", FactValue.Text(item.Role));
            bag.Set("system.name", FactValue.Text(item.Name));
            map[item.Id] = bag;
        }

        return map;
    }

    private static FactBag RoleOnly(string role)
    {
        var bag = new FactBag();
        bag.Set("system.role", FactValue.Text(role));
        return bag;
    }

    private static PolicyDocument Policy(
        string id = "POL-AI-AUP",
        ConditionNode? applies = null,
        PolicySection[]? sections = null) =>
        new()
        {
            Id = id,
            Title = "AI Acceptable Use Policy",
            AppliesWhen = applies,
            OwnerRole = "ai_governance_lead",
            ReviewCycleMonths = 12,
            Status = "draft",
            Sections = sections ?? [Section()],
        };

    private static PolicySection Section(
        string id = "purpose",
        string heading = "Purpose and scope",
        ConditionNode? applies = null,
        ConditionNode? when = null,
        PolicyClause[]? clauses = null) =>
        new()
        {
            Id = id,
            Heading = heading,
            AppliesWhen = applies,
            When = when,
            Clauses = clauses ?? [Clause()],
        };

    private static PolicyClause Clause(
        string id = "POL-AI-AUP-001",
        string text = "Staff at **{{org.name}}** must follow the rules.",
        ConditionNode? when = null,
        string? plain = null) =>
        new()
        {
            Id = id,
            Text = text,
            Plain = plain,
            Implements = ["PAI-GOV-02", "PAI-GOV-01"],
            Sources = ["nist-ai-rmf:GOVERN-2.2", "euaia:art-4"],
            When = when,
            Status = "draft",
            Verify = true,
            VerifyNote = "Check the citation.",
        };

    private static AssembledClause OnlyClause(PolicyAssemblyRun run)
    {
        var policy = Assert.Single(run.Policies);
        var section = Assert.Single(policy.Sections);
        return Assert.Single(section.Clauses);
    }

    private static TraceEntry PolicyTrace(PolicyAssemblyRun run, string policyId) =>
        Assert.Single(run.Trace, entry => entry.RuleId == policyId && entry.Subject == "co");

    private static TraceEntry SectionTrace(PolicyAssemblyRun run, string ruleId) =>
        Assert.Single(run.Trace, entry => entry.RuleId == ruleId);

    private static FactCondition Eq(string fact, bool value) =>
        new(fact, ConditionOperator.Eq, [new BoolScalar(value)]);

    private static FactCondition Eq(string fact, string value) =>
        new(fact, ConditionOperator.Eq, [new StringScalar(value)]);
}
