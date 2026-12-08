// Added by Wubarrk on 2026-10-04 for the unifying refactor (0.10.0), and modified on 2026-10-06 for the Forest Scale default (0.10.2), and on 2026-10-06 for 16k worlds (0.10.3), and on 2026-10-07 for baked placements (0.10.4), and on 2026-10-13 for BC's own water (0.10.5), and on 2026-10-13 for lakes and clearing (0.10.5), and on 2026-10-26 for Upgrade World compatibility (0.10.7).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using static BetterContinents.BetterContinents;

namespace BetterContinents;

/// <summary>What a setting is for, which decides who reads it and when.</summary>
internal enum SettingScope
{
  /// <summary>A default for NEW worlds: baked into a world's settings when the world is created (From Config, an import,
  /// a Directory's export.cfg) and never read again for that world.</summary>
  World,
  /// <summary>Applies while the game runs (LiveConfig): the export HUD and gate, the export defaults, the transfer rate. Also what a machine
  /// that runs a world decides for itself, when a world is made and when it loads (Wide Sectors); never part of a world, an export or an import.</summary>
  Live,
  /// <summary>This game's own bookkeeping and debug switches: never part of a world, an export or an import.</summary>
  Local,
}

/// <summary>What a live change of a world setting (the "bc" console in debug mode) has to redo.</summary>
internal enum LiveChange
{
  /// <summary>Everything that reads the settings: noise, patches, the minimap, the alt-biome grid and the zones.</summary>
  Regenerate,
  /// <summary>Biome precision: how zones sample the biomes, not the biomes - patches and the zones only.</summary>
  Precision,
  /// <summary>Heightmap Alpha: how the heightmap is read - decode it again, then everything Regenerate redoes.</summary>
  HeightmapDecode,
  /// <summary>High Terrain: which of the game's height rules are patched, not the world itself - DynamicPatch switches the patches, the alt-biome
  /// placement is made again for the height limit they lift, and the zones are generated again; the loaded terrain, the noise and the minimap are
  /// left as they are (HighTerrain.ModeChanged).</summary>
  Rules,
}

/// <summary>One setting, declared once: its config section, key, type, default, range and description; for a world
/// setting also where the world's settings hold it (in config units) and its "bc" console name. The config file, a new
/// world's settings, the console, the export's export.cfg and the import all read it from here, so none of them can
/// disagree with another about a default, a range or a name.</summary>
internal abstract class SettingDef(string key, string description, SettingScope scope)
{
  public readonly string Key = key;
  public readonly string Description = description;
  public readonly SettingScope Scope = scope;
  public bool Hidden;
  /// <summary>Its config section, "NN BetterContinents.&lt;Group&gt;" (set by SettingsSchema, known without a bound config).</summary>
  public string Section { get; internal set; } = "";

  /// <summary>The bound entry (after <see cref="SettingsSchema.Bind"/>).</summary>
  public abstract ConfigEntryBase EntryBase { get; }
  public abstract Type ValueType { get; }

  /// <summary>"bc &lt;group&gt; &lt;name&gt;" in the debug console, and the name its settings window shows; null when the
  /// console has no command for it.</summary>
  public string? ConsoleGroup, ConsoleName, ConsoleLabel;
  public LiveChange OnLiveChange = LiveChange.Regenerate;

  internal abstract void Bind(GroupBuilder group);

  /// <summary>Registers the bound entry as one the server owns (BcSync, 0.12.0).</summary>
  internal abstract void AddTo(ServerSync.ConfigSync sync);

  /// <summary>A world setting a new world copies straight into its settings (the maps and the alt-biome options are read
  /// by their own code).</summary>
  public abstract bool ReadsIntoSettings { get; }

  /// <summary>World settings: copies the value from the config (or an import's snapshot of it) into the settings.</summary>
  internal abstract void Read(ConfigValues values, BetterContinentsSettings settings);
}

internal sealed class SettingDef<T>(string key, string description, SettingScope scope, T defaultValue, Action<ConfigEntry<T>> assign)
  : SettingDef(key, description, scope) where T : IComparable
{
  public readonly T Default = defaultValue;
  public AcceptableValueBase? Range;
  /// <summary>A range for the console's settings window where the config has none.</summary>
  public (T Min, T Max)? ConsoleRange;
  /// <summary>The value as a world's settings hold it, in config units (for example Sea Level 0..1, not the offset).</summary>
  public Func<BetterContinentsSettings, T>? Get;
  public Action<BetterContinentsSettings, T>? Set;

  public ConfigEntry<T> Entry = null!;
  public override ConfigEntryBase EntryBase => Entry;
  public override Type ValueType => typeof(T);

  internal override void Bind(GroupBuilder group)
  {
    var builder = group.AddValue(Key).Description(SettingsSchema.IsSynced(this) ? Description + SettingsSchema.SyncedNote : Description).Default(Default);
    if (Range != null)
      builder.Range(Range);
    if (Hidden)
      builder.Hidden();
    builder.Bind(out Entry);
    if (Entry.Definition.Section != Section)
      LogError($"Config: {Key} was bound in section '{Entry.Definition.Section}', expected '{Section}'");
    assign(Entry);
  }

  internal override void AddTo(ServerSync.ConfigSync sync) => sync.AddConfigEntry(Entry).SynchronizedConfig = true;

  public override bool ReadsIntoSettings => Scope == SettingScope.World && Set != null;

  internal override void Read(ConfigValues values, BetterContinentsSettings settings)
  {
    if (Set != null)
      Set(settings, values.Get(Entry));
  }

  /// <summary>The console's range: the config's own, else <see cref="ConsoleRange"/>.</summary>
  public (T Min, T Max)? Limits => Range is AcceptableValueRange<T> r ? (r.MinValue, r.MaxValue) : ConsoleRange;
}

/// <summary>A config section: "NN BetterContinents.&lt;Name&gt;", where NN is its position. Sections are never reordered or
/// renamed, and a new one only ever goes last: the number is part of the name, so moving a section would rename every one
/// after it and reset the values players saved there.</summary>
internal sealed class SettingGroup(string name, params SettingDef[] settings)
{
  public readonly string Name = name;
  public readonly SettingDef[] Settings = settings;
}

/// <summary>Every Better Continents setting, in the order of BetterContinents.cfg.</summary>
internal static class SettingsSchema
{
  static SettingDef<T> S<T>(string key, string description, SettingScope scope, T defaultValue, Action<ConfigEntry<T>> assign) where T : IComparable =>
    new(key, description, scope, defaultValue, assign);

  static AcceptableValueRange<float> R(float min, float max) => new(min, max);
  static AcceptableValueRange<int> R(int min, int max) => new(min, max);

  // ---- 00 Debug -------------------------------------------------------------------------------------------------------
  public static readonly SettingDef<bool> Enabled = S("Enabled", "Whether this mod is enabled", SettingScope.World, true, e => ConfigEnabled = e);
  public static readonly SettingDef<bool> DebugMode = S("Debug Mode", "For editing a world's settings live with the bc commands. In a world that uses Better Continents, on the machine that runs it (single player or the host), it turns devcommands on when you spawn, shows \"Better Continents Debug Mode Enabled!\" at the top left, and adds a Better Continents button to the Esc menu and the large map that opens the settings window (Alt+F8 there does the same). Leave it off for a world you play.", SettingScope.Local, false, e => ConfigDebugModeEnabled = e);
  public static readonly SettingDef<string> DebugResetCommand = S("Debug Reset Command", "Empty (the default): Better Continents regenerates the zones itself after a change made with the bc commands and on 'bc regen'. Every generated zone is reset, and generates again with the current settings when somebody comes near, except zones within one zone of something a player built or worked on (a field, a path, levelled ground), a tombstone, a player connected from another machine (as far as their game keeps zones loaded around them), or you inside a dungeon. A location that reaches into one of those zones is kept whole. Players, what players built, tombstones and tamed animals are never removed. A console command written here (for example zones_reset start) runs instead.", SettingScope.Local, "", e => ConfigDebugResetCommand = e);
  public static readonly SettingDef<string> OverrideVersion = S("Override version", "Empty (the default): every world is saved in its own settings version (one older than 11 as 11), and a new world gets the newest (12, made by 0.10). A number here saves every world in that version instead, and a new world made From Config gets it when it is 11 or more: 11 makes worlds as Better Continents 0.9 did. For testing only: a world saved in an older version than its own loses what its version added.", SettingScope.World, "", e => ConfigOverrideVersion = e);
  public static readonly SettingDef<string> Directory = S("Directory", "A folder of maps, each loaded by its standard name: heightmap.png, biomemap.png, terrainmap.png, locationmap.png, roughmap.png, forestmap.png, heatmap.png, coldmap.png, paintmap.png, lavamap.png, mossmap.png, vegetationmap.png, spawnmap.png, altbiomemap.png (and the legends beside them), and lakes.txt and clearmask.bin (a world's lakes and its mask of ground kept free of trees, rocks and bushes, in Tarn's formats; tarn-lakes.txt and tarn-clear.bin are taken when those are missing). When it is set, the map file settings are not used. A folder with an export.cfg in it (a world export) also brings the settings in that file, which win over this one.", SettingScope.World, "", e => ConfigMapSourceDir = e);

