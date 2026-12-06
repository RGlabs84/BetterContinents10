// Modified by Wubarrk on 2026-09-22 for alt-biome planting (0.8.1), and on 2026-09-24 for world export and import (0.9.0), and on 2026-10-04 for the unifying refactor (0.10.0), and on 2026-10-06 for 16k worlds (0.10.3), and on 2026-10-07 for baked placements (0.10.4), and on 2026-10-13 for lakes and clearing (0.10.5).

using System;
using System.Collections.Generic;

namespace BetterContinents;

public partial class BetterContinents
{
  // Don't change order or remove any of these values, as they are used in the serialization logic.
  public enum DataKey
  {
    GlobalScale,
    MountainsAmount,
    SeaLevelAdjustment,
    MaxRidgeHeight,
    RidgeScale,
    RidgeBlendSigmoidB,
    RidgeBlendSigmoidXOffset,
    HeightMap,
    HeightMapPath,
    HeightMapAmount,
    HeightMapBlend,
    HeightMapAdd,
    OceanChannelsEnabled,
    RiversEnabled,
    BiomeMap,
    BiomeMapPath,
    ForestScale,
    ForestAmountOffset,
    OverrideStartPosition,
    LocationMap,
    LocationMapPath,
    RoughMap,
    RoughMapPath,
    RoughMapBlend,
    UseRoughInvertedAsFlat,
    FlatMapBlend,
    FlatMap,
    FlatMapPath,
    ForestMap,
    ForestMapPath,
    ForestMapMultiply,
    ForestMapAdd,
    DisableMapEdgeDropoff,
    MountainsAllowedAtCenter,
    ForestFactorOverrideAllTrees,
    HeightMapOverrideAll,
    HeightMapMask,
    BaseHeightNoise,
    BiomePrecision,
    PaintMapLegacy, // Obsolete with color mapping, only used recently so might be able to remove this after some time.
    PaintMapPath,
    HeatMap,
    HeatMapPath,
    HeatMapScale,
    LavaMap,
    LavaMapPath,
    MossMap,
    MossMapPath,
    AshlandGapEnabled,
    DeepNorthGapEnabled,
    TerrainMapLegacy, // Obsolete with color mapping, only used in test version so can be removed in the future.
    TerrainMapPath,
    TerrainMapColorLegacy, // Obsolete with color mapping, only used in test version so can be removed in the future.
    TerrainMap,
    PaintMap,
    WorldSize,
    EdgeSize,
    SpawnMapPath,
    SpawnMap,
    HeightMapAlpha,
    FixWaterColor,
    VegetationMap,
    VegetationMapPath,
    SkipDefaultLocations,
    // 0.8.1 (64-66). Each is written only when used, so a world that uses no alt-biome feature saves byte for byte
    // as in 0.8.0. Better Continents 0.8.0 stops at any of them ("Unknown feature") and treats the world as
    // vanilla without re-saving its settings; multiplayer already requires equal versions.
    // AltBiomes: one length-prefixed, self-versioned blob with the world's alt-biome options (AltBiomeSettings).
    AltBiomes,
    // AltBiomeMap: one length-prefixed, self-versioned block with the planted alt-biome map (ImageMapAltBiome).
    AltBiomeMap,
    // AltBiomeMapPath: the map's file path. Disk only, like every other map path; never sent to clients.
    AltBiomeMapPath,
    // 0.10 (67): a compact map (Compact Maps) of a world made since 0.10 (settings version 12) in its compressed tiles
    // (MapTiles.cs), followed by the map's own key (HeightMap, BiomeMap, ...) and its block. Better Continents 0.9 stops at
    // it ("Unknown feature") and treats the world as vanilla without re-saving its settings.
    TiledMap,
    // 0.10.3 (68): the world uses wide sectors (WorldSectors.cs): a flag, written only by a world that does (made wide, or converted),
    // so that every other world saves byte for byte as before. An older Better Continents stops at it ("Unknown feature") and treats
    // the world as vanilla, as it does a world with compact maps. The number is explicit: it is part of the file format.
    WideSectors = 68,
    // 0.10.3 (69): High Terrain, the mode as an int (HighTerrainMode), written only when it is not Auto, so
    // that every world that does not set it saves byte for byte as it did, and a world without the key reads as Auto. Better Continents 0.10.2 and
    // older stop at it ("Unknown feature") and treat the world as vanilla without re-saving its settings.
    HighTerrain = 69,
    // 0.10.4 (70): the world's baked layer (placements.bcp, format 1: BakedFormat.cs), as one byte array on disk; in the package sent to
    // players an empty one ("this world has a layer, sent apart": the layer goes to a player in a transfer of its own, so a change of the layer
    // leaves the package, its id and every cached copy alone). Written only by a world that has a layer, after every other key.
    Placements = 70,
    GameTerrain = 71,
    MountainNoise = 72,
    LocationExclusionMap = 73,
    LocationExclusionMapPath = 74,
    MistlandsNoise = 75,
    ColdMap = 76,
    ColdMapPath = 77,
    ColdMapScale = 78,
    DeepNorthWater = 79,
    AshlandsWater = 80,
    // 0.10.5 (81, 82), numbered after the 0.10.7 keys above: the world's lakes (Tarn's list, LakeSet.ToBlock) and its clearing mask (Tarn's bitmask, ClearMask.ToBlock), each one
    // length-prefixed blob whose first int32 is its format version. Written after every key above, only by a world that has them; an older Better Continents stops at the first
    // key it does not know ("Unknown feature") and treats the world as vanilla, as it does for the baked layer.
    Lakes = 81,
    Clearing = 82,
  }
  public partial class BetterContinentsSettings
  {
    // The settings versions. 1 to 10 are the old fixed layouts (DeserializeLegacy), and choose the base height formula
    // (Patcher.PatchGetBaseHeight). 11 is the keyed format: each value under its DataKey. 12 is the same format, for a
    // world made since the unifying refactor (0.10), with the fixes that change what a world is like, which only a new
    // world gets: its maps span its own World Size and Edge Size (MapsSpanWorldSize), where an older world's span
    // vanilla's 21000 m whatever World Size says, and the rest of the world is laid out to that size too
    // (LayoutFollowsWorldSize); and Heightmap Alpha reads the heightmap at full precision and blends it
    // with the game's own terrain by its alpha (HeightmapAlphaMode); Expand World Data's altitude rules apply over the
    // maps' heights (HeightBeforeBiomeRules); its lava biomes are hot where the biome map puts them (EwdLavaBiomesHot);
    // a terrain legend can name its biomes' grounds (TerrainNamesEwdGrounds); biome precision keeps its territories'
    // ground colours (PrecisionKeepsTerritories); its biome map's added biomes are saved with their names, which the
    // map follows when Expand World Data numbers them differently (in the alt-biome blob: AltBiomeSettings.Serialize,
    // ImageMapBiome.FollowNames); its biome precision goes up to 31 (FinerBiomePrecision); and its location map's pins
    // land exactly on their pixels, with the start position placed before them (ExactLocationPins,
    // StartBeforeLocationPins). Made compact (Compact Maps), it saves and sends its maps in compressed tiles
    // (DataKey.TiledMap, MapTiles.cs) instead of the pictures' bytes. A world keeps its version unless Override version holds
    // a number: one read as 12 is saved as 12, any older one as 11, as always; with a number there, that number is the
    // version every world is saved in and sent in (Serialize). Better Continents 0.9 reads a version 12 world as a version 11
    // one, and one with compact maps as vanilla (it stops at their tiles) without saving over its settings.
    public const int MaxVersion = 13;
    internal const int KeyedVersion = 11;
    internal const int UnifiedVersion = 12;
    // 13 is the same keyed format as 12, for a world made since 0.11.0, with the ring fixes (RingFixes): the Ashlands' terrain follows the layout and its coast the world's radius
    // (docs/RIM-AND-POLES.md, F1 and F2). A version 12 world keeps the terrain it had, bit for bit; a reader that knows only 12 reads a 13 as a 12 (every test on the version is ">=").
    internal const int RingsVersion = 13;

