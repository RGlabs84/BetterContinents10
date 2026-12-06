#!/usr/bin/env python3
# Added by Wubarrk on 2026-11-24 for the biome API (0.11.0).
# SPDX-License-Identifier: MIT
#
# Makes assets/samples/wastes/biomemap.png and biomemap.txt: a small painted biome map for a vanilla-sized world (the maps span 21000 m: World Size 10000 m
# plus Edge Size 500 m, centred on the world's centre) with MonkeyMagicMan's The Wastes in two wedges, the shape of expand_world_wastes.yaml: centred on west and east,
# 60 degrees wide, from 0.77 of the world radius (7700 m) to its rim. Deterministic: no random numbers, the same bytes every run.
#
#   python3 -I tools/sample-wastes/make_sample.py [size]        (default 1024; PIL is used to write the PNG)
#
# The rest of the map is a plain stand-in for vanilla's bands (Meadows in the middle, then Black Forest, Plains, Mistlands, the Ashlands in the south, the Deep North in
# the north, mountains in four blobs, ocean past the rim). It is a sample to try the legend and the API on, not a good world.
import math
import os
import sys
from PIL import Image

SIZE = int(sys.argv[1]) if len(sys.argv) > 1 else 1024
TOTAL = 21000.0            # metres the map spans (World Size 10000 + Edge Size 500, twice)
RIM = 10000.0              # World Size: land ends here
WASTES_INNER = 0.77 * RIM  # expand_world_wastes.yaml: minDistance 0.77
WASTES_HALF_ANGLE = 30.0   # +-30 degrees around west and east (sector 0.1667..0.3333 and 0.6667..0.8333 of the circle, clockwise from north)

LEGEND = [
    ("None", "000000"),
    ("Meadows", "00FF00"),
    ("BlackForest", "007F00"),
    ("Swamp", "7F7F00"),
    ("Mountain", "FFFFFF"),
    ("Plains", "FFFF00"),
    ("Mistlands", "7F7F7F"),
    ("AshLands", "FF0000"),
    ("DeepNorth", "00FFFF"),
    ("Ocean", "0000FF"),
    ("wastes", "D99940"),
]
COL = {name: tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) for name, c in LEGEND}

MOUNTAINS = [(-3200, 2600, 900), (3600, -2400, 800), (-1500, -4200, 700), (900, 5200, 800)]
SWAMP = [(5200, 1800, 1100), (-5600, -2200, 1000)]


def biome(x, z):
    r = math.hypot(x, z)
    if r > RIM + 400:
        return "Ocean"
    # a wobble of the rim so that the coast is not a perfect circle
    wobble = 350.0 * math.sin(x / 1900.0) * math.cos(z / 1500.0)
    r_eff = r + wobble
    if r_eff > RIM:
        return "Ocean"
    if z < -7600 + 300 * math.sin(x / 1300.0):
        return "AshLands"
    if z > 7600 + 300 * math.sin(x / 1100.0):
        return "DeepNorth"
    # the wedges: angle from the west/east axis
    ang = math.degrees(math.atan2(z, abs(x)))
    if r_eff >= WASTES_INNER and abs(ang) <= WASTES_HALF_ANGLE:
        return "wastes"
    for cx, cz, cr in MOUNTAINS:
        if math.hypot(x - cx, z - cz) < cr:
            return "Mountain"
    for cx, cz, cr in SWAMP:
        if math.hypot(x - cx, z - cz) < cr:
            return "Swamp"
    if r_eff < 2500:
        return "Meadows"
    if r_eff < 4800:
        return "BlackForest"
    if r_eff < 7400:
        return "Plains"
    return "Mistlands"


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    out = os.path.normpath(os.path.join(here, "..", "..", "assets", "samples", "wastes"))
    os.makedirs(out, exist_ok=True)
    img = Image.new("RGB", (SIZE, SIZE))
    px = img.load()
    counts = {}
    for py in range(SIZE):
        z = (0.5 - (py + 0.5) / SIZE) * TOTAL          # the picture's top row is the north
        for pxl in range(SIZE):
            x = ((pxl + 0.5) / SIZE - 0.5) * TOTAL
            name = biome(x, z)
            px[pxl, py] = COL[name]
            counts[name] = counts.get(name, 0) + 1
    img.save(os.path.join(out, "biomemap.png"), optimize=True)
    with open(os.path.join(out, "biomemap.txt"), "w", newline="\n") as f:
        f.write("# The Wastes sample (tools/sample-wastes/make_sample.py). The first ten are Better Continents' default legend; the last is Expand World Data's biome\n")
        f.write("# \"wastes\" (MonkeyMagicMan's The Wastes), in the colour Better Continents registers for it (BiomeApi.WastesColour = The Wastes' minimap colour).\n")
        for name, colour in LEGEND:
            f.write(f"{name}: {colour}\n")
    total = SIZE * SIZE
    print(f"{SIZE} x {SIZE}: " + ", ".join(f"{n} {100.0 * c / total:.2f}%" for n, c in sorted(counts.items(), key=lambda kv: -kv[1])))


main()
