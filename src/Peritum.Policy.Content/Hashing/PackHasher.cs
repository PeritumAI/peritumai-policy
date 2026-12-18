using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Peritum.Policy.Content.Hashing;

/// <summary>
/// SHA-256 over the content tree. Paths use '/' and are sorted with ordinal comparison.
/// Each file contributes UTF-8(path), 0x00, content with CR and CRLF normalised to LF, 0x00.
/// </summary>
public static class PackHasher
{
    public static string Compute(string contentDirectory)
    {
        var root = Path.GetFullPath(contentDirectory);
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var relative in files)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(relative));
            hash.AppendData([0]);
            var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            hash.AppendData(NormalizeNewlines(File.ReadAllBytes(full)));
            hash.AppendData([0]);
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    public static byte[] NormalizeNewlines(ReadOnlySpan<byte> content)
    {
        var output = new List<byte>(content.Length);
        for (var i = 0; i < content.Length; i++)
        {
            if (content[i] == (byte)'\r')
            {
                output.Add((byte)'\n');
                if (i + 1 < content.Length && content[i + 1] == (byte)'\n')
                    i++;
            }
            else
            {
                output.Add(content[i]);
            }
        }

        return output.ToArray();
    }
}
