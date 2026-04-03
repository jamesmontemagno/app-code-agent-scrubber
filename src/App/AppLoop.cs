using CodeAgentScrubber.Copilot;
using CodeAgentScrubber.Config;
using CodeAgentScrubber.Discovery;
using CodeAgentScrubber.Git;
using Spectre.Console;

namespace CodeAgentScrubber.App;

public sealed class AppLoop
{
    private readonly ToolDiscoveryService _toolDiscoveryService;
    private readonly GitContextService _gitContextService;
    private readonly AppSettingsService _settingsService;
    private readonly CopilotAdvisor _copilotAdvisor;
    private readonly CopilotConfigurationService _copilotConfigurationService;

    private IReadOnlyList<ToolScanResult> _latestScanResults = [];
    private GitContext? _latestGitContext;
    private IReadOnlyList<GitRepositoryInventory> _latestRepositoryInventories = [];
    private IReadOnlyList<CopilotModelOption> _latestCopilotModels = [];
    private AppSettings _settings = AppSettings.CreateDefault();

    public AppLoop()
    {
        var catalog = new ToolCatalog();
        _toolDiscoveryService = new ToolDiscoveryService(catalog);
        _gitContextService = new GitContextService();
        _settingsService = new AppSettingsService();
        _copilotAdvisor = new CopilotAdvisor();
        _copilotConfigurationService = new CopilotConfigurationService();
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

    private async Task RunGitInventoryMenuAsync(CancellationToken cancellationToken)
    {
        var keepRunning = true;
        while (keepRunning)
        {
            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Git repository and worktree actions")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "Browse repositories",
                        "Inspect current directory git context",
                        "Ask Copilot for cleanup guidance (all repos)",
                        "Back"
                    ]));

