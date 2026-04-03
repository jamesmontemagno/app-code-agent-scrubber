namespace CodeAgentScrubber.Discovery;

public sealed record ToolDefinition(
    string Name,
    string Description,
    IReadOnlyList<CandidateLocation> CandidateLocations,
    IReadOnlyList<string> ExecutableNames);
