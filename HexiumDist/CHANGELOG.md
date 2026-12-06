- v0.11.2
  - Added: snow and ash where the world has them. New setting `Pole Shader Regions` (`[13 BetterContinents.BiomeUpgrade]`, on by default, and only doing anything with `Pole Shader Swap (experimental)` on, which stays off by default). On a Better Continents world whose Deep North or Ashlands come from its maps (a biome map, or a cold map or a heat map with a scale above 0), the looks that the game's shaders draw by two fixed circles no longer follow any circle. Trees, rocks and build pieces get the Deep North's look (snow at any height) where the world's own Deep North is, the Ashlands' look (no height snow on trees, the wear on build pieces) where its Ashlands are, and neither anywhere else. The ground keeps its biome's own look everywhere: land that lay outside the game's snow circle was drawn as bare brown earth with frosted plants on it, whatever its biome, and is now drawn as what it is. A Deep North painted as an island gets its snow on what stands there; a forest far north of the game's circle that is not Deep North loses the false frost.
    - How: patched copies of the shaders are made once, in the background, from the game's own files on the player's machine: one of each of the four (Custom/Vegetation, StaticRock, Piece, Heightmap) with both rings nowhere, given to every material as the swap always did, and for the three that objects draw with one with the Deep North's ring everywhere and one with the Ashlands' ring everywhere (radius numbers -9999 and 99999 in place of 12000 and 11987.5; cache files ending `_pole1nn`, `_pole1an`, `_pole1na`). Each object (looked for twice a second) then gets the copy of the place it stands in, asked of the world's own `IsDeepnorth` and `IsAshlands` (the cold map or the biome map; the heat map or the biome map), as a clone of its material per look that all objects using it share. The edge of a look is soft and wanders: the region is blurred over about 60 m round the object and compared with a smooth noise, so the snow line strays up to about 40 m to either side of the painted border in tongues and bays instead of following a line of map pixels, the same on every machine and at every load. No patch of the game is added for it.
    - Limits: an object keeps the look of the place where it appeared; a new object can show the plain look for up to half a second; baked pieces and anything another mod draws itself keep the plain look; the water shader is not touched (such a world's sea is Better Continents' own). The ground takes no region's look on purpose: a zone of ground is 64 m square with one material, and a look given by the zone drew squares along every border (seen in the game, and dropped). The one-time patch makes three sets of copies. Each player sets both switches on their own machine. `Pole Shader Regions` off: the swap moves the rings to the world's size, as below.
    - `bc_poles` says whether the world's looks go by region, and `bc_poles at <x> <z>` which look a place gets; `bc_poleshader` counts the objects, renderers, clones and zones.
    - Seen in a game (Direct3D 11, a new 24,000 m world with a painted biome map and a heat map, unattended): the three sets load side by side; 10 of 10 places get the look of their region; the Ashlands and the Deep North run their own weather; four dry-land borders show no squares; switching off and leaving the world give every material its own shader back. Direct3D 12 and Vulkan, a shorter unattended run each on the same world: the three sets load, 3 of 3 places get the look of their region, a Deep North border shows no squares, and leaving the world gives every material its own shader back (no weather and no switching off in those two runs).
  - Added: `Pole Shader Swap (experimental)` (off by default, `[13 BetterContinents.BiomeUpgrade]`) now also works on a world that Better Continents lays out to its own World Size (any `World Size` other than 10000 on a world made since 0.10, without Expand World Size). The game's shaders draw the Deep North's snow look on trees, rocks, build pieces and the ground at a circle compiled into them in real metres (12,000 m round a point 4,000 m south of the centre), whatever the world's size; Better Continents already moved such a world's own Ashlands and Deep North rings to `World Size / 10000` times the game's, so on a world of 24,000 m the shaders' circle covered most of the land with the snow look (and farmland was not drawn as soil) while the biomes, the weather and the snow paint were right. With the switch on, the patched copies are made for that same scale (World Size 24000: centre 9,600 m south, radius 28,800 m, so the snow look begins at z = +19,200 m on the axis), and the Ashlands' ring in the same shaders moves with it. Before 0.11.2 the swap only engaged on a stretched world without Better Continents.
  - Not changed on such a world: the pole fixes stay off (`bc_poles` says so); its weather, snow paint and sea follow the world's own rules as before, and the copy of the water shader is never used there (its sea is Better Continents' own). Loading or unloading the copies makes no patch again.
  - Limits of the ring: a ring stays a ring, which is why a world with maps goes by region (above). With `Pole Shader Regions` off, a Deep North that a biome map paints somewhere else (an island, or land south of the scaled ring) gets no snow look from the shaders, and land of another biome north of the scaled ring does. The switch is read on each player's machine: a server cannot turn it on for its players, and a dedicated server makes nothing. On Vulkan the ring's 100 m wobble is not scaled outside the water shader, as in 0.11.0.
  - Fixed: the locations of a world laid out to its own World Size, with Expand World Data installed and its `Location data` switch off (Expand World Data's default). Better Continents left every location's distance window (`m_minDistance`, `m_maxDistance`) to Expand World Data whenever it was installed, but Expand World Data only gives the windows at the world's size when its `Location data` is on; with it off they stayed in metres of a 10,000 m world, so on a world of 24,000 m every boss and every far location (The Wastes' own, 7,700 to 10,000 m) was looked for inside 10,000 m, and a location whose biome lies further out was not placed at all. Better Continents now reads that switch: off, it scales the windows by World Size / 10000 as it does without Expand World Data; on, it leaves them to Expand World Data as before; unreadable, as before with a warning. The log's `The world is laid out to its size` line says which. An existing world's placed locations do not move; this decides where a new world's locations, and a later `bc genloc`, are looked for.
  - Fixed (build): the untracked `share/` folder (copies of the pole sources packed for other modders) was compiled into the plugin, which defined every member twice; it is excluded.
  - Fixed: the one-time patch is given the scale as the number that was meant (2.4, not the float 2.4000000953), so the OpenGL text literals keep their width at a scale that is not a power of two.
  - Added: `bc_poles` prints a `shader rings` line (the scale, where it comes from, where the snow look begins, and whether the swap is on); `bc_poleshader` prints the ring scale wanted.
  - The ring scale without maps and the location windows were checked offline only; the looks by region were seen in a game on Direct3D 11, Direct3D 12 and Vulkan (above). Not seen: a world with Expand World Data in the game, and two players on one server.
