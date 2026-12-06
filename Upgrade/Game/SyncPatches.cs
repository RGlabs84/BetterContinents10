// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using BiomeUpgrade.Core;
using HarmonyLib;

namespace BiomeUpgrade.Game
{
    /// <summary>What a client was told by the server on this connection.</summary>
    internal static class SyncState
    {
        public const string RpcName = "BiomeUpgrade_State";
        public const int Protocol = 2;
        public static volatile bool ServerSpoke;
        public static volatile UpgradeState Received;
        /// <summary>The server's "Built-in Wastes rule" switch (protocol 2), so every peer runs the same rule; null = the server did not say.</summary>
        private static int _serverBuiltin = -1;
        public static bool? ServerBuiltin { get { int v = System.Threading.Volatile.Read(ref _serverBuiltin); return v < 0 ? (bool?)null : v == 1; } set { System.Threading.Volatile.Write(ref _serverBuiltin, value.HasValue ? (value.Value ? 1 : 0) : -1); } }
        public static void Reset() { ServerSpoke = false; Received = null; ServerBuiltin = null; }
    }

    /// <summary>
    /// Server -> client: the state travels over the game's own ZRpc just BEFORE the "PeerInfo" message, which makes the client run WorldGenerator.Initialize + VerifyBiomeData
    /// (ZNet.cs:1117-1124). ZRpc handles messages in arrival order, so the client has the state when RPC_PeerInfo runs (BetterWorlds' SendPeerInfo-prefix pattern).
    /// The RPC is registered in OnNewConnection (ZNet.cs:847) on both sides; an unknown RPC on a client without the plugin is just ignored.
    /// </summary>
    [CorePatch(typeof(ZNet), "OnNewConnection")]
    internal static class SyncRegisterPatch
    {
        [HarmonyPostfix]
        private static void Register(ZNetPeer peer)
        {
            try
            {
                peer?.m_rpc?.Register<ZPackage>(SyncState.RpcName, OnState);
                if (peer?.m_rpc == null || ZNet.instance == null) return;
                if (ZNet.instance.IsServer())
                    peer.m_rpc.Register<int, string>(JoinGate.HelloRpc, (rpc, protocol, version) => { JoinGate.NoteHello(rpc, protocol); UpgradeLog.Debug("hello from a client: core " + version + ", protocol " + protocol); });
                else
                {
                    peer.m_rpc.Register<string>(JoinGate.RefuseRpc, (rpc, text) => { UpgradeLog.Error("the server refused this client: " + text); JoinGate.OnRefusal?.Invoke(text); });
                    peer.m_rpc.Invoke(JoinGate.HelloRpc, UpgradeCoreBuild.Protocol, UpgradeCoreBuild.Version);   // before this client's PeerInfo, so the server knows it has the core
                }
            }
            catch (Exception e) { UpgradeLog.Error("could not register " + SyncState.RpcName + ": " + e.Message); }
        }

        private static void OnState(ZRpc rpc, ZPackage pkg)
        {
            try
            {
                if (ZNet.instance != null && ZNet.instance.IsServer()) return;   // a client never trusts another client; a server ignores it
                int proto = pkg.ReadInt();                                         // forward compatible: a newer protocol that keeps this prefix still works
                bool has = pkg.ReadBool();
                UpgradeState s = null;
                if (has)
                {
                    var bytes = pkg.ReadByteArray();
                    if (!UpgradeState.TryFromBytes(bytes, out s, out var err)) UpgradeLog.Error("the server's BiomeUpgrade state is unreadable (" + err + "); treating the world as OFF");
                }
                SyncState.ServerBuiltin = proto >= 2 ? pkg.ReadBool() : (bool?)null;
                SyncState.Received = s;
                SyncState.ServerSpoke = true;
                UpgradeLog.Info("received the BiomeUpgrade state from the server (protocol " + proto + "): " + (s == null ? "none" : s.ToString()));
            }
            catch (Exception e) { UpgradeLog.Error("BiomeUpgrade_State handler failed: " + e); }
        }
    }

    [CorePatch(typeof(ZNet), "SendPeerInfo")]
    internal static class SyncSendPatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Send(ZRpc rpc)
        {
            try
            {
                if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
                var s = Runtime.Current.State;
                var pkg = new ZPackage();
                pkg.Write(SyncState.Protocol);
                pkg.Write(s != null);
                if (s != null) pkg.Write(s.ToBytes());
                pkg.Write(BuiltinRules.Enabled == null || BuiltinRules.Enabled.Value);
                rpc.Invoke(SyncState.RpcName, pkg);
                UpgradeLog.Debug("state sent to a peer: " + (s == null ? "none" : s.ToString()));
            }
            catch (Exception e) { UpgradeLog.Error("could not send the BiomeUpgrade state: " + e); }
        }
    }

    /// <summary>Things the upgrade core wants known (state missing, biome unknown). They are LOGGED, always (Warn: the log is where the lab and the admins look). They are never a centre-screen
    /// message: on a server that has not cut over to the upgrade yet every ordinary player would see "this world has no upgrade state", which is no concern of theirs. An admin (or the host
    /// of the world) gets the text once in the in-game console (F5), nothing else.</summary>
    internal static class Notice
    {
        private static volatile string _text;
        private static bool _printed;
        public static void Set(string text)
        {
            if (text == _text) return;
            _text = text; _printed = false;
            UpgradeLog.Warn(text);
        }
        public static void Tick(float now)
        {
            var t = _text;
            if (t == null || _printed) return;
            var p = Player.m_localPlayer;
            if (p == null || Console.instance == null || ZNet.instance == null) return;
            bool admin;
            try { admin = ZNet.instance.IsServer() || ZNet.instance.LocalPlayerIsAdminOrHost(); } catch (Exception) { admin = false; }
            _printed = true;
            if (admin) Console.instance.Print(t);
        }
    }
}
