// Added by Wubarrk on 2026-11-24 for the biome API (0.11.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace BetterContinents;

// What a mod that adds a biome (through Expand World Data's expand_biomes yaml) asks of Better Continents. Call it from any thread, at any time
// after your plugin's Awake; nothing here needs Better Continents to be the world's generator: on a world that does not use it every question
// is answered "no, 0 m".
//
//   RegisterBiome("wastes", new Color32(217, 153, 64, 255))   a name and the colour a biome map paints it in, so a map whose legend does not
//                                                             list the biome still reads its pixels as the biome (see below)
//   CoversBiome(x, z)                                         Better Continents puts a registered biome at this world position
//   EdgeDistance(x, z)                                        metres from here to the nearest place that is not that biome (0 outside it)
//
// Better Continents registers "wastes" itself, with the minimap colour of MonkeyMagicMan's The Wastes (D99940, Expand World Data's colorMap
// 0.85 0.6 0.25), so a map painted for The Wastes needs no legend entry for it.
//
// Registered colours. A biome map's legend (biomemap.txt) names each biome and its colour. A registered biome the legend does not list is added:
// a pixel of exactly that colour is that biome. Only an exact match, so a picture whose colours are nearly, but not, a registered colour reads as
// it always did (the nearest legend colour decides, as for every pixel), and an entry the legend does list (the biome, or the colour for another
// biome) always wins over the registered one.
//
// Distances. EdgeDistance reads a distance field made once when a world loads (BiomeRegions.Prepare), from the painted biome map and, on a world
// that was upgraded, the overlay (BiomeOverlay): a grid of at most 2048 cells across the maps, so a cell is about 10 m on a vanilla-sized world; the
// answer is within a cell of the true distance and changes smoothly. Nothing is allocated per call and no Unity API is used, so the terrain's builder
// threads may call it. On a world that was upgraded the region is the one painted; whether BiomeUpgrade keeps it out of explored ground at a point is
// not part of the distance (it is part of CoversBiome).
public static class BiomeApi
{
  // The Wastes' minimap colour (expand_biomes_wastes.yaml: colorMap 0.85, 0.6, 0.25), as 8-bit channels.
  public static readonly Color32 WastesColour = new(217, 153, 64, 255);
  public const string WastesName = "wastes";

  private static readonly ConcurrentDictionary<string, Color32> Registrations = new(StringComparer.OrdinalIgnoreCase)
  {
    [WastesName] = WastesColour,
  };
  private static int registrationVersion;

  // Registers (or recolours) a biome by its Expand World Data name. The colour's alpha is ignored. Registering a name the game does not have (yet)
  // is allowed: it takes effect when the biome exists.
  public static void RegisterBiome(string ewdName, Color32 colour)
  {
    if (string.IsNullOrWhiteSpace(ewdName))
      throw new ArgumentException("a biome needs a name", nameof(ewdName));
    var name = ewdName.Trim();
    colour.a = 255;
    if (Registrations.TryGetValue(name, out var existing) && existing.r == colour.r && existing.g == colour.g && existing.b == colour.b)
      return;
    Registrations[name] = colour;
    Interlocked.Increment(ref registrationVersion);
    BetterContinents.Log($"Biome API: \"{name}\" registered with colour {colour.r:X2}{colour.g:X2}{colour.b:X2}.");
  }

  public static void RegisterBiome(string ewdName, byte r, byte g, byte b) => RegisterBiome(ewdName, new Color32(r, g, b, 255));

  // "RRGGBB" or "#RRGGBB" (or r,g,b); false, and nothing registered, when the text is not a colour.
  public static bool RegisterBiome(string ewdName, string colour)
  {
    if (!Legends.TryParseColor32(colour, out var parsed))
      return false;
    RegisterBiome(ewdName, parsed);
    return true;
  }

  public static bool IsRegistered(string ewdName) => !string.IsNullOrWhiteSpace(ewdName) && Registrations.ContainsKey(ewdName.Trim());

  // The registrations, name order.
  public static IReadOnlyList<(string Name, Color32 Colour)> Registered =>
    [.. Registrations.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Select(kv => (kv.Key, kv.Value))];

  internal static int RegistrationVersion => Volatile.Read(ref registrationVersion);

  // True when Better Continents puts a registered biome at the world position (x east, z north, in metres): the painted biome map says so there, or the
  // world's overlay does and BiomeUpgrade lets it apply there (the ground is not explored).
  public static bool CoversBiome(float x, float z) => BiomeRegions.Query(x, z, Heightmap.Biome.None, out _);

  public static bool CoversBiome(string ewdName, float x, float z) =>
    BiomeRegions.TryResolve(ewdName, out var biome) && BiomeRegions.Query(x, z, biome, out _);

  public static bool CoversBiome(Heightmap.Biome biome, float x, float z) => biome != Heightmap.Biome.None && BiomeRegions.Query(x, z, biome, out _);

