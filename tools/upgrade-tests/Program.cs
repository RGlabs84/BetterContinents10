// Added by Wubarrk on 2026-11-24 for the biome API and the BiomeUpgrade adapter (0.11.0).
// SPDX-License-Identifier: MIT
//
// Offline checks (no game, no Expand World Data) of the new logic of 0.11.0; see UpgradeTests.csproj. Every check prints PASS or FAIL; the last line is
// "upgrade-tests: N/M checks passed". A check that needs Expand World Data's names (the biome "wastes") is in tools/ewd-tests, mode "wastes".
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Threading.Tasks;
using BetterContinents;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using UnityEngine;
using BC = BetterContinents.BetterContinents;

namespace UpgradeTests;

internal sealed class LogHandler : ILogHandler
{
  public static readonly List<string> Lines = [];
  public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
  {
    lock (Lines) Lines.Add($"[{logType}] " + (args == null || args.Length == 0 ? format : string.Format(format, args)));
  }
  public void LogException(Exception exception, UnityEngine.Object context)
  {
    lock (Lines) Lines.Add("[Exception] " + exception.GetType().Name + ": " + exception.Message);
  }
  public static List<string> During(Action action)
  {
    int start;
    lock (Lines) start = Lines.Count;
    action();
    lock (Lines) return [.. Lines.Skip(start)];
  }
}

internal static partial class Program
{
  // libs-Tools: the folder beside the mod's own (found by walking up from this program, so the suite runs wherever the tree is checked out: the Windows PC keeps the mods
  // under WubarrkCODING\ValheimMods, the Linux box had them flat); the Linux box's path when that is not there. Up to 0.11.2 only the Linux path was tried, and on Windows the
  // game's Steamworks assembly and the lab's Jotunn were never found: four checks failed for that reason alone.
  const string LinuxLibs = "/home/rohan/WubarrkCODING/libs-Tools";
  static readonly string Libs = LibsHere();
  internal static int checks, failures;
  internal static void C(bool ok, string what)
  {
    checks++;
    if (!ok) failures++;
    System.Console.WriteLine((ok ? "  PASS " : "  FAIL ") + what);
  }
  internal static void Info(string s) => System.Console.WriteLine("  INFO " + s);
  internal static void Section(string s) => System.Console.WriteLine("== " + s);

  static int Main(string[] args)
  {
    var dirs = new[]
    {
      AppContext.BaseDirectory, Libs + "/1.0/client", Libs, Libs + "/BepInEx/core",
      "/home/rohan/.local/share/Steam/steamapps/common/Valheim/valheim_Data/Managed",
      @"C:\Program Files (x86)\Steam\steamapps\common\Valheim\valheim_Data\Managed",
    };
    AssemblyLoadContext.Default.Resolving += (context, name) =>
    {
      var file = name.Name == "com.rlabrecque.steamworks.net" ? "steamworks.net" : name.Name;
      foreach (var dir in dirs)
      {
        var path = Path.Combine(dir, file + ".dll");
        if (File.Exists(path))
          return context.LoadFromAssemblyPath(path);
      }
      return null;
    };
    // dotnet run -c Release -- plant <world folder> native|off|clear <biome> <seed> <world name> [radius]: a control state in a world's upgrade sidecar (the lab's 'Native' control).
    if (args.Length > 0 && args[0] == "plant")
      return Plant(args);
    return Run();
  }

