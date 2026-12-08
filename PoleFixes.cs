// Added by Wubarrk on 2026-11-24 for the pole fixes on plain Expand World Size worlds (0.11.0), and modified on 2026-12-06 for the shader rings of a world laid out to its own size (0.11.2), and on 2026-12-07 so that Better Continents' fixes are the ones in force beside Expand World Size 1.47 and Expand World Data 1.86, which carry copies of them (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BiomeUpgrade.Game;
using HarmonyLib;
using UnityEngine;
using static BetterContinents.BetterContinents;

namespace BetterContinents;

// THE POLES ON A STRETCHED WORLD WITHOUT BETTER CONTINENTS (New Dawn: Expand World Size, World radius 20000, Stretch world 2).
//
// Expand World Size makes a world bigger by dividing the coordinates it feeds the game's functions by Stretch world (S): a real point p is judged by the game as p / S, so the
// Ashlands' ring (12,000 m from (0, 4,000)) and the Deep North's (12,000 m from (0, -4,000)) are really S times that (z = -16,000 and +16,000 on the axis at S = 2). Expand World
// Size divides what it knows about: the biome, the heights, the heat on a swimmer or a hull, lava, the minimap's heat mask. It does not divide what it does not know, so these
// still ask the game's ring at REAL metres and answer as if the poles began at z = -8,000 and +8,000 (docs/RIM-AND-POLES.md, sections 2.2 and 4):
//
//   TerrainComp.PaintCleared   snow is painted (and not cultivated) where IsDeepnorth(x, z)                        -> IsDeepnorth(x / S, z / S)
//   WorldGenerator.DeepNorthWaveFade   the calm sea, read by WaterVolume.GetWaterSurface, Fish, Player              -> DeepNorthWaveFade(x / S, z / S)
//   the water shader's circles   the calm sea and the Ashlands' red are drawn by the game's shader on its own circles -> Better Continents' sea (SeaPatches, SeaDraw), whose
//                                                                                                                       field is built from the divided rings
//   EnvMan (UpdateEnvironment, GetBiome)   IsAshlands(x, z) and IsDeepnorth(x, camera HEIGHT) -> IsAshlands(x / S, z / S) and IsDeepnorth(x / S, z / S)
//
// WorldGenerator.GetBiome, GetBiomeHeight and the heights are NOT touched: the ground is what the world has.
//
// 0.12.0, WHO IS IN FORCE. Expand World Size 1.47 and Expand World Data 1.86 took copies of these fixes (the package of 2026-12-04), and two mods then patched the same places:
// the calm sea was divided twice (no calm sea at all), and the snow paint and the weather depended on which mod patched first. Better Continents' are the ones in force now,
// whatever the order (PoleOwners says so in the log, one line per fix, and BetterContinents.WorldApi.Owner tells other mods):
//   the call sites (PaintCleared, EnvMan's two)   belong to Better Continents: the early patcher (BetterContinents.Compat, before any plugin loads) points them at a hook in the
//                                                 game's own assembly, or, without it, the transpilers here run FIRST (Priority.First, before Expand World Size and Expand World
//                                                 Data), so nobody else finds a call to rewrite. They are claimed for good, on every world: CallStretch decides what they ask.
//   the calm sea's arguments                      are recorded before every other prefix (FadeCapture) and written back, divided once, after every other prefix (FadeReset):
//                                                 whatever another mod's prefix did to them in between is discarded. The ring's own numbers in the body stay whoever's they are.
//
// On when: the switch ("Fix Poles On Stretched Worlds", on by default) is on, Expand World Size is installed with a Stretch world other than 1, a world is loaded, and the world does
// not use Better Continents (a Better Continents world has its own rings, or keeps the stretch at 1). With the switch off, or at stretch 1, every function here answers exactly as the
// game's does.
internal static class PoleFixes
{
  // Set by SettingsSchema ("Fix Poles On Stretched Worlds"); null in the offline tests unless they bind it.
  internal static BepInEx.Configuration.ConfigEntry<bool>? Enabled;
  // Whether a session (a world on this machine, or a connection) is on, as opposed to the main menu.
  internal static bool InWorld;
  // The stretch the fixes divide by, and whether they are on now: set by Refresh (DynamicPatch). Read on any thread.
  private static volatile float stretch = 1f;
  private static volatile bool active;
  // Offline tests: the stretch Expand World Size's configuration would give.
  internal static Func<float>? StretchSource;

