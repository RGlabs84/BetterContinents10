# The rim and the poles: what stock Valheim 1.0.21 does past 10,500 m, and what each tool does about it

Written 2026-11-24 (BC agent). Read-only code check; nothing here was run in a game unless it says so. Conventions:

* `DG/` = `~/WubarrkCODING/libs-Tools/Decompiled_1.0.21/assembly_valheim/` (the 1.0.21 decompile, file:line). Facts read from code and not run are marked **to verify**.
* Coordinates: x east, z north (the game's `wy` is z). "South" = negative z.
* **A correction to the brief's wording.** The Ashlands ring is centred 4,000 m NORTH of the origin and the Deep North ring 4,000 m SOUTH, so that the Ashlands are the
  SOUTH region and the Deep North the NORTH one (`IsAshlands` measures from `(0, z + ashlandsYOffset)` with `ashlandsYOffset = -4000`, i.e. from `(0, +4000)`; `IsDeepnorth`
  measures from `(0, z + 4000)`, i.e. from `(0, -4000)`: `DG/WorldGenerator.cs:751-755, 773-777`). BC's comments at `BetterContinents.WorldSizePatch.cs:389` and `:397` say "centre 4000 m
  south / north", which is the other way round (BetterWorlds' `LayoutPatches.cs:389` and its guide say it right). The arithmetic below is from the code.

## 1. Stock Valheim 1.0.21

### 1.1 The constants

| Name | Value | Where |
|:--|:--|:--|
| `worldSize` | 10000 | `DG/WorldGenerator.cs:172` |
| `waterEdge`, `waterEdgeSqr` | 10500, 110250000 | `:174-176` |
| `ashlandsMinDistance`, `ashlandsYOffset` | 12000, -4000 (`static readonly`, so a mod may overwrite them: EWS does) | `:168-170` |
| `deepNorthMinDistance`, `deepNorthYOffset` | 12000, 4000 (private consts; `IsDeepnorth` and the gap use the literals) | `:164-166` |
| `WorldAngle(x, z)` | `sin(atan2(x, z) * 20)`, so the ring's distance wobbles by +-100 m (x 100) round the circle | `:879-882`, used at `:753, 759, 775` |
| `GetHeightMultiplier()` | 200 | `:1450` |

### 1.2 Past the normal rim (r > 10,000 m; nothing stops the game generating the zones)

| Subject | What stock does | Where |
|:--|:--|:--|
| Base height | from 10,000 m the base height is blended to -0.2 (reached at 10,500 m), and to -2 over the last 10 m (r > 10,490) | `DG/WorldGenerator.cs:917-926` |
| Biome function | There is NO radius test in `GetBiome`. Order of the checks: (1) `waterAlwaysOcean && GetHeight <= oceanLevel` -> Ocean, (2) `IsAshlands` -> AshLands, (3) `baseHeight <= 0.02` -> Ocean, (4) `IsDeepnorth` -> DeepNorth, (5) `baseHeight > 0.4` -> Mountain, then Swamp, Mistlands (6000..10000 m), Plains (3000..8000 m), Black Forest, Meadows. So past the rim the answer is Ocean (the base height is blended to -0.2 over 10,000..10,500 m, so it crosses 0.02 somewhere in that band, depending on the noise: **to verify** where), except that the Ashlands test comes BEFORE the ocean test: the Ashlands label is returned over open sea past the rim, and the Deep North label cannot appear there (the ocean test comes first) | `:792-806` |
| Which ring wins where they overlap | the Ashlands (first). Inside the 10,500 m disc the two rings never overlap (both would need \|x\| > 11,314 m on the x axis); past the rim they can, and the Ashlands win | `:796` before `:804` |
| Heights | for r > 10,500 `GetBiomeHeight` returns `-2 * 200 = -400` m for every biome, before the biome switch, so the world ends in a 430 m drop (sea level is 30) | `:1032-1035` |
| Pole gaps in heights | the height multiplier of every point is `200 * CreateAshlandsGap * CreateDeepNorthGap`; each gap is `smoothstep(clamp01(\|ring distance\| / 400))`, so land is flattened to the sea in a 400 m band either side of each ring's edge (not in the pre-generation heights) | `:1021, 1385-1399` |
| Player at the edge | beyond 10,420 m, swimming or with y < 30: pushed OUTWARD (away from the centre) at up to 10 m/s (`LerpStep(10420, 10500, r) * 10`); beyond 10,420 m with y < -10: killed (`HitType.EdgeOfWorld`, 99,999 damage) | `DG/Player.cs:1722-1742`, called at `:844` |
| Ships | beyond 10,420 m an outward force up to 8 | `DG/Ship.cs:538-548` |
| Water | water surfaces beyond 10,500 m sit 100 m lower | `DG/WaterVolume.cs:179` |
| Wind | from 9,500 m (`10500 - m_edgeOfWorldWidth`, 500) the wind turns to blow outward and grows to full | `DG/EnvMan.cs:71, 1245-1252` |
| Alt-biome grid | 2048 x 2048 points of 12 m, `world = (index - 1024) * 12 + 6`, so it covers +-12,282 m; every point farther than 10,500 m from the centre (`sqrMagnitude > 110250000`) is Ocean at height -1000. AshLands, DeepNorth and Ocean are one world-wide sector each | `DG/AltBiomeWorldData.cs:16-18, 89-93, 99-113`; `libs-Tools/VALHEIM-1.0.15-ALT-BIOME-REGIONS-FACTS.md:30-45` |
| Terrain chunk biomes | in 1.0 the corner biomes of a terrain chunk, and vegetation, spawns, weather, music, come from that grid (`GetBiomeSector`), clamped to [0, 2047]; an unready grid answers Meadows | `DG/WorldGenerator.cs:845-875` |
| Minimap | `GenerateWorldMap` asks `GetBiome`, `GetBiomeHeight` and `GetMaskColor` for `m_textureSize` x `m_textureSize` pixels of `m_pixelSize` m, centred on the origin. The code's defaults are 256 and 64; the prefab's values (2048 x 12 m, +-12,288 m, which matches the grid) are **to verify** | `DG/Minimap.cs:232-234, 1948-1972` |
| Locations | vanilla places locations only within 10,000 m of the centre (`maxRange = 10000`, random zones with `GetZonePos(zone).magnitude < 10000`) | `DG/ZoneSystem.cs:1901, 2155-2166` |
| Vegetation | per zone, only entries whose biome the chunk has (`hmap.HaveBiome`); an Ocean or AshLands chunk has no land vegetation | `DG/ZoneSystem.cs:1383-1391` |
| Pre-generation (lakes, rivers, streams) | searched only within +-10,000 m (and streams from random points within +-10,000 m) | `DG/WorldGenerator.cs:286-290, 401-402` |
| Objects past 16.4 km | the game files objects by zone in 512 x 512 sectors (zones -256..255); `SectorToIndex` answers sector 0 for every zone outside it, so everything past about 16.4 km shares one list (and one save chunk) | `DG/ZoneSystem.cs:2992-3003`; BC's `WorldSectors.cs:12-17` |

### 1.3 The rings

Both are circles of radius 12,000 m, so the stock ring is only partly inside the 10,500 m disc:

* **Ashlands** (south): `IsAshlands(x, z)` is `hypot(x, z - 4000) > 12000 + 100*sin(20*atan2(x, z))`. On the axis (x = 0, where the wobble is 0) it begins at **z = -8,000**.
* **Deep North** (north): `IsDeepnorth(x, z)` is `hypot(x, z + 4000) > 12000 + wobble`; on the axis it begins at **z = +8,000**.
* The ring crosses the circle of radius 10,000 at z = -3,500, x = +-9,367 (Ashlands; mirrored for the Deep North), and the circle of radius 10,500 at z = -2,219, x = +-10,262. So inside
  the world both poles are caps with curved edges that reach round to the east and west rims, not bands at the top and bottom.
* **Ashlands terrain** (`GetAshlandsHeight`, `:1215-1280`) is a different shape from the ring: it is measured from `(0, z + off - off*0.3)` = `(0, z - 2800)`, so its centre line is at
  z = -9,200 on the axis (1,200 m south of the `IsAshlands` edge); land only within 1,000 m of that line (`Math.Abs(value) / 1000`, `:1222`), only where \|x\| < 7,500 (`num4 / 7500`, `:1226`),
  fading to sea from r = 10,150 over 600 m (`:1228-1229`). The constants 1000, 7500, 10150, 600 are literals.
* **Deep North terrain** (`GetDeepNorthHeight`, `:1355-1383`) has no ring constants: it reshapes the base height wherever the biome is DeepNorth.
* **Heat and the sea colour:** `GetAshlandsOceanGradient(x, z) = (hypot(x, z - 4000) - (12000 + wobble)) / 300` (`:757-761`): above 0 inside the Ashlands, ramping over 300 m.
* **The calm sea:** `DeepNorthWaveFade(x, z) = clamp01((hypot(x, z + 4000) - (12000 + wobble)) / 200)` (`:1401-1404`).

### 1.4 Who reads the ring functions

| Consumer | Function | Where |
|:--|:--|:--|
| the biome | `IsAshlands`, `IsDeepnorth` | `DG/WorldGenerator.cs:796, 804` |
| heights and gaps | `CreateAshlandsGap`, `CreateDeepNorthGap` (inside `GetBiomeHeight`), `GetAshlandsHeight` | `:1021, 1385, 1393, 1215` |
| rivers and streams | `RenderRivers`: `IsDeepnorth(river.p0.x, river.p0.y)` (Vector2, so y is z) | `:545` |
| weather and lighting | `EnvMan`: `IsAshlands(position.x, position.z)` and `IsDeepnorth(position.x, position.y)` where **y is the camera's HEIGHT** (a stock quirk: the Deep North flag is true only above about 8,000 m of height or beyond \|x\| 11,300), in `UpdateEnvironment` and `GetBiome`; where a flag is set and the ground is under 20 m, the AshLands/DeepNorth world sector is used | `DG/EnvMan.cs:604-605, 692-705, 106` |
| lava and heat | `Character.UpdateLava` (`IsAshlands`), swimmer heat and ship hull damage (`GetAshlandsOceanGradient`) | `DG/Character.cs:960, 1172`; `DG/Ship.cs:457` |
| the sea | wave height from `DeepNorthWaveFade` in `WaterVolume.GetWaterSurface`/`Fish`; the water shader's Ashlands colour mask and calm ring are computed in the shader from the world position (the game feeds it nothing: BC's `AshlandsWater.cs:11-15`); minimap heat mask `GetAshlandsOceanGradient` | `DG/WaterVolume.cs:175`; `DG/Fish.cs:231, 393`; `DG/Minimap.cs:2058` |
| snow painting | `TerrainComp`: `IsDeepnorth(worldPos.x, worldPos.z)` makes a Cultivate paint change snow | `DG/TerrainComp.cs:576, 663-727` |
| the alt-biome grid | one global sector each for AshLands, DeepNorth, Ocean | `DG/AltBiomeWorldData.cs:151-155` |

