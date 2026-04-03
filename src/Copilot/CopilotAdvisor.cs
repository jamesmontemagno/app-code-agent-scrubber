using System.Text;
using CodeAgentScrubber.Discovery;
using CodeAgentScrubber.Git;
using GitHub.Copilot.SDK;

namespace CodeAgentScrubber.Copilot;

public sealed class CopilotAdvisor
{
    public async Task<string> SummarizeAsync(
        IReadOnlyList<ToolScanResult> scanResults,
        GitContext gitContext,
        CancellationToken cancellationToken = default)
    {
        var prompt = BuildPrompt(scanResults, gitContext);

        try
        {
            await using var client = new CopilotClient();
            await using var session = await client.CreateSessionAsync(new SessionConfig
            {
                OnPermissionRequest = PermissionHandler.ApproveAll,
                Model = "gpt-4.1"
            });

            var response = await session.SendAndWaitAsync(new MessageOptions
            {
                Prompt = prompt
            });

            return response?.Data.Content?.Trim() ?? "Copilot returned an empty response.";
        }
        catch (Exception ex)
        {
            return $"Copilot is unavailable right now. Local scan still works. Details: {ex.Message}";
        }
    }

    private static string BuildPrompt(IReadOnlyList<ToolScanResult> scanResults, GitContext gitContext)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Summarize this machine setup for code-agent tooling in concise bullet points.");
        builder.AppendLine("Call out what appears installed, what is missing, and suggested next checks.");
        builder.AppendLine();
        builder.AppendLine("Tool scan:");

        foreach (var result in scanResults)
        {
            builder.AppendLine($"- {result.Tool.Name}: found {result.FoundCount}/{result.Locations.Count}");
            foreach (var location in result.Locations)
            {
                builder.AppendLine($"  - [{location.Kind}] {(location.Exists ? "FOUND" : "MISSING")}: {location.Path}");
            }
        }

        builder.AppendLine();
        builder.AppendLine("Git context:");
        builder.AppendLine($"- Git available: {gitContext.GitAvailable}");
        builder.AppendLine($"- Inside worktree: {gitContext.InsideWorkTree}");
        builder.AppendLine($"- Repository root: {gitContext.RepositoryRoot ?? "(none)"}");

        if (gitContext.WorktreePaths.Count > 0)
        {
            foreach (var worktreePath in gitContext.WorktreePaths)
            {
                builder.AppendLine($"  - Worktree: {worktreePath}");
            }
        }

        if (!string.IsNullOrWhiteSpace(gitContext.ErrorMessage))
        {
            builder.AppendLine($"- Git note: {gitContext.ErrorMessage}");
        }

        return builder.ToString();
    }
}
