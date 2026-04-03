# Code Agent Scrubber

Code Agent Scrubber is a .NET 10 console app that helps you discover common editor and code-agent paths across machines.

## Current Features
- Interactive Spectre.Console menu
- Known tool discovery (VS Code, Cursor, Windsurf, Claude Code, GitHub Copilot CLI)
- Git/worktree context inspection
- Copilot-powered environment summary with graceful fallback

## Requirements
- .NET SDK 10.0+
- Optional: `git` for worktree detection
- Optional: GitHub Copilot CLI/auth for richer Copilot usage

## Build
```bash
dotnet build app-code-agent-scrubber.sln
```

## Run
```bash
dotnet run --project src/CodeAgentScrubber.csproj
```

## Project Layout
- `src/Program.cs` - app entry point
- `src/App/` - interactive loop and UI flow
- `src/Discovery/` - tool catalog and scanning
- `src/Git/` - git/worktree inspection
- `src/Copilot/` - Copilot advisor integration

## Notes
This project is currently an early scaffold focused on cross-platform discovery and extensibility.
