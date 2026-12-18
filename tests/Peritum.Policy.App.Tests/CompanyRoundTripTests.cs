using Peritum.Policy.App.Services;
using Peritum.Policy.Content;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Validation;

namespace Peritum.Policy.App.Tests;

public class CompanyRoundTripTests
{
    [Fact]
    public void Writer_round_trips_the_testbed_company()
    {
        var root = Repo.Root();
        var (pack, errors) = ContentRunner.LoadAndValidate(Path.Combine(root, "content"));
        Assert.Empty(errors);
        var path = Path.Combine(root, "companies", "c00-testbed.yaml");
        var parsed = new List<Peritum.Policy.Core.Model.ValidationError>();
        var company = CompanyParser.Parse(File.ReadAllText(path), "companies/c00-testbed.yaml", parsed);
        Assert.Empty(parsed);

        var once = CompanyYaml.Write(company);
        var againErrors = new List<Peritum.Policy.Core.Model.ValidationError>();
        var again = CompanyParser.Parse(once, "mem.yaml", againErrors);
        Assert.Empty(againErrors);
        var twice = CompanyYaml.Write(again);
        Assert.Equal(once, twice);
        Assert.Empty(CompanyValidator.Validate(again, pack, "mem.yaml"));
        Assert.Contains("hire-rank", once, StringComparison.Ordinal);
        Assert.Contains("likelihood: 3", once, StringComparison.Ordinal);
    }

    [Fact]
    public void Review_patch_sets_status_without_dropping_other_fields()
    {
        using var temp = new TempFolder();
        {
            var path = Path.Combine(temp.Path, "item.yaml");
            File.WriteAllText(path, """
                - id: PAI-GOV-01
                  title: "Keep this title"
                  status: draft
                  verify: true
                  verify_note: "Keep this note"
                - id: PAI-GOV-02
                  title: "Leave this"
                  status: draft
                """);

            ReviewPatch.MarkReviewed(path, "id", "PAI-GOV-01", "DS", "2026-10-01");
            var text = File.ReadAllText(path);
            Assert.Contains("status: reviewed", text, StringComparison.Ordinal);
            Assert.Contains("reviewed_by: DS", text, StringComparison.Ordinal);
            Assert.Contains("reviewed_on: 2026-10-01", text, StringComparison.Ordinal);
            Assert.Contains("verify: true", text, StringComparison.Ordinal);
            Assert.Contains("Keep this title", text, StringComparison.Ordinal);
            Assert.Contains("Keep this note", text, StringComparison.Ordinal);
            Assert.Contains("id: PAI-GOV-02", text, StringComparison.Ordinal);
            Assert.Contains("Leave this", text, StringComparison.Ordinal);
            var second = text.Split("id: PAI-GOV-02", StringSplitOptions.None)[1];
            Assert.Contains("status: draft", second, StringComparison.Ordinal);
            Assert.DoesNotContain("reviewed_by", second, StringComparison.Ordinal);
        }
    }
}

static class Repo
{
    public static string Root()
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