  internal static bool Active => active;
  internal static float Stretch => stretch;

  // ---- the claimed call sites (0.12.0) -------------------------------------------------------------------------------------
  //
  // What TerrainComp.PaintCleared and EnvMan's two methods divide their ring questions by: Expand World Size's Stretch world on ANY loaded world while the switch is on, 1 otherwise.
  // Not only on a plain world (Active): the call sites are Better Continents' for good, so on a Better Continents world that Expand World Size also stretches they must still ask
  // what Expand World Size's own transpilers asked there (it divides every other question of such a world too).
  private static volatile float callStretch = 1f;
  // Whether EnvMan asks IsDeepnorth at the camera's z where nothing is divided: a Better Continents world with a biome or cold map or high terrain (DeepNorthWeather.UseZ), or a
  // world that Expand World Size sizes to anything but the game's (its own transpiler did the same from 1.47: the game's (x, camera height) is a bug that a bigger world can reach).
  private static volatile bool weatherAsksZ;
  internal static float CallStretch => callStretch;
  internal static bool WeatherAsksZ => weatherAsksZ;

  /// <summary>The stretch the claimed call sites divide by (pure, for the tests): Expand World Size's, in a world, with the switch on; 1 otherwise. With the switch OFF the call
  /// sites act as Expand World Size alone would (owner, 2026-12-07): they still divide when this Expand World Size carries its own fix for them (1.47 and later), because its
  /// transpilers find nothing to patch while Better Continents holds the calls; with an older one, off means the game's own poles.</summary>
  internal static float CallStretchFor(bool switchOn, bool inWorld, float ewsStretch, bool ewsHasOwnFix = false) =>
    (switchOn || ewsHasOwnFix) && inWorld && ewsStretch > 0f && ewsStretch != 1f && !float.IsInfinity(ewsStretch) && !float.IsNaN(ewsStretch) ? ewsStretch : 1f;

  /// <summary>Whether Expand World Size's size makes EnvMan ask at z (pure): it is installed, a world is loaded, the switch is on (or it carries its own fix: as above), and its
  /// radius over its stretch is not the game's 10000 m.</summary>
  internal static bool EwsAsksZ(bool switchOn, bool inWorld, bool ewsInstalled, float ewsRadius, float ewsStretch, bool ewsHasOwnFix = false) =>
    (switchOn || ewsHasOwnFix) && inWorld && ewsInstalled && ewsRadius > 0f && ewsStretch > 0f && ewsRadius / ewsStretch != 10000f;

  /// <summary>Whether the call sites ask on Expand World Size's behalf now: the switch is off, and they divide only because it carries its own fix (PoleOwners says so).</summary>
  internal static bool CallsAsEwsAlone => !SwitchOn && EWS.HasOwnPoleFixes && (callStretch != 1f || weatherAsksZ);

  /// <summary>Sets what the claimed call sites ask, here and in the early patcher's hook (PoleClaims). Returns whether it changed.</summary>
  internal static bool SetCalls(float s, bool asksZ)
  {
    bool changed = s != callStretch || asksZ != weatherAsksZ;
    callStretch = s;
    weatherAsksZ = asksZ;
    PoleClaims.Push(s, asksZ);
    return changed;
  }

  private static float ReadStretch()
  {
    try
    {
      return StretchSource != null ? StretchSource() : ModBridge.Stretch();
    }
    catch (Exception)
    {
      return 1f;
    }
  }

