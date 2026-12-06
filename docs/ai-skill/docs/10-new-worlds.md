---
title: What a new world does differently
---

# What a new world does differently

Better Continents 0.10 changed what a world can be like, and one number decides which worlds get the changes: the
**settings version** that every world stores in its `BetterContinents` file. 0.10 reads it, and each change in this
chapter that alters what a world generates switches on only for **version 12**, which is what 0.10 gives a world it
creates. Since 0.11.0 a world it creates is **version 13**: the same keyed format and every rule of 12, plus the Ashlands
ring fixes (chapter 14; the code tests the version with "12 or later", so everything this chapter says of a version 12 world
holds for a 13 too, and a reader that knows only 12 reads a 13 as a 12). A world made by 0.9.x is **version 11**: it keeps generating its terrain, biomes and locations as it did
under 0.9.4, and it is saved as 0.9.4 saved it. There is no separate "0.9.4 mode": one code base runs every world,
and the version picks the old or the new rule where the rule is used.

This document says **a new world** for a version 12 world and **an older world** for a version 11 one, and chapter 2
already uses both where the model needs them. Not every world made in 0.10 is a new world: a world made from a preset
that ships with the mod or one that 0.9 saved, from an export of a world resized under 0.9 or made under Expand World
Size at another size, or with `Override version` 11 is version 11 (next section). And what keeps its 0.9.4 behaviour
is every existing world and preset, not every map file: a folder of PNGs of your own, used to make a world in 0.10, is
read the 0.10 way (exact pins, the start before the pins, the alpha blend, finer biome precision, Expand World Data's
rules), so the same folder makes a slightly different world than it made in 0.9.4. This chapter says what the differences are and
what each means to someone making maps.

Better Continents 0.10.3 added more, decided by a world's size, its Amount and its maps: **worlds past 16 km** with wide
sectors (below), maps up to 16,384 px (chapter 2), tall worlds (chapters 2 and 3) and fine heights (chapter 2, for a
version 12 world only), and it made Compact Maps automatic for big maps (below).

> **Rule:** **A world past 16,350 m binds its version.** A new world whose World Size + Edge Size is past 16,350 m is
> made with wide sectors by default (`Wide Sectors = Auto`), and a wide world needs Better Continents 0.10.3 or later
> from then on: an older Better Continents opens it as a world without Better Continents, and an older version that saves
> it writes its objects twice. Read "Worlds past 16 km" below before you choose such a size, and tell the human.

## Which world do you have

`bc info` prints the world's settings, and the first line is its version: `Version 12` for a new world made by 0.10, `Version 13` for one made since 0.11.0, `Version 11`
for an older one (`bc` is a cheat command, which Debug Mode switches on when you spawn, and it runs in single player
or on the host). The BepInEx log prints the same line, the first of the settings dump, when a world loads (single
player or the host), when a new world's settings are made, on the server each time it sends the settings to a joining
player who has no cached copy, and on a joining player's machine when the server's settings arrive (downloaded or from
its cache). A save prints nothing there: the game saves on a background thread whose log lines never reach the file
(the world's `BetterContinents` file is still written at every save). A new world at the default size prints no
`The maps span ...` line, so the `Version` line is the one to read; the Esc-menu hint shows only the mod's version and
ENABLED or DISABLED. A world with no `BetterContinents` file in its folder is vanilla and has no version. A world stored by a much older Better
Continents shows a number below 11 until it is loaded again after its first save (a save writes 11 but never changes
the number the loaded world holds), as under 0.9.x.

The first lines of `bc info` in a new world made From Config at World Size 24,000 (the rest of the dump follows):

```
Version 12
...
World size 24000
The maps span World Size and Edge Size: 49000 m across, and the world is laid out to that size
```

How a world gets its version:

* A world made **From Config** (no export folder) is version 12 (13 since 0.11.0), unless `Override version` says otherwise (below).
* A **preset** gives the world the preset's own version, saved as at least 11 (while `Override version` is set, every
  world is saved in that version instead: see below). A preset saved by 0.9.x makes a version 11 world. A preset saved by 0.10 from a version 12 world (`bc savepreset`), or made by `bc_import` or an
  export, makes a version 12 one (11 by the export rule below). **The four presets that ship with the mod (Continents,
  Pangaea, Swirls, Vanillaish) are old version 7 files, so a world made from one is version 11**: its creation log
  says `Version 7`, and its file is saved as 11. They hold no map files and vanilla's size, where the two versions
  generate alike.
