using System.Globalization;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Facts;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Risk;

/// <summary>
/// Scores catalogue scenarios per docs/RISK-METHOD.md.
/// Inherent is the clamped base plus modifiers. Residual subtracts control credit, capped at 3 per dimension.
/// A prohibited system is forced to RSK-LEGAL-00 at 5×5. Reviewer overrides change the effective score only.
/// </summary>
public static class RiskEngine
{
    public const string Mitigate = "mitigate";
    public const string CeaseRedesign = "cease/redesign";
    public const string Implemented = "implemented";
    public const string Partial = "partial";
    public const string None = "none";
    public const int ReductionCap = 3;

    public const string BandLow = "Low";
    public const string BandMedium = "Medium";
    public const string BandHigh = "High";
    public const string BandCritical = "Critical";

    public static RiskRun Evaluate(
        Company company,
        IReadOnlyList<RiskScenario>? scenarios,
        DerivedFactSet facts,
        ClassificationRun? classification)
    {
        if (company is null)
            throw new ConditionEvaluationException("A company is required.");
        if (facts is null)
            throw new ConditionEvaluationException("Fact bags are required.");

        var appetite = company.Profile.RiskAppetite ?? "";
        var threshold = AppetiteThreshold(appetite);
        var library = Index(scenarios ?? []);
        var prohibited = ProhibitedSystems(company, classification);
        if (prohibited.Count > 0 && !library.ContainsKey(Schema.ProhibitedPracticeRiskId))
            throw new ConditionEvaluationException("A prohibited system requires RSK-LEGAL-00 in the risk catalogue.");
        var trace = new List<TraceEntry>();
        var engineRows = new List<RiskAssessment>();

        foreach (var scenario in library.Values.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            if (string.Equals(scenario.Id, Schema.ProhibitedPracticeRiskId, StringComparison.Ordinal))
            {
                foreach (var systemId in prohibited.OrderBy(id => id, StringComparer.Ordinal))
                    engineRows.Add(ScoreProhibited(company, scenario, systemId, facts, classification, trace));
                continue;
            }

            if (scenario.Level == "org")
            {
                var eval = Eval(scenario.Trigger, facts.Organisation, scenario.Id);
                if (!eval.Result)
                {
                    trace.Add(Entry("risk", company.Id, scenario.Id, "not_triggered", eval.FactsUsed));
                    continue;
                }

                engineRows.Add(Score(company, scenario, systemId: "", facts.Organisation, eval.FactsUsed, trace));
                continue;
            }

            if (scenario.Level != "system")
                throw new ConditionEvaluationException($"Risk '{scenario.Id}' level '{scenario.Level}' is not org or system.");

            foreach (var system in (company.AiSystems ?? []).OrderBy(item => item.Id, StringComparer.Ordinal))
            {
                var bag = BagFor(facts, scenario.Id, system.Id);
                var eval = Eval(scenario.Trigger, bag, scenario.Id);
                if (!eval.Result)
                {
                    trace.Add(Entry("risk", system.Id, scenario.Id, "not_triggered", eval.FactsUsed));
                    continue;
                }

                engineRows.Add(Score(company, scenario, system.Id, bag, eval.FactsUsed, trace));
            }
        }

        var byKey = new Dictionary<string, RiskAssessment>(StringComparer.Ordinal);
        foreach (var row in engineRows)
        {
            if (!byKey.TryAdd(Key(row.RiskId, row.SystemId), row))
                throw new ConditionEvaluationException($"Risk '{row.RiskId}' was scored twice for the same subject.");
        }

        var seenOverrides = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in company.RiskOverrides ?? [])
        {
            var systemId = item.System ?? "";
            var key = Key(item.Risk, systemId);
            if (!seenOverrides.Add(key))
                throw new ConditionEvaluationException($"Risk '{item.Risk}' is overridden twice for the same subject.");
            if (!library.TryGetValue(item.Risk, out var scenario))
                throw new ConditionEvaluationException($"Unknown risk '{item.Risk}'.");
            RejectIllegalOverride(scenario, item, company);

            if (!byKey.TryGetValue(key, out var engine))
            {
                var added = ReviewerAdded(company, scenario, systemId);
                byKey[key] = ApplyOverride(added, item, scenario, trace);
                continue;
            }

            byKey[key] = ApplyOverride(engine, item, scenario, trace);
        }

