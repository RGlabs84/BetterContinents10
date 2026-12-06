// Added by Wubarrk on 2026-11-25: the offline tests of the Valheim 1.0.30 compatibility patcher (patcher/CompatShims.cs).
// SPDX-License-Identifier: MIT
//
// Against the REAL 1.0.30 assemblies (libs-Tools/1.0/client) and the real mods of the lab (Expand World Data 1.80/1.81, Expand World Size 1.46, Jotunn 2.30.2, Upgrade World 1.87,
// TheWastes 0.0.1) and, when it is there, the New Dawn profile (read only):
//  - the mods have references that do not resolve against the unpatched game, and none against the game with the two shims added (in memory, written to a temp folder);
//  - a game that still has the members (the 1.0.21 set) is not touched, a second run adds nothing, the switch off adds nothing;
//  - SetValue behaves as the 1.0.21 one did: add or update, false only for an equal value, the keys stay sorted (run against the patched assembly_utils itself);
//  - the switch is read from the text of BetterContinents.cfg.
using System.Reflection;
using BetterContinents.Compat;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace CompatTests;

internal static class Program
{
  private static int passed, failed;
  private static void C(bool ok, string what) { if (ok) passed++; else failed++; Console.WriteLine((ok ? "  PASS " : "  FAIL ") + what); }

  private static readonly string Libs = Environment.GetEnvironmentVariable("LIBS_TOOLS") ?? Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", "WubarrkCODING/libs-Tools");

