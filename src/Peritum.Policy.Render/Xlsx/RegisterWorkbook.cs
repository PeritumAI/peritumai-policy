using System.Globalization;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Oxl = DocumentFormat.OpenXml.Spreadsheet;

namespace Peritum.Policy.Render.Xlsx;

public static class RegisterWorkbook
{
    public static byte[] Render(StudyReport report, bool printSettings = false)
    {
        using var workbook = new XLWorkbook();
        var stamp = Stamp.Utc(report.AsOf);
        workbook.Properties.Title = "Registers";
        workbook.Properties.Author = OutputCopy.Product;
        workbook.Properties.LastModifiedBy = OutputCopy.Product;
        workbook.Properties.Subject = report.CompanyName + " " + report.AsOf;
        workbook.Properties.Created = stamp;
        workbook.Properties.Modified = stamp;
        workbook.Properties.Category = "";
        workbook.Properties.Keywords = "";
        workbook.Properties.Comments = "";
        var print = printSettings ? report : null;

        Sheet(workbook, "AI Systems",
            Cols(("System ID", 22, true), ("Name", 28, false), ("Description", 48, false), ("Roles", 28, false), ("Tier", 16, false), ("Confidence", 16, false), ("Transparency", 28, false), ("GPAI", 24, false), ("Reasons", 64, false)),
            report.Systems.Select(system => Row(
                system.Id,
                system.Name,
                system.Description,
                system.RoleText,
                Labels.Tier(system.Tier),
                Labels.Confidence(system.Confidence),
                string.Join(", ", system.Transparency),
                string.Join(", ", system.Gpai),
                string.Join(" ", system.Reasons))).ToList(), print);

        Sheet(workbook, "Obligations",
            Cols(("Requirement ID", 28, true), ("Framework", 22, false), ("System", 18, true), ("Title", 42, false), ("Ref", 16, true), ("Temporal", 14, false), ("Gap", 12, false), ("Mapping coverage", 18, false), ("Mapping status", 16, false), ("Content status", 16, false), ("Verify", 16, false), ("Controls", 36, false), ("Sources", 42, false)),
            report.Obligations.Select(item => Row(
                item.RequirementId,
                item.FrameworkId,
                item.SystemId,
                item.Title,
                item.Ref,
                Labels.Temporal(item.Temporal),
                Labels.Control(item.Gap),
                item.MappingCoverage,
                Labels.Content(item.MappingStatus),
                Labels.Content(item.ContentStatus),
                item.Verify || item.MappingVerify ? "Verify source" : "",
                string.Join(", ", item.Controls),
                string.Join(", ", item.Sources))).ToList(), print);

        Sheet(workbook, "Controls & Gaps",
            Cols(("Control ID", 16, true), ("Title", 36, false), ("Domain", 16, false), ("Type", 14, false), ("Status", 14, false), ("Content status", 16, false), ("Verify", 16, false), ("Frameworks", 28, false), ("Evidence count", 16, false), ("Objective", 48, false), ("Test procedure", 48, false), ("Requirements", 36, false)),
            report.Controls.Select(item => Row(
                item.Id,
                item.Title,
                item.Domain,
                item.Type,
                Labels.Control(item.Status),
                Labels.Content(item.ContentStatus),
                item.Verify ? "Verify source" : "",
                string.Join(", ", item.Frameworks),
                item.Evidence.Count.ToString(CultureInfo.InvariantCulture),
                item.Objective,
                item.TestProcedure,
                string.Join(", ", item.Requirements))).ToList(), print);

        Sheet(workbook, "Risk Register",
            Cols(("Risk ID", 16, true), ("Title", 36, false), ("Level", 12, false), ("System", 16, true), ("Category", 18, false),
                ("Inherent L", 12, false), ("Inherent I", 12, false), ("Inherent score", 14, false), ("Inherent band", 14, false),
                ("Modifiers", 42, false), ("Mitigations", 42, false),
                ("Residual L", 12, false), ("Residual I", 12, false), ("Residual score", 14, false), ("Residual band", 14, false),
                ("Reviewer inherent L", 18, false), ("Reviewer inherent I", 18, false), ("Reviewer inherent score", 20, false), ("Reviewer inherent band", 20, false),
                ("Reviewer residual L", 18, false), ("Reviewer residual I", 18, false), ("Reviewer residual score", 20, false), ("Reviewer residual band", 20, false),
                ("Effective score", 16, false), ("Effective band", 14, false),
                ("Decision", 14, false), ("Reviewer reason", 42, false), ("Reviewer", 14, false), ("Date", 14, false), ("Disagreement", 16, false),
                ("Above appetite", 16, false), ("Proposed treatment", 18, false), ("Proposed controls", 28, false), ("Owner", 24, false),
                ("Target score", 14, false), ("Target band", 14, false), ("Frameworks", 36, false)),
            report.Risks.Select(RiskCells).ToList(), print);

        Sheet(workbook, "SoA-27001", SoaColumns(), report.Iso27001Soa.Select(SoaCells).ToList(), print);
        Sheet(workbook, "SoA-42001", SoaColumns(), report.Iso42001Soa.Select(SoaCells).ToList(), print);

        Sheet(workbook, "Evidence",
            Cols(("Evidence ID", 18, true), ("Title", 36, false), ("Description", 48, false), ("Controls", 36, false), ("Content status", 16, false), ("Verify", 16, false)),
            report.Evidence.Select(item => Row(item.Id, item.Title, item.Description, item.Controls, Labels.Content(item.ContentStatus), item.Verify ? "Verify source" : "")).ToList(), print);

        Sheet(workbook, "RACI",
            Cols(("Domain", 18, false), ("Responsible", 32, false), ("Accountable", 32, false), ("Consulted", 36, false), ("Informed", 36, false)),
            report.Raci.Select(item => Row(item.Domain, item.Responsible, item.Accountable, item.Consulted, item.Informed)).ToList(), print);

        Sheet(workbook, "Roadmap",
            Cols(("Days", 10, false), ("Risk ID", 16, true), ("System", 16, true), ("Title", 42, false), ("Band", 14, false), ("Score", 10, false), ("Treatment", 18, false), ("Owner", 24, false), ("Target score", 14, false), ("Target band", 14, false)),
            report.Roadmap.Select(item => Row(
                item.Days.ToString(CultureInfo.InvariantCulture),
                item.RiskId,
                item.SystemId,
                item.Title,
                item.Band,
                Num(item.Score),
                item.Treatment,
                item.Owner,
                Num(item.TargetScore),
                item.TargetBand)).ToList(), print);

        Sheet(workbook, "Coverage",
            Cols(("Framework", 22, true), ("Name", 36, false), ("Requirements met", 18, false), ("Requirements partial", 20, false), ("Requirement gaps", 18, false), ("Requirements total", 18, false), ("Percent", 12, false)),
            report.Coverage.Select(item => Row(
                item.FrameworkId,
                item.Name,
                item.Met.ToString(CultureInfo.InvariantCulture),
                item.Partial.ToString(CultureInfo.InvariantCulture),
                item.Gap.ToString(CultureInfo.InvariantCulture),
                item.Total.ToString(CultureInfo.InvariantCulture),
                item.Percent.ToString(CultureInfo.InvariantCulture))).ToList(), print);

        Sheet(workbook, "Disagreements",
            Cols(("Risk ID", 16, true), ("System", 16, true), ("Title", 36, false), ("Engine score", 14, false), ("Engine band", 14, false), ("Effective score", 16, false), ("Effective band", 16, false), ("Difference", 12, false), ("Reason", 48, false), ("Reviewer", 14, false), ("Date", 14, false), ("Modifiers", 36, false), ("Mitigations", 36, false)),
            report.Disagreements.Select(item => Row(
                item.RiskId,
                item.SystemId,
                item.Title,
                Num(item.ResidualScore),
                item.ResidualBand,
                Num(item.EffectiveScore),
                item.EffectiveBand,
                Num(item.ScoreDifference),
                item.ReviewerReason,
                item.Reviewer,
                item.ReviewerDate,
                item.Modifiers,
                item.Mitigations)).ToList(), print);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var bytes = stream.ToArray();
        return printSettings ? FitColumnsToOnePageWide(bytes) : bytes;
    }

