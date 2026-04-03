using CodeAgentScrubber.Copilot;
using CodeAgentScrubber.Config;
using CodeAgentScrubber.Discovery;
using CodeAgentScrubber.Git;
using CodeAgentScrubber.Inventory;
using Spectre.Console;

namespace CodeAgentScrubber.App;

public sealed partial class AppLoop
{
    private readonly ToolDiscoveryService _toolDiscoveryService;
    private readonly GitContextService _gitContextService;
    private readonly AppSettingsService _settingsService;
    private readonly CopilotAdvisor _copilotAdvisor;
    private readonly CopilotConfigurationService _copilotConfigurationService;
    private readonly InventoryDiscoveryService _inventoryDiscoveryService;

    private IReadOnlyList<ToolScanResult> _latestScanResults = [];
    private GitContext? _latestGitContext;
    private IReadOnlyList<GitRepositoryInventory> _latestRepositoryInventories = [];
    private IReadOnlyList<CopilotModelOption> _latestCopilotModels = [];
    private InventoryScanResult? _latestInventoryScan;
    private AppSettings _settings = AppSettings.CreateDefault();

    public AppLoop()
    {
        var catalog = new ToolCatalog();
        _toolDiscoveryService = new ToolDiscoveryService(catalog);
        _gitContextService = new GitContextService();
        _settingsService = new AppSettingsService();
        _copilotAdvisor = new CopilotAdvisor();
        _copilotConfigurationService = new CopilotConfigurationService();
        _inventoryDiscoveryService = new InventoryDiscoveryService(_toolDiscoveryService);
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        _settings = await _settingsService.LoadAsync(cancellationToken);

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
                        "Settings",
                        "Inventory setup and config",
                        "Git repositories and worktrees",
                        "Scan known tools",
                        "Ask Copilot to summarize machine setup",
                        "Exit"
                    ]));

            switch (action)
            {
                case "Settings":
                    await RunSettingsMenuAsync(cancellationToken);
                    break;

                case "Inventory setup and config":
                    await RunInventoryMenuAsync(cancellationToken);
                    break;

                case "Git repositories and worktrees":
                    await RunGitInventoryMenuAsync(cancellationToken);
                    break;

                case "Scan known tools":
                    _latestScanResults = await AnsiConsole.Status()
                        .Spinner(Spinner.Known.Dots)
                        .StartAsync("Scanning known tooling locations...", _ => _toolDiscoveryService.ScanKnownToolsAsync(cancellationToken));

                    RenderScanResults(_latestScanResults);
                    break;

                case "Ask Copilot to summarize machine setup":
                    if (_latestScanResults.Count == 0)
                    {
                        _latestScanResults = await _toolDiscoveryService.ScanKnownToolsAsync(cancellationToken);
                    }

                    _latestGitContext ??= await _gitContextService.InspectAsync(cancellationToken);

                    var summary = await AnsiConsole.Status()
                        .Spinner(Spinner.Known.Moon)
                        .StartAsync("Asking Copilot for setup summary...", _ => _copilotAdvisor.SummarizeAsync(
                            _latestScanResults,
                            _latestGitContext,
                            _settings.Copilot.Model,
                            cancellationToken));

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
}
