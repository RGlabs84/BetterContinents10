// Modified by Wubarrk on 2026-09-24 for world export and import (0.9.0), and on 2026-10-07 for baked placements (0.10.4), and on 2026-12-07 for the studio's Menus schema v2.1, the restyled loading plate and 9L localization (0.12.0).

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BetterContinents;

public static class UI
{
  private static readonly Dictionary<string, Action> UICallbacks = [];

  private static readonly Color ValheimColor = new(1, 0.714f, 0.361f, 1);
  // The loading plate's colours (0.12.0): the dark and the gold of Better Continents' windows.
  private static readonly Color Gold = new(1f, 0.78f, 0.42f);
  private static readonly Color PlateText = new(0.93f, 0.9f, 0.84f);
#nullable disable
  private static Texture BorderTexture;
  private static Texture FrontTexture;
  private static Texture BackTexture;
  private static Texture TroughTexture;
  private static GUIStyle BigTextStyle;
  private static GUIStyle NormalTextStyle;
  private static GUIStyle PlateStyle;
  private static GUIStyle PlatePercentStyle;
#nullable enable

  private static bool WindowVisible;

  /// <summary>The Debug Mode settings window is open (Alt+F8, or the button on the pause menu).</summary>
  internal static bool DebugWindowVisible => WindowVisible;

  private const int Spacing = 10;
  private const int ButtonHeight = 30;
  private const int ButtonWidth = 150;