    // The version these settings are saved with when Override version says nothing.
    internal int SavedVersion => Math.Max(Version, KeyedVersion);

    // Whether the maps span this world's World Size and Edge Size (a world made since 0.10), or vanilla's 21000 m.
    // Expand World Size's size wins over both (BetterContinents.MapGeometry).
    public bool MapsSpanWorldSize => Version >= UnifiedVersion;

    // Whether the rest of the world follows its World Size and Edge Size as its maps do: the alt-biome grid, where the
    // locations go, the game's own biome bands, Ashlands and Deep North, its lakes and rivers, and the minimap
    // (WorldSizeHelper.Layout). A world made since 0.10; an older one keeps vanilla's layout, and World Size moves only its
    // edge. Expand World Size, when installed, lays out every world itself (BetterContinents.LayoutGeometry).
    internal bool LayoutFollowsWorldSize => Version >= UnifiedVersion;

    // Whether the Ashlands' terrain is laid out with the world (0.11.0): the width of its land (7500 m) and the band round its ring (1000 m) are scaled with the layout, as the ring
    // already is, and its coast ramps from the world's radius + 150 m as in the game's own world (the game's 10150 m), where an older world ramps from the edge's total radius
    // (WorldSizeHelper.GetAshlandsHeightTranspiler). Only a world made since 0.11.0 (version 13); every older world keeps its terrain.
    internal bool RingFixes => Version >= RingsVersion;

    // How the heightmap's alpha is read: not at all without Heightmap Alpha; with it, blended on a world made since 0.10,
    // and as it always was (8-bit heights, the alpha unused) on an older one.
    internal ImageMapFloat.HeightAlpha HeightmapAlphaMode =>
      !HeightMapAlpha ? ImageMapFloat.HeightAlpha.None
      : Version >= UnifiedVersion ? ImageMapFloat.HeightAlpha.Blend
      : ImageMapFloat.HeightAlpha.Legacy;

    // What this world does with a heightmap-fine.png beside its heightmap (fine heights: 8 more bits for every pixel, FineHeights.cs):
    // it reads it when it is made in the newest settings version (older ones save pictures, which have no room for it), reads the
    // heightmap at full precision (Heightmap Alpha as it was reads 8-bit grey) and Compact Maps is not Off. The world then holds its
    // maps as tiles (NoteFine), and saves the heightmap's block in the format that carries them.
    internal ImageMapFloat.FineRule FineHeightsRule =>
      Version < UnifiedVersion ? new(ImageMapFloat.FineUse.OldVersion, Version, HeightmapAmount)
      : HeightmapAlphaMode == ImageMapFloat.HeightAlpha.Legacy ? new(ImageMapFloat.FineUse.LegacyAlpha, Version, HeightmapAmount)
      : CompactMapsChoice == CompactMapsMode.Off ? new(ImageMapFloat.FineUse.CompactOff, Version, HeightmapAmount)
      : new(ImageMapFloat.FineUse.Read, Version, HeightmapAmount);

    // Whether Expand World Data's altitude rules (its GetBiomeHeight postfix: a biome's or a territory's altitude multiplier
    // and delta, water depth, height limits and lava dip) apply over the heights the maps give, as they do over the game's
    // own: on a world made since 0.10, Better Continents' height postfix runs before Expand World Data's; on an older one
    // after it, so the maps' heights replace them (Patcher's GetBiomeHeight toggles).
    internal bool HeightBeforeBiomeRules => Version >= UnifiedVersion;

    // Whether Expand World Data's lava biomes (its yaml's `lava: true`) are hot where the biome map puts them, as its own
    // world makes them: WorldGenerator.IsAshlands, which lets lava burn and samples the weather as in the Ashlands. A world
    // made since 0.10; on an older one only the Ashlands are (WorldGeneratorPatch.IsAshlandsFallbackPrefix).
    internal bool EwdLavaBiomesHot => Version >= UnifiedVersion;

    // Whether the terrain map's legend, read from its file, can name an Expand World Data biome for the ground (written
    // into the world as that biome's ground colour: ImageMapTerrain.NameEwdGrounds); a world made since 0.10. An older
    // one reads such a name as the legend always has, as a colour that does not parse.
    internal bool TerrainNamesEwdGrounds => Version >= UnifiedVersion;

    // Whether biome precision keeps a ground colour another mod's prefix gave first (Expand World Data's territory
    // colorTerrain), as vanilla's corner blend does: a world made since 0.10. On an older one the precision grid's colour
    // replaces it (Patcher's BiomeColor toggles).
    internal bool PrecisionKeepsTerritories => Version >= UnifiedVersion;

    // Whether biome precision goes up to 31 (cells of 2 m in a 64 m zone), or stops at 5 (11 m) as it always has: a world
    // made since 0.10 (BiomePrecisionGrid.MaxFor).
    internal bool FinerBiomePrecision => Version >= UnifiedVersion;

    // Whether a location map's pin lands exactly on its pixel, where the height and biome maps put that pixel (its
    // position i / (size - 1) across the map), and a pin of several pixels on the one nearest its middle, with the
    // locations sharing a colour dealt out the same way every time; or, as always, at the corner of a pixel of the
    // pin picked at random (i / size: up to a pixel to the south-west of where the maps put it). A world made since
    // 0.10 (ImageMapLocation), unless its maps are a world export's: an export writes each location's pixel for the
    // corner, so its pins are read there, as every version reads them. That is known only while the new world reads
    // its maps (FromConfig), which is when the pins are placed; a debug-mode reload of its location map reads them
    // exactly.
    internal bool ExactLocationPins => Version >= UnifiedVersion && !MapsFromExport;
    private bool MapsFromExport;

    // Whether the start position override is placed before the location map's pins, so that a pin in its zone cannot
    // take it (the game keeps one location per zone); an older world places it after them, as it always has
    // (ZoneSystemPatch.PlaceLocations).
    internal bool StartBeforeLocationPins => Version >= UnifiedVersion;

    // Compact Maps ([07 BetterContinents.Misc]): the world's maps keep their tiles compressed and decode each when it is read,
    // under Map Memory's budget, and the world saves and sends those tiles (DataKey.TiledMap) instead of the pictures. Set when a
    // world made since 0.10 is created with the setting On, or with Auto and a map of more than 8192 pixels across
    // (CompactForLargeMaps) or a heightmap with fine heights (NoteFine), or when a world's settings hold tiles; a world keeps it for
    // good. Better Continents 0.9 cannot read such a world.
    internal bool CompactMaps;

    // What the Compact Maps setting said when this world was made (SetCompactMaps); not saved. Off keeps it from being compact whatever
    // its maps, and from reading a heightmap-fine.png (FineHeightsRule).
    internal CompactMapsMode CompactMapsChoice;
    // Wide sectors (WorldSectors.cs): the world has a sector and save chunks of its own for every zone out to 65 km, where the game gives everything
    // past 16.4 km one shared sector. Set when a world that reaches past the game's sectors is made with Wide Sectors Auto or On (FromConfig), or
    // converted by a machine that has it On; saved under DataKey.WideSectors by that world only, and a joining player's game follows it (it is sent).
    internal bool WideSectors;

    // This world's World Size and Edge Size as a size; null when they make no world (no size at all, or not a number).
    internal WorldGeometry? OwnGeometry
    {
      get
      {
        var size = new WorldGeometry(WorldSize, EdgeSize);
        return size.TotalRadius > 0f && !float.IsInfinity(size.TotalSize) && !float.IsNaN(size.TotalSize) ? size : null;
      }
    }

