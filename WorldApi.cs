// Added by Wubarrk on 2026-12-07: the public API of a world's size, its poles and who fixes them (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using BiomeUpgrade.Game;

namespace BetterContinents;

/// <summary>
/// What other mods ask Better Continents about the loaded world, instead of copying its fixes or reading its private fields: the world's size and stretch, where its Deep North
/// and Ashlands are, and which mod is in force for each fix of the poles. Version 1.
///
/// Rules of the contract (docs/API.md):
/// - Plain types only (string, int, float, bool, Action), so every member can be bound by reflection with no reference to this DLL. The full name, BetterContinents.WorldApi, is
///   the contract, not the assembly.
/// - Read only. Nothing here lets a caller change the world: its size, its rings and who owns a fix are decided by the world's own settings, which on a server are the server's
///   and reach a client from it (FromServer). A client's answers are the server's values once they have arrived (Changed is raised then).
/// - Safe at any time. In the main menu, and before a world's values are known, every query answers as the game itself would (10000 m, no stretch, the game's rings, owner
///   "valheim"). The point queries may be called from any thread.
/// - Version rises when a member is added. Nothing is removed or re-typed within a major version.
/// </summary>
public static class WorldApi
{
  public const int Version = 1;

  // ---- the names ------------------------------------------------------------------------------------------------------------

  /// <summary>The fixes Owner answers for.</summary>
  public const string FixSnowPaint = PoleOwners.SnowPaint, FixWeather = PoleOwners.Weather, FixCalmSea = PoleOwners.CalmSea, FixRings = PoleOwners.Rings,
    FixWorldSize = PoleOwners.WorldSize, FixShaderSwap = PoleOwners.ShaderSwap;

  /// <summary>Owner's answers: Better Continents, the game itself, or a plugin's GUID ("expand_world_size", "expand_world_data").</summary>
  public const string OwnerBetterContinents = PoleOwners.Me, OwnerGame = PoleOwners.Game;

  /// <summary>The poles TryGetRing answers for.</summary>
  public const string PoleDeepNorth = "deepnorth", PoleAshlands = "ashlands";

  // ---- the world ------------------------------------------------------------------------------------------------------------

  /// <summary>Whether a world is loaded on this machine (a local world, a server's, or a connection to one).</summary>
  public static bool InWorld => PoleFixes.InWorld;

  /// <summary>Whether Better Continents shapes the loaded world (its maps or its settings make the terrain). False for a world it is merely installed beside.</summary>
  public static bool ShapesWorld => PoleFixes.InWorld && BetterContinents.Settings.ShapesWorld;

  /// <summary>Whether the loaded world is a Better Continents world at all (also one that keeps the game's terrain). What other mods read from the Settings field until now.</summary>
  public static bool EnabledForWorld => PoleFixes.InWorld && BetterContinents.Settings.EnabledForThisWorld;

  /// <summary>Whether this machine is a client of a server: the answers here are then the server's values, as far as they have arrived.</summary>
  public static bool FromServer
  {
    get
    {
      try { return ZNet.instance != null && !ZNet.instance.IsServer(); }
      catch (Exception) { return false; }
    }
  }

  /// <summary>Raised on the main thread when any answer of this class may have changed: a world was loaded or left, the server's values arrived, a fix changed hands.</summary>
  public static event Action Changed
  {
    add => PoleOwners.Changed += value;
    remove => PoleOwners.Changed -= value;
  }

  // ---- the mod and its settings ----------------------------------------------------------------------------------------------

  /// <summary>This Better Continents' version, and the oldest one it accepts on the other side of a connection (0.12.0: both sides must run Better Continents).</summary>
  public static string ModVersion => ModInfo.Version;
  public static string MinimumVersion => BcSync.Floor;

  /// <summary>The names of the settings the server owns: on a client their values are the server's while connected.</summary>
  public static IReadOnlyList<string> ServerOwnedSettings => BcSync.SyncedNames;

  /// <summary>Whether those settings can only be changed by the server's own config and its admins now ('Lock Configuration').</summary>
  public static bool SettingsLocked => BcSync.Locked;

  /// <summary>Whether this machine holds the server's values for them now (a client that has received them).</summary>
  public static bool SettingsFromServer => BcSync.FromServer;

  // ---- the size -------------------------------------------------------------------------------------------------------------

  /// <summary>The radius of the land, in metres (the game's 10000).</summary>
  public static float WorldRadius => SizeNow().WorldRadius;

  /// <summary>The width of the sea between the land's radius and the world's edge (the game's 500).</summary>
  public static float EdgeSize { get { var size = SizeNow(); return size.TotalRadius - size.WorldRadius; } }