  // The world's folder gets BetterContinentsUpgrade with the state in section 1 (the overlay and anything else already in it stay). A world that has the file is Better Continents' for the
  // upgrade core (BcUpgradeHost.Owns), so the state is read from it whether or not the world has Better Continents settings. native: mode Native (the world "was created with the biome");
  // off: mode Off; clear: no state.
  static int Plant(string[] args)
  {
    if (args.Length < 3)
    {
      System.Console.WriteLine("usage: plant <world folder> native|off|clear <biome> <seed> <world name> [radius]");
      return 2;
    }
    var folder = args[1];
    var mode = args[2].ToLowerInvariant();
    var sidecar = UpgradeSidecar.Read(folder, line => System.Console.WriteLine("  note: " + line)) ?? new UpgradeSidecar();
    if (mode == "clear")
      sidecar.State = null;
    else
    {
      string biome = args.Length > 3 ? args[3] : "wastes";
      int seed = args.Length > 4 ? int.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) : 0;
      string world = args.Length > 5 ? args[5] : Path.GetFileName(folder.TrimEnd('/', '\\'));
      float radius = args.Length > 6 ? float.Parse(args[6], System.Globalization.CultureInfo.InvariantCulture) : 10000f;
      var state = mode == "native" ? BiomeUpgrade.Core.UpgradeState.Native(biome, world, seed, radius, DateTime.UtcNow.Ticks, "planted control (tools/upgrade-tests plant)")
        : mode == "off" ? new BiomeUpgrade.Core.UpgradeState(BiomeUpgrade.Core.WorldMode.Off, biome, world, seed, radius, BiomeUpgrade.Core.PinKind.None, 0f, [], 0, DateTime.UtcNow.Ticks, "planted control (tools/upgrade-tests plant)")
        : null;
      if (state == null)
      {
        System.Console.WriteLine("mode must be native, off or clear");
        return 2;
      }
      sidecar.State = state.ToBytes();
    }
    sidecar.Write(folder);
    System.Console.WriteLine($"planted: {mode} in {UpgradeSidecar.PathIn(folder)}");
    return 0;
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  static int Run()
  {
    UnityEngine.Debug.unityLogger.logHandler = new LogHandler();
    var work = Path.Combine(Path.GetTempPath(), "bc-upgrade-tests-" + Environment.ProcessId);
    Directory.CreateDirectory(work);
    try
    {
      Fields();
      Overlays();
      Sidecars(work);
      Store();
      Guard();
      Commands(work);
      Adapter(work);
      Fold();
      JoinGateChecks();
      UpgradeOnly(work);
      LiveOverlay(work);
      Poles(work);
      Review(work);
      JotunnChecks();
    }
    catch (Exception e)
    {
      C(false, "unexpected exception: " + e);
    }
    finally
    {
      try { Directory.Delete(work, true); } catch { }
    }
    System.Console.WriteLine($"upgrade-tests: {checks - failures}/{checks} checks passed");
    return failures == 0 ? 0 : 1;
  }

  // ----------------------------------------------------------------------------------------------------------------
  // The distance field against brute force
  // ----------------------------------------------------------------------------------------------------------------
  // The signed distance in metres the field must hold at a cell: the exact Euclidean distance (in cells) to the nearest cell on the other side of the border, less half a
  // cell, positive inside and negative outside; the whole map's width when there is no other side.
  static float Brute(bool[,] mask, int n, float cell, int c, int r)
  {
    bool inside = mask[c, r];
    double best = double.MaxValue;
    for (int r2 = 0; r2 < n; r2++)
      for (int c2 = 0; c2 < n; c2++)
        if (mask[c2, r2] != inside)
          best = Math.Min(best, Math.Sqrt((double)(c - c2) * (c - c2) + (double)(r - r2) * (r - r2)));
    if (best == double.MaxValue)
      return inside ? n * cell : -n * cell;
    float value = (float)((best - 0.5) * cell);
    return inside ? value : -value;
  }

