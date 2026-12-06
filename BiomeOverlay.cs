// Added by Wubarrk on 2026-11-24 for the BiomeUpgrade adapter (0.11.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BetterContinents;

// A sparse layer that paints one biome onto a Better Continents world that already exists: the region where The Wastes (or any other
// biome mod's biome) is to appear, as a bit per cell on a square grid that spans the world's maps (TotalSize metres across, centred on
// the world's centre, row 0 in the south). It never touches the world's own maps or settings: GetBiome reads it in front of them, but
// only where BiomeUpgrade says the ground is not explored (BiomeOverlayStore.Gate), so what a player has seen stays as it was.
//
// Saved as runs per row (a region is a few big blobs, not noise), with a checksum, in a section of the world's upgrade sidecar
// (UpgradeSidecar). The format is versioned and read with ">=": a later version that appends fields after the ones this one knows
// still reads here, the extra bytes ignored.
internal sealed class BiomeOverlay
{
  public const int FormatVersion = 1;
  private static readonly byte[] Magic = [(byte)'B', (byte)'C', (byte)'U', (byte)'O'];

  // The biome's name in Expand World Data's yaml ("wastes"), which resolves to a flag of the game's now (Biome).
  public readonly string BiomeName;
  // World metres the grid spans, and cells per side.
  public readonly float TotalSize;
  public readonly int Size;
  // Cells set: how many of Size * Size.
  public readonly long Count;
  private readonly ulong[] bits;

  private BiomeOverlay(string biomeName, float totalSize, int size, ulong[] bits, long count)
  {
    BiomeName = biomeName;
    TotalSize = totalSize;
    Size = size;
    this.bits = bits;
    Count = count;
  }

  public float CellMetres => TotalSize / Size;

  // The overlay of the cells for which inside(column, row) is true.
  public static BiomeOverlay FromMask(string biomeName, float totalSize, int size, Func<int, int, bool> inside)
  {
    Validate(biomeName, totalSize, size);
    var bits = new ulong[((long)size * size + 63) / 64];
    long count = 0;
    for (int row = 0; row < size; row++)
      for (int col = 0; col < size; col++)
        if (inside(col, row))
        {
          long i = (long)row * size + col;
          bits[i >> 6] |= 1UL << (int)(i & 63);
          count++;
        }
    return new BiomeOverlay(biomeName, totalSize, size, bits, count);
  }

  private static void Validate(string biomeName, float totalSize, int size)
  {
    if (string.IsNullOrWhiteSpace(biomeName))
      throw new ArgumentException("an overlay needs a biome name", nameof(biomeName));
    if (!(totalSize > 0f) || float.IsInfinity(totalSize))
      throw new ArgumentOutOfRangeException(nameof(totalSize));
    if (size < 1 || size > MaxSize)
      throw new ArgumentOutOfRangeException(nameof(size), $"an overlay is 1 to {MaxSize} cells across");
  }

  // 8192 cells across is 8 MB of bits; the world's maps go to 16384 px, and a cell of two or three map pixels is fine for a region.
  public const int MaxSize = 8192;

  // Whether the position (world metres, x east, z north) is in the region. No allocation, no Unity API: callable from any thread.
  public bool Contains(float x, float z)
  {
    float u = x / TotalSize + 0.5f, v = z / TotalSize + 0.5f;
    if (!(u >= 0f) || !(v >= 0f) || u >= 1f || v >= 1f)
      return false;
    int col = (int)(u * Size), row = (int)(v * Size);
    if (col >= Size) col = Size - 1;
    if (row >= Size) row = Size - 1;
    long i = (long)row * Size + col;
    return (bits[i >> 6] & (1UL << (int)(i & 63))) != 0;
  }

  internal bool Cell(int column, int row)
  {
    long i = (long)row * Size + column;
    return (bits[i >> 6] & (1UL << (int)(i & 63))) != 0;
  }

  // Same cells, same biome, same span?
  public bool SameAs(BiomeOverlay other)
  {
    if (other.Size != Size || other.TotalSize != TotalSize || other.Count != Count || !string.Equals(other.BiomeName, BiomeName, StringComparison.OrdinalIgnoreCase))
      return false;
    for (int i = 0; i < bits.Length; i++)
      if (bits[i] != other.bits[i])
        return false;
    return true;
  }