* A world made from a **folder of maps** (`[00 BetterContinents.Debug] Directory`, `bc_import`, an export's own preset):
  * A folder with an `export.cfg` (a world export) gives version 12 when its maps span what its own World Size and
    Edge Size give (`manifest.json`'s `totalSize` equals 2 x (World Size + Edge Size) of `export.cfg`): an export of a
    version 12 world, or of a vanilla-size 0.9 world. Otherwise it gives version 11 (an export of a resized 0.9
    world, or one made under Expand World Size at another size). The import's log note says so, and such a world gets
    none of the new-world behaviour. Its maps span 21,000 m, as a resized 0.9 world's did, or Expand World Size's size
    when that mod is installed, so an export made under Expand World Size is rebuilt as it was only with Expand World
    Size installed at that size.
  * A folder of maps you made yourself, with no `export.cfg` (`fire-and-ice/`), makes a new world, version 12 (13 since 0.11.0). The
    same files make a slightly different world than 0.9.4 made from them (exact pins, the start before the pins, the
    alpha blend, finer precision, Expand World Data's rules); set `Override version` to 11 before you create the world
    to get the 0.9.4 result.
* **`Override version`** (`[00 BetterContinents.Debug]`, empty by default, for testing): a whole number of 11 or more
  is the version a From Config world gets, and the world is saved in it, so it plays the same before and after its
  first save. The same number is also the version **every** world is saved in while it is set, and the one a host
  sends to joining players: 11 re-saves a version 12 world as 11, which loses what 12 added from its next load, and 12
  re-stamps a version 11 world, so new zones follow the 0.10 rules and seams are likely where they meet the old ones.
  A number below 11 is not ignored: it writes the old fixed layout and drops data. `bc_import` and an export's own
  preset ignore it when they make the preset file (a world made from any preset is saved in it, like every world), and
  `bc_import ... config` clears it, because every `export.cfg` lists `Override version` empty. Leave it empty, on a
  server above all.
* There is **no upgrade from 11 to 12**. Nothing in 0.10 converts an existing world; only `Override version`
  re-stamps one at a save, which is not recommended.

> **Rule:** Read the world's version before you trust a rule in this chapter: the first line of `bc info`, `Version 13`,
> `Version 12` or `Version 11`. A world you make From Config with `Override version` empty is 12, and so is one made from a folder of
> your own maps. A world made from a preset that ships with the mod or one that 0.9 saved, from an export of a world
> resized under 0.9 or made under Expand World Size at another size, or with `Override version` 11 is 11, and nothing
> converts it to 12 (only `Override version` re-stamps, for testing).

## At a glance

| What | An older world (version 11) | A new world (version 12) |
|---|---|---|
| The maps' span | 21,000 m, whatever World Size says | 2 x (World Size + Edge Size), the land dropping away over Edge Size; 21,000 m at the default 10,000 / 500 |
| The rest of the world: the alt-biome grid, the location search, the game's biome bands, the Ashlands and Deep North rings, lakes and streams, the minimap | Vanilla's; World Size only moves the game's edge | Scaled to the world when World Size or Edge Size is not 10,000 / 500; the alt-biome `Grid` setting has no effect |
| Heightmap Alpha (off by default) | On: the heightmap is read as 8-bit grey and the alpha is never used. Off: 16-bit grey | On: 16-bit grey with a 16-bit alpha, blended with the game's own terrain by it. Off: 16-bit grey |
| Biome precision | Up to 5 (cells of about 11 m); a higher value is stored but used as 5 | Up to 31 (cells of 2 m in a 64 m zone). The config and `bc` accept 0 to 31 for every world |
| A location map's pins (fixed when the world is made) | One pixel of the pin, picked at random, at its corner: up to a pixel south-west of where the other maps put it; shared colours dealt out at random | On the pixel nearest the pin's middle, where the other maps put it; shared colours dealt out the same way every time. A world export's pins are still read at the corner |
| The start position override and a pin in the same 64 m zone | The pin wins and the start is dropped (0.10 logs an error for it) | The start is placed first and the pin is dropped |
| Expand World Data's altitude rules | The maps' heights replace them (except where the rough map is white) | They apply over the maps' heights, as over the game's own |
| Expand World Data's `lava: true` biomes (a biome map and no heat map) | Only the Ashlands are hot | They are hot too: lava burns and the Ashlands weather applies |
| A terrain legend's ground names | An Expand World Data biome's name reads as a bad colour (a warning, Meadows ground) | A legend may name its biomes' grounds |
| Biome precision and territory colours | The precision grid's colour replaces a territory's | Precision keeps a territory's ground colour |
| Expand World Data's biomes on a biome map | Stored by number, so renumbering its yaml swaps biomes | Stored with their names and followed if the numbers move; a biome it no longer has reads as None |
| Compact Maps | Not available: a version 11 world is never compact | As `Compact Maps` says when the world is made: Auto (the default) when a map is over 8,192 px across or the heightmap has fine heights, On always |
| Fine heights (`heightmap-fine.png`) | Never used | Used when the fine picture fits its heightmap and Compact Maps is not Off; the world is then compact and needs 0.10.3 or later (chapter 2) |
| The world file | Saved as version 11, as 0.9.4 saves it | Saved as 12; 0.9.x reads it as 11 and cannot read a compact one, and 0.10.0 to 0.10.2 cannot read one made with fine heights |
| A `.bcworld` file | Accepted by 0.9.x and 0.10 | Accepted by 0.10 only: 0.9.x refuses it as a bad header |

Several things apply to **every** world, old or new, and are not in the table: Heightmap Amount's default of 1
(chapter 2), the Amount an export records in its heightmap (chapter 9), maps held in tiles, the vegetation twin
guard, water that follows rebuilt ground, the game's edge following each world's own World Size, the console tools
and the config (all below), and the zone regeneration after `bc` changes (chapter 6: in single player or on the host,
in a world that uses Better Continents, with the world's own settings, so an older world edited with `bc` keeps its
0.9 rules). None of them changes what a world's settings generate, except the twin guard, which changes the vegetation
of zones that are not generated yet. Three things that 0.10.3 added follow a world's size, its Amount or its maps: wide
sectors past 16,350 m (below), the high-world rules above an Amount of 5 (chapter 3), and maps up to 16,384 px, read a
few rows at a time (chapter 2).

## Mixing versions

* **Multiplayer.** On a world that uses Better Continents, the server and every player must run exactly the same
  version of the mod, whatever the world's settings version: a 0.9.x player cannot join a 0.10 server, a 0.10 player
  cannot join a 0.9.x server, and two different 0.10 releases refuse each other too. A world without Better
  Continents has no check. Players play the settings version the server sends, whatever their own config says. Update
  the server and every player together.
* **A new world opened in 0.9.x** is not supported: copy the world folder first. 0.9.x reads a version 12 world as
  version 11 (maps spanning 21,000 m whatever World Size says, no layout, the heightmap's alpha read as 8 bits, and so
  on), so zones generated from then on follow the 0.9.x rules: a world of non-default size can show seams, and the
  pins already in the world stay. Its next save writes the world as version 11, and from then on 0.10 treats it as
  made by 0.9.x. A world made with Compact Maps cannot be read at all: 0.9.x switches Better Continents off for it,
  generates vanilla terrain that stays in the world, and leaves the file alone. A preset saved by 0.10 loads in 0.9.x
  as a version 11 world (a Compact Maps one makes a world without Better Continents).
* **A 0.9.x world in 0.10 and back.** With `Override version` empty, 0.10 writes a version 11 world's file exactly as
  0.9.4 does, so the world opens in 0.9.x as before. `BetterContinents.old` beside the file holds only the save before
  the last: back up `worlds_local/<World>` before changing versions.
* **A 0.10.3 world in an older version.** Some worlds cannot go back. Back up the world folder before changing versions,
  and never open such a world with an older Better Continents, in single player or on a server:
  * a wide world (below): an older Better Continents stops at the world's marker (`Unknown feature: 68` in its log) and
    opens it as a world without Better Continents, with vanilla terrain, and a save by an older version, or by the game
    alone, writes its objects twice (two of every chest);
  * a world made with fine heights: 0.10.0 to 0.10.2 cannot read it and give it vanilla terrain;
  * a world read at an Amount above 5: an older version opens it without the high-world rules (chapter 3); one whose
    `High Terrain` is On or Off it opens as a world without Better Continents (`Unknown feature`);
  * a compact world: 0.9 cannot read it and gives it vanilla terrain; every 0.10 version reads it (but for fine heights,
    above).

## World Size: the whole world

On a new world, World Size and Edge Size lay out the whole world, not only its edge. The square the maps cover is
`2 x (World Size + Edge Size)` on a side, the land dropping away over Edge Size, and what the game places by its
distance from the centre follows the world's size by two measures: the alt-biome grid and the minimap follow
World Size + Edge Size, and the locations, the game's biome bands, the rings, lakes and streams scale by
World Size / 10,000:

* **The alt-biome grid** covers the world: 12 m points out to its edge, with vanilla's margin (2048 points a side for
  the default radius, 3190 at 16,350 m, 6392 at 32,764 m; from a radius of 42,000 m it stays at 8192, its points then
  wider apart). The game places its locations at the grid's points, so they reach the whole world. A bigger grid is
  built at every world load, on every machine (the game keeps no cache of it), and costs time and memory: about 0.2 GB
  at a 16,350 m radius, and about 0.8 GB and about 5 s at 32,764 m (measured on one machine with 32 cores; Better
  Continents builds it on every core, where the game's own way takes 29 s on one).
* **The locations** are searched for within World Size, and the distance window each one keeps in `m_minDistance` and
  `m_maxDistance` is multiplied by World Size / 10,000. With Expand World Data installed it depends on its `Location data`
  switch (off by default): on, its yaml's windows are fractions of the radius and Better Continents leaves them alone; off,
  Expand World Data leaves every window as registered, and since 0.11.2 Better Continents scales them (up to 0.11.1 nobody
  did, so on a big world every boss and far location was looked for inside 10,000 m; the log's "The world is laid out to its
  size" line says who scales them). At World Size 15,000, Hildir's cavern (1,000 to 8,000 m in vanilla) is placed 1,500 to
  12,000 m out. The second window that four locations set, `m_minDistanceFromCenter` and `m_maxDistanceFromCenter`, is
  **not** scaled, because the game checks it as it is: the frozen ships want Deep North water 8,000 to 9,750 m from the
  centre in a world of any size, and the combat ruin, the big rock clearing and the ancient upgrade station keep their
  minimums of 1,500, 1,000 and 500 m (chapter 3).
* **The game's own biome bands** (where no biome map decides), the Swamp's limit, the **Ashlands and Deep North
  rings** with their gaps, and the area the game looks in for **lakes and stream sources**, all at World Size / 10,000
  of their vanilla distances.
* **The red of the Ashlands sea** (since 0.10.3) follows the world's hot sea: the ring laid out to the world's size, or
  the heat map where there is one (chapter 3).
* **The Deep North's calm sea** (since 0.10.5, with Better Continents' own water) follows the world's Deep North: the ring
  laid out to the world's size, or the biome map where there is one, drawn and felt alike (chapter 13).
* **The minimap's pixels** grow with the world, its texture keeping its size.
* The **terrain's detail** (each biome's hills, rocks, noise) keeps its size.
* **Not the terrain shader's Deep North look** (chapter 3). In 0.10.3 and 0.10.4 the calm sea stayed at the game's fixed
  circle too, drawn and felt; 0.10.0 to 0.10.2 scaled only the felt waves to the world's size.

A world at the default 10,000 m and 500 m is laid out as vanilla is, so nothing here changes for it; the
rules about size matter once you move World Size or Edge Size. On **every** world, old or new, the game's edge (the
kill zone, the ship push-back and the water edge) follows that world's own World Size, applied again for each world
loaded in a session; 0.9.4 could keep the first world's.

Past **16,350 m** of World Size + Edge Size a world is big, and "Worlds past 16 km", next, applies to it: read it before
you choose such a size.

What this means when you author:

* Pick the sizes in the config **before** you generate: the maps must cover `2 x (World Size + Edge Size)`, and World
  Size + Edge Size can go up to 65,000 m. A map can be up to 16,384 px: at 2 m a pixel that covers a square of 32.7 km,
  at 4 m one of 65.5 km. Design the layout in fractions of the radius (chapter 3) and it holds at any size, but for
  the frozen ships: keep Deep North water in their fixed ring, 8,000 to 9,750 m from the centre.
* Location **quantities** are the game's: a world with twice the radius has the same number of each location over four
  times the area, so the density of dungeons, altars and ruins falls with the square of the size.
* The game's **Deep North circle**, centred at (0, -4,000) with a radius of about 12,000 m, does not grow with the
  world. The terrain shader's Deep North look keeps to it, so a big world gets that look far from the north (since 0.11.2
  `Pole Shader Swap (experimental)` can move that circle to the world's own scale: chapter 14, part 5). The calm sea
  (since 0.10.5) and the red of the Ashlands sea follow the world: draw Deep North over the sea you want calm and heat over
  the sea you want red (chapters 2, 3 and 13).
* The workspace's generator and checkers (`gen.py`, `check.py`, `altbiomes.py`, `locations.py`) assume the default
  sizes: the 21,000 m square, a 2048-point grid and 10,000 m. For another size, change those constants in a copy
  (appendix A lists them) or compare only default-size worlds.
* The alt-biome `Grid` setting (WorldEdge or Vanilla) has no effect on a world laid out to its own size, whose grid is
  always the world's. It matters only on an older world with a World Size below vanilla's, where WorldEdge stops the
  grid at the world's edge and Vanilla samples vanilla's 10,500 m.
* Start Position X and Y accept -1,000,000 to 1,000,000 m on every world, so a start can be placed in a bigger
  world (the config stopped at ±10,500 m, and the console's x and y at 0 to 1).
* **With Expand World Size installed**, its size wins over the world's own on every world, for the maps and for the
  layout: it lays out the world as before. It must then be installed on every machine or none, and must not be added
  to a world Better Continents laid out. Its *World Stretch* magnifies Better Continents' maps, and the log warns
  once when a Better Continents world runs with a World Stretch other than 1. The larger of its size and World Size +
  Edge Size decides whether a world needs wide sectors (next section).

> **Check:** after creating a world at another size, `bc info` has the line `The maps span World Size and Edge Size:
> N m across, and the world is laid out to that size` with the `N` you expect (under Expand World Size the part after
> the comma is left off), and the log has one `The minimap's ... pixels are ... m` line. A world with the line
> missing is an older world (trap 31).

## Worlds past 16 km: Wide Sectors

Read this before you choose a World Size + Edge Size past 16,350 m: part of it cannot be undone.

Valheim 1.0 files its objects (trees, rocks, creatures, buildings, dropped items) by 64 m zone, in a 512 x 512 array of
sectors around the centre, and the array stops at zones -256 to 255: 16,352 m to the east and north, 16,416 m to the west
and south. Past that the game's own code goes wrong in three ways, each from its own distance:

| World Size + Edge Size | What goes wrong without wide sectors |
|---|---|
| up to 16,350 m | Nothing: wide sectors never apply, and the save is byte for byte what it was |
| past 16,350 m | **One shared list.** Every object more than about 16.4 km out shares one list, the sector of zone (-256, -256). A player near any of it is sent the whole list, which grows with every area generated or built out there and is saved as one chunk. On a test world of 24.5 km a player at zone 260 was sent 5,742 objects, 965 of them its own |
| past about 22,100 m | **A patch shares the portals' file.** A patch of 8 x 8 zones about 22 km south-west of the centre (22.1 to 22.9 km out) is saved under the key of the file that holds every portal in the world, and the later write wins: either the patch's objects are lost, or at the next load the portals are gone and the patch's objects are read as portals (read from the game's code; the test world had no portals to lose) |
| past 32,767 m | **Spawners moved to the 20 km line.** Each zone has one hidden spawner (`_ZoneCtrl`) at its centre, at y = 0, placed once, when the zone is first generated, and spawning only while a player is within 32 m of it on both axes. The game saves it exactly while both its coordinates are within ±32,767 m; for a zone further out on either axis, a save moves that coordinate to ±20,000 m, so after a restart those zones spawn no creatures of their own. A zone at 25,600 m by 25,600 m is saved where it is |

Which of the three a world meets follows from its World Size + Edge Size; a world past 32,767 m meets all three.

<img src="images/ch11-sectors.png" width="460"/>

*The three distances to scale, drawn for this page from the numbers above, with a world of World Size 24,000 + Edge Size
500 in blue: the game's sectors end at about 16.4 km, the portals' patch lies near their south-west corner, and the
spawner line is at 32,767 m on either axis. The game's fixed Deep North and Ashlands circles are drawn too.*

**Wide sectors** give every zone from -1024 to 1023, out to 65.5 km, a sector and save chunks of its own, on the server
and on every client: the shared list and the 20 km clamp are gone, and the south-west patch is kept apart from the
portals. They cost about 32 MB of memory on each machine while a wide world is loaded, and planning a save takes 21 to
31 ms instead of 3 to 4 ms (measured on one machine). Up to 16,350 m nothing changes.

`[07 BetterContinents.Misc] Wide Sectors` is read by the machine that runs the world (single player, the host or a
dedicated server), when a world is made and each time it loads; joining players follow the world. It is that machine's
own setting: no world, export or import carries it, and an `export.cfg` line for it is ignored. A wide world says so
in its own settings, which is what an older Better Continents stops at.

| `Wide Sectors` | A new world past 16,350 m | An existing world past 16,350 m |
|---|---|---|
| **Auto** (the default) | is made wide | keeps the sectors it has |
| **On** | is made wide | is converted to wide when it loads, one way |
| **Off** | gets the game's sectors | keeps the sectors it has; a wide world stays wide |

* **With the default, a new big world is wide from the start**, and there is nothing to do.
* **A wide world needs Better Continents 0.10.3 or later from then on.** An older Better Continents stops at the
  world's marker (`Unknown feature: 68` in its log) and opens it as a world without Better Continents, with vanilla
  terrain. An older version (0.10.2 or older, or the game without Better Continents) that saves it writes its objects
  twice, and they come back as two of each, two of every chest: one 0.10.2 save doubled 121 objects, and every far
  object is doubled once anything in the shared list changes. No setting can stop an older version from doing this. A
  join with another version is refused, so the risk is the machine that runs the world: never open a wide world there
  with an older version.
* **An existing big world** (made before 0.10.3, or with `Off`) keeps the problems its size brings until it is
  converted: back up its folder (`worlds_local/<World>`), set `Wide Sectors = On` on the machine that runs it, and load
  it. Before the converted world's first save the game saves a copy of the old save, `<world>_backup_<date and time>`
  beside it, and a warning in the log names it; the conversion puts the shared list and the misfiled patch back where
  they belong (measured: 5,735 objects out of the shared list, 121 out of the portals' file, no duplicates; the log
  counts them, `Sectors: N objects lie beyond the game's sectors ...`). It cannot undo damage already done: objects
  already doubled stay doubled, spawners already moved to the 20 km line stay there, and what the portals' file already
  overwrote stays lost. It is one way, and the human's choice (chapter 1).
* World Size + Edge Size can go up to **65,000 m**; beyond 65.5 km objects share one sector again. The practical limit is
  start time and memory (next section): set World Size to how far players will really go. With `Map Edge Drop-off` off
  the world has no edge, but the sectors still follow World Size + Edge Size.

In the log, a new world made wide has the line `Sectors: this new world reaches N m, so it is made with wide sectors
(Wide Sectors is Auto): every zone out to 65504 m has a sector and save chunks of its own.`, and a world that runs on
wide sectors `Sectors: every zone from -1024 to 1023 (to 65504 m) has a sector and save chunks of its own ...`. With
`Off`, a new big world logs `Sectors: Wide Sectors is Off, so this new world, which reaches N m, has the game's own
sectors ...`, and a wide one `Sectors: Wide Sectors is Off, but this world stays wide: its settings say it is a wide
world.`

**A worked example.** The human wants a world about two and a half times as wide as vanilla.

| | Bad | Good |
|---|---|---|
| The size | World Size 24,000 with the 2,048 px maps drawn for 21 km: the same picture stretched, 23.9 m a pixel | maps drawn for 49,000 m, 4,096 px or more (11.97 m a pixel at 4,096) |
| The sectors | `Wide Sectors = Off`, or a world made by 0.10.2 at this size: one shared list past 16.4 km, the portals' patch past 22.1 km | `Wide Sectors = Auto`: the new world is made wide |
| The human | told nothing | told first that the world needs 0.10.3 or later from then on, on the machine that runs it and every player's |

The config lines:

```
[01 BetterContinents.Global]
World Size = 24000
Edge Size = 500

[07 BetterContinents.Misc]
Wide Sectors = Auto
```

What the log then says at creation, and `bc info` in the world:

```
World size 24000
The maps span World Size and Edge Size: 49000 m across, and the world is laid out to that size
Sectors: this new world reaches 24500 m, so it is made with wide sectors (Wide Sectors is Auto): every zone out to 65504 m has a sector and save chunks of its own.
Wide sectors: every zone out to 65504 m has a sector and save chunks of its own, where the game gives everything past 16.4 km one shared sector
```

and at every load `Sectors: every zone from -1024 to 1023 (to 65504 m) has a sector and save chunks of its own (2048 x
2048 sectors, 32 MB), where the game has 512 x 512.` Chapter 11, recipe 3, is the whole setup with maps and legends.

> **Check it:** `bc info` in the world shows the `Wide sectors:` line for a wide world and none for one on the game's
> sectors. A world past 16,350 m without it is the trap-32 world: back it up before deciding anything.

## A big world: start, memory and joining

Measured on one machine, a Linux dedicated server; the join times follow from the transfer rate.

* **Starting.** On a 32-core server, a vanilla-size world starts in about 11 s, a 24,500 m world on the game's own
  terrain in about 18 s, and a world of World Size 32,264 + Edge Size 500 with five 16,384 px maps in about 16 s.
  Fewer cores take longer: the alt-biome grid is built on every core. Since 0.10.3 the game's lake
  merge is fast. It runs on every machine at every
  load, and at World Size 32,264 it took 137 s with no maps; with that world's maps it was still running when the server
  was stopped after 416 s. It now takes 0.3 to 2 s and finds the same lakes. That is for a world Better Continents lays
  out, not one laid out by Expand World Size.
* **The alt-biome grid** is built on every machine that loads the world: 6392 points a side at 32,764 m, about 0.8 GB
  and about 5 s on 32 cores (chapter 3).
* **Making the world** from 16,384 px maps takes 17 to 39 s behind the game's "Please wait" (before 0.10.3 the game
  window froze for that long), and 0.5 to 1.5 GB above the idle server at its highest (chapter 2). With five 16,383 px
  maps the whole process peaked at 1.80 GB, where Better Continents 0.10.2 needed 5.83 GB. The log brackets the wait:
  `New world <name>: making its settings from 'From Config' while the game goes on`, then `New world <name>: its
  settings are ready, in <N> s`.
