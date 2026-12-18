using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Gap;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Tests;

public class GapEngineTests
{
    [Fact]
    public void Full_mapping_and_implemented_controls_are_met()
    {
        var run = Run(
            Company(("PAI-OVS-01", GapEngine.Implemented), ("PAI-OVS-02", GapEngine.Implemented)),
            [Ctrl("PAI-OVS-01"), Ctrl("PAI-OVS-02")],
            [Map("euaia:art-14", "full", "PAI-OVS-02", "PAI-OVS-01")],
            [Req("euaia:art-14", "euaia")]);

        var gap = Assert.Single(run.Requirements);
        Assert.Equal(GapEngine.Met, gap.Result);
        Assert.Equal(["PAI-OVS-01", "PAI-OVS-02"], gap.Controls);
        var coverage = Assert.Single(run.Frameworks);
        Assert.Equal("euaia", coverage.FrameworkId);
        Assert.Equal(1, coverage.Met);
        Assert.Equal(0, coverage.Partial);
        Assert.Equal(0, coverage.Gap);
        Assert.Equal(100, coverage.Percent);
        Assert.Equal(["PAI-OVS-01", "PAI-OVS-02"], run.Controls.Select(item => item.ControlId).ToArray());
    }

    [Fact]
    public void Partial_mapping_stays_partial_when_every_control_is_implemented()
    {
        var run = Run(
            Company(("PAI-RSK-01", GapEngine.Implemented)),
            [Ctrl("PAI-RSK-01")],
            [Map("euaia:art-9", GapEngine.Partial, "PAI-RSK-01")],
            [Req("euaia:art-9", "euaia")]);

        Assert.Equal(GapEngine.Partial, Assert.Single(run.Requirements).Result);
        Assert.Equal(0, Assert.Single(run.Frameworks).Percent);
        Assert.Equal(1, Assert.Single(run.Frameworks).Partial);
    }

    [Fact]
    public void Any_partial_control_makes_the_requirement_partial()
    {
        var run = Run(
            Company(("PAI-OVS-01", GapEngine.Implemented), ("PAI-OVS-02", GapEngine.Partial)),
            [Ctrl("PAI-OVS-01"), Ctrl("PAI-OVS-02")],
            [Map("euaia:art-14", "full", "PAI-OVS-01", "PAI-OVS-02")],
            [Req("euaia:art-14", "euaia")]);

        Assert.Equal(GapEngine.Partial, Assert.Single(run.Requirements).Result);
    }

    [Fact]
    public void A_partial_control_wins_over_a_control_that_is_none()
    {
        var run = Run(
            Company(("PAI-OVS-01", GapEngine.None), ("PAI-OVS-02", GapEngine.Partial)),
            [Ctrl("PAI-OVS-01"), Ctrl("PAI-OVS-02")],
            [Map("euaia:art-14", "full", "PAI-OVS-01", "PAI-OVS-02")],
            [Req("euaia:art-14", "euaia")]);

        Assert.Equal(GapEngine.Partial, Assert.Single(run.Requirements).Result);
    }

    [Fact]
    public void Full_mapping_with_a_control_at_none_is_a_gap()
    {
        var run = Run(
            Company(("PAI-OVS-01", GapEngine.Implemented), ("PAI-OVS-02", GapEngine.None)),
            [Ctrl("PAI-OVS-01"), Ctrl("PAI-OVS-02")],
            [Map("euaia:art-14", "full", "PAI-OVS-01", "PAI-OVS-02")],
            [Req("euaia:art-14", "euaia")]);

        Assert.Equal(GapEngine.Gap, Assert.Single(run.Requirements).Result);
        Assert.Equal(0, Assert.Single(run.Frameworks).Percent);
        Assert.Equal(1, Assert.Single(run.Frameworks).Gap);
    }

    [Fact]
    public void Partial_mapping_with_a_none_control_stays_partial()
    {
        var run = Run(
            Company(("PAI-RSK-01", GapEngine.None)),
            [Ctrl("PAI-RSK-01")],
            [Map("euaia:art-9", GapEngine.Partial, "PAI-RSK-01")],
            [Req("euaia:art-9", "euaia")]);

        Assert.Equal(GapEngine.Partial, Assert.Single(run.Requirements).Result);
    }

    [Fact]
    public void A_requirement_with_no_mapping_is_a_gap()
    {
        var run = Run(
            Company(),
            [Ctrl("PAI-OVS-01")],
            [],
            [Req("euaia:art-14", "euaia")]);

        var gap = Assert.Single(run.Requirements);
        Assert.Equal(GapEngine.Gap, gap.Result);
        Assert.Empty(gap.Controls);
        Assert.Empty(run.Controls);
        Assert.DoesNotContain(run.Trace, entry => entry.Step == "control");
    }

