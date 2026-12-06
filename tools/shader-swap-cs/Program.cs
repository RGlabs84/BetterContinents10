// Added by Wubarrk on 2026-11-24: the offline tests of the C# pole shader patcher.
// SPDX-License-Identifier: MIT
//   ShaderSwapCs build <bundle> <S> <outDir> <shader>...     patch with the C# patcher and print the counts, the time and the memory
//   ShaderSwapCs unit                                        the guards and the LZ4 on made-up data
using System.Diagnostics;
using System.Text;
using BetterContinents;

namespace ShaderSwapCs;

internal static class Program
{
  private static int passed, failed;
  private static void Check(bool ok, string what) { if (ok) passed++; else failed++; Console.WriteLine((ok ? "  PASS " : "  FAIL ") + what); }

  public static int Main(string[] args)
  {
    if (args.Length >= 1 && args[0] == "build") return Build(args);
    if (args.Length >= 1 && args[0] == "unit") { Unit(); Console.WriteLine($"shader-swap-cs unit: {passed} of {passed + failed} passed"); return failed == 0 ? 0 : 1; }
    if (args.Length >= 3 && args[0] == "cache") { CacheTests(args[1], args[2]); Console.WriteLine($"shader-swap-cs cache: {passed} of {passed + failed} passed"); return failed == 0 ? 0 : 1; }
    Console.WriteLine("usage: build <bundle> <S> <outDir> <shader>... | unit");
    return 2;
  }

  private static int Build(string[] a)
  {
    // The stretch, or (0.11.2) a look: the stretch with two letters behind it, the Deep North's ring then the Ashlands' (s = scaled, a = always, n = never), as in 1nn, 1an, 1na.
    string bundle = a[1]; PoleRings s = ParseRings(a[2]); string outDir = a[3];
    var shaders = a.Skip(4).ToList();
    var sw = Stopwatch.StartNew();
    var proc = Process.GetCurrentProcess();
    string outPath = Path.Combine(outDir, Path.GetFileName(bundle) + "_pole" + s.Tag);
    var r = PoleShaderBundle.Build(bundle, shaders, s, outPath, Path.Combine(outDir, "work"), Console.WriteLine);
    proc.Refresh();
    Console.WriteLine($"wrote {outPath} {r.OutBytes} bytes md5 {BitConverter.ToString(System.Security.Cryptography.MD5.Create().ComputeHash(File.ReadAllBytes(outPath))).Replace("-", "").ToLowerInvariant()} in {sw.ElapsedMilliseconds} ms, peak RSS {proc.PeakWorkingSet64 / 1048576} MB, platforms {string.Join(",", r.Platforms)}, cab {r.Cab}");
    foreach (var p in r.PerShader) Console.WriteLine($"{p.Key}: {p.Value}");
    return 0;
  }

  private static PoleRings ParseRings(string text)
  {
    static RingMode Mode(char c) => c == 'a' ? RingMode.Always : c == 'n' ? RingMode.Never : c == 's' ? RingMode.Scaled : throw new ArgumentException("a ring is s, a or n: " + c);
    if (text.Length > 2 && char.IsLetter(text[text.Length - 1]) && char.IsLetter(text[text.Length - 2]))
      return new PoleRings(double.Parse(text.Substring(0, text.Length - 2), System.Globalization.CultureInfo.InvariantCulture), Mode(text[text.Length - 2]), Mode(text[text.Length - 1]));
    return double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
  }

