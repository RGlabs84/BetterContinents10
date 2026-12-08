// Added by Wubarrk on 2026-12-06 for the in-game test of the pole shader swap by region (0.11.2).
// SPDX-License-Identifier: MIT
//
// BCShaderAutoTest: drives the real Valheim CLIENT unattended through the pole shader swap's in-game checks, in a new single-player Better Continents world made
// from a folder of maps. Inert unless BCSA_OUT is set. The harness (results, console capture, phases, screenshots, the quit and the watchdog) is ported from Fatty's
// tools/fatty-autotest/src/AutoTest.cs; the world making is Better Continents' own tools/bc-autotest-eu. Facts: libs-Tools/VALHEIM-CLIENT-TEST-DRIVER-FACTS.md.
//
// Environment (set by run-autotest.ps1): BCSA_OUT (results folder), BCSA_SAVEDIR (the run's own save folder: required on Windows), BCSA_MAPS (the folder of maps: the
// Directory of the new world), BCSA_POINTS ("name,x,z,deep|ash|none;..." in real metres), BCSA_TIMEOUT (seconds), BCSA_VERSION (the version expected), BCSA_ONLY
// (phase letters after A, N and S). BCSA_PATCHER (1: the preloader patcher is installed, so the three call sites must be claimed early; 0: by the transpilers), BCSA_WITH
// ("ewd": Expand World Data 1.86 is installed beside it): phase W, new in 0.12.0. BCSA_MAKE_WORLD (a world name; make-world.ps1 sets it, with BCSA_SEED): MAKE that world through the New World screen and quit
// from the menu WITHOUT entering it (a dedicated server cannot make a Better Continents world; its first load then generates the locations with the server's mods).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BCShaderAutoTest
{
    [BepInPlugin("wubarrk.bcshaderautotest", "BC Shader AutoTest", "0.1.0")]
    [BepInDependency("BetterContinents")]
    public partial class AutoTest : BaseUnityPlugin
    {
        internal static string Out, Img;
        internal static ManualLogSource L;
        internal static AutoTest Self;
        internal static Harmony H;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        static readonly List<string> results = new List<string>();
        static int pass, fail, warn, skip;
        static string phase = "-";
        static bool finished;
        static float timeoutSeconds = 2400f;
        static DateTime startedUtc;
        static Coroutine mainRoutine;
        static string saveDir, saveRefusal;

        // BCSA_MAKE_WORLD: make this world and stop at the menu (no shader checks, the world is never entered).
        static readonly string MakeWorld = (Environment.GetEnvironmentVariable("BCSA_MAKE_WORLD") ?? "").Trim();
        static bool MakeOnly => MakeWorld.Length > 0;
        static readonly string WorldName = MakeWorld.Length > 0 ? MakeWorld : "BCShaderTest";
        static readonly string WorldSeed = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BCSA_SEED")) ? "ShaderTest1" : Environment.GetEnvironmentVariable("BCSA_SEED").Trim();
        const string CharacterFile = "bcshaderautotest";

        void Awake()
        {
            Out = Environment.GetEnvironmentVariable("BCSA_OUT");
            L = Logger;
            if (string.IsNullOrEmpty(Out))
            {
                Logger.LogInfo("BCShaderAutoTest is inert: BCSA_OUT is not set.");
                return;
            }
            Self = this;
            startedUtc = DateTime.UtcNow;
            Img = Path.Combine(Out, "img");
            Directory.CreateDirectory(Out);
            Directory.CreateDirectory(Img);
            if (float.TryParse(Environment.GetEnvironmentVariable("BCSA_TIMEOUT") ?? "", NumberStyles.Float, IC, out float t) && t > 60f)
                timeoutSeconds = t;

            // Windows (no fake HOME): every character and world this run makes goes to the run's own save folder, never the owner's AppData\LocalLow\IronGate.
            // Utils.SetSaveDataPath is what the dedicated server's -savedir calls; the client never parses -savedir, so the driver sets it. Refuse if it is unset.
            saveDir = Environment.GetEnvironmentVariable("BCSA_SAVEDIR");
            if (!string.IsNullOrEmpty(saveDir))
            {
                Directory.CreateDirectory(saveDir);
                Utils.SetSaveDataPath(saveDir);
            }
            else if (Application.platform == RuntimePlatform.WindowsPlayer)
                saveRefusal = "BCSA_SAVEDIR is not set: on Windows the run would write the owner's real Valheim saves";

            ErrorWatch.Install();
            H = new Harmony("wubarrk.bcshaderautotest");
            Patch(typeof(Terminal), nameof(Terminal.AddString), new[] { typeof(string) }, postfix: nameof(OnConsolePostfix));

            // Last resort if the main thread itself hangs: a plain thread kills the process (the launcher kills too).
            var backstop = new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(TimeSpan.FromSeconds(timeoutSeconds + 120f));
                try { File.AppendAllText(Path.Combine(Out, "driver.log"), "backstop: the game did not quit in time; killing it\n"); } catch { }
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }) { IsBackground = true, Name = "BCShaderAutoTest backstop" };
            backstop.Start();

            // Nothing that touches the engine runs here: Main waits for FejdStartup first.
            mainRoutine = StartCoroutine(Main());
            StartCoroutine(Watchdog());
        }

        // ------------------------------------------------------------------------------------------ logging and results

        static string T => Time.realtimeSinceStartup.ToString("0.0", IC).PadLeft(7);

        internal static void Log(string s)
        {
            L.LogInfo(s);
            try { File.AppendAllText(Path.Combine(Out, "driver.log"), $"[{T}] {s}\n"); } catch { }
        }

        /// <summary>PASS, FAIL, WARN, SKIP, or INFO (a fact for the reader: counted in no total).</summary>
        internal static void Result(string verdict, string name, string detail)
        {
            switch (verdict)
            {
                case "PASS": pass++; break;
                case "FAIL": fail++; break;
                case "WARN": warn++; break;
                case "SKIP": skip++; break;
            }
            detail = (detail ?? "").Replace("\r", " ").Replace("\n", " | ").Replace("\t", " ");
            string line = $"{verdict}\t{phase}\t{name}\t{detail}";
            results.Add(line);
            Log("RESULT " + line);
            try
            {
                File.WriteAllText(Path.Combine(Out, "results.tsv"), "verdict\tphase\tcheck\tdetail\n" + string.Join("\n", results) + "\n");
                File.WriteAllText(Path.Combine(Out, "results.txt"), Summary() + "\n\n" + string.Join("\n", results.Select(Pretty)) + "\n");
            }
            catch { }
        }

        static string Pretty(string tsv)
        {
            var c = tsv.Split('\t');
            return c.Length < 4 ? tsv : $"{c[0],-4}  {c[1]}  {c[2]}: {c[3]}";
        }

        static string Summary() =>
            $"BCShaderAutoTest: {pass} pass, {fail} fail, {warn} warn, {skip} skip (phase {phase}, {(DateTime.UtcNow - startedUtc).TotalSeconds:0} s)";

        internal static void Check(bool ok, string name, string detail) => Result(ok ? "PASS" : "FAIL", name, detail);

        static readonly List<string> consoleLines = new List<string>();
        static int ConsoleMark() { lock (consoleLines) return consoleLines.Count; }
        static List<string> ConsoleSince(int mark) { lock (consoleLines) return consoleLines.Skip(mark).ToList(); }

        static void OnConsolePostfix(string text)
        {
            if (Out == null || text == null) return;
            lock (consoleLines) consoleLines.Add(text);
            try { File.AppendAllText(Path.Combine(Out, "console.log"), $"[{T}] {text}\n"); } catch { }
        }

        static void Patch(Type type, string method, Type[] args, string prefix = null, string postfix = null)
        {
            try
            {
                MethodInfo target = args != null ? AccessTools.Method(type, method, args) : AccessTools.Method(type, method);
                if (target == null) { Log($"patch: {type.Name}.{method} not found"); return; }
                H.Patch(target,
                    prefix: prefix != null ? new HarmonyMethod(typeof(AutoTest), prefix) : null,
                    postfix: postfix != null ? new HarmonyMethod(typeof(AutoTest), postfix) : null);
            }
            catch (Exception e)
            {
                Log($"patch {type.Name}.{method} failed: {e}");
            }
        }

        static void Cmd(string text)
        {
            Log("> " + text);
            try { Console.instance.TryRunCommand(text, false, true); }
            catch (Exception e) { Log("command threw: " + e); }
        }

        // ------------------------------------------------------------------------------------------ coroutine helpers

        /// <summary>Set by <see cref="WaitFor"/>: did the condition come true before the timeout?</summary>
        static bool waitOk;

        static IEnumerator WaitFor(Func<bool> cond, float timeout)
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                bool ok = false;
                try { ok = cond(); } catch { }
                if (ok) { waitOk = true; yield break; }
                if (Time.realtimeSinceStartup - start > timeout) { waitOk = false; yield break; }
                yield return null;
            }
        }

        static IEnumerator Sec(float s) { yield return new WaitForSecondsRealtime(s); }

        /// <summary>Runs nested IEnumerators on one Unity coroutine, catching an exception at any depth, so a throwing check ends its phase with a FAIL line
        /// instead of killing the run.</summary>
        static IEnumerator Flat(IEnumerator inner, string what)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(inner);
            while (stack.Count > 0)
            {
                if (finished) yield break;   // the watchdog is quitting: stop issuing commands
                object current = null;
                bool more;
                try
                {
                    more = stack.Peek().MoveNext();
                    if (more) current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    Result("FAIL", what + " threw", e.ToString());
                    yield break;
                }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        /// <summary>One phase: its own name on every result line, run in Flat, then the error lines the game logged during it.</summary>
        IEnumerator RunPhase(string name, string title, Func<IEnumerator> body)
        {
            phase = name;
            Log($"==== phase {name}: {title}");
            int mark = ErrorWatch.Mark();
            float t0 = Time.realtimeSinceStartup;
            IEnumerator e = null;
            try { e = body(); }
            catch (Exception ex) { Result("FAIL", "phase setup", ex.ToString()); }
            if (e != null) yield return StartCoroutine(Flat(e, "phase " + name));
            ReportErrors(mark, "log during phase " + name);
            Log($"==== phase {name} done in {Time.realtimeSinceStartup - t0:0.0} s");
        }

        static void ReportErrors(int mark, string label)
        {
            List<string> lines = ErrorWatch.Since(mark);
            // BCSA_EXPECT_ERROR: a part of an error line this run is known to cause (the legend's `wastes` without The Wastes): said, not failed.
            string expected = Environment.GetEnvironmentVariable("BCSA_EXPECT_ERROR");
            List<string> known = string.IsNullOrEmpty(expected) ? new List<string>() : lines.Where(l => l.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (known.Count > 0)
            {
                lines = lines.Except(known).ToList();
                Result("INFO", label + " (expected)", $"{known.Count} error line(s) this run is known to cause (\"{expected}\"): " + Short(known[0]));
            }
            List<string> mine = lines.Where(ErrorWatch.MentionsMod).ToList();
            if (mine.Count > 0)
                Result("FAIL", label, $"{mine.Count} Better Continents error/exception line(s): " + string.Join(" || ", mine.Take(4).Select(Short)));
            else if (lines.Count > 0)
                Result("INFO", label, $"no Better Continents errors; {lines.Count} other error line(s): " + string.Join(" || ", lines.Take(3).Select(Short)));
            else
                Result("PASS", label, "no error or exception lines");
        }

        static string Short(string s) => s.Length > 400 ? s.Substring(0, 400) + "..." : s;

        // ------------------------------------------------------------------------------------------ main

        static bool inWorld;

        IEnumerator Main()
        {
            Log($"BCShaderAutoTest: results in {Out}; overall timeout {timeoutSeconds:0} s");
            yield return WaitFor(() => FejdStartup.instance != null, 300f);
            if (!waitOk)
            {
                Result("FAIL", "main menu", "FejdStartup never appeared within 300 s");
                yield return Quit();
                yield break;
            }
            StartCoroutine(Mute());
            yield return new WaitForSecondsRealtime(4f);
            if (saveRefusal != null)
            {
                Result("FAIL", "safety", saveRefusal);
                yield return Quit("safety refusal");
                yield break;
            }

            yield return RunPhase("A", "boot", PhaseA);
            yield return RunPhase("N", "a new Better Continents world from the folder of maps", PhaseN);
            if (MakeOnly)
            {
                phase = "end";
                ReportErrors(0, "log over the whole run");
                yield return Quit();
                yield break;
            }
            if (inWorld)
                yield return RunPhase("I", "what the game placed on each island (a record, no check)", PhaseI);
            if (inWorld)
                yield return RunPhase("S", "the swap comes on by region", PhaseS);

            var phases = new (string, string, Func<IEnumerator>)[]
            {
                ("W", "who is in force: the pole fixes and the two APIs (0.12.0)", PhaseW),
                ("P", "each place gets the look of its region (swap on)", PhaseP),
                ("O", "swap off: everything is given back; the same places with the game's own shaders; on again", PhaseO),
                ("U", "the windows: Menus schema v2.1 in the game, and pictures of them and of the loading plate (0.12.0)", PhaseU),
                ("L", "leaving the world gives every shader back", PhaseL),
            };
            string only = Environment.GetEnvironmentVariable("BCSA_ONLY");
            foreach (var (name, title, body) in phases)
            {
                if (finished) yield break;
                if (!string.IsNullOrEmpty(only) && only.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    phase = name;
                    Result("SKIP", title, $"not selected (BCSA_ONLY={only})");
                    continue;
                }
                if (!inWorld || (name != "L" && Player.m_localPlayer == null))
                {
                    phase = name;
                    Result("SKIP", title, "not in a world (phase N failed)");
                    continue;
                }
                yield return RunPhase(name, title, body);
            }
            phase = "end";
            ReportErrors(0, "log over the whole run");
            yield return Quit();
        }

        static void WriteDone(string why)
        {
            try { File.WriteAllText(Path.Combine(Out, "done.txt"), Summary() + (why != null ? " - " + why : "") + "\n"); } catch { }
            Log("DONE " + Summary() + (why != null ? " - " + why : ""));
        }

        /// <summary>Results final, then leave cleanly: Logout (saves, back to the menu), Application.Quit, and Kill if the game is still up 30 s later.</summary>
        IEnumerator Quit(string why = null)
        {
            if (finished) yield break;
            finished = true;
            WriteDone(why);
            if (Game.instance != null && Player.m_localPlayer != null)
            {
                Log("logging out");
                try { Game.instance.Logout(true, true); } catch (Exception e) { Log("logout threw: " + e.Message); }
                float t0 = Time.realtimeSinceStartup;
                while (ZNet.instance != null && Time.realtimeSinceStartup - t0 < 60f) yield return new WaitForSecondsRealtime(0.5f);
                yield return new WaitForSecondsRealtime(2f);
            }
            Log("Application.Quit");
            Application.Quit();
            yield return new WaitForSecondsRealtime(30f);
            Log("still running 30 s after Quit: killing the process");
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        IEnumerator Watchdog()
        {
            while (!finished)
            {
                if ((DateTime.UtcNow - startedUtc).TotalSeconds > timeoutSeconds)
                {
                    Result("FAIL", "overall timeout", $"still running after {timeoutSeconds:0} s (in phase {phase}); quitting");
                    if (mainRoutine != null) StopCoroutine(mainRoutine);
                    yield return Quit("overall timeout");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        IEnumerator Mute()
        {
            while (true)
            {
                AudioListener.volume = 0f;
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        // ------------------------------------------------------------------------------------------ the player, and screenshots

        internal static string V(Vector3 v) => $"({v.x.ToString("0", IC)}, {v.y.ToString("0", IC)}, {v.z.ToString("0", IC)})";

        static void Face(Vector3 dir, float pitch = 0f)
        {
            Player p = Player.m_localPlayer;
            if (p == null || dir.sqrMagnitude < 1e-6f) return;
            var flat = new Vector3(dir.x, 0f, dir.z).normalized;
            p.m_lookYaw = Quaternion.LookRotation(flat);
            p.m_lookPitch = pitch;   // positive looks down
            p.SetLookDir(flat);
            p.transform.rotation = Quaternion.LookRotation(flat);
        }

        static MethodInfo captureMethod;

        /// <summary>A PNG of the window in &lt;out&gt;/img, HUD hidden, the player facing `dir`. ScreenCapture through reflection: UnityEngine.ScreenCaptureModule
        /// is not in libs-Tools.</summary>
        static IEnumerator Shot(string name, Vector3 dir, float pitch = 0f)
        {
            Face(dir, pitch);
            bool hid = false;
            if (Hud.instance != null && !Hud.instance.m_userHidden) { Hud.instance.m_userHidden = true; hid = true; }
            yield return new WaitForSecondsRealtime(1.2f);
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
            if (hid && Hud.instance != null) Hud.instance.m_userHidden = false;
            Log("screenshot " + path + (File.Exists(path) ? "" : " (not written yet)"));
        }
    }

    /// <summary>Every error, fatal, and exception line any BepInEx log source (Unity's included) writes while the driver runs.</summary>
    internal sealed class ErrorWatch : ILogListener
    {
        static readonly List<string> lines = new List<string>();
        static bool installed;

        internal static void Install()
        {
            if (installed) return;
            installed = true;
            BepInEx.Logging.Logger.Listeners.Add(new ErrorWatch());
        }

        internal static int Mark() { lock (lines) return lines.Count; }
        internal static List<string> Since(int mark) { lock (lines) return lines.Skip(mark).ToList(); }

        internal static bool IsBad(LogLevel level, string text)
        {
            if ((level & (LogLevel.Error | LogLevel.Fatal)) != 0) return true;
            return text.IndexOf("Exception", StringComparison.Ordinal) >= 0;
        }

        internal static bool MentionsMod(string line) =>
            (line.IndexOf("BetterContinents", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("Better Continents", StringComparison.OrdinalIgnoreCase) >= 0
             || line.IndexOf("Pole shader", StringComparison.OrdinalIgnoreCase) >= 0)
            && line.IndexOf("BC Shader AutoTest", StringComparison.Ordinal) < 0;

        public void LogEvent(object sender, LogEventArgs e)
        {
            try
            {
                string text = e.Data?.ToString() ?? "";
                if (!IsBad(e.Level, text)) return;
                string src = e.Source?.SourceName ?? "?";
                if (src == "BC Shader AutoTest" && (e.Level & (LogLevel.Error | LogLevel.Fatal)) == 0) return;   // our own RESULT lines quote exceptions
                string line = $"[{e.Level}:{src}] {text}";
                lock (lines) lines.Add(line);
                if (AutoTest.Out != null)
                    File.AppendAllText(Path.Combine(AutoTest.Out, "errors.log"), line + "\n");
            }
            catch { }
        }

        public void Dispose() { }
    }
}
