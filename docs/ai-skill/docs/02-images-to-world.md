---
title: How images become a world
---

# How images become a world

This chapter is the model you must hold in your head. Every number in it is derived from the mod's
and the game's code, not guessed, and the derivations are given so that you can check them when
versions change. Where a version 12 world (what Better Continents 0.10 makes for a new world) behaves differently
from a version 11 one (what 0.9 made), the text says "a new world" and "an older world", and chapter 10 gathers the
differences and says exactly which world is which.

Each part below gives the rule, a sample you can copy (a file, a config line, a command, a log line), a short worked
example, and a **Check** box that says how to prove it. The Python samples use only the standard library; any Python 3
runs them. **If you can only talk**, do the arithmetic yourself and give the human the numbers; the samples show the
formulas in their plainest form.

## The square, the pixel and north

Every Better Continents map covers one square, centred on the world centre (0, 0). The top of the image
is north (+z), the left edge is west (-x). Better Continents flips the image vertically on load so that
this holds; author what you see.

<img src="images/map-square.png"/>

*A diagram of the map square at the default sizes, drawn to scale: the playable world (radius 10,000 m), the edge ring
to 10,500 m, the corners outside the world, and the centre, where the ground is capped unless Mountains Allowed At
Center is on. Notice that the top row of the image is north and that the first and last pixels sit on the square's
edges.*

The square's side is **2 x (World Size + Edge Size)**: the world's radius and the edge ring that the land
drops away over, doubled. At the default sizes, 10,000 m and 500 m, that is **21,000 m**, from -10,500 m to
+10,500 m on each axis. Two things decide whether a world's maps follow its sizes:

* **A new world** (settings version 12, which is what Better Continents 0.10 gives a world it makes From Config or
  from a folder of your own maps; 13 since 0.11.0, with the same rules plus the Ashlands ring fixes of chapter 14) spans exactly that: change World Size or Edge Size and the square changes with
  them, and so does the rest of the world's layout (chapter 10).
* **An older world** (version 11 and earlier) always spans 21,000 m, whatever World Size says: World Size
  only moves its edge. A world under Expand World Size spans the size that mod sets.

`bc info` shows which you have: its first line is `Version 12` (`Version 13` since 0.11.0) for a new world and a lower number (11 for a world made
by 0.9) for an older one, and a new world that is not at the default size adds
`The maps span World Size and Edge Size: N m across`. Not every world made in 0.10 is a new world (for example, a
world made from a preset that ships with the mod is version 11, chapter 10), so read the line. Everything in this
document that is quoted in metres from the centre assumes the default sizes and the 21,000 m square, which is also
what the workspace's generator and checkers assume.

A pixel is not a cell: pixel `i` of `N` lies at `(i / (N - 1) - 0.5) x side`, so the spacing is
`side / (N - 1)`, and the first and last pixels sit on the square's edges.

| Image size | Metres per pixel (21,000 m square) |
|---|---|
| 2048 x 2048 | 10.26 |
| 4096 x 4096 | 5.13 |
| 8192 x 8192 | 2.56 |
| 10,501 x 10,501 | 2.00 exactly |
| 16,384 x 16,384 (the largest) | 1.28 |

ProximaMaxi is 2048. The game's own biome grid (chapter 3) is 12 m, so 2048 is already finer than
anything the game samples for biomes and locations; bigger images only buy terrain detail, at a cost in
generation time that grows with the square of the size. A bigger square spreads the same pixels wider: 2048 px over
a 65,528 m square (World Size 32,264 + Edge Size 500) are 32 m apart, coarser than the game's grid, and the 16,383 px
maps of a real world of that size are 4.00 m apart. Memory used to be the other cost (a 10,501 px map set held
1.32 GB); maps are now held in tiles and the same set takes about 99 MB (chapter 10).

**Sample: pixels and metres, both ways.**

```python
SIDE = 21000.0                          # 2 x (World Size + Edge Size): the default sizes

def pixel_to_world(i, j, n):            # i from the west edge, j down from the north edge
    return (i / (n - 1) - 0.5) * SIDE, (0.5 - j / (n - 1)) * SIDE    # (x east, z north)

def world_to_pixel(x, z, n):
    return round((x / SIDE + 0.5) * (n - 1)), round((0.5 - z / SIDE) * (n - 1))

print(world_to_pixel(-108, -2201, 2048))   # (1013, 1238)
print(pixel_to_world(1013, 1238, 2048))    # (-107.7..., -2200.5...)
```

**Worked example.** ProximaMaxi's start temple is meant to stand at x -108 m, z -2,201 m (108 m west and 2.2 km
south of the centre). On its 2048 px maps that is pixel (1013, 1238): 1013 pixels from the left edge, 1238 down from
the top. Back again, that pixel lies at (-107.7, -2,200.5), within half a pixel (5 m) of the aim.

> **Check:** `check.py` prints each pinned site's distance from the centre (`StartTemple ... 2203 m from centre` on map
> version 13), and the square root of 108² + 2,201² is 2,203.6. A distance that is off by thousands of metres means a
> flipped axis (north at the bottom) or a square of the wrong side.

The playable world ends at a radius of World Size (10,000 m by default) and the land drops away to the
sea over the edge ring, to World Size + Edge Size. Land within about 700 m of the playable edge is possible
but the edge water bites at it; ProximaMaxi's rim chains stop at 0.90 to 0.96 of the half-width.

> **Rule:** World Size + Edge Size past **16,350 m** (a square wider than 32,700 m) makes a **big world**, where the
> game's own filing of objects goes wrong, in up to three ways that begin at about 16.4 km, 22.1 km and 32.7 km from the
> centre (chapter 10). A NEW world that big is made with
> **wide sectors** by default (`[07 BetterContinents.Misc] Wide Sectors = Auto`), and a wide world needs Better
> Continents 0.10.3 or later from then on. Read chapter 10's "Worlds past 16 km" before you choose such a size. World
> Size + Edge Size can go up to 65,000 m; at 2 m a pixel 16,384 px cover 32.7 km (World Size 15,850 + Edge Size 500),
> at 4 m a pixel 65.5 km.

## The files

The mod loads every correctly named file from the config's `Directory` (the "project directory"):

| File | Format | What it does |
|---|---|---|
| `heightmap.png` | 16-bit greyscale | terrain height; the whole vertical range of the world |
| `biomemap.png` + `biomemap.txt` | 8-bit RGB + legend | the biome of every pixel; colours from the legend |
| `heatmap.png` | 16-bit greyscale | Ashlands heat; ALSO decides what is Ashlands (heat > 0) |
| `forestmap.png` | 16-bit greyscale | tree density; higher is more forest (with the config in appendix B) |
| `lavamap.png` | 16-bit greyscale | lava in the Ashlands; the game's Ashlands vegetation mask |
| `locationmap.png` + `locationmap.txt` | 8-bit RGB + legend | pinned sites for the start temple, bosses and vendors |
| `altbiomemap.png` + `altbiomemap.txt` | 8-bit RGB + legend | planted alt biomes |
| `coldmap.png` | 16-bit greyscale | the Deep North: weather, snow and calm sea wherever it is above black (`Coldmap Scale`, default 10, multiplies it) |
| `no_spawns_mask.png` (or `nospawns.png`) | grey picture | the location exclusion mask: no default random location (crypts, dungeons, camps) is placed wherever it is above black |
| `heightmap-fine.png` (optional) | 8-bit greyscale | refines every height of a tall world to 1/256 of a 16-bit step (fine heights, below) |

A file that is not there is not used, and the world goes on without that map: the Directory is a folder of whatever
maps you want, no more. Every map is a square. The generator writes every map of a set at one size, which keeps them
simple to check; the fine picture must be the heightmap's own size.

**Sample: a map folder and the config that reads it.** ProximaMaxi's, as it stands:

```
fire-and-ice/
  heightmap.png      biomemap.png      biomemap.txt
  heatmap.png        forestmap.png     lavamap.png
  locationmap.png    locationmap.txt   altbiomemap.png    altbiomemap.txt
  README.md          (not a map: ignored)
```

