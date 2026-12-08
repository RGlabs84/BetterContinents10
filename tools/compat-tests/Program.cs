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

    ClaimTests(client, patched, rp);
  }

  // ---- 0.12.0: the early claim on the snow paint's and the weather's ring questions (patcher/PoleClaimPatch.cs), on the game's real assembly ----------------------------

  private static int Calls(MethodDefinition method, string type, string name) =>
    method.Body.Instructions.Count(i => i.Operand is MethodReference r && r.Name == name && r.DeclaringType.FullName == type);

  private static void ClaimTests(string client, string patched, ReaderParameters rp)
  {
    Console.WriteLine("== the early claim: TerrainComp.PaintCleared, EnvMan.UpdateEnvironment and EnvMan.GetBiome in the game's real assembly_valheim");
    string game = Path.Combine(client, "assembly_valheim.dll");
    var asm = AssemblyDefinition.ReadAssembly(game, rp);
    MethodDefinition M(AssemblyDefinition a, string type, string name) => a.MainModule.GetType(type).Methods.Single(m => m.Name == name);
    var sites = new[] { ("TerrainComp", "PaintCleared", false), ("EnvMan", "UpdateEnvironment", true), ("EnvMan", "GetBiome", true) };
    C(sites.All(s => Calls(M(asm, s.Item1, s.Item2), "WorldGenerator", "IsDeepnorth") == 1 && Calls(M(asm, s.Item1, s.Item2), "WorldGenerator", "IsAshlands") == (s.Item3 ? 1 : 0)),
      "the game: one IsDeepnorth call in each of the three methods, and one IsAshlands call in each of EnvMan's two");
    var sizes = asm.MainModule.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody).ToDictionary(m => m.FullName, m => m.Body.Instructions.Count);
    int types = asm.MainModule.Types.Count;

    var offLines = PoleClaimPatch.Apply(asm, false);
    C(offLines.Count == 1 && offLines[0].Contains("switch '" + PoleClaimPatch.SwitchName + "' is off") && asm.MainModule.GetType(PoleClaimPatch.HookType) == null && asm.MainModule.Types.Count == types,
      "the switch off: it says three call sites could be claimed, and changes nothing");

    var lines = PoleClaimPatch.Apply(asm, true);
    foreach (var l in lines) Console.WriteLine("    " + l);
    var hook = asm.MainModule.GetType(PoleClaimPatch.HookType);
    C(hook != null && PoleClaimPatch.Claimed == 7 && lines.Count == 4 && lines.Count(l => l.Contains(": claimed")) == 3, "the switch on: BetterContinentsClaims is added, and all three call sites are claimed");
    if (hook == null) return;
    var fSites = hook.Fields.FirstOrDefault(f => f.Name == "Sites"); var fVersion = hook.Fields.FirstOrDefault(f => f.Name == "Version");
    var fStretch = hook.Fields.FirstOrDefault(f => f.Name == "Stretch"); var fAsksZ = hook.Fields.FirstOrDefault(f => f.Name == "WeatherAsksZ");
    C(fSites is { IsLiteral: true, IsPublic: true } && (int)fSites.Constant == 7 && fVersion is { IsLiteral: true } && (int)fVersion.Constant == 1
      && fStretch is { IsStatic: true, IsPublic: true, IsLiteral: false } && fStretch.FieldType.FullName == "System.Single" && fAsksZ is { IsStatic: true, IsPublic: true } && fAsksZ.FieldType.FullName == "System.Boolean",
      "its contract with the plugin: const int Version = 1, const int Sites = 7, static float Stretch, static bool WeatherAsksZ, all public");
    C(hook.IsPublic && hook.IsAbstract && hook.IsSealed && hook.Methods.Count == 3 && hook.Methods.All(m => m.IsPublic && m.IsStatic && m.ReturnType.FullName == "System.Boolean")
      && hook.Methods.Single(m => m.Name == "PaintIsDeepnorth").Parameters.Count == 2 && hook.Methods.Single(m => m.Name == "WeatherIsAshlands").Parameters.Count == 2 && hook.Methods.Single(m => m.Name == "WeatherIsDeepnorth").Parameters.Count == 3,
      "a public static class with three hooks: PaintIsDeepnorth(x, z), WeatherIsAshlands(x, z), WeatherIsDeepnorth(x, y, z)");
    foreach (var (type, name, weather) in sites)
    {
      var m = M(asm, type, name);
      bool noGameCalls = Calls(m, "WorldGenerator", "IsDeepnorth") == 0 && Calls(m, "WorldGenerator", "IsAshlands") == 0;
      if (!weather)
        C(noGameCalls && Calls(m, PoleClaimPatch.HookType, "PaintIsDeepnorth") == 1 && m.Body.Instructions.Count == sizes[m.FullName],
          $"{type}.{name}: no call of WorldGenerator.IsDeepnorth is left for a transpiler to find; it asks the hook; the method has as many instructions as before");
      else
      {
        var call = m.Body.Instructions.Single(i => i.Operand is MethodReference r && r.Name == "WeatherIsDeepnorth");
        var z = call.Previous; var again = z.Previous; var y = again.Previous; var first = y.Previous;
        bool shape = z.OpCode == OpCodes.Ldfld && ((FieldReference)z.Operand).Name == "z" && y.OpCode == OpCodes.Ldfld && ((FieldReference)y.Operand).Name == "y"
          && again.OpCode == first.OpCode && Equals(again.Operand, first.Operand) && ((FieldReference)z.Operand).DeclaringType.FullName == "UnityEngine.Vector3";
        C(noGameCalls && Calls(m, PoleClaimPatch.HookType, "WeatherIsAshlands") == 1 && shape && m.Body.Instructions.Count == sizes[m.FullName] + 2,
          $"{type}.{name}: no call of IsAshlands or IsDeepnorth is left; the hooks are asked, IsDeepnorth's with the camera's z added (the same local, its field z: two instructions more)");
        C(m.Body.Instructions.All(i => i.OpCode.OperandType != OperandType.ShortInlineBrTarget), $"{type}.{name}: every branch is in its long form (two instructions were added between some of them)");
      }
    }
    int moved = asm.MainModule.GetTypes().Where(t => t.Name != PoleClaimPatch.HookType).SelectMany(t => t.Methods).Where(m => m.HasBody)
      .Count(m => !sizes.TryGetValue(m.FullName, out int n) || (n != m.Body.Instructions.Count && !(m.DeclaringType.Name == "EnvMan" && (m.Name == "UpdateEnvironment" || m.Name == "GetBiome"))));
    C(moved == 0 && asm.MainModule.Types.Count == types + 1, $"nothing else in the game's assembly changed: {sizes.Count:N0} method bodies have the instruction counts they had, one type was added");
    var second = PoleClaimPatch.Apply(asm, true);
    C(second.Count == 1 && second[0].Contains("already") && asm.MainModule.Types.Count == types + 1, "a second run adds nothing");

    string file = Path.Combine(patched, "assembly_valheim.dll");
    asm.Write(file);
    var back = AssemblyDefinition.ReadAssembly(file, rp);
    C(back.MainModule.GetType(PoleClaimPatch.HookType) != null && back.MainModule.Types.Count == types + 1, $"the claimed assembly is written and read back ({new FileInfo(file).Length:N0} bytes; the game's file is {new FileInfo(game).Length:N0})");

    Console.WriteLine("== the early claim, when the game's code is not what it was written for");
    var changed = AssemblyDefinition.ReadAssembly(game, rp);
    var paint = M(changed, "TerrainComp", "PaintCleared");
    var isAshlands = changed.MainModule.GetType("WorldGenerator").Methods.Single(m => m.Name == "IsAshlands" && m.Parameters.Count == 2);
    paint.Body.Instructions.Single(i => i.Operand is MethodReference r && r.Name == "IsDeepnorth").Operand = isAshlands;
    var update = M(changed, "EnvMan", "UpdateEnvironment");
    var deepCall = update.Body.Instructions.Single(i => i.Operand is MethodReference r && r.Name == "IsDeepnorth");
    deepCall.Previous.Operand = new FieldReference("x", ((FieldReference)deepCall.Previous.Operand).FieldType, ((FieldReference)deepCall.Previous.Operand).DeclaringType);
    var partial = PoleClaimPatch.Apply(changed, true);
    foreach (var l in partial) Console.WriteLine("    " + l);
    C(PoleClaimPatch.Claimed == 4 && partial.Count(l => l.Contains("left alone")) == 2 && Calls(update, "WorldGenerator", "IsAshlands") == 1 && Calls(paint, PoleClaimPatch.HookType, "PaintIsDeepnorth") == 0
      && (int)changed.MainModule.GetType(PoleClaimPatch.HookType).Fields.Single(f => f.Name == "Sites").Constant == 4,
      "a method whose calls are not the ones expected is left exactly as it is and said (here two of three); Sites says which were taken (4: GetBiome), so the plugin's transpiler takes the others");
    var other = AssemblyDefinition.ReadAssembly(Path.Combine(client, "gui_framework.dll"), rp);
    C(PoleClaimPatch.Apply(other, true).Count == 0, "any other assembly is ignored");
    string server = Path.Combine(Libs, "1.0/server/assembly_valheim.dll");
    if (File.Exists(server))
    {
      var serverResolver = new DefaultAssemblyResolver();
      serverResolver.AddSearchDirectory(Path.GetDirectoryName(server)!);
      serverResolver.AddSearchDirectory(client);
      var srv = AssemblyDefinition.ReadAssembly(server, new ReaderParameters { AssemblyResolver = serverResolver });
      var srvLines = PoleClaimPatch.Apply(srv, true);
      C(PoleClaimPatch.Claimed == 7 && srvLines.Count(l => l.Contains(": claimed")) == 3, "the dedicated server's assembly (the Linux build the realms run): all three call sites are claimed too");
    }
    else Console.WriteLine("  NOT ASSESSED: the dedicated server's assembly is not at " + server);

    Console.WriteLine("== the claim's switch, read from the text of BetterContinents.cfg");
    C(PoleClaimPatch.SwitchOn(null) && PoleClaimPatch.SwitchOn("Mod Compatibility For Valheim 1.0.30 = false\n") && !PoleClaimPatch.SwitchOn("[07 BetterContinents.Misc]\nClaim Pole Fixes Early = false\n") && PoleClaimPatch.SwitchOn("Claim Pole Fixes Early = true\n")
      && !CompatShims.SwitchOn("Mod Compatibility For Valheim 1.0.30 = false\nClaim Pole Fixes Early = true\n"),
      "'Claim Pole Fixes Early = false' turns the claim off and nothing else; the two switches do not read each other's line");

    Console.WriteLine("== the hooks, run in the claimed assembly_valheim");
    HookTests(file);
  }

  private static void HookTests(string path)
  {
    Assembly asm;
    try { asm = Assembly.LoadFrom(path); }
    catch (Exception e) { Console.WriteLine("  NOT ASSESSED: the claimed assembly_valheim cannot be loaded here (" + e.GetType().Name + ": " + e.Message + ")"); return; }
    try
    {
      var hook = asm.GetType(PoleClaimPatch.HookType)!;
      var generator = asm.GetType("WorldGenerator")!;
      var stretch = hook.GetField("Stretch")!; var asksZ = hook.GetField("WeatherAsksZ")!;
      bool Paint(float x, float z) => (bool)hook.GetMethod("PaintIsDeepnorth")!.Invoke(null, [x, z])!;
      bool Ash(float x, float z) => (bool)hook.GetMethod("WeatherIsAshlands")!.Invoke(null, [x, z])!;
      bool Deep(float x, float y, float z) => (bool)hook.GetMethod("WeatherIsDeepnorth")!.Invoke(null, [x, y, z])!;
      bool GameDeep(float x, float z) => (bool)generator.GetMethod("IsDeepnorth")!.Invoke(null, [x, z])!;
      bool GameAsh(float x, float z) => (bool)generator.GetMethod("IsAshlands")!.Invoke(null, [x, z])!;
      C((float)stretch.GetValue(null)! == 0f && !(bool)asksZ.GetValue(null)! && (int)hook.GetField("Sites")!.GetRawConstantValue()! == 7, "at rest: Stretch 0, WeatherAsksZ false; Sites reads 7");
      int differ = 0, points = 0;
      void Sweep(float s)
      {
        for (float x = -21000f; x <= 21000f; x += 1700f)
          for (float z = -21000f; z <= 21000f; z += 1300f)
          {
            points++;
            float d = s > 0f && s != 1f && !float.IsNaN(s) ? s : 1f;
            if (Paint(x, z) != GameDeep(x / d, z / d) || Ash(x, z) != GameAsh(x / d, z / d) || Deep(x, 37f, z) != (d != 1f ? GameDeep(x / d, z / d) : GameDeep(x, (bool)asksZ.GetValue(null)! ? z : 37f))) differ++;
          }
      }
      foreach (float s in new[] { 0f, 1f, float.NaN, -3f })
      {
        stretch.SetValue(null, s);
        Sweep(s);
      }
      C(differ == 0, $"at rest, at stretch 1, and for a stretch that is not a number or is negative: every hook answers exactly as the game's own call ({points - differ:N0} of {points:N0} answers)");
      differ = points = 0;
      stretch.SetValue(null, 2f);
      Sweep(2f);
      C(differ == 0 && !Paint(0f, 15900f) && Paint(0f, 16100f) && !Ash(0f, -15900f) && Ash(0f, -16100f) && GameDeep(0f, 8100f),
        $"stretch 2: the questions are asked at the position divided by 2 ({points - differ:N0} of {points:N0}); the Deep North begins at z = +16,000 m, the Ashlands at -16,000 m");
      stretch.SetValue(null, 0f);
      bool heightAsked = Deep(0f, 30f, 12500f) == GameDeep(0f, 30f) && !Deep(0f, 30f, 12500f);
      asksZ.SetValue(null, true);
      bool zAsked = Deep(0f, 30f, 12500f) == GameDeep(0f, 12500f) && Deep(0f, 30f, 12500f);
      asksZ.SetValue(null, false);
      C(heightAsked && zAsked, "the weather's Deep North: at (x, camera height) as the game asks it, and at (x, z) when WeatherAsksZ is set");
    }
    catch (Exception e)
    {
      C(false, "the hooks could not be run: " + (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message);
    }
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