    [Fact]
    public void Company_status_overrides_the_default()
    {
        var run = Run(
            Company(GapEngine.None, ("PAI-SEC-01", GapEngine.Implemented)),
            [Ctrl("PAI-SEC-01"), Ctrl("PAI-SEC-02")],
            [
                Map("iso27001:A.5.1", "full", "PAI-SEC-01"),
                Map("iso27001:A.5.2", "full", "PAI-SEC-02"),
            ],
            [Req("iso27001:A.5.1", "iso27001"), Req("iso27001:A.5.2", "iso27001")]);

        Assert.Equal(GapEngine.Met, GapOf(run, "iso27001:A.5.1").Result);
        Assert.Equal(GapEngine.Gap, GapOf(run, "iso27001:A.5.2").Result);
        Assert.Equal(GapEngine.CompanyStatus, Status(run, "PAI-SEC-01").RuleId);
        Assert.Equal(GapEngine.Implemented, Status(run, "PAI-SEC-01").Status);
        Assert.Equal(GapEngine.CompanyDefault, Status(run, "PAI-SEC-02").RuleId);
        Assert.Equal(GapEngine.None, Status(run, "PAI-SEC-02").Status);
        Assert.Equal(50, Assert.Single(run.Frameworks).Percent);
    }

    [Fact]
    public void A_control_whose_condition_is_false_is_not_selected()
    {
        var run = Run(
            Company(("PAI-OVS-01", GapEngine.Partial), ("PAI-OVS-02", GapEngine.Implemented)),
            [
                Ctrl("PAI-OVS-01", "org.has_ai_systems", false),
                Ctrl("PAI-OVS-02"),
            ],
            [Map("euaia:art-14", "full", "PAI-OVS-01", "PAI-OVS-02")],
            [Req("euaia:art-14", "euaia")],
            Facts(("org.has_ai_systems", true)));

        var gap = Assert.Single(run.Requirements);
        Assert.Equal(GapEngine.Met, gap.Result);
        Assert.Equal(["PAI-OVS-02"], gap.Controls);
        Assert.Equal(["org.has_ai_systems"], gap.FactsUsed);
        Assert.Contains(run.Trace, entry =>
            entry.Step == "control" &&
            entry.Subject == "PAI-OVS-01" &&
            entry.RuleId == "euaia:art-14" &&
            entry.Result == "not_selected" &&
            entry.FactsUsed.Contains("org.has_ai_systems"));
        Assert.Contains(run.Trace, entry =>
            entry.Step == "gap" &&
            entry.Subject == "example-co" &&
            entry.RuleId == "euaia:art-14" &&
            entry.Result == GapEngine.Met &&
            entry.FactsUsed.Contains("org.has_ai_systems"));
    }

    [Fact]
    public void Full_mapping_with_no_applicable_control_is_a_gap()
    {
        var run = Run(
            Company(("PAI-OVS-01", GapEngine.Implemented)),
            [Ctrl("PAI-OVS-01", "org.has_ai_systems")],
            [Map("euaia:art-14", "full", "PAI-OVS-01")],
            [Req("euaia:art-14", "euaia")],
            Facts(("org.has_ai_systems", false)));

        Assert.Equal(GapEngine.Gap, Assert.Single(run.Requirements).Result);
        Assert.Empty(Assert.Single(run.Requirements).Controls);
    }

    [Fact]
    public void Partial_mapping_with_no_applicable_control_stays_partial()
    {
        var run = Run(
            Company(("PAI-RSK-01", GapEngine.Implemented)),
            [Ctrl("PAI-RSK-01", "org.has_ai_systems")],
            [Map("euaia:art-9", GapEngine.Partial, "PAI-RSK-01")],
            [Req("euaia:art-9", "euaia")],
            Facts(("org.has_ai_systems", false)));

        Assert.Equal(GapEngine.Partial, Assert.Single(run.Requirements).Result);
    }

