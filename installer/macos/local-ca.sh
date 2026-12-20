#!/usr/bin/env bash
# A local certificate authority and a server certificate for https://<hostname> (L2-058). Source this file.
#
#   ensure_local_cert <tls-dir> <hostname>   creates ca.pem (once) and <hostname>.pem / <hostname>-key.pem (once)
#   trust_local_ca    <tls-dir> <hostname>   adds ca.pem to the login keychain as a trusted root, unless the
#                                            certificate already verifies; macOS asks the user to confirm

ensure_local_cert() {
  local dir="$1" host="$2"
  mkdir -p "$dir"
  chmod 700 "$dir"
  if [ ! -f "$dir/ca.pem" ] || [ ! -f "$dir/ca-key.pem" ]; then
    openssl req -x509 -newkey rsa:2048 -nodes -sha256 -days 3650 \
      -subj "/CN=Tutti Local CA ($(id -un))" \
      -addext "basicConstraints=critical,CA:TRUE" -addext "keyUsage=critical,keyCertSign,cRLSign" \
      -keyout "$dir/ca-key.pem" -out "$dir/ca.pem" >/dev/null 2>&1
    rm -f "$dir/$host.pem" "$dir/$host-key.pem"
  fi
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
