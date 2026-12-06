// Added by Wubarrk on 2026-11-24 for the pole shader swap (0.11.0, stage 2 + 3: the patcher inside Better Continents), and modified on 2026-12-06 for several sets of copies in one run (0.11.2: the three looks).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace BetterContinents;

// THE ONE-TIME PATCH AND ITS CACHE. The swap needs patched copies of five of the game's shaders; Iron Gate's shaders are never shipped, so each player's own copy of the game is
// patched here, once, on a background thread, and the result is kept in a cache folder:
//
//   <BepInEx cache>/BetterContinents/poleshaders/<bundle>-<md5 of the bundle file, 12 hex>-<Generation>-p<platforms>_pole<S>
//
// The name is the key: the game's bundle (its content hash, so a game update makes a new key), what the copies are made like (Generation: a file of another generation is not
// used, and is deleted once this one's file is made), the graphics platforms the bundle holds (4 = Direct3D, 15 = GLCore, 18 = Vulkan; fixed by the
// bundle, so part of the name for the record), and S. A file that is there is used as it is: nothing is patched again. A failure (a guard, an exception, a bundle this does not know) writes
// "<same name>.failed" with this Better Continents' version and the reason, deletes the partial file, and keeps the game's own shaders; the next start does not try again until
// Better Continents is another version (the patcher may have changed) or the player deletes the marker.
//
// 0.11.2: one run can make several sets of copies, one after another (the three looks of a world whose Deep North and Ashlands are painted: PoleRings.Neither, DeepEverywhere,
// AshEverywhere; file names end in _pole1nn, _pole1an, _pole1na). A plain stretch is a run of one set, named as before (_pole2).
//
// The work runs on one low-priority thread and touches no Unity object: the paths are read on the main thread first, and the log lines go through a queue the main thread drains.
internal static class PoleShaderCache
{
  /// <summary>The bundles that hold the shaders, by the file name the game gives them in StreamingAssets/SoftRef/Bundles, and the shaders to copy from each.</summary>
  internal static readonly (string Bundle, string[] Shaders)[] Targets =
  [
    ("b7b69eaf", ["Custom/Heightmap"]),
    ("c4210710", ["Custom/Vegetation", "Custom/StaticRock", "Custom/Piece"]),
    ("eb7a4308", ["Custom/Water"]),
  ];

  internal enum Phase { Idle, Running, Done, Failed }

  private sealed class Run
  {
    public volatile Phase Phase = Phase.Running;
    public string Key = "";
    public string Folder = "";
    public readonly ConcurrentQueue<string> Log = new();
    public readonly List<string> Files = [];   // written under a lock by the worker, read when Phase is Done
    public readonly Dictionary<string, List<string>> FilesByTag = [];   // the same files, by the set they belong to (PoleRings.Tag); under the same lock
    public string Failure = "";
    public long Milliseconds;
  }

  private static Run? run;
  /// <summary>Where the one-time patch for stretch s is (Idle: not started for this s).</summary>
  internal static Phase StateFor(PoleRings s) => StateFor(s.Tag);
  /// <summary>The same for a run of several sets (Key).</summary>
  internal static Phase StateFor(string key) => run != null && run.Key == key ? run.Phase : Phase.Idle;
  internal static string FailureText => run?.Failure ?? "";

  internal static string Tag(double s) => "_pole" + PoleShaderPatcher.G(s);
  internal static string Tag(PoleRings rings) => "_pole" + rings.Tag;
  /// <summary>What names a run: its sets' tags ("2"; "1nn+1an+1na").</summary>
  internal static string Key(IEnumerable<PoleRings> sets) => string.Join("+", sets.Select(r => r.Tag));

  /// <summary>What the copies in a cache file are made like. "n" (0.11.1): they keep the game's own shader names. 0.11.0's files have no generation in their name: their copies are
  /// renamed "&lt;name&gt; (pole xS)", which other mods do not recognise, so they are made again rather than used.</summary>
  internal const string Generation = "n";

