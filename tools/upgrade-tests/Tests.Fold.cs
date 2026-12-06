// Added by Wubarrk on 2026-11-24 for the folded upgrade core, the join gate, the live overlay and the pole fixes (0.11.0).
//
// The fold (no Harmony attribute on the core's classes, every patch applied once), the join gate's rule, upgrade-only mode, the live overlay that the core plans against (the
// lab's phase U3), and the pole fixes on a plain Expand World Size world (the arithmetic on a 20 km stretch-2 grid, the transpilers on the game's IL, run after the REAL
// Expand World Size 1.45 transpiler for EnvMan).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using BetterContinents;
using BiomeUpgrade.Core;
using BiomeUpgrade.Game;
using HarmonyLib;
using UnityEngine;
using BC = BetterContinents.BetterContinents;

namespace UpgradeTests;

internal static partial class Program
{
  const string EwsDll = Libs + "/1.0/thirdparty/expand-world-size-2026-10-26/ExpandWorldSize-1.45.0/ExpandWorldSize.dll";

  // ----------------------------------------------------------------------------------------------------------------
  // The fold: nothing of the core is a Harmony attribute, every class is patched by hand, once
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Fold()
  {
    Section("the fold: no [HarmonyPatch] on the core, one list of patch classes, each target patched once");
    var assembly = typeof(UpgradeCore).Assembly;
    Type[] types;
    try { types = assembly.GetTypes(); }
    catch (ReflectionTypeLoadException e) { types = [.. e.Types.Where(t => t != null)!]; }
    var coreTypes = types.Where(t => t.Namespace is { } ns && (ns == "BiomeUpgrade.Core" || ns == "BiomeUpgrade.Game")).ToArray();
    C(coreTypes.Length > 40, $"the core's types are in Better Continents' assembly ({coreTypes.Length} types in BiomeUpgrade.Core and BiomeUpgrade.Game)");
    var attributed = coreTypes.Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0
      || t.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Any(m => m.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0)).ToArray();
    C(attributed.Length == 0, $"no type of the core carries [HarmonyPatch], so Better Continents' PatchAll() cannot apply it (0 of {coreTypes.Length} do{(attributed.Length > 0 ? ": " + string.Join(", ", attributed.Select(t => t.Name)) : "")})");
    var marked = coreTypes.Where(t => t.GetCustomAttribute<CorePatchAttribute>() != null).ToHashSet();
    C(marked.SetEquals(UpgradeCore.PatchClasses), $"every class marked CorePatch is in UpgradeCore.PatchClasses and the list has no other ({marked.Count} of {UpgradeCore.PatchClasses.Length})");