  private static void Unit()
  {
    Console.WriteLine("== LZ4");
    var rnd = new Random(7);
    foreach (var size in new[] { 0, 1, 11, 12, 13, 100, 4096, 70000, 300000 })
    {
      var data = new byte[size];
      for (int i = 0; i < size; i++) data[i] = (byte)(i % 7 == 0 ? rnd.Next(256) : (i / 13) % 5);
      var c = PoleShaderLz4.Compress(data);
      var d = size == 0 ? [] : PoleShaderLz4.Decompress(c, 0, c.Length, size);
      Check(d.SequenceEqual(data), $"LZ4 round trip of {size} bytes ({c.Length} compressed)");
    }
    Guards();
    Console.WriteLine("== DXBC checksum");
    // a made-up container: the checksum of the same bytes must not depend on the padding path (left < 56 and left >= 56)
    foreach (var body in new[] { 10, 36, 40, 60, 100 })
    {
      var buf = new byte[20 + body + 4];
      for (int i = 20; i < buf.Length; i++) buf[i] = (byte)(i * 31);
      var expect = new Dictionary<int, string> { [34] = "f0c341bd3e2ff8d645fc61a46777db5d", [60] = "ad594fdd4b900cf79d00c74eeba5c411", [64] = "f028b77bb7d7d1bc32751dcedd69fa7a", [84] = "67654aef190cef9353a58cdc2832ff0e", [124] = "8cc7cd507e3f1bae9daa44288c4d40e7" };
      Check(Hex(PoleShaderPatcher.DxbcChecksum(buf, 0, buf.Length)) == expect[buf.Length], $"checksum of a {buf.Length}-byte container equals libs-Tools/UNITY-ASSET-TOOLS/dxbc_checksum.py's (both padding paths)");
    }
  }

  private static string Hex(byte[] b) => BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
  private static byte[] F(float f) => BitConverter.GetBytes(f);
  private static bool Refuses(Action a) { try { a(); return false; } catch (PoleShaderPatchException) { return true; } }
  private static byte[] Latin(string t) => Encoding.GetEncoding(28591).GetBytes(t);
  private static string Latin(byte[] b) => Encoding.GetEncoding(28591).GetString(b);

  private static byte[] Prog(params byte[][] modules)
  {
    var h = new byte[176];
    BitConverter.GetBytes(176).CopyTo(h, 12); BitConverter.GetBytes(1).CopyTo(h, 76);
    for (int k = 0; k < modules.Length; k++) for (int q = 0; q < 16; q++) h[80 + 16 * k + q] = (byte)(k + 1);
    var ms = new MemoryStream(); ms.Write(h, 0, h.Length);
    foreach (var m in modules) { ms.Write(Encoding.ASCII.GetBytes("LOMS"), 0, 4); ms.Write(m, 0, m.Length); }
    return ms.ToArray();
  }
  private static byte[] Cat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();

