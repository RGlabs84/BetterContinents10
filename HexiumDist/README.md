<!-- README schema v3 -->
<!-- README schema v3.1 -->
<!-- README schema v4 -->
# 🗺️ Better Continents

![ᛒ BETTER CONTINENTS · SHAPE THE TENTH REALM](https://img.shields.io/badge/BETTER_CONTINENTS-SHAPE_THE_TENTH_REALM-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgMUw4IDRMMyA3TDggMTBMMyAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjODNhZmJmIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)
![VERSION · 0.12.0](https://img.shields.io/badge/VERSION-0.12.0-8b1e1e?style=for-the-badge&labelColor=1b1b1b)
![CLIENT + SERVER · SERVER-SYNCED](https://img.shields.io/badge/CLIENT_%2B_SERVER-SERVER--SYNCED-1f4e79?style=for-the-badge&labelColor=1b1b1b)
![VALHEIM · 1.0](https://img.shields.io/badge/VALHEIM-1.0-2e5e3a?style=for-the-badge&labelColor=1b1b1b)
![REQUIRES · BEPINEX](https://img.shields.io/badge/REQUIRES-BEPINEX-b8860b?style=for-the-badge&labelColor=1b1b1b)

| 🖼️ **16,384 px** | 📏 **to 65,000 m** | 🧩 **Any biome** | 🔄 **Synced** |
|:-:|:-:|:-:|:-:|
| the biggest map the game will read | World Size + Edge Size | Expand World Data's too | the server sends the world to every player |

> *"The Allfather did not carve the Tenth Realm in a single stroke. With hammer and chisel, the jagged peaks were raised, deep fjords torn open, and ancient oceans poured into the abyss. Take up the chisel, Viking, and shape the continents to your will."*

### Shape the continents to your will.

**Better Continents** is a total procedural and bitmap overhaul of Valheim's world generation. It gives world builders, server administrators, and cartographers complete control over terrain generation—allowing you to replace or augment vanilla landmasses with custom heightmaps, bespoke biome layouts, precision spawn placements, and intricate multi-layered noise. 

Whether you want to import a real-world map of Earth, recreate Middle-earth, sculpt realistic mountain ranges, or carve an unforgiving archipelago for a hardcore survival campaign, Better Continents makes it possible.

![The large map of a hand-made Better Continents world, the whole disc in view, with green continents, snow and lava](https://raw.githubusercontent.com/RGlabs84/BetterContinents10/v0.12.0/screenshots/01-whole-world-map.jpg)

*The whole of a hand-made 24,000 m Better Continents world on the large map.*

---

![ᛞ NEW IN 0.12.0 · ONE FIX, ONE OWNER](https://img.shields.io/badge/NEW_IN_0.12.0-ONE_FIX%2C_ONE_OWNER-8b1e1e?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAyVjEyTDkgMlYxMkwxIDIiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2JmODM4MyIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

**Update the server and every player together: from 0.12.0 both sides need Better Continents 0.12.0 or later.** A server refuses a player without it, and a player with it is refused by a server without it.

**Better Continents' pole fixes are the ones in force, whatever else is installed.** Expand World Size 1.47 and Expand World Data 1.86 took copies of them, and two mods then patched the same places of the game. On a stretched world the calm sea of the Deep North was divided twice and was gone; the snow paint and the weather depended on which mod happened to patch first; and on a world Better Continents shapes, the rings' wobble went from 100 m to 1 % of the world's radius and their gaps from 400 m to 4 %, which moved the Ashlands' terrain along the rim of a big world.

| The fix | How it is held now |
|---|---|
| **snow paint and weather** | their ring questions are claimed before any plugin is loaded, by the small preloader patch that comes with Better Continents (`Claim Pole Fixes Early`, on by default; off, or without the patch, Better Continents claims them with patches that run first) |
| **the calm sea you feel** | the position is divided once, after every other mod's patch |
| **the rings of your Better Continents world** | every ring number is Better Continents' own (radius, centre, wobble, gap); another mod's settings for them change nothing there |
| **the pole shader swap** | one swap at a time: with `Pole Shader Swap (experimental)` on, another mod's copy of it is held and gets its turn back when Better Continents' goes off |
| **settings every player must share** | are the server's now: nine of them, with `Lock Configuration` (on by default) so that only the server and its admins change them, also while the server runs |

![Seen from above, snow-laden trees and snow ground at the Deep North's border, with sandy plains and green trees beyond](https://raw.githubusercontent.com/RGlabs84/BetterContinents10/v0.12.0/screenshots/02-deep-north-border.jpg)

*The Deep North meeting the plains with the pole shader swap on: each side is drawn in the look of its own region.*

Nothing is applied twice, in any load order, with either mod, both, or neither. The log says it plainly: one line per fix names who is in force and why, in place of the warnings 0.11.2 printed when another mod had simply patched first. The other two mods will say in their own logs that they found nothing to patch (`Failed to find a call to IsDeepnorth`, `failed to find the constant`); that is expected.

**The pole shader swap is the server's now.** `Pole Shader Swap (experimental)` and `Pole Shader Regions` were each player's own; from this version the server's values decide for everyone, and an admin can change them while the server runs. Both stay as they were in single player. `Allow Pole Shader Overrides`, which lets another mod decide the looks, ships off.

**For mod authors: an API to ask, so nobody has to copy.** `BetterContinents.WorldApi` answers the world's radius, edge and stretch, where its Deep North and Ashlands are, each ring's numbers, and who owns each fix; `WorldRegionShader.API` answers whether a shader is one of the swap's copies and which look a place gets. Both are read only and safe to call when Better Continents has nothing to do with the world. The details are further down, and in `docs/API.md` in the repository.

🔹 **Checked for 0.12.0:** offline, against the real Expand World Size 1.47.0 and Expand World Data 1.86.0, with each mod patching first in turn; the claim of the preloader patch on the game's real client and server assemblies; and a dedicated server, alone and beside Expand World Data 1.86. **Seen in the real Windows client on 2026-12-07 (Direct3D 11):** Better Continents alone, 75 checks passed of 77 (the 2 not assessed need a real key press and a real mouse drag: **Esc** closing the window, and dragging it); and beside Expand World Data 1.86, 51 passed of 51 (who is in force for each fix, and each place getting the look of its region). **Still not seen in a game:** Expand World Size 1.47 beside it, a second player joining a 0.12.0 server (the version check and the synced settings arriving), and the nine translations read by a native speaker.

**The windows, the loading plate and your language.** The export, import and baking window (**F7**) now behaves like the game's own menus: drag it by any empty part and it remembers where you put it, **Esc** or its Close button closes it (and only it), the hint of what is under the pointer floats at the pointer, the mouse wheel scrolls it without zooming the camera, and you stand still while it is open.

![The F7 window on its Export this world tab: the list of maps, the encoding settings, a Close button and a footer line](https://raw.githubusercontent.com/RGlabs84/BetterContinents10/v0.12.0/screenshots/03-export-window.png)

*The F7 window: a Close button and a footer line say it closes with Esc or F7 and that any empty part drags it.*

The plate you see while Better Continents loads a world's settings or its baked pieces from a server is restyled to match: dark with a thin gold edge, a slim bar that fills in gold.

![The loading plate over a snowy scene: a dark bar with a thin gold edge and a gold progress bar at 42 percent](https://raw.githubusercontent.com/RGlabs84/BetterContinents10/v0.12.0/screenshots/04-loading-plate.png)

*The restyled loading plate, drawn with a sample line during play: dark, a thin gold edge and a slim bar that fills in gold.*

And everything Better Continents draws on your screen follows the game's language: English and nine more (German, French, Spanish, Brazilian Portuguese, Russian, Polish, Simplified Chinese, Korean, Japanese). **The nine are machine translations**; the *Windows and languages* section in the Toolbox says how to fix a word or add a language.

![The same F7 window with every text in Japanese: the tabs, the list of maps, the encoding block and the Close button](https://raw.githubusercontent.com/RGlabs84/BetterContinents10/v0.12.0/screenshots/05-window-japanese.png)

*The window with the game's language set to Japanese. The nine translations are machine translations.*

**Since 0.11.0:** a world you already play can get a new biome without changing the ground you have explored, with nothing else to install. Biome mods get an API. And on a world that Expand World Size stretches, the Ashlands and Deep North weather, sea and snow now sit where its poles are.**

| You | It |
|---|---|
| **are on Valheim 1.0.21 or older** | Better Continents 0.11.0 is built for **Valheim 1.0.30** (network version 42) and does not support 1.0.21: it would throw where the game changed (zone locations, the ZDO data store); stay on 0.10.x until you update the game |
| **use mods built for Valheim 1.0.21** | Better Continents includes a small preloader patch (`patchers/BetterContinents.Compat.dll`, next to `plugins/BetterContinents.dll`; install the whole package) that lets mods built for Valheim 1.0.21 that use `SoftReference.Name` or `BinarySearchDictionary.SetValue` (for example Jotunn 2.30.2, and Expand World Data 1.80 and 1.81; Expand World Data 1.82.0 no longer needs it) run on 1.0.30 until they are updated. It adds the two removed members to the game's assemblies in memory only, and only where they are missing; `Mod Compatibility For Valheim 1.0.30` (on by default, read when the game starts) turns it off |
| **have a world already, Better Continents or not**¹ | the upgrade core is part of Better Continents now (the BiomeUpgrade mod is no longer a separate package): `biomeupgrade` snapshots what you explored and `biomeupgrade confirm` adds the biome only where the ground is not explored. A world that uses Better Continents can also stage a painted region with `bc upgrade map` |
| **run a server** | a player who does not have Better Continents 0.11.0 or later is refused on a world that has an upgrade, with the game's own version error (an older core is told why). A world with no upgrade asks nothing of anyone |
| **paint a modded biome** (any Expand World Data biome) | a biome map reads the colours its legend names; Better Continents also registers the biome name `wastes` in the colour `D99940`, so a map needs no legend entry for it; a sample map is in the package under `samples/wastes/` |
| **write a biome mod** | `BiomeApi.RegisterBiome`, `CoversBiome` and `EdgeDistance`, and `BiomeUpgrade.Game.Api` (the core's public types keep their names) |
| **play on a stretched world such as New Dawn** | with `Fix Poles On Stretched Worlds` on (the default) the snow paint, the calm sea, the sea's red and calm circles, and Ashlands and Deep North weather follow the poles the biomes use (twice as far out at a stretch of 2). The ground is not touched |
| **run Expand World Data 1.79 or later** | works as in 0.10.7; the log line names the types the bridge found, and says so when the BiomeManager class or the world's size cannot be reached |
| **make a world bigger than 10 km** | a new world's Ashlands follow its size: the width of their land and the belt round their ring grow with the world, and the coast ramps as the game's does. Worlds you already have keep the terrain they have |
| **use `bc regen`** | a regen that may re-terrain explored land because the biome changed says so first |

¹ With Jotunn installed, a player refused for not having Better Continents now sees it named in Jotunn's version panel (only while the world has an upgrade; a world without one asks nothing of anyone).

🔹 **Checked offline:** the distance field against brute force, the overlay and its file, the core's own 151 checks, the one-Harmony-instance rule (no patch of the core can be applied twice), the join gate's rule, the upgrade planning against a live overlay, the pole fixes on a 20 km stretch-2 grid and on the game's own code, the bridge against Expand World Data 1.73, 1.79, 1.80, 1.81 and 1.82.0, and the compatibility patch against Expand World Data 1.80 and 1.81, Jotunn 2.30.2 and Upgrade World 1.87 and 1.88. **Tested on Valheim 1.0.30 on Linux:** Expand World Data 1.82.0 and Upgrade World 1.88; and a dedicated server that loaded the compatibility patch in the real BepInEx 5.4.2360 preloader (0 `MissingMethodException`) with a client joining it. **On Windows** (since 0.11.2, and again for 0.12.0): the real Windows client runs Better Continents, its preloader patch and the shader swap unattended on a new world made from maps, on Direct3D 11; what has not been seen there is listed in the NEW IN section above.

---

![ᚾ BEFORE YOU INSTALL · READ THIS](https://img.shields.io/badge/BEFORE_YOU_INSTALL-READ_THIS-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTIgNUw4IDkiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2Q3YmM3OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

* 🎮 **Better Continents 0.11.0 needs Valheim 1.0.30** (network version 42, the build of 2026-11-25). Valheim 1.0.21 is not supported; the server and every player must be on 1.0.30 too, as the game itself requires.
* 💾 **Back up your worlds** (`worlds_local/<World>`) before you change versions.
* 👥 **Update the server and every player together.** They must all run the same Better Continents version; anyone else is refused when they join.
* 🧩 **Install the whole package.** `patchers/BetterContinents.Compat.dll` goes next to `plugins/BetterContinents.dll` (a mod manager does it for you). A server that runs a mod-list enforcer, an anti-cheat that lists the files it allows, has to allow the patcher too.
* ↩️ **Some 0.10.3 worlds can't go back to an older version:**
  * a **wide world**: every new world past 16,350 m (unless `Wide Sectors` was Off), and any older one converted with `Wide Sectors` = On. An older Better Continents opens it as a world without Better Continents (vanilla terrain), and if an older version, or the game alone, saves it, its objects are written twice (two of every chest).
  * a world made with **fine heights**: 0.10.0 to 0.10.2 can't read it and give it vanilla terrain.
  * a world read at a **Heightmap Amount above 5** opens in older versions without the high-terrain rules: on ground higher than 3,000 m, a player counts as being inside a dungeon. A world whose `High Terrain` is On or Off opens in them as a world without Better Continents.
  * a **compact** world can't be read by 0.9 (it gets vanilla terrain); every 0.10 version reads it.
* 🧱 **A world with baked pieces needs 0.10.4 or later.** An older Better Continents opens it as a world without Better Continents (vanilla terrain), and the game alone opens it without its layer: either way baked pieces are neither drawn nor solid there. The world's settings and layer stay in its files, and 0.10.4 reads them again. Before you remove Better Continents from a world, run `bc_bake unbake world confirm` in it.
* ⬆️ **Coming from 0.9.x?** Worlds you already have keep generating as they did under 0.9.4; only worlds made with 0.10 get the new behaviour. What changes and what does not.

<details>
<summary>⬆️ <b>Upgrading from 0.9: which world behaves how</b></summary>

An existing world keeps generating its terrain, biomes and locations as it did under 0.9.4. Every world stores a settings version in its `BetterContinents` file, and each new-world behaviour switches on only for version 12 or later, which is what 0.10 gives a world it creates (0.11.0 makes version 13: the same as 12, with the Ashlands' ring fixes on top). A world made by 0.9.x is version 11, follows the 0.9.4 rules and is saved as 0.9.4 saved it. Not every world made in 0.10 is version 12: one made from a preset of version 11 or older (the four presets that ship with the mod are version 7 files), from an export of a world resized under 0.9.x or made under Expand World Size at another size, or with `Override version` 11 is version 11 (see Which version is my world?). A few changes reach every world: memory use, water depth, the edge of the world, zone regeneration after `bc` changes, the config, and the vegetation twin guard (new zones only).

What a version 12 or 13 world gets that a version 11 world does not (`BetterContinents-Guide.pdf` has every row):
* **Terrain and maps:** the maps span 2 × (`World Size` + `Edge Size`), the land dropping away over the edge (21,000 m at the default 10000 / 500, which is what a version 11 world's maps always span); `Heightmap Alpha` blends a 16-bit heightmap with the game's terrain.
* **Biomes and Expand World Data:** `Biome precision` up to 31 (cells of 2 m; a version 11 world uses at most 5); Expand World Data's altitude rules, lava biomes and ground names apply, and its biomes are stored by name.
* **Locations and the start:** a pin lands on the pixel nearest its middle, and the start is placed before the pins.
* **Layout:** the alt-biome grid, location search, biome bands, Ashlands and Deep North rings, lakes, streams and minimap scale to the world when `World Size` or `Edge Size` is not 10000 / 500.
* **Storage:** maps are held as tiles in memory, `Compact Maps` can apply, and the file is saved as version 12 or 13 (0.9.x reads it as version 11 and cannot read a Compact Maps one).
* **Export:** `Default Heightmap Amount` is 1 (it was 2); a `.bcworld` file of a version 12 world is accepted by 0.10 and later only.

Most of this matters only when you use the feature. At the default `World Size` and `Edge Size`, with no Expand World Data, no `Heightmap Alpha`, `Biome precision` of 5 or less, no location map and no `heightmap-fine.png`, a version 12 world generates the same as a version 11 one.

### Which version is my world?
* **Read it.** `bc info` (console, F5; `bc` needs `devcommands` and runs only on the host) prints `Version 11`, `Version 12` or `Version 13` first; on a joined player's machine, with the Server Devcommands mod, it shows the settings the server sent. The BepInEx log (`BepInEx/LogOutput.log`) prints the settings, whose first line is that `Version` line, when a world loads or is created, and when the server sends the settings to a joining player. A world with no `BetterContinents` file in its folder is vanilla and has no version. A world from a much older Better Continents shows a number below 11 until it is loaded again after its first save.
* **From Config** (no export folder): a new world is version 13 (12 before 0.11.0), unless `Override version` says otherwise.
* **Version 13 (0.11.0).** A world that 0.11.0 creates, from the config or from a folder of your own maps, is version 13: the same keyed format as 12, plus the ring fixes (the Ashlands' land and coast follow the world's size, see NEW IN). A version 12 or older world keeps its terrain bit for bit, and an older Better Continents reads a 13 as a 12. A world rebuilt from a Better Continents export takes the export's own version (12 for a 0.10 export), so it keeps the pre-0.11.0 Ashlands; the export's maps carry the ground.
* **A preset file:** the world gets the preset's version, saved as at least 11. A preset saved by 0.9.x makes version 11; one saved by 0.10 from a version 12 world (`bc savepreset`), or made by `bc_import` or an export, makes version 12. **The four presets that ship with the mod (Continents, Pangaea, Swirls, Vanillaish) are old version 7 files, so a world made from one is version 11.** They hold no map files and vanilla's size, where the two versions generate alike.
* **A `Directory`** (`[00 BetterContinents.Debug]`): a folder with an `export.cfg` (a world export, `bc_import`, or an export's own preset) gives version 12 when its maps span what its own `World Size` + `Edge Size` give, and otherwise version 11 (an export of a resized 0.9.x world, or one made under Expand World Size at another size: it is rebuilt as it was only with Expand World Size installed at that size). A folder of maps you made yourself, with no `export.cfg`, makes a new world, version 13 (12 before 0.11.0); the same files give a slightly different world than 0.9.4 made from them, and `Override version` 11 before you create the world gets the 0.9.4 result.
* **`Override version`** (`[00 BetterContinents.Debug]`, empty by default, for testing): a whole number of 11 or more is the version a From Config world gets, the version every world is saved in while it is set, and the one a host sends to joining players. 11 re-saves a version 12 world as 11, which loses what 12 added from its next load; 12 re-stamps a version 11 world, so new zones follow the 0.10 rules and seams are likely where they meet old ones. Leave it empty, on a server above all. Nothing in 0.10 converts a world from 11 to 12.

### Mixing versions
* **Multiplayer.** On a world that uses Better Continents, the server and every player must run exactly the same version of the mod, whatever the world's settings version: a 0.9.x player cannot join a 0.10 server, a 0.10 player cannot join a 0.9.x server, and two different 0.10 or 0.11 releases refuse each other too. A world without Better Continents has no check. Players play the settings version the server sends, whatever their own config says. Update the server and every player together.
* **A 0.10.3 world in an older version.** The list under BEFORE YOU INSTALL says which 0.10.3 worlds cannot go back. Back up `worlds_local/<World>` before you change versions.
* **A version 12 world opened in 0.9.x** is not supported: copy the world folder first. 0.9.x reads it as version 11 (maps spanning 21,000 m whatever `World Size` says, no layout, the heightmap's alpha read as 8 bits), so zones generated from then on follow the 0.9.x rules: a world of non-default size can show seams. Its next save writes the world as version 11, and from then on 0.10 treats it as made by 0.9.x. A Compact Maps world cannot be read at all by 0.9.x: it switches Better Continents off for it and generates vanilla terrain that stays in the world.
* **A 0.9.x world in 0.10 and back.** With `Override version` empty, 0.10 writes a version 11 world's file exactly as 0.9.4 does, so the world opens in 0.9.x as before. `BetterContinents.old` beside the file holds only the save before the last.

### Your BetterContinents.cfg
0.10 and later read your existing file as it is: every key keeps its name and section, and new keys appear in it. A setting is a default for worlds you create afterwards; an existing world uses what it stored. `BetterContinents-AI-Skill.pdf` (appendix B) lists every setting with its default. What changed for an old file:
* `[07 BetterContinents.Misc]`: `Max Map Size` (4096, 8192 or 16384 px; 16384 is the default; each machine's own), `Wide Sectors` (Auto / On / Off), `Compact Maps` (now Auto / On / Off; an old `true` reads as On and `false` as Auto), `Map Memory` (512 MB) and `Upgrade World Radius` (Off by default; when On and Upgrade World is installed, its `World radius` is raised to cover World Size + Edge Size, never lowered).
* `[02 BetterContinents.Heightmap]`: `Heightmap Amount` takes 0 to 81 (was 0 to 5), and `High Terrain` is Auto / On / Off (Auto switches the high-terrain rules on for a world read at an Amount above 5; Off costs a world with high ground the game's limits: no plants, creatures or locations above about 1,000 m, and no terrain, weather or building above 3,000 m).
* `[09 BetterContinents.Export]`: `Largest Size` (4096, 8192 or 16384 px) and `Default Heightmap Amount` (0.01 to 81; an old 2 is set to 1 once, with a line in the log).
* `Debug Reset Command` is empty by default (Better Continents regenerates the zones itself; the old default `zones_reset start` is set to empty once). `Spawnmap File` is only the creature spawn map now. `Start Position X` and `Y` take -1,000,000 to 1,000,000 m. `Fix Water Color` and `Ocean Channels` are gone, with the `bc g fixwatercolor` command; a world that saved them still loads them.

</details>

---

![ᛏ I · THE GROUND](https://img.shields.io/badge/I-THE_GROUND-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTEgNUw1IDFMOSA1IiBmaWxsPSJub25lIiBzdHJva2U9IiM4M2FmYmYiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

Every map and setting below has its own chapter in `BetterContinents-Guide.pdf`, the Guide that ships in the Hexium package (see Documentation & Guides); the chapter is named in brackets.

Where a feature below says *new worlds* or *a world made since 0.10*, it means a settings version 12 world; the worlds you already have keep generating as under 0.9.4. Upgrading from 0.9 says which worlds are which and which changes reach every world.

<details>
<summary>🏔️ <b>Precision Heightmap Layers</b></summary>

Shape mountains, cliffs, and ocean trenches using standard grayscale or RGB image files.
* 🌐 **Base Heightmap:** Sets the continental foundation and sea level contours (Guide: *Heightmap*). Use a 16-bit grayscale PNG for smooth slopes. `Heightmap Amount` (1 by default) takes 0 to 81, giving peaks up to 16,170 m. A pixel gives `(pixel / 65535 * Amount - 0.15 + Lerp(1, -1, Sea Level Adjustment)) * 200` metres on the game's height scale, where the sea is at 30 m. At Sea Level Adjustment 0.5, Amount 1 spans -30 m to 170 m (60 m below the water to 140 m above it) and clips higher ground; Amount 81 spans -30 m to 16,170 m.
* 🏔️ **High terrain:** a world whose heightmap is read at an Amount above 5 gets Better Continents' versions of the game's height rules, so terrain, weather and building keep working on a high mountain, the ground is found at any height, and the game's altitude limits of 1,000 m or more for plants, creatures, locations and grass are lifted. `High Terrain` (Auto, On, Off; Auto is the default) gives them to every Better Continents world (On) or to none (Off); a new world keeps the mode it was made with, and `bc h ht` changes it in a running world.
* 🔆 **Heightmap Alpha** (new worlds, new in 0.10): a 16-bit alpha blends the heightmap with the game's own terrain: where a pixel is transparent, the game's terrain shows. A version 11 world reads the heightmap at 8 bits and ignores the alpha.
* 💎 **Fine heights** (new in 0.10.3, optional): a second picture, `heightmap-fine.png`, the same size in 8-bit grey, adds 1/256 of a 16-bit step to each height, which keeps the gentle slopes of a tall world smooth (at Amount 81 a 16-bit step is 0.25 m). It names the heightmap's CRC-32, so it is used only with the heightmap it was made for. A new world reads it unless `Compact Maps` is Off; the world is then compact and needs 0.10.3 or later. The world export writes it (`fine=auto|off|4|8` in `bc_export`).
* 🌊 **Detail Heightmap (legacy)** and ⛰️ **Rough Heightmap** (Guide: *Flatmap*, *Roughmap*): fine detail for worlds made by old versions, and where the biomes' own rough ground shows through the heightmap. 🎛️ **Blend Modes:** Add, Multiply, Maximum, Minimum and Masked.

</details>

<details>
<summary>🌲 <b>Custom Forest Coverage</b></summary>

Take direct control over tree density and clearings across the realm (Guide: *Forest*):
* 🪓 Specify forest density maps, creating massive open tundra clearings in the Black Forest or thick ancient woods across the Plains.
* 🌲 Override tree generation even in biomes that are normally 100% forested (Swamps, Mistlands, Mountains).

</details>

<details>
<summary>🌊 <b>Global Ocean & Continent Scaling</b></summary>

* 🌊 **Sea Level Adjustment:** Dynamically raise sea level to drown lowland continents into island archipelagos, or lower it to expose vast continental land bridges (Guide: *Global*).
* 🗺️ **Continent Size:** Scales the features of the height layers' noise (Guide: *Global*): a higher value makes them smaller, and 0.5 leaves them as they are. It does not scale a heightmap.

</details>

<details>
<summary>📏 <b>Worlds of Any Size</b></summary>

On a version 12 or later world, `World Size` and `Edge Size` (in `[01 BetterContinents.Global]`; vanilla's are 10000 and 500) lay out the whole world, not only its edge:
* 🗺️ **The maps span World Size + Edge Size** in each direction, and the land drops away over the edge. A version 11 world keeps vanilla's 21,000 m: there World Size only moves the game's edge (the kill zone, the ship's push back and the water's edge).
* 🧭 **The rest of the world is laid out to the size too:** the alt-biome grid and the minimap follow World Size + Edge Size; where locations are searched for, the game's biome bands, the Ashlands and Deep North rings, and the lakes and stream sources follow World Size. `Grid` in `[08 BetterContinents.AltBiomes]` has no effect on such a world.
* 🧮 **A bigger world costs more each time it loads:** it builds a bigger alt-biome grid, on the server and on every client as it joins (about 0.2 GB at a radius of 16,350 m, about 0.8 GB and 25 s at 32,764 m, measured on one machine). `Mode` = `Off` means no alt biomes, not no grid. World Size + Edge Size can go up to 65,000 m; set World Size to how far players will really go.
* 🌍 **Wide Sectors:** Valheim files objects by zone only out to about 16.4 km from the centre; past that, everything shares one list, and further out some saves collide or lose their spawners. `Wide Sectors` in `[07 BetterContinents.Misc]` gives every zone out to 65.5 km its own place in memory and in the save. **Auto** (the default) makes every new world past 16,350 m wide and leaves existing worlds as they are; **On** also converts an existing big world when it loads, one way (the game first saves a copy of the old save); **Off** makes no new wide worlds. A wide world needs 0.10.3 or later (see BEFORE YOU INSTALL). The Guide's *World size and big worlds* chapter has the details.
* 🔌 **With Expand World Size installed,** it sizes and lays out the world and Better Continents leaves the layout to it. Install it on every machine that plays the world or on none; keep its World Stretch at 1 (it magnifies Better Continents' maps). Expand World Size 1.44 and later file objects out to 65 km with their own save grid; Wide Sectors then stays off for that world, and a world saved with Better Continents' wide sectors is not loaded (remove one or the other).

</details>

<details>
<summary>🌊 <b>Waves at Any Size</b></summary>

The game's water shader knows two circles of a 10 km world, written into its code: a calm Deep North sea and a red Ashlands sea. Better Continents' own water reads the world's own rules instead, so a big world's sea has waves and crests to its edge, is calm only in its own Deep North, and is red only where its own hot sea is. It keeps the game's look (colours, glare, foam), works in place on existing worlds, and the waves boats and swimmers feel are the waves that are drawn. It is on only in a world that Better Continents shapes and whose sea is not the game's; a vanilla world, and a world made without maps at the game's own size, keep the game's water exactly. `Own Water` and `Soft Far Sea` are in `[11 BetterContinents.Water]`; `bc_water` explains what is drawn.

</details>

<details>
<summary>🏞️ <b>Lakes and Clearing</b></summary>

Valheim has one water level, so every lake above the sea is a dry hollow. A world can now carry a list of lakes, each with its own height, and Better Continents fills each with the game's own water as you come near: you can swim in it, sail on it, and see it on the minimap and the large map. A `clearmask.bin` keeps trees, rocks and bushes off marked ground such as roads and lake beds. Both come from **Tarn**, by Raven Iron (Wubarrk and NomadicWar), and both are **experimental for now**: they work in the tests and on test worlds, but details may still change, so try them on a copy of a world first. Settings are in `[12 BetterContinents.Lakes]`; `bc_lake` makes and manages lakes; the guide *Water and lakes* has the whole story.

</details>

---

![ᛒ II · THE BIOMES](https://img.shields.io/badge/II-THE_BIOMES-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgMUw4IDRMMyA3TDggMTBMMyAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjODNhZmJmIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

<details>
<summary>🌿 <b>Handcrafted Biome Layouts</b></summary>

Forget vanilla's rigid concentric circles. Draw your world's biomes by painting a simple image map (Guide: *Biome map*):
* 🎨 Assign specific color keys to Meadows, Black Forest, Swamp, Mountain, Plains, Mistlands, Ashlands, and Deep North.
* 🏝️ Paint custom islands dedicated entirely to specific biomes, or craft seamless, realistic climate transitions.
* 🎯 **Biome precision** (working again in 0.9.0): set `Biome precision` from 1 to 5 and the ground follows your biome borders inside every 64 m terrain zone, on a grid of up to 6 x 6 cells (11 m), instead of only at the zone's corners. A version 12 or later world goes on up to 31 (cells of 2 m). Ground textures, grass, vegetation and spawn points follow; heights do not change. 0 is vanilla.
* 🧬 **Expand World Data biomes** (working again in 0.9.3): name the biomes Expand World Data adds in the biome map's legend (`biomemap.txt`) as its `expand_biomes.yaml` does, for example `Badlands: 8B4513`. Give each one a `terrain` in the yaml (without one Expand World Data leaves its ground flat under water). Install Expand World Data wherever the world is played, with the same yaml, and add new biomes at its end: it numbers them in that order. A new world stores the names and follows them if the numbers move; a biome Expand World Data no longer has reads as None.
* 🏷️ **Expand World Data on new worlds:** its altitude rules (a biome's or territory's altitude multiplier and delta, water depth, height limits and lava dip) apply over the heightmap's heights, as they do over the game's own. With a biome map and no heat map, its `lava: true` biomes are hot where the biome map puts them; a heat map decides by heat. The terrain map's legend (`terrainmap.txt`) can name one of its biomes for a ground colour.

</details>

<details>
<summary>🌸 <b>Paint Alt Biomes</b></summary>

Valheim 1.0 layers 32 alt biomes onto regions of your world, such as Dark Meadows, Troll Black Forest, Fortress Mountain and Lox Plains. Better Continents lets you choose where they go:
* 🖌️ Paint an alt-biome map (`altbiomemap.png`) and list its colours in a legend (`altbiomemap.txt`). Every alt biome has a default colour, and the legend is written for you when it is missing.
* 🎯 Every painted area becomes a region of its own. Stack several alt biomes on one colour, keep an area free of alt biomes with `none`, or plant the region under a point with `at x, z`.
* 🎲 Choose how the game places the rest: at random on unplanted land (what you planted counts toward its limits), only what you planted, or no alt biomes at all.
* 🎨 Every release includes a palette file for Krita and GIMP (`BetterContinents.gpl`) and a printable colour chart.
* 🌍 A new world's alt-biome grid covers the whole world, however big (see Worlds of Any Size). `Mode` = `Off` means no alt biomes, not no grid: Valheim builds its grid for every world.

</details>

<details>
<summary>📍 <b>Absolute Location & Spawn Control</b></summary>

Dictate where history begins on your world (Guide: *Spawn map*):
* ⛩️ **Starting Temple:** Pinpoint the exact coordinates of the sacrificial stones and player spawn (Guide: *Start Position*). `Start Position X` and `Start Position Y` accept -1,000,000 to 1,000,000 m, for worlds bigger than vanilla's.
* 💀 **Boss Altars:** Place Eikthyr, The Elder, Bonemass, Moder, Yagluth, and the Queen exactly where your design intends.
* 💰 **Traders & Dungeons:** Place Haldor, Hildir, and crypts on designated islands or mountain peaks.
* 📌 **Exact pins** (new worlds, new in 0.10): a pin on the location map lands exactly on its pixel, where the height and biome maps put it. A pin of several pixels lands on the one nearest its middle, and locations that share a colour are dealt out the same way every time. The start position is placed before the pins, so a pin in its zone cannot take it. A world made from a world export reads its pins where the export wrote them.

</details>

---

![ᛜ VI · BIOMES FROM OTHER MODS](https://img.shields.io/badge/VI-BIOMES_FROM_OTHER_MODS-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxTDkgN0w1IDEzTDEgN1oiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzYWZiZiIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

**Expand World Data's biomes paint like the nine of vanilla: by name, in a biome map's legend.**

| You | It |
|---|---|
| **name it in `biomemap.txt`** | `<name>: RRGGBB`, in any case, with the name Expand World Data's `expand_biomes` yaml gives it: that colour is that biome |
| **leave a registered biome out** | a mod can register a biome name with a colour (`BiomeApi.RegisterBiome`), and a pixel of exactly that colour is the biome; a legend entry for the biome or the colour always wins. Better Continents itself registers `wastes` (the biome of The Wastes by MonkeyMagicMan) in the colour `D99940` |
| **are a mod author** | `BiomeApi` tells you where the biome is and how far from its border, from any thread, with no allocation per call |
| **play a world already** | the upgrade core in Better Continents adds the biome where the ground is not explored (below) |
| **make a new world** | paint it in the map, as above; `samples/wastes/` in the package is a small sample map with two painted wedges |

<details>
<summary>🧩 <b>The API for biome mods</b></summary>

`BetterContinents.BiomeApi`, public and static, safe to call at any time after your plugin's Awake and from any thread. On a world that does not use Better Continents every question is answered "no, 0 m".

| Call | Answer |
|---|---|
| `RegisterBiome(name, colour)` | registers (or re-colours) a biome by its Expand World Data name; overloads take a `Color32`, three bytes, or text (`RRGGBB`, `#RRGGBB`, `r,g,b`). A name the game does not have yet is allowed and does nothing until it exists |
| `CoversBiome(x, z)` | Better Continents puts a registered biome there: the painted map says so, or the world's overlay does and the upgrade core lets it apply there. Also by name or by `Heightmap.Biome` |
| `EdgeDistance(x, z)` | metres to the nearest place that is not that biome, 0 outside it. Also by name or by `Heightmap.Biome` |
| `Registered`, `IsRegistered(name)` | what is registered |

The distance comes from a field made once when the world loads, over the maps' span on a grid of at most 2048 cells, so a cell is about 10 m on a vanilla-sized world: the answer is within a cell of the true distance and changes smoothly. The map's edge is not a border. On an upgraded world the region is the one painted; whether the upgrade core keeps it out of explored ground at a point is part of `CoversBiome`, not of the distance.

</details>

<details>
<summary>🧭 <b>The API for mods that size the world or touch its poles</b></summary>

Two public static classes, bound by name with no reference to the DLL (`docs/API.md` in the repository has the snippet and the full contract). Everything is read only: a world's size, its rings and who owns a fix are decided by the world's own settings, which on a server are the server's and reach a player when they join.

`BetterContinents.WorldApi`, version 1:

| Call | Answer |
|---|---|
| `WorldRadius`, `EdgeSize`, `TotalRadius`, `Stretch`, `SizeSource` | the one size in force, in metres, the stretch that Expand World Size applies (1 without it), and whose size it is |
| `IsDeepNorth(x, z)`, `IsAshlands(x, z)` | whether a real position is in the world's Deep North or Ashlands, by the world's own rules (a ring, a stretched ring, or its maps) |
| `TryGetRing(pole, out centreZ, out radius, out wobble, out frequency)`, `PastRing(pole, x, z)` | a pole's ring in real metres; `true` when the ring is the world's answer, `false` when a map or another mod decides (then ask point by point) |
| `Owner(fix)`, `Owns(fix)`, `Describe(fix)` | who is in force for `snow-paint`, `weather`, `calm-sea`, `rings`, `world-size` and `shader-swap`: `BetterContinents`, `valheim`, or a plugin's GUID. A mod with its own version of a fix stands down while `Owns` is true |
| `InWorld`, `ShapesWorld`, `EnabledForWorld`, `FromServer`, `Changed` | the state of the world, and an event when any answer may have changed |
| `ServerOwnedSettings`, `SettingsLocked`, `SettingsFromServer`, `ModVersion`, `MinimumVersion` | which settings are the server's, whether they are locked, and the version floor |

`WorldRegionShader.API`, version 1 (from the proposal of 0.11.2):

| Call | Answer |
|---|---|
| `Mode`, `RingScale`, `CoveredShaders`, `Changed` | `off`, `scale 2` or `regions`; the scale of the copies' rings; the game shader names covered; an event when copies are loaded or given back |
| `IsCopy(shader)`, `GameShader(shader)`, `CurrentFor(name)` | a copy carries the game's shader name, so identity is asked here |
| `RegionAt(x, z)`, `GroundRegionAt(x, z)` | the look an object, or the ground, gets at a real position now: 0 none, 1 Deep North, 2 Ashlands |
| `SetRingScale(owner, scale)`, `SetRegionSource(owner, regionAt, priority)`, `OverridesAllowed` | another mod says where the looks go. Honoured only while `Allow Pole Shader Overrides` is on (off by default); on a server that switch is the server's, and every player follows it |

In the main menu, and on a world Better Continents has nothing to do with, every question is answered as the game itself would: 10000 m, stretch 1, the game's rings, owner `valheim`, mode `off`.

</details>

<details>
<summary>⬆️ <b>Adding a biome to a world you already play</b></summary>

The upgrade core is part of Better Continents (the BiomeUpgrade mod, 0.1.x, is folded in: delete `BiomeUpgrade.dll` if you still have it; Better Continents takes its patches off and says so in the log). It needs Expand World Data with the biome's yaml, and the same Better Continents version on the server and every player.

**A world without Better Continents** (a vanilla world, a New Dawn world): Better Continents changes nothing in it except the core, and the pole fixes below on a stretched world. The upgrade is the core's own command, `biomeupgrade` (`bc upgrade plan|confirm a|b|locations|status` is the same command). Its state is a hidden key in the world's own save file. Its backup (made automatically by `biomeupgrade confirm`) is a copy of the world's folder in `BiomeUpgrade-backups/<world>-<label>-<time>`, next to `worlds_local` in the save data.

**A world with Better Continents** can also stage a painted region:

1. `bc upgrade map <picture> biome=<name>` (a dry run: how many cells of the map the biome covers) and the same with `confirm` stage the region in a file of its own in the world's folder, `BetterContinentsUpgrade`, and load it into the running world, which changes no ground yet. The world's settings and maps are not touched; an older Better Continents never opens the file.
2. `biomeupgrade` (the dry run: what is explored and what the upgrade would cost, planned against that region) and `biomeupgrade confirm a|b` back the world up (the world's folder is copied to `BiomeUpgradeBackups/<world>_<label>_<time>` in the save data), save the snapshot of the explored ground, and ask for a restart.
3. From the next start of the world the biome appears where the region says and the ground is not explored. Explored ground keeps what it was; the streams and rivers are drawn from the same seeded sequence as before (the overlay is inert while the game places them).

The file follows the world through rename, copy, move and backup, and keeps the file it replaces as `.old`. **The join:** the server sends the region to each player when they join, before their game builds the world. A world that has an upgrade refuses a player who does not run Better Continents 0.11.0 or later: they see the game's own "incompatible version" screen (nothing else can be sent to a game without the core), and the server's log says why; a player whose core is older than the server's is told in words. A world with no upgrade is open to everyone as before. **Not yet measured:** whether the alt-biome sectors on the border of the new biome come out the same in explored zones.

Five settings are in `[13 BetterContinents.BiomeUpgrade]`: `Verbose Log`, `Built-in Wastes Rule` (use the core's own copy of the wedge of The Wastes by MonkeyMagicMan, when no mod registers a rule; a client follows the server's) and `Fit Location Windows To The World Radius`, and the two pole settings, `Fix Poles On Stretched Worlds` and `Pole Shader Swap (experimental)` (see Compatibility).

</details>

<details>
<summary>🛡️ <b>Guards</b></summary>

* **A biome the game's alt-biome dictionary lacks.** The game keeps an entry per biome and reads it without a lookup; a biome of the world's grid with no entry stopped the world's load. Better Continents adds an empty entry for each such biome, with a warning that names it, and as a last net a world whose sector builder still throws a missing-key error loads without alt biomes, with an error in the log, instead of not loading.
* **`bc regen`** that may re-terrain explored land because the biome there changed (it names an Expand World Data biome, or the world holds an overlay) says so first, then runs; its protections (pieces and worked ground, tombstones, players, locations kept whole) are unchanged.

</details>
---

![ᚲ III · THE ENGINE](https://img.shields.io/badge/III-THE_ENGINE-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNOCAyTDMgN0w4IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiM4M2FmYmYiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

<details>
<summary>⚡ <b>Multi-Layer FastNoiseLite Procedural Engine</b></summary>

Under the hood, Better Continents integrates a high-performance [FastNoiseLite](https://github.com/Auburn/FastNoiseLite) layer system:
* 🧩 Stack unlimited noise layers (Perlin, Simplex, Cellular/Voronoi, Value).
* 🎚️ Apply independent frequencies, fractal octaves, domain warping, and masking to each layer.

</details>

<details>
<summary>🎨 <b>In-Game World Architect UI</b></summary>

* 🖥️ Design, preview, and adjust your world directly inside Valheim.
* 👁️ Interactive visual editor shows layer stacking, real-time height visualization, and immediate terrain regeneration.
* 🔄 After each change made here or with the `bc` commands, Better Continents regenerates the world's zones itself, leaving the zones around what players built or worked, and around other players: see Debug Mode & Zone Regeneration.

</details>

---

![ᚷ IV · SHARE, EXPORT, IMPORT](https://img.shields.io/badge/IV-SHARE%2C_EXPORT%2C_IMPORT-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzYWZiZiIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

<details>
<summary>💾 <b>World File Sharing & Presets</b></summary>

* 📁 A world generated with Better Continents keeps its settings and maps inside its own save folder, in a file named `BetterContinents` (see Sharing Maps With Players).
* 🤝 Anyone with the mod can load and explore your shared world identically—no external dependencies or complex editors needed. On a world that uses Better Continents the server and every player must run exactly the same version of the mod (see Mixing versions).
* 🗂️ Presets are complete world recipes (settings and every map) that you pick in the **Better Continents** box of the New World screen. Every world export makes one, `bc_import` makes one from any folder of maps, and `bc savepreset` saves the loaded world's. They live in `BetterContinents/presets/` beside the game's `worlds_local` folder. A preset keeps the settings version it was saved with, so a preset made before 0.10 still makes the world it always made; the four that ship with the mod (Continents, Pangaea, Swirls and Vanillaish) are old version 7 files and make version 11 worlds (Which version is my world?).
* 🌱 A world's settings and maps can be handed to players in advance as a `.bcworld` file (`bc_cache export`), so joining a huge world skips the download; only 0.10 accepts the file of a version 12 world. See Sharing Maps With Players.

![The game's New World dialog with the Better Continents Preset drop-down set to Disabled, under the Name and Seed fields](https://raw.githubusercontent.com/RGlabs84/BetterContinents10/v0.12.0/screenshots/06-new-world-box.png)

*The Better Continents box of the New World screen: the preset drop-down, where a world's preset is picked.*

</details>

<details>
<summary>📤 <b>Export a World to Maps</b></summary>

Turn the world you are standing in, vanilla or Better Continents, into Better Continents image maps that rebuild it, ready to edit in any image editor:
* 🗺️ A 16-bit heightmap sampled the way the game builds its terrain, plus biome, location, forest, heat, cold, alt-biome, lava, moss and ground-paint maps with their legends, the location exclusion mask when the world has one, and an `export.cfg` holding the settings that load them.
* 🗂️ Every export also makes a New World preset named after the world and the time, so you can create a world from it straight away. A `README.txt` in the folder explains every file and the ways to load it, step by step.
* 📐 **Sizes:** 1024, 2048, 4096, 8192 or 16384 px. `Largest Size` in `[09 BetterContinents.Export]` (4096, 8192 or 16384, default 16384) sets the largest offered; the export window hides bigger sizes and `bc_export` refuses them with a message. Heights are encoded for Heightmap Amount 1 and Sea Level 0.5 unless you choose otherwise (`Default Heightmap Amount` in `[09 BetterContinents.Export]`, 0.01 to 81, or `amount=` in `bc_export`): -30 m to 170 m on the game's height scale (its sea is at 30 m, so that is 60 m below the water to 140 m above it), with the waterline at 0.30 of the pixel range. That is the encoding a map made at Better Continents' default settings uses, so exports and such maps can be cut and pasted into each other. Ground above 170 m on that scale (140 m above the water) is clipped, and the export says how many pixels.
* 💎 **Fine heights** : the export can write `heightmap-fine.png` beside the heightmap, with a record that ties it to that heightmap. Choose with `fine=auto|off|4|8` in `bc_export`, or with the Fine heights choice in the export window. Auto, the default, writes 4 bits where one step of the heightmap is more than 1.5 cm, from a Heightmap Amount of about 4.92; below that the export folder is as it was before. `fine=4` and `fine=8` write it at any Amount, and `fine=off` never. `heightmap.png` is the same either way. After editing `heightmap.png`, delete `heightmap-fine.png` or export again.
* 🌐 **For BetterWorlds** : the export also writes the Deep North's cold map (`coldmap.png`; `nocold` leaves it out), the world's `no_spawns_mask.png`, and `world.json` with the size and layout, and its `manifest.json` gains the keys a reader needs; `export.cfg` pins the mountain and Mistlands noise to 0 because the heights already hold it. See What's new.
* 🖼️ **Editor pack** : `bc_export ... editor` also writes `editor/`, the ground as a 32-bit float TIFF with masks, for Gaea and other terrain editors; `bc_import edited` brings the edited height back as a normal export folder. See What's new.
* 🏷️ The exported `heightmap.png` records the Heightmap Amount and Sea Level Adjustment its heights are encoded for, in a PNG text chunk that image editors show and often keep. A new world that reads it at other settings warns in the log, and `bc info` shows the record.
* ⏱️ It runs in the background while you play, and a cancelled export removes its partial files and its preset.
* 🖥️ Start it from the console (`bc_export`) or from the export HUD: a small status box (F9) and a window (F7) with every map explained, a size, memory and time estimate, and a summary of the last export, modelled on Wubarrk's Eye.
* 📁 Every export gets its own folder, `BetterContinents/<world>/export-<time>/` beside the game's `worlds_local` folder, never inside the world's own save folder.

</details>

<details>
<summary>📥 <b>Make a World From an Export</b></summary>

Four ways, from the easiest:
1. **Pick the preset.** In the main menu choose Start Game, pick your character and press Start, then New World; pick the export's preset (`<world> <date> <time>`) in the Better Continents box, and press Done. The preset is a copy of the folder as exported: it keeps working if you move or delete the folder.
2. **After editing the PNGs, `bc_import`.** Open the console (F5) in the main menu or in a world and type `bc_import`: it remakes the preset from your newest export as it is now and selects it. `bc_import list` numbers every export, and `bc_import 3`, `bc_import <world>` or `bc_import <folder>` picks one, including any folder of maps you made yourself. The export window's **Import** tab does the same with buttons.
3. **To keep editing, the config.** `bc_import <number> config` copies the folder's `export.cfg` into `BetterContinents.cfg` (your old file is kept beside it) and selects the preset "From Config", so every new world reads the PNGs as they are at that moment. Pasting `export.cfg` at the end of `BetterContinents.cfg` yourself does the same, with no restart. `export.cfg` lists `Override version` (empty), so an `Override version` you had set is cleared.
4. **Or point `Directory` at the folder** (since 0.9.4). Set `Directory` in `BetterContinents.cfg` to the export folder and create the world with "From Config": the folder's `export.cfg` comes with the maps and wins over your own settings for the keys it lists (edit or delete it to use your own; the log lists what it changed). Before 0.9.4 only the maps came, so an export encoded for Heightmap Amount 2 and loaded at 1 came out almost all ocean.

**Edited in a terrain editor?** If you exported with `editor` and sculpted the height in Gaea or a similar editor, `bc_import edited` writes the new height beside the export as `<export>-edited`, and `bc_import <export>-edited` makes the preset from it (What's new).

A world that already exists keeps the maps it was created with. A world made from an export is a version 12 world when the export's maps span what its own `World Size` + `Edge Size` give, as an export of a version 12 world and a 0.9.x export of a world of vanilla's size do. Otherwise (an export of a resized 0.9.x world, or one made under Expand World Size at another size) it is a version 11 world: its maps span 21,000 m, as a version 11 world's do (an export made under Expand World Size is rebuilt as it was only with Expand World Size installed at that size), and it gets none of the new-world behaviour (Which version is my world?). For step-by-step instructions written for first-timers, see `BetterContinents-Export-Guide.pdf` in the package.

</details>

<details>
<summary>🧭 <b>Map Mods & No-Map Worlds</b></summary>

* 🗺️ The minimap is finished before the game hands it to other mods. It is still drawn on several CPU cores at once; the loading screen simply waits for it, as it does for vanilla's own map.
* 📜 **ZenMap:** cartography tables with hidden biomes and the admin map show the real land and sea, as crafted parchment maps already did. Before 0.9.2, ZenMap copied the map before Better Continents had drawn it, so the tables showed meadows and plains as sea.
* 🕯️ **No-map worlds:** mods that show players a map only at a table or on a parchment, or give admins their map back, get the finished map on every join.
* 🧩 Any mod that reads, copies or restyles the minimap when it loads sees the finished map, and mods that hook the game's map drawing run once, after it is done.

</details>

---

![ᛉ V · GUARDS AND MEMORY](https://img.shields.io/badge/V-GUARDS_AND_MEMORY-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTUgNkwxIDJNNSA2TDkgMiIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjODNhZmJmIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

<details>
<summary>👯 <b>Vegetation Twin Guard</b></summary>

The game fills a zone with trees, bushes, rocks and the like from the world seed, the zone and each plant's name. A zone filled a second time over its own objects (a command that fills zones again, or a save put back together from mismatched files) draws every spot again, and everything in it is doubled: two copies of one plant on one spot.
* 🛡️ **The guard:** in every world made with Better Continents, old ones included, a plant is not placed within 1 m of the same kind of object already standing in its zone, or placed there by another vegetation entry in the same pass. It changes vegetation only, never terrain, and only in zones generated from now on; zones already generated keep what they have. One entry never blocks itself, so vanilla's densities and groups stay for every prefab with one entry, except beside an object of that prefab that already stands in its zone (one of a location placed just before, or of an earlier fill); where two entries place the same prefab (for example a vegetation map's, or an alt biome's added vegetation) a second plant within 1 m of the first is dropped, so such a zone can hold fewer plants than in 0.9.4.
* 🧹 **`bc_twins`** finds and removes the doubles a world already has (see Configuration & Console Commands): the copy nearest the ground stays, nothing a player built is ever removed, and removal runs where the world is.

</details>

<details>
<summary>🗜️ <b>Maps in Memory & Compact Maps</b></summary>

* 🧱 **Tiles, in every world:** Better Continents holds its pixel maps (heights, biomes, forest, spawns, paint, terrain and the rest) in memory as tiles of 128 x 128 pixels, and a tile of one value, such as open sea, is held as that one value. Every value reads exactly as before. Measured on a real 10,501 px heightmap, forest map and biome map, a world holds about 99 MB instead of about 1.32 GB.
* 📏 **Max Map Size** (new in 0.10.3, `[07 BetterContinents.Misc]`): 4096, 8192 or 16384 px (16384 is the default). It sets the largest map this machine reads from a picture file, from the next map read on; it is each machine's own and never part of a world. A bigger map is refused before it is read, with a line in the log (which names this setting when it is below 16384), and the world is made without it. Maps a world has already stored are always read, up to 16,384 px.
* 🗜️ **Compact Maps** (`[07 BetterContinents.Misc]`; Auto / On / Off since 0.10.3, Auto by default): a compact world keeps its maps compressed in memory, decodes each tile when it is first read, and saves and sends its maps compressed. **Auto** makes a new world compact when any of its maps but the location and alt-biome maps is more than 8,192 px across, or when its heightmap has fine heights; **On** makes every new world compact; **Off** none (with a warning in the log when a map is more than 8,192 px across), and `heightmap-fine.png` is then not read. Five 16,384 px maps take 52.6 MB in a compact world file, against 352.5 MB as pictures. It is read only when a world is made (From Config, `bc_import`, or a Directory's `export.cfg`), and a world keeps it for good. **Better Continents 0.9 cannot read such a world:** it would generate its terrain as vanilla.
* 🧠 **`Map Memory`** (also in `[07 BetterContinents.Misc]`; 512 MB by default, 64 to 65536): how much memory this machine lets the decoded tiles of compact worlds take. Past it, the tiles read least recently are dropped and decoded again when read again. It applies at once and does nothing for any other world. One 16-bit 16,384 px map is 537 MB decoded: for a 16k world on a server with memory to spare, use 1024 to 2048.

</details>

---

![ᚠ THE TOOLBOX · QUICK START · HOW-TO](https://img.shields.io/badge/THE_TOOLBOX-QUICK_START_%C2%B7_HOW--TO-1b1b1b?style=for-the-badge&labelColor=8b1e1e&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgNUw4IDFNMyA5TDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZThjMzVhIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

<details>
<summary>🍗 <b>Installation & Setup</b></summary>

### ⚡ Automated Installation (Recommended)
Install using **Gale** or your preferred mod manager directly from [Hexium](https://valheim.hexium.gg/mods/Wubarrk/BetterContinents).

#### 🛠️ Manual Installation
1. Ensure **BepInEx for Valheim** is properly installed in your game directory.
2. Download the latest `BetterContinents.dll` release.
3. Place `BetterContinents.dll` into your `Valheim/BepInEx/plugins/` directory.
4. Dedicated servers running custom maps need Better Continents installed and the world's folder (created in the game client) in `worlds_local/`.

</details>

<details>
<summary>🛠️ <b>How World Generation Works</b></summary>

### 🗺️ Image Map Specifications
Better Continents uses standard image files (PNG recommended) placed in your world configuration folder:
* 📏 **Resolution:** 2048×2048 or 4096×4096 square images provide excellent fidelity for the full Valheim world disc. A map covers the whole world: 2 × (`World Size` + `Edge Size`) across, which is 21,000 m on a vanilla-sized world and on every version 11 world.
* ⚪ **Heightmaps:** Grayscale 8-bit or 16-bit PNG (16-bit gives smooth slopes). Pure black (`#000000`) is maximum ocean depth; pure white (`#FFFFFF`) is the highest mountain summit, at the height `Heightmap Amount` sets.
* 🎨 **Biome Maps:** RGB PNG where distinct color codes correspond to each biome type.
* 🌳 **Forest Maps:** Grayscale PNG where white denotes maximum tree density and black denotes open clearings, with the default `Forestmap Multiply` 1 and `Forestmap Add` 1. With `Forestmap Multiply` 0, black leaves the game's own forest and the map only adds trees. `Forest Scale` sets the size of the game's own forest and clearing patches: 0.5, the default, is the game's own size.

#### 📡 Sharing Maps With Players
See MULTIPLAYER: Better Continents sends the world to each player on join, and `bc_cache export` writes a `.bcworld` file to pre-seed the cache.

</details>

<details>
<summary>🛠️ <b>Debug Mode & Zone Regeneration</b></summary>

Turn on `Debug Mode` in `[00 BetterContinents.Debug]` (off by default) to edit a world's settings live with the `bc` commands. On the machine that runs the world it turns `devcommands` on when you spawn, shows "Better Continents Debug Mode Enabled!" at the top left, and adds a **Better Continents** button to the Esc menu and the large map that opens the settings window (**Alt+F8** does the same). Leave it off for a world you play.

![The Better Continents World Settings window with its buttons, and the red Debug Mode Enabled note at the top left](https://raw.githubusercontent.com/RGlabs84/BetterContinents10/v0.12.0/screenshots/07-debug-window.png)

*The Debug Mode settings window (Alt+F8): a button for each bc command, and the red Debug Mode note at the top left.*

The game fills a zone once and then keeps it, so after each change with the window or `bc`, and on `bc regen`, Better Continents regenerates the world's zones itself. That needs only cheats on (by Debug Mode or by typing `devcommands`).
* 🔄 **Every generated zone is reset,** except the zones within one zone (the 3 x 3 around) of something a player built, a tombstone, ground a player has worked (fields, paths, roads, levelled or dug ground), or you while you are inside a dungeon. A player on another machine keeps the zones their game has loaded around them. A location that reaches into more than one zone is kept or regenerated whole.
* 🧍 **Players, what players built, tombstones and tamed animals are never removed.** The ground follows the new settings everywhere, kept zones included: a change that lowers the ground under a base leaves its pieces in the air (the game breaks a piece that lost its support a few seconds later), and one that raises it buries them. Make big height changes before you build, or away from what you want to keep.
* ⏱️ **The work is spread over frames,** with a line in the console when it starts, on the way and when it finishes. If the world is saved while it runs, nothing is saved half empty: the emptied zones generate again when someone comes near. A zone that was already reset is not brought back when something is built beside it later; `bc regen` again sets a half-placed location right.

It runs in single player or on the host, in a world that uses Better Continents; in a world without it `bc regen` says so and rebuilds nothing. A change made with `bc` or the settings window rebuilds the loaded terrain once first (a second or two of stall; 1.6 s measured), then regenerates the zones. Use the `bc` commands on a test world, or back the world up first. `Debug Reset Command` is empty by default; a console command written there (for example `zones_reset start`, Upgrade World's) runs instead of Better Continents' own regeneration.

</details>

<details>
<summary>🌐 <b>Windows and languages</b></summary>

Everything Better Continents draws on your screen (the export, import and baking window, its status box, the loading plate, its messages, its box in the New World screen) is shown in the language the game is set to: English, German, French, Spanish, Brazilian Portuguese, Russian, Polish, Simplified Chinese, Korean or Japanese. Any other language shows English.

* **The nine translations are machine translations.** No native speaker has reviewed them yet. Corrections are welcome.
* **Fix a word, or add your language, without a rebuild:** the first start writes `BepInEx/config/BetterContinents/Translations/TEMPLATE-English.json`, every text with its key. Copy it to `BepInEx/config/BetterContinents/Translations/<Language>/anything.json` (the folder is the game's own name of the language: `German`, `French`, `Spanish`, `Portuguese_Brazilian`, `Russian`, `Polish`, `Chinese`, `Korean`, `Japanese`, or any other the game has), keep only the lines you change, and keep every `$1`, `$2` in a line. Your file wins, line by line; a broken file is skipped with a warning in the log.
* **What stays English:** the console (the `bc` commands and what they answer), the log, the names and descriptions of the settings in `BetterContinents.cfg` and Configuration Manager (they are the file's keys), the Debug Mode settings window's entries (they are the `bc` commands), and text copied from a record (the last export's summary, what `bc_bake` said). A world that cannot be loaded says why in English.
* **Beside an older version:** nothing changes on the wire. Messages between server and players still travel in English and are shown in your language on arrival; a player on a version before 0.12.0 cannot join a 0.12.0 server in any case (see NEW IN).
* The Debug Mode settings window (Alt+F8) keeps its place too: `Settings Window X` and `Settings Window Y`.

</details>

<details>
<summary>📤 <b>World Export and Import HUD</b></summary>

Turn on `Hud` in the `[09 BetterContinents.Export]` section of `BetterContinents.cfg`, or in Configuration Manager. In a world, **F9** (`Hud Hotkey`) shows or hides a status box: the export's progress, the last export folder and the map pixel you stand on. **F7** (`Window Hotkey`) opens a window with three tabs:
* **Export this world** — every map with a line saying what it holds, all on by default; a size (1024 to 16384 px, up to `Largest Size`), the Heightmap Amount and Sea Level, the fine heights, an estimate of size, memory and time, a **Cold** switch and an **Editor pack** block; then **Start export**.
* **Import an export** — your export folders, newest first. **Make preset** builds a New World preset from one; **Use as config** loads it through `BetterContinents.cfg` instead; an **Editor return** section has **Bring it back**, the buttons for `bc_import edited`.
* **Bake buildings** — the buttons of `bc_bake`: turn the buildings placed in the world into baked pieces that cost the game far fewer objects, with a dry run first and what `bc_bake` said below.

![The F9 status box over a snowy scene, mid-export: the world, Sampling heights 33 percent and the map pixel under the player](https://raw.githubusercontent.com/RGlabs84/BetterContinents10/v0.12.0/screenshots/08-status-box.png)

*The F9 status box while an export runs: its progress, and the map pixel you stand on.*

The window is dragged by any empty part and opens where you left it (`Export Window X` and `Export Window Y` in `[14 BetterContinents.Windows]`, each machine's own; -1 puts it back in its usual place). It closes with its Close button, with **Esc** or with **F7**, and by itself when the inventory, the map or the pause menu opens. While it is open you cannot walk, look or attack, as with the game's own menus; an export or an import that is running goes on after it closes.

Also in `[09 BetterContinents.Export]`: `Allow Export` (on; whether players connected to a server may export; the machine that runs the world always may) and `Default Size` (4096), `Default Heightmap Amount` (1) and `Default Sea Level` (0.5), which `bc_export` and the window use unless told otherwise. On a client connected to a server that runs Better Continents 0.9.0 or later, the server's `Hud` and `Allow Export` replace the client's own.

</details>

<details>
<summary>📚 <b>Documentation &amp; Guides</b></summary>

For deep dives, tutorials, and configuration references:
* 📕 **The Better Continents Guide for 0.10.x:** `BetterContinents-Guide.pdf`, included in this package, with a clickable table of contents.
* 📗 **Export & Import, the easy guide, for 0.10.x:** `BetterContinents-Export-Guide.pdf`, included in this package: illustrated, step-by-step instructions written for first-timers: exporting a world, editing the pictures, cutting and pasting between worlds, Biome precision, and making new worlds from an export.
* 🧱 **Baked buildings, the easy guide, for 0.10.x:** `BetterContinents-Baking-Guide.pdf`, included in this package: baking a base or a town, undo and unbake, town files, servers and the settings, step by step.
* 🌊 **Water and lakes, the easy guide, for 0.10.x:** `BetterContinents-Water-Guide.pdf`, included in this package: the waves of a big world, the settings and the commands, then lakes and clearing (experimental), step by step.
* 🤖 **Map-making, a skill for AI agents, for 0.10.x:** `BetterContinents-AI-Skill.pdf`, included in this package: hand it to an AI agent (Claude, Gemini or another) and it learns the whole map-making craft for Valheim 1.0: what the game demands of a map, how to make one read as natural geography, the generator and checker toolkit (attached inside the PDF), world export and import, baked buildings and town files (with a `placements.bcp` writer and checker), and the traps.
* 🎨 **Colour scheme:** `BetterContinents.gpl` (a palette for Krita and GIMP with every biome and alt-biome colour) and `altbiome-palette.png` (a printable colour chart), included in this package.
* 🚀 **Setup & Quick Start**, ❓ **FAQ**, and a chapter for every image map and every setting — all in the same guide, with a clickable table of contents. The older online docs by Jere Kuusela describe Better Continents 0.7.x (no Valheim 1.0 Deep North, no lava map, no alt-biome planting, no export); everything in them is in the PDF, updated for Valheim 1.0.
* 🌿 [Alt biomes in Better Continents](https://github.com/RGlabs84/BetterContinents10/blob/main/ALTBIOMES.md) — planting alt biomes with colours: the legend syntax, the colour scheme, the quota rule, the commands and the log lines, and what a world laid out to its World Size changes.
* 🔧 [Valheim 1.0 migration notes](https://github.com/RGlabs84/BetterContinents10/blob/main/MIGRATE-1.0.md) — what changed for Valheim 1.0 and what has been verified in play.
* 💬 [Community Discord Server](https://discord.gg/3XW8ZntYzN)

</details>

---

![ᚷ MULTIPLAYER · WHO NEEDS WHAT](https://img.shields.io/badge/MULTIPLAYER-WHO_NEEDS_WHAT-1f4e79?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzOWRiNSIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

The server and every player run the same Better Continents version; the server sends the world's maps and settings to each player when they join. The upgrade core is part of Better Continents, so it is the same version everywhere by construction; a world that has an upgrade refuses a player who does not have it.

<details>
<summary>📡 <b>Sharing Maps With Players</b></summary>

Valheim 1.0 saves each world as a folder, `worlds_local/<WorldName>/`. Better Continents stores the world's settings and image maps inside that folder, in a file named `BetterContinents` (no extension).
* To share a world with players or a dedicated server, copy the whole `<WorldName>` folder.
* A dedicated server cannot create a Better Continents world itself: create it in the game client, then copy the folder to the server.
* 📥 **Players need no copy of the world.** When a player joins, the host or dedicated server sends them the world's Better Continents settings and image maps before the join finishes, and their game caches them, so the download happens once per world revision. A detailed world is tens of megabytes, and Valheim pins every Steam connection to about 150 KB/s, so that first join can take over a minute: `Settings Transfer Rate` raises it.
* 🌱 **Pre-seeding the cache.** `bc_cache export` writes that same data as a shareable `.bcworld` file; a player who imports it (`bc_cache import <file>`) joins with no download at all. The file keeps the world's settings version, so one of a version 12 world is accepted by 0.10 only: 0.9.x refuses it as a bad header. Better Continents also imports every `.bcworld` it finds under `BepInEx/plugins/` (recursively) or in `BepInEx/config/BetterContinents/seed/` when it starts, so a mod pack that contains nothing but a `.bcworld` file (for example "MyWorld-WorldCache") pre-seeds every player who installs it, with no command to run.
* 🗜️ **Compact Maps** (new worlds): a compact world saves and sends its maps compressed, far smaller than the pictures. A new world is compact when a map is more than 8,192 px across or its heightmap has fine heights, unless `Compact Maps` is Off: see Maps in Memory & Compact Maps.

</details>

<details>
<summary>📡 <b>Settings Transfer Rate</b></summary>

`Settings Transfer Rate` (KB512), in `[07 BetterContinents.Misc]` — How fast this machine (the host, or a dedicated server) sends a joining player's Better Continents settings and images over their Steam connection: `Vanilla` (Valheim's own ~150 KB/s), `KB256`, `KB384`, `KB512`, `KB768`, `MB1`, `MB1_5`, `MB3` or `Unlimited` (100 MB/s). The rate is set on that one connection for the transfer only, then Valheim's own is restored.
* **Steam sends at exactly the rate set**, with no congestion control, so pick one the server's upload can carry. The transfer itself moves about 4 MB/s at most. Measured on a local dedicated server with an 11.8 MB world: `Vanilla` 78 s, `KB512` 23 s, `Unlimited` 3 s. A 16k world takes minutes: its 52.6 MB take about 1.7 minutes at `KB512` and 17 s at `MB3` (times that follow from the rate).
* **Or skip the download:** `bc_cache export` writes the world's settings as a shareable `.bcworld` file, and a player who imports it (`bc_cache import <file>`) joins without downloading them.
* **Server enforced:** only the value on the sending machine matters. A client's own value has no effect.
* PlayFab (crossplay) connections cannot be raised at all and are sent at Valheim's rate; the log says so once.
* The value is read when a player joins, and the file is re-read when it changes, so a new value applies to the next player who joins, without a restart.
* The log shows `Settings transfer rate: 512 KB/s (server setting)` when a transfer starts and `Settings sent: <bytes> in <seconds> (<KB/s>)` when it ends.

</details>

---

![ᛗ COMPATIBILITY · OTHER MODS](https://img.shields.io/badge/COMPATIBILITY-OTHER_MODS-2e5e3a?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDkgN005IDEzVjFMMSA3IiBmaWxsPSJub25lIiBzdHJva2U9IiM4Y2E2OTIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

To get the absolute most out of Better Continents, we strongly recommend pairing it with:

* 🛠️ **[Server Devcommands](https://valheim.hexium.gg/mods/JereKuusela/Server_devcommands)** — Unlocks administrative flying, god mode, and unlimited camera exploration while testing and designing your custom worlds.
* 🌍 **[Upgrade World](https://valheim.thunderstore.io/package/JereKuusela/Upgrade_World/)** — Commands for resetting zones, forcing location spawns (`location_register`), and regenerating sectors of a world you are building. It works alongside Better Continents: Better Continents regenerates the zones by itself after a `bc` change, and if you write `zones_reset start` in `Debug Reset Command`, it runs Upgrade World's command instead (see Debug Mode & Zone Regeneration). Better Continents answers its questions about biomes, heights, forests and locations, `Upgrade World Radius` can widen its `World radius` for a big world, and `locations_restore` keeps the location map's pins (What's new).
* 🔨 **[Infinity Hammer](https://valheim.hexium.gg/mods/JereKuusela/Infinity_Hammer)** — Perfect for building custom ruins, landmarks, and settlements directly into your handcrafted terrain.
* 🌀 **[TortalPortal](https://valheim.hexium.gg/mods/Wubarrk/TortalPortal)** — The ultimate portal overhaul with destination previews, favorites, and server synchronization across massive continents.

<details>
<summary>🔌 <b>Upgrade World, Expand World Data, Expand World Size and the upgrade core</b></summary>

* 🌍 **Upgrade World:** Better Continents answers the questions Upgrade World asks the game about biomes, heights, forests, locations and vegetation, so its `zones_reset`, `zones_generate`, `biomes_count` and `locations_add` follow your world's maps (checked offline against its DLL, 1.87 and 1.88). `Upgrade World Radius` (off by default) raises Upgrade World's own `World radius` (default 10,500 m) to cover this world's World Size + Edge Size.
* 📚 **Expand World Data:** Better Continents finds Expand World Data's classes wherever the releases put them (1.79 moved `WorldInfo` and `BiomeManager` into namespaces; found in both places since 0.10.7) and its log line (0.11.0) names what it found: `"Expand World Data" <version> detected. Bridge: size yes, biome names yes, lava and terrain yes, minimap height yes; WorldInfo = <type>, BiomeManager = <type>. Applying compatibility.` A part it cannot reach is a warning of its own. Checked offline against Expand World Data 1.73, 1.79, 1.80, 1.81 and 1.82.0; 1.82.0 no longer needs the compatibility patch.
* 📏 **Expand World Size:** 1.44 and later widen the game's save grid themselves (up to 65,536 m); Better Continents' `Wide Sectors` does the same job with a different chunk layout, so they never both run: while Expand World Size's grid is the wider one, a new world is not made wide, and a save made with wide sectors is not loaded (the game's load error is set, nothing is saved over it, and a message names both). Remove one of the two mods to keep such a world. Expand World Size 1.45 and 1.46 still look Expand World Data's `WorldInfo` up by its old name, which 1.79 and later no longer have: on a world that uses Better Continents it is Better Continents that tells Expand World Data the world's size.
* 🧬 **The upgrade core** (BiomeUpgrade's source, folded in): the public `BiomeUpgrade.Game.Api` is in `BetterContinents.dll`, so a mod that registers a biome rule finds it by that name. See *Biomes from other mods*. A mod built for Valheim 1.0.21 (for example The Wastes 0.0.1 by MonkeyMagicMan) that still uses the two removed members runs on 1.0.30 through the compatibility patch.
* 🧊 **Poles on a stretched world** (Expand World Size's `Stretch world` other than 1, no Better Continents in the world): Expand World Size divides what it knows by the stretch (the biomes, the heights, lava, the minimap) and not what it does not. With `Fix Poles On Stretched Worlds` on (the default) Better Continents divides the snow paint of the Deep North, the calm sea, the water shader's red and calm circles and the Ashlands and Deep North weather the same way, so at a stretch of 2 the poles begin at z = -16,000 m and +16,000 m (they were 8,000 m for these). `bc_poles at <x> <z>` prints each answer, before and after. **Experimental, off by default:** `Pole Shader Swap (experimental)` also moves the rings compiled into five of the game's shaders, by making patched COPIES from your own game files (once, in `BepInEx/cache/BetterContinents/poleshaders`; nothing of the game's is shipped); any problem keeps the game's own shaders and says so once in the log. A dedicated server skips it. On Windows it runs in the real client (Direct3D 11; Direct3D 12 and Vulkan were seen with 0.11.2).

</details>

---

![ᛚ SETTINGS · CONFIGURATION MANAGER · F1](https://img.shields.io/badge/SETTINGS-CONFIGURATION_MANAGER_%C2%B7_F1-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZDdiYzc4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

<details>
<summary>⚙️ <b>Configuration &amp; console commands</b></summary>

Every setting is in `BepInEx/config/BetterContinents.cfg` (Configuration Manager, F1, shows them too). `BetterContinents-Guide.pdf` has a chapter for every setting, and `BetterContinents-AI-Skill.pdf` lists every setting with its default in appendix B; both ship in the package. Settings are server-synced where they shape the world. Most are defaults for new worlds: an edit is read at once, but it only changes worlds created afterwards. The exceptions: the export settings, `Settings Transfer Rate` and `Map Memory` apply at once; `Max Map Size` applies the next time a map is read; `Wide Sectors` is read when a world is made and each time it loads; `Override version` is read at every save and every join, so leave it empty.

Console commands (open the console with F5). `bc` is for building worlds: it is a cheat command, so it needs `devcommands`, and it is registered for the host only (Server Devcommands lets a player type it on their own machine, but there a `bc` change alters only that player's copy and view, never the world). Make `bc` changes on the host or in single player. `bc <group> help` lists a group, for example `bc h help`. `bc_altbiomes`, `bc_export`, `bc_import`, `bc_cache` and `bc_twins` work for every player, and `bc_import` and `bc_cache` work in the main menu too. When an admin sends a command to a dedicated server (`bc_export server ...`), its answer comes back to the admin's console too.
* ⌨️ `bc info` — the current world's settings and version. `bc savepreset [name]` — saves the settings as a preset. `bc scr` — saves a screenshot of the map.
* ⌨️ `bc <group> <setting> [value]` — reads or changes a setting, for example `bc g sl 0.55` (groups: `g` global, `h` heightmap, `b` biome map, `fo` forest, `st` start position). `bc reload <map>` re-reads an image map (`hm`, `bm`, `fom`, `lm`, `heat`, … or `all`).
* ⌨️ `bc regen [dry] [biome=<names>] [min=<m>] [max=<m>] [pos=<x>,<z>] [zone=<x>,<z>] [chance=<0..1>]` — regenerates the zones now, as every change does (see Debug Mode & Zone Regeneration); the words reset only part of the world, and `dry` counts what would be reset and changes nothing (run it first). With a console command in `Debug Reset Command` the words are refused. `bc reset` also redraws the minimap and rebuilds the alt-biome grid.
* ⌨️ `bc_export`, `bc_import`, `bc_cache` — the world export, the import and the `.bcworld` cache (also `bc export ...`, `bc import ...` and `bc cache ...` in the `bc` tree). `bc_export` options (`amount=`, `sealevel=`, `fine=auto|off|4|8`, `editor`, the `no...` switches and the rest) and `bc_import edited ...` are listed by `bc_export help` and `bc_import edited help`; a client's export holds only the locations the server shows, and `bc_export server` asks a dedicated server to export its own world (admins only, `Allow Export`).
* ⌨️ `bc upgrade ...`, `biomeupgrade ...` — add a biome to a world you already play (see Adding a biome to a world you already play).
* ⌨️ `bc ab info|list|here|fn|mode|help`, `bc_altbiomes [here|names|hash|list]` — what each alt biome did, where the regions are, the alt-biome map and its placement mode.
* ⌨️ `bc show [filter]`, `bc hide [filter]`, `bc bosses` — pins locations on the map, or removes those pins (your own stay). `bc genloc [alt|pins]` — runs the game's location generation again with a report.
* ⌨️ `bc_twins [radius]`, `bc_twins remove [confirm] [radius]`, `bc_twins server ...` — finds and removes doubled vegetation (admins on a server; back the world up first).
* ⌨️ `bc_bake ...` — bakes what players built into the world's layer, takes it back (`undo`, `unbake`), loads or exports a town file; every change is a dry run until `confirm`; `bc_bake help` lists it all.
* ⌨️ `bc_water`, `bc_lake ...` (experimental) — the sea and the lakes (see Waves at Any Size and Lakes and Clearing); `bc_poles at <x> <z>` prints the pole answers on a stretched world.

</details>

---

![ᛟ CREDITS · THANK YOU](https://img.shields.io/badge/CREDITS-THANK_YOU-1b1b1b?style=for-the-badge&labelColor=c9a227&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiMxYjFiMWIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

* 👑 Originally created by **billw2012** — the pioneer of Valheim heightmap and custom continent generation.
* 🛠️ Maintained and expanded by **JereKuusela**.
* ⚡ Modernized for Valheim 1.0 by **Wubarrk**.
* 🏞️ Lakes and clearing come from **Tarn**, by **Raven Iron** (Wubarrk and NomadicWar), contributed to Better Continents under the LGPL-2.1.

<details>
<summary>⚖️ <b>License</b></summary>

* **Better Continents** is free software under the **GNU Lesser General Public License v2.1** (`LICENSE.md`). Source code: [github.com/RGlabs84/BetterContinents10](https://github.com/RGlabs84/BetterContinents10). This package includes the exact source of this release as `BetterContinents-source.zip`.
* Many of the source files Wubarrk added are also offered under the **MIT License** (`LICENSE-MIT` in the source): each one carries the line `SPDX-License-Identifier: MIT`, and you may reuse it under either license. The mod as a whole, and every file without that line, stays under the LGPL.
* `BetterContinents.dll` also contains ImageSharp (Apache-2.0), five .NET libraries (MIT) and FastNoiseLite (MIT). Their notices are in `THIRD-PARTY-NOTICES.txt`.
* `BetterContinents-Guide.pdf` is the Better Continents Guide, originally written by billw2012 and maintained by JereKuusela, updated for Valheim 1.0 by Wubarrk. It is licensed under the **GNU General Public License v3** (`GUIDE-LICENSE.txt`), and its source files are attached inside the PDF.
* `BetterContinents-Export-Guide.pdf` is *Better Continents: Export & Import, the easy guide*, written by Wubarrk with Claude (Anthropic) as the drafting agent. It is licensed under the **GNU General Public License v3** (`GUIDE-LICENSE.txt`), and its source files and pictures are attached inside the PDF.
* `BetterContinents-Baking-Guide.pdf` is *Better Continents: Baked buildings, the easy guide*, written by Wubarrk with Claude (Anthropic) as the drafting agent. It is licensed under the **GNU General Public License v3** (`GUIDE-LICENSE.txt`), and its source files and pictures are attached inside the PDF.
* `BetterContinents-Water-Guide.pdf` is *Better Continents: Water and lakes, the easy guide*, written by Wubarrk with Claude (Anthropic) as the drafting agent. It is licensed under the **GNU General Public License v3** (`GUIDE-LICENSE.txt`), and its source files and pictures are attached inside the PDF.
* `BetterContinents-AI-Skill.pdf` is *Better Continents map-making: a skill for AI agents*, written by Wubarrk with Claude (Anthropic) as the drafting agent. It is licensed under the **GNU General Public License v3** (`GUIDE-LICENSE.txt`), and its source files and toolkit are attached inside the PDF.

</details>

*Made by Wubarrk — [ravenirongames.com](https://ravenirongames.com/).*

<details>
<summary>ᛟ <b>The runes on this page</b> — every banner is sealed with one</summary>

| Rune | Means | Seals |
|---|---|---|
| ![ᛒ Berkano](https://img.shields.io/badge/-BERKANO-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgMUw4IDRMMyA3TDggMTBMMyAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjODNhZmJmIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the birch, growth |  |
| ![ᛞ Dagaz](https://img.shields.io/badge/-DAGAZ-8b1e1e?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAyVjEyTDkgMlYxMkwxIDIiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2JmODM4MyIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | dawn, a new day |  |
| ![ᚾ Nauthiz](https://img.shields.io/badge/-NAUTHIZ-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTIgNUw4IDkiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2Q3YmM3OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | need, what must be |  |
| ![ᛏ Tiwaz](https://img.shields.io/badge/-TIWAZ-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTEgNUw1IDFMOSA1IiBmaWxsPSJub25lIiBzdHJva2U9IiM4M2FmYmYiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | Tyr, law and justice |  |
| ![ᛜ Ingwaz](https://img.shields.io/badge/-INGWAZ-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxTDkgN0w1IDEzTDEgN1oiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzYWZiZiIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the seed, a thing complete |  |
| ![ᚲ Kenaz](https://img.shields.io/badge/-KENAZ-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNOCAyTDMgN0w4IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiM4M2FmYmYiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the torch, light in the dark |  |
| ![ᚷ Gebo](https://img.shields.io/badge/-GEBO-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzYWZiZiIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the gift, give and take |  |
| ![ᛉ Algiz](https://img.shields.io/badge/-ALGIZ-1f6f8b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTUgNkwxIDJNNSA2TDkgMiIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjODNhZmJmIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the elk, protection |  |
| ![ᚠ Fehu](https://img.shields.io/badge/-FEHU-1b1b1b?style=for-the-badge&labelColor=8b1e1e&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgNUw4IDFNMyA5TDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZThjMzVhIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | cattle, wealth earned |  |
| ![ᛗ Mannaz](https://img.shields.io/badge/-MANNAZ-2e5e3a?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDkgN005IDEzVjFMMSA3IiBmaWxsPSJub25lIiBzdHJva2U9IiM4Y2E2OTIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | humankind, the folk |  |
| ![ᛚ Laguz](https://img.shields.io/badge/-LAGUZ-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZDdiYzc4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | water, the flow |  |
| ![ᛟ Othala](https://img.shields.io/badge/-OTHALA-1b1b1b?style=for-the-badge&labelColor=c9a227&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiMxYjFiMWIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the homestead, heritage |  |

</details>