* **Maps.** A 16-bit 16,384 px map is 537 MB decoded. Maps more than 8,192 px across make the world compact (with
  `Compact Maps = Auto`, the default), and `Map Memory` is how much decoded map data a machine keeps (below).

**Joining.** A player who does not have the world yet is sent the world file at `Settings Transfer Rate` (chapter 9;
`KB512`, 512 KB/s, by default):

| World file | At `KB512` (the default) | At `MB3` |
|---|---|---|
| 52.6 MB | about 1.7 minutes | about 17 s |
| 139 MB | about 4.4 minutes | about 44 s |
| 203 MB | about 6.5 minutes | about 65 s |

Each join that needs a download also costs the server one long frame: about 0.3 s for 52.6 MB, 1.3 s for 203 MB. Raise
the rate if the server's upload carries it; better, hand out the world's `.bcworld` (`bc_cache export`, chapter 9), so
that players join without a download.

## Heightmap Alpha: blend a map into the game's own terrain

`[02 BetterContinents.Heightmap] Heightmap Alpha = true` (off by default) lets a heightmap carry an alpha channel that
says, pixel by pixel, how much of the map to use. On a new world the heightmap is read as **16-bit grey with a 16-bit
alpha** (a PNG of colour type 4), the heights exactly as a plain grey heightmap gives them:

