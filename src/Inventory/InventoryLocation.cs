namespace CodeAgentScrubber.Inventory;

public sealed record InventoryLocation(
    string Path,
    string Source,
    InventoryOriginKind Origin,
    bool Exists,
    bool IsDirectory,
    string? Details = null);
