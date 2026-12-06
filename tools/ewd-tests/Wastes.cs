// Added by Wubarrk on 2026-11-24 for the biome API and the BiomeUpgrade adapter (0.11.0).
// SPDX-License-Identifier: MIT
//
// Three modes of the Expand World Data harness (Program.cs runs each in its own process):
//   bridgesynth  the bridge against assemblies made to look like the layouts Expand World Data has had (flat as 1.73 to 1.78, namespaced as 1.79, moved again, ambiguous, absent):
//                the proof line names the types, every part that does not resolve is a warning of its own, never a silent skip
//   bridgeews    what Expand World Size 1.45 and 1.46 look up (read from their IL with Mono.Cecil) against the types of Expand World Data 1.73 and 1.79 (read the same way)
//   wastes       The Wastes' biome "wastes" through Expand World Data 1.73's own patches: the legend, the registered colour, the sample map, the distance field, the overlay,
//                "bc upgrade map" and the missing-biome guard, with a real added biome
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using UnityEngine;
using BetterContinents;
using BC = BetterContinents.BetterContinents;

namespace EwdTest;

internal static partial class Program
{
  const Heightmap.Biome Wastes = (Heightmap.Biome)0x400;

  // ---------------------------------------------------------------------------------------------------------------
  // bridgesynth
  // ---------------------------------------------------------------------------------------------------------------
  static Assembly Synth(string name, params (string Ns, string Type)[] types)
  {
    var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.Run);
    var module = assembly.DefineDynamicModule(name);
    var biome = typeof(Heightmap.Biome);
    foreach (var (ns, type) in types)
    {
      var tb = module.DefineType(ns.Length == 0 ? type : ns + "." + type, TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Abstract | TypeAttributes.Sealed);
      if (type == "WorldInfo")
      {
        var set = tb.DefineMethod("Set", MethodAttributes.Public | MethodAttributes.Static, typeof(void), [typeof(float), typeof(float), typeof(float), typeof(float)]);
        set.GetILGenerator().Emit(OpCodes.Ret);
      }
      else if (type == "BiomeManager")
      {
        var byName = tb.DefineMethod("TryGetBiome", MethodAttributes.Public | MethodAttributes.Static, typeof(bool), [typeof(string), biome.MakeByRefType()]);
        byName.DefineParameter(2, ParameterAttributes.Out, "biome");
        var il = byName.GetILGenerator();
        il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Stind_I4); il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Ret);
        var byBiome = tb.DefineMethod("TryGetDisplayName", MethodAttributes.Public | MethodAttributes.Static, typeof(bool), [biome, typeof(string).MakeByRefType()]);
        byBiome.DefineParameter(2, ParameterAttributes.Out, "name");
        il = byBiome.GetILGenerator();
        il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldnull); il.Emit(OpCodes.Stind_Ref); il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Ret);
        var terrain = tb.DefineMethod("GetTerrain", MethodAttributes.Public | MethodAttributes.Static, biome, [biome]);
        il = terrain.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ret);
        tb.DefineField("LavaBiomes", biome, FieldAttributes.Public | FieldAttributes.Static);
      }
      else if (type == "Api")
      {
        var height = tb.DefineMethod("GetMinimapHeight", MethodAttributes.Public | MethodAttributes.Static, typeof(float), [typeof(float), biome]);
        height.GetILGenerator().Emit(OpCodes.Ldarg_0);
        height.GetILGenerator().Emit(OpCodes.Ret);
      }
      tb.CreateType();
    }
    return assembly;
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void BridgeSynth()
  {
    Section("the bridge against each layout Expand World Data has had (made assemblies, one per layout)");
    var layouts = new (string Label, (string, string)[] Types, string Info, string Manager, bool Binds)[]
    {
      ("1.73 to 1.78: flat", [("ExpandWorldData", "WorldInfo"), ("ExpandWorldData", "BiomeManager"), ("ExpandWorldData", "Api")], "ExpandWorldData.WorldInfo", "ExpandWorldData.BiomeManager", true),
      ("1.79: Compatibility and Biome namespaces", [("ExpandWorldData.Compatibility", "WorldInfo"), ("ExpandWorldData.Biome", "BiomeManager"), ("ExpandWorldData", "Api")],
        "ExpandWorldData.Compatibility.WorldInfo", "ExpandWorldData.Biome.BiomeManager", true),
      ("moved again (a namespace no release has used)", [("ExpandWorldData.Features.Size", "WorldInfo"), ("ExpandWorldData.Features.Biomes", "BiomeManager"), ("ExpandWorldData", "Api")],
        "ExpandWorldData.Features.Size.WorldInfo", "ExpandWorldData.Features.Biomes.BiomeManager", true),
      ("ambiguous (two of each name, in two namespaces)", [("A", "WorldInfo"), ("B", "WorldInfo"), ("A", "BiomeManager"), ("B", "BiomeManager"), ("ExpandWorldData", "Api")], null, null, false),
      ("absent (no WorldInfo, no BiomeManager)", [("ExpandWorldData", "Api")], null, null, false),
    };
    foreach (var (label, types, info, manager, binds) in layouts)
    {
      LogHandler.Clear();
      var assembly = Synth("synthetic-" + Math.Abs(label.GetHashCode()), types);
      var line = EWD.Bind(assembly, "9.99");
      if (binds)
      {
        C(line.Contains($"WorldInfo = {info},") && line.Contains($"BiomeManager = {manager}.") && line.Contains("size yes, biome names yes, lava and terrain yes, minimap height yes"),
          $"{label}: the proof line names the types it resolved and every part bound: {line}");
        C(LogHandler.Has("Applying compatibility") && !LogHandler.Has("[Warning]") && !LogHandler.Has("[Error]"), $"{label}: logged at normal level, no warning");
      }
      else
      {
        C(line.Contains("WorldInfo = (not found), BiomeManager = (not found)") && line.Contains("size no"), $"{label}: the proof line says what did not resolve: {line}");
        C(LogHandler.Has("type \"WorldInfo\" not found") && LogHandler.Has("type \"BiomeManager\" not found") && LogHandler.Has("NOT passed to Expand World Data"),
          $"{label}: an explicit warning for the size, one for the biome names, and a closing one that the size is NOT passed (never a silent skip); {LogHandler.Count("[Warning]")} warnings");
        C(LogHandler.Count("[Warning]") >= 3 && !LogHandler.Has("Applying compatibility"), $"{label}: not logged as applied");
      }
    }
  }

  // ---------------------------------------------------------------------------------------------------------------
  // bridgeews: what Expand World Size looks up, read from its IL, against the types of the Expand World Data releases, read from theirs
  // ---------------------------------------------------------------------------------------------------------------
  static List<string> StringsOf(string dll, string type, string method)
  {
    using var assembly = Mono.Cecil.AssemblyDefinition.ReadAssembly(dll);
    var td = assembly.MainModule.GetType(type) ?? throw new InvalidOperationException($"{dll} has no {type}");
    var md = td.Methods.First(m => m.Name == method);
    return md.Body.Instructions.Where(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ldstr).Select(i => (string)i.Operand).ToList();
  }

  static bool HasType(string dll, string fullName)
  {
    using var assembly = Mono.Cecil.AssemblyDefinition.ReadAssembly(dll);
    return assembly.MainModule.GetType(fullName) != null;
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void BridgeEws()
  {
    Section("Expand World Size looks Expand World Data's WorldInfo up by its old full name");
    var ewd173 = Bridge.Releases["bridge173"].Dll;
    var ewd179 = Bridge.Releases["bridge179"].Dll;
    C(HasType(ewd173, "ExpandWorldData.WorldInfo") && !HasType(ewd173, "ExpandWorldData.Compatibility.WorldInfo"), "Expand World Data 1.73 has ExpandWorldData.WorldInfo (read with Mono.Cecil)");
    C(!HasType(ewd179, "ExpandWorldData.WorldInfo") && HasType(ewd179, "ExpandWorldData.Compatibility.WorldInfo"), "Expand World Data 1.79 has no ExpandWorldData.WorldInfo: the type is ExpandWorldData.Compatibility.WorldInfo");
    var ewd182 = Bridge.Releases["bridge182"].Dll;
    C(HasType(ewd182, "ExpandWorldData.WorldInfo") && !HasType(ewd182, "ExpandWorldData.Compatibility.WorldInfo"), "Expand World Data 1.82 has WorldInfo in the flat namespace again (ExpandWorldData.WorldInfo): Expand World Size's old lookup resolves natively with it");
    var ews = new (string Label, string Path)[]
    {
      ("Expand World Size 1.45", "/home/rohan/WubarrkCODING/libs-Tools/1.0/thirdparty/expand-world-size-2026-10-26/ExpandWorldSize-1.45.0/ExpandWorldSize.dll"),
      ("Expand World Size 1.46 (the copy of New Dawn's staging)", "/home/rohan/valheim-testbed/cart-probe/newdawn-dd/Whitelist/JereKuusela-Expand_World_Size-1.46.0/plugins/ExpandWorldSize.dll"),
    };
    foreach (var (label, path) in ews)
    {
      if (!File.Exists(path))
      {
        System.Console.WriteLine($"  NOT ASSESSED {label}: {path} is not on this machine");
        continue;
      }
      var strings = StringsOf(path, "ExpandWorldSize.EWD", "AccessSetSize");
      C(strings.Contains("ExpandWorldData.WorldInfo") && !strings.Any(s => s.Contains("Compatibility")),
        $"{label}: AccessSetSize looks up \"ExpandWorldData.WorldInfo\" and no other name (ldstr operands: {string.Join(", ", strings.Select(s => '"' + s + '"'))})");
    }
    System.Console.WriteLine("  INFO so with Expand World Data 1.79 or later, Expand World Size's assembly.GetType(\"ExpandWorldData.WorldInfo\") is null, AccessSetSize returns before it sets SetSize, and its RefreshSize does nothing:");
    System.Console.WriteLine("  INFO Expand World Data keeps WorldInfo.Radius 10000 and TotalRadius 10500 whatever Expand World Size's radius is, unless Better Continents (which resolves both names) is installed and passes the size.");
  }

  // ---------------------------------------------------------------------------------------------------------------
  // wastes
  // ---------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void WastesMode(string work)
  {
    var ewd = PatchLikeExpandWorldData(work);
    WastesChecks(work, ewd);
  }

  static string RepoRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "BetterContinents.csproj")))
        return dir.FullName;
    throw new DirectoryNotFoundException("the repository root (BetterContinents.csproj) is not above " + AppContext.BaseDirectory);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void WastesChecks(string work, Assembly ewd)
  {
    Section("the biome \"wastes\": the legend, the registered colour");
    // The yaml of The Wastes names one biome; Expand World Data numbers the first one it adds 0x400.
    SetNames(new() { [Wastes] = "wastes" });
    EWD.BindBiomeNames(ewd);
    BiomeRegistry.RefreshTable();
    BiomeRegistry.RefreshUsable();
    C(BiomeRegistry.TryParse("wastes", out var parsed) && parsed == Wastes && BiomeRegistry.IsUsable(Wastes), "\"wastes\" is Expand World Data's first added biome, 0x400, usable");
    C(BiomeApi.IsRegistered("wastes") && BiomeApi.Registered.Any(r => r.Name == "wastes" && r.Colour.r == 217 && r.Colour.g == 153 && r.Colour.b == 64),
      "Better Continents registers \"wastes\" itself, in The Wastes' minimap colour D99940 (expand_biomes_wastes.yaml: colorMap 0.85, 0.6, 0.25)");
    C(!BiomeApi.RegisterBiome("wastes", "not a colour") && BiomeApi.RegisterBiome("wastes", "#D99940") && BiomeApi.RegisterBiome("wastes", "217,153,64"), "a colour as text: refused when it is not one, read as #RRGGBB or r,g,b");

    var sample = Path.Combine(RepoRoot(), "assets", "samples", "wastes");
    var dir = Path.Combine(work, "sample");
    Directory.CreateDirectory(dir);
    File.Copy(Path.Combine(sample, "biomemap.png"), Path.Combine(dir, "biomemap.png"));
    File.Copy(Path.Combine(sample, "biomemap.txt"), Path.Combine(dir, "biomemap.txt"));
    var picturePath = Path.Combine(dir, "biomemap.png");

    Section("the sample map (assets/samples/wastes)");
    LogHandler.Clear();
    var map = ImageMapBiome.Create(picturePath)!;
    C(map != null && map.LegendErrors == 0 && !LogHandler.Has("[Error]") && map.Size == 1024 && map.LegendColors.ContainsKey(Wastes) && map.LegendColors.Count == 11,
      "the sample's picture and legend (11 entries, the last \"wastes: D99940\") load without a problem");
    long wastePixels = 0;
    for (int y = 0; y < map!.Size; y++) for (int x = 0; x < map.Size; x++) if (map.BiomeAt(x, y) == Wastes) wastePixels++;
    double share = 100.0 * wastePixels / ((double)map.Size * map.Size);
    C(share > 9.55 && share < 9.70, $"The Wastes are {share:0.00}% of the map (the python generator says 9.62%: two wedges of 60 degrees from 0.77 of the radius)");
    // The map's geometry: x east, z north; the picture's top row is the north.
    float U(float metres) => metres / 21000f + 0.5f;
    C(map.GetValue(U(-8850f), U(0f)) == Wastes && map.GetValue(U(8850f), U(0f)) == Wastes && map.GetValue(U(0f), U(0f)) == Heightmap.Biome.Meadows
      && map.GetValue(U(0f), U(8500f)) == Heightmap.Biome.DeepNorth && map.GetValue(U(0f), U(-8500f)) == Heightmap.Biome.AshLands && map.GetValue(U(0f), U(6000f)) == Heightmap.Biome.Plains
      && map.GetValue(U(0f), U(7500f)) == Heightmap.Biome.Mistlands && map.GetValue(U(-8850f), U(7000f)) != Wastes, "west and east wedges are wastes, the middle Meadows, north Deep North, south Ashlands, and the wedge ends where its 60 degrees do");

    Section("a legend without wastes: the registered colour reads exactly");
    var tenLines = File.ReadAllLines(Path.Combine(dir, "biomemap.txt")).Where(l => !l.StartsWith("wastes")).ToArray();
    var bare = Path.Combine(dir, "bare");
    Directory.CreateDirectory(bare);
    File.Copy(picturePath, Path.Combine(bare, "biomemap.png"));
    File.WriteAllLines(Path.Combine(bare, "biomemap.txt"), tenLines);
    LogHandler.Clear();
    var bareMap = ImageMapBiome.Create(Path.Combine(bare, "biomemap.png"))!;
    long barePixels = 0;
    for (int y = 0; y < bareMap.Size; y++) for (int x = 0; x < bareMap.Size; x++) if (bareMap.BiomeAt(x, y) == Wastes) barePixels++;
    C(bareMap.LegendColors.Count == 10 && !bareMap.LegendColors.ContainsKey(Wastes) && barePixels == wastePixels && !LogHandler.Has("[Error]"),
      $"with no \"wastes\" line in biomemap.txt the same {barePixels:N0} pixels (D99940, exactly) still read as the biome, and the legend stays the ten it lists");
    // Precedence: an entry in the legend wins over the registered colour.
    var other = Path.Combine(dir, "other");
    Directory.CreateDirectory(other);
    File.Copy(picturePath, Path.Combine(other, "biomemap.png"));
    File.WriteAllLines(Path.Combine(other, "biomemap.txt"), tenLines.Select(l => l.StartsWith("Plains") ? "Plains: D99940" : l));
    var otherMap = ImageMapBiome.Create(Path.Combine(other, "biomemap.png"))!;
    long otherWastes = 0, otherPlains = 0;
    for (int y = 0; y < otherMap.Size; y++) for (int x = 0; x < otherMap.Size; x++) { var b = otherMap.BiomeAt(x, y); if (b == Wastes) otherWastes++; else if (b == Heightmap.Biome.Plains) otherPlains++; }
    C(otherWastes == 0 && otherPlains > wastePixels, "control: a legend that gives the colour D99940 to Plains wins over the registered colour (no pixel is wastes)");
    // Only exact: a colour one step away reads as the nearest legend colour, as every pixel always did.
    var near = Path.Combine(work, "near");
    Directory.CreateDirectory(near);
    using (var img = new Image<Rgba32>(8, 8))
    {
      for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) img[x, y] = x < 4 ? new Rgba32(217, 153, 64) : new Rgba32(217, 153, 65);
      img.SaveAsPng(Path.Combine(near, "biomemap.png"));
    }
    File.WriteAllLines(Path.Combine(near, "biomemap.txt"), tenLines);
    var nearMap = ImageMapBiome.Create(Path.Combine(near, "biomemap.png"))!;
    C(nearMap.BiomeAt(0, 0) == Wastes && nearMap.BiomeAt(7, 0) != Wastes && nearMap.BiomeAt(7, 0) != Heightmap.Biome.None, $"D99940 is wastes, D99941 is not (it reads as {nearMap.BiomeAt(7, 0)}, the nearest legend colour)");
    // A biome registered under another name and colour.
    BiomeApi.RegisterBiome("wastes", new Color32(1, 2, 3, 255));
    var custom = Path.Combine(work, "custom");
    Directory.CreateDirectory(custom);
    using (var img = new Image<Rgba32>(4, 4))
    {
      for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) img[x, y] = new Rgba32(1, 2, 3);
      img.SaveAsPng(Path.Combine(custom, "biomemap.png"));
    }
    File.WriteAllLines(Path.Combine(custom, "biomemap.txt"), tenLines);
    C(ImageMapBiome.Create(Path.Combine(custom, "biomemap.png"))!.BiomeAt(0, 0) == Wastes, "RegisterBiome(\"wastes\", 010203) re-colours the registration: that colour is wastes now");
    BiomeApi.RegisterBiome("wastes", BiomeApi.WastesColour);
    BiomeApi.RegisterBiome("nosuchbiome", new Color32(9, 9, 9, 255));
    C(BiomeApi.IsRegistered("nosuchbiome") && ImageMapBiome.Create(Path.Combine(custom, "biomemap.png"))!.BiomeAt(0, 0) != Wastes, "a name the game does not have registers and does nothing until it exists (the colour 010203 is back to what the legend's nearest says)");

    Section("EdgeDistance and CoversBiome on the sample map");
    var settings = new BC.BetterContinentsSettings { EnabledForThisWorld = true, Version = 12 };
    C(settings.SetBiomePath(picturePath), "the sample loads as a world's biome map");
    var saved = BC.Settings;
    BC.Settings = settings;
    try
    {
      LogHandler.Clear();
      BiomeRegions.Prepare("test");
      C(LogHandler.Has("Biome regions (test): wastes 9.") && LogHandler.Has("field 1024 x 1024 cells of 20.5 m"), "Prepare logs what it made: " + LogHandler.Lines.FirstOrDefault(l => l.Contains("Biome regions")));
      C(BiomeApi.CoversBiome(-8850f, 0f) && BiomeApi.CoversBiome("wastes", 8850f, 0f) && BiomeApi.CoversBiome(Wastes, -8850f, 0f) && !BiomeApi.CoversBiome(0f, 0f) && !BiomeApi.CoversBiome("wastes", 0f, 8500f),
        "CoversBiome in all three forms: yes in both wedges, no in the middle and in the Deep North");
      C(!BiomeApi.CoversBiome("nosuchbiome", -8850f, 0f) && !BiomeApi.CoversBiome("", 0, 0) && !BiomeApi.CoversBiome(Heightmap.Biome.None, 0f, 0f), "an unknown or empty name, or None, covers nothing");
      // Independent of the field: the distance from the map's own pixels, brute force.
      int n = map.Size;
      var inside = new bool[n * n];
      for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) inside[y * n + x] = map.BiomeAt(x, y) == Wastes;
      var outsideList = new List<(int X, int Y)>();
      for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (!inside[y * n + x]) outsideList.Add((x, y));
      var outsideX = outsideList.Select(p => p.X).ToArray();
      var outsideY = outsideList.Select(p => p.Y).ToArray();
      var rng = new System.Random(11);
      double worst = 0;
      int tested = 0, wrongZero = 0;
      float pixel = 21000f / n;
      for (int k = 0; k < 400; k++)
      {
        float x = (float)(rng.NextDouble() - 0.5) * 21000f, z = (float)(rng.NextDouble() - 0.5) * 21000f;
        int px = Math.Clamp((int)((x / 21000f + 0.5f) * n), 0, n - 1), py = Math.Clamp((int)((z / 21000f + 0.5f) * n), 0, n - 1);
        float got = BiomeApi.EdgeDistance("wastes", x, z);
        if (!inside[py * n + px])
        {
          if (got != 0f) wrongZero++;
          continue;
        }
        // the middle of this pixel to the middle of the nearest pixel that is not wastes, less half a pixel
        double best = double.MaxValue;
        for (int i = 0; i < outsideX.Length; i++)
        {
          double dx = outsideX[i] - px, dy = outsideY[i] - py;
          best = Math.Min(best, dx * dx + dy * dy);
        }
        double want = (Math.Sqrt(best) - 0.5) * pixel;
        // The point is not at the pixel's middle: it may be anywhere in the pixel, so the distances differ by up to the pixel's diagonal.
        worst = Math.Max(worst, Math.Abs(got - want));
        tested++;
      }
      C(wrongZero == 0 && tested > 20 && worst <= 1.45 * pixel + 1f, $"EdgeDistance against the brute-force distance from the map's pixels at {tested} random points inside the wedges (and 0 outside them, {wrongZero} wrong): worst {worst:0.0} m, a pixel is {pixel:0.0} m");
      C(BiomeApi.EdgeDistance(-8850f, 0f) > 800f && BiomeApi.EdgeDistance(-8850f, 0f) < 1300f && BiomeApi.EdgeDistance(0f, 0f) == 0f,
        $"in the middle of the west wedge the border is about a kilometre away ({BiomeApi.EdgeDistance(-8850f, 0f):0} m: the wedge is 2300 m deep and 9000 m of arc, so the inner arc and the rim are the near borders); in the Meadows it is 0");
      C(BiomeApi.EdgeDistance(-8850f, 0f) == BiomeApi.EdgeDistance("wastes", -8850f, 0f) && BiomeApi.EdgeDistance(Wastes, -8850f, 0f) == BiomeApi.EdgeDistance(-8850f, 0f), "the three forms of EdgeDistance agree (any registered biome is wastes here)");
      // No allocation per call.
      float sink = 0;
      for (int i = 0; i < 20000; i++)
        sink += BiomeApi.EdgeDistance("wastes", i % 3000 - 1500, 0) + BiomeApi.EdgeDistance(i % 3000 - 1500, 0) + BiomeApi.EdgeDistance(Wastes, i % 3000 - 1500, 0)
          + (BiomeApi.CoversBiome("wastes", 0, i) ? 1 : 0) + (BiomeApi.CoversBiome(0, i) ? 1 : 0) + (BiomeApi.CoversBiome(Wastes, 0, i) ? 1 : 0);
      long before = GC.GetAllocatedBytesForCurrentThread();
      for (int i = 0; i < 1_000_000; i++)
      {
        float x = (i % 2000) * 10f - 10000f, z = (i / 2000 % 1000) * 20f - 10000f;
        sink += BiomeApi.EdgeDistance(x, z) + BiomeApi.EdgeDistance("wastes", x, z) + BiomeApi.EdgeDistance(Wastes, x, z) + (BiomeApi.CoversBiome(x, z) ? 1 : 0) + (BiomeApi.CoversBiome("wastes", x, z) ? 1 : 0) + (BiomeApi.CoversBiome(Wastes, x, z) ? 1 : 0);
      }
      long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
      C(allocated == 0, $"6,000,000 calls (all six forms) allocate {allocated} bytes (sink {sink:0})");
      // From several threads at once.
      var sums = new double[8];
      System.Threading.Tasks.Parallel.For(0, 8, w =>
      {
        double s = 0;
        for (int i = 0; i < 200_000; i++) s += BiomeApi.EdgeDistance(((i * 7) % 2000) * 10f - 10000f, ((i * 13 + w) % 2000) * 10f - 10000f);
        sums[w] = s;
      });
      double one = 0;
      for (int i = 0; i < 200_000; i++) one += BiomeApi.EdgeDistance(((i * 7) % 2000) * 10f - 10000f, ((i * 13 + 0) % 2000) * 10f - 10000f);
      C(sums[0] == one && sums.All(s => !double.IsNaN(s)), "read from eight threads at once the answers are the single thread's");

      Section("a new map replaces the old one: the field follows (no Prepare)");
      var meadows = Path.Combine(work, "meadows");
      Directory.CreateDirectory(meadows);
      using (var img = new Image<Rgba32>(4, 4))
      {
        for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) img[x, y] = new Rgba32(0, 255, 0);
        img.SaveAsPng(Path.Combine(meadows, "biomemap.png"));
      }
      File.WriteAllLines(Path.Combine(meadows, "biomemap.txt"), tenLines);
      settings.SetBiomePath(Path.Combine(meadows, "biomemap.png"));
      C(!BiomeApi.CoversBiome("wastes", -8850f, 0f) && BiomeApi.EdgeDistance("wastes", -8850f, 0f) == 0f, "after 'bc b fn' loads a map without it, the wedge is gone from the API's answers");
      settings.SetBiomePath(picturePath);
      C(BiomeApi.CoversBiome("wastes", -8850f, 0f) && BiomeApi.EdgeDistance("wastes", -8850f, 0f) > 800f, "and back when the sample is loaded again");

      Section("the overlay of an upgraded world: where the gate lets it apply");
      BC.Settings = new BC.BetterContinentsSettings { EnabledForThisWorld = true, Version = 12 };
      var west = BiomeOverlay.FromMask("wastes", 21000f, 1024, (c, r) => c < 100);
      BiomeOverlayStore.Set(west, null, null);
      BiomeOverlayStore.Gate = (x, z) => true;
      LogHandler.Clear();
      BiomeRegions.Prepare("overlay");
      C(LogHandler.Has("(with the overlay)") && BiomeApi.CoversBiome("wastes", -9500f, 3000f) && !BiomeApi.CoversBiome("wastes", -8000f, 3000f), "with an open gate the overlay's strip is wastes for the API, the rest is not");
      var edge = BiomeApi.EdgeDistance("wastes", -9500f, 3000f);
      C(edge > 1000f && edge < 1100f, $"the distance is to the strip's east border, 1050 m from x = -9500 (got {edge:0.0}; the map's west edge is not a border)");
      BiomeOverlayStore.Gate = (x, z) => x > -9000f;
      C(!BiomeApi.CoversBiome("wastes", -9500f, 3000f) && BiomeApi.EdgeDistance("wastes", -9500f, 3000f) == 0f, "where the gate is closed (explored ground) the biome is not wastes and the distance is 0");
      BiomeOverlayStore.Gate = (x, z) => true;
      var landBiome = Heightmap.Biome.Plains;
      BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(-9500f, 0f, ref landBiome);
      var seaBiome = Heightmap.Biome.Ocean;
      BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(-9500f, 0f, ref seaBiome);
      C(landBiome == Wastes && seaBiome == Heightmap.Biome.Ocean, "GetBiome's postfix makes the land there wastes (0x400) and leaves the sea");

      Section("bc upgrade map with the real biome");
      var world = new BiomeUpgradeCommands.WorldInfo { Name = "Rehearsal", Folder = Path.Combine(work, "Rehearsal"), RunsTheWorld = true, UsesBetterContinents = true };
      BiomeUpgradeCommands.CurrentWorld = () => world;
      BiomeUpgradeCommands.ResolvePath = p => p;
      BiomeUpgradeCommands.TotalSize = () => 21000f;
      var say = new List<string>();
      void Run(string args) { say.Clear(); BiomeUpgradeCommands.RunLine(args, say.Add); }
      bool Said(string part) => say.Any(l => l.Contains(part));
      BC.Settings = settings;
      var wentLive = new List<BiomeOverlay?>();
      var savedLive = BiomeUpgradeCommands.GoLive;
      BiomeUpgradeCommands.GoLive = (o, sc, f) => { wentLive.Add(o); BiomeOverlayStore.Set(o, sc, f); };
      Run($"map {picturePath}");
      C(Said("paints The Wastes") || Said("paints wastes") || say.Any(l => l.Contains("1,048,576 cells") && l.Contains("9.6")), "dry run: says how many cells of the 1,048,576 it paints and the share: " + say.FirstOrDefault());
      C(Said("Dry run: nothing was written") && !Directory.Exists(world.Folder), "...and writes nothing");
      new UpgradeSidecar { State = [7, 7, 7] }.Write(world.Folder);
      Run($"map {picturePath} confirm");
      var staged = UpgradeSidecar.Read(world.Folder, _ => { });
      C(Said("staged in") && staged!.Overlay != null && staged.Overlay.BiomeName == "wastes" && staged.Overlay.Count == wastePixels && staged.State!.SequenceEqual(new byte[] { 7, 7, 7 }),
        $"confirm: the overlay holds the {wastePixels:N0} wastes pixels (one cell each) and the state that was there stays");
      C(staged!.Overlay!.Contains(-8850f, 0f) && staged.Overlay.Contains(8850f, 0f) && !staged.Overlay.Contains(0f, 0f) && File.Exists(UpgradeSidecar.PathIn(world.Folder) + ".old"), "the overlay contains the wedges and not the middle; the old file is kept as .old");
      C(wentLive.Count == 1 && wentLive[0] != null && wentLive[0]!.Count == wastePixels && BiomeOverlayStore.Current != null && BiomeOverlayStore.Current.Count == wastePixels,
        $"the staged overlay is live in the running world at once ({BiomeOverlayStore.Current?.Count:N0} cells), so the core's planning sees its region (U3)");
      Run($"map {Path.Combine(meadows, "biomemap.png")} confirm");
      C(Said("holds no pixel read as") && Said("D99940") && UpgradeSidecar.Read(world.Folder, _ => { })!.Overlay!.Count == wastePixels, "a picture with no wastes: refused, naming the colour to paint it in; the staged overlay is untouched");
      Run("");
      C(Said("Sidecar") && Said($"overlay of wastes, {wastePixels:N0} cells") && Said("upgrade state 3 bytes"), "status reads what is staged");
      BiomeUpgradeCommands.CurrentWorld = () => null;
      BiomeUpgradeCommands.GoLive = savedLive;
      BiomeUpgradeCommands.ResolvePath = p => BC.BetterContinentsSettings.MapKind.Biome.Resolve(p);
    }
    finally
    {
      BiomeOverlayStore.Set(null, null, null);
      BiomeOverlayStore.Gate = null;
      BC.Settings = saved;
    }

    Section("bc regen biome=wastes: the warning that a biome change re-terrains explored land");
    {
      var said = new List<string>();
      var started = new List<RegenFilter>();
      ZoneRegen.RunCommand("dry biome=wastes", said.Add, started.Add);
      C(said.Count == 1 && said[0] == ZoneRegen.BiomeChangeWarning && started.Count == 1 && started[0].Dry && started[0].Biomes == Wastes, "a request that names an Expand World Data biome is warned first, then starts with its filter (dry)");
      said.Clear();
      ZoneRegen.RunCommand("biome=Meadows,wastes", said.Add, started.Add);
      C(said.Count == 1 && started.Count == 2 && !started[1].Dry && (started[1].Biomes & Wastes) != 0, "...and a real run that names it among others as well");
      said.Clear();
      ZoneRegen.RunCommand("biome=Meadows", said.Add, started.Add);
      C(said.Count == 0 && started.Count == 3, "a vanilla biome is not warned about (the words behave as before)");
      C(ZoneRegen.BiomeChangeWarning.Contains("protections") && ZoneRegen.BiomeChangeWarning.Contains("tombstones"), "the protections it names are the ones the regeneration keeps");
    }

    Section("the missing-biome guard with a real added biome");
    // Expand World Data's names come after the game made the dictionary: the biome is indexable, the dictionary has no entry for it.
    SetNames(new());
    BiomeRegistry.RefreshTable();
    BiomeRegistry.RefreshUsable();
    var data = new AltBiomeWorldData(4);
    C(!data.Biomes.ContainsKey(Wastes), "a dictionary made while Expand World Data has no names has no entry for 0x400");
    SetNames(new() { [Wastes] = "wastes" });
    BiomeRegistry.RefreshTable();
    BiomeRegistry.RefreshUsable();
    for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) data.PointBiomes[x, y] = Heightmap.Biome.Meadows.ToBiomeIndex();
    data.PointBiomes[2, 2] = Wastes.ToBiomeIndex();
    data.PointHeights[2, 2] = 40f;
    var control = new AltBiomeWorldData(4);
    control.Biomes.Remove(Wastes);
    for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) control.PointBiomes[x, y] = Heightmap.Biome.Meadows.ToBiomeIndex();
    control.PointBiomes[2, 2] = Wastes.ToBiomeIndex();
    control.PointHeights[2, 2] = 40f;
    bool threw = false;
    try { control.GenerateSectors(); } catch (KeyNotFoundException) { threw = true; } catch (Exception) { }
    C(threw, "control: the game's GenerateSectors throws KeyNotFoundException for the grid point of 0x400 (wastes) when the dictionary lacks it");
    LogHandler.Clear();
    var added = BC.AltBiomeControl.GuardBiomeKeys(data);
    C(added.Contains(Wastes) && data.Biomes.ContainsKey(Wastes) && LogHandler.Has("wastes (0x400) was missing from the game's alt-biome dictionary"), "the guard adds 0x400 and the warning names it: wastes (0x400)");
    Exception after = null;
    try { data.GenerateSectors(); } catch (Exception e) { after = e; }
    C(after is not KeyNotFoundException, $"and the game's GenerateSectors gets past the dictionary now ({after?.GetType().Name ?? "no exception"} later, on state this offline test does not have)");
  }
}
