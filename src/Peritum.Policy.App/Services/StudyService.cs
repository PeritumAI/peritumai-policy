using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Peritum.Policy.Content;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Pipeline;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Docx;
using Peritum.Policy.Render.Json;
using Peritum.Policy.Render.Output;

namespace Peritum.Policy.App.Services;

public sealed record CompanyCard(
    string Path,
    string Id,
    string Name,
    string Country,
    int Systems,
    bool Fictional,
    string AsOf,
    int Prohibited,
    int HighRisk,
    int NeedsReview,
    bool HasRun,
    string Error);

public sealed record RunOutcome(bool Ok, string Message, StudyReport? Report, IReadOnlyList<TraceEntry>? Trace, string Directory);

public static class StudyService
{
    public static (ContentPack? Pack, string Problem, int Draft, int Verify) LoadPack(string contentFolder)
    {
        if (string.IsNullOrWhiteSpace(contentFolder) || !File.Exists(Path.Combine(contentFolder, "pack.yaml")))
            return (null, "Content pack not found (no content/pack.yaml).", 0, 0);

        var (pack, loadErrors) = ContentLoader.Load(contentFolder);
        var errors = new List<ValidationError>(loadErrors);
        errors.AddRange(ContentValidator.Validate(pack));
        var (draft, verify) = Counts(pack);
        if (errors.Count == 0)
            return (pack, "", draft, verify);

        var sorted = ContentValidator.Sort(errors);
        var first = sorted[0];
        var problem = first.File + ": " + first.Message + " (" + errors.Count.ToString(CultureInfo.InvariantCulture) + " errors)";
        return (pack, problem, draft, verify);
    }

    public static IReadOnlyList<CompanyCard> ListCompanies(string folder, string outputFolder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            return [];

        var files = Directory.EnumerateFiles(folder, "*.yaml")
            .Concat(Directory.EnumerateFiles(folder, "*.yml"))
            .Where(path => !Path.GetFileName(path).StartsWith('_'))
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal);
        var cards = new List<CompanyCard>();
        foreach (var path in files)
        {
            var errors = new List<ValidationError>();
            var company = CompanyParser.Parse(File.ReadAllText(path), "companies/" + Path.GetFileName(path), errors);
            var summary = ReadSummary(RunJson(FindResults(outputFolder, company.Id)));
            cards.Add(new CompanyCard(
                path,
                company.Id,
                company.Name.Length == 0 ? Path.GetFileName(path) : company.Name,
                company.Profile.HqCountry ?? "",
                company.AiSystems.Count,
                company.Fictional == true,
                summary.AsOf,
                summary.Prohibited,
                summary.High,
                summary.Review,
                summary.Found,
                errors.Count == 0 ? "" : errors[0].Message));
        }

