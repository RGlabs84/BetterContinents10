// Added by Wubarrk on 2026-12-07: who is in force for each pole fix, said once in the log and told to other mods (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using BiomeUpgrade.Game;
using HarmonyLib;
using UnityEngine;
using static BetterContinents.BetterContinents;

namespace BetterContinents;

// WHO IS IN FORCE.
//
// Six things about a world's poles and size are fixed by more than one mod since Expand World Size 1.47 and Expand World Data 1.86 took copies of Better Continents' fixes. For
// each of them exactly one mod is in force, and this says which and why: one line in the log per fix (said again only when the answer changes), and the same answer to any mod
// that asks (BetterContinents.WorldApi.Owner). It replaces the warnings of 0.11.0 to 0.11.2 ("expected one IsDeepnorth call ..., found 1 call(s) and rewrote 0"), which said
// that something was wrong when another mod had simply got there first.
//
// The names of the fixes and of the owners are part of the public API (WorldApi): do not rename them.
internal static class PoleOwners
{
  internal const string Me = "BetterContinents", Game = "valheim";
  internal const string SnowPaint = "snow-paint", Weather = "weather", CalmSea = "calm-sea", Rings = "rings", WorldSize = "world-size", ShaderSwap = "shader-swap";
  internal static readonly string[] Fixes = [SnowPaint, Weather, CalmSea, Rings, WorldSize, ShaderSwap];

  internal readonly struct Answer(string owner, string line, bool warn = false)
  {
    public readonly string Owner = owner, Line = line;
    public readonly bool Warn = warn;
  }

  // What was said last, what the last look found, and whether the rings were found to be exactly the expected ones (WorldApi.TryGetRing).
  private static readonly Dictionary<string, Answer> said = [], seen = [];
  private static string seenKey = "", saidKey = "";
  private static float nextLook;
  private static bool dirty;
  internal static event Action? Changed;

  internal static string Owner(string fix)
  {
    if (fix != null && said.TryGetValue(fix, out var answer))
      return answer.Owner;
    return fix != null && seen.TryGetValue(fix, out answer) ? answer.Owner : Game;
  }

  internal static string Describe(string fix) => fix != null && (said.TryGetValue(fix, out var answer) || seen.TryGetValue(fix, out answer)) ? answer.Line : "";

  /// <summary>DynamicPatch, and a change of the call sites: the next look is now, not at the end of its second.</summary>
  internal static void Refresh() => dirty = true;

  /// <summary>Every frame (BetterContinents.Update); looks once a second while a world is loaded. A line is said when the answer has been the same for two looks in a row, so a
  /// client says each once, after the server's values have arrived, not once before and once after.</summary>
  internal static void Tick()
  {
    float now = Time.unscaledTime;
    if (!dirty && now < nextLook)
      return;
    dirty = false;
    nextLook = now + 1f;
    Look(log: true);
    try { ReassertSize(); } catch (Exception) { }
  }

  /// <summary>One look (the offline tests call it twice for a stable answer). Returns the lines said by this look.</summary>
  internal static List<string> Look(bool log)
  {
    var lines = new List<string>();
    if (!PoleFixes.InWorld)
    {
      if (said.Count > 0 || seen.Count > 0)
      {
        said.Clear();
        seen.Clear();
        seenKey = saidKey = "";
        RaiseChanged();
      }
      return lines;
    }
    var now = new Dictionary<string, Answer>();
    foreach (var fix in Fixes)
    {
      try { now[fix] = Compute(fix); }
      catch (Exception e) { now[fix] = new Answer(Game, $"{fix}: could not be looked at ({e.Message}).", true); }
    }
    string key = string.Join("\n", Fixes.Select(f => now[f].Owner + "|" + now[f].Line));
    bool stable = key == seenKey;
    seen.Clear();
    foreach (var pair in now) seen[pair.Key] = pair.Value;
    seenKey = key;
    if (!stable || key == saidKey)
      return lines;
    foreach (var fix in Fixes)
    {
      var answer = now[fix];
      if (said.TryGetValue(fix, out var before) && before.Line == answer.Line)
        continue;
      said[fix] = answer;
      lines.Add(answer.Line);
      if (!log) continue;
      if (answer.Warn) BetterContinents.LogWarning(answer.Line);
      else BetterContinents.Log(answer.Line);
    }
    saidKey = key;
    RaiseChanged();
    return lines;
  }

