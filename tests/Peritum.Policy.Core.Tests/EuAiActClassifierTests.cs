using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Tests;

public class EuAiActClassifierTests
{
    [Fact]
    public void Prohibited_tier_overrides_a_later_high_classification()
    {
        var company = Company(new AiSystem
        {
            Id = "both",
            EmotionRecognition = true,
            Profiling = true,
        });
        var rules = new ClassificationRule[]
        {
            Rule("ban", "prohibited", Eq("system.emotion_recognition", true), tier: "prohibited", reason: "banned"),
            Rule("high", "annex_iii", Eq("system.profiling", true), tier: "high", reason: "annex"),
            Rule("min", "residual", when: null, tier: "minimal", reason: "minimal risk"),
        };

        var system = EuAiActClassifier.Classify(company, [], rules).System("both");

        Assert.Equal("prohibited", system.Tier);
        Assert.Contains(system.Reasons, reason => reason.Contains("banned", StringComparison.Ordinal));
        Assert.Contains(system.Reasons, reason => reason.Contains("annex", StringComparison.Ordinal));
        Assert.DoesNotContain(system.Reasons, reason => reason.Contains("minimal", StringComparison.Ordinal));
    }

    [Fact]
    public void Needs_review_is_not_cleared_by_a_later_determined_rule()
    {
        var company = Company(new AiSystem { Id = "s", Profiling = false });
        var rules = new ClassificationRule[]
        {
            Rule("review", "annex_iii", Eq("system.profiling", false), tier: "high", confidence: "needs_review", reason: "Art. 6(4)"),
            Rule("later", "annex_iii", Eq("system.profiling", false), tier: "high", confidence: "determined", reason: "still high"),
        };

        var system = EuAiActClassifier.Classify(company, [], rules).System("s");

        Assert.Equal("high", system.Tier);
        Assert.Equal("needs_review", system.Confidence);
    }

    [Fact]
    public void Out_of_scope_stops_before_later_rules()
    {
        var company = Company(new AiSystem { Id = "s", MilitaryDefenceOrNationalSecurity = true, EmotionRecognition = true });
        var rules = new ClassificationRule[]
        {
            Rule("scope", "scope", Eq("system.military_defence_or_national_security", true), tier: "out_of_scope", stop: true, reason: "out"),
            Rule("ban", "prohibited", Eq("system.emotion_recognition", true), tier: "prohibited", reason: "banned"),
        };

        var run = EuAiActClassifier.Classify(company, [], rules);

        Assert.Equal("out_of_scope", run.System("s").Tier);
        Assert.DoesNotContain(run.Trace, entry => entry.RuleId == "ban");
    }

    [Fact]
    public void Transparency_stays_with_a_high_tier_and_does_not_attach_to_a_prohibited_tier()
    {
        var high = EuAiActClassifier.Classify(
            Company(new AiSystem { Id = "s", Profiling = true, InteractsWithNaturalPersons = true }),
            [],
            [
                Rule("high", "annex_iii", Eq("system.profiling", true), tier: "high", reason: "annex"),
                Rule("show", "transparency", Eq("system.interacts_with_natural_persons", true), tier: "limited", transparency: ["art-50-1"], reason: "Art. 50(1)"),
            ]).System("s");
        Assert.Equal("high", high.Tier);
        Assert.Equal(["art-50-1"], high.Transparency);

        var banned = EuAiActClassifier.Classify(
            Company(new AiSystem { Id = "s", EmotionRecognition = true, InteractsWithNaturalPersons = true }),
            [],
            [
                Rule("ban", "prohibited", Eq("system.emotion_recognition", true), tier: "prohibited", reason: "banned"),
                Rule("show", "transparency", Eq("system.interacts_with_natural_persons", true), tier: "limited", transparency: ["art-50-1"], reason: "Art. 50(1)"),
            ]).System("s");
        Assert.Equal("prohibited", banned.Tier);
        Assert.Empty(banned.Transparency);
    }

    [Fact]
    public void Eu_establishment_derives_system_nexus()
    {
        var company = Company(new AiSystem
        {
            Id = "s",
            PlacedOnMarketIn = [],
            OutputUsedIn = [],
        });
        company = company with
        {
            Profile = company.Profile with { Establishments = ["IE"] },
        };
        var derived = new DerivedFactRule[]
        {
            new()
            {
                Id = "derive-org-established-in-eu",
                Fact = "org.established_in_eu",
                When = new FactCondition("org.establishments", ConditionOperator.Contains, [new StringScalar("IE")]),
                Value = true,
                Otherwise = false,
            },
            new()
            {
                Id = "derive-system-eu-nexus",
                Fact = "system.eu_nexus",
                When = new FactCondition("org.established_in_eu", ConditionOperator.Eq, [new BoolScalar(true)]),
                Value = true,
                Otherwise = false,
            },
        };

        var run = EuAiActClassifier.Classify(company, derived, []);

        Assert.Contains(run.Trace, entry => entry.RuleId == "derive-system-eu-nexus" && entry.Result == "true");
    }

    private static Company Company(AiSystem system) => new()
    {
        Id = "co",
        Name = "Co",
        Profile = new CompanyProfile(),
        AiSystems = [system],
    };

    private static FactCondition Eq(string fact, bool value) =>
        new(fact, ConditionOperator.Eq, [new BoolScalar(value)]);

    private static ClassificationRule Rule(
        string id,
        string step,
        ConditionNode? when,
        string? tier = null,
        bool stop = false,
        string? confidence = null,
        string? reason = null,
        string[]? transparency = null) =>
        new()
        {
            Id = id,
            Step = step,
            Level = "system",
            When = when,
            Tier = tier,
            Stop = stop,
            Confidence = confidence,
            Reason = reason ?? id,
            Transparency = transparency ?? [],
        };
}
