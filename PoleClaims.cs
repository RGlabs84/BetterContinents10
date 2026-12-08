// Added by Wubarrk on 2026-12-07 for the early claim on the snow paint's and the weather's call sites (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Reflection;

namespace BetterContinents;

// THE PLUGIN'S SIDE OF THE EARLY CLAIM.
//
// The preloader patcher (patchers/BetterContinents.Compat.dll, patcher/PoleClaimPatch.cs) runs before any plugin is loaded. It points three call sites of the game's own assembly
// at a small class it adds there, `BetterContinentsClaims`:
//
//   TerrainComp.PaintCleared      IsDeepnorth(worldPos.x, worldPos.z)        -> BetterContinentsClaims.PaintIsDeepnorth(x, z)
//   EnvMan.UpdateEnvironment      IsAshlands(position.x, position.z)         -> BetterContinentsClaims.WeatherIsAshlands(x, z)
//   EnvMan.GetBiome               IsDeepnorth(position.x, position.y)        -> BetterContinentsClaims.WeatherIsDeepnorth(x, y, z)
//
// With its two fields at rest (Stretch 0, WeatherAsksZ false) each hook asks exactly what the game asked. The plugin sets them here (PoleFixes.SetCalls): the stretch the ring
// questions are divided by, and whether the weather asks at z. Because the calls are no longer in those methods, a transpiler of another mod that looks for them finds nothing,
// whatever the order the plugins load or patch in.
//
// The patcher is optional (a hand install may lack it, and its switch 'Claim Pole Fixes Early' can turn the claim off). A call site it does not hold is claimed by Harmony instead
// (PoleCallSiteClaims in PoleFixes.cs), with the same arithmetic.
internal static class PoleClaims
{
  internal const int Paint = 1, UpdateEnvironment = 2, GetBiome = 4, All = Paint | UpdateEnvironment | GetBiome;
  internal const string TypeName = "BetterContinentsClaims";

  private static bool looked;
  private static FieldInfo? stretchField, asksZField;
  private static int sites;
  // Offline tests: the hook class to use in place of the one in the game's assembly (null = none).
  internal static Func<Type?>? TypeSource;

  /// <summary>The call sites the early patcher holds (bits Paint, UpdateEnvironment, GetBiome); 0 without it.</summary>
  internal static int Sites
  {
    get
    {
      Look();
      return sites;
    }
  }

  internal static bool Has(int site) => site != 0 && (Sites & site) == site;

  internal static void ResetForTest() => looked = false;

  private static void Look()
  {
    if (looked)
      return;
    looked = true;
    sites = 0;
    stretchField = asksZField = null;
    try
    {
      var type = TypeSource != null ? TypeSource() : typeof(WorldGenerator).Assembly.GetType(TypeName);
      if (type == null)
        return;
      var held = type.GetField("Sites", BindingFlags.Public | BindingFlags.Static);
      var stretch = type.GetField("Stretch", BindingFlags.Public | BindingFlags.Static);
      var asksZ = type.GetField("WeatherAsksZ", BindingFlags.Public | BindingFlags.Static);
      if (held == null || stretch == null || asksZ == null || stretch.FieldType != typeof(float) || asksZ.FieldType != typeof(bool))
      {
        BetterContinents.LogWarning("Pole fixes: the early patcher's hook is in the game's assembly, but not in the shape this version knows; it is left at rest (the game's own questions), and Better Continents' transpilers are not there to take its place. Update BetterContinents.Compat.dll and BetterContinents.dll together.");
        return;
      }
      stretchField = stretch;
      asksZField = asksZ;
      sites = Convert.ToInt32(held.IsLiteral ? held.GetRawConstantValue() : held.GetValue(null));
    }
    catch (Exception e)
    {
      sites = 0;
      stretchField = asksZField = null;
      BetterContinents.LogWarning($"Pole fixes: could not look at the early patcher's hook ({e.Message}); Better Continents' transpilers take the call sites instead.");
    }
  }

  /// <summary>What the hooks ask from here on (PoleFixes.SetCalls). Nothing to do without the patcher.</summary>
  internal static void Push(float stretch, bool weatherAsksZ)
  {
    Look();
    if (stretchField == null || asksZField == null)
      return;
    try
    {
      stretchField.SetValue(null, stretch);
      asksZField.SetValue(null, weatherAsksZ);
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Pole fixes: could not set the early patcher's hook ({e.Message}).");
    }
  }

  internal const string ByEarlyPatcher = "claimed by the early patcher before any plugin loaded";
  internal const string ByTranspiler = "its transpiler runs first, before any other mod's";

  /// <summary>How a call site is Better Continents': by the early patcher, by its own transpiler (which took `callsTaken` calls), or not at all (null).</summary>
  internal static string? How(int site, int callsTaken) => Has(site) ? ByEarlyPatcher : callsTaken > 0 ? ByTranspiler : null;
}
