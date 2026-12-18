using System.Text.RegularExpressions;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Validation;

namespace Peritum.Policy.Content.Tests;

public class PlainClauseTests
{
    private static readonly string[] GlossaryTerms =
    [
        "AI literacy",
        "DPIA",
        "FRIA",
        "SoA",
        "control",
        "deployer",
        "evidence",
        "framework",
        "high-risk AI system",
        "human oversight",
        "provider",
        "requirement",
        "residual risk",
        "risk appetite",
        "risk register",
    ];

    [Fact]
    public void Every_pol_ai_clause_has_plain_text_that_validates()
    {
        var (pack, loadErrors) = ContentLoader.Load(RepoContent());
        Assert.Empty(loadErrors);
        Assert.Empty(ContentValidator.Validate(pack));

        var clauses = pack.Policies
            .Where(policy => policy.Id.StartsWith("POL-AI-", StringComparison.Ordinal))
            .SelectMany(policy => policy.Sections)
            .SelectMany(section => section.Clauses)
            .OrderBy(clause => clause.Id, StringComparer.Ordinal)
            .ToArray();

        Assert.NotEmpty(clauses);
        Assert.All(clauses, clause =>
        {
            Assert.False(string.IsNullOrWhiteSpace(clause.Plain), clause.Id);
            Assert.DoesNotMatch(Shall, clause.Plain);
        });
    }

    [Fact]
    public void Glossary_loads_into_the_pack_and_covers_the_simple_mode_terms()
    {
        var (pack, loadErrors) = ContentLoader.Load(RepoContent());
        Assert.Empty(loadErrors);
        Assert.Empty(ContentValidator.Validate(pack));

        Assert.Equal(GlossaryTerms, pack.Glossary.Select(item => item.Term).ToArray());
        Assert.All(pack.Glossary, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Definition));
            Assert.False(string.IsNullOrWhiteSpace(item.Source));
            Assert.Matches(OneSentence, item.Definition);
        });
    }

    [Fact]
    public void A_broken_glossary_is_a_load_error()
    {
        using var temp = new TempFolder();
        var root = temp.Path;
        {
            File.WriteAllText(Path.Combine(root, "glossary.yaml"), """
                - term: control
                  definition: A control is a safeguard.
                  source: NIST SP 800-53 Rev. 5
                - term: control
                  definition: Another line.
                  source: NIST SP 800-53 Rev. 5
                """);

            var (pack, errors) = ContentLoader.Load(root);

            Assert.Empty(pack.Glossary);
            Assert.Contains(errors, error => error.File == "glossary.yaml" && error.Message.Contains("duplicate term 'control'", StringComparison.Ordinal));
        }
    }

    private static readonly Regex Shall = new(@"\bshall\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex OneSentence = new(@"^[^.!?]+[.]$", RegexOptions.CultureInvariant);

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