  static bool[,] RandomMask(System.Random rng, int n)
  {
    var mask = new bool[n, n];
    switch (rng.Next(4))
    {
      case 0:   // noise
        double density = rng.NextDouble();
        for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) mask[c, r] = rng.NextDouble() < density;
        break;
      case 1:   // discs
        for (int k = 0; k < 1 + rng.Next(4); k++)
        {
          double cx = rng.NextDouble() * n, cy = rng.NextDouble() * n, rad = 1 + rng.NextDouble() * n / 3;
          for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (Math.Sqrt((c - cx) * (c - cx) + (r - cy) * (r - cy)) < rad) mask[c, r] = true;
        }
        break;
      case 2:   // a band across the map (touches the grid's edge)
        int lo = rng.Next(n), hi = lo + 1 + rng.Next(n);
        for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) mask[c, r] = c >= lo && c < hi;
        break;
      default:  // one cell, or all of it, or none
        int pick = rng.Next(3);
        if (pick == 0) mask[rng.Next(n), rng.Next(n)] = true;
        else if (pick == 1) for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) mask[c, r] = true;
        break;
    }
    return mask;
  }

  static float CellX(int c, int n, float total) => (c + 0.5f) / n * total - total / 2f;

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Fields()
  {
    Section("the distance field against brute force");
    var rng = new System.Random(20261124);
    int masks = 0, cells = 0, wrong = 0;
    double worst = 0;
    for (int m = 0; m < 120; m++)
    {
      int n = 1 + rng.Next(24);
      float total = n * (1 + rng.Next(30));
      float cell = total / n;
      var mask = RandomMask(rng, n);
      var field = RegionField.Build(n, total, (c, r) => mask[c, r]);
      masks++;
      for (int r = 0; r < n; r++)
        for (int c = 0; c < n; c++)
        {
          cells++;
          var want = Brute(mask, n, cell, c, r);
          var got = field.CellValue(c, r);
          worst = Math.Max(worst, Math.Abs(got - want) / cell);
          if (Math.Abs(got - want) > 1e-3 * cell)
            wrong++;
        }
    }
    C(wrong == 0, $"{cells} cells of {masks} random masks (1 to 24 cells across, noise, discs, bands, one cell, none, all) equal the brute-force distance: {wrong} wrong, worst {worst:0.0000000} cell");

    // The instrument can fail: the same field against the brute-force distance of a mask moved by one cell is wrong somewhere.
    {
      var mask = new bool[16, 16];
      for (int r = 4; r < 10; r++) for (int c = 3; c < 12; c++) mask[c, r] = true;
      var moved = new bool[16, 16];
      for (int r = 0; r < 16; r++) for (int c = 1; c < 16; c++) moved[c, r] = mask[c - 1, r];
      var field = RegionField.Build(16, 160f, (c, r) => mask[c, r]);
      int differ = 0;
      for (int r = 0; r < 16; r++) for (int c = 0; c < 16; c++) if (Math.Abs(field.CellValue(c, r) - Brute(moved, 16, 10f, c, r)) > 1e-3f * 10f) differ++;
      C(differ > 0, $"control: the field of a mask against the brute force of that mask moved one cell east differs at {differ} of 256 cells (the check can fail)");
    }

    Section("queries: cell middles, border, continuity");
    {
      var mask = new bool[32, 32];
      for (int r = 0; r < 32; r++) for (int c = 0; c < 32; c++) mask[c, r] = Math.Sqrt((c - 11.5) * (c - 11.5) + (r - 14.0) * (r - 14.0)) < 8.7;
      float total = 3200f, cell = 100f;
      var field = RegionField.Build(32, total, (c, r) => mask[c, r]);
      int bad = 0;
      for (int r = 0; r < 32; r++)
        for (int c = 0; c < 32; c++)
        {
          float x = CellX(c, 32, total), z = CellX(r, 32, total);
          if (Math.Abs(field.SignedDistance(x, z) - field.CellValue(c, r)) > 1e-2f) bad++;
          if (field.Covers(x, z) != mask[c, r]) bad++;
          if (mask[c, r] ? field.EdgeDistance(x, z) <= 0f : field.EdgeDistance(x, z) != 0f) bad++;
        }
      C(bad == 0, $"at every cell's middle (1024) the query is the cell's value, Covers is the mask, EdgeDistance is positive inside and 0 outside ({bad} wrong)");
      var rnd = new System.Random(7);
      int steep = 0, samples = 0;
      for (int k = 0; k < 20000; k++)
      {
        float x = (float)(rnd.NextDouble() - 0.5) * total * 1.1f, z = (float)(rnd.NextDouble() - 0.5) * total * 1.1f;
        float ang = (float)(rnd.NextDouble() * Math.PI * 2), d = (float)(rnd.NextDouble() * cell);
        float a = field.SignedDistance(x, z), b = field.SignedDistance(x + MathF.Cos(ang) * d, z + MathF.Sin(ang) * d);
        samples++;
        if (Math.Abs(a - b) > 1.45f * d + 1e-3f) steep++;
      }
      C(steep == 0, $"continuity: {samples} pairs of points up to a cell apart (some past the map's edge) differ by at most 1.45 x their distance ({steep} steeper)");
      // Against the true distance from the disc's border: a cell in 100 m cells, so within a cell.
      var worstTrue = 0.0;
      for (int k = 0; k < 4000; k++)
      {
        float x = (float)(rnd.NextDouble() - 0.5) * total * 0.9f, z = (float)(rnd.NextDouble() - 0.5) * total * 0.9f;
        // The mask's disc, in metres: centre (11.5 + 0.5, 14 + 0.5) cells, radius 8.7 cells.
        double cx = CellX(11, 32, total) + cell / 2, cz = CellX(14, 32, total) + cell / 2;
        double trueSigned = (8.7 * cell) - Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
        worstTrue = Math.Max(worstTrue, Math.Abs(field.SignedDistance(x, z) - trueSigned));
      }
      C(worstTrue <= 1.5 * cell, $"against the true distance to the disc's border the field is within {worstTrue / cell:0.00} cells (a pixelated disc's error is under 1.5)");
    }

    Section("no region, all region, the grid's edge, one cell");
    {
      var none = RegionField.Build(8, 80f, (c, r) => false);
      var all = RegionField.Build(8, 80f, (c, r) => true);
      C(none.InsideCells == 0 && none.EdgeDistance(0, 0) == 0f && !none.Covers(0, 0) && none.EdgeDistance(30, -30) == 0f, "no cell inside: no point is covered, EdgeDistance is 0");
      C(all.InsideCells == 64 && all.Covers(35, -35) && all.EdgeDistance(0, 0) == 80f, "every cell inside: every point is covered, the distance is the map's width (there is no border; the map's edge is not one)");
      var half = RegionField.Build(8, 80f, (c, r) => c < 4);
      C(half.Covers(-39f, 0f) && half.EdgeDistance(-39f, 0f) > 34f && half.EdgeDistance(-39f, 0f) < 45f && !half.Covers(39f, 0f),
        $"the west half of the map: its far-west edge is about 40 m from the border, not 0 (got {half.EdgeDistance(-39f, 0f):0.0})");
      var one = RegionField.Build(5, 50f, (c, r) => c == 2 && r == 2);
      C(one.Covers(0, 0) && Math.Abs(one.EdgeDistance(0, 0) - 5f) < 1e-3f && !one.Covers(10.1f, 0f), $"one cell: 5 m (half a cell) at its middle (got {one.EdgeDistance(0, 0):0.000})");
      C(RegionField.SizeFor(16384) == 2048 && RegionField.SizeFor(512) == 512 && RegionField.SizeFor(0) == 1, "the grid is the map's size up to 2048 cells");
      bool threw = false;
      try { RegionField.Build(0, 10f, (c, r) => true); } catch (ArgumentOutOfRangeException) { threw = true; }
      C(threw, "a grid of no cells is refused");
    }

    Section("allocation, threads and size");
    {
      var big = new Stopwatch();
      big.Start();
      var f = RegionField.Build(2048, 21000f, (c, r) => { double dx = c - 1024, dy = r - 1024; return dx * dx + dy * dy < 600 * 600 || (c > 1500 && r < 700); });
      big.Stop();
      Info($"Build of a 2048 x 2048 field: {big.ElapsedMilliseconds} ms, {f.InsideCells:N0} cells inside, a cell is {f.CellMetres:0.00} m");
      C(f.Size == 2048 && f.CellMetres > 10.2f && f.CellMetres < 10.3f, "a 21000 m map in 2048 cells is a cell of about 10.25 m");
      // warm up
      float sink = 0;
      for (int i = 0; i < 1000; i++) sink += f.EdgeDistance(i, -i) + (f.Covers(i, i) ? 1 : 0);
      long before = GC.GetAllocatedBytesForCurrentThread();
      for (int i = 0; i < 3_000_000; i++)
      {
        float x = (i % 2000) * 10f - 10000f, z = (i / 2000 % 2000) * 10f - 10000f;
        sink += f.EdgeDistance(x, z) + f.SignedDistance(z, x) + (f.Covers(x, z) ? 1f : 0f);
      }
      long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
      C(allocated == 0, $"9,000,000 queries (EdgeDistance, SignedDistance, Covers) allocate {allocated} bytes (sink {sink:0})");
      var expected = new double[8];
      var got = new double[8];
      double Sum(int worker)
      {
        double total = 0;
        for (int i = 0; i < 400_000; i++)
        {
          float x = ((i * 7 + worker) % 2100) * 10f - 10500f, z = ((i * 13 + worker * 3) % 2100) * 10f - 10500f;
          total += f.EdgeDistance(x, z);
        }
        return total;
      }
      for (int w = 0; w < 8; w++) expected[w] = Sum(w);
      Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, w => got[w] = Sum(w));
      C(expected.SequenceEqual(got), "eight threads reading the same field at once get the answers one thread gets (3,200,000 queries)");
    }
  }

  // ----------------------------------------------------------------------------------------------------------------
  // The overlay and its saved form
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Overlays()
  {
    Section("the overlay: cells, saved form, forward compatibility, damage");
    var rng = new System.Random(99);
    int cases = 0, bad = 0;
    for (int m = 0; m < 60; m++)
    {
      int n = 1 + rng.Next(40);
      var mask = RandomMask(rng, n);
      float total = 21000f;
      var overlay = BiomeOverlay.FromMask("wastes", total, n, (c, r) => mask[c, r]);
      var bytes = overlay.ToBytes();
      var back = BiomeOverlay.FromBytes(bytes);
      cases++;
      long count = 0;
      for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (mask[c, r]) count++;
      if (!back.SameAs(overlay) || back.Count != count || overlay.Count != count || back.BiomeName != "wastes" || back.Size != n || back.TotalSize != total)
        bad++;
      for (int r = 0; r < n; r++)
        for (int c = 0; c < n; c++)
          if (back.Contains(CellX(c, n, total), CellX(r, n, total)) != mask[c, r])
            bad++;
    }
    C(bad == 0, $"{cases} random overlays (1 to 40 cells across) read back the same cells, count, name, size and span; Contains is the mask at every cell's middle ({bad} wrong)");
    {
      var o = BiomeOverlay.FromMask("wastes", 1000f, 10, (c, r) => c < 5);
      C(!o.Contains(-501f, 0f) && !o.Contains(0f, 501f) && !o.Contains(float.NaN, 0f) && o.Contains(-499f, 0f) && !o.Contains(499f, 0f) && !o.Contains(500f, 0f),
        "outside the span, NaN and the far edge are not in the region; inside the west half is");
      var runs = BiomeOverlay.FromMask("wastes", 21000f, 2048, (c, r) => (c - 1024) * (c - 1024) + (r - 1024) * (r - 1024) < 500 * 500);
      Info($"an overlay of one disc on 2048 x 2048 cells ({runs.Count:N0} cells) is {runs.ToBytes().Length:N0} bytes saved");
      C(runs.ToBytes().Length < 40_000, "a round region saves in runs: well under the 524,288 bytes of its bits");
    }
    {
      var o = BiomeOverlay.FromMask("wastes", 21000f, 12, (c, r) => c + r > 8);
      var bytes = o.ToBytes();
      // A later version that appends fields after the ones this one knows (the length says how long the body is), with its own checksum.
      var body = new byte[BitConverter.ToInt32(bytes, 8)];
      Array.Copy(bytes, 12, body, 0, body.Length);
      var longer = body.Concat(new byte[] { 1, 2, 3, 4, 5, 6, 7 }).ToArray();
      var next = new List<byte>();
      next.AddRange(bytes.Take(4));
      next.AddRange(BitConverter.GetBytes(2));
      next.AddRange(BitConverter.GetBytes(longer.Length));
      next.AddRange(longer);
      next.AddRange(BitConverter.GetBytes(Crc32.Compute(longer, 0, longer.Length)));
      BiomeOverlay? read = null;
      try { read = BiomeOverlay.FromBytes(next.ToArray()); } catch (Exception) { }
      C(read != null && read.SameAs(o), "a format-2 overlay that appends fields reads here (formats are read with >=, the extra bytes ignored)");
      int notCaught = 0, threw = 0;
      for (int cut = 0; cut < bytes.Length; cut++)
      {
        try { BiomeOverlay.FromBytes(bytes.Take(cut).ToArray()); notCaught++; }
        catch (InvalidDataException) { threw++; }
        catch (Exception) { notCaught++; }
      }
      C(notCaught == 0 && threw == bytes.Length, $"cut anywhere (0 to {bytes.Length - 1} bytes) the overlay is refused with InvalidDataException, nothing else ({threw} of {bytes.Length})");
      int accepted = 0, tried = 0;
      for (int i = 0; i < bytes.Length; i++)
      {
        if (i >= 4 && i < 8) continue;   // the version: a larger one is read (>=)
        var copy = (byte[])bytes.Clone();
        copy[i] ^= 0x5A;
        tried++;
        try { BiomeOverlay.FromBytes(copy); accepted++; } catch (InvalidDataException) { }
      }
      C(accepted == 0, $"a byte changed anywhere but in the version is caught ({tried} bytes tried, {accepted} accepted)");
      var v0 = (byte[])bytes.Clone();
      BitConverter.GetBytes(0).CopyTo(v0, 4);
      bool refused = false;
      try { BiomeOverlay.FromBytes(v0); } catch (InvalidDataException) { refused = true; }
      C(refused, "format 0 is refused");
      var wrongMagic = (byte[])bytes.Clone();
      wrongMagic[0] = (byte)'X';
      refused = false;
      try { BiomeOverlay.FromBytes(wrongMagic); } catch (InvalidDataException) { refused = true; }
      C(refused, "bytes that are not an overlay are refused");
      C(Crc32.Compute(System.Text.Encoding.ASCII.GetBytes("123456789"), 0, 9) == 0xCBF43926u, "Crc32 of \"123456789\" is the standard check value CBF43926");
    }
    {
      bool threw = false;
      try { BiomeOverlay.FromMask("", 100f, 4, (c, r) => true); } catch (ArgumentException) { threw = true; }
      bool threw2 = false;
      try { BiomeOverlay.FromMask("wastes", 100f, BiomeOverlay.MaxSize + 1, (c, r) => false); } catch (ArgumentOutOfRangeException) { threw2 = true; }
      C(threw && threw2, "an overlay with no biome name, or more than 8192 cells across, is refused");
    }
  }

  // ----------------------------------------------------------------------------------------------------------------
  // The upgrade sidecar
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Sidecars(string work)
  {
    Section("the upgrade sidecar: sections, unknown sections, damage, atomic write");
    var overlay = BiomeOverlay.FromMask("wastes", 21000f, 16, (c, r) => c > 9);
    var state = new byte[] { 9, 8, 7, 6, 5, 4, 3, 2, 1, 0, 255 };
    var file = new UpgradeSidecar { State = state, Overlay = overlay, Note = "from wastes.png" };
    var bytes = file.ToBytes();
    var back = UpgradeSidecar.FromBytes(bytes);
    C(back.State!.SequenceEqual(state) && back.Overlay!.SameAs(overlay) && back.Note == "from wastes.png" && back.OverlayError == null,
      "state bytes (opaque), overlay and note read back");
    C(UpgradeSidecar.FromBytes(new UpgradeSidecar().ToBytes()).IsEmpty && new UpgradeSidecar().IsEmpty, "an empty sidecar saves and reads back empty");

    // A section of a later version: id 9, kept and written back as it was.
    var later = ReSection(bytes, 9, [1, 2, 3, 4, 5]);
    var readLater = UpgradeSidecar.FromBytes(later);
    var again = UpgradeSidecar.FromBytes(readLater.ToBytes());
    C(readLater.State!.SequenceEqual(state) && Sections(readLater.ToBytes()).ContainsKey(9) && Sections(readLater.ToBytes())[9].SequenceEqual(new byte[] { 1, 2, 3, 4, 5 })
      && again.Overlay!.SameAs(overlay), "a section this version does not know (id 9) is skipped on reading and written back unchanged");

    // A damaged overlay section inside a good envelope: the state and note still read, the overlay's bytes are kept and written back.
    var garbage = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF, 0, 1, 2 };
    var damaged = ReSection(bytes, 2, garbage);
    var readDamaged = UpgradeSidecar.FromBytes(damaged);
    C(readDamaged.State!.SequenceEqual(state) && readDamaged.Overlay == null && readDamaged.OverlayError != null && readDamaged.OverlayAsRead!.SequenceEqual(garbage)
      && Sections(readDamaged.ToBytes())[2].SequenceEqual(garbage), "an overlay this version cannot parse: error kept, the state still reads, the overlay's bytes are written back as they were");

    // The envelope itself.
    int escaped = 0, caught = 0;
    for (int i = 0; i < bytes.Length; i++)
    {
      if (i >= 4 && i < 8) continue;
      var copy = (byte[])bytes.Clone();
      copy[i] ^= 0x33;
      try { UpgradeSidecar.FromBytes(copy); escaped++; } catch (InvalidDataException) { caught++; }
    }
    C(escaped == 0, $"a byte changed anywhere in the envelope but its version is caught ({caught} tried, {escaped} accepted)");
    int cutOk = 0;
    for (int cut = 0; cut < bytes.Length; cut++)
      try { UpgradeSidecar.FromBytes(bytes.Take(cut).ToArray()); cutOk++; } catch (InvalidDataException) { }
    C(cutOk == 0, $"an envelope cut anywhere is refused ({bytes.Length} cuts, {cutOk} accepted)");

    // Files.
    var folder = Path.Combine(work, "WorldA");
    var warnings = new List<string>();
    C(UpgradeSidecar.Read(folder, warnings.Add) == null && warnings.Count == 0, "no sidecar in a folder that has none (and no folder): null, no warning");
    file.Write(folder);
    var path = UpgradeSidecar.PathIn(folder);
    C(File.Exists(path) && !File.Exists(path + ".new") && !File.Exists(path + ".old") && Path.GetExtension(path) == "", "written: the file, no .new left, no .old yet, and no extension (the save scanner ignores it)");
    var second = new UpgradeSidecar { State = [1, 1, 1], Overlay = overlay };
    second.Write(folder);
    C(File.Exists(path + ".old") && UpgradeSidecar.FromBytes(File.ReadAllBytes(path + ".old")).State!.SequenceEqual(state) && UpgradeSidecar.Read(folder, warnings.Add)!.State!.SequenceEqual(new byte[] { 1, 1, 1 }),
      "a second write keeps the first as .old and the file is the new one");
    File.WriteAllBytes(path, bytes.Take(bytes.Length - 3).ToArray());
    warnings.Clear();
    var fallback = UpgradeSidecar.Read(folder, warnings.Add);
    C(fallback != null && fallback.State!.SequenceEqual(state) && warnings.Count == 1 && warnings[0].Contains("previous copy"), "a damaged file reads the .old (the last good one) and says so");
    File.Delete(path + ".old");
    warnings.Clear();
    C(UpgradeSidecar.Read(folder, warnings.Add) == null && warnings.Count == 1 && warnings[0].Contains("no biome upgrade"), "a damaged file with no .old: null and a warning, the world is treated as having no upgrade");
    // Writing over the damaged one still works.
    second.Write(folder);
    C(UpgradeSidecar.Read(folder, warnings.Add)!.State!.SequenceEqual(new byte[] { 1, 1, 1 }), "and a new write replaces the damaged file");
  }

  static Dictionary<int, byte[]> Sections(byte[] envelope)
  {
    var result = new Dictionary<int, byte[]>();
    int length = BitConverter.ToInt32(envelope, 8);
    int pos = 12;
    int count = BitConverter.ToInt32(envelope, pos);
    pos += 4;
    for (int i = 0; i < count; i++)
    {
      int id = BitConverter.ToInt32(envelope, pos);
      int len = BitConverter.ToInt32(envelope, pos + 4);
      result[id] = envelope.Skip(pos + 8).Take(len).ToArray();
      pos += 8 + len;
    }
    return result;
  }

  // The envelope with section `id` set to these bytes (another section's bytes kept), through the same format the writer uses.
  static byte[] ReSection(byte[] envelope, int id, byte[] content)
  {
    var sections = Sections(envelope);
    sections[id] = content;
    var body = new List<byte>();
    body.AddRange(BitConverter.GetBytes(sections.Count));
    foreach (var kv in sections.OrderBy(kv => kv.Key))
    {
      body.AddRange(BitConverter.GetBytes(kv.Key));
      body.AddRange(BitConverter.GetBytes(kv.Value.Length));
      body.AddRange(kv.Value);
    }
    var all = new List<byte>();
    all.AddRange(envelope.Take(4));
    all.AddRange(BitConverter.GetBytes(BitConverter.ToInt32(envelope, 4)));
    all.AddRange(BitConverter.GetBytes(body.Count));
    all.AddRange(body);
    all.AddRange(BitConverter.GetBytes(Crc32.Compute(body.ToArray(), 0, body.Count)));
    return all.ToArray();
  }
}
