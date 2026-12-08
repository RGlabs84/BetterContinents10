// Added by Wubarrk on 2026-11-24 for the pole fixes on plain Expand World Size worlds (0.11.0), and modified on 2026-12-06 for the shader rings' scale (0.11.2).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using static BetterContinents.BetterContinents;

namespace BetterContinents;

// bc_poles: whether the pole fixes (PoleFixes) are on in the world that is loaded and why, and, at a real position, what every consumer of the poles answers before the fixes
// and after them. Read-only, for any player. The answers are worked out from the game's own functions and PoleFixes' arithmetic (not by asking the patched consumers), so
// they are the same numbers whether or not the patches are on; the first line says whether they are.
//
//   bc_poles              the state: the switch, Expand World Size's stretch, the world
//   bc_poles at <x> <z>   the answers at a real position (metres from the centre, x east, z north)
//
// Every line is tagged [poles], so a log can be searched for them.
internal static class PoleCommands
{
  public const string Tag = "[poles]";
  public const string Usage = "bc_poles [at <x> <z>]";

  public static void Register()
  {
    // Named arguments: 1.0.15 inserted hideBehindDevCommands into the constructor (Terminal.cs:152).
    new Terminal.ConsoleCommand("bc_poles",
      "[at <x> <z>] - Better Continents: whether the pole fixes are on in this world (Expand World Size's stretch, the snow paint, the calm sea, the sea's circles, EnvMan's weather), and what each answers at a real position before and after them.",
      args => RunLine(ConsoleTools.Rest(args, "bc_poles"), ConsoleTools.Output(args.Context)),
      isCheat: false, isNetwork: false, onlyServer: false,
      optionsFetcher: () => ["at"]);
  }