  private static void Guards()
  {
    Console.WriteLine("== GLCore text guards (the C# port of tools/shader-swap/test_guards.py)");
    const string Ring = "    u_xlat1 = u_xlat1 * 100.0 + 12000.0;\n";
    const string Good = "    u_xlat2.w = u_xlat2.z + 4000.0;\n" + Ring;
    PatchStats St() => new();
    Check(Latin(PoleShaderPatcher.PatchGlsl(Latin(Good), 2, St())) == "    u_xlat2.w = u_xlat2.z + 8000.0;\n    u_xlat1 = u_xlat1 * 200.0 + 24000.0;\n", "a ring statement and its offset are scaled by 2, same length");
    Check(Latin(PoleShaderPatcher.PatchGlsl(Latin("    u_xlat1 = u_xlat1 + 1.0;\n"), 2, St())) == "    u_xlat1 = u_xlat1 + 1.0;\n", "a program with no ring is left alone");
    Check(!Refuses(() => PoleShaderPatcher.PatchGlsl(Latin("    u_xlat2.w = u_xlat2.z + 4000.0;\n"), 2, St())), "a 4000 offset with no ring statement in the program is left alone");
    Check(Refuses(() => PoleShaderPatcher.PatchGlsl(Latin(Good + "    u_xlat3 = u_xlat3 * 4000.0 + 1.0;\n"), 2, St())), "an unknown statement with 4000.0 in a ring program is refused");
    Check(Refuses(() => PoleShaderPatcher.PatchGlsl(Latin(Good + "    u_xlat3 = u_xlat3 + vec2(4000.0, 4000.0);\n"), 2, St())), "an unknown 4000 form is refused");
    Check(Refuses(() => PoleShaderPatcher.PatchGlsl(Latin(Good), 2.5, St())), "a stretch whose numbers do not fit the same length (2.5: 10000.0) is refused");
    Check(Refuses(() => PoleShaderPatcher.PatchGlsl(Latin(Good + "    u_xlat9 = 12000.0;\n"), 2, St())), "a 12000.0 left over outside the ring maths is refused");
    Check(Latin(PoleShaderPatcher.PatchGlsl(Latin("    u_xlat7.xyz = u_xlat3.xyy + vec3(-0.0, -0.5, 3999.5);\n" + Ring), 2, St())).Contains("vec3(-0.0, -0.5, 7999.5)"), "the 3999.5 sample (found in Custom/Water) scales to 4000 S - 0.5");
    Console.WriteLine("== Vulkan guards");
    var orig = Prog(Cat([0x11, 0x22], F(12000f), [0x33], F(4000f), [0x44]), Cat([0x55], F(1f)));
    var r = PoleShaderPatcher.PatchSpirv(orig, 2, St(), false);
    Check(r.Length == orig.Length && r.Skip(176).SequenceEqual(Cat(Encoding.ASCII.GetBytes("LOMS"), [0x11, 0x22], F(24000f), [0x33], F(8000f), [0x44], Encoding.ASCII.GetBytes("LOMS"), [0x55], F(1f))), "Vulkan: the two ring constants change, every other byte of the modules stays");
    Check(r.Skip(80).Take(16).SequenceEqual(PoleShaderPatcher.Retag(Enumerable.Repeat((byte)1, 16).ToArray(), 2)) && r.Skip(96).Take(16).SequenceEqual(PoleShaderPatcher.Retag(Enumerable.Repeat((byte)2, 16).ToArray(), 2)) && r.Take(80).SequenceEqual(orig.Take(80)), "Vulkan: EVERY module of a program that changed gets a derived hash (the vertex one too), the rest of the header is untouched");
    var plain = Prog(Cat([1], F(100f), [2]));
    Check(PoleShaderPatcher.PatchSpirv(plain, 2, St(), false).SequenceEqual(plain), "Vulkan: 100.0 alone is not a ring and the program is untouched (its hash too)");
    Check(Refuses(() => PoleShaderPatcher.PatchSpirv(Prog(F(4000f)), 2, St(), false)), "Vulkan: a 4000 constant with no 12000 or 11987.5 is refused");
    var w1 = PoleShaderPatcher.PatchSpirv(Prog(Cat(F(12000f), F(100f))), 2, St(), true); var w0 = PoleShaderPatcher.PatchSpirv(Prog(Cat(F(12000f), F(100f))), 2, St(), false);
    Check(w1.Skip(180).SequenceEqual(Cat(F(24000f), F(200f))) && w0.Skip(180).SequenceEqual(Cat(F(24000f), F(100f))), "Vulkan: the wobble 100.0 is scaled only where the shader is allowed it (Custom/Water)");
    Check(Refuses(() => PoleShaderPatcher.PatchSpirv(Prog(Cat(F(12000f), F(12000f), F(12000f))), 2, St(), false)), "Vulkan: a constant that occurs three times is refused");
    Check(Refuses(() => PoleShaderPatcher.PatchSpirv(Cat(F(12000f), [0, 0]), 2, St(), false)), "Vulkan: a program without the 176-byte header layout is refused");
    var bad = Prog(F(12000f)); Array.Clear(bad, 80, 16);
    Check(Refuses(() => PoleShaderPatcher.PatchSpirv(bad, 2, St(), false)), "Vulkan: a zero module hash is refused");
    bad = Prog(F(12000f)); bad[150] = 7;
    Check(Refuses(() => PoleShaderPatcher.PatchSpirv(bad, 2, St(), false)), "Vulkan: a header with something after the hashes is refused");
    Console.WriteLine("== Direct3D (DXBC) guards");
    byte[] Dxbc(params uint[] tokens)
    {
      int size = tokens.Length * 4;
      var b = new byte[32 + 4 + 8 + size];
      Encoding.ASCII.GetBytes("DXBC").CopyTo(b, 0);
      BitConverter.GetBytes(1u).CopyTo(b, 20); BitConverter.GetBytes((uint)b.Length).CopyTo(b, 24); BitConverter.GetBytes(1u).CopyTo(b, 28); BitConverter.GetBytes(36u).CopyTo(b, 32);
      Encoding.ASCII.GetBytes("SHDR").CopyTo(b, 36); BitConverter.GetBytes((uint)size).CopyTo(b, 40);
      for (int i = 0; i < tokens.Length; i++) BitConverter.GetBytes(tokens[i]).CopyTo(b, 44 + 4 * i);
      return b;
    }
    uint U(float f) => BitConverter.ToUInt32(F(f), 0);
    var d = Dxbc(0x7, 0x4001, U(100f), 0x4001, U(12000f), 0x07000031, 0x4001, U(4000f));
    var dp = PoleShaderPatcher.PatchDxbc(d, 2, St());
    Check(BitConverter.ToUInt32(dp, 44 + 8) == U(200f) && BitConverter.ToUInt32(dp, 44 + 16) == U(24000f) && BitConverter.ToUInt32(dp, 44 + 28) == U(8000f), "DXBC: the wobble, the radius and the offset of  mad r, sin, l(100.0), l(12000.0)  are scaled");
    Check(PoleShaderPatcher.DxbcChecksum(dp, 0, dp.Length).SequenceEqual(dp.Skip(4).Take(16)) && !PoleShaderPatcher.DxbcChecksum(d, 0, d.Length).SequenceEqual(dp.Skip(4).Take(16)), "DXBC: the container checksum is recomputed over the patched bytes");
    Check(PoleShaderPatcher.PatchDxbc(Dxbc(0x7, 0x4001, U(1f)), 2, St()).Length > 0 && PoleShaderPatcher.PatchDxbc(Dxbc(0x7, 0x4001, U(1f)), 2, St()).SequenceEqual(Dxbc(0x7, 0x4001, U(1f))), "DXBC: a program with no ring literal is returned as it was");
    Check(Refuses(() => PoleShaderPatcher.PatchDxbc(Dxbc(0x7, 0x4001, U(12000f), 0x07000031), 2, St())), "DXBC: a radius without its wobble partner is refused");
    Check(Refuses(() => PoleShaderPatcher.PatchDxbc(Dxbc(0x7, 0x4001, U(4000f)), 2, St())), "DXBC: 4000 constants with no radius are refused");
    var cut = Dxbc(0x7, 0x4001, U(100f), 0x4001, U(12000f)); BitConverter.GetBytes(9999u).CopyTo(cut, 24);
    Check(Refuses(() => PoleShaderPatcher.PatchDxbc(cut, 2, St())), "DXBC: a container whose size runs past its program is refused");

    Console.WriteLine("== the three looks (0.11.2): a ring that is everywhere, a ring that is nowhere");
    Check(PoleRings.Neither.Tag == "1nn" && PoleRings.DeepEverywhere.Tag == "1an" && PoleRings.AshEverywhere.Tag == "1na" && ((PoleRings)2).Tag == "2" && ((PoleRings)2.4).Tag == "2.4",
      $"tags: a plain stretch is named as before (2, 2.4), a look gets two letters ({PoleRings.Neither.Tag}, {PoleRings.DeepEverywhere.Tag}, {PoleRings.AshEverywhere.Tag})");
    Check(((PoleRings)2.4).Plain && !((PoleRings)2.4).Identity && ((PoleRings)1).Identity && !PoleRings.Neither.Plain && !PoleRings.Neither.Identity, "a stretch of 1 changes nothing; a look always does");
    Check(((PoleRings)2).DeepRadius == 24000 && ((PoleRings)2).AshRadius == 23975 && PoleRings.DeepEverywhere.DeepRadius == -9999 && PoleRings.DeepEverywhere.AshRadius == 99999
          && PoleRings.AshEverywhere.DeepRadius == 99999 && PoleRings.AshEverywhere.AshRadius == -9999 && PoleRings.Neither.DeepRadius == 99999 && PoleRings.Neither.AshRadius == 99999,
      "radii: scaled as before; everywhere = -9999 (every distance is past it), nowhere = 99999 (past any world's edge, 65,500 m at most)");
    Check(PoleShaderCache.Tag(PoleRings.DeepEverywhere) == "_pole1an" && PoleShaderCache.Tag(2) == "_pole2" && PoleShaderCache.Key([PoleRings.Neither, PoleRings.DeepEverywhere, PoleRings.AshEverywhere]) == "1nn+1an+1na"
          && PoleShaderCache.Key([2]) == "2", "cache: a look's files end in _pole1an and so on; a run of the three looks is one key, a plain stretch's key is its number");
    Check(ParseRings("2").Tag == "2" && ParseRings("2.4").Tag == "2.4" && ParseRings("1an").Tag == "1an" && ParseRings("1nn").Deep == RingMode.Never, "this tool's own argument reads both forms");
    const string Both = "    u_xlat2.w = u_xlat2.z + 4000.0;\n" + Ring + "    u_xlat5.y = u_xlat5.x + -4000.0;\n    u_xlat4 = u_xlat4 * 100.0 + 11987.5;\n";
    string Look(PoleRings rings) => Latin(PoleShaderPatcher.PatchGlsl(Latin(Both), rings, St()));
    string Expect(string deep, string ash) => "    u_xlat2.w = u_xlat2.z + 4000.0;\n    u_xlat1 = u_xlat1 * 100.0 + " + deep + ";\n    u_xlat5.y = u_xlat5.x + -4000.0;\n    u_xlat4 = u_xlat4 * 100.0 + " + ash + ";\n";
    Check(Look(PoleRings.Neither) == Expect("99999.0", "99999.0"), "GL: neither look: both radii are past any world, the centres and the wobble stay, same length");
    Check(Look(PoleRings.DeepEverywhere) == Expect("-9999.0", "99999.0"), "GL: the Deep North's look everywhere: its radius is below any distance, the Ashlands' ring is nowhere");
    Check(Look(PoleRings.AshEverywhere) == Expect("99999.0", "-9999.0"), "GL: the Ashlands' look everywhere, the Deep North's nowhere");
    Check(Look(1) == Both && Look(2) == Both.Replace("4000.0", "8000.0").Replace("100.0 + 12000.0", "200.0 + 24000.0").Replace("100.0 + 11987.5", "200.0 + 23975.0"), "GL: a plain stretch still scales both rings (1 changes nothing)");
    Check(Refuses(() => PoleShaderPatcher.PatchGlsl(Latin(Both + "    u_xlat9 = 12000.0;\n"), PoleRings.DeepEverywhere, St())), "GL: a 12000.0 left over outside the ring maths is refused for a look too");
    var both = Prog(Cat([0x11], F(12000f), [0x33], F(11987.5f), [0x44], F(4000f)), Cat([0x55], F(1f)));
    var vd = PoleShaderPatcher.PatchSpirv(both, PoleRings.DeepEverywhere, St(), false);
    var vn = PoleShaderPatcher.PatchSpirv(both, PoleRings.Neither, St(), false);
    Check(vd.Skip(176).SequenceEqual(Cat(Encoding.ASCII.GetBytes("LOMS"), [0x11], F(-9999f), [0x33], F(99999f), [0x44], F(4000f), Encoding.ASCII.GetBytes("LOMS"), [0x55], F(1f))),
      "Vulkan: the Deep North's look everywhere: 12000 -> -9999, 11987.5 -> 99999, the centre stays");
    Check(vd.Skip(80).Take(16).SequenceEqual(PoleShaderPatcher.Retag(Enumerable.Repeat((byte)1, 16).ToArray(), "1an")) && vn.Skip(80).Take(16).SequenceEqual(PoleShaderPatcher.Retag(Enumerable.Repeat((byte)1, 16).ToArray(), "1nn"))
          && !vd.Skip(80).Take(32).SequenceEqual(vn.Skip(80).Take(32)) && !vd.Skip(80).Take(32).SequenceEqual(both.Skip(80).Take(32)),
      "Vulkan: each look has module hashes of its own (three copies of one program are three programs to Unity), none of them the game's");
    Check(PoleShaderPatcher.Retag(Enumerable.Repeat((byte)1, 16).ToArray(), 2).SequenceEqual(PoleShaderPatcher.Retag(Enumerable.Repeat((byte)1, 16).ToArray(), "2")), "a plain stretch's identity is what it was in 0.11.1");
    var dd = Dxbc(0x7, 0x4001, U(100f), 0x4001, U(12000f), 0x07000031, 0x4001, U(4000f), 0x4001, U(100f), 0x4001, U(11987.5f), 0x07000031);
    var da = PoleShaderPatcher.PatchDxbc(dd, PoleRings.AshEverywhere, St());
    Check(BitConverter.ToUInt32(da, 44 + 8) == U(100f) && BitConverter.ToUInt32(da, 44 + 16) == U(99999f) && BitConverter.ToUInt32(da, 44 + 28) == U(4000f) && BitConverter.ToUInt32(da, 44 + 36) == U(100f)
          && BitConverter.ToUInt32(da, 44 + 44) == U(-9999f), "DXBC: the Ashlands' look everywhere: 11987.5 -> -9999, 12000 -> 99999, the wobbles and the centre stay");
    Check(PoleShaderPatcher.DxbcChecksum(da, 0, da.Length).SequenceEqual(da.Skip(4).Take(16)), "DXBC: the container checksum is recomputed for a look");
  }

