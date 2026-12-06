// SPDX-License-Identifier: MIT
using System;

namespace BiomeUpgrade.LabSupport
{
    /// <summary>
    /// The Wastes' wedge predicate, game-free, replicating what Expand World Data does for the two "wastes" rows of
    /// ~/WubarrkCODING/DesertWastes/WorldConfig/expand_world_wastes.yaml (minDistance 0.77, minSector 0.1667..0.3333 and 0.6667..0.8333, minAltitude -26):
    /// ExpandWorldData/features/Biomes.cs GetEntry (:295-352) with the defaults of Configuration (config/Configuration.cs:133-144) and WorldEntry (world/WorldData.cs:71-117).
    /// REFERENCE ONLY, for the lab: it is NOT part of the plugin and it is not The Wastes' own rule.
    ///   distance:  m = |(x,z)| (real metres, EWD multiplies the EWS-divided coordinates back by the stretch);  m &gt; 0.77 R + sin(angle * 20) * 100  (wiggle frequency 20, width 100 m)
    ///   sector:    angle = atan2(x, z); s = (angle + pi) / (2 pi); s += sin(m / 500) * 0.01; wrapped into [0,1); s in [0.1667, 0.3333) or [0.6667, 0.8333)
    ///   altitude:  baseAltitude (GetBaseHeight * 200 - 30) &gt; -26, strictly (EWD skips a row when minAltitude &gt;= altitude)
    ///   outside the world: m &gt; total radius (R + 500) answers no.
    /// The poles (ashlands/deepnorth rows) come first in the yaml; the plugin's relabel never overrides vanilla AshLands/DeepNorth, which has the same effect.
    /// atan2/sin are computed in double and rounded to float like Mathf does, so a point within ~1e-6 of a sector border can differ from the game (to verify in game).
    /// </summary>
    public static class WastesWedgeGeometry
    {
        public const float MinDistanceFraction = 0.77f;
        public const float MinAltitude = -26f;
        public const float WiggleFrequency = 20f, WiggleWidth = 100f, SectorWiggleLength = 500f, SectorWiggleWidth = 0.01f;
        public const float EdgeSize = 500f;

        public static bool Inside(float x, float z, float baseAltitude, float radius)
            => Inside(x, z, baseAltitude, radius, radius + EdgeSize, WiggleFrequency, WiggleWidth, SectorWiggleLength, SectorWiggleWidth);

        public static bool Inside(float x, float z, float baseAltitude, float radius, float totalRadius,
            float wiggleFrequency, float wiggleWidth, float sectorWiggleLength, float sectorWiggleWidth)
        {
            float m = (float)Math.Sqrt((double)x * x + (double)z * z);
            if (m > totalRadius) return false;
            if (MinAltitude >= baseAltitude) return false;
            float worldAngle = (float)Math.Atan2(x, z);
            float min = MinDistanceFraction * radius;
            if (min > 0f && wiggleWidth > 0f) min += (float)Math.Sin((double)worldAngle * wiggleFrequency) * wiggleWidth;
            if (!(m > min)) return false;
            float s = (worldAngle + (float)Math.PI) / 2f / (float)Math.PI;
            if (sectorWiggleWidth > 0f) s += (float)Math.Sin(m / sectorWiggleLength) * sectorWiggleWidth;
            if (s < 0f) s += 1f;
            if (s >= 1f) s -= 1f;
            return (s >= 0.1667f && s < 0.3333f) || (s >= 0.6667f && s < 0.8333f);
        }
    }
}