## 2. What each tool does about the rings on a bigger world

### 2.1 Better Continents (0.11.0)

* **A biome map or heat/cold map decides first** where it has pixels (`GetBiomePrefix`, `IsAshlands`/`IsDeepnorth` prefixes: `BetterContinents.WorldGeneratorPatch.cs` and `Patcher.cs:287-348`); the rings
  below are what a `None` pixel, or a world with no map, falls back to.
* **The layout** (`BetterContinents.WorldSizePatch.cs`, group `Layout`, `:157-195`): for a world made since 0.10 (settings version 12) whose World Size is not 10,000, while Expand World Size is not
  installed, the ring constants are multiplied by `Ratio = World Size / 10000`: `AshlandsTranspiler` (`:391-396`) replaces the loads of `ashlandsYOffset` (-4000) and `ashlandsMinDistance` (12000)
  in `IsAshlands`, `GetAshlandsOceanGradient`, `GetAshlandsHeight` and `CreateAshlandsGap`; `IsDeepnorthTranspiler` (`:398-399`) and `DeepNorthTranspiler` (`:402-403`) replace 4000 and 12000 in `IsDeepnorth` and
  `CreateDeepNorthGap`. The gap's own 400 m, the 300 m heat ramp, the 200 m wave fade, the +-100 m wobble and the literals inside `GetAshlandsHeight` (1000, 7500, 600) are NOT scaled. The biome
  bands, the alt-biome grid, the minimap (`ScaleMinimap`, `:451-461`), the locations' distances and the lake/stream search are scaled with it.
