using System.Text;
using Peritum.Policy.Cli;
using Peritum.Policy.Core.Text;
using VerifyXunit;

namespace Peritum.Policy.Golden.Tests;

public class OutputGoldenTests
{
    private static readonly Lazy<OutputBundle> Once = new(Produce);

    [Fact]
    public void Testbed_outputs_match_the_bold_findings()
    {
        var bundle = Once.Value;
        Assert.Contains("POL-AI-DEV", bundle.PolicyNames);
        Assert.Contains("POL-AI-PMM", bundle.PolicyNames);
        Assert.Contains("POL-AI-TRN", bundle.PolicyNames);
        Assert.Contains("POL-AI-AUP", bundle.PolicyNames);
        Assert.Contains("POL-AI-LIT", bundle.PolicyNames);
        Assert.DoesNotContain("POL-AI-GPAI", bundle.PolicyNames);
        Assert.Contains("\"gpai_duties\": false", bundle.RunJson, StringComparison.Ordinal);
        Assert.Contains("Art. 4 AI literacy applies", bundle.RunJson, StringComparison.Ordinal);
        Assert.Contains(OutputCopy.Disclaimer, bundle.Html, StringComparison.Ordinal);
        Assert.Contains(OutputCopy.Fictional, bundle.Html, StringComparison.Ordinal);
        foreach (var page in new[] { "overview", "systems", "frameworks", "obligations", "policies", "controls", "risks", "disagreements", "soa", "roadmap", "crosswalk", "review" })
            Assert.Contains("id=\"" + page + "\"", bundle.Html, StringComparison.Ordinal);
        Assert.Contains(">Draft<", bundle.Html, StringComparison.Ordinal);
        Assert.Contains("</html>", bundle.Html, StringComparison.Ordinal);
        var reviewAt = bundle.Html.IndexOf("id=\"review\"", StringComparison.Ordinal);
        Assert.True(reviewAt >= 0);
        var review = bundle.Html[reviewAt..];
        Assert.Contains("class=\"rt mono\">cv-parser<", review, StringComparison.Ordinal);
        Assert.Contains("class=\"rt mono\">nis2<", review, StringComparison.Ordinal);
        Assert.Contains("class=\"rt mono\">RSK-FAIR-01+hire-rank<", review, StringComparison.Ordinal);
        Assert.Contains("Chosen: listed in the company\\u0027s voluntary frameworks.", bundle.RunJson, StringComparison.Ordinal);
        Assert.Contains("voluntary frameworks.", bundle.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("profile.voluntary_frameworks", bundle.RunJson, StringComparison.Ordinal);
        Assert.DoesNotContain("Applies because The ", bundle.RunJson, StringComparison.Ordinal);
        Assert.DoesNotContain("Applies because Listed", bundle.RunJson, StringComparison.Ordinal);
        Assert.Contains("Applies because the organisation", bundle.RunJson, StringComparison.Ordinal);
    }

    [Fact]
    public void Docx_uses_heading_styles_and_clean_edition_drops_study_metadata()
    {
        var root = RepoRoot();
        var company = Path.Combine(root, "companies", "c00-testbed.yaml");
        var content = Path.Combine(root, "content");
        using var temp = new TempFolder();
        var studyDir = Path.Combine(temp.Path, "study");
        var cleanDir = Path.Combine(temp.Path, "clean");
        {
            var writer = new StringWriter();
            Assert.Equal(0, RunWorkflow.RunCompany(company, content, "2026-10-01", studyDir, "docx", writer, "study"));
            Assert.Equal(0, RunWorkflow.RunCompany(company, content, "2026-10-01", cleanDir, "docx", writer, "clean"));
            var study = DocxText(Path.Combine(studyDir, "c00-testbed", "policies"));
            var clean = DocxText(Path.Combine(cleanDir, "c00-testbed", "policies"));
            Assert.Contains(OutputCopy.Disclaimer, study.Footer, StringComparison.Ordinal);
            Assert.Contains(OutputCopy.Disclaimer, clean.Footer, StringComparison.Ordinal);
            Assert.Contains("w:styleId=\"Heading1\"", study.Styles, StringComparison.Ordinal);
            Assert.Contains("w:styleId=\"Heading2\"", study.Styles, StringComparison.Ordinal);
            Assert.Contains("w:styleId=\"Heading3\"", study.Styles, StringComparison.Ordinal);
            Assert.Contains("w:styleId=\"Title\"", study.Styles, StringComparison.Ordinal);
            Assert.Contains("w:styleId=\"Normal\"", study.Styles, StringComparison.Ordinal);
            Assert.Contains("Calibri", study.Styles, StringComparison.Ordinal);
            Assert.Contains("<w:name w:val=\"heading 1\"", study.Styles, StringComparison.Ordinal);
            Assert.Contains("<w:name w:val=\"heading 2\"", study.Styles, StringComparison.Ordinal);
            Assert.Contains("<w:name w:val=\"heading 3\"", study.Styles, StringComparison.Ordinal);
            Assert.Contains("w:val=\"Heading1\"", study.Document, StringComparison.Ordinal);
            Assert.Contains("w:val=\"Heading2\"", study.Document, StringComparison.Ordinal);
            Assert.Contains("w:val=\"Heading3\"", study.Document, StringComparison.Ordinal);
            Assert.Contains("w:val=\"Title\"", study.Document, StringComparison.Ordinal);
            Assert.Contains("Implements:", study.Document, StringComparison.Ordinal);
            Assert.Contains("POL-AI-AUP-001", study.Document, StringComparison.Ordinal);
            Assert.Contains("w:val=\"Heading1\"", clean.Document, StringComparison.Ordinal);
            Assert.Contains("w:val=\"Title\"", clean.Document, StringComparison.Ordinal);
            Assert.DoesNotContain("Implements:", clean.Document, StringComparison.Ordinal);
            Assert.DoesNotContain("Sources:", clean.Document, StringComparison.Ordinal);
            Assert.DoesNotContain("POL-AI-AUP-001", clean.Document, StringComparison.Ordinal);
            var rejected = new StringWriter();
            Assert.Equal(1, RunWorkflow.RunCompany(company, content, "2026-10-01", studyDir, "docx", rejected, "client"));
            Assert.Contains("Unknown edition", rejected.ToString(), StringComparison.Ordinal);
        }
    }

    private static (string Styles, string Document, string Footer) DocxText(string policies)
    {
        var path = Directory.GetFiles(policies, "POL-AI-AUP.docx").Single();
        using var zip = System.IO.Compression.ZipFile.OpenRead(path);
        var footer = zip.Entries.Single(entry => entry.FullName.StartsWith("word/footer", StringComparison.Ordinal) && entry.FullName.EndsWith(".xml", StringComparison.Ordinal));
        return (Entry(zip, "word/styles.xml"), Entry(zip, "word/document.xml"), ReadEntry(footer));
    }

    private static string Entry(System.IO.Compression.ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name);
        Assert.NotNull(entry);
        return ReadEntry(entry);
    }

