// Added by Wubarrk on 2026-11-24 for the biome API and the BiomeUpgrade adapter (0.11.0).
// SPDX-License-Identifier: MIT
//
// The overlay's gate and GetBiome patch, the missing-biome guard, "bc upgrade", and the host adapter against the real BiomeUpgrade.dll.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BetterContinents;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using UnityEngine;
using BC = BetterContinents.BetterContinents;

namespace UpgradeTests;

internal static partial class Program
{
  // ----------------------------------------------------------------------------------------------------------------
  // The store: gate, Pregenerate, unknown biome, the GetBiome postfix, the package
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Store()
  {
    Section("the overlay store: the gate decides, Pregenerate and an unknown biome keep it inert");
    // The east half of a 21000 m map, painting a vanilla biome (the names of Expand World Data's are tested in tools/ewd-tests, mode "wastes").
    var overlay = BiomeOverlay.FromMask("Plains", 21000f, 42, (c, r) => c >= 21);
    BiomeOverlayStore.Gate = null;
    BiomeOverlayStore.InPregenerate = false;
    BiomeOverlayStore.Set(overlay, null, null);
    C(BiomeOverlayStore.ResolvedBiome == Heightmap.Biome.Plains && BiomeOverlayStore.Active, "the overlay's biome name resolves against the game's biomes (Plains)");
    C(!BiomeOverlayStore.TryBiome(5000f, 0f, out _), "without a gate (BiomeUpgrade not installed) the overlay is inert, even inside its region");
    BiomeOverlayStore.Gate = (x, z) => true;
    C(BiomeOverlayStore.TryBiome(5000f, 0f, out var biome) && biome == Heightmap.Biome.Plains && !BiomeOverlayStore.TryBiome(-5000f, 0f, out _), "with an open gate the region's points are Plains, the others are not");
    var asked = new List<(float, float)>();
    BiomeOverlayStore.Gate = (x, z) => { asked.Add((x, z)); return x < 8000f; };
    C(BiomeOverlayStore.TryBiome(5000f, 123f, out _) && !BiomeOverlayStore.TryBiome(9000f, 0f, out _) && asked[0] == (5000f, 123f),
      "the gate is asked with the position and can close a point inside the region (it is the pin: explored ground is legacy)");
    asked.Clear();
    BiomeOverlayStore.TryBiome(-5000f, 0f, out _);
    C(asked.Count == 0, "the gate is not asked about a point outside the region (the cheap test first)");
    BiomeOverlayStore.Gate = (x, z) => true;
    BiomeOverlayStore.InPregenerate = true;
    C(!BiomeOverlayStore.TryBiome(5000f, 0f, out _), "while WorldGenerator.Pregenerate runs on this thread the overlay is inert (the streams and rivers it draws stay as before)");
    bool otherThread = false;
    Task.Run(() => otherThread = BiomeOverlayStore.TryBiome(5000f, 0f, out _)).Wait();
    C(otherThread, "...on this thread only: another thread (the terrain builder's) still gets the biome (the flag is [ThreadStatic])");
    BiomeOverlayStore.InPregenerate = false;
    BiomeOverlayStore.Gate = (x, z) => throw new InvalidOperationException("boom");
    C(!BiomeOverlayStore.TryBiome(5000f, 0f, out _), "a gate that throws leaves the ground as it was (a builder thread never gets an exception from it)");
    BiomeOverlayStore.Gate = (x, z) => true;

    var lines = LogHandler.During(() => BiomeOverlayStore.Set(BiomeOverlay.FromMask("Nowhere", 21000f, 4, (c, r) => true), null, null));
    C(BiomeOverlayStore.ResolvedBiome == Heightmap.Biome.None && !BiomeOverlayStore.TryBiome(0f, 0f, out _) && lines.Any(l => l.Contains("[Warning]") && l.Contains("\"Nowhere\"") && l.Contains("does nothing")),
      "a biome the game does not have: the overlay does nothing, and the log says so (a warning, never silent)");
    BiomeOverlayStore.Set(overlay, null, null);

    Section("GetBiome's postfix: the land biome becomes the overlay's; sea, Ashlands and Deep North stay");
    BiomeOverlayStore.Gate = (x, z) => true;
    var results = new Dictionary<Heightmap.Biome, Heightmap.Biome>();
    foreach (var before in new[] { Heightmap.Biome.Meadows, Heightmap.Biome.BlackForest, Heightmap.Biome.Swamp, Heightmap.Biome.Mountain, Heightmap.Biome.Plains, Heightmap.Biome.Mistlands,
               Heightmap.Biome.Ocean, Heightmap.Biome.AshLands, Heightmap.Biome.DeepNorth, Heightmap.Biome.None })
    {
      var result = before;
      BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(5000f, 0f, ref result);
      results[before] = result;
    }
    C(new[] { Heightmap.Biome.Meadows, Heightmap.Biome.BlackForest, Heightmap.Biome.Swamp, Heightmap.Biome.Mountain, Heightmap.Biome.Mistlands }.All(b => results[b] == Heightmap.Biome.Plains) && results[Heightmap.Biome.Plains] == Heightmap.Biome.Plains,
      "Meadows, Black Forest, Swamp, Mountain, Mistlands become the overlay's biome inside the region");
    C(results[Heightmap.Biome.Ocean] == Heightmap.Biome.Ocean && results[Heightmap.Biome.AshLands] == Heightmap.Biome.AshLands && results[Heightmap.Biome.DeepNorth] == Heightmap.Biome.DeepNorth && results[Heightmap.Biome.None] == Heightmap.Biome.None,
      "Ocean, AshLands, DeepNorth and None are left as they were");
    var outside = Heightmap.Biome.Meadows;
    BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(-5000f, 0f, ref outside);
    BiomeOverlayStore.Gate = (x, z) => false;
    var closed = Heightmap.Biome.Meadows;
    BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(5000f, 0f, ref closed);
    C(outside == Heightmap.Biome.Meadows && closed == Heightmap.Biome.Meadows, "outside the region, and where the gate is closed, the biome is the one the world had");
    BiomeOverlayStore.Gate = (x, z) => throw new Exception("x");
    var thrown = Heightmap.Biome.Meadows;
    BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(5000f, 0f, ref thrown);
    C(thrown == Heightmap.Biome.Meadows, "the postfix never throws");

    Section("the package a client receives");
    BiomeOverlayStore.Gate = (x, z) => true;
    var package = BiomeOverlayStore.ServerPackage();
    C(package != null, "a world with an overlay has a package to send");
    BiomeOverlayStore.Set(null, null, null);
    C(BiomeOverlayStore.ServerPackage() == null && !BiomeOverlayStore.Active, "a world without one sends nothing, and the patch is not wanted");
    package!.SetPos(0);
    BiomeOverlayStore.Receive(package);
    C(BiomeOverlayStore.Current != null && BiomeOverlayStore.Current.SameAs(overlay) && BiomeOverlayStore.TryBiome(5000f, 0f, out _), "the client reads the overlay the server wrote, and it applies there");
    var bad = new ZPackage();
    bad.Write(1);
    bad.Write(new byte[] { 1, 2, 3, 4, 5, 6 });
    bad.SetPos(0);
    lines = LogHandler.During(() => BiomeOverlayStore.Receive(bad));
    C(BiomeOverlayStore.Current == null && lines.Any(l => l.Contains("[Error]") && l.Contains("could not be read") && l.Contains("differ from the server's")),
      "an overlay that cannot be read: the client plays without it and the log says its ground will differ from the server's");
    BiomeOverlayStore.Set(null, null, null);
    BiomeOverlayStore.Gate = null;

    Section("the thread-safety of a query");
    BiomeOverlayStore.Set(overlay, null, null);
    BiomeOverlayStore.Gate = (x, z) => x < 8000f;
    long expected = 0;
    for (int i = 0; i < 300_000; i++) if (BiomeOverlayStore.TryBiome(i % 20000 - 10000f, 100f, out _)) expected++;
    var counts = new long[8];
    Parallel.For(0, 8, w =>
    {
      long n = 0;
      for (int i = 0; i < 300_000; i++) if (BiomeOverlayStore.TryBiome(i % 20000 - 10000f, 100f, out _)) n++;
      counts[w] = n;
    });
    C(counts.All(n => n == expected) && expected > 0, $"8 threads x 300,000 queries each find the {expected:N0} points one thread finds");
    long before2 = GC.GetAllocatedBytesForCurrentThread();
    long found = 0;
    for (int i = 0; i < 1_000_000; i++) if (BiomeOverlayStore.TryBiome(i % 20000 - 10000f, 100f, out _)) found++;
    long allocated = GC.GetAllocatedBytesForCurrentThread() - before2;
    C(allocated == 0 && found > 0, $"1,000,000 queries allocate {allocated} bytes");
    BiomeOverlayStore.Set(null, null, null);
    BiomeOverlayStore.Gate = null;
  }

