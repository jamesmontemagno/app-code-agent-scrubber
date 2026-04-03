using System.Text.Json;

namespace CodeAgentScrubber.Config;

public sealed class AppSettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        var filePath = GetSettingsFilePath();
        if (!File.Exists(filePath))
        {
            var defaults = AppSettings.CreateDefault();
            await SaveAsync(defaults, cancellationToken);
            return defaults;
        }

        await using var stream = File.OpenRead(filePath);
        var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, SerializerOptions, cancellationToken);
        if (settings is null)
        {
            var defaults = AppSettings.CreateDefault();
            await SaveAsync(defaults, cancellationToken);
            return defaults;
        }

        return Normalize(settings);
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(settings);
        var filePath = GetSettingsFilePath();
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(filePath);
        await JsonSerializer.SerializeAsync(stream, normalized, SerializerOptions, cancellationToken);
    }

    public Task<AppSettings> ResetToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var defaults = AppSettings.CreateDefault();
        return SaveAndReturnAsync(defaults, cancellationToken);
    }

    public string GetSettingsFilePath()
    {
        var baseDirectory = GetSettingsDirectory();
        return Path.Combine(baseDirectory, "settings.json");
    }

    private async Task<AppSettings> SaveAndReturnAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        await SaveAsync(settings, cancellationToken);
        return settings;
    }

    private static string GetSettingsDirectory()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (OperatingSystem.IsWindows())
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "CodeAgentScrubber");
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(home, "Library", "Application Support", "CodeAgentScrubber");
        }

        return Path.Combine(home, ".config", "code-agent-scrubber");
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        var roots = settings.CodeRoots
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var defaultConfigurationScan = ConfigurationScanSettings.CreateDefault();
        var configurationScan = settings.ConfigurationScan ?? defaultConfigurationScan;
        var additionalConfigurationRoots = configurationScan.AdditionalRoots
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var defaultInventory = InventoryScanSettings.CreateDefault();
        var inventory = settings.Inventory ?? defaultInventory;
        var additionalInventoryRoots = inventory.AdditionalRoots
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var inventoryScanDepth = inventory.MaxFileScanDepth <= 0
            ? defaultInventory.MaxFileScanDepth
            : inventory.MaxFileScanDepth;

        var maxScanDepth = settings.MaxScanDepth <= 0 ? 5 : settings.MaxScanDepth;
        var linkedWorktreeCleanupDays = settings.LinkedWorktreeCleanupDays <= 0 ? 30 : settings.LinkedWorktreeCleanupDays;
        var repositoryCleanupDays = settings.RepositoryCleanupDays <= 0 ? 90 : settings.RepositoryCleanupDays;
        var defaultCopilot = CopilotSettings.CreateDefault();
        var copilotSettings = settings.Copilot ?? defaultCopilot;
        var model = string.IsNullOrWhiteSpace(copilotSettings.Model)
            ? defaultCopilot.Model
            : copilotSettings.Model.Trim();

        return settings with
        {
            CodeRoots = roots,
            ConfigurationScan = configurationScan with
            {
                AdditionalRoots = additionalConfigurationRoots
            },
            Inventory = inventory with
            {
                MaxFileScanDepth = inventoryScanDepth,
                AdditionalRoots = additionalInventoryRoots
            },
            MaxScanDepth = maxScanDepth,
            LinkedWorktreeCleanupDays = linkedWorktreeCleanupDays,
            RepositoryCleanupDays = repositoryCleanupDays,
            Copilot = copilotSettings with { Model = model },
            CleanupContextNote = string.IsNullOrWhiteSpace(settings.CleanupContextNote)
                ? null
                : settings.CleanupContextNote.Trim()
        };
    }
}