// Added by Wubarrk on 2026-11-24 for the folded biome upgrade core (0.11.0). Replaces the standalone plugin's Plugin.cs.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BiomeUpgrade.Game
{
    /// <summary>The core's version and wire protocol. Protocol 3 added the client hello that the join gate reads; compare it with &gt;=, never ==.</summary>
    internal static class UpgradeCoreBuild
    {
        public const string Version = "0.1.3-bc";
        public const int Protocol = 3;
    }

    /// <summary>
    /// Marks a class of core patches. It is NOT a Harmony attribute on purpose: Better Continents calls PatchAll() on its own assembly, which would apply every
    /// [HarmonyPatch] class the core carries, whatever the core decides. The core applies these by hand, once, from its own Harmony instance (UpgradeCore.PatchClass).
    /// Target: (type, method name, optional parameter types), or a static TargetMethod() on the class.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class CorePatchAttribute : Attribute
    {
        public readonly Type Type; public readonly string Method; public readonly Type[] Args;
        public CorePatchAttribute() { }
        public CorePatchAttribute(Type type, string method, params Type[] args) { Type = type; Method = method; Args = args != null && args.Length > 0 ? args : null; }
    }

    internal static class UpgradeLog
    {
        // BepInEx's log once the core has started; before that (and in the offline tests) Unity's.
        internal static void Info(string s) { if (UpgradeCore.Log != null) UpgradeCore.Log.LogInfo(s); else UnityEngine.Debug.Log(s); }
        internal static void Warn(string s) { if (UpgradeCore.Log != null) UpgradeCore.Log.LogWarning(s); else UnityEngine.Debug.LogWarning(s); }
        internal static void Error(string s) { if (UpgradeCore.Log != null) UpgradeCore.Log.LogError(s); else UnityEngine.Debug.LogError(s); }
        internal static void Debug(string s) { if (UpgradeCore.Verbose != null && UpgradeCore.Verbose.Value) Info("[verbose] " + s); }
    }

    /// <summary>
    /// The upgrade core, started by Better Continents' Awake (no plugin of its own, no GUID of its own, so nobody can declare a dependency on it and no cycle can form).
    /// One Harmony instance ("wubarrk.biomeupgrade.core"); the patches are applied by hand and every class is in the list below.
    /// </summary>
    internal static class UpgradeCore
    {
        public const string HarmonyId = "wubarrk.biomeupgrade.core";
        public const string StandaloneId = "wubarrk.biomeupgrade";
        public const string StandaloneDomainKey = "wubarrk.biomeupgrade.loaded";

        internal static ManualLogSource Log;
        internal static Harmony Harmony;
        /// <summary>True once the core's patches are applied.</summary>
        internal static bool Active;
        /// <summary>Set by Better Continents' schema ("Verbose Log").</summary>
        internal static ConfigEntry<bool> Verbose;
        /// <summary>One line, for the log and 'biomeupgrade status': how the core started.</summary>
        internal static string StartNote = "not started";

        /// <summary>Every class of core patches. A test checks that no class with a CorePatch attribute is missing.</summary>
        internal static readonly Type[] PatchClasses =
        {
            typeof(RelabelPatches), typeof(PregeneratePatches), typeof(LifecyclePatches), typeof(ZNetAwakePatch), typeof(SaveKeyLoadPatch), typeof(SaveKeyPatches),
            typeof(SyncRegisterPatch), typeof(SyncSendPatch), typeof(CommandPatches), typeof(GridPointsPatch), typeof(GridSectorsPatch), typeof(JoinGatePatch),
        };

        public static void Start(ManualLogSource log)
        {
            Log = log;
            try
            {
                if (Active) return;
                var other = AppDomain.CurrentDomain.GetData(StandaloneDomainKey);
                if (other != null && !(other is string s && s.StartsWith("BetterContinents", StringComparison.Ordinal)))
                {
                    // The standalone BiomeUpgrade.dll of 0.1.x loaded first and holds patches on the same methods. Better Continents is the one owner of the core now: take the standalone's
                    // patches off (its own Harmony id, nothing else) rather than relabel twice, and say so once.
                    int removed = 0;
                    try { var old = new Harmony(StandaloneId); removed = Harmony.GetAllPatchedMethods().Count(m => Harmony.GetPatchInfo(m)?.Owners.Contains(StandaloneId) == true); old.UnpatchSelf(); }
                    catch (Exception e) { log.LogWarning("BiomeUpgrade: could not take the standalone BiomeUpgrade.dll's patches off: " + e.Message); }
                    log.LogWarning("BiomeUpgrade: a standalone BiomeUpgrade.dll (" + other + ") is also installed. Better Continents carries the upgrade core itself now, so its patches were taken off (" + removed + " methods) and this copy is the owner. Delete BiomeUpgrade.dll from the plugins folder.");
                }
                AppDomain.CurrentDomain.SetData(StandaloneDomainKey, "BetterContinents " + UpgradeCoreBuild.Version);
                ModBridge.EnsureBound();
                Harmony = new Harmony(HarmonyId);
                Runtime.RegisterHost(new DefaultHost());
                foreach (var t in PatchClasses) PatchClass(Harmony, t);
                UpgradeCommand.Register();
                SelfCheck.Run();
                Active = true;
                StartNote = "started";
            }
            catch (Exception e)
            {
                StartNote = "failed: " + e.Message;
                log.LogError("BiomeUpgrade core failed to start, staying inert: " + e);
            }
        }

        /// <summary>After every plugin's Awake (EWD and EWS are loaded by then): one line that says what the core found.</summary>
        public static void Announce()
        {
            if (!Active) return;
            Log.LogInfo("BiomeUpgrade core " + UpgradeCoreBuild.Version + " (protocol " + UpgradeCoreBuild.Protocol + ") is part of Better Continents. EWD: " + ModBridge.EwdSummary() + "; EWS: " + ModBridge.EwsSummary());
        }

        public static void Tick() { if (Active) { Notice.Tick(Time.unscaledTime); UpgradeCommand.Tick(); } }

        /// <summary>What a CorePatch class patches: the target from the class's attribute, prefix/postfix/finalizer from the methods' Harmony attributes, priorities included.</summary>
        internal sealed class PatchPlan
        {
            public MethodBase Target; public HarmonyMethod Prefix, Postfix, Finalizer;
        }

        internal static PatchPlan Describe(Type t)
        {
            var cp = (CorePatchAttribute)Attribute.GetCustomAttribute(t, typeof(CorePatchAttribute));
            if (cp == null) throw new InvalidOperationException(t.Name + " has no CorePatch attribute");
            var plan = new PatchPlan
            {
                Target = cp.Type != null
                    ? AccessTools.DeclaredMethod(cp.Type, cp.Method, cp.Args)
                    : (MethodBase)t.GetMethod("TargetMethod", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, null)
            };
            if (plan.Target == null) throw new MissingMethodException((cp.Type?.FullName ?? t.Name) + "." + cp.Method);
            foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var prio = (HarmonyPriority)Attribute.GetCustomAttribute(m, typeof(HarmonyPriority));
                HarmonyMethod Make() => new HarmonyMethod(m) { priority = prio != null ? prio.info.priority : -1 };
                if (Attribute.IsDefined(m, typeof(HarmonyPrefix))) plan.Prefix = Make();
                else if (Attribute.IsDefined(m, typeof(HarmonyPostfix))) plan.Postfix = Make();
                else if (Attribute.IsDefined(m, typeof(HarmonyFinalizer))) plan.Finalizer = Make();
            }
            return plan;
        }

        /// <summary>Applies one CorePatch class by hand.</summary>
        internal static bool PatchClass(Harmony harmony, Type t)
        {
            try
            {
                var plan = Describe(t);
                // PatchProcessor rather than Harmony.Patch: the call that is the same in BepInEx's HarmonyX and in the Lib.Harmony the offline tests run.
                var processor = new PatchProcessor(harmony, plan.Target);
                if (plan.Prefix != null) processor.AddPrefix(plan.Prefix);
                if (plan.Postfix != null) processor.AddPostfix(plan.Postfix);
                if (plan.Finalizer != null) processor.AddFinalizer(plan.Finalizer);
                processor.Patch();
                return true;
            }
            catch (Exception e) { UpgradeLog.Error("BiomeUpgrade: patch class " + t.Name + " failed: " + e); return false; }
        }
    }
}
