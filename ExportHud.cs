// Added by Wubarrk on 2026-09-24 for world export and import (0.9.0), and modified on 2026-10-06 for 16k worlds (0.10.3), and on 2026-10-07 for baked placements (0.10.4), and on 2026-10-26 for the BetterWorlds-complete export and the editor pack (0.10.7), and on 2026-12-07 for the studio's Menus schema v2.1 and 9L localization (0.12.0).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using static BetterContinents.BetterContinents;

namespace BetterContinents;

// The world export HUD, modelled on Wubarrk's Eye (EyeUIManager): a small status box that the Hud Hotkey (F9) shows
// and hides, and a window that the Window Hotkey (F7) opens and closes. The window has three tabs: Export (the map
// options, an estimate, Start and Cancel, and what the last export came to), Import (the export folders, newest
// first, each made into a New World preset or loaded through the config) and Baking (bc_bake's buttons: ExportHud.Bake.cs).
// The status box steps aside while the window is open, as the Eye's does.
//
// The window follows the studio's Menus schema v2.1 (BcWindows.cs has the rules and the input gate): it is dragged by any empty part, remembers where it was put, stays on
// the screen, has a Close button and a footer, closes on Esc, shows its hints as tooltips at the pointer, and closes when one of the game's own menus comes up.
//
// It draws through Better Continents' UI registry. UI.Init's scene-change handler calls Register(), which re-adds the
// callback and drops the styles, because that handler has just destroyed the textures they used. The HUD shows only in
// a loaded world, on a machine with a graphics device, while the export HUD is on (LiveConfig.HudEnabled: [09
// BetterContinents.Export] Hud, where a server's value wins on its clients). The game's menu, its own "hide the HUD"
// (Ctrl+F3) and its cutscenes hide it too. In the main menu, bc_import does what the Import tab does.
//
// The hotkeys are read from Event.current, as Better Continents' own Alt+F8 is, on key up only: one event per key press,
// never the Layout or Repaint passes. They are ignored while the player types in the chat, the console, a sign, a map
// pin, the build search or the window's own fields, and they act after the drawing, so an event never changes what it
// is drawing halfway through.
public static partial class ExportHud
{
  private const string CallbackKey = "ExportHud";
  private static readonly int[] Sizes = [1024, 2048, 4096, 8192, 16384];

  // Below Wubarrk's Eye's own status box (20, 20, 320 x 110), so both fit on screen at once.
  private const float BoxX = 20f, BoxY = 140f, BoxWidth = 340f, Pad = 8f;
  private const float WindowWidth = 560f, LabelWidth = 150f, ToggleWidth = 132f;
  // Where the window opens until the player has put it somewhere: to the right of the status box.
  private const float DefaultX = 380f, DefaultY = 60f;

  // DebugUtils' settings window (Alt+F8) is GUILayout.Window id hash(ModInfo.Name + "SettingsWindow"); ours differs.
  private static readonly int WindowId = PickWindowId();
  private static readonly GUI.WindowFunction WindowFunction = Window;

  private static bool statusVisible = true;
  private static bool windowVisible;
  private static int windowDrawnFrame = -10;
  private static Rect windowRect = new(DefaultX, DefaultY, WindowWidth, 0f);
  // Rule 3: where the player left the window ([BetterContinents.Windows] Export Window X / Y; -1 = the default spot).
  private static readonly BcWindows.Spot spot = new(() => ConfigExportWindowX, () => ConfigExportWindowY);

  // The window's working options: the configured defaults until the player changes them.
  private static WorldExport.Options? options;
  private static string amountText = "", seaLevelText = "", heatScaleText = "";
  private static string? exportRoot;

  private enum Mode { Options, Running, Blocked }
  private enum Tab { Export, Import, Bake }

  // What the window shows, fixed at the start of every GUI event by Capture. IMGUI needs the same controls in an event
  // as in the Layout pass before it, so a click that starts an export, or a toggle that brings up a note, changes the
  // window from the next event on.
  private static Mode mode;
  private static Tab tab = Tab.Export;
  private static Tab? requestedTab;
  private static (Mode, Tab)? shownView;
  private static bool canStart, showLast, showError, importRunning, importFailed;
  private static string? importResult;
  private static string blockedReason = "", startProblem = "", fieldInfo = "", notes = "", estimate = "";
  private static List<string> lastSummary = [];

  // The Import tab's list of export folders, read when the tab opens, on Refresh, and after an export or an import.
  private static List<ExportFolder> importList = [];
  private static int importSelected;
  private static bool importRescan = true;
  private static string importStamp = "";

  // The window's body scrolls when it is taller than the screen allows; its height is the one measured last frame.
  private static Vector2 scroll;
  private static float bodyHeight, measuredBody;
  // The rows outside the scroll view (title bar, world line, tabs, Close row, footer), measured from the last frame: what is left of the screen is the body's.
  private static float chromeHeight = 150f, viewHeight;

  private static readonly List<(string Text, GUIStyle Style)> lines = [];

  /// <summary>The window is on screen now: the input patches below free the cursor and hold the player's look and
  /// attacks. False from the first frame the window is not drawn (closed, the menu up, the HUD hidden or off, a new
  /// scene).</summary>
  internal static bool WindowShown => windowVisible && Time.frameCount - windowDrawnFrame <= 1;

  /// <summary>Closes the window (Esc, or another Better Continents window opening).</summary>
  internal static void Close() => SetWindow(false);

  /// <summary>UI.Init's scene-change handler: (re-)adds the HUD. The window starts closed in every scene.</summary>
  public static void Register()
  {
    Styles.Reset();
    windowVisible = false;
    exportRoot = null;
    importRescan = true;
    UI.Add(CallbackKey, OnGUI);
  }

