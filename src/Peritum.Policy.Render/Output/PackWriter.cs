using System.Globalization;
using System.Text;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Docx;

namespace Peritum.Policy.Render.Output;

public static class PackLayout
{
    public const string SpecialistFolder = "Details for specialists";

    public static readonly string[] MainFiles =
    [
        "00 Start here.docx",
        "01 AI Policy.docx",
        "02 Staff AI rules.docx",
        "03 AI tools register.docx",
        "04 Action plan.docx",
        "05 Training record.docx",
        "06 Controls handbook.docx",
        "07 Risk register.docx",
    ];

    public static string FolderName(string? companyName, string? asOf)
    {
        var cleaned = Clean(companyName);
        if (cleaned.Length == 0)
            cleaned = "Company";
        var date = string.IsNullOrWhiteSpace(asOf) ? "" : asOf.Trim();
        return cleaned + " \u2013 AI policy pack \u2013 " + date;
    }

    private static string Clean(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";

        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);
        foreach (var ch in name.Trim())
        {
            if (Array.IndexOf(invalid, ch) >= 0)
                continue;
            builder.Append(ch);
        }

        var text = builder.ToString().Trim();
        while (text.Length > 0 && text[^1] is ' ' or '.')
            text = text[..^1];
        return text.Trim();
    }
}

/// <summary>
/// Writes the printable policy pack: files 00–07, plus today's study output under Details for specialists.
/// </summary>
public static class PackWriter
{
    public static void Write(
        StudyReport report,
        IReadOnlyList<TraceEntry> trace,
        string directory,
        bool explanations,
        IReadOnlyList<AssembledPolicy> plainPolicies,
        IReadOnlyList<GlossaryTerm> glossary)
    {
        Directory.CreateDirectory(directory);
        var policies = (plainPolicies ?? []).Where(policy => policy.Id.StartsWith("POL-AI-", StringComparison.Ordinal)).ToArray();
        var terms = glossary ?? [];
        var edition = explanations ? PolicyEdition.Study : PolicyEdition.Clean;
        var formats = new HashSet<string>(ReportFormats.All, StringComparer.Ordinal);

        WriteFile(directory, "00 Start here.docx", DocxKit.Create(report, "Start here", body => StartHere(body, report, explanations, policies)));
        WriteFile(directory, "01 AI Policy.docx", DocxKit.Create(report, "AI Policy", body => AiPolicy(body, report, explanations, policies, terms)));
        WriteFile(directory, "02 Staff AI rules.docx", DocxKit.Create(report, "Staff AI rules", body => StaffRules(body, report, policies)));
        WriteFile(directory, "03 AI tools register.docx", DocxKit.Create(report, "AI tools register", body => Tools(body, report, policies)));
        WriteFile(directory, "04 Action plan.docx", DocxKit.Create(report, "Action plan", body => Actions(body, report, explanations)));
        WriteFile(directory, "05 Training record.docx", DocxKit.Create(report, "Training record", body => Training(body, report, explanations)));
        WriteFile(directory, "06 Controls handbook.docx", DocxKit.Create(report, "Controls handbook", body => Controls(body, report, explanations)));
        WriteFile(directory, "07 Risk register.docx", DocxKit.Create(report, "Risk register", body => Risks(body, report)));

        var specialist = Path.Combine(directory, PackLayout.SpecialistFolder);
        ReportWriter.Write(report, trace ?? [], specialist, formats, edition, xlsxPrintSettings: true);
    }

    private static void WriteFile(string directory, string name, byte[] bytes) =>
        File.WriteAllBytes(Path.Combine(directory, name), bytes);