* **The world size** (group `WorldSize`/`EdgeChecks`, `:121-141`): every world whose World Size/Edge Size is not 10000/500, version 11 included: the ship's push, the kill zone, the water edge, the wind,
  `GetBiomeHeight`'s -400 m limit and `GetBaseHeight`'s edge (`:287-297`) follow World Size + Edge Size. `GetAshlandsHeight`'s 10150 becomes `TotalRadius` (`:301-302`). A version 11 world with a
  bigger World Size therefore gets a bigger rim but **vanilla's ring geometry** (12,000 m from (0, +-4,000)).
* **Switches:** the settings `Ashlands Gap` and `Deep North Gap` (`SettingsSchema.cs:148-149` and the next entry; **the default is OFF**, "usually custom maps don't need this"): off removes the gap (`Patcher.cs:317-323`, `WorldGeneratorPatch.cs:37`), so a Better Continents world made with the defaults has NO flat-sea gap at either pole, where stock and Expand World Size (default on) have one.
* **Deep North weather:** EnvMan's call is rewritten to ask at (x, z) only on a world with a biome map or high terrain; otherwise it keeps the stock (x, height) call (`BetterContinents.EnvManPatch.cs:28-37`,
  `Patcher.cs:53-58`).
* **The sea:** BC's own sea (`SeaPatches.cs`, `SeaDraw`) is a candidate on any world with a biome map, a heat map, a laid-out size or Expand World Size (`SeaPatches.cs:42-43`); then the waves boats and
  fish feel, and the waves and red tint BC draws, follow the world's own rings (field built from the layout's `IsDeepnorth`/`IsAshlands`). The game's shader cannot be moved: with Own Water off, the calm sea
  and red tint the game draws sit on the stock ring (`AshlandsWater.cs:25-37`, fallback colours per zone).
  `DeepNorthWaveFade` itself is not scaled by the layout (`WorldSizePatch.cs:172-175`).

### 2.2 Expand World Size (read from `libs-Tools/1.0/thirdparty/expand-world-size-2026-10-26/src`, version 1.45; New Dawn runs 1.46, **to verify against its DLL**)

EWS does not scale the ring constants for a bigger world: it divides the coordinates it feeds the game's functions by `Stretch world` and replaces the radius constants by `radius / stretch`.

* `StrechedWorldRadius = World radius / Stretch world` (`config/Configuration.cs:13`). `Stretch.UpdateAshlandsLimits` sets the static fields to `1.2 * StrechedWorldRadius` and `-0.4 * StrechedWorldRadius`
  (`features/Stretch.cs:15-23`); `IsDeepnorth`, `CreateAshlandsGap` and `CreateDeepNorthGap` are transpiled to the same fractions only when `StrechedWorldRadius != 10000`
  (`config/Patcher.cs:118-124`; `Stretch.cs:133-155`).
