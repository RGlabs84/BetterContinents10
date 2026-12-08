// Added by Wubarrk on 2026-10-26 for the editor pack (0.10.7), and on 2026-12-07 for the studio's 9L localization (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace BetterContinents;

// The editor pack in the export window: a block in the Export tab (the pack's switch, its containers, amount, size and masks) and
// a section in the Import tab ("Editor return": the export's editor/return/ folder, how the picture came back, Start). The state of
// the Import tab's section is read from disk at the start of a frame and held, so every pass of a frame draws the same controls.
public static partial class ExportHud
{
  private static string editorAmountText = "auto";

  // The Import tab's "Editor return" state, for the selected export.
  private static string editorReturnKey = "";
  private static string editorReturnFound = "", editorReturnProblem = "";
  private static bool editorReturnReady;
  private static int editorOrientIndex = -1;   // -1: find it out; else EditorOrientation.Names
  private static bool editorUnitMetres, editorAmountAuto, editorSeaAuto, editorPresetAfter;

  private static readonly string[] EditorOrientChoices = ["auto", .. EditorOrientation.Names];

  // Capture(): the amount field of the Export tab. Null when all is well, else why the export cannot start.
  private static string? EditorCapture(WorldExport.Options o)
  {
    if (!o.Editor)
      return null;
    var text = editorAmountText.Trim().ToLowerInvariant();
    if (text.Length == 0 || text == "auto")
    {
      o.EditorAmount = 0f;
      return null;
    }
    if (!TryNumber(text, out var amount))
      return BcText.L("bc_editor_nan_amount");
    o.EditorAmount = amount;
    return null;
  }

  // NewOptions(): the window's own fields go back with the options.
  private static void ResetEditorFields(WorldExport.Options o)
  {
    editorAmountText = o.EditorAmount > 0f ? Inv(o.EditorAmount) : "auto";
  }

  private static void DrawEditorPack(Styles s, WorldExport.Options o)
  {
    GUILayout.Space(4f);
    GUILayout.Label(BcText.L("bc_editor_header"), s.Header);
    o.Editor = MapToggle(o.Editor, BcText.L("bc_editor_pack"), BcText.L("bc_editor_pack_what"), BcText.L("bc_editor_pack_tip"), s);
    if (!o.Editor)
      return;
    GUILayout.BeginHorizontal();
    GUILayout.Label(BcText.L("bc_editor_float_files"), s.Text, GUILayout.Width(LabelWidth));
    bool tiff = GUILayout.Toggle((o.EditorFormats & WorldExport.EditorFormat.Tiff) != 0, BcText.L("bc_editor_tiff"));
    bool raw = GUILayout.Toggle((o.EditorFormats & WorldExport.EditorFormat.Raw32) != 0, BcText.L("bc_editor_r32"));
    var formats = (tiff ? WorldExport.EditorFormat.Tiff : 0) | (raw ? WorldExport.EditorFormat.Raw32 : 0);
    // At least one: the last one on cannot be switched off.
    if (formats != WorldExport.EditorFormat.None)
      o.EditorFormats = formats;
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    editorAmountText = Field(BcText.L("bc_editor_amount"), editorAmountText, s);
    GUILayout.Label(BcText.L("bc_editor_amount_note"), s.Dim);
    GUILayout.BeginHorizontal();
    GUILayout.Label(BcText.L("bc_editor_size", o.EffectiveEditorSize), s.Text, GUILayout.Width(LabelWidth));
    if (Radio(o.EditorSize == 0, BcText.L("bc_editor_size_same")))
      o.EditorSize = 0;
    foreach (var size in Sizes)
    {
      if (size > WorldExport.SizeLimit)
        continue;
      if (Radio(o.EditorSize == size, size.ToString(CultureInfo.InvariantCulture)))
        o.EditorSize = size;
    }
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    o.EditorMetres = GUILayout.Toggle(o.EditorMetres, BcText.L("bc_editor_metres"));
    GUILayout.Label(BcText.L("bc_editor_masks"), s.Text);
    o.EditorMasks = MaskToggle(o.EditorMasks, WorldExport.EditorMask.Water, BcText.L("bc_editor_mask_water"), BcText.L("bc_editor_mask_water_tip"), s);
    o.EditorMasks = MaskToggle(o.EditorMasks, WorldExport.EditorMask.Inland, BcText.L("bc_editor_mask_inland"), BcText.L("bc_editor_mask_inland_tip"), s);
    o.EditorMasks = MaskToggle(o.EditorMasks, WorldExport.EditorMask.Slope, BcText.L("bc_editor_mask_slope"), BcText.L("bc_editor_mask_slope_tip"), s);
    o.EditorMasks = MaskToggle(o.EditorMasks, WorldExport.EditorMask.Forest, BcText.L("bc_editor_mask_forest"), BcText.L("bc_editor_mask_forest_tip"), s);
    o.EditorMasks = MaskToggle(o.EditorMasks, WorldExport.EditorMask.Biomes, BcText.L("bc_editor_mask_biomes"), BcText.L("bc_editor_mask_biomes_tip"), s);
    o.EditorMasks = MaskToggle(o.EditorMasks, WorldExport.EditorMask.Index, BcText.L("bc_editor_mask_index"), BcText.L("bc_editor_mask_index_tip"), s);
    o.EditorMasks = MaskToggle(o.EditorMasks, WorldExport.EditorMask.Soft, BcText.L("bc_editor_mask_soft"), BcText.L("bc_editor_mask_soft_tip"), s);
    o.EditorMasks = MaskToggle(o.EditorMasks, WorldExport.EditorMask.Protect, BcText.L("bc_editor_mask_protect"), BcText.L("bc_editor_mask_protect_tip"), s);
    GUILayout.Label(EditorEstimate(o), s.Dim);
    if (o.EffectiveEditorSize > 8192)
      GUILayout.Label(BcText.L("bc_editor_big_note"), s.Dim);
  }