  // ---- 01 Global ------------------------------------------------------------------------------------------------------
  public static readonly SettingDef<bool> SkipDefaultLocations = new("Skip Default Locations", "Skips the default location placement. Spawn temple and location map are still placed.", SettingScope.World, false, e => ConfigSkipDefaultLocations = e)
  { Get = s => s.SkipDefaultLocations, Set = (s, v) => s.SkipDefaultLocations = v, ConsoleGroup = "g", ConsoleName = "skipdefaultlocations", ConsoleLabel = "Skip default locations" };
  public static readonly SettingDef<float> ContinentSize = new("Continent Size", "Continent size", SettingScope.World, 0.5f, e => ConfigContinentSize = e)
  { Range = R(0f, 1f), Get = s => s.ContinentSize, Set = (s, v) => s.ContinentSize = v, ConsoleGroup = "g", ConsoleName = "cs", ConsoleLabel = "Continent size adjustment" };
  public static readonly SettingDef<float> WorldSize = new("World Size", "The world's radius in metres (vanilla 10000). A new world is made to its size: its maps span World Size + Edge Size, and its alt-biome grid, locations, the game's own biome bands, Ashlands, Deep North, lakes and rivers, and the minimap follow it. A world made by an older Better Continents keeps vanilla's 21000 m, and World Size only moves its edge. Expand World Size, when installed, sets the world's size and lays it out itself.", SettingScope.World, 10000f, e => ConfigWorldSize = e)
  { ConsoleRange = (0f, 1000000f), Get = s => s.WorldSize, Set = (s, v) => s.WorldSize = v, ConsoleGroup = "g", ConsoleName = "worldsize", ConsoleLabel = "World size" };
  public static readonly SettingDef<float> EdgeSize = new("Edge Size", "How far the world's edge reaches past World Size, in metres (vanilla 500). On a new world the land drops away over it.", SettingScope.World, 500f, e => ConfigEdgeSize = e)
  { ConsoleRange = (0f, 1000000f), Get = s => s.EdgeSize, Set = (s, v) => s.EdgeSize = v, ConsoleGroup = "g", ConsoleName = "edgesize", ConsoleLabel = "Edge size" };
  public static readonly SettingDef<float> SeaLevel = new("Sea Level Adjustment", "Modify sea level, which changes the land:sea ratio", SettingScope.World, 0.5f, e => ConfigSeaLevelAdjustment = e)
  { Range = R(0f, 1f), Get = s => s.SeaLevel, Set = (s, v) => s.SeaLevel = v, ConsoleGroup = "g", ConsoleName = "sl", ConsoleLabel = "Sea level adjustment" };
  public static readonly SettingDef<bool> AshlandsGap = new("Ashlands Gap", "Whether to add the Ashlands ocean gap (usually custom maps don't need this)", SettingScope.World, false, e => ConfigAshlandsGapEnabled = e)
  { Get = s => s.AshlandsGapEnabled, Set = (s, v) => s.AshlandsGapEnabled = v, ConsoleGroup = "g", ConsoleName = "ag", ConsoleLabel = "Ashlands Gap" };
  public static readonly SettingDef<bool> DeepNorthGap = new("Deep North Gap", "Whether to add the Deep North ocean gap (usually custom maps don't need this)", SettingScope.World, false, e => ConfigDeepNorthGapEnabled = e)
  { Get = s => s.DeepNorthGapEnabled, Set = (s, v) => s.DeepNorthGapEnabled = v, ConsoleGroup = "g", ConsoleName = "ng", ConsoleLabel = "Deep North Gap" };
  public static readonly SettingDef<bool> Rivers = new("Rivers", "Whether rivers should be enabled or not", SettingScope.World, true, e => ConfigRiversEnabled = e)
  { Get = s => s.RiversEnabled, Set = (s, v) => s.RiversEnabled = v, ConsoleGroup = "g", ConsoleName = "r", ConsoleLabel = "Rivers" };
  public static readonly SettingDef<bool> MapEdgeDropoff = new("Map Edge Drop-off", "Whether the map should drop off at the edges or not (consequences unknown!)", SettingScope.World, true, e => ConfigMapEdgeDropoff = e)
  { Get = s => s.MapEdgeDropoff, Set = (s, v) => s.MapEdgeDropoff = v, ConsoleGroup = "g", ConsoleName = "me", ConsoleLabel = "Map edge drop off" };
  public static readonly SettingDef<bool> MountainsAllowedAtCenter = new("Mountains Allowed At Center", "Whether the map should allow mountains to occur at the map center (if you have default spawn then you should keep this unchecked)", SettingScope.World, false, e => ConfigMountainsAllowedAtCenter = e)
  { Get = s => s.MountainsAllowedAtCenter, Set = (s, v) => s.MountainsAllowedAtCenter = v, ConsoleGroup = "g", ConsoleName = "mc", ConsoleLabel = "Allow mountains in center" };
  public static readonly SettingDef<float> MountainNoise = new("Mountain Noise", "Procedural noise scale added to Mountain biomes even with Heightmap Override All enabled (0 = perfectly flat to heightmap, 1 = Valheim's natural alpine fractal ridges, couloirs and jaggedness). Lowlands, towns and shores remain 100% faithful to the heightmap.", SettingScope.World, 1f, e => ConfigMountainNoise = e)
  { Range = R(0f, 5f), Get = s => s.MountainNoise, Set = (s, v) => s.MountainNoise = v, ConsoleGroup = "g", ConsoleName = "mn", ConsoleLabel = "Mountain Noise" };
  public static readonly SettingDef<float> MistlandsNoise = new("Mistlands Noise", "Procedural crag and stepped terrace noise scale added to Mistlands biomes with Heightmap Override All enabled (0 = flat to heightmap, 1 = Valheim's natural stepped crags).", SettingScope.World, 1f, e => ConfigMistlandsNoise = e)
  { Range = R(0f, 5f), Get = s => s.MistlandsNoise, Set = (s, v) => s.MistlandsNoise = v, ConsoleGroup = "g", ConsoleName = "msn", ConsoleLabel = "Mistlands Noise" };
  public static readonly SettingDef<bool> AshlandsWater = new("Ashlands Water", "Whether the Ashlands water color follows the world's hot sea rather than vanilla's hardcoded south circle", SettingScope.World, true, e => ConfigAshlandsWater = e)
  { Get = s => s.AshlandsWater, Set = (s, v) => s.AshlandsWater = v, ConsoleGroup = "g", ConsoleName = "aw", ConsoleLabel = "Ashlands Water" };
  public static readonly SettingDef<bool> DeepNorthWater = new("Deep North Water", "Whether Deep North calm sea follows the world's custom Deep North biome or cold map rather than vanilla's hardcoded north circle", SettingScope.World, true, e => ConfigDeepNorthWater = e)
  { Get = s => s.DeepNorthWater, Set = (s, v) => s.DeepNorthWater = v, ConsoleGroup = "g", ConsoleName = "dnw", ConsoleLabel = "Deep North Water" };

