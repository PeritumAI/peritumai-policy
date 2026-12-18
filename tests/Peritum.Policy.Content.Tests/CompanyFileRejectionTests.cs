using System.Text;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tests;

public class CompanyFileRejectionTests
{
    [Fact]
    public void A_minimal_company_file_is_accepted()
    {
        var errors = Check(Base(), """
            id: co
            name: Co
            profile: {}
            """);
        Assert.Empty(errors);
    }

    [Fact]
    public void Each_company_file_rule_rejects_a_broken_file()
    {
        var pack = Base();
        Reject(pack, "[]", "Company file must be a mapping.");
        Reject(pack, """
            name: Co
            profile: {}
            """, "id is required.");
        Reject(pack, """
            id: co
            name: ""
            profile: {}
            """, "name is required.");
        Reject(pack, """
            id: co
            name: Co
            """, "profile is required.");
        Reject(pack, """
            id: co
            name: Co
            profile: []
            """, "profile must be a mapping.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            invented: true
            """, "Unknown field 'invented'.");
        Reject(pack, """
            id: co
            name: Co
            fictional: "yes"
            profile: {}
            """, "fictional must be a boolean.");
        Reject(pack, """
            id: co
            name: Co
            as_of: "yesterday"
            profile: {}
            """, "is not a yyyy-MM-dd date.");
        Reject(pack, """
            id: co
            name: Co
            profile:
              employees: "many"
            """, "employees must be an integer.");
        Reject(pack, """
            id: co
            name: Co
            profile:
              sectors: EU
            """, "sectors must be a list.");
        Reject(pack, """
            id: co
            name: Co
            profile:
              sectors: [1]
            """, "sectors entries must be strings.");
        Reject(pack, """
            id: co
            name: Co
            profile:
              roles:
                dpo: ""
            """, "profile.roles.dpo must be a non-empty string.");
        Reject(pack, """
            id: co
            name: Co
            profile:
              roles:
                intern: Pat
            """, "Role 'intern' is not in vocabulary 'roles'.");
        Reject(pack, """
            id: co
            name: Co
            profile:
              employees: 4
            """, "Fact 'org.employees' is not in the registry.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            ai_systems: {}
            """, "ai_systems must be a list.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            ai_systems:
              - name: Nameless
            """, "ai system id is required.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            ai_systems:
              - id: a
                name: ""
            """, "name is required.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            ai_systems:
              - id: a
                name: A
              - id: a
                name: B
            """, "Duplicate AI system id 'a'.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            controls:
              default: weird
            """, "controls.default 'weird' must be none, partial, or implemented.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            controls:
              status:
                nope: none
            """, "Control id 'nope' must look like PAI-DOM-01.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            controls:
              status:
                PAI-GOV-01: weird
            """, "Control status 'weird' must be none, partial, or implemented.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            controls:
              status:
                PAI-GOV-01: 1
            """, "controls.status.PAI-GOV-01 must be a string.");
        Reject(pack, """
            id: co
            name: Co
            profile: {}
            risk_overrides: {}
            """, "risk_overrides must be a list.");

        var withRisks = pack with
        {
            Risks =
            [
                Risk("RSK-FAIR-01", "fairness", "system"),
                Risk("RSK-OPS-01", "operational", "org"),
                Risk(Schema.ProhibitedPracticeRiskId, "legal", "system"),
            ],
        };
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-MISSING-01
                system: hire
                residual: { likelihood: 3, impact: 3 }
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "Unknown risk 'RSK-MISSING-01'.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - system: hire
                residual: { likelihood: 3, impact: 3 }
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "risk is required.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                residual: { likelihood: 3, impact: 3 }
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "system is required for a system-level risk.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                system: missing
                residual: { likelihood: 3, impact: 3 }
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "Unknown system 'missing'.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-OPS-01
                system: hire
                residual: { likelihood: 3, impact: 3 }
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "system must be omitted for an organisation risk.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                system: hire
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "At least one of inherent or residual is required.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                system: hire
                inherent: {}
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "inherent score is empty.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                system: hire
                residual: { likelihood: 0, impact: 3 }
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "residual likelihood must be an integer from 1 to 5.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                system: hire
                residual: { likelihood: 3, impact: 3 }
                reviewer: A
                date: 2026-10-01
            """), "reason is required.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                system: hire
                residual: { likelihood: 3, impact: 3 }
                reason: Because
                date: 2026-10-01
            """), "reviewer is required.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                system: hire
                residual: { likelihood: 3, impact: 3 }
                reason: Because
                reviewer: A
            """), "date is required.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-FAIR-01
                system: hire
                residual: { likelihood: 3, impact: 3 }
                decision: nope
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "decision must be mitigate, accept, transfer, or avoid.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-LEGAL-00
                system: hire
                residual: { likelihood: 4, impact: 5 }
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "RSK-LEGAL-00 cannot be overridden downward.");
        Reject(withRisks, CompanyFile(overrideYaml: """
              - risk: RSK-LEGAL-00
                system: hire
                residual: { likelihood: 5, impact: 5 }
                decision: mitigate
                reason: Because
                reviewer: A
                date: 2026-10-01
            """), "RSK-LEGAL-00 decision may only be avoid.");

        var derived = WithFact(pack, "org.employees", "integer", derived: true);
        Reject(derived, """
            id: co
            name: Co
            profile:
              employees: 4
            """, "Fact 'org.employees' is derived and cannot be set on the company file.");

        var wrongType = WithFact(pack, "org.employees", "boolean", derived: false);
        Reject(wrongType, """
            id: co
            name: Co
            profile:
              employees: 4
            """, "Fact 'org.employees' must be a boolean.");

        var dateType = WithFact(pack, "org.as_of", "integer", derived: false);
        Reject(dateType, """
            id: co
            name: Co
            as_of: 2026-10-01
            profile: {}
            """, "Fact 'org.as_of' must be a integer.");

        var missingVocab = WithFact(pack, "org.sectors", "list", derived: false, itemType: "string", vocabulary: "sectors");
        Reject(missingVocab, """
            id: co
            name: Co
            profile:
              sectors: [retail_ecommerce]
            """, "Vocabulary 'sectors' is not in vocab.yaml.");

        var sectors = missingVocab with
        {
            Vocab = new Vocabulary
            {
                Sets = new Dictionary<string, IReadOnlyList<string>>(pack.Vocab.Sets, StringComparer.Ordinal)
                {
                    ["sectors"] = ["retail_ecommerce"],
                },
            },
        };
        Reject(sectors, """
            id: co
            name: Co
            profile:
              sectors: [nope]
            """, "Value 'nope' is not in vocabulary 'sectors'.");

        var integerList = WithFact(pack, "org.sectors", "list", derived: false, itemType: "integer");
        Reject(integerList, """
            id: co
            name: Co
            profile:
              sectors: [retail_ecommerce]
            """, "Fact 'org.sectors' must be a list of integer.");

        var appetite = WithFact(pack, "org.risk_appetite", "string", derived: false, vocabulary: "appetite");
        var appetitePack = appetite with
        {
            Vocab = new Vocabulary
            {
                Sets = new Dictionary<string, IReadOnlyList<string>>(appetite.Vocab.Sets, StringComparer.Ordinal)
                {
                    ["appetite"] = ["low"],
                },
            },
        };
        Reject(appetitePack, """
            id: co
            name: Co
            profile:
              risk_appetite: huge
            """, "Value 'huge' is not in vocabulary 'appetite'.");

        var syntax = new List<ValidationError>();
        CompanyParser.Parse("[", "companies/broken.yaml", syntax);
        Assert.NotEmpty(syntax);
    }

    private static void Reject(ContentPack pack, string yaml, string fragment)
    {
        var errors = Check(pack, yaml);
        Assert.True(
            errors.Any(error => error.Message.Contains(fragment, StringComparison.Ordinal)),
            fragment + "\n--- yaml ---\n" + yaml + "\n--- errors ---\n" + string.Join(" || ", errors.Select(error => error.Message)));
    }

    private static List<ValidationError> Check(ContentPack pack, string yaml)
    {
        using var temp = new TempFolder();
        var path = Path.Combine(temp.Path, "company.yaml");
        File.WriteAllText(path, yaml);
        var errors = new List<ValidationError>();
        var company = CompanyParser.Parse(File.ReadAllText(path), "companies/broken.yaml", errors);
        errors.AddRange(CompanyValidator.Validate(company, pack, "companies/broken.yaml"));
        return errors;
    }

    private static string CompanyFile(string overrideYaml)
    {
        var body = """
            id: co
            name: Co
            profile: {}
            ai_systems:
              - id: hire
                name: Hire
            risk_overrides:
            """;
        var lines = overrideYaml.Replace("\r\n", "\n", StringComparison.Ordinal).Trim().Split('\n');
        var builder = new StringBuilder();
        builder.Append(body.TrimEnd()).Append('\n');
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
                continue;
            builder.Append(trimmed.StartsWith("- ", StringComparison.Ordinal) ? "  " : "    ");
            builder.AppendLine(trimmed);
        }

        return builder.ToString();
    }

    private static ContentPack WithFact(ContentPack pack, string path, string type, bool derived, string? itemType = null, string? vocabulary = null)
    {
        var facts = pack.Facts.Facts.Append(new FactDefinition
        {
            Path = path,
            Type = type,
            ItemType = itemType,
            Vocabulary = vocabulary,
            Scope = "org",
            Derived = derived,
            Description = path,
            SourceFile = "facts.yaml",
        }).ToArray();
        return pack with { Facts = pack.Facts with { Facts = facts } };
    }

    private static ContentPack Base() => new()
    {
        Info = new PackInfo { Id = "peritum-core", Version = "0.1.0", LawAsOf = "2026-10-01", Description = "Test.", SourceFile = "pack.yaml" },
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
            ],
            Variables = ["org.name"],
        },
        Vocab = new Vocabulary
        {
            Sets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["roles"] = ["executive_owner", "ai_governance_lead", "dpo", "ciso"],
                ["control_status"] = ["none", "partial", "implemented"],
            },
        },
    };

    private static FactDefinition Fact(string path) => new()
    {
        Path = path,
        Type = "string",
        Scope = "org",
        Description = path,
        SourceFile = "facts.yaml",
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
}