  /// <summary>A default in [09 BetterContinents.Export] changed (LiveConfig): the window takes the new value at once.</summary>
  internal static void DefaultChanged(ConfigEntryBase entry)
  {
    // Before the window's first use there is nothing to update: it reads the defaults then.
    if (options == null)
      return;
    var defaults = WorldExport.Options.Default();
    if (entry == ConfigExportSize)
      options.Size = defaults.Size;
    else if (entry == ConfigExportHeightmapAmount)
      amountText = Inv(options.HeightmapAmount = defaults.HeightmapAmount);
    else if (entry == ConfigExportSeaLevel)
      seaLevelText = Inv(options.SeaLevel = defaults.SeaLevel);
  }

  private static void OnGUI()
  {
    try
    {
      DrawHud();
    }
    catch (ExitGUIException)
    {
      throw;
    }
    catch (System.Exception e)
    {
      // UI.OnGUI runs every Better Continents callback in one loop: an exception here must not take the others down.
      if (!loggedError)
      {
        loggedError = true;
        LogError($"Export HUD: {e}");
      }
    }
  }

  private static bool loggedError;

  private static void DrawHud()
  {
    if (!InWorld() || !LiveConfig.HudEnabled)
    {
      // Closed quietly: the keyboard may belong to another mod's window by now.
      windowVisible = false;
      return;
    }
    // The game's menu, its "hide the HUD" (Ctrl+F3) and its cutscenes hide the status box, and close the window (rules 9 and 12: a window never sits under one of
    // the game's own menus, and never keeps the cursor when the player is dead or the HUD is gone).
    var hud = Hud.instance;
    bool hidden = Menu.IsVisible() || (hud != null && !hud.IsVisible());
    if (windowVisible && (hidden || BcWindows.VanillaMenuOpen() || PlayerGone()))
      SetWindow(false);
    if (!hidden)
    {
      if (windowVisible)
        DrawWindow();
      else if (statusVisible && Event.current.type == EventType.Repaint)
        DrawStatusBox();
    }
    HandleHotkeys();
  }

  private static bool PlayerGone()
  {
    var player = Player.m_localPlayer;
    return player == null || player.IsDead();
  }

  // In a world this machine has joined or runs, with a screen: not the main menu, not while connecting, not headless.
  private static bool InWorld()
  {
    if (Headless)
      return false;
    var net = ZNet.instance;
    if (net == null || net.IsDedicated() || ZNet.GetConnectionStatus() != ZNet.ConnectionStatus.Connected)
      return false;
    var world = ZNet.World;
    return world != null && !world.m_menu;
  }

  private static bool? headless;
  private static bool Headless => headless ??= SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

  private static void HandleHotkeys()
  {
    var e = Event.current;
    if (e == null || e.type != EventType.KeyUp || e.keyCode == KeyCode.None)
      return;
    // A plain key press only: Alt+F8 and friends belong to others.
    if ((e.modifiers & (EventModifiers.Shift | EventModifiers.Control | EventModifiers.Alt | EventModifiers.Command)) != 0)
      return;
    if (PlayerIsTyping())
      return;
    if (e.keyCode == Key(ConfigExportWindowKey))
    {
      SetWindow(!windowVisible);
      e.Use();
    }
    else if (e.keyCode == Key(ConfigExportHudKey))
    {
      statusVisible = !statusVisible;
      e.Use();
    }
  }

  private static KeyCode Key(ConfigEntry<KeyCode>? entry) => entry?.Value ?? KeyCode.None;

  // The game's own list (PlayerController.TakeInput), plus the window's text fields.
  private static bool PlayerIsTyping()
  {
    if (Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible() || Minimap.InTextInput())
      return true;
    if (Chat.instance != null && Chat.instance.HasFocus())
      return true;
    var hud = Hud.instance;
    if (hud != null && hud.m_buildUi != null && hud.m_buildUi.SearchFieldFocused)
      return true;
    return windowVisible && GUIUtility.keyboardControl != 0;
  }

  // The player opens or closes the window (hotkey or Close).
  private static void SetWindow(bool open)
  {
    if (open == windowVisible)
      return;
    // Rule 9: not under one of the game's own menus. Rule 12: not for a dead player.
    if (open && (BcWindows.VanillaMenuOpen() || PlayerGone()))
      return;
    if (open)
    {
      // Rule 10: one Better Continents window at a time.
      UI.CloseDebugMenu();
      windowRect.height = 0f;
      spot.Place(ref windowRect, DefaultX, DefaultY);
    }
    else
      spot.Save(windowRect);
    windowVisible = open;
    shownView = null;
    exportRoot = null;
    importRescan = true;
    // A text field keeps the keyboard after its window has gone; let go of it, or the next window would open typing.
    if (!open)
      GUIUtility.keyboardControl = 0;
  }

  // ---- status box ----------------------------------------------------------------------------------------------------

