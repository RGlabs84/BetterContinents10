// Added by Wubarrk on 2026-11-24 for the BiomeUpgrade adapter (0.11.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BiomeUpgrade.Core;
using BiomeUpgrade.Game;

namespace BetterContinents;

// Better Continents as a host of the upgrade core (BiomeUpgrade.Game, folded into this assembly in 0.11.0, Upgrade/): it says where a Better Continents world keeps the
// core's state, which points a painted map decides, how big the world is, and how to back it up; and it opens the gate that lets the world's overlay (BiomeOverlay) apply where
// the ground is not explored. A world with none of our files is served by the core's own DefaultHost (the state in the world's .fwl2), so the core also works on a vanilla world.
internal sealed class BcUpgradeHost : IUpgradeHost
{
  public string Name => "BetterContinents";

  // Called from Awake, after the core has started.
  internal static void Register()
  {
    var host = new BcUpgradeHost();
    Api.RegisterHost(host);
    // The gate: the overlay applies where the core says the ground is not legacy (Mode Upgraded: outside the pin; Native: everywhere; Off: nowhere, except in the core's
    // planning preview). The coordinates are real metres: GetBiomeOverlayPostfix multiplies Expand World Size's stretch back in before it asks.
    BiomeOverlayStore.Gate = (x, z) => !Api.IsLegacy(x, z, false);
    BiomeOverlayStore.CoreDescribe = Describe;
    JoinGate.OnRefusal = text => BetterContinents.LastConnectionError = text;
    BetterContinents.Log($"Biome upgrade: the upgrade core {UpgradeCoreBuild.Version} (protocol {UpgradeCoreBuild.Protocol}) is part of Better Continents; host \"{host.Name}\" keeps its state in the world folder's {UpgradeSidecar.FileName}, a world without our files uses the core's own store.");
  }

  // ---- IUpgradeHost -----------------------------------------------------------------------------------------------------------

  // A Better Continents world: its settings file is in the world's folder, or this is the world being played and it uses Better Continents. A world with no settings of
  // ours is the DefaultHost's.
  public bool Owns(World world)
  {
    try
    {
      if (world == null)
        return false;
      if (BetterContinents.Settings.EnabledForThisWorld && WorldGenerator.instance?.m_world == world)
        return true;
      if (world.m_fileSource == FileHelpers.FileSource.Cloud)
        return false;
      return OwnsFolder(BiomeOverlayStore.FolderOf(world));
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Biome upgrade: Owns({world?.m_worldName}) failed ({e.Message}); the world is not treated as a Better Continents world.");
      return false;
    }
  }

  // Upgrade-only mode: a world with none of our files (no settings, no sidecar) is not ours, whatever else is installed: the core's own store serves it (the state is a hidden
  // starting key in the world's .fwl2) and Better Continents changes nothing else in it.
  internal static bool OwnsFolder(string folder) => File.Exists(folder + "/" + BetterContinents.ConfigFileName) || File.Exists(UpgradeSidecar.PathIn(folder));

  // The sidecar's state and the .fwl2 key's (the core's own store, which a world that had none of our files when it was first started has written: a new world's Native state,
  // for one) are one state: either alone is used, both must agree. StateStore holds the key's, read when the world was loaded (World.LoadWorld).
  public UpgradeState LoadState(World world) =>
    Reconcile(LoadStateFrom(BiomeOverlayStore.FolderOf(world)), StateStore.Get(world, false)?.State, world.m_worldName)!;

  internal static UpgradeState? Reconcile(UpgradeState? sidecar, UpgradeState? key, string world)
  {
    if (sidecar == null || key == null)
    {
      if (sidecar == null && key != null)
        BetterContinents.Log($"Biome upgrade: \"{world}\": the state is in the world's .fwl2 key, not in the sidecar ({key.Mode}, {key.BiomeName}); it is used, and written to both at the next save.");
      return sidecar ?? key;
    }
    if (sidecar.SameContent(key))
      return sidecar;
    BetterContinents.LogError($"Biome upgrade: \"{world}\": the state in the sidecar ({sidecar}) and the one in the .fwl2 key ({key}) disagree; neither is used, the world runs without an upgrade. " +
      "Delete the one that is wrong (the sidecar file BetterContinentsUpgrade, or restore the .fwl2 from a backup) and start the world again.");
    return null;
  }

  // Atomic (".new", then replaced, the old one kept as ".old": UpgradeSidecar.Write), and the sidecar's other sections (the overlay, a later version's) are kept.
  public void SaveState(World world, UpgradeState s)
  {
    if (world.m_fileSource == FileHelpers.FileSource.Cloud)
      throw new NotSupportedException("Better Continents keeps BiomeUpgrade's state in the world's folder, which a Steam Cloud world has no plain file access to. Move the world to local storage first.");
    SaveStateTo(BiomeOverlayStore.FolderOf(world), s);
    // Also the core's own store, so that the .fwl2 key is stamped at the next save and the two never differ.
    StateStore.Put(world, s, "saved by Better Continents");
  }

  // The two, on a folder (the offline tests run them on a made-up one). null: no state there, or one that cannot be read (said in the log).
  internal static UpgradeState? LoadStateFrom(string folder)
  {
    var sidecar = UpgradeSidecar.Read(folder, line => BetterContinents.LogWarning("Biome upgrade: " + line));
    if (sidecar?.State == null)
      return null;
    if (!UpgradeState.TryFromBytes(sidecar.State, out var state, out var error))
    {
      BetterContinents.LogError($"Biome upgrade: the state in {UpgradeSidecar.PathIn(folder)} cannot be read ({error}); the world is treated as having none, and the core keeps the biome out of it.");
      return null;
    }
    return state;
  }

