using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Peritum.Policy.Cli.Commands;

public sealed class RunSettings : CommandSettings
{
    [CommandArgument(0, "<company>")]
    [Description("Company YAML file.")]
    public string Company { get; set; } = "";

    [CommandOption("--as-of <DATE>")]
    [Description("Assessment date, YYYY-MM-DD. Defaults to the date in the company file.")]
    public string? AsOf { get; set; }

    [CommandOption("--out <DIR>")]
    [Description("Output directory. Defaults to out/.")]
    public string? Out { get; set; }

    [CommandOption("--formats <LIST>")]
    [Description("Comma-separated formats: html, docx, xlsx, json, md. Defaults to all.")]
    public string? Formats { get; set; }

    [CommandOption("--content <DIR>")]
    [Description("Content directory. Defaults to the content/ folder found from the company file.")]
    public string? Content { get; set; }

    [CommandOption("--edition <NAME>")]
    [Description("DOCX edition: study (default) includes clause ids, status, controls and sources. clean is the policy text, document-control table, header and footer.")]
    public string? Edition { get; set; }

    [CommandOption("--pack")]
    [Description("Write the printable AI policy pack. The default layout stays the specialist folder only.")]
    public bool Pack { get; set; }

    [CommandOption("--no-explanations")]
    [Description("Leave out why, source, and study details. With --pack, the pack is the clean edition.")]
    public bool NoExplanations { get; set; }
}

public sealed class RunAllSettings : CommandSettings
{
    [CommandArgument(0, "<companies>")]
    [Description("Folder of company YAML files.")]
    public string Companies { get; set; } = "";

    [CommandOption("--as-of <DATE>")]
    [Description("Assessment date, YYYY-MM-DD. Defaults to the date in each company file.")]
    public string? AsOf { get; set; }

    [CommandOption("--out <DIR>")]
    [Description("Output directory. Defaults to out/.")]
    public string? Out { get; set; }

    [CommandOption("--formats <LIST>")]
    [Description("Comma-separated formats: html, docx, xlsx, json, md. Defaults to all.")]
    public string? Formats { get; set; }

    [CommandOption("--content <DIR>")]
    [Description("Content directory. Defaults to the content/ folder found from the companies folder.")]
    public string? Content { get; set; }

    [CommandOption("--edition <NAME>")]
    [Description("DOCX edition: study (default) or clean.")]
    public string? Edition { get; set; }

    [CommandOption("--pack")]
    [Description("Write a printable AI policy pack for each company.")]
    public bool Pack { get; set; }

    [CommandOption("--no-explanations")]
    [Description("Leave out why, source, and study details.")]
    public bool NoExplanations { get; set; }
}

public sealed class RunCommand : Command<RunSettings>
{
    public override int Execute(CommandContext context, RunSettings settings, CancellationToken cancellationToken)
    {
        var writer = new StringWriter();
        var code = Cli.RunWorkflow.RunCompany(settings.Company, settings.Content, settings.AsOf, settings.Out ?? "out", settings.Formats, writer, settings.Edition, settings.Pack, !settings.NoExplanations);
        AnsiConsole.Write(new Text(writer.ToString()));
        return code;
    }
}

public sealed class RunAllCommand : Command<RunAllSettings>
{
    public override int Execute(CommandContext context, RunAllSettings settings, CancellationToken cancellationToken)
    {
        var writer = new StringWriter();
        var code = Cli.RunWorkflow.RunAll(settings.Companies, settings.Content, settings.AsOf, settings.Out ?? "out", settings.Formats, writer, settings.Edition, settings.Pack, !settings.NoExplanations);
        AnsiConsole.Write(new Text(writer.ToString()));
        return code;
    }
}
