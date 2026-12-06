// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
namespace BiomeUpgrade.Game
{
    /// <summary>Holder of the config switch "Fit location windows to the world radius" (see LocationOps.Place and Core.LocationWindow).</summary>
    internal static class LocationFit
    {
        public static BepInEx.Configuration.ConfigEntry<bool> Enabled;
    }
}
