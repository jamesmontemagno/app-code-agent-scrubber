namespace CodeAgentScrubber.Copilot;

public sealed record CopilotCleanupPlan(
    string Summary,
    IReadOnlyList<CopilotCleanupAction> Actions,
    string RawResponse);

public sealed record CopilotCleanupAction(
    string Id,
    string Title,
    string Rationale,
    string ActionType,
    string RepositoryRoot,
    string? WorktreePath,
    bool Force);