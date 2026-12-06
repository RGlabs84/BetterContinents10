// Added by Wubarrk on 2026-10-04 for the unifying refactor (0.10.0), and modified on 2026-10-06 for 16k worlds (0.10.3).
// SPDX-License-Identifier: MIT

using System;
using System.IO;

namespace BetterContinents;

public partial class BetterContinents
{
  public partial class BetterContinentsSettings
  {
    // Every kind of image map, declared once: what it is called, the file a Directory holds it as, the setting that
    // names its file, its console names, and how it loads, is set and reloads. All is the order the maps are listed in
    // (the Directory setting's text, a world export's sources/, bc reload); LoadOrder is the order a new world reads them
    // in. The save format (Serialize.cs) stays written out map by map: it is frozen.
    internal abstract class MapKind(string name, string fileName, SettingDef<string>? fileSetting, string? group, string reloadCommand)
    {
      // As the console shows it: "Heightmap".
      public readonly string Name = name;
      // Its standard name in a Directory, and in a world export's sources/.
      public readonly string FileName = fileName;
      // The setting that names its file; the flat map (settings version 6 and older) has none.
      public readonly SettingDef<string>? FileSetting = fileSetting;
      // The console group whose "fn" sets its file (bc <Group> fn). None for the flat map; the alt-biome map's is
      // "bc ab fn", which also replants.
      public readonly string? Group = group;
      // bc reload <ReloadCommand>.
      public readonly string ReloadCommand = reloadCommand;

      public abstract ImageMapBase? Map(BetterContinentsSettings settings);
      public bool Has(BetterContinentsSettings settings) => Map(settings) != null;
      // What a world export writes to its sources/ folder.
      public virtual ImageMapBase? Listed(BetterContinentsSettings settings) => Map(settings);

      // A new world's map, from the config (or c, an export.cfg laid over it) and the Directory (ReadConfig).
      internal abstract void Load(BetterContinentsSettings settings, ConfigValues c, string dir, bool lean);
      // bc <group> fn: the map from a resolved path; "" switches it off. True when the map from that path is in use.
      public abstract bool Set(BetterContinentsSettings settings, string path);
      // What bc <group> fn says when the path did not give a map.
      public virtual string NotLoaded(string path) => $"ERROR: Path {path} not found!";
      // bc reload: reads the picture (and its legend) again.
      public abstract void Reload(BetterContinentsSettings settings);
      // Decodes the picture it holds again, for a setting that changes how it is read (bc h alpha). No file is read.
      public virtual void Redecode(BetterContinentsSettings settings) { }

      // The file the map came from, under the Directory when it is there (bc <group> fn's value).
      public string Get(BetterContinentsSettings settings) => SimplePath(Map(settings)?.FilePath ?? string.Empty);
      // bc <group> fn's argument: a full path, a directory (its standard file name) or a file name in the Directory.
      public string Resolve(string path) => ResolvePath(path, FileName);
      // Where the config points now: bc reload's fallback when the map's own file is gone.
      internal virtual string ConfigPath => GetPath(ConfigMapSourceDir.Value, FileName, FileSetting!.Entry.Value);

