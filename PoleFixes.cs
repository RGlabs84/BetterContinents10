// Added by Wubarrk on 2026-11-24 for the pole fixes on plain Expand World Size worlds (0.11.0), and modified on 2026-12-06 for the shader rings of a world laid out to its own size (0.11.2).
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
//   EnvMan (UpdateEnvironment, GetBiome)   IsAshlands(x, z) and IsDeepnorth(x, camera HEIGHT): Expand World Size's transpiler divides IsAshlands' arguments twice (it finds the
//                                          nearest Vector3.z before IsDeepnorth, which is IsAshlands'), and IsDeepnorth keeps the stock height argument -> one division each,
//                                          and IsDeepnorth asked at z
//
// WorldGenerator.GetBiome, GetBiomeHeight and the heights are NOT touched: the ground is what the world has.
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
  internal static float ShaderScale => active ? stretch : layoutScale;

  /// <summary>Whether that scale is the one of a world Better Continents lays out to its own size (not Expand World Size's stretch).</summary>
  internal static bool ShaderScaleIsLayout => !active && layoutScale != 1f;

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
  internal static bool ShaderRegions => !active && regions;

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
    if (!InWorld && !active && layoutScale == 1f && !regions)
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
    }
  }

  internal static bool Set(bool on, float s)
  {
    bool changed = on != active || (on && s != stretch);
    stretch = on ? s : 1f;
    active = on;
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

  /// <summary>IsDeepnorth(x, z) as TerrainComp asks it, answered for the stretched world while the fixes are on.</summary>
  public static bool IsDeepnorthAt(float x, float z) => active ? IsDeepnorthReal(x, z, stretch) : WorldGenerator.IsDeepnorth(x, z);

  /// <summary>The game's DeepNorthWaveFade for a real position on a stretched world: the coordinates it is given, divided.</summary>
  internal static void DivideForFade(ref float wx, ref float wy, float s)
  {
    wx /= s;
    wy /= s;
  }

  /// <summary>EnvMan's IsAshlands(a, b) where Expand World Size has divided both arguments k times (1 is right, 2 is its doubled division, 0 is none): the answer for the real
  /// position is IsAshlands(real / S, real / S), which is the arguments times S^(k - 1).</summary>
  public static bool EnvAshlands(float a, float b, int k)
  {
    if (!active || k == 1)
      return WorldGenerator.IsAshlands(a, b);
    float m = Mathf.Pow(stretch, k - 1);
    return WorldGenerator.IsAshlands(a * m, b * m);
  }

  // ---- the patches ---------------------------------------------------------------------------------------------------------

  private static readonly MethodInfo IsDeepnorthMethod = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), [typeof(float), typeof(float)]);
  private static readonly MethodInfo IsAshlandsMethod = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), [typeof(float), typeof(float)]);

  internal static MethodBase? TerrainCompTarget() => AccessTools.Method(typeof(TerrainComp), "PaintCleared");

  /// <summary>TerrainComp.PaintCleared: its one call of WorldGenerator.IsDeepnorth(float, float) becomes PoleFixes.IsDeepnorthAt.</summary>
  internal static IEnumerable<CodeInstruction> TerrainCompTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var code = new List<CodeInstruction>(instructions);
    var helper = AccessTools.Method(typeof(PoleFixes), nameof(IsDeepnorthAt));
    int n = 0;
    foreach (var instruction in code)
      if (instruction.Calls(IsDeepnorthMethod))
      {
        instruction.opcode = OpCodes.Call;
        instruction.operand = helper;
        n++;
      }
    if (n != 1)
      BetterContinents.LogWarning($"Pole fixes: expected one IsDeepnorth call in TerrainComp.PaintCleared, found {n}; the snow paint keeps the game's ring where it did not match.");
    return code;
  }

  /// <summary>WorldGenerator.DeepNorthWaveFade(float, float): while the fixes are on the coordinates are divided by the stretch. This is the one answer for every machine that runs
  /// physics (a dedicated server too, which builds no sea field): BC's sea field does not decide the felt waves of such a world (SeaPatches.FeltCandidate).</summary>
  internal static void DeepNorthWaveFadePrefix(ref float wx, ref float wy)
  {
    if (!active)
      return;
    DivideForFade(ref wx, ref wy, stretch);
  }

  /// <summary>Rewrites EnvMan's two ring calls (one pass over an instruction list; the offline tests run it on the game's IL after Expand World Size's transpiler):
  /// `IsAshlands(x, z)` with k divisions in front of the call becomes EnvAshlands(x, z, k) (only when k is not 0: a call nobody divided is left as it is), and
  /// `ldloc v; ldfld Vector3.y; call IsDeepnorth` is left to DeepNorthWeather.Rewrite, whose helper divides while the fixes are on.</summary>
  internal static List<CodeInstruction> RewriteEnvAshlands(IEnumerable<CodeInstruction> instructions, string where, out int rewritten)
  {
    var code = new List<CodeInstruction>(instructions);
    var helper = AccessTools.Method(typeof(PoleFixes), nameof(EnvAshlands));
    var fieldX = AccessTools.Field(typeof(Vector3), nameof(Vector3.x));
    var fieldZ = AccessTools.Field(typeof(Vector3), nameof(Vector3.z));
    rewritten = 0;
    for (int i = 0; i < code.Count; i++)
    {
      if (!code[i].Calls(IsAshlandsMethod))
        continue;
      // The window of the two arguments: back from the call to the load of Vector3.x that starts them.
      int divisions = 0, j = i - 1;
      bool sawZ = false, sawX = false;
      for (; j >= 0 && i - j < 24; j--)
      {
        if (code[j].opcode == OpCodes.Div)
          divisions++;
        else if (code[j].LoadsField(fieldZ))
          sawZ = true;
        else if (code[j].LoadsField(fieldX))
        {
          sawX = true;
          break;
        }
      }
      if (!sawZ || !sawX || divisions % 2 != 0 || divisions > 6)
      {
        BetterContinents.LogWarning($"Pole fixes: the IsAshlands call in {where} does not have the shape expected ({divisions} divisions in its arguments); left as it is.");
        continue;
      }
      int k = divisions / 2;
      if (k == 0)
        continue;
      var load = new CodeInstruction(OpCodes.Ldc_I4, k);
      load.labels.AddRange(code[i].labels);
      code[i].labels.Clear();
      code.Insert(i, load);
      code[i + 1].opcode = OpCodes.Call;
      code[i + 1].operand = helper;
      i++;
      rewritten++;
    }
    return code;
  }
}
