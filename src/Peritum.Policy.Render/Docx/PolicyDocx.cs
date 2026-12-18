using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Markdown;
using Peritum.Policy.Render.Xlsx;

namespace Peritum.Policy.Render.Docx;

public static class PolicyEdition
{
    public const string Study = "study";
    public const string Clean = "clean";

    public static bool TryParse(string? text, out string edition, out string error)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            edition = Study;
            error = "";
            return true;
        }

        var value = text.Trim();
        if (value is Study or Clean)
        {
            edition = value;
            error = "";
            return true;
        }

        edition = Study;
        error = "Unknown edition '" + value + "'. Use study or clean.";
        return false;
    }
}

public static class PolicyDocx
{
    public static byte[] Render(StudyReport report, StudyPolicy policy) =>
        Render(report, policy, PolicyEdition.Study);

    public static byte[] Render(StudyReport report, StudyPolicy policy, string edition)
    {
        var study = !string.Equals(edition, PolicyEdition.Clean, StringComparison.Ordinal);
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        {
            var main = document.AddMainDocumentPart();
            var stylesPart = main.AddNewPart<StyleDefinitionsPart>();
            stylesPart.Styles = BuildStyles();
            var numbering = BuildNumbering();
            var numberingPart = main.AddNewPart<NumberingDefinitionsPart>();
            numberingPart.Numbering = numbering;

            var headerPart = main.AddNewPart<HeaderPart>();
            headerPart.Header = BuildHeader(report.CompanyName, policy.Id);
            var footerPart = main.AddNewPart<FooterPart>();
            footerPart.Footer = BuildFooter(report);

            var body = new Body();
            body.Append(Title(policy.Title));
            body.Append(ControlTable(report, policy));
            if (study && policy.Verify)
                body.Append(Paragraph("Normal", "Verify source: " + (policy.VerifyNote.Length == 0 ? "Verify source." : policy.VerifyNote), 22, "B45309", bold: true));

            var nextNumber = 3;
            foreach (var section in policy.Sections)
            {
                body.Append(Heading("Heading1", section.Heading, 40));
                foreach (var clause in section.Clauses)
                {
                    if (study)
                    {
                        var heading = clause.Id;
                        if (clause.SystemId.Length > 0)
                            heading += " · " + clause.SystemId;
                        heading += " · " + Labels.Content(clause.Status);
                        if (clause.Verify)
                            heading += " · Verify source";
                        var style = clause.SystemId.Length > 0 ? "Heading3" : "Heading2";
                        var size = clause.SystemId.Length > 0 ? 24 : 28;
                        body.Append(Heading(style, heading, size));
                    }

                    foreach (var block in MarkdownBlocks.Parse(clause.Text))
                        AppendBlock(body, numbering, block, ref nextNumber);
                    if (!study)
                        continue;
                    if (clause.Implements.Count > 0)
                        body.Append(Paragraph("Normal", "Implements: " + string.Join(", ", clause.Implements), 22, "4B5A73", bold: false));
                    if (clause.Sources.Count > 0)
                        body.Append(Paragraph("Normal", "Sources: " + string.Join(", ", clause.Sources), 22, "4B5A73", bold: false));
                }
            }

            body.Append(new SectionProperties(
                new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(headerPart) },
                new FooterReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(footerPart) },
                new PageSize { Width = 11906U, Height = 16838U },
                new PageMargin { Top = 1134, Bottom = 1134, Left = 1134, Right = 1134, Header = 567U, Footer = 567U }));

