# WorldRegionShader.API: a shared shader API for Valheim mods (proposal)

For Jere (Expand World Size, Expand World Data), from Wubarrk. Draft 2, 2026-12-06 (the states in section 3 are those of Better Continents 0.11.2, released that day).

**Status, 2026-12-07 (Better Continents 0.12.0): the ASK side exists.** `WorldRegionShader.API` version 1 is in
`BetterContinents.dll`: `Version`, `Host`, `Mode`, `Changed`, `CoveredShaders`, `IsCopy`, `GameShader`, `CurrentFor`, and for the
look of a place `RingScale`, `RegionAt` and `GroundRegionAt` (the last one is new: what the GROUND's shader draws, which in the
mode "regions" is no ring at all). The contract as released is in `docs/API.md`. **The SAY side (`SetRingScale`,
`SetRegionSource`) is in 0.12.0 too, behind a switch:** `Allow Pole Shader Overrides`, off by default and the server's on a
server (owner, 2026-12-07: "Override toggle in config", "Server synced admin locked"). Since Expand World Size 1.47 and Expand
World Data 1.86 took copies of the fixes, the rule is that Better Continents decides a world's looks from the world's own rules
unless the server lets another mod decide. Both calls return whether the request is in force (the draft had `void`). Layer 3
(`ApplyRegion`, `MaterialFor`) is not in 0.12.0. The rest of this page is the proposal as written on 2026-12-06 (draft 2).

**The proposal (draft 2): none of the say side exists.** What exists is the machinery it would stand on, inside Better
Continents (section 3). The names and signatures here are a first draft to argue about, not a commitment.

## 1. Summary

Valheim's shaders decide the Deep North's snow look and the Ashlands' look by two circles that are numbers compiled into them
(the package of 2026-12-04, "The pole shader fix for stretched worlds", has the details). Better Continents can now move those
circles, or take them out and give the looks object by object. Today it does that for itself only, and other mods can only watch
from outside: by shader name, or by reflection into private fields.

This proposes one small public API, `WorldRegionShader.API`, so that:

- **one** mod owns the question "which shader does this material draw with", and nobody fights over `material.shader`;
- any mod can **ask** what is going on (is this shader a copy, which game shader is it, did the copies just change);
- any mod that defines the world (Expand World Size by its stretch, Expand World Data by its biomes, Better Continents by its
  maps) can **say** which region of the world gets the Deep North's look and which the Ashlands'.

The name says what it does and not who hosts it: the world is divided into regions, and each region has a shader look.

## 2. The problem it solves

Three ways mods collide over shaders today, all seen in practice:

| Collision | Example |
|:--|:--|
| By name | Better Continents 0.11.0 named its copies `Custom/Piece (pole x2)`. Every mod that recognises a game material by its shader's name stopped seeing it: ray-traced leaves drew as solid cards in Graphics Overdrive, and Runic's stations kept the vanilla look. 0.11.1 gave the copies the game's exact names, so now a name cannot tell a copy from the original. |
| By reflection | Another mod reads two private fields of the swap (`loadedFor`, `ByOriginal`) to learn what is loaded. Those fields can no longer be renamed or re-typed. |
| By fighting | Two mods that both assign `material.shader` undo each other, and each believes it succeeded. |

Behind them is one fact: the rings are float literals in compiled code. They are not properties or globals, so
`Material.SetFloat` and `Shader.SetGlobal*` cannot move them. Whoever wants a different look has to swap the shader, and only one
swap can win.

## 3. What exists today

All of this is inside Better Continents, as internal classes. Nothing of Iron Gate's is shipped: every copy is made on the
player's own machine from their own game files.

