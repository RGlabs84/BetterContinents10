// Added by Wubarrk on 2026-12-07 to bring Better Continents' windows up to the studio's Menus schema v2.1 (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BetterContinents;

// WHAT EVERY BETTER CONTINENTS WINDOW SHARES (Menus schema v2.1: libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md).
//
// v2.1 is v2's form and function with the frame left to the mod. Better Continents keeps its own frame (Unity's window with a dark back and a gold title, as since
// 0.9.0), and takes every other rule. The rule numbers below are the schema's.
//
//   2   a window is dragged by any empty part of it: the window's own code calls GUI.DragWindow over the whole window LAST;
//   3   it remembers where it was put: two local settings per window, written ONCE when the mouse button is let go and on close (a ConfigEntry setter rewrites the
//       whole .cfg, so a write per dragged frame would be a file write per frame); -1 is "the default spot";
//   4   it is kept on the screen every draw (a spot saved on a bigger screen comes back on);
//   6   Esc closes it, and a footer says so and how to move it;
//   7   tooltips float at the cursor, wrapped, kept inside the window, above the cursor when there is no room below;
//   8   the export window is modal on its own: free cursor, no moving, looking, attacking or hotbar, and the mouse wheel does not zoom the camera (the patches below);
//   8b  one Esc does one thing: the game's pause menu does not open on the Esc that closes the window;
//   9   it closes the moment one of the game's own menus comes up; 10 one Better Continents window at a time; 12 it closes when the player dies or leaves the world.
//
// The Debug Mode settings window (Alt+F8) is opened FROM the pause menu or the large map and is used on top of them (a map maker changes a setting and watches the map
// redraw), so rules 8, 8b and 9 cannot apply to it: the menu or the map it sits on owns the cursor and the input, and closing under them would close it at once.
// It takes the other rules.
internal static class BcWindows
{
  /// <summary>A window that owns the cursor by itself is on screen (the export window).</summary>
  internal static bool ModalOpen => ExportHud.WindowShown;

  /// <summary>The frame in which Esc closed a window: the pause menu is refused in that frame too (the game's Menu.Update may run before or after ours).</summary>
  internal static int ClosedByEscFrame = -1;

  /// <summary>One of the game's own menus that takes the cursor is up (rule 9).</summary>
  internal static bool VanillaMenuOpen()
  {
    try
    {
      return InventoryGui.IsVisible() || Menu.IsVisible() || Minimap.IsOpen();
    }
    catch (Exception)
    {
      return false;
    }
  }

  /// <summary>BetterContinents.Update: Esc (or the pad's menu button) closes the export window (rule 6).</summary>
  internal static void CloseOnEsc()
  {
    if (!ModalOpen)
      return;
    if (!ZInput.GetKeyDown(KeyCode.Escape) && !ZInput.GetButtonDown("JoyMenu"))
      return;
    ClosedByEscFrame = Time.frameCount;
    ExportHud.Close();
  }

  private static GUIStyle? windowStyle;

  /// <summary>The frame of every Better Continents window (rule 1, framing C: one look for the mod): Unity's window style with a dark fill, so the text reads over a bright
  /// scene and over whatever is drawn behind it, and the title in gold. Built inside a GUI call, and again after a change of scene has destroyed its texture.</summary>
  internal static GUIStyle WindowStyle()
  {
    if (windowStyle == null || windowStyle.normal.background == null)
    {
      var back = UI.CreateFillTexture(new Color(0.06f, 0.06f, 0.06f, 0.94f));
      var gold = new Color(1f, 0.78f, 0.42f);
      windowStyle = new GUIStyle(GUI.skin.window);
      windowStyle.normal.background = back;
      windowStyle.onNormal.background = back;
      windowStyle.normal.textColor = gold;
      windowStyle.onNormal.textColor = gold;
    }
    return windowStyle;
  }

  /// <summary>Where a window was left (rule 3) and that it stays on the screen (rule 4).</summary>
  internal sealed class Spot(Func<ConfigEntry<float>?> x, Func<ConfigEntry<float>?> y)
  {
    private bool dirty;

    /// <summary>On opening: the saved spot, or the default one for -1.</summary>
    public void Place(ref Rect rect, float defaultX, float defaultY)
    {
      dirty = false;
      float sx = x()?.Value ?? -1f, sy = y()?.Value ?? -1f;
      rect.x = sx >= 0f ? sx : defaultX;
      rect.y = sy >= 0f ? sy : defaultY;
      Fit(ref rect);
    }

