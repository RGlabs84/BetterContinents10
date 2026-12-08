// Added by Wubarrk on 2026-12-07 so that one mod, Better Continents, swaps the pole shaders at a time (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace BetterContinents;

// THE OTHER MODS' POLE SHADER SWAP, HELD WHILE BETTER CONTINENTS' IS ON.
//
// Expand World Data 1.86 and Expand World Size 1.47 carry a copy of the pole shader swap (their Common.PoleShaderSwap, from the package of 2026-12-04). Two swaps that both
// assign material.shader undo each other: each takes the other's copy, which has the game's name, for the game's own shader, swaps it, and records it as "the original" to give
// back when the world is left. Expand World Data's stands down by itself only on a world Better Continents shapes.
//
// While Better Continents' swap is wanted (its switch is on and the world's rings are not the game's) the other swap is HELD: its Configure(rings, water, version), the one door
// its mod opens it through, is answered here. A request that arrives while it is held is kept and not passed on; taking the hold asks it for no rings, which makes it give every
// material back and unload its copies by its own code; letting go passes its last request on again. Nothing of the other mod is edited, and nothing is held while Better
// Continents' swap is off: then theirs works as if Better Continents were not there.
//
// A swap that cannot be held (a later release without that method) is said once, and Better Continents' sweep at least never takes one of its copies for the game's own
// (IsCopy, read from its list of copies when that can be found).
internal static class ForeignPoleSwaps
{
  internal sealed class Swap(string guid, string name, string version)
  {
    public readonly string Guid = guid, Name = name, Version = version;
    public Type? Type;
    public MethodInfo? Configure;
    public PropertyInfo? IsActive;
    public FieldInfo? AllCopyIds;
    // Its mod's last request (the three arguments), kept while it is held.
    public object?[]? LastArgs;
    public bool Held, SaidHeld, SaidUnbound;
    public string Label => $"{Name} {Version}";
  }

  private static readonly List<Swap> swaps = [];
  private static bool bound, bypass, holding;
  private static float holdSince;
  // Offline tests: the assemblies to look in, in place of the loaded plugins.
  internal static Func<IEnumerable<(string Guid, string Name, string Version, Assembly Assembly)>>? Source;

  internal static IReadOnlyList<Swap> Swaps => swaps;
  internal static bool Holding => holding;

  internal static void ResetForTest()
  {
    swaps.Clear();
    bound = bypass = holding = false;
  }

