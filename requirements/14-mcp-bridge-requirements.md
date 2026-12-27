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
The tunnel needs its own SSH connection because Claude Desktop
[turns port forwarding off](https://code.claude.com/docs/en/desktop-ssh) on the
one it opens.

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

## Linux server setup (manual, outside MutagenMon)

### Once per server, by an administrator

- Install `socat`: `sudo apt install socat`.
- Create `/etc/ssh/sshd_config.d/mcp-bridge.conf`; the second line lets `sshd`
  replace a socket left behind by a dropped connection:

  ```
  AllowStreamLocalForwarding yes
  StreamLocalBindUnlink yes
  ```

- Check and reload: `sudo sshd -t && sudo systemctl reload ssh`.

### Once per developer

- One Linux account per developer: with a shared account, the last PC to
  connect takes over the socket.
- Create the socket folder of `RemoteSocket`:
  `mkdir -p ~/.ea-mcp && chmod 700 ~/.ea-mcp`.
- Add the public SSH key of the PC to `~/.ssh/authorized_keys`.
- Merge one entry per MCP server into `mcpServers` in `~/.claude.json`, without
  overwriting the file. Entries differ only by their key and the name sent:

  ```json
  {
    "mcpServers": {
      "ea": {
        "type": "stdio",
        "command": "sh",
        "args": ["-c", "{ echo ea; cat; } | socat - UNIX-CONNECT:$HOME/.ea-mcp/bridge.sock"]
      }
    }
  }
  ```

  The prototype's entry, which sends no MCP server name, is not compatible.

### Verification, in this order

1. `ls -l ~/.ea-mcp` lists `bridge.sock` with mode `srw-------`.
2. [`bash smoke-test.sh ea`](mcp-bridge/smoke-test.sh) ends with `PASSED`. It
   sends the server name, then `initialize` and `tools/list`, without Claude
   Code.
3. In Claude Code, `/mcp` lists `ea` as connected.
4. A question on the model ("List the root packages of the open EA model")
   returns the content shown by EA.

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| `No such file or directory` on `bridge.sock` | The tunnel was never opened | Check the "MCP" tab on the PC |
| `Connection refused` on `bridge.sock` | The tunnel is closed, the socket is left over | Restart the tunnel on the PC |
| The connection closes at once | Unknown or disabled name, or the MCP server cannot start | Read the MutagenMon log |
| `ea` is disconnected after the PC slept | The connection was lost with the tunnel | Reconnect with `/mcp` (to be verified during the pilot) |
| EA tools time out | EA is closed or shows a dialog | Open the model, close the dialog |

## Developer PC setup (manual, outside MutagenMon)

### Enterprise Architect

- The 32-bit edition of EA for `.eapx` models: the 64-bit edition (16.0 and
  later) cannot open them, the alternative being a migration to `.qea`. Build
  1721 is not supported by the MCP add-in.
- .NET Desktop Runtime 10 (presumably x86 with 32-bit EA, to be confirmed
  during the pilot).
- `MCP_EA_x86.msi` from [Sparx Systems Japan](https://www.sparxsystems.jp/en/MCP/);
  `MCP_EA_x64.msi` with 64-bit EA and a `.qea` model.
- The matching entry of `McpServers`:

  ```json
  {
    "Name": "ea",
    "Exe": "C:\\Program Files (x86)\\Sparx Systems\\EA\\MCP_Server\\MCP3.exe",
    "Arguments": "-setTimeout 60"
  }
  ```

- EA is open on the model, in a single instance: the vendor does not say which
  instance answers. MutagenMon does not run elevated.

### SSH

- The key is loaded in the Windows `ssh-agent` service, or has no passphrase.
- `ssh <Host>` has been run once by hand and the host key checked before being
  accepted.
- The `~/.ssh/config` entry of `Host` declares no forward (`LocalForward`,
  `RemoteForward`, `DynamicForward`): it would be added to the tunnel's one and,
  with `ExitOnForwardFailure=yes`, could make `ssh` exit.

### Migration from the prototype

- Stop `ea-mcp.ps1` and remove its task:
  `Unregister-ScheduledTask -TaskName ea-mcp`.
- Do not use the `robbie-ea` entry as `Host`: it declares a `RemoteForward`.
- Replace the `ea` entry of `~/.claude.json` on the server.

## Security notes

- Any local program on the PC can connect to the loopback port while the
  module runs.
- Any process of the remote account, and the Linux server's administrators,
  can use every configured MCP server with the developer's Windows rights.
- An MCP server that builds projects can run code on the PC (build events). Such an
  MCP server must restrict itself to known project folders.
- The EA MCP server is read-only by default. `-enableEdit` is added to
  `Arguments` only after a backup of the model. `-enableDelete` is never used:
  in the vendor's own tests, a request to delete tagged values once removed the
  whole package.
- The model content that Claude requests is sent to the AI service, like any
  other context.
- MCP stdio servers run outside the Claude Code Bash sandbox: `socat` has the
  developer's normal rights on the Linux server. Its command line is fixed in
  `~/.claude.json`, so Claude only reaches the tools of the MCP server. On the
  Linux server:
  - do not enable `sandbox.network.allowAllUnixSockets`, which would let Bash
    connect to the socket directly, bypassing the MCP tool permissions;
  - deny Claude any write to `~/.claude.json`, where the command could be
    replaced by another one running outside the sandbox.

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
