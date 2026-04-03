using System.Text.Json;
using System.Text;
using CodeAgentScrubber.Discovery;
using CodeAgentScrubber.Git;
using CodeAgentScrubber.Inventory;
using GitHub.Copilot.SDK;

namespace CodeAgentScrubber.Copilot;

public sealed class CopilotAdvisor
{
    private static readonly JsonDocumentOptions JsonDocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    public async Task<string> SummarizeAsync(
        IReadOnlyList<ToolScanResult> scanResults,
        GitContext gitContext,
        string model,
        CancellationToken cancellationToken = default)
    {
        var prompt = BuildPrompt(scanResults, gitContext);

        try
        {
            await using var client = new CopilotClient();
            await using var session = await CreateSessionAsync(client, model, cancellationToken);

            var response = await session.SendAndWaitAsync(new MessageOptions
            {
                Prompt = prompt
            });

            return response?.Data.Content?.Trim() ?? "Copilot returned an empty response.";
        }
        catch (Exception ex)
        {
            return BuildCopilotUnavailableMessage(ex);
        }
    }

    public async Task<string> AnalyzeCleanupAsync(
        IReadOnlyList<GitRepositoryInventory> repositoryInventories,
        string? cleanupContextNote,
        int linkedWorktreeCleanupDays,
        int repositoryCleanupDays,
        string model,
        CancellationToken cancellationToken = default)
    {
        var prompt = BuildCleanupPrompt(repositoryInventories, cleanupContextNote, linkedWorktreeCleanupDays, repositoryCleanupDays);

        try
        {
            await using var client = new CopilotClient();
            await using var session = await CreateSessionAsync(client, model, cancellationToken);

            var response = await session.SendAndWaitAsync(new MessageOptions
            {
                Prompt = prompt
            });

            return response?.Data.Content?.Trim() ?? "Copilot returned an empty response.";
        }
        catch (Exception ex)
        {
            return BuildCopilotUnavailableMessage(ex);
        }
    }

    public async Task<CopilotCleanupPlan> RecommendCleanupActionsAsync(
        IReadOnlyList<GitRepositoryInventory> repositoryInventories,
        string? cleanupContextNote,
        int linkedWorktreeCleanupDays,
        int repositoryCleanupDays,
        string model,
        CancellationToken cancellationToken = default)
    {
        var prompt = BuildCleanupActionPrompt(repositoryInventories, cleanupContextNote, linkedWorktreeCleanupDays, repositoryCleanupDays);

        try
        {
            await using var client = new CopilotClient();
            await using var session = await CreateSessionAsync(client, model, cancellationToken);

            var response = await session.SendAndWaitAsync(new MessageOptions
            {
                Prompt = prompt
            });

            var content = response?.Data.Content?.Trim();
            if (string.IsNullOrWhiteSpace(content))
            {
                return BuildFallbackPlan(
                    repositoryInventories,
                    linkedWorktreeCleanupDays,
                    repositoryCleanupDays,
                    "Copilot returned an empty checklist response; generated local recommendations.",
                    string.Empty);
            }

            var parsed = ParseCleanupPlan(content);
            if (parsed.Actions.Count > 0)
            {
                return parsed;
            }

            var repairResponse = await session.SendAndWaitAsync(new MessageOptions
            {
                Prompt = BuildCleanupActionRepairPrompt(content)
            });

            var repairedContent = repairResponse?.Data.Content?.Trim();
            if (!string.IsNullOrWhiteSpace(repairedContent))
            {
                var repairedParsed = ParseCleanupPlan(repairedContent);
                if (repairedParsed.Actions.Count > 0)
                {
                    return repairedParsed;
                }
            }

            return BuildFallbackPlan(
                repositoryInventories,
                linkedWorktreeCleanupDays,
                repositoryCleanupDays,
                "Copilot checklist parsing returned no executable actions; generated local recommendations.",
                content);
        }
        catch (Exception ex)
        {
            return BuildFallbackPlan(
                repositoryInventories,
                linkedWorktreeCleanupDays,
                repositoryCleanupDays,
                $"{BuildCopilotUnavailableMessage(ex)} Generated local recommendations.",
                ex.Message);
        }
    }

