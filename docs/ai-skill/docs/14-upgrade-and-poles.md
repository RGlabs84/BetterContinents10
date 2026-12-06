---
title: Upgrading a world, and what 0.11.0 changes
---

# Upgrading a world, and what 0.11.0 changes

New in Better Continents 0.11.0 (November 2026), four things reach a map maker or an agent that helps one:

1. **Valheim 1.0.30 only, and two files.** 0.11.0 is built for Valheim 1.0.30 (network version 42). Its package holds a
   preloader patcher beside the DLL (part 1).
2. **Settings version 13.** A world made since 0.11.0 is version 13: every rule of 12, plus the Ashlands ring fixes (part 2).
3. **The upgrade core.** A biome can be added to a world the human already plays, without changing the ground they explored
   (part 3), and a painted region can be staged for it (part 4). This was a separate mod, BiomeUpgrade; it is inside Better
   Continents now.
4. **The pole fixes.** For worlds that Expand World Size stretches and that do not use Better Continents. They are not about your
   maps (part 5).

The players' version of the commands is the Guide's amendment for 0.11.0 (`BetterContinents-Guide.pdf`, the chapter
*Amendment: Better Continents 0.11.0*).

> **Human:** **An upgrade changes the human's world, and every player who joins it afterwards needs Better Continents 0.11.0.**
> Do not suggest it unprompted, say so plainly when you do, and never run `biomeupgrade confirm`, `bc upgrade map ... confirm`
> or `bc upgrade clear confirm` unless the human asked for that change on that world. Read the dry run with them first. As with
> baking, the dry run is the default and `confirm` is a word the human decides to write.

## At your level

| Level | Checking the install | Upgrading a world |
|---|---|---|
| **Talk** | ask the human for the log lines named in part 1 | give the human each command as text; they run it on the server or host and paste the output back; you read it before the next step |
| **Files** | read `BepInEx/LogOutput.log` and `BepInEx/config/BetterContinents.cfg` | the same as Talk: the commands run in the game's console or the server's, not in a shell |
| **Commands** | `grep` the log (part 1) | the same: you can read the server's log and the backup folder, but `biomeupgrade` is a console command |
| **Game** | the world is built, the log read | you read the dry run's output from the log (every answer line is logged as `[biomeupgrade] <text>`) and tell the human what it says |

## Part 1. Valheim 1.0.30 and the whole package

