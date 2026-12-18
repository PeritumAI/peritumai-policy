using Peritum.Policy.Content.Hashing;

namespace Peritum.Policy.Core.Tests;

public class PackHasherTests
{
    [Fact]
    public void Hash_is_stable_across_line_endings_and_file_order()
    {
        using var temp = new TempFolder();
        var crlf = TempTree(temp, ("b.yaml", "id: one\r\nname: A\r\n"), ("sub/a.yaml", "x: 1\r"));
        var lf = TempTree(temp, ("sub/a.yaml", "x: 1\n"), ("b.yaml", "id: one\nname: A\n"));
        var changed = TempTree(temp, ("b.yaml", "id: two\nname: A\n"), ("sub/a.yaml", "x: 1\n"));

        var left = PackHasher.Compute(crlf);
        var right = PackHasher.Compute(lf);

        Assert.Equal(64, left.Length);
        Assert.Equal(left, right);
        Assert.Matches("^[0-9a-f]{64}$", left);
        Assert.NotEqual(left, PackHasher.Compute(changed));
    }

    private static string TempTree(TempFolder temp, params (string Path, string Text)[] files)
    {
        var root = Path.Combine(temp.Path, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        foreach (var (relative, text) in files)
        {
            var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }

        return root;
    }
}
