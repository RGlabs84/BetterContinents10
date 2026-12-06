// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using BiomeUpgrade.Core;
using HarmonyLib;
using UnityEngine;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// Phase A of the alt-biome overlay: while the game samples its 2048 x 2048 alt-biome grid (AltBiomeWorldData.GenerateBiomePoints, AltBiomeWorldData.cs:100-130) the relabel service is inert
    /// on this thread (the same legacy scope Pregenerate uses; it only has an effect in an UPGRADED world), so the grid, its sectors and their alt biomes are exactly what the world had before
    /// the upgrade. EWS transpiles this method for its own grid size; a prefix/finalizer is untouched by that.
    /// </summary>
    [CorePatch(typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.GenerateBiomePoints))]
    internal static class GridPointsPatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)] private static void Enter() => Runtime.EnterPregenerate();
        [HarmonyFinalizer, HarmonyPriority(Priority.Last)] private static void Exit() => Runtime.ExitPregenerate();
    }

    /// <summary>Phase B: after vanilla (and EWD/BC) finished GenerateSectors on the legacy grid, hand the cells the new biome owns to NEW sectors.</summary>
    [CorePatch(typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.GenerateSectors))]
    internal static class GridSectorsPatch
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void Overlay(AltBiomeWorldData __instance)
        {
            try { AltGridOverlay.Apply(__instance); }
            catch (Exception e)
            {
                UpgradeLog.Error("alt-biome grid overlay FAILED, the grid stays the legacy one (explored ground is safe, the new biome has no sectors/locations): " + e);
                Notice.Set("BiomeUpgrade: the alt-biome grid overlay failed (see the log). The new biome has no regions; explored ground is unchanged.");
            }
        }
    }

    /// <summary>
    /// docs/FACTS-altgrid.md. Vanilla GenerateSectors (AltBiomeWorldData.cs:171-345) flood-fills 4-connected sectors, measures each border (EdgeCount, Center, HeightMin/Max) and GenerateAltBiomes
    /// (:347-405) then shuffles each base biome's sector list (seeded) and rolls every alt biome onto it. One changed cell shifts a neighbour's border, one changed sector count re-shuffles the whole
    /// biome: the lab measured 1990 of 2025 explored zones with a different alt-biome list when the wedge was in the grid (E6). Here the legacy sectors and their alts are left exactly as the legacy
    /// grid made them; only afterwards the cells the rule relabels become sectors of their own (with vanilla's own measurements, and the alt biomes valid for the new biome rolled on them).
    /// Runs on the main thread inside VerifyBiomeData on every peer; the cell scan is parallel and read-only; the data is only mutated at the end.
    /// </summary>
    internal static class AltGridOverlay
    {
        public static string LastSummary = "";

        public static void Apply(AltBiomeWorldData d)
        {
            var snap = Runtime.Current;
            if (snap.Mode != WorldMode.Upgraded || d == null || !d.PointsGenerated) return;       // Native: the biome is in the grid from the start; Off: nothing to add
            var rules = Runtime.Rules;
            if (rules.Length == 0) return;
            string want = snap.State.BiomeName;
            RelabelRule rule = null;
            foreach (var r in rules) if (string.IsNullOrEmpty(want) || string.Equals(r.Name, want, StringComparison.OrdinalIgnoreCase)) { rule = r; break; }
            if (rule == null) return;
            if (!rule.Resolved) { if (!ModBridge.TryGetBiome(rule.Name, out var b0)) { UpgradeLog.Warn("alt-biome overlay: biome '" + rule.Name + "' does not resolve; nothing overlaid"); return; } rule.Biome = b0; rule.Resolved = true; }
            var biome = rule.Biome;
            var gen = WorldGenerator.instance;
            if (gen == null) return;

            int n = d.Size;
            var wastesIdx = biome.ToBiomeIndex();                                                  // throws if EWD does not know the biome: caught by the caller, grid stays legacy
            var sw = System.Diagnostics.Stopwatch.StartNew();

            // ---- 1. which cells does the (running, pinned) rule give to the new biome? read-only, parallel, same call the grid builder makes
            var mask = new bool[n, n];
            var newHeight = new float[n, n];
            int failed = 0;
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
            {
                try
                {
                    for (int j = 0; j < n; j++)
                    {
                        if (d.PointHeights[j, i] == -1000f) continue;                              // outside the world disc: vanilla wrote Ocean/-1000 there without asking GetBiome
                        var cur = d.PointBiomes[j, i];
                        if (cur == wastesIdx || cur == Heightmap.BiomeIndex.AshLands || cur == Heightmap.BiomeIndex.DeepNorth) continue;
                        float x = AltBiomeWorldData.MapSpaceToWorldSpace((float)j), y = AltBiomeWorldData.MapSpaceToWorldSpace((float)i);
                        if (gen.GetBiome(x, y) != biome) continue;
                        mask[j, i] = true;
                        newHeight[j, i] = gen.GetBiomeHeight(biome, x, y, out _);
                    }
                }
                catch (Exception) { Interlocked.Increment(ref failed); }
            });
            if (failed > 0) throw new InvalidOperationException(failed + " grid rows failed while evaluating the biome rule");

            // ---- 2. label the cells and measure the new regions (game-free, tested)
            var labels = GridOverlay.Label(mask, out int count);
            if (count == 0) { LastSummary = "alt-biome overlay: the rule owns no grid cell (nothing to add)"; UpgradeLog.Info(LastSummary); return; }

            // ---- 3. mutate (main thread, nothing here can fail for data reasons)
            if (!d.Biomes.TryGetValue(biome, out var info) || info == null) { info = new BiomeTypeInfo(biome); d.Biomes[biome] = info; }
            int cells = 0;
            foreach (var kv in d.Biomes)
            {
                if (kv.Key == biome) continue;
                kv.Value.AllPoints.RemoveAll(p => mask[p.x, p.y]);
                kv.Value.AllPointsAboveSeaLevel.RemoveAll(p => mask[p.x, p.y]);
            }
            var sectors = new BiomeSector[count];
            for (int c = 0; c < count; c++) { sectors[c] = new BiomeSector(d, biome); d.Sectors.Add(sectors[c]); }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (mask[j, i])
                    {
                        d.PointBiomes[j, i] = wastesIdx; d.PointHeights[j, i] = newHeight[j, i]; d.PointSectors[j, i] = sectors[labels[j, i]];
                        info.AllPoints.Add(new BiomePointCoordinate((short)j, (short)i));
                        if (newHeight[j, i] >= 30f) info.AllPointsAboveSeaLevel.Add(new BiomePointCoordinate((short)j, (short)i));
                        cells++;
                    }
            var stats = GridOverlay.Stats(labels, count, newHeight, (comp, nx, ny) =>
            {
                var other = d.PointSectors[nx, ny];
                if (other == null || other == sectors[comp]) return;
                if (!sectors[comp].Neighbors.Contains(other)) sectors[comp].Neighbors.Add(other);
                if (!other.Neighbors.Contains(sectors[comp])) other.Neighbors.Add(sectors[comp]);
            });
            for (int c = 0; c < count; c++)
            {
                var s = sectors[c]; var t = stats[c];
                s.EdgeCount = t.EdgeCount; s.HeightMin = t.HeightMin; s.HeightMax = t.HeightMax;
                s.Center = new Vector2((float)t.SumX, (float)t.SumY); s.Min = new Vector2(t.MinX, t.MinY); s.Max = new Vector2(t.MaxX, t.MaxY);
                if (s.EdgeCount > 0)                                                                // vanilla's finishing pass, line for line (including its MaxZone = GetZone(Min))
                {
                    s.Center = new Vector2(AltBiomeWorldData.MapSpaceToWorldSpace(s.Center.x / s.EdgeCount), AltBiomeWorldData.MapSpaceToWorldSpace(s.Center.y / s.EdgeCount));
                    s.Min = new Vector2(AltBiomeWorldData.MapSpaceToWorldSpace(s.Min.x), AltBiomeWorldData.MapSpaceToWorldSpace(s.Min.y));
                    s.Max = new Vector2(AltBiomeWorldData.MapSpaceToWorldSpace(s.Max.x), AltBiomeWorldData.MapSpaceToWorldSpace(s.Max.y));
                    s.MinZone = ZoneSystem.GetZone(new Vector3(s.Min.x, s.Min.y));
                    s.MaxZone = ZoneSystem.GetZone(new Vector3(s.Min.x, s.Min.y));
                    s.HeightAvg = (s.HeightMin + s.HeightMax) / 2f;
                }
                s.DistanceFromCenter = Vector2.Distance(s.Center, Vector2.zero);
            }

            // ---- 4. alt biomes for the new biome only (vanilla's GenerateAltBiomes loop body for ONE base biome); legacy sectors keep what they have
            int placed = PlaceAlts(d, biome, info);
            LastSummary = "alt-biome overlay: " + cells + " grid cells of '" + rule.Name + "' in " + count + " region(s); legacy regions untouched; " + placed + " alt biome(s) placed on the new regions; " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms";
            UpgradeLog.Info(LastSummary);
        }

        private static int PlaceAlts(AltBiomeWorldData d, Heightmap.Biome biome, BiomeTypeInfo info)
        {
            int placed = 0;
            var saved = UnityEngine.Random.state;                                                   // leave the global random stream as vanilla left it
            try
            {
                var valid = new List<AltBiome>();
                AltBiomeList.GetValidAltBiomes(ref valid, biome);
                foreach (var alt in valid)
                {
                    UnityEngine.Random.InitState((int)(biome + alt.m_name.GetStableHashCode() + WorldGenerator.instance.GetSeed()));
                    info.Sectors.Shuffle();
                    foreach (var sector in info.Sectors)
                    {
                        if (alt.Sectors.Count >= alt.m_maxAmountSpawned) continue;
                        float roll = UnityEngine.Random.Range(0f, 1f);
                        if ((alt.Sectors.Count < alt.m_minAmountSpawned || alt.m_chance >= roll) && sector.CanAddModifier(alt)) { sector.AddModifier(alt); placed++; }
                    }
                }
            }
            finally { UnityEngine.Random.state = saved; }
            return placed;
        }
    }
}
