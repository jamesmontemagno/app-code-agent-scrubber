using CodeAgentScrubber.Copilot;
using CodeAgentScrubber.Git;
using Spectre.Console;

namespace CodeAgentScrubber.App;

public sealed partial class AppLoop
{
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
}
