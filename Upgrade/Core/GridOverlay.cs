// Folded into Better Continents 0.11.0 from the BiomeUpgrade core 0.1.3 (source md5 of the standalone DLL 8801e1db). Namespaces and type names are kept on purpose: mods find BiomeUpgrade.Game.Api by name.
// SPDX-License-Identifier: MIT
#nullable disable
using System;
using System.Collections.Generic;

namespace BiomeUpgrade.Core
{
    /// <summary>Statistics of one overlaid region (one 4-connected component of marked cells), computed with the SAME rules vanilla's GenerateSectors uses for a sector.</summary>
    public sealed class OverlayStats
    {
        public int Cells;
        /// <summary>Border cells: interior cells (1..Size-2) with at least one 4-neighbour in another sector.</summary>
        public int EdgeCount;
        /// <summary>Sum of the border cells' x and y indices (vanilla divides by EdgeCount and maps to world space).</summary>
        public double SumX, SumY;
        /// <summary>Vanilla quirk, copied: Min starts at (0,0) and is only ever lowered, so it stays 0; Max starts at (0,0).</summary>
        public int MinX, MinY, MaxX, MaxY;
        public float HeightMin = 99999f, HeightMax = -99999f;
    }

    /// <summary>
    /// Game-free half of the alt-biome grid overlay (docs/FACTS-altgrid.md). The game's alt-biome grid (AltBiomeWorldData) is a 2048 x 2048 array of 12 m cells; vanilla's GenerateSectors splits it into 4-connected
    /// sectors (a flood fill), measures each one's border and then shuffles and rolls the alt biomes onto them. Changing biome cells BEFORE that moves every neighbour's statistics and re-shuffles
    /// whole biomes (1990 of 2025 explored zones changed in the lab with the wedge in the grid). So the grid is built and its alt biomes placed from the LEGACY cells, and only afterwards are the
    /// changed cells given to NEW sectors. This class labels those cells and measures the new sectors; the arrays are indexed [x, y] exactly like the game's PointBiomes/PointHeights.
    /// </summary>
    public static class GridOverlay
    {
        /// <summary>4-connected component labels of the marked cells (0..count-1), -1 for unmarked cells. Scan order: y outer, x inner, as GenerateSectors does, so the labelling is deterministic.</summary>
        public static int[,] Label(bool[,] mask, out int count)
        {
            if (mask == null) throw new ArgumentNullException(nameof(mask));
            int nx = mask.GetLength(0), ny = mask.GetLength(1);
            var labels = new int[nx, ny];
            for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) labels[x, y] = -1;
            count = 0;
            var stack = new Stack<int>(1024);
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    if (!mask[x, y] || labels[x, y] >= 0) continue;
                    int id = count++;
                    labels[x, y] = id;
                    stack.Push(x * ny + y);
                    while (stack.Count > 0)
                    {
                        int p = stack.Pop(); int cx = p / ny, cy = p % ny;
                        Try(mask, labels, stack, id, cx + 1, cy, nx, ny); Try(mask, labels, stack, id, cx - 1, cy, nx, ny);
                        Try(mask, labels, stack, id, cx, cy + 1, nx, ny); Try(mask, labels, stack, id, cx, cy - 1, nx, ny);
                    }
                }
            return labels;
        }

        private static void Try(bool[,] mask, int[,] labels, Stack<int> stack, int id, int x, int y, int nx, int ny)
        {
            if (x < 0 || y < 0 || x >= nx || y >= ny || !mask[x, y] || labels[x, y] >= 0) return;
            labels[x, y] = id;
            stack.Push(x * ny + y);
        }

        /// <summary>
        /// Border statistics per component, as vanilla measures a sector (AltBiomeWorldData.GenerateSectors, the loop over i, j in 1..Size-2): a cell is an edge cell when one of its four neighbours
        /// (left, right, up, down, tested in that order) belongs to another sector; here every unlabelled cell or other label counts as "another sector". The first such neighbour is reported to
        /// <paramref name="onNeighbor"/>(component, neighbourX, neighbourY), which is how vanilla fills Sector.Neighbors. Heights are the cells' own heights.
        /// </summary>
        public static OverlayStats[] Stats(int[,] labels, int count, float[,] heights, Action<int, int, int> onNeighbor = null)
        {
            int nx = labels.GetLength(0), ny = labels.GetLength(1);
            var st = new OverlayStats[count];
            for (int c = 0; c < count; c++) st[c] = new OverlayStats();
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { int l = labels[x, y]; if (l >= 0) st[l].Cells++; }
            for (int i = 1; i < ny - 1; i++)
                for (int j = 1; j < nx - 1; j++)
                {
                    int own = labels[j, i];
                    if (own < 0) continue;
                    int ox, oy;
                    if (labels[j - 1, i] != own) { ox = j - 1; oy = i; }
                    else if (labels[j + 1, i] != own) { ox = j + 1; oy = i; }
                    else if (labels[j, i - 1] != own) { ox = j; oy = i - 1; }
                    else if (labels[j, i + 1] != own) { ox = j; oy = i + 1; }
                    else continue;
                    var s = st[own];
                    s.EdgeCount++; s.SumX += j; s.SumY += i;
                    if (j < s.MinX) s.MinX = j; if (j > s.MaxX) s.MaxX = j;
                    if (i < s.MinY) s.MinY = i; if (i > s.MaxY) s.MaxY = i;
                    float h = heights[j, i];
                    if (h < s.HeightMin) s.HeightMin = h; if (h > s.HeightMax) s.HeightMax = h;
                    onNeighbor?.Invoke(own, ox, oy);
                }
            return st;
        }
    }
}
