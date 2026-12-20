#!/usr/bin/env bash
# Prints a finished job's output: ./output.sh <job ID>
# Text as it is, JSON indented. A failed job prints the output it has, then why it failed, and exits 1; a job that has
# not ended, or was cancelled, prints why it has no output and exits 1.
. "$(dirname "$0")/tutti.sh"
id="${1:?Give the job ID: ./output.sh <job ID>}"

job="$(api "$TUTTI_URL/api/jobs/$id")"
status="$(jq -r .status <<<"$job")"
case "$status" in
  Succeeded | Failed) ;;
  Cancelled) echo "The job was cancelled: it has no output." >&2; exit 1 ;;
  *) echo "The job is $status: it has no output yet." >&2; exit 1 ;;
esac
# -r prints a string as it is; a JSON value comes out indented.
jq -r '.result.output // empty' <<<"$job"
if [ "$status" = Failed ]; then echo "The job failed: $(jq -r .result.summary <<<"$job")" >&2; exit 1; fi
