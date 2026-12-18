using Peritum.Policy.App.Services;
using Peritum.Policy.Content.Loading;

namespace Peritum.Policy.App.Tests;

/// <summary>
/// 2026-10-19: a run replaces the last results, so a policy left open in Word made Run fail with an unexplained error.
/// It must fail with a plain message and write the details to the error log.
/// </summary>
public class RunLockedOutputTests
{
    [Fact]
    public void A_file_open_from_the_last_run_gives_a_plain_message_and_a_log_entry()
    {
        var root = Repo.Root();
        using var temp = new TempFolder();
        ErrorLog.PathName = Path.Combine(temp.Path, "errors.log");
        var settings = new WorkspaceSettings
        {
            ContentFolder = Path.Combine(root, "content"),
            CompaniesFolder = Path.Combine(root, "companies"),
            OutputFolder = Path.Combine(temp.Path, "out"),
            AsOfMode = "fixed",
            FixedAsOf = "2026-10-01",
            ReviewerInitials = "DS",
        };
        var (pack, errors) = ContentLoader.Load(settings.ContentFolder);
        Assert.Empty(errors);
        var parse = new List<Peritum.Policy.Core.Model.ValidationError>();
        var company = CompanyParser.Parse(File.ReadAllText(Path.Combine(root, "companies", "c00-testbed.yaml")), "companies/c00-testbed.yaml", parse);
        Assert.Empty(parse);

        var first = StudyService.Run(settings, company, pack);
        Assert.True(first.Ok, first.Message);
        var policy = Directory.GetFiles(Path.Combine(first.Directory, "Details for specialists", "policies"), "*.docx").First();

        using (new FileStream(policy, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var second = StudyService.Run(settings, company, pack);
            Assert.False(second.Ok);
            Assert.StartsWith("Could not replace the last results. Close any of its files that are open", second.Message, StringComparison.Ordinal);
        }

        Assert.Contains("[run] c00-testbed:", File.ReadAllText(ErrorLog.PathName), StringComparison.Ordinal);
        var third = StudyService.Run(settings, company, pack);
        Assert.True(third.Ok, third.Message);
    }
}
