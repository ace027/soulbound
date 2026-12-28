#!/usr/bin/env bash
# The test bot goes through the first dungeon with and without some skills, on the same seeds, and nobody heals it.
# usage: dungeon.sh SKILL,SKILL [--spells] [--good] [--race=ID]     SEEDS=20 and JOBS=4 can be set. Needs GODOT, the path to the program.
# Both sides start as "--trained" does. Every finished run is one line in $OUT, so a stopped measurement goes on where it was.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); export GAME="$here/../../../../client/game" KNOWS=$1; shift; export MORE="$*"
export OUT=${OUT:-$(mktemp -d)}; mkdir -p "$OUT"; echo "Runs are kept in $OUT"
dotnet build "$GAME" -v quiet -nologo >/dev/null
one() {
  local side=$1 seed=$2 file="$OUT/$1-$2.txt" knows=(); [ -s "$file" ] && return 0
  [ "$side" = with ] && knows=("--knows=$KNOWS")
  timeout 600 "$GODOT" --headless --path "$GAME" --fixed-fps 60 -- --trained --delve --unaided $MORE "--seed=$seed" "${knows[@]}" 2>&1 | grep -E "^(RESULT|FAIL)" > "$file.part" || true
  [ -s "$file.part" ] || echo "FAIL no result" > "$file.part"
  mv "$file.part" "$file"
}
export -f one
for seed in $(seq 1 "${SEEDS:-20}"); do echo without $seed; echo with $seed; done | xargs -P "${JOBS:-4}" -L 1 bash -c 'one "$@"' _
python3 "$here/dungeon.py" "$OUT"
