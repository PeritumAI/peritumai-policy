using Peritum.Policy.Core.Applicability;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Tests;

public class ApplicabilityEngineTests
{
    private static readonly DateOnly AsOf = new(2026, 10, 1);

    [Fact]
    public void Listed_framework_is_voluntary_and_an_unlisted_one_is_not_selected()
    {
        var company = Org(voluntary: ["iso27001"]);
        var rules = new[]
        {
            Voluntary("soc2"),
            Voluntary("iso27001"),
        };

        var run = ApplicabilityEngine.Evaluate(company, [], rules, new ClassificationRun(), [], AsOf);

        var iso = One(run, "iso27001");
        var soc = One(run, "soc2");
        Assert.Equal("voluntary", iso.Result);
        Assert.Equal("not_applicable", soc.Result);
        Assert.Equal("not selected", soc.Reason);
        Assert.Equal(["iso27001", "soc2"], run.Frameworks.Select(item => item.FrameworkId).ToArray());
        Assert.Contains(run.Trace, entry =>
            entry.Step == "applicability" &&
            entry.Subject == "iso27001" &&
            entry.RuleId == iso.RuleId &&
            entry.Result == "voluntary" &&
            entry.FactsUsed.Contains("org.voluntary_frameworks"));
    }

    [Fact]
    public void First_matching_rule_wins_and_later_rules_are_not_applied()
    {
        var company = Org();
        var rules = new[]
        {
            new ApplicabilityRuleSet
            {
                Id = "gdpr",
                Rules =
                [
                    Rule("gdpr-first", "mandatory", "established", Eq("org.public_body", false)),
                    Rule("gdpr-second", "not_applicable", "later", Eq("org.public_body", false)),
                ],
            },
        };

        var run = ApplicabilityEngine.Evaluate(company, [], rules, new ClassificationRun(), [], AsOf);

        Assert.Equal("mandatory", One(run, "gdpr").Result);
        Assert.Equal("gdpr-first", One(run, "gdpr").RuleId);
        Assert.Equal("established", One(run, "gdpr").Reason);
        Assert.DoesNotContain(run.Trace, entry => entry.RuleId == "gdpr-second");
    }

    [Fact]
    public void A_threshold_stored_on_the_rule_decides_the_result()
    {
        var company = Org(consumerRecords: 150_000);
        var met = ApplicabilityEngine.Evaluate(company, [], [CountRule(100_000)], new ClassificationRun(), [], AsOf);
        var missed = ApplicabilityEngine.Evaluate(company, [], [CountRule(200_000)], new ClassificationRun(), [], AsOf);

        Assert.Equal("mandatory", One(met, "ccpa").Result);
        Assert.Equal("ccpa-count", One(met, "ccpa").RuleId);
        Assert.Contains("org.data.consumer_records_count", One(met, "ccpa").FactsUsed);
        Assert.Equal("not_applicable", One(missed, "ccpa").Result);
        Assert.Equal("ccpa-below", One(missed, "ccpa").RuleId);
    }

    [Fact]
    public void Missing_catalogue_still_returns_applicability_and_no_requirements()
    {
        var company = Org();
        var rules = new[]
        {
            new ApplicabilityRuleSet
            {
                Id = "gdpr",
                Rules = [Rule("gdpr-on", "mandatory", "personal data")],
            },
        };

        var run = ApplicabilityEngine.Evaluate(company, [], rules, new ClassificationRun(), [], AsOf);

        Assert.Equal("mandatory", One(run, "gdpr").Result);
        Assert.Empty(run.Requirements);
    }

    [Fact]
    public void Not_applicable_framework_does_not_select_its_requirements()
    {
        var company = Org();
        var catalogue = Catalogue(
            "soc2",
            Req("soc2:CC1.1"));
        var run = ApplicabilityEngine.Evaluate(
            company,
            [],
            [Voluntary("soc2")],
            new ClassificationRun(),
            [catalogue],
            AsOf);

        Assert.Equal("not_applicable", One(run, "soc2").Result);
        Assert.Empty(run.Requirements);
    }

    [Fact]
    public void Needs_review_still_selects_organisational_requirements()
    {
        var company = Org();
        var catalogue = Catalogue("nis2", Req("nis2:art-21"));
        var rules = new[]
        {
            new ApplicabilityRuleSet
            {
                Id = "nis2",
                Rules = [Rule("nis2-review", "needs_review", "size and transposition")],
            },
        };

        var run = ApplicabilityEngine.Evaluate(company, [], rules, new ClassificationRun(), [catalogue], AsOf);

        var selected = Assert.Single(run.Requirements);
        Assert.Equal("nis2:art-21", selected.RequirementId);
        Assert.Equal("", selected.SystemId);
        Assert.Equal("in_force", selected.Temporal);
        Assert.Equal("nis2-review", selected.ApplicabilityRuleId);
    }

