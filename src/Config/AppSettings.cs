namespace CodeAgentScrubber.Config;

public sealed record AppSettings(
    IReadOnlyList<string> CodeRoots,
    string? CleanupContextNote,
    int MaxScanDepth,
    int LinkedWorktreeCleanupDays,
    int RepositoryCleanupDays,
    CopilotSettings Copilot)
{
    public static AppSettings CreateDefault() => new(
        CodeRoots: BuildDefaultCodeRoots(),
        CleanupContextNote: null,
        MaxScanDepth: 5,
        LinkedWorktreeCleanupDays: 30,
        RepositoryCleanupDays: 90,
        Copilot: CopilotSettings.CreateDefault());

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

public sealed record CopilotSettings(
    string Model)
{
    public static CopilotSettings CreateDefault() => new("gpt-5");
}