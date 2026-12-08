// Added by Wubarrk on 2026-11-24 for naming Better Continents in Jotunn's version panel (0.11.0).
// SPDX-License-Identifier: MIT
//
// Against the REAL Jotunn 2.30.2 assembly (the lab's package): every member JotunnCompat reflects on is there, the module it makes has the levels it should
// (needed on clients, not on the server), the postfix adds it where it should and nowhere else, and Jotunn's own comparison (CompareVersionData) refuses exactly the
// case the join gate refuses: a client without Better Continents on a server that lists it. A Better Continents client on a server without it (or with an older Better
// Continents, which lists nothing) is not refused.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BetterContinents;
using HarmonyLib;

namespace UpgradeTests;

internal static partial class Program
{
  // The real Jotunn: the Linux lab's 2.30.2 where that is, else the one the realms run, kept in libs-Tools (1.0/thirdparty/jotunn-2026-12-07: 2.30.3).
  static readonly (string Path, string Version)[] JotunnDlls =
  [
    ("/home/rohan/WubarrkCODING/WastesWorldLab/pkgs/Jotunn-2.30.2/plugins/Jotunn.dll", "2.30.2"),
    (Path.Combine(Libs, "1.0", "thirdparty", "jotunn-2026-12-07", "Jotunn-2.30.3.dll"), "2.30.3"),
  ];

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void JotunnChecks()
  {
    var (JotunnDll, JotunnVersion) = JotunnDlls.FirstOrDefault(d => File.Exists(d.Path));
    Section($"Jotunn {JotunnVersion ?? "(not found)"} (the real assembly): Better Continents in its version list");
    if (JotunnDll == null)
    {
      C(false, "NOT ASSESSED -> FAIL: no real Jotunn at " + string.Join(" or ", JotunnDlls.Select(d => d.Path)));
      return;
    }
    Info("the real Jotunn under test: " + JotunnDll);
    var jotunn = System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(JotunnDll));
    var module = jotunn.GetType("Jotunn.Utils.ModModule")!;
    var data = jotunn.GetType("Jotunn.Utils.ModuleVersionData")!;
    var compat = jotunn.GetType("Jotunn.Utils.ModCompatibility")!;
    var level = jotunn.GetType("Jotunn.Utils.CompatibilityLevel")!;
    var strictness = jotunn.GetType("Jotunn.Utils.VersionStrictness")!;
    var harmony = new Harmony("bc.test.jotunn");
    bool installed;
    try { installed = JotunnCompat.Install(jotunn, harmony); }
    catch (Exception e) { Info("Install threw " + e); installed = false; }
    C(installed, "JotunnCompat resolves every member it needs in this Jotunn and patches ModCompatibility.GetEnforcableMods (" + JotunnCompat.State + ")");
    if (!installed)
      return;
    try
    {
      var mine = JotunnCompat.MakeModule();
      bool Get(string name) => (bool)module.GetMethod(name)!.Invoke(mine, [])!;
      C(Get("IsNeededOnClient") && !Get("IsNeededOnServer") && !Get("IsNotEnforced") && !Get("OnlyVersionCheck"), "the module is needed on clients and not on the server (ClientMustHaveMod), enforced");
      C((string)module.GetProperty("ModID")!.GetValue(mine)! == "BetterContinents" && (string)module.GetProperty("ModName")!.GetValue(mine)! == "Better Continents"
        && module.GetProperty("Version")!.GetValue(mine)!.ToString() == ModInfo.Version, $"it is named \"Better Continents\", version {ModInfo.Version}, id BetterContinents");

      object Other(string guid, string name, string levelName) =>
        module.GetConstructor([typeof(string), typeof(string), typeof(System.Version), level, strictness])!.Invoke([guid, name, new System.Version(1, 0, 0), Enum.Parse(level, levelName), Enum.Parse(strictness, "None")]);
      object Data(params object[] mods)
      {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(module))!;
        foreach (var m in mods) list.Add(m);
        return data.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [list.GetType()], null)!.Invoke([list]);
      }
      var compare = compat.GetMethod("CompareVersionData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
      bool Accepts(object server, object client) => (bool)compare.Invoke(null, [server, client])!;
      var other = Other("some.other.mod", "Other Mod", "EveryoneMustHaveMod");
      var postfix = typeof(JotunnCompat).GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic)!;
      List<string> ListOf(bool lists, params object[] existing)
      {
        var saved = JotunnCompat.ListsModule;
        try
        {
          JotunnCompat.ListsModule = () => lists;
          var source = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(module))!;
          foreach (var m in existing) source.Add(m);
          var args = new object?[] { source };
          postfix.Invoke(null, args);
          return ((IEnumerable)args[0]!).Cast<object>().Select(m => (string)module.GetProperty("ModID")!.GetValue(m)!).ToList();
        }
        finally { JotunnCompat.ListsModule = saved; }
      }
      C(ListOf(true, other).SequenceEqual(["some.other.mod", "BetterContinents"]) && ListOf(false, other).SequenceEqual(["some.other.mod"]) && ListOf(true).SequenceEqual(["BetterContinents"]),
        "the postfix appends the module where this machine lists it and leaves the list as it was where it does not (the other mods' entries kept, in order)");
      var twice = ListOf(true, JotunnCompat.MakeModule());
      C(twice.Count == 1, "a list that already has Better Continents is not given a second entry");

      // Jotunn's own comparison, server side and client side lists.
      var serverWith = Data(other, JotunnCompat.MakeModule());   // a server whose world has a running upgrade state
      var serverWithout = Data(other);                           // no state, or an older Better Continents, or none
      var clientWith = Data(other, JotunnCompat.MakeModule());   // Better Continents 0.11.0 client: always lists it
      var clientWithout = Data(other);                           // no Better Continents (or an older one: it lists nothing)
      C(Accepts(serverWith, clientWith), "a server that lists Better Continents accepts a client that has it");
      C(!Accepts(serverWith, clientWithout), "a server that lists Better Continents refuses a client that does not (the join gate's case)");
      C(Accepts(serverWithout, clientWith), "a server that does not list it (no upgrade state, an older Better Continents, or none) accepts a Better Continents 0.11.0 client: not refused for having it");
      C(Accepts(serverWithout, clientWithout), "neither lists it: accepted, as before");
      C(Accepts(Data(), Data(JotunnCompat.MakeModule())) && Accepts(Data(JotunnCompat.MakeModule()), Data(JotunnCompat.MakeModule())), "a server with no other mod at all: accepted both ways when the client has it");
      // The panel's text itself needs the engine's Localization (Resources.Load), so it is NOT ASSESSED here; the list the text is made from is checked instead.
      var notInstalled = compat.GetMethod("FindNotInstalledMods", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
      var missing = ((IEnumerable)notInstalled.Invoke(null, [serverWith, clientWithout])!).Cast<object>().Select(m => (string)module.GetProperty("ModName")!.GetValue(m)!).ToList();
      C(missing.SequenceEqual(["Better Continents"]), "the missing-mod list that Jotunn's panel is made from names exactly \"Better Continents\" for that refusal (the panel's own text: NOT ASSESSED offline, it needs the engine)");
      var none = ((IEnumerable)notInstalled.Invoke(null, [serverWithout, clientWith])!).Cast<object>().Count();
      C(none == 0, "and nothing is missing for a Better Continents client on a server that does not list it");
    }
    catch (Exception e)
    {
      C(false, "unexpected exception in the Jotunn checks: " + (e.InnerException ?? e));
    }
    finally
    {
      harmony.UnpatchAll("bc.test.jotunn");
    }
    C(!Harmony.GetAllPatchedMethods().Any(m => Harmony.GetPatchInfo(m)?.Owners.Contains("bc.test.jotunn") == true), "unpatched again");
  }
}