    private static string ReadEntry(System.IO.Compression.ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public Task Run_json_matches_snapshot() =>
        VerifyText(Once.Value.RunJson, "c00-testbed.run");

    [Fact]
    public Task Policies_md_match_snapshot() =>
        VerifyText(Once.Value.Policies, "c00-testbed.policies");

    [Fact]
    public void Unknown_format_is_rejected()
    {
        var writer = new StringWriter();
        var code = RunWorkflow.RunCompany("missing.yaml", null, "2026-10-01", "out", "pdf", writer);
        Assert.Equal(1, code);
        Assert.Contains("Unknown format", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_all_writes_an_index()
    {
        var root = RepoRoot();
        using var temp = new TempFolder();
        var directory = temp.Path;
        {
            var writer = new StringWriter();
            var code = RunWorkflow.RunAll(
                Path.Combine(root, "companies"),
                Path.Combine(root, "content"),
                "2026-10-01",
                directory,
                "html,json",
                writer);
            Assert.Equal(0, code);
            var index = File.ReadAllText(Path.Combine(directory, "index.html"));
            Assert.Contains("c00-testbed/index.html", index, StringComparison.Ordinal);
            Assert.Contains("template/index.html", index, StringComparison.Ordinal);
            Assert.Contains(OutputCopy.Disclaimer, index, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(directory, "c00-testbed", "run.json")));
            Assert.True(File.Exists(Path.Combine(directory, "c00-testbed", "index.html")));
        }
    }

    private static Task VerifyText(string text, string name)
    {
        var directory = Path.Combine(RepoRoot(), "tests", "Peritum.Policy.Golden.Tests", "golden");
        // The pack hash changes with every content edit (including review status), so it is scrubbed here.
        // Pack hashing has its own unit tests.
        var scrubbed = System.Text.RegularExpressions.Regex.Replace(text, "[0-9a-f]{64}", "<pack-hash>");
        return Verifier.Verify(scrubbed)
            .UseDirectory(directory)
            .UseFileName(name)
            .DisableDiff();
    }

    private static OutputBundle Produce()
    {
        var root = RepoRoot();
        var company = Path.Combine(root, "companies", "c00-testbed.yaml");
        var content = Path.Combine(root, "content");
        using var temp = new TempFolder();
        var left = Path.Combine(temp.Path, "left");
        var right = Path.Combine(temp.Path, "right");
        {
            var writer = new StringWriter();
            Assert.Equal(0, RunWorkflow.RunCompany(company, content, "2026-10-01", left, null, writer));
            Assert.Equal(0, RunWorkflow.RunCompany(company, content, "2026-10-01", right, null, writer));
            var first = Path.Combine(left, "c00-testbed");
            var second = Path.Combine(right, "c00-testbed");
            CompareTrees(first, second);

            foreach (var name in new[] { "run.json", "trace.json", "index.html", "report.css", "report.js", "registers.xlsx" })
                Assert.True(File.Exists(Path.Combine(first, name)), name);

            var policies = Directory.GetFiles(Path.Combine(first, "policies"), "*.md")
                .Select(path => Path.GetFileNameWithoutExtension(path) ?? "")
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            foreach (var name in policies)
                Assert.True(File.Exists(Path.Combine(first, "policies", name + ".docx")), name);

            var xlsx = File.ReadAllText(Path.Combine(first, "registers.xlsx"), Encoding.UTF8);
            foreach (var sheet in new[] { "AI Systems", "Obligations", "Controls &amp; Gaps", "Risk Register", "SoA-27001", "SoA-42001", "Evidence", "RACI", "Roadmap", "Coverage", "Disagreements" })
                Assert.Contains(sheet, xlsx, StringComparison.Ordinal);
            Assert.Contains("autoFilter", xlsx, StringComparison.Ordinal);
            Assert.Contains("frozen", xlsx, StringComparison.Ordinal);
            Assert.Contains("RSK-FAIR-01", xlsx, StringComparison.Ordinal);

            var docx = File.ReadAllText(Path.Combine(first, "policies", "POL-AI-DEV.docx"), Encoding.UTF8);
            Assert.Contains("Testbed Industries Ltd", docx, StringComparison.Ordinal);
            Assert.Contains(OutputCopy.Disclaimer, docx, StringComparison.Ordinal);
            Assert.Contains("POL-AI-DEV", docx, StringComparison.Ordinal);

            var markdown = new StringBuilder();
            foreach (var name in policies)
            {
                markdown.Append("===== ").Append(name).Append(".md\n");
                markdown.Append(File.ReadAllText(Path.Combine(first, "policies", name + ".md")));
                if (markdown.Length == 0 || markdown[^1] != '\n')
                    markdown.Append('\n');
            }

            return new OutputBundle(
                policies,
                File.ReadAllText(Path.Combine(first, "run.json")),
                File.ReadAllText(Path.Combine(first, "index.html")),
                markdown.ToString());
        }
    }

    private static void CompareTrees(string left, string right)
    {
        var files = Directory.GetFiles(left, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(left, path))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        var other = Directory.GetFiles(right, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(right, path))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(files, other);
        foreach (var relative in files)
            Assert.Equal(File.ReadAllBytes(Path.Combine(left, relative)), File.ReadAllBytes(Path.Combine(right, relative)));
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

    private sealed record OutputBundle(string[] PolicyNames, string RunJson, string Html, string Policies);
}
