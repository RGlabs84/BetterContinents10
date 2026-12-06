using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BiomeUpgrade.Core;
using BiomeUpgrade.LabSupport;

namespace BiomeUpgrade.Core.Tests
{
    /// <summary>Plain-assert harness. Every section ends "N pass of N" or FAIL; a deliberately broken control proves the harness can fail.</summary>
    internal static class H
    {
        public static int Pass, Fail;
        public static int SecPass, SecFail;
        public static readonly List<string> Failures = new List<string>();
        public static string Section = "";

        public static void Begin(string name) { Section = name; SecPass = SecFail = 0; }
        public static void Check(string what, bool ok, string detail = null)
        {
            if (ok) { Pass++; SecPass++; }
            else { Fail++; SecFail++; Failures.Add(Section + ": " + what + (detail != null ? " [" + detail + "]" : "")); }
        }
        public static void End()
        {
            int n = SecPass + SecFail;
            Console.WriteLine("  " + (SecFail == 0 ? "PASS" : "FAIL") + "  " + Section + ": " + SecPass + " pass of " + n + (SecFail == 0 ? "" : ", " + SecFail + " FAILED"));
        }
    }

    internal static class Program
    {
        static int Main()
        {
            Console.WriteLine("BiomeUpgrade Core.Tests");
            ZoneMath();
            Codec();
            Pin();
            Planner();
            Determinism();
            Wedge();
            Overlay();
            Builtin();
            Poles();
            int controlFailures = Control();

            Console.WriteLine();
            foreach (var f in H.Failures) Console.WriteLine("  FAILED CHECK  " + f);
            int total = H.Pass + H.Fail;
            // The control section must have produced failures of its own (kept out of the totals above) or the harness is blind.
            bool controlOk = controlFailures >= 5;
            Console.WriteLine((controlOk ? "  PASS" : "  FAIL") + "  control: harness detected " + controlFailures + " of 5 deliberately broken checks");
            bool ok = H.Fail == 0 && controlOk;
            Console.WriteLine((ok ? "RESULT PASS: " : "RESULT FAIL: ") + H.Pass + " pass of " + total + " checks (+ control " + controlFailures + " of 5 broken checks caught)");
            return ok ? 0 : 1;
        }

        // ------------------------------------------------------------------------------------------------ zone math
        static int NaiveEightComponents(bool[,] m)
        {
            int nx = m.GetLength(0), ny = m.GetLength(1), c = 0; var seen = new bool[nx, ny];
            for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++)
            {
                if (!m[x, y] || seen[x, y]) continue;
                c++; var st = new Stack<(int, int)>(); st.Push((x, y)); seen[x, y] = true;
                while (st.Count > 0) { var (a, b) = st.Pop(); for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { int u = a + dx, v = b + dy; if (u >= 0 && v >= 0 && u < nx && v < ny && m[u, v] && !seen[u, v]) { seen[u, v] = true; st.Push((u, v)); } } }
            }
            return c;
        }

        static int NaiveZone(float w) => (int)(w / 64f);          // WRONG on purpose: truncation and no +32 offset (used by the control)

        static void ZoneMath()
        {
            H.Begin("zone math (vs ZoneSystem.GetZone: floor((v+32)/64))");
            // table (hand computed from floor((v+32)/64))
            var table = new (float v, int z)[]
            {
                (0f, 0), (31.8f, 0), (32f, 1), (-32f, 0), (-32.2f, -1), (-95.8f, -1), (-96f, -1), (-96.2f, -2), (95.8f, 1), (96f, 2),
                (20000f, 313), (-20000f, -312), (63f, 1), (-63f, -1), (10240f, 160), (10207.8f, 159), (10208f, 160),
                // vanilla quirk (Utils.FloorToInt adds 64000f in float): the last ~0.125 m below a border already belongs to the next zone
                (31.99f, 1), (-32.01f, 0), (95.99f, 2), (-96.01f, -1),
            };
            foreach (var t in table)
                H.Check("ZoneCoord(" + t.v.ToString(CultureInfo.InvariantCulture) + ") == " + t.z, ZoneId.ZoneCoord(t.v) == t.z, "got " + ZoneId.ZoneCoord(t.v));
            // FromWorld pairs and centres
            var a = ZoneId.FromWorld(-100.5f, 4000f);
            H.Check("FromWorld(-100.5, 4000) == (-2, 63)", a.X == -2 && a.Y == 63, a.ToString());
            H.Check("CenterX/CenterZ of (160,-3)", new ZoneId(160, -3).CenterX == 10240f && new ZoneId(160, -3).CenterZ == -192f);
            // Away from the borders the mirrored vanilla formula must equal the exact double floor.
            int mism = 0, n = 0;
            var rng = new Random(12345);
            for (int i = 0; i < 200000; i++)
            {
                float v = (float)((rng.NextDouble() * 2 - 1) * 21000.0);
                double q = ((double)v + 32.0) / 64.0;
                if (Math.Abs(q - Math.Round(q)) < 0.004) continue;   // the float FloorToInt quirk lives within 0.002 below a border (0.125 m)
                n++;
                if (ZoneId.ZoneCoord(v) != (int)Math.Floor(q)) mism++;
            }
            H.Check("ZoneCoord equals exact floor on " + n + " random points away from borders (0 differ)", mism == 0, mism + " differ");
            // every point inside a zone's +-31.99 box maps to that zone
            int bad = 0, m = 0;
            for (int zx = -320; zx <= 320; zx += 7)
                for (int zy = -320; zy <= 320; zy += 11)
                {
                    var z = new ZoneId(zx, zy);
                    foreach (var dx in new[] { -31.8f, -16f, 0f, 16f, 31.8f })
                        foreach (var dz in new[] { -31.8f, 0f, 31.8f })
                        { m++; if (ZoneId.FromWorld(z.CenterX + dx, z.CenterZ + dz) != z) bad++; }
                }
            H.Check("zone centre +- 31.8 m maps back to the zone on " + m + " points (0 differ)", bad == 0, bad + " differ");
            // hash set behaviour
            var hs = new HashSet<ZoneId> { new ZoneId(1, 2) };
            H.Check("ZoneId equality/hash in a HashSet", hs.Contains(new ZoneId(1, 2)) && !hs.Contains(new ZoneId(2, 1)));
            H.End();
        }

        // ------------------------------------------------------------------------------------------------ codec
        static UpgradeState Sample(PinKind pin)
        {
            var holes = pin == PinKind.Holes ? new[] { new ZoneId(5, 6), new ZoneId(-3, 2), new ZoneId(5, 6), new ZoneId(160, -2) } : null;
            return new UpgradeState(WorldMode.Upgraded, "wastes", "New Dawn éü", -123456, 20000f, pin, pin == PinKind.InnerRadius ? 7777.5f : 0f, holes, 2, 638000000000000000L, "note ✓ here");
        }

        static byte[] WithTail(UpgradeState s, int schema, byte[] tail, byte? modeOverride = null)
        {
            // rebuild a "newer writer" blob: same payload + extra tail, new schema, valid CRC
            var b = s.ToBytes();
            int len = BitConverter.ToInt32(b, 8);
            var payload = new byte[len + tail.Length];
            Buffer.BlockCopy(b, 12, payload, 0, len);
            Buffer.BlockCopy(tail, 0, payload, len, tail.Length);
            if (modeOverride.HasValue) payload[0] = modeOverride.Value;
            var all = new byte[12 + payload.Length + 4];
            Buffer.BlockCopy(b, 0, all, 0, 4);
            BitConverter.GetBytes(schema).CopyTo(all, 4);
            BitConverter.GetBytes(payload.Length).CopyTo(all, 8);
            payload.CopyTo(all, 12);
            BitConverter.GetBytes(UpgradeState.Crc32(all, 0, 12 + payload.Length)).CopyTo(all, 12 + payload.Length);
            return all;
        }

