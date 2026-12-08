// Added by Wubarrk on 2026-12-06 for the in-game test of the pole shader swap by region (0.11.2).
// SPDX-License-Identifier: MIT
//
// The phases. Better Continents is referenced directly (publicized), so every name here is checked by the compiler.
//   A  boot: the plugin and its version, the swap's switch
//   N  a new world From Config from BCSA_MAPS (the New World screen's own code, as tools/bc-autotest-eu does), then into it
//   S  the swap: by region is wanted, the one-time patch finishes, three sets of copies are loaded and supported on this graphics device
//   P  each place of BCSA_POINTS: the region asked, what the renderers and the ground near the player draw with, screenshots, frame times
//   O  the switch off: nothing holds a copy, every renderer has its own materials; the same places photographed with the game's shaders; on again
//   L  logout: back in the menu nothing holds a copy
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BetterContinents;
using UnityEngine;
using BC = BetterContinents.BetterContinents;

namespace BCShaderAutoTest
{
    public partial class AutoTest
    {
        sealed class Place
        {
            public string Name;
            public float X, Z;
            public PoleShaderRegions.Look Expect;
            public bool Border;   // "border": a place where two regions meet on dry land: nothing is expected of it; it is counted and photographed from above
        }

        static List<Place> Places()
        {
            var list = new List<Place>();
            foreach (var part in (Environment.GetEnvironmentVariable("BCSA_POINTS") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var c = part.Split(',');
                if (c.Length < 4 || !float.TryParse(c[1], System.Globalization.NumberStyles.Float, IC, out float x) || !float.TryParse(c[2], System.Globalization.NumberStyles.Float, IC, out float z))
                {
                    Log("BCSA_POINTS: cannot read \"" + part + "\"");
                    continue;
                }
                string e = c[3].Trim().ToLowerInvariant();
                list.Add(new Place { Name = c[0].Trim(), X = x, Z = z, Border = e == "border", Expect = e == "deep" ? PoleShaderRegions.Look.Deep : e == "ash" ? PoleShaderRegions.Look.Ash : PoleShaderRegions.Look.None });
            }
            return list;
        }

        // ------------------------------------------------------------------------------------------ A

        IEnumerator PhaseA()
        {
            const string guid = "BetterContinents";
            bool loaded = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(guid);
            string got = loaded ? BepInEx.Bootstrap.Chainloader.PluginInfos[guid].Metadata.Version.ToString() : "";
            Check(loaded, "plugin loaded", loaded ? guid + " " + got : "not in Chainloader.PluginInfos");
            string want = Environment.GetEnvironmentVariable("BCSA_VERSION");
            if (loaded && !string.IsNullOrEmpty(want))
                Check(got == want, "the version under test is the one built", $"loaded {got}, wanted {want}");
            Result("INFO", "graphics device", $"{SystemInfo.graphicsDeviceType} ({SystemInfo.graphicsDeviceVersion}) on {SystemInfo.graphicsDeviceName}; {Screen.width} x {Screen.height}");
            if (MakeOnly)
            {
                Result("INFO", "mode", $"make the world \"{WorldName}\" with the seed \"{WorldSeed}\" and quit from the menu; the world is not entered and no shader check runs");
                Result("INFO", "plugins loaded", string.Join(", ", BepInEx.Bootstrap.Chainloader.PluginInfos.Values.Select(i => i.Metadata.Name + " " + i.Metadata.Version).OrderBy(n => n)));
                yield break;
            }
            Check(PoleShaderSwap.Enabled != null && PoleShaderSwap.Enabled.Value, "'Pole Shader Swap (experimental)' is on in this profile", PoleShaderSwap.Enabled == null ? "the setting is not bound" : "value " + PoleShaderSwap.Enabled.Value);
            Check(PoleFixes.RegionsEnabled == null || PoleFixes.RegionsEnabled.Value, "'Pole Shader Regions' is on (its default)", PoleFixes.RegionsEnabled == null ? "not bound (taken as on)" : "value " + PoleFixes.RegionsEnabled.Value);
            yield break;
        }

        // ------------------------------------------------------------------------------------------ N

        static string WorldFolder(string name) => Path.Combine(Utils.GetSaveDataPath(FileHelpers.FileSource.Local), "worlds_local", name);

        IEnumerator PhaseN()
        {
            inWorld = false;
            string maps = Environment.GetEnvironmentVariable("BCSA_MAPS");
            if (string.IsNullOrEmpty(maps) || !Directory.Exists(maps))
            {
                Result("FAIL", "the folder of maps", "BCSA_MAPS is not a folder: " + maps);
                yield break;
            }
            Result("INFO", "the folder of maps", maps + ": " + string.Join(", ", Directory.GetFiles(maps).Select(Path.GetFileName)));

            // The New World screen's own code, with the Directory setting pointed at the maps while the world is made.
            var fs = FejdStartup.instance;
            fs.ShowStartGame();
            yield return Sec(1.5f);
            fs.OnWorldNew();
            yield return Sec(2f);
            // For the README (schema v4): the game's New World screen with Better Continents' box in it.
            yield return ShotUi("n-new-world");
            string oldPreset = BC.ConfigSelectedPreset.Value, oldDirectory = BC.ConfigMapSourceDir.Value;
            string file = Path.Combine(WorldFolder(WorldName), "BetterContinents");
            float t0 = Time.realtimeSinceStartup;
            try
            {
                BC.ConfigSelectedPreset.Value = "From Config";
                BC.ConfigMapSourceDir.Value = maps;
                fs.m_newWorldName.text = WorldName;
                fs.m_newWorldSeed.text = WorldSeed;
                Log($"making {WorldName} From Config with the maps of {maps}");
                fs.OnNewWorldDone(true);
            }
            finally { BC.ConfigSelectedPreset.Value = oldPreset; BC.ConfigMapSourceDir.Value = oldDirectory; }
            yield return WaitFor(() => File.Exists(file), 900f);
            Check(waitOk, "the new world's Better Continents settings are written", waitOk ? $"{file} after {Time.realtimeSinceStartup - t0:0} s ({new FileInfo(file).Length:N0} bytes)" : "no settings file within 900 s");
            if (!waitOk) yield break;
            yield return Sec(2f);

            if (MakeOnly)
            {
                // The world as the New World screen left it: its metadata and Better Continents' settings, no database. Nothing loads it here.
                string folder = WorldFolder(WorldName);
                var made = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
                Result("INFO", "the world's folder", folder + ": " + string.Join(", ", made.Select(f => f.Substring(folder.Length + 1) + " (" + new FileInfo(f).Length.ToString("N0", IC) + ")")));
                Check(made.Any(f => f.EndsWith(".fwl2", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".fwl", StringComparison.OrdinalIgnoreCase)), "the world's metadata file is written", string.Join(", ", made.Select(Path.GetFileName)));
                Check(!made.Any(f => f.EndsWith(".db2", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".db", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".chunk", StringComparison.OrdinalIgnoreCase)), "the world has no database yet (it was never entered)", made.Length + " file(s)");
                Check(ZNet.instance == null && Player.m_localPlayer == null, "still in the main menu", "no ZNet, no player");
                yield break;
            }

            // Into it without the menus.
            var profile = new PlayerProfile(CharacterFile, FileHelpers.FileSource.Local);
            if (!profile.Load()) { profile = new PlayerProfile(CharacterFile, FileHelpers.FileSource.Local); profile.SetName("Shadertest"); }
            profile.m_firstSpawn = false;
            profile.Save();
            Game.SetProfile(profile.GetFilename(), profile.m_fileSource);
            SaveSystem.ClearWorldListCache(true);
            if (!SaveSystem.TryGetSaveByName(WorldName, SaveDataType.World, out var save) || save.IsDeleted)
            {
                Result("FAIL", "load the world", "the new world is not in the save folder");
                yield break;
            }
            var world = global::World.LoadWorld(save);
            if (world.m_dataError != global::World.SaveDataError.None)
            {
                Result("FAIL", "load the world", "data error " + world.m_dataError);
                yield break;
            }
            FejdStartup.instance.m_world = world;
            ZNet.m_onlineBackend = OnlineBackendType.Steamworks;
            ZNet.SetServer(true, false, false, world.m_name, "", world);
            ZNet.ResetServerHost();
            FejdStartup.instance.LoadMainScene();

            t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting(), 1500f);
            Check(waitOk, "the player is in the new world", waitOk ? $"after {Time.realtimeSinceStartup - t0:0} s" : "no player in a loaded world within 1500 s");
            if (!waitOk) yield break;
            yield return Sec(8f);
            var p = Player.m_localPlayer;
            p.SetGodMode(true);
            p.SetGhostMode(true);
            if (!Terminal.m_cheat) Cmd("devcommands");
            yield return Sec(1f);
            Cmd("tod 0.5");
            // BCSA_WEATHER=natural leaves the weather to the world (to see each region's own); otherwise it is forced clear, for pictures that compare.
            naturalWeather = string.Equals(Environment.GetEnvironmentVariable("BCSA_WEATHER"), "natural", StringComparison.OrdinalIgnoreCase);
            if (naturalWeather) Cmd("resetenv"); else Cmd("env Clear");
            Result("INFO", "weather", naturalWeather ? "left to the world (BCSA_WEATHER=natural): each place's environment is recorded" : "forced to Clear for the pictures: this run says NOTHING about the regions' weather");
            inWorld = true;

            var s = BC.Settings;
            Result("INFO", "the world's settings", $"uses Better Continents {s.EnabledForThisWorld}, version {s.Version}, World Size {s.WorldSize}, Edge Size {s.EdgeSize}, biome map {s.HasBiomeMap}, heat map {s.HasHeatMap} (scale {s.HeatMapScale}), cold map {s.HasColdMap}; layout scale {PoleFixes.LayoutScale(s)}");
            Check(s.EnabledForThisWorld && (s.HasBiomeMap || s.HasHeatMap || s.HasColdMap), "the world has a map that decides the poles (the test's premise)", $"biome map {s.HasBiomeMap}, heat map {s.HasHeatMap}, cold map {s.HasColdMap}");
        }

