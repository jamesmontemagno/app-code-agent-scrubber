using CodeAgentScrubber.Git;
using Spectre.Console;

namespace CodeAgentScrubber.App;

public sealed partial class AppLoop
{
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
