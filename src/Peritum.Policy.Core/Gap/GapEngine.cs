using System.Globalization;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Gap;

/// <summary>
/// Gap assessment for selected requirements.
/// A requirement is <c>met</c> when its mapping coverage is <c>full</c> and every applicable control is <c>implemented</c>.
/// It is <c>partial</c> when the mapping coverage is <c>partial</c> or any applicable control is <c>partial</c>.
/// Otherwise it is a <c>gap</c>.
/// Framework coverage percent is <c>floor(100 * met / total)</c> over that framework's selected requirements.
/// A control applies when its <c>applies_when</c> is true on the organisation bag, or on the system bag when the requirement names a system.
/// </summary>
public static class GapEngine
{
    public const string Met = "met";
    public const string Partial = "partial";
    public const string Gap = "gap";
    public const string Implemented = "implemented";
    public const string None = "none";
    public const string NeedsReview = "needs_review";
    public const string CompanyStatus = "company.status";
    public const string CompanyDefault = "company.default";
    public const string MissingStatus = "missing";

    public static GapRun Evaluate(
        Company company,
        IReadOnlyList<Control>? controls,
        IReadOnlyList<ControlMapping>? mappings,
        IReadOnlyList<SelectedRequirement>? requirements,
        DerivedFactSet facts)
    {
        if (facts is null)
            throw new ConditionEvaluationException("Fact bags are required.");

        var library = IndexControls(controls ?? []);
        var mapped = IndexMappings(mappings ?? []);
        var selected = IndexRequirements(requirements ?? []);
        var trace = new List<TraceEntry>();
        var statuses = ResolveStatuses(company, selected, mapped, library, trace);
        var gaps = new List<RequirementGap>(selected.Count);

        foreach (var requirement in selected)
        {
            var bag = BagFor(requirement, company, facts);
            mapped.TryGetValue(requirement.RequirementId, out var mapping);
            var rows = ApplicableControls(requirement, mapping, library, bag, trace);
            var result = Decide(mapping, rows, statuses);
            var factsUsed = FactsUsed(rows);
            gaps.Add(new RequirementGap
            {
                RequirementId = requirement.RequirementId,
                FrameworkId = requirement.FrameworkId,
                SystemId = requirement.SystemId,
                Result = result,
                MappingCoverage = mapping?.Coverage ?? "",
                Controls = rows.Where(row => row.Applies).Select(row => row.ControlId).ToArray(),
                FactsUsed = factsUsed,
            });
            trace.Add(Entry("gap", SubjectOf(requirement, company), requirement.RequirementId, result, factsUsed));
        }

        var coverage = Coverage(gaps, trace);
        return new GapRun
        {
            Controls = statuses.Values.OrderBy(item => item.ControlId, StringComparer.Ordinal).ToArray(),
            Requirements = gaps,
            Frameworks = coverage,
            Trace = trace,
        };
    }

    private static string Decide(
        ControlMapping? mapping,
        IReadOnlyList<ControlRow> rows,
        IReadOnlyDictionary<string, ControlAssessment> statuses)
    {
        var applicable = new List<string>();
        foreach (var row in rows)
        {
            if (row.Applies)
                applicable.Add(statuses[row.ControlId].Status);
        }

        var coverage = mapping?.Coverage ?? "";
        if (coverage == "full" && applicable.Count > 0 && applicable.All(status => status == Implemented))
            return Met;
        if (coverage == Partial || applicable.Any(status => status == Partial))
            return Partial;
        return Gap;
    }

    private static List<ControlRow> ApplicableControls(
        SelectedRequirement requirement,
        ControlMapping? mapping,
        IReadOnlyDictionary<string, Control> library,
        FactBag bag,
        List<TraceEntry> trace)
    {
        var rows = new List<ControlRow>();
        if (mapping is null)
            return rows;

        foreach (var controlId in (mapping.Controls ?? []).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal))
        {
            if (!library.TryGetValue(controlId, out var control))
                throw new ConditionEvaluationException(
                    $"Control '{controlId}' is mapped from '{requirement.RequirementId}' but is not in the library.");

            EvaluationResult eval;
            try
            {
                eval = ConditionEvaluator.Evaluate(control.AppliesWhen, bag);
            }
            catch (MissingFactException ex)
            {
                throw new ConditionEvaluationException($"Control '{control.Id}' reads missing fact '{ex.Fact}'.");
            }

            rows.Add(new ControlRow(control.Id, eval.Result, eval.FactsUsed));
            trace.Add(Entry(
                "control",
                SubjectOf(requirement, control.Id),
                requirement.RequirementId,
                eval.Result ? "selected" : "not_selected",
                eval.FactsUsed));
        }

