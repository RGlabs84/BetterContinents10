# Better Continents: the API for other mods (human readable and machine readable)

For mod authors, and for the tools and AI agents that write mods. Better Continents 0.12.0 and later.

**This page is both halves.** Sections 1 to 10 are for a person. Section 11 is the same API as one YAML block that a tool or an
agent can read without the prose: every type, member, signature, thread rule and "since" version. When the two disagree, the
code wins and this page has a bug.

Two public static classes are new in 0.12.0, both inside `BetterContinents.dll`:

| Class | Asks about | Version |
|:--|:--|:--|
| `BetterContinents.WorldApi` | the loaded world: its size and stretch, where its Deep North and Ashlands are, and which mod is in force for each fix of the poles | 1 |
| `WorldRegionShader.API` | the shaders that draw the Deep North's snow look and the Ashlands' look: whether a shader is a copy, which game shader it stands for, which look a place gets; and, where the server allows it, two calls to say where the looks go | 1 |

The older public classes are in section 8: `BetterContinents.BiomeApi` (biome mods), `BetterContinents.BakedPlacements` (the baked
layer), `BiomeUpgrade.Game.Api` (the upgrade core). Section 9 lists what other mods read by reflection today and which call
replaces it.

Use these instead of copying a fix of Better Continents' into your mod, and instead of reading its private fields. A copied fix
runs beside the original: two mods then patch the same call of the game, and the result depends on which one patched first. That
is what happened between Better Continents 0.11.2, Expand World Size 1.47 and Expand World Data 1.86, and it is why Better
Continents now claims those places first and says here who is in force.

## 1. The rules of the contract

1. **The full name is the contract, not the assembly.** Look the type up by its full name among the loaded assemblies.
2. **Plain types only**: `string`, `int`, `float`, `bool`, `Action`, and for the shader class `Shader`. No type of Better
   Continents' appears in a signature, so every member can be bound by reflection, with no reference to the DLL.
3. **Nothing here changes a world.** A world's size, its rings and who owns a fix are decided by the world's own settings. On
   a server those are the server's; a client receives them when it joins, and its answers are the server's values from then on
   (`WorldApi.FromServer`, and `Changed` is raised when they arrive). There is no call that lets a client, or another mod, set
   them. The only two calls that change anything (`SetRingScale`, `SetRegionSource`, section 4) change what a player's machine
   draws, and only while the server's switch allows it.
4. **Safe at any time.** In the main menu, on a world Better Continents does not shape, and before a client has the server's
   values, every query answers as the game itself would: 10000 m, stretch 1, the game's rings, owner `valheim`, shader mode
   `off`. Nothing throws.
5. **Threads.** The point queries (`IsDeepNorth`, `IsAshlands`, `PastRing`, `GroundRegionAt`) may be called from any thread.
   Anything that takes or returns a Unity object, and `RegionAt`, is for the main thread. Events are raised on the main thread.
6. **Versions.** `Version` rises when a member is added. Nothing is removed or re-typed within a major version. A member your
   reflection does not find means an older Better Continents: skip it.
7. **Both sides run Better Continents, 0.12.0 or later.** From 0.12.0 a server refuses a player without it, and a player with
   it is refused by a server without it (ServerSync, mod required, floor 0.12.0). So on a server every answer here is the same
   on every machine, once the server's values have arrived. Your mod stays free to work without Better Continents installed:
   the soft dependency below is still the right pattern.

## 2. Calling it without a reference (the soft dependency)

Do not put `[BepInDependency]` on Better Continents unless you cannot work without it. Bind once, after every plugin's `Awake`
(in your `Start`, or on the first world load), keep the delegates, and behave exactly as before when the type is not there.

```csharp
internal static class BetterContinentsBridge
{
  private static bool looked;
  private static Func<string, bool> owns;                 // WorldApi.Owns(fix)
  private static Func<float, float, bool> isDeepNorth;    // WorldApi.IsDeepNorth(x, z)
  private static Func<float> stretch;                     // WorldApi.Stretch

  private static void Bind()
  {
    if (looked) return;
    looked = true;
    Type api = null;
    foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
      if ((api = assembly.GetType("BetterContinents.WorldApi")) != null) break;
    if (api == null) return;                              // Better Continents is not installed, or is older than 0.12.0
    owns = Make<Func<string, bool>>(api, "Owns", typeof(string));
    isDeepNorth = Make<Func<float, float, bool>>(api, "IsDeepNorth", typeof(float), typeof(float));
    var s = api.GetProperty("Stretch")?.GetGetMethod();
    if (s != null) stretch = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), s);
    // The event: api.GetEvent("Changed")?.AddEventHandler(null, new Action(OnWorldChanged));
  }

  private static T Make<T>(Type api, string name, params Type[] args) where T : Delegate
  {
    var method = api.GetMethod(name, args);
    return method == null ? null : (T)Delegate.CreateDelegate(typeof(T), method);
  }

  /// True when Better Continents is in force for a fix: stand down. False without it: carry on as before.
  public static bool Owns(string fix) { Bind(); return owns != null && owns(fix); }
}
```

A delegate made this way costs the same as a direct call. Do not look the type up on every call.

## 3. `BetterContinents.WorldApi`