* alpha 1 (opaque): the world's height is the heightmap's, as always;
* alpha 0 (transparent): the height is the game's own, from its formula for the world's seed;
* in between: the two mixed, `game x (1 - alpha) + map x alpha`.

With Heightmap Override All (the default), the biome heights use this blended base height. The use is a map that
covers only part of the world: an island or a continent drawn on the game's own sea, with its edges faded into vanilla
terrain, instead of a whole world that must be authored. The biome map still decides biomes wherever it has a colour.
An older world reads the setting as it always did: with Heightmap Alpha on, as 8-bit grey with the alpha unused;
with it off, as 16-bit grey, which every world does. So the setting only gains something on a new world, where a fine
picture refines a grey and alpha heightmap too (chapter 2).

`png_extras.py gray-alpha out.png height.png alpha.png` (appendix A) joins two 16-bit grey PNGs of one size into such
a file, white alpha being the map. The settings dump of a new world made with it says `Heightmap alpha: full precision, blended with the game's own
terrain by the alpha`; an older world's says `Heightmap alpha: 8-bit heights, the alpha unused (a world made by an older
Better Continents)`. In **every** world, `bc h alpha true` or `false` (a `bc` command: it needs cheats
and runs on the host) decodes the picture the world holds again at once, by that world's own reading: a new world
blends, an older world re-reads it as 8-bit grey with the alpha unused (with the setting off, both read 16-bit grey).
Before, a change did nothing until the world was loaded again.

> **Human:** the blend is checked offline against the mod's own test suite, with the game's formula stood in for by a
> value; as of this edition nobody has watched a Heightmap Alpha world in a real game. Say so if you offer it.

## Expand World Data on a new world

Expand World Data (EWD) is a separate mod that changes the game's biomes, locations and heights through yaml files.
Better Continents has always supported it; a new world follows it more closely in five places, each of which shows
only where EWD is installed:

1. **Its altitude rules apply over the map.** A biome's or a territory's altitude multiplier and delta, water depth,
   height limits and the lava dip are applied to the heights the maps give, as they are to the game's own. On an
   older world the heightmap's ground replaced them wherever a roughmap was not 1. The checkers do not model EWD, so a
   world with such rules has heights that differ from the heightmap's by those rules.
2. **Its lava biomes are hot** (`lava: true`) where the biome map puts them, so lava burns and the weather there is
   the Ashlands', on a world with a biome map and no heat map (or Heatmap Scale 0); with a heat map the heat decides.
   An older world heats only the Ashlands.
3. **The terrain map's legend** may name an EWD biome for a ground colour, which the world keeps as that biome's ground
   colour. An older world reads such a name as a colour that does not parse.
4. **Biome precision keeps EWD's territory ground colours** instead of replacing them with the precision grid's.
5. **The biome map's added biomes are saved with their names.** EWD numbers its biomes in its yaml's order, and an
   older world stores the biome map by those numbers, so reordering the yaml swaps biomes. A new world follows the
   names; a biome EWD no longer has reads as None.

A biome legend may name EWD's added biomes by their names (chapter 2). None of this needs anything from the map folder.

## Memory: tiles, and Compact Maps

**Every world** holds its maps in memory as **tiles** of 128 x 128 pixels. A tile of one value, such as open sea or the
canvas around a painted area, is held as that single value. Every sampled value is exactly what it was. On a real map
set (a 10,501 px heightmap, forest map and biome map: 2 m per pixel over the 21 km square), a world holds about 99 MB
instead of about 1.32 GB. A large map is far less of a memory problem than it was.

**Compact Maps** (`[07 BetterContinents.Misc] Compact Maps`) goes further. A compact world keeps its maps compressed in
memory, decodes each tile when it first reads it, and saves and sends them compressed. On that same map set the world
file is 10.5 MB instead of 126 MB, and a loaded world holds about 21 MB. With 16,384 px maps it is what keeps a world
practical: as a picture, each 16,384 px biome, spawn or vegetation map is 268 MB of raw bytes, in the world file and in
every join, and five 16,384 px maps took 52.6 MB in a compact world file against 352.5 MB as pictures.

| `Compact Maps` | A new world is made compact |
|---|---|
| **Auto** (the default) | when any of its maps but the location and alt-biome maps is more than 8,192 px across, or its heightmap has fine heights; the log says which |
| **On** | always |
| **Off** | never, not even with 16,384 px maps: its maps are saved as pictures (a map over 8,192 px with a warning in the log), and no `heightmap-fine.png` is read |

What the log says when a new world is made compact, or (the third line, a warning) is kept as pictures although it is
big:

```
Compact Maps is Auto and Heightmap <path> is 16384 x 16384 pixels (more than 8192 across), so this world is compact. A map that large is kept, saved and sent to joining players as compressed tiles: as pictures it would take gigabytes of memory and a world file of hundreds of megabytes.
Compact Maps is on for this world: its heightmap has fine heights (heightmap-fine.png), which a world keeps as compressed tiles, and so it does its maps.
Compact Maps is Off, so this world keeps its maps as pictures although Heightmap <path> is 16384 x 16384 pixels (more than 8192 across). As pictures such maps take gigabytes of memory, and the world file and what every joining player is sent come to hundreds of megabytes.
```

and `bc info` in a compact world: `Compact Maps: the maps are held and saved as compressed tiles, each decoded when the
world reads it`.

A config written by 0.10.0 to 0.10.2 holds `true` or `false` there: `true` reads as On, `false` as Auto. Rules:

* It is read only when a world is made (From Config, `bc_import`, a Directory's `export.cfg`), and only for a new
  world: a version 11 world is never compact, and `Override version` 11 switches it off. A world keeps the way it was
  made: a compact world stays compact, and a later change of the setting changes no existing world. A preset made while
  it was on carries the tiles, so every world made from that preset is compact.
* A world made with fine heights is always compact (chapter 2).
* **Better Continents 0.9 cannot read a compact world**: it stops at the tiles (`Unknown feature` in its log), switches
  Better Continents off for the world, generates vanilla terrain, which stays in the world, and leaves the settings
  file alone. Versions 0.10.0 to 0.10.2 read it, unless it was made with fine heights (chapter 2). For a world that 0.9
  users will open, set `Compact Maps = Off`, or keep Auto with every map at 8,192 px or less and no fine heights.
* `Map Memory` (default 512 MB, 64 to 65,536) is how much decoded map data a compact world may keep on this machine;
  past it, the tiles read least recently are dropped and decoded again when they are read. 512 holds every tile of a
  world's maps up to about 8,192 px across, so that each is decoded once; one 16-bit 16,384 px map is 537 MB decoded, so
  for a 16k world on a server with memory to spare use 1024 to 2048, and a server short of memory can use less (each
  player's surroundings take about a megabyte). It applies at once and has no effect on any other world.
* It is a convenience for storage and joins, not a way to author: nothing about a map's values changes, and a
  compact world's pictures are written back out from its tiles when it is exported.

## The vegetation twin guard

Two copies of one plant on one spot ("everything had doubles") came from a zone being filled twice over its own
objects, or from two entries for one prefab meeting, a vegetation map's `+prefab` being one. In **every** Better
Continents world, old or new, a plant is now not placed within 1 m of the same kind of object (the same prefab) that
already stands in its zone, or that another vegetation entry placed there in the same pass. It changes vegetation
only, never terrain, and only in zones that are generated from now on: a zone that is already generated keeps what it
has. An entry never blocks itself, so vanilla's densities and groups stay for every prefab with one entry, except
beside an object of that prefab that already stands in its zone (one of a location placed just before, or of an
earlier fill); where two entries place the same prefab (a vegetation map's, an alt biome's added vegetation) a second
plant within 1 m of the first is dropped, so a zone generated from now on can hold slightly fewer plants than in 0.9.4.
Zones reset by a zone command or by Better Continents' own regeneration, and a world put back together from mismatched
save files, can no longer double their trees.

`bc_twins` finds the twins a world already has, and removes them:

```
bc_twins                          count them (a client counts what it holds)
bc_twins <radius>                 count plants within <radius> m (0.1 to 5; default 1)
bc_twins remove [radius]          show what a cleanup would delete (exact twins,
                                  or near ones too with a radius)
