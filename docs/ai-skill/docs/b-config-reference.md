---
title: Config reference, generated from the mod
---

# Config reference, generated from the mod

This page is written by `make_b_config.py` from three files of Better Continents' own source,
`SettingsSchema.cs` (every setting, declared once), `BetterContinents.MapKinds.cs` (the image maps) and
`Legends.cs` (how each legend reads), plus the `bc` console's command table in `DebugUtils*.cs`. It is
regenerated, never edited: when the mod's settings change, run the script again and rebuild the PDF.
Generated from commit 5050f23 (with uncommitted changes to the schema) of the mod's source: 104 settings in 14 sections.

The sections are `[NN BetterContinents.Group]` in `BepInEx/config/BetterContinents.cfg`. The number is part of the
section's name; sections are never reordered or renamed, and a new one only ever goes last. Every key in this
page is written as the config file spells it, spaces and capitals included.

## Scope: who reads a setting, and when

* **World.** A default for NEW worlds: baked into a world's settings when the world is created (From Config, an import, a Directory's export.cfg) and never read again for that world. Override version is the exception among the world settings: it is read at every save and every join.
* **Live.** Applies while the game runs (LiveConfig): the export HUD and gate, the export defaults, the transfer rate. Also what a machine that runs a world decides for itself, when a world is made and when it loads (Wide Sectors); never part of a world, an export or an import.
* **Local.** This game's own bookkeeping and debug switches: never part of a world, an export or an import.

A setting with a **console** entry can be changed in a loaded world with `bc <group> <name> <value>` (the `bc` commands
are cheat commands and run on the host; Debug Mode switches cheats on when you spawn). `bc <group> <name>` alone prints
the current value, `bc <group> help` lists the group. The console takes the same range as the config, and a few
settings a range of their own. What a console change redoes depends on the setting:

* **Regenerate.** Everything that reads the settings: noise, patches, the minimap, the alt-biome grid and the zones.
* **Precision.** Biome precision: how zones sample the biomes, not the biomes - patches and the zones only.
* **HeightmapDecode.** Heightmap Alpha: how the heightmap is read - decode it again, then everything Regenerate redoes.

## [00 BetterContinents.Debug]

| Setting | Value | What it does |
|---|---|---|
| **Enabled**<br>world | `bool`<br>default `true` | Whether this mod is enabled |
| **Debug Mode**<br>local | `bool`<br>default `false` | For editing a world's settings live with the bc commands. In a world that uses Better Continents, on the machine that runs it (single player or the host), it turns devcommands on when you spawn, shows "Better Continents Debug Mode Enabled!" at the top left, and adds a Better Continents button to the Esc menu and the large map that opens the settings window (Alt+F8 there does the same). Leave it off for a world you play. |
| **Debug Reset Command**<br>local | `string`<br>default `(empty)` | Empty (the default): Better Continents regenerates the zones itself after a change made with the bc commands and on 'bc regen'. Every generated zone is reset, and generates again with the current settings when somebody comes near, except zones within one zone of something a player built or worked on (a field, a path, levelled ground), a tombstone, a player connected from another machine (as far as their game keeps zones loaded around them), or you inside a dungeon. A location that reaches into one of those zones is kept whole. Players, what players built, tombstones and tamed animals are never removed. A console command written here (for example zones_reset start) runs instead. |
| **Override version**<br>world | `string`<br>default `(empty)` | Empty (the default): every world is saved in its own settings version (one older than 11 as 11), and a new world gets the newest (12, made by 0.10). A number here saves every world in that version instead, and a new world made From Config gets it when it is 11 or more: 11 makes worlds as Better Continents 0.9 did. For testing only: a world saved in an older version than its own loses what its version added. |
| **Directory**<br>world | `string`<br>default `(empty)` | A folder of maps, each loaded by its standard name: heightmap.png, biomemap.png, terrainmap.png, locationmap.png, roughmap.png, forestmap.png, heatmap.png, coldmap.png, paintmap.png, lavamap.png, mossmap.png, vegetationmap.png, spawnmap.png, altbiomemap.png (and the legends beside them), and lakes.txt and clearmask.bin (a world's lakes and its mask of ground kept free of trees, rocks and bushes, in Tarn's formats; tarn-lakes.txt and tarn-clear.bin are taken when those are missing). When it is set, the map file settings are not used. A folder with an export.cfg in it (a world export) also brings the settings in that file, which win over this one. |

## [01 BetterContinents.Global]