* With stretch S the divisions are: `GetBiome` and `GetBiomeHeight` prefixes (`Stretch.cs:72-87`), `GetAshlandsOceanGradient(Vector3)` (`config/Patcher.cs:75`), `Minimap.GetMaskColor` (`:76`),
  and transpilers on `Character.UpdateLava`, `EnvMan.GetBiome` and `EnvMan.UpdateEnvironment` (`:82-84`; `Stretch.cs:25-62`). So a real position p is judged as p / S against the vanilla ring.
* The edge: `GetBiomeHeight`'s 10500 and `GetBaseHeight`'s edge become the stretched total (`config/Patcher.cs:99, 113`, `features/WorldSize.cs:116-145`); `GetAshlandsHeight`'s 10150 becomes `(total + 150) / stretch`
  (`WorldSize.cs:122`); the ship, kill zone and water edge use the total (`Patcher.cs:137-139`); the wind (`:141`).
* Pole options (section `2. Poles`): `Restrict Ashlands position` with `Ashlands width restriction` 7500 and `length restriction` 1000 (the literals of `GetAshlandsHeight`, `features/Poles.cs:7-20`), `Ashlands gap`,
  `Deep North gap` (`config/Configuration.cs:92-97`). These are in stretched space too, so a stretch of 2 makes them 15,000 and 2,000 real metres.
* **Not covered by EWS (by reading; to verify in game):** `TerrainComp`'s `IsDeepnorth(worldPos.x, worldPos.z)` (`DG/TerrainComp.cs:576`) and `DeepNorthWaveFade` in `WaterVolume`/`Fish` are given real
  coordinates, so with stretch 2 the snow-paint test and the calm sea follow the STOCK ring (z > 8,000 real) while the Deep North biome begins at z = 16,000 real. The EnvMan transpiler
  (`Stretch.cs:42-61`) searches back from `IsDeepnorth` for the nearest `Vector3.z` load, which is `IsAshlands`'s argument, so it appears to divide that one a second time and leave `IsDeepnorth`'s height argument as the
  stock quirk has it. EWS also asks Expand World Data's `ExpandWorldData.WorldInfo` by its pre-1.79 name (`compatibility/EWD.cs:28`), which does not exist from EWD 1.79 (`ewd-tests` mode `bridgeews`).

### 2.3 Expand World Data (1.79 source; New Dawn 1.80, **to verify**)

