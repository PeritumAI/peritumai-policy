using Peritum.Policy.App.Services;

namespace Peritum.Policy.App.Tests;

public class InstalledLayoutTests
{
    [Fact]
    public void An_installed_copy_keeps_user_files_in_documents_and_seeds_the_template()
    {
        using var temp = new TempFolder();
        var root = temp.Path;
        var app = Path.Combine(root, "app");
        var documents = Path.Combine(root, "docs");
        {
            Directory.CreateDirectory(Path.Combine(app, "content"));
            File.WriteAllText(Path.Combine(app, "content", "pack.yaml"), "id: test\n");
            Directory.CreateDirectory(Path.Combine(app, "companies"));
            File.WriteAllText(Path.Combine(app, "companies", "_template.yaml"), "id: template\n");

            var settings = WorkspaceSettings.Discover(app + Path.DirectorySeparatorChar, root, documents);

            Assert.Equal(Path.Combine(app, "content"), settings.ContentFolder);
            Assert.Equal(Path.Combine(documents, "PeritumAI Policy", "Companies"), settings.CompaniesFolder);
            Assert.Equal(Path.Combine(documents, "PeritumAI Policy", "Output"), settings.OutputFolder);
            Assert.Equal("id: template\n", File.ReadAllText(Path.Combine(settings.CompaniesFolder, "_template.yaml")));

            File.WriteAllText(Path.Combine(settings.CompaniesFolder, "_template.yaml"), "id: edited\n");
            WorkspaceSettings.Discover(app, root, documents);
            Assert.Equal("id: edited\n", File.ReadAllText(Path.Combine(settings.CompaniesFolder, "_template.yaml")));
        }
    }

    [Fact]
    public void A_repo_checkout_keeps_companies_and_out_next_to_content()
    {
        using var temp = new TempFolder();
        var root = temp.Path;
        var bin = Path.Combine(root, "src", "App", "bin");
        var documents = Path.Combine(root, "docs");
        {
            Directory.CreateDirectory(Path.Combine(root, "content"));
            File.WriteAllText(Path.Combine(root, "content", "pack.yaml"), "id: test\n");
            Directory.CreateDirectory(bin);

            var settings = WorkspaceSettings.Discover(bin, bin, documents);

            Assert.Equal(Path.Combine(root, "content"), settings.ContentFolder);
            Assert.Equal(Path.Combine(root, "companies"), settings.CompaniesFolder);
            Assert.Equal(Path.Combine(root, "out"), settings.OutputFolder);
            Assert.False(Directory.Exists(documents));
        }
    }
}