  /// <summary>The call sites follow the world as it is now (DynamicPatch, and Tick: a client's values from the server arrive after the connection starts).</summary>
  internal static bool RefreshCalls(BetterContinentsSettings settings)
  {
    float raw = ReadStretch();
    float radius = 0f;
    try { radius = BetterContinents.ExpandWorldSizeGeometry is { } g ? g.WorldRadius : 0f; } catch (Exception) { }
    bool asksZ = BetterContinents.DeepNorthWeatherUsesZ(settings) && InWorld || EwsAsksZ(SwitchOn, InWorld, EWS.Installed, radius, raw, EWS.HasOwnPoleFixes);
    return SetCalls(CallStretchFor(SwitchOn, InWorld, raw, EWS.HasOwnPoleFixes), asksZ);
  }

  // ---- the scale of the shaders' rings (0.11.2) ----------------------------------------------------------------------------
  //
  // The shader copies (PoleShaderSwap) are made for one number: how many times the game's the world's Ashlands and Deep North rings are. Two kinds of world have rings that are not
  // the game's:
  //   a plain world that Expand World Size stretches (the fixes of this file): the stretch;
  //   a world that Better Continents lays out to its own World Size (BetterContinents.LayoutGeometry: made since 0.10, World Size other than 10000, Expand World Size not
  //   installed): World Size / 10000, the number WorldSizeHelper's layout patches scale the game's rings by (IsAshlands, IsDeepnorth: 12000 and 4000 times it).
  // The second is NOT the pole fixes. Such a world's weather, snow paint and sea already follow its own rules (its layout, or its biome, heat and cold maps), so Active stays false
  // there and none of the fixes' patches is made for it. Only what the game's shaders draw from their compiled circle (the snow on trees, rocks, pieces and ground, the Ashlands'
  // wear) was left at 12,000 m from (0, -4,000) in real metres, which on a world of 24,000 m is most of the land. The copies move that circle to the layout's.
  // A ring stays a ring: where a biome map paints the Deep North somewhere else, the shaders do not follow the map.
  private static volatile float layoutScale = 1f;

  /// <summary>How many times the game's the rings of the shader copies are wanted now: the stretch while the fixes are on, else the layout's scale; 1 = the game's own (no copies).</summary>
  internal static float ShaderScale => PoleShaderOverrides.Scale ?? (active ? stretch : layoutScale);

  /// <summary>Whether that scale is the one of a world Better Continents lays out to its own size (not Expand World Size's stretch).</summary>
  internal static bool ShaderScaleIsLayout => PoleShaderOverrides.Scale == null && !active && layoutScale != 1f;

  /// <summary>World Size / 10000 of a loaded world that Better Continents lays out to its own size, rounded to four decimals; 1 for any other world (pure, for the tests).</summary>
  internal static float LayoutScale(BetterContinentsSettings settings)
  {
    if (!InWorld || !settings.ShapesWorld)
      return 1f;
    float radius = LayoutGeometry(settings).WorldRadius;
    if (!(radius > 0f) || float.IsInfinity(radius) || radius == WorldGeometry.Vanilla.WorldRadius)
      return 1f;
    return (float)Math.Round(radius / 10000.0, 4);
  }

  // ---- the looks by region (0.11.2) -------------------------------------------------------------------------------------------
  //
  // A ring stays a ring, and a Better Continents world's Deep North and Ashlands are usually not rings: a biome map paints them, or a cold map and a heat map do. For such a
  // world the shader swap does not move the rings at all: it takes them out (three copies of each shader: the Deep North's look everywhere, the Ashlands' everywhere, neither) and
  // gives each object the copy of the place it stands in, asked of the world's own WorldGenerator.IsDeepnorth and IsAshlands (PoleShaderRegions); the ground keeps the copy without rings.
  // Set by SettingsSchema ("Pole Shader Regions"); null in the offline tests unless they bind it.
  internal static BepInEx.Configuration.ConfigEntry<bool>? RegionsEnabled;
  private static volatile bool regions;

  /// <summary>Whether the shader copies are wanted by region now (then the scale above is not used).</summary>
  internal static bool ShaderRegions => PoleShaderOverrides.HasSource || (!active && regions);