  private static void DrawStatusBox()
  {
    var s = Styles.Get();
    lines.Clear();
    lines.Add((BcText.L("bc_status_title", ModInfo.Name, ModInfo.Version), s.Header));
    lines.Add((WorldLine(), s.Text));
    lines.Add((StatusLine(), s.Text));
    if (WorldImport.IsRunning)
      lines.Add((BcText.L("bc_status_importing", BcText.Shown(WorldImport.Phase), WorldImport.Progress.ToString("0")), s.Text));
    // What the running change is called (BakeRunner.Running) and the export's own error text are English as the code made them; the same is true of the last export's summary.
    if (BakeRunner.Running is { } baking)
      lines.Add((BcText.L("bc_status_baking", baking), s.Text));
    if (WorldExport.LastExportDir != null)
      lines.Add((BcText.L("bc_status_last", WorldExport.LastExportDir), s.Dim));
    if (WorldExport.LastError != null)
      lines.Add((BcText.L("bc_status_error", BcText.Shown(WorldExport.LastError)), s.Error));
    if (!WorldExport.IsRunning && !WorldExport.CanExport(out var reason))
      lines.Add((BcText.L("bc_status_cannot_export", BcText.Shown(reason)), s.Dim));
    var player = Player.m_localPlayer;
    if (player != null)
    {
      int size = CurrentOptions.Size;
      var pixel = WorldExport.PixelOf(player.transform.position, size);
      lines.Add((BcText.L("bc_status_you", pixel.x, pixel.y, size), s.Text));
    }
    var keys = HotkeyHint();
    if (keys.Length > 0)
      lines.Add((keys, s.Dim));

    float inner = BoxWidth - 2f * Pad;
    float height = 2f * Pad;
    foreach (var (text, style) in lines)
      height += style.CalcHeight(new GUIContent(text), inner);
    GUI.Box(new Rect(BoxX, BoxY, BoxWidth, height), GUIContent.none, s.Box);
    float y = BoxY + Pad;
    foreach (var (text, style) in lines)
    {
      var content = new GUIContent(text);
      float h = style.CalcHeight(content, inner);
      GUI.Label(new Rect(BoxX + Pad, y, inner, h), content, style);
      y += h;
    }
  }

  private static string WorldLine()
  {
    var world = ZNet.World;
    return world == null ? BcText.L("bc_status_world_none") : BcText.L("bc_status_world", world.m_name, world.m_seedName);
  }

  // The phase is compared as the English the export sets ("Cancelled", "Failed"); it is translated only to be shown.
  private static string StatusLine()
  {
    if (WorldExport.IsRunning)
      return BcText.L("bc_status_exporting", BcText.Shown(WorldExport.Phase), WorldExport.Progress.ToString("0"), WorldExport.Overall.ToString("0"));
    return WorldExport.Phase switch
    {
      "Cancelled" => BcText.L("bc_status_idle_cancelled"),
      "Failed" => BcText.L("bc_status_idle_failed"),
      _ => BcText.L("bc_status_idle"),
    };
  }

  private static string HotkeyHint()
  {
    var window = Key(ConfigExportWindowKey);
    var hud = Key(ConfigExportHudKey);
    var parts = new List<string>();
    if (window != KeyCode.None)
      parts.Add(BcText.L("bc_status_hint_window", window));
    if (hud != KeyCode.None)
      parts.Add(BcText.L("bc_status_hint_hud", hud));
    return string.Join(BcText.L("bc_status_hint_sep"), parts);
  }

  // ---- window --------------------------------------------------------------------------------------------------------

  private static void DrawWindow()
  {
    var s = Styles.Get();
    Capture();
    // Let the window fit its new content when it changes view (tab, options, progress, refused).
    if (shownView != (mode, tab))
    {
      windowRect.height = 0f;
      shownView = (mode, tab);
    }
    // A GUILayout window only grows: after a change of resolution it is laid out again, so it is never taller than the screen (rule 5).
    if (windowRect.height > Screen.height)
      windowRect.height = 0f;
    var before = windowRect;
    windowRect = GUILayout.Window(WindowId, windowRect, WindowFunction, BcText.L("bc_win_title", ModInfo.Name, ModInfo.Version), s.Window, GUILayout.Width(WindowWidth));
    // Rules 3 and 4: a drag is noted and written once the mouse button is up, and the whole window stays on the screen.
    spot.After(before, ref windowRect);
    windowDrawnFrame = Time.frameCount;
  }

  private static void Capture()
  {
    var o = CurrentOptions;
    var blocked = LiveConfig.ExportBlockedReason();
    mode = WorldExport.IsRunning ? Mode.Running : blocked != null ? Mode.Blocked : Mode.Options;
    blockedReason = blocked ?? "";
    showLast = WorldExport.LastExportDir != null;
    showError = WorldExport.LastError != null;
    lastSummary = [.. WorldExport.LastSummary];
    importRunning = WorldImport.IsRunning;
    importResult = WorldImport.LastResult;
    importFailed = WorldImport.LastError != null;
    if (Event.current.type == EventType.Layout)
    {
      // Frame-wide values change only here, before a frame's first pass, so every pass of a frame draws the same: a tab
      // clicked in the last event, the body's measured height, the hover hint, the list of exports.
      if (requestedTab != null)
      {
        tab = requestedTab.Value;
        requestedTab = null;
        importRescan |= tab == Tab.Import;
        scroll = Vector2.zero;
      }
      bodyHeight = measuredBody;
      if (viewHeight > 0f && windowRect.height > viewHeight)
        chromeHeight = windowRect.height - viewHeight;
      if (tab == Tab.Import)
        RescanImportsIfNeeded();
      if (tab == Tab.Bake)
        CaptureBake();
    }
    estimate = Estimate(o);
    if (mode != Mode.Options)
      return;

    string? problem = null;
    if (TryNumber(amountText, out var amount))
      o.HeightmapAmount = amount;
    else
      problem = BcText.L("bc_export_nan_amount");
    if (TryNumber(seaLevelText, out var seaLevel))
      o.SeaLevel = seaLevel;
    else
      problem ??= BcText.L("bc_export_nan_sea");
    if (TryNumber(heatScaleText, out var heatScale))
      o.HeatScale = heatScale;
    else
      problem ??= BcText.L("bc_export_nan_heat");
    problem ??= EditorCapture(o);
    // What Validate and CanExport say is English as the export makes it (the console says it too); it is translated to be shown.
    problem ??= o.Validate() is { } invalid ? BcText.Shown(invalid) : null;
    bool can = WorldExport.CanExport(out var reason);
    canStart = can && problem == null;
    startProblem = !can ? BcText.L("bc_export_cannot_start", BcText.Shown(reason)) : problem != null ? BcText.L("bc_export_cannot_start", problem) : "";
    fieldInfo = problem == null
      ? BcText.L("bc_export_field_info", Inv(WorldExportMath.WaterlineValue(o.HeightmapAmount, o.SeaLevel)),
        WorldExportMath.ValueToMetres(0f, o.HeightmapAmount, o.SeaLevel).ToString("0"), WorldExportMath.ValueToMetres(1f, o.HeightmapAmount, o.SeaLevel).ToString("0"),
        ((WorldExportMath.ValueToMetres(1f, o.HeightmapAmount, o.SeaLevel) - WorldExportMath.ValueToMetres(0f, o.HeightmapAmount, o.SeaLevel)) / 65535f).ToString("0.###"),
        FineInfo(o))
      : "";
    notes = Notes(o);
  }

