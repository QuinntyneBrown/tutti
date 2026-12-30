#!/usr/bin/env bash
# Installs the Tutti node as a systemd user unit, so it runs in your session, starts when you sign in and restarts
# after a crash (L2-031, L2-041), links the tutti command into ~/.local/bin (L2-079), and unless --no-https serves
# the local node at https://tutti.local over a trusted local certificate (L2-058).
#
#   install.sh                 publish the node from this checkout (needs dotnet and npm) and install it
#   install.sh --app <dir>     install an already published node (a folder holding Tutti.Node)
#   install.sh --no-https      skip local https://tutti.local setup
#   install.sh --force         restart at once; otherwise an upgrade lets running jobs finish first (L2-279), for up to 4 hours
#                              (TUTTI_UPDATE_WAIT, in seconds), then exits with 75 and keeps the old version
#   install.sh --uninstall     stop and remove the units, gateway, system CA and marked hosts entry; your data is kept
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
# shellcheck source=lib.sh
. "$here/lib.sh"
# shellcheck source=../tutti-command.sh
. "$here/../tutti-command.sh"
# shellcheck source=../drain.sh
. "$here/../drain.sh"

target="${TUTTI_APP_DIR:-$HOME/.local/lib/tutti-node}"
app=""
host="tutti.local"
port="${Tutti__Web__Port:-7700}"
uninstall=0
force=""

while [ $# -gt 0 ]; do
  case "$1" in
    --uninstall) uninstall=1 ;;
    --app) app="${2:?--app needs a folder}"; shift ;;
    --host) host="${2:?--host needs a hostname}"; shift ;;
    --port) port="${2:?--port needs a port}"; shift ;;
    --no-https) host="" ;;
    --force) force=force ;;
    -h|--help) sed -n '2,11p' "$0"; exit 0 ;;
    *) echo "Usage: install.sh [--app <dir>] [--host <name> | --no-https] [--port <port>] [--force] [--uninstall]" >&2; exit 2 ;;
  esac
  shift
done

if [ "$uninstall" = 1 ]; then
  # The link points into the folder installed from, which --app may have named: it is Tutti's if it holds Tutti.Node.
  linked="$(readlink "$HOME/.local/bin/tutti" 2>/dev/null || true)"
  if [ -n "$linked" ] && [ -e "$(dirname "$linked")/Tutti.Node" ]; then from="$(dirname "$linked")"; else from="$target"; fi
  if [ -f "$(dirname "$(tutti_unit_path)")/tutti-source-watch.timer" ]; then
    systemctl --user disable --now tutti-source-watch.timer
    systemctl --user stop tutti-source-watch.service
    rm -f "$(dirname "$(tutti_unit_path)")"/tutti-source-watch.{service,timer}
  fi
  uninstall_linux_https "$from"
  uninstall_tutti_unit
  unlink_tutti_command "$from" "$HOME" .profile .bash_profile .zprofile
  exit 0
fi

data="$(tutti_linux_data_dir)"
trap 'tutti_drain_end "$data"' EXIT
version="$(cat "$repo/VERSION" 2>/dev/null || echo unknown)"
if [ -z "$app" ]; then
  case "$(uname -m)" in
    x86_64) rid=linux-x64 ;;
    aarch64|arm64) rid=linux-arm64 ;;
    *) echo "Unsupported processor: $(uname -m)" >&2; exit 1 ;;
  esac
  # Commits made while the jobs finish are built too, so they cost one restart and not one each.
  while :; do
    version="$(cat "$repo/VERSION" 2>/dev/null || echo unknown)"
    rm -rf "$target.new"
    (cd "$repo/frontend" && npm ci && npm run build)
    dotnet publish "$repo/backend/src/Tutti.Node" -c Release -r "$rid" --self-contained -o "$target.new"
    dotnet publish "$repo/backend/src/Tutti.Cli" -c Release -r "$rid" --self-contained -o "$target.new"
    tutti_drain "$data" "$version" "$force" || { code=$?; rm -rf "$target.new"; exit "$code"; }
    [ "$(cat "$repo/VERSION" 2>/dev/null || echo unknown)" = "$version" ] && break
    echo "A newer commit arrived. Building that one instead."
  done
  # The running node keeps the files it has open; the unit is restarted below.
  mkdir -p "$target"
  cp -a --remove-destination "$target.new/." "$target/"
  rm -rf "$target.new"
  app="$target"
  source_build=1
else
  tutti_drain "$data" "$version" "$force"
fi

app="$(cd "$app" && pwd)"
rm -f "$data/update/request" # the new node must not wait for its own update
issues_dir=""
if [ -d "$repo/.git" ] && [ -d "$repo/docs/issues" ]; then
  issues_dir="$repo/docs/issues"
fi
install_tutti_unit "$app" "$issues_dir"
# L2-079: tutti on the PATH of new terminals (login shells read ~/.profile, or ~/.bash_profile or ~/.zprofile if present).
link_tutti_command "$app" "$HOME" .profile .bash_profile .zprofile

if [ -n "$host" ]; then
  install_linux_https "$repo" "$app" "$host" "$port"
fi

if [ "${source_build:-}" = 1 ] && [ "$repo" = "$HOME/projects/tutti" ] && [ -d "$repo/.git" ] && [ -z "${TUTTI_WATCH_DEPLOY:-}" ]; then
  git -C "$repo" rev-parse HEAD > "$repo/.git/tutti-deployed"
  install_source_watch
fi
