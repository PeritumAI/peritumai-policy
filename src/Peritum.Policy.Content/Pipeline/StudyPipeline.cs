using System.Globalization;
using Peritum.Policy.Core.Applicability;
using Peritum.Policy.Core.Assembly;
using Peritum.Policy.Core.Classification;
using Peritum.Policy.Core.Gap;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Risk;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.Content.Pipeline;

/// <summary>
/// Runs the engine pipeline and builds the study report.
/// Verify items are the verify flags on content the run selected, not the whole pack.
/// </summary>
public static class StudyPipeline
{
    public static StudyResult Run(ContentPack pack, Company company, DateOnly asOf)
    {
        if (pack is null)
            throw new ConditionEvaluationException("A content pack is required.");
        if (company is null)
            throw new ConditionEvaluationException("A company is required.");

        var classification = EuAiActClassifier.Classify(company, pack.DerivedFactRules, pack.ClassificationRules);
        var applicability = ApplicabilityEngine.Evaluate(
            company,
            pack.DerivedFactRules,
            pack.Applicability,
            classification,
            pack.Frameworks,
            asOf);
        var facts = DerivedFactEngine.Apply(company, pack.DerivedFactRules, []);
        var gaps = GapEngine.Evaluate(company, pack.Controls, pack.Mappings, applicability.Requirements, facts);
        var policies = PolicyAssemblyEngine.Assemble(pack.Policies, new PolicyAssemblyInput
        {
            CompanyId = company.Id,
            Organisation = facts.Organisation,
            Systems = facts.Systems,
            Variables = pack.Facts.Variables,
            AsOf = asOf,
            PackId = pack.Info.Id,
            PackVersion = pack.Info.Version,
            PackLawAsOf = pack.Info.LawAsOf,
        });
        var risks = RiskEngine.Evaluate(company, pack.Risks, facts, classification);

        var trace = new List<TraceEntry>(classification.Trace.Count + applicability.Trace.Count + gaps.Trace.Count + policies.Trace.Count + risks.Trace.Count);
        trace.AddRange(classification.Trace);
        trace.AddRange(applicability.Trace);
        trace.AddRange(gaps.Trace);
        trace.AddRange(policies.Trace);
        trace.AddRange(risks.Trace);

        var report = Build(pack, company, asOf, classification, applicability, gaps, policies, risks);
        return new StudyResult(report, trace);
    }

    /// <summary>
    /// Assembles policies with the plain-wording option. The study report keeps the formal text.
    /// </summary>
    public static IReadOnlyList<AssembledPolicy> AssemblePlain(ContentPack pack, Company company, DateOnly asOf)
    {
        var facts = DerivedFactEngine.Apply(company, pack.DerivedFactRules, []);
        var run = PolicyAssemblyEngine.Assemble(pack.Policies, new PolicyAssemblyInput
        {
            CompanyId = company.Id,
            Organisation = facts.Organisation,
            Systems = facts.Systems,
            Variables = pack.Facts.Variables,
            AsOf = asOf,
            PackId = pack.Info.Id,
            PackVersion = pack.Info.Version,
            PackLawAsOf = pack.Info.LawAsOf,
            Plain = true,
        });
        return run.Policies;
    }

