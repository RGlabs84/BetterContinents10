// Added by Wubarrk on 2026-10-06 for 16k worlds (0.10.3).
// SPDX-License-Identifier: MIT
//
// What 16384 px maps ask of the code around the tiles, at sizes a test can afford: a picture too large is refused from its
// header, the location map's sparse pixels find the pins the whole array did, a settings package is handled without the copies
// ZPackage makes and refused with a message past its limit, and the stream's room is the size of the last package.
// The maps themselves at 16384 px are "big" (below).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BetterContinents;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using UnityEngine;
using BC = BetterContinents.BetterContinents;

internal static partial class Program
{
  // A PNG header and nothing else: its signature and an IHDR of this size (16-bit grey).
  private static byte[] HeaderOnlyPng(int width, int height)
  {
    var ihdr = new byte[13];
    void Be(int at, int v) { ihdr[at] = (byte)(v >> 24); ihdr[at + 1] = (byte)(v >> 16); ihdr[at + 2] = (byte)(v >> 8); ihdr[at + 3] = (byte)v; }
    Be(0, width);
    Be(4, height);
    ihdr[8] = 16;
    ihdr[9] = 0;
    using var stream = new MemoryStream();
    stream.Write([137, 80, 78, 71, 13, 10, 26, 10]);
    stream.Write([0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R']);
    stream.Write(ihdr);
    var crc = Crc32.Compute([(byte)'I', (byte)'H', (byte)'D', (byte)'R', .. ihdr], 0, 17);
    stream.Write([(byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc]);
    return stream.ToArray();
  }

  // Max Map Size ([07 BetterContinents.Misc]): this machine's limit on the pictures it reads, 4096, 8192 or 16384 (the
  // default). A world's own maps, read from its settings, are never held to it.
  private static void MaxMapSizeSetting()
  {
    Section("Max Map Size: the largest picture this machine reads (4096, 8192 or 16384), never a world's own maps");
    var saved = BC.ConfigMaxMapSize;
    try
    {
      var cfg = new BepInEx.Configuration.ConfigFile(Path.Combine(Work, "max-map-size.cfg"), false);
      BC.ConfigMaxMapSize = cfg.Bind("07 BetterContinents.Misc", "Max Map Size", ImageMapBase.LargestMapSize,
        new BepInEx.Configuration.ConfigDescription("test", new BepInEx.Configuration.AcceptableValueList<int>(4096, 8192, 16384)));
      C(ImageMapBase.MaxMapSize == 16384 && ImageMapBase.LargestMapSize == 16384, "16384 by default, the largest Better Continents reads at all");
      BC.ConfigMaxMapSize.Value = 8192;
      var over = WriteMap("over-8192.png", HeaderOnlyPng(8193, 8193));
      var wide = WriteMap("wide-8192.png", HeaderOnlyPng(8193, 16));
      var at = WriteMap("at-8192.png", HeaderOnlyPng(8192, 8192));
      var tall = WriteMap("tall-8192.png", HeaderOnlyPng(16, 8193));
      foreach (var (name, path) in new[] { ("8193 px square", over), ("8193 x 16", wide), ("16 x 8193", tall) })
      {
        lock (LogHandler.Lines) LogHandler.Lines.Clear();
        var made = new ImageMapBase[] { ImageMapFloat.Create(path, ImageMapFloat.HeightAlpha.None), ImageMapBiome.Create(path), ImageMapSpawn.Create(path) };
        string[] lines;
        lock (LogHandler.Lines) lines = LogHandler.Lines.Where(l => l.Contains("largest map")).ToArray();
        C(ImageMapBase.MaxMapSize == 8192 && made.All(m => m == null) && lines.Length == made.Length && lines[0].Contains("8192 x 8192") && lines[0].Contains("Max Map Size"),
          $"at 8192, a {name} picture is refused, and the log names the setting (\"{lines.FirstOrDefault()?.Substring(0, Math.Min(150, lines[0].Length))}...\")");
      }
      lock (LogHandler.Lines) LogHandler.Lines.Clear();
      ImageMapFloat.Create(at, ImageMapFloat.HeightAlpha.None);
      string[] none;
      lock (LogHandler.Lines) none = LogHandler.Lines.Where(l => l.Contains("largest map")).ToArray();
      C(none.Length == 0, "an 8192 px picture passes the size check");
      BC.ConfigMaxMapSize.Value = 4096;
      var saved4100 = Png(4100, (x, y) => new L16((ushort)((x + y) & 0xFFFF)), SixLabors.ImageSharp.Formats.Png.PngColorType.Grayscale, SixLabors.ImageSharp.Formats.Png.PngBitDepth.Bit16);
      var fromSettings = ImageMapFloat.Create(saved4100, ImageMapFloat.HeightAlpha.None);
      C(ImageMapBase.MaxMapSize == 4096 && fromSettings != null && fromSettings.Size == 4100, "at 4096, a world's saved 4100 px picture is read as it always was");
      // Its alt-biome map is held to the format's own 16384, not to this machine's setting; a new picture of that size is refused.
      var savedAlt = new ImageMapAltBiome { Size = 4100, Map = new byte[4100 * 4100] }.ToBlock();
      ImageMapAltBiome altBack = null;
      try { altBack = ImageMapAltBiome.FromBlock(savedAlt); }
      catch (InvalidDataException) { }
      C(altBack is { Size: 4100 }, "at 4096, a world's saved 4100 px alt-biome map is read as it always was");
      lock (LogHandler.Lines) LogHandler.Lines.Clear();
      var newAlt = ImageMapAltBiome.Create(WriteMap("altbiomemap.png", HeaderOnlyPng(4100, 4100)));
      string[] altRefused;
      lock (LogHandler.Lines) altRefused = LogHandler.Lines.Where(l => l.Contains("largest map")).ToArray();
      C(newAlt == null && altRefused.Length == 1 && altRefused[0].Contains("4096"), "while a new 4100 px alt-biome picture is refused at 4096");
    }
    finally
    {
      BC.ConfigMaxMapSize = saved;
    }
    C(ImageMapBase.MaxMapSize == 16384, "with the config not bound (the offline harness, a client that never read it) the limit is 16384");
  }

  private static void LargeSizes()
  {
    Section("a picture larger than 16384 px is refused from its header, with a message");
    var big = WriteMap("too-big.png", HeaderOnlyPng(16385, 16385));
    var wide = WriteMap("too-wide.png", HeaderOnlyPng(20000, 8));
    var tall = WriteMap("too-tall.png", HeaderOnlyPng(8, 20000));
    var full = WriteMap("full.png", HeaderOnlyPng(16384, 16384));
    C(ImageMapBase.PictureSize(big) == (16385, 16385) && ImageMapBase.PictureSize(full) == (16384, 16384) && ImageMapBase.MaxMapSize == 16384,
      "the size is read from the first 24 bytes of the file; 16384 is the largest");
    var jpeg = Path.Combine(Work, "not-a-png.jpg");
    using (var image = new Image<Rgb24>(40, 30))
      image.SaveAsJpeg(jpeg);
    var text = Path.Combine(Work, "not-a-picture.png");
    File.WriteAllText(text, "this is no picture at all, only text that is long enough to be read as a header");
    C(ImageMapBase.PictureSize(jpeg) == (40, 30) && ImageMapBase.PictureSize(text) == null,
      "a JPEG's size comes from ImageSharp's reading of its start, and a file that is no picture has none");
    // A file that cannot be opened (held by another program) or is not there has no size either, and is no exception: a new world's Compact Maps
    // check asks every map file that exists.
    var held = WriteMap("held.png", HeaderOnlyPng(8193, 8193));
    using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None))
    {
      bool blocked;
      try { using var probe = File.OpenRead(held); blocked = false; }
      catch (IOException) { blocked = true; }
      (int Width, int Height)? heldSize = (1, 1);
      string raised = null;
      try { heldSize = ImageMapBase.PictureSize(held); }
      catch (Exception e) { raised = e.GetType().Name; }
      C(blocked && raised == null && heldSize == null, "a file that cannot be opened has no size, and raises nothing" + (raised == null ? "" : $" (it raised {raised})"));
    }
    C(ImageMapBase.PictureSize(held) == (8193, 8193) && ImageMapBase.PictureSize(Path.Combine(Work, "no-such-picture.png")) == null, "the same file readable again has its size; one that is not there has none");
    foreach (var (name, path) in new[] { ("a 16385 px square", big), ("20000 x 8", wide), ("8 x 20000", tall) })
    {
      lock (LogHandler.Lines) LogHandler.Lines.Clear();
      var made = new ImageMapBase[]
      {
        ImageMapFloat.Create(path, ImageMapFloat.HeightAlpha.None), ImageMapFloat.Create(path, false, compact: true), ImageMapBiome.Create(path),
        ImageMapSpawn.Create(path), ImageMapPaint.Create(path), ImageMapTerrain.Create(path), ImageMapLocation.Create(path), ImageMapAltBiome.Create(path),
      };
      string[] lines;
      lock (LogHandler.Lines) lines = LogHandler.Lines.Where(l => l.Contains("largest map")).ToArray();
      C(made.All(m => m == null) && lines.Length == made.Length && lines[0].Contains("16384") && lines[0].Contains(Path.GetFileName(path)),
        $"{name}: no map of any kind is made, and each says so (\"{lines.FirstOrDefault()?.Substring(0, Math.Min(150, lines[0].Length))}...\")");
    }
    lock (LogHandler.Lines) LogHandler.Lines.Clear();
    // 16384 is allowed: this one has no data, so it fails as a damaged picture would, not as a large one (and allocates nothing).
    var empty = ImageMapFloat.Create(full, ImageMapFloat.HeightAlpha.None);
    string[] errors;
    lock (LogHandler.Lines) errors = LogHandler.Lines.Where(l => l.Contains("Cannot load texture")).ToArray();
    C(empty == null && errors.Length == 1 && !LogHandler.Lines.Any(l => l.Contains("largest map")), "a 16384 px header passes the size check (the picture then fails to read as a damaged one does)");
    // A map made from a world's own settings is never refused for its size.
    var pixels = Png(8, (x, y) => new L16((ushort)(x * 1000)), SixLabors.ImageSharp.Formats.Png.PngColorType.Grayscale, SixLabors.ImageSharp.Formats.Png.PngBitDepth.Bit16);
    C(ImageMapFloat.Create(pixels, ImageMapFloat.HeightAlpha.None) != null, "a world's saved picture is read as it always was");
  }

  // ImageMapLocation before the sparse pixels: every pixel in an array, found one area at a time (the same flood fill, the
  // same scan), each area's pin at the pixel nearest its middle. The pins per colour, in the order they were found.
  private static Dictionary<(byte, byte, byte, byte), List<Vector2>> OldPins(Rgba32[] pixels, int size)
  {
    var black = new Color32(0, 0, 0, 255);
    var colours = pixels.Select(p => new Color32(p.R, p.G, p.B, p.A)).ToArray();
    int Index(int x, int y) => y * size + x;
    bool Compare(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;
    var result = new Dictionary<(byte, byte, byte, byte), List<Vector2>>();
    var q = new Queue<(int x, int y)>();
    for (int y = 0; y < size; y++)
      for (int x = 0; x < size; x++)
      {
        var color = colours[Index(x, y)];
        if (color.r == 0 && color.g == 0 && color.b == 0 && color.a == 255)
          continue;
        var area = new List<Vector2Int>();
        var source = color;
        q.Clear();
        colours[Index(x, y)] = black;
        q.Enqueue((x, y));
        while (q.Count > 0)
        {
          var (px, py) = q.Dequeue();
          area.Add(new Vector2Int(px, py));
          foreach (var (nx, ny) in new[] { (px + 1, py), (px - 1, py), (px, py + 1), (px, py - 1) })
            if (nx >= 0 && nx < size && ny >= 0 && ny < size && Compare(colours[Index(nx, ny)], source))
            {
              colours[Index(nx, ny)] = black;
              q.Enqueue((nx, ny));
            }
        }
        var pin = new ImageMapLocation { Size = size }.PinPosition(ImageMapLocation.Middle(area));
        var key = (color.r, color.g, color.b, color.a);
        if (!result.TryGetValue(key, out var list))
          result[key] = list = [];
        list.Add(pin);
      }
    return result;
  }

  private static void LocationMaps()
  {
    Section("the location map's sparse pixels find the pins the whole array did");
    foreach (int size in new[] { 1, 5, 127, 128, 129, 300, 520 })
    {
      var random = new System.Random(size);
      var palette = new[] { new Rgba32(255, 0, 0), new Rgba32(0, 255, 0), new Rgba32(255, 153, 0), new Rgba32(0, 0, 255), new Rgba32(255, 255, 0), new Rgba32(1, 1, 1) };
      var pixels = new Rgba32[size * size];
      for (int i = 0; i < pixels.Length; i++)
        pixels[i] = new Rgba32(0, 0, 0, 255);
      void Disc(int cx, int cy, int radius, Rgba32 colour)
      {
        for (int y = Math.Max(0, cy - radius); y <= Math.Min(size - 1, cy + radius); y++)
          for (int x = Math.Max(0, cx - radius); x <= Math.Min(size - 1, cx + radius); x++)
            if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius)
              pixels[y * size + x] = colour;
      }
      for (int k = 0; k < Math.Max(1, size / 12); k++)
        Disc(random.Next(size), random.Next(size), random.Next(1, Math.Max(2, size / 14)), palette[random.Next(palette.Length)]);
      // Pins across the tile borders at 127 / 128, and one in the corner.
      foreach (int edge in new[] { 128, 256, 384 })
        if (edge < size)
          Disc(edge - 1, edge, 6, palette[1]);
      Disc(0, 0, 3, palette[2]);
      Disc(size - 1, size - 1, 3, palette[3]);
      if (size >= 20)
        for (int y = 10; y < 14; y++)
          for (int x = 10; x < 14; x++)
            pixels[y * size + x] = new Rgba32(10, 10, 10, 0);
      var legend = string.Join("\n", palette.Select((p, i) => $"Pin{i}: {p.R},{p.G},{p.B}").Append("Clear: 10,10,10").Append("Backdrop: 0,0,0,255"));
      var path = WriteMap("locationmap.png", Png(size, (x, y) => pixels[(size - 1 - y) * size + x], SixLabors.ImageSharp.Formats.Png.PngColorType.RgbWithAlpha, SixLabors.ImageSharp.Formats.Png.PngBitDepth.Bit8), legend.Replace("\n", "|"));
      var map = ImageMapLocation.Create(path, exactPins: true);
      var old = OldPins(pixels, size);
      var names = map.LegendColors;
      bool same = true;
      string why = "";
      foreach (var (key, pins) in old)
      {
        var name = names.Where(kv => kv.Value.r == key.Item1 && kv.Value.g == key.Item2 && kv.Value.b == key.Item3).Select(kv => kv.Key).Reverse().FirstOrDefault();
        if (name == null)
          continue;
        var got = map.GetAllSpawns(name).ToList();
        // Colours that share a legend name are dealt out among them; here each colour has a name of its own (the last wins).
        if (names.Count(kv => kv.Value.r == key.Item1 && kv.Value.g == key.Item2 && kv.Value.b == key.Item3) == 1 && !pins.SequenceEqual(got))
        {
          same = false;
          why = $"{name}: {pins.Count} pins against {got.Count}";
        }
      }
      C(same && map.RemainingAreas.Count > 0, $"{size} px: every pin of every colour, in the order they were found, as the whole array found them" + (same ? "" : $" ({why})"));
    }

    // Pins of one pixel, on the first pixel of a tile column (x = 0, 128, 256, ...) among others: the scan steps over a tile with nothing in it by
    // its width, and must not step over the first pixel of the next.
    {
      const int size = 520;
      var pins = new (int x, int y)[] { (0, 3), (128, 3), (256, 3), (384, 3), (512, 3), (128, 200), (256, 450), (0, 519), (517, 519), (129, 300) };
      var red = new Rgba32(255, 0, 0, 255);
      var black = new Rgba32(0, 0, 0, 255);
      var png = Png(size, (x, y) => pins.Any(p => p.x == x && p.y == size - 1 - y) ? red : black, SixLabors.ImageSharp.Formats.Png.PngColorType.RgbWithAlpha, SixLabors.ImageSharp.Formats.Png.PngBitDepth.Bit8);
      var pinMap = ImageMapLocation.Create(WriteMap("pins520.png", png, "Pin0: 255,0,0|Backdrop: 0,0,0,255"), exactPins: true);
      var want = pins.OrderBy(p => p.y).ThenBy(p => p.x).Select(p => new Vector2(p.x / (float)(size - 1), p.y / (float)(size - 1))).ToList();
      var found = pinMap?.GetAllSpawns("Pin0").ToList() ?? [];
      C(found.SequenceEqual(want), $"{want.Count} one-pixel pins, five of them on the first pixel of a tile column: {found.Count} found, in the order the scan finds them");
    }
  }

  // The bytes of a package that holds an int and then these bytes as they are (a block's length, and a block).
  private static byte[] PackageOf(int first, params byte[] rest)
  {
    var pkg = new ZPackage();
    pkg.Write(first);
    foreach (var b in rest)
      pkg.Write(b);
    return pkg.GetArray();
  }

  private static void PackageTests()
  {
    Section("a settings package without ZPackage's copies, refused with a message past its limit");
    var pkg = new ZPackage();
    var random = new System.Random(8);
    var data = new byte[100_000];
    random.NextBytes(data);
    pkg.Write(12);
    pkg.Write(data);
    pkg.Write("a string");
    var buffer = PackageBytes.Buffer(pkg, out int length);
    C(length == pkg.GetArray().Length && buffer.Length >= length && buffer.Take(length).SequenceEqual(pkg.GetArray()), "the package's own buffer holds the same bytes GetArray copies");
    C(PackageBytes.Hash(pkg).SequenceEqual(pkg.GenerateHash()) && PackageBytes.Hash(buffer, length).SequenceEqual(pkg.GenerateHash()),
      "its SHA-512 is GenerateHash's");
    C(BC.ZNetPatch.WorldCache.PackageID(pkg) == BC.ZNetPatch.WorldCache.PackageID(pkg.GetArray(), length)
      && BC.ZNetPatch.WorldCache.PackageID(pkg).Length == 32, "and so is the cache's id, from the package or from its bytes");
    // The join: the server hashes the first `length` bytes of the package's buffer (longer than the package: a hash of the whole buffer would
    // never be the one the client works out over the bytes it received) and sends it; the client hashes what it received. 0.10.2's hash, so
    // that a client and a server of two versions agree.
    int OldHash(byte[] bytes) { unchecked { int hash = 17; foreach (var b in bytes) hash = hash * 31 + b.GetHashCode(); return hash; } }
    var received = pkg.GetArray();
    var prefixOnly = new byte[length + 1000];
    Array.Copy(received, prefixOnly, length);
    new System.Random(11).NextBytes(prefixOnly.AsSpan(length));
    C(buffer.Length > length && BC.ZNetPatch.GetHashCode(buffer, length) == BC.ZNetPatch.GetHashCode(received)
      && BC.ZNetPatch.GetHashCode(prefixOnly, length) == OldHash(received) && BC.ZNetPatch.GetHashCode(received) == OldHash(received),
      "the join's hash: the first `length` bytes of the package's buffer hash as the bytes the client receives, as 0.10.2 hashed them, whatever follows them in the buffer");
    C(BC.ZNetPatch.GetHashCode(new byte[0]) == 17 && BC.ZNetPatch.GetHashCode<byte>(null!) == 0 && BC.ZNetPatch.GetHashCode(received, 0) == 17 && BC.ZNetPatch.GetHashCode(received, 1) == OldHash(received[..1]),
      "and the hash of nothing is 17, of no array 0");
    // The download bar: bytes received * 100 / the total, in a long (a 16384 px world is over 50 MB, and 21,474,837 bytes * 100 passes an int).
    C(BC.ZNetPatch.Percent(21_474_837, 52_606_940) == 40 && BC.ZNetPatch.Percent(52_606_940, 52_606_940) == 100 && BC.ZNetPatch.Percent(1_500_000_000, 1_500_000_000) == 100
      && BC.ZNetPatch.Percent(0, 52_606_940) == 0 && BC.ZNetPatch.Percent(50, 100) == 50 && BC.ZNetPatch.Percent(0, 0) == 0,
      "the download's progress: 21,474,837 of 52,606,940 bytes is 40 %, the whole package 100 %, and no total yet 0 %");
    using (var stream = new MemoryStream(pkg.GetArray()))
    {
      var back = PackageBytes.Read(stream, length);
      C(back.ReadInt() == 12 && back.ReadByteArray().SequenceEqual(data) && back.ReadString() == "a string", "a package read from a stream reads back as it was written");
    }
    bool refused = false;
    try { PackageBytes.Read(new MemoryStream(new byte[10]), 11); } catch (EndOfStreamException) { refused = true; }
    bool negative = false;
    try { PackageBytes.Read(new MemoryStream(new byte[10]), -1); } catch (InvalidDataException) { negative = true; }
    C(refused && negative, "a package longer than its stream, or of a negative length, is refused");
    // A block in a package (a map's tiles) that claims more bytes than the package has, or a negative number, is refused before anything is read of it.
    var blockOk = PackageBytes.ReadBlock(new ZPackage(PackageOf(4, 1, 2, 3, 4)));
    int blocksRefused = 0;
    foreach (int claim in new[] { 5, 100, -1, int.MaxValue })
    {
      try { PackageBytes.ReadBlock(new ZPackage(PackageOf(claim, 1, 2, 3, 4))); }
      catch (EndOfStreamException) { blocksRefused++; }
      catch (Exception) { }
    }
    C(blockOk.Length == 4 && blocksRefused == 4, $"a block that ends beyond its package is refused ({blocksRefused} of 4), one that fits is read ({blockOk.Length} bytes)");

    // The cache writes and reads the bytes it was given.
    var dir = Path.Combine(Work, "cache");
    Directory.CreateDirectory(dir);
    BC.ZNetPatch.WorldCache.WorldCachePath = dir;
    var id = BC.ZNetPatch.WorldCache.Add(buffer, length);
    var cached = BC.ZNetPatch.WorldCache.LoadCacheItem(id);
    C(id == BC.ZNetPatch.WorldCache.PackageID(pkg) && File.ReadAllBytes(BC.ZNetPatch.WorldCache.GetCachePath(id)).SequenceEqual(pkg.GetArray()) && cached.GetArray().SequenceEqual(pkg.GetArray()),
      "the cache writes exactly the package's bytes under its id, and reads them back");

    // The limit: a world whose settings pass it says which map it was writing, instead of the stream failing.
    var world = World(120, alpha: false, compact: false);
    int normal = Save(world, false, 12).Length;
    int limit = PackageBytes.Limit;
    try
    {
      PackageBytes.Limit = normal / 3;
      string message = null;
      try { Save(world, false, 12); } catch (WorldTooLargeException e) { message = e.Message; }
      C(message != null && message.Contains("come to") && message.Contains("Compact Maps") && message.Contains("map") && !message.Contains(" 0 MB"), $"settings past the limit are refused with a message ({message})");
      PackageBytes.Limit = normal + 10;
      C(Save(world, false, 12).Length == normal, "and settings just inside it are saved");

      // The limit counts what is about to be written too: with 100 bytes to spare, 100 more fit and 101 do not.
      var spare = new ZPackage();
      spare.Write(new byte[1000]);
      PackageBytes.Buffer(spare, out int have);
      PackageBytes.Limit = have + 100;
      bool Refuses(long upcoming)
      {
        try { PackageBytes.Guard(spare, "the map", upcoming); return false; }
        catch (WorldTooLargeException) { return true; }
      }
      C(!Refuses(0) && !Refuses(100) && Refuses(101) && Refuses(1_000_000), "the bytes about to be written are counted: 100 more fit, 101 do not");
      // A compact world's tiles are checked as each block is written (its size is known only then).
      var compactWorld = World(120, alpha: false, compact: true);
      PackageBytes.Limit = limit;
      int compactNormal = Save(compactWorld, false, 12).Length;
      PackageBytes.Limit = compactNormal / 3;
      string tiledMessage = null;
      try { Save(compactWorld, false, 12); } catch (WorldTooLargeException e) { tiledMessage = e.Message; }
      C(tiledMessage != null && tiledMessage.Contains("map"), $"a compact world's settings past the limit are refused too ({tiledMessage})");
    }
    finally
    {
      PackageBytes.Limit = limit;
    }
    // The stream's room is the last package's size: a second save does not grow the stream by doubling.
    var again = new ZPackage();
    world.Serialize(again, false, true, 12);
    var room = PackageBytes.Buffer(again, out int again_length);
    C(room.Length <= normal + 8192 && again_length == normal, $"the second package starts with the room the first took ({room.Length:N0} for {normal:N0})");
    C(PackageBytes.MaxLength < int.MaxValue / 1000 * 800 && PackageBytes.MaxLength > 1_000_000_000, "the limit leaves room below the stream's own (2.1 GB) for the next map");
  }
}
