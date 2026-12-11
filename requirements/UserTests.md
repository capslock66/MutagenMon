# User Acceptance Tests — .NET WPF rewrite

Manual, click-by-click test script to verify that each requirement in this
`requirements/` folder actually works in the running `dotNet/` application.
Each test is a short list of alternating **actions** (what you do) and
**expected results** (what you should observe) — follow them in order and
compare what you see against the expected-result lines.

- **Windows only**: the tray icon and every window described here only run
  on Windows (WPF). Start the app with
  `dotnet run --project src/MutagenMon.App` from `dotNet/`, or open
  `MutagenMon.sln` in Visual Studio, set **MutagenMon.App** as the startup
  project, and press F5 — see [dotNet/README.md](../dotNet/README.md).
- Every test references the requirement ID it verifies (e.g. `FR-9.2`,
  `TIC-7`) so a failure can be traced back to
  [01-functional-requirements.md](01-functional-requirements.md) or
  [03-tray-icon-requirements.md](03-tray-icon-requirements.md).
- Every test title ends with **two status markers**: its **writing** status,
  then its **human execution** status. The execution is always done by a
  person (nothing here is automated), so a test is never "implemented".
  - Writing: 📝 = **to define** (the steps are not written yet; the title only
    records the intent) · 📋 = **defined** (the steps are written and can be
    run).
  - Human execution: ⬜ = **not run** by a person yet · ✅ = **tested** by a
    person and it passed (no date or initials needed) ·
    ❌ = **failed** (add a reference to the problem) · ⏳ = **blocked**: the
    feature is not implemented yet, do not run it and do not report it as a
    bug.
  - A new test starts as `📝 ⬜` while it is being drafted, then `📋 ⬜` once
    its steps are written; the tester changes ⬜ to ✅ or ❌ after the run. A
    change of the feature that invalidates a ✅ puts the test back to ⬜.

## 0. Test environment setup

