using CodeAgentScrubber.Copilot;
using CodeAgentScrubber.Config;
using Spectre.Console;

namespace CodeAgentScrubber.App;

public sealed partial class AppLoop
{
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
                        "Configuration scan settings",
                        "Inventory scan settings",
                        "Copilot settings",
                        "Back"
                    ]));

            switch (action)
            {
                case "Repository settings":
                    await RunRepositorySettingsMenuAsync(cancellationToken);
                    break;

                case "Configuration scan settings":
                    await RunConfigurationScanSettingsMenuAsync(cancellationToken);
                    break;

                case "Inventory scan settings":
                    await RunInventoryScanSettingsMenuAsync(cancellationToken);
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

    private async Task RunConfigurationScanSettingsMenuAsync(CancellationToken cancellationToken)
    {
        var keepRunning = true;
        while (keepRunning)
        {
            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Manage configuration scan settings")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "View scan roots",
                        "Toggle built-in roots",
                        "Add custom scan root by path",
                        "Add custom scan root using explorer",
                        "Remove custom scan root",
                        "Back"
                    ]));

            switch (action)
            {
                case "View scan roots":
                    RenderConfigurationScanRoots(_settings);
                    break;

                case "Toggle built-in roots":
                    await ToggleBuiltInConfigurationRootsAsync(cancellationToken);
                    break;

                case "Add custom scan root by path":
                    await AddCustomConfigurationRootByPathAsync(cancellationToken);
                    break;

                case "Add custom scan root using explorer":
                    await AddCustomConfigurationRootUsingExplorerAsync(cancellationToken);
                    break;

                case "Remove custom scan root":
                    await RemoveCustomConfigurationRootAsync(cancellationToken);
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

    private async Task RunInventoryScanSettingsMenuAsync(CancellationToken cancellationToken)
    {
        var keepRunning = true;
        while (keepRunning)
        {
            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Manage inventory scan settings")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "View inventory scan roots",
                        "Toggle include configuration roots",
                        "Toggle include repository roots",
                        "Set max file scan depth",
                        "Add inventory root by path",
                        "Add inventory root using explorer",
                        "Remove inventory root",
                        "Back"
                    ]));

            switch (action)
            {
                case "View inventory scan roots":
                    RenderInventoryScanRoots(_settings);
                    break;

                case "Toggle include configuration roots":
                    await ToggleInventoryConfigurationRootsAsync(cancellationToken);
                    break;

                case "Toggle include repository roots":
                    await ToggleInventoryCodeRootsAsync(cancellationToken);
                    break;

                case "Set max file scan depth":
                    await SetInventoryScanDepthAsync(cancellationToken);
                    break;

                case "Add inventory root by path":
                    await AddInventoryRootByPathAsync(cancellationToken);
                    break;

                case "Add inventory root using explorer":
                    await AddInventoryRootUsingExplorerAsync(cancellationToken);
                    break;

                case "Remove inventory root":
                    await RemoveInventoryRootAsync(cancellationToken);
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

    private async Task ToggleBuiltInConfigurationRootsAsync(CancellationToken cancellationToken)
    {
        var includeDefaults = !_settings.ConfigurationScan.IncludeDefaultRoots;
        _settings = _settings with
        {
            ConfigurationScan = _settings.ConfigurationScan with { IncludeDefaultRoots = includeDefaults }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        var state = includeDefaults ? "enabled" : "disabled";
        AnsiConsole.MarkupLine($"[green]Built-in configuration scan roots are now {state}.[/]");
    }

    private async Task AddCustomConfigurationRootByPathAsync(CancellationToken cancellationToken)
    {
        var entered = AnsiConsole.Ask<string>("Enter folder path to scan for editor/agent configuration:").Trim();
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

        var roots = _settings.ConfigurationScan.AdditionalRoots
            .Append(fullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _settings = _settings with
        {
            ConfigurationScan = _settings.ConfigurationScan with { AdditionalRoots = roots }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Added custom configuration scan root.[/]");
    }

    private async Task AddCustomConfigurationRootUsingExplorerAsync(CancellationToken cancellationToken)
    {
        var startPath = _settings.ConfigurationScan.AdditionalRoots.FirstOrDefault(Directory.Exists)
            ?? _settings.CodeRoots.FirstOrDefault(Directory.Exists)
            ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var selected = BrowseDirectory(startPath);
        if (selected is null)
        {
            return;
        }

        var roots = _settings.ConfigurationScan.AdditionalRoots
            .Append(selected)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _settings = _settings with
        {
            ConfigurationScan = _settings.ConfigurationScan with { AdditionalRoots = roots }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Added custom configuration scan root from explorer.[/]");
    }

    private async Task RemoveCustomConfigurationRootAsync(CancellationToken cancellationToken)
    {
        if (_settings.ConfigurationScan.AdditionalRoots.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No custom configuration scan roots configured.[/]");
            return;
        }

        var selected = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select custom configuration scan root to remove")
                .AddCancelResult("Back")
                .AddChoices(_settings.ConfigurationScan.AdditionalRoots.Append("Back").ToList()));

        if (selected == "Back")
        {
            return;
        }

        var roots = _settings.ConfigurationScan.AdditionalRoots
            .Where(path => !string.Equals(path, selected, StringComparison.OrdinalIgnoreCase))
            .ToList();

        _settings = _settings with
        {
            ConfigurationScan = _settings.ConfigurationScan with { AdditionalRoots = roots }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Removed custom configuration scan root.[/]");
    }

    private static void RenderConfigurationScanRoots(AppSettings settings)
    {
        var table = new Table().Border(TableBorder.Rounded).Title("Configuration Scan Roots");
        table.AddColumn("Source");
        table.AddColumn("Root Path");
        table.AddColumn("Exists");

        var hasRows = false;

        if (settings.ConfigurationScan.IncludeDefaultRoots)
        {
            foreach (var root in AppSettings.BuildDefaultConfigurationScanRoots())
            {
                table.AddRow("Built-in", root.EscapeMarkup(), Directory.Exists(root) ? "Yes" : "No");
                hasRows = true;
            }
        }

        foreach (var root in settings.ConfigurationScan.AdditionalRoots)
        {
            table.AddRow("Custom", root.EscapeMarkup(), Directory.Exists(root) ? "Yes" : "No");
            hasRows = true;
        }

        if (!hasRows)
        {
            table.AddRow("-", "(none)", "-");
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[grey]Built-in defaults enabled:[/] {(settings.ConfigurationScan.IncludeDefaultRoots ? "Yes" : "No")}");
        AnsiConsole.MarkupLine($"[grey]Custom roots:[/] {settings.ConfigurationScan.AdditionalRoots.Count}");
    }

    private static void RenderInventoryScanRoots(AppSettings settings)
    {
        var table = new Table().Border(TableBorder.Rounded).Title("Inventory Scan Roots");
        table.AddColumn("Source");
        table.AddColumn("Root Path");
        table.AddColumn("Exists");

        var hasRows = false;

        if (settings.Inventory.IncludeConfigurationRoots)
        {
            if (settings.ConfigurationScan.IncludeDefaultRoots)
            {
                foreach (var root in AppSettings.BuildDefaultConfigurationScanRoots())
                {
                    table.AddRow("Config defaults", root.EscapeMarkup(), Directory.Exists(root) ? "Yes" : "No");
                    hasRows = true;
                }
            }

            foreach (var root in settings.ConfigurationScan.AdditionalRoots)
            {
                table.AddRow("Config custom", root.EscapeMarkup(), Directory.Exists(root) ? "Yes" : "No");
                hasRows = true;
            }
        }

        if (settings.Inventory.IncludeCodeRoots)
        {
            foreach (var root in settings.CodeRoots)
            {
                table.AddRow("Repository root", root.EscapeMarkup(), Directory.Exists(root) ? "Yes" : "No");
                hasRows = true;
            }
        }

        foreach (var root in settings.Inventory.AdditionalRoots)
        {
            table.AddRow("Inventory custom", root.EscapeMarkup(), Directory.Exists(root) ? "Yes" : "No");
            hasRows = true;
        }

        if (!hasRows)
        {
            table.AddRow("-", "(none)", "-");
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[grey]Include configuration roots:[/] {(settings.Inventory.IncludeConfigurationRoots ? "Yes" : "No")}");
        AnsiConsole.MarkupLine($"[grey]Include repository roots:[/] {(settings.Inventory.IncludeCodeRoots ? "Yes" : "No")}");
        AnsiConsole.MarkupLine($"[grey]Max file scan depth:[/] {settings.Inventory.MaxFileScanDepth}");
    }

    private async Task ToggleInventoryConfigurationRootsAsync(CancellationToken cancellationToken)
    {
        _settings = _settings with
        {
            Inventory = _settings.Inventory with
            {
                IncludeConfigurationRoots = !_settings.Inventory.IncludeConfigurationRoots
            }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Updated inventory include-configuration-roots setting.[/]");
    }

    private async Task ToggleInventoryCodeRootsAsync(CancellationToken cancellationToken)
    {
        _settings = _settings with
        {
            Inventory = _settings.Inventory with
            {
                IncludeCodeRoots = !_settings.Inventory.IncludeCodeRoots
            }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Updated inventory include-repository-roots setting.[/]");
    }

    private async Task SetInventoryScanDepthAsync(CancellationToken cancellationToken)
    {
        var depth = AnsiConsole.Prompt(
            new TextPrompt<int>("Set max directory depth for inventory file scanning")
                .DefaultValue(_settings.Inventory.MaxFileScanDepth)
                .Validate(value => value is >= 1 and <= 20
                    ? ValidationResult.Success()
                    : ValidationResult.Error("Depth must be between 1 and 20.")));

        _settings = _settings with
        {
            Inventory = _settings.Inventory with { MaxFileScanDepth = depth }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Updated inventory scan depth.[/]");
    }

    private async Task AddInventoryRootByPathAsync(CancellationToken cancellationToken)
    {
        var entered = AnsiConsole.Ask<string>("Enter folder path to scan for setup/config inventory:").Trim();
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

        var roots = _settings.Inventory.AdditionalRoots
            .Append(fullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _settings = _settings with
        {
            Inventory = _settings.Inventory with { AdditionalRoots = roots }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Added custom inventory scan root.[/]");
    }

    private async Task AddInventoryRootUsingExplorerAsync(CancellationToken cancellationToken)
    {
        var startPath = _settings.Inventory.AdditionalRoots.FirstOrDefault(Directory.Exists)
            ?? _settings.CodeRoots.FirstOrDefault(Directory.Exists)
            ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var selected = BrowseDirectory(startPath);
        if (selected is null)
        {
            return;
        }

        var roots = _settings.Inventory.AdditionalRoots
            .Append(selected)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _settings = _settings with
        {
            Inventory = _settings.Inventory with { AdditionalRoots = roots }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Added custom inventory scan root from explorer.[/]");
    }

    private async Task RemoveInventoryRootAsync(CancellationToken cancellationToken)
    {
        if (_settings.Inventory.AdditionalRoots.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No custom inventory scan roots configured.[/]");
            return;
        }

        var selected = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select custom inventory scan root to remove")
                .AddCancelResult("Back")
                .AddChoices(_settings.Inventory.AdditionalRoots.Append("Back").ToList()));

        if (selected == "Back")
        {
            return;
        }

        var roots = _settings.Inventory.AdditionalRoots
            .Where(path => !string.Equals(path, selected, StringComparison.OrdinalIgnoreCase))
            .ToList();

        _settings = _settings with
        {
            Inventory = _settings.Inventory with { AdditionalRoots = roots }
        };

        await _settingsService.SaveAsync(_settings, cancellationToken);
        AnsiConsole.MarkupLine("[green]Removed custom inventory scan root.[/]");
    }
}
