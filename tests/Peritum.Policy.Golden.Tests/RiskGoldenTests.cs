using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Risk;

namespace Peritum.Policy.Golden.Tests;

public class RiskGoldenTests
{
    [Fact]
    public void Testbed_matches_the_bold_risk_findings()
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
        var facts = DerivedFactEngine.Apply(company, pack.DerivedFactRules, []);
        var run = RiskEngine.Evaluate(company, pack.Risks, facts, classification);
        var again = RiskEngine.Evaluate(company, pack.Risks, facts, classification);
        Assert.Equal(Signature(run), Signature(again));

        Assert.Equal("low", run.Appetite);
        Assert.Equal(5, run.AppetiteThreshold);

        var legal = run.Register.Single(row => row.RiskId == Schema.ProhibitedPracticeRiskId);
        Assert.Equal("mood-monitor", legal.SystemId);
        Assert.True(legal.ProhibitedOverride);
        Assert.Equal(5, legal.InherentLikelihood);
        Assert.Equal(5, legal.InherentImpact);
        Assert.Equal(25, legal.InherentScore);
        Assert.Equal(RiskEngine.BandCritical, legal.InherentBand);
        Assert.Equal(5, legal.ResidualLikelihood);
        Assert.Equal(5, legal.ResidualImpact);
        Assert.Equal(25, legal.ResidualScore);
        Assert.Equal(RiskEngine.BandCritical, legal.ResidualBand);
        Assert.Equal(25, legal.EffectiveScore);
        Assert.All(legal.Mitigations, item => Assert.Equal(0m, item.Credit));
        Assert.Equal(RiskEngine.CeaseRedesign, legal.ProposedTreatment);
        Assert.True(legal.AboveAppetite);
        Assert.Equal(30, legal.RoadmapDays);
        Assert.Contains(run.Trace, entry =>
            entry.Step == "risk" &&
            entry.Subject == "mood-monitor" &&
            entry.RuleId == Schema.ProhibitedPracticeRiskId &&
            entry.Result == "5x5=25" &&
            entry.FactsUsed.Contains("system.emotion_recognition"));

        Assert.Contains(run.Register, row => row.SystemId == "hire-rank" && row.Category == "fairness");
        var fairness = run.Register.Single(row => row.RiskId == "RSK-FAIR-01");
        Assert.Equal("hire-rank", fairness.SystemId);
        Assert.Equal(1, fairness.ResidualLikelihood);
        Assert.Equal(4, fairness.ResidualImpact);
        Assert.Equal(4, fairness.ResidualScore);
        Assert.Equal(RiskEngine.BandLow, fairness.ResidualBand);
        Assert.Equal(3, fairness.EffectiveLikelihood);
        Assert.Equal(4, fairness.EffectiveImpact);
        Assert.Equal(12, fairness.EffectiveScore);
        Assert.Equal(RiskEngine.BandHigh, fairness.EffectiveBand);
        Assert.True(fairness.Disagreement);
        Assert.Equal(RiskEngine.Mitigate, fairness.ProposedTreatment);
        Assert.Contains(run.Disagreements, row => row.RiskId == "RSK-FAIR-01" && row.SystemId == "hire-rank");
        Assert.Contains(run.Trace, entry =>
            entry.Step == "risk_override" &&
            entry.Subject == "RSK-FAIR-01+hire-rank" &&
            entry.Result == "4→12" &&
            entry.FactsUsed.Count == 1);

        var added = run.Register.Single(row => row.RiskId == "RSK-SAF-01");
        Assert.Equal("code-assist", added.SystemId);
        Assert.True(added.ReviewerAdded);
        Assert.Null(added.ResidualScore);
        Assert.Null(added.InherentScore);
        Assert.Equal(4, added.EffectiveScore);
        Assert.Contains(run.TriggerGaps, row => row.RiskId == "RSK-SAF-01" && row.SystemId == "code-assist");
        Assert.DoesNotContain(run.Disagreements, row => row.RiskId == "RSK-SAF-01");

        Assert.All(run.Register.Where(row => row.AboveAppetite), row =>
        {
            Assert.False(string.IsNullOrWhiteSpace(row.ProposedTreatment));
            Assert.NotNull(row.RoadmapDays);
        });
        Assert.All(run.Register.Where(row => row.ResidualScore is >= 5), row =>
            Assert.False(string.IsNullOrWhiteSpace(row.ProposedTreatment)));
        Assert.All(run.Treatment, row => Assert.True(row.EffectiveScore >= 5));
        Assert.Equal(25, run.InherentHeat.Count);
        Assert.True(run.InherentHeat.Single(cell => cell.Likelihood == 5 && cell.Impact == 5).Count >= 1);
    }

    private static string Signature(RiskRun run) =>
        string.Join(
            "\n",
            run.Register.Select(row =>
                string.Join(
                    "|",
                    row.RiskId,
                    row.SystemId,
                    row.ResidualScore?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "",
                    row.EffectiveScore?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "",
                    row.Disagreement ? "1" : "0",
                    row.ProposedTreatment ?? "",
                    row.ReviewerAdded ? "1" : "0")));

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