      // The heightmap is the one map with a file beside its own: heightmap-fine.png, if the world reads it (FineHeightsRule), makes the world
      // compact (NoteFine), before the maps read after it are made.
      public static readonly MapKind Height = new MapKind<ImageMapFloat>("Heightmap", "heightmap.png", SettingsSchema.HeightmapFile, "h", "hm",
        s => s.HeightMap, (s, m) => s.HeightMap = m, (s, path) => s.NoteFine(ImageMapFloat.Create(path, s.HeightmapAlphaMode, s.CompactMaps, s.FineHeightsRule)), false,
        (s, m) =>
        {
          m.FineWish = s.FineHeightsRule;
          m.CreateMap(s.HeightmapAlphaMode);
          s.NoteFine(m);
        });
      public static readonly MapKind Biome = new BiomeMapKind();
      public static readonly MapKind Terrain = new MapKind<ImageMapTerrain>("Terrainmap", "terrainmap.png", SettingsSchema.TerrainmapFile, "terrain", "terrain",
        s => s.TerrainMap, (s, m) => s.TerrainMap = m, (s, path) => ImageMapTerrain.Create(path, s.TerrainNamesEwdGrounds, s.CompactMaps), true,
        (s, m) => { m.NamesEwdGrounds = s.TerrainNamesEwdGrounds; m.CreateMap(); });
      public static readonly MapKind Location = new MapKind<ImageMapLocation>("Locationmap", "locationmap.png", SettingsSchema.LocationmapFile, "l", "lm",
        s => s.LocationMap, (s, m) => s.LocationMap = m, (s, path) => ImageMapLocation.Create(path, s.ExactLocationPins), false,
        (s, m) => { m.ExactPins = s.ExactLocationPins; m.CreateMap(); });
      public static readonly MapKind Rough = new MapKind<ImageMapFloat>("Roughmap", "roughmap.png", SettingsSchema.RoughmapFile, "r", "rm",
        s => s.RoughMap, (s, m) => s.RoughMap = m, (s, path) => ImageMapFloat.Create(path, false, s.CompactMaps), true, (_, m) => m.CreateMap(false));
      public static readonly MapKind Flat = new FlatMapKind();
      public static readonly MapKind Forest = new MapKind<ImageMapFloat>("Forestmap", "forestmap.png", SettingsSchema.ForestmapFile, "fo", "fom",
        s => s.ForestMap, (s, m) => s.ForestMap = m, (s, path) => ImageMapFloat.Create(path, false, s.CompactMaps), true, (_, m) => m.CreateMap(false));
      public static readonly MapKind Heat = new MapKind<ImageMapFloat>("Heatmap", "heatmap.png", SettingsSchema.HeatmapFile, "heat", "heat",
        s => s.HeatMap, (s, m) => s.HeatMap = m, (s, path) => ImageMapFloat.Create(path, false, s.CompactMaps), true, (_, m) => m.CreateMap(false));
      public static readonly MapKind Cold = new MapKind<ImageMapFloat>("Coldmap", "coldmap.png", SettingsSchema.ColdmapFile, "cold", "cold",
        s => s.ColdMap, (s, m) => s.ColdMap = m, (s, path) => ImageMapFloat.Create(path, false, s.CompactMaps), true, (_, m) => m.CreateMap(false));
      public static readonly MapKind Paint = new MapKind<ImageMapPaint>("Paintmap", "paintmap.png", SettingsSchema.PaintmapFile, "paint", "paint",
        s => s.PaintMap, (s, m) => s.PaintMap = m, (s, path) => ImageMapPaint.Create(path, s.CompactMaps), true, (_, m) => m.CreateMap());
      public static readonly MapKind Lava = new MapKind<ImageMapFloat>("Lavamap", "lavamap.png", SettingsSchema.LavamapFile, "lava", "lava",
        s => s.LavaMap, (s, m) => s.LavaMap = m, (s, path) => ImageMapFloat.Create(path, false, s.CompactMaps), true, (_, m) => m.CreateMap(false));
      public static readonly MapKind Moss = new MapKind<ImageMapFloat>("Mossmap", "mossmap.png", SettingsSchema.MossmapFile, "moss", "moss",
        s => s.MossMap, (s, m) => s.MossMap = m, (s, path) => ImageMapFloat.Create(path, false, s.CompactMaps), true, (_, m) => m.CreateMap(false));
      public static readonly MapKind Vegetation = new MapKind<ImageMapSpawn>("Vegetationmap", "vegetationmap.png", SettingsSchema.VegetationmapFile, "vegetation", "vegetation",
        s => s.VegetationMap, (s, m) => s.VegetationMap = m, (s, path) => ImageMapSpawn.Create(path, s.CompactMaps), false, (_, m) => m.CreateMap());
      public static readonly MapKind Spawn = new MapKind<ImageMapSpawn>("Spawnmap", "spawnmap.png", SettingsSchema.SpawnmapFile, "spawn", "spawn",
        s => s.SpawnMap, (s, m) => s.SpawnMap = m, (s, path) => ImageMapSpawn.Create(path, s.CompactMaps), false, (_, m) => m.CreateMap());
      public static readonly MapKind AltBiome = new AltBiomeMapKind();
      public static readonly MapKind LocationExclusion = new LocationExclusionMapKind();

      public static readonly MapKind[] All = [Height, Biome, Terrain, Location, Rough, Flat, Forest, Heat, Cold, Paint, Lava, Moss, Vegetation, Spawn, AltBiome];
      // The order a new world has always read its maps in: their log lines, and the legends they write, come in this order.
      internal static readonly MapKind[] LoadOrder = [Height, Biome, Location, Rough, Forest, Terrain, Paint, Lava, Moss, Vegetation, Heat, Cold, Spawn, AltBiome];
    }

