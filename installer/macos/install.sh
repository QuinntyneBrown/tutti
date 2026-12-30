#!/usr/bin/env bash
# Installs the Tutti node for the signed-in user as a LaunchAgent (L2-031, L2-041), with a menu-bar entry (L2-042).
#
#   installer/macos/install.sh [--skip-build] [--port <port>] [--host <name> | --no-https] [--force]
#
# An upgrade lets the running jobs finish first, for up to 4 hours (TUTTI_UPDATE_WAIT, in seconds), then exits with 75
# and keeps the old version. --force restarts at once (L2-279).
# Builds the UI, publishes a self-contained node into ~/Library/Application Support/Tutti/bin, writes
# ~/Library/LaunchAgents/to.tutti.node.plist and to.tutti.menu.plist, and starts both in gui/<uid>, the user's
# Aqua session, so agents and git use the user's keychain and credential helpers. Running it again upgrades.
# The tutti command is published beside the node and linked into ~/.local/bin, which new terminals find (L2-079).
# Unless --no-https, it also serves the UI at https://<name> (default tutti.local, L2-058): a local certificate,
# the gateway (to.tutti.gateway) and the Bonjour name (to.tutti.mdns). The gateway also serves the Issues Viewer at
# https://issues.<name> (L2-002 AC5), published over Bonjour (to.tutti.issues-mdns) and kept current from this
# checkout (to.tutti.issues-sync, L2-003 AC5).
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
# shellcheck source=launchd.sh
source "$here/launchd.sh"
# shellcheck source=local-ca.sh
source "$here/local-ca.sh"
# shellcheck source=../tutti-command.sh
source "$here/../tutti-command.sh"
# shellcheck source=../drain.sh
source "$here/../drain.sh"

build=1
force=""
port=7700
host=tutti.local
while [ $# -gt 0 ]; do
  case "$1" in
    --skip-build) build=0 ;;
    --force) force=force ;;
    --port) port="$2"; shift ;;
    --host) host="$2"; shift ;;
    --no-https) host="" ;;
    -h|--help) sed -n '2,17p' "$0"; exit 0 ;;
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

trap 'tutti_drain_end "$app"' EXIT
version="$(cat "$repo/VERSION" 2>/dev/null || echo unknown)"

if [ "$build" = 1 ]; then
  # Commits made while the jobs finish are built too, so they cost one restart and not one each.
  while :; do
    version="$(cat "$repo/VERSION" 2>/dev/null || echo unknown)"
    rm -rf "$bin.new"
    echo "Building the web UI…"
    (cd "$repo/frontend" && npm ci --no-audit --no-fund && npm run build)
    echo "Publishing the node ($rid, self-contained)…"
    dotnet publish "$repo/backend/src/Tutti.Node/Tutti.Node.csproj" -c Release -r "$rid" --self-contained -p:PublishSingleFile=false -o "$bin.new"
    echo "Publishing the tutti command…"
    dotnet publish "$repo/backend/src/Tutti.Cli/Tutti.Cli.csproj" -c Release -r "$rid" --self-contained -p:PublishSingleFile=false -o "$bin.new"
    # The menu-bar entry needs the Swift compiler from the Xcode command line tools; the node runs without it.
    if command -v swiftc >/dev/null 2>&1; then
      swiftc -O "$here/TuttiMenu.swift" -o "$bin.new/tutti-menu"
    else
      echo "No Swift compiler (xcode-select --install), so there is no menu-bar entry. Open http://localhost:$port/ instead." >&2
    fi
    tutti_drain "$app" "$version" "$force" || { code=$?; rm -rf "$bin.new"; exit "$code"; }
    [ "$(cat "$repo/VERSION" 2>/dev/null || echo unknown)" = "$version" ] && break
    echo "A newer commit arrived. Building that one instead."
  done
  # L2-321: install from this build only. Keep the scheduler's self-contained copy independent.
  feed="$(mktemp -d)"
  (
    trap 'rm -rf "$feed"' EXIT
    dotnet pack "$repo/backend/src/Tutti.Cli/Tutti.Cli.csproj" -c Release -o "$feed"
    dotnet tool update --global QuinntyneBrown.Tutti.Cli --version "$version" --source "$feed"
  )
  bootout_agent "$TUTTI_MENU_LABEL"
  bootout_agent "$TUTTI_NODE_LABEL" # a graceful stop: running jobs are requeued (L2-041 AC2)
  # bootout returns before the node has exited; give it 45 s to finish its graceful stop, then force it,
  # so the new build is not blocked by an old process that hangs while shutting down.
  for _ in $(seq 1 45); do pgrep -f "$bin/Tutti.Node" >/dev/null 2>&1 || break; sleep 1; done
  pkill -9 -f "$bin/Tutti.Node" 2>/dev/null || true
  rm -rf "$bin"
  mv "$bin.new" "$bin"