  private static void RaiseChanged()
  {
    try { Changed?.Invoke(); }
    catch (Exception e) { BetterContinents.LogWarning($"World API: a listener of Changed failed ({e.Message})."); }
  }

  internal static void ResetForTest()
  {
    said.Clear();
    seen.Clear();
    seenKey = saidKey = "";
  }

  // ---- each fix ------------------------------------------------------------------------------------------------------------

  private static Answer Compute(string fix) => fix switch
  {
    SnowPaint => ComputeSnowPaint(),
    Weather => ComputeWeather(),
    CalmSea => ComputeCalmSea(),
    Rings => ComputeRings(),
    WorldSize => ComputeWorldSize(),
    _ => ComputeShaderSwap(),
  };

  private static string Asked(float s) => s != 1f ? $"the real position divided by {s:0.###}, Expand World Size's stretch" + AsEwsAlone() : "the position itself (nothing stretches this world)";

  // 'Fix Poles On Stretched Worlds' is off on this machine, and the call sites divide all the same, as this Expand World Size's own fix would.
  private static string AsEwsAlone() => PoleFixes.CallsAsEwsAlone ? " ('Fix Poles On Stretched Worlds' is off here: the call site asks what Expand World Size's own fix would ask by itself)" : "";

  private static Answer ComputeSnowPaint()
  {
    var method = PoleFixes.TerrainCompTarget();
    string? how = PoleClaims.How(PoleClaims.Paint, PoleFixes.PaintCalls);
    if (how != null)
      return new Answer(Me, $"Snow paint (TerrainComp.PaintCleared): Better Continents is in force, {how}. The Deep North is asked at {Asked(PoleFixes.CallStretch)}."
        + Copy(EWS.GUID, "ExpandWorldSize.Stretch", "TranspilerPaintCleared", "finds no call to rewrite here and may say 'Failed to find a call to IsDeepnorth'"));
    var others = Others(method, i => i.Transpilers);
    string owner = others.FirstOrDefault() ?? Game;
    return new Answer(owner, $"Snow paint (TerrainComp.PaintCleared): NOT Better Continents'. Its claim found {Math.Max(PoleFixes.PaintCalls, 0)} call(s) of IsDeepnorth to take where the game has 1, so {Label(owner)} is in force here."
      + Patches(method), true);
  }

  private static Answer ComputeWeather()
  {
    string? update = PoleClaims.Has(PoleClaims.UpdateEnvironment) ? PoleClaims.ByEarlyPatcher
      : PoleFixes.UpdateEnvironmentAshlands == 1 && PoleFixes.UpdateEnvironmentDeepnorth == 1 ? PoleClaims.ByTranspiler : null;
    string? biome = PoleClaims.Has(PoleClaims.GetBiome) ? PoleClaims.ByEarlyPatcher
      : PoleFixes.GetBiomeAshlands == 1 && PoleFixes.GetBiomeDeepnorth == 1 ? PoleClaims.ByTranspiler : null;
    var updateMethod = AccessTools.Method(typeof(EnvMan), "UpdateEnvironment");
    var biomeMethod = AccessTools.Method(typeof(EnvMan), "GetBiome");
    if (update != null && biome != null)
    {
      float s = PoleFixes.CallStretch;
      string asked = s != 1f ? $"Ashlands and Deep North are asked at {Asked(s)}"
        : PoleFixes.WeatherAsksZ || BetterContinents.DeepNorthWeather.UseZ ? "Ashlands and Deep North are asked at the camera's x and z (this world's Deep North is not the game's circle at the game's size)" + AsEwsAlone()
        : "Ashlands is asked at the camera's x and z and Deep North as the game asks it, at x and the camera's height";
      return new Answer(Me, $"Weather (EnvMan.UpdateEnvironment and EnvMan.GetBiome): Better Continents is in force, {(update == biome ? update : update + " and " + biome)}. {asked}."
        + Copy(EWS.GUID, "ExpandWorldSize.Stretch", "StretchIsAshlandsDeepNorthTranspiler", "finds no call to rewrite here and may say 'Failed to find a call to IsAshlands' and '... to IsDeepnorth'"));
    }
    var others = Others(updateMethod, i => i.Transpilers).Concat(Others(biomeMethod, i => i.Transpilers)).Distinct().ToList();
    string owner = others.FirstOrDefault() ?? Game;
    return new Answer(owner, $"Weather (EnvMan.UpdateEnvironment and EnvMan.GetBiome): NOT Better Continents' in {(update == null ? "UpdateEnvironment" : "")}{(update == null && biome == null ? " and " : "")}{(biome == null ? "GetBiome" : "")}: its claim took {Math.Max(PoleFixes.UpdateEnvironmentAshlands, 0)} + {Math.Max(PoleFixes.UpdateEnvironmentDeepnorth, 0)} and {Math.Max(PoleFixes.GetBiomeAshlands, 0)} + {Math.Max(PoleFixes.GetBiomeDeepnorth, 0)} call(s) of IsAshlands + IsDeepnorth where the game has 1 + 1 in each, so {Label(owner)} is in force there."
      + Patches(updateMethod) + Patches(biomeMethod), true);
  }

