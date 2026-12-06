// Added by Wubarrk on 2026-11-24 for the pole shader swap (0.11.0, stage 2 + 3: the patcher inside Better Continents), and modified on 2026-12-06 for rings that are everywhere or nowhere (0.11.2: PoleRings).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace BetterContinents;

// THE BUNDLE SIDE of the pole shader swap: reads one of the game's own SoftRef bundles (on THIS machine), takes the Shader objects that carry the rings, patches their platform
// blobs with PoleShaderPatcher, and writes a small bundle that holds only those shaders (patched copies that keep the original's name since 0.11.1, with their own identity) and an AssetBundle
// object. It is the C# port of the second half of tools/shader-swap/make_pole_shaders.py, and does exactly what that does:
//   - the copy's serialized file gets a fresh CAB name (md5 of the old name + "|pole|S"), so Unity does not meet the game's own archive of the same name;
//   - the shaders' external dependencies (other shaders of the game, by PPtr) are kept, renumbered; every other object is dropped, and so are the .resS streams (meshes, textures);
//   - the AssetBundle object gets its own name, a preload table, a container ("Assets/Shaders/<name>_pole.shader") and the dependency list;
//   - each shader's m_AssetGUID is the derived identity of the original's (Unity keys shader objects by it).
// Nothing of Iron Gate's is shipped: this runs on the player's own copy of the game.
internal static class PoleShaderBundle
{
  internal sealed class Result
  {
    public readonly PatchStats Stats = new();
    public readonly Dictionary<string, PatchStats> PerShader = [];
    public int[] Platforms = [];
    public string Cab = "";
    public long OutBytes;
  }

  private const int ShaderClassId = 48, AssetBundleClassId = 142;

  private static readonly Dictionary<string, long> PathIdHints = new()
  {
    ["Custom/Vegetation"] = 53175774090380313, ["Custom/StaticRock"] = 8680222724094651978, ["Custom/Piece"] = -290128146614502027,
    ["Custom/Heightmap"] = -7788665910763320123, ["Custom/Water"] = -1220688799747046602,
  };

