# upgrade-tests

Offline checks (no game) of the 0.11.0 biome API, the folded upgrade core and the pole fixes: the distance field behind `BiomeApi.EdgeDistance` against brute force, the overlay and the
upgrade sidecar (codec, forward compatibility, damage, atomic write), the overlay's gate and `GetBiome` postfix, the missing-biome guard against the game's own `GenerateSectors`, `bc upgrade`, the
host adapter on the core that is in Better Continents' own assembly (state round trip, backup, the gate); and, in `Tests.Fold.cs`:

* the fold: no type of the core carries `[HarmonyPatch]`, one list of 12 patch classes with 12 different targets, `GetBiome` carrying the core's one prefix and one postfix, the 11 others applied by
  hand and taken off again (`GetBiome` itself cannot be patched offline: it calls the engine's noise);
* the join gate's rule (`JoinGate.Decide`: no state, no hello, an older protocol, a newer one);
* upgrade-only mode (`BcUpgradeHost.OwnsFolder`, `bc upgrade plan|confirm|locations|status` forwarded to `biomeupgrade` on a world without Better Continents, mode Off answers legacy everywhere);
* U3: the planner against a live overlay in mode Off (region and holes found, the pin protects every explored zone), and the same with the overlay only on disk (0 zones: the defect);
* the pole fixes: stretch 1 changes nothing at 78,961 points; at stretch 2 the snow paint's ring and the felt calm sea equal the biome's ring at every point of a 42 km square; the sea field's rings; the
  transpilers on the game's `TerrainComp.PaintCleared`, `EnvMan.UpdateEnvironment` and `EnvMan.GetBiome` IL, after a line-for-line copy of Expand World Size 1.45's own transpiler (whose shape is checked
  against the shipped DLL); `bc_poles`'s probe lines (printed as INFO for New Dawn's real positions).

Checks that need Expand World Data's biome names (the biome `wastes`; `bc upgrade map confirm` going live) are in `../ewd-tests`, mode `wastes`.

`dotnet run -c Release -- plant <world folder> native|off|clear <biome> <seed> <world name> [radius]` writes a control state into a world's `BetterContinentsUpgrade` sidecar (the lab's planted
`Native` control: a world with the file is read by the core through Better Continents' host, whether or not it has Better Continents settings).

Build `BetterContinents.csproj` (Release) first, then `dotnet run -c Release` here, or `tools/run-tests.sh upgrade-tests` (through `~/valheim-testbed/heavy.sh 4G`).
Last line: `upgrade-tests: N/M checks passed`. The core's own 151 checks are in `../core-tests`.
