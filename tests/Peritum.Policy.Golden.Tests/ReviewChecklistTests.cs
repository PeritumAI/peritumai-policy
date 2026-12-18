using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Pipeline;
using Peritum.Policy.Core.Applicability;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Golden.Tests;

public class ReviewChecklistTests
{
    [Fact]
    public void Every_needs_review_result_is_on_the_checklist()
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
        var applicability = ApplicabilityEngine.Evaluate(
            company,
            pack.DerivedFactRules,
            pack.Applicability,
            classification,
            pack.Frameworks,
            new DateOnly(2026, 10, 1));
        var report = StudyPipeline.Run(pack, company, new DateOnly(2026, 10, 1)).Report;

        foreach (var system in classification.Systems.Where(item => item.Confidence == "needs_review"))
        {
            Assert.Contains(report.Review, item => item.Kind == "needs_review" && item.Subject == system.SystemId);
        }

        foreach (var framework in applicability.Frameworks.Where(item => item.Result == "needs_review"))
        {
            Assert.Contains(report.Review, item => item.Kind == "needs_review" && item.Subject == framework.FrameworkId);
        }

        var parser = Assert.Single(report.Review, item => item.Kind == "needs_review" && item.Subject == "cv-parser");
        Assert.Contains("6(4)", parser.Detail, StringComparison.Ordinal);
        Assert.Contains("documented", parser.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(report.Review, item => item.Kind == "needs_review" && item.Subject == "nis2");
        Assert.Contains(report.Review, item => item.Kind == "disagreement" && item.Subject == "RSK-FAIR-01+hire-rank");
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
