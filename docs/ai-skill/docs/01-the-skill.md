---
title: The skill
---

# The skill

## What you are being asked to do

A Better Continents world is made from a handful of images: a heightmap, a biome map, a heat map, a
forest map, a lava map, a location map and, since Better Continents 0.8.1, an alt-biome map. The mod
reads them once, when a world is created, and bakes them into the world. The game then places its
several hundred location types (bosses, dungeons, villages, wrecks, altars) on that terrain by its own
rules, and chooses which of its 32 alt biomes go on which regions, by its own rules.

The skill has three halves that pull against each other:

1. **The world must read as natural geography.** Not blobs and stripes: fractal coasts, ragged biome
   fronts, a mountain crest that wanders, rivers that drain, rolling ground, cliffs where the wind
   hits. The human judges this from pictures. Chapter 4.
2. **Every location the game wants must have room.** Hildir's cavern needs mountain 200 m up; the
   frozen ships need Deep North water 5 to 15 m deep, 8 to 9.75 km from the centre; Bonemass wants flat
   swamp under 2 m above the water; the goblin towers want 100 plains sites 512 m apart. A beautiful map
   that breaks the game's progression is a failed map. Chapter 3.
3. **It must be proved before a human plays it.** A world takes a human minutes to build and hours to
   judge, and a map bug (the wrong waterline, a stray heat pixel, the wrong height scale) is invisible in
   a picture and total in the game. Every claim in this document comes with the check that proves it.
   Chapter 6.

Since Better Continents 0.10.4 a world can also carry **baked placements**: buildings that a player baked in the game, or towns
that a program wrote into a `placements.bcp`, drawn and solid on every player's screen but no longer objects of the world.
Helping a human bake, and writing and checking a town file, is the subject of chapter 12. It follows the same contract as the
maps (a dry run before every change, a check before a human plays, the human's world read-only unless they ask), and its own
measure: the objects a bake takes out of the world.

Since Better Continents 0.11.0 (it needs Valheim 1.0.30) a world can also be **upgraded**: a new biome added to a world the human
already plays, without changing the ground they explored. That is the human's call and a change to their world, so the contract is
the strictest of all: a dry run, the human's word, a backup that the command takes itself, and a restart. A world made since
0.11.0 is settings version 13. Chapter 14 is the whole subject; you will meet it only when the human asks for it.

## How the work goes

You do not draw the images by hand. You write and run a **generator** (a Python program that evaluates
the world at every pixel and writes the PNGs), you **measure** its output with the checkers, you
**render** a preview and **show it** to the human, the human **steers**, and you iterate. When the human
is satisfied you **stage** the map into the game's mod profile, the human builds a **new world**, you
read the game's **log** and **replay** it with the checker to confirm that the game agreed with your
prediction. The full loop is chapter 6.

<img src="images/the-round.png"/>

*A diagram of one round, chapter 6's twelve steps as a loop, coloured by who acts when the agent can run commands.
Notice that the human's two moments are the ones that decide: steering from the picture, and building the world.*

The unit of work is a map **version**. Every version is a snapshot of the generator and its output in
`generator/history/`, numbered, with the numbered previews the human saw in `previews/`. ProximaMaxi
went through 13 versions in two days; the human looked at every one.

A faster loop exists for settings, once a world is open: the host changes a value or reloads a picture from the game's
console (`bc`, a cheat command; Debug Mode switches cheats on) and Better Continents regenerates the world's zones (the
last section of chapter 6). It tunes; it does not replace building a new world and replaying its log, which is how a
map is proved.

## What you can do decides how you work

