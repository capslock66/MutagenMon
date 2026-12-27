# MCP Bridge — Requirements & Design

This document specifies the MutagenMon module that lets Claude Code, running
on a remote Linux server, call MCP stdio servers running on the developer's
Windows PC (Enterprise Architect first), through one SSH tunnel opened by the
PC.

**Status: not implemented.** Continues the FR numbering from
[07-session-management-requirements.md](07-session-management-requirements.md)'s
FR-68, as FR-69.

## Background

A PowerShell prototype (`ea-mcp.ps1`) relays a remote Unix socket to the
Sparx Systems Japan EA MCP server (`MCP3.exe`), one process per connection. It
was tested on Linux with a simulated MCP server only, not on Windows with EA.
MutagenMon already runs in the developer's interactive session from logon,
which the access to the open EA instance requires, so it can host this relay
and extend it to several MCP servers.

## Architecture

```
Linux server                                   Developer PC
Claude Code ── "ea"     ─┐                   ┌─ relay ── MCP3.exe
                         ├─ bridge.sock ═SSH═┤  (MutagenMon)
Claude Code ── "delphi" ─┘                   └─ relay ── another stdio MCP server
```

- One `ssh` process carries one remote forward: a Unix socket on the Linux
  server to a loopback TCP port on the PC.
- Each connection on the socket is independent. Its first line names the
  wanted MCP server; every following byte is relayed unchanged.
- Each connection gets its own MCP server process.

## Requirements

### Configuration

- FR-69.1: `config_mutagenmon.json` has one object key, `McpBridge`:

  | Member | Type | Default | Meaning |
  |---|---|---|---|
  | `Enabled` | boolean | `false` | Turns the module on |
  | `SshPath` | string | `C:\Windows\System32\OpenSSH\ssh.exe` | `ssh` binary of the tunnel, distinct from the top-level `SshPath` |
  | `Host` | string | `""` | SSH host or alias of the remote server |
  | `RemoteSocket` | string | `""` | Absolute path of the Unix socket on the remote server |
  | `Port` | integer | `0` | Loopback port on the PC; `0` lets the system choose a free one |
  | `RetrySeconds` | integer | `10` | Delay before the tunnel is restarted |
  | `NotifyTunnelFailure` | boolean | `true` | Notification when the tunnel fails |
  | `McpServers` | array | `[]` | MCP servers: `Name`, `Exe`, `Arguments`, `Enabled` (default `true`) |

- FR-69.2: An absent `McpBridge` key, or `Enabled` = `false`, means that no
  port is opened and no process is started.
- FR-69.3: The configuration is invalid when `Host` is empty, `RemoteSocket`
  does not start with `/`, `Port` is outside 0–65535, an MCP server has an
  empty `Exe`, or an MCP server name does not match `^[A-Za-z0-9_-]{1,64}$` or is used
  twice (case-insensitive). An invalid configuration keeps the module stopped,
  logs the reason and shows it in the status view. It never prevents
  MutagenMon from starting.

### Tunnel

- FR-70.1: The tunnel is one `ssh` process started without a shell or a
  window, with `-N -o BatchMode=yes -o ExitOnForwardFailure=yes
  -o ServerAliveInterval=30 -o ServerAliveCountMax=3 -o ConnectTimeout=15
  -R <RemoteSocket>:127.0.0.1:<port> -- <Host>`. No dedicated entry in
  `~/.ssh/config` is required.

  | Parameter | Purpose |
  |---|---|
  | `-N` | Runs no remote command: the connection only carries the forward |
  | `-o BatchMode=yes` | Never prompts (password, passphrase, host key): `ssh` fails instead, so the host key must already be known |
  | `-o ExitOnForwardFailure=yes` | `ssh` exits when the forward is refused, instead of staying connected without it |
  | `-o ServerAliveInterval=30` | Sends a keepalive after 30 seconds without data from the server |
  | `-o ServerAliveCountMax=3` | Closes the connection after 3 unanswered keepalives (dead link found in about 90 seconds) |
  | `-o ConnectTimeout=15` | Gives up a connection attempt after 15 seconds |
  | `-R <RemoteSocket>:127.0.0.1:<port>` | Creates the Unix socket on the Linux server and forwards its connections to the relay on the PC |
  | `--` | Ends the options, so that `Host` is never read as an option |
- FR-70.2: When the process exits, it is restarted after `RetrySeconds`,
  without limit, while the module is enabled.
- FR-70.3: The tunnel state is `Stopped`, `Connecting`, `Connected` or
  `Retrying`. A running `ssh` process alone does not mean `Connected`: the
  state requires evidence that the remote forward was accepted.
- FR-70.4: After a resume from sleep, the tunnel is restarted at once.
- FR-70.5: One notification is raised per outage, when `NotifyTunnelFailure`
  is `true` and the tunnel has not been `Connected` for three consecutive
  attempts.

