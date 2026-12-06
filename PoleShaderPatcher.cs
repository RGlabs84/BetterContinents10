// Added by Wubarrk on 2026-11-24 for the pole shader swap (0.11.0, stage 2 + 3: the patcher inside Better Continents), and modified on 2026-12-06 for rings that are everywhere or nowhere (0.11.2).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BetterContinents;

// THE PROGRAM PATCHER of the pole shader swap: the C# port of tools/shader-swap/make_pole_shaders.py (the reference) and of the Windows part of libs-Tools/UNITY-ASSET-TOOLS/
// patch_shader_rings.py. It works on the DECOMPRESSED platform blobs of one Shader object, in place, and knows nothing of bundles or of the game (the bundle side is PoleShaderBundle):
//
//   a platform blob  = [u32 count] [count x (u32 offset, u32 length, u32 blob index)] ... programs ...
//   a program entry  = [u32 202012090][u32 gpuType][16 bytes][u32 keywordCount][keywords: u32 length + text padded to 4][u32 codeLength][code][parameters]
//
//   platform 15 (GLCore text, gpuType 6/7/8): the ring statements are text; the patch keeps every program's LENGTH (a literal is replaced by one of the same width), by a whitelist of
//     exact statement forms, and refuses a ring-looking literal anywhere else.
//   platform 18 (Vulkan, gpuType 25): Unity's wrapper (a 176-byte header holding a 16-byte hash per SMOL-V module) and SMOL-V streams that keep the float constants as raw bytes. The
//     constants are replaced where they stand; every module whose bytes changed gets a new derived hash (Unity's Vulkan backend maps a module with the game's hash to the programs the
//     game already made from the original constants: found by the lab on 2026-11-24).
//   platform 4 (Direct3D 11 / 12, DXBC, gpuType 15..22): the ring is the instruction  mad r, sin(20*angle), l(100.0), l(12000.0)  inside the SHDR/SHEX chunk; the literals are patched and
//     the container's checksum (bytes 4..19) is recomputed.
//
// Every number of the ring scales by the world's stretch S (the centre offset 4000, the radii 12000 / 11987.5, the wobble 100; the 0.5 m neighbour samples keep their 0.5):
//   12000 -> 12000 S, 11987.5 -> 11987.5 S, 4000 -> 4000 S, -4000 -> -4000 S, 4000.5 -> 4000 S + 0.5, 3999.5 -> 4000 S - 0.5, 100 (wobble) -> 100 S.
// The wobble 100.0 of the Vulkan programs of Vegetation, StaticRock, Piece and Heightmap is a constant shared with other maths in the module: it is scaled only in Custom/Water's.
// Anything that is not exactly what was measured (an unknown statement with a ring literal, an unknown program header, a constant that occurs more often than the ring can explain)
// throws PoleShaderPatchException: the caller keeps the game's own shaders.
internal sealed class PoleShaderPatchException(string message) : Exception(message);

// WHAT THE RINGS OF A COPY ARE (0.11.2). Up to 0.11.1 a copy had one number, the stretch S, and every ring number was the game's times S. A copy can now also have a ring that is
// EVERYWHERE or NOWHERE: the shaders test "distance from the ring's centre > radius + wobble", so a radius far below zero (-9999) is passed at every point of any world and a radius
// past any world's edge (99999, where the game's worlds end at 65,500 m) at none. Both numbers have the width of the game's own literals (12000.0 and 11987.5: seven characters), so
// the OpenGL text keeps its length. The Deep North's ring (12000) and the Ashlands' (11987.5) are different literals, so each is set on its own.
// With these, three copies of a shader give three looks, "the Deep North's everywhere", "the Ashlands' everywhere" and "neither", and the look is chosen object by object and zone by
// zone from the world's own Deep North and Ashlands (PoleShaderRegions): the rings compiled into the shaders no longer decide anything.
internal enum RingMode { Scaled, Always, Never }

