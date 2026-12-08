// Modified by Wubarrk on 2026-10-04 for the unifying refactor (0.10.0), and on 2026-10-06 for 16k worlds (0.10.3), and on 2026-12-07 for the rings that are Better Continents' own on every world it shapes (0.12.0).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
namespace BetterContinents;

// The game's own edge of the world, moved to the world's "World Size" and "Edge Size" (or out of reach, with the edge
// drop-off disabled). Vanilla writes its 10000 m world and 500 m edge into the code as constants: the ship's push back,
// the kill zone, the water's edge, the wind and the terrain formulas. The transpilers here replace them. Patcher's
// PatchWorldSize switches three groups: the edge checks, the Ashlands' limit (and with it the size Expand World Data is
// told), and on a world made since 0.10 the layout: everything else the game places by its distance from the centre
// (the alt-biome grid, the locations, its own biome bands, the Ashlands and the Deep North, its lakes and rivers), and
// the minimap.
//
// Each group remembers the size it was patched for (WorldGeometry), and its transpilers read that size. Harmony runs all
// of a method's transpilers again whenever any patch of that method changes, ours or another mod's (Expand World Size
// patches GetBaseHeight too), so every run must find the size of its own group. A group is patched again when its size
// changes, so the edge always follows the world being loaded, the way it does for the first world loaded.
//
// Expand World Size looks this class up by name for SetStretch(worldStretch, biomeStretch) (from 0.10; 0.7.30 to 0.9
// had none).
public class WorldSizeHelper
{
  // ---- the groups ---------------------------------------------------------------------------------------------------

  // A game method and this class's patches on it.
  // first (0.12.0): the patches run before every other mod's on that method (Priority.First, and before Expand World Size and Expand World Data by name), so a transpiler
  // finds the game's own instructions whichever mod patched the method first: Harmony sorts a method's patches again every time one of them changes.
  internal sealed class Part(Func<MethodBase> target, string? prefix = null, string? postfix = null, string? transpiler = null, bool first = false)
  {
    private HarmonyMethod? Method(string? name) =>
      name == null ? null
      : first ? new HarmonyMethod(AccessTools.Method(typeof(WorldSizeHelper), name), Priority.First, before: [EWS.GUID, EWD.GUID])
      : new HarmonyMethod(AccessTools.Method(typeof(WorldSizeHelper), name));

    internal MethodBase? Target() { try { return target(); } catch (Exception) { return null; } }
    internal MethodInfo? Transpiler() => transpiler == null ? null : AccessTools.Method(typeof(WorldSizeHelper), transpiler);
    // The transpiler as it is handed to Harmony, with its priority and the mods it runs before (the offline tests sort it among other mods' with Harmony's own sorter).
    internal HarmonyMethod? TranspilerMethod() => Method(transpiler);

    // What Harmony.Patch does, through the processor: the call that is the same in BepInEx's HarmonyX and in the
    // Lib.Harmony the offline tests (tools/size-tests) run it on.
    public void Patch(Harmony harmony)
    {
      var processor = harmony.CreateProcessor(target());
      if (Method(prefix) is { } before) processor.AddPrefix(before);
      if (Method(postfix) is { } after) processor.AddPostfix(after);
      if (Method(transpiler) is { } rewrite) processor.AddTranspiler(rewrite);
      processor.Patch();
    }

    public void Unpatch(Harmony harmony)
    {
      foreach (var name in new[] { prefix, postfix, transpiler })
        if (name != null)
          harmony.Unpatch(target(), AccessTools.Method(typeof(WorldSizeHelper), name));
    }

    // For the log: the game's method.
    public override string ToString()
    {
      try
      {
        return target() is { } method ? $"{method.DeclaringType?.Name}.{method.Name}" : "(a method not in this game)";
      }
      catch (Exception e)
      {
        return $"(a method not found: {e.Message})";
      }
    }
  }

  // Patches that are on for any size but vanilla's, and read the size they were patched for.
  internal sealed class Group
  {
    private readonly Part[] parts;
    // The size the group is patched for; vanilla's while it is off.
    public WorldGeometry Size { get; private set; } = WorldGeometry.Vanilla;
    public bool Patched { get; private set; }
    // What else the patches were made for besides the size (the ring fixes of 0.11.0: their ratio); null for a group that has nothing else.
    public object? Mode { get; private set; }

    internal Group(params Part[] parts) => this.parts = parts;
    internal IReadOnlyList<Part> Parts => parts;

    // Off for vanilla's size, on for any other, and patched again when the size changes. False when nothing changed.
    // A part that cannot be patched (another mod changed the method first) is logged, and the others are still patched.
    public bool Update(Harmony harmony, WorldGeometry size, object? mode = null)
    {
      if (!Changes(size, mode))
        return false;
      var unpatch = Patched;
      Size = size;
      Mode = mode;
      Patched = !size.IsVanilla;
      if (unpatch)
        foreach (var part in parts)
          Try(part, "unpatch", () => part.Unpatch(harmony));
      if (Patched)
        foreach (var part in parts)
          Try(part, "patch", () => part.Patch(harmony));
      return true;
    }

    internal static void Try(Part part, string what, Action action)
    {
      try
      {
        action();
      }
      catch (Exception e)
      {
        BetterContinents.LogError($"World size: could not {what} {part}: {e.Message}");
      }
    }

    // Whether Update would switch the group: on or off, or the size it is patched for.
    internal bool Changes(WorldGeometry size, object? mode = null) => size.IsVanilla ? Patched : !Patched || !size.SameAs(Size) || !Equals(mode, Mode);

