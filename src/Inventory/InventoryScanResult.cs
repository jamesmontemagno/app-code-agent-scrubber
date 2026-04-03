namespace CodeAgentScrubber.Inventory;

public sealed record InventoryScanResult(
    DateTimeOffset ScannedAtUtc,
    IReadOnlyList<string> ScanRoots,
    IReadOnlyList<InventoryItem> Items)
{
    public int TotalItems => Items.Count;

    public int FoundItems => Items.Count(item => item.FoundCount > 0);
}