        // ------------------------------------------------------------------------------------------ I

        /// <summary>BCSA_ISLES ("name,x,z,radius;..."): what the game placed inside each circle of the new world, by kind of location. A record for the map's maker, judged by
        /// no check: how much there is for a player to do on an island.</summary>
        IEnumerator PhaseI()
        {
            string isles = Environment.GetEnvironmentVariable("BCSA_ISLES") ?? "";
            if (isles.Trim().Length == 0 || ZoneSystem.instance == null) yield break;
            yield return WaitFor(() => ZoneSystem.instance.m_locationsGenerated, 600f);
            Result("INFO", "locations of the whole world", $"{ZoneSystem.instance.m_locationInstances.Count} placed (generation finished: {ZoneSystem.instance.m_locationsGenerated})");
            foreach (var part in isles.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var c = part.Split(',');
                if (c.Length < 4 || !float.TryParse(c[1], System.Globalization.NumberStyles.Float, IC, out float x) || !float.TryParse(c[2], System.Globalization.NumberStyles.Float, IC, out float z)
                    || !float.TryParse(c[3], System.Globalization.NumberStyles.Float, IC, out float r))
                {
                    Log("BCSA_ISLES: cannot read \"" + part + "\"");
                    continue;
                }
                var counts = new SortedDictionary<string, int>();
                int total = 0;
                foreach (var inst in ZoneSystem.instance.m_locationInstances.Values)
                {
                    float dx = inst.m_position.x - x, dz = inst.m_position.z - z;
                    if (dx * dx + dz * dz > r * r || inst.m_location == null) continue;
                    string name = inst.m_location.m_prefabName ?? "?";
                    counts[name] = (counts.TryGetValue(name, out int n) ? n : 0) + 1;
                    total++;
                }
                Result("INFO", $"{c[0].Trim()}: locations within {r:0} m of ({x:0}, {z:0})", $"{total} location(s) of {counts.Count} kind(s): " + string.Join(", ", counts.Select(p => p.Key + " " + p.Value)));
            }
        }

