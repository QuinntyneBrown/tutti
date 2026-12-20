#!/usr/bin/env bash
# Lists your jobs, newest first: ./list-jobs.sh [active|done|queued|running|succeeded|failed|cancelled]
# Prints one line per job: its ID, status and title.
. "$(dirname "$0")/tutti.sh"

api --get "$TUTTI_URL/api/jobs" --data-urlencode "status=${1:-}" --data limit=50 |
  jq -r '.items[] | "\(.jobId)  \(.status)  \(.title)"'