  private static string Notes(WorldExport.Options o)
  {
    var list = new List<string>();
    if (o.Size >= 8192)
      list.Add(BcText.L("bc_export_note_download", o.Size, o.Size >= 16384 ? BcText.L("bc_export_note_download_big") : ""));
    if (o.Size > 4096 && o.Preset)
      list.Add(o.Size > WorldExport.PresetMaxSize
        ? BcText.L("bc_export_note_preset_big", o.Size, (PresetMemory(o) / 1024.0).ToString("0.#"))
        : BcText.L("bc_export_note_preset", (PresetMemory(o) / 1024.0).ToString("0.#")));
    if (o.AltBiomes && o.Size < 2048)
      list.Add(BcText.L("bc_export_note_altbiome"));
    if (o.Locations && LiveConfig.IsClient)
      list.Add(BcText.L("bc_export_note_locations"));
    if (o.EdgeDropoff == false)
      list.Add(BcText.L("bc_export_note_dropoff"));
    if (o.Heightmap && (o.FineHeights == WorldExport.FineHeightsMode.Bits4 || o.FineHeights == WorldExport.FineHeightsMode.Bits8) && WorldExportMath.AutoFineBits(o.HeightmapAmount) == 0)
      list.Add(BcText.L("bc_export_note_fine", Inv(o.HeightmapAmount), WorldExportMath.LengthText(WorldExportMath.GreyStepMetres(o.HeightmapAmount))));
    return string.Join("\n", list);
  }

  // What the fine heights file makes of the grey step, for the line under the encoding fields: ", refined to 1.5 cm by
  // heightmap-fine.png." where the export makes one, else just the full stop.
  private static string FineInfo(WorldExport.Options o)
  {
    int bits = o.FineBits;
    if (bits == 0)
      return BcText.L("bc_export_fine_end");
    return BcText.L("bc_export_fine_refined", WorldExportMath.LengthText(WorldExportMath.GreyStepMetres(o.HeightmapAmount) / (1 << bits)));
  }

  // Pixels, a rough size per map before compression, the memory it holds, and a rough time. The times are guesses from
  // the size alone; the world and the machine decide.
  private static string Estimate(WorldExport.Options o)
  {
    double mpx = (double)o.Size * o.Size / 1e6;
    int grey16 = (o.Heightmap ? 1 : 0) + (o.Forest ? 1 : 0) + (o.Heat ? 1 : 0) + (o.Cold ? 1 : 0);
    int colour = (o.Biomes ? 1 : 0) + (o.AltBiomes ? 1 : 0) + (o.Locations ? 1 : 0) + (o.Paint ? 1 : 0);
    int fine = o.FineBits > 0 ? 1 : 0;
    int grey8 = (o.Lava ? 1 : 0) + (o.Moss ? 1 : 0) + fine;
    double raw = mpx * (2 * grey16 + 3 * colour + grey8);
    // The maps are written as they are sampled, a band of rows (about two million pixels) at a time: two bands of every map
    // being written (up to 7 bytes a pixel for the terrain pass), the encoders' buffers and the zone corners, whatever the size
    // (measured: 32 MB over the process offline and 80 MB over an idle dedicated server, at 16384 px; 0.9 and 4.4 GB before
    // 0.10.3, which held a whole map a pass).
    // With fine heights the band holds a byte a pixel more, and 4 bytes of height to tell steep ground by.
    double memory = Math.Min(mpx, 2.1) * 2 * 7 + 70 + (fine > 0 ? Math.Min(mpx, 2.1) * 6 : 0);
    double preset = PresetMemory(o);
    // Measured on a dedicated server (8 workers): 12 s at 4096 px, 43 s at 8192, about 3 minutes at 16384; a game that is also
    // drawing the world takes longer.
    var time = o.Size <= 2048 ? BcText.L("bc_export_time_1") : o.Size <= 4096 ? BcText.L("bc_export_time_2") : o.Size <= 8192 ? BcText.L("bc_export_time_3")
      : BcText.L("bc_export_time_4");
    var text = BcText.L("bc_export_estimate", o.Size, mpx.ToString("0.#"), (2 * mpx).ToString("0"), (3 * mpx).ToString("0"), raw.ToString("0"), memory.ToString("0"));
    if (o.Preset)
      text += o.Size > WorldExport.PresetMaxSize ? BcText.L("bc_export_estimate_nopreset") : BcText.L("bc_export_estimate_preset", preset.ToString("0"));
    return text + BcText.L("bc_export_estimate_end", time);
  }

  private static double PresetMemory(WorldExport.Options o) => WorldExport.PresetMemoryMb(o.Size, o.Paint);