| Setting | Value | What it does |
|---|---|---|
| **Skip Default Locations**<br>console `bc g skipdefaultlocations`, world | `bool`<br>default `false` | Skips the default location placement. Spawn temple and location map are still placed. |
| **Continent Size**<br>console `bc g cs`, world | `float`<br>default `0.5`<br>range 0 to 1 | Continent size |
| **World Size**<br>console `bc g worldsize`, world | `float`<br>default `10,000`<br>console range 0 to 1,000,000 | The world's radius in metres (vanilla 10000). A new world is made to its size: its maps span World Size + Edge Size, and its alt-biome grid, locations, the game's own biome bands, Ashlands, Deep North, lakes and rivers, and the minimap follow it. A world made by an older Better Continents keeps vanilla's 21000 m, and World Size only moves its edge. Expand World Size, when installed, sets the world's size and lays it out itself. |
| **Edge Size**<br>console `bc g edgesize`, world | `float`<br>default `500`<br>console range 0 to 1,000,000 | How far the world's edge reaches past World Size, in metres (vanilla 500). On a new world the land drops away over it. |
| **Sea Level Adjustment**<br>console `bc g sl`, world | `float`<br>default `0.5`<br>range 0 to 1 | Modify sea level, which changes the land:sea ratio |
| **Ashlands Gap**<br>console `bc g ag`, world | `bool`<br>default `false` | Whether to add the Ashlands ocean gap (usually custom maps don't need this) |
| **Deep North Gap**<br>console `bc g ng`, world | `bool`<br>default `false` | Whether to add the Deep North ocean gap (usually custom maps don't need this) |
| **Rivers**<br>console `bc g r`, world | `bool`<br>default `true` | Whether rivers should be enabled or not |
| **Map Edge Drop-off**<br>console `bc g me`, world | `bool`<br>default `true` | Whether the map should drop off at the edges or not (consequences unknown!) |
| **Mountains Allowed At Center**<br>console `bc g mc`, world | `bool`<br>default `false` | Whether the map should allow mountains to occur at the map center (if you have default spawn then you should keep this unchecked) |
| **Mountain Noise**<br>console `bc g mn`, world | `float`<br>default `1`<br>range 0 to 5 | Procedural noise scale added to Mountain biomes even with Heightmap Override All enabled (0 = perfectly flat to heightmap, 1 = Valheim's natural alpine fractal ridges, couloirs and jaggedness). Lowlands, towns and shores remain 100% faithful to the heightmap. |
| **Mistlands Noise**<br>console `bc g msn`, world | `float`<br>default `1`<br>range 0 to 5 | Procedural crag and stepped terrace noise scale added to Mistlands biomes with Heightmap Override All enabled (0 = flat to heightmap, 1 = Valheim's natural stepped crags). |
| **Ashlands Water**<br>console `bc g aw`, world | `bool`<br>default `true` | Whether the Ashlands water color follows the world's hot sea rather than vanilla's hardcoded south circle |
| **Deep North Water**<br>console `bc g dnw`, world | `bool`<br>default `true` | Whether Deep North calm sea follows the world's custom Deep North biome or cold map rather than vanilla's hardcoded north circle |

## [02 BetterContinents.Heightmap]

| Setting | Value | What it does |
|---|---|---|
| **Heightmap File**<br>world | `string`<br>default `(empty)` | Path to a heightmap: a square image, 16-bit grey for smooth slopes, white highest (see Heightmap Amount). A heightmap-fine.png beside it (8-bit grey, the same size) adds finer steps. Not used when Directory is set: its heightmap.png is used. |
| **Heightmap Amount**<br>console `bc h am`, world | `float`<br>default `1`<br>range 0 to 81 | Multiplier of the heightmap's values. With Sea Level Adjustment 0.5, Heightmap Amount 1 (the default) gives heights of -30 m to 170 m (the sea is at 30 m) and clips vanilla's highest mountains; 2 gives -30 m to 370 m and keeps them all; 81, the most, gives -30 m to 16,170 m. A world whose heightmap is read at an amount above 5, the most older versions allowed, is also given Better Continents' fixes for the height rules the game assumes (what counts as inside a dungeon, where the ground and the grass are looked for, how high plants, creatures and locations may be, which heights the creatures can walk). A world export records the amount its heightmap was made for. At 81 one step of a 16-bit heightmap is 25 cm high: a heightmap-fine.png beside it makes the steps finer. |
| **Heightmap Blend**<br>console `bc h bl`, world | `float`<br>default `1`<br>range 0 to 1 | How strongly to blend the heightmap file into the final result |
| **Heightmap Add**<br>console `bc h ad`, world | `float`<br>default `0`<br>range -1 to 1 | How strongly to add the heightmap file to the final result (usually you want to blend it instead) |
| **Heightmap Mask**<br>console `bc h ma`, world | `float`<br>default `0`<br>range 0 to 1 | How strongly to apply the heightmap as a mask on normal height generation (i.e. it limits maximum height to the height of the mask) |
| **Heightmap Override All**<br>console `bc h ov`, world | `bool`<br>default `true` | All other aspects of the height calculation will be disabled, so the world will perfectly conform to your heightmap. With it off, the game's own biome heights are made over the heightmap's, and the Mountain biome doubles what is over 80 m: a peak of 1,000 m in the heightmap is about 1,900 m high |
| **Heightmap Alpha**<br>console `bc h alpha`, world | `bool`<br>default `false` | Enables alpha channel for the heightmap file to blend vanilla generation with the heightmap. A new world reads the heightmap at full precision and blends it by its alpha: where a pixel is transparent, the game's own terrain shows. A world made by an older Better Continents keeps reading the heightmap at 8 bits, without the blend. |
| **Roughmap File**<br>world | `string`<br>default `(empty)` | Path to a roughmap: a square grey image of where the biomes' own rough ground shows through the heightmap (white) and where the heightmap stays smooth (black). Only used with Heightmap Override All off. Not used when Directory is set: its roughmap.png is used. |
| **Roughmap Blend**<br>console `bc r bl`, world | `float`<br>default `1`<br>range 0 to 1 | How strongly to apply the roughmap file |
| **High Terrain**<br>console `bc h ht`, world | one of Auto = 0, On = 1, Off = 2<br>default `Auto` | Whether Better Continents adjusts the game's own rules for high ground. Those rules assume land under about 400 m: what counts as inside a dungeon (anything above 3,000 m), where the ground is looked for from, how high grass, plants, creatures and locations may stand, which ground creatures in dungeons can walk, the Valkyrie's flight height, random events, and the Deep North weather test. Auto (the default): a world whose heightmap is read at a Heightmap Amount above 5 gets the adjustments, and every other world keeps the game's own rules. On: every Better Continents world gets them, whatever its heights. Off: none does, whatever Heightmap Amount is. Off costs a world with high ground: no grass above 500 m, no plants, creatures or locations above about 1,000 m, no terrain, weather or building above 3,000 m (the game takes it for the inside of a dungeon), and no ground found above 6,000 m. A new world takes this setting when it is made (From Config, bc_import, or a Directory's export.cfg) and keeps it; 'bc h ht' changes it in a world that is running (Debug Mode) |

## [03 BetterContinents.Biomemap]

| Setting | Value | What it does |
|---|---|---|
| **Biomemap File**<br>world | `string`<br>default `(empty)` | Path to a biome map: a square image with a colour per biome, named by the legend beside it (biomemap.txt, 'Biome: colour' lines, written with the default colours when missing). Not used when Directory is set: its biomemap.png is used. |
| **Biome precision**<br>console `bc b p`, world | `int`<br>default `0`<br>range 0 to 31 | How closely the ground follows the biome borders inside each 64 m terrain zone (ground textures, grass, vegetation and spawn points). 0 = vanilla: a zone takes its biomes from its 4 corners, so the borders follow the 64 m zone grid. 1 to 5 split every zone into (N + 1) x (N + 1) cells, with a corner every 32, 21, 16, 13 or 11 m; a new world goes on up to 31 (a corner every 2 m), and an older one stops at 5. Works with or without a biomemap, and terrain heights do not change |
| **Terrainmap file**<br>world | `string`<br>default `(empty)` | Path to a terrain map: a square image of the ground colour, named by its legend (terrainmap.txt, 'Ground: colour' lines). Not used when Directory is set: its terrainmap.png is used. |

## [04 BetterContinents.Forest]

| Setting | Value | What it does |
|---|---|---|
| **Forest Scale**<br>console `bc fo sc`, world | `float`<br>default `0.5`<br>range 0 to 10 | Size of the game's own forest and clearing patches (a forestmap is not scaled). 0.5 (the default) is the game's own size, 0 about a third of it, 1 about five times larger. Keep it within 0 to 1: near 1.15 the game's own forest is the same everywhere, and above that the patches shrink again. |
| **Forest Amount**<br>console `bc fo am`, world | `float`<br>default `0.5`<br>range 0 to 1 | Adjusts how much forest there is, relative to clearings |
| **Forest Factor Overrides All Trees**<br>console `bc fo ffo`, world | `bool`<br>default `false` | Trees in all biomes will be affected by forest factor (both procedural and from forestmap) |
| **Forestmap File**<br>world | `string`<br>default `(empty)` | Path to a forest map: a square grey image, white for more forest, combined with the game's own forest by Forestmap Multiply and Forestmap Add. Not used when Directory is set: its forestmap.png is used. |
| **Forestmap Multiply**<br>console `bc fo mu`, world | `float`<br>default `1`<br>range 0 to 1 | How strongly to scale the vanilla forest factor by the forestmap |
| **Forestmap Add**<br>console `bc fo add`, world | `float`<br>default `1`<br>range 0 to 1 | How strongly to add the forestmap directly to the vanilla forest factor |

## [05 BetterContinents.StartPosition]

| Setting | Value | What it does |
|---|---|---|
| **Override Start Position**<br>console `bc st os`, world | `bool`<br>default `false` | Whether to override the start position using the values provided (warning: will disable all validation of the position) |
| **Start Position X**<br>console `bc st x`, world | `float`<br>default `0`<br>range -1,000,000 to 1,000,000 | Start position override X value, in metres from the world's centre (vanilla's world reaches 10500 either way) |
| **Start Position Y**<br>console `bc st y`, world | `float`<br>default `0`<br>range -1,000,000 to 1,000,000 | Start position override Y value, in metres from the world's centre (vanilla's world reaches 10500 either way) |

## [06 BetterContinents.Maps]

| Setting | Value | What it does |
|---|---|---|
| **Locationmap File**<br>world | `string`<br>default `(empty)` | Path to a location map: a square image, black with one dot of colour per location, named by its legend (locationmap.txt, 'Location: colour' lines). Not used when Directory is set: its locationmap.png is used. |
| **Spawnmap File**<br>world | `string`<br>default `(empty)` | Path to a spawn map: a square image of which creatures may spawn where, named by its legend (spawnmap.txt, 'r,g,b,a: +Creature, -Creature' lines; white stops every spawner). Not used when Directory is set: its spawnmap.png is used. |
| **Vegetationmap File**<br>world | `string`<br>default `(empty)` | Path to a vegetation map: a square image of which plants may grow where, named by its legend (vegetationmap.txt, 'r,g,b,a: +Plant, -Plant' lines). Not used when Directory is set: its vegetationmap.png is used. |
| **Paintmap File**<br>world | `string`<br>default `(empty)` | Path to a paint map: a square image of the ground paint (the terrain mask colour), each colour as it is or as paintmap.txt maps it ('mask colour: image colour' lines). Not used when Directory is set: its paintmap.png is used. |
| **Lavamap File**<br>world | `string`<br>default `(empty)` | Path to a lava map: a square grey image of where the Ashlands ground is lava (white). Not used when Directory is set: its lavamap.png is used. |
| **Mossmap File**<br>world | `string`<br>default `(empty)` | Path to a moss map: a square grey image of the Mistlands ground cover. Not used when Directory is set: its mossmap.png is used. |
| **Heatmap File**<br>world | `string`<br>default `(empty)` | Path to a heat map: a square grey image of the Ashlands heat, which decides where the Ashlands' weather and lava and ship damage are (anything above black). Not used when Directory is set: its heatmap.png is used. |
| **Heatmap Scale**<br>console `bc heat sc`, world | `float`<br>default `10`<br>range 0 to 100 | Multiplies the heat map (white = this value). Most heat effects cap at 1; 10 covers the game's whole Ashlands ocean gradient |
| **Location Exclusion Mask**<br>world | `string`<br>default `(empty)` | Path to a location exclusion mask image (no_spawns_mask.png): white (or non-black) pixels prevent default random locations (crypts, dungeons, camps) from spawning in those areas. Keeps towns, roads, docks, and monuments clean while preserving natural location distribution elsewhere in the world. Not used when Directory is set: its no_spawns_mask.png is used. |
| **Coldmap File**<br>world | `string`<br>default `(empty)` | Path to a cold map: a square grey image of Deep North cold, which decides where Deep North weather, freezing, and calm sea are (anything above black). Not used when Directory is set: its coldmap.png is used. |
| **Coldmap Scale**<br>console `bc cold sc`, world | `float`<br>default `10`<br>range 0 to 100 | Multiplies the cold map (white = this value). Most cold effects cap at 1; 10 covers the full cold gradient |

## [07 BetterContinents.Misc]

| Setting | Value | What it does |
|---|---|---|
| **NexusID**<br>local, hidden in configuration managers | `int`<br>default `446` | (no description in the config) |
| **SelectedPreset**<br>local, hidden in configuration managers | `string`<br>default `Disabled` | (no description in the config) |
| **Settings Transfer Rate**<br>live | one of Vanilla, KB256, KB384, KB512, KB768, MB1, MB1_5, MB3, Unlimited<br>default `KB512` | How fast this machine (the host, or a dedicated server) may push a joining player's Better Continents settings and images over their Steam connection. Valheim pins every connection to about 150 KB/s, so a large world can take over a minute to join; Vanilla leaves that rate untouched; KB256, KB384, KB512, KB768, MB1, MB1_5 and MB3 set that one connection to that fixed rate for the transfer only, then restore Valheim's own; Unlimited sets 100 MB/s (the transfer itself moves about 4 MB/s at most). Steam sends at exactly the rate set, with no congestion control, so pick one the server's upload can carry. The server's value is used; a client's own value has no effect. No effect on PlayFab (crossplay) connections, whose send rate cannot be changed. |
| **Compact Maps**<br>world | one of Auto, On, Off<br>default `Auto` | Whether a new world keeps its maps compressed in memory, in tiles of 128 x 128 pixels that are decoded when the world first reads them (Map Memory), and saves and sends them compressed: a far smaller world file, and far less memory, for a world of large maps. Every map reads exactly as it would without. Auto (the default): a new world is compact when any of its maps is more than 8192 pixels across (as pictures such maps take gigabytes of memory, and hundreds of megabytes in the world file and in what every joining player is sent) or when its heightmap has fine heights (a heightmap-fine.png beside it), and keeps its maps as pictures otherwise. On: every new world is compact. Off: no new world is compact, not even one of 16384 pixel maps, and a heightmap-fine.png is not read. Read only when a world is made (From Config, bc_import, or a Directory's export.cfg) with the newest settings version; a world keeps it for good. Better Continents 0.9 cannot read a compact world, and would generate its terrain as vanilla. An older config's true and false read as On and Auto |
| **Map Memory**<br>live | `int`<br>default `512`<br>range 64 to 65,536 | For a world made with Compact Maps: how many megabytes this machine lets the decoded tiles of its maps take. Past this, the tiles read least recently are dropped, and decoded again when read again. 512 holds every tile of a world's maps up to about 8192 pixels across, so each is decoded once; the tiles of a world of 16384 pixel maps are more than that (a heightmap's are 537 MB decoded), and what players read across the whole world is decoded again when it was dropped; a server short of memory can use less (each player's surroundings take about a megabyte). No effect on any other world, which holds its maps decoded. Applies at once |
| **Config Version**<br>local, hidden in configuration managers | `int`<br>default `0` | Which of Migrate's one-time changes this file has had; 0 = none (a file written before the unifying refactor, or a new one). |
| **Max Map Size**<br>live | `int`<br>default `16,384`<br>choices 4096, 8192, 16384 | The largest map, in pixels across, that this machine reads from a picture file: 4096, 8192 or 16384. A bigger picture is refused before it is read, with a line in the log, and the world is made without that map. A world's own maps, saved with it, are never refused. Making a world from five 16384 pixel maps takes about 1.8 GB of memory (such a world is saved compact), so a machine short of memory can stop at 8192 or 4096. Applies the next time a map is read |
| **Wide Sectors**<br>live | one of Auto, On, Off<br>default `Auto` | Whether a world that reaches past the game's own sectors (its World Size + Edge Size is past 16,350 m) gets a sector and save chunks of its own for every zone out to 65.5 km, where the game gives everything beyond 16.35 km one shared sector (every player who comes near any of it is sent all of it, and it is saved as one chunk). Auto (the default): a new world past 16,350 m is made with wide sectors, and an existing world keeps the sectors it has. On: as Auto, and an existing world past 16,350 m that still has the game's sectors is converted when it loads. The conversion goes one way: the game saves a copy of the old save first, and a Better Continents without wide sectors (or the game alone) must not save the world afterwards, or it writes objects twice. Off: a new world gets the game's sectors whatever its size (objects past 16.35 km then share one sector, past 22.1 km some of them collide with the game's portal file, and past 32.7 km the game saves each zone's spawner at 20 km); a world already made or saved with wide sectors stays wide. Read by the machine that runs the world (single player, the host or a dedicated server), when a world is made and when it loads; a joining player's game follows the world's own settings. A world of 16,350 m or less is never touched. Where Expand World Size's own save grid is wider than the game's (Expand World Size 1.44 and later, for a world past 16,384 m), that grid files the world's objects and Wide Sectors stays out of its way: a new world is not made wide, and a save made with wide sectors is not loaded while that grid is in use |
| **Upgrade World Radius**<br>live | `bool`<br>default `false` | Whether the Upgrade World mod, when it is installed, is told this world's size: its "World radius" setting (default 10500 m, the game's own world) is raised to cover this world's World Size + Edge Size, rounded up to a whole zone, so that its commands (zones_reset, zones_generate, locations_add, biomes_count, world_reset, upgrade) reach the outer ring of a world past 10,500 m. It is never lowered. Off (the default): Upgrade World's setting is left as it is, and the log says once, on a world it does not cover, that this setting exists. The value is written to upgrade_world.cfg by Upgrade World. Applies when a world loads |
| **Mod Compatibility For Valheim 1.0.30**<br>live | `bool`<br>default `true` | On by default. Valheim 1.0.30 removed two members that mods built for 1.0.21 call (SoftReference&lt;T>.Name and BinarySearchDictionary&lt;K,V>.SetValue): a mod that does fails with MissingMethodException the first time such a method runs (for example Jotunn 2.30.2 and The Wastes 0.0.1). The small preloader patcher in BepInEx/patchers/BetterContinents.Compat.dll gives the game's assemblies those two members back, in memory only (no game file is written), and only where they are missing, so a game or a mod that no longer needs them is left alone. It is read from this file as text when the game STARTS: change it, then restart. Off: the game's assemblies stay as they are. |

## [08 BetterContinents.AltBiomes]

| Setting | Value | What it does |
|---|---|---|
| **Altbiomemap File**<br>world | `string`<br>default `(empty)` | Path to an alt-biome map (altbiomemap.png). It plants Valheim 1.0 alt biomes with colours, the way the biome map plants biomes; the legend beside it (altbiomemap.txt, written with a default colour per alt biome when missing) says which colour plants what. Black and transparent pixels are left to the game. |
| **Mode**<br>world | `string`<br>default `Random`<br>choices Random, PlantedOnly, Off | Random = the game's random alt-biome placement on unplanted land (tuned by the values below) plus every planted region; PlantedOnly = only planted regions; Off = no alt biomes at all, planted ones included |
| **Grid**<br>world | `string`<br>default `WorldEdge`<br>choices WorldEdge, Vanilla | WorldEdge = alt biomes and biome-based location candidates stop at the edge of the world (World Size + Edge Size) when it is smaller than vanilla's 10500 m; Vanilla = always sample the vanilla 10500 m disc. No effect on a world laid out to its World Size (made since 0.10 without Expand World Size), whose grid covers the world. |
| **Fixed Seed**<br>world | `string`<br>default `(empty)` | Seed for the game's random alt-biome placement. Empty = the world seed (vanilla). A number, or any text, gives the same random alt-biome layout for this map whatever the world seed is |
| **Chance Multiplier**<br>world | `float`<br>default `1`<br>range 0 to 10 | Multiplies every alt biome's random placement chance (vanilla 0.2, Dark Meadows 0.5) |
| **Amount Multiplier**<br>world | `float`<br>default `1`<br>range 0 to 10 | Multiplies every alt biome's minimum and maximum number of regions |
| **Region Size Scale**<br>world | `float`<br>default `1`<br>range 0.1 to 50 | Multiplies every alt biome's region size window (edge length). Vanilla only gives alt biomes to regions roughly 0.1-2.4 km across; hand-drawn maps with big regions usually need 2-10 |
| **Distance Scale**<br>world | `float`<br>default `1`<br>range 0 to 10 | Multiplies every alt biome's minimum distance from the world centre (vanilla 500-2000 m) and its world bounds |
| **Min Sector Thickness**<br>world | `float`<br>default `0`<br>range 0 to 20 | Regions thinner than this (area / edge length, in 12 m cells) never get a random alt biome. 0 = vanilla. 2 filters the slivers an anti-aliased biome map leaves along its borders |
| **Mean Sector Height**<br>world | `bool`<br>default `false` | Measure a region's average height as the mean over the whole region instead of vanilla's (lowest + highest) / 2 of its border. Helps maps whose biome paint runs out into the sea: the border is then under water and vanilla's measure sinks below the 30 m every alt biome requires |
| **Fix Neighbour Check**<br>world | `bool`<br>default `false` | Use a corrected version of vanilla's require/not-neighbour test (broken in vanilla; no vanilla alt biome uses it, modded ones may) |
| **Overrides**<br>world | `string`<br>default `(empty)` | Per alt biome overrides of the game's random placement: 'Name: key=value, key=value; Other Name: key=value'. A name may contain \* wildcards ('\*Mistlands'); '\*' alone applies to all. An exact name wins over a wildcard pattern, and a pattern over '\*', field by field. Keys: enabled, chance, min, max, mindist, minedge, maxedge, minheight, maxheight, ignorebounds. 'Fortress Mountain: enabled=false' keeps the game from placing Fortress Mountain at random; planted Fortress Mountain still works |

## [09 BetterContinents.Export]

| Setting | Value | What it does |
|---|---|---|
| **Hud**<br>live | `bool`<br>default `false` | Shows the world export HUD in game: a status box (Hud Hotkey) and a window (Window Hotkey) with an Export tab (the maps, their options, Start and Cancel), an Import tab (your exports, made into New World presets) and a Baking tab (bake what players built into the world, undo, unbake). Applies at once. On a client connected to a server that runs Better Continents 0.9.0 or later, the server's value is used instead |
| **Allow Export**<br>live | `bool`<br>default `true` | Whether players connected to this server may export the world (bc_export, and Start in the export HUD). The machine that runs the world always may: single player, the host, and a dedicated server's own console (where an admin's 'bc_export server' runs). Applies at once, also to connected players. On a client, the server's value is used instead of this one |
| **Hud Hotkey**<br>live | a Unity key (None = no key)<br>default `F9` | Shows or hides the export HUD's status box (with no Shift, Ctrl or Alt held). None = no key |
| **Window Hotkey**<br>live | a Unity key (None = no key)<br>default `F7` | Opens or closes the export, import and baking window, which frees the mouse while it is open (with no Shift, Ctrl or Alt held). None = no key |
| **Default Size**<br>live | `int`<br>default `4096`<br>range 128 to 16,384 | Pixels per side of an export when bc_export is given no size, and the export window's first choice. 2048 and up keep the alt-biome map exact; 16384 is the largest, and every player joining a world built from the maps downloads them |
| **Default Heightmap Amount**<br>live | `float`<br>default `1`<br>range 0.01 to 81 | The Heightmap Amount an export encodes its heights for, unless bc_export or the window says otherwise; export.cfg records it, so the import always reads the heights at the amount they were written for. 1 is Better Continents' default everywhere: with Sea Level 0.5 it spans -30 m to 170 m and clips higher ground (the export says how many pixels); 2 spans -30 m to 370 m and keeps every vanilla mountain; the largest, 81, spans -30 m to 16,170 m in steps of a quarter of a metre |
| **Default Sea Level**<br>live | `float`<br>default `0.5`<br>range 0 to 1 | The Sea Level Adjustment an export encodes its heights for, unless bc_export or the window says otherwise |
| **Largest Size**<br>live | `int`<br>default `16,384`<br>choices 4096, 8192, 16384 | The largest export, in pixels a side, that this machine makes: the export window offers sizes up to it, bc_export refuses bigger ones, and a larger Default Size is used as this. 4096, 8192 or 16384. A 16384 px export takes a dedicated server about three minutes, and every player joining a world built from it downloads its maps |

