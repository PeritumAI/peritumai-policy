using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Peritum.Policy.Core.Markdown;

/// <summary>
/// Clause text may contain paragraphs, '-' lists, '1.' lists, *italic*, and **bold**.
/// </summary>
public static class MarkdownSubset
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Build();

    public static IReadOnlyList<string> Validate(string? markdown)
    {
        if (string.IsNullOrEmpty(markdown))
            return [];

        var errors = new List<string>();
        var document = Markdig.Markdown.Parse(markdown, Pipeline);
        Visit(document, errors);
        return errors;
    }

    private static void Visit(MarkdownObject node, List<string> errors)
    {
        switch (node)
        {
            case MarkdownDocument:
            case ParagraphBlock:
            case ListItemBlock:
            case LiteralInline:
            case LineBreakInline:
            case HtmlEntityInline:
                break;
            case ListBlock list:
                if (list.IsOrdered)
                {
                    if (list.OrderedDelimiter != '.')
                        errors.Add("Ordered lists must use '1.'.");
                }
                else if (list.BulletType != '-')
                {
                    errors.Add("Unordered lists must use '-'.");
                }

                break;
            case EmphasisInline emphasis:
                if (emphasis.DelimiterChar != '*' || emphasis.DelimiterCount is < 1 or > 2)
                    errors.Add("Emphasis must be *italic* or **bold**.");
                break;
            case HeadingBlock:
                errors.Add("Headings are not allowed.");
                break;
            case QuoteBlock:
                errors.Add("Block quotes are not allowed.");
                break;
            case CodeBlock or FencedCodeBlock or CodeInline:
                errors.Add("Code is not allowed.");
                break;
            case LinkInline:
                errors.Add("Links and images are not allowed.");
                break;
            case HtmlBlock or HtmlInline:
                errors.Add("HTML is not allowed.");
                break;
            case ThematicBreakBlock:
                errors.Add("Thematic breaks are not allowed.");
                break;
            case AutolinkInline:
                errors.Add("Autolinks are not allowed.");
                break;
            case ContainerInline:
                break;
            default:
                errors.Add($"'{node.GetType().Name}' is not in the Markdown subset.");
                break;
        }

        if (node is ContainerBlock block)
        {
            foreach (var child in block)
                Visit(child, errors);
        }
        else if (node is LeafBlock leaf && leaf.Inline is not null)
        {
            Visit(leaf.Inline, errors);
        }

        if (node is ContainerInline inline)
        {
            foreach (var child in inline)
                Visit(child, errors);
        }
    }
}