  /// <summary>Whether a loaded world's Deep North or Ashlands come from its maps, so that the shaders' looks are wanted by region (pure, for the tests): the switch, a world that
  /// Better Continents shapes, and a biome map, or a cold map or a heat map with a scale above 0.</summary>
  internal static bool RegionsWanted(BetterContinentsSettings settings) =>
    InWorld && RegionsEnabled is not { Value: false } && settings.ShapesWorld
    && (settings.HasBiomeMap || (settings.HasColdMap && settings.ColdMapScale > 0f) || (settings.HasHeatMap && settings.HeatMapScale > 0f));

  internal static bool SetRegions(bool on)
  {
    if (on == regions)
      return false;
    regions = on;
    if (!active)
      BetterContinents.Log(on
        ? "Pole shader regions: this world's Deep North or Ashlands come from its maps. The game's shaders draw the snow look and the Ashlands' look at their own two circles unless 'Pole Shader Swap (experimental)' is on, which then gives them object by object where this world's Deep North and Ashlands are (the ground keeps its biome's own look)."
        : "Pole shader regions: off for this world.");
    return true;
  }

  internal static bool SetLayoutScale(float scale)
  {
    if (scale == layoutScale)
      return false;
    layoutScale = scale;
    if (!active)
      BetterContinents.Log(scale != 1f
        ? $"Pole shader scale: this world is laid out to its own World Size, so its Ashlands and Deep North rings are {scale:0.####} times the game's. The game's shaders draw the Deep North's snow look at their own circle (12,000 m from 4,000 m south of the centre) unless 'Pole Shader Swap (experimental)' is on, which moves it to this world's."
        : "Pole shader scale: back to the game's own rings.");
    return true;
  }

  /// <summary>Whether BC's own sea is wanted for the shader's circles: the fixes are on and this machine draws (a dedicated server draws nothing, and builds no field for it).</summary>
  internal static bool SeaWanted => active && !Headless && !PoleShaderSwap.CoversWater;

  // A machine with no screen: a dedicated server, or anything started with -batchmode -nographics (graphicsDeviceType Null). The test is the graphics device, not ZNet.instance alone: at
  // DynamicPatch (the world's load) a dedicated server's ZNet may not exist yet, and the lab's server then took itself for a client and built the sea field (found 2026-11-25).
  // The delegates are replaced by the offline tests.
  internal static Func<bool> NoGraphics = () => { try { return GraphicsIsNull(); } catch (Exception) { return false; } };   // (the offline tests have no engine: false)
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
  private static bool GraphicsIsNull() => UnityEngine.SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
  internal static Func<bool> DedicatedServer = () => ZNet.instance != null && ZNet.instance.IsDedicated();
  internal static bool Headless => DedicatedServer() || NoGraphics();

  internal static bool SwitchOn => Enabled is not { Value: false };

  /// <summary>Called by DynamicPatch: works out whether the fixes are on for the world as it is now. Returns whether it changed.</summary>
  internal static bool Refresh(BetterContinentsSettings settings)
  {
    var on = Desired(settings, out var s);
    bool changed = Set(on, s);
    // 0.11.2: the scale of a world laid out to its own size, for the shader copies alone (no patch depends on it, so it is not part of "changed").
    SetLayoutScale(LayoutScale(settings));
    SetRegions(RegionsWanted(settings));
    // 0.12.0: what the claimed call sites ask (no patch depends on it either: they are claimed for good).
    RefreshCalls(settings);
    return changed;
  }

  /// <summary>Whether the fixes should be on now, and the stretch, from Expand World Size's configuration as it stands (a client gets the server's values after DynamicPatch has run
  /// at the start of the connection, so this is asked again: see Tick).</summary>
  internal static bool Desired(BetterContinentsSettings settings, out float s)
  {
    s = 1f;
    try
    {
      s = StretchSource != null ? StretchSource() : ModBridge.Stretch();
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Pole fixes: could not read Expand World Size's Stretch world ({e.Message}); the poles stay as the game has them.");
    }
    return SwitchOn && InWorld && !settings.EnabledForThisWorld && s > 0f && s != 1f;
  }