  public static int Main()
  {
    // The game's own Managed folder when it is here (it has every Unity module, and is the same 1.0.30 set); libs-Tools/1.0/client has only some of the Unity modules.
    string managed = Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", ".local/share/Steam/steamapps/common/Valheim/valheim_Data/Managed");
    string client = File.Exists(Path.Combine(managed, "SoftReferenceableAssets.dll")) ? managed : Path.Combine(Libs, "1.0/client");
    if (!File.Exists(Path.Combine(client, "SoftReferenceableAssets.dll")))
    {
      Console.WriteLine($"NOT ASSESSED: the game's assemblies are not at {client}");
      return 1;
    }
    string tmp = Path.Combine(Path.GetTempPath(), "compat-tests-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tmp);
    try { Run(client, tmp); }
    finally { try { Directory.Delete(tmp, true); } catch (Exception) { } }
    Console.WriteLine($"compat-tests: {passed}/{passed + failed} checks passed");
    return failed == 0 ? 0 : 1;
  }

  private static void Run(string client, string tmp)
  {
    Console.WriteLine("== the shims on the game's real 1.0.30 assemblies");
    string patched = Path.Combine(tmp, "patched");
    Directory.CreateDirectory(patched);
    foreach (var f in Directory.GetFiles(client, "*.dll")) File.Copy(f, Path.Combine(patched, Path.GetFileName(f)), true);
    var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(client);
    var rp = new ReaderParameters { AssemblyResolver = resolver };   // (writing resolves types of default values; the preloader has its own resolver over the game's folder)
    var sr = AssemblyDefinition.ReadAssembly(Path.Combine(client, "SoftReferenceableAssets.dll"), rp);
    var au = AssemblyDefinition.ReadAssembly(Path.Combine(client, "assembly_utils.dll"), rp);
    int srBefore = sr.MainModule.GetType("SoftReferenceableAssets.SoftReference`1").Methods.Count, auBefore = au.MainModule.GetType("BinarySearchDictionary`2").Methods.Count;
    var l1 = CompatShims.Apply(sr, true); var l2 = CompatShims.Apply(au, true);
    foreach (var l in l1.Concat(l2)) Console.WriteLine("    " + l);
    C(l1.Count == 1 && l1[0].Contains("get_Name added") && l2.Count == 1 && l2[0].Contains("SetValue added"), "both shims are added to the 1.0.30 assemblies");
    C(sr.MainModule.GetType("SoftReferenceableAssets.SoftReference`1").Methods.Count == srBefore + 1 && au.MainModule.GetType("BinarySearchDictionary`2").Methods.Count == auBefore + 1, "exactly one method each, nothing else changes");
    var shim = sr.MainModule.GetType("SoftReferenceableAssets.SoftReference`1").Methods.First(m => m.Name == "get_Name");
    var body = shim.Body.Instructions.Select(i => i.OpCode.Name + (i.Operand is MethodReference r ? " " + r.Name : "")).ToArray();
    C(body.SequenceEqual(["ldarg.0", "call get_name", "ret"]) && shim.IsPublic && shim.IsSpecialName && shim.ReturnType.FullName == "System.String", "get_Name is `this.get_name()`: " + string.Join("; ", body));
    sr.Write(Path.Combine(patched, "SoftReferenceableAssets.dll"));
    au.Write(Path.Combine(patched, "assembly_utils.dll"));
    C(CompatShims.Apply(sr, true).All(x => x.Contains("not needed")) && CompatShims.Apply(au, true).All(x => x.Contains("not needed")), "a second run adds nothing (the members are there)");

    Console.WriteLine("== the lab's mods, unpatched game against shimmed game");
    var mods = new (string Name, string Path, int Unpatched)[]
    {
      ("Expand World Data 1.80.0", Path.Combine(Libs.Replace("libs-Tools", "WastesWorldLab"), "pkgs/EWD-1.80.0/ExpandWorldData.dll"), 8),
      ("Expand World Data 1.81.0", Path.Combine(Libs.Replace("libs-Tools", "WastesWorldLab"), "pkgs/EWD-1.81.0/ExpandWorldData.dll"), 8),
      ("Expand World Size 1.46.0", Path.Combine(Libs.Replace("libs-Tools", "WastesWorldLab"), "pkgs/EWS-1.46.0/ExpandWorldSize.dll"), 0),
      ("Jotunn 2.30.2", Path.Combine(Libs.Replace("libs-Tools", "WastesWorldLab"), "pkgs/Jotunn-2.30.2/plugins/Jotunn.dll"), 1),
      ("Expand World Data 1.82.0 (built for 1.0.30: the shims change nothing for it)", Path.Combine(Libs, "1.0/thirdparty/expand-world-data-2026-11-25/ExpandWorldData-1.82.0/ExpandWorldData.dll"), 0),
      ("Upgrade World 1.88.0 (built for 1.0.30)", Path.Combine(Libs, "1.0/thirdparty/upgrade-world-2026-11-25/UpgradeWorld-1.88.0/UpgradeWorld.dll"), 0),
      ("Upgrade World 1.87.0", Path.Combine(Libs, "1.0/thirdparty/upgrade-world-2026-10-26/UpgradeWorld-1.87.0/UpgradeWorld.dll"), 8),
      ("TheWastes 0.0.1", Path.Combine(Libs.Replace("libs-Tools", "WastesWorldLab"), "work/win/valheim.old-1.0.21/BepInEx/plugins/MonkeyMagicMan-TheWastes/TheWastes/TheWastes.dll"), 1),
    };
    foreach (var (name, path, expected) in mods)
    {
      if (!File.Exists(path)) { Console.WriteLine($"  NOT ASSESSED {name}: {path} is not here"); continue; }
      var before = Scanner.Unresolved(path, client);
      var after = Scanner.Unresolved(path, patched);
      C(before.Count == expected, $"{name}: {before.Count} unresolved against the unpatched 1.0.30 game (expected {expected}: " + string.Join(", ", before.Select(b => b.Split("::")[^1].Split('(')[0]).Distinct()) + ")");
      C(after.Count == 0, $"{name}: {after.Count} unresolved against the shimmed game" + (after.Count > 0 ? ": " + after[0] : ""));
    }

    Console.WriteLine("== the New Dawn profiles (read only)");
    foreach (var profile in new[] { "New Dawn - EndUser", "New Dawn - Admin" })
    {
      string dir = Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", ".local/share/com.kesomannen.gale/valheim/profiles", profile, "BepInEx/plugins");
      if (!Directory.Exists(dir)) { Console.WriteLine($"  NOT ASSESSED {profile}: not on this machine"); continue; }
      int broken = 0, brokenAfter = 0, dlls = 0;
      foreach (var dll in Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories))
      {
        List<string> b, a;
        try { b = Scanner.Unresolved(dll, client, dirs: [Path.GetDirectoryName(dll)!]); a = Scanner.Unresolved(dll, patched, dirs: [Path.GetDirectoryName(dll)!]); }
        catch (Exception) { continue; }   // not a managed assembly
        dlls++;
        if (b.Count > 0) broken++;
        if (a.Count > 0) { brokenAfter++; Console.WriteLine($"    still broken after the shims: {Path.GetRelativePath(dir, dll)}: {a[0]}"); }
      }
      C(dlls > 0, $"{profile}: {dlls} managed DLLs scanned; {broken} had unresolved references against 1.0.30; {brokenAfter} still do with the shims (those need their authors)");
    }

    Console.WriteLine("== a game that still has the members is left alone");
    string old = Path.Combine(Libs, "OLD/GAME-SNAPSHOT-1.0.21-build26249040/client");
    if (File.Exists(Path.Combine(old, "SoftReferenceableAssets.dll")))
    {
      var osr = AssemblyDefinition.ReadAssembly(Path.Combine(old, "SoftReferenceableAssets.dll"));
      var oau = AssemblyDefinition.ReadAssembly(Path.Combine(old, "assembly_utils.dll"));
      int a1 = osr.MainModule.GetType("SoftReferenceableAssets.SoftReference`1").Methods.Count, a2 = oau.MainModule.GetType("BinarySearchDictionary`2").Methods.Count;
      var o1 = CompatShims.Apply(osr, true); var o2 = CompatShims.Apply(oau, true);
      C(o1[0].Contains("not needed") && o2[0].Contains("not needed") && osr.MainModule.GetType("SoftReferenceableAssets.SoftReference`1").Methods.Count == a1 && oau.MainModule.GetType("BinarySearchDictionary`2").Methods.Count == a2,
        "the 1.0.21 assemblies (they have Name and SetValue): 'not needed', no method added");
    }
    else Console.WriteLine("  NOT ASSESSED: the 1.0.21 snapshot is not at " + old);
    var off = AssemblyDefinition.ReadAssembly(Path.Combine(client, "SoftReferenceableAssets.dll"));
    int offBefore = off.MainModule.GetType("SoftReferenceableAssets.SoftReference`1").Methods.Count;
    var offLines = CompatShims.Apply(off, false);
    C(offLines.Count == 1 && offLines[0].Contains("switch is off") && off.MainModule.GetType("SoftReferenceableAssets.SoftReference`1").Methods.Count == offBefore, "the switch off: nothing is added");
    var other = AssemblyDefinition.ReadAssembly(Path.Combine(client, "gui_framework.dll"));
    C(CompatShims.Apply(other, true).Count == 0, "any other assembly is ignored");

    Console.WriteLine("== the switch, read from the text of BetterContinents.cfg");
    C(CompatShims.SwitchOn(null) && CompatShims.SwitchOn("") && CompatShims.SwitchOn("[07 BetterContinents.Misc]\nSelected Preset = x\n"), "no file, an empty one, or no line: on");
    C(!CompatShims.SwitchOn("[x]\n## Mod comp\nMod Compatibility For Valheim 1.0.30 = false\n") && !CompatShims.SwitchOn("Mod Compatibility For Valheim 1.0.30=False\r\n"), "= false (any case, any spacing, CRLF): off");
    C(CompatShims.SwitchOn("Mod Compatibility For Valheim 1.0.30 = true\n") && CompatShims.SwitchOn("# Mod Compatibility For Valheim 1.0.30 = false\n"), "= true, or the line commented out: on");

    Console.WriteLine("== SetValue, run in the shimmed assembly_utils");
    SetValueTests(Path.Combine(patched, "assembly_utils.dll"));
  }

