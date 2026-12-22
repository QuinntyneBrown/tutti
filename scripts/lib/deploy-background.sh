#!/usr/bin/env bash
# L2-058: redeploy the local install in the background after main changes on this Mac.
# Called by .githooks/post-commit, post-merge and post-rewrite. Never fails the Git command.
#   deploy-background.sh <reason>
repo_root="$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0
[ "$(uname -s)" = Darwin ] || exit 0
[ -f "$HOME/Library/LaunchAgents/to.tutti.node.plist" ] || exit 0   # Tutti is not installed here
[ "${TUTTI_NO_DEPLOY:-}" = 1 ] && exit 0
[ "$(git -C "$repo_root" symbolic-ref --quiet --short HEAD 2>/dev/null)" = main ] || exit 0
git_dir="$(git -C "$repo_root" rev-parse --git-dir)"
# Mid-rebase every replayed commit fires post-commit; post-rewrite deploys once when it finishes.
{ [ -d "$git_dir/rebase-merge" ] || [ -d "$git_dir/rebase-apply" ]; } && exit 0
options=()
if [ "$(git config --bool --get tutti.externalGateway)" = true ]; then options+=(--no-https); fi
log="$HOME/Library/Logs/Tutti/deploy.log"
mkdir -p "$(dirname "$log")"
echo "${1:-git}: deploying Tutti $(cat "$repo_root/VERSION" 2>/dev/null) locally in the background (log: $log)"
( cd "$repo_root" && echo "=== $(date) ${1:-git} $(git rev-parse --short HEAD) $(cat VERSION 2>/dev/null)" \
    && "$repo_root/scripts/deploy-local" "${options[@]}" ) >> "$log" 2>&1 < /dev/null &
disown 2>/dev/null || true
exit 0
