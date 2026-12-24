#!/usr/bin/env bash
# Lets running jobs finish before an update restarts Tutti (L2-279). Source this file; macOS and Linux share it.
#
#   tutti_drain <data-dir> <version> [force]  -> waits until the node runs no job and takes no new one. Returns 0 to go
#                                                on, or 75 when the wait ran out and the old version should stay.
#   tutti_drain_end <data-dir>                -> the node takes jobs again, unless it is gone by now
#
# Environment: TUTTI_UPDATE_WAIT is the longest wait in seconds (default 14400, 4 hours).
# The folder <data-dir>/update is shared with the node; see UpdateWatch.cs for its files.
TUTTI_DRAIN_KEEPER=""
TUTTI_DRAIN_END=""

tutti_drain() {
  local data="$1" version="$2" force="${3:-}" dir="$1/update" pid left said="" answered=0 waited
  [ "$force" = force ] && return 0
  # Only a node from this version on writes its process here; without one there is nothing to wait for.
  pid="$(cat "$dir/node" 2>/dev/null || true)"
  { [ -n "$pid" ] && kill -0 "$pid" 2>/dev/null; } || return 0
  if [ -e "$dir/now" ]; then rm -f "$dir/now"; return 0; fi
  rm -f "$dir/status"
  printf 'drain %s\n' "$version" > "$dir/request"
  # Kept fresh in the background too, while a newer commit is being built. It ends with this script.
  if [ -z "$TUTTI_DRAIN_KEEPER" ]; then
    ( while sleep 10 && kill -0 $$ 2>/dev/null && [ -f "$dir/request" ]; do touch -c "$dir/request"; done ) > /dev/null 2>&1 < /dev/null 9>&- &
    TUTTI_DRAIN_KEEPER=$!
    TUTTI_DRAIN_END=$(( $(date +%s) + ${TUTTI_UPDATE_WAIT:-14400} ))
  fi
  waited="$(date +%s)"
  while :; do
    if [ -e "$dir/now" ]; then rm -f "$dir/now"; echo "Installing Tutti $version now, as asked."; return 0; fi
    kill -0 "$pid" 2>/dev/null || return 0
    left="$(sed -n "s/^$version \([0-9][0-9]*\)$/\1/p" "$dir/status" 2>/dev/null || true)"
    if [ -n "$left" ]; then
      answered=1
      [ "$left" = 0 ] && return 0
      if [ "$left" != "$said" ]; then
        echo "Tutti $version waits for $left running job(s) to finish. Run again with --force to install it now."
        said="$left"
      fi
    elif [ "$answered" = 0 ] && [ $(( $(date +%s) - waited )) -ge "${TUTTI_UPDATE_ANSWER:-20}" ]; then
      echo "The running Tutti did not answer, so it is restarted now." >&2
      return 0
    fi
    if [ "$(date +%s)" -ge "$TUTTI_DRAIN_END" ]; then
      echo "Jobs are still running, so the installed Tutti stays as it is." >&2
      return 75
    fi
    sleep "${TUTTI_UPDATE_POLL:-2}"
  done
}

tutti_drain_end() {
  rm -f "$1/update/request" "$1/update/status"
  if [ -n "$TUTTI_DRAIN_KEEPER" ]; then kill "$TUTTI_DRAIN_KEEPER" 2>/dev/null || true; TUTTI_DRAIN_KEEPER=""; fi
}
