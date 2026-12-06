#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# The C# pole shader patcher's offline tests (Added by Wubarrk 2026-11-24/25). Run through heavy.sh 4G (tools/run-tests.sh shader-swap-cs does).
#   1. unit tests (LZ4, DXBC checksum against the libs-Tools tool's values, the GL/Vulkan/DXBC guards) on .NET 8 and on Mono (the game's runtime family)
#   2. the one-time-patch cache: key, reuse, another S, a changed bundle, a bundle that cannot be read (marker, no partial file, no retry until another version)
#   3. the C# output for the game's real Linux bundles against the Python reference (tools/shader-swap/compare_bundles.py: same archive names, objects, every field, every DECOMPRESSED
#      platform blob byte for byte; a byte-identical file is impossible: another bundle writer and LZ4 encoder)
#   4. the same for the Windows depot copy when it is there (Vulkan against the Python reference; Direct3D: every DXBC container checksum valid, every changed dword a ring literal)
# SWAP_BIG=1 adds the 758 MB c4210710 (Vegetation, StaticRock, Piece): the compare and the patch time and memory under Mono.
set -u
cd "$(dirname "$0")"
PY="${PYTHON:-$HOME/upy/bin/python}"
B="${VALHEIM_BUNDLES:-$HOME/.local/share/Steam/steamapps/common/Valheim/valheim_Data/StreamingAssets/SoftRef/Bundles}"
W="${VALHEIM_WIN_BUNDLES:-$HOME/.local/share/Steam/steamrt64/steamapps/content/app_892970/depot_892972/valheim_Data/StreamingAssets/SoftRef/Bundles}"
T="$(mktemp -d "${TMPDIR:-/tmp}/swapcs-XXXXXX")"
fail=0; n=0
step() { n=$((n+1)); echo "== $1"; shift; if ! "$@"; then fail=$((fail+1)); echo "  FAIL step"; fi; }
dotnet build -c Release -nologo -v q 2>&1 | grep -E "error|Build succ" | sort -u | head -5
step "unit (.NET 8)" dotnet bin/Release/net8.0/ShaderSwapCs.dll unit
if command -v mono >/dev/null; then step "unit (Mono)" mono bin/Release/net48/ShaderSwapCs.exe unit; else echo "== unit (Mono): NOT ASSESSED (no mono)"; fi
if [ -f "$B/b7b69eaf" ]; then
  step "cache (real Heightmap bundle, .NET 8)" dotnet bin/Release/net8.0/ShaderSwapCs.dll cache "$B/b7b69eaf" "$T/cache"
  if command -v mono >/dev/null; then step "cache (real Heightmap bundle, Mono: the one-time patch on a background thread)" mono bin/Release/net48/ShaderSwapCs.exe cache "$B/b7b69eaf" "$T/cache-mono"; fi
else echo "== cache: NOT ASSESSED (no game bundles at $B)"; fi
compare() {  # <label> <bundles dir> <bundle> <shader> <skip platform or empty>
  local lab="$1" dir="$2" id="$3" shader="$4" skip="${5:-}"
  mkdir -p "$T/$lab/cs" "$T/$lab/py"
  dotnet bin/Release/net8.0/ShaderSwapCs.dll build "$dir/$id" 2 "$T/$lab/cs" "$shader" | grep -E "wrote" | cut -c1-160 || return 1
  "$PY" -I ../shader-swap/make_pole_shaders.py --bundle "$dir/$id" --shader "$shader" --stretch 2 --out "$T/$lab/py" | tail -1 | cut -c1-100
  "$PY" -I ../shader-swap/compare_bundles.py "$T/$lab/py/${id}_pole2" "$T/$lab/cs/${id}_pole2" $skip | tail -3
  "$PY" -I ../shader-swap/compare_bundles.py "$T/$lab/py/${id}_pole2" "$T/$lab/cs/${id}_pole2" $skip | tail -1 | grep -q "^PASS"
}
if [ -f "$B/b7b69eaf" ]; then
  step "Linux Heightmap: C# against the Python reference" compare linux-hm "$B" b7b69eaf Custom/Heightmap
  step "Linux Water: C# against the Python reference" compare linux-water "$B" eb7a4308 Custom/Water
else echo "== Linux compare: NOT ASSESSED (no game bundles)"; fi
if [ -f "$W/b7b69eaf" ]; then
  step "Windows Heightmap (Vulkan platform 18 against Python; platform 4 skipped there)" compare win-hm "$W" b7b69eaf Custom/Heightmap 4
  step "Windows Heightmap DXBC: every checksum valid, every change a ring literal" "$PY" -I ../shader-swap/validate_dxbc.py "$W/b7b69eaf" "$T/win-hm/cs/b7b69eaf_pole2" 2
  step "Windows Water DXBC" bash -c "mkdir -p $T/win-w && dotnet bin/Release/net8.0/ShaderSwapCs.dll build $W/eb7a4308 2 $T/win-w Custom/Water >/dev/null && $PY -I ../shader-swap/validate_dxbc.py $W/eb7a4308 $T/win-w/eb7a4308_pole2 2 | tail -2"
else echo "== Windows: NOT ASSESSED (no depot copy at $W)"; fi
if [ "${SWAP_BIG:-}" = 1 ] && [ -f "$B/c4210710" ]; then
  step "Linux c4210710: C# against the Python reference" bash -o pipefail -c "mkdir -p $T/c4/cs $T/c4/py && dotnet bin/Release/net8.0/ShaderSwapCs.dll build $B/c4210710 2 $T/c4/cs Custom/Vegetation Custom/StaticRock Custom/Piece | grep wrote | cut -c1-200 && $PY -I ../shader-swap/make_pole_shaders.py --bundle $B/c4210710 --shader Custom/Vegetation --shader Custom/StaticRock --shader Custom/Piece --stretch 2 --out $T/c4/py | tail -1 | cut -c1-100 && $PY -I ../shader-swap/compare_bundles.py $T/c4/py/c4210710_pole2 $T/c4/cs/c4210710_pole2 | tail -2"
  if command -v mono >/dev/null; then step "Mono: the one-time patch of c4210710 (time and memory)" mono bin/Release/net48/ShaderSwapCs.exe build "$B/c4210710" 2 "$T/mono" Custom/Vegetation Custom/StaticRock Custom/Piece; fi
fi
rm -rf "$T"
echo "shader-swap-cs: $((n - fail)) of $n steps passed"
[ "$fail" = 0 ]
