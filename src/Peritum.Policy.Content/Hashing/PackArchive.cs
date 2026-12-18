using System.IO.Compression;
using System.Text;
using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Stats;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Hashing;

/// <summary>
/// Writes packs/&lt;id&gt;-&lt;version&gt;.zip and a sibling .sha256 file.
/// The sha256 file is the content hash from SPEC §9 (the same hash stored in run.json), not a digest of the zip bytes.
/// Zip entries are sorted, stored with LF line endings, and stamped 1980-01-01 so the archive does not depend on the clock.
/// </summary>
public static class PackArchive
{
    private static readonly DateTimeOffset Stamp = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static int Write(string contentDirectory, string packsDirectory, TextWriter writer)
    {
        if (!Directory.Exists(contentDirectory))
        {
            writer.WriteLine("content pack not found (no content/pack.yaml).");
            return 1;
        }

        var (pack, loadErrors) = ContentLoader.Load(contentDirectory);
        var errors = new List<ValidationError>(loadErrors);
        errors.AddRange(ContentValidator.Validate(pack));
        errors = ContentValidator.Sort(errors).ToList();
        if (errors.Count > 0)
        {
            writer.Write(PackStats.FormatValidation(pack, errors));
            return 1;
        }

        if (!SafeName(pack.Info.Id) || !SafeName(pack.Info.Version))
        {
            writer.WriteLine("Pack id and version must be a single path segment.");
            return 1;
        }

        Directory.CreateDirectory(packsDirectory);
        var stem = pack.Info.Id + "-" + pack.Info.Version;
        var zipPath = Path.Combine(packsDirectory, stem + ".zip");
        var hashPath = Path.Combine(packsDirectory, stem + ".sha256");
        WriteZip(contentDirectory, zipPath);
        File.WriteAllText(hashPath, pack.Hash + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        writer.WriteLine("pack: " + pack.Info.Id + " " + pack.Info.Version);
        writer.WriteLine("hash: " + pack.Hash);
        writer.WriteLine("zip: " + zipPath);
        writer.WriteLine("sha256: " + hashPath);
        return 0;
    }

    public static void WriteZip(string contentDirectory, string zipPath)
    {
        var root = Path.GetFullPath(contentDirectory);
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        if (File.Exists(zipPath))
            File.Delete(zipPath);

        using var stream = new FileStream(zipPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: false);
        foreach (var relative in files)
        {
            var entry = archive.CreateEntry(relative, CompressionLevel.NoCompression);
            entry.LastWriteTime = Stamp;
            var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            using var entryStream = entry.Open();
            var bytes = PackHasher.NormalizeNewlines(File.ReadAllBytes(full));
            entryStream.Write(bytes, 0, bytes.Length);
        }
    }

    private static bool SafeName(string value) =>
        value.Length > 0 && value.IndexOfAny(['/', '\\', ':']) < 0 && value is not "." and not "..";
}
