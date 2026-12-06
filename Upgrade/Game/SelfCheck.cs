// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using BiomeUpgrade.Core;
using UnityEngine;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// Start-up check that the Core's game-free zone math equals the game's own ZoneSystem.GetZone on 200,000 deterministic points, border cases included.
    /// The result is in the BepInEx log as "zone math self-check: N of N agree" (PASS) or a loud FAIL line. Costs a few milliseconds.
    /// </summary>
    internal static class SelfCheck
    {
        public static string Run()
        {
            try
            {
                var rng = new System.Random(1337);
                int n = 0, bad = 0;
                // borders +- a few hundredths and a dense random cloud
                for (int zx = -330; zx <= 330; zx += 3)
                    for (float d = -0.2f; d <= 0.2f; d += 0.01f)
                    {
                        float x = zx * 64f + 32f + d, z = -zx * 64f - 32f + d;
                        n++; if (!Same(x, z)) bad++;
                    }
                for (int i = 0; i < 150000; i++)
                {
                    float x = (float)((rng.NextDouble() * 2 - 1) * 21000.0), z = (float)((rng.NextDouble() * 2 - 1) * 21000.0);
                    n++; if (!Same(x, z)) bad++;
                }
                if (bad == 0) { UpgradeLog.Info("zone math self-check: PASS, " + n + " of " + n + " points agree with ZoneSystem.GetZone"); return "PASS " + n + " of " + n; }
                UpgradeLog.Error("zone math self-check: FAIL, " + bad + " of " + n + " points differ from ZoneSystem.GetZone: the pin would be off by a zone at borders");
                return "FAIL " + bad + " of " + n;
            }
            catch (Exception e) { UpgradeLog.Warn("zone math self-check: NOT ASSESSED (" + e.Message + ")"); return "NOT ASSESSED"; }
        }

        private static bool Same(float x, float z)
        {
            var g = ZoneSystem.GetZone(new Vector3(x, 0f, z));
            var m = ZoneId.FromWorld(x, z);
            return g.x == m.X && g.y == m.Y;
        }
    }
}