    [Fact]
    public void Timeline_is_upcoming_before_applies_from_and_in_force_from_that_date()
    {
        var company = Org(new AiSystem { Id = "s", AnnexIii = [] });
        var catalogue = Catalogue(
            "euaia",
            Req("euaia:later", roles: ["provider"], tiers: ["high"], group: "later"),
            Req("euaia:today", roles: ["provider"], tiers: ["high"], group: "today"),
            Req("euaia:open", roles: ["provider"], tiers: ["high"]));
        catalogue = catalogue with
        {
            Timeline =
            [
                new TimelineEntry { Id = "later", AppliesFrom = "2026-10-02" },
                new TimelineEntry { Id = "today", AppliesFrom = "2026-10-01" },
            ],
        };

        var run = EvaluateEuaia(company, catalogue);

        Assert.Equal("upcoming", Selected(run, "euaia:later").Temporal);
        Assert.Equal("in_force", Selected(run, "euaia:today").Temporal);
        Assert.Equal("in_force", Selected(run, "euaia:open").Temporal);
    }

    [Fact]
    public void Timeline_stays_in_force_on_applies_until_and_drops_the_next_day()
    {
        var company = Org(new AiSystem { Id = "s", AnnexIii = [] });
        var catalogue = Catalogue(
            "euaia",
            Req("euaia:last", roles: ["provider"], tiers: ["high"], group: "last"),
            Req("euaia:gone", roles: ["provider"], tiers: ["high"], group: "gone"));
        catalogue = catalogue with
        {
            Timeline =
            [
                new TimelineEntry { Id = "last", AppliesFrom = "2020-01-01", AppliesUntil = "2026-10-01" },
                new TimelineEntry { Id = "gone", AppliesFrom = "2020-01-01", AppliesUntil = "2026-09-30" },
            ],
        };

        var run = EvaluateEuaia(company, catalogue);

        Assert.Equal("in_force", Selected(run, "euaia:last").Temporal);
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:gone");
        Assert.Contains(run.Trace, entry =>
            entry.Step == "requirement" &&
            entry.RuleId == "euaia:gone" &&
            entry.Result == "not_selected");
    }

