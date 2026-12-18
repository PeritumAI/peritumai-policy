using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Markdown;
using Peritum.Policy.Render.Output;
using Peritum.Policy.Render.Xlsx;

namespace Peritum.Policy.Render.Docx;

public static class DocxKit
{
    public static byte[] Create(StudyReport report, string documentTitle, Action<DocxBody> build)
    {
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
            headerPart.Header = BuildHeader(report.CompanyName, documentTitle);
            var footerPart = main.AddNewPart<FooterPart>();
            footerPart.Footer = BuildFooter(report);

            var body = new Body();
            build(new DocxBody(body, numbering));
            body.Append(new SectionProperties(
                new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(headerPart) },
                new FooterReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(footerPart) },
                new PageSize { Width = 11906U, Height = 16838U },
                new PageMargin { Top = 1134, Bottom = 1134, Left = 1134, Right = 1134, Header = 567U, Footer = 567U }));

            main.Document = new Document(body);
            var stamp = Stamp.Utc(report.AsOf);
            document.PackageProperties.Creator = OutputCopy.Product;
            document.PackageProperties.Title = documentTitle;
            document.PackageProperties.Subject = report.CompanyName;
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

        return PackageNormalizer.Normalize(stream.ToArray(), Stamp.Utc(report.AsOf));
    }

    private static Header BuildHeader(string company, string documentTitle)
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
        var right = new Paragraph(new ParagraphProperties(
            new ParagraphStyleId { Val = "Normal" },
            new Justification { Val = JustificationValues.Right }));
        right.Append(Run(documentTitle, 18, "4B5A73", bold: false, italic: false));
        table.Append(new TableRow(
            new TableCell(new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = "4819" }), left),
            new TableCell(new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = "4819" }), right)));
        return new Header(table);
    }

    private static Footer BuildFooter(StudyReport report)
    {
        var footer = new Footer();
        footer.Append(Plain("Normal", OutputCopy.Disclaimer, 18, "4B5A73", bold: false));
        footer.Append(Plain("Normal", "Pack " + report.PackId + " " + report.PackVersion + " " + report.PackHash + " · as of " + report.AsOf, 18, "4B5A73", bold: false));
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

    internal static Run Run(string text, int halfPoints, string color, bool bold, bool italic)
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
        return new Run(properties, new Text(text ?? "") { Space = SpaceProcessingModeValues.Preserve });
    }

    private static Paragraph Plain(string styleId, string text, int halfPoints, string color, bool bold)
    {
        var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = styleId }));
        paragraph.Append(Run(text, halfPoints, color, bold, italic: false));
        return paragraph;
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

public sealed class DocxBody
{
    private readonly Body _body;
    private readonly Numbering _numbering;
    private int _nextNumber = 3;
    private int _nextBookmark;

    internal DocxBody(Body body, Numbering numbering)
    {
        _body = body;
        _numbering = numbering;
    }

    public void Title(string text)
    {
        var paragraph = new Paragraph(new ParagraphProperties(
            new ParagraphStyleId { Val = "Title" },
            new ParagraphBorders(new BottomBorder { Val = BorderValues.Single, Color = "6D28D9", Size = 16, Space = 1 })));
        paragraph.Append(DocxKit.Run(text, 40, "0B1236", bold: true, italic: false));
        _body.Append(paragraph);
    }

    public void H1(string text, bool pageBreak = false) => Heading("Heading1", text, 40, pageBreak, null);

    public void H2(string text, bool pageBreak = false, string? bookmark = null) => Heading("Heading2", text, 28, pageBreak, bookmark);

    public void H3(string text) => Heading("Heading3", text, 24, false, null);

    public void Paragraph(string text, bool bold = false)
    {
        if (string.IsNullOrEmpty(text))
            return;
        var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Normal" }));
        paragraph.Append(DocxKit.Run(text, 22, "0B1236", bold, italic: false));
        _body.Append(paragraph);
    }

    public void Bullet(string text)
    {
        var properties = new ParagraphProperties(
            new ParagraphStyleId { Val = "Normal" },
            new NumberingProperties(
                new NumberingLevelReference { Val = 0 },
                new NumberingId { Val = 1 }));
        var paragraph = new Paragraph(properties);
        paragraph.Append(DocxKit.Run(text, 22, "0B1236", bold: false, italic: false));
        _body.Append(paragraph);
    }

    public void Why(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        var borders = Borders();
        var table = new Table(
            new TableProperties(
                new TableWidth { Width = "9638", Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                borders),
            new TableGrid(new GridColumn { Width = "9638" }));
        var cellProperties = new TableCellProperties(
            new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = "9638" },
            new Shading { Val = ShadingPatternValues.Clear, Fill = "F0F2F8", Color = "auto" });
        var lead = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Normal" }));
        lead.Append(DocxKit.Run("Why this applies to you", 22, "0B1236", bold: true, italic: false));
        var detail = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Normal" }));
        detail.Append(DocxKit.Run(text.Trim(), 22, "0B1236", bold: false, italic: false));
        table.Append(new TableRow(new TableCell(cellProperties, lead, detail)));
        _body.Append(table);
    }

