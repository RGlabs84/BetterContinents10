// Modified by Wubarrk on 2026-09-22 for Valheim 1.0.15 support (0.8.0) and alt-biome planting (0.8.1), and on 2026-10-06 for 16k worlds (0.10.3), and on 2026-10-07 for baked placements (0.10.4), and on 2026-12-07 for the studio's 9L localization (0.12.0).

using HarmonyLib;
using TMPro;

namespace BetterContinents;

public partial class BetterContinents
{
    [HarmonyPatch(typeof(FejdStartup))]
    private class FejdStartupPatch
    {
        // 1.0.15: FejdStartup.m_connectionFailedError is TMPro.TMP_Text (was UnityEngine.UI.Text).
        // Harmony's ___field injection requires the parameter type to match the actual field type,
        // so keeping this as UnityEngine.UI.Text would make the patch fail at apply/JIT time.
        [HarmonyPostfix, HarmonyPatch("ShowConnectError")]
        private static void ShowConnectErrorPrefix(TMP_Text ___m_connectionFailedError)
        {
            if (LastConnectionError != null)
            {
                // The text is kept in English (the log has it so); the screen has it in the player's language when a bc_msg_ key knows it.
                ___m_connectionFailedError.text = BcText.Shown(LastConnectionError);
                LastConnectionError = null;
            }
        }
        [HarmonyPrefix, HarmonyPatch("Awake")]
        static void AwakePrefix(FejdStartup __instance)
        {
            // Unpatching everything on main menu means other patches don't have to check for main menu.
            Settings.EnabledForThisWorld = false;
            PoleFixes.InWorld = false;
            // The last world's baked layer goes with it (and what draws and patches for it).
            BakedLayerStore.Set(null, null);
            // The alt-biome map pins and the server's placement belong to the world that was just left.
            AltBiomeReport.ForgetPins();
            AltBiomeControl.ResetServerAssignment();
            AltBiomeControl.ServerPeer = null;
            // What the last world's save made of the sectors goes with the world.
            WorldSectors.SessionStarts(hosted: false);
            DynamicPatch();
        }
        private static readonly Presets presets = new();

        [HarmonyPostfix, HarmonyPatch("Start")]
        static void StartPostfix(FejdStartup __instance)
        {
            Log("Start postfix");
            presets.InitUI(__instance);
        }
        [HarmonyPrefix, HarmonyPatch("OnNewWorldDone")]
        static bool OnNewWorldDonePrefix(FejdStartup __instance, bool forceLocal)
        {
            // A preset to read is read first, without stopping the game, and this runs again when it is ready (NewWorldBuild).
            if (!NewWorldBuild.RunsNow(__instance, forceLocal))
                return false;
            // Indicator to SaveWorldMetaDataPostfix that it should save a new BC config file using the 
            // selected preset, rather than saving the active worlds settings.
            WorldPatch.bWorldBeingCreated = true;
            Log($"[Saving] Setting the bWorldBeingCreated flag");
            return true;
        }

        [HarmonyPostfix, HarmonyPatch("OnNewWorldDone")]
        private static void OnNewWorldDonePostfix(bool __runOriginal)
        {
            // Clear the flag again, ready for normal save operations 
            WorldPatch.bWorldBeingCreated = false;
            if (__runOriginal)
                Log($"[Saving] Clearing the bWorldBeingCreated flag again");
        }
    }
}