  private static void Window(int id)
  {
    var s = Styles.Get();
    GUILayout.Label(WorldLine(), s.Text);

    GUILayout.BeginHorizontal();
    if (GUILayout.Toggle(tab == Tab.Export, new GUIContent(BcText.L("bc_win_tab_export"), BcText.L("bc_win_tab_export_tip")), GUI.skin.button) && tab != Tab.Export)
      requestedTab = Tab.Export;
    if (GUILayout.Toggle(tab == Tab.Import, new GUIContent(BcText.L("bc_win_tab_import"), BcText.L("bc_win_tab_import_tip")), GUI.skin.button) && tab != Tab.Import)
      requestedTab = Tab.Import;
    if (GUILayout.Toggle(tab == Tab.Bake, new GUIContent(BcText.L("bc_win_tab_bake"), BcText.L("bc_win_tab_bake_tip")), GUI.skin.button) && tab != Tab.Bake)
      requestedTab = Tab.Bake;
    GUILayout.EndHorizontal();

    // The body scrolls once it is taller than the screen below the window's top allows. Whether it scrolls is decided
    // here, from last frame's measured height, and the body is laid out at the same width either way (the scrollbar's
    // width is always reserved). A scrollbar the scroll view showed on its own narrowed the body, which wrapped its
    // text onto more lines and grew taller, so the view grew to fit it next frame, the scrollbar went, the text
    // unwrapped, the view shrank, and the window jittered between the two layouts every frame (seen 2026-09-25
    // with the Last export section shown).
    // Rule 5: the window is never taller than the screen, wherever it stands (rule 4 moves it up when it grows past the bottom).
    float cap = Mathf.Max(160f, Screen.height - chromeHeight);
    bool scrolls = bodyHeight > 0f && bodyHeight + 4f > cap;
    float h = bodyHeight > 0f ? Mathf.Min(bodyHeight + 4f, cap) : Mathf.Min(480f, cap);
    float bodyWidth = WindowWidth - s.Window.padding.horizontal - GUI.skin.verticalScrollbar.fixedWidth - 6f;
    if (Event.current.type == EventType.Layout)
      viewHeight = h;
    scroll = GUILayout.BeginScrollView(scroll, false, scrolls, GUIStyle.none, scrolls ? GUI.skin.verticalScrollbar : GUIStyle.none, GUILayout.Height(h));
    GUILayout.BeginVertical(GUILayout.Width(bodyWidth));
    if (tab == Tab.Import)
      DrawImport(s);
    else if (tab == Tab.Bake)
      DrawBake(s);
    else
    {
      switch (mode)
      {
        case Mode.Blocked:
          GUILayout.Label(BcText.L("bc_export_off_here", BcText.Shown(blockedReason)), s.Error);
          break;
        case Mode.Running:
          DrawProgress(s);
          break;
        default:
          DrawOptions(s);
          break;
      }
      DrawLast(s);
    }
    GUILayout.EndVertical();
    if (Event.current.type == EventType.Repaint)
      measuredBody = GUILayoutUtility.GetLastRect().height;
    GUILayout.EndScrollView();

    // Rule 6: a Close button at the bottom, and a footer that says how else it closes and that it moves.
    GUILayout.Space(4f);
    GUILayout.BeginHorizontal();
    GUILayout.FlexibleSpace();
    if (GUILayout.Button(new GUIContent(BcText.L("bc_win_close"), BcText.L("bc_win_close_tip")), GUILayout.MinWidth(140f), GUILayout.ExpandWidth(false)))
      SetWindow(false);
    GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();
    GUILayout.FlexibleSpace();
    GUILayout.Label(FooterText(), s.Footer, GUILayout.MaxWidth(WindowWidth - s.Window.padding.horizontal), GUILayout.ExpandWidth(false));
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();

    // Rule 7: the hint of whatever is under the pointer, at the pointer. Last, because GUI.tooltip is filled by the controls above as they draw.
    BcWindows.Tooltip(new Rect(0f, 0f, windowRect.width, windowRect.height), s.Tip);

    // A click on the window's background takes the keyboard from its text fields, so the hotkeys work again.
    if (Event.current.type == EventType.MouseDown)
      GUI.FocusControl(null);
    // Rule 2: LAST, over the whole window. Every control above has taken its own click, so a press on any empty part (title, labels, gaps) drags the window.
    GUI.DragWindow(new Rect(0f, 0f, 10000f, 10000f));
  }

  private static string FooterText()
  {
    var key = Key(ConfigExportWindowKey);
    return key != KeyCode.None ? BcText.L("bc_win_footer_key", key) : BcText.L("bc_win_footer");
  }

  // ---- export tab ----------------------------------------------------------------------------------------------------

