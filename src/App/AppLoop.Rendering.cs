using CodeAgentScrubber.Config;
using CodeAgentScrubber.Discovery;
using CodeAgentScrubber.Git;
using CodeAgentScrubber.Inventory;
using Spectre.Console;

namespace CodeAgentScrubber.App;

public sealed partial class AppLoop
{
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

    private static void RenderInventorySummary(InventoryScanResult scanResult)
    {
        var table = new Table().Border(TableBorder.Rounded).Title("Setup Inventory Summary");
        table.AddColumn("Kind");
        table.AddColumn("Items");
        table.AddColumn("Found");

        foreach (var group in scanResult.Items
                     .GroupBy(item => item.Kind)
                     .OrderBy(group => group.Key))
        {
            var itemCount = group.Count();
            var foundCount = group.Count(item => item.FoundCount > 0);
            table.AddRow(group.Key.ToString(), itemCount.ToString(), foundCount.ToString());
        }

        if (scanResult.Items.Count == 0)
        {
            table.AddRow("-", "0", "0");
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[grey]Scanned at:[/] {scanResult.ScannedAtUtc:u}");
        AnsiConsole.MarkupLine($"[grey]Scan roots:[/] {scanResult.ScanRoots.Count}");
        AnsiConsole.MarkupLine($"[grey]Total items:[/] {scanResult.TotalItems}");
        AnsiConsole.MarkupLine($"[grey]Items with findings:[/] {scanResult.FoundItems}");
    }

    private static void RenderInventoryItemDetails(InventoryItem item)
    {
        var summary = new Table().Border(TableBorder.Rounded).Title("Inventory Item Details");
        summary.AddColumn("Property");
        summary.AddColumn("Value");

        summary.AddRow("Id", item.Id.EscapeMarkup());
        summary.AddRow("Kind", item.Kind.ToString());
        summary.AddRow("Name", item.Name.EscapeMarkup());
        summary.AddRow("Category", item.Category.EscapeMarkup());
        summary.AddRow("Origin", BuildInventoryOriginSummary(item));
        summary.AddRow("Delete artifact", item.CanDeleteConfigArtifact ? "Yes" : "No");
        summary.AddRow("Attempt uninstall", item.CanAttemptUninstall ? "Yes" : "No");
        summary.AddRow("Notes", (item.Notes ?? "(none)").EscapeMarkup());

        AnsiConsole.Write(summary);

        var locations = new Table().Border(TableBorder.Rounded).Title("Locations");
        locations.AddColumn("Path");
        locations.AddColumn("Exists");
        locations.AddColumn("Type");
        locations.AddColumn("Origin");
        locations.AddColumn("Source");
        locations.AddColumn("Details");

        foreach (var location in item.Locations.OrderBy(location => location.Path, StringComparer.OrdinalIgnoreCase))
        {
            locations.AddRow(
                location.Path.EscapeMarkup(),
                location.Exists ? "Yes" : "No",
                location.IsDirectory ? "Directory" : "File",
                location.Origin.ToString(),
                location.Source.EscapeMarkup(),
                (location.Details ?? "-").EscapeMarkup());
        }

        if (item.Locations.Count == 0)
        {
            locations.AddRow("(none)", "-", "-", "-", "-", "-");
        }

        AnsiConsole.Write(locations);
    }

    private static string BuildInventoryOriginSummary(InventoryItem item)
    {
        var hasUserOrWorkspace = item.Locations.Any(location => location.Origin is InventoryOriginKind.User or InventoryOriginKind.Workspace);
        var hasPlugin = item.Locations.Any(location => location.Origin == InventoryOriginKind.PluginProvided);

        if (hasPlugin && hasUserOrWorkspace)
        {
            return "user/workspace + plugin";
        }

        if (hasUserOrWorkspace)
        {
            return "user/workspace";
        }

        if (hasPlugin)
        {
            return "plugin";
        }

        return "system/unknown";
    }
}
