// Added by Wubarrk on 2026-10-07 for baked placements (0.10.4), and on 2026-12-07 for the studio's 9L localization (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;
using static BetterContinents.BetterContinents;

namespace BetterContinents;

// The export window's third tab: baked placements. Every button makes a bc_bake line and runs it through BakeCommands.RunLine, as the
// console does, so the window and the console do the same thing and say the same lines; the tab shows what bc_bake said, newest at the
// bottom. A change of the world goes in two steps, as at the console: a dry run, then Confirm, which runs the dry run's own line with
// "confirm". An area is pinned at the dry run ("at <x> <z>", where the player stood), so Confirm acts on what the dry run counted
// wherever the player has walked since; Confirm waits while the options differ from the dry run's.
// On a client of a dedicated server every line but info, stats, hide and show goes to the server ("server ...", which acts for its
// admins only), and the server's answer comes back as the game's remote prints, which the tab takes for ten minutes after each question
// and after each line of the answer (RemotePrintPatch).
// A click asks for a line; the line runs at the start of the next frame's Layout pass (CaptureBake), because IMGUI must draw the same
// controls in every pass of a frame, and the tab draws the lines as they were at that Layout pass.
public static partial class ExportHud
{
  private static readonly int[] BakeRadii = [8, 16, 32, 64, 128, 256];
  private const int MaxBakeLines = 300;
  private const float PaneHeight = 190f, RemoteWait = 600f;

  private enum BakeAsk { None, Bake, UnbakeHere, UnbakeWorld, Undo, Load, Orphans }

  private static int bakeRadius = 32;
  private static bool bakeTown = true, bakeAny, bakeConvert, bakeAll;

  // The dry run that Confirm runs: what it was, its line (with its "at"), what Confirm says it does, and the options it was made with.
  private static BakeAsk dryAsk;
  private static string? dryLine;
  private static string dryLabel = "", dryOptions = "";

  // The line a click asked for, run at the next Layout pass, and the dry run it is (None: a line that changes nothing).
  private static string? queuedLine;
  private static BakeAsk queuedDry;
  private static string queuedLabel = "";

  // What bc_bake said, oldest first, from the command's own output (now, or later from its coroutine) and the server's answer.
  private static readonly List<string> bakeLines = [];
  private static List<string> bakeShown = [];
  private static int bakeVersion, bakeShownVersion = -1;
  private static Vector2 paneScroll;
  private static float remoteUntil;

  // The tab's view of the world, taken at each Layout pass.
  private static string bakeLayerText = "", bakeRunningText = "";
  private static bool bakeOnClient, bakeHidden, bakeConfirmable;

  // The options a dry run of this kind was made with; Confirm runs only while they are still the same.
  private static string BakeOptions(BakeAsk ask) => ask switch
  {
    BakeAsk.Bake => $"{bakeRadius} {bakeTown} {bakeAny} {bakeConvert}",
    BakeAsk.UnbakeHere => $"{bakeRadius} {bakeAll}",
    BakeAsk.UnbakeWorld => bakeAll.ToString(),
    BakeAsk.Load => bakeConvert.ToString(),
    _ => "",
  };

  // Layout only (Capture): the line a click asked for, then what the tab draws this frame.
  private static void CaptureBake()
  {
    if (queuedLine != null)
    {
      var line = queuedLine;
      var dry = queuedDry;
      queuedLine = null;
      queuedDry = BakeAsk.None;
      RunBake(line);
      if (dry != BakeAsk.None)
      {
        dryAsk = dry;
        dryLine = line;
        dryLabel = queuedLabel;
        dryOptions = BakeOptions(dry);
      }
    }
    lock (bakeLines)
    {
      if (bakeShownVersion != bakeVersion)
      {
        bakeShown = [.. bakeLines];
        bakeShownVersion = bakeVersion;
        // The newest line in view.
        paneScroll.y = float.MaxValue;
      }
    }
    var net = ZNet.instance;
    bakeOnClient = net != null && !net.IsServer();
    var layer = BakedLayerStore.Current;
    bakeLayerText = layer == null
      ? BetterContinents.Settings.LayerSentApart ? BcText.L("bc_bake_layer_coming") : BcText.L("bc_bake_layer_none")
      : BcText.L("bc_bake_layer", layer.Revision, layer.Placements.ToString("N0"), layer.Zones.Count.ToString("N0"));
    var running = BakeRunner.Running;
    // What is running is named as BakeRunner words it (English); it is part of the line bc_bake says too.
    bakeRunningText = running != null ? BcText.L("bc_bake_running", running) : "";
    bakeConfirmable = dryLine != null && dryOptions == BakeOptions(dryAsk) && (bakeOnClient || running == null);
  }

