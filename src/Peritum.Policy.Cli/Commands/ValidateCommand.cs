using System.ComponentModel;
using Peritum.Policy.Content;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Peritum.Policy.Cli.Commands;

public sealed class ContentSettings : CommandSettings
{
    [CommandOption("--content <DIR>")]
    [Description("Content directory. Defaults to the content/ folder found from the working directory.")]
    public string? Content { get; set; }
}

public sealed class ValidateCommand : Command<ContentSettings>
{
    public override int Execute(CommandContext context, ContentSettings settings, CancellationToken cancellationToken)
    {
        var directory = ContentPaths.Resolve(settings.Content, Directory.GetCurrentDirectory());
        if (directory is null)
        {
            AnsiConsole.Write(new Text("content pack not found (no content/pack.yaml).\n"));
            return 1;
        }

        var writer = new StringWriter();
        var code = ContentRunner.Validate(directory, writer);
        AnsiConsole.Write(new Text(writer.ToString()));
        return code;
    }
}

public sealed class StatsCommand : Command<ContentSettings>
{
    public override int Execute(CommandContext context, ContentSettings settings, CancellationToken cancellationToken)
    {
        var directory = ContentPaths.Resolve(settings.Content, Directory.GetCurrentDirectory());
        if (directory is null)
        {
            AnsiConsole.Write(new Text("content pack not found (no content/pack.yaml).\n"));
            return 1;
        }

        var writer = new StringWriter();
        var code = ContentRunner.Stats(directory, writer);
        AnsiConsole.Write(new Text(writer.ToString()));
        return code;
    }
}
