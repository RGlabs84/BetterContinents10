// Added by Wubarrk on 2026-11-24 for the biome API and the BiomeUpgrade adapter (0.11.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;

namespace BetterContinents;

// How far a point is inside a painted region, for the mods that add a biome (The Wastes' dunes fade towards its border): a signed
// distance field of one region, made once when the map loads and read many times from any thread.
//
// The region is a set of cells on a square grid that spans the world's maps (TotalSize metres across, centred on the world's
// centre, row 0 in the south like every map). The field holds, for each cell, the distance in metres from the cell's middle to the
// border of the region: positive inside (to the nearest cell outside), negative outside (to the nearest cell inside). The border
// lies half a cell from a cell on either side, so a cell next to the border reads 0.5 cell, and the field crosses zero between the
// two. A query reads the four cells around the point and blends them, so EdgeDistance changes smoothly and is exact at cell
// middles; between them it is within a cell of the true distance (CellMetres says how big a cell is).
//
// The distances come from the exact Euclidean distance transform of Felzenszwalb and Huttenlocher ("Distance Transforms of Sampled
// Functions", 2012): two one-dimensional passes of the lower envelope of parabolas, O(cells). Nothing is allocated after Build, the
// arrays are never written again, and a query reads only them and its arguments (no Unity API), so the game's heightmap builder
// threads and the minimap's workers may call it freely.
internal sealed class RegionField
{
  // Cells per side, and the world metres a side spans (the maps').
  public readonly int Size;
  public readonly float TotalSize;
  public float CellMetres => TotalSize / Size;
  // How many cells are in the region (0: no query ever answers inside).
  public readonly long InsideCells;
  // Signed metres per cell, row-major (index = row * Size + column).
  private readonly float[] signed;

  // The largest grid Build is asked for by the game's code: 2048 x 2048 cells is 16 MB of floats, and 10 m a cell on the 21 km maps of a vanilla-sized world.
  public const int DefaultMaxSize = 2048;

  private RegionField(int size, float totalSize, float[] signed, long inside)
  {
    Size = size;
    TotalSize = totalSize;
    this.signed = signed;
    InsideCells = inside;
  }

  // The field of the cells for which inside(column, row) is true; column 0 is the west edge, row 0 the south edge. inside is called once
  // per cell, on the calling thread.
  public static RegionField Build(int size, float totalSize, Func<int, int, bool> inside)
  {
    if (size < 1)
      throw new ArgumentOutOfRangeException(nameof(size));
    if (!(totalSize > 0f) || float.IsInfinity(totalSize))
      throw new ArgumentOutOfRangeException(nameof(totalSize));
    var cells = checked(size * size);
    var isInside = new bool[cells];
    long count = 0;
    for (int row = 0; row < size; row++)
      for (int col = 0; col < size; col++)
        if (inside(col, row))
        {
          isInside[row * size + col] = true;
          count++;
        }
    var field = new float[cells];
    float cell = totalSize / size;
    // The distance of every inside cell to the nearest outside cell, and of every outside cell to the nearest inside cell, each in cells
    // squared. A grid with nothing on the far side has no border to be near: its cells are as far as the whole map.
    var toOutside = SquaredDistances(size, isInside, false);
    var toInside = SquaredDistances(size, isInside, true);
    float whole = totalSize;
    for (int i = 0; i < cells; i++)
    {
      if (isInside[i])
        field[i] = count == cells ? whole : ((float)Math.Sqrt(toOutside[i]) - 0.5f) * cell;
      else
        field[i] = count == 0 ? -whole : -((float)Math.Sqrt(toInside[i]) - 0.5f) * cell;
    }
    return new RegionField(size, totalSize, field, count);
  }