    private static byte[] FitColumnsToOnePageWide(byte[] package)
    {
        using var stream = new MemoryStream();
        stream.Write(package, 0, package.Length);
        stream.Position = 0;
        using (var document = SpreadsheetDocument.Open(stream, true))
        {
            var workbook = document.WorkbookPart;
            if (workbook is null)
                return package;

            foreach (var part in workbook.WorksheetParts.OrderBy(item => item.Uri.ToString(), StringComparer.Ordinal))
            {
                if (part.Worksheet is not { } sheet)
                    continue;
                var setup = sheet.Elements<Oxl.PageSetup>().FirstOrDefault();
                if (setup is null)
                    continue;
                setup.FitToWidth = 1U;
                setup.FitToHeight = null;

                var properties = sheet.Elements<Oxl.SheetProperties>().FirstOrDefault();
                if (properties is null)
                {
                    properties = new Oxl.SheetProperties();
                    sheet.InsertAt(properties, 0);
                }

                var fit = properties.Elements<Oxl.PageSetupProperties>().FirstOrDefault();
                if (fit is null)
                {
                    fit = new Oxl.PageSetupProperties();
                    properties.Append(fit);
                }

                fit.FitToPage = true;
                sheet.Save();
            }

            workbook.Workbook?.Save();
        }

        return stream.ToArray();
    }