  /// <summary>WorldRadius + EdgeSize: where the world ends.</summary>
  public static float TotalRadius => SizeNow().TotalRadius;

  /// <summary>How many times the game's own distances this world's ring and biome questions are stretched by (Expand World Size's Stretch world); 1 when nothing stretches it. A
  /// real position is judged by the game as position / Stretch.</summary>
  public static float Stretch => PoleFixes.InWorld ? StretchNow() : 1f;

  /// <summary>Who sets the size: OwnerBetterContinents, "expand_world_size" or OwnerGame. The same as Owner(FixWorldSize).</summary>
  public static string SizeSource => PoleOwners.Owner(PoleOwners.WorldSize);

  internal static WorldGeometry SizeNow()
  {
    if (!PoleFixes.InWorld)
      return WorldGeometry.Vanilla;
    if (BetterContinents.ExpandWorldSizeGeometry is { } ews)
      return ews;
    var settings = BetterContinents.Settings;
    return settings.ShapesWorld && settings.WorldSize > 0f && !float.IsInfinity(settings.WorldSize) ? new WorldGeometry(settings.WorldSize, settings.EdgeSize) : WorldGeometry.Vanilla;
  }

  private static float StretchNow()
  {
    float s = PoleFixes.CallStretch;
    if (s != 1f)
      return s;
    try { s = ModBridge.Stretch(); }
    catch (Exception) { s = 1f; }
    return s > 0f && !float.IsInfinity(s) && !float.IsNaN(s) ? s : 1f;
  }

  // ---- the poles ------------------------------------------------------------------------------------------------------------

  /// <summary>Whether a real position (metres) is in this world's Deep North: the question the snow paint and the weather ask, answered by the world's own rules (a ring, a
  /// stretched ring, or its maps). Any thread.</summary>
  public static bool IsDeepNorth(float x, float z) => PoleFixes.IsDeepnorthAt(x, z);

  /// <summary>Whether a real position (metres) is in this world's Ashlands. Any thread.</summary>
  public static bool IsAshlands(float x, float z) => PoleFixes.WeatherIsAshlands(x, z);

  /// <summary>How calm the sea is at a real position, as boats, swimmers and fish feel it: 0 the open sea's full waves, 1 the Deep North's calm sea. The game's
  /// DeepNorthWaveFade as it runs now, with this world's rules. Main thread.</summary>
  public static float CalmSea(float x, float z) => (float)WorldGenerator.DeepNorthWaveFade(x, z);

  /// <summary>The Ashlands' ocean heat at a real position: above 0 is the hot sea (the game's GetAshlandsOceanGradient, with this world's rules and stretch). Main thread.</summary>
  public static float AshlandsHeat(float x, float z) => WorldGenerator.GetAshlandsOceanGradient(new UnityEngine.Vector3(x, 0f, z));

  /// <summary>
  /// A pole's ring in REAL metres: the Deep North is every point farther than `radius` (give or take `wobble`) from (0, centreZ); so are the Ashlands, from their own centre. The
  /// edge moves in and out by wobble x sin(frequency x atan2(x, z)).
  /// Returns true when the ring IS the world's answer (the game's ring, a stretched one, or the layout's ring of a Better Continents world without a map for that pole). Returns
  /// false when the numbers are only the ring the world would have and something else decides (a biome, cold or heat map, or another mod's rule): then ask IsDeepNorth and
  /// IsAshlands point by point. `pole` is PoleDeepNorth or PoleAshlands; any other name answers false with zeros.
  /// </summary>
  public static bool TryGetRing(string pole, out float centreZ, out float radius, out float wobble, out float frequency)
  {
    centreZ = radius = wobble = frequency = 0f;
    bool deep = pole == PoleDeepNorth;
    if (!deep && pole != PoleAshlands)
      return false;
    var ring = RingNow(deep);
    centreZ = (float)ring.CentreZ;
    radius = (float)ring.Radius;
    wobble = (float)ring.Wobble;
    frequency = (float)ring.Frequency;
    return Exact(deep, ring);
  }

  /// <summary>Whether a real position is past the pole's RING alone (the numbers of TryGetRing), whatever a map says there. Any thread.</summary>
  public static bool PastRing(string pole, float x, float z)
  {
    bool deep = pole == PoleDeepNorth;
    if (!deep && pole != PoleAshlands)
      return false;
    return RingNow(deep).Past(x, z);
  }