            switch (action)
            {
                case "Browse repositories":
                    await BrowseRepositoriesAsync(cancellationToken);
                    break;

                case "Inspect current directory git context":
                    _latestGitContext = await AnsiConsole.Status()
                        .Spinner(Spinner.Known.Star)
                        .StartAsync("Inspecting git context...", _ => _gitContextService.InspectAsync(cancellationToken));

                    RenderGitContext(_latestGitContext);

                    if (_latestGitContext.InsideWorkTree && !string.IsNullOrWhiteSpace(_latestGitContext.RepositoryRoot))
                    {
                        var followUpAction = AnsiConsole.Prompt(
                            new SelectionPrompt<string>()
                                .Title("Current repository actions")
                                .AddCancelResult("Back")
                                .AddChoices(
                                [
                                    "Manage this repository",
                                    "Back"
                                ]));

                        if (followUpAction == "Manage this repository")
                        {
                            var currentRepository = await _gitContextService.GetRepositoryInventoryAsync(_latestGitContext.RepositoryRoot, cancellationToken);
                            if (currentRepository is null)
                            {
                                AnsiConsole.MarkupLine("[yellow]Unable to load current repository details.[/]");
                                break;
                            }

                            await ShowRepositoryDetailsMenuAsync(currentRepository, cancellationToken);
                            await RefreshRepositoryInventoriesAsync(cancellationToken);
                        }
                    }
                    break;

                case "Ask Copilot for cleanup guidance (all repos)":
                    if (_latestRepositoryInventories.Count == 0)
                    {
                        _latestRepositoryInventories = await _gitContextService.DiscoverRepositoryInventoriesAsync(_settings.CodeRoots, _settings.MaxScanDepth, cancellationToken);
                    }

                    await RunCopilotCleanupFlowAsync(_latestRepositoryInventories, "Copilot Cleanup Guidance", cancellationToken);
                    break;

                case "Back":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }
    }

    private async Task RunSettingsMenuAsync(CancellationToken cancellationToken)
    {
        var keepRunning = true;
        while (keepRunning)
        {
            AnsiConsole.MarkupLine($"[grey]Settings file:[/] {_settingsService.GetSettingsFilePath().EscapeMarkup()}");

            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Manage settings")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "Repository settings",
                        "Copilot settings",
                        "Back"
                    ]));

            switch (action)
            {
                case "Repository settings":
                    await RunRepositorySettingsMenuAsync(cancellationToken);
                    break;

                case "Copilot settings":
                    await RunCopilotSettingsMenuAsync(cancellationToken);
                    break;

                case "Back":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }
    }

    private async Task RunRepositorySettingsMenuAsync(CancellationToken cancellationToken)
    {
        var keepRunning = true;
        while (keepRunning)
        {
            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Manage repository settings")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "View configured roots",
                        "Add root by path",
                        "Add root using explorer",
                        "Remove root",
                        "Set scan depth",
                        "Set linked worktree cleanup days",
                        "Set repository cleanup days",
                        "Edit cleanup context note",
                        "Reset to defaults",
                        "Back"
                    ]));

            switch (action)
            {
                case "View configured roots":
                    RenderConfiguredRoots(_settings);
                    break;

                case "Add root by path":
                    await AddRootByPathAsync(cancellationToken);
                    break;

                case "Add root using explorer":
                    await AddRootUsingExplorerAsync(cancellationToken);
                    break;

                case "Remove root":
                    await RemoveRootAsync(cancellationToken);
                    break;

                case "Set scan depth":
                    await SetScanDepthAsync(cancellationToken);
                    break;

                case "Set linked worktree cleanup days":
                    await SetLinkedWorktreeCleanupDaysAsync(cancellationToken);
                    break;

                case "Set repository cleanup days":
                    await SetRepositoryCleanupDaysAsync(cancellationToken);
                    break;

                case "Edit cleanup context note":
                    await SetCleanupNoteAsync(cancellationToken);
                    break;

                case "Reset to defaults":
                    _settings = await _settingsService.ResetToDefaultsAsync(cancellationToken);
                    AnsiConsole.MarkupLine("[green]Reset settings to defaults.[/]");
                    break;

                case "Back":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }
    }

    private async Task RunCopilotSettingsMenuAsync(CancellationToken cancellationToken)
    {
        var keepRunning = true;
        while (keepRunning)
        {
            AnsiConsole.MarkupLine($"[grey]Selected model:[/] {_settings.Copilot.Model.EscapeMarkup()}");

            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Manage Copilot settings")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "View Copilot setup status",
                        "Refresh available models",
                        "Select model",
                        "Back"
                    ]));

            switch (action)
            {
                case "View Copilot setup status":
                    await ShowCopilotSetupStatusAsync(cancellationToken);
                    break;

                case "Refresh available models":
                    await RefreshCopilotModelsAsync(cancellationToken);
                    break;

                case "Select model":
                    await SelectCopilotModelAsync(cancellationToken);
                    break;

                case "Back":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }
    }

    private async Task ShowCopilotSetupStatusAsync(CancellationToken cancellationToken)
    {
        var status = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Checking Copilot CLI and authentication...", _ => _copilotConfigurationService.GetSetupStatusAsync(cancellationToken));

        var table = new Table().Border(TableBorder.Rounded).Title("Copilot Setup Status");
        table.AddColumn("Property");
        table.AddColumn("Value");

        table.AddRow("CLI reachable", status.CliReachable ? "Yes" : "No");
        table.AddRow("Authenticated", status.IsAuthenticated ? "Yes" : "No");
        table.AddRow("Selected model", _settings.Copilot.Model.EscapeMarkup());
        table.AddRow("CLI version", (status.CliVersion ?? "(unknown)").EscapeMarkup());
        table.AddRow("Protocol", (status.ProtocolVersion ?? "(unknown)").EscapeMarkup());
        table.AddRow("Auth type", (status.AuthType ?? "(unknown)").EscapeMarkup());
        table.AddRow("Login", (status.Login ?? "(unknown)").EscapeMarkup());
        table.AddRow("Host", (status.Host ?? "(unknown)").EscapeMarkup());
        table.AddRow("Status message", (status.StatusMessage ?? "(none)").EscapeMarkup());

        if (!string.IsNullOrWhiteSpace(status.Error))
        {
            table.AddRow("Error", status.Error.EscapeMarkup());
        }

        AnsiConsole.Write(table);

        if (status.SetupGuidance.Count > 0)
        {
            AnsiConsole.MarkupLine("[bold]Setup guidance:[/]");
            foreach (var guidance in status.SetupGuidance)
            {
                AnsiConsole.MarkupLine($"[grey]-[/] {guidance.EscapeMarkup()}");
            }
        }
    }

    private async Task RefreshCopilotModelsAsync(CancellationToken cancellationToken)
    {
        var modelsResult = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Refreshing Copilot model catalog...", _ => _copilotConfigurationService.DiscoverModelsAsync(cancellationToken));

        _latestCopilotModels = modelsResult.Models;

        if (!string.IsNullOrWhiteSpace(modelsResult.Error))
        {
            AnsiConsole.MarkupLine($"[yellow]Unable to refresh models:[/] {modelsResult.Error.EscapeMarkup()}");
        }

        if (_latestCopilotModels.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No models were discovered.[/]");
        }
        else
        {
            RenderCopilotModels(_latestCopilotModels);
            AnsiConsole.MarkupLine($"[green]Loaded {_latestCopilotModels.Count} model(s).[/]");
        }

        if (modelsResult.SetupGuidance.Count > 0)
        {
            AnsiConsole.MarkupLine("[bold]Setup guidance:[/]");
            foreach (var guidance in modelsResult.SetupGuidance)
            {
                AnsiConsole.MarkupLine($"[grey]-[/] {guidance.EscapeMarkup()}");
            }
        }
    }

    private async Task SelectCopilotModelAsync(CancellationToken cancellationToken)
    {
        if (_latestCopilotModels.Count == 0)
        {
            await RefreshCopilotModelsAsync(cancellationToken);
            if (_latestCopilotModels.Count == 0)
            {
                return;
            }
        }

        var choices = _latestCopilotModels
            .OrderByDescending(model => string.Equals(model.Id, _settings.Copilot.Model, StringComparison.OrdinalIgnoreCase))
            .ThenBy(model => model.Name, StringComparer.OrdinalIgnoreCase)
            .Select(model => BuildCopilotModelChoiceLabel(model, _settings.Copilot.Model))
            .ToList();

        var selected = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select default Copilot model")
                .AddCancelResult("Back")
                .AddChoices(choices.Append("Back").ToList()));

        if (selected == "Back")
        {
            return;
        }

        var modelId = selected.Split(" | ", 2, StringSplitOptions.None)[0];
        _settings = _settings with
        {
            Copilot = _settings.Copilot with { Model = modelId }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine($"[green]Updated Copilot model to:[/] {modelId.EscapeMarkup()}");
    }

    private static void RenderCopilotModels(IReadOnlyList<CopilotModelOption> models)
    {
        var table = new Table().Border(TableBorder.Rounded).Title("Available Copilot Models");
        table.AddColumn("Id");
        table.AddColumn("Name");
        table.AddColumn("Reasoning effort");

        foreach (var model in models)
        {
            table.AddRow(
                model.Id.EscapeMarkup(),
                model.Name.EscapeMarkup(),
                model.SupportsReasoningEffort ? "Yes" : "No");
        }

        AnsiConsole.Write(table);
    }

    private static string BuildCopilotModelChoiceLabel(CopilotModelOption model, string selectedModel)
    {
        var selectedSuffix = string.Equals(model.Id, selectedModel, StringComparison.OrdinalIgnoreCase)
            ? " [selected]"
            : string.Empty;

        var reasoningSuffix = model.SupportsReasoningEffort ? " (reasoning)" : string.Empty;
        return $"{model.Id} | {model.Name}{reasoningSuffix}{selectedSuffix}";
    }

    private async Task AddRootByPathAsync(CancellationToken cancellationToken)
    {
        var entered = AnsiConsole.Ask<string>("Enter folder path to scan for repositories:").Trim();
        if (string.IsNullOrWhiteSpace(entered))
        {
            AnsiConsole.MarkupLine("[yellow]No path entered.[/]");
            return;
        }

        var fullPath = Path.GetFullPath(entered);
        if (!Directory.Exists(fullPath))
        {
            AnsiConsole.MarkupLine("[red]Directory does not exist.[/]");
            return;
        }

        var roots = _settings.CodeRoots
            .Append(fullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _settings = _settings with { CodeRoots = roots };
        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Added repository root.[/]");
    }

    private async Task AddRootUsingExplorerAsync(CancellationToken cancellationToken)
    {
        var startPath = _settings.CodeRoots.FirstOrDefault(Directory.Exists)
            ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var selected = BrowseDirectory(startPath);
        if (selected is null)
        {
            return;
        }

        var roots = _settings.CodeRoots
            .Append(selected)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _settings = _settings with { CodeRoots = roots };
        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Added repository root from explorer.[/]");
    }

    private async Task RemoveRootAsync(CancellationToken cancellationToken)
    {
        if (_settings.CodeRoots.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No roots configured.[/]");
            return;
        }

        var selected = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select root to remove")
                .AddCancelResult("Back")
                .AddChoices(_settings.CodeRoots.Append("Back").ToList()));

        if (selected == "Back")
        {
            return;
        }

        var roots = _settings.CodeRoots
            .Where(path => !string.Equals(path, selected, StringComparison.OrdinalIgnoreCase))
            .ToList();

        _settings = _settings with { CodeRoots = roots };
        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Removed repository root.[/]");
    }

    private async Task SetScanDepthAsync(CancellationToken cancellationToken)
    {
        var depth = AnsiConsole.Prompt(
            new TextPrompt<int>("Set max directory depth for repository scanning")
                .DefaultValue(_settings.MaxScanDepth)
                .Validate(value => value is >= 1 and <= 16
                    ? ValidationResult.Success()
                    : ValidationResult.Error("Depth must be between 1 and 16.")));

        _settings = _settings with { MaxScanDepth = depth };
        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Updated scan depth.[/]");
    }

    private async Task SetCleanupNoteAsync(CancellationToken cancellationToken)
    {
        var existing = _settings.CleanupContextNote ?? string.Empty;
        var note = AnsiConsole.Prompt(new TextPrompt<string>("Cleanup context note (optional)").DefaultValue(existing));

        _settings = _settings with { CleanupContextNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim() };
        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Updated cleanup context note.[/]");
    }

    private async Task SetLinkedWorktreeCleanupDaysAsync(CancellationToken cancellationToken)
    {
        var days = AnsiConsole.Prompt(
            new TextPrompt<int>("Set linked worktree cleanup threshold in days")
                .DefaultValue(_settings.LinkedWorktreeCleanupDays)
                .Validate(value => value is >= 1 and <= 3650
                    ? ValidationResult.Success()
                    : ValidationResult.Error("Days must be between 1 and 3650.")));

        _settings = _settings with { LinkedWorktreeCleanupDays = days };
        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Updated linked worktree cleanup threshold.[/]");
    }

    private async Task SetRepositoryCleanupDaysAsync(CancellationToken cancellationToken)
    {
        var days = AnsiConsole.Prompt(
            new TextPrompt<int>("Set repository cleanup threshold in days")
                .DefaultValue(_settings.RepositoryCleanupDays)
                .Validate(value => value is >= 1 and <= 3650
                    ? ValidationResult.Success()
                    : ValidationResult.Error("Days must be between 1 and 3650.")));

        _settings = _settings with { RepositoryCleanupDays = days };
        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Updated repository cleanup threshold.[/]");
    }

    private async Task RemoveWorktreeAsync(CancellationToken cancellationToken)
    {
        if (_latestRepositoryInventories.Count == 0)
        {
            _latestRepositoryInventories = await _gitContextService.DiscoverRepositoryInventoriesAsync(_settings.CodeRoots, _settings.MaxScanDepth, cancellationToken);
        }

        var candidates = _latestRepositoryInventories
            .SelectMany(repository => repository.Worktrees
                .Where(worktree => worktree.IsLinkedWorktree)
                .Select(worktree => new WorktreeSelection(repository.RepositoryRoot, worktree)))
            .ToList();

        if (candidates.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No removable linked worktrees found.[/]");
            return;
        }

        var candidateMap = candidates.ToDictionary(
            item => $"{item.Worktree.Path} ({item.Worktree.Branch ?? "detached"})",
            item => item,
            StringComparer.OrdinalIgnoreCase);

        var selectedLabel = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select worktree to remove")
                .AddCancelResult("Back")
                .AddChoices(candidateMap.Keys.OrderBy(value => value, StringComparer.OrdinalIgnoreCase).Append("Back").ToList()));

        if (selectedLabel == "Back")
        {
            return;
        }

        if (!candidateMap.TryGetValue(selectedLabel, out var selected))
        {
            return;
        }

        var force = AnsiConsole.Confirm("Force remove if worktree is dirty?", false);
        if (!AnsiConsole.Confirm($"Remove worktree at '{selected.Worktree.Path}'?", false))
        {
            return;
        }

        var result = await _gitContextService.RemoveWorktreeAsync(selected.RepositoryRoot, selected.Worktree.Path, force, cancellationToken);
        RenderOperationResult("Worktree Remove", result);

        _latestRepositoryInventories = await _gitContextService.DiscoverRepositoryInventoriesAsync(_settings.CodeRoots, _settings.MaxScanDepth, cancellationToken);
    }

    private async Task RemoveWorktreeForRepositoryAsync(GitRepositoryInventory repository, CancellationToken cancellationToken)
    {
        var candidates = repository.Worktrees
            .Where(worktree => worktree.IsLinkedWorktree)
            .Select(worktree => new WorktreeSelection(repository.RepositoryRoot, worktree))
            .ToList();

        if (candidates.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No removable linked worktrees found for this repository.[/]");
            return;
        }

        var candidateMap = candidates.ToDictionary(
            item => $"{item.Worktree.Path} ({item.Worktree.Branch ?? "detached"})",
            item => item,
            StringComparer.OrdinalIgnoreCase);

        var selectedLabel = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select worktree to remove")
                .AddCancelResult("Back")
                .AddChoices(candidateMap.Keys.OrderBy(value => value, StringComparer.OrdinalIgnoreCase).Append("Back").ToList()));

        if (selectedLabel == "Back")
        {
            return;
        }

        if (!candidateMap.TryGetValue(selectedLabel, out var selected))
        {
            return;
        }

        var force = AnsiConsole.Confirm("Force remove if worktree is dirty?", false);
        if (!AnsiConsole.Confirm($"Remove worktree at '{selected.Worktree.Path}'?", false))
        {
            return;
        }

        var result = await _gitContextService.RemoveWorktreeAsync(selected.RepositoryRoot, selected.Worktree.Path, force, cancellationToken);
        RenderOperationResult("Worktree Remove", result);

        _latestRepositoryInventories = await _gitContextService.DiscoverRepositoryInventoriesAsync(_settings.CodeRoots, _settings.MaxScanDepth, cancellationToken);
    }

    private async Task PruneWorktreesAsync(CancellationToken cancellationToken)
    {
        if (_latestRepositoryInventories.Count == 0)
        {
            _latestRepositoryInventories = await _gitContextService.DiscoverRepositoryInventoriesAsync(_settings.CodeRoots, _settings.MaxScanDepth, cancellationToken);
        }

        if (_latestRepositoryInventories.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No repositories found.[/]");
            return;
        }

        var selectedRepository = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select repository to prune")
                .AddCancelResult("Back")
                .AddChoices(_latestRepositoryInventories.Select(repository => repository.RepositoryRoot).Append("Back").ToList()));

        if (selectedRepository == "Back")
        {
            return;
        }

        if (!AnsiConsole.Confirm($"Run 'git worktree prune' in '{selectedRepository}'?", false))
        {
            return;
        }

        var result = await _gitContextService.PruneWorktreesAsync(selectedRepository, cancellationToken);
        RenderOperationResult("Worktree Prune", result);

        _latestRepositoryInventories = await _gitContextService.DiscoverRepositoryInventoriesAsync(_settings.CodeRoots, _settings.MaxScanDepth, cancellationToken);
    }

    private async Task PruneWorktreesForRepositoryAsync(GitRepositoryInventory repository, CancellationToken cancellationToken)
    {
        if (!AnsiConsole.Confirm($"Run 'git worktree prune' in '{repository.RepositoryRoot}'?", false))
        {
            return;
        }

        var result = await _gitContextService.PruneWorktreesAsync(repository.RepositoryRoot, cancellationToken);
        RenderOperationResult("Worktree Prune", result);

        _latestRepositoryInventories = await _gitContextService.DiscoverRepositoryInventoriesAsync(_settings.CodeRoots, _settings.MaxScanDepth, cancellationToken);
    }

    private async Task BrowseRepositoriesAsync(CancellationToken cancellationToken)
    {
        await RefreshRepositoryInventoriesAsync(cancellationToken);

        if (_latestRepositoryInventories.Count == 0)
        {
            RenderRepositoryInventories(_latestRepositoryInventories);
            return;
        }

        var keepRunning = true;
        while (keepRunning)
        {
            AnsiConsole.Clear();
            AnsiConsole.MarkupLine("[bold]Repository Browser[/]");
            RenderRepositoryInventories(_latestRepositoryInventories);

            var choices = OrderRepositoriesForDisplay(_latestRepositoryInventories)
                .Select(repository => new RepositorySelection(repository))
                .ToList();

            var selected = AnsiConsole.Prompt(
                new SelectionPrompt<RepositorySelection>()
                    .Title("Select a repository to view details")
                    .UseConverter(item => item.DisplayLabel)
                    .AddCancelResult(RepositorySelection.Back)
                    .AddChoices(choices.Append(RepositorySelection.Back).ToList()));

            if (selected.IsBack)
            {
                keepRunning = false;
                continue;
            }

            await ShowRepositoryDetailsMenuAsync(selected.Repository!, cancellationToken);
            await RefreshRepositoryInventoriesAsync(cancellationToken);
        }
    }

    private async Task ShowRepositoryDetailsMenuAsync(GitRepositoryInventory repository, CancellationToken cancellationToken)
    {
        var keepRunning = true;
        while (keepRunning)
        {
            RenderRepositoryDetails(repository);

            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title($"Repository actions: {repository.RepositoryRoot}")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "Ask Copilot cleanup guidance (this repo)",
                        "Remove a linked worktree",
                        "Prune stale worktrees",
                        "Back"
                    ]));

            switch (action)
            {
                case "Ask Copilot cleanup guidance (this repo)":
                    await RunCopilotCleanupFlowAsync([repository], "Copilot Cleanup Guidance", cancellationToken);

                    repository = _latestRepositoryInventories.FirstOrDefault(item => string.Equals(item.RepositoryRoot, repository.RepositoryRoot, StringComparison.OrdinalIgnoreCase))
                        ?? repository;
                    break;

                case "Remove a linked worktree":
                    await RemoveWorktreeForRepositoryAsync(repository, cancellationToken);
                    repository = _latestRepositoryInventories.FirstOrDefault(item => string.Equals(item.RepositoryRoot, repository.RepositoryRoot, StringComparison.OrdinalIgnoreCase))
                        ?? repository;
                    break;

                case "Prune stale worktrees":
                    await PruneWorktreesForRepositoryAsync(repository, cancellationToken);
                    repository = _latestRepositoryInventories.FirstOrDefault(item => string.Equals(item.RepositoryRoot, repository.RepositoryRoot, StringComparison.OrdinalIgnoreCase))
                        ?? repository;
                    break;

                case "Back":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }
    }

    private async Task RefreshRepositoryInventoriesAsync(CancellationToken cancellationToken)
    {
        _latestRepositoryInventories = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots12)
            .StartAsync("Scanning configured roots for repositories...", _ => _gitContextService.DiscoverRepositoryInventoriesAsync(_settings.CodeRoots, _settings.MaxScanDepth, cancellationToken));
    }

    private async Task RunCopilotCleanupFlowAsync(
        IReadOnlyList<GitRepositoryInventory> repositoryInventories,
        string panelTitle,
        CancellationToken cancellationToken)
    {
        var analysis = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Asking Copilot for full cleanup analysis...", _ => _copilotAdvisor.AnalyzeCleanupAsync(
                repositoryInventories,
                _settings.CleanupContextNote,
                _settings.LinkedWorktreeCleanupDays,
                _settings.RepositoryCleanupDays,
                _settings.Copilot.Model,
                cancellationToken));

        AnsiConsole.Write(new Panel(new Text(analysis))
        {
            Header = new PanelHeader("Copilot Full Analysis")
        });

        var plan = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Aesthetic)
            .StartAsync("Asking Copilot for executable cleanup checklist...", _ => _copilotAdvisor.RecommendCleanupActionsAsync(
                repositoryInventories,
                _settings.CleanupContextNote,
                _settings.LinkedWorktreeCleanupDays,
                _settings.RepositoryCleanupDays,
                _settings.Copilot.Model,
                cancellationToken));

        AnsiConsole.Write(new Panel(new Text(plan.Summary))
        {
            Header = new PanelHeader(panelTitle)
        });

        if (plan.Actions.Count == 0)
        {
            AnsiConsole.MarkupLine("[grey]No executable cleanup actions were proposed.[/]");
            return;
        }

        var reviewChoice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title($"Copilot proposed {plan.Actions.Count} recommendation(s)")
                .AddCancelResult("Back")
                .AddChoices(
                [
                    "Review and apply recommendations",
                    "Skip recommendations",
                    "Back"
                ]));

        if (!string.Equals(reviewChoice, "Review and apply recommendations", StringComparison.Ordinal))
        {
            return;
        }

        var executedCount = 0;
        var skippedCount = 0;

        for (var index = 0; index < plan.Actions.Count; index++)
        {
            var action = plan.Actions[index];

            AnsiConsole.Write(new Panel(new Text(BuildRecommendationDetails(action, index + 1, plan.Actions.Count)))
            {
                Header = new PanelHeader("Recommendation Review")
            });

            var decision = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Choose how to proceed")
                    .AddCancelResult("Stop review")
                    .AddChoices(
                    [
                        "Apply this recommendation",
                        "Skip this recommendation",
                        "Apply all remaining recommendations",
                        "Stop review"
                    ]));

            if (string.Equals(decision, "Stop review", StringComparison.Ordinal))
            {
                break;
            }

            if (string.Equals(decision, "Skip this recommendation", StringComparison.Ordinal))
            {
                skippedCount++;
                continue;
            }

            if (string.Equals(decision, "Apply all remaining recommendations", StringComparison.Ordinal))
            {
                for (var remaining = index; remaining < plan.Actions.Count; remaining++)
                {
                    var result = await ExecuteCleanupActionAsync(plan.Actions[remaining], cancellationToken);
                    RenderOperationResult($"Copilot Action: {plan.Actions[remaining].ActionType}", result);
                    if (result.Success)
                    {
                        executedCount++;
                    }
                }

                break;
            }

            var singleResult = await ExecuteCleanupActionAsync(action, cancellationToken);
            RenderOperationResult($"Copilot Action: {action.ActionType}", singleResult);
            if (singleResult.Success)
            {
                executedCount++;
            }
        }

        AnsiConsole.MarkupLine($"[grey]Recommendation review complete. Executed: {executedCount}, Skipped: {skippedCount}.[/]");

        if (executedCount > 0)
        {
            await RefreshRepositoryInventoriesAsync(cancellationToken);
        }
    }

    private static string BuildRecommendationDetails(CopilotCleanupAction action, int position, int total)
    {
        return $"Recommendation {position}/{total}{Environment.NewLine}{Environment.NewLine}"
            + $"Title: {action.Title}{Environment.NewLine}"
            + $"Type: {action.ActionType}{Environment.NewLine}"
            + $"Repository: {action.RepositoryRoot}{Environment.NewLine}"
            + $"Worktree: {(string.IsNullOrWhiteSpace(action.WorktreePath) ? "(none)" : action.WorktreePath)}{Environment.NewLine}"
            + $"Force: {action.Force}{Environment.NewLine}"
            + $"Why: {action.Rationale}";
    }

    private async Task<GitOperationResult> ExecuteCleanupActionAsync(CopilotCleanupAction action, CancellationToken cancellationToken)
    {
        if (string.Equals(action.ActionType, "prune-worktrees", StringComparison.OrdinalIgnoreCase))
        {
            return await _gitContextService.PruneWorktreesAsync(action.RepositoryRoot, cancellationToken);
        }

        if (string.Equals(action.ActionType, "remove-worktree", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(action.WorktreePath))
            {
                return new GitOperationResult(false, string.Empty, "Copilot action missing worktreePath.");
            }

            return await _gitContextService.RemoveWorktreeAsync(action.RepositoryRoot, action.WorktreePath, action.Force, cancellationToken);
        }

        if (string.Equals(action.ActionType, "delete-repository", StringComparison.OrdinalIgnoreCase))
        {
            if (!AnsiConsole.Confirm($"Delete repository directory '{action.RepositoryRoot}'?", false))
            {
                return new GitOperationResult(false, string.Empty, "Repository deletion was not approved.");
            }

            return await _gitContextService.DeleteRepositoryDirectoryAsync(action.RepositoryRoot, action.Force, cancellationToken);
        }

        return new GitOperationResult(false, string.Empty, $"Unsupported action type: {action.ActionType}");
    }

    private static string? BrowseDirectory(string startPath)
    {
        var current = Path.GetFullPath(startPath);

        while (true)
        {
            var choices = new List<string>
            {
                "Select this folder",
                "Go up",
                "Back"
            };

            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(current)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .Take(100)
                    .ToList();
            }
            catch
            {
                directories = [];
            }

            foreach (var directory in directories)
            {
                choices.Add(Path.GetFileName(directory));
            }

            var selected = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title($"Folder explorer: {current}")
                    .PageSize(15)
                    .AddChoices(choices));

            if (selected == "Select this folder")
            {
                return current;
            }

            if (selected == "Go up")
            {
                var parent = Directory.GetParent(current);
                if (parent is not null)
                {
                    current = parent.FullName;
                }

                continue;
            }

            if (selected == "Back")
            {
                return null;
            }

            var next = Path.Combine(current, selected);
            if (Directory.Exists(next))
            {
                current = next;
            }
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

    private static void RenderConfiguredRoots(AppSettings settings)
    {
        var table = new Table().Border(TableBorder.Rounded).Title("Configured Repository Roots");
        table.AddColumn("Root Path");
        table.AddColumn("Exists");

        if (settings.CodeRoots.Count == 0)
        {
            table.AddRow("(none)", "-");
        }
        else
        {
            foreach (var root in settings.CodeRoots)
            {
                table.AddRow(root.EscapeMarkup(), Directory.Exists(root) ? "Yes" : "No");
            }
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[grey]Max scan depth:[/] {settings.MaxScanDepth}");
        AnsiConsole.MarkupLine($"[grey]Linked worktree cleanup days:[/] {settings.LinkedWorktreeCleanupDays}");
        AnsiConsole.MarkupLine($"[grey]Repository cleanup days:[/] {settings.RepositoryCleanupDays}");
        AnsiConsole.MarkupLine($"[grey]Cleanup note:[/] {(settings.CleanupContextNote ?? "(none)").EscapeMarkup()}");
    }

    private static void RenderRepositoryInventories(IReadOnlyList<GitRepositoryInventory> inventories)
    {
        if (inventories.Count == 0)
        {
            var table = CreateRepositorySummaryTable("Repository Summary");
            table.AddRow("-", "(none)", "No repositories found", "-", "-");
            AnsiConsole.Write(table);
            return;
        }

        var ordered = OrderRepositoriesForDisplay(inventories);
        var withLinkedWorktrees = ordered.Where(repository => repository.Worktrees.Any(worktree => worktree.IsLinkedWorktree)).ToList();
        var withoutLinkedWorktrees = ordered.Where(repository => repository.Worktrees.All(worktree => !worktree.IsLinkedWorktree)).ToList();

        var linkedTable = CreateRepositorySummaryTable("Repositories With Linked Worktrees");
        AddRepositorySummaryRows(linkedTable, withLinkedWorktrees, "Linked worktrees");
        AnsiConsole.Write(linkedTable);

        AnsiConsole.WriteLine();

        var noLinkedTable = CreateRepositorySummaryTable("Repositories Without Linked Worktrees");
        AddRepositorySummaryRows(noLinkedTable, withoutLinkedWorktrees, "No linked worktrees");
        AnsiConsole.Write(noLinkedTable);
    }

    private static Table CreateRepositorySummaryTable(string title)
    {
        var table = new Table().Border(TableBorder.Rounded).Title(title);
        table.AddColumn("Group");
        table.AddColumn("Repository Name");
        table.AddColumn("Location");
        table.AddColumn("Worktrees");
        table.AddColumn("Linked Worktrees");
        return table;
    }

    private static void AddRepositorySummaryRows(Table table, IReadOnlyList<GitRepositoryInventory> repositories, string groupLabel)
    {
        if (repositories.Count == 0)
        {
            table.AddRow(groupLabel, "(none)", "No repositories", "0", "0");
            return;
        }

        foreach (var repository in repositories)
        {
            var repositoryName = Path.GetFileName(repository.RepositoryRoot);
            if (string.IsNullOrWhiteSpace(repositoryName))
            {
                repositoryName = repository.RepositoryRoot;
            }

            var linkedCount = repository.Worktrees.Count(worktree => worktree.IsLinkedWorktree);

            if (!string.IsNullOrWhiteSpace(repository.ErrorMessage))
            {
                table.AddRow(
                    groupLabel,
                    repositoryName.EscapeMarkup(),
                    $"Error: {repository.ErrorMessage}".EscapeMarkup(),
                    "-",
                    "-");
                continue;
            }

            var totalWorktrees = repository.Worktrees.Count;
            var linkedWorktrees = linkedCount;

            table.AddRow(
                groupLabel,
                repositoryName.EscapeMarkup(),
                repository.RepositoryRoot.EscapeMarkup(),
                totalWorktrees.ToString(),
                linkedWorktrees.ToString());
        }
    }

    private static void RenderRepositoryDetails(GitRepositoryInventory repository)
    {
        var summaryTable = new Table().Border(TableBorder.Rounded).Title("Repository Details");
        summaryTable.AddColumn("Property");
        summaryTable.AddColumn("Value");

        var repoName = Path.GetFileName(repository.RepositoryRoot);
        if (string.IsNullOrWhiteSpace(repoName))
        {
            repoName = repository.RepositoryRoot;
        }

        summaryTable.AddRow("Repository", repoName.EscapeMarkup());
        summaryTable.AddRow("Location", repository.RepositoryRoot.EscapeMarkup());
        summaryTable.AddRow("Worktrees", repository.Worktrees.Count.ToString());
        summaryTable.AddRow("Linked worktrees", repository.Worktrees.Count(worktree => worktree.IsLinkedWorktree).ToString());

        if (!string.IsNullOrWhiteSpace(repository.ErrorMessage))
        {
            summaryTable.AddRow("Error", repository.ErrorMessage.EscapeMarkup());
            AnsiConsole.Write(summaryTable);
            return;
        }

        AnsiConsole.Write(summaryTable);

        var worktreeTable = new Table().Border(TableBorder.Rounded).Title("Worktrees");
        worktreeTable.AddColumn("Location");
        worktreeTable.AddColumn("Is Worktree");
        worktreeTable.AddColumn("Branch");
        worktreeTable.AddColumn("Branch Class");
        worktreeTable.AddColumn("Exists");
        worktreeTable.AddColumn("Outstanding Changes");
        worktreeTable.AddColumn("Last Commit (days)");

        if (repository.Worktrees.Count == 0)
        {
            worktreeTable.AddRow("(none)", "-", "-", "-", "-", "-", "-");
            AnsiConsole.Write(worktreeTable);
            return;
        }

        foreach (var worktree in repository.Worktrees)
        {
            var changeSummary = worktree.StatusError is not null
                ? $"Status error: {worktree.StatusError}"
                : worktree.HasOutstandingChanges
                    ? worktree.OutstandingChangeCount.ToString()
                    : "0";

            var branchClass = worktree.IsDetached
                ? "detached"
                : worktree.IsPrimaryBranch
                    ? "primary"
                    : "non-primary";

            var lastCommitDays = worktree.DaysSinceLastCommit?.ToString() ?? "unknown";

            worktreeTable.AddRow(
                worktree.Path.EscapeMarkup(),
                worktree.IsLinkedWorktree ? "Yes" : "No",
                (worktree.Branch ?? "detached").EscapeMarkup(),
                branchClass,
                worktree.Exists ? "Yes" : "No",
                changeSummary.EscapeMarkup(),
                lastCommitDays);
        }

        AnsiConsole.Write(worktreeTable);
    }

    private static void RenderOperationResult(string title, GitOperationResult result)
    {
        var statusText = result.Success ? "Success" : "Failed";
        var body = $"Status: {statusText}{Environment.NewLine}{Environment.NewLine}"
            + $"Output:{Environment.NewLine}{(string.IsNullOrWhiteSpace(result.Output) ? "(none)" : result.Output.Trim())}{Environment.NewLine}{Environment.NewLine}"
            + $"Error:{Environment.NewLine}{(string.IsNullOrWhiteSpace(result.Error) ? "(none)" : result.Error)}";

        AnsiConsole.Write(new Panel(new Text(body))
        {
            Header = new PanelHeader(title)
        });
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

    private sealed record WorktreeSelection(string RepositoryRoot, GitWorktreeInfo Worktree);

    private sealed record RepositorySelection
    {
        private RepositorySelection(bool isBack, GitRepositoryInventory? repository, string displayLabel)
        {
            IsBack = isBack;
            Repository = repository;
            DisplayLabel = displayLabel;
        }

        public bool IsBack { get; }

        public GitRepositoryInventory? Repository { get; }

        public string DisplayLabel { get; }

        public static RepositorySelection Back { get; } = new(true, null, "Back");

        public RepositorySelection(GitRepositoryInventory repository)
            : this(false, repository, BuildDisplayLabel(repository))
        {
        }

        private static string BuildDisplayLabel(GitRepositoryInventory repository)
        {
            var repositoryName = Path.GetFileName(repository.RepositoryRoot);
            if (string.IsNullOrWhiteSpace(repositoryName))
            {
                repositoryName = repository.RepositoryRoot;
            }

            var linkedCount = repository.Worktrees.Count(worktree => worktree.IsLinkedWorktree);
            var groupLabel = linkedCount > 0 ? "linked" : "no-linked";
            return $"{groupLabel}: {repositoryName} (worktrees: {repository.Worktrees.Count}, linked: {linkedCount})";
        }
    }

    private static IReadOnlyList<GitRepositoryInventory> OrderRepositoriesForDisplay(IReadOnlyList<GitRepositoryInventory> repositories)
    {
        return repositories
            .OrderByDescending(repository => repository.Worktrees.Any(worktree => worktree.IsLinkedWorktree))
            .ThenBy(repository => Path.GetFileName(repository.RepositoryRoot), StringComparer.OrdinalIgnoreCase)
            .ThenBy(repository => repository.RepositoryRoot, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
