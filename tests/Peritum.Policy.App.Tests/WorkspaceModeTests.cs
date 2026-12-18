using System.IO.Compression;
using System.Text.Json;
using Peritum.Policy.App.Services;
using Peritum.Policy.Content.Loading;

namespace Peritum.Policy.App.Tests;

public class WorkspaceModeTests
{
    [Fact]
    public void A_new_settings_file_is_simple_with_explanations_on()
    {
        using var temp = new TempFolder();
        var path = Path.Combine(temp.Path, "settings.json");
        var loaded = WorkspaceSettings.Load(path);
        Assert.Equal("simple", loaded.Mode);
        Assert.True(loaded.Explanations);
        Assert.Equal(path, loaded.FilePath);
    }

    [Fact]
    public void An_existing_settings_file_without_mode_stays_expert()
    {
        using var temp = new TempFolder();
        var path = Write(temp, """
            {
              "theme": "dark",
              "companies_folder": "C:\\companies"
            }
            """);
        var loaded = WorkspaceSettings.Load(path);
        Assert.Equal("expert", loaded.Mode);
        Assert.True(loaded.Explanations);
        Assert.Equal("dark", loaded.Theme);
        Assert.Equal("C:\\companies", loaded.CompaniesFolder);
    }

    [Fact]
    public void Mode_and_explanations_round_trip()
    {
        using var temp = new TempFolder();
        var path = Path.Combine(temp.Path, "settings.json");
        var settings = WorkspaceSettings.Load(path);
        settings.Mode = "expert";
        settings.Explanations = false;
        settings.SpecialistOnly = true;
        settings.Save();

        var again = WorkspaceSettings.Load(path);
        Assert.Equal("expert", again.Mode);
        Assert.False(again.Explanations);
        Assert.True(again.SpecialistOnly);

        again.Mode = "simple";
        again.Explanations = true;
        again.Save();
        var simple = WorkspaceSettings.Load(path);
        Assert.Equal("simple", simple.Mode);
        Assert.True(simple.Explanations);
    }

    [Fact]
    public void An_unknown_mode_on_an_existing_file_stays_expert()
    {
        using var temp = new TempFolder();
        var path = Write(temp, """
            {
              "mode": "nope",
              "explanations": false
            }
            """);
        var loaded = WorkspaceSettings.Load(path);
        Assert.Equal("expert", loaded.Mode);
        Assert.False(loaded.Explanations);
    }

    [Fact]
    public void Run_writes_the_study_edition_when_explanations_are_on_and_the_clean_edition_when_off()
    {
        var root = Repo.Root();
        using var temp = new TempFolder();
        var settings = new WorkspaceSettings
        {
            ContentFolder = Path.Combine(root, "content"),
            CompaniesFolder = Path.Combine(root, "companies"),
            OutputFolder = Path.Combine(temp.Path, "out"),
            AsOfMode = "fixed",
            FixedAsOf = "2026-10-01",
            Explanations = true
        };
        var (pack, errors) = ContentLoader.Load(settings.ContentFolder);
        Assert.Empty(errors);
        var parse = new List<Peritum.Policy.Core.Model.ValidationError>();
        var company = CompanyParser.Parse(File.ReadAllText(Path.Combine(root, "companies", "c00-testbed.yaml")), "companies/c00-testbed.yaml", parse);
        Assert.Empty(parse);

        var study = StudyService.Run(settings, company, pack);
        Assert.True(study.Ok, study.Message);
        Assert.EndsWith("00 Start here.docx", StudyService.ResultsTarget(settings.OutputFolder, company.Id), StringComparison.Ordinal);
        Assert.Contains("Implements:", ReadPolicies(study.Directory), StringComparison.Ordinal);
        Assert.Contains("Why this applies to you", ReadDocument(Path.Combine(study.Directory, "01 AI Policy.docx")), StringComparison.Ordinal);

        settings.Explanations = false;
        var clean = StudyService.Run(settings, company, pack);
        Assert.True(clean.Ok, clean.Message);
        Assert.DoesNotContain("Implements:", ReadPolicies(clean.Directory), StringComparison.Ordinal);
        Assert.DoesNotContain("Why this applies to you", ReadDocument(Path.Combine(clean.Directory, "01 AI Policy.docx")), StringComparison.Ordinal);
    }

    private static string Write(TempFolder temp, string json)
    {
        var path = Path.Combine(temp.Path, "settings.json");
        File.WriteAllText(path, json);
        return path;
    }

    private static string ReadPolicies(string directory)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var file in Directory.GetFiles(Path.Combine(directory, "Details for specialists", "policies"), "*.docx"))
        {
            using var zip = ZipFile.OpenRead(file);
            var entry = zip.GetEntry("word/document.xml");
            if (entry is null)
                continue;
            using var reader = new StreamReader(entry.Open());
            builder.Append(reader.ReadToEnd());
        }

        return builder.ToString();
    }

    private static string ReadDocument(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var entry = zip.GetEntry("word/document.xml");
        Assert.NotNull(entry);
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }
}