  internal readonly struct Ring(double centreZ, double radius, double wobble, double frequency)
  {
    public readonly double CentreZ = centreZ, Radius = radius, Wobble = wobble, Frequency = frequency;

    /// <summary>The game's test with these numbers, for a real position: farther from (0, centreZ) than radius + wobble x sin(frequency x atan2(x, z)).</summary>
    public bool Past(double x, double z)
    {
      double dz = z - CentreZ;
      return Math.Sqrt(x * x + dz * dz) > Radius + Wobble * Math.Sin((float)((double)(float)Math.Atan2(x, z) * Frequency));
    }
  }

  // The ring the world has, in real metres: Better Continents' numbers on a world it shapes, the game's elsewhere, and either times the stretch.
  internal static Ring RingNow(bool deepNorth)
  {
    double s = PoleFixes.InWorld ? PoleFixes.CallStretch : 1.0;
    double frequency = 20.0;
    try
    {
      if (PoleFixes.InWorld && ModBridge.TryGetWiggle(out float wiggle, out _, out _, out _) && wiggle > 0f)
        frequency = wiggle;
    }
    catch (Exception)
    {
      // The game's 20.
    }
    bool mine = PoleFixes.InWorld && WorldSizeHelper.RingsPatched;
    double radius = mine ? (deepNorth ? WorldSizeHelper.RingNumbers.DeepRadius : WorldSizeHelper.RingNumbers.AshRadius) : 12000.0;
    // The Deep North's centre is SOUTH of the middle (what the game adds to z is +4000), the Ashlands' is NORTH of it (it adds -4000).
    double centre = mine ? (deepNorth ? -WorldSizeHelper.RingNumbers.DeepOffset : -WorldSizeHelper.RingNumbers.AshOffset) : deepNorth ? -4000.0 : 4000.0;
    double wobble = mine ? (deepNorth ? WorldSizeHelper.RingNumbers.DeepWobble : WorldSizeHelper.RingNumbers.AshWobble) : 100.0;
    return new Ring(centre * s, radius * s, wobble * s, frequency);
  }

  // Whether the world's own answer follows the ring: asked at 64 points near its edge and well to either side of it, and remembered until the world, the ring or a fix changes.
  private static readonly Dictionary<string, bool> exact = [];
  private static bool listening;

  private static bool Exact(bool deepNorth, Ring ring)
  {
    if (!listening)
    {
      listening = true;
      PoleOwners.Changed += () => { lock (exact) exact.Clear(); };
    }
    string key = (deepNorth ? "d" : "a") + ring.CentreZ.ToString("R") + "|" + ring.Radius.ToString("R") + "|" + ring.Wobble.ToString("R") + "|" + ring.Frequency.ToString("R") + "|" + PoleFixes.InWorld;
    lock (exact)
      if (exact.TryGetValue(key, out bool known))
        return known;
    bool same = ProbeRing(deepNorth, ring);
    lock (exact)
      exact[key] = same;
    return same;
  }

  /// <summary>The world's own answer against a ring's test at 64 points (not remembered).</summary>
  internal static bool ProbeRing(bool deepNorth, Ring ring)
  {
    bool same = true;
    try
    {
      for (int i = 0; i < 16 && same; i++)
      {
        double angle = (i + 0.37) * Math.PI / 8.0;
        foreach (double off in new[] { -900.0, -25.0, 25.0, 900.0 })
        {
          double d = ring.Radius + off;
          float x = (float)(d * Math.Sin(angle)), z = (float)(ring.CentreZ + d * Math.Cos(angle));
          bool live = deepNorth ? IsDeepNorth(x, z) : IsAshlands(x, z);
          // Within the wobble's reach of the edge the ring's own test says which side the point is on; the far points are past it or not whatever the wobble.
          if (live != ring.Past(x, z)) { same = false; break; }
        }
      }
    }
    catch (Exception)
    {
      same = false;
    }
    return same;
  }

  // ---- who is in force ------------------------------------------------------------------------------------------------------

  /// <summary>The fixes Owner knows: FixSnowPaint, FixWeather, FixCalmSea, FixRings, FixWorldSize, FixShaderSwap.</summary>
  public static IReadOnlyList<string> Fixes => PoleOwners.Fixes;

  /// <summary>Who is in force for a fix on the loaded world: OwnerBetterContinents, OwnerGame, or the GUID of the plugin whose patch decides. OwnerGame in the main menu and for a
  /// name this version does not know.</summary>
  public static string Owner(string fix) => PoleOwners.Owner(fix);

  /// <summary>Whether Better Continents is in force for a fix: a mod that carries its own version of it stands down while this is true.</summary>
  public static bool Owns(string fix) => PoleOwners.Owner(fix) == PoleOwners.Me;

  /// <summary>The sentence the log has for a fix: who is in force and why. Empty in the main menu.</summary>
  public static string Describe(string fix) => PoleOwners.Describe(fix);
}
