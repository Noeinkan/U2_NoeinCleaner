# Architecture

## Layers

```
NoeinCleaner.App (WPF, net10.0-windows)
   │  view models, XAML, composition root (App.xaml.cs)
   ▼
NoeinCleaner.Infrastructure.Windows (net10.0-windows)
   │  allowlisted folders, protected folders, JSON settings store
   ▼
NoeinCleaner.Core (net10.0, no Windows dependency)
      PathGuard · ReadOnlyScanner · scan models · SafetyPolicy · AppSettings contract
```

Dependencies point downward only. Core has no UI and no Windows-specific API, so it is fully
unit-testable. The App wires everything by hand in `App.OnStartup` (no DI container yet).

## Smart Cleaning scan flow

1. `WindowsScanTargetProvider` returns the allowlist (user Temp, Windows Temp, crash dumps,
   WER archive/queue, DirectX shader cache). The user can switch targets off; the choice is saved.
2. `ReadOnlyScanner` validates each root with `PathGuard.ValidateScanRoot`. A rejected root is
   reported as an exclusion, never scanned.
3. It walks each root iteratively (no recursion limit issues, max depth 64), reading metadata only.
   Every entry is revalidated as inside the root; reparse points are recorded and not followed;
   files newer than the minimum age (default 24 h) are excluded; unreadable folders become issues.
4. The result (items, exclusions, issues, per-category totals) goes to the view model and to
   `ScanSession`, which the dashboard reads. Nothing is persisted; no figure is ever invented.

## Destructive operations (not built)

`SafetyPolicy.DestructiveOperationsEnabled` is `false` and the banned-API analyzer prevents
deletion code from compiling. M2 will add a dedicated, reviewed `Quarantine` module: the only
place allowed to move files, with `PathGuard.ValidateItemWithinRoot` revalidation immediately
before each move, locked-file skipping and restore.

## UI

WPF with the built-in Fluent theme (`ThemeMode="System"`, follows light/dark). Sidebar navigation,
local-mode indicator, dashboard, Smart Cleaning, Settings, and placeholder pages for planned modules.