  /// <summary>Whether Expand World Size's values or the world's settings have moved since the fixes were last worked out (pure, for the tests).</summary>
  internal static bool NeedsRepatch(BetterContinentsSettings settings)
  {
    var on = Desired(settings, out var s);
    return on != active || (on && s != stretch);
  }

  private static float nextCheck;

  /// <summary>Every frame (BetterContinents.Update), twice a second: when Expand World Size's stretch, or whether a world is loaded, changed after DynamicPatch ran (a client's values
  /// from the server arrive after the connection starts), the patches are made again.</summary>
  internal static void Tick()
  {
    if (!InWorld && !active && layoutScale == 1f && !regions && callStretch == 1f && !weatherAsksZ)
      return;
    float now = Time.unscaledTime;
    if (now < nextCheck)
      return;
    nextCheck = now + 0.5f;
    if (NeedsRepatch(BetterContinents.Settings))
      BetterContinents.DynamicPatch();
    else
      // The layout's scale follows the world's settings as they are now (a client's arrive after the session starts; the menu has none). No patch is made for it.
    {
      SetLayoutScale(LayoutScale(BetterContinents.Settings));
      SetRegions(RegionsWanted(BetterContinents.Settings));
      if (RefreshCalls(BetterContinents.Settings))
        PoleOwners.Refresh();
    }
  }

  internal static bool Set(bool on, float s)
  {
    bool changed = on != active || (on && s != stretch);
    stretch = on ? s : 1f;
    active = on;
    // The call sites of a plain stretched world divide by the same number (RefreshCalls sets them for every other world right after: Refresh).
    if (changed)
      SetCalls(on ? s : 1f, weatherAsksZ);
    if (changed)
      BetterContinents.Log(on
        ? $"Pole fixes: Expand World Size stretches this world by {s:0.###}, so the Ashlands and Deep North rings are {s:0.###} times the game's: the snow paint, the calm sea, the sea's circles and EnvMan's weather follow them."
        : "Pole fixes: off for this world.");
    return changed;
  }

  /// <summary>Whether the patches for the fixes are wanted now (the toggles' test): the stretch is known and the fixes are on.</summary>
  internal static bool Wanted(BetterContinentsSettings settings) => active;

  // ---- the arithmetic (pure: the offline tests run it on a grid) ------------------------------------------------------------

  /// <summary>The game's IsDeepnorth for a real position on a world stretched by s.</summary>
  internal static bool IsDeepnorthReal(float x, float z, float s) => WorldGenerator.IsDeepnorth(x / s, z / s);

  /// <summary>IsDeepnorth(x, z) as TerrainComp.PaintCleared asks it: at real / CallStretch (the game's own call at stretch 1).</summary>
  public static bool IsDeepnorthAt(float x, float z)
  {
    float s = callStretch;
    return s != 1f ? WorldGenerator.IsDeepnorth(x / s, z / s) : WorldGenerator.IsDeepnorth(x, z);
  }

  /// <summary>IsAshlands(x, z) as EnvMan asks it (the camera's x and z): at real / CallStretch.</summary>
  public static bool WeatherIsAshlands(float x, float z)
  {
    float s = callStretch;
    return s != 1f ? WorldGenerator.IsAshlands(x / s, z / s) : WorldGenerator.IsAshlands(x, z);
  }

  /// <summary>The game's DeepNorthWaveFade for a real position on a stretched world: the coordinates it is given, divided.</summary>
  internal static void DivideForFade(ref float wx, ref float wy, float s)
  {
    wx /= s;
    wy /= s;
  }

  // ---- the patches ---------------------------------------------------------------------------------------------------------