    private static StudyReport Build(
        ContentPack pack,
        Company company,
        DateOnly asOf,
        ClassificationRun classification,
        ApplicabilityRun applicability,
        GapRun gaps,
        PolicyAssemblyRun policies,
        RiskRun risks)
    {
        var frameworkBundles = IndexFrameworks(pack);
        var requirements = IndexRequirements(pack);
        var controls = IndexControls(pack);
        var mappings = IndexMappings(pack);
        var ruleSets = IndexRuleSets(pack);
        var classRules = IndexClassRules(pack);
        var roles = company.Profile.Roles ?? new Dictionary<string, string>(StringComparer.Ordinal);

        var gapIndex = new Dictionary<string, RequirementGap>(StringComparer.Ordinal);
        foreach (var gap in gaps.Requirements)
            gapIndex[gap.RequirementId + "\u001f" + gap.SystemId] = gap;

        var coverageIndex = new Dictionary<string, FrameworkCoverage>(StringComparer.Ordinal);
        foreach (var row in gaps.Frameworks)
            coverageIndex[row.FrameworkId] = row;

        var systems = BuildSystems(company, classification, classRules);
        var frameworks = BuildFrameworks(applicability, frameworkBundles, coverageIndex);
        var obligations = BuildObligations(applicability, frameworkBundles, requirements, mappings, gapIndex);
        var studyPolicies = BuildPolicies(policies);
        var controlRows = BuildControls(gaps, controls, obligations);
        var riskRows = risks.Register.Select(row => ToRisk(row, roles)).ToArray();
        var disagreements = risks.Disagreements.Select(row => ToRisk(row, roles)).ToArray();
        var roadmap = BuildRoadmap(risks, roles);
        var review = BuildReview(pack, classification, applicability, gaps, policies, risks, classRules, ruleSets, requirements, mappings, controls, frameworkBundles);
        var crosswalk = BuildCrosswalk(pack, requirements);
        var soa27001 = BuildSoa("iso27001", applicability, frameworkBundles, gapIndex);
        var soa42001 = BuildSoa("iso42001", applicability, frameworkBundles, gapIndex);
        var evidence = BuildEvidence(pack, controlRows);
        var raci = BuildRaci(pack, roles);
        var coverage = BuildCoverage(gaps, frameworkBundles);

        var (met, partial, gapCount) = CountControls(controlRows);
        var totalControls = met + partial + gapCount;
        var (metW, partialW, gapW) = Widths(met, partial, gapCount);

        var determined = systems.Where(system => system.Confidence != Schema.Confidences[1]).ToArray();
        var inForce = obligations.Count(item => item.Temporal == "in_force");
        var upcoming = obligations.Count(item => item.Temporal == "upcoming");
        var next = obligations
            .Where(item => item.Temporal == "upcoming" && item.AppliesFrom.Length > 0)
            .OrderBy(item => item.AppliesFrom, StringComparer.Ordinal)
            .ThenBy(item => item.RequirementId, StringComparer.Ordinal)
            .FirstOrDefault();

        var above = riskRows.Where(row => row.AboveAppetite).ToArray();
        var draft = AnyDraft(obligations, studyPolicies, controlRows, pack, risks);

        var literacy = LiteracyLine(classification, classRules, company.Id);
        return new StudyReport
        {
            CompanyId = company.Id,
            CompanyName = company.Name,
            Fictional = company.Fictional == true,
            AsOf = asOf.ToString(IsoDate.Format, CultureInfo.InvariantCulture),
            PackId = pack.Info.Id,
            PackVersion = pack.Info.Version,
            PackHash = pack.Hash,
            PackLawAsOf = pack.Info.LawAsOf,
            Disclaimer = OutputCopy.Disclaimer,
            AiLiteracyApplies = classification.AiLiteracyApplies,
            LiteracyLine = literacy,
            GpaiDuties = classification.GpaiDuties,
            GpaiLine = classification.GpaiDuties ? "GPAI duties apply." : "No GPAI duties.",
            RiskAppetite = risks.Appetite,
            AppetiteThreshold = risks.AppetiteThreshold,
            SystemCount = systems.Count,
            TierProhibited = determined.Count(system => system.Tier == "prohibited"),
            TierHigh = determined.Count(system => system.Tier == "high"),
            TierLimited = determined.Count(system => system.Tier == "limited"),
            TierMinimal = determined.Count(system => system.Tier == "minimal"),
            TierOutOfScope = determined.Count(system => system.Tier == "out_of_scope"),
            TierReview = systems.Count(system => system.Confidence == "needs_review"),
            FrameworksMandatory = frameworks.Count(item => item.Result == "mandatory"),
            FrameworksVoluntary = frameworks.Count(item => item.Result == "voluntary"),
            FrameworksReview = frameworks.Count(item => item.Result == "needs_review"),
            FrameworkLine = FrameworkLine(frameworks),
            ObligationsInForce = inForce,
            ObligationsUpcoming = upcoming,
            NextDate = next?.AppliesFrom ?? "",
            NextDateLabel = next is null ? "" : next.Title.Length > 0 ? next.Title : next.RequirementId,
            ControlsMet = met,
            ControlsPartial = partial,
            ControlsGap = gapCount,
            ControlsTotal = totalControls,
            ControlMetWidth = metW,
            ControlPartialWidth = partialW,
            ControlGapWidth = gapW,
            ControlLine = string.Format(CultureInfo.InvariantCulture, "{0} met, {1} partial, {2} gaps out of {3} controls.", met, partial, gapCount, totalControls),
            RisksAboveAppetite = above.Length,
            BandCritical = above.Count(row => row.EffectiveBand == RiskEngine.BandCritical),
            BandHigh = above.Count(row => row.EffectiveBand == RiskEngine.BandHigh),
            BandMedium = above.Count(row => row.EffectiveBand == RiskEngine.BandMedium),
            BandLow = above.Count(row => row.EffectiveBand == RiskEngine.BandLow),
            ReviewNeeds = review.Count(item => item.Kind == "needs_review"),
            ReviewVerify = review.Count(item => item.Kind == "verify"),
            ReviewDiffer = review.Count(item => item.Kind == "disagreement"),
            AnyDraft = draft,
            ControlDomains = controlRows.Select(row => row.Domain).Where(domain => domain.Length > 0).Distinct(StringComparer.Ordinal).OrderBy(domain => domain, StringComparer.Ordinal).ToArray(),
            ControlFrameworks = controlRows.SelectMany(row => row.Frameworks).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            Systems = systems,
            Frameworks = frameworks,
            Obligations = obligations,
            Policies = studyPolicies,
            Controls = controlRows,
            Risks = riskRows,
            Heat = new StudyHeat
            {
                Inherent = HeatRows(risks.InherentHeat),
                EngineResidual = HeatRows(risks.EngineResidualHeat),
                Effective = HeatRows(risks.EffectiveHeat),
            },
            Iso27001Soa = soa27001,
            Iso42001Soa = soa42001,
            Evidence = evidence,
            Raci = raci,
            Roadmap = roadmap,
            FirstSteps = roadmap.Where(row => row.Days == 30).Take(5).ToArray(),
            Coverage = coverage,
            Disagreements = disagreements,
            Review = review,
            Crosswalk = crosswalk,
            LawSources = LawSources(pack, obligations),
            LawTexts = LawTexts(pack, obligations),
        };
    }

    // Backlog B2: the official wording of each requirement this company has to meet, from content/sources.
    // The full acts stay in the app (Library > Law texts) so each report stays small.
    private static StudyLawText[] LawTexts(ContentPack pack, IReadOnlyList<StudyObligation> obligations)
    {
        var quoted = new HashSet<string>(pack.Sources.Select(source => source.Folder), StringComparer.Ordinal);
        var ids = new HashSet<string>(obligations.Where(item => quoted.Contains(item.FrameworkId)).Select(item => item.RequirementId), StringComparer.Ordinal);
        return pack.Frameworks
            .Where(bundle => quoted.Contains(bundle.Framework.Id))
            .SelectMany(bundle => bundle.Requirements)
            .Where(requirement => ids.Contains(requirement.Id) && !string.IsNullOrWhiteSpace(requirement.Text))
            .OrderBy(requirement => requirement.Id, StringComparer.Ordinal)
            .Select(requirement => new StudyLawText
            {
                RequirementId = requirement.Id,
                FrameworkId = requirement.Id.Split(':')[0],
                Ref = requirement.Ref ?? "",
                Title = requirement.Title,
                Text = requirement.Text!.Trim(),
            })
            .ToArray();
    }

    private static StudyLawSource[] LawSources(ContentPack pack, IReadOnlyList<StudyObligation> obligations)
    {
        var used = new HashSet<string>(obligations.Select(item => item.FrameworkId), StringComparer.Ordinal);
        return pack.Sources
            .Where(source => used.Contains(source.Folder))
            .OrderBy(source => source.Folder, StringComparer.Ordinal)
            .Select(source => new StudyLawSource
            {
                FrameworkId = source.Folder,
                Title = source.Document.Title,
                Edition = source.Document.Edition,
                OfficialUrl = source.Document.OfficialUrl,
                Attribution = source.Document.Attribution,
            })
            .ToArray();
    }