  // ---- 02 Heightmap ---------------------------------------------------------------------------------------------------
  public static readonly SettingDef<string> HeightmapFile = S("Heightmap File", "Path to a heightmap: a square image, 16-bit grey for smooth slopes, white highest (see Heightmap Amount). A heightmap-fine.png beside it (8-bit grey, the same size) adds finer steps. Not used when Directory is set: its heightmap.png is used.", SettingScope.World, "", e => ConfigHeightFile = e);
  // The most a heightmap can be multiplied by: 81 gives -30 m to 16,170 m with Sea Level Adjustment 0.5 (200 m per unit, the sea at 30 m).
  // A world whose heightmap is read at an amount above 5, the most before 0.10.3, also gets the fixes of HighTerrain (by default: see High Terrain).
  internal const float MaxHeightmapAmount = 81f;
  public static readonly SettingDef<float> HeightmapAmount = new("Heightmap Amount", "Multiplier of the heightmap's values. With Sea Level Adjustment 0.5, Heightmap Amount 1 (the default) gives heights of -30 m to 170 m (the sea is at 30 m) and clips vanilla's highest mountains; 2 gives -30 m to 370 m and keeps them all; 81, the most, gives -30 m to 16,170 m. A world whose heightmap is read at an amount above 5, the most older versions allowed, is also given Better Continents' fixes for the height rules the game assumes (what counts as inside a dungeon, where the ground and the grass are looked for, how high plants, creatures and locations may be, which heights the creatures can walk). A world export records the amount its heightmap was made for. At 81 one step of a 16-bit heightmap is 25 cm high: a heightmap-fine.png beside it makes the steps finer.", SettingScope.World, 1f, e => ConfigHeightmapAmount = e)
  { Range = R(0f, MaxHeightmapAmount), Get = s => s.HeightmapAmount, Set = (s, v) => s.HeightmapAmount = v, ConsoleGroup = "h", ConsoleName = "am", ConsoleLabel = "Heightmap Amount" };
  public static readonly SettingDef<float> HeightmapBlend = new("Heightmap Blend", "How strongly to blend the heightmap file into the final result", SettingScope.World, 1f, e => ConfigHeightmapBlend = e)
  { Range = R(0f, 1f), Get = s => s.HeightmapBlend, Set = (s, v) => s.HeightmapBlend = v, ConsoleGroup = "h", ConsoleName = "bl", ConsoleLabel = "Heightmap Blend" };
  public static readonly SettingDef<float> HeightmapAdd = new("Heightmap Add", "How strongly to add the heightmap file to the final result (usually you want to blend it instead)", SettingScope.World, 0f, e => ConfigHeightmapAdd = e)
  { Range = R(-1f, 1f), Get = s => s.HeightmapAdd, Set = (s, v) => s.HeightmapAdd = v, ConsoleGroup = "h", ConsoleName = "ad", ConsoleLabel = "Heightmap Add" };
  public static readonly SettingDef<float> HeightmapMask = new("Heightmap Mask", "How strongly to apply the heightmap as a mask on normal height generation (i.e. it limits maximum height to the height of the mask)", SettingScope.World, 0f, e => ConfigHeightmapMask = e)
  { Range = R(0f, 1f), Get = s => s.HeightmapMask, Set = (s, v) => s.HeightmapMask = v, ConsoleGroup = "h", ConsoleName = "ma", ConsoleLabel = "Heightmap Mask" };
  public static readonly SettingDef<bool> HeightmapOverrideAll = new("Heightmap Override All", "All other aspects of the height calculation will be disabled, so the world will perfectly conform to your heightmap. With it off, the game's own biome heights are made over the heightmap's, and the Mountain biome doubles what is over 80 m: a peak of 1,000 m in the heightmap is about 1,900 m high", SettingScope.World, true, e => ConfigHeightmapOverrideAll = e)
  { Get = s => s.HeightmapOverrideAll, Set = (s, v) => s.HeightmapOverrideAll = v, ConsoleGroup = "h", ConsoleName = "ov", ConsoleLabel = "Heightmap Override All" };
  public static readonly SettingDef<bool> HeightmapAlpha = new("Heightmap Alpha", "Enables alpha channel for the heightmap file to blend vanilla generation with the heightmap. A new world reads the heightmap at full precision and blends it by its alpha: where a pixel is transparent, the game's own terrain shows. A world made by an older Better Continents keeps reading the heightmap at 8 bits, without the blend.", SettingScope.World, false, e => ConfigHeightmapAlpha = e)
  { Get = s => s.HeightMapAlpha, Set = (s, v) => s.HeightMapAlpha = v, ConsoleGroup = "h", ConsoleName = "alpha", ConsoleLabel = "Heightmap Alpha", OnLiveChange = LiveChange.HeightmapDecode };
  public static readonly SettingDef<string> RoughmapFile = S("Roughmap File", "Path to a roughmap: a square grey image of where the biomes' own rough ground shows through the heightmap (white) and where the heightmap stays smooth (black). Only used with Heightmap Override All off. Not used when Directory is set: its roughmap.png is used.", SettingScope.World, "", e => ConfigRoughFile = e);
  public static readonly SettingDef<float> RoughmapBlend = new("Roughmap Blend", "How strongly to apply the roughmap file", SettingScope.World, 1f, e => ConfigRoughmapBlend = e)
  { Range = R(0f, 1f), Get = s => s.RoughmapBlend, Set = (s, v) => s.RoughmapBlend = v, ConsoleGroup = "r", ConsoleName = "bl", ConsoleLabel = "Roughmap Blend" };
  // Last in its section: a setting added in the middle would move the order of every one after it in the file.
  public static readonly SettingDef<HighTerrainMode> HighTerrain = new("High Terrain", "Whether Better Continents adjusts the game's own rules for high ground. Those rules assume land under about 400 m: what counts as inside a dungeon (anything above 3,000 m), where the ground is looked for from, how high grass, plants, creatures and locations may stand, which ground creatures in dungeons can walk, the Valkyrie's flight height, random events, and the Deep North weather test. Auto (the default): a world whose heightmap is read at a Heightmap Amount above 5 gets the adjustments, and every other world keeps the game's own rules. On: every Better Continents world gets them, whatever its heights. Off: none does, whatever Heightmap Amount is. Off costs a world with high ground: no grass above 500 m, no plants, creatures or locations above about 1,000 m, no terrain, weather or building above 3,000 m (the game takes it for the inside of a dungeon), and no ground found above 6,000 m. A new world takes this setting when it is made (From Config, bc_import, or a Directory's export.cfg) and keeps it; 'bc h ht' changes it in a world that is running (Debug Mode)", SettingScope.World, HighTerrainMode.Auto, e => ConfigHighTerrain = e)
  { Get = s => s.HighTerrainMode, Set = (s, v) => s.HighTerrainMode = HighTerrainModes.Known(v), ConsoleGroup = "h", ConsoleName = "ht", ConsoleLabel = "High Terrain", OnLiveChange = LiveChange.Rules };

  // ---- 03 Biomemap ----------------------------------------------------------------------------------------------------
  public static readonly SettingDef<string> BiomemapFile = S("Biomemap File", "Path to a biome map: a square image with a colour per biome, named by the legend beside it (biomemap.txt, 'Biome: colour' lines, written with the default colours when missing). Not used when Directory is set: its biomemap.png is used.", SettingScope.World, "", e => ConfigBiomeFile = e);
  public static readonly SettingDef<int> BiomePrecision = new("Biome precision", "How closely the ground follows the biome borders inside each 64 m terrain zone (ground textures, grass, vegetation and spawn points). 0 = vanilla: a zone takes its biomes from its 4 corners, so the borders follow the 64 m zone grid. 1 to 5 split every zone into (N + 1) x (N + 1) cells, with a corner every 32, 21, 16, 13 or 11 m; a new world goes on up to 31 (a corner every 2 m), and an older one stops at 5. Works with or without a biomemap, and terrain heights do not change", SettingScope.World, 0, e => ConfigBiomePrecision = e)
  { Range = R(0, 31), Get = s => s.BiomePrecision, Set = (s, v) => s.BiomePrecision = v, ConsoleGroup = "b", ConsoleName = "p", ConsoleLabel = "Biome precision", OnLiveChange = LiveChange.Precision };
  public static readonly SettingDef<string> TerrainmapFile = S("Terrainmap file", "Path to a terrain map: a square image of the ground colour, named by its legend (terrainmap.txt, 'Ground: colour' lines). Not used when Directory is set: its terrainmap.png is used.", SettingScope.World, "", e => ConfigTerrainFile = e);

  // ---- 04 Forest ------------------------------------------------------------------------------------------------------
  // The setter runs the value through FeatureScaleCurve (BetterContinentsSettings), on which 0.5 is the game's own scale.
  // The range stays 0 to 10, as since 0.7.20, so a value somebody chose keeps its meaning.
  public static readonly SettingDef<float> ForestScale = new("Forest Scale", "Size of the game's own forest and clearing patches (a forestmap is not scaled). 0.5 (the default) is the game's own size, 0 about a third of it, 1 about five times larger. Keep it within 0 to 1: near 1.15 the game's own forest is the same everywhere, and above that the patches shrink again.", SettingScope.World, 0.5f, e => ConfigForestScale = e)
  { Range = R(0f, 10f), Get = s => s.ForestScaleFactor, Set = (s, v) => s.ForestScaleFactor = v, ConsoleGroup = "fo", ConsoleName = "sc", ConsoleLabel = "Forest Scale" };
  public static readonly SettingDef<float> ForestAmount = new("Forest Amount", "Adjusts how much forest there is, relative to clearings", SettingScope.World, 0.5f, e => ConfigForestAmount = e)
  { Range = R(0f, 1f), Get = s => s.ForestAmount, Set = (s, v) => s.ForestAmount = v, ConsoleGroup = "fo", ConsoleName = "am", ConsoleLabel = "Forest Amount" };
  public static readonly SettingDef<bool> ForestFactorOverrideAllTrees = new("Forest Factor Overrides All Trees", "Trees in all biomes will be affected by forest factor (both procedural and from forestmap)", SettingScope.World, false, e => ConfigForestFactorOverrideAllTrees = e)
  { Get = s => s.ForestFactorOverrideAllTrees, Set = (s, v) => s.ForestFactorOverrideAllTrees = v, ConsoleGroup = "fo", ConsoleName = "ffo", ConsoleLabel = "Forest Factor Override All" };
  public static readonly SettingDef<string> ForestmapFile = S("Forestmap File", "Path to a forest map: a square grey image, white for more forest, combined with the game's own forest by Forestmap Multiply and Forestmap Add. Not used when Directory is set: its forestmap.png is used.", SettingScope.World, "", e => ConfigForestFile = e);
  public static readonly SettingDef<float> ForestmapMultiply = new("Forestmap Multiply", "How strongly to scale the vanilla forest factor by the forestmap", SettingScope.World, 1f, e => ConfigForestmapMultiply = e)
  { Range = R(0f, 1f), Get = s => s.ForestmapMultiply, Set = (s, v) => s.ForestmapMultiply = v, ConsoleGroup = "fo", ConsoleName = "mu", ConsoleLabel = "Forestmap Multiply" };
  public static readonly SettingDef<float> ForestmapAdd = new("Forestmap Add", "How strongly to add the forestmap directly to the vanilla forest factor", SettingScope.World, 1f, e => ConfigForestmapAdd = e)
  { Range = R(0f, 1f), Get = s => s.ForestmapAdd, Set = (s, v) => s.ForestmapAdd = v, ConsoleGroup = "fo", ConsoleName = "add", ConsoleLabel = "Forestmap Add" };

