using Peritum.Policy.Content.Loading;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tests;

public class ControlLibraryTests
{
    private static readonly string[] TestbedControls =
    [
        "PAI-GOV-01", "PAI-INV-01", "PAI-SEC-01", "PAI-RSK-01", "PAI-DAT-01",
        "PAI-PRV-01", "PAI-DEV-01", "PAI-OVS-01", "PAI-TRN-01", "PAI-INC-01",
    ];

    [Fact]
    public void M5a_control_library_matches_the_volume_target()
    {
        var (pack, errors) = ContentLoader.Load(RepoContent());
        Assert.Empty(errors);

        // M5a set 130-160. M5b (ids 20-39) and M5c (ids 40-59) both add controls,
        // so the ceiling is the sum of those reserved ranges on top of the M5a library.
        Assert.InRange(pack.Controls.Count, 130, 180);
        Assert.Equal(pack.Controls.Count, pack.Controls.Select(control => control.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Schema.ControlDomains.Count, pack.Raci.Count);
        Assert.Equal(Schema.ControlDomains.Keys.OrderBy(domain => domain, StringComparer.Ordinal), pack.Raci.Select(row => row.Domain));

        foreach (var domain in Schema.ControlDomains.Keys.OrderBy(name => name, StringComparer.Ordinal))
        {
            var controls = pack.Controls.Where(control => control.Domain == domain).ToArray();
            Assert.NotEmpty(controls);
            var abbreviation = Schema.ControlDomains[domain];
            foreach (var control in controls)
            {
                Assert.StartsWith("PAI-" + abbreviation + "-", control.Id, StringComparison.Ordinal);
                Assert.Equal($"controls/{domain}.yaml", control.SourceFile);
                Assert.Equal(Schema.Draft, control.Status);
                Assert.False(string.IsNullOrWhiteSpace(control.Objective));
                Assert.False(string.IsNullOrWhiteSpace(control.TestProcedure));
                Assert.NotEmpty(control.Evidence);
                Assert.NotEmpty(control.Sources);
                Assert.Contains(control.Type, Schema.ControlTypes);
            }
        }

        foreach (var id in TestbedControls)
            Assert.Contains(pack.Controls, control => control.Id == id);

        var evidenceIds = pack.Evidence.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var control in pack.Controls)
        {
            foreach (var evidenceId in control.Evidence)
            {
                Assert.Contains(evidenceId, evidenceIds);
                var item = pack.Evidence.Single(evidence => evidence.Id == evidenceId);
                Assert.Equal(Schema.Draft, item.Status);
                Assert.Contains(control.Id, item.Controls);
                Assert.NotEmpty(item.Sources);
            }
        }

        foreach (var row in pack.Raci)
        {
            Assert.False(string.IsNullOrWhiteSpace(row.Responsible));
            Assert.False(string.IsNullOrWhiteSpace(row.Accountable));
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