| Piece | Since | State |
|:--|:--|:--|
| Patcher, one-time cache, swap, restore (`PoleShaderPatcher`, `PoleShaderBundle`, `PoleShaderCache`, `PoleShaderSwap`) | 0.11.0, fixed in 0.11.1 (released) | Offline tests on the real Windows bundles; seen in a game on Direct3D 12 on one stretched world |
| Ring scale for a plain world that Expand World Size stretches | 0.11.0 | As above |
| Ring scale for a world Better Continents lays out to its own World Size | 0.11.2 | Offline tests only |
| Rings **everywhere** or **nowhere** (`PoleRings`): radius `-9999` passes at every point, `99999` at none; both keep the literal's width | 0.11.2 | Unit tests 52 pass of 52; the real 1.0.32 bundles patched for all three looks with the same counts as a plain scale. Seen in a game through the looks by region (next row) |
| Looks **by region** (`PoleShaderRegions`): three copies of each shader (Deep North everywhere, Ashlands everywhere, neither); each object gets the copy of the place it stands in, with a soft edge that wanders off the painted border; the ground keeps the copy without rings | 0.11.2 | Offline tests of the selection logic; seen in a game on Direct3D 11 on a 24,000 m painted world (10 of 10 places right, no squares at 4 borders, everything restored), and in a shorter run each on Direct3D 12 and Vulkan (3 of 3 places, one border, everything restored). Not seen with Expand World Data installed, or with two players |

"By region" is the part that makes an API worth having. The place is asked of `WorldGenerator.IsDeepnorth` and `IsAshlands`, so
the looks follow whatever those answer: a ring, a stretched ring, a painted map, or a biome rule.

Four shaders are covered: `Custom/Vegetation`, `Custom/StaticRock`, `Custom/Piece`, `Custom/Heightmap`. `Custom/Water` can be
patched too, but is left out by default (section 8).

## 4. Goals and non-goals

**Goals**

- A mod can use the API without referencing our DLL (reflection, plain types), and behaves exactly as before when it is absent.
- Every failure leaves the game's own shaders in place and says why once in the log.
- A mod never needs to know how the copies are made.

**Not goals, for version 1**

- New shader code. Only numbers of the same width can be patched, so a copy cannot sample a texture or fade an edge.
- Looks other than the two the game has (Deep North, Ashlands). Section 9 says why arbitrary variants are held back.
- Server control. The copies are made and used on each player's machine; a dedicated server makes none.

## 5. Design rules

1. **One owner.** Only the API's host assigns shaders of the covered game shaders. Other mods ask or register; they do not assign.
2. **Plain types only** in every signature: `string`, `int`, `float`, `bool`, `Shader`, `Material`, `GameObject`,
   `Action`, `Func<...>`. No enum or class of ours, so every member can be bound by reflection.
3. **Safe when absent or off.** With no host installed the caller's reflection finds nothing. With the host installed but idle,
   every query answers as if nothing were swapped (`IsCopy` false, `GameShader(s)` returns `s`).
4. **Main thread** for everything that touches a Unity object. The two pure queries (`Version`, `Mode`) may be read anywhere.
5. **Names stay the game's.** A copy keeps the game's shader name. Identity is asked of the API, never read from a name.

## 6. The API

One public static class: `API`, in the namespace `WorldRegionShader`.

**The full name is the contract, not the assembly.** A caller looks for the type `WorldRegionShader.API` in whatever loaded
assembly holds it (the snippet below). So the API can ship first inside `BetterContinents.dll` and move to a plugin of its own
later, and no caller changes. Better Continents already carries its biome upgrade core this way, under that core's own
namespace. Only one host may be loaded: a second one finds the type already present and stays inert.

