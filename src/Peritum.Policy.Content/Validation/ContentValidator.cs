using System.Globalization;
using System.Text.RegularExpressions;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Markdown;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Content.Validation;

public static class ContentValidator
{
    private static readonly string[] SpecialVariables = ["as_of", "pack.id", "pack.version", "pack.law_as_of"];
    private static readonly Regex FrameworkIdPattern = new("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex ControlIdPattern = new("^PAI-[A-Z]+-\\d+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex RiskIdPattern = new("^RSK-[A-Z]+-\\d+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex EvidenceIdPattern = new("^EV-[A-Z]+-\\d+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex PolicyIdPattern = new("^POL-[A-Z]+-[A-Z0-9]+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex FactPathPattern = new("^(org|system)(\\.[a-z0-9_]+)+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex SemverPattern = new("^\\d+\\.\\d+\\.\\d+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<ValidationError> Validate(ContentPack pack)
    {
        var errors = new List<ValidationError>();
        ValidatePack(pack, errors);
        ValidateFacts(pack, errors);
        ValidateVocab(pack, errors);
        ValidateFrameworks(pack, errors);
        ValidateControls(pack, errors);
        ValidateMappings(pack, errors);
        ValidatePolicies(pack, errors);
        ValidateGlossary(pack, errors);
        ValidateRisks(pack, errors);
        ValidateEvidence(pack, errors);
        ValidateRaci(pack, errors);
        ValidateSources(pack, errors);
        ValidateRules(pack, errors);
        ValidateReferences(pack, errors);
        ValidateApprovedDependencies(pack, errors);
        return Sort(errors);
    }

    // Backlog B2: a framework with an imported official text may only quote that text. Every line of a requirement's
    // `text` must appear word for word in it (after whitespace and quote-mark normalisation). Points carry their
    // paragraph's opening words as a separate line, which is also official text.
    private static void ValidateSources(ContentPack pack, List<ValidationError> errors)
    {
        foreach (var source in pack.Sources)
        {
            var file = source.Document.SourceFile;
            var framework = pack.Frameworks.FirstOrDefault(item => item.Framework.Id == source.Folder);
            if (source.Document.Id != source.Folder)
                errors.Add(new ValidationError(file, source.Folder, $"Source id '{source.Document.Id}' must match its folder '{source.Folder}'."));
            if (framework is null)
                errors.Add(new ValidationError(file, source.Folder, $"No framework '{source.Folder}' for this source."));
            if (string.IsNullOrWhiteSpace(source.Document.Attribution) || string.IsNullOrWhiteSpace(source.Document.OfficialUrl))
                errors.Add(new ValidationError(file, source.Folder, "A source needs official_url and attribution."));
            if (source.Units.Count == 0)
                errors.Add(new ValidationError(file, source.Folder, "A source needs at least one unit."));
            if (source.Document.Units != source.Units.Count)
                errors.Add(new ValidationError(file, source.Folder, $"source.yaml says {source.Document.Units} units but units.json has {source.Units.Count}. Re-run tools/import_sources.py."));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var unit in source.Units)
            {
                if (unit.Id.Length == 0 || !ids.Add(unit.Id))
                    errors.Add(new ValidationError(file, unit.Id, "Source unit ids must be present and unique."));
            }

            if (framework is null || Schema.IsRestrictedLicence(framework.Framework.Licence))
                continue;
            var official = new System.Text.StringBuilder();
            foreach (var unit in source.Units)
                official.Append(' ').Append(QuoteText(unit.Text)).Append(' ');
            var whole = official.ToString();
            foreach (var requirement in framework.Requirements)
            {
                if (string.IsNullOrWhiteSpace(requirement.Text))
                    continue;
                foreach (var line in requirement.Text.Split('\n'))
                {
                    var quoted = QuoteText(line);
                    if (quoted.Length > 0 && !whole.Contains(quoted, StringComparison.Ordinal))
                    {
                        var shown = quoted.Length > 90 ? quoted[..90] + "..." : quoted;
                        errors.Add(new ValidationError(requirement.SourceFile, requirement.Id,
                            $"Quote is not in the official text of '{source.Folder}': \"{shown}\". Run tools/sync_quotes.py or fix the quote."));
                    }
                }
            }
        }
    }

    /// <summary>Whitespace and typographic quote marks normalised, so an edit with straight quotes still matches.</summary>
    public static string QuoteText(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        var space = false;
        foreach (var ch in text)
        {
            var c = ch switch
            {
                '\u2018' or '\u2019' => '\'',
                '\u201C' or '\u201D' => '"',
                '\u2013' or '\u2014' => '-',
                '\u00A0' => ' ',
                _ => ch,
            };
            if (char.IsWhiteSpace(c))
            {
                space = builder.Length > 0;
                continue;
            }

            if (space)
                builder.Append(' ');
            space = false;
            builder.Append(c);
        }

        return builder.ToString();
    }

    private static void ValidatePack(ContentPack pack, List<ValidationError> errors)
    {
        var info = pack.Info;
        if (info.Id.Length == 0)
            errors.Add(new ValidationError(info.SourceFile, "", "Pack id is required."));
        if (!SemverPattern.IsMatch(info.Version))
            errors.Add(new ValidationError(info.SourceFile, info.Id, "Pack version must be major.minor.patch."));
        if (!IsoDate.TryParse(info.LawAsOf, out _))
            errors.Add(new ValidationError(info.SourceFile, info.Id, "law_as_of must be a yyyy-MM-dd date."));
        if (string.IsNullOrWhiteSpace(info.Description))
            errors.Add(new ValidationError(info.SourceFile, info.Id, "Pack description is required."));
    }

    private static void ValidateFacts(ContentPack pack, List<ValidationError> errors)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fact in pack.Facts.Facts)
        {
            if (fact.Path.Length == 0)
            {
                errors.Add(new ValidationError(fact.SourceFile, "", "Fact path is required."));
                continue;
            }

            if (!seen.Add(fact.Path))
                errors.Add(new ValidationError(fact.SourceFile, fact.Path, $"Duplicate fact path '{fact.Path}'."));
            if (!FactPathPattern.IsMatch(fact.Path))
                errors.Add(new ValidationError(fact.SourceFile, fact.Path, $"Fact path '{fact.Path}' must start with org. or system."));
            if (!Schema.IsKnown(Schema.FactTypes, fact.Type))
                errors.Add(new ValidationError(fact.SourceFile, fact.Path, $"Fact type '{fact.Type}' is not boolean, integer, string, date, or list."));
            if (!Schema.IsKnown(Schema.FactScopes, fact.Scope))
                errors.Add(new ValidationError(fact.SourceFile, fact.Path, "Fact scope must be org or system."));
            else if (!fact.Path.StartsWith(fact.Scope + ".", StringComparison.Ordinal))
                errors.Add(new ValidationError(fact.SourceFile, fact.Path, $"Fact scope '{fact.Scope}' does not match the path."));
            if (string.IsNullOrWhiteSpace(fact.Description))
                errors.Add(new ValidationError(fact.SourceFile, fact.Path, "Fact description is required."));

            if (fact.Type == "list")
            {
                if (fact.ItemType is not ("string" or "integer"))
                    errors.Add(new ValidationError(fact.SourceFile, fact.Path, "List facts need item_type string or integer."));
            }
            else if (!string.IsNullOrEmpty(fact.ItemType))
            {
                errors.Add(new ValidationError(fact.SourceFile, fact.Path, "item_type is only valid on list facts."));
            }

            if (!string.IsNullOrEmpty(fact.Vocabulary))
            {
                if (fact.Type is not ("string" or "list") || fact.Type == "list" && fact.ItemType != "string")
                    errors.Add(new ValidationError(fact.SourceFile, fact.Path, "Only string facts can use a vocabulary."));
                else if (!pack.Vocab.Sets.ContainsKey(fact.Vocabulary))
                    errors.Add(new ValidationError(fact.SourceFile, fact.Path, $"Vocabulary '{fact.Vocabulary}' is not in vocab.yaml."));
            }

            const string rolePrefix = "org.roles.";
            if (fact.Path.StartsWith(rolePrefix, StringComparison.Ordinal))
            {
                var role = fact.Path[rolePrefix.Length..];
                if (!pack.Vocab.Contains("roles", role))
                    errors.Add(new ValidationError(fact.SourceFile, fact.Path, $"Role '{role}' is not in vocabulary 'roles'."));
            }
        }

        if (pack.Vocab.Sets.TryGetValue("roles", out var roles))
        {
            foreach (var role in roles)
            {
                var path = "org.roles." + role;
                var fact = pack.Facts.Find(path);
                if (fact is null || fact.Type != "string" || fact.Scope != "org" || fact.Derived)
                    errors.Add(new ValidationError("facts.yaml", path, $"Role '{role}' needs a non-derived string fact '{path}'."));
            }
        }

        var variables = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in pack.Facts.Variables)
        {
            if (!variables.Add(name))
            {
                errors.Add(new ValidationError("facts.yaml", name, $"Duplicate variable '{name}'."));
                continue;
            }

            if (Array.IndexOf(SpecialVariables, name) >= 0)
                continue;
            if (pack.Facts.Find(name) is null)
                errors.Add(new ValidationError("facts.yaml", name, $"Variable '{name}' is not a fact or a pack/as-of variable."));
        }
    }

