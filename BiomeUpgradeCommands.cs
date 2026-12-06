// Added by Wubarrk on 2026-11-24 for the BiomeUpgrade adapter (0.11.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BiomeUpgrade.Core;
using BiomeUpgrade.Game;
using BC = BetterContinents.BetterContinents;

namespace BetterContinents;

// "bc upgrade": stages the region where a biome is to appear in a world that already exists (BiomeOverlay), the part of the upgrade that is Better Continents' own.
// the core's own command (biomeupgrade) takes the snapshot of the explored ground, backs the world up and starts the upgrade; this one only says where the biome
// goes. In order, on the machine that runs the world:
//
//   bc upgrade map <picture> [biome=wastes]            a dry run: reads the picture like 'bc b fn' does (its legend names the biome), says how much of the world its pixels
//                                                       cover, writes nothing
//   bc upgrade map <picture> [biome=wastes] confirm    writes the overlay into the world's upgrade sidecar (the world's settings and maps are not touched)
//   biomeupgrade                                       (the core) the dry run of the upgrade: what is explored, what is lost, the plan
//   biomeupgrade confirm a|b                           (the core) backs the world up, saves the pin; the overlay then applies where the ground is not explored, from the
//                                                       next start of the world
//   bc upgrade                                         what is staged, what runs, and what the core says
//   bc upgrade clear [confirm]                         takes the overlay out of the sidecar (explored ground is not affected: it is the pin that protects it)
//
// A staged overlay changes nothing in the running world, and nothing at all until the core holds a state for the world (its gate answers "legacy" without one).
internal static class BiomeUpgradeCommands
{
  internal const string Syntax = "bc upgrade [map <picture> [biome=<name>] [confirm] | clear [confirm]]";

  // What the commands need of the game, as fields the offline tests (tools/upgrade-tests) stand in for.
  internal sealed class WorldInfo
  {
    public string Name = "";
    // The world's own folder (the settings and the sidecar are in it); null for a world with no plain file access (Steam Cloud).
    public string? Folder;
    // Whether this machine runs the world (a client has no say).
    public bool RunsTheWorld;
    public bool UsesBetterContinents;
  }

  internal static Func<WorldInfo?> CurrentWorld = () =>
  {
    var world = WorldGenerator.instance?.m_world;
    if (world == null)
      return null;
    return new WorldInfo
    {
      Name = world.m_worldName,
      Folder = world.m_fileSource == FileHelpers.FileSource.Cloud ? null : BiomeOverlayStore.FolderOf(world),
      RunsTheWorld = ZNet.instance != null && ZNet.instance.IsServer(),
      UsesBetterContinents = BetterContinents.Settings.EnabledForThisWorld,
    };
  };
  internal static Func<string, string> ResolvePath = path => BC.BetterContinentsSettings.MapKind.Biome.Resolve(path);
  internal static Func<float> TotalSize = () => BetterContinents.Geometry.TotalSize;
  internal static Func<string, ImageMapBiome?> LoadPicture = path => ImageMapBiome.Create(path);

  // The overlay goes live in the running world the moment it is staged (or taken out): the core's planning ('biomeupgrade') asks the live generator which zones the new biome
  // would own, and with the overlay only on disk it answered "0 zones", so the pin protected nothing (the lab's phase U3). The overlay changes no ground while the core's mode
  // is Off: its gate is shut then, and open only for the planning preview. (The offline tests replace it with one that has no Harmony to patch.)
  internal static Action<BiomeOverlay?, UpgradeSidecar?, string?> GoLive = (overlay, sidecar, folder) =>
  {
    BiomeOverlayStore.Set(overlay, sidecar, folder);
    BetterContinents.RepatchForOverlay();
  };

  // 'bc upgrade' on a world without Better Continents is the core's own command: the words after it go to 'biomeupgrade' unchanged.
  internal static Action<string> ForwardToCore = line => Console.instance?.TryRunCommand("biomeupgrade" + (line.Length > 0 ? " " + line : ""));

