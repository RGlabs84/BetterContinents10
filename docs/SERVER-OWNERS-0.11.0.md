# Better Continents 0.11.0: a note for server owners

Written 2026-11-25 for the 0.11.0 release. Every command and path below was read from this tree's code (`Upgrade/Game/UpgradeCommand.cs`,
`Upgrade/Game/JoinGate.cs`, `Upgrade/Game/DefaultHost.cs`, `BcUpgradeHost.cs`, `SettingsSchema.cs`), not from memory. **Nothing here is claimed to work on
Windows: a Windows tester's run is still to come.**

## 1. Before you install

| Check | Why |
|---|---|
| **The server and every player are on Valheim 1.0.30** (network version 42) | 0.11.0 is built for 1.0.30 and does not support 1.0.21; the game itself refuses mixed versions |
| **Back up `worlds_local/<World>`** | as with every version change |
| **Install the whole package**: `plugins/BetterContinents.dll` **and** `patchers/BetterContinents.Compat.dll` | the patcher is what lets mods built for 1.0.21 run on 1.0.30 (see 2). A mod manager puts it in `BepInEx/patchers/` for you |
| **Delete a stale `BiomeUpgrade.dll`** | the upgrade core is inside Better Continents now. If the old DLL loads first, Better Continents takes its patches off and the log names the file to delete |
| **Everyone runs the same Better Continents version** | anyone else is refused when they join, as before |

## 2. The compatibility patcher and mod-list enforcers

- `patchers/BetterContinents.Compat.dll` is a BepInEx preloader patcher. It gives the game's assemblies two members that 1.0.30 removed
  (`SoftReference<T>.Name` and `BinarySearchDictionary<K,V>.SetValue`) back, **in memory only, and only where they are missing**. No game file is written and **no world is touched**.
  It checked clean offline for Jotunn 2.30.2 (3 call sites) and The Wastes 0.0.1 (8). Expand World Data 1.82.0 no longer needs it.
- The switch is `Mod Compatibility For Valheim 1.0.30` in `[07 BetterContinents.Misc]` of `BetterContinents.cfg`, **on by default**. It is read as text when the game starts:
  change it, then restart. Off: the game's assemblies stay as they are.
