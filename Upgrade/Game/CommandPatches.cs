// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using HarmonyLib;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// Remember which admin's RPC is running a console command, so the answer can go back to THEM (ZNet.RemotePrint) and not only to the server console
    /// (CONSOLE-COMMAND-ROUTING-FACTS.md, "The answer back"). Cleared in a finalizer.
    /// </summary>
    [CorePatch(typeof(ZNet), "InternalCommand")]
    internal static class CommandPatches
    {
        public static ZRpc Caller;
        [HarmonyPrefix] private static void Capture(ZRpc rpc) => Caller = rpc;
        [HarmonyFinalizer] private static void Clear() => Caller = null;
    }

    /// <summary>Console output that also reaches the admin who typed the command on a remote client.</summary>
    internal static class Say
    {
        public static void To(ZRpc caller, string text)
        {
            foreach (var line in (text ?? "").Replace("\r", "").Split('\n'))
            {
                if (line.Length == 0) continue;
                try { Console.instance?.Print(line); } catch { }
                try { if (caller != null && ZNet.instance != null) ZNet.instance.RemotePrint(caller, line); } catch { }
            }
            UpgradeLog.Info("[biomeupgrade] " + (text ?? "").Replace("\n", " | "));
        }
    }
}
