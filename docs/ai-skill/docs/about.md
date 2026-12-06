---
title: About this document
---

# About this document

This is a training document for an AI agent, whatever its model and whatever it is allowed to do. An agent that can
only write messages follows it by giving the human exact steps; one that can read files, run commands or have the game
run does more of the work itself. Chapter 1 names those four levels (Talk, Files, Commands, Game), and every chapter
says where the steps differ. It teaches one skill, exactly as it is practised in Wubarrk's Better Continents workspace:

> **Rule:** Author Better Continents image maps for Valheim so that the world reads as natural
> geography AND every location the game wants to place has room, and prove both before a human
> plays it.

Since Better Continents 0.10.4 it also teaches a second, smaller skill that grew out of the first (chapter 12): **bake what
players built, or what a town compiler wrote, into a world's layer so that the world carries far fewer objects, and keep every
piece recoverable.**

It is written for Valheim 1.0 and Better Continents 0.10.x, with chapter 14 for 0.11.0 (Valheim 1.0.30), the fork maintained by Wubarrk at
github.com/RGlabs84/BetterContinents10. Everything in it was learned on one real project, the
ProximaMaxi realm map, between 22 and 23 September 2026: thirteen map versions, four test worlds, and
every check written because a world had already been lost without it. It was brought up to date for
Better Continents 0.10 on 4 and 5 October 2026: Heightmap Amount 1 is the mod's default now, a new world is laid out to
its World Size, and the config reference is generated from the mod's own source. On 7 October 2026 it gained what
0.10.3 added: maps up to 16,384 px, Heightmap Amounts up to 81 with the rules of a high world, fine heights, worlds past
16 km with wide sectors, and exports at 16,384 px. The same day every chapter gained samples to copy, worked examples,
pictures and checks, with notes for agents that cannot run commands, and a new chapter 11 of complete recipes.

New in 0.10.4 (October 2026): baked placements. Chapter 12 and appendix E were added on 9 October 2026: baking a base or a
town in the game with `bc_bake` and the export window's Bake buildings tab, undoing and unbaking, town files
(`placements.bcp`) and how to write and check one, the settings that draw them, shadow proxies, and the traps (chapter 7,
traps 57 to 68). The toolkit gained `bcp.py`, a writer and checker of town files.

