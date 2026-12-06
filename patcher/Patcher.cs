// Added by Wubarrk on 2026-11-25 for Valheim 1.0.30 (Better Continents 0.11.0): the BepInEx PRELOADER PATCHER. It lives in BepInEx/patchers/BetterContinents.Compat.dll, next to
// SPDX-License-Identifier: MIT
// plugins/BetterContinents.dll. The preloader hands it the game's SoftReferenceableAssets and assembly_utils as Cecil definitions before any mod loads; CompatShims gives them the two
// members 1.0.30 removed, in memory. Only Mono.Cecil and the BepInEx API are used (the preloader can load nothing else).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

namespace BetterContinents.Compat
{
  public static class CompatPatcher
  {
    public static IEnumerable<string> TargetDLLs { get; } = new[] { "SoftReferenceableAssets.dll", "assembly_utils.dll" };

    private static readonly ManualLogSource Log = Logger.CreateLogSource("BetterContinents.Compat");
    private static bool enabled = true;
    private static bool failed;
    private static int added;

    /// <summary>What happened, for BetterContinents.dll's own log line (read by reflection): "off", "added N", "not needed", "failed: ...".</summary>
    public static string Status = "not run";

    public static void Initialize()
    {
      try
      {
        var cfg = Path.Combine(Paths.ConfigPath, "BetterContinents.cfg");
        enabled = CompatShims.SwitchOn(File.Exists(cfg) ? File.ReadAllText(cfg) : null);
        if (!enabled) Log.LogInfo("Better Continents: '" + CompatShims.SwitchName + "' is off: the game's assemblies stay as they are.");
      }
      catch (Exception e)
      {
        enabled = true;
        Log.LogWarning("Better Continents: could not read the compatibility switch (" + e.GetType().Name + ": " + e.Message + "); it stays on.");
      }
    }

    public static void Patch(AssemblyDefinition assembly)
    {
      if (failed) return;
      try
      {
        foreach (var line in CompatShims.Apply(assembly, enabled))
        {
          Log.LogInfo("Better Continents: " + line);
          if (line.Contains(" added")) added++;
        }
        Status = !enabled ? "off" : added > 0 ? "added " + added : "not needed";
      }
      catch (Exception e)
      {
        failed = true;
        Status = "failed: " + e.GetType().Name + ": " + e.Message;
        Log.LogWarning("Better Continents: the compatibility shims for Valheim 1.0.30 failed (" + e.GetType().Name + ": " + e.Message + "); nothing was added.");
      }
    }

    /// <summary>After every patcher: which mods call a removed member (one line each), so a log says what the shims are for.</summary>
    public static void Finish()
    {
      if (!enabled || failed || added == 0) return;
      try
      {
        foreach (var path in Directory.GetFiles(Paths.PluginPath, "*.dll", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
        {
          ModuleDefinition? module = null;
          try { module = ModuleDefinition.ReadModule(path); } catch (Exception) { continue; }
          using (module)
          {
            var users = new HashSet<string>();
            int sites = 0;
            foreach (var type in module.GetTypes())
              foreach (var method in type.Methods)
              {
                if (!method.HasBody) continue;
                bool uses = false;
                foreach (var ins in method.Body.Instructions)
                  if (ins.Operand is MethodReference r && r.DeclaringType != null && !(r.DeclaringType is ArrayType)
                      && ((r.Name == "get_Name" && r.DeclaringType.Name == "SoftReference`1") || (r.Name == "SetValue" && r.DeclaringType.Name == "BinarySearchDictionary`2")))
                  {
                    sites++; uses = true;
                  }
                if (uses) users.Add(type.FullName + "::" + method.Name);
              }
            if (sites > 0)
              Log.LogInfo("Better Continents: " + module.Assembly.Name.Name + " " + module.Assembly.Name.Version + " (" + Path.GetFileName(Path.GetDirectoryName(path)) + ") calls the removed members at "
                          + sites + " call site(s) in " + users.Count + " method(s): the shims make them run on Valheim 1.0.30.");
          }
        }
      }
      catch (Exception e)
      {
        Log.LogWarning("Better Continents: could not list the mods that use the shims (" + e.GetType().Name + ": " + e.Message + "); the shims themselves are in.");
      }
    }
  }
}