  private static readonly MethodInfo IsDeepnorthMethod = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), [typeof(float), typeof(float)]);
  private static readonly MethodInfo IsAshlandsMethod = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), [typeof(float), typeof(float)]);
  private static readonly FieldInfo? FieldY = AccessTools.Field(typeof(Vector3), nameof(Vector3.y));
  private static readonly FieldInfo? FieldZ = AccessTools.Field(typeof(Vector3), nameof(Vector3.z));

  internal static MethodBase? TerrainCompTarget() => AccessTools.Method(typeof(TerrainComp), "PaintCleared");

  // How many of each call site's calls the transpilers below took, as of their last run (Harmony runs a method's transpilers again whenever any patch of it changes): PoleOwners
  // reads them for its line. -1 = the transpiler has not run.
  internal static int PaintCalls = -1, UpdateEnvironmentAshlands = -1, UpdateEnvironmentDeepnorth = -1, GetBiomeAshlands = -1, GetBiomeDeepnorth = -1;

  /// <summary>TerrainComp.PaintCleared: its one call of WorldGenerator.IsDeepnorth(float, float) becomes PoleFixes.IsDeepnorthAt. Run FIRST (TerrainCompClaim), on the game's own
  /// instructions. Where the early patcher has the call site already there is no call to take, and nothing is said. Never throws.</summary>
  internal static IEnumerable<CodeInstruction> TerrainCompTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var code = new List<CodeInstruction>(instructions);
    try
    {
      var helper = AccessTools.Method(typeof(PoleFixes), nameof(IsDeepnorthAt));
      int n = 0;
      foreach (var instruction in code)
        if (instruction.Calls(IsDeepnorthMethod))
        {
          instruction.opcode = OpCodes.Call;
          instruction.operand = helper;
          n++;
        }
      PaintCalls = n;
    }
    catch (Exception e)
    {
      PaintCalls = 0;
      BetterContinents.LogWarning($"Snow paint: could not look at TerrainComp.PaintCleared ({e.Message}); it is left as it is.");
    }
    return code;
  }

  /// <summary>EnvMan.UpdateEnvironment and EnvMan.GetBiome, on the game's own instructions (run FIRST): `IsAshlands(position.x, position.z)` becomes WeatherIsAshlands with the same
  /// arguments, and `ldloc v; ldfld Vector3.y; call IsDeepnorth` becomes `ldloc v; ldfld y; ldloc v; ldfld z; call DeepNorthWeather.IsDeepnorth(x, y, z)`. A call that does not have that
  /// shape is left alone and not counted. Never throws.</summary>
  internal static List<CodeInstruction> RewriteWeather(IEnumerable<CodeInstruction> instructions, out int ashlands, out int deepnorth)
  {
    var code = new List<CodeInstruction>(instructions);
    ashlands = deepnorth = 0;
    try
    {
      var ashHelper = AccessTools.Method(typeof(PoleFixes), nameof(WeatherIsAshlands));
      var deepHelper = AccessTools.Method(typeof(BetterContinents.DeepNorthWeather), nameof(BetterContinents.DeepNorthWeather.IsDeepnorth), [typeof(float), typeof(float), typeof(float)]);
      if (IsAshlandsMethod == null || IsDeepnorthMethod == null || ashHelper == null || deepHelper == null || FieldY == null || FieldZ == null)
        return code;
      for (int i = 0; i < code.Count; i++)
      {
        if (code[i].Calls(IsAshlandsMethod))
        {
          code[i].opcode = OpCodes.Call;
          code[i].operand = ashHelper;
          ashlands++;
        }
        else if (code[i].Calls(IsDeepnorthMethod) && i >= 2 && code[i - 1].LoadsField(FieldY) && code[i - 2].IsLdloc())
        {
          code.Insert(i, new CodeInstruction(code[i - 2].opcode, code[i - 2].operand));
          code.Insert(i + 1, new CodeInstruction(OpCodes.Ldfld, FieldZ));
          i += 2;
          code[i].opcode = OpCodes.Call;
          code[i].operand = deepHelper;
          deepnorth++;
        }
      }
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Weather: could not look at EnvMan's ring questions ({e.Message}); they are left as they are.");
    }
    return code;
  }

  // The calm sea's felt fade, WorldGenerator.DeepNorthWaveFade(float wx, float wy), on a plain stretched world. Two prefixes, on while the fixes are (Patcher's toggles):
  //   FadeCapture   Priority.First, before Expand World Size and Expand World Data: the arguments as the caller gave them (real metres).
  //   FadeReset     Priority.Last, after both: the arguments become the recorded ones divided by the stretch, ONCE, whatever any prefix in between did to them (Expand World
  //                 Size 1.47's Stretch.DeepNorthWaveFade divides them too: with both dividing, the calm ring of a world stretched by 2 began at z = +32,000 m, outside the world).
  // The body then runs once on them, with whoever's ring numbers it has. One answer for every machine that runs physics (a dedicated server too, which builds no sea field).
  [ThreadStatic] private static float fadeX, fadeY;
  [ThreadStatic] private static bool fadeHeld;

  internal static void FadeCapture(float wx, float wy)
  {
    fadeX = wx;
    fadeY = wy;
    fadeHeld = true;
  }

  internal static void FadeReset(ref float wx, ref float wy)
  {
    if (!fadeHeld)
      return;
    fadeHeld = false;
    wx = fadeX;
    wy = fadeY;
    if (active)
      DivideForFade(ref wx, ref wy, stretch);
  }

  /// <summary>Both prefixes in their order with nothing in between (the offline tests' arithmetic, and the name the tests of 0.11.0 to 0.11.2 call).</summary>
  internal static void DeepNorthWaveFadePrefix(ref float wx, ref float wy)
  {
    FadeCapture(wx, wy);
    FadeReset(ref wx, ref wy);
  }
}