    private static void ValidateVocab(ContentPack pack, List<ValidationError> errors)
    {
        foreach (var set in pack.Vocab.Sets.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in set.Value)
            {
                if (!seen.Add(value))
                    errors.Add(new ValidationError("vocab.yaml", set.Key, $"Duplicate vocabulary value '{value}'."));
            }
        }
    }

    private static void ValidateFrameworks(ContentPack pack, List<ValidationError> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var bundle in pack.Frameworks)
        {
            var framework = bundle.Framework;
            var file = framework.SourceFile;
            if (framework.Id.Length == 0)
                errors.Add(new ValidationError(file, "", "Framework id is required."));
            else if (!ids.Add(framework.Id))
                errors.Add(new ValidationError(file, framework.Id, $"Duplicate framework id '{framework.Id}'."));
            if (!string.Equals(framework.Id, bundle.Folder, StringComparison.Ordinal))
                errors.Add(new ValidationError(file, framework.Id, $"Framework id '{framework.Id}' does not match folder '{bundle.Folder}'."));
            if (framework.Id.Length > 0 && !FrameworkIdPattern.IsMatch(framework.Id))
                errors.Add(new ValidationError(file, framework.Id, $"Framework id '{framework.Id}' must be lowercase words separated by dashes."));
            if (string.IsNullOrWhiteSpace(framework.Name))
                errors.Add(new ValidationError(file, framework.Id, "Framework name is required."));
            if (!Schema.IsKnown(Schema.FrameworkTypes, framework.Type))
                errors.Add(new ValidationError(file, framework.Id, "Framework type must be law, standard, framework, criteria, or principles."));
            if (!Schema.IsKnown(Schema.Licences, framework.Licence))
                errors.Add(new ValidationError(file, framework.Id, "Framework licence must be public, public_domain, proprietary, or summary_only."));

            foreach (var requirement in bundle.Requirements)
            {
                RequireId(requirement.Id, requirement.SourceFile, "Requirement", errors);
                if (framework.Id.Length > 0 && requirement.Id.Length > 0 &&
                    !requirement.Id.StartsWith(framework.Id + ":", StringComparison.Ordinal))
                {
                    errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, $"Requirement id must start with '{framework.Id}:'."));
                }

                if (string.IsNullOrWhiteSpace(requirement.Title))
                    errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, "title is required."));
                RequireStatus(requirement.Status, requirement.SourceFile, requirement.Id, errors);
                RequireSources(requirement.Sources, requirement.SourceFile, requirement.Id, errors);
                CheckVerify(requirement.Verify, requirement.VerifyNote, requirement.SourceFile, requirement.Id, errors);
                CheckReviewedOn(requirement.ReviewedOn, requirement.SourceFile, requirement.Id, errors);
                CheckCondition(requirement.AppliesWhen, pack, requirement.SourceFile, requirement.Id, errors);

                if (Schema.IsRestrictedLicence(framework.Licence))
                {
                    if (!string.IsNullOrWhiteSpace(requirement.Text))
                        errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, $"text is forbidden when licence is {framework.Licence}."));
                    var words = TemplateVariables.CountWords(requirement.Summary);
                    if (words > 25)
                        errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, $"summary has {words.ToString(CultureInfo.InvariantCulture)} words; the maximum is 25 when licence is {framework.Licence}."));
                }

                if (requirement.AppliesTo is { } applies)
                {
                    foreach (var role in applies.Roles)
                    {
                        if (pack.Vocab.Sets.ContainsKey("ai_role"))
                        {
                            if (!pack.Vocab.Contains("ai_role", role))
                                errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, $"Role '{role}' is not in vocabulary 'ai_role'."));
                        }
                    }

                    foreach (var tier in applies.Tiers)
                    {
                        if (!Schema.IsKnown(Schema.Tiers, tier))
                            errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, $"Tier '{tier}' is not a known tier."));
                    }
                }

                if (!string.IsNullOrEmpty(requirement.TimelineGroup) &&
                    bundle.Timeline.All(entry => !string.Equals(entry.Id, requirement.TimelineGroup, StringComparison.Ordinal)))
                {
                    errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, $"Unknown timeline group '{requirement.TimelineGroup}'."));
                }
            }

            if (framework.ExpectedCount is int expected && expected != bundle.Requirements.Count)
            {
                errors.Add(new ValidationError(
                    file,
                    framework.Id,
                    $"expected_count is {expected.ToString(CultureInfo.InvariantCulture)} but the catalogue has {bundle.Requirements.Count.ToString(CultureInfo.InvariantCulture)} requirements."));
            }

            var timelineIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in bundle.Timeline)
            {
                RequireId(entry.Id, entry.SourceFile, "Timeline", errors);
                if (entry.Id.Length > 0 && !timelineIds.Add(entry.Id))
                    errors.Add(new ValidationError(entry.SourceFile, entry.Id, $"Duplicate timeline id '{entry.Id}'."));
                if (!IsoDate.TryParse(entry.AppliesFrom, out _))
                    errors.Add(new ValidationError(entry.SourceFile, entry.Id, $"applies_from '{entry.AppliesFrom}' is not a yyyy-MM-dd date."));
                if (!string.IsNullOrEmpty(entry.AppliesUntil) && !IsoDate.TryParse(entry.AppliesUntil, out _))
                    errors.Add(new ValidationError(entry.SourceFile, entry.Id, $"applies_until '{entry.AppliesUntil}' is not a yyyy-MM-dd date."));
                CheckVerify(entry.Verify, entry.VerifyNote, entry.SourceFile, entry.Id, errors);
            }
        }

        var global = new HashSet<string>(StringComparer.Ordinal);
        foreach (var requirement in pack.Frameworks.SelectMany(bundle => bundle.Requirements))
        {
            if (requirement.Id.Length > 0 && !global.Add(requirement.Id))
                errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, $"Duplicate requirement id '{requirement.Id}'."));
        }
    }

    private static void ValidateControls(ContentPack pack, List<ValidationError> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var control in pack.Controls)
        {
            var file = control.SourceFile;
            RequireId(control.Id, file, "Control", errors);
            if (control.Id.Length > 0 && !ids.Add(control.Id))
                errors.Add(new ValidationError(file, control.Id, $"Duplicate control id '{control.Id}'."));
            if (control.Id.Length > 0 && !ControlIdPattern.IsMatch(control.Id))
                errors.Add(new ValidationError(file, control.Id, $"Control id '{control.Id}' must look like PAI-DOM-01."));
            if (!Schema.ControlDomains.ContainsKey(control.Domain))
                errors.Add(new ValidationError(file, control.Id, $"Domain '{control.Domain}' is not a control domain."));
            else if (control.Id.Length > 0 && !control.Id.StartsWith("PAI-" + Schema.ControlDomains[control.Domain] + "-", StringComparison.Ordinal))
                errors.Add(new ValidationError(file, control.Id, $"Control id '{control.Id}' does not use the abbreviation for domain '{control.Domain}'."));
            if (file.Length > 0)
            {
                var stem = Path.GetFileNameWithoutExtension(file.Replace('\\', '/'));
                if (!string.Equals(stem, control.Domain, StringComparison.Ordinal))
                    errors.Add(new ValidationError(file, control.Id, $"Control file '{stem}' does not match domain '{control.Domain}'."));
            }

            if (string.IsNullOrWhiteSpace(control.Title))
                errors.Add(new ValidationError(file, control.Id, "title is required."));
            if (string.IsNullOrWhiteSpace(control.Objective))
                errors.Add(new ValidationError(file, control.Id, "objective is required."));
            if (!Schema.IsKnown(Schema.ControlTypes, control.Type))
                errors.Add(new ValidationError(file, control.Id, "type must be preventive, detective, corrective, or directive."));
            RequireStatus(control.Status, file, control.Id, errors);
            RequireSources(control.Sources, file, control.Id, errors);
            CheckVerify(control.Verify, control.VerifyNote, file, control.Id, errors);
            CheckReviewedOn(control.ReviewedOn, file, control.Id, errors);
            CheckCondition(control.AppliesWhen, pack, file, control.Id, errors);
        }
    }

    private static void ValidateMappings(ContentPack pack, List<ValidationError> errors)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mapping in pack.Mappings)
        {
            var file = mapping.SourceFile;
            if (mapping.Requirement.Length == 0)
                errors.Add(new ValidationError(file, "", "Mapping requirement is required."));
            else if (!seen.Add(mapping.Requirement))
                errors.Add(new ValidationError(file, mapping.Requirement, $"Duplicate mapping for '{mapping.Requirement}'."));
            if (file.Length > 0 && mapping.Requirement.Length > 0)
            {
                var stem = Path.GetFileNameWithoutExtension(file.Replace('\\', '/'));
                if (!mapping.Requirement.StartsWith(stem + ":", StringComparison.Ordinal))
                    errors.Add(new ValidationError(file, mapping.Requirement, $"Mapping file '{stem}' does not match requirement '{mapping.Requirement}'."));
            }

            if (mapping.Controls.Count == 0)
                errors.Add(new ValidationError(file, mapping.Requirement, "Mapping controls must not be empty."));
            if (!Schema.IsKnown(Schema.Coverages, mapping.Coverage))
                errors.Add(new ValidationError(file, mapping.Requirement, "coverage must be full or partial."));
            if (string.IsNullOrWhiteSpace(mapping.Source))
                errors.Add(new ValidationError(file, mapping.Requirement, "source is required."));
            RequireStatus(mapping.Status, file, mapping.Requirement, errors);
            CheckVerify(mapping.Verify, mapping.VerifyNote, file, mapping.Requirement, errors);
            CheckReviewedOn(mapping.ReviewedOn, file, mapping.Requirement, errors);
        }
    }

    private static void ValidatePolicies(ContentPack pack, List<ValidationError> errors)
    {
        var policyIds = new HashSet<string>(StringComparer.Ordinal);
        var clauseIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var policy in pack.Policies)
        {
            var file = policy.SourceFile;
            RequireId(policy.Id, file, "Policy", errors);
            if (policy.Id.Length > 0 && !policyIds.Add(policy.Id))
                errors.Add(new ValidationError(file, policy.Id, $"Duplicate policy id '{policy.Id}'."));
            if (policy.Id.Length > 0 && !PolicyIdPattern.IsMatch(policy.Id))
                errors.Add(new ValidationError(file, policy.Id, $"Policy id '{policy.Id}' must look like POL-AI-AUP."));
            if (file.Length > 0)
            {
                var stem = Path.GetFileNameWithoutExtension(file.Replace('\\', '/'));
                if (!string.Equals(stem, policy.Id, StringComparison.Ordinal))
                    errors.Add(new ValidationError(file, policy.Id, $"Policy file '{stem}' does not match id '{policy.Id}'."));
            }

            if (string.IsNullOrWhiteSpace(policy.Title))
                errors.Add(new ValidationError(file, policy.Id, "title is required."));
            if (policy.ReviewCycleMonths is <= 0)
                errors.Add(new ValidationError(file, policy.Id, "review_cycle_months must be a positive integer."));
            if (!string.IsNullOrEmpty(policy.Status))
                RequireStatus(policy.Status, file, policy.Id, errors);
            CheckRole(pack, policy.OwnerRole, file, policy.Id, errors);
            CheckVerify(policy.Verify, policy.VerifyNote, file, policy.Id, errors);
            CheckCondition(policy.AppliesWhen, pack, file, policy.Id, errors);

            var sectionIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var section in policy.Sections)
            {
                if (section.Id.Length == 0)
                    errors.Add(new ValidationError(file, policy.Id, "Section id is required."));
                else if (!sectionIds.Add(section.Id))
                    errors.Add(new ValidationError(file, section.Id, $"Duplicate section id '{section.Id}'."));
                if (string.IsNullOrWhiteSpace(section.Heading))
                    errors.Add(new ValidationError(file, section.Id, "Section heading is required."));
                if (section.AppliesWhen is not null && section.When is not null)
                    errors.Add(new ValidationError(file, section.Id, "Section has both applies_when and when."));
                CheckCondition(section.AppliesWhen, pack, file, section.Id, errors);
                CheckCondition(section.When, pack, file, section.Id, errors);

                foreach (var clause in section.Clauses)
                {
                    RequireId(clause.Id, file, "Clause", errors);
                    if (clause.Id.Length > 0 && !clauseIds.Add(clause.Id))
                        errors.Add(new ValidationError(file, clause.Id, $"Duplicate clause id '{clause.Id}'."));
                    if (policy.Id.Length > 0 && clause.Id.Length > 0 &&
                        !Regex.IsMatch(clause.Id, "^" + Regex.Escape(policy.Id) + "-\\d+$", RegexOptions.CultureInvariant))
                    {
                        errors.Add(new ValidationError(file, clause.Id, $"Clause id must start with '{policy.Id}-' and end with digits."));
                    }

                    if (string.IsNullOrWhiteSpace(clause.Text))
                        errors.Add(new ValidationError(file, clause.Id, "text is required."));
                    if (clause.Implements.Count == 0)
                        errors.Add(new ValidationError(file, clause.Id, "implements is required."));
                    if (clause.Sources.Count == 0)
                        errors.Add(new ValidationError(file, clause.Id, "sources is required."));
                    RequireStatus(clause.Status, file, clause.Id, errors);
                    CheckVerify(clause.Verify, clause.VerifyNote, file, clause.Id, errors);
                    CheckReviewedOn(clause.ReviewedOn, file, clause.Id, errors);
                    CheckCondition(clause.When, pack, file, clause.Id, errors);

                    foreach (var issue in MarkdownSubset.Validate(clause.Text))
                        errors.Add(new ValidationError(file, clause.Id, issue));
                    var (names, variableErrors) = TemplateVariables.Scan(clause.Text);
                    foreach (var issue in variableErrors)
                        errors.Add(new ValidationError(file, clause.Id, issue));
                    foreach (var name in names)
                    {
                        if (!pack.Facts.Variables.Contains(name, StringComparer.Ordinal))
                            errors.Add(new ValidationError(file, clause.Id, $"Variable '{{{{{name}}}}}' is not in the variable registry."));
                    }

                    if (!string.IsNullOrWhiteSpace(clause.Plain))
                    {
                        foreach (var issue in MarkdownSubset.Validate(clause.Plain))
                            errors.Add(new ValidationError(file, clause.Id, issue));
                        var (plainNames, plainErrors) = TemplateVariables.Scan(clause.Plain);
                        foreach (var issue in plainErrors)
                            errors.Add(new ValidationError(file, clause.Id, issue));
                        var textNames = new HashSet<string>(names, StringComparer.Ordinal);
                        foreach (var name in plainNames)
                        {
                            if (!textNames.Contains(name))
                            {
                                errors.Add(new ValidationError(
                                    file,
                                    clause.Id,
                                    $"plain uses variable '{{{{{name}}}}}', which text does not use."));
                            }
                        }
                    }
                }
            }
        }
    }

    private static void ValidateGlossary(ContentPack pack, List<ValidationError> errors)
    {
        const string file = "glossary.yaml";
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in pack.Glossary)
        {
            var term = item.Term.Trim();
            var definition = item.Definition.Trim();
            var source = item.Source.Trim();
            if (term.Length == 0 || definition.Length == 0 || source.Length == 0)
            {
                errors.Add(new ValidationError(file, term, "Glossary term, definition, and source are required."));
                continue;
            }

            if (!seen.Add(term))
                errors.Add(new ValidationError(file, term, $"Duplicate glossary term '{term}'."));
        }
    }

    private static void ValidateRisks(ContentPack pack, List<ValidationError> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var risk in pack.Risks)
        {
            var file = risk.SourceFile;
            RequireId(risk.Id, file, "Risk", errors);
            if (risk.Id.Length > 0 && !ids.Add(risk.Id))
                errors.Add(new ValidationError(file, risk.Id, $"Duplicate risk id '{risk.Id}'."));
            if (risk.Id.Length > 0 && !RiskIdPattern.IsMatch(risk.Id))
                errors.Add(new ValidationError(file, risk.Id, $"Risk id '{risk.Id}' must look like RSK-FAIR-01."));
            if (!Schema.IsKnown(Schema.RiskLevels, risk.Level))
                errors.Add(new ValidationError(file, risk.Id, "level must be org or system."));
            if (!Schema.IsKnown(Schema.RiskCategories, risk.Category))
                errors.Add(new ValidationError(file, risk.Id, $"Category '{risk.Category}' is not a risk category."));
            if (file.Length > 0)
            {
                var stem = Path.GetFileNameWithoutExtension(file.Replace('\\', '/'));
                if (!string.Equals(stem, risk.Category, StringComparison.Ordinal))
                    errors.Add(new ValidationError(file, risk.Id, $"Risk file '{stem}' does not match category '{risk.Category}'."));
            }

            if (string.IsNullOrWhiteSpace(risk.Title))
                errors.Add(new ValidationError(file, risk.Id, "title is required."));
            if (risk.Base is null)
                errors.Add(new ValidationError(file, risk.Id, "base is required."));
            else
                CheckScorePair(risk.Base.Likelihood, risk.Base.Impact, file, risk.Id, "base", errors);
            RequireStatus(risk.Status, file, risk.Id, errors);
            RequireSources(risk.Sources, file, risk.Id, errors);
            CheckVerify(risk.Verify, risk.VerifyNote, file, risk.Id, errors);
            CheckReviewedOn(risk.ReviewedOn, file, risk.Id, errors);
            CheckRole(pack, risk.OwnerRole, file, risk.Id, errors);
            CheckCondition(risk.Trigger, pack, file, risk.Id, errors);

            foreach (var modifier in risk.Modifiers)
            {
                CheckCondition(modifier.When, pack, file, risk.Id, errors);
                if (string.IsNullOrWhiteSpace(modifier.Reason))
                    errors.Add(new ValidationError(file, risk.Id, "modifier reason is required."));
            }

            foreach (var mitigation in risk.Mitigations)
            {
                if (mitigation.Control.Length == 0)
                    errors.Add(new ValidationError(file, risk.Id, "mitigation control is required."));
                if (mitigation.Reduces is not ("likelihood" or "impact"))
                    errors.Add(new ValidationError(file, risk.Id, "mitigation reduces must be likelihood or impact."));
                if (mitigation.By < 1)
                    errors.Add(new ValidationError(file, risk.Id, "mitigation by must be at least 1."));
            }
        }

        if (pack.Scales is { } scales)
        {
            CheckScale(scales.Likelihood, "likelihood", scales.SourceFile, errors);
            CheckScale(scales.Impact, "impact", scales.SourceFile, errors);
        }
    }

    private static void ValidateEvidence(ContentPack pack, List<ValidationError> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in pack.Evidence)
        {
            RequireId(item.Id, item.SourceFile, "Evidence", errors);
            if (item.Id.Length > 0 && !ids.Add(item.Id))
                errors.Add(new ValidationError(item.SourceFile, item.Id, $"Duplicate evidence id '{item.Id}'."));
            if (item.Id.Length > 0 && !EvidenceIdPattern.IsMatch(item.Id))
                errors.Add(new ValidationError(item.SourceFile, item.Id, $"Evidence id '{item.Id}' must look like EV-INV-01."));
            if (string.IsNullOrWhiteSpace(item.Title))
                errors.Add(new ValidationError(item.SourceFile, item.Id, "title is required."));
            RequireStatus(item.Status, item.SourceFile, item.Id, errors);
            RequireSources(item.Sources, item.SourceFile, item.Id, errors);
            CheckVerify(item.Verify, item.VerifyNote, item.SourceFile, item.Id, errors);
        }
    }

    private static void ValidateRaci(ContentPack pack, List<ValidationError> errors)
    {
        var domains = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in pack.Raci)
        {
            if (!domains.Add(row.Domain))
                errors.Add(new ValidationError(row.SourceFile, row.Domain, $"Duplicate RACI domain '{row.Domain}'."));
            if (!Schema.ControlDomains.ContainsKey(row.Domain))
                errors.Add(new ValidationError(row.SourceFile, row.Domain, $"Domain '{row.Domain}' is not a control domain."));
            CheckRole(pack, row.Responsible, row.SourceFile, row.Domain, errors, required: true, label: "responsible");
            CheckRole(pack, row.Accountable, row.SourceFile, row.Domain, errors, required: true, label: "accountable");
            foreach (var role in row.Consulted.Concat(row.Informed))
                CheckRole(pack, role, row.SourceFile, row.Domain, errors, required: true);
        }
    }

    private static void ValidateRules(ContentPack pack, List<ValidationError> errors)
    {
        foreach (var file in pack.Rules)
        {
            foreach (var condition in file.Conditions)
                CheckCondition(condition, pack, file.SourceFile, "", errors);
        }

        ValidateClassificationRules(pack, errors);
        ValidateDerivedRules(pack, errors);
        ValidateApplicabilityRules(pack, errors);
    }

    private static void ValidateClassificationRules(ContentPack pack, List<ValidationError> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in pack.ClassificationRules)
        {
            var file = rule.SourceFile;
            if (rule.Id.Length == 0)
            {
                errors.Add(new ValidationError(file, "", "Classification rule id is required."));
                continue;
            }

            if (!ids.Add(rule.Id))
                errors.Add(new ValidationError(file, rule.Id, $"Duplicate classification rule id '{rule.Id}'."));
            if (!Schema.IsKnown(Schema.ClassificationSteps, rule.Step))
                errors.Add(new ValidationError(file, rule.Id, $"Classification step '{rule.Step}' is not a known step."));
            if (rule.Level is not ("system" or "organisation"))
                errors.Add(new ValidationError(file, rule.Id, "Classification rule level must be system or organisation."));
            if (!string.IsNullOrEmpty(rule.Tier) && !Schema.IsKnown(Schema.Tiers, rule.Tier))
                errors.Add(new ValidationError(file, rule.Id, $"Tier '{rule.Tier}' is not a known tier."));
            if (!string.IsNullOrEmpty(rule.Confidence) && !Schema.IsKnown(Schema.Confidences, rule.Confidence))
                errors.Add(new ValidationError(file, rule.Id, "confidence must be determined or needs_review."));
            if (string.IsNullOrWhiteSpace(rule.Reason))
                errors.Add(new ValidationError(file, rule.Id, "reason is required."));
            CheckVerify(rule.Verify, rule.VerifyNote, file, rule.Id, errors);
            if (rule.Literacy && rule.Level != "organisation")
                errors.Add(new ValidationError(file, rule.Id, "literacy rules are organisation level."));
            CheckCondition(rule.When, pack, file, rule.Id, errors);
            foreach (var role in rule.Roles)
            {
                if (pack.Vocab.Sets.ContainsKey("ai_role") && !pack.Vocab.Contains("ai_role", role))
                    errors.Add(new ValidationError(file, rule.Id, $"Role '{role}' is not in vocabulary 'ai_role'."));
            }

            if (!string.IsNullOrEmpty(rule.AddRoleFromFact))
            {
                var fact = pack.Facts.Find(rule.AddRoleFromFact);
                if (fact is null || fact.Type != "string")
                    errors.Add(new ValidationError(file, rule.Id, $"add_role_from_fact '{rule.AddRoleFromFact}' must be a string fact."));
            }
        }
    }

    private static void ValidateDerivedRules(ContentPack pack, List<ValidationError> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in pack.DerivedFactRules)
        {
            var file = rule.SourceFile;
            if (rule.Id.Length == 0)
            {
                errors.Add(new ValidationError(file, "", "Derived fact rule id is required."));
                continue;
            }

            if (!ids.Add(rule.Id))
                errors.Add(new ValidationError(file, rule.Id, $"Duplicate derived fact rule id '{rule.Id}'."));
            var fact = pack.Facts.Find(rule.Fact);
            if (fact is null)
                errors.Add(new ValidationError(file, rule.Id, $"Fact '{rule.Fact}' is not in the registry."));
            else if (!fact.Derived || fact.Type != "boolean")
                errors.Add(new ValidationError(file, rule.Id, $"Fact '{rule.Fact}' must be a derived boolean."));

            var computed = !string.IsNullOrEmpty(rule.Compute);
            if (computed && !Schema.IsKnown(Schema.DerivedComputes, rule.Compute))
                errors.Add(new ValidationError(file, rule.Id, $"Unknown compute '{rule.Compute}'."));
            if (computed && (rule.When is not null || rule.Value is not null || rule.Otherwise is not null))
                errors.Add(new ValidationError(file, rule.Id, "A compute rule cannot also set when, value, or otherwise."));
            if (!computed && (rule.Value is null || rule.Otherwise is null))
                errors.Add(new ValidationError(file, rule.Id, "A condition rule needs value and otherwise."));
            if (rule.Compute == "list_nonempty")
            {
                var source = string.IsNullOrEmpty(rule.Source) ? null : pack.Facts.Find(rule.Source);
                if (source is null || source.Type != "list")
                    errors.Add(new ValidationError(file, rule.Id, "list_nonempty needs a list fact in source."));
            }

            CheckCondition(rule.When, pack, file, rule.Id, errors);
        }
    }

    private static void ValidateApplicabilityRules(ContentPack pack, List<ValidationError> errors)
    {
        var frameworkIds = new HashSet<string>(StringComparer.Ordinal);
        var ruleIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var set in pack.Applicability)
        {
            var file = set.Rules.Count > 0 ? set.Rules[0].SourceFile : "rules/applicability.yaml";
            if (set.Id.Length == 0)
            {
                errors.Add(new ValidationError(file, "", "Applicability framework id is required."));
                continue;
            }

            if (!frameworkIds.Add(set.Id))
                errors.Add(new ValidationError(file, set.Id, $"Duplicate applicability framework '{set.Id}'."));
            if (pack.Vocab.Sets.ContainsKey("frameworks") && !pack.Vocab.Contains("frameworks", set.Id))
                errors.Add(new ValidationError(file, set.Id, $"Framework '{set.Id}' is not in vocabulary 'frameworks'."));
            if (set.Rules.Count == 0)
            {
                errors.Add(new ValidationError(file, set.Id, "Applicability framework needs at least one rule."));
                continue;
            }

            var last = set.Rules[set.Rules.Count - 1];
            if (last.When is not null)
                errors.Add(new ValidationError(file, last.Id, "The last applicability rule must be unconditional."));

            foreach (var rule in set.Rules)
            {
                if (rule.Id.Length == 0)
                {
                    errors.Add(new ValidationError(file, set.Id, "Applicability rule id is required."));
                    continue;
                }

                if (!ruleIds.Add(rule.Id))
                    errors.Add(new ValidationError(file, rule.Id, $"Duplicate applicability rule id '{rule.Id}'."));
                if (!Schema.IsKnown(Schema.ApplicabilityResults, rule.Result))
                    errors.Add(new ValidationError(file, rule.Id, $"Applicability result '{rule.Result}' is not mandatory, voluntary, not_applicable, or needs_review."));
                if (string.IsNullOrWhiteSpace(rule.Reason))
                    errors.Add(new ValidationError(file, rule.Id, "reason is required."));
                CheckVerify(rule.Verify, rule.VerifyNote, file, rule.Id, errors);
                CheckCondition(rule.When, pack, file, rule.Id, errors);
            }
        }

        if (!pack.Vocab.Sets.TryGetValue("frameworks", out var expected))
            return;

        foreach (var id in expected)
        {
            if (!frameworkIds.Contains(id))
                errors.Add(new ValidationError("rules/applicability.yaml", id, $"Framework '{id}' has no applicability rules."));
        }
    }

    private static void ValidateReferences(ContentPack pack, List<ValidationError> errors)
    {
        var requirements = pack.Frameworks.SelectMany(bundle => bundle.Requirements).Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        var controls = pack.Controls.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        var evidence = pack.Evidence.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        var mappedRequirements = new HashSet<string>(StringComparer.Ordinal);
        var mappedControls = new HashSet<string>(StringComparer.Ordinal);

        foreach (var mapping in pack.Mappings)
        {
            if (mapping.Requirement.Length > 0 && !requirements.Contains(mapping.Requirement))
                errors.Add(new ValidationError(mapping.SourceFile, mapping.Requirement, $"Requirement '{mapping.Requirement}' does not exist."));
            else if (mapping.Requirement.Length > 0)
                mappedRequirements.Add(mapping.Requirement);

            foreach (var control in mapping.Controls)
            {
                if (!controls.Contains(control))
                    errors.Add(new ValidationError(mapping.SourceFile, mapping.Requirement, $"Control '{control}' does not exist."));
                else
                    mappedControls.Add(control);
            }
        }

        // SPEC §8: every control maps to at least one requirement. Catalogues stay
        // complete: false until their mappings exist. Enforce the rule when every
        // framework is complete, and on a pack with no frameworks.
        if (pack.Frameworks.All(bundle => bundle.Framework.Complete))
        {
            foreach (var control in pack.Controls)
            {
                if (control.Id.Length > 0 && !mappedControls.Contains(control.Id))
                    errors.Add(new ValidationError(control.SourceFile, control.Id, $"Control '{control.Id}' has no mapping."));
            }
        }

        foreach (var control in pack.Controls)
        {
            foreach (var evidenceId in control.Evidence)
            {
                if (!evidence.Contains(evidenceId))
                    errors.Add(new ValidationError(control.SourceFile, control.Id, $"Evidence '{evidenceId}' does not exist."));
            }
        }

        foreach (var bundle in pack.Frameworks.Where(bundle => bundle.Framework.Complete))
        {
            foreach (var requirement in bundle.Requirements)
            {
                if (!mappedRequirements.Contains(requirement.Id))
                    errors.Add(new ValidationError(requirement.SourceFile, requirement.Id, $"Requirement '{requirement.Id}' has no mapping and the framework is complete."));
            }
        }

        foreach (var policy in pack.Policies)
        {
            foreach (var clause in policy.Sections.SelectMany(section => section.Clauses))
            {
                foreach (var control in clause.Implements)
                {
                    if (!controls.Contains(control))
                        errors.Add(new ValidationError(policy.SourceFile, clause.Id, $"Control '{control}' does not exist."));
                }

                foreach (var source in clause.Sources)
                {
                    if (!requirements.Contains(source))
                        errors.Add(new ValidationError(policy.SourceFile, clause.Id, $"Requirement '{source}' does not exist."));
                }
            }
        }

        foreach (var risk in pack.Risks)
        {
            foreach (var mitigation in risk.Mitigations)
            {
                if (mitigation.Control.Length > 0 && !controls.Contains(mitigation.Control))
                    errors.Add(new ValidationError(risk.SourceFile, risk.Id, $"Control '{mitigation.Control}' does not exist."));
            }

            foreach (var reference in risk.Frameworks)
            {
                if (!requirements.Contains(reference))
                    errors.Add(new ValidationError(risk.SourceFile, risk.Id, $"Requirement '{reference}' does not exist."));
            }
        }

        foreach (var item in pack.Evidence)
        {
            foreach (var control in item.Controls)
            {
                if (!controls.Contains(control))
                    errors.Add(new ValidationError(item.SourceFile, item.Id, $"Control '{control}' does not exist."));
            }
        }
    }

    private static void ValidateApprovedDependencies(ContentPack pack, List<ValidationError> errors)
    {
        var requirementStatus = pack.Frameworks.SelectMany(bundle => bundle.Requirements)
            .Where(item => item.Id.Length > 0)
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Status, StringComparer.Ordinal);
        var controlStatus = pack.Controls.Where(item => item.Id.Length > 0)
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Status, StringComparer.Ordinal);
        var evidenceStatus = pack.Evidence.Where(item => item.Id.Length > 0)
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Status, StringComparer.Ordinal);

        foreach (var mapping in pack.Mappings.Where(item => item.Status == Schema.Approved))
        {
            if (requirementStatus.TryGetValue(mapping.Requirement, out var status) && status == Schema.Draft)
                errors.Add(new ValidationError(mapping.SourceFile, mapping.Requirement, $"Approved mapping depends on draft requirement '{mapping.Requirement}'."));
            foreach (var control in mapping.Controls)
            {
                if (controlStatus.TryGetValue(control, out var controlState) && controlState == Schema.Draft)
                    errors.Add(new ValidationError(mapping.SourceFile, mapping.Requirement, $"Approved mapping depends on draft control '{control}'."));
            }
        }

        foreach (var control in pack.Controls.Where(item => item.Status == Schema.Approved))
        {
            foreach (var evidenceId in control.Evidence)
            {
                if (evidenceStatus.TryGetValue(evidenceId, out var status) && status == Schema.Draft)
                    errors.Add(new ValidationError(control.SourceFile, control.Id, $"Approved control depends on draft evidence '{evidenceId}'."));
            }
        }

        foreach (var policy in pack.Policies)
        {
            foreach (var clause in policy.Sections.SelectMany(section => section.Clauses))
            {
                var approved = clause.Status == Schema.Approved || policy.Status == Schema.Approved;
                if (!approved)
                    continue;
                foreach (var control in clause.Implements)
                {
                    if (controlStatus.TryGetValue(control, out var status) && status == Schema.Draft)
                        errors.Add(new ValidationError(policy.SourceFile, clause.Id, $"Approved clause depends on draft control '{control}'."));
                }

                foreach (var source in clause.Sources)
                {
                    if (requirementStatus.TryGetValue(source, out var status) && status == Schema.Draft)
                        errors.Add(new ValidationError(policy.SourceFile, clause.Id, $"Approved clause depends on draft requirement '{source}'."));
                }

                if (policy.Status == Schema.Approved && clause.Status == Schema.Draft)
                    errors.Add(new ValidationError(policy.SourceFile, clause.Id, $"Approved policy depends on draft clause '{clause.Id}'."));
            }
        }

        foreach (var risk in pack.Risks.Where(item => item.Status == Schema.Approved))
        {
            foreach (var mitigation in risk.Mitigations)
            {
                if (controlStatus.TryGetValue(mitigation.Control, out var status) && status == Schema.Draft)
                    errors.Add(new ValidationError(risk.SourceFile, risk.Id, $"Approved risk depends on draft control '{mitigation.Control}'."));
            }

            foreach (var reference in risk.Frameworks)
            {
                if (requirementStatus.TryGetValue(reference, out var status) && status == Schema.Draft)
                    errors.Add(new ValidationError(risk.SourceFile, risk.Id, $"Approved risk depends on draft requirement '{reference}'."));
            }
        }
    }

    private static void CheckCondition(ConditionNode? condition, ContentPack pack, string file, string id, List<ValidationError> errors)
    {
        foreach (var leaf in ConditionParser.Leaves(condition))
        {
            if (pack.Facts.Find(leaf.Fact) is null)
                errors.Add(new ValidationError(file, id, $"Fact '{leaf.Fact}' is not in the registry."));
        }
    }

    private static void CheckRole(ContentPack pack, string? role, string file, string id, List<ValidationError> errors, bool required = false, string label = "owner_role")
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            if (required)
                errors.Add(new ValidationError(file, id, $"{label} is required."));
            return;
        }

        if (!pack.Vocab.Sets.ContainsKey("roles"))
            errors.Add(new ValidationError(file, id, "Vocabulary 'roles' is missing."));
        else if (!pack.Vocab.Contains("roles", role))
            errors.Add(new ValidationError(file, id, $"Role '{role}' is not in vocabulary 'roles'."));
    }

    private static void CheckScale(IReadOnlyList<RiskScaleLevel> levels, string name, string file, List<ValidationError> errors)
    {
        var scores = new HashSet<int>();
        foreach (var level in levels)
        {
            if (level.Score is < 1 or > 5)
                errors.Add(new ValidationError(file, name, $"{name} score must be from 1 to 5."));
            else if (!scores.Add(level.Score))
                errors.Add(new ValidationError(file, name, $"Duplicate {name} score {level.Score.ToString(CultureInfo.InvariantCulture)}."));
            if (string.IsNullOrWhiteSpace(level.Name) || string.IsNullOrWhiteSpace(level.Description))
                errors.Add(new ValidationError(file, name, $"{name} scale entries need a name and a description."));
        }
    }

    private static void CheckScorePair(int likelihood, int impact, string file, string id, string label, List<ValidationError> errors)
    {
        if (likelihood is < 1 or > 5 || impact is < 1 or > 5)
            errors.Add(new ValidationError(file, id, $"{label} likelihood and impact must be integers from 1 to 5."));
    }

    private static void RequireId(string id, string file, string kind, List<ValidationError> errors)
    {
        if (id.Length == 0)
            errors.Add(new ValidationError(file, "", $"{kind} id is required."));
    }

    private static void RequireStatus(string status, string file, string id, List<ValidationError> errors)
    {
        if (string.IsNullOrWhiteSpace(status))
            errors.Add(new ValidationError(file, id, "status is required."));
        else if (!Schema.IsKnown(Schema.Statuses, status))
            errors.Add(new ValidationError(file, id, "status must be draft, reviewed, or approved."));
    }

    private static void RequireSources(IReadOnlyList<SourceRef> sources, string file, string id, List<ValidationError> errors)
    {
        if (sources.Count == 0)
        {
            errors.Add(new ValidationError(file, id, "sources is required."));
            return;
        }

        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source.Type) || string.IsNullOrWhiteSpace(source.Cite))
                errors.Add(new ValidationError(file, id, "Each source needs a type and a cite."));
            CheckVerify(source.Verify, source.VerifyNote, file, id, errors);
        }
    }

    private static void CheckVerify(bool verify, string? note, string file, string id, List<ValidationError> errors)
    {
        if (verify && string.IsNullOrWhiteSpace(note))
            errors.Add(new ValidationError(file, id, "verify_note is required when verify is true."));
    }

    private static void CheckReviewedOn(string? reviewedOn, string file, string id, List<ValidationError> errors)
    {
        if (!string.IsNullOrEmpty(reviewedOn) && !IsoDate.TryParse(reviewedOn, out _))
            errors.Add(new ValidationError(file, id, $"reviewed_on '{reviewedOn}' is not a yyyy-MM-dd date."));
    }

    public static IReadOnlyList<ValidationError> Sort(IReadOnlyList<ValidationError> errors) =>
        errors.OrderBy(error => error.File, StringComparer.Ordinal)
            .ThenBy(error => error.Id, StringComparer.Ordinal)
            .ThenBy(error => error.Message, StringComparer.Ordinal)
            .ToArray();
}