  // ----------------------------------------------------------------------------------------------------------------
  // The missing-biome guard
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Guard()
  {
    Section("the missing-biome guard: a biome of the grid that the dictionary lacks");
    // The game's alt-biome data keeps a BiomeTypeInfo per biome; vanilla reads Biomes[biome] with no TryGetValue.
    var data = new AltBiomeWorldData(4);
    data.Biomes.Remove(Heightmap.Biome.Plains);
    for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) data.PointBiomes[x, y] = Heightmap.Biome.Meadows.ToBiomeIndex();
    data.PointBiomes[2, 2] = Heightmap.Biome.Plains.ToBiomeIndex();
    data.PointHeights[2, 2] = 40f;
    bool threwControl = false;
    try { data.GenerateSectors(); } catch (KeyNotFoundException) { threwControl = true; } catch (Exception) { }
    C(threwControl, "control: the game's GenerateSectors on a grid with a biome missing from its dictionary throws KeyNotFoundException (the failure the guard is for)");

    var data2 = new AltBiomeWorldData(4);
    data2.Biomes.Remove(Heightmap.Biome.Plains);
    for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) data2.PointBiomes[x, y] = Heightmap.Biome.Meadows.ToBiomeIndex();
    data2.PointBiomes[2, 2] = Heightmap.Biome.Plains.ToBiomeIndex();
    data2.PointHeights[2, 2] = 40f;
    List<Heightmap.Biome> added = null;
    var lines = LogHandler.During(() => added = BC.AltBiomeControl.GuardBiomeKeys(data2));
    C(added.Contains(Heightmap.Biome.Plains) && data2.Biomes.ContainsKey(Heightmap.Biome.Plains) && data2.Biomes[Heightmap.Biome.Plains].Biome == Heightmap.Biome.Plains,
      "GuardBiomeKeys adds the missing entry (Plains)");
    C(lines.Any(l => l.Contains("[Warning]") && l.Contains("Plains") && l.Contains("missing from the game's alt-biome dictionary")), "and says so in the log (a warning, never silent)");
    C(BC.AltBiomeControl.GuardBiomeKeys(data2).Count == 0, "a second run adds nothing");
    Exception later = null;
    try { data2.GenerateSectors(); } catch (Exception e) { later = e; }
    C(later is not KeyNotFoundException, $"the game's GenerateSectors now gets past the dictionary (it stops later, on the game state this offline test does not have: {later?.GetType().Name ?? "none"})");

    // A biome index the game cannot convert: told, not thrown.
    var data3 = new AltBiomeWorldData(4);
    data3.PointBiomes[1, 1] = (Heightmap.BiomeIndex)200;
    lines = LogHandler.During(() => BC.AltBiomeControl.GuardBiomeKeys(data3));
    C(lines.Any(l => l.Contains("biome index 200") && l.Contains("cannot convert")), "an index the game has no biome for is reported, not thrown");

    Section("the last net: a KeyNotFoundException out of the sector builder");
    var net = new AltBiomeWorldData(2);
    net.SectorsCalculated = true;
    Exception result = null;
    lines = LogHandler.During(() => result = BC.AltBiomeControl.GuardSectorsFailure(net, new KeyNotFoundException("the given key 'x' was not present")));
    C(result == null && !net.SectorsCalculated && lines.Any(l => l.Contains("[Error]") && l.Contains("WITHOUT alt biomes")), "KeyNotFoundException is swallowed, loudly: the world loads with plain sectors");
    var other = new InvalidOperationException("other");
    C(ReferenceEquals(BC.AltBiomeControl.GuardSectorsFailure(net, other), other) && BC.AltBiomeControl.GuardSectorsFailure(net, null) == null, "any other exception passes through unchanged, and no exception stays none");
  }

  // ----------------------------------------------------------------------------------------------------------------
  // bc upgrade
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Commands(string work)
  {
    Section("bc upgrade: preconditions and words");
    var say = new List<string>();
    void Run(string args) { say.Clear(); BiomeUpgradeCommands.RunLine(args, say.Add); }
    bool Said(string part) => say.Any(l => l.Contains(part));
    var folder = Path.Combine(work, "WorldB");
    var world = new BiomeUpgradeCommands.WorldInfo { Name = "WorldB", Folder = folder, RunsTheWorld = true, UsesBetterContinents = true };
    BiomeUpgradeCommands.CurrentWorld = () => null;
    Run("map wastes.png"); C(Said("no world is loaded"), "no world loaded: said");
    Run("clear"); C(Said("no world is loaded"), "...for clear too");
    Run(""); C(Said("No world is loaded"), "...and the status");
    BiomeUpgradeCommands.CurrentWorld = () => new BiomeUpgradeCommands.WorldInfo { Name = "W", Folder = folder, RunsTheWorld = false, UsesBetterContinents = true };
    Run("map wastes.png"); C(Said("does not run the world"), "a client: refused");
    BiomeUpgradeCommands.CurrentWorld = () => new BiomeUpgradeCommands.WorldInfo { Name = "W", Folder = folder, RunsTheWorld = true, UsesBetterContinents = false };
    Run("map wastes.png"); C(Said("does not use Better Continents") && Said("biomeupgrade"), "a world without Better Continents: refused, pointed at BiomeUpgrade's own command");
    BiomeUpgradeCommands.CurrentWorld = () => new BiomeUpgradeCommands.WorldInfo { Name = "W", Folder = null, RunsTheWorld = true, UsesBetterContinents = true };
    Run("map wastes.png"); C(Said("Steam Cloud"), "a Steam Cloud world: refused");
    BiomeUpgradeCommands.CurrentWorld = () => world;
    Run("frobnicate"); C(Said("'frobnicate' is not a word"), "an unknown word is said, nothing starts");
    Run("map"); C(Said("which picture"), "map with no picture asks which");
    Run("help"); C(say.Count >= 3 && Said("Nothing is written without 'confirm'") && Said("biomeupgrade confirm"), "help says what it does and what comes next");
    Run("map x.png biome=Nowhere"); C(Said("not a biome this game has now") && Said("expand_biomes"), "a biome the game does not have: said, with where it comes from");
    Run("map x.png"); C(Said("not a biome this game has now"), "so does the default (\"wastes\") without Expand World Data's biome");
    C(!Directory.Exists(folder), "nothing was written by any of these");

    Section("bc upgrade clear: dry run, confirm, what stays");
    Run("clear"); C(Said("holds no overlay"), "no sidecar: nothing to clear");
    var overlay = BiomeOverlay.FromMask("wastes", 21000f, 16, (c, r) => c > 10);
    new UpgradeSidecar { State = [1, 2, 3], Overlay = overlay, Note = "n" }.Write(folder);
    var before = File.ReadAllBytes(UpgradeSidecar.PathIn(folder));
    Run("clear"); C(Said("Dry run") && Said("pin protects") && File.ReadAllBytes(UpgradeSidecar.PathIn(folder)).SequenceEqual(before), "dry run: says what it would do, the file is byte for byte the same");
    Run("clear confirm");
    var after = UpgradeSidecar.Read(folder, _ => { });
    C(Said("the overlay is out of the sidecar") && after!.Overlay == null && after.State!.SequenceEqual(new byte[] { 1, 2, 3 }) && File.Exists(UpgradeSidecar.PathIn(folder) + ".old"),
      "confirm: the overlay is gone, BiomeUpgrade's state stays, the old file is kept as .old");
    Run("status");
    C(Said("Sidecar") && Said("upgrade state 3 bytes") && Said("did not start") && Said("Registered biomes (BiomeApi): wastes D99940"), "status: sidecar, state, whether BiomeUpgrade is here, the registered biomes (wastes D99940)");
    BiomeUpgradeCommands.CurrentWorld = () => null;
  }

  // ----------------------------------------------------------------------------------------------------------------
  // The host adapter against the real BiomeUpgrade.dll
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Adapter(string work)
  {
    Section("the host adapter against the folded core: state in the sidecar");
    var buAssembly = typeof(BiomeUpgrade.Core.UpgradeState).Assembly;
    C(buAssembly == typeof(BcUpgradeHost).Assembly, $"the core is in Better Continents' own assembly ({buAssembly.GetName().Name}), not in a DLL of its own");
    var folder = Path.Combine(work, "WorldC");
    C(BcUpgradeHost.LoadStateFrom(folder) == null, "no sidecar: LoadState gives null (the world has no upgrade state)");
    var overlay = BiomeOverlay.FromMask("wastes", 21000f, 24, (c, r) => c < 6);
    new UpgradeSidecar { Overlay = overlay, Note = "staged" }.Write(folder);
    var state = new BiomeUpgrade.Core.UpgradeState(BiomeUpgrade.Core.WorldMode.Upgraded, "wastes", "WorldC", 12345, 10000f, BiomeUpgrade.Core.PinKind.Holes, 0f,
      [new BiomeUpgrade.Core.ZoneId(3, -4), new BiomeUpgrade.Core.ZoneId(-1, 2)], 2, 638000000000000000L, "from a test");
    BcUpgradeHost.SaveStateTo(folder, state);
    var read = BcUpgradeHost.LoadStateFrom(folder);
    C(read != null && read.Mode == BiomeUpgrade.Core.WorldMode.Upgraded && read.BiomeName == "wastes" && read.Seed == 12345 && read.HoleZones.Length == 2 && read.Note == "from a test"
      && read.PaddingZones == 2 && read.CutoverUtcTicks == 638000000000000000L, "SaveState then LoadState: the state comes back (mode, biome, seed, holes, padding, cutover, note)");
    var sidecar = UpgradeSidecar.Read(folder, _ => { });
    C(sidecar!.Overlay != null && sidecar.Overlay.SameAs(overlay) && sidecar.Note == "staged", "saving the state kept the overlay and the note that were there");
    BcUpgradeHost.SaveStateTo(folder, state.With(note: "second"));
    C(File.Exists(UpgradeSidecar.PathIn(folder) + ".old") && BcUpgradeHost.LoadStateFrom(folder)!.Note == "second" && UpgradeState_FromOld(folder).Note == "from a test",
      "a second save keeps the first as .old, the file holds the second");
    // A state that does not parse inside a good envelope.
    new UpgradeSidecar { State = [1, 2, 3, 4, 5], Overlay = overlay }.Write(folder);
    var lines = LogHandler.During(() => { C(BcUpgradeHost.LoadStateFrom(folder) == null, "a state that cannot be parsed: null, the world is treated as having none"); });
    C(lines.Any(l => l.Contains("[Error]") && l.Contains("cannot be read") && l.Contains("keeps the biome out")), "...and the log says the core keeps the biome out of it");

    Section("the adapter: CoversPoint, RealWorldRadius, the gate through the real core");
    var picture = Path.Combine(work, "cover.png");
    using (var image = new Image<Rgba32>(8, 8))
    {
      for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) image[x, y] = x < 4 ? new Rgba32(0xFF, 0xFF, 0x00) : new Rgba32(0, 0, 0);
      image.SaveAsPng(picture);
    }
    var settings = new BC.BetterContinentsSettings { EnabledForThisWorld = true, Version = 12 };
    C(settings.SetBiomePath(picture), "a painted 8 x 8 biome map (Plains on its west half, None on the east) loads");
    var saved = BC.Settings;
    var host = (BiomeUpgrade.Game.IUpgradeHost)new BcUpgradeHost();
    try
    {
      BC.Settings = settings;
      C(host.CoversPoint(-5000f, 0f) && !host.CoversPoint(5000f, 0f), "CoversPoint: true where the painted map has a biome, false on a None pixel");
      BiomeOverlayStore.Set(BiomeOverlay.FromMask("Mistlands", 21000f, 8, (c, r) => c >= 6), null, null);
      C(host.CoversPoint(8000f, 0f), "...and true where the overlay's region is (the relabel service stays out of the whole region)");
      BC.Settings = BC.BetterContinentsSettings.Disabled();
      C(!host.CoversPoint(-5000f, 0f) && !host.CoversPoint(8000f, 0f), "on a world that does not use Better Continents it is always false");
      C(host.RealWorldRadius == 10000f && host.Name == "BetterContinents", "RealWorldRadius is the world's (10000 m at vanilla size); the host's name is BetterContinents");
    }
    finally
    {
      BC.Settings = saved;
      BiomeOverlayStore.Set(null, null, null);
    }
    // The gate through the real core: Register joins BiomeUpgrade (Api.RegisterHost) and opens the gate on Api.IsLegacy, which is true while no state exists.
    string joined = null;
    try
    {
      lines = LogHandler.During(() => BcUpgradeHost.Register());
      joined = lines.FirstOrDefault(l => l.Contains("is part of Better Continents"));
    }
    catch (Exception e)
    {
      Info("Register through the real core threw: " + (e.InnerException ?? e).Message);
    }
    if (joined == null)
      C(false, "NOT ASSESSED -> FAIL: Register could not run against the real core offline (see INFO above)");
    else
    {
      C(BiomeOverlayStore.Gate != null && BiomeOverlayStore.CoreDescribe != null, "Register: the gate and the description are set");
      bool open = BiomeOverlayStore.Gate!(5000f, 0f);
      C(!open, $"the core's real Api.IsLegacy is true without a state (mode {BiomeUpgrade.Game.Api.Mode}): the gate is closed, so an overlay does nothing until the upgrade has run");
      C(BiomeOverlayStore.CoreDescribe!().Contains("upgrade core mode"), $"and the description reads the core's mode: \"{BiomeOverlayStore.CoreDescribe!()}\"");
    }
    BiomeOverlayStore.Gate = null;
    BiomeOverlayStore.CoreDescribe = null;

    Section("the adapter: the backup");
    var root = Path.Combine(work, "worlds_local");
    var world = Path.Combine(root, "Alpha");
    Directory.CreateDirectory(Path.Combine(world, "sub"));
    File.WriteAllText(Path.Combine(world, "_main.1.fwl2"), "fwl");
    File.WriteAllBytes(Path.Combine(world, "_main.1.db2"), new byte[5000]);
    File.WriteAllText(Path.Combine(world, "BetterContinents"), "settings");
    File.WriteAllText(Path.Combine(world, "BetterContinentsUpgrade"), "sidecar");
    File.WriteAllText(Path.Combine(world, "sub", "x.chunk"), "chunk");
    File.WriteAllText(Path.Combine(root, "Alpha.fwl"), "flat");
    File.WriteAllText(Path.Combine(root, "Alpha.db.old"), "flat old");
    File.WriteAllText(Path.Combine(root, "AlphaTwo.fwl"), "another world");
    var target = Path.Combine(work, "backup1");
    var (files, bytes) = BcUpgradeHost.BackupFiles(root, "Alpha", target);
    C(files == 7 && bytes == 3 + 5000 + 8 + 7 + 5 + 4 + 8 && File.Exists(Path.Combine(target, "world", "sub", "x.chunk")) && File.ReadAllText(Path.Combine(target, "flat", "Alpha.fwl")) == "flat"
      && File.Exists(Path.Combine(target, "world", "BetterContinentsUpgrade")), $"the folder (sub-folders, our settings and sidecar included) and the flat files are copied and counted: {files} files, {bytes} bytes");
    C(!Directory.GetFiles(target, "*", SearchOption.AllDirectories).Any(f => f.Contains("AlphaTwo")) && File.ReadAllText(Path.Combine(world, "_main.1.fwl2")) == "fwl",
      "another world with a longer name is not taken, and the world itself is untouched");
    bool threw = false;
    try { BcUpgradeHost.BackupFiles(root, "Nobody", Path.Combine(work, "backup2")); } catch (FileNotFoundException) { threw = true; }
    C(threw && !Directory.Exists(Path.Combine(work, "backup2")), "a world with nothing found: the backup throws (the core then refuses to start), and writes nothing");
    threw = false;
    try { BcUpgradeHost.BackupFiles(root, "Alpha", target); } catch (IOException) { threw = true; }
    C(threw, "a backup folder that exists is never overwritten (File.Copy without overwrite)");
  }

  static BiomeUpgrade.Core.UpgradeState UpgradeState_FromOld(string folder) =>
    BiomeUpgrade.Core.UpgradeState.FromBytes(UpgradeSidecar.FromBytes(File.ReadAllBytes(UpgradeSidecar.PathIn(folder) + ".old")).State!);

  static string Md5(string path)
  {
    using var md5 = System.Security.Cryptography.MD5.Create();
    using var stream = File.OpenRead(path);
    return string.Concat(md5.ComputeHash(stream).Select(b => b.ToString("x2")));
  }
}
