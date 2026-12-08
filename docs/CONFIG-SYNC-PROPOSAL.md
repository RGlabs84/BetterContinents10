# Better Continents: which settings an admin changes on the fly, and how to lock and sync them (proposal)

**DECIDED AND BUILT, 2026-12-07 (Better Continents 0.12.0).** The owner's answers to section 7: (1) group A as listed, `Largest Size` and `Lakes On Map` included ("server
owns it"); (2) the pole shader swap and its regions "synced and locked now"; (3) "ServerSync, mod required", "new floor 0.12.0" (not the `ModRequired = false` this page
proposed: a server refuses a player without Better Continents 0.12.0, and a player with it is refused by a server without it); (4) "fold all into 0.12.0". What was built is in
`BcSync.cs`, `SettingsSchema.Synced` and `docs/API.md` section 7. Not built from this page: greying out the "server only" settings of group B on clients, and removing the older
`BetterContinentsLiveConfig` message (it still sends `Hud` and `Allow Export` beside ServerSync). The rest of this page is the proposal as it was written.

For the owner. 2026-12-07, written with the release then called 0.11.3 in the working tree. **A proposal as written: see the box above for what was decided.**
Asked for with: "audit the configs for settings an admin may want to change on the fly, then propose how we lock and server sync them".

## 1. Where Better Continents stands today

- **107 settings** in `BetterContinents.cfg` (`SettingsSchema.cs`), in three scopes:

  | Scope | Count | What it means |
  |:--|:--|:--|
  | World | 64 | a default for NEW worlds, baked into the world's own settings file when the world is made, and not read again for that world |
  | Live | 38 | read while the game runs, by each machine for itself |
  | Local | 5 | this install's bookkeeping (`Debug Mode`, `Debug Reset Command`, `NexusID`, `SelectedPreset`, `Config Version`) |

- **A running world's settings are already the server's.** They live in the world's folder, and the server sends them to every
  player before the world starts on their machine (Better Continents' own join step). No config sync is needed for them.
- **Three Live settings follow the server today**, through Better Continents' own message `BetterContinentsLiveConfig`
  (`LiveConfig.cs`): `Hud`, `Allow Export`, and from 0.12.0 `Allow Pole Shader Overrides`. The admin changes them by editing the
  server's config file, which the server re-reads and sends on at once.
- **Better Continents does not use `libs-Tools\ServerSync.cs`.** Studio rule 4 says every mod does. That is the gap this
  proposal closes: there is no lock, an admin cannot change a value from their own game, and the other 35 Live settings are decided by
  each machine alone.

## 2. The audit: every setting an admin may want to change while the server runs

Only Live settings qualify. A World setting changes nothing in a world that exists (section 5 covers those).

### A. Should be the server's (synced, admin locked)

| Setting | Why the server should own it | Today |
|:--|:--|:--|
| `Fix Poles On Stretched Worlds` | It decides where snow is painted, where the calm sea is felt (boat physics run on whichever machine owns the boat) and which weather a place has. Two players with different values see and feel different worlds | each machine alone |
| `Allow Pole Shader Overrides` | Whether another mod decides the shader looks | **synced since 0.12.0** (own message) |
| `Hud` (export) | Whether players see the export HUD | synced (own message) |
| `Allow Export` | Whether players may export the world | synced (own message) |
| `Largest Size` (export) | A 16,384 px export is heavy for whoever serves the data; the admin sets the ceiling | each machine alone |
| `Lakes On Map` | What the map shows of the world is a rule of the realm, not a taste | each machine alone |
| `Built-in Wastes Rule` | Where the Wastes biome is | travels with the world's upgrade state already; shown as the server's |

### B. Read only on the machine that runs the world (no sync needed; show them as "server only")

`Settings Transfer Rate`, `Upgrade World Radius`, `Fit Location Windows To The World Radius`, `Wide Sectors`, `Max Map Size`,
`Map Memory`, `Compact Maps`, `Debug Mode`, `Debug Reset Command`. A player's copy of these does nothing while they are a client.
Proposal: no sync, but the description of each says so in its first words, and Configuration Manager shows them greyed out on a
client (the `ConfigurationManagerAttributes` class is already in the repo).

### C. A player's own (stay local)

- Hotkeys and dialog defaults: `Hud Hotkey`, `Window Hotkey`, `Default Size`, `Default Heightmap Amount`, `Default Sea Level`.
- How much their machine draws: `Draw Distance`, `Draw Scale`, `Detail Scale`, `Shadows`, `Light Distance`, `Light Count`,
  `Light Shadows`, `Seat Distance`, `Lake Build Range`, `Lake Build Budget`, `Soft Far Sea`, `Own Water`.
- Taste and diagnosis: `Tints`, `Lake Sound`, `Diagnostics`, `Verbose Log`.

### D. Cannot be synced

`Mod Compatibility For Valheim 1.0.30` and `Claim Pole Fixes Early` are read by the preloader when the game starts, long before
any server is known. They stay each machine's own.

### E. One decision that is yours: the pole shader swap

`Pole Shader Swap (experimental)` and `Pole Shader Regions` are each player's own today, and a server cannot turn the look on for
its players. An admin of a realm like New Dawn or Blood Fury plausibly wants one look for everyone. But the swap patches shaders
on the player's machine (a one-time job of seconds, and memory) and is still marked experimental. Two ways:

1. **Leave both personal until the swap is no longer experimental** (recommended), then add one server setting
   `Pole Shader Swap For Everyone` (Off: each player decides, as today; On: on for all) instead of locking the player's own switch.
2. Sync and lock both now: the server's values apply to every player.

## 3. How: adopt ServerSync, as every sibling mod does

`libs-Tools\ServerSync.cs` by `<Compile Include>`, the pattern of StackIT, Fatty, Njord and the rest
(`IMPLEMENTATIONS\SharedInfrastructure.md`). What it gives that the own message does not:

- **A lock.** One setting, `Lock Configuration` (on by default). While it is on, a player's own values for the synced settings
  are not read.
- **On the fly, from the admin's own game.** A player in the server's `adminlist.txt` changes a synced value in their
  Configuration Manager; it goes to the server, is saved in the server's config, and reaches every player at once. Editing the
  server's file keeps working (Better Continents' file watcher raises the same change).
