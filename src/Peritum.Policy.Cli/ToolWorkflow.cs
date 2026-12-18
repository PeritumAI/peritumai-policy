using System.Globalization;
using Peritum.Policy.Content;
using Peritum.Policy.Content.Hashing;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Tools;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Cli;

public static class ToolWorkflow
{
    public static int Explain(string companyPath, string subject, string? contentOption, string? asOfText, TextWriter writer)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            writer.WriteLine("subject is required.");
            return 1;
        }

        if (!TryOpen(companyPath, contentOption, asOfText, writer, out var pack, out var company, out var asOf))
            return 1;

        try
        {
            var text = ExplainTrace.Run(pack, company, asOf, subject.Trim(), out var matches);
            if (matches == 0)
            {
                writer.WriteLine("No trace for '" + subject.Trim() + "'.");
                return 1;
            }

            writer.Write(text);
            return 0;
        }
        catch (Exception ex) when (ex is ConditionEvaluationException or PolicyAssemblyException)
        {
            writer.WriteLine(ex.Message);
            return 1;
        }
    }

    public static int ReviewQueue(string? framework, string? contentOption, TextWriter writer)
    {
        if (!TryContent(contentOption, Directory.GetCurrentDirectory(), writer, out var pack))
            return 1;
        if (!Peritum.Policy.Content.Tools.ReviewQueue.TryList(pack, framework, out var items, out var error))
        {
            writer.WriteLine(error);
            return 1;
        }

        writer.Write(Peritum.Policy.Content.Tools.ReviewQueue.Format(items));
        return 0;
    }

    public static int Crosswalk(string requirementId, string? contentOption, TextWriter writer)
    {
        if (!TryContent(contentOption, Directory.GetCurrentDirectory(), writer, out var pack))
            return 1;
        if (!CrosswalkReport.TryFormat(pack, requirementId, out var text, out var error))
        {
            writer.WriteLine(error);
            return 1;
        }

        writer.Write(text);
        return 0;
    }

    public static int Pack(string? contentOption, string? packsDirectory, TextWriter writer)
    {
        var start = Directory.GetCurrentDirectory();
        var content = ContentPaths.Resolve(contentOption, start);
        if (content is null)
        {
            writer.WriteLine("content pack not found (no content/pack.yaml).");
            return 1;
        }

        var packs = packsDirectory;
        if (string.IsNullOrWhiteSpace(packs))
        {
            var parent = Directory.GetParent(content);
            if (parent is null)
            {
                writer.WriteLine("content pack not found (no content/pack.yaml).");
                return 1;
            }

            packs = Path.Combine(parent.FullName, "packs");
        }

        return PackArchive.Write(content, packs, writer);
    }

    private static bool TryContent(string? contentOption, string start, TextWriter writer, out ContentPack pack)
    {
        pack = new ContentPack();
        var content = ContentPaths.Resolve(contentOption, start);
        if (content is null)
        {
            writer.WriteLine("content pack not found (no content/pack.yaml).");
            return false;
        }

        var (loaded, errors) = LoadPack(content);
        if (errors.Count > 0)
        {
            WriteErrors(writer, errors);
            return false;
        }

        pack = loaded;
        return true;
    }

    private static bool TryOpen(
        string companyPath,
        string? contentOption,
        string? asOfText,
        TextWriter writer,
        out ContentPack pack,
        out Company company,
        out DateOnly asOf)
    {
        pack = new ContentPack();
        company = new Company();
        asOf = default;
        var fullCompany = Path.GetFullPath(companyPath);
        if (!File.Exists(fullCompany))
        {
            writer.WriteLine("company file not found.");
            return false;
        }

        var content = ContentPaths.Resolve(contentOption, Path.GetDirectoryName(fullCompany) ?? Directory.GetCurrentDirectory());
        if (content is null)
        {
            writer.WriteLine("content pack not found (no content/pack.yaml).");
            return false;
        }

        var (loaded, errors) = LoadPack(content);
        if (errors.Count > 0)
        {
            WriteErrors(writer, errors);
            return false;
        }

        var relative = "companies/" + Path.GetFileName(fullCompany);
        var companyErrors = new List<ValidationError>();
        var parsed = CompanyParser.Parse(File.ReadAllText(fullCompany), relative, companyErrors);
        companyErrors.AddRange(CompanyValidator.Validate(parsed, loaded, relative));
        if (companyErrors.Count > 0)
        {
            WriteErrors(writer, ContentValidator.Sort(companyErrors));
            return false;
        }

        if (!TryAsOf(asOfText, parsed, writer, out asOf))
            return false;

        pack = loaded;
        company = parsed;
        return true;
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

    private static void WriteErrors(TextWriter writer, IReadOnlyList<ValidationError> errors)
    {
        foreach (var error in errors)
            writer.WriteLine(error.File + ": " + error.Id + ": " + error.Message);
    }
}