    private static List<StudySystem> BuildSystems(
        Company company,
        ClassificationRun classification,
        IReadOnlyDictionary<string, ClassificationRule> rules)
    {
        var names = IndexSystemNames(company);
        var descriptions = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var system in company.AiSystems ?? [])
            descriptions[system.Id] = system.Description ?? "";

        var list = new List<StudySystem>();
        foreach (var system in classification.Systems)
        {
            names.TryGetValue(system.SystemId, out var name);
            descriptions.TryGetValue(system.SystemId, out var description);
            var why = new List<StudyWhy>();
            foreach (var entry in classification.Trace)
            {
                if (!string.Equals(entry.Subject, system.SystemId, StringComparison.Ordinal))
                    continue;
                if (entry.Result is not ("matched" or "matched_stop"))
                    continue;
                rules.TryGetValue(entry.RuleId, out var rule);
                why.Add(new StudyWhy
                {
                    RuleId = entry.RuleId,
                    Result = entry.Result,
                    Reason = rule?.Reason ?? "",
                    FactsUsed = entry.FactsUsed,
                });
            }

            var summary = system.Confidence == "needs_review"
                ? "Needs your review: " + JoinSentences(system.Reasons)
                : JoinSentences(system.Reasons);
            list.Add(new StudySystem
            {
                Id = system.SystemId,
                Name = string.IsNullOrEmpty(name) ? system.SystemId : name,
                Description = description ?? "",
                Tier = system.Tier,
                Confidence = system.Confidence,
                Roles = system.Roles,
                RoleText = RoleText(system.Roles),
                Transparency = system.Transparency,
                Gpai = system.Gpai,
                Reasons = system.Reasons,
                Summary = summary,
                Why = why,
            });
        }