    [Fact]
    public void Framework_percent_counts_only_met_requirements()
    {
        var run = Run(
            Company(("PAI-A-01", GapEngine.Implemented), ("PAI-A-02", GapEngine.Implemented), ("PAI-A-03", GapEngine.None)),
            [Ctrl("PAI-A-01"), Ctrl("PAI-A-02"), Ctrl("PAI-A-03")],
            [
                Map("gdpr:art-5", "full", "PAI-A-01"),
                Map("gdpr:art-6", GapEngine.Partial, "PAI-A-02"),
                Map("gdpr:art-32", "full", "PAI-A-03"),
            ],
            [
                Req("gdpr:art-32", "gdpr"),
                Req("gdpr:art-5", "gdpr"),
                Req("gdpr:art-6", "gdpr"),
            ]);

        Assert.Equal(["gdpr:art-32", "gdpr:art-5", "gdpr:art-6"], run.Requirements.Select(item => item.RequirementId).ToArray());
        Assert.Equal([GapEngine.Gap, GapEngine.Met, GapEngine.Partial], run.Requirements.Select(item => item.Result).ToArray());
        var coverage = Assert.Single(run.Frameworks);
        Assert.Equal(1, coverage.Met);
        Assert.Equal(1, coverage.Partial);
        Assert.Equal(1, coverage.Gap);
        Assert.Equal(3, coverage.Total);
        Assert.Equal(33, coverage.Percent);
        Assert.Contains(run.Trace, entry => entry.Step == "coverage" && entry.Subject == "gdpr" && entry.RuleId == "coverage" && entry.Result == "33");
    }

    [Fact]
    public void Two_of_three_met_is_66_percent()
    {
        var run = Run(
            Company(("PAI-A-01", GapEngine.Implemented), ("PAI-A-02", GapEngine.Implemented), ("PAI-A-03", GapEngine.None)),
            [Ctrl("PAI-A-01"), Ctrl("PAI-A-02"), Ctrl("PAI-A-03")],
            [
                Map("gdpr:art-5", "full", "PAI-A-01"),
                Map("gdpr:art-6", "full", "PAI-A-02"),
                Map("gdpr:art-32", "full", "PAI-A-03"),
            ],
            [Req("gdpr:art-5", "gdpr"), Req("gdpr:art-6", "gdpr"), Req("gdpr:art-32", "gdpr")]);

        Assert.Equal(66, Assert.Single(run.Frameworks).Percent);
    }

    [Fact]
    public void Frameworks_are_scored_separately_and_sorted_by_id()
    {
        var run = Run(
            Company(("PAI-A-01", GapEngine.Implemented), ("PAI-A-02", GapEngine.None)),
            [Ctrl("PAI-A-01"), Ctrl("PAI-A-02")],
            [Map("nist:one", "full", "PAI-A-01"), Map("euaia:one", "full", "PAI-A-02")],
            [Req("nist:one", "nist-ai-rmf"), Req("euaia:one", "euaia")]);

        Assert.Equal(["euaia", "nist-ai-rmf"], run.Frameworks.Select(item => item.FrameworkId).ToArray());
        Assert.Equal(0, run.Frameworks[0].Percent);
        Assert.Equal(100, run.Frameworks[1].Percent);
    }

    [Fact]
    public void The_same_inputs_produce_the_same_trace()
    {
        var first = Run(
            Company(("PAI-OVS-02", GapEngine.Implemented), ("PAI-OVS-01", GapEngine.Partial)),
            [Ctrl("PAI-OVS-02", "org.has_ai_systems"), Ctrl("PAI-OVS-01")],
            [Map("euaia:art-14", "full", "PAI-OVS-02", "PAI-OVS-01")],
            [Req("euaia:art-14", "euaia", "sys-b"), Req("euaia:art-14", "euaia", "sys-a")],
            FactsWithSystems(("org.has_ai_systems", true), ("sys-b", ("org.has_ai_systems", true)), ("sys-a", ("org.has_ai_systems", true))));
        var second = Run(
            Company(("PAI-OVS-02", GapEngine.Implemented), ("PAI-OVS-01", GapEngine.Partial)),
            [Ctrl("PAI-OVS-02", "org.has_ai_systems"), Ctrl("PAI-OVS-01")],
            [Map("euaia:art-14", "full", "PAI-OVS-02", "PAI-OVS-01")],
            [Req("euaia:art-14", "euaia", "sys-b"), Req("euaia:art-14", "euaia", "sys-a")],
            FactsWithSystems(("org.has_ai_systems", true), ("sys-b", ("org.has_ai_systems", true)), ("sys-a", ("org.has_ai_systems", true))));

        Assert.Equal(Signature(first), Signature(second));
        Assert.Equal(["sys-a", "sys-b"], first.Requirements.Select(item => item.SystemId).ToArray());
        Assert.Contains(first.Trace, entry => entry.Step == "control" && entry.Subject == "sys-a/PAI-OVS-01");
        Assert.Equal(GapEngine.Partial, first.Requirements[0].Result);
    }

