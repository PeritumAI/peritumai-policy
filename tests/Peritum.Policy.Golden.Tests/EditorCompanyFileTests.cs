using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Pipeline;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Golden.Tests;

/// <summary>
/// Regressions from the first study company made in the desktop app (Calisi Hotel, 2026-10-09):
/// an id with a space, laws listed as voluntary frameworks, and an empty list the editor left out of the file,
/// which stopped the run with "reads missing fact 'org.data.data_subjects_in'".
/// </summary>
public class EditorCompanyFileTests
{
    private const string Hotel = """
        id: "Calisi Hotel"
        name: "Calisi Hotel"
        fictional: true
        profile:
          hq_country: "RS"
          employees: 40
          annual_turnover_eur: 20000000
          balance_sheet_eur: 9000000
          sectors: ["hospitality"]
          markets: ["EU", "UK"]
          establishments: ["RS"]
          public_body: false
          provides_public_service: false
          financial_entity_type: "none"
          data:
            personal_data: true
            special_category: false
            children: true
          risk_appetite: "moderate"
          voluntary_frameworks: ["euaia", "iso27001", "gdpr"]
          roles:
            executive_owner: "General Manager"
            ai_governance_lead: "General Manager"
            dpo: "External DPO"
            ciso: "IT Manager"
        ai_systems: []
        controls:
          default: "none"
        risk_overrides: []
        """;

    [Fact]
    public void Validator_explains_a_bad_id_and_laws_listed_as_voluntary()
    {
        var (pack, company) = Load(Hotel);
        var messages = CompanyValidator.Validate(company, pack, "companies/hotel.yaml").Select(item => item.Message).ToArray();

        Assert.Contains(messages, message => message.Contains("'Calisi Hotel' must use lowercase letters", StringComparison.Ordinal) && message.Contains("'calisi-hotel'", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.StartsWith("'euaia' is a law, not a voluntary framework", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.StartsWith("'gdpr' is a law, not a voluntary framework", StringComparison.Ordinal));
        Assert.DoesNotContain(messages, message => message.Contains("iso27001", StringComparison.Ordinal));
    }

    [Fact]
    public void A_list_left_out_of_the_file_runs_as_an_empty_list()
    {
        var fixedHotel = Hotel
            .Replace("id: \"Calisi Hotel\"", "id: \"calisi-hotel\"", StringComparison.Ordinal)
            .Replace("[\"euaia\", \"iso27001\", \"gdpr\"]", "[\"iso27001\"]", StringComparison.Ordinal);
        var (pack, company) = Load(fixedHotel);

        Assert.Empty(CompanyValidator.Validate(company, pack, "companies/hotel.yaml"));
        Assert.Empty(CompanyValidator.ReadyToRun(company, pack, "companies/hotel.yaml"));
        var report = StudyPipeline.Run(pack, company, new DateOnly(2026, 10, 9)).Report;
        Assert.NotNull(report);

        var applicability = Assert.Single(report.Frameworks, item => item.Id == "nis2");
        Assert.Equal("not_applicable", applicability.Result);
    }

    [Fact]
    public void Ready_to_run_names_each_missing_answer()
    {
        var unfinished = Hotel
            .Replace("id: \"Calisi Hotel\"", "id: \"calisi-hotel\"", StringComparison.Ordinal)
            .Replace("  public_body: false\n", "", StringComparison.Ordinal)
            .Replace("  risk_appetite: \"moderate\"\n", "", StringComparison.Ordinal)
            .Replace("    dpo: \"External DPO\"\n", "", StringComparison.Ordinal);
        var (pack, company) = Load(unfinished);
        var messages = CompanyValidator.ReadyToRun(company, pack, "companies/hotel.yaml").Select(item => item.Message).ToArray();

        Assert.Contains("'public_body' has no answer. Choose yes or no.", messages);
        Assert.Contains("'risk_appetite' has no answer. Choose one value from 'risk_appetite'.", messages);
        Assert.Contains("Role 'dpo' has no name. Name the person or team, for example 'External DPO'.", messages);
    }

    private static (ContentPack Pack, Company Company) Load(string yaml)
    {
        var (pack, loadErrors) = ContentLoader.Load(RepoContent());
        Assert.Empty(loadErrors);
        var parseErrors = new List<ValidationError>();
        var company = CompanyParser.Parse(yaml.Replace("\r\n", "\n", StringComparison.Ordinal), "companies/hotel.yaml", parseErrors);
        Assert.Empty(parseErrors);
        return (pack, company);
    }

    private static string RepoContent()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "pack.yaml")))
                return Path.Combine(dir.FullName, "content");
            dir = dir.Parent;
        }

        throw new InvalidOperationException("content/pack.yaml was not found.");
    }
}