  // The 1.0.21 semantics, as a model: add or update; false only when the key was there with an equal value (object.Equals); the keys stay sorted.
  private static void SetValueTests(string path)
  {
    Assembly asm;
    try { asm = Assembly.LoadFrom(path); }
    catch (Exception e) { Console.WriteLine("  NOT ASSESSED: the shimmed assembly_utils cannot be loaded here (" + e.GetType().Name + ": " + e.Message + ")"); return; }
    var open = asm.GetType("BinarySearchDictionary`2")!;
    foreach (var (valueType, make) in new (Type, Func<Random, object?>)[] { (typeof(int), r => r.Next(5)), (typeof(string), r => r.Next(4) == 0 ? null : "v" + r.Next(5)), (typeof(float), r => (float)r.Next(4) * 0.5f) })
    {
      var type = open.MakeGenericType(typeof(int), valueType);
      var dict = Activator.CreateInstance(type)!;
      var setValue = type.GetMethod("SetValue")!;
      var model = new SortedDictionary<int, object?>();
      var rng = new Random(11);
      int wrong = 0, trues = 0, falses = 0;
      for (int i = 0; i < 3000; i++)
      {
        int key = rng.Next(60);
        var value = make(rng);
        bool expected = !(model.TryGetValue(key, out var old) && Equals(old, value));
        model[key] = value;
        bool got;
        try { got = (bool)setValue.Invoke(dict, [key, value])!; } catch (TargetInvocationException e) { Console.WriteLine("  threw " + e.InnerException); wrong++; continue; }
        if (got != expected) wrong++;
        if (got) trues++; else falses++;
      }
      // (the dictionary's own enumerator: its Keys and Values properties hand out the backing arrays, which can be longer than the content)
      var keys = new List<int>(); var values = new List<object?>();
      foreach (var pair in (System.Collections.IEnumerable)dict)
      {
        var pt = pair.GetType();
        keys.Add((int)pt.GetProperty("Key")!.GetValue(pair)!);
        values.Add(pt.GetProperty("Value")!.GetValue(pair));
      }
      bool sameContent = keys.SequenceEqual(model.Keys) && values.Zip(model.Values, Equals).All(x => x);
      if (wrong > 0 || !sameContent) Console.WriteLine($"    diagnostics: wrong answers {wrong}; keys equal {keys.SequenceEqual(model.Keys)} ({keys.Count} vs {model.Count}); first keys {string.Join(",", keys.Take(8))} / {string.Join(",", model.Keys.Take(8))}; values equal {values.Zip(model.Values, Equals).Count(x => x)} of {values.Count}");
      C(wrong == 0 && sameContent && trues > 0 && falses > 0, $"BinarySearchDictionary<int,{valueType.Name}>.SetValue: 3000 random calls ({trues} true, {falses} false) answer and leave the content as the 1.0.21 one did; keys sorted and {keys.Count} entries");
    }
  }
}