    [Fact]
    public void A_system_requirement_reads_the_system_fact_bag()
    {
        var org = new FactBag();
        var system = new FactBag();
        system.Set("system.personal_data", FactValue.Bool(true));
        var facts = new DerivedFactSet(org, new Dictionary<string, FactBag>(StringComparer.Ordinal) { ["hire"] = system });

        var run = GapEngine.Evaluate(
            Company(("PAI-PRV-01", GapEngine.Implemented)),
            [Ctrl("PAI-PRV-01", "system.personal_data")],
            [Map("gdpr:art-6", "full", "PAI-PRV-01")],
            [Req("gdpr:art-6", "gdpr", "hire")],
            facts);

        Assert.Equal(GapEngine.Met, Assert.Single(run.Requirements).Result);
        Assert.Equal(["system.personal_data"], Assert.Single(run.Requirements).FactsUsed);
    }

    [Fact]
    public void An_unknown_status_is_needs_review_and_the_requirement_is_a_gap()
    {
        var run = Run(
            Company(("PAI-OVS-01", "done")),
            [Ctrl("PAI-OVS-01")],
            [Map("euaia:art-14", "full", "PAI-OVS-01")],
            [Req("euaia:art-14", "euaia")]);

        Assert.Equal(GapEngine.NeedsReview, Status(run, "PAI-OVS-01").Status);
        Assert.Equal(GapEngine.CompanyStatus, Status(run, "PAI-OVS-01").RuleId);
        Assert.Equal(GapEngine.Gap, Assert.Single(run.Requirements).Result);
    }

    [Fact]
    public void A_missing_default_is_needs_review()
    {
        var run = Run(
            Company(fallback: null),
            [Ctrl("PAI-OVS-01")],
            [Map("euaia:art-14", "full", "PAI-OVS-01")],
            [Req("euaia:art-14", "euaia")]);

        Assert.Equal(GapEngine.NeedsReview, Status(run, "PAI-OVS-01").Status);
        Assert.Equal(GapEngine.MissingStatus, Status(run, "PAI-OVS-01").RuleId);
        Assert.Equal(GapEngine.Gap, Assert.Single(run.Requirements).Result);
    }

