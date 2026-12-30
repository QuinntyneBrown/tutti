#!/usr/bin/env bash
# systemd --user and local HTTPS helpers for the Tutti node on Linux (L2-031, L2-041, L2-058).
# Source this file; it defines functions only.
#
#   tutti_unit_path                                     -> the user unit file's path
#   render_tutti_unit <app-dir> <path>                  -> the node user unit file, on stdout
#   install_tutti_unit <app-dir>                        -> writes the unit, enables and starts it, waits until active
#   uninstall_tutti_unit                                -> stops and disables it, and removes the unit file
#   ensure_linux_local_cert <tls-dir> <host> [--force]  -> creates local CA once and server certificate (<= 825 days)
#   render_tutti_gateway_unit <app> <tls> <host> <port> <node> <user> <group> -> system unit with CAP_NET_BIND_SERVICE
#   update_hosts_content <host> / remove_hosts_content  -> manages marked 127.0.0.1 <host> entries on stdin/stdout
#   install_linux_https / uninstall_linux_https         -> configures or removes https://tutti.local on Linux

TUTTI_UNIT="tutti-node.service"
TUTTI_GATEWAY_UNIT="tutti-gateway.service"
TUTTI_HOSTS_MARKER="# Added by Tutti"
# How long install waits for the unit to become active; the node starts in about a second.
TUTTI_ACTIVE_TIMEOUT="${TUTTI_ACTIVE_TIMEOUT:-15}"

tutti_unit_path() {
  printf '%s/systemd/user/%s\n' "${XDG_CONFIG_HOME:-$HOME/.config}" "$TUTTI_UNIT"
}

tutti_linux_data_dir() {
  printf '%s/tutti\n' "${XDG_DATA_HOME:-$HOME/.local/share}"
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
  local app="$1" path="$2" issues_dir="${3:-}" issues_env=""
  if [ -n "$issues_dir" ]; then
    issues_env="
Environment=$(_systemd_quote "Tutti__Issues__Directory=$issues_dir")"
  fi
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
Environment=DOTNET_CLI_TELEMETRY_OPTOUT=1${issues_env}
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
  local app="$1" issues_dir="${2:-}" unit
  if [ ! -x "$app/Tutti.Node" ]; then
    echo "No Tutti.Node executable in $app" >&2
    return 1
  fi
  unit="$(tutti_unit_path)"
  mkdir -p "$(dirname "$unit")"
  render_tutti_unit "$app" "$PATH" "$issues_dir" > "$unit.tmp" && mv "$unit.tmp" "$unit"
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
  echo "tutti-node is removed. Your data stays in $(tutti_linux_data_dir)."
}

# L2-058 AC9: per-user local CA and server certificate (RSA 2048, SHA-256, serverAuth, <= 825 days, renewed within 30 days).
ensure_linux_local_ca() {
  local dir="$1"
  mkdir -p "$dir"
  chmod 700 "$dir"
  if [ ! -f "$dir/ca.pem" ] || [ ! -f "$dir/ca-key.pem" ]; then
    openssl req -x509 -newkey rsa:2048 -nodes -sha256 -days 3650 \
      -subj "/CN=Tutti Local CA ($(id -un))" \
      -addext "basicConstraints=critical,CA:TRUE" -addext "keyUsage=critical,keyCertSign,cRLSign" \
      -keyout "$dir/ca-key.pem" -out "$dir/ca.pem" >/dev/null 2>&1
  fi
  chmod 600 "$dir/ca-key.pem"
}

