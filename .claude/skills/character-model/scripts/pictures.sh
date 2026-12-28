#!/usr/bin/env bash
# Builds a race's body and takes its pictures in the game itself.
#
#   pictures.sh <race> <export.vrm> <picture folder>
#   pictures.sh <race> - <picture folder>      keeps the body as it is and only takes the pictures
#
# Needs BLENDER and GODOT (paths to the programs) and dotnet. Leaves body.png, face.png, light.png and moves.png in the
# folder, and every single picture in its "all" folder. The game window opens beyond the right edge of the screen.
set -euo pipefail
race=$1 vrm=$2
mkdir -p "$3/all"
here=$(cd "$(dirname "$0")" && pwd) out=$(cd "$3" && pwd)
command -v cygpath >/dev/null && { here=$(cygpath -m "$here") out=$(cygpath -m "$out"); }
[ "$vrm" = - ] || vrm=$(realpath "$vrm")
[ "$vrm" = - ] || ! command -v cygpath >/dev/null || vrm=$(cygpath -m "$vrm")
cd "$here/../../../../client/game"
log="$out/all/log.txt"; : > "$log"

if [ "$vrm" != - ]; then
    "$BLENDER" -b --python-exit-code 1 -P "art/$race.py" -- "models/$race.glb" "$vrm" >> "$log" 2>&1 || { tail -20 "$log"; exit 1; }
fi
dotnet build SoulboundGame.csproj -v quiet -nologo >> "$log" 2>&1 || { tail -20 "$log"; exit 1; }
if [ ! -f "models/$race.glb.import" ]; then
    # The Human's import settings. With Godot's own, it spills the body's pictures into models/. Godot adds its own id and paths.
    { printf '[remap]\n\nimporter="scene"\nimporter_version=1\ntype="PackedScene"\n\n[deps]\n\nsource_file="res://models/%s.glb"\n\n' "$race"; sed -n '/^\[params\]/,$p' models/human.glb.import; } > "models/$race.glb.import"
fi
"$GODOT" --headless --path . --import >> "$log" 2>&1
"$GODOT" --path . --resolution 900x1100 --position 6000,100 -- "--race=$race" "--model=$out/all" >> "$log" 2>&1

row() { local name=$1 tall=$2; shift 2; "$BLENDER" -b --python-exit-code 1 -P "$here/row.py" -- "$out/$name.png" "$tall" "${@/#/$out/all/}" >> "$log" 2>&1; }
row body 1100 body-front.png body-side.png body-back.png
row face 1100 face-front.png face-three.png face-side.png
row light 1100 night-body.png sunset-body.png rain-body.png
cp "$out/all/moves.png" "$out/moves.png"
if grep -iE "error|exception" "$log" | grep -vE "0 Error|UVs are required"; then echo "Look at $log"; fi
ls "models/${race}_"* 2>/dev/null && echo "Godot spilled pictures into models/: check the import settings"
echo "Pictures are in $out"
