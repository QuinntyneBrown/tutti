#!/usr/bin/env bash
# Removes the Tutti LaunchAgents and the installed program. The node stops gracefully, so its running jobs are
# requeued for other computers (L2-041 AC2). Your data (~/Library/Application Support/Tutti, apart from bin) and
# logs stay; delete them yourself to forget this computer's identity and jobs.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=launchd.sh
source "$here/launchd.sh"
# shellcheck source=../tutti-command.sh
source "$here/../tutti-command.sh"

agents="$HOME/Library/LaunchAgents"
bootout_agent "to.tutti.source-watch"
rm -f "$agents/to.tutti.source-watch.plist"
bootout_agent "$TUTTI_ISSUES_SYNC_LABEL"
bootout_agent "$TUTTI_ISSUES_MDNS_LABEL"
bootout_agent "$TUTTI_MDNS_LABEL"
bootout_agent "$TUTTI_GATEWAY_LABEL"
bootout_agent "$TUTTI_MENU_LABEL"
bootout_agent "$TUTTI_NODE_LABEL"
rm -f "$agents/$TUTTI_MENU_LABEL.plist" "$agents/$TUTTI_NODE_LABEL.plist" "$agents/$TUTTI_GATEWAY_LABEL.plist" "$agents/$TUTTI_MDNS_LABEL.plist" \
  "$agents/$TUTTI_ISSUES_MDNS_LABEL.plist" "$agents/$TUTTI_ISSUES_SYNC_LABEL.plist"
rm -rf "$HOME/Library/Application Support/Tutti/gateway"
tools="${DOTNET_CLI_HOME:-$HOME}/.dotnet/tools"
if [ "$(readlink "$HOME/.local/bin/tutti" 2>/dev/null || true)" = "$tools/tutti" ]; then
  if [ -x "$tools/tutti" ]; then dotnet tool uninstall --global QuinntyneBrown.Tutti.Cli; fi
  unlink_tutti_command "$tools" "$HOME" .zprofile .zshrc .bashrc .profile .bash_profile
else
  unlink_tutti_command "$HOME/Library/Application Support/Tutti/bin" "$HOME" .zprofile .zshrc .bashrc .profile .bash_profile
fi
rm -rf "$HOME/Library/Application Support/Tutti/bin"
echo "Tutti is uninstalled. Your data is still in $HOME/Library/Application Support/Tutti."