internal readonly struct PoleRings
{
  public const double AlwaysRadius = -9999, NeverRadius = 99999;
  private const double GameDeep = 12000, GameAsh = 11987.5;

  /// <summary>The scale of every ring number that is not Always or Never (the centre 4000 and the wobble 100 always follow it).</summary>
  public readonly double Scale;
  public readonly RingMode Deep, Ash;

  public PoleRings(double scale, RingMode deep = RingMode.Scaled, RingMode ash = RingMode.Scaled)
  {
    Scale = scale;
    Deep = deep;
    Ash = ash;
  }

  /// <summary>A plain stretch, as up to 0.11.1: every caller that passes a number means this.</summary>
  public static implicit operator PoleRings(double scale) => new(scale);

  /// <summary>The three looks of a world whose Deep North and Ashlands are painted: neither ring anywhere, the Deep North's everywhere, the Ashlands' everywhere.</summary>
  public static readonly PoleRings Neither = new(1, RingMode.Never, RingMode.Never);
  public static readonly PoleRings DeepEverywhere = new(1, RingMode.Always, RingMode.Never);
  public static readonly PoleRings AshEverywhere = new(1, RingMode.Never, RingMode.Always);

  public bool Plain => Deep == RingMode.Scaled && Ash == RingMode.Scaled;
  /// <summary>Nothing changes: the game's own numbers.</summary>
  public bool Identity => Plain && Scale == 1;
  public double DeepRadius => Radius(Deep, GameDeep);
  public double AshRadius => Radius(Ash, GameAsh);
  private double Radius(RingMode mode, double game) => mode == RingMode.Always ? AlwaysRadius : mode == RingMode.Never ? NeverRadius : game * Scale;
  /// <summary>The radius a literal of the game's (12000 or 11987.5) becomes.</summary>
  public double RadiusFor(double game) => game == GameDeep ? DeepRadius : AshRadius;

  /// <summary>What names the copies (cache file, bundle, archive, shader identity, Vulkan module hashes): the stretch as up to 0.11.1 ("2", "2.4"), with two letters behind it when a
  /// ring is everywhere or nowhere: the Deep North's then the Ashlands' (s = scaled, a = always, n = never), as in "1nn", "1an", "1na".</summary>
  public string Tag => PoleShaderPatcher.G(Scale) + (Plain ? "" : Letter(Deep) + Letter(Ash));
  private static string Letter(RingMode mode) => mode == RingMode.Always ? "a" : mode == RingMode.Never ? "n" : "s";
  public override string ToString() => Tag;
}

internal sealed class PatchStats
{
  private readonly SortedDictionary<string, int> counts = [];
  public void Add(string key, int n = 1) => counts[key] = (counts.TryGetValue(key, out var c) ? c : 0) + n;
  public int this[string key] => counts.TryGetValue(key, out var c) ? c : 0;
  public IEnumerable<KeyValuePair<string, int>> All => counts;
  public void Merge(PatchStats other) { foreach (var p in other.counts) Add(p.Key, p.Value); }
  public override string ToString() => string.Join(", ", System.Linq.Enumerable.Select(counts, p => p.Key + " " + p.Value));
}

internal static class PoleShaderPatcher
{
  public const uint ProgramVersion = 202012090;
  public const int GlCore = 15, Vulkan = 18, D3D11 = 4;
  private const int HeaderHashAt = 80;   // a Vulkan program's header: one 16-byte hash per SMOL-V module from byte 80, the rest of the 176 bytes zero

  private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

  internal static string G(double s) => s.ToString("G6", CultureInfo.InvariantCulture);

  /// <summary>A new 16-byte identity derived from an old one and S (deterministic): md5(old + "|pole|S").</summary>
  internal static byte[] Retag(byte[] old16, double s) => Retag(old16, G(s));

  /// <summary>The same for the rings' tag (PoleRings.Tag, which is G(S) for a plain stretch).</summary>
  internal static byte[] Retag(byte[] old16, string tag)
  {
    var tail = Encoding.ASCII.GetBytes("|pole|" + tag);
    var data = new byte[old16.Length + tail.Length];
    Buffer.BlockCopy(old16, 0, data, 0, old16.Length);
    Buffer.BlockCopy(tail, 0, data, old16.Length, tail.Length);
    using var md5 = MD5.Create();
    return md5.ComputeHash(data);
  }

  internal static string RetagName(string old, double s) => RetagName(old, G(s));

  internal static string RetagName(string old, string tag)
  {
    using var md5 = MD5.Create();
    var h = md5.ComputeHash(Encoding.UTF8.GetBytes(old + "|pole|" + tag));
    var sb = new StringBuilder();
    foreach (var b in h) sb.Append(b.ToString("x2"));
    return sb.ToString();
  }