    private static (string Header, double Width, bool Mono)[] SoaColumns() =>
        Cols(("Requirement ID", 28, true), ("Ref", 14, true), ("Title", 42, false), ("Applicable", 14, false), ("Reason", 48, false), ("Systems", 24, false), ("Controls", 36, false), ("Implementation", 16, false), ("Content status", 16, false), ("Verify", 16, false));

    private static string?[] SoaCells(StudySoaRow item) => Row(
        item.RequirementId,
        item.Ref,
        item.Title,
        Labels.YesNo(item.Applicable),
        item.Reason,
        item.Systems,
        item.Controls,
        Labels.Control(item.Implementation),
        Labels.Content(item.ContentStatus),
        item.Verify ? "Verify source" : "");

    private static string?[] RiskCells(StudyRiskRow item) => Row(
        item.RiskId, item.Title, item.Level, item.SystemId, item.Category,
        Num(item.InherentLikelihood), Num(item.InherentImpact), Num(item.InherentScore), item.InherentBand,
        item.Modifiers, item.Mitigations,
        Num(item.ResidualLikelihood), Num(item.ResidualImpact), Num(item.ResidualScore), item.ResidualBand,
        Num(item.ReviewerInherentLikelihood), Num(item.ReviewerInherentImpact), Num(item.ReviewerInherentScore), item.ReviewerInherentBand,
        Num(item.ReviewerResidualLikelihood), Num(item.ReviewerResidualImpact), Num(item.ReviewerResidualScore), item.ReviewerResidualBand,
        Num(item.EffectiveScore), item.EffectiveBand,
        item.Decision, item.ReviewerReason, item.Reviewer, item.ReviewerDate, item.Disagreement ? "You differ" : "",
        Labels.YesNo(item.AboveAppetite), item.ProposedTreatment, item.ProposedControls, item.Owner,
        Num(item.TargetScore), item.TargetBand, item.Frameworks);

