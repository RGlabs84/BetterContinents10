#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# The shader swap's offline tests (Added by Wubarrk 2026-11-24): the guards on made-up programs, the guards on a tampered copy of the game's real Water shader, and the patcher on the real
# Water and Heightmap bundles with verify_swap (every byte that differs is a counted ring literal). SWAP_BIG=1 adds the 758 MB c4210710 (Vegetation, StaticRock, Piece: ~3 GB of RAM, minutes).
# Cache keying is stage 2 (the C# port); not assessed here. Run through heavy.sh 4G (tools/run-tests.sh shader-swap does).
set -u
cd "$(dirname "$0")"
PY="${PYTHON:-$HOME/upy/bin/python}"
B="${VALHEIM_BUNDLES:-$HOME/.local/share/Steam/steamapps/common/Valheim/valheim_Data/StreamingAssets/SoftRef/Bundles}"
out="$(mktemp -d "${TMPDIR:-/tmp}/swap-tests-XXXXXX")"
fail=0; n=0
run() { n=$((n+1)); echo "== $*"; if ! "$@"; then fail=$((fail+1)); fi; }
run "$PY" -I test_guards.py
run "$PY" -I test_tamper.py
for x in "eb7a4308 Custom/Water" "b7b69eaf Custom/Heightmap"; do
  set -- $x
  run "$PY" -I make_pole_shaders.py --bundle "$B/$1" --shader "$2" --stretch 2 --out "$out"
  run "$PY" -I verify_swap.py "$B/$1" "$out/$1_pole2" 2
done
if [ "${SWAP_BIG:-}" = 1 ]; then
  run "$PY" -I make_pole_shaders.py --bundle "$B/c4210710" --shader Custom/Vegetation --shader Custom/StaticRock --shader Custom/Piece --stretch 2 --out "$out"
  run "$PY" -I verify_swap.py "$B/c4210710" "$out/c4210710_pole2" 2
fi
rm -rf "$out"
echo "shader-swap: $((n - fail)) of $n steps passed"
[ "$fail" = 0 ]