        public async Task<string> AnalyzeInventoryAsync(
            InventoryScanResult inventoryScan,
            string model,
            CancellationToken cancellationToken = default)
        {
            var prompt = BuildInventoryPrompt(inventoryScan);

            try
            {
                await using var client = new CopilotClient();
                await using var session = await CreateSessionAsync(client, model, cancellationToken);

                var response = await session.SendAndWaitAsync(new MessageOptions
                {
                    Prompt = prompt
                });

                return response?.Data.Content?.Trim() ?? "Copilot returned an empty response.";
            }
            catch (Exception ex)
            {
                return BuildCopilotUnavailableMessage(ex);
            }
        }

    private static async Task<CopilotSession> CreateSessionAsync(CopilotClient client, string model, CancellationToken cancellationToken)
    {
        var selectedModel = string.IsNullOrWhiteSpace(model)
            ? "gpt-5"
            : model.Trim();

        return await client.CreateSessionAsync(new SessionConfig
        {
            OnPermissionRequest = PermissionHandler.ApproveAll,
            Model = selectedModel
        }, cancellationToken);
    }

    private static string BuildCopilotUnavailableMessage(Exception ex)
    {
        var detail = ex.Message;
        var lowered = detail.ToLowerInvariant();

        if (lowered.Contains("copilot") && (lowered.Contains("not found") || lowered.Contains("no such file") || lowered.Contains("enoent")))
        {
            return $"Copilot CLI is not installed or not available in PATH. Local scan still works. Details: {detail}";
        }

        if (lowered.Contains("not authenticated") || lowered.Contains("auth"))
        {
            return $"Copilot authentication is required. Run 'copilot auth login' and retry. Local scan still works. Details: {detail}";
        }

        return $"Copilot is unavailable right now. Local scan still works. Details: {detail}";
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

    private static string BuildCleanupPrompt(
        IReadOnlyList<GitRepositoryInventory> repositoryInventories,
        string? cleanupContextNote,
        int linkedWorktreeCleanupDays,
        int repositoryCleanupDays)
    {
        var builder = new StringBuilder();
        builder.AppendLine("You are helping evaluate git repositories and worktrees for cleanup.");
        builder.AppendLine("Prioritize safety. Do not suggest deleting anything uncertain.");
        builder.AppendLine($"Treat linked worktrees older than {linkedWorktreeCleanupDays} days with no outstanding changes as strong cleanup candidates.");
        builder.AppendLine("When linked worktrees have no active changes, include prune/remove suggestions when appropriate.");
        builder.AppendLine($"Treat repositories older than {repositoryCleanupDays} days with no outstanding changes and no active linked worktrees as optional delete candidates.");
        builder.AppendLine("Call out worktrees on non-primary branches (not main/master) and explain why they may need review before cleanup.");
        builder.AppendLine("Respond with concise bullets grouped by: likely safe cleanup, review manually, and keep.");
        builder.AppendLine();

        if (!string.IsNullOrWhiteSpace(cleanupContextNote))
        {
            builder.AppendLine("User note:");
            builder.AppendLine(cleanupContextNote);
            builder.AppendLine();
        }

        if (repositoryInventories.Count == 0)
        {
            builder.AppendLine("No repositories were discovered.");
            return builder.ToString();
        }

        builder.AppendLine("Repository inventory:");

        foreach (var repository in repositoryInventories)
        {
            builder.AppendLine($"- Repository: {repository.RepositoryRoot}");

            if (!string.IsNullOrWhiteSpace(repository.ErrorMessage))
            {
                builder.AppendLine($"  - Error: {repository.ErrorMessage}");
                continue;
            }

            if (repository.Worktrees.Count == 0)
            {
                builder.AppendLine("  - Worktrees: none");
                continue;
            }

            foreach (var worktree in repository.Worktrees)
            {
                builder.AppendLine(
                    $"  - Worktree: {worktree.Path}; branch={worktree.Branch ?? "detached"}; "
                    + $"isPrimaryBranch={worktree.IsPrimaryBranch}; isLinkedWorktree={worktree.IsLinkedWorktree}; exists={worktree.Exists}; detached={worktree.IsDetached}; "
                    + $"locked={worktree.IsLocked}; prunable={worktree.IsPrunable}; "
                    + $"hasOutstandingChanges={worktree.HasOutstandingChanges}; outstandingChangeCount={worktree.OutstandingChangeCount}; "
                    + $"lastCommitUtc={worktree.LastCommitUtc?.ToString("u") ?? "unknown"}; daysSinceLastCommit={worktree.DaysSinceLastCommit?.ToString() ?? "unknown"}; "
                    + $"statusError={worktree.StatusError ?? "none"}");
            }
        }

        builder.AppendLine();
        builder.AppendLine("Include an explicit short caution section about manual verification before deletion.");

        return builder.ToString();
    }

    private static string BuildCleanupActionPrompt(
        IReadOnlyList<GitRepositoryInventory> repositoryInventories,
        string? cleanupContextNote,
        int linkedWorktreeCleanupDays,
        int repositoryCleanupDays)
    {
        var builder = new StringBuilder();
        builder.AppendLine("You are helping evaluate git repositories and worktrees for cleanup and proposing executable actions.");
        builder.AppendLine("Return ONLY valid JSON in this exact shape:");
        builder.AppendLine("{");
        builder.AppendLine("  \"summary\": \"string\",");
        builder.AppendLine("  \"actions\": [");
        builder.AppendLine("    {");
        builder.AppendLine("      \"id\": \"string\",");
        builder.AppendLine("      \"title\": \"string\",");
        builder.AppendLine("      \"rationale\": \"string\",");
        builder.AppendLine("      \"actionType\": \"prune-worktrees|remove-worktree|delete-repository\",");
        builder.AppendLine("      \"repositoryRoot\": \"absolute path\",");
        builder.AppendLine("      \"worktreePath\": \"absolute path or null\",");
        builder.AppendLine("      \"force\": true|false");
        builder.AppendLine("    }");
        builder.AppendLine("  ]");
        builder.AppendLine("}");
        builder.AppendLine("Do not include markdown fences, prose outside JSON, or unsupported actions.");
        builder.AppendLine("Only propose actions that appear safe from provided metadata.");
        builder.AppendLine($"Prefer prune-worktrees for stale/prunable entries and linked worktrees with no active changes, especially at or beyond {linkedWorktreeCleanupDays} days old.");
        builder.AppendLine($"When repositories are old (at least {repositoryCleanupDays} days) and clean with no outstanding changes and no active linked worktrees, include delete-repository as an optional recommendation.");
        builder.AppendLine("For delete-repository actions, set worktreePath to null and force to false unless metadata strongly indicates safe deletion.");
        builder.AppendLine();

        if (!string.IsNullOrWhiteSpace(cleanupContextNote))
        {
            builder.AppendLine("User note:");
            builder.AppendLine(cleanupContextNote);
            builder.AppendLine();
        }

        builder.AppendLine("Repository inventory:");
        AppendRepositoryInventory(builder, repositoryInventories);

        return builder.ToString();
    }

    private static string BuildInventoryPrompt(InventoryScanResult inventoryScan)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Review this machine setup inventory and provide concise recommendations.");
        builder.AppendLine("Focus on duplicate configuration, conflicting tool setups, stale/orphaned files, and safe cleanup opportunities.");
        builder.AppendLine("Respond with sections: high-confidence cleanup now, review manually, and keep as-is.");
        builder.AppendLine();
        builder.AppendLine($"Scanned at UTC: {inventoryScan.ScannedAtUtc:u}");
        builder.AppendLine($"Scan roots: {inventoryScan.ScanRoots.Count}");
        builder.AppendLine($"Total items: {inventoryScan.TotalItems}");
        builder.AppendLine();
        builder.AppendLine("Inventory items:");

        foreach (var item in inventoryScan.Items)
        {
            builder.AppendLine($"- itemId={item.Id}; kind={item.Kind}; name={item.Name}; category={item.Category}; found={item.FoundCount}/{item.Locations.Count}; canDeleteConfigArtifact={item.CanDeleteConfigArtifact}; canAttemptUninstall={item.CanAttemptUninstall}");
            foreach (var location in item.Locations)
            {
                builder.AppendLine($"  - path={location.Path}; exists={location.Exists}; isDirectory={location.IsDirectory}; source={location.Source}; details={location.Details ?? "none"}");
            }
        }

        builder.AppendLine();
        builder.AppendLine("Do not invent files or commands not present in the inventory.");
        return builder.ToString();
    }