  internal static void RunLine(string text, Action<string> output)
  {
    var words = text.Split([' '], StringSplitOptions.RemoveEmptyEntries);
    if (words.Length == 0)
    {
      foreach (var line in State(PoleFixes.Active, PoleFixes.SwitchOn, PoleFixes.Active ? PoleFixes.Stretch : BiomeUpgrade.Game.ModBridge.Stretch(), InWorldNow(), BetterContinents.Settings.EnabledForThisWorld))
        output(line);
      output(ShaderRings(PoleFixes.ShaderScale, PoleFixes.Active, PoleFixes.ShaderScaleIsLayout, PoleShaderSwap.Enabled is { Value: true }, PoleShaderSwap.State));
      if (PoleFixes.ShaderRegions)
        output(ShaderRegions(PoleShaderSwap.Enabled is { Value: true }, PoleShaderSwap.State));
      // 0.12.0: who is in force for each fix, as the log says it (and as WorldApi.Describe tells other mods).
      foreach (var fix in PoleOwners.Fixes)
      {
        string line = PoleOwners.Describe(fix);
        if (line.Length > 0)
          output($"{Tag} in force, {fix} ({PoleOwners.Owner(fix)}): {line}");
      }
      return;
    }
    if (words.Length == 3 && words[0].Equals("at", StringComparison.OrdinalIgnoreCase)
        && float.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var z))
    {
      float s = PoleFixes.Active ? PoleFixes.Stretch : BiomeUpgrade.Game.ModBridge.Stretch();
      foreach (var line in State(PoleFixes.Active, PoleFixes.SwitchOn, s, InWorldNow(), BetterContinents.Settings.EnabledForThisWorld).Take(1))
        output(line);
      foreach (var line in Probe(x, z, s))
        output(line);
      if (PoleFixes.ShaderRegions)
        output(ShaderLook(PoleShaderRegions.LookAt(x, z)));
      return;
    }
    output("bc_poles: " + Usage);
  }

  private static bool InWorldNow() => PoleFixes.InWorld;

  private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
  private static string B(bool v) => v ? "yes" : "no";

  /// <summary>The state in words (pure).</summary>
  internal static IEnumerable<string> State(bool active, bool switchOn, float stretch, bool inWorld, bool betterContinentsWorld)
  {
    yield return $"{Tag} pole fixes are {(active ? "ON" : "OFF")} for this world: switch {(switchOn ? "on" : "off")}, Expand World Size stretch {F(stretch)}, " +
                 $"{(inWorld ? "a world is loaded" : "no world is loaded")}, {(betterContinentsWorld ? "the world uses Better Continents" : "the world does not use Better Continents")}";
    if (!active)
      yield return $"{Tag} they are on only with the switch on, a stretch other than 1, and a loaded world that does not use Better Continents";
  }

  /// <summary>The rings the game's shaders draw (the snow look), in words (pure): the scale the copies are wanted at and where it comes from.</summary>
  internal static string ShaderRings(float scale, bool fixesActive, bool fromLayout, bool swapOn, string swapState)
  {
    string from = fixesActive ? "Expand World Size's stretch" : fromLayout ? "this world's own layout: World Size / 10000" : "the game's own rings";
    string where = scale != 1f
      ? $"Deep North snow look from {F(12000.0 * scale)} m round a centre {F(4000.0 * scale)} m south (the axis: z = {F(8000.0 * scale)})"
      : "Deep North snow look from 12000 m round a centre 4000 m south (the axis: z = 8000)";
    string swap = scale == 1f ? "no shader copies are needed" : swapOn ? $"'Pole Shader Swap (experimental)' is on ({swapState})" : "'Pole Shader Swap (experimental)' is OFF, so the shaders still draw the game's circle";
    return $"{Tag} shader rings: scale {F(scale)} ({from}); {where}; {swap}";
  }

  /// <summary>The looks by region, in words (pure): said when the world's Deep North or Ashlands come from its maps.</summary>
  internal static string ShaderRegions(bool swapOn, string swapState) =>
    $"{Tag} shader regions: this world's Deep North or Ashlands come from its maps, so the ring above is not used: "
    + (swapOn ? $"the snow look and the Ashlands' look are given object by object where the world has them, with a soft edge; the ground keeps its biome's own look ({swapState})"
              : "with 'Pole Shader Swap (experimental)' on they would be given where the world has them; it is OFF, so the shaders draw the game's two circles");

  /// <summary>The look a place gets by region, in words (pure).</summary>
  internal static string ShaderLook(PoleShaderRegions.Look look) =>
    $"{Tag} shader look here (by region): " + (look == PoleShaderRegions.Look.Deep ? "the Deep North's (snow)" : look == PoleShaderRegions.Look.Ash ? "the Ashlands'" : "neither");

  /// <summary>What each consumer of the poles answers at a real position, before the fixes and after them (pure: the game's functions and PoleFixes' arithmetic).</summary>
  internal static IEnumerable<string> Probe(float x, float z, float s)
  {
    if (!(s > 0f))
      s = 1f;
    yield return $"{Tag} at x {F(x)}, z {F(z)} (real metres), stretch {F(s)}";
    // What the biomes use, which the fixes do not change: the game's rings at real / stretch.
    yield return $"{Tag} ground (GetBiome): Ashlands {B(WorldGenerator.IsAshlands(x / s, z / s))}, Deep North {B(WorldGenerator.IsDeepnorth(x / s, z / s))}, heat {F(WorldGenerator.GetAshlandsOceanGradient(x / s, z / s))} (the game's rings at real / stretch; not changed by the fixes)";
    yield return $"{Tag} snow paint (TerrainComp): before Deep North {B(WorldGenerator.IsDeepnorth(x, z))} -> after {B(PoleFixes.IsDeepnorthReal(x, z, s))}";
    // 0.12.0: "after" is the game's formula at the divided position (what is wanted), and beside it what the function, with every mod's patches on it, answers at this real
    // position now. Up to 0.11.2 "after" asked the live function at the divided position, which the fixes' own prefix (and Expand World Size 1.47's) then divided again.
    yield return $"{Tag} calm sea felt (WaterVolume, Fish: DeepNorthWaveFade): before {F(StockFade(x, z))} -> after {F(StockFade(x / s, z / s))}; the function as it is patched now answers {F(WorldGenerator.DeepNorthWaveFade(x, z))} here";
    yield return $"{Tag} calm sea drawn (the water shader): before the game's circle {B(SeaPatches.GameDeep(x, z))} -> after the sea field's Deep North {B(PoleFixes.IsDeepnorthReal(x, z, s))}";
    yield return $"{Tag} red sea drawn (the water shader): before the game's ring {B(SeaPatches.GameHot(x, z))} -> after the sea field's hot sea {B(WorldGenerator.GetAshlandsOceanGradient(x / s, z / s) > 0f)}";
    // EnvMan: the game asks IsAshlands at real metres, and IsDeepnorth at the camera's HEIGHT (0 on the ground). (Up to 0.11.2 the "before" was Expand World Size 1.45's doubled division.)
    yield return $"{Tag} weather, Ashlands (EnvMan): before {B(WorldGenerator.IsAshlands(x, z))} (the game's own call, at real metres) -> after {B(WorldGenerator.IsAshlands(x / s, z / s))}";
    yield return $"{Tag} weather, Deep North (EnvMan): before {B(WorldGenerator.IsDeepnorth(x, 0f))} (the game asks at the camera's height, 0 on the ground) -> after {B(PoleFixes.IsDeepnorthReal(x, z, s))}";
  }

  // The game's DeepNorthWaveFade as it is without the fixes (a copy of its formula: the live function carries the fixes' prefix).
  internal static double StockFade(float x, float z)
  {
    double wobble = (double)WorldGenerator.WorldAngle(x, z) * 100.0;
    double value = (Math.Sqrt((double)x * x + (double)(z + 4000f) * (z + 4000f)) - (12000.0 + wobble)) / 200.0;
    return Math.Min(1.0, Math.Max(0.0, value));
  }
}
