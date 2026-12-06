// Added by Wubarrk on 2026-11-24 for the pole shader swap (0.11.0, stage 1: loads what tools/shader-swap made).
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
  private static bool failed;
  private static float nextSweep, loadedAt;
  private static readonly HashSet<string> Missed = [];
  private static readonly Dictionary<string, (int Yes, int No)> ReadBack = [];
  private static readonly HashSet<int> IdsSaid = [];
  private static string state = "off";

  internal static string State => state;
  private static bool saidNoGraphics;
  /// <summary>Offline tests: whether the swap is wanted, in place of the switch and the pole fixes.</summary>
  internal static Func<bool>? WantedOverride;
  internal static void ResetForTest() { saidNoGraphics = false; state = "off"; }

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
  private static bool WaterWanted => Environment.GetEnvironmentVariable("BC_POLE_SHADER_WATER") == "1";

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
      bool want = WantedOverride != null ? WantedOverride() : Enabled is { Value: true } && PoleFixes.Active;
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
      BetterContinents.LogError($"Pole shader swap: failed ({e.GetType().Name}: {e.Message}); the game's own shaders stay.");
      try { Leave(); } catch (Exception) { }
    }
  }

  // The rest of the tick, apart so that the guard above runs (and is tested offline) without the engine's own methods being resolved.
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
  private static void TickWork(bool want)
  {
    if (!want)
    {
      if (Swapped.Count > 0 || ByOriginal.Count > 0)
        Leave();
      state = Enabled is { Value: true } ? "waiting for a stretched world" : "off";
      return;
    }
    if (failed && loadedFor == PoleFixes.Stretch)
      return;
    if (ByOriginal.Count == 0 || loadedFor != PoleFixes.Stretch)
    {
      Leave();
      var files = FilesFor(PoleFixes.Stretch);
      if (files == null)
        return;   // the one-time patch is still running (or has not started): the game's own shaders draw meanwhile
      Load(PoleFixes.Stretch, files);
      if (ByOriginal.Count == 0)
        return;
      // BC's own sea has nothing to draw for the rings once the patched Water is in use.
      BetterContinents.DynamicPatch();
    }
    float now = Time.unscaledTime;
    if (now >= nextSweep)
    {
      nextSweep = now + 3f;
      Sweep();
    }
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
    switch (PoleShaderCache.StateFor(s))
    {
      case PoleShaderCache.Phase.Idle:
        state = "patching the game's shaders (one time, in the background)";
        PoleShaderCache.Begin(s, Path.Combine(Application.streamingAssetsPath, "SoftRef", "Bundles"), Path.Combine(Paths.CachePath, "BetterContinents", "poleshaders"), WaterWanted, ModInfo.Version);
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
    var oldSuffix = $" (pole x{stretch})";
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
        if (name.EndsWith(oldSuffix, StringComparison.Ordinal))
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
          BetterContinents.LogWarning($"Pole shader swap: the copy of {name} for a stretch of {stretch} is not supported on this graphics device; skipped.");
          continue;
        }
        ByOriginal[name] = new Patched(copy, name);
        BetterContinents.Log($"Pole shader swap: the copy of {name} for a stretch of {stretch} (instance {copy.GetInstanceID()}, named \"{copy.name}\") loaded from {Path.GetFileName(file)}.");
      }
    }
    if (ByOriginal.Count == 0)
    {
      failed = true;
      state = "no usable shader in the poleshaders folder";
      BetterContinents.LogWarning("Pole shader swap: nothing usable was loaded; the game's own shaders stay.");
      return;
    }
    state = $"{ByOriginal.Count} shader(s) for a stretch of {s:0.###}";
    BetterContinents.Log($"Pole shader swap: on for a stretch of {s:0.###}: {string.Join(", ", ByOriginal.Keys)}.");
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
        Seen[id] = patched = !CopyIds.Contains(id) && ByOriginal.TryGetValue(shader.name, out var found) ? found : null;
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
      return;
    }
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
    Seen.Clear();
    foreach (var bundle in Bundles)
      if (bundle != null)
        bundle.Unload(false);
    Bundles.Clear();
    loadedFor = 0f;
    if (had || others > 0 || stuck > 0)
      BetterContinents.Log($"Pole shader swap: off; restored {back} of {total} swapped material(s) ({destroyed} destroyed by the game meanwhile) and {others} other material(s) that held a copy; {stuck} keep a copy (the game's shader is not loaded).");
    if (had)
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
