# Session Management (Add / Edit / Delete) — Requirements & Design

This document specifies a new capability: creating, editing and deleting
synchronization sessions from the status view (FR-8), instead of only by
hand-editing `mutagen-create.bat` (FR-1.1) and restarting the application
or issuing "Reload config & restart" (FR-7.1).

**Status: implemented.** Everything below is built: the Core model/parser
(`MutagenMon.Core/Sessions/SessionCommandLine.cs`,
`SessionCommandLineParser.cs`, `SessionCommandLineEnumFormatting.cs`), the
file mutation (`SessionFileMutator.cs`), the live orchestration
(`SessionEditingService.cs`), and the App-layer UI (`SessionEditWindow.xaml`,
the status view's toolbar and grid column in `StatusWindow.xaml`). Manually
verified on Windows (2026-09-10).

**FR-16 was revised (2026-09-19) when the status view became a tabbed
control panel** — see `TABS_UI_PLAN.md` at the repository root for the full
plan. `StatusWindow` now hosts a `TabControl` (Sync is its first tab, with
more added tab by tab) plus a toolbar shared by every tab, below the
`TabControl`. As part of that change, "Reload config & restart" moved again
— out of the toolbar FR-16 describes below and into that new shared
toolbar, positioned left of "Exit mutagen monitor" (also relocated there
from the bottom action row). The toolbar FR-16 describes is now specific to
the Sync tab (Add, Pause/Resume sessions, Stop/Start sessions, Resolve conflicts — FR-56.1); other tabs have
their own, separate toolbars. FR-16.1's and FR-16.2's specifics about the
reload action's toolbar position and the exact `Grid.Row` it lived in are
superseded by this; FR-16.3 (icon choice)/FR-16.4/FR-16.5 (Stop/Start
placement, still right of Add) are unaffected.

Decisions below marked **(confirmed)** were settled with the user during
the design discussion that produced this document.

## Relationship to existing requirements

- Extends [01-functional-requirements.md](01-functional-requirements.md)
  FR-1.1 (session source of truth is `mutagen-create.bat`), FR-1.2 (name
  uniqueness), FR-7.1 (reload/recreate), FR-8 (status view grid), and
  FR-13.5 (terminate + recreate mechanics, which the Edit/Delete actions
  below reuse).
- Adds new functional requirements FR-16 through FR-28, continuing the
  numbering from `01-functional-requirements.md`'s FR-15. They are kept in
  this separate file rather than appended to `01-functional-requirements.md`
  because of their size and because they describe a not-yet-built feature
  rather than the current application.

## FR-16 — Status view toolbar

- FR-16.1: The status view (FR-8) MUST gain a toolbar above the sessions
  grid, containing:
  - An **"Add"** action (icon + label or icon with tooltip) that opens the
    add/edit window (FR-17) in "create" mode. Icon: `PackIconMaterial
    Kind="PlusThick"` (see FR-16.3 for the icon package).
  - The **"Reload config & restart mutagen"** action (FR-7.1), relocated
    here from the bottom button row **(confirmed)** — it no longer appears
    in the bottom `Grid.Row="2"` action row of `StatusWindow.xaml`.
- FR-16.2: The relocated reload action MUST keep its existing behavior and
  disabled-while-reloading state (FR-7.5, FR-8.5) unchanged — only its
  position and icon change here.
- FR-16.3: The reload action's icon MUST NOT be a generic circular
  "refresh" glyph **(confirmed)** — it needs to read as "reload
  configuration", not "refresh this view". Icon: `PackIconMaterial
  Kind="CogRefreshOutline"` **(confirmed)**. NuGet package for this and
  every other icon in this feature (Add/Edit/Delete, FR-17.1):
  **`MahApps.Metro.IconPacks.Material`** (installed: 6.2.1) — usable in
  plain WPF with no dependency on the MahApps.Metro control library,
  chosen over adding custom `.ico`/`.png` bitmap assets because it's
  vector (crisp at any toolbar/grid-cell size) and MIT/MS-PL licensed.
  The four `PackIconMaterialKind` names this feature uses
  (`PlusThick`/`PencilOutline`/`TrashCanOutline`/`CogRefreshOutline`)
  were confirmed to exist in that installed version before relying on
  them.
- FR-16.4: "Edit" and "Delete" are NOT toolbar actions — they exist only
  as the per-row icons described in FR-17 below **(confirmed: row icons
  only, no toolbar duplication)**.
- FR-16.5: **(new)** The **"Stop sessions"**/**"Start
  sessions"** toggle (FR-7.2) is also relocated into this toolbar,
  to the right of "Add" and "Pause sessions" — it no longer appears in the bottom
  `Grid.Row="3"` action row of `StatusWindow.xaml` (only "Exit mutagen
  monitor" remains there). Its label, click behavior, and
  disabled-while-reloading state (FR-7.5/FR-8.5) are unchanged — only its
  position changes. *(Revision: the toggle moved to the far right
  of the Sync toolbar, after "Resolve conflicts", to make room for the
  script combo and Run button — see
  [11-scripts-tab-requirements.md](11-scripts-tab-requirements.md) FR-56.1.)*
- FR-16.6: The Sync tab MUST show, in its first row above the toolbar, a
  hyperlink whose text is the sessions file path (`MutagenSessionsBatFile`,
  relative to the application directory). Clicking it MUST open the file in
  the default editor using the shell verb **"edit"**, and MUST NEVER run it
  (the default verb of a `.bat` is "open", which would execute it). If no
  "edit" verb is registered, the file MUST open in `notepad.exe`, never
  through "open". A missing file gives an information message and nothing
  else. The link text MUST follow a configuration reload.

## FR-17 — Grid row actions (Edit / Delete)

- FR-17.1: The sessions grid (FR-8.1) MUST gain a new leftmost column,
  before "Name", containing two small icon buttons per row: **Edit**
  (`PackIconMaterial Kind="PencilOutline"`) and **Delete**
  (`PackIconMaterial Kind="TrashCanOutline"`) — see FR-16.3 for the icon
  package. A conditional extra icon, "Accept deletion", is shown on rows
  halted by a root-emptying halt — see
  [12-halted-sessions-requirements.md](12-halted-sessions-requirements.md)
  FR-60.1.
- FR-17.2: Edit opens the add/edit window (FR-18) in "edit" mode,
  pre-populated from that row's session (FR-18, FR-26).
- FR-17.3: **(confirmed)** Delete MUST show a blocking confirmation
  dialog before doing anything: title `"Mutagen delete session"`, body
  `"Delete session <name> ?"`, two buttons **Yes** and **No** (both
  simply close the dialog). Declining (**No**) leaves everything
  unchanged. The dialog does not need to spell out that this also
  terminates the running session (FR-17.4) — implied by "delete". The dialog
  also offers to delete the folders of the session (FR-68).
- FR-17.4: Confirmed delete MUST, immediately **(confirmed: immediate
  apply)**:
  1. Request termination of the running session
     (`mutagen sync terminate <name>`), tolerating failure the same way
     FR-13.5 does (already-gone session must not block the rest of the
     deletion).
  2. Remove that session's line entirely from `mutagen-create.bat` (not
     just comment it out with `rem ` — leaving it as `rem `-prefixed would
     make it inert but still visible/confusing, and provides no benefit
     over just deleting it since the source of truth is the file itself,
     which is presumably under the user's own version control if history
     is wanted). It also removes the session's `@halted-auto-fix` directive
     line, if any ([12-halted-sessions-requirements.md](12-halted-sessions-requirements.md)
     FR-64.5).
  3. Remove the session from the live in-memory session list so the grid
     updates on the next render without waiting for a full reload.
- FR-17.5: If step 1 or 2 of FR-17.4 fails unexpectedly (e.g. the file is
  read-only, or a race with an external edit), the application MUST show
  an error dialog and MUST NOT silently drop the session from the grid if
  the file removal did not actually succeed (grid state must stay
  consistent with the file, which remains the source of truth per FR-1.1).

## FR-18 — Add/Edit window: identity fields

- FR-18.1: The window (title `"MutagenMon: Add session"` or
  `"MutagenMon: Edit session <name>"`) has three labeled single-line edit
  boxes at the top, in this order: **Name**, **Alpha**, **Beta**.
- FR-18.2: Name MUST be validated as: non-empty, containing no whitespace
  (consistent with FR-1.1's `--name=(\S+)` extraction — a name with a
  space would silently break re-parsing after save), and unique among all
  other currently-configured sessions (FR-1.2) — case-sensitive, matching
  `SessionDefinitionLoader`'s ordinal dictionary lookup. In edit mode, the
  session's own current name is excluded from the uniqueness check.
- FR-18.3: Alpha and Beta are the two synchronization endpoint
  paths/URLs, used as-is as the two positional arguments of
  `mutagen sync create <alpha> <beta> ...`. No format validation beyond
  non-empty is proposed here — mutagen itself already rejects malformed
  endpoint URLs when the command actually runs (FR-27).
- FR-18.4: Save is disabled until Name/Alpha/Beta are all non-empty and
  Name passes FR-18.2.
- FR-18.5: A small browse button sits to the right of the Alpha and Beta
  boxes. Clicking it opens a menu with two entries:
  - **"Browse local folder…"** opens the native WPF folder-selection
    dialog (`Microsoft.Win32.OpenFolderDialog`, pre-seeded with the box's
    current value if it's an existing local directory) and writes the
    chosen path verbatim into that box on confirmation.
  - **"Browse SSH server…"** opens a small dialog listing every server
    configured in `MutagenMonOptions.SshServers` (see
    09-mutagen-monitor-config-editor-requirements.md's "SSH servers
    editor design"), as a combo box the user picks one entry from. If the
    box's current value already starts with `"<host>:"` for one of those
    servers, that host is preselected on open (and auto-connects) instead
    of leaving the combo blank; if the value also has a path after the
    colon (e.g. `robbie:sources/mutagenMon`), the tree additionally
    auto-navigates down to and selects that path (each traversed level
    expanded, stopping at the deepest segment that actually exists if part
    of it doesn't). If no servers are configured, the dialog shows a
    message pointing at the "Mutagen monitor Configuration" tab instead of
    a usable combo. Selecting a server connects to it over SFTP (host
    resolved the same way the system `ssh`/`scp` binaries would — via
    `~/.ssh/config`, falling back to the alias itself, the current OS
    user, port 22, and a default private key under `~/.ssh` — see
    `MutagenMon.Core/Ssh/SshConnectionResolver.cs`) and shows its remote
    folders as a lazy-loading tree, rooted at the SFTP session's home
    directory: each folder fetches its own sub-folders from the server
    only the first time it's expanded, not upfront. Between the server
    combo and the tree, a read-only **"Selected"** box always mirrors what
    OK would currently write (e.g. `robbie:sources/mutagenMon`), updating
    live as the tree selection changes — empty while nothing is selected
    or connected. A **"New folder"** button creates a folder under the
    selected tree node (prompting for its name), immediately on the
    server, and adds/selects it in the tree — letting the user build a
    path level by level (e.g. create `sources`, select it, create `appman`
    under it) before clicking OK. OK writes `"<host>:<path relative to the
    home directory>"` into the box (e.g. `robbie:sources/appman`), or just
    `"<host>:"` if the home directory itself is selected.

## FR-19 — Sync mode

- FR-19.1: A **"Sync mode"** tab (see FR-19.3) contains a combobox with
  exactly these four values (mutagen's own sync mode values):
  `two-way-safe` (default/pre-selected), `two-way-resolved`,
  `one-way-safe`, `one-way-replica`.
- FR-19.2: **(confirmed)** Parsing recognizes `--mode`, `-m`, and
  `--sync-mode` as synonyms — all three set the same `Mode` field.
  `mutagen sync create --help` (checked 2026-09-09) confirms `-m,
  --mode` as the flag pair; the synchronization docs page separately
  lists `-m`/`--sync-mode`, suggesting `--sync-mode` is an older/alias
  name mutagen still accepts (still not independently confirmed against
  a live `mutagen` binary, but treated as equivalent per this
  **(confirmed)** decision rather than left as an unknown flag). This
  also fixes what manual testing found in the repo's own sample
  `mutagen-create.bat`, which uses `--sync-mode=two-way-resolved` — that
  now parses as `Mode = TwoWayResolved` instead of falling into "Unknown
  flags".
  Rendering, regardless of which synonym was in the source line, always
  emits the canonical `-m <value>` (never `--mode=`/`--sync-mode=`) —
  saving a session normalizes its mode flag to `-m`. The flag is **always**
  emitted, including for `two-way-safe`: a `sync create` without `-m` can
  resolve to a different effective mode (observed as `two-way-resolved`,
  silently overwriting beta), so the saved line must pin the selected mode.
  This is specific to the sync mode: for every other default-valued
  combobox in this window (FR-22 symlink mode, FR-23 watch mode, FR-24
  probe/scan mode, FR-25 stage mode), a flag is only emitted when the
  selected value differs from mutagen's own default for it.
- FR-19.3: Below the Name/Alpha/Beta boxes, every zone described by
  FR-19 through FR-26 (Sync mode, Ignore, Permissions, Symbolic links,
  Watching, Probing and scanning, Staging, Limit, and — when present —
  Unknown flags) is its own tab in a `TabControl` with
  `TabStripPlacement="Left"`: a vertical list of section names down the
  left side, the selected section's fields on the right. (Originally all
  of them together in one scrollable "Options" group box, top to bottom;
  switched to this left-hand section list once that single page grew too
  long to scroll through comfortably.)

## FR-20 — Ignore patterns

- FR-20.1: A multi-line text box **"Ignore"**, in its own tab (FR-19.3),
  one pattern per line.
- FR-20.2: Each non-empty line MUST map to its own repeated flag:
  `-i <patternN>` (one `-i` per line, not the comma-separated
  `--ignore=a,b` alternative form — repeated flags are simpler to
  round-trip line-by-line and avoid ambiguity if a pattern itself
  contains a comma).
- FR-20.3: Patterns are otherwise passed through verbatim (including a
  leading `!` for negation, per mutagen's git-like ignore syntax) — no
  syntax validation is proposed.
- FR-20.4: A pattern containing whitespace MUST be quoted in the
  generated batch-file line (`-i "pattern with spaces"`), consistent with
  Windows batch argument quoting.
- FR-20.5: **(confirmed)** A **"Ignore VCS directories"** checkbox,
  independent of the pattern list above, maps to
  `--ignore-vcs`/`--no-ignore-vcs`. It is **tri-state**: indeterminate
  (default) omits both flags (defers to whatever `~/.mutagen.yml` says
  globally), checked emits `--ignore-vcs`, unchecked emits
  `--no-ignore-vcs` — an explicit unchecked state is meaningfully
  different from "unset" here, unlike every other blank-means-omitted
  field in this window, because `--no-ignore-vcs` is itself a flag that
  overrides a possible global default rather than mutagen's built-in
  default.
- FR-20.6: **(confirmed)** A **"Use Docker ignore syntax"** checkbox,
  also independent of the pattern list, maps to `--ignore-syntax`:
  unchecked (default) omits the flag (native `mutagen` syntax), checked
  emits `--ignore-syntax=docker`.

## FR-21 — Permissions

- FR-21.1: **(confirmed)** A standalone **"Permissions mode"** combobox
  at the top of the zone — `portable` (default) / `manual` — with no
  link to the Owner/Group/File/Directory-mode rows below (no gating,
  greying-out, or validation between them; each is just its own
  independent flag). Maps to `--permissions-mode=<value>`, omitted when
  `portable` (FR-19.2's general default-omission rule).

- FR-21.2: A **"Permissions"** zone (its own tab per FR-19.3, alongside
  the Permissions mode combobox above), laid out as a 3-column grid — **Session** / **Alpha** / **Beta** — with one
  row per setting **(confirmed scope: owner + group + file/directory
  modes)**:
  | Row | Session flag | Alpha flag | Beta flag |
  |---|---|---|---|
  | Owner | `--default-owner=<owner>` | `--default-owner-alpha=<owner>` | `--default-owner-beta=<owner>` |
  | Group | `--default-group=<group>` | `--default-group-alpha=<group>` | `--default-group-beta=<group>` |
  | File mode | `--default-file-mode=<mode>` | `--default-file-mode-alpha=<mode>` | `--default-file-mode-beta=<mode>` |
  | Directory mode | `--default-directory-mode=<mode>` | `--default-directory-mode-alpha=<mode>` | `--default-directory-mode-beta=<mode>` |
- FR-21.3: Every cell is a plain edit box, blank by default; a blank cell
  means the corresponding flag is omitted entirely.
- FR-21.4: Owner/Group accept `id:<N>` (POSIX), `sid:<...>` (Windows), or
  a literal name. File/Directory mode accept octal (`0644`, `750`, ...);
  no client-side validation is proposed beyond non-empty — mutagen
  rejects malformed values itself.
- FR-21.5: **(confirmed)** Setting both a Session-column value and an
  Alpha/Beta value on the same row is allowed — the UI does not prevent
  it or enforce "one or the other". `mutagen sync create --help` lists
  each of these (e.g. `--default-owner` / `--default-owner-alpha` /
  `--default-owner-beta`) as three independent, ordinarily-parsed flags
  with no documented mutual-exclusion, consistent with the per-side flag
  simply overriding the session-wide default for that side only. This
  same reasoning applies identically to FR-23 (Watching), FR-24
  (Probing and scanning) and FR-25 (Staging), which share the same
  3-column layout — see FR-23.3, FR-24.3, FR-25.3.

## FR-22 — Symbolic links

- FR-22.1: A **"Symbolic links"** zone with a single combobox: `ignore`,
  `portable` (default), `posix-raw`. Maps to `--symlink-mode=<value>`,
  omitted when `portable` (FR-19.2's general default-omission rule). No
  per-side variant exists for this flag.

## FR-23 — Watching

- FR-23.1: A **"Watching"** zone using the same Session/Alpha/Beta
  3-column layout as Permissions (FR-21):
  | Row | Session flag | Alpha flag | Beta flag |
  |---|---|---|---|
  | Watch mode (combobox: `portable` default / `force-poll` / `no-watch`) | `--watch-mode=<value>` | `--watch-mode-alpha=<value>` | `--watch-mode-beta=<value>` |
  | Polling interval, seconds (numeric, default blank = mutagen's own 10s default) | `--watch-polling-interval=<n>` | `--watch-polling-interval-alpha=<n>` | `--watch-polling-interval-beta=<n>` |
- FR-23.2: Watch mode follows FR-19.2's general default-omission rule
  (flag omitted when the cell is left at/set to `portable`); polling
  interval is omitted whenever its cell is blank.
- FR-23.3: **(confirmed)** Combining Session and per-side values on the
  same row is allowed — resolved the same way as FR-21.5.

## FR-24 — Probing and scanning

- FR-24.1: A **"Probing and scanning"** zone, same 3-column layout:
  | Row | Session flag | Alpha flag | Beta flag |
  |---|---|---|---|
  | Probe mode (combobox: `probe` default / `assume`) | `--probe-mode=<value>` | `--probe-mode-alpha=<value>` | `--probe-mode-beta=<value>` |
  | Scan mode (combobox: `accelerated` default / `full`) | `--scan-mode=<value>` | `--scan-mode-alpha=<value>` | `--scan-mode-beta=<value>` |
- FR-24.2: Both rows follow FR-19.2's general default-omission rule
  (flag omitted when the cell is left at/set to its default value shown
  above).
- FR-24.3: **(confirmed)** Combining Session and per-side values on the
  same row is allowed — resolved the same way as FR-21.5.

## FR-25 — Staging

- FR-25.1: A **"Staging"** zone, same 3-column layout, single row:
  | Row | Session flag | Alpha flag | Beta flag |
  |---|---|---|---|
  | Stage mode (combobox: `mutagen` default / `neighboring`) | `--stage-mode=<value>` | `--stage-mode-alpha=<value>` | `--stage-mode-beta=<value>` |
- FR-25.2: Follows FR-19.2's general default-omission rule (flag omitted
  when the cell is left at/set to `mutagen`).
- FR-25.3: **(confirmed)** Combining Session and per-side values on the
  same row is allowed — resolved the same way as FR-21.5.

  > **Correction**: an earlier draft of this document listed a third
  > `internal` stage mode value, sourced from a documentation page
  > summary. The actual `mutagen sync create --help` output (checked
  > 2026-09-09) only lists `mutagen|neighboring` for `--stage-mode`
  > (and its `-alpha`/`-beta` variants) — `--help` is the ground truth
  > used here, so `internal` has been removed.

## FR-26 — Limits

- FR-26.1: A **"Limit"** zone with two plain fields (session-wide only —
  mutagen documents no per-side variant for either):
  - **Max staging file size**: free-text, human-friendly size (e.g.
    `1000 MB`) or a plain byte count. Maps to
    `--max-staging-file-size=<value>`, omitted when blank (mutagen's own
    default of unlimited).
  - **Max entry count**: numeric. Maps to `--max-entry-count=<value>`,
    omitted when blank.

## FR-27 — Command-line generation, parsing, and round-trip fidelity

- FR-27.1: **Edit mode parsing**: opening Edit on a row MUST parse that
  session's stored `mutagen-create.bat` line, extracting every flag
  recognized by FR-18 through FR-26 into its corresponding control.
- FR-27.2: **(confirmed)** Recognition works against a maintained
  dictionary of every flag documented in FR-19 through FR-26 (e.g.
  `-m`, `--default-owner`, `--default-owner-alpha`, ...), one
  entry per flag name, each knowing whether it takes a value (all of them
  do except `--ignore-vcs`/`--no-ignore-vcs`, which are boolean
  presence-only flags — every other recognized flag here takes exactly
  one value, either
  as `--flag=value` or as two separate tokens `--flag value`). Walking
  the line's tokens (after the positional alpha/beta and `--name=`),
  each token is looked up in the dictionary:
  - A match consumes that flag (and its value token, if not in `=` form)
    into the corresponding control (FR-19–FR-26).
  - A non-match starts a new **unknown flag unit**: the token itself,
    plus the following token as its value *unless* that following token
    itself looks like a flag (starts with `-`/`--`) or is the last token
    on the line — a heuristic, since an unrecognized flag's arity (does
    it take a value at all?) isn't known to the app.
- FR-27.3: **(confirmed)** Every unknown flag unit is shown in a
  dedicated **"Unknown flags"** tab (FR-19.3), with its tab header
  **rendered in red**. The tab is hidden/collapsed entirely from the
  left-hand section list when there are no unknown flag units (nothing to
  show, nothing to warn about). Inside it, one row per unknown flag
  unit: a **checkbox, checked by default**, followed by that unit's raw
  text (e.g. `☑ --foo-bar=baz`). Unchecking a row means "drop this on
  Save" — it will NOT be re-emitted into the regenerated line (FR-27.4);
  leaving it checked (the default) preserves it verbatim, so nothing is
  silently lost unless the user explicitly opts out.
- FR-27.4: **Save (both Add and Edit)** MUST, immediately **(confirmed:
  immediate apply, same as Delete/FR-17.4)**:
  1. Build the full command line in a fixed canonical order: `mutagen
     sync create <alpha> <beta> --name=<name>` followed by sync mode
     (FR-19), ignores (FR-20), permissions (FR-21), symlink mode (FR-22),
     watching (FR-23), probing/scanning (FR-24), staging (FR-25), limits
     (FR-26), then any still-**checked** unknown flag units (FR-27.3)
     appended last, in their original relative order; unchecked units are
     dropped.
  2. On Add: run the built `mutagen sync create ...` command to actually
     create the session, then append the line to `mutagen-create.bat`.
  3. On Edit: terminate the existing running session
     (`mutagen sync terminate <old-name>`, tolerating failure per
     FR-13.5), run the newly built `sync create` command, then replace
     that session's line in `mutagen-create.bat` **in place** (same file
     position) rather than moving it to the end.
  4. If the `mutagen` CLI call itself fails (invalid flag combination,
     unreachable endpoint, etc.), the window MUST show the CLI's error
     output and MUST NOT touch `mutagen-create.bat` — the file is only
     updated after the live command has succeeded, so the file and the
     running session-set never diverge. **The window itself MUST stay
     open** in this case, with every field exactly as the user left it,
     and MUST re-enable Save/Cancel for another attempt — closing first
     and reporting the failure afterwards would silently discard
     everything the user typed. (An earlier implementation got this
     wrong — the window closed immediately on Save, before the async CLI
     call even ran — confirmed by manual testing on both Add, which
     forced retyping the whole form, and Edit, whose just-added field
     came back blank on the next Edit; fixed by having Save raise an
     event instead of closing the window directly, with the caller only
     closing it once the CLI call has actually succeeded.)
- FR-27.4b: **Amendment.** The Add/Edit window has a further "Recovery"
  tab (per-session `@halted-auto-fix` directive), and an Edit whose only
  change is that directive MUST NOT terminate or recreate the session — see
  [12-halted-sessions-requirements.md](12-halted-sessions-requirements.md)
  FR-64 and FR-65.
- FR-27.5: After a successful Add/Edit, the status view's in-memory
  session list and grid MUST update immediately, without waiting for the
  next poll cycle or a manual reload.
  - **Current implementation note**: `SessionMonitorService` has no API to
    add, edit, or remove a single session from its already-running poll
    loop — it was built assuming a fixed session list, refreshed only by
    the full FR-7.1 "Reload config & restart" reload. The current
    implementation reuses that existing reload pathway after a successful
    Add/Edit/Delete to bring the change into the live grid, rather than
    patching the in-memory list directly. This is heavier than "immediately,
    without... a manual reload" as written above — it stops and restarts
    *every* configured session, not just the one that changed. A lighter
    incremental-update path on `SessionMonitorService` would be a real,
    separate piece of Core work, not yet done.

## FR-28 — Grid row action: view sync status

- FR-28.1: The sessions grid's leftmost column (FR-17.1) MUST gain a third
  icon button, placed **before** Edit (order: **View sync status, Edit,
  Delete**): `PackIconMaterial Kind="EyeOutline"` — matching the `...Outline`
  style of the existing Edit/Delete icons (see FR-16.3 for the icon
  package).
- FR-28.2: Clicking it runs `mutagen sync list -l <name>` for that row's
  session and displays the command's raw combined stdout/stderr output,
  verbatim and unparsed, in a dedicated popup
  (`SyncStatusDetailWindow`) — titled `MutagenMon: sync status - <name>`
  (see FR-28.8 for the timestamp suffix added to this title).
  Unlike `GenericMessageDialog` (fixed width, no scrolling, wrapping
  `TextBlock`), this window is resizable and its body is a scrollable,
  monospace, read-only (but text-selectable) box, since the CLI output is
  a multi-line fixed-width dump that can exceed a small fixed dialog.
- FR-28.3: If the command fails (non-zero exit, e.g. the session was just
  deleted, or `mutagen`/the daemon is unreachable), an error dialog is
  shown instead (same `MessageBox.Show` pattern as FR-17.5), and no popup
  with partial/stale content is displayed.
- FR-28.4: This is a read-only, on-demand action — it does not affect
  polling, the grid's own status column, or any other session state.
- FR-28.5: **(confirmed)** The popup MUST be non-modal (`Window.Show`, not
  `ShowDialog`) — the status view, and any other window, remain fully
  usable while it's open, and popups for different sessions can be open at
  once, side by side (see FR-28.9 for the same-session case).
- FR-28.6: **(confirmed)** The popup MUST include a **Refresh** button,
  anchored to the left edge (mirroring the status view's own left/right
  button grouping, FR-8.5) — its Close button stays anchored right.
  Clicking Refresh re-runs the FR-28.2 command for the same session and
  replaces the popup's content in place, without closing/reopening the
  window.
- FR-28.7: If a Refresh (FR-28.6) fails, the popup keeps showing its last
  successful content and an error dialog is shown (same message pattern as
  FR-28.3) — unlike the initial open, a failed refresh must not blank or
  close the popup.
- FR-28.8: **(confirmed)** The popup's title MUST show when its
  currently-displayed content was last retrieved: after both the initial
  fetch (FR-28.2) and every successful Refresh (FR-28.6), the title is
  `MutagenMon: sync status - <name> (<CCYY-MM-DD> - <HH:mm:ss>)`, e.g.
  `MutagenMon: sync status - t1 (2026-09-10 - 17:23:45)` — a failed
  Refresh (FR-28.7) does not update this timestamp, since the displayed
  content itself didn't change.
- FR-28.9: **(confirmed)** At most one sync status popup exists per
  session at a time. Clicking the eye icon for a session that already has
  its popup open (tracked by `App` keyed by session name) MUST bring that
  existing window to the front (restoring it first if minimized) instead
  of opening a duplicate — it does not re-run FR-28.2's command or refresh
  the title's timestamp; use the popup's own Refresh (FR-28.6) for that.

## FR-67 — Pause / Resume sessions

- FR-67.1: The sessions grid's leftmost column (FR-17.1) gains an icon button,
  placed **after View sync status and before Edit**. For a running session it
  shows `PackIconMaterial Kind="PauseCircleOutline"` (tooltip "Pause session")
  and runs `mutagen sync pause <name>`; while the session is paused it shows
  `Kind="PlayCircleOutline"` (tooltip "Resume session") and runs
  `mutagen sync resume <name>`. A session is paused when its `Status` starts
  with "Paused" (case-insensitive, surrounding brackets ignored). Pausing keeps
  the session history: resuming does not reset or recreate anything.
- FR-67.2: The Sync toolbar gains a **"Pause sessions"** / **"Resume sessions"**
  button placed immediately **right of "Add"** and left of "Stop sessions" (FR-16.5; toolbar order Add, Pause/Resume sessions, Stop/Start sessions, Resolve conflicts, all aligned left — FR-56.1). It
  runs `mutagen sync pause --all` / `mutagen sync resume --all`. It reads
  "Resume sessions" only when there is at least one session and every session
  is paused, and "Pause sessions" otherwise. `--all` also applies to Mutagen
  sessions that are not declared in the sessions file (created by another tool). Like FR-16.5's toggle it is
  disabled while a reload is in progress (FR-7.5/FR-8.5).
- FR-67.3: Neither action touches the monitoring state (FR-7.2): "Stop
  sessions" and these actions are independent. The grid and the button labels
  follow the real state on the next poll.
- FR-67.4: When the command fails (non-zero exit, `mutagen` unreachable), an
  error dialog is shown (same pattern as FR-28.3) and nothing else changes.
- FR-67.5: Known limitation: a paused session is not classified by the status
  state machine (FR-3), which leaves its previous code untouched, so the tray
  icon does not change because of a pause.

## FR-68 — Delete the folders together with a session

- FR-68.1: The Delete confirmation (FR-17.3) gains two checkboxes, one per side
  of the session — **Alpha: <url>** and **Beta: <url>** — under the text
  "Also delete, permanently, the folder of:". Both are **unchecked by default**.
  The folders are read from the session's line in `mutagen-create.bat` (FR-1.1),
  so they are known even when the session is not running. Alpha and beta are
  symmetric (Mutagen sessions are bidirectional): no side is called "source" or
  "destination", whatever the sync mode and whichever side is local. The two
  sides may both be local, both remote, or one of each. Answering **No** changes
  nothing, whatever the checkboxes.
- FR-68.2: When at least one folder can be deleted (FR-68.3) and the session is
  not known to be in sync, the dialog shows a warning line (⚠) for each reason,
  because the folder to delete may then hold the only copy of some files: the
  session has unresolved conflicts; it reports problems; its status is not
  "Watching for changes"; Mutagen does not report it at all (it may not be
  running). The warnings do not block anything.
- FR-68.3: A side whose checkbox cannot be offered is **disabled**, with
  "Cannot delete: <reason>" below it. The static guard, which needs no server
  call, refuses:
  - an endpoint that is not a local folder or an `[user@]host:path` SSH endpoint
    (for example `docker://...`, as FR-59.1);
  - a local path that is empty, relative, contains an undefined environment
    variable, does not exist, or is a symbolic link or a junction;
  - a local filesystem root, the user's profile folder or one of its parents, the
    Windows, Program Files and ProgramData folders (or a parent of them), and the
    folder MutagenMon runs from (or a parent of it), because deleting any of
    them would delete the application's own data;
  - a remote path that names the home folder of the SSH account (`~`, `.`, an
    empty path) or a parent (`..`), a top-level folder of the server (`/data`),
    or that contains a line break;
  - a local path written in a form the guard cannot compare safely: a device
    path (`\\?\...`), a stream suffix (`C:\...::$INDEX_ALLOCATION`), a UNC path
    to this machine (`\\localhost\C$\...`), or an 8.3 short name (`PROGRA~1`);
  - a folder that is the same as, contains, or lies inside a folder of **another**
    session of the sessions file (a duplicate name included): that other session
    would see the deletion and propagate it to its own other side. The reason
    names that session. The comparison is conservative (refusing too much is
    acceptable, missing an overlap is not): local folders are compared as written
    and as physical paths; SSH folders are compared on the same host (user name
    and case ignored), by path segments, with `.` dropped (`sources/x`,
    `~/sources/x` and `./sources/x` are the same); a path with `..` cannot be
    compared and counts as an overlap; a home-relative path against an absolute
    one counts as an overlap as soon as the absolute path has a run that matches
    the start of the relative one. The check is made again, on the sessions file
    as it is then, just before each folder is deleted;
  - a folder that cannot be inspected (access denied, I/O error): refused rather
    than guessed.
  A link or junction in a parent folder is resolved, chain included, and the guard
  and the deletion use the resulting physical path (a link as the folder itself is
  refused). A drive created with `subst` is not resolved: known limitation.
- FR-68.4: The deletion removes the folder itself with all its content. A local
  folder is deleted entry by entry (links are removed, never followed;
  read-only entries do not block). A remote folder is deleted over SSH, with the
  same invocation as FR-59: `ssh -tt -- <host> <command>`, every path quoted for
  the POSIX shell, bounded by `ScriptTimeoutSeconds`. The server first resolves,
  in one call, the physical absolute path of the folder (`cd -P ... && pwd -P`)
  and the physical home folder of the account; the guard is applied again on
  these: the folder must not be `/`, a top-level folder, the home folder or a
  parent of it. Only then `find '<root>' -xdev -delete` runs (it does not cross
  into other filesystems). A server that is not POSIX is refused.
  The folders go to neither the Recycle Bin nor any trash: the deletion is
  permanent.
- FR-68.5: When at least one checkbox is ticked, answering **Yes** opens a second
  confirmation with a **warning icon** (yellow triangle), titled "MutagenMon:
  delete folders", that lists each folder to delete ("Alpha: <url>") and says
  that the deletion is permanent. Its default answer is **No**; declining it
  cancels the whole deletion (the session is kept). With no checkbox ticked,
  there is no second confirmation and the deletion is exactly FR-17.4.
- FR-68.6: Order of the steps after the confirmations: first FR-17.4 (terminate
  the session, remove its line and its directive), then the folders. The session
  must be gone before a folder is deleted: otherwise Mutagen would see the
  deletion and propagate it to the other side. If FR-17.4 fails (FR-17.5), no
  folder is deleted. The same holds when the termination failed (tolerated by
  FR-17.4) and `mutagen sync list` still reports the session, or cannot be
  read: the line is removed, no folder is deleted, and a warning dialog says
  so. The listing is read once more just before the folders are deleted, in case
  the monitor recreated the session (FR-13) in the meantime. A failure on one folder (refused by the server-side guard,
  SSH error, timeout) does not undo the session deletion and does not stop the
  other folder: all failures are reported together in one error dialog ("Session
  '<name>' was deleted, but MutagenMon could not delete: ...") and logged. Each
  deleted folder is logged with its resolved path.

## Design: Add/Edit window layout (superseded — see FR-19.3)

The diagram below (all zones stacked inside one scrollable "Options" group
box) is the window's original layout, kept here for history. It was
replaced by the left-hand section list / right-hand detail layout
described in FR-19.3 once the single scrollable page grew unwieldy — see
the current diagram further down.

```
┌─ MutagenMon: Add session ──────────────────────────────────────────┐
│  Name       [________________________________]                    │
│  Alpha      [________________________________]                    │
│  Beta       [________________________________]                    │
│                                                                     │
│ ┌─ Options ────────────────────────────────────────────────────┐  │
│ │ Sync mode   [two-way-safe        ▾]                          │  │
│ │                                                               │  │
│ │ Ignore                                                       │  │
│ │ ┌───────────────────────────────────────────────────────┐   │  │
│ │ │ node_modules/                                          │   │  │
│ │ │ *.tmp                                                   │   │  │
│ │ │                                                          │   │  │
│ │ └───────────────────────────────────────────────────────┘   │  │
│ │ ☐ Ignore VCS directories (tri-state)  ☐ Use Docker ignore syntax │
│ │                                                               │  │
│ │ Permissions mode  [portable               ▾]                │  │
│ │ Permissions          Session        Alpha          Beta      │  │
│ │   Owner              [______]       [______]       [______]  │  │
│ │   Group              [______]       [______]       [______]  │  │
│ │   File mode           [______]       [______]       [______]  │  │
│ │   Directory mode       [______]       [______]       [______]  │  │
│ │                                                               │  │
│ │ Symbolic links      [portable            ▾]                  │  │
│ │                                                               │  │
│ │ Watching             Session        Alpha          Beta      │  │
│ │   Watch mode         [portable  ▾]  [       ▾]  [       ▾]   │  │
│ │   Polling interval(s) [______]       [______]       [______]  │  │
│ │                                                               │  │
│ │ Probing and scanning Session        Alpha          Beta      │  │
│ │   Probe mode          [probe    ▾]  [       ▾]  [       ▾]   │  │
│ │   Scan mode           [accelerated▾] [      ▾]  [       ▾]   │  │
│ │                                                               │  │
│ │ Staging               Session        Alpha          Beta      │  │
│ │   Stage mode          [mutagen  ▾]  [       ▾]  [       ▾]   │  │
│ │                                                               │  │
│ │ Limit                                                        │  │
│ │   Max staging file size [__________]                        │  │
│ │   Max entry count       [__________]                         │  │
│ └───────────────────────────────────────────────────────────────┘  │
│                                                                     │
│ ┌─ Unknown flags ── (title in red) ───────────────────────────┐   │  ← whole zone hidden if empty
│ │ ☑ --foo-bar=baz                                              │   │
│ │ ☑ --some-future-flag=value                                   │   │
│ └───────────────────────────────────────────────────────────────┘   │
│                                                                     │
│                                            [ Cancel ]  [ Save ]    │
└─────────────────────────────────────────────────────────────────────┘
```

### Current layout (FR-19.3)

```
┌─ MutagenMon: Add session ──────────────────────────────────────────┐
│  Name       [________________________________]                    │
│  Alpha      [________________________________]           [📁]     │
│  Beta       [________________________________]           [📁]     │
│                                                                     │
│ ┌────────────────┬──────────────────────────────────────────────┐ │
│ │ Sync mode       │ Sync mode   [two-way-safe        ▾]          │ │
│ │ Ignore          │                                              │ │
│ │ Permissions     │  (selected section's fields, same content    │ │
│ │ Symbolic links  │   as each zone in the superseded diagram      │ │
│ │ Watching        │   above — just one shown at a time instead    │ │
│ │ Probing & scan. │   of all of them stacked)                     │ │
│ │ Staging         │                                              │ │
│ │ Limit           │                                              │ │
│ │ Unknown flags † │                                              │ │
│ └────────────────┴──────────────────────────────────────────────┘ │
│                                                                     │
│                                            [ Cancel ]  [ Save ]    │
└─────────────────────────────────────────────────────────────────────┘
  † hidden from the list entirely when there are no unknown flags;
    its label is rendered in red when present.
```

Notes:
- `TabControl`/`TabItem` (`TabStripPlacement="Left"`) implements this
  directly — no custom ListBox-plus-content-swap code needed. Each tab's
  content is its own `ScrollViewer` around a `Label`+control `StackPanel`,
  so a section taller than the window (e.g. Permissions) scrolls on its
  own rather than requiring the whole window to grow.
- Each 3-column zone (Permissions/Watching/Probing&scanning/Staging) is
  plain, independently hand-written XAML (a `Grid` per zone) rather than
  a shared control template — reconsidered during implementation:
  repeating markup across four near-identical zones is normal/acceptable
  for declarative UI, and a generic templated control would have been
  more machinery than four small Grids warranted.

## Status view toolbar sketch (superseded — see the FR-16 revision note above)

This sketch predates the tabbed status view; it shows the Sync tab's own
toolbar, no longer the window's only toolbar (see `TABS_UI_PLAN.md`).

```
┌─ MutagenMon ────────────────────────────────────────────────────────────────┐
│ Sync │ Mutagen Configuration │ ...                                          │
├────┬──────┬─────────────┬───────────────────┬─────────┬─────────┬───────────┤
│ [+ Add] [Pause sessions] [■ Stop sessions] [Resolve conflicts]              │
├────┬──────┬─────────────┬───────────────────┬─────────┬─────────┬───────────┤
│    │ Name │ Mode        │ Status            │ Alpha   │ Beta    │ Last chg. │
├────┼──────┼─────────────┼───────────────────┼─────────┼─────────┼───────────┤
│👁✎🗑 │ web  │ two-way-safe│ ● Watching        │ /a/path │ /b/path │ 2h ago    │
├────┴──────┴─────────────┴───────────────────┴─────────┴─────────┴───────────┤
│ [⟲ Reload config & restart] [Exit mutagen monitor]        [Close]           │
└─────────────────────────────────────────────────────────────────────────────┘
```

`👁`/`✎`/`🗑` stand in for the actual View sync status/Edit/Delete icons
(`EyeOutline`/`PencilOutline`/`TrashCanOutline`, FR-28.1/FR-17.1); `⟲`
stands in for the reload icon (`CogRefreshOutline`), explicitly **not** a
plain circular refresh glyph per FR-16.3; `■` stands in for the plain-text
Stop/Start sessions toggle button (FR-16.5) — it has no icon. The
bottom row (Reload config & restart / Exit / Close) is shared by every tab,
not specific to Sync.

## Implementation

Built across `MutagenMon.Core/Sessions/` (`SessionCommandLine.cs`,
`SessionCommandLineParser.cs`, `SessionCommandLineEnumFormatting.cs`,
`SessionFileMutator.cs`, `SessionEditingService.cs`) and
`MutagenMon.App/` (`SessionEditWindow.xaml`/`.xaml.cs`,
`StatusWindow.xaml`/`.xaml.cs`, wired up in `App.xaml.cs`). Unit-tested in
`MutagenMon.Core.Tests` (parser round-trip, file mutation, editing-service
orchestration including the "must not touch the file on failure" cases).
Manually verified on Windows (2026-09-10).

FR-28 (view sync status) adds `IMutagenCliClient.GetSyncStatusDetailAsync`/
`MutagenCliClient.GetSyncStatusDetailAsync` (Core) and
`MutagenMon.App/SyncStatusDetailWindow.xaml`/`.xaml.cs`, wired up in
`StatusWindow.xaml`/`.xaml.cs` and `App.xaml.cs` the same way as Edit/
Delete. Not unit-tested, matching the rest of `IMutagenCliClient`'s
process-spawning methods (see that interface's remarks) — verified via
`UserTests.md` FR-28 instead.
