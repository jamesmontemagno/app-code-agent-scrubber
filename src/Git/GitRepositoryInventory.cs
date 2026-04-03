namespace CodeAgentScrubber.Git;

public sealed record GitRepositoryInventory(
    string RepositoryRoot,
    IReadOnlyList<GitWorktreeInfo> Worktrees,
    string? ErrorMessage);

public sealed record GitWorktreeInfo(
    string Path,
    bool IsLinkedWorktree,
    string? Branch,
    bool IsPrimaryBranch,
    string? Head,
    bool IsBare,
    bool IsDetached,
    bool IsLocked,
    string? LockReason,
    bool IsPrunable,
    string? PrunableReason,
    bool Exists,
    bool HasOutstandingChanges,
    int OutstandingChangeCount,
    DateTimeOffset? LastCommitUtc,
    int? DaysSinceLastCommit,
    string? StatusError);

public sealed record GitOperationResult(
    bool Success,
    string Output,
    string? Error);