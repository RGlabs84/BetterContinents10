// Added by Wubarrk on 2026-11-24 for the BiomeUpgrade adapter (0.11.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BetterContinents;

// The overlay of the world being played (BiomeOverlay), the gate that decides where it applies, and what moves it between machines. It is
// Better Continents' own; BcUpgradeHost sets Gate. Without the gate the overlay is inert, loudly: a world that holds an overlay and a machine that cannot
// say where the ground is explored must not guess.
//
//   Server / host: the overlay is read from the world's upgrade sidecar when the world starts (SessionStarts) and sent to every joining client in
//   "BetterContinentsBiomeOverlay" (like the alt-biome placement: before the client's PeerInfo, so before its generator is made).
//   Client: the overlay arrives in that RPC; a connection that brings none leaves it empty.
internal static class BiomeOverlayStore
{
  public const string Rpc = "BetterContinentsBiomeOverlay";

  private static volatile BiomeOverlay? current;
  private static volatile UpgradeSidecar? sidecar;
  // The overlay's biome as the game has it now (None: the game has no such biome, so the overlay does nothing).
  private static int biomeBits;
  // The world the sidecar was read for: its folder.
  private static string? folder;

  // Where the upgrade core says the ground is not explored (and so the overlay may apply): set by BcUpgradeHost. Null only when the core failed to start.
  public static volatile Func<float, float, bool>? Gate;

  // What the upgrade core says of the world now (mode, biome, pin), for 'bc upgrade'; set by BcUpgradeHost.
  public static volatile Func<string>? CoreDescribe;

  // True while WorldGenerator.Pregenerate (or the alt-biome grid's sampling) runs on this thread, as the core's own patches say it (Runtime.InPregenerate): the overlay is inert then, so that the streams and rivers it draws
  // (a seeded sequence that calls GetBiome) are the ones the world had before it was upgraded.
  [ThreadStatic] private static bool testPregenerate;
  public static bool InPregenerate
  {
    get => testPregenerate || BiomeUpgrade.Game.Runtime.InPregenerate;
    set => testPregenerate = value;
  }

  public static BiomeOverlay? Current => current;
  // Whether there is an overlay at all (the patch that reads it is on while there is).
  public static bool Active => current != null;
  public static UpgradeSidecar? Sidecar => sidecar;
  public static string? Folder => folder;

  // The overlay's biome, if the game has it: for the gate's callers and the tests.
  public static Heightmap.Biome ResolvedBiome => (Heightmap.Biome)System.Threading.Volatile.Read(ref biomeBits);

  public static void Set(BiomeOverlay? overlay, UpgradeSidecar? file, string? worldFolder)
  {
    current = overlay;
    sidecar = file;
    folder = worldFolder;
    Resolve();
  }

  // The overlay's biome name against the game's biomes (Expand World Data's names are loaded by now), with a warning when the game has none.
  // Called at the load and before every VerifyBiomeData.
  public static void Resolve()
  {
    var overlay = current;
    var bits = Heightmap.Biome.None;
    if (overlay != null)
    {
      if (BiomeRegistry.TryParse(overlay.BiomeName, out var biome) && biome != Heightmap.Biome.None && BiomeRegistry.IsSingleBit(biome) && BiomeRegistry.IsUsable(biome))
        bits = biome;
      else
        BetterContinents.LogWarning($"Biome upgrade: this world's overlay paints the biome \"{overlay.BiomeName}\", which this game does not have now ({BiomeRegistry.NameHelp()}). " +
          "The overlay does nothing until the biome exists (Expand World Data with the biome's yaml, on every machine).");
    }
    System.Threading.Interlocked.Exchange(ref biomeBits, (int)bits);
  }

  // The biome the overlay puts at a position (world metres), when it does: the overlay's region holds it, the game has the biome, the gate says the ground is
  // not explored, and Pregenerate is not running on this thread. No allocation, no Unity API: callable from any thread.
  public static bool TryBiome(float x, float z, out Heightmap.Biome biome)
  {
    biome = Heightmap.Biome.None;
    var overlay = current;
    if (overlay == null || InPregenerate)
      return false;
    var bits = System.Threading.Volatile.Read(ref biomeBits);
    if (bits == 0)
      return false;
    var gate = Gate;
    if (gate == null || !overlay.Contains(x, z))
      return false;
    bool open;
    try
    {
      open = gate(x, z);
    }
    catch (Exception)
    {
      // A gate that throws on a builder thread must not hang the game; the ground it cannot judge is left as it was.
      return false;
    }
    if (!open)
      return false;
    biome = (Heightmap.Biome)bits;
    return true;
  }