else
  tutti_drain "$app" "$version" "$force"
fi

# The user's PATH from a login shell, so agent CLIs and git resolve as they do in Terminal.
path="$(/bin/bash -lc 'printf %s "$PATH"' 2>/dev/null || true)"
path="${path:-/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin}"

printf '%s\n' "$version" > "$app/VERSION"

# Login and interactive zsh/bash, including a user-local .NET SDK.
tools="${DOTNET_CLI_HOME:-$HOME}/.dotnet/tools"
if [ -x "$tools/tutti" ]; then
  command_dir="$tools"
else
  command_dir="$bin" # prebuilt installation without a global tool
fi
for profile in .zprofile .zshrc .bashrc .profile; do
  [ -e "$HOME/$profile" ] || touch "$HOME/$profile"
done
link_tutti_command "$command_dir" "$HOME" .zprofile .zshrc .bashrc .profile .bash_profile
for profile in .zprofile .zshrc .bashrc .profile .bash_profile; do
  [ -f "$HOME/$profile" ] || continue
  if [ -x "$HOME/.dotnet/dotnet" ] && ! grep -qF 'Added by Tutti for the tutti command (runtime)' "$HOME/$profile"; then
    echo 'export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" # Added by Tutti for the tutti command (runtime)' >> "$HOME/$profile"
  fi
done

issues_dir=""
if [ -d "$repo/.git" ] && [ -d "$repo/docs/issues" ]; then
  issues_dir="$repo/docs/issues"
fi
render_node_plist "$bin" "$logs" "$path" "$issues_dir" > "$agents/$TUTTI_NODE_LABEL.plist"
tutti_drain_end "$app" # the new node must not wait for its own update
bootstrap_agent "$TUTTI_NODE_LABEL" "$agents/$TUTTI_NODE_LABEL.plist"
if [ -x "$bin/tutti-menu" ] || [ -f "$bin/tutti-menu" ]; then
  render_menu_plist "$bin" "$port" > "$agents/$TUTTI_MENU_LABEL.plist"
  bootstrap_agent "$TUTTI_MENU_LABEL" "$agents/$TUTTI_MENU_LABEL.plist"
fi

