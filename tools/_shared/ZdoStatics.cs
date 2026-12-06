// Added by Wubarrk on 2026-11-25 for Valheim 1.0.30: the offline tests that make ZDOs.
// SPDX-License-Identifier: MIT
//
// Valheim 1.0.30's ZDO has a static field  c_quaternionIdentity = Quaternion.identity.eulerAngles ,  which is an engine call: its type initializer throws a SecurityException ("ECall methods must be
// packaged into a system module") outside the engine, and every test that touched a ZDO (sector-tests, placement-tests) died on it. Quaternion.identity.eulerAngles is (0, 0, 0), so the
// harness replaces that one call in the type initializer with Vector3.zero (a Harmony transpiler; nothing else in ZDO's initializer changes). If the call is not where this expects it,
// it says so and the tests that need a ZDO fail loudly: nothing passes silently.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

internal static class ZdoStatics
{
  /// <summary>Patches ZDO's type initializer before anything runs it. Returns the line to print.</summary>
  public static string Apply()
  {
    try
    {
      var cctor = typeof(ZDO).TypeInitializer;
      if (cctor == null) return "ZDO has no static constructor in this game version: nothing to stub.";
      var harmony = new Harmony("tests.zdo-statics");
      harmony.Patch(cctor, transpiler: new HarmonyMethod(typeof(ZdoStatics).GetMethod(nameof(Transpile), BindingFlags.Static | BindingFlags.NonPublic)));
      return "ZDO's static constructor is stubbed for the offline tests: Quaternion.identity.eulerAngles (an engine call in Valheim 1.0.30) is Vector3.zero.";
    }
    catch (Exception e)
    {
      return "NOT ASSESSED: ZDO's static constructor could not be stubbed (" + e.GetType().Name + ": " + e.Message + "); the tests that make a ZDO will fail.";
    }
  }

  private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
  {
    var getter = typeof(Quaternion).GetProperty(nameof(Quaternion.eulerAngles))!.GetGetMethod()!;
    var zero = typeof(Vector3).GetProperty(nameof(Vector3.zero))!.GetGetMethod()!;
    foreach (var instruction in instructions)
    {
      if (instruction.Calls(getter))
      {
        yield return new CodeInstruction(OpCodes.Pop) { labels = instruction.labels };   // the Quaternion's address the instance call took
        yield return new CodeInstruction(OpCodes.Call, zero);
      }
      else
        yield return instruction;
    }
  }
}