```csharp
namespace WorldRegionShader;

public static class API
{
  // ---- always available ---------------------------------------------------------------------------------
  public const int Version = 1;

  /// "off", "scale 2.4", or "regions": what the host is doing now.
  /// "scale": the game's two rings, moved and resized. "regions": no rings; each place has a region.
  public static string Mode { get; }

  /// Raised on the main thread after copies were loaded or given back. A mod that caches materials or shaders re-reads them.
  public static event Action Changed;

  // ---- layer 1: identity (ask) --------------------------------------------------------------------------
  /// The game shader names the host covers on this machine now (empty while off).
  public static IReadOnlyList<string> CoveredShaders { get; }

  /// Whether this shader object is one of the host's copies.
  public static bool IsCopy(Shader shader);

  /// The game's own shader for a copy; the shader itself for anything else. Null stays null.
  public static Shader GameShader(Shader shader);

  /// The copy that the game's materials draw with now for this game shader name, or the game's own while off.
  public static Shader CurrentFor(string gameShaderName);

  // ---- layer 2: the world's regions (say) ---------------------------------------------------------------
  /// A region is where one look applies: the Deep North's (snow), the Ashlands', or neither.
  public const int RegionNone = 0, RegionDeepNorth = 1, RegionAshlands = 2;

  /// A world whose rings are the game's times `scale` (Expand World Size's stretch). 1 withdraws it.
  /// `owner` is the caller's plugin GUID; it names the caller in the log and keys the registration.
  public static void SetRingScale(string owner, float scale);

  /// A world whose regions are decided point by point. `regionAt(x, z)` returns one of the Region constants for a
  /// real position in metres. Null withdraws it. The highest `priority` wins; a region source always wins over a
  /// ring scale.
  public static void SetRegionSource(string owner, Func<float, float, int> regionAt, int priority);

  /// The region of a place now, by whoever currently decides.
  public static int RegionAt(float x, float z);

  // ---- layer 3: objects a mod makes or draws itself (ask for the same treatment) ----------------------------
  /// Gives every renderer under `root` a region's look, as the host does for the game's own objects.
  /// RegionNone gives its own materials back.
  public static void ApplyRegion(GameObject root, int region);

  /// The material to draw with in this region, for a mod that draws by itself (Graphics.DrawMesh, instancing).
  /// Returns `material` itself when there is nothing to change.
  public static Material MaterialFor(Material material, int region);
}
```

### Calling it without a reference

```csharp
Type api = null;
foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
  if ((api = assembly.GetType("WorldRegionShader.API")) != null) break;   // whichever plugin hosts it
if (api == null) return;                                                  // no host installed: nothing to do
var set = api.GetMethod("SetRingScale", new[] { typeof(string), typeof(float) });
set?.Invoke(null, new object[] { "expand_world_size", stretch });
```

Look the type up once, after every plugin's `Awake` (in `Start`, or on the first world load), and keep it. A member that is
missing means an older host: the caller skips it. `Version` rises only when a member is added; nothing is
removed or re-typed within a major version.

### Who decides, when several mods speak

| Registered | Result |
|:--|:--|
| Nothing | Off. The game's own shaders. |
| One or more ring scales | The rings are scaled by the scale of the last caller; two callers with different scales are logged once. |
| One or more region sources | By region, asked of the source with the highest priority. Ring scales are ignored and said so once. |

Better Continents would register itself through the same two calls: a ring scale for a world it lays out without maps, a region
source (priority 0) for a world whose biome, cold or heat map decides the poles.

## 7. What it would change for each mod

| Mod | Today | With the API |
|:--|:--|:--|
| Expand World Size | Better Continents reads its `Configuration.WorldStretch` by reflection to learn the stretch | It calls `SetRingScale` when the stretch is set or synced, and owns that number |
| Expand World Data | No say in the looks. A custom biome that ought to be snowed on is not | It registers a region source built from its biome data. A yaml field per biome is one way (for example `look: deepnorth`); that design is yours |
| Better Continents | Does all of it privately | Hosts the API at first, and is one caller among others; its own baked pieces use `MaterialFor` |
| Mods that recognise game materials (ray tracing, model swaps) | Match the shader's name, which also matches every copy | `GameShader(material.shader)` and the `Changed` event |
| A mod that adds its own props or pieces | Its objects are found only if they are network objects of `ZNetScene` | `ApplyRegion` for anything else it spawns |