  internal static void RunLine(string? args, Action<string> say)
  {
    var words = (args ?? "").Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).ToList();
    var world = CurrentWorld();
    if (world != null && !world.UsesBetterContinents && words.Count > 0 && !words[0].Equals("help", StringComparison.OrdinalIgnoreCase) && !words[0].Equals("map", StringComparison.OrdinalIgnoreCase)
        && !words[0].Equals("clear", StringComparison.OrdinalIgnoreCase))
    {
      ForwardToCore(string.Join(" ", words));
      return;
    }
    if (words.Count == 0 || words[0].Equals("status", StringComparison.OrdinalIgnoreCase))
    {
      Status(say);
      return;
    }
    var verb = words[0].ToLowerInvariant();
    words.RemoveAt(0);
    bool confirm = words.RemoveAll(w => w.Equals("confirm", StringComparison.OrdinalIgnoreCase)) > 0;
    switch (verb)
    {
      case "help":
        Help(say);
        return;
      case "map":
        Map(words, confirm, say);
        return;
      case "clear":
        Clear(confirm, say);
        return;
      default:
        say($"bc upgrade: '{verb}' is not a word of it. {Syntax}. 'bc upgrade help' says more.");
        return;
    }
  }

  private static void Help(Action<string> say)
  {
    say($"bc upgrade: {Syntax}");
    say("Stages the region where a biome (Expand World Data's, e.g. The Wastes' \"wastes\") is to appear in this world, which already exists. The picture is a biome map in the world's map "
        + "geometry (the same one 'bc b fn' reads, with its legend file beside it); only the pixels of the biome named count. Nothing is written without 'confirm', and what is written is a "
        + "file of its own in the world's folder; the world's settings and maps stay as they were.");
    say("Then the upgrade core does the rest: 'biomeupgrade' (a dry run: what is explored, what the upgrade would cost) and 'biomeupgrade confirm a|b' (backs the world up, saves the pin of the explored ground). "
        + "From the next start of the world the biome appears where the picture says AND the ground is not explored; explored ground keeps what it was.");
  }

  private static bool Preconditions(Action<string> say, out WorldInfo world)
  {
    world = null!;
    var current = CurrentWorld();
    if (current == null)
    {
      say("bc upgrade: no world is loaded.");
      return false;
    }
    world = current;
    if (!current.RunsTheWorld)
    {
      say("bc upgrade: this machine does not run the world (it is a client); run it where the world runs.");
      return false;
    }
    if (!current.UsesBetterContinents)
    {
      say($"bc upgrade: \"{current.Name}\" does not use Better Continents, so there is no picture to stage; the upgrade of such a world is the core's own command: 'biomeupgrade' (or 'bc upgrade plan|confirm a|b|locations|status', which forwards to it).");
      return false;
    }
    if (current.Folder == null)
    {
      say($"bc upgrade: \"{current.Name}\" is a Steam Cloud world, whose folder this cannot write to. Move the world to local storage first.");
      return false;
    }
    return true;
  }

  private static void Map(List<string> words, bool confirm, Action<string> say)
  {
    string name = BiomeApi.WastesName;
    var path = new List<string>();
    foreach (var word in words)
      if (word.StartsWith("biome=", StringComparison.OrdinalIgnoreCase))
        name = word.Substring(6).Trim();
      else
        path.Add(word);
    if (path.Count == 0)
    {
      say($"bc upgrade map: which picture? {Syntax}");
      return;
    }
    if (!Preconditions(say, out var world))
      return;
    if (!BiomeRegistry.TryParse(name, out var biome) || biome == Heightmap.Biome.None || BiomeRegistry.IsVanilla(biome) || !BiomeRegistry.IsUsable(biome))
    {
      say($"bc upgrade map: \"{name}\" is not a biome this game has now. {BiomeRegistry.NameHelp()} A biome beyond vanilla comes from Expand World Data's expand_biomes yaml " +
          "(for The Wastes, TheWastes.dll with its expand_biomes_wastes.yaml), which must be loaded on this machine and on every player's.");
      return;
    }
    var file = ResolvePath(string.Join(" ", path));
    if (!File.Exists(file))
    {
      say($"bc upgrade map: {file} does not exist.");
      return;
    }
    var map = LoadPicture(file);
    if (map == null)
    {
      say($"bc upgrade map: {file} could not be read as a biome map (see the log).");
      return;
    }
    if (map.LegendErrors > 0)
      say($"bc upgrade map: the legend of {file} had {map.LegendErrors} problem(s) (see the log); pixels of a colour it does not read are None. Check that it names {name}.");
    if (!map.UsedBiomes.Contains(biome))
    {
      say($"bc upgrade map: {file} holds no pixel read as {BiomeRegistry.Name(biome)}. Its legend (beside the picture) must give {name} a colour, or the picture must paint {name} in the colour registered " +
          $"for it ({(BiomeApi.Registered.Where(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(r => $"{r.Colour.r:X2}{r.Colour.g:X2}{r.Colour.b:X2}").FirstOrDefault() ?? "none registered")}).");
      return;
    }
    var total = TotalSize();
    int size = Math.Min(map.Size, BiomeOverlay.MaxSize);
    var overlay = BiomeOverlay.FromMask(name, total, size, (col, row) =>
    {
      // The pixel under the middle of the cell.
      int px = (int)((col + 0.5) * map.Size / size), py = (int)((row + 0.5) * map.Size / size);
      return map.BiomeAt(px, py) == biome;
    });
    if (overlay.Count == 0)
    {
      say($"bc upgrade map: {file} paints {name}, but the overlay's grid ({size} cells across) reads no cell of it (a region thinner than a cell).");
      return;
    }
    double cells = (double)size * size;
    var areaKm2 = overlay.Count * (double)overlay.CellMetres * overlay.CellMetres / 1e6;
    say($"bc upgrade map: {file} paints {BiomeRegistry.Name(biome)} on {overlay.Count:N0} of {cells:N0} cells ({(100.0 * overlay.Count / cells).ToString("0.00", CultureInfo.InvariantCulture)}% of the {total:0} m the maps span, " +
        $"{areaKm2.ToString("0.0", CultureInfo.InvariantCulture)} km2), cells of {overlay.CellMetres.ToString("0.0", CultureInfo.InvariantCulture)} m.");
    if (!confirm)
    {
      say("Dry run: nothing was written. Add 'confirm' to stage it; then run 'biomeupgrade' (the core's dry run) and 'biomeupgrade confirm a|b'.");
      return;
    }
    try
    {
      var sidecar = UpgradeSidecar.Read(world.Folder!, line => say("bc upgrade: " + line)) ?? new UpgradeSidecar();
      sidecar.Overlay = overlay;
      sidecar.OverlayAsRead = null;
      sidecar.OverlayError = null;
      sidecar.Note = $"overlay of {name} from {Path.GetFileName(file)} on {DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)}";
      sidecar.Write(world.Folder!);
      GoLive(overlay, sidecar, world.Folder);
      say($"bc upgrade map: staged in {UpgradeSidecar.PathIn(world.Folder!)} (the previous copy is kept beside it as .old) and loaded into the running world. No ground changes now: the overlay applies only " +
          "after 'biomeupgrade confirm a|b' and a restart, and only where the ground is not explored. Next: 'biomeupgrade' (dry run: it plans against this overlay), then 'biomeupgrade confirm a|b'.");
    }
    catch (Exception e)
    {
      say($"bc upgrade map: could not write the sidecar ({e.Message}); nothing was staged.");
    }
  }

  private static void Clear(bool confirm, Action<string> say)
  {
    if (!Preconditions(say, out var world))
      return;
    var sidecar = UpgradeSidecar.Read(world.Folder!, line => say("bc upgrade: " + line));
    if (sidecar?.Overlay == null && sidecar?.OverlayAsRead == null)
    {
      say("bc upgrade clear: this world's sidecar holds no overlay.");
      return;
    }
    if (!confirm)
    {
      say($"bc upgrade clear: would take the overlay of {sidecar!.Overlay?.BiomeName ?? "(unreadable)"} out of {UpgradeSidecar.PathIn(world.Folder!)}; the core's state stays. Dry run: add 'confirm'. " +
          "Ground that was explored keeps its biome either way (the pin protects it); ground that is not would get the biome the world's own map says, from the next start.");
      return;
    }
    sidecar!.Overlay = null;
    sidecar.OverlayAsRead = null;
    sidecar.OverlayError = null;
    sidecar.Write(world.Folder!);
    GoLive(null, sidecar, world.Folder);
    say("bc upgrade clear: the overlay is out of the sidecar (the previous copy is beside it as .old) and out of the running world.");
  }

  private static void Status(Action<string> say)
  {
    var world = CurrentWorld();
    say($"bc upgrade: {Syntax}");
    if (world == null)
    {
      say("No world is loaded.");
      return;
    }
    say($"World \"{world.Name}\": {(world.UsesBetterContinents ? "uses Better Continents" : "does not use Better Continents (the core's own command, biomeupgrade, serves it)")}.");
    var running = BiomeOverlayStore.Current;
    say(running == null
      ? "Running: no overlay."
      : $"Running: overlay of {running.BiomeName}, {running.Count:N0} cells of {running.CellMetres.ToString("0.0", CultureInfo.InvariantCulture)} m; the game has the biome: {BiomeOverlayStore.ResolvedBiome != Heightmap.Biome.None}.");
    if (world.Folder != null)
    {
      var sidecar = UpgradeSidecar.Read(world.Folder, line => say("bc upgrade: " + line));
      if (sidecar == null)
        say($"Sidecar: none ({UpgradeSidecar.PathIn(world.Folder)}).");
      else
        say($"Sidecar {UpgradeSidecar.PathIn(world.Folder)}: overlay {(sidecar.Overlay != null ? $"of {sidecar.Overlay.BiomeName}, {sidecar.Overlay.Count:N0} cells" : sidecar.OverlayAsRead != null ? "unreadable by this build (kept)" : "none")}; " +
            $"upgrade state {(sidecar.State != null ? $"{sidecar.State.Length} bytes" : "none")}." + (sidecar.Note.Length > 0 ? " Note: " + sidecar.Note : ""));
    }
    var core = BiomeOverlayStore.CoreDescribe;
    say(core == null ? "Upgrade core: it did not start (an overlay does nothing without it; see the log)." : "Upgrade core: " + core());
    var regions = BiomeRegions.Summary;
    if (regions.Length > 0)
      say("Biome regions: " + regions);
    say("Registered biomes (BiomeApi): " + string.Join(", ", BiomeApi.Registered.Select(r => $"{r.Name} {r.Colour.r:X2}{r.Colour.g:X2}{r.Colour.b:X2}")) + ".");
  }
}

public partial class DebugUtils
{
  private static void AddUpgradeCommands(Command.SubcommandBuilder bc)
  {
    bc.AddCommand("upgrade", "Biome upgrade",
      "Adds a biome (Expand World Data's, such as The Wastes) to this world, which already exists, without changing ground that has been explored: stages the region where it goes. "
      + $"{BiomeUpgradeCommands.Syntax}. 'bc upgrade help' says more. the core's own command (biomeupgrade) does the rest.",
      args => BiomeUpgradeCommands.RunLine(args, line => Console.instance.Print(line)));
  }
}