* With `World data` ON, its yaml decides the biome (`features/Patcher.cs:21-22`). Its default rows put `ashlands` first (`centerY 0.4, minDistance 1.2, maxDistance 1.6`, `boiling: true`), then `ocean` (`maxAltitude -26`),
  then `deepnorth` (`centerY -0.4, minDistance 1.2`), in fractions of `WorldInfo.Radius` (`world/WorldManager.cs:28-48`; `world/WorldData.cs:71, 93-98`): the same circles as the game's, at the world's radius. The sector rule
  is `mag > min` from the centre `(centerX, centerY)` (`features/Biomes.cs:205-250`), with the first row that fits winning, so the pole rows before a biome row keep their ground (The Wastes' yaml repeats them: `DesertWastes/WorldConfig/expand_world_wastes.yaml`).
* It replaces `IsAshlands` by its `boiling` test and `GetAshlandsOceanGradient` by it (`features/BiomeHeat.cs:95-104`, `features/Biomes.cs:140-148`). It does NOT touch `IsDeepnorth`, `DeepNorthWaveFade` or the gap constants,
  so the Deep North's weather/snow/waves keep the stock ring while the biome follows the yaml. `Ashlands/Deep North gap` switches are in its config (`features/Patcher.cs:18-19`).
* `WorldInfo.Radius` is set by `WorldInfo.Set`, called by Expand World Size under the pre-1.79 type name (see 2.2) and by Better Continents under both names. On New Dawn `World data` is OFF (DESIGN.md section 8), so none of this runs there.

### 2.4 BetterWorlds (BetterOceans, BetterWorlds `docs/agent-skill/betterworlds/reference/oceans-weather.md:143-235`, `modules/BetterWorlds.Director/Core/WorldGeometry/LayoutPatches.cs`)

* The Director scales the same ring constants by `Ratio = WorldRadius / 10000` for a "scaled" layout (1 with Expand World Size, or "vanilla" layout), `LayoutPatches.cs:389-395`; the wobble, the 400 m gaps, the 300 m heat ramp, the calm-sea fade and the
  `GetAshlandsHeight` literals are not scaled, as in BC (`oceans-weather.md:189-190`).
* **Polar removal** (`RemoveAshlands` / `RemoveDeepNorth` in a per-world `oceans_worldgen.json`): the poles become open ocean: heights pushed down toward -28, labels AshLands/DeepNorth become Ocean, gap ramps left alone. Decided when the world is
  created and frozen with it; an existing world keeps its poles; no file is written for a Better Continents world.
* The ring distances the guide quotes are the code's: Ashlands edge at z below -8,000 x Ratio near x = 0, Deep North above +8,000 x Ratio.

### 2.5 The upgrade core (folded into Better Continents in 0.11.0; its source is `Upgrade/`, the standalone repository is `~/WubarrkCODING/BiomeUpgrade`)

* The relabel never overrides a vanilla answer of AshLands or DeepNorth (`BiomeUpgrade/src/Game/RelabelPatches.cs:39`, alt-grid `AltGridPatches.cs:82`), so the Wastes wedge stops at a pole's edge.
* It reads real coordinates in its First prefix and real/2 in its Last postfix under stretch 2 (`BiomeUpgrade/docs/FACTS-coordinates.md`, measured 6 of 6 points in the lab); `Api.CoordinateScale` converts.
* BC's overlay (0.11.0) does the same on a BC world: its `GetBiome` postfix leaves Ocean, AshLands and DeepNorth alone (`BetterContinents.WorldGeneratorPatch.cs:401-420`).

## 3. Where the rings are: a vanilla 10 km world and New Dawn

Inputs. Vanilla: radius R = 10,000 m, total 10,500, no stretch. New Dawn (`valheim-testbed/cart-probe/server-config/expand_world_size.cfg`): EWS `World radius` 20,000, edge 500 (total 20,500), `Stretch world` 2,
`Stretch biomes` 0.5, gaps on, no Better Continents, EWD `World data` off. Then `StrechedWorldRadius = 20000 / 2 = 10000`, so `radiusChanged` is false (`config/Patcher.cs:47, 120`), the ring constants stay at
12,000 / 4,000 in STRETCHED space, and a real point p is tested as p / 2. The real ring is therefore the vanilla ring x 2: centres (0, +-8,000), radius 24,000. (A Better Continents 20 km world with the layout and no EWS has
the same geometry: `Ratio = 2`, `Scaled(12000) = 24000`, `Scaled(-4000) = -8000`. With EWS installed BC leaves the layout to EWS.)

| Quantity | Vanilla (R = 10,000) | New Dawn (R = 20,000, stretch 2) | Arithmetic |
|:--|:--|:--|:--|
| Ashlands begin on the axis x = 0 | z = -8,000 | z = -16,000 | `-(12000 - 4000) * S` |
| Deep North begin on the axis | z = +8,000 | z = +16,000 | same, mirrored |
| as a share of the radius | 0.80 R | 0.80 R | 8000 / 10000 |
| Ring meets the world radius (stock: 10,000) | (+-9,367, -3,500) | (+-18,735, -7,000) | `z = (Rs^2 - (12000^2 - 4000^2)) / 8000 = (1e8 - 1.28e8) / 8000 = -3500`, `x = sqrt(Rs^2 - z^2) = 9367`, x S |
| Ring crosses the x axis | at \|x\| = 11,314 (outside the world) | at 22,627 (outside) | `sqrt(12000^2 - 4000^2)` |
| Pole gap (flat sea band) | +-400 m about each edge | +-800 m real (400 stretched) | `CreateAshlandsGap` 400, EWS leaves it |
| Ashlands LAND (terrain) | \|x\| < 7,500, band 1,000 m, centre line z = -9,200 | \|x\| < 15,000, band 2,000 m, centre line z = -18,400 (via stretch) | `GetAshlandsHeight` literals, `DG/WorldGenerator.cs:1220-1228` |
| Edge of the world (kill 10,420, total) | 10,420 / 10,500 | 20,420 / 20,500 | EWS replaces them with the total and total - 80 (`features/WorldSize.cs:40-46`, applied by `config/Patcher.cs:136-138` only when the total changed) |
| Past the rim | height -400 m | height -400 m | `-2 * 200`, `GetBiomeHeight` |
| The Wastes wedge (Wastes yaml: 0.77 R..R, +-30 deg about the x axis, 60 deg wide) | r 7,700..10,000 | r 15,400..20,000 | `0.77 * R` |
| Wedge corners at r = R, 30 deg (x, z) | (+-8,660, -+5,000) | (+-17,320, -+10,000) | `R cos 30, R sin 30` |
| Is that corner in a pole? | Ashlands (south) / Deep North (north), by +490 m | the same, by 490 m stretched = 980 m real | `hypot(8660, -5000 - 4000) - 12000 = 12,490 - 12,000` |
| Where the ring crosses the wedge's 30 deg edge | r = 9,500 | r = 19,000 | the ring distance is +10 m at r = 9,500, 30 deg |
| Where the ring crosses the wedge's outer arc | 20.5 deg off the axis | 20.5 deg off the axis | solved numerically (self-similar, so the same angle) |
| Share of the wedge's arc that is polar | the outer 9.5 deg of each 30 deg half | the same | 30 - 20.5 |
| Wedge inner corners, r = 0.77 R, 30 deg | ring distance -1,700 m (not polar) | -1,700 m stretched | `hypot(6668, -3850 - 4000) - 12000` |

So on both worlds the wedge sits on the east and west rims, clear of the poles over most of its width and depth, with its four outer corners (the last 5 % of its depth, the outer 9.5 degrees of each half) inside the Ashlands or
the Deep North. The pole answer is kept there (the wedge rule and the overlay skip AshLands/DeepNorth), so the Wastes' polar edge is the pole's ring, not a straight cut. All of the above ignores the +-100 m wobble.
New Dawn's players never went past 15.4 km (DESIGN.md section 8), so every pole position above (16,000 m) and the whole wedge (from 15,400 m) lie beyond explored ground.

## 4. "The fixes": every ring patch, and whether it applies

(a) a Better Continents world, (b) a plain Expand World Size world like New Dawn (no BC), (c) with the upgrade core (part of Better Continents since 0.11.0). "BC world" below means a version-12 world with a World Size other than 10,000 and no Expand World Size, unless said.

| # | Patch (file:line) | What it does | (a) BC world | (b) New Dawn | (c) with the upgrade core |
|:--|:--|:--|:--|:--|:--|
| 1 | `WorldSizePatch.cs:176-182, 391-396` ring layout (IsAshlands, OceanGradient, AshlandsHeight, AshlandsGap) | ring x Ratio | YES on a layout (version 12) world; NO on version 11 (vanilla ring in a bigger rim) and NO when EWS is installed | NOT BC. EWS does the same by stretching coordinates (2.2); ring x 2 exists | unchanged; relabel skips AshLands |
| 2 | `:183-186, 398-403` Deep North ring and gap | ring x Ratio | as 1 | EWS: stretch of coordinates (2.2) | unchanged |
| 3 | `:301-325` `GetAshlandsHeight`: 10150 and (0.11.0) 1000 / 7500 | version 12 and older: 10150 -> total radius, as published; version 13: 10150 -> radius + 150, 1000 and 7500 x layout Ratio | YES, on any non-vanilla size (incl. version 11), by the world's version | EWS: `(total+150)/stretch` | unchanged |
| 4 | `:121-141` edge checks (ship, kill, water, wind, -400 m, base-height edge) | edge at World Size + Edge Size | YES, any non-vanilla size | EWS patches ship, kill, water (`Patcher.cs:137-141`) | unchanged |
| 5 | `Patcher.cs:317-323` gap off switches | no gaps (default: gaps OFF) | YES (setting, default off) | EWS config `Ashlands gap`/`Deep North gap` (default on) | n/a |
| 6 | `Patcher.cs:327-348` heat/cold map and biome-map fallbacks for `IsAshlands`, `IsDeepnorth`, `DeepNorthWaveFade`, `GetAshlandsOceanGradient` (`WorldGeneratorPatch.cs:436-512`) | poles follow the maps | YES, where the world has the map | NO: there are no maps | n/a |
| 7 | `EnvManPatch.cs:28-37`, `Patcher.cs:53-58` Deep North weather at (x, z) | fixes the stock (x, height) call | only with a biome map or high terrain; otherwise the stock quirk stays (the weather then comes from the world sector, `DG/EnvMan.cs:692-705`) | **YES since 0.11.0 (pole fixes)**: EWS's transpiler divides IsAshlands' arguments twice and leaves IsDeepnorth at the camera's height (checked on the game's IL, section 4.2); Better Continents' EnvMan pass runs after it and makes both calls right | n/a |
| 8 | `SeaPatches.cs`, `SeaDraw`, `AshlandsWater.cs` | waves boats feel, BC's drawn sea and red tint on the world's own rings | YES for candidates (`SeaPatches.cs:42-43`); the game's own shader (Own Water off) keeps the stock ring and calm sea | NO. EWS only re-colours the water by the player's biome (`features/WaterColor.cs`); the shader's rings and `DeepNorthWaveFade` stay at the stock real positions | **YES since 0.11.0 (pole fixes)**: BC's own sea becomes a candidate on a plain stretched world, its field built from the stretched rings; until the field is ready `DeepNorthWaveFade` is asked at real / stretch | n/a |
| 8b | `PoleFixes.cs`: `TerrainComp.PaintCleared`'s `IsDeepnorth(x, z)` (snow paint) and `WorldGenerator.DeepNorthWaveFade` | ask the stretched ring | NO (a BC world has its own rings) | **YES since 0.11.0** (4.2) | n/a |
| 9 | `ZoneRegen`, `GuardBiomeKeys` (0.11.0) | not ring patches; the dictionary guard matters for the polar sectors too | YES | NO | YES |
| 10 | BC overlay postfix `WorldGeneratorPatch.cs:401-420` | new biome, skips sea and poles | YES | n/a (core's relabel instead) | YES |
| 11 | MIGRATE-1.0.md Deep North table (`PatchDeepNorthGap`, `PatchIsDeepnorth`, `PatchDeepNorthWaveFade`) | the same items as 5 and 6, as named in 0.8 | as 5 and 6 | NO | n/a |

BetterWorlds' equivalent scaling is `LayoutPatches.cs:389-395`, and its polar removal does not apply to a BC world or an existing world.

### 4.1 Findings, and what 0.11.0 did about them

**Status (0.11.0, built and tested offline):** F1, F2, F3 and F4 are fixed, F1/F2 only for a world made since 0.11.0 (settings version 13, `Serialize.cs` `RingsVersion`, `RingFixes`, tested with `>=`); every older world keeps its terrain bit for bit. F4 (the poles on a plain stretched world) is fixed by the pole fixes, section 4.2, behind a switch that is on by default. The text of F1 and F2 below is the finding as written; the fix follows each.

* **F1. The `GetAshlandsHeight` shaping literals are not scaled by BC's (or BW's) layout.** `AshlandsTranspiler` (`WorldSizePatch.cs:391-396`) scales only the two static fields. On a layout world with
  World Size 20,000 the Ashlands land is still limited to \|x\| < 7,500 m and a 1,000 m band round its centre line (`DG/WorldGenerator.cs:1222, 1226`), where Expand World Size at stretch 2 gives 15,000 and 2,000 and a
  stock world gives 75 % of the width. So BC's Ashlands LAND is proportionally narrower than the ring it sits on, the further the world is from 10 km. BC/BW document it as a choice (`oceans-weather.md:189-190`; the
  comment at `WorldSizePatch.cs:172-175`). **Fixed (0.11.0, version 13 worlds):** `WorldSizePatch.cs` `GetAshlandsHeightTranspiler` replaces the loads of 1000 and 7500 by 1000 x Ratio and 7500 x Ratio (Ratio = the layout's World Size / 10000; 1 when the world is not laid out, so nothing changes with Expand World Size installed). The 600 m ramp width is NOT scaled (see F2). Originally proposed: transpile `GetAshlandsHeight` to `Replace(1000d, Scaled(1000d))`, `Replace(7500d, Scaled(7500d))` (as EWS's `Poles.cs:12-19` does
  with its config values); because it changes the terrain of ungenerated zones of existing version-12 worlds it needs a settings-version gate like the other 0.10 layout fixes.