    // For the offline tests: the group as patched for this size, without Harmony. 0.12.0: the rings' numbers follow the layout's size here too (the tests patch the ring
    // functions with a group of their own after Layout.Assume, and those transpilers read RingNumbers now, not the layout's size).
    internal void Assume(WorldGeometry size)
    {
      Size = size;
      Patched = !size.IsVanilla;
      if (ReferenceEquals(this, Layout))
        RingNumbers.Set(size.WorldRadius / 10000.0);
    }
  }

  // The ship's push back, the kill zone, the water's edge and the wind, and the base and biome heights' edge.
  internal static readonly Group EdgeChecks = new(
    new Part(() => AccessTools.Method(typeof(Ship), nameof(Ship.ApplyEdgeForce)), transpiler: nameof(ApplyEdgeForceTranspiler)),
    new Part(() => AccessTools.Method(typeof(Player), nameof(Player.EdgeOfWorldKill)),
      prefix: nameof(EdgeOfWorldKillPrefix), transpiler: nameof(EdgeOfWorldKillTranspiler)),
    new Part(() => AccessTools.Method(typeof(WaterVolume), nameof(WaterVolume.SetupMaterial)), prefix: nameof(SetupMaterialPrefix)),
    new Part(() => AccessTools.Method(typeof(EnvMan), nameof(EnvMan.Awake)), postfix: nameof(ScaleGlobalWaterSurfacePostFix)),
    new Part(() => AccessTools.Method(typeof(EnvMan), nameof(EnvMan.UpdateWind)), transpiler: nameof(UpdateWindTranspiler)),
    new Part(() => AccessTools.Method(typeof(WaterVolume), nameof(WaterVolume.GetWaterSurface)), transpiler: nameof(ReplaceTotalSize)),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetBiomeHeight)), transpiler: nameof(ReplaceTotalSize)),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetBaseHeight)), transpiler: nameof(GetBaseHeightTranspiler)));

  // The Ashlands' limit.
  internal static readonly Group WorldSize = new(
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetAshlandsHeight)), transpiler: nameof(GetAshlandsHeightTranspiler), first: true));

  public static void PatchEdgeChecks(Harmony harmony, float worldSize, float edgeSize)
  {
    if (!EdgeChecks.Update(harmony, new WorldGeometry(worldSize, edgeSize)))
      return;
    // Water already in the scene was set up with the edge as it was: move its edge too.
    RefreshSetupMaterial();
    if (EnvMan.instance)
      ScaleGlobalWaterSurface(EnvMan.instance);
  }

  // ringFixes (0.11.0: a world of version 13): the Ashlands' terrain follows the layout, by `layoutRatio` (the layout's World Size over 10000, 1 when the world is not laid out).
  public static void PatchWorldSize(Harmony harmony, float worldSize, float edgeSize, bool ringFixes = false, double layoutRatio = 1.0)
  {
    ashlandsRingFixes = ringFixes;
    ashlandsRatio = layoutRatio;
    // The mode is part of what the patch was made for: a world that gets the fixes after one that does not (or the reverse) is patched again.
    object? mode = ringFixes ? (object)layoutRatio : null;
    if (WorldSize.Update(harmony, new WorldGeometry(worldSize, edgeSize), mode) && WorldSize.Patched)
      EWD.RefreshSize(WorldSize.Size.WorldRadius, WorldSize.Size.TotalRadius, 1f, 1f);
  }

  // The layout (BetterContinents.LayoutGeometry): on for a world made since 0.10 whose own size is not vanilla's, while
  // Expand World Size, which lays out the world itself, is not installed. The game places all of this by the distance
  // from the centre of its 10000 m world; here those distances follow the world's World Size (and its alt-biome grid
  // and minimap its whole size), so a world of any size has vanilla's layout at its own scale. The terrain's detail
  // (each biome's hills, rocks and noise) keeps its size.
  internal static readonly Group Layout = new(
    // The alt-biome grid (AltBiomeWorldData: 2048 points of 12 m to 10500 m) covers the world. The game also places
    // its locations at the grid's points, so they reach the whole world too.
    new Part(() => AccessTools.Method(typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.MapSpaceToWorldSpace), [typeof(float)]),
      transpiler: nameof(GridToWorldTranspiler)),
    new Part(() => AccessTools.Method(typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.WorldSpaceToMapSpace), [typeof(float)]),
      transpiler: nameof(WorldToGridTranspiler)),
    new Part(() => AccessTools.Method(typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.GenerateBiomePoints)),
      transpiler: nameof(GenerateBiomePointsTranspiler)),
    // The locations: within World Size of the centre (10000 m), and each one's distance from the centre at the world's
    // scale.
    new Part(() => AccessTools.Method(typeof(ZoneSystem), nameof(ZoneSystem.GetRandomZone)), transpiler: nameof(GetRandomZoneTranspiler)),
    new Part(() => AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(ZoneSystem), nameof(ZoneSystem.GenerateLocationsTimeSliced),
      [typeof(ZoneSystem.ZoneLocation), typeof(System.Diagnostics.Stopwatch), typeof(ZPackage)])), transpiler: nameof(GenerateLocationsTranspiler)),
    // The game's own biomes, where no biome map decides: its bands (the Swamp's limit included). Its Ashlands ring in the south and its Deep North ring in the north, with
    // their gaps, are the Rings below since 0.12.0 (they are claimed on every world Better Continents shapes, laid out or not).
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetBiome), [typeof(float), typeof(float), typeof(float), typeof(bool)]),
      transpiler: nameof(GetBiomeTranspiler)),
    // The lakes the rivers run between, and the streams' sources: searched for within World Size.
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.FindLakes)), transpiler: nameof(FindLakesTranspiler)),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.FindStreamStartPoint)),
      transpiler: nameof(FindStreamStartPointTranspiler)),
    // The game merges the lake points that search found by looking at every remaining point for each one it merges: minutes, on the
    // server and on every client that joins, for the lake points of a world of 32000 m (up to 200,000: LakeMerge finds the same lakes).
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.MergePoints)), prefix: nameof(MergePointsPrefix)));

  // Expand World Data, with its "Location data" on, gives the locations its own distances at the world's size (its location data is
  // in fractions of the world's radius, which Better Continents tells it: PatchWorldSize), so they are not scaled again.
  // 0.11.2: with its "Location data" OFF (its default) it leaves every location's window as the game or a mod registered it, in metres of a 10000 m world, and up to 0.11.1
  // nobody scaled them: on a world of 24000 m every boss and every location of a far biome (The Wastes' 7700 to 10000 m) was looked for inside 10000 m. Better Continents
  // scales them then, as it does without Expand World Data.
  internal static bool ScalesLocationDistances = true;

  /// <summary>Whether Better Continents scales the locations' distance windows itself (pure): always without Expand World Data; with it, only when its "Location data" is known
  /// to be off. A switch that cannot be read (null) is taken for on, as up to 0.11.1: a window scaled twice would be worse than one not scaled.</summary>
  internal static bool ShouldScaleLocationDistances(bool ewdInstalled, bool? ewdLocationData) => !ewdInstalled || ewdLocationData == false;

  // claimRings (0.12.0): the world is one Better Continents shapes, so its rings are Better Continents' even when its layout is the game's own (PatchRings).
  internal static void PatchLayout(Harmony harmony, WorldGeometry size, bool claimRings = false)
  {
    PatchRings(harmony, claimRings || !size.IsVanilla, size.WorldRadius / 10000.0);
    var ewdLocationData = EWD.Installed ? EWD.LocationDataOn() : false;
    ScalesLocationDistances = ShouldScaleLocationDistances(EWD.Installed, ewdLocationData);
    var was = Layout.Patched;
    // Who scales the windows is part of what the patches were made for (the locations' transpiler writes it in): a change of it patches again.
    if (Layout.Update(harmony, size, ScalesLocationDistances))
    {
      if (Layout.Patched)
      {
        string windows = !EWD.Installed ? $" and their distances from the centre are x{LayoutRatio:0.###}"
          : ScalesLocationDistances ? $" and their distances from the centre are x{LayoutRatio:0.###} (Expand World Data's 'Location data' is off, so it leaves them to Better Continents)"
          : ewdLocationData == true ? " (their distances from the centre are Expand World Data's: its 'Location data' is on)"
          : " (their distances from the centre are left to Expand World Data)";
        BetterContinents.Log($"The world is laid out to its size ({size}): the alt-biome grid is {LayoutGrid.Size} points of {LayoutGrid.Pixel} m, "
          + $"the locations are placed within {size.WorldRadius} m{windows}, "
          + $"and the game's own biome bands, Ashlands, Deep North, lakes and rivers are x{LayoutRatio:0.###}.");
        if (EWD.Installed && ewdLocationData == null)
          BetterContinents.LogWarning("Expand World Data is installed, but its 'Location data' switch could not be read: the locations' distance windows are left to it, as before 0.11.2. If that switch is off, they are NOT scaled to this world's size (bosses and far locations are then looked for inside 10000 m).");
      }
      else if (was)
        BetterContinents.Log("The world is laid out as vanilla's.");
    }
    ScaleMinimap(Minimap.instance);
  }

  // ---- Expand World Size --------------------------------------------------------------------------------------------

  // Expand World Size calls this by reflection (its compatibility/BetterContinents.cs), straight after SetSize, with its
  // World Stretch and Biome Stretch. Its World Stretch divides the positions the game asks about before Better
  // Continents reads its maps there, so any stretch but 1 magnifies the maps (only their centre shows); its Biome
  // Stretch changes only the game's own biome noise. Nothing here changes how a world is made: the log says it once
  // (BetterContinents.NoteExpandWorldSizeStretch).
  public static void SetStretch(float worldStretch, float biomeStretch)
  {
    ExpandWorldSizeStretch = worldStretch;
    BetterContinents.NoteExpandWorldSizeStretch();
  }

  internal static float ExpandWorldSizeStretch = 1f;

  // ---- the edge checks ----------------------------------------------------------------------------------------------

  private static IEnumerable<CodeInstruction> ApplyEdgeForceTranspiler(IEnumerable<CodeInstruction> instructions) => ModifyEdgeCheck(instructions);
  private static IEnumerable<CodeInstruction> EdgeOfWorldKillTranspiler(IEnumerable<CodeInstruction> instructions) => ModifyEdgeCheck(instructions);
  // Safer to simply skip when in dungeons.
  private static bool EdgeOfWorldKillPrefix(Player __instance) => __instance.transform.position.y < 4000f;

  private static IEnumerable<CodeInstruction> ModifyEdgeCheck(IEnumerable<CodeInstruction> instructions)
  {
    var total = EdgeChecks.Size.TotalRadius;
    return new Constants(instructions)
      .Replace(10420f, total - 80)
      .Replace(10500f, total)
      .Codes;
  }

  private static void RefreshSetupMaterial()
  {
    var total = EdgeChecks.Size.TotalRadius;
    var objects = UnityEngine.Object.FindObjectsByType<WaterVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
    foreach (var water in objects)
    {
      water.m_waterSurface.material.SetFloat("_WaterEdge", total);
    }
  }
  private static void SetupMaterialPrefix(WaterVolume __instance)
  {
    __instance.m_waterSurface.material.SetFloat("_WaterEdge", EdgeChecks.Size.TotalRadius);
  }
  private static void ScaleGlobalWaterSurface(EnvMan obj)
  {
    var water = obj.transform.Find("WaterPlane").Find("watersurface");
    water.GetComponent<MeshRenderer>().material.SetFloat("_WaterEdge", EdgeChecks.Size.TotalRadius);
  }
  private static void ScaleGlobalWaterSurfacePostFix(EnvMan __instance) => ScaleGlobalWaterSurface(__instance);

  private static IEnumerable<CodeInstruction> UpdateWindTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var total = EdgeChecks.Size.TotalRadius;
    return new Constants(instructions)
      .Replace(10500f, total)
      // Removes the subtraction of m_edgeOfWorldWidth (already applied above).
      .Nop(3)
      .Replace(10500f, total)
      // Removes the subtraction of m_edgeOfWorldWidth (already applied above).
      .Nop(3)
      .Replace(10500f, total)
      .Codes;
  }

  // WaterVolume.GetWaterSurface and WorldGenerator.GetBiomeHeight.
  private static IEnumerable<CodeInstruction> ReplaceTotalSize(IEnumerable<CodeInstruction> instructions) =>
    new Constants(instructions).Replace(10500f, EdgeChecks.Size.TotalRadius).Codes;

  private static IEnumerable<CodeInstruction> GetBaseHeightTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var size = EdgeChecks.Size;
    var offset1 = AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.m_offset1));
    return new Constants(instructions)
      // Skipping the menu part.
      .SkipTo(code => code.opcode == OpCodes.Ldfld && Equals(code.operand, offset1))
      .Replace(10000f, size.WorldRadius)
      .Replace(10000f, size.WorldRadius)
      .Replace(10500f, size.TotalRadius)
      .Replace(10490f, size.TotalRadius - 10f)
      .Replace(10500f, size.TotalRadius)
      .Codes;
  }

  // ---- the world size -----------------------------------------------------------------------------------------------

  // GetAshlandsHeight (DG/WorldGenerator.cs:1215-1280). Its terrain is a belt round the Ashlands' ring, 1000 m either side (1222), where |x| < 7500 m (1226), and its coast ramps to the sea from
  // 10150 m over 600 m (1228-1229): 150 m past the world's radius, 350 m inside the game's total radius.
  // - A world made before 0.11.0 (published behaviour, bit for bit): 10150 becomes the TotalRadius, so the coast ramp starts at the rim, where GetBiomeHeight already drops the land to
  //   -400 m (:1032), and the stock ramp is not seen; the belt and the width keep 1000 m and 7500 m whatever the layout.
  // - A world of version 13 (RingFixes): 1000 and 7500 are the layout's distances and follow it, like the ring (ratio = World Size / 10000); 10150 becomes WorldRadius + 150, the game's own
  //   offset from the radius where the land starts to fall away (GetBaseHeight's 10000 becomes WorldRadius too), so the coast looks as the game's does; the ramp's 150 m and 600 m are the
  //   shore's own size (like Edge Size, they do not scale). For 10 km: 10150 (the game's). For 20 km: 20150, where the old one gave 20500 and Expand World Size (total + 150) / stretch gives 20650.
  private static bool ashlandsRingFixes;
  private static double ashlandsRatio = 1.0;

  private static IEnumerable<CodeInstruction> GetAshlandsHeightTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    if (!ashlandsRingFixes)
      return new Constants(instructions).Replace(10150d, WorldSize.Size.TotalRadius).Codes;
    return new Constants(instructions)
      .Replace(1000d, 1000d * ashlandsRatio)
      .Replace(7500d, 7500d * ashlandsRatio)
      .Replace(10150d, WorldSize.Size.WorldRadius + 150d)
      .Codes;
  }

  // ---- the layout ---------------------------------------------------------------------------------------------------

  // The layout's distances over vanilla's: World Size over 10000 m.
  internal static double LayoutRatio => Layout.Size.WorldRadius / 10000.0;
  private static float Scaled(float vanilla) => (float)(vanilla * LayoutRatio);
  private static double Scaled(double vanilla) => vanilla * LayoutRatio;

  // The alt-biome grid a size has: vanilla's 12 m points, as many as cover it with vanilla's margin (vanilla's 2048 reach
  // 12288 m on its 10500 m world), an even number, so the centre falls between two points as in vanilla's. Past 8192 a
  // side (a world over 42000 m in radius) the points grow instead, to keep the grid's memory in bounds.
  internal readonly struct Grid(int size, float pixel)
  {
    public const int MaxSize = 8192;
    public readonly int Size = size;
    public readonly float Pixel = pixel;
    public float Half => Size / 2;
    public float HalfPixel => Pixel / 2f;

    public static Grid For(WorldGeometry world)
    {
      // Points from the centre to the grid's edge: vanilla's 1024.
      double half = 1024.0 * world.TotalRadius / 10500.0;
      return half <= MaxSize / 2 ? new Grid(2 * (int)Math.Ceiling(half), 12f) : new Grid(MaxSize, (float)(12.0 * half / (MaxSize / 2)));
    }
  }

  internal static Grid LayoutGrid => Grid.For(Layout.Size);

  // AltBiomeWorldData.MapSpaceToWorldSpace(float): (x - 1024f) * 12f + 6f.
  private static IEnumerable<CodeInstruction> GridToWorldTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var grid = LayoutGrid;
    return new Constants(instructions).Replace(1024f, grid.Half).Replace(12f, grid.Pixel).Replace(6f, grid.HalfPixel).Codes;
  }

  // AltBiomeWorldData.WorldSpaceToMapSpace(float): (int)((x - 6f) / 12f + 1024f).
  private static IEnumerable<CodeInstruction> WorldToGridTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var grid = LayoutGrid;
    return new Constants(instructions).Replace(6f, grid.HalfPixel).Replace(12f, grid.Pixel).Replace(1024f, grid.Half).Codes;
  }

  // AltBiomeWorldData.GenerateBiomePoints: a grid of 2048 x 2048 points, sampled within 10500 m (its square, 110250000)
  // and ocean beyond.
  private static IEnumerable<CodeInstruction> GenerateBiomePointsTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var size = LayoutGrid.Size;
    var radius = Layout.Size.TotalRadius;
    return new Constants(instructions).Replace(2048, size).Replace(110250000f, radius * radius).Replace(2048, size).Replace(2048, size).Codes;
  }

  // ZoneSystem.GetRandomZone: a zone within 10000 m (for the locations placed from the centre out).
  private static IEnumerable<CodeInstruction> GetRandomZoneTranspiler(IEnumerable<CodeInstruction> instructions) =>
    new Constants(instructions).Replace(10000f, Layout.Size.WorldRadius).Codes;

  // ZoneSystem.GenerateLocationsTimeSliced(location, ...)'s state machine: the range it starts from (10000 m), and the
  // location's minimum and maximum distance from the centre wherever it reads them (the start of a search from the
  // centre, and the two checks of each candidate).
  private static IEnumerable<CodeInstruction> GenerateLocationsTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var codes = new Constants(instructions).Replace(10000f, Layout.Size.WorldRadius);
    if (!ScalesLocationDistances)
      return codes.Codes;
    var ratio = (float)LayoutRatio;
    var min = AccessTools.Field(typeof(ZoneSystem.ZoneLocation), nameof(ZoneSystem.ZoneLocation.m_minDistance));
    var max = AccessTools.Field(typeof(ZoneSystem.ZoneLocation), nameof(ZoneSystem.ZoneLocation.m_maxDistance));
    return codes.Scale(min, ratio).Scale(min, ratio).Scale(min, ratio).Scale(max, ratio).Scale(max, ratio).Codes;
  }

  // WorldGenerator.GetBiome's bands: the Swamp from 2000 m to its limit (maxMarshDistance, 6000 m on a new world), the
  // Mistlands from 6000 m to 10000 m, the Plains from 3000 m to 8000 m, the Black Forest's patches from 600 m to 6000 m
  // and all of it past 5000 m (the starts as doubles).
  private static IEnumerable<CodeInstruction> GetBiomeTranspiler(IEnumerable<CodeInstruction> instructions) =>
    new Constants(instructions)
      .Replace(2000f, Scaled(2000f))
      .Scale(AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.maxMarshDistance)), (float)LayoutRatio)
      .Replace(6000d, Scaled(6000d))
      .Replace(10000f, Scaled(10000f))
      .Replace(3000d, Scaled(3000d))
      .Replace(8000f, Scaled(8000f))
      .Replace(600d, Scaled(600d))
      .Replace(6000f, Scaled(6000f))
      .Replace(5000d, Scaled(5000d))
      .Codes;

  // ---- the rings (0.12.0) ---------------------------------------------------------------------------------------------
  //
  // The Ashlands' ring: past 12000 m (ashlandsMinDistance) from a centre 4000 m NORTH, (0, +4000) (ashlandsYOffset, -4000, is added to z), so the Ashlands are the south. Read by
  // IsAshlands, GetAshlandsOceanGradient, GetAshlandsHeight and CreateAshlandsGap. The Deep North's ring: past 12000 m from a centre 4000 m SOUTH, (0, -4000) (4000 is added to z),
  // so the Deep North is the north: IsDeepnorth, CreateDeepNorthGap, and the calm sea's DeepNorthWaveFade. Each edge wobbles by 100 m x WorldAngle, and each gap is 400 m wide.
  //
  // On a world Better Continents shapes these numbers are Better Continents': the layout's (radius and centre x World Size / 10000; the wobble and the gap keep the game's 100 m
  // and 400 m; the calm sea's felt circle stays the game's own, where the water shader draws it). Up to 0.11.2 the layout wrote them into the code as constants, by looking for
  // the game's. Expand World Data 1.86 (and Expand World Size 1.47 without it) now rewrite the same constants from their own settings, by the same search: whoever came second
  // found nothing, and what the first had left alone the second took: on a world of 24000 m Expand World Data made the wobble 240 m and the gaps 960 m, which moved the Ashlands'
  // terrain along the ring. From 0.12.0 Better Continents' transpilers run FIRST (Part's `first`), on the game's own instructions, and take every one of those numbers out of the
  // code: each becomes the load of a field of RingNumbers, and each WorldAngle call a call of RingNumbers.Angle. Nothing is left for another mod's search to find (it says so in
  // its own log, once), and a change of the layout sets the fields without patching again. On for every world Better Continents shapes (also one whose layout is the game's: its
  // rings are the game's numbers, and stay so); off for any other world, whose rings are the game's or another mod's.
  public static class RingNumbers
  {
    // The Ashlands: what is added to z, and the radius (the game's ashlandsYOffset and ashlandsMinDistance).
    public static float AshOffset = -4000f, AshRadius = 12000f;
    // The Deep North: what is added to z (as IsDeepnorth's double and as the float of the gap), and the radius.
    public static double DeepOffset = 4000.0, DeepRadius = 12000.0;
    public static float DeepOffsetF = 4000f;
    // How far each edge wobbles, and how wide the gaps are.
    public static double AshWobble = 100.0, DeepWobble = 100.0, Gap = 400.0;
    // The calm sea's felt circle (DeepNorthWaveFade): the game's own on every Better Continents world, where the water shader draws it (the world's own sea answers before it
    // where it differs: SeaPatches, WorldGeneratorPatch.DeepNorthWaveFadePrefix).
    public static float FadeOffsetF = 4000f;
    public static double FadeRadius = 12000.0, FadeWobble = 100.0;
    // The layout's ratio the numbers above were set for.
    public static double Ratio = 1.0;

    /// <summary>The game's WorldAngle (Expand World Data's wiggle frequency, a prefix on it, still applies), called from the claimed functions in place of the game's own call.</summary>
    public static float Angle(float wx, float wy) => WorldGenerator.WorldAngle(wx, wy);

    internal static void Set(double ratio)
    {
      if (!(ratio > 0.0) || double.IsInfinity(ratio)) ratio = 1.0;
      Ratio = ratio;
      AshOffset = (float)(-4000f * ratio);
      AshRadius = (float)(12000f * ratio);
      DeepOffset = 4000.0 * ratio;
      DeepRadius = 12000.0 * ratio;
      DeepOffsetF = (float)(4000f * ratio);
      AshWobble = DeepWobble = 100.0;
      Gap = 400.0;
      FadeOffsetF = 4000f;
      FadeRadius = 12000.0;
      FadeWobble = 100.0;
    }
  }

  private static readonly Part[] RingParts =
  [
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), [typeof(float), typeof(float)]),
      transpiler: nameof(AshlandsTranspiler), first: true),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetAshlandsOceanGradient), [typeof(float), typeof(float)]),
      transpiler: nameof(AshlandsTranspiler), first: true),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetAshlandsHeight)), transpiler: nameof(AshlandsTranspiler), first: true),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.CreateAshlandsGap), [typeof(float), typeof(float)]),
      transpiler: nameof(AshlandsGapTranspiler), first: true),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), [typeof(float), typeof(float)]),
      transpiler: nameof(IsDeepnorthTranspiler), first: true),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.CreateDeepNorthGap), [typeof(float), typeof(float)]),
      transpiler: nameof(DeepNorthTranspiler), first: true),
    new Part(() => AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.DeepNorthWaveFade), [typeof(float), typeof(float)]),
      transpiler: nameof(DeepNorthFadeTranspiler), first: true),
  ];

  internal static IReadOnlyList<Part> RingPartsList => RingParts;

  /// <summary>Whether the rings are Better Continents' now, and how many of their functions hold its numbers (of RingFunctions).</summary>
  internal static bool RingsPatched { get; private set; }
  internal static int RingsHeld { get; private set; }
  internal const int RingFunctions = 7;

  internal static void PatchRings(Harmony harmony, bool on, double ratio)
  {
    double was = RingNumbers.Ratio;
    RingNumbers.Set(on ? ratio : 1.0);
    if (on == RingsPatched)
    {
      if (on && was != RingNumbers.Ratio)
        BetterContinents.Log($"Rings: the Ashlands' and the Deep North's rings are x{RingNumbers.Ratio:0.###} the game's now (the layout changed; the functions already read Better Continents' numbers).");
      return;
    }
    RingsPatched = on;
    foreach (var part in RingParts)
      Group.Try(part, on ? "patch" : "unpatch", () => { if (on) part.Patch(harmony); else part.Unpatch(harmony); });
    RingsHeld = on ? CountHeld(harmony) : 0;
  }

  // How many ring functions carry Better Continents' transpiler (a part that could not be patched was logged by Try).
  private static int CountHeld(Harmony harmony)
  {
    int held = 0;
    foreach (var part in RingParts)
      try
      {
        var target = part.Target();
        var ours = part.Transpiler();
        if (target == null || ours == null) continue;
        var info = Harmony.GetPatchInfo(target);
        if (info != null && info.Transpilers.Any(t => t.owner == harmony.Id && t.PatchMethod == ours)) held++;
      }
      catch (Exception)
      {
        // Not counted.
      }
    return held;
  }

  private static readonly MethodInfo WorldAngleMethod = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.WorldAngle), [typeof(float), typeof(float)]);
  private static readonly MethodInfo RingAngleMethod = AccessTools.Method(typeof(RingNumbers), nameof(RingNumbers.Angle));
  private static FieldInfo Number(string name) => AccessTools.Field(typeof(RingNumbers), name);

  // IsAshlands, GetAshlandsOceanGradient(float, float) and GetAshlandsHeight: the centre and the radius (the game's two fields), the wobble, the angle.
  private static IEnumerable<CodeInstruction> AshlandsTranspiler(IEnumerable<CodeInstruction> instructions) =>
    new Constants(instructions)
      .Wobble(WorldAngleMethod, RingAngleMethod, Number(nameof(RingNumbers.AshWobble)))
      .LoadsToField(AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.ashlandsYOffset)), Number(nameof(RingNumbers.AshOffset)))
      .LoadsToField(AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.ashlandsMinDistance)), Number(nameof(RingNumbers.AshRadius)))
      .Codes;

  // CreateAshlandsGap: the same, and the gap's width.
  private static IEnumerable<CodeInstruction> AshlandsGapTranspiler(IEnumerable<CodeInstruction> instructions) =>
    new Constants(instructions)
      .Wobble(WorldAngleMethod, RingAngleMethod, Number(nameof(RingNumbers.AshWobble)))
      .LoadsToField(AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.ashlandsYOffset)), Number(nameof(RingNumbers.AshOffset)))
      .LoadsToField(AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.ashlandsMinDistance)), Number(nameof(RingNumbers.AshRadius)))
      .Rewind().ToField(400d, Number(nameof(RingNumbers.Gap)))
      .Codes;

  // IsDeepnorth writes the centre and the radius as doubles.
  private static IEnumerable<CodeInstruction> IsDeepnorthTranspiler(IEnumerable<CodeInstruction> instructions) =>
    new Constants(instructions)
      .Wobble(WorldAngleMethod, RingAngleMethod, Number(nameof(RingNumbers.DeepWobble)))
      .Rewind().ToField(4000d, Number(nameof(RingNumbers.DeepOffset)))
      .Rewind().ToField(12000d, Number(nameof(RingNumbers.DeepRadius)))
      .Codes;

  // CreateDeepNorthGap writes the centre as a float.
  private static IEnumerable<CodeInstruction> DeepNorthTranspiler(IEnumerable<CodeInstruction> instructions) =>
    new Constants(instructions)
      .Wobble(WorldAngleMethod, RingAngleMethod, Number(nameof(RingNumbers.DeepWobble)))
      .Rewind().ToField(4000f, Number(nameof(RingNumbers.DeepOffsetF)))
      .Rewind().ToField(12000d, Number(nameof(RingNumbers.DeepRadius)))
      .Rewind().ToField(400d, Number(nameof(RingNumbers.Gap)))
      .Codes;

  // DeepNorthWaveFade, the calm sea that is felt: the same shape, with the numbers of the circle the water shader draws.
  private static IEnumerable<CodeInstruction> DeepNorthFadeTranspiler(IEnumerable<CodeInstruction> instructions) =>
    new Constants(instructions)
      .Wobble(WorldAngleMethod, RingAngleMethod, Number(nameof(RingNumbers.FadeWobble)))
      .Rewind().ToField(4000f, Number(nameof(RingNumbers.FadeOffsetF)))
      .Rewind().ToField(12000d, Number(nameof(RingNumbers.FadeRadius)))
      .Codes;

  // WorldGenerator.FindLakes: every 128 m from -10000 m to 10000 m, within 10000 m of the centre.
  private static IEnumerable<CodeInstruction> FindLakesTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var radius = Layout.Size.WorldRadius;
    return new Constants(instructions).Replace(-10000f, -radius).Replace(-10000f, -radius)
      .Replace(10000f, radius).Replace(10000f, radius).Replace(10000f, radius).Codes;
  }

  // WorldGenerator.FindStreamStartPoint: a stream's source anywhere from -10000 m to 10000 m.
  private static IEnumerable<CodeInstruction> FindStreamStartPointTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var radius = Layout.Size.WorldRadius;
    return new Constants(instructions).Replace(-10000f, -radius).Replace(10000f, radius).Replace(-10000f, -radius).Replace(10000f, radius).Codes;
  }

  // WorldGenerator.MergePoints(List<Vector2> points, float range): LakeMerge's answer for a long list of points, the game's to the last
  // bit, which takes seconds where the game's own takes minutes; a short list is left to the game's code.
  private static bool MergePointsPrefix(List<Vector2> points, float range, ref List<Vector2> __result)
  {
    if (points.Count < LakeMerge.FastAbove || LakeMerge.Merge(points, range) is not { } merged)
      return true;
    __result = merged;
    return false;
  }

  // ---- the minimap --------------------------------------------------------------------------------------------------

  // The minimap's pixels grow with the world, its texture keeping its size: vanilla's 2048 pixels of 12 m cover its 10500
  // m with a margin, and cover a world laid out to another size with the same margin. MinimapScale is what Better
  // Continents multiplied the current minimap's pixels by: 1 while the layout is vanilla's, which leaves them as the
  // game (or another mod) made them.
  internal static float MinimapScale { get; private set; } = 1f;
  internal static float LayoutMinimapScale => Layout.Patched ? Layout.Size.TotalRadius / WorldGeometry.Vanilla.TotalRadius : 1f;

  // Each scene's minimap starts with the game's own pixels.
  [HarmonyPatch(typeof(Minimap), nameof(Minimap.Awake))]
  private static class MinimapAwakePatch
  {
    private static void Postfix(Minimap __instance)
    {
      MinimapScale = 1f;
      ScaleMinimap(__instance);
    }
  }

  // The minimap's pixels for the layout (DynamicPatch, and each new minimap). A map already drawn is drawn again.
  internal static void ScaleMinimap(Minimap? map)
  {
    var scale = LayoutMinimapScale;
    if (map is null || !map || scale == MinimapScale || !(scale > 0f) || float.IsInfinity(scale))
      return;
    map.m_pixelSize = map.m_pixelSize / MinimapScale * scale;
    MinimapScale = scale;
    BetterContinents.Log($"The minimap's {map.m_textureSize} pixels are {map.m_pixelSize} m: they cover {map.m_textureSize * map.m_pixelSize} m.");
    if (map.m_hasGenerated)
      map.ForceRegen();
  }

  // ---- the game's constants -----------------------------------------------------------------------------------------

  // A method's instructions, its constants replaced one after another: each replacement takes the next load of that
  // constant after the previous replacement (as CodeMatcher's MatchForward and SetOperandAndAdvance did here), and a
  // constant that is not there fails the patch.
  internal sealed class Constants(IEnumerable<CodeInstruction> instructions)
  {
    public readonly List<CodeInstruction> Codes = instructions.ToList();
    private int position;

    // On to the first instruction from here that matches.
    public Constants SkipTo(Func<CodeInstruction, bool> match)
    {
      position = Find(match, "the instruction to start from");
      return this;
    }

    public Constants Replace(float value, float newValue)
    {
      int at = Find(code => code.opcode == OpCodes.Ldc_R4 && code.operand is float f && f.Equals(value), $"ldc.r4 {value}");
      Codes[at].operand = newValue;
      position = at + 1;
      return this;
    }

    public Constants Replace(double value, double newValue)
    {
      int at = Find(code => code.opcode == OpCodes.Ldc_R8 && code.operand is double d && d.Equals(value), $"ldc.r8 {value}");
      Codes[at].operand = newValue;
      position = at + 1;
      return this;
    }

    public Constants Replace(int value, int newValue)
    {
      int at = Find(code => code.opcode == OpCodes.Ldc_I4 && code.operand is int i && i == value, $"ldc.i4 {value}");
      Codes[at].operand = newValue;
      position = at + 1;
      return this;
    }

    // Back to the method's start (replacements that do not depend on each other's order).
    public Constants Rewind()
    {
      position = 0;
      return this;
    }

    // The next load of this constant becomes the load of a static field (the instruction keeps its labels).
    public Constants ToField(double value, FieldInfo field)
    {
      int at = Find(code => code.opcode == OpCodes.Ldc_R8 && code.operand is double d && d.Equals(value), $"ldc.r8 {value}");
      Codes[at].opcode = OpCodes.Ldsfld;
      Codes[at].operand = field;
      position = at + 1;
      return this;
    }

    public Constants ToField(float value, FieldInfo field)
    {
      int at = Find(code => code.opcode == OpCodes.Ldc_R4 && code.operand is float f && f.Equals(value), $"ldc.r4 {value}");
      Codes[at].opcode = OpCodes.Ldsfld;
      Codes[at].operand = field;
      position = at + 1;
      return this;
    }

    // Every load of one static field, anywhere in the method, becomes the load of another of the same type.
    public Constants LoadsToField(FieldInfo from, FieldInfo to)
    {
      int count = 0;
      foreach (var code in Codes)
        if (code.opcode == OpCodes.Ldsfld && Equals(code.operand, from))
        {
          code.operand = to;
          count++;
        }
      if (count == 0)
        throw new InvalidOperationException($"World size: ldsfld {from.Name} is not where it was expected.");
      return this;
    }

    // A ring's wobble, `WorldAngle(x, y) * 100.0`: the first call of `angle` becomes a call of `angleNow`, and the first ldc.r8 100 after it the load of `wobble`.
    public Constants Wobble(MethodInfo angle, MethodInfo angleNow, FieldInfo wobble)
    {
      int at = -1;
      for (int i = 0; i < Codes.Count; i++)
        if (Codes[i].Calls(angle)) { at = i; break; }
      if (at < 0)
        throw new InvalidOperationException("World size: the WorldAngle call is not where it was expected.");
      Codes[at].opcode = OpCodes.Call;
      Codes[at].operand = angleNow;
      position = at + 1;
      return ToField(100d, wobble);
    }

    // Every load of a static float field, anywhere in the method, becomes this value (keeping any labels).
    public Constants ReplaceLoads(FieldInfo field, float value)
    {
      int count = 0;
      foreach (var code in Codes)
        if (code.opcode == OpCodes.Ldsfld && Equals(code.operand, field))
        {
          code.opcode = OpCodes.Ldc_R4;
          code.operand = value;
          count++;
        }
      if (count == 0)
        throw new InvalidOperationException($"World size: ldsfld {field.Name} is not where it was expected.");
      return this;
    }

    // The next load of a float field is multiplied by factor (two instructions after it).
    public Constants Scale(FieldInfo field, float factor)
    {
      int at = Find(code => code.opcode == OpCodes.Ldfld && Equals(code.operand, field), $"ldfld {field.Name}");
      Codes.InsertRange(at + 1, [new CodeInstruction(OpCodes.Ldc_R4, factor), new CodeInstruction(OpCodes.Mul)]);
      position = at + 3;
      return this;
    }

    // The next instructions become nops (they keep their operands, and any labels).
    public Constants Nop(int count)
    {
      for (int i = 0; i < count; i++)
      {
        if (position >= Codes.Count)
          throw new InvalidOperationException("World size: the method ends before the instructions to remove.");
        Codes[position++].opcode = OpCodes.Nop;
      }
      return this;
    }

    private int Find(Func<CodeInstruction, bool> match, string what)
    {
      for (int i = position; i < Codes.Count; i++)
        if (match(Codes[i]))
          return i;
      throw new InvalidOperationException($"World size: {what} is not where it was expected.");
    }
  }
}