### Relay

- FR-71.1: The relay listens on `127.0.0.1` only.
- FR-71.2: The first line of a connection, ended by LF (a preceding CR is
  ignored), is the MCP server name. The line is limited to 128 bytes and must
  arrive within 10 seconds.
- FR-71.3: The name is only used to look up an enabled entry of `McpServers`
  (case-insensitive). Nothing received from the network is used as a path, an
  argument or a command.
- FR-71.4: An unknown or disabled name, a missing or late first line, or an
  MCP server that cannot start closes the connection and logs a warning.
- FR-71.5: Bytes are copied in both directions without interpretation, and
  each block is flushed at once. Bytes received after the first line in the
  same read are forwarded to the MCP
  server.
- FR-71.6: Connections are served concurrently: a long call on one connection
  never delays another.
- FR-71.7: At most 16 connections are open at once; further ones are closed
  with a warning.

### Process lifetime

- FR-72.1: When a connection closes, the MCP server's standard input is
  closed;
  the process tree is killed if it has not exited after 5 seconds.
- FR-72.2: When an MCP server process exits, its connection is closed.
- FR-72.3: The standard error of every child process is read continuously.
- FR-72.4: No `ssh` or MCP server process survives MutagenMon, including when
  MutagenMon crashes or is killed. MutagenMon itself is never part of the
  mechanism that ensures this, so that a self-restart or an update script is
  not killed with it.
- FR-72.5: Exit, self-restart and update (FR-66.7) stop the tunnel, close
  every connection and stop every MCP server
  process.
- FR-72.6: "Reload config & restart" restarts the module only when the
  `McpBridge` object has changed. Open connections are kept otherwise.
- FR-72.7: A configured `Port` that is still held (previous instance ending)
  is retried every `RetrySeconds`.

### User interface

- FR-73.1: The status window has an "MCP" tab: tunnel state with the last
  error, the configured MCP servers, and the open connections (MCP
  server, process id,
  opening time).
- FR-73.2: The monitor configuration editor
  ([09-mutagen-monitor-config-editor-requirements.md](09-mutagen-monitor-config-editor-requirements.md))
  edits every member of `McpBridge`, including the MCP server list. `Host` offers
  the entries of `SshServers` and accepts free text.
- FR-73.3: Saving the configuration never loses or resets the `McpBridge`
  object.
- FR-73.4: The module does not change the tray icon or its tooltip, which report
  synchronization status only
  ([03-tray-icon-requirements.md](03-tray-icon-requirements.md)).
  **Open point:** whether the icon should also reflect the bridge state is to be
  decided later, possibly as a bonus at the end of development.

### Logging, security and reliability

- FR-74.1: Tunnel state changes, and the opening and end of each connection
  (MCP server name, process id, duration, reason) are logged.
- FR-74.2: The content exchanged with an MCP server
  (standard input and output) is
  never logged. Standard error lines are logged at `Debug`, cut at 500
  characters.
- FR-74.3: No failure of the module stops MutagenMon, delays session polling
  or blocks the UI thread.
- FR-74.4: No credential is stored (NFR-9). The SSH key is provided by
  `ssh-agent` or has no passphrase.

## Remote server setup (manual, outside MutagenMon)

- `socat` installed; `sshd` with `AllowStreamLocalForwarding yes` and
  `StreamLocalBindUnlink yes`.
- One Linux account per developer, and a socket folder with mode `700`.
- One entry per MCP server in `~/.claude.json`, for example:

  ```json
  "ea": {
    "type": "stdio",
    "command": "sh",
    "args": ["-c", "{ echo ea; cat; } | socat - UNIX-CONNECT:$HOME/.ea-mcp/bridge.sock"]
  }
  ```

  The prototype's entry, which sends no MCP server name, is not compatible.

## Security notes

- Any local program on the PC can connect to the loopback port while the
  module runs.
- Any process of the remote account, and the Linux server's administrators,
  can use every configured MCP server with the developer's Windows rights.
- An MCP server that builds projects can run code on the PC (build events). Such an
  MCP server must restrict itself to known project folders.

## Out of scope

- Writing MCP servers (the Delphi build MCP server is a separate project).
- HTTP transport.
- Several remote hosts at once.
- Automatic configuration of the remote server.

## Assumptions to verify before implementation

1. The Windows OpenSSH client can request a remote Unix socket forward.
2. A reliable, version-independent sign that the forward was accepted exists
   (candidate: the `ssh -v` output).
3. The `sh` + `socat` entry above reports a connection closed by the PC to
   Claude Code. `cat` may keep the pipeline alive until the next request; a
   small client script may be needed.
4. `MCP3.exe` works when its standard streams are redirected by a windowless
   process.
