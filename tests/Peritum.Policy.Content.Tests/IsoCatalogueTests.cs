using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Content.Tests;

public class IsoCatalogueTests
{
    [Fact]
    public void Proprietary_iso_catalogues_match_the_content_guide_counts()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        var bundles = pack.Frameworks.ToDictionary(bundle => bundle.Framework.Id, StringComparer.Ordinal);
        Assert.Contains("iso23894", bundles.Keys);
        Assert.Contains("iso27001", bundles.Keys);
        Assert.Contains("iso42001", bundles.Keys);

        AssertStandard(bundles["iso42001"], "2023", Annex42001(), Clauses42001(), complete: true);
        AssertStandard(bundles["iso23894"], "2023", [], ["4", "5", "6"], complete: true);
        AssertStandard(bundles["iso27001"], "2022", Annex27001(), Clauses27001(), complete: true);
        Assert.Equal(38, Annex42001().Length);
        Assert.Equal(93, Annex27001().Length);
    }

    private static void AssertStandard(
        FrameworkBundle bundle,
        string version,
        IReadOnlyCollection<string> annexRefs,
        IReadOnlyCollection<string> clauseNumbers,
        bool complete)
    {
        var framework = bundle.Framework;
        Assert.Equal("standard", framework.Type);
        Assert.Equal("proprietary", framework.Licence);
        Assert.Equal(version, framework.Version);
        Assert.Equal(complete, framework.Complete);
        Assert.Null(framework.ExpectedCount);

        var annex = new List<string>();
        var clauses = new List<string>();
        foreach (var requirement in bundle.Requirements)
        {
            Assert.Equal(Schema.Draft, requirement.Status);
            Assert.True(string.IsNullOrEmpty(requirement.Text), requirement.Id);
            Assert.InRange(TemplateVariables.CountWords(requirement.Summary), 1, 25);
            Assert.Contains(requirement.Sources, source =>
                source.Type == "official" && !string.IsNullOrWhiteSpace(source.Cite));

            var split = requirement.Id.IndexOf(':');
            Assert.True(split > 0, requirement.Id);
            var local = requirement.Id[(split + 1)..];
            if (local.StartsWith("cl-", StringComparison.Ordinal))
            {
                var number = local[3..];
                clauses.Add(number);
                Assert.Equal("Clause " + number, requirement.Ref);
            }
            else
            {
                Assert.StartsWith("A.", local, StringComparison.Ordinal);
                Assert.Equal(local, requirement.Ref);
                annex.Add(local);
            }
        }

        Assert.Equal(Order(annexRefs), Order(annex));
        Assert.Equal(Order(clauseNumbers), Order(clauses));
    }

    private static string[] Order(IEnumerable<string> values) =>
        values.OrderBy(value => value, StringComparer.Ordinal).ToArray();

    private static string[] Annex42001() =>
    [
        "A.2.2", "A.2.3", "A.2.4",
        "A.3.2", "A.3.3",
        "A.4.2", "A.4.3", "A.4.4", "A.4.5", "A.4.6",
        "A.5.2", "A.5.3", "A.5.4", "A.5.5",
        "A.6.1.2", "A.6.1.3",
        "A.6.2.2", "A.6.2.3", "A.6.2.4", "A.6.2.5", "A.6.2.6", "A.6.2.7", "A.6.2.8",
        "A.7.2", "A.7.3", "A.7.4", "A.7.5", "A.7.6",
        "A.8.2", "A.8.3", "A.8.4", "A.8.5",
        "A.9.2", "A.9.3", "A.9.4",
        "A.10.2", "A.10.3", "A.10.4",
    ];

    private static string[] Clauses42001() =>
    [
        "4.1", "4.2", "4.3", "4.4",
        "5.1", "5.2", "5.3",
        "6.1.1", "6.1.2", "6.1.3", "6.1.4", "6.2", "6.3",
        "7.1", "7.2", "7.3", "7.4", "7.5.1", "7.5.2", "7.5.3",
        "8.1", "8.2", "8.3", "8.4",
        "9.1", "9.2.1", "9.2.2", "9.3.1", "9.3.2", "9.3.3",
        "10.1", "10.2",
    ];

    private static string[] Annex27001() =>
        Theme(5, 37).Concat(Theme(6, 8)).Concat(Theme(7, 14)).Concat(Theme(8, 34)).ToArray();

    private static IEnumerable<string> Theme(int theme, int count) =>
        Enumerable.Range(1, count).Select(number => $"A.{theme.ToString(System.Globalization.CultureInfo.InvariantCulture)}.{number.ToString(System.Globalization.CultureInfo.InvariantCulture)}");

    private static string[] Clauses27001() =>
    [
        "4.1", "4.2", "4.3", "4.4",
        "5.1", "5.2", "5.3",
        "6.1.1", "6.1.2", "6.1.3", "6.2", "6.3",
        "7.1", "7.2", "7.3", "7.4", "7.5.1", "7.5.2", "7.5.3",
        "8.1",
        "9.1", "9.2.1", "9.2.2", "9.3.1", "9.3.2", "9.3.3",
        "10.1", "10.2",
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
