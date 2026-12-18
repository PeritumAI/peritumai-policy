using System.Text;
using System.Text.Json.Nodes;
using Peritum.Policy.Core.Model;
using Peritum.Policy.Core.Text;
using Peritum.Policy.Render.Json;
using Scriban;
using Scriban.Runtime;

namespace Peritum.Policy.Render.Html;

public static class StudyHtml
{
    private static readonly Template Study = Parse("study.scriban");
    private static readonly Template Catalog = Parse("catalog.scriban");

    public static string Render(StudyReport report, string crosswalkJson)
    {
        var root = new ScriptObject();
        root.SetValue("report", ToScript(report), true);
        root.SetValue("crosswalk_json", crosswalkJson, true);
        root.SetValue("product", OutputCopy.Product, true);
        root.SetValue("tagline", OutputCopy.Tagline, true);
        root.SetValue("positioning", OutputCopy.Positioning, true);
        root.Import(typeof(HtmlFns), renamer: member => member.Name.ToLowerInvariant());
        return Render(Study, root);
    }

    public static string RenderCatalog(string packId, string packVersion, string packHash, IReadOnlyList<StudyReport> reports)
    {
        var entries = new JsonArray();
        foreach (var report in reports.OrderBy(item => item.CompanyId, StringComparer.Ordinal))
        {
            entries.Add(new JsonObject
            {
                ["id"] = report.CompanyId,
                ["name"] = report.CompanyName,
                ["fictional"] = report.Fictional,
                ["href"] = report.CompanyId + "/index.html",
                ["as_of"] = report.AsOf,
            });
        }

        var root = new ScriptObject();
        root.SetValue("product", OutputCopy.Product, true);
        root.SetValue("tagline", OutputCopy.Tagline, true);
        root.SetValue("disclaimer", OutputCopy.Disclaimer, true);
        root.SetValue("pack_id", packId, true);
        root.SetValue("pack_version", packVersion, true);
        root.SetValue("pack_hash", packHash, true);
        root.SetValue("companies", ToScript(entries), true);
        root.Import(typeof(HtmlFns), renamer: member => member.Name.ToLowerInvariant());
        return Render(Catalog, root);
    }

    public static string Asset(string name)
    {
        using var stream = typeof(StudyHtml).Assembly.GetManifestResourceStream(ResourceName(name))
            ?? throw new InvalidOperationException("Missing template '" + name + "'.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);
    }

    private static string Render(Template template, ScriptObject root)
    {
        var context = new TemplateContext
        {
            MemberRenamer = member => member.Name,
            StrictVariables = true,
            LoopLimit = 1_000_000,
            // The default cap is 1 MiB and was cutting the review checklist off mid-page.
            OutputLimit = 0,
        };
        context.PushGlobal(root);
        var html = template.Render(context);
        return html.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);
    }

    private static Template Parse(string name)
    {
        var template = Template.Parse(Asset(name), name);
        if (template.HasErrors)
            throw new InvalidOperationException(string.Join("\n", template.Messages.Select(message => message.ToString())));
        return template;
    }

    private static string ResourceName(string name) => "Peritum.Policy.Render.Html.Templates." + name;

    private static object? ToScript(object? value)
    {
        var json = value switch
        {
            JsonNode node => node.ToJsonString(),
            _ => StudyJson.Serialize(value),
        };
        return Convert(JsonNode.Parse(json));
    }

    private static object? Convert(JsonNode? node)
    {
        switch (node)
        {
            case null:
                return null;
            case JsonValue value:
                var element = value.GetValue<System.Text.Json.JsonElement>();
                return element.ValueKind switch
                {
                    System.Text.Json.JsonValueKind.Null => null,
                    System.Text.Json.JsonValueKind.True => true,
                    System.Text.Json.JsonValueKind.False => false,
                    System.Text.Json.JsonValueKind.Number when element.TryGetInt32(out var number) => number,
                    System.Text.Json.JsonValueKind.Number => element.GetDecimal(),
                    System.Text.Json.JsonValueKind.String => element.GetString(),
                    _ => element.ToString(),
                };
            case JsonArray array:
                var list = new ScriptArray();
                foreach (var item in array)
                    list.Add(Convert(item));
                return list;
            case JsonObject obj:
                var script = new ScriptObject();
                foreach (var pair in obj)
                    script.SetValue(pair.Key, Convert(pair.Value), true);
                return script;
            default:
                return null;
        }
    }
}