    private static void Sheet(XLWorkbook workbook, string name, (string Header, double Width, bool Mono)[] columns, IReadOnlyList<string?[]> rows, StudyReport? print)
    {
        var sheet = workbook.Worksheets.Add(name);
        for (var column = 0; column < columns.Length; column++)
        {
            var cell = sheet.Cell(1, column + 1);
            cell.Value = columns[column].Header;
            cell.Style.Font.FontName = "Calibri";
            cell.Style.Font.FontSize = 11;
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#071329");
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Column(column + 1).Width = columns[column].Width;
        }

        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var values = rows[rowIndex];
            for (var column = 0; column < columns.Length; column++)
            {
                var cell = sheet.Cell(rowIndex + 2, column + 1);
                var text = column < values.Length ? values[column] ?? "" : "";
                cell.Value = text;
                cell.Style.Font.FontName = columns[column].Mono ? "Consolas" : "Calibri";
                cell.Style.Font.FontSize = 11;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                cell.Style.Alignment.WrapText = !columns[column].Mono;
                Paint(cell, text);
            }
        }

        var lastRow = Math.Max(1, rows.Count + 1);
        sheet.Range(1, 1, lastRow, columns.Length).SetAutoFilter();
        sheet.SheetView.FreezeRows(1);
        if (print is not null)
            ApplyPrint(sheet, print, name);
    }

    private static void ApplyPrint(IXLWorksheet sheet, StudyReport report, string name)
    {
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.FitToPages(1, 0);
        sheet.PageSetup.SetRowsToRepeatAtTop(1, 1);
        sheet.PageSetup.Margins.Left = 0.25;
        sheet.PageSetup.Margins.Right = 0.25;
        sheet.PageSetup.Margins.Top = 0.75;
        sheet.PageSetup.Margins.Bottom = 0.75;
        sheet.PageSetup.Margins.Header = 0.3;
        sheet.PageSetup.Margins.Footer = 0.3;
        sheet.PageSetup.Footer.Left.AddText(report.CompanyName ?? "");
        sheet.PageSetup.Footer.Center.AddText(name);
        sheet.PageSetup.Footer.Right.AddText("Page ");
        sheet.PageSetup.Footer.Right.AddText(XLHFPredefinedText.PageNumber);
        sheet.PageSetup.Footer.Right.AddText(" of ");
        sheet.PageSetup.Footer.Right.AddText(XLHFPredefinedText.NumberOfPages);
        foreach (var cell in sheet.CellsUsed())
            cell.Style.Alignment.WrapText = true;
    }

    private static void Paint(IXLCell cell, string text)
    {
        var (foreground, background) = text switch
        {
            "Critical" or "Prohibited" => ("#B91C1C", "#FEE2E2"),
            "High" or "High-risk" or "Partial" or "Verify source" or "Upcoming" => ("#B45309", "#FEF3C7"),
            "Medium" or "Transparency" or "In force" or "Reviewed" => ("#0E7490", "#F0F2F8"),
            "Low" or "Met" or "Approved" => ("#15803D", "#DCFCE7"),
            "Gap" => ("#B91C1C", "#FEE2E2"),
            "Needs review" or "Applies" or "You differ" => ("#6D28D9", "#EDE9FE"),
            "Draft" or "Chosen" or "Not applicable" or "Minimal" or "Determined" => ("#4B5563", "#F3F4F6"),
            _ => ((string?)null, (string?)null),
        };
        if (foreground is null || background is null)
            return;
        cell.Style.Fill.BackgroundColor = XLColor.FromHtml(background);
        cell.Style.Font.FontColor = XLColor.FromHtml(foreground);
        cell.Style.Font.Bold = true;
    }

    private static (string Header, double Width, bool Mono)[] Cols(params (string Header, double Width, bool Mono)[] columns) => columns;

    private static string?[] Row(params string?[] values) => values;

    private static string Num(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
}

public static class Stamp
{
    public static DateTime Utc(string? asOf)
    {
        if (!IsoDate.TryParse(asOf, out var date))
            date = new DateOnly(2026, 10, 1);
        return date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
    }
}
