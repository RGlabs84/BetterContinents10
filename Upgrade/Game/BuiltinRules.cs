// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.IO;
using BiomeUpgrade.Core;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// The built-in Wastes rule (0.1.2). MonkeyMagicMan's mod does not call Api.RegisterRelabel; its biome only exists because Expand World Data's World data wedge rows put it there, and that is exactly what
    /// must stay OFF on an existing world (docs: "Existing worlds: leave World data OFF"). So the core carries the same geometry itself: the two `wastes` rows of
    /// DesertWastes/WorldConfig/expand_world_wastes.yaml (docs/FACTS-wastes-rule.md, file:line for every parameter), written in fractions of the REAL world radius.
    /// Active only when (a) EWD resolves a biome named "wastes", (b) no mod registered its own relabel under that name (a mod's own RegisterRelabel always wins, in either order),
    /// (c) the config switch "Built-in Wastes rule" is on; on a client the SERVER's setting decides (it travels with the state), so every peer runs the same rule.
    /// </summary>
    internal static class BuiltinRules
    {
        public const string WastesName = "wastes";
        public static BepInEx.Configuration.ConfigEntry<bool> Enabled;
        public static string Status = "built-in Wastes rule: not evaluated yet";

        private sealed class Geometry { public WedgeParams P; public float Radius, Total; public string Source; }
        private static volatile Geometry _g;
        private static bool _yamlChecked;

        /// <summary>The switch as this peer must apply it: a client follows its server.</summary>
        public static bool EffectiveEnabled
        {
            get
            {
                var zn = ZNet.instance;
                bool client = zn != null && !zn.IsServer();
                if (client && SyncState.ServerBuiltin.HasValue) return SyncState.ServerBuiltin.Value;
                return Enabled == null || Enabled.Value;
            }
        }

        /// <summary>Main thread, before the rules are read at world start and again after the generator exists (EWS applies its world settings in between).</summary>
        public static void Ensure()
        {
            try
            {
                if (!EffectiveEnabled)
                {
                    Runtime.RemoveBuiltin(WastesName);
                    Status = "built-in Wastes rule: switched off (" + (SyncState.ServerBuiltin.HasValue && ZNet.instance != null && !ZNet.instance.IsServer() ? "the server's setting" : "config 'Built-in Wastes rule'") + ")";
                    return;
                }
                ModBridge.Bind();
                Refresh();
                var existing = Runtime.FindRule(WastesName);
                if (existing != null && existing.Origin != "built-in") { Status = "Wastes rule: registered by a mod (" + existing.Origin + "), the built-in rule stays out"; return; }
                if (!ModBridge.TryGetBiome(WastesName, out var biome))
                {
                    Runtime.RemoveBuiltin(WastesName);
                    Status = "built-in Wastes rule inactive: Expand World Data has no biome named '" + WastesName + "' (Biome data off, or the Wastes yaml is missing)";
                    return;
                }
                if (existing == null && Runtime.RegisterBuiltin(WastesName, Inside, WedgeParams.Wastes.MinAltitude, true))
                    UpgradeLog.Info("built-in Wastes rule ACTIVE (EWD biome id " + (int)biome + "): " + Describe());
                CheckYaml();
                Status = "built-in Wastes rule active: " + Describe();
            }
            catch (Exception e) { Status = "built-in Wastes rule failed: " + e.Message; UpgradeLog.Error("built-in rule: " + e); }
        }

        /// <summary>Worker threads call this: one volatile read, no allocation, no throw.</summary>
        public static bool Inside(in RelabelContext c)
        {
            var g = _g;
            return g != null && WedgeGeometry.Inside(in g.P, c.RealX, c.RealZ, c.BaseAltitude, g.Radius, g.Total);
        }

        private static void Refresh()
        {
            // The radius comes from Expand World Size's CONFIGURATION (what Api.RealWorldRadius reports): it is correct the moment the world starts. EWD's own WorldInfo.Radius is only set
            // later by the shared refresh engine (measured: still 10000 right after WorldGenerator.Initialize on a radius 20000 world), so it is a fallback, not the source.
            float r = ModBridge.EwsRadius(); string src = "EWS World radius";
            if (!(r > 1f)) { r = ModBridge.EwdRadius(); src = "EWD WorldInfo.Radius"; }
            if (!(r > 1f)) { r = Runtime.RealWorldRadiusFor(Runtime.ActiveHost); src = "host radius"; }
            float total = ModBridge.EwsTotalRadius();
            if (!(total > r)) total = ModBridge.EwdTotalRadius();
            if (!(total > r)) total = r + 500f;
            var p = WedgeParams.Wastes;
            string wig = "default wiggle";
            if (ModBridge.TryGetWiggle(out var f, out var w, out var sl, out var sw)) { p = p.WithWiggle(f, w, sl, sw); wig = "EWD wiggle settings"; }
            var old = _g;
            if (old != null && old.Radius == r && old.Total == total && old.P.WiggleWidth == p.WiggleWidth && old.P.WiggleFrequency == p.WiggleFrequency) return;
            _g = new Geometry { P = p, Radius = r, Total = total, Source = src + ", " + wig };
            if (old != null) UpgradeLog.Info("built-in Wastes rule geometry updated: " + Describe());
        }

        private static string Describe()
        {
            var g = _g; if (g == null) return "no geometry";
            return "R " + g.Radius.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " m (" + g.Source + "), from " + (WedgeParams.Wastes.MinDistanceFraction * g.Radius).ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                   + " m outwards, two 60 degree wedges about the east-west axis, base altitude above " + WedgeParams.Wastes.MinAltitude.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m";
        }

        /// <summary>The geometry is copied from his yaml, not read from it. If a Wastes yaml is on disk and no longer carries the numbers the rule was written for, say so (once).</summary>
        private static void CheckYaml()
        {
            if (_yamlChecked) return; _yamlChecked = true;
            try
            {
                var dir = Path.Combine(BepInEx.Paths.ConfigPath, "expand_world");
                if (!Directory.Exists(dir)) return;
                foreach (var f in Directory.GetFiles(dir, "expand_world*.yaml"))
                {
                    var t = File.ReadAllText(f);
                    if (t.IndexOf("biome: wastes", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    foreach (var token in new[] { "0.77", "0.1667", "0.3333", "0.6667", "0.8333", "-26" })
                        if (t.IndexOf(token, StringComparison.Ordinal) < 0)
                        {
                            UpgradeLog.Warn("the Wastes world yaml " + Path.GetFileName(f) + " no longer contains '" + token + "': the built-in Wastes rule was written for the 2026-11 yaml and may no longer match it");
                            Notice.Set("BiomeUpgrade: the Wastes world yaml changed; the built-in rule may not match it (see the log).");
                            return;
                        }
                    UpgradeLog.Info("the Wastes world yaml " + Path.GetFileName(f) + " still carries the numbers the built-in rule was written for");
                    return;
                }
            }
            catch (Exception e) { UpgradeLog.Debug("yaml check: " + e.Message); }
        }
    }
}