## [10 BetterContinents.BakedPlacements]

| Setting | Value | What it does |
|---|---|---|
| **Draw Distance**<br>live | `int`<br>default `4`<br>range 1 to 8 | How many zones (64 m each) around the camera baked buildings are drawn: 4 is a block of 9 x 9 zones, which is what a town's buildings reach. Applies at once |
| **Draw Scale**<br>live | `float`<br>default `1.5`<br>range 0.5 to 4 | How far baked pieces are drawn, as a multiple of where the game culls the same piece (which follows your level of detail setting: about 140 m for a stone wall on High). 1 is the game's own; more shows more of a town from afar, at the cost of frame rate. Applies at once |
| **Detail Scale**<br>live | `float`<br>default `1`<br>range 0.5 to 4 | How far baked pieces keep their full detail, as a multiple of where the game switches the same piece to its simpler model (about 30 m for a stone wall on High). Applies at once |
| **Shadows**<br>live | one of Near, All, Off<br>default `All` | Which baked pieces cast shadows. Near: the pieces in full detail cast them and the simpler models farther out do not. All: both cast, as the game's own pieces do. Off: none cast. Every baked piece receives shadows. Applies at once |
| **Light Distance**<br>live | `float`<br>default `90`<br>range 0 to 200 | How far from you (metres) a baked world's wall torches, braziers, fire pits and candles can burn: within it the Light Count nearest are each a real lit copy of its piece; every other one, near or far, is drawn unlit like any baked piece. 0 turns them all off (every one is drawn unlit). Applies at once |
| **Seat Distance**<br>live | `float`<br>default `12`<br>range 0 to 40 | How far from you (metres) a baked world's chairs, benches, stools and thrones are real, so that you can sit on them: within it each has its seat made, a few per frame; farther out it is only drawn. 0 turns the seats off. Applies at once |
| **Light Count**<br>live | `int`<br>default `24`<br>range 0 to 128 | How many of a baked world's wall torches, braziers, fire pits and candles burn at once: the nearest to you within Light Distance, each a real lit copy of its piece with its flames, light and sound; every other one is drawn unlit like any baked piece, so none ever vanishes in the distance. Each burning light costs frame rate (a street of them can halve it), and fewer is faster. 0 = none burns. Applies at once |
| **Light Shadows**<br>live | `int`<br>default `4`<br>range 0 to 32 | How many of a baked world's lit copies (see Light Distance) cast shadows: the nearest to you, which keep their lights' shadows as the piece has them (the game's own point light shadow limit still applies to them); every other copy's light casts none. A shadow from a point light costs memory (12 to 48 MB each), and a graphics mod that allows every light shadows would otherwise give every torch near you one. 0 = no copy casts any. Applies at once |
| **Tints**<br>live | `string`<br>default `(empty)` | Override the colours that a baked layer tints its pieces with: name=r,g,b pairs separated by semicolons, by the tint's name in the layer (a town's clay walls may be plaster, brick, sandstone and marble), for example "plaster=1.65,1.58,1.48; brick=1.25,0.72,0.56". Each colour multiplies the clay's grey texture (1 keeps it). Empty: the layer's own colours. Applies at once |
| **Diagnostics**<br>live | `bool`<br>default `false` | Writes, once for each kind of baked piece, the materials it is drawn with (shader, texture, colour) to the log |