    [Fact]
    public void Role_tier_and_applies_when_select_provider_and_deployer_duties_without_fria()
    {
        var company = Org(new AiSystem
        {
            Id = "hire",
            Role = "deployer",
            AnnexIii = ["employment_recruitment"],
        });
        var fria = new AnyCondition(
        [
            Eq("org.public_body", true),
            Eq("org.provides_public_service", true),
            Contains("system.annex_iii", "essential_services_credit"),
            Contains("system.annex_iii", "essential_services_life_health_insurance"),
        ]);
        var catalogue = Catalogue(
            "euaia",
            Req("euaia:art-9", roles: ["provider"], tiers: ["high"], group: "high"),
            Req("euaia:art-26", roles: ["deployer"], tiers: ["high"], group: "high"),
            Req("euaia:art-27", roles: ["deployer"], tiers: ["high"], group: "high", when: fria),
            Req("euaia:art-5", roles: ["provider"], tiers: ["prohibited"], group: "high"));
        catalogue = catalogue with
        {
            Timeline = [new TimelineEntry { Id = "high", AppliesFrom = "2027-12-02" }],
        };

        var run = ApplicabilityEngine.Evaluate(
            company,
            [],
            [Always("euaia", "mandatory")],
            Classified(("hire", "high", ["provider", "deployer"])),
            [catalogue],
            AsOf);

        Assert.Equal("upcoming", Selected(run, "euaia:art-9", "hire").Temporal);
        Assert.Equal("upcoming", Selected(run, "euaia:art-26", "hire").Temporal);
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-27");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-5");
        Assert.Contains(run.Trace, entry =>
            entry.Step == "requirement" &&
            entry.Subject == "hire" &&
            entry.RuleId == "euaia:art-27" &&
            entry.Result == "not_selected" &&
            entry.FactsUsed.Contains("org.public_body") &&
            entry.FactsUsed.Contains("system.annex_iii"));
    }

    [Fact]
    public void Derived_eu_nexus_is_available_to_applicability_rules()
    {
        var company = Org() with
        {
            Profile = Org().Profile with { Establishments = ["IE"], Markets = [] },
        };
        var derived = new DerivedFactRule[]
        {
            new()
            {
                Id = "derive-org-established-in-eu",
                Fact = "org.established_in_eu",
                When = Contains("org.establishments", "IE"),
                Value = true,
                Otherwise = false,
            },
            new()
            {
                Id = "derive-org-eu-nexus",
                Fact = "org.eu_nexus",
                Compute = "org_eu_nexus",
            },
        };
        var rules = new[]
        {
            new ApplicabilityRuleSet
            {
                Id = "euaia",
                Rules =
                [
                    Rule("euaia-on", "mandatory", "EU nexus", Eq("org.eu_nexus", true)),
                    Rule("euaia-off", "not_applicable", "no nexus"),
                ],
            },
        };

        var run = ApplicabilityEngine.Evaluate(company, derived, rules, new ClassificationRun(), [], AsOf);

        Assert.Equal("mandatory", One(run, "euaia").Result);
        Assert.Contains("org.eu_nexus", One(run, "euaia").FactsUsed);
    }

    [Fact]
    public void A_company_system_without_a_classification_is_an_error()
    {
        var company = Org(new AiSystem { Id = "s", AnnexIii = [] });
        var error = Assert.Throws<ConditionEvaluationException>(() =>
            ApplicabilityEngine.Evaluate(
                company,
                [],
                [Always("euaia", "mandatory")],
                new ClassificationRun(),
                [],
                AsOf));

        Assert.Contains("s", error.Message, StringComparison.Ordinal);
    }

    private static ApplicabilityRun EvaluateEuaia(Company company, FrameworkBundle catalogue) =>
        ApplicabilityEngine.Evaluate(
            company,
            [],
            [Always("euaia", "mandatory")],
            Classified(("s", "high", ["provider"])),
            [catalogue],
            AsOf);

    private static ApplicabilityRuleSet CountRule(int threshold) => new()
    {
        Id = "ccpa",
        Rules =
        [
            Rule(
                "ccpa-count",
                "mandatory",
                "count threshold",
                new FactCondition("org.data.consumer_records_count", ConditionOperator.Gte, [new NumberScalar(threshold)])),
            Rule("ccpa-below", "not_applicable", "below threshold"),
        ],
    };

    private static ApplicabilityRuleSet Voluntary(string id) => new()
    {
        Id = id,
        Rules =
        [
            Rule(id + "-yes", "voluntary", "Listed in profile.voluntary_frameworks.", Contains("org.voluntary_frameworks", id)),
            Rule(id + "-no", "not_applicable", "not selected"),
        ],
    };

    private static ApplicabilityRuleSet Always(string id, string result) => new()
    {
        Id = id,
        Rules = [Rule(id + "-on", result, result)],
    };

    private static ApplicabilityRule Rule(string id, string result, string reason, ConditionNode? when = null) => new()
    {
        Id = id,
        Result = result,
        Reason = reason,
        When = when,
    };

    private static FrameworkBundle Catalogue(string id, params Requirement[] requirements) => new()
    {
        Framework = new Framework { Id = id },
        Requirements = requirements,
    };

    private static Requirement Req(
        string id,
        string[]? roles = null,
        string[]? tiers = null,
        string? group = null,
        ConditionNode? when = null) => new()
    {
        Id = id,
        Title = id,
        AppliesTo = roles is null && tiers is null
            ? null
            : new AppliesTo { Roles = roles ?? [], Tiers = tiers ?? [] },
        AppliesWhen = when,
        TimelineGroup = group,
    };

    private static FrameworkApplicability One(ApplicabilityRun run, string id) =>
        Assert.Single(run.Frameworks, item => item.FrameworkId == id);

    private static SelectedRequirement Selected(ApplicabilityRun run, string requirementId, string? systemId = null)
    {
        if (systemId is null)
            return Assert.Single(run.Requirements, item => item.RequirementId == requirementId);
        return Assert.Single(run.Requirements, item => item.RequirementId == requirementId && item.SystemId == systemId);
    }

    private static ClassificationRun Classified(params (string Id, string Tier, string[] Roles)[] systems) => new()
    {
        Systems = systems.Select(system => new SystemClassification
        {
            SystemId = system.Id,
            Tier = system.Tier,
            Roles = system.Roles,
            Confidence = "determined",
        }).ToArray(),
    };

    private static Company Org(
        AiSystem? system = null,
        IReadOnlyList<string>? voluntary = null,
        long consumerRecords = 0) => new()
    {
        Id = "co",
        Name = "Co",
        Profile = new CompanyProfile
        {
            PublicBody = false,
            ProvidesPublicService = false,
            Establishments = ["IE"],
            Markets = ["EU"],
            Sectors = ["retail_ecommerce"],
            Employees = 10,
            FinancialEntityType = "none",
            VoluntaryFrameworks = voluntary ?? [],
            Data = new ProfileData
            {
                PersonalData = true,
                DataSubjectsIn = ["EU"],
                ConsumerRecordsCount = consumerRecords,
            },
        },
        AiSystems = system is null ? [] : [system],
    };

    private static FactCondition Eq(string fact, bool value) =>
        new(fact, ConditionOperator.Eq, [new BoolScalar(value)]);

    private static FactCondition Contains(string fact, string value) =>
        new(fact, ConditionOperator.Contains, [new StringScalar(value)]);
}
