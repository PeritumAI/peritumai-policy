using System.Globalization;
using System.IO;
using System.Text;

namespace Peritum.Policy.App.Services;

/// <summary>
/// The only place the app writes content. It sets status, reviewed_by, and reviewed_on on one item.
/// </summary>
public static class ReviewPatch
{
    public static void MarkReviewed(string absolutePath, string idKey, string id, string reviewer, string date)
    {
        if (!File.Exists(absolutePath))
            throw new FileNotFoundException("Content file was not found.", absolutePath);
        if (reviewer.Trim().Length == 0)
            throw new InvalidOperationException("Reviewer initials are required.");
        if (date.Length != 10)
            throw new InvalidOperationException("Review date must be YYYY-MM-DD.");

        var original = File.ReadAllText(absolutePath);
        var newline = original.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = original.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal).Split('\n').ToList();
        if (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);

        var start = Find(lines, idKey, id);
        if (start < 0)
            throw new InvalidOperationException("Item '" + id + "' was not found in " + Path.GetFileName(absolutePath) + ".");

        var indent = Leading(lines[start]);
        var end = start + 1;
        while (end < lines.Count)
        {
            var line = lines[end];
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#'))
            {
                end++;
                continue;
            }

            if (Leading(line) <= indent)
                break;
            end++;
        }

        var statusAt = -1;
        var byAt = -1;
        var onAt = -1;
        for (var i = start + 1; i < end; i++)
        {
            var trimmed = lines[i].TrimStart();
            if (trimmed.StartsWith("status:", StringComparison.Ordinal))
                statusAt = i;
            else if (trimmed.StartsWith("reviewed_by:", StringComparison.Ordinal))
                byAt = i;
            else if (trimmed.StartsWith("reviewed_on:", StringComparison.Ordinal))
                onAt = i;
        }

        var pad = new string(' ', indent + 2);
        if (statusAt < 0)
        {
            lines.Insert(end, pad + "status: reviewed");
            end++;
            statusAt = end - 1;
        }
        else
        {
            lines[statusAt] = pad + "status: reviewed";
        }

        var byLine = pad + "reviewed_by: " + Quote(reviewer.Trim());
        var onLine = pad + "reviewed_on: " + date;
        if (byAt < 0)
        {
            lines.Insert(statusAt + 1, byLine);
            if (onAt > statusAt)
                onAt++;
            statusAt++;
            byAt = statusAt;
        }
        else
        {
            lines[byAt] = byLine;
        }

        if (onAt < 0)
            lines.Insert(Math.Max(byAt, statusAt) + 1, onLine);
        else
            lines[onAt] = onLine;

        var text = string.Join(newline, lines) + newline;
        File.WriteAllText(absolutePath, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static int Find(List<string> lines, string key, string id)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            if (Matches(lines[i], key, id))
                return i;
        }

        return -1;
    }

    private static bool Matches(string line, string key, string id)
    {
        var trim = line.Trim();
        if (trim.StartsWith("- ", StringComparison.Ordinal))
            trim = trim[2..].TrimStart();
        var prefix = key + ":";
        if (!trim.StartsWith(prefix, StringComparison.Ordinal))
            return false;
        var value = trim[prefix.Length..].Trim().Trim('"');
        return string.Equals(value, id, StringComparison.Ordinal);
    }

    private static int Leading(string line)
    {
        var count = 0;
        while (count < line.Length && line[count] == ' ')
            count++;
        return count;
    }

    private static string Quote(string value)
    {
        if (value.Length > 0 && value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '.' or '_' or '-'))
            return value;
        return "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
    }
}