  /// <summary>Looks for the other mods' swap once every plugin is loaded (BetterContinents.Start) and stands at its door. Safe to call again.</summary>
  internal static void Bind(Harmony harmony)
  {
    if (bound)
      return;
    bound = true;
    try
    {
      foreach (var (guid, name, version, assembly) in Candidates())
      {
        var type = assembly.GetType("Common.PoleShaderSwap");
        if (type == null)
          continue;
        var swap = new Swap(guid, name, version) { Type = type };
        swaps.Add(swap);
        swap.Configure = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
          .FirstOrDefault(m => m.Name == "Configure" && m.GetParameters() is { Length: 3 } p && !p[0].ParameterType.IsValueType && p[1].ParameterType == typeof(bool) && p[2].ParameterType == typeof(string));
        swap.IsActive = type.GetProperty("IsActive", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        swap.AllCopyIds = type.GetField("AllCopyIds", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (swap.Configure == null)
          continue;
        try
        {
          harmony.CreateProcessor(swap.Configure).AddPrefix(new HarmonyMethod(AccessTools.Method(typeof(ForeignPoleSwaps), nameof(ConfigurePrefix)), Priority.First)).Patch();
        }
        catch (Exception e)
        {
          swap.Configure = null;
          BetterContinents.LogWarning($"Pole shader swap: could not stand at the door of {swap.Label}'s own swap ({e.Message}).");
        }
      }
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Pole shader swap: could not look for another mod's swap ({e.Message}).");
    }
  }

  private static IEnumerable<(string Guid, string Name, string Version, Assembly Assembly)> Candidates()
  {
    if (Source != null)
    {
      foreach (var candidate in Source())
        yield return candidate;
      yield break;
    }
    foreach (var guid in new[] { EWD.GUID, EWS.GUID })
      if (Chainloader.PluginInfos.TryGetValue(guid, out var info) && info.Instance != null)
        yield return (guid, info.Metadata.Name, info.Metadata.Version.ToString(), info.Instance.GetType().Assembly);
  }

  // The other mod's Configure(rings, water, version): its request is kept; while its swap is held the call ends here.
  private static bool ConfigurePrefix(object __0, bool __1, string __2, MethodBase __originalMethod)
  {
    if (bypass)
      return true;
    Swap? swap = null;
    foreach (var candidate in swaps)
      if (candidate.Configure == __originalMethod) { swap = candidate; break; }
    if (swap == null)
      return true;
    swap.LastArgs = [__0, __1, __2];
    return !swap.Held;
  }

  /// <summary>Holds the other swaps while Better Continents' is wanted, and lets them go when it is not (PoleShaderSwap.Tick, on the main thread).</summary>
  internal static void Hold(bool wanted, float now)
  {
    if (wanted == holding)
      return;
    holding = wanted;
    holdSince = now;
    foreach (var swap in swaps)
    {
      if (swap.Configure == null)
      {
        if (wanted && !swap.SaidUnbound)
        {
          swap.SaidUnbound = true;
          BetterContinents.LogWarning($"Pole shader swap: {swap.Label} has a pole shader swap of its own that Better Continents cannot hold (its Common.PoleShaderSwap.Configure was not found), so both may swap the same materials. Turn one off: its 'Fix pole shaders', or Better Continents' 'Pole Shader Swap (experimental)'.");
        }
        continue;
      }
      swap.Held = wanted;
      try
      {
        bypass = true;
        if (wanted)
          // No rings: its own code gives every material back and unloads its copies on its next tick.
          swap.Configure.Invoke(null, [null, swap.LastArgs?[1] ?? false, swap.LastArgs?[2] ?? ""]);
        else if (swap.LastArgs != null)
          swap.Configure.Invoke(null, swap.LastArgs);
      }
      catch (Exception e)
      {
        swap.Held = false;
        BetterContinents.LogWarning($"Pole shader swap: {swap.Label}'s own swap could not be {(wanted ? "held" : "let go")} ({(e.InnerException ?? e).Message}).");
      }
      finally
      {
        bypass = false;
      }
      if (wanted && swap.Held)
        BetterContinents.Log($"Pole shader swap: Better Continents' is in force (its switch is on and this world's rings are not the game's). {swap.Label} carries a swap of its own: it is held, gives its shaders back, and gets its request back when Better Continents' goes off.");
      else if (!wanted)
        BetterContinents.Log($"Pole shader swap: Better Continents' is off, so {swap.Label}'s own swap is let go{(swap.LastArgs != null ? " with its last request" : "")}.");
    }
  }

  /// <summary>Whether a held swap still has copies on materials (it gives them back on its own tick): Better Continents waits for that, a few seconds at most.</summary>
  internal static bool StillGivingBack(float now)
  {
    if (!holding || now - holdSince > 10f)
      return false;
    foreach (var swap in swaps)
      if (swap.Held && Active(swap))
        return true;
    return false;
  }

  /// <summary>The name of a mod whose own swap is on now (not held), or null.</summary>
  internal static string? ActiveOwner()
  {
    foreach (var swap in swaps)
      if (!swap.Held && Active(swap))
        return swap.Guid;
    return null;
  }

  private static bool Active(Swap swap)
  {
    try
    {
      return swap.IsActive?.GetValue(null) is true;
    }
    catch (Exception)
    {
      return false;
    }
  }

  /// <summary>Whether a shader object is another mod's copy (it has the game's name, and is not the game's own).</summary>
  internal static bool IsCopy(int instanceId)
  {
    foreach (var swap in swaps)
      try
      {
        if (swap.AllCopyIds?.GetValue(null) is HashSet<int> ids && ids.Contains(instanceId))
          return true;
      }
      catch (Exception)
      {
        // Not readable: taken for not a copy.
      }
    return false;
  }
}
