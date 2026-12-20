# Sourced by the other scripts here. It reads three environment variables:
#   TUTTI_URL      Tutti's address; https://tutti.local if it is not set
#   TUTTI_TOKEN    a client token, from Tutti under Clients & network
#   TUTTI_CA_CERT  Tutti's certificate authority, tutti-ca.pem, if this computer does not trust it yet
set -euo pipefail

TUTTI_URL="${TUTTI_URL:-https://tutti.local}"
: "${TUTTI_TOKEN:?Set TUTTI_TOKEN to a client token: create one in Tutti, under Clients & network.}"
# curl trusts the authority in CURL_CA_BUNDLE, as it would with --cacert.
if [ -n "${TUTTI_CA_CERT:-}" ]; then export CURL_CA_BUNDLE="$TUTTI_CA_CERT"; fi

# api <curl arguments>: one call to Tutti with the token. The header comes from a file descriptor, so the token
# stays out of the list of running processes. --fail-with-body exits non-zero on an error and still prints it.
api() {
  curl --fail-with-body --silent --show-error \
    --header @<(printf 'Authorization: Bearer %s\n' "$TUTTI_TOKEN") "$@"
}
