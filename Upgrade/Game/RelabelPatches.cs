// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Threading;
using BiomeUpgrade.Core;
using HarmonyLib;

namespace BiomeUpgrade.Game
{
    /// <summary>The coordinates GetBiome was called with, captured BEFORE Expand World Size divides them by its stretch. Per-call, so nested calls cannot clobber it.</summary>
    internal struct RealXZ { public float X, Z; }

    /// <summary>
    /// The relabel service. GetBiome(float wx, float wy, float oceanLevel, bool waterAlwaysOcean) runs on heightmap-builder threads and on EWS's Parallel.For minimap workers:
    /// no Unity API, no allocation, no logging, everything read from volatile immutable objects, every body in try/catch.
    /// E5 (docs/FACTS-coordinates.md): EWS's prefix (Stretch.GetBiome, Priority.HigherThanNormal = 500) divides wx and wy by the stretch, so our Priority.First (800) prefix sees
    /// REAL metres and our Priority.Last (0) postfix sees the divided values (the ones vanilla's GetBaseHeight must be given).
    /// </summary>
    [CorePatch(typeof(WorldGenerator), nameof(WorldGenerator.GetBiome), typeof(float), typeof(float), typeof(float), typeof(bool))]
    internal static class RelabelPatches
    {
        private static int _errors;

        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Capture(float wx, float wy, out RealXZ __state)
        {
            __state.X = wx; __state.Z = wy;
        }

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void Relabel(WorldGenerator __instance, float wx, float wy, RealXZ __state, ref Heightmap.Biome __result)
        {
            try
            {
                var snap = Runtime.Current;
                bool preview = Runtime.Preview;
                if (snap.Mode == WorldMode.Off && !preview) return;
                var rules = Runtime.Rules;
                if (rules.Length == 0) return;
                var cur = __result;
                if (cur == Heightmap.Biome.AshLands || cur == Heightmap.Biome.DeepNorth) return;
                float rx = __state.X, rz = __state.Z;
                if (!preview && Runtime.IsLegacy(rx, rz, false)) return;
                var host = Runtime.ActiveHost;
                if (host != null && host.CoversPoint(rx, rz)) return;
                string want = preview ? null : snap.State.BiomeName;
                float alt = 0f; bool haveAlt = false;
                for (int i = 0; i < rules.Length; i++)
                {
                    var r = rules[i];
                    if (!string.IsNullOrEmpty(want) && !string.Equals(r.Name, want, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!r.Resolved && !TryResolve(r)) continue;
                    if (r.NeedsAltitude)
                    {
                        if (!haveAlt) { alt = __instance.GetBaseHeight(wx, wy, false) * 200f - Runtime.WaterLevel; haveAlt = true; }
                        if (alt < r.MinBaseAltitude) continue;
                    }
                    var ctx = new RelabelContext(rx, rz, alt, cur);
                    if (r.Inside(in ctx))
                    {
                        // never over a polar region, whatever vanilla answered there (Ocean over water, see Core.RelabelGuard); wx, wy are the coordinates vanilla's own predicates expect
                        if (!RelabelGuard.Allow(false, WorldGenerator.IsAshlands(wx, wy) || WorldGenerator.IsDeepnorth(wx, wy))) return;
                        __result = r.Biome; return;
                    }
                }
            }
            catch (Exception e)
            {
                // never rethrow on a builder thread (it hangs the game); say it once from here, the rest silently
                if (Interlocked.Increment(ref _errors) == 1) UpgradeLog.Error("relabel postfix threw (further errors suppressed): " + e);
            }
        }

        /// <summary>Resolve by NAME; retried only every 16384th failure so a missing biome costs nothing on the hot path.</summary>
        private static bool TryResolve(RelabelRule r)
        {
            if ((Interlocked.Increment(ref r.FailedResolves) & 0x3FFF) != 1) return false;
            if (!ModBridge.TryGetBiome(r.Name, out var b)) return false;
            r.Biome = b; r.Resolved = true;
            return true;
        }
    }

    /// <summary>
    /// WorldGenerator.Pregenerate (private; WorldGenerator.cs:259-264) places lakes, rivers and streams with ONE seeded random sequence that calls GetBiome + GetBiomeHeight(preGeneration: true)
    /// (only via GetPregenerationHeight :354/:386/:403; FindLakes/IsRiverAllowed use GetBaseHeight, RenderRivers uses IsDeepnorth: no other GetBiome caller). In an UPGRADED world the biome service
    /// must be inert there so the rivers do not move. Thread-static, because EWD can call Pregenerate while builder threads run.
    /// </summary>
    [CorePatch(typeof(WorldGenerator), "Pregenerate")]
    internal static class PregeneratePatches
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Enter() => Runtime.EnterPregenerate();

        [HarmonyFinalizer, HarmonyPriority(Priority.Last)]
        private static void Exit() => Runtime.ExitPregenerate();
    }
}
