// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
namespace BiomeUpgrade.Core
{
    /// <summary>
    /// The one rule that keeps a relabel off the poles (docs/FACTS-ashlands-deepnorth.md). Vanilla's GetBiome answers in THIS order (WorldGenerator.cs:792-806):
    /// (waterAlwaysOcean and low) Ocean; IsAshlands -> AshLands; (not waterAlwaysOcean and low) Ocean; IsDeepnorth -> DeepNorth. So a point inside the Deep North region over shallow water
    /// answers Ocean, and any point inside a polar region answers Ocean when waterAlwaysOcean is set and the ground is low: looking at the ANSWER alone would let a land-biome rule claim
    /// such a point. The polar regions are therefore decided by vanilla's own predicates IsAshlands / IsDeepnorth (static, EWS-transpiled, thread safe), whatever the answer was.
    /// </summary>
    public static class RelabelGuard
    {
        /// <param name="currentIsPole">vanilla's answer is AshLands or DeepNorth</param>
        /// <param name="inPolarRegion">WorldGenerator.IsAshlands(wx, wy) || WorldGenerator.IsDeepnorth(wx, wy) on the arguments the postfix sees</param>
        public static bool Allow(bool currentIsPole, bool inPolarRegion) => !currentIsPole && !inPolarRegion;
    }
}