  // ---- 05 StartPosition -----------------------------------------------------------------------------------------------
  public static readonly SettingDef<bool> OverrideStartPosition = new("Override Start Position", "Whether to override the start position using the values provided (warning: will disable all validation of the position)", SettingScope.World, false, e => ConfigOverrideStartPosition = e)
  { Get = s => s.OverrideStartPosition, Set = (s, v) => s.OverrideStartPosition = v, ConsoleGroup = "st", ConsoleName = "os", ConsoleLabel = "Override Start Position" };
  public static readonly SettingDef<float> StartPositionX = new("Start Position X", "Start position override X value, in metres from the world's centre (vanilla's world reaches 10500 either way)", SettingScope.World, 0f, e => ConfigStartPositionX = e)
  { Range = R(-1000000f, 1000000f), Get = s => s.StartPositionX, Set = (s, v) => s.StartPositionX = v, ConsoleGroup = "st", ConsoleName = "x", ConsoleLabel = "Start Position X" };
  public static readonly SettingDef<float> StartPositionY = new("Start Position Y", "Start position override Y value, in metres from the world's centre (vanilla's world reaches 10500 either way)", SettingScope.World, 0f, e => ConfigStartPositionY = e)
  { Range = R(-1000000f, 1000000f), Get = s => s.StartPositionY, Set = (s, v) => s.StartPositionY = v, ConsoleGroup = "st", ConsoleName = "y", ConsoleLabel = "Start Position Y" };

  // ---- 06 Maps --------------------------------------------------------------------------------------------------------
  public static readonly SettingDef<string> LocationmapFile = S("Locationmap File", "Path to a location map: a square image, black with one dot of colour per location, named by its legend (locationmap.txt, 'Location: colour' lines). Not used when Directory is set: its locationmap.png is used.", SettingScope.World, "", e => ConfigLocationFile = e);
  public static readonly SettingDef<string> SpawnmapFile = S("Spawnmap File", "Path to a spawn map: a square image of which creatures may spawn where, named by its legend (spawnmap.txt, 'r,g,b,a: +Creature, -Creature' lines; white stops every spawner). Not used when Directory is set: its spawnmap.png is used.", SettingScope.World, "", e => ConfigSpawnFile = e);
  public static readonly SettingDef<string> VegetationmapFile = S("Vegetationmap File", "Path to a vegetation map: a square image of which plants may grow where, named by its legend (vegetationmap.txt, 'r,g,b,a: +Plant, -Plant' lines). Not used when Directory is set: its vegetationmap.png is used.", SettingScope.World, "", e => ConfigVegetationFile = e);
  public static readonly SettingDef<string> PaintmapFile = S("Paintmap File", "Path to a paint map: a square image of the ground paint (the terrain mask colour), each colour as it is or as paintmap.txt maps it ('mask colour: image colour' lines). Not used when Directory is set: its paintmap.png is used.", SettingScope.World, "", e => ConfigPaintFile = e);
  public static readonly SettingDef<string> LavamapFile = S("Lavamap File", "Path to a lava map: a square grey image of where the Ashlands ground is lava (white). Not used when Directory is set: its lavamap.png is used.", SettingScope.World, "", e => ConfigLavaFile = e);
  public static readonly SettingDef<string> MossmapFile = S("Mossmap File", "Path to a moss map: a square grey image of the Mistlands ground cover. Not used when Directory is set: its mossmap.png is used.", SettingScope.World, "", e => ConfigMossFile = e);
  public static readonly SettingDef<string> HeatmapFile = S("Heatmap File", "Path to a heat map: a square grey image of the Ashlands heat, which decides where the Ashlands' weather and lava and ship damage are (anything above black). Not used when Directory is set: its heatmap.png is used.", SettingScope.World, "", e => ConfigHeatFile = e);
  public static readonly SettingDef<float> HeatmapScale = new("Heatmap Scale", "Multiplies the heat map (white = this value). Most heat effects cap at 1; 10 covers the game's whole Ashlands ocean gradient", SettingScope.World, 10f, e => ConfigHeatScale = e)
  { Range = R(0f, 100f), Get = s => s.HeatMapScale, Set = (s, v) => s.HeatMapScale = v, ConsoleGroup = "heat", ConsoleName = "sc", ConsoleLabel = "Heatmap Scale" };
  public static readonly SettingDef<string> LocationExclusionFile = S("Location Exclusion Mask", "Path to a location exclusion mask image (no_spawns_mask.png): white (or non-black) pixels prevent default random locations (crypts, dungeons, camps) from spawning in those areas. Keeps towns, roads, docks, and monuments clean while preserving natural location distribution elsewhere in the world. Not used when Directory is set: its no_spawns_mask.png is used.", SettingScope.World, "", e => ConfigLocationExclusionFile = e);
  public static readonly SettingDef<string> ColdmapFile = S("Coldmap File", "Path to a cold map: a square grey image of Deep North cold, which decides where Deep North weather, freezing, and calm sea are (anything above black). Not used when Directory is set: its coldmap.png is used.", SettingScope.World, "", e => ConfigColdFile = e);
  public static readonly SettingDef<float> ColdmapScale = new("Coldmap Scale", "Multiplies the cold map (white = this value). Most cold effects cap at 1; 10 covers the full cold gradient", SettingScope.World, 10f, e => ConfigColdScale = e)
  { Range = R(0f, 100f), Get = s => s.ColdMapScale, Set = (s, v) => s.ColdMapScale = v, ConsoleGroup = "cold", ConsoleName = "sc", ConsoleLabel = "Coldmap Scale" };

  // ---- 07 Misc --------------------------------------------------------------------------------------------------------
  public static readonly SettingDef<int> NexusId = new("NexusID", "", SettingScope.Local, 446, e => NexusID = e) { Hidden = true };
  public static readonly SettingDef<string> SelectedPreset = new("SelectedPreset", "", SettingScope.Local, "Disabled", e => ConfigSelectedPreset = e) { Hidden = true };
  /// <summary>Which of <see cref="SettingsSchema.Migrate"/>'s one-time changes this file has had; 0 = none (a file written
  /// before the unifying refactor, or a new one).</summary>
  public static readonly SettingDef<int> ConfigVersion = new("Config Version", "", SettingScope.Local, 0, e => ConfigFileVersion = e) { Hidden = true };
  public static readonly SettingDef<TransferRatePreset> SettingsTransferRate = S("Settings Transfer Rate", "How fast this machine (the host, or a dedicated server) may push a joining player's Better Continents settings and images over their Steam connection. Valheim pins every connection to about 150 KB/s, so a large world can take over a minute to join; Vanilla leaves that rate untouched; KB256, KB384, KB512, KB768, MB1, MB1_5 and MB3 set that one connection to that fixed rate for the transfer only, then restore Valheim's own; Unlimited sets 100 MB/s (the transfer itself moves about 4 MB/s at most). Steam sends at exactly the rate set, with no congestion control, so pick one the server's upload can carry. The server's value is used; a client's own value has no effect. No effect on PlayFab (crossplay) connections, whose send rate cannot be changed.", SettingScope.Live, TransferRatePreset.KB512, e => ConfigSettingsTransferRate = e);
  public static readonly SettingDef<bool> UpgradeWorldRadius = S("Upgrade World Radius", "Whether the Upgrade World mod, when it is installed, is told this world's size: its \"World radius\" setting (default 10500 m, the game's own world) is raised to cover this world's World Size + Edge Size, rounded up to a whole zone, so that its commands (zones_reset, zones_generate, locations_add, biomes_count, world_reset, upgrade) reach the outer ring of a world past 10,500 m. It is never lowered. Off (the default): Upgrade World's setting is left as it is, and the log says once, on a world it does not cover, that this setting exists. The value is written to upgrade_world.cfg by Upgrade World. Applies when a world loads", SettingScope.Live, false, e => ConfigUpgradeWorldRadius = e);

