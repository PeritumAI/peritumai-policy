using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tests;

public class ContentRuleRejectionTests
{
    [Fact]
    public void The_baseline_pack_has_no_errors() =>
        Assert.Empty(ContentValidator.Validate(Base()));

    [Fact]
    public void A_plain_clause_may_use_variables_that_text_uses()
    {
        ContentPack Pack(string? plain)
        {
            var clause = Clause("Staff at {{org.name}} must follow the rule.");
            if (plain is not null)
                clause = clause with { Plain = plain };
            return Base() with
            {
                Policies =
                [
                    Pol("unused") with
                    {
                        Sections = [Section("purpose", "unused") with { Clauses = [clause] }],
                    },
                ],
            };
        }

        var baseline = ContentValidator.Validate(Pack(null)).Select(error => error.Message).ToArray();
        var withPlain = ContentValidator.Validate(Pack("You must follow this rule at {{org.name}}.")).Select(error => error.Message).ToArray();
        Assert.Equal(baseline, withPlain);
    }

    [Fact]
    public void Each_content_validator_rule_rejects_a_broken_item()
    {
        var failures = new List<string>();
        foreach (var (name, pack, fragment) in Cases())
        {
            var errors = ContentValidator.Validate(pack);
            if (!errors.Any(error => error.Message.Contains(fragment, StringComparison.Ordinal)))
                failures.Add(name + " expected '" + fragment + "' but got: " + string.Join(" || ", errors.Select(error => error.Message)));
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private static IEnumerable<(string Name, ContentPack Pack, string Fragment)> Cases()
    {
        yield return Case("pack id", Base() with { Info = Info() with { Id = "" } }, "Pack id is required.");
        yield return Case("pack version", Base() with { Info = Info() with { Version = "1" } }, "Pack version must be major.minor.patch.");
        yield return Case("law as of", Base() with { Info = Info() with { LawAsOf = "nope" } }, "law_as_of must be a yyyy-MM-dd date.");
        yield return Case("pack description", Base() with { Info = Info() with { Description = " " } }, "Pack description is required.");

        yield return Case("fact path", WithFacts(Fact("org.id") with { Path = "" }), "Fact path is required.");
        yield return Case("duplicate fact", WithFacts(Fact("org.id"), Fact("org.id")), "Duplicate fact path 'org.id'.");
        yield return Case("fact prefix", WithFacts(Fact("org.id"), Fact("not-a-path")), "must start with org. or system.");
        yield return Case("fact type", WithFacts(Fact("org.id") with { Type = "float" }), "is not boolean, integer, string, date, or list.");
        yield return Case("fact scope", WithFacts(Fact("org.id") with { Scope = "global" }), "Fact scope must be org or system.");
        yield return Case("fact scope path", WithFacts(Fact("org.id") with { Scope = "system" }), "does not match the path.");
        yield return Case("fact description", WithFacts(Fact("org.id") with { Description = " " }), "Fact description is required.");
        yield return Case("list item type", WithFacts(Fact("org.tags") with { Type = "list", ItemType = null }), "List facts need item_type string or integer.");
        yield return Case("item type only on lists", WithFacts(Fact("org.id") with { ItemType = "string" }), "item_type is only valid on list facts.");
        yield return Case("vocabulary type", WithFacts(Fact("org.id") with { Type = "integer", Vocabulary = "roles" }), "Only string facts can use a vocabulary.");
        yield return Case("missing vocabulary", WithFacts(Fact("org.id") with { Vocabulary = "missing" }), "Vocabulary 'missing' is not in vocab.yaml.");
        yield return Case("role fact", WithFacts(Fact("org.id"), Fact("org.roles.intern")), "Role 'intern' is not in vocabulary 'roles'.");
        yield return Case("missing role fact", WithoutFact("org.roles.dpo"), "Role 'dpo' needs a non-derived string fact 'org.roles.dpo'.");
        yield return Case("derived role fact", ReplaceFact("org.roles.dpo", Fact("org.roles.dpo") with { Derived = true }), "needs a non-derived string fact");
        yield return Case("duplicate variable", Base() with { Facts = Facts() with { Variables = ["org.name", "org.name"] } }, "Duplicate variable 'org.name'.");
        yield return Case("unknown variable", Base() with { Facts = Facts() with { Variables = ["nope"] } }, "Variable 'nope' is not a fact or a pack/as-of variable.");
        yield return Case("duplicate vocab", Base() with { Vocab = Roles("dpo", "dpo") }, "Duplicate vocabulary value 'dpo'.");

        yield return Case("framework id", Base() with { Frameworks = [Fw("euaia") with { Framework = Frame("euaia") with { Id = "" } }] }, "Framework id is required.");
        yield return Case("duplicate framework", Base() with { Frameworks = [Fw("euaia"), Fw("euaia")] }, "Duplicate framework id 'euaia'.");
        yield return Case("framework folder", Base() with { Frameworks = [Fw("euaia") with { Folder = "other" }] }, "does not match folder 'other'.");
        yield return Case("framework pattern", Base() with { Frameworks = [Fw("Euaia")] }, "must be lowercase words separated by dashes.");
        yield return Case("framework name", Base() with { Frameworks = [Fw("euaia") with { Framework = Frame("euaia") with { Name = " " } }] }, "Framework name is required.");
        yield return Case("framework type", Base() with { Frameworks = [Fw("euaia") with { Framework = Frame("euaia") with { Type = "nope" } }] }, "Framework type must be law, standard, framework, criteria, or principles.");
        yield return Case("framework licence", Base() with { Frameworks = [Fw("euaia") with { Framework = Frame("euaia") with { Licence = "nope" } }] }, "Framework licence must be public, public_domain, proprietary, or summary_only.");
        yield return Case("requirement id", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { Id = "" })] }, "Requirement id is required.");
        yield return Case("requirement prefix", Base() with { Frameworks = [Fw("euaia", Req("other:art-1"))] }, "must start with 'euaia:'.");
        yield return Case("requirement title", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { Title = " " })] }, "title is required.");
        yield return Case("requirement status missing", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { Status = "" })] }, "status is required.");
        yield return Case("requirement status", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { Status = "published" })] }, "status must be draft, reviewed, or approved.");
        yield return Case("requirement sources", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { Sources = [] })] }, "sources is required.");
        yield return Case("source fields", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { Sources = [new SourceRef()] })] }, "Each source needs a type and a cite.");
        yield return Case("verify note", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { Verify = true, VerifyNote = " " })] }, "verify_note is required when verify is true.");
        yield return Case("reviewed on", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { ReviewedOn = "yesterday" })] }, "is not a yyyy-MM-dd date.");
        yield return Case("requirement fact", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { AppliesWhen = Leaf("org.not_a_fact") })] }, "Fact 'org.not_a_fact' is not in the registry.");
        yield return Case("proprietary text", Base() with { Frameworks = [Fw("iso27001", Req("iso27001:A.5.1") with { Text = "Copied criterion text." }) with { Framework = Frame("iso27001") with { Licence = "proprietary" } }] }, "text is forbidden when licence is proprietary.");
        yield return Case("summary length", Base() with { Frameworks = [Fw("iso27001", Req("iso27001:A.5.1") with { Summary = Words(26) }) with { Framework = Frame("iso27001") with { Licence = "proprietary" } }] }, "the maximum is 25");
        yield return Case("ai role", Base() with { Vocab = Extra("ai_role", "provider"), Frameworks = [Fw("euaia", Req("euaia:art-1") with { AppliesTo = new AppliesTo { Roles = ["nope"] } })] }, "Role 'nope' is not in vocabulary 'ai_role'.");
        yield return Case("requirement tier", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { AppliesTo = new AppliesTo { Tiers = ["ultra"] } })] }, "Tier 'ultra' is not a known tier.");
        yield return Case("timeline group", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1") with { TimelineGroup = "missing" })] }, "Unknown timeline group 'missing'.");
        yield return Case("expected count", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1")) with { Framework = Frame("euaia") with { ExpectedCount = 2 } }] }, "expected_count is 2");
        yield return Case("duplicate timeline", Base() with { Frameworks = [Fw("euaia") with { Timeline = [Time("g"), Time("g")] }] }, "Duplicate timeline id 'g'.");
        yield return Case("applies from", Base() with { Frameworks = [Fw("euaia") with { Timeline = [Time("g") with { AppliesFrom = "nope" }] }] }, "applies_from 'nope' is not a yyyy-MM-dd date.");
        yield return Case("applies until", Base() with { Frameworks = [Fw("euaia") with { Timeline = [Time("g") with { AppliesUntil = "nope" }] }] }, "applies_until 'nope' is not a yyyy-MM-dd date.");
        yield return Case("duplicate requirement", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1"), Req("euaia:art-1"))] }, "Duplicate requirement id 'euaia:art-1'.");

        yield return Case("control id", Base() with { Controls = [Ctl() with { Id = "" }] }, "Control id is required.");
        yield return Case("duplicate control", Base() with { Controls = [Ctl(), Ctl()] }, "Duplicate control id 'PAI-OVS-01'.");
        yield return Case("control pattern", Base() with { Controls = [Ctl() with { Id = "nope" }] }, "must look like PAI-DOM-01.");
        yield return Case("control domain", Base() with { Controls = [Ctl() with { Domain = "nope" }] }, "Domain 'nope' is not a control domain.");
        yield return Case("control abbreviation", Base() with { Controls = [Ctl() with { Id = "PAI-GOV-01" }] }, "does not use the abbreviation");
        yield return Case("control file", Base() with { Controls = [Ctl() with { SourceFile = "controls/governance.yaml" }] }, "Control file 'governance' does not match domain 'oversight'.");
        yield return Case("control title", Base() with { Controls = [Ctl() with { Title = " " }] }, "title is required.");
        yield return Case("control objective", Base() with { Controls = [Ctl() with { Objective = " " }] }, "objective is required.");
        yield return Case("control type", Base() with { Controls = [Ctl() with { Type = "nope" }] }, "type must be preventive, detective, corrective, or directive.");
        yield return Case("control fact", Base() with { Controls = [Ctl() with { AppliesWhen = Leaf("org.not_a_fact") }] }, "Fact 'org.not_a_fact' is not in the registry.");

        yield return Case("mapping requirement", Base() with { Mappings = [Map("euaia:art-1") with { Requirement = "" }] }, "Mapping requirement is required.");
        yield return Case("duplicate mapping", Base() with { Mappings = [Map("euaia:art-1"), Map("euaia:art-1")] }, "Duplicate mapping for 'euaia:art-1'.");
        yield return Case("mapping file", Base() with { Mappings = [Map("euaia:art-1") with { SourceFile = "mappings/gdpr.yaml" }] }, "Mapping file 'gdpr' does not match requirement 'euaia:art-1'.");
        yield return Case("mapping controls", Base() with { Mappings = [Map("euaia:art-1") with { Controls = [] }] }, "Mapping controls must not be empty.");
        yield return Case("mapping coverage", Base() with { Mappings = [Map("euaia:art-1") with { Coverage = "nope" }] }, "coverage must be full or partial.");
        yield return Case("mapping source", Base() with { Mappings = [Map("euaia:art-1") with { Source = " " }] }, "source is required.");

        yield return Case("policy id", Base() with { Policies = [Pol("Hello.") with { Id = "" }] }, "Policy id is required.");
        yield return Case("duplicate policy", Base() with { Policies = [Pol("Hello."), Pol("Hello.")] }, "Duplicate policy id 'POL-AI-AUP'.");
        yield return Case("policy pattern", Base() with { Policies = [Pol("Hello.") with { Id = "nope" }] }, "must look like POL-AI-AUP.");
        yield return Case("policy file", Base() with { Policies = [Pol("Hello.") with { SourceFile = "policies/OTHER.yaml" }] }, "Policy file 'OTHER' does not match id 'POL-AI-AUP'.");
        yield return Case("policy title", Base() with { Policies = [Pol("Hello.") with { Title = " " }] }, "title is required.");
        yield return Case("review cycle", Base() with { Policies = [Pol("Hello.") with { ReviewCycleMonths = 0 }] }, "review_cycle_months must be a positive integer.");
        yield return Case("policy role", Base() with { Policies = [Pol("Hello.") with { OwnerRole = "nope" }] }, "Role 'nope' is not in vocabulary 'roles'.");
        yield return Case("policy fact", Base() with { Policies = [Pol("Hello.") with { AppliesWhen = Leaf("org.not_a_fact") }] }, "Fact 'org.not_a_fact' is not in the registry.");
        yield return Case("section id", Base() with { Policies = [Pol("Hello.", sectionId: "")] }, "Section id is required.");
        yield return Case("duplicate section", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello."), Section("purpose", "Hello again.")] }] }, "Duplicate section id 'purpose'.");
        yield return Case("section heading", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Heading = " " }] }] }, "Section heading is required.");
        yield return Case("section conditions", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { AppliesWhen = Leaf("org.id"), When = Leaf("org.id") }] }] }, "Section has both applies_when and when.");
        yield return Case("clause id", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Id = "" }] }] }] }, "Clause id is required.");
        yield return Case("duplicate clause", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello."), Clause("Hello again.")] }] }] }, "Duplicate clause id 'POL-AI-AUP-001'.");
        yield return Case("clause prefix", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Id = "POL-SEC-AC-1" }] }] }] }, "must start with 'POL-AI-AUP-'");
        yield return Case("clause text", Base() with { Policies = [Pol(" ")] }, "text is required.");
        yield return Case("clause implements", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Implements = [] }] }] }] }, "implements is required.");
        yield return Case("clause sources", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Sources = [] }] }] }] }, "sources is required.");
        yield return Case("markdown heading", Base() with { Policies = [Pol("Text.\n\n# No\n")] }, "Headings are not allowed.");
        yield return Case("markdown quote", Base() with { Policies = [Pol("> No\n")] }, "Block quotes are not allowed.");
        yield return Case("markdown code", Base() with { Policies = [Pol("Use `code`.")] }, "Code is not allowed.");
        yield return Case("markdown link", Base() with { Policies = [Pol("See [a](https://example.com).")] }, "Links and images are not allowed.");
        yield return Case("markdown html", Base() with { Policies = [Pol("Use <b>bold</b>.")] }, "HTML is not allowed.");
        yield return Case("markdown rule", Base() with { Policies = [Pol("Stop.\n\n---\n")] }, "Thematic breaks are not allowed.");
        yield return Case("markdown list", Base() with { Policies = [Pol("* item\n")] }, "Unordered lists must use '-'.");
        yield return Case("markdown ordered", Base() with { Policies = [Pol("1) item\n")] }, "Ordered lists must use '1.'.");
        yield return Case("markdown emphasis", Base() with { Policies = [Pol("This is _not_ asterisk emphasis.")] }, "Emphasis must be *italic* or **bold**.");
        yield return Case("unclosed variable", Base() with { Policies = [Pol("Hello {{name")] }, "Unclosed '{{'.");
        yield return Case("variable name", Base() with { Policies = [Pol("Hello {{bad name}}.")] }, "is not a registry name.");
        yield return Case("unknown template variable", Base() with { Policies = [Pol("Hello {{nope}}.")] }, "is not in the variable registry.");
        yield return Case("plain markdown", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Plain = "Use `code`." }] }] }] }, "Code is not allowed.");
        yield return Case("plain variable", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Plain = "Hello {{org.name}}." }] }] }] }, "which text does not use.");

        yield return Case("risk id", Base() with { Risks = [Rsk() with { Id = "" }] }, "Risk id is required.");
        yield return Case("duplicate risk", Base() with { Risks = [Rsk(), Rsk()] }, "Duplicate risk id 'RSK-OPS-01'.");
        yield return Case("risk pattern", Base() with { Risks = [Rsk() with { Id = "nope" }] }, "must look like RSK-FAIR-01.");
        yield return Case("risk level", Base() with { Risks = [Rsk() with { Level = "nope" }] }, "level must be org or system.");
        yield return Case("risk category", Base() with { Risks = [Rsk() with { Category = "nope" }] }, "is not a risk category.");
        yield return Case("risk file", Base() with { Risks = [Rsk() with { SourceFile = "risks/fairness.yaml" }] }, "Risk file 'fairness' does not match category 'operational'.");
        yield return Case("risk title", Base() with { Risks = [Rsk() with { Title = " " }] }, "title is required.");
        yield return Case("risk base", Base() with { Risks = [Rsk() with { Base = null }] }, "base is required.");
        yield return Case("risk score", Base() with { Risks = [Rsk() with { Base = new RiskBase { Likelihood = 0, Impact = 3 } }] }, "base likelihood and impact must be integers from 1 to 5.");
        yield return Case("modifier reason", Base() with { Risks = [Rsk() with { Modifiers = [new RiskModifier { Reason = " " }] }] }, "modifier reason is required.");
        yield return Case("mitigation control", Base() with { Risks = [Rsk() with { Mitigations = [new RiskMitigation { Control = "", Reduces = "likelihood", By = 1 }] }] }, "mitigation control is required.");
        yield return Case("mitigation reduces", Base() with { Risks = [Rsk() with { Mitigations = [new RiskMitigation { Control = "PAI-OVS-01", Reduces = "nope", By = 1 }] }] }, "mitigation reduces must be likelihood or impact.");
        yield return Case("mitigation by", Base() with { Risks = [Rsk() with { Mitigations = [new RiskMitigation { Control = "PAI-OVS-01", Reduces = "likelihood", By = 0 }] }] }, "mitigation by must be at least 1.");
        yield return Case("scale score", Base() with { Scales = Scales(9, 1) }, "likelihood score must be from 1 to 5.");
        yield return Case("duplicate scale", Base() with { Scales = new RiskScales { Likelihood = [Level(1), Level(1)], Impact = [Level(1)], SourceFile = "risks/scales.yaml" } }, "Duplicate likelihood score 1.");
        yield return Case("scale text", Base() with { Scales = new RiskScales { Likelihood = [Level(1) with { Name = "", Description = "" }], Impact = [Level(1)], SourceFile = "risks/scales.yaml" } }, "likelihood scale entries need a name and a description.");

        yield return Case("evidence id", Base() with { Evidence = [Ev() with { Id = "" }] }, "Evidence id is required.");
        yield return Case("duplicate evidence", Base() with { Evidence = [Ev(), Ev()] }, "Duplicate evidence id 'EV-INV-01'.");
        yield return Case("evidence pattern", Base() with { Evidence = [Ev() with { Id = "nope" }] }, "must look like EV-INV-01.");
        yield return Case("evidence title", Base() with { Evidence = [Ev() with { Title = " " }] }, "title is required.");

        yield return Case("duplicate raci", Base() with { Raci = [Raci(), Raci()] }, "Duplicate RACI domain 'governance'.");
        yield return Case("raci domain", Base() with { Raci = [Raci() with { Domain = "nope" }] }, "Domain 'nope' is not a control domain.");
        yield return Case("raci responsible", Base() with { Raci = [Raci() with { Responsible = " " }] }, "responsible is required.");
        yield return Case("raci accountable", Base() with { Raci = [Raci() with { Accountable = " " }] }, "accountable is required.");
        yield return Case("raci role", Base() with { Raci = [Raci() with { Consulted = ["nope"] }] }, "Role 'nope' is not in vocabulary 'roles'.");
        yield return Case("roles vocabulary missing", Base() with { Vocab = new Vocabulary { Sets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) }, Raci = [Raci()] }, "Vocabulary 'roles' is missing.");

        yield return Case("classification id", Base() with { ClassificationRules = [Cls() with { Id = "" }] }, "Classification rule id is required.");
        yield return Case("duplicate classification", Base() with { ClassificationRules = [Cls(), Cls()] }, "Duplicate classification rule id 'rule-1'.");
        yield return Case("classification step", Base() with { ClassificationRules = [Cls() with { Step = "nope" }] }, "is not a known step.");
        yield return Case("classification level", Base() with { ClassificationRules = [Cls() with { Level = "nope" }] }, "Classification rule level must be system or organisation.");
        yield return Case("classification tier", Base() with { ClassificationRules = [Cls() with { Tier = "ultra" }] }, "Tier 'ultra' is not a known tier.");
        yield return Case("classification confidence", Base() with { ClassificationRules = [Cls() with { Confidence = "maybe" }] }, "confidence must be determined or needs_review.");
        yield return Case("classification reason", Base() with { ClassificationRules = [Cls() with { Reason = " " }] }, "reason is required.");
        yield return Case("literacy level", Base() with { ClassificationRules = [Cls() with { Literacy = true, Level = "system" }] }, "literacy rules are organisation level.");
        yield return Case("classification role", Base() with { Vocab = Extra("ai_role", "provider"), ClassificationRules = [Cls() with { Roles = ["nope"] }] }, "Role 'nope' is not in vocabulary 'ai_role'.");
        yield return Case("add role fact", Base() with { ClassificationRules = [Cls() with { AddRoleFromFact = "org.missing" }] }, "must be a string fact.");
        yield return Case("derived id", WithFlag(p => p with { DerivedFactRules = [Der() with { Id = "" }] }), "Derived fact rule id is required.");
        yield return Case("duplicate derived", WithFlag(p => p with { DerivedFactRules = [Der(), Der()] }), "Duplicate derived fact rule id 'derive-1'.");
        yield return Case("derived fact missing", Base() with { DerivedFactRules = [Der() with { Fact = "org.missing" }] }, "Fact 'org.missing' is not in the registry.");
        yield return Case("derived fact type", Base() with { DerivedFactRules = [Der() with { Fact = "org.id" }] }, "must be a derived boolean.");
        yield return Case("unknown compute", WithFlag(p => p with { DerivedFactRules = [Der() with { Compute = "nope", Value = null, Otherwise = null }] }), "Unknown compute 'nope'.");
        yield return Case("compute extras", WithFlag(p => p with { DerivedFactRules = [Der() with { Compute = "any_ai_system", When = Leaf("org.id"), Value = true }] }), "cannot also set when, value, or otherwise.");
        yield return Case("condition value", WithFlag(p => p with { DerivedFactRules = [Der() with { Value = null, Otherwise = null }] }), "A condition rule needs value and otherwise.");
        yield return Case("list nonempty", WithFlag(p => p with { DerivedFactRules = [Der() with { Compute = "list_nonempty", Source = "org.id", Value = null, Otherwise = null }] }), "list_nonempty needs a list fact in source.");
        yield return Case("applicability id", Base() with { Applicability = [App("gdpr") with { Id = "" }] }, "Applicability framework id is required.");
        yield return Case("duplicate applicability", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("gdpr"), App("gdpr")] }, "Duplicate applicability framework 'gdpr'.");
        yield return Case("applicability vocab", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("nope")] }, "Framework 'nope' is not in vocabulary 'frameworks'.");
        yield return Case("applicability rules", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("gdpr") with { Rules = [] }] }, "needs at least one rule.");
        yield return Case("applicability unconditional", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("gdpr") with { Rules = [Rule("gdpr-1") with { When = Leaf("org.id") }] }] }, "The last applicability rule must be unconditional.");
        yield return Case("applicability rule id", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("gdpr") with { Rules = [Rule("gdpr-1") with { Id = "" }] }] }, "Applicability rule id is required.");
        yield return Case("duplicate applicability rule", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("gdpr") with { Rules = [Rule("gdpr-1") with { When = Leaf("org.id") }, Rule("gdpr-1")] }] }, "Duplicate applicability rule id 'gdpr-1'.");
        yield return Case("applicability result", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("gdpr") with { Rules = [Rule("gdpr-1") with { Result = "maybe" }] }] }, "is not mandatory, voluntary, not_applicable, or needs_review.");
        yield return Case("applicability reason", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("gdpr") with { Rules = [Rule("gdpr-1") with { Reason = " " }] }] }, "reason is required.");
        yield return Case("applicability verify", Base() with { Vocab = Extra("frameworks", "gdpr"), Applicability = [App("gdpr") with { Rules = [Rule("gdpr-1") with { Verify = true, VerifyNote = " " }] }] }, "verify_note is required when verify is true.");
        yield return Case("missing applicability", Base() with { Vocab = Extra("frameworks", "gdpr", "euaia"), Applicability = [App("gdpr")] }, "Framework 'euaia' has no applicability rules.");

        yield return Case("mapping requirement missing", Base() with { Mappings = [Map("euaia:missing") with { Controls = ["PAI-NOPE-01"] }] }, "Requirement 'euaia:missing' does not exist.");
        yield return Case("mapping control missing", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1"))], Mappings = [Map("euaia:art-1") with { Controls = ["PAI-NOPE-01"] }] }, "Control 'PAI-NOPE-01' does not exist.");
        yield return Case("control unmapped", Base() with { Controls = [Ctl()] }, "Control 'PAI-OVS-01' has no mapping.");
        yield return Case("evidence missing", Base() with { Controls = [Ctl() with { Evidence = ["EV-NOPE-01"] }] }, "Evidence 'EV-NOPE-01' does not exist.");
        yield return Case("complete requirement unmapped", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1")) with { Framework = Frame("euaia") with { Complete = true } }] }, "has no mapping and the framework is complete.");
        yield return Case("clause control missing", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Implements = ["PAI-NOPE-01"] }] }] }] }, "Control 'PAI-NOPE-01' does not exist.");
        yield return Case("clause requirement missing", Base() with { Policies = [Pol("Hello.") with { Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Sources = ["euaia:missing"] }] }] }] }, "Requirement 'euaia:missing' does not exist.");
        yield return Case("risk control missing", Base() with { Risks = [Rsk() with { Mitigations = [new RiskMitigation { Control = "PAI-NOPE-01", Reduces = "likelihood", By = 1 }] }] }, "Control 'PAI-NOPE-01' does not exist.");
        yield return Case("risk requirement missing", Base() with { Risks = [Rsk() with { Frameworks = ["euaia:missing"] }] }, "Requirement 'euaia:missing' does not exist.");
        yield return Case("evidence control missing", Base() with { Evidence = [Ev() with { Controls = ["PAI-NOPE-01"] }] }, "Control 'PAI-NOPE-01' does not exist.");

        yield return Case("approved mapping requirement", Linked(requirement: Schema.Draft, control: Schema.Reviewed, mapping: Schema.Approved), "Approved mapping depends on draft requirement");
        yield return Case("approved mapping control", Linked(requirement: Schema.Reviewed, control: Schema.Draft, mapping: Schema.Approved), "Approved mapping depends on draft control");
        yield return Case("approved control evidence", ApprovedControl(), "Approved control depends on draft evidence");
        yield return Case("approved clause control", ApprovedClause(control: Schema.Draft, requirement: Schema.Reviewed, clause: Schema.Approved, policy: Schema.Draft), "Approved clause depends on draft control");
        yield return Case("approved clause requirement", ApprovedClause(control: Schema.Reviewed, requirement: Schema.Draft, clause: Schema.Approved, policy: Schema.Draft), "Approved clause depends on draft requirement");
        yield return Case("approved policy clause", ApprovedClause(control: Schema.Reviewed, requirement: Schema.Reviewed, clause: Schema.Draft, policy: Schema.Approved), "Approved policy depends on draft clause");
        yield return Case("approved risk control", Base() with { Controls = [Ctl()], Risks = [Rsk() with { Status = Schema.Approved, Mitigations = [new RiskMitigation { Control = "PAI-OVS-01", Reduces = "likelihood", By = 1 }] }] }, "Approved risk depends on draft control");
        yield return Case("approved risk requirement", Base() with { Frameworks = [Fw("euaia", Req("euaia:art-1"))], Risks = [Rsk() with { Status = Schema.Approved, Frameworks = ["euaia:art-1"] }] }, "Approved risk depends on draft requirement");

        yield return Case("glossary fields", Base() with { Glossary = [new GlossaryTerm { Term = "control", Definition = " ", Source = "NIST SP 800-53 Rev. 5" }] }, "Glossary term, definition, and source are required.");
        yield return Case(
            "glossary duplicate",
            Base() with
            {
                Glossary =
                [
                    new GlossaryTerm { Term = "control", Definition = "A control is a safeguard.", Source = "NIST SP 800-53 Rev. 5" },
                    new GlossaryTerm { Term = "control", Definition = "A control is a safeguard.", Source = "NIST SP 800-53 Rev. 5" },
                ],
            },
            "Duplicate glossary term 'control'.");
    }

    private static (string Name, ContentPack Pack, string Fragment) Case(string name, ContentPack pack, string fragment) => (name, pack, fragment);

    private static ContentPack Linked(string requirement, string control, string mapping) => Base() with
    {
        Frameworks = [Fw("euaia", Req("euaia:art-1") with { Status = requirement })],
        Controls = [Ctl() with { Status = control }],
        Mappings = [Map("euaia:art-1") with { Status = mapping }],
    };

    private static ContentPack ApprovedControl() => Base() with
    {
        Frameworks = [Fw("euaia", Req("euaia:art-1")) with { Framework = Frame("euaia") with { Complete = false } }],
        Controls = [Ctl() with { Status = Schema.Approved, Evidence = ["EV-INV-01"] }],
        Mappings = [Map("euaia:art-1")],
        Evidence = [Ev()],
    };

    private static ContentPack ApprovedClause(string control, string requirement, string clause, string policy) => Base() with
    {
        Frameworks = [Fw("euaia", Req("euaia:art-1") with { Status = requirement })],
        Controls = [Ctl() with { Status = control }],
        Mappings = [Map("euaia:art-1")],
        Policies =
        [
            Pol("Hello.") with
            {
                Status = policy,
                Sections = [Section("purpose", "Hello.") with { Clauses = [Clause("Hello.") with { Status = clause }] }],
            },
        ],
    };

    private static ContentPack Base() => new()
    {
        Info = Info(),
        Facts = Facts(),
        Vocab = Roles("executive_owner", "ai_governance_lead", "dpo", "ciso"),
    };

    private static PackInfo Info() => new()
    {
        Id = "peritum-core",
        Version = "0.1.0",
        LawAsOf = "2026-10-01",
        Description = "Test pack.",
        SourceFile = "pack.yaml",
    };

    private static FactRegistry Facts() => new()
    {
        Facts = [Fact("org.id"), Fact("org.name"), Fact("org.roles.executive_owner"), Fact("org.roles.ai_governance_lead"), Fact("org.roles.dpo"), Fact("org.roles.ciso"), Fact("system.id")],
        Variables = ["org.name"],
    };

    private static ContentPack WithFacts(params FactDefinition[] facts)
    {
        var roles = Facts().Facts.Where(fact => fact.Path.StartsWith("org.roles.", StringComparison.Ordinal) && facts.All(item => item.Path != fact.Path));
        return Base() with { Facts = Facts() with { Facts = facts.Concat(roles).ToArray() } };
    }

    private static ContentPack WithoutFact(string path) =>
        Base() with { Facts = Facts() with { Facts = Facts().Facts.Where(fact => fact.Path != path).ToArray() } };

    private static ContentPack ReplaceFact(string path, FactDefinition fact) =>
        Base() with { Facts = Facts() with { Facts = Facts().Facts.Select(item => item.Path == path ? fact : item).ToArray() } };

    private static ContentPack WithFlag(Func<ContentPack, ContentPack> edit)
    {
        var pack = Base() with { Facts = Facts() with { Facts = Facts().Facts.Append(Fact("org.flag") with { Type = "boolean", Derived = true }).ToArray() } };
        return edit(pack);
    }

    private static FactDefinition Fact(string path) => new()
    {
        Path = path,
        Type = "string",
        Scope = path.StartsWith("system.", StringComparison.Ordinal) ? "system" : "org",
        Description = path,
        SourceFile = "facts.yaml",
    };

    private static Vocabulary Roles(params string[] roles) => new()
    {
        Sets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["roles"] = roles },
    };

    private static Vocabulary Extra(string key, params string[] values)
    {
        var sets = new Dictionary<string, IReadOnlyList<string>>(Roles("executive_owner", "ai_governance_lead", "dpo", "ciso").Sets, StringComparer.Ordinal)
        {
            [key] = values,
        };
        return new Vocabulary { Sets = sets };
    }

    private static FrameworkBundle Fw(string id, params Requirement[] requirements) => new()
    {
        Folder = id,
        Framework = Frame(id),
        Requirements = requirements,
    };

    private static Framework Frame(string id) => new()
    {
        Id = id,
        Name = id,
        Type = "law",
        Licence = "public",
        SourceFile = $"frameworks/{id}/framework.yaml",
    };

    private static Requirement Req(string id) => new()
    {
        Id = id,
        Title = "Title",
        Status = Schema.Draft,
        Sources = [new SourceRef { Type = "official", Cite = "Example" }],
        SourceFile = "frameworks/" + id.Split(':')[0] + "/requirements.yaml",
    };

    private static TimelineEntry Time(string id) => new()
    {
        Id = id,
        AppliesFrom = "2026-08-02",
        SourceFile = "frameworks/euaia/timeline.yaml",
    };

    private static Control Ctl() => new()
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

    private static ControlMapping Map(string requirement) => new()
    {
        Requirement = requirement,
        Controls = ["PAI-OVS-01"],
        Coverage = "full",
        Source = "peritum-analysis",
        Status = Schema.Draft,
        SourceFile = "mappings/" + requirement.Split(':')[0] + ".yaml",
    };

    private static PolicyDocument Pol(string text, string sectionId = "purpose") => new()
    {
        Id = "POL-AI-AUP",
        Title = "Acceptable use",
        ReviewCycleMonths = 12,
        SourceFile = "policies/POL-AI-AUP.yaml",
        Sections = [Section(sectionId, text)],
    };

    private static PolicySection Section(string id, string text) => new()
    {
        Id = id,
        Heading = "Purpose",
        Clauses = [Clause(text)],
    };

    private static PolicyClause Clause(string text) => new()
    {
        Id = "POL-AI-AUP-001",
        Text = text,
        Implements = ["PAI-OVS-01"],
        Sources = ["euaia:art-1"],
        Status = Schema.Draft,
    };

    private static RiskScenario Rsk() => new()
    {
        Id = "RSK-OPS-01",
        Title = "Inventory gap",
        Level = "org",
        Category = "operational",
        Base = new RiskBase { Likelihood = 3, Impact = 3 },
        Status = Schema.Draft,
        Sources = [new SourceRef { Type = "peritum-analysis", Cite = "Risk catalogue" }],
        SourceFile = "risks/operational.yaml",
    };

    private static RiskScales Scales(int likelihood, int impact) => new()
    {
        Likelihood = [Level(likelihood)],
        Impact = [Level(impact)],
        SourceFile = "risks/scales.yaml",
    };

    private static RiskScaleLevel Level(int score) => new()
    {
        Score = score,
        Name = "Level " + score.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Description = "Described.",
    };

    private static EvidenceItem Ev() => new()
    {
        Id = "EV-INV-01",
        Title = "Inventory",
        Status = Schema.Draft,
        Sources = [new SourceRef { Type = "peritum-analysis", Cite = "Evidence" }],
        SourceFile = "evidence.yaml",
    };

    private static RaciRow Raci() => new()
    {
        Domain = "governance",
        Responsible = "ai_governance_lead",
        Accountable = "executive_owner",
        SourceFile = "raci.yaml",
    };

    private static ClassificationRule Cls() => new()
    {
        Id = "rule-1",
        Step = "scope",
        Level = "system",
        Reason = "Because.",
        SourceFile = "rules/euaia-classification.yaml",
    };

    private static DerivedFactRule Der() => new()
    {
        Id = "derive-1",
        Fact = "org.flag",
        Value = true,
        Otherwise = false,
        SourceFile = "rules/derived-facts.yaml",
    };

    private static ApplicabilityRuleSet App(string id) => new()
    {
        Id = id,
        Rules = [Rule(id + "-1")],
    };

    private static ApplicabilityRule Rule(string id) => new()
    {
        Id = id,
        Result = "mandatory",
        Reason = "Because.",
        SourceFile = "rules/applicability.yaml",
    };

    private static FactCondition Leaf(string fact) =>
        new(fact, ConditionOperator.Eq, [new StringScalar("x")]);

    private static string Words(int count) => string.Join(' ', Enumerable.Repeat("word", count));
}