    // What each class patches, read without patching (GetBiome calls the engine's noise, which Harmony cannot copy offline: "ECall methods must be packaged into a system module").
    var plans = UpgradeCore.PatchClasses.ToDictionary(t => t, UpgradeCore.Describe);
    var targets = plans.Values.Select(p => p.Target).ToList();
    C(targets.Distinct().Count() == targets.Count && targets.Count == 12, $"the {targets.Count} patch classes have {targets.Distinct().Count()} different targets: no game method is patched twice by the core");
    var getBiome = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.GetBiome), [typeof(float), typeof(float), typeof(float), typeof(bool)]);
    var relabel = plans[typeof(RelabelPatches)];
    C(relabel.Target == getBiome && relabel.Prefix != null && relabel.Postfix != null && relabel.Finalizer == null, "WorldGenerator.GetBiome(float, float, float, bool): the core has exactly one prefix and one postfix on it (the real-metres capture and the relabel)");
    C(relabel.Prefix!.priority == Priority.First && relabel.Postfix!.priority == Priority.Last, "...with the priorities the core was written for (prefix First, postfix Last)");
    var pregenerate = plans[typeof(PregeneratePatches)];
    C(pregenerate.Target == AccessTools.Method(typeof(WorldGenerator), "Pregenerate") && pregenerate.Prefix != null && pregenerate.Finalizer != null && pregenerate.Postfix == null, "WorldGenerator.Pregenerate: the core's prefix and finalizer, one each (Better Continents has none of its own on it now)");
    var gateTarget = plans[typeof(JoinGatePatch)];
    C(gateTarget.Target == AccessTools.Method(typeof(ZNet), "RPC_PeerInfo") && gateTarget.Prefix != null && gateTarget.Prefix.priority == Priority.First, "ZNet.RPC_PeerInfo: the join gate's prefix, first");
    var harmony = new Harmony("bc.test.core");
    try
    {
      int ok = 0;
      var others = UpgradeCore.PatchClasses.Where(t => t != typeof(RelabelPatches)).ToArray();
      foreach (var line in LogHandler.During(() => ok = others.Count(t => UpgradeCore.PatchClass(harmony, t))).Where(l => l.Contains("patch class")))
        Info(line.Split('\n')[0]);
      C(ok == others.Length, $"the other patch classes apply by hand on the game's methods ({ok} of {others.Length})");
      var patched = Harmony.GetAllPatchedMethods().Where(m => Harmony.GetPatchInfo(m) is { } i && i.Owners.Contains("bc.test.core")).ToList();
      C(patched.Count == 11 && patched.All(m => { var i = Harmony.GetPatchInfo(m); return i.Prefixes.Count(p => p.owner == "bc.test.core") <= 1 && i.Postfixes.Count(p => p.owner == "bc.test.core") <= 1 && i.Finalizers.Count(p => p.owner == "bc.test.core") <= 1; }),
        $"{patched.Count} of 11 game methods carry the core's patches, each at most one prefix, one postfix and one finalizer of the core's");
      var gate = Harmony.GetPatchInfo(AccessTools.Method(typeof(ZNet), "RPC_PeerInfo"));
      C(gate != null && gate.Prefixes.Count(p => p.owner == "bc.test.core") == 1 && gate.Prefixes.Single(p => p.owner == "bc.test.core").priority == Priority.First, "ZNet.RPC_PeerInfo carries the join gate's prefix once, first");
    }
    finally
    {
      harmony.UnpatchAll("bc.test.core");
    }
    C(!Harmony.GetAllPatchedMethods().Any(m => Harmony.GetPatchInfo(m) is { } i && i.Owners.Contains("bc.test.core")), "unpatching the core's one Harmony instance takes every one of its patches off");
    var started = UpgradeCore.StartNote;
    C(UpgradeCore.HarmonyId == "wubarrk.biomeupgrade.core" && UpgradeCore.StandaloneId == "wubarrk.biomeupgrade" && UpgradeCore.StandaloneDomainKey == "wubarrk.biomeupgrade.loaded",
      $"the core's Harmony id differs from the standalone plugin's, and the standalone's id and domain key are the ones a stale BiomeUpgrade.dll is looked up by (start note: {started})");
    C(UpgradeCoreBuild.Protocol >= 3, $"the core's wire protocol is {UpgradeCoreBuild.Protocol} (the join hello needs 3 or more)");
  }

  // ----------------------------------------------------------------------------------------------------------------
  // The join gate
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void JoinGateChecks()
  {
    Section("the join gate: a client without the core is refused on a world with a running upgrade state");
    int required = UpgradeCoreBuild.Protocol;
    C(JoinGate.Decide(false, false, 0, required) == JoinVerdict.Allow && JoinGate.Decide(false, true, 0, required) == JoinVerdict.Allow, "a world with no running state asks nothing of anyone: a client with and without the core are let in");
    C(JoinGate.Decide(true, false, 0, required) == JoinVerdict.NoCore, "a running state and no hello (vanilla, an old Better Continents, the standalone BiomeUpgrade): refused as having no core");
    C(JoinGate.Decide(true, true, required, required) == JoinVerdict.Allow && JoinGate.Decide(true, true, required + 5, required) == JoinVerdict.Allow, "a hello of this protocol or a newer one: let in (>=, never ==)");
    C(JoinGate.Decide(true, true, required - 1, required) == JoinVerdict.OldProtocol && JoinGate.Decide(true, true, 0, required) == JoinVerdict.OldProtocol, "a hello of a lower protocol: refused with the custom text");
    C(!JoinGate.StateActive(null) && !JoinGate.StateActive(new UpgradeState(WorldMode.Off, "", "w", 1, 10000f, PinKind.None, 0f, [], 0, 0, "")) && JoinGate.StateActive(UpgradeState.Native("wastes", "w", 1, 10000f, 0, "")), "the state is active in mode Native and Upgraded, not Off and not absent");
    var upgraded = new UpgradeState(WorldMode.Upgraded, "wastes", "w", 1, 10000f, PinKind.None, 0f, [], 0, 0, "");
    C(JoinGate.StateActive(upgraded), "...Upgraded too");
    C(JoinGate.RefusalText(upgraded).Contains("wastes") && JoinGate.RefusalText(null).Contains("Update"), "the refusal text names the biome and says what to do");
    C(JoinGate.HelloRpc == "BiomeUpgrade_Hello" && JoinGate.RefuseRpc == "BiomeUpgrade_Refuse", "the two RPC names (a later core reads them with >=)");
    var hosts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."), "BetterContinents.ZNetPatch.cs").FirstOrDefault();
    var zn = hosts != null ? File.ReadAllText(hosts) : "";
    C(zn.Contains("JoinGate.Admit"), "Better Continents' own PeerInfo redirect asks the gate before it sends a joining client the world's settings");
  }

  // ----------------------------------------------------------------------------------------------------------------
  // Upgrade-only mode and the command forward
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void UpgradeOnly(string work)
  {
    Section("upgrade-only mode: a world without our files is the core's own, and 'bc upgrade' forwards to it");
    var plain = Path.Combine(work, "PlainWorld");
    Directory.CreateDirectory(plain);
    C(!BcUpgradeHost.OwnsFolder(plain), "a world folder with no Better Continents settings and no sidecar is not ours (the core's DefaultHost serves it)");
    File.WriteAllText(Path.Combine(plain, BC.ConfigFileName), "x");
    C(BcUpgradeHost.OwnsFolder(plain), "with Better Continents' settings in it, it is ours");
    File.Delete(Path.Combine(plain, BC.ConfigFileName));
    new UpgradeSidecar { Note = "n" }.Write(plain);
    C(BcUpgradeHost.OwnsFolder(plain), "with the upgrade sidecar in it, it is ours");
    // The planted control state (the lab's 'Native'): written by 'plant', read back by the host the core uses for a world that has the sidecar.
    var planted = Path.Combine(work, "PlantedWorld");
    Directory.CreateDirectory(planted);
    new UpgradeSidecar { Note = "keep" }.Write(planted);
    bool Plant_(params string[] more) { var args = new List<string> { "plant", planted }; args.AddRange(more); using var quiet = new StringWriter(); var old = System.Console.Out; System.Console.SetOut(quiet); try { return Plant([.. args]) == 0; } finally { System.Console.SetOut(old); } }
    var okNative = Plant_("native", "wastes", "4242", "PlantedWorld", "20000");
    var read = BcUpgradeHost.LoadStateFrom(planted);
    C(okNative && read is { Mode: WorldMode.Native, BiomeName: "wastes", Seed: 4242, RealRadius: 20000f } && BcUpgradeHost.OwnsFolder(planted) && JoinGate.StateActive(read),
      "'plant native' writes a Native state into the sidecar: the host reads it back (wastes, seed 4242, radius 20000), owns the world, and the join gate counts it as active");
    C(Plant_("off", "wastes", "4242") && BcUpgradeHost.LoadStateFrom(planted) is { Mode: WorldMode.Off } && Plant_("clear") && BcUpgradeHost.LoadStateFrom(planted) == null && UpgradeSidecar.Read(planted, _ => { })?.Note == "keep", "'plant off' and 'plant clear' work, and the note already in the sidecar is kept");
    var forwarded = new List<string>();
    var saved = BiomeUpgradeCommands.ForwardToCore;
    var savedWorld = BiomeUpgradeCommands.CurrentWorld;
    try
    {
      BiomeUpgradeCommands.ForwardToCore = forwarded.Add;
      BiomeUpgradeCommands.CurrentWorld = () => new BiomeUpgradeCommands.WorldInfo { Name = "Plain", Folder = plain, RunsTheWorld = true, UsesBetterContinents = false };
      foreach (var line in new[] { "plan", "confirm a", "confirm b force", "locations", "status" })
        BiomeUpgradeCommands.RunLine(line, _ => { });
      C(forwarded.SequenceEqual(["plan", "confirm a", "confirm b force", "locations", "status"]), $"on a world without Better Continents 'bc upgrade plan|confirm a|confirm b force|locations|status' go to 'biomeupgrade' unchanged ({forwarded.Count} of 5)");
      forwarded.Clear();
      var said = new List<string>();
      BiomeUpgradeCommands.RunLine("map wastes.png", said.Add);
      C(forwarded.Count == 0 && said.Any(l => l.Contains("does not use Better Continents") && l.Contains("biomeupgrade")), "'bc upgrade map' needs a Better Continents world: it is refused, and points at 'biomeupgrade'");
      BiomeUpgradeCommands.CurrentWorld = () => new BiomeUpgradeCommands.WorldInfo { Name = "Ours", Folder = plain, RunsTheWorld = true, UsesBetterContinents = true };
      BiomeUpgradeCommands.RunLine("plan", said.Add);
      C(forwarded.Count == 0, "on a Better Continents world the command is Better Continents' own: nothing is forwarded");
    }
    finally
    {
      BiomeUpgradeCommands.ForwardToCore = saved;
      BiomeUpgradeCommands.CurrentWorld = savedWorld;
    }
    // Inert on a world with no state and no rule: mode Off answers legacy everywhere, whatever else is installed.
    Runtime.Publish(null);
    int answers = 0, notLegacy = 0;
    for (float x = -20000f; x <= 20000f; x += 997f)
      for (float z = -20000f; z <= 20000f; z += 991f)
      {
        answers++;
        if (!Api.IsLegacy(x, z, false) || !Api.IsLegacy(x, z, true))
          notLegacy++;
      }
    C(notLegacy == 0 && Api.Mode == WorldMode.Off, $"no state: the core answers 'legacy' at every one of {answers} points (mode {Api.Mode}): nothing changes in a world that has no upgrade");
  }

  // ----------------------------------------------------------------------------------------------------------------
  // U3: the overlay is live while the core's mode is Off, and the core plans against it
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void LiveOverlay(string work)
  {
    Section("U3: the staged overlay is live before the core plans, and the pin it makes protects the explored ground");
    var folder = Path.Combine(work, "WorldU3");
    Directory.CreateDirectory(folder);
    var overlay = BiomeOverlay.FromMask("Plains", 21000f, 42, (c, r) => c >= 21 && r >= 12 && r < 30);
    // ('bc upgrade map ... confirm' loading the overlay live through BiomeUpgradeCommands.GoLive is checked in tools/ewd-tests, mode "wastes", where the biome exists.)
    // The planning, as 'biomeupgrade' runs it: mode Off, the preview flag up on the worker, the region = where the live generator says the new biome is.
    BiomeOverlayStore.Gate = (x, z) => { var scale = Api.CoordinateScale; return !Api.IsLegacy(x * scale, z * scale, false); };
    Runtime.Publish(null);
    var generated = new HashSet<ZoneId>();
    for (int zx = 40; zx <= 90; zx++) for (int zz = -30; zz <= 30; zz++) generated.Add(new ZoneId(zx, zz));   // an explored block east of the origin
    bool Region(float x, float z) => BiomeOverlayStore.TryBiome(x, z, out _);

    // before the fix: the overlay was only on disk
    BiomeOverlayStore.Set(null, null, null);
    PlanReport none;
    Runtime.Preview = true;
    try { none = UpgradePlanner.Plan(new PlanInput { Generated = generated, RealRadius = 10000f, InsideRegion = Region, PaddingZones = 2 }); }
    finally { Runtime.Preview = false; }
    C(none.RegionZones == 0 && none.Holes.Length == 0, $"overlay not live (the 0.11.0 defect): the plan sees a region of {none.RegionZones} zones and {none.Holes.Length} holes, so the pin would protect nothing");

    // after: the overlay is live while the mode is Off
    BiomeOverlayStore.Set(overlay, null, null);
    C(!Region(2000f, 0f) && !Region(-5000f, 0f), "mode Off, live overlay, no preview: the gate is shut, so the running world's ground does not change (0 points)");
    PlanReport report;
    Runtime.Preview = true;
    try { report = UpgradePlanner.Plan(new PlanInput { Generated = generated, RealRadius = 10000f, InsideRegion = Region, PaddingZones = 2 }); }
    finally { Runtime.Preview = false; }
    C(report.RegionZones > 0 && report.GeneratedInRegionRaw > 0, $"overlay live: the plan sees {report.RegionZones} zones of the region and {report.GeneratedInRegionRaw} explored zones inside it");
    C(report.Holes.Length > 0 || report.InnerRadiusReal > 0f, $"...and offers a pin ({report.Holes.Length} hole zones, inner radius {report.InnerRadiusReal:0} m)");
    var state = UpgradePlanner.MakeState(report, PinChoice.B, "Plains", "U3", 1, 1, "test");
    var pin = new PinMap(state);
    int protectedZones = 0, inRegion = 0;
    foreach (var z in generated)
      if (Region(z.CenterX, z.CenterZ) || PreviewRegion(z.CenterX, z.CenterZ))
      {
        inRegion++;
        if (pin.IsPinned(z.CenterX, z.CenterZ)) protectedZones++;
      }
    C(inRegion > 0 && protectedZones == inRegion, $"PinMap B pins the centre of every explored zone inside the region ({protectedZones} of {inRegion})");
    // after the restart: mode Upgraded with the pin
    Runtime.Publish(state);
    int explored = 0, changedExplored = 0, ungenerated = 0, applied = 0;
    foreach (var zx in Enumerable.Range(30, 70))
      foreach (var zz in Enumerable.Range(-25, 51))
      {
        var id = new ZoneId(zx, zz);
        bool gen = generated.Contains(id);
        bool inside = overlay.Contains(id.CenterX, id.CenterZ);
        if (!inside) continue;
        bool put = BiomeOverlayStore.TryBiome(id.CenterX, id.CenterZ, out _);
        if (gen) { explored++; if (put) changedExplored++; }
        else { ungenerated++; if (put) applied++; }
      }
    C(explored > 0 && changedExplored == 0, $"Upgraded with the pin: {changedExplored} of {explored} explored zones in the region are changed (the lab's U3 changed 103 of 1,614 points)");
    C(ungenerated > 0 && applied > 0, $"...and the biome appears on ungenerated ground ({applied} of {ungenerated} region zones outside the pin)");
    Runtime.Publish(null);
    BiomeOverlayStore.Set(null, null, null);
    BiomeOverlayStore.Gate = null;
  }

  static bool PreviewRegion(float x, float z)
  {
    Runtime.Preview = true;
    try { return BiomeOverlayStore.TryBiome(x, z, out _); }
    finally { Runtime.Preview = false; }
  }

  // ----------------------------------------------------------------------------------------------------------------
  // The pole fixes
  // ----------------------------------------------------------------------------------------------------------------
  static float Hypot(float a, float b) => (float)Math.Sqrt((double)a * a + (double)b * b);

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Poles(string work)
  {
    Section("pole fixes: the arithmetic on a 20 km stretch-2 grid; stretch 1 changes nothing");
    PoleFixes.Set(false, 1f);
    int points = 0, differ = 0;
    for (float x = -21000f; x <= 21000f; x += 150f)
      for (float z = -21000f; z <= 21000f; z += 150f)
      {
        points++;
        if (PoleFixes.IsDeepnorthAt(x, z) != WorldGenerator.IsDeepnorth(x, z) || PoleFixes.IsDeepnorthReal(x, z, 1f) != WorldGenerator.IsDeepnorth(x, z)) differ++;
      }
    C(differ == 0, $"stretch 1 (and the switch off): IsDeepnorth at {points:N0} points of a 42 km square differs from the game's at {differ} of them");

    PoleFixes.Set(true, 2f);
    int wrongNow = 0, mismatch = 0, atDifferent = 0;
    for (float x = -21000f; x <= 21000f; x += 150f)
      for (float z = -21000f; z <= 21000f; z += 150f)
      {
        // The biome's own ring (what GetBiome sees after Expand World Size divides the coordinates), by the game's formula written out.
        bool biomeRing = SeaPatches.GameDeep(x / 2f, z / 2f);
        if (PoleFixes.IsDeepnorthAt(x, z) != biomeRing) mismatch++;
        if (WorldGenerator.IsDeepnorth(x, z) != biomeRing) atDifferent++;
      }
    C(mismatch == 0, $"stretch 2: the snow paint's question agrees with the biome's ring at every one of {points:N0} points ({mismatch} differ); the game's own question disagreed at {atDifferent:N0} of them (before the fix)");
    C(!PoleFixes.IsDeepnorthAt(0f, 15900f) && PoleFixes.IsDeepnorthAt(0f, 16100f) && !PoleFixes.IsDeepnorthAt(0f, 8100f) && WorldGenerator.IsDeepnorth(0f, 8100f) && WorldGenerator.IsDeepnorth(0f, 15900f),
      "on the axis the Deep North begins at z = +16,000 m real after the fix (+8,000 m before: snow was painted 8,000 m short)");
    PoleFixes.Set(false, 1f);

    Section("pole fixes: bc_poles at real positions of New Dawn (stretch 2): what each consumer answers before and after");
    foreach (var (px, pz) in new[] { (0f, 8300f), (0f, 12000f), (0f, 15900f), (0f, 16100f), (0f, -8300f), (0f, -16100f), (11500f, 0f), (18000f, 9000f) })
      foreach (var line in PoleCommands.Probe(px, pz, 2f))
        Info(line);
    var probe = PoleCommands.Probe(0f, 12000f, 2f).ToList();
    C(probe.Count == 8 && probe.All(l => l.StartsWith("[poles]")), "bc_poles at: eight tagged lines (the position, the ground, snow, felt sea, drawn calm sea, drawn red sea, two weathers)");
    C(probe[2].Contains("before Deep North yes -> after no") && probe[3].Contains("before 1 -> after 0"), "at (0, 12,000): the snow paint was Deep North (stock ring at 8,000) and now is not; the felt calm sea was 1 and is 0");
    C(probe[6].Contains("after no") && probe[7].Contains("-> after no"), "...and neither weather flags the Ashlands or the Deep North there");
    var state = PoleCommands.State(true, true, 2f, true, false).ToList();
    C(state[0].Contains("ON") && state[0].Contains("stretch 2") && !PoleCommands.State(false, true, 1f, true, false).First().Contains("ON"), "bc_poles: the state line says on or off with the reason inputs");

    Section("pole fixes: the calm sea's fade (WaterVolume, Fish) and the sea field's rings");
    PoleFixes.Set(true, 2f);
    SeaField.Current = null;
    float Fade(float x, float z) { var wx = x; var wz = z; PoleFixes.DeepNorthWaveFadePrefix(ref wx, ref wz); return (float)WorldGenerator.DeepNorthWaveFade(wx, wz); }
    C(Fade(0f, 8300f) == 0f && Fade(0f, 16300f) == 0.75f && Fade(0f, 16500f) == 1f, $"fade at z 8,300 / 16,300 / 16,500 m real: {Fade(0f, 8300f):0.00} / {Fade(0f, 16300f):0.00} / {Fade(0f, 16500f):0.00} (the game's, unfixed: {WorldGenerator.DeepNorthWaveFade(0f, 8300f):0.00} / {WorldGenerator.DeepNorthWaveFade(0f, 16300f):0.00} / {WorldGenerator.DeepNorthWaveFade(0f, 16500f):0.00})");
    int fadeDiffer = 0, fadePoints = 0;
    for (float x = -21000f; x <= 21000f; x += 300f)
      for (float z = -21000f; z <= 21000f; z += 300f)
      {
        fadePoints++;
        if (Math.Abs(Fade(x, z) - (float)WorldGenerator.DeepNorthWaveFade(x / 2f, z / 2f)) > 1e-6f) fadeDiffer++;
      }
    C(fadeDiffer == 0, $"the fade equals the game's at the stretched position at {fadePoints - fadeDiffer:N0} of {fadePoints:N0} points");
    PoleFixes.Set(false, 1f);
    float f1 = 0f, f2 = 0f;
    f1 = Fade(0f, 8300f); f2 = (float)WorldGenerator.DeepNorthWaveFade(0f, 8300f);
    C(f1 == f2, "fixes off: the prefix leaves the coordinates alone (same fade as the game's)");

    PoleFixes.Set(true, 2f);
    var settings = BC.BetterContinentsSettings.Disabled();
    C(SeaPatches.Candidate(settings) && SeaPatches.Why(settings).Contains("stretches"), "a plain world with the fixes on is a candidate for BC's own sea (the shader's circles are moved by it)");
    var input = SeaPatches.Input(settings, true);
    C(!input.Deep!(0f, 15900f) && input.Deep(0f, 16100f) && !input.Hot!(0f, -15900f) && input.Hot(0f, -16100f), "the field's Deep North begins at z = +16,000 and its hot sea at z = -16,000 (the game's circles at real metres: +8,000 / -8,000)");
    C(input.GameDeep!(0f, 8100f) && !input.Deep(0f, 8100f) && input.GameHot!(0f, -8100f) && !input.Hot(0f, -8100f), "...so the game's drawn circles and the field differ at 8,100 m: the field is not 'the game's own sea', and BC's shader draws");
    C(SeaPatches.FieldRadius(settings) == 21000f, $"the field spans the world's edge ({SeaPatches.FieldRadius(settings):0} m: Expand World Size's total radius, or 10,500 x stretch when it cannot be read)");
    PoleFixes.Set(false, 1f);
    C(!SeaPatches.Candidate(settings), "with the fixes off (or stretch 1, or a Better Continents world) a plain world is no candidate");

    Section("pole fixes: TerrainComp and EnvMan on the game's IL");
    var terrain = PoleFixes.TerrainCompTarget();
    var original = PatchProcessor.GetOriginalInstructions(terrain!);
    var isDeep = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), [typeof(float), typeof(float)]);
    int before = original.Count(i => i.Calls(isDeep));
    var patched = PoleFixes.TerrainCompTranspiler(original).ToList();
    var helper = AccessTools.Method(typeof(PoleFixes), nameof(PoleFixes.IsDeepnorthAt));
    C(before == 1 && !patched.Any(i => i.Calls(isDeep)) && patched.Count(i => i.Calls(helper)) == 1 && patched.Count == original.Count, "TerrainComp.PaintCleared: its one IsDeepnorth call becomes PoleFixes.IsDeepnorthAt, nothing else moves");

    EnvManChecks(work);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void EnvManChecks(string work)
  {
    // Expand World Size 1.45's transpiler (Stretch.cs:42-61 in its source, libs-Tools/1.0/thirdparty/expand-world-size-2026-10-26) is built against the CodeMatcher names of an older
    // Harmony (MatchForward, MatchBack) that the Lib.Harmony these tests run on no longer has, so its method cannot be called here. It is run as a line for line copy with the
    // new names (MatchStartForward, MatchStartBackwards), and the DLL's own IL is checked to have the same shape: two forward matches, four backward ones, eight insertions.
    if (!File.Exists(EwsDll))
    {
      C(false, "NOT ASSESSED -> FAIL: Expand World Size 1.45's DLL is not at " + EwsDll);
      return;
    }
    using (var module = Mono.Cecil.ModuleDefinition.ReadModule(EwsDll))
    {
      var shipped = module.GetType("ExpandWorldSize.Stretch").Methods.First(m => m.Name == "StretchIsAshlandsDeepNorthTranspiler");
      int Count(string name) => shipped.Body.Instructions.Count(i => i.Operand is Mono.Cecil.MethodReference r && r.Name == name);
      C(Count("MatchForward") == 2 && Count("MatchBack") == 4 && Count("InsertAndAdvance") == 8 && Count("Advance") == 4,
        $"the shipped Stretch.StretchIsAshlandsDeepNorthTranspiler: {Count("MatchForward")} forward matches, {Count("MatchBack")} backward ones, {Count("InsertAndAdvance")} insertions, {Count("Advance")} advances (the copy below has 2, 4, 8, 4)");
    }
    var isAshlands = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), [typeof(float), typeof(float)]);
    var isDeep = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), [typeof(float), typeof(float)]);
    var envAshlands = AccessTools.Method(typeof(PoleFixes), nameof(PoleFixes.EnvAshlands));
    var fieldX = AccessTools.Field(typeof(Vector3), "x");
    var fieldZ = AccessTools.Field(typeof(Vector3), "z");
    IEnumerable<CodeInstruction> EwsTranspile(IEnumerable<CodeInstruction> instructions) => new CodeMatcher(instructions)
      .MatchStartForward(new CodeMatch(OpCodes.Call, isAshlands))
      .MatchStartBackwards(new CodeMatch(OpCodes.Ldfld, fieldZ))
      .Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, 2f)).InsertAndAdvance(new CodeInstruction(OpCodes.Div))
      .MatchStartBackwards(new CodeMatch(OpCodes.Ldfld, fieldX))
      .Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, 2f)).InsertAndAdvance(new CodeInstruction(OpCodes.Div))
      .MatchStartForward(new CodeMatch(OpCodes.Call, isDeep))
      .MatchStartBackwards(new CodeMatch(OpCodes.Ldfld, fieldZ))
      .Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, 2f)).InsertAndAdvance(new CodeInstruction(OpCodes.Div))
      .MatchStartBackwards(new CodeMatch(OpCodes.Ldfld, fieldX))
      .Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, 2f)).InsertAndAdvance(new CodeInstruction(OpCodes.Div))
      .InstructionEnumeration();
    foreach (var name in new[] { "UpdateEnvironment", "GetBiome" })
    {
      Section("EnvMan." + name + ": Expand World Size's transpiler (1.45, Stretch world 2) and then ours");
      var method = AccessTools.Method(typeof(EnvMan), name);
      var stock = PatchProcessor.GetOriginalInstructions(method).ToList();
      var after = EwsTranspile(stock.Select(i => new CodeInstruction(i))).ToList();
      // How many divisions sit in the arguments of a call: back from it to the load of x that starts them (IsAshlands: x then z; IsDeepnorth: x then the camera's y).
      int Divisions(List<CodeInstruction> code, MethodInfo call, string second)
      {
        int at = code.FindIndex(i => i.Calls(call)), count = 0;
        bool seen = false;
        for (int j = at - 1; j >= 0; j--)
        {
          if (code[j].opcode == OpCodes.Div) count++;
          else if (code[j].LoadsField(AccessTools.Field(typeof(Vector3), second))) seen = true;
          else if (seen && code[j].LoadsField(AccessTools.Field(typeof(Vector3), "x"))) break;
        }
        return count;
      }
      int expected = Divisions(after, isAshlands, "z");
      C(expected == 4 && Divisions(stock, isAshlands, "z") == 0, $"Expand World Size's IsAshlands arguments carry {expected} divisions after its transpiler (2 for each of x and z: divided twice), the game's own IL has {Divisions(stock, isAshlands, "z")}");
      C(Divisions(after, isDeep, "y") == 0, $"...and IsDeepnorth's arguments (x, the camera's HEIGHT) carry {Divisions(after, isDeep, "y")}: the stock quirk stays, and it is not divided");
      var ours = PoleFixes.RewriteEnvAshlands(after, "EnvMan." + name, out int n);
      C(n == 1 && ours.Count(i => i.Calls(envAshlands)) == 1 && !ours.Any(i => i.Calls(isAshlands)), "our pass rewrites that one call to PoleFixes.EnvAshlands(x, z, 2)");
      int callAt = ours.FindIndex(i => i.Calls(envAshlands));
      C(callAt > 0 && ours[callAt - 1].opcode == OpCodes.Ldc_I4 && Convert.ToInt32(ours[callAt - 1].operand) == 2, "...with k = 2 pushed in front of the call");
      var untouched = PoleFixes.RewriteEnvAshlands(stock, "EnvMan." + name, out int none);
      C(none == 0 && untouched.Count == stock.Count && untouched.Any(i => i.Calls(isAshlands)), "without Expand World Size's transpiler (nothing divided) our pass changes nothing");
      var weather = BC.DeepNorthWeather.Rewrite(ours, "EnvMan." + name, out int w);
      C(w == 1 && weather.Any(i => i.Calls(AccessTools.Method(typeof(BC.DeepNorthWeather), nameof(BC.DeepNorthWeather.IsDeepnorth)))) && !weather.Any(i => i.Calls(isDeep)),
        "Better Continents' Deep North weather pass then finds the IsDeepnorth(x, camera height) call and rewrites it to ask at z");
    }

    Section("EnvMan: the helpers' arithmetic");
    PoleFixes.Set(true, 2f);
    int differ = 0, count = 0;
    for (float x = -21000f; x <= 21000f; x += 211f)
      for (float z = -21000f; z <= 21000f; z += 199f)
      {
        count++;
        // EWS's transpiled call hands the game x / 4, z / 4 (twice by 2); the fix gives IsAshlands(x / 2, z / 2), the biome's ring.
        if (PoleFixes.EnvAshlands(x / 4f, z / 4f, 2) != WorldGenerator.IsAshlands(x / 2f, z / 2f)) differ++;
      }
    C(differ == 0, $"EnvAshlands(real / 4, 2 divisions) equals IsAshlands(real / 2) at {count - differ:N0} of {count:N0} points");
    C(PoleFixes.EnvAshlands(0f, -15900f / 4f, 2) == false && PoleFixes.EnvAshlands(0f, -16100f / 4f, 2) && !WorldGenerator.IsAshlands(0f, -16100f / 4f), "Ashlands weather begins at z = -16,000 m real after the fix (never, before: the game was asked z / 4 = -4,000)");
    C(BC.DeepNorthWeather.IsDeepnorth(11500f, 0f, 0f) == false && WorldGenerator.IsDeepnorth(11500f, 0f), "the stock (x, camera height) call is Deep North at x = 11,500 m on the ground; with the fixes on it asks z: not Deep North there");
    int bad = 0;
    for (float x = -21000f; x <= 21000f; x += 421f)
      for (float z = -21000f; z <= 21000f; z += 397f)
        if (BC.DeepNorthWeather.IsDeepnorth(x, 12f, z) != SeaPatches.GameDeep(x / 2f, z / 2f)) bad++;
    C(bad == 0, "with the fixes on, EnvMan's Deep North flag is the biome's ring at every sampled point (0 differ)");
    PoleFixes.Set(false, 1f);
    C(BC.DeepNorthWeather.IsDeepnorth(11500f, 0f, 0f) == WorldGenerator.IsDeepnorth(11500f, 0f) && PoleFixes.EnvAshlands(1f, 2f, 2) == WorldGenerator.IsAshlands(1f, 2f), "fixes off: both helpers answer as the game's functions do on the arguments they are given");
  }

  // The x load that starts an argument window: the instruction before it is not a division.
  static bool DivisionsStop(List<CodeInstruction> code, int j) => j == 0 || code[j - 1].opcode != OpCodes.Div;

  // ----------------------------------------------------------------------------------------------------------------
  // The review's findings (2, 3, 4, 5, 7, 10)
  // ----------------------------------------------------------------------------------------------------------------
  [MethodImpl(MethodImplOptions.NoInlining)]
  static WeakReference NoteHelloOf(out JoinVerdict withHello, out JoinVerdict without)
  {
    var rpc = (ZRpc)RuntimeHelpers.GetUninitializedObject(typeof(ZRpc));
    var silent = (ZRpc)RuntimeHelpers.GetUninitializedObject(typeof(ZRpc));
    JoinGate.NoteHello(rpc, UpgradeCoreBuild.Protocol);
    withHello = JoinGate.Verdict(rpc);
    without = JoinGate.Verdict(silent);
    return new WeakReference(rpc);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Review(string work)
  {
    Section("review: the join gate keeps nothing of a client that left");
    Runtime.Publish(UpgradeState.Native("wastes", "w", 1, 10000f, 0, ""));
    var weak = NoteHelloOf(out var withHello, out var without);
    C(withHello == JoinVerdict.Allow && without == JoinVerdict.NoCore, "with a state running: a ZRpc that said hello is let in, one that did not is refused as having no core");
    for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
    C(!weak.IsAlive, "the hello table holds its ZRpc weakly: once the connection's object is gone the entry is (a long-running server leaks nothing)");
    Runtime.Publish(null);

    Section("review: a state in the sidecar and one in the .fwl2 key are one state");
    var a = UpgradeState.Native("wastes", "w", 5, 10000f, 100, "n");
    var same = UpgradeState.Native("wastes", "w", 5, 10000f, 100, "n");
    var other = UpgradeState.Native("wastes", "w", 6, 10000f, 100, "n");
    C(BcUpgradeHost.Reconcile(null, null, "w") == null, "neither: none");
    C(BcUpgradeHost.Reconcile(a, null, "w") == a, "the sidecar's alone is used");
    C(BcUpgradeHost.Reconcile(null, a, "w") == a, "the key's alone is used (a new world the core's own store labelled Native before Better Continents' files were there: the world no longer goes Off)");
    C(BcUpgradeHost.Reconcile(a, same, "w") == a, "both and equal: used");
    var lines = LogHandler.During(() => { C(BcUpgradeHost.Reconcile(a, other, "w") == null, "both and different: neither is used, the world runs without an upgrade"); });
    C(lines.Any(l => l.Contains("[Error]") && l.Contains("disagree")), "...and the log says they disagree");

    Section("review: the pole fixes follow Expand World Size's values when they arrive late (a client)");
    var plain = BC.BetterContinentsSettings.Disabled();
    var savedSource = PoleFixes.StretchSource;
    var savedIn = PoleFixes.InWorld;
    try
    {
      PoleFixes.Set(false, 1f);
      PoleFixes.InWorld = true;
      PoleFixes.StretchSource = () => 1f;
      C(!PoleFixes.NeedsRepatch(plain), "stretch 1 in a world: nothing to do");
      PoleFixes.StretchSource = () => 2f;
      C(PoleFixes.NeedsRepatch(plain), "the server's stretch 2 arrives after DynamicPatch: the fixes need to be made");
      PoleFixes.Refresh(plain);
      C(PoleFixes.Active && PoleFixes.Stretch == 2f && !PoleFixes.NeedsRepatch(plain), "Refresh makes them on at 2, and nothing is left to do");
      PoleFixes.StretchSource = () => 3f;
      C(PoleFixes.NeedsRepatch(plain), "a later change of the stretch is noticed too");
      PoleFixes.StretchSource = () => 2f;
      PoleFixes.InWorld = false;
      C(PoleFixes.NeedsRepatch(plain), "leaving the world turns them off");

      Section("review: BC's sea field and the felt waves on a stretched world");
      PoleFixes.InWorld = true;
      PoleFixes.Refresh(plain);
      C(SeaPatches.Candidate(plain) && !SeaPatches.FeltCandidate(plain), "a plain stretched world: the sea field is wanted for the shader's circles, but it does not decide the felt waves (the fade asked at real / stretch does, everywhere)");
      PoleFixes.Set(false, 1f);
      C(!SeaPatches.Candidate(plain) && !SeaPatches.FeltCandidate(plain), "fixes off: neither");

      Section("0.11.2: the shader rings' scale on a world Better Continents lays out to its own size (Blood Fury: World Size 24000)");
      var savedEws = EWS.Installed;
      var savedEwsSize = BC.ExpandWorldSizeGeometry;
      try
      {
        EWS.Installed = false;
        BC.ExpandWorldSizeGeometry = null;
        PoleFixes.StretchSource = () => 1f;
        PoleFixes.InWorld = true;
        PoleFixes.Set(false, 1f);
        PoleFixes.SetLayoutScale(1f);
        BC.BetterContinentsSettings World(float size, int version = BC.BetterContinentsSettings.MaxVersion, bool gameTerrain = false) =>
          new() { EnabledForThisWorld = true, Version = version, WorldSize = size, EdgeSize = 500f, GameTerrain = gameTerrain };
        var fury = World(24000f);
        C(PoleFixes.LayoutScale(fury) == 2.4f, $"World Size 24000 on a world made since 0.10: the layout's scale is 2.4 ({PoleFixes.LayoutScale(fury)})");
        C(PoleFixes.LayoutScale(World(10000f)) == 1f, "World Size 10000: 1 (the game's own rings, no copies)");
        C(PoleFixes.LayoutScale(World(24000f, BC.BetterContinentsSettings.UnifiedVersion - 1)) == 1f, "a world made before 0.10 keeps the game's layout whatever its World Size: 1");
        C(PoleFixes.LayoutScale(World(24000f, gameTerrain: true)) == 1f, "a world that keeps the game's own terrain: 1");
        C(PoleFixes.LayoutScale(plain) == 1f, "a world that does not use Better Continents: 1");
        C(PoleFixes.LayoutScale(World(float.NaN)) == 1f && PoleFixes.LayoutScale(World(-600f)) == 1f, "a World Size that makes no world (not a number, negative): 1");
        C(PoleFixes.LayoutScale(World(16350f)) == 1.635f && PoleFixes.LayoutScale(World(5000f)) == 0.5f, "other sizes: 16350 -> 1.635, 5000 -> 0.5 (a smaller world's rings shrink too)");
        EWS.Installed = true;
        C(PoleFixes.LayoutScale(fury) == 1f, "Expand World Size installed: it lays out the world itself, so Better Continents' layout scale is 1");
        EWS.Installed = false;
        PoleFixes.InWorld = false;
        C(PoleFixes.LayoutScale(fury) == 1f, "in the menu: 1");
        PoleFixes.InWorld = true;

        C(!PoleFixes.NeedsRepatch(fury), "such a world asks for no patch of the pole fixes");
        bool changed = PoleFixes.Refresh(fury);
        C(!changed && !PoleFixes.Active && PoleFixes.Stretch == 1f && PoleFixes.ShaderScale == 2.4f && PoleFixes.ShaderScaleIsLayout,
          "Refresh: the pole fixes stay OFF (no patch changes), the shader scale is 2.4 and is the layout's");
        C(!PoleFixes.Wanted(fury) && !PoleFixes.SeaWanted, "none of the fixes' patches is wanted, and the sea is not the pole fixes' (it stays Better Continents' own)");
        C(BC.DeepNorthWeather.IsDeepnorth(0f, 0f, 9000f) == WorldGenerator.IsDeepnorth(0f, BC.DeepNorthWeather.UseZ ? 9000f : 0f) && PoleFixes.IsDeepnorthAt(0f, 9000f) == WorldGenerator.IsDeepnorth(0f, 9000f),
          "EnvMan's weather and the snow paint keep asking the world's own IsDeepnorth (not the stretched-world arithmetic)");
        C(SeaPatches.Candidate(fury) && SeaPatches.FeltCandidate(fury), "its sea stays a candidate that decides the felt waves too, as before 0.11.2");
        C(PoleShaderSwap.Exact(PoleFixes.ShaderScale) == 2.4 && PoleShaderSwap.Exact(2f) == 2.0 && PoleShaderSwap.Exact(1.635f) == 1.635,
          "the patcher is given the number that was meant: 2.4f -> 2.4, 2 -> 2, 1.635f -> 1.635");
        // The numbers the copies get at 2.4, and that each still fits the OpenGL literal's width.
        double e = PoleShaderSwap.Exact(PoleFixes.ShaderScale);
        C(PoleShaderPatcher.SameWidth("12000.0", 12000 * e) == "28800.0" && PoleShaderPatcher.SameWidth("11987.5", 11987.5 * e) == "28770.0" && PoleShaderPatcher.SameWidth("4000.0", 4000 * e) == "9600.0"
          && PoleShaderPatcher.SameWidth("-4000.0", -4000 * e) == "-9600.0" && PoleShaderPatcher.SameWidth("4000.5", 4000 * e + 0.5) == "9600.5" && PoleShaderPatcher.SameWidth("3999.5", 4000 * e - 0.5) == "9599.5"
          && PoleShaderPatcher.SameWidth("100.0", 100 * e) == "240.0",
          "at 2.4 the rings are 28800 / 28770 round a centre 9600 away, wobble 240, and every OpenGL literal keeps its width");
        bool threw = false;
        try { PoleShaderPatcher.SameWidth("12000.0", 12000 * (double)2.4f); } catch (PoleShaderPatchException) { threw = true; }
        C(threw, "the float 2.4 as it is (2.4000000953...) would NOT fit: 28800.00114 (why the scale is rounded first)");
        var said = PoleCommands.ShaderRings(PoleFixes.ShaderScale, PoleFixes.Active, PoleFixes.ShaderScaleIsLayout, false, "off");
        C(said.Contains("scale 2.4") && said.Contains("World Size / 10000") && said.Contains("28800") && said.Contains("z = 19200") && said.Contains("is OFF"), $"bc_poles says it: {said}");

        // 0.11.2: the looks by region. A world without maps keeps the ring; one whose Deep North or Ashlands are painted gets the looks by region.
        C(!PoleFixes.RegionsWanted(fury) && !PoleFixes.ShaderRegions, "a world laid out to its own size WITHOUT maps: no regions, the scaled ring is what the swap uses");
        C(!PoleFixes.RegionsWanted(plain), "a world that does not use Better Continents: no regions");
        C(PoleShaderRegions.LookOf(true, false) == PoleShaderRegions.Look.Deep && PoleShaderRegions.LookOf(false, true) == PoleShaderRegions.Look.Ash
          && PoleShaderRegions.LookOf(false, false) == PoleShaderRegions.Look.None && PoleShaderRegions.LookOf(true, true) == PoleShaderRegions.Look.Deep,
          "the look of a place: the Deep North's where the world says Deep North, the Ashlands' where it says Ashlands, neither elsewhere (the Deep North's wins where both are said)");
        C(PoleShaderRegions.LookAt(0f, 0f) == PoleShaderRegions.LookOf(WorldGenerator.IsDeepnorth(0f, 0f), WorldGenerator.IsAshlands(0f, 0f))
          && PoleShaderRegions.LookAt(0f, 9000f) == PoleShaderRegions.LookOf(WorldGenerator.IsDeepnorth(0f, 9000f), WorldGenerator.IsAshlands(0f, 9000f))
          && PoleShaderRegions.LookAt(0f, -9000f) == PoleShaderRegions.LookOf(WorldGenerator.IsDeepnorth(0f, -9000f), WorldGenerator.IsAshlands(0f, -9000f)),
          "the look is asked of the world's own WorldGenerator.IsDeepnorth and IsAshlands (which Better Continents points at the world's maps)");
        C(PoleShaderSwap.TargetName(null) == null && PoleShaderSwap.Variant("Custom/Piece", PoleShaderRegions.Look.Deep) == null && PoleShaderSwap.Variant("Custom/Piece", PoleShaderRegions.Look.None) == null
          && PoleShaderSwap.Plain("Custom/Piece") == null, "with no copies loaded nothing is a target and no look has a copy");
        // The border of a look wanders and is soft (the owner: "the blockiness needs to be more natural"): on a made-up world whose Deep North is everything east of x = 0.
        var savedLook = PoleShaderRegions.LookAt;
        try
        {
          PoleShaderRegions.LookAt = (x, z) => x > 0f ? PoleShaderRegions.Look.Deep : PoleShaderRegions.Look.None;
          PoleShaderRegions.ForgetCells();
          int farIn = 0, farOut = 0, n = 0, changesAlongLine = 0, speckle = 0;
          var shareAt = new SortedDictionary<int, int>();
          PoleShaderRegions.Look? before = null;
          for (int zi = 0; zi < 400; zi++)
          {
            float z = zi * 5f;
            n++;
            if (PoleShaderRegions.ObjectLook(120f, z) == PoleShaderRegions.Look.Deep) farIn++;
            if (PoleShaderRegions.ObjectLook(-120f, z) == PoleShaderRegions.Look.None) farOut++;
            foreach (int xi in new[] { -75, -40, -30, -20, -10, 0, 10, 20, 30, 40, 75 })
              if (PoleShaderRegions.ObjectLook(xi, z) == PoleShaderRegions.Look.Deep)
                shareAt[xi] = (shareAt.TryGetValue(xi, out int c) ? c : 0) + 1;
            var onLine = PoleShaderRegions.ObjectLook(0f, z);
            if (before != null && before != onLine) changesAlongLine++;
            before = onLine;
            // no speckle: two objects 1 m apart nearly always agree
            if (PoleShaderRegions.ObjectLook(3f, z) != PoleShaderRegions.ObjectLook(4f, z)) speckle++;
          }
          int At(int x) => shareAt.TryGetValue(x, out int c) ? c : 0;
          C(farIn == n && farOut == n, $"120 m inside a region every object has its look, 120 m outside none has ({farIn} and {farOut} of {n})");
          C(At(-75) == 0 && At(75) == n, $"75 m from the painted line the look is decided: none at -75 m, all at +75 m ({At(-75)} and {At(75)} of {n})");
          C(At(-30) <= At(-20) && At(-20) <= At(-10) && At(-10) <= At(0) && At(0) <= At(10) && At(10) <= At(20) && At(20) <= At(30) && At(-20) < At(20) && At(-20) > 0 && At(20) < n,
            $"across the line the share of objects with the look rises gently, and the edge reaches 20 m to either side in places: {string.Join(", ", new[] { -75, -40, -30, -20, -10, 0, 10, 20, 30, 40, 75 }.Select(x => x + " m: " + At(x)))} of {n}");
          C(At(0) > n * 3 / 10 && At(0) < n * 7 / 10, $"on the painted line itself the look is on in places and off in others ({At(0)} of {n}): the edge wanders either way");
          C(changesAlongLine >= 6 && changesAlongLine <= 120, $"along 2 km of a dead straight painted line the look's edge crosses it {changesAlongLine} times: tongues and bays, not a ruler and not noise per object");
          C(speckle < n / 10, $"neighbours agree: two objects 1 m apart differ at {speckle} of {n} places");
          bool stable = true;
          for (int i = 0; i < 200 && stable; i++) stable = PoleShaderRegions.ObjectLook(i * 0.37f - 30f, i * 7.1f) == PoleShaderRegions.ObjectLook(i * 0.37f - 30f, i * 7.1f);
          PoleShaderRegions.ForgetCells();
          var again = PoleShaderRegions.ObjectLook(7f, 123f);
          PoleShaderRegions.ForgetCells();
          C(stable && again == PoleShaderRegions.ObjectLook(7f, 123f), "the look of a place is a function of the place alone: asked again, or after the cells are forgotten, it is the same");
        }
        finally
        {
          PoleShaderRegions.LookAt = savedLook;
          PoleShaderRegions.ForgetCells();
        }

        var regionLine = PoleCommands.ShaderRegions(false, "off");
        C(regionLine.Contains("come from its maps") && regionLine.Contains("is OFF") && PoleCommands.ShaderRegions(true, "by region: 3").Contains("object by object")
          && PoleCommands.ShaderLook(PoleShaderRegions.Look.Deep).Contains("Deep North") && PoleCommands.ShaderLook(PoleShaderRegions.Look.Ash).Contains("Ashlands") && PoleCommands.ShaderLook(PoleShaderRegions.Look.None).Contains("neither"),
          $"bc_poles says it: {regionLine}");
        var painted = World(24000f);
        typeof(BC.BetterContinentsSettings).GetField("HeatMap", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(painted, RuntimeHelpers.GetUninitializedObject(typeof(ImageMapFloat)));
        C(painted.HasHeatMap && PoleFixes.RegionsWanted(painted), "a world with a heat map (scale above 0): its Ashlands are painted, so the looks are wanted by region");
        painted.HeatMapScale = 0f;
        C(!PoleFixes.RegionsWanted(painted), "the heat map's scale at 0: it decides nothing, so no regions");
        painted.HeatMapScale = 10f;
        PoleFixes.InWorld = false;
        C(!PoleFixes.RegionsWanted(painted), "in the menu: none");
        PoleFixes.InWorld = true;
        PoleFixes.Refresh(painted);
        C(PoleFixes.ShaderRegions && !PoleFixes.Active && PoleFixes.ShaderScale == 2.4f, "Refresh on that world: regions on, the pole fixes still off (the layout's scale is still known, and not used by the swap)");
        PoleFixes.Refresh(fury);
        C(!PoleFixes.ShaderRegions, "back on a world without maps: off");
        bool wasRegions = PoleFixes.SetRegions(true);
        C(wasRegions && PoleFixes.ShaderRegions, "regions on for a world (SetRegions): the swap is asked for the looks by region");
        PoleFixes.Refresh(fury);
        C(!PoleFixes.ShaderRegions, "Refresh on a world without maps turns them off again");

        PoleFixes.StretchSource = () => 2f;
        PoleFixes.Refresh(plain);
        C(PoleFixes.Active && PoleFixes.ShaderScale == 2f && !PoleFixes.ShaderScaleIsLayout, "a plain stretched world, as before: the shader scale is the stretch, and it is not the layout's");
        PoleFixes.SetRegions(true);
        C(!PoleFixes.ShaderRegions, "a plain stretched world never has regions, whatever was set: its poles are the stretched rings");
        PoleFixes.SetRegions(false);
        PoleFixes.StretchSource = () => 1f;
        PoleFixes.Refresh(fury);
        PoleFixes.InWorld = false;
        PoleFixes.Refresh(fury);
        C(PoleFixes.ShaderScale == 1f && !PoleFixes.ShaderScaleIsLayout, "leaving the world: back to 1");
      }
      finally
      {
        EWS.Installed = savedEws;
        BC.ExpandWorldSizeGeometry = savedEwsSize;
        PoleFixes.SetLayoutScale(1f);
        PoleFixes.SetRegions(false);
      }
    }
    finally
    {
      PoleFixes.StretchSource = savedSource;
      PoleFixes.InWorld = savedIn;
      PoleFixes.Set(false, 1f);
    }

    Section("review: the sidecar is never without its main file, and a finished .new is not lost");
    var folder = Path.Combine(work, "WorldWrite");
    Directory.CreateDirectory(folder);
    new UpgradeSidecar { Note = "one" }.Write(folder);
    new UpgradeSidecar { Note = "two" }.Write(folder);
    var path = UpgradeSidecar.PathIn(folder);
    C(File.Exists(path) && File.Exists(path + ".old") && !File.Exists(path + ".new") && UpgradeSidecar.Read(folder, _ => { })!.Note == "two" && UpgradeSidecar.FromBytes(File.ReadAllBytes(path + ".old")).Note == "one",
      "two writes: the file holds the second, the first is .old, no .new is left");
    File.Move(path, path + ".new");
    var recovered = UpgradeSidecar.Read(folder, _ => { });
    C(recovered?.Note == "two", "the main file is missing but a finished .new is there (a write cut between its steps): it is read");
    File.WriteAllBytes(path + ".new", [1, 2, 3]);
    C(UpgradeSidecar.Read(folder, _ => { }) == null, "a .new that is not a sidecar is not read");

    Section("review: the overlay is asked in real metres on a stretched world");
    Runtime.SetScale(2f);
    var east = BiomeOverlay.FromMask("Plains", 21000f, 42, (c, r) => c >= 21);
    BiomeOverlayStore.Set(east, null, null);
    BiomeOverlayStore.Gate = (x, z) => true;
    var inside = Heightmap.Biome.Meadows;
    BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(2500f, 0f, ref inside);   // real 5000 m: inside the east half
    var outside = Heightmap.Biome.Meadows;
    BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(-2500f, 0f, ref outside); // real -5000 m
    var between = Heightmap.Biome.Meadows;
    BC.WorldGeneratorPatch.GetBiomeOverlayPostfix(100f, 0f, ref between);    // real 200 m: still the east half (x >= 0)
    C(inside == Heightmap.Biome.Plains && outside == Heightmap.Biome.Meadows && between == Heightmap.Biome.Plains, "the postfix multiplies Expand World Size's division back in before it asks the overlay and the gate (scale 2: 2500 -> 5000 m)");
    Runtime.SetScale(1f);
    BiomeOverlayStore.Set(null, null, null);
    BiomeOverlayStore.Gate = null;
  }
}
