---
title: Amendment: Better Continents 0.11.0
---

# Amendment: Better Continents 0.11.0

This Guide describes Better Continents 0.10.x. This amendment covers what Better Continents 0.11.0 changes. Where it
and an earlier chapter disagree, this amendment is right for 0.11.0. Read it if you update the game to Valheim 1.0.30,
run a server, add a biome to a world you already play, or play on a world that Expand World Size stretches.

## What changes, and which chapter it touches

| Change | Worlds it touches | Chapter it amends |
| --- | --- | --- |
| Built for Valheim 1.0.30; Valheim 1.0.21 is no longer supported | All | [Install Better Continents](install.html) |
| A preloader patch for mods built for 1.0.21 | None (the game's assemblies, in memory) | [Install Better Continents](install.html), [Other mods](compatibility.html) |
| The upgrade core: add a biome to a world you already play | A world you upgrade | [Coming from 0.9.x or older](upgrading.html), [Multiplayer and dedicated servers](multiplayer.html) |
| `bc upgrade map` and the painted overlay | A world that uses Better Continents | [Console commands](console.html) |
| Settings version 13 and the Ashlands ring fixes | Worlds made since 0.11.0 | [How a world is made](how-it-works.html) |
| Pole fixes on a stretched world | A world that Expand World Size stretches and that does not use Better Continents | [Other mods](compatibility.html) |
| A biome API for mods | A world that uses Better Continents | [Other mods](compatibility.html) |

## Requirements and installing

- Better Continents 0.11.0 needs Valheim 1.0.30 (network version 42). It does not support Valheim 1.0.21: stay on
  Better Continents 0.10.x until you update the game. The server and every player must be on Valheim 1.0.30, as the
  game itself requires.
- Install the whole package. It holds `plugins/BetterContinents.dll` and `patchers/BetterContinents.Compat.dll`. A mod
  manager puts both in place. The patcher goes in `BepInEx/patchers/`.
- Delete a stale `BiomeUpgrade.dll` if you still have one. The upgrade core is inside `BetterContinents.dll` now. If
  the old DLL loads first, Better Continents takes its patches off and the log names the file to delete.
- Back up `worlds_local/<World>` before you change versions.

### The compatibility patch

Valheim 1.0.30 removed two members that mods built for 1.0.21 call: `SoftReference<T>.Name` and
`BinarySearchDictionary<K,V>.SetValue`. A mod that calls one fails with a `MissingMethodException` the first time the
method that holds the call runs. `patchers/BetterContinents.Compat.dll` is a BepInEx preloader patcher that gives the
game's assemblies those two members back. It works in memory only: no game file is written, no mod is rewritten, and
no world is touched. It adds a member only where it is missing, so a game or a mod that no longer needs it is left
alone.

| Setting | Section | Default | What it does |
| --- | --- | --- | --- |
| `Mod Compatibility For Valheim 1.0.30` | `[07 BetterContinents.Misc]` | On | Turns the patch on or off. It is read from `BetterContinents.cfg` as text when the game starts, so change it and restart |

The log has one line for each member added and for each mod that uses one. If the patch fails, it adds nothing.
Expand World Data 1.82.0 no longer needs it. Jotunn 2.30.2 still does (3 call sites), and so does The Wastes 0.0.1
(8 call sites).

> **Note:** A server that runs a mod-list enforcer, an anti-cheat that checks which files are installed, has to allow
> `BetterContinents.Compat.dll`. It lives in `patchers/`, not in `plugins/`. Check whether your enforcer looks there.

## Adding a biome to a world you already play

The upgrade core was a separate mod, BiomeUpgrade. In 0.11.0 it is part of Better Continents: one DLL, nothing else to
install. It adds a new biome to a world that already exists, without changing the ground that has been explored.

It needs Expand World Data with the biome's yaml and its `Biome data` switch on, a registered biome rule (Better
Continents has a built-in one for The Wastes, and a mod can register its own), and the same Better Continents version
on the server and on every player.

### The steps

The `biomeupgrade` command runs on the server or the host. From a client, an admin whose name is in `adminlist.txt`
can send it. It is not a cheat command, so it does not need `devcommands`.

1. Run the dry run. It writes nothing.
2. Read the plan, then choose pin **a** or **b**.
3. Run `confirm`. The world is backed up first.
4. Restart the server.
5. After the restart, place the biome's own locations.

