#!/usr/bin/env bash
# Added by Wubarrk on 2026-10-04 for the unifying refactor and the vegetation twin guard (0.10.0), and modified on 2026-10-06 for the Forest Scale default (0.10.2) and for 16k worlds (0.10.3), and on 2026-10-07 for baked placements (0.10.4), and on 2026-10-13 for BC's own water (0.10.5), and for the forced genloc (0.10.5), and for lakes and clearing (0.10.5), and on 2026-10-26 for Upgrade World compatibility (0.10.7), and on 2026-11-24 for the biome API and the BiomeUpgrade adapter (0.11.0).
# SPDX-License-Identifier: MIT
#
# Builds the plugin (Release) and runs every offline suite against it, one after another, memory-capped and niced:
#   golden-tests      the reference recordings (tools/golden-tests/golden): any difference fails
#   altbiome-harness  alt-biome control, planting, export round trip
#   export-tests      world export math, passes and the end-to-end coroutine
#   import-tests      world import, presets, export.cfg, the Directory way
#   livecfg-tests     live config, transfer rate, world cache, minimap
#   ewd-tests         Expand World Data biomes (vanilla and EWD processes; the 1.73 and 1.79 bridges against the real DLLs, the bridge against made layouts, what Expand World Size looks
#                     up, and The Wastes' biome "wastes": the legend, the sample map, the distance field, the overlay, bc upgrade, the missing-biome guard)
#   twin-tests        the vegetation twin guard, bc_twins' scan, the PlaceVegetation tracking on the game's IL
#   size-tests        the world's size: WorldGeometry, SetSize, the edge-of-world patches on the game's IL; the water depth patch; the lakes'
#                     merge (LakeMerge against the game's code) and the layout group that carries it, patched for real
#   sector-tests      the sectors of a world past the game's 16 km (WorldSectors): the sector, index and chunk map for all 2048 x 2048 zones, the
#                     transpilers on the game's IL (client and dedicated server), the game's save planning run patched, when the map is on (the
#                     Wide Sectors setting, the world's marker, the save's chunks), the conversion of a save made with the game's sectors, and what
#                     happens when the patches cannot be installed
#   tile-tests        the maps' tiles: the codec, every map kind sampling as before, saves in tiles, the cache; the PNG reader and writer
#                     (PngRows against ImageSharp on every kind of picture, odd ones included; PngWriter's zlib stream), how a map's picture
#                     comes (by rows, whole, or whole again when the stream ends early), the 16,384 px limits, the settings package and the
#                     client's join (hash, progress), the location map's pins. "big" (by hand: dotnet bin/Release/net8.0/AltBiomeHarness.dll big)
#                     makes every kind of map at 16,384 px
#   zone-tests        zone regeneration: what protects a zone (pieces, tombstones, players, worked ground), locations kept whole,
#                     the plan and the work, saves and stops in the middle, requests and errors (Unity's coroutines stood in for),
#                     a world that closes in every phase, time-slicing and bandwidth, the ground at a border, the Debug Reset
#                     Command and Forest Scale migrations, "bc regen", the game code it relies on, a whole made-up world
#   high-tests        terrain up to 16 km: when a world is a high world (the High Terrain setting: Auto, On, Off), heights at Heightmap Amount 81,
#                     what is inside a dungeon, the patches of the game's height rules on the client's and the dedicated server's IL, an
#                     inventory of the game's numbers, what a world saves of the setting, DynamicPatch's patches on and off on the game's methods
#   uw-tests          Upgrade World's side (compatiblity/UW.cs): the names looked up in the real UpgradeWorld.dll 1.87, its config bound for real, its
#                     locations_restore merge with and without Better Continents' safeguard, ClearNonPlacedLocations under its skip, the warning for
#                     "upgrade ashlands"
#   upgrade-tests     the biome API and the BiomeUpgrade adapter (0.11.0): the distance field against brute force, the overlay and the upgrade sidecar (codec, forward
#                     compatibility, damage), the overlay's gate and GetBiome patch, the missing-biome guard, bc upgrade, the adapter against the real BiomeUpgrade.dll
#   core-tests        the upgrade core's own 151 checks (tools/core-tests: the standalone BiomeUpgrade 0.1.3's Program.cs and its independent Wastes transcription, run on
#                     Upgrade/Core: the state codec, the pin map, the planner, the wedge geometry, the grid overlay)
#   shader-swap       the pole shader swap's patcher (tools/shader-swap): its guards on made-up programs and on a tampered copy of the game's real Water shader, and the patcher on the
#                     game's real Water and Heightmap bundles with verify_swap (only counted ring literals differ). Needs the game's SoftRef bundles; SWAP_BIG=1 adds c4210710
#   shader-swap-cs    the C# patcher inside the plugin (tools/shader-swap-cs): unit tests on .NET 8 and Mono, the one-time-patch cache, and its output against the Python reference
#                     on the game's real Linux bundles and the Windows depot copy (Direct3D checksums); SWAP_BIG=1 adds the 758 MB bundle and the Mono timing
#   compat-tests      the Valheim 1.0.30 compatibility patcher (patcher/CompatShims.cs): the two shims on the game's real 1.0.30 assemblies, then the lab's real mods (Expand World Data
#                     1.80/1.81, Jotunn, Upgrade World, TheWastes) and the New Dawn profiles resolve against them; a game that still has the members is left alone; SetValue's semantics
#   ews-tests         Expand World Size 1.45's bridge to Better Continents: the names its lookup holds (read from its IL) resolved in the plugin, and
#                     what it calls (SetSize, SetStretch, the enabled flag)
#   jere-names        (not a suite: tools/check-jere-names.sh) every name of Expand World Data, Expand World Size and Upgrade World that the source
#                     looks up, resolved in their DLLs (EWD 1.73 and 1.79, EWS 1.45, UW 1.87); exit code 1 on a missing name
#   placement-tests   baked placements: format 1 read and written (the checks of the spec's 2.2 each by name), VALtima's real file, the layer in the
#                     world's settings (DataKeys 70 and 71, a 0.10.3 reader's stop), edits, merges and patches, and the tests each slice adds
#                     (Tests.<Slice>.cs: every static method named *Test of the partial class Tests runs). "dotnet run -c Release -- <part of a
#                     test's name>" runs some
#   water-tests       BC's own sea: the waves against the game's CalcWave and the shader's weights, the sea field (exact distances against brute force,
#                     the same bytes whatever the threads, the sampler, the world's own rules with the layout patched for real, the red mask,
#                     whether the world's sea is the game's, the cost of a field for VALtima's size), and the two felt toggles on the game's
#                     methods (the candidate worlds, what the prefixes answer, the field's life, other mods' patches on the waves)
#                     and 'bc genloc' (the words, the refusals, a live or dead run, the counts and lines, the game's code it relies on)
#   lake-tests        lakes and the clearing mask (ported from Tarn): Tarn's lake lines and .clear file read and written, blobs 72 and 73, the mask's Covers against a
#                     transcription of Tarn's areas and the game's loop, the settings' keys 72 and 73 and what the released Better Continents does with them, the Directory's
#                     files and Tarn's own folder, the postfix on the game's InsideClearArea, the push, the bc_lake words; and the lake engine's flood, spill and tiles
#                     (Tests.<Part>.cs: every static method named *Test of the partial class Tests runs). The old-reader test needs the released package: BC_RELEASES names
#                     the folder with BetterContinents-v0.10.4-hexium.zip (HexiumDist, and the main checkout's, are looked in too); when it is found this script sets
#                     BC_REQUIRE_RELEASES=1, so that a test that then cannot find a zip fails (BC_REQUIRE_RELEASES=0 turns that off)
# Usage: tools/run-tests.sh [suite ...]   (default: all). Exit code 1 when the build or any suite fails.
set -u
cd "$(dirname "$0")/.."
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
# ulimit -v breaks CoreCLR's heap reservation; a hard GC heap limit caps it instead.
export DOTNET_GCHeapHardLimit="${DOTNET_GCHeapHardLimit:-0xC0000000}"
# The old-reader tests need the released packages (BetterContinents-v<version>-hexium.zip): with the zips on this machine a test that cannot find one is a failure, not
# a SKIPPED that passes. They are looked for in BC_RELEASES, this repository's HexiumDist, and (for a worktree under .work/) the main checkout's.
if [ "${BC_REQUIRE_RELEASES:-}" != "0" ]; then
  for d in "${BC_RELEASES:-}" HexiumDist ../../HexiumDist; do
    if [ -n "$d" ] && [ -f "$d/BetterContinents-v0.10.4-hexium.zip" ]; then
      export BC_RELEASES="$(cd "$d" && pwd)"
      export BC_REQUIRE_RELEASES=1
      break
    fi
  done
