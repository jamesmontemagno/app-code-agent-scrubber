# Code Agent Scrubber

Code Agent Scrubber is a .NET 10 console app that helps you discover common editor and code-agent paths across machines.

## Current Features
- Interactive Spectre.Console menu
- Persistent git settings with configurable repository root folders
- Seeded default code roots for common editor/project locations
- Text-based folder explorer to add roots from the terminal
- Repository discovery across configured roots with linked worktree inventory
- Copilot-powered cleanup guidance for repositories and worktrees
- Copilot full analysis plus action recommendations with approve/deny checklist before execution
- Configurable cleanup age thresholds for linked worktrees and repositories
- Manual worktree cleanup commands (`git worktree remove` and `git worktree prune`) with confirmation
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

## Git Repo And Worktree Workflow
1. Open `Settings` to review and manage root folders used for repository scanning.
2. Open `Git repositories and worktrees`, then choose `Browse repositories` for a selectable repository summary list.
3. Select a repository to drill into its worktrees, then run repo-scoped actions.
4. Use Copilot cleanup guidance at either all-repo or per-repo scope.
5. Configure cleanup thresholds in `Settings` (`linked worktree cleanup days` and `repository cleanup days`) to tune recommendation sensitivity.
6. Review Copilot full analysis breakdown, then walk recommended actions one-by-one to apply or skip each item.
7. Copilot can recommend prune/remove actions and optional old clean repository deletion actions.
8. Use `Remove a linked worktree` or `Prune stale worktrees` from the selected repository view for explicit manual cleanup.

Cleanup guidance is advisory only. The app does not delete anything automatically.