        return rows;
    }

    private static Dictionary<string, ControlAssessment> ResolveStatuses(
        Company company,
        IReadOnlyList<SelectedRequirement> selected,
        IReadOnlyDictionary<string, ControlMapping> mapped,
        IReadOnlyDictionary<string, Control> library,
        List<TraceEntry> trace)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var requirement in selected)
        {
            if (!mapped.TryGetValue(requirement.RequirementId, out var mapping))
                continue;
            foreach (var controlId in mapping.Controls ?? [])
            {
                if (library.ContainsKey(controlId))
                    ids.Add(controlId);
            }
        }

        var controls = company.Controls ?? new CompanyControls();
        var stated = controls.Status ?? new Dictionary<string, string>(StringComparer.Ordinal);
        var assessments = new Dictionary<string, ControlAssessment>(StringComparer.Ordinal);
        foreach (var controlId in ids.OrderBy(id => id, StringComparer.Ordinal))
        {
            var assessment = StatusOf(controlId, stated, controls.Default);
            assessments[controlId] = assessment;
            trace.Add(Entry("control_status", controlId, assessment.RuleId, assessment.Status, []));
        }

        return assessments;
    }

    private static ControlAssessment StatusOf(
        string controlId,
        IReadOnlyDictionary<string, string> stated,
        string? fallback)
    {
        if (stated.TryGetValue(controlId, out var status))
        {
            return new ControlAssessment
            {
                ControlId = controlId,
                Status = Known(status) ? status : NeedsReview,
                RuleId = CompanyStatus,
            };
        }

        if (!string.IsNullOrEmpty(fallback))
        {
            return new ControlAssessment
            {
                ControlId = controlId,
                Status = Known(fallback) ? fallback : NeedsReview,
                RuleId = CompanyDefault,
            };
        }

        return new ControlAssessment
        {
            ControlId = controlId,
            Status = NeedsReview,
            RuleId = MissingStatus,
        };
    }

    private static bool Known(string status) => status is Implemented or Partial or None;

    private static List<FrameworkCoverage> Coverage(IReadOnlyList<RequirementGap> gaps, List<TraceEntry> trace)
    {
        var coverage = new List<FrameworkCoverage>();
        foreach (var group in gaps.GroupBy(gap => gap.FrameworkId, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var met = group.Count(gap => gap.Result == Met);
            var partial = group.Count(gap => gap.Result == Partial);
            var gapCount = group.Count(gap => gap.Result == Gap);
            var total = met + partial + gapCount;
            var percent = total == 0 ? 0 : (int)((long)met * 100 / total);
            coverage.Add(new FrameworkCoverage
            {
                FrameworkId = group.Key,
                Met = met,
                Partial = partial,
                Gap = gapCount,
                Total = total,
                Percent = percent,
            });
            trace.Add(Entry(
                "coverage",
                group.Key,
                "coverage",
                percent.ToString(CultureInfo.InvariantCulture),
                []));
        }

        return coverage;
    }

    private static FactBag BagFor(SelectedRequirement requirement, Company company, DerivedFactSet facts)
    {
        if (string.IsNullOrEmpty(requirement.SystemId))
            return facts.Organisation;

        try
        {
            return facts.System(requirement.SystemId);
        }
        catch (KeyNotFoundException)
        {
            throw new ConditionEvaluationException(
                $"Requirement '{requirement.RequirementId}' names unknown system '{requirement.SystemId}'.");
        }
    }

    private static string SubjectOf(SelectedRequirement requirement, Company company) =>
        string.IsNullOrEmpty(requirement.SystemId) ? company.Id : requirement.SystemId;

    private static string SubjectOf(SelectedRequirement requirement, string controlId)
    {
        var scope = string.IsNullOrEmpty(requirement.SystemId) ? "" : requirement.SystemId;
        return scope.Length == 0 ? controlId : scope + "/" + controlId;
    }

    private static string[] FactsUsed(IReadOnlyList<ControlRow> rows) =>
        rows.SelectMany(row => row.FactsUsed)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(fact => fact, StringComparer.Ordinal)
            .ToArray();

    private static Dictionary<string, Control> IndexControls(IReadOnlyList<Control> controls)
    {
        var index = new Dictionary<string, Control>(StringComparer.Ordinal);
        foreach (var control in controls)
        {
            if (!index.TryAdd(control.Id, control))
                throw new ConditionEvaluationException($"Control '{control.Id}' is duplicated.");
        }

        return index;
    }

    private static Dictionary<string, ControlMapping> IndexMappings(IReadOnlyList<ControlMapping> mappings)
    {
        var index = new Dictionary<string, ControlMapping>(StringComparer.Ordinal);
        foreach (var mapping in mappings)
        {
            if (!index.TryAdd(mapping.Requirement, mapping))
                throw new ConditionEvaluationException($"Requirement '{mapping.Requirement}' has more than one mapping.");
        }

        return index;
    }

    private static List<SelectedRequirement> IndexRequirements(IReadOnlyList<SelectedRequirement> requirements)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var ordered = requirements
            .OrderBy(item => item.RequirementId, StringComparer.Ordinal)
            .ThenBy(item => item.SystemId, StringComparer.Ordinal)
            .ToList();
        foreach (var requirement in ordered)
        {
            var key = requirement.RequirementId + "\n" + requirement.SystemId;
            if (!seen.Add(key))
                throw new ConditionEvaluationException(
                    $"Requirement '{requirement.RequirementId}' is selected twice for the same subject.");
        }

        return ordered;
    }

    private static TraceEntry Entry(string step, string subject, string ruleId, string result, IReadOnlyList<string> facts) =>
        new()
        {
            Step = step,
            Subject = subject,
            RuleId = ruleId,
            Result = result,
            FactsUsed = facts,
        };

    private sealed record ControlRow(string ControlId, bool Applies, IReadOnlyList<string> FactsUsed);
}
