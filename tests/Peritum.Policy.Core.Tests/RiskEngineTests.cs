using System.Globalization;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Content.Yaml;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Risk;

namespace Peritum.Policy.Core.Tests;

public class RiskEngineTests
{
    [Fact]
    public void Modifiers_clamp_at_5_and_at_1()
    {
        var high = Run(Org("RSK-OPS-01", 5, 5, Mod(4, 4)));
        Assert.Equal(5, high.InherentLikelihood);
        Assert.Equal(5, high.InherentImpact);
        Assert.Equal(25, high.InherentScore);

        var low = Run(Org("RSK-OPS-02", 1, 1, Mod(-4, -4)));
        Assert.Equal(1, low.InherentLikelihood);
        Assert.Equal(1, low.InherentImpact);
        Assert.Equal(1, low.InherentScore);
    }

    [Fact]
    public void Partial_controls_on_the_same_dimension_reduce_by_one()
    {
        var scenario = System("RSK-FAIR-01", 4, 3, Mit("PAI-DAT-01", "likelihood", 1), Mit("PAI-DAT-02", "likelihood", 1));
        var row = Run(scenario, ("PAI-DAT-01", "partial"), ("PAI-DAT-02", "partial"));
        Assert.Equal(1m, row.Mitigations.Sum(item => item.Credit));
        Assert.Equal(3, row.ResidualLikelihood);
        Assert.Equal(3, row.ResidualImpact);
        Assert.Equal(9, row.ResidualScore);
    }

    [Fact]
    public void Reduction_is_capped_at_3()
    {
        var mitigations = Enumerable.Range(1, 5)
            .Select(index => Mit("PAI-SEC-0" + index.ToString(CultureInfo.InvariantCulture), "likelihood", 1))
            .ToArray();
        var scenario = System("RSK-SEC-01", 5, 2, mitigations);
        var statuses = mitigations.Select(item => (item.Control, "implemented")).ToArray();
        var row = Run(scenario, statuses);
        Assert.Equal(5m, row.Mitigations.Sum(item => item.Credit));
        Assert.Equal(2, row.ResidualLikelihood);
        Assert.Equal(2, row.ResidualImpact);
    }

    [Fact]
    public void Prohibited_override_ignores_mitigations()
    {
        var mitigations = Enumerable.Range(1, 5)
            .Select(index => Mit("PAI-RSK-0" + index.ToString(CultureInfo.InvariantCulture), "likelihood", 1))
            .ToArray();
        var scenario = new RiskScenario
        {
            Id = Schema.ProhibitedPracticeRiskId,
            Title = "Prohibited practice",
            Level = "system",
            Category = "legal",
            Base = new RiskBase { Likelihood = 1, Impact = 1 },
            Mitigations = mitigations,
            OwnerRole = "ai_governance_lead",
        };
        var company = Company("low") with { Controls = new CompanyControls { Default = "implemented" } };
        var classification = new ClassificationRun
        {
            Systems = [new SystemClassification { SystemId = "sys", Tier = "prohibited" }],
        };
        var run = RiskEngine.Evaluate(company, [scenario], Facts(company), classification);
        var row = Assert.Single(run.Register);
        Assert.Equal("sys", row.SystemId);
        Assert.True(row.ProhibitedOverride);
        Assert.Equal(5, row.InherentLikelihood);
        Assert.Equal(5, row.InherentImpact);
        Assert.Equal(25, row.ResidualScore);
        Assert.Equal(5, row.ResidualLikelihood);
        Assert.Equal(5, row.ResidualImpact);
        Assert.Equal(RiskEngine.BandCritical, row.ResidualBand);
        Assert.All(row.Mitigations, item => Assert.Equal(0m, item.Credit));
        Assert.Equal(RiskEngine.CeaseRedesign, row.ProposedTreatment);
        Assert.Empty(row.ProposedControls);
        Assert.Equal(25, row.TargetScore);
    }