- **Mod-list enforcers.** If your server runs a mod-list enforcer, an anti-cheat that checks which files are installed (DwarvenDefender's whitelist, AzuAntiCheat and the like),
  **add `BetterContinents.Compat.dll` to its allowed list.** It lives in `BepInEx/patchers/`, not in `plugins/`, so check whether your enforcer looks there at all.
  I could not verify this against those mods from here: it is the BC agent's open question.

## 3. Who needs Better Continents on a world with an upgrade

- A world **with no upgrade, or with an upgrade that is Off**, asks nothing of anyone.
- A world **with a running upgrade state (mode Native or Upgraded)** refuses a joining client that does not carry the core, which means **every client needs Better Continents 0.11.0**.
  The client sees the game's own "Incompatible version" screen (nothing else can be sent to a game without the core). **With Jotunn installed (New Dawn has it)** that screen also has
  Jotunn's panel, which names the mod: `Missing Mods: Please install the following mods: Better Continents 0.11.0 was not loaded on your game`, with `Better Continents 0.11.0` in the server's column
  (the lab's 1.0.30 screenshot, `1.0.30-Refused-client-names-BC.png`). Without Jotunn the player gets the bare version error. The server's log says why:
  `BiomeUpgrade: refused <name> (<id>): this world has an upgrade state (<biome>, <mode>) and the client has no upgrade core (it needs Better Continents 0.11.0 or newer).`
  A client whose core is older than the server's is told in words instead.
- Better Continents adds itself to Jotunn's list by reflection only: a client always, a server only while its world has a running upgrade state, so nobody is refused for Better Continents where nobody was before.

## 4. Adding a biome to a world you already play

The upgrade never changes ground that was explored. It needs Expand World Data with the biome's yaml and its `Biome data` switch on, a registered biome rule (Better Continents'
built-in rule for The Wastes, or a mod's), and the same Better Continents version on the server and every player.

**Who can run it.** `biomeupgrade` runs on the server or the host. From a client, an admin (a name in `adminlist.txt`) can send it: it is a remote command and the server checks the admin list.
It is not a cheat command, so no `devcommands` is needed for it.

| Step | Command | What happens |
|---|---|---|
| 1 | `biomeupgrade` | The **dry run**. It writes nothing. It prints PASS / FAIL for each precondition, then (after a moment, on a worker thread) the plan: pin **a** (an inner radius) against pin **b** (hole zones), what each would lose, the foreign locations still unplaced inside the region, and a recommendation (`To apply: biomeupgrade confirm a (recommended)`) |
| 2 | `biomeupgrade confirm a` or `biomeupgrade confirm b` | **Backs the world up**, saves the snapshot of every explored zone, removes unplaced foreign locations inside the region, writes the state into the world's save, deletes the minimap cache, and ends with `RESULT DONE. RESTART THE SERVER NOW.` If a boss or vegvisir location would land in the new region it says `REFUSED` and changes nothing; add `force` to go on (`biomeupgrade confirm a force`). If a player explored a zone that touches the region while it planned, it says `ABORTED` and wrote nothing: run `confirm` again |
| 3 | restart the server | The running world keeps its ground until the restart. Every client receives the state when it connects after the restart |
| 4 | `biomeupgrade locations` | After the restart: places the new biome's own locations in zones that are not generated yet. It refuses while the world's mode is still Off |
| 5 | `biomeupgrade status` | What is running and what is stored |

- **The backup is automatic.** A copy of the world's folder (counted and compared; the command refuses if anything is missing) goes to the save data folder, next to `worlds_local`:
  - a world **without** Better Continents (a vanilla or New Dawn world): `BiomeUpgrade-backups/<world>-<label>-<local time>/`, with a `BACKUP-INFO.txt`;
  - a world **with** Better Continents: `BiomeUpgradeBackups/<world>_<label>_<UTC time>/`.
  A Steam Cloud world cannot be backed up this way; move it to local storage first. Removed locations are listed in `removed-locations.txt` in the backup.
- **A world that uses Better Continents** can also stage a painted region first: `bc upgrade map <picture> biome=<name>` (a dry run) and the same with `confirm`.
  `bc` is a cheat command: it needs `devcommands` and is registered for the host only. `bc upgrade clear [confirm]` takes the staged region out, `bc upgrade` shows its state,
  `bc upgrade help` lists the rest. Then the `biomeupgrade` steps above apply unchanged. A client and a Steam Cloud world are refused with the reason.
- **Not yet measured:** whether the alt-biome sectors on the border of the new biome come out the same in explored zones.

## 5. Which worlds each change touches

| Change | Worlds it touches |
|---|---|
| Built for Valheim 1.0.30 | all; every world you have loads as before |
| The compatibility patcher | none (the game's assemblies, in memory) |
| The upgrade core | a world you upgrade; a world with no upgrade state answers "legacy" everywhere |
| Pole fixes (`Fix Poles On Stretched Worlds`, on) | a world Expand World Size stretches (Stretch world other than 1) that does not use Better Continents, such as New Dawn. The ground is not touched |
| Pole Shader Swap (experimental, **off**) | the same worlds; a dedicated server skips it |
| Ring fixes (Ashlands' land and coast) | only a world made since 0.11.0 (settings version 13); every older world keeps its terrain bit for bit |

## 6. Not verified yet

- **Windows.** No part of this was run on Windows; a tester's run is pending.
- Tested on Valheim 1.0.30 on Linux: Expand World Data 1.82.0 and Upgrade World 1.88. A dedicated server on BepInEx 5.4.2360 loaded
  `BetterContinents.Compat.dll` in the real preloader with 0 `MissingMethodException` (it added both members and named Jotunn 2.30.2 at 3 call
  sites and The Wastes 0.0.1 at 8), and a client joined it in 49 s (the lab's run `ded182-join`). The patch was also checked offline against
  Expand World Data 1.80/1.81 and Upgrade World 1.87.
