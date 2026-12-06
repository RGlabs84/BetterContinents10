// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using BiomeUpgrade.Core;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// Where the DefaultHost keeps a world's state. The authoritative copy rides INSIDE the world's .fwl2 as a hidden starting-global-key
    /// "biomeupgrade_state &lt;lowercase hex of UpgradeState.ToBytes()&gt;", exactly the way Expand World Size stamps its "ews_*" settings
    /// (ExpandWorldSize/config/WorldSettings.cs:14-95): removed from World.m_startingGlobalKeys when the world is loaded, added again only while the .fwl2 is written.
    /// The .fwl2 is one of the four files vanilla's rename / copy / move / backup / restore routines always carry along, so no SaveSystem patch is needed
    /// (docs/FACTS-save.md). Hex, not base64: some vanilla UI paths lowercase keys.
    /// </summary>
    internal static class StateStore
    {
        public const string KeyPrefix = "biomeupgrade_state ";

        internal sealed class Holder { public UpgradeState State; public string Origin = ""; }

        private static readonly ConditionalWeakTable<World, Holder> ByWorld = new ConditionalWeakTable<World, Holder>();
        private static readonly Dictionary<string, Holder> ByName = new Dictionary<string, Holder>(StringComparer.Ordinal);

        private static string NameKey(World w) => (w.m_worldName ?? "") + "|" + (w.m_name ?? "") + "|" + w.m_uid.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static Holder Get(World w, bool create)
        {
            if (w == null) return null;
            lock (ByName)
            {
                if (ByWorld.TryGetValue(w, out var h)) return h;
                if (ByName.TryGetValue(NameKey(w), out h)) { if (create) ByWorld.Add(w, h); return h; }
                if (!create) return null;
                h = new Holder();
                ByWorld.Add(w, h);
                ByName[NameKey(w)] = h;
                return h;
            }
        }

        public static void Put(World w, UpgradeState s, string origin)
        {
            var h = Get(w, true);
            if (h == null) return;
            h.State = s; h.Origin = origin;
        }

        /// <summary>World.LoadWorld postfix: lift our key out of the runtime list, keep the state in memory.</summary>
        public static void ExtractFromWorld(World w)
        {
            if (w == null) return;
            var keys = w.m_startingGlobalKeys;
            if (keys == null) return;
            string hex = null;
            lock (keys)
            {
                for (int i = keys.Count - 1; i >= 0; i--)
                {
                    var k = keys[i];
                    if (k != null && k.StartsWith(KeyPrefix, StringComparison.OrdinalIgnoreCase)) { if (hex == null) hex = k.Substring(KeyPrefix.Length).Trim(); keys.RemoveAt(i); }
                }
            }
            if (hex == null) return;
            if (!TryFromHex(hex, out var bytes)) { UpgradeLog.Error("world '" + w.m_worldName + "': the stored BiomeUpgrade key is not valid hex; ignoring it (the sidecar mirror, if any, is used instead)"); return; }
            if (!UpgradeState.TryFromBytes(bytes, out var st, out var err)) { UpgradeLog.Error("world '" + w.m_worldName + "': the stored BiomeUpgrade state is unreadable (" + err + "); ignoring it"); return; }
            Put(w, st, "fwl2 key (schema " + st.Schema + ")");
            UpgradeLog.Debug("world '" + w.m_worldName + "': state read from the .fwl2 key: " + st);
        }

        /// <summary>SaveWorldFWLData prefix: add our key (if the world has a state) and report whether we did, so the finalizer takes it out again.</summary>
        public static bool AddKeyForSave(World w)
        {
            var h = Get(w, false);
            var s = h?.State;
            if (s == null) return false;
            var keys = w.m_startingGlobalKeys;
            if (keys == null) return false;
            var key = KeyPrefix + ToHex(s.ToBytes());
            lock (keys)
            {
                for (int i = keys.Count - 1; i >= 0; i--) if (keys[i] != null && keys[i].StartsWith(KeyPrefix, StringComparison.OrdinalIgnoreCase)) keys.RemoveAt(i);
                keys.Add(key);
            }
            return true;
        }

        public static void RemoveKeyAfterSave(World w)
        {
            var keys = w?.m_startingGlobalKeys;
            if (keys == null) return;
            lock (keys)
            {
                for (int i = keys.Count - 1; i >= 0; i--) if (keys[i] != null && keys[i].StartsWith(KeyPrefix, StringComparison.OrdinalIgnoreCase)) keys.RemoveAt(i);
            }
        }

        public static string ToHex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            const string d = "0123456789abcdef";
            for (int i = 0; i < b.Length; i++) { sb.Append(d[b[i] >> 4]); sb.Append(d[b[i] & 15]); }
            return sb.ToString();
        }

        public static bool TryFromHex(string s, out byte[] bytes)
        {
            bytes = null;
            if (string.IsNullOrEmpty(s) || (s.Length & 1) != 0) return false;
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++)
            {
                int hi = Nib(s[2 * i]), lo = Nib(s[2 * i + 1]);
                if (hi < 0 || lo < 0) return false;
                b[i] = (byte)(hi << 4 | lo);
            }
            bytes = b;
            return true;
        }
        private static int Nib(char c) => c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
    }
}