  // One bc_bake line, as the console runs it; on a client of a dedicated server a line that changes the world goes to the server.
  private static void RunBake(string line)
  {
    var command = BakeCommandLine.Parse(line);
    var net = ZNet.instance;
    bool remote = command.Error == null && !BakeCommandLine.ReadOnly(command.Verb) && net != null && !net.IsServer();
    string full = remote ? "server " + line : line;
    Say("> bc_bake " + full);
    if (remote)
      remoteUntil = Time.realtimeSinceStartup + RemoteWait;
    try
    {
      BakeCommands.RunLine(full, text =>
      {
        Say(text);
        Log(text);
      });
    }
    catch (Exception e)
    {
      Say($"bc_bake: {e.Message}");
      LogError($"Export HUD: bc_bake {full}: {e}");
    }
  }

  private static void Say(string? text)
  {
    if (text == null)
      return;
    lock (bakeLines)
    {
      foreach (var part in text.Split('\n'))
        bakeLines.Add(part.TrimEnd('\r'));
      if (bakeLines.Count > MaxBakeLines)
        bakeLines.RemoveRange(0, bakeLines.Count - MaxBakeLines);
      bakeVersion++;
    }
  }

  // A click: the line runs at the next Layout pass. A dry run remembers what its Confirm will do.
  private static void Ask(string line, BakeAsk dry = BakeAsk.None, string label = "")
  {
    queuedLine = line;
    queuedDry = dry;
    queuedLabel = label;
  }

