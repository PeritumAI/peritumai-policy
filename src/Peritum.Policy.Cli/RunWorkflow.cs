using System.Globalization;
using Peritum.Policy.Content;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Pipeline;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Docx;
using Peritum.Policy.Render.Output;

namespace Peritum.Policy.Cli;

public static class RunWorkflow
{
    public static int RunCompany(
        string companyPath,
        string? contentOption,
        string? asOfText,
        string outDirectory,
        string? formats,
        TextWriter writer,
        string? edition = null,
        bool pack = false,
        bool explanations = true)
    {
        if (!ReportFormats.TryParse(formats, out var formatSet, out var formatError))
        {
            writer.WriteLine(formatError);
            return 1;
        }

        if (!pack && !explanations && string.IsNullOrWhiteSpace(edition))
            edition = PolicyEdition.Clean;

        if (!PolicyEdition.TryParse(edition, out var editionName, out var editionError))
        {
            writer.WriteLine(editionError);
            return 1;
        }

        var fullCompany = Path.GetFullPath(companyPath);
        if (!File.Exists(fullCompany))
        {
            writer.WriteLine("company file not found.");
            return 1;
        }

        var content = ContentPaths.Resolve(contentOption, Path.GetDirectoryName(fullCompany) ?? Directory.GetCurrentDirectory());
        if (content is null)
        {
            writer.WriteLine("content pack not found (no content/pack.yaml).");
            return 1;
        }

        var (contentPack, errors) = LoadPack(content);
        if (errors.Count > 0)
        {
            WriteErrors(writer, errors);
            return 1;
        }

        var relative = "companies/" + Path.GetFileName(fullCompany);
        var companyErrors = new List<ValidationError>();
        var company = CompanyParser.Parse(File.ReadAllText(fullCompany), relative, companyErrors);
        companyErrors.AddRange(CompanyValidator.Validate(company, contentPack, relative));
        if (companyErrors.Count == 0)
            companyErrors.AddRange(CompanyValidator.ReadyToRun(company, contentPack, relative));
        if (companyErrors.Count > 0)
        {
            WriteErrors(writer, ContentValidator.Sort(companyErrors));
            return 1;
        }

        if (!TryAsOf(asOfText, company, writer, out var asOf))
            return 1;
        if (!SafeId(company.Id, writer))
            return 1;

        try
        {
            var result = StudyPipeline.Run(contentPack, company, asOf);
            var directory = pack
                ? WritePack(contentPack, company, asOf, result, outDirectory, explanations)
                : WriteStudy(result, outDirectory, company.Id, formatSet, editionName);
            WriteSummary(writer, result.Report, directory);
            return 0;
        }
        catch (Exception ex) when (ex is ConditionEvaluationException or PolicyAssemblyException or GlossaryFormatException)
        {
            writer.WriteLine(ex.Message);
            return 1;
        }
    }