  // The folder of a world's own files (the settings are in it).
  public static string FolderOf(World world) => SaveSystem.GetWorldsSaveRootPath(world.m_fileSource) + "/" + world.m_worldName;

  // A new session. The machine that runs the world reads the sidecar; a client has none until the server's arrives.
  public static void SessionStarts(bool server, World? world)
  {
    Set(null, null, null);
    if (!server || world == null)
      return;
    try
    {
      if (world.m_fileSource == FileHelpers.FileSource.Cloud)
        return;
      var dir = FolderOf(world);
      var file = UpgradeSidecar.Read(dir, line => BetterContinents.LogWarning("Biome upgrade: " + line));
      if (file == null)
        return;
      if (file.OverlayError != null)
        BetterContinents.LogError($"Biome upgrade: this world's overlay cannot be read ({file.OverlayError}); the bytes are kept as they are and the overlay does nothing.");
      Set(file.Overlay, file, dir);
      if (file.Overlay != null)
        BetterContinents.Log($"Biome upgrade: the world \"{world.m_worldName}\" has an overlay of {file.Overlay.BiomeName}: {file.Overlay.Count:N0} cells of {file.Overlay.CellMetres.ToString("0.0", CultureInfo.InvariantCulture)} m, " +
          (Gate == null
            ? "but the upgrade core did not start (see the log above), so it does nothing."
            : "applied by the upgrade core where the ground is not explored."));
      else if (file.State != null && Gate == null)
        BetterContinents.LogWarning($"Biome upgrade: the world \"{world.m_worldName}\" has biome upgrade state but the upgrade core did not start; nothing is changed in the world.");
    }
    catch (Exception e)
    {
      BetterContinents.LogError($"Biome upgrade: reading the world's upgrade sidecar failed ({e.Message}); the world is treated as having none.");
      Set(null, null, null);
    }
  }

  // The package sent to a client (null: nothing to send).
  public static ZPackage? ServerPackage()
  {
    var overlay = current;
    if (overlay == null)
      return null;
    var pkg = new ZPackage();
    pkg.Write(1);
    pkg.Write(overlay.ToBytes());
    return pkg;
  }

  // What the client receives. The first int is the package's version (read with ">=": a later one appends fields).
  public static void Receive(ZPackage pkg)
  {
    try
    {
      int version = pkg.ReadInt();
      if (version < 1)
        throw new InvalidDataException($"a package of version {version}");
      var overlay = BiomeOverlay.FromBytes(pkg.ReadByteArray());
      Set(overlay, null, null);
      BetterContinents.Log($"Biome upgrade: received the server's overlay of {overlay.BiomeName} ({overlay.Count:N0} cells).");
      if (Gate == null)
        BetterContinents.LogWarning("Biome upgrade: this server's world has an overlay and the upgrade core did not start here, so this client's ground will differ from the server's where the biome belongs. See the start-up lines of this log.");
      // The patch that reads the overlay is on while there is one (the toggles follow the settings; DynamicPatch is idempotent).
      BetterContinents.RepatchForOverlay();
    }
    catch (Exception e)
    {
      BetterContinents.LogError($"Biome upgrade: the server's overlay could not be read ({e.Message}); this client plays without it, so its ground will differ from the server's where the biome belongs.");
      Set(null, null, null);
    }
  }
}

public partial class BetterContinents
{
  // The overlay's patch on GetBiome is a toggle that follows BiomeOverlayStore.Active: after the overlay changes, DynamicPatch makes it so.
  internal static void RepatchForOverlay()
  {
    try
    {
      DynamicPatch();
    }
    catch (Exception e)
    {
      LogError($"Biome upgrade: patching for the overlay failed: {e}");
    }
  }
}