  // Squared distance in cells from each cell to the nearest cell whose isInside equals `target` (0 for such a cell itself).
  private static float[] SquaredDistances(int size, bool[] isInside, bool target)
  {
    // A cell with no such cell anywhere in its line starts "far": larger than any real distance (2048 cells across is 4.2 million squared).
    const double Far = 1e12;
    var d = new float[size * size];
    for (int i = 0; i < d.Length; i++)
      d[i] = isInside[i] == target ? 0f : (float)Far;
    var f = new double[size];
    var result = new double[size];
    var v = new int[size];
    var z = new double[size + 1];
    // Columns, then rows.
    for (int col = 0; col < size; col++)
    {
      for (int row = 0; row < size; row++)
        f[row] = d[row * size + col];
      Transform1D(f, result, v, z, size);
      for (int row = 0; row < size; row++)
        d[row * size + col] = (float)result[row];
    }
    for (int row = 0; row < size; row++)
    {
      for (int col = 0; col < size; col++)
        f[col] = d[row * size + col];
      Transform1D(f, result, v, z, size);
      for (int col = 0; col < size; col++)
        d[row * size + col] = (float)result[col];
    }
    return d;
  }

  // The lower envelope of the parabolas f[q] + (x - q)^2 at every integer x: d[x] = min over q of (x - q)^2 + f[q] (Felzenszwalb and
  // Huttenlocher's algorithm, in doubles so that a "far" cell's 1e12 never swallows the (q * q) terms it is compared with).
  private static void Transform1D(double[] f, double[] d, int[] v, double[] z, int n)
  {
    int k = 0;
    v[0] = 0;
    z[0] = double.NegativeInfinity;
    z[1] = double.PositiveInfinity;
    for (int q = 1; q < n; q++)
    {
      double s = Intersection(f, q, v[k]);
      while (s <= z[k])
      {
        k--;
        s = Intersection(f, q, v[k]);
      }
      k++;
      v[k] = q;
      z[k] = s;
      z[k + 1] = double.PositiveInfinity;
    }
    k = 0;
    for (int x = 0; x < n; x++)
    {
      while (z[k + 1] < x)
        k++;
      int p = v[k];
      d[x] = (double)(x - p) * (x - p) + f[p];
    }
  }

  // Where the parabola of q rises above the one of p (q > p).
  private static double Intersection(double[] f, int q, int p) =>
    ((f[q] + (double)q * q) - (f[p] + (double)p * p)) / (2.0 * q - 2.0 * p);

  // The signed distance in metres at a world position (positive inside the region). x east, z north, as the world's maps.
  public float SignedDistance(float x, float z)
  {
    // The cell middles lie at (i + 0.5) cells; clamp like the maps do (a position past the maps reads the border cell).
    float fx = x / TotalSize * Size + Size * 0.5f - 0.5f;
    float fz = z / TotalSize * Size + Size * 0.5f - 0.5f;
    int last = Size - 1;
    if (!(fx > 0f)) fx = 0f; else if (fx > last) fx = last;
    if (!(fz > 0f)) fz = 0f; else if (fz > last) fz = last;
    int x0 = (int)fx, z0 = (int)fz;
    int x1 = x0 < last ? x0 + 1 : x0, z1 = z0 < last ? z0 + 1 : z0;
    float tx = fx - x0, tz = fz - z0;
    float a = signed[z0 * Size + x0], b = signed[z0 * Size + x1];
    float c = signed[z1 * Size + x0], d = signed[z1 * Size + x1];
    float south = a + (b - a) * tx, north = c + (d - c) * tx;
    return south + (north - south) * tz;
  }

  // Metres from the position to the nearest point outside the region; 0 outside it.
  public float EdgeDistance(float x, float z)
  {
    var s = SignedDistance(x, z);
    return s > 0f ? s : 0f;
  }

  // Whether the position is inside the region as the field sees it (within a cell of the map's own answer at a border).
  public bool Covers(float x, float z) => SignedDistance(x, z) > 0f;

  // The cell a position falls in (column, row), clamped to the grid.
  public (int Column, int Row) CellOf(float x, float z)
  {
    int last = Size - 1;
    int col = (int)Math.Floor(x / TotalSize * Size + Size * 0.5f);
    int row = (int)Math.Floor(z / TotalSize * Size + Size * 0.5f);
    return (col < 0 ? 0 : col > last ? last : col, row < 0 ? 0 : row > last ? last : row);
  }

  // The raw value of one cell (metres, signed): for the tests.
  internal float CellValue(int column, int row) => signed[row * Size + column];

  // The grid size for a map of this many pixels: the map's own up to the largest the field is built at.
  public static int SizeFor(int mapPixels, int max = DefaultMaxSize) => Math.Max(1, Math.Min(mapPixels, max));
}
