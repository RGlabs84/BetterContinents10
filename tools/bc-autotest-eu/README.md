# bc-autotest-eu (phases E and U of BCAutoTest, 0.11.0)

An in-game driver on the pattern of `~/WubarrkCODING/MagicRunicMod/tools/_precedent/bc-autotest`. Inert unless `BCAUTOTEST_OUT` is set. A phase whose input is missing writes NOT ASSESSED with the reason; it never passes.

Status 2026-11-24 (third version, for 0.11.0 with the upgrade core folded into Better Continents): phase E ran in the lab and passed (10 of 10, `WastesWorldLab/results/BC.md`). Phase U of the
second version failed at U3 in the lab for a real defect, now fixed in Better Continents: `bc upgrade map confirm` wrote the overlay to the sidecar but did not load it into the running world, so the
core's dry run planned against a region of 0 zones, the pin protected nothing, and 103 of 1,614 explored points changed. The third version makes that a FAIL at U2 (a dry run that reports a region of
0 zones, or none of the explored wedge zones inside it) and judges "outside the region" at U3 against the live overlay, not by the geometry U1 assumed. **The U1, U2, U3 of this version have been compiled, not
run in a game** (this agent runs no in-game phase).

## What the phases check

* **E**: a new Better Continents world from the sample map (`assets/samples/wastes`, wastes painted): the biome at the painted points, ground, weather, vegetation, locations inside the region,
  `BiomeApi`, `bc regen dry biome=wastes`, the bridge's proof line. Needs Expand World Data with The Wastes' yaml (Biome data on) and The Wastes.
* **U1** (no relabel rule: `Built-in Wastes Rule = false`, no mod that registers one): a plain world from the same picture with the wastes painted as Mistlands; six exploration spots (three in the wedges); records the biome and height at 2000 points
  in the generated zones and at 1000 points inside 6800 m of the centre (900 m or more from the region), the streams-and-rivers hash and the generated zones, into `ext/u-record.txt`.
  FAILS at once if a rule is registered (that would make the world Native). Also checks the world holds no upgrade state file.
