# MutagenMon — Requirements

This folder documents the required behavior of MutagenMon.

## Reading order

1. [01-functional-requirements.md](01-functional-requirements.md) — all
   functional requirements (FR-1 .. FR-15), each traceable to source code.
2. [02-non-functional-requirements.md](02-non-functional-requirements.md)
   — quality attributes (NFR-1 .. NFR-11).
3. **[03-tray-icon-requirements.md](03-tray-icon-requirements.md)** — ⭐
   the single most important requirement: the tray icon must display the
   real-time status of all synchronization sessions. Full icon-state
   matrix, timing, click behavior, and self-healing rules.
4. **[06-configuration-reference.md](06-configuration-reference.md)** —
   every `config_mutagenmon.json` key, its type, default value, and unit.
   Referenced throughout the documents above so no default value ever
   needs to be guessed.
5. [07-session-management-requirements.md](07-session-management-requirements.md)
   — requirements and design for adding/editing/deleting sessions
   (toolbar, grid row actions, add/edit window) from the status view.
   Implemented (FR-16 through FR-28); kept as its own file rather than
   folded into `01-functional-requirements.md` given its size.
6. [08-mutagen-config-editor-requirements.md](08-mutagen-config-editor-requirements.md)
   — requirements and design for viewing/editing mutagen's own global
   config file (`%USERPROFILE%\.mutagen.yml`, distinct from MutagenMon's
   own `config_mutagenmon.json`) from a new toolbar button, plus a
   "Reload config & restart" action to apply a saved change to
   already-running sessions. Implemented (FR-29 through FR-33).
7. [09-mutagen-monitor-config-editor-requirements.md](09-mutagen-monitor-config-editor-requirements.md)
   — requirements and design for editing MutagenMon's own
   `config_mutagenmon.json` as a structured form, from a third status-window
   tab. Implemented (FR-34 through FR-38). Part of the tabbed status-view
   rewrite tracked in `TABS_UI_PLAN.md` at the repository root.
8. [10-logs-tab-requirements.md](10-logs-tab-requirements.md) — requirements
   and design for a real-time, 100-event log grid as a fourth status-window
   tab. Implemented (FR-39 through FR-42). Last tab of the rewrite tracked
   in `TABS_UI_PLAN.md`.
9. [11-scripts-tab-requirements.md](11-scripts-tab-requirements.md) —
   requirements and design for a "Scripts" tab that lists scripts defined in
   a separate ini-like file and runs the selected one on a remote Linux
   server over SSH (one connection per run, output shown in the tab).
   Implemented (FR-47 through FR-55). FR-56 (`@session-script` directive and
   running such a script on the selected session from the Sync tab) is
   implemented and its manual tests (UT-56.x) are validated.
10. [12-halted-sessions-requirements.md](12-halted-sessions-requirements.md) —
   requirements and design for sessions halted by a Mutagen safety check:
   recognition and display (red grid row, Problems icon), identification of
   the emptied side, a manual "Accept deletion" action and an opt-in
   automatic resolution (purge of the other side, then `mutagen sync
   reset`) for the "one-sided root emptying" halt, notifications, the
   configuration keys and the per-session `@halted-auto-fix` directive in
   `mutagen-create.bat`. Implemented (FR-57 through FR-65); its manual
   tests are written and still to be run.
11. [13-update-detection-requirements.md](13-update-detection-requirements.md) —
   requirements for detecting a newer deployed build (check every 2 hours
   against a configured deploy path), the "Update available" toolbar button
   and the in-place update through a helper script that copies the files
   once the application has exited. Implemented and tested (FR-66).
12. [14-mcp-bridge-requirements.md](14-mcp-bridge-requirements.md) —
   requirements and design for a bridge that lets Claude Code on a remote
   Linux server call MCP stdio servers running on the developer's PC
   (Enterprise Architect first) through one SSH tunnel (FR-69 through FR-74).
   Not implemented.
13. [UserTests.md](UserTests.md) — manual, click-by-click acceptance test
   script for verifying each requirement against the running application,
   kept in step with implementation progress.

## Icon assets

[icons/](icons) contains every tray icon bitmap referenced by
[03-tray-icon-requirements.md](03-tray-icon-requirements.md) §3 — 12 real
assets copied from the legacy app plus 3 generated placeholders for icons
the legacy app references but never actually shipped (see §3.1 and §7.1 of
that document for details). **This makes `requirements/` self-contained:
implementing the .NET WPF tray icon never requires the legacy app's icon
folder, which has since been removed from this repository.**

## Scope note

The application is now the executable reference for behavior.
Where these documents and the running application disagree, treat it as a
documentation bug to fix here — except for the deliberate gaps listed in
03-tray-icon-requirements.md §7, which are known legacy defects the
rewrite intentionally fixed rather than copied.