```
[00 BetterContinents.Debug]
Directory = /home/rohan/WubarrkCODING/ValheimMods/BetterContinents10/.work/BetterContinents-TestMaps/fire-and-ice

[07 BetterContinents.Misc]
SelectedPreset = From Config
```

On Windows the line reads like `Directory = C:\Users\<you>\Maps\MyWorld` (the guide's form). Appendix B's page on the
config (`b-config.md`) has the whole file that goes with ProximaMaxi.

Use 16-bit PNG for the greyscale maps: one 8-bit step of the heightmap is 0.78 m at Heightmap Amount 1 and
1.57 m at Amount 2, enough to terrace every beach, where one 16-bit step is 3 mm or 6 mm. The generator's
`png.py` writes 16-bit greyscale and 8-bit RGB PNGs with nothing but the standard library.

A map can be up to **16,384 x 16,384** pixels. Save every map as a **plain PNG**: not interlaced, in 8- or 16-bit grey,
grey with alpha, 8-bit RGB or RGBA, or a palette. Better Continents reads such a picture a few rows at a time, with little
memory; any other picture (interlaced, 16-bit colour, another format) is read whole, about 1 GB for a 16,384 px colour
picture while it is read, and for a picture of 4,096 px or more the log says so (`<file> is a picture of a kind that is
read whole ...`). `png.py` writes plain PNGs. A bigger picture is refused before it is read, and the world is made
without that map. The line, from a real log (its path replaced by `<file>`):

```
[Error] [BetterContinents] Cannot use texture <file>: it is 16385 x 16385 pixels, and the largest map Better Continents reads is 16384 x 16384. Scale it down (at 2 m a pixel, 16384 pixels hold a world 32.7 km across).
```

`[07 BetterContinents.Misc] Max Map Size` (4096, 8192 or 16384, the default) sets a lower limit on one machine, for one
short of memory, and then the refusal names the setting. A map that a world already stores is always read. Making a world
from 16,384 px maps took 17 to 39 s and 0.5 to 1.5 GB above the idle server at its highest (measured on one machine),
and a new world with any map more than 8,192 px across is made compact unless `Compact Maps` is Off (chapter 10). While
the maps are read, the game shows its "Please wait"; before Better Continents 0.10.3 the game window froze instead.

| Do | Don't |
|---|---|
| 16-bit grey for the height, heat, forest and lava maps | 8-bit grey heights: terraces of 0.78 m (Amount 1) on every beach |
| 8-bit RGB for the biome, location and alt-biome maps, exact legend colours | colour maps painted with a soft brush, smoothed or anti-aliased |
| plain PNGs: not interlaced | interlaced PNGs, 16-bit colour: read whole, about 1 GB at 16,384 px |
| every map a square, the fine picture the heightmap's size | a map that is not square (`Cannot use texture ...: its width (W) does not match its height (H)`) |

**Sample: what a PNG is, as Better Continents sees it.** A standard-library script (save it as `pnginfo.py`); it
prints the size, the kind, whether the file is plain, and any text record:

```python
import struct, sys

KIND = {(0, 8): '8-bit grey', (0, 16): '16-bit grey', (4, 8): '8-bit grey + alpha',
        (4, 16): '16-bit grey + alpha', (2, 8): '8-bit RGB', (6, 8): '8-bit RGBA',
        (2, 16): '16-bit RGB', (6, 16): '16-bit RGBA'}
PLAIN = ((0, 8), (0, 16), (4, 8), (4, 16), (2, 8), (6, 8))   # and any palette
for path in sys.argv[1:]:
    with open(path, 'rb') as f:
        data = f.read()
    if data[:8] != b'\x89PNG\r\n\x1a\n':
        print(f'{path}: not a PNG')
        continue
    at, text, other = 8, [], []
    while at < len(data):
        size, kind = struct.unpack('>I4s', data[at:at + 8])
        body = data[at + 8:at + 8 + size]
        if kind == b'IHDR':
            w, h, depth, ctype, _, _, interlace = struct.unpack('>IIBBBBB', body)
        elif kind == b'tEXt':
            key, _, value = body.partition(b'\0')
            text.append(key.decode('latin-1') + ': ' + value.decode('latin-1'))
        elif kind in (b'zTXt', b'iTXt') or (kind == b'tRNS' and ctype != 3):
            other.append(kind.decode())
        at += 12 + size
    name = KIND.get((ctype, depth), f'type {ctype}, {depth}-bit')
    name = 'palette' if ctype == 3 else name
    plain = interlace == 0 and not other and (ctype == 3 or (ctype, depth) in PLAIN)
    print(f'{path}: {w} x {h}, {name}, ' + ('interlaced' if interlace else 'not interlaced')
          + ''.join(', ' + o for o in other) + (': plain' if plain else ': READ WHOLE')
          + ('' if w == h else ', NOT SQUARE'))
    for t in text:
        print('    ' + t)
```

Its output on ProximaMaxi's folder (real):

```
heightmap.png: 2048 x 2048, 16-bit grey, not interlaced: plain
biomemap.png: 2048 x 2048, 8-bit RGB, not interlaced: plain
heatmap.png: 2048 x 2048, 16-bit grey, not interlaced: plain
locationmap.png: 2048 x 2048, 8-bit RGB, not interlaced: plain
```

> **Check:** run it on every map before you stage. Every line ends `: plain`, every size is the one you meant, and the heightmap
> is `16-bit grey` (or `16-bit grey + alpha` for Heightmap Alpha, chapter 10). In the game, each map read logs `Time to
> load <path>: N ms`. **If you can only talk**, ask the human for the image's properties in their editor (size, bit
> depth, colour mode) and for the `Time to load` lines of the log.

Other map types exist (terrain, paint, moss, spawn, vegetation, roughness); ProximaMaxi does not use
them and this document does not teach them. The guide does, and appendix B lists all fourteen kinds with
their file names, config keys and console commands, generated from the mod.

## The height maths

This is the single most important derivation in the document. Getting it wrong drowned a whole world
once (every lowland biome 30 m under water) and mis-scaled another (25 m under water everywhere).

