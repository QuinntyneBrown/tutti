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
  launchctl bootstrap "$domain" "$plist"
}

bootout_agent() {
  launchctl bootout "gui/$(id -u)/$1" >/dev/null 2>&1 || true
}
