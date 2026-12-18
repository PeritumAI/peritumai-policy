using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Tests;

/// <summary>Backlog B2: quotes of public law come from the imported official text, word for word.</summary>
public class OfficialSourceTests
{
    [Fact]
    public void Eu_laws_have_imported_official_texts()
    {
        var pack = Load();
        foreach (var id in new[] { "euaia", "gdpr", "nis2", "dora" })
        {
            var source = Assert.Single(pack.Sources, item => item.Folder == id);
            Assert.NotEmpty(source.Units);
            Assert.Contains("European Union", source.Document.Attribution, StringComparison.Ordinal);
            Assert.Matches("^[0-9a-f]{64}$", source.Document.Sha256);
        }

        var euaia = pack.Sources.Single(item => item.Folder == "euaia");
        Assert.Contains("Official Journal", euaia.Document.Attribution, StringComparison.Ordinal);
        var deployers = euaia.Find("art-26-1");
        Assert.NotNull(deployers);
        Assert.StartsWith("1. Deployers of high-risk AI systems shall take appropriate technical and organisational measures", deployers.Text, StringComparison.Ordinal);
        Assert.Equal("1. The following AI practices shall be prohibited:", euaia.Find("art-5-1-f")?.Lead);
    }

    [Fact]
    public void Every_eu_law_quote_is_official_text()
    {
        var pack = Load();
        var errors = ContentValidator.Validate(pack).Where(item => item.Message.StartsWith("Quote is not in the official text", StringComparison.Ordinal));
        Assert.Empty(errors);
        foreach (var id in new[] { "euaia", "gdpr", "nis2", "dora" })
        {
            var framework = pack.Frameworks.Single(item => item.Framework.Id == id);
            Assert.All(framework.Requirements, requirement => Assert.False(string.IsNullOrWhiteSpace(requirement.Text), requirement.Id));
        }
    }

    [Fact]
    public void A_reworded_quote_is_rejected()
    {
        // The AI-drafted DORA Art. 5 quote dropped "in place" from "shall have in place". That is exactly what this rule catches.
        var pack = Load();
        var dora = pack.Frameworks.Single(item => item.Framework.Id == "dora");
        var reworded = dora.Requirements.Select(item => item.Id == "dora:art-5"
            ? item with { Text = "1. Financial entities shall have an internal governance and control framework that ensures an effective and prudent management of ICT risk." }
            : item).ToArray();
        var changed = pack with { Frameworks = pack.Frameworks.Select(item => item.Framework.Id == "dora" ? item with { Requirements = reworded } : item).ToArray() };

        var error = Assert.Single(ContentValidator.Validate(changed), item => item.Id == "dora:art-5");
        Assert.StartsWith("Quote is not in the official text of 'dora'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Straight_quote_marks_still_match_typographic_ones()
    {
        Assert.Equal(
            ContentValidator.QuoteText("(a) processed lawfully, fairly ('lawfulness')"),
            ContentValidator.QuoteText("(a)  processed lawfully, fairly (‘lawfulness’)"));
    }

    private static ContentPack Load()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "content", "pack.yaml")))
            dir = dir.Parent;
        var (pack, errors) = ContentLoader.Load(Path.Combine(dir!.FullName, "content"));
        Assert.Empty(errors);
        return pack;
    }
}