    public void Link(string anchor, string text)
    {
        var run = DocxKit.Run(text, 22, "6D28D9", bold: false, italic: false);
        run.RunProperties?.Append(new Underline { Val = UnderlineValues.Single });
        var link = new Hyperlink(run) { Anchor = anchor };
        _body.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Normal" }), link));
    }

    public void Markdown(string? markdown, bool bullets = false)
    {
        foreach (var block in MarkdownBlocks.Parse(markdown))
        {
            switch (block)
            {
                case MdParagraph paragraph:
                    _body.Append(SpanParagraph(paragraph.Spans, bullets ? 1 : null));
                    break;
                case MdList list:
                    var id = list.Ordered ? _nextNumber++ : 1;
                    if (list.Ordered)
                        _numbering.Append(new NumberingInstance(new AbstractNumId { Val = 2 }) { NumberID = id });
                    foreach (var item in list.Items)
                        _body.Append(SpanParagraph(item, id));
                    break;
            }
        }
    }

    public void Table(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var columns = headers.Count;
        if (columns == 0)
            return;

        const int total = 9638;
        var width = total / columns;
        var last = total - (width * (columns - 1));
        var grid = new TableGrid();
        for (var column = 0; column < columns; column++)
        {
            var size = column == columns - 1 ? last : width;
            grid.Append(new GridColumn { Width = size.ToString(CultureInfo.InvariantCulture) });
        }

        var table = new Table(
            new TableProperties(
                new TableWidth { Width = total.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                Borders()),
            grid);
        table.Append(Row(headers, width, last, header: true));
        foreach (var row in rows)
        {
            var cells = new string[columns];
            for (var column = 0; column < columns; column++)
                cells[column] = column < row.Count ? Flatten(row[column]) : "";
            table.Append(Row(cells, width, last, header: false));
        }

        _body.Append(table);
    }

    private void Heading(string styleId, string text, int halfPoints, bool pageBreak, string? bookmark)
    {
        var properties = new ParagraphProperties(new ParagraphStyleId { Val = styleId });
        if (pageBreak)
            properties.Append(new PageBreakBefore());
        var paragraph = new Paragraph(properties);
        string? bookmarkId = null;
        if (!string.IsNullOrEmpty(bookmark))
        {
            _nextBookmark++;
            bookmarkId = _nextBookmark.ToString(CultureInfo.InvariantCulture);
            paragraph.Append(new BookmarkStart { Id = bookmarkId, Name = bookmark });
        }

        paragraph.Append(DocxKit.Run(text, halfPoints, "0B1236", bold: true, italic: false));
        if (bookmarkId is not null)
            paragraph.Append(new BookmarkEnd { Id = bookmarkId });
        _body.Append(paragraph);
    }

    private static Paragraph SpanParagraph(IReadOnlyList<MdSpan> spans, int? numberingId)
    {
        var properties = new ParagraphProperties(new ParagraphStyleId { Val = "Normal" });
        if (numberingId is int id)
        {
            properties.Append(new NumberingProperties(
                new NumberingLevelReference { Val = 0 },
                new NumberingId { Val = id }));
        }

        var paragraph = new Paragraph(properties);
        AppendSpans(paragraph, spans, bold: false, italic: false);
        if (!paragraph.Elements<Run>().Any())
            paragraph.Append(DocxKit.Run("", 22, "0B1236", bold: false, italic: false));
        return paragraph;
    }

    private static void AppendSpans(Paragraph paragraph, IReadOnlyList<MdSpan> spans, bool bold, bool italic)
    {
        foreach (var span in spans)
        {
            switch (span)
            {
                case MdText text:
                    paragraph.Append(DocxKit.Run(text.Text, 22, "0B1236", bold, italic));
                    break;
                case MdEmphasis emphasis:
                    AppendSpans(paragraph, emphasis.Children, bold || emphasis.Bold, italic || emphasis.Italic);
                    break;
            }
        }
    }

    private static TableRow Row(IReadOnlyList<string> values, int width, int last, bool header)
    {
        var row = new TableRow();
        for (var column = 0; column < values.Count; column++)
        {
            var size = column == values.Count - 1 ? last : width;
            var properties = new TableCellProperties(
                new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = size.ToString(CultureInfo.InvariantCulture) });
            if (header)
                properties.Append(new Shading { Val = ShadingPatternValues.Clear, Fill = "F0F2F8", Color = "auto" });
            var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Normal" }));
            paragraph.Append(DocxKit.Run(values[column] ?? "", 22, "0B1236", header, italic: false));
            row.Append(new TableCell(properties, paragraph));
        }

        return row;
    }

    private static TableBorders Borders() => new(
        new TopBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
        new LeftBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
        new BottomBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
        new RightBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
        new InsideHorizontalBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 },
        new InsideVerticalBorder { Val = BorderValues.Single, Color = "DCE1EC", Size = 4, Space = 0 });

    private static string Flatten(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        return text.Replace("\r\n", " ", StringComparison.Ordinal).Replace('\n', ' ').Replace('\r', ' ');
    }
}
