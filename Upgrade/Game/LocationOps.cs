// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using BiomeUpgrade.Core;
using UnityEngine;

namespace BiomeUpgrade.Game
{
    /// <summary>One saved-but-unplaced location instance (ZoneSystem.m_locationInstances) read on the main thread.</summary>
    internal struct LocInst
    {
        public Vector2s Zone; public string Name; public float X, Z; public bool Placed; public bool Flagged;
    }

    /// <summary>
    /// Locations that would land inside the new biome. Vanilla places an UNPLACED instance in its zone at its saved XZ without re-checking the biome
    /// (ZoneSystem.PlaceLocations, ZoneSystem.cs:2197-2231), so an old unplaced altar/ruin inside the future wedge would appear in the new biome. They are listed in the dry
    /// run and removed on confirm (written to removed-locations.txt in the backup folder first). Boss stones / Vegvisirs are flagged and need the explicit word 'force'.
    /// </summary>
    internal static class LocationOps
    {
        public static List<LocInst> SnapshotUnplaced(ZoneSystem zs)
        {
            var l = new List<LocInst>();
            foreach (var kv in zs.m_locationInstances)
            {
                var v = kv.Value;
                if (v.m_placed) continue;
                string name = v.m_location == null ? "?" : (v.m_location.m_prefabName ?? v.m_location.m_prefab.name ?? "?");
                l.Add(new LocInst { Zone = kv.Key, Name = name, X = v.m_position.x, Z = v.m_position.z, Placed = false, Flagged = IsBossOrVegvisir(name) });
            }
            return l;
        }