    /// <summary>After GUI.Window: notes a drag, keeps the window on the screen, and writes the spot once the mouse button is up.</summary>
    public void After(Rect before, ref Rect rect)
    {
      if (rect.x != before.x || rect.y != before.y)
        dirty = true;
      Fit(ref rect);
      if (dirty && !Input.GetMouseButton(0))
        Save(rect);
    }

    /// <summary>On closing: keeps a spot that was dragged and not yet written.</summary>
    public void Save(Rect rect)
    {
      if (!dirty)
        return;
      dirty = false;
      ConfigEntry<float>? ex = x(), ey = y();
      if (ex == null || ey == null)
        return;
      float nx = Mathf.Round(rect.x), ny = Mathf.Round(rect.y);
      if (ex.Value != nx)
        ex.Value = nx;
      if (ey.Value != ny)
        ey.Value = ny;
    }

    public static void Fit(ref Rect rect)
    {
      rect.x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, Screen.width - rect.width));
      rect.y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, Screen.height - rect.height));
    }
  }

  /// <summary>The floating tooltip (rule 7), drawn last in a window's own code, before GUI.DragWindow: GUI.tooltip is only filled in the repaint pass after the
  /// control under the pointer drew. Window-local coordinates.</summary>
  internal static void Tooltip(Rect window, GUIStyle style)
  {
    if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(GUI.tooltip))
      return;
    var content = new GUIContent(GUI.tooltip);
    float width = Mathf.Min(340f, window.width - 24f);
    float height = style.CalcHeight(content, width);
    var mouse = Event.current.mousePosition;
    var box = new Rect(mouse.x + 16f, mouse.y + 24f, width, height);
    if (box.xMax > window.width - 8f)
      box.x = Mathf.Max(8f, window.width - 8f - width);
    if (box.yMax > window.height - 8f)
      box.y = Mathf.Max(8f, mouse.y - height - 10f);
    GUI.Label(box, content, style);
  }

  // While the export window is on screen the game behaves as it does for its own menus: a free cursor, no walking, no mouse look, no attack on a click, no hotbar or
  // interact keys (the window's number fields take digits, and 1-8 are the hotbar), and no camera zoom on the wheel that scrolls the window. The game locks the cursor
  // again every frame (GameCamera.UpdateMouseCapture, from its LateUpdate), gates look and attacks with PlayerController.InInventoryEtc, walking with
  // PlayerController.TakeInput and the rest with Player.TakeInput, and reads the wheel for the zoom without asking any of them. The capture is skipped rather than
  // undone afterwards, so the cursor is not hidden and shown again every frame. After Let It Grow's GuiInputPatches (the schema's option (a)).
  [HarmonyPatch]
  private static class InputPatches
  {
    [HarmonyPrefix, HarmonyPatch(typeof(GameCamera), nameof(GameCamera.UpdateMouseCapture))]
    private static bool UpdateMouseCapturePrefix()
    {
      if (!ModalOpen)
        return true;
      ZCursor.LockState = CursorLockMode.None;
      ZCursor.Show();
      return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerController), nameof(PlayerController.InInventoryEtc))]
    private static void InInventoryEtcPostfix(ref bool __result)
    {
      if (ModalOpen)
        __result = true;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerController), "TakeInput")]
    private static void ControllerTakeInputPostfix(ref bool __result)
    {
      if (ModalOpen)
        __result = false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.TakeInput))]
    private static void TakeInputPostfix(ref bool __result)
    {
      if (ModalOpen)
        __result = false;
    }

    // The private Internal_ method, not the public one-line GetMouseScrollWheel, which is small enough for the JIT to inline past a patch. IMGUI's scroll views read
    // Event.ScrollWheel, not ZInput, so the window still scrolls.
    [HarmonyPostfix, HarmonyPatch(typeof(ZInput), "Internal_GetMouseScrollWheel")]
    private static void MouseScrollWheelPostfix(ref float __result)
    {
      if (ModalOpen)
        __result = 0f;
    }

    // Rule 8b: the game's Menu.Update reads the same Esc and would open the pause menu on top.
    [HarmonyPrefix, HarmonyPatch(typeof(Menu), nameof(Menu.Show))]
    private static bool MenuShowPrefix() => !ModalOpen && Time.frameCount != ClosedByEscFrame;
  }
}
