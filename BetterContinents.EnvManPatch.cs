// Added by Wubarrk on 2026-09-22 for alt-biome planting (0.8.1), and on 2026-09-25 for version-agnostic wording (0.9.1), and modified on 2026-10-06 for 16k worlds (0.10.3), and on 2026-12-07 so that the weather's ring questions are Better Continents' whatever Expand World Size patches (0.12.0).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using HarmonyLib;

namespace BetterContinents;

public partial class BetterContinents
{
  // Deep North weather follows the world.
  //
  // Vanilla EnvMan asks WorldGenerator.IsDeepnorth with the camera's HEIGHT as the second coordinate, in both
  // places it decides Deep North weather, EnvMan.UpdateEnvironment and EnvMan.GetBiome:
  //
  //     bool flag  = WorldGenerator.IsAshlands(position.x, position.z);
  //     bool flag2 = WorldGenerator.IsDeepnorth(position.x, position.y);     <- y is the camera height
  //
  // IsAshlands on the line above gets z. On a Better Continents world with a biome map, IsDeepnorth is patched to
  // read the biome map (WorldGeneratorPatch.IsDeepnorthPrefix), so it samples the map at (x, camera height) - the
  // map's middle rows - and a map with Deep North there gives Deep North weather at sea anywhere in that x band.
  //
  // Both calls are Better Continents' (0.12.0: PoleCallSiteClaims in PoleFixes.cs, or the early patcher's hook): IsDeepnorth becomes DeepNorthWeather.IsDeepnorth(x, y, z), and
  // IsAshlands PoleFixes.WeatherIsAshlands(x, z). Up to 0.11.2 the transpilers here ran LAST, after Expand World Size's, and undid what it had done to the arguments; from its
  // 1.47 it rewrote the calls itself and these found nothing they knew ("found 1 call(s) and rewrote 0"). Now they run first and nothing is undone.
  //
  // IsDeepnorth uses z on a world that wants it (UseZ here, or PoleFixes.WeatherAsksZ for a world Expand World Size sizes), the stretched ring on a world Expand World Size
  // stretches, and y everywhere else, so every other world behaves exactly as vanilla, bug included.
  public static class DeepNorthWeather
  {
    // Set by DynamicPatch: a Better Continents world with a biome map, or with high terrain.
    public static bool UseZ;
    // How many IsDeepnorth calls each of the two methods has rewritten as of its last transpile. Harmony runs a method's transpilers again on every
    // change to its patches (the high-terrain patches, the world size's wind patch), so these are set, not added to.
    internal static int UpdateEnvironmentCalls, GetBiomeCalls;
    public static int RewrittenCalls => UpdateEnvironmentCalls + GetBiomeCalls;

    public static bool IsDeepnorth(float x, float y, float z)
    {
      float s = PoleFixes.CallStretch;
      if (s != 1f)
        return WorldGenerator.IsDeepnorth(x / s, z / s);
      return WorldGenerator.IsDeepnorth(x, UseZ || PoleFixes.WeatherAsksZ ? z : y);
    }

    /// <summary>The weather pass on a method's instructions (PoleFixes.RewriteWeather): how many IsDeepnorth(position.x, position.y) calls it took.</summary>
    public static List<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, string where, out int rewritten) =>
      PoleFixes.RewriteWeather(instructions, out _, out rewritten);
  }
}
