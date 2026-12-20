#!/usr/bin/env bash
# systemd --user helpers for the Tutti node on Linux (L2-031, L2-041). Source this file; it defines functions only.
#
#   tutti_unit_path                       -> the unit file's path
#   render_tutti_unit <app-dir> <path>    -> the unit file, on stdout
#   install_tutti_unit <app-dir>          -> writes the unit, enables and starts it, waits until it is active
#   uninstall_tutti_unit                  -> stops and disables it, and removes the unit file

TUTTI_UNIT="tutti-node.service"
# How long install waits for the unit to become active; the node starts in about a second.
TUTTI_ACTIVE_TIMEOUT="${TUTTI_ACTIVE_TIMEOUT:-15}"

tutti_unit_path() {
  printf '%s/systemd/user/%s\n' "${XDG_CONFIG_HOME:-$HOME/.config}" "$TUTTI_UNIT"
}

# systemd quoting: a value in double quotes, with \ and " escaped, and % doubled so it is not a specifier.
_systemd_quote() {
  printf '"%s"' "$(printf '%s' "$1" | sed -e 's/\\/\\\\/g' -e 's/"/\\"/g' -e 's/%/%%/g')"
}

# WorkingDirectory= takes its value literally, spaces included, and refuses quotes: only % needs escaping.
_systemd_path() {
  printf '%s' "$1" | sed -e 's/%/%%/g'
}

render_tutti_unit() {
  local app="$1" path="$2"
  cat <<UNIT
# Installed by Tutti (installer/linux/install.sh). Remove with: install.sh --uninstall
[Unit]
Description=Tutti node
Documentation=https://github.com/tutti
# Restart after a crash at most 5 times a minute, so a broken install does not spin.
StartLimitIntervalSec=60
StartLimitBurst=5

[Service]
Type=exec
WorkingDirectory=$(_systemd_path "$app")
ExecStart=$(_systemd_quote "$app/Tutti.Node")
# The PATH of the shell that installed the node, so agent CLIs and git credential helpers resolve as they do there (L2-031).
Environment=$(_systemd_quote "PATH=$path")
Environment=DOTNET_CLI_TELEMETRY_OPTOUT=1
# L2-041 AC1: back within 10 s after a crash.
Restart=always
RestartSec=2
# L2-041 AC2: SIGTERM to the node alone; it stops its agents itself within the 30 s grace period, plus 20 s of margin.
KillMode=mixed
KillSignal=SIGTERM
TimeoutStopSec=60

[Install]
WantedBy=default.target
UNIT
}

install_tutti_unit() {
  local app="$1" unit
  if [ ! -x "$app/Tutti.Node" ]; then
    echo "No Tutti.Node executable in $app" >&2
    return 1
  fi
  unit="$(tutti_unit_path)"
  mkdir -p "$(dirname "$unit")"
  render_tutti_unit "$app" "$PATH" > "$unit.tmp" && mv "$unit.tmp" "$unit"
  systemctl --user daemon-reload
  systemctl --user enable "$TUTTI_UNIT"
  systemctl --user restart "$TUTTI_UNIT"
  local waited=0
  until [ "$(systemctl --user is-active "$TUTTI_UNIT")" = "active" ]; do
    if [ "$waited" -ge "$TUTTI_ACTIVE_TIMEOUT" ]; then
      echo "tutti-node did not become active; see: journalctl --user -u $TUTTI_UNIT" >&2
      return 1
    fi
    sleep 1
    waited=$((waited + 1))
  done
  echo "tutti-node is active. It starts when you sign in and restarts if it crashes."
}

uninstall_tutti_unit() {
  local unit
  unit="$(tutti_unit_path)"
  systemctl --user disable --now "$TUTTI_UNIT" 2>/dev/null || true
  rm -f "$unit"
  systemctl --user daemon-reload
  echo "tutti-node is removed. Your data stays in ${XDG_DATA_HOME:-$HOME/.local/share}/tutti."
}
