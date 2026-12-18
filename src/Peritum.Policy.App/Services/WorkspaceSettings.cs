using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Peritum.Policy.Content;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.App.Services;

public sealed class WorkspaceSettings
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [JsonIgnore]
    public string FilePath { get; set; } = "";

    public string CompaniesFolder { get; set; } = "";
    public string OutputFolder { get; set; } = "";
    public string ContentFolder { get; set; } = "";
    public string AsOfMode { get; set; } = "today";
    public string FixedAsOf { get; set; } = "2026-10-01";
    public string ReviewerInitials { get; set; } = "";
    public string Theme { get; set; } = "system";

    /// <summary>simple or expert. A new settings file is simple. An existing file with no mode stays expert.</summary>
    public string Mode { get; set; } = "simple";

    public bool Explanations { get; set; } = true;

    /// <summary>Expert mode can write the specialist folder only. Simple mode always writes the policy pack.</summary>
    public bool SpecialistOnly { get; set; }
    public bool WriteDocx { get; set; } = true;
    public bool WriteXlsx { get; set; } = true;
    public bool WriteHtml { get; set; } = true;
    public bool WriteJson { get; set; } = true;
    public bool WriteMarkdown { get; set; } = true;

    public static string DefaultPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PeritumAI Policy", "settings.json");

    public static WorkspaceSettings Load(string? path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultPath() : path;
        var discovered = Discover();
        discovered.FilePath = file;
        if (!File.Exists(file))
        {
            discovered.Mode = "simple";
            discovered.Explanations = true;
            return discovered;
        }

        try
        {
            var text = File.ReadAllText(file);
            var saved = JsonSerializer.Deserialize<WorkspaceSettings>(text, Json);
            if (saved is null)
            {
                discovered.Mode = "expert";
                return discovered;
            }

            saved.FilePath = file;
            if (string.IsNullOrWhiteSpace(saved.ContentFolder))
                saved.ContentFolder = discovered.ContentFolder;
            if (string.IsNullOrWhiteSpace(saved.CompaniesFolder))
                saved.CompaniesFolder = discovered.CompaniesFolder;
            if (string.IsNullOrWhiteSpace(saved.OutputFolder))
                saved.OutputFolder = discovered.OutputFolder;
            if (string.IsNullOrWhiteSpace(saved.AsOfMode))
                saved.AsOfMode = "today";
            if (string.IsNullOrWhiteSpace(saved.Theme))
                saved.Theme = "system";
            saved.Mode = ReadMode(text);
            saved.Explanations = ReadExplanations(text);
            return saved;
        }
        catch (JsonException)
        {
            discovered.Mode = "expert";
            return discovered;
        }
    }

    public void Save()
    {
        if (string.IsNullOrWhiteSpace(FilePath))
            return;
        var folder = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json) + "\n");
    }

    public HashSet<string> Formats()
    {
        var formats = new HashSet<string>(StringComparer.Ordinal);
        if (WriteDocx)
            formats.Add("docx");
        if (WriteXlsx)
            formats.Add("xlsx");
        if (WriteHtml)
            formats.Add("html");
        if (WriteJson)
            formats.Add("json");
        if (WriteMarkdown)
            formats.Add("md");
        return formats;
    }

    public bool TryAsOf(out DateOnly date, out string error)
    {
        if (!string.Equals(AsOfMode, "fixed", StringComparison.Ordinal))
        {
            date = DateOnly.FromDateTime(DateTime.Today);
            error = "";
            return true;
        }

        if (IsoDate.TryParse(FixedAsOf.Trim(), out date))
        {
            error = "";
            return true;
        }

        error = "The fixed as-of date must be YYYY-MM-DD.";
        date = default;
        return false;
    }

    private static string ReadMode(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("mode", out var value) || value.ValueKind != JsonValueKind.String)
                return "expert";
            var mode = value.GetString();
            return mode is "simple" or "expert" ? mode : "expert";
        }
        catch (JsonException)
        {
            return "expert";
        }
    }

    private static bool ReadExplanations(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("explanations", out var value))
                return true;
            return value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => true
            };
        }
        catch (JsonException)
        {
            return true;
        }
    }

    private static WorkspaceSettings Discover() =>
        Discover(AppContext.BaseDirectory, Directory.GetCurrentDirectory(),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));

    /// <summary>
    /// A repo checkout keeps companies/ and out/ next to content/. An installed copy has content/ next to the exe,
    /// so user files go to Documents\PeritumAI Policy instead: an update or uninstall never touches them.
    /// </summary>
    public static WorkspaceSettings Discover(string baseDirectory, string currentDirectory, string documentsFolder)
    {
        var content = ContentPaths.Resolve(null, baseDirectory)
            ?? ContentPaths.Resolve(null, currentDirectory);
        var root = content is null ? "" : Directory.GetParent(content)?.FullName ?? "";
        if (root.Length > 0 && documentsFolder.Length > 0 && SameFolder(root, baseDirectory))
        {
            var home = Path.Combine(documentsFolder, "PeritumAI Policy");
            var companies = Path.Combine(home, "Companies");
            SeedTemplate(Path.Combine(root, "companies", "_template.yaml"), companies);
            return new WorkspaceSettings
            {
                ContentFolder = content!,
                CompaniesFolder = companies,
                OutputFolder = Path.Combine(home, "Output")
            };
        }

        return new WorkspaceSettings
        {
            ContentFolder = content ?? "",
            CompaniesFolder = root.Length == 0 ? "" : Path.Combine(root, "companies"),
            OutputFolder = root.Length == 0 ? "" : Path.Combine(root, "out")
        };
    }

    private static bool SameFolder(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    /// <summary>Copies the shipped company template once, so New company works on a fresh install. Never throws.</summary>
    private static void SeedTemplate(string template, string companiesFolder)
    {
        try
        {
            var target = Path.Combine(companiesFolder, "_template.yaml");
            if (!File.Exists(template) || File.Exists(target))
                return;
            Directory.CreateDirectory(companiesFolder);
            File.Copy(template, target);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
