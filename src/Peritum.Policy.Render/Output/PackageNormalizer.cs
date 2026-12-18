using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Peritum.Policy.Render.Output;

public static class PackageNormalizer
{
    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly Regex RelationshipTag = new("<Relationship\\b[^>]*/>", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex Attribute = new("\\b(Type|Target|Id)=\"([^\"]*)\"", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static byte[] Normalize(byte[] package, DateTime stamp)
    {
        var entries = Read(package);
        entries = RenameCoreProperties(entries);
        entries = StabilizeRelationships(entries);
        return Write(entries, stamp);
    }

    private static Dictionary<string, byte[]> Read(byte[] package)
    {
        var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using var input = new MemoryStream(package);
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            using var source = entry.Open();
            using var copy = new MemoryStream();
            source.CopyTo(copy);
            entries[entry.FullName.Replace('\\', '/')] = copy.ToArray();
        }

        return entries;
    }

    private static Dictionary<string, byte[]> RenameCoreProperties(Dictionary<string, byte[]> entries)
    {
        string? current = null;
        foreach (var name in entries.Keys)
        {
            if (name.Contains("/core-properties/", StringComparison.Ordinal) && name.EndsWith(".psmdcp", StringComparison.Ordinal))
            {
                current = name;
                break;
            }
        }

        if (current is null)
            return entries;

        const string target = "docProps/core.xml";
        var renamed = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var pair in entries)
        {
            if (string.Equals(pair.Key, current, StringComparison.Ordinal))
            {
                renamed[target] = pair.Value;
                continue;
            }

            var text = Utf8.GetString(pair.Value);
            var updated = text.Replace("/" + current, "/" + target, StringComparison.Ordinal)
                .Replace(current, target, StringComparison.Ordinal);
            if (string.Equals(pair.Key, "[Content_Types].xml", StringComparison.Ordinal) &&
                updated.IndexOf("/docProps/core.xml", StringComparison.Ordinal) < 0)
            {
                const string over = "<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\" />";
                updated = updated.Replace("</Types>", over + "</Types>", StringComparison.Ordinal);
            }

            renamed[pair.Key] = Utf8.GetBytes(updated);
        }

        return renamed;
    }

    private static Dictionary<string, byte[]> StabilizeRelationships(Dictionary<string, byte[]> entries)
    {
        var result = new Dictionary<string, byte[]>(entries, StringComparer.Ordinal);
        foreach (var name in entries.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            if (!name.EndsWith(".rels", StringComparison.Ordinal))
                continue;

            var rels = Utf8.GetString(entries[name]);
            var found = new List<(string Type, string Target, string Id)>();
            foreach (Match match in RelationshipTag.Matches(rels))
            {
                string? type = null;
                string? target = null;
                string? id = null;
                foreach (Match attribute in Attribute.Matches(match.Value))
                {
                    switch (attribute.Groups[1].Value)
                    {
                        case "Type":
                            type = attribute.Groups[2].Value;
                            break;
                        case "Target":
                            target = attribute.Groups[2].Value;
                            break;
                        case "Id":
                            id = attribute.Groups[2].Value;
                            break;
                    }
                }

                if (type is null || target is null || id is null)
                    continue;
                found.Add((type, target, id));
            }

            found.Sort(static (left, right) =>
            {
                var byType = string.CompareOrdinal(left.Type, right.Type);
                if (byType != 0)
                    return byType;
                var byTarget = string.CompareOrdinal(left.Target, right.Target);
                return byTarget != 0 ? byTarget : string.CompareOrdinal(left.Id, right.Id);
            });

            var builder = new StringBuilder();
            builder.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            builder.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
            for (var index = 0; index < found.Count; index++)
            {
                var item = found[index];
                builder.Append("<Relationship Type=\"").Append(item.Type)
                    .Append("\" Target=\"").Append(item.Target)
                    .Append("\" Id=\"rId").Append(index + 1).Append("\" />");
            }

            builder.Append("</Relationships>");
            result[name] = Utf8.GetBytes(builder.ToString());

            var owner = OwnerPart(name);
            if (owner is null || !result.TryGetValue(owner, out var ownerBytes))
                continue;

            var ownerText = Utf8.GetString(ownerBytes);
            for (var index = 0; index < found.Count; index++)
            {
                var oldId = found[index].Id;
                var token = "@@REL" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "@@";
                ownerText = ownerText.Replace("r:id=\"" + oldId + "\"", "r:id=\"" + token + "\"", StringComparison.Ordinal);
                ownerText = ownerText.Replace("Id=\"" + oldId + "\"", "Id=\"" + token + "\"", StringComparison.Ordinal);
            }

            for (var index = 0; index < found.Count; index++)
            {
                var token = "@@REL" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "@@";
                ownerText = ownerText.Replace(token, "rId" + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            }

            result[owner] = Utf8.GetBytes(ownerText);
        }

        return result;
    }

    private static string? OwnerPart(string relsPath)
    {
        var slash = relsPath.LastIndexOf('/');
        if (slash < 0)
            return null;
        var folder = relsPath[..slash];
        if (!folder.EndsWith("/_rels", StringComparison.Ordinal))
            return null;
        var parent = folder[..^"/_rels".Length];
        var file = relsPath[(slash + 1)..];
        if (!file.EndsWith(".rels", StringComparison.Ordinal))
            return null;
        return parent + "/" + file[..^".rels".Length];
    }

    private static byte[] Write(Dictionary<string, byte[]> entries, DateTime stamp)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var when = new DateTimeOffset(DateTime.SpecifyKind(stamp, DateTimeKind.Utc));
            foreach (var name in entries.Keys.OrderBy(key => key == "[Content_Types].xml" ? "" : key, StringComparer.Ordinal))
            {
                var created = zip.CreateEntry(name, CompressionLevel.NoCompression);
                created.LastWriteTime = when;
                using var target = created.Open();
                target.Write(entries[name]);
            }
        }

        return output.ToArray();
    }
}
