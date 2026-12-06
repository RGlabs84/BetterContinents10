---
title: The traps that cost worlds
---

# The traps that cost worlds

Each of these was found the hard way. The symptom is what you see; check the cause before you touch
the map.

| # | Symptom | Cause | Fix |
|---|---|---|---|
| 1 | Every lowland biome under water; the world is bare peaks in an empty sea | The waterline was taken as pixel 0.15 (the pre-1.0 value, and the right pixel only at Amount 2) instead of 0.30 / Amount | Derive the waterline (chapter 2); `check.py` on the correct scale |
| 2 | The whole map 25 to 30 m under water, evenly, or the mountains clipped flat | The map was authored for one Heightmap Amount and the world was created at another (the default is 1) | `mapscale.py` is the one source; stage, quit, relaunch, create; a heightmap with a recorded Amount (`png_extras.py`, an export) warns in the log |
| 3 | The staged config had no effect on the world just built | Before 0.9.0 the config was read at game launch only; the game was running during staging | Quit and relaunch before creating; the staging script refuses to run while Valheim runs |
| 4 | Ground far from the Ashlands behaves as Ashlands (heat, lava, ash spawns) | A non-zero heat pixel there; the mod's IsAshlands is `heat > 0` | Heat exactly 0 off the Ashlands; `check.py` requires it |
| 5 | You edited a PNG and the world did not change | Maps are baked into the world at creation | New world, new name |
| 6 | Hildir's cavern 0 of 3, tower ruins 0 of 50, frost caves 12 of 120 | Amount 1 (the default): a 140 m ceiling; the locations want 100 to 200 m | Amount 2 and peaks above 250 m (chapter 2), or accept the loss and pin what you need |
| 7 | Frozen ships 0 of 50, Deep North wrecks 22 of 170, harbours 7 of 100 | Water painted Ocean to the waterline; those locations want water of their biome | `label_shallows()`: Deep North to 16 m, Mistlands to 1 m |
| 8 | After labelling water, Birch Meadows and the Mistlands alts lost their hosts; 123 planted regions | A region whose edge is under water fails HeightAvg; a multi-biome colour spilled onto foreign shores | Label only what needs it, never against a foreign shore; pull multi-biome alt water 3 px back |
| 9 | Dozens of one-point alt-biome regions (71 "Lantern" Black Forest regions) | A multi-biome alt's colour claimed single grid points of a neighbouring biome | The pull-back above; patches painted 2 px inside their own biome |
| 10 | A planted patch used up a slot but reads as nothing in game | A spit or tongue was a lone point on the 12 m grid, a region of its own | Keep specks off; paint whole features; check `altbiomes.py` for regions with edge under 20 |
| 11 | Relief added and nothing visible; "reads too flat" | FBM output is compressed round 0.5 (std 0.13); `ROLL` was worth a quarter of its metres | `ROLL_K = 1 / std`; measure with `relief.py` |
| 12 | Every coast a tilted plain climbing 20 m over 500 m | Relief faded in over the same ramp as the beach platform | Beach 210 m, relief from 125 m inland |
| 13 | Islands "parked" in a row | Every island displaced by the same warp vector | Anchor the warp at each feature's centre |
| 14 | A patch of Plains beside the Deep North | The warp evaluated a continent's field far from it | Leash each field to its unwarped ellipse plus slack |
| 15 | The preview tool ran the machine out of memory and crashed the editor | Crop given in pixels; the tool wanted an image hundreds of times the map | Crops are fractions 0..1 (refused otherwise); every heavy command under `ulimit -v 6000000` |
| 16 | The Deep North list calls its ships "TarPit1" | `m_prefabName` is stale in the add-on location lists | Name a location by its prefab asset path (`_prefab_path`), as the checker does |
| 17 | A vanilla world, no mod, no warning | The preset dropdown said `Disabled` (a new config file's default), not `From Config` | Set it to `From Config`; the config's `SelectedPreset` pre-selects it |
| 18 | Two Better Continents DLLs; which one loads is a coin toss | The Thunderstore package and the fork share a BepInEx GUID | The staging script renames the other to `.bak` |
| 19 | A mod file corrupted in every Gale profile at once | `cp` over a hardlinked DLL wrote through Gale's shared cache | Check `stat -c %h`; rename, never overwrite |
| 20 | A world vanished from the list, or its map was orphaned, after a rename or copy | Valheim's save plumbing carries only its own extensions and drops the mod's sidecar | Never touch the human's saves; the mod's `SaveSystemPatch` compensates in 0.8.x |
| 21 | Weather flips at sea on a map with Deep North in its middle rows | Vanilla passes the camera HEIGHT to `IsDeepnorth`; the mod fixes it on worlds with a biome map | Use 0.8.1; the log says `Deep North weather: EnvMan asks IsDeepnorth at the camera's x and z` |
| 22 | World creation hangs forever on the progress bar (0.7.x) | A biome missing from the map made a vanilla index throw inside the location coroutine | Fixed in 0.8.0; on older versions include every biome |
| 23 | `GetBiome error A -> B pos` once a second | Vanilla's `Player.UpdateBiome` comparing the 12 m sector grid with the exact biome at a shoreline | Harmless; ignore |
| 24 | Wolf Mountain appears on the snowy archipelago island as well as where painted | Random placement added one (about one world in five) | `Overrides = Wolf Mountain: enabled=false` in the alt-biome config |
| 25 | A painted colour planted nothing | It matched no legend colour within 20 RGB units, or the alt biome does not belong to that base biome | The mod's warning at bake lists the unmatched colours; `bc ab info` in game |
| 26 | A quantity-10 location placed 1, or 5 of 10 | It is unique: candidates are placed, one is spawned, the rest removed | Expected; the checker's `!` mark ignores it |
| 27 | Alt biomes differ between server and clients | Vanilla syncs nothing; clients regenerate from their own maps | The same world file everywhere; 0.8.1 pushes the server's placement and logs a match or a warning |
| 28 | A per-type decompile says the game caches the alt-biome grid | A stale `Decompiled_<version>/` folder from an older build; since 1.0.15 the game regenerates the grid on every load | Confirm details in `libs-Tools/1.0/DECOMPILED/assembly_valheim.decompiled.cs`, and check the per-type folder is the current build's |
| 29 | You used `libs-Tools/OLD/` as the reference | It holds older builds, each with a complete, current-looking decompile | `libs-Tools/1.0/` and the current `Decompiled_<version>/` (with trap 28); compare the md5 of `assembly_valheim.dll` with the installed game's |
| 30 | The minimap reads as forest everywhere | A minimap mask patch in the mod (before 0.8.0) collapsed biome channels | Not tree density; update the mod |
| 31 | The land stops short of the world's edge, or changing World Size changed nothing | The world is version 11: made by 0.9, or made in 0.10 from a preset that ships with the mod or one saved by 0.9, from an export of a world resized under 0.9 or made under Expand World Size at another size, or with `Override version = 11`. Its maps always span 21,000 m and World Size only moves the edge | Make a NEW world From Config with Better Continents 0.10 and `Override version` empty; `bc info` says `Version 12` and, off the default size, `The maps span World Size and Edge Size` (chapter 10) |
| 32 | Far out in a big world a player is sent thousands of objects that are not near them; portals vanish, or a patch's objects do; zones more than 32.7 km east, west, north or south spawn no creatures of their own after a restart | The world has the game's own sectors and World Size + Edge Size past 16,350 m: past about 16.4 km every object shares one list, from about 22.1 km a patch of zones is saved under the file of every portal, and a save moves the spawners of zones past 32,767 m on either axis to the 20 km line | A new world past 16,350 m is made wide (`Wide Sectors = Auto`, the default). An existing one keeps the problems until `Wide Sectors = On` converts it, one way, after a backup; the damage done before stays (chapter 10) |
| 33 | Trees, bushes or rocks have a double standing on the same spot | A zone was filled again over its own objects, or a vegetation map's `+prefab` met another entry for the same plant | The twin guard keeps new twins out of the zones every Better Continents world generates from now on; `bc_twins` counts the old ones and `bc_twins remove confirm` removes them (chapter 10) |
| 34 | `The start position override was NOT applied`, or `Location map: X ... was NOT placed`, in the log | The 64 m zone is already held by a pin (an older world places the start last) or by another location | Move the start or the site more than a zone from the other; a new world places the start first |
| 35 | A pinned boss stands in the sea, or high ground below its altitude, and the game accepted it | The game does not check pinned sites | Search for a legal pixel near the intended site, as the generator does; read `check.py`'s list of pinned sites |
| 36 | A compact world opens as vanilla terrain on Better Continents 0.9 | 0.9 cannot read the compressed tiles: it switches Better Continents off for that world and generates vanilla terrain. `Compact Maps = Auto`, the default, makes every new world with a map over 8,192 px, or with fine heights, compact | For a world that 0.9 users will open, `Compact Maps = Off`, or Auto with every map at 8,192 px or less and no fine heights; a server and its clients need the same version anyway |
| 37 | Heightmap Alpha seems to do nothing, or the heights are stepped | The setting is off, or the world is older (with it on, 8-bit heights and the alpha unused), or the PNG has no alpha channel (it needs 16-bit grey with 16-bit alpha) | A new world, and a heightmap written with `png_extras.py gray-alpha` (chapter 10) |
| 38 | `altbiomes.py`, `locations.py` or `check.py` disagree with a world of another size, or a high world | The toolkit's checkers assume the 21,000 m square, World Size 10,000, the 2048-point 12 m grid and the game's own altitude limits, which a high world lifts from 1,000 m up | Compare default-size worlds; for another size change their constants (appendix A); in a high world expect more of the high locations than `locations.py` counts (chapter 3) |
| 39 | After a `bc` change the trees and rocks next to a base, a field, a road, a tombstone or another player are as they were, and float or sink where the ground moved; pieces left in the air break a few seconds later | The zone regeneration leaves the zones within one zone of anything a player built, a tombstone, ground work (fields, paths, roads, levelled or dug ground), the zones a player on another machine has loaded, or you inside a dungeon as they are, with their trees and rocks; a location that reaches into one of them is kept whole. Their ground is not kept: it is built from the new settings like all ground | Test away from the base and the fields, and make big height changes before building; the console's `Zone regeneration: resetting N of M generated zones; K left alone` line says how many zones were kept (chapter 6) |
| 40 | A square of water looks deeper or shallower than the water around it, after a `bc` change or `bc reset` | Each zone's water read the sea's depth once, when the zone loaded, and ground rebuilt in place afterwards left it at the old depth (fixed for Better Continents worlds in 0.10) | Update the mod; before 0.10, go about 300 m away and back, or log out and in (chapter 10) |
| 41 | A new world (version 12) plays by the older rules after it was opened once in Better Continents 0.9 (seams at another World Size, Heightmap Alpha no longer blending) | 0.9 reads a version 12 world as version 11, and its next save writes it as 11, so 0.10 then treats it as made by 0.9 | Copy the world folder before it meets 0.9; play a new world with 0.10, and keep the server and every player on one version (chapter 10) |
| 42 | Forests and clearings in patches far larger than the game's | `Forest Scale = 1`, the default of Better Continents 0.7.20 to 0.10.1: its curve makes 0.5 the game's own size and 1 five times that | `Forest Scale = 0.5` (the default since 0.10.2), then a new world: a world keeps the scale it was made with (chapter 2) |
| 43 | Trees stand where the forest map is black | The additive pair (`Forestmap Multiply = 0`, `Add = 1`): black is the game's own forest there, not a clearing | Keep the defaults (Multiply 1, Add 1) where black must be a clearing (chapter 2) |
| 44 | `Cannot use texture <file>: it is W x H pixels, and the largest map Better Continents reads is ...` in the log, and the world has no such map | The picture is over 16,384 px, or over this machine's `Max Map Size` (the message then names the setting) | Scale it down, or raise `Max Map Size` to 16384 (chapter 2) |
| 45 | Making a world from big maps takes gigabytes of memory; the log says `... is a picture of a kind that is read whole` | The picture is interlaced, 16-bit colour or not a PNG, and is read whole (about 1 GB for a 16,384 px colour picture) | Save plain PNGs: not interlaced, 8- or 16-bit grey, grey with alpha, 8-bit RGB or RGBA, or a palette (chapter 2) |
| 46 | Gentle slopes of a tall world show stairs | A 16-bit step is 200 x Amount / 65,535 m: 0.12 m at Amount 40, 0.25 m at 81 | The smallest Amount that holds the highest peak; fine heights where the steps still show (chapter 2) |
| 47 | `heightmap-fine.png` made no difference | The world did not read it, and a `Fine heights: ...` line in the log says which check failed (chapter 2): often `... was made for another heightmap.png (its record names CRC-32 ...)`, when `heightmap.png` was written again (an editor, `png_extras.py record`) after the fine record was made; or `Compact Maps` is Off | Make the fine picture and its record last, after every write of the heightmap (chapter 6, step 7); `fine_ref.py check` tells before a world is made |
| 48 | A world made with fine heights opens as vanilla terrain | It was opened by Better Continents 0.10.0 to 0.10.2, which cannot read its block format (or by 0.9, which reads no compact world) | Play it with 0.10.3 or later only; back up the world folder before changing versions (chapter 2) |
| 49 | Two of every chest, and every far object doubled, in a big world | A wide world was saved by an older version (0.10.2 or older, or the game without Better Continents), which writes its objects twice; no setting stops that. An older Better Continents also opens a wide world as one without Better Continents (`Unknown feature: 68` in its log), with vanilla terrain | Restore the backup, and never open a wide world with an older version; a join with another version is refused, so the risk is the machine that runs the world (chapter 10) |
| 50 | High up, a player counts as inside a dungeon, or the grass, items, tombstones or creature spawns find no ground | A world read at an Amount above 5 opened by an older version, without the high-world rules; or a world read at 5 or less, which keeps the game's own (its grass finds no ground above 500 m of height) | Play a high world with 0.10.3 or later; at 5 or less, keep the ground under 500 m of height or set `High Terrain = On` before the world is made (chapters 2 and 3) |
| 51 | Mountains far higher than drawn: a 1,000 m peak stands about 1,900 m | `Heightmap Override All` is off: the game's own biome heights are made over the heightmap's, and the Mountain biome doubles what is over 80 m | Keep `Heightmap Override All = true`, the default, where the heights must be the drawn ones (chapter 2) |
| 52 | Far from the north of a big world, farmland is not drawn as soil, mountain ground is deep snow, the shore band sits lower | The game's terrain shader marks the Deep North with a fixed circle at (0, -4,000), radius about 12,000 m, and gives everything outside it those looks | The game's own rule. Up to 0.11.1 Better Continents does not change it: lay out a big world knowing where the circle is (chapter 3). Since 0.11.2, on a world laid out to its own World Size, `Pole Shader Swap (experimental)` (off by default, each player's own machine) moves the circle to World Size / 10000 times the game's; as a circle on a world without maps, and by region (where the world's own Deep North and Ashlands are) on a world whose biome, cold or heat map decides them (`Pole Shader Regions`; chapter 14, part 5) |
| 53 | A big world takes longer to start; New World shows "Please wait" for half a minute | Start time and the alt-biome grid grow with the size (measured on one machine, a 32-core server: about 11 s at the default size, 18 s at 24,500 m on the game's own terrain, 16 s at World Size 32,264 + Edge Size 500 with five 16,384 px maps; the grid is built on every core, so fewer cores take longer); New World reads the maps in the background, 17 to 39 s with 16,384 px maps (before 0.10.3 it read them on the main thread, and the game window froze) | Expected. Set World Size to how far players will really go, and tell the human before they create (chapter 6, step 9; chapter 10) |
| 54 | The sea around a map's Ashlands is not red, or red water lies where the map has no Ashlands | The game's water shader colours the Ashlands sea by its own ring, past about 12 km from (0, +4,000). Before 0.10.3 that ring was all there was; since 0.10.3 the red follows the world's hot sea (in 64 m steps in 0.10.3 and 0.10.4, per pixel with Better Continents' own water since 0.10.5), which on a world with a heat map is only where heat > 0 over the sea, with no falloff past the heat map's pixels | Better Continents 0.10.3 or later (0.10.5 for the per-pixel edge), and heat drawn over all the sea that should be red, as `gen.py`'s faded ellipse does (chapters 2, 3 and 13) |
| 55 | At the Deep North's edge boats rock on water drawn calm, or sit still on drawn waves | The game's water shader draws the calm sea by its fixed circle, and Better Continents 0.8.0 to 0.10.2 moved the waves that float boats with the biome map (0.10.0 to 0.10.2 with the world's size too), so the two parted. 0.10.3 and 0.10.4 kept both at the game's circle | 0.10.5 or later: Better Continents' own water draws the calm sea at the world's own Deep North, and the felt waves follow the same field (chapter 13). On one machine only: trap 71 |
| 56 | A tall map's world comes out far too low: peaks short of their height, low ground under water | Better Continents 0.10.2 or older made it. There `Heightmap Amount` accepts 0 to 5, so BepInEx clamps a config's value above 5 to 5 when it reads it (and may write 5 back into `BetterContinents.cfg`), and a NEW world made From Config gets Amount 5. An existing world keeps the Amount stored in its own settings, which BepInEx does not read | Make a tall world with 0.10.3 or later; check `Heightmap amount` in the settings dump at creation, and the value in `BetterContinents.cfg` after an older version has run (chapter 2) |
| 57 | A baked town is gone from a world (neither drawn nor solid), or the whole world has the game's own terrain | The world was opened by the game alone, which opens it without its layer, or by Better Continents 0.10.3 or older, which stops at the layer's key and opens the world as one without Better Continents (for a world made from maps: the game's own terrain, as in trap 48) | Open a world with a layer with 0.10.4 or later only; neither of the others saves the layer away, so it comes back. To leave the mod: trap 65 |
| 58 | `The baked layer <path> cannot be read (...): the world is made without it` | The town file breaks a rule of format 1 (appendix E) | `python3 bcp.py check <file>` names the problem; fix the compiler; `bc_bake load` adds the file to the world made without it |
| 59 | The whole town file refused: `... it is marked decor (flag 32), which only a Static or Copy entry can be, and its role is Live` | Decor set on a Live or Seat entry | Decor only on Static or Copy entries; the same prefab as decor and as a Live piece is two entries |
| 60 | Players pick the town's flax, berries and mushrooms, and they grow back; or a kind meant as scenery can be picked | A consumable kind without palette flag 32 is placed once as real objects of the game (by design) | Flag 32 on the Static or Copy entries meant as scenery, collision None or Boxes; real ones placed earlier stay until their zone is reset or they are picked |
| 61 | A town stands 30 m under the ground | `y` was written as metres above the water; format 1's `y` is the game's world height (the water at 30 m), and so is the ground's base | `y = altitude + 30` in mm; `bcp.py check --zone ZX ZZ` prints the decoded heights |
| 62 | A town's door or station is taken away and made again with every new file | Its id changed, or it moved more than 5 cm or 1 degree: Live pieces are matched by (source, id) | Keep each Live piece's id from one file to the next |
| 63 | After a newer town file, a chest stands where the town has none, unprotected | A container that holds items is never taken away: it is an orphan | `bc_bake orphans`, then `bc_bake orphans destroy` (`items` for the ones that hold items) |
| 64 | Some baked pieces are not drawn; `bc_bake info` lists `Pieces the layer names that this game lacks` | A wrong prefab name, or a mod this machine does not have | Fix the name, or name a vanilla stand-in as a later candidate; collision Boxes stays solid without the mod |
| 65 | A base vanished after the mod was removed or the layer dropped | A baked piece exists only in the layer | Before: `bc_bake unbake world` (`all` for a town file's pieces), confirm, save. After a removal: install 0.10.4 or later again (the layer is still in the world); after a drop: the file kept under `BetterContinents/pre-drop/` |
| 66 | A world lost its layer after a rename, move or backup restore; or, with 0.10.4, `bc_bake undo` finds no undo file after a rename | The game's own rename and backup carry the settings file only while Better Continents is installed. Undo files are kept in `BetterContinents/bakes/<world name>-<world id>/`, a folder that keeps the name the world had when the folder was made; 0.10.4 looked only under the new name | Rename, move or restore only with Better Continents installed. Since 0.10.5 a renamed world finds its undo folder by the world's id (uid), and the log says `bc_bake: this world was renamed; its undo files are still in <folder>.`; with 0.10.4, finish and check changes (`bc_bake list`) before renaming |
| 67 | `bc_bake: the pieces in this area have N different sets of values (health, creator, ...) and a layer holds 65,535 for one bake. Bake a smaller area.` | One bake keeps at most 65,535 sets of values | Bake the area in parts |
| 68 | `bc_bake load: placements.bcp cannot be read (...)` after typing the confirm line a dry run printed (0.10.4) | 0.10.4's dry run of `bc_bake load` with no file printed the file's name alone (`'bc_bake load placements.bcp confirm' loads it.`); typed back, a name without a folder is not looked for in the Directory | Since 0.10.5 the dry run echoes the words as typed (`'bc_bake load confirm' loads it.` when no file was named), and that line is typed back as it stands. With 0.10.4: `bc_bake load confirm`, or the full path; the tab's Confirm does it right |
| 69 | A big world's sea is calm past about 12 km from (0, -4,000), and the far sea flat in a storm, though the map's Deep North is far away | The game's water shader draws calm everything past its own circle: Better Continents 0.10.4 or older drew the game's water; or this world is no candidate for Better Continents' sea (a world of the game's size without maps, a GameTerrain world, a version 11 world) | 0.10.5 or later; `bc_water` names the cause (chapter 13). A world of the game's size gets it from a biome map or a heat map |
| 70 | Waves everywhere, no calm sea at all, in a world with Better Continents' water | The calm sea is the world's own Deep North: the biome map has none over water (VALtima's world: `0.0 % of the world is Deep North (calm)`) | Paint Deep North over the sea where it must be calm (chapter 13); check the share in `bc_water` |
| 71 | On one machine only, boats rock on water drawn calm, or sit still on drawn waves | That machine draws the game's water (Own Water off, no shader support such as macOS, another mod's water shader), while the felt waves are the world's on every machine; or another mod patches the wave functions | `bc_water` on that machine: `the game's own water is drawn: <why>`, or `another mod, <name>, patches <method>` |
| 72 | A world with lakes or a clearing mask opens with vanilla terrain | It was opened by Better Continents 0.10.4 or older, which stops at DataKey 72 or 73 (`Unknown feature: 72`) and opens the world as one without Better Continents | 0.10.5 or later on every machine; never let an older version save it (its new zones would be vanilla) |
| 73 | A lake is not built; `Lakes: lake '<name>': its point (<x>, <z>) is dry: ground <g> m, level <l> m` | No cell within 12 m of the point is under the level on the generated ground: the point is outside the basin, or the level is under the ground there | The point at the basin's deepest place, inside the box, and a level above the ground there; `lakekit.py check-lakes --heights` |
| 74 | A lake ends in a straight wall of water; `... its water reaches the edge of its box - the basin is not closed there, so the shore is cut off at the box` | The box is too small for the level, or the rim has a gap on the builder's 4 m grid of the generated ground | A bigger box or a lower level; `lakekit.make_lake` closes it as `bc_lake at` does |
| 75 | `Lakes: <path>: line <n>: ...` warnings, or fewer lakes than lines | A line with fewer than 9 fields or a field that is not a number is left out; an empty box, a point outside the box or a level under 30.5 m is kept with a warning | Fix the line; numbers with a dot and no thousands separator; `level` is the absolute height (the sea at 30) |
| 76 | Trees, rocks and bushes still stand on the roads and lake beds a clearing mask marks | The mask acts only on zones generated after it is in the world; or the Tarn mod is installed (trap 78) | A new world from the folder; or `bc_lake regen confirm`, which regenerates every unprotected generated zone of the world |
| 77 | Grass shows through a lake, or grows on a cleared road | Grass is not vegetation: it follows the ground's paint | Paint lake beds and roads as dirt or paved in the paint map |
| 78 | Lakes and clearing do nothing; `bc_lake info` and the screen say `Better Continents' lakes are off while the Tarn mod is installed.` | Better Continents steps aside while the Tarn mod (`com.raveniron.tarn`) is installed; a player with Tarn sees dry hollows where the others see lakes | Remove Tarn from every machine; the world's lakes and mask were kept and come back |
| 79 | A mask refused: `not a TARNCLR1 file ...`, `... the clearing mask's pixels are ... under the 1 cm ...`, or too few bytes | The header was written big-endian or with another layout, the half-width is mistyped, or the bits are short of ceil(size^2 / 8) bytes | `TARNCLR1`, `<i4` size, `<f4` half-width, then `np.packbits`; `lakekit.py check-mask` |
| 80 | The cleared ground is mirrored or shifted against the roads | The rows were written south to north, or the half-width is not the maps' (World Size + Edge Size) | Row 0 is the north edge, each row west to east; the half-width your maps cover; test a road point with `bc_lake mask at` |
| 81 | `genloc` does nothing at all, or a world comes back with only its placed locations | The game's slot for the location run was left taken by a run that threw (the game's `genloc` checks only that slot); or the world was saved in the middle of a run | `bc genloc` (chapter 13) frees the slot and runs; stay in the world until its `done` line |
| 82 | `bc regen <words>` starts nothing and prints `bc regen does not know '...'`, `bc regen: '...' is not a biome.`, or says the Debug Reset Command setting holds a console command | A word it does not understand starts nothing (it removes objects); or `Debug Reset Command` is not empty, and a console command takes no filters | Fix the word (`bc regen help`); empty `Debug Reset Command`; run `bc regen dry ...` first (chapter 6) |
| 83 | Upgrade World's `upgrade ashlands` or `upgrade deepnorth` resets the wrong ground on a map with its own biome map or size | They choose zones by distance from a point of the game's own layout (more than 11,600 m from a point 4,000 m north or south of the centre), not by biome | `bc regen dry biome=AshLands`, then `bc regen biome=AshLands` (chapter 6) |
| 84 | After Upgrade World's `locations_restore` a location map pin is missing | The registry it builds did not hold the pin (without Better Continents' help `locations_restore <id>` removes that id's pins that nobody has visited) | `bc genloc pins`, which puts the pins and the start position back and generates nothing |
| 85 | Upgrade World's commands leave the outer ring of a big world out | Its World radius is 10,500 m by default: zones past it that are not generated yet are not listed | `[07 BetterContinents.Misc] Upgrade World Radius` On, or raise World radius in `upgrade_world.cfg` |
| 86 | With Expand World Data 1.79 or later: the world's size, biome names, lava and terrain are not applied, only warnings in the log | Better Continents from before the fix looked its classes up by their old names | A Better Continents with the fix; the log's `Applying compatibility: size yes, biome names yes, lava and terrain yes, minimap height yes` shows what it reached |
| 87 | With Expand World Size 1.44 or later, a save with wide-sector chunks is not loaded and a message names both mods | Expand World Size's save grid (wider than the game's) and Wide Sectors lay a save out differently | Remove Expand World Size, or set its save grid to the game's (`Save system size` 0 with a world no bigger than 16,384 m) |
| 88 | Land edited in a terrain editor comes back wrong, or a rebuilt world lacks the Deep North or has doubled mountain noise | A Normalized range, a turned picture, biomes and locations that do not follow the ground, an export folder separated from its `export.cfg`, a map over 256 MiB for BetterWorlds | Chapter 9: "The traps of the editor round trip" and its trap table (11 to 15) |
| 89 | A mod that worked on Valheim 1.0.21 fails on 1.0.30 with `MissingMethodException` (a Jotunn feature does nothing, an Upgrade World command throws), or the log has no `BetterContinents.Compat` lines | Valheim 1.0.30 removed `SoftReference<T>.Name` and `BinarySearchDictionary<K,V>.SetValue`. Better Continents' patcher gives them back, but only when the package is whole (`patchers/BetterContinents.Compat.dll` beside the DLL) and `Mod Compatibility For Valheim 1.0.30` is On | Install the whole package; keep the switch On (`[07 BetterContinents.Misc]`) and restart, it is read when the game starts; `grep BetterContinents.Compat` in the log (chapter 14) |
| 90 | A player is turned away from an upgraded world with "Incompatible version" (with Jotunn, also `Better Continents 0.11.0 was not loaded on your game`); the server's log says `refused` | The world has a running upgrade (mode Native or Upgraded) and the client has no upgrade core | Better Continents 0.11.0 on the client; tell the human before `confirm` that every player will need it (chapter 14) |
| 91 | `bc upgrade map ... confirm` printed that the region is staged, and the biome is nowhere | The overlay changes no ground until `biomeupgrade confirm a` or `b` and a restart, and then only where the ground is not explored | `biomeupgrade` (the dry run), `biomeupgrade confirm a`, restart (chapter 14) |
| 92 | `biomeupgrade confirm` says REFUSED: boss/vegvisir location(s) would land in the new region | A boss or vegvisir location lies inside the region; `confirm` wrote nothing | Show the human the names; add `force` only on their word |
| 93 | `biomeupgrade confirm` says ABORTED: zone(s) touching the new region were generated while planning | Players explored the border while it planned; it wrote nothing | Run `confirm` again |
| 94 | `biomeupgrade locations` says the biome is not running in this world yet (mode Off) | `locations` works only after `confirm` and a restart | `confirm`, restart, then `locations` |
| 95 | The Ashlands of a rebuilt world are narrower, or ramp differently, than a new world's | A world rebuilt from an export takes the export's own version (12): it keeps the pre-0.11.0 Ashlands, while a world made since 0.11.0 is version 13 | `bc info`, the first line; this is intended (chapter 14, part 2) |
| 96 | A pole setting (`Fix Poles On Stretched Worlds`, `Pole Shader Swap (experimental)`) does nothing in a Better Continents world | The pole fixes cover worlds that Expand World Size stretches and that do not use Better Continents. Up to 0.11.1 the shader swap covers only those worlds too; since 0.11.2 it also covers a Better Continents world laid out to its own World Size (not 10000, made since 0.10, no Expand World Size) | `Fix Poles On Stretched Worlds`: nothing to fix. The swap: 0.11.2 or later, and `bc_poles` prints the `shader rings` line (chapter 14, part 5) |

## What each trap looks like, and the exact fix

The table says why; this part shows what the human sees or what the log prints, and the exact change. A quoted log line
is Better Continents' own text (each carries `[BetterContinents]` in `LogOutput.log`), with `<...>` for the parts that
are the world's own; a line that is the game's own says so. Where nothing is logged, the sample is what the human sees.
A config line is shown under its section header; set it, then make a NEW world with a new name (trap 5) unless the fix
says otherwise.

| How to read a fix | It means |
|---|---|
| `[02 BetterContinents.Heightmap]` then `Heightmap Amount = 2` | that line under that section of `BetterContinents.cfg` |
| `bc ...` | the console (F5) in a loaded world, cheats on (Debug Mode, or `devcommands`), on the machine that runs it |
| `bc_export ...`, `bc_import ...`, `bc_twins ...` | the console, any player |
| `bc_bake ...` | the console, no cheats; a change runs where the world runs (an admin on a server adds `server`; chapter 12) |
| `bc_water`, `bc_lake ...` | the console, no cheats; `bc_lake`'s changes run where the world runs (an admin adds `server`; chapter 13) |
| `python3 lakekit.py ...` | the toolkit's lake and mask checker (`toolkit/lakes/`, chapter 13) |
| `python3 check.py ...`, `python3 bcp.py ...` | the toolkit (appendix A) |

**1. The drowned world.** *Sample:* the human spawns in water; the large map is open sea with bare peaks; `check.py`
lists Meadows, Plains and Black Forest near 0% dry. *Fix:* the waterline pixel is `0.30 / Amount` (0.15 at Amount 2);
write heights with `v = (altitude / 200 + 0.30) / Amount` and re-run `check.py` until each lowland biome is above 90% dry.

**2. The Amount the map was not drawn for.** *Sample (log):* the dump says `Heightmap amount 1, blend 1, add 0, mask 0`
for a map drawn for 2, and a heightmap that carries a record warns:
`<file> was made by a world export for Heightmap Amount 2 and Sea Level Adjustment 0.5, but this new world reads it at Heightmap Amount 1 and Sea Level Adjustment 0.5, so its land is not at the heights it was made for. The export's export.cfg has the settings it needs.`
*Fix:* `[02 BetterContinents.Heightmap]` then `Heightmap Amount = 2` (the Amount the map was drawn for), and record it on
the map: `python3 png_extras.py record heightmap.png --set 2`.

**3. A config change that did not reach the world.** *Sample:* the creation dump shows the old value. *Fix:* quit
Valheim, start it again, then New World. Since 0.9.0 Better Continents reads the file again when it changes, but the
staging script still refuses to run while the game runs; keep that order.

**4. Ashlands where there is none.** *Sample:* ash rain, lava damage or Ashlands creatures on a meadow. *Fix:* heat
exactly 0 off the Ashlands; `check.py` must print `heat > 0 on land that is not AshLands: 0`.

**5. A PNG edited, the world unchanged.** *Sample:* the island you moved is where it was. *Fix:* New World with a new
name. For a test world only, `bc reload hm` (or `bm`, `all`) reads the picture into the loaded world (chapter 6).

**6. Mountain locations missing at Amount 1.** *Sample (the game's own log line):*
`Failed to place all Hildir_cave, placed 0 out of 3 ...`. *Fix:* `[02 BetterContinents.Heightmap]` then
`Heightmap Amount = 2`, with the map drawn for it and peaks above 250 m.

**7. Water locations missing.** *Sample (the game's own):* `Failed to place all FrozenShip01_DN, placed 0 out of 50 ...`.
*Fix:* paint Deep North water as DeepNorth to 16 m deep and Mistlands water as Mistlands to 1 m (the generator's
`label_shallows()`), never against another biome's shore.

**8. Alt-biome hosts lost after labelling water.** *Sample:* `altbiomes.py` counts 123 planted regions where you painted
far fewer. *Fix:* label only the water that needs it; pull a multi-biome alt's colour 3 px back from water.

**9. One-point alt-biome regions.** *Sample:* `altbiomes.py` lists dozens of `Lantern` regions on Black Forest with an
edge under 20. *Fix:* paint patches 2 px inside their own biome, and pull multi-biome colours back from neighbours.

**10. A planted slot that reads as nothing.** *Sample:* a planted region with `edge` under 20 in `altbiomes.py`, and no
alt biome to be seen there in game. *Fix:* erase specks; paint whole features, several 12 m cells wide.

**11. Relief that does not show.** *Sample:* "reads too flat"; `relief.py`'s rms numbers barely moved. *Fix:*
`ROLL_K = 1 / std` of the noise, and judge with `relief.py` against the previous version's log.

**12. Tilted-plain coasts.** *Sample:* every coast climbs evenly about 20 m over 500 m. *Fix:* a beach platform of 210 m
and relief faded in from 125 m inland.

**13. Islands parked in a row.** *Sample:* the left of the two pictures that follow (map version 01). *Fix:* anchor the
warp at each feature's centre.

<img src="images/01-parked-before.png" width="300"/> <img src="images/06-archipelagos.png" width="300"/>

*Map version 01, with the warp bug that parked the islands in a row (left), and version 06, the same layout after the
fixes of chapter 4 (right).*

**14. A biome far from its continent.** *Sample:* a patch of Plains beside the Deep North. *Fix:* leash each field to
its unwarped ellipse plus slack.

**15. A preview that ate the memory.** *Sample:* the machine slows to a halt, or the tool stops with
`crop 820.0 1000.0 1300.0 1480.0: give fractions of the map, 0..1, with x0 < x1 and y0 < y1`. *Fix:* crops are fractions,
`python3 preview.py <dir> out.png -2 0.40 0.52 0.62 0.72`, under `(ulimit -v 6000000; nice -n 10 ...)`.

**16. Stale location names.** *Sample:* a Deep North wreck listed as `TarPit1`. *Fix:* name locations by their prefab
asset path, as `locations.py` does.

**17. A vanilla world, no warning.** *Sample (log):* `[Saving][<name>] bWorldBeingCreated flag set, first time save of
<name>, applying selected preset 'Disabled'`, then `[Saving][<name>] BC is disabled for this world, skipping save`.
*Fix:* `[07 BetterContinents.Misc]` then `SelectedPreset = From Config`, and **From Config** in the New World dropdown.

**18. Two Better Continents DLLs.** *Sample:* two files match `BepInEx/plugins/**/BetterContinents*.dll`. *Fix:* rename
every one but the version you want to `.bak` (never overwrite: trap 19).

**19. One copy corrupted every profile.** *Sample:* `stat -c %h <dll>` prints more than 1 (a hardlink). *Fix:* rename the
old file out of the way, then write the new one.

**20. A world gone after a rename or copy.** *Sample:* the world is missing from the list, or loads as vanilla. *Fix:*
never touch the human's saves; copy a world as its whole folder, `worlds_local/<World>/`, `BetterContinents` file included.

**21. Weather flipping at sea.** *Sample:* snow and Deep North weather in a band across the sea. *Fix:* Better
Continents 0.8.1 or later; the log says `Deep North weather: EnvMan asks IsDeepnorth at the camera's x and z (this world
has a biome map or high terrain)`.

**22. Creation hangs on the progress bar (0.7.x).** *Fix:* Better Continents 0.8.0 or later; on older versions put every
biome on the map.

**23. `GetBiome error A -> B pos -> x, y` once a second.** The game's own line, harmless. *Fix:* none.

**24. A Wolf Mountain where none was painted.** *Fix:* `[08 BetterContinents.AltBiomes]` then
`Overrides = Wolf Mountain: enabled=false`.

**25. A colour that planted nothing.** *Sample (log):* `Alt-biome map altbiomemap.png: <N> pixels in <K> colours match no
legend colour (within 20) and are treated as unplanted. Most common:` and the colours. *Fix:* paint the legend's exact
colour, or add a line for it to `altbiomemap.txt`; plant an alt biome only on its own base biomes (appendix C).

**26. A unique location placed once.** *Sample (the game's own):* `Failed to place all BogWitch_Camp, placed 5 out of 10
...`. *Fix:* none; one is spawned and the rest removed.

**27. Alt biomes differ between server and clients.** *Fix:* one world file everywhere and Better Continents 0.8.1 or
later on every machine; the server's placement is pushed to each client.

**28 and 29. The wrong decompile.** *Sample:* a claim about the game that the running game does not bear out. *Fix:*
`md5sum` the reference `assembly_valheim.dll` against the installed game's, and use the current build's folder.

**30. A minimap that reads as forest.** *Fix:* Better Continents 0.8.0 or later.

**31. A version 11 world.** *Sample:* `bc info` begins `Version 11`, and a world of another size has no line `The maps span
World Size and Edge Size: <N> m across, and the world is laid out to that size`. *Fix:* `[00 BetterContinents.Debug]` then
`Override version =` (empty), and a NEW world From Config.

**32. A big world on the game's sectors.** *Sample (log, at load):* `Sectors: this world reaches past 16,350 m. Unless its
save was made with wide sectors, it keeps the game's own sectors while Wide Sectors is Auto: what lies beyond 16.4 km
shares one sector. Wide Sectors On converts it when it loads (the game saves a copy of the world first).` *Fix:* for a new
world, nothing (Auto makes it wide). For this one, back up `worlds_local/<World>/`, then `[07 BetterContinents.Misc]`
`Wide Sectors = On`, load it once, and set `Auto` again.

**33. Twin trees.** *Fix:* `bc_twins` counts them; `bc_twins remove` shows what would go; `bc_twins remove confirm` removes
them, after a backup (on a dedicated server, `bc_twins server remove confirm`).

**34. A pin not placed.** *Sample (log):* `Location map: <name> at <position> was NOT placed: its zone <zone> already holds
<other> (the game keeps one location per zone).` or `The start position override was NOT applied: ...`. *Fix:* move the
pin more than 64 m (a zone) from the other site.

**35. A boss in the sea.** *Sample:* `check.py`'s list of pinned sites shows a negative height or the wrong biome.
*Fix:* move the pin to a legal pixel near the intended site.

**36. A compact world in Better Continents 0.9.** *Sample (0.9's log):* `Unknown feature`, and vanilla terrain. *Fix:*
for a world 0.9 users open, `[07 BetterContinents.Misc]` then `Compact Maps = Off`.

**37. Heightmap Alpha does nothing.** *Sample (dump):* `Heightmap alpha: 8-bit heights, the alpha unused (a world made by
an older Better Continents)`, or no alpha line at all. *Fix:* `[02 BetterContinents.Heightmap]` then
`Heightmap Alpha = true`, a heightmap written by `png_extras.py gray-alpha`, and a new world; the dump then says
`Heightmap alpha: full precision, blended with the game's own terrain by the alpha`.

**38. The checkers disagree with a world of another size.** *Fix:* compare default-size worlds, or change the checkers'
constants in a copy (appendix A).

**39. Trees left floating after a `bc` change.** *Sample (console):* `Zone regeneration: resetting 1,204 of 1,500 generated
zones; 296 left alone (...)`. *Fix:* test away from bases and fields; make big height changes before building.

**40. A square of odd water.** *Fix:* Better Continents 0.10 or later; on older versions go 300 m away and back.

**41. A new world played by older rules after 0.9 opened it.** *Fix:* restore the copy made before; keep every machine on
one version.

**42. Huge forest patches.** *Sample:* forests and clearings five times the game's size. *Fix:*
`[04 BetterContinents.Forest]` then `Forest Scale = 0.5`, and a new world.

**43. Trees on black.** *Sample (dump):* `Forestmap multiply 0, add 1`. *Fix:* `Forestmap Multiply = 1` and
`Forestmap Add = 1` under `[04 BetterContinents.Forest]` where black must be a clearing.

**44. A map refused.** *Sample (log):* `Cannot use texture <file>: it is 20000 x 20000 pixels, and the largest map Better
Continents reads is 16384 x 16384. Scale it down (...)`. *Fix:* scale the map to 16,384 px or less, or set
`[07 BetterContinents.Misc]` `Max Map Size = 16384` where the message names that setting.

**45. Gigabytes to read one map.** *Sample (log):* `<file> is a picture of a kind that is read whole (<size> x <size>: <N>
MB at once) ...`. *Fix:* save it as a plain PNG: not interlaced; 8- or 16-bit grey, grey and alpha, 8-bit RGB or RGBA, or a
palette.

**46. Stairs on gentle slopes.** *Sample:* steps of 0.25 m on a slope at Amount 81. *Fix:* the smallest Amount that
holds the highest peak, and fine heights (chapter 11, recipe 4).

**47. Fine heights not used.** *Sample (log):* `Fine heights: heightmap-fine.png was made for another heightmap.png (its
record names CRC-32 <A>; this one is <B>). If heightmap.png was edited, make heightmap-fine.png again or delete it.`
*Fix:* make the pair last, `python3 fine_ref.py write ...`, and check with `python3 fine_ref.py check <folder>`.

**48. A fine-heights world opened by 0.10.0 to 0.10.2.** *Sample (their log):* `Failed to load settings from <file>: a map
saved in format 2, which this version of Better Continents cannot read`, and vanilla terrain. *Fix:* 0.10.3 or later.

**49. Two of every chest.** *Sample (an older version's log):* `Unknown feature: 68`. *Fix:* restore the backup; never
open a wide world with an older version.

**50. High ground without the high-world rules.** *Sample (log, High Terrain Off):* `High terrain: High Terrain is Off for
this world, whose heightmap is read at Heightmap Amount <A> (...): the game's own height rules stand, so there is no grass
above 500 m, ...`. *Fix:* `[02 BetterContinents.Heightmap]` then `High Terrain = Auto` (or `On` for a world read at 5 or
less with ground above 500 m), a new world, and 0.10.3 or later.

**51. Mountains twice as high as drawn.** *Sample (dump):* no `Heightmap overrides ALL` line. *Fix:*
`[02 BetterContinents.Heightmap]` then `Heightmap Override All = true`.

**52. Snowy mountains and soil-less farms far from the north.** The game's terrain shader; no fix up to 0.11.1: lay out a big
world knowing where the circle is. Since 0.11.2 `Pole Shader Swap (experimental)` moves the circle with the world's own World
Size (chapter 14, part 5); it is experimental, off by default, and set on each player's machine.

**53. "Please wait" for half a minute.** *Sample (log):* `New world <name>: making its settings from 'From Config' while
the game goes on`, then `New world <name>: its settings are ready, in <N> s`. *Fix:* none; tell the human first.

**54. The red sea in the wrong place.** *Fix:* Better Continents 0.10.3 or later (per pixel since 0.10.5), and heat drawn
over all the sea that should be red.

**55. Boats rocking on calm water.** *Fix:* 0.10.5 or later, where drawn and felt follow the world's own Deep North; on one
machine only, trap 71.

**56. A tall world far too low.** *Sample (dump of a world made by 0.10.2 or older):* `Heightmap amount 5, blend 1, add 0,
mask 0` where the config said 81. *Fix:* make it with 0.10.3 or later, and check `Heightmap amount 81` in the dump.

**57. A layer opened by an older version.** *Sample (the older version's log):* `Failed to load the save file. Unknown
feature: 70`. *Fix:* quit without building anything; open the world with 0.10.4 or later. Before a human downgrades, removes the
mod, or lends the world to someone without it: trap 65.

**58. A town file refused.** *Sample (log):* `The baked layer <path> cannot be read (zone 7,8, record 0: a Live record has no
id): the world is made without it. 'bc_bake load' adds a layer to a world later.` *Fix:* `python3 bcp.py check <file>` gives
the same words; fix the compiler (every Live record needs an id), write the file again, and `bc_bake load` it.

**59. Decor on a Live or Seat entry.** *Fix:* a Live entry is a real piece with an id and a Seat a local chair; neither is
scenery. Set flag 32 only on Static and Copy entries.

**60. Real berries in a town.** *Sample (log):* `Baked placements: RaspberryBush is a consumable (a player picks it up or
harvests it): its records are placed once as ordinary objects of the game when a zone generates, never baked, drawn or
protected.` *Fix:* if the human wants them as scenery, flag 32 on their entries (chapter 12). In one test of a town file with
decor, 581 consumable records were still placed as real objects because their entries lacked the flag (VALtima's decor walk,
8 October 2026).

**61. A sunken town.** *Fix:* write `y` and the ground's base as the game's world height; check with `bcp.py check --zone`.

**62. A Live piece made again.** *Sample (the dry run of `bc_bake load`):* `The live pieces would follow: <N> replaced, <M> kept.` where the town did not move
those pieces. *Fix:* a
compiler keeps a table of ids by building and piece, and reuses it.

**63. An orphan.** *Fix:* by design: a player's things are never destroyed. Remove it with `bc_bake orphans destroy items
confirm` only when the human says so.

**64. A missing piece.** *Sample (log):* `none of BFP_Shelf1, piece_chest_warderobe is in this game: those baked pieces are
not drawn`. *Fix:* the right name, or a stand-in.

**65. The mod removed without unbaking.** *Fix:* see the table; say this to a human who asks how to uninstall.

**66. Rename, move, restore.** *Sample (log, 0.10.5, after a rename):* `bc_bake: this world was renamed; its undo files are
still in <folder>.` *Fix:* as every Better Continents world (trap 20). The undo files stay in the folder of the name the world
had when it was made; since 0.10.5 a renamed world finds that folder by its id, and `bc_bake undo` works as before.

**67. Too many sets of values.** *Fix:* a smaller radius, or a box.

**68. `load ... confirm`.** *Sample (0.10.5, `bc_bake load` with no file):* `bc_bake load: a dry run, nothing changes.
'bc_bake load confirm' loads it.` *Fix:* type that line back as it stands. With 0.10.4: `bc_bake load confirm`, or `bc_bake
load <full path> confirm`.

**69 to 71. The sea.** *Sample (`bc_water`):* `Water: the game's own water is drawn: <why>.`, with *why* one of `this world's
sea is the game's`, `Own Water is off`, `another mod has replaced the game's water shader (...)`, `the water shader is not
supported on this graphics device`. *Fix:* chapter 13, part 1.

**72. A lake world in an older version.** *Sample (the older version's log):* `Unknown feature: 72`. *Fix:* quit without
building anything; open the world with 0.10.5 or later.

**73 to 75. A lake that is not what was meant.** *Sample (log):* `Lakes: lake '<name>': its point (<x>, <z>) is dry: ground
<g> m, level <l> m`, or `Lakes: <path>: line 6: 4 fields where a lake has 9 (name;x;z;level;minX;minZ;maxX;maxZ;depth): left
out`. *Fix:* `python3 lakekit.py check-lakes lakes.txt --heights <grid.npy> --half-width <m>` before the world is made.

**76 and 77. Clearing that did not clear.** *Fix:* a new world; paint the ground the mask clears.

**78. Tarn installed.** *Fix:* remove Tarn; nothing is lost.

**79 and 80. A mask refused or misplaced.** *Fix:* `python3 lakekit.py check-mask clearmask.bin <x> <z>` on a road point and a
point beside it.

**81. `genloc`.** *Sample (real):* `Genloc: starting. 33 location(s) now: 33 placed (kept, with every zone that is generated), 0
not placed ...`, then `Genloc: done in 23.5 s: 33 -> 12315 location(s), ...`. *Fix:* `bc genloc`; stay until `done`.

**82 to 85. Zone and location commands.** *Sample:* `bc regen does not know 'biom='. bc regen [dry] [biome=<names>] ...`,
or `bc regen: the Debug Reset Command setting holds a console command ('zones_reset start'), which 'bc regen' runs, and a console
command takes no filters. Empty that setting to use them.` *Fix:* the words and the order of chapter 6 (`dry` first).

**86 and 87. Jere Kuusela's mods.** *Sample (log):* `"Expand World Data" 1.79 detected. Applying compatibility: size yes, biome names
yes, lava and terrain yes, minimap height yes.` (a *no* is the part that does not work); `Sectors: this new world reaches <m> m, and
Expand World Size's save grid (<n> zones a side) files its objects, so it is not made with wide sectors.` *Fix:* as the table says.

**88. The editor round trip.** *Fix:* chapter 9.

**89. The compatibility patch missing or off.** *Sample (real, the lab's dedicated server on Valheim 1.0.30):* `` [Info   :BetterContinents.Compat] Better
Continents: SoftReference<T>.Name (renamed `name` in 1.0.30): get_Name added (forwards to get_name) ``, and for a mod that needs it `Better Continents:
Jotunn 2.30.2.0 (ValheimModding-Jotunn) calls the removed members at 3 call site(s) in 2 method(s): the shims make them run on Valheim 1.0.30.` With the
switch off the line is (the form, written from the source) `Better Continents: 'Mod Compatibility For Valheim 1.0.30' is off: the game's assemblies stay as they are.`
*Fix:* as the table says.

**90. A refused client.** *Sample (the server's log):* `BiomeUpgrade: refused <name> (<id>): this world has an upgrade state (<biome>,
<mode>) and the client has no upgrade core (it needs Better Continents 0.11.0 or newer).` *Fix:* the client's version.

**91 to 94. The words of the upgrade.** *Sample (the form):* `biomeupgrade confirm REFUSED: <n> boss/vegvisir location(s) would land in the new
region (<names>). Nothing was written. Add the word 'force' to remove them anyway.`; `biomeupgrade confirm ABORTED: <n> zone(s) touching the
new region were generated while planning (players are exploring). Nothing was written; run confirm again.`; `RESULT FAIL: the biome is not
running in this world yet (mode Off): confirm the upgrade and restart first. Nothing was changed.` *Fix:* the order of chapter 14, part 3.

**95 and 96. Versions and poles.** *Fix:* chapter 14.

> **Trap:** The one that repeats: staging while the game runs (3). It is silent, it looks like a
> generator bug, and it wastes a world. The staging script's refusal is the guard; do not work around
> it.