        public static bool IsBossOrVegvisir(string name)
            => name != null && (name.IndexOf("Vegvisir", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("BossStone", StringComparison.OrdinalIgnoreCase) >= 0
                                || name.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0);

        public static string Describe(List<LocInst> inside)
        {
            if (inside.Count == 0) return "  unplaced foreign locations inside the new region: none\n";
            var sb = new StringBuilder("  unplaced foreign locations inside the new region: " + inside.Count + " (they would appear in the new biome; confirm removes them)\n");
            foreach (var i in inside)
                sb.Append("    ").Append(i.Name).Append(" at ").Append(i.X.ToString("0", CultureInfo.InvariantCulture)).Append(", ").Append(i.Z.ToString("0", CultureInfo.InvariantCulture))
                  .Append(" zone (").Append(i.Zone.x).Append(',').Append(i.Zone.y).Append(')').Append(i.Flagged ? "   <- BOSS/VEGVISIR TARGET (needs 'force')" : "").Append('\n');
            return sb.ToString();
        }

        public static int Remove(ZoneSystem zs, List<LocInst> list)
        {
            int n = 0;
            foreach (var i in list) if (zs.m_locationInstances.Remove(i.Zone)) n++;
            return n;
        }

        /// <summary>
        /// 'biomeupgrade locations': for every enabled ZoneLocation whose m_biome includes the new biome, run vanilla's per-location coroutine
        /// (ZoneSystem.GenerateLocationsTimeSliced(ZoneLocation, Stopwatch, ZPackage), ZoneSystem.cs:1879). It already skips generated zones (:1932), counts what exists
        /// (CountNrOfLocation) and stops at m_quantity. Candidate zones come from the alt-biome grid (m_biomeData.Biomes[biome].AllPoints), which is built at world creation:
        /// without points for the new biome there is nothing to pick from, so this refuses (see docs/FACTS-game.md).
        /// </summary>
        public static bool GridHasBiome(World world, Heightmap.Biome biome, out int points)
        {
            points = 0;
            var d = world?.m_biomeData;
            if (d == null || d.Biomes == null) return false;
            if (!d.Biomes.TryGetValue(biome, out var info) || info == null || info.AllPoints == null) return false;
            points = info.AllPoints.Count;
            return points > 0;
        }

        /// <summary>What the location picker has to work with: the zones of the new biome's grid cells, how many of them are already generated (never used) or already hold a location.</summary>
        /// <summary>Distance range (real metres from the origin) of the new biome's grid cells, for telling a location whose distance window cannot reach them.</summary>
        public static bool CellRange(World world, Heightmap.Biome biome, out float min, out float max)
        {
            min = float.MaxValue; max = 0f;
            if (!world.m_biomeData.Biomes.TryGetValue(biome, out var info) || info == null || info.AllPoints.Count == 0) return false;
            foreach (var p in info.AllPoints)
            {
                var v = AltBiomeWorldData.MapSpaceToWorldSpace(p);
                float m = Mathf.Sqrt(v.x * v.x + v.z * v.z);
                if (m < min) min = m; if (m > max) max = m;
            }
            return true;
        }

        public static string PoolStats(ZoneSystem zs, World world, Heightmap.Biome biome)
        {
            if (!world.m_biomeData.Biomes.TryGetValue(biome, out var info) || info == null) return "no grid cells";
            var zones = new HashSet<Vector2s>();
            foreach (var p in info.AllPoints) zones.Add(ZoneSystem.GetZone(AltBiomeWorldData.MapSpaceToWorldSpace(p)));
            int gen = 0, has = 0;
            foreach (var z in zones) { if (zs.IsZoneGenerated(z)) gen++; if (zs.m_locationInstances.ContainsKey(z)) has++; }
            string range = CellRange(world, biome, out float lo, out float hi) ? ", cells lie " + lo.ToString("0", CultureInfo.InvariantCulture) + " to " + hi.ToString("0", CultureInfo.InvariantCulture) + " m from the centre" : "";
            return zones.Count + " candidate zone(s)" + range + ", " + gen + " already generated (skipped), " + has + " already hold a location, " + info.Sectors.Count + " region(s)";
        }

        public static List<ZoneSystem.ZoneLocation> LocationsOf(ZoneSystem zs, Heightmap.Biome biome)
        {
            var l = new List<ZoneSystem.ZoneLocation>();
            foreach (var loc in zs.m_locations) if (loc.m_enable && loc.m_quantity > 0 && (loc.m_biome & biome) != 0 && loc.m_prefab != null) l.Add(loc);
            return l;
        }

        public static IEnumerator Place(ZoneSystem zs, List<ZoneSystem.ZoneLocation> locs, Action<string> report, float cellMin, float cellMax, Heightmap.Biome owned, float radius, bool fit)
        {
            var sw = Stopwatch.StartNew();
            int unreachable = 0, scaled = 0;
            foreach (var loc in locs)
            {
                int before = CountOf(zs, loc);
                var pkg = new ZPackage();
                float omin = loc.m_minDistance, omax = loc.m_maxDistance;
                string note = ""; float usedMin = omin, usedMax = omax;
                // Fit the distance window to the world: only locations that belong to the biome the core's rule owns, only when the window cannot reach the biome's cells.
                if (fit && cellMax > 0f && loc.m_biome == owned)
                {
                    var f = LocationWindow.Fit(omin, omax, cellMin, cellMax, radius, out float nmin, out float nmax);
                    if (f == WindowFit.Scaled)
                    {
                        loc.m_minDistance = nmin; loc.m_maxDistance = nmax; usedMin = nmin; usedMax = nmax; scaled++;
                        note = "   (distance window " + Win(omin, omax) + " m scaled to " + Win(nmin, nmax) + " m: radius " + radius.ToString("0", CultureInfo.InvariantCulture) + " / 10000)";
                        UpgradeLog.Info("[biomeupgrade] location window fitted: " + loc.m_prefab.name + " " + Win(omin, omax) + " -> " + Win(nmin, nmax) + " m");
                    }
                }
                try { yield return zs.GenerateLocationsTimeSliced(loc, sw, pkg); }
                finally { loc.m_minDistance = omin; loc.m_maxDistance = omax; }          // nothing else ever sees the fitted values
                int after = CountOf(zs, loc);
                // vanilla rejects every candidate outside [m_minDistance, m_maxDistance] metres from the centre (ZoneSystem.cs:1952-1963): say when the window used could not touch the cells
                bool miss = cellMax > 0f && !LocationWindow.Reaches(usedMin, usedMax, cellMin, cellMax);
                if (miss) unreachable++;
                report?.Invoke("  " + loc.m_prefab.name + ": " + before + " -> " + after + " of " + loc.m_quantity + note + (miss ? "   (its distance window " + Win(usedMin, usedMax) + " m cannot reach the new biome's cells)" : ""));
            }
            if (scaled > 0) report?.Invoke(scaled + " of " + locs.Count + " location window(s) were scaled by radius / 10000 for this run (config 'Fit location windows to the world radius'); the originals are back in place.");
            if (unreachable > 0) report?.Invoke(unreachable + " of " + locs.Count + " location(s) have a distance window (m_minDistance/m_maxDistance) that does not reach the new biome and cannot be placed.");
            report?.Invoke("locations done; they are placed when their zone is first generated, and saved with the world.");
        }

        private static string Win(float min, float max) => min.ToString("0", CultureInfo.InvariantCulture) + "-" + (max == 0f ? "any" : max.ToString("0", CultureInfo.InvariantCulture));

        private static int CountOf(ZoneSystem zs, ZoneSystem.ZoneLocation loc)
        {
            int n = 0;
            foreach (var v in zs.m_locationInstances.Values) if (v.m_location.m_prefab.name == loc.m_prefab.name) n++;
            return n;
        }
    }
}
