// Added by Wubarrk on 2026-12-07: phase U, Better Continents' windows against the studio's Menus schema v2.1 (0.12.0).
// SPDX-License-Identifier: MIT
//
// What the schema's checklist asks to be shown in the game (libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md, step 8), after Njord's phase U: the window opens at its default
// spot, a spot saved far off the screen is brought back on, it is never taller than the screen on any tab, the input gate answers while it is open and not after it
// closes, one of the game's own menus opening closes it, the pause menu is refused while it is open, and pictures of the window (each tab, with its footer and Close
// button), of the loading plate, and of the window in five of the nine languages. A real key press (Esc) and a real drag cannot be made from here: said, not passed.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BetterContinents;
using HarmonyLib;
using UnityEngine;
using BC = BetterContinents.BetterContinents;

namespace BCShaderAutoTest
{
    public partial class AutoTest
    {
        /// <summary>A picture of the screen as it is, HUD and windows included (Shot hides the HUD, which closes the window).</summary>
        static IEnumerator ShotUi(string name)
        {
            yield return new WaitForSecondsRealtime(0.6f);
            string path = Path.Combine(Img, name + ".png");
            try
            {
                if (captureMethod == null)
                {
                    Type sc = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
                    captureMethod = sc?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
                }
                if (captureMethod == null) Log("screenshot: ScreenCapture not found");
                else captureMethod.Invoke(null, new object[] { path });
            }
            catch (Exception e) { Log("screenshot failed: " + e.Message); }
            yield return new WaitForSecondsRealtime(0.8f);
            Log("screenshot " + path + (File.Exists(path) ? "" : " (not written yet)"));
        }

        static bool PlayerTakesInput()
        {
            var m = AccessTools.Method(typeof(Player), "TakeInput");
            return m != null && Player.m_localPlayer != null && (bool)m.Invoke(Player.m_localPlayer, null);
        }

        static bool ControllerTakesInput()
        {
            var pc = Player.m_localPlayer != null ? Player.m_localPlayer.GetComponent<PlayerController>() : null;
            var m = AccessTools.Method(typeof(PlayerController), "TakeInput");
            return pc != null && m != null && (bool)m.Invoke(pc, new object[] { false });
        }

        static bool OnScreen(Rect r) => r.x >= 0f && r.y >= 0f && r.xMax <= Screen.width + 0.5f && r.yMax <= Screen.height + 0.5f;