        static void Codec()
        {
            H.Begin("codec (bytes + JSON, forward compatibility)");
            foreach (var pin in new[] { PinKind.None, PinKind.InnerRadius, PinKind.Holes })
            {
                var s = Sample(pin);
                var b = s.ToBytes();
                var r = UpgradeState.FromBytes(b);
                H.Check("bytes round trip, pin " + pin, s.SameContent(r), r.ToString());
                H.Check("bytes deterministic, pin " + pin, b.SequenceEqual(s.ToBytes()));
                var j = s.ToJson();
                var rj = UpgradeState.FromJson(j);
                H.Check("json round trip, pin " + pin, s.SameContent(rj), j);
                H.Check("json -> bytes equals bytes, pin " + pin, rj.ToBytes().SequenceEqual(b));
            }
            var h = Sample(PinKind.Holes);
            H.Check("holes sorted and de-duplicated by the constructor (4 given, 3 unique)", h.HoleZones.Length == 3 && h.HoleZones[0] == new ZoneId(-3, 2) && h.HoleZones[2] == new ZoneId(160, -2));
            H.Check("writer schema is 1", h.ToBytes()[4] == 1 && UpgradeState.WriterSchema == 1);
            H.Check("unicode survives (world + note)", UpgradeState.FromBytes(h.ToBytes()).WorldName == "New Dawn éü" && UpgradeState.FromBytes(h.ToBytes()).Note == "note ✓ here");

            // forward compat: newer schema + unknown tail loads, content equal, schema reported as read
            var tail = new byte[] { 9, 8, 7, 6, 5, 4, 3, 2, 1, 0, 42 };
            foreach (int schema in new[] { 1, 2, 5, 99 })
            {
                var blob = WithTail(h, schema, tail);
                bool ok = UpgradeState.TryFromBytes(blob, out var rr, out var err);
                H.Check("schema " + schema + " with a " + tail.Length + "-byte unknown tail loads", ok && h.SameContent(rr) && rr.Schema == schema, err);
            }
            // a re-save of a newer-schema state is a schema-1 write
            { UpgradeState.TryFromBytes(WithTail(h, 3, tail), out var rr, out _); H.Check("re-save writes schema 1 again", rr != null && rr.ToBytes()[4] == 1); }
            // unknown mode/pin byte from a newer writer -> inert Off
            { UpgradeState.TryFromBytes(WithTail(h, 2, tail, modeOverride: 77), out var rr, out var err); H.Check("unknown mode byte reads as Off", rr != null && rr.Mode == WorldMode.Off, err); }
            // schema below 1 refused
            {
                var blob = WithTail(h, 0, tail);
                H.Check("schema 0 refused", !UpgradeState.TryFromBytes(blob, out _, out _));
                var bad = WithTail(h, -4, tail);
                H.Check("negative schema refused", !UpgradeState.TryFromBytes(bad, out _, out _));
            }
            // corruption
            {
                var b = h.ToBytes();
                var flip = (byte[])b.Clone(); flip[20] ^= 0x40;
                H.Check("flipped payload bit -> crc mismatch", !UpgradeState.TryFromBytes(flip, out _, out var e1) && e1.Contains("crc"), e1);
                var flipCrc = (byte[])b.Clone(); flipCrc[b.Length - 1] ^= 1;
                H.Check("flipped crc byte refused", !UpgradeState.TryFromBytes(flipCrc, out _, out _));
                var trunc = b.Take(b.Length - 5).ToArray();
                H.Check("truncated blob refused", !UpgradeState.TryFromBytes(trunc, out _, out _));
                H.Check("empty / null refused", !UpgradeState.TryFromBytes(new byte[0], out _, out _) && !UpgradeState.TryFromBytes(null, out _, out _));
                var magic = (byte[])b.Clone(); magic[0] = (byte)'X';
                H.Check("bad magic refused", !UpgradeState.TryFromBytes(magic, out _, out _));
                var lie = (byte[])b.Clone(); BitConverter.GetBytes(int.MaxValue).CopyTo(lie, 8);
                H.Check("lying payload length refused (no exception)", !UpgradeState.TryFromBytes(lie, out _, out _));
                var extra = b.Concat(new byte[] { 1, 2, 3 }).ToArray();
                H.Check("bytes after the crc are ignored", UpgradeState.TryFromBytes(extra, out var rx, out _) && h.SameContent(rx));
                // a hostile hole count that CRCs correctly but does not fit
                var hostile = WithTail(Sample(PinKind.None), 1, new byte[0]);
                int len = BitConverter.ToInt32(hostile, 8);
                BitConverter.GetBytes(int.MaxValue).CopyTo(hostile, 12 + len - 4);   // holeCount is the last int of a no-hole payload
                BitConverter.GetBytes(UpgradeState.Crc32(hostile, 0, 12 + len)).CopyTo(hostile, 12 + len);
                H.Check("hostile hole count with a valid crc refused", !UpgradeState.TryFromBytes(hostile, out _, out var eh) && eh.Contains("hole"), eh);
            }
            // JSON: unknown properties ignored, newer schema ok, bad schema refused
            {
                var j = "{\"schema\":4,\"mode\":\"Upgraded\",\"biome\":\"wastes\",\"world\":\"W\",\"seed\":7,\"realRadius\":20000,\"pin\":\"Holes\",\"innerRadiusReal\":0,\"paddingZones\":2,"
                      + "\"cutoverUtcTicks\":5,\"note\":\"n\",\"holeZones\":[1,2,3,4],\"somethingNew\":{\"a\":[1,2]},\"mode2\":12}";
                bool ok = UpgradeState.TryFromJson(j, out var s, out var err);
                H.Check("json schema 4 with unknown properties loads", ok && s.Schema == 4 && s.HoleZones.Length == 2 && s.Pin == PinKind.Holes && s.Seed == 7, err);
                H.Check("json schema 0 refused", !UpgradeState.TryFromJson(j.Replace("\"schema\":4", "\"schema\":0"), out _, out _));
                H.Check("json without schema refused", !UpgradeState.TryFromJson("{\"mode\":\"Native\"}", out _, out _));
                H.Check("json odd hole array refused", !UpgradeState.TryFromJson(j.Replace("[1,2,3,4]", "[1,2,3]"), out _, out _));
                H.Check("garbage json refused (no exception)", !UpgradeState.TryFromJson("{{{", out _, out _));
            }
            H.Check("Native() helper", UpgradeState.Native("wastes", "W", 1, 1000f, 0).Mode == WorldMode.Native);
            H.End();
        }

