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

        return new GitContext(
            GitAvailable: true,
            InsideWorkTree: true,
            RepositoryRoot: repoRoot.Success ? repoRoot.Output.Trim() : null,
            WorktreePaths: ParseWorktrees(worktrees.Output),
            ErrorMessage: worktrees.Success ? null : worktrees.Error);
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

    private static async Task<GitCommandResult> RunGitCommandAsync(string args, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Environment.CurrentDirectory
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

    private sealed record GitCommandResult(bool Success, string Output, string? Error);
}
