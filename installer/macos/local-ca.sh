#!/usr/bin/env bash
# A local certificate authority and a server certificate for https://<hostname> (L2-058). Source this file.
#
#   ensure_local_ca    <tls-dir>                creates ca.pem and ca-key.pem (once)
#   ensure_local_cert  <tls-dir> <hostname>     the CA, and <hostname>.pem / <hostname>-key.pem (once)
#   issue_network_cert <tls-dir> <hostname> <name> [<address>] [<extra-name>...]
#                                               network.pem / network-key.pem naming <hostname>, <name>.local,
#                                               <address> (L2-075) and any extra names, such as issues.<hostname>
#                                               (L2-002 AC5); replaces both files at once
#   trust_local_ca     <tls-dir> <hostname>     adds ca.pem to the login keychain as a trusted root, unless the
#                                               certificate already verifies; macOS asks the user to confirm

ensure_local_ca() {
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

ensure_local_cert() {
  local dir="$1" host="$2"
  # A new CA makes every certificate it did not issue useless.
  if [ ! -f "$dir/ca.pem" ] || [ ! -f "$dir/ca-key.pem" ]; then
    rm -f "$dir/$host.pem" "$dir/$host-key.pem" "$dir/network.pem" "$dir/network-key.pem"
  fi
  ensure_local_ca "$dir"
  if [ ! -f "$dir/$host.pem" ] || [ ! -f "$dir/$host-key.pem" ]; then
    local ext="$dir/$host.ext"
    printf 'basicConstraints=CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectAltName=DNS:%s\n' "$host" > "$ext"
    openssl req -newkey rsa:2048 -nodes -sha256 -subj "/CN=$host" -keyout "$dir/$host-key.pem" -out "$dir/$host.csr" >/dev/null 2>&1
    # 825 days is the longest validity macOS accepts for a server certificate.
    openssl x509 -req -sha256 -days 825 -in "$dir/$host.csr" -CA "$dir/ca.pem" -CAkey "$dir/ca-key.pem" -CAcreateserial \
      -extfile "$ext" -out "$dir/$host.pem" >/dev/null 2>&1
    rm -f "$dir/$host.csr" "$ext"
  fi
  chmod 600 "$dir/ca-key.pem" "$dir/$host-key.pem" 2>/dev/null || true
}

# L2-075: one server certificate for this Mac on the home network: tutti.local, <name>.local and its address,
# and any extra names (L2-002 AC5: issues.tutti.local), for serverAuth, RSA 2048 with SHA-256, 825 days (the longest iOS and macOS accept). The new pair is made beside
# the old one and moved into place only when both are made, so a failed issue leaves the old pair as it was.
issue_network_cert() {
  local dir="$1" host="$2" name="$3" address="${4:-}" extra
  shift 4 2>/dev/null || shift $#
  ensure_local_ca "$dir"
  local san="DNS:$host,DNS:$name.local"
  [ -n "$address" ] && san="$san,IP:$address"
  for extra in "$@"; do
    [ -n "$extra" ] && san="$san,DNS:$extra"
  done
  local tmp="$dir/network.$$"
  printf 'basicConstraints=CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectAltName=%s\n' "$san" > "$tmp.ext"
  openssl req -newkey rsa:2048 -nodes -sha256 -subj "/CN=$name.local" -keyout "$tmp-key.pem" -out "$tmp.csr" >/dev/null 2>&1 &&
    openssl x509 -req -sha256 -days 825 -in "$tmp.csr" -CA "$dir/ca.pem" -CAkey "$dir/ca-key.pem" -CAcreateserial \
      -extfile "$tmp.ext" -out "$tmp.pem" >/dev/null 2>&1
  local ok=$?
  rm -f "$tmp.csr" "$tmp.ext"
  if [ $ok -ne 0 ]; then
    rm -f "$tmp.pem" "$tmp-key.pem"
    echo "Could not issue the certificate for $name.local" >&2
    return 1
  fi
  chmod 600 "$tmp-key.pem"
  mv -f "$tmp-key.pem" "$dir/network-key.pem"
  mv -f "$tmp.pem" "$dir/network.pem"
}

trust_local_ca() {
  local dir="$1" host="$2" keychain="$HOME/Library/Keychains/login.keychain-db"
  [ -f "$keychain" ] || return 0
  if security verify-cert -c "$dir/$host.pem" -s "$host" -p ssl >/dev/null 2>&1; then
    return 0
  fi
  echo "macOS will ask you to trust the Tutti local certificate authority, so https://$host opens without a warning."
  security add-trusted-cert -r trustRoot -k "$keychain" "$dir/ca.pem" \
    || echo "The certificate authority was not trusted; https://$host will show a certificate warning. Run the installer again to retry." >&2
}
