// Added by Wubarrk on 2026-11-25 for Valheim 1.0.30 (0.11.0): says in the log what the preloader patcher (patchers/BetterContinents.Compat.dll) did.
// SPDX-License-Identifier: MIT

using System;
using System.Linq;
using System.Reflection;

namespace BetterContinents;

// The patcher runs before any plugin and logs its own lines (one per shim, one per mod that uses them). This is the plugin's one summary line: whether the patcher is installed and what it
// reported (read by reflection: the plugin does not reference it, and the patcher is optional).
internal static class ModCompat130
{
  internal static string State = "not checked";

  internal static void Run()
  {
    try
    {
      var patcher = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BetterContinents.Compat");
      var field = patcher?.GetType("BetterContinents.Compat.CompatPatcher")?.GetField("Status", BindingFlags.Public | BindingFlags.Static);
      if (field == null)
      {
        State = "the preloader patcher is not installed (BepInEx/patchers/BetterContinents.Compat.dll)";
        BetterContinents.Log("Mod compatibility for Valheim 1.0.30: " + State + "; mods built for 1.0.21 that call SoftReference.Name or BinarySearchDictionary.SetValue fail on 1.0.30 without it.");
        return;
      }
      State = (string?)field.GetValue(null) ?? "no status";
      BetterContinents.Log("Mod compatibility for Valheim 1.0.30: the preloader patcher reports '" + State + "' (its own lines are earlier in this log).");
      // 0.12.0: the early claim on the pole fixes' call sites (PoleClaims reads the hook itself; this is the patcher's own word).
      var claim = patcher?.GetType("BetterContinents.Compat.CompatPatcher")?.GetField("ClaimStatus", BindingFlags.Public | BindingFlags.Static);
      BetterContinents.Log(claim == null
        ? "Pole fixes: this preloader patcher is older than 0.12.0 and makes no early claim; Better Continents claims the snow paint's and the weather's ring questions with Harmony (its transpilers run first)."
        : "Pole fixes: the preloader patcher reports '" + ((string?)claim.GetValue(null) ?? "no status") + "' for the early claim; the plugin finds " + CountBits(PoleClaims.Sites) + " of 3 call sites claimed in the game's assembly.");
    }
    catch (Exception e)
    {
      State = "could not read the patcher's state: " + e.Message;
    }
  }

  private static int CountBits(int v) => (v & 1) + ((v >> 1) & 1) + ((v >> 2) & 1);
}