### The world

| Member | Answer |
|:--|:--|
| `const int Version` | 1 |
| `bool InWorld` | a world is loaded on this machine (a local world, a server's, or a connection to one) |
| `bool ShapesWorld` | Better Continents shapes the loaded world (its maps or its settings make the terrain) |
| `bool EnabledForWorld` | the world is a Better Continents world at all, also one that keeps the game's terrain. This is what Expand World Size and Expand World Data read today from `BetterContinents.Settings.EnabledForThisWorld` by reflection |
| `bool FromServer` | this machine is a client: the answers are the server's values, as far as they have arrived |
| `event Action Changed` | any answer of this class may have changed: a world was loaded or left, the server's values arrived, a fix changed hands |

### The mod and its settings

| Member | Answer |
|:--|:--|
| `string ModVersion`, `string MinimumVersion` | this Better Continents' version, and the oldest it accepts on the other side of a connection (`0.12.0`) |
| `IReadOnlyList<string> ServerOwnedSettings` | the names of the settings the server owns (section 7) |
| `bool SettingsLocked` | only the server's config and its admins can change those settings now (`Lock Configuration`) |
| `bool SettingsFromServer` | this machine holds the server's values for them now (a client that has received them) |

### The size

| Member | Answer |
|:--|:--|
| `float WorldRadius` | the radius of the land in metres (the game's 10000) |
| `float EdgeSize` | the width of the sea between the land's radius and the world's edge (the game's 500) |
| `float TotalRadius` | `WorldRadius + EdgeSize`: where the world ends |
| `float Stretch` | how many times the game's own distances this world's ring and biome questions are stretched by (Expand World Size's `Stretch world`); 1 when nothing stretches it. A real position is judged by the game as position / `Stretch` |
| `string SizeSource` | who sets the size: `BetterContinents`, `expand_world_size` or `valheim`. The same as `Owner("world-size")` |

With Expand World Size installed, the size is Expand World Size's on every world, and Better Continents, its maps and Expand World
Data go by it. Without it, a world Better Continents shapes has its own `World Size` and `Edge Size`.

### The poles

| Member | Answer |
|:--|:--|
| `bool IsDeepNorth(float x, float z)` | whether a REAL position is in this world's Deep North, by the world's own rules: the game's ring, a stretched ring, the layout's ring, or its maps |
| `bool IsAshlands(float x, float z)` | the same for the Ashlands |
| `bool TryGetRing(string pole, out float centreZ, out float radius, out float wobble, out float frequency)` | a pole's ring in REAL metres (`pole` is `"deepnorth"` or `"ashlands"`). See below for what `true` and `false` mean |
| `bool PastRing(string pole, float x, float z)` | whether a real position is past that ring alone, whatever a map says there |
| `float CalmSea(float x, float z)` | how calm the sea is there as boats, swimmers and fish feel it: 0 full waves, 1 the Deep North's calm sea. Main thread |
| `float AshlandsHeat(float x, float z)` | the Ashlands' ocean heat there: above 0 is the hot sea. Main thread |

A ring is every point farther than `radius + wobble x sin(frequency x atan2(x, z))` from `(0, centreZ)`. The game's own numbers:

| | centreZ | radius | wobble | frequency |
|:--|:--|:--|:--|:--|
| Deep North | -4000 (south of the middle: the Deep North is the north) | 12000 | 100 | 20 |
| Ashlands | +4000 | 12000 | 100 | 20 |

On a world that Expand World Size stretches by S, all three lengths are S times that. On a world Better Continents lays out to
its own `World Size`, the centre and the radius are `World Size / 10000` times the game's, and the wobble stays 100 m.

`TryGetRing` returns **true** when the ring IS the world's answer (Better Continents checks it against `IsDeepNorth` or
`IsAshlands` at points round the edge). It returns **false** when the numbers are only the ring the world would have and
something else decides: a biome map, a cold map or a heat map, or another mod's rule. Then ask `IsDeepNorth` and `IsAshlands`
point by point. Do not rebuild the game's formula from numbers you read elsewhere.

### Who is in force

| Member | Answer |
|:--|:--|
| `IReadOnlyList<string> Fixes` | the fix names below |
| `string Owner(string fix)` | who is in force for a fix on the loaded world: `BetterContinents`, `valheim`, or the GUID of the plugin whose patch decides (`expand_world_size`, `expand_world_data`). `valheim` in the main menu and for a name this version does not know |
| `bool Owns(string fix)` | Better Continents is in force: a mod that carries its own version of the fix stands down while this is true |
| `string Describe(string fix)` | the sentence the log has for it: who is in force and why |

| Fix | What it is | The game's code |
|:--|:--|:--|
| `snow-paint` | snow is painted, and not cultivated, in the Deep North | the `IsDeepnorth` call in `TerrainComp.PaintCleared` |
| `weather` | the Ashlands' and the Deep North's weather | the `IsAshlands` and `IsDeepnorth` calls in `EnvMan.UpdateEnvironment` and `EnvMan.GetBiome` |
| `calm-sea` | the calm sea that boats, swimmers and fish feel | `WorldGenerator.DeepNorthWaveFade` |
| `rings` | the numbers of the two rings, their wobble and their gaps | `IsAshlands`, `IsDeepnorth`, `GetAshlandsOceanGradient`, `GetAshlandsHeight`, `CreateAshlandsGap`, `CreateDeepNorthGap` |
| `world-size` | the world's radius and edge | |
| `shader-swap` | the copies of the game's shaders with the rings moved or taken out | `material.shader` of every material that draws with `Custom/Vegetation`, `StaticRock`, `Piece`, `Heightmap` |

**What Better Continents does to hold a fix**, so that you know what your own patch would meet:

- `snow-paint`, `weather`: the three call sites no longer call `WorldGenerator.IsDeepnorth` or `IsAshlands`. A transpiler that
  looks for those calls in those methods finds none (with Better Continents' preloader patcher they are gone before any plugin
  loads; without it, Better Continents' transpilers run at `Priority.First`). Do not patch around that: ask `Owns`.
- `calm-sea` on a stretched world: Better Continents records the arguments at `Priority.First` and writes them back, divided
  once, at `Priority.Last`. Whatever a prefix in between does to them is discarded.
- `rings` on a world Better Continents shapes and lays out: the ring numbers are not constants in those functions any more (they
  are loads of fields of `WorldSizeHelper.RingNumbers`, and the `WorldAngle` call is `RingNumbers.Angle`). A search for `12000`,
  `4000`, `100` or `400` finds nothing. Expand World Data's wiggle frequency, a prefix on `WorldAngle`, still applies. With Expand
  World Size installed it sizes and lays out every world, rings included, and Better Continents does not claim them: `Owner("rings")`
  then names the mod whose patch sets them, or `valheim`.
- `shader-swap`: see section 4.

## 4. `WorldRegionShader.API`

Valheim's shaders draw the Deep North's snow look and the Ashlands' look by two rings that are numbers compiled into them.
Better Continents can move the rings (copies of the shaders with other numbers) or take them out and give the looks object by
object. **A copy carries the game's own shader name**, so a name cannot tell a copy from the original.

| Member | Answer |
|:--|:--|
| `const int Version` | 1 |
| `const string Host` | `BetterContinents` |
| `string Mode` | `off`, `scale 2` (the game's two rings, moved and resized by that number), or `regions` (no rings: each place has a region) |
| `event Action Changed` | copies were loaded or given back: read your cached materials and shaders again |
| `IReadOnlyList<string> CoveredShaders` | the game shader names covered on this machine now (empty while off) |
| `bool IsCopy(Shader shader)` | this shader object is one of the copies |
| `Shader GameShader(Shader shader)` | the game's own shader for a copy; the shader itself for anything else; null stays null |
| `Shader CurrentFor(string gameShaderName)` | what the game's materials draw with now for that name: the copy, or the game's own while off |
| `float RingScale` | how many times the game's the copies' rings are; 1 while off and in the mode `regions` |
| `int GroundRegionAt(float x, float z)` | the look the GROUND's shader draws at a real position now: 0 none, 1 Deep North, 2 Ashlands. By the game's rings while off, by the moved rings in a `scale` mode, and 0 everywhere in the mode `regions` (the ground keeps the copy without rings) |
| `int RegionAt(float x, float z)` | the look an OBJECT (a tree, a rock, a piece) gets there now: in the mode `regions` the world's own Deep North and Ashlands with the softened border; otherwise as the ground |

### Saying where the looks go (only while the server allows it)

| Member | Does |
|:--|:--|
| `bool OverridesAllowed` | whether a request below is honoured now: the switch `Allow Pole Shader Overrides` |
| `bool SetRingScale(string owner, float scale)` | asks for the looks' two rings at `scale` times the game's. 1, 0 or less withdraws it. Returns whether it is in force now |
| `bool SetRegionSource(string owner, Func<float, float, int> regionAt, int priority)` | says which look every place gets: `regionAt(x, z)` returns 0, 1 or 2 for a real position, on the main thread. Null withdraws it. The highest priority wins. Returns whether it is in force now |

`owner` is your plugin's GUID; it names you in the log and keys your request. A region source always wins over a ring scale; of
two ring scales the last caller's counts.

**Better Continents decides unless the server says otherwise.** `Allow Pole Shader Overrides` ships off. It is one of the
settings the server owns (section 7): its value applies to every connected player, and an admin can change it while the server
runs. A request made while it is off is kept and applies the moment it comes on, so call once when you know your answer and
again when it changes; `false` back does not mean "try again". Listen to `WorldApi.Changed` to hear the switch change. The
requests change what is drawn, with `Pole Shader Swap (experimental)` on (also the server's setting); they never change the world.

Not offered: the object calls of the proposal in `WORLD-REGION-SHADER-API.md` (`ApplyRegion`, `MaterialFor`).

**If your mod swaps shaders too:** while Better Continents' swap is on, only it assigns the covered shaders. Stand down while
`Mode != "off"`, or while `WorldApi.Owns("shader-swap")`. Until a mod does that by itself, Better Continents holds a swap it
knows (Expand World Data's and Expand World Size's `Common.PoleShaderSwap`) through that swap's own `Configure`: it is asked for
no rings while Better Continents' swap is on, and gets its last request back when it goes off.

**If your mod recognises a game material by its shader's name:** the name still matches a copy. Use `GameShader(material.shader)`
when you need the original object, and listen to `Changed` if you cache.

## 5. For The Wastes

The Wastes 0.2.0 (`WastesRings.ReadScale`) reads two private fields of Better Continents by reflection,
`BetterContinents.PoleShaderSwap.loadedFor` and `ByOriginal`, to learn where the ground's shader draws snow or ash, so that the
desert ground matches. **Both fields stay as they are**, so 0.2.0 keeps working. The calls to move to:

| Today | With the API |
|:--|:--|
| `loadedFor` (a float) and `ByOriginal.Contains("Custom/Heightmap")`, polled every 2 s | `WorldRegionShader.API.RingScale`, and the `Changed` event in place of the poll |
| `WastesRings.Past(x, z)`: the game's two rings, divided by that scale | `WorldRegionShader.API.GroundRegionAt(x, z) != 0` |

`GroundRegionAt` is right in a case the fields get wrong. In the mode `regions` (a Better Continents world whose poles come from
its maps) `loadedFor` is 1, which reads as "the game's rings", but the ground's copy has **no** rings there:
`GroundRegionAt` answers 0 everywhere, where `Past` still answers true beyond the game's two circles.

```csharp
// once, after every plugin's Awake
Type shaderApi = null;
foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
  if ((shaderApi = assembly.GetType("WorldRegionShader.API")) != null) break;
if (shaderApi != null)
{
  var region = shaderApi.GetMethod("GroundRegionAt", new[] { typeof(float), typeof(float) });
  groundRegionAt = (Func<float, float, int>)Delegate.CreateDelegate(typeof(Func<float, float, int>), region);
  shaderApi.GetEvent("Changed").AddEventHandler(null, new Action(GroundTools.RebuildWastes));
}

// in place of WastesRings.Past(x, z)
bool past = groundRegionAt != null ? groundRegionAt(x, z) != 0 : PastGameRings(x, z);
```

For the world's radius, The Wastes reads Expand World Size and Expand World Data itself and passes one to the other
(`WastesEwsBridge`). `WorldApi.WorldRadius`, `TotalRadius` and `Stretch` give the one size in force, with `SizeSource` saying
whose it is; nothing needs to be passed on for a world Better Continents shapes, which tells Expand World Data its size itself.

## 6. For Expand World Size and Expand World Data

Each of your copies of a pole fix can stand down on one question, asked once per world load and again on `Changed`:

| Your patch | Stand down while |
|:--|:--|
| `Stretch.TranspilerPaintCleared` on `TerrainComp.PaintCleared` | `WorldApi.Owns("snow-paint")` |
| `Stretch.StretchIsAshlandsDeepNorthTranspiler` on `EnvMan.GetBiome` and `EnvMan.UpdateEnvironment` | `WorldApi.Owns("weather")` |
| `Stretch.DeepNorthWaveFade` (the prefix that divides) | `WorldApi.Owns("calm-sea")` |
| `PoleRingPatches.*` on the ring functions | `WorldApi.Owns("rings")` |
| `PoleShaderSwap` | `WorldApi.Owns("shader-swap")`, or `WorldRegionShader.API.Mode != "off"` |

Nothing breaks if you do not: Better Continents holds each of them by itself (section 3), and your patch then finds nothing to
change and logs that. Standing down only makes those log lines go away.

`WorldApi.EnabledForWorld` answers what `BetterContinents.IsEnabled()` in your bridges reads today from the `Settings` field. The
field stays; the property does not depend on its type or its name.

## 7. Settings the server owns

From 0.12.0 Better Continents carries the studio's ServerSync. Nine settings are the server's: on a client their config entries
hold the server's values while connected (the player's own are kept for single player), so reading
`BetterContinents.cfg`'s entries through BepInEx gives the server's value too. With `Lock Configuration` on (the default) only
the server's own config and the players in its `adminlist.txt` can change them, and an admin's change in their own game reaches
everyone at once.

| Setting | Section | Decides |
|:--|:--|:--|
| `Fix Poles On Stretched Worlds` | `13 BetterContinents.BiomeUpgrade` | the pole fixes on a world Expand World Size stretches |
| `Pole Shader Swap (experimental)` | same | whether the shader looks are moved or given by region |
| `Pole Shader Regions` | same | by region on a world whose poles come from its maps |
| `Allow Pole Shader Overrides` | same | whether another mod may decide the looks (section 4) |
| `Built-in Wastes Rule` | same | where the Wastes biome is when no mod registered its own rule |
| `Hud`, `Allow Export`, `Largest Size` | `10 BetterContinents.Export` | the export HUD, whether players may export, and the biggest export |
| `Lakes On Map` | `12 BetterContinents.Lakes` | whether the map shows the world's lakes |

Not synced: what only the machine that runs the world reads, what a player's own machine draws, and the two switches the
preloader reads before any server is known (`Mod Compatibility For Valheim 1.0.30`, `Claim Pole Fixes Early`). A world's own
settings are not config: they travel with the world when a player joins, as before.

Ask `WorldApi.ServerOwnedSettings`, `SettingsLocked` and `SettingsFromServer` rather than hard-coding this table.

## 8. The older public classes

All in `BetterContinents.dll`, all still supported. Their full signatures are in section 11.

**`BetterContinents.BiomeApi`** (since 0.11.0), for a mod that adds a biome. Safe from any thread, no allocation per call. On a
world that does not use Better Continents every question answers "no, 0 m".

| Call | Answer |
|:--|:--|
| `RegisterBiome(name, colour)` | registers (or re-colours) a biome by its Expand World Data name for biome maps; overloads take a `Color32`, three bytes, or text |
| `CoversBiome(x, z)`, by name, by `Heightmap.Biome` | Better Continents puts a registered biome there |
| `EdgeDistance(x, z)`, by name, by `Heightmap.Biome` | metres to the nearest place that is not that biome; 0 outside it |
| `Registered`, `IsRegistered(name)` | what is registered |

**`BetterContinents.BakedPlacements`** (since 0.10.4), read only, for a mod that needs to know what a baked layer placed.

| Call | Answer |
|:--|:--|
| `HasLayer`, `Revision`, `Operations` | whether this machine holds a layer, its revision, and its bake and unbake operations |
| `TryGetZone(zx, zz, out records)` | the layer's records of one zone (`BakedRecord`: prefab, role, position, rotation, scale, id, source, tags) |
| `GroundHeight(x, z)`, `SurfaceHeight(x, z, fromY, out y)`, `IsFootprint(x, z)` | the ground under the layer, the baked surface under a point, and whether a point is inside a baked footprint |
| `BakeIdOf(zdo)`, `SourceOf(zdo)` | a live object's place in the layer |
| events `LayerChanged`, `LiveSeeded`, `Baked`, `Unbaked` | the layer changed, a baked piece became a live object, an operation finished |

`BetterContinents.BakedKeys` holds the names and hashes of the ZDO values that mark a baked piece.

**`BiomeUpgrade.Game.Api`** (since 0.11.0), the upgrade core that adds a biome to a world already played.

| Call | Answer |
|:--|:--|
| `RegisterHost(host)`, `RegisterRelabel(biomeName, inside, minBaseAltitude[, needsAltitude])` | a host for the core's state, and the rule that says where the new biome is |
| `IsLegacy(x, z, preGeneration)`, `Applies(x, z, preGeneration)` | whether a place keeps the old world, or takes the upgrade |
| `CoordinateScale`, `RealWorldRadius`, `Mode`, `State`, event `StateChanged` | the world's scale and radius as the core sees them, and the upgrade's state |

## 9. What other mods read by reflection today, and what replaces it

These keep working. Nothing below is removed in 0.12.x; each has a public call now.

| Read today | By | Use instead |
|:--|:--|:--|
| `BetterContinents.BetterContinents.Settings` then `EnabledForThisWorld` | Expand World Size, Expand World Data | `WorldApi.EnabledForWorld` (or `ShapesWorld`) |
| `BetterContinents.BetterContinents.SetSize(size, edge)` | Expand World Size (it tells Better Continents its size) | unchanged: still the way in; read the result with `WorldApi.WorldRadius` |
| `BetterContinents.WorldSizeHelper.SetStretch(world, biome)` | Expand World Size | unchanged; read with `WorldApi.Stretch` |
| `BetterContinents.BetterContinents.TotalRadius`, `WorldRadius`, `TotalSize` (public fields) | older mods | `WorldApi.TotalRadius`, `WorldRadius` |
| `BetterContinents.PoleShaderSwap.loadedFor`, `ByOriginal` (private fields) | The Wastes 0.2.0 | `WorldRegionShader.API.RingScale`, `GroundRegionAt` (section 5) |
| the shader's name, to recognise a game material | Graphics Overdrive, Runic | still right (copies keep the game's names); `WorldRegionShader.API.GameShader` when the original object is needed |

One thing in the GAME's assembly is Better Continents': the class `BetterContinentsClaims`, added in memory by the preloader
patcher (`Version`, `Sites`, `Stretch`, `WeatherAsksZ`, three hooks). It is the plugin's own; do not set its fields.

## 10. Licence

Better Continents is LGPL-2.1. The files the API is in (`WorldApi.cs`, `WorldRegionShaderApi.cs`, `PoleOwners.cs`,
`PoleClaims.cs`, `ForeignPoleSwaps.cs`, and `patcher/PoleClaimPatch.cs`) are Wubarrk's own and are also offered under MIT
(`LICENSE-MIT`, `SPDX-License-Identifier: MIT` in each).

## 11. Machine-readable reference

One YAML document. `thread`: `any` (pure, callable from any thread), `main` (Unity's main thread only). `since`: the Better
Continents version a member first shipped in. `stability`: `stable` (the contract of section 1), `legacy` (kept, but a newer call
replaces it), `internal` (do not use; listed so that a tool can recognise it). Types are C# types; `float x, float z` are real
world metres unless a member says otherwise.

```yaml
api: better-continents
mod: { guid: BetterContinents, name: Better Continents, assembly: BetterContinents.dll, version: 0.12.0 }
requires:
  game: Valheim 1.0.30 or later (network version 42)
  both_sides: true            # ServerSync, ModRequired, MinimumRequiredVersion 0.12.0
  minimum_version: 0.12.0
lookup:                        # the soft dependency: find the type by its full name among the loaded assemblies, once, after every plugin's Awake
  pattern: "foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if ((t = a.GetType(FULL_NAME)) != null) break;"
  absent_means: Better Continents is not installed or is older than the member's `since`; behave as without it
  bind_with: Delegate.CreateDelegate on t.GetMethod(name, argTypes) / t.GetProperty(name).GetGetMethod()
rules:
  - plain types in every signature of WorldApi and WorldRegionShader.API (string, int, float, bool, Action, Func, Shader)
  - nothing changes a world; only SetRingScale and SetRegionSource change what is drawn, and only while OverridesAllowed
  - in the main menu and on a world Better Continents has nothing to do with, answers are the game's own (10000 m, stretch 1, the game's rings, owner valheim, mode off)
  - Version rises when a member is added; nothing is removed or re-typed within a major version

constants:
  fixes: [snow-paint, weather, calm-sea, rings, world-size, shader-swap]
  owners: { better_continents: BetterContinents, game: valheim, others: "a plugin GUID, e.g. expand_world_size, expand_world_data" }
  poles: [deepnorth, ashlands]
  regions: { none: 0, deepnorth: 1, ashlands: 2 }
  game_rings:                  # real metres on an unstretched world of the game's size; a ring is every point farther than radius + wobble*sin(frequency*atan2(x, z)) from (0, centreZ)
    deepnorth: { centreZ: -4000, radius: 12000, wobble: 100, frequency: 20 }
    ashlands:  { centreZ: 4000,  radius: 12000, wobble: 100, frequency: 20 }

types:
  - name: BetterContinents.WorldApi
    kind: static class
    since: 0.12.0
    version: 1
    stability: stable
    members:
      - { name: Version, kind: const, type: int, value: 1 }
      - { name: FixSnowPaint, kind: const, type: string, value: snow-paint }
      - { name: FixWeather, kind: const, type: string, value: weather }
      - { name: FixCalmSea, kind: const, type: string, value: calm-sea }
      - { name: FixRings, kind: const, type: string, value: rings }
      - { name: FixWorldSize, kind: const, type: string, value: world-size }
      - { name: FixShaderSwap, kind: const, type: string, value: shader-swap }
      - { name: OwnerBetterContinents, kind: const, type: string, value: BetterContinents }
      - { name: OwnerGame, kind: const, type: string, value: valheim }
      - { name: PoleDeepNorth, kind: const, type: string, value: deepnorth }
      - { name: PoleAshlands, kind: const, type: string, value: ashlands }
      - { name: InWorld, kind: property, type: bool, thread: any, doc: a world is loaded on this machine }
      - { name: ShapesWorld, kind: property, type: bool, thread: any, doc: Better Continents shapes the loaded world }
      - { name: EnabledForWorld, kind: property, type: bool, thread: any, doc: the world is a Better Continents world at all }
      - { name: FromServer, kind: property, type: bool, thread: main, doc: this machine is a client of a server }
      - { name: Changed, kind: event, type: Action, thread: main, doc: any answer of this class may have changed }
      - { name: ModVersion, kind: property, type: string, thread: any }
      - { name: MinimumVersion, kind: property, type: string, thread: any, doc: the oldest version accepted on the other side (0.12.0) }
      - { name: ServerOwnedSettings, kind: property, type: "IReadOnlyList<string>", thread: any }
      - { name: SettingsLocked, kind: property, type: bool, thread: main }
      - { name: SettingsFromServer, kind: property, type: bool, thread: main }
      - { name: WorldRadius, kind: property, type: float, thread: any, unit: m }
      - { name: EdgeSize, kind: property, type: float, thread: any, unit: m }
      - { name: TotalRadius, kind: property, type: float, thread: any, unit: m }
      - { name: Stretch, kind: property, type: float, thread: any, doc: "real position / Stretch is what the game is asked; 1 when nothing stretches the world" }
      - { name: SizeSource, kind: property, type: string, thread: any, doc: Owner(world-size) }
      - { name: IsDeepNorth, kind: method, returns: bool, args: [float x, float z], thread: any }
      - { name: IsAshlands, kind: method, returns: bool, args: [float x, float z], thread: any }
      - { name: CalmSea, kind: method, returns: float, args: [float x, float z], thread: main, range: "0 full waves .. 1 calm" }
      - { name: AshlandsHeat, kind: method, returns: float, args: [float x, float z], thread: main, doc: above 0 is the hot sea }
      - { name: TryGetRing, kind: method, returns: bool, args: [string pole, out float centreZ, out float radius, out float wobble, out float frequency], thread: any,
          doc: "true when the ring IS the world's answer; false when a map or another mod decides (then ask IsDeepNorth / IsAshlands)" }
      - { name: PastRing, kind: method, returns: bool, args: [string pole, float x, float z], thread: any }
      - { name: Fixes, kind: property, type: "IReadOnlyList<string>", thread: any }
      - { name: Owner, kind: method, returns: string, args: [string fix], thread: any }
      - { name: Owns, kind: method, returns: bool, args: [string fix], thread: any, doc: Better Continents is in force; a mod with its own version of the fix stands down }
      - { name: Describe, kind: method, returns: string, args: [string fix], thread: any, doc: the log's sentence for the fix }

  - name: WorldRegionShader.API
    kind: static class
    since: 0.12.0
    version: 1
    stability: stable
    members:
      - { name: Version, kind: const, type: int, value: 1 }
      - { name: Host, kind: const, type: string, value: BetterContinents }
      - { name: RegionNone, kind: const, type: int, value: 0 }
      - { name: RegionDeepNorth, kind: const, type: int, value: 1 }
      - { name: RegionAshlands, kind: const, type: int, value: 2 }
      - { name: Mode, kind: property, type: string, thread: any, values: ["off", "scale <number>", "regions"] }
      - { name: Changed, kind: event, type: Action, thread: main, doc: copies were loaded or given back }
      - { name: CoveredShaders, kind: property, type: "IReadOnlyList<string>", thread: main }
      - { name: IsCopy, kind: method, returns: bool, args: [Shader shader], thread: main }
      - { name: GameShader, kind: method, returns: Shader, args: [Shader shader], thread: main, doc: the game's own shader for a copy; the argument itself otherwise }
      - { name: CurrentFor, kind: method, returns: Shader, args: [string gameShaderName], thread: main }
      - { name: RingScale, kind: property, type: float, thread: any, doc: 1 while off and in the mode regions }
      - { name: GroundRegionAt, kind: method, returns: int, args: [float x, float z], thread: any, doc: the look the ground's shader draws there now }
      - { name: RegionAt, kind: method, returns: int, args: [float x, float z], thread: main, doc: the look an object gets there now }
      - { name: OverridesAllowed, kind: property, type: bool, thread: main, doc: "the setting Allow Pole Shader Overrides (the server's; ships off)" }
      - { name: SetRingScale, kind: method, returns: bool, args: [string owner, float scale], thread: main, effect: draw-only,
          doc: "returns whether the request is in force now; kept while OverridesAllowed is false; scale 1 or <= 0 withdraws" }
      - { name: SetRegionSource, kind: method, returns: bool, args: [string owner, "Func<float, float, int> regionAt", int priority], thread: main, effect: draw-only,
          doc: "regionAt returns 0, 1 or 2 for a real position, called on the main thread; null withdraws; highest priority wins; a source wins over a ring scale" }

  - name: BetterContinents.BiomeApi
    kind: static class
    since: 0.11.0
    stability: stable
    members:
      - { name: WastesName, kind: const, type: string, value: wastes }
      - { name: WastesColour, kind: field, type: Color32, value: "D99940" }
      - { name: RegisterBiome, kind: method, returns: void, args: [string ewdName, Color32 colour], thread: any }
      - { name: RegisterBiome, kind: method, returns: void, args: [string ewdName, byte r, byte g, byte b], thread: any }
      - { name: RegisterBiome, kind: method, returns: bool, args: [string ewdName, string colour], thread: any, doc: "RRGGBB, #RRGGBB or r,g,b; false when the text is no colour" }
      - { name: IsRegistered, kind: method, returns: bool, args: [string ewdName], thread: any }
      - { name: Registered, kind: property, type: "IReadOnlyList<(string Name, Color32 Colour)>", thread: any }
      - { name: CoversBiome, kind: method, returns: bool, args: [float x, float z], thread: any }
      - { name: CoversBiome, kind: method, returns: bool, args: [string ewdName, float x, float z], thread: any }
      - { name: CoversBiome, kind: method, returns: bool, args: ["Heightmap.Biome biome", float x, float z], thread: any }
      - { name: EdgeDistance, kind: method, returns: float, args: [float x, float z], thread: any, unit: m }
      - { name: EdgeDistance, kind: method, returns: float, args: [string ewdName, float x, float z], thread: any, unit: m }
      - { name: EdgeDistance, kind: method, returns: float, args: ["Heightmap.Biome biome", float x, float z], thread: any, unit: m }

  - name: BetterContinents.BakedPlacements
    kind: static class
    since: 0.10.4
    stability: stable
    members:
      - { name: HasLayer, kind: property, type: bool, thread: main }
      - { name: Revision, kind: property, type: int, thread: main }
      - { name: Operations, kind: property, type: "IReadOnlyList<BakeInfo>", thread: main }
      - { name: TryGetZone, kind: method, returns: bool, args: [int zx, int zz, "out IReadOnlyList<BakedRecord> records"], thread: main }
      - { name: GroundHeight, kind: method, returns: float, args: [float x, float z], thread: main }
      - { name: SurfaceHeight, kind: method, returns: bool, args: [float x, float z, float fromY, out float y], thread: main }
      - { name: IsFootprint, kind: method, returns: bool, args: [float x, float z], thread: main }
      - { name: BakeIdOf, kind: method, returns: uint, args: [ZDO zdo], thread: main }
      - { name: SourceOf, kind: method, returns: int, args: [ZDO zdo], thread: main }
      - { name: LayerChanged, kind: event, type: Action, thread: main }
      - { name: LiveSeeded, kind: event, type: "Action<ZDO, GameObject, int, uint>", thread: main }
      - { name: Baked, kind: event, type: "Action<BakeInfo>", thread: main }
      - { name: Unbaked, kind: event, type: "Action<BakeInfo>", thread: main }
    related: [BetterContinents.BakedRecord, BetterContinents.BakeInfo, BetterContinents.BakedKeys]

  - name: BiomeUpgrade.Game.Api
    kind: static class
    since: 0.11.0
    stability: stable
    members:
      - { name: RegisterHost, kind: method, returns: void, args: [IUpgradeHost host], thread: main }
      - { name: RegisterRelabel, kind: method, returns: void, args: [string ewdBiomeName, RelabelInside inside, "float minBaseAltitude = -infinity"], thread: main }
      - { name: RegisterRelabel, kind: method, returns: void, args: [string ewdBiomeName, RelabelInside inside, float minBaseAltitude, bool needsAltitude], thread: main }
      - { name: IsLegacy, kind: method, returns: bool, args: [float x, float z, bool preGeneration], thread: any }
      - { name: Applies, kind: method, returns: bool, args: [float x, float z, bool preGeneration], thread: any }
      - { name: CoordinateScale, kind: property, type: float, thread: any }
      - { name: RealWorldRadius, kind: property, type: float, thread: any }
      - { name: Mode, kind: property, type: WorldMode, thread: any }
      - { name: State, kind: property, type: UpgradeState, thread: any }
      - { name: StateChanged, kind: event, type: "Action<UpgradeState>", thread: main }

legacy:                        # read by reflection by other mods today; kept, with the call that replaces each
  - { member: "BetterContinents.BetterContinents.Settings -> EnabledForThisWorld", read_by: [expand_world_size, expand_world_data], use: WorldApi.EnabledForWorld }
  - { member: "BetterContinents.BetterContinents.SetSize(float size, float edge)", called_by: [expand_world_size], use: unchanged }
  - { member: "BetterContinents.WorldSizeHelper.SetStretch(float worldStretch, float biomeStretch)", called_by: [expand_world_size], use: unchanged }
  - { member: "BetterContinents.BetterContinents.TotalRadius / WorldRadius / TotalSize", kind: public static fields, use: "WorldApi.TotalRadius / WorldRadius" }
  - { member: "BetterContinents.PoleShaderSwap.loadedFor / ByOriginal", kind: private static fields, read_by: [com.monkeymagicman.thewastes], use: "WorldRegionShader.API.RingScale / GroundRegionAt" }
internal:
  - { member: "BetterContinentsClaims (in assembly_valheim, added in memory by BetterContinents.Compat)", doc: "the plugin's own hook for the snow paint's and the weather's ring questions; do not set its fields" }

settings:
  file: BepInEx/config/BetterContinents.cfg
  server_owned:                # ServerSync: a client's entries hold the server's values while connected
    - { name: Fix Poles On Stretched Worlds, section: 13 BetterContinents.BiomeUpgrade, type: bool, default: true }
    - { name: Pole Shader Swap (experimental), section: 13 BetterContinents.BiomeUpgrade, type: bool, default: false }
    - { name: Pole Shader Regions, section: 13 BetterContinents.BiomeUpgrade, type: bool, default: true }
    - { name: Allow Pole Shader Overrides, section: 13 BetterContinents.BiomeUpgrade, type: bool, default: false }
    - { name: Built-in Wastes Rule, section: 13 BetterContinents.BiomeUpgrade, type: bool, default: true }
    - { name: Hud, section: 10 BetterContinents.Export, type: bool }
    - { name: Allow Export, section: 10 BetterContinents.Export, type: bool }
    - { name: Largest Size, section: 10 BetterContinents.Export, type: int, values: [4096, 8192, 16384] }
    - { name: Lakes On Map, section: 12 BetterContinents.Lakes, type: bool }
  lock: { name: Lock Configuration, section: 07 BetterContinents.Misc, type: bool, default: true }
  read_before_any_server: [Mod Compatibility For Valheim 1.0.30, Claim Pole Fixes Early]

network:
  server_sync: { name: BetterContinents, mod_required: true, minimum_version: 0.12.0, rpc: "BetterContinents ConfigSync" }
  own_messages: [BetterContinentsLiveConfig]

stand_down:                    # for a mod that carries its own version of a fix: do not apply yours while the call is true
  - { yours: "the IsDeepnorth call in TerrainComp.PaintCleared", while: 'WorldApi.Owns("snow-paint")' }
  - { yours: "the IsAshlands / IsDeepnorth calls in EnvMan.GetBiome and EnvMan.UpdateEnvironment", while: 'WorldApi.Owns("weather")' }
  - { yours: "a prefix that divides WorldGenerator.DeepNorthWaveFade's arguments", while: 'WorldApi.Owns("calm-sea")' }
  - { yours: "ring numbers in IsAshlands, IsDeepnorth, GetAshlandsOceanGradient, GetAshlandsHeight, CreateAshlandsGap, CreateDeepNorthGap", while: 'WorldApi.Owns("rings")' }
  - { yours: "assigning material.shader for Custom/Vegetation, StaticRock, Piece, Heightmap", while: 'WorldApi.Owns("shader-swap") or WorldRegionShader.API.Mode != "off"' }
```
