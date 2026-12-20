#!/usr/bin/env bash
# launchd helpers for the Tutti node on macOS (L2-031, L2-041). Source this file; it defines functions only.
#
#   render_node_plist   <bin-dir> <log-dir> <path>   -> stdout   the node, a KeepAlive LaunchAgent in the Aqua session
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
  local bin log path
  bin="$(_xml_escape "$1")"
  log="$(_xml_escape "$2")"
  path="$(_xml_escape "$3")"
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
    <string>Production</string>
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
#   render_gateway_plist <app-dir> <log-dir> <hostname> <node-port> <node-binary>
TUTTI_GATEWAY_LABEL="to.tutti.gateway"
TUTTI_MDNS_LABEL="to.tutti.mdns"

render_gateway_plist() {
  local app log host port node
  app="$(_xml_escape "$1")"
  log="$(_xml_escape "$2")"
  host="$(_xml_escape "$3")"
  port="$(_xml_escape "${4:-7700}")"
  node="$(_xml_escape "${5:-/opt/homebrew/bin/node}")"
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
    <string>${app}/home-network.json</string>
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
#   render_mdns_plist <hostname>
render_mdns_plist() {
  local host
  host="$(_xml_escape "$1")"
  cat <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key>
  <string>${TUTTI_MDNS_LABEL}</string>
  <key>ProgramArguments</key>
  <array>
    <string>/usr/bin/dns-sd</string>
    <string>-P</string>
    <string>Tutti</string>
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