New in 0.10.5 (October 2026): water, lakes and clearing. Chapter 13 was added on 14 October 2026: Better Continents' own water,
which draws the calm and the red sea where the world's maps put them and makes boats feel what is drawn; lakes at any height
and a clearing mask, both **experimental** (they come from Raven Iron's Tarn), with their exact file formats, how to make and
check them, and `bc_lake`; and `bc genloc`. Chapters 2, 3 and 11 and traps 54 and 55 say what the new water changes, traps
66 and 68 what 0.10.5 fixed in baking, and traps 69 to 81 are new. The toolkit gained `lakekit.py`, a lake-file and mask
writer and checker.

New in 0.10.7 (October 2026): the export for BetterWorlds and the editor pack. Chapter 9 gained the cold map (`coldmap.png`,
`nocold`), the exported location exclusion mask, `world.json`, the manifest's new keys, what `export.cfg` pins, the editor pack
for Gaea and other terrain editors (`bc_export ... editor`, `bc_import edited`, with its traps and what has not been checked
against a real Gaea), and a short section on BetterWorlds. Chapter 6 gained `bc regen` words (`dry`, `biome=`, `min=`, `max=`,
`pos=`, `zone=`, `chance=`), the `pins` word of `bc genloc`, the Upgrade World notes and the Expand World Data and Expand World Size lines; traps 82
to 88 are new.

New in 0.11.0 (November 2026): Valheim 1.0.30, the upgrade core and the pole fixes. Chapter 14 was added on 25 November 2026:
0.11.0 needs Valheim 1.0.30 and its package holds a preloader patcher beside the DLL; a world made since 0.11.0 is settings version 13
(the Ashlands ring fixes); a biome can be added to a world the human already plays with `biomeupgrade` (the dry run, `confirm`, the
restart, `locations`) and a painted region staged with `bc upgrade map`, both strictly the human's call; and the pole fixes for
worlds that Expand World Size stretches. Chapters 1, 2 and 10 say what version 13 changes in what they teach, traps 89 to 96 are new,
and appendix B is regenerated from the 0.11.0 source (a settings section, a setting and two console commands, `bc_poles` and `bc_poleshader`, were added). **What
was not re-done:** appendix C, the game data, was extracted from Valheim 1.0.15 and not re-extracted for 1.0.30; and nothing of
0.11.0 has been run on Windows.

How to use it, if you are the agent:

1. Read chapters 1 to 3 in full before touching anything. Chapter 1 is the work and how to share it with the human at
   your level. Chapters 2 and 3 are the model of how the game and the mod turn images into a world, and the demands
   the game makes of a map. Nothing later makes sense without them. Chapter 2 derives the height maths for any Heightmap
   Amount, from 1 to a tall world's 81, and fine heights; settle the Amount before you author a height.
2. Chapter 4 is the design goal. Chapter 5 is how the generator is built, so that you can change it or write
   your own; it has a minimal generator to copy. Chapter 6 is the workflow, step by step, with the exact commands and
   the acceptance criterion for each step, and the live loop with the `bc` commands for tuning a world that is already
   open. Do the steps in order and never skip a check.
3. Chapter 7 is the list of traps. Each one cost a test world. Read it before your first build and
   again whenever a result looks wrong.
4. Chapter 8 walks through a real validated build, so you know what good numbers look like.
5. Chapter 9 is the other way to start a map: exporting a real world (vanilla or Better Continents)
   instead of, or alongside, `gen.py`, and turning a folder back into a New World with `bc_import`.
6. Chapter 10 is what a new world (settings version 12, which is what Better Continents 0.10 makes unless a preset
   that ships with the mod or one saved by 0.9, an export of a world resized under 0.9 or made under Expand World Size
   at another size, or `Override version` says 11) does differently from an older one (version 11, which is what 0.9
   made): which world is which, mixing versions, world size, worlds past 16 km and their wide sectors (read that before
   you choose a size past 16,350 m: a wide world needs 0.10.3 or later for good), a big world's start, memory and
   joins, Heightmap Alpha, exact location pins, Expand World Data, memory and Compact Maps, the twin guard. Check which
   kind of world you have (`bc info`) before you trust a number in the other chapters.
7. Chapter 11, Recipes: complete setups you can copy, from a small island world to a 16k world, each with its config,
   legends, commands, expected log lines and pictures.
8. Chapter 12, Baked placements, is a skill of its own, for buildings rather than maps: read it when a human wants to bake a
   base or a town, asks how to remove the mod from a world with baked pieces, or wants a town file written. Its part 1
   needs chapter 1 only; parts 2 and 3 (town files and a compiler) also need chapter 2's zones and heights; appendix E is the
   file's every byte.
9. Chapter 13, Water, lakes and clearing: read part 1 whenever a map has a Deep North or a heat map over the sea (it decides
   where the sea is calm and red), and parts 2 and 3 when a human wants lakes above the sea or cleared roads. Lakes and
   clearing are experimental: say so, and have the human try them on a copy of a world first.
10. Chapter 14, Upgrading a world, and what 0.11.0 changes: read it when the game is Valheim 1.0.30 or the mod 0.11.x (part 1), when
   a world is made by 0.11.0 and its settings version is 13 (part 2), and when a human asks to add a biome to a world they already
   play (parts 3 and 4: strictly their call). Part 5, the pole fixes, matters only for worlds that Expand World Size stretches.
11. The appendices are the reference: the tools, the config (a page written by hand and a page generated from the
   mod), the game's own placement numbers, a glossary, where every fact came from, and the town file's format.

## How to read the samples

* **Code blocks are exact.** A config block is the lines to write, under the section header shown, spelled as the
  config spells them. A command is the whole command. A file is the whole file. A log line is the line as the game or
  the mod prints it; a placeholder in angle brackets (`<path>`, `<name>`) stands for your own value, and `N` for a
  number. A line too long for the page is broken at a space, and the rest of it starts the next line after a grey
  `»`: in the file or the log it is one line. A `\` at the end of a command's line is the shell's own: the command
  goes on, and it runs as written.
* **"Real"** next to an output means it was copied from a real run or a real log, and says which. Output without that
  word is the form a line takes, written from the source code that prints it.
* **Boxes.** A **Rule** (green) is a rule that holds. A **Trap** (red) cost a world. A **Human** box (amber) is a working
  rule of the human's. A **Check** box (blue) is how to prove the step before you move on.
* **"If you can ..."** notes say what changes at your level (chapter 1). Read the one for your level.
* **Do / Don't** tables put a good choice beside the bad one.
* **Pictures** are real: previews of real map versions, maps made by the samples, and diagrams computed from the rules
  in the text. Each caption says which, and what to notice.

The toolkit (the generator and every checker) is attached to this PDF as a zip; see the License page.
On Wubarrk's machine it lives at `/home/rohan/WubarrkCODING/ValheimMods/BetterContinents10/.work/BetterContinents-TestMaps/`, and the paths
in this document are that machine's. On another machine, unpack the zip and substitute your paths; chapter 1 has the
places Valheim keeps its saves on Windows and Linux, and the files a mod profile holds.

What this document is not: it is not the Better Continents guide. The guide
(`BetterContinents-Guide.pdf`, the edition for Valheim 1.0 and Better Continents 0.10.x) documents
every setting and map type of the mod, and a separate `BetterContinents-Export-Guide.pdf` walks a
newcomer through exporting and importing, as `BetterContinents-Baking-Guide.pdf` (Better Continents 0.10.4 or later) walks a
player through baking and `BetterContinents-Water-Guide.pdf` (0.10.5 or later) through the water, lakes and clearing. This document assumes the mod works as the guide says and
teaches how to make a map that the game will accept and a human will enjoy.