* **U2** (`Built-in Wastes Rule = true`, The Wastes, Expand World Data Biome data on and World data OFF): the same saved world meets the rule: mode must be `Off` (not `Native`) and nothing may change at the
  recorded points; then `bc upgrade map <picture> biome=wastes` (dry run: says what it paints, writes nothing), the same with `confirm` (stages the region), `biomeupgrade` (dry run: mode Off, plan
  complete AND `new biome region:` more than 0 zones AND `generated zones inside the region:` more than 0: either at 0 is a FAIL), `biomeupgrade confirm <pin>`. If the confirm is REFUSED because a boss or vegvisir location sits in the region, the driver logs that (INFO) and repeats it with `force`: the documented
  route (`UpgradeCommand.cs`: "Add the word 'force' to remove them anyway"; the removed instances are listed in the backup's `removed-locations.txt`). Then it checks that a backup exists.
* **U3** (the game started again, a real restart): mode must be `Upgraded` and the overlay live (`BiomeOverlayStore.Current`, else FAIL); every recorded point is classified NOW against that overlay (not by
  the wedge geometry U1 assumed before any region existed): explored ground (all 2000 points) is unchanged, and the explored points that lie inside the region are not wastes (the pin; none inside the
  region is NOT ASSESSED); the points the overlay does not hold are unchanged and not wastes; streams and rivers hash equal U1's; no generated zone lost; the biome is at every sampled wedge point in
  ungenerated ground clear of the pin (pin b: 4 zones from any generated zone; pin a: beyond the farthest explored radius plus 5 zones).

## Why U1 runs with the built-in rule off

The core labels a world Native ("created with the biome") when it is created with a relabel rule registered, and `biomeupgrade confirm` then refuses ("nothing to upgrade"). Since the core is part of Better
Continents there is no session "without BiomeUpgrade" any more; the plain world is made with the rule off: `BetterContinents.cfg` with

```
[13 BetterContinents.BiomeUpgrade]
Built-in Wastes Rule = false
```

and no mod that registers its own rule (the driver checks both and FAILS the premise otherwise). U2 and U3 run with the rule on (the default). U2 then proves the premise: the core reports mode `Off`.

## Environment

`BCAUTOTEST_OUT` and `BCAUTOTEST_PHASE` (E | U1 | U2 | U3) are set by the lab launcher (`LAB_SCENARIO=external` sets them: OUT = `<run dir>/ext`, phase = `LAB_EXT_PHASE`).
`BCEU_MAPS` (folder with the sample's `biomemap.png` / `.txt`), `BCEU_MAPS_PLAIN` (U1: the same picture with the wastes pixels `D99940` painted `7F7F7F`, Mistlands; `run-extra.sh bc` makes it in
`$LAB/.cache/bceu-maps-plain`), `BCEU_RECORD` (U2, U3: the `ext/u-record.txt` U1 wrote), `BCEU_PIN` (U2, U3: `a` or `b`, default `b`; use `b` for the strict check, because pin a protects
everything inside the explored radius, which on this sample is most of the region: the lab measured pin A losing 79.1% of the region on its fixture).

## Build

`HEAVY_ONE_LANE=1 ~/valheim-testbed/heavy.sh 4G eu-build dotnet build -c Release tools/bc-autotest-eu/BCAutoTestEU.csproj`
(and `dist/plugins/BetterContinents.dll` of this tree for BC; rebuild it first if any source is newer).

## The exact command lines for the lab agent (phases E and U)

Run from `~/WubarrkCODING/WastesWorldLab`; each run is one `run-one.sh` start through the RAM gate, one at a time (`run-one.sh` wipes its own output folder first). Common variables:

```
LAB=~/WubarrkCODING/WastesWorldLab; RUNS=$LAB/results/runs/bc
BCD=$LAB/.cache/bceu/BetterContinents.dll; DRV=$LAB/.cache/bceu/BCAutoTestEU.dll      # copies of dist/plugins/BetterContinents.dll and tools/bc-autotest-eu/bin/Release/net4.8/BCAutoTestEU.dll
MAPS=~/WubarrkCODING/BetterContinents10/assets/samples/wastes; PLAIN=$LAB/.cache/bceu-maps-plain
COMMON="LAB_SCENARIO=external LAB_EWS=0 LAB_WASTES=hook LAB_DATA=biome LAB_TIMEOUT=2400 LAB_CREATE_TIMEOUT=900"
```

```
# E  (BC + driver + The Wastes + EWD; no BiomeUpgrade needed)
HEAVY_ONE_LANE=1 env $COMMON LAB_EXT_PHASE=E LAB_EXTRA_PLUGINS="$BCD $DRV" BCEU_MAPS=$MAPS ~/valheim-testbed/heavy.sh 10G lab-bc-E $LAB/tools/run-one.sh $RUNS/phase-E

# U1 (the built-in rule OFF: LAB_CONFIG_FILES with Built-in Wastes Rule = false as BetterContinents.cfg; keeps the saves)
HEAVY_ONE_LANE=1 env $COMMON LAB_EXT_PHASE=U1 LAB_EXTRA_PLUGINS="$BCD $DRV" BCEU_MAPS_PLAIN=$PLAIN LAB_KEEP_SAVES=1 ~/valheim-testbed/heavy.sh 10G lab-bc-U1 $LAB/tools/run-one.sh $RUNS/phase-U1

# U2 (starts from U1's saves; the rule on, the default)
HEAVY_ONE_LANE=1 env $COMMON LAB_EXT_PHASE=U2 LAB_FIXTURE_SRC=$RUNS/phase-U1 LAB_EXTRA_PLUGINS="$BCD $DRV" BCEU_MAPS=$MAPS BCEU_RECORD=$RUNS/phase-U1/ext/u-record.txt BCEU_PIN=b LAB_KEEP_SAVES=1 ~/valheim-testbed/heavy.sh 10G lab-bc-U2 $LAB/tools/run-one.sh $RUNS/phase-U2

# U3 (a new game start, from U2's saves)
HEAVY_ONE_LANE=1 env $COMMON LAB_EXT_PHASE=U3 LAB_FIXTURE_SRC=$RUNS/phase-U2 LAB_EXTRA_PLUGINS="$BCD $DRV" BCEU_RECORD=$RUNS/phase-U1/ext/u-record.txt BCEU_PIN=b ~/valheim-testbed/heavy.sh 10G lab-bc-U3 $LAB/tools/run-one.sh $RUNS/phase-U3
```

Notes for the lab agent (those files are read-only for the BC agent):
* `tools/run-extra.sh bc` still loops over `E U` and passes `BCEU_PIN=a`; it must loop over `E U1 U2 U3`, load no BiomeUpgrade.dll at all (BC carries the core), switch the rule off for U1 only, give U2 and U3 `LAB_FIXTURE_SRC` (the previous run's folder, which holds `saves/`) and `BCEU_RECORD`, set `LAB_KEEP_SAVES=1` for U1 and U2, and use `BCEU_PIN=b`. `tools/analyze.py bc` must read `phase-U1`, `phase-U2`, `phase-U3` (`ext/results-U*.tsv`).
* The record file lives in U1's run folder (`phase-U1/ext/u-record.txt`): do not re-run U1 between U2 and U3, and do not clean `phase-U1`.
* A run's verdict is the sum of its own `ext/results-*.tsv`; the U sequence passes only if U1, U2 and U3 each end without a FAIL and with no NOT ASSESSED.
