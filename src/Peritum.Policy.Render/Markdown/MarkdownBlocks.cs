using System.Net;
using System.Text;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Peritum.Policy.Render.Markdown;

public abstract record MdBlock;

public sealed record MdParagraph(IReadOnlyList<MdSpan> Spans) : MdBlock;

public sealed record MdList(bool Ordered, IReadOnlyList<IReadOnlyList<MdSpan>> Items) : MdBlock;

public abstract record MdSpan;

public sealed record MdText(string Text) : MdSpan;

public sealed record MdEmphasis(bool Bold, bool Italic, IReadOnlyList<MdSpan> Children) : MdSpan;

public static class MarkdownBlocks
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Build();

    public static IReadOnlyList<MdBlock> Parse(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return [];

        var document = Markdig.Markdown.Parse(markdown, Pipeline);
        var blocks = new List<MdBlock>();
        foreach (var block in document)
            AddBlock(block, blocks);
        return blocks;
    }

    public static string ToHtml(string? markdown)
    {
        var blocks = Parse(markdown);
        if (blocks.Count == 0)
            return "";

        var builder = new StringBuilder();
        foreach (var block in blocks)
        {
            switch (block)
            {
                case MdParagraph paragraph:
                    builder.Append("<p>");
                    AppendHtml(paragraph.Spans, builder);
                    builder.Append("</p>");
                    break;
                case MdList list:
                    builder.Append(list.Ordered ? "<ol>" : "<ul>");
                    foreach (var item in list.Items)
                    {
                        builder.Append("<li>");
                        AppendHtml(item, builder);
                        builder.Append("</li>");
                    }

                    builder.Append(list.Ordered ? "</ol>" : "</ul>");
                    break;
            }
        }

        return builder.ToString();
    }

    private static void AddBlock(Block block, List<MdBlock> blocks)
    {
        switch (block)
        {
            case ParagraphBlock paragraph:
                blocks.Add(new MdParagraph(Spans(paragraph.Inline)));
                break;
            case ListBlock list:
                var items = new List<IReadOnlyList<MdSpan>>();
                foreach (var item in list)
                {
                    if (item is not ListItemBlock listItem)
                        continue;
                    var spans = new List<MdSpan>();
                    foreach (var child in listItem)
                    {
                        if (child is ParagraphBlock paragraph)
                            spans.AddRange(Spans(paragraph.Inline));
                        else if (child is ListBlock nested)
                            AddBlock(nested, blocks);
                    }

                    if (spans.Count > 0)
                        items.Add(spans);
                }

                if (items.Count > 0)
                    blocks.Add(new MdList(list.IsOrdered, items));
                break;
        }
    }

    private static List<MdSpan> Spans(ContainerInline? inline)
    {
        var spans = new List<MdSpan>();
        if (inline is null)
            return spans;
        foreach (var child in inline)
            AddSpan(child, spans);
        return spans;
    }

    private static void AddSpan(Inline inline, List<MdSpan> spans)
    {
        switch (inline)
        {
            case LiteralInline literal:
                spans.Add(new MdText(literal.Content.ToString()));
                break;
            case LineBreakInline:
                spans.Add(new MdText(" "));
                break;
            case HtmlEntityInline entity:
                spans.Add(new MdText(entity.Transcoded.ToString()));
                break;
            case EmphasisInline emphasis:
                var children = new List<MdSpan>();
                foreach (var child in emphasis)
                    AddSpan(child, children);
                var bold = emphasis.DelimiterCount >= 2;
                var italic = emphasis.DelimiterCount == 1 || emphasis.DelimiterCount > 2;
                if (emphasis.DelimiterCount == 2)
                    italic = false;
                spans.Add(new MdEmphasis(bold, italic, children));
                break;
            case ContainerInline container:
                foreach (var child in container)
                    AddSpan(child, spans);
                break;
        }
    }

    private static void AppendHtml(IReadOnlyList<MdSpan> spans, StringBuilder builder)
    {
        foreach (var span in spans)
        {
            switch (span)
            {
                case MdText text:
                    builder.Append(WebUtility.HtmlEncode(text.Text));
                    break;
                case MdEmphasis emphasis:
                    if (emphasis.Bold)
                        builder.Append("<strong>");
                    if (emphasis.Italic)
                        builder.Append("<em>");
                    AppendHtml(emphasis.Children, builder);
                    if (emphasis.Italic)
                        builder.Append("</em>");
                    if (emphasis.Bold)
                        builder.Append("</strong>");
                    break;
            }
        }
    }
}
