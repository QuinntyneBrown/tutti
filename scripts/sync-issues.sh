#!/usr/bin/env bash
# Publish the Issues Viewer and its documents into the issues site.
#
#   scripts/sync-issues.sh [--quiet]
#   scripts/sync-issues.sh --target     print the target directory and publish nothing
#
# Target directory, first match wins:
#   1. $TUTTI_ISSUES_SITE_DIR
#   2. /opt/tutti/data/issues-site                  (when /opt/tutti/data exists and is writable)
#   3. ~/.local/share/tutti-host/data/issues-site
#
# Idempotent and unprivileged: index.html is replaced by atomic rename, the
# document trees are mirrored with `rsync -a --delete` (or a copy-and-swap
# fallback without rsync), and .deployed-at receives a UTC ISO-8601 stamp via
# a temporary file and rename.
set -euo pipefail

QUIET=0
TARGET_ONLY=0
for arg in "$@"; do
  case "$arg" in
    -q|--quiet) QUIET=1 ;;
    --target) TARGET_ONLY=1 ;;
    -h|--help) sed -n '2,15p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "sync-issues: unknown argument: $arg" >&2; exit 2 ;;
  esac
done

log() { [ "$QUIET" -eq 1 ] || echo "sync-issues: $*"; }

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SOURCE_ROOT="${TUTTI_REPO_ROOT:-$(cd "$SCRIPT_DIR/.." && pwd)}"

resolve_target_dir() {
  if [ -n "${TUTTI_ISSUES_SITE_DIR:-}" ]; then
    printf '%s\n' "$TUTTI_ISSUES_SITE_DIR"
  elif [ -d /opt/tutti/data ] && [ -w /opt/tutti/data ]; then
    printf '%s\n' /opt/tutti/data/issues-site
  else
    printf '%s\n' "$HOME/.local/share/tutti-host/data/issues-site"
  fi
}

TARGET_DIR="$(resolve_target_dir)"
# L2-002 AC5: the installer gives this folder to the gateway and the sync agent.
if [ "$TARGET_ONLY" -eq 1 ]; then
  printf '%s\n' "$TARGET_DIR"
  exit 0
fi

# Mirror directory $1 into $2 exactly (deleting files that vanished upstream).
sync_dir() {
  local src="$1" dst="$2"
  if [ ! -d "$src" ]; then
    rm -rf "$dst"
    return 0
  fi
  mkdir -p "$(dirname "$dst")"
  if command -v rsync >/dev/null 2>&1; then
    mkdir -p "$dst"
    rsync -a --delete "$src/" "$dst/"
  else
    local tmp old
    tmp="$(mktemp -d "$(dirname "$dst")/.sync.XXXXXX")"
    cp -R "$src/." "$tmp/"
    old=""
    if [ -e "$dst" ]; then
      old="$(dirname "$dst")/.old.$$.$(basename "$dst")"
      mv "$dst" "$old"
    fi
    mv "$tmp" "$dst"
    [ -z "$old" ] || rm -rf "$old"
  fi
}

# Copy file $1 to $2 by temporary file and rename; remove $2 when $1 is absent.
copy_file_atomic() {
  local src="$1" dst="$2" tmp
  if [ ! -f "$src" ]; then
    rm -f "$dst"
    return 0
  fi
  mkdir -p "$(dirname "$dst")"
  tmp="$(mktemp "$(dirname "$dst")/.$(basename "$dst").XXXXXX")"
  cp "$src" "$tmp"
  chmod 0644 "$tmp"
  mv -f "$tmp" "$dst"
}

write_deployed_at_stamp() {
  local tmp
  tmp="$(mktemp "$TARGET_DIR/.deployed-at.XXXXXX")"
  date -u +%Y-%m-%dT%H:%M:%SZ > "$tmp"
  chmod 0644 "$tmp"
  mv -f "$tmp" "$TARGET_DIR/.deployed-at"
}

if [ ! -f "$SOURCE_ROOT/tools/issues-viewer/index.html" ]; then
  echo "sync-issues: $SOURCE_ROOT/tools/issues-viewer/index.html not found" >&2
  exit 1
fi

mkdir -p "$TARGET_DIR"
log "publishing $SOURCE_ROOT -> $TARGET_DIR"

copy_file_atomic "$SOURCE_ROOT/tools/issues-viewer/index.html" "$TARGET_DIR/tools/issues-viewer/index.html"
for dir in docs/issues docs/specs docs/design-system docs/detailed-designs; do
  sync_dir "$SOURCE_ROOT/$dir" "$TARGET_DIR/$dir"
done
for file in docs/journeys.md docs/hosting-macos.md; do
  copy_file_atomic "$SOURCE_ROOT/$file" "$TARGET_DIR/$file"
done
write_deployed_at_stamp

log "done ($(cat "$TARGET_DIR/.deployed-at"))"