ensure_linux_local_cert() {
  local dir="$1" host="${2:-tutti.local}" force="${3:-}"
  if [ ! -f "$dir/ca.pem" ] || [ ! -f "$dir/ca-key.pem" ]; then
    rm -f "$dir/$host.pem" "$dir/$host-key.pem"
  fi
  ensure_linux_local_ca "$dir"
  if [ "$force" != "--force" ] && [ -f "$dir/$host.pem" ] && [ -f "$dir/$host-key.pem" ]; then
    if openssl x509 -in "$dir/$host.pem" -checkend 2592000 -noout >/dev/null 2>&1 \
      && openssl verify -CAfile "$dir/ca.pem" "$dir/$host.pem" >/dev/null 2>&1 \
      && openssl x509 -in "$dir/$host.pem" -noout -ext subjectAltName 2>/dev/null | grep -Fq "DNS:$host"; then
      chmod 600 "$dir/$host-key.pem" 2>/dev/null || true
      return 0
    fi
  fi
  local days="${TUTTI_CERT_DAYS:-825}" tmp="$dir/$host.$$"
  printf 'basicConstraints=CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectAltName=DNS:%s\n' "$host" > "$tmp.ext"
  openssl req -newkey rsa:2048 -nodes -sha256 -subj "/CN=$host" -keyout "$tmp-key.pem" -out "$tmp.csr" >/dev/null 2>&1 \
    && openssl x509 -req -sha256 -days "$days" -in "$tmp.csr" -CA "$dir/ca.pem" -CAkey "$dir/ca-key.pem" -CAcreateserial \
      -extfile "$tmp.ext" -out "$tmp.pem" >/dev/null 2>&1
  local ok=$?
  rm -f "$tmp.csr" "$tmp.ext"
  if [ "$ok" -ne 0 ]; then
    rm -f "$tmp.pem" "$tmp-key.pem"
    echo "Could not issue the local certificate for $host" >&2
    return 1
  fi
  chmod 600 "$tmp-key.pem"
  mv -f "$tmp-key.pem" "$dir/$host-key.pem"
  mv -f "$tmp.pem" "$dir/$host.pem"
}

# L2-058 AC9: systemd system unit for gateway.mjs running as the signed-in user with only CAP_NET_BIND_SERVICE.
render_tutti_gateway_unit() {
  local app="$1" tls="$2" host="$3" port="${4:-7700}" node_bin="$5" user="$6" group="$7"
  cat <<UNIT
# Installed by Tutti (installer/linux/install.sh). Remove with: install.sh --uninstall
[Unit]
Description=Tutti local HTTPS gateway
After=network.target
StartLimitIntervalSec=60
StartLimitBurst=5

[Service]
Type=simple
User=${user}
Group=${group}
WorkingDirectory=$(_systemd_path "$app/gateway")
ExecStart=$(_systemd_quote "$node_bin") $(_systemd_quote "$app/gateway/gateway.mjs")
Environment=$(_systemd_quote "TUTTI_PUBLIC_HOSTNAME=$host")
Environment=$(_systemd_quote "TUTTI_UPSTREAM_HOST=127.0.0.1:$port")
Environment=$(_systemd_quote "TUTTI_API_URL=http://127.0.0.1:$port")
Environment="TUTTI_GATEWAY_BIND=127.0.0.1"
Environment="TUTTI_HTTPS_PORT=443"
Environment="TUTTI_HTTP_PORT=80"
Environment=$(_systemd_quote "TUTTI_TLS_CERT=$tls/$host.pem")
Environment=$(_systemd_quote "TUTTI_TLS_KEY=$tls/$host-key.pem")
AmbientCapabilities=CAP_NET_BIND_SERVICE
CapabilityBoundingSet=CAP_NET_BIND_SERVICE
NoNewPrivileges=yes
Restart=always
RestartSec=2

[Install]
WantedBy=multi-user.target
UNIT
}

