using System.Text.Json;
using CodeAgentScrubber.Config;
using CodeAgentScrubber.Discovery;

namespace CodeAgentScrubber.Inventory;

public sealed class InventoryDiscoveryService
{
    private sealed record InventoryScanRoot(string Path, string Source, InventoryOriginKind Origin);

    private static readonly string[] AgentFileSuffixes =
    [
        ".agent.md",
        ".instructions.md",
        ".prompt.md"
    ];

    private static readonly string[] KnownConfigFileNames =
    [
        "copilot-instructions.md",
        "AGENTS.md",
        "SKILL.md"
    ];

    private readonly ToolDiscoveryService _toolDiscoveryService;

    public InventoryDiscoveryService(ToolDiscoveryService toolDiscoveryService)
    {
        _toolDiscoveryService = toolDiscoveryService;
    }

    public async Task<InventoryScanResult> ScanAsync(
        AppSettings settings,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        progress?.Report("Scanning known tools and editors...");
        var items = new List<InventoryItem>();
        var toolResults = await _toolDiscoveryService.ScanKnownToolsAsync(cancellationToken);

        items.AddRange(MapTools(toolResults));

        progress?.Report("Resolving inventory scan roots...");
        var scanRoots = BuildScanRoots(settings);

        progress?.Report($"Scanning configuration artifacts across {scanRoots.Count} root(s)...");
        var discoveredConfigItems = ScanConfigurationArtifacts(
            scanRoots,
            settings.Inventory.MaxFileScanDepth,
            progress,
            cancellationToken);

        items.AddRange(discoveredConfigItems);

        progress?.Report("Finalizing inventory results...");
        var ordered = items
            .OrderBy(item => item.Kind)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new InventoryScanResult(DateTimeOffset.UtcNow, scanRoots.Select(root => root.Path).ToList(), ordered);
    }