    [Fact]
    public void A_prohibited_system_without_the_catalogue_row_is_an_error()
    {
        var company = Company("low");
        var classification = new ClassificationRun
        {
            Systems = [new SystemClassification { SystemId = "sys", Tier = "prohibited" }],
        };
        var error = Assert.Throws<ConditionEvaluationException>(() =>
            RiskEngine.Evaluate(company, [], Facts(company), classification));
        Assert.Contains("RSK-LEGAL-00", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Appetite_thresholds_are_inclusive()
    {
        Assert.True(Scored("low", 1, 5).AboveAppetite);
        Assert.Equal(5, Scored("low", 1, 5).ResidualScore);
        Assert.False(Scored("low", 1, 4).AboveAppetite);
        Assert.Equal(4, Scored("low", 1, 4).ResidualScore);

        Assert.True(Scored("moderate", 2, 5).AboveAppetite);
        Assert.Equal(10, Scored("moderate", 2, 5).ResidualScore);
        Assert.False(Scored("moderate", 3, 3).AboveAppetite);
        Assert.Equal(9, Scored("moderate", 3, 3).ResidualScore);

        Assert.True(Scored("high", 3, 5).AboveAppetite);
        Assert.Equal(15, Scored("high", 3, 5).ResidualScore);
        Assert.False(Scored("high", 2, 5).AboveAppetite);
        Assert.Equal(10, Scored("high", 2, 5).ResidualScore);
    }

    [Fact]
    public void Override_changes_effective_score_and_keeps_engine_score()
    {
        var scenario = System("RSK-FAIR-01", 3, 4);
        var company = Company("low") with
        {
            RiskOverrides =
            [
                Override("RSK-FAIR-01", "sys", residual: new ScorePair { Likelihood = 4, Impact = 4 }),
            ],
        };
        var run = RiskEngine.Evaluate(company, [scenario], Facts(company), classification: null);
        var row = Assert.Single(run.Register);
        Assert.Equal(12, row.ResidualScore);
        Assert.Equal(12, row.InherentScore);
        Assert.Equal(16, row.EffectiveScore);
        Assert.Equal(RiskEngine.BandHigh, row.EffectiveBand);
        Assert.Contains(run.Trace, entry =>
            entry.Step == "risk_override" &&
            entry.Subject == "RSK-FAIR-01+sys" &&
            entry.RuleId == "RSK-FAIR-01" &&
            entry.Result == "12→16" &&
            entry.FactsUsed.Contains("Reviewed against the file."));
    }

    [Fact]
    public void Override_with_only_likelihood_takes_impact_from_the_engine()
    {
        var scenario = System("RSK-FAIR-01", 3, 4);
        var company = Company("low") with
        {
            RiskOverrides =
            [
                Override("RSK-FAIR-01", "sys", residual: new ScorePair { Likelihood = 4 }),
            ],
        };
        var row = Assert.Single(RiskEngine.Evaluate(company, [scenario], Facts(company), null).Register);
        Assert.Equal(4, row.EffectiveLikelihood);
        Assert.Equal(4, row.EffectiveImpact);
        Assert.Equal(16, row.EffectiveScore);
        Assert.Equal(3, row.ResidualLikelihood);
        Assert.Equal(4, row.ResidualImpact);
        Assert.Equal(12, row.ResidualScore);
    }

    [Fact]
    public void Residual_override_moves_the_risk_into_and_out_of_the_treatment_plan()
    {
        var above = System("RSK-SEC-01", 2, 5);
        var lowered = Company("low") with
        {
            RiskOverrides = [Override("RSK-SEC-01", "sys", residual: new ScorePair { Likelihood = 1, Impact = 2 })],
        };
        var removed = Assert.Single(RiskEngine.Evaluate(lowered, [above], Facts(lowered), null).Register);
        Assert.Equal(10, removed.ResidualScore);
        Assert.Equal(2, removed.EffectiveScore);
        Assert.False(removed.AboveAppetite);
        Assert.Null(removed.ProposedTreatment);
        Assert.Empty(RiskEngine.Evaluate(lowered, [above], Facts(lowered), null).Treatment);

        var below = System("RSK-SEC-02", 1, 2);
        var raised = Company("low") with
        {
            RiskOverrides = [Override("RSK-SEC-02", "sys", residual: new ScorePair { Likelihood = 3, Impact = 3 })],
        };
        var added = RiskEngine.Evaluate(raised, [below], Facts(raised), null);
        var row = Assert.Single(added.Register);
        Assert.Equal(2, row.ResidualScore);
        Assert.Equal(9, row.EffectiveScore);
        Assert.True(row.AboveAppetite);
        Assert.Equal(RiskEngine.Mitigate, row.ProposedTreatment);
        Assert.Contains(added.Treatment, item => item.RiskId == "RSK-SEC-02");
        Assert.DoesNotContain(RiskEngine.Evaluate(Company("low"), [below], Facts(Company("low")), null).Treatment, item => item.RiskId == "RSK-SEC-02");
    }

    [Fact]
    public void Non_triggered_override_is_a_reviewer_added_risk()
    {
        var scenario = new RiskScenario
        {
            Id = "RSK-SAF-01",
            Title = "Safety-component failure",
            Level = "system",
            Category = "safety",
            Trigger = new FactCondition("system.safety_component", ConditionOperator.Eq, [new BoolScalar(true)]),
            Base = new RiskBase { Likelihood = 4, Impact = 4 },
            OwnerRole = "ai_governance_lead",
        };
        var company = Company("low") with
        {
            AiSystems = [new AiSystem { Id = "code-assist", Name = "Code", SafetyComponent = false }],
            RiskOverrides = [Override("RSK-SAF-01", "code-assist", residual: new ScorePair { Likelihood = 2, Impact = 2 })],
        };
        var run = RiskEngine.Evaluate(company, [scenario], Facts(company), null);
        var row = Assert.Single(run.Register);
        Assert.True(row.ReviewerAdded);
        Assert.Null(row.ResidualScore);
        Assert.Null(row.InherentScore);
        Assert.Equal(4, row.EffectiveScore);
        Assert.Equal("code-assist", row.SystemId);
        Assert.Contains(run.TriggerGaps, item => item.RiskId == "RSK-SAF-01" && item.SystemId == "code-assist");
        Assert.DoesNotContain(run.Disagreements, item => item.RiskId == "RSK-SAF-01");
    }

    [Fact]
    public void Invalid_overrides_fail_validation()
    {
        var pack = Pack();
        var company = ValidationCompany();
        Has(Messages(company, pack, Override("RSK-MISSING-01", "hire-rank")), "Unknown risk");
        Has(Messages(company, pack, Override("RSK-FAIR-01", "missing-system")), "Unknown system");
        Has(Messages(company, pack, Override("RSK-FAIR-01", "hire-rank") with { Reason = "  " }), "reason is required");
        Has(Messages(company, pack, Override("RSK-FAIR-01", "hire-rank") with { Residual = new ScorePair { Likelihood = 0, Impact = 3 } }), "from 1 to 5");
        Has(Messages(company, pack, Override("RSK-FAIR-01", "hire-rank") with { Residual = new ScorePair { Likelihood = 3, Impact = 6 } }), "from 1 to 5");
    }

    [Fact]
    public void Legal_00_cannot_be_lowered_or_given_another_decision()
    {
        var pack = Pack();
        var company = ValidationCompany();
        Has(
            Messages(company, pack, Override(Schema.ProhibitedPracticeRiskId, "hire-rank") with { Residual = new ScorePair { Likelihood = 4, Impact = 5 } }),
            "cannot be overridden downward");
        Has(
            Messages(company, pack, Override(Schema.ProhibitedPracticeRiskId, "hire-rank") with
            {
                Decision = "mitigate",
                Residual = new ScorePair { Likelihood = 5, Impact = 5 },
            }),
            "may only be avoid");

        var allowed = Override(Schema.ProhibitedPracticeRiskId, "hire-rank") with
        {
            Decision = "avoid",
            Residual = new ScorePair { Likelihood = 5, Impact = 5 },
        };
        Assert.Empty(Messages(company, pack, allowed));
    }

    [Fact]
    public void Disagreement_follows_band_change_and_a_difference_of_5()
    {
        var bandChange = Overridden("RSK-REL-01", 3, 3, new ScorePair { Likelihood = 2, Impact = 5 });
        Assert.Equal(9, bandChange.ResidualScore);
        Assert.Equal(RiskEngine.BandMedium, bandChange.ResidualBand);
        Assert.Equal(10, bandChange.EffectiveScore);
        Assert.Equal(RiskEngine.BandHigh, bandChange.EffectiveBand);
        Assert.True(bandChange.Disagreement);

        var smallGap = Overridden("RSK-REL-02", 2, 5, new ScorePair { Likelihood = 3, Impact = 4 });
        Assert.Equal(10, smallGap.ResidualScore);
        Assert.Equal(12, smallGap.EffectiveScore);
        Assert.Equal(smallGap.ResidualBand, smallGap.EffectiveBand);
        Assert.Equal(2, smallGap.ScoreDifference);
        Assert.False(smallGap.Disagreement);

        var exact = Overridden("RSK-REL-03", 4, 5, new ScorePair { Likelihood = 5, Impact = 5 });
        Assert.Equal(20, exact.ResidualScore);
        Assert.Equal(25, exact.EffectiveScore);
        Assert.Equal(RiskEngine.BandCritical, exact.ResidualBand);
        Assert.Equal(RiskEngine.BandCritical, exact.EffectiveBand);
        Assert.Equal(5, exact.ScoreDifference);
        Assert.True(exact.Disagreement);
    }

    [Fact]
    public void Plus_one_modifier_deserializes_as_an_integer()
    {
        const string yaml = """
            - id: RSK-FAIR-01
              title: Example
              level: system
              category: fairness
              base: { likelihood: 3, impact: 4 }
              modifiers:
                - { when: { fact: system.human_oversight, eq: none }, likelihood: +1, impact: -1, reason: Example }
              mitigations: []
              frameworks: []
              status: draft
            """;

        var risks = YamlSerializers.Typed.Deserialize<List<RiskScenario>>(yaml);
        var modifier = Assert.Single(Assert.Single(risks).Modifiers);
        Assert.Equal(1, modifier.Likelihood);
        Assert.Equal(-1, modifier.Impact);
        Assert.IsType<FactCondition>(modifier.When);
    }

    private static RiskAssessment Overridden(string id, int likelihood, int impact, ScorePair residual)
    {
        var scenario = System(id, likelihood, impact);
        var company = Company("low") with
        {
            RiskOverrides = [Override(id, "sys", residual)],
        };
        return Assert.Single(RiskEngine.Evaluate(company, [scenario], Facts(company), null).Register);
    }

    private static RiskAssessment Scored(string appetite, int likelihood, int impact) =>
        Run(System("RSK-OPS-01", likelihood, impact), appetite: appetite);

    private static RiskAssessment Run(RiskScenario scenario, params (string Control, string Status)[] controls) =>
        Run(scenario, "low", controls);

    private static RiskAssessment Run(RiskScenario scenario, string appetite, params (string Control, string Status)[] controls)
    {
        var company = Company(appetite, controls);
        var run = RiskEngine.Evaluate(company, [scenario], Facts(company), classification: null);
        return Assert.Single(run.Register);
    }

    private static Company Company(string appetite, params (string Control, string Status)[] controls)
    {
        var status = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in controls)
            status[pair.Control] = pair.Status;
        return new Company
        {
            Id = "co",
            Name = "Co",
            Profile = new CompanyProfile
            {
                RiskAppetite = appetite,
                Roles = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["ai_governance_lead"] = "Head of Risk",
                },
            },
            AiSystems = [new AiSystem { Id = "sys", Name = "Sys", SafetyComponent = false }],
            Controls = new CompanyControls { Default = "none", Status = status },
        };
    }