* Install a [mutagen.io](https://github.com/mutagen-io/mutagen) release
  and place the binary at `src/MutagenMon.App/mutagen/mutagen.exe` (or
  point `MutagenPath` in `config/config_mutagenmon.json` at it).
* Create two local folders for the sample session, e.g.
  `C:\MutagenMonTest\alpha` and `C:\MutagenMonTest\beta`, and edit
  `src/MutagenMon.App/mutagen/mutagen-create.bat` to reference them (the
  shipped sample already uses these two paths).
* Open `src/MutagenMon.App/config/config_mutagenmon.json` in a text
  editor — several tests below ask you to change a specific key there,
  then restart the app.
* Keep `log/mutagenMon.log` (or the folder named by `LogPath`) open in a
  viewer that auto-refreshes (e.g. PowerShell's
  `Get-Content mutagenMon.log -Wait -Tail 20`) so you can check log
  entries without stopping the app.
* Start the application. The tray icon should appear within a second or
  two.

## FR-1 — Session configuration loading

**UT-1.1 — Sessions are loaded from `mutagen-create.bat` (FR-1.1)** 📋 ✅

* Open `mutagen/mutagen-create.bat` and confirm it has one
  non-`rem `-prefixed `mutagen sync create ... --name=<name> ...` line per
  session you want monitored, plus at least one line starting with `rem `.
* Start MutagenMon.
* Right-click the tray icon.
* Click "Show status".
* A window is displayed with one "Name: / Status: / Alpha: / Beta:" block
  per active (non-`rem`) session line, and no block for the `rem`-prefixed
  line.

**UT-1.2 — Duplicate session names are detected and only one definition is
kept (FR-1.2)** 📋 ✅ *(log-only in this rewrite — see the note below)*

* Edit `mutagen-create.bat` and duplicate one `--name=<name>` line so the
  same name appears twice.
* Start MutagenMon.
* Open `log/mutagenMon.log`.
* A warning line "Duplicate session name in ...: `<name>`" is present.
* Right-click the tray icon.
* Click "Show status".
* `<name>` appears exactly once in the status view, not twice.
* Note: the legacy app shows a modal warning dialog at startup for
  this case; the current .NET rewrite only logs the warning — no popup is
  expected here yet.

**UT-1.3 — Config file tolerates `#` comment lines (FR-1.3)** 📋 ✅

* Open `config/config_mutagenmon.json` and confirm several lines start
  with `#`.
* Start MutagenMon.
* The tray icon appears normally.
* No startup error dialog is displayed.

## FR-2/FR-3/FR-4 — Polling, session classification, aggregated status

**UT-2.1 — Background polling runs on a fixed interval (FR-2.1)** 📋 ✅

* Start MutagenMon with at least one configured session.
* Open `log/mutagenMon.log` and watch it update.
* A new raw `mutagen sync list` output block is appended roughly once per
  second (`MutagenPollPeriodMs`, default 1000 ms).

**UT-2.2 — The aggregated status is the worst of all sessions (FR-4.1)** 📋 ✅

* Configure two sessions, both syncing normally.
* Produce a conflict in only one of them (see the setup in UT-9 below)
  while the other session stays "Watching for changes".
* Left-click the tray icon.
* A window is displayed showing one session as having a conflict and the
  other as healthy.
* The tray icon itself (before opening that window) shows the Conflicts
  icon, not the Ready icon — the worst session wins even though the other
  one is fine.

**UT-2.3 — Staging progress is parsed and logged (FR-2.2)** 📋 ✅

* Copy a large file (100+ MB, large enough that staging takes clearly
  longer than `MutagenPollPeriodMs`) into a session's alpha folder.
* While the transfer is in progress, watch `log/mutagenMon.log`.
* One Information-level line per poll appears: `Session '<name>' staging:
  <completed>/<total> files, <bytes> (<percent>%) — current file: <name>
  (<bytes>/<totalBytes>)`.
* Across consecutive polls, the byte counts increase.
* No such line appears for a session that's just "Watching for changes".
* Note: this is logged only for now — not yet shown in the tray tooltip
  or the status view.

## Tray icon (FR-5, TIC-1..10 — [03-tray-icon-requirements.md](03-tray-icon-requirements.md))

**UT-100.1 — Initial "waiting for status" icon (TIC-3)** 📋 ✅

* Start MutagenMon.
* Look at the tray icon immediately, before the first poll has completed.
* The icon is light gray (`lightgray-init`).
* Hover the mouse over the icon.
* The tooltip reads "MutagenMon: waiting for status...".

**UT-100.2 — Ready state** 📋 ✅

* Wait until every configured session reaches "Watching for changes" in
  mutagen.
* Hover over the tray icon.
* The icon is plain green.
* The tooltip reads "MutagenMon: mutagen is watching for changes".

**UT-100.3 — Ready + "just updated" flash (tray icon §3, gap #2 fixed)** 📋 ✅

* With every session Ready, edit a file inside the alpha (or beta) test
  folder so mutagen syncs the change.
* Watch the tray icon during and right after the sync.
* The icon briefly switches to `green-success` with tooltip "MutagenMon:
  mutagen is watching for changes (updated)".
* A few seconds later, the icon returns to plain green ("Ready").

**UT-100.4 — Syncing state** 📋 ✅

* Copy a large-enough file into the alpha test folder that staging/
  applying takes a few seconds.
* Watch the tray icon while the transfer is in progress.
* The icon shows `green-sync`.
* The tooltip reads "MutagenMon: mutagen is syncing".

**UT-100.5 — Scanning state** 📋 ✅

* Left-click the tray icon to open the status view.
* Click "Reload config" in its toolbar so sessions rescan from scratch.
* Watch the tray icon while mutagen reports "Scanning files".
* The icon shows the `green-scan` placeholder icon (a generated stand-in,
  not a final design asset — see
  [03-tray-icon-requirements.md §3.1](03-tray-icon-requirements.md)).
* The tooltip reads "MutagenMon: mutagen is scanning".

**UT-100.6 — Conflicts state** 📋 ✅

* Produce a conflict (see the setup in UT-9 below).
* Hover over the tray icon.
* The icon shows `green-conflict`.
* The tooltip reads "MutagenMon: conflicts".

**UT-100.7 — Problems state** 📋 ✅

* Make mutagen unable to apply a change on one side (e.g. mark the target
  file read-only on one endpoint, then edit it on the other side).
* Hover over the tray icon.
* The icon shows `green-error`.
* The tooltip reads "MutagenMon: problems".

**UT-100.8 — Stopping monitoring changes the icon (FR-7.2 interaction)** 📋 ✅

* With a session Ready, open the status view and click "Stop
  sessions" in its toolbar.
* The icon shows `green-stop`.
* The tooltip reads "MutagenMon: mutagen is stopping".
* Click "Start sessions" in the toolbar.
* The icon eventually reflects the session's real state again (note: the
  underlying stopped session is not itself relaunched by this toggle —
  re-enabling monitoring alone does not restart it. Either "Reload config &
  restart mutagen", a manual app restart, or the session's own FR-13
  abnormal-poll threshold being crossed again brings it back — see
  UT-13.1).

**UT-100.9 — Cannot connect / error state** 📋 ✅

* Edit `mutagen-create.bat` and point one session's remote endpoint at an
  unreachable host.
* Open the status view and click "Reload config" in its toolbar to apply
  the change.
* Wait until mutagen reports "Connecting to ..." (or "Waiting to
  connect") for a few consecutive polls.
* The icon shows `orange-restart`.
* The tooltip reads "MutagenMon: error (starting)".
* Click "Stop sessions" in the toolbar.
* The icon switches to `orange`.
* The tooltip reads "MutagenMon: error (disabled)".
* Restore the working endpoint in `mutagen-create.bat` and reload again
  afterwards.

**UT-100.10 — Staleness degrades the icon (FR-6.2)** 📋 ✅

* Rename `mutagen.exe` (or whatever `MutagenPath` points at) so polling
  starts failing.
* Watch the tray icon for the next couple of minutes without touching
  anything else.
* For the first ~4 seconds (`StatusMaxLag.Info`), the icon does not
  change yet.
* Between ~4s and ~15s, the icon shows `green-timeout-white` (a generated
  placeholder — see §3.1) with a "(stale)" tooltip suffix.
* Between ~15s and ~50s, the icon shows `green-timeout`.
* Between ~50s and ~90s, the icon shows `green-timeout-red` (also a
  placeholder).
* The tooltip keeps the last known state's own wording, e.g. "MutagenMon:
  mutagen is watching for changes (stale)", not a generic message.

**UT-100.11 — Restart threshold triggers a full self-restart (FR-6.3)** 📋 ✅

* Continue directly from UT-100.10, without restoring `mutagen.exe`.
* Wait until the staleness age passes 90 seconds
  (`StatusMaxLag.Restart`).
* The MutagenMon process restarts itself: the tray icon disappears and
  reappears, starting again from the "waiting for status" state
  (UT-100.1).
* `log/mutagenMon.log` contains a restart log entry.
* Restore `mutagen.exe`/`MutagenPath` afterwards.

**UT-100.12 — Left-click opens the status view (TIC-7)** 📋 ✅

* Left-click the tray icon.
* The detailed status view opens (see FR-8 tests below).

**UT-100.13 — Right-click opens the context menu (TIC-8)** 📋 ✅

* Right-click the tray icon.
* A menu is displayed with these options, top to bottom: "Show status",
  "Move to main screen", a separator, "Exit MutagenMon" (see FR-7.1/FR-7.2's
  2026-09-17 change note — "Reload config & restart mutagen" and
  "Stop/Start sessions" are status-view-toolbar-only now, not tray
  menu items).

**UT-100.14 — Resilient to a stale native tray icon (e.g. after resuming
from sleep/hibernate)** 📋 ✅

* Not deterministically reproducible on demand; verify after an actual
  occurrence — e.g. leave MutagenMon running, put the PC to sleep/
  hibernate for a few minutes, then resume it.
* No "MutagenMon hit an unexpected error" dialog referencing
  `UpdateToolTip failed` appears.
* `log/mutagenMon.log` may show `[WRN] ... Failed to update the tray
  icon/tooltip; will retry next tick` around that time; the icon/tooltip
  catch up automatically once the tray icon becomes valid again, with no
  error dialog and no app restart.

**UT-100.15 — Native icon that cannot be recreated triggers a self-restart (TIC-9 / FR-6.4)** 📋 ✅

* Not deterministically reproducible on demand. Case 1: Explorer is
  running but the icon cannot be recreated for about one minute (no known
  trigger). Case 2: kill `explorer.exe` and do not restart it.
* Case 1: `log/mutagenMon.log` shows a `[WRN] Failed to recreate the native
  tray icon ... (retry count: N)` line per tick, then, at retry count 60,
  `[ERR] Native tray icon could not be recreated after 60 consecutive
  attempts; triggering self-restart (TIC-9)`, and the process restarts
  itself (new process id).
* Case 2: after 60 failures the log shows `[WRN] ... the taskbar
  (Shell_TrayWnd) is absent: a self-restart would not help, still
  retrying`; no restart happens, and the icon is recreated as soon as
  Explorer is back.
* If Explorer comes back before 60 failures, the icon is recreated and no
  restart happens.

## FR-6 — Staleness detection & self-restart

Covered above by UT-100.10 and UT-100.11.

## FR-7 — Tray context menu & session control

**UT-7.1 — "Reload config & restart mutagen" reloads in place (FR-7.1)** 📋 ✅

* Left-click the tray icon to open the status view.
* Click "Reload config" in its toolbar (FR-16.1/16.2 — no longer a tray
  menu item, see the FR-7.1 change note).
* Right-click the tray icon immediately.
* A menu is displayed with a single disabled "Reloading..." item and
  "Exit MutagenMon" only — the other items are gone.
* Wait a few seconds.
* The tray icon does **not** disappear/reappear — the MutagenMon process
  itself never restarts — but the sessions do get recreated (tooltip/icon
  briefly reflect scanning/connecting again).
* `log/mutagenMon.log` records "Every session has stopped; reloading
  config" followed by "Configuration reloaded: ..." and "Reload complete —
  monitoring resumed with the new configuration" — no restart entry.
* Right-click the tray icon once reloading finishes.
* The full menu (Show status / Move to main screen / Exit) is displayed
  again.

**UT-7.1b — Reload with an invalid config falls back safely (FR-7.1)** 📋 ✅

* Temporarily break `config/config_mutagenmon.json` (e.g. remove a closing
  brace) or point `MutagenSessionsBatFile` at a missing file.
* Click "Reload config" in the status view's toolbar.
* Once sessions have drained, an error message box appears naming the
  problem; `log/mutagenMon.log` records a "Reload failed" error.
* Monitoring resumes automatically with the previous, still-valid
  configuration — sessions come back up, nothing is left permanently
  disabled.
* Restore the config file afterwards and reload again to confirm recovery.

**UT-7.2 — "Stop sessions" / "Start sessions" (FR-7.2)** 📋 ✅

No longer a tray menu item (see the FR-7.2 change note) — covered by
UT-8.5 via the status view's toolbar toggle.

**UT-7.3 — "Show status" (FR-7.3)** 📋 ✅

* Right-click the tray icon.
* Click "Show status".
* The same detailed status view as a left-click (FR-8) is displayed.

**UT-7.4 — "Exit MutagenMon" (FR-7.4)** 📋 ✅

* Right-click the tray icon.
* Click "Exit MutagenMon".
* A confirmation dialog appears: "Are you sure you want to exit
  MutagenMon? Background synchronization will stop."
* Click "Yes".
* The tray icon disappears immediately.
* Open Task Manager.
* The MutagenMon process is no longer running, and no new instance
  starts on its own.

**UT-7.5 — Menu collapses to "Reloading..." during a reload (FR-7.5)** 📋 ✅

Covered above by UT-7.1.

**UT-7.6 — Declining the exit confirmation leaves the app running
(FR-7.4)** 📋 ✅

* Right-click the tray icon and click "Exit MutagenMon" (or open the
  status window and click "Exit").
* In the confirmation dialog, click "No".
* MutagenMon keeps running unchanged — the tray icon is unaffected, and
  (if opened from the status window) the status window is still open and
  visible.
* `log/mutagenMon.log` contains `User action: exit cancelled at
  confirmation`.

**UT-7.7 — "Move to main screen" repositions every open window
(FR-7.6)** 📋 ✅

* With a multi-monitor setup, open the status view and drag it onto a
  secondary monitor. Also open a sync status popup (FR-28: click a row's
  eye icon) and drag it onto a secondary monitor too, offset from the
  status view.
* Right-click the tray icon.
* Click "Move to main screen".
* Both windows jump onto the primary monitor's work area (excluding the
  taskbar), centered on it, each keeping its own size — neither window
  closes or reopens, and neither one's content changes.
* Drag the status view (only) onto a secondary monitor again, then click
  "Close" so it hides (FR-8's "closing" behavior). Right-click the tray
  icon and click "Move to main screen" again, then reopen the status view
  ("Show status"). It reappears already positioned on the primary
  monitor — repositioning applied even while it was hidden.
* Disconnect (or, in a VM, simulate removing) the secondary monitor while
  a window is still positioned on it, then reconnect only the primary
  monitor. That window is now off-screen/inaccessible. Click "Move to
  main screen" from the tray menu — the window reappears on the primary
  monitor, reachable again.

## FR-8 — Detailed status view

**UT-8.1 — Status view with no conflicts (FR-8.1/FR-8.3)** 📋 ✅

* With every session healthy and no conflicts, left-click the tray icon.
* A window is displayed. Its title bar reads plain "MutagenMon" — there is
  no separate header line above the grid.
* The window's content shows a grid with one row per configured session,
  columns Name / Mode / Status / Alpha / Beta / Last changed (Mode shows
  the sync mode of the session's create command, e.g. `two-way-safe`). Session identifiers
  are never shown. Each row's Status cell shows a small status icon (the
  same icon that would be shown in the system tray if this were the only/
  worst session) to the left of the status text, e.g. green for "Watching
  for changes". "Last changed" reads "—" for a session that hasn't synced
  anything since the app started, or a timestamp otherwise.
* Below the grid, a "Conflicts:" label reads "(none)".
* The Mode column (between Name and Status) shows each session's sync mode:
  a session created with `--sync-mode one-way-replica` shows
  `one-way-replica`, one without any mode flag shows `two-way-safe`. After
  editing a session's mode and "Reload config & restart", the column
  follows.
* The window can be resized (drag an edge/corner) and the grid grows/
  shrinks with it.
* A "Close" button is displayed (alongside the "Reload config & restart
  mutagen" / "Stop sessions" / "Exit" buttons, FR-8.5) — no
  "Cancel", and no "Resolve conflicts" in that bottom row (the Sync
  toolbar's "Resolve conflicts" is shown greyed out).
* Click "Close".
* The window closes.

**UT-8.2 — Status view with unresolved conflicts (FR-8.1/FR-8.2)** 📋 ✅

* Produce at least one unresolved conflict (see UT-9 setup below).
* Left-click the tray icon.
* The window's content also shows a "Conflicts:" section listing
  "`<session>: <file>`" for the conflicting file (with an
  "`[autoresolving]`" suffix instead if an `AutoResolve` rule matches it
  — see FR-10 below).
* Both a "Cancel" button and a "Resolve conflicts" button are displayed —
  no plain "Close". (In the tabbed status view, the toolbar's "Resolve
  conflicts" button is enabled now, and greyed out when there is no conflict.)
* Click "Cancel".
* The window closes without starting conflict resolution.
* Reopen the status view and click "Resolve conflicts" instead. The status
  view stays open (it does not close or hide) — the conflict-resolution
  dialog (UT-9.1) appears on top of it, modal, and the status view keeps
  refreshing live underneath (FR-8.4) once the dialog is dismissed.

**UT-8.3 — Status view stays live while open (FR-8.4)** 📋 ✅

* With every session healthy and no conflicts, left-click the tray icon to
  open the status view, and leave it open (don't click OK/Cancel).
* Without closing the window, produce a conflict (see the FR-9 setup
  below: stop sessions, edit the same file differently on both sides,
  restart sessions) or otherwise change a session's status.
* Within about a second, the already-open window updates on its own: the
  "CONFLICTS" section (and Cancel/"Resolve conflicts" buttons) appear
  without the window being closed and reopened.
* Likewise, editing/syncing a file in a healthy session updates that
  session's "Last changed" column and its row's status icon within a poll
  or two, without closing the window. Rows for sessions whose data hasn't
  changed don't visibly flicker/redraw (FR-8.4's no-op-when-unchanged
  behavior applies per row, not just to the window as a whole).

**UT-8.4 — Upload progress shown while staging a large file (FR-2.2/FR-8.1)** 📋 ✅

* Change a large file (at least a few hundred MB, so staging takes more
  than a couple of polls) on one side of a healthy session.
* Open the status view while the session is actively staging that file to
  the other side.
* Instead of the static "Staging files on alpha"/"Staging files on beta"
  text, the Status column shows "Uploading `<n>`/`<total>` ,
  `<file name>` , `<bytes transferred>`" (e.g. "Uploading 1/2 ,
  Tracetool.zip , 237 MB"), and both `<n>` and `<bytes transferred>`
  advance on subsequent polls without closing/reopening the window
  (FR-8.4).
* `<n>` counts the file currently in flight, not files already finished:
  it starts at 1 (not 0) as soon as the first file begins uploading, and
  only reaches `<total>` while the last file is transferring.
* Once staging finishes, the Status column reverts to the normal status
  text (e.g. "Watching for changes").

**UT-8.5 — Status view exposes Reload/Stop-Start/Exit (FR-8.5, FR-16.1/
16.5)** 📋 ✅

* Left-click the tray icon to open the status view.
* "Add", "Pause sessions", "Stop sessions" (or "Start sessions" if
  monitoring is currently off) and "Resolve conflicts" are in the toolbar above the grid, anchored
  to its left edge, in that order; "Reload config" is in the same toolbar,
  anchored to its right edge.
* In the bottom action row (below the grid/conflicts section), "Exit" is
  anchored to the left edge; "Close" (and "Cancel"/"Resolve conflicts"
  when conflicts are unresolved) are anchored to the right edge.
* Click "Stop sessions" in the toolbar. Every running session is
  terminated (FR-7.2); the button's label flips to "Start
  sessions" on the next refresh.
  `log/mutagenMon.log` records `User action: status window Stop/Start
  sessions clicked` followed by `User action: toggling monitoring to
  False`.
* Click "Reload config" in the toolbar. The status window stays open
  throughout (see UT-7.1 for the full reload behavior) — it keeps
  refreshing live, and "Reload config"/"Stop sessions"/"Exit" grey
  out while `log/mutagenMon.log`'s "Reloading..." state is active, then
  re-enable once reload completes.
* Click "Exit" in the status window, then confirm in the resulting
  dialog. `log/mutagenMon.log` records `User action: status window Exit
  clicked`, and the application shuts down exactly as the tray menu's
  "Exit MutagenMon" would (FR-7.4) — see UT-7.4/UT-7.6 for the
  confirmation step itself.

**UT-8.6 — Status window size is saved and restored (FR-8.6)** 📋 ✅

* Open the status window and drag its corner to a clearly different size
  (e.g. 1100 × 600). Wait one second, then open
  `config/config_mutagenmon.json`: `StatusWindowWidth` and
  `StatusWindowHeight` hold the new size, and every other key and `#`
  comment line is unchanged. Move the window without resizing it: the file
  does not change.
* Exit MutagenMon from the status window and start it again, then open the
  status window: it has the saved size (at the position Windows chooses —
  the position is not restored).
* Maximize the window, then restore it: the saved size is still the
  normal size, not the screen size.
* Make the window as small as possible and as large as possible: it never
  goes below the minimum size (780 × 320). Edit the file to
  `"StatusWindowWidth": 99999`, restart: the window opens no larger than
  the screen's work area.
* Open "Mutagen monitor Configuration": there is no field for the window
  size. Resize the window while that tab is open, change another setting
  and click Save: the file keeps the newest window size.

## FR-18 — Add/Edit window: identity fields

**UT-18.5 — Local folder browse button next to Alpha/Beta (FR-18.5)** 📋 ✅

* Open the Add/Edit session window (e.g. click "Add" in the status view's
  toolbar).
* A small folder-icon button is displayed immediately to the right of both
  the Alpha and the Beta boxes (not next to Name).
* Click the button next to Alpha.
* A menu appears with two entries: "Browse local folder…" and "Browse SSH
  server…" (see UT-18.6 for the latter).
* Click "Browse local folder…". The native Windows folder-selection dialog
  opens.
* Pick a folder and confirm. The dialog closes and the Alpha box's text is
  replaced with the chosen folder's full path.
* Click the same button again. This time the folder dialog opens already
  pointed at the path currently in the Alpha box (since it's an existing
  local directory).
* Type a non-existent path into Alpha (e.g. `robbie:sources/appman`),
  then click the browse button and "Browse local folder…" again. The
  dialog opens at its default location instead (the box's value isn't a
  local directory that exists), and Alpha is untouched if you cancel the
  dialog.
* Repeat the same sequence for the button next to Beta — it behaves
  identically and independently, writing only into the Beta box.

**UT-18.6 — SSH server browse: no servers configured (FR-18.5)** 📋 ✅

* Open the Add/Edit session window, click the browse button next to Alpha,
  then "Browse SSH server…", with no servers configured yet (default
  state, or after removing every row per UT-34.1 below).
* A small window opens. Its combo box is disabled/empty, and a red message
  points at the "Mutagen monitor Configuration" tab to add a server there.
  "OK" is disabled. Click "Cancel" — the window closes, Alpha is
  unchanged.

**UT-18.7 — SSH server browse: connect, navigate multiple sub-levels,
create folders, and pick a path (FR-18.5)** 📋 ✅

* Requires a real SSH server you can reach by key-based auth the same way
  the system `ssh`/`scp` binaries already used elsewhere in the app would
  (an entry in `~/.ssh/config`, or a default key under `~/.ssh` plus the
  server reachable under its bare hostname). Add it in "Mutagen monitor
  Configuration" (UT-34.1) under a host alias, e.g. `robbie`.
* In the Add/Edit session window, click the browse button next to Alpha,
  then "Browse SSH server…". Select `robbie` in the combo box.
* The window connects (a wait cursor is briefly shown) and a tree appears
  with a single root node labeled with the remote home directory's full
  path, already selected — "OK" and "New folder" are both enabled as soon
  as it appears. The read-only "Selected" box between the combo and the
  tree shows `robbie:` (empty path, since the root/home directory is
  selected).
* Click the root node's expander. It fetches and shows the home
  directory's immediate sub-folders (a brief wait cursor while it does).
* Click the expander on one of those sub-folders. Only now does the app
  fetch *its* sub-folders — confirming folders are only listed once
  actually expanded, not all upfront.
* Select that sub-folder. The "Selected" box updates immediately to
  `robbie:<its name>`.
* Select the root node again, click "New folder", type `sources`, click
  "OK" in that prompt. A `sources` folder appears immediately under the
  root and is auto-selected (the "Selected" box now reads
  `robbie:sources`) — verify with an external SFTP client (or
  `ssh robbie ls`) that it was actually created on the server, not just
  shown locally.
* With `sources` selected, click "New folder" again, type `appman`, OK.
  An `appman` folder appears under `sources` and is auto-selected (the
  "Selected" box reads `robbie:sources/appman`).
* Click "OK" (the picker's own button, not the folder-name prompt's). The
  window closes and Alpha's text becomes exactly `robbie:sources/appman`.
* Repeat, this time selecting the root node itself and clicking "OK"
  without navigating anywhere — Beta's text becomes exactly `robbie:`
  (no trailing path).
* Trigger a connection failure (e.g. temporarily rename/remove your SSH
  private key, or point the combo at a host that doesn't resolve) and
  select that server. Instead of a tree, a red error message is shown
  ("Could not connect to '`<host>`':" plus the underlying error); "OK" and
  "New folder" stay disabled.

**UT-18.8 — SSH server browse preselects the host and auto-navigates to
the existing path (FR-18.5)** 📋 ✅

* With Beta already set to `robbie:sources/appman` (e.g. right after
  UT-18.7), click the browse button next to Beta again, then "Browse SSH
  server…".
* The combo box opens already showing `robbie` selected (not blank) — and
  since a valid selection is already present, the window immediately
  connects, without an extra click on the combo.
* Instead of landing on the (collapsed) home directory root, the tree
  auto-expands `sources` and lands with `appman` selected — the "Selected"
  box reads `robbie:sources/appman`, matching Beta's current value exactly
  ("OK" is already enabled, no navigation needed to confirm the same
  value).
* Now set Beta's text to `robbie:sources/doesnotexist/anything` (a path
  that doesn't exist on the server) and open "Browse SSH server…" again.
  The tree auto-navigates as far as it can — `sources` ends up expanded
  and selected (the deepest segment that actually exists) — instead of
  failing or leaving the root selected.
* Close the picker (Cancel), then edit Beta's text to a host that isn't in
  `SshServers` (e.g. `unknownhost:foo`) and open "Browse SSH server…"
  again. This time the combo opens blank — an unrecognized host isn't
  force-matched to anything in the list.

## FR-34 — Mutagen monitor Configuration tab: SSH servers editor

**UT-34.1 — Add/remove/validate SSH server entries (09-mutagen-monitor-config-editor-requirements.md's "SSH servers editor design")** 📋 ✅

* Open the status window, go to the "Mutagen monitor Configuration" tab.
* A vertical list of section names ("General", "SSH servers", "Logging &
  notifications", "Paths", "Session thresholds & polling", "Status max
  lag (seconds)", "Auto-resolve rules") is shown down the left side, with
  the selected section's fields on the right — not one long page of
  stacked sections to scroll through.
* Click "SSH servers" in that left-hand list. The right side shows an
  empty "Host" grid and a "+ Add server" button below it.
* Click "+ Add server". A new row appears with an empty, editable "Host"
  cell and a "Remove" button.
* Click "Save" without typing a host. A red validation message "SSH server
  1: 'Host' must not be empty." is shown below the form, and nothing is
  written to `config_mutagenmon.json`.
* Type `robbie` in the Host cell and click "Save" again. This time it
  succeeds — a confirmation dialog notes the change doesn't affect the
  already-running monitor.
* Click "+ Add server" again and type `robbie` (same host, any case, e.g.
  `Robbie`) in the second row. Click "Save". A red validation message
  "SSH server 2: duplicate host 'Robbie'." is shown, and the save is
  blocked.
* Fix the second row to a different host (e.g. `otherhost`) and Save
  again — it succeeds.
* Click "Remove" on one of the rows. The row disappears immediately from
  the grid (no confirmation needed) and Save persists the removal.
* Close and reopen the status window (or switch tabs and back). The grid
  reloads exactly the saved rows, in the same order.

## FR-28 — Grid row action: view sync status

**UT-28.1 — View sync status shows the raw CLI output (FR-28.1/FR-28.2)** 📋 ✅

* Left-click the tray icon to open the status view.
* In the grid's leftmost column, each row shows three small icons in this
  order: an eye, a pencil, and a trash can.
* Note the current time.
* Click the eye icon on a healthy session's row.
* A new, resizable window titled
  "MutagenMon: sync status - `<name>` (`<CCYY-MM-DD>` - `<HH:mm:ss>`)"
  appears — the timestamp matches the time you just noted (FR-28.8) —
  showing the exact, unformatted output of `mutagen sync list -l <name>`
  (Name/Identifier/Configuration/Alpha/Beta/Status blocks, including the
  `---` divider lines) in a monospace, scrollable text box.
* Resize the window (drag an edge/corner) — the text box grows/shrinks
  with it, and a scrollbar appears if the content doesn't fit.
* Select some of the displayed text and copy it (Ctrl+C) — it can be
  pasted elsewhere, confirming the text is selectable, not just readable.
* Click "Close". The popup closes; the status view underneath is
  unaffected (still open, still refreshing).

**UT-28.2 — The popup is non-modal (FR-28.5)** 📋 ✅

* Click the eye icon on a session's row to open its sync status popup.
* Without closing that popup, click back on the status view behind it
  (e.g. resize it, or click "Reload config"). The status view responds
  normally — the popup does not block interaction with it or with the
  tray icon.
* Click the eye icon on a *different* row. A second sync status popup
  opens alongside the first — both stay open at once, independently (see
  UT-28.5 for re-clicking the *same* row's eye icon instead).

**UT-28.3 — Refresh re-runs the command in place and re-stamps the title
(FR-28.6/FR-28.7/FR-28.8)** 📋 ✅

* With a sync status popup open (UT-28.1), wait at least a minute (so the
  refreshed timestamp visibly differs from the title's current one), then
  change something about that session (e.g. edit a file so it starts
  staging, or let it finish and return to "Watching for changes").
* Click "Refresh", anchored to the popup's left edge (mirroring the
  status view's own left/right button layout, "Close" stays on the
  right).
* The popup's content updates in place to the command's latest output,
  and the title's `(<CCYYMMDD> - <HH:mm:ss>)` suffix updates to the
  current time — the window itself does not close/reopen or lose its
  size/position.
* Now trigger a failure (e.g. rename/remove the configured `mutagen`
  binary, or delete the session first, FR-17.4) and click "Refresh"
  again.
* An error dialog appears: "MutagenMon could not refresh sync status for
  session '`<name>`':" followed by the underlying error message. Dismiss
  it (OK) — the popup itself stays open, keeps showing its last
  successful content, and the title's timestamp is unchanged from before
  this failed refresh.

**UT-28.4 — View sync status failure (first open) shows an error dialog,
no popup (FR-28.3)** 📋 ✅

* Trigger a failure, e.g. rename/remove the configured `mutagen` binary,
  or click the eye icon immediately after deleting that same session
  (FR-17.4) before the grid refreshes.
* An error dialog appears instead of the status popup: "MutagenMon could
  not retrieve sync status for session '`<name>`':" followed by the
  underlying error message.
* Dismiss the error dialog (OK). No sync-status popup was shown, and the
  status view/grid are otherwise unaffected.

**UT-28.5 — Re-clicking the same row's eye icon brings the existing
popup to front instead of opening a duplicate (FR-28.9)** 📋 ✅

* Click the eye icon on a session's row to open its sync status popup.
  Note its title's timestamp.
* Move that popup aside (don't close it) so it no longer overlaps the
  status view, then click somewhere else (e.g. the status view) so the
  popup is no longer the focused/topmost window.
* Click the *same* row's eye icon again.
* No new window opens — the existing popup for that session is brought
  to the foreground/focused instead. Its title's timestamp is unchanged
  from what you noted (the command was not re-run — only "Refresh",
  UT-28.3, does that).
* Minimize that popup, then click the same row's eye icon once more. The
  popup restores from minimized and comes to the front, still without
  opening a duplicate.
* Close the popup, then click the same row's eye icon again. This time a
  fresh popup opens normally (UT-28.1) — closing frees that session's
  slot.

## FR-29 — Mutagen config editor

**UT-29.1 — Toolbar button opens the editor showing the file's current
content (FR-29.1/FR-29.2/FR-30.1/FR-30.2/FR-30.3)** 📋 ✅

* Ensure `%USERPROFILE%\.mutagen.yml` exists with some content (create it
  by hand first if needed, e.g. `synchronization:\n  defaults:\n
  ignoreVCSDirectories: true\n`).
* Left-click the tray icon to open the status view.
* In the toolbar, a new **"Edit mutagen config"** button appears
  immediately to the right of "Add".
* Click it. A window titled "MutagenMon: Edit mutagen config" opens,
  showing the exact content of `%USERPROFILE%\.mutagen.yml` in a
  monospace, multi-line, editable text box. No "file does not exist"
  notice is shown.

**UT-29.1b — File hyperlink opens the file in the default editor** 📋 ✅

* Ensure `%USERPROFILE%\.mutagen.yml` exists. Open the status view and
  select the "Mutagen Configuration" tab.
* Above the editor, a hyperlink showing the full path of
  `.mutagen.yml` is displayed.
* Click it. The file opens in the OS default editor for `.yml` files.
* Delete the file, restart MutagenMon and click the link again: a message
  states the file does not exist yet; nothing else happens.

**UT-29.2 — Missing file opens an empty editor with a notice, and Save
creates it (FR-30.4/FR-32.2)** 📋 ✅

* Ensure `%USERPROFILE%\.mutagen.yml` does **not** exist (rename/delete it
  if it does — back it up first if you care about its content).
* Open "Edit mutagen config" (UT-29.1).
* The text box is empty, and an italic notice reads "File does not exist
  yet — it will be created on Save."
* Type some valid YAML, e.g. `synchronization:\n  defaults:\n
  ignoreVCSDirectories: true\n`, then click "Save".
* The window stays open (Save does not close it, FR-32.5) and the "File
  does not exist yet" notice disappears. `%USERPROFILE%\.mutagen.yml` now
  exists with exactly that content.
* No "not applied live" note is shown after this particular save (see
  UT-29.6 for when it is).
* Click "Close" to close the window.

**UT-29.3 — Check validates YAML and shows the red error / green "Check ok"
label
(FR-31.1/FR-31.2)** 📋 ✅

* Open "Edit mutagen config" (UT-29.1).
* Replace the content with something syntactically invalid, e.g.
  `a: [1, 2` (an unterminated flow sequence).
* Click "Check". A red error message appears below the text box
  describing the parse failure.
* Fix the content back to valid YAML and click "Check" again. The red
  error message is replaced by a green "Check ok" message.
* Break the content again and click "Check": the message is red again.

**UT-29.4 — Save is blocked on invalid YAML and shows the same red error
(FR-31.3)** 📋 ✅

* Open "Edit mutagen config" (UT-29.1) and enter invalid YAML (as in
  UT-29.3), without clicking "Check" first.
* Click "Save".
* The window stays open, the same red error message from UT-29.3 appears,
  and the file on disk is unchanged.

**UT-29.5 — Save preserves the file's original encoding
(FR-30.3/FR-32.2)** 📋 ✅

* Save a UTF-8-with-BOM `.mutagen.yml` (most text editors' "UTF-8" option
  on Windows includes a BOM by default) containing a non-ASCII character,
  e.g. `a: café\n`.
* Open "Edit mutagen config" (UT-29.1); the accented character displays
  correctly.
* Make a small edit and click "Save".
* Reopen the file in a hex viewer (or re-open the editor and re-save,
  then inspect with `Format-Hex` in PowerShell): the file still starts
  with the UTF-8 BOM (`EF BB BF`) and the accented character is intact.

**UT-29.6 — Saving over an existing file shows the "not applied live"
note; creating a new file does not (FR-32.4)** 📋 ✅

* With `%USERPROFILE%\.mutagen.yml` already existing (any valid content),
  open "Edit mutagen config" (UT-29.1), make a change, and click "Save".
* An informational dialog appears: "The mutagen config file was saved.
  This does not affect already-running sessions — use "Reload config &
  restart" (below) to apply the change to them." Dismiss it (OK). The
  editor window itself is still open underneath it.
* Compare against UT-29.2 (file didn't exist before that save): no such
  dialog appeared there.
* Make another change and click "Save" again (file now exists from the
  first save). The same note appears again — it's shown on every save
  that overwrites an already-existing file, not just the first one.

## FR-33 — Reload config & restart (apply the change to running sessions)

**Note**: an earlier version of this feature had a "Restart mutagen
daemon" button here that ran `mutagen daemon stop`/`start`. Manual testing
found that restarting the daemon process alone does **not** make
already-running sessions pick up a `~/.mutagen.yml` change — mutagen only
applies that file's defaults when a session is *created*. The button was
changed to trigger the existing "Reload config & restart" action instead
(FR-7.1/UT-7.1), which terminates and recreates every session — see the
note under FR-33's Status in
[08-mutagen-config-editor-requirements.md](08-mutagen-config-editor-requirements.md).

**UT-33.1 — The button starts disabled and stays disabled until a change
is actually saved (FR-33.1/FR-33.2)** 📋 ✅

* Open "Edit mutagen config" (UT-29.1) on an existing, valid
  `.mutagen.yml`.
* The bottom-left button group shows, in order, **"Check", "Save",
  "Reload config & restart"** ("Close" is alone on the right). "Reload
  config & restart" is visible and disabled (greyed out).
* Click "Save" without changing anything. The button stays disabled — no
  change was actually persisted.
* Now edit the text, then click "Save". The button becomes enabled.

**UT-33.2 — Clicking it applies the change to already-running sessions
(FR-33.3/FR-33.4)** 📋 ✅

* With at least one session running and configured to use a
  `synchronization.defaults` value from `.mutagen.yml` (e.g.
  `ignoreVCSDirectories`), open "Edit mutagen config" (UT-29.1), change
  that value, and click "Save" (the button becomes enabled, UT-33.1).
* Click "Reload config & restart". The button becomes disabled and stays
  disabled for the rest of this window's lifetime.
* This is the same action as the status view's own "Reload config" toolbar
  button (UT-7.1) — no separate dialog appears here. In the status view
  (open it if it wasn't already), the grid briefly shows the reload state
  (FR-7.5/FR-8.5) and every session is terminated and recreated.
* Once the grid settles back to normal, inspect the affected session's
  actual sync behavior (or `mutagen sync list -l <name>`, e.g. via the
  grid's eye icon, UT-28.1) — the new `.mutagen.yml` default is now in
  effect for that session, unlike before this change (when only a plain
  daemon restart was tried).
* Close the config editor window ("Close").

## FR-9 — Manual conflict resolution

**Setup used by every test below**: to produce a real conflict, open the
status view and click "Stop sessions" in its toolbar; edit the
*same* file with different content directly in the alpha folder and in
the beta folder (or its remote equivalent); then click "Start
sessions" again. Mutagen detects this as a two-sided edit and reports a
conflict on its next poll.

**UT-9.1 — Conflict grid and A/B comparison (FR-9.1)** 📋 ✅

* Produce two conflicts (see setup above).
* In the status view's grid, the conflicting session's Conflict column
  (right after Status) shows `2`.
* Click "Resolve conflicts".
* A window titled "MutagenMon: resolve file conflicts" is displayed with a
  grid (Session, File, Conflict description, Resolution), one row per conflict,
  and the buttons **OK** and **Cancel** at the bottom. Nothing is resolved
  automatically.
* Each row's Resolution cell already shows a drop-down set on "Alpha wins" or
  "Beta wins".
* Select the first row: in the side panel to the right of the grid, for each of
  Alpha and Beta: the endpoint URL, the file size in bytes and the last-modified timestamp.

**UT-9.2 — Default choice follows the most recently modified side
(FR-9.3)** 📋 ✅

* In the window from UT-9.1, compare, for each row, the two timestamps shown in the side panel.
* The Resolution drop-down shows the side with the more recent timestamp.
* Change a drop-down between "Alpha wins" and "Beta wins": nothing is applied
  (the files are untouched) and no dialog appears.

**UT-9.3 — "Alpha wins" resolution (FR-9.2)** 📋 ✅

* Set a row's drop-down on "Alpha wins" and click "OK".
* Beta's copy of the file now has Alpha's content (compare the two files directly).
* The window closes.
* Open `log/mutagenMon.log`: a new "Conflict resolved" line is present with
  the session name, both URLs, the file name, method "A wins", and no "[AUTO]" tag.

**UT-9.4 — "Beta wins" resolution (FR-9.2)** 📋 ✅

* Set the other row to "Beta wins" and click "OK".
* Alpha's copy of the file now has Beta's content.
* `log/mutagenMon.log` has a new "Conflict resolved" line with method "B wins".

**UT-9.5 — Visual merge resolution (FR-9.2)** 📋 ✅

* Set `MergePath` in `config_mutagenmon.json` to a real merge tool (e.g.
  WinMerge) and restart MutagenMon.
* Produce a conflict, open the resolution window and set its drop-down on "Visual merge".
* The configured merge tool opens at once with local copies of both Alpha and
  Beta (no OK needed).
* Edit and save the left (Alpha) pane in the merge tool, then close the tool.
* The drop-down still reads "Visual merge"; nothing has been propagated yet.
* Click "OK": both Alpha and Beta now contain the merged content.

**UT-9.6 — Visual merge with no change goes back to the previous pick
(FR-9.2)** 📋 ✅

* Repeat UT-9.5, but close the merge tool without changing either pane.
* An informational dialog says no change was made.
* The row's drop-down is back on its previous pick and the conflict is untouched.

**UT-9.7 — Closing the window leaves unresolved rows untouched
(FR-9.4)** 📋 ✅

* Produce two conflicts and open the resolution window.
* Resolve only the first row, then click "Close".
* The second conflict is untouched and the status view still shows `1` in the Conflict column (once mutagen has reported the first as resolved).

**UT-9.8 — Too-many-conflicts guard (FR-9.5)** 📋 ✅ *(needs 100+ conflicts —
optional if you can't produce that many)*

* Produce more than 100 unresolved conflicts.
* Left-click the tray icon.
* Click "Resolve conflicts".
* A window is displayed with the title "MutagenMon: resolve file
  conflict" and the content "Too many conflicts. You can restart
  resolving or resolve manually" (no trailing period) instead of the usual
  A/B comparison.

**UT-9.9 — "Connecting..." indicator for remote endpoints (FR-9.6)** 📋 ✅

* Produce a conflict where at least one side is an SSH endpoint.
* Left-click the tray icon.
* Click "Resolve conflicts" and select that conflict's row.
* A small, borderless window with the text "Remote connection..." is
  briefly displayed while file sizes/timestamps are fetched.
* The window disappears on its own once the options appear to the right of
  the grid — it is never dismissed by the user.

**UT-9.10 — Directory-level conflict (FR-9.2, not covered by the original
FR-9 wording)** 📋 ✅

* Produce a conflict where mutagen reports a whole directory rather than a
  single file (e.g. delete a synced subdirectory on one side while new
  untracked content appears under it on the other — `mutagen sync list -l`
  shows a line like `(alpha) some/dir (Directory -> <non-existent>)`).
* Left-click the tray icon, click "Resolve conflicts" and select the row.
* The side panel shows `(directory)` (not a byte size) for whichever side is a
  directory, and `(does not exist)` for a side that has none of the entry.
* The "Visual merge" option is disabled/greyed out (a directory can't be
  diffed with the merge tool).
* Choosing "A wins"/"B wins" and clicking "OK" replaces the destination
  side's contents at that path with an exact copy of the winning side's
  subtree (recursively), or deletes the destination entirely when the
  winning side no longer has the entry.
* `log/mutagenMon.log` gets a new "Conflict resolved" line as usual.

## FR-10 — Automatic conflict resolution

**UT-10.1 — A matching rule auto-resolves without any prompt (FR-10.1/
FR-10.2)** 📋 ✅

* Stop MutagenMon.
* Edit `config/config_mutagenmon.json` and set:
  `"AutoResolve": [{"filepath": "auto-resolve-test", "resolve": "A wins"}]`
* Start MutagenMon.
* Produce a conflict (see the FR-9 setup) on a file whose name contains
  `auto-resolve-test`.
* Wait one poll cycle (~1 second).
* No conflict-resolution window is displayed.
* B's copy of the file is automatically overwritten with A's content.
* Open `log/mutagenMon.log`.
* A new "Conflict resolved" line is present with method "A wins" and the
  "[AUTO]" tag.

**UT-10.2 — First matching rule wins (FR-10.1)** 📋 ✅

* Stop MutagenMon.
* Edit `config/config_mutagenmon.json` and set:
  `"AutoResolve": [{"filepath": "auto-resolve-test", "resolve": "A wins"}, {"filepath": "auto-resolve-test", "resolve": "B wins"}]`
* Start MutagenMon and produce the same conflict as UT-10.1.
* B's copy is overwritten with A's content (the first rule wins), even
  though the second rule also matches the file name.

**UT-10.3 — Conflict excluded from the manual workflow once auto-resolved
(FR-10.2)** 📋 ✅

* With the rule from UT-10.1 active, produce a matching conflict.
* Left-click the tray icon.
* If the CONFLICTS section is still visible at all, the entry is
  annotated "`[autoresolving]`"; more commonly it has already disappeared
  from the list entirely.
* Click "Show status" again (or reopen it) if a second, unrelated
  conflict is still pending.
* The auto-resolved file never appears in the "Resolve conflicts" manual
  batch (UT-9.1).

**UT-10.4 — Grace period prevents reprocessing the same conflict
(FR-10.3)** 📋 ✅

* With the rule from UT-10.1 active and `AutoResolveHistoryAgeSeconds` at its
  default (30 seconds), let UT-10.1 run once.
* Note the timestamp of the resulting "Conflict resolved" line in
  `log/mutagenMon.log`.
* Without changing the file again, wait less than 30 seconds and check
  `mutagenMon.log` again.
* No second "Conflict resolved" line has appeared for the same
  session/file — the grace period is preventing reprocessing.
* Wait until more than 30 seconds have passed since the first entry, then
  modify the conflicting file identically on both sides again.
* A new "Conflict resolved" line appears for that session/file once the
  grace period has elapsed.

## FR-11 — Desktop notifications

FR-11.3 and FR-11.4 are called out separately below — their trigger points
don't exist yet in this codebase. FR-11.1 and FR-11.2 are fully
implemented.

**UT-11.1 — New conflict raises a toast notification (FR-11.1)** 📋 ✅

* Ensure `"NotifyConflicts": true` in `config/config_mutagenmon.json`.
* Produce a conflict (see the FR-9 setup).
* Within one poll cycle (~1 second) a non-modal toast notification titled
  "New conflicts" appears near the tray icon, naming the session and file
  (`session:file`), then disappears on its own.

**UT-11.2 — The same conflict is not renotified every poll (FR-11.1)** 📋 ✅

* With the conflict from UT-11.1 still unresolved, wait a few more poll
  cycles.
* No further "New conflicts" toast appears for that same session/file
  while it stays unresolved.
* Resolve it (manually or otherwise) until the tray icon returns to Ready,
  then produce the exact same conflict again.
* A new "New conflicts" toast appears — the conflict is treated as new
  again once everything had gone back to Ready in between.

**UT-11.3 — Auto-resolved conflicts are excluded from the "new conflicts"
toast (FR-10.2/FR-11.1)** 📋 ✅

* With an `AutoResolve` rule configured to match a file (see UT-10.1),
  produce a matching conflict.
* No "New conflicts" toast appears for that file — it goes straight to the
  auto-resolve notification below instead.

**UT-11.4 — Auto-resolve notification names the rule and the file
(FR-11.2/FR-10.4)** 📋 ✅

* Ensure `"NotifyAutoresolve": true` in `config/config_mutagenmon.json`.
* Produce a conflict matching an `AutoResolve` rule (see UT-10.1).
* Within one poll cycle a toast titled "Conflict auto-resolved" appears,
  naming the session, file, and the resolution applied (e.g. "A wins").

**UT-11.5 — Each notification type is independently toggleable (FR-11)**
📋 ✅

* Set `"NotifyConflicts": false` and `"NotifyAutoresolve": true`, restart
  MutagenMon, and produce a plain (non-auto-resolved) conflict.
* No "New conflicts" toast appears.
* With the same config, produce a conflict matching an `AutoResolve` rule.
* The "Conflict auto-resolved" toast still appears — the two toggles are
  independent.

**UT-11.6 — Stuck-connection-restart notification (FR-11.3)** 📋 ✅

* Ensure `"NotifyRestartConnection": true` and a small
  `SessionMaxErrors` (e.g. `2`) in `config/config_mutagenmon.json`.
* Force a session to stay in a "Connecting to..."/"Waiting to
  connect..."/"Unknown" status for more than `SessionMaxErrors`
  consecutive polls (e.g. block the remote endpoint).
* The session is restarted (terminate + recreate — see UT-13.3) and a
  toast titled with the session name appears, body
  `"Restarting connection: <status>"`.
* Set `"NotifyRestartConnection": false`, repeat — the session still
  restarts, but no toast appears.

**UT-11.7 — Duplicate-restart notification, always on (FR-11.3b)** 📋 ✅

* Set `"NotifyRestartConnection": false` (deliberately, to prove this
  notification is not gated by it) and a small `SessionMaxDuplicate`
  (e.g. `2`) in `config/config_mutagenmon.json`.
* Produce a duplicate session name for more than `SessionMaxDuplicate`
  consecutive polls (see UT-13.2 for how the restart itself is verified).
* A toast titled with the session name appears, body
  `"Restarting duplicate: <status>"`, even though
  `NotifyRestartConnection` is disabled — this notification has no
  toggle of its own and always fires.

**UT-11.8 — No-session restart never notifies (FR-11.3c)** 📋 ✅

* With `"NotifyRestartConnection": true` and a small
  `SessionMaxNoSession` (e.g. `2`), make a session disappear from
  `mutagen sync list` entirely for more than `SessionMaxNoSession`
  consecutive polls (see UT-13.1).
* The session is restarted, but no toast appears for it at all — this is
  the one restart cause that is silent by design, unconditionally.

**UT-11.9 — Profile-update notification (FR-11.4)** 📋 ✅

* Ensure `"NotifyMutagenProfileUpdate": true` in
  `config/config_mutagenmon.json`.
* Trigger a real file sync on a monitored session (e.g. save a file inside
  a synced folder) and wait past `MutagenProfileGraceSeconds` seconds (default
  4s) without further writes.
* A toast titled "Updated" appears, naming the session.
* See UT-12.2 below for the debounce behavior that gates this toast.

## FR-12 — Session profile change detection

**UT-12.1 — Tray icon "updated" flash on archive change (FR-12.1/
FR-12.3)** 📋 ✅

Covered above by UT-100.3 — the "updated" icon flash is this requirement's
only user-visible tray effect today.

**UT-12.2 — Debounced profile-update notification (FR-12.2, gates
FR-11.4)** 📋 ✅

* Ensure `"NotifyMutagenProfileUpdate": true` and a short
  `MutagenProfileGraceSeconds` (e.g. `4`) in `config/config_mutagenmon.json`.
* Trigger several rapid successive writes on a monitored session within
  less than the grace period — no "Updated" toast appears yet (each write
  keeps pushing the archive mtime forward, so the debounce window never
  elapses).
* Stop writing and wait past the grace period.
* Exactly one "Updated" toast appears for that session, not one per write.

## FR-13 — Automatic session recovery

**UT-13.1 — No-result restart (FR-13.1)** 📋 ✅

* Set a small `SessionMaxNoSession` (e.g. `2`) in
  `config/config_mutagenmon.json` and restart MutagenMon.
* Make a monitored session disappear from `mutagen sync list` entirely
  (e.g. `mutagen sync terminate <name>` from a separate shell, without
  going through MutagenMon) for more than `SessionMaxNoSession`
  consecutive polls.
* MutagenMon recreates the session on its own (`mutagen sync list` shows
  it again shortly after) — no user action needed.
* No "New conflicts"/restart toast appears for this session (see UT-11.8).
* `log/mutagenMon.log` gets a new Warning-level line with the raw status
  snapshot and `Restarting: <name>`.

**UT-13.2 — Duplicate-name restart (FR-13.2)** 📋 ✅

* Set a small `SessionMaxDuplicate` (e.g. `2`).
* Produce a duplicate session name (e.g. two sessions sharing the same
  `--name` in `mutagen/mutagen-create.bat`, or manually
  `mutagen sync create` a session with a name MutagenMon already manages)
  for more than `SessionMaxDuplicate` consecutive polls.
* The session is restarted and a toast appears (see UT-11.7).
* `log/mutagenMon.log` gets a line with `Restarting duplicate: <name>`.

**UT-13.3 — Stuck-connecting restart (FR-13.3)** 📋 ✅

* Set a small `SessionMaxErrors` (e.g. `2`).
* Force a session's status to stay "Connecting to..."/"Waiting to
  connect..."/"Unknown" for more than `SessionMaxErrors` consecutive
  polls (e.g. make the remote endpoint unreachable).
* The session is restarted; whether a toast appears depends on
  `NotifyRestartConnection` (see UT-11.6).
* `log/mutagenMon.log` gets a line with `Restarting connection: <name>`.

**UT-13.4 — Restart is terminate-then-recreate, each step independent
(FR-13.5)** 📋 ✅

* Trigger UT-13.2 (duplicate) or UT-13.3 (stuck-connecting) while the
  session is already gone from `mutagen`'s own session list (so the
  termination step itself fails — the session is known to exist per its
  status, so termination is still attempted).
* MutagenMon still attempts to recreate the session afterwards — check
  `mutagen sync list` shows it again, and `log/mutagenMon.log` has a
  warning for the failed termination but the session is still running.

**UT-13.4b — No-session restart skips the termination step
(FR-13.5)** 📋 ✅

* Trigger UT-13.1 (no-result restart).
* `log/mutagenMon.log` has **no** "Failed to terminate session" warning
  for this session — the termination step was skipped entirely, since the
  session was already known to be absent (as opposed to UT-13.4, where
  termination is attempted and its failure tolerated).
* MutagenMon still recreates the session — `mutagen sync list` shows it
  again.

**UT-13.5 — Disabled monitoring never auto-restarts (FR-13.6)** 📋 ✅

* In the status view's toolbar, click "Stop sessions" (FR-7.2).
* Leave a session in an abnormal state (or let it disappear) well past its
  configured threshold.
* No automatic restart happens — the session stays terminated, matching
  UT-7.2's "stop, don't restart while disabled" behavior, until monitoring
  is re-enabled.

## FR-14 — Logging & diagnostics

**UT-14.1 — An unhandled exception is logged and shown to the user
(FR-14.1)** 📋 ✅ *(the deliberate "Boum" test button that used to make this
repro trivial has been removed from the status view — this now needs a
real unhandled exception, e.g. any of the FR-9 conflict-resolution crashes
covered elsewhere in this document)*

* Trigger an unhandled exception on the UI thread.
* A window is displayed, titled "MutagenMon — error", with the content
  "MutagenMon hit an unexpected error:" followed by exception details.
* Click "OK".
* The application stays open (deliberate: a UI-thread exception is logged
  and shown, but no longer treated as fatal — only a background-thread/
  process-wide failure restarts or exits the app, per FR-13/FR-6).
* `log/mutagenMon.log` contains a Critical-level entry with the same
  exception.
* Windows Event Viewer → Windows Logs → Application also has a matching
  `Error` entry from source "MutagenMon" — every Critical entry reaches
  the Windows Event Log, not just ones logged before config is loaded.

**UT-14.2 — A startup failure is logged and shown (FR-14.1)** 📋 ✅

* Stop MutagenMon.
* Rename `config/config_mutagenmon.json` (or edit it so the JSON is
  invalid) so config loading fails.
* Delete/rename any pre-existing `<BaseDirectory>/log` folder so you can
  tell whether this run creates one.
* Start MutagenMon.
* A window is displayed, titled "MutagenMon — startup error", with the
  content "MutagenMon failed to start:" followed by exception details.
* No `<BaseDirectory>/log` folder is (re)created — config's `LogPath`
  was never read, and there is deliberately no default/fallback path
  under the app's own directory for this window, nor any fallback file
  next to the executable (see FR-14.1's rewrite note).
* Open Windows Event Viewer → Windows Logs → Application. An `Error`
  entry from source "MutagenMon" is present, with the same exception
  text — the only durable trace of this failure.
* Restore the config file afterwards.

**UT-14.3 — Conflict resolutions are logged to the unified log (FR-9.7)** 📋 ✅

Covered above by UT-9.3/UT-9.4/UT-10.1 — every resolution is logged to
`mutagenMon.log`. There is no separate `resolve.log` any more (see
FR-14.3's rewrite note).

**UT-14.4 — Automatic restarts are logged to the unified log (FR-13.4)** 📋 ✅

Covered above by UT-13.1/UT-13.2/UT-13.3 — every FR-13 automatic restart
is logged to `mutagenMon.log`. There is no separate `restart.log` any more
(see FR-14.3's rewrite note). Note: the *whole-app* self-restart mechanism
(staleness watchdog, FR-6 — see UT-100.11) is a separate, unrelated
mechanism that has always logged to `mutagenMon.log` only — this entry is
specifically about FR-13's per-session restarts, which used to go to a
dedicated file and no longer do.

**UT-14.5 — Verbosity gate (FR-14.2)** 📋 ✅

* Stop MutagenMon.
* Set `"MinLogLevel": "Warning"` in `config/config_mutagenmon.json`.
* Start MutagenMon and let it run through a normal startup and a few poll
  cycles.
* Open `log/mutagenMon.log` (or wherever `LogPath` points).
* The file's very first line is already "Configuration loaded: ..." (or
  later) — **not** "MutagenMon starting..." or "Loading configuration
  from...": those two lines are logged before config (and therefore
  `LogPath` itself) is known, so they're never persisted to this file at
  all (see FR-14.1's rewrite note) — nothing to filter by level, there
  simply is no file yet at that point.
* No `[INF]`/`[DBG]`-tagged lines appear anywhere in the file (no routine
  "tray icon changed", "poll" breadcrumbs, etc.) — only
  `[WRN]`/`[ERR]`/`[FTL]` lines, if any actually occur.
* Set `"MinLogLevel": "Trace"` (or remove the key), restart, and confirm
  `[INF]`/`[DBG]` lines resume appearing throughout (still starting from
  "Configuration loaded: ...", not from "MutagenMon starting...").
* Note: `DebugLevel` (the legacy 0-100 dial) has no effect — `MinLogLevel`
  is the key that actually controls verbosity in the rewrite.

**UT-14.6 — Every menu/button action is logged as "User action: ..."
(FR-14.4)** 📋 ✅

* Left-click the tray icon (or use "Show status" from the context menu) to
  open the status window.
* `log/mutagenMon.log` contains `User action: show status clicked`.
* In the status window, click "Close" or "Cancel" — the log contains `User
  action: status window Close clicked` or `User action: status window
  Cancel clicked` respectively.
* In the status window, click "Reload config" — the log contains `User
  action: status window Reload config clicked` followed by `User action:
  reload config & restart mutagen requested` (see UT-7.1).
* In the status window, click "Stop sessions" (or "Start
  sessions") — the log contains `User action: status window Stop/Start
  sessions clicked` followed by `User action: toggling monitoring to True`
  (or `False`).
* In the status window, click "Exit", then confirm in the resulting
  dialog — the log contains `User action: status window Exit clicked`
  followed by `User action: exit requested; shutting down`.
* Trigger at least one conflict, open the status window, and click
  "Resolve conflicts" — the log contains `User action: resolve conflicts
  clicked`.
* In the resulting conflict resolution dialog, click "OK" — the log
  contains `User action: conflict resolution OK clicked (<Choice>)` with
  the chosen resolution; clicking "Cancel" instead logs `User action:
  conflict resolution Cancel clicked`.
* Trigger a "Too many conflicts" or "resolved file conflict" informational
  dialog (`GenericMessageDialog`) and click "OK" (or "Cancel" when
  offered) — the log contains `User action: <dialog title> OK clicked` (or
  `Cancel clicked`).
* From the tray context menu, click "Exit MutagenMon", then confirm in
  the resulting dialog.
* The log contains `User action: exit requested; shutting down`.

**UT-14.7 — Old log entries are purged (FR-14.5)** 📋

* Stop MutagenMon. Open `log/mutagenMon.log` (or wherever `LogPath`
  points) and make sure `LogRetentionDays` is absent from
  `config/config_mutagenmon.json` (default 30).
* Add at the top of the file, in this order, an entry dated 40 days ago
  (e.g. `<date 40 days ago> 08:00:00.000 +01:00 [INF] Test: old entry`) followed by
  a continuation line without timestamp (`   at Old.StackTrace()`), then an
  entry dated 10 days ago with its own continuation line.
* Start MutagenMon. The log contains (right around "Configuration loaded:
  ...", in either order — the purge runs on a background thread)
  `Log purge: removed 2 line(s) older than 30 day(s)`; the 40-day-old
  entry **and** its continuation line are gone, the 10-day-old entry and
  its continuation line are still there.
* Open the configuration editor, "Logging & notifications" tab: "Log
  retention (days)" shows 30. Enter 0 or text and save: a validation error
  is shown. Enter 5, save, then "Reload config & restart": the 10-day-old
  entry is purged immediately and the log says `removed ... older than 5
  day(s)`.
* Leave MutagenMon running for 24 hours after its start (or last config
  reload): the purge runs again on its own (a line is logged only when
  something was removed).
* Enter `1000000` as retention: the editor refuses it (maximum 36500); the
  same value hand-written in the JSON file does not crash the app (capped
  to 36500).

## FR-15 — Single, always-on background operation

**UT-15.1 — No main window is ever shown (FR-15.1)** 📋 ✅

* With `ShowMainScreenAtStartup` absent or `false` in
  `config/config_mutagenmon.json` (the default), start MutagenMon
  normally.
* Do not click the tray icon.
* Check the taskbar and Alt-Tab.
* No application window is displayed anywhere — only the tray icon is
  visible.

**UT-15.2 — Clean shutdown on Exit (FR-15.2)** 📋 ✅

Covered above by UT-7.4.

**UT-15.3 — Second launch shows the running instance's status window instead of starting a duplicate (NFR-3)** 📋 ✅

* Start MutagenMon normally; wait for the tray icon to leave the
  "waiting for status" (lightgray-init) state.
* Close the status window if it's open.
* Start MutagenMon a second time (e.g. double-click the executable/shortcut
  again).
* The second launch's process exits almost immediately — no second tray
  icon ever appears (check by counting MutagenMon tray icons).
* The first instance's status window appears (and is brought to the
  foreground) without any action on your part.
* Windows Event Viewer → Windows Logs → Application, source `MutagenMon`,
  contains an Information entry: "MutagenMon is already running; asking
  the running instance to show its status window and exiting."
* `log/mutagenMon.log` (the first instance's log) contains `Show-status
  request received from a second instance; showing status window`.

**UT-15.4 — ShowMainScreenAtStartup shows the status window automatically (FR-15.3)** 📋 ✅

* Stop MutagenMon (if running). Set `"ShowMainScreenAtStartup": true` in
  `config/config_mutagenmon.json` (or, in the "Mutagen monitor
  Configuration" tab, select "General" in the left-hand section list and
  check "Show main screen at startup" there, then Save and restart).
* Start MutagenMon.
* The status window appears on its own, with no click on the tray icon —
  showing the current session list, right around the time the tray icon
  leaves the "waiting for status" (lightgray-init) state.
* `log/mutagenMon.log` contains `ShowMainScreenAtStartup is enabled;
  showing status window at startup`.
* Close the status window, set `ShowMainScreenAtStartup` back to
  `false`, and restart — UT-15.1's behavior (no window shown) resumes.

## FR-43/44/45/46 — Logs tab: master/detail, error highlighting, generate exception, auto-scroll

**UT-40.5 — Column headers don't sort the grid (FR-40.5)** 📋 ✅

* Open the status window, "Logs" tab, with events actively arriving (e.g.
  leave a session polling).
* Column order, left to right, is Time / Level / Message / Category.
* Click the "Time", "Level", "Message", or "Category" column header.
* Nothing happens — no sort arrow appears, the row order is unchanged.
* Let a few more entries arrive. They keep appearing at the bottom, in
  arrival order, exactly as before clicking the header (no reordering
  ever happens).

**UT-40.6 — "Hide category column" checkbox (FR-40.6)** 📋 ✅

* Open the status window, "Logs" tab.
* The "Hide category column" checkbox in the toolbar is checked by
  default, and the Category column (including its header) is not shown —
  only Time / Level / Message.
* Uncheck it. The Category column reappears, at its usual position
  (rightmost).
* Check it again. The Category column disappears again — no rows are
  lost, reordered, or otherwise affected by toggling it.

**UT-43.1 — Master/detail split with splitter (FR-43)** 📋 ✅

* Open the status window, "Logs" tab.
* Let a few events accumulate (or restart the app to generate startup
  log lines).
* Below the grid, a horizontal splitter and a detail panel are visible.
  The detail panel is about 2 lines tall by default.
* Click a row in the grid.
* The detail panel shows that row's full message, word-wrapped (no
  horizontal scrollbar even for a long line).
* Drag the splitter up/down — both the grid and the detail panel resize
  accordingly.
* Shrink the detail panel back down and select a row with a long
  message (e.g. an exception, see UT-45.1 below) — a vertical scrollbar
  appears in the detail panel instead of the panel growing.

**UT-43.2 — Detail clears on Clear (FR-43.3)** 📋 ✅

* With a row selected (its message shown in the detail panel), click
  "Clear".
* The grid empties (FR-41.1) and the detail panel goes blank too.

**UT-43.3 — Grid Message column collapses multi-line entries (FR-43.4)** 📋 ✅

* Trigger a log line whose message spans multiple lines — easiest is
  UT-45.1 below (an unhandled exception logs the message followed by the
  full stack trace).
* In the grid's Message column, that row shows only the first line,
  followed by `[+N more line(s)]` — the row stays single-line height, no
  taller than any other row.
* Click that row. The detail panel (UT-43.1) shows the complete,
  uncollapsed message (all lines, including the stack trace), unlike the
  grid.
* A single-line message (most log lines) is unaffected — shown in full in
  the grid, with no `[+... ]` suffix.

**UT-44.1 — Error and Critical rows in red, Warning rows in orange (FR-44)** 📋 ✅

* Trigger at least one `Error`-level log line (a real error path, such
  as FR-42.2's failure branch, or any Error-level entry already visible
  from normal operation) and at least
  one `Critical`-level line (e.g. UT-45.1 below).
* In the grid, both rows' text is red.
* Trigger at least one `Warning`-level line (e.g. the "Failed to update
  the tray icon/tooltip; will retry next tick" path, or a duplicate
  session name in the sessions file). Its row's text is orange.
* Rows at every other level (Trace/Debug/Information) keep the default
  (black) text color.

**UT-45.1 — "Generate exception" button, hidden by default (FR-45)** 📋 ✅

* With `ShowGenerateException` absent or `false` in
  `config/config_mutagenmon.json`, open the "Logs" tab.
* No "Generate exception" button is present in the toolbar (only Clear
  and Clear log file).
* Stop MutagenMon. In the "Mutagen monitor Configuration" tab (or
  directly in the config file), set `ShowGenerateException` to `true`,
  save, and restart MutagenMon.
* Open the "Logs" tab — a third toolbar button, "Generate exception",
  is now visible. In the "Mutagen monitor Configuration" tab, the "Show
  'Generate exception' button" checkbox is checked, matching the config
  value.
* Click "Generate exception".
* A window is displayed, titled "MutagenMon — error", with the content
  "MutagenMon hit an unexpected error:" followed by exception details
  mentioning the Logs tab's "Generate exception" button.
* Click "OK". The application stays open (same as UT-14.1).
* `log/mutagenMon.log` contains a Critical-level entry with the same
  exception. The Logs tab's grid shows the "User action: logs tab
  Generate exception clicked" Information line (not red), followed by
  that Critical entry, shown in red (UT-44.1) and collapsed to its first
  line with a `[+N more line(s)]` suffix (UT-43.3), since it includes the
  full stack trace.
* Set `ShowGenerateException` back to `false` and restart — the button
  is hidden again.

**UT-46.1 — New entries auto-scroll into view (FR-46.1)** 📋 ✅

* Open the "Logs" tab and leave nothing selected.
* Let enough events accumulate (e.g. leave the app running through a few
  poll cycles, or trigger a few "User action: ..." lines) that the grid
  has more rows than fit on screen.
* Without touching the scrollbar, the grid keeps showing the newest row
  at the bottom as each new entry arrives — you never have to scroll down
  manually to see the latest line.

**UT-46.2 — Selecting a row suspends auto-scroll (FR-46.2)** 📋 ✅

* With the grid scrolled to the bottom and new entries still arriving,
  click an older row to select it (scroll up first if needed).
* Trigger a few more log lines (e.g. "User action: ..." from another
  toolbar button).
* The grid does **not** jump to the bottom — the selected row stays
  visible and selected, and its message stays shown in the detail panel,
  even as new rows keep being added above/below the visible area.

**UT-46.3 — Scrolling back to the bottom resumes auto-scroll (FR-46.3)** 📋 ✅

* Continuing from UT-46.2 (a row selected, auto-scroll suspended), use
  the scrollbar or mouse wheel to scroll all the way down to the last
  row — do not click/select it, just scroll.
* Trigger one more log line.
* The grid resumes auto-scrolling: the new row appears and the view
  follows it, exactly as in UT-46.1 — even though a row is technically
  still selected.

**UT-46.4 — Clear resets auto-scroll (FR-46.4)** 📋 ✅

* With auto-scroll suspended (a row selected, scrolled away from the
  bottom), click "Clear".
* The grid and detail panel empty (UT-43.2).
* Trigger a new log line.
* It appears and is immediately visible without any manual scrolling —
  auto-scroll is back on.

## FR-47/FR-48/FR-49/FR-50/FR-51/FR-52/FR-53/FR-54 — Scripts tab

Specified in [11-scripts-tab-requirements.md](11-scripts-tab-requirements.md).
These tests need an SSH server reachable with key authentication and a
non-interactive `ssh` (no password prompt), configured in `~/.ssh/config`
under an alias used below as `robbie` — replace it with your own. `SshPath`
in `config/config_mutagenmon.json` must point at the `ssh` binary.

**UT-47.1 — The Scripts tab, its place and its toolbar (FR-47)** 📋 ✅

* Open the status window. The tabs, left to right, are "Sync", "Scripts",
  "Mutagen Configuration", "Mutagen monitor Configuration", "Logs".
* Open "Scripts". From top to bottom: a link showing the full path of the
  scripts file, a toolbar with **Reload, Add, Delete, Save, Run, Cancel**
  (in that order), then the script list on the left (with ▲ ▼ buttons
  under it; groups, then ungrouped scripts, FR-48.5) and, on the right, a "Name:" box, the script text, the output
  pane and a status line.
* With nothing selected, Delete, Save, Run, Cancel, ▲ and ▼ are disabled.

**UT-48.1 — Reading the scripts file: sections, directives, bash tests (FR-48)** 📋 ✅

* Close the app. Put this in `config/scripts.ini`, replacing `robbie`:

  ```
  ignored line before the first header

  [hello]
  # @host: robbie
  # @description: Prints a greeting
  if [ -f /etc/hostname ]; then echo "has hostname"; fi
  [[ -n "$HOME" ]] && echo "home is set"
  echo hello

  [no-host]
  echo missing host
  ```
* Start the app and open "Scripts". The list shows two entries: "hello"
  with the detail "robbie — Prints a greeting", and "no-host" with a red
  "Invalid: missing @host directive". The line before the first header is
  not shown anywhere, and the two `[ ... ]` / `[[ ... ]]` lines are part
  of the "hello" text, not new entries.
* Select "hello". The text box shows its body starting at `# @host: robbie`
  (directive comments included).
* Select "no-host". Run is disabled.

**UT-49.1 — Reload, selection kept, missing file (FR-49.1/FR-49.2)** 📋 ✅

* Select "hello". With the scripts file open in an editor (click the link
  at the top of the tab), add a new section at the end and save the file.
* The list is unchanged until you click **Reload**; after Reload the new
  script is listed and "hello" is still selected.
* Close the app, rename `config/scripts.ini`, restart and open "Scripts".
  A message "Scripts file not found: <path>" is shown, the list is empty,
  and no error dialog appears. Rename the file back and click Reload: the
  scripts come back.
* Make the file duplicate a name (two `[hello]` sections) and Reload: both
  entries are marked invalid with "duplicate script name 'hello'" and Run
  is disabled for them.

**UT-50.1 — Running a script: one connection, shared shell state (FR-50/FR-51/FR-52)** 📋 ✅

* Add this script, then Reload and select it:

  ```
  [shell-state]
  # @host: robbie
  cd /tmp
  X=42
  pwd
  echo "X=$X"
  echo "to stderr" >&2
  ```
* Click **Run**. While it runs, Cancel is enabled and the status line shows
  "Running 'shell-state' on robbie, N seconds" (see UT-52.2).
* The output pane shows `/tmp`, `X=42` and, in red, `to stderr`. The
  status line ends with "Exit code 0 (N.Ns)" in the normal text colour.
  The tray icon and the Sync tab keep refreshing during the run.

**UT-51.1 — stop-on-error and exit codes (FR-51.2)** 📋 ✅

* Script A: `# @host: robbie`, then `false`, then `echo "after false"`.
  Run it: "after false" is **not** printed; the status line shows a
  non-zero exit code (`Exit code 1`) in red.
* Add `# @stop-on-error: false` to script A, save, and run again:
  "after false" is printed this time, and the exit code is 0.

**UT-51.2 — Cancel and timeout (FR-51.4/FR-51.5)** 📋 ✅

* Script `sleeper`: `# @host: robbie`, then `sleep 120`. Run it, wait a few
  seconds, click **Cancel**. The status line turns red with "Cancelled
  after N.Ns. The local ssh connection was closed; processes the script
  already detached on the server keep running."
* Set the script timeout to 5 (see UT-51.3), restart or reload the config,
  run `sleeper` again and do nothing. After about 5 seconds the status
  line shows "Timed out after 5.0s. ..." in red. The Logs tab has a
  Warning line "Script 'sleeper' on robbie ended: TimedOut ...".

**UT-51.2b — Cancel only on the running script (FR-47.2)** 📋 ✅

* Set `sleeper` to `sleep 120` and the script timeout back to its default
  (UT-51.3). Run `sleeper`. While it runs, select another script in the
  tree: **Run** and **Cancel** are both disabled, and the output pane and
  status line show that other script's own last run (blank if none).
* Select a group: Cancel is disabled. Select `sleeper` again: Cancel is
  enabled, the status line shows "Running 'sleeper' on robbie, N seconds" and the output
  so far. Click Cancel: "Cancelling..." appears at once and Cancel is
  disabled; select another script and come back before the run ends: Cancel
  stays disabled, then the status line shows "Cancelled after ...".
* Edit `sleeper` to `sleep 20`, run it, select another script and wait until
  it ends on its own: Cancel stays disabled (also after selecting `sleeper`
  again) and Run is enabled again.
* Run `sleeper` (`sleep 120`), then in an external editor (the file link)
  rename its section to `sleeper2`, save, and click **Reload** (confirm if
  asked): Cancel stays enabled whatever is selected. Click it: Cancel is
  disabled at once and Run is enabled again when the run ends. No status line
  shows the old run any more (its script is no longer in the list); the Logs
  tab has the line for the run ended as cancelled.
* (After FR-56 is implemented) a run started from the Sync tab never enables
  the Scripts tab **Cancel**: see UT-56.5.

**UT-51.3 — Script timeout setting (FR-51.4, config `ScriptTimeoutSeconds`)** 📋 ✅

* Open "Mutagen monitor Configuration" > "General". A field "Script timeout
  (seconds)" shows 300 (the default).
* Type `abc` and click Save: a red message says "'Script timeout' must be
  a whole number" and nothing is saved. Type 5 and Save; the value is
  written to `config/config_mutagenmon.json` as `ScriptTimeoutSeconds`.

**UT-52.1 — Output is capped and per script (FR-52.4)** 📋 ✅

* Script `chatty`: `# @host: robbie`, then `seq 1 20000`. Run it. The
  output pane ends with `20000` and holds at most 5000 lines (scroll to
  the top: it starts at 15001).
* Run `shell-state` after it, then select `chatty` again: each script
  shows its own last output and status line, restored when you come back.
* Start `sleeper`, switch to another script while it runs, and switch back
  after a few seconds: the pane shows the output accumulated meanwhile.

**UT-52.2 — Elapsed time in the status line and in the title (FR-52.6)** 📋 ✅

* Script `sleeper` (`# @host: robbie`, `sleep 20`). Click **Run**. The
  status line shows "Running 'sleeper' on robbie, 0 seconds", then 1 second,
  2 seconds, ... changing every second. The title of the window reads
  `MutagenMon <version>  -  Running 'sleeper' on robbie, N seconds` with the
  same N.
* Switch to the "Sync", "Logs" and configuration tabs while it runs: the
  title keeps counting. Select another script on the Scripts tab: its own
  status line is unchanged, the title keeps counting. Come back to
  `sleeper`: its status line shows the current N.
* Click **Cancel**: the status line shows "Cancelling..." (no more counter)
  while the title still counts until the status line shows "Cancelled after
  ...". At the end of the run (exit, cancel, timeout) the title is back to
  `MutagenMon <version>` and the status line shows the outcome, not a counter.
* Run a script that fails to start (bad `SshPath`) or has a macro error: the
  title never changes.

**UT-53.1 — Confirmation before running (FR-53.1)** 📋 ✅

* Add `# @confirm: true` to `shell-state` and save. Click Run.
* A confirmation "Run script 'shell-state' on robbie?" with "Run" and
  "Cancel" buttons is shown. "Cancel" runs nothing; "Run" runs the script.

**UT-54.1 — Run logging, without script output (FR-54)** 📋 ✅

* Run `shell-state`, then open the Logs tab.
* It shows "Script 'shell-state' starting on robbie" and "Script
  'shell-state' on robbie ended: Completed (exit code 0) after ...".
  A script ending with a non-zero exit code is logged at Warning (orange).
* The script's own output (`X=42`...) appears in no log line and not in
  `mutagenMon.log`.
* Set `SshPath` to a non-existent file, restart, run a script: the status
  line shows "Failed to start ssh: ..." and an Error line is logged.

**UT-55.1 — Editing a script's text, Save, tab marker (Scripts tab editing)** 📋 ✅

* Select `shell-state` and type something in the text box. Save becomes
  enabled and the tab title turns bold: "**Scripts \***". Run stays
  enabled. Click **Run**: the edit is saved first (Save becomes disabled,
  the tab title turns plain, the file contains the edit), then the script
  runs the text as displayed (e.g. an added `echo extra` line is printed).
  With edits pending on two scripts, **Run** saves both. When the save
  fails (make the scripts file read-only), an error dialog says so and the
  script does not run. While the name box is invalid or duplicated, Run is
  disabled (the red message is shown under the box).
* With an edit pending, click **Exit MutagenMon** (tray menu or the status
  window's "Exit" button) and answer "Yes": the edit is saved in the file
  before the application closes (restart it and check the script). With
  "No" nothing is saved and the application keeps running, the edit still
  pending. With an invalid pending name, or a read-only scripts file, a
  message says the scripts were not saved and the application does not
  exit (the status window is shown, the edit is still pending).
* Switch to another script and back: the edit is still there (kept as a
  draft) and the tab keeps its "*".
* Click **Save**. The file now contains the edit (check it with the link),
  Save is disabled again and the tab title is plain "Scripts". The other
  scripts, blank lines between sections and any text before the first
  header are untouched.
* Edit two different scripts (switch between them without saving) and
  click **Save** once: both edits are in the file, Save is disabled and
  the tab title is plain. If one of the pending names is invalid or
  duplicated, an error says so and nothing is written (the edits stay
  pending). Save is also enabled while a group is selected if some script
  has pending edits.
* Edit again and click **Reload**: a confirmation warns that unsaved
  changes are discarded; "Cancel" keeps them, "Reload" discards them.

**UT-55.2 — Renaming a script (Name box)** 📋 ✅

* Select `shell-state`, change the name to `renamed script` and click
  Save. The list shows the new name, the script stays selected, its last
  output and status line are still displayed, and the file has
  `[renamed script]` as its header.
* Type a name already used by another script: a red message "A script
  named '...' already exists." appears and Save is disabled. Type `a]b`
  or clear the box: a red message explains the problem and Save stays
  disabled.
* Start `sleeper`, then change its name: Save is disabled with "A script
  is running: it cannot be renamed until it ends."; the Name box is
  read-only while it runs.

**UT-55.3 — Add (Scripts tab)** 📋 ✅

* In "Mutagen monitor Configuration" > "SSH servers" make sure the first
  host is `robbie`. In "Scripts" click **Add**.
* A script `new-script` is appended to the file and selected, with the
  text `# @host: robbie` and `# @description: TODO`. Click Add again:
  `new-script-2` is created.
* Remove all SSH servers, save, restart, and click Add: the new script has
  `# @host: TODO` instead.

**UT-55.4 — Delete (Scripts tab)** 📋 ✅

* Select a script and click **Delete**. A confirmation names the script
  and the file: "Delete the script '<name>'?". "Cancel" does nothing.
  "Delete" removes the section from the file (check with the link) and
  from the list; nothing is selected afterwards.
* While a script runs, Delete is disabled.

**UT-55.5 — Move up / down (Scripts tab)** 📋 ✅

* With at least three scripts, select the middle one and click ▲: it moves
  above the first one, stays selected, and the file's section order
  changed. Click ▼ twice: it ends up last.
* ▲ is disabled for the first script, ▼ for the last one. The spacing
  between sections in the file is unchanged.

**UT-55.6 — Scripts file path in the monitor configuration (config `ScriptsFile`)** 📋 ✅

* In "Mutagen monitor Configuration" > "Paths", a "Scripts file" field
  shows `config/scripts.ini`. Its "..." button opens a file dialog titled
  "Select scripts file". Choose another file, Save, reload the config:
  the Scripts tab link and list now use that file.
* Each other path in that section has a "..." button too, with the
  titles "Select Mutagen.exe path", "Select Mutagen Session .bat file",
  "Select merge .exe file", "Select Scp path", "Select Ssh path",
  "Select Log path" and "Select Mutagen Profile directory" (the last two
  are folder pickers). "Log path" is in this section, not under
  "Logging & notifications".

**UT-55.7 — File links on top of the tabs (Scripts, Mutagen monitor Configuration, Logs)** 📋 ✅

* Each of the three tabs shows the full path of its file as a link above
  the toolbar/fields: the scripts file, `config_mutagenmon.json`, and the
  current log file. Clicking a link opens the file in the default editor;
  if the file does not exist a message says so.
* The Logs toolbar has no "Open log file" button any more (Clear and
  Clear log file remain).

**UT-55.8 — Script groups in the tree (`# @group:`)** 📋 ✅

* In `config/scripts.ini` give two scripts `# @group: appman`, one
  `# @group: other`, and leave one with no `@group`. Click Reload. The list
  is a tree: nodes "appman (2)" and "other (1)" in bold, all collapsed,
  then the ungrouped script at the top level, after the groups.
* A single click on a group's name opens it, a second click closes it
  (also with the arrow). Opening a group never starts a run. The groups
  you opened stay open after Reload, Save, Add or a move.
* Selecting a group disables Delete, Run, Save and clears the editor;
  selecting a script in it shows the script as before. Groups are
  case-sensitive: `Appman` and `appman` are two groups.
* Edit a script's `# @group:` line to another group and Save: after the
  reload the script sits in the new group, which is opened, and the
  script stays selected. Removing the line moves it to the top level.

**UT-55.9 — Moving scripts and groups (▲ ▼ with groups)** 📋 ✅

* Select a script in a group: ▲ ▼ move it within that group only (the
  section order in the file changes; the other groups are unaffected). ▲
  is disabled for the first script of the group, ▼ for the last one.
  Ungrouped scripts move among themselves.
* Select a group: ▲ ▼ move the whole group before/after the neighbouring
  group, ▲ is disabled for the first group, ▼ for the last. Open the file:
  the group's scripts are now one contiguous block, and the ungrouped
  scripts come after all groups. The group stays selected.

**UT-55.10 — Run icon and F5 shortcut (Scripts tab)** 📋 ✅

* The Run button shows a green ▶ triangle before "Run" (gray while the
  button is disabled); its tooltip says "Run (F5)".
* Select a valid script on the Scripts tab and press **F5**: it runs
  exactly as if Run was clicked (including the confirmation when
  `@confirm: true`). With nothing selected, a group selected, an invalid
  script, or a script already running, F5 does nothing.
* On any other tab ("Sync", the two configuration tabs, "Logs"), F5 does
  not run a script, even if a script was selected earlier in the Scripts tab.

**UT-55.11 — `{{env:…}}` and `{{session:…}}` macros (FR-55.1 to FR-55.8)** 📋 ✅

* In a script of `config/scripts.ini`, write `echo "env=[{{env:MM_TEST_VAR}}]"`
  and `echo "session=[{{session:name}}]"`. Create the Windows user variable
  `MM_TEST_VAR=hello` **after** MutagenMon started (System Properties →
  Environment Variables), without restarting MutagenMon. Select a session in
  the Sync grid, then run the script: the output shows `env=[***]` (masked,
  FR-55.8) and `session=[<the selected session's name>]` (not masked); the
  editor still shows the macro form.
* Select a session that is synchronizing (its status keeps changing), stay
  on the Scripts tab for a few seconds, then run the script: the session is
  still found and its row is still highlighted in the Sync grid (the grid
  refresh must not make the macro lose the selection). With `@confirm: true`,
  the confirmation also shows `Selected session: <name>`. Deselect the row
  (Ctrl+click) and run again: `Macro error:` naming `{{session:name}}`
  (confirmation: `Selected session: (none)`). Select a session, delete it,
  wait until its row disappears from the Sync grid (end of the reload), then
  run again: same result; re-creating a session of the same name does not
  select it again. Renaming the selected session (Edit) also clears the
  selection once the reload ends: select it again to use `{{session:…}}`.
* Run the same script with no session selected in the Sync grid: the run
  does not start, ssh is not launched and the status line shows a
  `Macro error:` naming `{{session:name}}`.
* Replace `MM_TEST_VAR` with a variable that does not exist: the run does not
  start, the status line names the variable (never a value). Use
  `{{session:nosuchproperty}}`: same result. Use `{{foo:bar}}`: same result
  (unknown type).
* Set `MM_TEST_VAR` to a value containing `'` and `$(id)`. With
  `echo '{{env:MM_TEST_VAR}}'` the remote bash interprets the value according
  to where the macro is written (raw insertion, FR-55.4); with
  `echo {{env:MM_TEST_VAR|quote}}` the value is printed literally (masked).
* A value containing a line break (a variable set with `` `n `` in
  PowerShell) is refused: the run does not start and the status line names
  the macro.
* The application log (`mutagenMon.log`) and the editor never contain the
  expanded value (FR-54.3).
* Environment expansion (FR-55.2): create a user variable `MM_ROOT=C:\apps`
  and a user variable `MM_TOOLS` of type `REG_EXPAND_SZ` with the value
  `%MM_ROOT%\tools` (create it in the registry, `HKCU\Environment`). A script
  with `echo "{{env:MM_TOOLS}}"` prints `***` and the real value reaching
  bash is `C:\apps\tools` (check with a script that compares it instead of
  printing it). A user variable `MM_PATH` defined as `%MM_PATH%;C:\tools`
  (`REG_EXPAND_SZ`) gives `%MM_PATH%;C:\tools`, without a repeated tail:
  `[ '{{env:MM_PATH}}' = '%MM_PATH%;C:\tools' ] && echo same || echo different`
  prints `same`.
* A variable defined both as a user and as a machine variable gives the user
  value (FR-55.2): use a script that compares the value instead of printing
  it (the output would only show `***`), e.g.
  `[ "{{env:MM_BOTH}}" = "user-value" ] && echo same || echo different`.
* `{{session:LastChangedUtc}}` prints the ISO 8601 UTC date of the selected
  session (`2026-11-08T12:30:00.0000000+00:00`, FR-55.3, not masked).
* Comments (FR-55.1): a script with the line
  `#echo "reg port: [{{reg:HKCU\Software\MyAppTest:Blob}}"` (a value of an
  unsupported type, or a key that does not exist) runs without a macro error,
  and so does `echo ok # {{env:DOES_NOT_EXIST}}` (prints `ok`). A macro to the
  left of the `#` is still expanded and still reported when it fails:
  `echo {{env:DOES_NOT_EXIST}} # note` gives the macro error. A `#` inside
  quotes is not a comment: `echo "a # {{env:MM_ROOT}}"` is expanded (prints
  `a # ***`), and so is `echo a#b {{env:MM_ROOT}}`. A `{{secret:…}}` written
  only in a comment opens no dialog.

**UT-55.12 — `{{reg:…}}` macro (FR-55.9)** 📋 ✅

* Create `HKCU\Software\MyApp` with a `REG_SZ` value `DbPassword=s3cret`, a
  `REG_DWORD` value `Port=3306` and a `REG_BINARY` value `Blob`. In a
  script write `echo "{{reg:HKCU\Software\MyApp:DbPassword}}"`,
  `echo "{{reg:HKCU\Software\MyApp:Port}}"` and run it: the first line is
  `***` (masked); the second line is `***` too (every registry value is
  masked), and `set -x` or an error message echoing it also shows `***`.
* Use `{{reg:HKCU\Software\MyApp:Blob}}` (unsupported type), a missing
  value name, a missing key, an unknown hive (`HKCR\…`), an empty key or an
  empty value name: each makes the run not start, and the status line names
  the macro.
* `{{reg:HKEY_LOCAL_MACHINE\Software\MyApp:X}}` is accepted like the `HKLM`
  short name.
* Add a `REG_EXPAND_SZ` value `Home=%USERPROFILE%\bin`, a `REG_QWORD` value
  `Big=5000000000` and a `REG_DWORD` value set to `0xFFFFFFFF`. The output
  only shows `***` (masking), so check the values with a script that compares
  them: `Home` gives `C:\Users\<user>\bin`, `Big` gives `5000000000`, the
  DWORD gives `4294967295`, e.g.
  `[ "{{reg:HKCU\Software\MyApp:Big}}" = "5000000000" ] && echo same || echo different`.
  `{{reg:HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion:CurrentBuild}}`
  is readable without elevation: compare it with the build number shown by
  `winver`.

**UT-55.13 — `{{cred:…}}` macro (FR-55.10)** 📋 ✅

* In a command prompt run
  `cmdkey /generic:MyApp/DbPassword /user:x /pass:s3cret`. In a script write
  `echo "{{cred:MyApp/DbPassword}}"` and run it: the output shows `***`
  (masked); the script runs with the real password (check on the server, for
  instance by piping it to a command that compares it).
* Use a target that does not exist, and `{{cred:}}` (empty target): the run
  does not start, and the status line names the macro, never a value.
* Delete the entry with `cmdkey /delete:MyApp/DbPassword`, run again: the run
  does not start (target not found).
* Create an entry whose password has non-ASCII characters (for instance
  `pässwörd`) with the Windows Credential Manager UI: the script receives it
  intact. An entry of the "Windows credentials" (domain) type on the same
  target, or with an empty password, is reported as not found / empty.

**UT-55.14 — `{{secret:…}}` macro and the single grid dialog (FR-55.11)** 📋 ✅

* Write a script with `echo "a={{secret:Database password}}"`,
  `echo "b={{secret:API token}}"` and `echo "c={{secret:Database password}}"`.
  Run it: **one** dialog opens, with exactly two rows, "Database password"
  then "API token" (order of first appearance), each with an input that
  hides the characters, and OK / Cancel.
* Type values and OK: the output shows `a=***`, `b=***` and `c=***` (masked);
  the same value is used for both uses of "Database password". Run again:
  the dialog opens again, empty (nothing was kept).
* Cancel the dialog (or close it): the run does not start and the status line
  says it was cancelled. Leave one row empty and OK: the run starts with an empty
  value (`a=`), the secret is not required (FR-55.13, UT-55.16).
* A script without a `secret` macro (and without a `prompt` macro, UT-55.15) opens no dialog.
* Type a value with `'` and `$(id)`: raw insertion interprets it according to
  where the macro is written; `{{secret:Label|quote}}` inserts it literally.

**UT-55.15 — `{{prompt:…}}` macro and its default value (FR-55.12)** 📋 ✅

* Write `echo "branch=[{{prompt:Branch}}]"` and run it: **one** dialog opens
  ("Script values") with one row "Branch" whose input **shows** the typed
  characters (a visible text box, empty). Type `main` and OK: the output shows
  `branch=[main]` — the value is **not** replaced by `***`. Run again: the
  dialog opens again, empty (nothing was kept).
* Mixed script: `echo "u={{prompt:User}} p={{secret:Password}} u2={{prompt:User}}"`.
  One dialog with exactly two rows, "User" then "Password" (order of first
  appearance); "User" is visible, "Password" hides the characters. The output
  shows `u=<typed user> p=*** u2=<typed user>` (same value for both uses of
  "User").
* Default value: `echo "cmd=[{{prompt:Command|default=/config}}]"`. The dialog
  row is **pre-filled** with `/config` and has the focus with the text
  **selected** when the dialog opens: typing replaces it (the box is the only
  row, so it already has the focus: a click in it places the caret, as usual).
  In a script with two rows where the `prompt` row with a default is **not** the
  first (`{{secret:A}} {{prompt:Cmd|default=/config}}`), the first click in that
  box gives it the focus and selects all the text without losing the selection;
  OK without typing runs with `cmd=[/config]`. Edit the text to
  `/config -v` and OK: `cmd=[/config -v]`. Clear the box and OK: the run starts
  with `cmd=[]` (not required, FR-55.13, UT-55.16).
* `{{prompt:Command|default=/config|quote}}` and
  `{{prompt:Command|quote|default=/config}}` behave the same and insert the
  value shell-quoted. A default with `:`, `=` and spaces
  (`{{prompt:Cmd|default=a:b=c d}}`) is pre-filled intact. `|default=` with
  nothing after it gives an empty box.
* Two macros with the same label and the same default, or only one of them
  carrying the default, show one row with that default. Two **different**
  defaults for one label (`{{prompt:C|default=a}} {{prompt:C|default=b}}`): no
  dialog, `Macro error:` naming the label.
* The same label used by `{{secret:X}}` and `{{prompt:X}}`: no dialog, `Macro
  error:` naming the label.
* `{{secret:Pwd|default=hunter2}}` (and `{{env:X|default=hunter2}}`): no dialog,
  `Macro error:` saying that `default` is only supported by `prompt`; neither
  the status line nor `mutagenMon.log` contains `hunter2`. A malformed token such
  as `{{prompt:C|default=a|b}}` or `{{prompt:a|quote|quote}}` gives a `Macro
  error:` naming the label.
* Cancel the dialog (or close it with the title bar cross): the run does not
  start and the status line reads that the values were not entered. Check
  `mutagenMon.log`: the dialog records only the number of values and the outcome
  (the run is also logged as not started), never a label, a value or a default
  of the dialog.
* A script with only `prompt` macros opens the dialog; a script without any
  `secret` or `prompt` macro does not.

**UT-55.16 — `|required` modifier and the mandatory marker of the dialog (FR-55.13)** 📋 ✅

* `echo "cmd=[{{prompt:Command|required}}]"`: the dialog row is labelled
  `Command` followed by a red asterisk (aligned with the other asterisks), a note
  "* are required fields" (red asterisk) is shown under the rows,
  and **OK is disabled** while the box is empty. Type one character: OK is
  enabled; delete it: OK is disabled again. Type `ls` and OK: `cmd=[ls]`.
* `echo "cmd=[{{prompt:Command}}]"` (no `required`): no asterisk, no note, OK
  enabled with an empty box; OK runs with `cmd=[]`.
* `echo "p=[{{secret:Pwd|required}}]"`: asterisk, OK disabled until something
  is typed in the hidden input; the output shows `p=[***]`.
* `{{prompt:Command|default=/config|required}}`: OK enabled at opening
  (pre-filled); clear the box: OK disabled; type again: enabled. The
  modifiers combine in any order with `|quote` and `|default=`.
* Mixed rows: `{{prompt:A|required}} {{prompt:B}}`: only `A` has the asterisk;
  OK needs `A` only. `{{prompt:A}} {{prompt:A|required}}` (same label): the
  single row `A` is required.
* Other types: `echo "[{{session:alphaUrl|required}}]"` with a session
  selected runs; `echo "[{{env:NOPE|required}}]"` (variable absent): `Macro
  error:` as without `required`; an environment variable defined but empty:
  accepted without `required` (inserts nothing), `Macro error:` with it.
* `{{env:X|required|required}}`: `Macro error:` about malformed modifiers
  naming the label.

## FR-56 — `@session-script` scripts run from the Sync tab

Specified in [11-scripts-tab-requirements.md](11-scripts-tab-requirements.md)
FR-56. Same prerequisites as the Scripts tab tests above (reachable SSH
server, alias `robbie`). In `config/scripts.ini`, prepare three scripts on
`robbie`: `sess-a` with the line `# @session-script` and
`echo "session=[{{session:name}}]"`; `sess-b` with `# @session-script: true`,
`# @confirm: true` and `echo "b"; echo "err" >&2; exit 3`; `plain` without the
flag and with `echo "plain"`.

**UT-56.1 — The `@session-script` flag (FR-48.5)** 📋 ✅

* In the Scripts tab, `sess-a` (flag without a value) and `sess-b` are listed
  like any other script and run normally; the flag changes nothing there.
* Edit `sess-b` to `# @session-script: false`, Save: it is no longer offered
  in the Sync combo (UT-56.2). Edit it to `# @session-script: maybe`, Save: the
  script is shown as invalid with a reason naming `@session-script`. Restore
  `# @session-script`.
* Write `# @Session-Script` (other case): same as the lower-case form `# @session-script`.

**UT-56.2 — Toolbar layout and row menu (FR-56.1, FR-56.2)** 📋 ✅

* Open the Sync tab. The toolbar has, all at the left and in this order,
  **Add**, **Pause sessions**, **Stop sessions** (**Start sessions** while
  monitoring is off) and **Resolve conflicts**. With no unresolved conflict,
  **Resolve conflicts** is greyed out (not hidden) and becomes enabled as
  soon as one appears. There is no Duplicate button, combo or Run button.
* Each row has one hamburger button. Click it, then right-click the row: the same menu opens
  with, in order, View sync status, Pause (Resume if paused), Edit, Delete,
  Duplicate, each with an icon, then a separator and `sess-a`, `sess-b` (file
  order), not `plain`, with a green ▶ icon.
* In the Scripts tab, add the line `# @session-script` to `plain` and Save, then
  open the row menu again: `plain` is listed. Edit `scripts.ini` in an external
  editor and open the menu again: it is up to date.
* Rename the scripts file in the configuration (or make it unreadable) and
  reload the configuration: the menu has no separator and no script entry,
  and no error popup.

**UT-56.3 — Running a script from the menu (FR-56.3)** 📋 ✅

* Choose a script in a row's menu: the dialog of UT-56.4 opens for that row's session.
* While a script runs (started from the Scripts tab), the script entries are disabled.
* F5 on the Sync tab does nothing; on the Scripts tab it still runs the selected script.

**UT-56.4 — Run dialog: output and status (FR-56.4, FR-56.5)** 📋 ✅

* Open the menu of session `S`, choose `sess-a`: a dialog opens titled
  with `sess-a` and `S`; the output shows `session=[S]` and the status line
  ends with `Exit code 0 (x.xs)`. **Close** is disabled while it runs and
  enabled at the end; the title bar ✕ and **Esc** do nothing while it runs.
* Choose `sess-b` in the menu: the confirmation names the script and the host
  (and `Selected session: S` only if the script uses a `session` macro); Cancel
  it: no dialog. Run again and confirm: the output shows `b` and `err` (red),
  the status line is red and reads `Exit code 3 (x.xs)`.
* Run a long script (`sleep 60`), click **Cancel** in the dialog: the status
  shows "Cancelling...", then "Cancelled after x.xs" with the note that
  processes already detached on the server keep running; Close is enabled.
* Add `echo "{{env:UNDEFINED_VAR_XYZ}}"` to a flagged script and run it: the
  dialog opens with an
  empty pane and `Macro error:` in red, Close enabled, no ssh started. With a
  `{{secret:…}}` or `{{prompt:…}}` macro, cancel the values dialog: the dialog shows that the
  run was cancelled.
* Close the dialog, run the same script again: the pane starts empty.

**UT-56.5 — One run at a time (FR-56.6)** 📋 ✅

* Start a long script (`sleep 60`) from the Scripts tab, then go to the Sync
  tab: the script entries of a row menu are disabled. When the Scripts tab run
  ends, they are enabled again.
* Start a long script from the Sync tab dialog: the status window is blocked
  by the modal dialog; after Cancel and Close, the Run button of the Scripts tab and
  the script entries of the row menu are enabled again.

**UT-56.6 — Logging (FR-56.7)** 📋 ✅

* After UT-56.4, open the Logs tab: the user action and the outcome of each
  run (script name, host, exit code, duration) are logged; the script output
  and the expanded text (`session=[S]`) appear nowhere in the log.

## FR-57/FR-58/FR-63/FR-64/FR-65 — Halted sessions (recognition, configuration, directive)

Specified in [12-halted-sessions-requirements.md](12-halted-sessions-requirements.md).
Only the parts delivered by phase 3 of the plan are covered here: the
recognition and display of a halted session, the configuration keys and the
`@halted-auto-fix` directive. The recovery itself (manual action, automatic
fix, notifications — FR-59 to FR-62) has its own section further below: to
leave a halt during these tests without it, run `mutagen sync reset
<session>` by hand (the other side's files are copied back, which is fine
for a test session).

Prerequisite for UT-57.1: a throw-away session `temp` between two local
folders (e.g. `C:\MutagenMonTest\temp-a` and `C:\MutagenMonTest\temp-b`) that
holds at least 4 small files and is in sync (status "Watching for changes").

**UT-57.1 — A halted session is shown as a problem (FR-57, FR-58)** 📋 ✅

* Delete **one** file in `temp-a`: the session stays "Watching for changes"
  (Mutagen does not halt for a single file). Restore the file.
* Delete **all** the files in `temp-a`. Within a few seconds the status of
  `temp` becomes "Halted due to one-sided root emptying".
* Open the status window: the Status column of `temp` shows that text, the
  whole row has a **red background with white text**, and the Status icon is
  the `green-error` one. The other sessions' rows are unchanged. The tray
  icon is `green-error` with the tooltip "problems".
* In the log (Logs tab or `mutagenMon.log`): **one** Warning line
  `Session 'temp' is halted by Mutagen: Halted due to one-sided root
  emptying (alpha: 1 directories, 0 files, 0 symbolic links, beta: 1
  directories, 4 files, 0 symbolic links)` (the numbers follow your test
  data). It is not repeated on every poll.
* Wait more than a minute (and more than the `SessionMax*` thresholds in the
  configuration): `temp` is **not** terminated or restarted — no "Restarting:
  temp" line and no `mutagen sync terminate`.
* Quit the application and start it again while `temp` is still halted: the
  tray icon goes to `green-error` after the first poll (it does not stay gray
  "waiting for status…"), and the row is red.
* Run `mutagen sync reset temp`: the row returns to normal on the next poll
  and the log shows `Session 'temp' is no longer halted`.

**UT-63.1 — Missing configuration keys are added at startup (FR-63.1)** 📋 ✅

* Quit the application. In `config/config_mutagenmon.json`, delete the keys
  `HaltedOneSidedRootEmptying`, `HaltedOneSidedRootEmptyingAutoFix` and
  `HaltedOneSidedRootEmptyingCooldownSeconds` if they are there, and add a
  `# my comment` line at the top. Start the application.
* The three keys are now at the top of the root object, in that order, with
  the values `"Halted due to one-sided root emptying"`, `false` and `60`. Your
  `# my comment` line and every other key are unchanged. The log has an
  Information line `Added the missing halted-session key(s) to …`.
* Change `HaltedOneSidedRootEmptyingCooldownSeconds` to `5` and start the
  application again: the file is not modified (the value stays `5`).
* Quit, make the file read-only, delete one of the three keys and start the
  application: it starts normally and the log has a Warning
  `Could not add the missing halted-session key(s)…`. Restore write access.

**UT-63.2 — Monitor configuration editor fields (FR-63.2)** 📋 ✅

* Open the "Mutagen monitor Configuration" tab, section **Halted sessions**
  (the **Paths** section no longer has the status text): a text box "Halted
  status text (root emptying)" shows `Halted due to one-sided root emptying`,
  then a checkbox "Auto-fix a root-emptying halt" (unchecked by default) and a
  text box "Auto-fix cooldown (seconds)" showing `60`; the three have a
  tooltip.
* Empty the status text and click **Check**: a red error says it must not be
  empty. Put `abc`, then `-1`, in the cooldown: errors say it must be a whole
  number, then greater than or equal to 0. **Save** is blocked in each case.
* Restore valid values, check the box, set the cooldown to `120`, **Save**: the
  JSON file contains `"HaltedOneSidedRootEmptyingAutoFix": true` and
  `"HaltedOneSidedRootEmptyingCooldownSeconds": 120`. After "Reload config &
  restart", the editor shows them again.

**UT-64.1 — The `@halted-auto-fix` directive is read (FR-64.1, FR-64.2, FR-64.4, FR-65.1)** 📋 ✅

* In `mutagen-create.bat`, add the line `rem sync --name=temp : @halted-auto-fix:
  true` anywhere and reload the configuration: no new session row appears (the
  line is a comment, not a session) and the grid is unchanged.
* **Edit** `temp`, open the **Recovery** tab: the combo reads **Enabled**.
  Cancel. Change the line to `... : @HALTED-AUTO-FIX: FALSE` (upper case, no
  extra space), reload: the combo reads **Disabled**. Remove the line, reload:
  it reads **Inherit global setting**.
* Put `... : @halted-auto-fix: maybe` for `temp`, then `rem sync --name=ghost :
  @halted-auto-fix: true` (no such session), reload: the combo of `temp` reads
  **Inherit global setting**, and the log has one Warning per ignored line.

**UT-65.1 — Saving the directive from the Add/Edit window (FR-64.3, FR-64.5, FR-65.2, FR-65.3)** 📋 ✅

Use a sessions file with a `mutagen sync terminate --all` line, preceded by a
blank line.

* **Edit** `temp`, Recovery → **Enabled**, Save. The window closes and `temp`
  is **not** restarted: its status stays "Watching for changes", the other
  sessions are not restarted, and the log has no `terminate` for `temp`. In the
  file, one line `rem sync --name=temp : @halted-auto-fix: true` sits just above
  the blank line that precedes `mutagen sync terminate --all`; the session line
  is unchanged.
* **Edit** `temp` again: the combo reads **Enabled**; set **Disabled**, Save: the
  directive now ends with `false`, still one line. Set **Inherit global
  setting**, Save: the directive line is gone, nothing else changed.
* Set **Enabled** and also change another field (e.g. add an ignore pattern),
  Save: this time the session **is** recreated (restart as before FR-65), and
  the directive is there.
* **Rename** `temp` to `temp2` while it is **Enabled**, Save: the directive
  line now names `temp2` (no leftover for `temp`).
* **Add** a session with Recovery **Disabled**: its directive is appended to
  the same block. **Duplicate** a session that is **Enabled**: the new session
  starts as **Enabled** too.
* **Delete** `temp2`: its session line **and** its directive line are removed.
* Open the Edit window of a session whose line already carries `-m` and click
  Save without changing anything: the file is not modified (check its
  timestamp). For a line without `-m`, see UT-19.1.

**UT-19.1 — The sync mode is always written to the line (FR-19, FR-65.3)** 📋

* **Add** a session with Sync mode **two-way-safe**, Save. In the sessions file
  its line ends with `-m two-way-safe`, and `mutagen sync list -l` shows
  "Two Way Safe".
* Create a conflict: pause the session, modify the same file differently on
  both sides, resume. The session reports the conflict and beta is **not**
  overwritten.
* Hand-edit a session line to remove its `-m ...`. **Edit** it and click Save
  without changing anything: the session **is** recreated and the line is
  rewritten with `-m two-way-safe`.

## FR-67 — Pause / Resume sessions

**UT-67.1 — Pause/Resume a single session (FR-67.1, FR-67.4)** 📋

* In the Sync tab, each row shows a pause icon between the eye and the pencil
  (tooltip "Pause session").
* Click it on a running session: after the next poll the Status column reads
  "Paused" and the icon becomes a play icon (tooltip "Resume session"). The
  other sessions are untouched, and `mutagen sync list` shows the session as
  paused.
* While paused, edit the same file differently on alpha and beta, then click
  the play icon: the session resumes, and a conflict is reported (two-way-safe)
  without beta being overwritten (see UT-19.1).
* Make `mutagen` unreachable (wrong `MutagenPath`) and click the icon: an error
  dialog is shown.

**UT-67.2 — Global Pause/Resume (FR-67.2, FR-67.3)** 📋

* The toolbar shows **Pause sessions** immediately right of **Add** and left of **Stop
  sessions**. Click it: every session becomes "Paused" and the button reads
  **Resume sessions**.
* Click **Resume sessions**: every session resumes and the label returns to
  **Pause sessions**.
* Pause a single session only: the button still reads **Pause sessions**. Pause
  all but resume one: it reads **Pause sessions** again.
* Click **Stop sessions** and **Start sessions**: they behave as
  before, independent of the pause state.

## FR-68 — Delete the folders together with a session

**These tests delete folders.** Use throw-away sessions on test folders only.

**UT-68.1 — No checkbox: same as before (FR-68.1, FR-68.5)** 📋

* Create a session between a local test folder and an SSH test folder. Click its
  trash icon. The dialog shows two unchecked checkboxes, "Alpha: <url>" and
  "Beta: <url>", and **Yes** / **No**.
* Click **Yes** without ticking anything: the session disappears, no second
  dialog is shown, and both folders are still there.
* Recreate the session, click the trash icon, tick a box, click **No**: nothing
  changes (session kept, both folders kept).

**UT-68.2 — Delete the local side (FR-68.4, FR-68.5, FR-68.6)** 📋

* In the folder, put files, sub-folders and a read-only file. Delete the
  session ticking only the local side and click **Yes**: a warning dialog with a
  yellow triangle lists "<Side>: <local path>" and says the deletion is permanent,
  with **No** as default.
* Click **No**: the session is still in the grid, the folder is intact.
* Redo and click **Yes**: the session disappears, the local folder no longer
  exists, the remote folder is intact. The log has the "Folder deleted with
  session" line with the resolved path.

**UT-68.3 — Delete the remote side (FR-68.4, FR-68.6)** 📋

* Same with the SSH side ticked (path relative to the home, like
  `robbie:sources/temp`): the remote folder is gone (check with `ls` over ssh),
  the local one is intact. The log gives the resolved absolute path.
* With both boxes ticked, both folders are gone and the dialog of FR-68.5 lists
  both.
* A session whose two sides are local folders: both boxes are offered and work
  the same.
* Which side is local does not matter: a session with the SSH folder as alpha
  and the local folder as beta offers the same two boxes.

**UT-68.4 — Sides that cannot be deleted (FR-68.3)** 📋

* Sessions on: a local folder that does not exist; your user folder; the drive
  root; the folder MutagenMon runs from; `robbie:~`; `robbie:/data`; a
  `docker://` endpoint. In each case the box of that side is disabled, with a
  "Cannot delete: ..." line. The other side stays available. (Do not run these
  sessions: they only need to appear in the file.)

**UT-68.4b — Folder shared with another session (FR-68.3)** 📋

* Two sessions use the same local folder (for example `C:\work` synchronized with
  two different servers), or one uses a folder inside the other's. Delete one of
  them: the box of the shared side is disabled with "Cannot delete: it overlaps a
  folder of the session '<other>'", the other side stays available.
* On Windows: a junction `C:\j` pointing at `C:\Users`, session folder
  `C:\j\<you>`: refused ("your user folder"). `C:\Users\<SHORT~1>` (8.3 name)
  and `\\localhost\C$\Users\<you>`: refused.

**UT-68.5 — Warnings about a session not in sync (FR-68.2)** 📋

* With a session that has an unresolved conflict, click its trash icon: a ⚠ line
  says the session has unresolved conflicts. Same with a paused or stopped
  session (status not "Watching for changes"), and with a session that Mutagen
  does not report.
* With a session that "Watches for changes" and has no conflict: no warning.
* When both boxes are disabled: no warning is shown.

**UT-68.6 — Session that cannot be terminated keeps its folders (FR-68.6)** 📋

* Stop the Mutagen daemon's access (for example set `MutagenPath` to a wrong
  value so `terminate` and `sync list` both fail), tick a box and confirm both
  dialogs: the session line is removed, but a warning dialog says the folders
  were NOT deleted, and both folders are intact.

**UT-68.7 — Failures are reported without undoing the deletion (FR-68.4, FR-68.6)** 📋

* Make the SSH host unreachable, tick both boxes, confirm: the session is
  deleted, the local folder is deleted, and an error dialog says "Session
  '<name>' was deleted, but MutagenMon could not delete:" followed by the remote
  side and the reason.
* Symbolic link to your home folder on the server, used as the remote folder:
  the deletion of that side is refused ("home folder of the SSH account") and
  nothing is deleted there.

## FR-59/FR-60/FR-61/FR-62 — Resolving a halted session (manual action, automatic fix, notifications)

Specified in [12-halted-sessions-requirements.md](12-halted-sessions-requirements.md).
**These tests delete data**: the recovery empties one side of the session and
resets its history. Use a throw-away session only, with test data.

Prerequisite: a session `temp` between a local folder and a folder on an SSH
server (e.g. alpha `C:\MutagenMonTest\temp-a`, beta `robbie:sources/temp`),
two-way-safe, holding at least 4 small files and in sync. In the sections
below "empty alpha" means: delete every file of `temp-a` (not the folder
itself). To get the realistic case of a developer who clears then refills,
create 2 new files in `temp-a` right after emptying it. The `Accept deletion`
icon is the trash-with-broom icon at the far left of the actions column, left
of the eye.

**UT-60.1 — The "Accept deletion" icon (FR-60.1)** 📋 ✅

* With `temp` in sync, no row shows the icon.
* Empty alpha: `temp` becomes "Halted due to one-sided root emptying", the row
  is red and the icon appears on that row only, to the left of the eye icon,
  with the tooltip "Accept deletion". Other rows have no icon.
* Resolve the halt (UT-60.2); the icon disappears when the row is normal again.

**UT-60.2 — Accept deletion, alpha emptied: beta is purged (FR-59, FR-60.2, FR-60.3)** 📋 ✅

* Empty alpha, then create 2 new files in `temp-a`. Wait for the halt.
* Click the icon: a dialog titled "Mutagen accept deletion" names `temp`, the
  emptied side (the alpha path), the side to purge (`robbie:sources/temp`) and
  the number of files to be deleted (`4 file(s)`), with **Yes** and **No**.
* Click **No**: nothing changes — the halt stays and the 4 files are still on
  the server.
* Click the icon again, then **Yes**: after a few seconds the row is normal
  again ("Watching for changes"). On the server, `sources/temp` now holds
  exactly the 2 new files of alpha; the 4 old files are gone and were **not**
  copied back to alpha. The `sources/temp` folder itself still exists. Both
  sides keep syncing: create a file in alpha, it reaches the server.
* In the log, in this order: `Recovery of 'temp': … purging … then resetting
  the session`, `purge done`, `session reset`. No `terminate` of `temp`.

**UT-60.3 — Accept deletion, beta emptied: alpha is purged (FR-59, both directions)** 📋 ✅

Warning: this deletes the local files of `temp-a`.

* With `temp` in sync, delete every file of `sources/temp` on the server (not
  the folder) and create 2 new files there. Wait for the halt on `temp`.
* Click the icon: the dialog names the **server** side as the emptied one and
  the **local folder** as the side to purge, with the number of files of alpha.
* **Yes**: the local folder `temp-a` is emptied (the folder stays), then gets
  the 2 files of the server; the row returns to normal.

**UT-60.5 — A timeout stops the deletion on the server too (FR-59 step 3)** 📋 ✅

* On the server, fill `sources/temp` with a very large tree (hundreds of
  thousands of small files). In the configuration set `ScriptTimeoutSeconds`
  to `2`, reload. Empty alpha and wait for the halt.
* Click the icon, **Yes**: after about 2 seconds an error dialog reports the
  purge timed out (step: purge). On the server, check with `ps` that **no**
  `find` process is left running, and that the tree is only partly deleted. The
  session is still halted (no reset was run).
* Restore `ScriptTimeoutSeconds`, reload, and click **Yes** again: the purge
  finishes and the session recovers.
* Reload the configuration while a long purge (same large tree, normal
  timeout) is running after a click on **Yes**: the reload waits for the purge
  to stop; `find` is gone from the server, and the log shows the cancellation.

**UT-61.1 — Automatic fix (FR-61.1, FR-61.2, FR-62.2)** 📋 ✅

* Turn the automatic fix on for `temp`: either "Auto-fix a root-emptying halt"
  in "Mutagen monitor Configuration" → Halted sessions (then reload), or
  Recovery → **Enabled** in the Edit window of `temp`.
* Empty alpha and create 2 new files in it. Without any click, within a few
  seconds the session leaves the halt: the row is red only briefly, then
  normal. On the server `sources/temp` now holds exactly the 2 files of alpha.
* **No** desktop notification is shown for this halt (a fix that works is
  silent). The log shows `Automatic fix of halted session 'temp' starting`, the
  purge and the reset.
* Set the cooldown to `60`. Empty alpha again less than 60 seconds after the
  previous fix: the halt is **not** fixed at once; it is fixed once 60 seconds
  have passed since the previous run.

**UT-61.2 — Flags and overrides (FR-61.1, FR-62.1)** 📋 ✅

* Global flag off and Recovery **Inherit** (or global flag on and Recovery
  **Disabled**): empty alpha. The session is **not** fixed and stays halted
  (red row, "Accept deletion" icon). One desktop notification "Session halted"
  names `temp` and the status text; it is not shown again on the following
  polls.
* Click the icon and accept: the halt is resolved. Empty alpha again later: a
  **new** notification is shown (a new halt).
* Global flag off and Recovery **Enabled**: the session is fixed
  automatically (the session setting wins).

**UT-61.3 — Three failures, then give up (FR-61.4, FR-62.3)** 📋 ✅

* Set `HaltedOneSidedRootEmptyingCooldownSeconds` to `5`, turn the automatic
  fix on for `temp`, set `SshPath` to a wrong path and reload.
* Empty alpha. The log shows three failed attempts about 5 seconds apart
  (`failed (1/3)`, `(2/3)`, then the abandon line). After the third, exactly
  **one** desktop notification "Automatic fix failed" names `temp` and the last
  error; no fourth attempt follows, even after waiting more than a minute. The
  row stays red and the manual icon still works once `SshPath` is restored.

**UT-62.1 — Other halts are only notified (FR-57.5, FR-62.1)** 📋 ✅

Only if Mutagen reports a halt other than "root emptying" when you provoke it
(for instance by deleting the whole alpha folder `temp-a` while `temp` is in
sync; the exact wording is not known in advance).

* The row is red, but it has **no** "Accept deletion" icon, even with the
  automatic fix on. One desktop notification "Session halted" names the
  session and the status text, once. Nothing is purged. Recreate the folder
  and reset the session by hand to continue.

**UT-16.6 — Sessions file link opens the file in an editor, never runs it
(FR-16.6)** 📋 ✅

* Open the status view, "Sync" tab. Above the toolbar, a hyperlink shows the
  full path of the sessions file (`MutagenSessionsBatFile`).
* Click it. The file opens in a text editor; no console window appears and no
  `mutagen` command runs.
* Change `MutagenSessionsBatFile` in the configuration, then "Reload config &
  restart": the link text shows the new path.
* Point it to a missing file and click the link: a message states the file
  does not exist; nothing else happens.

## FR-66 — Update detection

Specified in [13-update-detection-requirements.md](13-update-detection-requirements.md).

Prerequisites: an installation of MutagenMon (e.g. `C:\tools\Mutagen-Mon`) and
a deploy folder holding a copy of the same build (e.g. `C:\MutagenMonTest\deploy`,
made with `xcopy /E` of the installation, without its `config` and `mutagen`
folders). To simulate a newer build without rebuilding, set the modification
time of `deploy\MutagenMon.exe` in the future (PowerShell:
`(Get-Item deploy\MutagenMon.exe).LastWriteTime = Get-Date`, run after the
installation's own exe is older) — or simply run `build-release-deploy.bat`.
The check runs at startup and every 2 hours, so the tests below restart
MutagenMon, or use "Reload config & restart", to trigger it at once.

**UT-66.1 — The key is added to the config file (FR-66.1)** 📋 ✅

* Close MutagenMon, remove the `DeployPath` and `NotifyUpdateAvailable` lines
  from `config\config_mutagenmon.json`, and start MutagenMon.
* Reopen the file: `"DeployPath": ""` and `"NotifyUpdateAvailable": true` are
  back, and the `#` comment lines and the other keys are unchanged.
* Start MutagenMon again: the file is not rewritten (same content).

**UT-66.2 — Editor fields (FR-35.6, FR-66.1)** 📋 ✅

* Open the "Mutagen monitor Configuration" tab. The Paths tab has a "Deploy
  path" box with a "..." folder browser; the Logging & notifications tab has
  "Notify on update available" (checked by default).
* Enter the deploy folder with the browser, Save, then "Reload config &
  restart": the file holds the path (backslashes escaped) and the box shows it
  after the reload.
* Empty the box and Save: accepted (Check reports no error).

**UT-66.3 — No update: the button stays "Check for new version" (FR-66.2, FR-66.3, FR-66.4)** 📋 ✅

* With `DeployPath` empty: the update button is not shown in the toolbar, no
  dialog, nothing in the log about updates. Entering a path and reloading the
  config makes the button appear as "Check for new version".
* With `DeployPath` pointing to a folder whose `MutagenMon.exe` is the same age
  as the running one, to a missing folder, to an unreachable share, or to a
  folder without `MutagenMon.exe`: the toolbar button stays "Check for new
  version" and no dialog appears by itself. Clicking it shows "MutagenMon is up
  to date." (same age) or "No comparison was possible: ..." (the other cases).
* The bottom toolbar has "Reload config & restart" and the update button on
  the left, and "Exit mutagen monitor" at the far right.

**UT-66.4 — The button and the notification (FR-66.2, FR-66.5, FR-66.6)** 📋 ✅

* Make `deploy\MutagenMon.exe` newer than the installed one, set `DeployPath`,
  then "Reload config & restart".
* A notification "Update available" appears. Open the status window: an
  update button reads "Update available" (it was "Check for new version") on a
  light blue background with bold text, clearly standing out from the other
  buttons; it is left of "Exit mutagen monitor", which stays at the far right.
* Reload again: the button is still there and no second notification appears.
* Set `NotifyUpdateAvailable` to false, make the deployed exe newer again and
  reload: the button reads "Update available" but there is no notification.
* Make the deployed exe older than the installed one and reload: the button
  goes back to "Check for new version" with the default grey, non-bold look.
* With the button reading "Check for new version", touch the deployed exe and
  click it: the update confirmation dialog opens directly (the "Update
  available" notification may also appear, once per build). Cancel: the button
  now reads "Update available" (no restart needed).
* During a reload, the button is disabled like the other toolbar buttons.

**UT-66.5 — Cancel (FR-66.7)** 📋 ✅

* With the button shown, click it: a dialog gives the deployed and running
  timestamps and says MutagenMon will close and restart.
* Click "Cancel": MutagenMon keeps running, nothing is copied, the button stays.

**UT-66.6 — The update replaces the files while running (FR-66.7)** 📋 ✅

* Put a visible change in the deploy folder (e.g. build a version with a
  different tooltip, or just add a `marker.txt` next to the exe and touch the
  exe). Keep a mutagen session running.
* Click "Update available" then "Update". MutagenMon closes, and within a few
  seconds starts again. `marker.txt` is now in the installation folder, the
  installed `MutagenMon.exe` has the deployed modification time, the button
  reads "Check for new version", and the `config` and `mutagen` folders of the installation are unchanged.
* `%TEMP%\MutagenMon-update.log` reports the copy, and the script
  `%TEMP%\MutagenMon-update-<pid>.cmd` is gone.
* The mutagen sessions kept synchronizing during the update.

**UT-66.7 — Unsaved script edits (FR-66.7 step 1)** 📋 ✅

* In the Scripts tab, edit a script without saving, then click "Update
  available" and "Update". The edit is saved before MutagenMon closes and is
  present after the restart.

**UT-66.8 — Copy failure keeps the installed version (FR-66.7 step 2)** 📋 ✅

* Make the deploy folder read-protected after the button appeared (or rename
  it), then update. MutagenMon restarts on the installed version, and the log
  states the copy failed.

**UT-66.9 — Next scheduled check in the log (FR-66.2a)** 📋 ✅

* Start MutagenMon with `DeployPath` set: the log has a line "Next scheduled
  update check at <date time>", about 2 hours after the start.
* With the deployed exe not newer than the installed one, reload the config,
  then click "Check for new version": a line is logged after
  each check and the announced time does not change.
* After the 2-hour check has run, the next announced time is about 2 hours
  later again.
* With `DeployPath` empty: no such line.

## Appendix — known, accepted gaps (do not report as bugs)

These are documented, intentional limitations of the current phase, not
defects:

* The three "generated placeholder" tray icons (`green-scan`,
  `green-timeout-white`, `green-timeout-red`, seen in UT-100.5/UT-100.10) are
  simple colored-circle stand-ins, not final design assets — see
  [03-tray-icon-requirements.md §3.1/§7.1](03-tray-icon-requirements.md).
* Duplicate session names (UT-1.2) are only logged, not shown in a popup
  — a deliberate, currently-accepted deviation from the legacy app.
* FR-11.1/FR-11.2/FR-11.3/FR-11.4 (new-conflict, auto-resolve,
  automatic-restart, and profile-update notifications), FR-12 (session
  profile change detection, including the FR-12.2 debounce), and FR-13
  (automatic session recovery, logged to the unified `mutagenMon.log` per
  FR-13.4) are all implemented. Only FR-14.2 (verbosity gate) remains
  deliberately unimplemented — see the ⏳ section above.
