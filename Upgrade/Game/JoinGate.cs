// Added by Wubarrk on 2026-11-24 for the join gate of the folded upgrade core (0.11.0).
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BiomeUpgrade.Core;
using HarmonyLib;
using UnityEngine;

namespace BiomeUpgrade.Game
{
    internal enum JoinVerdict { Allow, NoCore, OldProtocol }

    /// <summary>
    /// A world with a running upgrade state (mode Native or Upgraded) generates ground a client without the core cannot reproduce, so the server refuses such a client.
    /// A world with no state, or in mode Off, asks nothing of anyone. Silence is the signal: every client that has the core sends BiomeUpgrade_Hello from OnNewConnection, before its
    /// PeerInfo (ZRpc handles messages in arrival order); one that sent none (vanilla, an old Better Continents, the standalone BiomeUpgrade 0.1.x) has no core.
    /// </summary>
    internal static class JoinGate
    {
        public const string HelloRpc = "BiomeUpgrade_Hello";
        public const string RefuseRpc = "BiomeUpgrade_Refuse";

        // Weak: a connection's ZRpc goes when the peer does (a timeout included), and the entry with it. A long-running dedicated server keeps nothing of the clients that left.
        private sealed class Box { public int Protocol; }
        private static ConditionalWeakTable<ZRpc, Box> Hellos = new ConditionalWeakTable<ZRpc, Box>();
        /// <summary>The client shows this text on its connect-error screen (Better Continents sets it); text of a refusal a client with the core received.</summary>
        public static Action<string> OnRefusal;

        /// <summary>The whole rule, without the game (tests/Core.Tests-style): state running? hello received? what protocol? what does the server require?</summary>
        public static JoinVerdict Decide(bool stateActive, bool hello, int clientProtocol, int requiredProtocol)
        {
            if (!stateActive) return JoinVerdict.Allow;
            if (!hello) return JoinVerdict.NoCore;
            return clientProtocol >= requiredProtocol ? JoinVerdict.Allow : JoinVerdict.OldProtocol;
        }

        public static bool StateActive(UpgradeState s) => s != null && s.Mode != WorldMode.Off;

        public static void NoteHello(ZRpc rpc, int protocol) { if (rpc != null) lock (Hellos) { Hellos.Remove(rpc); Hellos.Add(rpc, new Box { Protocol = protocol }); } }
        public static void Clear() { lock (Hellos) Hellos = new ConditionalWeakTable<ZRpc, Box>(); }
        public static void Forget(ZRpc rpc) { if (rpc != null) lock (Hellos) Hellos.Remove(rpc); }

        public static JoinVerdict Verdict(ZRpc rpc)
        {
            Box box = null;
            bool has = rpc != null;
            if (has) lock (Hellos) has = Hellos.TryGetValue(rpc, out box);
            return Decide(StateActive(Runtime.Current.State), has, has ? box.Protocol : 0, UpgradeCoreBuild.Protocol);
        }

        public static string RefusalText(UpgradeState s) =>
            "This world was upgraded with a new biome" + (s != null && !string.IsNullOrEmpty(s.BiomeName) ? " (" + s.BiomeName + ")" : "") +
            ". Your Better Continents is too old to draw it the same way. Update it to the server's version and reconnect.";

        /// <summary>Server side: say why (the log always; a client that has the core also gets the text) and drop the peer. A client without the core can only be sent the game's own version error.</summary>
        public static void Refuse(ZRpc rpc, JoinVerdict v)
        {
            var s = Runtime.Current.State;
            var peer = ZNet.instance?.GetPeer(rpc);
            string who = peer != null ? peer.m_playerName + " (" + peer.m_uid + ")" : "a client";
            UpgradeLog.Error("BiomeUpgrade: refused " + who + ": this world has an upgrade state (" + (s != null ? s.BiomeName + ", " + s.Mode : "?") + ") and the client " +
                             (v == JoinVerdict.NoCore ? "has no upgrade core (it needs Better Continents 0.11.0 or newer)." : "has an older upgrade core than this server (protocol below " + UpgradeCoreBuild.Protocol + ")."));
            try { if (v == JoinVerdict.OldProtocol) rpc.Invoke(RefuseRpc, RefusalText(s)); } catch { }
            try { rpc.Invoke("Error", (int)ZNet.ConnectionStatus.ErrorVersion); } catch { }
            if (ZNet.instance != null && peer != null) ZNet.instance.StartCoroutine(DisconnectSoon(peer));
        }

        private static IEnumerator DisconnectSoon(ZNetPeer peer)
        {
            yield return new WaitForSeconds(0.5f);
            if (ZNet.instance != null) ZNet.instance.Disconnect(peer);
        }

        /// <summary>Called by the host before it does its own join work (Better Continents sends its settings first): true = go on, false = the client was refused.</summary>
        public static bool Admit(ZRpc rpc)
        {
            try
            {
                if (ZNet.instance == null || !ZNet.instance.IsServer() || !UpgradeCore.Active) return true;
                var v = Verdict(rpc);
                if (v == JoinVerdict.Allow) return true;
                Refuse(rpc, v);
                return false;
            }
            catch (Exception e) { UpgradeLog.Error("join gate failed, the client is let in: " + e.Message); return true; }
        }
    }

    /// <summary>The server's PeerInfo handler: nobody is let into the world before the gate has seen them.</summary>
    [CorePatch(typeof(ZNet), "RPC_PeerInfo")]
    internal static class JoinGatePatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static bool Gate(ZRpc rpc) => JoinGate.Admit(rpc);
    }
}