        // ------------------------------------------------------------------------------------------------ pin map
        static void Pin()
        {
            H.Begin("PinMap (inner radius, holes, padding, borders, allocation)");
            var ir = new UpgradeState(WorldMode.Upgraded, "wastes", "W", 1, 20000f, PinKind.InnerRadius, 1000f, null, 2, 0, "");
            var pm = new PinMap(ir);
            H.Check("inner radius: origin pinned", pm.IsPinned(0, 0));
            H.Check("inner radius: exactly r on the axis pinned", pm.IsPinned(1000f, 0) && pm.IsPinned(0, -1000f));
            H.Check("inner radius: just past r not pinned", !pm.IsPinned(1000.01f, 0) && !pm.IsPinned(0, 1000.01f));
            H.Check("inner radius: diagonal 707.1 pinned, 707.2 not", pm.IsPinned(707.1f, 707.1f) && !pm.IsPinned(707.2f, 707.2f));
            var zero = new PinMap(new UpgradeState(WorldMode.Upgraded, "w", "W", 1, 1f, PinKind.InnerRadius, 0f, null, 2, 0, ""));
            H.Check("inner radius 0 pins nothing (not even the origin)", !zero.IsPinned(0, 0));
            H.Check("null state / PinKind.None pin nothing", !new PinMap(null).IsPinned(0, 0) && !new PinMap(Sample(PinKind.None)).IsPinned(10, 10));

            // holes: borders. Zone (3,-2) covers x in [160,224), z in [-160,-96)
            var hs = new UpgradeState(WorldMode.Upgraded, "wastes", "W", 1, 20000f, PinKind.Holes, 0f, new[] { new ZoneId(3, -2), new ZoneId(0, 0), new ZoneId(-1, 0) }, 2, 0, "");
            var hm = new PinMap(hs);
            H.Check("holes: zone (0,0) interior pinned", hm.IsPinned(0, 0) && hm.IsPinned(31.8f, -31.8f) && hm.IsPinned(-31.8f, 31.8f));
            H.Check("holes: +32 edge belongs to the next zone, so (32, 0) is not pinned; neither is 31.99 (vanilla float quirk, last 0.125 m)", !hm.IsPinned(32f, 0) && !hm.IsPinned(31.99f, 0));
            H.Check("holes: -32 belongs to zone 0 (still pinned), -32.01 to zone -1 (a hole too), -96.01 to -2 (not)", hm.IsPinned(-32f, 0) && hm.IsPinned(-32.2f, 0) && !hm.IsPinned(-96.2f, 0));
            H.Check("holes: zone (3,-2) borders: x in [160,224), z in [-160,-96)", hm.IsPinned(160f, -160f) && hm.IsPinned(223.8f, -96.2f) && !hm.IsPinned(159.8f, -128f) && !hm.IsPinned(224f, -128f) && !hm.IsPinned(192f, -95.8f));
            H.Check("holes: far outside the bounding box not pinned", !hm.IsPinned(1e7f, 1e7f) && !hm.IsPinned(-1e7f, -1e7f));
            H.Check("holes: bounding box gap (zone (1,0)) not pinned", !hm.IsPinned(64f, 0) && !hm.IsPinned(96f - 0.01f, 0));
            var far = new PinMap(new UpgradeState(WorldMode.Upgraded, "w", "W", 1, 1f, PinKind.Holes, 0f, new[] { new ZoneId(-30000, -30000), new ZoneId(30000, 30000) }, 2, 0, ""));
            H.Check("holes: absurd bounding box uses the hash-set fallback and still answers", far.IsPinned(30000 * 64f, 30000 * 64f) && !far.IsPinned(0, 0));
            H.Check("holes with an empty list pin nothing", !new PinMap(new UpgradeState(WorldMode.Upgraded, "w", "W", 1, 1f, PinKind.Holes, 0f, null, 2, 0, "")).IsPinned(0, 0));

            // brute force: bitset answer == "ZoneId in set" on 200k random points
            var rng = new Random(777);
            var pts = new List<ZoneId>();
            for (int i = 0; i < 400; i++) pts.Add(new ZoneId(rng.Next(-60, 60), rng.Next(-60, 60)));
            var st = new UpgradeState(WorldMode.Upgraded, "w", "W", 1, 20000f, PinKind.Holes, 0f, pts.ToArray(), 2, 0, "");
            var set = new HashSet<ZoneId>(pts);
            var bm = new PinMap(st);
            int diff = 0;
            for (int i = 0; i < 200000; i++)
            {
                float x = (float)((rng.NextDouble() * 2 - 1) * 4400), z = (float)((rng.NextDouble() * 2 - 1) * 4400);
                if (bm.IsPinned(x, z) != set.Contains(ZoneId.FromWorld(x, z))) diff++;
            }
            H.Check("bitset equals set membership on 200000 random points (0 differ)", diff == 0, diff + " differ");
            // allocation free
            long before = GC.GetAllocatedBytesForCurrentThread();
            int hit = 0;
            for (int i = 0; i < 1000000; i++) { if (bm.IsPinned(i * 0.0043f - 2000f, 1500f - i * 0.003f)) hit++; if (pm.IsPinned(i * 0.001f, 5f)) hit++; }
            long after = GC.GetAllocatedBytesForCurrentThread();
            H.Check("IsPinned allocates 0 bytes over 2,000,000 calls", after - before == 0, (after - before) + " bytes (hits " + hit + ")");
            H.End();
        }

        // ------------------------------------------------------------------------------------------------ planner
        // Region: x >= 10000 within a 12000 m disc (a circular segment: area = R^2 acos(d/R) - d sqrt(R^2-d^2) = 18.0 km2).
        static bool Segment(float x, float z) => x >= 10000f;

        static HashSet<ZoneId> Gen(params (int x, int y)[] zs) { var h = new HashSet<ZoneId>(); foreach (var z in zs) h.Add(new ZoneId(z.x, z.y)); return h; }

        const string Golden =
            "BiomeUpgrade plan\n" +
            "  world radius (real): 12000 m, padding 2 zones\n" +
            "  generated zones: 5\n" +
            "  new biome region: GOLD_REGION\n" +
            "  generated zones inside the region: 3 (GOLD_PADDED with padding)\n" +
            "  option A (inner radius GOLD_RADIUS m): loses GOLD_A\n" +
            "  option B (holes): GOLD_PADDED zones, loses GOLD_B\n" +
            "  recommendation: B (smaller loss)\n";

