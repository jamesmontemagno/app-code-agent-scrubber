# Project Guidelines

## Code Style
- This workspace is a C# console application targeting `net10.0`.
- Follow the SDK-style project defaults already enabled in `src/CodeAgentScrubber.csproj`: nullable reference types on, implicit usings on.
- Prefer small, focused types and methods. Keep naming explicit; avoid introducing unnecessary framework or package complexity in this repo's current early stage.
- Keep cross-platform behavior explicit in path-related code by using `Path`, `Environment.SpecialFolder`, and OS checks instead of hard-coded separators.

## Architecture
- The solution currently contains a single executable project: `src/CodeAgentScrubber.csproj`.
- `src/Program.cs` is the entry point. Keep application code under `src/` unless the repository grows enough to justify additional projects.
- Reuse `.github/agents/plan-save-dat-md.agent.md` when the task is exploratory or needs a multi-step implementation plan before editing code.
- Current boundaries:
	- `src/App/` for interactive flow orchestration split across focused partial files:
		- `AppLoop.cs` for top-level shell, wiring, and main menu routing.
		- `AppLoop.Settings.cs` for settings and Copilot setup/model management.
		- `AppLoop.GitInventory.cs` for git repository/worktree browsing and Copilot cleanup execution flow.
		- `AppLoop.Rendering.cs` for Spectre.Console rendering helpers.
		- `AppLoop.Pickers.cs` for folder picker and repository/worktree selection helper records.
	- `src/Discovery/` for tool catalog definitions and path scanning.
	- `src/Git/` for git/worktree inspection.
	- `src/Copilot/` for Copilot SDK integration.
	- `src/Config/` for persisted app settings and normalization.
- Prefer extending existing focused services over adding broad abstractions.

## Build And Test
- Build the solution with `dotnet build app-code-agent-scrubber.sln`.
- Run the app with `dotnet run --project src/CodeAgentScrubber.csproj`.
- There are no test projects yet. If you add tests, prefer standard .NET test projects and make sure they run with `dotnet test`.
- For general project usage and command examples, link to `README.md` instead of duplicating large docs in this file.

## Conventions
- Do not edit generated outputs under `bin/` or `obj/`; change source files or the project file instead.
- Keep changes minimal and aligned with the repository's current scope as a small console application.
- Because the project targets `net10.0`, verify SDK compatibility before introducing changes that depend on a different target framework.
- Always add NuGet packages via .NET CLI commands targeting the project (for example, `dotnet add src/CodeAgentScrubber.csproj package <PackageId>`), rather than manually editing package references.
- When adding a new tool to discovery, update `src/Discovery/ToolCatalog.cs` with both candidate paths and executable names.
- Keep Copilot integration resilient: fail gracefully and preserve local-only behavior when Copilot is unavailable.
- Keep settings backward-compatible: extend `AppSettings` and normalization in `AppSettingsService` so missing fields in older `settings.json` files still load with defaults.
- Keep repository scan roots (`CodeRoots`) separate from editor/agent configuration scan roots (`ConfigurationScan`) when adding new scanning features.
- Keep cross-platform path defaults explicit using OS checks and `Environment.SpecialFolder`; avoid hard-coded single-OS paths in settings defaults.