namespace CodeAgentScrubber.Inventory;

public sealed record InventoryItem(
    string Id,
    InventoryItemKind Kind,
    string Name,
    string Category,
    IReadOnlyList<InventoryLocation> Locations,
    bool CanDeleteConfigArtifact,
    bool CanAttemptUninstall,
    string? Notes = null)
{
    public int FoundCount => Locations.Count(location => location.Exists);

    public bool HasUserOrWorkspaceLocation => Locations.Any(location => location.Origin is InventoryOriginKind.User or InventoryOriginKind.Workspace);

    public bool HasPluginProvidedLocation => Locations.Any(location => location.Origin == InventoryOriginKind.PluginProvided);
}