From the mod's code (`WorldGeneratorPatch.GetBaseHeightV3`, `GetBiomeHeightWithHeight`, and the export's
`WorldExportMath`) and the game's (`ZoneSystem.m_waterLevel = 30f`, `WorldGenerator.GetHeightMultiplier()
= 200`), with `A` the Heightmap Amount, `Sea Level` the config key `Sea Level Adjustment` (0 to 1, default 0.5) and `SLA`
the offset it makes:

```
v                = grey / 65535              the 16-bit pixel as 0..1
finalHeight      = v * A - 0.15 + SLA        (Blend 1, Add 0, Mask 0, no noise)
SLA              = Lerp(1, -1, Sea Level)    0 at the default Sea Level of 0.5
height (m)       = finalHeight * 200         the game's y; no biome curve
water surface    = 30 m                      finalHeight 0.15
altitude (m)     = height - 30               metres above the water
```

The parentheses are the config's defaults for Heightmap Blend, Add and Mask and no height noise layers, which the
formula assumes; the location rules read the altitude.

Two words are used for two different things. **Height** is the game's y, with the water surface at 30 m;
the export's `README.txt` and `export.cfg` write the formula as "metres" of height. **Altitude** is height
above the water, and is what the game's location rules and this document's tables speak of. A heightmap
that spans heights of -30 m to 170 m spans altitudes of -60 m to +140 m.

At the default Sea Level the maths simplifies, and these five lines are all you need:

```
altitude (m)       = (v * A - 0.30) * 200
waterline pixel    = 0.30 / A
ceiling            = (A - 0.30) * 200 m above the water   (pixel 1.0)
floor              = -60 m, 60 m below the water          (pixel 0.0, at any A)
one 16-bit step    = 200 * A / 65535 m
```

A different Sea Level shifts the whole range: the waterline pixel becomes `(0.30 - SLA) / A`, and each 0.1
below 0.5 lifts all the land 40 m out of the water (`SLA = 1 - 2 x Sea Level`). Everything below assumes the default.

**Heightmap Amount 1 is Better Continents' default everywhere** (the config, the console, the export's
default and the import's fallback). Compare the amounts a map is likely to use:

| Amount A | Waterline pixel | Ceiling above water | Heights spanned |
|---|---|---|---|
| **1** (the default) | **0.300** | **140 m** | -30 m to 170 m |
| 1.6 | 0.1875 | 260 m | -30 m to 290 m |
| **2** (ProximaMaxi) | **0.150** | **340 m** | -30 m to 370 m |

And what a pixel means at each (the last rows are out of reach at Amount 1):

| Altitude (m above the water) | Pixel at Amount 1 | Pixel at Amount 2 | What it is |
|---|---|---|---|
| -60 | 0.000 | 0.000 | deepest seabed (pixel 0 at any Amount) |
| -16 | 0.220 | 0.110 | Deep North water that carries its biome (the frozen ships) |
| -1.4 | 0.293 | 0.1465 | wadeable shallows |
| **0** | **0.300** | **0.150** | **waterline** |
| +26 | 0.430 | 0.215 | finalHeight 0.28, the rule that pulls ground down near the centre |
| +80 | 0.700 | 0.350 | the Deep North boss room wants level ground this high |
| +100 | 0.800 | 0.400 | eleven mountain location types: the frost caves, drake nests, mountain runestones... |
| **+140** | **1.000** | 0.500 | **the Amount 1 ceiling** |
| +150 | out of reach | 0.525 | Moder's altar, the mountain tower ruins |
| +200 | out of reach | 0.650 | Hildir's Howling Cavern |
| +254 | out of reach | 0.785 | the highest peak on ProximaMaxi |
| **+340** | out of reach | **1.000** | **the Amount 2 ceiling** |

<img src="images/height-scale.png"/>

*The same maths as a chart, computed from the formula above: metres above the water against the heightmap pixel at
Amount 1 (blue) and Amount 2 (orange), with the heights the game's mountain and Deep North locations ask for. Notice
that the blue line stops at 140 m, under Moder's altar and Hildir's cavern, and that both lines start at -60 m.*

The game's location rules speak of "altitude": a location with `minAltitude 200` wants pixel 0.65 at Amount 2,
and no ground at all at Amount 1. Appendix C lists every location that asks for 30 m or more, with the pixel it
needs at each Amount.

> **Rule:** **Choose the Amount before you author a single height, and keep it in one place.** A map is only
> right at the Amount it was authored for. At **Amount 1** the highest ground is 140 m above the water, and four
> location types ask for more: Hildir's Howling Cavern (200 m), Moder's altar and the two mountain tower ruins
> (150 m); the rest of the mountain sites (100 m) crowd into the top fifth of the range, pixels 0.80 to 1.00. At
> **Amount 2** the ceiling is 340 m, every vanilla mountain location fits and the range can carry them all. On a
> 1.0 map the cavern placed 0 of 3 in a real build, and Hildir's mountain quest could not be done. A site pinned on
> the location map is placed wherever you pin it (see the location map, below), so a pin can put Moder's altar on an
> Amount 1 summit; the game's random pass cannot.

**When to use which.** Use **Amount 1** when the map's ground stays within 140 m of the water (a lowland or island
world, low relief), or when the map must read right with the mod's default config and no `Heightmap Amount` line. Use
**Amount 2** when the map has the mountains the vanilla progression expects (the cavern, the altar, the tower ruins):
the 16-bit range then spans 400 m instead of 200, so a grey step is 6 mm instead of 3 mm, still far finer than anything
visible. Go higher only for ground more than 340 m above the water ("Tall worlds", below). Whatever the Amount, state it
in the config, because the default is 1.

**Sample: grey values and metres.**

```python
A = 2.0                                   # the Heightmap Amount the config will say

def grey(metres):                         # metres above the water -> 16-bit grey
    return round((0.30 / A + metres / (200 * A)) * 65535)

def metres(g):                            # 16-bit grey -> metres above the water
    return (g / 65535 * A - 0.30) * 200

print(grey(250), round(metres(50790), 2), grey(0), grey(-60))    # 50790 250.0 9830 0
```

**Worked example 1: a 250 m peak.** The peak needs `A = 0.30 + 250 / 200 = 1.55` at least. Take 2 (headroom, and every
vanilla mountain location fits). Its pixel is `0.15 + 250 / 400 = 0.775`, grey 50,790; the waterline is grey 9,830; the
seabed at -60 m is grey 0. In the config:

```
[02 BetterContinents.Heightmap]
Heightmap Amount = 2
```

**Worked example 2: what a pixel means.** A pixel of grey 30,000 is `v = 0.4578`: 31.6 m above the water at Amount 1,
123.1 m at Amount 2. The same file, read at the wrong Amount, puts every hill 90 m higher or lower; that is how a world
came out 25 m under water everywhere.

How to work at the Amount you chose:

1. **Fix it first.** Every constant of a generator that is written in metres goes through one function of the
   Amount. In the workspace that function is `H(metres) = SEA + metres / (200 x A)` in `gen.py`, with
   `SEA = 0.30 / A` from `mapscale.py`; at Amount 1 it is `0.30 + metres / 200`.
2. **Keep it in one file.** `generator/mapscale.py` holds `AMOUNT = 2.0`, the workspace's choice, and the generator,
   `check.py`, `preview.py`, `altbiomes.py`, `locations.py`, `relief.py` and `stage-into-gale.sh` all read it from
   there. Never hardcode it anywhere else. `mapscale.metres(v)` and `mapscale.value(m)` convert both ways. To work
   at Amount 1 in this workspace, change `AMOUNT` in a copy of the generator folder, never in the original that
   ProximaMaxi's staged config depends on, and read appendix A for what else assumes 2.
3. **Say it in the config.** `[02 BetterContinents.Heightmap] Heightmap Amount = 2.0`. The staging script writes
   it from `mapscale.py`, so ProximaMaxi's config states 2 although the mod's default is 1. A folder that holds an
   `export.cfg` states its own Amount there (chapter 9), and it wins over `BetterContinents.cfg`.
4. **Let the map carry it.** A world export writes the Amount and Sea Level it encoded for into the heightmap's PNG
   (a text chunk) and a new world that reads the file at other values warns in the log; `bc info` shows the
   record. `png_extras.py` (appendix A) puts the same record on a generated heightmap.
5. **Prove the scale.** `check.py` counts what is dry per biome at the Amount `mapscale.py` holds, and a drowned
   world shows at once (chapter 6, step 5).

**Sample: the record, written and read back** (real output; `pnginfo.py` is the sample above):

```
$ python3 ../ai-skill/png_extras.py record heightmap.png --set 2
heightmap.png: recorded Heightmap Amount = 2; Sea Level Adjustment = 0.5
$ python3 pnginfo.py heightmap.png
heightmap.png: 512 x 512, 16-bit grey, not interlaced: plain
    BetterContinents: Heightmap Amount = 2; Sea Level Adjustment = 0.5
