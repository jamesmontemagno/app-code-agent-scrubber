namespace CodeAgentScrubber.Discovery;

public sealed record ToolLocation(
    string ToolName,
    LocationKind Kind,
    string Path,
    bool Exists,
    string Source);