        // ------------------------------------------------------------------------------------------ S

        static HashSet<int> Ids(Dictionary<string, PoleShaderSwap.Patched> set) => new HashSet<int>(set.Values.Where(v => v.Copy != null).Select(v => v.Copy.GetInstanceID()));

        IEnumerator PhaseS()
        {
            yield return WaitFor(() => PoleFixes.ShaderRegions, 20f);
            Check(PoleFixes.ShaderRegions, "the looks are wanted by region for this world", $"regions {PoleFixes.ShaderRegions}, pole fixes active {PoleFixes.Active}, ring scale {PoleFixes.ShaderScale}");
            if (!PoleFixes.ShaderRegions) yield break;

            // The one-time patch (three sets of copies from this machine's own game files), then the load.
            float t0 = Time.realtimeSinceStartup;
            string last = "";
            yield return WaitFor(() =>
            {
                string now = PoleShaderSwap.State;
                if (now != last) { last = now; Log($"swap state after {Time.realtimeSinceStartup - t0:0} s: {now}"); }
                return now.StartsWith("by region", StringComparison.Ordinal) || now.StartsWith("failed", StringComparison.Ordinal) || now.StartsWith("no ", StringComparison.Ordinal);
            }, 1200f);
            float took = Time.realtimeSinceStartup - t0;
            bool on = PoleShaderSwap.State.StartsWith("by region", StringComparison.Ordinal);
            Check(on, "the swap is on by region", $"state \"{PoleShaderSwap.State}\" after {took:0} s (the one-time patch included when the cache was empty)");
            if (!on) yield break;

            int plain = PoleShaderSwap.ByOriginal.Count, deep = PoleShaderSwap.DeepCopies.Count, ash = PoleShaderSwap.AshCopies.Count;
            Check(plain == 4 && deep == 3 && ash == 3, "the copies are loaded: four shaders without rings (Heightmap, Vegetation, StaticRock, Piece), and the three that objects draw with for each look (the ground takes no look)",
                $"without rings {plain}: {string.Join(", ", PoleShaderSwap.ByOriginal.Keys)}; Deep North {deep}; Ashlands {ash}");
            var all = PoleShaderSwap.ByOriginal.Values.Concat(PoleShaderSwap.DeepCopies.Values).Concat(PoleShaderSwap.AshCopies.Values).ToList();
            var unsupported = all.Where(c => c.Copy == null || !c.Copy.isSupported).Select(c => c.OriginalName).ToList();
            Check(unsupported.Count == 0, "every copy is supported on this graphics device", unsupported.Count == 0 ? $"{all.Count} of {all.Count}" : "not supported: " + string.Join(", ", unsupported));
            int distinct = all.Select(c => c.Copy.GetInstanceID()).Distinct().Count();
            Check(distinct == all.Count, "the copies are separate shader objects", $"{distinct} distinct of {all.Count}");
            var names = all.Select(c => c.Copy.name == c.OriginalName).ToList();
            Check(names.All(b => b), "every copy carries the game's own shader name", $"{names.Count(b => b)} of {names.Count}");

            yield return Sec(8f);   // two sweeps
            Check(PoleShaderSwap.Swapped.Count > 0, "the game's materials draw with the copies without rings", $"{PoleShaderSwap.Swapped.Count} material(s) swapped");

            int mark = ConsoleMark();
            Cmd("bc_poles");
            Cmd("bc_poleshader");
            yield return Sec(1f);
            var said = ConsoleSince(mark);
            Check(said.Any(l => l.Contains("shader regions")), "bc_poles says the looks go by region", string.Join(" || ", said.Where(l => l.Contains("[poles]")).Select(Short)));
            Result("INFO", "bc_poleshader", string.Join(" || ", said.Where(l => l.Contains("[poleshader]")).Take(4).Select(Short)));
        }