  public static readonly SettingDef<CompactMapsMode> CompactMaps = new("Compact Maps", "Whether a new world keeps its maps compressed in memory, in tiles of 128 x 128 pixels that are decoded when the world first reads them (Map Memory), and saves and sends them compressed: a far smaller world file, and far less memory, for a world of large maps. Every map reads exactly as it would without. Auto (the default): a new world is compact when any of its maps is more than 8192 pixels across (as pictures such maps take gigabytes of memory, and hundreds of megabytes in the world file and in what every joining player is sent) or when its heightmap has fine heights (a heightmap-fine.png beside it), and keeps its maps as pictures otherwise. On: every new world is compact. Off: no new world is compact, not even one of 16384 pixel maps, and a heightmap-fine.png is not read. Read only when a world is made (From Config, bc_import, or a Directory's export.cfg) with the newest settings version; a world keeps it for good. Better Continents 0.9 cannot read a compact world, and would generate its terrain as vanilla. An older config's true and false read as On and Auto", SettingScope.World, CompactMapsMode.Auto, e => ConfigCompactMaps = e)
  { Set = (s, v) => s.SetCompactMaps(v) };
  public static readonly SettingDef<int> MapMemory = new("Map Memory", "For a world made with Compact Maps: how many megabytes this machine lets the decoded tiles of its maps take. Past this, the tiles read least recently are dropped, and decoded again when read again. 512 holds every tile of a world's maps up to about 8192 pixels across, so each is decoded once; the tiles of a world of 16384 pixel maps are more than that (a heightmap's are 537 MB decoded), and what players read across the whole world is decoded again when it was dropped; a server short of memory can use less (each player's surroundings take about a megabyte). No effect on any other world, which holds its maps decoded. Applies at once", SettingScope.Live, 512, e => ConfigMapMemory = e)
  { Range = R(64, 65536) };
  public static readonly SettingDef<int> MaxMapSize = new("Max Map Size", "The largest map, in pixels across, that this machine reads from a picture file: 4096, 8192 or 16384. A bigger picture is refused before it is read, with a line in the log, and the world is made without that map. A world's own maps, saved with it, are never refused. Making a world from five 16384 pixel maps takes about 1.8 GB of memory (such a world is saved compact), so a machine short of memory can stop at 8192 or 4096. Applies the next time a map is read", SettingScope.Live, ImageMapBase.LargestMapSize, e => ConfigMaxMapSize = e)
  { Range = new AcceptableValueList<int>(4096, 8192, 16384) };
  public static readonly SettingDef<WideSectorsMode> WideSectors = new("Wide Sectors", "Whether a world that reaches past the game's own sectors (its World Size + Edge Size is past 16,350 m) gets a sector and save chunks of its own for every zone out to 65.5 km, where the game gives everything beyond 16.35 km one shared sector (every player who comes near any of it is sent all of it, and it is saved as one chunk). Auto (the default): a new world past 16,350 m is made with wide sectors, and an existing world keeps the sectors it has. On: as Auto, and an existing world past 16,350 m that still has the game's sectors is converted when it loads. The conversion goes one way: the game saves a copy of the old save first, and a Better Continents without wide sectors (or the game alone) must not save the world afterwards, or it writes objects twice. Off: a new world gets the game's sectors whatever its size (objects past 16.35 km then share one sector, past 22.1 km some of them collide with the game's portal file, and past 32.7 km the game saves each zone's spawner at 20 km); a world already made or saved with wide sectors stays wide. Read by the machine that runs the world (single player, the host or a dedicated server), when a world is made and when it loads; a joining player's game follows the world's own settings. A world of 16,350 m or less is never touched. Where Expand World Size's own save grid is wider than the game's (Expand World Size 1.44 and later, for a world past 16,384 m), that grid files the world's objects and Wide Sectors stays out of its way: a new world is not made wide, and a save made with wide sectors is not loaded while that grid is in use", SettingScope.Live, WideSectorsMode.Auto, e => ConfigWideSectors = e);

  // ---- 08 AltBiomes (read into AltBiomeSettings by AltBiomeSettings.FromConfig) --------------------------------------
  public static readonly SettingDef<string> AltBiomemapFile = S("Altbiomemap File", "Path to an alt-biome map (altbiomemap.png). It plants Valheim 1.0 alt biomes with colours, the way the biome map plants biomes; the legend beside it (altbiomemap.txt, written with a default colour per alt biome when missing) says which colour plants what. Black and transparent pixels are left to the game.", SettingScope.World, "", e => ConfigAltBiomeFile = e);
  public static readonly SettingDef<string> AltBiomeMode = new("Mode", "Random = the game's random alt-biome placement on unplanted land (tuned by the values below) plus every planted region; PlantedOnly = only planted regions; Off = no alt biomes at all, planted ones included", SettingScope.World, "Random", e => ConfigAltBiomeMode = e)
  { Range = new AcceptableValueList<string>("Random", "PlantedOnly", "Off") };
  public static readonly SettingDef<string> AltBiomeGrid = new("Grid", "WorldEdge = alt biomes and biome-based location candidates stop at the edge of the world (World Size + Edge Size) when it is smaller than vanilla's 10500 m; Vanilla = always sample the vanilla 10500 m disc. No effect on a world laid out to its World Size (made since 0.10 without Expand World Size), whose grid covers the world.", SettingScope.World, "WorldEdge", e => ConfigAltBiomeGrid = e)
  { Range = new AcceptableValueList<string>("WorldEdge", "Vanilla") };
  public static readonly SettingDef<string> AltBiomeSeed = S("Fixed Seed", "Seed for the game's random alt-biome placement. Empty = the world seed (vanilla). A number, or any text, gives the same random alt-biome layout for this map whatever the world seed is", SettingScope.World, "", e => ConfigAltBiomeSeed = e);
  public static readonly SettingDef<float> AltBiomeChance = new("Chance Multiplier", "Multiplies every alt biome's random placement chance (vanilla 0.2, Dark Meadows 0.5)", SettingScope.World, 1f, e => ConfigAltBiomeChanceMultiplier = e) { Range = R(0f, 10f) };
  public static readonly SettingDef<float> AltBiomeAmount = new("Amount Multiplier", "Multiplies every alt biome's minimum and maximum number of regions", SettingScope.World, 1f, e => ConfigAltBiomeAmountMultiplier = e) { Range = R(0f, 10f) };
  public static readonly SettingDef<float> AltBiomeEdgeScale = new("Region Size Scale", "Multiplies every alt biome's region size window (edge length). Vanilla only gives alt biomes to regions roughly 0.1-2.4 km across; hand-drawn maps with big regions usually need 2-10", SettingScope.World, 1f, e => ConfigAltBiomeEdgeScale = e) { Range = R(0.1f, 50f) };
  public static readonly SettingDef<float> AltBiomeDistanceScale = new("Distance Scale", "Multiplies every alt biome's minimum distance from the world centre (vanilla 500-2000 m) and its world bounds", SettingScope.World, 1f, e => ConfigAltBiomeDistanceScale = e) { Range = R(0f, 10f) };
  public static readonly SettingDef<float> AltBiomeMinThickness = new("Min Sector Thickness", "Regions thinner than this (area / edge length, in 12 m cells) never get a random alt biome. 0 = vanilla. 2 filters the slivers an anti-aliased biome map leaves along its borders", SettingScope.World, 0f, e => ConfigAltBiomeMinThickness = e) { Range = R(0f, 20f) };
  public static readonly SettingDef<bool> AltBiomeMeanHeight = S("Mean Sector Height", "Measure a region's average height as the mean over the whole region instead of vanilla's (lowest + highest) / 2 of its border. Helps maps whose biome paint runs out into the sea: the border is then under water and vanilla's measure sinks below the 30 m every alt biome requires", SettingScope.World, false, e => ConfigAltBiomeMeanHeight = e);
  public static readonly SettingDef<bool> AltBiomeFixNeighbourCheck = S("Fix Neighbour Check", "Use a corrected version of vanilla's require/not-neighbour test (broken in vanilla; no vanilla alt biome uses it, modded ones may)", SettingScope.World, false, e => ConfigAltBiomeFixNeighbourCheck = e);
  public static readonly SettingDef<string> AltBiomeOverrides = S("Overrides", "Per alt biome overrides of the game's random placement: 'Name: key=value, key=value; Other Name: key=value'. A name may contain * wildcards ('*Mistlands'); '*' alone applies to all. An exact name wins over a wildcard pattern, and a pattern over '*', field by field. Keys: enabled, chance, min, max, mindist, minedge, maxedge, minheight, maxheight, ignorebounds. 'Fortress Mountain: enabled=false' keeps the game from placing Fortress Mountain at random; planted Fortress Mountain still works", SettingScope.World, "", e => ConfigAltBiomeOverrides = e);

  // ---- 09 Export (LiveConfig) -----------------------------------------------------------------------------------------
  public static readonly SettingDef<bool> ExportHud = S("Hud", "Shows the world export HUD in game: a status box (Hud Hotkey) and a window (Window Hotkey) with an Export tab (the maps, their options, Start and Cancel), an Import tab (your exports, made into New World presets) and a Baking tab (bake what players built into the world, undo, unbake). Applies at once. On a client connected to a server that runs Better Continents 0.9.0 or later, the server's value is used instead", SettingScope.Live, false, e => ConfigExportHud = e);
  public static readonly SettingDef<bool> ExportAllowed = S("Allow Export", "Whether players connected to this server may export the world (bc_export, and Start in the export HUD). The machine that runs the world always may: single player, the host, and a dedicated server's own console (where an admin's 'bc_export server' runs). Applies at once, also to connected players. On a client, the server's value is used instead of this one", SettingScope.Live, true, e => ConfigExportAllowed = e);
  public static readonly SettingDef<KeyCode> ExportHudKey = S("Hud Hotkey", "Shows or hides the export HUD's status box (with no Shift, Ctrl or Alt held). None = no key", SettingScope.Live, KeyCode.F9, e => ConfigExportHudKey = e);
  public static readonly SettingDef<KeyCode> ExportWindowKey = S("Window Hotkey", "Opens or closes the export, import and baking window, which frees the mouse while it is open (with no Shift, Ctrl or Alt held). None = no key", SettingScope.Live, KeyCode.F7, e => ConfigExportWindowKey = e);
  public static readonly SettingDef<int> ExportSize = new("Default Size", "Pixels per side of an export when bc_export is given no size, and the export window's first choice. 2048 and up keep the alt-biome map exact; 16384 is the largest, and every player joining a world built from the maps downloads them", SettingScope.Live, 4096, e => ConfigExportSize = e)
  { Range = R(WorldExport.MinSize, WorldExport.MaxSize) };
  public static readonly SettingDef<float> ExportHeightmapAmount = new("Default Heightmap Amount", "The Heightmap Amount an export encodes its heights for, unless bc_export or the window says otherwise; export.cfg records it, so the import always reads the heights at the amount they were written for. 1 is Better Continents' default everywhere: with Sea Level 0.5 it spans -30 m to 170 m and clips higher ground (the export says how many pixels); 2 spans -30 m to 370 m and keeps every vanilla mountain; the largest, 81, spans -30 m to 16,170 m in steps of a quarter of a metre", SettingScope.Live, 1f, e => ConfigExportHeightmapAmount = e)
  { Range = R(0.01f, MaxHeightmapAmount) };
  public static readonly SettingDef<float> ExportSeaLevel = new("Default Sea Level", "The Sea Level Adjustment an export encodes its heights for, unless bc_export or the window says otherwise", SettingScope.Live, 0.5f, e => ConfigExportSeaLevel = e)
  { Range = R(0f, 1f) };
  public static readonly SettingDef<int> ExportLargestSize = new("Largest Size", "The largest export, in pixels a side, that is made: the export window offers sizes up to it, bc_export refuses bigger ones, and a larger Default Size is used as this. 4096, 8192 or 16384. A 16384 px export takes a dedicated server about three minutes, and every player joining a world built from it downloads its maps", SettingScope.Live, WorldExport.MaxSize, e => ConfigExportLargestSize = e)
  { Range = new AcceptableValueList<int>(4096, 8192, 16384) };