<details class="console" markdown="block">
<summary>
Console
</summary>
Command: `biomeupgrade`

The dry run. It prints a PASS or FAIL line for each precondition. Then, after a moment on a worker thread, it prints
the plan: pin **a** (an inner radius) against pin **b** (hole zones), the area of the new biome each one would lose,
the foreign locations still unplaced inside the region, and a recommendation.
</details>

<details class="console" markdown="block">
<summary>
Console
</summary>
Command: `biomeupgrade confirm a` or `biomeupgrade confirm b`

Backs the world up, saves the snapshot of every explored zone, removes the unplaced foreign locations inside the
region, writes the upgrade state into the world's save, deletes the minimap cache and ends with `RESULT DONE. RESTART
THE SERVER NOW.` If a boss or vegvisir location would land in the new region, the command says `REFUSED` and changes
nothing. Add `force` to go on: `biomeupgrade confirm a force`. If a player explored a zone that touches the region
while the command was planning, it says `ABORTED` and writes nothing. Run `confirm` again.
</details>

<details class="console" markdown="block">
<summary>
Console
</summary>
Command: `biomeupgrade locations`

After the restart, places the biome's own locations in zones that are not generated yet. It refuses while the world's
upgrade is still Off.
</details>

<details class="console" markdown="block">
<summary>
Console
</summary>
Command: `biomeupgrade status`

Says what is running and what is stored.
</details>

The running world keeps its ground until the restart. Every client receives the upgrade state when it connects after
the restart. `bc upgrade plan|confirm a|b|locations|status` is the same command.

### The backup

`confirm` copies the world's folder, counts and compares the files, and stops if anything is missing. The copy goes to
the save data folder, next to `worlds_local`:

- a world without Better Continents (a vanilla world, a New Dawn world): `BiomeUpgrade-backups/<world>-<label>-<local time>/`,
  with a `BACKUP-INFO.txt`;
- a world that uses Better Continents: `BiomeUpgradeBackups/<world>_<label>_<UTC time>/`.

A Steam Cloud world cannot be backed up this way. Move it to local storage first.

### Worlds without Better Continents

A world with no Better Continents settings and no upgrade sidecar, such as a vanilla world or a New Dawn world, runs
in upgrade-only mode. Better Continents changes nothing else in it: the core keeps its state in a hidden key of the
world's own save file, and a world with no upgrade answers "legacy" at every point.

### A painted region on a world that uses Better Continents

A world that uses Better Continents can stage a painted region before the upgrade. The picture is a biome map in the
world's map geometry, with its legend file beside it. Only the pixels of the biome you name count.

<details class="console" markdown="block">
<summary>
Console
</summary>
Command: `bc upgrade map <picture> biome=<name>`

A dry run: it says how many cells of the map the biome covers. Add `confirm` to stage the region.
</details>

<details class="console" markdown="block">
<summary>
Console
</summary>
Command: `bc upgrade clear` and `bc upgrade`

`bc upgrade clear confirm` takes a staged region out. `bc upgrade` shows its state, and `bc upgrade help` lists the
rest.
</details>

`confirm` writes a file of its own in the world's folder, `BetterContinentsUpgrade`, beside the settings, and keeps
the previous copy as `.old`. The world's settings and maps are not touched, and an older Better Continents never opens
the file. The region goes live at once, but no ground changes until `biomeupgrade confirm` and a restart. From the
next start the biome appears where the region says and the ground is not explored. It applies only to land: the sea,
the Ashlands and the Deep North stay as they are.

`bc` is a cheat command. It needs `devcommands`, and it is registered for the host only. A client and a Steam Cloud
world are refused with the reason.

> **Warning:** A biome change re-terrains explored land. `bc regen` says so before it starts when it names an Expand
> World Data biome or the world holds an overlay. Its protections are unchanged.

### Who can join an upgraded world

A world with no upgrade, or with an upgrade that is Off, asks nothing of anyone. A server whose world has a running
upgrade (mode Native or Upgraded) refuses a joining client that does not carry the core. Every client then needs
Better Continents 0.11.0.

The client sees the game's own "Incompatible version" screen. With Jotunn installed, that screen also lists the mod:
"Better Continents 0.11.0 was not loaded on your game". Without Jotunn the player gets the version error alone. The
server's log names the player and says why:

```
BiomeUpgrade: refused <name> (<id>): this world has an upgrade state (<biome>, <mode>) and the client has no upgrade core (it needs Better Continents 0.11.0 or newer).
```

A client whose core is older than the server's is told in words instead. Better Continents adds itself to Jotunn's
list by reflection only, a client always and a server only while its world has a running upgrade, so nobody is refused
for Better Continents where nobody was before.

### Settings

The upgrade core's settings are in `[13 BetterContinents.BiomeUpgrade]`. Two more, for the pole fixes, are in the same
section (see below).

| Setting | Default | What it does |
| --- | --- | --- |
| `Verbose Log` | Off | Logs every state load and save, sync and relabel decision of the core |
| `Built-in Wastes Rule` | On | Uses the core's own copy of The Wastes' wedge when no mod registers a rule. A client uses the server's setting |
| `Fit Location Windows To The World Radius` | On | For `biomeupgrade locations`: a location of the new biome whose distance window (`m_minDistance`, `m_maxDistance`) cannot reach the new biome's cells is scaled by the world radius / 10000 while it is placed, as Expand World Size does when Expand World Data is absent. The original values are restored afterwards |

> **Note:** Not yet measured: whether the alt-biome sectors on the border of the new biome come out the same in
> explored zones.

## Settings version 13

A world that Better Continents 0.11.0 creates is settings version 13. It is the same keyed format as version 12, plus
the Ashlands ring fixes below. An older Better Continents reads a 13 as a 12. A version 12 world, or an older one,
keeps its terrain bit for bit.

This adds rows to the table in [Coming from 0.9.x or older](upgrading.html):

| How the world was made | Its settings version |
| --- | --- |
| By 0.11.0, From Config | 13 |
| By 0.11.0, from a folder of your own maps with no `export.cfg` | 13 |
| By 0.11.0, from a world export (its preset, `bc_import`, or a `Directory` with its `export.cfg`) | The export's own: 12 when its maps span what its World Size and Edge Size give, otherwise 11 |

`bc info` prints `Version 13` first for such a world. A world rebuilt from the export of a version 12 world keeps the
Ashlands it had. The export's maps carry the ground, and the version carries the rules.

### The Ashlands ring fixes

On a version 13 world that is laid out to its World Size, the Ashlands follow the layout as their ring does:

- The width of the Ashlands' land (7,500 m in the game) and the belt round their ring (1,000 m) are multiplied by
  World Size / 10000. Before, they stayed at 7,500 m and 1,000 m, so on a 20 km world the Ashlands' land was half as wide
  in proportion as the game's.
- The Ashlands' coast ramps from the world's radius + 150 m, as the game's does (10,150 m on a 10 km world). An older
  world ramps from the edge's total radius, which is 20,500 m on a 20 km world and loses the ramp the game has before the
  rim.

## Poles on a stretched world

Expand World Size's `Stretch world` setting, when it is not 1, makes the biomes' poles move out. Expand World Size
divides what it knows by the stretch, but not everything that asks where the poles are. With a stretch of 2 the poles
are at z = -16,000 m (the Ashlands) and z = +16,000 m (the Deep North), while several things still asked the game's
circles at real metres, 8,000 m. 0.11.0 fixes that on a world that Expand World Size stretches and that does not use
Better Continents, such as New Dawn. The ground is not touched. What changes is what asks where the poles are.

| What | Before | Now |
| --- | --- | --- |
| The snow paint of the Deep North | From z = +8,000 m | From z = +16,000 m |
| The calm sea that boats, swimmers and fish feel | Calm from z = +8,200 m | Calm from z = +16,000 m (0 at 16,000 m, 1 from 16,400 m) |
| The water shader's calm and red circles | Drawn at the game's circles: the red sea also north of +16,000 m and the calm sea south of -16,000 m | Better Continents' own sea is drawn from the stretched rings: the calm sea begins at +16,000 m and the red sea at -16,000 m |
| EnvMan's Ashlands weather | Never came on (the game was asked z / 4) | Comes on from z = -16,000 m |
| EnvMan's Deep North weather | Deep North wherever \|x\| was more than 11,314 m, at any z | From z = +16,000 m |

With `Own Water` in `[11 BetterContinents.Water]` off, the game's own water shader and its circles are drawn as before.

| Setting | Section | Default | What it does |
| --- | --- | --- | --- |
| `Fix Poles On Stretched Worlds` | `[13 BetterContinents.BiomeUpgrade]` | On | Turns these fixes on or off. Off: every one asks the game's circles as before |
| `Pole Shader Swap (experimental)` | `[13 BetterContinents.BiomeUpgrade]` | **Off** | See below |

<details class="console" markdown="block">
<summary>
Console
</summary>
Command: `bc_poles` and `bc_poles at <x> <z>`

`bc_poles` prints the state of the fixes for the loaded world. `bc_poles at <x> <z>` prints what each of the things
above answers at a real position (x east, z north, in metres from the centre), before and after. Every line starts with
`[poles]`.
</details>

### Pole Shader Swap

The game's own shaders for trees, rocks, build pieces, terrain and sea have the poles' rings compiled in as numbers in
real metres. So the snow caps on trees and rocks and the sea's calm and red circles stay at the unstretched poles
however the world is stretched. With `Pole Shader Swap (experimental)` on, Better Continents makes patched copies of
those shaders from the game's own files on your machine. It does this once, in the background, the first time a
stretched world loads. The copies are kept in `BepInEx/cache/BetterContinents/poleshaders`. Better Continents then
points the game's materials at them while such a world is loaded, and puts the originals back when you leave it.
Nothing of the game's is shipped. Any problem is logged once and the game's own shaders stay. A dedicated server has no
screen to draw, so it skips the swap.

<details class="console" markdown="block">
<summary>
Console
</summary>
Command: `bc_poleshader` and `bc_poleshader near [metres]`

`bc_poleshader` prints the state of the swap. `bc_poleshader near` lists every renderer within that many metres of you
(15 by default): the object, each material, its shader, the shader's instance id, and whether it is the swap's copy.
Any player can run it.
</details>

> **Warning:** This setting is experimental and off by default. It is not proven in a game on every graphics API, and
> it is not checked on Windows (Direct3D) yet.

## Other changes

### Mods that register a biome

`BetterContinents.BiomeApi` is public and static. It has `RegisterBiome(name, colour)`, `CoversBiome(x, z)` and
`EdgeDistance(x, z)`, also by biome name or `Heightmap.Biome`. On a world that does not use Better Continents every
question is answered "no, 0 m". Better Continents registers the biome `wastes` (The Wastes) in The Wastes' minimap
colour `D99940`. A biome map whose legend does not list a registered biome reads pixels of exactly that colour as the
biome. A legend entry for the biome or for the colour always wins. The package holds a sample map for The Wastes,
`samples/wastes/biomemap.png` and `biomemap.txt`.

### Expand World Data

Better Continents finds Expand World Data's classes wherever its releases put them. In 0.11.0 the log line names the
types it found, for example `WorldInfo = ExpandWorldData.Compatibility.WorldInfo, BiomeManager = ExpandWorldData.Biome.BiomeManager`
on 1.79, and a warning of its own says so when the `BiomeManager` class is not found at all. Checked offline against
Expand World Data 1.73, 1.79, 1.80, 1.81 and 1.82.0.

### Guards

- A biome of the world's grid that the game's alt-biome dictionary lacks no longer stops the world from loading. An
  empty entry is added, with a warning that names the biome.
- The upgrade core's notices (this world has no upgrade state, the stored state does not match) are written to the log
  only. An admin or the host also sees the text once in the console.

## What has been checked

Tested on Valheim 1.0.30 on Linux: Expand World Data 1.82.0 and Upgrade World 1.88. A dedicated server on BepInEx 5.4.2360
loaded the compatibility patch in the real preloader with no `MissingMethodException`. The patch added both members and named
Jotunn 2.30.2 (3 call sites) and The Wastes 0.0.1 (8). A client joined that server in 49 seconds. The patch was also checked
offline against Expand World Data 1.80 and 1.81 and Upgrade World 1.87.

> **Warning:** Windows is not verified yet. A Windows tester's run is still to come, so nothing in this amendment
> claims that Better Continents, its patcher or the shader swap work on Windows.

Where to go next: [Install Better Continents](install.html), [Coming from 0.9.x or older](upgrading.html),
[Other mods](compatibility.html) and [Troubleshooting and FAQ](troubleshooting.html).