  private static Answer ComputeCalmSea()
  {
    var method = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.DeepNorthWaveFade), [typeof(float), typeof(float)]);
    var settings = BetterContinents.Settings;
    if (PoleFixes.Active)
    {
      var info = method != null ? Harmony.GetPatchInfo(method) : null;
      string mine = BetterContinents.HarmonyInstance?.Id ?? "";
      bool first = info != null && info.Prefixes.Any(p => p.owner == mine && p.PatchMethod.Name == nameof(PoleFixes.FadeCapture));
      bool last = info != null && info.Prefixes.Any(p => p.owner == mine && p.PatchMethod.Name == nameof(PoleFixes.FadeReset));
      if (first && last)
      {
        // Asked of the function as it runs now, with every mod's patches on it: is the felt fade the game's at the position divided once?
        string check = "";
        bool wrong = false;
        if (Others(AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.DeepNorthWaveFade), [typeof(float), typeof(float)]), i => i.Transpilers).Count == 0)
        {
          var (agree, probes) = ProbeFade(PoleFixes.Stretch);
          wrong = agree != probes;
          check = wrong ? $" CHECKED, AND WRONG: at {probes - agree} of {probes} places round the ring the felt fade is not the game's at the divided position, so another mod changes it after Better Continents." + Patches(method)
                        : $" Checked: at {agree} of {probes} places round the ring the felt fade is the game's at the divided position.";
        }
        return new Answer(Me, $"Calm sea that boats, swimmers and fish feel (WorldGenerator.DeepNorthWaveFade): Better Continents is in force. The position is divided by {PoleFixes.Stretch:0.###}, Expand World Size's stretch, once: recorded before every other mod's prefix and written back after them."
          + check + Copy(EWS.GUID, "ExpandWorldSize.Stretch", "DeepNorthWaveFade", "divides the same position too; that division is discarded (with both, the calm sea began outside the world)"), wrong);
      }
      var prefixOwners = Others(method, i => i.Prefixes);
      string owner = prefixOwners.FirstOrDefault() ?? Game;
      return new Answer(owner, $"Calm sea (WorldGenerator.DeepNorthWaveFade): NOT Better Continents': its two prefixes are not both on the method (first {first}, last {last}), so {Label(owner)} is in force." + Patches(method), true);
    }
    if (settings.ShapesWorld)
      return new Answer(Me, "Calm sea that boats, swimmers and fish feel (WorldGenerator.DeepNorthWaveFade): Better Continents is in force on this world it shapes: "
        + (WorldSizeHelper.RingsPatched ? "the felt circle keeps the game's own numbers (12000 m from 4000 m south of the centre, where the water shader draws it), and where this world's Deep North is elsewhere its own sea answers first."
                                         : "its own sea answers where this world's Deep North is not the game's circle.")
        + Copy(EWD.GUID, "Common.PoleRingPatches", "DeepNorthWaveFade", "would move that circle by its ring settings; it finds no number to change and may say 'DeepNorthWaveFade: failed to find the constant ...'"));
    var foreign = Others(method, i => i.Prefixes.Concat(i.Transpilers));
    if (foreign.Count > 0)
      return new Answer(foreign[0], $"Calm sea (WorldGenerator.DeepNorthWaveFade): {Label(foreign[0])}'s. Better Continents has no fix of its own on this world ({WhyNotFixes(settings)}).");
    return new Answer(Game, "Calm sea (WorldGenerator.DeepNorthWaveFade): the game's own.");
  }

  private static string WhyNotFixes(BetterContinentsSettings settings) =>
    !PoleFixes.SwitchOn ? "'Fix Poles On Stretched Worlds' is off" : settings.EnabledForThisWorld ? "it is a Better Continents world that keeps the game's terrain" : "nothing stretches it";

  private static Answer ComputeRings()
  {
    if (WorldSizeHelper.RingsPatched)
    {
      int held = WorldSizeHelper.RingsHeld;
      string numbers = $"x{WorldSizeHelper.RingNumbers.Ratio:0.####} the game's rings (radius {WorldSizeHelper.RingNumbers.DeepRadius:0.#} m, centre {WorldSizeHelper.RingNumbers.DeepOffset:0.#} m from the middle), wobble {WorldSizeHelper.RingNumbers.DeepWobble:0.#} m, gap {WorldSizeHelper.RingNumbers.Gap:0.#} m";
      // Asked of the Deep North's gap as it runs now, with every mod's patches on it (no map answers for it): does it have Better Continents' radius, centre, wobble and width?
      var (agree, probes) = ProbeGap();
      string check;
      bool wrong;
      if (probes > 0)
      {
        wrong = agree != probes;
        check = wrong ? $" CHECKED, AND WRONG: at {probes - agree} of {probes} places round the Deep North's ring its gap does not have these numbers, so another mod changes them after Better Continents."
                      : $" Checked: at {agree} of {probes} places round the Deep North's ring its gap has these numbers.";
      }
      else
      {
        // The gap is off on this world (a prefix answers for it). IsDeepnorth itself can be asked where no map answers for it.
        var settings = BetterContinents.Settings;
        bool mapped = settings.HasBiomeMap || (settings.HasColdMap && settings.ColdMapScale > 0f);
        wrong = !mapped && !WorldApi.ProbeRing(true, WorldApi.RingNow(true));
        check = mapped ? " Not checked by a probe: this world's maps answer for its Deep North, and its Deep North gap is off."
          : wrong ? " CHECKED, AND WRONG: IsDeepnorth does not answer by these numbers round the ring, so another mod changes them after Better Continents."
          : " Checked: IsDeepnorth answers by these numbers at 64 places round the ring.";
      }
      return new Answer(Me, $"Rings (IsAshlands, IsDeepnorth, their gaps, the Ashlands' ocean gradient and height): Better Continents is in force on this world it shapes: {held} of {WorldSizeHelper.RingFunctions} functions read its numbers, {numbers}." + check
        + Copy(EWD.GUID, "Common.PoleRingPatches", "AshlandsWobble", "would write its own ring settings into the same functions; it finds no number to change and may say 'failed to find the constant ...' or 'failed to find the world angle'")
        + (EWD.Installed ? "" : Copy(EWS.GUID, "Common.PoleRingPatches", "AshlandsWobble", "would write its own rings into the same functions; it finds no number to change")),
        held < WorldSizeHelper.RingFunctions || wrong);
    }
    var deep = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), [typeof(float), typeof(float)]);
    var ash = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), [typeof(float), typeof(float)]);
    var foreign = Others(deep, i => i.Transpilers).Concat(Others(ash, i => i.Transpilers)).Distinct().ToList();
    if (foreign.Count > 0)
      return new Answer(foreign[0], $"Rings (IsAshlands, IsDeepnorth): {Label(foreign[0])}'s numbers. "
        + (BetterContinents.Settings.ShapesWorld ? "Expand World Size is installed and lays out this world, so its rings are not Better Continents' to set." : "Better Continents does not shape this world, so its rings are not Better Continents' to set."));
    return new Answer(Game, "Rings (IsAshlands, IsDeepnorth): the game's own numbers" + (PoleFixes.CallStretch != 1f ? $", asked at the real position divided by {PoleFixes.CallStretch:0.###}." : ".")
      + (BetterContinents.Settings.ShapesWorld && BetterContinents.ExpandWorldSizeSizes ? " Expand World Size is installed and lays out this world, so Better Continents does not claim them." : ""));
  }

  private static Answer ComputeWorldSize()
  {
    var settings = BetterContinents.Settings;
    if (BetterContinents.ExpandWorldSizeGeometry is { } ews)
      return new Answer(EWS.GUID, $"World size: Expand World Size's (radius {ews.WorldRadius:0.#} m, edge {ews.TotalRadius - ews.WorldRadius:0.#} m, stretch {WorldApi.Stretch:0.###}). It sizes every world when it is installed, and Better Continents, its maps and Expand World Data all go by that one size.");
    if (settings.ShapesWorld)
    {
      var size = WorldApi.SizeNow();
      return new Answer(Me, $"World size: Better Continents' (World Size {size.WorldRadius:0.#} m, Edge Size {size.TotalRadius - size.WorldRadius:0.#} m), from this world's own settings."
        + (EWD.Installed && WorldSizeHelper.WorldSize.Patched ? " Expand World Data is told that size, and told again if another mod changes it." : ""));
    }
    return new Answer(Game, "World size: the game's own (10000 m and a 500 m edge).");
  }

  private static Answer ComputeShaderSwap()
  {
    if (PoleShaderSwap.Loaded)
      return new Answer(Me, $"Pole shader swap: Better Continents' is in force ({PoleShaderSwap.Mode}: {PoleShaderSwap.State})." + PoleShaderOverrides.Describe()
        + string.Concat(ForeignPoleSwaps.Swaps.Where(s => s.Held).Select(s => $" {s.Label}'s own swap is held meanwhile.")));
    var foreign = ForeignPoleSwaps.ActiveOwner();
    if (foreign != null)
      return new Answer(foreign, $"Pole shader swap: {Label(foreign)}'s is on. Better Continents' is not ({PoleShaderSwap.State}).");
    return new Answer(Game, $"Pole shader swap: none; the game's own shaders draw (Better Continents' swap: {PoleShaderSwap.State}).");
  }

  // ---- the probes: the functions as they run now, asked ----------------------------------------------------------------------

  private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

  // WorldGenerator.DeepNorthWaveFade at 16 real positions round the stretched ring's edge (the fade runs from 0 to 1 over 200 m x the stretch), against the game's own formula
  // at the position divided by the stretch. Only asked where the ring's numbers in the function are the game's (no other mod's transpiler on it).
  internal static (int Agree, int Probes) ProbeFade(float stretch)
  {
    int agree = 0, probes = 0;
    try
    {
      for (int i = 0; i < 16; i++)
      {
        double angle = (i + 0.37) * Math.PI / 8.0, d = (12000.0 + (i % 2 == 0 ? 130.0 : 170.0)) * stretch;   // past the wobble's reach: the fade wanted is never 0 there
        float x = (float)(d * Math.Sin(angle)), z = (float)(-4000.0 * stretch + d * Math.Cos(angle));
        float gx = x / stretch, gz = z / stretch;
        double wobble = (double)WorldGenerator.WorldAngle(gx, gz) * 100.0;
        double want = Clamp01((Math.Sqrt((double)gx * gx + ((double)gz + 4000.0) * ((double)gz + 4000.0)) - (12000.0 + wobble)) / 200.0);
        probes++;
        if (Math.Abs(WorldGenerator.DeepNorthWaveFade(x, z) - want) < 0.02) agree++;
      }
    }
    catch (Exception)
    {
      return (0, Math.Max(probes, 1));
    }
    return (agree, probes);
  }

  // WorldGenerator.CreateDeepNorthGap at 32 positions round Better Continents' Deep North ring, against the game's formula with Better Continents' numbers. No map answers for the
  // gap, so this sees the radius, the centre, the wobble and the width as the function has them now. 0 probes when the world's gap is off (a prefix answers 1).
  internal static (int Agree, int Probes) ProbeGap()
  {
    int agree = 0, probes = 0;
    try
    {
      var settings = BetterContinents.Settings;
      if (settings.ShapesWorld && !settings.DeepNorthGapEnabled)
        return (0, 0);
      double radius = WorldSizeHelper.RingNumbers.DeepRadius, off = WorldSizeHelper.RingNumbers.DeepOffset, wob = WorldSizeHelper.RingNumbers.DeepWobble, gap = WorldSizeHelper.RingNumbers.Gap;
      for (int i = 0; i < 32; i++)
      {
        double angle = (i + 0.37) * Math.PI / 16.0, d = radius + (i % 4 == 0 ? -520.0 : i % 4 == 1 ? -180.0 : i % 4 == 2 ? 180.0 : 520.0);
        float x = (float)(d * Math.Sin(angle)), z = (float)(-off + d * Math.Cos(angle));
        double v = Clamp01(Math.Abs(Math.Sqrt((double)x * x + ((double)z + off) * ((double)z + off)) - (radius + (double)WorldSizeHelper.RingNumbers.Angle(x, z) * wob)) / gap);
        double want = v * v * (3.0 - 2.0 * v);
        probes++;
        if (Math.Abs(WorldGenerator.CreateDeepNorthGap(x, z) - want) < 0.02) agree++;
      }
    }
    catch (Exception)
    {
      return (0, Math.Max(probes, 1));
    }
    return (agree, probes);
  }

  // ---- the size, told again ------------------------------------------------------------------------------------------------

  private static float nextSizeNote;

  // On a world whose size is Better Continents' (it shapes the world and Expand World Size is not there to size it), Expand World Data must go by that size: it was told when the
  // world-size patches were made. If its WorldInfo holds another one now (another mod, or its own reload, set it), it is told again.
  private static void ReassertSize()
  {
    if (!PoleFixes.InWorld || !EWD.Installed || BetterContinents.ExpandWorldSizeSizes || !BetterContinents.Settings.ShapesWorld || !WorldSizeHelper.WorldSize.Patched)
      return;
    var size = WorldSizeHelper.WorldSize.Size;
    float radius = ModBridge.EwdRadius(), total = ModBridge.EwdTotalRadius();
    if (radius <= 0f || total <= 0f || (radius == size.WorldRadius && total == size.TotalRadius))
      return;
    EWD.RefreshSize(size.WorldRadius, size.TotalRadius, 1f, 1f);
    if (Time.unscaledTime >= nextSizeNote)
    {
      nextSizeNote = Time.unscaledTime + 60f;
      BetterContinents.LogWarning($"World size: Expand World Data held radius {radius:0.#} m / {total:0.#} m, not this world's {size.WorldRadius:0.#} m / {size.TotalRadius:0.#} m (another mod set it). Better Continents shapes this world, so it told Expand World Data this world's size again.");
    }
  }

  // ---- other mods ----------------------------------------------------------------------------------------------------------

  // The owners, other than Better Continents, of the patches of one kind on a method.
  private static List<string> Others(MethodBase? method, Func<HarmonyLib.Patches, IEnumerable<Patch>> kind)
  {
    var owners = new List<string>();
    if (method == null)
      return owners;
    try
    {
      var info = Harmony.GetPatchInfo(method);
      if (info == null)
        return owners;
      string mine = BetterContinents.HarmonyInstance?.Id ?? "";
      foreach (var patch in kind(info))
        if (patch.owner != mine && !owners.Contains(patch.owner))
          owners.Add(patch.owner);
    }
    catch (Exception)
    {
      // No answer.
    }
    return owners;
  }

  private static string Patches(MethodBase? method)
  {
    var all = Others(method, i => i.Prefixes.Concat(i.Postfixes).Concat(i.Transpilers));
    return all.Count == 0 ? "" : $" Other mods with patches on {method!.DeclaringType?.Name}.{method.Name}: {string.Join(", ", all.Select(Label))}.";
  }

  private static string Label(string owner)
  {
    if (owner == Game) return "the game's own code";
    if (owner == Me) return "Better Continents";
    try
    {
      if (Chainloader.PluginInfos.TryGetValue(owner, out var info))
        return $"{info.Metadata.Name} {info.Metadata.Version}";
    }
    catch (Exception)
    {
      // The id itself.
    }
    return owner;
  }

  // Offline tests: the assembly of a mod, in place of the loaded plugin's.
  internal static Func<string, Assembly?>? AssemblySource;

  // " <Mod> <version> carries a copy of this fix: it <what>, which is expected." when that mod is installed and has the member; "" otherwise.
  private static string Copy(string guid, string type, string member, string what)
  {
    try
    {
      Assembly? assembly = AssemblySource != null ? AssemblySource(guid)
        : Chainloader.PluginInfos.TryGetValue(guid, out var info) && info.Instance != null ? info.Instance.GetType().Assembly : null;
      var found = assembly?.GetType(type);
      if (found == null || found.GetMember(member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance).Length == 0)
        return "";
      return $" {Label(guid)} carries a copy of this fix: it {what}, which is expected.";
    }
    catch (Exception)
    {
      return "";
    }
  }
}