```

A new world that reads a recorded heightmap at other values logs, as the mod's source writes it:

```
[Warning] <path>/heightmap.png was made by a world export for Heightmap Amount 2 and Sea Level Adjustment 0.5, but this new world reads it at Heightmap Amount 1 and Sea Level Adjustment 0.5, so its land is not at the heights it was made for. The export's export.cfg has the settings it needs.
```

> **Check:** the settings dump the log prints when the world is created, and `bc info` in the world, have the line
> `Heightmap amount 2, blend 1, add 0, mask 0` (real, from a ProximaMaxi world): the first number is the Amount the
> world was made with. With a recorded heightmap there is also `Heightmap made by a world export for Heightmap Amount
> 2, Sea Level Adjustment 0.5`. **If you can only talk**, ask the human to type `bc info` in the console (F5, with
> cheats on) and send you the lines that begin `Version` and `Heightmap amount`.

> **Trap:** The Amount is copied into a world from the config **as it stands when the world is created**.
> Before 0.9.0 that meant as it stood when the game was launched; since 0.9.0 Better Continents re-reads
> the config file whenever it changes on disk, so a world created after staging reads the new values. A map
> drawn for 1.6 and read at 1.0 came out 25 m under water everywhere. The staging script still refuses to run
> while Valheim runs, and the safe order does not change: stage, quit Valheim, relaunch, then create. Whatever
> the order, check `Heightmap amount` in the world's settings dump (`bc info`, or the log at creation).

Two more things the mod does to heights with a heightmap loaded:

* Vanilla's rivers are bypassed (`Heightmap Override All = true`, the default), so **rivers and lakes
  must be carved into the heightmap** or the world has none.
* Unless `Mountains Allowed At Center` is on, the mod caps ground within about 600 m of the world
  centre at 46 m above the water, blending back to the heightmap by 1,000 m. Keep high ground away
  from the centre, or turn the setting on. (The rule is the game's own, which the mod keeps: within 600 m of the
  centre, ground above finalHeight 0.38, 46 m above the water, is cut to 46 m; ground below that is left as it is.)

## Tall worlds: Amounts above 2

Since Better Continents 0.10.3 `Heightmap Amount` takes 0 to 81 (it stopped at 5 before), and the export's `Default
Heightmap Amount` and `bc_export amount=` take 0.01 to 81 (chapter 9). The five lines above hold at every Amount: the
floor stays 60 m below the water, and the waterline, the ceiling and the step move with A.

| Amount A | Waterline pixel | Ceiling above water | Heights spanned | One 16-bit step |
|---|---|---|---|---|
| 1 | 0.300 | 140 m | -30 m to 170 m | 3 mm |
| 2 | 0.150 | 340 m | -30 m to 370 m | 6 mm |
| 5 | 0.060 | 940 m | -30 m to 970 m | 15 mm |
| 10 | 0.030 | 1,940 m | -30 m to 1,970 m | 31 mm |
| 20 | 0.015 | 3,940 m | -30 m to 3,970 m | 61 mm |
| 40 | 0.0075 | 7,940 m | -30 m to 7,970 m | 0.12 m |
| 81 (the most) | 0.0037 | 16,140 m | -30 m to 16,170 m | 0.25 m |

> **Rule:** **Use the smallest Amount that holds the highest peak.** Pixel 1.0 is the ceiling, so a peak `h` metres
> above the water needs `A = 0.30 + h / 200` (a peak of 16,000 m of height, 15,970 m above the water, needs 80.15).
> The step grows with A, and at high Amounts it shows as stairs on gentle slopes; where the stairs still show at the
> smallest Amount, add fine heights (next section).

**Worked example: a range 2,800 m high.** The highest peak stands 2,800 m above the water, so `A = 0.30 + 2,800 / 200 =
14.3`. The land then reaches (14.3 - 0.15) x 200 = 2,830 m of height, a 16-bit step is 200 x 14.3 / 65,535 = 4.4 cm,
and the world is a high world (above 5). The config:

```
[02 BetterContinents.Heightmap]
Heightmap Amount = 14.3
High Terrain = Auto
```

and the line a real build of such a world logged at creation:

```
High terrain: this world's heightmap is read at Heightmap Amount 14.3, above the 5 that older versions allowed, so its land can reach 2830 m: Better Continents patches the game's rules that hold a height (what is inside a dungeon, where the ground is looked for from 3830 m, altitude limits of 1000 m and more, the grass, the AI's tiles)
```

**Above 5, a high world.** Valheim 1.0 was made for land under about 400 m, and a few of its rules hold an absolute
height. A heightmap read at an Amount above 5, the most any version before 0.10.3 allowed, makes a **high world**, and
Better Continents then applies its own versions of those rules (chapter 3 says which, and what stays the game's own). A
world read at 5 or less runs the game's own rules, as every older world does, and one of them shows on a map whose ground
rises above 500 m of height (470 m above the water): the game's grass finds no ground up there. In a high world the
settings dump in the log, and `bc info`, have a `High terrain: ...` line with the top height the world is read at.
`[02 BetterContinents.Heightmap] High Terrain` decides: **Auto** (the default) switches the rules on for a world whose
heightmap is read at an Amount above 5, **On** gives them to every Better Continents world whatever its heights, and
**Off** to none. It is a world setting: a new world takes it when it is made (From Config, `bc_import`, or a Directory's
`export.cfg`, which carries it only when it is not Auto) and keeps it, and stores it only when it is not Auto;
`bc h ht [auto|on|off]` changes it in a running world (Debug Mode, on the machine that runs the world), and players
already connected keep the old mode until they join again. Off costs a world with high ground: no grass above 500 m, no
plants, creatures or locations above about 1,000 m, no terrain, weather or building above 3,000 m (the game takes it for
the inside of a dungeon), and no ground found above 6,000 m.

**Keep `Heightmap Override All` on** (the default) where the heights must be the ones you drew. With it off, the game
makes its own biome heights on top of the heightmap, and the Mountain biome doubles whatever is over 80 m: a 1,000 m peak
in the heightmap stands about 1,900 m, a 2,000 m peak about 3,950 m and Amount 81's 16,170 m about 32,350 m, with 0 to
40 m of the biome's own noise and about 4 m for each unit of slope on top.

> **Rule:** **A world read at an Amount above 5 needs Better Continents 0.10.3 or later** to play as it was made: an
> older version opens it without the high-world rules, and there a player more than 3,000 m up counts as inside a
> dungeon, the grass finds no ground above 500 m, and items, tombstones, plants and creature spawns find none above
> 2,000 to 6,000 m. An older version cannot make one either: it reads a config's `Heightmap Amount` above 5 as 5
> (trap 56). A world whose `High Terrain` is On or Off is not opened by an older version at all: it stops at the setting
> it does not know (`Unknown feature` in its log) and treats the world as one without Better Continents. Tell the human
> before you make one.

## Fine heights

A 16-bit step is 3 mm at Amount 1 and a quarter of a metre at Amount 81, where it shows as stairs on gentle slopes.
**Fine heights** (Better Continents 0.10.3 and later) add 8 bits to every height from a second picture beside the
heightmap: named after it with `-fine` before the extension (`heightmap.png`, `heightmap-fine.png`), 8-bit grey, the same
size. The file format is fixed, format 1:

```
c  = the heightmap's 16-bit value
f  = the fine picture's byte as a signed number, -128 to 127 (a negative f is the byte 256 + f)
v  = (256 * c + f) / 16,776,960         the height value 0..1, in place of c / 65,535
```

16,776,960 is 256 x 65,535, so `f = 0` gives the heightmap's own value and each unit of `f` is 1/256 of a 16-bit step:
24 bits in all, about a millimetre at Amount 81. A **4-bit** fine picture uses only multiples of 16 (-128 to 112), steps
of 1/16 of a 16-bit step, and 4 bits is usually enough. On a 16,383 px map set at Amount 81 the fine picture put the
heights within 0.9 mm of the reference, where the heightmap alone was up to 109 mm off, for 5.7 MB more in the world file
and 1.8 s more to make the world (measured on one machine).

The writer, as the fork's `tools/fine_ref.py` (the format's executable spec) does it, for a height value `v` (0..1) and
`x = v x 65,535`:

```
c = floor(x + 0.5)                          exactly what a plain 16-bit writer makes
f = round((x - c) x 256), to even           kept in -128..127
    4 bits: f = 16 x round((x - c) x 16)    kept in -128..112
then f = 0 under water and on steep ground  (a neighbour a step or more away): good practice
```

So the heightmap is exactly the one a plain writer makes, and a world that does not read the fine picture has the
heights it always had. `gen.py` truncates instead (`int(... * 65535)`, chapter 5): for fine heights, write `c` as above.

The fine picture may carry a record, a PNG text chunk named `BetterContinents` like the heightmap's Amount record:

```
Fine Format = 1; Fine Bits = 4; Heightmap CRC-32 = 2723AFF1
```

The record is optional, and its parts may come in any order; `Fine Bits` is for people (the reader counts the bits the
bytes use). The CRC-32 is zlib's, of the whole `heightmap.png` file: a fine picture whose record names another CRC
belongs to another heightmap and is not used, and one whose record names none is trusted as it is. Make the fine picture
and its record **last**, after the heightmap's own Amount record (chapter 6, step 7): writing that record, or saving the
heightmap from an editor, changes the file's bytes.

**Sample: a writer for the pair, standard library only.** It takes the exact heights (values 0..1, row 0 north) and
writes both files and the record, by the rules above, at 4 bits:

```python
import struct, zlib

def _png(path, w, h, depth, rows, text=None):     # grey PNG, filter 0, optional record
    def chunk(tag, data):
        crc = zlib.crc32(tag + data) & 0xFFFFFFFF
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', crc)
    head = struct.pack('>IIBBBBB', w, h, depth, 0, 0, 0, 0)
    out = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', head)
    out += chunk(b'IDAT', zlib.compress(b''.join(b'\0' + r for r in rows), 9))
    if text:                                       # the record, a tEXt chunk
        out += chunk(b'tEXt', b'BetterContinents\0' + text.encode('latin-1'))
    with open(path, 'wb') as f:
        f.write(out + chunk(b'IEND', b''))

def write_pair(folder, size, values, amount):
    xs = [v * 65535.0 for v in values]
    c = [int(x + 0.5) for x in xs]                 # what a plain 16-bit writer makes
    sea = 0.30 / amount * 65535.0                  # the waterline, at Sea Level 0.5
    fine = []
    for i, x in enumerate(xs):
        f = 16 * round((x - c[i]) * 16)            # 4 bits; Python's round() is to even
        f = max(-128, min(112, f))
        y, k = divmod(i, size)
        near = (i - size if y else i, i + size if y < size - 1 else i,
                i - 1 if k else i, i + 1 if k < size - 1 else i)
        steep = any(abs(xs[j] - x) >= 1.0 for j in near)
        fine.append(0 if x < sea or steep else f)  # 0 under water and on steep ground
    rows = [struct.pack('>%dH' % size, *c[r * size:(r + 1) * size]) for r in range(size)]
    _png(f'{folder}/heightmap.png', size, size, 16, rows)
    with open(f'{folder}/heightmap.png', 'rb') as h:
        crc = zlib.crc32(h.read()) & 0xFFFFFFFF      # of the heightmap as written: so, last
    rows = [bytes(f & 0xFF for f in fine[r * size:(r + 1) * size]) for r in range(size)]
    _png(f'{folder}/heightmap-fine.png', size, size, 8, rows,
         'Fine Format = 1; Fine Bits = 4; Heightmap CRC-32 = %08X' % crc)
```

It keeps the whole map in Python lists, so it is for small maps and for learning; a 16,384 px map needs a writer built
for memory. The fork's `fine_ref.py` (numpy; about 1.5 GB for a 16,384 px pair) has a `write` command that makes a pair
from an existing heightmap at another Heightmap Amount (`fine_ref.py write <folder> --from-heightmap <png> --amount A`). On a 256 px test slope at Amount 40 (5 cm a pixel, under half
a 12 cm step), the fork's checker accepted the pair (real output, shortened):

```
$ ~/upy/bin/python <fork>/tools/fine_ref.py check <folder> --amount 40
Fine heights: heightmap-fine.png refines heightmap.png with 4 bits a pixel.
  heightmap-fine.png: 256 x 256, 8-bit grey, 0.00 MB, record "Fine Format = 1; Fine Bits = 4; Heightmap CRC-32 = 1170A9F0" (after the image data)
  f is not 0 on 61,422 of 65,536 pixels (93.7%), from -128 to 112; 4 bits used (the bytes are multiples of 16)
  Heightmap Amount 40 (given), Sea Level Adjustment 0: a step of heightmap.png is 12.21 cm; with 4 bits, 7.63 mm
```

When the world does not use the fine picture, a `Fine heights: ...` line in the log says why, and the settings dump
repeats it. The checks, in their order:

1. there is no fine file (then nothing is said);
2. the world is version 11, which has no fine heights (an older world, or one made with `Override version` 11;
   chapter 10);
3. Heightmap Alpha as it was before 0.10 (Legacy) reads the heightmap as 8-bit grey (as an older world does);
4. `Compact Maps` is Off (chapter 10);
5. the heightmap cannot be read (an error);
6. the heightmap is not 16-bit grey (grey, or grey and alpha);
7. the fine picture cannot be read (an error);
8. it is bigger than the largest map this machine reads (16,384 px, or `Max Map Size`);
9. it is not 8-bit grey (no alpha, no palette);
10. it is not the heightmap's size;
11. its record's Fine Format is not 1;
12. its record names another CRC-32
    (`... was made for another heightmap.png (its record names CRC-32 ...; this one is ...). If heightmap.png was
    edited, make heightmap-fine.png again or delete it.`);
13. its image data cannot be read (an error);
14. every byte is 0, so it changes nothing (`... the world is the one heightmap.png makes alone`).

Heightmap Alpha on a new world is not a reason: a 16-bit grey and alpha heightmap, read as the blend (chapter 10), takes
fine heights too.

A fine picture that is used logs `Fine heights: heightmap-fine.png refines heightmap.png with N bits a pixel: ground in
steps of ... at Heightmap Amount A (heightmap.png alone: ...)`, makes the world compact (`Compact Maps is on for this
world: its heightmap has fine heights ...`), and gives the settings dump and `bc info` a `Fine heights: N bits a pixel on
top of the heightmap's 16 ...` line. The fork's `tools/fine_ref.py check <folder>` gives the same verdict offline: run it
with `~/upy/bin/python`, which has the numpy and Pillow it needs, and capped (a 16,384 px pair takes about 1.5 GB).
The line a real 16,383 px world at Amount 14.3 logged:

```
Fine heights: heightmap-fine.png refines heightmap.png with 4 bits a pixel: ground in steps of 2.73 mm at Heightmap Amount 14.3 (heightmap.png alone: 4.4 cm), 2.9 MB of tiles, 0.09 bits a pixel. A Better Continents older than this one cannot read a world made with fine heights.
```

> **Check:** `fine_ref.py check` says `refines heightmap.png with 4 bits a pixel` before you stage, and the creation log
> has the `Fine heights: ... refines ...` line and no `Fine heights:` line that gives a reason from the list above.
> Then remember the rule below.

> **Rule:** **A world made with fine heights needs Better Continents 0.10.3 or later for good.** It is always compact and
> stores its heights in a new block format: Better Continents 0.10.0 to 0.10.2 cannot read it (`Failed to load settings
> from <file>: a map saved in format 2, which this version of Better Continents cannot read` in their log), switch Better
> Continents off for the world, give it vanilla terrain and leave its settings file alone (and 0.9 reads no compact
> world). Use fine heights only where the steps show, and tell the human before you make such a world.

A world export writes the fine picture with its record when the export's `fine=` option asks for it: `bc_export
fine=auto|off|4|8`, or the export window's Fine heights choice. `auto`, the default, writes 4 bits where one 16-bit step
is more than 1.5 cm, from a Heightmap Amount of about 4.92; `fine=4` and `fine=8` write it at any Amount, and `fine=off`
never (chapter 9). It is an option of each export, not a config key. The workspace's `png.py` and `png_extras.py` write
neither (appendix A); the sample above does.

## The biome map

The legend `biomemap.txt` (written with the defaults if it is missing) has one line per biome,
`Name: RRGGBB`. The ten names of Valheim 1.0 are below; with Expand World Data installed a legend may
also name the biomes its `expand_biomes` yaml adds. A line that reads badly is logged and skipped, not the
whole legend: an unknown name's colour reads as None, and a vanilla biome with a bad colour keeps its default
one (appendix B shows the rule for every legend kind).

**Sample: `biomemap.txt`**, exactly as Better Continents writes it when the file is missing (copy it as it is):

```
None: 000000
Meadows: 00FF00
BlackForest: 007F00
Swamp: 7F7F00
Mountain: FFFFFF
Plains: FFFF00
Mistlands: 7F7F7F
AshLands: FF0000
DeepNorth: 00FFFF
Ocean: 0000FF
```

A colour may also be written `#RRGGBB` or `r,g,b` (`Meadows: 0,255,0`). A comment is a whole line that starts with `#`;
never put a comment after an entry in this legend or the location legend, because it becomes part of the colour and the
entry is skipped.

Facts that matter when you paint it:

* **Pixels snap to the nearest legend colour**, so keep every edge hard. A blended pixel between
  Meadows and Ocean (0, 128, 128) snaps to Mistlands, and a soft coastline grows a fringe of Mistlands.
  The generator writes exact colours.
* **None** (black) means "let vanilla decide". Never leave it on a map you control: vanilla's biome
  there will not match your heights, and a None region counts as valid for every alt biome.
* **A biome you leave out is skipped**, and every location that needs it is reported as failed. A map
  without Mistlands has no Queen.
* **Where water gets a land biome.** Vanilla keeps the land's biome in the water down to 26 m depth
  and calls it Ocean only deeper. Some coastal locations depend on this: the frozen ships lie in *Deep
  North* water, the dvergr harbours stand in *Mistlands* water. On a map, water is whatever you paint
  it, and painting Ocean right up to the waterline leaves those locations nowhere to go. But the
  alt-biome rules (chapter 3) punish a region whose edge is under water. ProximaMaxi labels Deep North
  water to 16 m depth and Mistlands water to 1 m, never against another biome's shore, and nothing else.
* The **Deep North** in Valheim 1.0 is a real biome with its own locations; vanilla decides its
  weather, snow and calm sea by a fixed geographic test, and the mod makes the weather and the snow follow your
  Deep North pixels instead. Since Better Continents 0.10.5 the calm sea follows them too, drawn and felt (chapter 13);
  the terrain shader's Deep North look stays at the game's fixed circle (chapter 3).
* The mod votes the biome at a world point from the four surrounding pixels (bilinear weights, the
  heaviest biome wins). The checkers reproduce that vote.
* The **ground** inside a 64 m terrain zone follows the biome map only as finely as `Biome precision` allows
  (chapter 9): at 0, the vanilla value, a zone takes its biome from its four corners.

<img src="images/biome-snap.png"/>

*A computed example of the snap: the same Meadows island painted with a soft edge (left), read by the mod's rule, every
pixel to the legend colour nearest in RGB (middle), and painted with exact colours (right). Notice the two fringes the
soft edge grows, Black Forest nearer the land and Mistlands nearer the sea: neither was painted, and both would be real
biomes in the world.*

| Do | Don't |
|---|---|
| paint with exact legend colours and hard edges (a pencil, not a brush; no anti-aliasing) | scale, blur, feather or anti-alias a biome map |
| label water with a land biome only where its locations need it (Deep North to 16 m, Mistlands to 1 m) | paint Ocean up to the waterline of the Deep North and the Mistlands |
| give every biome you want its own colour | leave black (None) on a map you control |
| resize with nearest-neighbour sampling, if you must resize | resize with bilinear or bicubic sampling (it blends colours) |

> **Check:** the log line Better Continents prints for every biome map it reads gives each biome's share. Compare it with
> `check.py`'s `% map` column: on ProximaMaxi they agree to the hundredth. The real line, from a ProximaMaxi world:
>
> `Biome map (2048 x 2048): Meadows 3.04%, Swamp 1.44%, Mountain 2.72%, BlackForest 6.41%, Plains 3.17%, AshLands 3.79%, DeepNorth 6.69%, Ocean 70.13%, Mistlands 2.60%`
>
> A biome you did not paint in that line (a few tenths of a percent of Mistlands on a map without Mistlands) is a
> soft edge somewhere. A `None` share means black pixels.

## The heat map

The mod answers the game's "is this Ashlands?" question with `heat > 0`, literally.

> **Trap:** `heatmap.png` must be **exactly zero** everywhere that is not Ashlands. One stray non-zero
> pixel turns that ground into Ashlands, silently. The generator asserts this before writing, and
> `check.py` counts `heat > 0 on land that is not AshLands` and requires 0.

Heat should still extend into the sea around the Ashlands as a ramp rising toward the coast: that is
vanilla's own ocean gradient and it is what damages ships on the approach. Since Better Continents 0.10.3 it is also
what colours the sea red (per pixel since 0.10.5): the water is drawn red wherever heat > 0 over the sea, with no falloff
past the heat map's pixels (chapters 3 and 13), so the heat field decides how far the red sea reaches. So bound the heat field
geometrically (an ellipse around the Ashlands landmass, faded), not by tracing the biome edge. The
config's `Heatmap Scale` (default 10) multiplies the pixel; most heat effects cap at 1, so a pixel value
of 0.1 is already the full effect, and ProximaMaxi's maximum pixel is 0.16.

> **Rule:** **Write a heat map even for a world with no Ashlands.** With a heat map (and `Heatmap Scale` above 0), the
> sea's heat is the map's heat, so an all-black `heatmap.png` keeps every sea cool. Without one, the game's own Ashlands
> gradient stays (its ring laid out to the world's size on a new world): the sea past that ring in the south is still
> hot, damages ships and is drawn red, on a map that has no Ashlands at all. What is Ashlands ground then follows the
> biome map's AshLands pixels (the mod's code: `GetAshlandsOceanGradient` and `IsAshlands` read the heat map only when
> a world has one).

**Sample: a heat field that keeps the rules**, a pattern for a generator (`sstep` is the smooth step of chapter 5's
minimal generator; `CX, CZ, RX, RZ` are an ellipse round your Ashlands, in metres):

```python
def heat(x, z, biome):                    # 0..1, written as 16-bit grey
    if biome not in ('AshLands', 'Ocean'):
        return 0.0                        # never on other land: heat > 0 IS the Ashlands
    d = ((x - CX) / RX) ** 2 + ((z - CZ) / RZ) ** 2      # 1.0 on the ellipse's rim
    h = 0.16 * sstep(1.0, 0.5, d)         # full well inside, fading to 0 at the rim
    return max(h, 0.02) if biome == 'AshLands' else h    # every Ashlands pixel is hot
```

**Sample: an all-black heat map** (`png.py`, chapter 5):

```python
import png
SIZE = 2048
png.write_gray16('heatmap.png', SIZE, SIZE, [0] * (SIZE * SIZE))   # no Ashlands; a cool sea
```

> **Check:** `check.py` prints the three invariants; all three must be 0, as on map version 13 (real):
>
> ```
> dry ground labelled Ocean: 0   (minimap paints it as sea)
> heat > 0 on land that is not AshLands: 0   (MUST be 0 - IsAshlands is heat > 0)
> AshLands pixels with no heat: 0
> max heat 0.160
> ```

## The cold map and the location exclusion mask

Two more optional pictures, in the same Directory and read by the same square (chapter 2's pixel to world rules).

**`coldmap.png`** (`[06 BetterContinents.Maps] Coldmap File`, `Coldmap Scale`, console `bc cold`): 16-bit grey, the Deep North.
Wherever `scale x pixel / 65535` is above 0 the game's `IsDeepnorth` answers yes, which drives the cold weather, the snow and
calm sea (with `[01 BetterContinents.Global] Deep North Water` on, the default, the wave fade the sea follows is that value
clamped to 0..1). Without a cold map the Deep North follows the biome map's Deep North pixels, and the game's own rule
where the biome map says nothing. The same trap as the heat map: black exactly everywhere that is not Deep North. The usual
form is a ramp over the 200 m at the border (the game's own wave fade) divided by the scale, never below one grey step, which
is what an export writes (chapter 9).

**`no_spawns_mask.png`** (`Location Exclusion Mask`): wherever the mask is above 1 % of white, the game places none of its
random locations; the start temple and the dots of `locationmap.png` are exempt. It keeps towns and roads clean without using
`Skip Default Locations`, which would end all of the game's own placement.

Three more settings in `[01 BetterContinents.Global]` decide what a heightmap world adds on top of its heights: `Mountain Noise`
(default 1; 0 is perfectly flat to the heightmap, on Mountain biomes), `Mistlands Noise` (default 1, the Mistlands crags), and
`Ashlands Water` (default true: whether the Ashlands' red sea follows the world's hot sea, not the game's south circle). Lowlands,
towns and shores stay faithful to the heightmap whatever the noise is. A world made from an export sets both noises to 0, because
the exported heights already hold them (chapter 9).

## The lava map

The game decides Ashlands lava from its Ashlands vegetation mask; the mod loads `lavamap.png` (16-bit)
as that mask. Lava appears where the value is at least 0.6. Locations read the same mask through their
vegetation window: `LeviathanLava` wants 0.6 to 1.0 (it stands in lava), the charred fortress and the
Ashlands boss location want at most 0.1, the Morgen holes at most 0.3, the fortress ruins at most 0.8.
So a map with no lava map has no lava leviathans, and a map with lava everywhere has no fortresses.
ProximaMaxi paints pools (about a tenth of the Ashlands) and streams down the tributary channels, kept
off the beaches; the ground is let down into the pools so that they read as basins.

<img src="images/13c-ashlands.png" width="300"/>

*Map version 13's Ashlands arm as `preview.py` draws it: the lava map tinted orange from a value of 0.25, fully from
0.75 (the game's lava starts at 0.6). Notice the pools in basins and the streams down the channels, and the wide red
ground between them, where the fortresses (at most 0.1) can stand.*

| Location | Lava map value it wants | So it needs |
|---|---|---|
| `LeviathanLava` (the lava leviathans) | 0.6 to 1.0 | lava (the game draws lava from 0.6) |
| the fortress ruins | at most 0.8 | ground that is not deep in a pool |
| the Morgen holes | at most 0.3 | ground clear of lava |
| `CharredFortress`, `FaderLocation` (the Ashlands boss) | at most 0.1 | ground well clear of lava |

> **Check:** `locations.py` places `LeviathanLava` and `CharredFortress` at their full counts (100 and 20 on map version
> 13); a short count with the reason `vegetation` means too little lava, or too little lava-free ground.

## The forest map

Vanilla's forest factor is a noise value where **lower means more forest** (`InForest` is
`factor < 1.15`). The mod normalises it through `InverseLerp(1.850145, 0.145071, factor)` into a 0-to-1
"forestness" `n` (0 bare, 1 dense) and combines it with the map value `fmap` as
`Lerp(n, n * fmap, Multiply) + fmap * Add`; the result is forest (`InForest`) above about 0.41. What black
means depends on the pair:

* At the defaults (`Forestmap Multiply = 1`, `Forestmap Add = 1`) the result is `fmap * (n + 1)`: black,
  and anything below about 0.2, is a clearing; 0.41 or more is forest everywhere; in between, the game's
  own forest pattern decides.
* With `Forestmap Multiply = 0` and `Forestmap Add = 1` it is `n + fmap`: black is the game's own forest,
  and a **higher map value adds trees**, up to forest everywhere from about 0.41.

**Worked example: the same map value under the two pairs.** The result is forest where it passes 0.41:

| Map value | Defaults (1 and 1): result `fmap x (n + 1)` | Additive (0 and 1): result `n + fmap` |
|---|---|---|
| 0 (black) | 0: a clearing everywhere | `n`: the game's own forest |
| 0.15 | 0.15 to 0.30: a clearing everywhere | forest where the game's `n` is above 0.26 |
| 0.30 | forest where `n` is above 0.37 | forest where `n` is above 0.11 |
| 0.45 | 0.45 to 0.90: forest everywhere | forest everywhere |

The two configs, to copy:

```
[04 BetterContinents.Forest]
# the defaults: black is a clearing
Forestmap Multiply = 1
Forestmap Add = 1
```

```
[04 BetterContinents.Forest]
# ProximaMaxi's pair: black is the game's own forest, and the map adds trees
Forestmap Multiply = 0
Forestmap Add = 1
Forest Factor Overrides All Trees = true
```

> **Rule:** Choose the pair by what black must mean. ProximaMaxi uses the additive pair (0 and 1), so its
> map adds woods to the game's own pattern; where open ground must stay open (heath, the slopes above a
> tree line), keep the defaults, where black is a clearing. Leave `Forest Amount` at 0.5 (neutral: its
> offset is `Lerp(1, -1, value)`) and `Forest Scale` at 0.5, the game's own size of forest and clearing
> patches: the default since Better Continents 0.10.2, while 0.10.1 and older default to 1, five times that
> size, so write 0.5 there. Set `Forest Factor Overrides All Trees = true`: without it only the vegetation
> the game itself ties to the forest factor follows the map, and the flag adds the firs, pines, swamp trees,
> roots and webs (13 prefabs, listed in the Guide's Forest page).

Do not hold tree density down to protect the minimap. Vanilla paints the forest overlay only in
Meadows, Plains and Black Forest; Swamp, Mountain and Deep North draw none and Mistlands has its own
mist channel. A minimap that reads as forest everywhere was a bug in the mod's minimap patch (fixed in
0.8.0), not honest density.

> **Check:** the settings dump has `Forestmap multiply 0, add 1` (the pair the world was made with) and `Forest Factor
> overrides all trees` when the flag is on (both real lines, from a ProximaMaxi world). In the world, walk a forest
> edge you painted: the trees should stop where the map says.

## The location map

`locationmap.png` pins specific sites: black is "nothing here", and any pixel of a legend colour asks
for that location at that spot. The legend `locationmap.txt` is `LocationName: r,g,b` with the game's prefab
names; ProximaMaxi pins nine:

```
StartTemple: 255,0,0
Eikthyrnir: 255,153,0
GDKing: 0,255,0
Vendor_BlackForest: 0,0,255
Hildir_camp: 128,0,255
Bonemass: 0,255,255
Dragonqueen: 74,134,232
GoblinKing: 255,255,0
Mistlands_DvergrBossEntrance1: 255,0,255
```

That is the file as it is, one entry a line: copy it as it is. A missing legend is written with the mod's default one,
88 entries, which gives the same colours to the first seven of these and others to Hildir's camp (255,105,180) and the
Queen's entrance (153,0,255); a legend you write yourself holds only the locations you pin.

**Colours must match exactly.** A pixel is a pin only where its colour is a legend colour to the last unit; unlike the
biome map, nothing snaps. A soft-edged dot therefore makes one real pin (its exact core) and a ring of colours no
legend names, which the log lists, one line per colour, as the mod's source writes it:

```
No spawns are mapped to color #<RRGGBB> (which has N spawn positions defined)
```

How a pin becomes a position depends on the world's version:

* **A new world** puts a pin **exactly on its pixel**, on the same grid the height and biome maps use
  (`i / (size - 1)`): a map of 10,501 px over 21,000 m pins on the 2 m grid of its heights. A pin of several
  adjacent pixels of one colour lands on the one nearest its middle, so the middle pixel of a 3 x 3 block is the
  site. Locations that share a colour are dealt out with a seeded random, so the same map gives the same world
  every time. An export folder's maps are the exception: an export writes each location's pixel for the older
  corner reading (`i / size`), and a world made from one reads it so.
* **An older world** picks one pixel of the pin at random and uses its corner (`i / size`), up to a pixel
  south-west of where the other maps put it. Paint a 3 x 3 block rather than a lone pixel so that the pick
  stays within a pixel of the site you chose.

The generator's 3 x 3 blocks are right for both. `locations.py` models a pin as the mean position of the
colour's pixels at `i / (size - 1)`, which is the middle of one block: the position a new world pins.

**Sample: painting a pin**, a 3 x 3 block of one exact colour around pixel `(i, j)` of an `n` px map held as a flat list
of RGB tuples:

```python
def pin(pixels, n, i, j, colour):
    for dj in (-1, 0, 1):
        for di in (-1, 0, 1):
            pixels[(j + dj) * n + (i + di)] = colour

pin(lm, 2048, 1013, 1238, (255, 0, 0))     # the start temple of the worked example above
```

The mod registers these sites before the game places anything, then the game's own placement runs for
everything else (unless `Skip Default Locations` is on, which you do not want: it skips every default
location except the start temple). **The game does not check a pinned site.** It is registered where you put
it, whatever the biome or the altitude, and it counts toward the location's quantity; the game's random pass
then places the rest by its rules. A real build showed it: Moder's altar was pinned on a mountain below its
150 m minimum, and the game placed that one site and failed the other two on altitude. The generator
therefore searches for a suitable pixel near each intended site (right biome, off the river banks) rather
than painting the colour at a fixed coordinate: a boss in the sea or an altar under water is a bad world,
though the game would accept it.

The game keeps one location per 64 m zone, so a pin whose zone already holds a location is not placed. The log
says so (`Location map: X at P was NOT placed: its zone Z already holds H`); keep sites more than a zone apart.

> **Rule:** `Override Start Position` (`[05 BetterContinents.StartPosition]`, with Start Position X and Y in metres
> from the centre, up to 1,000,000 either way) moves the start temple. A new world places it **before** the
> pins, so a pin in its zone cannot take it; an older world places it after them and loses it to a pin there.
> A start that could not be placed logs `The start position override was NOT applied` with the zone and what
> holds it: move the start or the pin.

> **Check:** at creation the log has, for each pin, a `Found #RRGGBB area of 9 size at ...` line (9 is the 3 x 3
> block), a `Selected <name> for spawn position <x>, <y>` line (the position in fractions of the map), and then
> `Position of <name> (1/N) overriden: set to <position>` when the site is registered; no `was NOT placed` and no `No
> spawns are mapped to color` line. Real lines, from a ProximaMaxi world (an older world's log, before exact pins):
>
> ```
> Found #FF0000 area of 9 size at 1012, 1240, selected position 0.4941406, 0.3955078
> Selected StartTemple for spawn position 0.4941406, 0.3955078
> ```
>
> In the world, `bc bosses` puts a pin on the large map for the bosses, the start temple and the trader.

Everything you paint here is a matter of the map's story; everything you do not paint is decided by
the algorithm in chapter 3.

## The alt-biome map

`altbiomemap.png` plants the game's alt biomes on regions of your choice; black is unplanted (the
game's random placement decides there). The legend `altbiomemap.txt` has one line per colour:

```
<alt biome>[ + <alt biome> ...]: <colour>      plant where the image has this colour
<alt biome>[ + <alt biome> ...]: at <x>, <z>   plant on the whole region under x, z
none: <colour>                                 no alt biome here, planted or random
```

The `at <x>, <z>` form takes world positions in metres.

Names are the game's internal names (appendix C lists all 32, with the mod's default colour for each).
`*Mistlands` is a wildcard, `!Name` forces past the content rules, `+` stacks. Colours are `RRGGBB`,
`#RRGGBB` or `r,g,b`; pixels within 20 RGB units of a legend colour count as it, and a colour within 40
units of another is warned about. Black is refused as a legend colour. At most 254 entries.

**Sample: `altbiomemap.txt`**, with each kind of line. Here, unlike the biome legend, a comment may follow an entry
when the `#` has a space on each side:

```
# My island's alt biomes. Black in altbiomemap.png is left to the game.
Mushroom: FF969C                  # the meadow east of the river, painted in the picture
Wolf Mountain: at 1709, 3508      # the whole Mountain region under x 1709, z 3508 (metres)
none: 004080                      # this meadow stays plain, planted or random
```

The first two names and colours are ProximaMaxi's (its whole legend is in appendix C; its own file uses only colour
lines), and `004080` is more than 40 RGB units from every colour of that legend, so it draws no warning beside them.

How planting behaves (the fork's `ALTBIOMES.md` is the authority):

* A colour **claims only the base biomes its alt biomes belong to**. Dark Meadows painted across a
  meadow and its beach takes the meadow and leaves the beach alone. So painting past a biome edge is
  harmless, except for a multi-biome alt (Lantern takes seven biomes, Mushroom two): its colour claims
  all of them, so it must not spill onto neighbouring land you did not mean.
* Every 4-connected patch of one colour becomes **a region of its own**, carved out of the game's
  region; what is left of the game's region stays one region. Nothing is merged. On Ashlands, Deep
  North and Ocean, all patches of one colour form ONE region (the game treats those biomes as one
  region each), counted once.
* Planted regions **ignore the game's occurrence rules** (size, distance, height, position, neighbour,
  chance) and keep its content rules (disabled alt biome, wrong base biome, incompatible pair) unless
  forced with `!`.
* Planted regions **count toward each alt biome's minimum and maximum** when the game then places the
  rest at random on unplanted regions (the quota rule). Plant Mushroom three times and the game plants
  no more (its maximum is 3); plant Fortress Mountain once and the game may add one.
* The grid is 12 m: a patch narrower than a cell or two vanishes or breaks up. Paint whole features.
* The game builds this grid for every world: the alt-biome `Mode = Off` means no alt biomes, not no grid.
* A world carries its own baked copy; editing the PNG or the legend changes nothing for an existing
  world.
* On a new world laid out to a size other than vanilla's the grid covers the whole world, and the `Grid`
  setting has no effect (chapter 10).

| Do | Don't |
|---|---|
| paint whole features: an island, a valley bounded by rivers and coast | paint a speck or a one-cell tongue (it becomes a region of its own and uses a slot) |
| plant up to an alt biome's maximum, and leave the rest to chance | plant past the maximum and expect the game to add more |
| keep a multi-biome alt's colour (Lantern, Mushroom) on the land you mean | let Lantern's colour spill onto neighbouring biomes or their water |
| keep legend colours more than 40 RGB units apart | use two colours so close that pixels between them may go to either |

The game log reports the outcome at every world load: one summary line, one line per colour, and one line per alt biome
with the reason it did or did not place (`+3 planted (counted toward the maximum)`). The summary from a real
ProximaMaxi world:

```
Alt biomes: planted: 23 region(s), 23 alt biome(s) applied, 0 protected (none), 0 skipped for the base biome, 0 refused (disabled or incompatible)
```

> **Check:** at creation the log has `Alt-biome legend altbiomemap.txt: N colours, M points.` (19 colours and 0 points
> on ProximaMaxi) and `Alt-biome map <path>: 2048x2048, N planted pixels, decoded in N ms.`, and no warning that pixels
> `match no legend colour (within 20) and are treated as unplanted` (that warning lists the most common stray colours and
> the nearest legend colour to each). At every load, the summary above with `0 refused`. In the world, `bc ab info`
> reports what the alt-biome pipeline produced for the world and why each alt biome did or did not place, and
> `bc_altbiomes here` describes the region you stand in.

## Baking, the config and the world

> **Rule:** **Maps are baked into the world at creation.** The mod stores every map, with the effect of its
> legend, in the world's `BetterContinents` settings file (`worlds_local/<name>/BetterContinents`, an
> extension-less file inside the world folder). Editing a PNG afterwards does nothing to that world. Every map
> change needs a brand new world, except that `bc reload` (a cheat command, run on the host) reads a changed
> picture into the loaded world (chapter 6).

"Baked" here means the maps. A `placements.bcp` beside them (Better Continents 0.10.4 or later) is read the same way, into the
same settings file: the world's layer of baked buildings and towns, which chapter 12 covers.

> **Rule:** **The config is read when the world is created.** `BepInEx/config/BetterContinents.cfg` in the
> profile is read at launch and again whenever the file changes, and its values are baked into a world when
> the world is created. The safe sequence is still stage, quit the game, relaunch, then create the world.

> **Rule:** **The preset must be `From Config`.** At New World, the dropdown beside the seed must say
> `From Config` (the config's `SelectedPreset = From Config` pre-selects it). Anything else and the mod does not
> read the config's `Directory`: `Disabled` generates vanilla without a warning, and a preset makes the world from its
> own settings and maps (a preset that ships with the mod holds none, and makes a version 11 world, chapter 10).

**Sample: the sequence to give a human**, word for word (it is chapter 6's step 9):

```
1. Quit Valheim if it is running, then start it again with the profile that has
   Better Continents.
2. Start the game with your character, then press New World in the world list.
   Type a NEW name (never one you have used before).
3. Set the dropdown beside the seed to "From Config". Press Create.
4. Wait: the world takes longer than a vanilla one to make. Then play into it.
5. Quit, and send me the log: <profile>/BepInEx/LogOutput.log (it is replaced every
   time the game starts, so copy it before you start the game again).
```

> **Check:** the creation log says `applying selected preset 'From Config'` (real line:
> `... first time save of ProxEra01, applying selected preset 'From Config'`), then `Time to load <path>` for each map
> of the Directory, then the settings dump, whose first line is `Version 12` (13 since 0.11.0) for a new world. A line naming another
> preset, or no `Time to load` lines, means the world was not made from your maps: make a new one.

On a world that uses Better Continents, the server and every player must run exactly the same Better Continents
version as the host (a join with another version is refused, chapter 10), but they do not need the images: the world
carries them. A dedicated server cannot create a Better Continents world from a config: Better Continents makes a
world's settings only from the game client's New World screen (a server that creates a world on its first start gives
it none, so it runs vanilla). Create the world on a client, then copy its folder to the server; joining players get the
maps from the server.
