using Peritum.Policy.Cli;
using Peritum.Policy.Cli.Commands;
using Peritum.Policy.Content.Hashing;
using Peritum.Policy.Content.Loading;

namespace Peritum.Policy.Golden.Tests;

public class CliToolTests
{
    [Fact]
    public void Explain_prints_the_hire_rank_and_clause_and_risk_trace()
    {
        var root = RepoRoot();
        var company = Path.Combine(root, "companies", "c00-testbed.yaml");
        var content = Path.Combine(root, "content");
        var writer = new StringWriter();
        Assert.Equal(0, ToolWorkflow.Explain(company, "hire-rank", content, "2026-10-01", writer));
        var text = writer.ToString();
        Assert.Contains("subject: hire-rank", text, StringComparison.Ordinal);
        Assert.Contains("euaia-annex-iii-profiling", text, StringComparison.Ordinal);
        Assert.Contains("system.annex_iii_listed", text, StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(0, ToolWorkflow.Explain(company, "euaia:art-9", content, "2026-10-01", writer));
        Assert.Contains("euaia:art-9", writer.ToString(), StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(0, ToolWorkflow.Explain(company, "POL-AI-LIT-001", content, "2026-10-01", writer));
        Assert.Contains("POL-AI-LIT-001", writer.ToString(), StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(0, ToolWorkflow.Explain(company, "RSK-FAIR-01+hire-rank", content, "2026-10-01", writer));
        var risk = writer.ToString();
        Assert.Contains("RSK-FAIR-01", risk, StringComparison.Ordinal);
        Assert.Contains("risk_override", risk, StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(1, ToolWorkflow.Explain(company, "no-such-subject", content, "2026-10-01", writer));
        Assert.Contains("No trace for 'no-such-subject'", writer.ToString(), StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(1, ToolWorkflow.Explain("missing.yaml", "hire-rank", content, "2026-10-01", writer));
        Assert.Contains("company file not found", writer.ToString(), StringComparison.Ordinal);

        var code = new ExplainCommand().Execute(null!, new ExplainSettings
        {
            Company = company,
            Subject = "code-assist",
            Content = content,
            AsOf = "2026-10-01",
        }, CancellationToken.None);
        Assert.Equal(0, code);
    }

    [Fact]
    public void Review_queue_and_crosswalk_read_the_pack()
    {
        var content = Path.Combine(RepoRoot(), "content");
        var writer = new StringWriter();
        Assert.Equal(0, ToolWorkflow.ReviewQueue(null, content, writer));
        var queue = writer.ToString();
        Assert.Contains("queue: ", queue, StringComparison.Ordinal);
        Assert.Contains("euaia:art-9", queue, StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(0, ToolWorkflow.ReviewQueue("euaia", content, writer));
        var euaia = writer.ToString();
        Assert.Contains("euaia:art-9", euaia, StringComparison.Ordinal);
        foreach (var line in euaia.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1))
            Assert.Contains("euaia", line, StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(1, ToolWorkflow.ReviewQueue("not-a-framework", content, writer));
        Assert.Contains("Unknown framework 'not-a-framework'", writer.ToString(), StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(0, ToolWorkflow.Crosswalk("euaia:art-9", content, writer));
        var crosswalk = writer.ToString();
        Assert.Contains("requirement: euaia:art-9", crosswalk, StringComparison.Ordinal);
        Assert.Contains("PAI-RSK-01", crosswalk, StringComparison.Ordinal);
        Assert.Contains("| iso", crosswalk, StringComparison.Ordinal);

        writer = new StringWriter();
        Assert.Equal(1, ToolWorkflow.Crosswalk("euaia:missing", content, writer));
        Assert.Contains("Unknown requirement 'euaia:missing'", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Pack_writes_a_deterministic_archive_and_the_content_hash()
    {
        var content = Path.Combine(RepoRoot(), "content");
        using var temp = new TempFolder();
        var left = Path.Combine(temp.Path, "left");
        var right = Path.Combine(temp.Path, "right");
        {
            var writer = new StringWriter();
            Assert.Equal(0, ToolWorkflow.Pack(content, left, writer));
            Assert.Equal(0, ToolWorkflow.Pack(content, right, writer));
            var hash = PackHasher.Compute(content);
            var name = "peritum-core-0.1.0";
            Assert.Equal(hash + "\n", File.ReadAllText(Path.Combine(left, name + ".sha256")));
            Assert.Equal(
                File.ReadAllBytes(Path.Combine(left, name + ".zip")),
                File.ReadAllBytes(Path.Combine(right, name + ".zip")));
            Assert.Contains("hash: " + hash, writer.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Pack_normalises_line_endings()
    {
        using var temp = new TempFolder();
        var crlf = Path.Combine(temp.Path, "crlf");
        var lf = Path.Combine(temp.Path, "lf");
        var zipA = Path.Combine(temp.Path, "a.zip");
        var zipB = Path.Combine(temp.Path, "b.zip");
        {
            Directory.CreateDirectory(crlf);
            Directory.CreateDirectory(lf);
            File.WriteAllBytes(Path.Combine(crlf, "pack.yaml"), "id: x\r\nversion: 0.1.0\r\n"u8.ToArray());
            File.WriteAllBytes(Path.Combine(lf, "pack.yaml"), "id: x\nversion: 0.1.0\n"u8.ToArray());
            PackArchive.WriteZip(crlf, zipA);
            PackArchive.WriteZip(lf, zipB);
            Assert.Equal(File.ReadAllBytes(zipA), File.ReadAllBytes(zipB));
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "pack.yaml")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("content/pack.yaml was not found.");
    }
}
