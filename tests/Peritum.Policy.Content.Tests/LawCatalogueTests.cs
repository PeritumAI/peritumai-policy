using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tests;

public class LawCatalogueTests
{
    [Fact]
    public void M4b_law_catalogues_match_the_content_guide()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        var bundles = pack.Frameworks.ToDictionary(bundle => bundle.Framework.Id, StringComparer.Ordinal);
        AssertLaw(bundles["gdpr"], "2016/679", GdprIds());
        AssertLaw(bundles["nis2"], "2022/2555", Nis2Ids());
        AssertLaw(bundles["dora"], "2022/2554", DoraIds());
        AssertLaw(bundles["co-aia"], "SB 26-189", ColoradoIds());
        AssertLaw(bundles["nyc-ll144"], "2021/144", NycIds());
        AssertLaw(bundles["ccpa"], "Civ. Code 1798.100", CcpaIds());

        var gdpr = bundles["gdpr"];
        Assert.Contains("72 hours", Text(gdpr, "gdpr:art-33-1"), StringComparison.Ordinal);
        Assert.Contains("fewer than 250 persons", Text(gdpr, "gdpr:art-30-5"), StringComparison.Ordinal);
        Assert.Contains("one month", Text(gdpr, "gdpr:art-14-3"), StringComparison.Ordinal);
        AssertVerified(gdpr, "gdpr:art-22-1");
        AssertVerified(gdpr, "gdpr:art-30-5");
        AssertVerified(gdpr, "gdpr:art-33-1");
        Assert.Equal("2018-05-25", SingleTimeline(gdpr, "gdpr_application").AppliesFrom);

        var nis2 = bundles["nis2"];
        Assert.Contains("24 hours", Text(nis2, "nis2:art-23-4"), StringComparison.Ordinal);
        Assert.Contains("72 hours", Text(nis2, "nis2:art-23-4"), StringComparison.Ordinal);
        Assert.Contains("one month", Text(nis2, "nis2:art-23-4"), StringComparison.Ordinal);
        Assert.Contains("Recommendation 2003/361/EC", Text(nis2, "nis2:art-2-1"), StringComparison.Ordinal);
        AssertVerified(nis2, "nis2:art-2-1");
        AssertVerified(nis2, "nis2:art-23-4");
        AssertVerified(nis2, "nis2:annex-i");
        AssertVerified(nis2, "nis2:annex-ii");
        Assert.Equal("2024-10-18", SingleTimeline(nis2, "nis2_application").AppliesFrom);

        var dora = bundles["dora"];
        Assert.All(dora.Requirements, item => AssertVerified(dora, item.Id));
        Assert.Contains("initial notification", Text(dora, "dora:art-19"), StringComparison.Ordinal);
        Assert.DoesNotContain("4 hours", Text(dora, "dora:art-19"), StringComparison.Ordinal);
        Assert.Contains("at least every 3 years", Text(dora, "dora:art-26"), StringComparison.Ordinal); // official wording uses digits
        Assert.Equal("2025-01-17", SingleTimeline(dora, "dora_application").AppliesFrom);

        var colorado = bundles["co-aia"];
        Assert.All(colorado.Requirements, item => AssertVerified(colorado, item.Id));
        Assert.Contains("JANUARY 1, 2027", Text(colorado, "co-aia:crs-6-1-1702-1"), StringComparison.Ordinal);
        Assert.Contains("THREE YEARS", Text(colorado, "co-aia:crs-6-1-1703"), StringComparison.Ordinal);
        Assert.Contains("MEANINGFUL HUMAN REVIEW", Text(colorado, "co-aia:crs-6-1-1705-1"), StringComparison.Ordinal);
        Assert.Equal(["provider"], Roles(colorado, "co-aia:crs-6-1-1702-1"));
        Assert.Equal(["deployer"], Roles(colorado, "co-aia:crs-6-1-1703"));
        var coloradoDate = SingleTimeline(colorado, "co_aia");
        Assert.Equal("2027-01-01", coloradoDate.AppliesFrom);
        Assert.Contains("30 June 2026", coloradoDate.VerifyNote, StringComparison.Ordinal);
        Assert.Contains("not decided", coloradoDate.VerifyNote, StringComparison.Ordinal);