// The claims on TerrainComp.PaintCleared and EnvMan's two methods, made once at start-up (BetterContinents.Awake's PatchAll) and kept: FIRST among the transpilers, before Expand
// World Size's and Expand World Data's, so the calls are Better Continents' before anyone else looks for them. Harmony sorts a method's transpilers by priority every time any patch
// of it changes, so this holds whichever mod patched first.
[HarmonyPatch]
internal static class PoleCallSiteClaims
{
  [HarmonyTranspiler, HarmonyPatch(typeof(TerrainComp), "PaintCleared"), HarmonyPriority(Priority.First), HarmonyBefore(EWS.GUID, EWD.GUID)]
  private static IEnumerable<CodeInstruction> PaintCleared(IEnumerable<CodeInstruction> instructions) => PoleFixes.TerrainCompTranspiler(instructions);

  // private void EnvMan.UpdateEnvironment(long sec, BiomeSector biome).
  [HarmonyTranspiler, HarmonyPatch(typeof(EnvMan), "UpdateEnvironment"), HarmonyPriority(Priority.First), HarmonyBefore(EWS.GUID, EWD.GUID)]
  private static IEnumerable<CodeInstruction> UpdateEnvironment(IEnumerable<CodeInstruction> instructions)
  {
    var code = PoleFixes.RewriteWeather(instructions, out int a, out int d);
    PoleFixes.UpdateEnvironmentAshlands = a;
    PoleFixes.UpdateEnvironmentDeepnorth = d;
    BetterContinents.DeepNorthWeather.UpdateEnvironmentCalls = d;
    return code;
  }

  // private BiomeSector EnvMan.GetBiome().
  [HarmonyTranspiler, HarmonyPatch(typeof(EnvMan), "GetBiome"), HarmonyPriority(Priority.First), HarmonyBefore(EWS.GUID, EWD.GUID)]
  private static IEnumerable<CodeInstruction> GetBiome(IEnumerable<CodeInstruction> instructions)
  {
    var code = PoleFixes.RewriteWeather(instructions, out int a, out int d);
    PoleFixes.GetBiomeAshlands = a;
    PoleFixes.GetBiomeDeepnorth = d;
    BetterContinents.DeepNorthWeather.GetBiomeCalls = d;
    return code;
  }
}
