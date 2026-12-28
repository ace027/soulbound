#!/usr/bin/env bash
# The simulator must not notice a game-only skill. Runs it here and on another version, and compares every file it writes.
# usage: same-reports.sh [BASE]     BASE is the version to compare with: origin/dev if left out. Takes about a minute.
set -euo pipefail
here=$(git rev-parse --show-toplevel); against=${1:-origin/dev}; work=$(mktemp -d)
cleanup() { git -C "$here" worktree remove --force "$work/tree" 2>/dev/null || true; rm -rf "$work"; }
trap cleanup EXIT
git -C "$here" worktree add --quiet --detach "$work/tree" "$against"

run() {   # name, folder
  dotnet build "$2/src/Soulbound.Sim" -c Release --nologo -v quiet -o "$work/bin-$1" >/dev/null
  for phase in 1 2; do for seed in 7 42; do
    local extra=(); [ $phase = 2 ] && extra=(--phase 2)
    (cd "$2" && dotnet "$work/bin-$1/Soulbound.Sim.dll" --seed $seed --bots 100 "${extra[@]}" --out "$work/out-$1/phase$phase-seed$seed" >/dev/null)
  done; done
}
run before "$work/tree" & first=$!
run after "$here" & second=$!
wait $first; wait $second

files=$(find "$work/out-after" -type f | wc -l)
[ "$files" -ge 8 ] || { echo "FAIL: expected at least 8 files, found $files"; exit 1; }
if diff -rq "$work/out-before" "$work/out-after"; then echo "Same reports as $against: $files files, seeds 7 and 42, phases 1 and 2."; else echo "FAIL: the reports differ from $against."; exit 1; fi