  // ---- the platform blobs -----------------------------------------------------------------------------------------------------------------------------------------------

  internal static uint U32(byte[] d, int at) => BitConverter.ToUInt32(d, at);
  private static void Put32(byte[] d, int at, uint v) { d[at] = (byte)v; d[at + 1] = (byte)(v >> 8); d[at + 2] = (byte)(v >> 16); d[at + 3] = (byte)(v >> 24); }
  private static uint Bits(float f) => BitConverter.ToUInt32(BitConverter.GetBytes(f), 0);
  private static int Align4(int n) => (n + 3) & ~3;

  /// <summary>Patches every ring program of one platform. blobs[j] are the decompressed blobs (the table is in blobs[0]); they are changed in place.</summary>
  internal static void PatchPlatform(int platform, byte[][] blobs, PoleRings s, string shaderName, PatchStats stats)
  {
    if (platform != GlCore && platform != Vulkan && platform != D3D11)
      return;   // another API's programs stay as they are (the swap only loads the platforms of this machine; the caller says which it patched)
    var table = blobs[0];
    uint count = U32(table, 0);
    for (uint i = 0; i < count; i++)
    {
      int eoff = (int)U32(table, 4 + 12 * (int)i), eln = (int)U32(table, 8 + 12 * (int)i), seg = (int)U32(table, 12 + 12 * (int)i);
      if (seg < 0 || seg >= blobs.Length || eoff < 0 || eoff + eln > blobs[seg].Length)
        throw new PoleShaderPatchException("a program entry points outside its blob");
      var d = blobs[seg];
      if (!CodeSpan(d, eoff, eln, platform, out int start, out int length, out uint gpuType))
        continue;
      var code = new byte[length];
      Buffer.BlockCopy(d, start, code, 0, length);
      var st = new PatchStats();
      byte[] patched = platform == GlCore ? PatchGlsl(code, s, st) : platform == Vulkan ? PatchSpirv(code, s, st, wobble: shaderName == "Custom/Water") : PatchDxbc(code, s, st);
      bool changed = !Same(patched, code);
      if (changed)
      {
        if (patched.Length != length)
          throw new PoleShaderPatchException("a program changed its length");
        Buffer.BlockCopy(patched, 0, d, start, length);
      }
      stats.Merge(st);
      stats.Add(changed ? "programs-patched" : "programs-unchanged");
    }
  }

  private static bool Same(byte[] a, byte[] b)
  {
    if (a.Length != b.Length) return false;
    for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
    return true;
  }

  /// <summary>Where the code of a program entry is (a parameter blob is not a program: false). Types are per platform: GL 6/7/8, Vulkan 25, DXBC 15..22.</summary>
  internal static bool CodeSpan(byte[] d, int eoff, int eln, int platform, out int start, out int length, out uint gpuType)
  {
    start = length = 0; gpuType = 0;
    if (eln < 28) return false;
    uint pt = U32(d, eoff + 4);
    gpuType = pt;
    bool isProgram = (platform == GlCore && (pt == 6 || pt == 7 || pt == 8)) || (platform == Vulkan && pt == 25) || (platform == D3D11 && pt >= 15 && pt <= 22);
    if (!isProgram) return false;
    int p = eoff + 24;
    uint kc = U32(d, p); p += 4;
    for (uint k = 0; k < kc; k++)
    {
      uint l = U32(d, p);
      p += 4 + Align4((int)l);
      if (p > eoff + eln) throw new PoleShaderPatchException("a program's keyword list runs past its entry");
    }
    uint cl = U32(d, p);
    start = p + 4; length = (int)cl;
    if (start + length > eoff + eln) throw new PoleShaderPatchException("a program's code runs past its entry");
    return true;
  }

  // ---- GLCore text (platform 15) ------------------------------------------------------------------------------------------------------------------------------------

