// Added by Wubarrk on 2026-12-07 for the in-game check of the studio's Menus schema v2.1 (0.12.0).
// SPDX-License-Identifier: MIT

using UnityEngine;

namespace BetterContinents;

// What the in-game test driver (tools/bc-shader-autotest, phase U) needs of the export window: to open it as the hotkey does, to change its tab, and to read where it is.
public static partial class ExportHud
{
  /// <summary>The player has the window open (it may not be drawn in this frame: see WindowShown).</summary>
  internal static bool WindowOpen => windowVisible;

  /// <summary>Where the window is on the screen, as of its last draw.</summary>
  internal static Rect WindowRect => windowRect;

  /// <summary>Opens the window as the Window Hotkey does (refused under one of the game's own menus, and for a dead player).</summary>
  internal static void Open() => SetWindow(true);

  /// <summary>Shows or hides the status box, as the Hud Hotkey does (for a picture with nothing else on the screen).</summary>
  internal static bool StatusBoxShown { get => statusVisible; set => statusVisible = value; }

  /// <summary>Asks for a tab as a click on it does: 0 Export, 1 Import, 2 Baking. It changes with the next frame.</summary>
  internal static void ShowTab(int index) => requestedTab = (Tab)Mathf.Clamp(index, 0, 2);
}
