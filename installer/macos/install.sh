#!/usr/bin/env bash
# Installs the Tutti node for the signed-in user as a LaunchAgent (L2-031, L2-041), with a menu-bar entry (L2-042).
#
#   installer/macos/install.sh [--skip-build] [--port <port>]
#
# Builds the UI, publishes a self-contained node into ~/Library/Application Support/Tutti/bin, writes
# ~/Library/LaunchAgents/to.tutti.node.plist and to.tutti.menu.plist, and starts both in gui/<uid>, the user's
# Aqua session, so agents and git use the user's keychain and credential helpers. Running it again upgrades.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
# shellcheck source=launchd.sh
source "$here/launchd.sh"

build=1
port=7700
while [ $# -gt 0 ]; do
  case "$1" in
    --skip-build) build=0 ;;
    --port) port="$2"; shift ;;
    -h|--help) sed -n '2,9p' "$0"; exit 0 ;;
    *) echo "Unknown option $1" >&2; exit 2 ;;
  esac
  shift
done

[ "$(uname -s)" = "Darwin" ] || { echo "This installer is for macOS." >&2; exit 1; }

app="$HOME/Library/Application Support/Tutti"
bin="$app/bin"
logs="$HOME/Library/Logs/Tutti"
agents="$HOME/Library/LaunchAgents"
uid="$(id -u)"
case "$(uname -m)" in arm64) rid=osx-arm64 ;; *) rid=osx-x64 ;; esac
mkdir -p "$app" "$logs" "$agents"

if [ "$build" = 1 ]; then
  echo "Building the web UI…"
  (cd "$repo/frontend" && npm ci --no-audit --no-fund && npm run build)
  echo "Publishing the node ($rid, self-contained)…"
  dotnet publish "$repo/backend/src/Tutti.Node/Tutti.Node.csproj" -c Release -r "$rid" --self-contained -p:PublishSingleFile=false -o "$bin.new"
  # The menu-bar entry needs the Swift compiler from the Xcode command line tools; the node runs without it.
  if command -v swiftc >/dev/null 2>&1; then
    swiftc -O "$here/TuttiMenu.swift" -o "$bin.new/tutti-menu"
  else
    echo "No Swift compiler (xcode-select --install), so there is no menu-bar entry. Open http://localhost:$port/ instead." >&2
  fi
  bootout_agent "$TUTTI_MENU_LABEL"
  bootout_agent "$TUTTI_NODE_LABEL" # a graceful stop: running jobs are requeued (L2-041 AC2)
  rm -rf "$bin"
  mv "$bin.new" "$bin"
fi

# The user's PATH from a login shell, so agent CLIs and git resolve as they do in Terminal.
path="$(/bin/bash -lc 'printf %s "$PATH"' 2>/dev/null || true)"
path="${path:-/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin}"

render_node_plist "$bin" "$logs" "$path" > "$agents/$TUTTI_NODE_LABEL.plist"
bootstrap_agent "$TUTTI_NODE_LABEL" "$agents/$TUTTI_NODE_LABEL.plist"
if [ -x "$bin/tutti-menu" ] || [ -f "$bin/tutti-menu" ]; then
  render_menu_plist "$bin" "$port" > "$agents/$TUTTI_MENU_LABEL.plist"
  bootstrap_agent "$TUTTI_MENU_LABEL" "$agents/$TUTTI_MENU_LABEL.plist"
fi

# L2-031 AC1: wait for launchd to report the node running.
wait="${TUTTI_INSTALL_WAIT:-20}"
for _ in $(seq 1 "$wait"); do
  if launchctl print "gui/$uid/$TUTTI_NODE_LABEL" 2>/dev/null | grep -q "state = running"; then
    echo "Tutti is running at http://localhost:$port/"
    echo "It starts when you sign in and restarts if it stops. Logs: $logs/node.log"
    exit 0
  fi
  sleep 1
done
echo "The Tutti service did not start. See $logs/node.log" >&2
exit 1
