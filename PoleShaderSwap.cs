// Added by Wubarrk on 2026-11-24 for the pole shader swap (0.11.0, stage 1: loads what tools/shader-swap made), and modified on 2026-12-06 for worlds laid out to their own size (0.11.2).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace BetterContinents;

// THE POLE SHADER SWAP (experimental, off by default).
//
// Five of the game's shaders (Custom/Water, Custom/Vegetation, Custom/StaticRock, Custom/Piece, Custom/Heightmap) have the Deep North's and the Ashlands' rings compiled in as
// float literals in real world coordinates, so on a world that Expand World Size stretches the snow line on trees, rocks, pieces and terrain, and the sea's calm and red circles,
// sit at the unstretched poles. tools/shader-swap/make_pole_shaders.py makes COPIES of those shaders from the game's own bundles on this machine, with the rings moved to the
// stretch S, into a folder; this loads them (AssetBundle.LoadFromFile) and points the game's materials at them (Material.shader: no per-object cost, batching intact) while a world
// that the pole fixes cover is loaded, and gives the game's own back when it is left. Nothing of Iron Gate's is shipped.
//
// File names: <game bundle id>_pole<S> (for S = 2: eb7a4308_pole2). The shaders in them keep the original's name (0.11.1; 0.11.0 named them "<original name> (pole x<S>)", and the mods
// that recognise the game's materials by their shader's name stopped seeing them). So a copy is told from the game's own by its identity (CopyIds), never by its name.
// 0.11.2: the same copies serve a world that Better Continents lays out to its own World Size (PoleFixes.ShaderScale: World Size / 10000, the scale of its layout's rings). There
// the pole fixes are not on, the copy of Custom/Water is never used (such a world's sea is Better Continents' own), and loading or unloading the copies makes no patch again.
// 0.11.2 also: on a world whose Deep North or Ashlands come from its maps (PoleFixes.ShaderRegions) THREE sets of copies are loaded, with the rings taken out (PoleRings.Neither,
// given to every material as above) or everywhere (DeepEverywhere, AshEverywhere, given by PoleShaderRegions to what stands in the world's own Deep North and Ashlands).
// Safety: a bundle that does not load, a shader that is not supported on this graphics device, one whose original is not in the game, or an exception: the game's own shaders stay,
// and the log says why once.
internal static class PoleShaderSwap
{
  internal static ConfigEntry<bool>? Enabled;

  private sealed class Patched(Shader copy, string originalName)
  {
    public readonly Shader Copy = copy;
    public readonly string OriginalName = originalName;
  }

  // By the original's name: the game's own shader may not be loaded yet when the copies are (it comes with the prefabs that use it).
  private static readonly Dictionary<string, Patched> ByOriginal = [];
  // Per shader object met in the sweep: its copy, or null. Cleared with the copies.
  private static readonly Dictionary<int, Patched?> Seen = [];
  private static readonly List<AssetBundle> Bundles = [];
  // Every copy that is alive, by instance id: the ones loaded now, and the ones an earlier load left behind (Leave unloads the bundles with Unload(false), so a mod that kept a
  // copy, from Shader.Find for example, never draws with a destroyed shader). The copies carry the game's own names, so this, not the name, says what is a copy.
  private static readonly HashSet<int> CopyIds = [];
  private sealed class Entry(Shader original, string name, int id)
  {
    public readonly Shader Original = original;
    public readonly string Name = name;
    public readonly int Id = id;
  }
  private static readonly Dictionary<Material, Entry> Swapped = [];
  private static float loadedFor;
  // Region mode (0.11.2): the copies whose Deep North ring, and whose Ashlands ring, is everywhere, by the original's name. ByOriginal then holds the copies with no ring.
  private static readonly Dictionary<string, Patched> DeepCopies = [], AshCopies = [];
  // What the copies now loaded (or last tried) were for: "regions", or "scale <S>"; "" when none.
  private static string loadedKey = "";
  internal const string TerrainShaderName = "Custom/Heightmap";
  private static readonly PoleRings[] RegionSets = [PoleRings.Neither, PoleRings.DeepEverywhere, PoleRings.AshEverywhere];
  // Whether the copies now loaded were loaded for a world the pole fixes cover (Expand World Size's stretch): only there does BC's sea depend on them (CoversWater).
  private static bool loadedForFixes;
  private static bool failed;
  // An exception came out of the swap's work (not a guard's refusal): nothing is tried again until the swap is no longer wanted (the world left, the switch off).
  // Up to 0.11.1 the swap loaded the copies again on the next frame, and threw again.
  private static bool gaveUp;
  private static float nextSweep, loadedAt;
  private static readonly HashSet<string> Missed = [];
  private static readonly Dictionary<string, (int Yes, int No)> ReadBack = [];
  private static readonly HashSet<int> IdsSaid = [];
  private static string state = "off";