            main.Document = new Document(body);
            var stamp = Stamp.Utc(report.AsOf);
            document.PackageProperties.Creator = OutputCopy.Product;
            document.PackageProperties.Title = policy.Title;
            document.PackageProperties.Subject = policy.Id;
            document.PackageProperties.LastModifiedBy = OutputCopy.Product;
            document.PackageProperties.Revision = "1";
            document.PackageProperties.Created = stamp;
            document.PackageProperties.Modified = stamp;
            stylesPart.Styles.Save();
            headerPart.Header.Save();
            footerPart.Footer.Save();
            numberingPart.Numbering.Save();
            main.Document.Save();
        }

        return stream.ToArray();
    }

    private static void AppendBlock(Body body, Numbering numbering, MdBlock block, ref int nextNumber)
    {
        switch (block)
        {
            case MdParagraph paragraph:
                body.Append(SpanParagraph(paragraph.Spans, numberingId: null, styleId: "Normal"));
                break;
            case MdList list:
                var id = list.Ordered ? nextNumber++ : 1;
                if (list.Ordered)
                {
                    numbering.Append(new NumberingInstance(new AbstractNumId { Val = 2 }) { NumberID = id });
                }

                foreach (var item in list.Items)
                    body.Append(SpanParagraph(item, id, "Normal"));
                break;
        }
    }

    private static Paragraph SpanParagraph(IReadOnlyList<MdSpan> spans, int? numberingId, string styleId)
    {
        var properties = new ParagraphProperties(new ParagraphStyleId { Val = styleId });
        if (numberingId is int id)
        {
            properties.Append(new NumberingProperties(
                new NumberingLevelReference { Val = 0 },
                new NumberingId { Val = id }));
        }

        var paragraph = new Paragraph(properties);
        AppendSpans(paragraph, spans, bold: false, italic: false);
        if (!paragraph.Elements<Run>().Any())
            paragraph.Append(Run("", 22, "0B1236", bold: false, italic: false));
        return paragraph;
    }

    private static void AppendSpans(Paragraph paragraph, IReadOnlyList<MdSpan> spans, bool bold, bool italic)
    {
        foreach (var span in spans)
        {
            switch (span)
            {
                case MdText text:
                    paragraph.Append(Run(text.Text, 22, "0B1236", bold, italic));
                    break;
                case MdEmphasis emphasis:
                    AppendSpans(paragraph, emphasis.Children, bold || emphasis.Bold, italic || emphasis.Italic);
                    break;
            }
        }
    }

    private static Paragraph Title(string text)
    {
        var paragraph = new Paragraph(new ParagraphProperties(
            new ParagraphStyleId { Val = "Title" },
            new ParagraphBorders(new BottomBorder { Val = BorderValues.Single, Color = "6D28D9", Size = 16, Space = 1 })));
        paragraph.Append(Run(text, 40, "0B1236", bold: true, italic: false));
        return paragraph;
    }

    private static Paragraph Heading(string styleId, string text, int halfPoints)
    {
        var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = styleId }));
        paragraph.Append(Run(text, halfPoints, "0B1236", bold: true, italic: false));
        return paragraph;
    }

    private static Paragraph Paragraph(string styleId, string text, int halfPoints, string color, bool bold)
    {
        var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = styleId }));
        paragraph.Append(Run(text, halfPoints, color, bold, italic: false));
        return paragraph;
    }

    private static Table ControlTable(StudyReport report, StudyPolicy policy)
    {
        var borders = new TableBorders(
            new TopBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
            new LeftBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
            new BottomBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
            new RightBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
            new InsideHorizontalBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
            new InsideVerticalBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 });
        var table = new Table(
            new TableProperties(
                new TableWidth { Width = "9638", Type = TableWidthUnitValues.Dxa },
                borders),
            new TableGrid(
                new GridColumn { Width = "1606" },
                new GridColumn { Width = "1606" },
                new GridColumn { Width = "1606" },
                new GridColumn { Width = "1606" },
                new GridColumn { Width = "1606" },
                new GridColumn { Width = "1608" }));
        table.Append(Row(true, "Owner", "Version", "Effective date", "Review cycle", "Status", "Content pack"));
        var cycle = policy.ReviewCycleMonths is int months
            ? months.ToString(CultureInfo.InvariantCulture) + " months"
            : "";
        table.Append(Row(false, policy.Owner, report.PackVersion, report.AsOf, cycle, Labels.Content(policy.Status), report.PackId + " " + report.PackVersion + " " + report.PackHash));
        return table;
    }

    private static TableRow Row(bool header, params string[] values)
    {
        var row = new TableRow();
        foreach (var value in values)
            row.Append(Cell(value, header));
        return row;
    }

    private static TableCell Cell(string text, bool header)
    {
        var properties = new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = "1606" });
        if (header)
            properties.Append(new Shading { Val = ShadingPatternValues.Clear, Fill = "F0F2F8", Color = "auto" });
        var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Normal" }));
        paragraph.Append(Run(text, 22, "0B1236", header, italic: false));
        return new TableCell(properties, paragraph);
    }

    private static Header BuildHeader(string company, string policyId)
    {
        var table = new Table(
            new TableProperties(
                new TableWidth { Width = "9638", Type = TableWidthUnitValues.Dxa },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Nil },
                    new LeftBorder { Val = BorderValues.Nil },
                    new BottomBorder { Val = BorderValues.Nil },
                    new RightBorder { Val = BorderValues.Nil },
                    new InsideHorizontalBorder { Val = BorderValues.Nil },
                    new InsideVerticalBorder { Val = BorderValues.Nil })),
            new TableGrid(new GridColumn { Width = "4819" }, new GridColumn { Width = "4819" }));
        var left = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Normal" }));
        left.Append(Run(company, 18, "4B5A73", bold: false, italic: false));
        var rightParagraph = new Paragraph(new ParagraphProperties(
            new ParagraphStyleId { Val = "Normal" },
            new Justification { Val = JustificationValues.Right }));
        rightParagraph.Append(Run(policyId, 18, "4B5A73", bold: false, italic: false));
        table.Append(new TableRow(
            new TableCell(new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = "4819" }), left),
            new TableCell(new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = "4819" }), rightParagraph)));
        return new Header(table);
    }

    private static Footer BuildFooter(StudyReport report)
    {
        var footer = new Footer();
        footer.Append(Paragraph("Normal", OutputCopy.Disclaimer, 18, "4B5A73", bold: false));
        footer.Append(Paragraph("Normal", "Pack " + report.PackId + " " + report.PackVersion + " " + report.PackHash + " · as of " + report.AsOf, 18, "4B5A73", bold: false));
        var pages = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Normal" }));
        pages.Append(Run("page ", 18, "4B5A73", bold: false, italic: false));
        pages.Append(Field("PAGE"));
        pages.Append(Run(" of ", 18, "4B5A73", bold: false, italic: false));
        pages.Append(Field("NUMPAGES"));
        footer.Append(pages);
        return footer;
    }

    private static IEnumerable<OpenXmlElement> Field(string instruction)
    {
        yield return new Run(new FieldChar { FieldCharType = FieldCharValues.Begin });
        yield return new Run(new FieldCode(" " + instruction + " ") { Space = SpaceProcessingModeValues.Preserve });
        yield return new Run(new FieldChar { FieldCharType = FieldCharValues.End });
    }

    private static Run Run(string text, int halfPoints, string color, bool bold, bool italic)
    {
        var properties = new RunProperties(
            new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri" },
            new FontSize { Val = halfPoints.ToString(CultureInfo.InvariantCulture) },
            new FontSizeComplexScript { Val = halfPoints.ToString(CultureInfo.InvariantCulture) },
            new Color { Val = color });
        if (bold)
            properties.Append(new Bold());
        if (italic)
            properties.Append(new Italic());
        return new Run(properties, new Text(text) { Space = SpaceProcessingModeValues.Preserve });
    }

    private static Styles BuildStyles()
    {
        var styles = new Styles();
        var defaults = new RunPropertiesBaseStyle(
            new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri" },
            new FontSize { Val = "22" },
            new FontSizeComplexScript { Val = "22" },
            new Color { Val = "0B1236" });
        styles.Append(new DocDefaults(new RunPropertiesDefault(defaults)));
        styles.Append(ParagraphStyle("Normal", "Normal", 22, bold: false, outline: null, isDefault: true, border: false));
        styles.Append(ParagraphStyle("Title", "Title", 40, bold: true, outline: null, isDefault: false, border: true));
        styles.Append(ParagraphStyle("Heading1", "heading 1", 40, bold: true, outline: 0, isDefault: false, border: false));
        styles.Append(ParagraphStyle("Heading2", "heading 2", 28, bold: true, outline: 1, isDefault: false, border: false));
        styles.Append(ParagraphStyle("Heading3", "heading 3", 24, bold: true, outline: 2, isDefault: false, border: false));
        return styles;
    }

    private static Style ParagraphStyle(string id, string name, int halfPoints, bool bold, int? outline, bool isDefault, bool border)
    {
        var style = new Style { Type = StyleValues.Paragraph, StyleId = id };
        if (isDefault)
            style.Default = true;
        style.Append(new StyleName { Val = name });
        if (!isDefault)
            style.Append(new BasedOn { Val = "Normal" });
        style.Append(new NextParagraphStyle { Val = "Normal" });
        style.Append(new UIPriority { Val = id == "Normal" ? 0 : 9 });
        style.Append(new UnhideWhenUsed());
        style.Append(new PrimaryStyle());
        var paragraph = new StyleParagraphProperties();
        if (outline is int level)
            paragraph.Append(new OutlineLevel { Val = level });
        if (border)
        {
            paragraph.Append(new ParagraphBorders(
                new BottomBorder { Val = BorderValues.Single, Color = "6D28D9", Size = 16, Space = 1 }));
        }

        if (paragraph.HasChildren)
            style.Append(paragraph);
        var run = new StyleRunProperties(
            new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri" },
            new FontSize { Val = halfPoints.ToString(CultureInfo.InvariantCulture) },
            new FontSizeComplexScript { Val = halfPoints.ToString(CultureInfo.InvariantCulture) },
            new Color { Val = "0B1236" });
        if (bold)
        {
            run.Append(new Bold());
            run.Append(new BoldComplexScript());
        }

        style.Append(run);
        return style;
    }

    private static Numbering BuildNumbering()
    {
        var bullet = new AbstractNum { AbstractNumberId = 1 };
        bullet.Append(new MultiLevelType { Val = MultiLevelValues.HybridMultilevel });
        bullet.Append(Level("-", NumberFormatValues.Bullet, 0));
        var ordered = new AbstractNum { AbstractNumberId = 2 };
        ordered.Append(new MultiLevelType { Val = MultiLevelValues.HybridMultilevel });
        ordered.Append(Level("%1.", NumberFormatValues.Decimal, 0));
        var numbering = new Numbering(bullet, ordered);
        numbering.Append(new NumberingInstance(new AbstractNumId { Val = 1 }) { NumberID = 1 });
        return numbering;
    }

    private static Level Level(string text, NumberFormatValues format, int index)
    {
        var level = new Level { LevelIndex = index };
        level.Append(new StartNumberingValue { Val = 1 });
        level.Append(new NumberingFormat { Val = format });
        level.Append(new LevelText { Val = text });
        level.Append(new LevelJustification { Val = LevelJustificationValues.Left });
        return level;
    }
}
