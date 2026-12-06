// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BiomeUpgrade.Core;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// 'biomeupgrade' (server or host; an admin's client forwards it: registered onlyServer + remoteCommand, the server checks adminlist.txt in RPC_RemoteCommand).
    ///   biomeupgrade                  dry run (default): preconditions, plan A and B, unplaced foreign locations. Writes nothing.
    ///   biomeupgrade confirm a|b [force]   back up, snapshot generated zones, write the state, remove foreign instances, delete minimap cache, ask for a restart.
    ///   biomeupgrade locations        place the new biome's own locations in ungenerated zones with vanilla's per-location coroutine.
    ///   biomeupgrade status           what is running and what is stored.
    /// The planning scans the whole disc through the live generator, so it runs on a worker thread and the report arrives a little later (UpgradeCore.Tick delivers it).
    /// </summary>
    internal static class UpgradeCommand
    {
        private sealed class Job { public Task<object> Task; public Action<object> Done; public ZRpc Caller; public string Label; }
        private static Job _job;

        public static void Register()
        {
            new Terminal.ConsoleCommand("biomeupgrade", "BiomeUpgrade: [plan] | confirm a|b [force] | locations | status. Server/admin only; the dry run changes nothing.",
                Run, isCheat: false, isNetwork: false, onlyServer: true, isSecret: false, allowInDevBuild: false, hideBehindDevCommands: false,
                optionsFetcher: null, alwaysRefreshTabOptions: false, remoteCommand: true, onlyAdmin: true);
        }

        /// <summary>Called every frame from UpgradeCore.Tick on the main thread: deliver finished worker results.</summary>
        public static void Tick()
        {
            var j = _job;
            if (j == null || !j.Task.IsCompleted) return;
            _job = null;
            try
            {
                if (j.Task.IsFaulted) Say.To(j.Caller, "biomeupgrade " + j.Label + " FAILED: " + j.Task.Exception?.GetBaseException().Message);
                else j.Done(j.Task.Result);
            }
            catch (Exception e) { Say.To(j.Caller, "biomeupgrade " + j.Label + " FAILED while finishing: " + e.Message); UpgradeLog.Error(e.ToString()); }
        }

        private static void Run(Terminal.ConsoleEventArgs args)
        {
            var caller = CommandPatches.Caller;
            try
            {
                string sub = args.Length > 1 ? args[1].ToLowerInvariant() : "plan";
                if (_job != null && sub != "status") { Say.To(caller, "biomeupgrade: a '" + _job.Label + "' job is still running, wait for its report."); return; }
                switch (sub)
                {
                    case "": case "plan": case "dry": case "dryrun": case "dry-run": Plan(args, caller, confirm: false); break;
                    case "confirm": Plan(args, caller, confirm: true); break;
                    case "locations": Locations(caller); break;
                    case "status": Status(caller); break;
                    default: Say.To(caller, "biomeupgrade [plan] | confirm a|b [force] | locations | status"); break;
                }
            }
            catch (Exception e) { Say.To(caller, "biomeupgrade failed: " + e.Message); UpgradeLog.Error(e.ToString()); }
        }

        // ------------------------------------------------------------------------------------------------ preconditions

        private sealed class Pre
        {
            public World World; public IUpgradeHost Host; public RelabelRule Rule; public Heightmap.Biome Biome;
            public readonly StringBuilder Lines = new StringBuilder(); public bool Ok = true;
            public void Pass(string s) => Lines.Append("  PASS  ").Append(s).Append('\n');
            public void Fail(string s) { Ok = false; Lines.Append("  FAIL  ").Append(s).Append('\n'); }
        }

        private static Pre Check(bool forWrite, bool needOff = true)
        {
            var p = new Pre();
            var zn = ZNet.instance;
            if (zn == null || !zn.IsServer()) { p.Fail("this is not the server or the host: run it on the server (an admin's client forwards it)"); return p; }
            p.Pass("running on the server/host");
            p.World = ZNet.World;
            if (p.World == null || WorldGenerator.instance == null || ZoneSystem.instance == null) { p.Fail("no world is loaded"); return p; }
            p.Pass("world '" + p.World.m_worldName + "' (seed " + p.World.m_seed + ") is loaded");
            if (!UpgradeCore.Active) { p.Fail("the plugin is inert in this process (a start-up error: see the BepInEx log)"); return p; }
            var rules = Runtime.Rules;
            if (rules.Length == 0) { p.Fail("no biome rule is active: " + BuiltinRules.Status); return p; }
            p.Rule = rules[0];
            p.Pass("biome rule registered: '" + p.Rule.Name + "' (" + p.Rule.Origin + ")");
            if (!ModBridge.EwdPresent) p.Fail("Expand World Data is not installed (the custom biome id comes from it)"); else p.Pass("Expand World Data is installed (" + ModBridge.EwdSummary() + ")");
            var bd = ModBridge.BiomeDataOn();
            if (bd == false) p.Fail("EWD 'Biome data' is OFF: the custom biome does not exist on this machine"); else if (bd == true) p.Pass("EWD 'Biome data' is on"); else p.Lines.Append("  NOT ASSESSED  EWD 'Biome data' (cannot read its switch)\n");
            if (ModBridge.TryGetBiome(p.Rule.Name, out p.Biome)) p.Pass("biome '" + p.Rule.Name + "' resolves to id " + (int)p.Biome); else p.Fail("biome '" + p.Rule.Name + "' does not resolve in EWD");
            p.Host = Runtime.ResolveHost(p.World);
            p.Pass("host: " + p.Host.Name);
            var mode = Runtime.Current.Mode;
            UpgradeState stored = null;
            try { stored = p.Host.LoadState(p.World); } catch { }
            if (!needOff) p.Pass("running mode is " + mode);
            else if (mode == WorldMode.Native) p.Fail("this world was created with the biome (mode Native): nothing to upgrade");
            else if (mode == WorldMode.Upgraded) p.Fail("this world is already upgraded (running mode Upgraded)");
            else if (stored != null && stored.Mode != WorldMode.Off && forWrite) p.Fail("an upgrade is already stored (" + stored + ") and waits for a restart");
            else p.Pass("running mode is Off (no upgrade applied yet)" + (stored != null && stored.Mode != WorldMode.Off ? "; NOTE: a stored upgrade waits for a restart" : ""));
            return p;
        }

        // ------------------------------------------------------------------------------------------------ plan / confirm

        private sealed class PlanResult { public PlanReport Report; public List<LocInst> Foreign; public HashSet<ZoneId> Snapshot; public Func<float, float, bool> Inside; }

        private static void Plan(Terminal.ConsoleEventArgs args, ZRpc caller, bool confirm)
        {
            var pre = Check(confirm);
            var sb = new StringBuilder("biomeupgrade " + (confirm ? "confirm" : "dry run (nothing is written)") + "\n").Append(pre.Lines);
            PinChoice want = PinChoice.None; bool force = false;
            if (confirm)
            {
                string opt = args.Length > 2 ? args[2].ToLowerInvariant() : "";
                if (opt == "a") want = PinChoice.A; else if (opt == "b") want = PinChoice.B;
                else { pre.Fail("say which pin: 'biomeupgrade confirm a' (inner radius) or 'confirm b' (holes); run the dry run to see both"); sb.Append("  FAIL  say which pin: 'confirm a' or 'confirm b'\n"); }
                force = args.HasArgumentAnywhere("force", 2);
            }
            if (!pre.Ok) { sb.Append("RESULT FAIL: preconditions not met, nothing was changed."); Say.To(caller, sb.ToString()); return; }

            var zs = ZoneSystem.instance; var gen = WorldGenerator.instance;
            var snapshot = new HashSet<ZoneId>();
            foreach (var z in zs.m_generatedZones) snapshot.Add(new ZoneId(z.x, z.y));
            var unplaced = LocationOps.SnapshotUnplaced(zs);
            float radius = Runtime.RealWorldRadiusFor(pre.Host);
            int padding = 2; foreach (var a in args.Args) if (a.StartsWith("padding=", StringComparison.OrdinalIgnoreCase) && int.TryParse(a.Substring(8), out var pd) && pd >= 0 && pd <= 8) padding = pd;
            var biome = pre.Biome;
            sb.Append("  planning on a worker thread: " + snapshot.Count + " generated zones, radius " + radius.ToString("0", CultureInfo.InvariantCulture) + " m, padding " + padding + "; the report follows\n");
            Say.To(caller, sb.ToString());

            Func<float, float, bool> inside = (x, z) => gen.GetBiome(x, z) == biome;   // the live generator with the service in preview (unpinned, as if upgraded)
            _job = new Job
            {
                Label = confirm ? "confirm" : "plan", Caller = caller,
                Task = Task.Run<object>(() =>
                {
                    Runtime.Preview = true;
                    try
                    {
                        var rep = UpgradePlanner.Plan(new PlanInput { Generated = snapshot, RealRadius = radius, InsideRegion = inside, PaddingZones = padding });
                        var foreign = unplaced.Where(i => inside(i.X, i.Z)).ToList();
                        return new PlanResult { Report = rep, Foreign = foreign, Snapshot = snapshot, Inside = inside };
                    }
                    finally { Runtime.Preview = false; }
                }),
                Done = r => { var pr = (PlanResult)r; if (confirm) Confirm(pre, pr, want, force, caller); else Report(pre, pr, caller); }
            };
        }

        private static void Report(Pre pre, PlanResult pr, ZRpc caller)
        {
            var sb = new StringBuilder(pr.Report.Render());
            sb.Append(LocationOps.Describe(pr.Foreign));
            sb.Append("RESULT dry run complete. Nothing was written. ");
            sb.Append(pr.Report.Recommendation == PinChoice.None ? "No generated zone touches the new region: 'biomeupgrade confirm a' (or b) upgrades without any pin."
                                                                  : "To apply: 'biomeupgrade confirm " + (pr.Report.Recommendation == PinChoice.B ? "b" : "a") + "' (recommended).");
            Say.To(caller, sb.ToString());
        }

        private static void Confirm(Pre pre, PlanResult pr, PinChoice want, bool force, ZRpc caller)
        {
            var log = new StringBuilder();
            var zs = ZoneSystem.instance;
            if (zs == null || ZNet.instance == null || ZNet.World != pre.World) { Say.To(caller, "biomeupgrade confirm ABORTED: the world changed while planning. Nothing was written."); return; }
            // ground generated while the plan was computed: any new zone that touches the region would be missed by the pin
            var fresh = new List<ZoneId>();
            foreach (var z in zs.m_generatedZones) { var id = new ZoneId(z.x, z.y); if (!pr.Snapshot.Contains(id)) fresh.Add(id); }
            var missed = fresh.Where(f => UpgradePlanner.TouchesRegion(f, pr.Inside)).ToList();
            if (missed.Count > 0) { Say.To(caller, "biomeupgrade confirm ABORTED: " + missed.Count + " zone(s) touching the new region were generated while planning (players are exploring). Nothing was written; run confirm again."); return; }
            var flagged = pr.Foreign.Where(i => i.Flagged).ToList();
            if (flagged.Count > 0 && !force) { Say.To(caller, "biomeupgrade confirm REFUSED: " + flagged.Count + " boss/vegvisir location(s) would land in the new region (" + string.Join(", ", flagged.Select(f => f.Name)) + "). Nothing was written. Add the word 'force' to remove them anyway."); return; }

            PinChoice choice = pr.Report.Holes.Length == 0 ? PinChoice.None : want;
            string lostA = pr.Report.OptionALostKm2.ToString("0.00", CultureInfo.InvariantCulture), lostB = pr.Report.OptionBLostKm2.ToString("0.00", CultureInfo.InvariantCulture);
            try
            {
                ZNet.instance.Save(true);                                  // the disk must be current before it is copied
                pre.Host.BackupWorld(pre.World, "pre-" + pre.Rule.Name);
                log.Append("backup written: ").Append(DefaultHost.LastBackupPath ?? "(host-specific location)").Append('\n');
            }
            catch (Exception e) { Say.To(caller, "biomeupgrade confirm REFUSED: the backup failed (" + e.Message + "). Nothing was changed."); return; }

            string backupDir = DefaultHost.LastBackupPath;
            if (pr.Foreign.Count > 0)
            {
                try { if (backupDir != null) File.WriteAllLines(Path.Combine(backupDir, "removed-locations.txt"), pr.Foreign.Select(f => f.Name + " " + f.X.ToString("0.#", CultureInfo.InvariantCulture) + " " + f.Z.ToString("0.#", CultureInfo.InvariantCulture) + " zone " + f.Zone.x + "," + f.Zone.y)); } catch { }
                int n = LocationOps.Remove(zs, pr.Foreign);
                log.Append("removed ").Append(n).Append(" unplaced foreign location instance(s) inside the region\n");
            }
            var state = UpgradePlanner.MakeState(pr.Report, choice, pre.Rule.Name, pre.World.m_worldName, pre.World.m_seed, DateTime.UtcNow.Ticks,
                "upgraded from Off; " + pr.Snapshot.Count + " generated zones at cutover; pin " + choice);
            pre.Host.SaveState(pre.World, state);
            ZNet.instance.Save(true);                                      // stamps the state into the .fwl2 now, not in 30 minutes
            log.Append("state saved: ").Append(state).Append(" (written into the .fwl2 and the sidecar mirror)\n");
            log.Append(MinimapCache.Delete(pre.World)).Append('\n');
            log.Append(choice == PinChoice.None ? "no pin needed (no generated zone touches the region)\n"
                       : choice == PinChoice.A ? "pin A: inner radius " + pr.Report.InnerRadiusReal.ToString("0", CultureInfo.InvariantCulture) + " m, loses " + lostA + " km2 of the new biome\n"
                       : "pin B: " + pr.Report.Holes.Length + " hole zones, loses " + lostB + " km2 of the new biome\n");
            log.Append("RESULT DONE. RESTART THE SERVER NOW: the running world keeps its current ground until then, and every client receives the state when it connects after the restart.");
            Say.To(caller, log.ToString());
        }

        // ------------------------------------------------------------------------------------------------ locations / status

        private static void Locations(ZRpc caller)
        {
            var pre = Check(false, needOff: false);
            var sb = new StringBuilder("biomeupgrade locations\n").Append(pre.Lines);
            if (!pre.Ok || pre.Rule == null || pre.World == null || pre.Host == null) { sb.Append("RESULT FAIL: nothing was changed."); Say.To(caller, sb.ToString()); return; }
            if (Runtime.Current.Mode == WorldMode.Off) { sb.Append("RESULT FAIL: the biome is not running in this world yet (mode Off): confirm the upgrade and restart first. Nothing was changed."); Say.To(caller, sb.ToString()); return; }
            if (!ModBridge.TryGetBiome(pre.Rule.Name, out var biome)) { sb.Append("RESULT FAIL: the biome does not resolve. Nothing was changed."); Say.To(caller, sb.ToString()); return; }
            if (!LocationOps.GridHasBiome(pre.World, biome, out int pts))
            {
                sb.Append("RESULT FAIL: the world's alt-biome grid has no points of '" + pre.Rule.Name + "' (it was built before the biome existed), so vanilla's location picker has no zones to choose from. Nothing was changed.");
                Say.To(caller, sb.ToString()); return;
            }
            var locs = LocationOps.LocationsOf(ZoneSystem.instance, biome);
            sb.Append("  grid points of the biome: " + pts + "; " + LocationOps.PoolStats(ZoneSystem.instance, pre.World, biome) + "; locations to place: " + locs.Count + "\n");
            Say.To(caller, sb.ToString());
            LocationOps.CellRange(pre.World, biome, out float cmin, out float cmax);
            ZoneSystem.instance.StartCoroutine(LocationOps.Place(ZoneSystem.instance, locs, s => Say.To(caller, s), cmin, cmax, biome, Runtime.RealWorldRadiusFor(pre.Host), LocationFit.Enabled == null || LocationFit.Enabled.Value));
        }

        private static void Status(ZRpc caller)
        {
            var s = Runtime.Current;
            var sb = new StringBuilder("biomeupgrade status\n");
            sb.Append("  plugin " + UpgradeCoreBuild.Version + ", active " + UpgradeCore.Active + ", host " + (Runtime.ActiveHost?.Name ?? "none") + "\n");
            sb.Append("  running mode " + s.Mode + (s.State != null ? ", " + s.State : "") + "\n");
            sb.Append("  rules: " + (Runtime.Rules.Length == 0 ? "none" : string.Join(", ", Runtime.Rules.Select(r => r.Name + (r.Resolved ? "=" + (int)r.Biome : "=unresolved") + " [" + r.Origin + "]"))) + "\n");
            sb.Append("  " + BuiltinRules.Status + "\n");
            sb.Append("  coordinate scale " + Runtime.CoordinateScale.ToString("0.###", CultureInfo.InvariantCulture) + ", EWD " + ModBridge.EwdSummary() + ", EWS " + ModBridge.EwsSummary() + "\n");
            sb.Append("  " + WorldStart.Summary + "\n");
            try
            {
                var w = ZNet.World; var h = Runtime.ActiveHost;
                var stored = w != null && h != null ? h.LoadState(w) : null;
                sb.Append("  stored state: " + (stored == null ? "none" : stored.ToString()) + (stored != null && stored.Mode != s.Mode ? "   (differs from the running mode: applies at the next start)" : "") + "\n");
            }
            catch { }
            Say.To(caller, sb.ToString());
        }
    }
}
