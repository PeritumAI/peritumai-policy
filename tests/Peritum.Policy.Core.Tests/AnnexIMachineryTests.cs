using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Tests;

public class AnnexIMachineryTests
{
    private const string MachineryReason =
        "AI in machinery: since the Digital Omnibus on AI (Regulation (EU) 2026/1744), machinery is in Annex I Section B, so the AI Act's high-risk requirements likely do not apply to it directly (Art. 2(2)). The Machinery Regulation (EU) 2023/1230 has its own rules for AI safety functions. Check.";

    [Fact]
    public void Machinery_is_not_high_from_annex_i_and_a_medical_device_still_is()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        var rule = pack.ClassificationRules.Single(item => item.Id == "euaia-annex-i-machinery");
        Assert.True(string.IsNullOrEmpty(rule.Tier));
        Assert.Equal("needs_review", rule.Confidence);
        Assert.Equal(MachineryReason, rule.Reason);
        Assert.True(rule.Verify);
        Assert.Contains("Art. 2(2)", rule.VerifyNote, StringComparison.Ordinal);
        Assert.Contains("Annex I Section B", rule.VerifyNote, StringComparison.Ordinal);

        var company = new Company
        {
            Id = "co",
            Name = "Co",
            Profile = new CompanyProfile(),
            AiSystems =
            [
                System("machine", "machinery"),
                System("device", "medical_device"),
            ],
        };

        var run = EuAiActClassifier.Classify(company, pack.DerivedFactRules, pack.ClassificationRules);

        var machine = run.System("machine");
        Assert.NotEqual("high", machine.Tier);
        Assert.Equal("needs_review", machine.Confidence);
        Assert.Contains(MachineryReason, machine.Reasons);
        var machineStep = run.Trace.Single(entry => entry.Subject == "machine" && entry.RuleId == "euaia-annex-i-machinery");
        Assert.Equal("matched", machineStep.Result);
        Assert.Contains("system.annex_i_product", machineStep.FactsUsed);
        Assert.Contains(run.Trace, entry =>
            entry.Subject == "machine" &&
            entry.RuleId == "euaia-annex-i-high" &&
            entry.Result == "not_matched");

        var device = run.System("device");
        Assert.Equal("high", device.Tier);
        Assert.Equal("determined", device.Confidence);
        var deviceStep = run.Trace.Single(entry => entry.Subject == "device" && entry.RuleId == "euaia-annex-i-high");
        Assert.Equal("matched", deviceStep.Result);
        Assert.Contains("system.annex_i_product", deviceStep.FactsUsed);
        Assert.Contains("system.third_party_conformity", deviceStep.FactsUsed);
        Assert.Contains("system.safety_component", deviceStep.FactsUsed);
        Assert.DoesNotContain(device.Reasons, reason => reason.Contains("machinery", StringComparison.OrdinalIgnoreCase));
    }

    private static AiSystem System(string id, string product) => new()
    {
        Id = id,
        Name = id,
        PlacedOnMarketIn = ["EU"],
        AnnexIProduct = product,
        ThirdPartyConformity = true,
        SafetyComponent = true,
    };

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
