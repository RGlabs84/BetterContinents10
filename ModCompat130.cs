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
    }
    catch (Exception e)
    {
      State = "could not read the patcher's state: " + e.Message;
    }
  }
}