        var nyc = bundles["nyc-ll144"];
        Assert.Contains("one year", Text(nyc, "nyc-ll144:bias-audit"), StringComparison.Ordinal);
        Assert.Contains("ten business days", Text(nyc, "nyc-ll144:notice-use"), StringComparison.Ordinal);
        Assert.Contains("10 business days", Text(nyc, "nyc-ll144:notice-qualifications"), StringComparison.Ordinal);
        Assert.Contains("30 days", Text(nyc, "nyc-ll144:notice-data"), StringComparison.Ordinal);
        Assert.Contains("more than one year", Text(nyc, "nyc-ll144:rcny-5-301"), StringComparison.Ordinal);
        Assert.Contains("impact ratios", Text(nyc, "nyc-ll144:rcny-published-results"), StringComparison.Ordinal);
        Assert.Contains("selection or scoring rates", Text(nyc, "nyc-ll144:rcny-published-results"), StringComparison.Ordinal);
        Assert.Contains("U.S. mail", Text(nyc, "nyc-ll144:rcny-5-304"), StringComparison.Ordinal);
        Assert.Contains("written policy", Text(nyc, "nyc-ll144:rcny-5-304"), StringComparison.Ordinal);
        Assert.Equal(["deployer"], Roles(nyc, "nyc-ll144:bias-audit"));
        AssertVerified(nyc, "nyc-ll144:bias-audit");
        AssertVerified(nyc, "nyc-ll144:notice-use");
        Assert.Equal("2023-01-01", SingleTimeline(nyc, "nyc_ll144").AppliesFrom);