    // A map kind whose map is a T in one of the settings' fields. releasable: a world import (CreateForImport, lean)
    // drops its decoded pixels, as a preset stores the file's bytes; the heightmap keeps its pixels (a preset's thumbnail
    // is drawn from it), and the biome, location, vegetation, spawn and alt-biome maps are stored decoded. rebuild decodes
    // the picture again after a reload reads it.
    internal class MapKind<T>(string name, string fileName, SettingDef<string>? fileSetting, string? group, string reloadCommand,
        Func<BetterContinentsSettings, T?> get, Action<BetterContinentsSettings, T?> set, Func<BetterContinentsSettings, string, T?> create,
        bool releasable, Action<BetterContinentsSettings, T> rebuild)
      : MapKind(name, fileName, fileSetting, group, reloadCommand) where T : ImageMapBase
    {
      public override ImageMapBase? Map(BetterContinentsSettings settings) => get(settings);

      internal override void Load(BetterContinentsSettings settings, ConfigValues c, string dir, bool lean)
      {
        var map = create(settings, GetPath(dir, FileName, c.Get(FileSetting!.Entry)));
        if (lean && releasable)
          map?.ReleasePixels();
        set(settings, map);
      }

      public override bool Set(BetterContinentsSettings settings, string path)
      {
        set(settings, create(settings, path));
        return Has(settings);
      }

      // Into the same map. When its file is gone, the file the config names now, if that one is there.
      public override void Reload(BetterContinentsSettings settings)
      {
        var map = get(settings);
        if (map == null) return;
        if (!map.LoadSourceImage())
        {
          var configPath = ConfigPath;
          if (!File.Exists(configPath) || File.Exists(map.FilePath)) return;
          LogWarning($"Cannot find image {map.FilePath}: Using default path from config.");
          map.FilePath = configPath;
          if (!map.LoadSourceImage()) return;
        }
        rebuild(settings, map);
      }

      public override void Redecode(BetterContinentsSettings settings)
      {
        if (get(settings) is not { } map)
          return;
        // A compact map read from a world's tiles holds only them, decoded as they were: its picture is read again from
        // its file for the new reading.
        if (map.SourceData.Length == 0 && !map.LoadSourceImage())
        {
          LogWarning($"{Name}: the world holds only its decoded tiles and its picture {map.FilePath} cannot be read, so it keeps its current reading.");
          return;
        }
        rebuild(settings, map);
      }
    }

    // The biome map is only ever replaced by one whose picture and legend read cleanly (SetBiomePath, ReloadBiomeMap).
    private sealed class BiomeMapKind() : MapKind<ImageMapBiome>("Biomemap", "biomemap.png", SettingsSchema.BiomemapFile, "b", "bm",
        s => s.BiomeMap, (s, m) => s.BiomeMap = m, (s, path) => ImageMapBiome.Create(path, s.CompactMaps), false, (_, m) => m.CreateMap())
    {
      public override bool Set(BetterContinentsSettings settings, string path) => settings.SetBiomePath(path);
      public override string NotLoaded(string path) =>
        $"ERROR: {path} was not loaded (not found, or its legend has errors: see the log). The world keeps its current biome map.";
      public override void Reload(BetterContinentsSettings settings) => settings.ReloadBiomeMap();
    }

    // The alt-biome map: a new map clears what a newer Better Continents wrote (SetAltBiomePath, ReloadAltBiomeMap).
    private sealed class AltBiomeMapKind() : MapKind<ImageMapAltBiome>("Altbiomemap", "altbiomemap.png", SettingsSchema.AltBiomemapFile, null, "ab",
        s => s.AltBiomeMap, (s, m) => s.AltBiomeMap = m, (_, path) => ImageMapAltBiome.Create(path), false, (_, m) => m.CreateMap())
    {
      public override bool Set(BetterContinentsSettings settings, string path)
      {
        settings.SetAltBiomePath(path);
        return Has(settings);
      }
      public override void Reload(BetterContinentsSettings settings) => settings.ReloadAltBiomeMap();
    }

    // The flat map: settings version 6 and older only, never from the config, and listed only when it is its own picture.
    // A world that inverts its rough map instead reloads that; otherwise it falls back to the rough map's file.
    private sealed class FlatMapKind() : MapKind<ImageMapFloat>("Flatmap", "flatmap.png", null, null, "fm",
        s => s.FlatMap, (s, m) => s.FlatMap = m, (s, path) => ImageMapFloat.Create(path, false, s.CompactMaps), false, (_, m) => m.CreateMap(false))
    {
      public override ImageMapBase? Listed(BetterContinentsSettings settings) => settings.UseRoughInvertedAsFlat ? null : settings.FlatMap;
      internal override void Load(BetterContinentsSettings settings, ConfigValues c, string dir, bool lean) { }
      internal override string ConfigPath => Rough.ConfigPath;
      public override void Reload(BetterContinentsSettings settings)
      {
        if (settings.UseRoughInvertedAsFlat)
          Rough.Reload(settings);
        else
          base.Reload(settings);
      }
    }

    // A location exclusion mask (no_spawns_mask.png, or fallback nospawns.png): non-black pixels exclude default locations.
    private sealed class LocationExclusionMapKind() : MapKind<ImageMapFloat>("LocationExclusion", "no_spawns_mask.png", SettingsSchema.LocationExclusionFile, "nospawn", "nospawn",
        s => s.LocationExclusionMap, (s, m) => s.LocationExclusionMap = m, (s, path) => ImageMapFloat.Create(path, false, s.CompactMaps), true, (_, m) => m.CreateMap(false))
    {
      internal override void Load(BetterContinentsSettings settings, ConfigValues c, string dir, bool lean)
      {
        string path = GetPath(dir, "no_spawns_mask.png", c.Get(FileSetting!.Entry));
        if (!File.Exists(path) && !string.IsNullOrEmpty(dir))
        {
          string alt = Path.Combine(dir, "nospawns.png");
          if (File.Exists(alt))
            path = alt;
        }
        var map = ImageMapFloat.Create(path, false, settings.CompactMaps);
        if (lean)
          map?.ReleasePixels();
        settings.LocationExclusionMap = map;
      }
    }
  }
}