  // ---- 10 BakedPlacements (every setting here is read while the game runs; the client's drawing of a world's baked layer, 9.4, 11.2) ------------
  public static readonly SettingDef<int> BakedDrawDistance = new("Draw Distance", "How many zones (64 m each) around the camera baked buildings are drawn: 4 is a block of 9 x 9 zones, which is what a town's buildings reach. Applies at once", SettingScope.Live, 4, e => BakedSettings.DrawDistance = e)
  { Range = R(1, 8) };
  public static readonly SettingDef<float> BakedDrawScale = new("Draw Scale", "How far baked pieces are drawn, as a multiple of where the game culls the same piece (which follows your level of detail setting: about 140 m for a stone wall on High). 1 is the game's own; more shows more of a town from afar, at the cost of frame rate. Applies at once", SettingScope.Live, 1.5f, e => BakedSettings.DrawScale = e)
  { Range = R(0.5f, 4f) };
  public static readonly SettingDef<float> BakedDetailScale = new("Detail Scale", "How far baked pieces keep their full detail, as a multiple of where the game switches the same piece to its simpler model (about 30 m for a stone wall on High). Applies at once", SettingScope.Live, 1f, e => BakedSettings.DetailScale = e)
  { Range = R(0.5f, 4f) };
  public static readonly SettingDef<BakedShadows> BakedShadowMode = new("Shadows", "Which baked pieces cast shadows. Near: the pieces in full detail cast them and the simpler models farther out do not. All: both cast, as the game's own pieces do. Off: none cast. Every baked piece receives shadows. Applies at once", SettingScope.Live, BakedShadows.All, e => BakedSettings.Shadows = e);
  public static readonly SettingDef<float> BakedLightDistance = new("Light Distance", "How far from you (metres) a baked world's wall torches, braziers, fire pits and candles can burn: within it the Light Count nearest are each a real lit copy of its piece; every other one, near or far, is drawn unlit like any baked piece. 0 turns them all off (every one is drawn unlit). Applies at once", SettingScope.Live, 90f, e => BakedSettings.LightDistance = e)
  { Range = R(0f, 200f) };
  public static readonly SettingDef<float> BakedSeatDistance = new("Seat Distance", "How far from you (metres) a baked world's chairs, benches, stools and thrones are real, so that you can sit on them: within it each has its seat made, a few per frame; farther out it is only drawn. 0 turns the seats off. Applies at once", SettingScope.Live, 12f, e => BakedSettings.SeatDistance = e)
  { Range = R(0f, 40f) };
  public static readonly SettingDef<int> BakedLightCount = new("Light Count", "How many of a baked world's wall torches, braziers, fire pits and candles burn at once: the nearest to you within Light Distance, each a real lit copy of its piece with its flames, light and sound; every other one is drawn unlit like any baked piece, so none ever vanishes in the distance. Each burning light costs frame rate (a street of them can halve it), and fewer is faster. 0 = none burns. Applies at once", SettingScope.Live, 24, e => BakedSettings.LightCount = e)
  { Range = R(0, 128) };
  public static readonly SettingDef<int> BakedLightShadows = new("Light Shadows", "How many of a baked world's lit copies (see Light Distance) cast shadows: the nearest to you, which keep their lights' shadows as the piece has them (the game's own point light shadow limit still applies to them); every other copy's light casts none. A shadow from a point light costs memory (12 to 48 MB each), and a graphics mod that allows every light shadows would otherwise give every torch near you one. 0 = no copy casts any. Applies at once", SettingScope.Live, 4, e => BakedSettings.LightShadows = e)
  { Range = R(0, 32) };
  public static readonly SettingDef<string> BakedTints = S("Tints", "Override the colours that a baked layer tints its pieces with: name=r,g,b pairs separated by semicolons, by the tint's name in the layer (a town's clay walls may be plaster, brick, sandstone and marble), for example \"plaster=1.65,1.58,1.48; brick=1.25,0.72,0.56\". Each colour multiplies the clay's grey texture (1 keeps it). Empty: the layer's own colours. Applies at once", SettingScope.Live, "", e => BakedSettings.Tints = e);
  public static readonly SettingDef<bool> BakedDiagnostics = S("Diagnostics", "Writes, once for each kind of baked piece, the materials it is drawn with (shader, texture, colour) to the log", SettingScope.Live, false, e => BakedSettings.Diagnostics = e);

  // ---- 11 Water (every setting here is read while the game runs; the client's drawing of the sea, the plan's 8.2) -----------------------------
  public static readonly SettingDef<bool> OwnWater = S("Own Water", "Draws the sea with Better Continents' own water in worlds whose sea is not the game's: waves out to the world's edge, calm only in its own Deep North, and the Ashlands' red where its hot sea is. Off: the game's water, with the red set zone by zone as earlier versions of Better Continents did; boats still float on the world's waves. If this graphics device cannot run Better Continents' water, or another mod has replaced the game's water shader, the game's water is drawn too, and the log says why. A vanilla-size world without maps, and a world that keeps the game's own terrain, always have the game's water. Applies at once", SettingScope.Live, true, e => SeaSettings.OwnWater = e);
  public static readonly SettingDef<bool> SoftFarSea = S("Soft Far Sea", "With Own Water: the far sea past the loaded zones takes the depth of the sea under it, so that it looks like the near water where they meet (no light and dark strips seen from high up). Off: the far sea is drawn as deep sea everywhere, as the game draws it. Applies at once", SettingScope.Live, true, e => SeaSettings.SoftFarSea = e);

  // ---- 12 Lakes (lakes above the sea and a mask of ground kept clear of plants, ported from Tarn) -------------------------------------------------------
  // Lake Depth Scale is the one world setting here: a new world copies it, and the world's own is kept in its lake set. The rest are read while the game runs.
  public static readonly SettingDef<float> LakeDepthScale = new("Lake Depth Scale", "Experimental (lakes come from the Tarn mod). How deep the game's water shader takes a lake to be, as a share of its real depth, for the lakes of a new world: the game's water colour, foam and wave size all follow depth (full colour and full waves at 10 m), so lower is calmer and greener and higher bluer and rougher. It also sizes the waves that boats and swimmers feel in a lake, so every player of a world shares the one value, which is kept with the world's lakes; 'bc_lake depth' changes it in a running world (the lake set is swapped and sent to the players; no zone is regenerated). 0.5 is the value the lakes of Raven Iron's Tarn were tuned with. A new world takes this when it is made (From Config, bc_import, or a Directory's export.cfg) and keeps it", SettingScope.World, LakeSet.DefaultDepthScale, e => LakeSettings.DepthScale = e)
  { Range = R(0f, LakeSet.MaxDepthScale), Get = s => s.EffectiveLakeDepthScale, Set = (s, v) => s.LakeDepthScale = v };
  public static readonly SettingDef<float> LakeBuildRange = new("Lake Build Range", "Experimental (lakes come from the Tarn mod). Lakes within this many metres of you are built (their water and the places you can swim in it), and dropped again 150 m further out. Applies at once", SettingScope.Live, 400f, e => LakeSettings.BuildRange = e)
  { Range = R(150f, 2000f) };
  public static readonly SettingDef<float> LakeBuildBudget = new("Lake Build Budget", "Experimental (lakes come from the Tarn mod). Milliseconds a frame that this machine spends making the water objects of lakes. Applies at once", SettingScope.Live, 2f, e => LakeSettings.BuildBudget = e)
  { Range = R(0.5f, 20f) };
  public static readonly SettingDef<float> LakeSound = new("Lake Sound", "Experimental (lakes come from the Tarn mod). Volume of the water sound near a lake (the game's ocean loop, quieter). 0 = off. Applies at once", SettingScope.Live, 0.35f, e => LakeSettings.Sound = e)
  { Range = R(0f, 1f) };
  public static readonly SettingDef<bool> LakesOnMap = S("Lakes On Map", "Experimental (lakes come from the Tarn mod). Draws a world's lakes on the large map and the minimap. The map is drawn again when the lakes change; a lake taken out stays on the picture until it is. Applies at once", SettingScope.Live, true, e => LakeSettings.OnMap = e);

