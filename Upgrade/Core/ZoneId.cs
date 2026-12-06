// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;

namespace BiomeUpgrade.Core
{
    /// <summary>
    /// Vanilla zone = 64 m cell with the same arithmetic as ZoneSystem.GetZone (Decompiled_1.0.21/assembly_valheim/ZoneSystem.cs:2973-2978):
    ///   x = Utils.FloorToInt((float)(((double)point.x + 32.0) / 64.0)), same for z.
    /// Utils.FloorToInt is `(int)(f + 64000f) - 64000` (assembly_utils.decompiled.cs:12756-12759): FLOAT arithmetic, so it is mirrored exactly,
    /// including its behaviour a hair below an integer (see docs/FACTS-core.md). Zone (0,0) is centred on the origin, zone n on n * 64 m.
    /// </summary>
    public readonly struct ZoneId : IEquatable<ZoneId>, IComparable<ZoneId>
    {
        public const float ZoneSize = 64f;
        public readonly int X, Y;

        public ZoneId(int x, int y) { X = x; Y = y; }

        /// <summary>Vanilla Utils.FloorToInt, bit for bit.</summary>
        public static int FloorToInt(float f) => (int)(f + 64000f) - 64000;

        public static int ZoneCoord(float world) => FloorToInt((float)(((double)world + 32.0) / 64.0));

        public static ZoneId FromWorld(float worldX, float worldZ) => new ZoneId(ZoneCoord(worldX), ZoneCoord(worldZ));

        /// <summary>World X of the zone centre (ZoneSystem.GetZonePos).</summary>
        public float CenterX => X * ZoneSize;
        /// <summary>World Z of the zone centre.</summary>
        public float CenterZ => Y * ZoneSize;

        public bool Equals(ZoneId o) => X == o.X && Y == o.Y;
        public override bool Equals(object o) => o is ZoneId z && Equals(z);
        public override int GetHashCode() => unchecked(X * 73856093 ^ Y * 19349663);
        public int CompareTo(ZoneId o) => X != o.X ? X.CompareTo(o.X) : Y.CompareTo(o.Y);
        public override string ToString() => "(" + X + "," + Y + ")";
        public static bool operator ==(ZoneId a, ZoneId b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(ZoneId a, ZoneId b) => !(a == b);
    }

    public enum WorldMode : byte { Off = 0, Native = 1, Upgraded = 2 }
    public enum PinKind : byte { None = 0, InnerRadius = 1, Holes = 2 }
}
