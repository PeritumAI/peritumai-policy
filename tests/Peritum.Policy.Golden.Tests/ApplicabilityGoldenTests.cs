using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Applicability;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Golden.Tests;

public class ApplicabilityGoldenTests
{
    private static readonly DateOnly AsOf = new(2026, 10, 1);

    [Fact]
    public void Testbed_matches_the_bold_applicability_and_requirement_findings()
    {
        var content = RepoContent();
        var (pack, loadErrors) = ContentLoader.Load(content);
        Assert.Empty(loadErrors);

        var parseErrors = new List<ValidationError>();
        var company = CompanyParser.Parse(
            File.ReadAllText(Path.Combine(Directory.GetParent(content)!.FullName, "companies", "c00-testbed.yaml")),
            "companies/c00-testbed.yaml",
            parseErrors);
        Assert.Empty(parseErrors);

        var classification = EuAiActClassifier.Classify(company, pack.DerivedFactRules, pack.ClassificationRules);
        var run = Evaluate(company, pack, classification);
        var again = Evaluate(company, pack, classification);

        Assert.Equal(Results(run), Results(again));
        Assert.Equal(Selections(run), Selections(again));

        var frameworks = pack.Vocab.Sets["frameworks"];
        Assert.Equal(frameworks.OrderBy(id => id, StringComparer.Ordinal).ToArray(), run.Frameworks.Select(item => item.FrameworkId).ToArray());

        Assert.Equal("mandatory", Result(run, "euaia").Result);
        Assert.False(string.IsNullOrWhiteSpace(Result(run, "euaia").Reason));
        Assert.Contains(run.Trace, entry =>
            entry.Step == "applicability" &&
            entry.Subject == "euaia" &&
            entry.RuleId == Result(run, "euaia").RuleId &&
            entry.Result == "mandatory" &&
            entry.FactsUsed.Count > 0);

        Assert.Equal("mandatory", Result(run, "gdpr").Result);
        Assert.False(string.IsNullOrWhiteSpace(Result(run, "gdpr").Reason));
        Assert.Equal("not_applicable", Result(run, "dora").Result);
        Assert.Equal("dora-not-financial", Result(run, "dora").RuleId);
        Assert.Contains("financial entity", Result(run, "dora").Reason, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("voluntary", Result(run, "iso27001").Result);
        Assert.Equal("voluntary", Result(run, "iso42001").Result);
        Assert.Equal("voluntary", Result(run, "nist-ai-rmf").Result);
        Assert.Equal("Chosen: listed in the company's voluntary frameworks.", Result(run, "iso27001").Reason);
        Assert.DoesNotContain("profile.", Result(run, "iso27001").Reason, StringComparison.Ordinal);
        Assert.Contains("org.voluntary_frameworks", Result(run, "iso27001").FactsUsed);
        Assert.Equal("not_applicable", Result(run, "soc2").Result);
        Assert.Equal("not selected", Result(run, "soc2").Reason);
        Assert.Equal("not_applicable", Result(run, "co-aia").Result);
        Assert.Equal("not_applicable", Result(run, "nyc-ll144").Result);

        Assert.False(string.IsNullOrWhiteSpace(Result(run, "ccpa").Reason));
        Assert.Equal("ccpa-consumer-threshold", Result(run, "ccpa").RuleId);
        Assert.Contains("org.data.consumer_records_count", Result(run, "ccpa").FactsUsed);
        var ccpaRule = pack.Applicability.SelectMany(set => set.Rules).Single(rule => rule.Id == "ccpa-consumer-threshold");
        Assert.True(ccpaRule.Verify);

        Assert.False(string.IsNullOrWhiteSpace(Result(run, "nis2").Reason));
        // retail_ecommerce (own shop, not a marketplace) is not an NIS2 sector, so NIS2 does not apply.
        Assert.Equal("not_applicable", Result(run, "nis2").Result);
        Assert.Equal("nis2-not-applicable", Result(run, "nis2").RuleId);

        foreach (var framework in run.Frameworks.Where(item => item.Result == "not_applicable"))
            Assert.DoesNotContain(run.Requirements, item => item.FrameworkId == framework.FrameworkId);

        Assert.Equal("not_applicable", Result(run, "nist-ai-600-1").Result);
        Assert.Equal("not selected", Result(run, "nist-ai-600-1").Reason);
        Assert.Equal("not selected", Result(run, "nist-csf-2").Reason);
        Assert.Equal("not selected", Result(run, "iso23894").Reason);
        Assert.Equal("not selected", Result(run, "oecd-ai").Reason);

        var euaia = pack.Frameworks.Single(bundle => bundle.Framework.Id == "euaia");
        foreach (var id in ProviderArticles.Append("euaia:art-26"))
        {
            var selected = run.Requirements.Single(item => item.RequirementId == id && item.SystemId == "hire-rank");
            var requirement = euaia.Requirements.Single(item => item.Id == id);
            Assert.Equal(ExpectedTemporal(euaia, requirement, AsOf), selected.Temporal);
            Assert.Contains(run.Trace, entry =>
                entry.Step == "requirement" &&
                entry.Subject == "hire-rank" &&
                entry.RuleId == id &&
                entry.Result == selected.Temporal);
        }

        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-27");
        Assert.Contains(run.Requirements, item => item.RequirementId == "euaia:art-5-1-f" && item.SystemId == "mood-monitor");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-5-1-a");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-5-omnibus");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId is "euaia:art-51" or "euaia:art-53" or "euaia:art-54" or "euaia:art-55");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-50-1");
        Assert.Contains(run.Requirements, item => item.RequirementId == "euaia:art-50-3" && item.SystemId == "mood-monitor");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-50-4");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-6-1");
        Assert.Contains(run.Requirements, item => item.RequirementId == "euaia:art-6-4" && item.SystemId == "cv-parser");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-6-4" && item.SystemId == "hire-rank");
        Assert.DoesNotContain(run.Requirements, item => item.RequirementId == "euaia:art-6-3" && item.SystemId == "hire-rank");
        Assert.Contains(run.Trace, entry =>
            entry.Step == "requirement" &&
            entry.Subject == "hire-rank" &&
            entry.RuleId == "euaia:art-27" &&
            entry.Result == "not_selected" &&
            entry.FactsUsed.Contains("org.public_body") &&
            entry.FactsUsed.Contains("org.provides_public_service") &&
            entry.FactsUsed.Contains("system.annex_iii"));

        foreach (var selected in run.Requirements.Where(item => item.FrameworkId == "euaia"))
        {
            var requirement = euaia.Requirements.Single(item => item.Id == selected.RequirementId);
            Assert.Equal(ExpectedTemporal(euaia, requirement, AsOf), selected.Temporal);
        }

        foreach (var frameworkId in new[] { "gdpr", "ccpa", "iso27001", "iso42001", "nist-ai-rmf" })
            AssertOrganisationalCatalogue(pack, run, frameworkId);
    }

    private static void AssertOrganisationalCatalogue(ContentPack pack, ApplicabilityRun run, string frameworkId)
    {
        var bundle = pack.Frameworks.Single(item => item.Framework.Id == frameworkId);
        var expected = bundle.Requirements
            .Where(requirement => ExpectedTemporal(bundle, requirement, AsOf) != "not_selected")
            .Select(requirement => requirement.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        var actual = run.Requirements
            .Where(item => item.FrameworkId == frameworkId)
            .Select(item => item.RequirementId)
            .ToArray();
        Assert.Equal(expected, actual);
        Assert.All(run.Requirements.Where(item => item.FrameworkId == frameworkId), item => Assert.Equal("", item.SystemId));
    }

    private static ApplicabilityRun Evaluate(Company company, ContentPack pack, ClassificationRun classification) =>
        ApplicabilityEngine.Evaluate(
            company,
            pack.DerivedFactRules,
            pack.Applicability,
            classification,
            pack.Frameworks,
            AsOf);

    private static string[] Results(ApplicabilityRun run) =>
        run.Frameworks.Select(item => item.FrameworkId + "=" + item.Result + "|" + item.RuleId).ToArray();

    private static string[] Selections(ApplicabilityRun run) =>
        run.Requirements.Select(item => item.RequirementId + "|" + item.SystemId + "|" + item.Temporal).ToArray();

    private static FrameworkApplicability Result(ApplicabilityRun run, string id) =>
        run.Frameworks.Single(item => item.FrameworkId == id);

    private static string ExpectedTemporal(FrameworkBundle bundle, Requirement requirement, DateOnly asOf)
    {
        if (string.IsNullOrEmpty(requirement.TimelineGroup))
            return "in_force";

        var entry = bundle.Timeline.Single(item => item.Id == requirement.TimelineGroup);
        Assert.True(IsoDate.TryParse(entry.AppliesFrom, out var from), entry.Id);
        if (asOf < from)
            return "upcoming";
        if (!string.IsNullOrEmpty(entry.AppliesUntil) &&
            IsoDate.TryParse(entry.AppliesUntil, out var until) &&
            asOf > until)
            return "not_selected";
        return "in_force";
    }

    private static readonly string[] ProviderArticles =
    [
        "euaia:art-9",
        "euaia:art-10",
        "euaia:art-11",
        "euaia:art-12",
        "euaia:art-13",
        "euaia:art-14",
        "euaia:art-15",
        "euaia:art-16",
        "euaia:art-17",
    ];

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
}
