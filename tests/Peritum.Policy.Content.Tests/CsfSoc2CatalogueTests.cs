using System.Globalization;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Content.Tests;

public class CsfSoc2CatalogueTests
{
    [Fact]
    public void Nist_csf_2_has_all_106_subcategories()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        var csf = One(pack, "nist-csf-2");
        Assert.Equal("framework", csf.Framework.Type);
        Assert.Equal("public_domain", csf.Framework.Licence);
        Assert.Equal("2.0", csf.Framework.Version);
        Assert.True(csf.Framework.Complete);
        Assert.Equal(106, csf.Framework.ExpectedCount);
        Assert.Equal(106, CsfIds().Length);

        var ids = csf.Requirements.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Assert.Equal(CsfIds(), ids);
        Assert.All(csf.Requirements, item =>
        {
            Assert.Equal(Schema.Draft, item.Status);
            Assert.False(string.IsNullOrWhiteSpace(item.Text));
            Assert.Contains(item.Sources, source =>
                source.Type == "official" &&
                source.Cite.Contains("NIST CSWP 29", StringComparison.Ordinal));
            var local = item.Id["nist-csf-2:".Length..];
            Assert.Equal(local, item.Ref);
        });

        Assert.Equal(
            "The organizational mission is understood and informs cybersecurity risk management",
            TextOf(csf, "nist-csf-2:GV.OC-01"));
        Assert.Equal(
            "Critical objectives, capabilities, and services that external stakeholders depend on or expect from the organization are understood and communicated",
            TextOf(csf, "nist-csf-2:GV.OC-04"));
        Assert.Equal(
            "Threats, vulnerabilities, likelihoods, and impacts are used to understand inherent risk and inform risk response prioritization",
            TextOf(csf, "nist-csf-2:ID.RA-05"));
        Assert.Equal(
            "The confidentiality, integrity, and availability of data-in-use are protected",
            TextOf(csf, "nist-csf-2:PR.DS-10"));
        Assert.Equal(
            "Incidents are declared when adverse events meet the defined incident criteria",
            TextOf(csf, "nist-csf-2:DE.AE-08"));
        Assert.Equal(
            "Public updates on incident recovery are shared using approved methods and messaging",
            TextOf(csf, "nist-csf-2:RC.CO-04"));
    }

    [Fact]
    public void Soc2_catalogue_is_identifiers_and_original_summaries_only()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        var soc = One(pack, "soc2");
        Assert.Equal("criteria", soc.Framework.Type);
        Assert.Equal("proprietary", soc.Framework.Licence);
        Assert.Equal("2017", soc.Framework.Version);
        Assert.True(soc.Framework.Complete);
        Assert.Null(soc.Framework.ExpectedCount);
        Assert.Equal(61, Soc2Ids().Length);

        var ids = soc.Requirements.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Assert.Equal(Soc2Ids(), ids);
        Assert.All(soc.Requirements, item =>
        {
            Assert.Equal(Schema.Draft, item.Status);
            Assert.True(string.IsNullOrEmpty(item.Text), item.Id);
            Assert.InRange(TemplateVariables.CountWords(item.Summary), 1, 25);
            Assert.DoesNotContain("to meet the entity", item.Summary, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("The entity", item.Summary, StringComparison.Ordinal);
            var local = item.Id["soc2:".Length..];
            Assert.Equal(local, item.Ref);
            Assert.Contains(item.Sources, source =>
                source.Type == "official" &&
                source.Cite.Contains(local, StringComparison.Ordinal) &&
                source.Cite.Contains("2017 Trust Services Criteria", StringComparison.Ordinal));
        });
    }

    private static FrameworkBundle One(ContentPack pack, string id) =>
        Assert.Single(pack.Frameworks, bundle => bundle.Framework.Id == id);

    private static string TextOf(FrameworkBundle bundle, string id) =>
        bundle.Requirements.Single(item => item.Id == id).Text ?? "";

    private static string[] CsfIds()
    {
        var ids = new List<string>();
        AddCsf(ids, "GV.OC", 1, 2, 3, 4, 5);
        AddCsf(ids, "GV.RM", 1, 2, 3, 4, 5, 6, 7);
        AddCsf(ids, "GV.RR", 1, 2, 3, 4);
        AddCsf(ids, "GV.PO", 1, 2);
        AddCsf(ids, "GV.OV", 1, 2, 3);
        AddCsf(ids, "GV.SC", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        AddCsf(ids, "ID.AM", 1, 2, 3, 4, 5, 7, 8);
        AddCsf(ids, "ID.RA", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        AddCsf(ids, "ID.IM", 1, 2, 3, 4);
        AddCsf(ids, "PR.AA", 1, 2, 3, 4, 5, 6);
        AddCsf(ids, "PR.AT", 1, 2);
        AddCsf(ids, "PR.DS", 1, 2, 10, 11);
        AddCsf(ids, "PR.PS", 1, 2, 3, 4, 5, 6);
        AddCsf(ids, "PR.IR", 1, 2, 3, 4);
        AddCsf(ids, "DE.CM", 1, 2, 3, 6, 9);
        AddCsf(ids, "DE.AE", 2, 3, 4, 6, 7, 8);
        AddCsf(ids, "RS.MA", 1, 2, 3, 4, 5);
        AddCsf(ids, "RS.AN", 3, 6, 7, 8);
        AddCsf(ids, "RS.CO", 2, 3);
        AddCsf(ids, "RS.MI", 1, 2);
        AddCsf(ids, "RC.RP", 1, 2, 3, 4, 5, 6);
        AddCsf(ids, "RC.CO", 3, 4);
        return ids.OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    private static void AddCsf(List<string> ids, string category, params int[] numbers)
    {
        foreach (var number in numbers)
            ids.Add($"nist-csf-2:{category}-{number.ToString("00", CultureInfo.InvariantCulture)}");
    }

    private static string[] Soc2Ids()
    {
        var ids = new List<string>();
        AddSoc(ids, "CC1", 5);
        AddSoc(ids, "CC2", 3);
        AddSoc(ids, "CC3", 4);
        AddSoc(ids, "CC4", 2);
        AddSoc(ids, "CC5", 3);
        AddSoc(ids, "CC6", 8);
        AddSoc(ids, "CC7", 5);
        AddSoc(ids, "CC8", 1);
        AddSoc(ids, "CC9", 2);
        AddSoc(ids, "A1", 3);
        AddSoc(ids, "C1", 2);
        AddSoc(ids, "PI1", 5);
        AddSoc(ids, "P1", 1);
        AddSoc(ids, "P2", 1);
        AddSoc(ids, "P3", 2);
        AddSoc(ids, "P4", 3);
        AddSoc(ids, "P5", 2);
        AddSoc(ids, "P6", 7);
        AddSoc(ids, "P7", 1);
        AddSoc(ids, "P8", 1);
        return ids.OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    private static void AddSoc(List<string> ids, string series, int count)
    {
        for (var number = 1; number <= count; number++)
            ids.Add($"soc2:{series}.{number.ToString(CultureInfo.InvariantCulture)}");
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