    // The version a new world gets: what an export folder's maps were encoded for (ConfigValues.SettingsVersion), else
    // the newest; for a world made "From Config", Override version when it names a keyed version (the version the world
    // is saved with, so the world plays the same before and after it is saved).
    internal static int NewWorldVersion(ConfigValues values, bool overridable) =>
      values.SettingsVersion
      ?? (overridable && int.TryParse(ConfigOverrideVersion.Value, out var v) && v >= KeyedVersion ? v : MaxVersion);

    // The names of the biome map's added biomes, as a world made since 0.10 saved them (read from the alt-biome blob).
    private Dictionary<Heightmap.Biome, string>? BiomeNamesAsRead;

    // Set when a planted alt-biome map could not be read: the world load then stops (AltBiomeControl) instead of
    // generating zones without the author's alt biomes.
    internal string? AltBiomeMapError;

    private static int BlockVersionOf(byte[] block) => block.Length >= 4 ? BitConverter.ToInt32(block, 0) : 0;

    // includeAltBiomes: false leaves the alt-biome keys out. The biome cache fingerprint uses that, because the
    // alt-biome options and map never change the biome point grid the cache holds. formatVersion: the settings version
    // to write; null takes Override version from the config (the world's own, SavedVersion, when it is empty).
    public void Serialize(ZPackage pkg, bool network, bool includeAltBiomes = true, int? formatVersion = null)
    {
      if (!EnabledForThisWorld)
      {
        pkg.Write(-1);
        return;
      }
      var version = formatVersion ?? (int.TryParse(ConfigOverrideVersion.Value, out var v) ? v : SavedVersion);
      // The layer is a key of the keyed format, and a world that takes the game's terrain is made in the newest one: neither is written in a
      // legacy layout, whatever Override version says (a layer there would be lost).
      if (GameTerrain)
        version = Math.Max(version, UnifiedVersion);
      else if (version < KeyedVersion && (Layer != null || LayerSentApart || LayerBytesAsRead != null || CarriesLakeData))
        version = KeyedVersion;
      // Room for as many bytes as the last package of this kind took, so the stream does not grow by doubling.
      PackageBytes.Reserve(pkg, network ? sentLength : savedLength);
      pkg.Write(version);
      if (version < 11)
      {
        SerializeLegacy(pkg, version, network);
        return;
      }
      // A world that takes the game's own terrain keeps no map and no setting (they mean nothing): its version, the sectors it uses, and its layer.
      if (GameTerrain)
      {
        if (WideSectors)
          pkg.Write((int)DataKey.WideSectors);
        WriteLayerKeys(pkg, network, includeAltBiomes);
        Finished(pkg, network);
        return;
      }
      // A compact map of a version 12 world is saved and sent in its tiles; every other map as the picture's bytes (the
      // biome, spawn and vegetation maps one byte a pixel), as always.
      bool tiled = version >= UnifiedVersion;

      if (GlobalScale != 0f)
      {
        pkg.Write((int)DataKey.GlobalScale);
        pkg.Write(GlobalScale);
      }
      if (MountainsAmount != 0f)
      {
        pkg.Write((int)DataKey.MountainsAmount);
        pkg.Write(MountainsAmount);
      }
      if (SeaLevelAdjustment != 0f)
      {
        pkg.Write((int)DataKey.SeaLevelAdjustment);
        pkg.Write(SeaLevelAdjustment);
      }
      if (MaxRidgeHeight != 0f)
      {
        pkg.Write((int)DataKey.MaxRidgeHeight);
        pkg.Write(MaxRidgeHeight);
      }
      if (RidgeScale != 0f)
      {
        pkg.Write((int)DataKey.RidgeScale);
        pkg.Write(RidgeScale);
      }
      if (RidgeBlendSigmoidB != 0f)
      {
        pkg.Write((int)DataKey.RidgeBlendSigmoidB);
        pkg.Write(RidgeBlendSigmoidB);
      }
      if (RidgeBlendSigmoidXOffset != 0f)
      {
        pkg.Write((int)DataKey.RidgeBlendSigmoidXOffset);
        pkg.Write(RidgeBlendSigmoidXOffset);
      }
      if (!OceanChannelsEnabled)
        pkg.Write((int)DataKey.OceanChannelsEnabled);

      if (HeightMap != null)
      {
        if (HeightMapAlpha)
          pkg.Write((int)DataKey.HeightMapAlpha);
        if (tiled && HeightMap.Compact)
          WriteTiled(pkg, DataKey.HeightMap, HeightMap.WriteBlock, "the heightmap");
        else
        {
          // A picture holds no fine heights: the world is saved in a settings version older than the one that made it.
          if (HeightMap.HasFine && !fineDropped)
          {
            fineDropped = true;
            LogWarning($"Fine heights: the world is saved in settings version {version} (Override version), which has no room for them, so its heightmap is saved without them. "
              + "The world reads them until it is loaded again.");
          }
          pkg.Write((int)DataKey.HeightMap);
          WriteBytes(pkg, HeightMap.SourceBytes(), "the heightmap");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.HeightMapPath);
          pkg.Write(HeightMap.FilePath);
        }
        if (HeightmapAmount != 1f)
        {
          pkg.Write((int)DataKey.HeightMapAmount);
          pkg.Write(HeightmapAmount);
        }
        if (HeightmapBlend != 1f)
        {
          pkg.Write((int)DataKey.HeightMapBlend);
          pkg.Write(HeightmapBlend);
        }
        if (HeightmapAdd != 0f)
        {
          pkg.Write((int)DataKey.HeightMapAdd);
          pkg.Write(HeightmapAdd);
        }
      }

      if (!RiversEnabled)
        pkg.Write((int)DataKey.RiversEnabled);

      if (BiomeMap != null)
      {
        if (tiled && BiomeMap.Compact)
          WriteTiled(pkg, DataKey.BiomeMap, w => BiomeMap.WriteBlock(w, network), "the biome map");
        else
        {
          pkg.Write((int)DataKey.BiomeMap);
          WriteBytes(pkg, BiomeMap.Serialize(network), "the biome map");
        }

        if (!network)
        {
          pkg.Write((int)DataKey.BiomeMapPath);
          pkg.Write(BiomeMap.FilePath);
        }
      }
      if (SpawnMap != null)
      {
        if (tiled && SpawnMap.Compact)
          WriteTiled(pkg, DataKey.SpawnMap, SpawnMap.WriteBlock, "the spawn map");
        else
        {
          pkg.Write((int)DataKey.SpawnMap);
          PackageBytes.Guard(pkg, "the spawn map", (long)SpawnMap.Size * SpawnMap.Size);
          SpawnMap.Serialize(pkg);
        }

        if (!network)
        {
          pkg.Write((int)DataKey.SpawnMapPath);
          pkg.Write(SpawnMap.FilePath);
        }
      }
      if (VegetationMap != null)
      {
        if (tiled && VegetationMap.Compact)
          WriteTiled(pkg, DataKey.VegetationMap, VegetationMap.WriteBlock, "the vegetation map");
        else
        {
          pkg.Write((int)DataKey.VegetationMap);
          PackageBytes.Guard(pkg, "the vegetation map", (long)VegetationMap.Size * VegetationMap.Size);
          VegetationMap.Serialize(pkg);
        }

        if (!network)
        {
          pkg.Write((int)DataKey.VegetationMapPath);
          pkg.Write(VegetationMap.FilePath);
        }
      }
      if (ForestScale != 1f)
      {
        pkg.Write((int)DataKey.ForestScale);
        pkg.Write(ForestScale);
      }
      if (ForestAmountOffset != 0f)
      {
        pkg.Write((int)DataKey.ForestAmountOffset);
        pkg.Write(ForestAmountOffset);
      }