  public static void Init()
  {
    // Always reset the UI callbacks on scene change
    SceneManager.activeSceneChanged += (_, __) =>
    {
      foreach (var color in ColorTextures.Values)
        UnityEngine.Object.Destroy(color);

      ColorTextures.Clear();
      UICallbacks.Clear();

      // Only need these on the client
      BorderTexture = CreateFillTexture(new Color(Gold.r, Gold.g, Gold.b, 0.85f));
      FrontTexture = CreateFillTexture(Gold);
      BackTexture = CreateFillTexture(new Color(0.06f, 0.06f, 0.06f, 0.92f));
      TroughTexture = CreateFillTexture(new Color(0.2f, 0.2f, 0.2f, 1f));
      BigTextStyle = null; // We are "resetting" this in-case it got invalidated. We can only actually create it in a GUI function
      NormalTextStyle = null;
      PlateStyle = null;
      PlatePercentStyle = null;
      WindowVisible = false;

      Add("Debug Mode", () =>
          {
          if (BetterContinents.AllowDebugActions)
          {
            Text(BcText.L("bc_debug_mode_on"), 10, 10, Color.red);

            if (Menu.IsVisible() || Minimap.instance.m_mode == Minimap.MapMode.Large)
            {
              DoDebugMenu();
            }

            if (WindowVisible)
            {
              DebugUtils.Command.CmdUI.DrawSettingsWindow();
            }
          }
        });

      Add("Active Hint", () =>
          {
          if (Menu.IsVisible() || Game.instance && Game.instance.WaitingForRespawn())
          {
            // The rich-text tags stay outside the translated words: the name and the state word go into the sentence with their tags on.
            var name = $"<b>{ModInfo.Name} v{ModInfo.Version}</b>";
            if (BetterContinents.Settings.ShapesWorld)
            {
              Hint($"<color=#808080><size=20>{BcText.L("bc_status_active_hint", name, $"<color=green>{BcText.L("bc_status_enabled")}</color>")}</size></color>");
            }
            else
            {
              Hint($"<color=#808080><size=20>{BcText.L("bc_status_active_hint", name, $"<color=#505050ff>{BcText.L("bc_status_disabled")}</color>")}</size></color>");
            }
          }
        });

      // The world export HUD (F9 status box, F7 window). Registered here, like the callbacks above, because this
      // handler clears every callback on each scene change.
      ExportHud.Register();
    };
  }

  private static void DoDebugMenu()
  {
    if (Event.current.type is EventType.KeyUp
        && Event.current.modifiers is (EventModifiers.Alt | EventModifiers.FunctionKey)
        && Event.current.keyCode is KeyCode.F8)
    {
      SetDebugMenu(!WindowVisible);
      Event.current.Use();
    }
    if (Button(BcText.L("bc_debug_button"), Spacing, 150))
    {
      SetDebugMenu(!WindowVisible);
    }
  }

  private static void SetDebugMenu(bool open)
  {
    if (open == WindowVisible)
      return;
    if (open)
      // Menus schema v2.1, rule 10: one Better Continents window at a time.
      ExportHud.Close();
    WindowVisible = open;
    DebugUtils.Command.CmdUI.Opened(open);
  }

  public static void CloseDebugMenu() => SetDebugMenu(false);

  /// <summary>For the in-game test driver: opens the Debug Mode settings window as its button does.</summary>
  internal static void OpenDebugMenu() => SetDebugMenu(true);


  public static void OnGUI()
  {
    foreach (var kvp in UICallbacks)
      kvp.Value();
  }

  public static void Add(string key, Action action) => UICallbacks[key] = action;

  public static bool Exists(string key) => UICallbacks.ContainsKey(key);

  public static void Remove(string key) => UICallbacks.Remove(key);

  private static readonly Dictionary<Color, Texture2D> ColorTextures = [];
  public static Texture2D CreateFillTexture(Color color)
  {
    if (ColorTextures.TryGetValue(color, out var texture) && texture != null)
      return texture;
    texture = new Texture2D(1, 1);
    texture.SetPixels([color]);
    texture.Apply(false);
    ColorTextures[color] = texture;
    return texture;
  }

  // THE LOADING PLATE (restyled in 0.12.0). What a player sees while Better Continents works before the world is there: the first join of a world (its settings and
  // its baked pieces coming from the server), and the lines that follow ("initializing from ..."). It was a screen-wide bar 50 pixels high with 40-point text over it.
  // Now it is one plate in the look of Better Continents' windows: dark, with a thin gold edge, centred near the bottom of the screen; the line of text in it, wrapped
  // if it is long; and for a download a slim trough that fills in gold, with the percentage at the right.
  private const float PlateMaxWidth = 900f, PlatePad = 14f, PlateBottom = 54f, TroughHeight = 10f, PercentWidth = 64f;

  public static void ProgressBar(int percent, string text) => Plate(text, Mathf.Clamp(percent, 0, 100));

  public static void DisplayMessage(string msg) => Plate(msg, null);

  private static void Plate(string text, int? percent)
  {
    if (Event.current.type != EventType.Repaint)
      return;
    CreateTextStyle();
    float width = Mathf.Min(PlateMaxWidth, Screen.width - 80f);
    float inner = width - 2f * PlatePad;
    float textWidth = percent != null ? inner - PercentWidth : inner;
    var content = new GUIContent(text);
    float textHeight = PlateStyle.CalcHeight(content, textWidth);
    float height = textHeight + 2f * PlatePad + (percent != null ? TroughHeight + 8f : 0f);
    float x = Mathf.Round((Screen.width - width) / 2f), y = Mathf.Round(Screen.height - PlateBottom - height);

    GUI.DrawTexture(new Rect(x - 1f, y - 1f, width + 2f, height + 2f), BorderTexture, ScaleMode.StretchToFill);
    GUI.DrawTexture(new Rect(x, y, width, height), BackTexture, ScaleMode.StretchToFill);
    GUI.Label(new Rect(x + PlatePad, y + PlatePad, textWidth, textHeight), content, PlateStyle);
    if (percent == null)
      return;
    // No alignment is set on a style (see CreateTextStyle): the percentage is placed by its measured width.
    var number = new GUIContent($"{percent}%");
    var size = PlatePercentStyle.CalcSize(number);
    GUI.Label(new Rect(x + width - PlatePad - size.x, y + PlatePad, size.x, size.y), number, PlatePercentStyle);
    var trough = new Rect(x + PlatePad, y + PlatePad + textHeight + 8f, inner, TroughHeight);
    GUI.DrawTexture(trough, TroughTexture, ScaleMode.StretchToFill);
    GUI.DrawTexture(new Rect(trough.x, trough.y, trough.width * percent.Value / 100f, trough.height), FrontTexture, ScaleMode.StretchToFill);
  }

  // The small line over the pause menu that says whether Better Continents shapes this world: text only, where it always was.
  private static void Hint(string msg)
  {
    CreateTextStyle();
    int yOffs = Screen.height - 75;
    GUI.Label(new Rect(75, yOffs, Screen.width - 50, 50), msg, BigTextStyle);
  }

  public static void Text(string msg, int x, int y) => Text(msg, x, y, ValheimColor);

  public static void Text(string msg, int x, int y, Color color)
  {
    CreateTextStyle();
    NormalTextStyle.normal.textColor = color;
    GUI.Label(new Rect(x, y, Screen.width - 50, 50), msg, NormalTextStyle);
  }

  public static bool Button(string label, int x, int y)
  {
    // As wide as the words need (at least ButtonWidth): a long translation is not cut.
    float width = Mathf.Max(ButtonWidth, GUI.skin.button.CalcSize(new GUIContent(label)).x);
    return GUI.Button(new Rect(x, y, width, ButtonHeight), label);
  }

  private static void CreateTextStyle()
  {
    if (BigTextStyle != null)
    {
      return;
    }

    BigTextStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold };
    BigTextStyle.font = Resources.FindObjectsOfTypeAll<Text>()
        .Select(t => t.font)
        .FirstOrDefault(f => f.name == "AveriaSerifLibre-Bold") ?? BigTextStyle.font;
    ;
    // Trying to assign alignment crashes with method not found exception
    // BigTextStyle.alignment = TextAnchor.MiddleCenter;
    BigTextStyle.normal.textColor = Color.Lerp(ValheimColor, Color.white, 0.75f);

    NormalTextStyle = new GUIStyle(BigTextStyle) { fontSize = 20, fontStyle = FontStyle.Normal };
    PlateStyle = new GUIStyle(BigTextStyle) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true };
    PlateStyle.normal.textColor = PlateText;
    PlatePercentStyle = new GUIStyle(PlateStyle) { wordWrap = false };
    PlatePercentStyle.normal.textColor = Gold;
  }
}