bc_twins remove confirm [radius]  delete them
bc_twins server remove confirm    the same on a dedicated server (admins only)
```

The copy nearest the ground stays; an object a player made never goes; crops that players grow only count when they
stand on one spot. Removal runs where the world is, the host or a dedicated server, a thousand objects a frame, and
cannot be undone: back up the world first. In the host's `bc` tree it is `bc twins ...`.

## Water follows rebuilt ground

Each 64 m zone has a water volume that works out how deep the sea is under it once, when it starts
(`WaterVolume.cs:84-88`: `DetectWaterDepth`, then `SetupMaterial`), and never again. It draws the water dark and
reflective where the sea is deep and clear, with the sea bed showing, where it is shallow, and sizes the waves by the
same depths. `Heightmap.Regenerate` (`Heightmap.cs:348`) rebuilds a zone's terrain in place and refreshes the terrain's
own depths, but not the water's. In vanilla that happens when a terrain edit loads after its zone; a `bc` change and
`bc reset` do it to every loaded zone. A zone whose depth moved then kept its old water: a 64 m square with straight
edges, deep among shallows or the reverse (trap 40). In **every** Better Continents world, old or
new, a postfix on `Heightmap.Regenerate` (`BetterContinents.WaterPatch.cs`) now gives a rebuilt zone's water what a
freshly loaded zone's gets whenever its depths no longer match the terrain's; it does nothing while they match, and a
world without Better Continents is left alone.

## The console tools

`bc_export`, `bc_cache`, `bc_import`, `bc_altbiomes`, `bc_twins` and, since 0.10.4, `bc_bake` (chapter 12) are commands of their own that every player has,
where `bc` itself is a cheat for whoever runs the world. They now share one plumbing: each answers the console that
asked, the log (`bc_altbiomes` skips it: its reports are long) and, when a dedicated server runs it for an admin
(`bc_export server ...`, `bc_twins server ...`, `bc_bake server ...`), that admin. A server export tells the admin when it ends. The host's
`bc` tree also has `bc cache` and `bc twins`. Every group of the tree lists itself with `bc <group> help` (`bc h help`,
`bc heat help`, ...), and appendix B has the generated table of the groups and commands.

`bc h alpha`, `bc reload lm` and `bc reload terrain` (`bc` commands: cheats on, on the host) read their map again at
once, by the loaded world's own rule: a version 12 world reads the location map's pins exactly, a terrain legend's
Expand World Data ground names and the heightmap's alpha as a blend; a version 11 world reads them as 0.9.4 did
(chapter 6).

## The config

0.10 reads an existing `BetterContinents.cfg` as it is: every key keeps its name and section (two are gone, below) and
the new keys appear in it. Except where noted, a setting is a default for the worlds you create afterwards, and an
existing world uses what it stored; the exceptions are `Override version`, below, and the settings each machine keeps
for itself (appendix B marks them live: `Settings Transfer Rate`, `Map Memory`, `Max Map Size`, `Wide Sectors` and the
`[09 BetterContinents.Export]` group).

* **Heightmap Amount is 1 everywhere**: the config, the console, the export's default and the import's fallback
  (chapter 2). A `BetterContinents.cfg` whose `[09 BetterContinents.Export] Default Heightmap Amount` is 2, the default
  of 0.9.0 to 0.9.4, is set to 1 once, with a log line; `[07 BetterContinents.Misc] Config Version` records that it
  happened. Set the value again afterwards if 2 is what you want.
* **Debug Reset Command is empty by default**: Better Continents regenerates the zones itself (chapter 6), and a console
  command written there runs instead. A `BetterContinents.cfg` that still holds the 0.9 default, `zones_reset start`,
  is set to empty once, with a log line that says how to go back; `Config Version` records it (3 since 0.10.2, which
  sets an old `Forest Scale = 1` to 0.5 once the same way, chapter 2).
* **Two keys are gone**: Fix Water Color and Ocean Channels (`[01 BetterContinents.Global]`), with the `bc g
  fixwatercolor` command: the first never did anything and the second matters only to settings formats 1 to 6. A world
  that saved them still loads them.
* **New keys in 0.10.0**: `Compact Maps` and `Map Memory` in `[07 BetterContinents.Misc]` (above) and the hidden
  `Config Version`.
* **In 0.10.3**: `Heightmap Amount` takes 0 to 81 (it took 0 to 5), `Default Heightmap Amount` 0.01 to 81 and `Default
  Size` 128 to 16384. New keys: `Max Map Size` in `[07 BetterContinents.Misc]` and `Largest Size` in
  `[09 BetterContinents.Export]`, both 4096, 8192 or 16384 (the default) and both applied while the game runs (chapters
  2 and 9); `Wide Sectors` in `[07 BetterContinents.Misc]`, Auto (the default), On or Off, read by the machine that runs
  a world when the world is made and each time it loads (above); and `High Terrain` in `[02 BetterContinents.Heightmap]`,
  Auto (the default), On or Off, which a new world takes when it is made and keeps (chapters 2 and 3). `Compact Maps`
  becomes Auto (the default), On or Off; an old `true` reads as On and `false` as Auto. Fine heights have no key: each
  export chooses them (`bc_export fine=auto|off|4|8`, chapter 9).
* **Small changes that hold for every world**: `Spawnmap File` and `spawnmap.png` are only ever the creature spawn map
  (a missing `locationmap.png` is no longer looked for under that name, and nothing beside it is renamed); a new
  config file selects the preset `Disabled`, while an existing `Vanilla` stays and still makes a world without Better
  Continents, with an error in the log; and the `bc` console's defaults and ranges are the config's own, since both
  read the same declaration.
* **Ranges**: `Start Position X` and `Y` take -1,000,000 to 1,000,000 m (the config stopped at ±10,500, the console at
  0 to 1), and `Biome precision` takes 0 to 31 in the config and the console (a version 11 world uses at most 5).
* **`Override version` is read at every save**, so editing it changes the next autosave of a loaded world and what a
  host sends to joining players.
* Every other section and key keeps its name, so an existing `BetterContinents.cfg` reads as before. Appendix B is
  the generated reference of every one.