  internal static string State => state;
  private static bool saidNoGraphics;
  /// <summary>Set by PoleShaderOverrides: the next tick gives everything back and loads again for what is wanted now.</summary>
  internal static volatile bool ReloadAsked;

  // ---- what WorldRegionShader.API asks (0.12.0) ----------------------------------------------------------------------------

  /// <summary>Raised on the main thread after copies were loaded or given back.</summary>
  internal static event Action? Changed;
  private static void RaiseChanged()
  {
    try { Changed?.Invoke(); }
    catch (Exception e) { BetterContinents.LogWarning($"Pole shader swap: a listener of the swap's change failed ({e.Message})."); }
  }

  /// <summary>"off", "regions", or "scale <S>": what the copies now loaded are for.</summary>
  internal static string Mode => ByOriginal.Count == 0 ? "off" : loadedKey == "regions" ? "regions" : "scale " + Exact(loadedFor).ToString("0.####", CultureInfo.InvariantCulture);
  internal static bool Loaded => ByOriginal.Count > 0;
  internal static bool LoadedRegions => ByOriginal.Count > 0 && loadedKey == "regions";
  /// <summary>How many times the game's the rings of the loaded copies are; 1 while off, and by region (no rings).</summary>
  internal static float LoadedScale => ByOriginal.Count > 0 && loadedKey != "regions" && loadedFor > 0f ? loadedFor : 1f;
  internal static string[] CoveredNames => ByOriginal.Keys.ToArray();
  internal static bool Covers(string name) => ByOriginal.ContainsKey(name);
  internal static bool IsCopyId(int instanceId) => CopyIds.Contains(instanceId);

  // The game's own shader for a name, as the swap knows it: the one most swapped materials had; else looked for among the loaded shaders, once per load.
  private static readonly Dictionary<string, Shader?> OriginalsByName = [];
  internal static Shader? OriginalFor(string name)
  {
    if (OriginalsByName.TryGetValue(name, out var known) && known != null)
      return known;
    Shader? original = null;
    int most = 0;
    foreach (var group in Swapped.Values.Where(e => e.Name == name && e.Original != null).GroupBy(e => e.Original))
      if (group.Count() > most) { most = group.Count(); original = group.Key; }
    original ??= GameShader(name);
    OriginalsByName[name] = original;
    return original;
  }
  /// <summary>Offline tests: whether the swap is wanted, in place of the switch and the pole fixes.</summary>
  internal static Func<bool>? WantedOverride;
  internal static void ResetForTest() { saidNoGraphics = false; gaveUp = false; state = "off"; }

  public static void RegisterCommand()
  {
    new Terminal.ConsoleCommand("bc_poleshader",
      "[near [metres]] - Better Continents: the pole shader swap's state; 'near' lists every renderer within that many metres (default 15) of the player: object, each material, its shader, the shader's instance id, and whether it is the swap's copy.",
      args => RunCommand(ConsoleTools.Rest(args, "bc_poleshader"), ConsoleTools.Output(args.Context)),
      isCheat: false, isNetwork: false, onlyServer: false,
      optionsFetcher: () => ["near"]);
  }

