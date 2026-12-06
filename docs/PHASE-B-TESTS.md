# Phase B: the offline tests for 0.11.0 (listed 2026-11-24, NOT run: no builds were allowed in Phase A)

Build first (`HEAVY_ONE_LANE=1 ~/valheim-testbed/heavy.sh 4G ... tools/run-tests.sh`, on the owner's word). Source changed in Phase A: `BetterContinents.BiomeCachePatch.cs:164` and `BetterContinents.cs:557` (the published 0.10.8 lines), `Serialize.cs`
(`MaxVersion` 13, `RingsVersion`, `RingFixes`), `BetterContinents.WorldSizePatch.cs` (`Group.Mode`, `PatchWorldSize(..., ringFixes, layoutRatio)`, `GetAshlandsHeightTranspiler`, comments), `Patcher.cs` (`PatchWorldSize` call), version strings 0.10.8 -> 0.11.0.

## A. Expected to need an edit (the version moved from 12 to 13 for NEW worlds)
1. `tools/import-tests/Program.cs:778, 813, 816, 819`: assertions that a new world is version 12 / `NewWorldVersion == 12` mean "the newest": make them `MaxVersion` (13). Check each case; an export's own version (12) must stay 12.
2. `tools/golden-tests`: re-record (deliberately, only the lines that say so) the From-Config dumps that print `Version 12` (`golden/fine.tsv` rows `*/dump/001`) and any `settings` value for `MaxVersion`/new-world bytes; every other golden line must be 0 differences. Report the exact list of changed lines.
3. `tools/livecfg-tests/CacheTests.cs:92` passes `MaxVersion` as the format: its recorded hash/bytes may change; check.
4. `tools/export-tests`, `tools/high-tests`, `tools/lake-tests` build settings with `Version = 12` by hand: they must be UNCHANGED (this is the old-world control).

## B. New checks
1. **Old worlds are bit for bit** (size-tests, new file `Rings.cs`): with `ringFixes = false` the transpiler output for `GetAshlandsHeight` equals today's (`ldc.r8 10150 -> TotalRadius`, nothing else) for vanilla (unpatched), 20,000/500, 12345.6/777.7 and drop-off disabled: 0 instruction differences against the published 0.10.8 DLL's IL (read both with Cecil).
2. **New worlds**: with `ringFixes = true`, ratio 2 (World Size 20,000, Edge 500): `ldc.r8 1000 -> 2000`, `7500 -> 15000`, `10150 -> 20150`, and no other constant changed (600, 0.3, 100 untouched). Ratio 1 (Expand World Size installed, layout vanilla, World Size 20,000): `1000`, `7500` unchanged, `10150 -> 20150`. An odd size (12345.6 / 777.7, ratio 1.23456): 1234.56, 9259.2, 12495.6. Vanilla size with ringFixes: group unpatched (0 changes). Edge Size 1000 at 20 km: `10150 -> 20150` (not `TotalRadius - 350`).
3. **Group mode**: `Group.Changes(size, mode)` is true when only the mode changes, false when size and mode are the same, vanilla still unpatched; an old-then-new world in one session repatches (Harmony patch count on the method stays 1 per group).
4. **Sampled heights** (a managed transcription of `DG/WorldGenerator.cs:1219-1230`, the belt, width and coast factors; the engine's own `GetAshlandsHeight` cannot run offline, `size-tests/Program.cs:424`): 2,000 points on a 10 km world and a 20 km layout world, factors with the OLD constants = factors with the PATCHED IL's constants for an old world (0 differences), and for a version-13 20 km world: width factor = 0 beyond |x| = 15,000 (old: 7,500), belt = 2,000 m (old 1,000), coast factor at r = 20,500 equals the stock factor at r = 10,500 on a 10 km world (0.417, within 1e-6), at r = 20,150 equals 1.
5. **Versions**: a new world from the New World screen / From Config is 13 and `RingFixes` true; a world read from a version-12 file has `RingFixes` false and is saved back as 12; 13 is saved as 13; a 13 file read by the `>= UnifiedVersion` rules behaves as 12 for everything except the rings; `Override version` 12 makes a 12; `WorldCacheShare` accepts a 13 and refuses a 14; the settings package of a 13 world round-trips through `Serialize`/`Deserialize` byte for byte.
6. **The published 0.10.8 lines**: `TryLoadCachePrefix` accepts a world whose `m_worldVersion == CheatCleanSlate` (42) and rejects 41 and 43 (`!=` is right here: see STATUS); `TryLoadMinimapTextureData` likewise.
7. **No ring change elsewhere**: `AshlandsTranspiler`, `IsDeepnorthTranspiler`, `DeepNorthTranspiler` outputs identical to the published build (0 differences).
8. All other suites: same counts as `results/AFTER-0.10.8-r2.md`, except the edits in A.

## C. In game (the lab, headless, later)
* A v12 20 km layout world copy: `GetAshlandsHeight` at 2,000 points (hash) with the published DLL and with this build: identical.
* A new v13 20 km world: the points of `docs/RIM-AND-POLES.md` section 5; Ashlands land beyond |x| = 7,500 m; coast at the rim.


## Results (2026-11-24, DLL md5 bf1cc9a81aac8ef70308f445de7b98d4)

Every suite of `tools/run-tests.sh` passes: golden 0 differences (re-recorded for the 4 new config entries and Version 13), altbiome 282/282, export 674, import 439, livecfg 104, ewd-tests (vanilla 63, ewd 174, bridge173 17, bridge179 17, bridge180 17, bridgesynth 12, bridgeews 4, wastes 43), twin 46, size 210, sector 485, tile 428, zone 1409, high 891, placement 6472 in 168 tests, water 250, lake 653 in 56, uw 60, upgrade-tests 171, core-tests 151, ews 21, jere-names 39 resolved / 0 missing / 0 unlisted. Import-tests expectations changed on purpose: a new world From Config is version 13; a world made from an export is the export's own version 12.
