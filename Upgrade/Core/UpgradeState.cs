// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BiomeUpgrade.Core
{
    /// <summary>
    /// Immutable per-world upgrade state plus its versioned codec.
    /// Binary layout (little endian): "BUPG" | int schema (the writer's) | int payloadLength | payload | uint crc32 over everything before it.
    /// Payload (schema 1): byte mode, byte pin, int seed, float realRadius, float innerRadiusReal, int padding, long cutoverUtcTicks,
    /// string biomeName, string worldName, string note, int holeCount, holeCount * (int x, int y). Strings are int length + UTF-8.
    /// READERS accept any schema >= 1 and ignore a payload tail they do not know (a newer writer appends fields); never == (house rule).
    /// </summary>
    public sealed class UpgradeState
    {
        public const int WriterSchema = 1;
        public const int MinReaderSchema = 1;
        private static readonly byte[] Magic = { (byte)'B', (byte)'U', (byte)'P', (byte)'G' };

        /// <summary>The schema of the data this state was read from (a new state carries WriterSchema). ToBytes always writes WriterSchema.</summary>
        public int Schema { get; }
        public WorldMode Mode { get; }
        /// <summary>EWD biome identifier (the yaml name, e.g. "wastes").</summary>
        public string BiomeName { get; }
        public string WorldName { get; }
        public int Seed { get; }
        /// <summary>World radius in metres BEFORE the Expand World Size stretch.</summary>
        public float RealRadius { get; }
        public PinKind Pin { get; }
        public float InnerRadiusReal { get; }
        /// <summary>Sorted, de-duplicated, already padded.</summary>
        public ZoneId[] HoleZones { get; }
        public int PaddingZones { get; }
        public long CutoverUtcTicks { get; }
        public string Note { get; }

        public UpgradeState(WorldMode mode, string biomeName, string worldName, int seed, float realRadius, PinKind pin,
            float innerRadiusReal, ZoneId[] holeZones, int paddingZones, long cutoverUtcTicks, string note, int schema = WriterSchema)
        {
            Schema = schema; Mode = mode; BiomeName = biomeName ?? ""; WorldName = worldName ?? ""; Seed = seed; RealRadius = realRadius;
            Pin = pin; InnerRadiusReal = innerRadiusReal; PaddingZones = paddingZones; CutoverUtcTicks = cutoverUtcTicks; Note = note ?? "";
            HoleZones = SortedUnique(holeZones);
        }

        private static ZoneId[] SortedUnique(ZoneId[] zones)
        {
            if (zones == null || zones.Length == 0) return new ZoneId[0];
            var copy = (ZoneId[])zones.Clone();
            Array.Sort(copy);
            int n = 1;
            for (int i = 1; i < copy.Length; i++) if (copy[i] != copy[n - 1]) copy[n++] = copy[i];
            if (n != copy.Length) Array.Resize(ref copy, n);
            return copy;
        }

        public static UpgradeState Native(string biomeName, string worldName, int seed, float realRadius, long ticks, string note = "")
            => new UpgradeState(WorldMode.Native, biomeName, worldName, seed, realRadius, PinKind.None, 0f, null, 0, ticks, note);

        /// <summary>Same state with another mode/note (the schema becomes WriterSchema: a re-save is a schema-1 write).</summary>
        public UpgradeState With(WorldMode? mode = null, string note = null)
            => new UpgradeState(mode ?? Mode, BiomeName, WorldName, Seed, RealRadius, Pin, InnerRadiusReal, HoleZones, PaddingZones, CutoverUtcTicks, note ?? Note);

        // ------------------------------------------------------------------------------------------------ binary

        public byte[] ToBytes()
        {
            byte[] payload;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)Mode); w.Write((byte)Pin); w.Write(Seed); w.Write(RealRadius); w.Write(InnerRadiusReal);
                w.Write(PaddingZones); w.Write(CutoverUtcTicks);
                WriteString(w, BiomeName); WriteString(w, WorldName); WriteString(w, Note);
                w.Write(HoleZones.Length);
                for (int i = 0; i < HoleZones.Length; i++) { w.Write(HoleZones[i].X); w.Write(HoleZones[i].Y); }
                w.Flush();
                payload = ms.ToArray();
            }
            var all = new byte[4 + 4 + 4 + payload.Length + 4];
            Buffer.BlockCopy(Magic, 0, all, 0, 4);
            WriteInt(all, 4, WriterSchema);
            WriteInt(all, 8, payload.Length);
            Buffer.BlockCopy(payload, 0, all, 12, payload.Length);
            WriteInt(all, 12 + payload.Length, unchecked((int)Crc32(all, 0, 12 + payload.Length)));
            return all;
        }

        public static UpgradeState FromBytes(byte[] data)
        {
            if (!TryFromBytes(data, out var s, out var err)) throw new FormatException(err);
            return s;
        }

        public static bool TryFromBytes(byte[] data, out UpgradeState state, out string error)
        {
            state = null;
            try
            {
                if (data == null || data.Length < 16) { error = "too short"; return false; }
                for (int i = 0; i < 4; i++) if (data[i] != Magic[i]) { error = "bad magic"; return false; }
                int schema = ReadInt(data, 4);
                if (schema < MinReaderSchema) { error = "schema " + schema + " is below " + MinReaderSchema; return false; }
                int len = ReadInt(data, 8);
                if (len < 0 || (long)12 + len + 4 > data.Length) { error = "payload length " + len + " does not fit"; return false; }
                uint want = unchecked((uint)ReadInt(data, 12 + len));
                uint have = Crc32(data, 0, 12 + len);
                if (want != have) { error = "crc mismatch"; return false; }

                using (var ms = new MemoryStream(data, 12, len, false))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    byte mode = r.ReadByte(); byte pin = r.ReadByte();
                    int seed = r.ReadInt32(); float radius = r.ReadSingle(); float inner = r.ReadSingle();
                    int padding = r.ReadInt32(); long ticks = r.ReadInt64();
                    string biome = ReadString(r, len); string world = ReadString(r, len); string note = ReadString(r, len);
                    int holes = r.ReadInt32();
                    if (holes < 0 || (long)holes * 8 > len - ms.Position) { error = "hole count " + holes + " does not fit"; return false; }
                    var hz = new ZoneId[holes];
                    for (int i = 0; i < holes; i++) hz[i] = new ZoneId(r.ReadInt32(), r.ReadInt32());
                    // anything left in the payload is a newer writer's tail: ignored on purpose
                    state = new UpgradeState(ModeFrom(mode), biome, world, seed, radius, PinFrom(pin), inner, hz, padding, ticks, note, schema);
                    error = null;
                    return true;
                }
            }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; return false; }
        }

        /// <summary>A mode/pin byte this reader does not know (a newer writer) is read as the safe inert value.</summary>
        private static WorldMode ModeFrom(byte b) => b == 1 ? WorldMode.Native : b == 2 ? WorldMode.Upgraded : WorldMode.Off;
        private static PinKind PinFrom(byte b) => b == 1 ? PinKind.InnerRadius : b == 2 ? PinKind.Holes : PinKind.None;

        private static void WriteString(BinaryWriter w, string s) { var b = Encoding.UTF8.GetBytes(s ?? ""); w.Write(b.Length); w.Write(b); }
        private static string ReadString(BinaryReader r, int payloadLen)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > payloadLen) throw new FormatException("string length " + n);
            return Encoding.UTF8.GetString(r.ReadBytes(n));
        }
        private static void WriteInt(byte[] b, int at, int v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24); }
        private static int ReadInt(byte[] b, int at) => b[at] | (b[at + 1] << 8) | (b[at + 2] << 16) | (b[at + 3] << 24);

        private static uint[] _crcTable;
        public static uint Crc32(byte[] data, int offset, int count)
        {
            var t = _crcTable;
            if (t == null)
            {
                t = new uint[256];
                for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; }
                _crcTable = t;
            }
            uint crc = 0xFFFFFFFFu;
            for (int i = offset; i < offset + count; i++) crc = t[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        // ------------------------------------------------------------------------------------------------ json (sidecar)

        public string ToJson()
        {
            var sb = new StringBuilder();
            using (var sw = new StringWriter(sb, CultureInfo.InvariantCulture))
            using (var w = new JsonTextWriter(sw) { Formatting = Formatting.Indented })
            {
                w.WriteStartObject();
                w.WritePropertyName("schema"); w.WriteValue(WriterSchema);
                w.WritePropertyName("mode"); w.WriteValue(Mode.ToString());
                w.WritePropertyName("biome"); w.WriteValue(BiomeName);
                w.WritePropertyName("world"); w.WriteValue(WorldName);
                w.WritePropertyName("seed"); w.WriteValue(Seed);
                w.WritePropertyName("realRadius"); w.WriteValue(RealRadius);
                w.WritePropertyName("pin"); w.WriteValue(Pin.ToString());
                w.WritePropertyName("innerRadiusReal"); w.WriteValue(InnerRadiusReal);
                w.WritePropertyName("paddingZones"); w.WriteValue(PaddingZones);
                w.WritePropertyName("cutoverUtcTicks"); w.WriteValue(CutoverUtcTicks);
                w.WritePropertyName("note"); w.WriteValue(Note);
                w.WritePropertyName("holeZones");
                w.Formatting = Formatting.None;
                w.WriteStartArray();
                for (int i = 0; i < HoleZones.Length; i++) { w.WriteValue(HoleZones[i].X); w.WriteValue(HoleZones[i].Y); }   // flat x,y,x,y...
                w.WriteEndArray();
                w.Formatting = Formatting.Indented;
                w.WriteEndObject();
            }
            return sb.ToString();
        }

        public static UpgradeState FromJson(string json)
        {
            if (!TryFromJson(json, out var s, out var err)) throw new FormatException(err);
            return s;
        }

        public static bool TryFromJson(string json, out UpgradeState state, out string error)
        {
            state = null;
            try
            {
                var o = JObject.Parse(json);       // unknown properties are simply not looked at
                int schema = (int?)o["schema"] ?? 0;
                if (schema < MinReaderSchema) { error = "schema " + schema + " is below " + MinReaderSchema; return false; }
                var flat = o["holeZones"] as JArray;
                ZoneId[] hz = new ZoneId[0];
                if (flat != null)
                {
                    if ((flat.Count & 1) != 0) { error = "holeZones has an odd number of values"; return false; }
                    hz = new ZoneId[flat.Count / 2];
                    for (int i = 0; i < hz.Length; i++) hz[i] = new ZoneId((int)flat[2 * i], (int)flat[2 * i + 1]);
                }
                state = new UpgradeState(
                    ModeFromName((string)o["mode"]), (string)o["biome"], (string)o["world"], (int?)o["seed"] ?? 0, (float?)o["realRadius"] ?? 0f,
                    PinFromName((string)o["pin"]), (float?)o["innerRadiusReal"] ?? 0f, hz, (int?)o["paddingZones"] ?? 0,
                    (long?)o["cutoverUtcTicks"] ?? 0L, (string)o["note"], schema);
                error = null;
                return true;
            }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; return false; }
        }

        private static WorldMode ModeFromName(string s) => string.Equals(s, "Native", StringComparison.OrdinalIgnoreCase) ? WorldMode.Native
            : string.Equals(s, "Upgraded", StringComparison.OrdinalIgnoreCase) ? WorldMode.Upgraded : WorldMode.Off;
        private static PinKind PinFromName(string s) => string.Equals(s, "InnerRadius", StringComparison.OrdinalIgnoreCase) ? PinKind.InnerRadius
            : string.Equals(s, "Holes", StringComparison.OrdinalIgnoreCase) ? PinKind.Holes : PinKind.None;

        public override string ToString() =>
            "UpgradeState{schema " + Schema + ", " + Mode + ", biome '" + BiomeName + "', world '" + WorldName + "', seed " + Seed + ", pin " + Pin +
            (Pin == PinKind.InnerRadius ? " r=" + InnerRadiusReal.ToString("0.#", CultureInfo.InvariantCulture) : Pin == PinKind.Holes ? " " + HoleZones.Length + " zones" : "") + "}";

        /// <summary>Value equality of every persisted field (not Schema, which describes the source).</summary>
        public bool SameContent(UpgradeState o)
        {
            if (o == null || Mode != o.Mode || BiomeName != o.BiomeName || WorldName != o.WorldName || Seed != o.Seed || RealRadius != o.RealRadius || Pin != o.Pin
                || InnerRadiusReal != o.InnerRadiusReal || PaddingZones != o.PaddingZones || CutoverUtcTicks != o.CutoverUtcTicks || Note != o.Note
                || HoleZones.Length != o.HoleZones.Length) return false;
            for (int i = 0; i < HoleZones.Length; i++) if (HoleZones[i] != o.HoleZones[i]) return false;
            return true;
        }
    }
}