fi
logs="$(mktemp -d "${TMPDIR:-/tmp}/bc-tests-XXXXXX")"
suites=("$@")
[ ${#suites[@]} -eq 0 ] && suites=(golden-tests altbiome-harness export-tests import-tests livecfg-tests ewd-tests twin-tests size-tests sector-tests tile-tests zone-tests high-tests placement-tests water-tests lake-tests uw-tests upgrade-tests core-tests ews-tests jere-names shader-swap shader-swap-cs compat-tests)

echo "== building the plugin"
if ! nice -n 10 dotnet build -c Release BetterContinents.csproj > "$logs/build.log" 2>&1; then
  grep -E "error|Error" "$logs/build.log" | sort -u | head -20
  echo "BUILD FAILED (log: $logs/build.log)"
  exit 1
fi
grep -E "Warning\(s\)|Error\(s\)" "$logs/build.log" | tail -2
md5sum obj/Release/net4.8/BetterContinents.dll dist/plugins/BetterContinents.dll 2>/dev/null

failed=()
for s in "${suites[@]}"; do
  echo "== $s"
  if [ "$s" = jere-names ]; then run="tools/check-jere-names.sh"; elif [ "$s" = shader-swap ]; then run="tools/shader-swap/run_tests.sh"; elif [ "$s" = shader-swap-cs ]; then run="tools/shader-swap-cs/run_tests.sh"; else run="cd tools/$s && nice -n 10 dotnet run -c Release"; fi
  if (eval "$run" > "$logs/$s.log" 2>&1); then
    tail -n 2 "$logs/$s.log"
  else
    grep -E "FAIL|CRASH|error|MISSING|UNLISTED" "$logs/$s.log" | head -20
    tail -n 2 "$logs/$s.log"
    failed+=("$s")
  fi
done
echo "== logs in $logs"
if [ ${#failed[@]} -gt 0 ]; then
  echo "FAILED: ${failed[*]}"
  exit 1
fi
echo "ALL PASSED: ${suites[*]}"
