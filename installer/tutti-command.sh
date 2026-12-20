#!/usr/bin/env bash
# Puts the tutti command (L2-079) on the user's PATH, for the macOS and Linux installers:
#
#   link_tutti_command <bin> <home> <profile>...    ~/.local/bin/tutti -> <bin>/tutti, and ~/.local/bin on the PATH
#                                                   of new terminals: one marked line in each profile named. The first
#                                                   profile is created if missing; the others only if they exist.
#   unlink_tutti_command <bin> <home> <profile>...  removes that link (never another program's tutti) and the lines
#
# The line adds ~/.local/bin only when the shell's PATH lacks it, so it changes nothing where it is already there.

TUTTI_COMMAND_MARK='# Added by Tutti for the tutti command'

_tutti_path_line() {
  # shellcheck disable=SC2016 # expanded by the shell that reads the profile
  printf '%s %s\n' 'case ":$PATH:" in *":$HOME/.local/bin:"*) ;; *) PATH="$HOME/.local/bin:$PATH" ;; esac' "$TUTTI_COMMAND_MARK"
}

link_tutti_command() {
  local bin="$1" home="$2"
  shift 2
  mkdir -p "$home/.local/bin"
  ln -sfn "$bin/tutti" "$home/.local/bin/tutti"
  local first=1 profile
  for profile in "$@"; do
    if [ -f "$home/$profile" ] || [ "$first" = 1 ]; then
      touch "$home/$profile"
      grep -qF "$TUTTI_COMMAND_MARK" "$home/$profile" || _tutti_path_line >> "$home/$profile"
    fi
    first=0
  done
}

unlink_tutti_command() {
  local bin="$1" home="$2"
  shift 2
  local link="$home/.local/bin/tutti"
  if [ -L "$link" ] && [ "$(readlink "$link")" = "$bin/tutti" ]; then rm -f "$link"; fi
  local profile kept
  for profile in "$@"; do
    [ -f "$home/$profile" ] || continue
    grep -qF "$TUTTI_COMMAND_MARK" "$home/$profile" || continue
    kept="$(mktemp)"
    grep -vF "$TUTTI_COMMAND_MARK" "$home/$profile" > "$kept" || true
    cat "$kept" > "$home/$profile"
    rm -f "$kept"
  done
}