- **No code per setting.** A setting is registered once as synced or not; today each synced value is a hand-written field in a
  versioned package.

Shape of the change:

```csharp
internal static readonly ConfigSync Sync = new("BetterContinents")
  { DisplayName = ModInfo.Name, CurrentVersion = ModInfo.Version, MinimumRequiredVersion = ModInfo.Version, ModRequired = false };
// SettingsSchema: a fourth flag on a Live setting, `Synced`, and one place that binds:
//   var entry = config.Bind(...); Sync.AddConfigEntry(entry).SynchronizedConfig = def.Synced;
//   Sync.AddLockingConfigEntry(lockEntry);
```

Three points that need care, each with a known answer:

1. **`ModRequired` stays false.** With it true, ServerSync works in both directions: a server refuses a player without Better
   Continents, and a player WITH it is logged out of any server WITHOUT it (`PEERINFO-HOLD-AND-SERVERSYNC-FACTS.md`, the last
   section). Players on your realms also join other servers with the same profile. Better Continents already has its own gates
   where a gate is needed: a world it shapes cannot be loaded without it, and a world with an upgrade refuses a client without
   the core. So ServerSync is used for the config only, and Better Continents' own join step stays the version check. **This is
   a deliberate departure from "the version handshake through ServerSync" in rule 4; say if you want it the other way.**
2. **The join.** Better Continents holds a joining player's `PeerInfo` to send the world's settings first. ServerSync buffers
   the same message. The same facts sheet, section 5, records that Better Continents' way of holding it (wrapping the handler
   when it is registered) works beside about 45 other mods that embed ServerSync; Better Continents carrying a copy itself is one
   more of the same. It must still be shown by a real client joining a real server before release.
3. **Old clients and servers.** The message `BetterContinentsLiveConfig` stays for one version, so a 0.11.x client on a newer
   server (and the reverse) still gets `Hud`, `Allow Export` and `Allow Pole Shader Overrides`. From the version after, only
   ServerSync carries them.

## 4. What the admin and the player would see

- Server config: a new first entry `Lock Configuration = On`; the seven settings of group A marked "[Synced with Server]" by
  ServerSync in the file's comments.
- A player's Configuration Manager while connected: group A greyed out with the server's values; group B greyed out as "server
  only"; group C as today.
- An admin's Configuration Manager while connected: group A editable, and a change applies to everyone in about a second.
- The log, once per change: who changed what, in Better Continents' words (as `LiveConfig` says it today).
- `BetterContinents.WorldApi` gains nothing and loses nothing: `FromServer` already says whose values a client holds.

## 5. World settings of a world that exists

Not config, so not part of the sync, but it is what "change on the fly" means for a world's shape: the `bc` console commands with
`Debug Mode` on, on the machine that runs the world. They are the place to audit next: which of them an admin can run from their
own game on a dedicated server, and whether each checks the admin list on the server (rule 3). I have not audited them here.

## 6. Size, order and checks

| Step | Work | Shown by |
|:--|:--|:--|
| 1 | `ServerSync.cs` compiled in; `Synced` flag in `SettingsSchema`; `Lock Configuration`; group A registered; `LiveConfig` reads the effective values from one place | offline: `livecfg-tests` extended (lock on and off, admin and not, old and new package) |
| 2 | Group B greyed out on clients; descriptions | reading the generated config and README (forge) |
| 3 | A dedicated server with a config edit on the fly | `tools\server-smoke.ps1` |
| 4 | A real client joining, an admin changing a value from their game, a second player seeing it | the client rig plus one manual two-player check: **needs you** |

This is a protocol addition, so it belongs in **0.12.0**, not in 0.12.0. 0.12.0 ships the one switch you asked for through the
message that already exists.

## 7. What I need from you

1. Group A as listed: anything to add or take out? (`Largest Size` and `Lakes On Map` are the two judgement calls.)
2. The pole shader swap: way 1 (stay personal for now) or way 2 (sync and lock now)?
3. `ModRequired = false` with Better Continents' own join step as the version check: agreed?
4. Go ahead for 0.12.0 after 0.12.0 is out, or fold it into 0.12.0?
