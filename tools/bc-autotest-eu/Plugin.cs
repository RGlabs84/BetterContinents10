// SPDX-License-Identifier: MIT
// BCAutoTestEU: BCAutoTest's phases E and U for Better Continents 0.11.0 (the biome API and the BiomeUpgrade adapter). Written 2026-11-24 on the pattern of the precedent
// ~/WubarrkCODING/MagicRunicMod/tools/_precedent/bc-autotest/BCAutoTest (Plugin.cs: Log / Result / Check / Wait / StartWorld / InWorld / Teleport), compiled, NOT RUN in a game
// (see README.md of this folder for why, and for how to run it). Inert unless BCAUTOTEST_OUT is set.
//
//   Phase E (BCAUTOTEST_PHASE=E): an Expand World Data custom biome ("wastes", MonkeyMagicMan's The Wastes) in a NEW Better Continents world made from the sample map
//            (assets/samples/wastes): the biome at the painted points, the ground, the weather, vegetation and locations inside the painted region, the API, and
//            "bc regen dry biome=wastes" (counts, warns, changes nothing).
//   Phase U (BCAUTOTEST_PHASE=U1, U2, U3: three game starts, one world "bceu-u"): UPGRADE an existing Better Continents world.
//            U1 makes a PLAIN world, with BiomeUpgrade NOT loaded (the core labels a world created with it Native, and `biomeupgrade confirm` then refuses), explores it and records heights,
//            biomes, streams and rivers; U2 meets that world with BiomeUpgrade (mode Off), then "bc upgrade map", "biomeupgrade" (dry run), "biomeupgrade confirm" (force only if the dry run
//            flags a boss); U3 restarts the game: explored ground, ground outside the region and the streams unchanged, the biome in the ungenerated ground of the region and nowhere else.
//
// Environment: BCAUTOTEST_OUT (results folder), BCAUTOTEST_PHASE (E | U1 | U2 | U3), BCEU_MAPS (the folder with the sample's biomemap.png and .txt, wastes painted), BCEU_MAPS_PLAIN (U1: the same
// picture with the wastes painted as Mistlands, so the world starts without them), BCEU_RECORD (U2, U3: the u-record.txt U1 wrote), BCEU_PIN (U2, U3: a | b, default b).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace BCAutoTestEU
{
  [BepInPlugin("wubarrk.bcautotest.eu", "BC AutoTest E and U", "1.0.0")]
  [BepInDependency("BetterContinents")]
  public class Plugin : BaseUnityPlugin
  {
    internal static string Out, Phase;
    static readonly List<string> ConsoleLines = new List<string>();
    static readonly List<string> results = new List<string>();
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;
    static int pass, fail, notAssessed;
    static bool aborted;
    const string Character = "bcautotest";
    // Expand World Data numbers the first biome it adds 0x400 (its yaml order); The Wastes' yaml adds exactly one.
    static Heightmap.Biome Wastes = (Heightmap.Biome)0x400;

    void Awake()
    {
      Out = Environment.GetEnvironmentVariable("BCAUTOTEST_OUT");
      Phase = Environment.GetEnvironmentVariable("BCAUTOTEST_PHASE") ?? "E";
      if (string.IsNullOrEmpty(Out))
      {
        Logger.LogInfo("BCAutoTestEU is inert: BCAUTOTEST_OUT is not set.");
        return;
      }
      Directory.CreateDirectory(Out);
      new Harmony("wubarrk.bcautotest.eu").PatchAll(typeof(Plugin).Assembly);
      StartCoroutine(Main());
    }

    // ------------------------------------------------------------------------------------------ logging and results
    internal static void Log(string s)
    {
      Debug.Log("[BCAutoTestEU] " + s);
      try { File.AppendAllText(Path.Combine(Out, $"driver-{Phase}.log"), $"[{Time.realtimeSinceStartup.ToString("0.0", IC)}] {s}\n"); } catch { }
    }
    // PASS / FAIL / NOT ASSESSED / INFO, each with its reason and denominator.
    static void Result(string verdict, string name, string detail)
    {
      if (verdict == "PASS") pass++; else if (verdict == "FAIL") fail++; else if (verdict == "NOT ASSESSED") notAssessed++;
      results.Add($"{verdict}\t{name}\t{detail}");
      Log($"RESULT {verdict}\t{name}\t{detail}");
      try { File.WriteAllText(Path.Combine(Out, $"results-{Phase}.tsv"), string.Join("\n", results) + "\n"); } catch { }
    }
    static void Check(bool ok, string name, string detail) => Result(ok ? "PASS" : "FAIL", name, detail);
    internal static void OnConsole(string text) { lock (ConsoleLines) ConsoleLines.Add(System.Text.RegularExpressions.Regex.Replace(text, "<.*?>", "")); }
    static int Mark() { lock (ConsoleLines) return ConsoleLines.Count; }
    static List<string> Since(int mark) { lock (ConsoleLines) return ConsoleLines.Skip(mark).ToList(); }
    static void Cmd(string text) { Log("> " + text); Console.instance.TryRunCommand(text, false, true); }

    static IEnumerator Wait(Func<bool> cond, float timeout, string what)
    {
      float start = Time.realtimeSinceStartup;
      while (true)
      {
        bool ok = false;
        try { ok = cond(); } catch { }
        if (ok) yield break;
        if (Time.realtimeSinceStartup - start > timeout)
        {
          Result("FAIL", "wait", $"timed out after {timeout} s waiting for {what}");
          aborted = true;
          yield break;
        }
        yield return null;
      }
    }

    // ------------------------------------------------------------------------------------------ Better Continents (reflection: this driver has no reference to it)
    static readonly Type bcType = AccessTools.TypeByName("BetterContinents.BetterContinents");
    static readonly Type apiType = AccessTools.TypeByName("BetterContinents.BiomeApi");
    static T BcConfig<T>(string field) => (T)AccessTools.Field(bcType, field).GetValue(null);
    static bool Covers(string name, float x, float z) => (bool)AccessTools.Method(apiType, "CoversBiome", new[] { typeof(string), typeof(float), typeof(float) }).Invoke(null, new object[] { name, x, z });
    static float Edge(string name, float x, float z) => (float)AccessTools.Method(apiType, "EdgeDistance", new[] { typeof(string), typeof(float), typeof(float) }).Invoke(null, new object[] { name, x, z });
    static float H(float x, float z) => WorldGenerator.instance.GetHeight(x, z);

    // ------------------------------------------------------------------------------------------ worlds
    static string WorldFolder(string name) => Path.Combine(Utils.GetSaveDataPath(FileHelpers.FileSource.Local), "worlds_local", name);

    // A new Better Continents world made From Config through the New World screen, its maps from `maps` (the Directory setting, put back after).
    static IEnumerator CreateWorld(string name, string maps)
    {
      var fs = FejdStartup.instance;
      fs.ShowStartGame();
      yield return new WaitForSecondsRealtime(1.5f);
      fs.OnWorldNew();
      yield return new WaitForSecondsRealtime(2f);
      var preset = BcConfig<BepInEx.Configuration.ConfigEntry<string>>("ConfigSelectedPreset");
      var directory = BcConfig<BepInEx.Configuration.ConfigEntry<string>>("ConfigMapSourceDir");
      string oldPreset = preset.Value, oldDirectory = directory.Value;
      var file = Path.Combine(WorldFolder(name), "BetterContinents");
      try
      {
        preset.Value = "From Config";
        directory.Value = maps;
        fs.m_newWorldName.text = name;
        fs.m_newWorldSeed.text = "EUTest01";
        Log($"making {name} From Config with the maps of {maps}");
        fs.OnNewWorldDone(true);
      }
      finally { preset.Value = oldPreset; directory.Value = oldDirectory; }
      yield return Wait(() => File.Exists(file), 900, $"the settings file of {name}");
    }

    static bool StartWorld(string name)
    {
      try
      {
        var profile = new PlayerProfile(Character, FileHelpers.FileSource.Local);
        if (!profile.Load()) { profile = new PlayerProfile(Character, FileHelpers.FileSource.Local); profile.SetName("Autotest"); }
        profile.m_firstSpawn = false;
        profile.Save();
        Game.SetProfile(profile.GetFilename(), profile.m_fileSource);
        SaveSystem.ClearWorldListCache(true);
        if (!SaveSystem.TryGetSaveByName(name, SaveDataType.World, out var save) || save.IsDeleted)
        {
          Result("FAIL", "load " + name, "the world is not in the save folder");
          return false;
        }
        var world = global::World.LoadWorld(save);
        if (world.m_dataError != global::World.SaveDataError.None)
        {
          Result("FAIL", "load " + name, "data error " + world.m_dataError);
          return false;
        }
        FejdStartup.instance.m_world = world;
        ZNet.m_onlineBackend = OnlineBackendType.Steamworks;
        ZNet.SetServer(true, false, false, world.m_name, "", world);
        ZNet.ResetServerHost();
        FejdStartup.instance.LoadMainScene();
        return true;
      }
      catch (Exception e)
      {
        Result("FAIL", "load " + name, e.ToString());
        return false;
      }
    }

    static IEnumerator InWorld(string what)
    {
      yield return Wait(() => Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting(), 600, what + " loaded with the player spawned");
      if (aborted) yield break;
      yield return new WaitForSecondsRealtime(8f);
      var p = Player.m_localPlayer;
      p.SetGodMode(true);
      p.SetGhostMode(true);
      if (!Terminal.m_cheat) Cmd("devcommands");
    }

    static IEnumerator Teleport(float x, float z, string label)
    {
      var p = Player.m_localPlayer;
      float y = Mathf.Max(H(x, z), ZoneSystem.instance.m_waterLevel) + 2f;
      p.TeleportTo(new Vector3(x, y, z), p.transform.rotation, true);
      yield return null;
      yield return Wait(() => !p.IsTeleporting(), 240, "teleport to " + label);
      yield return Wait(() => ZoneSystem.instance.IsActiveAreaLoaded(), 240, "zones around " + label);
      yield return new WaitForSecondsRealtime(4f);
    }

    static IEnumerator LogOut()
    {
      Game.instance.Logout(true, true);
      yield return Wait(() => FejdStartup.instance != null && Player.m_localPlayer == null, 300, "the main menu after logout");
      yield return new WaitForSecondsRealtime(5f);
    }

    // ------------------------------------------------------------------------------------------ main
    IEnumerator Main()
    {
      Log($"BCAutoTestEU phase {Phase}; results in {Out}");
      yield return Wait(() => FejdStartup.instance != null, 300, "the main menu");
      if (!aborted)
      {
        yield return new WaitForSecondsRealtime(4f);
        if (Phase == "E") yield return StartCoroutine(PhaseE());
        else if (Phase == "U1") yield return StartCoroutine(PhaseU1());
        else if (Phase == "U2") yield return StartCoroutine(PhaseU2());
        else if (Phase == "U3") yield return StartCoroutine(PhaseU3());
        else if (Phase == "U") Result("NOT ASSESSED", "U", "phase U is three game starts: run U1 (without BiomeUpgrade), U2 and U3 (with it); see README.md of this folder");
        else Result("FAIL", "phase", "unknown phase " + Phase);
      }
      Log($"DONE phase {Phase}: {pass} pass, {fail} fail, {notAssessed} not assessed{(aborted ? " (aborted)" : "")}");
      File.WriteAllText(Path.Combine(Out, $"done-{Phase}.txt"), $"{pass} pass, {fail} fail, {notAssessed} not assessed{(aborted ? ", aborted" : "")}\n");
      yield return new WaitForSecondsRealtime(2f);
      Application.Quit();
    }

    // The sample's wedges (tools/sample-wastes/make_sample.py): from 0.77 of the radius (7700 m) out, +-30 degrees around west and east. Points well inside, and well outside.
    static IEnumerable<Vector2> WedgePoints(System.Random rng, int n)
    {
      for (int i = 0; i < n; i++)
      {
        float r = 8200f + (float)rng.NextDouble() * 1100f, a = ((float)rng.NextDouble() - 0.5f) * 50f * Mathf.Deg2Rad;
        float sign = rng.Next(2) == 0 ? -1f : 1f;
        yield return new Vector2(sign * r * Mathf.Cos(a), r * Mathf.Sin(a));
      }
    }
    static IEnumerable<Vector2> OutsidePoints(System.Random rng, int n)
    {
      for (int i = 0; i < n; i++)
      {
        float r = (float)rng.NextDouble() * 6800f, a = (float)rng.NextDouble() * Mathf.PI * 2f;
        yield return new Vector2(r * Mathf.Cos(a), r * Mathf.Sin(a));
      }
    }

    // ------------------------------------------------------------------------------------------ phase E
    IEnumerator PhaseE()
    {
      var maps = Environment.GetEnvironmentVariable("BCEU_MAPS");
      if (string.IsNullOrEmpty(maps) || !File.Exists(Path.Combine(maps, "biomemap.png")))
      {
        Result("NOT ASSESSED", "E", "BCEU_MAPS does not hold the sample's biomemap.png");
        yield break;
      }
      if (!Enum.TryParse<Heightmap.Biome>("wastes", true, out var parsed) || parsed == Heightmap.Biome.None)
      {
        Result("NOT ASSESSED", "E", "Expand World Data has no biome \"wastes\" in this profile (The Wastes' expand_biomes yaml, Biome data on): nothing to check");
        yield break;
      }
      Wastes = parsed;
      yield return CreateWorld("bceu-e", maps);
      if (aborted || !StartWorld("bceu-e")) yield break;
      yield return InWorld("bceu-e");
      if (aborted) yield break;
      var rng = new System.Random(2026);

      // E1: the biome at the painted points (400 inside the wedges, 400 outside), from the world generator.
      var inside = WedgePoints(rng, 400).ToList();
      var outside = OutsidePoints(rng, 400).ToList();
      int inWastes = inside.Count(p => WorldGenerator.instance.GetBiome(p.x, p.y) == Wastes);
      int outWastes = outside.Count(p => WorldGenerator.instance.GetBiome(p.x, p.y) == Wastes);
      Check(inWastes == inside.Count && outWastes == 0, "E1 biome at the painted points", $"{inWastes} of {inside.Count} points inside the wedges are wastes; {outWastes} of {outside.Count} points inside 6800 m of the centre are");
      int api = inside.Count(p => Covers("wastes", p.x, p.y)) + outside.Count(p => !Covers("wastes", p.x, p.y));
      Check(api == inside.Count + outside.Count, "E1b the API agrees with the generator", $"BiomeApi.CoversBiome right at {api} of {inside.Count + outside.Count} points");

      // E2: the ground there: heights finite, land in the wedges where the world has any.
      var land = inside.Where(p => H(p.x, p.y) > ZoneSystem.instance.m_waterLevel + 1f).ToList();
      int finite = inside.Count(p => { var h = H(p.x, p.y); return !float.IsNaN(h) && !float.IsInfinity(h); });
      Check(finite == inside.Count, "E2 ground: heights are numbers", $"{finite} of {inside.Count}");
      if (land.Count < 20)
        Result("NOT ASSESSED", "E2 ground, E3 weather, E4 vegetation: no land", $"only {land.Count} of {inside.Count} wedge points are above the water; give BCEU_MAPS a heightmap.png with land there");
      else
      {
        int withHeight = land.Count(p => { WorldGenerator.instance.GetBiomeHeight(Wastes, p.x, p.y, out var mask); return true; });
        Result("INFO", "E2 ground", $"{land.Count} of {inside.Count} wedge points are land, GetBiomeHeight answered for {withHeight}");
        var spot = land[0];
        yield return Teleport(spot.x, spot.y, "a wastes spot");
        if (aborted) yield break;
        Check(Heightmap.FindBiome(Player.m_localPlayer.transform.position) == Wastes, "E2 the game puts the player in wastes", $"Heightmap.FindBiome at {spot}");
        // E3 weather: the environment the game picked here is one of the biome's own (expand_environments_wastes.yaml: Wastes_Clear, Wastes_Haze, Wastes_Sandstorm).
        string env = null;
        for (int i = 0; i < 120 && (env == null || !env.StartsWith("Wastes", StringComparison.Ordinal)); i++)
        {
          env = EnvMan.instance.GetCurrentEnvironment()?.m_name;
          yield return new WaitForSecondsRealtime(1f);
        }
        Check(env != null && env.StartsWith("Wastes", StringComparison.Ordinal), "E3 weather", $"the environment after up to 120 s in the wedge: {env ?? "none"}");
        // E4 vegetation: objects of the biome's own prefabs (expand_vegetation_wastes.yaml: wastes_*) in the zones around.
        int wastesObjects = ZDOMan.instance.m_objectsByID.Values.Count(z => z != null && (ZNetScene.instance.GetPrefab(z.GetPrefab())?.name ?? "").StartsWith("wastes_", StringComparison.Ordinal));
        if (wastesObjects == 0) Result("NOT ASSESSED", "E4 vegetation", "no wastes_* object is loaded here (the vegetation yaml may be off: Vegetation data)");
        else Result("PASS", "E4 vegetation", $"{wastesObjects} wastes_* objects are loaded around the player");
      }

      // E5: the locations that belong to the biome stand inside the painted region.
      var instances = ZoneSystem.instance.m_locationInstances.Values.Where(l => l.m_location != null && (l.m_location.m_biome & Wastes) != 0).ToList();
      if (instances.Count == 0)
        Result("NOT ASSESSED", "E5 locations inside the painted region", "this world has no placed location whose biome is wastes (the location yaml may be off: Location data, or the world's locations are not generated yet)");
      else
      {
        int ok = instances.Count(l => WorldGenerator.instance.GetBiome(l.m_position.x, l.m_position.z) == Wastes && Covers("wastes", l.m_position.x, l.m_position.z));
        Check(ok == instances.Count, "E5 locations inside the painted region", $"{ok} of {instances.Count} placed wastes locations stand where the map says wastes");
      }

      // E6: bc regen biome=wastes dry counts, warns, changes nothing.
      int objectsBefore = ZDOMan.instance.m_objectsByID.Count;
      int mark = Mark();
      Cmd("bc regen dry biome=wastes");
      yield return new WaitForSecondsRealtime(20f);
      var lines = Since(mark);
      Check(lines.Any(l => l.Contains("a biome change re-terrains explored land")) && lines.Any(l => l.Contains("dry run")) && lines.Any(l => l.StartsWith("Nothing was changed")) && ZDOMan.instance.m_objectsByID.Count == objectsBefore,
        "E6 bc regen dry biome=wastes", $"warning {lines.Any(l => l.Contains("re-terrains"))}, dry-run lines {lines.Count(l => l.Contains("dry run"))}, objects {objectsBefore} before and {ZDOMan.instance.m_objectsByID.Count} after");

      // E7: the distance falls to 0 across the border (a walk from the middle of the west wedge outwards, 200 m steps).
      var steps = Enumerable.Range(0, 12).Select(i => Edge("wastes", -8850f - 0f, 0f) * 0f + Edge("wastes", -9000f + i * 200f, 0f)).ToList();
      Result("INFO", "E7 EdgeDistance along z = 0 from x = -9000 in steps of 200 m", string.Join(", ", steps.Select(s => s.ToString("0", IC))));
      Check(Edge("wastes", -8850f, 0f) > 500f && Edge("wastes", 0f, 0f) == 0f, "E7 EdgeDistance", $"{Edge("wastes", -8850f, 0f):0} m in the middle of the west wedge, {Edge("wastes", 0f, 0f):0} m in the Meadows");

      // E8: the bridge's proof line and the regions line are in the BepInEx log.
      var log = ReadBepInExLog();
      Check(log.Contains("Bridge: size yes, biome names yes") && log.Contains("Biome regions (world load): wastes"), "E8 the log proves the bridge and the regions", "LogOutput.log holds the bridge's proof line and the regions line");
      yield return LogOut();
    }

    static string ReadBepInExLog()
    {
      try
      {
        var path = Path.Combine(Paths.BepInExRootPath, "LogOutput.log");
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var r = new StreamReader(f))
          return r.ReadToEnd();
      }
      catch (Exception e) { return "unreadable: " + e.Message; }
    }

    // ------------------------------------------------------------------------------------------ phase U (three sessions, three game starts)
    // The world must be PLAIN when BiomeUpgrade first meets it. BiomeUpgrade labels a world that was never saved and meets a registered biome rule `Native` ("created with the biome",
    // LifecyclePatches.Prepare), and `biomeupgrade confirm` then refuses ("nothing to upgrade"). The core has no switch that turns the service off (its only setting is `Verbose log`), so the one
    // real way to make a plain world is a session without the BiomeUpgrade plugin:
    //   U1  BiomeUpgrade NOT loaded (The Wastes, Expand World Data with Biome data on and World data OFF are): create the world from the plain map, explore, record, save, quit.
    //   U2  BiomeUpgrade loaded, the same saved world: it must be mode Off and unchanged; `bc upgrade map` (dry run, then confirm), `biomeupgrade` (dry run), `biomeupgrade confirm <pin>`
    //       (with `force` only if the dry run flags a boss or vegvisir in the region, the documented route), save, quit.
    //   U3  the game started again (a real restart), the same world: mode Upgraded; explored ground, the points outside the region, and the streams and rivers are exactly as in U1;
    //       the biome is in the ungenerated ground of the region (clear of the pin), and nowhere else.
    static int HashRivers()
    {
      unchecked
      {
        int h = 17;
        var generator = WorldGenerator.instance;
        foreach (var field in new[] { "m_rivers", "m_streams" })
        {
          var list = AccessTools.Field(typeof(WorldGenerator), field).GetValue(generator) as IEnumerable;
          if (list == null) continue;
          foreach (var river in list)
            foreach (var f in river.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
              var v = f.GetValue(river);
              h = h * 31 + (v is Vector2 v2 ? v2.x.GetHashCode() * 7 + v2.y.GetHashCode() : v == null ? 0 : v.GetHashCode());
            }
        }
        return h;
      }
    }

    const string UWorld = "bceu-u";
    static Type BuApi => AccessTools.TypeByName("BiomeUpgrade.Game.Api");
    // BiomeUpgrade's running mode ("Off", "Native", "Upgraded"), or null when the plugin is not loaded.
    static string BuMode() { var t = BuApi; return t == null ? null : AccessTools.Property(t, "Mode")?.GetValue(null, null)?.ToString(); }
    // 0.11.0: the core is part of Better Continents (one assembly), so "without BiomeUpgrade" is now "no relabel rule": the built-in Wastes rule switched off in BetterContinents.cfg
    // ([13 BetterContinents.BiomeUpgrade] Built-in Wastes Rule = false, tools/bc-cfg of the lab) and no mod that registered its own. A world made then is plain (mode Off).
    static bool? BuiltinRuleOn() => (AccessTools.Field(AccessTools.TypeByName("BiomeUpgrade.Game.BuiltinRules"), "Enabled")?.GetValue(null) as BepInEx.Configuration.ConfigEntry<bool>)?.Value;
    static int BuRuleCount() => (AccessTools.Property(AccessTools.TypeByName("BiomeUpgrade.Game.Runtime"), "Rules")?.GetValue(null, null) as Array)?.Length ?? -1;
    // The live overlay's region (BetterContinents.BiomeOverlayStore.Current.Contains), null when there is none.
    static bool? InOverlay(float x, float z)
    {
      var store = AccessTools.TypeByName("BetterContinents.BiomeOverlayStore");
      var overlay = AccessTools.Property(store, "Current")?.GetValue(null, null);
      if (overlay == null) return null;
      return (bool?)AccessTools.Method(overlay.GetType(), "Contains", new[] { typeof(float), typeof(float) })?.Invoke(overlay, new object[] { x, z });
    }

    // What U1 recorded and U2 / U3 compare against. One line per item: G x y (a generated zone), P x z height biome (a point in a generated zone), O x z height biome (a point 0 to 6800 m from the
    // centre, outside the painted region by 900 m or more, in any zone), H hash (streams and rivers). Floats in round-trip form: the comparison is exact.
    sealed class Record
    {
      public List<Vector2> Explored = new List<Vector2>(), Outside = new List<Vector2>();
      public List<float> ExploredH = new List<float>(), OutsideH = new List<float>();
      public List<int> ExploredB = new List<int>(), OutsideB = new List<int>();
      public List<Vector2> Zones = new List<Vector2>();
      public int Rivers;
    }
    static string F(float v) => v.ToString("R", IC);
    static void WriteRecord(string path, Record r)
    {
      var sb = new StringBuilder();
      foreach (var z in r.Zones) sb.Append($"G {z.x.ToString(IC)} {z.y.ToString(IC)}\n");
      for (int i = 0; i < r.Explored.Count; i++) sb.Append($"P {F(r.Explored[i].x)} {F(r.Explored[i].y)} {F(r.ExploredH[i])} {r.ExploredB[i]}\n");
      for (int i = 0; i < r.Outside.Count; i++) sb.Append($"O {F(r.Outside[i].x)} {F(r.Outside[i].y)} {F(r.OutsideH[i])} {r.OutsideB[i]}\n");
      sb.Append($"H {r.Rivers}\n");
      File.WriteAllText(path, sb.ToString());
    }
    static Record ReadRecord(string path)
    {
      var r = new Record();
      foreach (var line in File.ReadAllLines(path))
      {
        var w = line.Split(' ');
        if (w[0] == "G") r.Zones.Add(new Vector2(float.Parse(w[1], IC), float.Parse(w[2], IC)));
        else if (w[0] == "P") { r.Explored.Add(new Vector2(float.Parse(w[1], IC), float.Parse(w[2], IC))); r.ExploredH.Add(float.Parse(w[3], IC)); r.ExploredB.Add(int.Parse(w[4], IC)); }
        else if (w[0] == "O") { r.Outside.Add(new Vector2(float.Parse(w[1], IC), float.Parse(w[2], IC))); r.OutsideH.Add(float.Parse(w[3], IC)); r.OutsideB.Add(int.Parse(w[4], IC)); }
        else if (w[0] == "H") r.Rivers = int.Parse(w[1], IC);
      }
      return r;
    }

    // Preconditions shared by U1, U2 and U3: the maps, the biome in Expand World Data, and (U2, U3) the record of U1.
    bool UInputs(string phase, bool needRecord, out Record record, out string maps, out string plain)
    {
      record = null;
      maps = Environment.GetEnvironmentVariable("BCEU_MAPS");
      plain = Environment.GetEnvironmentVariable("BCEU_MAPS_PLAIN");
      if (phase == "U1" && (string.IsNullOrEmpty(plain) || !File.Exists(Path.Combine(plain, "biomemap.png"))))
      { Result("NOT ASSESSED", phase, "BCEU_MAPS_PLAIN (the sample's picture with the wastes painted as Mistlands) is needed"); return false; }
      if (phase == "U2" && (string.IsNullOrEmpty(maps) || !File.Exists(Path.Combine(maps, "biomemap.png"))))
      { Result("NOT ASSESSED", phase, "BCEU_MAPS (the sample's picture with the wastes) is needed"); return false; }
      if (!Enum.TryParse<Heightmap.Biome>("wastes", true, out var parsed) || parsed == Heightmap.Biome.None)
      { Result("NOT ASSESSED", phase, "Expand World Data has no biome \"wastes\" in this profile (The Wastes' expand_biomes yaml, Biome data on)"); return false; }
      Wastes = parsed;
      if (needRecord)
      {
        var path = Environment.GetEnvironmentVariable("BCEU_RECORD");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) { Result("NOT ASSESSED", phase, "BCEU_RECORD (the u-record.txt that session U1 wrote) is needed"); return false; }
        record = ReadRecord(path);
        if (record.Explored.Count == 0) { Result("NOT ASSESSED", phase, "the record of U1 holds no points"); return false; }
      }
      return true;
    }

    // The first number after a label in the plan's text ("  new biome region: 21389 zones, about ..."); -1 when the line is not there.
    static int ReportNumber(List<string> lines, string label)
    {
      foreach (var line in lines)
      {
        int at = line.IndexOf(label, StringComparison.Ordinal);
        if (at < 0) continue;
        var rest = line.Substring(at + label.Length).TrimStart();
        int end = 0;
        while (end < rest.Length && char.IsDigit(rest[end])) end++;
        if (end > 0 && int.TryParse(rest.Substring(0, end), out var n)) return n;
      }
      return -1;
    }

    static bool NoStateFile() => !Directory.Exists(WorldFolder(UWorld)) || !Directory.GetFiles(WorldFolder(UWorld)).Any(f => Path.GetFileName(f).IndexOf("Upgrade", StringComparison.OrdinalIgnoreCase) >= 0);

    // ---- U1: a plain world, made without BiomeUpgrade
    IEnumerator PhaseU1()
    {
      if (!UInputs("U1", false, out _, out _, out var plain)) yield break;
      if (BuApi == null) { Result("FAIL", "U1 the premise: the upgrade core is part of Better Continents", "BiomeUpgrade.Game.Api is not in this session: this is not Better Continents 0.11.0"); yield break; }
      if (BuiltinRuleOn() != false || BuRuleCount() > 0)
      {
        Result("FAIL", "U1 the premise: no relabel rule", $"the core would label the new world Native (a rule is registered: built-in rule {(BuiltinRuleOn() == true ? "ON" : "?")}, {BuRuleCount()} rule(s) registered by a mod) and nothing could be upgraded; start U1 with [13 BetterContinents.BiomeUpgrade] Built-in Wastes Rule = false and without a mod that registers its own rule");
        yield break;
      }
      Result("INFO", "U1 the session has the core with no relabel rule", "Built-in Wastes Rule is off and no mod registered a rule; The Wastes and Expand World Data (Biome data) are loaded");
      yield return CreateWorld(UWorld, plain);
      if (aborted || !StartWorld(UWorld)) yield break;
      yield return InWorld(UWorld);
      if (aborted) yield break;
      var rng = new System.Random(77);

      // explore: some zones inside the wedges, some outside (each teleport loads the ground around the spot)
      var spots = WedgePoints(rng, 3).Concat(OutsidePoints(rng, 3)).ToList();
      foreach (var s in spots)
      {
        yield return Teleport(s.x, s.y, "an exploration spot");
        if (aborted) yield break;
      }
      var generated = new HashSet<Vector2s>(ZoneSystem.instance.m_generatedZones);
      var rec = new Record();
      for (int i = 0; i < 60000 && rec.Explored.Count < 2000; i++)
      {
        float r = (float)rng.NextDouble() * 10000f, a = (float)rng.NextDouble() * Mathf.PI * 2f;
        var p = new Vector2(r * Mathf.Cos(a), r * Mathf.Sin(a));
        if (generated.Contains(ZoneSystem.GetZone(new Vector3(p.x, 0f, p.y)))) rec.Explored.Add(p);
      }
      foreach (var p in OutsidePoints(rng, 1000)) rec.Outside.Add(p);
      foreach (var z in generated) rec.Zones.Add(new Vector2(z.x, z.y));
      foreach (var p in rec.Explored) { rec.ExploredH.Add(H(p.x, p.y)); rec.ExploredB.Add((int)WorldGenerator.instance.GetBiome(p.x, p.y)); }
      foreach (var p in rec.Outside) { rec.OutsideH.Add(H(p.x, p.y)); rec.OutsideB.Add((int)WorldGenerator.instance.GetBiome(p.x, p.y)); }
      rec.Rivers = HashRivers();
      WriteRecord(Path.Combine(Out, "u-record.txt"), rec);
      int wastesNow = rec.ExploredB.Count(b => b == (int)Wastes) + rec.OutsideB.Count(b => b == (int)Wastes);
      Check(wastesNow == 0, "U1 the plain world has no wastes", $"{wastesNow} of {rec.Explored.Count + rec.Outside.Count} recorded points are wastes");
      Result("INFO", "U1 recorded", $"{generated.Count} generated zones, {rec.Explored.Count} points in them, {rec.Outside.Count} points outside the region, rivers/streams hash {rec.Rivers:X8}; record: {Path.Combine(Out, "u-record.txt")}");
      Cmd("save");
      yield return new WaitForSecondsRealtime(10f);
      Check(NoStateFile(), "U1 the world holds no upgrade state", "no file with 'Upgrade' in its name in " + WorldFolder(UWorld));
      yield return LogOut();
    }

    // ---- U2: BiomeUpgrade meets the plain world: mode Off, stage the region, dry run, confirm
    IEnumerator PhaseU2()
    {
      if (!UInputs("U2", true, out var rec, out var maps, out _)) yield break;
      if (BuApi == null) { Result("FAIL", "U2", "BiomeUpgrade.Game.Api is not in this session: this is not Better Continents 0.11.0"); yield break; }
      if (BuiltinRuleOn() != true && BuRuleCount() < 1) { Result("FAIL", "U2 the premise: a relabel rule", "U2 needs the built-in Wastes rule ON (or a mod's rule) so that 'biomeupgrade' has a biome to plan; start U2 with [13 BetterContinents.BiomeUpgrade] Built-in Wastes Rule = true"); yield break; }
      if (!StartWorld(UWorld)) yield break;
      yield return InWorld(UWorld);
      if (aborted) yield break;
      string mode = BuMode();
      Check(mode == "Off", "U2 the core meets the plain world as Off, not Native", $"running mode {mode} (a world never saved with a rule registered would be Native; this one was saved without one)");
      int dh = 0, db = 0;
      for (int i = 0; i < rec.Explored.Count; i++) { if (H(rec.Explored[i].x, rec.Explored[i].y) != rec.ExploredH[i]) dh++; if ((int)WorldGenerator.instance.GetBiome(rec.Explored[i].x, rec.Explored[i].y) != rec.ExploredB[i]) db++; }
      for (int i = 0; i < rec.Outside.Count; i++) { if (H(rec.Outside[i].x, rec.Outside[i].y) != rec.OutsideH[i]) dh++; if ((int)WorldGenerator.instance.GetBiome(rec.Outside[i].x, rec.Outside[i].y) != rec.OutsideB[i]) db++; }
      Check(dh == 0 && db == 0 && HashRivers() == rec.Rivers, "U2 the service with no state changes nothing", $"{dh} heights and {db} biomes differ at {rec.Explored.Count + rec.Outside.Count} points; rivers/streams hash {HashRivers():X8} against {rec.Rivers:X8}");

      string picture = Path.Combine(maps, "biomemap.png");
      int mark = Mark();
      Cmd($"bc upgrade map {picture} biome=wastes");
      yield return new WaitForSecondsRealtime(15f);
      var dry = Since(mark);
      Check(dry.Any(l => l.Contains("paints wastes on")) && !dry.Any(l => l.Contains("staged in")), "U2 bc upgrade map (dry run) says what it would paint and writes nothing", string.Join(" | ", dry.Take(3)));
      mark = Mark();
      Cmd($"bc upgrade map {picture} biome=wastes confirm");
      yield return new WaitForSecondsRealtime(20f);
      Check(Since(mark).Any(l => l.Contains("staged in")), "U2 bc upgrade map confirm stages the region", string.Join(" | ", Since(mark).Take(3)));

      mark = Mark();
      Cmd("biomeupgrade");
      yield return Wait(() => Since(mark).Any(l => l.Contains("RESULT")), 180, "the dry run's report");
      if (aborted) yield break;
      var plan = Since(mark);
      Check(plan.Any(l => l.Contains("running mode is Off")) && plan.Any(l => l.Contains("RESULT dry run complete")) && !plan.Any(l => l.Contains("mode Native")), "U2 biomeupgrade dry run: mode Off, plan complete, nothing written", string.Join(" | ", plan.Take(14)));
      // The dry run must SEE the region: the lab found U2 passing with "new biome region: 0 zones" (the staged overlay was not live), and U3 then failing. A region of 0 zones, or none of
      // the explored wedge zones inside it, is a FAIL here.
      int regionZones = ReportNumber(plan, "new biome region:"), exploredInRegion = ReportNumber(plan, "generated zones inside the region:");
      Check(regionZones > 0, "U2 the dry run sees the new biome's region", $"'new biome region: {regionZones} zones' (0 means the planner did not see the overlay, so the pin would protect nothing)");
      Check(exploredInRegion > 0, "U2 the dry run sees explored zones inside the region", $"'generated zones inside the region: {exploredInRegion}' (U1 explored zones inside the wedges)");
      bool bossesFlagged = plan.Any(l => l.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0 && l.IndexOf("vegvisir", StringComparison.OrdinalIgnoreCase) >= 0 && l.IndexOf("flagged", StringComparison.OrdinalIgnoreCase) >= 0);

      string pin = Environment.GetEnvironmentVariable("BCEU_PIN") ?? "b";
      mark = Mark();
      Cmd("biomeupgrade confirm " + pin);
      yield return Wait(() => Since(mark).Any(l => l.Contains("RESULT DONE") || l.Contains("REFUSED") || l.Contains("ABORTED") || l.Contains("RESULT FAIL")), 240, "the confirm's answer");
      if (aborted) yield break;
      var confirm = Since(mark);
      if (confirm.Any(l => l.Contains("REFUSED") && l.Contains("boss/vegvisir")))
      {
        // the documented route (UpgradeCommand.cs: "Add the word 'force' to remove them anyway"): the refusal is the expected answer when a boss location sits in the region
        Result("INFO", "U2 confirm without force is refused for bosses in the region (as documented)", string.Join(" | ", confirm.Where(l => l.Contains("REFUSED")).Take(2)));
        mark = Mark();
        Cmd("biomeupgrade confirm " + pin + " force");
        yield return Wait(() => Since(mark).Any(l => l.Contains("RESULT DONE") || l.Contains("REFUSED") || l.Contains("ABORTED") || l.Contains("RESULT FAIL")), 240, "the forced confirm's answer");
        if (aborted) yield break;
        confirm = Since(mark);
      }
      Check(confirm.Any(l => l.Contains("RESULT DONE") && l.IndexOf("restart", StringComparison.OrdinalIgnoreCase) >= 0), "U2 biomeupgrade confirm " + pin + ": done, asks for a restart", string.Join(" | ", confirm.Take(8)));
      var backups = Path.Combine(Utils.GetSaveDataPath(FileHelpers.FileSource.Local), "BiomeUpgradeBackups");
      Check(Directory.Exists(backups) && (Directory.GetFiles(backups, UWorld + "_*", SearchOption.TopDirectoryOnly).Length + Directory.GetDirectories(backups, UWorld + "_*").Length) > 0, "U2 a backup exists before the change", "BiomeUpgradeBackups/" + UWorld + "_*");
      Result("INFO", "U2 bosses flagged in the dry run", bossesFlagged ? "yes (force was needed)" : "no (force was not needed)");
      Cmd("save");
      yield return new WaitForSecondsRealtime(10f);
      yield return LogOut();
    }

    // ---- U3: after a real restart
    IEnumerator PhaseU3()
    {
      if (!UInputs("U3", true, out var rec, out _, out _)) yield break;
      if (BuApi == null) { Result("FAIL", "U3", "BiomeUpgrade.Game.Api is not in this session: this is not Better Continents 0.11.0"); yield break; }
      if (!StartWorld(UWorld)) yield break;
      yield return InWorld(UWorld);
      if (aborted) yield break;
      string mode = BuMode();
      Check(mode == "Upgraded", "U3 the restarted world runs Upgraded", "running mode " + mode);
      // Where is the region NOW? U1 recorded its "outside" points before any region existed (by the sample's wedge geometry, 900 m clear of it), so what is outside is decided here,
      // against the live overlay itself, for every recorded point: a point the overlay holds is "in the region", the rest is outside it.
      bool? any = rec.Explored.Count > 0 ? InOverlay(rec.Explored[0].x, rec.Explored[0].y) : null;
      if (any == null) { Result("FAIL", "U3 the overlay is live after the restart", "BiomeOverlayStore.Current is empty: the staged overlay was not loaded when the world started"); yield break; }
      var all = rec.Explored.Select((p, i) => (p, rec.ExploredH[i], rec.ExploredB[i], true)).Concat(rec.Outside.Select((p, i) => (p, rec.OutsideH[i], rec.OutsideB[i], false))).ToList();
      int inRegionExplored = 0, inRegionOutside = 0, hExplored = 0, bExplored = 0, hOut = 0, bOut = 0, wastesInRegionPinned = 0;
      foreach (var (p, h, b, explored) in all)
      {
        bool inside = InOverlay(p.x, p.y) == true;
        bool changedH = H(p.x, p.y) != h, changedB = (int)WorldGenerator.instance.GetBiome(p.x, p.y) != b;
        if (explored) { if (inside) inRegionExplored++; if (changedH) hExplored++; if (changedB) bExplored++; }
        else if (inside) { inRegionOutside++; }   // an 'outside' point of U1 that the region holds after all: not judged as outside
        else { if (changedH) hOut++; if (changedB) bOut++; }
        if (explored && inside && WorldGenerator.instance.GetBiome(p.x, p.y) == Wastes) wastesInRegionPinned++;
      }
      Check(hExplored == 0 && bExplored == 0, "U3 explored ground is unchanged", $"{hExplored} heights and {bExplored} biomes differ at {rec.Explored.Count} points in generated zones ({inRegionExplored} of them inside the region: the pin must hold them)");
      if (inRegionExplored == 0) Result("NOT ASSESSED", "U3 the pin held explored ground inside the region", "no recorded explored point lies inside the live overlay's region, so the pin was not exercised");
      else Check(wastesInRegionPinned == 0, "U3 the pin held explored ground inside the region", $"{wastesInRegionPinned} of {inRegionExplored} explored points inside the region are wastes");
      int outsideCount = rec.Outside.Count - inRegionOutside + (rec.Explored.Count - inRegionExplored);
      Check(hOut == 0 && bOut == 0, "U3 the ground outside the live region is unchanged", $"{hOut} heights and {bOut} biomes differ at {outsideCount} points the overlay does not hold ({inRegionOutside} of U1's {rec.Outside.Count} 'outside' points turned out to be inside it and are not counted)");
      Check(HashRivers() == rec.Rivers, "U3 streams and rivers are unchanged", $"hash {HashRivers():X8} against {rec.Rivers:X8}");
      var now = ZoneSystem.instance.m_generatedZones;
      int lost = rec.Zones.Count(z => !now.Contains(new Vector2s((int)z.x, (int)z.y)));
      Check(lost == 0, "U3 no generated zone was lost", $"{lost} of {rec.Zones.Count} zones missing");
      // the biome in the ungenerated ground of the region, clear of the pin (pin b holds the generated zones and 2 zones of padding; pin a holds everything inside the farthest explored radius, plus the padding)
      string pin = Environment.GetEnvironmentVariable("BCEU_PIN") ?? "b";
      var gen = now.ToList();
      float maxRadius = gen.Count == 0 ? 0f : gen.Max(z => Mathf.Sqrt((float)(z.x * z.x + z.y * z.y))) * 64f;
      var rng = new System.Random(4242);
      var fresh = new List<Vector2>();
      foreach (var p in WedgePoints(rng, 8000))
      {
        if (fresh.Count >= 500) break;
        var z = ZoneSystem.GetZone(new Vector3(p.x, 0f, p.y));
        bool clear = pin == "a" ? p.magnitude > maxRadius + 5f * 64f : !gen.Any(g => Mathf.Abs(g.x - z.x) < 4 && Mathf.Abs(g.y - z.y) < 4);
        if (clear) fresh.Add(p);
      }
      int nowWastes = fresh.Count(p => WorldGenerator.instance.GetBiome(p.x, p.y) == Wastes);
      if (fresh.Count < 50) Result("NOT ASSESSED", "U3 the biome in ungenerated ground of the region", $"only {fresh.Count} of 8000 wedge points are clear of the pin {pin}");
      else Check(nowWastes == fresh.Count, "U3 the biome is in the ungenerated ground of the region", $"{nowWastes} of {fresh.Count} wedge points clear of pin {pin} are wastes (of which {fresh.Count(p => H(p.x, p.y) > ZoneSystem.instance.m_waterLevel)} on land)");
      int wastesElsewhere = all.Count(t => InOverlay(t.p.x, t.p.y) != true && WorldGenerator.instance.GetBiome(t.p.x, t.p.y) == Wastes);
      Check(wastesElsewhere == 0, "U3 the biome is nowhere else", $"{wastesElsewhere} of {outsideCount} recorded points outside the live region are wastes");
      int apiFalse = rec.Explored.Count(p => !Covers("wastes", p.x, p.y));
      Result("INFO", "U3 the API in explored ground", $"CoversBiome is false at {apiFalse} of {rec.Explored.Count} explored points (the pin keeps them legacy)");
      yield return LogOut();
    }
  }

  [HarmonyPatch(typeof(Terminal), nameof(Terminal.AddString), new[] { typeof(string) })]
  internal static class AddStringPatch
  {
    private static void Postfix(string text) => Plugin.OnConsole(text);
  }
}
