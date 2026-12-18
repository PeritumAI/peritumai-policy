using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Peritum.Policy.Cli.Commands;

public sealed class ExplainSettings : CommandSettings
{
    [CommandArgument(0, "<company>")]
    [Description("Company YAML file.")]
    public string Company { get; set; } = "";

    [CommandArgument(1, "<subject>")]
    [Description("System id, requirement id, clause id, or risk id.")]
    public string Subject { get; set; } = "";

    [CommandOption("--as-of <DATE>")]
    [Description("Assessment date, YYYY-MM-DD. Defaults to the date in the company file.")]
    public string? AsOf { get; set; }

    [CommandOption("--content <DIR>")]
    [Description("Content directory. Defaults to the content/ folder found from the company file.")]
    public string? Content { get; set; }
}

public sealed class ReviewQueueSettings : CommandSettings
{
    [CommandOption("--framework <ID>")]
    [Description("Limit the queue to one framework id.")]
    public string? Framework { get; set; }

    [CommandOption("--content <DIR>")]
    [Description("Content directory. Defaults to the content/ folder found from the working directory.")]
    public string? Content { get; set; }
}

public sealed class CrosswalkSettings : CommandSettings
{
    [CommandArgument(0, "<requirement>")]
    [Description("Requirement id, such as euaia:art-9.")]
    public string Requirement { get; set; } = "";

    [CommandOption("--content <DIR>")]
    [Description("Content directory. Defaults to the content/ folder found from the working directory.")]
    public string? Content { get; set; }
}

public sealed class PackSettings : CommandSettings
{
    [CommandOption("--content <DIR>")]
    [Description("Content directory. Defaults to the content/ folder found from the working directory.")]
    public string? Content { get; set; }
}

public sealed class ExplainCommand : Command<ExplainSettings>
{
    public override int Execute(CommandContext context, ExplainSettings settings, CancellationToken cancellationToken)
    {
        var writer = new StringWriter();
        var code = ToolWorkflow.Explain(settings.Company, settings.Subject, settings.Content, settings.AsOf, writer);
        AnsiConsole.Write(new Text(writer.ToString()));
        return code;
    }
}

public sealed class ReviewQueueCommand : Command<ReviewQueueSettings>
{
    public override int Execute(CommandContext context, ReviewQueueSettings settings, CancellationToken cancellationToken)
    {
        var writer = new StringWriter();
        var code = ToolWorkflow.ReviewQueue(settings.Framework, settings.Content, writer);
        AnsiConsole.Write(new Text(writer.ToString()));
        return code;
    }
}

public sealed class CrosswalkCommand : Command<CrosswalkSettings>
{
    public override int Execute(CommandContext context, CrosswalkSettings settings, CancellationToken cancellationToken)
    {
        var writer = new StringWriter();
        var code = ToolWorkflow.Crosswalk(settings.Requirement, settings.Content, writer);
        AnsiConsole.Write(new Text(writer.ToString()));
        return code;
    }
}

public sealed class PackCommand : Command<PackSettings>
{
    public override int Execute(CommandContext context, PackSettings settings, CancellationToken cancellationToken)
    {
        var writer = new StringWriter();
        var code = ToolWorkflow.Pack(settings.Content, null, writer);
        AnsiConsole.Write(new Text(writer.ToString()));
        return code;
    }
}
