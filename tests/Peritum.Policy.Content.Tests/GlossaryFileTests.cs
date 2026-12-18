using Peritum.Policy.Content.Loading;

namespace Peritum.Policy.Content.Tests;

public class GlossaryFileTests
{
    [Fact]
    public void A_missing_file_is_an_empty_glossary()
    {
        using var temp = new TempFolder();
        var root = temp.Path;
        Assert.Empty(GlossaryFile.Read(root));
    }

    [Fact]
    public void Terms_load_and_sort_by_term()
    {
        using var temp = new TempFolder();
        var root = temp.Path;
        {
            File.WriteAllText(Path.Combine(root, "glossary.yaml"), """
                terms:
                  - term: risk register
                    definition: The risk register is the list of risks you track.
                    source: Peritum
                  - term: control
                    definition: A control is a measure you keep in place.
                    source: NIST CSF 2.0
                """);

            var terms = GlossaryFile.Read(root);

            Assert.Equal(["control", "risk register"], terms.Select(term => term.Term).ToArray());
            Assert.Equal("A control is a measure you keep in place.", terms[0].Definition);
            Assert.Equal("NIST CSF 2.0", terms[0].Source);
        }
    }

    [Fact]
    public void A_duplicate_term_is_rejected()
    {
        using var temp = new TempFolder();
        var root = temp.Path;
        {
            File.WriteAllText(Path.Combine(root, "glossary.yaml"), """
                - term: control
                  definition: A control is a measure you keep in place.
                  source: NIST CSF 2.0
                - term: control
                  definition: Another line.
                  source: NIST CSF 2.0
                """);

            var error = Assert.Throws<GlossaryFormatException>(() => GlossaryFile.Read(root));
            Assert.Contains("duplicate term 'control'", error.Message, StringComparison.Ordinal);
        }
    }
}