  // ---- 13 BiomeUpgrade (the upgrade core folded into this mod in 0.11.0, and the pole fixes; every setting is read while the game runs) --------------------
  public static readonly SettingDef<bool> UpgradeVerbose = S("Verbose Log", "Log every state load and save, sync and relabel decision of the biome upgrade core (the hot path itself never logs).", SettingScope.Live, false, e => BiomeUpgrade.Game.UpgradeCore.Verbose = e);
  public static readonly SettingDef<bool> UpgradeBuiltinWastes = S("Built-in Wastes Rule", "Use the upgrade core's own copy of The Wastes' wedge geometry (the two 'wastes' rows of its expand_world_wastes.yaml, in fractions of the world radius) when Expand World Data has a biome named 'wastes' and no mod registered its own rule. On a client the server's setting is used.", SettingScope.Live, true, e => BiomeUpgrade.Game.BuiltinRules.Enabled = e);
  public static readonly SettingDef<bool> UpgradeFitLocations = S("Fit Location Windows To The World Radius", "'biomeupgrade locations': a location of the new biome whose distance window (m_minDistance/m_maxDistance) cannot reach the new biome's cells is scaled by world radius / 10000 while it is placed (what Expand World Size does when Expand World Data is absent). The original values are restored afterwards.", SettingScope.Live, true, e => BiomeUpgrade.Game.LocationFit.Enabled = e);
  public static readonly SettingDef<bool> PoleShaderSwapSwitch = S("Pole Shader Swap (experimental)", "Experimental, off by default. The game's own shaders draw the Deep North's snow line on trees, rocks, pieces and terrain and the sea's calm and red circles at circles that are numbers compiled into them, in real metres, so they stay at the game's poles on a world whose poles are somewhere else: a stretched world without Better Continents (the pole fixes' worlds), and, since 0.11.2, a world that Better Continents lays out to its own World Size (any World Size other than 10000 on a world made since 0.10 without Expand World Size: its rings are World Size / 10000 times the game's, so on a world of 24000 the game's snow circle would cover most of the land). With this on, Better Continents loads patched COPIES of those shaders, made by Better Continents itself from the game's own files on this machine (nothing of the game's is shipped), on a background thread at the first start, with the rings moved to the world's, and points the game's materials at them while such a world is loaded; any problem keeps the game's own shaders and says so in the log once. A ring stays a ring; on a world whose Deep North or Ashlands come from its maps the swap goes by region instead (see 'Pole Shader Regions'), so that the looks are where the maps put them. On a Better Continents world the copy of the water shader is never used (its sea is Better Continents' own). Each player's game makes and uses its own copies; from 0.12.0 whether it does is the server's setting. The copies are kept in BepInEx/cache/BetterContinents/poleshaders and reused on later starts. Nothing is made on a dedicated server or without a graphics device. (The environment variable BC_POLE_SHADER_DIR names a folder of ready-made copies instead: for testing.)", SettingScope.Live, false, e => PoleShaderSwap.Enabled = e);
  public static readonly SettingDef<bool> PoleShaderRegionsSwitch = S("Pole Shader Regions", "Only with 'Pole Shader Swap (experimental)' on, and new in 0.11.2 (experimental with it). On a Better Continents world whose Deep North or Ashlands come from its maps (a biome map, or a cold map or a heat map with a scale above 0), the snow look and the Ashlands' look that the game's shaders draw do not follow a ring at all: each tree, rock and build piece gets the look of the place it stands in, the Deep North's where the world's own Deep North is (the cold map, else the biome map), the Ashlands' where its Ashlands are (the heat map, else the biome map), and neither anywhere else; the ground keeps its biome's own look everywhere (the shaders' ring is taken out of it, so no land far from the Deep North is drawn as bare earth). So snow lies on what stands where you paint the Deep North, on an island as well as on a cap, and nowhere else. It is done with three patched copies of each shader, made once in the background like the swap's own; an object keeps the look of the place where it appeared, the edge is as sharp as the objects are (no fade), and the water is not touched (such a world's sea is Better Continents' own). Off: the swap moves the rings to the world's size, as a ring. Each player's game makes and uses its own copies; from 0.12.0 whether it does is the server's setting.", SettingScope.Live, true, e => PoleFixes.RegionsEnabled = e);
  public static readonly SettingDef<bool> ModCompat130 = S("Mod Compatibility For Valheim 1.0.30", "On by default. Valheim 1.0.30 removed two members that mods built for 1.0.21 call (SoftReference<T>.Name and BinarySearchDictionary<K,V>.SetValue): a mod that does fails with MissingMethodException the first time such a method runs (for example Jotunn 2.30.2 and The Wastes 0.0.1). The small preloader patcher in BepInEx/patchers/BetterContinents.Compat.dll gives the game's assemblies those two members back, in memory only (no game file is written), and only where they are missing, so a game or a mod that no longer needs them is left alone. It is read from this file as text when the game STARTS: change it, then restart. Off: the game's assemblies stay as they are.", SettingScope.Live, true, e => { });
  public static readonly SettingDef<bool> PoleShaderOverride = S("Allow Pole Shader Overrides", "Off by default, and new in 0.12.0. Better Continents decides by itself where the Deep North's snow look and the Ashlands' look are drawn when 'Pole Shader Swap (experimental)' is on: the stretched rings on a world Expand World Size stretches, the layout's rings or the world's own regions on a world it shapes. On: another mod may decide instead, through WorldRegionShader.API (SetRingScale, SetRegionSource); the log names the mod. It changes what is drawn, never the world.", SettingScope.Live, false, e => PoleShaderOverrides.Allowed = e);
  public static readonly SettingDef<bool> LockConfiguration = S("Lock Configuration", "On by default, and new in 0.12.0. The settings that every player on a server must share are the server's (their descriptions end with 'THE SERVER'S'): while a player is connected, the server's values apply and the player's own are kept for later. With this on, only the server's own config file and the players in the server's adminlist.txt can change them; an admin changes one in their own game (Configuration Manager) and it reaches the server and every player at once. Off: any connected player can change them for everyone. Read on the server; a player's own value of this does nothing while connected.", SettingScope.Live, true, e => BcSync.Lock = e);
  public static readonly SettingDef<bool> ClaimPolesEarly = S("Claim Pole Fixes Early", "On by default, and new in 0.12.0. Expand World Size and Expand World Data carry their own copies of Better Continents' pole fixes, and two mods then rewrite the same calls of the game. With this on, the small preloader patcher in BepInEx/patchers/BetterContinents.Compat.dll points the snow paint's and the weather's ring questions (TerrainComp.PaintCleared, EnvMan.UpdateEnvironment, EnvMan.GetBiome) at Better Continents before any plugin is loaded, in memory only (no game file is written), so that they are asked once, by one mod, whatever order the plugins load in; at rest they ask exactly what the game asks. It is read from this file as text when the game STARTS: change it, then restart. Off: the game's own assembly is not touched, and Better Continents claims the same calls with Harmony patches that run first.", SettingScope.Live, true, e => { });
  public static readonly SettingDef<bool> FixPoles = S("Fix Poles On Stretched Worlds", "On a world that Expand World Size stretches (Stretch world other than 1) and that does not use Better Continents, such as New Dawn: the snow paint of the Deep North, the calm sea (felt and drawn), the Ashlands' red sea (drawn) and EnvMan's Ashlands and Deep North weather follow the stretched poles (the ring the biomes use) instead of the game's own circles at real metres. The ground is not touched. Off: every one of them asks the game's circles as Expand World Size leaves them. 0.12.0: Better Continents holds the snow paint's and the weather's ring questions whether this is on or off (other mods carry copies of these fixes, and two mods must not rewrite the same calls). Off therefore means 'as Expand World Size alone would behave': beside an Expand World Size that fixes those two itself (1.47 and later) they still follow the stretched poles; beside an older one they are the game's own. The calm sea and the sea's circles are left to Expand World Size and the game with this off.", SettingScope.Live, true, e => PoleFixes.Enabled = e);

  /// <summary>BetterContinents.cfg, section by section, in order.</summary>
  // ---- the settings the server owns (0.12.0, BcSync) ---------------------------------------------------------------------------
  //
  // Each decides something every player on a server must see or feel the same way, or something the admin answers for. On a client their entries hold the server's values while
  // connected. Owner, 2026-12-07: the pole shader swap and its regions "synced and locked now"; 'Largest Size' and 'Lakes On Map' "server owns it"; the override "Server synced
  // admin locked". Not here: what only the machine that runs the world reads, what a player's own machine draws, and the two switches the preloader reads before any server is known.
  internal const string SyncedNote = " THE SERVER'S: on a server this is the server's setting. Its value applies to every connected player, an admin can change it while the server runs, and a player's own value is kept and applies again in single player.";
  private static SettingDef[]? synced;
  internal static IReadOnlyList<SettingDef> Synced => synced ??=
  [
    FixPoles, PoleShaderSwapSwitch, PoleShaderRegionsSwitch, PoleShaderOverride, UpgradeBuiltinWastes,
    ExportHud, ExportAllowed, ExportLargestSize, LakesOnMap,
  ];
  internal static bool IsSynced(SettingDef setting) => Synced.Contains(setting);