## [11 BetterContinents.Water]

| Setting | Value | What it does |
|---|---|---|
| **Own Water**<br>live | `bool`<br>default `true` | Draws the sea with Better Continents' own water in worlds whose sea is not the game's: waves out to the world's edge, calm only in its own Deep North, and the Ashlands' red where its hot sea is. Off: the game's water, with the red set zone by zone as earlier versions of Better Continents did; boats still float on the world's waves. If this graphics device cannot run Better Continents' water, or another mod has replaced the game's water shader, the game's water is drawn too, and the log says why. A vanilla-size world without maps, and a world that keeps the game's own terrain, always have the game's water. Applies at once |
| **Soft Far Sea**<br>live | `bool`<br>default `true` | With Own Water: the far sea past the loaded zones takes the depth of the sea under it, so that it looks like the near water where they meet (no light and dark strips seen from high up). Off: the far sea is drawn as deep sea everywhere, as the game draws it. Applies at once |

## [12 BetterContinents.Lakes]

| Setting | Value | What it does |
|---|---|---|
| **Lake Depth Scale**<br>world | `float`<br>default `0.5`<br>range 0 to 3 | Experimental (lakes come from the Tarn mod). How deep the game's water shader takes a lake to be, as a share of its real depth, for the lakes of a new world: the game's water colour, foam and wave size all follow depth (full colour and full waves at 10 m), so lower is calmer and greener and higher bluer and rougher. It also sizes the waves that boats and swimmers feel in a lake, so every player of a world shares the one value, which is kept with the world's lakes; 'bc_lake depth' changes it in a running world (the lake set is swapped and sent to the players; no zone is regenerated). 0.5 is the value the lakes of Raven Iron's Tarn were tuned with. A new world takes this when it is made (From Config, bc_import, or a Directory's export.cfg) and keeps it |
| **Lake Build Range**<br>live | `float`<br>default `400`<br>range 150 to 2000 | Experimental (lakes come from the Tarn mod). Lakes within this many metres of you are built (their water and the places you can swim in it), and dropped again 150 m further out. Applies at once |
| **Lake Build Budget**<br>live | `float`<br>default `2`<br>range 0.5 to 20 | Experimental (lakes come from the Tarn mod). Milliseconds a frame that this machine spends making the water objects of lakes. Applies at once |
| **Lake Sound**<br>live | `float`<br>default `0.35`<br>range 0 to 1 | Experimental (lakes come from the Tarn mod). Volume of the water sound near a lake (the game's ocean loop, quieter). 0 = off. Applies at once |
| **Lakes On Map**<br>live | `bool`<br>default `true` | Experimental (lakes come from the Tarn mod). Draws a world's lakes on the large map and the minimap. The map is drawn again when the lakes change; a lake taken out stays on the picture until it is. Applies at once |

## [13 BetterContinents.BiomeUpgrade]

| Setting | Value | What it does |
|---|---|---|
| **Verbose Log**<br>live | `bool`<br>default `false` | Log every state load and save, sync and relabel decision of the biome upgrade core (the hot path itself never logs). |
| **Built-in Wastes Rule**<br>live | `bool`<br>default `true` | Use the upgrade core's own copy of The Wastes' wedge geometry (the two 'wastes' rows of its expand_world_wastes.yaml, in fractions of the world radius) when Expand World Data has a biome named 'wastes' and no mod registered its own rule. On a client the server's setting is used. |
| **Fit Location Windows To The World Radius**<br>live | `bool`<br>default `true` | 'biomeupgrade locations': a location of the new biome whose distance window (m_minDistance/m_maxDistance) cannot reach the new biome's cells is scaled by world radius / 10000 while it is placed (what Expand World Size does when Expand World Data is absent). The original values are restored afterwards. |
| **Fix Poles On Stretched Worlds**<br>live | `bool`<br>default `true` | On a world that Expand World Size stretches (Stretch world other than 1) and that does not use Better Continents, such as New Dawn: the snow paint of the Deep North, the calm sea (felt and drawn), the Ashlands' red sea (drawn) and EnvMan's Ashlands and Deep North weather follow the stretched poles (the ring the biomes use) instead of the game's own circles at real metres. The ground is not touched. Off: every one of them asks the game's circles as Expand World Size leaves them. |
| **Pole Shader Swap (experimental)**<br>live | `bool`<br>default `false` | Experimental, off by default. On a stretched world without Better Continents (the pole fixes' worlds), the game's own shaders draw the Deep North's snow line on trees, rocks, pieces and terrain and the sea's calm and red circles at the unstretched poles: the rings are numbers compiled into them. With this on, Better Continents loads patched COPIES of those shaders, made by Better Continents itself from the game's own files on this machine (nothing of the game's is shipped), on a background thread at the first start, with the rings moved to the world's stretch, and points the game's materials at them while such a world is loaded; any problem keeps the game's own shaders and says so in the log once. The copies are kept in BepInEx/cache/BetterContinents/poleshaders and reused on later starts. Nothing is made on a dedicated server or without a graphics device. (The environment variable BC_POLE_SHADER_DIR names a folder of ready-made copies instead: for testing.) |

## The image maps

Every kind of image map, declared once in `BetterContinents.MapKinds.cs`. A **Directory** loads each map by its
standard file name (and its legend, `<image name>.txt`, beside it); where the Directory is empty the map's own file
setting names it. A world's maps are read once, when the world is created. In a loaded world `bc <group> fn <path>` sets
a map's file (empty switches the map off) and `bc reload <command>` reads the picture and its legend again;
`bc reload all` reloads every map the world has.

| Map | File in a Directory | Config key | Console file | Reload |
|---|---|---|---|---|
| Heightmap | `heightmap.png` | [02 BetterContinents.Heightmap] Heightmap File | `bc h fn` | `bc reload hm` |
| Biomemap | `biomemap.png` | [03 BetterContinents.Biomemap] Biomemap File | `bc b fn` | `bc reload bm` |
| Terrainmap | `terrainmap.png` | [03 BetterContinents.Biomemap] Terrainmap file | `bc terrain fn` | `bc reload terrain` |
| Locationmap | `locationmap.png` | [06 BetterContinents.Maps] Locationmap File | `bc l fn` | `bc reload lm` |
| Roughmap | `roughmap.png` | [02 BetterContinents.Heightmap] Roughmap File | `bc r fn` | `bc reload rm` |
| Flatmap | `flatmap.png` | (none: only a world of an older version has it) |  | `bc reload fm` |
| Forestmap | `forestmap.png` | [04 BetterContinents.Forest] Forestmap File | `bc fo fn` | `bc reload fom` |
| Heatmap | `heatmap.png` | [06 BetterContinents.Maps] Heatmap File | `bc heat fn` | `bc reload heat` |
| Coldmap | `coldmap.png` | [06 BetterContinents.Maps] Coldmap File | `bc cold fn` | `bc reload cold` |
| Paintmap | `paintmap.png` | [06 BetterContinents.Maps] Paintmap File | `bc paint fn` | `bc reload paint` |
| Lavamap | `lavamap.png` | [06 BetterContinents.Maps] Lavamap File | `bc lava fn` | `bc reload lava` |
| Mossmap | `mossmap.png` | [06 BetterContinents.Maps] Mossmap File | `bc moss fn` | `bc reload moss` |
| Vegetationmap | `vegetationmap.png` | [06 BetterContinents.Maps] Vegetationmap File | `bc vegetation fn` | `bc reload vegetation` |
| Spawnmap | `spawnmap.png` | [06 BetterContinents.Maps] Spawnmap File | `bc spawn fn` | `bc reload spawn` |
| Altbiomemap | `altbiomemap.png` | [08 BetterContinents.AltBiomes] Altbiomemap File | `bc ab fn` | `bc reload ab` |

The order a new world reads its maps in: Heightmap, Biomemap, Locationmap, Roughmap, Forestmap, Terrainmap, Paintmap, Lavamap, Mossmap, Vegetationmap, Heatmap, Coldmap, Spawnmap, Altbiomemap.

## How each legend reads

Six kinds of legend file are read in six ways, and every way is frozen: a legend file must load exactly as it did in
earlier versions, quirks included. This is the mod's own account of them (the header comment of `Legends.cs`).

* **Biome** (`biomemap.txt`). The file's lines joined with '|' (so a '|' splits a line too). An entry is "name: colour" with exactly one ':'. Blank lines and '#' comments (after any byte order mark or zero-width space) are skipped. Strict colours. A bad entry is logged, counted and skipped: a vanilla biome with a bad colour keeps its default one, and an unknown name's colour reads as None. A legend with no entry gives the default colours.
* **Location** (`locationmap.txt`). As biome, but the name is everything before the last ':' (Expand World Data's "Name:Alias"), and a name listed twice keeps its last colour.
* **Paint** (`paintmap.txt`). The lines joined with '|'. An entry is "mask: image colour" with exactly one ':'; anything else is skipped without a word (there are no comments: a '#' line with one ':' is an entry). Lenient colours. The first entry for an image colour wins. A broken number throws: read from the file, the whole legend is lost (logged); read from a world's settings, the exception reaches the world's loading.
* **Terrain** (`terrainmap.txt`). As paint, but the mask is a ground name (lower-cased in the player's culture) or a colour, and an empty legend is the default one.
* **Spawn and vegetation** (`spawnmap.txt`, `vegetationmap.txt`). The file's lines. An entry is "colour: entries" with exactly one ':'; blank lines, '#' lines (culture-aware) and lines without exactly one ':' are skipped. Lenient colours; a broken number ends the legend at that line (logged). White is always the first entry, "none". A missing legend is written empty.
* **Alt biome** (`altbiomemap.txt`). The file's text, at "\n" (and "\r\n"). An entry is "names: colour" or "names: at x, z", at the first ':'; '#' starts a comment at the start of a line, or alone after a space. Alt-biome colours. A bad line is logged with its number and skipped; black is reserved for unplanted land; a colour listed again adds its names.

Strict colours (TryParseColor32): a hex colour (ImageSharp's: #RGB, RRGGBB, RRGGBBAA...) or 3 or 4 numbers from 0 to 255, read invariantly; anything else is not a colour.

Lenient colours (ParseRGBA): the same hex, else a warning and transparent black, or 3 or 4 numbers read with byte.Parse in the player's culture, which throws on anything else.

Alt-biome colours (TryParseAltBiomeColour): RRGGBB or RRGGBBAA with an optional '#', or 3 or 4 numbers.

## The default biome legend

What `biomemap.txt` holds when it is missing (`ImageMapBiome.DefaultColors`):

| Biome | Colour | Biome | Colour |
|---|---|---|---|
| None | `000000` | Plains | `FFFF00` |
| Meadows | `00FF00` | Mistlands | `7F7F7F` |
| BlackForest | `007F00` | AshLands | `FF0000` |
| Swamp | `7F7F00` | DeepNorth | `00FFFF` |
| Mountain | `FFFFFF` | Ocean | `0000FF` |

## The `bc` console

The commands of the `bc` tree, which the host of a world can use with cheats on (`bc help`). Each setting with a
console entry above is a value of its group; the tree also has these commands and groups.

| Command | What it is |
|---|---|
| `bc info` | Prints current settings to console |
| `bc reload` | Reloads and reapplies one or more of the image maps |
| `bc locs` | Prints all location spawn instance counts to the console |
| `bc bosses` | Shows pins for bosses, start temple and trader |
| `bc show` | Pins locations matching optional filter on the map |
| `bc hide` | Removes the pins 'bc show' and 'bc bosses' put on the map, those matching the optional filter or, with none, all of them; your own pins stay |
| `bc clouds` | Toggles minimap clouds |
| `bc mapds` | Sets minimap downscaling factor (for faster updates) |
| `bc reset` | Redraws the minimap, rebuilds the alt-biome grid and the loaded terrain, and regenerates the zones (as every change does) |
| `bc regen` | Regenerates the zones now, the way every change here does: every generated zone is reset and generates again with the current settings when somebody comes near, except zones within one zone of something a player built or worked on (a field, a path, levelled ground), a tombstone, a player connected from another machine (as far as their game keeps zones loaded around them), or you inside a dungeon. A location that reaches into one of those zones is kept whole. Players, what players built, tombstones and tamed animals are never removed, and the loaded terrain is left as it is. A console command in Debug Reset Command runs instead. 'bc reset' does this after redrawing the minimap and rebuilding the alt-biome grid and the loaded terrain. Words after it reset only part of the world, and every rule above still holds: 'dry' counts the zones that would be reset, by biome, and changes nothing; 'biome=&lt;names>' (comma between: Meadows,BlackForest) the zones where any corner is one of those biomes; 'min=&lt;m>' and 'max=&lt;m>' (or 'radius=&lt;m>') the zones that far from 'pos=&lt;x>,&lt;z>' (the world's centre when there is none); 'zone=&lt;x>,&lt;z>' one zone; 'chance=&lt;0..1>' each of those zones with that chance. For example 'bc regen dry biome=AshLands min=3000', then the same without 'dry' |
| `bc scr` | Saves the minimap to a png, optionally pass resolution, default is 2048 |
| `bc savepreset` | Saves current world settings as a preset, including a thumbnail, pass preset name as argument (the world's name if none) |
| `bc g` | Global settings, get more info with 'bc g help' |
| `bc h` | Heightmap settings, get more info with 'bc h help' |
| `bc r` | Roughmap settings, get more info with 'bc r help' |
| `bc b` | Biomemap settings, get more info with 'bc b help' |
| `bc terrain` | Terrainmap settings, get more info with 'bc terrain help' |
| `bc l` | Locationmap settings, get more info with 'bc l help' |
| `bc paint` | Paintmap settings, get more info with 'bc paint help' |
| `bc lava` | Lavamap settings, get more info with 'bc lava help' |
| `bc moss` | Mossmap settings, get more info with 'bc moss help' |
| `bc vegetation` | Vegetationmap settings, get more info with 'bc vegetation help' |
| `bc spawn` | Spawnmap settings, get more info with 'bc spawn help' |
| `bc heat` | Heatmap settings, get more info with 'bc heat help' |
| `bc cold` | Coldmap settings, get more info with 'bc cold help' |
| `bc fo` | Forest settings, get more info with 'bc fo help' |
| `bc st` | Start position settings, get more info with 'bc st help' |
| `bc hl` | Height layer settings |
| `bc ab` | Alt-biome report, planting and per-world controls, get more info with 'bc ab help' |
| `bc bake` | Bake pieces into the world's layer, take them out again, undo |
| `bc export` | Dumps the loaded world into Better Continents maps that rebuild it, get more info with 'bc export help' |
| `bc import` | Makes a New World preset (or the config) from an export folder, get more info with 'bc import help' |
| `bc cache` | A shareable world cache, for pre-seeding clients of big worlds |
| `bc twins` | Two copies of one vegetation prefab on one spot, found and removed |
| `bc genloc` | Makes the world's locations again: every location that is not placed yet is cleared and rolled again in the zones that are not generated yet; placed ones and generated zones stay. Does what genloc does also when the game's own run is stuck or the world was loaded with its locations marked as made, says what it found and what changed, and sends the new icons to the clients. 'bc genloc alt' passes to the game's alt-biome branch exactly as 'genloc alt' does. 'bc genloc pins' only puts the location map's pins and the start position into the registry and generates nothing. 'bc genloc help' says more |
| `bc lake` | The world's lakes above the sea and its mask of ground kept clear of plants, from Raven Iron's Tarn |
| `bc water` | Whether Better Continents' own sea is on and why, its field, and what draws the water; force it on, probe drawn against felt |

`bc reset` and `bc regen` (chapter 6): `bc reset` redraws the minimap (and reveals all of it) and rebuilds the alt-biome
grid, and when the new grid is in place it rebuilds the terrain that is loaded (the distant terrain and the grass too)
and does what `bc regen` does. That is: run the console command in `Debug Reset Command` if one is set and, when the
setting is empty, start the zone regeneration. `bc regen` on its own leaves the loaded terrain as it is, since nothing
changed. Most changes made through the tree run all of `bc reset`, and the terrain rebuild stalls the game for a second
or two; a change to Biome precision and the `bc ab` edits skip the minimap.

The commands the game's console registers, as the mod declares them. `bc` is the root of the tree above and a cheat for
whoever runs the world (devcommands on, host or single player only: the Server devcommands mod lets a joined player type
it on their own machine too, where a change alters only that player's copy of the settings, chapter 6). The others are
commands of their own for every player, not only the host; they report to the console that asked, and to the admin who
ran them on a dedicated server (`bc_export server ...`, `bc_twins server ...`).

| Command | Who | Its own help line |
|---|---|---|
| `bc` | the host, with cheats on | Root Better Continents command |
| `bc_altbiomes` | any player | [here \| names [filter] \| hash \| list [filter]] - Better Continents alt biomes: summary, the region you stand in, alt-biome names and colours, agreement hashes, every alt-biome region (list needs devcommands on a client) |
| `bc_bake` | any player | [help \| info \| list \| area ... \| box ... \| unbake ... \| undo \| load \| drop ... \| server ...] - Better Continents: bake pieces into the world's layer, take them out again, undo (bc_bake help) |
| `bc_cache` | any player | [export \| import &lt;file or folder> \| list \| help] - Better Continents: a shareable world cache, for pre-seeding clients of big worlds (bc_cache help) |
| `bc_export` | any player | [status \| cancel \| server ... \| size and options] - Better Continents: export the loaded world as a map set that rebuilds it (bc_export help) |
| `bc_import` | any player | [list \| &lt;number> \| &lt;folder> \| &lt;world>] [config] - Better Continents: make a New World preset (or the config) from an export folder (bc_import help) |
| `bc_lake` | any player | [help \| info \| list \| here \| at \| remove \| depth \| load \| import \| export \| mask ... \| regen \| server ...] - Better Continents: the world's lakes above the sea and its mask of ground kept clear of plants (bc_lake help) |
| `bc_poles` | any player | [at &lt;x> &lt;z>] - Better Continents: whether the pole fixes are on in this world (Expand World Size's stretch, the snow paint, the calm sea, the sea's circles, EnvMan's weather), and what each answers at a real position before and after them. |
| `bc_poleshader` | any player | [near [metres]] - Better Continents: the pole shader swap's state; 'near' lists every renderer within that many metres (default 15) of the player: object, each material, its shader, the shader's instance id, and whether it is the swap's copy. |
| `bc_twins` | any player | [radius \| remove [confirm] [radius] \| server ... \| help] - Better Continents: find and remove vegetation twins, two copies of one prefab on one spot (bc_twins help) |
| `bc_water` | any player | [force on\|off \| probe] - Better Continents: whether its own sea is on in this world and why, the sea field, and what draws the water; with Debug Mode: force it on, probe the drawn waves against the felt |

The usage line each command prints for `<command> help`:

| Command | Usage |
|---|---|
| `bc_altbiomes` | `bc_altbiomes [here \| names [filter] \| hash \| list [filter]]` |
| `bc_bake` | `bc_bake help \| info \| stats \| hide \| show \| list \| check [all \| <zx> <zz>] \| area <radius> [at <x> <z>] [town] [any] [convert] [confirm] \| box <x1> <z1> <x2> <z2> [town] [any] [convert] [confirm] \| unbake <radius> [at <x> <z>] \| box <x1> <z1> <x2> <z2> \| world [all] [confirm] \| undo [<n>] [confirm] \| load [<file>] [convert] [confirm] \| export [<file>] \| orphans [destroy] [items] [confirm] \| drop compiler \| bake <n> [confirm] \| drop <world> [confirm] \| server <the same>` |
| `bc_export` | `bc_export [status \| cancel \| server <options> \| <options>] - options: [size] [amount=1] [sealevel=0.5] [heatscale=10] [edge=auto\|on\|off] [forest=additive\|exact] [fine=auto\|off\|4\|8] [noheight] [nobiomes] [nolocations] [noforest] [noheat] [nocold] [noaltbiomes] [nolava] [nomoss] [nopaint] [nosources] [nopreset] [perpoint]` |
| `bc_cache` | `bc_cache [export \| import <file or folder> \| list \| help]` |
| `bc_import` | `bc_import [list \| status \| help \| edited \| <number> \| <folder> \| <world>] [config]` |
| `bc_water` | `bc_water [force on\|off \| probe]` |
| `bc_lake` | `bc_lake [help \| info \| list [n] \| here [radius] [margin] \| at <x> <z> [radius] [margin] \| remove <name\|all> \| depth [scale] \| load [folder] \| import [path] \| export [folder] \| mask at <x> <z> \| mask load <file> \| mask export <file> \| regen \| server ...]   (load, import, remove all, regen, and writing over a file need 'confirm')` |
| `bc_poles` | `bc_poles [at <x> <z>]` |
| `bc_twins` | `bc_twins [radius] \| remove [radius] \| remove confirm [radius] \| server <the same> \| help` |