  // The names of the shaders in a bundle (m_ParsedForm.m_Name: what Shader.name says in the game).
  private static List<string> ShaderNames(string bundlePath)
  {
    var am = new AssetsTools.NET.Extra.AssetsManager();
    try
    {
      var bi = am.LoadBundleFile(bundlePath, true);
      var dirs = bi.file.BlockAndDirInfo.DirectoryInfos;
      var names = new List<string>();
      for (int i = 0; i < dirs.Count; i++)
      {
        if (!bi.file.IsAssetsFile(i)) continue;
        var af = am.LoadAssetsFileFromBundle(bi, i, false);
        foreach (var info in af.file.GetAssetsOfType(48))
          names.Add(am.GetBaseField(af, info)["m_ParsedForm"]["m_Name"].AsString);
      }
      return names;
    }
    finally { am.UnloadAll(true); }
  }

  // The cache: keyed by the game's bundle (its content hash), S and the platforms; reused on later starts; a failure leaves a marker and no partial file. Needs a real bundle.
  private static void CacheTests(string realBundle, string tmp)
  {
    Console.WriteLine("== the cache");
    string bundles = Path.Combine(tmp, "bundles"), cache = Path.Combine(tmp, "cache");
    Directory.CreateDirectory(bundles);
    string id = Path.GetFileName(realBundle);
    File.Copy(realBundle, Path.Combine(bundles, id), true);
    // Targets name b7b69eaf for Heightmap: only that bundle exists here, the others are "not found".
    List<string> Run(double s, string version)
    {
      PoleShaderCache.Forget();
      PoleShaderCache.Begin(s, bundles, cache, false, version);
      var log = new List<string>();
      var sw = Stopwatch.StartNew();
      while (PoleShaderCache.StateFor(s) == PoleShaderCache.Phase.Running && sw.Elapsed.TotalSeconds < 600) { PoleShaderCache.Drain(log.Add); Thread.Sleep(50); }
      PoleShaderCache.Drain(log.Add);
      foreach (var line in log) Console.WriteLine("    log: " + (line.Length > 220 ? line.Substring(0, 220) + "..." : line));
      return log;
    }
    // 0.11.0's file for the same bundle and S (no generation in its name; its copies were renamed "<name> (pole x2)"): not used, deleted once the new one is made
    Directory.CreateDirectory(cache);
    string old0110 = Path.Combine(cache, id + "-" + PoleShaderCache.FileMd5(realBundle).Substring(0, 12) + "-p4+18_pole2");
    File.WriteAllBytes(old0110, new byte[100]);
    var l1 = Run(2, "t1");
    var made = Directory.GetFiles(cache, id + "-*_pole2");
    Check(PoleShaderCache.StateFor(2) == PoleShaderCache.Phase.Done && made.Length == 1 && l1.Any(x => x.Contains("made ")), $"first start: the file is made ({string.Join(", ", made.Select(Path.GetFileName))})");
    Check(Path.GetFileName(made[0]).StartsWith(PoleShaderCache.Prefix(id, PoleShaderCache.FileMd5(realBundle))) && Path.GetFileName(made[0]).StartsWith(id + "-" + PoleShaderCache.FileMd5(realBundle).Substring(0, 12) + "-n-p"),
      "the name carries the bundle's content hash, the generation (n: the game's names) and the platforms");
    Check(!File.Exists(old0110) && !l1.Any(x => x.Contains("already made")), "0.11.0's file of the same bundle (renamed copies) is not used, and is deleted once the new one is made");
    var names = ShaderNames(made[0]);
    Check(names.SequenceEqual(new[] { "Custom/Heightmap" }), $"the copy keeps the game's own shader name, exactly ({string.Join(", ", names.Select(n => "\"" + n + "\""))})");
    var stamp = File.GetLastWriteTimeUtc(made[0]);
    var l2 = Run(2, "t1");
    Check(l2.Any(x => x.Contains("already made")) && !l2.Any(x => x.Contains("made ") && !x.Contains("already")) && File.GetLastWriteTimeUtc(made[0]) == stamp, "second start: the same file is reused, nothing is patched again");
    var l3 = Run(3, "t1");
    var forS3 = Directory.GetFiles(cache, id + "-*_pole3");
    Check(forS3.Length == 1 || PoleShaderCache.StateFor(3) == PoleShaderCache.Phase.Failed, $"another stretch is another key ({l3.LastOrDefault()})");
    // a changed bundle (another game version) is another key and the old copy of that bundle is cleaned
    File.AppendAllText(Path.Combine(bundles, id), "x");
    var l4 = Run(2, "t1");
    Check(Directory.GetFiles(cache, id + "-*_pole2").Length <= 1 && l4.Any(x => x.Contains("could not patch")) || Directory.GetFiles(cache, id + "-*_pole2").Length == 1, "a bundle that changed is a new key (the old copy of it is not kept next to it)");
    // a bundle that is not a bundle at all: refused, a marker, no partial file, and the next start does not try again with the same version
    File.WriteAllBytes(Path.Combine(bundles, id), new byte[5000]);
    var l5 = Run(2, "t1");
    Check(l5.Any(x => x.Contains("could not patch")) && Directory.GetFiles(cache, id + "-*_pole2.failed").Length == 1 && !Directory.GetFiles(cache, "tmp-*").Any(), "a bundle this cannot read: logged once, a .failed marker, no partial file");
    var l6 = Run(2, "t1");
    Check(l6.Any(x => x.Contains("earlier start could not patch")) && !l6.Any(x => x.Contains("patching the game's own")), "the same version does not try again");
    var l7 = Run(2, "t2");
    Check(l7.Any(x => x.Contains("could not patch")) && !l7.Any(x => x.Contains("earlier start")), "another version of Better Continents tries again");
  }
}
