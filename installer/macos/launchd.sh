#!/usr/bin/env bash
# launchd helpers for the Tutti node on macOS (L2-031, L2-041). Source this file; it defines functions only.
#
#   render_node_plist   <bin-dir> <log-dir> <path> [<issues-dir>]  -> stdout   the node, a KeepAlive LaunchAgent in the Aqua session
#   render_menu_plist   <bin-dir> <port>             -> stdout   the menu-bar entry with the node's address
#   bootstrap_agent     <label> <plist-file>                     (re)load a LaunchAgent in gui/<uid>
#   bootout_agent       <label>                                  unload it

TUTTI_NODE_LABEL="to.tutti.node"
TUTTI_MENU_LABEL="to.tutti.menu"

_xml_escape() {
  # sed rather than ${var//…}: "&" in a replacement differs between bash 3.2 (macOS /bin/bash) and bash 5.
  printf '%s' "$1" | sed -e 's/&/\&amp;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g' -e 's/"/\&quot;/g'
}

render_node_plist() {
  local bin log path issues_dir="" issues_env=""
  bin="$(_xml_escape "$1")"
  log="$(_xml_escape "$2")"
  path="$(_xml_escape "$3")"
  if [ $# -ge 4 ] && [ -n "$4" ]; then
    issues_dir="$(_xml_escape "$4")"
    issues_env="
    <key>Tutti__Issues__Directory</key>
    <string>${issues_dir}</string>"
  fi
  # KeepAlive restarts the node whenever it exits; ThrottleInterval 5 keeps that under 10 s (L2-041 AC1).
  # ExitTimeOut leaves room for the 30 s stop grace before launchd sends SIGKILL.
  cat <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key>
  <string>${TUTTI_NODE_LABEL}</string>
  <key>ProgramArguments</key>
  <array>
    <string>${bin}/Tutti.Node</string>
  </array>
  <key>WorkingDirectory</key>
  <string>${bin}</string>
  <key>EnvironmentVariables</key>
  <dict>
    <key>PATH</key>
    <string>${path}</string>
    <key>ASPNETCORE_ENVIRONMENT</key>
    <string>Production</string>${issues_env}
  </dict>
  <key>LimitLoadToSessionType</key>
  <string>Aqua</string>
  <key>ProcessType</key>
  <string>Interactive</string>
  <key>RunAtLoad</key>
  <true/>
  <key>KeepAlive</key>
  <true/>
  <key>ThrottleInterval</key>
  <integer>5</integer>
  <key>ExitTimeOut</key>
  <integer>60</integer>
  <key>StandardOutPath</key>
  <string>${log}/node.log</string>
  <key>StandardErrorPath</key>
  <string>${log}/node.log</string>
</dict>
</plist>
PLIST
}

render_menu_plist() {
  local bin port
  bin="$(_xml_escape "$1")"
  port="$(_xml_escape "${2:-7700}")"
  cat <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key>
  <string>${TUTTI_MENU_LABEL}</string>
  <key>ProgramArguments</key>
  <array>
    <string>${bin}/tutti-menu</string>
    <string>http://localhost:${port}/</string>
  </array>
  <key>LimitLoadToSessionType</key>
  <string>Aqua</string>
  <key>ProcessType</key>
  <string>Interactive</string>
  <key>RunAtLoad</key>
  <true/>
</dict>
</plist>
PLIST
}

bootstrap_agent() {
  local label="$1" plist="$2" domain
  domain="gui/$(id -u)"
  launchctl bootout "$domain/$label" >/dev/null 2>&1 || true
  # bootout returns before launchd has finished unloading the old job; retry until it has.
  local try
  for try in 1 2 3 4 5 6 7 8 9 10; do
    launchctl bootstrap "$domain" "$plist" 2>/dev/null && return 0
    sleep 1
  done
  launchctl bootstrap "$domain" "$plist"
}

bootout_agent() {
  launchctl bootout "gui/$(id -u)/$1" >/dev/null 2>&1 || true
}

# L2-058: the HTTPS gateway for https://<hostname>, kept alive in the Aqua session.
#   render_gateway_plist <app-dir> <log-dir> <hostname> <node-port> <node-binary> [<issues-site>]
# With <issues-site>, the gateway also serves the Issues Viewer at issues.<hostname> from it (L2-002 AC5).
TUTTI_GATEWAY_LABEL="to.tutti.gateway"
TUTTI_MDNS_LABEL="to.tutti.mdns"
TUTTI_ISSUES_MDNS_LABEL="to.tutti.issues-mdns"
TUTTI_ISSUES_SYNC_LABEL="to.tutti.issues-sync"

render_gateway_plist() {
  local app log host port node issues=""
  app="$(_xml_escape "$1")"
  log="$(_xml_escape "$2")"
  host="$(_xml_escape "$3")"
  port="$(_xml_escape "${4:-7700}")"
  node="$(_xml_escape "${5:-/opt/homebrew/bin/node}")"
  if [ -n "${6:-}" ]; then
    issues="
    <key>TUTTI_ISSUES_HOSTNAME</key>
    <string>issues.${host}</string>
    <key>TUTTI_ISSUES_ROOT</key>
    <string>$(_xml_escape "$6")</string>"
  fi
  cat <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key>
  <string>${TUTTI_GATEWAY_LABEL}</string>
  <key>ProgramArguments</key>
  <array>
    <string>${node}</string>
    <string>${app}/gateway/gateway.mjs</string>
  </array>
  <key>EnvironmentVariables</key>
  <dict>
    <key>TUTTI_PUBLIC_HOSTNAME</key>
    <string>${host}</string>
    <key>TUTTI_UPSTREAM_HOST</key>
    <string>127.0.0.1:${port}</string>
    <key>TUTTI_API_URL</key>
    <string>http://127.0.0.1:${port}</string>
    <key>TUTTI_GATEWAY_BIND</key>
    <string>::</string>
    <key>TUTTI_HTTPS_PORT</key>
    <string>443</string>
    <key>TUTTI_HTTP_PORT</key>
    <string>80</string>
    <key>TUTTI_TLS_CERT</key>
    <string>${app}/tls/${host}.pem</string>
    <key>TUTTI_TLS_KEY</key>
    <string>${app}/tls/${host}-key.pem</string>
    <key>TUTTI_TLS_DIR</key>
    <string>${app}/tls</string>
    <key>TUTTI_CA_SCRIPT</key>
    <string>${app}/gateway/local-ca.sh</string>
    <key>TUTTI_NETWORK_PORT</key>
    <string>7443</string>
    <key>TUTTI_NETWORK_STATE</key>
    <string>${app}/home-network.json</string>${issues}
  </dict>
  <key>LimitLoadToSessionType</key>
  <string>Aqua</string>
  <key>RunAtLoad</key>
  <true/>
  <key>KeepAlive</key>
  <true/>
  <key>ThrottleInterval</key>
  <integer>5</integer>
  <key>StandardOutPath</key>
  <string>${log}/gateway.log</string>
  <key>StandardErrorPath</key>
  <string>${log}/gateway.log</string>
</dict>
</plist>
PLIST
}

# L2-058: publish <hostname> as 127.0.0.1 over Bonjour, so it resolves without editing /etc/hosts.
#   render_mdns_plist <hostname> [<label>] [<service-name>]
# L2-002 AC5: a second agent publishes issues.<hostname>, under its own label and service name.
render_mdns_plist() {
  local host label service
  host="$(_xml_escape "$1")"
  label="$(_xml_escape "${2:-$TUTTI_MDNS_LABEL}")"
  service="$(_xml_escape "${3:-Tutti}")"
  cat <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key>
  <string>${label}</string>
  <key>ProgramArguments</key>
  <array>
    <string>/usr/bin/dns-sd</string>
    <string>-P</string>
    <string>${service}</string>
    <string>_https._tcp</string>
    <string>local</string>
    <string>443</string>
    <string>${host}</string>
    <string>127.0.0.1</string>
  </array>
  <key>LimitLoadToSessionType</key>
  <string>Aqua</string>
  <key>RunAtLoad</key>
  <true/>
  <key>KeepAlive</key>
  <true/>
  <key>ThrottleInterval</key>
  <integer>5</integer>
</dict>
</plist>
PLIST
}

# L2-003 AC5: republish the issues site from the checkout when an issue, the journeys or the viewer change.
#   render_issues_site_plist <repo-root> <issues-site> <log-dir>
render_issues_site_plist() {
  local repo site log
  repo="$(_xml_escape "$1")"
  site="$(_xml_escape "$2")"
  log="$(_xml_escape "$3")"
  cat <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key>
  <string>${TUTTI_ISSUES_SYNC_LABEL}</string>
  <key>ProgramArguments</key>
  <array>
    <string>/bin/bash</string>
    <string>${repo}/scripts/sync-issues.sh</string>
    <string>--quiet</string>
  </array>
  <key>EnvironmentVariables</key>
  <dict>
    <key>TUTTI_ISSUES_SITE_DIR</key>
    <string>${site}</string>
    <key>PATH</key>
    <string>/usr/local/bin:/opt/homebrew/bin:/usr/bin:/bin:/usr/sbin:/sbin</string>
  </dict>
  <key>WatchPaths</key>
  <array>
    <string>${repo}/docs/issues</string>
    <string>${repo}/docs/journeys.md</string>
    <string>${repo}/tools/issues-viewer</string>
  </array>
  <key>ThrottleInterval</key>
  <integer>1</integer>
  <key>LimitLoadToSessionType</key>
  <string>Aqua</string>
  <key>RunAtLoad</key>
  <true/>
  <key>StandardOutPath</key>
  <string>${log}/issues-sync.log</string>
  <key>StandardErrorPath</key>
  <string>${log}/issues-sync.log</string>
</dict>
</plist>
PLIST
}

# L2-320. Never boot out a running check while it waits for the deployment lock.
install_source_watch() {
  local label=to.tutti.source-watch plist="$agents/to.tutti.source-watch.plist"
  local log="$logs/source-watch.log"
  cat > "$plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
  <key>Label</key><string>$label</string>
  <key>ProgramArguments</key><array>
    <string>$(_xml_escape "$bin/tutti")</string><string>update-check</string>
  </array>
  <key>WorkingDirectory</key><string>$(_xml_escape "$repo")</string>
  <key>EnvironmentVariables</key><dict>
    <key>PATH</key><string>$(_xml_escape "$PATH:$path:$HOME/.dotnet")</string>
    <key>TUTTI_WATCH_HOST</key><string>$(_xml_escape "${host:--}")</string>
    <key>TUTTI_WATCH_PORT</key><string>$port</string>
  </dict>
  <key>RunAtLoad</key><true/>
  <key>StartInterval</key><integer>60</integer>
  <key>StandardOutPath</key><string>$(_xml_escape "$log")</string>
  <key>StandardErrorPath</key><string>$(_xml_escape "$log")</string>
</dict></plist>
PLIST
  launchctl print "gui/$uid/$label" >/dev/null 2>&1 || bootstrap_agent "$label" "$plist"
}
