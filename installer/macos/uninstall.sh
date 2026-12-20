#!/usr/bin/env bash
# Removes the Tutti LaunchAgents and the installed program. The node stops gracefully, so its running jobs are
# requeued for other computers (L2-041 AC2). Your data (~/Library/Application Support/Tutti, apart from bin) and
# logs stay; delete them yourself to forget this computer's identity and jobs.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=launchd.sh
source "$here/launchd.sh"

agents="$HOME/Library/LaunchAgents"
bootout_agent "$TUTTI_MDNS_LABEL"
bootout_agent "$TUTTI_GATEWAY_LABEL"
bootout_agent "$TUTTI_MENU_LABEL"
bootout_agent "$TUTTI_NODE_LABEL"
rm -f "$agents/$TUTTI_MENU_LABEL.plist" "$agents/$TUTTI_NODE_LABEL.plist" "$agents/$TUTTI_GATEWAY_LABEL.plist" "$agents/$TUTTI_MDNS_LABEL.plist"
rm -rf "$HOME/Library/Application Support/Tutti/gateway"
rm -rf "$HOME/Library/Application Support/Tutti/bin"
echo "Tutti is uninstalled. Your data is still in $HOME/Library/Application Support/Tutti."