  private static readonly Regex RingEnd = new(@"\* (?:100\.0 \+ (?:12000\.0|11987\.5)|vec2\(100\.0, 100\.0\) \+ vec2\(12000\.0, 12000\.0\));", RegexOptions.CultureInvariant);
  private static readonly Regex RingLine = new(@"\A(\s*\S+(?:\.\w+)? = \S+(?:\.\w+)? \* )100\.0( \+ )(12000\.0|11987\.5);\z", RegexOptions.CultureInvariant);
  private static readonly Regex RingLine2 = new(@"\A(\s*\S+(?:\.\w+)? = \S+(?:\.\w+)? \* vec2\()100\.0, 100\.0(\) \+ vec2\()12000\.0, 12000\.0(\);)\z", RegexOptions.CultureInvariant);
  private static readonly Regex OffsetHit = new(@"(?<![\d.])-?(?:4000\.[05]|3999\.5)(?!\d)", RegexOptions.CultureInvariant);
  private static readonly Regex OffsetOk = new(@"\A\s*\S+ = \S+ \+ (?:-?4000\.0|vec3\(4000\.0, 0\.5, 0\.0\)|vec2\(4000\.0, 4000\.5\)|vec2\(-4000\.0, -4000\.0\)|vec2\(-4000\.0, 4000\.0\)|vec2\(0\.0, -4000\.0\)|vec3\(-90\.0, 0\.0, 4000\.0\)|vec3\(-4000\.0, 0\.0, 4000\.0\)|vec4\(-29\.0, -4000\.0, 0\.0, -4000\.0\)|vec4\(-90\.0, -4000\.0, 0\.0, 4000\.0\)|vec3\(-0\.0, -0\.5, 3999\.5\));\z", RegexOptions.CultureInvariant);

  /// <summary>A GLSL float literal of `value` with exactly the width of `original` ("12000.0" for 24000 -> "24000.0"), or an exception when S makes it longer.</summary>
  internal static string SameWidth(string original, double value)
  {
    string text;
    if (value == Math.Floor(value) && Math.Abs(value) < 1e15) text = ((long)value).ToString(CultureInfo.InvariantCulture) + ".0";
    else
    {
      text = value.ToString("R", CultureInfo.InvariantCulture);
      if (text.IndexOfAny(['E', 'e']) >= 0) throw new PoleShaderPatchException($"{value} cannot be written as a plain literal");
    }
    if (text.Length != original.Length)
      throw new PoleShaderPatchException($"{value} does not fit {original.Length} characters (this stretch makes the number longer)");
    return text;
  }

