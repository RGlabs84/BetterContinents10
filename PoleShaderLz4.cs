// Added by Wubarrk on 2026-11-24 for the pole shader swap (0.11.0, stage 2: the patcher inside Better Continents).
// SPDX-License-Identifier: MIT

using System;

namespace BetterContinents;

// LZ4 BLOCK format (not the frame format): the shader platform blobs of a Unity Shader object are single LZ4 blocks with the size kept apart (decompressedLengths). The decoder is
// the standard one; the encoder is the plain greedy hash-table one (valid for any LZ4 decoder, a little larger than the High-Compression encoder the Python reference uses: the
// bundle's contents are compared after decompression).
internal static class PoleShaderLz4
{
  public static byte[] Decompress(byte[] src, int srcAt, int srcLen, int dstLen)
  {
    var dst = new byte[dstLen];
    int ip = srcAt, end = srcAt + srcLen, op = 0;
    while (ip < end)
    {
      int token = src[ip++];
      int lit = token >> 4;
      if (lit == 15)
      {
        int b;
        do { if (ip >= end) throw new FormatException("LZ4: literal length runs past the input"); b = src[ip++]; lit += b; } while (b == 255);
      }
      if (ip + lit > end || op + lit > dstLen) throw new FormatException("LZ4: literals run past the input or the output");
      Buffer.BlockCopy(src, ip, dst, op, lit);
      ip += lit; op += lit;
      if (ip >= end) break;   // the last sequence has literals only
      if (ip + 2 > end) throw new FormatException("LZ4: offset runs past the input");
      int offset = src[ip] | (src[ip + 1] << 8); ip += 2;
      if (offset == 0 || offset > op) throw new FormatException("LZ4: bad match offset");
      int len = token & 15;
      if (len == 15)
      {
        int b;
        do { if (ip >= end) throw new FormatException("LZ4: match length runs past the input"); b = src[ip++]; len += b; } while (b == 255);
      }
      len += 4;
      if (op + len > dstLen) throw new FormatException("LZ4: match runs past the output");
      int from = op - offset;
      if (offset >= len) Buffer.BlockCopy(dst, from, dst, op, len);
      else for (int i = 0; i < len; i++) dst[op + i] = dst[from + i];
      op += len;
    }
    if (op != dstLen) throw new FormatException($"LZ4: decoded {op} bytes, expected {dstLen}");
    return dst;
  }

  /// <summary>An LZ4 block of src: hash chains (the 24 most recent candidates per position are tried, the longest match wins), so about as small as the High-Compression encoder gets without
  /// its lazy matching (the Python reference's output is ~10% smaller). Every position is entered into the chains; matches are found at the start of each sequence only.</summary>
  public static byte[] Compress(byte[] src)
  {
    int n = src.Length;
    var dst = new byte[n + n / 255 + 32];
    int op = 0, anchor = 0, ip = 0;
    const int HashBits = 16, MinMatch = 4, LastLiterals = 5, MfLimit = 12, MaxDistance = 65535, Attempts = 24;
    var head = new int[1 << HashBits];
    for (int i = 0; i < head.Length; i++) head[i] = -1;
    var prev = new int[Math.Max(n, 1)];       // prev[pos] = the earlier position with the same hash (-1: none)
    int limit = n - MfLimit;                  // a match may not start later than this
    int inserted = 0;                         // positions below this are in the chains
    while (ip < limit)
    {
      for (; inserted <= ip && inserted + 4 <= n; inserted++)
      {
        uint q = (uint)(src[inserted] | (src[inserted + 1] << 8) | (src[inserted + 2] << 16) | (src[inserted + 3] << 24));
        int hq = (int)((q * 2654435761u) >> (32 - HashBits));
        prev[inserted] = head[hq]; head[hq] = inserted;
      }
      // the candidates of ip: the chain entered at ip's own slot goes back to earlier positions
      int cand = prev[ip], bestLen = 0, bestPos = -1;
      int maxLen = n - LastLiterals - ip;
      for (int tries = 0; cand >= 0 && tries < Attempts && ip - cand <= MaxDistance; tries++, cand = prev[cand])
      {
        if (src[cand + bestLen] != src[ip + bestLen] && bestLen > 0 && bestLen < maxLen) continue;
        int len = 0;
        while (len < maxLen && src[cand + len] == src[ip + len]) len++;
        if (len > bestLen) { bestLen = len; bestPos = cand; if (len >= 512) break; }
      }
      if (bestLen >= MinMatch)
      {
        op = WriteSequence(dst, op, src, anchor, ip - anchor, ip - bestPos, bestLen);
        ip += bestLen; anchor = ip;
        continue;
      }
      ip++;
    }
    // the last literals
    int lastLit = n - anchor;
    int token = Math.Min(lastLit, 15) << 4;
    dst[op++] = (byte)token;
    if (lastLit >= 15) { int r = lastLit - 15; while (r >= 255) { dst[op++] = 255; r -= 255; } dst[op++] = (byte)r; }
    Buffer.BlockCopy(src, anchor, dst, op, lastLit);
    op += lastLit;
    var res = new byte[op];
    Buffer.BlockCopy(dst, 0, res, 0, op);
    return res;
  }

  private static int WriteSequence(byte[] dst, int op, byte[] src, int litAt, int lit, int offset, int matchLen)
  {
    int ml = matchLen - 4;
    dst[op++] = (byte)((Math.Min(lit, 15) << 4) | Math.Min(ml, 15));
    if (lit >= 15) { int r = lit - 15; while (r >= 255) { dst[op++] = 255; r -= 255; } dst[op++] = (byte)r; }
    Buffer.BlockCopy(src, litAt, dst, op, lit); op += lit;
    dst[op++] = (byte)offset; dst[op++] = (byte)(offset >> 8);
    if (ml >= 15) { int r = ml - 15; while (r >= 255) { dst[op++] = 255; r -= 255; } dst[op++] = (byte)r; }
    return op;
  }
}
