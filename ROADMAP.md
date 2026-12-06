# Roadmap

Tracked in Linear as NOI-67.

- [x] **M1 Foundation** — repository, architecture docs, solution, WPF/MVVM shell, navigation, safety rails.
- [ ] **M2 Cleaning engine**
  - [x] Read-only scanner over allowlisted folders, classification, preview, safety tests.
  - [ ] Manual review of scanner output and tests in a disposable Windows VM.
  - [ ] Quarantine module (move + restore), confirmation dialog, path revalidation, locked-file skip.
  - [ ] Owner approval, then `SafetyPolicy.DestructiveOperationsEnabled = true`.
- [ ] **M3 Disk intelligence** — folder sizes, large files, duplicate finder (size → hash, manual selection only).
- [ ] **M4 System management** — startup entries, Winget software manager, selective browser cache cleaning.
- [ ] **M5 Testing and release** — error handling, installer, accessibility, localisation,
      dependency/licence review, documentation. Repository stays private until approved.
- [ ] **Later** — System monitor (CPU, RAM, disk while the window is open).
