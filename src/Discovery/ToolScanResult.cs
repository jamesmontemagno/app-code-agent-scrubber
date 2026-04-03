namespace CodeAgentScrubber.Discovery;

public sealed record ToolScanResult(
    ToolDefinition Tool,
    IReadOnlyList<ToolLocation> Locations)
{
    public int FoundCount => Locations.Count(location => location.Exists);
}