  private static WorldExport.EditorMask MaskToggle(WorldExport.EditorMask masks, WorldExport.EditorMask which, string label, string tip, Styles s)
  {
    bool on = MapToggle((masks & which) != 0, label, "", tip, s);
    return on ? masks | which : masks & ~which;
  }

  // Disk the pack takes, before compression of the masks.
  private static string EditorEstimate(WorldExport.Options o)
  {
    double mpx = (double)o.EffectiveEditorSize * o.EffectiveEditorSize / 1e6;
    int floats = ((o.EditorFormats & WorldExport.EditorFormat.Tiff) != 0 ? 1 : 0) + ((o.EditorFormats & WorldExport.EditorFormat.Raw32) != 0 ? 1 : 0) + (o.EditorMetres ? 1 : 0);
    var m = o.EditorMasks;
    int eight = ((m & WorldExport.EditorMask.Water) != 0 ? 1 : 0) + ((m & WorldExport.EditorMask.Inland) != 0 ? 1 : 0) + ((m & WorldExport.EditorMask.Index) != 0 ? 1 : 0) + ((m & WorldExport.EditorMask.Protect) != 0 ? 1 : 0);
    int sixteen = ((m & WorldExport.EditorMask.Slope) != 0 ? 1 : 0) + ((m & WorldExport.EditorMask.Forest) != 0 ? 1 : 0);
    return BcText.L("bc_editor_estimate", floats, (4 * mpx).ToString("0"), eight, sixteen);
  }

  // ---- the Import tab: Editor return -----------------------------------------------------------------------------------------

  // At the start of a frame: what the selected export has in editor/return/, read again only when the selection or a rescan says so.
  private static void CaptureEditorReturn(ExportFolder? f)
  {
    if (Event.current.type != EventType.Layout)
      return;
    var key = (f?.Path ?? "") + "|" + importStamp + "|" + EditorIngest.IsRunning;
    if (key == editorReturnKey)
      return;
    editorReturnKey = key;
    editorReturnReady = false;
    editorReturnFound = editorReturnProblem = "";
    if (f == null)
      return;
    try
    {
      var editor = Path.Combine(f.Path, "editor");
      if (!Directory.Exists(editor))
      {
        editorReturnProblem = BcText.L("bc_editor_no_folder");
        return;
      }
      var ret = IngestOptionsFinder(f.Path, out var error);
      if (ret == null)
      {
        editorReturnProblem = error ?? BcText.L("bc_editor_nothing_found");
        return;
      }
      editorReturnFound = Path.GetFileName(ret);
      editorReturnReady = true;
    }
    catch (Exception e)
    {
      editorReturnProblem = e.Message;
    }
  }

