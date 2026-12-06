// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BiomeUpgrade.Core
{
    public enum PinChoice { None, A, B }

    public sealed class PlanInput
    {
        /// <summary>Snapshot of the generated zones (ZoneSystem.m_generatedZones at cutover). Never the live set.</summary>
        public ISet<ZoneId> Generated;
        /// <summary>Real world radius in metres (before the EWS stretch).</summary>
        public float RealRadius = 10000f;
        /// <summary>The new biome's geometry on real metres (the rule minus its altitude test, which needs the world). May be null = nothing.</summary>
        public Func<float, float, bool> InsideRegion;
        public int PaddingZones = 2;
    }

    public sealed class PlanReport
    {
        public float RealRadius, InnerRadiusReal;
        public int PaddingZones;
        public int GeneratedTotal, GeneratedInRegionRaw, GeneratedInRegionPadded;
        public int RegionZones;
        public double RegionAreaKm2;
        public double OptionALostKm2, OptionBLostKm2;
        public int OptionAZonesLost, OptionBHoleZones;
        public ZoneId[] Holes = new ZoneId[0];
        public PinChoice Recommendation;

        public double OptionALostPct => RegionAreaKm2 > 0 ? 100.0 * OptionALostKm2 / RegionAreaKm2 : 0.0;
        public double OptionBLostPct => RegionAreaKm2 > 0 ? 100.0 * OptionBLostKm2 / RegionAreaKm2 : 0.0;

        static string F(double v, string fmt) => v.ToString(fmt, CultureInfo.InvariantCulture);

        /// <summary>Stable text (golden-tested): invariant culture, fixed formats, LF line ends.</summary>
        public string Render()
        {
            var sb = new StringBuilder();
            sb.Append("BiomeUpgrade plan\n");
            sb.Append("  world radius (real): ").Append(F(RealRadius, "0")).Append(" m, padding ").Append(PaddingZones).Append(" zones\n");
            sb.Append("  generated zones: ").Append(GeneratedTotal).Append("\n");
            sb.Append("  new biome region: ").Append(RegionZones).Append(" zones, about ").Append(F(RegionAreaKm2, "0.00")).Append(" km2\n");
            sb.Append("  generated zones inside the region: ").Append(GeneratedInRegionRaw).Append(" (").Append(GeneratedInRegionPadded).Append(" with padding)\n");
            sb.Append("  option A (inner radius ").Append(F(InnerRadiusReal, "0")).Append(" m): loses ").Append(F(OptionALostKm2, "0.00")).Append(" km2 (")
              .Append(F(OptionALostPct, "0.0")).Append("% of the region)\n");
            sb.Append("  option B (holes): ").Append(OptionBHoleZones).Append(" zones, loses ").Append(F(OptionBLostKm2, "0.00")).Append(" km2 (")
              .Append(F(OptionBLostPct, "0.0")).Append("% of the region)\n");
            switch (Recommendation)
            {
                case PinChoice.None: sb.Append("  recommendation: no pin needed, no generated zone touches the region\n"); break;
                case PinChoice.A: sb.Append("  recommendation: A (smaller loss, or equal and simpler)\n"); break;
                default: sb.Append("  recommendation: B (smaller loss)\n"); break;
            }
            return sb.ToString();
        }
    }

    public static class UpgradePlanner
    {
        // Area estimate: a 3x3 sample grid per zone (centre of each ninth). Protection ("does this zone touch the region?"): a 5x5 grid with the
        // zone edge included (generated zones only, so it is cheap and conservative).
        private const float Third = 64f / 3f;
        private static readonly float[] AreaOffsets = { -Third, 0f, Third };
        private static readonly float[] TouchOffsets = { -32f, -16f, 0f, 16f, 32f };

        public static PlanReport Plan(PlanInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var rep = new PlanReport { RealRadius = input.RealRadius, PaddingZones = input.PaddingZones };
            var gen = input.Generated ?? new HashSet<ZoneId>();
            rep.GeneratedTotal = gen.Count;
            if (input.InsideRegion == null) { rep.Recommendation = PinChoice.None; return rep; }
            double r = input.RealRadius, r2 = r * r;
            int pad = Math.Max(0, input.PaddingZones);

            // 1. region area on the whole disc (zone-granular sampling)
            int zr = (int)Math.Ceiling(r / 64.0) + 1;
            var inside = new Func<float, float, bool>((x, z) => (double)x * x + (double)z * z <= r2 && input.InsideRegion(x, z));
            double regionSamples = 0;
            for (int zx = -zr; zx <= zr; zx++)
                for (int zy = -zr; zy <= zr; zy++)
                {
                    int n = AreaSamples(zx, zy, inside);
                    if (n > 0) { regionSamples += n; rep.RegionZones++; }
                }
            const double perSampleKm2 = 64.0 * 64.0 / 9.0 / 1.0e6;
            rep.RegionAreaKm2 = regionSamples * perSampleKm2;

            // 2. generated zones that touch the region, then padded (Chebyshev square), keeping the zones that touch the region too
            var raw = new List<ZoneId>();
            foreach (var z in gen) if (Touches(z, inside)) raw.Add(z);
            rep.GeneratedInRegionRaw = raw.Count;
            var padded = new HashSet<ZoneId>();
            foreach (var z in raw)
                for (int dx = -pad; dx <= pad; dx++)
                    for (int dy = -pad; dy <= pad; dy++)
                    {
                        var p = new ZoneId(z.X + dx, z.Y + dy);
                        if (!padded.Contains(p) && Touches(p, inside)) padded.Add(p);
                    }
            rep.GeneratedInRegionPadded = padded.Count;
            var holes = new ZoneId[padded.Count];
            padded.CopyTo(holes);
            Array.Sort(holes);
            rep.Holes = holes;
            rep.OptionBHoleZones = holes.Length;

            // 3. option B: the holes themselves
            double bSamples = 0;
            foreach (var z in holes) bSamples += AreaSamples(z.X, z.Y, inside);
            rep.OptionBLostKm2 = bSamples * perSampleKm2;

            // 4. option A: smallest circle (whole metres) around the origin that holds every padded zone's far corner; everything of the region inside it is lost
            double far2 = 0;
            foreach (var z in holes)
            {
                double fx = Math.Abs(z.CenterX) + 32.0, fz = Math.Abs(z.CenterZ) + 32.0;
                double d2 = fx * fx + fz * fz;
                if (d2 > far2) far2 = d2;
            }
            double inner = holes.Length == 0 ? 0.0 : Math.Ceiling(Math.Sqrt(far2));
            rep.InnerRadiusReal = (float)inner;
            double inner2 = inner * inner;
            var insideA = new Func<float, float, bool>((x, z) => (double)x * x + (double)z * z <= inner2 && inside(x, z));
            double aSamples = 0; int aZones = 0;
            if (holes.Length > 0)
            {
                int ar = (int)Math.Ceiling(inner / 64.0) + 1;
                for (int zx = -ar; zx <= ar; zx++)
                    for (int zy = -ar; zy <= ar; zy++)
                    {
                        int n = AreaSamples(zx, zy, insideA);
                        if (n > 0) { aSamples += n; aZones++; }
                    }
            }
            rep.OptionALostKm2 = aSamples * perSampleKm2;
            rep.OptionAZonesLost = aZones;

            // 5. recommendation: the smaller loss; B only when strictly smaller (A is a single number and simpler); nothing when no zone touches
            rep.Recommendation = holes.Length == 0 ? PinChoice.None : (bSamples < aSamples ? PinChoice.B : PinChoice.A);
            return rep;
        }

        /// <summary>Build the persistable state for the chosen option (None gives Upgraded with Pin None).</summary>
        public static UpgradeState MakeState(PlanReport rep, PinChoice choice, string biomeName, string worldName, int seed, long cutoverUtcTicks, string note = "")
        {
            if (rep == null) throw new ArgumentNullException(nameof(rep));
            switch (choice)
            {
                case PinChoice.A:
                    return new UpgradeState(WorldMode.Upgraded, biomeName, worldName, seed, rep.RealRadius, PinKind.InnerRadius, rep.InnerRadiusReal, null, rep.PaddingZones, cutoverUtcTicks, note);
                case PinChoice.B:
                    return new UpgradeState(WorldMode.Upgraded, biomeName, worldName, seed, rep.RealRadius, PinKind.Holes, 0f, rep.Holes, rep.PaddingZones, cutoverUtcTicks, note);
                default:
                    return new UpgradeState(WorldMode.Upgraded, biomeName, worldName, seed, rep.RealRadius, PinKind.None, 0f, null, rep.PaddingZones, cutoverUtcTicks, note);
            }
        }

        private static int AreaSamples(int zx, int zy, Func<float, float, bool> inside)
        {
            float cx = zx * 64f, cz = zy * 64f; int n = 0;
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (inside(cx + AreaOffsets[i], cz + AreaOffsets[j])) n++;
            return n;
        }

        /// <summary>Does the zone (edge included, 5x5 sample grid) touch the region? Public so a caller can re-check zones generated while a plan was computed.</summary>
        public static bool TouchesRegion(ZoneId z, Func<float, float, bool> inside) => Touches(z, inside);

        private static bool Touches(ZoneId z, Func<float, float, bool> inside)
        {
            float cx = z.CenterX, cz = z.CenterZ;
            for (int i = 0; i < 5; i++) for (int j = 0; j < 5; j++) if (inside(cx + TouchOffsets[i], cz + TouchOffsets[j])) return true;
            return false;
        }
    }
}
