#!/usr/bin/env bash
# launchd helpers for the permanent local Tutti host (macOS user LaunchAgents).
# Source this file; it defines functions only.
#
#   render_gateway_plist       <repo-root> <host-root> <hostname> <node>   -> stdout
#   render_issues_sync_plist   <repo-root> <host-root>                     -> stdout
#   install_launch_agent       <label> <plist-content>
#   uninstall_launch_agent     <label>

TUTTI_GATEWAY_LABEL="com.tutti.gateway"
TUTTI_ISSUES_SYNC_LABEL="com.tutti.issues-sync"

_xml_escape() {
  # sed rather than ${var//…}: "&" in a replacement differs between bash 3.2
  # (macOS /bin/bash) and bash 5.2.
  printf '%s' "$1" | sed -e 's/&/\&amp;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g' -e 's/"/\&quot;/g'
}

render_gateway_plist() {
  local repo_root host_root hostname node
  repo_root="$(_xml_escape "$1")"
  host_root="$(_xml_escape "$2")"
  hostname="$(_xml_escape "$3")"
  node="$(_xml_escape "${4:-/usr/local/bin/node}")"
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
    <string>${repo_root}/scripts/lib/gateway.mjs</string>
  </array>
  <key>EnvironmentVariables</key>
  <dict>
    <key>TUTTI_ISSUES_HOSTNAME</key>
    <string>issues.${hostname}</string>
    <key>TUTTI_ISSUES_ROOT</key>
    <string>${host_root}/data/issues-site</string>
    <key>TUTTI_TLS_CERT</key>
    <string>${host_root}/tls/${hostname}.pem</string>
    <key>TUTTI_TLS_KEY</key>
    <string>${host_root}/tls/${hostname}-key.pem</string>
  </dict>
  <key>RunAtLoad</key>
  <true/>
  <key>KeepAlive</key>
  <true/>
  <key>StandardOutPath</key>
  <string>${host_root}/logs/gateway.log</string>
  <key>StandardErrorPath</key>
  <string>${host_root}/logs/gateway.log</string>
</dict>
</plist>
PLIST
}

render_issues_sync_plist() {
  local repo_root host_root
  repo_root="$(_xml_escape "$1")"
  host_root="$(_xml_escape "$2")"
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
    <string>${repo_root}/scripts/sync-issues.sh</string>
    <string>--quiet</string>
  </array>
  <key>EnvironmentVariables</key>
  <dict>
    <key>TUTTI_ISSUES_SITE_DIR</key>
    <string>${host_root}/data/issues-site</string>
    <key>PATH</key>
    <string>/usr/local/bin:/opt/homebrew/bin:/usr/bin:/bin:/usr/sbin:/sbin</string>
  </dict>
  <key>WatchPaths</key>
  <array>
    <string>${repo_root}/docs/issues</string>
    <string>${repo_root}/docs/journeys.md</string>
    <string>${repo_root}/tools/issues-viewer</string>
  </array>
  <key>ThrottleInterval</key>
  <integer>1</integer>
  <key>RunAtLoad</key>
  <true/>
  <key>StandardOutPath</key>
  <string>${host_root}/logs/issues-sync.log</string>
  <key>StandardErrorPath</key>
  <string>${host_root}/logs/issues-sync.log</string>
</dict>
</plist>
PLIST
}

install_launch_agent() {
  local label="$1" content="$2"
  local dir="$HOME/Library/LaunchAgents"
  local plist="$dir/$label.plist"
  local domain="gui/$(id -u)"
  mkdir -p "$dir"
  printf '%s\n' "$content" > "$plist.tmp"
  mv -f "$plist.tmp" "$plist"
  launchctl bootout "$domain/$label" >/dev/null 2>&1 || true
  launchctl bootstrap "$domain" "$plist"
}

uninstall_launch_agent() {
  local label="$1"
  launchctl bootout "gui/$(id -u)/$label" >/dev/null 2>&1 || true
  rm -f "$HOME/Library/LaunchAgents/$label.plist"
}
