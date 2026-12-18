using System.Globalization;
using System.Text.RegularExpressions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Content.Validation;

public static class CompanyValidator
{
    private static readonly Regex CompanyIdPattern = new("^[a-z0-9][a-z0-9-]*$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex ControlIdPattern = new("^PAI-[A-Z]+-\\d+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<ValidationError> Validate(Company company, ContentPack pack, string sourceFile)
    {
        var errors = new List<ValidationError>();
        var file = sourceFile.Length == 0 ? company.SourceFile : sourceFile;
        if (!CompanyIdPattern.IsMatch(company.Id))
            errors.Add(new ValidationError(file, company.Id,
                $"Company id '{company.Id}' must use lowercase letters, digits and dashes only, for example '{Slug(company.Id.Length > 0 ? company.Id : company.Name)}'."));
        var orgBag = FactResolver.ResolveOrganisation(company);
        CheckBag(orgBag, pack, file, company.Id, errors, prefix: "org.");
        var systemIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var system in company.AiSystems)
        {
            if (system.Id.Length == 0)
                continue;
            if (!systemIds.Add(system.Id))
                errors.Add(new ValidationError(file, system.Id, $"Duplicate AI system id '{system.Id}'."));
            if (system.Name.Length == 0)
                errors.Add(new ValidationError(file, system.Id, "name is required."));
            var systemBag = FactResolver.ResolveSystem(company, system);
            CheckBag(systemBag, pack, file, system.Id, errors, prefix: "system.");
        }

        foreach (var role in company.Profile.Roles.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            if (!pack.Vocab.Contains("roles", role))
                errors.Add(new ValidationError(file, company.Id, $"Role '{role}' is not in vocabulary 'roles'."));
        }

        CheckControlStatus(company, pack, file, errors);
        foreach (var item in company.RiskOverrides)
            CheckOverride(company, pack, file, item, errors);
        return errors;
    }

    private static void CheckBag(FactBag bag, ContentPack pack, string file, string id, List<ValidationError> errors, string prefix)
    {
        foreach (var path in bag.Paths.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(path => path, StringComparer.Ordinal))
        {
            // An empty list is the default for a list the file leaves out, so there is nothing to check.
            if (!bag.TryGet(path, out var value) || value is null || value is ListFact { Items.Count: 0 })
                continue;
            var fact = pack.Facts.Find(path);
            if (fact is null)
            {
                errors.Add(new ValidationError(file, id, $"Fact '{path}' is not in the registry."));
                continue;
            }

            if (fact.Derived)
                errors.Add(new ValidationError(file, id, $"Fact '{path}' is derived and cannot be set on the company file."));
            if (!TypeMatches(fact, value))
                errors.Add(new ValidationError(file, id, $"Fact '{path}' must be {Describe(fact)}."));
            else if (!string.IsNullOrEmpty(fact.Vocabulary))
                CheckVocabulary(pack, fact, value, file, id, errors);
        }
    }

    /// <summary>
    /// Checks a valid company file is complete enough to run: every yes/no answer and every answer chosen from a list is set.
    /// The rules read these answers and the engine never guesses, so a run without them would stop halfway.
    /// Validate() accepts unfinished drafts; this check is for Run.
    /// </summary>
    public static IReadOnlyList<ValidationError> ReadyToRun(Company company, ContentPack pack, string sourceFile)
    {
        var errors = new List<ValidationError>();
        var file = sourceFile.Length == 0 ? company.SourceFile : sourceFile;
        CheckRequired(FactResolver.ResolveOrganisation(company), pack, file, company.Id, "org.", "", errors);
        // Policies name these roles in their text and owners, so each needs a person or team.
        if (pack.Vocab.Sets.TryGetValue("roles", out var roles))
        {
            foreach (var role in roles.OrderBy(item => item, StringComparer.Ordinal))
            {
                if (!company.Profile.Roles.TryGetValue(role, out var holder) || string.IsNullOrWhiteSpace(holder))
                    errors.Add(new ValidationError(file, company.Id, $"Role '{role}' has no name. Name the person or team, for example '{RoleExample(role)}'."));
            }
        }

        foreach (var system in company.AiSystems.Where(item => item.Id.Length > 0))
            CheckRequired(FactResolver.ResolveSystem(company, system), pack, file, system.Id, "system.", $"AI system '{system.Id}': ", errors);
        return errors;
    }

