// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using BiomeUpgrade.Core;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// What a relabel rule sees. RealX/RealZ are metres BEFORE the Expand World Size stretch (the coordinates players and locations live in, see
    /// docs/FACTS-coordinates.md). BaseAltitude is what Expand World Data compares minAltitude/maxAltitude with: GetBaseHeight * 200 - water level.
    /// </summary>
    public readonly struct RelabelContext
    {
        public readonly float RealX, RealZ, BaseAltitude;
        public readonly Heightmap.Biome Current;
        public RelabelContext(float realX, float realZ, float baseAltitude, Heightmap.Biome current)
        { RealX = realX; RealZ = realZ; BaseAltitude = baseAltitude; Current = current; }
    }

    /// <summary>Runs on heightmap-builder threads and EWS minimap workers: no Unity API, no allocation, no live game state, never throw.</summary>
    public delegate bool RelabelInside(in RelabelContext c);

    /// <summary>Implemented by Better Continents, Better Worlds and the DefaultHost.</summary>
    public interface IUpgradeHost
    {
        string Name { get; }
        /// <summary>Does this host manage this world (BC: its sidecar is present, BW: its profile, Default: always, as the last resort).</summary>
        bool Owns(World world);
        /// <summary>null = none. Called on the main thread when the world generator is created (server / host) and nowhere else.</summary>
        UpgradeState LoadState(World world);
        /// <summary>Atomic write (temp file, then replace, keep a .old). Must not change the RUNNING mode: a new state applies at the next start.</summary>
        void SaveState(World world, UpgradeState s);
        /// <summary>A painted map decides this point: the relabel service stays out (BC/BW only; the DefaultHost returns false). Thread-safe, allocation-free.</summary>
        bool CoversPoint(float realX, float realZ);
        /// <summary>EWS/BC/BW world radius in metres (before stretch); 10000 if unknown.</summary>
        float RealWorldRadius { get; }
        /// <summary>Copy everything that makes up the world (.db/.fwl/.fwl2/.db2/.chunks plus sidecars) somewhere safe. Throw if it cannot be done.</summary>
        void BackupWorld(World world, string label);
    }

    public static class Api
    {
        /// <summary>Soft-dependency adapters call this in Awake. The last registered host that Owns(world) wins; the DefaultHost is the fallback.</summary>
        public static void RegisterHost(IUpgradeHost host) => Runtime.RegisterHost(host);

        /// <summary>
        /// Register the rule for an Expand World Data biome (by NAME, e.g. "wastes"). Where <paramref name="inside"/> is true (and the base altitude is at least
        /// <paramref name="minBaseAltitude"/>, and vanilla's answer is not AshLands/DeepNorth) GetBiome returns that biome. The BaseAltitude is only computed
        /// (one extra GetBaseHeight per call) when the rule needs it: pass a finite minBaseAltitude, or use the overload with needsAltitude.
        /// </summary>
        public static void RegisterRelabel(string ewdBiomeName, RelabelInside inside, float minBaseAltitude = float.NegativeInfinity)
            => Runtime.RegisterRelabel(ewdBiomeName, inside, minBaseAltitude, !float.IsNegativeInfinity(minBaseAltitude));

        /// <summary>Same, saying explicitly whether <see cref="RelabelContext.BaseAltitude"/> must be filled in.</summary>
        public static void RegisterRelabel(string ewdBiomeName, RelabelInside inside, float minBaseAltitude, bool needsAltitude)
            => Runtime.RegisterRelabel(ewdBiomeName, inside, minBaseAltitude, needsAltitude);

        /// <summary>
        /// true => a biome mod must do NOTHING at this point (thread-safe, lock-free, allocation-free). x, z are REAL metres (before the EWS stretch: if you read
        /// them in a patch that runs after EWS's prefix, multiply by <see cref="CoordinateScale"/>).
        /// Off: always true. Upgraded: true while WorldGenerator.Pregenerate runs (preGeneration or the thread flag), or inside the pin. Native: false.
        /// </summary>
        public static bool IsLegacy(float x, float z, bool preGeneration) => Runtime.IsLegacy(x, z, preGeneration);

        public static bool Applies(float x, float z, bool preGeneration) => !IsLegacy(x, z, preGeneration);

        /// <summary>Multiply a coordinate seen after Expand World Size's stretch prefix by this to get real metres (1 when there is no stretch).</summary>
        public static float CoordinateScale => Runtime.CoordinateScale;

        /// <summary>The world radius in metres, before stretch (host value, 10000 when unknown).</summary>
        public static float RealWorldRadius => Runtime.RealWorldRadius();

        public static WorldMode Mode => Runtime.Current.Mode;
        public static UpgradeState State => Runtime.Current.State;
        public static event Action<UpgradeState> StateChanged;

        internal static void RaiseStateChanged(UpgradeState s)
        {
            try { StateChanged?.Invoke(s); }
            catch (Exception e) { UpgradeLog.Warn("StateChanged subscriber threw: " + e.Message); }
        }
    }
}
