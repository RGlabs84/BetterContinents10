// Added by Wubarrk on 2026-12-07 for Better Continents 0.12.0: every place Better Continents and another mod fix the same thing, run with the REAL other mod in both orders.
// SPDX-License-Identifier: MIT
//
// Expand World Size 1.47.0 and Expand World Data 1.86.0 (libs-Tools/1.0/thirdparty/expand-world-2026-12-07: the files New Dawn and Blood Fury run) are loaded from a rewritten copy:
// their CodeMatcher calls use the names of BepInEx's HarmonyX (MatchForward, MatchBack), which the Lib.Harmony these tests run on spells differently, so those calls go to
// ConflictStubs, which does the same with Lib.Harmony's; Expand World Size's Configuration.WorldStretch (a bound config entry in the game) answers ConflictStubs.EwsStretch; and
// Shader.PropertyToID (the engine's) answers 0. Nothing else of theirs is changed: the patch methods that run here are their own code.
//
// What cannot run outside the game is not run: TerrainComp.PaintCleared, EnvMan's two methods and GetAshlandsHeight call the engine, so .NET cannot compile them here and Harmony
// cannot swap them in. For those, each mod's transpiler is put in the order HARMONY'S OWN SORTER gives (PatchFunctions.GetSortedPatchMethods, with the priorities and "before"
// names each patch really has, registered in either order) and run on the game's instructions; the result is read. The pure functions (IsAshlands, IsDeepnorth, the gaps, the
// ocean gradient, the wave fade) are patched for real, in either order, and CALLED.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using BepInEx.Logging;
using BetterContinents;
using HarmonyLib;
using UnityEngine;
using BC = BetterContinents.BetterContinents;

namespace UpgradeTests;

// Public: the rewritten mods call these.
public static class ConflictStubs
{
  public static float EwsStretch = 2f;
  public static float Stretch() => EwsStretch;
  public static int PropertyToID(string name) => 0;
  public static CodeMatcher MatchForward(CodeMatcher self, bool useEnd, CodeMatch[] matches) => useEnd ? self.MatchEndForward(matches) : self.MatchStartForward(matches);
  public static CodeMatcher MatchBack(CodeMatcher self, bool useEnd, CodeMatch[] matches) => useEnd ? self.MatchEndBackwards(matches) : self.MatchStartBackwards(matches);
}

// A stand-in for the class the early patcher adds to the game's assembly (PoleClaims reads it by these names).
public static class FakeClaims
{
  public const int Sites = 5;   // PaintCleared and GetBiome, not UpdateEnvironment
  public static float Stretch;
  public static bool WeatherAsksZ;
}