  // ---- the saved form --------------------------------------------------------------------------------------------------------

  public byte[] ToBytes()
  {
    byte[] body;
    using (var ms = new MemoryStream())
    {
      using var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true);
      w.Write(BiomeName);
      w.Write(TotalSize);
      w.Write(Size);
      long rows = 0;
      var rowRuns = new List<(int Row, List<(int Gap, int Length)> Runs)>();
      for (int row = 0; row < Size; row++)
      {
        List<(int, int)>? runs = null;
        int pos = 0;
        int col = 0;
        while (col < Size)
        {
          if (!Cell(col, row)) { col++; continue; }
          int start = col;
          while (col < Size && Cell(col, row)) col++;
          (runs ??= []).Add((start - pos, col - start));
          pos = col;
        }
        if (runs != null)
        {
          rowRuns.Add((row, runs));
          rows++;
        }
      }
      WriteVarint(w, rows);
      int lastRow = 0;
      foreach (var (row, runs) in rowRuns)
      {
        WriteVarint(w, row - lastRow);
        lastRow = row;
        WriteVarint(w, runs.Count);
        foreach (var (gap, length) in runs)
        {
          WriteVarint(w, gap);
          WriteVarint(w, length);
        }
      }
      w.Flush();
      body = ms.ToArray();
    }
    using var output = new MemoryStream();
    using var o = new BinaryWriter(output);
    o.Write(Magic);
    o.Write(FormatVersion);
    o.Write(body.Length);
    o.Write(body);
    o.Write(Crc32.Compute(body, 0, body.Length));
    o.Flush();
    return output.ToArray();
  }

  // Reads what ToBytes wrote (any version from 1 on; bytes after the fields this version knows are ignored). InvalidDataException when the bytes are not an overlay or
  // are damaged.
  public static BiomeOverlay FromBytes(byte[] data)
  {
    try
    {
      using var ms = new MemoryStream(data, false);
      using var r = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true);
      var magic = r.ReadBytes(4);
      if (magic.Length != 4 || magic[0] != Magic[0] || magic[1] != Magic[1] || magic[2] != Magic[2] || magic[3] != Magic[3])
        throw new InvalidDataException("not a biome overlay (wrong magic)");
      int version = r.ReadInt32();
      if (version < 1)
        throw new InvalidDataException($"a biome overlay of format {version}");
      int length = r.ReadInt32();
      if (length < 0 || length > data.Length - ms.Position - 4)
        throw new InvalidDataException("a biome overlay ends early");
      var body = r.ReadBytes(length);
      uint crc = r.ReadUInt32();
      if (Crc32.Compute(body, 0, body.Length) != crc)
        throw new InvalidDataException("a biome overlay's checksum does not match (the file is damaged)");
      using var bm = new MemoryStream(body, false);
      using var b = new BinaryReader(bm, Encoding.UTF8, leaveOpen: true);
      var name = b.ReadString();
      float total = b.ReadSingle();
      int size = b.ReadInt32();
      Validate(name, total, size);
      var bits = new ulong[((long)size * size + 63) / 64];
      long count = 0;
      long rows = ReadVarint(b);
      int row = 0;
      for (long k = 0; k < rows; k++)
      {
        row += (int)ReadVarint(b);
        if (row < 0 || row >= size)
          throw new InvalidDataException("a biome overlay has a row outside its grid");
        long runs = ReadVarint(b);
        int col = 0;
        for (long j = 0; j < runs; j++)
        {
          col += (int)ReadVarint(b);
          int len = (int)ReadVarint(b);
          if (col < 0 || len < 0 || col + len > size)
            throw new InvalidDataException("a biome overlay has a run outside its grid");
          for (int c = col; c < col + len; c++)
          {
            long i = (long)row * size + c;
            bits[i >> 6] |= 1UL << (int)(i & 63);
          }
          count += len;
          col += len;
        }
      }
      return new BiomeOverlay(name, total, size, bits, count);
    }
    catch (EndOfStreamException e)
    {
      throw new InvalidDataException("a biome overlay ends early: " + e.Message);
    }
  }

  private static void WriteVarint(BinaryWriter w, long value)
  {
    ulong v = (ulong)value;
    while (v >= 0x80)
    {
      w.Write((byte)(v | 0x80));
      v >>= 7;
    }
    w.Write((byte)v);
  }

  private static long ReadVarint(BinaryReader r)
  {
    ulong result = 0;
    int shift = 0;
    while (true)
    {
      byte b = r.ReadByte();
      result |= (ulong)(b & 0x7F) << shift;
      if ((b & 0x80) == 0)
        return (long)result;
      shift += 7;
      if (shift > 63)
        throw new InvalidDataException("a number in a biome overlay is too long");
    }
  }
}

