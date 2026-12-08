// Added by Wubarrk on 2026-11-25 for Valheim 1.0.30 (Better Continents 0.11.0): the engine-free part of the preloader patcher.
// SPDX-License-Identifier: MIT
//
// Valheim 1.0.30 removed two members that mods built for 1.0.21 call:
//     SoftReferenceableAssets.SoftReference<T>.Name            (a property; the new one is `name`)
//     BinarySearchDictionary<TKey,TValue>.SetValue(key, value) (add or update; the new API has the indexer and SetValueByIndex)
// On Mono a method whose body names a missing member does not fail at the call: the WHOLE method throws MissingMethodException when it is first JIT-compiled, and no hook can repair
// it after the fact (MonoMod and Harmony both need the original compiled). The only repair that works is to give the game's assembly the members back BEFORE any mod is loaded.
// This does that, in memory (the patcher edits the assembly BepInEx has read; no file of the game is ever written), and only for a member that is MISSING: the game or a mod that no
// longer needs them (a fixed game, an updated mod) is not touched, and nothing here tests a version number.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace BetterContinents.Compat
{
  public static class CompatShims
  {
    public const string SoftReferenceAssembly = "SoftReferenceableAssets";
    public const string UtilsAssembly = "assembly_utils";

    /// <summary>The shims `assembly` needs and can take, added; one line for each (what was done, or why not). An exception inside leaves the assembly exactly as it was.</summary>
    public static List<string> Apply(AssemblyDefinition assembly, bool enabled)
    {
      var lines = new List<string>();
      string name = assembly.Name.Name;
      if (name == SoftReferenceAssembly) lines.Add(SoftReferenceName(assembly, enabled));
      else if (name == UtilsAssembly) lines.Add(BinarySearchSetValue(assembly, enabled));
      return lines;
    }

    // ---- SoftReference<T>.get_Name -> get_name -------------------------------------------------------------------------------------------------------------------------

    private static string SoftReferenceName(AssemblyDefinition assembly, bool enabled)
    {
      const string what = "SoftReference<T>.Name (renamed `name` in 1.0.30)";
      var type = assembly.MainModule.GetType("SoftReferenceableAssets.SoftReference`1");
      if (type == null) return what + ": not in this assembly, nothing to do";
      if (type.Methods.Any(m => m.Name == "get_Name" && !m.HasParameters)) return what + ": the game still has it, not needed";
      var lower = type.Methods.FirstOrDefault(m => m.Name == "get_name" && !m.HasParameters && !m.IsStatic);
      if (lower == null) return what + ": the game has neither `Name` nor `name`, left alone";
      if (!enabled) return what + ": missing, but the compatibility switch is off";
      // public string get_Name() => this.get_name();   (a SoftReference<T> is a struct: `this` is a managed pointer, and the call is on the type's own open generic instance)
      var shim = new MethodDefinition("get_Name", lower.Attributes, lower.ReturnType);
      var il = shim.Body.GetILProcessor();
      il.Emit(OpCodes.Ldarg_0);
      il.Emit(OpCodes.Call, Inst(lower, type));
      il.Emit(OpCodes.Ret);
      type.Methods.Add(shim);
      var property = type.Properties.FirstOrDefault(p => p.Name == "name");
      // The property `Name` is not needed (callers use the getter by name); a reflection user looking for the property is not a case of the scan.
      return what + ": get_Name added (forwards to get_name)";
    }

    // ---- BinarySearchDictionary<TKey,TValue>.SetValue ------------------------------------------------------------------------------------------------------------------

    private static string BinarySearchSetValue(AssemblyDefinition assembly, bool enabled)
    {
      const string what = "BinarySearchDictionary<K,V>.SetValue (removed in 1.0.30)";
      var type = assembly.MainModule.GetType("BinarySearchDictionary`2");
      if (type == null) return what + ": not in this assembly, nothing to do";
      if (type.Methods.Any(m => m.Name == "SetValue" && m.Parameters.Count == 2)) return what + ": the game still has it, not needed";
      var find = type.Methods.FirstOrDefault(m => m.Name == "BinaryFindKeyIndex" && m.Parameters.Count == 2 && !m.IsStatic);
      var getByIndex = type.Methods.FirstOrDefault(m => m.Name == "GetValueByIndex" && m.Parameters.Count == 1);
      var setByIndex = type.Methods.FirstOrDefault(m => m.Name == "SetValueByIndex" && m.Parameters.Count == 2);
      var add = type.Methods.FirstOrDefault(m => m.Name == "Add" && m.Parameters.Count == 2);
      if (find == null || getByIndex == null || setByIndex == null || add == null) return what + ": the members it is built from (BinaryFindKeyIndex, GetValueByIndex, SetValueByIndex, Add) are not all there, left alone";
      if (type.GenericParameters.Count != 2) return what + ": not a two-parameter generic, left alone";
      if (!enabled) return what + ": missing, but the compatibility switch is off";
      var boolType = assembly.MainModule.TypeSystem.Boolean;
      var intType = assembly.MainModule.TypeSystem.Int32;
      var objectType = assembly.MainModule.TypeSystem.Object;
      var tKey = type.GenericParameters[0];
      var tValue = type.GenericParameters[1];
      // public bool SetValue(TKey key, TValue value)
      //   { int i = BinaryFindKeyIndex(key, out bool exact);
      //     if (exact) { if (object.Equals(GetValueByIndex(i), value)) return false; SetValueByIndex(i, value); return true; }
      //     Add(key, value); return true; }
      // The 1.0.21 body did the same by hand over its two arrays (false only when the key was there with an equal value).
      var shim = new MethodDefinition("SetValue", MethodAttributes.Public | MethodAttributes.HideBySig, boolType);
      shim.Parameters.Add(new ParameterDefinition("key", ParameterAttributes.None, tKey));
      shim.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, tValue));
      shim.Body.InitLocals = true;
      var exact = new VariableDefinition(boolType);
      var index = new VariableDefinition(intType);
      shim.Body.Variables.Add(exact);
      shim.Body.Variables.Add(index);
      var il = shim.Body.GetILProcessor();
      var addLabel = il.Create(OpCodes.Ldarg_0);
      var setLabel = il.Create(OpCodes.Ldarg_0);
      il.Emit(OpCodes.Ldarg_0);
      il.Emit(OpCodes.Ldarg_1);
      il.Emit(OpCodes.Ldloca, exact);
      il.Emit(OpCodes.Call, Inst(find, type));
      il.Emit(OpCodes.Stloc, index);
      il.Emit(OpCodes.Ldloc, exact);
      il.Emit(OpCodes.Brfalse, addLabel);
      il.Emit(OpCodes.Ldarg_0);
      il.Emit(OpCodes.Ldloc, index);
      il.Emit(OpCodes.Call, Inst(getByIndex, type));
      il.Emit(OpCodes.Box, tValue);
      il.Emit(OpCodes.Ldarg_2);
      il.Emit(OpCodes.Box, tValue);
      il.Emit(OpCodes.Call, assembly.MainModule.ImportReference(typeof(object).GetMethod("Equals", new[] { typeof(object), typeof(object) })));
      il.Emit(OpCodes.Brfalse, setLabel);
      il.Emit(OpCodes.Ldc_I4_0);
      il.Emit(OpCodes.Ret);
      il.Append(setLabel);                       // ldarg.0
      il.Emit(OpCodes.Ldloc, index);
      il.Emit(OpCodes.Ldarg_2);
      il.Emit(OpCodes.Call, Inst(setByIndex, type));
      il.Emit(OpCodes.Ldc_I4_1);
      il.Emit(OpCodes.Ret);
      il.Append(addLabel);                       // ldarg.0
      il.Emit(OpCodes.Ldarg_1);
      il.Emit(OpCodes.Ldarg_2);
      il.Emit(OpCodes.Call, Inst(add, type));
      il.Emit(OpCodes.Ldc_I4_1);
      il.Emit(OpCodes.Ret);
      type.Methods.Add(shim);
      return what + ": SetValue added (add or update; false only when the key exists with an equal value)";
    }

    // A reference to `method` of `type` as it is seen from inside `type`: declared on the type instantiated with its own generic parameters.
    private static MethodReference Inst(MethodDefinition method, TypeDefinition type)
    {
      if (!type.HasGenericParameters) return method;
      var self = new GenericInstanceType(type);
      foreach (var p in type.GenericParameters) self.GenericArguments.Add(p);
      var reference = new MethodReference(method.Name, method.ReturnType, self)
      {
        HasThis = method.HasThis,
        ExplicitThis = method.ExplicitThis,
        CallingConvention = method.CallingConvention,
      };
      foreach (var p in method.Parameters) reference.Parameters.Add(new ParameterDefinition(p.ParameterType));
      foreach (var g in method.GenericParameters) reference.GenericParameters.Add(new GenericParameter(g.Name, reference));
      return reference;
    }

    // ---- the switch, in BepInEx/config/BetterContinents.cfg, by plain text -------------------------------------------------------------------------------------------------

    public const string SwitchName = "Mod Compatibility For Valheim 1.0.30";

    /// <summary>The value of the switch in the text of BetterContinents.cfg: on unless a line `Mod Compatibility For Valheim 1.0.30 = false` is there (the file may not exist yet).</summary>
    public static bool SwitchOn(string? cfgText) => SwitchOn(cfgText, SwitchName);

    /// <summary>The same for any switch of that file by its name (0.12.0: 'Claim Pole Fixes Early').</summary>
    public static bool SwitchOn(string? cfgText, string switchName)
    {
      if (string.IsNullOrEmpty(cfgText)) return true;
      foreach (var raw in cfgText!.Split('\n'))
      {
        var line = raw.Trim();
        if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith(";", StringComparison.Ordinal) || !line.StartsWith(switchName, StringComparison.OrdinalIgnoreCase)) continue;
        int eq = line.IndexOf('=');
        if (eq < 0) continue;
        return !string.Equals(line.Substring(eq + 1).Trim(), "false", StringComparison.OrdinalIgnoreCase);
      }
      return true;
    }
  }
}