  /// <summary>Makes the copy of `shaderNames` (original names) of `sourceBundle` for stretch `s` at `outPath`. Throws on anything the patcher does not know; the caller keeps the game's own.</summary>
  internal static Result Build(string sourceBundle, IList<string> shaderNames, PoleRings s, string outPath, string workDir, Action<string>? log = null)
  {
    Directory.CreateDirectory(workDir);
    var result = new Result();
    string unpacked = Path.Combine(workDir, "unpacked-" + Guid.NewGuid().ToString("N") + ".tmp");
    var am = new AssetsManager();
    FileStream? unpackedStream = null;
    try
    {
      var packed = am.LoadBundleFile(sourceBundle, false);
      BundleFileInstance bi;
      if (packed.file.DataIsCompressed)
      {
        // Decompressed to a file, block by block: a 758 MB bundle never sits in memory whole.
        using (var fs = new FileStream(unpacked, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        using (var w = new AssetsFileWriter(fs))
          packed.file.Unpack(w);
        am.UnloadBundleFile(packed);
        unpackedStream = new FileStream(unpacked, FileMode.Open, FileAccess.Read, FileShare.Read);
        bi = am.LoadBundleFile(unpackedStream, "unpacked:" + Path.GetFileName(sourceBundle), false);
      }
      else bi = packed;
      var bundle = bi.file;
      var dirs = bundle.BlockAndDirInfo.DirectoryInfos;
      int serialized = -1;
      for (int i = 0; i < dirs.Count; i++)
        if (bundle.IsAssetsFile(i)) { if (serialized >= 0) throw new PoleShaderPatchException("the bundle holds more than one serialized file"); serialized = i; }
      if (serialized < 0) throw new PoleShaderPatchException("the bundle holds no serialized file");
      string oldCab = dirs[serialized].Name;
      var af = am.LoadAssetsFileFromBundle(bi, serialized, false);
      var meta = af.file.Metadata;
      if (!meta.TypeTreeEnabled) throw new PoleShaderPatchException("the bundle has no type tree (this build cannot read it)");

      // 1. the shaders to copy
      var kept = new List<(AssetFileInfo Info, AssetTypeValueField Field, string Name)>();
      // The path ids of this game version's shaders are known: they are tried first (and the name checked), so that three shaders are read and not the seventy of the bundle; any
      // shader that is not where the hint says is looked for by reading them all.
      foreach (var want in shaderNames)
        if (PathIdHints.TryGetValue(want, out long hint) && af.file.GetAssetInfo(hint) is { } hinted && hinted.TypeId == ShaderClassId)
        {
          var field = am.GetBaseField(af, hinted);
          if (field["m_ParsedForm"]["m_Name"].AsString == want) kept.Add((hinted, field, want));
        }
      if (kept.Count < shaderNames.Count)
        foreach (var info in af.file.GetAssetsOfType(ShaderClassId))
        {
          if (kept.Any(k => k.Info.PathId == info.PathId)) continue;
          var field = am.GetBaseField(af, info);
          string name = field["m_ParsedForm"]["m_Name"].AsString;
          if (shaderNames.Contains(name) && !kept.Any(k => k.Name == name))
            kept.Add((info, field, name));
        }
      kept = kept.OrderBy(k => k.Info.PathId).ToList();   // the file's own order (the preload table and the container follow it), whatever order the caller named the shaders in
      foreach (var want in shaderNames)
        if (!kept.Any(k => k.Name == want)) throw new PoleShaderPatchException($"the bundle holds no shader {want}");
      var abInfo = af.file.GetAssetsOfType(AssetBundleClassId).FirstOrDefault() ?? throw new PoleShaderPatchException("the bundle holds no AssetBundle object");
      var abField = am.GetBaseField(af, abInfo);

      // 2. patch each shader's platform blobs; its name, identity and dependencies
      var platformsSeen = new SortedSet<int>();
      foreach (var (info, field, name) in kept)
      {
        var stats = new PatchStats();
        PatchShader(field, s, name, stats, platformsSeen);
        // The copy keeps the game's own name (0.11.1). 0.11.0 renamed it "<name> (pole xS)", and every mod that recognises the game's materials by their shader's name
        // (Graphics Overdrive's ray-traced leaves, Runic's station models, BC's own baked shadow proxies) stopped seeing them. Its identity is still its own: the GUID below.
        field["m_ParsedForm"]["m_Name"].AsString = name;
        var guid = field["m_AssetGUID"];
        var old16 = new byte[16];
        for (int q = 0; q < 4; q++) BitConverter.GetBytes(guid["data[" + q + "]"].AsUInt).CopyTo(old16, 4 * q);
        var fresh = PoleShaderPatcher.Retag(old16, s.Tag);
        for (int q = 0; q < 4; q++) guid["data[" + q + "]"].AsUInt = BitConverter.ToUInt32(fresh, 4 * q);
        result.PerShader[name] = stats;
        result.Stats.Merge(stats);
      }
      result.Platforms = platformsSeen.ToArray();

      // 3. the minimal object set: the shaders' externals, renumbered
      var used = new SortedSet<int>();
      foreach (var (_, field, _) in kept)
        foreach (var dep in field["m_Dependencies"]["Array"].Children)
        {
          int fid = dep["m_FileID"].AsInt;
          if (fid == 0) throw new PoleShaderPatchException("a dependency inside the same bundle: not handled");
          if (fid > 0) used.Add(fid);
        }
      var remap = new Dictionary<int, int>();
      int next = 1;
      foreach (var fid in used) remap[fid] = next++;
      foreach (var (_, field, _) in kept)
        foreach (var dep in field["m_Dependencies"]["Array"].Children)
          if (dep["m_FileID"].AsInt > 0) dep["m_FileID"].AsInt = remap[dep["m_FileID"].AsInt];
      var oldExternals = meta.Externals;
      var newExternals = used.Select(fid => oldExternals[fid - 1]).ToList();
      var keepIds = new HashSet<long>(kept.Select(k => k.Info.PathId)) { abInfo.PathId };
      // (not RemoveAssetInfo one by one: a game bundle holds 372,070 objects)
      meta.AssetInfos = meta.AssetInfos.Where(i => keepIds.Contains(i.PathId)).ToList();
      af.file.GenerateQuickLookup();
      meta.Externals = newExternals;

      // 4. the AssetBundle object: its name, the preload table, the container and the dependency list
      string baseName = Path.GetFileName(sourceBundle);
      string tag = "pole" + s.Tag;
      abField["m_Name"].AsString = baseName + "_" + tag;
      abField["m_AssetBundleName"].AsString = baseName + "_" + tag;
      var preload = abField["m_PreloadTable"]["Array"];
      var container = abField["m_Container"]["Array"];
      var deps = abField["m_Dependencies"]["Array"];
      var preloadTemplate = AssetsTools.NET.Extra.ValueBuilder.DefaultValueFieldFromArrayTemplate(preload);
      var containerTemplate = AssetsTools.NET.Extra.ValueBuilder.DefaultValueFieldFromArrayTemplate(container);
      var depTemplate = AssetsTools.NET.Extra.ValueBuilder.DefaultValueFieldFromArrayTemplate(deps);
      var newPreload = new List<AssetTypeValueField>();
      var newContainer = new List<AssetTypeValueField>();
      AssetTypeValueField Pptr(long pathId, int fileId)
      {
        var p = preloadTemplate.Clone();
        p["m_FileID"].AsInt = fileId; p["m_PathID"].AsLong = pathId;
        return p;
      }
      foreach (var (info, field, name) in kept)
      {
        int idx = newPreload.Count;
        foreach (var dep in field["m_Dependencies"]["Array"].Children) newPreload.Add(Pptr(dep["m_PathID"].AsLong, dep["m_FileID"].AsInt));
        newPreload.Add(Pptr(info.PathId, 0));
        var entry = containerTemplate.Clone();
        entry["first"].AsString = "Assets/Shaders/" + name.Replace("/", "_") + "_pole.shader";
        var second = entry["second"];
        second["preloadIndex"].AsInt = idx;
        second["preloadSize"].AsInt = newPreload.Count - idx;
        second["asset"]["m_FileID"].AsInt = 0; second["asset"]["m_PathID"].AsLong = info.PathId;
        newContainer.Add(entry);
      }
      preload.Children = newPreload;
      container.Children = newContainer;
      var newDeps = new List<AssetTypeValueField>();
      foreach (var ext in newExternals)
      {
        var d = depTemplate.Clone();
        d.AsString = Regex.Replace(ext.PathName, @"^archive:/(CAB-[0-9a-fA-F]+)/.*$", "$1").ToLowerInvariant();
        newDeps.Add(d);
      }
      deps.Children = newDeps;

      // 5. write the objects back; the fresh CAB name; no .resS streams
      foreach (var (info, field, _) in kept) info.SetNewData(field);
      abInfo.SetNewData(abField);
      string newCab = "CAB-" + PoleShaderPatcher.RetagName(oldCab, s.Tag);
      result.Cab = newCab;
      var serDir = dirs[serialized];
      serDir.SetNewData(af.file);
      serDir.Name = newCab;
      for (int i = 0; i < dirs.Count; i++)
        if (i != serialized) dirs[i].SetRemoved();

      // 6. the bundle, LZ4 packed
      var tmpOut = outPath + ".part";
      Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
      using (var plain = new MemoryStream())
      {
        var w = new AssetsFileWriter(plain);   // not disposed: that would close the stream the packer reads next
        bundle.Write(w);
        w.Flush();
        plain.Position = 0;
        var again = new AssetBundleFile();
        again.Read(new AssetsFileReader(plain));
        using var fo = new FileStream(tmpOut, FileMode.Create, FileAccess.Write, FileShare.None);
        using var wo = new AssetsFileWriter(fo);
        again.Pack(wo, AssetBundleCompressionType.LZ4);
      }
      if (File.Exists(outPath)) File.Delete(outPath);
      File.Move(tmpOut, outPath);
      result.OutBytes = new FileInfo(outPath).Length;
      return result;
    }
    finally
    {
      try { am.UnloadAll(false); } catch (Exception) { }
      try { unpackedStream?.Dispose(); } catch (Exception) { }
      try { if (File.Exists(unpacked)) File.Delete(unpacked); } catch (Exception) { }
      try { if (File.Exists(outPath + ".part")) File.Delete(outPath + ".part"); } catch (Exception) { }
    }
  }

  // The platform blobs of one Shader object: decompressed, patched, compressed again, and the lengths, offsets and the blob put back.
  private static void PatchShader(AssetTypeValueField shader, PoleRings s, string name, PatchStats stats, SortedSet<int> platformsSeen)
  {
    var platforms = shader["platforms"]["Array"].Children;
    var offsets = shader["offsets"]["Array"].Children;
    var clens = shader["compressedLengths"]["Array"].Children;
    var dlens = shader["decompressedLengths"]["Array"].Children;
    var blobField = shader["compressedBlob"];
    byte[] blob = BlobBytes(blobField);
    var newBlob = new MemoryStream();
    for (int pi = 0; pi < platforms.Count; pi++)
    {
      int platform = (int)platforms[pi].AsUInt;
      var offs = offsets[pi]["Array"].Children;
      var cls = clens[pi]["Array"].Children;
      var dls = dlens[pi]["Array"].Children;
      var blobs = new byte[offs.Count][];
      for (int j = 0; j < offs.Count; j++)
      {
        int off = (int)offs[j].AsUInt, cl = (int)cls[j].AsUInt, dl = (int)dls[j].AsUInt;
        blobs[j] = cl == dl ? Slice(blob, off, cl) : PoleShaderLz4.Decompress(blob, off, cl, dl);
      }
      if (platform == PoleShaderPatcher.GlCore || platform == PoleShaderPatcher.Vulkan || platform == PoleShaderPatcher.D3D11)
      {
        PoleShaderPatcher.PatchPlatform(platform, blobs, s, name, stats);
        platformsSeen.Add(platform);
      }
      for (int j = 0; j < blobs.Length; j++)
      {
        var c = PoleShaderLz4.Compress(blobs[j]);
        offs[j].AsUInt = (uint)newBlob.Length;
        cls[j].AsUInt = (uint)c.Length;
        newBlob.Write(c, 0, c.Length);
      }
    }
    SetBlobBytes(blobField, newBlob.ToArray());
  }

  private static byte[] Slice(byte[] a, int at, int len)
  {
    var r = new byte[len];
    Buffer.BlockCopy(a, at, r, 0, len);
    return r;
  }

  // A byte vector in a type tree is a "Array" child whose value is a byte array (or a TypelessData value): both are read and written here.
  private static byte[] BlobBytes(AssetTypeValueField f)
  {
    if (f.Value?.ValueType == AssetValueType.ByteArray) return f.AsByteArray;
    var arr = f["Array"];
    if (arr != null && !arr.IsDummy && arr.Value?.ValueType == AssetValueType.ByteArray) return arr.AsByteArray;
    if (arr != null && !arr.IsDummy) return arr.Children.Select(c => (byte)c.AsByte).ToArray();
    throw new PoleShaderPatchException("the shader's compressedBlob is not in a form this reads");
  }

  private static void SetBlobBytes(AssetTypeValueField f, byte[] data)
  {
    if (f.Value?.ValueType == AssetValueType.ByteArray) { f.AsByteArray = data; return; }
    var arr = f["Array"];
    if (arr != null && !arr.IsDummy && arr.Value?.ValueType == AssetValueType.ByteArray) { arr.AsByteArray = data; return; }
    throw new PoleShaderPatchException("the shader's compressedBlob is not in a form this writes");
  }
}