  internal static byte[] PatchGlsl(byte[] codeBytes, PoleRings rings, PatchStats stats)
  {
    double s = rings.Scale;
    string text = Latin1.GetString(codeBytes);
    var lines = text.Split('\n');
    var ends = new List<int>();
    for (int i = 0; i < lines.Length; i++)
      if (RingEnd.IsMatch(lines[i])) ends.Add(i);
    if (ends.Count == 0)
    {
      if (text.Contains("12000.0") || text.Contains("11987.5")) throw new PoleShaderPatchException("a ring literal in a program that has no ring statement the patcher knows");
      return codeBytes;
    }
    bool Near(int i) { foreach (var e in ends) if (e - i >= -70 && e - i <= 70) return true; return false; }
    var changedAny = false;
    for (int i = 0; i < lines.Length; i++)
    {
      var l = lines[i];
      string o = l;
      Match m, m2;
      if ((m = RingLine.Match(l)).Success)
      {
        o = m.Groups[1].Value + SameWidth("100.0", 100 * s) + m.Groups[2].Value + SameWidth(m.Groups[3].Value, rings.RadiusFor(double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture))) + ";";
        stats.Add("ring-end");
      }
      else if ((m2 = RingLine2.Match(l)).Success)
      {
        string a = SameWidth("100.0", 100 * s), b = SameWidth("12000.0", rings.DeepRadius);
        o = m2.Groups[1].Value + a + ", " + a + m2.Groups[2].Value + b + ", " + b + m2.Groups[3].Value;
        stats.Add("ring-end-vec2");
      }
      else if (OffsetHit.IsMatch(l))
      {
        if (!Near(i)) throw new PoleShaderPatchException("a 4000 literal outside any ring statement: " + l.Trim());
        if (!OffsetOk.IsMatch(l)) throw new PoleShaderPatchException("a 4000 literal in a statement the patcher does not know: " + l.Trim());
        o = OffsetHit.Replace(l, mm =>
        {
          switch (mm.Value)
          {
            case "4000.5": return SameWidth(mm.Value, 4000 * s + 0.5);
            case "4000.0": return SameWidth(mm.Value, 4000 * s);
            case "3999.5": return SameWidth(mm.Value, 4000 * s - 0.5);
            default: return SameWidth(mm.Value, -4000 * s);   // -4000.0 (the only negative form that OffsetOk lets through)
          }
        });
        stats.Add("offset");
      }
      if (!ReferenceEquals(o, l) && o != l) { lines[i] = o; changedAny = true; }
    }
    if (!changedAny) return codeBytes;
    var res = string.Join("\n", lines);
    if ((rings.DeepRadius != 12000 && res.Contains("12000.0")) || (rings.AshRadius != 11987.5 && res.Contains("11987.5")))
      throw new PoleShaderPatchException("12000.0 or 11987.5 left over after patching");
    var bytes = Latin1.GetBytes(res);
    if (bytes.Length != codeBytes.Length) throw new PoleShaderPatchException("text length changed");
    return bytes;
  }

  // ---- Vulkan (platform 18) ------------------------------------------------------------------------------------------------------------------------------------------

  private static readonly float[] SpvConsts = [12000f, 11987.5f, 4000f, -4000f, 4000.5f, 3999.5f, 100f];
  private static readonly string[] SpvNames = ["12000", "11987.5", "4000", "-4000", "4000.5", "3999.5", "100"];

  internal static byte[] PatchSpirv(byte[] code, PoleRings rings, PatchStats stats, bool wobble)
  {
    double s = rings.Scale;
    var pats = new uint[SpvConsts.Length];
    for (int k = 0; k < pats.Length; k++) pats[k] = Bits(SpvConsts[k]);
    var newValue = new float[]
    {
      (float)rings.DeepRadius, (float)rings.AshRadius, (float)(4000 * s), (float)(-4000 * s), (float)(4000 * s + 0.5), (float)(4000 * s - 0.5), (float)(100 * s),
    };
    var found = new List<int>[pats.Length];
    for (int k = 0; k < found.Length; k++) found[k] = [];
    for (int i = 0; i + 4 <= code.Length; i++)
    {
      // a cheap filter: every constant's top byte is 0x42, 0x45, 0x46 or 0xC5
      byte top = code[i + 3];
      if (top != 0x42 && top != 0x45 && top != 0x46 && top != 0xC5) continue;
      uint v = BitConverter.ToUInt32(code, i);
      for (int k = 0; k < pats.Length; k++)
        if (v == pats[k]) { found[k].Add(i); break; }
    }
    if (found[0].Count == 0 && found[1].Count == 0)
    {
      for (int k = 0; k < found.Length; k++)
        if (SpvNames[k] != "100" && found[k].Count > 0) throw new PoleShaderPatchException("Vulkan program with 4000 constants but no 12000/11987.5: not the ring");
      return code;
    }
    for (int k = 0; k < found.Length; k++)
      if (found[k].Count > 2) throw new PoleShaderPatchException($"Vulkan constant {SpvNames[k]} occurs {found[k].Count} times in one program (a vertex module and a fragment module: 2 at most)");
    var b = (byte[])code.Clone();
    for (int k = 0; k < found.Length; k++)
    {
      if (SpvNames[k] == "100" && !wobble) continue;
      foreach (var at in found[k])
      {
        Put32(b, at, Bits(newValue[k]));
        stats.Add("spv-" + SpvNames[k]);
      }
    }
    return !rings.Identity ? RetagVulkanModules(code, b, rings.Tag, stats) : b;
  }

  private static List<int> ModuleStarts(byte[] code)
  {
    var starts = new List<int>();
    for (int i = 0; i + 4 <= code.Length; i++)
      if (code[i] == (byte)'L' && code[i + 1] == (byte)'O' && code[i + 2] == (byte)'M' && code[i + 3] == (byte)'S') starts.Add(i);
    return starts;
  }

  private static byte[] RetagVulkanModules(byte[] orig, byte[] patched, string s, PatchStats stats)
  {
    var starts = ModuleStarts(orig);
    int n = starts.Count;
    if (n == 0 || orig.Length < 176 || starts[0] != (int)U32(orig, 12) || HeaderHashAt + 16 * n > starts[0])
      throw new PoleShaderPatchException("Vulkan program header is not the layout this knows (the first module is not where the header says, or the hashes do not fit)");
    for (int i = HeaderHashAt + 16 * n; i < starts[0]; i++)
      if (orig[i] != 0) throw new PoleShaderPatchException("Vulkan program header: bytes after the hashes are not zero");
    var b = (byte[])patched.Clone();
    for (int k = 0; k < n; k++)
    {
      int h = HeaderHashAt + 16 * k;
      bool zero = true;
      for (int q = 0; q < 16; q++) if (orig[h + q] != 0) zero = false;
      if (zero) throw new PoleShaderPatchException("Vulkan program header: a module hash is zero");
    }
    bool changed = false;
    for (int k = 0; k < n && !changed; k++)
    {
      int end = k + 1 < n ? starts[k + 1] : orig.Length;
      for (int i = starts[k]; i < end; i++) if (orig[i] != b[i]) { changed = true; break; }
    }
    // EVERY module of a program that changed gets a new hash, not only the module whose bytes changed (the lab's canary: a program whose first, vertex, module kept the game's hash
    // is mapped to the game's own pipeline although its fragment module is new; Unity keys the program by its modules' hashes together).
    if (changed)
      for (int k = 0; k < n; k++)
      {
        int h = HeaderHashAt + 16 * k;
        var old = new byte[16];
        Buffer.BlockCopy(orig, h, old, 0, 16);
        Buffer.BlockCopy(Retag(old, s), 0, b, h, 16);
        stats.Add("spv-module-hash");
      }
    return b;
  }

  // ---- Direct3D (platform 4: DXBC) ----------------------------------------------------------------------------------------------------------------------------------

  private const uint Imm1 = 0x4001, Imm4 = 0x4002;

  internal static byte[] PatchDxbc(byte[] code, PoleRings rings, PatchStats stats)
  {
    double s = rings.Scale;
    int a = -1;
    for (int i = 0; i + 4 <= code.Length; i++)
      if (code[i] == (byte)'D' && code[i + 1] == (byte)'X' && code[i + 2] == (byte)'B' && code[i + 3] == (byte)'C') { a = i; break; }
    if (a < 0) return code;
    if (a + 36 > code.Length) throw new PoleShaderPatchException("a DXBC container is cut short");
    uint total = U32(code, a + 24), chunks = U32(code, a + 28);
    if (a + total > code.Length || chunks > 64 || a + 32 + 4 * chunks > code.Length) throw new PoleShaderPatchException("a DXBC container header is not what this knows");
    var map = new Dictionary<uint, uint>
    {
      [Bits(12000f)] = Bits((float)rings.DeepRadius), [Bits(11987.5f)] = Bits((float)rings.AshRadius),
      [Bits(4000f)] = Bits((float)(4000 * s)), [Bits(-4000f)] = Bits((float)(-4000 * s)),
      [Bits(4000.5f)] = Bits((float)(4000 * s + 0.5)), [Bits(-4000.5f)] = Bits((float)(-(4000 * s + 0.5))),
      [Bits(3999.5f)] = Bits((float)(4000 * s - 0.5)),
    };
    uint w100 = Bits(100f), r12000 = Bits(12000f), r11987 = Bits(11987.5f);
    var b = (byte[])code.Clone();
    var st = new PatchStats();
    bool any = false;
    for (uint q = 0; q < chunks; q++)
    {
      int co = a + (int)U32(code, a + 32 + 4 * (int)q);
      if (co + 8 > code.Length) throw new PoleShaderPatchException("a DXBC chunk starts outside its container");
      bool shdr = code[co] == (byte)'S' && code[co + 1] == (byte)'H' && ((code[co + 2] == (byte)'D' && code[co + 3] == (byte)'R') || (code[co + 2] == (byte)'E' && code[co + 3] == (byte)'X'));
      if (!shdr) continue;
      int size = (int)U32(code, co + 4);
      int b0 = co + 8;
      if (b0 + size > code.Length) throw new PoleShaderPatchException("a DXBC shader chunk runs outside its container");
      int cnt = size / 4;
      uint W(int i) => U32(code, b0 + 4 * i);
      var todo = new Dictionary<int, uint>();
      int radius = 0, offsets = 0;
      for (int i = 0; i < cnt; i++)
      {
        uint v = W(i);
        if (map.TryGetValue(v, out var nv)) todo[i] = nv;
        if (v == r12000 || v == r11987)
        {
          if (i >= 3 && W(i - 1) == Imm1 && W(i - 3) == Imm1 && W(i - 2) == w100)
          { todo[i - 2] = Bits((float)(100 * s)); stats.Add("dxbc-wobble"); }
          else if (i >= 5 && W(i - 3) == Imm4 && W(i - 4) == w100 && W(i - 5) == w100 && i + 1 < cnt && W(i + 1) == v)
          { todo[i - 4] = todo[i - 5] = Bits((float)(100 * s)); stats.Add("dxbc-wobble"); }
          else if (i >= 1 && W(i - 1) == v) { /* the second lane of a vector immediate, handled by its first lane */ }
          else throw new PoleShaderPatchException($"a radius literal without its wobble partner (unknown pattern) at dword {i}");
          radius++; stats.Add("dxbc-radius");
        }
        else if (map.ContainsKey(v)) { offsets++; stats.Add("dxbc-offset"); }
      }
      if (offsets > 0 && radius == 0) throw new PoleShaderPatchException("DXBC program with 4000 constants but no 12000/11987.5: not the ring");
      foreach (var p in todo) { Put32(b, b0 + 4 * p.Key, p.Value); any = true; }
    }
    if (!any) return code;
    var sum = DxbcChecksum(b, a, (int)total);
    Buffer.BlockCopy(sum, 0, b, a + 4, 16);
    stats.Add("dxbc-containers");
    return b;
  }

  // The "retail" DXBC hash (d3dcompiler / DXC ComputeHashRetail): the MD5 compression function over bytes [20 : total) of the container with this padding, n = bytes hashed:
  // full 64-byte blocks as they are; left = n & 63; left < 56: one block [u32 n*8][left bytes][0x80][zeros][u32 (n*2)|1]; else two: [left bytes][0x80][zeros] then [u32 n*8][zeros][u32 (n*2)|1].
  private static readonly int[] Shift = [7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20,
    4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21];
  private static readonly uint[] K = MakeK();
  private static uint[] MakeK()
  {
    var k = new uint[64];
    for (int i = 0; i < 64; i++) k[i] = (uint)(long)(Math.Abs(Math.Sin(i + 1)) * 4294967296.0);
    return k;
  }

  private static void Compress(uint[] st, byte[] block, int at)
  {
    uint a = st[0], b = st[1], c = st[2], d = st[3];
    var m = new uint[16];
    for (int i = 0; i < 16; i++) m[i] = U32(block, at + 4 * i);
    for (int i = 0; i < 64; i++)
    {
      uint f; int g;
      if (i < 16) { f = (b & c) | (~b & d); g = i; }
      else if (i < 32) { f = (d & b) | (~d & c); g = (5 * i + 1) % 16; }
      else if (i < 48) { f = b ^ c ^ d; g = (3 * i + 5) % 16; }
      else { f = c ^ (b | ~d); g = (7 * i) % 16; }
      f = f + a + K[i] + m[g];
      a = d; d = c; c = b;
      b = b + ((f << Shift[i]) | (f >> (32 - Shift[i])));
    }
    st[0] += a; st[1] += b; st[2] += c; st[3] += d;
  }

  internal static byte[] DxbcChecksum(byte[] buf, int containerStart, int total)
  {
    int from = containerStart + 20, n = total - 20;
    var st = new uint[] { 0x67452301, 0xEFCDAB89, 0x98BADCFE, 0x10325476 };
    int full = n - (n & 63);
    for (int o = 0; o < full; o += 64) Compress(st, buf, from + o);
    int left = n - full;
    var blk = new byte[64];
    if (left < 56)
    {
      Put32(blk, 0, (uint)(n * 8));
      Buffer.BlockCopy(buf, from + full, blk, 4, left);
      blk[4 + left] = 0x80;
      Put32(blk, 60, (uint)((n * 2) | 1));
      Compress(st, blk, 0);
    }
    else
    {
      Buffer.BlockCopy(buf, from + full, blk, 0, left);
      blk[left] = 0x80;
      Compress(st, blk, 0);
      blk = new byte[64];
      Put32(blk, 0, (uint)(n * 8));
      Put32(blk, 60, (uint)((n * 2) | 1));
      Compress(st, blk, 0);
    }
    var res = new byte[16];
    for (int i = 0; i < 4; i++) Put32(res, 4 * i, st[i]);
    return res;
  }
}