  // Metres from the world position to the nearest place that is not a registered biome; 0 where none is. For a biome's own distance (when two are
  // registered and touch) name it.
  public static float EdgeDistance(float x, float z) => BiomeRegions.Edge(x, z, Heightmap.Biome.None);

  public static float EdgeDistance(string ewdName, float x, float z) =>
    BiomeRegions.TryResolve(ewdName, out var biome) ? BiomeRegions.Edge(x, z, biome) : 0f;

  public static float EdgeDistance(Heightmap.Biome biome, float x, float z) => biome == Heightmap.Biome.None ? 0f : BiomeRegions.Edge(x, z, biome);

  // ---- for the biome map's legend ----------------------------------------------------------------------------------------------

  // The exact colours a map's pixels read as a registered biome, for the registered biomes the legend does not list: null when there are none
  // (the usual case), so a map without any is read exactly as before.
  internal static Dictionary<Color32, Heightmap.Biome>? LegendExtras(IReadOnlyDictionary<Heightmap.Biome, Color32> legend)
  {
    if (Registrations.IsEmpty)
      return null;
    Dictionary<Color32, Heightmap.Biome>? extras = null;
    foreach (var kv in Registrations)
    {
      if (!BiomeRegistry.TryParse(kv.Key, out var biome) || biome == Heightmap.Biome.None || BiomeRegistry.IsVanilla(biome) || !BiomeRegistry.IsUsable(biome))
        continue;
      if (legend.ContainsKey(biome))
        continue;
      var colour = kv.Value;
      if (legend.Values.Any(c => c.r == colour.r && c.g == colour.g && c.b == colour.b))
        continue;
      (extras ??= new Dictionary<Color32, Heightmap.Biome>(new Color32Comparer()))[colour] = biome;
    }
    return extras;
  }

  // The registered colour of a biome (the world export writes it in its legend), if the biome is registered.
  internal static bool TryGetColour(Heightmap.Biome biome, out Color32 colour)
  {
    colour = default;
    if (Registrations.IsEmpty || !BiomeRegistry.IsSingleBit(biome) || BiomeRegistry.IsVanilla(biome))
      return false;
    foreach (var kv in Registrations)
      if (BiomeRegistry.TryParse(kv.Key, out var parsed) && parsed == biome)
      {
        colour = kv.Value;
        return true;
      }
    return false;
  }
}

// The distance fields behind BiomeApi, and what is asked of them: one immutable Set (per world load, per change of the map, the overlay, the
// registrations or the game's biomes) behind a volatile reference.
internal static class BiomeRegions
{
  internal sealed class Set
  {
    // The things this set was made from: a different one means the set is stale.
    public ImageMapBiome? Map;
    public BiomeOverlay? Overlay;
    public int RegistrationVersion = -1;
    public Heightmap.Biome Usable;
    // The registered biomes the game has now, by name (no allocation to look up: ordinal, ignoring case) and as a mask.
    public Dictionary<string, Heightmap.Biome> ByName = new(StringComparer.OrdinalIgnoreCase);
    public Heightmap.Biome RegisteredMask;
    // The field of each registered biome that is painted somewhere, by the biome's flag.
    public Heightmap.Biome[] FieldBiomes = [];
    public RegionField[] Fields = [];
    public string Summary = "";
  }

  private static volatile Set current = new();
  private static readonly object BuildLock = new();

  // Whether a set is for what the world holds now.
  private static bool IsCurrent(Set set, ImageMapBiome? map, BiomeOverlay? overlay) =>
    set.Map == map && set.Overlay == overlay && set.RegistrationVersion == BiomeApi.RegistrationVersion && set.Usable == BiomeRegistry.Usable;

  private static Set Get()
  {
    var set = current;
    var map = BetterContinents.Settings.BiomeMapData;
    var overlay = BiomeOverlayStore.Current;
    if (IsCurrent(set, map, overlay))
      return set;
    // A stale set is rebuilt by the first caller; the others wait for it (a lookup that could not wait would answer differently on two threads).
    lock (BuildLock)
    {
      set = current;
      if (IsCurrent(set, map, overlay))
        return set;
      return current = Build(map, overlay);
    }
  }

  // Makes the set for the world as it is now (at a world's load, after the biome grid is built); a log line says what it holds.
  internal static void Prepare(string reason)
  {
    try
    {
      lock (BuildLock)
      {
        var set = current = Build(BetterContinents.Settings.BiomeMapData, BiomeOverlayStore.Current);
        if (set.Summary.Length > 0)
          BetterContinents.Log($"Biome regions ({reason}): {set.Summary}");
      }
    }
    catch (Exception e)
    {
      BetterContinents.LogError($"Biome regions: could not make the distance fields ({e.Message}); EdgeDistance answers 0 until the next world load.");
    }
  }