- v0.11.1
  - Fixed: with `Pole Shader Swap (experimental)` on, the patched copies of the game's shaders were named `Custom/Piece (pole x2)`, `Custom/Vegetation (pole x2)` and so on, and every mod that recognises the game's materials by their shader's name stopped seeing them. Runic's stations kept the vanilla donor look instead of their own models, Graphics Overdrive's ray tracing drew tree shadows as solid blobs (leaves traced as solid cards), and Better Continents' own baked shadow proxies found no piece material. The copies now keep the game's own names, exactly; Better Continents tells them apart by their identity, never by name.
  - Changed: the pole shader cache has a new file name (`<bundle>-<content hash>-n-p<platforms>_pole<S>`). 0.11.0's files (the renamed copies) are never used: the copies are made again once, in the background, the first time a stretched world is loaded, and 0.11.0's files are then deleted.
  - Fixed: on leaving a stretched world, every material that still holds a copy goes back to the game's own shader, not only the ones the swap changed itself (a mod's clone of a swapped material, or a material made with `Shader.Find` while the swap was on).
- v0.11.0
  - Includes a small preloader patch (`patchers/BetterContinents.Compat.dll`, next to `plugins/BetterContinents.dll`: install the whole package) that lets mods built for Valheim 1.0.21 that use `SoftReference.Name` or `BinarySearchDictionary.SetValue` (e.g. Expand World Data 1.80/1.81, Jotunn 2.30.2, Upgrade World 1.87) run on 1.0.30. Expand World Data 1.82.0 no longer needs it; Jotunn 2.30.2 still does (3 call sites), and so does The Wastes 0.0.1 by MonkeyMagicMan (8). It touches no world. It gives the game's assemblies those two removed members back, in memory only (no game file is written) and only where they are missing, so a game or mod that no longer needs them is left alone. Setting `Mod Compatibility For Valheim 1.0.30` in `[07 BetterContinents.Misc]` (on by default, read as text when the game starts). One log line per member added and per mod that uses them; any failure adds nothing.
  - Built for Valheim 1.0.30 (network version 42; the build of 2026-11-25); Valheim 1.0.21 is not supported by this version. The game moved two things this version had to follow: a zone location's name (`SoftReference<T>.Name` is `name` now) and the ZDO data store (`ZDOExtraData.GetData` hands out `FastIterableKeyValues`, read by count and index). Baked pieces: the game's save now ROUNDS a rotation to the nearest half degree (it cut it before), and Better Continents' prediction of what a saved piece holds follows (so a baked piece is still recognised after a save and a load). The world, player and item save versions did not change, so the 0.10.8 cache fix and every world you have load as before. Every patch and transpiler that targets the world generator, the heightmap, the water or the weather checked out unchanged against 1.0.30.
  - The upgrade core is part of Better Continents. A world you already play can get a new biome without changing the ground you have explored, with nothing else to install (the standalone BiomeUpgrade mod, 0.1.x, is folded in: one DLL, no second package, no dependency to get wrong):
    - Added: the core's source is compiled into `BetterContinents.dll` (`Upgrade/Core`, `Upgrade/Game`; namespaces `BiomeUpgrade.Core` and `BiomeUpgrade.Game` and the public type names are kept, so a mod finds `BiomeUpgrade.Game.Api` by name). It is not a plugin: no GUID of its own, so no `[BepInDependency]` either way and no soft-dependency cycle. It starts from Better Continents' `Awake` with one Harmony instance (`wubarrk.biomeupgrade.core`) and applies its 12 patches by hand; none of its classes carries `[HarmonyPatch]`, so Better Continents' own `PatchAll()` cannot apply them a second time (checked: 0 of 83 types do, 12 patch classes with 12 different targets, `GetBiome` carrying the core's one prefix and one postfix, the one `Pregenerate` patch is the core's).
    - Changed: its three settings moved into Better Continents' config, section `[13 BetterContinents.BiomeUpgrade]`: `Verbose Log`, `Built-in Wastes Rule` and `Fit Location Windows To The World Radius` (defaults as before). The server's `Built-in Wastes Rule` still travels with the state, so clients follow it.
    - Changed: a stale standalone `BiomeUpgrade.dll` in the plugins folder is handled: if it loaded first, Better Continents takes its patches off (its Harmony id only) and says so once, naming the file to delete; if Better Continents loaded first, the standalone stays inert on its own guard. Better Continents is the one owner either way.
    - Added: `bc upgrade plan|confirm a|b|locations|status` on a world that does not use Better Continents is the core's own `biomeupgrade`, forwarded unchanged: the dry run changes nothing, `confirm a|b` backs the world up, saves the snapshot of the explored ground and asks for a restart, and `locations` places the biome's own locations in zones that are not generated yet.
  - Upgrade-only mode (a world with no Better Continents settings and no sidecar, such as a vanilla or New Dawn world):
    - Added: the core serves such a world through its own store (a hidden starting key in the world's save file), and Better Continents changes nothing else in it: a world with no upgrade state answers "legacy" at every point (checked at 1,681 points). A world is Better Continents' for the core only when it has Better Continents' settings or the upgrade sidecar.
  - Join gate:
    - Added: a server whose world has a running upgrade state (mode Native or Upgraded) refuses a joining client that does not carry the core: the client shows the game's own "incompatible version" screen (nothing else can be sent to a game without the core), and the server's log names the player and says why. A client whose core has a lower protocol is told in words. Every client with the core says hello (`BiomeUpgrade_Hello`, protocol 3) before its own join message; a server whose world has no upgrade, or is Off, asks nothing of anyone, and Better Continents' own join asks the gate before it sends the world's settings.
  - Fixed (the lab's phase U3): `bc upgrade map ... confirm` wrote the overlay into the sidecar but did not load it into the running world, so the core's dry run (`biomeupgrade`) planned against a region of 0 zones, the pin protected nothing, and after the restart 103 of 1,614 explored points changed. The overlay now goes live the moment it is staged (and out when it is cleared), with the core's mode still Off: its gate is shut then, so no ground changes until `biomeupgrade confirm` and a restart, and open only for the planning preview. Checked offline: with the overlay only on disk the plan sees 0 zones; live, it sees the region, the pin protects 3,111 of 3,111 explored zones inside it, and after the upgrade 0 of 2,601 explored zones change while the biome appears on 765 of 969 unexplored ones.
  - Poles on a stretched world (Expand World Size's `Stretch world` other than 1, no Better Continents in the world: New Dawn). Setting `Fix Poles On Stretched Worlds` in `[13 BetterContinents.BiomeUpgrade]`, on by default. The ground is not touched; what changes is what asks where the poles are. With a stretch of 2 the poles are at z = -16,000 m (Ashlands) and +16,000 m (Deep North) on the axis, and these asked the game's circles at real metres (8,000 m):
    - Fixed: the snow paint of the Deep North (`TerrainComp.PaintCleared`): from z = +16,000 m, not +8,000 m.
    - Fixed: the calm sea that boats, swimmers and fish feel (`WorldGenerator.DeepNorthWaveFade`, read by `WaterVolume.GetWaterSurface` and `Fish`): calm from z = +16,000 m (0 at 16,000, 1 from 16,400), not from +8,200 m.
    - Fixed: the water shader's calm and red circles (it draws the game's two circles at real metres, round (0, -4,000) and (0, +4,000) with a radius of 12,000 m): Better Continents' own sea becomes the sea of such a world, drawn from the stretched rings, so the calm sea begins at +16,000 m and the red sea at -16,000 m. Before, the red sea was also drawn north of z = +16,000 m and the calm sea south of -16,000 m, where neither belongs. Own Water off draws the game's own shader and its circles as before.
    - Changed: the felt calm sea of such a world is the same function asked at real / stretch on every machine, a dedicated server included (which builds no sea field); Better Continents' sea field only draws the shader's circles. Expand World Size's `Fix water color` (on in New Dawn) already gives the water one colour whichever circle it draws, so with it on the red ring is not seen either way.
    - Fixed: EnvMan's Ashlands weather never came on (Expand World Size's weather patch divides the position by the stretch twice, so the game was asked z / 4); it comes on from z = -16,000 m. EnvMan's Deep North weather asked the game at the camera's HEIGHT (a quirk of the game that is harmless inside 10,500 m), so on a world this size it was Deep North wherever |x| was more than 11,314 m, at any z; it asks at z now: from +16,000 m.
    - Added (experimental, off by default): `Pole Shader Swap (experimental)` in the same section. The game's own shaders for trees, rocks, build pieces, terrain and sea (Custom/Vegetation, StaticRock, Piece, Heightmap, Water) have the poles' rings compiled in as numbers in real metres, so the snow caps on trees and rocks and the sea's calm and red circles stay at the unstretched poles however the world is stretched. With the switch on, Better Continents makes patched COPIES of those shaders itself: the first time a stretched world is loaded it reads the game's own bundles on the player's machine (Direct3D, OpenGL and Vulkan versions alike), scales every ring number by the stretch, and keeps the result in `BepInEx/cache/BetterContinents/poleshaders` (made once on a background thread, in a few seconds on a current machine; the cache is keyed by the bundle's content hash and the stretch, so a game update or another stretch makes a new one; any problem is logged once and the game's own shaders stay). Nothing of Iron Gate's is shipped, and points the game's materials at them while such a world is loaded (`Material.shader`: no per-object cost); the originals are put back on leaving it, and any problem keeps the game's own shaders and says so once. A dedicated server (no graphics device) skips it and says so once; it touches only a stretched world without Better Continents. Checked offline on the game's real Linux bundles (GLCore text and Vulkan) and the Windows depot copy (Direct3D: every container checksum valid): every byte that differs is a counted ring literal, and the guards refuse a tampered copy. Not yet proven in a game on every graphics API; the Vulkan wobble (±100 m) of four of the five shaders stays unscaled until the SMOL-V stream is decoded; Windows (Direct3D) is not covered yet.
    - Added: `bc_poles` (any player) prints the state, and `bc_poles at <x> <z>` the answer of each of these at a real position, before and after (`[poles]` lines).
  - Jotunn: with Jotunn installed, a player refused for not having Better Continents now sees it named in Jotunn's version panel. Better Continents adds itself to Jotunn's list by reflection only (a client always, as needed on clients and not on the server; a server only while its world has a running upgrade state, the join gate's own condition), so nobody is refused for Better Continents where nobody was before, and a Better Continents client on a server without it is not refused. Checked against the real Jotunn 2.30.2.
  - The upgrade core's notices (this world has no upgrade state, the stored state does not match, ...) are written to the log only; they are no longer shown in the middle of every player's screen. An admin or the host also gets the text once in the console (F5).
  - Biome API for mods that add a biome through Expand World Data (`BetterContinents.BiomeApi`, public and static; on a world that does not use Better Continents every question is answered "no, 0 m"):
    - Added: `RegisterBiome(name, colour)`, `CoversBiome(x, z)` and `EdgeDistance(x, z)` (also by biome name or `Heightmap.Biome`). `EdgeDistance` reads a distance field made once when the world loads, from the painted biome map (and an upgraded world's overlay): a grid of at most 2048 cells across the maps (about 10 m a cell on a vanilla-sized world), the exact Euclidean distance, blended smoothly between cells, within a cell of the true distance; no allocation per call, no Unity API, safe on the terrain's builder threads.
    - Added: Better Continents registers the biome name `wastes` (the biome of The Wastes by MonkeyMagicMan, added through Expand World Data) in the minimap colour `D99940`. A biome map whose legend does not list a registered biome reads pixels of exactly that colour as the biome; a legend entry for the biome or for the colour always wins, and a colour one step away reads as it always did.
    - Added: a sample map for a modded biome, `samples/wastes/biomemap.png` and `biomemap.txt` (1024 px, two painted wedges of 60 degrees each, from 0.77 of the world radius, in the colour `D99940`), made by `tools/sample-wastes/make_sample.py`.
    - Changed: a world export writes a registered biome in its registered colour in `biomemap.txt`.
  - The painted overlay (a world that uses Better Continents):
    - Added: `bc upgrade map <picture> [biome=<name>] [confirm]` stages the region where a biome is to appear in a world that already exists (an overlay of runs per row in a file of its own in the world's folder, `BetterContinentsUpgrade`, beside the settings: versioned and checksummed, read with `>=`, unknown sections kept, the previous copy kept as `.old`; the world's settings are not touched and an older Better Continents never opens the file); `bc upgrade clear [confirm]`, `bc upgrade` (status), `bc upgrade help`. A dry run by default; a client and a Steam Cloud world are refused with the reason.
    - Added: the overlay applies after the world's own biome (`GetBiome`'s postfix), only where the core says the ground is not explored, only to land (the sea, the Ashlands and the Deep North stay), and not while `WorldGenerator.Pregenerate` or the alt-biome grid's sampling runs on that thread, so the streams and rivers it draws are the ones the world had. The server sends the overlay to each joining player before their game builds the world (`BetterContinentsBiomeOverlay`).
    - Added: the host's backup copies the world's folder (and a pre-1.0 world's flat files) to `BiomeUpgradeBackups/<world>_<label>_<time>` in the save data, counted and compared, and throws when anything is missing.
    - Changed: the sidecar goes where the settings go when a world is renamed, copied, moved or restored.
  - Expand World Data:
    - Changed: the bridge's log line names the types it resolved (`WorldInfo = ExpandWorldData.Compatibility.WorldInfo, BiomeManager = ExpandWorldData.Biome.BiomeManager` on 1.79). Support for Expand World Data 1.79 and 1.80 is NOT new here: 0.10.7 already found both classes under their old and new names and applied the compatibility. What 0.11.0 adds is the type names in that line and a warning of its own when the BiomeManager class is not found at all (0.10.7 warned only that two of its methods were missing).
    - Checked offline: the real DLLs of Expand World Data 1.73, 1.79, 1.80.0, 1.81 and 1.82.0 (1.82.0 needs no compatibility patch), and assemblies made to look like each layout (flat, namespaced, moved again, ambiguous, absent). Expand World Size 1.45 and 1.46 still look `ExpandWorldData.WorldInfo` up by its pre-1.79 name (read from their IL): with Expand World Data 1.79 or later they find nothing and never pass their size on; Better Continents, which finds both names, does on a world that uses it.
  - Guards:
    - Fixed: a biome of the world's grid that the game's alt-biome dictionary lacks (an Expand World Data biome registered after the dictionary was made) no longer stops the world's load with a KeyNotFoundException: an empty entry is added with a warning that names the biome, and as a last net a missing-key error from the sector builder is told in full and the world loads without alt biomes. A biome the game cannot index is read as None in the grid, with a warning, instead of throwing.
    - Changed: `bc regen` says that a biome change re-terrains explored land before it starts, when it names an Expand World Data biome or the world holds an overlay; its protections are unchanged.
  - Ring fixes (docs/RIM-AND-POLES.md, F1 to F3). A world made since 0.11.0 is settings version 13 (the same keyed format as 12, read as 12 by older readers); every older world keeps its terrain bit for bit:
    - Fixed: on a world laid out to its World Size, the Ashlands' terrain follows the layout as the ring does: the width of its land (7500 m in the game) and the belt round its ring (1000 m) are multiplied by World Size / 10000 (`GetAshlandsHeight`). Before, they stayed at 7500 m and 1000 m, so on a 20 km world the Ashlands' land was half as wide in proportion as the game's.
    - Fixed: the Ashlands' coast ramps from the world's radius + 150 m, as the game's does (its 10150 m on a 10 km world), where an older world ramps from the edge's total radius (20500 m on a 20 km world, which loses the ramp the game has before the rim).
    - Fixed: the code comments that put the Ashlands' ring centre south and the Deep North's north had it the other way round (the Ashlands' centre is 4000 m north of the origin, so the Ashlands are the south).
  - Release: this is the first source of Better Continents with the 0.10.8 fix below (the minimap and alt-biome caches reused on a world saved by Valheim 1.0.21), which git did not hold, together with everything above. Published: 0.10.8 on Hexium (2 Nov), 0.10.9 on Thunderstore (13 Nov, store page only). Website link: https://ravenirongames.com/. Requires BepInExPack 5.4.2360.
  - Fixed (the lab, on the real New Dawn copy): a world that does not use Better Continents, saved with Expand World Size's save grid (704 zones a side), was refused ("saved with wide sectors ... not loaded") and the server quit: the wide-sector check of the save's chunk list now looks only at worlds that use Better Continents. For the same reason a world without Better Continents is now drawn and loaded by the game's own code where Better Continents had replaced it: the minimap's generation and cache check, the alt-biome grid's lookup, and two alt-biome fallbacks. "world ... already has generated ground and NO BiomeUpgrade state" is an info line, not an error.
  - Fixed (review): a state first written by the core's own store (a new world started before Better Continents' files were in its folder) is read from the .fwl2 key when the sidecar has none, and the two must agree; the hello table of the join gate no longer keeps a client's connection after it leaves; the sidecar is replaced in one step (the main file is never absent) and a finished `.new` is read if the main file is missing; the pole fixes follow Expand World Size's stretch when a client gets it after joining; no sea field is built on a dedicated server; the core's biome lookup never binds off the main thread; every `GetTypes()` of the bridge reads the types that did load; the overlay is asked in real metres on a stretched world.
  - Intended, not a defect: a world rebuilt from a Better Continents export is made as settings version 12 (the export's own), so it keeps the pre-0.11.0 Ashlands terrain; the export's maps carry the ground.
  - Docs: `docs/RIM-AND-POLES.md` (new): what stock Valheim 1.0.21 does past the 10,500 m rim, the Ashlands and Deep North rings with their constants and consumers, what Better Continents, Expand World Size, Expand World Data and the upgrade core do about them on a bigger world, the numbers for a 10 km world and New Dawn, the reasoning of the ring fixes and the pole fixes (4.2). The Ashlands gap and Deep North gap settings default to off, as before. `docs/LAB-BRIEF-0.11.0.md`: the names and numbers an in-game test needs.
  - Tested on Valheim 1.0.30 on Linux: Expand World Data 1.82.0 and Upgrade World 1.88; and a dedicated server on BepInEx 5.4.2360 that loaded `patchers/BetterContinents.Compat.dll` in the real preloader (0 `MissingMethodException`; it added both members and listed Jotunn 2.30.2 at 3 call sites and The Wastes 0.0.1 by MonkeyMagicMan at 8), with a client joining it in 49 s. The patch is also checked offline against Expand World Data 1.80 and 1.81 and Upgrade World 1.87. **Windows is not verified yet:** a Windows tester's run is still to come, so nothing here claims Better Continents, its patcher or the shader swap work there.
  - Tests: `tools/upgrade-tests` (the fold, the join gate's rule, upgrade-only mode, the live overlay, the pole fixes against the game's IL and Expand World Size 1.45's transpiler), `tools/core-tests` (the core's own 151 checks, on this tree's copy), `tools/ewd-tests` (modes `bridge180`, `bridgesynth`, `bridgeews`, `wastes`), `tools/zone-tests`; the in-game phases E and U (`tools/bc-autotest-eu`) are the lab's. Nothing in this entry is claimed to work in a game that was not run in one.

- v0.10.9
  - Store page only: the README was rewritten to the new layout and is now the same on every store, and the website link now goes to https://ravenirongames.com/.
  - No change to the mod: `BetterContinents.dll` is the same file as in 0.10.8.

- v0.10.8
  - Rebuilt and checked against Valheim 1.0.21 (network version 41, world version 42).
  - Fixed: the minimap cache and the alt-biome data cache were never reused for a world saved by Valheim 1.0.21, because Better Continents compared the world's save version with the previous one. Both are reused again for a world saved by the current game version, as in the vanilla game, so the map and the biome grid are no longer rebuilt on every load. A world last saved by an older game version rebuilds them once, then reuses them.
  - Website link moved to https://www.rossgilsonlabs.dev.
  - Requires BepInExPack 5.4.2360.

- v0.10.7
  - Per-Biome Procedural Height Noise (Selective Mountain Jaggedness):
    - When `Heightmap Override All = true`, lowlands, plains, meadows, towns, docks, and canals remain 100% faithful to the PNG heightmap (zero noise).
    - Mountain and Deep North biomes dynamically blend Valheim's natural alpine fractal ridges, couloirs/micro-gullies (10m and 2.5m frequencies), and slope tilt at runtime, controlled by `Mountain Noise` (`bc g mn <scale>`, default `1`).
    - Mistlands biomes blend stepped terrace crags and fractal noise, controlled by `Mistlands Noise` (`bc g msn <scale>`, default `1`).
    - Smooth altitude attenuation prevents procedural noise from affecting sea level or coastal lowlands.
  - Location Exclusion Mask (`no_spawns_mask.png` / `nospawns.png`):
    - Added image map support for designating protected zones (towns, historical centers, canal corridors) where random location candidate placement (crypts, dungeons, camps, bosses) is suppressed.
    - Unlike binary `Skip Default Locations`, the exclusion mask rejects placement candidates without consuming the world location placement counter, allowing the game to naturally distribute locations across eligible territory elsewhere.
    - Explicit location pins placed via `locationmap.png` remain unblocked.
    - Configured via `Location Exclusion File` in `[06 BetterContinents.Maps]` or by dropping `no_spawns_mask.png` into the world folder.
  - Detailed Bake Meshes (High-Precision 32-bit Float Positions & Normals):
    - Switched default proxy merge geometry format to full 32-bit float positions and normals (`VertexLayout.Plain`) in `BakedProxyMerge`.
    - Maximizes edge sharpness, vertex precision, and lighting fidelity across dense settlements and baked town structures while maintaining background GPU batching. Optional compact half-precision format remains available via `BC_SHADOW_PROXY_FORMAT=compact`.
  - Deep North Cold Map (`coldmap.png` / `Coldmap File`, `Coldmap Scale`):
    - Added image map support for Deep North cold regions driving cold weather, freezing effects, snow-vs-cultivate terrain painting, and calm waters wherever pixels are above black.
    - Decoupled from vanilla's hardcoded North circle (`WorldGenerator.IsDeepnorth`), falling back to custom Deep North biome areas when no cold map is present.
    - Configured via `Coldmap File` in `[06 BetterContinents.Maps]` or `coldmap.png` in the world directory; scale multiplier set via `Coldmap Scale` (`bc cold sc <scale>`, default `10`).
  - Deep North Calm Sea & Wave Fade Decoupling (`Deep North Water`):
    - Decoupled `WorldGenerator.DeepNorthWaveFade` from vanilla's hardcoded north coordinates `(0, 4000), dist >= 12000m`, dynamically aligning calm seas with custom Deep North territory and the cold map.
    - Controlled via `Deep North Water` (`[01 BetterContinents.Global]`, console `bc g dnw <on|off>`, default `true`).
  - Ashlands Water Decoupling Toggle (`Ashlands Water`):
    - Added configurable toggle `Ashlands Water` (`[01 BetterContinents.Global]`, console `bc g aw <on|off>`, default `true`) to control whether Ashlands hot sea water coloring follows Better Continents' custom heat maps and Ashlands biomes rather than vanilla's hardcoded southern boundary.
  - Export for BetterWorlds (the export folder now holds what BetterWorlds needs to rebuild the same world):
    - Changed: `bc_export` now writes `coldmap.png`, the Deep North's cold map (16-bit grey, `Coldmap Scale` 10), so a world made from the export keeps the Deep North's weather, snow and calm sea. A world whose own cold map is in use gets that map copied byte for byte, with its own `Coldmap Scale`. `nocold` leaves it out; the export window has a Cold switch.
    - Changed: the location exclusion mask of a world (`no_spawns_mask.png`) is now exported, in `sources/` and at the top of the folder, so a rebuilt world keeps it.
    - Changed: `export.cfg` pins `Mountain Noise` and `Mistlands Noise` to 0 (the heights hold the noise already, so a rebuilt world no longer adds it a second time) and writes the world's `Ashlands Water` and `Deep North Water`. `High Terrain` is written when the rebuilt world would not get the loaded world's state from Auto at the export's Heightmap Amount.
    - Changed: `heatmap.png` is exact for the game's own Ashlands test: it is above black exactly where the world is Ashlands (the old gradient line differed from it by up to about 100 m at the border).
    - Added: `world.json` (World Radius, Edge Size, Layout) and the manifest's `settingsVersion`, so BetterWorlds reads a folder's size and layout instead of guessing them. The manifest also gains `exportRevision` (2), `worldSize`, `edgeSize`, `layout`, `wideSectors`, `highTerrain`, `cold`, `fileBytes` and `locations.pinGrid`. The format is still `bc-export/1`: every key is new, none changed.
    - Added: a note in `README.txt` and the manifest when a map file is over 256 MiB (BetterWorlds takes at most that per file).
  - Editor pack for Gaea and other terrain editors:
    - Added: an optional editor pack (`bc_export ... editor`): the ground as a 32-bit float TIFF (and `.r32`) plus masks (water, slope, forest density, biomes, protected locations), `editor.json`, `README-editor.txt` and a `probe.tif` orientation test, and `bc_import edited` to bring the edited height back as a normal export folder (`<export>-edited`). Options: `editoronly`, `eformat=`, `eunit=`, `eamount=`, `esize=`, `emasks=`, `eprotectpad=`, `eprotectfeather=`. An export without `editor` is unchanged.
    - Added: an Editor pack block in the export window's Export tab and an Editor return section in its Import tab.
    - Tested with Better Continents' own loaders; not yet tried with a real Gaea round trip (its row order, pixel registration and TIFF compression are unconfirmed).
  - Upgrade World:
    - Added: the setting `Upgrade World Radius` (`[07 BetterContinents.Misc]`, Off by default) raises Upgrade World's `World radius` to cover a big world; it is never lowered.
    - Changed: `locations_restore` keeps the location map's pins and the start position; the log says once when `upgrade ashlands` or `upgrade deepnorth` is given on a world with its own biome map or size (they choose zones by distance, not by biome).
    - Fixed: a location map pin that is already in the registry is no longer reported as not placed when the pins are put in a second time.
    - Checked offline against Upgrade World's DLL (names, config, the `locations_restore` merge); not yet run in a game.
  - `bc regen` takes words: `dry` (count what would be reset), `biome=`, `min=`, `max=` (`radius=`), `pos=`, `zone=` and `chance=`. Plain `bc regen` is unchanged.
  - Added: `bc genloc pins` puts only the location map's pins and the start position back into the registry and generates nothing, for a registry that something else emptied (Upgrade World's `locations_restore`, for example).
  - Fixed: Expand World Data 1.79 and later work with Better Continents again (the world's size, its biome names, lava and terrain). Better Continents now finds Expand World Data's types wherever its releases put them, and the log says which parts it reached.
  - Fixed: Expand World Size 1.44 and later and Wide Sectors no longer both change the game's save grid. While Expand World Size's grid is the wider one, Wide Sectors stays out of the way, and a save made with wide sectors is refused with a message instead of being read with the wrong layout.
  - Updated AI doc to v0.10.7
- v0.10.6
  - HarmonyX and assembly reflection fix: resolves `System.Reflection.ReflectionTypeLoadException`
    (`Could not load type of field 'System.Text.EncodingTable:s_codePageToItemCache' due to missing
    'System.ValueTuple, Version=4.0.5.0'`) on player spawn. Under Unity Mono on Linux, `System.ValueTuple`
    is built into mscorlib rather than provided as a separate assembly; the dependency from
    `System.Text.Encoding.CodePages 10.0.3` referenced the external assembly, causing type loading to fail
    and breaking assembly scans by mods such as Infinity Hammer. Downgraded `System.Text.Encoding.CodePages`
    to 8.0.0 (LTS), removing the tuple-based encoding cache and eliminating the external assembly reference.
- v0.10.5
  - Waves out to the edge of a big world. The game draws its calm Deep North sea and its red Ashlands sea
    from two circles of a 10 km world, written into its water shader, so on a bigger world the sea
    past those circles was calm and the far sea looked flat. In a world that Better Continents shapes and
    whose sea is not the game's (a big world, or one with its own Deep North or Ashlands), the sea is now
    drawn by Better Continents' own water: waves and white crests out to the world's edge, calm only in
    the world's own Deep North, and the Ashlands' red only where the world's own hot sea is. It looks like
    the game's water (the same colours, glare and foam), and it needs no new world data: an existing world
    gets it the moment it loads, and nothing is made again.
  - Boats, swimmers and anything that floats feel the waves that are drawn, on every machine and on a dedicated server
    (drawn and felt waves agree to within 4 mm in the tests). Waves are real geometry in the zones that are
    loaded; the far plane beyond them, about 130 m out, is flat with the game's ripple texture, as in the
    game. A storm gives a real swell with whitecaps where the game's far sea stays flat.
  - Two new settings in [11 BetterContinents.Water], each player's own and applied at once: Own Water
    (off: the game's water, with the colours of 0.10.3) and Soft Far Sea (the far sea takes the depth
    of the sea under it, so the near and far water meet without light and dark strips seen from high up).
    If a graphics device cannot run the water, or another mod has replaced the game's water shader, that
    player sees the game's water and the world is unchanged for everyone else. `bc_water` says whether
    Better Continents' own sea is on and why; with Debug Mode, `bc water force on|off` and `bc water probe`
    compare it with the game's water.
  - `bc genloc` runs the game's location generation again with a report: what it found, what changed,
    and the new location icons sent to the players. When a run that threw left the game's own `genloc`
    stuck (it does nothing while its slot is taken), `bc genloc` frees it first. Locations that are
    placed stay. It runs on the machine that runs the world and needs `devcommands`, as the other `bc`
    commands do (Debug Mode turns it on). `bc genloc alt` passes to the game's alt-biome branch.
  - Lakes above the sea (experimental). Valheim has one water level, so every lake in the mountains is a dry hollow.
    A world can now carry a list of lakes, each with its own water height: Better Continents puts the
    game's own water in them, so you swim, sail and see them on the minimap and the large map,
    and boats feel the lake's waves. Each lake fills its basin up to its level; lakes are built as you
    come near and dropped behind you, a few milliseconds a frame. Lakes are written to follow the
    world's rules (no waves in the calm Deep North, red and hot where the world's hot sea is; this is
    how the code works and has not been seen in a game yet), and Better Continents' own water is
    drawn on them when it is on. This is Tarn, the mod by Raven Iron (Wubarrk and
    NomadicWar), brought into Better Continents by Wubarrk.
  - The lake list is `lakes.txt` in the maps folder (one lake a line: name; x; z; level; the box the lake
    may fill; depth; Tarn's own format, so a map maker's file works as it is; `tarn-lakes.txt` is read
    too). It is saved with the world, sent to every player, carried by export and import and `.bcworld`
    files, and a dedicated server builds no water of its own. In game, `bc_lake here` fills the hollow you
    stand in up to just under its spill point, `bc_lake at <x> <z>` does it anywhere, `bc_lake list`,
    `info`, `remove`, `depth` (how deep lakes look; one value for the world, sized so that boats and
    swimmers feel the waves they see), `load`, `import`, `export` and `regen`. The words that replace or
    remove data (`load`, `import`, `remove all`, `regen`, and writing over a file) need `confirm` and
    keep a backup of what they replace; on a server the words that change lakes need an admin.
  - Clearing (experimental). A map maker's `clearmask.bin` (a bitmask over the ground, Tarn's `.clear` file) keeps trees,
    rocks, bushes and pickable debris off marked ground, such as roads and lake beds; only what would
    have stood on a marked spot is left out, everything else is placed as before. It acts on zones that
    are generated after it exists, so make a new world or regenerate those zones. `bc_lake mask at`,
    `load` and `export` look at it and change it.
  - Everything that comes from Tarn (lakes, clearing, the `bc_lake` commands and the import of Tarn's
    files) is experimental for now: it works in the tests and on test worlds, but details may still
    change, so try it on a copy of a world first.
  - A world from Tarn: Better Continents reads Tarn's own files (`BepInEx/config/Tarn/<world>.txt` and
    `.clear`) once, when the world has no lakes or mask yet, and keeps them in the world; Tarn's folder is
    never written to. If the Tarn mod itself is also installed, Better Continents' lakes and clearing step
    aside and say so, and nothing is lost.
  - New settings in [12 BetterContinents.Lakes]: Lake Depth Scale (a world setting), Lake Build Range,
    Lake Build Budget, Lake Sound and Lakes On Map (each player's own, applied at once).
  - A world with lakes or a clearing mask needs 0.10.5 or later: an older Better Continents opens it as
    a world without Better Continents (vanilla terrain). The settings stay in the world's files.
  - New guide: Water and lakes, the easy guide (BetterContinents-Water-Guide.pdf, GPL-3.0), in this
    package.
  - Baked buildings: a painted zone you teleport to now gets its paint at once (a road in a zone without
    pieces stayed bare until you walked to another zone); `bc_bake load` with no file now prints a
    `confirm` line that can be typed back as it stands; and `bc_bake undo` finds its undo files in a
    world that was renamed.
  - Updated AI doc to v0.10.5.
- v0.10.4
  - Baked buildings. A bake takes the pieces players built within a circle or a box and makes them part
    of the world's layer: every player's game draws them, solid to walk on, and none of them is a game
    object any more, so the world neither saves, sends nor updates them one by one. In a test village
    the objects within 128 m went from 7,984 to 2,472 (5,512 pieces baked); in the densest block of a
    700,000-piece town the frame rate went from 45 fps as real pieces to 81 fps baked (measured on one
    machine). The export window (F7) has a third tab, Bake buildings, and the console has `bc_bake`.
    Every change shows a dry run first and needs Confirm (or `confirm`).
  - What stays real: doors, chests and other containers, stations, beds, cooking fires, portals, wards,
    signs, anything that moves, and any part of a mod that Better Continents does not know. With the
    Town option a bake also takes comfort decor (tables, banners, rugs, plants; chairs and benches
    become seats you can still sit on) and torches and lanterns, which become lit copies that never need
    fuel; the pieces that stay become protected parts of the layer that nobody can damage or remove. A
    baked piece gives no comfort and a baked light no warmth.
  - Nothing that gives items is baked: bushes, mushrooms, flax, saplings and items on the ground stay
    the game's own. Black marble and the other pieces the game turns at random bake, each drawn with its
    own turn.
  - Undo and unbake. `bc_bake undo` puts back exactly what the last change took, from its undo file;
    `bc_bake unbake` turns baked pieces in an area back into real pieces; `bc_bake unbake world` does it
    for every baked piece, the way out before removing Better Continents from a world. Every change
    writes its undo file before it changes anything, and a crash or a cut save is finished or taken back
    at the next load: no piece is ever lost, and none is both a real piece and a baked one. An undo also
    finds a piece that the game's physics dropped or lifted, and every change reports what it could not
    find.
  - Town files. A `placements.bcp` in the maps folder (format 1, written by a town compiler) builds its
    towns into a new world: drawn pieces, live pieces made real (doors, stations, chests) and protected,
    the ground under the towns, paint and cleared vegetation. `bc_bake load` brings a newer file into a
    running world; the live pieces follow, and a container that holds items is never taken away.
    Consumables in the file are placed once as the game's own objects, unless the file marks a kind as
    decor: then it is drawn like the rest of the town and cannot be picked. `bc_bake export` writes the
    layer out.
  - Players download the layer when they join (a few MB for a whole town file, kept in the cache for the
    next time), and a change made during play reaches them as a small patch before any piece is taken
    away.
  - New settings in [10 BetterContinents.BakedPlacements], each player's own and applied at once: Draw
    Distance, Draw Scale, Detail Scale, Shadows, Light Distance, Light Count (how many baked lights
    burn: the nearest 24 by default; the rest are drawn unlit), Light Shadows (how many of them cast
    shadows: 4), Seat Distance, Tints and Diagnostics.
  - Shadows of baked pieces. Near you, a zone's shadow-casting pieces are merged into a few shadow-only shapes, built in
    the background on the other processor cores; the pieces you see are drawn as before, and the shadows look the same.
    Farther out, each zone's or slab's shadows are drawn on their own, so a light or shadow band redraws only what it
    reaches. In the busiest view of a test town of 33 blueprint buildings the frame rate went from 38 to 63 fps, with
    about 350 MB of graphics memory for those shadows (measured on one machine).
  - A world with baked pieces needs 0.10.4 or later: an older Better Continents opens it as a world
    without Better Continents (vanilla terrain), and the game alone without its layer; either way its
    baked pieces are neither drawn nor solid there. The settings and the layer stay in the world's files,
    and 0.10.4 reads them again.
  - New guide: Baked buildings, the easy guide (BetterContinents-Baking-Guide.pdf, GPL-3.0), in this
    package.
  - Updated AI doc to v0.10.4.
- v0.10.3
  - Maps up to 16,384 x 16,384 pixels. Pictures are read a few rows at a time and kept as tiles: a
    server making a world from five 16,384 px maps peaked at 1.80 GB of memory, where 0.10.2 needed
    5.83 GB (measured on one machine). A bigger picture is refused before it is read. `Max Map Size` in
    [07 BetterContinents.Misc] (4096, 8192 or 16384; 16384 by default) can set a lower limit for map
    files; it is each machine's own and applies the next time a map is read.
  - Compact Maps is Auto / On / Off, Auto by default. Auto makes a new world compact when any of its maps
    but the location and alt-biome maps is more than 8,192 px across, or when its heightmap has fine
    heights: five 16,384 px maps take 52.6 MB in the world file instead of 352.5 MB. On makes every new
    world compact and Off none (heightmap-fine.png is then not read). An old `true` reads as On and
    `false` as Auto.
  - Worlds past 16 km. Valheim files objects by zone only out to about 16.4 km from the centre. Past that,
    far objects shared one list that was sent whole to any player out there, a patch about 22.1 km
    south-west shared its save file with every portal in the world, and the creature spawners of zones
    past 32.7 km east, west, north or south were moved to the 20 km line at every save. `Wide Sectors` in
    [07 BetterContinents.Misc] gives every zone out to 65.5 km its own place in memory and in the save,
    and saves the spawners where they are. Auto, the default, makes every new world past 16,350 m wide and
    leaves existing worlds as they are. On also converts an existing big world when it loads, one way: the
    game first saves a copy of the old save, and damage already done is not undone. Off makes no new wide
    worlds; a wide world stays wide. The setting is read by the machine that runs the world, and a joining
    player's game follows the world. A wide world needs 0.10.3 or later: an older Better Continents opens
    it as a world without Better Continents, and an older version, or the game alone, that saves it writes
    its objects twice. World Size + Edge Size can go up to 65,000 m.
  - Terrain up to 16 km high. `Heightmap Amount` takes 0 to 81 (it was 0 to 5); at 81, white is 16,170 m
    on the game's height scale. A world whose heightmap is read at an Amount above 5 gets Better
    Continents' versions of the game's height rules, which were made for land under about 400 m: inside a
    dungeon means more than 3,000 m above the ground below, the ground is found at any height, and the
    altitude limits of 1,000 m or more for plants, creatures, locations and grass are lifted. Worlds read
    at 5 or less keep the game's own rules. `High Terrain` in [02 BetterContinents.Heightmap] (Auto, On or
    Off; Auto by default) gives them to every world or to none; its description says what Off costs. A
    new world keeps the mode it was made with, and `bc h ht` changes it in a running world. Older versions
    open a world whose High Terrain is On or Off as a world without Better Continents.
  - Fine heights. An optional `heightmap-fine.png` beside the heightmap adds 1/256 of a 16-bit step to each
    height, 24 bits in all, so the gentle slopes of a tall world stay smooth. A record inside it ties it to
    its heightmap by CRC-32. A world made with it is compact, and 0.10.0 to 0.10.2 cannot read it. The
    world export writes it: `bc_export fine=auto|off|4|8`, or the Fine heights choice in the export window.
    Auto, the default, writes 4 bits where one step of heightmap.png is more than 1.5 cm, from a Heightmap
    Amount of about 4.92, so an export at a lower Amount is the same as before.
  - The world export goes up to 16,384 px, and `Default Heightmap Amount` and `bc_export amount=` take 0.01
    to 81. An export holds about 100 MB of memory at any size (measured on one machine), because each map is
    written as it is sampled. `Largest Size` in [09 BetterContinents.Export] (4096, 8192 or 16384; 16384 by
    default) sets the largest export offered. Above 8,192 px the export leaves the New World preset to
    `bc_import`.
  - A world with a very large World Size loads in seconds: 16 s for World Size 32,264 on a 32-core server
    (measured on one machine). The game's lake search took minutes there on every machine at every load; it
    now takes seconds and finds the same lakes.
  - Making a new world no longer stops the game. The New World screen read a new world's maps and wrote its
    settings inside Done, on the game's main thread: with five 16,384 px maps the game stood still for about
    30 s, drawing nothing and answering nothing (measured on one machine). They are now made in the background
    behind the game's "Please wait", and the world is made when they are ready; its settings are the same, byte
    for byte. A dedicated server makes a new world's settings as before. Lines Better Continents logs from work
    in the background (a new world's settings, a world import) now reach the log; Unity used to drop them.
  - Loading a big world, or joining one, no longer stops the game for half a minute. Whenever a world loads,
    and as each player joins, the game builds its alt-biome grid on its main thread: 6,392 x 6,392 points for a
    world of World Size 32,264, which took 29 s (measured on one machine). Better Continents now samples the grid
    on every core and builds its regions on flat arrays: 5 s on the same machine (32 cores; fewer cores take
    longer). The grid and its regions are the game's own, point for point. Where another mod changes those
    steps, the game's own way runs.
  - Joining a big world: the server's log says how long the download will take. A world's settings
    package and the `.bcworld` file can be up to 1.5 GB (the file was limited to 512 MB).
  - The sea's colour and waves in a big world. The game's water shader colours the Ashlands sea red by its
    own ring of a vanilla-size world, so a bigger world, or one with a heat map, had red water where the
    sea is cold (on a 32 km world, canals 20 km from the centre). Each 64 m patch of water now takes its
    colours from the world's own hot sea, the sea that heats swimmers and damages ships; only the sea
    counts, so lava on land leaves the water beside it plain, and with a heat map the sea is red only
    where the heat map has heat over it. The shader also draws the waves dying down past its own circle,
    12,000 m from (0, -4,000) in every direction, which in a big world is most of the sea. Better
    Continents had moved the waves that boats and fish float on, by the biome map since 0.8.0 and by the
    world's size since 0.10.0, so they floated on waves that were not drawn. They now float on the waves
    as drawn, so a big world's far sea is calm to sail too.
  - Console fixes. `bc clouds` no longer removes the pins on the map, and `bc hide` with no prefix
    removes only the pins `bc show` and `bc bosses` placed; both used to remove every pin, the player's
    own too. `bc savepreset` with no name saves under the world's name (it saved a preset with no name).
    A height layer's `op` sets its opacity (it set its threshold). Adding the first height layer to a
    world with no heightmap, or deleting the last one, shows at once (it waited for the next change).
