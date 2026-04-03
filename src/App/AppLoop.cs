using CodeAgentScrubber.Copilot;
using CodeAgentScrubber.Discovery;
using CodeAgentScrubber.Git;
using Spectre.Console;

namespace CodeAgentScrubber.App;

public sealed class AppLoop
{
    private readonly ToolDiscoveryService _toolDiscoveryService;
    private readonly GitContextService _gitContextService;
    private readonly CopilotAdvisor _copilotAdvisor;

    private IReadOnlyList<ToolScanResult> _latestScanResults = [];
    private GitContext? _latestGitContext;

    public AppLoop()
    {
        var catalog = new ToolCatalog();
        _toolDiscoveryService = new ToolDiscoveryService(catalog);
        _gitContextService = new GitContextService();
        _copilotAdvisor = new CopilotAdvisor();
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        AnsiConsole.MarkupLine("[bold green]Code Agent Scrubber[/]");
        AnsiConsole.MarkupLine("Cross-platform discovery for editor and agent tool locations.\n");

        var keepRunning = true;

        while (keepRunning)
        {
            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Choose an action")
                    .AddChoices(
                    [
                        "Scan known tools",
                        "Inspect git/worktree context",
                        "Ask Copilot to summarize machine setup",
                        "Exit"
                    ]));

            switch (action)
            {
                case "Scan known tools":
                    _latestScanResults = await AnsiConsole.Status()
                        .Spinner(Spinner.Known.Dots)
                        .StartAsync("Scanning known tooling locations...", _ => _toolDiscoveryService.ScanKnownToolsAsync(cancellationToken));

                    RenderScanResults(_latestScanResults);
                    break;

                case "Inspect git/worktree context":
                    _latestGitContext = await AnsiConsole.Status()
                        .Spinner(Spinner.Known.Star)
                        .StartAsync("Inspecting git context...", _ => _gitContextService.InspectAsync(cancellationToken));

                    RenderGitContext(_latestGitContext);
                    break;

                case "Ask Copilot to summarize machine setup":
                    if (_latestScanResults.Count == 0)
                    {
                        _latestScanResults = await _toolDiscoveryService.ScanKnownToolsAsync(cancellationToken);
                    }

                    _latestGitContext ??= await _gitContextService.InspectAsync(cancellationToken);

                    var summary = await AnsiConsole.Status()
                        .Spinner(Spinner.Known.Moon)
                        .StartAsync("Asking Copilot for setup summary...", _ => _copilotAdvisor.SummarizeAsync(_latestScanResults, _latestGitContext, cancellationToken));

                    AnsiConsole.Write(new Panel(new Text(summary))
                    {
                        Header = new PanelHeader("Copilot Summary")
                    });
                    break;

                case "Exit":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }
    }

    private static void RenderScanResults(IReadOnlyList<ToolScanResult> scanResults)
    {
        var table = new Table().Border(TableBorder.Rounded).Title("Known Tool Discovery");
        table.AddColumn("Tool");
        table.AddColumn("Kind");
        table.AddColumn("Status");
        table.AddColumn("Path");

        foreach (var result in scanResults)
        {
            var foundLocations = result.Locations.Where(location => location.Exists).ToList();
            if (foundLocations.Count == 0)
            {
                table.AddRow(result.Tool.Name, "-", "[red]Not found[/]", "No known path or executable detected");
                continue;
            }

            foreach (var location in foundLocations)
            {
                table.AddRow(
                    result.Tool.Name,
                    location.Kind.ToString(),
                    "[green]Found[/]",
                    location.Path.EscapeMarkup());
            }
        }

        AnsiConsole.Write(table);
    }

    private static void RenderGitContext(GitContext context)
    {
        var table = new Table().Border(TableBorder.Rounded).Title("Git Context");
        table.AddColumn("Property");
        table.AddColumn("Value");

        table.AddRow("Git available", context.GitAvailable ? "Yes" : "No");
        table.AddRow("Inside worktree", context.InsideWorkTree ? "Yes" : "No");
        table.AddRow("Repository root", (context.RepositoryRoot ?? "(none)").EscapeMarkup());

        var worktrees = context.WorktreePaths.Count == 0
            ? "(none)"
            : string.Join(Environment.NewLine, context.WorktreePaths).EscapeMarkup();

        table.AddRow("Worktrees", worktrees);

        if (!string.IsNullOrWhiteSpace(context.ErrorMessage))
        {
            table.AddRow("Note", context.ErrorMessage.EscapeMarkup());
        }

        AnsiConsole.Write(table);
    }
}