* **F2. `GetAshlandsHeight`'s 10150 becomes `TotalRadius`, not `TotalRadius - 350`** (`WorldSizePatch.cs:301-302`). Stock's 10150 is 350 m inside the 10,500 m total, so the Ashlands' land ramps to sea
  over the last 350 m before the rim; BC's version starts the ramp AT the rim, where `GetBiomeHeight` already forces -400 m (`:1032`), so the Ashlands coast meets the rim without the stock ramp. EWS uses `(total + 150) / stretch`. Three different
  offsets; which is intended is **to verify**. **Fixed (0.11.0, version 13 worlds):** 10150 becomes `WorldRadius + 150` (not `TotalRadius - 350`: the stock value is 150 m past the world's radius, the same as total - 350 only at Edge Size 500; BC's own base-height drop-off starts at `WorldRadius`, `WorldSizePatch.cs` `GetBaseHeightTranspiler`). Arithmetic. 10 km world (stock, not patched): ramp from 10,150 over 600 m, so at the 10,500 m total the factor `num5 = 1 - 350/600 = 0.417`, smoothstep 0.38: the Ashlands' land is down to 38 % of its weight (the rest is blended toward the sea) when `GetBiomeHeight` drops it. 20 km world: the old code started the ramp at 20,500, so at the total `num5 = 1` and there was no ramp at all (a cliff); with `WorldRadius + 150` the ramp starts at 20,150 and is the same 0.417 at 20,500, as stock. Expand World Size at stretch 2 uses `(20500 + 150) / 2 = 10325` stretched = 20,650 real: 150 past the total, also no visible ramp, and at a vanilla size `(10500 + 150)` = 10,650 where the game has 10,150 (it only equals the stock when Edge Size is 0). The ramp's 150 and 600 m are shore features and are not scaled (scaling 600 by 2 would give a 1,200 m ramp of which the first 350 m show: `num5` 0.71 at the total instead of 0.42, a different coast). Older worlds keep `TotalRadius` exactly.
