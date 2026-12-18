using System.Collections;
using Peritum.Policy.Content.Hashing;
using Peritum.Policy.Content.Yaml;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Content.Loading;

public static class ContentLoader
{
    public static (ContentPack Pack, IReadOnlyList<ValidationError> Errors) Load(string contentDirectory)
    {
        var errors = new List<ValidationError>();
        var root = Path.GetFullPath(contentDirectory);
        if (!Directory.Exists(root))
        {
            errors.Add(new ValidationError(contentDirectory, "", "Content directory does not exist."));
            return (new ContentPack(), errors);
        }

        RejectUnexpectedEntries(root, errors);
        var ruleFiles = ReadRules(root, errors, out var classification, out var derived, out var applicability);
        var pack = new ContentPack
        {
            RootPath = root,
            Hash = PackHasher.Compute(root),
            Info = ReadPack(root, errors),
            Facts = ReadFacts(root, errors),
            Vocab = ReadVocab(root, errors),
            Rules = ruleFiles,
            ClassificationRules = classification,
            DerivedFactRules = derived,
            Applicability = applicability,
            Frameworks = ReadFrameworks(root, errors),
            Controls = ReadControls(root, errors),
            Mappings = ReadMappings(root, errors),
            Policies = ReadPolicies(root, errors),
            Risks = ReadRisks(root, errors),
            Scales = ReadScales(root, errors),
            Evidence = ReadEvidence(root, errors),
            Raci = ReadRaci(root, errors),
            Sources = ReadSources(root, errors),
            Glossary = ReadGlossary(root, errors),
        };
        return (pack, errors);
    }

    private static PackInfo ReadPack(string root, List<ValidationError> errors)
    {
        var info = Read<PackInfo>(root, "pack.yaml", errors) ?? new PackInfo();
        return info with { SourceFile = "pack.yaml" };
    }

    private static FactRegistry ReadFacts(string root, List<ValidationError> errors)
    {
        var file = Read<FactsDocument>(root, "facts.yaml", errors);
        if (file is null)
            return new FactRegistry();

        var facts = (file.Facts ?? [])
            .Select(fact => fact with { SourceFile = "facts.yaml" })
            .OrderBy(fact => fact.Path, StringComparer.Ordinal)
            .ToArray();
        var variables = (file.Variables ?? [])
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        return new FactRegistry { Facts = facts, Variables = variables };
    }

    private static Vocabulary ReadVocab(string root, List<ValidationError> errors)
    {
        const string relative = "vocab.yaml";
        var path = Path.Combine(root, relative);
        if (!File.Exists(path))
        {
            errors.Add(new ValidationError(relative, "", "File is missing."));
            return new Vocabulary();
        }

        object? graph;
        try
        {
            graph = YamlSerializers.Objects.Deserialize<object?>(File.ReadAllText(path));
        }
        catch (Exception ex)
        {
            errors.Add(new ValidationError(relative, "", ex.Message));
            return new Vocabulary();
        }

        var map = YamlNodes.AsMap(graph);
        if (map is null)
        {
            errors.Add(new ValidationError(relative, "", "vocab.yaml must be a mapping."));
            return new Vocabulary();
        }

        var sets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var key in map.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            var list = YamlNodes.AsList(map[key]);
            if (list is null)
            {
                errors.Add(new ValidationError(relative, key, $"Vocabulary '{key}' must be a list."));
                continue;
            }

            var values = new List<string>(list.Count);
            foreach (var item in list)
            {
                if (item is not string text || text.Length == 0)
                    errors.Add(new ValidationError(relative, key, $"Vocabulary '{key}' entries must be non-empty strings."));
                else
                    values.Add(text);
            }

            sets[key] = values;
        }

