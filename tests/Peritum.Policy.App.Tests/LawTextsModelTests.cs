using Peritum.Policy.App.ViewModels;
using Peritum.Policy.Content.Loading;

namespace Peritum.Policy.App.Tests;

/// <summary>Backlog B2: Library › Law texts reads the imported official texts offline.</summary>
public class LawTextsModelTests
{
    [Fact]
    public void Opens_the_unit_a_requirement_quotes()
    {
        var model = Loaded();

        Assert.True(model.Open("euaia:art-26-1"));

        Assert.Equal("euaia", model.SelectedSource?.Id);
        Assert.Equal("Article 26(1) · Obligations of deployers of high-risk AI systems", model.DetailTitle);
        Assert.StartsWith("1. Deployers of high-risk AI systems shall take appropriate technical and organisational measures", model.DetailText, StringComparison.Ordinal);
        Assert.Contains(model.QuotedBy, link => link.Id == "euaia:art-26");
        Assert.Contains("Official Journal", model.Attribution, StringComparison.Ordinal);
    }

    [Fact]
    public void A_point_shows_its_paragraph_opening_words()
    {
        var model = Loaded();

        Assert.True(model.Open("gdpr:art-5-1-a"));

        Assert.StartsWith("1. Personal data shall be:\n(a) processed lawfully, fairly and in a transparent manner", model.DetailText, StringComparison.Ordinal);
    }

    [Fact]
    public void Browsing_lists_articles_and_search_finds_paragraphs()
    {
        var model = Loaded();
        model.SelectedSource = model.Sources.Single(item => item.Id == "euaia");

        Assert.Contains(model.Units, row => row.Id == "art-50" && row.Label == "Article 50");
        Assert.DoesNotContain(model.Units, row => row.Unit.Kind == "paragraph");

        model.Search = "deep fake";
        Assert.Contains(model.Units, row => row.Id == "art-50-4" && row.Label == "Article 50(4)");
    }

    [Fact]
    public void Nist_subcategories_show_their_implementation_examples()
    {
        var model = Loaded();

        Assert.True(model.Open("nist-csf-2:GV.OC-01"));

        Assert.StartsWith("The organizational mission is understood and informs cybersecurity risk management", model.DetailText, StringComparison.Ordinal);
        Assert.Contains("Implementation example GV.OC-01.001:", model.DetailText, StringComparison.Ordinal);
        Assert.Contains("public domain", model.Attribution.Replace("not subject to copyright protection", "public domain", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    private static LawTextsModel Loaded()
    {
        var (pack, errors) = ContentLoader.Load(Path.Combine(Repo.Root(), "content"));
        Assert.Empty(errors);
        var model = new LawTextsModel();
        model.Load(pack);
        return model;
    }
}