        static void Planner()
        {
            H.Begin("planner (options A/B, report, golden text)");
            var gen = Gen((0, 0), (1, 1), (160, 0), (161, 0), (160, 1));    // 3 touch the region (zone 160 = 10240 m)
            var rep = UpgradePlanner.Plan(new PlanInput { Generated = gen, RealRadius = 12000f, InsideRegion = Segment, PaddingZones = 2 });
            H.Check("generated total counted", rep.GeneratedTotal == 5);
            H.Check("generated inside region (raw) = 3", rep.GeneratedInRegionRaw == 3, "" + rep.GeneratedInRegionRaw);
            // independent oracle for the padded set: dilate the 3 raw zones by 2 with plain loops, keep the zones that reach x >= 10000 (zone x >= 156: 9952..10016 touches)
            var oracle = new HashSet<ZoneId>();
            foreach (var z in new[] { new ZoneId(160, 0), new ZoneId(161, 0), new ZoneId(160, 1) })
                for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++) { var p = new ZoneId(z.X + dx, z.Y + dy); if (p.X * 64 + 32 >= 10000) oracle.Add(p); }
            H.Check("padded count equals the independent oracle (" + oracle.Count + ")", rep.GeneratedInRegionPadded == oracle.Count && rep.Holes.Length == oracle.Count, rep.GeneratedInRegionPadded + " vs " + oracle.Count);
            H.Check("hole zones equal the oracle set and are sorted", rep.Holes.All(oracle.Contains) && rep.Holes.SequenceEqual(rep.Holes.OrderBy(z => z)));
            double analytic = 12000.0 * 12000.0 * Math.Acos(10000.0 / 12000.0) - 10000.0 * Math.Sqrt(12000.0 * 12000.0 - 1e8);
            H.Check("region area within 1% of the analytic segment " + (analytic / 1e6).ToString("0.00", CultureInfo.InvariantCulture) + " km2",
                Math.Abs(rep.RegionAreaKm2 * 1e6 - analytic) / analytic < 0.01, rep.RegionAreaKm2.ToString(CultureInfo.InvariantCulture));
            H.Check("option B loss = holes x 4096 m2 (full zones inside the half plane): " + rep.OptionBHoleZones, Math.Abs(rep.OptionBLostKm2 - rep.OptionBHoleZones * 4096.0 / 1e6) < 0.002, "" + rep.OptionBLostKm2);
            H.Check("option B loss > 0 and < option A loss (cluster far from origin)", rep.OptionBLostKm2 > 0 && rep.OptionBLostKm2 < rep.OptionALostKm2, rep.OptionBLostKm2 + " vs " + rep.OptionALostKm2);
            // inner radius: farthest padded corner: zone (163,2) centre (10432,128) -> corner (10464,160)?; recompute by brute force
            double far = rep.Holes.Max(z => Math.Sqrt(Math.Pow(Math.Abs(z.CenterX) + 32, 2) + Math.Pow(Math.Abs(z.CenterZ) + 32, 2)));
            H.Check("option A radius = ceil(farthest far corner) = " + Math.Ceiling(far), rep.InnerRadiusReal == (float)Math.Ceiling(far), "" + rep.InnerRadiusReal);
            // all padded zones lie inside option A's circle: pin map agrees
            var stA = UpgradePlanner.MakeState(rep, PinChoice.A, "wastes", "W", 1, 0);
            var pmA = new PinMap(stA);
            H.Check("every generated zone sample (raw zones, 25 points each) is pinned under option A", gen.Where(z => z.X >= 156).All(z => Pts(z).All(p => pmA.IsPinned(p.x, p.z))));
            var stB = UpgradePlanner.MakeState(rep, PinChoice.B, "wastes", "W", 1, 0);
            var pmB = new PinMap(stB);
            H.Check("every generated zone sample (raw zones, 25 points each) is pinned under option B", gen.Where(z => z.X >= 156).All(z => Pts(z).All(p => pmB.IsPinned(p.x, p.z))));
            H.Check("MakeState A/B are Upgraded with the right pin kinds", stA.Mode == WorldMode.Upgraded && stA.Pin == PinKind.InnerRadius && stB.Pin == PinKind.Holes && stB.HoleZones.Length == oracle.Count);
            H.Check("MakeState state survives the codec", UpgradeState.FromBytes(stB.ToBytes()).SameContent(stB));
            H.Check("recommendation is B (strictly smaller loss)", rep.Recommendation == PinChoice.B);

            // golden text: placeholders filled from the measured report, then the whole text compared with the pinned literal below
            string text = rep.Render();
            string expect = Golden.Replace("GOLD_REGION", rep.RegionZones + " zones, about " + rep.RegionAreaKm2.ToString("0.00", CultureInfo.InvariantCulture) + " km2")
                .Replace("GOLD_PADDED", rep.GeneratedInRegionPadded.ToString())
                .Replace("GOLD_RADIUS", rep.InnerRadiusReal.ToString("0", CultureInfo.InvariantCulture))
                .Replace("GOLD_A", rep.OptionALostKm2.ToString("0.00", CultureInfo.InvariantCulture) + " km2 (" + rep.OptionALostPct.ToString("0.0", CultureInfo.InvariantCulture) + "% of the region)")
                .Replace("GOLD_B", rep.OptionBLostKm2.ToString("0.00", CultureInfo.InvariantCulture) + " km2 (" + rep.OptionBLostPct.ToString("0.0", CultureInfo.InvariantCulture) + "% of the region)");
            H.Check("Render() text has the golden shape", text == expect, "\n" + text);
            // the numbers themselves are pinned in a literal so a change of the sampling or the format breaks this
            H.Check("Render() fixed literal (GoldenLiteral)", text == GoldenLiteral, "\n" + text);

