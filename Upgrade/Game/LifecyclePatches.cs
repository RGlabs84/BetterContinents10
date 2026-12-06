// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Reflection;
using BiomeUpgrade.Core;
using HarmonyLib;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// When the state is read and published. WorldGenerator.Initialize(World) is the one choke point on every peer (ZNet.Awake for a server/host: ZNet.cs:378;
    /// RPC_PeerInfo for a client: ZNet.cs:1123; the menu: FejdStartup.cs:320). The prefix runs BEFORE the constructor, whose Pregenerate must already see the mode
    /// (rivers!) and whose s_cachedBiomes clear (WorldGenerator.cs:208-209) is unaffected because we only ever change what GetBiome returns.
    /// </summary>
    [CorePatch(typeof(WorldGenerator), nameof(WorldGenerator.Initialize))]
    internal static class LifecyclePatches
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Before(World world)
        {
            try { WorldStart.Prepare(world); }
            catch (Exception e) { UpgradeLog.Error("BiomeUpgrade state load failed, the world runs WITHOUT it: " + e); Runtime.Publish(null); }
        }

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void After(World world)
        {
            try { WorldStart.Finish(world); }
            catch (Exception e) { UpgradeLog.Error("BiomeUpgrade post-initialise failed: " + e); }
        }
    }

    /// <summary>A client forgets what the previous connection told it.</summary>
    [CorePatch(typeof(ZNet), "Awake")]
    internal static class ZNetAwakePatch
    {
        [HarmonyPrefix] private static void Reset() { SyncState.Reset(); JoinGate.Clear(); }
    }

    internal static class WorldStart
    {
        /// <summary>The modes a world can start in, for the log and for the visible notice.</summary>
        public static string Summary = "";

        public static void Prepare(World world)
        {
            if (world == null) { Runtime.Publish(null); return; }
            if (world.m_menu) { Runtime.Publish(null); return; }
            ModBridge.Bind();
            BuiltinRules.Ensure();
            var zn = ZNet.instance;
            bool client = zn != null && !zn.IsServer();
            if (client) { PrepareClient(world); return; }

            var host = Runtime.ResolveHost(world);
            UpgradeState s = null;
            string how;
            try { s = host.LoadState(world); }
            catch (Exception e) { UpgradeLog.Error("host " + host.Name + " could not load the state of world '" + world.m_worldName + "': " + e.Message); }
            var rules = Runtime.Rules;
            if (s != null && s.Seed != world.m_seed)
            {
                UpgradeLog.Error("world '" + world.m_worldName + "': the stored BiomeUpgrade state belongs to seed " + s.Seed + " but the world's seed is " + world.m_seed + "; the state is IGNORED (biome service OFF).");
                Notice.Set("BiomeUpgrade: the stored state does not belong to this world, the new biome is OFF.");
                s = null;
            }
            if (s == null && rules.Length > 0)
            {
                if (!world.m_needsDB)
                {
                    // never saved before: a new world is created WITH the biome
                    s = UpgradeState.Native(rules[0].Name, world.m_worldName, world.m_seed, Runtime.RealWorldRadiusFor(host), DateTime.UtcNow.Ticks, "created with " + rules[0].Name);
                    try { host.SaveState(world, s); } catch (Exception e) { UpgradeLog.Warn("could not store the Native state: " + e.Message); }
                    how = "new world, state Native";
                }
                else
                {
                    how = "OFF (no state for an existing world)";
                    UpgradeLog.Info("world '" + world.m_worldName + "' already has generated ground and NO BiomeUpgrade state: the biome '" + rules[0].Name + "' is OFF here (explored ground stays as it is; expected: this is how a world that was never upgraded starts). " +
                                 "An admin can plan the upgrade with the console command 'biomeupgrade' (a dry run, changes nothing).");
                    Notice.Set("BiomeUpgrade: this world has no upgrade state, the new biome '" + rules[0].Name + "' is OFF. Admin: run 'biomeupgrade' to plan the upgrade.");
                }
            }
            else how = s == null ? "no state, no rule registered: inert" : "state " + s;
            Runtime.Publish(s);
            WorldStart.Summary = "world '" + world.m_worldName + "' host " + host.Name + ": " + how;
        }

        private static void PrepareClient(World world)
        {
            var rules = Runtime.Rules;
            var s = SyncState.Received;
            if (!SyncState.ServerSpoke)
            {
                if (rules.Length > 0)
                {
                    UpgradeLog.Error("the server sent no BiomeUpgrade state (it does not run BiomeUpgrade, or the message did not arrive): the biome '" + rules[0].Name + "' is OFF on this client. Ground may differ from what the server generates.");
                    Notice.Set("BiomeUpgrade: the server did not send a biome state. '" + rules[0].Name + "' is OFF on your client; the map may not match the server.");
                }
                Runtime.Publish(null);
                WorldStart.Summary = "client: server sent nothing";
                return;
            }
            if (s != null && s.Seed != world.m_seed) UpgradeLog.Warn("the server's state names seed " + s.Seed + " but the world's seed is " + world.m_seed + " (using the server's state anyway)");
            if (s == null && rules.Length > 0)
            {
                UpgradeLog.Warn("the server runs BiomeUpgrade but has no state for this world: the biome '" + rules[0].Name + "' is OFF.");
                Notice.Set("BiomeUpgrade: the server has no upgrade state for this world; the new biome '" + rules[0].Name + "' is OFF.");
            }
            Runtime.Publish(s);
            WorldStart.Summary = "client: state from the server " + (s == null ? "(none)" : s.ToString());
        }

        public static void Finish(World world)
        {
            if (world == null || world.m_menu) return;
            ModBridge.Bind();
            BuiltinRules.Ensure();                                   // EWS/EWD have applied the world's own settings by now
            Runtime.SetScale(ModBridge.Stretch());
            Runtime.SetWaterLevel(ModBridge.WaterLevel());
            var snap = Runtime.Current;
            string res = "";
            foreach (var r in Runtime.Rules)
            {
                r.FailedResolves = 0;
                if (ModBridge.TryGetBiome(r.Name, out var b)) { r.Biome = b; r.Resolved = true; res += " rule '" + r.Name + "' -> biome " + (int)b; }
                else res += " rule '" + r.Name + "' does NOT resolve (is EWD installed with 'Biome data' on and a biome of that name?)";
            }
            UpgradeLog.Info(Summary + "; mode " + snap.Mode + "; coordinate scale " + Runtime.CoordinateScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ";" + (res.Length == 0 ? " no rules" : res));
            foreach (var r in Runtime.Rules)
                if (!r.Resolved && snap.Mode != WorldMode.Off)
                    Notice.Set("BiomeUpgrade: biome '" + r.Name + "' is unknown to Expand World Data on this machine (Biome data off, or the biome file is missing), so it cannot appear.");
        }
    }

    /// <summary>World.LoadWorld: lift the hidden key out of the list so nothing else ever sees it; World.SaveWorldFWLData: put it back while the file is written.</summary>
    [CorePatch(typeof(World), nameof(World.LoadWorld))]
    internal static class SaveKeyLoadPatch
    {
        [HarmonyPostfix] private static void Extract(World __result)
        {
            try { StateStore.ExtractFromWorld(__result); } catch (Exception e) { UpgradeLog.Warn("state extract failed: " + e.Message); }
        }
    }

    [CorePatch]
    internal static class SaveKeyPatches
    {
        private static MethodBase TargetMethod() => AccessTools.Method(typeof(World), nameof(World.SaveWorldFWLData), new[] { typeof(DateTime), typeof(FileWriter).MakeByRefType() });

        // First: Expand World Size copies the key list in ITS prefix (WorldSettings.PrepareSave); ours must already be in it.
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Add(World __instance, out bool __state)
        {
            __state = false;
            try { __state = StateStore.AddKeyForSave(__instance); } catch (Exception e) { UpgradeLog.Warn("state key not stamped: " + e.Message); }
        }

        [HarmonyFinalizer, HarmonyPriority(Priority.Last)]
        private static void Remove(World __instance, bool __state)
        {
            try { if (__state) StateStore.RemoveKeyAfterSave(__instance); } catch { }
        }
    }
}