        IEnumerator PhaseU()
        {
            Result("INFO", "framing", "Better Continents' own (Menus schema v2.1, framing C: Unity's window style with a dark fill and a gold title); screen "
                + Screen.width + " x " + Screen.height);
            if (BC.ConfigExportWindowX == null || BC.ConfigExportWindowY == null)
            {
                Result("FAIL", "the window's saved spot", "the settings Export Window X / Y do not exist");
                yield break;
            }
            float savedX = BC.ConfigExportWindowX.Value, savedY = BC.ConfigExportWindowY.Value;
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            ExportHud.Close();
            yield return Frames(5);

            // ---- rule 3: opens at the default spot for -1
            BC.ConfigExportWindowX.Value = -1f;
            BC.ConfigExportWindowY.Value = -1f;
            ExportHud.Open();
            yield return Frames(6);
            var r = ExportHud.WindowRect;
            Check(ExportHud.WindowShown, "the window opens (as the Window Hotkey does)", "open " + ExportHud.WindowOpen + ", drawn " + ExportHud.WindowShown);
            Check(ExportHud.WindowShown && Mathf.Abs(r.x - Mathf.Min(380f, Mathf.Max(0f, Screen.width - r.width))) < 1f && r.y >= 0f && r.y <= 60.5f,
                "with -1 saved it opens at its usual place", "at " + r.x.ToString("0") + "," + r.y.ToString("0") + ", " + r.width.ToString("0") + " x " + r.height.ToString("0"));

            // ---- rule 8: the input gate answers while it is open
            yield return Frames(3);
            var controller = Player.m_localPlayer != null ? Player.m_localPlayer.GetComponent<PlayerController>() : null;
            bool look = controller != null && controller.InInventoryEtc();
            Check(!PlayerTakesInput() && !ControllerTakesInput() && look, "while it is open the player takes no input",
                "Player.TakeInput " + PlayerTakesInput() + ", PlayerController.TakeInput " + ControllerTakesInput() + ", InInventoryEtc " + look);
            Check(Cursor.lockState == CursorLockMode.None && Cursor.visible, "while it is open the cursor is free and visible", Cursor.lockState + ", visible " + Cursor.visible);
            var wheel = Harmony.GetPatchInfo(AccessTools.Method(typeof(ZInput), "Internal_GetMouseScrollWheel"));
            bool wheelGated = wheel != null && wheel.Postfixes.Any(p => p.owner == BC.HarmonyInstance.Id);
            Check(wheelGated && ZInput.GetMouseScrollWheel() == 0f, "the mouse wheel is not the camera's while it is open",
                "Better Continents' postfix on ZInput.Internal_GetMouseScrollWheel: " + wheelGated + "; it reads " + ZInput.GetMouseScrollWheel().ToString("0.##")
                + " (no wheel was turned: the patch is shown, the zoom itself is not)");

            // ---- rule 8b: the pause menu is refused while it is open
            if (Menu.instance != null)
            {
                Menu.instance.Show();
                yield return Frames(3);
                Check(!Menu.IsActive() && ExportHud.WindowShown, "the pause menu does not open while the window is open", "Menu.IsActive " + Menu.IsActive() + ", window drawn " + ExportHud.WindowShown);
                if (Menu.IsActive()) Menu.instance.Hide();
            }

            // ---- rule 5: never taller than the screen, on every tab; pictures with the footer and the Close button
            string[] tabs = { "export", "import", "baking" };
            for (int i = 0; i < tabs.Length; i++)
            {
                ExportHud.ShowTab(i);
                yield return Frames(8);
                r = ExportHud.WindowRect;
                Check(ExportHud.WindowShown && OnScreen(r), "the " + tabs[i] + " tab: the whole window is on the screen",
                    "at " + r.x.ToString("0") + "," + r.y.ToString("0") + ", " + r.width.ToString("0") + " x " + r.height.ToString("0") + " on " + Screen.width + " x " + Screen.height);
                yield return ShotUi("u-window-" + tabs[i]);
            }
            ExportHud.ShowTab(0);
            yield return Frames(4);

            // ---- the nine languages: five pictures to look at (glyphs, nothing past an edge). Read by a person: never a pass by itself.
            if (Localization.instance != null)
            {
                string before = Localization.instance.GetSelectedLanguage();
                foreach (string lang in new[] { "German", "Russian", "Chinese", "Japanese", "Korean" })
                {
                    Localization.instance.SetLanguage(lang);
                    yield return Frames(8);
                    if (!ExportHud.WindowShown) { ExportHud.Open(); yield return Frames(6); }
                    yield return ShotUi("u-window-" + lang);
                }
                Localization.instance.SetLanguage(before);
                yield return Frames(6);
                Result("INFO", "languages", "pictures u-window-German / Russian / Chinese / Japanese / Korean are for a person to read; the language is back to " + before);
            }

            // ---- rule 4: a spot saved far off the screen is brought back on, and that is not written as the player's own spot
            ExportHud.Close();
            yield return Frames(4);
            BC.ConfigExportWindowX.Value = 99999f;
            BC.ConfigExportWindowY.Value = 99999f;
            ExportHud.Open();
            yield return Frames(8);
            r = ExportHud.WindowRect;
            Check(ExportHud.WindowShown && OnScreen(r), "a spot saved far off the screen is brought back on",
                "saved 99999,99999; drawn at " + r.x.ToString("0") + "," + r.y.ToString("0") + ", " + r.width.ToString("0") + " x " + r.height.ToString("0"));
            Check(BC.ConfigExportWindowX.Value == 99999f, "being brought back on is not written as the player's spot (only a drag is)", "Export Window X = " + BC.ConfigExportWindowX.Value.ToString("0"));

            // ---- rule 9: one of the game's own menus opening closes it; and the gate is released
            if (InventoryGui.instance != null)
            {
                InventoryGui.instance.Show(null);
                yield return Frames(4);
                Check(!ExportHud.WindowOpen, "the inventory opening closes the window", "open " + ExportHud.WindowOpen);
                InventoryGui.instance.Hide();
                yield return Frames(6);
            }
            ExportHud.Close();
            yield return Frames(6);
            Check(!ExportHud.WindowShown && PlayerTakesInput() && ControllerTakesInput(), "after it closes the player takes input again",
                "Player.TakeInput " + PlayerTakesInput() + ", PlayerController.TakeInput " + ControllerTakesInput());
            Check(!UI.DebugWindowVisible, "one Better Continents window at a time", "the Debug Mode settings window is " + (UI.DebugWindowVisible ? "open" : "closed"));

            BC.ConfigExportWindowX.Value = savedX;
            BC.ConfigExportWindowY.Value = savedY;

            // ---- the loading plate (restyled in 0.12.0): a picture of each form, drawn by the game's own code
            UI.Add("AutoTestPlate", () => UI.ProgressBar(42, "Better Continents: downloading the baked pieces of this world from the server ..."));
            yield return ShotUi("u-plate-download");
            UI.Add("AutoTestPlate", () => UI.DisplayMessage("Better Continents: initializing from server config"));
            yield return ShotUi("u-plate-message");
            UI.Remove("AutoTestPlate");
            Result("INFO", "loading plate", "pictures u-plate-download and u-plate-message are for a person to look at");

            // ---- pictures for the README (schema v4), each of one thing, taken on this build
            // the status box while an export runs
            ExportHud.Close();
            yield return Frames(4);
            bool started = WorldExport.Start(WorldExport.Options.Default());
            yield return new WaitForSecondsRealtime(1.2f);
            if (started && WorldExport.IsRunning) yield return ShotUi("u-status-export");
            yield return WaitFor(() => !WorldExport.IsRunning, 300f);
            Check(started && waitOk && WorldExport.LastError == null, "an export started from here runs to its end (the status box's picture is taken while it runs)",
                "started " + started + ", finished " + waitOk + ", error " + (WorldExport.LastError ?? "none") + ", folder " + (WorldExport.LastExportDir ?? "-"));
            // the Import tab with that export listed
            ExportHud.Open();
            yield return Frames(4);
            ExportHud.ShowTab(1);
            yield return Frames(10);
            yield return ShotUi("u-window-import-listed");
            ExportHud.ShowTab(0);
            ExportHud.Close();
            yield return Frames(4);
            // the Debug Mode settings window (Alt+F8)
            bool debugWas = BC.ConfigDebugModeEnabled.Value;
            BC.ConfigDebugModeEnabled.Value = true;
            yield return Frames(3);
            if (BC.AllowDebugActions)
            {
                UI.OpenDebugMenu();
                yield return Frames(10);
                Check(UI.DebugWindowVisible && !ExportHud.WindowOpen, "the Debug Mode settings window opens, alone", "open " + UI.DebugWindowVisible + ", export window open " + ExportHud.WindowOpen);
                yield return ShotUi("u-debug-window");
                ExportHud.Open();
                yield return Frames(6);
                Check(ExportHud.WindowOpen && !UI.DebugWindowVisible, "opening the export window closes the Debug Mode window (one window at a time)", "export open " + ExportHud.WindowOpen + ", debug open " + UI.DebugWindowVisible);
                ExportHud.Close();
                UI.CloseDebugMenu();
            }
            else Result("SKIP", "the Debug Mode settings window", "NOT ASSESSED: debug actions are not allowed on this world");
            BC.ConfigDebugModeEnabled.Value = debugWas;
            yield return Frames(4);
            // the whole world on the large map (the README's first picture)
            if (Minimap.instance != null)
            {
                // Nothing else on the screen: the status box is put away as the Hud Hotkey does, and the map is centred on the middle of the world.
                bool boxWas = ExportHud.StatusBoxShown;
                ExportHud.StatusBoxShown = false;
                Minimap.instance.ExploreAll();
                Minimap.instance.SetMapMode(Minimap.MapMode.Large);
                yield return Frames(5);
                AccessTools.Field(typeof(Minimap), "m_largeZoom")?.SetValue(Minimap.instance, Minimap.instance.m_maxZoom);
                AccessTools.Field(typeof(Minimap), "m_mapOffset")?.SetValue(Minimap.instance, -Player.m_localPlayer.transform.position);
                yield return new WaitForSecondsRealtime(2.5f);
                yield return ShotUi("u-map-whole-world");
                Minimap.instance.SetMapMode(Minimap.MapMode.Small);
                ExportHud.StatusBoxShown = boxWas;
                yield return Frames(10);
            }

            Result("SKIP", "Esc closes the window and only the window", "NOT ASSESSED: it needs a real key press (ZInput.GetKeyDown); the refusal of the pause menu is shown above");
            Result("SKIP", "a drag by any empty part moves it, and the spot is written once", "NOT ASSESSED: it needs a real mouse drag");
        }
    }
}