// The world's upgrade sidecar: the one file BiomeUpgrade's state and Better Continents' overlay live in, beside the world's own
// settings ("BetterContinents") in the world's folder. A file of its own, not a key of the settings: a version of Better Continents
// that does not know of it never opens it (it is no key it must stop at, and no extension the save scanner reads), and the settings
// keep their version, so no converter is needed. Extension-less for the reason the settings file is (see
// BetterContinents.ConfigFileName): the save system's scanner ignores a file with no extension.
//
//   "BCUP" | int format (1) | int length | body | uint crc32(body)
//   body = int sectionCount, then per section: int id | int length | bytes
//
// Sections: 1 = the state BiomeUpgrade saves (opaque bytes, its own versioned format), 2 = the overlay (BiomeOverlay), 3 = a note
// (UTF-8 text: where the overlay's picture came from). A reader of format >= 1 skips the sections it does not know and writes them
// back as they were; a writer of a later format appends sections or fields and still reads here.
internal sealed class UpgradeSidecar
{
  public const string FileName = "BetterContinentsUpgrade";
  public const int FormatVersion = 1;
  private const int SectionState = 1, SectionOverlay = 2, SectionNote = 3;
  private static readonly byte[] Magic = [(byte)'B', (byte)'C', (byte)'U', (byte)'P'];

  // BiomeUpgrade's state bytes (opaque to Better Continents).
  public byte[]? State;
  // The staged or active overlay.
  public BiomeOverlay? Overlay;
  public string Note = "";
  // Sections a later version wrote.
  private readonly SortedDictionary<int, byte[]> unknown = [];
  // The overlay's bytes as read when this version could not parse them: kept and written back, never dropped.
  public byte[]? OverlayAsRead;
  public string? OverlayError;

  public bool IsEmpty => State == null && Overlay == null && OverlayAsRead == null && unknown.Count == 0;

  public static string PathIn(string worldFolder) => worldFolder.TrimEnd('/', '\\') + "/" + FileName;

