using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Golden.Tests;

public class ClassificationGoldenTests
{
    [Fact]
    public void Testbed_matches_the_bold_classification_findings()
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

        var run = EuAiActClassifier.Classify(company, pack.DerivedFactRules, pack.ClassificationRules);

        var hire = run.System("hire-rank");
        Assert.Equal("high", hire.Tier);
        Assert.Equal("determined", hire.Confidence);
        Assert.Contains("provider", hire.Roles);
        Assert.Contains("deployer", hire.Roles);
        Assert.Equal(["employment_recruitment"], company.AiSystems.Single(system => system.Id == "hire-rank").AnnexIii);
        Assert.Contains(hire.Reasons, reason => reason.Contains("Annex III", StringComparison.Ordinal));
        Assert.Contains(hire.Reasons, reason => reason.Contains("profiling", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(hire.Reasons, reason => reason.Contains("6(3)", StringComparison.Ordinal));
        Assert.Contains(run.Trace, entry =>
            entry.Subject == "hire-rank" &&
            entry.RuleId == "euaia-annex-iii-profiling" &&
            entry.Result == "matched" &&
            entry.FactsUsed.Contains("system.profiling"));

        var parser = run.System("cv-parser");
        Assert.Equal("needs_review", parser.Confidence);
        Assert.Contains(parser.Reasons, reason => reason.Contains("derogation", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(parser.Reasons, reason => reason.Contains("documented", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(parser.Reasons, reason => reason.Contains("6(4)", StringComparison.Ordinal));

        var help = run.System("help-bot");
        Assert.Equal("limited", help.Tier);
        Assert.Equal(["deployer"], help.Roles);
        Assert.Contains("art-50-1", help.Transparency);
        Assert.Contains(help.Reasons, reason => reason.Contains("50(1)", StringComparison.Ordinal));

        var mood = run.System("mood-monitor");
        Assert.Equal("prohibited", mood.Tier);
        Assert.Equal("determined", mood.Confidence);
        Assert.Contains(mood.Reasons, reason => reason.Contains("5(1)(f)", StringComparison.Ordinal));

        var code = run.System("code-assist");
        Assert.Equal("minimal", code.Tier);
        Assert.Equal("determined", code.Confidence);
        Assert.Empty(code.Transparency);
        Assert.Empty(code.Gpai);

        Assert.True(run.AiLiteracyApplies);
        Assert.False(run.GpaiDuties);
        Assert.Equal(["cv-parser"], run.Systems.Where(system => system.Confidence == "needs_review").Select(system => system.SystemId).ToArray());

        var euaia = pack.Frameworks.Single(bundle => bundle.Framework.Id == "euaia");
        Assert.NotEmpty(euaia.Timeline);
        Assert.All(euaia.Timeline, entry => Assert.True(entry.Verify, entry.Id));
        Assert.Contains(euaia.Requirements, requirement => requirement.Id == "euaia:art-9");
        Assert.Contains(euaia.Requirements, requirement => requirement.Id == "euaia:art-26");
        Assert.Contains(euaia.Requirements, requirement => requirement.Id == "euaia:art-27");
        Assert.Contains(euaia.Requirements, requirement => requirement.Id == "euaia:art-4");
    }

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