  // ---- Windows (Menus schema v2.1, rule 3) ----------------------------------------------------------------------------------
  // Where the player left each window. Each machine's own, never synced: where you put a window is personal.
  const string SpotNote = "in pixels from the screen's left or top edge. -1 (the default) = its usual place. Written when you let go of the window after dragging it; a spot off the screen is brought back on";
  public static readonly SettingDef<float> ExportWindowX = S("Export Window X", "Where the export, import and baking window opens: its left edge, " + SpotNote, SettingScope.Local, -1f, e => ConfigExportWindowX = e);
  public static readonly SettingDef<float> ExportWindowY = S("Export Window Y", "Where the export, import and baking window opens: its top edge, " + SpotNote, SettingScope.Local, -1f, e => ConfigExportWindowY = e);
  public static readonly SettingDef<float> SettingsWindowX = S("Settings Window X", "Where the Debug Mode settings window (Alt+F8) opens: its left edge, " + SpotNote, SettingScope.Local, -1f, e => ConfigSettingsWindowX = e);
  public static readonly SettingDef<float> SettingsWindowY = S("Settings Window Y", "Where the Debug Mode settings window (Alt+F8) opens: its top edge, " + SpotNote, SettingScope.Local, -1f, e => ConfigSettingsWindowY = e);

  public static readonly SettingGroup[] Groups =
  [
    new("BetterContinents.Debug", Enabled, DebugMode, DebugResetCommand, OverrideVersion, Directory),
    new("BetterContinents.Global", SkipDefaultLocations, ContinentSize, WorldSize, EdgeSize, SeaLevel, AshlandsGap, DeepNorthGap, Rivers, MapEdgeDropoff, MountainsAllowedAtCenter, MountainNoise, MistlandsNoise, AshlandsWater, DeepNorthWater),
    new("BetterContinents.Heightmap", HeightmapFile, HeightmapAmount, HeightmapBlend, HeightmapAdd, HeightmapMask, HeightmapOverrideAll, HeightmapAlpha, RoughmapFile, RoughmapBlend, HighTerrain),
    new("BetterContinents.Biomemap", BiomemapFile, BiomePrecision, TerrainmapFile),
    new("BetterContinents.Forest", ForestScale, ForestAmount, ForestFactorOverrideAllTrees, ForestmapFile, ForestmapMultiply, ForestmapAdd),
    new("BetterContinents.StartPosition", OverrideStartPosition, StartPositionX, StartPositionY),
    new("BetterContinents.Maps", LocationmapFile, SpawnmapFile, VegetationmapFile, PaintmapFile, LavamapFile, MossmapFile, HeatmapFile, HeatmapScale, LocationExclusionFile, ColdmapFile, ColdmapScale),
    new("BetterContinents.Misc", NexusId, SelectedPreset, SettingsTransferRate, CompactMaps, MapMemory, ConfigVersion, MaxMapSize, WideSectors, UpgradeWorldRadius, ModCompat130, ClaimPolesEarly, LockConfiguration),
    // Every value of these two is still read at the same moments as before: AltBiomes when a world is created, Export live.
    new("BetterContinents.AltBiomes", AltBiomemapFile, AltBiomeMode, AltBiomeGrid, AltBiomeSeed, AltBiomeChance, AltBiomeAmount, AltBiomeEdgeScale, AltBiomeDistanceScale, AltBiomeMinThickness, AltBiomeMeanHeight, AltBiomeFixNeighbourCheck, AltBiomeOverrides),
    new("BetterContinents.Export", ExportHud, ExportAllowed, ExportHudKey, ExportWindowKey, ExportSize, ExportHeightmapAmount, ExportSeaLevel, ExportLargestSize),
    // The client's drawing of baked placements, all read live.
    new("BetterContinents.BakedPlacements", BakedDrawDistance, BakedDrawScale, BakedDetailScale, BakedShadowMode, BakedLightDistance, BakedSeatDistance, BakedLightCount, BakedLightShadows, BakedTints, BakedDiagnostics),
    // The client's drawing of the sea (BC's own water), read live. No world data goes with it: a world's settings bytes do not change.
    new("BetterContinents.Water", OwnWater, SoftFarSea),
    // Lakes and the clearing mask (ported from Tarn): the depth scale a new world copies, and the client's drawing and building of lakes, read live.
    new("BetterContinents.Lakes", LakeDepthScale, LakeBuildRange, LakeBuildBudget, LakeSound, LakesOnMap),
    // The biome upgrade core (Upgrade/) and the pole fixes (PoleFixes), read live.
    new("BetterContinents.BiomeUpgrade", UpgradeVerbose, UpgradeBuiltinWastes, UpgradeFitLocations, FixPoles, PoleShaderSwapSwitch, PoleShaderRegionsSwitch, PoleShaderOverride),
    // Where the player left each window (Menus schema v2.1). Last, so no older section's number moves.
    new("BetterContinents.Windows", ExportWindowX, ExportWindowY, SettingsWindowX, SettingsWindowY),
  ];

  public static IEnumerable<SettingDef> All => Groups.SelectMany(g => g.Settings);

  static SettingsSchema()
  {
    for (int i = 0; i < Groups.Length; i++)
      foreach (var setting in Groups[i].Settings)
        setting.Section = GroupBuilder.SectionName(i, Groups[i].Name);
  }

  /// <summary>The world settings a new world copies from the config one by one, in config order.</summary>
  public static IEnumerable<SettingDef> Scalars => All.Where(d => d.ReadsIntoSettings);

  /// <summary>The "bc &lt;group&gt;" console values of a group, in config order.</summary>
  public static IEnumerable<SettingDef> Console(string group) => All.Where(d => d.ConsoleGroup == group && d.ConsoleName != null);

  /// <summary>Binds every setting into <paramref name="config"/>, section by section (Awake, and the offline suites).</summary>
  public static void Bind(ConfigFile config)
  {
    // Before the first value is read: Compact Maps' old values, true and false.
    CompactMapsConverter.Install();
    var builder = config.Declare();
    foreach (var group in Groups)
      builder.AddGroup(group.Name, g =>
      {
        foreach (var setting in group.Settings)
          setting.Bind(g);
      });
  }

  // ---- one-time changes to a player's file ----------------------------------------------------------------------------

  public const int CurrentConfigVersion = 3;

  /// <summary>Awake, after <see cref="Bind"/> and before anything reads the values: the changes a file written by an older
  /// Better Continents needs, each made once (Config Version records how far a file has come).</summary>
  internal static void Migrate()
  {
    var version = ConfigVersion.Entry.Value;
    if (version >= CurrentConfigVersion)
      return;
    // 1, the unifying refactor: the export's Default Heightmap Amount follows Better Continents' default of 1 everywhere.
    // 0.9.0 to 0.9.4 shipped it as 2, and every file they wrote holds that; a 2 chosen on purpose cannot be told apart.
    if (version < 1 && ExportHeightmapAmount.Entry.Value == 2f)
    {
      ExportHeightmapAmount.Entry.Value = 1f;
      Log("BetterContinents.cfg: [09 BetterContinents.Export] Default Heightmap Amount was 2 (the default of Better Continents 0.9.0 to 0.9.4) and is now 1, "
          + "Better Continents' default everywhere. Set it back to 2 to export at the old encoding (-30 m to 370 m).");
    }
    // 2, zone regeneration: Debug Reset Command is empty by default, which leaves the regeneration to Better Continents
    // (ZoneRegen). 0.9.x shipped "zones_reset start", a console command of another mod, and every file they wrote holds
    // it; only that exact text is the old default, anything else was chosen.
    if (version < 2 && DebugResetCommand.Entry.Value == "zones_reset start")
    {
      DebugResetCommand.Entry.Value = "";
      Log("BetterContinents.cfg: [00 BetterContinents.Debug] Debug Reset Command was \"zones_reset start\" (the default of Better Continents 0.9) and is now empty: "
          + "Better Continents regenerates the zones itself. Write \"zones_reset start\" there again to run that console command instead.");
    }
    // 3, the forest: Forest Scale is 0.5 by default, the game's own size of forest and clearing patches. 0.7.20 to 0.10.1
    // shipped 1, which the curve makes about five times that size, and every file they wrote holds it; a 1 chosen on
    // purpose cannot be told apart. Only a new world reads it: a world keeps the scale it was made with.
    if (version < 3 && ForestScale.Entry.Value == 1f)
    {
      ForestScale.Entry.Value = 0.5f;
      Log("BetterContinents.cfg: [04 BetterContinents.Forest] Forest Scale was 1 (the default of Better Continents 0.7.20 to 0.10.1: forest and clearing patches "
          + "about five times the game's size) and is now 0.5, the game's own size. Set it back to 1 for the larger patches. Worlds already made keep their forests.");
    }
    ConfigVersion.Entry.Value = CurrentConfigVersion;
  }

  /// <summary>The setting bound to <paramref name="entry"/>, if it is one of Better Continents'.</summary>
  public static SettingDef? Find(ConfigEntryBase entry) => All.FirstOrDefault(d => d.EntryBase == entry);
}