# L2-058 AC9-AC10: idempotent hosts file helpers (stdin -> stdout) managing only lines marked "# Added by Tutti".
update_hosts_content() {
  local host="$1"
  awk -v host="$host" -v marker="$TUTTI_HOSTS_MARKER" '
    index($0, marker) > 0 { next }
    {
      print
      line = $0
      sub(/#.*/, "", line)
      n = split(line, fields)
      if (n >= 2 && fields[1] == "127.0.0.1") {
        for (i = 2; i <= n; i++) {
          if (fields[i] == host) found = 1
        }
      }
    }
    END {
      if (!found) print "127.0.0.1 " host " " marker
    }
  '
}

remove_hosts_content() {
  awk -v marker="$TUTTI_HOSTS_MARKER" 'index($0, marker) == 0 { print }'
}

install_linux_gateway_files() {
  local repo="$1" app="$2" file
  mkdir -p "$app/gateway"
  for file in gateway.mjs issues-viewer-handler.mjs network-cert.mjs home-network.mjs; do
    if [ -f "$repo/scripts/lib/$file" ]; then
      cp "$repo/scripts/lib/$file" "$app/gateway/$file"
    fi
  done
  [ -f "$app/gateway/gateway.mjs" ]
}

# L2-058 AC9: trust Tutti's local CA in the user's NSS database (Chrome/Chromium/Edge/Brave) without elevation.
trust_linux_nss_ca() {
  local ca_pem="$1" nssdb="$HOME/.pki/nssdb"
  command -v certutil >/dev/null 2>&1 || return 0
  mkdir -p "$nssdb"
  if [ ! -f "$nssdb/cert9.db" ]; then
    certutil -d "sql:$nssdb" -N --empty-password >/dev/null 2>&1 || true
  fi
  certutil -d "sql:$nssdb" -D -n "Tutti Local CA" >/dev/null 2>&1 || true
  certutil -d "sql:$nssdb" -A -t "C,," -n "Tutti Local CA" -i "$ca_pem" >/dev/null 2>&1 || true
}

_linux_system_ca_info() {
  if [ -n "${TUTTI_CA_TRUST_DIR:-}" ]; then
    local cmd=""
    if command -v update-ca-certificates >/dev/null 2>&1; then cmd="update-ca-certificates"
    elif command -v update-ca-trust >/dev/null 2>&1; then cmd="update-ca-trust extract"
    fi
    printf '%s\n%s\n' "$TUTTI_CA_TRUST_DIR/tutti-local-ca.crt" "$cmd"
    return 0
  fi
  if command -v update-ca-certificates >/dev/null 2>&1; then
    printf '%s\n%s\n' "/usr/local/share/ca-certificates/tutti-local-ca.crt" "update-ca-certificates"
    return 0
  fi
  if command -v update-ca-trust >/dev/null 2>&1; then
    if [ -d "/etc/pki/ca-trust/source/anchors" ]; then
      printf '%s\n%s\n' "/etc/pki/ca-trust/source/anchors/tutti-local-ca.crt" "update-ca-trust extract"
    else
      printf '%s\n%s\n' "/etc/ca-certificates/trust-source/anchors/tutti-local-ca.crt" "update-ca-trust extract"
    fi
    return 0
  fi
  printf '\n\n'
}

_linux_run_privileged() {
  local script="$1" sudo_cmd="${TUTTI_SUDO_CMD:-sudo}"
  if [ "$(id -u)" -eq 0 ]; then
    bash "$script"
    return $?
  fi
  if [ "${TUTTI_ALLOW_SUDO:-}" = "0" ]; then
    return 1
  fi
  if [ "${TUTTI_ALLOW_SUDO:-}" = "1" ]; then
    "$sudo_cmd" bash "$script"
    return $?
  fi
  if command -v "$sudo_cmd" >/dev/null 2>&1 && { "$sudo_cmd" -n true 2>/dev/null || [ -t 0 ]; }; then
    "$sudo_cmd" bash "$script"
    return $?
  fi
  return 1
}

install_linux_https() {
  local repo="$1" app="$2" host="${3:-tutti.local}" port="${4:-7700}"
  local data_dir tls_dir node_bin user group hosts_file systemd_dir ca_target ca_refresh setup_script unit_tmp
  if ! command -v openssl >/dev/null 2>&1; then
    echo "Warning: openssl was not found, so https://$host was not configured." >&2
    return 0
  fi
  node_bin="$(command -v node 2>/dev/null || true)"
  if [ -z "$node_bin" ]; then
    echo "Warning: node was not found on PATH, so https://$host was not configured." >&2
    return 0
  fi
  if ! install_linux_gateway_files "$repo" "$app"; then
    echo "Warning: gateway scripts were not found, so https://$host was not configured." >&2
    return 0
  fi

  data_dir="$(tutti_linux_data_dir)"
  tls_dir="$data_dir/tls"
  ensure_linux_local_cert "$tls_dir" "$host"
  trust_linux_nss_ca "$tls_dir/ca.pem"

  user="$(id -un)"
  group="$(id -gn)"
  hosts_file="${TUTTI_HOSTS_FILE:-/etc/hosts}"
  systemd_dir="${TUTTI_SYSTEMD_DIR:-/etc/systemd/system}"
  {
    IFS= read -r ca_target || true
    IFS= read -r ca_refresh || true
  } <<EOF
$(_linux_system_ca_info)
EOF

  unit_tmp="$data_dir/tutti-gateway.service.staging"
  setup_script="$data_dir/install-https-root.sh"
  mkdir -p "$data_dir"
  render_tutti_gateway_unit "$app" "$tls_dir" "$host" "$port" "$node_bin" "$user" "$group" > "$unit_tmp"

  cat > "$setup_script" <<SCRIPT
#!/usr/bin/env bash
set -euo pipefail
hosts_file=$(printf '%q' "$hosts_file")
host=$(printf '%q' "$host")
marker=$(printf '%q' "$TUTTI_HOSTS_MARKER")
systemd_dir=$(printf '%q' "$systemd_dir")
unit_src=$(printf '%q' "$unit_tmp")
unit_dst="\$systemd_dir/$TUTTI_GATEWAY_UNIT"
ca_src=$(printf '%q' "$tls_dir/ca.pem")
ca_dst=$(printf '%q' "$ca_target")
ca_refresh=$(printf '%q' "$ca_refresh")

mkdir -p "\$(dirname "\$hosts_file")"
touch "\$hosts_file"
tmp_hosts="\${hosts_file}.tutti.\$\$"
awk -v host="\$host" -v marker="\$marker" '
  index(\$0, marker) > 0 { next }
  {
    print
    line = \$0
    sub(/#.*/, "", line)
    n = split(line, fields)
    if (n >= 2 && fields[1] == "127.0.0.1") {
      for (i = 2; i <= n; i++) if (fields[i] == host) found = 1
    }
  }
  END { if (!found) print "127.0.0.1 " host " " marker }
' "\$hosts_file" > "\$tmp_hosts"
mv -f "\$tmp_hosts" "\$hosts_file"

if [ -n "\$ca_dst" ]; then
  mkdir -p "\$(dirname "\$ca_dst")"
  cp "\$ca_src" "\$ca_dst"
  chmod 644 "\$ca_dst"
  if [ -n "\$ca_refresh" ]; then
    \$ca_refresh >/dev/null 2>&1 || \$ca_refresh
  fi
fi

mkdir -p "\$systemd_dir"
cp "\$unit_src" "\$unit_dst"
chmod 644 "\$unit_dst"
systemctl daemon-reload
systemctl enable "$TUTTI_GATEWAY_UNIT"
systemctl restart "$TUTTI_GATEWAY_UNIT"
SCRIPT
  chmod 700 "$setup_script"

  if _linux_run_privileged "$setup_script"; then
    rm -f "$unit_tmp" "$setup_script"
    echo "Open https://$host/"
  else
    echo "Warning: administrator privileges are needed to configure /etc/hosts, the system CA store, and $TUTTI_GATEWAY_UNIT." >&2
    echo "Run: sudo bash \"$setup_script\"" >&2
  fi
}

uninstall_linux_https() {
  local app="$1"
  local hosts_file="${TUTTI_HOSTS_FILE:-/etc/hosts}"
  local systemd_dir="${TUTTI_SYSTEMD_DIR:-/etc/systemd/system}"
  local unit_file="$systemd_dir/$TUTTI_GATEWAY_UNIT"
  local ca_target ca_refresh data_dir remove_script need_priv=0

  {
    IFS= read -r ca_target || true
    IFS= read -r ca_refresh || true
  } <<EOF
$(_linux_system_ca_info)
EOF

  rm -rf "$app/gateway"
  [ -f "$unit_file" ] && need_priv=1
  [ -n "$ca_target" ] && [ -f "$ca_target" ] && need_priv=1
  if [ -f "$hosts_file" ] && grep -Fq "$TUTTI_HOSTS_MARKER" "$hosts_file" 2>/dev/null; then
    need_priv=1
  fi
  [ "$need_priv" -eq 0 ] && return 0

  data_dir="$(tutti_linux_data_dir)"
  mkdir -p "$data_dir"
  remove_script="$data_dir/uninstall-https-root.sh"
  cat > "$remove_script" <<SCRIPT
#!/usr/bin/env bash
set -euo pipefail
hosts_file=$(printf '%q' "$hosts_file")
marker=$(printf '%q' "$TUTTI_HOSTS_MARKER")
unit_dst=$(printf '%q' "$unit_file")
ca_dst=$(printf '%q' "$ca_target")
ca_refresh=$(printf '%q' "$ca_refresh")

if [ -f "\$unit_dst" ]; then
  systemctl disable --now "$TUTTI_GATEWAY_UNIT" 2>/dev/null || true
  rm -f "\$unit_dst"
  systemctl daemon-reload 2>/dev/null || true
fi
if [ -n "\$ca_dst" ] && [ -f "\$ca_dst" ]; then
  rm -f "\$ca_dst"
  if [ -n "\$ca_refresh" ]; then
    \$ca_refresh >/dev/null 2>&1 || true
  fi
fi
if [ -f "\$hosts_file" ] && grep -Fq "\$marker" "\$hosts_file" 2>/dev/null; then
  tmp_hosts="\${hosts_file}.tutti.\$\$"
  awk -v marker="\$marker" 'index(\$0, marker) == 0 { print }' "\$hosts_file" > "\$tmp_hosts"
  mv -f "\$tmp_hosts" "\$hosts_file"
fi
SCRIPT
  chmod 700 "$remove_script"

  if _linux_run_privileged "$remove_script"; then
    rm -f "$remove_script"
  else
    echo "Warning: some administrator settings remain for $TUTTI_GATEWAY_UNIT. Run: sudo bash \"$remove_script\"" >&2
  fi
}

install_source_watch() {
  local units
  units="$(dirname "$(tutti_unit_path)")"
  cat > "$units/tutti-source-watch.service" <<UNIT
[Unit]
Description=Check Tutti origin/main and deploy changes
[Service]
Type=oneshot
WorkingDirectory=$(_systemd_path "$repo")
Environment=$(_systemd_quote "PATH=$PATH")
Environment=$(_systemd_quote "TUTTI_WATCH_HOST=${host:--}")
Environment=$(_systemd_quote "TUTTI_WATCH_PORT=$port")
ExecStart=$(_systemd_quote "$app/tutti") update-check
UNIT
  cat > "$units/tutti-source-watch.timer" <<UNIT
[Unit]
Description=Watch Tutti source
[Timer]
OnActiveSec=5s
OnUnitInactiveSec=60s
AccuracySec=1s
[Install]
WantedBy=timers.target
UNIT
  systemctl --user daemon-reload
  systemctl --user enable --now tutti-source-watch.timer
}
