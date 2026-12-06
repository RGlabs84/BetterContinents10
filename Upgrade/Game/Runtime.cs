// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Collections.Generic;
using System.Threading;
using BiomeUpgrade.Core;

namespace BiomeUpgrade.Game
{
    /// <summary>Immutable: everything the hot path reads, behind one volatile reference.</summary>
    internal sealed class Snapshot
    {
        public static readonly Snapshot Off = new Snapshot(null);
        public readonly UpgradeState State;
        public readonly WorldMode Mode;
        public readonly PinMap Pin;
        public readonly bool Pinned;      // Upgraded with a pin that pins something
        public Snapshot(UpgradeState s)
        {
            State = s;
            Mode = s == null ? WorldMode.Off : s.Mode;
            Pin = s == null ? null : new PinMap(s);
            Pinned = Mode == WorldMode.Upgraded && Pin != null && Pin.Kind != PinKind.None;
        }
    }

    internal sealed class RelabelRule
    {
        public readonly string Name;
        public readonly RelabelInside Inside;
        public readonly float MinBaseAltitude;
        public readonly bool NeedsAltitude;
        /// <summary>"plugin API" (a mod called Api.RegisterRelabel) or "built-in" (BiomeUpgrade's own rule).</summary>
        public string Origin = "plugin API";
        public volatile bool Resolved;
        public Heightmap.Biome Biome;       // written before Resolved (volatile) is set
        public int FailedResolves;
        public RelabelRule(string name, RelabelInside inside, float min, bool needsAltitude)
        { Name = name; Inside = inside; MinBaseAltitude = min; NeedsAltitude = needsAltitude; }
    }

    /// <summary>All mutable plugin state. Reads on worker threads go through volatile fields only.</summary>
    internal static class Runtime
    {
        private static volatile Snapshot _snap = Snapshot.Off;
        private static volatile RelabelRule[] _rules = new RelabelRule[0];
        private static volatile IUpgradeHost[] _hosts = new IUpgradeHost[0];
        private static volatile IUpgradeHost _activeHost;
        private static readonly object Gate = new object();

        // 1 + the observed ratio is applied on the main thread (see Stretch); read as a plain float on workers.
        private static float _scale = 1f;
        private static float _waterLevel = 30f;

        [ThreadStatic] private static int _legacyDepth;      // inside WorldGenerator.Pregenerate on THIS thread
        [ThreadStatic] private static bool _preview;          // the dry run asks "what would the rule say if the upgrade were on, unpinned"

        public static Snapshot Current => _snap;
        public static RelabelRule[] Rules => _rules;
        public static IUpgradeHost ActiveHost => _activeHost;
        public static float CoordinateScale => _scale;
        public static float WaterLevel => _waterLevel;
        public static bool Preview { get => _preview; set => _preview = value; }

        public static void EnterPregenerate() => _legacyDepth++;
        public static void ExitPregenerate() { if (_legacyDepth > 0) _legacyDepth--; }
        public static bool InPregenerate => _legacyDepth > 0;

        public static void SetScale(float s) { _scale = s > 0f ? s : 1f; }
        public static void SetWaterLevel(float w) { _waterLevel = w; }

        public static void Publish(UpgradeState s)
        {
            _snap = s == null ? Snapshot.Off : new Snapshot(s);
            foreach (var r in _rules) { r.Resolved = false; r.FailedResolves = 0; }
            Api.RaiseStateChanged(s);
        }

        public static void RegisterHost(IUpgradeHost host)
        {
            if (host == null) return;
            lock (Gate)
            {
                var l = new List<IUpgradeHost>(_hosts);
                l.RemoveAll(h => h.Name == host.Name);
                l.Add(host);
                _hosts = l.ToArray();
            }
            UpgradeLog.Info("host registered: " + host.Name);
        }

        public static RelabelRule FindRule(string name)
        {
            foreach (var r in _rules) if (string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)) return r;
            return null;
        }

        public static void RemoveBuiltin(string name)
        {
            lock (Gate)
            {
                var l = new List<RelabelRule>(_rules);
                if (l.RemoveAll(r => r.Origin == "built-in" && string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)) > 0) _rules = l.ToArray();
            }
        }

        /// <summary>true when some rule for this biome name is registered (any origin).</summary>
        public static bool HasRule(string name)
        {
            foreach (var r in _rules) if (string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The built-in rule yields to any rule a mod registered under the same name: added only when none exists. (A mod's later call replaces it: RegisterRelabel removes same-name rules.)</summary>
        public static bool RegisterBuiltin(string name, RelabelInside inside, float min, bool needsAltitude)
        {
            lock (Gate)
            {
                if (HasRule(name)) return false;
                var l = new List<RelabelRule>(_rules) { new RelabelRule(name, inside, min, needsAltitude) { Origin = "built-in" } };
                _rules = l.ToArray();
            }
            return true;
        }

        public static void RegisterRelabel(string name, RelabelInside inside, float min, bool needsAltitude)
        {
            if (string.IsNullOrEmpty(name) || inside == null) { UpgradeLog.Warn("RegisterRelabel ignored: empty name or rule"); return; }
            lock (Gate)
            {
                var l = new List<RelabelRule>(_rules);
                l.RemoveAll(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
                l.Add(new RelabelRule(name, inside, min, needsAltitude));
                _rules = l.ToArray();
            }
            UpgradeLog.Info("relabel rule registered for biome '" + name + "'");
        }

        /// <summary>The host that manages this world: the latest registered host that Owns it, else the DefaultHost.</summary>
        public static IUpgradeHost ResolveHost(World world)
        {
            var hosts = _hosts;
            IUpgradeHost def = null;
            for (int i = hosts.Length - 1; i >= 0; i--)
            {
                var h = hosts[i];
                if (h is DefaultHost) { def = h; continue; }
                try { if (h.Owns(world)) { _activeHost = h; return h; } }
                catch (Exception e) { UpgradeLog.Warn("host " + h.Name + ".Owns threw: " + e.Message); }
            }
            _activeHost = def;
            return def;
        }

        public static float RealWorldRadiusFor(IUpgradeHost host)
        {
            float r = 0f;
            try { if (host != null) r = host.RealWorldRadius; } catch { }
            return r > 1f ? r : 10000f;
        }

        public static float RealWorldRadius()
        {
            var h = _activeHost;
            float r = 0f;
            try { if (h != null) r = h.RealWorldRadius; } catch { }
            if (r > 1f) return r;
            var s = _snap.State;
            return s != null && s.RealRadius > 1f ? s.RealRadius : 10000f;
        }

        // ---- the legacy switch --------------------------------------------------------------------------------------------------------------

        public static bool IsLegacy(float x, float z, bool preGeneration)
        {
            var s = _snap;
            if (_preview) return false;
            switch (s.Mode)
            {
                case WorldMode.Native: return false;
                case WorldMode.Upgraded:
                    if (preGeneration || _legacyDepth > 0) return true;
                    return s.Pinned && s.Pin.IsPinned(x, z);
                default: return true;
            }
        }
    }
}
