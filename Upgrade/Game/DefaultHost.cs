// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.IO;
using System.Text;
using BiomeUpgrade.Core;

namespace BiomeUpgrade.Game
{
    /// <summary>
    /// The host for plain worlds (vanilla, or Expand World Data / Size only, like New Dawn). State: the .fwl2 key (authoritative, see StateStore) plus an advisory
    /// extension-less mirror file "BiomeUpgrade" in the world folder (a human-readable copy; vanilla's rename deletes it and copy skips it, which is why it is NOT the source of truth).
    /// File names have no dot: ".old"/".new" mean something to vanilla's save scanner (SaveSystem.cs:142,990), a world save extension makes the file a second save (VALHEIM-1.0-SAVE-SYSTEM-FACTS.md).
    /// </summary>
    internal sealed class DefaultHost : IUpgradeHost
    {
        public const string SidecarName = "BiomeUpgrade";
        public string Name => "Default";
        public bool Owns(World world) => true;
        public bool CoversPoint(float realX, float realZ) => false;

        public float RealWorldRadius
        {
            get
            {
                float r = ModBridge.EwsRadius();
                if (r > 1f) return r;
                var s = Runtime.Current.State;
                return s != null && s.RealRadius > 1f ? s.RealRadius : 10000f;
            }
        }

        public UpgradeState LoadState(World world)
        {
            var h = StateStore.Get(world, false);
            if (h?.State != null) return h.State;
            var side = ReadSidecar(world);
            if (side != null) { StateStore.Put(world, side, "sidecar mirror"); UpgradeLog.Info("world '" + world.m_worldName + "': state recovered from the sidecar mirror (the .fwl2 key was absent); it is written back into the .fwl2 at the next save"); }
            return side;
        }

        public void SaveState(World world, UpgradeState s)
        {
            if (world == null || s == null) throw new ArgumentNullException();
            StateStore.Put(world, s, "saved " + DateTime.UtcNow.ToString("u"));
            // the .fwl2 key is stamped by the next world save (ZNet.SaveWorldThread -> World.SaveWorldFWLData); the command forces that save
            try { WriteSidecar(world, s); }
            catch (Exception e) { UpgradeLog.Warn("sidecar mirror not written (" + e.Message + "); the .fwl2 key is the real copy"); }
        }

        public void BackupWorld(World world, string label)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (!world.m_fileSource.IsNotCloud()) throw new NotSupportedException("the world is in cloud storage; BiomeUpgrade only backs up local worlds");
            string root = Path.Combine(Utils.GetSaveDataPath(FileHelpers.FileSource.Local), "BiomeUpgrade-backups");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string dest = Path.Combine(root, Sanitize(world.m_worldName) + "-" + Sanitize(label) + "-" + stamp);
            Directory.CreateDirectory(dest);
            int files = 0; long bytes = 0;
            foreach (var p in world.GetSavePaths())
            {
                if (p.EndsWith("/") || p.EndsWith("\\") || Directory.Exists(p)) CopyTree(p, Path.Combine(dest, Path.GetFileName(p.TrimEnd('/', '\\'))), ref files, ref bytes);
                else if (File.Exists(p)) { var d = Path.Combine(dest, Path.GetFileName(p)); File.Copy(p, d, false); files++; bytes += new FileInfo(d).Length; }
            }
            if (files == 0) throw new IOException("nothing was copied: " + string.Join(", ", world.GetSavePaths()));
            // verify: same file count and sizes at the destination
            int fc = 0; long bc = 0;
            foreach (var f in Directory.GetFiles(dest, "*", SearchOption.AllDirectories)) { fc++; bc += new FileInfo(f).Length; }
            if (fc != files || bc != bytes) throw new IOException("backup verification failed: copied " + files + " files / " + bytes + " bytes, found " + fc + " / " + bc);
            File.WriteAllText(Path.Combine(dest, "BACKUP-INFO.txt"), "BiomeUpgrade backup of world '" + world.m_worldName + "' (" + label + ") at " + DateTime.Now.ToString("u") + "\nfiles " + files + ", bytes " + bytes + "\nsource " + string.Join("; ", world.GetSavePaths()) + "\n");
            UpgradeLog.Info("backup of world '" + world.m_worldName + "' written: " + dest + " (" + files + " files, " + bytes + " bytes)");
            LastBackupPath = dest;
        }

        public static string LastBackupPath { get; private set; }

        private static string Sanitize(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s ?? "") sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.Length == 0 ? "x" : sb.ToString();
        }

        private static void CopyTree(string src, string dst, ref int files, ref long bytes)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src))
            {
                var d = Path.Combine(dst, Path.GetFileName(f));
                File.Copy(f, d, false);
                files++; bytes += new FileInfo(d).Length;
            }
            foreach (var sub in Directory.GetDirectories(src)) CopyTree(sub, Path.Combine(dst, Path.GetFileName(sub)), ref files, ref bytes);
        }

        // ---- the advisory mirror -------------------------------------------------------------------------------------------------------------

        internal static string SidecarPath(World world)
        {
            if (world == null || !world.m_fileSource.IsNotCloud()) return null;
            var dir = world.GetSaveDirectory(world.m_fileSource);
            return string.IsNullOrEmpty(dir) ? null : dir + SidecarName;
        }

        private static UpgradeState ReadSidecar(World world)
        {
            var path = SidecarPath(world);
            if (path == null || !File.Exists(path)) return null;
            try
            {
                if (UpgradeState.TryFromJson(File.ReadAllText(path, Encoding.UTF8), out var s, out var err)) return s;
                UpgradeLog.Warn("sidecar mirror " + path + " is unreadable: " + err);
            }
            catch (Exception e) { UpgradeLog.Warn("sidecar mirror " + path + ": " + e.Message); }
            return null;
        }

        private static void WriteSidecar(World world, UpgradeState s)
        {
            var path = SidecarPath(world);
            if (path == null) return;
            var dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) return;   // an unconverted flat world has no folder yet; the .fwl2 key is written at its first save
            var tmp = path + "-tmp"; var old = path + "-old";
            File.WriteAllText(tmp, s.ToJson(), new UTF8Encoding(false));
            if (File.Exists(path)) { if (File.Exists(old)) File.Delete(old); File.Move(path, old); }
            File.Move(tmp, path);
        }
    }
}
