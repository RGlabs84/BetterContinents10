// Added by Wubarrk on 2026-12-07 (Better Continents 0.12.0): the early claim on the snow paint's and the weather's ring questions. Engine-free: Mono.Cecil only.
// SPDX-License-Identifier: MIT
//
// WHY. Three places in the game ask "is this the Deep North / the Ashlands" with a position, and on a world that Expand World Size stretches the position must be divided by
// the stretch first:
//     TerrainComp.PaintCleared      WorldGenerator.IsDeepnorth(worldPos.x, worldPos.z)       snow is painted, and not cultivated, in the Deep North
//     EnvMan.UpdateEnvironment      WorldGenerator.IsAshlands(position.x, position.z)        the weather of the two poles
//     EnvMan.GetBiome               WorldGenerator.IsDeepnorth(position.x, position.y)       (the game passes the camera's HEIGHT here)
// Better Continents fixed them with Harmony transpilers (0.11.0). Expand World Size 1.47 took a copy of the fix, and two mods then rewrote the same calls: which one won, or
// whether the position was divided twice, depended on the order they patched in, and on a client that order is not the server's.
//
// WHAT. A preloader patcher runs before any plugin is loaded, so before any Harmony patch exists. This one points those calls at a small class it adds to the game's own
// assembly, in memory (no file of the game is written):
//
//     public static class BetterContinentsClaims
//     {
//       public const int Version = 1;
//       public const int Sites = ...;            // which call sites were taken: 1 PaintCleared, 2 UpdateEnvironment, 4 GetBiome
//       public static float Stretch;             // 0 or 1: ask as the game does. Anything else: ask at the position divided by it.
//       public static bool WeatherAsksZ;         // without a stretch: whether the weather's Deep North is asked at the camera's z (true) or, as the game does, its height
//       public static bool PaintIsDeepnorth(float x, float z);
//       public static bool WeatherIsAshlands(float x, float z);
//       public static bool WeatherIsDeepnorth(float x, float y, float z);
//     }
//
// With the two fields at rest every hook asks exactly what the game asked, so a game with the patcher and without the plugin behaves as the game. BetterContinents.dll sets the
// fields (PoleClaims.cs). A transpiler of another mod that looks for those calls in those methods finds none, in any load order and in any later version of that mod.
//
// SAFE. Every call site is looked at before anything is changed: a method that is not there, or that does not have exactly the calls expected in the shape expected (a game
// update), is left alone and said, and the plugin's own transpiler takes that site instead. A second run adds nothing. The switch 'Claim Pole Fixes Early' (BetterContinents.cfg,
// read as text at start-up) turns it off: the game's assembly is then not touched at all.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace BetterContinents.Compat
{
  public static class PoleClaimPatch
  {
    public const string GameAssembly = "assembly_valheim";
    public const string HookType = "BetterContinentsClaims";
    public const string SwitchName = "Claim Pole Fixes Early";
    public const int HookVersion = 1;
    public const int Paint = 1, UpdateEnvironment = 2, GetBiome = 4;

    /// <summary>The call sites taken by the last Apply that added the class (bits); 0 when none.</summary>
    public static int Claimed;

    private sealed class Site
    {
      public string Name = "";
      public int Bit;
      public MethodDefinition? Method;
      public Instruction? DeepCall, AshCall;
      public string? Refusal;
    }

    /// <summary>The claim on the game's assembly; one line for each thing done, or not done and why. Any other assembly: no lines.</summary>
    public static List<string> Apply(AssemblyDefinition assembly, bool enabled)
    {
      var lines = new List<string>();
      if (assembly.Name.Name != GameAssembly)
        return lines;
      const string what = "the early claim on the snow paint's and the weather's ring questions";
      var module = assembly.MainModule;
      if (module.GetType(HookType) != null)
      {
        lines.Add(what + ": the game's assembly has " + HookType + " already, nothing to do");
        return lines;
      }
      var generator = module.GetType("WorldGenerator");
      var isDeepnorth = generator?.Methods.FirstOrDefault(m => IsRingQuestion(m, "IsDeepnorth"));
      var isAshlands = generator?.Methods.FirstOrDefault(m => IsRingQuestion(m, "IsAshlands"));
      if (isDeepnorth == null || isAshlands == null)
      {
        lines.Add(what + ": WorldGenerator.IsDeepnorth(float, float) and IsAshlands(float, float) are not both in this game, left alone");
        return lines;
      }

      // Look first, change nothing.
      var sites = new[]
      {
        Look(module, "TerrainComp", "PaintCleared", Paint, isDeepnorth, null),
        Look(module, "EnvMan", "UpdateEnvironment", UpdateEnvironment, isDeepnorth, isAshlands),
        Look(module, "EnvMan", "GetBiome", GetBiome, isDeepnorth, isAshlands),
      };
      foreach (var site in sites)
        if (site.Refusal != null)
          lines.Add(site.Name + ": " + site.Refusal + ", left alone (Better Continents' own transpiler takes it instead)");
      var take = sites.Where(s => s.Refusal == null).ToList();
      if (take.Count == 0)
      {
        lines.Add(what + ": no call site has the shape expected, nothing claimed");
        return lines;
      }
      if (!enabled)
      {
        lines.Add(what + ": " + take.Count + " call site(s) could be claimed, but the switch '" + SwitchName + "' is off");
        return lines;
      }

      // The class, its two fields and its three hooks.
      var type = new TypeDefinition("", HookType, TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit | TypeAttributes.Class, module.TypeSystem.Object);
      var stretch = new FieldDefinition("Stretch", FieldAttributes.Public | FieldAttributes.Static, module.TypeSystem.Single);
      var asksZ = new FieldDefinition("WeatherAsksZ", FieldAttributes.Public | FieldAttributes.Static, module.TypeSystem.Boolean);
      type.Fields.Add(new FieldDefinition("Version", FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal | FieldAttributes.HasDefault, module.TypeSystem.Int32) { Constant = HookVersion });
      type.Fields.Add(stretch);
      type.Fields.Add(asksZ);
      var paintHook = Hook(module, "PaintIsDeepnorth", 2, stretch, null, isDeepnorth);
      var ashHook = Hook(module, "WeatherIsAshlands", 2, stretch, null, isAshlands);
      var deepHook = Hook(module, "WeatherIsDeepnorth", 3, stretch, asksZ, isDeepnorth);
      type.Methods.Add(paintHook);
      type.Methods.Add(ashHook);
      type.Methods.Add(deepHook);
      module.Types.Add(type);

      // The call sites.
      int claimed = 0;
      foreach (var site in take)
      {
        var body = site.Method!.Body;
        if (site.AshCall == null)
        {
          // TerrainComp.PaintCleared: the same two arguments, another callee. Nothing moves.
          site.DeepCall!.Operand = paintHook;
        }
        else
        {
          // EnvMan: IsAshlands(x, z) keeps its arguments; IsDeepnorth(x, y) gets the camera's z as a third (the load of the same local, and its field z).
          LongBranches(body);
          var il = body.GetILProcessor();
          var loadLocal = site.DeepCall!.Previous.Previous;
          var loadY = site.DeepCall.Previous;
          var y = (FieldReference)loadY.Operand;
          il.InsertBefore(site.DeepCall, CloneLoad(loadLocal));
          il.InsertBefore(site.DeepCall, Instruction.Create(OpCodes.Ldfld, new FieldReference("z", y.FieldType, y.DeclaringType)));
          site.DeepCall.Operand = deepHook;
          site.AshCall.Operand = ashHook;
        }
        claimed |= site.Bit;
        lines.Add(site.Name + ": claimed" + (site.AshCall == null ? " (its IsDeepnorth call asks " + HookType + ".PaintIsDeepnorth)" : " (its IsAshlands and IsDeepnorth calls ask " + HookType + ".WeatherIsAshlands and WeatherIsDeepnorth)"));
      }
      type.Fields.Add(new FieldDefinition("Sites", FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal | FieldAttributes.HasDefault, module.TypeSystem.Int32) { Constant = claimed });
      Claimed = claimed;
      lines.Add(what + ": " + HookType + " added to the game's assembly in memory, " + take.Count + " of " + sites.Length + " call sites claimed; at rest it asks what the game asks");
      return lines;
    }

    private static bool IsRingQuestion(MethodDefinition m, string name) =>
      m.Name == name && m.IsStatic && m.Parameters.Count == 2 && m.Parameters.All(p => p.ParameterType.FullName == "System.Single") && m.ReturnType.FullName == "System.Boolean";

    // One call site: the method, and its calls of the two ring questions, when they are exactly as expected.
    private static Site Look(ModuleDefinition module, string typeName, string methodName, int bit, MethodDefinition isDeepnorth, MethodDefinition? isAshlands)
    {
      var site = new Site { Name = typeName + "." + methodName, Bit = bit };
      var candidates = module.GetType(typeName)?.Methods.Where(m => m.Name == methodName && m.HasBody).ToList();
      if (candidates == null || candidates.Count != 1)
      {
        site.Refusal = candidates == null ? "the type is not in this game" : candidates.Count + " methods of that name";
        return site;
      }
      site.Method = candidates[0];
      var code = site.Method.Body.Instructions;
      var deep = code.Where(i => Calls(i, isDeepnorth)).ToList();
      var ash = isAshlands == null ? new List<Instruction>() : code.Where(i => Calls(i, isAshlands)).ToList();
      if (deep.Count != 1 || (isAshlands != null && ash.Count != 1))
      {
        site.Refusal = deep.Count + " call(s) of IsDeepnorth" + (isAshlands != null ? " and " + ash.Count + " of IsAshlands" : "") + " where one" + (isAshlands != null ? " of each" : "") + " is expected";
        return site;
      }
      site.DeepCall = deep[0];
      if (isAshlands == null)
        return site;
      site.AshCall = ash[0];
      // IsDeepnorth(position.x, position.y): `ldloc v; ldfld y; call`. The local is loaded again for z, so it must be a plain load of a local.
      var loadY = site.DeepCall.Previous;
      var loadLocal = loadY?.Previous;
      bool isY = loadY != null && loadY.OpCode == OpCodes.Ldfld && loadY.Operand is FieldReference f && f.Name == "y" && f.DeclaringType.FullName == "UnityEngine.Vector3";
      if (!isY || loadLocal == null || !IsLoadLocal(loadLocal))
        site.Refusal = "its IsDeepnorth call is not IsDeepnorth(local.x, local.y) as in the game this was written for";
      return site;
    }

    private static bool Calls(Instruction i, MethodDefinition method) =>
      (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference r && r.Name == method.Name && r.Parameters.Count == method.Parameters.Count
      && r.DeclaringType.FullName == method.DeclaringType.FullName && r.Parameters.All(p => p.ParameterType.FullName == "System.Single");

    private static bool IsLoadLocal(Instruction i) =>
      i.OpCode == OpCodes.Ldloc_0 || i.OpCode == OpCodes.Ldloc_1 || i.OpCode == OpCodes.Ldloc_2 || i.OpCode == OpCodes.Ldloc_3 || i.OpCode == OpCodes.Ldloc_S || i.OpCode == OpCodes.Ldloc;

    private static Instruction CloneLoad(Instruction i) =>
      i.Operand is VariableDefinition v ? Instruction.Create(i.OpCode, v) : Instruction.Create(i.OpCode);

    // bool Hook(float x, float z)               { float s = Stretch; if (s > 0 && s != 1) return question(x / s, z / s); return question(x, z); }
    // bool Hook(float x, float y, float z)      { float s = Stretch; if (s > 0 && s != 1) return question(x / s, z / s); return question(x, WeatherAsksZ ? z : y); }
    private static MethodDefinition Hook(ModuleDefinition module, string name, int arguments, FieldDefinition stretch, FieldDefinition? asksZ, MethodDefinition question)
    {
      var method = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, module.TypeSystem.Boolean);
      method.Parameters.Add(new ParameterDefinition("x", ParameterAttributes.None, module.TypeSystem.Single));
      if (arguments == 3)
        method.Parameters.Add(new ParameterDefinition("y", ParameterAttributes.None, module.TypeSystem.Single));
      method.Parameters.Add(new ParameterDefinition("z", ParameterAttributes.None, module.TypeSystem.Single));
      var body = method.Body;
      body.InitLocals = true;
      var s = new VariableDefinition(module.TypeSystem.Single);
      body.Variables.Add(s);
      var il = body.GetILProcessor();
      var loadZ = arguments == 3 ? OpCodes.Ldarg_2 : OpCodes.Ldarg_1;
      var plain = il.Create(OpCodes.Ldarg_0);
      il.Emit(OpCodes.Ldsfld, stretch);
      il.Emit(OpCodes.Stloc, s);
      il.Emit(OpCodes.Ldloc, s);
      il.Emit(OpCodes.Ldc_R4, 0f);
      il.Emit(OpCodes.Ble_Un, plain);          // not above 0 (or not a number): as the game asks
      il.Emit(OpCodes.Ldloc, s);
      il.Emit(OpCodes.Ldc_R4, 1f);
      il.Emit(OpCodes.Beq, plain);             // 1: as the game asks
      il.Emit(OpCodes.Ldarg_0);
      il.Emit(OpCodes.Ldloc, s);
      il.Emit(OpCodes.Div);
      il.Emit(loadZ);
      il.Emit(OpCodes.Ldloc, s);
      il.Emit(OpCodes.Div);
      il.Emit(OpCodes.Call, question);
      il.Emit(OpCodes.Ret);
      il.Append(plain);                        // ldarg.0 (x)
      if (asksZ == null)
      {
        il.Emit(loadZ);
      }
      else
      {
        var useZ = il.Create(OpCodes.Ldarg_2);
        var call = il.Create(OpCodes.Call, question);
        il.Emit(OpCodes.Ldsfld, asksZ);
        il.Emit(OpCodes.Brtrue, useZ);
        il.Emit(OpCodes.Ldarg_1);              // the camera's height, as the game passes it
        il.Emit(OpCodes.Br, call);
        il.Append(useZ);
        il.Append(call);
        il.Emit(OpCodes.Ret);
        return method;
      }
      il.Emit(OpCodes.Call, question);
      il.Emit(OpCodes.Ret);
      return method;
    }

    // Two instructions are added to a method the compiler wrote with short branches where they fit: every short branch becomes its long form, which always fits.
    private static void LongBranches(MethodBody body)
    {
      foreach (var i in body.Instructions)
      {
        if (i.OpCode.OperandType != OperandType.ShortInlineBrTarget)
          continue;
        var code = i.OpCode.Code;
        i.OpCode =
          code == Code.Br_S ? OpCodes.Br : code == Code.Brfalse_S ? OpCodes.Brfalse : code == Code.Brtrue_S ? OpCodes.Brtrue :
          code == Code.Beq_S ? OpCodes.Beq : code == Code.Bge_S ? OpCodes.Bge : code == Code.Bgt_S ? OpCodes.Bgt : code == Code.Ble_S ? OpCodes.Ble : code == Code.Blt_S ? OpCodes.Blt :
          code == Code.Bne_Un_S ? OpCodes.Bne_Un : code == Code.Bge_Un_S ? OpCodes.Bge_Un : code == Code.Bgt_Un_S ? OpCodes.Bgt_Un : code == Code.Ble_Un_S ? OpCodes.Ble_Un :
          code == Code.Blt_Un_S ? OpCodes.Blt_Un : code == Code.Leave_S ? OpCodes.Leave : i.OpCode;
      }
    }

    /// <summary>The value of the switch in the text of BetterContinents.cfg: on unless a line `Claim Pole Fixes Early = false` is there (the file may not exist yet).</summary>
    public static bool SwitchOn(string? cfgText) => CompatShims.SwitchOn(cfgText, SwitchName);
  }
}
