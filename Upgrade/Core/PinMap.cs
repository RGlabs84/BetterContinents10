// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System.Collections.Generic;

namespace BiomeUpgrade.Core
{
    /// <summary>
    /// The frozen snapshot ("pin"): which real-metre points keep the pre-upgrade (legacy) answer. Built once from a state, immutable, O(1) and
    /// allocation-free per query, so it is safe on heightmap-builder threads. Holes are stored as a bitset over their bounding box (HashSet fallback
    /// for an absurd box, still allocation-free to query).
    /// </summary>
    public sealed class PinMap
    {
        private readonly PinKind _kind;
        private readonly double _r2;
        private readonly int _minX, _minY, _w, _h;
        private readonly ulong[] _bits;
        private readonly HashSet<ZoneId> _set;

        public PinKind Kind => _kind;

        public PinMap(UpgradeState state)
        {
            _kind = state == null ? PinKind.None : state.Pin;
            if (state == null) return;
            if (_kind == PinKind.InnerRadius)
            {
                double r = state.InnerRadiusReal;
                _r2 = r > 0 ? r * r : -1.0;
            }
            else if (_kind == PinKind.Holes && state.HoleZones.Length > 0)
            {
                int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
                foreach (var z in state.HoleZones)
                {
                    if (z.X < minX) minX = z.X; if (z.X > maxX) maxX = z.X;
                    if (z.Y < minY) minY = z.Y; if (z.Y > maxY) maxY = z.Y;
                }
                long w = (long)maxX - minX + 1, h = (long)maxY - minY + 1;
                if (w * h <= (1L << 26))
                {
                    _minX = minX; _minY = minY; _w = (int)w; _h = (int)h;
                    _bits = new ulong[(int)((w * h + 63) / 64)];
                    foreach (var z in state.HoleZones)
                    {
                        long idx = (long)(z.Y - minY) * _w + (z.X - minX);
                        _bits[(int)(idx >> 6)] |= 1UL << (int)(idx & 63);
                    }
                }
                else _set = new HashSet<ZoneId>(state.HoleZones);
            }
            else _kind = PinKind.None;   // Holes with no zones pins nothing
        }

        /// <summary>true = this point keeps the legacy answer. Real (pre-stretch) metres.</summary>
        public bool IsPinned(float realX, float realZ)
        {
            switch (_kind)
            {
                case PinKind.InnerRadius:
                    return (double)realX * realX + (double)realZ * realZ <= _r2;
                case PinKind.Holes:
                    int zx = ZoneId.ZoneCoord(realX), zy = ZoneId.ZoneCoord(realZ);
                    if (_bits != null)
                    {
                        int dx = zx - _minX, dy = zy - _minY;
                        if ((uint)dx >= (uint)_w || (uint)dy >= (uint)_h) return false;
                        long idx = (long)dy * _w + dx;
                        return (_bits[(int)(idx >> 6)] & (1UL << (int)(idx & 63))) != 0;
                    }
                    return _set != null && _set.Contains(new ZoneId(zx, zy));
                default:
                    return false;
            }
        }
    }
}
