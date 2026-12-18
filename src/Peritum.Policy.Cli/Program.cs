using Peritum.Policy.Cli.Commands;
using Spectre.Console.Cli;

var app = new CommandApp();
app.Configure(config =>
{
    config.SetApplicationName("peritum");
    config.AddCommand<ValidateCommand>("validate")
        .WithDescription("Check content integrity. Exits with code 1 when any error is found.");
    config.AddCommand<StatsCommand>("stats")
        .WithDescription("Count frameworks, statuses, mapping coverage, and verify flags.");
    config.AddCommand<RunCommand>("run")
        .WithDescription("Run one company and write the study report.");
    config.AddCommand<RunAllCommand>("run-all")
        .WithDescription("Run every company file and write an index.");
    config.AddCommand<ExplainCommand>("explain")
        .WithDescription("Print the decision trace for one system, requirement, clause, or risk.");
    config.AddCommand<ReviewQueueCommand>("review-queue")
        .WithDescription("List draft and verify items, oldest first, for the human reviewer.");
    config.AddCommand<CrosswalkCommand>("crosswalk")
        .WithDescription("Show a requirement, its controls, and the other frameworks that share them.");
    config.AddCommand<PackCommand>("pack")
        .WithDescription("Zip content/ into packs/<id>-<version>.zip and write the content hash.");
});

return app.Run(args);
