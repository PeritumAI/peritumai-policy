using System.Text;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Render.Docx;
using Peritum.Policy.Render.Html;
using Peritum.Policy.Render.Json;
using Peritum.Policy.Render.Markdown;
using Peritum.Policy.Render.Xlsx;

namespace Peritum.Policy.Render.Output;

public static class ReportFormats
{
    public static readonly string[] All = ["docx", "html", "json", "md", "xlsx"];

    public static bool TryParse(string? text, out HashSet<string> formats, out string error)
    {
        formats = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(text))
        {
            foreach (var format in All)
                formats.Add(format);
            error = "";
            return true;
        }

        foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Array.IndexOf(All, part) < 0)
            {
                error = "Unknown format '" + part + "'. Use html, docx, xlsx, json, md.";
                return false;
            }

            formats.Add(part);
        }

        if (formats.Count == 0)
        {
            error = "Unknown format. Use html, docx, xlsx, json, md.";
            return false;
        }

        error = "";
        return true;
    }
}

public static class ReportWriter
{
    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public static void Write(StudyReport report, IReadOnlyList<TraceEntry> trace, string directory, IReadOnlySet<string> formats) =>
        Write(report, trace, directory, formats, PolicyEdition.Study);

    public static void Write(
        StudyReport report,
        IReadOnlyList<TraceEntry> trace,
        string directory,
        IReadOnlySet<string> formats,
        string edition,
        bool xlsxPrintSettings = false)
    {
        Directory.CreateDirectory(directory);
        if (formats.Contains("json"))
        {
            File.WriteAllText(Path.Combine(directory, "run.json"), StudyJson.Report(report), Utf8);
            File.WriteAllText(Path.Combine(directory, "trace.json"), StudyJson.Trace(trace), Utf8);
        }

        if (formats.Contains("md") || formats.Contains("docx"))
        {
            var policies = Path.Combine(directory, "policies");
            Directory.CreateDirectory(policies);
            foreach (var policy in report.Policies)
            {
                if (formats.Contains("md"))
                    File.WriteAllText(Path.Combine(policies, policy.Id + ".md"), PolicyMarkdown.Render(report, policy), Utf8);
                if (formats.Contains("docx"))
                {
                    var package = PackageNormalizer.Normalize(PolicyDocx.Render(report, policy, edition), Stamp.Utc(report.AsOf));
                    File.WriteAllBytes(Path.Combine(policies, policy.Id + ".docx"), package);
                }
            }
        }

        if (formats.Contains("xlsx"))
        {
            var package = PackageNormalizer.Normalize(RegisterWorkbook.Render(report, xlsxPrintSettings), Stamp.Utc(report.AsOf));
            File.WriteAllBytes(Path.Combine(directory, "registers.xlsx"), package);
        }

        if (formats.Contains("html"))
        {
            File.WriteAllText(Path.Combine(directory, "index.html"), StudyHtml.Render(report, StudyJson.Serialize(report.Crosswalk)), Utf8);
            File.WriteAllText(Path.Combine(directory, "report.css"), StudyHtml.Asset("report.css"), Utf8);
            File.WriteAllText(Path.Combine(directory, "report.js"), StudyHtml.Asset("report.js"), Utf8);
        }
    }

    public static void WriteCatalog(string directory, string packId, string packVersion, string packHash, IReadOnlyList<StudyReport> reports)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "index.html"), StudyHtml.RenderCatalog(packId, packVersion, packHash, reports), Utf8);
        File.WriteAllText(Path.Combine(directory, "report.css"), StudyHtml.Asset("report.css"), Utf8);
    }
}