    [Fact]
    public void A_missing_fact_is_an_error()
    {
        var ex = Assert.Throws<ConditionEvaluationException>(() => Run(
            Company(("PAI-OVS-01", GapEngine.Implemented)),
            [Ctrl("PAI-OVS-01", "org.has_ai_systems")],
            [Map("euaia:art-14", "full", "PAI-OVS-01")],
            [Req("euaia:art-14", "euaia")]));

        Assert.Contains("PAI-OVS-01", ex.Message, StringComparison.Ordinal);
        Assert.Contains("org.has_ai_systems", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_organisational_requirement_does_not_invent_system_facts()
    {
        var ex = Assert.Throws<ConditionEvaluationException>(() => Run(
            Company(("PAI-PRV-01", GapEngine.Implemented)),
            [Ctrl("PAI-PRV-01", "system.personal_data")],
            [Map("gdpr:art-6", "full", "PAI-PRV-01")],
            [Req("gdpr:art-6", "gdpr")]));

        Assert.Contains("system.personal_data", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Duplicate_mappings_controls_and_selections_are_errors()
    {
        Assert.Contains(
            "more than one mapping",
            Assert.Throws<ConditionEvaluationException>(() => Run(
                Company(),
                [Ctrl("PAI-OVS-01")],
                [Map("euaia:art-14", "full", "PAI-OVS-01"), Map("euaia:art-14", GapEngine.Partial, "PAI-OVS-01")],
                [Req("euaia:art-14", "euaia")])).Message,
            StringComparison.Ordinal);

        Assert.Contains(
            "duplicated",
            Assert.Throws<ConditionEvaluationException>(() => Run(
                Company(),
                [Ctrl("PAI-OVS-01"), Ctrl("PAI-OVS-01")],
                [Map("euaia:art-14", "full", "PAI-OVS-01")],
                [Req("euaia:art-14", "euaia")])).Message,
            StringComparison.Ordinal);

        Assert.Contains(
            "selected twice",
            Assert.Throws<ConditionEvaluationException>(() => Run(
                Company(),
                [Ctrl("PAI-OVS-01")],
                [Map("euaia:art-14", "full", "PAI-OVS-01")],
                [Req("euaia:art-14", "euaia"), Req("euaia:art-14", "euaia")])).Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_mapped_control_missing_from_the_library_is_an_error()
    {
        var ex = Assert.Throws<ConditionEvaluationException>(() => Run(
            Company(),
            [],
            [Map("euaia:art-14", "full", "PAI-NOPE-01")],
            [Req("euaia:art-14", "euaia")]));

        Assert.Contains("PAI-NOPE-01", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unused_mapping_does_not_fail_the_run()
    {
        var run = Run(
            Company(("PAI-OVS-01", GapEngine.Implemented)),
            [Ctrl("PAI-OVS-01")],
            [Map("euaia:art-14", "full", "PAI-OVS-01"), Map("euaia:missing", "full", "PAI-NOPE-01")],
            [Req("euaia:art-14", "euaia")]);

        Assert.Equal(GapEngine.Met, Assert.Single(run.Requirements).Result);
    }

    [Fact]
    public void An_unknown_system_is_an_error()
    {
        var ex = Assert.Throws<ConditionEvaluationException>(() => Run(
            Company(("PAI-OVS-01", GapEngine.Implemented)),
            [Ctrl("PAI-OVS-01")],
            [Map("euaia:art-14", "full", "PAI-OVS-01")],
            [Req("euaia:art-14", "euaia", "missing")]));

        Assert.Contains("missing", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void No_selected_requirements_produce_no_coverage()
    {
        var run = Run(Company(), [], [], []);
        Assert.Empty(run.Requirements);
        Assert.Empty(run.Frameworks);
        Assert.Empty(run.Controls);
        Assert.Empty(run.Trace);
    }

    [Fact]
    public void Fact_bags_are_required()
    {
        Assert.Throws<ConditionEvaluationException>(() =>
            GapEngine.Evaluate(Company(), [], [], [], null!));
    }

    private static GapRun Run(
        Company company,
        IReadOnlyList<Control> controls,
        IReadOnlyList<ControlMapping> mappings,
        IReadOnlyList<SelectedRequirement> requirements,
        DerivedFactSet? facts = null) =>
        GapEngine.Evaluate(company, controls, mappings, requirements, facts ?? Facts());

    private static RequirementGap GapOf(GapRun run, string requirement) =>
        run.Requirements.Single(item => item.RequirementId == requirement);

    private static ControlAssessment Status(GapRun run, string control) =>
        run.Controls.Single(item => item.ControlId == control);

    private static string Signature(GapRun run) =>
        string.Join(
            "\n",
            run.Trace.Select(entry =>
                string.Join("|", [entry.Step, entry.Subject, entry.RuleId, entry.Result, string.Join(",", entry.FactsUsed)])));

    private static Company Company(params (string Id, string Status)[] statuses) =>
        Company(GapEngine.None, statuses);

    private static Company Company(string? fallback, params (string Id, string Status)[] statuses) => new()
    {
        Id = "example-co",
        Name = "Example",
        Controls = new CompanyControls
        {
            Default = fallback,
            Status = statuses.ToDictionary(pair => pair.Id, pair => pair.Status, StringComparer.Ordinal),
        },
    };

    private static Control Ctrl(string id, string? fact = null, bool equals = true) => new()
    {
        Id = id,
        Title = id,
        Objective = id,
        Domain = "oversight",
        Type = "preventive",
        AppliesWhen = fact is null ? null : new FactCondition(fact, ConditionOperator.Eq, [new BoolScalar(equals)]),
        Status = Schema.Draft,
    };

    private static ControlMapping Map(string requirement, string coverage, params string[] controls) => new()
    {
        Requirement = requirement,
        Coverage = coverage,
        Controls = controls,
    };

    private static SelectedRequirement Req(string id, string framework, string system = "") => new()
    {
        RequirementId = id,
        FrameworkId = framework,
        SystemId = system,
    };

    private static DerivedFactSet Facts(params (string Path, bool Value)[] values)
    {
        var bag = new FactBag();
        foreach (var value in values)
            bag.Set(value.Path, FactValue.Bool(value.Value));
        return new DerivedFactSet(bag, new Dictionary<string, FactBag>(StringComparer.Ordinal));
    }

    private static DerivedFactSet FactsWithSystems(
        (string Path, bool Value) org,
        params (string System, (string Path, bool Value) Fact)[] systems)
    {
        var organisation = new FactBag();
        organisation.Set(org.Path, FactValue.Bool(org.Value));
        var bags = new Dictionary<string, FactBag>(StringComparer.Ordinal);
        foreach (var system in systems)
        {
            var bag = new FactBag();
            bag.Set(system.Fact.Path, FactValue.Bool(system.Fact.Value));
            bags[system.System] = bag;
        }

        return new DerivedFactSet(organisation, bags);
    }
}
