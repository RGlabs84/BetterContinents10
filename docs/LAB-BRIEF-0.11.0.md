# Lab brief for Better Continents 0.11.0 (the upgrade core folded in, the pole fixes)

Written 2026-11-24 by the BC agent for the lab (`~/WubarrkCODING/WastesWorldLab`). Everything here is an exact string from the code of this tree; nothing in it was run in a game. The lab runs every game test on the DLL named in section 1.
Facts read from code are marked with their file; what only a game can show is in section 8.

## 1. The build

| | |
|:--|:--|
| DLL | `~/WubarrkCODING/BetterContinents10/dist/plugins/BetterContinents.dll` (the ILRepack-merged one; `batchBC.sh` refuses any other md5), md5 `bf1cc9a81aac8ef70308f445de7b98d4` |
| PDB | `~/WubarrkCODING/BetterContinents10/dist/plugins/BetterContinents.pdb`, md5 `e821538b7167b8a7f85063b2196eddd7` (matches the DLL: `pdb_match.py` says match, id f520486a-9bd9-a52e-911e-c0809212e442) |
| BepInEx plugin | GUID `BetterContinents`, name `Better Continents`, version `0.11.0`; no `[BepInDependency]` of any kind |
| BiomeUpgrade | **no DLL**: the core is inside `BetterContinents.dll`. Load no `BiomeUpgrade.dll` (except for the census, section 6). `LAB_BU_ASM=BetterContinents` |
| Needs | Expand World Data (`Biome data` on, `World data` off on New Dawn) for the biome id; The Wastes for the rule's biome; Expand World Size for the pole fixes |

## 2. The names `batchBC.sh` has placeholders for

