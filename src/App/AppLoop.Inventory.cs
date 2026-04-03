using CodeAgentScrubber.Inventory;
using Spectre.Console;

namespace CodeAgentScrubber.App;

public sealed partial class AppLoop
{
    private async Task RunInventoryMenuAsync(CancellationToken cancellationToken)
    {
        var keepRunning = true;

        while (keepRunning)
        {
            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Inventory and setup actions")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "Scan inventory",
                        "View inventory summary",
                        "Browse discovered items",
                        "Delete discovered config artifact",
                        "Ask Copilot for inventory recommendations",
                        "Back"
                    ]));

            switch (action)
            {
                case "Scan inventory":
                    await ScanInventoryAsync(cancellationToken);
                    break;

                case "View inventory summary":
                    EnsureInventoryScanned();
                    if (_latestInventoryScan is not null)
                    {
                        RenderInventorySummary(_latestInventoryScan);
                    }

                    break;

                case "Browse discovered items":
                    await RunInventoryBrowseMenuAsync(cancellationToken);

                    break;

                case "Delete discovered config artifact":
                    await DeleteInventoryArtifactAsync(cancellationToken);
                    break;

                case "Ask Copilot for inventory recommendations":
                    await AskCopilotForInventoryRecommendationsAsync(cancellationToken);
                    break;

                case "Back":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }
    }

    private async Task ScanInventoryAsync(CancellationToken cancellationToken)
    {
        _latestInventoryScan = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Scanning setup inventory...", async statusContext =>
            {
                var progress = new Progress<string>(message => statusContext.Status(message));
                return await _inventoryDiscoveryService.ScanAsync(_settings, progress, cancellationToken);
            });

        RenderInventorySummary(_latestInventoryScan);
    }

    private void EnsureInventoryScanned()
    {
        if (_latestInventoryScan is null)
        {
            AnsiConsole.MarkupLine("[yellow]No inventory scan yet. Run 'Scan inventory' first.[/]");
        }
    }

    private async Task RunInventoryBrowseMenuAsync(CancellationToken cancellationToken)
    {
        if (_latestInventoryScan is null)
        {
            await ScanInventoryAsync(cancellationToken);
        }

        if (_latestInventoryScan is null)
        {
            return;
        }

        var keepRunning = true;
        while (keepRunning)
        {
            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Browse inventory")
                    .AddCancelResult("Back")
                    .AddChoices(
                    [
                        "All items",
                        "Editors and tools",
                        "Agents",
                        "Skills",
                        "MCP configurations",
                        "Workspace configurations",
                        "User/workspace artifacts",
                        "Plugin-provided artifacts",
                        "Plugin-provided only (not user/workspace)",
                        "Delete-capable artifacts",
                        "Uninstall-capable items",
                        "Missing or partial findings",
                        "Back"
                    ]));

            switch (action)
            {
                case "All items":
                    await BrowseInventorySliceAsync("All inventory items", _latestInventoryScan.Items, cancellationToken);
                    break;

                case "Editors and tools":
                    await BrowseInventorySliceAsync(
                        "Editors and tools",
                        _latestInventoryScan.Items.Where(item => item.Kind == InventoryItemKind.EditorOrTool).ToList(),
                        cancellationToken);
                    break;

                case "Agents":
                    await BrowseInventorySliceAsync(
                        "Agent artifacts",
                        _latestInventoryScan.Items.Where(item => item.Kind == InventoryItemKind.Agent).ToList(),
                        cancellationToken);
                    break;

                case "Skills":
                    await BrowseInventorySliceAsync(
                        "Skill artifacts",
                        _latestInventoryScan.Items.Where(item => item.Kind == InventoryItemKind.Skill).ToList(),
                        cancellationToken);
                    break;

                case "MCP configurations":
                    await BrowseInventorySliceAsync(
                        "MCP configuration artifacts",
                        _latestInventoryScan.Items.Where(item => item.Kind == InventoryItemKind.McpConfiguration).ToList(),
                        cancellationToken);
                    break;

                case "Workspace configurations":
                    await BrowseInventorySliceAsync(
                        "Workspace configuration artifacts",
                        _latestInventoryScan.Items.Where(item => item.Kind == InventoryItemKind.WorkspaceConfiguration).ToList(),
                        cancellationToken);
                    break;

                case "User/workspace artifacts":
                    await BrowseInventorySliceAsync(
                        "User/workspace artifacts",
                        _latestInventoryScan.Items.Where(item => item.HasUserOrWorkspaceLocation).ToList(),
                        cancellationToken);
                    break;

                case "Plugin-provided artifacts":
                    await BrowseInventorySliceAsync(
                        "Plugin-provided artifacts",
                        _latestInventoryScan.Items.Where(item => item.HasPluginProvidedLocation).ToList(),
                        cancellationToken);
                    break;

                case "Plugin-provided only (not user/workspace)":
                    await BrowseInventorySliceAsync(
                        "Plugin-provided only (not user/workspace)",
                        _latestInventoryScan.Items
                            .Where(item => item.HasPluginProvidedLocation && !item.HasUserOrWorkspaceLocation)
                            .ToList(),
                        cancellationToken);
                    break;

                case "Delete-capable artifacts":
                    await BrowseInventorySliceAsync(
                        "Delete-capable artifacts",
                        _latestInventoryScan.Items.Where(item => item.CanDeleteConfigArtifact).ToList(),
                        cancellationToken);
                    break;

                case "Uninstall-capable items":
                    await BrowseInventorySliceAsync(
                        "Uninstall-capable items",
                        _latestInventoryScan.Items.Where(item => item.CanAttemptUninstall).ToList(),
                        cancellationToken);
                    break;

                case "Missing or partial findings":
                    await BrowseInventorySliceAsync(
                        "Missing or partial findings",
                        _latestInventoryScan.Items.Where(item => item.FoundCount < item.Locations.Count).ToList(),
                        cancellationToken);
                    break;

                case "Back":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }
    }

    private async Task BrowseInventorySliceAsync(
        string title,
        IReadOnlyList<InventoryItem> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            AnsiConsole.MarkupLine($"[yellow]No results in '{title}'.[/]");
            return;
        }

        RenderInventoryBrowseSlice(title, items);

        var map = items.ToDictionary(
            item => BuildInventoryChoiceLabel(item),
            item => item,
            StringComparer.OrdinalIgnoreCase);

        var keepRunning = true;
        while (keepRunning)
        {
            var selected = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title($"{title}: select item")
                    .PageSize(20)
                    .AddCancelResult("Back")
                    .AddChoices(map.Keys.OrderBy(label => label, StringComparer.OrdinalIgnoreCase).Append("Back").ToList()));

            if (selected == "Back")
            {
                return;
            }

            if (!map.TryGetValue(selected, out var item))
            {
                return;
            }

            var shouldRefresh = await RunInventoryItemMenuAsync(item);
            if (shouldRefresh)
            {
                await ScanInventoryAsync(cancellationToken);
                keepRunning = false;
            }
        }
    }

    private async Task<bool> RunInventoryItemMenuAsync(InventoryItem item)
    {
        var keepRunning = true;
        while (keepRunning)
        {
            RenderInventoryItemDetails(item);

            var actionChoices = new List<string>
            {
                "Back"
            };

            if (item.CanDeleteConfigArtifact && item.Locations.Any(location => location.Exists))
            {
                actionChoices.Insert(0, "Delete location from this item");
            }

            if (item.CanAttemptUninstall)
            {
                actionChoices.Insert(0, "Show uninstall guidance");
            }

            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Item actions")
                    .AddCancelResult("Back")
                    .AddChoices(actionChoices));

            switch (action)
            {
                case "Delete location from this item":
                    var deleted = await DeleteLocationFromItemAsync(item);
                    if (deleted)
                    {
                        return true;
                    }

                    break;

                case "Show uninstall guidance":
                    ShowUninstallGuidance(item);
                    break;

                case "Back":
                    keepRunning = false;
                    break;
            }

            AnsiConsole.WriteLine();
        }

        return false;
    }

    private Task<bool> DeleteLocationFromItemAsync(InventoryItem item)
    {
        var existingLocations = item.Locations.Where(location => location.Exists).ToList();
        if (existingLocations.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]This item has no existing locations to delete.[/]");
            return Task.FromResult(false);
        }

        var map = existingLocations.ToDictionary(
            location => $"{location.Path} ({(location.IsDirectory ? "directory" : "file")})",
            location => location,
            StringComparer.OrdinalIgnoreCase);

        var selected = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select location to delete")
                .PageSize(20)
                .AddCancelResult("Back")
                .AddChoices(map.Keys.OrderBy(value => value, StringComparer.OrdinalIgnoreCase).Append("Back").ToList()));

        if (selected == "Back" || !map.TryGetValue(selected, out var target))
        {
            return Task.FromResult(false);
        }

        if (!AnsiConsole.Confirm($"Delete '{target.Path}'?", false))
        {
            return Task.FromResult(false);
        }

        try
        {
            if (target.IsDirectory)
            {
                Directory.Delete(target.Path, recursive: true);
            }
            else
            {
                File.Delete(target.Path);
            }

            AnsiConsole.MarkupLine("[green]Deleted selected configuration artifact.[/]");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Delete failed:[/] {ex.Message.EscapeMarkup()}");
            return Task.FromResult(false);
        }
    }

    private static void ShowUninstallGuidance(InventoryItem item)
    {
        var panel = new Panel(new Text(
            "Direct uninstall execution adapters are not implemented yet for this item type.\n"
            + "Use this item detail view to inspect locations and installed signals, then remove through your package manager/editor CLI for now."))
        {
            Header = new PanelHeader($"Uninstall Guidance: {item.Name}")
        };

        AnsiConsole.Write(panel);
    }

    private static void RenderInventoryBrowseSlice(string title, IReadOnlyList<InventoryItem> items)
    {
        var table = new Table().Border(TableBorder.Rounded).Title(title);
        table.AddColumn("Kind");
        table.AddColumn("Name");
        table.AddColumn("Origin");
        table.AddColumn("Found");
        table.AddColumn("Manage");

        foreach (var item in items.OrderBy(candidate => candidate.Name, StringComparer.OrdinalIgnoreCase))
        {
            var manageSignals = BuildManageSignals(item);
            table.AddRow(
                item.Kind.ToString(),
                item.Name.EscapeMarkup(),
                BuildOriginSummary(item),
                $"{item.FoundCount}/{item.Locations.Count}",
                manageSignals);
        }

        AnsiConsole.Write(table);
    }

    private static string BuildManageSignals(InventoryItem item)
    {
        if (item.CanDeleteConfigArtifact && item.CanAttemptUninstall)
        {
            return "delete + uninstall";
        }

        if (item.CanDeleteConfigArtifact)
        {
            return "delete";
        }

        if (item.CanAttemptUninstall)
        {
            return "uninstall";
        }

        return "inspect";
    }

    private static string BuildInventoryChoiceLabel(InventoryItem item)
    {
        return $"{item.Id} | {item.Kind} | {item.Name} | {BuildOriginSummary(item)} | found {item.FoundCount}/{item.Locations.Count}";
    }

    private static string BuildOriginSummary(InventoryItem item)
    {
        if (item.HasPluginProvidedLocation && item.HasUserOrWorkspaceLocation)
        {
            return "user/workspace + plugin";
        }

        if (item.HasUserOrWorkspaceLocation)
        {
            return "user/workspace";
        }

        if (item.HasPluginProvidedLocation)
        {
            return "plugin";
        }

        return "system/unknown";
    }

    private async Task DeleteInventoryArtifactAsync(CancellationToken cancellationToken)
    {
        if (_latestInventoryScan is null)
        {
            await ScanInventoryAsync(cancellationToken);
        }

        if (_latestInventoryScan is null)
        {
            return;
        }

        var deleteCandidates = _latestInventoryScan.Items
            .Where(item => item.CanDeleteConfigArtifact)
            .SelectMany(item => item.Locations
                .Where(location => location.Exists)
                .Select(location => new { Item = item, Location = location }))
            .ToList();

        if (deleteCandidates.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No delete-capable config artifacts were found.[/]");
            return;
        }

        var map = deleteCandidates.ToDictionary(
            candidate => $"{candidate.Item.Kind} | {candidate.Item.Name} | {candidate.Location.Path}",
            candidate => candidate,
            StringComparer.OrdinalIgnoreCase);

        var selected = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Select artifact to delete")
                .PageSize(20)
                .AddCancelResult("Back")
                .AddChoices(map.Keys.OrderBy(value => value, StringComparer.OrdinalIgnoreCase).Append("Back").ToList()));

        if (selected == "Back" || !map.TryGetValue(selected, out var target))
        {
            return;
        }

        if (!AnsiConsole.Confirm($"Delete '{target.Location.Path}'?", false))
        {
            return;
        }

        try
        {
            if (target.Location.IsDirectory)
            {
                Directory.Delete(target.Location.Path, recursive: true);
            }
            else
            {
                File.Delete(target.Location.Path);
            }

            AnsiConsole.MarkupLine("[green]Deleted selected configuration artifact.[/]");
            await ScanInventoryAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Delete failed:[/] {ex.Message.EscapeMarkup()}");
        }
    }

    private async Task AskCopilotForInventoryRecommendationsAsync(CancellationToken cancellationToken)
    {
        if (_latestInventoryScan is null)
        {
            await ScanInventoryAsync(cancellationToken);
        }

        if (_latestInventoryScan is null)
        {
            return;
        }

        var summary = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Moon)
            .StartAsync("Asking Copilot for inventory recommendations...", _ => _copilotAdvisor.AnalyzeInventoryAsync(_latestInventoryScan, _settings.Copilot.Model, cancellationToken));

        AnsiConsole.Write(new Panel(new Text(summary))
        {
            Header = new PanelHeader("Copilot Inventory Recommendations")
        });
    }
}