    private static void CheckRequired(FactBag bag, ContentPack pack, string file, string id, string prefix, string label, List<ValidationError> errors)
    {
        foreach (var fact in pack.Facts.Facts.Where(item => item.Path.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(item => item.Path, StringComparer.Ordinal))
        {
            if (fact.Derived || fact.Path.StartsWith(prefix + "roles.", StringComparison.Ordinal))
                continue;
            var required = fact.Type == "boolean" || fact.Type == "string" && !string.IsNullOrEmpty(fact.Vocabulary);
            if (!required || bag.TryGet(fact.Path, out var value) && value is not null)
                continue;
            var field = fact.Path[prefix.Length..];
            var hint = fact.Type == "boolean" ? "Choose yes or no." : $"Choose one value from '{fact.Vocabulary}'.";
            errors.Add(new ValidationError(file, id, $"{label}'{field}' has no answer. {hint}"));
        }
    }

    private static string RoleExample(string role) => role switch
    {
        "executive_owner" => "CEO",
        "ai_governance_lead" => "Head of Risk",
        "dpo" => "External DPO",
        "ciso" => "IT Manager",
        _ => "Operations Manager",
    };

    private static string Slug(string text)
    {
        var lower = Regex.Replace(text.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        return lower.Length == 0 ? "my-company" : lower;
    }

    private static bool TypeMatches(FactDefinition fact, FactValue value) => fact.Type switch
    {
        "boolean" => value is BoolFact,
        "integer" => value is NumberFact number && number.Value == decimal.Truncate(number.Value),
        "string" => value is StringFact,
        "date" => value is StringFact text && IsoDate.TryParse(text.Value, out _),
        "list" => value is ListFact list && list.Items.All(item => ItemMatches(fact.ItemType, item)),
        _ => false,
    };

    private static bool ItemMatches(string? itemType, FactValue item) => itemType switch
    {
        "string" => item is StringFact,
        "integer" => item is NumberFact number && number.Value == decimal.Truncate(number.Value),
        _ => false,
    };

    private static void CheckVocabulary(ContentPack pack, FactDefinition fact, FactValue value, string file, string id, List<ValidationError> errors)
    {
        var set = fact.Vocabulary!;
        if (!pack.Vocab.Sets.ContainsKey(set))
        {
            errors.Add(new ValidationError(file, id, $"Vocabulary '{set}' is not in vocab.yaml."));
            return;
        }

        if (value is StringFact text && !pack.Vocab.Contains(set, text.Value))
            errors.Add(new ValidationError(file, id, $"Value '{text.Value}' is not in vocabulary '{set}'."));
        if (value is ListFact list)
        {
            foreach (var item in list.Items.OfType<StringFact>())
            {
                if (pack.Vocab.Contains(set, item.Value))
                    continue;
                var law = set == "voluntary_frameworks"
                    ? pack.Frameworks.FirstOrDefault(bundle => bundle.Framework.Id == item.Value && bundle.Framework.Type == "law")
                    : null;
                errors.Add(law is not null
                    ? new ValidationError(file, id, $"'{item.Value}' is a law, not a voluntary framework. Laws apply by their own rules, so remove it from voluntary frameworks.")
                    : new ValidationError(file, id, $"Value '{item.Value}' is not in vocabulary '{set}'."));
            }
        }
    }

    private static void CheckControlStatus(Company company, ContentPack pack, string file, List<ValidationError> errors)
    {
        if (company.Controls.Default is { } fallback && !KnownStatus(pack, fallback))
            errors.Add(new ValidationError(file, company.Id, $"controls.default '{fallback}' must be none, partial, or implemented."));
        foreach (var pair in company.Controls.Status.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!ControlIdPattern.IsMatch(pair.Key))
                errors.Add(new ValidationError(file, company.Id, $"Control id '{pair.Key}' must look like PAI-DOM-01."));
            if (!KnownStatus(pack, pair.Value))
                errors.Add(new ValidationError(file, company.Id, $"Control status '{pair.Value}' must be none, partial, or implemented."));
        }
    }

    private static bool KnownStatus(ContentPack pack, string value) =>
        pack.Vocab.Sets.ContainsKey("control_status")
            ? pack.Vocab.Contains("control_status", value)
            : value is "none" or "partial" or "implemented";

    private static void CheckOverride(Company company, ContentPack pack, string file, RiskOverride item, List<ValidationError> errors)
    {
        var id = item.Risk.Length == 0 ? company.Id : item.Risk;
        if (item.Risk.Length == 0)
            errors.Add(new ValidationError(file, id, "risk is required."));
        else if (pack.Risks.All(risk => !string.Equals(risk.Id, item.Risk, StringComparison.Ordinal)))
            errors.Add(new ValidationError(file, id, $"Unknown risk '{item.Risk}'."));

        var scenario = pack.Risks.FirstOrDefault(risk => string.Equals(risk.Id, item.Risk, StringComparison.Ordinal));
        if (scenario?.Level == "system")
        {
            if (string.IsNullOrWhiteSpace(item.System))
                errors.Add(new ValidationError(file, id, "system is required for a system-level risk."));
            else if (company.AiSystems.All(system => !string.Equals(system.Id, item.System, StringComparison.Ordinal)))
                errors.Add(new ValidationError(file, id, $"Unknown system '{item.System}'."));
        }
        else if (scenario?.Level == "org" && !string.IsNullOrWhiteSpace(item.System))
        {
            errors.Add(new ValidationError(file, id, "system must be omitted for an organisation risk."));
        }
        else if (scenario is null && !string.IsNullOrWhiteSpace(item.System) &&
                 company.AiSystems.All(system => !string.Equals(system.Id, item.System, StringComparison.Ordinal)))
        {
            errors.Add(new ValidationError(file, id, $"Unknown system '{item.System}'."));
        }

        if (item.Inherent is null && item.Residual is null)
            errors.Add(new ValidationError(file, id, "At least one of inherent or residual is required."));
        CheckPair(item.Inherent, "inherent", file, id, errors);
        CheckPair(item.Residual, "residual", file, id, errors);
        if (string.IsNullOrWhiteSpace(item.Reason))
            errors.Add(new ValidationError(file, id, "reason is required."));
        if (string.IsNullOrWhiteSpace(item.Reviewer))
            errors.Add(new ValidationError(file, id, "reviewer is required."));
        if (item.Date is null)
            errors.Add(new ValidationError(file, id, "date is required."));
        if (!string.IsNullOrWhiteSpace(item.Decision) && !Schema.IsKnown(Schema.RiskDecisions, item.Decision))
            errors.Add(new ValidationError(file, id, "decision must be mitigate, accept, transfer, or avoid."));

        if (string.Equals(item.Risk, Schema.ProhibitedPracticeRiskId, StringComparison.Ordinal))
        {
            if (IsDownward(item.Inherent) || IsDownward(item.Residual))
                errors.Add(new ValidationError(file, id, "RSK-LEGAL-00 cannot be overridden downward."));
            if (!string.IsNullOrWhiteSpace(item.Decision) && !string.Equals(item.Decision, "avoid", StringComparison.Ordinal))
                errors.Add(new ValidationError(file, id, "RSK-LEGAL-00 decision may only be avoid."));
        }
    }

    private static void CheckPair(ScorePair? pair, string label, string file, string id, List<ValidationError> errors)
    {
        if (pair is null)
            return;
        if (pair.Likelihood is null && pair.Impact is null)
            errors.Add(new ValidationError(file, id, $"{label} score is empty."));
        CheckComponent(pair.Likelihood, label + " likelihood", file, id, errors);
        CheckComponent(pair.Impact, label + " impact", file, id, errors);
    }

    private static void CheckComponent(int? score, string label, string file, string id, List<ValidationError> errors)
    {
        if (score is null)
            return;
        if (score is < 1 or > 5)
            errors.Add(new ValidationError(file, id, $"{label} must be an integer from 1 to 5."));
    }

    private static bool IsDownward(ScorePair? pair) =>
        pair is not null && (pair.Likelihood is < Schema.ProhibitedPracticeScore || pair.Impact is < Schema.ProhibitedPracticeScore);

    private static string Describe(FactDefinition fact) => fact.Type switch
    {
        "list" => $"a list of {fact.ItemType}",
        "date" => "a yyyy-MM-dd date",
        _ => "a " + fact.Type,
    };
}