| Placeholder | Exact string | Where |
|:--|:--|:--|
| `BC_CMD` (the core's console command) | `biomeupgrade` (words: *nothing*/`plan`, `confirm a`, `confirm b`, `confirm a force`, `locations`, `status`). Server or admin only (`onlyServer`, `remoteCommand`, `onlyAdmin`). On a world WITHOUT Better Continents, `bc upgrade plan`, `bc upgrade confirm a`, `bc upgrade locations`, `bc upgrade status` are forwarded to it unchanged (the `bc` tree needs devcommands on) | `Upgrade/Game/UpgradeCommand.cs:27`, `BiomeUpgradeCommands.cs` |
| `BC_TAP` (the log tag of the command's answers) | `[biomeupgrade]` (unchanged from the standalone: every answer line is logged as `[biomeupgrade] <text>` by the BepInEx source `Better Continents`, i.e. `[Info   :Better Continents] [biomeupgrade] ...`) | `Upgrade/Game/CommandPatches.cs` (`Say.To`) |
| `BC_API_TYPE` (public Api) | `BiomeUpgrade.Game.Api` in assembly `BetterContinents` (public static: `Mode`, `State`, `IsLegacy(float,float,bool)`, `Applies`, `CoordinateScale`, `RealWorldRadius`, `RegisterRelabel(...)`, `RegisterHost(...)`, event `StateChanged`) | `Upgrade/Game/Api.cs` |
| `BC_RUNTIME_TYPE` | `BiomeUpgrade.Game.Runtime` (INTERNAL static class: reflect with `BindingFlags.NonPublic`; `Current` -> `Snapshot` with `.Mode` and `.State`, `Rules` -> `RelabelRule[]`, `ActiveHost`, `CoordinateScale`, `Preview` (thread-static)) | `Upgrade/Game/Runtime.cs` |
| `BC_STATE_TYPE` | `BiomeUpgrade.Core.UpgradeState` (public: `Mode`, `BiomeName`, `Pin`, `HoleZones`, `InnerRadiusReal`, `ToBytes()`, `TryFromBytes`) | `Upgrade/Core/UpgradeState.cs` |
| other types worth reading | `BetterContinents.BiomeOverlayStore` (internal static: `Current`, `Active`, `ResolvedBiome`), `BetterContinents.PoleFixes` (internal static: `Active`, `Stretch`, `IsDeepnorthAt(float,float)`, `EnvAshlands(float,float,int)`), `BetterContinents.BetterContinents+DeepNorthWeather` (public static: `IsDeepnorth(float x, float y, float z)`), `BiomeUpgrade.Game.UpgradeCore` (internal static: `Active`, `StartNote`, `Harmony`, `PatchClasses`), `BiomeUpgrade.Game.JoinGate` (internal static) | |
| `BC_CFG_NAME` | `BetterContinents.cfg` (BepInEx's `BepInEx/config/BetterContinents.cfg`; the plugin's GUID is the name) | |
| the core's Harmony id | `wubarrk.biomeupgrade.core` (the standalone's was `wubarrk.biomeupgrade`; a `PatchCensus` of `GetBiome` must find ONE prefix and ONE postfix of the core, owner `wubarrk.biomeupgrade.core`, plus the prefixes/postfixes of Expand World Data and Expand World Size; Better Continents' own `BetterContinents.Harmony` has none on `GetBiome` on a world without a Better Continents sidecar) | `Upgrade/Game/UpgradeCore.cs` |

Reading the state: `BiomeUpgrade.Game.Api.Mode` (property, `WorldMode`: `Off`, `Native`, `Upgraded`), `Api.State` (`UpgradeState` or null).

## 3. The config files (`tools/bc-cfg/`)

Section `[13 BetterContinents.BiomeUpgrade]` (the 14th group of the schema, so the 13 sections before it keep their numbers). Keys, defaults and what each does:

| Key | Default | |
|:--|:--|:--|
| `Verbose Log` | false | the core logs every state load and save, sync and relabel decision |
| `Built-in Wastes Rule` | true | the core's own copy of The Wastes' wedge when no mod registered a rule. **false = no rule: a world created then is plain (mode Off): this is how phase U1 makes its world** |
| `Fit Location Windows To The World Radius` | true | `biomeupgrade locations` |
| `Fix Poles On Stretched Worlds` | true | the pole fixes (section 5) |

`tools/bc-cfg/pole-off.cfg`:

```
[13 BetterContinents.BiomeUpgrade]
Fix Poles On Stretched Worlds = false
```

`tools/bc-cfg/pole-on.cfg`:

```
[13 BetterContinents.BiomeUpgrade]
Fix Poles On Stretched Worlds = true
```

`tools/bc-cfg/u1-plain.cfg` (phase U1 only; U2 and U3 run with the default, rule on):

```
[13 BetterContinents.BiomeUpgrade]
Built-in Wastes Rule = false
```

The pole fixes need a world loaded (they are off in the main menu), Expand World Size's `Stretch world` other than 1, and a world that does not use Better Continents. The setting is live (read when the world loads and when the file changes), but start each run with the file in place.

## 4. What the log says (exact strings, in the order of a run)

At start (BepInEx log, source `Better Continents`):

* `Biome upgrade: ...` is Better Continents' own line, tagged `[BetterContinents]`: `[BetterContinents] Biome upgrade: the upgrade core 0.1.3-bc (protocol 3) is part of Better Continents; host "BetterContinents" keeps its state in the world folder's BetterContinentsUpgrade, a world without our files uses the core's own store.`
* after every plugin has started: `BiomeUpgrade core 0.1.3-bc (protocol 3) is part of Better Continents. EWD: <version> (biome lookup bound); EWS: <version> (stretch bound)`. If it says `(stretch NOT found)` or `(biome lookup NOT found)` the bridge did not find the name: say so and stop that run.
* a stale standalone `BiomeUpgrade.dll`: if it loaded BEFORE Better Continents: `BiomeUpgrade: a standalone BiomeUpgrade.dll (<its version>) is also installed. Better Continents carries the upgrade core itself now, so its patches were taken off (<n> methods) and this copy is the owner. Delete BiomeUpgrade.dll from the plugins folder.` If Better Continents loaded first, the standalone logs its own `BiomeUpgrade: another copy is already loaded in this process (Harmony id 'wubarrk.biomeupgrade'): this copy stays inert.` and its `Active` stays false. Either way the census must show the core's patches (owner `wubarrk.biomeupgrade.core`) and none of `wubarrk.biomeupgrade`.

At a world's start (from the core, BepInEx source `Better Continents`): `world '<name>' host <DefaultHost|BetterContinents>: <how>; mode <Off|Native|Upgraded>; coordinate scale <2 on New Dawn>; rule 'wastes' -> biome <id>` (`WorldStart.Finish`). On a world with no sidecar the host is `DefaultHost`. `host BetterContinents` means Better Continents settings or the sidecar are in the world's folder.

Join (server log):

* a client without the core on a world with a running state (mode Native or Upgraded): `BiomeUpgrade: refused <player> (<uid>): this world has an upgrade state (<biome>, <mode>) and the client has no upgrade core (it needs Better Continents 0.11.0 or newer).` The client sees the game's own incompatible-version screen (`ErrorVersion`); nothing else can reach a game without the core. `LOOK` at the picture.
* a client whose core has a lower protocol: `... and the client has an older upgrade core than this server (protocol below 3).` and the client is told: `This world was upgraded with a new biome (<biome>). Your Better Continents is too old to draw it the same way. Update it to the server's version and reconnect.` (client log: `the server refused this client: ...`). Not reachable with 0.11.0 only (it is the first protocol-3 core); a test needs a faked older hello.
* a world with no state, or mode Off: nothing is asked of any client; no refusal line.
* every client with the core is logged on the server, with `Verbose Log` on: `[verbose] hello from a client: core 0.1.3-bc, protocol 3`.

The upgrade, U2 and U3 (the lab's U3 defect): `bc upgrade map <picture> biome=wastes confirm` now prints `... staged in <path> ... and loaded into the running world. No ground changes now: ...`; the dry run `biomeupgrade` must then print `  new biome region: <N> zones, about <km2> km2` with N more than 0 and `  generated zones inside the region: <M>` with M more than 0 where the explored ground reaches the region. `new biome region: 0 zones` is the defect.

## 5. The pole fixes: the probe lines and the numbers

A console command for the probes: **`bc_poles`** (any player, read-only; also in the log). `bc_poles` prints the state; `bc_poles at <x> <z>` prints, at a REAL position (metres from the centre, x east, z north), one line each, all tagged `[poles]`:

```
[poles] pole fixes are ON for this world: switch on, Expand World Size stretch 2, a world is loaded, the world does not use Better Continents
[poles] at x <x>, z <z> (real metres), stretch <S>
[poles] ground (GetBiome): Ashlands <yes|no>, Deep North <yes|no>, heat <f> (the game's rings at real / stretch; not changed by the fixes)
[poles] snow paint (TerrainComp): before Deep North <yes|no> -> after <yes|no>
[poles] calm sea felt (WaterVolume, Fish: DeepNorthWaveFade): before <f> -> after <f>
[poles] calm sea drawn (the water shader): before the game's circle <yes|no> -> after the sea field's Deep North <yes|no>
[poles] red sea drawn (the water shader): before the game's ring <yes|no> -> after the sea field's hot sea <yes|no>
[poles] weather, Ashlands (EnvMan): before <yes|no> (Expand World Size divides twice) -> after <yes|no>
[poles] weather, Deep North (EnvMan): before <yes|no> (the game asks at the camera's height, 0 on the ground) -> after <yes|no>
```

"before" and "after" are worked out from the game's functions and the fix's arithmetic, so the same numbers print with the switch on or off (the first line says which it is). To see the fixes themselves at work with the switch off and on (`pole-off.cfg` / `pole-on.cfg`), probe the live consumers (the `LAB_POLE_METHODS` scenario scans `WorldGenerator` only):

| Consumer | Live probe | Switch OFF | Switch ON |
|:--|:--|:--|:--|
| calm sea felt | `WorldGenerator.DeepNorthWaveFade(x, z)` (static, in the scenario's default list) | stock: 1 from z = +8,200 on the axis | 0 at +16,000, 0.75 at +16,300, 1 from +16,400 (and `field.Waves` once BC's sea field is ready: the same up to the field's own smoothing) |
| `IsAshlands`, `IsDeepnorth`, `GetAshlandsOceanGradient` | unchanged by the fixes (the ground): the same in both runs | identical | identical |
| snow paint | `BetterContinents.PoleFixes.IsDeepnorthAt(float x, float z)` (internal static) | (the same method answers the game's `IsDeepnorth(x, z)` when the fixes are off) | `IsDeepnorth(x / 2, z / 2)` |
| EnvMan, Ashlands | `BetterContinents.PoleFixes.EnvAshlands(float a, float b, int k)`; EnvMan hands it Expand World Size's twice-divided position (a = x / S^2) with k = 2 | the game's `IsAshlands(a, b)` | `IsAshlands(a * S, b * S)` |
| EnvMan, Deep North | `BetterContinents.BetterContinents+DeepNorthWeather.IsDeepnorth(x, y, z)` with y the camera's height | `IsDeepnorth(x, y)` (stock quirk) | `IsDeepnorth(x / S, z / S)` |
| the shader's circles | pictures at the Ashlands / Deep North edges (`bc-shots`) and `bc_water` (state, field ready) | the game's circles at real +-8,000 m | BC's own sea: red from z = -16,000, calm from +16,000 |

Real-metre numbers for New Dawn (EWS `World radius` 20000, `Stretch world` 2; on the axis x = 0, wobble 0), as printed by `bc_poles at`:

| Real position (x, z) | snow paint: Deep North? | calm sea felt (fade) | calm sea drawn (shader circle) | red sea drawn (shader ring) | Ashlands weather | Deep North weather |
|:--|:--|:--|:--|:--|:--|:--|
| (0, +8,300) | yes -> no | 1 -> 0 | yes -> no | no -> no | no -> no | no -> no |
| (0, +12,000) | yes -> no | 1 -> 0 | yes -> no | no -> no | no -> no | no -> no |
| (0, +15,900) | yes -> no | 1 -> 0 | yes -> no | no -> no | no -> no | no -> no |
| (0, +16,100) | yes -> yes | 1 -> 0.25 | yes -> yes | **yes -> no** | no -> no | no -> yes |
| (0, -8,300) | no -> no | 0 -> 0 | no -> no | yes -> no | no -> no | no -> no |
| (0, -16,100) | **yes -> no** | **0.5 -> 0** | **yes -> no** | yes -> yes | no -> **yes** | no -> no |
| (11,500, 0) | yes -> no | 0.879 -> 0 | yes -> no | yes -> no | no -> no | **yes -> no** |
| (18,000, +9,000) | yes -> yes | 1 -> 1 | yes -> yes | yes -> no | no -> no | yes -> yes |

(The game's circles are circles: round (0, +4,000) for the red sea and (0, -4,000) for the calm one, both of radius 12,000 m in real metres before the fix. So before it the red sea was ALSO drawn north of z = +16,000 and the calm sea ALSO south of z = -16,000, where neither belongs; the table's bold cells.)

Notes: (1) the rings wobble by up to 200 real metres (`WorldAngle * 100` at real / 2) and the wobble is odd in x, so the east and west rims differ; the table is on the axis. (2) The felt calm sea on a plain stretched world is `DeepNorthWaveFade` asked at real / stretch on EVERY machine (a dedicated server builds no sea field); BC's sea field only draws the shader's circles, on machines that draw. (3) **Expand World Size's `Fix water color` (ON in New Dawn's config)** sets the water material's normal colours and its `_Ashlands*` colours to the same lerp, chosen by the player's current biome (`features/WaterColor.cs:70-123`), so the shader's blend between them shows no red ring whichever circle it draws: with it ON, New Dawn players see NO red ring before or after this build; they see the water colour change when they enter the Ashlands biome, which now begins at z = -16,000 (the biome never moved). What they do see change is the calm sea (the flat water): at +16,000 instead of +8,000 and not in the far south or on the rims. BC's shader reads the same material (EWS writes colours to the shared material BC swapped the shader on), so there is no second tint and no flicker by construction; BC's `AshlandsWater` colour fallback is off on a world without Better Continents (`AshlandsWater.Active` needs `ShapesWorld`). **Read from code, not seen in a game**: `bc-shots` with `Fix water color` ON and OFF is the check. (4) EnvMan's Deep North flag at |x| > 11.3 km for ANY z (the whole Wastes wedge) is off after the fix: `bc_poles at 17000 0` and `bc_poles at 15400 0` print `weather, Deep North ... -> after no`; where the stretched ring really is (e.g. (17,000, +9,000): D +) it stays yes.

What a player sees change, in real metres: the Deep North's snow paint, calm sea and weather begin at z = +16,000 (they began at +8,000 m, the weather at |x| > 11,314 m anywhere); the Ashlands' weather comes on at z = -16,000 (never before); BC's sea draws the red and calm circles at +-16,000 (the game's shader drew them at +-8,000). The ground (heights and biomes) is not touched: it already was at +-16,000.

## 6. The tests the batch should make of this build

Where a step of `batchBC.sh` is listed, it is the expected answer, and the denominator is what the step counts.

| Step | Setup | PASS means |
|:--|:--|:--|
| `bc-plugins` (census) | BC alone; then BC + the old standalone `BiomeUpgrade.dll` (OLD_BU_DLL, 0.1.3, md5 8801e1db) | BC alone: the core's patches census = 12 methods with owner `wubarrk.biomeupgrade.core`, `GetBiome` one prefix and one postfix of it, no `ReflectionTypeLoadException` in the log. With the old DLL: both orders (`BepInEx` loads by file name; try `aaBiomeUpgrade` and `zzBiomeUpgrade`): the one `remove`/`inert` line of section 4, exactly one owner, `biomeupgrade status` answers |
| plain-world chain (E4, E6, E7 style) | world with no sidecar, the New Dawn fixture; `Built-in Wastes Rule` true | mode Off with no state: 0 of 10,000 points differ from the same fixture with the rule off (upgrade-only mode changes nothing); after `biomeupgrade confirm`, restart: explored ground unchanged, the biome on ungenerated ground |
| planted `Native` control | `dotnet run -c Release -- plant <world folder> native wastes <seed> <world name> [radius]` in `tools/upgrade-tests` writes `BetterContinentsUpgrade` with a Native state (section 7) | mode Native at the start, the wedge on every point the rule says, and the join gate on |
| refusal | a client WITHOUT Better Continents (or with 0.10.9) joins a world with state Native or Upgraded | the server log line of section 4, the client's incompatible-version screen; the same client joins a world with no state |
| join with the core | a client with 0.11.0 | joins; its ground equals the server's at the sampled points (the lab's earlier 59 of 908 wedge points differing without the core: now 0) |
| phases E, U1, U2, U3 (`tools/bc-autotest-eu`) | U1 with `u1-plain.cfg`, U2 and U3 default | U2 FAILS when the dry run says `region: 0 zones` or `generated zones inside the region: 0`; U3 classifies points against the live overlay |
| `bc-poles` | New Dawn fixture (no BC sidecar), `pole-off.cfg` then `pole-on.cfg`, the default `LAB_POLE_LINES` plus the points of section 5 | `DeepNorthWaveFade` at z = 8,300 is 1 with the switch off and 0 with it on; `bc_poles at 0 8300` prints the table above; `[BetterContinents] Pole fixes: Expand World Size stretches this world by 2, ...` is in the log with the switch on and not with it off |
| `bc-shots` | pictures at (0, +-16,000) +- 400 m, switch off then on | off: the game's red/calm circles at +-8,000 m; on: at +-16,000 m; LOOK at every picture |

## 7. Planting a control state

Two ways, both still possible in 0.11.0:

* **A world with no Better Continents files** keeps the state in a hidden starting global key of its `.fwl2` (`biomeupgrade_state <hex>`) plus an advisory mirror file `BiomeUpgrade` in the world's folder (`Upgrade/Game/StateStore.cs`, `DefaultHost.cs`); the codec (`UpgradeState.ToBytes`, magic, CRC) is unchanged from 0.1.3, so the lab's old way of planting still works for a world whose folder holds neither Better Continents' settings nor `BetterContinentsUpgrade` (a world with either is read through the sidecar's state, section 1, instead).
* **Through the sidecar** (any world): `cd ~/WubarrkCODING/BetterContinents10/tools/upgrade-tests && dotnet run -c Release -- plant <world folder> native|off|clear <biome> <seed> <world name> [radius]` writes `BetterContinentsUpgrade` in the folder with the state in section 1 (`Native`: "created with the biome"; the overlay and unknown sections already in it stay). A world with that file is Better Continents' for the core (`BcUpgradeHost.Owns`), so the core reads the state from it whether or not the world has Better Continents settings; `biomeupgrade status` then says `host BetterContinents` and `stored state: UpgradeState{... Native ...}`. The seed must be the world's (`s.Seed != world.m_seed` ignores the state with an error). Run it with the game stopped.

## 8. What nothing here has shown

* No line of this tree has run in a game. The offline suites (`tools/run-tests.sh`) prove the arithmetic, the IL of the transpilers on the game's methods, the patch table and the join rule; not the Harmony application of the `GetBiome` patches (offline Harmony cannot copy a method that calls the engine's noise), not the hello and the refusal over a real `ZRpc`, not the water shader, not Expand World Size 1.46's own code (the double division was read in its 1.45 source and checked on the IL of that version; New Dawn runs 1.46: `[poles]` lines and the `bc-poles` numbers are the check).
* The sea field on a plain New Dawn world (its cost at 20 km, the draw of BC's shader on every New Dawn client) is new there: watch `bc_water` and the frame time.
* The alt-biome sectors of explored zones after an upgrade (the lab's E6) are the core's, unchanged by this fold.

## 9. Better Continents on a world WITHOUT Better Continents (the audit after the lab's New Dawn blocker)

The blocker: with `fc925119` the real New Dawn copy did not load. `WorldSectors.MappingLoadPatch` (a postfix on `ChunkSaveMapping.Load`, applied to EVERY world) read Expand World Size's save grid (704 zones a side), whose chunk numbers pass the game's 64 x 64, as "a save made with Better Continents' wide sectors", could not turn them on because Expand World Size's grid is in use, set `ZNet.m_loadError` and quit the server. **Fixed:** `WorldSectors.cs:281` `MappingLoadedOnWorld` answers only for a world that uses Better Continents (`Settings.EnabledForThisWorld`); a Better Continents world keeps today's refusal (offline: `tools/sector-tests/EwsGrid.cs`, both cases). Every patch that can run while a world loads or saves, and what it does on a world with no Better Continents settings and no sidecar (after this fix):

| Patch (file:line) | On a plain world |
|:--|:--|
| `WorldSectors.cs:515` `ChunkSaveMapping.Load`, `:520` `ZDOMan.LoadChunks` (`LoadedChunks`) | first one gated now; `LoadedChunks` acts only while the wide sectors are on (`Active`), which needs `Settings.EnabledForThisWorld` (`WorldSectors.cs:146`) |
| the ten `WorldSectors` hooks (`SectorToIndex` ... `SmallPosition`) | not applied on a plain world (`Wanted` needs `EnabledForThisWorld`) |
| `BetterContinents.cs:479` `Minimap.GenerateWorldMap` (multi-threaded) and `:564` `TryLoadMinimapTextureData` (re-implemented cache check) | **now the game's own code** on a plain world (gated: `Settings.EnabledForThisWorld`); they replaced the game's on every world before |
| `BetterContinents.BiomeCachePatch.cs:153, 196` alt-biome cache | vanilla (`!ShapesWorld` returns), except it rejects a cache that BC stamped for another world |
| `BetterContinents.AltBiomeControlPatch.cs:172` `GetBiomeSector(int, int)` | **now the game's / Expand World Size's own** on a plain world (gated); it replaced the clamp for any grid other than 2048 |
| `AltBiomeControlPatch.cs` `VerifyBiomeData`, `GenerateBiomePoints`, `GenerateSectors`, `GenerateAltBiomes`, `GetBiomeSector` postfixes | delegate to `AltBiomeControl`, which acts only where `WorldEnabled` / `FallbackActive` / `CutoffRadius` are set for a Better Continents world; unchanged |
| `AltBiomeWorldDataPatch.cs:49, 82, 100` `GetRandomPointByBiome`, `RandomBiomeFromBiomes`, `GetRandomSectorByBiome` | **now vanilla** on a plain world (the first and third replaced vanilla's failure with a fallback on every world) |
| `BetterContinents.WorldPatch.cs:80` `World.SaveWorldFWLData` postfix | writes nothing for a world with Better Continents off ("BC is disabled for this world, skipping save"); only a NEW world made on a machine with a preset selected gets a settings file |
| `BetterContinents.SaveSystemPatch.cs` rename/copy/move/backup | carries `BetterContinents` and `BetterContinentsUpgrade` only when they exist |
| `BetterContinents.ZoneSystemPatch.cs:26, 49, 150, 184` (`Load`, `ClearNonPlacedLocations`, `RegisterLocation`, `CountNrOfLocation`) | all start with `Settings.ShapesWorld` |
| `HeightmapPatch`, `WaterPatch`, `Baked*` (`BakedClient`, `BakedServer`, `BakedZoneHold`, `BakedProtect`, `BakedPaint`, `BakedReconcile`) | toggled by the world's settings or keyed on Better Continents' own ZDO keys and layer: inert without them |
| `ZoneRegenPatch.cs` (`ZNet.SaveWorld` prefix, `PrepareSave` postfix, `Piece.SetCreator`) | act only on a regeneration that `bc regen` started |
| `SeaDraw`/`SeaPatches`/`AshlandsWater` | the sea field and shader: only with the pole fixes on (stretched plain world, a machine that draws); `AshlandsWater` needs `ShapesWorld` |
| `PoleFixes` (`Patcher.cs` two toggles, `EnvManPatch.cs`) | the pole fixes: only with Expand World Size's `Stretch world` other than 1 and the switch on |
| the core (`Upgrade/`) | the 12 patches; `GetBiome` and `Pregenerate` do nothing in mode Off; the join gate asks nothing without a running state; `World.LoadWorld`/`SaveWorldFWLData` carry the state key only when there is a state |
| `WorldCacheShare.SeedFromDisk` (Awake) | reads `.bcworld` files from disk only; nothing for a world |
| `ExportHud`, `DebugUtils`, `ConsoleTools` | commands and a HUD; no world load/save work |

Still on every world, by design: the core's `LifecyclePatches` (`WorldGenerator.Initialize` reads the state) and `SaveKeyPatches`; the log line `world '<name>' already has generated ground and NO BiomeUpgrade state ... (expected: this is how a world that was never upgraded starts)` is Info now, not Error.

## 10. The Valheim 1.0.30 compatibility patcher (added 2026-11-25)

Package layout: `plugins/BetterContinents.dll` AND `patchers/BetterContinents.Compat.dll` (+ its PDB). BepInEx loads the patcher in the preloader, before any plugin, and it edits the game's
`SoftReferenceableAssets.dll` and `assembly_utils.dll` IN MEMORY (no file is written): it adds `SoftReference<T>.get_Name()` (forwards to `get_name`) and `BinarySearchDictionary<K,V>.SetValue(key, value)`
(add or update; false only when the key exists with an equal value), each only when the game's assembly lacks it. Mods built for 1.0.21 that call them (Expand World Data 1.80/1.81, Jotunn 2.30.2,
Upgrade World 1.87, TheWastes 0.0.1, Infinity Hammer, Server devcommands, World Edit Commands) then run on 1.0.30. Switch: `Mod Compatibility For Valheim 1.0.30` in `[07 BetterContinents.Misc]` of
`BetterContinents.cfg`, default true, read as TEXT when the game starts (restart to change).

Log lines, in order (the patcher's are in the preloader part of the BepInEx log, source `BetterContinents.Compat`):
- `Better Continents: SoftReference<T>.Name (renamed `name` in 1.0.30): get_Name added (forwards to get_name)`
- `Better Continents: BinarySearchDictionary<K,V>.SetValue (removed in 1.0.30): SetValue added (add or update; false only when the key exists with an equal value)`
- one line per mod that calls them: `Better Continents: ExpandWorldData 1.81.0.0 (<package folder>) calls the removed members at N call site(s) in M method(s): the shims make them run on Valheim 1.0.30.`
- `... : the game still has it, not needed` on a game that has the member; `... the compatibility switch is off` with the switch off; `the compatibility shims for Valheim 1.0.30 failed (...); nothing was added` on any failure.
- from the plugin, once: `Mod compatibility for Valheim 1.0.30: the preloader patcher reports 'added 2' (its own lines are earlier in this log).` (or `... is not installed ...`).
NOT covered (a mod's author has to rebuild it): any other removed member, e.g. `SmokeRenderer.Instance` (Wubarrk-GraphicsOverdrive). `libs-Tools/MOD-COMPAT-SCAN` lists them for a profile.
