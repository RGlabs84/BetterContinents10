// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;

namespace BiomeUpgrade.Core
{
    /// <summary>
    /// The parameters of a "wedge" biome rule exactly as Expand World Data reads them from a world yaml row (docs/FACTS-wastes-rule.md). Distances are FRACTIONS of the real world radius
    /// (EWD: ConvertDist(p) = p * WorldInfo.Radius), sectors are fractions of a turn from the south axis (EWD: (atan2(x, z) + pi) / 2pi), so the rule follows the world's radius.
    /// The wiggles are EWD's configuration (metres / turns), defaults of Configuration.cs:133-144.
    /// </summary>
    public readonly struct WedgeParams
    {
        public readonly float MinDistanceFraction, MinAltitude, WiggleFrequency, WiggleWidth, SectorWiggleLength, SectorWiggleWidth, Sector1Min, Sector1Max, Sector2Min, Sector2Max;

        public WedgeParams(float minDistanceFraction, float minAltitude, float wiggleFrequency, float wiggleWidth, float sectorWiggleLength, float sectorWiggleWidth,
            float s1Min, float s1Max, float s2Min, float s2Max)
        {
            MinDistanceFraction = minDistanceFraction; MinAltitude = minAltitude; WiggleFrequency = wiggleFrequency; WiggleWidth = wiggleWidth;
            SectorWiggleLength = sectorWiggleLength; SectorWiggleWidth = sectorWiggleWidth; Sector1Min = s1Min; Sector1Max = s1Max; Sector2Min = s2Min; Sector2Max = s2Max;
        }

        /// <summary>The Wastes: two wedges, sector 0.1667..0.3333 (west) and 0.6667..0.8333 (east), from 0.77 R, minAltitude -26 (DesertWastes/WorldConfig/expand_world_wastes.yaml:21-30).</summary>
        public static readonly WedgeParams Wastes = new WedgeParams(0.77f, -26f, 20f, 100f, 500f, 0.01f, 0.1667f, 0.3333f, 0.6667f, 0.8333f);

        public WedgeParams WithWiggle(float frequency, float width, float sectorLength, float sectorWidth)
            => new WedgeParams(MinDistanceFraction, MinAltitude, frequency, width, sectorLength, sectorWidth, Sector1Min, Sector1Max, Sector2Min, Sector2Max);
    }

    /// <summary>EWD's GetEntry (features/Biomes.cs:295-352) for one wedge row, allocation free, safe on worker threads.</summary>
    public static class WedgeGeometry
    {
        /// <param name="x">real metres (before the EWS stretch)</param>
        /// <param name="baseAltitude">GetBaseHeight * 200 - water level</param>
        /// <param name="radius">EWD WorldInfo.Radius (= EWS world radius)</param>
        /// <param name="totalRadius">EWD WorldInfo.TotalRadius (radius + edge); beyond it EWD answers Ocean</param>
        public static bool Inside(in WedgeParams p, float x, float z, float baseAltitude, float radius, float totalRadius)
        {
            float m = (float)Math.Sqrt((double)x * x + (double)z * z);
            if (m > totalRadius) return false;
            if (p.MinAltitude >= baseAltitude) return false;                       // EWD skips a row when minAltitude >= altitude
            float angle = (float)Math.Atan2(x, z);                                  // Mathf.Atan2(wx, wy)
            float min = p.MinDistanceFraction * radius;
            if (min > 0f && p.WiggleWidth > 0f) min += (float)Math.Sin((double)angle * p.WiggleFrequency) * p.WiggleWidth;
            if (!(m > min)) return false;
            float s = (angle + (float)Math.PI) / 2f / (float)Math.PI;
            if (p.SectorWiggleWidth > 0f) s += (float)Math.Sin(m / p.SectorWiggleLength) * p.SectorWiggleWidth;
            if (s < 0f) s += 1f;
            if (s >= 1f) s -= 1f;
            return (s >= p.Sector1Min && s < p.Sector1Max) || (s >= p.Sector2Min && s < p.Sector2Max);
        }
    }

    /// <summary>What to do with a location's [m_minDistance, m_maxDistance] window (vanilla rejects every candidate outside it, ZoneSystem.cs:1952-1963; 0 = unbounded).</summary>
    public enum WindowFit { Unchanged, Scaled, StillUnreachable }

    public static class LocationWindow
    {
        /// <summary>
        /// A window that cannot touch the new biome's cells [cellMin, cellMax] (metres from the origin) is scaled by radius / 10000, the factor Expand World Size applies to location
        /// distances when Expand World Data is absent (ExpandWorldSize/features/Locations.cs, EWS-1.45-COMPAT-FACTS.md). The Wastes' windows are 0.77 R .. R written for R = 10000.
        /// Returns Unchanged if the window already reaches the cells (or the radius is 10000), Scaled with the new values, StillUnreachable if even the scaled window misses them.
        /// </summary>
        public static WindowFit Fit(float min, float max, float cellMin, float cellMax, float radius, out float newMin, out float newMax)
        {
            newMin = min; newMax = max;
            if (Reaches(min, max, cellMin, cellMax)) return WindowFit.Unchanged;
            float k = radius / 10000f;
            if (!(k > 0f) || Math.Abs(k - 1f) < 1e-6f) return WindowFit.StillUnreachable;
            float nmin = min * k, nmax = max == 0f ? 0f : max * k;
            if (!Reaches(nmin, nmax, cellMin, cellMax)) return WindowFit.StillUnreachable;
            newMin = nmin; newMax = nmax;
            return WindowFit.Scaled;
        }

        public static bool Reaches(float min, float max, float cellMin, float cellMax) => (max == 0f || max >= cellMin) && min <= cellMax;
    }
}