    public static int RunAll(
        string companiesDirectory,
        string? contentOption,
        string? asOfText,
        string outDirectory,
        string? formats,
        TextWriter writer,
        string? edition = null,
        bool pack = false,
        bool explanations = true)
    {
        if (!ReportFormats.TryParse(formats, out var formatSet, out var formatError))
        {
            writer.WriteLine(formatError);
            return 1;
        }

        if (!pack && !explanations && string.IsNullOrWhiteSpace(edition))
            edition = PolicyEdition.Clean;

        if (!PolicyEdition.TryParse(edition, out var editionName, out var editionError))
        {
            writer.WriteLine(editionError);
            return 1;
        }

        var folder = Path.GetFullPath(companiesDirectory);
        if (!Directory.Exists(folder))
        {
            writer.WriteLine("companies folder not found.");
            return 1;
        }

        var content = ContentPaths.Resolve(contentOption, folder);
        if (content is null)
        {
            writer.WriteLine("content pack not found (no content/pack.yaml).");
            return 1;
        }

        var (contentPack, errors) = LoadPack(content);
        if (errors.Count > 0)
        {
            WriteErrors(writer, errors);
            return 1;
        }

        var files = Directory.EnumerateFiles(folder, "*.yaml")
            .Concat(Directory.EnumerateFiles(folder, "*.yml"))
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToArray();
        var built = new List<StudyReport>();
        var output = Path.GetFullPath(outDirectory);
        foreach (var file in files)
        {
            var relative = "companies/" + Path.GetFileName(file);
            var companyErrors = new List<ValidationError>();
            var company = CompanyParser.Parse(File.ReadAllText(file), relative, companyErrors);
            companyErrors.AddRange(CompanyValidator.Validate(company, contentPack, relative));
            if (companyErrors.Count == 0)
                companyErrors.AddRange(CompanyValidator.ReadyToRun(company, contentPack, relative));
            if (companyErrors.Count > 0)
            {
                writer.WriteLine(relative);
                WriteErrors(writer, ContentValidator.Sort(companyErrors));
                return 1;
            }

            if (!TryAsOf(asOfText, company, writer, out var asOf))
                return 1;
            if (!SafeId(company.Id, writer))
                return 1;

            try
            {
                var result = StudyPipeline.Run(contentPack, company, asOf);
                var directory = pack
                    ? WritePack(contentPack, company, asOf, result, output, explanations)
                    : WriteStudy(result, output, company.Id, formatSet, editionName);
                built.Add(result.Report);
                WriteSummary(writer, result.Report, directory);
            }
            catch (Exception ex) when (ex is ConditionEvaluationException or PolicyAssemblyException or GlossaryFormatException)
            {
                writer.WriteLine(relative + ": " + ex.Message);
                return 1;
            }
        }

        if (!pack && formatSet.Contains("html"))
            ReportWriter.WriteCatalog(output, contentPack.Info.Id, contentPack.Info.Version, contentPack.Hash, built);
        writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "Companies: {0}", built.Count));
        return 0;
    }

    private static string WriteStudy(StudyResult result, string outDirectory, string companyId, IReadOnlySet<string> formats, string edition)
    {
        var directory = Path.Combine(Path.GetFullPath(outDirectory), companyId);
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
        ReportWriter.Write(result.Report, result.Trace, directory, formats, edition);
        return directory;
    }

    private static string WritePack(ContentPack pack, Company company, DateOnly asOf, StudyResult result, string outDirectory, bool explanations)
    {
        var plain = StudyPipeline.AssemblePlain(pack, company, asOf);
        var glossary = GlossaryFile.Read(pack.RootPath);
        var directory = Path.Combine(Path.GetFullPath(outDirectory), PackLayout.FolderName(result.Report.CompanyName, result.Report.AsOf));
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
        PackWriter.Write(result.Report, result.Trace, directory, explanations, plain, glossary);
        return directory;
    }

    private static (ContentPack Pack, IReadOnlyList<ValidationError> Errors) LoadPack(string content)
    {
        var (pack, loadErrors) = ContentLoader.Load(content);
        var errors = new List<ValidationError>(loadErrors);
        errors.AddRange(ContentValidator.Validate(pack));
        return (pack, ContentValidator.Sort(errors));
    }

    private static bool TryAsOf(string? text, Company company, TextWriter writer, out DateOnly asOf)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            if (IsoDate.TryParse(text.Trim(), out asOf))
                return true;
            writer.WriteLine("as-of must be YYYY-MM-DD.");
            asOf = default;
            return false;
        }

        if (company.AsOf is DateOnly date)
        {
            asOf = date;
            return true;
        }

        writer.WriteLine("as-of date is required (--as-of YYYY-MM-DD).");
        asOf = default;
        return false;
    }

    private static bool SafeId(string id, TextWriter writer)
    {
        if (id.Length > 0 && id.IndexOfAny(['/', '\\', ':']) < 0 && id is not "." and not "..")
            return true;
        writer.WriteLine("company id cannot be a path.");
        return false;
    }

    private static void WriteErrors(TextWriter writer, IReadOnlyList<ValidationError> errors)
    {
        foreach (var error in errors)
            writer.WriteLine(error.File + ": " + error.Id + ": " + error.Message);
    }

    private static void WriteSummary(TextWriter writer, StudyReport report, string directory)
    {
        writer.WriteLine(OutputCopy.Product);
        writer.WriteLine("Company: " + report.CompanyName + " (" + report.CompanyId + ")");
        writer.WriteLine("As of: " + report.AsOf);
        writer.WriteLine("Pack: " + report.PackId + " " + report.PackVersion + " " + report.PackHash);
        writer.WriteLine("Output: " + directory);
    }
}
