using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Markdown;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Tests;

public class FactAndMarkdownTests
{
    [Fact]
    public void Resolver_reads_org_and_system_paths_including_lists()
    {
        var company = new Company
        {
            Id = "example-co",
            Name = "Example Co GmbH",
            Profile = new CompanyProfile
            {
                Markets = ["EU", "US-NY"],
                Employees = 120,
                Roles = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["dpo"] = "External DPO",
                },
            },
            AiSystems =
            [
                new AiSystem
                {
                    Id = "cv-ranker",
                    AnnexIii = ["employment_recruitment"],
                    Art63DerogationClaimed = false,
                    Vendor = null,
                },
            ],
        };

        var bag = FactResolver.ResolveSystem(company, company.AiSystems[0]);
        var contains = new FactCondition("system.annex_iii", ConditionOperator.Contains, [new StringScalar("employment_recruitment")]);
        var markets = new FactCondition("org.markets", ConditionOperator.Contains, [new StringScalar("US-NY")]);
        var employees = new FactCondition("org.employees", ConditionOperator.Gte, [new NumberScalar(100)]);
        var derogation = new FactCondition("system.art6_3_derogation_claimed", ConditionOperator.Eq, [new BoolScalar(false)]);

        Assert.True(ConditionEvaluator.Evaluate(contains, bag).Result);
        Assert.True(ConditionEvaluator.Evaluate(markets, bag).Result);
        Assert.True(ConditionEvaluator.Evaluate(employees, bag).Result);
        Assert.True(ConditionEvaluator.Evaluate(derogation, bag).Result);
        Assert.False(bag.TryGet("system.vendor", out _));
        Assert.True(ConditionEvaluator.Evaluate(
            new FactCondition("system.vendor", ConditionOperator.Exists, [new BoolScalar(false)]),
            bag).Result);
        Assert.Equal("External DPO", ((StringFact)Value(bag, "org.roles.dpo")).Value);
    }

    [Fact]
    public void Omitted_lists_resolve_as_empty_lists()
    {
        // An editor drops an empty list when it saves, so a missing list means "none recorded".
        var omitted = FactResolver.ResolveOrganisation(new Company { Id = "a", Name = "A", Profile = new CompanyProfile() });
        Assert.True(omitted.TryGet("org.sectors", out var omittedSectors));
        Assert.Empty(((ListFact)omittedSectors!).Items);
        Assert.True(omitted.TryGet("org.data.data_subjects_in", out _));

        var empty = FactResolver.ResolveOrganisation(new Company
        {
            Id = "a",
            Name = "A",
            Profile = new CompanyProfile { Sectors = [] },
        });
        Assert.True(empty.TryGet("org.sectors", out var sectors));
        Assert.IsType<ListFact>(sectors);
        Assert.Empty(((ListFact)omittedSectors!).Items);
    }

    [Fact]
    public void Markdown_subset_accepts_paragraphs_lists_bold_and_italic()
    {
        const string text = """
            This policy sets the rules for how {{org.name}} staff use AI tools.

            Staff must follow **this** and *that*.

            - first
            - second

            1. one
            1. two
            """;

        Assert.Empty(MarkdownSubset.Validate(text));
    }

    [Theory]
    [InlineData("# Title")]
    [InlineData("See [the site](https://example.test).")]
    [InlineData("Use `code`.")]
    [InlineData("* star item")]
    [InlineData("+ plus item")]
    [InlineData("1) paren item")]
    [InlineData("> quoted")]
    public void Markdown_subset_rejects_other_constructs(string text)
    {
        Assert.NotEmpty(MarkdownSubset.Validate(text));
    }

    private static FactValue Value(FactBag bag, string path)
    {
        Assert.True(bag.TryGet(path, out var value));
        return value!;
    }
}