        var register = byKey.Values
            .Select(row => Finalize(row, threshold))
            .OrderBy(row => row.RiskId, StringComparer.Ordinal)
            .ThenBy(row => row.SystemId, StringComparer.Ordinal)
            .ToArray();

        foreach (var row in register.Where(row => row.AboveAppetite))
        {
            trace.Add(Entry(
                "risk_treatment",
                Subject(row.RiskId, row.SystemId),
                "appetite-" + appetite,
                row.ProposedTreatment ?? "",
                ["org.risk_appetite"]));
        }

        return new RiskRun
        {
            Appetite = appetite,
            AppetiteThreshold = threshold,
            Register = register,
            Treatment = register.Where(row => row.AboveAppetite).ToArray(),
            Disagreements = register.Where(row => row.Disagreement)
                .OrderByDescending(row => row.ScoreDifference ?? 0)
                .ThenBy(row => row.RiskId, StringComparer.Ordinal)
                .ThenBy(row => row.SystemId, StringComparer.Ordinal)
                .ToArray(),
            TriggerGaps = register.Where(row => row.ReviewerAdded).ToArray(),
            InherentHeat = Heat(register, row => row.InherentLikelihood, row => row.InherentImpact),
            EngineResidualHeat = Heat(register, row => row.ResidualLikelihood, row => row.ResidualImpact),
            EffectiveHeat = Heat(register, row => row.EffectiveLikelihood, row => row.EffectiveImpact),
            Trace = trace,
        };
    }

    public static int AppetiteThreshold(string? appetite) => appetite switch
    {
        "low" => 5,
        "moderate" => 10,
        "high" => 15,
        _ => throw new ConditionEvaluationException($"Risk appetite '{appetite}' is not low, moderate, or high."),
    };

    public static string Band(int score) => score switch
    {
        <= 4 => BandLow,
        <= 9 => BandMedium,
        <= 16 => BandHigh,
        _ => BandCritical,
    };

    public static bool IsDisagreement(int? engineScore, string? engineBand, int? effectiveScore, string? effectiveBand)
    {
        if (engineScore is null || effectiveScore is null || engineBand is null || effectiveBand is null)
            return false;
        if (!string.Equals(engineBand, effectiveBand, StringComparison.Ordinal))
            return true;
        return Math.Abs(effectiveScore.Value - engineScore.Value) >= 5;
    }

    public static string Subject(string riskId, string? systemId) =>
        string.IsNullOrEmpty(systemId) ? riskId : riskId + "+" + systemId;

    private static RiskAssessment Score(
        Company company,
        RiskScenario scenario,
        string systemId,
        FactBag bag,
        IReadOnlyList<string> triggerFacts,
        List<TraceEntry> trace)
    {
        if (scenario.Base is null)
            throw new ConditionEvaluationException($"Risk '{scenario.Id}' has no base score.");

        var facts = new List<string>(triggerFacts);
        var modifiers = new List<AppliedModifier>();
        var deltaL = 0;
        var deltaI = 0;
        foreach (var modifier in scenario.Modifiers ?? [])
        {
            var eval = Eval(modifier.When, bag, scenario.Id);
            if (!eval.Result)
                continue;
            deltaL += modifier.Likelihood;
            deltaI += modifier.Impact;
            facts.AddRange(eval.FactsUsed);
            modifiers.Add(new AppliedModifier
            {
                Likelihood = modifier.Likelihood,
                Impact = modifier.Impact,
                Reason = modifier.Reason ?? "",
                FactsUsed = Sorted(eval.FactsUsed),
            });
        }

        var inherentL = Clamp(scenario.Base.Likelihood + deltaL);
        var inherentI = Clamp(scenario.Base.Impact + deltaI);
        var (mitigations, proposed, creditL, creditI, fullL, fullI) = Mitigations(company, scenario, ignoreCredit: false);
        var residualL = Math.Max(1, inherentL - Reduction(creditL));
        var residualI = Math.Max(1, inherentI - Reduction(creditI));
        var targetL = Math.Max(1, inherentL - Reduction(fullL));
        var targetI = Math.Max(1, inherentI - Reduction(fullI));
        var used = Sorted(facts);
        var subject = string.IsNullOrEmpty(systemId) ? company.Id : systemId;
        trace.Add(Entry("risk", subject, scenario.Id, Pair(residualL, residualI), used));

        return WithScores(company, scenario, systemId, inherentL, inherentI, residualL, residualI, targetL, targetI,
            modifiers, mitigations, proposed, used, prohibited: false);
    }

    private static RiskAssessment ScoreProhibited(
        Company company,
        RiskScenario scenario,
        string systemId,
        DerivedFactSet facts,
        ClassificationRun? classification,
        List<TraceEntry> trace)
    {
        _ = BagFor(facts, scenario.Id, systemId);
        var (mitigations, _, _, _, _, _) = Mitigations(company, scenario, ignoreCredit: true);
        var used = ProhibitedFacts(classification, systemId);
        trace.Add(Entry("risk", systemId, scenario.Id, Pair(Schema.ProhibitedPracticeScore, Schema.ProhibitedPracticeScore), used));
        return WithScores(
            company,
            scenario,
            systemId,
            Schema.ProhibitedPracticeScore,
            Schema.ProhibitedPracticeScore,
            Schema.ProhibitedPracticeScore,
            Schema.ProhibitedPracticeScore,
            Schema.ProhibitedPracticeScore,
            Schema.ProhibitedPracticeScore,
            [],
            mitigations,
            [],
            used,
            prohibited: true);
    }

    private static RiskAssessment WithScores(
        Company company,
        RiskScenario scenario,
        string systemId,
        int inherentL,
        int inherentI,
        int residualL,
        int residualI,
        int targetL,
        int targetI,
        IReadOnlyList<AppliedModifier> modifiers,
        IReadOnlyList<AppliedMitigation> mitigations,
        IReadOnlyList<AppliedMitigation> proposed,
        IReadOnlyList<string> facts,
        bool prohibited)
    {
        var inherent = inherentL * inherentI;
        var residual = residualL * residualI;
        var target = targetL * targetI;
        return new RiskAssessment
        {
            RiskId = scenario.Id,
            Title = scenario.Title,
            Level = scenario.Level,
            SystemId = systemId,
            Category = scenario.Category,
            ProhibitedOverride = prohibited,
            InherentLikelihood = inherentL,
            InherentImpact = inherentI,
            InherentScore = inherent,
            InherentBand = Band(inherent),
            Modifiers = modifiers,
            Mitigations = mitigations,
            ResidualLikelihood = residualL,
            ResidualImpact = residualI,
            ResidualScore = residual,
            ResidualBand = Band(residual),
            EffectiveLikelihood = residualL,
            EffectiveImpact = residualI,
            EffectiveScore = residual,
            EffectiveBand = Band(residual),
            ProposedControls = proposed,
            OwnerRole = scenario.OwnerRole,
            OwnerName = OwnerName(company, scenario.OwnerRole),
            TargetLikelihood = targetL,
            TargetImpact = targetI,
            TargetScore = target,
            TargetBand = Band(target),
            Frameworks = Sorted(scenario.Frameworks ?? []),
            FactsUsed = facts,
        };
    }

    private static RiskAssessment ReviewerAdded(Company company, RiskScenario scenario, string systemId)
    {
        var (mitigations, proposed, _, _, _, _) = Mitigations(company, scenario, ignoreCredit: false);
        return new RiskAssessment
        {
            RiskId = scenario.Id,
            Title = scenario.Title,
            Level = scenario.Level,
            SystemId = systemId,
            Category = scenario.Category,
            ReviewerAdded = true,
            Mitigations = mitigations,
            ProposedControls = proposed,
            OwnerRole = scenario.OwnerRole,
            OwnerName = OwnerName(company, scenario.OwnerRole),
            Frameworks = Sorted(scenario.Frameworks ?? []),
        };
    }

    private static RiskAssessment ApplyOverride(
        RiskAssessment row,
        RiskOverride item,
        RiskScenario scenario,
        List<TraceEntry> trace)
    {
        RejectDownward(row, item);
        var inherent = ResolvePair(item.Inherent, row.InherentLikelihood, row.InherentImpact);
        var residualGiven = item.Residual is not null && (item.Residual.Likelihood is not null || item.Residual.Impact is not null);
        var residual = residualGiven
            ? ResolvePair(item.Residual, row.ResidualLikelihood, row.ResidualImpact)
            : new ResolvedScore(row.ResidualLikelihood, row.ResidualImpact, row.ResidualScore, row.ResidualBand);

        var disagreement = IsDisagreement(row.ResidualScore, row.ResidualBand, residual.Score, residual.BandName);
        int? difference = row.ResidualScore is int engine && residual.Score is int reviewer
            ? Math.Abs(reviewer - engine)
            : null;

        trace.Add(Entry(
            "risk_override",
            Subject(row.RiskId, row.SystemId),
            scenario.Id,
            Arrow(row.ResidualScore, residual.Score),
            string.IsNullOrWhiteSpace(item.Reason) ? [] : [item.Reason]));

        return row with
        {
            ReviewerInherentLikelihood = inherent.Likelihood,
            ReviewerInherentImpact = inherent.Impact,
            ReviewerInherentScore = inherent.Score,
            ReviewerInherentBand = inherent.BandName,
            ReviewerResidualLikelihood = residualGiven ? residual.Likelihood : null,
            ReviewerResidualImpact = residualGiven ? residual.Impact : null,
            ReviewerResidualScore = residualGiven ? residual.Score : null,
            ReviewerResidualBand = residualGiven ? residual.BandName : null,
            EffectiveLikelihood = residual.Likelihood,
            EffectiveImpact = residual.Impact,
            EffectiveScore = residual.Score,
            EffectiveBand = residual.BandName,
            Decision = string.IsNullOrWhiteSpace(item.Decision) ? null : item.Decision,
            ReviewerReason = item.Reason,
            Reviewer = item.Reviewer,
            ReviewerDate = item.Date,
            Disagreement = disagreement,
            ScoreDifference = difference,
        };
    }

    private static RiskAssessment Finalize(RiskAssessment row, int threshold)
    {
        var above = row.EffectiveScore is int score && score >= threshold;
        if (!above)
        {
            return row with
            {
                AboveAppetite = false,
                ProposedTreatment = null,
                ProposedControls = [],
                RoadmapDays = null,
                TargetLikelihood = null,
                TargetImpact = null,
                TargetScore = null,
                TargetBand = null,
            };
        }

        if (string.IsNullOrEmpty(row.EffectiveBand))
            throw new ConditionEvaluationException($"Risk '{row.RiskId}' is above appetite without a band.");

        return row with
        {
            AboveAppetite = true,
            ProposedTreatment = row.ProhibitedOverride ? CeaseRedesign : Mitigate,
            ProposedControls = row.ProhibitedOverride ? [] : row.ProposedControls,
            RoadmapDays = RoadmapDays(row.EffectiveBand),
        };
    }

    private readonly record struct ResolvedScore(int? Likelihood, int? Impact, int? Score, string? BandName);

    private static ResolvedScore ResolvePair(ScorePair? pair, int? engineL, int? engineI)
    {
        if (pair is null || (pair.Likelihood is null && pair.Impact is null))
            return new ResolvedScore(null, null, null, null);
        var likelihood = pair.Likelihood ?? engineL;
        var impact = pair.Impact ?? engineI;
        if (likelihood is not int l || impact is not int i)
            return new ResolvedScore(likelihood, impact, null, null);
        var score = l * i;
        return new ResolvedScore(l, i, score, Band(score));
    }

    private static (List<AppliedMitigation> All, List<AppliedMitigation> Proposed, decimal CreditL, decimal CreditI, decimal FullL, decimal FullI)
        Mitigations(Company company, RiskScenario scenario, bool ignoreCredit)
    {
        var all = new List<AppliedMitigation>();
        var creditL = 0m;
        var creditI = 0m;
        var fullL = 0m;
        var fullI = 0m;
        foreach (var mitigation in scenario.Mitigations ?? [])
        {
            var status = StatusOf(company, mitigation.Control);
            var credit = ignoreCredit ? 0m : mitigation.By * Weight(status);
            if (mitigation.Reduces == "likelihood")
            {
                creditL += credit;
                fullL += mitigation.By * TargetWeight(status);
            }
            else if (mitigation.Reduces == "impact")
            {
                creditI += credit;
                fullI += mitigation.By * TargetWeight(status);
            }
            else
            {
                throw new ConditionEvaluationException(
                    $"Risk '{scenario.Id}' mitigation reduces '{mitigation.Reduces}', not likelihood or impact.");
            }

            all.Add(new AppliedMitigation
            {
                Control = mitigation.Control,
                Reduces = mitigation.Reduces,
                By = mitigation.By,
                Status = status,
                Credit = credit,
            });
        }

        var proposed = all
            .Where(item => item.Status is None or Partial)
            .OrderByDescending(item => item.Credit)
            .ThenByDescending(item => item.By)
            .ThenBy(item => item.Control, StringComparer.Ordinal)
            .ThenBy(item => item.Reduces, StringComparer.Ordinal)
            .ToList();
        return (all, proposed, creditL, creditI, fullL, fullI);
    }

    private static void RejectIllegalOverride(RiskScenario scenario, RiskOverride item, Company company)
    {
        if (scenario.Level == "system")
        {
            if (string.IsNullOrWhiteSpace(item.System))
                throw new ConditionEvaluationException($"Risk '{scenario.Id}' is a system risk and needs a system id.");
            if ((company.AiSystems ?? []).All(system => !string.Equals(system.Id, item.System, StringComparison.Ordinal)))
                throw new ConditionEvaluationException($"Unknown system '{item.System}'.");
        }
        else if (!string.IsNullOrWhiteSpace(item.System))
        {
            throw new ConditionEvaluationException($"Risk '{scenario.Id}' is an organisation risk and cannot name a system.");
        }

        if (string.Equals(scenario.Id, Schema.ProhibitedPracticeRiskId, StringComparison.Ordinal))
        {
            if (IsDownward(item.Inherent) || IsDownward(item.Residual))
                throw new ConditionEvaluationException("RSK-LEGAL-00 cannot be overridden downward.");
            if (!string.IsNullOrWhiteSpace(item.Decision) && !string.Equals(item.Decision, "avoid", StringComparison.Ordinal))
                throw new ConditionEvaluationException("RSK-LEGAL-00 decision may only be avoid.");
        }
    }

    private static void RejectDownward(RiskAssessment row, RiskOverride item)
    {
        if (!row.ProhibitedOverride && !string.Equals(row.RiskId, Schema.ProhibitedPracticeRiskId, StringComparison.Ordinal))
            return;
        if (IsDownward(item.Inherent) || IsDownward(item.Residual))
            throw new ConditionEvaluationException("RSK-LEGAL-00 cannot be overridden downward.");
        if (!string.IsNullOrWhiteSpace(item.Decision) && !string.Equals(item.Decision, "avoid", StringComparison.Ordinal))
            throw new ConditionEvaluationException("RSK-LEGAL-00 decision may only be avoid.");
    }

    private static bool IsDownward(ScorePair? pair) =>
        pair is not null && (pair.Likelihood is < Schema.ProhibitedPracticeScore || pair.Impact is < Schema.ProhibitedPracticeScore);

    private static HashSet<string> ProhibitedSystems(Company company, ClassificationRun? classification)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (classification is null)
            return ids;
        foreach (var system in classification.Systems ?? [])
        {
            if (!string.Equals(system.Tier, "prohibited", StringComparison.Ordinal))
                continue;
            if ((company.AiSystems ?? []).All(item => !string.Equals(item.Id, system.SystemId, StringComparison.Ordinal)))
                throw new ConditionEvaluationException($"Prohibited system '{system.SystemId}' is not in the company file.");
            ids.Add(system.SystemId);
        }

        return ids;
    }

    private static string[] ProhibitedFacts(ClassificationRun? classification, string systemId)
    {
        var facts = new List<string>();
        foreach (var entry in classification?.Trace ?? [])
        {
            if (!string.Equals(entry.Subject, systemId, StringComparison.Ordinal))
                continue;
            if (!entry.RuleId.Contains("prohibited", StringComparison.Ordinal))
                continue;
            if (!entry.Result.StartsWith("matched", StringComparison.Ordinal))
                continue;
            facts.AddRange(entry.FactsUsed);
        }

        if (facts.Count == 0)
            facts.Add("classification.tier");
        return Sorted(facts);
    }

    private static string StatusOf(Company company, string controlId)
    {
        var controls = company.Controls ?? new CompanyControls();
        var stated = controls.Status ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (stated.TryGetValue(controlId, out var status))
            return status is Implemented or Partial or None ? status : None;
        return controls.Default is Implemented or Partial or None ? controls.Default : None;
    }

    private static decimal Weight(string status) => status switch
    {
        Implemented => 1m,
        Partial => 0.5m,
        _ => 0m,
    };

    private static decimal TargetWeight(string status) =>
        status is Implemented or Partial or None ? 1m : 0m;

    private static int Reduction(decimal credit)
    {
        if (credit <= 0)
            return 0;
        var floored = (int)decimal.Floor(credit);
        return floored <= 0 ? 0 : Math.Min(ReductionCap, floored);
    }

    private static int Clamp(int value) => Math.Clamp(value, 1, 5);

    private static int RoadmapDays(string band) => band switch
    {
        BandCritical => 30,
        BandHigh => 60,
        BandMedium => 90,
        _ => throw new ConditionEvaluationException($"Band '{band}' has no roadmap bucket."),
    };

    private static string? OwnerName(Company company, string? role)
    {
        if (string.IsNullOrEmpty(role))
            return null;
        var roles = company.Profile.Roles ?? new Dictionary<string, string>(StringComparer.Ordinal);
        return roles.TryGetValue(role, out var name) ? name : null;
    }

    private static EvaluationResult Eval(ConditionNode? condition, FactBag bag, string riskId)
    {
        try
        {
            return ConditionEvaluator.Evaluate(condition, bag);
        }
        catch (MissingFactException ex)
        {
            throw new ConditionEvaluationException($"Risk '{riskId}' reads missing fact '{ex.Fact}'.");
        }
    }

    private static FactBag BagFor(DerivedFactSet facts, string riskId, string systemId)
    {
        try
        {
            return facts.System(systemId);
        }
        catch (KeyNotFoundException)
        {
            throw new ConditionEvaluationException($"Risk '{riskId}' has no fact bag for system '{systemId}'.");
        }
    }

    private static Dictionary<string, RiskScenario> Index(IReadOnlyList<RiskScenario> scenarios)
    {
        var index = new Dictionary<string, RiskScenario>(StringComparer.Ordinal);
        foreach (var scenario in scenarios)
        {
            if (!index.TryAdd(scenario.Id, scenario))
                throw new ConditionEvaluationException($"Risk '{scenario.Id}' is duplicated.");
        }

        return index;
    }

    private static string Key(string riskId, string? systemId) => riskId + "\n" + (systemId ?? "");

    private static string Pair(int likelihood, int impact) =>
        likelihood.ToString(CultureInfo.InvariantCulture) + "x" +
        impact.ToString(CultureInfo.InvariantCulture) + "=" +
        (likelihood * impact).ToString(CultureInfo.InvariantCulture);

    private static string Arrow(int? engine, int? reviewer) =>
        (engine?.ToString(CultureInfo.InvariantCulture) ?? "") + "→" +
        (reviewer?.ToString(CultureInfo.InvariantCulture) ?? "");

    private static string[] Sorted(IEnumerable<string> values) =>
        values.Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray();

    private static IReadOnlyList<HeatCell> Heat(
        IReadOnlyList<RiskAssessment> rows,
        Func<RiskAssessment, int?> likelihood,
        Func<RiskAssessment, int?> impact)
    {
        var counts = new int[5, 5];
        foreach (var row in rows)
        {
            if (likelihood(row) is not int l || impact(row) is not int i)
                continue;
            if (l is < 1 or > 5 || i is < 1 or > 5)
                continue;
            counts[l - 1, i - 1]++;
        }

        var cells = new List<HeatCell>(25);
        for (var l = 1; l <= 5; l++)
        {
            for (var i = 1; i <= 5; i++)
            {
                cells.Add(new HeatCell
                {
                    Likelihood = l,
                    Impact = i,
                    Count = counts[l - 1, i - 1],
                });
            }
        }

        return cells;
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
}
