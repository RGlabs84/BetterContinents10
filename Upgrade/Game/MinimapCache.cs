// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.IO;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// The host's minimap cache (cacheMinimapBiome/Height/Mask/Meta in the world folder) is keyed on the seed only, so after a cutover it would keep drawing the old biome map.
    /// Vanilla deletes it with Minimap.DeleteMapTextureData(worldName) (Minimap.cs:2014-2047), which looks under the LOCAL worlds root by the display name.
    /// </summary>
    internal static class MinimapCache
    {
        public static string Delete(World world)
        {
            var names = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrEmpty(world.m_name)) names.Add(world.m_name);
            if (!string.IsNullOrEmpty(world.m_worldName) && !names.Contains(world.m_worldName)) names.Add(world.m_worldName);
            int removed = 0;
            foreach (var n in names)
            {
                string dir = World.GetSaveDirectory(FileHelpers.FileSource.Local, n);
                foreach (var f in new[] { "cacheMinimapMask", "cacheMinimapBiome", "cacheMinimapHeight", "cacheMinimapMeta" })
                    if (File.Exists(dir + f)) removed++;
                try { Minimap.DeleteMapTextureData(n); } catch (Exception e) { UpgradeLog.Warn("DeleteMapTextureData(" + n + "): " + e.Message); }
            }
            return removed + " minimap cache file(s) removed";
        }
    }
}
