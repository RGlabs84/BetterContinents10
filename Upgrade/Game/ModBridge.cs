// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Reflection;
using BepInEx.Bootstrap;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// Reflection into Expand World Data / Expand World Size (neither is referenced at compile time). Everything here runs on the main thread.
    /// EWD moved its types in 1.79: ExpandWorldData.Biome.BiomeManager / ExpandWorldData.Compatibility.WorldInfo since 1.79, ExpandWorldData.BiomeManager
    /// and ExpandWorldData.WorldInfo before (libs-Tools/1.0/thirdparty/expand-world-data-2026-10-26/EWD-1.79-COMPAT-FACTS.md). Both are tried.
    /// </summary>
    internal static class ModBridge
    {
        private delegate bool TryGetBiomeDelegate(string name, out Heightmap.Biome biome);

        private static Assembly _ewd, _ews;
        private static TryGetBiomeDelegate _tryGetBiome;
        private static Func<bool> _hasBiomeData;
        private static FieldInfo _waterLevel;
        private static Func<float> _stretch, _radius, _total;
        private static FieldInfo _ewdRadius, _ewdTotal;
        private static Func<float> _wigFreq, _wigWidth, _wigSecLen, _wigSecWidth;
        private static string _ewdVersion = "not installed", _ewsVersion = "not installed";
        private static bool _bound;

        public static bool EwdPresent => _ewd != null;
        public static bool EwsPresent => _ews != null;

        /// <summary>(Re)bind lazily: plugins may load in any order, so it is tried again until the types are found.</summary>
        private static int _mainThread;

        /// <summary>Bind on the main thread at start (UpgradeCore.Start, Awake). After this, Bind() does nothing on any other thread: it reads Chainloader and Unity objects, and the relabel postfix runs on builder threads.</summary>
        public static void EnsureBound() { _mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId; Bind(); }

        public static void Bind()
        {
            if (_mainThread != 0 && System.Threading.Thread.CurrentThread.ManagedThreadId != _mainThread) return;
            try
            {
                if (_ewd == null && Chainloader.PluginInfos.TryGetValue("expand_world_data", out var e1) && e1?.Instance != null)
                {
                    _ewd = e1.Instance.GetType().Assembly; _ewdVersion = e1.Metadata.Version.ToString();
                }
                if (_ews == null && Chainloader.PluginInfos.TryGetValue("expand_world_size", out var e2) && e2?.Instance != null)
                {
                    _ews = e2.Instance.GetType().Assembly; _ewsVersion = e2.Metadata.Version.ToString();
                }
                if (_ewd != null && _tryGetBiome == null)
                {
                    var bm = _ewd.GetType("ExpandWorldData.Biome.BiomeManager") ?? _ewd.GetType("ExpandWorldData.BiomeManager");
                    var m = bm?.GetMethod("TryGetBiome", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(Heightmap.Biome).MakeByRefType() }, null);
                    if (m != null) _tryGetBiome = (TryGetBiomeDelegate)Delegate.CreateDelegate(typeof(TryGetBiomeDelegate), m);
                    var hd = bm?.GetProperty("HasData", BindingFlags.Public | BindingFlags.Static)?.GetGetMethod();
                    if (hd != null) _hasBiomeData = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), hd);
                    var wi = _ewd.GetType("ExpandWorldData.Compatibility.WorldInfo") ?? _ewd.GetType("ExpandWorldData.WorldInfo");
                    _waterLevel = wi?.GetField("WaterLevel", BindingFlags.Public | BindingFlags.Static);
                    _ewdRadius = wi?.GetField("Radius", BindingFlags.Public | BindingFlags.Static);
                    _ewdTotal = wi?.GetField("TotalRadius", BindingFlags.Public | BindingFlags.Static);
                    var cfg = _ewd.GetType("ExpandWorldData.Configuration");
                    Func<string, Func<float>> getter = n => { var g = cfg?.GetProperty(n, BindingFlags.Public | BindingFlags.Static)?.GetGetMethod(); return g == null ? null : (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), g); };
                    _wigFreq = getter("WiggleFrequency"); _wigWidth = getter("WiggleWidth"); _wigSecLen = getter("DistanceWiggleLength"); _wigSecWidth = getter("DistanceWiggleWidth");
                }
                if (_ews != null && _stretch == null)
                {
                    var cfg = _ews.GetType("ExpandWorldSize.Configuration");
                    var st = cfg?.GetProperty("WorldStretch", BindingFlags.Public | BindingFlags.Static)?.GetGetMethod();
                    if (st != null) _stretch = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), st);
                    var tr = cfg?.GetProperty("WorldTotalRadius", BindingFlags.Public | BindingFlags.Static)?.GetGetMethod();
                    if (tr != null) _total = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), tr);
                    var ra = cfg?.GetProperty("WorldRadius", BindingFlags.Public | BindingFlags.Static)?.GetGetMethod();
                    if (ra != null) _radius = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), ra);
                }
                _bound = true;
            }
            catch (Exception ex) { UpgradeLog.Warn("ModBridge.Bind: " + ex.Message); }
        }

        public static string EwdSummary() { Bind(); return _ewd == null ? _ewdVersion : _ewdVersion + (_tryGetBiome != null ? " (biome lookup bound)" : " (biome lookup NOT found)"); }
        public static string EwsSummary() { Bind(); return _ews == null ? _ewsVersion : _ewsVersion + (_stretch != null ? " (stretch bound)" : " (stretch NOT found)"); }

        /// <summary>Resolve an EWD biome id by NAME. false = EWD absent, the lookup is not found, or the name is unknown (Biome data off, typo).</summary>
        public static bool TryGetBiome(string name, out Heightmap.Biome biome)
        {
            biome = Heightmap.Biome.None;
            if (_tryGetBiome == null) return false;   // never binds here: this runs on builder threads (the relabel postfix); WorldStart binds on the main thread
            try { return _tryGetBiome(name, out biome) && biome != Heightmap.Biome.None; }
            catch { return false; }
        }

        /// <summary>EWD's own "Biome data" switch (BiomeManager.HasData): the custom biomes exist only when this is on. null = cannot tell.</summary>
        public static bool? BiomeDataOn() { Bind(); try { return _hasBiomeData?.Invoke(); } catch { return null; } }

        /// <summary>The stretch Expand World Size divides coordinates by in its GetBiome prefix (1 when EWS is absent or does not stretch).</summary>
        public static float Stretch() { Bind(); try { float s = _stretch != null ? _stretch() : 1f; return s > 0f ? s : 1f; } catch { return 1f; } }

        /// <summary>EWS "World radius" in metres, 0 when EWS is absent.</summary>
        public static float EwsRadius() { Bind(); try { return _radius != null ? _radius() : 0f; } catch { return 0f; } }

        /// <summary>EWS "World radius" + edge, 0 when EWS is absent.</summary>
        public static float EwsTotalRadius() { Bind(); try { return _total != null ? _total() : 0f; } catch { return 0f; } }

        /// <summary>EWD's WorldInfo.Radius / TotalRadius (what its yaml fractions multiply); 0 when not readable.</summary>
        public static float EwdRadius() { Bind(); try { return _ewdRadius != null ? (float)_ewdRadius.GetValue(null) : 0f; } catch { return 0f; } }
        public static float EwdTotalRadius() { Bind(); try { return _ewdTotal != null ? (float)_ewdTotal.GetValue(null) : 0f; } catch { return 0f; } }

        /// <summary>EWD's wiggle settings (Configuration.WiggleFrequency / WiggleWidth / DistanceWiggleLength / DistanceWiggleWidth); false when EWD does not expose them.</summary>
        public static bool TryGetWiggle(out float frequency, out float width, out float sectorLength, out float sectorWidth)
        {
            frequency = width = sectorLength = sectorWidth = 0f; Bind();
            try
            {
                if (_wigFreq == null || _wigWidth == null || _wigSecLen == null || _wigSecWidth == null) return false;
                frequency = _wigFreq(); width = _wigWidth(); sectorLength = _wigSecLen(); sectorWidth = _wigSecWidth();
                return true;
            }
            catch { return false; }
        }

        public static float WaterLevel() { Bind(); try { return _waterLevel != null ? (float)_waterLevel.GetValue(null) : 30f; } catch { return 30f; } }
    }
}
