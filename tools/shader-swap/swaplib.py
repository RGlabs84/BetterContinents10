# SPDX-License-Identifier: MIT
"""swaplib.py: reading and rebuilding the per-platform blobs of a Unity 6 Shader object (Added by Wubarrk 2026-11-24 for the pole shader swap, stage 1).

The Shader's compressedBlob holds, per platform, one LZ4-block compressed blob (offsets / compressedLengths / decompressedLengths [platform][blob]).
A decompressed blob is: int count, count x (offset, length, segment) as 3 x u32, then the sub-programs.  A sub-program is (UnityPy ShaderSubProgram):
int version, int programType, 12 bytes, [4 bytes if version >= 201608170], int keywordCount, keywordCount x aligned string, byte[] program code (int length + bytes,
4-aligned), then the rest (parameters), up to the entry's length.
"""
import struct, lz4.block

def align4(n): return (n + 3) & ~3

class SubProgram:
    __slots__ = ("head", "code", "tail", "segment", "ptype", "keywords")

def parse_blob(d):
    n = struct.unpack_from("<I", d, 0)[0]
    ents = [struct.unpack_from("<III", d, 4 + 12 * i) for i in range(n)]
    subs = []
    for off, ln, seg in ents:
        raw = d[off:off + ln]
        s = SubProgram()
        ver, ptype = struct.unpack_from("<ii", raw, 0)
        p = 8 + 12
        if ver >= 201608170: p += 4
        kc = struct.unpack_from("<i", raw, p)[0]; p += 4
        kws = []
        for _ in range(kc):
            l = struct.unpack_from("<i", raw, p)[0]; p += 4
            kws.append(raw[p:p + l].decode("latin1")); p += align4(l)
        clen = struct.unpack_from("<i", raw, p)[0]
        s.head = raw[:p]            # everything before the code length
        s.code = raw[p + 4:p + 4 + clen]
        s.tail = raw[p + 4 + align4(clen):]   # padding is part of the alignment: tail starts after it
        s.segment = seg; s.ptype = ptype; s.keywords = kws
        assert len(s.head) + 4 + align4(clen) + len(s.tail) == len(raw)
        subs.append(s)
    return ents, subs

def build_blob(subs):
    n = len(subs)
    table = 4 + 12 * n
    out = [struct.pack("<I", n)]
    body = []
    pos = table
    for s in subs:
        pad = b"\0" * (align4(len(s.code)) - len(s.code))
        raw = s.head + struct.pack("<i", len(s.code)) + s.code + pad + s.tail
        out.append(struct.pack("<III", pos, len(raw), s.segment))
        body.append(raw); pos += len(raw)
    return b"".join(out) + b"".join(body)

def decompress_platform(t, pi):
    blob = bytes(t["compressedBlob"])
    res = []
    for j in range(len(t["offsets"][pi])):
        off, cl, dl = t["offsets"][pi][j], t["compressedLengths"][pi][j], t["decompressedLengths"][pi][j]
        res.append(lz4.block.decompress(blob[off:off + cl], uncompressed_size=dl))
    return res
