# Noein Cleaner

A lightweight, local-first Windows 11 maintenance utility — a non-invasive alternative to
CCleaner-style tools. Private project, personal use.

**Status: M1 complete, M2 in progress.** The app scans allowlisted temporary and cache folders and
shows how much space they use. **It cannot delete anything yet**: deletion is disabled by design
until the safety review (see [SECURITY.md](SECURITY.md)).

## What it does today

- **Dashboard** — recoverable space and breakdown by category, only from a scan you ran.
- **Smart Cleaning** — read-only scan of user Temp, Windows Temp, crash dumps, Windows Error
  Reporting files and the DirectX shader cache. Skips files modified in the last 24 h, never
  follows junctions or symbolic links, lists what it could not read and why.
- **Settings** — minimum file age; list of protected folders. Stored in
  `%LOCALAPPDATA%\NoeinCleaner\settings.json`.
- No telemetry, no network, no background service, no admin rights at launch.

## Run it

Requires Windows 10/11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build
dotnet test
dotnet run --project src/NoeinCleaner.App
```

## Documents

- [ARCHITECTURE.md](ARCHITECTURE.md) — layers and scan flow
- [SECURITY.md](SECURITY.md) — safety rules and the rails that enforce them
- [ROADMAP.md](ROADMAP.md) — milestones
- [AGENTS.md](AGENTS.md) — rules for coding agents

## Licence

Not yet decided; all rights reserved until the IP/licence review (M5).
