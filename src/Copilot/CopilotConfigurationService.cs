using GitHub.Copilot.SDK;

namespace CodeAgentScrubber.Copilot;

public sealed class CopilotConfigurationService
{
    public async Task<CopilotSetupStatus> GetSetupStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var client = new CopilotClient();
            var status = await client.GetStatusAsync(cancellationToken);
            var auth = await client.GetAuthStatusAsync(cancellationToken);

            return new CopilotSetupStatus(
                CliReachable: true,
                IsAuthenticated: auth.IsAuthenticated,
                CliVersion: status.Version,
                ProtocolVersion: status.ProtocolVersion.ToString(),
                AuthType: auth.AuthType,
                Host: auth.Host,
                Login: auth.Login,
                StatusMessage: auth.StatusMessage,
                Error: null,
                SetupGuidance: BuildGuidance(true, auth.IsAuthenticated, null));
        }
        catch (Exception ex)
        {
            return new CopilotSetupStatus(
                CliReachable: false,
                IsAuthenticated: false,
                CliVersion: null,
                ProtocolVersion: null,
                AuthType: null,
                Host: null,
                Login: null,
                StatusMessage: null,
                Error: ex.Message,
                SetupGuidance: BuildGuidance(false, false, ex.Message));
        }
    }

    public async Task<CopilotModelDiscoveryResult> DiscoverModelsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var client = new CopilotClient();
            var auth = await client.GetAuthStatusAsync(cancellationToken);
            if (!auth.IsAuthenticated)
            {
                var guidance = BuildGuidance(true, false, auth.StatusMessage);
                return new CopilotModelDiscoveryResult([], auth.StatusMessage ?? "Copilot is not authenticated.", guidance);
            }

            var response = await client.ListModelsAsync(cancellationToken);
            var models = response
                .OrderBy(model => model.Name ?? model.Id, StringComparer.OrdinalIgnoreCase)
                .Select(model => new CopilotModelOption(
                    Id: model.Id,
                    Name: string.IsNullOrWhiteSpace(model.Name) ? model.Id : model.Name,
                    SupportsReasoningEffort: model.Capabilities?.Supports?.ReasoningEffort == true))
                .ToList();

            return new CopilotModelDiscoveryResult(models, null, []);
        }
        catch (Exception ex)
        {
            var guidance = BuildGuidance(false, false, ex.Message);
            return new CopilotModelDiscoveryResult([], ex.Message, guidance);
        }
    }

    private static IReadOnlyList<string> BuildGuidance(bool cliReachable, bool isAuthenticated, string? error)
    {
        if (!cliReachable)
        {
            return
            [
                "Install GitHub Copilot CLI and ensure the 'copilot' executable is available in PATH.",
                "Verify install by running: copilot --version",
                "Then sign in if needed with: copilot auth login"
            ];
        }

        if (!isAuthenticated)
        {
            return
            [
                "Authenticate with GitHub Copilot by running: copilot auth login",
                "Confirm your account has Copilot access or a compatible BYOK provider setup.",
                "Retry model refresh after authentication completes."
            ];
        }

        if (!string.IsNullOrWhiteSpace(error))
        {
            return
            [
                "Check Copilot CLI connectivity and try again.",
                "If this persists, re-run login: copilot auth login",
                "Restart this app after Copilot CLI configuration changes."
            ];
        }

        return ["Copilot CLI and authentication look healthy."];
    }
}

public sealed record CopilotModelOption(string Id, string Name, bool SupportsReasoningEffort);

public sealed record CopilotModelDiscoveryResult(
    IReadOnlyList<CopilotModelOption> Models,
    string? Error,
    IReadOnlyList<string> SetupGuidance);

public sealed record CopilotSetupStatus(
    bool CliReachable,
    bool IsAuthenticated,
    string? CliVersion,
    string? ProtocolVersion,
    string? AuthType,
    string? Host,
    string? Login,
    string? StatusMessage,
    string? Error,
    IReadOnlyList<string> SetupGuidance);