        // ------------------------------------------------------------------------------------------ what is drawn near the player

        sealed class Census
        {
            public int Renderers, Deep, Ash, Plain, Game;
            public readonly SortedDictionary<string, int[]> ByShader = new SortedDictionary<string, int[]>();   // name -> deep, ash, plain, game
            public override string ToString() =>
                $"{Renderers} renderer(s) with a covered shader: Deep North's look {Deep}, Ashlands' {Ash}, without rings {Plain}, the game's own {Game}"
                + " [" + string.Join("; ", ByShader.Select(p => $"{p.Key.Replace("Custom/", "")} {p.Value[0]}/{p.Value[1]}/{p.Value[2]}/{p.Value[3]}")) + "]";
        }

        /// <summary>Every material slot of an enabled scene renderer within `radius` metres (in the plane) of `at` that draws with a covered shader, by which copy it holds.</summary>
        static Census Near(Vector3 at, float radius)
        {
            var c = new Census();
            var deepIds = Ids(PoleShaderSwap.DeepCopies);
            var ashIds = Ids(PoleShaderSwap.AshCopies);
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.scene.IsValid() || !r.gameObject.activeInHierarchy) continue;
                Vector3 d = r.bounds.center - at;
                if (d.x * d.x + d.z * d.z > radius * radius) continue;
                bool any = false;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    var shader = m.shader;
                    string name = PoleShaderSwap.TargetName(shader);
                    if (name == null) continue;
                    any = true;
                    int id = shader.GetInstanceID();
                    int k = deepIds.Contains(id) ? 0 : ashIds.Contains(id) ? 1 : PoleShaderSwap.CopyIds.Contains(id) ? 2 : 3;
                    if (k == 0) c.Deep++; else if (k == 1) c.Ash++; else if (k == 2) c.Plain++; else c.Game++;
                    if (!c.ByShader.TryGetValue(name, out var row)) c.ByShader[name] = row = new int[4];
                    row[k]++;
                }
                if (any) c.Renderers++;
            }
            return c;
        }

        /// <summary>How many materials of the whole game hold one of the swap's copies (any set, this load's or an earlier one's).</summary>
        static int MaterialsOnCopies()
        {
            int n = 0;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null) continue;
                var shader = m.shader;
                if (shader != null && PoleShaderSwap.CopyIds.Contains(shader.GetInstanceID())) n++;
            }
            return n;
        }

        static IEnumerator Teleport(Place place)
        {
            var p = Player.m_localPlayer;
            float y = Mathf.Max(WorldGenerator.instance.GetHeight(place.X, place.Z), ZoneSystem.instance.m_waterLevel) + 2f;
            var target = new Vector3(place.X, y, place.Z);
            // Player.TeleportTo REFUSES (returns false) while a teleport runs and for two seconds after the last one: asked again until it takes (found 2026-12-06: the
            // places after a border's pictures were never reached, and were counted and photographed where the player still stood).
            float t0 = Time.realtimeSinceStartup;
            while (!p.TeleportTo(target, p.transform.rotation, true))
            {
                if (Time.realtimeSinceStartup - t0 > 30f) break;
                yield return Sec(0.5f);
            }
            yield return null;
            yield return WaitFor(() => !p.IsTeleporting(), 300f);
            yield return WaitFor(() => ZoneSystem.instance.IsActiveAreaLoaded(), 300f);
            yield return Sec(10f);   // the objects of the zones, two sweeps of the swap, several passes of the regions
            Vector3 d = p.transform.position - target;
            arrived = d.x * d.x + d.z * d.z < 60f * 60f;
            if (!arrived)
                Result("FAIL", $"{place.Name}: the player is at the place", $"player at {V(p.transform.position)}, wanted ({place.X:0}, {place.Z:0}): what follows for this place is NOT of this place");
        }

        static bool arrived;

        static float[] frameStats = new float[2];
        static IEnumerator Frames(int count)
        {
            float sum = 0f, worst = 0f;
            for (int i = 0; i < count; i++)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime;
                sum += dt;
                if (dt > worst) worst = dt;
            }
            frameStats[0] = sum / count * 1000f;
            frameStats[1] = worst * 1000f;
        }

        static bool naturalWeather;

        // With the weather left to the world, the pictures are still taken under a clear sky (so that on and off compare), and the world's weather is given back after.
        static IEnumerator ClearSky()
        {
            if (!naturalWeather) yield break;
            Cmd("env Clear");
            yield return Sec(4f);
        }

        static IEnumerator OwnSky()
        {
            if (!naturalWeather) yield break;
            Cmd("resetenv");
            yield return Sec(1f);
        }

        /// <summary>The environment EnvMan runs now and the biome it takes the camera to be in.</summary>
        static string Weather()
        {
            var env = EnvMan.instance;
            if (env == null) return "no EnvMan";
            var current = env.GetCurrentEnvironment();
            return $"environment \"{(current != null ? current.m_name : "none")}\", EnvMan's biome {env.GetCurrentBiome()}";
        }

        /// <summary>Four pictures from 45 m above the place, looking down along each compass direction: how a border between regions reads from above.</summary>
        static IEnumerator HighShots(Place place, string tag)
        {
            var p = Player.m_localPlayer;
            Vector3 ground = p.transform.position;
            if (!p.m_debugFly) { Cmd("fly"); yield return Sec(0.5f); }
            float t0 = Time.realtimeSinceStartup;
            while (!p.TeleportTo(ground + Vector3.up * 45f, p.transform.rotation, false) && Time.realtimeSinceStartup - t0 < 15f) yield return Sec(0.5f);
            yield return WaitFor(() => !p.IsTeleporting(), 30f);
            yield return WaitFor(() => p.transform.position.y > ground.y + 30f, 10f);
            if (!waitOk) Log($"high shots: the player is at {V(p.transform.position)}, not 45 m above {V(ground)}");
            yield return Sec(2f);
            yield return Shot($"{place.Name}-{tag}-high-n", Vector3.forward, 32f);
            yield return Shot($"{place.Name}-{tag}-high-e", Vector3.right, 32f);
            yield return Shot($"{place.Name}-{tag}-high-s", Vector3.back, 32f);
            yield return Shot($"{place.Name}-{tag}-high-w", Vector3.left, 32f);
            t0 = Time.realtimeSinceStartup;
            while (!p.TeleportTo(ground, p.transform.rotation, false) && Time.realtimeSinceStartup - t0 < 15f) yield return Sec(0.5f);
            yield return WaitFor(() => !p.IsTeleporting(), 30f);
            if (p.m_debugFly) { Cmd("fly"); yield return Sec(0.5f); }
        }

        static string LookName(PoleShaderRegions.Look look) => look == PoleShaderRegions.Look.Deep ? "Deep North" : look == PoleShaderRegions.Look.Ash ? "Ashlands" : "neither";

        // ------------------------------------------------------------------------------------------ P

        // ---- W: who is in force (0.12.0) ----------------------------------------------------------------------------------------------------------------
        // The world is one Better Continents shapes, with its looks by region. The three call sites, the rings and the size must be Better Continents', by the early patcher
        // when it is installed; the two public APIs must say so; and with Expand World Data 1.86 beside it, its own swap must be held and its ring patches change nothing.
        IEnumerator PhaseW()
        {
            bool patcher = Environment.GetEnvironmentVariable("BCSA_PATCHER") == "1";
            bool withEwd = (Environment.GetEnvironmentVariable("BCSA_WITH") ?? "").IndexOf("ewd", StringComparison.OrdinalIgnoreCase) >= 0;
            // The lines are said once the answer has been the same for two looks, a second apart.
            yield return WaitFor(() => WorldApi.Describe(WorldApi.FixRings).Length > 0, 15f);
            foreach (var fix in WorldApi.Fixes)
                Result("INFO", "who is in force: " + fix, WorldApi.Owner(fix) + ": " + WorldApi.Describe(fix));
            Check(PoleClaims.Sites == (patcher ? PoleClaims.All : 0), patcher ? "the preloader patcher claimed the three call sites in the game's assembly" : "no early claim (the patcher is not installed)", "sites " + PoleClaims.Sites);
            Check(WorldApi.Owns(WorldApi.FixSnowPaint) && WorldApi.Owns(WorldApi.FixWeather), "Better Continents owns the snow paint and the weather",
                WorldApi.Describe(WorldApi.FixSnowPaint) + " | " + WorldApi.Describe(WorldApi.FixWeather));
            Check(WorldApi.Describe(WorldApi.FixWeather).Contains(patcher ? PoleClaims.ByEarlyPatcher : PoleClaims.ByTranspiler), "...by the " + (patcher ? "early patcher" : "transpilers that run first"), WorldApi.Describe(WorldApi.FixWeather));
            Check(WorldApi.Owns(WorldApi.FixRings) && WorldSizeHelper.RingsHeld == WorldSizeHelper.RingFunctions, "Better Continents owns the rings: all seven functions read its numbers (GetAshlandsHeight too, in the game)",
                $"{WorldSizeHelper.RingsHeld} of {WorldSizeHelper.RingFunctions}: {WorldApi.Describe(WorldApi.FixRings)}");
            Check(!WorldApi.Fixes.Any(f => WorldApi.Describe(f).Contains("NOT Better Continents'") || WorldApi.Describe(f).Contains("CHECKED, AND WRONG")), "no fix says its claim failed or its check went wrong", string.Join(" | ", WorldApi.Fixes.Select(WorldApi.Describe)));
            var s = BetterContinents.BetterContinents.Settings;
            Check(WorldApi.InWorld && WorldApi.ShapesWorld && WorldApi.EnabledForWorld && WorldApi.WorldRadius == s.WorldSize && WorldApi.EdgeSize == s.EdgeSize && WorldApi.Stretch == 1f && WorldApi.SizeSource == WorldApi.OwnerBetterContinents,
                "WorldApi: the world's own size, no stretch, sized by Better Continents", $"radius {WorldApi.WorldRadius}, edge {WorldApi.EdgeSize}, stretch {WorldApi.Stretch}, source {WorldApi.SizeSource}");
            bool ringIsAnswer = WorldApi.TryGetRing(WorldApi.PoleDeepNorth, out float centre, out float radius, out float wobble, out float frequency);
            Check(Mathf.Approximately(radius, 12000f * s.WorldSize / 10000f) && Mathf.Approximately(centre, -4000f * s.WorldSize / 10000f) && wobble == 100f && !ringIsAnswer,
                "WorldApi.TryGetRing(deepnorth): the layout's ring with a wobble of 100 m, and false: this world's maps decide its Deep North, not the ring", $"{ringIsAnswer}: centre {centre}, radius {radius}, wobble {wobble}, frequency {frequency}");
            // The shader API: the swap is on by region (phase S).
            var covered = WorldRegionShader.API.CoveredShaders;
            Check(WorldRegionShader.API.Mode == "regions" && WorldRegionShader.API.RingScale == 1f && covered.Count >= 4, "WorldRegionShader.API: mode 'regions', four shaders covered", $"mode {WorldRegionShader.API.Mode}, scale {WorldRegionShader.API.RingScale}, covered {string.Join(", ", covered)}");
            var copy = WorldRegionShader.API.CurrentFor(PoleShaderSwap.TerrainShaderName);
            var original = WorldRegionShader.API.GameShader(copy);
            Check(copy != null && WorldRegionShader.API.IsCopy(copy) && original != null && original != copy && !WorldRegionShader.API.IsCopy(original) && original.name == copy.name,
                "IsCopy / GameShader / CurrentFor: the ground's shader is a copy, its original is the game's own, and both carry the same name", copy == null ? "no copy" : $"copy {copy.GetInstanceID()}, original {(original == null ? "none" : original.GetInstanceID().ToString())}, name {copy.name}");
            Check(WorldRegionShader.API.GroundRegionAt(0f, 20000f) == WorldRegionShader.API.RegionNone && WorldRegionShader.API.GroundRegionAt(0f, -20000f) == WorldRegionShader.API.RegionNone,
                "GroundRegionAt: no ring look anywhere on the ground in the mode 'regions' (the fields The Wastes reads say 'the game's rings' here)", $"north {WorldRegionShader.API.GroundRegionAt(0f, 20000f)}, south {WorldRegionShader.API.GroundRegionAt(0f, -20000f)}");
            if (withEwd)
            {
                var held = ForeignPoleSwaps.Swaps.ToList();
                Check(held.Count == 1 && held[0].Configure != null && held[0].Held, "Expand World Data 1.86's own pole shader swap is found and held while Better Continents' is on", held.Count == 0 ? "not found" : $"{held[0].Label}: bound {held[0].Configure != null}, held {held[0].Held}");
                Check(WorldApi.Owner(WorldApi.FixShaderSwap) == WorldApi.OwnerBetterContinents && ForeignPoleSwaps.ActiveOwner() == null, "one swap: Better Continents'", WorldApi.Describe(WorldApi.FixShaderSwap));
                Check(WorldApi.Describe(WorldApi.FixRings).Contains("carries a copy of this fix"), "the rings' line names Expand World Data's copy", WorldApi.Describe(WorldApi.FixRings));
            }
            yield break;
        }

        IEnumerator PhaseP()
        {
            var places = Places();
            if (places.Count == 0)
            {
                Result("SKIP", "places", "BCSA_POINTS names no place");
                yield break;
            }
            foreach (var place in places)
            {
                yield return Teleport(place);
                var p = Player.m_localPlayer;
                Vector3 at = p.transform.position;
                var biome = WorldGenerator.instance.GetBiome(place.X, place.Z);
                var look = PoleShaderRegions.LookAt(place.X, place.Z);
                float ground = WorldGenerator.instance.GetHeight(place.X, place.Z);
                string where = $"{place.Name} ({place.X:0}, {place.Z:0}): biome {biome}, ground {ground:0.0} m, player at {V(at)}";
                if (place.Border)
                {
                    // A border: both sides are in view. Counted for the record (what each side draws with), judged by the pictures.
                    var both = Near(at, 120f);
                    Result("INFO", $"{place.Name}: a border, the region at the point itself", $"{LookName(look)}; {where}");
                    Result("INFO", $"{place.Name}: what is drawn within 120 m", both.ToString());
                    both.ByShader.TryGetValue(PoleShaderSwap.TerrainShaderName, out var terrain);
                    Check(terrain != null && terrain[0] == 0 && terrain[1] == 0 && terrain[3] == 0 && terrain[2] > 0, $"{place.Name}: every zone of ground at the border draws with the copy without rings",
                        terrain == null ? "no terrain in range" : $"{terrain[2]} zone(s) without rings, {terrain[0]} with the Deep North's look, {terrain[1]} with the Ashlands', {terrain[3]} on the game's own");
                    Check(both.Game == 0, $"{place.Name}: nothing nearby still draws with the game's own ringed shader", $"{both.Game} material slot(s) on the game's own of {both.Deep + both.Ash + both.Plain + both.Game}");
                    yield return ClearSky();
                    yield return Shot($"{place.Name}-on-n", Vector3.forward);
                    yield return HighShots(place, "on");
                    yield return OwnSky();
                    continue;
                }
                Check(look == place.Expect, $"{place.Name}: the region asked of the world", $"{LookName(look)} (expected {LookName(place.Expect)}); {where}");

                var c = Near(at, 60f);
                bool none = c.Deep + c.Ash + c.Plain + c.Game == 0;
                if (none)
                    Result("WARN", $"{place.Name}: what the objects draw with", "no renderer with a covered shader within 60 m: nothing to judge");
                else if (place.Expect == PoleShaderRegions.Look.Deep)
                    Check(c.Deep > 0 && c.Ash == 0, $"{place.Name}: the objects have the Deep North's look", c.ToString());
                else if (place.Expect == PoleShaderRegions.Look.Ash)
                    Check(c.Ash > 0 && c.Deep == 0, $"{place.Name}: the objects have the Ashlands' look", c.ToString());
                else
                    Check(c.Deep == 0 && c.Ash == 0 && c.Plain > 0, $"{place.Name}: the objects have neither look", c.ToString());
                if (!none)
                    Check(c.Game == 0, $"{place.Name}: nothing nearby still draws with the game's own ringed shader", $"{c.Game} material slot(s) on the game's own of {c.Deep + c.Ash + c.Plain + c.Game}");

                var hm = Heightmap.FindHeightmap(at);
                var mat = hm != null ? hm.m_materialInstance : null;
                if (mat == null || mat.shader == null)
                    Result("WARN", $"{place.Name}: the ground", "no zone heightmap with a material under the player");
                else
                {
                    // The ground takes no region's look: every zone draws with the copy without rings, whatever the place (a look given by the 64 m zone drew squares).
                    string name = PoleShaderSwap.TargetName(mat.shader);
                    var zone = hm.transform.position;
                    Shader want = name != null ? PoleShaderSwap.Plain(name) : null;
                    Check(name != null && want != null && mat.shader == want, $"{place.Name}: the ground draws with the copy without rings",
                        $"zone round ({zone.x:0}, {zone.z:0}); shader instance {mat.shader.GetInstanceID()} ({(name ?? "not covered")}), wanted {(want != null ? want.GetInstanceID().ToString() : "none")}");
                }

                if (naturalWeather)
                {
                    // The weather of the place itself: EnvMan picks an environment of the camera's biome, and changes over some seconds after a far teleport.
                    yield return Sec(20f);
                    var current = EnvMan.instance != null ? EnvMan.instance.GetCurrentEnvironment() : null;
                    string envName = current != null ? current.m_name : "";
                    if (place.Expect == PoleShaderRegions.Look.Ash)
                        Check(envName.StartsWith("Ashlands", StringComparison.OrdinalIgnoreCase), $"{place.Name}: the weather is an Ashlands environment", Weather());
                    else if (place.Expect == PoleShaderRegions.Look.Deep)
                        Check(envName.StartsWith("Twilight", StringComparison.OrdinalIgnoreCase), $"{place.Name}: the weather is a Deep North (Twilight) environment", Weather());
                    else
                        Check(!envName.StartsWith("Ashlands", StringComparison.OrdinalIgnoreCase), $"{place.Name}: the weather is not the Ashlands'", Weather());   // (a Mountain may share the Twilight environments: not judged)
                }
                else
                    Result("INFO", $"{place.Name}: weather (forced)", Weather());

                yield return Frames(180);
                Result("INFO", $"{place.Name}: frame time", $"average {frameStats[0]:0.0} ms, worst {frameStats[1]:0.0} ms over 180 frames; {PoleShaderRegions.State}");
                int mark = ConsoleMark();
                Cmd($"bc_poles at {place.X.ToString("0", IC)} {place.Z.ToString("0", IC)}");
                yield return Sec(0.5f);
                Result("INFO", $"{place.Name}: bc_poles at", string.Join(" || ", ConsoleSince(mark).Where(l => l.Contains("shader look") || l.Contains("ground (GetBiome)")).Select(Short)));
                yield return ClearSky();
                yield return Shot($"{place.Name}-on-n", Vector3.forward);
                yield return Shot($"{place.Name}-on-e", Vector3.right);
                yield return OwnSky();
            }
        }

        // ------------------------------------------------------------------------------------------ O

        IEnumerator PhaseO()
        {
            int heldBefore = PoleShaderRegions.HeldRenderers.Count, clonesBefore = PoleShaderRegions.Clones.Count, onCopies = MaterialsOnCopies();
            Result("INFO", "before the switch goes off", $"{onCopies} material(s) hold a copy, {heldBefore} renderer(s) hold clones, {clonesBefore} clone(s)");
            PoleShaderSwap.Enabled.Value = false;
            yield return WaitFor(() => PoleShaderSwap.ByOriginal.Count == 0 && PoleShaderSwap.Swapped.Count == 0, 30f);
            yield return Sec(2f);
            Check(waitOk, "the switch off unloads the copies", $"state \"{PoleShaderSwap.State}\"");
            int left = MaterialsOnCopies();
            Check(left == 0, "no material of the game holds a copy any more", $"{left} still do (of {onCopies} before)");
            Check(PoleShaderRegions.HeldRenderers.Count == 0 && PoleShaderRegions.Clones.Count == 0, "every renderer has its own materials back and the clones are gone",
                $"{PoleShaderRegions.HeldRenderers.Count} renderer(s) held, {PoleShaderRegions.Clones.Count} clone(s) (before: {heldBefore}, {clonesBefore})");

            // The same places with the game's own shaders, for the pictures.
            foreach (var place in Places())
            {
                yield return Teleport(place);
                yield return ClearSky();
                yield return Shot($"{place.Name}-off-n", Vector3.forward);
                if (place.Border) yield return HighShots(place, "off");
                else yield return Shot($"{place.Name}-off-e", Vector3.right);
                yield return OwnSky();
            }

            PoleShaderSwap.Enabled.Value = true;
            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => PoleShaderSwap.State.StartsWith("by region", StringComparison.Ordinal), 300f);
            Check(waitOk, "the switch on again loads the copies from the cache", $"state \"{PoleShaderSwap.State}\" after {Time.realtimeSinceStartup - t0:0} s");
            yield return Sec(8f);
        }

        // ------------------------------------------------------------------------------------------ L

        IEnumerator PhaseL()
        {
            int onCopies = MaterialsOnCopies();
            Game.instance.Logout(true, true);
            yield return WaitFor(() => FejdStartup.instance != null && Player.m_localPlayer == null && ZNet.instance == null, 300f);
            Check(waitOk, "back in the main menu after logout", waitOk ? "yes" : "not within 300 s");
            inWorld = false;
            yield return Sec(6f);
            int left = MaterialsOnCopies();
            Check(PoleShaderSwap.ByOriginal.Count == 0 && PoleShaderSwap.Swapped.Count == 0 && left == 0, "in the menu nothing holds a copy",
                $"state \"{PoleShaderSwap.State}\"; {left} material(s) hold a copy (in the world: {onCopies}); {PoleShaderRegions.HeldRenderers.Count} renderer(s) held, {PoleShaderRegions.Clones.Count} clone(s)");
            Check(!PoleFixes.ShaderRegions && PoleFixes.ShaderScale == 1f, "the world's regions and scale are forgotten", $"regions {PoleFixes.ShaderRegions}, scale {PoleFixes.ShaderScale}");
        }
    }
}
