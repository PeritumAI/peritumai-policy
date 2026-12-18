using Peritum.Policy.Content;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Content.Yaml;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Content.Tests;

public class ContentValidationTests
{
    [Fact]
    public void Real_content_pack_validates_with_zero_errors()
    {
        var writer = new StringWriter();
        var code = ContentRunner.Validate(RepoContent(), writer);
        Assert.Equal(0, code);
        Assert.Contains("errors: 0", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Stats_report_the_iso_catalogues()
    {
        var writer = new StringWriter();
        var code = ContentRunner.Stats(RepoContent(), writer);
        var text = writer.ToString();
        Assert.Equal(0, code);
        Assert.Contains("pack: peritum-core 0.1.1", text, StringComparison.Ordinal);
        Assert.Contains("framework nist-ai-600-1 requirements=12 draft=12 reviewed=0 approved=0 mapped=12 complete=true", text, StringComparison.Ordinal);
        Assert.Contains("framework nist-ai-rmf requirements=72 draft=72 reviewed=0 approved=0 mapped=72 complete=true", text, StringComparison.Ordinal);
        Assert.Contains("framework oecd-ai requirements=10 draft=10 reviewed=0 approved=0 mapped=10 complete=true", text, StringComparison.Ordinal);
        Assert.Contains("framework iso23894 requirements=3 draft=3 reviewed=0 approved=0 mapped=3 complete=true", text, StringComparison.Ordinal);
        Assert.Contains("framework euaia requirements=44 draft=44 reviewed=0 approved=0 mapped=44 complete=true", text, StringComparison.Ordinal);
        Assert.Contains("framework iso27001 requirements=121", text, StringComparison.Ordinal);
        Assert.Contains("framework iso42001 requirements=70 draft=70 reviewed=0 approved=0 mapped=70 complete=true", text, StringComparison.Ordinal);
        Assert.Contains("framework nist-csf-2 requirements=106 draft=106 reviewed=0 approved=0 mapped=106 complete=true", text, StringComparison.Ordinal);
        Assert.Contains("framework soc2 requirements=61 draft=61 reviewed=0 approved=0 mapped=61 complete=true", text, StringComparison.Ordinal);
    }

    [Fact]
    public void M3a_framework_counts_match_the_content_guide()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        var rmf = One(pack, "nist-ai-rmf");
        Assert.Equal("framework", rmf.Framework.Type);
        Assert.Equal("public_domain", rmf.Framework.Licence);
        Assert.Equal(72, rmf.Framework.ExpectedCount);
        Assert.Equal(RmfIds(), rmf.Requirements.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());
        Assert.All(rmf.Requirements, item =>
        {
            Assert.Equal(Schema.Draft, item.Status);
            Assert.NotEmpty(item.Sources);
            Assert.False(string.IsNullOrWhiteSpace(item.Text));
        });
        Assert.Equal(
            "Legal and regulatory requirements involving AI are understood, managed, and documented.",
            TextOf(rmf, "nist-ai-rmf:GOVERN-1.1"));
        Assert.Contains("responsibilities clearly defined", TextOf(rmf, "nist-ai-rmf:GOVERN-1.5"), StringComparison.Ordinal);
        Assert.Contains("real-time monitoring", TextOf(rmf, "nist-ai-rmf:MEASURE-2.6"), StringComparison.Ordinal);
        Assert.Contains("within its context", TextOf(rmf, "nist-ai-rmf:MEASURE-2.9"), StringComparison.Ordinal);
        Assert.Equal(
            "Fairness and bias – as identified in the MAP function – are evaluated and results are documented.",
            TextOf(rmf, "nist-ai-rmf:MEASURE-2.11"));

        var gai = One(pack, "nist-ai-600-1");
        Assert.Equal("framework", gai.Framework.Type);
        Assert.Equal("public_domain", gai.Framework.Licence);
        Assert.Equal(12, gai.Framework.ExpectedCount);
        Assert.Equal(
            [
                "nist-ai-600-1:cbrn-information-or-capabilities",
                "nist-ai-600-1:confabulation",
                "nist-ai-600-1:dangerous-violent-or-hateful-content",
                "nist-ai-600-1:data-privacy",
                "nist-ai-600-1:environmental-impacts",
                "nist-ai-600-1:harmful-bias-homogenization",
                "nist-ai-600-1:human-ai-configuration",
                "nist-ai-600-1:information-integrity",
                "nist-ai-600-1:information-security",
                "nist-ai-600-1:intellectual-property",
                "nist-ai-600-1:obscene-degrading-or-abusive-content",
                "nist-ai-600-1:value-chain-and-component-integration",
            ],
            gai.Requirements.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());
        Assert.All(gai.Requirements, item =>
        {
            Assert.Equal(Schema.Draft, item.Status);
            Assert.NotEmpty(item.Sources);
            Assert.False(string.IsNullOrWhiteSpace(item.Text));
            Assert.False(string.IsNullOrWhiteSpace(item.Summary));
        });
        Assert.StartsWith(
            "Confabulation: The production of confidently stated but erroneous or false content",
            TextOf(gai, "nist-ai-600-1:confabulation"),
            StringComparison.Ordinal);
        var bias = gai.Requirements.Single(item => item.Id == "nist-ai-600-1:harmful-bias-homogenization");
        Assert.Equal("Harmful Bias or Homogenization", bias.Title);
        Assert.True(bias.Verify);
        Assert.False(string.IsNullOrWhiteSpace(bias.VerifyNote));

        var oecd = One(pack, "oecd-ai");
        Assert.Equal("principles", oecd.Framework.Type);
        Assert.Equal("summary_only", oecd.Framework.Licence);
        Assert.Equal(10, oecd.Framework.ExpectedCount);
        Assert.Equal(
            ["oecd-ai:1.1", "oecd-ai:1.2", "oecd-ai:1.3", "oecd-ai:1.4", "oecd-ai:1.5", "oecd-ai:2.1", "oecd-ai:2.2", "oecd-ai:2.3", "oecd-ai:2.4", "oecd-ai:2.5"],
            oecd.Requirements.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());
        Assert.All(oecd.Requirements, item =>
        {
            Assert.Equal(Schema.Draft, item.Status);
            Assert.NotEmpty(item.Sources);
            Assert.True(string.IsNullOrWhiteSpace(item.Text));
            Assert.InRange(TemplateVariables.CountWords(item.Summary), 1, 25);
        });
    }

    [Fact]
    public void M5b_ai_frameworks_are_mapped_and_complete()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        foreach (var id in new[] { "euaia", "nist-ai-rmf", "nist-ai-600-1", "iso42001", "iso23894", "oecd-ai" })
        {
            var bundle = One(pack, id);
            Assert.True(bundle.Framework.Complete, id);
            var requirements = bundle.Requirements.Select(item => item.Id).OrderBy(item => item, StringComparer.Ordinal).ToArray();
            var mapped = pack.Mappings
                .Where(item => item.Requirement.StartsWith(id + ":", StringComparison.Ordinal))
                .Select(item => item.Requirement)
                .OrderBy(item => item, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(requirements, mapped);
            Assert.All(pack.Mappings.Where(item => item.Requirement.StartsWith(id + ":", StringComparison.Ordinal)), item =>
            {
                Assert.Equal(Schema.Draft, item.Status);
                Assert.False(string.IsNullOrWhiteSpace(item.Rationale));
                Assert.False(string.IsNullOrWhiteSpace(item.Source));
                Assert.Contains(item.Coverage, Schema.Coverages);
                Assert.NotEmpty(item.Controls);
                if (item.Verify)
                    Assert.False(string.IsNullOrWhiteSpace(item.VerifyNote));
            });
        }
    }

    private static FrameworkBundle One(ContentPack pack, string id) =>
        Assert.Single(pack.Frameworks, bundle => bundle.Framework.Id == id);

    private static string TextOf(FrameworkBundle bundle, string id) =>
        bundle.Requirements.Single(item => item.Id == id).Text ?? "";

    private static string[] RmfIds()
    {
        var ids = new List<string>();
        Add(ids, "GOVERN", (1, 7), (2, 3), (3, 2), (4, 3), (5, 2), (6, 2));
        Add(ids, "MAP", (1, 6), (2, 3), (3, 5), (4, 2), (5, 2));
        Add(ids, "MEASURE", (1, 3), (2, 13), (3, 3), (4, 3));
        Add(ids, "MANAGE", (1, 4), (2, 4), (3, 2), (4, 3));
        return ids.OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    private static void Add(List<string> ids, string function, params (int Category, int Count)[] groups)
    {
        foreach (var (category, count) in groups)
        {
            for (var number = 1; number <= count; number++)
                ids.Add($"nist-ai-rmf:{function}-{category.ToString(System.Globalization.CultureInfo.InvariantCulture)}.{number.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        }
    }

    [Fact]
    public void Yaml_condition_evaluates_the_spec_example()
    {
        const string yaml = """
            when:
              all:
                - { fact: org.eu_nexus, eq: true }
                - any:
                    - { fact: system.annex_iii, contains: employment_recruitment }
                    - { fact: system.decision_impact, in: [consequential] }
                - not: { fact: system.status, eq: retired }
            """;

        var probe = YamlSerializers.Typed.Deserialize<WhenProbe>(yaml);
        var bag = new FactBag();
        bag.Set("org.eu_nexus", FactValue.Bool(true));
        bag.Set("system.annex_iii", FactValue.List([FactValue.Text("employment_recruitment")]));
        bag.Set("system.status", FactValue.Text("production"));

        var result = ConditionEvaluator.Evaluate(probe.When, bag);
        Assert.True(result.Result);
        Assert.Equal(["org.eu_nexus", "system.annex_iii", "system.status"], result.FactsUsed);
    }

    [Fact]
    public void Company_yaml_resolves_spec_fields()
    {
        const string yaml = """
            id: example-co
            name: Example Co GmbH
            fictional: true
            as_of: 2026-10-01
            profile:
              hq_country: DE
              employees: 120
              annual_turnover_eur: 14000000
              balance_sheet_eur: 9000000
              sectors: [software_saas]
              markets: [EU, US, US-NY]
              establishments: [DE]
              public_body: false
              provides_public_service: false
              financial_entity_type: none
              data:
                personal_data: true
                special_category: false
                children: false
                data_subjects_in: [EU, US]
                consumer_records_count: 0
              risk_appetite: low
              voluntary_frameworks: [iso27001, iso42001, nist-ai-rmf]
              roles:
                executive_owner: CEO
                ai_governance_lead: Head of Product Compliance
                dpo: External DPO
                ciso: CISO
            ai_systems:
              - id: cv-ranker
                name: Example Rank
                description: Ranks job applicants against a vacancy profile.
                status: production
                role: provider
                origin: in_house
                vendor: null
                placed_on_market_in: [EU, US]
                output_used_in: [EU, US-NY]
                annex_i_product: none
                third_party_conformity: false
                annex_iii: [employment_recruitment]
                art6_3_derogation_claimed: false
                profiling: true
                interacts_with_natural_persons: false
                generates_synthetic_content: false
                deepfake: false
                emotion_recognition: false
                biometric: none
                context: [workplace]
                gpai_model_provider: false
                gpai_systemic_risk: false
                open_source_licence: false
                affected_persons: [job_applicants]
                decision_impact: consequential
                human_oversight: review_before_decision
                personal_data: true
                special_category: false
                children: false
                art5_flags: []
            controls:
              default: none
              status:
                PAI-GOV-01: implemented
                PAI-SEC-03: partial
            risk_overrides: []
            """;

        var errors = new List<ValidationError>();
        var company = CompanyParser.Parse(yaml, "companies/example-co.yaml", errors);
        Assert.Empty(errors);
        Assert.False(company.AiSystems[0].Art63DerogationClaimed);
        Assert.Equal("External DPO", company.Profile.Roles["dpo"]);

        var (pack, loadErrors) = ContentLoader.Load(RepoContent());
        Assert.Empty(loadErrors);
        Assert.Empty(CompanyValidator.Validate(company, pack, company.SourceFile));

        var bag = FactResolver.ResolveSystem(company, company.AiSystems[0]);
        Assert.True(ConditionEvaluator.Evaluate(
            new FactCondition("system.annex_iii", ConditionOperator.Contains, [new StringScalar("employment_recruitment")]),
            bag).Result);
        Assert.False(bag.TryGet("system.vendor", out _));
    }

    [Fact]
    public void Seeded_facts_match_the_resolver()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);
        var company = FullCompany();
        Assert.Empty(CompanyValidator.Validate(company, pack, "companies/full.yaml"));

        var org = FactResolver.ResolveOrganisation(company);
        foreach (var fact in pack.Facts.Facts.Where(fact => !fact.Derived && fact.Scope == "org"))
            Assert.True(org.TryGet(fact.Path, out _), $"missing org fact {fact.Path}");
        foreach (var path in org.Paths)
            Assert.NotNull(pack.Facts.Find(path));
        Assert.False(org.TryGet("org.eu_nexus", out _));
        Assert.False(org.TryGet("org.has_ai_systems", out _));
        Assert.False(org.TryGet("org.has_ai_use", out _));

        var system = FactResolver.ResolveSystem(company, company.AiSystems[0]);
        foreach (var fact in pack.Facts.Facts.Where(fact => !fact.Derived && fact.Scope == "system"))
            Assert.True(system.TryGet(fact.Path, out _), $"missing system fact {fact.Path}");
    }

    [Fact]
    public void Unknown_company_field_is_an_error()
    {
        const string yaml = """
            id: example-co
            name: Example
            profile: {}
            invented: true
            """;
        var errors = new List<ValidationError>();
        CompanyParser.Parse(yaml, "companies/example-co.yaml", errors);
        Assert.Contains(errors, error => error.Message.Contains("Unknown field 'invented'", StringComparison.Ordinal));
    }

    [Fact]
    public void Broken_timeline_date_fails_validation()
    {
        using var temp = new TempFolder();
        var root = temp.Path;
        CopyDirectory(RepoContent(), root);
        var folder = Path.Combine(root, "frameworks", "bad");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "framework.yaml"), """
            id: bad
            name: Bad
            type: law
            licence: public
            version: "1"
            """);
        File.WriteAllText(Path.Combine(folder, "timeline.yaml"), """
            - id: group-a
              applies_from: not-a-date
            """);

        var (_, errors) = ContentRunner.LoadAndValidate(root);
        Assert.Contains(errors, error => error.Message.Contains("not-a-date", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_rules_reject_broken_items()
    {
        var duplicate = Base();
        duplicate = duplicate with
        {
            Frameworks =
            [
                Framework("euaia", Requirement("euaia:art-1"), Requirement("euaia:art-1")),
            ],
        };
        Assert.Contains(ContentValidator.Validate(duplicate), error => error.Message.Contains("Duplicate requirement", StringComparison.Ordinal));

        var prefix = Base() with { Frameworks = [Framework("euaia", Requirement("other:art-1"))] };
        Assert.Contains(ContentValidator.Validate(prefix), error => error.Message.Contains("must start with 'euaia:'", StringComparison.Ordinal));

        var unknownFact = Base() with
        {
            Controls =
            [
                Control() with
                {
                    AppliesWhen = new FactCondition("org.not_a_fact", ConditionOperator.Eq, [new BoolScalar(true)]),
                },
            ],
        };
        Assert.Contains(ContentValidator.Validate(unknownFact), error => error.Message.Contains("org.not_a_fact", StringComparison.Ordinal));

        var unmapped = Base() with { Controls = [Control()] };
        Assert.Contains(ContentValidator.Validate(unmapped), error => error.Message.Contains("has no mapping", StringComparison.Ordinal));

        var aheadOfMappings = Base() with
        {
            Controls = [Control()],
            Frameworks = [Framework("euaia", Requirement("euaia:art-1"))],
        };
        Assert.DoesNotContain(
            ContentValidator.Validate(aheadOfMappings),
            error => error.Id == "PAI-OVS-01" && error.Message.Contains("has no mapping", StringComparison.Ordinal));

        var finished = Base() with
        {
            Controls = [Control()],
            Frameworks =
            [
                Framework("euaia", Requirement("euaia:art-1")) with
                {
                    Framework = Framework("euaia").Framework with { Complete = true },
                },
            ],
        };
        Assert.Contains(
            ContentValidator.Validate(finished),
            error => error.Id == "PAI-OVS-01" && error.Message.Contains("has no mapping", StringComparison.Ordinal));

        var complete = Base() with
        {
            Frameworks = [Framework("euaia", Requirement("euaia:art-1")) with { Framework = Framework("euaia").Framework with { Complete = true } }],
        };
        Assert.Contains(ContentValidator.Validate(complete), error => error.Message.Contains("has no mapping", StringComparison.Ordinal) && error.Id == "euaia:art-1");

        var proprietaryText = Base() with
        {
            Frameworks =
            [
                Framework("iso27001", Requirement("iso27001:A.5.1") with { Text = "Copied criterion text.", Summary = "Own words." }) with
                {
                    Framework = Framework("iso27001").Framework with { Licence = "proprietary" },
                },
            ],
        };
        Assert.Contains(ContentValidator.Validate(proprietaryText), error => error.Message.Contains("text is forbidden", StringComparison.Ordinal));

        var longSummary = Base() with
        {
            Frameworks =
            [
                Framework("iso27001", Requirement("iso27001:A.5.1") with { Summary = Words(26) }) with
                {
                    Framework = Framework("iso27001").Framework with { Licence = "proprietary" },
                },
            ],
        };
        Assert.Contains(ContentValidator.Validate(longSummary), error => error.Message.Contains("maximum is 25", StringComparison.Ordinal));

        var shortSummary = Base() with
        {
            Frameworks =
            [
                Framework("iso27001", Requirement("iso27001:A.5.1") with { Summary = Words(25) }) with
                {
                    Framework = Framework("iso27001").Framework with { Licence = "proprietary" },
                },
            ],
        };
        Assert.DoesNotContain(ContentValidator.Validate(shortSummary), error => error.Message.Contains("maximum is 25", StringComparison.Ordinal));

        var count = Base() with
        {
            Frameworks = [Framework("euaia", Requirement("euaia:art-1")) with { Framework = Framework("euaia").Framework with { ExpectedCount = 2 } }],
        };
        Assert.Contains(ContentValidator.Validate(count), error => error.Message.Contains("expected_count", StringComparison.Ordinal));

        var heading = PolicyPack("This is a heading.\n\n# Not allowed\n");
        Assert.Contains(ContentValidator.Validate(heading), error => error.Message.Contains("Headings", StringComparison.Ordinal));

        var variable = PolicyPack("Hello {{nope}}.");
        Assert.Contains(ContentValidator.Validate(variable), error => error.Message.Contains("{{nope}}", StringComparison.Ordinal));

        var allowed = PolicyPack("{{org.name}} must **follow** the rules.\n\n- one\n");
        Assert.DoesNotContain(ContentValidator.Validate(allowed), error => error.Id == "POL-AI-AUP-001" && error.Message.Contains("Markdown", StringComparison.Ordinal));
        Assert.DoesNotContain(ContentValidator.Validate(allowed), error => error.Message.Contains("not allowed", StringComparison.Ordinal));

        var draftDependency = Base() with
        {
            Frameworks = [Framework("euaia", Requirement("euaia:art-1") with { Status = Schema.Reviewed })],
            Controls = [Control() with { Status = Schema.Draft }],
            Mappings =
            [
                new ControlMapping
                {
                    Requirement = "euaia:art-1",
                    Controls = ["PAI-OVS-01"],
                    Coverage = "full",
                    Source = "peritum-analysis",
                    Status = Schema.Approved,
                    SourceFile = "mappings/euaia.yaml",
                },
            ],
        };
        Assert.Contains(ContentValidator.Validate(draftDependency), error => error.Message.Contains("draft control", StringComparison.Ordinal));

        var missingRef = Base() with
        {
            Mappings =
            [
                new ControlMapping
                {
                    Requirement = "euaia:missing",
                    Controls = ["PAI-NOPE-01"],
                    Coverage = "partial",
                    Source = "peritum-analysis",
                    Status = Schema.Draft,
                    SourceFile = "mappings/euaia.yaml",
                },
            ],
        };
        var referenceErrors = ContentValidator.Validate(missingRef);
        Assert.Contains(referenceErrors, error => error.Message.Contains("Requirement 'euaia:missing'", StringComparison.Ordinal));
        Assert.Contains(referenceErrors, error => error.Message.Contains("Control 'PAI-NOPE-01'", StringComparison.Ordinal));
    }

    [Fact]
    public void Risk_overrides_follow_the_reviewer_rules()
    {
        var pack = Base() with
        {
            Risks =
            [
                Risk("RSK-FAIR-01", "fairness", "system"),
                Risk("RSK-OPS-01", "operational", "org"),
                Risk(Schema.ProhibitedPracticeRiskId, "legal", "system"),
            ],
        };
        var company = new Company
        {
            Id = "example-co",
            Name = "Example",
            AiSystems = [new AiSystem { Id = "hire-rank", Name = "Hire" }],
        };

        Has(Messages(company, pack, Override("RSK-FAIR-01", "hire-rank") with { Reason = "  " }), "reason is required");
        Has(Messages(company, pack, Override("RSK-FAIR-01", "hire-rank") with { Residual = new ScorePair { Likelihood = 0 } }), "from 1 to 5");
        Has(Messages(company, pack, Override("RSK-FAIR-01", "hire-rank") with { Residual = new ScorePair { Impact = 6 } }), "from 1 to 5");
        Has(Messages(company, pack, Override("RSK-MISSING-01", "hire-rank")), "Unknown risk");
        Has(Messages(company, pack, Override("RSK-FAIR-01", "missing-system")), "Unknown system");
        Has(Messages(company, pack, Override("RSK-FAIR-01", null)), "system is required");
        Has(Messages(company, pack, Override("RSK-OPS-01", "hire-rank")), "must be omitted");
        Has(
            Messages(company, pack, Override(Schema.ProhibitedPracticeRiskId, "hire-rank") with { Residual = new ScorePair { Likelihood = 4, Impact = 5 } }),
            "cannot be overridden downward");
        Has(
            Messages(company, pack, Override(Schema.ProhibitedPracticeRiskId, "hire-rank") with { Decision = "mitigate", Residual = new ScorePair { Likelihood = 5, Impact = 5 } }),
            "may only be avoid");

        var partial = Override("RSK-FAIR-01", "hire-rank") with { Residual = new ScorePair { Likelihood = 3 } };
        Assert.DoesNotContain(Messages(company, pack, partial), message => message.Contains("from 1 to 5", StringComparison.Ordinal));

        var legal = Override(Schema.ProhibitedPracticeRiskId, "hire-rank") with
        {
            Decision = "avoid",
            Residual = new ScorePair { Likelihood = 5, Impact = 5 },
        };
        Assert.Empty(Messages(company, pack, legal));
    }

    private static void Has(IEnumerable<string> messages, string fragment) =>
        Assert.Contains(messages, message => message.Contains(fragment, StringComparison.Ordinal));

    private static List<string> Messages(Company company, ContentPack pack, RiskOverride item)
    {
        var withOverride = company with { RiskOverrides = [item] };
        return CompanyValidator.Validate(withOverride, pack, "companies/example.yaml")
            .Select(error => error.Message)
            .ToList();
    }

    private static RiskOverride Override(string risk, string? system) => new()
    {
        Risk = risk,
        System = system,
        Residual = new ScorePair { Likelihood = 3, Impact = 4 },
        Reason = "Reviewed against the file.",
        Reviewer = "DS",
        Date = new DateOnly(2026, 10, 2),
    };

    private static ContentPack PolicyPack(string clauseText)
    {
        var control = Control();
        var requirement = Requirement("euaia:art-4");
        return Base() with
        {
            Frameworks = [Framework("euaia", requirement)],
            Controls = [control],
            Mappings =
            [
                new ControlMapping
                {
                    Requirement = requirement.Id,
                    Controls = [control.Id],
                    Coverage = "full",
                    Source = "peritum-analysis",
                    Status = Schema.Draft,
                    SourceFile = "mappings/euaia.yaml",
                },
            ],
            Policies =
            [
                new PolicyDocument
                {
                    Id = "POL-AI-AUP",
                    Title = "AI Acceptable Use Policy",
                    SourceFile = "policies/POL-AI-AUP.yaml",
                    Sections =
                    [
                        new PolicySection
                        {
                            Id = "purpose",
                            Heading = "Purpose and scope",
                            Clauses =
                            [
                                new PolicyClause
                                {
                                    Id = "POL-AI-AUP-001",
                                    Text = clauseText,
                                    Implements = [control.Id],
                                    Sources = [requirement.Id],
                                    Status = Schema.Draft,
                                },
                            ],
                        },
                    ],
                },
            ],
        };
    }

    [Fact]
    public void Applicability_rules_cover_every_framework_and_end_unconditionally()
    {
        var vocab = new Vocabulary
        {
            Sets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["roles"] = ["executive_owner", "ai_governance_lead", "dpo", "ciso"],
                ["frameworks"] = ["gdpr"],
            },
        };
        var missing = Base() with { Vocab = vocab };
        Assert.Contains(
            ContentValidator.Validate(missing),
            error => error.Id == "gdpr" && error.Message.Contains("no applicability rules", StringComparison.Ordinal));

        var openEnded = missing with
        {
            Applicability =
            [
                new ApplicabilityRuleSet
                {
                    Id = "gdpr",
                    Rules =
                    [
                        new ApplicabilityRule
                        {
                            Id = "gdpr-sometimes",
                            When = new FactCondition("org.id", ConditionOperator.Eq, [new StringScalar("x")]),
                            Result = "mandatory",
                            Reason = "only sometimes",
                            SourceFile = "rules/applicability.yaml",
                        },
                    ],
                },
            ],
        };
        Assert.Contains(
            ContentValidator.Validate(openEnded),
            error => error.Message.Contains("unconditional", StringComparison.Ordinal));
    }

    private static ContentPack Base() => new()
    {
        Info = new PackInfo
        {
            Id = "peritum-core",
            Version = "0.1.0",
            LawAsOf = "2026-10-01",
            Description = "Test pack.",
            SourceFile = "pack.yaml",
        },
        Facts = new FactRegistry
        {
            Facts =
            [
                Fact("org.id"),
                Fact("org.name"),
                Fact("org.roles.executive_owner"),
                Fact("org.roles.ai_governance_lead"),
                Fact("org.roles.dpo"),
                Fact("org.roles.ciso"),
                Fact("system.id"),
                Fact("system.name"),
            ],
            Variables = ["org.name"],
        },
        Vocab = new Vocabulary
        {
            Sets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["roles"] = ["executive_owner", "ai_governance_lead", "dpo", "ciso"],
            },
        },
    };

    private static FactDefinition Fact(string path) => new()
    {
        Path = path,
        Type = "string",
        Scope = path.StartsWith("org.", StringComparison.Ordinal) ? "org" : "system",
        Description = path,
        SourceFile = "facts.yaml",
    };

    private static FrameworkBundle Framework(string id, params Requirement[] requirements) => new()
    {
        Folder = id,
        Framework = new Framework
        {
            Id = id,
            Name = id,
            Type = "law",
            Licence = "public",
            Version = "1",
            SourceFile = $"frameworks/{id}/framework.yaml",
        },
        Requirements = requirements,
    };

    private static Requirement Requirement(string id) => new()
    {
        Id = id,
        Title = "Title",
        Status = Schema.Draft,
        Sources = [new SourceRef { Type = "official", Cite = "Example" }],
        SourceFile = $"frameworks/{id.Split(':')[0]}/requirements.yaml",
    };

    private static Control Control() => new()
    {
        Id = "PAI-OVS-01",
        Title = "Oversight",
        Objective = "A person reviews the output.",
        Domain = "oversight",
        Type = "preventive",
        Status = Schema.Draft,
        Sources = [new SourceRef { Type = "peritum-analysis", Cite = "Control library" }],
        SourceFile = "controls/oversight.yaml",
    };

    private static RiskScenario Risk(string id, string category, string level) => new()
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

    private static Company FullCompany() => new()
    {
        Id = "example-co",
        Name = "Example Co GmbH",
        Fictional = true,
        AsOf = new DateOnly(2026, 10, 1),
        Profile = new CompanyProfile
        {
            HqCountry = "DE",
            Employees = 120,
            AnnualTurnoverEur = 14000000,
            BalanceSheetEur = 9000000,
            Sectors = ["software_saas"],
            Markets = ["EU", "US"],
            Establishments = ["DE"],
            PublicBody = false,
            ProvidesPublicService = false,
            FinancialEntityType = "none",
            Data = new ProfileData
            {
                PersonalData = true,
                SpecialCategory = false,
                Children = false,
                DataSubjectsIn = ["EU", "US"],
                ConsumerRecordsCount = 0,
            },
            RiskAppetite = "low",
            VoluntaryFrameworks = ["iso27001"],
            Roles = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["executive_owner"] = "CEO",
                ["ai_governance_lead"] = "Lead",
                ["dpo"] = "DPO",
                ["ciso"] = "CISO",
            },
        },
        AiSystems =
        [
            new AiSystem
            {
                Id = "cv-ranker",
                Name = "Example Rank",
                Description = "Ranks applicants.",
                Status = "production",
                Role = "provider",
                Origin = "in_house",
                Vendor = "Acme",
                PlacedOnMarketIn = ["EU"],
                OutputUsedIn = ["EU"],
                AnnexIProduct = "none",
                ThirdPartyConformity = false,
                AnnexIii = ["employment_recruitment"],
                Art63DerogationClaimed = false,
                Profiling = true,
                InteractsWithNaturalPersons = false,
                GeneratesSyntheticContent = false,
                Deepfake = false,
                EmotionRecognition = false,
                Biometric = "none",
                Context = ["workplace"],
                GpaiModelProvider = false,
                GpaiSystemicRisk = false,
                OpenSourceLicence = false,
                AffectedPersons = ["job_applicants"],
                DecisionImpact = "consequential",
                HumanOversight = "review_before_decision",
                PersonalData = true,
                SpecialCategory = false,
                Children = false,
                Art5Flags = [],
                MilitaryDefenceOrNationalSecurity = false,
                ScientificResearchOnly = false,
                PersonalNonProfessional = false,
                SafetyComponent = false,
                AiIsTheProduct = false,
                SubstantialModification = false,
                IntendedPurposeChanged = false,
                Rebranded = false,
                EmotionMedicalOrSafety = false,
            },
        ],
        Controls = new CompanyControls { Default = "none", Status = new Dictionary<string, string>(StringComparer.Ordinal) },
    };

    private static string Words(int count) => string.Join(' ', Enumerable.Repeat("word", count));

    private static string RepoContent()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "pack.yaml")))
                return Path.Combine(dir.FullName, "content");
            dir = dir.Parent;
        }

        throw new InvalidOperationException("content/pack.yaml was not found.");
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        foreach (var directory in Directory.GetDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

    public sealed class WhenProbe
    {
        public ConditionNode? When { get; set; }
    }
}