    private static IReadOnlyList<InventoryScanRoot> BuildScanRoots(AppSettings settings)
    {
        var roots = new List<InventoryScanRoot>();

        if (settings.Inventory.IncludeConfigurationRoots)
        {
            if (settings.ConfigurationScan.IncludeDefaultRoots)
            {
                roots.AddRange(AppSettings
                    .BuildDefaultConfigurationScanRoots()
                    .Select(path => new InventoryScanRoot(path, "configuration-default", ClassifyOrigin(path, settings.CodeRoots))));
            }

            roots.AddRange(settings.ConfigurationScan.AdditionalRoots
                .Select(path => new InventoryScanRoot(path, "configuration-custom", ClassifyOrigin(path, settings.CodeRoots))));
        }

        if (settings.Inventory.IncludeCodeRoots)
        {
            roots.AddRange(settings.CodeRoots
                .Select(path => new InventoryScanRoot(path, "repository-root", InventoryOriginKind.Workspace)));
        }

        roots.AddRange(settings.Inventory.AdditionalRoots
            .Select(path => new InventoryScanRoot(path, "inventory-custom", ClassifyOrigin(path, settings.CodeRoots))));

        return roots
            .Where(root => !string.IsNullOrWhiteSpace(root.Path))
            .Select(root => root with { Path = Path.GetFullPath(root.Path) })
            .GroupBy(root => root.Path, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToList();
    }

    private static IReadOnlyList<InventoryItem> MapTools(IReadOnlyList<ToolScanResult> toolResults)
    {
        return toolResults
            .Select(result => new InventoryItem(
                Id: $"tool::{result.Tool.Name}",
                Kind: InventoryItemKind.EditorOrTool,
                Name: result.Tool.Name,
                Category: "Tool",
                Locations: result.Locations
                    .Select(location => new InventoryLocation(
                        location.Path,
                        location.Source,
                        location.Source.Equals("path", StringComparison.OrdinalIgnoreCase)
                            ? InventoryOriginKind.System
                            : InventoryOriginKind.User,
                        location.Exists,
                        Directory.Exists(location.Path),
                        location.Kind.ToString()))
                    .ToList(),
                CanDeleteConfigArtifact: false,
                CanAttemptUninstall: true,
                Notes: result.Tool.Description))
            .ToList();
    }

    private static IReadOnlyList<InventoryItem> ScanConfigurationArtifacts(
        IReadOnlyList<InventoryScanRoot> roots,
        int maxDepth,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var byKey = new Dictionary<string, InventoryItem>(StringComparer.OrdinalIgnoreCase);

        var rootIndex = 0;
        foreach (var root in roots)
        {
            rootIndex++;
            cancellationToken.ThrowIfCancellationRequested();

            progress?.Report($"Scanning root {rootIndex}/{roots.Count}: {BuildStatusRootLabel(root.Path)} ({root.Source})");

            if (!Directory.Exists(root.Path))
            {
                continue;
            }

            foreach (var filePath in EnumerateFiles(root.Path, maxDepth, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var item = ClassifyFile(filePath, root.Source, root.Origin);
                if (item is null)
                {
                    continue;
                }

                if (byKey.TryGetValue(item.Id, out var existing))
                {
                    var merged = existing with
                    {
                        Locations = existing.Locations
                            .Concat(item.Locations)
                            .GroupBy(location => location.Path, StringComparer.OrdinalIgnoreCase)
                            .Select(group => group.First())
                            .ToList()
                    };

                    byKey[item.Id] = merged;
                    continue;
                }

                byKey[item.Id] = item;
            }
        }

        return byKey.Values.ToList();
    }

    private static string BuildStatusRootLabel(string root)
    {
        var trimmed = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var leaf = Path.GetFileName(trimmed);

        if (!string.IsNullOrWhiteSpace(leaf))
        {
            return leaf;
        }

        return root;
    }

    private static InventoryItem? ClassifyFile(string filePath, string source, InventoryOriginKind origin)
    {
        var fileName = Path.GetFileName(filePath);
        var extension = Path.GetExtension(filePath);

        var location = new InventoryLocation(filePath, source, origin, true, false);

        if (fileName.Equals("SKILL.md", StringComparison.OrdinalIgnoreCase))
        {
            var skillFolder = Path.GetFileName(Path.GetDirectoryName(filePath) ?? string.Empty);
            var skillName = string.IsNullOrWhiteSpace(skillFolder) ? fileName : skillFolder;

            return new InventoryItem(
                Id: $"skill::{filePath}",
                Kind: InventoryItemKind.Skill,
                Name: skillName,
                Category: "Skill",
                Locations: [location],
                CanDeleteConfigArtifact: true,
                CanAttemptUninstall: false,
                Notes: "Skill definition file");
        }

        if (AgentFileSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
        {
            return new InventoryItem(
                Id: $"agent::{filePath}",
                Kind: InventoryItemKind.Agent,
                Name: fileName,
                Category: "Agent customization",
                Locations: [location],
                CanDeleteConfigArtifact: true,
                CanAttemptUninstall: false,
                Notes: "Agent/prompt/instruction customization file");
        }

        if (KnownConfigFileNames.Any(knownName => fileName.Equals(knownName, StringComparison.OrdinalIgnoreCase)))
        {
            return new InventoryItem(
                Id: $"config::{filePath}",
                Kind: InventoryItemKind.WorkspaceConfiguration,
                Name: fileName,
                Category: "Workspace configuration",
                Locations: [location],
                CanDeleteConfigArtifact: true,
                CanAttemptUninstall: false,
                Notes: "Configuration file");
        }

        if (extension.Equals(".json", StringComparison.OrdinalIgnoreCase)
            && TryReadMcpConfiguration(filePath, out var details))
        {
            return new InventoryItem(
                Id: $"mcp::{filePath}",
                Kind: InventoryItemKind.McpConfiguration,
                Name: fileName,
                Category: "MCP configuration",
                Locations: [location with { Details = details }],
                CanDeleteConfigArtifact: true,
                CanAttemptUninstall: false,
                Notes: "Detected MCP configuration content");
        }

        return null;
    }

    private static bool TryReadMcpConfiguration(string filePath, out string details)
    {
        details = string.Empty;

        string raw;
        try
        {
            raw = File.ReadAllText(filePath);
        }
        catch
        {
            return false;
        }

        if (!raw.Contains("mcp", StringComparison.OrdinalIgnoreCase)
            && !raw.Contains("mcpServers", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (root.TryGetProperty("mcpServers", out var servers) && servers.ValueKind == JsonValueKind.Object)
            {
                details = $"mcpServers: {servers.EnumerateObject().Count()}";
                return true;
            }

            if (root.TryGetProperty("mcp", out var mcp) && mcp.ValueKind == JsonValueKind.Object)
            {
                details = "mcp object detected";
                return true;
            }
        }
        catch
        {
            // Fall back to substring-only detection for malformed JSON.
            details = "mcp marker detected";
            return true;
        }

        return false;
    }

    private static IEnumerable<string> EnumerateFiles(string root, int maxDepth, CancellationToken cancellationToken)
    {
        var pending = new Queue<(string Path, int Depth)>();
        pending.Enqueue((root, 0));

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (current, depth) = pending.Dequeue();

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(current);
            }
            catch
            {
                continue;
            }

            foreach (var file in files)
            {
                yield return file;
            }

            if (depth >= maxDepth)
            {
                continue;
            }

            IEnumerable<string> subdirectories;
            try
            {
                subdirectories = Directory.EnumerateDirectories(current);
            }
            catch
            {
                continue;
            }

            foreach (var subdirectory in subdirectories)
            {
                pending.Enqueue((subdirectory, depth + 1));
            }
        }
    }

    private static InventoryOriginKind ClassifyOrigin(string path, IReadOnlyList<string> codeRoots)
    {
        var fullPath = Path.GetFullPath(path);

        if (IsUnderAnyRoot(fullPath, codeRoots))
        {
            return InventoryOriginKind.Workspace;
        }

        var normalized = fullPath.Replace('\\', '/').ToLowerInvariant();
        if (normalized.Contains("/.vscode/extensions")
            || normalized.Contains("/.vscode-insiders/extensions")
            || normalized.Contains("/.cursor/extensions")
            || normalized.Contains("/agent-plugins"))
        {
            return InventoryOriginKind.PluginProvided;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            .Replace('\\', '/')
            .ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(home) && normalized.StartsWith(home, StringComparison.Ordinal))
        {
            return InventoryOriginKind.User;
        }

        return InventoryOriginKind.System;
    }

    private static bool IsUnderAnyRoot(string path, IReadOnlyList<string> roots)
    {
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                continue;
            }

            var fullRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (path.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)
                || string.Equals(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), fullRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