  /// <summary>The start of a cache file's name for one game bundle (its content hash, 12 hex) in this generation.</summary>
  internal static string Prefix(string bundle, string md5) => $"{bundle}-{md5.Substring(0, 12)}-{Generation}-p";

  /// <summary>Starts the one-time patch for stretch s if it is not running or done for it. Main thread. bundlesDir = StreamingAssets/SoftRef/Bundles. Returns false when it cannot start.</summary>
  internal static bool Begin(PoleRings s, string bundlesDir, string cacheFolder, bool includeWater, string version) => Begin([s], bundlesDir, cacheFolder, includeWater, version);

  /// <summary>The same for several sets of copies, made one after another in one run.</summary>
  internal static bool Begin(PoleRings[] sets, string bundlesDir, string cacheFolder, bool includeWater, string version)
  {
    if (run is { Phase: Phase.Running }) return true;
    string key = Key(sets);
    if (run != null && run.Key == key && run.Folder == cacheFolder) return true;
    var r = run = new Run { Key = key, Folder = cacheFolder };
    var copy = (PoleRings[])sets.Clone();
    var worker = new Thread(() => Work(r, copy, bundlesDir, cacheFolder, includeWater, version)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "BetterContinents pole shader patch" };
    worker.Start();
    return true;
  }

  /// <summary>Main thread, every tick while Running: the worker's log lines.</summary>
  internal static void Drain(Action<string> log)
  {
    var r = run;
    if (r == null) return;
    while (r.Log.TryDequeue(out var line)) log(line);
  }

  /// <summary>The cache files for s (when Done): the ones to load.</summary>
  internal static List<string> ReadyFiles()
  {
    var r = run;
    if (r == null || r.Phase != Phase.Done) return [];
    lock (r.Files) return [.. r.Files];
  }

  /// <summary>The cache files of one set of a run (when Done).</summary>
  internal static List<string> ReadyFiles(PoleRings set)
  {
    var r = run;
    if (r == null || r.Phase != Phase.Done) return [];
    lock (r.Files) return r.FilesByTag.TryGetValue(set.Tag, out var files) ? [.. files] : [];
  }

  internal static string Timing => run == null ? "" : $"{run.Milliseconds / 1000.0:0.0} s";

  internal static void Forget() => run = null;

