#!/bin/bash
# Smoke test: checks the path from the Linux server to one MCP server on the
# developer PC, through the MutagenMon MCP bridge.
#
#   smoke-test.sh -> socat -> bridge.sock -> SSH tunnel -> MutagenMon -> MCP server
#
# It speaks MCP directly, without Claude Code.
# Usage: bash smoke-test.sh [server-name] [socket]

NAME=${1:-ea}                              # Name of an entry of McpServers
SOCKET=${2:-$HOME/.ea-mcp/bridge.sock}     # Value of McpBridge.RemoteSocket
TIMEOUT=20                                 # Seconds to wait for each answer

fail() { echo "FAILED: $1" >&2; exit 1; }

# Sends one line. MCP over stdio uses one line per message.
send() { printf '%s\n' "$1" >&"$TO_SERVER"; }

# Reads lines until the answer with the given id arrives, then stores it in ANSWER.
# Other lines, such as server notifications, are skipped.
receive() {
    local pattern="\"id\"[[:space:]]*:[[:space:]]*$1[[:space:]]*[,}]"
    while IFS= read -r -t "$TIMEOUT" ANSWER <&"$FROM_SERVER"; do
        [[ $ANSWER =~ $pattern ]] && return 0
    done
    return 1
}

# Step 1: the socket exists only after the PC has opened its tunnel.
echo "Step 1/4  Look for the socket"
[ -S "$SOCKET" ] || fail "$SOCKET not found. Check the MCP tab of MutagenMon on the PC."
echo "          OK: $SOCKET"

# Step 2: connect with socat, as Claude Code does. The first line names the server.
echo "Step 2/4  Ask for '$NAME' and send 'initialize'"
coproc SERVER { exec socat - "UNIX-CONNECT:$SOCKET"; }
FROM_SERVER=${SERVER[0]}
TO_SERVER=${SERVER[1]}
trap '' PIPE   # Report a closed connection as a failed step instead of stopping silently
send "$NAME" 2>/dev/null
send '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"smoke-test","version":"1.0"}}}' 2>/dev/null
receive 1 2>/dev/null || fail "no answer from '$NAME'. Read the MutagenMon log on the PC."
[[ $ANSWER == *'"serverInfo"'* ]] || fail "unexpected answer: $ANSWER"
echo "          OK: $(grep -oE '"serverInfo"[[:space:]]*:[[:space:]]*\{[^}]*\}' <<<"$ANSWER")"

# Step 3: MCP requires this confirmation before any other request. It has no answer.
echo "Step 3/4  Confirm with 'notifications/initialized'"
send '{"jsonrpc":"2.0","method":"notifications/initialized"}' 2>/dev/null || fail "connection closed."
echo "          OK: sent"

# Step 4: ask which tools the server offers and print their names.
echo "Step 4/4  Ask for the tools with 'tools/list'"
send '{"jsonrpc":"2.0","id":2,"method":"tools/list"}' 2>/dev/null || fail "connection closed."
receive 2 2>/dev/null || fail "no answer to tools/list."
TOOLS=$(grep -oE '"name"[[:space:]]*:[[:space:]]*"[^"]+"' <<<"$ANSWER" | cut -d'"' -f4)
[ -n "$TOOLS" ] || fail "no tool in the answer: $ANSWER"
echo "          OK: $(wc -l <<<"$TOOLS") tools"
sed 's/^/            - /' <<<"$TOOLS"

echo "PASSED: the server reaches '$NAME'. Next, check /mcp in Claude Code."