  public byte[] ToBytes()
  {
    var sections = new SortedDictionary<int, byte[]>(unknown);
    if (State != null) sections[SectionState] = State;
    if (Overlay != null) sections[SectionOverlay] = Overlay.ToBytes();
    else if (OverlayAsRead != null) sections[SectionOverlay] = OverlayAsRead;
    if (Note.Length > 0) sections[SectionNote] = Encoding.UTF8.GetBytes(Note);
    byte[] body;
    using (var ms = new MemoryStream())
    {
      using var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true);
      w.Write(sections.Count);
      foreach (var kv in sections)
      {
        w.Write(kv.Key);
        w.Write(kv.Value.Length);
        w.Write(kv.Value);
      }
      w.Flush();
      body = ms.ToArray();
    }
    using var output = new MemoryStream();
    using var o = new BinaryWriter(output);
    o.Write(Magic);
    o.Write(FormatVersion);
    o.Write(body.Length);
    o.Write(body);
    o.Write(Crc32.Compute(body, 0, body.Length));
    o.Flush();
    return output.ToArray();
  }

  // InvalidDataException when the bytes are not a sidecar or are damaged. A section that does not parse does not fail the file (the others
  // are still good): the overlay's error is kept in OverlayError and its bytes in OverlayAsRead.
  public static UpgradeSidecar FromBytes(byte[] data)
  {
    var result = new UpgradeSidecar();
    try
    {
      using var ms = new MemoryStream(data, false);
      using var r = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true);
      var magic = r.ReadBytes(4);
      if (magic.Length != 4 || magic[0] != Magic[0] || magic[1] != Magic[1] || magic[2] != Magic[2] || magic[3] != Magic[3])
        throw new InvalidDataException("not an upgrade sidecar (wrong magic)");
      int version = r.ReadInt32();
      if (version < 1)
        throw new InvalidDataException($"an upgrade sidecar of format {version}");
      int length = r.ReadInt32();
      if (length < 0 || length > data.Length - ms.Position - 4)
        throw new InvalidDataException("the upgrade sidecar ends early");
      var body = r.ReadBytes(length);
      if (Crc32.Compute(body, 0, body.Length) != r.ReadUInt32())
        throw new InvalidDataException("the upgrade sidecar's checksum does not match (the file is damaged)");
      using var bm = new MemoryStream(body, false);
      using var b = new BinaryReader(bm, Encoding.UTF8, leaveOpen: true);
      int count = b.ReadInt32();
      for (int i = 0; i < count; i++)
      {
        int id = b.ReadInt32();
        int len = b.ReadInt32();
        if (len < 0 || len > body.Length - bm.Position)
          throw new InvalidDataException("a section of the upgrade sidecar ends early");
        var bytes = b.ReadBytes(len);
        switch (id)
        {
          case SectionState:
            result.State = bytes;
            break;
          case SectionOverlay:
            try
            {
              result.Overlay = BiomeOverlay.FromBytes(bytes);
            }
            catch (InvalidDataException e)
            {
              result.OverlayAsRead = bytes;
              result.OverlayError = e.Message;
            }
            break;
          case SectionNote:
            result.Note = Encoding.UTF8.GetString(bytes);
            break;
          default:
            result.unknown[id] = bytes;
            break;
        }
      }
    }
    catch (EndOfStreamException e)
    {
      throw new InvalidDataException("the upgrade sidecar ends early: " + e.Message);
    }
    return result;
  }

  // Reads the sidecar of a world folder; null when there is none. A damaged file is renamed aside to ".bad" (never overwritten, never
  // read again) and reported through `warn`; the world then has no upgrade, which is what its players saw before it.
  public static UpgradeSidecar? Read(string worldFolder, Action<string> warn)
  {
    var path = PathIn(worldFolder);
    if (!File.Exists(path))
    {
      // The main file is missing but a complete ".new" is there: a write that was cut between its two steps (older builds moved the file aside first). Read it.
      var pending = path + ".new";
      if (File.Exists(pending))
      {
        try
        {
          var fromNew = FromBytes(File.ReadAllBytes(pending));
          warn($"{path} is missing; read the finished write {pending} instead.");
          return fromNew;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
        }
      }
      return null;
    }
    try
    {
      return FromBytes(File.ReadAllBytes(path));
    }
    catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
    {
      var old = path + ".old";
      if (e is InvalidDataException && File.Exists(old))
      {
        try
        {
          var fromOld = FromBytes(File.ReadAllBytes(old));
          warn($"{path} is damaged ({e.Message}); read the previous copy {old} instead.");
          return fromOld;
        }
        catch (Exception e2) when (e2 is InvalidDataException or IOException or UnauthorizedAccessException)
        {
        }
      }
      warn($"{path} cannot be read ({e.Message}); the world is treated as having no biome upgrade.");
      return null;
    }
  }

  // Writes the sidecar next to the world's settings: to ".new", then the file itself is replaced and the one it replaces kept as ".old", the same convention the
  // settings use (WorldPatch.SaveWorldFWLDataPostfix).
  public void Write(string worldFolder)
  {
    Directory.CreateDirectory(worldFolder);
    var path = PathIn(worldFolder);
    var fresh = path + ".new";
    var old = path + ".old";
    File.WriteAllBytes(fresh, ToBytes());
    // One replace: the main file is never absent, and the file it replaces becomes ".old" in the same step (File.Move twice left a window with no main file).
    if (File.Exists(path))
      File.Replace(fresh, path, old);
    else
      File.Move(fresh, path);
  }
}
