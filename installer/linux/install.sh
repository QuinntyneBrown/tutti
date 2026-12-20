#!/usr/bin/env bash
# Installs the Tutti node as a systemd user unit, so it runs in your session, starts when you sign in and restarts
# after a crash (L2-031, L2-041), and links the tutti command into ~/.local/bin (L2-079).
#
#   install.sh                 publish the node from this checkout (needs dotnet and npm) and install it
#   install.sh --app <dir>     install an already published node (a folder holding Tutti.Node)
#   install.sh --uninstall     stop and remove the unit; your data is kept
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
# shellcheck source=lib.sh
. "$here/lib.sh"
# shellcheck source=../tutti-command.sh
. "$here/../tutti-command.sh"

target="${TUTTI_APP_DIR:-$HOME/.local/lib/tutti-node}"
app=""
case "${1:-}" in
  --uninstall)
    uninstall_tutti_unit
    # The link points into the folder installed from, which --app may have named: it is Tutti's if it holds Tutti.Node.
    linked="$(readlink "$HOME/.local/bin/tutti" 2>/dev/null || true)"
    if [ -n "$linked" ] && [ -e "$(dirname "$linked")/Tutti.Node" ]; then from="$(dirname "$linked")"; else from="$target"; fi
    unlink_tutti_command "$from" "$HOME" .profile .bash_profile .zprofile
    exit 0 ;;
  --app) app="${2:?--app needs a folder}" ;;
  "") ;;
  *) echo "Usage: install.sh [--app <dir> | --uninstall]" >&2; exit 2 ;;
esac

if [ -z "$app" ]; then
  case "$(uname -m)" in
    x86_64) rid=linux-x64 ;;
    aarch64|arm64) rid=linux-arm64 ;;
    *) echo "Unsupported processor: $(uname -m)" >&2; exit 1 ;;
  esac
  (cd "$repo/frontend" && npm ci && npm run build)
  dotnet publish "$repo/backend/src/Tutti.Node" -c Release -r "$rid" --self-contained -o "$target"
  dotnet publish "$repo/backend/src/Tutti.Cli" -c Release -r "$rid" --self-contained -o "$target"
  app="$target"
fi

install_tutti_unit "$app"
# L2-079: tutti on the PATH of new terminals (login shells read ~/.profile, or ~/.bash_profile or ~/.zprofile if present).
link_tutti_command "$(cd "$app" && pwd)" "$HOME" .profile .bash_profile .zprofile
