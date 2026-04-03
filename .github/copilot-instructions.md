# Project Guidelines

## Code Style
- This workspace is a C# console application targeting `net10.0`.
- Follow the SDK-style project defaults already enabled in `src/CodeAgentScrubber.csproj`: nullable reference types on, implicit usings on.
- Prefer small, focused types and methods. Keep naming explicit; avoid introducing unnecessary framework or package complexity in this repo's current early stage.

## Architecture
- The solution currently contains a single executable project: `src/CodeAgentScrubber.csproj`.
- `src/Program.cs` is the entry point. Keep application code under `src/` unless the repository grows enough to justify additional projects.
- Reuse `.github/agents/plan-save-dat-md.agent.md` when the task is exploratory or needs a multi-step implementation plan before editing code.

## Build And Test
- Build the solution with `dotnet build app-code-agent-scrubber.sln`.
- Run the app with `dotnet run --project src/CodeAgentScrubber.csproj`.
- There are no test projects yet. If you add tests, prefer standard .NET test projects and make sure they run with `dotnet test`.

## Conventions
- Do not edit generated outputs under `bin/` or `obj/`; change source files or the project file instead.
- Keep changes minimal and aligned with the repository's current scope as a small console application.
- Because the project targets `net10.0`, verify SDK compatibility before introducing changes that depend on a different target framework.
- Always add NuGet packages via .NET CLI commands targeting the project (for example, `dotnet add src/CodeAgentScrubber.csproj package <PackageId>`), rather than manually editing package references.