  internal static void SaveStateTo(string folder, UpgradeState s)
  {
    var sidecar = UpgradeSidecar.Read(folder, line => BetterContinents.LogWarning("Biome upgrade: " + line)) ?? new UpgradeSidecar();
    sidecar.State = s.ToBytes();
    sidecar.Write(folder);
    BetterContinents.Log($"Biome upgrade: saved the state ({s.Mode}, {s.BiomeName}) to {UpgradeSidecar.PathIn(folder)}.");
  }

  // A painted map decides the point: the world's biome map has a biome there, or the overlay's region holds it (wherever the gate lets it apply it is Better
  // Continents that puts the biome there, so the relabel service stays out of the whole region). No allocation.
  public bool CoversPoint(float realX, float realZ)
  {
    try
    {
      var settings = BetterContinents.Settings;
      if (!settings.EnabledForThisWorld)
        return false;
      var geometry = BetterContinents.Geometry;
      if (settings.GetBiomeOverride(geometry.Normalize(realX), geometry.Normalize(realZ)) != Heightmap.Biome.None)
        return true;
      return BiomeOverlayStore.Current is { } overlay && overlay.Contains(realX, realZ);
    }
    catch (Exception)
    {
      return false;
    }
  }

  // The radius of the land the world's maps and layout use (WorldGeometry; Expand World Size's when it sets the size).
  public float RealWorldRadius => BetterContinents.Geometry.WorldRadius > 0f ? BetterContinents.Geometry.WorldRadius : 10000f;

  // The world's folder (every file in it: the .fwl2 and .db2 of each rolling save, the chunks, our settings, the sidecar) and, for a pre-1.0 world, its flat files, copied to
  // <save data>/BiomeUpgradeBackups/<world>_<label>_<UTC time>/, counted and compared; throws when anything is missing. Nothing is written inside the world's own folder or
  // the game's save list (a copy there would be a second world).
  public void BackupWorld(World world, string label)
  {
    if (world.m_fileSource == FileHelpers.FileSource.Cloud)
      throw new NotSupportedException("A Steam Cloud world cannot be backed up by file copy here. Move the world to local storage, or copy it yourself, and try again.");
    var root = SaveSystem.GetWorldsSaveRootPath(world.m_fileSource);
    var saveData = Directory.GetParent(root.TrimEnd('/', '\\'))?.FullName ?? root;
    var safe = new string((label ?? "").Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '-').ToArray());
    var target = Path.Combine(saveData, "BiomeUpgradeBackups", $"{world.m_worldName}_{(safe.Length == 0 ? "backup" : safe)}_{DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}");
    var counts = BackupFiles(root, world.m_worldName, target);
    BetterContinents.Log($"Biome upgrade: backed up \"{world.m_worldName}\" to {target}: {counts.Files} files, {counts.Bytes:N0} bytes.");
  }

  // The copy itself, without the game: the offline tests run it on a made-up save root. Returns the counts it verified.
  internal static (int Files, long Bytes) BackupFiles(string worldsRoot, string worldName, string target)
  {
    var sources = new List<(string From, string To)>();
    var folder = worldsRoot.TrimEnd('/', '\\') + "/" + worldName;
    if (Directory.Exists(folder))
      foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        sources.Add((file, Path.Combine(target, "world", file.Substring(folder.Length).TrimStart('/', '\\'))));
    // A world made before Valheim 1.0 is flat files beside the folder: <name>.fwl, <name>.db and their .old copies.
    if (Directory.Exists(worldsRoot))
      foreach (var file in Directory.GetFiles(worldsRoot, worldName + ".*", SearchOption.TopDirectoryOnly))
      {
        var name = Path.GetFileName(file);
        if (name.StartsWith(worldName + ".fwl", StringComparison.Ordinal) || name.StartsWith(worldName + ".db", StringComparison.Ordinal) || name.StartsWith(worldName + ".BetterContinents", StringComparison.Ordinal))
          sources.Add((file, Path.Combine(target, "flat", name)));
      }
    if (sources.Count == 0)
      throw new FileNotFoundException($"Nothing of the world \"{worldName}\" was found under {worldsRoot}; there is nothing to back up (is the world's folder somewhere else?).");
    long bytes = 0;
    foreach (var (from, to) in sources)
    {
      Directory.CreateDirectory(Path.GetDirectoryName(to)!);
      File.Copy(from, to, overwrite: false);
      var a = new FileInfo(from).Length;
      var b = new FileInfo(to).Length;
      if (a != b)
        throw new IOException($"The backup of {from} has {b} bytes; the file has {a}.");
      bytes += b;
    }
    return (sources.Count, bytes);
  }

  // For 'bc upgrade': whether BiomeUpgrade's state exists for the world as the core sees it now.
  internal static string Describe()
  {
    try
    {
      return $"upgrade core mode {Api.Mode}" + (Api.State is { } state ? $", biome {state.BiomeName}, pin {state.Pin}" : "");
    }
    catch (Exception e)
    {
      return "the upgrade core's state cannot be read: " + e.Message;
    }
  }
}
