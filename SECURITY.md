# Security and safety policy

Noein Cleaner touches the files on a real Windows PC. A bug here can destroy data, so safety
is enforced by tooling, not by good intentions. This file is the contract every contributor —
human or coding agent — works under.

## Non-negotiable rules

- No telemetry, ads, subscriptions, unsolicited notifications or background services.
- No registry cleaning, ever.
- Scans are read-only. Deletion, moving, quarantine and uninstall stay **disabled** until the
  milestone M2 safety review approves them.
- Every destructive operation, once enabled, needs explicit user confirmation, re-validates the
  path immediately before acting, skips locked files, and prefers reversible quarantine.
- Least privilege: the app runs `asInvoker`; elevation is requested only for a specific action.
- No network access. Winget network operations happen only on an explicit user request (M4).
- Test in a disposable Windows VM before real use. No automatic duplicate deletion.
- Repository stays private until stability, safety and IP/licence review are complete.

## Safety rails (enforced)

| # | Rail | Where | What it stops |
|---|------|-------|---------------|
| 1 | Banned-API analyzer | `BannedSymbols.txt`, `Directory.Build.props` | Any code calling `File.Delete`, `Directory.Delete`, `FileSystemInfo.Delete`, move/replace APIs, `Process.Start`, `HttpClient`/sockets, or the registry **fails to compile**. |
| 2 | Kill switch | `src/NoeinCleaner.Core/Safety/SafetyPolicy.cs` | `DestructiveOperationsEnabled = false`. The Review & Clean button is bound to it. A test fails if it is flipped. |
| 3 | Path guard | `src/NoeinCleaner.Core/Safety/PathGuard.cs` | Rejects relative, UNC, device (`\\?\`), alternate-data-stream paths, drive roots, protected folders and any folder that contains one, junctions/symlinks on the path, and `..` escapes. |
| 4 | Allowlist only | `WindowsScanTargetProvider.cs` | The scanner enumerates only listed folders; there is no free-form scan in the cleaning engine. |
| 5 | Guarded test cleanup | `tests/NoeinCleaner.Tests/TestSupport.cs` | The only deleting code in the repo. Acts only inside `%TEMP%\NoeinCleanerTests\<guid>` carrying a marker file it wrote, revalidates each item, never enters links. |
| 6 | Rail tests | `tests/NoeinCleaner.Tests/SafetyRailsTests.cs` | Fails if the analyzer is unplugged, a ban is removed, the rule is silenced in config, or a suppression appears outside the reviewed list. |
| 7 | Agent guard | `.claude/settings.json` | Any delete/move/reset shell command run by a coding agent in this folder asks the owner first. |

## Changing a rail

Weakening any rail (removing a ban, adding a suppression, enabling destructive operations,
adding an allowlist folder) is a **reviewed change**: separate commit, rationale in the message,
owner approval before merge. The matching test in `SafetyRailsTests` must be updated in the
same commit, which makes the change visible in review.

### Allowlist changes

A new scan target must be a folder whose content the OS or the owning app regenerates, must not
be or contain a protected folder, and needs a test proving `PathGuard.ValidateScanRoot` accepts it.

## Reporting

Private project: report problems to the owner directly.