  private static void DrawOptions(Styles s)
  {
    var o = CurrentOptions;
    GUILayout.Label(BcText.L("bc_export_maps_header"), s.Header);
    o.Heightmap = MapToggle(o.Heightmap, BcText.L("bc_export_map_heightmap"), BcText.L("bc_export_map_heightmap_what"), BcText.L("bc_export_map_heightmap_tip"), s);
    o.Biomes = MapToggle(o.Biomes, BcText.L("bc_export_map_biomes"), BcText.L("bc_export_map_biomes_what"), BcText.L("bc_export_map_biomes_tip"), s);
    o.Locations = MapToggle(o.Locations, BcText.L("bc_export_map_locations"), BcText.L("bc_export_map_locations_what"), BcText.L("bc_export_map_locations_tip"), s);
    o.Forest = MapToggle(o.Forest, BcText.L("bc_export_map_forest"), BcText.L("bc_export_map_forest_what"), BcText.L("bc_export_map_forest_tip"), s);
    o.Heat = MapToggle(o.Heat, BcText.L("bc_export_map_heat"), BcText.L("bc_export_map_heat_what"), BcText.L("bc_export_map_heat_tip"), s);
    o.Cold = MapToggle(o.Cold, BcText.L("bc_export_map_cold"), BcText.L("bc_export_map_cold_what"), BcText.L("bc_export_map_cold_tip"), s);
    o.AltBiomes = MapToggle(o.AltBiomes, BcText.L("bc_export_map_altbiomes"), BcText.L("bc_export_map_altbiomes_what"), BcText.L("bc_export_map_altbiomes_tip"), s);
    o.Lava = MapToggle(o.Lava, BcText.L("bc_export_map_lava"), BcText.L("bc_export_map_lava_what"), BcText.L("bc_export_map_lava_tip"), s);
    o.Moss = MapToggle(o.Moss, BcText.L("bc_export_map_moss"), BcText.L("bc_export_map_moss_what"), BcText.L("bc_export_map_moss_tip"), s);
    o.Paint = MapToggle(o.Paint, BcText.L("bc_export_map_paint"), BcText.L("bc_export_map_paint_what"),
      BcText.L("bc_export_map_paint_tip", (3.0 * o.Size * o.Size / 1e6).ToString("0")), s);
    o.Sources = MapToggle(o.Sources, BcText.L("bc_export_map_sources"), BcText.L("bc_export_map_sources_what"), BcText.L("bc_export_map_sources_tip"), s);
    o.Preset = MapToggle(o.Preset, BcText.L("bc_export_map_preset"), BcText.L("bc_export_map_preset_what"), BcText.L("bc_export_map_preset_tip"), s);

    GUILayout.Label(BcText.L("bc_export_encoding_header"), s.Header);
    GUILayout.BeginHorizontal();
    if (o.Size > WorldExport.SizeLimit)
      o.Size = WorldExport.SizeLimit;
    GUILayout.Label(BcText.L("bc_export_size", o.Size), s.Text, GUILayout.Width(LabelWidth));
    foreach (var size in Sizes)
    {
      if (size > WorldExport.SizeLimit)
        continue;
      if (Radio(o.Size == size, size.ToString(CultureInfo.InvariantCulture)))
        o.Size = size;
    }
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    amountText = Field(BcText.L("bc_export_field_amount"), amountText, s);
    seaLevelText = Field(BcText.L("bc_export_field_sea"), seaLevelText, s);
    heatScaleText = Field(BcText.L("bc_export_field_heat"), heatScaleText, s);
    if (fieldInfo.Length > 0)
      GUILayout.Label(fieldInfo, s.Dim);
    GUILayout.BeginHorizontal();
    GUILayout.Label(BcText.L("bc_export_fine_label"), s.Text, GUILayout.Width(LabelWidth));
    if (Radio(o.FineHeights == WorldExport.FineHeightsMode.Auto, BcText.L("bc_export_fine_auto")))
      o.FineHeights = WorldExport.FineHeightsMode.Auto;
    if (Radio(o.FineHeights == WorldExport.FineHeightsMode.Off, BcText.L("bc_export_fine_off")))
      o.FineHeights = WorldExport.FineHeightsMode.Off;
    if (Radio(o.FineHeights == WorldExport.FineHeightsMode.Bits4, BcText.L("bc_export_fine_4")))
      o.FineHeights = WorldExport.FineHeightsMode.Bits4;
    if (Radio(o.FineHeights == WorldExport.FineHeightsMode.Bits8, BcText.L("bc_export_fine_8")))
      o.FineHeights = WorldExport.FineHeightsMode.Bits8;
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    GUILayout.Label(BcText.L("bc_export_fine_note"), s.Dim);
    o.ZoneBlend = GUILayout.Toggle(o.ZoneBlend, BcText.L("bc_export_zone_blend"));
    o.ForestExact = GUILayout.Toggle(o.ForestExact, BcText.L("bc_export_forest_exact"));
    GUILayout.BeginHorizontal();
    GUILayout.Label(BcText.L("bc_export_dropoff_label"), s.Text, GUILayout.Width(LabelWidth));
    if (Radio(o.EdgeDropoff == null, BcText.L("bc_export_dropoff_world")))
      o.EdgeDropoff = null;
    if (Radio(o.EdgeDropoff == true, BcText.L("bc_export_dropoff_on")))
      o.EdgeDropoff = true;
    if (Radio(o.EdgeDropoff == false, BcText.L("bc_export_dropoff_off")))
      o.EdgeDropoff = false;
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    DrawEditorPack(s, o);
    GUILayout.Label(estimate, s.Dim);
    if (notes.Length > 0)
      GUILayout.Label(notes, s.Dim);

    GUILayout.Space(6f);
    GUILayout.BeginHorizontal();
    bool enabled = GUI.enabled;
    GUI.enabled = enabled && canStart;
    if (GUILayout.Button(new GUIContent(BcText.L("bc_export_start"), BcText.L("bc_export_start_tip"))))
      StartExport();
    GUI.enabled = enabled;
    if (GUILayout.Button(new GUIContent(BcText.L("bc_export_defaults"), BcText.L("bc_export_defaults_tip")), GUILayout.ExpandWidth(false)))
      options = NewOptions();
    GUILayout.EndHorizontal();
    if (startProblem.Length > 0)
      GUILayout.Label(startProblem, s.Error);
    GUILayout.Label(BcText.L("bc_export_into", ExportRoot()), s.Dim);
  }

  // A map's switch, its one-line description, and the longer text shown when the pointer is on either. The switch is as wide as its words need (at least ToggleWidth), so a
  // long translation is not cut.
  private static bool MapToggle(bool on, string label, string what, string tip, Styles s)
  {
    GUILayout.BeginHorizontal();
    on = GUILayout.Toggle(on, new GUIContent(label, tip), GUILayout.MinWidth(ToggleWidth), GUILayout.ExpandWidth(false));
    GUILayout.Label(new GUIContent(what, tip), s.Dim);
    GUILayout.EndHorizontal();
    return on;
  }