      if (OverrideStartPosition)
      {
        pkg.Write((int)DataKey.OverrideStartPosition);
        pkg.Write(StartPositionX);
        pkg.Write(StartPositionY);
      }

      if (SkipDefaultLocations)
      {
        pkg.Write((int)DataKey.SkipDefaultLocations);
      }

      if (LocationMap != null)
      {
        pkg.Write((int)DataKey.LocationMap);
        LocationMap.Serialize(pkg);
        if (!network)
        {
          pkg.Write((int)DataKey.LocationMapPath);
          pkg.Write(LocationMap.FilePath);
        }
      }

      if (RoughMap != null)
      {
        if (tiled && RoughMap.Compact)
          WriteTiled(pkg, DataKey.RoughMap, RoughMap.WriteBlock, "the roughmap");
        else
        {
          pkg.Write((int)DataKey.RoughMap);
          WriteBytes(pkg, RoughMap.SourceBytes(), "the roughmap");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.RoughMapPath);
          pkg.Write(RoughMap.FilePath);
        }
        if (RoughmapBlend != 1f)
        {
          pkg.Write((int)DataKey.RoughMapBlend);
          pkg.Write(RoughmapBlend);
        }
      }

      if (UseRoughInvertedAsFlat)
        pkg.Write((int)DataKey.UseRoughInvertedAsFlat);
      if (FlatmapBlend != 0f)
      {
        pkg.Write((int)DataKey.FlatMapBlend);
        pkg.Write(FlatmapBlend);
      }
      if (!UseRoughInvertedAsFlat && FlatMap != null)
      {
        if (tiled && FlatMap.Compact)
          WriteTiled(pkg, DataKey.FlatMap, FlatMap.WriteBlock, "the flatmap");
        else
        {
          pkg.Write((int)DataKey.FlatMap);
          WriteBytes(pkg, FlatMap.SourceBytes(), "the flatmap");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.FlatMapPath);
          pkg.Write(FlatMap.FilePath);
        }
      }

      if (ForestMap != null)
      {
        if (tiled && ForestMap.Compact)
          WriteTiled(pkg, DataKey.ForestMap, ForestMap.WriteBlock, "the forest map");
        else
        {
          pkg.Write((int)DataKey.ForestMap);
          WriteBytes(pkg, ForestMap.SourceBytes(), "the forest map");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.ForestMapPath);
          pkg.Write(ForestMap.FilePath);
        }

        if (ForestmapMultiply != 1f)
        {
          pkg.Write((int)DataKey.ForestMapMultiply);
          pkg.Write(ForestmapMultiply);
        }
        if (ForestmapAdd != 1f)
        {
          pkg.Write((int)DataKey.ForestMapAdd);
          pkg.Write(ForestmapAdd);
        }
      }

      if (DisableMapEdgeDropoff)
        pkg.Write((int)DataKey.DisableMapEdgeDropoff);
      if (MountainsAllowedAtCenter)
        pkg.Write((int)DataKey.MountainsAllowedAtCenter);
      if (ForestFactorOverrideAllTrees)
        pkg.Write((int)DataKey.ForestFactorOverrideAllTrees);

      if (!HeightmapOverrideAll)
        pkg.Write((int)DataKey.HeightMapOverrideAll);
      if (HeightmapMask > 0f)
      {
        pkg.Write((int)DataKey.HeightMapMask);
        pkg.Write(HeightmapMask);
      }
      if (MountainNoise != 0f)
      {
        pkg.Write((int)DataKey.MountainNoise);
        pkg.Write(MountainNoise);
      }
      if (MistlandsNoise != 0f)
      {
        pkg.Write((int)DataKey.MistlandsNoise);
        pkg.Write(MistlandsNoise);
      }
      // Only a keyed version (11 and up) holds it: an older one has fixed fields, and a world saved in it is Auto when it is read.
      if (HighTerrainMode != HighTerrainMode.Auto)
      {
        pkg.Write((int)DataKey.HighTerrain);
        pkg.Write((int)HighTerrainMode);
      }

      if (BaseHeightNoise.NoiseLayers.Count > 0)
      {
        pkg.Write((int)DataKey.BaseHeightNoise);
        BaseHeightNoise.Serialize(pkg);
      }

      if (BiomePrecision > 0)
      {
        pkg.Write((int)DataKey.BiomePrecision);
        pkg.Write(BiomePrecision);
      }

      if (TerrainMap != null)
      {
        if (tiled && TerrainMap.Compact)
          WriteTiled(pkg, DataKey.TerrainMap, TerrainMap.WriteBlock, "the terrain map");
        else
        {
          pkg.Write((int)DataKey.TerrainMap);
          pkg.Write(TerrainMap.SourceColors);
          WriteBytes(pkg, TerrainMap.SourceBytes(), "the terrain map");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.TerrainMapPath);
          pkg.Write(TerrainMap.FilePath);
        }
      }
      if (PaintMap != null)
      {
        if (tiled && PaintMap.Compact)
          WriteTiled(pkg, DataKey.PaintMap, PaintMap.WriteBlock, "the paint map");
        else
        {
          pkg.Write((int)DataKey.PaintMap);
          pkg.Write(PaintMap.SourceColors);
          WriteBytes(pkg, PaintMap.SourceBytes(), "the paint map");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.PaintMapPath);
          pkg.Write(PaintMap.FilePath);
        }
      }
      if (LavaMap != null)
      {
        if (tiled && LavaMap.Compact)
          WriteTiled(pkg, DataKey.LavaMap, LavaMap.WriteBlock, "the lava map");
        else
        {
          pkg.Write((int)DataKey.LavaMap);
          WriteBytes(pkg, LavaMap.SourceBytes(), "the lava map");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.LavaMapPath);
          pkg.Write(LavaMap.FilePath);
        }
      }

      if (MossMap != null)
      {
        if (tiled && MossMap.Compact)
          WriteTiled(pkg, DataKey.MossMap, MossMap.WriteBlock, "the moss map");
        else
        {
          pkg.Write((int)DataKey.MossMap);
          WriteBytes(pkg, MossMap.SourceBytes(), "the moss map");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.MossMapPath);
          pkg.Write(MossMap.FilePath);
        }
      }

      if (HeatMap != null)
      {
        if (tiled && HeatMap.Compact)
          WriteTiled(pkg, DataKey.HeatMap, HeatMap.WriteBlock, "the heat map");
        else
        {
          pkg.Write((int)DataKey.HeatMap);
          WriteBytes(pkg, HeatMap.SourceBytes(), "the heat map");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.HeatMapPath);
          pkg.Write(HeatMap.FilePath);
        }

        if (HeatMapScale != 10f)
        {
          pkg.Write((int)DataKey.HeatMapScale);
          pkg.Write(HeatMapScale);
        }
      }

      if (LocationExclusionMap != null)
      {
        if (tiled && LocationExclusionMap.Compact)
          WriteTiled(pkg, DataKey.LocationExclusionMap, LocationExclusionMap.WriteBlock, "the location exclusion map");
        else
        {
          pkg.Write((int)DataKey.LocationExclusionMap);
          WriteBytes(pkg, LocationExclusionMap.SourceBytes(), "the location exclusion map");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.LocationExclusionMapPath);
          pkg.Write(LocationExclusionMap.FilePath);
        }
      }

      if (ColdMap != null)
      {
        if (tiled && ColdMap.Compact)
          WriteTiled(pkg, DataKey.ColdMap, ColdMap.WriteBlock, "the cold map");
        else
        {
          pkg.Write((int)DataKey.ColdMap);
          WriteBytes(pkg, ColdMap.SourceBytes(), "the cold map");
        }
        if (!network)
        {
          pkg.Write((int)DataKey.ColdMapPath);
          pkg.Write(ColdMap.FilePath);
        }

        if (ColdMapScale != 10f)
        {
          pkg.Write((int)DataKey.ColdMapScale);
          pkg.Write(ColdMapScale);
        }
      }

      if (AshlandsGapEnabled)
        pkg.Write((int)DataKey.AshlandGapEnabled);
      if (DeepNorthGapEnabled)
        pkg.Write((int)DataKey.DeepNorthGapEnabled);
      if (WorldSize != 10000f)
      {
        pkg.Write((int)DataKey.WorldSize);
        pkg.Write(WorldSize);
      }
      if (EdgeSize != 500f)
      {
        pkg.Write((int)DataKey.EdgeSize);
        pkg.Write(EdgeSize);
      }
      if (!FixWaterColor)
        pkg.Write((int)DataKey.FixWaterColor);
      if (!AshlandsWater)
        pkg.Write((int)DataKey.AshlandsWater);
      if (!DeepNorthWater)
        pkg.Write((int)DataKey.DeepNorthWater);
      if (WideSectors)
        pkg.Write((int)DataKey.WideSectors);

      if (includeAltBiomes)
      {
        // A world made since 0.10 saves the names of its biome map's added biomes in the alt-biome blob, the one place
        // older builds keep something new (AltBiomeSettings.Serialize); with no alt-biome options of its own, the blob
        // carries only them.
        var biomeNames = !network && version >= UnifiedVersion ? BiomeMap?.NamesToSave() : null;
        if (AltBiomesBlobAsRead != null)
        {
          pkg.Write((int)DataKey.AltBiomes);
          pkg.Write(AltBiomesBlobAsRead);
        }
        else if (AltBiomes != null && !AltBiomes.IsLegacyEquivalent(WorldSize + EdgeSize))
        {
          pkg.Write((int)DataKey.AltBiomes);
          pkg.Write(AltBiomes.Serialize(biomeNames, carriesOnly: false));
        }
        else if (biomeNames is { Count: > 0 })
        {
          pkg.Write((int)DataKey.AltBiomes);
          pkg.Write((AltBiomes ?? AltBiomeSettings.Legacy).Serialize(biomeNames, carriesOnly: true));
        }
        if (AltBiomeMap != null || AltBiomeMapBlockAsRead != null)
        {
          pkg.Write((int)DataKey.AltBiomeMap);
          pkg.Write(AltBiomeMapBlockAsRead ?? AltBiomeMap!.ToBlock());
          if (!network && AltBiomeMap != null)
          {
            pkg.Write((int)DataKey.AltBiomeMapPath);
            pkg.Write(AltBiomeMap.FilePath);
          }
        }
      }
      WriteLayerKeys(pkg, network, includeAltBiomes);
      Finished(pkg, network);
    }

    private void Finished(ZPackage pkg, bool network)
    {
      pkg.Flush();
      if (network)
        sentLength = pkg.m_stream.Length;
      else
        savedLength = pkg.m_stream.Length;
    }

    // The keys of 0.10.4, after every other: that the terrain is the game's own, and the baked layer. A world with neither saves byte for
    // byte as before. On disk the layer is one byte array; in the package sent to players an empty one, which says "this world has a layer, sent
    // apart" (BakedTransfer sends it on its own, so a change of the layer leaves the package, its id and every cached copy alone). A layer
    // that could not be read is saved back as it was. The biome cache's fingerprint (includeAltBiomes false) leaves them out: neither
    // changes the biome grid it holds. 0.10.5 adds the lakes and the clearing mask after them (WriteLakeKeys).
    private void WriteLayerKeys(ZPackage pkg, bool network, bool includeAltBiomes)
    {
      if (!includeAltBiomes)
        return;
      if (GameTerrain)
        pkg.Write((int)DataKey.GameTerrain);
      if (network ? Layer != null || LayerSentApart : Layer != null || LayerBytesAsRead != null)
      {
        pkg.Write((int)DataKey.Placements);
        if (network)
          pkg.Write(0);
        else if (Layer is { } layer)
        {
          PackageBytes.Guard(pkg, "the baked layer", layer.Length);
          PackageBytes.WriteBlock(pkg, w => w.Write(layer.Bytes, 0, layer.Length));
        }
        else
          pkg.Write(LayerBytesAsRead!);
      }
      WriteLakeKeys(pkg);
    }

    // Whether the settings hold lake data of any kind (a set, a mask, or a blob this build cannot read and keeps): such a world is saved in the keyed format.
    private bool CarriesLakeData => Lakes != null || Clearing != null || LakesBlobAsRead != null || ClearingBlobAsRead != null;

    // 0.10.5, after every other key: the world's lakes (DataKey.Lakes, LakeSet.ToBlock) and its clearing mask (DataKey.Clearing, ClearMask.ToBlock), each a
    // length-prefixed blob whose first int32 is its format version. A world with neither writes neither, so it saves byte for byte as before; an older Better
    // Continents stops at 81 ("Unknown feature") and treats the world as vanilla, as it does for the baked layer. Disk and network alike: the lakes are small
    // and the mask is a few hundred kilobytes deflated, and a client that exports the world has them. A blob this build could not read goes back unchanged.
    private void WriteLakeKeys(ZPackage pkg)
    {
      if (Lakes != null || LakesBlobAsRead != null)
      {
        var blob = Lakes?.ToBlock() ?? LakesBlobAsRead!;
        pkg.Write((int)DataKey.Lakes);
        PackageBytes.Guard(pkg, "the lakes", blob.Length);
        pkg.Write(blob);
      }
      if (Clearing != null || ClearingBlobAsRead != null)
      {
        var blob = Clearing?.ToBlock() ?? ClearingBlobAsRead!;
        pkg.Write((int)DataKey.Clearing);
        PackageBytes.Guard(pkg, "the clearing mask", blob.Length);
        pkg.Write(blob);
      }
    }

    // The lakes' blob: kept as it is when it cannot be read (a newer format, or damaged), and the world plays without lakes (LakesError); it is saved back unchanged.
    private void ReadLakes(byte[] blob)
    {
      try
      {
        Lakes = LakeSet.FromBlock(blob);
        LakesBlobAsRead = null;
        LakesError = null;
      }
      catch (LakeFormatException e)
      {
        LakesError = $"the lakes in the world's settings cannot be read ({e.Message})";
        LogError($"Failed to read the lakes ({e.Message}). They are kept unchanged in the world's settings; the world plays without lakes.");
        Lakes = null;
        LakesBlobAsRead = blob;
      }
    }

    // The clearing mask's blob, likewise; but a world whose mask cannot be read does not load (ClearingError, AltBiomeControl): zones are generated once, and one
    // made without the mask would plant trees on every road for good.
    private void ReadClearing(byte[] blob)
    {
      try
      {
        Clearing = ClearMask.FromBlock(blob);
        ClearingBlobAsRead = null;
        ClearingError = null;
      }
      catch (LakeFormatException e)
      {
        ClearingError = $"the clearing mask in the world's settings cannot be read ({e.Message})";
        LogError($"Failed to read the clearing mask ({e.Message}). It is kept unchanged in the world's settings.");
        Clearing = null;
        ClearingBlobAsRead = blob;
      }
    }

    // The layer's bytes as the settings hold them. An empty array is a package sent to players: the layer comes apart. A layer that cannot
    // be read (made by a newer Better Continents, or damaged) is kept as it is, so that no save destroys it, and the world load stops
    // (LayerError), as it does for an alt-biome map that cannot be read.
    private void ReadLayer(byte[] bytes)
    {
      if (bytes.Length == 0)
      {
        LayerSentApart = true;
        return;
      }
      try
      {
        Layer = BakedLayer.Read(bytes, bytes.Length);
        LayerBytesAsRead = null;
        LayerError = null;
      }
      catch (BakedFormatException e)
      {
        LayerError = $"the baked layer in the world's settings cannot be read ({e.Message})";
        LogError($"Failed to read the baked layer ({e.Message}). It is kept unchanged in the world's settings.");
        Layer = null;
        LayerBytesAsRead = bytes;
      }
    }

    // How long the last package of each kind was (Serialize): the room it starts with.
    private long savedLength, sentLength;

    // Whether the loss of the heightmap's fine heights, in a settings version without room for them, has been said (Serialize).
    private bool fineDropped;

    // A map in tiles (a world made since 0.10): DataKey.TiledMap, the map's own key, its block. The block is written straight
    // into the package (0.10.3: it was an array of its own first, and the package copied that); the package is checked
    // against its limit after it, as a block of tiles is a small part of it.
    private static void WriteTiled(ZPackage pkg, DataKey key, Action<System.IO.BinaryWriter> block, string what)
    {
      pkg.Write((int)DataKey.TiledMap);
      pkg.Write((int)key);
      PackageBytes.WriteBlock(pkg, block);
      PackageBytes.Guard(pkg, what, 0);
    }

    // A map's bytes (the picture's, or a biome map's one byte a pixel), after a check that the package has room for them.
    private static void WriteBytes(ZPackage pkg, byte[] bytes, string what)
    {
      PackageBytes.Guard(pkg, what, bytes.Length);
      pkg.Write(bytes);
    }

    // Whether the key is one of a map this version reads in tiles.
    private bool ReadTiledMap(DataKey key, System.IO.Stream block)
    {
      switch (key)
      {
        case DataKey.HeightMap: HeightMap = ImageMapFloat.FromBlock(block); return true;
        case DataKey.BiomeMap: BiomeMap = ImageMapBiome.FromBlock(block); return true;
        case DataKey.SpawnMap: SpawnMap = ImageMapSpawn.FromBlock(block); return true;
        case DataKey.VegetationMap: VegetationMap = ImageMapSpawn.FromBlock(block); return true;
        case DataKey.RoughMap: RoughMap = ImageMapFloat.FromBlock(block); return true;
        case DataKey.FlatMap: FlatMap = ImageMapFloat.FromBlock(block); return true;
        case DataKey.ForestMap: ForestMap = ImageMapFloat.FromBlock(block); return true;
        case DataKey.TerrainMap: TerrainMap = ImageMapTerrain.FromBlock(block); return true;
        case DataKey.PaintMap: PaintMap = ImageMapPaint.FromBlock(block); return true;
        case DataKey.LavaMap: LavaMap = ImageMapFloat.FromBlock(block); return true;
        case DataKey.MossMap: MossMap = ImageMapFloat.FromBlock(block); return true;
        case DataKey.HeatMap: HeatMap = ImageMapFloat.FromBlock(block); return true;
        case DataKey.LocationExclusionMap: LocationExclusionMap = ImageMapFloat.FromBlock(block); return true;
        case DataKey.ColdMap: ColdMap = ImageMapFloat.FromBlock(block); return true;
        default: return false;
      }
    }

    private void Deserialize(ZPackage pkg)
    {
      Version = pkg.ReadInt();
      if (Version == -1)
      {
        EnabledForThisWorld = false;
        return;
      }
      if (Version < 11)
      {
        DeserializeLegacy(pkg, Version);
        return;
      }
      EnabledForThisWorld = true;

      while (pkg.m_stream.Position < pkg.m_stream.Length)
      {
        var key = (DataKey)pkg.ReadInt();
        string path;
        switch (key)
        {
          case DataKey.GlobalScale:
            GlobalScale = pkg.ReadSingle();
            break;
          case DataKey.MountainsAmount:
            MountainsAmount = pkg.ReadSingle();
            break;
          case DataKey.SeaLevelAdjustment:
            SeaLevelAdjustment = pkg.ReadSingle();
            break;
          case DataKey.MaxRidgeHeight:
            MaxRidgeHeight = pkg.ReadSingle();
            break;
          case DataKey.RidgeScale:
            RidgeScale = pkg.ReadSingle();
            break;
          case DataKey.RidgeBlendSigmoidB:
            RidgeBlendSigmoidB = pkg.ReadSingle();
            break;
          case DataKey.RidgeBlendSigmoidXOffset:
            RidgeBlendSigmoidXOffset = pkg.ReadSingle();
            break;
          case DataKey.HeightMap:
            HeightMap = ImageMapFloat.Create(pkg.ReadByteArray(), HeightmapAlphaMode);
            break;
          case DataKey.HeightMapPath:
            path = pkg.ReadString();
            if (HeightMap != null)
              HeightMap.FilePath = path;
            break;
          case DataKey.HeightMapAmount:
            HeightmapAmount = pkg.ReadSingle();
            break;
          case DataKey.HeightMapBlend:
            HeightmapBlend = pkg.ReadSingle();
            break;
          case DataKey.HeightMapAdd:
            HeightmapAdd = pkg.ReadSingle();
            break;
          case DataKey.HeightMapAlpha:
            HeightMapAlpha = true;
            break;
          case DataKey.OceanChannelsEnabled:
            OceanChannelsEnabled = false;
            break;
          case DataKey.RiversEnabled:
            RiversEnabled = false;
            break;
          case DataKey.BiomeMap:
            BiomeMap = ImageMapBiome.Create(pkg.ReadByteArray());
            break;
          case DataKey.BiomeMapPath:
            path = pkg.ReadString();
            if (BiomeMap != null)
              BiomeMap.FilePath = path;
            break;
          case DataKey.ForestScale:
            ForestScale = pkg.ReadSingle();
            break;
          case DataKey.ForestAmountOffset:
            ForestAmountOffset = pkg.ReadSingle();
            break;
          case DataKey.OverrideStartPosition:
            OverrideStartPosition = true;
            StartPositionX = pkg.ReadSingle();
            StartPositionY = pkg.ReadSingle();
            break;
          case DataKey.SkipDefaultLocations:
            SkipDefaultLocations = true;
            break;
          case DataKey.LocationMap:
            LocationMap = ImageMapLocation.Create(pkg);
            break;
          case DataKey.LocationMapPath:
            path = pkg.ReadString();
            if (LocationMap != null)
              LocationMap.FilePath = path;
            break;
          case DataKey.RoughMap:
            RoughMap = ImageMapFloat.Create(pkg.ReadByteArray(), false);
            break;
          case DataKey.RoughMapPath:
            path = pkg.ReadString();
            if (RoughMap != null)
              RoughMap.FilePath = path;
            break;
          case DataKey.RoughMapBlend:
            RoughmapBlend = pkg.ReadSingle();
            break;
          case DataKey.UseRoughInvertedAsFlat:
            UseRoughInvertedAsFlat = true;
            break;
          case DataKey.FlatMapBlend:
            FlatmapBlend = pkg.ReadSingle();
            break;
          case DataKey.FlatMap:
            FlatMap = ImageMapFloat.Create(pkg.ReadByteArray(), false);
            break;
          case DataKey.FlatMapPath:
            path = pkg.ReadString();
            if (FlatMap != null)
              FlatMap.FilePath = path;
            break;
          case DataKey.ForestMap:
            ForestMap = ImageMapFloat.Create(pkg.ReadByteArray(), false);
            break;
          case DataKey.ForestMapPath:
            path = pkg.ReadString();
            if (ForestMap != null)
              ForestMap.FilePath = path;
            break;
          case DataKey.ForestMapMultiply:
            ForestmapMultiply = pkg.ReadSingle();
            break;
          case DataKey.ForestMapAdd:
            ForestmapAdd = pkg.ReadSingle();
            break;
          case DataKey.DisableMapEdgeDropoff:
            DisableMapEdgeDropoff = true;
            break;
          case DataKey.MountainsAllowedAtCenter:
            MountainsAllowedAtCenter = true;
            break;
          case DataKey.ForestFactorOverrideAllTrees:
            ForestFactorOverrideAllTrees = true;
            break;
          case DataKey.HeightMapOverrideAll:
            HeightmapOverrideAll = false;
            break;
          case DataKey.HeightMapMask:
            HeightmapMask = pkg.ReadSingle();
            break;
          case DataKey.MountainNoise:
            MountainNoise = pkg.ReadSingle();
            break;
          case DataKey.MistlandsNoise:
            MistlandsNoise = pkg.ReadSingle();
            break;
          case DataKey.HighTerrain:
            var mode = pkg.ReadInt();
            HighTerrainMode = HighTerrainModes.Of(mode);
            if ((int)HighTerrainMode != mode)
              LogWarning($"The world's settings hold High Terrain {mode}, which this version does not know: it is read as Auto.");
            break;
          case DataKey.BaseHeightNoise:
            BaseHeightNoise = NoiseStackSettings.Deserialize(pkg);
            break;
          case DataKey.BiomePrecision:
            BiomePrecision = pkg.ReadInt();
            break;
          case DataKey.TerrainMapColorLegacy:
            // Obsolete with color mapping, only used in test version so can be removed in the future.
            pkg.ReadByte();
            pkg.ReadByte();
            pkg.ReadByte();
            pkg.ReadByte();
            break;
          case DataKey.TerrainMapLegacy:
            TerrainMap = ImageMapTerrain.Create(pkg.ReadByteArray(), "");
            break;
          case DataKey.TerrainMap:
            var colors = pkg.ReadString();
            TerrainMap = ImageMapTerrain.Create(pkg.ReadByteArray(), colors);
            break;
          case DataKey.TerrainMapPath:
            path = pkg.ReadString();
            if (TerrainMap != null)
              TerrainMap.FilePath = path;
            break;
          case DataKey.PaintMapLegacy:
            PaintMap = ImageMapPaint.Create(pkg.ReadByteArray(), "");
            break;
          case DataKey.PaintMap:
            colors = pkg.ReadString();
            PaintMap = ImageMapPaint.Create(pkg.ReadByteArray(), colors);
            break;
          case DataKey.PaintMapPath:
            path = pkg.ReadString();
            if (PaintMap != null)
              PaintMap.FilePath = path;
            break;
          case DataKey.LavaMap:
            LavaMap = ImageMapFloat.Create(pkg.ReadByteArray(), false);
            break;
          case DataKey.LavaMapPath:
            path = pkg.ReadString();
            if (LavaMap != null)
              LavaMap.FilePath = path;
            break;
          case DataKey.MossMap:
            MossMap = ImageMapFloat.Create(pkg.ReadByteArray(), false);
            break;
          case DataKey.MossMapPath:
            path = pkg.ReadString();
            if (MossMap != null)
              MossMap.FilePath = path;
            break;
          case DataKey.VegetationMap:
            VegetationMap = ImageMapSpawn.Create(pkg, "");
            break;
          case DataKey.VegetationMapPath:
            path = pkg.ReadString();
            if (VegetationMap != null)
              VegetationMap.FilePath = path;
            break;
          case DataKey.HeatMap:
            HeatMap = ImageMapFloat.Create(pkg.ReadByteArray(), false);
            break;
          case DataKey.HeatMapPath:
            path = pkg.ReadString();
            if (HeatMap != null)
              HeatMap.FilePath = path;
            break;
          case DataKey.HeatMapScale:
            HeatMapScale = pkg.ReadSingle();
            break;
          case DataKey.AshlandGapEnabled:
            AshlandsGapEnabled = true;
            break;
          case DataKey.DeepNorthGapEnabled:
            DeepNorthGapEnabled = true;
            break;
          case DataKey.WorldSize:
            WorldSize = pkg.ReadSingle();
            break;
          case DataKey.EdgeSize:
            EdgeSize = pkg.ReadSingle();
            break;
          case DataKey.FixWaterColor:
            FixWaterColor = false;
            break;
          case DataKey.WideSectors:
            WideSectors = true;
            break;
          case DataKey.SpawnMap:
            SpawnMap = ImageMapSpawn.Create(pkg, "");
            break;
          case DataKey.SpawnMapPath:
            path = pkg.ReadString();
            if (SpawnMap != null)
              SpawnMap.FilePath = path;
            break;
          case DataKey.LocationExclusionMap:
            LocationExclusionMap = ImageMapFloat.Create(pkg.ReadByteArray(), false);
            break;
          case DataKey.LocationExclusionMapPath:
            path = pkg.ReadString();
            if (LocationExclusionMap != null)
              LocationExclusionMap.FilePath = path;
            break;
          case DataKey.ColdMap:
            ColdMap = ImageMapFloat.Create(pkg.ReadByteArray(), false);
            break;
          case DataKey.ColdMapPath:
            path = pkg.ReadString();
            if (ColdMap != null)
              ColdMap.FilePath = path;
            break;
          case DataKey.ColdMapScale:
            ColdMapScale = pkg.ReadSingle();
            break;
          case DataKey.DeepNorthWater:
            DeepNorthWater = false;
            break;
          case DataKey.AshlandsWater:
            AshlandsWater = false;
            break;
          case DataKey.AltBiomes:
            var altBiomeBlob = pkg.ReadByteArray();
            try
            {
              AltBiomes = AltBiomeSettings.Deserialize(altBiomeBlob, out BiomeNamesAsRead, out var carriesOnly);
              AltBiomesBlobAsRead = BlockVersionOf(altBiomeBlob) > AltBiomeSettings.FormatVersion ? altBiomeBlob : null;
              if (carriesOnly && AltBiomesBlobAsRead == null)
                AltBiomes = null;
            }
            catch (Exception e)
            {
              // The blob is length-prefixed, so the rest of the settings still load, and it is saved back unchanged.
              LogError($"Failed to read the alt-biome settings ({e.Message}); using vanilla alt-biome behaviour. They are kept unchanged in the world's settings.");
              AltBiomes = null;
              AltBiomesBlobAsRead = altBiomeBlob;
            }
            break;
          case DataKey.AltBiomeMap:
            var altBiomeBlock = pkg.ReadByteArray();
            try
            {
              AltBiomeMap = ImageMapAltBiome.FromBlock(altBiomeBlock);
              AltBiomeMapBlockAsRead = BlockVersionOf(altBiomeBlock) > ImageMapAltBiome.BlockVersion ? altBiomeBlock : null;
              AltBiomeMapError = null;
            }
            catch (Exception e)
            {
              // Kept unchanged so saving never destroys it; the world load stops (see AltBiomeMapError).
              AltBiomeMapError = $"the alt-biome map in the world's settings cannot be read ({e.Message})";
              LogError($"Failed to read the alt-biome map ({e.Message}). It is kept unchanged in the world's settings.");
              AltBiomeMap = null;
              AltBiomeMapBlockAsRead = altBiomeBlock;
            }
            break;
          case DataKey.AltBiomeMapPath:
            path = pkg.ReadString();
            if (AltBiomeMap != null)
              AltBiomeMap.FilePath = path;
            break;
          case DataKey.GameTerrain:
            GameTerrain = true;
            break;
          case DataKey.Placements:
            ReadLayer(pkg.ReadByteArray());
            break;
          case DataKey.Lakes:
            ReadLakes(pkg.ReadByteArray());
            break;
          case DataKey.Clearing:
            ReadClearing(pkg.ReadByteArray());
            break;
          case DataKey.TiledMap:
            var mapKey = (DataKey)pkg.ReadInt();
            bool known;
            // The block is read from the package's own buffer, not from a copy of it.
            using (var block = PackageBytes.ReadBlock(pkg))
              known = ReadTiledMap(mapKey, block);
            if (!known)
            {
              LogError("Failed to load the save file. Unknown feature: tiles of " + mapKey);
              EnabledForThisWorld = false;
              return;
            }
            CompactMaps = true;
            break;
          default:
            LogError("Failed to load the save file. Unknown feature: " + key);
            // Must stop because no way to know what to read next.
            EnabledForThisWorld = false;
            return;
        }

      }
      // A world made since 0.10 reads its map's added biomes by the names it saved with them.
      if (BiomeMap != null && BiomeNamesAsRead is { Count: > 0 })
        BiomeMap.FollowNames(BiomeNamesAsRead);
    }
    public void SerializeLegacy(ZPackage pkg, int version, bool network)
    {
      pkg.Write(0L);

      pkg.Write(EnabledForThisWorld);

      if (EnabledForThisWorld)
      {
        pkg.Write(GlobalScale);
        pkg.Write(MountainsAmount);
        pkg.Write(SeaLevelAdjustment);

        pkg.Write(MaxRidgeHeight);
        pkg.Write(RidgeScale);
        pkg.Write(RidgeBlendSigmoidB);
        pkg.Write(RidgeBlendSigmoidXOffset);

        if (HeightMap == null)
          pkg.Write(string.Empty);
        else
        {
          HeightMap.SerializeLegacy(pkg, version, network);
          pkg.Write(HeightmapAmount);
          pkg.Write(HeightmapBlend);
          pkg.Write(HeightmapAdd);
        }
        pkg.Write(OceanChannelsEnabled);

        if (version >= 2)
        {
          pkg.Write(RiversEnabled);

          if (BiomeMap == null)
            pkg.Write("");
          else
            BiomeMap.SerializeLegacy(pkg, version, network);
          pkg.Write(ForestScale);
          pkg.Write(ForestAmountOffset);

          pkg.Write(OverrideStartPosition);
          pkg.Write(StartPositionX);
          pkg.Write(StartPositionY);
        }

        if (version >= 3)
        {
          if (LocationMap == null)
            pkg.Write("");
          else
            LocationMap.SerializeLegacy(pkg, version, network);
        }

        if (version >= 5)
        {
          if (RoughMap == null)
            pkg.Write("");
          else
          {
            RoughMap.SerializeLegacy(pkg, version, network);
            pkg.Write(RoughmapBlend);
          }

          pkg.Write(UseRoughInvertedAsFlat);
          pkg.Write(FlatmapBlend);
          if (!UseRoughInvertedAsFlat)
          {
            if (FlatMap == null)
              pkg.Write("");
            else
              FlatMap.SerializeLegacy(pkg, version, network);
          }

          if (ForestMap == null)
            pkg.Write("");
          else
          {
            ForestMap.SerializeLegacy(pkg, version, network);
            pkg.Write(ForestmapMultiply);
            pkg.Write(ForestmapAdd);
          }

          pkg.Write(DisableMapEdgeDropoff);
          pkg.Write(MountainsAllowedAtCenter);
          pkg.Write(ForestFactorOverrideAllTrees);
        }

        if (version >= 6)
        {
          pkg.Write(HeightmapOverrideAll);
          pkg.Write(HeightmapMask);
        }

        if (version >= 7)
        {
          BaseHeightNoise.Serialize(pkg);
        }
        if (version >= 9)
        {
          pkg.Write(BiomePrecision);
        }
        if (version >= 10)
        {
          if (PaintMap == null)
            pkg.Write("");
          else
            PaintMap.SerializeLegacy(pkg, version, network);
        }
      }
    }

    private void DeserializeLegacy(ZPackage pkg, int version)
    {
      Version = version;
      pkg.ReadLong();

      EnabledForThisWorld = pkg.ReadBool();
      if (!EnabledForThisWorld)
        return;
      Log("Loading legacy settings " + Version);

      GlobalScale = pkg.ReadSingle();
      MountainsAmount = pkg.ReadSingle();
      SeaLevelAdjustment = pkg.ReadSingle();

      MaxRidgeHeight = pkg.ReadSingle();
      RidgeScale = pkg.ReadSingle();
      RidgeBlendSigmoidB = pkg.ReadSingle();
      RidgeBlendSigmoidXOffset = pkg.ReadSingle();

      string heightmapFilePath = pkg.ReadString();
      if (!string.IsNullOrEmpty(heightmapFilePath))
      {
        HeightMap = ImageMapFloat.Create(pkg.ReadByteArray(), heightmapFilePath, Version <= 4);
        HeightmapAmount = pkg.ReadSingle();
        HeightmapBlend = pkg.ReadSingle();
        HeightmapAdd = pkg.ReadSingle();
      }
      OceanChannelsEnabled = pkg.ReadBool();

      RiversEnabled = true;
      ForestScale = 1f;
      ForestAmountOffset = 0;
      OverrideStartPosition = false;
      StartPositionX = 0;
      StartPositionY = 0;
      SkipDefaultLocations = false;
      BaseHeightNoise = new();
      HeightmapOverrideAll = false;
      HeightmapMask = 0;
      BiomePrecision = 0;
      MountainNoise = 0f;
      MistlandsNoise = 0f;
      LocationExclusionMap = null;
      ColdMap = null;
      ColdMapScale = 10f;
      DeepNorthWater = true;
      AshlandsWater = true;

      if (Version >= 2)
      {
        RiversEnabled = pkg.ReadBool();
        BiomeMap = ImageMapBiome.LoadLegacy(pkg, Version);

        ForestScale = pkg.ReadSingle();
        ForestAmountOffset = pkg.ReadSingle();

        OverrideStartPosition = pkg.ReadBool();
        StartPositionX = pkg.ReadSingle();
        StartPositionY = pkg.ReadSingle();
      }
      if (Version >= 3)
        LocationMap = ImageMapLocation.LoadLegacy(pkg, Version);
      if (Version >= 5)
      {
        string roughmapFilePath = pkg.ReadString();
        if (!string.IsNullOrEmpty(roughmapFilePath))
        {
          RoughMap = ImageMapFloat.Create(pkg.ReadByteArray(), roughmapFilePath, false);
          RoughmapBlend = pkg.ReadSingle();
        }

        UseRoughInvertedAsFlat = pkg.ReadBool();
        FlatmapBlend = pkg.ReadSingle();
        if (!UseRoughInvertedAsFlat)
        {
          string flatmapFilePath = pkg.ReadString();
          if (!string.IsNullOrEmpty(flatmapFilePath))
          {
            FlatMap = ImageMapFloat.Create(pkg.ReadByteArray(), flatmapFilePath, false);
          }
        }
        string forestmapFilePath = pkg.ReadString();
        if (!string.IsNullOrEmpty(forestmapFilePath))
        {
          ForestMap = ImageMapFloat.Create(pkg.ReadByteArray(), forestmapFilePath, false);
          ForestmapMultiply = pkg.ReadSingle();
          ForestmapAdd = pkg.ReadSingle();
        }

        DisableMapEdgeDropoff = pkg.ReadBool();
        MountainsAllowedAtCenter = pkg.ReadBool();
        ForestFactorOverrideAllTrees = pkg.ReadBool();
      }
      if (Version >= 6)
      {
        HeightmapOverrideAll = pkg.ReadBool();
        HeightmapMask = pkg.ReadSingle();
      }
      if (Version >= 7)
        BaseHeightNoise = NoiseStackSettings.Deserialize(pkg);
      if (Version >= 9)
        BiomePrecision = pkg.ReadInt();
      if (Version >= 10)
        PaintMap = ImageMapPaint.LoadLegacy(pkg);
    }
  }
}