using System.Diagnostics;

namespace CodeAgentScrubber.Git;

public sealed class GitContextService
{
    public async Task<GitContext> InspectAsync(CancellationToken cancellationToken = default)
    {
        var gitVersion = await RunGitCommandAsync("--version", cancellationToken);
        if (!gitVersion.Success)
        {
            return new GitContext(
                GitAvailable: false,
                InsideWorkTree: false,
                RepositoryRoot: null,
                WorktreePaths: [],
                ErrorMessage: gitVersion.Error);
        }

        var inside = await RunGitCommandAsync("rev-parse --is-inside-work-tree", cancellationToken);
        if (!inside.Success)
        {
            return new GitContext(
                GitAvailable: true,
                InsideWorkTree: false,
                RepositoryRoot: null,
                WorktreePaths: [],
                ErrorMessage: inside.Error);
        }

        var isInside = string.Equals(inside.Output.Trim(), "true", StringComparison.OrdinalIgnoreCase);
        if (!isInside)
        {
            return new GitContext(
                GitAvailable: true,
                InsideWorkTree: false,
                RepositoryRoot: null,
                WorktreePaths: [],
                ErrorMessage: null);
        }

        var repoRoot = await RunGitCommandAsync("rev-parse --show-toplevel", cancellationToken);
        var worktrees = await RunGitCommandAsync("worktree list --porcelain", cancellationToken);
        var repoRootPath = repoRoot.Success ? repoRoot.Output.Trim() : Environment.CurrentDirectory;
        var worktreeInfos = ParseWorktreeInfos(worktrees.Output, repoRootPath);

        return new GitContext(
            GitAvailable: true,
            InsideWorkTree: true,
            RepositoryRoot: repoRoot.Success ? repoRoot.Output.Trim() : null,
            WorktreePaths: worktreeInfos.Select(worktree => worktree.Path).ToList(),
            ErrorMessage: worktrees.Success ? null : worktrees.Error);
    }

    public async Task<IReadOnlyList<GitRepositoryInventory>> DiscoverRepositoryInventoriesAsync(
        IReadOnlyList<string> codeRoots,
        int maxDepth,
        CancellationToken cancellationToken = default)
    {
        var gitVersion = await RunGitCommandAsync("--version", cancellationToken);
        if (!gitVersion.Success)
        {
            return [];
        }

        var repositoryRoots = DiscoverRepositoryRoots(codeRoots, maxDepth, cancellationToken);
        var inventories = new List<GitRepositoryInventory>(repositoryRoots.Count);

        foreach (var repositoryRoot in repositoryRoots)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var worktrees = await RunGitCommandAtPathAsync(repositoryRoot, "worktree list --porcelain", cancellationToken);
            if (!worktrees.Success)
            {
                inventories.Add(new GitRepositoryInventory(repositoryRoot, [], worktrees.Error));
                continue;
            }

            var parsedWorktrees = ParseWorktreeInfos(worktrees.Output, repositoryRoot);
            var worktreeInfos = await EnrichWorktreeStatusesAsync(parsedWorktrees, cancellationToken);
            inventories.Add(new GitRepositoryInventory(repositoryRoot, worktreeInfos, null));
        }