  private static string Num(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

  // Where the player stands, for an area pinned at its dry run; null without a player.
  private static Vector3? PlayerAt => Player.m_localPlayer != null ? Player.m_localPlayer.transform.position : null;

  private static void DrawBake(Styles s)
  {
    GUILayout.Label(BcText.L("bc_bake_header"), s.Header);
    GUILayout.Label(BcText.L("bc_bake_intro"), s.Dim);
    GUILayout.Label(bakeLayerText, s.Text);
    if (bakeRunningText.Length > 0)
      GUILayout.Label(bakeRunningText, s.Text);
    if (bakeOnClient)
      GUILayout.Label(BcText.L("bc_bake_on_client"), s.Dim);

    var at = PlayerAt;
    bool enabled = GUI.enabled;

    // ---- around you
    GUILayout.Space(4f);
    GUILayout.Label(BcText.L("bc_bake_around_header"), s.Header);
    GUILayout.BeginHorizontal();
    GUILayout.Label(BcText.L("bc_bake_radius"), s.Text, GUILayout.Width(70f));
    foreach (var r in BakeRadii)
      if (Radio(bakeRadius == r, BcText.L("bc_bake_metres", r)))
        bakeRadius = r;
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    bakeTown = GUILayout.Toggle(bakeTown, new GUIContent(BcText.L("bc_bake_town"), BcText.L("bc_bake_town_tip")));
    bakeAny = GUILayout.Toggle(bakeAny, new GUIContent(BcText.L("bc_bake_any"), BcText.L("bc_bake_any_tip")));
    bakeConvert = GUILayout.Toggle(bakeConvert, new GUIContent(BcText.L("bc_bake_convert"), BcText.L("bc_bake_convert_tip")));
    GUILayout.BeginHorizontal();
    GUI.enabled = enabled && at != null;
    // The line a click asks for is the bc_bake command's own (English); the label is what Confirm will say it does.
    if (GUILayout.Button(BcText.L("bc_bake_dry_bake")) && at is { } p)
      Ask($"area {bakeRadius} at {Num(p.x)} {Num(p.z)}" + (bakeTown ? " town" : "") + (bakeAny ? " any" : "") + (bakeConvert ? " convert" : ""),
        BakeAsk.Bake, BcText.L("bc_bake_label_bake", bakeRadius, Num(p.x), Num(p.z)));
    if (GUILayout.Button(BcText.L("bc_bake_dry_unbake")) && at is { } q)
      Ask($"unbake {bakeRadius} at {Num(q.x)} {Num(q.z)}" + (bakeAll ? " all" : ""), BakeAsk.UnbakeHere,
        BcText.L("bc_bake_label_unbake", bakeRadius, Num(q.x), Num(q.z)));
    GUI.enabled = enabled;
    bakeAll = GUILayout.Toggle(bakeAll, new GUIContent(BcText.L("bc_bake_all"), BcText.L("bc_bake_all_tip")), GUILayout.ExpandWidth(false));
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();

    // ---- undo and the way out
    GUILayout.Space(4f);
    GUILayout.Label(BcText.L("bc_bake_undo_header"), s.Header);
    GUILayout.BeginHorizontal();
    if (GUILayout.Button(BcText.L("bc_bake_dry_undo")))
      Ask("undo", BakeAsk.Undo, BcText.L("bc_bake_label_undo"));
    if (GUILayout.Button(BcText.L("bc_bake_dry_world")))
      Ask("unbake world" + (bakeAll ? " all" : ""), BakeAsk.UnbakeWorld, bakeAll ? BcText.L("bc_bake_label_world_all") : BcText.L("bc_bake_label_world"));
    GUILayout.EndHorizontal();
    GUILayout.Label(BcText.L("bc_bake_world_note"), s.Dim);

    // ---- the confirm, while a dry run waits for it
    if (dryLine != null)
    {
      GUILayout.Space(4f);
      GUILayout.Label(bakeConfirmable ? BcText.L("bc_bake_confirm_ok") : BcText.L("bc_bake_confirm_stale"), bakeConfirmable ? s.Text : s.Error);
      GUILayout.BeginHorizontal();
      GUI.enabled = enabled && bakeConfirmable;
      if (GUILayout.Button(BcText.L("bc_bake_confirm", dryLabel)))
      {
        Ask(dryLine + " confirm");
        dryLine = null;
      }
      GUI.enabled = enabled;
      if (GUILayout.Button(BcText.L("bc_win_cancel"), GUILayout.ExpandWidth(false)))
        dryLine = null;
      GUILayout.EndHorizontal();
    }

    // ---- the town file
    GUILayout.Space(4f);
    GUILayout.Label(BcText.L("bc_bake_town_header"), s.Header);
    GUILayout.BeginHorizontal();
    if (GUILayout.Button(BcText.L("bc_bake_dry_load")))
      Ask("load" + (bakeConvert ? " convert" : ""), BakeAsk.Load, BcText.L("bc_bake_label_load"));
    if (GUILayout.Button(BcText.L("bc_bake_export")))
      Ask("export");
    GUILayout.EndHorizontal();
    GUILayout.Label(BcText.L("bc_bake_town_note"), s.Dim);

    // ---- look
    GUILayout.Space(4f);
    GUILayout.Label(BcText.L("bc_bake_look_header"), s.Header);
    GUILayout.BeginHorizontal();
    if (GUILayout.Button(BcText.L("bc_bake_info")))
      Ask("info");
    if (GUILayout.Button(BcText.L("bc_bake_changes")))
      Ask("list");
    if (GUILayout.Button(BcText.L("bc_bake_check")))
      Ask("check");
    if (GUILayout.Button(BcText.L("bc_bake_orphans")))
      Ask("orphans");
    if (GUILayout.Button(BcText.L("bc_bake_dry_orphans")))
      Ask("orphans destroy", BakeAsk.Orphans, BcText.L("bc_bake_label_orphans"));
    GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();
    if (GUILayout.Button(BcText.L("bc_bake_stats")))
      Ask("stats");
    if (GUILayout.Button(bakeHidden ? BcText.L("bc_bake_show") : BcText.L("bc_bake_hide")))
    {
      Ask(bakeHidden ? "show" : "hide");
      bakeHidden = !bakeHidden;
    }
    GUILayout.EndHorizontal();

    // ---- what bc_bake said (its lines are the command's own, English, as the console shows them)
    GUILayout.Space(4f);
    GUILayout.BeginHorizontal();
    GUILayout.Label(BcText.L("bc_bake_said_header"), s.Header);
    GUILayout.FlexibleSpace();
    if (GUILayout.Button(BcText.L("bc_bake_copy"), GUILayout.ExpandWidth(false)))
      GUIUtility.systemCopyBuffer = string.Join("\n", bakeShown);
    if (GUILayout.Button(BcText.L("bc_bake_clear"), GUILayout.ExpandWidth(false)))
    {
      lock (bakeLines)
      {
        bakeLines.Clear();
        bakeVersion++;
      }
    }
    GUILayout.EndHorizontal();
    paneScroll = GUILayout.BeginScrollView(paneScroll, GUILayout.Height(PaneHeight));
    if (bakeShown.Count == 0)
      GUILayout.Label(BcText.L("bc_bake_nothing"), s.Dim);
    foreach (var line in bakeShown)
      GUILayout.Label(line, line.StartsWith(">") ? s.Header : s.Text);
    GUILayout.EndScrollView();
    GUILayout.Label(BcText.L("bc_bake_console_note"), s.Dim);
  }

  // The server's answer to a line asked with "server": the game prints it on the console (ZNet.RPC_RemotePrint); the tab shows it too,
  // while it waits for one.
  [HarmonyPatch(typeof(ZNet), "RPC_RemotePrint")]
  private static class RemotePrintPatch
  {
    private static void Postfix(string text)
    {
      if (Time.realtimeSinceStartup >= remoteUntil)
        return;
      Say(text);
      remoteUntil = Time.realtimeSinceStartup + RemoteWait;
    }
  }
}