  internal static void RunCommand(string text, Action<string> output)
  {
    var words = text.Split([' '], StringSplitOptions.RemoveEmptyEntries);
    output($"[poleshader] switch {(Enabled is { Value: true } ? "on" : "off")}, pole fixes {(PoleFixes.Active ? "active, stretch " + PoleFixes.Stretch.ToString("0.###", CultureInfo.InvariantCulture) : "not active")}, state: {state}; {Swapped.Count} material(s) held.");
    output($"[poleshader] ring scale wanted: {PoleFixes.ShaderScale.ToString("0.####", CultureInfo.InvariantCulture)} ({(PoleFixes.Active ? "Expand World Size's stretch" : PoleFixes.ShaderScaleIsLayout ? "this world's own layout: World Size / 10000" : "the game's own rings: no copies")}).");
    if (DeepCopies.Count + AshCopies.Count > 0)
      output($"[poleshader] regions: {DeepCopies.Count} shader(s) with the Deep North's look and {AshCopies.Count} with the Ashlands'; {PoleShaderRegions.State}.");
    else if (PoleFixes.ShaderRegions)
      output("[poleshader] regions: wanted for this world (its Deep North or Ashlands come from its maps); the copies are not loaded.");
    foreach (var pair in ByOriginal)
      output($"[poleshader] {pair.Key}: copy instance {pair.Value.Copy.GetInstanceID()} (named \"{pair.Value.Copy.name}\", like the game's, for a stretch of {loadedFor.ToString("0.###", CultureInfo.InvariantCulture)}); swapped {Swapped.Values.Count(e => e.Name == pair.Key)}; read back {(ReadBack.TryGetValue(pair.Key, out var rb) ? $"yes {rb.Yes} / no {rb.No}" : "none yet")}.");
    if (words.Length == 0 || !words[0].Equals("near", StringComparison.OrdinalIgnoreCase))
      return;
    var player = Player.m_localPlayer;
    if (player == null)
    {
      output("[poleshader] near: no player in a world.");
      return;
    }
    float radius = words.Length > 1 && float.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : 15f;
    var at = player.transform.position;
    var copies = CopyIds;
    int renderers = 0, lines = 0, onCopy = 0, onOriginal = 0;
    var names = new HashSet<string>(ByOriginal.Keys);
    foreach (var renderer in Resources.FindObjectsOfTypeAll<Renderer>())
    {
      if (renderer == null || !renderer.gameObject.scene.IsValid() || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.bounds.SqrDistance(at) > radius * radius)
        continue;
      renderers++;
      foreach (var m in renderer.sharedMaterials)
      {
        if (m == null || m.shader == null)
          continue;
        bool isCopy = copies.Contains(m.shader.GetInstanceID());
        bool isTarget = !isCopy && names.Contains(m.shader.name);
        if (isCopy) onCopy++; else if (isTarget) onOriginal++;
        if ((isCopy || isTarget || m.shader.name.StartsWith("Custom/", StringComparison.Ordinal)) && lines++ < 80)
          output($"[poleshader] near: {renderer.gameObject.name} [{renderer.GetType().Name}] material \"{m.name}\" (id {m.GetInstanceID()}) shader \"{m.shader.name}\" (id {m.shader.GetInstanceID()}) copy: {(isCopy ? "YES" : "no")}{(isTarget ? " (a shader the swap targets, still the game's)" : "")}{(Swapped.ContainsKey(m) ? ", swapped by BC" : "")}");
      }
    }
    output($"[poleshader] near {radius:0.#} m of the player at ({at.x:0}, {at.z:0}): {renderers} enabled renderer(s); {onCopy} material slot(s) on the copies, {onOriginal} on the game's own targeted shaders{(lines > 80 ? $"; {lines - 80} more lines not shown" : "")}.");
  }

  // The patched Custom/Water is left out unless asked for: the lab's first run drew a red sea where the game's own water (with Expand World Size's colour fix) is not red.
  // Never on a world laid out to its own size (0.11.2): its sea is Better Continents' own, which draws that world's rings already.
  private static bool WaterWanted => !PoleFixes.ShaderScaleIsLayout && !PoleFixes.ShaderRegions && Environment.GetEnvironmentVariable("BC_POLE_SHADER_WATER") == "1";

  // ---- what PoleShaderRegions asks (region mode) ---------------------------------------------------------------------------

  /// <summary>The game's name of a shader the swap covers (the game's own or any copy of it), or null.</summary>
  internal static string? TargetName(Shader? shader)
  {
    if (shader == null)
      return null;
    var name = shader.name;
    return ByOriginal.ContainsKey(name) ? name : null;
  }

  /// <summary>The copy of a shader for a region's look, or null when there is none.</summary>
  internal static Shader? Variant(string name, PoleShaderRegions.Look look) =>
    (look == PoleShaderRegions.Look.Deep ? DeepCopies : look == PoleShaderRegions.Look.Ash ? AshCopies : null) is { } set && set.TryGetValue(name, out var patched) ? patched.Copy : null;

  /// <summary>The copy with no ring (what every material of the game draws with in region mode).</summary>
  internal static Shader? Plain(string name) => ByOriginal.TryGetValue(name, out var patched) ? patched.Copy : null;

  /// <summary>Whether a shader is one of the two regions' copies.</summary>
  internal static bool IsRegionCopy(Shader shader) =>
    (DeepCopies.TryGetValue(shader.name, out var deep) && deep.Copy == shader) || (AshCopies.TryGetValue(shader.name, out var ash) && ash.Copy == shader);

  /// <summary>Whether the patched Custom/Water is in use (BC's own sea then has nothing left to draw for the rings).</summary>
  internal static bool CoversWater => ByOriginal.ContainsKey(SeaDraw.GameShaderName);

  internal static string FolderPath()
  {
    var env = Environment.GetEnvironmentVariable("BC_POLE_SHADER_DIR");
    return !string.IsNullOrEmpty(env) ? env : Path.Combine(Paths.ConfigPath, "BetterContinents-poleshaders");
  }

  private static string Tag(float s) => "_pole" + s.ToString("0.###", CultureInfo.InvariantCulture);

  /// <summary>Every frame (BetterContinents.Update); the work is done on a few frames a minute.</summary>
  internal static void Tick()
  {
    try
    {
      // Wanted: the switch, and a world whose rings are not the game's (the pole fixes' stretch, or since 0.11.2 the scale of a world laid out to its own size).
      bool want = WantedOverride != null ? WantedOverride() : Enabled is { Value: true } && (PoleFixes.ShaderScale != 1f || PoleFixes.ShaderRegions);
      // No screen (a dedicated server, -batchmode -nographics): nothing is drawn, so nothing is patched, cached or loaded. Checked before any file is read.
      if (want && PoleFixes.Headless)
      {
        if (!saidNoGraphics)
        {
          saidNoGraphics = true;
          BetterContinents.Log("Pole shader swap: no graphics device (dedicated server); skipped");
        }
        state = "no graphics device";
        return;
      }
      TickWork(want);
    }
    catch (Exception e)
    {
      failed = true;
      gaveUp = true;
      state = $"failed ({e.GetType().Name}); not tried again in this world";
      BetterContinents.LogError($"Pole shader swap: failed ({e.GetType().Name}: {e.Message}); the game's own shaders stay, and the swap is not tried again until the world is left or the switch is turned off and on.\n{e.StackTrace}");
      try { Leave(); } catch (Exception) { }
    }
  }

  // The rest of the tick, apart so that the guard above runs (and is tested offline) without the engine's own methods being resolved.
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
  private static void TickWork(bool want)
  {
    // 0.12.0: one swap at a time. While this one is wanted (and has not given up), another mod's copy of it is held (ForeignPoleSwaps); it is let go when this one is not.
    ForeignPoleSwaps.Hold(want && !gaveUp, Time.unscaledTime);
    // Another mod's region source came, went or changed (PoleShaderOverrides): the copies and every look given are made again from nothing.
    if (ReloadAsked)
    {
      ReloadAsked = false;
      if (Swapped.Count > 0 || ByOriginal.Count > 0)
        Leave();
      PoleShaderRegions.ForgetCells();
    }
    if (!want)
    {
      if (Swapped.Count > 0 || ByOriginal.Count > 0)
        Leave();
      state = Enabled is { Value: true } ? "waiting for a stretched world, one laid out to its own size, or one whose Deep North or Ashlands are painted" : "off";
      gaveUp = false;
      return;
    }
    if (gaveUp)
      return;
    // A held swap gives its materials back on its own next tick: this one starts after that, so that it never takes another mod's copy for the game's shader.
    if (ByOriginal.Count == 0 && ForeignPoleSwaps.StillGivingBack(Time.unscaledTime))
    {
      state = "waiting for another mod's swap to give the game's shaders back";
      return;
    }
    // One read: the mode and the scale are set on this thread, but the same answer must name the files and the load. By region, the rings are taken out and no scale is used.
    bool regions = PoleFixes.ShaderRegions;
    float scale = regions ? 1f : PoleFixes.ShaderScale;
    string key = regions ? "regions" : "scale " + scale.ToString("R", CultureInfo.InvariantCulture);
    if (failed && loadedKey == key)
      return;
    if (ByOriginal.Count == 0 || loadedKey != key)
    {
      Leave();
      loadedKey = key;
      if (regions)
      {
        var sets = FilesForRegions();
        if (sets == null)
          return;
        LoadRegions(sets);
      }
      else
      {
        var files = FilesFor(scale);
        if (files == null)
          return;   // the one-time patch is still running (or has not started): the game's own shaders draw meanwhile
        Load(scale, files);
      }
      if (ByOriginal.Count == 0)
        return;
      // BC's own sea has nothing to draw for the rings once the patched Water is in use: a plain stretched world's sea is asked again. A world laid out to its own size has
      // no patch that depends on the copies.
      loadedForFixes = PoleFixes.Active;
      if (loadedForFixes)
        BetterContinents.DynamicPatch();
    }
    float now = Time.unscaledTime;
    if (now >= nextSweep)
    {
      nextSweep = now + 3f;
      Sweep();
    }
    if (DeepCopies.Count + AshCopies.Count > 0)
    {
      // The regions are an extra on top of the swap: if giving them fails, they are taken back and left alone, and the copies without rings stay on every material.
      try
      {
        PoleShaderRegions.Tick(now);
      }
      catch (Exception e)
      {
        BetterContinents.LogError($"Pole shader regions: failed ({e.GetType().Name}: {e.Message}); the regions' looks are taken back and not tried again in this world; the shaders without rings stay.\n{e.StackTrace}");
        try { PoleShaderRegions.Leave(); } catch (Exception) { }
        DeepCopies.Clear();
        AshCopies.Clear();
        state += "; the regions failed and are off";
      }
    }
  }

  // Region mode: the three sets' files, in RegionSets' order; null while the one-time patch runs.
  private static string[][]? FilesForRegions()
  {
    var env = Environment.GetEnvironmentVariable("BC_POLE_SHADER_DIR");
    if (!string.IsNullOrEmpty(env))
    {
      var folder = env!;
      return RegionSets.Select(set => Directory.Exists(folder)
        ? Directory.GetFiles(folder).Where(f => Path.GetFileName(f).EndsWith(PoleShaderCache.Tag(set), StringComparison.Ordinal)).OrderBy(f => f).ToArray()
        : []).ToArray();
    }
    string cacheKey = PoleShaderCache.Key(RegionSets);
    switch (PoleShaderCache.StateFor(cacheKey))
    {
      case PoleShaderCache.Phase.Idle:
        state = "patching the game's shaders for the three looks (one time, in the background)";
        PoleShaderCache.Begin(RegionSets, Path.Combine(Application.streamingAssetsPath, "SoftRef", "Bundles"), Path.Combine(Paths.CachePath, "BetterContinents", "poleshaders"), false, ModInfo.Version);
        PoleShaderCache.Drain(BetterContinents.Log);
        return null;
      case PoleShaderCache.Phase.Running:
        PoleShaderCache.Drain(BetterContinents.Log);
        return null;
      case PoleShaderCache.Phase.Done:
        PoleShaderCache.Drain(BetterContinents.Log);
        return RegionSets.Select(set => PoleShaderCache.ReadyFiles(set).OrderBy(f => f).ToArray()).ToArray();
      default:
        PoleShaderCache.Drain(BetterContinents.Log);
        failed = true;
        state = "the one-time patch failed: " + PoleShaderCache.FailureText;
        return [[], [], []];
    }
  }

  // Region mode: the copies with no ring for every material (ByOriginal, as a plain swap's), then the two regions' copies. Without the first there is no swap; without one of the
  // others that region keeps the plain look, and the log says so.
  private static void LoadRegions(string[][] sets)
  {
    loadedFor = 1f;
    loadedAt = Time.unscaledTime;
    failed = false;
    Missed.Clear();
    ReadBack.Clear();
    IdsSaid.Clear();
    if (sets[0].Length == 0)
    {
      failed = true;
      state = "no shaders for the regions";
      BetterContinents.Log("Pole shader swap: no patched shader without rings; the game's own shaders stay.");
      return;
    }
    LoadSet(sets[0], ByOriginal, "the look without rings", null);
    if (ByOriginal.Count == 0)
    {
      failed = true;
      state = "no usable shader in the poleshaders folder";
      BetterContinents.LogWarning("Pole shader swap: nothing usable was loaded; the game's own shaders stay.");
      return;
    }
    LoadSet(sets[1], DeepCopies, "the Deep North's look", null);
    LoadSet(sets[2], AshCopies, "the Ashlands' look", null);
    // The ground never takes a region's copy (PoleShaderRegions: it could only be given by the 64 m zone, which draws squares along a border): the terrain shader's copies of
    // the two looks are loaded with their bundles and not used.
    DeepCopies.Remove(TerrainShaderName);
    AshCopies.Remove(TerrainShaderName);
    foreach (var name in ByOriginal.Keys)
    {
      if (name == TerrainShaderName)
        continue;
      if (!DeepCopies.ContainsKey(name))
        BetterContinents.LogWarning($"Pole shader swap: no copy of {name} with the Deep North's look: what draws with it keeps the plain look in the Deep North.");
      if (!AshCopies.ContainsKey(name))
        BetterContinents.LogWarning($"Pole shader swap: no copy of {name} with the Ashlands' look: what draws with it keeps the plain look in the Ashlands.");
    }
    state = $"by region: {ByOriginal.Count} shader(s) without rings, {DeepCopies.Count} with the Deep North's look, {AshCopies.Count} with the Ashlands'";
    RaiseChanged();
    BetterContinents.Log($"Pole shader swap: on by region ({string.Join(", ", ByOriginal.Keys)}): the rings are taken out, and the Deep North's and the Ashlands' looks are given where this world has them.");
  }

  // Where the copies come from. BC_POLE_SHADER_DIR names a folder of ready-made ones (the Python tool's, for the lab); otherwise they are made from THIS machine's own game files, once, on a
  // background thread, and kept in BepInEx/cache/BetterContinents/poleshaders (PoleShaderCache). Null while that is going on.
  private static string[]? FilesFor(float s)
  {
    var env = Environment.GetEnvironmentVariable("BC_POLE_SHADER_DIR");
    if (!string.IsNullOrEmpty(env))
    {
      var folder = env!;
      var tag = Tag(s);
      return Directory.Exists(folder) ? Directory.GetFiles(folder).Where(f => Path.GetFileName(f).EndsWith(tag, StringComparison.Ordinal)).OrderBy(f => f).ToArray() : [];
    }
    // The patcher works in doubles and writes text literals of a fixed width (GLCore): 2.4 as a float is 2.4000000953..., which gives 28800.00114 where 28800.0 is meant.
    double exact = Exact(s);
    switch (PoleShaderCache.StateFor(exact))
    {
      case PoleShaderCache.Phase.Idle:
        state = "patching the game's shaders (one time, in the background)";
        PoleShaderCache.Begin(exact, Path.Combine(Application.streamingAssetsPath, "SoftRef", "Bundles"), Path.Combine(Paths.CachePath, "BetterContinents", "poleshaders"), WaterWanted, ModInfo.Version);
        PoleShaderCache.Drain(BetterContinents.Log);
        return null;
      case PoleShaderCache.Phase.Running:
        PoleShaderCache.Drain(BetterContinents.Log);
        return null;
      case PoleShaderCache.Phase.Done:
        PoleShaderCache.Drain(BetterContinents.Log);
        return PoleShaderCache.ReadyFiles().OrderBy(f => f).ToArray();
      default:
        PoleShaderCache.Drain(BetterContinents.Log);
        failed = true;
        loadedFor = s;
        state = "the one-time patch failed: " + PoleShaderCache.FailureText;
        return [];
    }
  }

  /// <summary>A scale as the number that was meant: the float rounded to four decimals, as a double (2 stays 2; 2.4f becomes 2.4).</summary>
  internal static double Exact(float s) => Math.Round((double)s, 4);

  private static void Load(float s, string[] files)
  {
    loadedFor = s;
    loadedAt = Time.unscaledTime;
    failed = false;
    Missed.Clear();
    ReadBack.Clear();
    IdsSaid.Clear();
    if (files.Length == 0)
    {
      failed = true;
      state = $"no shaders for a stretch of {s:0.###}";
      BetterContinents.Log($"Pole shader swap: no patched shader for a stretch of {s:0.###}; the game's own shaders stay.");
      return;
    }
    var stretch = s.ToString("0.###", CultureInfo.InvariantCulture);
    // A lab folder (BC_POLE_SHADER_DIR) made by 0.11.0's tool still holds copies renamed "<name> (pole xS)": they are used under the game's name and said.
    LoadSet(files, ByOriginal, "a stretch of " + stretch, $" (pole x{stretch})");
    if (ByOriginal.Count == 0)
    {
      failed = true;
      state = "no usable shader in the poleshaders folder";
      BetterContinents.LogWarning("Pole shader swap: nothing usable was loaded; the game's own shaders stay.");
      return;
    }
    state = $"{ByOriginal.Count} shader(s) for a stretch of {s:0.###}";
    RaiseChanged();
    BetterContinents.Log($"Pole shader swap: on for a stretch of {s:0.###}: {string.Join(", ", ByOriginal.Keys)}.");
  }

  // Loads the bundles of one set of copies and files each usable shader under the game's name of its original.
  private static void LoadSet(string[] files, Dictionary<string, Patched> into, string what, string? oldSuffix)
  {
    var targets = new HashSet<string>(PoleShaderCache.Targets.SelectMany(t => t.Shaders));
    foreach (var file in files)
    {
      var bundle = AssetBundle.LoadFromFile(file);
      if (bundle == null)
      {
        BetterContinents.LogWarning($"Pole shader swap: {file} could not be loaded; skipped.");
        continue;
      }
      Bundles.Add(bundle);
      foreach (var copy in bundle.LoadAllAssets<Shader>())
      {
        if (copy == null)
          continue;
        CopyIds.Add(copy.GetInstanceID());   // a copy, whatever happens to it below: never taken for one of the game's own
        var name = copy.name;
        if (oldSuffix != null && name.EndsWith(oldSuffix, StringComparison.Ordinal))
        {
          name = name.Substring(0, name.Length - oldSuffix.Length);
          BetterContinents.LogWarning($"Pole shader swap: {Path.GetFileName(file)} holds a copy named \"{copy.name}\" (made by an older tool): mods that recognise the game's {name} by its name do not see it. Make the folder again.");
        }
        if (!targets.Contains(name))
          continue;
        if (name == SeaDraw.GameShaderName && !WaterWanted)
        {
          BetterContinents.Log($"Pole shader swap: the copy of {name} is in the poleshaders folder and is not used: the sea's rings are left to Better Continents' own sea (the patched Water is experimental inside the experiment; BC_POLE_SHADER_WATER=1 turns it on).");
          continue;
        }
        if (!copy.isSupported)
        {
          BetterContinents.LogWarning($"Pole shader swap: the copy of {name} for {what} is not supported on this graphics device; skipped.");
          continue;
        }
        into[name] = new Patched(copy, name);
        BetterContinents.Log($"Pole shader swap: the copy of {name} for {what} (instance {copy.GetInstanceID()}, named \"{copy.name}\") loaded from {Path.GetFileName(file)}.");
      }
    }
  }

  // Every material of the game that draws with one of the originals draws with the copy. Each swap is logged once: material name, instance id, the original shader, and whether a
  // loaded renderer uses it (an asset that no renderer uses yet is swapped too, so the objects made from it later draw right).
  private static void Sweep()
  {
    // Materials that were destroyed since (a scene unload) are forgotten here, and said.
    var gone = Swapped.Where(p => p.Key == null).Select(p => p.Key).ToList();
    if (gone.Count > 0)
    {
      foreach (var g in gone)
        Swapped.Remove(g);
      BetterContinents.Log($"Pole shader swap: {gone.Count} swapped material(s) were destroyed by the game since; nothing to restore on them.");
    }
    var fresh = new List<(Material Mat, Entry E, string To)>();
    foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
    {
      if (material == null || Swapped.ContainsKey(material))
        continue;
      var shader = material.shader;
      if (shader == null)
        continue;
      int id = shader.GetInstanceID();
      // The copies have the game's names: a shader is the game's own when it has a targeted name and is no copy (this load's, or one an earlier load left alive).
      if (!Seen.TryGetValue(id, out var patched))
        Seen[id] = patched = !CopyIds.Contains(id) && !ForeignPoleSwaps.IsCopy(id) && ByOriginal.TryGetValue(shader.name, out var found) ? found : null;
      if (patched == null)
        continue;
      string colours = patched.OriginalName == SeaDraw.GameShaderName ? WaterColours(material) : "";
      var held = SeaDraw.Capture(material);
      material.shader = patched.Copy;
      SeaDraw.Restore(material, held);
      if (colours != "")
        colours = $" [colours {colours} -> {WaterColours(material)}]";
      if (patched.OriginalName == SeaDraw.GameShaderName)
        SeaDraw.KeepWind(material);
      // READ BACK: the assignment is not taken for granted; whether the material now holds the copy is counted per shader and said.
      bool holds = material.shader == patched.Copy;
      ReadBack.TryGetValue(patched.OriginalName, out var rb);
      ReadBack[patched.OriginalName] = holds ? (rb.Yes + 1, rb.No) : (rb.Yes, rb.No + 1);
      if (IdsSaid.Add(shader.GetInstanceID()))
        BetterContinents.Log($"Pole shader swap: {patched.OriginalName}: the game's shader instance {shader.GetInstanceID()} (\"{shader.name}\"), the copy instance {patched.Copy.GetInstanceID()} (\"{patched.Copy.name}\", supported {patched.Copy.isSupported}, LOD {patched.Copy.maximumLOD}).");
      var entry = new Entry(shader, patched.OriginalName, material.GetInstanceID());
      Swapped[material] = entry;
      patched.Copy.maximumLOD = shader.maximumLOD;   // the game picks the cheap or the tessellated water by maximumLOD
      fresh.Add((material, entry, $"its copy (x{loadedFor.ToString("0.###", CultureInfo.InvariantCulture)}, instance {patched.Copy.GetInstanceID()})" + colours));
    }
    if (fresh.Count > 0)
    {
      var users = RendererUsers();
      foreach (var (mat, e, to) in fresh)
        BetterContinents.Log($"Pole shader swap: swapped material \"{mat.name}\" (id {e.Id}) from {e.Name} to {to}{(users.TryGetValue(mat, out var who) ? $"; used by {who}" : "; no loaded renderer uses it yet")}.");
      int inUse = Swapped.Keys.Count(m => users.ContainsKey(m));
      BetterContinents.Log($"Pole shader swap: renders with the copy (read back from material.shader): {string.Join(", ", ReadBack.Select(r => $"{r.Key} yes {r.Value.Yes} / no {r.Value.No}"))}.");
      BetterContinents.Log($"Pole shader swap: {fresh.Count} material(s) swapped now; {Swapped.Count} in all, of which {inUse} are used by a loaded renderer and {Swapped.Count - inUse} are assets not drawn yet ({string.Join(", ", Swapped.Values.GroupBy(e => e.Name).Select(g => g.Key + " " + g.Count()))}).");
    }
    // Each target is said once: found (above), or not found in the game's materials after two minutes (its bundle may simply not be loaded in this scene yet).
    if (Time.unscaledTime - loadedAt > 120f)
      foreach (var name in ByOriginal.Keys)
        if (!Swapped.Values.Any(e => e.Name == name) && Missed.Add(name))
          BetterContinents.Log($"Pole shader swap: no material of the game draws with {name} yet (two minutes after the copies were loaded); it is swapped when one does.");
  }

  private static string WaterColours(Material m) =>
    m.HasProperty("_SurfaceColor") && m.HasProperty("_AshlandsSurfaceColor") ? $"surface {m.GetColor("_SurfaceColor")} / ashlands {m.GetColor("_AshlandsSurfaceColor")}" : "no surface colours";

  // Which swapped materials a loaded renderer draws with: material -> "<renderer object name> (+n more)".
  private static Dictionary<Material, string> RendererUsers()
  {
    var users = new Dictionary<Material, (string First, int Count)>();
    foreach (var renderer in Resources.FindObjectsOfTypeAll<Renderer>())
    {
      if (renderer == null || !renderer.gameObject.scene.IsValid())
        continue;
      foreach (var m in renderer.sharedMaterials)
        if (m != null && Swapped.ContainsKey(m))
          users[m] = users.TryGetValue(m, out var u) ? (u.First, u.Count + 1) : (renderer.gameObject.name, 1);
    }
    return users.ToDictionary(p => p.Key, p => p.Value.Count > 1 ? $"{p.Value.First} (+{p.Value.Count - 1} more)" : p.Value.First);
  }

  /// <summary>The game's own shaders back on every material that was changed, the copies unloaded.</summary>
  internal static void Leave()
  {
    // Nothing loaded (the tick calls this on every frame while the one-time patch runs): nothing to do.
    if (Swapped.Count == 0 && ByOriginal.Count == 0 && Bundles.Count == 0)
    {
      Seen.Clear();
      loadedFor = 0f;
      loadedKey = "";
      return;
    }
    // Region mode: the renderers that were given a region's clone get their own materials back first, and the clones go; the ground's materials are given back below with
    // every other material that holds a copy.
    PoleShaderRegions.Leave();
    int back = 0, destroyed = 0, total = Swapped.Count;
    // The game's own shader for each name: the one most swapped materials had (a mod's bundle may carry a stand-in of the same name).
    var originals = Swapped.Values.Where(e => e.Original != null).GroupBy(e => e.Name)
      .ToDictionary(g => g.Key, g => (Shader?)g.GroupBy(e => e.Original).OrderByDescending(o => o.Count()).First().Key);
    foreach (var pair in Swapped)
    {
      var (material, e) = (pair.Key, pair.Value);
      if (material == null)
      {
        destroyed++;
        BetterContinents.Log($"Pole shader swap: material \"{e.Name}\" (id {e.Id}) was destroyed by the game; nothing to restore.");
        continue;
      }
      if (e.Original == null)
        continue;   // the game's shader object is gone: the pass below looks for it by name
      Restore(material, e.Original, e.Name);
      back++;
      BetterContinents.Log($"Pole shader swap: restored material \"{material.name}\" (id {e.Id}) to {e.Name}.");
    }
    // The copies carry the game's names, so a mod that asks for a shader by name (Shader.Find) while the swap is on may get a copy, and a material made from a swapped one
    // (new Material(m), Renderer.material) holds the copy too; the sweep never swaps those, as they draw with a copy already. Every material that still holds a copy is put
    // back on the game's own here, or the game's own would never come back to it.
    int others = 0, stuck = 0;
    if (CopyIds.Count > 0)
      foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
      {
        if (material == null)
          continue;
        var shader = material.shader;
        if (shader == null || !CopyIds.Contains(shader.GetInstanceID()))
          continue;
        var name = shader.name;
        if (!originals.TryGetValue(name, out var original) || original == null)
          originals[name] = original = GameShader(name);
        if (original == null)
        {
          if (stuck++ < 10)
            BetterContinents.LogWarning($"Pole shader swap: the game's {name} is not loaded; material \"{material.name}\" (id {material.GetInstanceID()}) keeps the copy.");
          continue;
        }
        Restore(material, original, name);
        if (others++ < 20)
          BetterContinents.Log($"Pole shader swap: material \"{material.name}\" (id {material.GetInstanceID()}) held a copy it was not given by the sweep (made from a swapped one, or with Shader.Find); restored to {name}.");
      }
    bool had = ByOriginal.Count > 0;
    Swapped.Clear();
    ByOriginal.Clear();
    DeepCopies.Clear();
    AshCopies.Clear();
    Seen.Clear();
    foreach (var bundle in Bundles)
      if (bundle != null)
        bundle.Unload(false);
    Bundles.Clear();
    loadedFor = 0f;
    loadedKey = "";
    bool forFixes = loadedForFixes;
    loadedForFixes = false;
    OriginalsByName.Clear();
    if (had)
      RaiseChanged();
    if (had || others > 0 || stuck > 0)
      BetterContinents.Log($"Pole shader swap: off; restored {back} of {total} swapped material(s) ({destroyed} destroyed by the game meanwhile) and {others} other material(s) that held a copy; {stuck} keep a copy (the game's shader is not loaded).");
    if (had && forFixes)
      BetterContinents.DynamicPatch();
  }

  private static void Restore(Material material, Shader original, string name)
  {
    var held = SeaDraw.Capture(material);
    material.shader = original;
    SeaDraw.Restore(material, held);
    if (name == SeaDraw.GameShaderName)
      SeaDraw.KeepWind(material);
  }

  // The game's own shader of that name among the loaded ones (no copy); a supported one first.
  private static Shader? GameShader(string name)
  {
    Shader? any = null;
    foreach (var shader in Resources.FindObjectsOfTypeAll<Shader>())
    {
      if (shader == null || shader.name != name || CopyIds.Contains(shader.GetInstanceID()))
        continue;
      if (shader.isSupported)
        return shader;
      any ??= shader;
    }
    return any;
  }
}