  private static string? IngestOptionsFinder(string exportDir, out string? error) => EditorIngest.FindReturn(exportDir, new IngestOptions(), out error);

  private static void DrawEditorReturn(Styles s)
  {
    var f = importSelected >= 0 && importSelected < importList.Count ? importList[importSelected] : null;
    CaptureEditorReturn(f);
    GUILayout.Space(6f);
    GUILayout.Label(BcText.L("bc_editor_return_header"), s.Header);
    GUILayout.Label(BcText.L("bc_editor_return_intro"), s.Dim);
    if (editorReturnReady)
      GUILayout.Label(BcText.L("bc_editor_found", editorReturnFound), s.Text);
    else if (editorReturnProblem.Length > 0)
      GUILayout.Label(editorReturnProblem, s.Dim);
    GUILayout.BeginHorizontal();
    GUILayout.Label(BcText.L("bc_editor_orientation"), s.Text, GUILayout.Width(LabelWidth));
    for (int k = 0; k < EditorOrientChoices.Length; k++)
    {
      if (k == 5)
      {
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("", s.Text, GUILayout.Width(LabelWidth));
      }
      if (Radio(editorOrientIndex + 1 == k, k == 0 ? BcText.L("bc_editor_orient_auto") : EditorOrientChoices[k]))
        editorOrientIndex = k - 1;
    }
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();
    GUILayout.Label(BcText.L("bc_editor_values"), s.Text, GUILayout.Width(LabelWidth));
    if (Radio(!editorUnitMetres, BcText.L("bc_editor_unit_pack")))
      editorUnitMetres = false;
    if (Radio(editorUnitMetres, BcText.L("bc_editor_unit_metres")))
      editorUnitMetres = true;
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    editorAmountAuto = GUILayout.Toggle(editorAmountAuto, BcText.L("bc_editor_amount_auto"));
    editorSeaAuto = GUILayout.Toggle(editorSeaAuto, BcText.L("bc_editor_sea_auto"));
    editorPresetAfter = GUILayout.Toggle(editorPresetAfter, BcText.L("bc_editor_preset_after"));
    bool enabled = GUI.enabled;
    GUI.enabled = enabled && f != null && editorReturnReady && !EditorIngest.IsRunning;
    if (GUILayout.Button(BcText.L("bc_editor_bring_back")) && f != null)
    {
      var options = new IngestOptions
      {
        Orient = editorOrientIndex < 0 ? null : (EditorOrient)editorOrientIndex,
        Unit = editorUnitMetres ? EditorUnit.Metres : EditorUnit.V,
        UnitGiven = editorUnitMetres,
        AmountAuto = editorAmountAuto,
        SeaAuto = editorSeaAuto,
        Preset = editorPresetAfter,
      };
      EditorIngest.Start(f.Path, options, ConsolePrint);
    }
    GUI.enabled = enabled;
    if (EditorIngest.IsRunning)
    {
      GUILayout.Label(BcText.L("bc_import_running", BcText.Shown(EditorIngest.Phase), EditorIngest.Progress.ToString("0")), s.Text);
      Bar(EditorIngest.Progress, s);
      if (GUILayout.Button(BcText.L("bc_win_cancel"), GUILayout.ExpandWidth(false)))
        EditorIngest.Cancel();
    }
    else if (EditorIngest.LastResult != null)
      GUILayout.Label(EditorIngest.LastError != null ? BcText.L("bc_editor_last", EditorIngest.LastResult) : BcText.L("bc_editor_last_made", EditorIngest.LastResult), EditorIngest.LastError != null ? s.Error : s.Text);
    GUILayout.Label(BcText.L("bc_editor_console_note"), s.Dim);
  }
}