## 8. Limits to design around

- **Numbers only.** A copy is the game's program with other numbers, so a shader cannot fade an edge. The host softens the
  edge by choice of copy instead: the region is blurred round each object and compared with a smooth noise, so the look's
  edge wanders about 40 m to either side of the painted border.
- **Not the ground.** A zone of ground is 64 m square with one material. Giving it a look by the zone drew squares along
  every border in the game, so the ground always draws with the copy without rings.
- **Three regions, not a mask.** A place is Deep North, Ashlands or neither, and an object has that one look.
- **Where it appeared.** An object keeps the look of the region it was made in; one that moves is not looked at again.
- **Found by polling.** The host walks `ZNetScene`'s instances twice a second and adds no patch to the game for it, so a new
  object can show the plain look for up to half a second.
- **Water** is left alone by default: a world with its own sea rules
  draws its own sea, and the patched `Custom/Water` drew a red sea in the lab where Expand World Size's colour fix had none.
- **Per player.** Each player's machine makes the copies once, in the background (three sets for regions). Offline on .NET 8
  one set from the 756 MB bundle took under two seconds and about 550 MB of memory; under the game's own Mono runtime it is
  slower, and that has not been measured for 0.11.2. Each player turns it on themselves.
- **Vulkan** keeps the ring's 100 m wobble unscaled outside the water shader, because that constant is shared within a module.
  It does not matter by region, where the rings are gone.
- **A game update** that changes the bundles makes new copies; one that changes the ring code makes the patcher's guards refuse,
  and the game's own shaders stay until the patcher is updated.

## 9. Held back: arbitrary variants

A natural next step is `RegisterVariant(name, shader, patches)`: any mod names a set of number patches and gets its own look.
It is not in version 1 for two reasons.

- **Combinations.** A copy is a whole shader. Two mods with three looks each need up to nine copies of every shader to honour
  both. The count has to be capped, or the axes fixed in advance.
- **No second customer yet.** The only literals anyone has asked to change are the two rings.

If you have a use for it, that changes the second point and is worth saying.

## 10. Questions for you

1. **Where should it live?** The name `WorldRegionShader.API` leaves that open on purpose (section 6). Our plan is to ship it
   inside Better Continents first, which already holds the patcher and AssetsTools.NET, and to move it to a small plugin of its
   own (`WorldRegionShader.dll`) if anyone wants it without Better Continents. Would you want that from the start?
2. **Would Expand World Size call `SetRingScale` itself?** It removes our reflection into your configuration and makes the
   stretch yours to announce, including when it is synced from a server.
3. **Would Expand World Data want a region per biome?** If yes, is a point-by-point delegate the right shape for you, or would
   you rather hand over a biome-to-region table and let the host ask `WorldGenerator.GetBiome`?
4. **Threads.** `regionAt` would be called on the main thread only. Is that acceptable for your biome lookups?
5. **Anything you already do** to materials or shaders that a host swapping `material.shader` would disturb, beyond the water
   colour fix?

## 11. Proposed order of work

1. **Identity only** (`Version`, `Mode`, `Changed`, `CoveredShaders`, `IsCopy`, `GameShader`, `CurrentFor`). Small, and it
   replaces every name match and reflection at once.
2. **See the looks by region in a game** on Direct3D 11, Direct3D 12 and Vulkan. Done for Better Continents 0.11.2 on one machine (section 3); layers 2 and 3 are still a design.
3. **Layer 2** (`SetRingScale`, `SetRegionSource`, `RegionAt`), with Better Continents as its first caller.
4. **Layer 3** (`ApplyRegion`, `MaterialFor`).

## 12. Licence

Better Continents is LGPL-2.1. The files this would be built from are Wubarrk's own and are also offered under MIT
(`LICENSE-MIT`, `SPDX-License-Identifier: MIT` in each), so you can take any of it into your own mods. AssetsTools.NET, which
reads and writes the bundles, is MIT.
