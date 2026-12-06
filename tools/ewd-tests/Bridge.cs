// Added by Wubarrk on 2026-10-26 for the Expand World Data 1.79 bridge fix (0.10.7).
// SPDX-License-Identifier: MIT
//
// The bridge only: Better Continents' reflection into Expand World Data (compatiblity/EWD.cs) against the real DLL of an Expand
// World Data release, with none of the generation checks (those run against 1.73, see Program.cs). 1.79 moved WorldInfo and
// BiomeManager into namespaces, and the first sign was two log warnings; these modes fail instead. One process per DLL: two
// releases are the same assembly identity.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using BetterContinents;

namespace EwdTest;

internal static class Bridge
{
  public static readonly Dictionary<string, (string Dll, string Version)> Releases = new()
  {
    ["bridge173"] = (LibsPath.Root + "/1.0/thirdparty/expand-world-data-2026-09-29/ExpandWorldData-1.73.0/ExpandWorldData.dll", "1.73"),
    ["bridge179"] = (LibsPath.Root + "/1.0/thirdparty/expand-world-data-2026-10-26/ExpandWorldData-1.79.0/ExpandWorldData.dll", "1.79"),
    // Expand World Data 1.82.0 (2026-11-25, built for Valheim 1.0.30, clean against it without the compatibility shims): the copy the lab verified, in libs-Tools.
    ["bridge182"] = (LibsPath.Root + "/1.0/thirdparty/expand-world-data-2026-11-25/ExpandWorldData-1.82.0/ExpandWorldData.dll", "1.82"),
    ["bridge183"] = (LibsPath.Root + "/1.0/thirdparty/expand-world-data-2026-11-25/ExpandWorldData-1.83.0/ExpandWorldData.dll", "1.83"),
  };