// What ModCompatScan does, in process: the member references of a DLL that point into the game and do not resolve.
internal static class Scanner
{
  private static readonly string[] Game = ["assembly_valheim", "assembly_utils", "SoftReferenceableAssets", "gui_framework", "assembly_guiutils", "Splatform", "com.rlabrecque.steamworks.net", "steamworks.net", "assembly_postprocessing"];

  public static List<string> Unresolved(string dll, string libs, string[]? dirs = null)
  {
    var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(libs);
    foreach (var d in dirs ?? [Path.GetDirectoryName(dll)!]) resolver.AddSearchDirectory(d);
    using var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver });
    var found = new SortedSet<string>();
    foreach (var type in module.GetTypes())
      foreach (var method in type.Methods.Where(m => m.HasBody))
        foreach (var ins in method.Body.Instructions)
        {
          if (ins.Operand is not MemberReference mr || mr is TypeReference || (mr is not MethodReference && mr is not FieldReference)) continue;
          var decl = mr.DeclaringType;
          if (decl == null || decl.IsArray) continue;
          var scope = (decl is GenericInstanceType g ? g.ElementType : decl).Scope?.Name?.Replace(".dll", "") ?? "";
          if (!Game.Contains(scope) && !scope.StartsWith("UnityEngine", StringComparison.Ordinal)) continue;
          bool ok;
          try { ok = mr is MethodReference m ? m.Resolve() != null : ((FieldReference)mr).Resolve() != null; } catch (Exception) { ok = false; }
          if (!ok) found.Add(mr.FullName + "  (in " + type.FullName + "::" + method.Name + ")");
        }
    return found.GroupBy(f => f.Split("  (in ")[0]).Select(g => g.Key + "  (" + g.Count() + " method(s))").ToList();
  }
}
