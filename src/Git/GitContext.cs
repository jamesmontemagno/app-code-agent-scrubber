namespace CodeAgentScrubber.Git;

public sealed record GitContext(
    bool GitAvailable,
    bool InsideWorkTree,
    string? RepositoryRoot,
    IReadOnlyList<string> WorktreePaths,
    string? ErrorMessage);