internal static partial class Program
{
  static string LibsHere()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
    {
      var candidate = Path.Combine(dir.FullName, "libs-Tools");
      if (Directory.Exists(Path.Combine(candidate, "1.0")))
        return candidate;
    }
    return LinuxLibs;
  }

  sealed class ConflictResolver(string[] dirs) : Mono.Cecil.IAssemblyResolver
  {
    readonly Dictionary<string, Mono.Cecil.AssemblyDefinition> cache = [];
    public Mono.Cecil.AssemblyDefinition Resolve(Mono.Cecil.AssemblyNameReference name) => Resolve(name, new Mono.Cecil.ReaderParameters());
    public Mono.Cecil.AssemblyDefinition Resolve(Mono.Cecil.AssemblyNameReference name, Mono.Cecil.ReaderParameters parameters)
    {
      if (cache.TryGetValue(name.Name, out var found))
        return found;
      var file = dirs.Select(d => Path.Combine(d, name.Name + ".dll")).FirstOrDefault(File.Exists) ?? typeof(object).Assembly.Location;
      return cache[name.Name] = Mono.Cecil.AssemblyDefinition.ReadAssembly(file, new Mono.Cecil.ReaderParameters { AssemblyResolver = this });
    }
    public void Dispose() { }
  }

  static int rivalRewrites;

  // The other mod's DLL with the three kinds of call named above pointed at ConflictStubs, loaded from a file of its own.
  static Assembly LoadRival(string path, string[] dirs, string asName)
  {
    var module = Mono.Cecil.ModuleDefinition.ReadModule(path, new Mono.Cecil.ReaderParameters { AssemblyResolver = new ConflictResolver(dirs) });
    foreach (var type in module.GetTypes())
      foreach (var method in type.Methods.Where(m => m.HasBody))
        foreach (var il in method.Body.Instructions)
        {
          if (il.Operand is not Mono.Cecil.MethodReference call)
            continue;
          string stub = call.DeclaringType.FullName == "HarmonyLib.CodeMatcher" && call.Parameters.Count == 2 && (call.Name == "MatchForward" || call.Name == "MatchBack") ? call.Name
            : call.DeclaringType.FullName == "ExpandWorldSize.Configuration" && call.Name == "get_WorldStretch" ? nameof(ConflictStubs.Stretch)
            : call.DeclaringType.FullName == "UnityEngine.Shader" && call.Name == "PropertyToID" && call.Parameters.Count == 1 ? nameof(ConflictStubs.PropertyToID)
            : null;
          if (stub == null)
            continue;
          il.OpCode = Mono.Cecil.Cil.OpCodes.Call;
          il.Operand = module.ImportReference(typeof(ConflictStubs).GetMethod(stub)!);
          rivalRewrites++;
        }
    var folder = Directory.CreateTempSubdirectory("bc-conflict-");
    AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { folder.Delete(true); } catch { } };
    var file = Path.Combine(folder.FullName, asName);
    module.Write(file);
    return AssemblyLoadContext.Default.LoadFromAssemblyPath(file);
  }

  static readonly List<string> RivalLog = [];

  static void HearRival(Assembly assembly, string name)
  {
    var source = new ManualLogSource(name);
    source.LogEvent += (_, e) => { lock (RivalLog) RivalLog.Add($"[{e.Level}:{name}] {e.Data}"); };
    assembly.GetType("Service.Log")!.GetField("Logger", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, source);
  }

  // ---- what a mod's patches come to on a method that cannot be patched here: Harmony's own order --------------------------------------------------------

  // The transpilers in the order Harmony runs them, whichever index (the order they were registered in) each has.
  static List<MethodInfo> HarmonyOrder(MethodBase original, params (HarmonyMethod Method, string Owner, int Index)[] patches)
  {
    var sorter = typeof(Harmony).Assembly.GetType("HarmonyLib.PatchFunctions")?.GetMethod("GetSortedPatchMethods", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
    if (sorter == null)
      throw new InvalidOperationException("HarmonyLib.PatchFunctions.GetSortedPatchMethods is not in this Harmony");
    var array = patches.Select(p => new Patch(p.Method, p.Index, p.Owner)).ToArray();
    return (List<MethodInfo>)sorter.Invoke(null, [original, array, false])!;
  }

  static List<CodeInstruction> RunChain(MethodBase original, List<MethodInfo> order)
  {
    IEnumerable<CodeInstruction> code = PatchProcessor.GetOriginalInstructions(original).Select(i => new CodeInstruction(i)).ToList();
    foreach (var transpiler in order)
      code = ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, [code])!).ToList();
    return code.ToList();
  }

  static object Call(MethodInfo method, object instance, params object[] args) => method.Invoke(instance, args);

  // The points that matter for a ring: 360 directions, eight distances either side of its edge (the wobble moves the edge by up to its own size).
  static IEnumerable<(float X, float Z)> RingPoints(double centreZ, double radius)
  {
    for (int a = 0; a < 360; a++)
      foreach (double off in new[] { -330.0, -170.0, -70.0, -15.0, 15.0, 70.0, 170.0, 330.0 })
      {
        double angle = (a + 0.31) * Math.PI / 180.0, d = radius + off;
        yield return ((float)(d * Math.Sin(angle)), (float)(centreZ + d * Math.Cos(angle)));
      }
  }

  static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;
  static double Smooth(double v) { v = Clamp01(v); return v * v * (3.0 - 2.0 * v); }

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Conflicts(string work)
  {
    string libs = LibsHere();
    string folder = Path.Combine(libs, "1.0", "thirdparty", "expand-world-2026-12-07");
    string ewsPath = Path.Combine(folder, "ExpandWorldSize-1.47.0.dll"), ewdPath = Path.Combine(folder, "ExpandWorldData-1.86.0.dll");
    Section("the other mods: Expand World Size 1.47.0 and Expand World Data 1.86.0, their own patch code");
    if (!File.Exists(ewsPath) || !File.Exists(ewdPath))
    {
      C(false, "NOT ASSESSED -> FAIL: the two DLLs are not in " + folder);
      return;
    }
    string[] dirs = [AppContext.BaseDirectory, Path.Combine(libs, "1.0", "client"), libs, Path.Combine(libs, "BepInEx", "core")];
    AssemblyLoadContext.Default.Resolving += (context, name) =>
    {
      foreach (var dir in dirs)
      {
        var path = Path.Combine(dir, name.Name + ".dll");
        if (File.Exists(path))
          return context.LoadFromAssemblyPath(Path.GetFullPath(path));
      }
      return null;
    };
    Assembly ews, ewd;
    try
    {
      ews = LoadRival(ewsPath, dirs, "ExpandWorldSize.dll");
      ewd = LoadRival(ewdPath, dirs, "ExpandWorldData.dll");
      HearRival(ews, "Expand World Size");
      HearRival(ewd, "Expand World Data");
    }
    catch (Exception e)
    {
      C(false, $"NOT ASSESSED -> FAIL: the two DLLs could not be loaded ({e.GetType().Name}: {e.Message})");
      return;
    }
    var stretchType = ews.GetType("ExpandWorldSize.Stretch")!;
    var ewdRings = ewd.GetType("Common.PoleRingPatches")!;
    // Their assembly versions say 1.0.0.0; the release is the version of their [BepInPlugin] (read from the file as it ships), and the file is the one the realms run (md5).
    string PluginVersion(string path)
    {
      using var module = Mono.Cecil.ModuleDefinition.ReadModule(path);
      foreach (var type in module.Types)
        foreach (var attribute in type.CustomAttributes)
          if (attribute.AttributeType.Name == "BepInPlugin" && attribute.ConstructorArguments.Count == 3)
            return attribute.ConstructorArguments[2].Value as string ?? "";
      return "";
    }
    string Md5(string path) { using var md5 = System.Security.Cryptography.MD5.Create(); return Convert.ToHexString(md5.ComputeHash(File.ReadAllBytes(path))).ToLowerInvariant().Substring(0, 8); }
    C(PluginVersion(ewsPath) == "1.47" && PluginVersion(ewdPath) == "1.86" && Md5(ewsPath) == "28bfdea0" && Md5(ewdPath) == "eeee59e9",
      $"loaded: Expand World Size {PluginVersion(ewsPath)} (md5 {Md5(ewsPath)}) and Expand World Data {PluginVersion(ewdPath)} (md5 {Md5(ewdPath)}), the files the realms run ({rivalRewrites} calls pointed at the stand-ins)");
    C(stretchType.GetMethod("TranspilerPaintCleared") != null && stretchType.GetMethod("DeepNorthWaveFade") != null && stretchType.GetMethod("StretchIsAshlandsDeepNorthTranspiler") != null && ewdRings.GetMethod("AshlandsWobble") != null,
      "they carry the copies: Stretch.TranspilerPaintCleared, Stretch.DeepNorthWaveFade, Stretch.StretchIsAshlandsDeepNorthTranspiler, Common.PoleRingPatches.AshlandsWobble");

    var savedHarmony = BC.HarmonyInstance;
    var savedSettings = BC.Settings;
    var savedStretchSource = PoleFixes.StretchSource;
    bool savedInWorld = PoleFixes.InWorld;
    var bc = new Harmony("BetterContinents.Harmony");
    var ewsHarmony = new Harmony(EWS.GUID);
    var ewdHarmony = new Harmony(EWD.GUID);
    var old = new Harmony("bc-0.11.2-stand-in");
    BC.HarmonyInstance = bc;
    try
    {
      CallSites(stretchType);
      CalmSea(stretchType, bc, ewsHarmony, old);
      Rings(ewd, ewdRings, bc, ewdHarmony);
      OwnersAndApi(stretchType, bc, ewsHarmony, ewd, ewdRings, ewdHarmony);
      ForeignSwap(ewd, bc);
      EarlyClaimReader();
      Overrides();
    }
    catch (Exception e)
    {
      C(false, $"the conflict checks stopped: {e.GetType().Name}: {(e.InnerException ?? e).Message}\n{(e.InnerException ?? e).StackTrace}");
    }
    finally
    {
      try { PoleFixes.Set(false, 1f); BC.UpdateTogglesNamed("DeepNorthWaveFade, stretched ring"); } catch { }
      try { WorldSizeHelper.PatchRings(bc, false, 1.0); } catch { }
      foreach (var h in new[] { bc, ewsHarmony, ewdHarmony, old })
        try { h.UnpatchAll(h.Id); } catch { }
      BC.HarmonyInstance = savedHarmony;
      BC.Settings = savedSettings;
      PoleFixes.StretchSource = savedStretchSource;
      PoleFixes.InWorld = savedInWorld;
      BC.ExpandWorldSizeGeometry = null;
      PoleClaims.TypeSource = null;
      PoleClaims.ResetForTest();
      PoleOwners.ResetForTest();
      ForeignPoleSwaps.Source = null;
      ForeignPoleSwaps.ResetForTest();
      PoleShaderOverrides.ResetForTest();
      EWS.HasOwnPoleFixes = false;
    }
  }

  // ---- 'Allow Pole Shader Overrides': another mod says where the looks go, if the server lets it ---------------------------------------------------------------

  static void Overrides()
  {
    Section("the override switch: WorldRegionShader.API.SetRingScale / SetRegionSource are honoured only while 'Allow Pole Shader Overrides' is on (one of the settings the server owns)");
    PoleShaderOverrides.ResetForTest();
    PoleFixes.InWorld = true;
    PoleFixes.StretchSource = () => 2f;
    BC.Settings = BC.BetterContinentsSettings.Disabled();
    PoleFixes.Refresh(BC.Settings);
    var synced = SettingsSchema.Synced.Select(x => x.Key).ToList();
    C(synced.SequenceEqual(["Fix Poles On Stretched Worlds", "Pole Shader Swap (experimental)", "Pole Shader Regions", "Allow Pole Shader Overrides", "Built-in Wastes Rule", "Hud", "Allow Export", "Largest Size", "Lakes On Map"])
      && SettingsSchema.Synced.All(x => x.Scope == SettingScope.Live) && WorldApi.ServerOwnedSettings.SequenceEqual(synced),
      $"the nine settings the server owns (ServerSync), and WorldApi.ServerOwnedSettings names them: {string.Join(", ", synced)}");
    C(BcSync.Floor == "0.12.0" && WorldApi.MinimumVersion == "0.12.0" && WorldApi.ModVersion == BetterContinents.ModInfo.Version && SettingsSchema.LockConfiguration.Default && !SettingsSchema.PoleShaderOverride.Default
      && !WorldApi.SettingsLocked && !WorldApi.SettingsFromServer,
      "the floor is 0.12.0; 'Lock Configuration' is on by default and 'Allow Pole Shader Overrides' off; with no server sync running (this suite) nothing is locked and nothing is the server's");
    bool on = false;
    PoleShaderOverrides.AllowedSource = () => on;
    C(!WorldRegionShader.API.OverridesAllowed && PoleFixes.ShaderScale == 2f && !PoleFixes.ShaderRegions, "off (the default): Better Continents decides (here the stretch, 2, and no regions)");
    bool inForce = WorldRegionShader.API.SetRingScale("some.mod", 3f);
    C(!inForce && PoleFixes.ShaderScale == 2f && LogHandler.Lines.Any(l => l.Contains("Pole shader override: some.mod asks") && l.Contains("Kept, not applied")),
      "off: SetRingScale answers false and changes nothing; the log names the mod and says the request is kept");
    on = true;
    C(WorldRegionShader.API.OverridesAllowed && PoleFixes.ShaderScale == 3f && !PoleFixes.ShaderScaleIsLayout, "switched on: the request that was kept applies (the looks' rings at 3 times the game's)");
    C(WorldRegionShader.API.SetRingScale("other.mod", 4f) && PoleFixes.ShaderScale == 4f && !WorldRegionShader.API.SetRingScale("other.mod", 1f) && PoleFixes.ShaderScale == 3f,
      "a second mod's scale counts while it stands (the last caller's), and withdrawing it (scale 1) gives the first one back");
    Func<float, float, int> north = (x, z) => z > 1000f ? WorldRegionShader.API.RegionDeepNorth : WorldRegionShader.API.RegionNone;
    Func<float, float, int> south = (x, z) => z < -1000f ? WorldRegionShader.API.RegionAshlands : WorldRegionShader.API.RegionNone;
    C(WorldRegionShader.API.SetRegionSource("some.mod", north, 0) && PoleFixes.ShaderRegions
      && PoleShaderRegions.LookAt(0f, 2000f) == PoleShaderRegions.Look.Deep && PoleShaderRegions.LookAt(0f, -2000f) == PoleShaderRegions.Look.None,
      "a region source: the looks go by region (a source wins over a ring scale), asked of the mod's function at the real position");
    C(WorldRegionShader.API.SetRegionSource("other.mod", south, 5) && PoleShaderRegions.LookAt(0f, -2000f) == PoleShaderRegions.Look.Ash && PoleShaderRegions.LookAt(0f, 2000f) == PoleShaderRegions.Look.None,
      "of two sources the higher priority decides");
    C(!WorldRegionShader.API.SetRegionSource("other.mod", null, 0) && PoleShaderRegions.LookAt(0f, 2000f) == PoleShaderRegions.Look.Deep
      && !WorldRegionShader.API.SetRegionSource("some.mod", null, 0) && !PoleFixes.ShaderRegions,
      "null withdraws a source; with none left the world's own rules decide again (a plain stretched world: no regions)");
    C(PoleShaderSwap.ReloadAsked, "a change of what is in force asks the swap to give everything back and load again");
    PoleShaderSwap.ReloadAsked = false;
    WorldRegionShader.API.SetRingScale("some.mod", 3f);
    C(!PoleShaderSwap.ReloadAsked, "a request repeated unchanged asks for nothing");
    on = false;
    C(PoleFixes.ShaderScale == 2f && PoleShaderOverrides.Describe().Contains("not applied") && PoleShaderOverrides.Describe().Contains("some.mod"),
      "switched off again: Better Continents decides again, and the line of the pole shader swap says whose request is waiting");

    PoleShaderOverrides.ResetForTest();
    PoleFixes.InWorld = false;
    PoleFixes.Refresh(BC.Settings);
  }

  // ---- New Dawn: the snow paint and the weather (Expand World Size 1.47's transpilers, Better Continents' claims) ----------------------------------------------

  static void CallSites(Type stretchType)
  {
    var isDeep = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), [typeof(float), typeof(float)]);
    var isAsh = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), [typeof(float), typeof(float)]);
    var paintHelper = AccessTools.Method(typeof(PoleFixes), nameof(PoleFixes.IsDeepnorthAt));
    var ashHelper = AccessTools.Method(typeof(PoleFixes), nameof(PoleFixes.WeatherIsAshlands));
    var deepHelper = AccessTools.Method(typeof(BC.DeepNorthWeather), nameof(BC.DeepNorthWeather.IsDeepnorth));
    var claims = typeof(PoleFixes).Assembly.GetType("BetterContinents.PoleCallSiteClaims")!;
    int Divs(IEnumerable<CodeInstruction> code) => code.Count(i => i.opcode == OpCodes.Div);
    int Warned(int mark, string text) { lock (RivalLog) return RivalLog.Skip(mark).Count(l => l.Contains(text)); }
    ConflictStubs.EwsStretch = 2f;

    foreach (var (target, ours, theirs, weather) in new[]
    {
      (AccessTools.Method(typeof(TerrainComp), "PaintCleared"), "PaintCleared", "TranspilerPaintCleared", false),
      (AccessTools.Method(typeof(EnvMan), "UpdateEnvironment"), "UpdateEnvironment", "StretchIsAshlandsDeepNorthTranspiler", true),
      (AccessTools.Method(typeof(EnvMan), "GetBiome"), "GetBiome", "StretchIsAshlandsDeepNorthTranspiler", true),
    })
    {
      Section($"{target.DeclaringType!.Name}.{target.Name}: Better Continents' claim and Expand World Size 1.47's {theirs}, in the order Harmony gives them");
      var mine = new HarmonyMethod(claims.GetMethod(ours, BindingFlags.NonPublic | BindingFlags.Static)!);
      var rival = new HarmonyMethod(stretchType.GetMethod(theirs)!);
      C(mine.priority == Priority.First && mine.before != null && mine.before.Contains(EWS.GUID) && mine.before.Contains(EWD.GUID), $"the claim is declared Priority.First and before {EWS.GUID} and {EWD.GUID} (priority {mine.priority})");
      var stock = PatchProcessor.GetOriginalInstructions(target);
      int stockDivs = Divs(stock);

      // The other mod alone: its own fix works (this is what it does when Better Continents is not installed).
      int mark; lock (RivalLog) mark = RivalLog.Count;
      var alone = RunChain(target, HarmonyOrder(target, (rival, EWS.GUID, 0)));
      C(Divs(alone) == stockDivs + (weather ? 4 : 2) && Warned(mark, "Failed to find") == 0, $"control, Expand World Size alone: it divides the arguments itself ({Divs(alone) - stockDivs} divisions added, no warning)");

      foreach (bool rivalFirst in new[] { true, false })
      {
        string order = rivalFirst ? "Expand World Size registered first" : "Better Continents registered first";
        var sorted = HarmonyOrder(target, (rival, EWS.GUID, rivalFirst ? 0 : 1), (mine, bc0, rivalFirst ? 1 : 0));
        C(sorted.Count == 2 && sorted[0] == mine.method, $"{order}: Harmony runs Better Continents' transpiler first");
        lock (RivalLog) mark = RivalLog.Count;
        var final = RunChain(target, sorted);
        C(Divs(final) == stockDivs, $"{order}: no division is added to the method (the other mod divided nothing; Better Continents' helper divides, once)");
        if (!weather)
          C(final.Count(i => i.Calls(paintHelper)) == 1 && !final.Any(i => i.Calls(isDeep)), $"{order}: the one IsDeepnorth call asks PoleFixes.IsDeepnorthAt, and none is left");
        else
          C(final.Count(i => i.Calls(ashHelper)) == 1 && final.Count(i => i.Calls(deepHelper)) == 1 && !final.Any(i => i.Calls(isDeep) || i.Calls(isAsh)),
            $"{order}: IsAshlands and IsDeepnorth ask Better Continents' two helpers, and no call of the game's is left");
        C(Warned(mark, "Failed to find a call to") == (weather ? 2 : 1), $"{order}: Expand World Size says it found nothing to rewrite ({Warned(mark, "Failed to find a call to")} line(s): its own, expected)");
      }
    }
    C(PoleFixes.PaintCalls == 1 && PoleFixes.UpdateEnvironmentAshlands == 1 && PoleFixes.UpdateEnvironmentDeepnorth == 1 && PoleFixes.GetBiomeAshlands == 1 && PoleFixes.GetBiomeDeepnorth == 1,
      "the claims count what they took: 1 call in PaintCleared, 1 + 1 in each of EnvMan's two methods");
  }

  const string bc0 = "BetterContinents.Harmony";

  // ---- New Dawn: the calm sea that is felt (patched for real, and called) ----------------------------------------------------------------------------------------

  // Better Continents 0.11.2's prefix, as it was: it divided, and so did Expand World Size 1.47's.
  static void OldFadePrefix(ref float wx, ref float wy) => PoleFixes.DivideForFade(ref wx, ref wy, 2f);

  static void CalmSea(Type stretchType, Harmony bc, Harmony ewsHarmony, Harmony old)
  {
    Section("New Dawn's calm sea: WorldGenerator.DeepNorthWaveFade patched for real by both mods and called (stretch 2)");
    var fade = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.DeepNorthWaveFade), [typeof(float), typeof(float)]);
    var rival = new HarmonyMethod(stretchType.GetMethod("DeepNorthWaveFade")!);
    C(rival.priority == 500, $"Expand World Size's prefix is declared at priority {rival.priority}");
    ConflictStubs.EwsStretch = 2f;
    BC.Settings = BC.BetterContinentsSettings.Disabled();
    // The game's own answer at the stretched position, written out (the patched function is never asked for the expectation).
    double Game(float x, float z)
    {
      double wobble = (double)WorldGenerator.WorldAngle(x, z) * 100.0;
      return Clamp01((Math.Sqrt((double)x * x + ((double)z + 4000.0) * ((double)z + 4000.0)) - (12000.0 + wobble)) / 200.0);
    }
    double Felt(float x, float z) => (double)Call(fade, null, x, z);
    (int Differ, int Points) Grid()
    {
      int differ = 0, points = 0;
      for (float x = -21000f; x <= 21000f; x += 700f)
        for (float z = -21000f; z <= 21000f; z += 700f)
        {
          points++;
          if (Math.Abs(Felt(x, z) - Game(x / 2f, z / 2f)) > 1e-4) differ++;
        }
      return (differ, points);
    }
    void RivalOn() => ewsHarmony.CreateProcessor(fade).AddPrefix(rival).Patch();
    void MineOn() { PoleFixes.Set(true, 2f); BC.UpdateTogglesNamed("DeepNorthWaveFade, stretched ring"); }
    void AllOff()
    {
      PoleFixes.Set(false, 1f);
      BC.UpdateTogglesNamed("DeepNorthWaveFade, stretched ring");
      ewsHarmony.UnpatchAll(ewsHarmony.Id);
      old.UnpatchAll(old.Id);
    }

    C(Math.Abs(Felt(0f, 16300f) - 1.0) < 1e-6 && Math.Abs(Felt(0f, 8300f) - 1.0) < 1e-6, "unpatched: the game's calm sea begins at z = +8,000 m real (fade 1 at 8,300 and at 16,300)");

    // What New Dawn runs today: both divide.
    RivalOn();
    old.CreateProcessor(fade).AddPrefix(new HarmonyMethod(AccessTools.Method(typeof(Program), nameof(OldFadePrefix)))).Patch();
    var (bothDiffer, bothPoints) = Grid();
    C(Felt(0f, 16300f) == 0.0 && Felt(0f, 20900f) == 0.0 && bothDiffer > 0, $"control, 0.11.2 with Expand World Size 1.47 (both divide): no calm sea anywhere in the world (fade 0 at 16,300 and at 20,900 m; {bothDiffer:N0} of {bothPoints:N0} points wrong)");
    AllOff();

    RivalOn();
    var (aloneDiffer, _) = Grid();
    C(aloneDiffer == 0 && Math.Abs(Felt(0f, 16300f) - 0.75) < 1e-4, "control, Expand World Size 1.47 alone: its own fix is right (fade 0.75 at 16,300 m)");
    AllOff();

    foreach (bool rivalFirst in new[] { true, false })
    {
      string order = rivalFirst ? "Expand World Size patched first" : "Better Continents patched first";
      if (rivalFirst) { RivalOn(); MineOn(); } else { MineOn(); RivalOn(); }
      var info = Harmony.GetPatchInfo(fade);
      C(info.Prefixes.Count(p => p.owner == bc.Id) == 2 && info.Prefixes.Count(p => p.owner == EWS.GUID) == 1, $"{order}: the method carries Better Continents' two prefixes and Expand World Size's one");
      var (differ, points) = Grid();
      C(differ == 0, $"{order}: the felt fade is the game's at the position divided ONCE at {points - differ:N0} of {points:N0} points");
      C(Felt(0f, 8300f) == 0.0 && Math.Abs(Felt(0f, 16300f) - 0.75) < 1e-4 && Math.Abs(Felt(0f, 16500f) - 1.0) < 1e-6, $"{order}: fade 0 / 0.75 / 1 at z = 8,300 / 16,300 / 16,500 m real ({Felt(0f, 8300f):0.00} / {Felt(0f, 16300f):0.00} / {Felt(0f, 16500f):0.00})");
      AllOff();
    }

    MineOn();
    var (mineDiffer, minePoints) = Grid();
    C(mineDiffer == 0, $"Better Continents alone (Expand World Size before 1.47, or absent with a stretch read some other way): right at {minePoints - mineDiffer:N0} of {minePoints:N0} points");
    AllOff();
    C(Math.Abs(Felt(0f, 8300f) - 1.0) < 1e-6 && (Harmony.GetPatchInfo(fade)?.Prefixes.Count ?? 0) == 0, "all off again: the game's own answer, no prefix left on the method");
  }

  // ---- Blood Fury: the rings of a world Better Continents shapes (Expand World Data 1.86's ring patches) ------------------------------------------------------------

  static void Rings(Assembly ewd, Type ewdRings, Harmony bc, Harmony ewdHarmony)
  {
    Section("Blood Fury's rings: a world of 24,000 m laid out by Better Continents, with Expand World Data 1.86's ring patches (patched for real, and called)");
    const double ratio = 2.4;
    var floats = new[] { typeof(float), typeof(float) };
    var isAsh = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), floats);
    var isDeep = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), floats);
    var gradient = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetAshlandsOceanGradient), floats);
    var deepGap = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.CreateDeepNorthGap), floats);
    var ashGap = AccessTools.Method(typeof(WorldGenerator), "CreateAshlandsGap", floats);
    var fade = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.DeepNorthWaveFade), floats);
    var height = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetAshlandsHeight));
    var generator = RuntimeHelpers.GetUninitializedObject(typeof(WorldGenerator));

    // Expand World Data's rings for this world, as its PatchPoles works them out: its default settings (1.2, 0.4, 0.01) times the radius Better Continents told it.
    var poleRings = ewd.GetType("Common.PoleRings")!;
    var fraction = poleRings.GetField("DefaultFraction")!.GetValue(null);
    var rings = poleRings.GetMethod("FromFractions")!.Invoke(null, [24000f, fraction, fraction, false]);
    ewdRings.GetMethod("Configure")!.Invoke(null, [rings, 24000f, 1f, 7500.0, 1000.0]);
    bool P(string name) => (bool)ewdRings.GetProperty(name)!.GetValue(null)!;
    C(P("AshlandsChanged") && P("DeepNorthChanged") && P("GapChanged") && !P("RestrictionsChanged"), "Expand World Data wants to change the Ashlands' ring, the Deep North's ring and the gaps on this world (and not the restrictions)");
    (MethodInfo Target, string Theirs)[] theirPatches =
    [
      (isAsh, "AshlandsWobble"), (gradient, "AshlandsWobble"), (isDeep, "IsDeepnorth"), (fade, "DeepNorthWaveFade"), (ashGap, "CreateAshlandsGap"), (deepGap, "CreateDeepNorthGap"),
    ];
    void RivalOn()
    {
      foreach (var (target, theirs) in theirPatches)
        ewdHarmony.CreateProcessor(target).AddTranspiler(new HarmonyMethod(ewdRings.GetMethod(theirs)!, 400)).Patch();
    }
    void MineOn() => WorldSizeHelper.PatchRings(bc, true, ratio);
    void AllOff()
    {
      WorldSizeHelper.PatchRings(bc, false, 1.0);
      ewdHarmony.UnpatchAll(ewdHarmony.Id);
    }

    // What Better Continents means this world to have: the layout's rings (x2.4), the game's 100 m wobble and 400 m gaps, and the calm sea's felt circle where the game has it.
    double R = 12000.0 * ratio, off = 4000.0 * ratio;
    double Angle(float x, float z) => WorldGenerator.WorldAngle(x, z);
    double Len(double x, double z) => Math.Sqrt(x * x + z * z);
    bool Ash(float x, float z, double wobble) => Len(x, z - off) > R + Angle(x, z) * wobble;
    bool Deep(float x, float z, double wobble) => Len(x, z + off) > R + Angle(x, z) * wobble;
    double Gradient(float x, float z, double wobble) => (Len(x, z - off) - (R + (double)WorldGenerator.WorldAngle(x, (float)(z - off)) * wobble)) / 300.0;
    double DeepGap(float x, float z, double wobble, double gap) => Smooth(Clamp01(Math.Abs(Len(x, z + off) - (R + Angle(x, z) * wobble)) / gap));
    double AshGap(float x, float z, double wobble, double gap) => Smooth(Clamp01(Math.Abs(Len(x, z - off) - (R + Angle(x, z) * wobble)) / gap));
    double Fade(float x, float z) => Clamp01((Len(x, z + 4000.0) - (12000.0 + Angle(x, z) * 100.0)) / 200.0);

    // How many points of each function differ from what is wanted (wobble and gap as given), over the points round each ring.
    int[] Wrong(double wobble, double gap)
    {
      int ash = 0, deep = 0, grad = 0, dgap = 0, agap = 0, fd = 0;
      foreach (var (x, z) in RingPoints(off, R))
      {
        if ((bool)Call(isAsh, null, x, z) != Ash(x, z, wobble)) ash++;
        if (Math.Abs((float)Call(gradient, null, x, z) - Gradient(x, z, wobble)) > 0.02) grad++;
        if (Math.Abs((double)Call(ashGap, generator, x, z) - AshGap(x, z, wobble, gap)) > 0.01) agap++;
      }
      foreach (var (x, z) in RingPoints(-off, R))
      {
        if ((bool)Call(isDeep, null, x, z) != Deep(x, z, wobble)) deep++;
        if (Math.Abs((double)Call(deepGap, null, x, z) - DeepGap(x, z, wobble, gap)) > 0.01) dgap++;
      }
      // The calm sea's felt circle: the game's own (12000 m round 4000 m south of the centre) on a Better Continents world.
      foreach (var (x, z) in RingPoints(-4000.0, 12000.0))
        if (Math.Abs((double)Call(fade, null, x, z) - Fade(x, z)) > 0.01) fd++;
      return [ash, deep, grad, dgap, agap, fd];
    }
    string Show(int[] w) => $"IsAshlands {w[0]}, IsDeepnorth {w[1]}, ocean gradient {w[2]}, Deep North gap {w[3]}, Ashlands gap {w[4]}, wave fade {w[5]}";
    int points = RingPoints(off, R).Count();

    // Expand World Data alone on those functions: its own numbers (wobble 240 m, gaps 960 m, the wave fade's circle moved to the big ring).
    int mark; lock (RivalLog) mark = RivalLog.Count;
    RivalOn();
    var theirs100 = Wrong(100.0, 400.0);
    var theirs240 = Wrong(240.0, 960.0);
    // (The Ashlands' ring it reads from the game's two fields, which it overwrites by reflection; .NET does not allow that after the type is loaded, Mono does. So offline its
    // Ashlands functions keep the game's 12000 m ring, and only its Deep North numbers are compared exactly.)
    C(theirs100[1] > 0 && theirs100[3] > 0 && theirs100[5] > 0 && theirs100[0] > 0 && theirs100[4] > 0,
      $"control, Expand World Data 1.86 alone (what Blood Fury ran until the workaround): of {points:N0} points round each ring these differ from Better Continents' rings: {Show(theirs100)}");
    C(theirs240[1] == 0 && theirs240[3] == 0, $"...and its Deep North is its own numbers exactly, a wobble of 240 m and a gap of 960 m (IsDeepnorth {theirs240[1]}, Deep North gap {theirs240[3]} wrong against those)");
    AllOff();

    foreach (bool rivalFirst in new[] { true, false })
    {
      string order = rivalFirst ? "Expand World Data patched first" : "Better Continents patched first";
      lock (RivalLog) mark = RivalLog.Count;
      int logMark = LogHandler.Lines.Count;
      if (rivalFirst) { RivalOn(); MineOn(); } else { MineOn(); RivalOn(); }
      var wrong = Wrong(100.0, 400.0);
      C(wrong.All(n => n == 0), $"{order}: every function answers by Better Continents' rings, wobble 100 m, gaps 400 m, and the calm sea's own circle ({Show(wrong)} of {points:N0} points wrong)");
      int failed; lock (RivalLog) failed = RivalLog.Skip(mark).Count(l => l.Contains("failed to find"));
      C(failed > 0, $"{order}: Expand World Data says it found nothing to change ({failed} of its own 'failed to find' lines, expected)");
      // Offline, GetAshlandsHeight cannot be compiled (it calls the engine), so 6 of the 7 are patched here; its instructions are checked below.
      C(WorldSizeHelper.RingsPatched && WorldSizeHelper.RingsHeld == WorldSizeHelper.RingFunctions - 1, $"{order}: {WorldSizeHelper.RingsHeld} of {WorldSizeHelper.RingFunctions} ring functions hold Better Continents' transpiler here (the seventh, GetAshlandsHeight, cannot be compiled outside the game)");
      AllOff();
    }
    MineOn();
    var mineOnly = Wrong(100.0, 400.0);
    C(mineOnly.All(n => n == 0), $"Better Continents alone (no Expand World Data): the same answers ({Show(mineOnly)} wrong)");
    WorldSizeHelper.PatchRings(bc, true, 1.0);
    C(!(bool)Call(isDeep, null, 0f, 7800f) && (bool)Call(isDeep, null, 0f, 8200f) && WorldSizeHelper.RingNumbers.DeepRadius == 12000.0,
      "a world Better Continents shapes with the game's own layout: the rings are claimed with the game's numbers (Deep North from z = +8,000 m), without patching again");
    AllOff();
    C((bool)Call(isDeep, null, 0f, 8200f) && !(bool)Call(isAsh, null, 0f, -7800f) && Harmony.GetPatchInfo(isDeep) is not { Transpilers.Count: > 0 }, "all off again: the game's own rings, no transpiler left");

    Section("Blood Fury's Ashlands terrain: GetAshlandsHeight, in the order Harmony gives the three transpilers on it");
    var ringPart = WorldSizeHelper.RingPartsList.First(p => p.Target() == height);
    var sizePart = WorldSizeHelper.WorldSize.Parts.First(p => p.Target() == height);
    var mineRing = ringPart.TranspilerMethod()!;
    var mineSize = sizePart.TranspilerMethod()!;
    var rivalWobble = new HarmonyMethod(ewdRings.GetMethod("AshlandsWobble")!, 400);
    C(mineRing.priority == Priority.First && mineSize.priority == Priority.First && mineRing.before.Contains(EWD.GUID), "both of Better Continents' transpilers on it are Priority.First, before Expand World Data");
    var wobbleField = AccessTools.Field(typeof(WorldSizeHelper.RingNumbers), nameof(WorldSizeHelper.RingNumbers.AshWobble));
    var angleNow = AccessTools.Method(typeof(WorldSizeHelper.RingNumbers), nameof(WorldSizeHelper.RingNumbers.Angle));
    var gameAngle = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.WorldAngle), floats);
    var yOffset = AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.ashlandsYOffset));
    var minDistance = AccessTools.Field(typeof(WorldGenerator), nameof(WorldGenerator.ashlandsMinDistance));
    bool Loads(CodeInstruction i, FieldInfo f) => i.opcode == OpCodes.Ldsfld && Equals(i.operand, f);
    bool Is(CodeInstruction i, double v) => i.opcode == OpCodes.Ldc_R8 && i.operand is double d && d == v;
    var alone = RunChain(height, HarmonyOrder(height, (rivalWobble, EWD.GUID, 0)));
    C(alone.Any(i => Is(i, 240.0)) && alone.Count(i => Loads(i, yOffset)) == 2, "control, Expand World Data 1.86 alone: the wobble in GetAshlandsHeight becomes 240 (the terrain along Blood Fury's southern rim moved), and the ring is read from the game's two fields, which it overwrites");
    WorldSizeHelper.PatchWorldSize(bc, 24000f, 500f, true, ratio);
    foreach (bool rivalFirst in new[] { true, false })
    {
      string order = rivalFirst ? "Expand World Data registered first" : "Better Continents registered first";
      var sorted = HarmonyOrder(height, (rivalWobble, EWD.GUID, rivalFirst ? 0 : 2), (mineRing, bc0, rivalFirst ? 1 : 0), (mineSize, bc0, rivalFirst ? 2 : 1));
      C(sorted.Count == 3 && sorted[2] == rivalWobble.method, $"{order}: Harmony runs Better Continents' two transpilers before Expand World Data's");
      lock (RivalLog) mark = RivalLog.Count;
      var final = RunChain(height, sorted);
      int angleAt = final.FindIndex(i => i.Calls(angleNow));
      C(angleAt > 0 && !final.Any(i => i.Calls(gameAngle)) && final.Skip(angleAt).Take(4).Any(i => Loads(i, wobbleField)) && !final.Any(i => Is(i, 240.0)),
        $"{order}: the wobble is Better Continents' (RingNumbers.AshWobble, 100 m), read after RingNumbers.Angle; there is no 240 in the method");
      C(!final.Any(i => Loads(i, yOffset) || Loads(i, minDistance)), $"{order}: the ring is not read from the game's two fields any more (Expand World Data overwrites them with 28800 and -9600)");
      C(final.Any(i => Is(i, 1000.0 * ratio)) && final.Any(i => Is(i, 7500.0 * ratio)) && final.Any(i => Is(i, 24150.0)), $"{order}: the belt, the width and the coast are the layout's (2400 m, 18000 m, 24150 m)");
      int failed; lock (RivalLog) failed = RivalLog.Skip(mark).Count(l => l.Contains("failed to find the world angle"));
      C(failed == 1, $"{order}: Expand World Data says 'failed to find the world angle' ({failed}; its own line, expected)");
    }
    WorldSizeHelper.PatchWorldSize(bc, 10000f, 500f);

    Section("the sea's ring: the shader's own numbers, whatever a mod writes into the game's two fields");
    C(SeaPatches.ShaderAshRadius == 12000f && SeaPatches.ShaderAshOffset == -4000f && SeaPatches.GameHot(0f, -8200f) && !SeaPatches.GameHot(0f, -7800f) && AshlandsWater.GameRing(0f, -8200f) > 0.0 && AshlandsWater.GameRing(0f, -7800f) < 0.0,
      "SeaPatches.GameHot and AshlandsWater.GameRing use 12000 m and -4000 m as constants: the red sea the shader draws begins at z = -8,000 m");
    var readers = new[] { AccessTools.Method(typeof(SeaPatches), nameof(SeaPatches.GameHot)), AccessTools.Method(typeof(AshlandsWater), nameof(AshlandsWater.GameRing)), AccessTools.Method(typeof(SeaPatches), nameof(SeaPatches.GameAsh)) };
    C(readers.All(m => !PatchProcessor.GetOriginalInstructions(m).Any(i => Loads(i, yOffset) || Loads(i, minDistance))), "neither reads WorldGenerator.ashlandsYOffset or ashlandsMinDistance (3 of 3 functions)");
  }

  // ---- who is in force, and the API --------------------------------------------------------------------------------------------------------------------------------

  static void OwnersAndApi(Type stretchType, Harmony bc, Harmony ewsHarmony, Assembly ewd, Type ewdRings, Harmony ewdHarmony)
  {
    Section("who is in force: the log's lines and BetterContinents.WorldApi, on New Dawn's kind of world (plain, Expand World Size, stretch 2)");
    var fade = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.DeepNorthWaveFade), [typeof(float), typeof(float)]);
    PoleOwners.AssemblySource = guid => guid == EWS.GUID ? stretchType.Assembly : guid == EWD.GUID ? ewd : null;
    PoleOwners.ResetForTest();
    C(WorldApi.Version == 1 && WorldApi.Owner(WorldApi.FixCalmSea) == WorldApi.OwnerGame && !WorldApi.Owns(WorldApi.FixSnowPaint) && WorldApi.Describe(WorldApi.FixRings) == "" && WorldApi.Fixes.Count == 6,
      "before any world: version 1, six fixes, every owner is the game, nothing to describe");
    PoleFixes.InWorld = false;
    C(!WorldApi.InWorld && WorldApi.WorldRadius == 10000f && WorldApi.EdgeSize == 500f && WorldApi.TotalRadius == 10500f && WorldApi.Stretch == 1f && !WorldApi.ShapesWorld,
      "in the main menu: the game's size (10000 m, edge 500 m), stretch 1");
    C(WorldApi.TryGetRing(WorldApi.PoleDeepNorth, out float c0, out float r0, out float w0, out float f0) && c0 == -4000f && r0 == 12000f && w0 == 100f && f0 == 20f
      && WorldApi.TryGetRing(WorldApi.PoleAshlands, out c0, out r0, out w0, out f0) && c0 == 4000f && r0 == 12000f,
      "in the main menu: the game's rings (12000 m round 4000 m south and north of the centre, wobble 100 m, frequency 20), and they are the answer");
    C(!WorldApi.TryGetRing("elsewhere", out c0, out r0, out _, out _) && r0 == 0f && !WorldApi.PastRing("elsewhere", 0f, 99999f), "a pole it does not know: false and zeros");

    PoleFixes.InWorld = true;
    PoleFixes.StretchSource = () => 2f;
    ConflictStubs.EwsStretch = 2f;
    BC.Settings = BC.BetterContinentsSettings.Disabled();
    BC.ExpandWorldSizeGeometry = new WorldGeometry(20000f, 500f);
    PoleFixes.Refresh(BC.Settings);
    ewsHarmony.CreateProcessor(fade).AddPrefix(new HarmonyMethod(stretchType.GetMethod("DeepNorthWaveFade")!)).Patch();
    BC.UpdateTogglesNamed("DeepNorthWaveFade, stretched ring");
    C(PoleFixes.Active && PoleFixes.CallStretch == 2f, "the pole fixes are on for it, and the call sites divide by 2");
    int changed = 0;
    Action onChanged = () => changed++;
    WorldApi.Changed += onChanged;
    var first = PoleOwners.Look(false);
    var second = PoleOwners.Look(false);
    var third = PoleOwners.Look(false);
    C(first.Count == 0 && second.Count == 6 && third.Count == 0 && changed == 1, $"the lines are said once the answer has been the same for two looks, and not again ({first.Count}, {second.Count}, {third.Count} lines; Changed raised {changed} time)");
    foreach (var line in second) Info(line);
    C(WorldApi.Owns(WorldApi.FixSnowPaint) && WorldApi.Owns(WorldApi.FixWeather) && WorldApi.Owns(WorldApi.FixCalmSea), "Better Continents owns the snow paint, the weather and the calm sea");
    C(WorldApi.Owner(WorldApi.FixRings) == WorldApi.OwnerGame && WorldApi.Owner(WorldApi.FixWorldSize) == EWS.GUID && WorldApi.SizeSource == EWS.GUID && WorldApi.Owner(WorldApi.FixShaderSwap) == WorldApi.OwnerGame,
      "the rings are the game's own numbers (asked at the divided position), the size is Expand World Size's, and no shader swap is on");
    C(second.All(l => l.Length > 40) && !second.Any(l => l.Contains("NOT Better Continents'")) && second.Count(l => l.Contains("carries a copy of this fix")) == 3,
      "three of the lines name Expand World Size 1.47's copy and say what it will print; none says a claim failed");
    C(!LogHandler.Lines.Any(l => l.Contains("found 1 call(s) and rewrote 0")), "the warning of 0.11.2 ('expected one IsDeepnorth ... found 1 call(s) and rewrote 0') is gone");
    C(second.Any(l => l.StartsWith("Calm sea") && l.Contains("Checked: at 16 of 16 places")), "the calm sea's line carries its own check of the function as it runs: 16 of 16 places right");
    var (probeBoth, probeAll) = (0, 0);
    {
      // The same probe on what 0.11.2 and Expand World Size 1.47 did together (both divide): it must see it.
      PoleFixes.Set(false, 1f);
      BC.UpdateTogglesNamed("DeepNorthWaveFade, stretched ring");
      var oldHarmony = new Harmony("bc-0.11.2-stand-in-probe");
      oldHarmony.CreateProcessor(fade).AddPrefix(new HarmonyMethod(AccessTools.Method(typeof(Program), nameof(OldFadePrefix)))).Patch();
      (probeBoth, probeAll) = PoleOwners.ProbeFade(2f);
      oldHarmony.UnpatchAll(oldHarmony.Id);
      PoleFixes.Set(true, 2f);
      BC.UpdateTogglesNamed("DeepNorthWaveFade, stretched ring");
    }
    C(probeAll == 16 && probeBoth == 0, $"...and the same probe sees the double division of 0.11.2 with Expand World Size 1.47 ({probeBoth} of {probeAll} places right then)");
    C(WorldApi.InWorld && WorldApi.WorldRadius == 20000f && WorldApi.EdgeSize == 500f && WorldApi.TotalRadius == 20500f && WorldApi.Stretch == 2f && !WorldApi.ShapesWorld && !WorldApi.EnabledForWorld,
      "WorldApi: radius 20000 m, edge 500 m, stretch 2, not a world Better Continents shapes");
    bool exactDeep = WorldApi.TryGetRing(WorldApi.PoleDeepNorth, out float centre, out float radius, out float wobble, out float frequency);
    C(exactDeep && centre == -8000f && radius == 24000f && wobble == 200f && frequency == 20f, $"WorldApi.TryGetRing(deepnorth): in real metres, 24000 m round (0, -8000), wobble 200 m, and it is the answer ({exactDeep}: {centre}, {radius}, {wobble}, {frequency})");
    C(WorldApi.IsDeepNorth(0f, 16100f) && !WorldApi.IsDeepNorth(0f, 15900f) && WorldApi.IsAshlands(0f, -16100f) && !WorldApi.IsAshlands(0f, -15900f) && WorldApi.PastRing(WorldApi.PoleDeepNorth, 0f, 16100f) && !WorldApi.PastRing(WorldApi.PoleAshlands, 0f, -15900f),
      "WorldApi.IsDeepNorth / IsAshlands / PastRing: the poles begin at z = +16,000 and -16,000 m real");
    WorldApi.Changed -= onChanged;

    // Leaving the world.
    PoleFixes.InWorld = false;
    PoleFixes.Refresh(BC.Settings);
    BC.UpdateTogglesNamed("DeepNorthWaveFade, stretched ring");
    ewsHarmony.UnpatchAll(ewsHarmony.Id);
    PoleOwners.Look(false);
    C(WorldApi.Owner(WorldApi.FixCalmSea) == WorldApi.OwnerGame && WorldApi.Stretch == 1f && PoleFixes.CallStretch == 1f, "back in the menu: every answer is the game's again");

    Section("who is in force on Blood Fury's kind of world (Better Continents' rings x2.4, Expand World Data 1.86's ring patches on the same functions)");
    BC.ExpandWorldSizeGeometry = null;
    PoleFixes.InWorld = true;
    PoleFixes.StretchSource = () => 1f;
    PoleFixes.Refresh(BC.Settings);
    PoleOwners.ResetForTest();
    foreach (var (target, theirs) in new[] { (AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), [typeof(float), typeof(float)]), "AshlandsWobble"), (AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), [typeof(float), typeof(float)]), "IsDeepnorth") })
      ewdHarmony.CreateProcessor(target).AddTranspiler(new HarmonyMethod(ewdRings.GetMethod(theirs)!, 400)).Patch();
    PoleOwners.Look(false);
    var theirsLines = PoleOwners.Look(false);
    bool exactTheirs = WorldApi.TryGetRing(WorldApi.PoleAshlands, out _, out float radiusTheirs, out _, out _);
    C(WorldApi.Owner(WorldApi.FixRings) == EWD.GUID && !exactTheirs && radiusTheirs == 12000f,
      "control, the rings left to Expand World Data: the owner is expand_world_data, and TryGetRing answers false (the game's numbers are not this world's answer: ask point by point)");
    WorldSizeHelper.PatchRings(bc, true, 2.4);
    PoleOwners.Look(false);
    var mineLines = PoleOwners.Look(false);
    foreach (var line in mineLines.Where(l => l.StartsWith("Rings"))) Info(line);
    C(WorldApi.Owns(WorldApi.FixRings) && mineLines.Any(l => l.StartsWith("Rings") && l.Contains("x2.4") && l.Contains(EWD.GUID + " carries a copy")),
      "with Better Continents' claim: it owns the rings, and the line names the numbers and Expand World Data's copy");
    C(mineLines.Any(l => l.StartsWith("Rings") && l.Contains("Checked: at 32 of 32 places")), "the rings' line carries its own check of the Deep North's gap as it runs: 32 of 32 places have Better Continents' numbers");
    {
      // The same probe on Expand World Data's own gap (960 m, wobble 240 m): it must see it.
      WorldSizeHelper.PatchRings(bc, false, 1.0);
      WorldSizeHelper.RingNumbers.Set(2.4);
      ewdHarmony.CreateProcessor(AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.CreateDeepNorthGap), [typeof(float), typeof(float)])).AddTranspiler(new HarmonyMethod(ewdRings.GetMethod("CreateDeepNorthGap")!, 400)).Patch();
      var (gapAgree, gapProbes) = PoleOwners.ProbeGap();
      C(gapProbes == 32 && gapAgree < 16, $"...and the same probe sees Expand World Data's gap of 960 m and wobble of 240 m ({gapAgree} of {gapProbes} places right then)");
      WorldSizeHelper.PatchRings(bc, true, 2.4);
    }
    bool exactAsh = WorldApi.TryGetRing(WorldApi.PoleAshlands, out centre, out radius, out wobble, out _);
    bool exactDeep2 = WorldApi.TryGetRing(WorldApi.PoleDeepNorth, out float centre2, out float radius2, out float wobble2, out _);
    C(exactAsh && centre == 9600f && radius == 28800f && wobble == 100f && exactDeep2 && centre2 == -9600f && radius2 == 28800f && wobble2 == 100f,
      $"WorldApi.TryGetRing: 28800 m round (0, +9600) and (0, -9600), wobble 100 m, and they are the answer ({exactAsh}, {exactDeep2}: {centre}, {radius}, {wobble})");
    WorldSizeHelper.PatchRings(bc, false, 1.0);
    ewdHarmony.UnpatchAll(ewdHarmony.Id);
    PoleFixes.InWorld = false;
    PoleOwners.Look(false);
    PoleOwners.AssemblySource = null;
  }

  // ---- the other mod's pole shader swap, held ------------------------------------------------------------------------------------------------------------------

  static void ForeignSwap(Assembly ewd, Harmony bc)
  {
    Section("one pole shader swap at a time: Expand World Data 1.86's own swap, held through its Configure");
    var swapType = ewd.GetType("Common.PoleShaderSwap")!;
    var configure = swapType.GetMethod("Configure")!;
    var desired = swapType.GetField("Desired", BindingFlags.NonPublic | BindingFlags.Static)!;
    var poleRings = ewd.GetType("Common.PoleRings")!;
    var fraction = poleRings.GetField("DefaultFraction")!.GetValue(null);
    var rings = poleRings.GetMethod("FromFractions")!.Invoke(null, [20000f, fraction, fraction, false]);
    ForeignPoleSwaps.ResetForTest();
    ForeignPoleSwaps.Source = () => [(EWD.GUID, "Expand World Data", "1.86.0", ewd)];
    ForeignPoleSwaps.Bind(bc);
    C(ForeignPoleSwaps.Swaps.Count == 1 && ForeignPoleSwaps.Swaps[0].Configure == configure && ForeignPoleSwaps.Swaps[0].IsActive != null && ForeignPoleSwaps.Swaps[0].AllCopyIds != null,
      "its Common.PoleShaderSwap is found: Configure(rings, water, version), IsActive and its list of copies");
    configure.Invoke(null, [rings, false, "1.86"]);
    C(desired.GetValue(null) == rings && !ForeignPoleSwaps.Holding, "not held: its own request goes through (it wants rings for a world of 20000 m), as if Better Continents were not there");
    int mark = LogHandler.Lines.Count;
    ForeignPoleSwaps.Hold(true, 0f);
    C(desired.GetValue(null) == null && ForeignPoleSwaps.Swaps[0].Held, "Better Continents' swap comes on: Expand World Data's is asked for no rings (its own code then gives every material back and unloads its copies)");
    C(LogHandler.Lines.Skip(mark).Count(l => l.Contains("Pole shader swap: Better Continents' is in force") && l.Contains("Expand World Data 1.86.0") && l.Contains("is held")) == 1, "one line says who is in force and that the other is held");
    configure.Invoke(null, [rings, true, "1.86"]);
    C(desired.GetValue(null) == null, "while held, a new request of its mod is kept and not applied");
    ForeignPoleSwaps.Hold(true, 5f);
    ForeignPoleSwaps.Hold(false, 6f);
    C(desired.GetValue(null) == rings && (bool)swapType.GetField("Water", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)! && !ForeignPoleSwaps.Swaps[0].Held,
      "Better Continents' swap goes off: its LAST request (rings, water on) is passed on, and it works again by itself");
    C(!ForeignPoleSwaps.IsCopy(12345) && ForeignPoleSwaps.ActiveOwner() == null && !ForeignPoleSwaps.StillGivingBack(7f), "nothing of it is taken for a copy or for an active swap while it has none loaded");
    bc.Unpatch(configure, HarmonyPatchType.Prefix, bc.Id);

    Section("The Wastes 0.2.0 reads two private fields of the swap by reflection (WastesRings.ReadScale): they stay, and the API answers the same question");
    var swap = typeof(PoleFixes).Assembly.GetType("BetterContinents.PoleShaderSwap")!;
    var loadedFor = swap.GetField("loadedFor", BindingFlags.Static | BindingFlags.NonPublic);
    var byOriginal = swap.GetField("ByOriginal", BindingFlags.Static | BindingFlags.NonPublic);
    C(loadedFor != null && loadedFor.FieldType == typeof(float) && byOriginal != null && byOriginal.GetValue(null) is System.Collections.IDictionary dictionary && !dictionary.Contains("Custom/Heightmap"),
      "BetterContinents.PoleShaderSwap.loadedFor (a float) and ByOriginal (a dictionary by the game's shader names) are where The Wastes looks for them");
    C(WorldRegionShader.API.Version == 1 && WorldRegionShader.API.Host == "BetterContinents" && WorldRegionShader.API.Mode == "off" && WorldRegionShader.API.RingScale == 1f && WorldRegionShader.API.CoveredShaders.Count == 0
      && WorldRegionShader.API.IsCopy(null) == false && WorldRegionShader.API.GameShader(null) == null,
      "WorldRegionShader.API with the swap off: version 1, mode 'off', scale 1, nothing covered, no shader is a copy, null stays null");
    C(WorldRegionShader.API.GroundRegionAt(0f, 8200f) == WorldRegionShader.API.RegionDeepNorth && WorldRegionShader.API.GroundRegionAt(0f, 7800f) == WorldRegionShader.API.RegionNone
      && WorldRegionShader.API.GroundRegionAt(0f, -8200f) == WorldRegionShader.API.RegionAshlands && WorldRegionShader.API.RegionAt(0f, -7800f) == WorldRegionShader.API.RegionNone,
      "GroundRegionAt / RegionAt with the swap off: the game's own two rings (from z = +8,000 and -8,000 m), which is what The Wastes' own Past(x, z) computes at scale 1");
    int agree = 0, total = 0;
    for (float x = -13000f; x <= 13000f; x += 650f)
      for (float z = -13000f; z <= 13000f; z += 650f)
      {
        total++;
        // The Wastes' own test, written out (WastesRings.Past at scale 1).
        float w = WorldGenerator.WorldAngle(x, z) * 100f, r = 12000f + w;
        bool past = x * x + (z - 4000f) * (z - 4000f) > r * r || x * x + (z + 4000f) * (z + 4000f) > r * r;
        if (past == (WorldRegionShader.API.GroundRegionAt(x, z) != WorldRegionShader.API.RegionNone)) agree++;
      }
    C(agree == total, $"GroundRegionAt(x, z) != 0 equals The Wastes' Past(x, z) at {agree:N0} of {total:N0} points with the swap off");
  }

  // ---- the early patcher's hook, read by the plugin ---------------------------------------------------------------------------------------------------------------

  static void EarlyClaimReader()
  {
    Section("the plugin's side of the early claim (PoleClaims), with a stand-in for the class the patcher adds to the game's assembly");
    PoleClaims.TypeSource = null;
    PoleClaims.ResetForTest();
    C(PoleClaims.Sites == 0 && !PoleClaims.Has(PoleClaims.Paint) && PoleClaims.How(PoleClaims.Paint, 1) == PoleClaims.ByTranspiler && PoleClaims.How(PoleClaims.Paint, 0) == null,
      "without the patcher (this suite's game assembly is the game's own): no call site is claimed early, and the transpiler is what holds one");
    PoleClaims.TypeSource = () => typeof(FakeClaims);
    PoleClaims.ResetForTest();
    C(PoleClaims.Sites == 5 && PoleClaims.Has(PoleClaims.Paint) && !PoleClaims.Has(PoleClaims.UpdateEnvironment) && PoleClaims.Has(PoleClaims.GetBiome) && !PoleClaims.Has(0),
      "with it: the claimed call sites are read from its Sites constant (here PaintCleared and GetBiome)");
    PoleFixes.SetCalls(2f, true);
    C(FakeClaims.Stretch == 2f && FakeClaims.WeatherAsksZ, "what the call sites ask is pushed into its two fields (stretch 2, the weather at z)");
    PoleFixes.SetCalls(1f, false);
    C(FakeClaims.Stretch == 1f && !FakeClaims.WeatherAsksZ && PoleClaims.How(PoleClaims.Paint, 0) == PoleClaims.ByEarlyPatcher, "and back to rest; a site it holds is 'claimed by the early patcher', whatever the transpiler found");
    PoleClaims.TypeSource = null;
    PoleClaims.ResetForTest();
  }
}