        return list;
    }

    private static List<StudyFramework> BuildFrameworks(
        ApplicabilityRun applicability,
        IReadOnlyDictionary<string, FrameworkBundle> bundles,
        IReadOnlyDictionary<string, FrameworkCoverage> coverage)
    {
        var list = new List<StudyFramework>();
        foreach (var item in applicability.Frameworks)
        {
            bundles.TryGetValue(item.FrameworkId, out var bundle);
            coverage.TryGetValue(item.FrameworkId, out var cover);
            var met = cover?.Met ?? 0;
            var partial = cover?.Partial ?? 0;
            var gap = cover?.Gap ?? 0;
            var total = cover?.Total ?? 0;
            var (metW, partialW, gapW) = Widths(met, partial, gap);
            list.Add(new StudyFramework
            {
                Id = item.FrameworkId,
                Name = bundle?.Framework.Name ?? item.FrameworkId,
                Type = bundle?.Framework.Type ?? "",
                Result = item.Result,
                Reason = item.Reason,
                RuleId = item.RuleId,
                FactsUsed = item.FactsUsed,
                Sentence = FrameworkSentence(item.Result, item.Reason),
                Met = met,
                Partial = partial,
                Gap = gap,
                Total = total,
                Percent = cover?.Percent ?? 0,
                MetWidth = metW,
                PartialWidth = partialW,
                GapWidth = gapW,
            });
        }

        return list;
    }

    private static List<StudyObligation> BuildObligations(
        ApplicabilityRun applicability,
        IReadOnlyDictionary<string, FrameworkBundle> bundles,
        IReadOnlyDictionary<string, Requirement> requirements,
        IReadOnlyDictionary<string, ControlMapping> mappings,
        IReadOnlyDictionary<string, RequirementGap> gaps)
    {
        var list = new List<StudyObligation>();
        foreach (var selected in applicability.Requirements)
        {
            requirements.TryGetValue(selected.RequirementId, out var requirement);
            mappings.TryGetValue(selected.RequirementId, out var mapping);
            gaps.TryGetValue(selected.RequirementId + "\u001f" + selected.SystemId, out var gap);
            bundles.TryGetValue(selected.FrameworkId, out var bundle);
            var appliesFrom = "";
            if (bundle is not null && !string.IsNullOrEmpty(requirement?.TimelineGroup))
            {
                foreach (var entry in bundle.Timeline)
                {
                    if (string.Equals(entry.Id, requirement.TimelineGroup, StringComparison.Ordinal))
                    {
                        appliesFrom = entry.AppliesFrom;
                        break;
                    }
                }
            }

            list.Add(new StudyObligation
            {
                RequirementId = selected.RequirementId,
                FrameworkId = selected.FrameworkId,
                FrameworkName = bundle?.Framework.Name ?? selected.FrameworkId,
                SystemId = selected.SystemId,
                Title = requirement?.Title ?? "",
                Ref = requirement?.Ref ?? "",
                Temporal = selected.Temporal,
                AppliesFrom = appliesFrom,
                Gap = gap?.Result ?? "",
                MappingCoverage = mapping?.Coverage ?? "",
                MappingStatus = mapping?.Status ?? "",
                MappingVerify = mapping?.Verify == true,
                ContentStatus = requirement?.Status ?? "",
                Verify = requirement?.Verify == true,
                VerifyNote = requirement?.VerifyNote ?? "",
                Controls = gap?.Controls ?? mapping?.Controls ?? [],
                Sources = (requirement?.Sources ?? []).Select(source => source.Cite).Where(cite => !string.IsNullOrEmpty(cite)).ToArray(),
            });
        }

        return list;
    }

    private static List<StudyPolicy> BuildPolicies(PolicyAssemblyRun policies)
    {
        var list = new List<StudyPolicy>();
        foreach (var policy in policies.Policies)
        {
            var sections = new List<StudySection>();
            var count = 0;
            foreach (var section in policy.Sections)
            {
                var clauses = new List<StudyClause>();
                foreach (var clause in section.Clauses)
                {
                    count++;
                    clauses.Add(new StudyClause
                    {
                        Id = clause.Id,
                        SystemId = clause.SystemId,
                        Text = (clause.Text ?? "").Trim(),
                        Implements = clause.Implements,
                        Sources = clause.Sources,
                        Status = clause.Status,
                        Verify = clause.Verify,
                        VerifyNote = clause.VerifyNote ?? "",
                    });
                }

                sections.Add(new StudySection
                {
                    Id = section.Id,
                    Heading = section.Heading,
                    Clauses = clauses,
                });
            }

            var ownerName = policy.OwnerName ?? "";
            list.Add(new StudyPolicy
            {
                Id = policy.Id,
                Title = policy.Title,
                OwnerRole = policy.OwnerRole ?? "",
                OwnerName = ownerName,
                Owner = ownerName.Length > 0 ? ownerName : policy.OwnerRole ?? "",
                ReviewCycleMonths = policy.ReviewCycleMonths,
                Status = policy.Status,
                Verify = policy.Verify,
                VerifyNote = policy.VerifyNote ?? "",
                ClauseCount = count,
                Sections = sections,
            });
        }

        return list;
    }

    private static List<StudyControlRow> BuildControls(
        GapRun gaps,
        IReadOnlyDictionary<string, Control> library,
        IReadOnlyList<StudyObligation> obligations)
    {
        var frameworks = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var requirements = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var obligation in obligations)
        {
            foreach (var controlId in obligation.Controls)
            {
                if (!frameworks.TryGetValue(controlId, out var set))
                {
                    set = new SortedSet<string>(StringComparer.Ordinal);
                    frameworks[controlId] = set;
                }

                if (obligation.FrameworkId.Length > 0)
                    set.Add(obligation.FrameworkId);

                if (!requirements.TryGetValue(controlId, out var reqs))
                {
                    reqs = new SortedSet<string>(StringComparer.Ordinal);
                    requirements[controlId] = reqs;
                }

                reqs.Add(obligation.RequirementId);
            }
        }

        var list = new List<StudyControlRow>();
        foreach (var assessment in gaps.Controls)
        {
            library.TryGetValue(assessment.ControlId, out var control);
            frameworks.TryGetValue(assessment.ControlId, out var fw);
            requirements.TryGetValue(assessment.ControlId, out var reqs);
            list.Add(new StudyControlRow
            {
                Id = assessment.ControlId,
                Title = control?.Title ?? "",
                Domain = control?.Domain ?? "",
                Type = control?.Type ?? "",
                Objective = control?.Objective ?? "",
                TestProcedure = control?.TestProcedure ?? "",
                Status = assessment.Status,
                ContentStatus = control?.Status ?? "",
                Verify = control?.Verify == true,
                Evidence = control?.Evidence ?? [],
                Frameworks = fw?.ToArray() ?? [],
                Requirements = reqs?.ToArray() ?? [],
            });
        }

        return list;
    }

    private static StudyRiskRow ToRisk(RiskAssessment row, IReadOnlyDictionary<string, string> roles)
    {
        var owner = "";
        if (!string.IsNullOrEmpty(row.OwnerName))
            owner = row.OwnerName;
        else if (!string.IsNullOrEmpty(row.OwnerRole))
            owner = Person(row.OwnerRole, roles);

        return new StudyRiskRow
        {
            RiskId = row.RiskId,
            Title = row.Title,
            Level = row.Level,
            SystemId = row.SystemId,
            Category = row.Category,
            ReviewerAdded = row.ReviewerAdded,
            ProhibitedOverride = row.ProhibitedOverride,
            InherentLikelihood = row.InherentLikelihood,
            InherentImpact = row.InherentImpact,
            InherentScore = row.InherentScore,
            InherentBand = row.InherentBand ?? "",
            Modifiers = Join(row.Modifiers.Select(item => item.Reason + " (likelihood " + item.Likelihood.ToString(CultureInfo.InvariantCulture) + ", impact " + item.Impact.ToString(CultureInfo.InvariantCulture) + ")")),
            Mitigations = Join(row.Mitigations.Select(item => item.Control + " " + item.Status + " credit " + item.Credit.ToString("0.##", CultureInfo.InvariantCulture))),
            ResidualLikelihood = row.ResidualLikelihood,
            ResidualImpact = row.ResidualImpact,
            ResidualScore = row.ResidualScore,
            ResidualBand = row.ResidualBand ?? "",
            ReviewerInherentLikelihood = row.ReviewerInherentLikelihood,
            ReviewerInherentImpact = row.ReviewerInherentImpact,
            ReviewerInherentScore = row.ReviewerInherentScore,
            ReviewerInherentBand = row.ReviewerInherentBand ?? "",
            ReviewerResidualLikelihood = row.ReviewerResidualLikelihood,
            ReviewerResidualImpact = row.ReviewerResidualImpact,
            ReviewerResidualScore = row.ReviewerResidualScore,
            ReviewerResidualBand = row.ReviewerResidualBand ?? "",
            EffectiveLikelihood = row.EffectiveLikelihood,
            EffectiveImpact = row.EffectiveImpact,
            EffectiveScore = row.EffectiveScore,
            EffectiveBand = row.EffectiveBand ?? "",
            Decision = row.Decision ?? "",
            ReviewerReason = row.ReviewerReason ?? "",
            Reviewer = row.Reviewer ?? "",
            ReviewerDate = row.ReviewerDate?.ToString(IsoDate.Format, CultureInfo.InvariantCulture) ?? "",
            Disagreement = row.Disagreement,
            ScoreDifference = row.ScoreDifference,
            AboveAppetite = row.AboveAppetite,
            ProposedTreatment = row.ProposedTreatment ?? "",
            ProposedControls = Join(row.ProposedControls.Select(item => item.Control)),
            Owner = owner,
            RoadmapDays = row.RoadmapDays,
            TargetLikelihood = row.TargetLikelihood,
            TargetImpact = row.TargetImpact,
            TargetScore = row.TargetScore,
            TargetBand = row.TargetBand ?? "",
            Frameworks = Join(row.Frameworks),
        };
    }

    private static List<StudyRoadmapRow> BuildRoadmap(RiskRun risks, IReadOnlyDictionary<string, string> roles)
    {
        var list = new List<StudyRoadmapRow>();
        foreach (var row in risks.Treatment)
        {
            if (row.RoadmapDays is not int days)
                continue;
            var owner = "";
            if (!string.IsNullOrEmpty(row.OwnerName))
                owner = row.OwnerName!;
            else if (!string.IsNullOrEmpty(row.OwnerRole))
                owner = Person(row.OwnerRole, roles);
            list.Add(new StudyRoadmapRow
            {
                Days = days,
                RiskId = row.RiskId,
                SystemId = row.SystemId,
                Title = row.Title,
                Band = row.EffectiveBand ?? "",
                Score = row.EffectiveScore,
                Treatment = row.ProposedTreatment ?? "",
                Owner = owner,
                TargetScore = row.TargetScore,
                TargetBand = row.TargetBand ?? "",
            });
        }

        list.Sort(static (left, right) =>
        {
            var byDays = left.Days.CompareTo(right.Days);
            if (byDays != 0)
                return byDays;
            var byScore = (right.Score ?? 0).CompareTo(left.Score ?? 0);
            if (byScore != 0)
                return byScore;
            var byRisk = string.CompareOrdinal(left.RiskId, right.RiskId);
            return byRisk != 0 ? byRisk : string.CompareOrdinal(left.SystemId, right.SystemId);
        });
        return list;
    }

    private static List<StudySoaRow> BuildSoa(
        string frameworkId,
        ApplicabilityRun applicability,
        IReadOnlyDictionary<string, FrameworkBundle> bundles,
        IReadOnlyDictionary<string, RequirementGap> gaps)
    {
        if (!bundles.TryGetValue(frameworkId, out var bundle))
            return [];

        var decision = applicability.Frameworks.FirstOrDefault(item => string.Equals(item.FrameworkId, frameworkId, StringComparison.Ordinal));
        var applies = decision is not null && decision.Result is "mandatory" or "voluntary" or "needs_review";
        var selected = applicability.Requirements.Where(item => string.Equals(item.FrameworkId, frameworkId, StringComparison.Ordinal)).ToArray();
        var byRequirement = selected.GroupBy(item => item.RequirementId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        var rows = new List<StudySoaRow>();
        foreach (var requirement in bundle.Requirements.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            byRequirement.TryGetValue(requirement.Id, out var hits);
            var applicable = applies && hits is { Length: > 0 };
            var systems = applicable
                ? Join(hits!.Select(item => item.SystemId).Where(id => id.Length > 0).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal))
                : "";
            var implementation = "";
            var controls = "";
            if (applicable)
            {
                var results = new List<string>();
                var controlIds = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var hit in hits!)
                {
                    if (gaps.TryGetValue(hit.RequirementId + "\u001f" + hit.SystemId, out var gap))
                    {
                        if (gap.Result.Length > 0)
                            results.Add(gap.Result);
                        foreach (var controlId in gap.Controls)
                            controlIds.Add(controlId);
                    }
                }

                implementation = Rollup(results);
                controls = Join(controlIds);
            }

            rows.Add(new StudySoaRow
            {
                RequirementId = requirement.Id,
                Ref = requirement.Ref ?? "",
                Title = requirement.Title,
                Applicable = applicable,
                Reason = applicable
                    ? decision!.Reason
                    : applies
                        ? "Not selected for this company's systems, roles, or the as-of date."
                        : decision?.Reason ?? "No applicability result.",
                Systems = systems,
                Controls = controls,
                Implementation = implementation,
                ContentStatus = requirement.Status,
                Verify = requirement.Verify,
            });
        }

        return rows;
    }

    private static List<StudyEvidenceRow> BuildEvidence(ContentPack pack, IReadOnlyList<StudyControlRow> controls)
    {
        var assessed = new HashSet<string>(controls.Select(row => row.Id), StringComparer.Ordinal);
        var list = new List<StudyEvidenceRow>();
        foreach (var item in (pack.Evidence ?? []).OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            var linked = (item.Controls ?? []).Where(id => assessed.Contains(id)).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            if (linked.Length == 0)
                continue;
            list.Add(new StudyEvidenceRow
            {
                Id = item.Id,
                Title = item.Title,
                Description = item.Description ?? "",
                Controls = Join(linked),
                ContentStatus = item.Status,
                Verify = item.Verify,
            });
        }

        return list;
    }

    private static List<StudyRaciRow> BuildRaci(ContentPack pack, IReadOnlyDictionary<string, string> roles)
    {
        var list = new List<StudyRaciRow>();
        foreach (var row in (pack.Raci ?? []).OrderBy(item => item.Domain, StringComparer.Ordinal))
        {
            list.Add(new StudyRaciRow
            {
                Domain = row.Domain,
                Responsible = Person(row.Responsible, roles),
                Accountable = Person(row.Accountable, roles),
                Consulted = Join((row.Consulted ?? []).Select(role => Person(role, roles))),
                Informed = Join((row.Informed ?? []).Select(role => Person(role, roles))),
            });
        }

        return list;
    }

    private static List<StudyCoverageRow> BuildCoverage(GapRun gaps, IReadOnlyDictionary<string, FrameworkBundle> bundles)
    {
        var list = new List<StudyCoverageRow>();
        foreach (var row in gaps.Frameworks)
        {
            bundles.TryGetValue(row.FrameworkId, out var bundle);
            list.Add(new StudyCoverageRow
            {
                FrameworkId = row.FrameworkId,
                Name = bundle?.Framework.Name ?? row.FrameworkId,
                Met = row.Met,
                Partial = row.Partial,
                Gap = row.Gap,
                Total = row.Total,
                Percent = row.Percent,
            });
        }

        return list;
    }

    private static List<StudyCrosswalkRow> BuildCrosswalk(ContentPack pack, IReadOnlyDictionary<string, Requirement> requirements)
    {
        var list = new List<StudyCrosswalkRow>();
        foreach (var mapping in (pack.Mappings ?? []).OrderBy(item => item.Requirement, StringComparer.Ordinal))
        {
            requirements.TryGetValue(mapping.Requirement, out var requirement);
            var frameworkId = mapping.Requirement;
            var colon = mapping.Requirement.IndexOf(':');
            if (colon > 0)
                frameworkId = mapping.Requirement[..colon];
            list.Add(new StudyCrosswalkRow
            {
                RequirementId = mapping.Requirement,
                FrameworkId = frameworkId,
                Title = requirement?.Title ?? "",
                Controls = (mapping.Controls ?? []).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            });
        }

        return list;
    }

    private static List<StudyReviewItem> BuildReview(
        ContentPack pack,
        ClassificationRun classification,
        ApplicabilityRun applicability,
        GapRun gaps,
        PolicyAssemblyRun policies,
        RiskRun risks,
        IReadOnlyDictionary<string, ClassificationRule> classRules,
        IReadOnlyDictionary<string, ApplicabilityRule> applicabilityRules,
        IReadOnlyDictionary<string, Requirement> requirements,
        IReadOnlyDictionary<string, ControlMapping> mappings,
        IReadOnlyDictionary<string, Control> controls,
        IReadOnlyDictionary<string, FrameworkBundle> bundles)
    {
        var items = new List<StudyReviewItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(string kind, string subject, string detail, string ruleId, string sourceFile)
        {
            var key = kind + "\u001f" + subject + "\u001f" + detail + "\u001f" + ruleId;
            if (!seen.Add(key))
                return;
            items.Add(new StudyReviewItem
            {
                Kind = kind,
                Subject = subject,
                Detail = detail,
                RuleId = ruleId,
                SourceFile = sourceFile,
            });
        }

        foreach (var system in classification.Systems)
        {
            if (system.Confidence != "needs_review")
                continue;
            var matched = false;
            foreach (var entry in classification.Trace)
            {
                if (!string.Equals(entry.Subject, system.SystemId, StringComparison.Ordinal))
                    continue;
                if (entry.Result is not ("matched" or "matched_stop"))
                    continue;
                if (!classRules.TryGetValue(entry.RuleId, out var rule))
                    continue;
                if (rule.Confidence != "needs_review")
                    continue;
                matched = true;
                Add("needs_review", system.SystemId, string.IsNullOrWhiteSpace(rule.Reason) ? JoinSentences(system.Reasons) : rule.Reason!, entry.RuleId, rule.SourceFile);
            }

            if (!matched)
                Add("needs_review", system.SystemId, JoinSentences(system.Reasons), "", "");
        }

        foreach (var system in classification.Systems)
        {
            foreach (var entry in classification.Trace)
            {
                if (!string.Equals(entry.Subject, system.SystemId, StringComparison.Ordinal))
                    continue;
                if (entry.Result is not ("matched" or "matched_stop"))
                    continue;
                if (!classRules.TryGetValue(entry.RuleId, out var rule) || !rule.Verify)
                    continue;
                Add("verify", system.SystemId, string.IsNullOrWhiteSpace(rule.VerifyNote) ? "Verify source." : rule.VerifyNote!, entry.RuleId, rule.SourceFile);
            }
        }

        foreach (var framework in applicability.Frameworks)
        {
            if (framework.Result != "needs_review")
                continue;
            applicabilityRules.TryGetValue(framework.RuleId, out var rule);
            Add("needs_review", framework.FrameworkId, framework.Reason, framework.RuleId, rule?.SourceFile ?? "");
        }

        foreach (var control in gaps.Controls)
        {
            if (control.Status != GapEngine.NeedsReview)
                continue;
            Add("needs_review", control.ControlId, "Control status needs your review.", control.RuleId, "");
        }

        foreach (var row in risks.Disagreements)
        {
            var engine = row.ResidualScore?.ToString(CultureInfo.InvariantCulture) ?? "";
            var effective = row.EffectiveScore?.ToString(CultureInfo.InvariantCulture) ?? "";
            var detail = "Engine residual " + engine + " (" + (row.ResidualBand ?? "") + "), effective " + effective + " (" + (row.EffectiveBand ?? "") + ").";
            if (!string.IsNullOrWhiteSpace(row.ReviewerReason))
                detail = detail + " " + row.ReviewerReason;
            Add("disagreement", RiskEngine.Subject(row.RiskId, row.SystemId), detail, row.RiskId, "");
        }

        var selectedIds = new HashSet<string>(applicability.Requirements.Select(item => item.RequirementId), StringComparer.Ordinal);
        foreach (var id in selectedIds.OrderBy(item => item, StringComparer.Ordinal))
        {
            if (!requirements.TryGetValue(id, out var requirement))
                continue;
            if (requirement.Verify)
                Add("verify", id, string.IsNullOrWhiteSpace(requirement.VerifyNote) ? "Verify source." : requirement.VerifyNote!, id, requirement.SourceFile);
            foreach (var source in requirement.Sources)
            {
                if (!source.Verify)
                    continue;
                var detail = source.Cite;
                if (!string.IsNullOrWhiteSpace(source.VerifyNote))
                    detail = detail + " — " + source.VerifyNote;
                Add("verify", id, detail, id, requirement.SourceFile);
            }

            if (!string.IsNullOrEmpty(requirement.TimelineGroup))
            {
                var frameworkId = requirement.Id;
                var colon = requirement.Id.IndexOf(':');
                if (colon > 0)
                    frameworkId = requirement.Id[..colon];
                if (bundles.TryGetValue(frameworkId, out var bundle))
                {
                    foreach (var entry in bundle.Timeline)
                    {
                        if (!string.Equals(entry.Id, requirement.TimelineGroup, StringComparison.Ordinal) || !entry.Verify)
                            continue;
                        Add("verify", entry.Id, string.IsNullOrWhiteSpace(entry.VerifyNote) ? "Verify source." : entry.VerifyNote!, entry.Id, entry.SourceFile);
                    }
                }
            }

            if (mappings.TryGetValue(id, out var mapping) && mapping.Verify)
                Add("verify", id, string.IsNullOrWhiteSpace(mapping.VerifyNote) ? "Verify source." : mapping.VerifyNote!, id, mapping.SourceFile);
        }

        foreach (var framework in applicability.Frameworks)
        {
            if (!applicabilityRules.TryGetValue(framework.RuleId, out var rule) || !rule.Verify)
                continue;
            Add("verify", framework.FrameworkId, string.IsNullOrWhiteSpace(rule.VerifyNote) ? framework.Reason : rule.VerifyNote!, rule.Id, rule.SourceFile);
        }

        foreach (var assessment in gaps.Controls)
        {
            if (!controls.TryGetValue(assessment.ControlId, out var control))
                continue;
            if (control.Verify)
                Add("verify", control.Id, string.IsNullOrWhiteSpace(control.VerifyNote) ? "Verify source." : control.VerifyNote!, control.Id, control.SourceFile);
            foreach (var source in control.Sources ?? [])
            {
                if (!source.Verify)
                    continue;
                var detail = source.Cite;
                if (!string.IsNullOrWhiteSpace(source.VerifyNote))
                    detail = detail + " — " + source.VerifyNote;
                Add("verify", control.Id, detail, control.Id, control.SourceFile);
            }
        }

        var policyFiles = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var document in pack.Policies ?? [])
            policyFiles[document.Id] = document.SourceFile;

        foreach (var policy in policies.Policies)
        {
            policyFiles.TryGetValue(policy.Id, out var sourceFile);
            if (policy.Verify)
                Add("verify", policy.Id, string.IsNullOrWhiteSpace(policy.VerifyNote) ? "Verify source." : policy.VerifyNote!, policy.Id, sourceFile ?? "");
            foreach (var section in policy.Sections)
            {
                foreach (var clause in section.Clauses)
                {
                    if (!clause.Verify)
                        continue;
                    Add("verify", clause.Id, string.IsNullOrWhiteSpace(clause.VerifyNote) ? "Verify source." : clause.VerifyNote!, clause.Id, sourceFile ?? "");
                }
            }
        }

        var scenarios = new Dictionary<string, RiskScenario>(StringComparer.Ordinal);
        foreach (var scenario in pack.Risks ?? [])
            scenarios[scenario.Id] = scenario;
        foreach (var row in risks.Register)
        {
            if (!scenarios.TryGetValue(row.RiskId, out var scenario))
                continue;
            if (scenario.Verify)
                Add("verify", RiskEngine.Subject(row.RiskId, row.SystemId), string.IsNullOrWhiteSpace(scenario.VerifyNote) ? "Verify source." : scenario.VerifyNote!, scenario.Id, scenario.SourceFile);
            foreach (var source in scenario.Sources ?? [])
            {
                if (!source.Verify)
                    continue;
                var detail = source.Cite;
                if (!string.IsNullOrWhiteSpace(source.VerifyNote))
                    detail = detail + " — " + source.VerifyNote;
                Add("verify", RiskEngine.Subject(row.RiskId, row.SystemId), detail, scenario.Id, scenario.SourceFile);
            }
        }

        var assessed = new HashSet<string>(gaps.Controls.Select(item => item.ControlId), StringComparer.Ordinal);
        foreach (var item in pack.Evidence ?? [])
        {
            if ((item.Controls ?? []).All(id => !assessed.Contains(id)))
                continue;
            if (item.Verify)
                Add("verify", item.Id, string.IsNullOrWhiteSpace(item.VerifyNote) ? "Verify source." : item.VerifyNote!, item.Id, item.SourceFile);
            foreach (var source in item.Sources ?? [])
            {
                if (!source.Verify)
                    continue;
                var detail = source.Cite;
                if (!string.IsNullOrWhiteSpace(source.VerifyNote))
                    detail = detail + " — " + source.VerifyNote;
                Add("verify", item.Id, detail, item.Id, item.SourceFile);
            }
        }

        items.Sort(static (left, right) =>
        {
            var byKind = string.CompareOrdinal(left.Kind, right.Kind);
            if (byKind != 0)
                return byKind;
            var bySubject = string.CompareOrdinal(left.Subject, right.Subject);
            if (bySubject != 0)
                return bySubject;
            var byDetail = string.CompareOrdinal(left.Detail, right.Detail);
            return byDetail != 0 ? byDetail : string.CompareOrdinal(left.RuleId, right.RuleId);
        });
        return items;
    }

    private static string LiteracyLine(ClassificationRun classification, IReadOnlyDictionary<string, ClassificationRule> rules, string companyId)
    {
        if (!classification.AiLiteracyApplies)
            return "";
        foreach (var entry in classification.Trace)
        {
            if (!string.Equals(entry.Subject, companyId, StringComparison.Ordinal) || entry.Result != "matched")
                continue;
            if (rules.TryGetValue(entry.RuleId, out var rule) && rule.Literacy && !string.IsNullOrWhiteSpace(rule.Reason))
                return rule.Reason!;
        }

        return "AI literacy applies to the organisation.";
    }

    private static bool AnyDraft(
        IReadOnlyList<StudyObligation> obligations,
        IReadOnlyList<StudyPolicy> policies,
        IReadOnlyList<StudyControlRow> controls,
        ContentPack pack,
        RiskRun risks)
    {
        if (obligations.Any(item => item.ContentStatus == Schema.Draft || item.MappingStatus == Schema.Draft))
            return true;
        if (policies.Any(policy => policy.Status == Schema.Draft || policy.Sections.Any(section => section.Clauses.Any(clause => clause.Status == Schema.Draft))))
            return true;
        if (controls.Any(row => row.ContentStatus == Schema.Draft))
            return true;
        var triggered = new HashSet<string>(risks.Register.Select(row => row.RiskId), StringComparer.Ordinal);
        return (pack.Risks ?? []).Any(scenario => triggered.Contains(scenario.Id) && scenario.Status == Schema.Draft);
    }

    private static string FrameworkLine(IReadOnlyList<StudyFramework> frameworks)
    {
        var parts = new List<string>();
        var apply = frameworks.Where(item => item.Result == "mandatory").Select(item => item.Name).ToArray();
        var chosen = frameworks.Where(item => item.Result == "voluntary").Select(item => item.Name).ToArray();
        var review = frameworks.Where(item => item.Result == "needs_review").Select(item => item.Name).ToArray();
        if (apply.Length > 0)
            parts.Add(Join(apply) + (apply.Length == 1 ? " applies." : " apply."));
        if (chosen.Length > 0)
            parts.Add(Join(chosen) + " chosen.");
        if (review.Length == 1)
            parts.Add(review[0] + " needs your review.");
        else if (review.Length > 1)
            parts.Add(Join(review) + " need your review.");
        return string.Join(" ", parts);
    }

    private static string FrameworkSentence(string result, string reason)
    {
        if (result == "voluntary")
            return "Chosen: listed in the company's voluntary frameworks.";

        var body = (reason ?? "").Trim().TrimEnd('.');
        if (result is "mandatory" or "not_applicable")
            body = LowerFirstWord(body);
        return result switch
        {
            "mandatory" => "Applies because " + body + ".",
            "not_applicable" => "Doesn't apply because " + body + ".",
            "needs_review" => "Needs your review: " + body + ".",
            _ => body,
        };
    }

    private static string LowerFirstWord(string text)
    {
        if (text.Length == 0)
            return text;
        var space = text.IndexOf(' ');
        var word = space < 0 ? text : text[..space];
        if (!LowerOrdinaryWord(word))
            return text;
        var lowered = char.ToLowerInvariant(word[0]) + word[1..];
        return space < 0 ? lowered : lowered + text[space..];
    }

    private static bool LowerOrdinaryWord(string word)
    {
        if (word.Length == 0 || !char.IsUpper(word[0]))
            return false;
        if (word.Length == 1)
            return true;
        return char.IsLower(word[1]);
    }

    private static IReadOnlyList<StudyHeatRow> HeatRows(IReadOnlyList<HeatCell> cells)
    {
        var map = new Dictionary<(int Likelihood, int Impact), int>();
        foreach (var cell in cells)
            map[(cell.Likelihood, cell.Impact)] = cell.Count;
        var rows = new List<StudyHeatRow>();
        for (var impact = 5; impact >= 1; impact--)
        {
            var line = new List<StudyHeatCell>();
            for (var likelihood = 1; likelihood <= 5; likelihood++)
            {
                map.TryGetValue((likelihood, impact), out var count);
                line.Add(new StudyHeatCell { Likelihood = likelihood, Impact = impact, Count = count });
            }

            rows.Add(new StudyHeatRow { Impact = impact, Cells = line });
        }

        return rows;
    }

    private static (int Met, int Partial, int Gap) CountControls(IReadOnlyList<StudyControlRow> rows)
    {
        var met = 0;
        var partial = 0;
        var gap = 0;
        foreach (var row in rows)
        {
            switch (row.Status)
            {
                case GapEngine.Implemented:
                    met++;
                    break;
                case GapEngine.Partial:
                    partial++;
                    break;
                default:
                    gap++;
                    break;
            }
        }

        return (met, partial, gap);
    }

    private static (int Met, int Partial, int Gap) Widths(int met, int partial, int gap)
    {
        var total = met + partial + gap;
        if (total == 0)
            return (0, 0, 0);
        var metW = (int)((long)met * 100 / total);
        var partialW = (int)((long)partial * 100 / total);
        var gapW = 100 - metW - partialW;
        return (metW, partialW, gapW);
    }

    private static string Rollup(IReadOnlyList<string> results)
    {
        if (results.Count == 0)
            return "";
        if (results.Any(result => result == GapEngine.Gap))
            return GapEngine.Gap;
        if (results.Any(result => result == GapEngine.Partial))
            return GapEngine.Partial;
        if (results.All(result => result == GapEngine.Met))
            return GapEngine.Met;
        return GapEngine.Gap;
    }

    private static string Person(string? role, IReadOnlyDictionary<string, string> roles)
    {
        if (string.IsNullOrEmpty(role))
            return "";
        if (roles.TryGetValue(role, out var name) && !string.IsNullOrEmpty(name))
            return role + " (" + name + ")";
        return role;
    }

    private static string RoleText(IReadOnlyList<string> roles)
    {
        var labels = roles.Select(Capitalize).Where(label => label.Length > 0).ToArray();
        if (labels.Length == 0)
            return "";
        if (labels.Length == 1)
            return labels[0];
        if (labels.Length == 2)
            return labels[0] + " and " + labels[1];
        return string.Join(", ", labels.Take(labels.Length - 1)) + " and " + labels[^1];
    }

    private static string Capitalize(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";
        return char.ToUpperInvariant(value[0]) + value[1..];
    }

    private static string JoinSentences(IReadOnlyList<string> reasons)
    {
        var parts = reasons.Where(reason => !string.IsNullOrWhiteSpace(reason)).Select(reason => reason.Trim()).ToArray();
        return parts.Length == 0 ? "" : string.Join(" ", parts);
    }

    private static string Join(IEnumerable<string> parts) =>
        string.Join(", ", parts.Where(part => !string.IsNullOrEmpty(part)));

    private static Dictionary<string, FrameworkBundle> IndexFrameworks(ContentPack pack)
    {
        var index = new Dictionary<string, FrameworkBundle>(StringComparer.Ordinal);
        foreach (var bundle in pack.Frameworks ?? [])
            index[bundle.Framework.Id] = bundle;
        return index;
    }

    private static Dictionary<string, Requirement> IndexRequirements(ContentPack pack)
    {
        var index = new Dictionary<string, Requirement>(StringComparer.Ordinal);
        foreach (var bundle in pack.Frameworks ?? [])
        {
            foreach (var requirement in bundle.Requirements ?? [])
                index[requirement.Id] = requirement;
        }

        return index;
    }

    private static Dictionary<string, Control> IndexControls(ContentPack pack)
    {
        var index = new Dictionary<string, Control>(StringComparer.Ordinal);
        foreach (var control in pack.Controls ?? [])
            index[control.Id] = control;
        return index;
    }

    private static Dictionary<string, ControlMapping> IndexMappings(ContentPack pack)
    {
        var index = new Dictionary<string, ControlMapping>(StringComparer.Ordinal);
        foreach (var mapping in pack.Mappings ?? [])
            index[mapping.Requirement] = mapping;
        return index;
    }

    private static Dictionary<string, ApplicabilityRule> IndexRuleSets(ContentPack pack)
    {
        var index = new Dictionary<string, ApplicabilityRule>(StringComparer.Ordinal);
        foreach (var set in pack.Applicability ?? [])
        {
            foreach (var rule in set.Rules ?? [])
                index[rule.Id] = rule;
        }

        return index;
    }

    private static Dictionary<string, ClassificationRule> IndexClassRules(ContentPack pack)
    {
        var index = new Dictionary<string, ClassificationRule>(StringComparer.Ordinal);
        foreach (var rule in pack.ClassificationRules ?? [])
            index[rule.Id] = rule;
        return index;
    }

    private static Dictionary<string, string> IndexSystemNames(Company company)
    {
        var index = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var system in company.AiSystems ?? [])
            index[system.Id] = system.Name;
        return index;
    }
}