  private static void DrawProgress(Styles s)
  {
    GUILayout.Label(BcText.L("bc_export_running", BcText.Shown(WorldExport.Phase), WorldExport.Progress.ToString("0")), s.Text);
    Bar(WorldExport.Progress, s);
    GUILayout.Label(BcText.L("bc_export_overall", WorldExport.Overall.ToString("0")), s.Text);
    Bar(WorldExport.Overall, s);
    bool enabled = GUI.enabled;
    GUI.enabled = enabled && WorldExport.Phase != "Cancelling";
    if (GUILayout.Button(BcText.L("bc_win_cancel")))
      WorldExportCommands.CancelExport(ConsolePrint);
    GUI.enabled = enabled;
  }

  // The last export that finished: where it is, what it came to, and the folder buttons.
  private static void DrawLast(Styles s)
  {
    if (showLast)
    {
      GUILayout.Space(4f);
      GUILayout.Label(BcText.L("bc_export_last_header"), s.Header);
      GUILayout.Label(WorldExport.LastExportDir ?? "", s.Dim);
      // The summary lines are copied from the export's record as it was written (English): they are text on a file, and "WARNING" is how they are told apart.
      foreach (var line in lastSummary)
        GUILayout.Label(line, line.StartsWith("WARNING") ? s.Error : s.Text);
      GUILayout.BeginHorizontal();
      if (GUILayout.Button(BcText.L("bc_win_copy_path"), GUILayout.ExpandWidth(false)))
        GUIUtility.systemCopyBuffer = WorldExport.LastExportDir ?? "";
      if (GUILayout.Button(BcText.L("bc_win_open_folder"), GUILayout.ExpandWidth(false)))
        OpenFolder(WorldExport.LastExportDir);
      GUILayout.FlexibleSpace();
      GUILayout.EndHorizontal();
    }
    if (showError)
      GUILayout.Label(BcText.L("bc_status_error", BcText.Shown(WorldExport.LastError)), s.Error);
  }

  private static void StartExport()
  {
    // The export announces itself in the console and the log; only a refusal needs saying here.
    if (!WorldExport.Start(CurrentOptions.Clone()))
      ConsolePrint($"World export cannot start: {WorldExport.LastError}");
  }

  // ---- import tab ----------------------------------------------------------------------------------------------------

  // Reads the export folders again when asked, or when an export or an import has finished since the last read.
  private static void RescanImportsIfNeeded()
  {
    var stamp = $"{WorldExport.LastExportDir}|{WorldImport.LastResult}|{WorldExport.IsRunning}";
    if (!importRescan && stamp == importStamp)
      return;
    importRescan = false;
    importStamp = stamp;
    var selectedPath = importSelected >= 0 && importSelected < importList.Count ? importList[importSelected].Path : null;
    try
    {
      importList = WorldImport.ListExports();
    }
    catch (System.Exception e)
    {
      importList = [];
      LogWarning($"Export HUD: cannot list the exports: {e.Message}");
    }
    int again = selectedPath == null ? -1 : importList.FindIndex(f => f.Path == selectedPath);
    importSelected = again >= 0 ? again : 0;
  }

  private static void DrawImport(Styles s)
  {
    GUILayout.Label(BcText.L("bc_import_header"), s.Header);
    GUILayout.Label(BcText.L("bc_import_intro"), s.Dim);
    GUILayout.Space(4f);
    if (importList.Count == 0)
      GUILayout.Label(BcText.L("bc_import_none", SafeRoot()), s.Text);
    for (int i = 0; i < importList.Count; i++)
    {
      if (Radio(i == importSelected, FolderLabel(importList[i]), expand: true))
        importSelected = i;
    }
    var f = importSelected >= 0 && importSelected < importList.Count ? importList[importSelected] : null;
    if (f != null)
    {
      GUILayout.Label(f.Path, s.Dim);
      GUILayout.Label(BcText.L("bc_import_preset_name", f.PresetName, f.PresetExists ? BcText.L("bc_import_preset_made") : ""), s.Dim);
    }
    bool busy = f == null || importRunning || (WorldExport.IsRunning && WorldExport.RunningDir == f.Path);
    GUILayout.BeginHorizontal();
    bool enabled = GUI.enabled;
    GUI.enabled = enabled && !busy;
    if (GUILayout.Button(BcText.L("bc_import_make_preset")) && f != null)
      WorldImport.Start(f.Path, WorldImport.Mode.Preset, ConsolePrint);
    if (GUILayout.Button(BcText.L("bc_import_use_config")) && f != null)
      WorldImport.Start(f.Path, WorldImport.Mode.Config, ConsolePrint);
    GUI.enabled = enabled;
    if (GUILayout.Button(BcText.L("bc_import_refresh"), GUILayout.ExpandWidth(false)))
      importRescan = true;
    GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();
    GUI.enabled = enabled && f != null;
    if (GUILayout.Button(BcText.L("bc_win_open_folder"), GUILayout.ExpandWidth(false)))
      OpenFolder(f?.Path);
    if (GUILayout.Button(BcText.L("bc_win_copy_path"), GUILayout.ExpandWidth(false)))
      GUIUtility.systemCopyBuffer = f?.Path ?? "";
    GUI.enabled = enabled;
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    if (importRunning)
    {
      GUILayout.Label(BcText.L("bc_import_running", BcText.Shown(WorldImport.Phase), WorldImport.Progress.ToString("0")), s.Text);
      Bar(WorldImport.Progress, s);
    }
    // What the last import came to is the text it recorded (English, as it was written to the console).
    else if (importResult != null)
      GUILayout.Label(importResult, importFailed ? s.Error : s.Text);
    GUILayout.Label(BcText.L("bc_import_console_note"), s.Dim);
    DrawEditorReturn(s);
  }

