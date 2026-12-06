// Added by Wubarrk on 2026-11-24 for naming Better Continents in Jotunn's version panel (0.11.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace BetterContinents;

// With Jotunn installed, a player the join gate refuses (a world with a running upgrade state, a client without the upgrade core) sees Jotunn's "incompatible version" panel with
// identical lists on both sides: nothing names Better Continents. This puts Better Continents in Jotunn's own list, by reflection only (no reference to Jotunn at compile time, no
// BepInDependency on it; without Jotunn nothing here runs):
//
//   Jotunn builds both sides' lists with ModCompatibility.GetEnforcableMods(), every time it sends or checks a PeerInfo, from the plugins that depend on it and carry
//   [NetworkCompatibility]. Better Continents is neither, so this adds one ModModule to that list (a postfix):
//     - on a client: always, as ClientMustHaveMod (needed on clients, not on the server: IsNeededOnClient is true, IsNeededOnServer is false). So a Better Continents client is never
//       "missing" the module, and is never refused for a server that does not list it (FindAdditionalMods asks IsNeededOnServer);
//     - on a server (a dedicated one, or a host): only while a world with a RUNNING upgrade state is loaded, which is the join gate's own condition. Then a client without Better
//       Continents is refused by Jotunn (FindNotInstalledMods: needed on the client, absent there), and the panel names "Better Continents 0.11.0". With no upgrade state the server
//       lists nothing, so nobody is refused for Better Continents, as before.
//   VersionStrictness.None: the module's presence is what counts (the join gate checks the core's protocol itself).
// Anything unexpected (a Jotunn that is not 2.x, a member that is not there, an exception) leaves Jotunn's list as it is, and says so once.
internal static class JotunnCompat
{
  internal const string JotunnGuid = "com.jotunn.jotunn";
  internal const string ModGuid = "BetterContinents";

  private static Type? moduleType;
  private static ConstructorInfo? moduleCtor;
  private static object? levelClientMustHave, strictnessNone;
  private static bool saidFailure;
  internal static string State = "not started";

  /// <summary>Whether this machine lists the module now (the tests replace it): a client always, a server only while its world has a running upgrade state.</summary>
  internal static Func<bool> ListsModule = () =>
  {
    var net = ZNet.instance;
    if (net == null || !net.IsServer())
      return true;
    return BiomeUpgrade.Game.JoinGate.StateActive(BiomeUpgrade.Game.Runtime.Current.State);
  };

  /// <summary>Start (after every plugin's Awake): finds Jotunn and patches its list. Returns whether it did.</summary>
  internal static bool Run()
  {
    try
    {
      if (!Chainloader.PluginInfos.TryGetValue(JotunnGuid, out var info) || info?.Instance == null)
      {
        State = "Jotunn is not installed";
        return false;
      }
      return Install(info.Instance.GetType().Assembly, BetterContinents.HarmonyInstance);
    }
    catch (Exception e)
    {
      Fail($"could not look for Jotunn ({e.GetType().Name}: {e.Message})");
      return false;
    }
  }

  /// <summary>Resolves every Jotunn member this needs from the assembly and puts the postfix on GetEnforcableMods (the offline tests give the real Jotunn assembly and a Harmony).</summary>
  internal static bool Install(Assembly jotunn, Harmony harmony)
  {
    try
    {
      var compat = jotunn.GetType("Jotunn.Utils.ModCompatibility");
      moduleType = jotunn.GetType("Jotunn.Utils.ModModule");
      var level = jotunn.GetType("Jotunn.Utils.CompatibilityLevel");
      var strictness = jotunn.GetType("Jotunn.Utils.VersionStrictness");
      if (compat == null || moduleType == null || level == null || strictness == null || !level.IsEnum || !strictness.IsEnum)
        return Fail("Jotunn's types are not where this version looks for them");
      moduleCtor = moduleType.GetConstructor([typeof(string), typeof(string), typeof(System.Version), level, strictness]);
      var target = AccessTools.Method(compat, "GetEnforcableMods");
      if (moduleCtor == null || target == null || !typeof(IEnumerable).IsAssignableFrom(target.ReturnType))
        return Fail("Jotunn's ModModule constructor or ModCompatibility.GetEnforcableMods is not as this version expects");
      levelClientMustHave = Enum.Parse(level, "ClientMustHaveMod");
      strictnessNone = Enum.Parse(strictness, "None");
      // Make one now: a constructor that throws is found here, not on a join.
      _ = MakeModule();
      // PatchProcessor: the call that is the same in BepInEx's HarmonyX and in the Lib.Harmony the offline tests run.
      new PatchProcessor(harmony, target).AddPostfix(new HarmonyMethod(typeof(JotunnCompat), nameof(Postfix))).Patch();
      State = "Better Continents is in Jotunn's list (a client always, a server while its world has an upgrade state)";
      BetterContinents.Log("Jotunn: " + State + ".");
      return true;
    }
    catch (Exception e)
    {
      return Fail($"{e.GetType().Name}: {e.Message}");
    }
  }

  internal static object MakeModule() =>
    moduleCtor!.Invoke([ModGuid, ModInfo.Name, System.Version.Parse(ModInfo.Version), levelClientMustHave, strictnessNone]);

  // Harmony: ModCompatibility.GetEnforcableMods() returns IEnumerable<ModModule>; object accepts it, and the list that replaces it is a List<ModModule>.
  private static void Postfix(ref object __result)
  {
    try
    {
      if (moduleType == null || __result is not IEnumerable source || !ListsModule())
        return;
      var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(moduleType))!;
      var guidGetter = moduleType.GetProperty("ModID");
      foreach (var module in source)
      {
        // Jotunn's own entry for us (if a Better Continents ever carries the attribute) wins.
        if (guidGetter?.GetValue(module) as string == ModGuid)
          return;
        list.Add(module);
      }
      list.Add(MakeModule());
      __result = list;
    }
    catch (Exception e)
    {
      Fail($"{e.GetType().Name}: {e.Message}");
    }
  }

  private static bool Fail(string why)
  {
    State = "not done: " + why;
    if (!saidFailure)
    {
      saidFailure = true;
      BetterContinents.LogWarning($"Jotunn: Better Continents is not added to its version list ({why}); Jotunn's list is as it was.");
    }
    return false;
  }
}
