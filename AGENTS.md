# AGENTS.md — rules for coding agents (Codex, Claude, others)

Read [SECURITY.md](SECURITY.md) first. It wins over anything else here.

## Hard rules

1. **Never delete, move or overwrite user files**, in code or in shell commands, outside the
   repository's own `bin/`, `obj/` and the test fixture area `%TEMP%\NoeinCleanerTests`.
   Ask the owner before any `rm`, `Remove-Item`, `del`, `git clean`, `git reset --hard`.
2. **Do not weaken a safety rail** (banned APIs, kill switch, path guard, rail tests).
   If a task seems to need it, stop and ask. Never add `#pragma warning disable RS0030`
   or a `NoWarn` for it.
3. Do not enable destructive operations. `SafetyPolicy.DestructiveOperationsEnabled` stays `false`
   until the owner approves the M2 review.
4. No network calls, no telemetry, no registry access, no new background processes.
5. Scanners must stay read-only and must not follow junctions or symbolic links.
6. Work in small commits; one concern per commit. Do not publish or make the repo public.

## Build and test

The .NET 10 SDK is required (`dotnet --list-sdks`).

```powershell
dotnet build      # banned-API violations fail here
dotnet test       # includes SafetyRailsTests
dotnet run --project src/NoeinCleaner.App
```

## Layout

- `src/NoeinCleaner.Core` — platform-neutral logic: path safety, scanner, models, settings contract.
- `src/NoeinCleaner.Infrastructure.Windows` — Windows folders, allowlist, protected paths, JSON settings.
- `src/NoeinCleaner.App` — WPF shell, MVVM view models, XAML views. No business logic in code-behind.
- `tests/NoeinCleaner.Tests` — xUnit. New logic ships with tests; risky logic ships with adversarial tests
  (junctions, `..`, protected folders, locked files).

A new responsibility gets a new file in the right folder, not one more method in an existing file.
