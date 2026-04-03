namespace CodeAgentScrubber.Config;

public sealed record AppSettings(
    IReadOnlyList<string> CodeRoots,
    ConfigurationScanSettings ConfigurationScan,
    InventoryScanSettings Inventory,
    string? CleanupContextNote,
    int MaxScanDepth,
    int LinkedWorktreeCleanupDays,
    int RepositoryCleanupDays,
    CopilotSettings Copilot)
{
    public static AppSettings CreateDefault() => new(
        CodeRoots: BuildDefaultCodeRoots(),
        ConfigurationScan: ConfigurationScanSettings.CreateDefault(),
        Inventory: InventoryScanSettings.CreateDefault(),
        CleanupContextNote: null,
        MaxScanDepth: 5,
        LinkedWorktreeCleanupDays: 30,
        RepositoryCleanupDays: 90,
        Copilot: CopilotSettings.CreateDefault());

    public static IReadOnlyList<string> BuildDefaultConfigurationScanRoots()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots = new List<string>();

        if (OperatingSystem.IsWindows())
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            roots.Add(Path.Combine(appData, "Code", "User", "prompts"));
            roots.Add(Path.Combine(appData, "Code - Insiders", "User", "prompts"));
            roots.Add(Path.Combine(appData, "Cursor", "User", "prompts"));
            roots.Add(Path.Combine(home, ".vscode", "extensions"));
            roots.Add(Path.Combine(home, ".vscode-insiders", "extensions"));
            roots.Add(Path.Combine(home, ".vscode-insiders", "agent-plugins"));
            roots.Add(Path.Combine(home, ".cursor", "extensions"));
        }
        else if (OperatingSystem.IsMacOS())
        {
            roots.Add(Path.Combine(home, "Library", "Application Support", "Code", "User", "prompts"));
            roots.Add(Path.Combine(home, "Library", "Application Support", "Code - Insiders", "User", "prompts"));
            roots.Add(Path.Combine(home, "Library", "Application Support", "Cursor", "User", "prompts"));
            roots.Add(Path.Combine(home, ".vscode", "extensions"));
            roots.Add(Path.Combine(home, ".vscode-insiders", "extensions"));
            roots.Add(Path.Combine(home, ".vscode-insiders", "agent-plugins"));
            roots.Add(Path.Combine(home, ".cursor", "extensions"));
        }
        else
        {
            roots.Add(Path.Combine(home, ".config", "Code", "User", "prompts"));
            roots.Add(Path.Combine(home, ".config", "Code - Insiders", "User", "prompts"));
            roots.Add(Path.Combine(home, ".config", "Cursor", "User", "prompts"));
            roots.Add(Path.Combine(home, ".vscode", "extensions"));
            roots.Add(Path.Combine(home, ".vscode-insiders", "extensions"));
            roots.Add(Path.Combine(home, ".vscode-insiders", "agent-plugins"));
            roots.Add(Path.Combine(home, ".cursor", "extensions"));
        }

        return roots
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<string> BuildDefaultCodeRoots()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var defaults = new List<string>
        {
            Path.Combine(home, "Projects"),
            Path.Combine(home, "Code"),
            Path.Combine(home, "Source"),
            Path.Combine(home, "repos"),
            Path.Combine(home, "Documents", "GitHub")
        };

        if (OperatingSystem.IsWindows())
        {
            defaults.Add(Path.Combine(home, "source", "repos"));
            defaults.Add(Path.Combine(home, "Documents", "Visual Studio 2022", "Projects"));
            defaults.Add(Path.Combine(home, "Documents", "Visual Studio 2019", "Projects"));
        }

        return defaults
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

public sealed record ConfigurationScanSettings(
    bool IncludeDefaultRoots,
    IReadOnlyList<string> AdditionalRoots)
{
    public static ConfigurationScanSettings CreateDefault() => new(true, []);
}

public sealed record InventoryScanSettings(
    bool IncludeConfigurationRoots,
    bool IncludeCodeRoots,
    int MaxFileScanDepth,
    IReadOnlyList<string> AdditionalRoots)
{
    public static InventoryScanSettings CreateDefault() => new(true, true, 6, []);
}

public sealed record CopilotSettings(
    string Model)
{
    public static CopilotSettings CreateDefault() => new("gpt-5");
}