  // Expand World Data 1.80.0 (New Dawn's) is not in libs-Tools: the lab (WastesWorldLab) downloaded the Thunderstore package, with the checksums it recorded. The zip is read as data
  // (its DLLs extracted into the test's own folder, never run from there); a package that is not there or does not match its checksum is NOT ASSESSED, never skipped as a pass.
  const string LabDownloads = "/home/rohan/WubarrkCODING/WastesWorldLab/downloads/";
  public static string? PrepareDownloaded(string mode, string work)
  {
    if (mode != "bridge180")
      return null;
    var zip = LabDownloads + "EWD-1.80.0.zip";
    var sums = LabDownloads + "SHA256SUMS.txt";
    if (!File.Exists(zip) || !File.Exists(sums))
      return $"{zip} or {sums} is not on this machine (the lab has not downloaded Expand World Data 1.80.0)";
    var want = File.ReadAllLines(sums).Select(l => l.Split("  ")).FirstOrDefault(p => p.Length == 2 && p[1] == "EWD-1.80.0.zip")?[0];
    string have;
    using (var sha = System.Security.Cryptography.SHA256.Create())
    using (var stream = File.OpenRead(zip))
      have = string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
    if (want == null || want != have)
      return $"EWD-1.80.0.zip has sha256 {have}, the lab recorded {want ?? "nothing"}";
    var dir = Path.Combine(work, "ewd180");
    Directory.CreateDirectory(dir);
    using (var archive = System.IO.Compression.ZipFile.OpenRead(zip))
      foreach (var entry in archive.Entries.Where(e => e.FullName.EndsWith(".dll", StringComparison.Ordinal) && !e.FullName.Contains('/')))
        entry.ExtractToFile(Path.Combine(dir, entry.Name), true);
    var yaml = LabDownloads + "YamlDotNet-16.3.1.zip";
    if (File.Exists(yaml))
      using (var archive = System.IO.Compression.ZipFile.OpenRead(yaml))
        foreach (var entry in archive.Entries.Where(e => e.FullName.EndsWith("YamlDotNet.dll", StringComparison.Ordinal)))
          entry.ExtractToFile(Path.Combine(dir, "YamlDotNet.dll"), true);
    Releases[mode] = (Path.Combine(dir, "ExpandWorldData.dll"), "1.80");
    System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (context, name) =>
    {
      var path = Path.Combine(dir, name.Name + ".dll");
      return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
    };
    return null;
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  public static void Run(string mode, string work)
  {
    var (dll, expected) = Releases[mode];
    Program.Section($"Expand World Data {expected}: Better Continents' bridge binds");
    var ewd = Generation.LoadExpandWorldData(dll);
    var plugin = CustomAttributeData.GetCustomAttributes(ewd.GetType("ExpandWorldData.EWD")).First(a => a.AttributeType.Name == "BepInPlugin");
    var version = plugin.ConstructorArguments[2].Value as string;
    Program.C(version == expected, $"ExpandWorldData.dll is Expand World Data {expected} (got {version})");
    typeof(BepInEx.Paths).GetProperty(nameof(BepInEx.Paths.ConfigPath))!.GetSetMethod(true)!.Invoke(null, [work]);
    AccessTools.Method(ewd.GetType("Service.Log"), "Init").Invoke(null, [new ManualLogSource("Expand World Data")]);

    var info = EWD.FindType(ewd, "WorldInfo", "Set", "ExpandWorldData.Compatibility", "ExpandWorldData");
    var manager = EWD.FindType(ewd, "BiomeManager", "TryGetBiome", "ExpandWorldData.Biome", "ExpandWorldData");
    Program.C(info != null && info.GetMethod("Set", BindingFlags.Public | BindingFlags.Static) != null, $"WorldInfo.Set found ({info?.FullName})");
    Program.C(manager != null && manager.GetMethod("TryGetBiome", BindingFlags.Public | BindingFlags.Static) != null, $"BiomeManager.TryGetBiome found ({manager?.FullName})");
    Program.C(ewd.GetType("ExpandWorldData.Api") != null, "Api found");

    // The old full names: they resolve in a flat release and not after 1.79 moved the types (the break Better Continents 0.10.7 fixed, and still the one Expand World Size 1.45 and
    // 1.46 have: tools/ewd-tests mode bridgeews). The proof line Better Continents logs names the types it resolved.
    // (Expand World Data 1.82 put WorldInfo back in the flat namespace and left BiomeManager in ExpandWorldData.Biome: each type is judged by its own namespace)
    bool infoFlat = info!.Namespace == "ExpandWorldData", managerFlat = manager!.Namespace == "ExpandWorldData";
    Program.C((ewd.GetType("ExpandWorldData.WorldInfo") != null) == infoFlat && (ewd.GetType("ExpandWorldData.BiomeManager") != null) == managerFlat,
      $"the old full names: ExpandWorldData.WorldInfo {(infoFlat ? "resolves" : "does not resolve")} and ExpandWorldData.BiomeManager {(managerFlat ? "resolves" : "does not resolve")} in {expected}");
    LogHandler.Clear();
    var proof = EWD.Bind(ewd, expected);
    Program.C(proof.Contains($"WorldInfo = {info!.FullName},") && proof.Contains($"BiomeManager = {manager!.FullName}.") && LogHandler.Has("Applying compatibility") && !LogHandler.Has("[Warning]"),
      $"the proof line names both types and says it applies: {proof}");

    // A later release that moves the type again is still found by name and member, when the type's name is unique.
    Program.C(EWD.FindType(ewd, "WorldInfo", "Set", "No.Such.Namespace") == info, "WorldInfo is found without its namespace");
    Program.C(EWD.FindType(ewd, "BiomeManager", "TryGetBiome", "No.Such.Namespace") == manager, "BiomeManager is found without its namespace");
    Program.C(EWD.FindType(ewd, "NoSuchType", "Set") == null, "a type that does not exist is not found");

    // The binding itself: names both ways, lava, terrain, the minimap height.
    Program.Section("names, lava, terrain and minimap height bind");
    manager!.GetMethod("SetNames", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [new Dictionary<Heightmap.Biome, string>
    {
      [Heightmap.Biome.None] = "None", [Heightmap.Biome.Meadows] = "Meadows", [Heightmap.Biome.Swamp] = "Swamp",
      [Heightmap.Biome.Mountain] = "Mountain", [Heightmap.Biome.BlackForest] = "BlackForest", [Heightmap.Biome.Plains] = "Plains",
      [Heightmap.Biome.AshLands] = "AshLands", [Heightmap.Biome.DeepNorth] = "DeepNorth", [Heightmap.Biome.Ocean] = "Ocean",
      [Heightmap.Biome.Mistlands] = "Mistlands", [(Heightmap.Biome)0x400] = "DeadWastes",
    }]);
    EWD.BindBiomeNames(ewd);
    Program.C(EWD.BindSize(), "WorldInfo.Set binds");

    // 0.11.2: Expand World Data's "Location data" switch, which decides who scales the locations' distance windows on a world laid out to its own size (WorldSizeHelper.PatchLayout).
    Program.Section("Expand World Data's 'Location data' switch is read (0.11.2)");
    var configuration = EWD.FindType(ewd, "Configuration", "DataLocation", "ExpandWorldData");
    var entryField = configuration?.GetField("configDataLocation", BindingFlags.Public | BindingFlags.Static);
    Program.C(configuration?.GetProperty("DataLocation", BindingFlags.Public | BindingFlags.Static)?.PropertyType == typeof(bool) && entryField?.FieldType == typeof(BepInEx.Configuration.ConfigEntry<bool>),
      $"Configuration.DataLocation (static bool) and its entry are found ({configuration?.FullName})");
    if (entryField?.FieldType == typeof(BepInEx.Configuration.ConfigEntry<bool>))
    {
      var bound = entryField.GetValue(null);
      if (bound == null)
        Program.C(EWD.LocationDataOn() == null, "before Expand World Data has bound its configuration the switch reads as unknown (null), never as off");
      try
      {
        var file = new BepInEx.Configuration.ConfigFile(Path.Combine(work, "ewd-location-data-" + mode + ".cfg"), false);
        var entry = file.Bind("1. General", "Location data", false, "Use location data");
        entryField.SetValue(null, entry);
        Program.C(EWD.LocationDataOn() == false, "'Location data' off (Expand World Data's default): read as off, so Better Continents scales the locations' windows");
        Program.C(WorldSizeHelper.ShouldScaleLocationDistances(true, EWD.LocationDataOn()), "... ShouldScaleLocationDistances says so");
        entry.Value = true;
        Program.C(EWD.LocationDataOn() == true && !WorldSizeHelper.ShouldScaleLocationDistances(true, EWD.LocationDataOn()), "'Location data' on: read as on, and Better Continents leaves the windows to Expand World Data");
      }
      finally
      {
        entryField.SetValue(null, bound);
      }
    }
    Program.C(EWD.TryGetBiome("deadwastes", out var added) && added == (Heightmap.Biome)0x400, "EWD.TryGetBiome(\"deadwastes\") = 0x400");
    Program.C(EWD.TryGetName((Heightmap.Biome)0x400, out var name) && name == "DeadWastes", "EWD.TryGetName(0x400) = DeadWastes");
    Program.C(EWD.TryGetBiome("meadows", out var meadows) && meadows == Heightmap.Biome.Meadows, "vanilla names resolve too");
    Program.C(EWD.Terrain(Heightmap.Biome.Meadows) == Heightmap.Biome.Meadows, "a biome with no terrain of its own is its own terrain");
    Program.C(!EWD.IsLavaBiome(Heightmap.Biome.Meadows), "Meadows are not a lava biome");
    Program.C(Math.Abs(EWD.MinimapHeight(35f, Heightmap.Biome.Meadows) - 35f) < 0.01f, "the minimap height of a plain biome is the height");

    // The size: Set reaches WorldInfo's fields (it then reloads the world's data, which this process cannot do; BC only needs the numbers).
    Program.Section("the world's size reaches Expand World Data");
    EWD.RefreshSize(12345f, 12845f, 1f, 1f);
    var radius = (float)info!.GetField("Radius", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
    var total = (float)info.GetField("TotalRadius", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
    Program.C(radius == 12345f && total == 12845f, $"WorldInfo.Radius and TotalRadius follow RefreshSize (got {radius} and {total})");
  }
}
