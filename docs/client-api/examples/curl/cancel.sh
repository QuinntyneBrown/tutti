#!/usr/bin/env bash
# Cancels a job you sent: ./cancel.sh <job ID>
# Prints "Cancel requested: <job ID> is <status>". A Running job becomes Cancelled once its agent has stopped.
. "$(dirname "$0")/tutti.sh"
id="${1:?Give the job ID: ./cancel.sh <job ID>}"

api --request POST "$TUTTI_URL/api/jobs/$id/cancel" | jq -r '"Cancel requested: \(.jobId) is \(.status)"'
