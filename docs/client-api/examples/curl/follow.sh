#!/usr/bin/env bash
# Follows a job until it ends: ./follow.sh <job ID>
# Prints each line the agent writes on standard output, and each status change, such as "[Running]", on standard
# error. If the connection drops, it connects again with Last-Event-ID, so no line is lost or printed twice.
. "$(dirname "$0")/tutti.sh"
id="${1:?Give the job ID: ./follow.sh <job ID>}"

last=""   # the id of the last event received
stream() {
  # --no-buffer shows each event as it comes; the stream ends with "end", or when the connection drops.
  api --no-buffer --header 'Accept: text/event-stream' "$@" "$TUTTI_URL/api/jobs/$id/events" || true
}

while :; do
  event="" data=""
  while IFS= read -r line; do
    case "$line" in
      id:*) last="${line#id: }" ;;
      event:*) event="${line#event: }" ;;
      data:*) data="${line#data: }" ;;
      "")
        case "$event" in
          output) jq -r .line <<<"$data" ;;
          status) jq -r '"[\(.status)]"' <<<"$data" >&2 ;;
          reset) last="" ;;            # Tutti could not find the place: it starts again from the beginning
          end) exit 0 ;;
        esac
        event="" data="" ;;
    esac
  done < <(if [ -n "$last" ]; then stream --header "Last-Event-ID: $last"; else stream; fi)
  sleep 2   # the stream's retry: 2000
done