0.11.0 does not support Valheim 1.0.21: it would throw where the game changed (a zone location's name, and the ZDO data store).
The server and every player must be on Valheim 1.0.30 too, as the game itself requires.

Valheim 1.0.30 also removed two members that mods built for 1.0.21 call, `SoftReference<T>.Name` and
`BinarySearchDictionary<K,V>.SetValue`. A mod that calls one fails with `MissingMethodException` the first time the method that
holds the call runs. `patchers/BetterContinents.Compat.dll` gives the game's assemblies those two members back, in memory only
and only where they are missing. **A profile that holds only `plugins/BetterContinents.dll` has no patch**: install the package
whole. Jotunn 2.30.2 still needs it (3 call sites) and so does The Wastes 0.0.1 (8); Expand World Data 1.82.0 no longer does.

| Setting | Section | Default |
|---|---|---|
| `Mod Compatibility For Valheim 1.0.30` | `[07 BetterContinents.Misc]` | On (read as text when the game starts: change it, then restart) |

What good looks like in `BepInEx/LogOutput.log`. The patcher's lines come from the source `BetterContinents.Compat`: one for each member
added, and one for each mod that calls them. *Sample (real, the lab's dedicated server on Valheim 1.0.30 with BepInEx 5.4.2360, 2026-11-25):*

```
[Info   :BetterContinents.Compat] Better Continents: SoftReference<T>.Name (renamed `name` in 1.0.30): get_Name added (forwards to get_name)
[Info   :BetterContinents.Compat] Better Continents: BinarySearchDictionary<K,V>.SetValue (removed in 1.0.30): SetValue added (add or update; false only when the key exists with an equal value)
[Info   :BetterContinents.Compat] Better Continents: Jotunn 2.30.2.0 (ValheimModding-Jotunn) calls the removed members at 3 call site(s) in 2 method(s): the shims make them run on Valheim 1.0.30.
```

and, with the switch off: `Better Continents: 'Mod Compatibility For Valheim 1.0.30' is off: the game's assemblies stay as they
are.` A failure reads `the compatibility shims for Valheim 1.0.30 failed (...); nothing was added.`

> **Check:** `grep -E "Loading \[Better Continents|BetterContinents.Compat" <profile>/BepInEx/LogOutput.log`. You want the
> version line to say 0.11.x and, if any mod needs the patch, one `added` line for each member. Both missing means the package
> is not whole, or the game did not start.

> **Rule:** **Stage the package, not the DLL.** If you or a script copy files into a profile, copy `patchers/` as well as
> `plugins/`. The staging script of this workspace, `stage-into-gale.sh`, was written for the DLL alone: it takes the path of
> `BetterContinents.dll` and writes that file and the config, and it does **not** copy `patchers/`. After you use it, copy
> `patchers/BetterContinents.Compat.dll` into the profile's `BepInEx/patchers/Wubarrk-BetterContinents/` (Gale's layout, as for
> other mods' patchers) yourself.

## Part 2. Settings version 13 and the Ashlands ring fixes

| How the world was made | Its settings version |
|---|---|
| By 0.11.0, From Config | 13 |
| By 0.11.0, from a folder of your own maps with no `export.cfg` | 13 |
| By 0.11.0, from a world export (its preset, `bc_import`, or a `Directory` with its `export.cfg`) | the export's own: 12 when its maps span what its World Size and Edge Size give, otherwise 11 |
| By 0.10 | 12 (or 11, chapter 10) |

`bc info` prints the version first. Version 13 is the same keyed format as 12, and an older Better Continents reads a 13 as a 12.
A version 12 world keeps its terrain bit for bit. On a version 13 world that is laid out to its World Size, the Ashlands follow
the layout as their ring does:

- the width of the Ashlands' land (7,500 m in the game) and the belt round their ring (1,000 m) are multiplied by
  World Size / 10000;
- the Ashlands' coast ramps from the world's radius + 150 m, as the game's does (10,150 m on a 10 km world), where an older world
  ramps from the edge's total radius.

At the default 10 km size the multiplier is 1 and the first change is nil. On a bigger world it is not: a 20 km world's Ashlands
land is 15,000 m wide, not 7,500 m.

> **Trap:** **A world rebuilt from an export is made as the export's own version.** Rebuild the export of a version 12 world and you
> get version 12, with the pre-0.11.0 Ashlands; the export's maps carry the ground and the version carries the rules. This is
> intended. Read `bc info` before you trust the Ashlands you measured on another world.

> **Check:** If you measured the Ashlands' terrain (its land width, its coast) on a 0.10 world of a size other than 10 km, it
> does not hold for a version 13 world of that size. Measure again on a world made by 0.11.0. This chapter did not re-measure it.

## Part 3. Adding a biome to a world the human already plays

The upgrade core adds a new biome to a world that exists, without changing explored ground. It needs Expand World Data with the
biome's yaml and its `Biome data` switch on, a registered biome rule (Better Continents has a built-in one for The Wastes, and a
mod can register its own), and the same Better Continents version on the server and every player.

`biomeupgrade` runs on the server or the host; an admin (a name in `adminlist.txt`) can send it from a client. It is not a cheat
command, so it needs no `devcommands`.

| Step | Command | What it does |
|---|---|---|
| 1 | `biomeupgrade` | the **dry run**: it writes nothing. PASS or FAIL for each precondition, then the plan: pin **a** (an inner radius) against pin **b** (hole zones), what each would lose, the foreign locations still unplaced inside the region, a recommendation |
| 2 | `biomeupgrade confirm a` or `confirm b` | backs the world up, saves the snapshot of every explored zone, removes the unplaced foreign locations inside the region, writes the state into the world's save, deletes the minimap cache. It ends with `RESULT DONE. RESTART THE SERVER NOW.` |
| 3 | restart the server | the running world keeps its ground until then; every client gets the state when it connects after the restart |
| 4 | `biomeupgrade locations` | after the restart: places the biome's own locations in zones that are not generated yet; it refuses while the upgrade is still Off |
| 5 | `biomeupgrade status` | what is running and what is stored |

`bc upgrade plan|confirm a|b|locations|status` is the same command.

Two answers to expect from step 2, and what each means (the texts are the code's):

```
biomeupgrade confirm REFUSED: <n> boss/vegvisir location(s) would land in the new region (<names>). Nothing was written. Add the word 'force' to remove them anyway.
biomeupgrade confirm ABORTED: <n> zone(s) touching the new region were generated while planning (players are exploring). Nothing was written; run confirm again.
```

**REFUSED** is the human's decision (`force` removes those locations): show them the names. **ABORTED** is routine: run `confirm` again.
Never add `force` yourself.

**The backup.** `confirm` copies the world's folder, counts and compares the files, and stops if anything is missing. It goes to the
save data folder, next to `worlds_local`: `BiomeUpgrade-backups/<world>-<label>-<local time>/` for a world without Better
Continents (a vanilla or New Dawn world), `BiomeUpgradeBackups/<world>_<label>_<UTC time>/` for a world that uses it. A Steam Cloud
world cannot be backed up this way. The copy is there to restore from; this chapter did not test a restore.

**Who can join.** A world with no upgrade, or an upgrade that is Off, asks nothing of anyone. A world with a running upgrade (mode
Native or Upgraded) refuses a client that does not carry the core: the game's "Incompatible version" screen, which with Jotunn
installed also lists `Better Continents 0.11.0 was not loaded on your game`. The server's log names the player:

```
BiomeUpgrade: refused <name> (<id>): this world has an upgrade state (<biome>, <mode>) and the client has no upgrade core (it needs Better Continents 0.11.0 or newer).
```

Tell the human before `confirm` that every player will need Better Continents 0.11.0 from then on.

The core's settings are in `[13 BetterContinents.BiomeUpgrade]`: `Verbose Log` (off), `Built-in Wastes Rule` (on) and
`Fit Location Windows To The World Radius` (on), beside the two pole settings of part 5.

> **Check:** After the restart, `biomeupgrade status` says the upgrade is running, and a client with Better Continents 0.11.0
> joins. The alt-biome sectors on the border of the new biome have **not** been measured to come out the same in explored zones:
> do not promise that.

## Part 4. A painted region

A world that uses Better Continents can stage the region where the biome is to appear, from a picture. The picture is a biome map
in the world's map geometry (the one `bc b fn` reads), with its legend file beside it. Only the pixels of the biome you name count.
Better Continents registers the biome `wastes` in The Wastes' minimap colour `D99940`: a pixel of exactly that colour is the biome,
and a legend entry for the biome or the colour always wins. The package holds a sample, `samples/wastes/biomemap.png` and
`biomemap.txt` (1,024 px, the two wedges of `expand_world_wastes.yaml`: 60 degrees, from 0.77 of the world radius).

| Command | What it does |
|---|---|
| `bc upgrade map <picture> biome=<name>` | a dry run: how many cells of the map the biome covers |
| `bc upgrade map <picture> biome=<name> confirm` | stages the region in a file of its own in the world's folder, `BetterContinentsUpgrade`, and loads it into the running world. No ground changes now |
| `bc upgrade clear confirm` | takes a staged region out |
| `bc upgrade` and `bc upgrade help` | its state; the words |

The world's settings and maps are not touched, the previous copy of the file is kept as `.old`, and an older Better Continents never
opens it. From the next start after `biomeupgrade confirm`, the biome appears where the region says **and** the ground is not
explored; it applies only to land (the sea, the Ashlands and the Deep North stay). `bc` is a cheat command, registered for the host
only; a client and a Steam Cloud world are refused with the reason.

> **Human:** **A biome change re-terrains explored land.** `bc regen` says so before it starts when it names an Expand World Data
> biome or the world holds an overlay. Its protections are unchanged; chapter 6 has its words.

## Part 5. The poles, and why they are usually not yours

On a world that Expand World Size stretches (`Stretch world` other than 1) and that does **not** use Better Continents, such as New
Dawn, the Deep North's snow paint, the calm sea, the water shader's red and calm circles, and EnvMan's Ashlands and Deep North
weather now follow the stretched poles (at a stretch of 2: z = -16,000 m for the Ashlands and +16,000 m for the Deep North). The
ground is not touched. This is a fix for worlds you did not make with maps; a Better Continents world's rings follow its own layout (chapters
3, 10 and 13).

| Setting | Section | Default |
|---|---|---|
| `Fix Poles On Stretched Worlds` | `[13 BetterContinents.BiomeUpgrade]` | On |
| `Pole Shader Swap (experimental)` | `[13 BetterContinents.BiomeUpgrade]` | **Off** |

**Since 0.11.2 the shader swap also covers a Better Continents world laid out to its own World Size** (made since 0.10, World
Size other than 10000, no Expand World Size). The game's shaders draw the Deep North's snow look on trees, rocks, build pieces
and the ground outside a circle compiled into them (12,000 m round a point 4,000 m south of the centre, in real metres), while
such a world's own rings are World Size / 10000 times the game's. With the swap on, the copies are made for that scale: on a
World Size of 24000 the centre is 9,600 m south and the radius 28,800 m, so the look begins at z = +19,200 m on the axis. The
pole fixes stay off there (the world's weather, snow paint and sea already follow its own rules), and the water shader's copy
is never used. **It stays a circle:** a Deep North that the biome map paints somewhere else (an island, or land south of the
scaled circle) gets no snow look, and land of another biome north of the circle does. Checked offline only as of 0.11.2.

**Since 0.11.2, on a world whose Deep North or Ashlands are painted, the swap goes by region** (`Pole Shader Regions`, on by
default, same section; it does nothing unless the swap is on). A biome map, or a cold map or a heat map with a scale above 0,
makes it so. The rings are then taken out of the shaders: each tree, rock and build piece gets the Deep North's look where `IsDeepnorth` says so (the cold map, else the biome map's Deep North), the Ashlands'
look where `IsAshlands` says so (the heat map, else the biome map's Ashlands), and neither elsewhere. So a painted Deep North
island is snowed on and nothing else is. The ground takes no region's look: it is drawn as its biome everywhere (land outside
the game's snow circle was bare brown earth before). The edge of a look is soft and wanders some 40 m to either side of the
painted border, an object keeps the look of the place where it appeared, and the water is not touched. `bc_poles at <x> <z>` says
which look a place gets. Seen in a game on Direct3D 11 only as of 0.11.2: say so to the human.

`bc_poles` prints the state (since 0.11.2 with a `shader rings` line: the scale, where it comes from, where the snow look
begins, whether the swap is on) and `bc_poles at <x> <z>` what each consumer answers at a real position, tagged `[poles]`.
`bc_poleshader` prints the swap's state, and `bc_poleshader near [metres]` lists the renderers around the player.

> **Human:** **Pole Shader Swap is experimental. Never switch it on for the human.** It makes patched copies of the game's own shaders
> from the game's files on their machine (once, in the background, in `BepInEx/cache/BetterContinents/poleshaders`), and it is not
> proven in a game on every graphics API nor checked on Windows. A dedicated server skips it.

## What was not checked

- **Windows.** No part of 0.11.0 was run on Windows (a tester's run is still to come). Do not tell a Windows human it works.
- Tested on Valheim 1.0.30 on Linux: Expand World Data 1.82.0 and Upgrade World 1.88. A dedicated server on BepInEx 5.4.2360 loaded the
  patcher in the real preloader with no `MissingMethodException`, and a client joined it in 49 seconds (the sample in part 1 is that log).
  The patch was also checked offline against Expand World Data 1.80 and 1.81 and Upgrade World 1.87.
- **Appendix C, the game data,** was extracted from Valheim 1.0.15 (the location and alt-biome lists) and was **not re-extracted for
  1.0.30**. The numbers of chapters 3 and 5 hold for 1.0.15; whether 1.0.30 changed any is not assessed.
