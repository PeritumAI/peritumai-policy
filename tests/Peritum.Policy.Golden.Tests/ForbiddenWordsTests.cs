using System.Text.RegularExpressions;

namespace Peritum.Policy.Golden.Tests;

public class ForbiddenWordsTests
{
    private static readonly (string Label, Regex Pattern)[] Rules =
    [
        ("Compliant", new Regex(@"\bCompliant\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Compliance guaranteed", new Regex(@"Compliance guaranteed", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Certified", new Regex(@"\bCertified\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Audit-ready", new Regex(@"Audit-ready", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Approved by", new Regex(@"Approved by", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Legal advice", new Regex(@"\bLegal advice\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("AI-powered", new Regex(@"\bAI-powered\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Smart", new Regex(@"\bSmart\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Guaranteed", new Regex(@"\bGuaranteed\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("100%", new Regex(@"100%", RegexOptions.CultureInvariant)),
        ("Safe", new Regex(@"\bSafe\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
    ];

    [Fact]
    public void Output_templates_and_copy_avoid_forbidden_words()
    {
        var root = RepoRoot();
        var files = new List<string>();
        files.AddRange(SourceFiles(Path.Combine(root, "src", "Peritum.Policy.Render")));
        files.AddRange(SourceFiles(Path.Combine(root, "src", "Peritum.Policy.Cli")));
        files.AddRange(SourceFiles(Path.Combine(root, "src", "Peritum.Policy.App")));
        files.Add(Path.Combine(root, "src", "Peritum.Policy.Core", "Text", "OutputCopy.cs"));

        var hits = new List<string>();
        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            var lines = File.ReadAllLines(file);
            for (var index = 0; index < lines.Length; index++)
            {
                foreach (var (label, pattern) in Rules)
                {
                    foreach (Match match in pattern.Matches(lines[index]))
                    {
                        if (label == "Legal advice" && AllowedDisclaimer(lines[index], match.Index))
                            continue;
                        hits.Add(Path.GetRelativePath(root, file) + ":" + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + label);
                    }
                }
            }
        }

        Assert.True(hits.Count == 0, string.Join("\n", hits));
    }

    private static bool AllowedDisclaimer(string line, int index)
    {
        if (index < 4)
            return false;
        return line.AsSpan(index - 4, 4).Equals("Not ", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> SourceFiles(string directory)
    {
        foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            if (path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                continue;
            var extension = Path.GetExtension(path);
            if (extension is ".cs" or ".scriban" or ".css" or ".js" or ".html" or ".xaml")
                yield return path;
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "pack.yaml")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("content/pack.yaml was not found.");
    }
}