        var ccpa = bundles["ccpa"];
        // The statute prints $25,000,000; the CPI-adjusted figure is a separate CPPA notice, so it sits in the summary and verify note.
        Assert.Contains("$26,625,000", ccpa.Requirements.Single(item => item.Id == "ccpa:civ-1798-140-d-1-a").Summary, StringComparison.Ordinal);
        Assert.Contains("$25,000,000", Text(ccpa, "ccpa:civ-1798-140-d-1-a"), StringComparison.Ordinal);
        Assert.Contains("100,000", Text(ccpa, "ccpa:civ-1798-140-d-1-b"), StringComparison.Ordinal);
        Assert.Contains("50 percent", Text(ccpa, "ccpa:civ-1798-140-d-1-c"), StringComparison.Ordinal);
        // The quote is the first subdivision of § 7155; the 2027 deadline for existing processing is in subsection (b).
        Assert.Contains("December 31, 2027", pack.Sources.Single(item => item.Folder == "ccpa").Find("ccr-7155-b")!.Text, StringComparison.Ordinal);
        Assert.Contains("45 calendar days", Text(ccpa, "ccpa:ccr-7155"), StringComparison.Ordinal);
        Assert.Contains("April 1, 2028", Text(ccpa, "ccpa:ccr-7157"), StringComparison.Ordinal);
        AssertVerified(ccpa, "ccpa:civ-1798-140-d-1-a");
        AssertVerified(ccpa, "ccpa:civ-1798-140-d-1-b");
        AssertVerified(ccpa, "ccpa:civ-1798-140-d-1-c");
        AssertVerified(ccpa, "ccpa:ccr-7155");
        AssertVerified(ccpa, "ccpa:ccr-7120");
        Assert.Equal("2025-01-01", SingleTimeline(ccpa, "ccpa_revenue_threshold").AppliesFrom);
        Assert.Equal("2026-01-01", SingleTimeline(ccpa, "ccpa_admt_regulations").AppliesFrom);
        Assert.Equal("2023-01-01", SingleTimeline(ccpa, "ccpa_cpra").AppliesFrom);
    }

    private static void AssertLaw(FrameworkBundle bundle, string version, IReadOnlyCollection<string> requiredIds)
    {
        var framework = bundle.Framework;
        Assert.Equal("law", framework.Type);
        Assert.Equal("public", framework.Licence);
        Assert.Equal(version, framework.Version);
        Assert.True(framework.Complete);
        Assert.Null(framework.ExpectedCount);
        Assert.NotEmpty(bundle.Timeline);

        var ids = bundle.Requirements.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in requiredIds)
            Assert.Contains(id, ids);

        foreach (var requirement in bundle.Requirements)
        {
            Assert.Equal(Schema.Draft, requirement.Status);
            Assert.False(string.IsNullOrWhiteSpace(requirement.Title));
            Assert.False(string.IsNullOrWhiteSpace(requirement.Ref));
            Assert.False(string.IsNullOrWhiteSpace(requirement.Summary));
            Assert.Contains(requirement.Sources, source =>
                source.Type == "official" && !string.IsNullOrWhiteSpace(source.Cite));
            if (string.IsNullOrWhiteSpace(requirement.Text))
            {
                // A requirement without a quote must say why: never drafted, or removed because the official text could not be checked.
                var note = requirement.VerifyNote ?? "";
                Assert.True(note.Contains("No quote is stored yet", StringComparison.Ordinal) || note.StartsWith("Quote removed", StringComparison.Ordinal), requirement.Id);
                Assert.True(requirement.Verify);
            }

            Assert.False(string.IsNullOrWhiteSpace(requirement.TimelineGroup));
        }

        foreach (var entry in bundle.Timeline)
        {
            Assert.True(entry.Verify, entry.Id);
            Assert.False(string.IsNullOrWhiteSpace(entry.VerifyNote));
        }
    }

    private static void AssertVerified(FrameworkBundle bundle, string id)
    {
        var requirement = bundle.Requirements.Single(item => item.Id == id);
        Assert.True(requirement.Verify, id);
        Assert.False(string.IsNullOrWhiteSpace(requirement.VerifyNote));
    }

    private static string Text(FrameworkBundle bundle, string id) =>
        bundle.Requirements.Single(item => item.Id == id).Text ?? "";

    private static TimelineEntry SingleTimeline(FrameworkBundle bundle, string id) =>
        bundle.Timeline.Single(item => item.Id == id);

    private static string[] Roles(FrameworkBundle bundle, string id) =>
        bundle.Requirements.Single(item => item.Id == id).AppliesTo!.Roles.ToArray();

    private static string[] GdprIds() =>
    [
        "gdpr:art-5-1-a", "gdpr:art-5-1-b", "gdpr:art-5-1-c", "gdpr:art-5-1-d", "gdpr:art-5-1-e", "gdpr:art-5-1-f", "gdpr:art-5-2",
        "gdpr:art-6-1",
        "gdpr:art-9-1", "gdpr:art-9-2",
        "gdpr:art-13-1", "gdpr:art-13-2",
        "gdpr:art-14-1", "gdpr:art-14-2", "gdpr:art-14-3",
        "gdpr:art-15-1", "gdpr:art-15-3",
        "gdpr:art-22-1", "gdpr:art-22-2", "gdpr:art-22-3",
        "gdpr:art-24-1",
        "gdpr:art-25-1", "gdpr:art-25-2",
        "gdpr:art-28-1", "gdpr:art-28-3",
        "gdpr:art-30-1", "gdpr:art-30-2", "gdpr:art-30-5",
        "gdpr:art-32-1",
        "gdpr:art-33-1", "gdpr:art-33-2",
        "gdpr:art-34-1",
        "gdpr:art-35-1", "gdpr:art-35-3",
        "gdpr:art-36-1",
        "gdpr:art-37-1",
    ];

    private static string[] Nis2Ids() =>
    [
        "nis2:art-2-1", "nis2:art-2-2", "nis2:art-3-1", "nis2:art-3-2", "nis2:annex-i", "nis2:annex-ii",
        "nis2:art-20-1", "nis2:art-20-2", "nis2:art-21-1",
        "nis2:art-21-2-a", "nis2:art-21-2-b", "nis2:art-21-2-c", "nis2:art-21-2-d", "nis2:art-21-2-e",
        "nis2:art-21-2-f", "nis2:art-21-2-g", "nis2:art-21-2-h", "nis2:art-21-2-i", "nis2:art-21-2-j",
        "nis2:art-23-1", "nis2:art-23-3", "nis2:art-23-4",
    ];

    private static string[] DoraIds() =>
    [
        "dora:art-5", "dora:art-6", "dora:art-7", "dora:art-8", "dora:art-9", "dora:art-10",
        "dora:art-11", "dora:art-12", "dora:art-13", "dora:art-14", "dora:art-16",
        "dora:art-17", "dora:art-18", "dora:art-19",
        "dora:art-24", "dora:art-25", "dora:art-26", "dora:art-28", "dora:art-30",
    ];

    private static string[] ColoradoIds() =>
    [
        "co-aia:crs-6-1-1702-1", "co-aia:crs-6-1-1702-2", "co-aia:crs-6-1-1702-4",
        "co-aia:crs-6-1-1703",
        "co-aia:crs-6-1-1704-1", "co-aia:crs-6-1-1704-2", "co-aia:crs-6-1-1704-3", "co-aia:crs-6-1-1704-8",
        "co-aia:crs-6-1-1705-1",
        "co-aia:crs-6-1-1708-1-b", "co-aia:crs-6-1-1708-3-c", "co-aia:crs-6-1-1708-3-d",
    ];

    private static string[] NycIds() =>
    [
        "nyc-ll144:bias-audit-definition", "nyc-ll144:aedt-definition",
        "nyc-ll144:bias-audit", "nyc-ll144:publication",
        "nyc-ll144:notice-use", "nyc-ll144:notice-qualifications", "nyc-ll144:notice-data",
        "nyc-ll144:rcny-5-301", "nyc-ll144:rcny-published-results", "nyc-ll144:rcny-5-304",
    ];

    private static string[] CcpaIds() =>
    [
        "ccpa:civ-1798-140-d-1", "ccpa:civ-1798-140-d-1-a", "ccpa:civ-1798-140-d-1-b", "ccpa:civ-1798-140-d-1-c",
        "ccpa:ccr-7150", "ccpa:ccr-7155", "ccpa:ccr-7157",
        "ccpa:ccr-7010-c", "ccpa:ccr-7200", "ccpa:ccr-7220", "ccpa:ccr-7010-d", "ccpa:ccr-7222",
        "ccpa:ccr-7120",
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