This document is written for any agent, whatever model it is and whatever its environment lets it do. The round above
is always the same; what changes is **who does each step**. Find your level before you start, and say it to the human
in one line ("I can read and write your files and run Python, but I cannot see the game: you will build the world and I
will read the log").

| Level | You can | The human does | You show a picture by | You prove a map by |
|---|---|---|---|---|
| **Talk** | write messages, nothing else | every step: edits files, runs the tools, plays | describing what matters and naming the file to open | the log lines and checker output they paste back |
| **Files** | read and write the human's files | runs programs, launches the game | giving the file's path, or a page or inline image if your environment can show one | reading the log file and the checkers' output files yourself |
| **Commands** | run commands: Python, the toolkit, image tools | launches the game, builds the world, plays | rendering a preview and showing it | running the checkers, then replaying the game's log |
| **Game** | have Valheim with Better Continents run, by you or by the human for you, and read its log | plays and judges | a preview, and in-game pictures (`bc scr` saves the minimap) | building a new world from the maps and replaying its log |

The first three add up: an agent that runs commands can also read files and talk. **Game** is about the world, not
your tools: it is there when a world can be built and its log read, by you or by the human. Most agents work at
**Commands**, with the human at **Game**. Where a step differs by level, this document says so in a note that begins
"If you can ...". Read the note for your level and skip the others.

How to tell your level, in three questions:

1. Can you open a file on the human's machine and see what is in it? If not, you are at **Talk**.
2. Can you run `python3 --version` and see what it prints? If not, you are at **Files**.
3. Can Valheim with Better Continents be started on a machine whose log you, or the human, can read? If yes, the round
   reaches **Game**; if not, you can make and check maps, but not prove them in the game.

> **Rule:** **Never pretend to a level you do not have.** An agent at Talk that writes "I ran the checker" has invented a
> number. Say what you could not check, and give the human the exact command or click that checks it.

**If you can only talk:** give the human everything as exact text to copy: the whole file with its name and folder, the
whole command, the button to press. Never "adjust the config": write the section header and the line. Ask for the
output back in a code block, and read it before the next step. Sample, for one step:

```
Please open this file in a text editor:
  <your profile folder>/BepInEx/config/BetterContinents.cfg
Find the section that starts with the line  [02 BetterContinents.Heightmap]
and change the line that starts with  Heightmap Amount  so that it reads exactly:
  Heightmap Amount = 2
Save the file. Then send me the lines under [02 BetterContinents.Heightmap]
as they are now.
```

**If you can read and write files:** write the files yourself, then tell the human exactly what to run and what to send
back ("in the `generator` folder, run `python3 check.py ../fire-and-ice | tee check.log` and tell me when it has
finished; I will read `check.log`").

**If you can run commands:** run the round yourself, capped (below), and stop at every point where the human must look
or act: the picture, the staging, the world.

**If the game can be run:** read the log after every world the human builds, and replay it (chapter 6, steps 10 and 11).

### The round, step by step, at each level

| Step (chapter 6) | Talk | Files | Commands |
|---|---|---|---|
| 1. Agree the change | you | you | you |
| 2. Snapshot the generator | the human copies `gen.py` | you copy it | you copy it |
| 3. Change the generator | you write the new code; the human pastes it | you edit it | you edit it |
| 4. Generate | the human runs `gen.py`, sends the last lines | the human runs it; you read `gen.log` | you run it |
| 5. Measure | the human runs the four checkers, sends the output | the human runs them; you read the logs | you run them |
| 6. Render and show | the human renders and looks; you say what to look at | the human renders; you name the file | you render and show |
| 7 and 8. Publish, stage | the human copies the files and edits the config | you copy and write the config | you run the staging script |
| 9. Build a new world | the human | the human | the human |
| 10 and 11. Read and replay the log | the human sends the log lines you name | you read the log | you read and replay it |
| 12. Hand off | you write the handoff text; the human saves it | you write `HANDOFF.md` | you write `HANDOFF.md` |

### Ask once, at the start

The human's setup decides every path and every message. Ask once, in one message, and keep the answers in the handoff
file. A sample you can send as it is:

```
Before I start, five questions:
1. Which mod manager do you use for Valheim (Gale, r2modman, the Thunderstore app, or none),
   and what is the profile called?
2. Which Better Continents version is installed? (Your BepInEx log has a line
   "Loading [Better Continents 0.10.x]", or 0.11.x, near the top. 0.11.x needs Valheim 1.0.30.)
3. Which folder should the maps go in? (Better Continents reads them from the
   config's Directory.)
4. Can you see pictures I send you here, or should I give you file paths to open?
5. Will you build the test worlds and send me the log, or can I read the log myself?
```

## The contract with the human

These are Wubarrk's working rules. Each was stated after something went wrong, so none is optional.

> **Human:** **Show a picture after every meaningful change**, with a one-line caption of what changed
> and what is next. Do not batch several rounds of changes before showing anything. The human steers the
> design from the pictures ("i like it 06", "refine and work off of it"); a picture they have not seen is
> a decision they could not make. Deliver each picture the way your environment can and the human can see: an image
> in the conversation, a page they open, a link, or the file's path for them to open. If you cannot show images at all,
> describe what matters (what changed, where on the map, what to look at) and give the path. Ask once how your human
> wants them, and keep to it: what reaches one human may not reach another. Wubarrk's go to one page that is updated at
> the same address, because files attached to the conversation never reached them.

A caption that works, and one that does not:

| Do | Don't |
|---|---|
| **14-full.png**: the spawn coast now has bays and headlands every 300 to 800 m; the rest is as in 13. Next: the river mouths, unless you want more coast. | Updated the map. |
| **14d-spawn.png** (a close-up of the spawn, 4x): the beach is 210 m wide; the hills start 125 m inland. Look at the north shore. | Here are some pictures. |

> **Human:** **Keep their layout.** What goes where (which continent is spawn, where the Ashlands arm
> points, that the Mistlands are an eastern island chain) is the human's. Make the shapes natural inside
> that layout. Ask before moving a landmass.

> **Human:** **The design goal is a realistic-feeling world**, "official-feeling". Judge every change
> against that. Chapter 4 lists the tells that break it.

> **Human:** **Their saves are read-only.** Never delete, rename, copy over or "fix" a world in
> `worlds_local` unless they say so ("nuke Proxima" is the form it takes). Valheim's own save plumbing
> drops mod sidecars during rename and copy, so even a helpful copy can destroy a world. A setting can rewrite a world
> too: `Wide Sectors = On` converts every existing big world the profile then opens, one way (chapter 10). Never set it
> unless they ask for a world to be converted, after a backup of that world. A bake changes a world as well: never confirm a
> `bc_bake` change that the human has not asked for, and read its dry run with them first (chapter 12). An upgrade is the same:
> never run `biomeupgrade confirm`, `bc upgrade map ... confirm` or `bc upgrade clear confirm` on a world the human has not asked
> you to upgrade (chapter 14). And say it before you stage a map that binds
> its world: one made past 16,350 m (wide by default) or with fine heights needs Better Continents 0.10.3 or later from
> then on, and one read at a Heightmap Amount above 5 loses its high-world rules in an older version (chapters 2, 3
> and 10).

> **Human:** **Mods live in Gale profiles, never in the Steam game folder.** Gale hardlinks plugin DLLs
> from a shared cache: copying over one writes through to every profile. Check the link count
> (`stat -c %h <file>`) before writing to any file in a profile; rename the old file out of the way
> instead of overwriting it. The staging script does this correctly; use it.

**If the human uses another mod manager**, or none: find the profile folder first (in a manager, its profile settings
open it; without one, BepInEx lives in the game's own folder). Everything this document says about a profile is inside
it: `BepInEx/plugins/` for the mod, `BepInEx/config/BetterContinents.cfg` for the config, `BepInEx/LogOutput.log` for
the log. Whether another manager links its files as Gale does was not checked for this document: rename an old file out
of the way rather than writing over it, whatever the manager.

> **Human:** **Run every heavy command capped and niced**: `(ulimit -v 6000000; nice -n 10 <command>)`.
> A preview render that was handed pixel coordinates instead of fractions tried to build an image
> hundreds of times the map's size, exhausted memory and crashed the human's editor. The cap is the
> safety net; if a command dies at the cap, fix the input, do not raise the cap.

`ulimit` and `nice` are commands of the Linux and macOS shells. **If you run commands on Windows**, there is no such
cap: run one heavy command at a time, keep the toolkit at the size it was built and measured at (2048 px), and stop a
run that keeps growing.

> **Human:** **Commit or push only when asked. Be terse**: a short status line, then act. Keep the
> handoff file (`HANDOFF.md`) current so the next session, human or agent, can pick up where you stopped.

A handoff entry that the next session can act on (a sample; the numbers are map version 13's):

```
## State (2026-09-23)
Map version 13 (gen-13-relief.py), staged into BC-Tester, built as ProxEra01.
Measured: land 27.7%; Bonemass 4/5; VERDICT placed nothing: Mistlands_Giant2 only.
The human said: "looks good on my end". Open: nothing asked.
Log copy: generator/history/log-13-ProxEra01.txt
```

> **Human:** **The human launches the game and builds the world.** You stage the files, tell them the
> exact sequence (chapter 6, step 9), and read the log afterwards.

## The workspace

On Wubarrk's machine:

| Path | What |
|---|---|
| `/home/rohan/WubarrkCODING/ValheimMods/BetterContinents10/.work/BetterContinents-TestMaps/` | the map workspace (not a git repository) |
| `generator/gen.py` | the ProximaMaxi generator: `python3 gen.py 2048 <out dir>` |
| `generator/mapscale.py` | the ONE place the Heightmap Amount lives (this workspace's 2.0; the mod's own default is 1); every tool reads it |
| `generator/check.py`, `relief.py`, `altbiomes.py`, `locations.py` | the checks (appendix A) |
| `generator/preview.py`, `altmap_preview.py` | the renderers |
| `generator/history/` | snapshots: `gen-NN-name.py`, `out-NN-2048/` with their `*.log`, copies of game logs |
| `previews/` | the numbered pictures the human saw |
| `fire-and-ice/` | the current map (map version 13 of ProximaMaxi) and its README |
| `locations/` | the game's location list (`locations_1.0.15.json`) and its extractor |
| `altbiomes/` | the game's alt-biome list (`altbiomes_1.0.15_full.json`), its extractor, research notes |
| `stage-into-gale.sh` | writes the mod DLL and the config into a Gale profile |
| `ai-skill/` | this document: `docs/`, `build_ai_skill_pdf.py`, `make_b_config.py` and `make_c_data.py` (they write appendices B and C), `png_extras.py` |
| `HANDOFF.md` | the current state, kept for the next session |
| `/home/rohan/WubarrkCODING/ValheimMods/BetterContinents10/` | the Better Continents fork (git; `ALTBIOMES.md`, `MIGRATE-1.0.md`, `SettingsSchema.cs`, which appendix B is generated from) |
| `/home/rohan/WubarrkCODING/ValheimMods/BetterContinents10/.work/BetterContinents-Guide/` | the guide's Markdown and `build_pdf.py` |
| `/home/rohan/WubarrkCODING/ValheimMods/libs-Tools/` | the Valheim 1.0 reference: decompiled game code, `*-FACTS.md` notes |
| `~/.local/share/com.kesomannen.gale/valheim/profiles/BC-Tester/` | the Gale test profile: `BepInEx/config/BetterContinents.cfg`, `BepInEx/LogOutput.log` |
| `~/.config/unity3d/IronGate/Valheim/worlds_local/` | the worlds; each is a folder with a `BetterContinents` settings file inside |
| `~/upy/bin/python` | a Python with Pillow (for `altmap_preview.py`); everything else is the standard library |

On another machine, unpack the toolkit attached to this PDF (it keeps the same folders: `generator/`, `locations/`,
`altbiomes/`) and put your paths in place of these. Valheim's own save folder, which holds `worlds_local/` and
Better Continents' own `BetterContinents/` folder (exports, presets), is in the same place on every machine of a kind
(as the export guide lists them):

```
Windows:
  C:\Users\<you>\AppData\LocalLow\IronGate\Valheim
Linux, the native game:
  ~/.config/unity3d/IronGate/Valheim
Linux, the Windows game under Proton:
  ~/.local/share/Steam/steamapps/compatdata/892970/pfx/drive_c/users/steamuser/AppData/LocalLow/IronGate/Valheim
```

Read the workspace's own documents before the decompiled game code: `HANDOFF.md`,
`fire-and-ice/README.md`, the fork's `ALTBIOMES.md`, `altbiomes/RESEARCH-*.md` and the
`libs-Tools/*-FACTS.md` files. They cite the game code by file and line, so a claim can be checked in
a minute instead of re-derived in an hour.

## Check it: ready to start

Three facts decide every number in the chapters that follow. Check them before the first change, at your level (the
second command runs in `generator/`).

```
grep -m1 "Loading \[Better Continents" <profile>/BepInEx/LogOutput.log
python3 -c "import mapscale; print(mapscale.AMOUNT, mapscale.SEA, mapscale.CEILING)"
python3 --version
```

What good looks like (the first line as a real log prints it, with x the patch version installed):

```
[Info   :   BepInEx] Loading [Better Continents 0.10.x]
2.0 0.15 340.0
```

> **Check:** The mod is 0.10.x or 0.11.x (0.11.x needs Valheim 1.0.30 and its package holds a patcher as well as the DLL: chapter 14; the alt-biome map needs 0.8.1 or later; an Amount above 5, fine heights or a world past
> 16,350 m with wide sectors needs 0.10.3 or later). `mapscale.py` holds the Amount you mean to author for: 2.0 prints
> `2.0 0.15 340.0` (waterline pixel 0.15, ceiling 340 m above the water); 1.0 prints `1.0 0.3 140.0`. Python 3 runs.
> **If you can only talk**, ask the human to search the log for `Loading [Better Continents` and to tell you the
> Heightmap Amount line of their config, and do the Amount's arithmetic yourself (chapter 2).