        return cards;
    }

    public static (Company Company, IReadOnlyList<ValidationError> Errors) ReadCompany(string path)
    {
        var relative = "companies/" + Path.GetFileName(path);
        var errors = new List<ValidationError>();
        var company = CompanyParser.Parse(File.ReadAllText(path), relative, errors);
        return (company, errors);
    }

    public static IReadOnlyList<ValidationError> Check(Company company, ContentPack? pack, string path)
    {
        var relative = "companies/" + Path.GetFileName(path);
        var yaml = CompanyYaml.Write(company);
        var errors = new List<ValidationError>();
        var parsed = CompanyParser.Parse(yaml, relative, errors);
        if (pack is not null)
        {
            errors.AddRange(CompanyValidator.Validate(parsed, pack, relative));
            if (errors.Count == 0)
                errors.AddRange(CompanyValidator.ReadyToRun(parsed, pack, relative));
        }
        return ContentValidator.Sort(errors);
    }

    public static void Save(string path, Company company)
    {
        var yaml = CompanyYaml.Write(company);
        File.WriteAllText(path, yaml, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static string CreateFromTemplate(string companiesFolder)
    {
        var template = Path.Combine(companiesFolder, "_template.yaml");
        if (!File.Exists(template))
            throw new FileNotFoundException("The template file is missing.", template);
        var id = NextId(companiesFolder, "new-company");
        var destination = Path.Combine(companiesFolder, id + ".yaml");
        var text = File.ReadAllText(template);
        text = ReplaceLine(text, "id:", "id: " + id);
        text = ReplaceLine(text, "name:", "name: \"New company\"");
        File.WriteAllText(destination, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return destination;
    }

    public static string Duplicate(string path, string companiesFolder)
    {
        var (company, errors) = ReadCompany(path);
        if (errors.Count > 0)
            throw new InvalidOperationException(errors[0].Message);
        var id = NextId(companiesFolder, company.Id + "-copy");
        var copy = company with { Id = id, Name = company.Name + " copy" };
        var destination = Path.Combine(companiesFolder, id + ".yaml");
        Save(destination, copy);
        return destination;
    }

    public static RunOutcome Run(WorkspaceSettings settings, Company company, ContentPack pack)
    {
        if (!SafeId(company.Id))
            return new RunOutcome(false, "The company id cannot be a path.", null, null, "");
        if (!settings.TryAsOf(out var asOf, out var dateError))
            return new RunOutcome(false, dateError, null, null, "");
        var formats = settings.Formats();
        if (formats.Count == 0)
            return new RunOutcome(false, "Choose at least one output format in Settings.", null, null, "");
        if (string.IsNullOrWhiteSpace(settings.OutputFolder))
            return new RunOutcome(false, "Choose an output folder in Settings.", null, null, "");
        var missing = CompanyValidator.ReadyToRun(company, pack, "");
        if (missing.Count > 0)
        {
            ErrorLog.Write("run", company.Id + ": " + string.Join(" | ", missing.Select(item => item.Message)));
            return new RunOutcome(false, $"{missing.Count} answers are missing before this company can run. First: {missing[0].Message}", null, null, "");
        }

        try
        {
            var result = StudyPipeline.Run(pack, company, asOf);
            var directory = WriteRun(settings, pack, company, asOf, result, formats);
            return new RunOutcome(true, Summary(result.Report), result.Report, result.Trace, directory);
        }
        catch (Exception ex) when (ex is ConditionEvaluationException or PolicyAssemblyException or GlossaryFormatException)
        {
            ErrorLog.Write("run", company.Id + ": " + ex.Message, ex);
            return new RunOutcome(false, ex.Message, null, null, "");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Usually a file from the last run is open (a policy in Word, the registers in Excel).
            ErrorLog.Write("run", company.Id + ": " + ex.Message, ex);
            return new RunOutcome(false,
                "Could not replace the last results. Close any of its files that are open (for example a policy in Word or registers.xlsx in Excel) and run again. " + ex.Message,
                null, null, "");
        }
    }

    public static string Export(StudyReport report, IReadOnlyList<TraceEntry> trace, string directory, string format, bool explanations)
    {
        Directory.CreateDirectory(directory);
        var edition = explanations ? PolicyEdition.Study : PolicyEdition.Clean;
        ReportWriter.Write(report, trace, directory, new HashSet<string>(StringComparer.Ordinal) { format }, edition);
        return directory;
    }

    private static string Edition(WorkspaceSettings settings) =>
        settings.Explanations ? PolicyEdition.Study : PolicyEdition.Clean;

    /// <summary>Latest results folder for a company: a policy pack, or the older specialist folder.</summary>
    public static string? FindResults(string outputFolder, string companyId)
    {
        if (!SafeId(companyId) || string.IsNullOrWhiteSpace(outputFolder) || !Directory.Exists(outputFolder))
            return null;

        string? best = null;
        var bestKey = "";
        foreach (var dir in Directory.EnumerateDirectories(outputFolder).OrderBy(path => path, StringComparer.Ordinal))
        {
            var run = RunJson(dir);
            if (run is null || !OwnedBy(run, companyId))
                continue;
            var key = File.GetLastWriteTimeUtc(run).Ticks.ToString("D19", CultureInfo.InvariantCulture) + "\u001f" + dir;
            if (best is null || string.CompareOrdinal(key, bestKey) > 0)
            {
                bestKey = key;
                best = dir;
            }
        }

        return best;
    }

    /// <summary>The start-here document when the folder is a pack, otherwise the folder itself.</summary>
    public static string? ResultsTarget(string outputFolder, string companyId)
    {
        var directory = FindResults(outputFolder, companyId);
        if (directory is null)
            return null;
        var start = Path.Combine(directory, "00 Start here.docx");
        return File.Exists(start) ? start : directory;
    }

    public static (StudyReport? Report, IReadOnlyList<TraceEntry>? Trace) ReadLast(string outputFolder, string companyId)
    {
        var run = RunJson(FindResults(outputFolder, companyId));
        if (run is null)
            return (null, null);
        try
        {
            var report = JsonSerializer.Deserialize<StudyReport>(File.ReadAllText(run), StudyJson.Options);
            IReadOnlyList<TraceEntry>? trace = null;
            var tracePath = Path.Combine(Path.GetDirectoryName(run) ?? "", "trace.json");
            if (File.Exists(tracePath))
                trace = JsonSerializer.Deserialize<List<TraceEntry>>(File.ReadAllText(tracePath), StudyJson.Options);
            return (report, trace);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static string WriteRun(WorkspaceSettings settings, ContentPack pack, Company company, DateOnly asOf, StudyResult result, IReadOnlySet<string> formats)
    {
        if (settings.SpecialistOnly && string.Equals(settings.Mode, "expert", StringComparison.Ordinal))
        {
            var directory = Path.Combine(Path.GetFullPath(settings.OutputFolder), company.Id);
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
            ReportWriter.Write(result.Report, result.Trace, directory, formats, Edition(settings));
            return directory;
        }

        var plain = StudyPipeline.AssemblePlain(pack, company, asOf);
        var glossary = GlossaryFile.Read(pack.RootPath);
        var packDirectory = Path.Combine(Path.GetFullPath(settings.OutputFolder), PackLayout.FolderName(result.Report.CompanyName, result.Report.AsOf));
        if (Directory.Exists(packDirectory))
            Directory.Delete(packDirectory, recursive: true);
        PackWriter.Write(result.Report, result.Trace, packDirectory, settings.Explanations, plain, glossary);
        return packDirectory;
    }

    private static string? RunJson(string? directory)
    {
        if (string.IsNullOrEmpty(directory))
            return null;
        var specialist = Path.Combine(directory, PackLayout.SpecialistFolder, "run.json");
        if (File.Exists(specialist))
            return specialist;
        var legacy = Path.Combine(directory, "run.json");
        return File.Exists(legacy) ? legacy : null;
    }

    private static bool OwnedBy(string runJson, string companyId)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(runJson));
            return document.RootElement.TryGetProperty("company_id", out var id) &&
                   string.Equals(id.GetString(), companyId, StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static string ValidateText(string contentFolder)
    {
        var writer = new StringWriter();
        ContentRunner.Validate(contentFolder, writer);
        return writer.ToString();
    }

    public static string Summary(StudyReport report)
    {
        var review = report.ReviewNeeds.ToString(CultureInfo.InvariantCulture);
        var systems = report.SystemCount.ToString(CultureInfo.InvariantCulture);
        var reviewText = report.ReviewNeeds == 1 ? "1 needs your review" : review + " need your review";
        return "Run finished. " + systems + " AI systems. " + reviewText + ".";
    }

    private static (string AsOf, int Prohibited, int High, int Review, bool Found) ReadSummary(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return ("", 0, 0, 0, false);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            return (
                root.TryGetProperty("as_of", out var asOf) ? asOf.GetString() ?? "" : "",
                Number(root, "tier_prohibited"),
                Number(root, "tier_high"),
                Number(root, "tier_review"),
                true);
        }
        catch (JsonException)
        {
            return ("", 0, 0, 0, false);
        }
    }

    private static int Number(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;

    private static (int Draft, int Verify) Counts(ContentPack pack)
    {
        var requirements = pack.Frameworks.SelectMany(bundle => bundle.Requirements).ToArray();
        var clauses = pack.Policies.SelectMany(policy => policy.Sections).SelectMany(section => section.Clauses).ToArray();
        var statuses = requirements.Select(item => item.Status)
            .Concat(pack.Controls.Select(item => item.Status))
            .Concat(pack.Mappings.Select(item => item.Status))
            .Concat(pack.Policies.Select(item => item.Status).Where(status => status.Length > 0))
            .Concat(clauses.Select(item => item.Status))
            .Concat(pack.Risks.Select(item => item.Status))
            .Concat(pack.Evidence.Select(item => item.Status));
        var draft = statuses.Count(status => status == Schema.Draft);
        var verify = 0;
        foreach (var bundle in pack.Frameworks)
        {
            verify += bundle.Timeline.Count(entry => entry.Verify);
            foreach (var requirement in bundle.Requirements)
                verify += (requirement.Verify ? 1 : 0) + requirement.Sources.Count(source => source.Verify);
        }

        foreach (var control in pack.Controls)
            verify += (control.Verify ? 1 : 0) + control.Sources.Count(source => source.Verify);
        verify += pack.Mappings.Count(mapping => mapping.Verify);
        foreach (var policy in pack.Policies)
        {
            if (policy.Verify)
                verify++;
            verify += policy.Sections.SelectMany(section => section.Clauses).Count(clause => clause.Verify);
        }

        foreach (var risk in pack.Risks)
            verify += (risk.Verify ? 1 : 0) + risk.Sources.Count(source => source.Verify);
        foreach (var item in pack.Evidence)
            verify += (item.Verify ? 1 : 0) + item.Sources.Count(source => source.Verify);
        return (draft, verify);
    }

    private static bool SafeId(string id) =>
        id.Length > 0 && id.IndexOfAny(['/', '\\', ':']) < 0 && id is not "." and not "..";

    private static string NextId(string folder, string stem)
    {
        var id = stem;
        var n = 2;
        while (File.Exists(Path.Combine(folder, id + ".yaml")) || File.Exists(Path.Combine(folder, id + ".yml")))
        {
            id = stem + "-" + n.ToString(CultureInfo.InvariantCulture);
            n++;
        }

        return id;
    }

    private static string ReplaceLine(string text, string key, string replacement)
    {
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith(key, StringComparison.Ordinal))
            {
                lines[i] = replacement;
                break;
            }
        }

        return string.Join(newline, lines);
    }
}
