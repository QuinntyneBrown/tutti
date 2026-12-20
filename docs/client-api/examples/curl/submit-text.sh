#!/usr/bin/env bash
# Sends a job with text output: ./submit-text.sh "Summarise README.md in five lines."
# Prints the job's ID.
. "$(dirname "$0")/tutti.sh"
prompt="${1:?Give the prompt: ./submit-text.sh \"<prompt>\"}"

# The title is the prompt's first line, as Tutti's job list shows it.
jq -n --arg prompt "$prompt" '{ kind: "custom", title: ($prompt | split("\n")[0] | .[0:200]), prompt: $prompt }' |
  api "$TUTTI_URL/api/jobs" --header 'Content-Type: application/json' --data @- | jq -r .jobId