* **F3. Comments at `WorldSizePatch.cs:389` and `:397` had the centres on the wrong sides** (see the top of this file). Fixed in 0.11.0: documentation only.
* **F4. Plain EWS (New Dawn): the snow paint, the calm sea, the water shader's circles and EnvMan's weather do not follow the stretched ring** (2.2: `TerrainComp.cs:576`, `WaterVolume.cs:175`, `Fish.cs:231, 393`, the shader, `EnvMan.cs:604-605, 692-693`).
  **Fixed in 0.11.0 by the pole fixes (4.2).**
* No defect was found in the ring arithmetic of BC's transpilers: the constants replaced (4000d, 12000d in `IsDeepnorth`; 4000f, 12000d in `CreateDeepNorthGap`; the two static fields) are the ones in the decompile (`:773-777`, `:1393-1399`, `:751-761, 1215-1228, 1385-1391`).

### 4.2 The pole fixes (0.11.0)

On a world that Expand World Size stretches (Stretch world S other than 1) and that does not use Better Continents, with the setting `Fix Poles On Stretched Worlds` on (the default; `[13 BetterContinents.BiomeUpgrade]`). Source: `PoleFixes.cs`, `PoleCommands.cs`, `SeaPatches.cs` (the candidate and the field's input), `BetterContinents.EnvManPatch.cs`, `Patcher.cs` (two toggles). The ground is not touched: `GetBiome`, `GetBiomeHeight` and the heights are as Expand World Size leaves them.

| Consumer | Before (New Dawn, S = 2, real metres, on the axis x = 0) | After | How |
|:--|:--|:--|:--|
| snow paint, `TerrainComp.PaintCleared` (`IsDeepnorth(worldPos.x, worldPos.z)`) | Deep North from z = +8,000 | from z = +16,000 | its one call becomes `PoleFixes.IsDeepnorthAt`: `IsDeepnorth(x / S, z / S)` |
| calm sea felt by boats, swimmers, fish (`DeepNorthWaveFade`, read by `WaterVolume.GetWaterSurface`, `Fish`) | fade 1 (calm) from z = +8,200 | 0 at z = +16,000, 0.75 at 16,300, 1 from 16,400 (the fade's 200 m are stretched metres) | a prefix divides the coordinates while BC's sea field is not answering; once it is, the field answers |
| calm sea drawn (the water shader's calm circle) | the game's circle at real metres, z = +8,000 | the sea field's Deep North, z = +16,000 | BC's own sea is a candidate for the world (`SeaPatches.Candidate`), its field built from `IsDeepnorth(x / S, z / S)` |
| red sea drawn (the shader's hot circle) | the game's ring at real metres, z = -8,000 (and, it being a circle round (0, +4,000), also north of z = +16,000) | the field's hot sea, z = -16,000 and nowhere in the north | the same field, from `GetAshlandsOceanGradient(x / S, z / S) > 0` |
| Ashlands weather (`EnvMan.UpdateEnvironment`, `GetBiome`: `IsAshlands(x, z)`) | never: Expand World Size divides both arguments twice, so the game is asked z / 4 (the Ashlands would begin at z = -32,000, past the world's edge) | from z = -16,000 | `PoleFixes.EnvAshlands(a, b, k)`: the arguments times S^(k-1), k counted in the IL |
| Deep North weather (`IsDeepnorth(position.x, position.y)`, y = the camera's HEIGHT) | on the ground: Deep North wherever \|x\| > 11,314 m (the stock quirk, harmless at 10,500 m), and from z = +8,000 only at a camera height of 8,000 m | from z = +16,000 | `DeepNorthWeather.IsDeepnorth(x, y, z)` asks `IsDeepnorth(x / S, z / S)` |

**Expand World Size's double division** (the "to verify" of 2.2): its `Stretch.StretchIsAshlandsDeepNorthTranspiler` (1.45, `features/Stretch.cs:42-61`) finds the nearest `Vector3.z` before the `IsDeepnorth` call, which is `IsAshlands`'s argument, and the nearest `Vector3.x` before that, so it divides `IsAshlands`'s two arguments a second time and none of `IsDeepnorth`'s. `tools/upgrade-tests` runs a line-for-line copy of it (the shipped DLL's IL has the same two forward matches, four backward ones and eight insertions) on the game's `EnvMan.UpdateEnvironment` and `EnvMan.GetBiome`: 4 divisions in front of `IsAshlands` (2 each of x and z), 0 in front of `IsDeepnorth`. EWS 1.46 (New Dawn) is not in the libs; Better Continents counts the divisions in the IL it is given, so it follows what the DLL does.

`bc_poles` (any player) prints the state, and `bc_poles at <x> <z>` the answer of each consumer at a real position, before and after, one `[poles]` line each: the lab's probe lines.

## 5. How to verify headless (for the lab)

Call the game's functions on the server/client generator (no rendering needed): `WorldGenerator.IsAshlands`, `IsDeepnorth` (static, arguments in the game's coordinate space: DIVIDE real metres by the EWS stretch S for the
stock-ring test), `WorldGenerator.instance.GetBiome(x, z)` and `GetHeight(x, z)` (real metres; EWS divides internally). Points at x = 0 have wobble 0. Expected answers (ring distance in stretched metres; `GetBiome` for Ashlands is
unconditional, for Deep North it is DeepNorth only where the base height is above 0.02, else Ocean):

| Real point (vanilla R=10k) | Real point (New Dawn / BC 20 km layout) | Ring distance | Expect |
|:--|:--|:--|:--|
| (0, -7,900) | (0, -15,800) | Ashlands -100 | not `IsAshlands` |
| (0, -8,100) | (0, -16,200) | Ashlands +100 | `IsAshlands` true, `GetBiome` = AshLands |
| (0, +7,900) / (0, +8,100) | (0, +15,800) / (0, +16,200) | Deep North -100 / +100 | `IsDeepnorth` false / true |
| (-9,000, 0), (9,000, 0) | (-18,000, 0), (18,000, 0) | -2,151 for both | neither pole; wastes wedge, when a rule exists (r = 0.9 R) |
| (8,659, -4,800) | (17,317, -9,599) | Ashlands +410 | AshLands (wedge corner is polar), never wastes |
| (8,659, +4,800) | (17,317, +9,599) | Deep North +281 | DeepNorth if land, else Ocean; never wastes |
| (8,983, -2,407) | (17,966, -4,814) | Ashlands -880 | wastes where the wedge rule or overlay says so (inside the wedge, 15 deg off the axis, r = 0.93 R) |
| (7,700 + 50, 0) | (15,400 + 100, 0) | wedge inner edge | wastes at 0.77 R + margin, not at 0.77 R - margin |
| (0, -(R + 100) ...): any point at r > total | any point at r > 20,500 | | `GetHeight` = -400 (both; New Dawn's total is 20,500) |

Also check, on a BC layout world: the log line `The world is laid out to its size (...) ... Ashlands, Deep North, lakes and rivers are x2` (`WorldSizePatch.cs:203-208`) and `bc info`'s version 12; on a version 11 world
with World Size 20,000 expect the VANILLA ring (the first two rows with 7,900/8,100 as in the left column) inside a 20 km rim. For F1: height along a line of constant ring distance at x = 0, then at x = 9,000 on a 20 km BC layout
world (expect the Ashlands land to vanish near \|x\| = 7,500 and to continue to 15,000 on New Dawn).
New Dawn needs the server's world copy; the lab's fixture `fixtures/ND` already has `ews-LabND` settings.