    private static void StartHere(DocxBody body, StudyReport report, bool explanations, IReadOnlyList<AssembledPolicy> policies)
    {
        body.Title("Start here");
        Notice(body, report);
        body.H1("What this pack is");
        body.Paragraph("This pack is a starting point for " + report.CompanyName + ". It sets out your AI tools, the rules for your staff, and the actions to take.");
        body.Paragraph(OutputCopy.Product + " wrote it from your company file. " + OutputCopy.Positioning);
        body.H1("What is in this pack");
        body.Bullet("01 AI Policy: your AI policy. Read it, adjust it if needed, and sign it.");
        body.Bullet("02 Staff AI rules: one page to give to your staff.");
        body.Bullet("03 AI tools register: the AI tools you use and what applies to each one.");
        body.Bullet("04 Action plan: what to do next, with owners and dates.");
        body.Bullet("05 Training record: a sheet to record who was trained.");
        body.Bullet("06 Controls handbook: one page per control, for reference. You do not need to print all of it.");
        body.Bullet("07 Risk register: the risks found for your AI tools and what reduces them.");
        body.Bullet("Details for specialists: the full study report, each policy on its own, and the Excel registers.");

        body.H1("Your AI tools");
        var systems = report.Systems.OrderBy(system => system.Id, StringComparer.Ordinal).ToArray();
        if (systems.Length == 0)
        {
            body.Paragraph("No AI tools are recorded.");
        }
        else
        {
            foreach (var system in systems)
            {
                var line = system.Name + ": " + UsedFor(system.Description) + " Risk level: " + RiskLevel(system) + ".";
                body.Paragraph(line);
                if (explanations)
                    body.Why(system.Summary);
            }
        }

        body.H1("Laws and frameworks");
        var frameworks = report.Frameworks
            .Where(item => item.Result is "mandatory" or "voluntary" or "needs_review")
            .OrderBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();
        if (frameworks.Length == 0)
        {
            body.Paragraph("No law or framework was selected.");
        }
        else
        {
            foreach (var framework in frameworks)
            {
                body.Paragraph(framework.Name + ": " + Labels.Applicability(framework.Result) + ".");
                if (explanations)
                    body.Why(framework.Sentence);
            }
        }

        body.H1("Your next steps");
        var steps = Steps(report);
        if (steps.Count == 0)
            body.Paragraph("No next steps are listed with the current answers.");
        else
        {
            foreach (var step in steps)
                body.Bullet(step.Days.ToString(CultureInfo.InvariantCulture) + " days: " + step.Title + ToolSuffix(report, step.SystemId) + OwnerSuffix(step.Owner));
        }

        body.H1("How to adopt this pack");
        var lead = FindLead(policies);
        var who = lead.Name.Length == 0 ? "The " + lead.Label : "The " + lead.Label + " (" + lead.Name + ")";
        body.Paragraph(who + " signs this pack. Give a copy to your staff. Keep the signed copy with your records. Review the pack by " + ReviewDate(report, policies) + ".");

        body.H1("Disclaimer");
        body.Paragraph(OutputCopy.Disclaimer);
    }

    private static void AiPolicy(
        DocxBody body,
        StudyReport report,
        bool explanations,
        IReadOnlyList<AssembledPolicy> policies,
        IReadOnlyList<GlossaryTerm> glossary)
    {
        body.Title("AI Policy");
        Notice(body, report);
        body.Paragraph("This is the AI policy for " + report.CompanyName + ". It brings together the AI rules that apply to you.");
        body.Paragraph("The system owner is the person responsible for an AI tool. The AI inventory is your list of AI tools. When this policy says production, it means the tool is in use.");
        foreach (var topic in AiPolicyOutline.Combine(policies, report).Topics)
        {
            body.H1(topic.Heading);
            var singlePart = topic.Parts.Count == 1 && topic.Clauses.Count == 0;
            if (topic.Clauses.Count > 0 || singlePart)
            {
                var clauses = singlePart ? topic.Parts[0].Clauses : topic.Clauses;
                WriteClauses(body, report, explanations, clauses);
            }

            if (singlePart)
                continue;
            foreach (var part in topic.Parts)
            {
                body.H2(PlainHeading(part.Heading));
                WriteClauses(body, report, explanations, part.Clauses);
            }
        }

        body.H1("Sign-off");
        var lead = FindLead(policies);
        body.Paragraph("Name: " + (lead.Name.Length == 0 ? "________" : lead.Name));
        body.Paragraph("Role: " + lead.Label);
        body.Paragraph("Date: ________");
        body.Paragraph("Signature: ________");

        body.H1("Glossary");
        if (glossary.Count == 0)
        {
            body.Paragraph("This pack has no glossary terms yet.");
            return;
        }

        foreach (var term in glossary.OrderBy(item => item.Term, StringComparer.Ordinal))
        {
            body.H2(term.Term);
            body.Paragraph(term.Definition);
            if (explanations && term.Source.Length > 0)
                body.Paragraph("Source: " + term.Source);
        }
    }

