using Peritum.Policy.Content.Loading;
using Peritum.Policy.Content.Stats;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content;

public static class ContentPaths
{
    public static string? Resolve(string? explicitDirectory, string startDirectory)
    {
        if (!string.IsNullOrWhiteSpace(explicitDirectory))
        {
            var full = Path.GetFullPath(explicitDirectory);
            return File.Exists(Path.Combine(full, "pack.yaml")) ? full : null;
        }

        var dir = new DirectoryInfo(Path.GetFullPath(startDirectory));
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "pack.yaml")))
                return Path.Combine(dir.FullName, "content");
            if (string.Equals(dir.Name, "content", StringComparison.Ordinal) &&
                File.Exists(Path.Combine(dir.FullName, "pack.yaml")))
                return dir.FullName;
            dir = dir.Parent;
        }

        return null;
    }
}

public static class ContentRunner
{
    public static int Validate(string contentDirectory, TextWriter writer)
    {
        var (pack, errors) = LoadAndValidate(contentDirectory);
        writer.Write(PackStats.FormatValidation(pack, errors));
        return errors.Count == 0 ? 0 : 1;
    }

    public static int Stats(string contentDirectory, TextWriter writer)
    {
        var (pack, errors) = ContentLoader.Load(contentDirectory);
        if (errors.Count > 0)
        {
            writer.Write(PackStats.FormatValidation(pack, ContentValidator.Sort(errors)));
            return 1;
        }

        writer.Write(PackStats.Format(pack));
        return 0;
    }

    public static (ContentPack Pack, IReadOnlyList<ValidationError> Errors) LoadAndValidate(string contentDirectory)
    {
        var (pack, loadErrors) = ContentLoader.Load(contentDirectory);
        var errors = new List<ValidationError>(loadErrors);
        errors.AddRange(ContentValidator.Validate(pack));
        var parent = Directory.GetParent(contentDirectory)?.FullName;
        if (parent is not null)
        {
            var companies = Path.Combine(parent, "companies");
            if (Directory.Exists(companies))
            {
                var files = Directory.EnumerateFiles(companies, "*.yaml")
                    .Concat(Directory.EnumerateFiles(companies, "*.yml"))
                    .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal);
                foreach (var path in files)
                {
                    var relative = "companies/" + Path.GetFileName(path);
                    var parsed = new List<ValidationError>();
                    var company = CompanyParser.Parse(File.ReadAllText(path), relative, parsed);
                    errors.AddRange(parsed);
                    errors.AddRange(CompanyValidator.Validate(company, pack, relative));
                }
            }
        }

        return (pack, ContentValidator.Sort(errors));
    }
}
