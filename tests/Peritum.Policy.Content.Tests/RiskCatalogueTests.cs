using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tests;

public class RiskCatalogueTests
{
    [Fact]
    public void Risk_catalogue_covers_every_category_inside_the_volume_target()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        Assert.InRange(pack.Risks.Count, 70, 90);
        Assert.Equal(pack.Risks.Count, pack.Risks.Select(risk => risk.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
            Schema.RiskCategories.OrderBy(category => category, StringComparer.Ordinal),
            pack.Risks.Select(risk => risk.Category).Distinct().OrderBy(category => category, StringComparer.Ordinal));
        Assert.Contains(pack.Risks, risk => risk.Level == "org");
        Assert.Contains(pack.Risks, risk => risk.Level == "system");

        var prohibited = pack.Risks.Single(risk => risk.Id == Schema.ProhibitedPracticeRiskId);
        Assert.Equal("legal", prohibited.Category);
        Assert.Equal("system", prohibited.Level);
        Assert.Equal(5, prohibited.Base!.Likelihood);
        Assert.Equal(5, prohibited.Base.Impact);

        Assert.NotNull(pack.Scales);
        Assert.Equal([1, 2, 3, 4, 5], pack.Scales!.Likelihood.Select(level => level.Score).OrderBy(score => score).ToArray());
        Assert.Equal([1, 2, 3, 4, 5], pack.Scales.Impact.Select(level => level.Score).OrderBy(score => score).ToArray());

        foreach (var risk in pack.Risks)
        {
            Assert.Equal(Schema.Draft, risk.Status);
            Assert.NotEmpty(risk.Sources);
            Assert.InRange(risk.Mitigations.Count, 3, 5);
            Assert.Equal(risk.Mitigations.Count, risk.Mitigations.Select(item => item.Control).Distinct(StringComparer.Ordinal).Count());
            Assert.NotEmpty(risk.Frameworks);
            Assert.False(string.IsNullOrWhiteSpace(risk.OwnerRole));
            Assert.False(string.IsNullOrWhiteSpace(risk.Description));
            Assert.Equal($"risks/{risk.Category}.yaml", risk.SourceFile.Replace('\\', '/'));
        }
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