        return new Vocabulary { Sets = sets };
    }

    private static IReadOnlyList<RuleFile> ReadRules(
        string root,
        List<ValidationError> errors,
        out IReadOnlyList<ClassificationRule> classification,
        out IReadOnlyList<DerivedFactRule> derived,
        out IReadOnlyList<ApplicabilityRuleSet> applicability)
    {
        classification = [];
        derived = [];
        applicability = [];
        var dir = Path.Combine(root, "rules");
        if (!Directory.Exists(dir))
            return [];

        var files = new List<RuleFile>();
        var classificationRules = new List<ClassificationRule>();
        var derivedRules = new List<DerivedFactRule>();
        var applicabilitySets = new List<ApplicabilityRuleSet>();
        foreach (var path in YamlFiles(dir))
        {
            var relative = Relative(root, path);
            var text = File.ReadAllText(path);
            object? graph;
            try
            {
                graph = YamlSerializers.Objects.Deserialize<object?>(text);
            }
            catch (Exception ex)
            {
                errors.Add(new ValidationError(relative, "", ex.Message));
                continue;
            }

            var conditions = new List<ConditionNode>();
            CollectConditions(graph, relative, conditions, errors);
            files.Add(new RuleFile { SourceFile = relative, Conditions = conditions });

            if (string.Equals(Path.GetFileName(path), "euaia-classification.yaml", StringComparison.Ordinal))
                classificationRules.AddRange(ReadRuleDocument<ClassificationDocument>(text, relative, errors)?.Rules ?? []);
            if (string.Equals(Path.GetFileName(path), "derived-facts.yaml", StringComparison.Ordinal))
                derivedRules.AddRange(ReadRuleDocument<DerivedDocument>(text, relative, errors)?.Derived ?? []);
            if (string.Equals(Path.GetFileName(path), "applicability.yaml", StringComparison.Ordinal))
                applicabilitySets.AddRange(ReadRuleDocument<ApplicabilityDocument>(text, relative, errors)?.Frameworks ?? []);
        }

        classification = classificationRules
            .Select(rule => rule with
            {
                SourceFile = "rules/euaia-classification.yaml",
                Level = rule.Level.Length == 0 ? "system" : rule.Level,
                Transparency = rule.Transparency ?? [],
                Roles = rule.Roles ?? [],
                Gpai = rule.Gpai ?? [],
            })
            .ToArray();
        derived = derivedRules
            .Select(rule => rule with { SourceFile = "rules/derived-facts.yaml" })
            .ToArray();
        applicability = applicabilitySets
            .Select(set => set with
            {
                Rules = (set.Rules ?? []).Select(rule => rule with
                {
                    SourceFile = "rules/applicability.yaml",
                    FrameworkId = set.Id,
                }).ToArray(),
            })
            .ToArray();
        return files.OrderBy(file => file.SourceFile, StringComparer.Ordinal).ToArray();
    }

    private static T? ReadRuleDocument<T>(string text, string relative, List<ValidationError> errors)
    {
        try
        {
            return YamlSerializers.Typed.Deserialize<T>(text);
        }
        catch (Exception ex)
        {
            errors.Add(new ValidationError(relative, "", ex.Message));
            return default;
        }
    }

    private sealed class ClassificationDocument
    {
        public List<ClassificationRule>? Rules { get; set; }
    }

    private sealed class DerivedDocument
    {
        public List<DerivedFactRule>? Derived { get; set; }
    }

    private sealed class ApplicabilityDocument
    {
        public List<ApplicabilityRuleSet>? Frameworks { get; set; }
    }

    private static void CollectConditions(object? node, string file, List<ConditionNode> conditions, List<ValidationError> errors)
    {
        var map = YamlNodes.AsMap(node);
        if (map is not null)
        {
            if (YamlNodes.IsConditionMap(map))
            {
                try
                {
                    conditions.Add(ConditionParser.Parse(node));
                }
                catch (ConditionSyntaxException ex)
                {
                    errors.Add(new ValidationError(file, "", ex.Message));
                }

                return;
            }

            foreach (var value in map.Values)
                CollectConditions(value, file, conditions, errors);
            return;
        }

        if (node is IList list)
        {
            foreach (var item in list)
                CollectConditions(item, file, conditions, errors);
        }
    }

    private static IReadOnlyList<FrameworkBundle> ReadFrameworks(string root, List<ValidationError> errors)
    {
        var dir = Path.Combine(root, "frameworks");
        if (!Directory.Exists(dir))
            return [];

        var bundles = new List<FrameworkBundle>();
        foreach (var folder in Directory.GetDirectories(dir).OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal))
        {
            var name = Path.GetFileName(folder);
            var frameworkFile = $"frameworks/{name}/framework.yaml";
            if (!File.Exists(Path.Combine(folder, "framework.yaml")))
                errors.Add(new ValidationError(frameworkFile, name, "framework.yaml is missing."));
            var framework = Read<Framework>(root, frameworkFile, errors) ?? new Framework { Id = name };
            framework = framework with { SourceFile = frameworkFile };

            var requirements = ReadList<Requirement>(root, $"frameworks/{name}/requirements.yaml", errors)
                .Select(item => item with
                {
                    SourceFile = $"frameworks/{name}/requirements.yaml",
                    Sources = item.Sources ?? [],
                })
                .OrderBy(item => item.Id, StringComparer.Ordinal)
                .ToArray();
            var timeline = ReadList<TimelineEntry>(root, $"frameworks/{name}/timeline.yaml", errors)
                .Select(item => item with { SourceFile = $"frameworks/{name}/timeline.yaml" })
                .OrderBy(item => item.Id, StringComparer.Ordinal)
                .ToArray();
            bundles.Add(new FrameworkBundle
            {
                Folder = name,
                Framework = framework,
                Requirements = requirements,
                Timeline = timeline,
            });
        }

        return bundles.OrderBy(bundle => bundle.Framework.Id, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<Control> ReadControls(string root, List<ValidationError> errors)
    {
        var controls = new List<Control>();
        foreach (var path in YamlFiles(Path.Combine(root, "controls")))
        {
            var relative = Relative(root, path);
            controls.AddRange(ReadList<Control>(root, relative, errors).Select(item => item with
            {
                SourceFile = relative,
                Evidence = item.Evidence ?? [],
                Sources = item.Sources ?? [],
            }));
        }

        return controls.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<ControlMapping> ReadMappings(string root, List<ValidationError> errors)
    {
        var mappings = new List<ControlMapping>();
        foreach (var path in YamlFiles(Path.Combine(root, "mappings")))
        {
            var relative = Relative(root, path);
            mappings.AddRange(ReadList<ControlMapping>(root, relative, errors).Select(item => item with
            {
                SourceFile = relative,
                Controls = item.Controls ?? [],
            }));
        }

        return mappings
            .OrderBy(item => item.Requirement, StringComparer.Ordinal)
            .ThenBy(item => item.SourceFile, StringComparer.Ordinal)
            .ToArray();
    }

    private static IReadOnlyList<PolicyDocument> ReadPolicies(string root, List<ValidationError> errors)
    {
        var policies = new List<PolicyDocument>();
        foreach (var path in YamlFiles(Path.Combine(root, "policies")))
        {
            var relative = Relative(root, path);
            var policy = Read<PolicyDocument>(root, relative, errors);
            if (policy is null)
                continue;
            var sections = (policy.Sections ?? []).Select(section => section with
            {
                Clauses = (section.Clauses ?? []).Select(clause => clause with
                {
                    Implements = clause.Implements ?? [],
                    Sources = clause.Sources ?? [],
                }).ToArray(),
            }).ToArray();
            policies.Add(policy with { SourceFile = relative, Sections = sections });
        }

        return policies.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<RiskScenario> ReadRisks(string root, List<ValidationError> errors)
    {
        var risks = new List<RiskScenario>();
        foreach (var path in YamlFiles(Path.Combine(root, "risks")))
        {
            if (string.Equals(Path.GetFileName(path), "scales.yaml", StringComparison.Ordinal))
                continue;
            var relative = Relative(root, path);
            risks.AddRange(ReadList<RiskScenario>(root, relative, errors).Select(item => item with
            {
                SourceFile = relative,
                Modifiers = item.Modifiers ?? [],
                Mitigations = item.Mitigations ?? [],
                Frameworks = item.Frameworks ?? [],
                Sources = item.Sources ?? [],
            }));
        }

        return risks.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
    }

    private static RiskScales? ReadScales(string root, List<ValidationError> errors)
    {
        var relative = "risks/scales.yaml";
        if (!File.Exists(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar))))
            return null;
        var scales = Read<RiskScales>(root, relative, errors);
        return scales is null
            ? null
            : scales with
            {
                SourceFile = relative,
                Likelihood = scales.Likelihood ?? [],
                Impact = scales.Impact ?? [],
            };
    }

    private static IReadOnlyList<EvidenceItem> ReadEvidence(string root, List<ValidationError> errors)
    {
        const string relative = "evidence.yaml";
        if (!File.Exists(Path.Combine(root, relative)))
            return [];
        return ReadList<EvidenceItem>(root, relative, errors)
            .Select(item => item with
            {
                SourceFile = relative,
                Controls = item.Controls ?? [],
                Sources = item.Sources ?? [],
            })
            .OrderBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();
    }

    private static IReadOnlyList<RaciRow> ReadRaci(string root, List<ValidationError> errors)
    {
        const string relative = "raci.yaml";
        if (!File.Exists(Path.Combine(root, relative)))
            return [];
        return ReadList<RaciRow>(root, relative, errors)
            .Select(item => item with
            {
                SourceFile = relative,
                Consulted = item.Consulted ?? [],
                Informed = item.Informed ?? [],
            })
            .OrderBy(item => item.Domain, StringComparer.Ordinal)
            .ToArray();
    }

    private static T? Read<T>(string root, string relative, List<ValidationError> errors)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            if (relative is "pack.yaml" or "facts.yaml")
                errors.Add(new ValidationError(relative, "", "File is missing."));
            return default;
        }

        var text = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(text))
            return default;

        try
        {
            return YamlSerializers.Typed.Deserialize<T>(text);
        }
        catch (Exception ex)
        {
            errors.Add(new ValidationError(relative, "", ex.Message));
            return default;
        }
    }

    private static IReadOnlyList<T> ReadList<T>(string root, string relative, List<ValidationError> errors)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
            return [];
        var text = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(text))
            return [];

        try
        {
            return YamlSerializers.Typed.Deserialize<List<T>>(text) ?? [];
        }
        catch (Exception ex)
        {
            errors.Add(new ValidationError(relative, "", ex.Message));
            return [];
        }
    }

    private static IEnumerable<string> YamlFiles(string directory)
    {
        if (!Directory.Exists(directory))
            return [];
        return Directory.EnumerateFiles(directory, "*.yaml", SearchOption.TopDirectoryOnly)
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal);
    }

    private static readonly string[] RootFiles = ["pack.yaml", "facts.yaml", "vocab.yaml", "evidence.yaml", "raci.yaml", "glossary.yaml"];
    private static readonly string[] RootDirs = ["rules", "frameworks", "controls", "mappings", "policies", "risks", "sources"];

    private static readonly System.Text.Json.JsonSerializerOptions UnitJson = new() { PropertyNameCaseInsensitive = true };

    private static IReadOnlyList<SourceBundle> ReadSources(string root, List<ValidationError> errors)
    {
        var dir = Path.Combine(root, "sources");
        if (!Directory.Exists(dir))
            return [];

        var bundles = new List<SourceBundle>();
        foreach (var folder in Directory.GetDirectories(dir).OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal))
        {
            var name = Path.GetFileName(folder);
            var metaFile = $"sources/{name}/source.yaml";
            var unitsFile = $"sources/{name}/units.json";
            var document = Read<SourceDocument>(root, metaFile, errors);
            if (document is null)
            {
                errors.Add(new ValidationError(metaFile, name, "source.yaml is missing or empty."));
                continue;
            }

            IReadOnlyList<SourceUnit> units = [];
            var unitsPath = Path.Combine(folder, "units.json");
            if (!File.Exists(unitsPath))
            {
                errors.Add(new ValidationError(unitsFile, name, "units.json is missing."));
            }
            else
            {
                try
                {
                    units = System.Text.Json.JsonSerializer.Deserialize<List<SourceUnit>>(File.ReadAllText(unitsPath), UnitJson) ?? [];
                }
                catch (System.Text.Json.JsonException ex)
                {
                    errors.Add(new ValidationError(unitsFile, name, ex.Message));
                }
            }

            bundles.Add(new SourceBundle { Folder = name, Document = document with { SourceFile = metaFile }, Units = units });
        }

        return bundles;
    }

    private static void RejectUnexpectedEntries(string root, List<ValidationError> errors)
    {
        foreach (var entry in Directory.GetFileSystemEntries(root).OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal))
        {
            var name = Path.GetFileName(entry);
            if (Directory.Exists(entry))
            {
                if (Array.IndexOf(RootDirs, name) < 0)
                    errors.Add(new ValidationError(name, "", $"Unexpected directory '{name}' in content/."));
            }
            else if (Array.IndexOf(RootFiles, name) < 0)
            {
                errors.Add(new ValidationError(name, "", $"Unexpected file '{name}' in content/."));
            }
        }
    }

    private static IReadOnlyList<GlossaryTerm> ReadGlossary(string root, List<ValidationError> errors)
    {
        try
        {
            return GlossaryFile.Read(root);
        }
        catch (GlossaryFormatException ex)
        {
            errors.Add(new ValidationError("glossary.yaml", "", ex.Message));
            return [];
        }
    }

    private static string Relative(string root, string path) =>
        Path.GetRelativePath(root, path).Replace('\\', '/');

    private sealed class FactsDocument
    {
        public List<FactDefinition>? Facts { get; set; }
        public List<string>? Variables { get; set; }
    }
}