  // One test seam: a different world size and a cap on the grid.
  internal static int MaxFieldSize = RegionField.DefaultMaxSize;

  internal static Set Build(ImageMapBiome? map, BiomeOverlay? overlay)
  {
    var set = new Set
    {
      Map = map,
      Overlay = overlay,
      RegistrationVersion = BiomeApi.RegistrationVersion,
      Usable = BiomeRegistry.Usable,
    };
    var biomes = new List<Heightmap.Biome>();
    foreach (var (name, _) in BiomeApi.Registered)
      if (BiomeRegistry.TryParse(name, out var biome) && biome != Heightmap.Biome.None && BiomeRegistry.IsSingleBit(biome))
      {
        set.ByName[name] = biome;
        set.RegisteredMask |= biome;
        biomes.Add(biome);
      }
    var fieldBiomes = new List<Heightmap.Biome>();
    var fields = new List<RegionField>();
    var parts = new List<string>();
    var geometry = BetterContinents.Geometry;
    var total = geometry.TotalSize;
    foreach (var biome in biomes.Distinct())
    {
      bool inMap = map != null && map.UsedBiomes.Contains(biome);
      var overlayBiome = overlay != null && BiomeRegistry.TryParse(overlay.BiomeName, out var ob) ? ob : Heightmap.Biome.None;
      bool inOverlay = overlay != null && overlayBiome == biome && overlay.Count > 0;
      if (!inMap && !inOverlay)
        continue;
      var clock = Stopwatch.StartNew();
      int size = RegionField.SizeFor(Math.Max(inMap ? map!.Size : 1, inOverlay ? overlay!.Size : 1), MaxFieldSize);
      var field = RegionField.Build(size, total, (col, row) =>
      {
        // The middle of the cell, in the world's metres and as a map position.
        float u = (col + 0.5f) / size, v = (row + 0.5f) / size;
        if (inMap && map!.GetValue(u, v) == biome)
          return true;
        return inOverlay && overlay!.Contains((u - 0.5f) * total, (v - 0.5f) * total);
      });
      fieldBiomes.Add(biome);
      fields.Add(field);
      parts.Add($"{BiomeRegistry.Name(biome)} {(100.0 * field.InsideCells / ((double)size * size)).ToString("0.00", CultureInfo.InvariantCulture)}% of the map" +
        $"{(inOverlay ? " (with the overlay)" : "")}, field {size} x {size} cells of {field.CellMetres.ToString("0.0", CultureInfo.InvariantCulture)} m, {clock.ElapsedMilliseconds} ms");
    }
    set.FieldBiomes = [.. fieldBiomes];
    set.Fields = [.. fields];
    set.Summary = string.Join("; ", parts);
    return set;
  }

  internal static bool TryResolve(string? name, out Heightmap.Biome biome)
  {
    biome = Heightmap.Biome.None;
    if (string.IsNullOrEmpty(name))
      return false;
    return Get().ByName.TryGetValue(name!, out biome);
  }

  // Whether `biome` (None: any registered) is at the position: the painted map's pixel says it is, or the overlay does and the upgrade gate lets it
  // apply there. `which` says which biome was found.
  internal static bool Query(float x, float z, Heightmap.Biome biome, out Heightmap.Biome which)
  {
    which = Heightmap.Biome.None;
    try
    {
      var set = Get();
      var mask = biome == Heightmap.Biome.None ? set.RegisteredMask : biome;
      if (mask == Heightmap.Biome.None)
        return false;
      var geometry = BetterContinents.Geometry;
      var map = set.Map;
      if (map != null)
      {
        var found = map.GetValue(geometry.Normalize(x), geometry.Normalize(z));
        if (found != Heightmap.Biome.None && (found & mask) != 0)
        {
          which = found;
          return true;
        }
      }
      if (BiomeOverlayStore.TryBiome(x, z, out var overlayBiome) && (overlayBiome & mask) != 0)
      {
        which = overlayBiome;
        return true;
      }
    }
    catch (Exception)
    {
      // A query from a builder thread never throws.
    }
    return false;
  }

  internal static float Edge(float x, float z, Heightmap.Biome biome)
  {
    try
    {
      if (!Query(x, z, biome, out var which))
        return 0f;
      var set = Get();
      for (int i = 0; i < set.FieldBiomes.Length; i++)
        if (set.FieldBiomes[i] == which)
          return set.Fields[i].EdgeDistance(x, z);
    }
    catch (Exception)
    {
    }
    return 0f;
  }

  // For the tests and 'bc info': the field of a biome, if one was made.
  internal static RegionField? FieldOf(Heightmap.Biome biome)
  {
    var set = current;
    for (int i = 0; i < set.FieldBiomes.Length; i++)
      if (set.FieldBiomes[i] == biome)
        return set.Fields[i];
    return null;
  }

  internal static string Summary => current.Summary;
}