        return inventories;
    }

    public async Task<GitRepositoryInventory?> GetRepositoryInventoryAsync(
        string repositoryRoot,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(repositoryRoot) || !Directory.Exists(repositoryRoot))
        {
            return null;
        }

        var gitVersion = await RunGitCommandAsync("--version", cancellationToken);
        if (!gitVersion.Success)
        {
            return new GitRepositoryInventory(repositoryRoot, [], gitVersion.Error);
        }

        var worktrees = await RunGitCommandAtPathAsync(repositoryRoot, "worktree list --porcelain", cancellationToken);
        if (!worktrees.Success)
        {
            return new GitRepositoryInventory(repositoryRoot, [], worktrees.Error);
        }

        var parsedWorktrees = ParseWorktreeInfos(worktrees.Output, repositoryRoot);
        var worktreeInfos = await EnrichWorktreeStatusesAsync(parsedWorktrees, cancellationToken);
        return new GitRepositoryInventory(repositoryRoot, worktreeInfos, null);
    }

    public async Task<GitOperationResult> RemoveWorktreeAsync(
        string repositoryRoot,
        string worktreePath,
        bool force,
        CancellationToken cancellationToken = default)
    {
        var args = force
            ? $"worktree remove --force -- \"{worktreePath}\""
            : $"worktree remove -- \"{worktreePath}\"";

        var result = await RunGitCommandAtPathAsync(repositoryRoot, args, cancellationToken);
        return new GitOperationResult(result.Success, result.Output, result.Error);
    }

    public async Task<GitOperationResult> PruneWorktreesAsync(
        string repositoryRoot,
        CancellationToken cancellationToken = default)
    {
        var result = await RunGitCommandAtPathAsync(repositoryRoot, "worktree prune", cancellationToken);
        return new GitOperationResult(result.Success, result.Output, result.Error);
    }

    public async Task<GitOperationResult> DeleteRepositoryDirectoryAsync(
        string repositoryRoot,
        bool force,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(repositoryRoot) || !Directory.Exists(repositoryRoot))
        {
            return new GitOperationResult(false, string.Empty, "Repository directory does not exist.");
        }

        if (!force)
        {
            var status = await RunGitCommandAtPathAsync(repositoryRoot, "status --porcelain", cancellationToken);
            if (!status.Success)
            {
                return new GitOperationResult(false, status.Output, status.Error);
            }

            if (CountStatusLines(status.Output) > 0)
            {
                return new GitOperationResult(false, status.Output, "Repository has outstanding changes. Use force only after verification.");
            }

            var worktrees = await RunGitCommandAtPathAsync(repositoryRoot, "worktree list --porcelain", cancellationToken);
            if (worktrees.Success)
            {
                var parsed = ParseWorktreeInfos(worktrees.Output, repositoryRoot);
                if (parsed.Any(worktree => worktree.IsLinkedWorktree && worktree.Exists))
                {
                    return new GitOperationResult(false, worktrees.Output, "Repository has linked worktrees. Remove linked worktrees first or force deletion.");
                }
            }
        }

        try
        {
            Directory.Delete(repositoryRoot, recursive: true);
            return new GitOperationResult(true, $"Deleted repository directory: {repositoryRoot}", null);
        }
        catch (Exception ex)
        {
            return new GitOperationResult(false, string.Empty, ex.Message);
        }
    }

    private static IReadOnlyList<string> ParseWorktrees(string output)
    {
        var worktrees = new List<string>();
        using var reader = new StringReader(output);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.StartsWith("worktree ", StringComparison.Ordinal))
            {
                worktrees.Add(line["worktree ".Length..].Trim());
            }
        }

        return worktrees;
    }

    private static IReadOnlyList<GitWorktreeInfo> ParseWorktreeInfos(string output, string repositoryRoot)
    {
        var worktrees = new List<GitWorktreeInfo>();

        string? currentPath = null;
        string? currentBranch = null;
        string? currentHead = null;
        var isBare = false;
        var isDetached = false;
        var isLocked = false;
        string? lockReason = null;
        var isPrunable = false;
        string? prunableReason = null;

        void FlushCurrent()
        {
            if (string.IsNullOrWhiteSpace(currentPath))
            {
                return;
            }

            var path = currentPath.Trim();
            worktrees.Add(new GitWorktreeInfo(
                Path: path,
                IsLinkedWorktree: IsLinkedWorktreePath(path, repositoryRoot),
                Branch: currentBranch,
                IsPrimaryBranch: IsPrimaryBranch(currentBranch),
                Head: currentHead,
                IsBare: isBare,
                IsDetached: isDetached,
                IsLocked: isLocked,
                LockReason: lockReason,
                IsPrunable: isPrunable,
                PrunableReason: prunableReason,
                Exists: Directory.Exists(path),
                HasOutstandingChanges: false,
                OutstandingChangeCount: 0,
                LastCommitUtc: null,
                DaysSinceLastCommit: null,
                StatusError: null));

            currentPath = null;
            currentBranch = null;
            currentHead = null;
            isBare = false;
            isDetached = false;
            isLocked = false;
            lockReason = null;
            isPrunable = false;
            prunableReason = null;
        }

        using var reader = new StringReader(output);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                FlushCurrent();
                continue;
            }

            if (line.StartsWith("worktree ", StringComparison.Ordinal))
            {
                FlushCurrent();
                currentPath = line["worktree ".Length..].Trim();
                continue;
            }

            if (line.StartsWith("HEAD ", StringComparison.Ordinal))
            {
                currentHead = line["HEAD ".Length..].Trim();
                continue;
            }

            if (line.StartsWith("branch ", StringComparison.Ordinal))
            {
                currentBranch = NormalizeBranchName(line["branch ".Length..].Trim());
                continue;
            }

            if (line.Equals("bare", StringComparison.Ordinal))
            {
                isBare = true;
                continue;
            }

            if (line.Equals("detached", StringComparison.Ordinal))
            {
                isDetached = true;
                continue;
            }

            if (line.StartsWith("locked", StringComparison.Ordinal))
            {
                isLocked = true;
                lockReason = line.Length > "locked".Length ? line["locked".Length..].Trim() : null;
                continue;
            }

            if (line.StartsWith("prunable", StringComparison.Ordinal))
            {
                isPrunable = true;
                prunableReason = line.Length > "prunable".Length ? line["prunable".Length..].Trim() : null;
            }
        }

        FlushCurrent();
        return worktrees;
    }

    private static async Task<IReadOnlyList<GitWorktreeInfo>> EnrichWorktreeStatusesAsync(
        IReadOnlyList<GitWorktreeInfo> worktrees,
        CancellationToken cancellationToken)
    {
        var enriched = new List<GitWorktreeInfo>(worktrees.Count);

        foreach (var worktree in worktrees)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!worktree.Exists || worktree.IsBare)
            {
                enriched.Add(worktree);
                continue;
            }

            var enrichedWorktree = worktree;

            if (string.IsNullOrWhiteSpace(enrichedWorktree.Branch) && !enrichedWorktree.IsDetached)
            {
                var branchResult = await RunGitCommandAtPathAsync(enrichedWorktree.Path, "branch --show-current", cancellationToken);
                if (branchResult.Success)
                {
                    var branch = NormalizeBranchName(branchResult.Output.Trim());
                    enrichedWorktree = enrichedWorktree with
                    {
                        Branch = string.IsNullOrWhiteSpace(branch) ? null : branch,
                        IsPrimaryBranch = IsPrimaryBranch(branch)
                    };
                }
            }

            var statusResult = await RunGitCommandAtPathAsync(enrichedWorktree.Path, "status --porcelain", cancellationToken);
            if (!statusResult.Success)
            {
                enriched.Add(enrichedWorktree with
                {
                    StatusError = statusResult.Error
                });
                continue;
            }

            var lastCommitResult = await RunGitCommandAtPathAsync(enrichedWorktree.Path, "log -1 --format=%ct", cancellationToken);
            var (lastCommitUtc, daysSinceLastCommit) = ParseLastCommit(lastCommitResult.Output);

            var changeCount = CountStatusLines(statusResult.Output);
            enriched.Add(enrichedWorktree with
            {
                HasOutstandingChanges = changeCount > 0,
                OutstandingChangeCount = changeCount,
                LastCommitUtc = lastCommitUtc,
                DaysSinceLastCommit = daysSinceLastCommit,
                StatusError = null
            });
        }

        return enriched;
    }

    private static int CountStatusLines(string porcelainOutput)
    {
        using var reader = new StringReader(porcelainOutput);
        var count = 0;

        while (reader.ReadLine() is { } line)
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                count++;
            }
        }

        return count;
    }

    private static string? NormalizeBranchName(string? branch)
    {
        if (string.IsNullOrWhiteSpace(branch))
        {
            return null;
        }

        var trimmed = branch.Trim();
        const string prefix = "refs/heads/";
        return trimmed.StartsWith(prefix, StringComparison.Ordinal)
            ? trimmed[prefix.Length..]
            : trimmed;
    }

    private static bool IsPrimaryBranch(string? branch)
    {
        return string.Equals(branch, "main", StringComparison.OrdinalIgnoreCase)
            || string.Equals(branch, "master", StringComparison.OrdinalIgnoreCase);
    }

    private static (DateTimeOffset? LastCommitUtc, int? DaysSinceLastCommit) ParseLastCommit(string output)
    {
        if (!long.TryParse(output.Trim(), out var seconds) || seconds <= 0)
        {
            return (null, null);
        }

        var lastCommitUtc = DateTimeOffset.FromUnixTimeSeconds(seconds);
        var age = DateTimeOffset.UtcNow - lastCommitUtc;
        var days = age.TotalDays < 0 ? 0 : (int)Math.Floor(age.TotalDays);
        return (lastCommitUtc, days);
    }

    private static bool IsLinkedWorktreePath(string path, string repositoryRoot)
    {
        if (string.Equals(path, repositoryRoot, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var gitMarkerPath = Path.Combine(path, ".git");
        if (Directory.Exists(gitMarkerPath))
        {
            return false;
        }

        if (!File.Exists(gitMarkerPath))
        {
            return true;
        }

        try
        {
            var markerText = File.ReadAllText(gitMarkerPath).Trim();
            if (!markerText.StartsWith("gitdir:", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var normalizedMarker = markerText
                .Replace('\\', '/')
                .ToLowerInvariant();

            return normalizedMarker.Contains("/.git/worktrees/", StringComparison.Ordinal);
        }
        catch
        {
            return true;
        }
    }

    private static IReadOnlyList<string> DiscoverRepositoryRoots(
        IReadOnlyList<string> codeRoots,
        int maxDepth,
        CancellationToken cancellationToken)
    {
        var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<(string Path, int Depth)>();

        foreach (var root in codeRoots)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                continue;
            }

            var fullPath = Path.GetFullPath(root);
            if (!Directory.Exists(fullPath))
            {
                continue;
            }

            pending.Push((fullPath, 0));
        }

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (path, depth) = pending.Pop();
            if (depth > maxDepth)
            {
                continue;
            }

            if (HasGitMarker(path))
            {
                if (!IsLinkedWorktreeRoot(path))
                {
                    discovered.Add(path);
                    continue;
                }

                // Linked worktree roots are not treated as top-level repositories,
                // but we still allow scanning children for nested repositories.
            }

            IEnumerable<string> children;
            try
            {
                children = Directory.EnumerateDirectories(path);
            }
            catch
            {
                continue;
            }

            foreach (var child in children)
            {
                var childName = Path.GetFileName(child);
                if (ShouldSkipDirectory(childName))
                {
                    continue;
                }

                pending.Push((child, depth + 1));
            }
        }

        return discovered
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool HasGitMarker(string path)
    {
        var markerPath = Path.Combine(path, ".git");
        return Directory.Exists(markerPath) || File.Exists(markerPath);
    }

    private static bool ShouldSkipDirectory(string name)
    {
        return name.Equals(".git", StringComparison.OrdinalIgnoreCase)
            || name.Equals("node_modules", StringComparison.OrdinalIgnoreCase)
            || name.Equals("bin", StringComparison.OrdinalIgnoreCase)
            || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
            || name.Equals(".cache", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Library", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith(".", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLinkedWorktreeRoot(string path)
    {
        var gitMarkerPath = Path.Combine(path, ".git");
        if (!File.Exists(gitMarkerPath))
        {
            return false;
        }

        try
        {
            var markerText = File.ReadAllText(gitMarkerPath).Trim();
            if (!markerText.StartsWith("gitdir:", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var normalizedMarker = markerText.Replace('\\', '/').ToLowerInvariant();
            return normalizedMarker.Contains("/.git/worktrees/", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<GitCommandResult> RunGitCommandAtPathAsync(string workingDirectory, string args, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory
        };

        try
        {
            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return new GitCommandResult(false, string.Empty, "Unable to start git process.");
            }

            var stdOut = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stdErr = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            var output = await stdOut;
            var error = await stdErr;

            return process.ExitCode == 0
                ? new GitCommandResult(true, output, null)
                : new GitCommandResult(false, output, string.IsNullOrWhiteSpace(error) ? $"git exited with code {process.ExitCode}." : error.Trim());
        }
        catch (Exception ex)
        {
            return new GitCommandResult(false, string.Empty, ex.Message);
        }
    }

    private static async Task<GitCommandResult> RunGitCommandAsync(string args, CancellationToken cancellationToken)
    {
        return await RunGitCommandAtPathAsync(Environment.CurrentDirectory, args, cancellationToken);
    }

    private sealed record GitCommandResult(bool Success, string Output, string? Error);
}