  // An export folder's line in the Import tab's list: ExportFolder.Label (which the console and the tests read) in the player's language.
  private static string FolderLabel(ExportFolder f)
  {
    var sb = new System.Text.StringBuilder();
    sb.Append(f.World.Length > 0 ? f.World : Path.GetFileName(f.Path));
    sb.Append("  ").Append(f.Time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
    if (f.Size > 0)
      sb.Append("  ").Append(BcText.L("bc_import_label_px", f.Size.ToString(CultureInfo.InvariantCulture)));
    if (!f.Finished)
      sb.Append("  ").Append(BcText.L("bc_import_label_unfinished"));
    if (f.PresetExists)
      sb.Append("  ").Append(BcText.L("bc_import_label_preset"));
    return sb.ToString();
  }

  private static string SafeRoot()
  {
    try
    {
      return WorldImport.RootDir;
    }
    catch
    {
      return "BetterContinents";
    }
  }

  // Shows a folder in the system's file manager. Unity opens a file:// URL with the desktop's handler (Explorer on
  // Windows, xdg-open on Linux, Finder on macOS); anything that goes wrong is said in the console, not thrown.
  private static void OpenFolder(string? dir)
  {
    try
    {
      if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
      {
        ConsolePrint($"There is no folder {dir} to open.");
        return;
      }
      Application.OpenURL(new Uri(Path.GetFullPath(dir) + Path.DirectorySeparatorChar).AbsoluteUri);
    }
    catch (System.Exception e)
    {
      ConsolePrint($"Could not open {dir}: {e.Message}. Its path is copied with 'Copy the folder path'.");
    }
  }

  // ---- shared --------------------------------------------------------------------------------------------------------

  private static WorldExport.Options CurrentOptions => options ??= NewOptions();

  private static WorldExport.Options NewOptions()
  {
    var o = WorldExport.Options.Default();
    amountText = Inv(o.HeightmapAmount);
    seaLevelText = Inv(o.SeaLevel);
    heatScaleText = Inv(o.HeatScale);
    ResetEditorFields(o);
    return o;
  }

  // <save data>/BetterContinents/<world>/, where each export gets its own export-<time> folder.
  private static string ExportRoot()
  {
    if (exportRoot == null)
    {
      try
      {
        exportRoot = Path.Combine(Path.GetDirectoryName(WorldExport.DefaultExportDir()) ?? "", "export-<time>");
      }
      catch (System.Exception e)
      {
        exportRoot = BcText.L("bc_export_root_unknown", e.Message);
      }
    }
    return exportRoot;
  }

  // A radio button: true when the player turns it on.
  private static bool Radio(bool on, string label, bool expand = false) => GUILayout.Toggle(on, label, GUILayout.ExpandWidth(expand)) && !on;

  private static string Field(string label, string text, Styles s)
  {
    GUILayout.BeginHorizontal();
    GUILayout.Label(label, s.Text, GUILayout.Width(LabelWidth));
    text = GUILayout.TextField(text, GUILayout.Width(90f));
    GUILayout.FlexibleSpace();
    GUILayout.EndHorizontal();
    return text;
  }

  private static void Bar(float percent, Styles s)
  {
    var r = GUILayoutUtility.GetRect(10f, 10f, GUILayout.ExpandWidth(true));
    if (Event.current.type != EventType.Repaint)
      return;
    GUI.DrawTexture(r, s.BarBack);
    GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(percent / 100f), r.height), s.BarFill);
  }

  // Invariant culture; a decimal comma is taken as a point.
  private static bool TryNumber(string text, out float value) =>
    float.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

  private static string Inv(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

  private static void ConsolePrint(string line)
  {
    try
    {
      Console.instance?.Print(line);
    }
    catch
    {
      // No console on this peer; the export logs its own lines.
    }
  }

  private static int PickWindowId()
  {
    int settings = (ModInfo.Name + "SettingsWindow").GetHashCode();
    int id = (ModInfo.Name + "ExportWindow").GetHashCode();
    return id == settings ? id + 1 : id;
  }

  // Built inside a GUI call (GUI.skin is only valid there) and dropped on every scene change with UI's textures.
  private sealed class Styles
  {
    private static Styles? current;

    public readonly GUIStyle Box, Window, Header, Text, Dim, Error, Footer, Tip;
    public readonly Texture2D BarBack, BarFill;

    public static Styles Get() => current ??= new Styles();

    public static void Reset() => current = null;

    private Styles()
    {
      var gold = new Color(1f, 0.78f, 0.42f);
      var text = new Color(0.93f, 0.9f, 0.84f);
      // Like the Eye's: a dark translucent box with gold headings. No alignment is set anywhere: UI.cs notes that
      // assigning one fails on this game's IMGUI.
      Box = new GUIStyle(GUI.skin.box) { normal = { background = UI.CreateFillTexture(new Color(0f, 0f, 0f, 0.8f)) } };
      // The frame is the one every Better Continents window has (BcWindows.WindowStyle).
      Window = BcWindows.WindowStyle();
      Header = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = gold } };
      Text = new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = text } };
      Dim = new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = new Color(0.66f, 0.66f, 0.66f) } };
      Error = new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = new Color(1f, 0.5f, 0.45f) } };
      // Rule 6's footer: small and muted, wrapped so a long translation is not cut. Rule 7's tooltip: light text on its own opaque dark backing, so it reads over
      // the window and over a bright scene alike.
      Footer = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 11, normal = { textColor = new Color(0.6f, 0.58f, 0.52f) } };
      Tip = new GUIStyle(GUI.skin.label)
      {
        wordWrap = true,
        padding = new RectOffset(9, 9, 7, 7),
        normal = { background = UI.CreateFillTexture(new Color(0.10f, 0.08f, 0.05f, 0.97f)), textColor = new Color(0.92f, 0.87f, 0.74f) },
      };
      BarBack = UI.CreateFillTexture(new Color(0.2f, 0.2f, 0.2f, 1f));
      BarFill = UI.CreateFillTexture(gold);
    }
  }
}
