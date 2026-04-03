using System.Runtime.InteropServices;

namespace CodeAgentScrubber.Discovery;

public sealed class ToolCatalog
{
    public IReadOnlyList<ToolDefinition> GetDefinitions()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var appData = GetAppDataDirectory(home);

        return
        [
            new ToolDefinition(
                "VS Code",
                "Visual Studio Code editor and local user data",
                [
                    new CandidateLocation(LocationKind.Install, ExpandHome("/Applications/Visual Studio Code.app", home)),
                    new CandidateLocation(LocationKind.Config, Path.Combine(appData, "Code")),
                    new CandidateLocation(LocationKind.Workspace, Path.Combine(home, "Projects"))
                ],
                ["code"]),
            new ToolDefinition(
                "Cursor",
                "Cursor editor install and user settings",
                [
                    new CandidateLocation(LocationKind.Install, ExpandHome("/Applications/Cursor.app", home)),
                    new CandidateLocation(LocationKind.Config, Path.Combine(appData, "Cursor"))
                ],
                ["cursor"]),
            new ToolDefinition(
                "Windsurf",
                "Windsurf editor install and user settings",
                [
                    new CandidateLocation(LocationKind.Install, ExpandHome("/Applications/Windsurf.app", home)),
                    new CandidateLocation(LocationKind.Config, Path.Combine(appData, "Windsurf"))
                ],
                ["windsurf"]),
            new ToolDefinition(
                "Claude Code",
                "Claude Code CLI and local state",
                [
                    new CandidateLocation(LocationKind.Config, Path.Combine(home, ".claude")),
                    new CandidateLocation(LocationKind.Cache, Path.Combine(home, ".cache", "claude"))
                ],
                ["claude"]),
            new ToolDefinition(
                "GitHub Copilot CLI",
                "GitHub Copilot CLI binary and local state",
                [
                    new CandidateLocation(LocationKind.Config, Path.Combine(home, ".config", "github-copilot")),
                    new CandidateLocation(LocationKind.Cache, Path.Combine(home, ".cache", "github-copilot"))
                ],
                ["copilot", "gh-copilot"])
        ];
    }

    private static string GetAppDataDirectory(string home)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return Path.Combine(home, "Library", "Application Support");
        }

        return Path.Combine(home, ".config");
    }

    private static string ExpandHome(string path, string home)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return path;
        }

        return path.Replace("/Applications/", Path.Combine(home, "Applications") + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }
}