    private static string BuildCleanupActionRepairPrompt(string previousResponse)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Convert the previous response into valid JSON only.");
        builder.AppendLine("Use this exact schema:");
        builder.AppendLine("{");
        builder.AppendLine("  \"summary\": \"string\",");
        builder.AppendLine("  \"actions\": [");
        builder.AppendLine("    {");
        builder.AppendLine("      \"id\": \"string\",");
        builder.AppendLine("      \"title\": \"string\",");
        builder.AppendLine("      \"rationale\": \"string\",");
        builder.AppendLine("      \"actionType\": \"prune-worktrees|remove-worktree|delete-repository\",");
        builder.AppendLine("      \"repositoryRoot\": \"absolute path\",");
        builder.AppendLine("      \"worktreePath\": \"absolute path or null\",");
        builder.AppendLine("      \"force\": true|false");
        builder.AppendLine("    }");
        builder.AppendLine("  ]");
        builder.AppendLine("}");
        builder.AppendLine("If you cannot infer an action, return an empty actions array.");
        builder.AppendLine();
        builder.AppendLine("Previous response:");
        builder.AppendLine(previousResponse);
        return builder.ToString();
    }

    private static void AppendRepositoryInventory(StringBuilder builder, IReadOnlyList<GitRepositoryInventory> repositoryInventories)
    {
        if (repositoryInventories.Count == 0)
        {
            builder.AppendLine("No repositories were discovered.");
            return;
        }

        foreach (var repository in repositoryInventories)
        {
            builder.AppendLine($"- Repository: {repository.RepositoryRoot}");

            if (!string.IsNullOrWhiteSpace(repository.ErrorMessage))
            {
                builder.AppendLine($"  - Error: {repository.ErrorMessage}");
                continue;
            }

            if (repository.Worktrees.Count == 0)
            {
                builder.AppendLine("  - Worktrees: none");
                continue;
            }

            foreach (var worktree in repository.Worktrees)
            {
                builder.AppendLine(
                    $"  - Worktree: {worktree.Path}; branch={worktree.Branch ?? "detached"}; "
                    + $"isPrimaryBranch={worktree.IsPrimaryBranch}; isLinkedWorktree={worktree.IsLinkedWorktree}; exists={worktree.Exists}; detached={worktree.IsDetached}; "
                    + $"locked={worktree.IsLocked}; prunable={worktree.IsPrunable}; "
                    + $"hasOutstandingChanges={worktree.HasOutstandingChanges}; outstandingChangeCount={worktree.OutstandingChangeCount}; "
                    + $"lastCommitUtc={worktree.LastCommitUtc?.ToString("u") ?? "unknown"}; daysSinceLastCommit={worktree.DaysSinceLastCommit?.ToString() ?? "unknown"}; "
                    + $"statusError={worktree.StatusError ?? "none"}");
            }
        }
    }

    private static CopilotCleanupPlan ParseCleanupPlan(string content)
    {
        var json = ExtractJsonObject(content);
        try
        {
            using var doc = JsonDocument.Parse(json, JsonDocumentOptions);
            var root = doc.RootElement;

            var summary = root.TryGetProperty("summary", out var summaryElement)
                ? summaryElement.GetString() ?? "No summary provided."
                : "No summary provided.";

            var actions = new List<CopilotCleanupAction>();
            if (root.TryGetProperty("actions", out var actionsElement) && actionsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in actionsElement.EnumerateArray())
                {
                    var actionType = CanonicalizeActionType(GetString(item, "actionType"), GetString(item, "title"), GetString(item, "rationale"));
                    if (actionType is null)
                    {
                        continue;
                    }

                    var repoRoot = GetString(item, "repositoryRoot");
                    if (string.IsNullOrWhiteSpace(repoRoot))
                    {
                        continue;
                    }

                    actions.Add(new CopilotCleanupAction(
                        Id: GetString(item, "id") ?? Guid.NewGuid().ToString("N"),
                        Title: GetString(item, "title") ?? actionType,
                        Rationale: GetString(item, "rationale") ?? "No rationale provided.",
                        ActionType: actionType,
                        RepositoryRoot: repoRoot,
                        WorktreePath: GetString(item, "worktreePath"),
                        Force: GetBool(item, "force") ?? false));
                }
            }

            return new CopilotCleanupPlan(summary, actions, content);
        }
        catch
        {
            return new CopilotCleanupPlan("Copilot returned non-JSON cleanup output.", [], content);
        }
    }

    private static string? CanonicalizeActionType(string? actionType, string? title, string? rationale)
    {
        var candidate = (actionType ?? string.Empty).Trim().ToLowerInvariant();
        candidate = candidate.Replace("_", "-").Replace(" ", "-");

        if (candidate is "prune-worktrees" or "prune-worktree" or "prune")
        {
            return "prune-worktrees";
        }

        if (candidate is "remove-worktree" or "delete-worktree" or "remove")
        {
            return "remove-worktree";
        }

        if (candidate is "delete-repository" or "remove-repository" or "delete-repo" or "remove-repo")
        {
            return "delete-repository";
        }

        var combined = $"{title} {rationale}".ToLowerInvariant();
        if (combined.Contains("prune", StringComparison.Ordinal))
        {
            return "prune-worktrees";
        }

        if (combined.Contains("remove worktree", StringComparison.Ordinal)
            || combined.Contains("delete worktree", StringComparison.Ordinal))
        {
            return "remove-worktree";
        }

        if (combined.Contains("delete repository", StringComparison.Ordinal)
            || combined.Contains("delete repo", StringComparison.Ordinal)
            || combined.Contains("remove repository", StringComparison.Ordinal)
            || combined.Contains("remove repo", StringComparison.Ordinal))
        {
            return "delete-repository";
        }

        return null;
    }

    private static CopilotCleanupPlan BuildFallbackPlan(
        IReadOnlyList<GitRepositoryInventory> repositoryInventories,
        int linkedWorktreeCleanupDays,
        int repositoryCleanupDays,
        string summary,
        string rawResponse)
    {
        var actions = new List<CopilotCleanupAction>();

        foreach (var repository in repositoryInventories)
        {
            if (!string.IsNullOrWhiteSpace(repository.ErrorMessage))
            {
                continue;
            }

            var hasLiveLinked = repository.Worktrees.Any(worktree => worktree.IsLinkedWorktree && worktree.Exists);
            var allClean = repository.Worktrees
                .Where(worktree => worktree.Exists)
                .All(worktree => !worktree.HasOutstandingChanges && string.IsNullOrWhiteSpace(worktree.StatusError));
            var maxAge = repository.Worktrees
                .Where(worktree => worktree.DaysSinceLastCommit.HasValue)
                .Select(worktree => worktree.DaysSinceLastCommit!.Value)
                .DefaultIfEmpty(0)
                .Max();

            if (repository.Worktrees.Any(worktree => worktree.IsPrunable)
                || repository.Worktrees.Any(worktree => worktree.IsLinkedWorktree && !worktree.Exists))
            {
                actions.Add(new CopilotCleanupAction(
                    Id: Guid.NewGuid().ToString("N"),
                    Title: "Prune stale worktree records",
                    Rationale: "Repository contains prunable or missing linked worktree entries.",
                    ActionType: "prune-worktrees",
                    RepositoryRoot: repository.RepositoryRoot,
                    WorktreePath: null,
                    Force: false));
            }

            foreach (var worktree in repository.Worktrees.Where(worktree => worktree.IsLinkedWorktree && worktree.Exists))
            {
                var oldAndClean = !worktree.HasOutstandingChanges
                    && string.IsNullOrWhiteSpace(worktree.StatusError)
                    && (worktree.DaysSinceLastCommit ?? 0) >= linkedWorktreeCleanupDays;

                if (oldAndClean)
                {
                    actions.Add(new CopilotCleanupAction(
                        Id: Guid.NewGuid().ToString("N"),
                        Title: $"Remove linked worktree {worktree.Path}",
                        Rationale: "Linked worktree appears old and clean with no outstanding changes.",
                        ActionType: "remove-worktree",
                        RepositoryRoot: repository.RepositoryRoot,
                        WorktreePath: worktree.Path,
                        Force: false));
                }
            }

            var defaultWorktree = repository.Worktrees.FirstOrDefault(worktree => !worktree.IsLinkedWorktree && worktree.Exists);
            if (defaultWorktree is not null
                && !hasLiveLinked
                && allClean
                && maxAge >= repositoryCleanupDays)
            {
                actions.Add(new CopilotCleanupAction(
                    Id: Guid.NewGuid().ToString("N"),
                    Title: $"Delete old repository {repository.RepositoryRoot}",
                    Rationale: "Repository appears old, clean, and without active linked worktrees.",
                    ActionType: "delete-repository",
                    RepositoryRoot: repository.RepositoryRoot,
                    WorktreePath: null,
                    Force: false));
            }
        }

        return new CopilotCleanupPlan(summary, actions, rawResponse);
    }

    private static string ExtractJsonObject(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstBrace = trimmed.IndexOf('{');
            var lastBrace = trimmed.LastIndexOf('}');
            if (firstBrace >= 0 && lastBrace > firstBrace)
            {
                return trimmed[firstBrace..(lastBrace + 1)];
            }
        }

        return trimmed;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        if (element.TryGetProperty(propertyName, out value) && value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return null;
    }

    private static bool? GetBool(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }
}
