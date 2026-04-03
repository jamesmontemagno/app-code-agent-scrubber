namespace CodeAgentScrubber.Discovery;

public sealed class ToolDiscoveryService
{
    private readonly ToolCatalog _catalog;

    public ToolDiscoveryService(ToolCatalog catalog)
    {
        _catalog = catalog;
    }

    public Task<IReadOnlyList<ToolScanResult>> ScanKnownToolsAsync(CancellationToken cancellationToken = default)
    {
        var results = new List<ToolScanResult>();

        foreach (var tool in _catalog.GetDefinitions())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var locations = new List<ToolLocation>();

            foreach (var candidate in tool.CandidateLocations)
            {
                var exists = File.Exists(candidate.Path) || Directory.Exists(candidate.Path);
                locations.Add(new ToolLocation(tool.Name, candidate.Kind, candidate.Path, exists, "catalog"));
            }

            foreach (var executableName in tool.ExecutableNames)
            {
                foreach (var executablePath in ResolveExecutables(executableName))
                {
                    var exists = File.Exists(executablePath);
                    locations.Add(new ToolLocation(tool.Name, LocationKind.Executable, executablePath, exists, "path"));
                }
            }

            results.Add(new ToolScanResult(tool, locations
                .GroupBy(location => location.Path, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(location => location.Exists ? 0 : 1)
                .ThenBy(location => location.Path, StringComparer.OrdinalIgnoreCase)
                .ToList()));
        }

        return Task.FromResult<IReadOnlyList<ToolScanResult>>(results);
    }

    private static IReadOnlyList<string> ResolveExecutables(string executableName)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            return [];
        }

        var suffixes = OperatingSystem.IsWindows()
            ? new[] { ".exe", ".cmd", ".bat", string.Empty }
            : new[] { string.Empty };

        var results = new List<string>();

        foreach (var segment in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (var suffix in suffixes)
            {
                var candidate = Path.Combine(segment, executableName + suffix);
                if (File.Exists(candidate))
                {
                    results.Add(candidate);
                }
            }
        }

        return results;
    }
}