            // empty cases
            var none = UpgradePlanner.Plan(new PlanInput { Generated = Gen((0, 0), (1, 1)), RealRadius = 12000f, InsideRegion = Segment });
            H.Check("no generated zone touches the region: recommendation None, 0 holes, 0 loss", none.Recommendation == PinChoice.None && none.Holes.Length == 0 && none.OptionALostKm2 == 0 && none.OptionBLostKm2 == 0 && none.InnerRadiusReal == 0);
            H.Check("None report says no pin needed", none.Render().Contains("no pin needed"));
            H.Check("MakeState None gives Upgraded with Pin None", UpgradePlanner.MakeState(none, PinChoice.None, "w", "W", 1, 0).Pin == PinKind.None);
            var nullRegion = UpgradePlanner.Plan(new PlanInput { Generated = gen, RealRadius = 12000f, InsideRegion = null });
            H.Check("no region: nothing to protect", nullRegion.Recommendation == PinChoice.None && nullRegion.RegionZones == 0);
            var nullGen = UpgradePlanner.Plan(new PlanInput { Generated = null, RealRadius = 12000f, InsideRegion = Segment });
            H.Check("null generated set treated as empty", nullGen.GeneratedTotal == 0 && nullGen.Recommendation == PinChoice.None);
            // zone beyond the radius: region is clipped to the disc, so a generated zone entirely outside the disc is not "in the region"
            var outside = UpgradePlanner.Plan(new PlanInput { Generated = Gen((190, 0)), RealRadius = 12000f, InsideRegion = Segment });   // x = 12160: outside the 12000 disc
            H.Check("generated zone outside the radius is not in the region", outside.GeneratedInRegionRaw == 0, "" + outside.GeneratedInRegionRaw);
            // border zone: zone 156 spans 9952..10016, touches x >= 10000 only through its east edge
            var edge = UpgradePlanner.Plan(new PlanInput { Generated = Gen((156, 0)), RealRadius = 12000f, InsideRegion = Segment, PaddingZones = 0 });
            H.Check("a zone that only touches the region on its east part counts (padding 0)", edge.GeneratedInRegionRaw == 1 && edge.Holes.Length == 1);
            var edge2 = UpgradePlanner.Plan(new PlanInput { Generated = Gen((155, 0)), RealRadius = 12000f, InsideRegion = Segment, PaddingZones = 0 });   // 9888..9952
            H.Check("a zone fully west of the region does not count", edge2.GeneratedInRegionRaw == 0);
            // equal loss (a single zone at the equator edge) prefers A (simpler)
            var tie = UpgradePlanner.Plan(new PlanInput { Generated = Gen((160, 0)), RealRadius = 12000f, InsideRegion = (x, z) => Math.Abs(x - 10240f) <= 32f && Math.Abs(z) <= 32f, PaddingZones = 0 });
            H.Check("tie recommends A", tie.Recommendation == PinChoice.A || tie.OptionBLostKm2 < tie.OptionALostKm2, tie.Recommendation + " " + tie.OptionALostKm2 + " " + tie.OptionBLostKm2);
            H.End();
        }

        static IEnumerable<(float x, float z)> Pts(ZoneId z)
        {
            foreach (var dx in new[] { -32f, -16f, 0f, 16f, 31.99f }) foreach (var dz in new[] { -32f, -16f, 0f, 16f, 31.99f }) yield return (z.CenterX + dx, z.CenterZ + dz);
        }

        // Filled in after the first measured run was reviewed by hand against the analytic area (see docs/FACTS-core.md, "planner golden").
        const string GoldenLiteral = "BiomeUpgrade plan\n" +
            "  world radius (real): 12000 m, padding 2 zones\n" +
            "  generated zones: 5\n" +
            "  new biome region: 4638 zones, about 18.08 km2\n" +
            "  generated zones inside the region: 3 (35 with padding)\n" +
            "  option A (inner radius 10466 m): loses 1.96 km2 (10.8% of the region)\n" +
            "  option B (holes): 35 zones, loses 0.14 km2 (0.8% of the region)\n" +
            "  recommendation: B (smaller loss)\n";

        // ------------------------------------------------------------------------------------------------ determinism
        static void Determinism()
        {
            H.Begin("determinism (order, repeat)");
            var zs = new List<ZoneId>();
            var rng = new Random(5);
            for (int i = 0; i < 300; i++) zs.Add(new ZoneId(rng.Next(150, 185), rng.Next(-40, 40)));
            var a = UpgradePlanner.Plan(new PlanInput { Generated = new HashSet<ZoneId>(zs), RealRadius = 12000f, InsideRegion = Segment });
            zs.Reverse();
            var b = UpgradePlanner.Plan(new PlanInput { Generated = new HashSet<ZoneId>(zs), RealRadius = 12000f, InsideRegion = Segment });
            H.Check("same set in another insertion order gives identical Render()", a.Render() == b.Render());
            H.Check("same set gives identical state bytes (UpgradeState from the plan)", UpgradePlanner.MakeState(a, PinChoice.B, "w", "W", 1, 5).ToBytes().SequenceEqual(UpgradePlanner.MakeState(b, PinChoice.B, "w", "W", 1, 5).ToBytes()));
            var c = UpgradePlanner.Plan(new PlanInput { Generated = new HashSet<ZoneId>(zs), RealRadius = 12000f, InsideRegion = Segment });
            H.Check("repeat run identical", a.Render() == c.Render());
            // pin built from the same state twice answers the same on 100k points
            var st = UpgradePlanner.MakeState(a, PinChoice.B, "w", "W", 1, 5);
            var p1 = new PinMap(st); var p2 = new PinMap(UpgradeState.FromBytes(st.ToBytes()));
            int diff = 0;
            for (int i = 0; i < 100000; i++) { float x = (float)(rng.NextDouble() * 12000 - 1000), z = (float)(rng.NextDouble() * 6000 - 3000); if (p1.IsPinned(x, z) != p2.IsPinned(x, z)) diff++; }
            H.Check("PinMap from a state and from its decoded bytes agree on 100000 points (0 differ)", diff == 0, diff + " differ");
            H.End();
        }

        // ------------------------------------------------------------------------------------------------ the reference wedge (lab support)
        static void Wedge()
        {
            H.Begin("reference wedge rule (EWD wastes rows), R = 20000");
            const float R = 20000f;
            bool W(float x, float z, float alt = 10f) => WastesWedgeGeometry.Inside(x, z, alt, R);
            H.Check("due west at 17000 m, altitude 10: inside", W(-17000f, 0f));
            H.Check("due east at 17000 m, altitude 10: inside", W(17000f, 0f));
            H.Check("due north / due south at 17000 m: outside", !W(0f, 17000f) && !W(0f, -17000f));
            H.Check("west at 12000 m (inside 0.77 R = 15400): outside", !W(-12000f, 0f));
            H.Check("west at 15300 m: outside, at 15500: inside (the wiggle sin(20 * -pi/2) is 0 due west, so the border is 15400)", !W(-15300f, 0f) && W(-15500f, 0f));
            H.Check("west at 20300 m (past R, inside total radius 20500): inside", W(-20300f, 0f));
            H.Check("west at 20600 m (beyond R + 500): outside", !W(-20600f, 0f));
            H.Check("altitude -26 exactly: outside (EWD skips minAltitude >= altitude)", !W(-17000f, 0f, -26f));
            H.Check("altitude -25.9: inside", W(-17000f, 0f, -25.9f));
            double a25 = 25 * Math.PI / 180, a35 = 35 * Math.PI / 180;      // +-30 degrees about west, sector wiggle is about +-3.6 degrees
            H.Check("25 degrees off west: inside", W(-17000f * (float)Math.Cos(a25), 17000f * (float)Math.Sin(a25)) && W(-17000f * (float)Math.Cos(a25), -17000f * (float)Math.Sin(a25)));
            H.Check("35 degrees off west: outside", !W(-17000f * (float)Math.Cos(a35), 17000f * (float)Math.Sin(a35)) && !W(-17000f * (float)Math.Cos(a35), -17000f * (float)Math.Sin(a35)));
            // area share: the yaml comment says ~6.5% each, ~13% total of the map; the exact figure is (60/360) * (1 - 0.77^2) = 6.8% each
            var rng = new Random(2026); int n = 400000, hit = 0, tot = 0;
            while (tot < n)
            {
                double x = (rng.NextDouble() * 2 - 1) * R, z = (rng.NextDouble() * 2 - 1) * R;
                if (x * x + z * z > (double)R * R) continue;
                tot++; if (W((float)x, (float)z)) hit++;
            }
            double share = 100.0 * hit / tot;
            H.Check("wedge share of the disc is 13.6% +- 0.5 (measured " + share.ToString("0.00", CultureInfo.InvariantCulture) + "% over " + tot + " points)", Math.Abs(share - 13.58) < 0.5);
            H.Check("the wedge is empty inside 0.77 R - 100 m (0 hits on 100000 points)", Enumerable.Range(0, 100000).All(i => { double r = Math.Sqrt(rng.NextDouble()) * (0.77 * R - 101), t = rng.NextDouble() * 2 * Math.PI; return !W((float)(r * Math.Sin(t)), (float)(r * Math.Cos(t))); }));
            H.End();
        }

        // ------------------------------------------------------------------------------------------------ alt-biome grid overlay
        static void Overlay()
        {
            H.Begin("alt-biome grid overlay (labels, sector statistics)");
            var none = new bool[16, 16];
            GridOverlay.Label(none, out int c0);
            H.Check("an empty mask has 0 components", c0 == 0);
            var diag = new bool[8, 8]; diag[2, 2] = true; diag[3, 3] = true;
            var ld = GridOverlay.Label(diag, out int cd);
            H.Check("two cells touching only at a corner are 2 components (4-connectivity, as the game's flood fill)", cd == 2 && ld[2, 2] == 0 && ld[3, 3] == 1);
            var ell = new bool[10, 10]; for (int i = 2; i <= 6; i++) ell[2, i] = true; for (int i = 2; i <= 6; i++) ell[i, 6] = true;
            GridOverlay.Label(ell, out int ce);
            H.Check("an L shape is 1 component", ce == 1);
            var two = new bool[12, 12]; for (int x = 1; x <= 3; x++) for (int y = 1; y <= 3; y++) two[x, y] = true; for (int x = 7; x <= 9; x++) for (int y = 7; y <= 9; y++) two[x, y] = true;
            var lt = GridOverlay.Label(two, out int c2);
            H.Check("two separate blocks are 2 components, ids in scan order (y outer): first block 0, second 1", c2 == 2 && lt[1, 1] == 0 && lt[9, 9] == 1 && lt[5, 5] == -1);
            // random masks: label count and stats against an independent oracle
            var rng = new Random(99); int masksOk = 0, masks = 0, statsOk = 0, cellsOk = 0, cellsAll = 0;
            for (int t = 0; t < 60; t++)
            {
                int n = 40; var m = new bool[n, n]; var h = new float[n, n];
                for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) { m[x, y] = rng.NextDouble() < 0.38; h[x, y] = (float)(rng.NextDouble() * 100 - 20); }
                var lab = GridOverlay.Label(m, out int cnt);
                masks++; if (cnt == OracleComponents(m)) masksOk++;
                // every marked cell labelled, every unmarked -1, and 4-neighbours of equal marking share a label
                bool ok = true;
                for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
                {
                    cellsAll++; bool good = (m[x, y] == (lab[x, y] >= 0));
                    if (m[x, y] && x + 1 < n && m[x + 1, y] && lab[x + 1, y] != lab[x, y]) good = false;
                    if (m[x, y] && y + 1 < n && m[x, y + 1] && lab[x, y + 1] != lab[x, y]) good = false;
                    if (good) cellsOk++; else ok = false;
                }
                var nb = new List<(int, int, int)>();
                var st = GridOverlay.Stats(lab, cnt, h, (c, x, y) => nb.Add((c, x, y)));
                var o = OracleStats(lab, cnt, h, n, out int oracleNeighbours);
                bool same = nb.Count == oracleNeighbours;
                for (int c = 0; c < cnt && same; c++)
                    same = st[c].EdgeCount == o[c].EdgeCount && st[c].SumX == o[c].SumX && st[c].SumY == o[c].SumY && st[c].MaxX == o[c].MaxX && st[c].MaxY == o[c].MaxY
                           && st[c].MinX == 0 && st[c].MinY == 0 && st[c].HeightMin == o[c].HeightMin && st[c].HeightMax == o[c].HeightMax && st[c].Cells == o[c].Cells;
                if (same && ok) statsOk++;
            }
            H.Check("component count equals an independent flood fill on " + masks + " random masks (" + masksOk + " of " + masks + ")", masksOk == masks);
            H.Check("labels consistent with the mask and 4-neighbours on " + cellsAll + " cells (" + cellsOk + " of " + cellsAll + ")", cellsOk == cellsAll);
            H.Check("edge count, sums, max, heights, cells and neighbour reports equal an independent oracle on " + masks + " masks (" + statsOk + " of " + masks + ")", statsOk == masks);
            // border rules: the outer ring is never an edge cell (vanilla scans 1..Size-2), a lone interior cell is its own edge, and the first differing neighbour is the LEFT one
            var ring = new bool[6, 6]; ring[0, 3] = true; ring[3, 0] = true;
            var rl = GridOverlay.Label(ring, out int rc); var rs = GridOverlay.Stats(rl, rc, new float[6, 6]);
            H.Check("cells on the outer ring count as cells but never as edge cells", rs.Length == 2 && rs[0].Cells == 1 && rs[0].EdgeCount == 0 && rs[1].EdgeCount == 0);
            var lone = new bool[6, 6]; lone[3, 2] = true; var hh = new float[6, 6]; hh[3, 2] = 42f;
            var ll = GridOverlay.Label(lone, out int lc); (int, int)? first = null; int calls = 0;
            var ls = GridOverlay.Stats(ll, lc, hh, (c, x, y) => { calls++; first = (x, y); });
            H.Check("a lone interior cell is an edge cell: EdgeCount 1, one neighbour report (the left cell), heights 42/42", ls[0].EdgeCount == 1 && calls == 1 && first == (2, 2) && ls[0].HeightMin == 42f && ls[0].HeightMax == 42f);
            // why the overlay exists: the same sector measured on two grids differs as soon as neighbouring cells change
            var legacyMask = new bool[20, 20]; for (int x = 2; x < 18; x++) for (int y = 2; y < 18; y++) legacyMask[x, y] = true;       // a legacy sector
            var llab = GridOverlay.Label(legacyMask, out int lcnt); var lstat = GridOverlay.Stats(llab, lcnt, new float[20, 20]);
            var carved = (bool[,])legacyMask.Clone(); for (int x = 10; x < 18; x++) for (int y = 2; y < 18; y++) carved[x, y] = false;     // the same sector with a wedge carved out
            var clab = GridOverlay.Label(carved, out int ccnt); var cstat = GridOverlay.Stats(clab, ccnt, new float[20, 20]);
            H.Check("the same sector measured on the carved grid has another border (" + lstat[0].EdgeCount + " vs " + cstat[0].EdgeCount + "): hence legacy sectors are measured BEFORE the cells change", lstat[0].EdgeCount != cstat[0].EdgeCount);
            // determinism
            var l1 = GridOverlay.Label(two, out _); var l2 = GridOverlay.Label(two, out _); bool same2 = true; for (int x = 0; x < 12; x++) for (int y = 0; y < 12; y++) if (l1[x, y] != l2[x, y]) same2 = false;
            H.Check("labelling is deterministic", same2);
            H.End();
        }

        static int OracleComponents(bool[,] m)
        {
            int n = m.GetLength(0), c = 0; var parent = new int[n * n]; for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) if (m[x, y]) { if (x + 1 < n && m[x + 1, y]) parent[Find(x * n + y)] = Find((x + 1) * n + y); if (y + 1 < n && m[x, y + 1]) parent[Find(x * n + y)] = Find(x * n + y + 1); }
            var roots = new HashSet<int>(); for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) if (m[x, y]) roots.Add(Find(x * n + y));
            c = roots.Count; return c;
        }

        static OverlayStats[] OracleStats(int[,] lab, int cnt, float[,] h, int n, out int neighbours)
        {
            var st = new OverlayStats[cnt]; for (int c = 0; c < cnt; c++) st[c] = new OverlayStats(); neighbours = 0;
            for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) if (lab[x, y] >= 0) st[lab[x, y]].Cells++;
            for (int y = 1; y < n - 1; y++) for (int x = 1; x < n - 1; x++)
            {
                int l = lab[x, y]; if (l < 0) continue;
                bool edge = lab[x - 1, y] != l || lab[x + 1, y] != l || lab[x, y - 1] != l || lab[x, y + 1] != l;
                if (!edge) continue;
                var s = st[l]; s.EdgeCount++; s.SumX += x; s.SumY += y; s.MaxX = Math.Max(s.MaxX, x); s.MaxY = Math.Max(s.MaxY, y);
                s.HeightMin = Math.Min(s.HeightMin, h[x, y]); s.HeightMax = Math.Max(s.HeightMax, h[x, y]); neighbours++;
            }
            return st;
        }

        // ------------------------------------------------------------------------------------------------ the built-in wedge rule and the location window fit
        static void Builtin()
        {
            H.Begin("built-in Wastes rule vs the lab reference rule, location window fit");
            long n = 0, diff = 0, inside = 0;
            foreach (float R in new[] { 10000f, 20000f, 12345.5f, 7000f })
                foreach (float alt in new[] { -40f, -26f, -25.99f, -10f, 0f, 55f })
                    for (int deg2 = 0; deg2 < 720; deg2++)
                        for (float f = 0f; f <= 1.07f; f += 0.0045f)
                        {
                            double a = deg2 * 0.5 * Math.PI / 180.0; float r = f * R;
                            float x = (float)(r * Math.Sin(a)), z = (float)(r * Math.Cos(a));
                            bool b = WedgeGeometry.Inside(in WedgeParams.Wastes, x, z, alt, R, R + 500f), l = WastesWedgeGeometry.Inside(x, z, alt, R);
                            n++; if (b != l) diff++; if (b) inside++;
                        }
            H.Check("built-in rule equals the lab reference rule on " + n + " points (4 radii, 6 altitudes, 720 angles, 0 to 1.07 R): " + diff + " differ", diff == 0);
            H.Check("the grid is not vacuous: " + inside + " of " + n + " points are inside the wedge", inside > n / 60 && inside < n / 3);
            // fractions of the radius: with the absolute wiggles off, the rule at R = 20000 on the points of the rule at R = 10000 doubled is identical (exact in float)
            var calm = WedgeParams.Wastes.WithWiggle(20f, 0f, 500f, 0f);
            int sd = 0, sn = 0;
            for (int deg = 0; deg < 360; deg++) for (float f = 0.3f; f <= 1.05f; f += 0.003f)
            {
                double a = deg * Math.PI / 180.0; float x = (float)(f * 10000.0 * Math.Sin(a)), z = (float)(f * 10000.0 * Math.Cos(a));
                sn++; if (WedgeGeometry.Inside(in calm, x, z, 3f, 10000f, 10500f) != WedgeGeometry.Inside(in calm, x * 2f, z * 2f, 3f, 20000f, 21000f)) sd++;
            }
            H.Check("the distance rule is a fraction of the radius: R = 20000 equals R = 10000 doubled on " + sn + " points (" + sd + " differ)", sd == 0);
            H.Check("wedge facts: west 17000 m inside, north outside, 12000 m outside, beyond the total radius outside, altitude -26 outside",
                WedgeGeometry.Inside(in WedgeParams.Wastes, -17000f, 0f, 5f, 20000f, 20500f) && !WedgeGeometry.Inside(in WedgeParams.Wastes, 0f, 17000f, 5f, 20000f, 20500f)
                && !WedgeGeometry.Inside(in WedgeParams.Wastes, -12000f, 0f, 5f, 20000f, 20500f) && !WedgeGeometry.Inside(in WedgeParams.Wastes, -20600f, 0f, 5f, 20000f, 20500f)
                && !WedgeGeometry.Inside(in WedgeParams.Wastes, -17000f, 0f, -26f, 20000f, 20500f));
            long before = GC.GetAllocatedBytesForCurrentThread(); int hits = 0;
            for (int i = 0; i < 500000; i++) if (WedgeGeometry.Inside(in WedgeParams.Wastes, -16000f - i * 0.005f, i * 0.01f - 2000f, 3f, 20000f, 20500f)) hits++;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            H.Check("WedgeGeometry.Inside allocates 0 bytes over 500,000 calls (hits " + hits + ")", allocated == 0, allocated + " bytes");

            // location windows (numbers from DesertWastes: WastesScenes.cs:299, WastesBurrow.cs:592, WastesTombLayouts.cs:49,66,83, config vent window 8300-9400)
            float lo = 15300f, hi = 20404f;
            var f1 = LocationWindow.Fit(7700f, 10000f, lo, hi, 20000f, out var a1, out var b1);
            H.Check("scene/citadel window 7700-10000 at R 20000 -> 15400-20000 (Scaled)", f1 == WindowFit.Scaled && a1 == 15400f && b1 == 20000f, f1 + " " + a1 + "-" + b1);
            var f2 = LocationWindow.Fit(7700f, 9300f, lo, hi, 20000f, out a1, out b1);
            H.Check("outer tomb / burrow window 7700-9300 -> 15400-18600", f2 == WindowFit.Scaled && a1 == 15400f && b1 == 18600f);
            var f3 = LocationWindow.Fit(9200f, 10000f, lo, hi, 20000f, out a1, out b1);
            H.Check("heart tomb window 9200-10000 -> 18400-20000", f3 == WindowFit.Scaled && a1 == 18400f && b1 == 20000f);
            var f4 = LocationWindow.Fit(8300f, 9400f, lo, hi, 20000f, out a1, out b1);
            H.Check("fire vent window 8300-9400 -> 16600-18800", f4 == WindowFit.Scaled && a1 == 16600f && b1 == 18800f);
            var f5 = LocationWindow.Fit(16000f, 19000f, lo, hi, 20000f, out a1, out b1);
            H.Check("a window that already reaches the cells is left alone", f5 == WindowFit.Unchanged && a1 == 16000f && b1 == 19000f);
            var f6 = LocationWindow.Fit(0f, 0f, lo, hi, 20000f, out a1, out b1);
            H.Check("an unbounded window (0-0) is left alone", f6 == WindowFit.Unchanged && a1 == 0f && b1 == 0f);
            var f7 = LocationWindow.Fit(7700f, 10000f, 7700f, 10000f, 10000f, out a1, out b1);
            H.Check("at R = 10000 nothing is scaled, and a window that misses stays unreachable", f7 == WindowFit.Unchanged && LocationWindow.Fit(100f, 200f, lo, hi, 10000f, out _, out _) == WindowFit.StillUnreachable);
            H.Check("a window that even scaled misses the cells is reported StillUnreachable and not changed", LocationWindow.Fit(100f, 200f, lo, hi, 20000f, out a1, out b1) == WindowFit.StillUnreachable && a1 == 100f && b1 == 200f);
            H.Check("a min-only window (no maximum) that reaches the cells is left alone; one starting beyond them cannot be saved by scaling",
                LocationWindow.Fit(7700f, 0f, lo, hi, 20000f, out a1, out b1) == WindowFit.Unchanged && a1 == 7700f && b1 == 0f && LocationWindow.Fit(20500f, 0f, lo, hi, 20000f, out _, out _) == WindowFit.StillUnreachable);
            H.End();
        }

        // ------------------------------------------------------------------------------------------------ the poles (docs/FACTS-ashlands-deepnorth.md)
        // Replicas of vanilla (Decompiled_1.0.21/assembly_valheim/WorldGenerator.cs): WorldAngle :879, IsAshlands :751, IsDeepnorth :773, the order of GetBiome :792-806.
        // Coordinates are what the Last postfix sees: real / stretch. The constants 12000, 4000 are in THAT system (EWS leaves them at vanilla because radius / stretch = 10000 here).
        static float VWorldAngle(float wx, float wy) => (float)Math.Sin((float)Math.Atan2(wx, wy) * 20.0);
        static bool VIsAshlands(float wx, float wy) { double num = (double)VWorldAngle(wx, wy) * 100.0; return Math.Sqrt((double)wx * wx + ((double)wy - 4000.0) * ((double)wy - 4000.0)) > 12000.0 + num; }
        static bool VIsDeepnorth(float wx, float wy) { float num = (float)((double)VWorldAngle(wx, wy) * 100.0); float yy = (float)((double)wy + 4000.0); return Math.Sqrt((double)wx * wx + (double)yy * yy) > (float)(12000.0 + num); }
        static bool IsLow(float x, float z) { unchecked { int h = ((int)(x / 128f) * 73856093) ^ ((int)(z / 128f) * 19349663); h ^= h >> 13; return (h & 0xFF) < 90; } }   // about 35% of the cells are low (water): a stand-in for baseHeight <= oceanLevel
        enum VB { Land, Ocean, Ash, Deep }
        static VB VanillaBiome(float x, float z, float stretch, bool waterAlwaysOcean, bool low)
        {
            float wx = x / stretch, wy = z / stretch;
            if (waterAlwaysOcean && low) return VB.Ocean;
            if (VIsAshlands(wx, wy)) return VB.Ash;
            if (!waterAlwaysOcean && low) return VB.Ocean;
            if (VIsDeepnorth(wx, wy)) return VB.Deep;
            return VB.Land;
        }
        static bool IsPoleAnswer(VB b) => b == VB.Ash || b == VB.Deep;

        static void Poles()
        {
            H.Begin("polar regions (AshLands / DeepNorth) are never relabelled");
            // where the stock poles start, in real metres, on the axis (the boundary wiggles by WorldAngle * 100 in the divided system)
            float FirstPole(float stretch, bool deep) { for (float z = 0f; z < 30000f; z += 1f) { float zz = deep ? z : -z; if (deep ? VIsDeepnorth(0f, zz / stretch) : VIsAshlands(0f, zz / stretch)) return z; } return -1f; }
            float d1 = FirstPole(1f, true), a1 = FirstPole(1f, false), d2 = FirstPole(2f, true), a2 = FirstPole(2f, false);
            H.Check("vanilla 10 km world: Deep North starts " + d1 + " m north and Ashlands " + a1 + " m south on the axis (8000, wiggle-free there)", Math.Abs(d1 - 8000f) < 2f && Math.Abs(a1 - 8000f) < 2f);
            H.Check("R 20000, stretch 2: Deep North starts " + d2 + " m north and Ashlands " + a2 + " m south on the axis (16000: constants stay vanilla in the divided system)", Math.Abs(d2 - 16000f) < 4f && Math.Abs(a2 - 16000f) < 4f);
            long cells = 0, polarCells = 0, wedgeCells = 0, wedgeInPole = 0, newClaimsInPole = 0, newClaims = 0, oldClaimsInPole = 0, ashAnswers = 0, deepAnswers = 0, oceanInPole = 0;
            foreach (var cfg in new[] { (R: 20000f, st: 2f), (R: 10000f, st: 1f) })
                foreach (var wa in new[] { false, true })
                    for (float x = -cfg.R - 500f; x <= cfg.R + 500f; x += 80f)
                        for (float z = -cfg.R - 500f; z <= cfg.R + 500f; z += 80f)
                        {
                            if (x * x + z * z > (cfg.R + 500f) * (cfg.R + 500f)) continue;
                            cells++;
                            bool pole = VIsAshlands(x / cfg.st, z / cfg.st) || VIsDeepnorth(x / cfg.st, z / cfg.st);
                            var cur = VanillaBiome(x, z, cfg.st, wa, IsLow(x, z));
                            if (pole) { polarCells++; if (cur == VB.Ocean) oceanInPole++; }
                            if (cur == VB.Ash) ashAnswers++; if (cur == VB.Deep) deepAnswers++;
                            bool inside = WedgeGeometry.Inside(in WedgeParams.Wastes, x, z, 3f, cfg.R, cfg.R + 500f);
                            if (inside) { wedgeCells++; if (pole) wedgeInPole++; }
                            // the postfix, as coded: pole answers return first, then the rule, then the polar-region test
                            bool claim = inside && !IsPoleAnswer(cur) && RelabelGuard.Allow(false, pole);
                            bool oldClaim = inside && !IsPoleAnswer(cur);
                            if (claim) { newClaims++; if (pole) newClaimsInPole++; }
                            if (oldClaim && pole) oldClaimsInPole++;
                        }
            H.Check("over " + cells + " points (R 20000 stretch 2 and R 10000 stretch 1, waterAlwaysOcean false and true) no point inside a polar region is claimed: " + newClaimsInPole + " of " + newClaims + " claims", newClaimsInPole == 0);
            Console.WriteLine("  info  poles: Deep North starts " + d1 + " / " + d2 + " m north, Ashlands " + a1 + " / " + a2 + " m south (10 km world / R 20000 stretch 2); " + cells + " grid points, " + polarCells + " in a polar region (" + ashAnswers + " answer AshLands, " + deepAnswers + " DeepNorth, " + oceanInPole + " Ocean over water); wedge points " + wedgeCells + ", in a polar region " + wedgeInPole + "; claims " + newClaims + " (in a pole: " + newClaimsInPole + "); old guard would have claimed " + oldClaimsInPole + " polar-region points");
            H.Check("the grid is not vacuous: " + polarCells + " polar-region points (" + ashAnswers + " answer AshLands, " + deepAnswers + " DeepNorth, " + oceanInPole + " answer Ocean over water), " + wedgeCells + " wedge points of which " + wedgeInPole + " lie in a polar region", polarCells > cells / 10 && ashAnswers > 1000 && deepAnswers > 1000 && oceanInPole > 1000 && wedgeInPole > 100 && newClaims > 1000);
            H.Check("the old guard (vanilla's answer only) would have claimed " + oldClaimsInPole + " polar-region points (Ocean answers over shallow water): that is the defect the guard fixes", oldClaimsInPole > 100);
            H.Check("the guard itself: Allow(pole answer) false, Allow(polar region) false, Allow(neither) true", !RelabelGuard.Allow(true, false) && !RelabelGuard.Allow(false, true) && !RelabelGuard.Allow(true, true) && RelabelGuard.Allow(false, false));
            H.End();
        }

        // ------------------------------------------------------------------------------------------------ control
        // Two deliberately broken checks (own counters, not in the totals): the harness must record BOTH as failures.
        static int Control()
        {
            int savedPass = H.Pass, savedFail = H.Fail; var savedList = new List<string>(H.Failures);
            H.Begin("control (deliberately broken)");
            H.Check("1 == 2", 1 == 2);                                                        // broken #1: an assertion that cannot hold
            int differ = 0; for (float v = -200f; v <= 200f; v += 0.5f) if (NaiveZone(v) != ZoneId.ZoneCoord(v)) differ++;
            H.Check("a naive (int)(x/64) zone formula agrees with vanilla", differ == 0, differ + " of 801 sample points differ");   // broken #2: wrong algorithm must be caught
            // broken #3: 8-connected labelling (diagonal cells merged) must not equal the 4-connected one the game uses
            var diag = new bool[8, 8]; diag[2, 2] = true; diag[3, 3] = true;
            GridOverlay.Label(diag, out int four);
            H.Check("an 8-connected labelling agrees with the game's 4-connected one on two diagonal cells", NaiveEightComponents(diag) == four, "8-connected " + NaiveEightComponents(diag) + " vs 4-connected " + four);
            // broken #4: a built-in rule with another altitude floor must not agree with the reference rule on a grid that has points between the two floors
            int wrong = 0, cells = 0;
            var bad = new WedgeParams(0.77f, -20f, 20f, 100f, 500f, 0.01f, 0.1667f, 0.3333f, 0.6667f, 0.8333f);
            foreach (var alt in new[] { -23f, 5f }) for (int d = 0; d < 360; d += 3) for (float r = 15000f; r < 20400f; r += 400f)
            { float xx = (float)(r * Math.Sin(d * Math.PI / 180)), zz = (float)(r * Math.Cos(d * Math.PI / 180)); cells++; if (WedgeGeometry.Inside(in bad, xx, zz, alt, 20000f, 20500f) != WastesWedgeGeometry.Inside(xx, zz, alt, 20000f)) wrong++; }
            H.Check("a built-in rule with altitude floor -20 agrees with the reference rule (floor -26)", wrong == 0, wrong + " of " + cells + " grid points differ");
            // broken #5: the OLD guard (look at vanilla's answer only) must not let a relabel into a polar region; it does, over water (see Poles())
            {
                long oldClaims = 0, c5 = 0;
                foreach (var wa in new[] { false, true })
                    for (float x = -20500f; x <= 20500f; x += 160f) for (float z = -20500f; z <= 20500f; z += 160f)
                    {
                        if (x * x + z * z > 20500f * 20500f) continue; c5++;
                        var cur = VanillaBiome(x, z, 2f, wa, IsLow(x, z));
                        if (!IsPoleAnswer(cur) && WedgeGeometry.Inside(in WedgeParams.Wastes, x, z, 3f, 20000f, 20500f) && (VIsAshlands(x / 2f, z / 2f) || VIsDeepnorth(x / 2f, z / 2f))) oldClaims++;
                    }
                H.Check("a guard that only looks at vanilla's answer keeps the relabel out of the polar regions", oldClaims == 0, oldClaims + " polar-region points would be claimed");
            }
            int caught = H.SecFail;
            H.Pass = savedPass; H.Fail = savedFail; H.Failures.Clear(); H.Failures.AddRange(savedList);
            Console.WriteLine("  (control section: " + caught + " of 5 deliberately broken checks failed, as they must)");
            return caught;
        }
    }
}