# L2-058: https://<host> through the gateway, with a certificate from a local CA and a Bonjour name.
if [ -n "$host" ]; then
  ensure_local_cert "$app/tls" "$host"
  trust_local_ca "$app/tls" "$host"
  mkdir -p "$app/gateway"
  # L2-075: the gateway also answers the Mac's network name on port 7443, and keeps its certificate with local-ca.sh.
  # L2-076: home-network.mjs decides which devices on the home network may connect there.
  cp "$repo/scripts/lib/gateway.mjs" "$repo/scripts/lib/issues-viewer-handler.mjs" "$repo/scripts/lib/network-cert.mjs" \
    "$repo/scripts/lib/home-network.mjs" "$here/local-ca.sh" "$app/gateway/"
  node_bin="$(PATH="$path" command -v node || echo /opt/homebrew/bin/node)"
  # L2-002 AC5, L2-003 AC5: the issues site, published once now, where the sync agent and the Git hooks publish it.
  issues_site=""
  if [ -f "$repo/scripts/sync-issues.sh" ] && [ -d "$repo/docs/issues" ]; then
    issues_site="$(/bin/bash "$repo/scripts/sync-issues.sh" --target)"
    TUTTI_ISSUES_SITE_DIR="$issues_site" /bin/bash "$repo/scripts/sync-issues.sh" --quiet \
      || echo "The issues site was not published; run scripts/sync-issues.sh to retry." >&2
  fi
  render_gateway_plist "$app" "$logs" "$host" "$port" "$node_bin" "$issues_site" > "$agents/$TUTTI_GATEWAY_LABEL.plist"
  bootstrap_agent "$TUTTI_GATEWAY_LABEL" "$agents/$TUTTI_GATEWAY_LABEL.plist"
  render_mdns_plist "$host" > "$agents/$TUTTI_MDNS_LABEL.plist"
  bootstrap_agent "$TUTTI_MDNS_LABEL" "$agents/$TUTTI_MDNS_LABEL.plist"
  if [ -n "$issues_site" ]; then
    render_mdns_plist "issues.$host" "$TUTTI_ISSUES_MDNS_LABEL" "Tutti Issues" > "$agents/$TUTTI_ISSUES_MDNS_LABEL.plist"
    bootstrap_agent "$TUTTI_ISSUES_MDNS_LABEL" "$agents/$TUTTI_ISSUES_MDNS_LABEL.plist"
    render_issues_site_plist "$repo" "$issues_site" "$logs" > "$agents/$TUTTI_ISSUES_SYNC_LABEL.plist"
    bootstrap_agent "$TUTTI_ISSUES_SYNC_LABEL" "$agents/$TUTTI_ISSUES_SYNC_LABEL.plist"
  fi
fi

# L2-031 AC1: wait for launchd to report the node running.
wait="${TUTTI_INSTALL_WAIT:-20}"
for _ in $(seq 1 "$wait"); do
  if launchctl print "gui/$uid/$TUTTI_NODE_LABEL" 2>/dev/null | grep -q "state = running"; then
    echo "Tutti is running at http://localhost:$port/ (version $(cat "$app/VERSION" 2>/dev/null))"
    [ -n "$host" ] && echo "Open https://$host/"
    [ -n "${issues_site:-}" ] && echo "The Issues Viewer is at https://issues.$host/"
    if [ -n "$host" ] && name="$(scutil --get LocalHostName 2>/dev/null)" && [ -n "$name" ]; then
      echo "On this Mac it also answers https://$(printf %s "$name" | tr '[:upper:]' '[:lower:]').local:7443/"
      # L2-076: other devices reach that address once the owner turns on home network access in Settings > Network.
      # With the macOS firewall on, macOS asks once whether node may accept incoming connections.
      fw=/usr/libexec/ApplicationFirewall/socketfilterfw
      if [ -x "$fw" ] && "$fw" --getglobalstate 2>/dev/null | grep -q "enabled"; then
        echo "The macOS firewall is on: when a phone or another computer first connects, choose Allow for node."
        echo "Or allow it now: sudo $fw --add $node_bin --unblockapp $node_bin"
      fi
    fi
    echo "It starts when you sign in and restarts if it stops. Logs: $logs/node.log"
    echo "In a new terminal, tutti --version checks the tutti command; tutti --help shows how to send jobs."
    if [ "$build" = 1 ] && [ "$repo" = "$HOME/projects/tutti" ] && [ -d "$repo/.git" ] && [ -z "${TUTTI_WATCH_DEPLOY:-}" ]; then
      git -C "$repo" rev-parse HEAD > "$repo/.git/tutti-deployed"
      install_source_watch
    fi
    exit 0
  fi
  sleep 1
done
echo "The Tutti service did not start. See $logs/node.log" >&2
exit 1