    private static void StaffRules(DocxBody body, StudyReport report, IReadOnlyList<AssembledPolicy> policies)
    {
        body.Title("Staff AI rules");
        Notice(body, report);
        body.Paragraph("Give this page to your staff. These are the rules for using AI tools at " + report.CompanyName + ".");
        body.Paragraph("The AI inventory is the list of AI tools this business allows.");
        var acceptable = policies.FirstOrDefault(policy => string.Equals(policy.Id, "POL-AI-AUP", StringComparison.Ordinal));
        var lead = FindLead(policies);
        if (acceptable is null)
        {
            body.Paragraph("No staff rules were selected for this company.");
        }
        else
        {
            var dos = new List<AssembledClause>();
            var donts = new List<AssembledClause>();
            foreach (var section in acceptable.Sections)
            {
                if (IsDont(section))
                    donts.AddRange(section.Clauses);
                else if (IsDo(section))
                    dos.AddRange(section.Clauses);
            }

            body.H1("Do");
            if (dos.Count == 0)
                body.Paragraph("No do's were selected.");
            else
            {
                foreach (var clause in dos)
                    body.Markdown(clause.Text, bullets: true);
            }

            body.H1("Don't");
            if (donts.Count == 0)
                body.Paragraph("No don'ts were selected.");
            else
            {
                foreach (var clause in donts)
                    body.Markdown(clause.Text, bullets: true);
            }
        }

        body.H1("Contact");
        var who = lead.Name.Length == 0 ? lead.Label : lead.Name + ", " + lead.Label;
        body.Paragraph("Contact person: " + who + ".");
        body.Paragraph("Ask this person before you use a new AI tool.");
    }

    private static void Tools(DocxBody body, StudyReport report, IReadOnlyList<AssembledPolicy> policies)
    {
        body.Title("AI tools register");
        Notice(body, report);
        body.H1("Your AI tools");
        var lead = FindLead(policies);
        var owner = lead.Name.Length == 0 ? lead.Label : lead.Name;
        var rows = new List<IReadOnlyList<string>>();
        foreach (var system in report.Systems.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            rows.Add(
            [
                system.Name.Length == 0 ? system.Id : system.Name,
                UsedFor(system.Description).TrimEnd('.'),
                owner,
                RiskLevel(system),
                WhatApplies(system),
            ]);
        }

        body.Table(["Tool", "Used for", "Owner", "Risk level", "What applies"], rows);
    }

    private static void Actions(DocxBody body, StudyReport report, bool explanations)
    {
        body.Title("Action plan");
        Notice(body, report);
        body.H1("Checklist");
        var headers = explanations
            ? new[] { "Action", "Why", "Owner", "Due by", "Done date" }
            : new[] { "Action", "Owner", "Due by", "Done date" };
        var rows = new List<IReadOnlyList<string>>();
        foreach (var row in report.Roadmap
                     .OrderBy(item => item.Days)
                     .ThenBy(item => item.RiskId, StringComparer.Ordinal)
                     .ThenBy(item => item.SystemId, StringComparer.Ordinal))
        {
            var action = "\u2610 " + ActionText(row.Treatment, row.Title) + ToolSuffix(report, row.SystemId);
            var due = Due(report, row);
            var owner = row.Owner.Length == 0 ? "Unassigned" : row.Owner;
            if (explanations)
            {
                var why = row.Band.Length == 0 ? "Above your appetite." : "Above your appetite (" + row.Band + ScoreSuffix(row.Score) + ").";
                rows.Add([action, why, owner, due, ""]);
            }
            else
            {
                rows.Add([action, owner, due, ""]);
            }
        }

        body.Table(headers, rows);
        if (rows.Count == 0)
            body.Paragraph("No actions are on the plan with the current answers.");
    }

    private static void Training(DocxBody body, StudyReport report, bool explanations)
    {
        body.Title("Training record");
        Notice(body, report);
        if (report.AiLiteracyApplies)
        {
            body.H1("AI literacy sign-off");
            body.Paragraph("Use this sheet to record AI literacy for your staff. Article 4 of the EU AI Act applies to your organisation.");
            if (explanations)
                body.Why(report.LiteracyLine);
        }
        else
        {
            body.H1("Training record");
            body.Paragraph("Use this sheet to record AI training for your staff.");
        }

        var blank = new List<IReadOnlyList<string>>();
        for (var row = 0; row < 8; row++)
            blank.Add(["", "", "", ""]);
        body.Table(["Name", "Role", "Date", "Signature"], blank);
    }