    private static DerivedFactSet Facts(Company company)
    {
        var systems = new Dictionary<string, FactBag>(StringComparer.Ordinal);
        foreach (var system in company.AiSystems)
            systems[system.Id] = FactResolver.ResolveSystem(company, system);
        return new DerivedFactSet(FactResolver.ResolveOrganisation(company), systems);
    }

    private static RiskScenario Org(string id, int likelihood, int impact, params RiskModifier[] modifiers) => new()
    {
        Id = id,
        Title = id,
        Level = "org",
        Category = "operational",
        Base = new RiskBase { Likelihood = likelihood, Impact = impact },
        Modifiers = modifiers,
        OwnerRole = "ai_governance_lead",
    };

    private static RiskScenario System(string id, int likelihood, int impact, params RiskMitigation[] mitigations) => new()
    {
        Id = id,
        Title = id,
        Level = "system",
        Category = "fairness",
        Base = new RiskBase { Likelihood = likelihood, Impact = impact },
        Mitigations = mitigations,
        OwnerRole = "ai_governance_lead",
    };

    private static RiskModifier Mod(int likelihood, int impact) => new()
    {
        Likelihood = likelihood,
        Impact = impact,
        Reason = "Test modifier",
    };

    private static RiskMitigation Mit(string control, string reduces, int by) => new()
    {
        Control = control,
        Reduces = reduces,
        By = by,
    };