  private static void Work(Run r, PoleRings[] sets, string bundlesDir, string folder, bool includeWater, string version)
  {
    var started = System.Diagnostics.Stopwatch.StartNew();
    try
    {
      Directory.CreateDirectory(folder);
      var work = Path.Combine(folder, "work");
      int made = 0, reused = 0, failed = 0, missing = 0;
      foreach (var s in sets)
      {
      string tag = Tag(s);
      string what = s.Plain ? "a stretch of " + s.Scale.ToString("0.###", CultureInfo.InvariantCulture) : "the look " + s.Tag;
      void Keep(string file)
      {
        lock (r.Files)
        {
          r.Files.Add(file);
          if (!r.FilesByTag.TryGetValue(s.Tag, out var list)) r.FilesByTag[s.Tag] = list = [];
          list.Add(file);
        }
      }
      foreach (var (bundle, shaders) in Targets)
      {
        if (bundle == "eb7a4308" && !includeWater) continue;
        var source = Path.Combine(bundlesDir, bundle);
        if (!File.Exists(source))
        {
          missing++;
          r.Log.Enqueue($"Pole shader swap: the game's bundle {bundle} is not in {bundlesDir} (another game version?): the game's own {string.Join(", ", shaders)} stay.");
          continue;
        }
        var md5 = FileMd5(source);
        var prefix = Prefix(bundle, md5);
        var existing = Directory.GetFiles(folder, prefix + "*" + tag);
        if (existing.Length > 0)
        {
          Keep(existing[0]);
          reused++;
          r.Log.Enqueue($"Pole shader swap: {Path.GetFileName(existing[0])} is already made (kept from an earlier start): {string.Join(", ", shaders)}.");
          continue;
        }
        var marker = Directory.GetFiles(folder, prefix + "*" + tag + ".failed").FirstOrDefault();
        if (marker != null && File.ReadAllText(marker).StartsWith("version " + version + "\n", StringComparison.Ordinal))
        {
          failed++;
          r.Log.Enqueue($"Pole shader swap: an earlier start could not patch {bundle} with this version of Better Continents ({Path.GetFileName(marker)} says why); the game's own {string.Join(", ", shaders)} stay. Delete that file to try again.");
          continue;
        }
        r.Log.Enqueue($"Pole shader swap: patching the game's own {string.Join(", ", shaders)} from {bundle} for {what} (one time, in the background; the game goes on).");
        var tmpOut = Path.Combine(folder, $"tmp-{bundle}-{md5.Substring(0, 12)}{tag}");
        var each = System.Diagnostics.Stopwatch.StartNew();
        try
        {
          var result = PoleShaderBundle.Build(source, shaders, s, tmpOut, work);
          string final = Path.Combine(folder, prefix + string.Join("+", result.Platforms.Select(p => p.ToString(CultureInfo.InvariantCulture))) + tag);
          if (File.Exists(final)) File.Delete(final);
          File.Move(tmpOut, final);
          foreach (var old in Directory.GetFiles(folder, bundle + "-*" + tag))   // an earlier game version's copy of the same bundle, or an earlier generation's (0.11.0's renamed copies)
            if (!Path.GetFileName(old).StartsWith(prefix, StringComparison.Ordinal) && !old.EndsWith(".failed", StringComparison.Ordinal)) { try { File.Delete(old); } catch (Exception) { } }
          Keep(final);
          made++;
          GC.Collect();   // between the bundles too: the biggest one never sits on top of the previous one's leftovers
          r.Log.Enqueue($"Pole shader swap: made {Path.GetFileName(final)} ({new FileInfo(final).Length / 1024} KB) in {each.ElapsedMilliseconds / 1000.0:0.0} s: " +
            string.Join("; ", result.PerShader.Select(p => $"{p.Key}: {p.Value}")) + ".");
        }
        catch (Exception e)
        {
          failed++;
          try { if (File.Exists(tmpOut)) File.Delete(tmpOut); } catch (Exception) { }
          string reason = e.GetType().Name + ": " + e.Message;
          try { File.WriteAllText(Path.Combine(folder, prefix + "x" + tag + ".failed"), "version " + version + "\n" + reason + "\n" + e.StackTrace); } catch (Exception) { }
          r.Log.Enqueue($"Pole shader swap: could not patch {bundle} ({reason}); nothing was kept of it, the game's own {string.Join(", ", shaders)} stay.");
        }
      }
      }
      try { Directory.Delete(work, true); } catch (Exception) { }
      GC.Collect();   // the patcher's working memory (bundle reads, AssetsTools structures, LZ4 buffers) is garbage now: give it back on this thread, once
      r.Milliseconds = started.ElapsedMilliseconds;
      r.Log.Enqueue($"Pole shader swap: the one-time patch is over after {r.Milliseconds / 1000.0:0.0} s: {made} made, {reused} from the cache, {failed} failed, {missing} bundle(s) not found.");
      if (r.Files.Count == 0) { r.Failure = "no patched shader is available"; r.Phase = Phase.Failed; }
      else r.Phase = Phase.Done;
    }
    catch (Exception e)
    {
      r.Failure = e.GetType().Name + ": " + e.Message;
      r.Log.Enqueue($"Pole shader swap: the one-time patch failed ({r.Failure}); the game's own shaders stay.");
      r.Phase = Phase.Failed;
    }
  }

  internal static string FileMd5(string path)
  {
    using var md5 = MD5.Create();
    using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
    var h = md5.ComputeHash(fs);
    return string.Concat(h.Select(b => b.ToString("x2")));
  }
}