    private static void Controls(DocxBody body, StudyReport report, bool explanations)
    {
        body.Title("Controls handbook");
        Notice(body, report);
        body.Paragraph("Each control is one page. A control is a measure you keep in place.");
        var ordered = report.Controls
            .OrderBy(control => control.Domain.Length == 0 ? 1 : 0)
            .ThenBy(control => control.Domain, StringComparer.Ordinal)
            .ThenBy(control => control.Id, StringComparer.Ordinal)
            .ToArray();

        body.H1("Contents");
        if (ordered.Length == 0)
        {
            body.Paragraph("No controls are in this run.");
            return;
        }

        string? tocDomain = null;
        foreach (var control in ordered)
        {
            var domain = DomainHeading(control.Domain);
            if (!string.Equals(tocDomain, domain, StringComparison.Ordinal))
            {
                tocDomain = domain;
                body.Paragraph(domain, bold: true);
            }

            body.Link(Anchor(control.Id), control.Id + " " + control.Title);
        }

        var evidence = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in report.Evidence)
            evidence.TryAdd(item.Id, item.Title);

        string? current = null;
        foreach (var control in ordered)
        {
            var domain = DomainHeading(control.Domain);
            var firstInDomain = !string.Equals(current, domain, StringComparison.Ordinal);
            current = domain;
            if (firstInDomain)
                body.H1(domain, pageBreak: true);
            body.H2(control.Id + " " + control.Title, pageBreak: !firstInDomain, bookmark: Anchor(control.Id));
            body.Paragraph(control.Objective.Length == 0 ? control.Title : control.Objective);
            if (explanations)
                body.Why(ControlWhy(control));
            body.Paragraph("Your status: " + Labels.Control(control.Status));
            body.Paragraph("Evidence to keep: " + EvidenceLine(control, evidence));
        }
    }

    private static void Risks(DocxBody body, StudyReport report)
    {
        body.Title("Risk register");
        Notice(body, report);
        var above = Ordered(report.Risks.Where(row => row.AboveAppetite));
        var rest = Ordered(report.Risks.Where(row => !row.AboveAppetite));
        body.H1("Above your appetite");
        if (above.Count == 0)
            body.Paragraph(OutputCopy.NoRisksAbove);
        else
            body.Table(["Risk", "Where", "Band", "Action", "Owner"], above.Select(row => RiskRow(report, row)).ToArray());

        body.H1("Other risks");
        if (rest.Count == 0)
            body.Paragraph("No other risks are in this register.");
        else
            body.Table(["Risk", "Where", "Band", "Action", "Owner"], rest.Select(row => RiskRow(report, row)).ToArray());
    }

    private static void Notice(DocxBody body, StudyReport report)
    {
        if (report.Fictional)
            body.Paragraph(OutputCopy.Fictional);
        if (report.AnyDraft)
            body.Paragraph(OutputCopy.Draft);
    }

    private static IReadOnlyList<string> RiskRow(StudyReport report, StudyRiskRow row)
    {
        var band = row.EffectiveBand.Length > 0 ? row.EffectiveBand : row.ResidualBand;
        var title = row.Title.Length == 0 ? row.RiskId : row.Title;
        var owner = row.Owner.Length == 0 ? "Unassigned" : row.Owner;
        return [title, Where(report, row), band, ActionText(row.ProposedTreatment, ""), owner];
    }

    private static List<StudyRiskRow> Ordered(IEnumerable<StudyRiskRow> rows) =>
        rows.OrderBy(row => row.RiskId, StringComparer.Ordinal)
            .ThenBy(row => row.SystemId, StringComparer.Ordinal)
            .ToList();

    private static string Where(StudyReport report, StudyRiskRow risk)
    {
        if (risk.SystemId.Length == 0 || string.Equals(risk.Level, "org", StringComparison.Ordinal))
            return "Organisation";
        foreach (var system in report.Systems)
        {
            if (string.Equals(system.Id, risk.SystemId, StringComparison.Ordinal))
                return system.Name.Length > 0 ? system.Name : system.Id;
        }

        return risk.SystemId;
    }

    private static string ActionText(string treatment, string title)
    {
        var label = treatment switch
        {
            "mitigate" => "Reduce this risk",
            "cease/redesign" => "Stop or redesign",
            _ => treatment,
        };
        if (label.Length == 0)
            return title;
        if (title.Length == 0)
            return label;
        return label + ": " + title;
    }

    private static string ControlWhy(StudyControlRow control)
    {
        var bits = new List<string>();
        if (control.Frameworks.Count > 0)
            bits.Add("Frameworks: " + string.Join(", ", control.Frameworks.OrderBy(id => id, StringComparer.Ordinal)));
        if (control.Requirements.Count > 0)
            bits.Add("Requirements: " + string.Join(", ", control.Requirements.OrderBy(id => id, StringComparer.Ordinal)));
        if (bits.Count == 0)
            return "This control is in your control library.";
        return string.Join(". ", bits) + ".";
    }

    private static string EvidenceLine(StudyControlRow control, IReadOnlyDictionary<string, string> titles)
    {
        if (control.Evidence.Count == 0)
            return "No evidence item is linked yet.";
        var parts = new List<string>();
        foreach (var id in control.Evidence.OrderBy(item => item, StringComparer.Ordinal))
        {
            if (titles.TryGetValue(id, out var title) && title.Length > 0)
                parts.Add(id + ": " + title);
            else
                parts.Add(id);
        }

        return string.Join("; ", parts);
    }

    private static readonly IReadOnlyDictionary<string, string> ShortNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["euaia"] = "EU AI Act",
        ["gdpr"] = "GDPR",
        ["nis2"] = "NIS2",
        ["dora"] = "DORA",
        ["co-aia"] = "Colorado AI Act",
        ["nyc-ll144"] = "NYC Local Law 144",
        ["ccpa"] = "CCPA",
        ["iso42001"] = "ISO/IEC 42001",
        ["iso27001"] = "ISO/IEC 27001",
        ["iso23894"] = "ISO/IEC 23894",
        ["nist-ai-rmf"] = "NIST AI RMF",
        ["nist-ai-600-1"] = "NIST AI 600-1",
        ["nist-csf-2"] = "NIST CSF 2.0",
        ["soc2"] = "SOC 2",
        ["oecd-ai"] = "OECD AI Principles",
    };

    private static void WriteClauses(DocxBody body, StudyReport report, bool explanations, IReadOnlyList<AssembledClause> clauses)
    {
        // The main pack is for reading and signing: clause ids, implemented controls and source ids stay in the
        // specialist folder. Explanations add one readable "why" box per section (owner decision, 2026-10-19).
        if (explanations)
            body.Why(SectionWhy(clauses, report));
        foreach (var text in MergePerTool(clauses, report))
            body.Markdown(text);
    }

    /// <summary>
    /// A rule written once per AI tool repeats with only the tool's name changed (232 repeated paragraphs for a company
    /// with five tools, 2026-10-19). Such a rule is written once, with "the AI tool" in place of the name and an
    /// "Applies to:" line. A rule whose wording differs per tool beyond the name is written per tool, as before.
    /// </summary>
    private static IEnumerable<string> MergePerTool(IReadOnlyList<AssembledClause> clauses, StudyReport report)
    {
        var names = report.Systems.ToDictionary(system => system.Id, system => system.Name, StringComparer.Ordinal);
        var groups = new List<List<AssembledClause>>();
        var byId = new Dictionary<string, List<AssembledClause>>(StringComparer.Ordinal);
        foreach (var clause in clauses)
        {
            if (clause.SystemId.Length > 0 && byId.TryGetValue(clause.Id, out var group))
            {
                group.Add(clause);
                continue;
            }

            group = [clause];
            groups.Add(group);
            if (clause.SystemId.Length > 0)
                byId[clause.Id] = group;
        }

        foreach (var group in groups)
        {
            if (group.Count == 1)
            {
                yield return group[0].Text;
                continue;
            }

            var generic = group.Select(clause => Generic(clause, names)).ToArray();
            if (generic.Any(text => text is null) || generic.Distinct(StringComparer.Ordinal).Count() > 1)
            {
                foreach (var clause in group)
                    yield return clause.Text;
                continue;
            }

            var tools = group.Select(clause => names[clause.SystemId]).ToArray();
            yield return generic[0]!.TrimEnd() + "\n\nApplies to: " + JoinNames(tools) + ".";
        }
    }

    private static string? Generic(AssembledClause clause, IReadOnlyDictionary<string, string> names)
    {
        if (!names.TryGetValue(clause.SystemId, out var name) || name.Length == 0 || !clause.Text.Contains(name, StringComparison.Ordinal))
            return null;
        return clause.Text.Replace(name, "the AI tool", StringComparison.Ordinal);
    }

    private static string JoinNames(IReadOnlyList<string> names) =>
        names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];

    /// <summary>"These rules follow: EU AI Act Art. 4; ISO/IEC 42001 A.2.2, A.9.2." Only frameworks that apply to this company.</summary>
    private static string SectionWhy(IReadOnlyList<AssembledClause> clauses, StudyReport report)
    {
        var applies = new HashSet<string>(
            report.Frameworks.Where(item => item.Result is "mandatory" or "voluntary" or "needs_review").Select(item => item.Id),
            StringComparer.Ordinal);
        var byFramework = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var source in clauses.SelectMany(clause => clause.Sources))
        {
            var parts = source.Split(':', 2);
            if (parts.Length != 2 || !applies.Contains(parts[0]))
                continue;
            if (!byFramework.TryGetValue(parts[0], out var refs))
                byFramework[parts[0]] = refs = new SortedSet<string>(StringComparer.Ordinal);
            refs.Add(Reference(parts[0], parts[1]));
        }

        if (byFramework.Count == 0)
            return "These rules are good practice for any business that uses AI tools.";
        var groups = byFramework.Select(pair => (ShortNames.TryGetValue(pair.Key, out var name) ? name : pair.Key) + " " + string.Join(", ", pair.Value));
        return "These rules follow: " + string.Join("; ", groups) + ".";
    }

    /// <summary>art-5-1-a → Art. 5(1)(a); annex-iii → Annex III; GOVERN-1.2 → GOVERN 1.2; ISO ids stay as they are.</summary>
    private static string Reference(string framework, string id)
    {
        if (framework is "euaia" or "gdpr" or "nis2" or "dora")
        {
            if (id.StartsWith("annex-", StringComparison.Ordinal))
                return "Annex " + id["annex-".Length..].ToUpperInvariant();
            var bits = id.Split('-');
            if (bits.Length >= 2 && bits[0] == "art")
                return "Art. " + bits[1] + string.Concat(bits.Skip(2).Select(bit => "(" + bit + ")"));
        }

        if (framework is "nist-ai-rmf")
            return id.Replace('-', ' ');
        return id;
    }

    private static bool IsDo(AssembledSection section) =>
        Contains(section.Id, "permit") || Contains(section.Heading, "permit");

    private static bool IsDont(AssembledSection section) =>
        Contains(section.Id, "prohibit") || Contains(section.Heading, "prohibit");

    private static bool Contains(string text, string part) =>
        text.Contains(part, StringComparison.OrdinalIgnoreCase);

    private static string UsedFor(string? description) =>
        string.IsNullOrWhiteSpace(description) ? "Not described." : description.Trim();

    private static string RiskLevel(StudySystem system)
    {
        var tier = PlainTier(system.Tier);
        if (string.Equals(system.Confidence, "needs_review", StringComparison.Ordinal))
            return tier.Length == 0 ? "Needs review" : "Needs review (" + tier + ")";
        return tier;
    }

    /// <summary>Pack wording for a tier. "Limited" stays a risk level; the duty itself is in What applies.</summary>
    private static string PlainTier(string? tier) => tier switch
    {
        "prohibited" => "Prohibited",
        "high" => "High-risk",
        "limited" => "Tell people it is AI",
        "minimal" => "Low",
        "out_of_scope" => "Not applicable",
        _ => Labels.Tier(tier),
    };

    private static string WhatApplies(StudySystem system)
    {
        var parts = new List<string>();
        foreach (var item in system.Transparency)
            parts.Add(TransparencyLabel(item));
        if (system.Gpai.Count > 0)
            parts.Add("General-purpose AI duties");
        if (parts.Count == 0)
        {
            var tier = PlainTier(system.Tier);
            if (tier.Length > 0)
                parts.Add(tier);
        }

        return parts.Count == 0 ? "" : string.Join(". ", parts);
    }

    private static string TransparencyLabel(string id) => id switch
    {
        "art-50-1" => "Tell people they are interacting with an AI",
        "art-50-2" => "Mark synthetic content as artificial",
        "art-50-3" => "Tell people about emotion recognition or biometric categorisation",
        "art-50-4" => "Disclose deepfakes",
        _ => id,
    };

    private static IReadOnlyList<StudyRoadmapRow> Steps(StudyReport report)
    {
        var steps = new List<StudyRoadmapRow>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in report.FirstSteps)
        {
            if (steps.Count >= 5)
                break;
            if (seen.Add(StepKey(row)))
                steps.Add(row);
        }

        foreach (var row in report.Roadmap)
        {
            if (steps.Count >= 5)
                break;
            if (seen.Add(StepKey(row)))
                steps.Add(row);
        }

        return steps;
    }

    private static string StepKey(StudyRoadmapRow row) =>
        row.RiskId + "\u001f" + row.SystemId + "\u001f" + row.Days.ToString(CultureInfo.InvariantCulture);

    private static string OwnerSuffix(string owner) => owner.Length == 0 ? "" : " (" + owner + ")";

    private static string ScoreSuffix(int? score) =>
        score is int value ? ", score " + value.ToString(CultureInfo.InvariantCulture) : "";

    private static string Due(StudyReport report, StudyRoadmapRow row)
    {
        var label = row.Days.ToString(CultureInfo.InvariantCulture) + " days";
        if (!IsoDate.TryParse(report.AsOf, out var date))
            return label;
        return label + " (" + date.AddDays(row.Days).ToString(IsoDate.Format, CultureInfo.InvariantCulture) + ")";
    }

    private static string ReviewDate(StudyReport report, IReadOnlyList<AssembledPolicy> policies)
    {
        if (!IsoDate.TryParse(report.AsOf, out var date))
            return report.AsOf;
        var months = 12;
        var found = false;
        foreach (var policy in policies)
        {
            if (policy.ReviewCycleMonths is not int value || value <= 0)
                continue;
            if (!found || value < months)
                months = value;
            found = true;
        }

        return date.AddMonths(months).ToString(IsoDate.Format, CultureInfo.InvariantCulture);
    }

    private static Lead FindLead(IReadOnlyList<AssembledPolicy> policies)
    {
        foreach (var policy in policies)
        {
            if (string.Equals(policy.OwnerRole, "ai_governance_lead", StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(policy.OwnerName))
                return new Lead(policy.OwnerName, RoleLabel(policy.OwnerRole));
        }

        foreach (var policy in policies)
        {
            if (!string.IsNullOrEmpty(policy.OwnerName))
                return new Lead(policy.OwnerName, RoleLabel(policy.OwnerRole));
        }

        return new Lead("", "AI governance lead");
    }

    private static string RoleLabel(string? role) => role switch
    {
        "ai_governance_lead" => "AI governance lead",
        "executive_owner" => "Executive owner",
        "dpo" => "Data protection contact",
        "ciso" => "IT and security contact",
        _ => string.IsNullOrEmpty(role) ? "Owner" : role.Replace('_', ' '),
    };

    private static string ToolSuffix(StudyReport report, string systemId)
    {
        if (systemId.Length == 0 || string.Equals(systemId, report.CompanyId, StringComparison.Ordinal))
            return "";
        foreach (var system in report.Systems)
        {
            if (!string.Equals(system.Id, systemId, StringComparison.Ordinal))
                continue;
            var name = system.Name.Length > 0 ? system.Name : system.Id;
            return " (" + name + ")";
        }

        return " (" + systemId + ")";
    }

    private static string PlainHeading(string heading) => heading switch
    {
        "Reporting and triage" => "Reporting",
        "Instructions for deployers" => "Supplier instructions",
        "Interaction, synthetic content, and biometrics" => "Talking to people and generated content",
        "Fitness of data" => "Whether the data fits",
        "Classification facts" => "How the tool is classified",
        _ => heading,
    };

    private static string DomainHeading(string domain)
    {
        if (string.IsNullOrEmpty(domain))
            return "Other";
        var words = domain.Split('_', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            if (words[i].Length == 0)
                continue;
            words[i] = char.ToUpperInvariant(words[i][0]) + words[i][1..];
        }

        return string.Join(" ", words);
    }

    private static string Anchor(string id)
    {
        var builder = new StringBuilder("b_");
        foreach (var ch in id)
            builder.Append(char.IsAsciiLetterOrDigit(ch) ? ch : '_');
        return builder.ToString();
    }

    private readonly record struct Lead(string Name, string Label);
}
