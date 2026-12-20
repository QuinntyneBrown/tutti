#!/usr/bin/env bash
# Checks the token: prints "Signed in as <client name>".
. "$(dirname "$0")/tutti.sh"

api "$TUTTI_URL/api/client" | jq -r '"Signed in as \(.name)"'
