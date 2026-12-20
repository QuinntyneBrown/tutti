#!/usr/bin/env bash
# Checks a callback's signature: ./verify-signature.sh "<Tutti-Signature header>" body.json
# The body file holds the callback's body exactly as it arrived. The secret is the one you sent in the draft, read
# from TUTTI_CALLBACK_SECRET. Prints "good signature" and exits 0, or "bad signature" and exits 1.
set -euo pipefail
header="${1:?Give the Tutti-Signature header and the body file.}"
body="${2:?Give the body file after the header.}"
: "${TUTTI_CALLBACK_SECRET:?Set TUTTI_CALLBACK_SECRET to the callback secret you sent with the job.}"

# The header is t=<unix seconds>,v1=<hex HMAC-SHA256 of "<t>.<body>">.
t="$(sed -n 's/.*t=\([0-9]*\).*/\1/p' <<<"$header")"
v1="$(sed -n 's/.*v1=\([0-9a-f]*\).*/\1/p' <<<"$header")"
expected="$( { printf '%s.' "$t"; cat "$body"; } | openssl dgst -sha256 -hmac "$TUTTI_CALLBACK_SECRET" -r | cut -d' ' -f1)"

# A signature older than 5 minutes may be a replay.
if [ -z "$t" ] || [ $(( $(date +%s) - t )) -gt 300 ]; then echo "bad signature: too old" >&2; exit 1; fi
if [ "$expected" != "$v1" ]; then echo "bad signature"; exit 1; fi
echo "good signature"