    private static RiskOverride Override(string risk, string? system, ScorePair? residual = null) => new()
    {
        Risk = risk,
        System = system,
        Residual = residual ?? new ScorePair { Likelihood = 3, Impact = 4 },
        Reason = "Reviewed against the file.",
        Reviewer = "DS",
        Date = new DateOnly(2026, 10, 2),
    };

    private static void Has(IEnumerable<string> messages, string fragment) =>
        Assert.Contains(messages, message => message.Contains(fragment, StringComparison.Ordinal));

    private static List<string> Messages(Company company, ContentPack pack, RiskOverride item) =>
        CompanyValidator.Validate(company with { RiskOverrides = [item] }, pack, "companies/example.yaml")
            .Select(error => error.Message)
            .ToList();

    private static Company ValidationCompany() => new()
    {
        Id = "example-co",
        Name = "Example",
        AiSystems = [new AiSystem { Id = "hire-rank", Name = "Hire" }],
    };

    private static ContentPack Pack() => new()
    {
        Facts = new FactRegistry
        {
            Facts =
            [
                Fact("org.id"),
                Fact("org.name"),
                Fact("system.id"),
                Fact("system.name"),
            ],
        },
        Risks =
        [
            CatalogueRisk("RSK-FAIR-01", "fairness", "system"),
            CatalogueRisk("RSK-OPS-01", "operational", "org"),
            CatalogueRisk(Schema.ProhibitedPracticeRiskId, "legal", "system"),
        ],
    };

    private static RiskScenario CatalogueRisk(string id, string category, string level) => new()
    {
        Id = id,
        Title = id,
        Level = level,
        Category = category,
        Base = new RiskBase { Likelihood = 5, Impact = 5 },
        Status = Schema.Draft,
        Sources = [new SourceRef { Type = "peritum-analysis", Cite = "Risk catalogue" }],
        SourceFile = $"risks/{category}.yaml",
    };

    private static FactDefinition Fact(string path) => new()
    {
        Path = path,
        Type = "string",
        Scope = path.StartsWith("org.", StringComparison.Ordinal) ? "org" : "system",
        Description = path,
    };
}
