#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""validate_dxbc.py <original bundle> <patched bundle> <S>: the Direct3D (platform 4) programs of a patched pole-shader bundle (Added by Wubarrk 2026-11-24).
For every shader of the copy and every DXBC program: the container checksum is valid (libs-Tools/UNITY-ASSET-TOOLS/dxbc_checksum.py recomputes the game's 'retail' hash), the container
size and chunk layout are unchanged, and every changed dword is a ring literal (12000, 11987.5, +-4000, +-4000.5, 3999.5, the 100 wobble) moved to its scaled value inside an
SHDR/SHEX chunk (or the checksum itself). Also counts the programs whose checksum was already valid before (the game's own) so a 'valid' is not a vacuous pass.
Prints PASS/FAIL lines; exit status 0 only when nothing is wrong."""
import sys, os, struct, collections
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.expanduser("~/WubarrkCODING/libs-Tools/UNITY-ASSET-TOOLS"))
import UnityPy, lz4.block
import dxbc_checksum as H
import make_pole_shaders as m

def f(v): return struct.unpack("<I", struct.pack("<f", v))[0]
def shaders(path):
    out = {}
    for o in UnityPy.load(path).objects:
        if o.type.name == "Shader":
            t = o.read_typetree(); out[t["m_ParsedForm"]["m_Name"]] = t
    return out

def blobs4(t):
    pi = t["platforms"].index(4); blob = bytes(t["compressedBlob"]); res = []
    for j in range(len(t["offsets"][pi])):
        off, cl, dl = t["offsets"][pi][j], t["compressedLengths"][pi][j], t["decompressedLengths"][pi][j]
        res.append(lz4.block.decompress(blob[off:off + cl], uncompressed_size=dl))
    return res

def containers(blobs):
    """(index, container bytes) for every DXBC program of platform 4, in table order"""
    out = []
    for k, (eoff, eln, seg) in enumerate(m.entries(blobs[0])):
        raw = blobs[seg][eoff:eoff + eln]
        if len(raw) < 28: continue
        pt = struct.unpack_from("<I", raw, 4)[0]
        if not 15 <= pt <= 22: continue
        sp = m.code_span(raw, 4) if False else None
        p = 24; kc = struct.unpack_from("<I", raw, p)[0]; p += 4
        for _ in range(kc): l = struct.unpack_from("<I", raw, p)[0]; p += 4 + m.align4(l)
        cl = struct.unpack_from("<I", raw, p)[0]; code = raw[p + 4:p + 4 + cl]
        i = code.find(b"DXBC")
        if i < 0: continue
        out.append((k, code[i:]))
    return out

def main(orig, new, S):
    S = float(S); ok = True
    so, sn = shaders(orig), shaders(new)
    allowed = {f(12000.0): f(12000 * S), f(11987.5): f(11987.5 * S), f(4000.0): f(4000 * S), f(-4000.0): f(-4000 * S), f(4000.5): f(4000 * S + .5), f(-4000.5): f(-(4000 * S + .5)),
               f(3999.5): f(4000 * S - .5), f(100.0): f(100 * S)}
    suffix = " (pole x%g)" % S
    for nn, tn in sorted(sn.items()):
        name = nn[:-len(suffix)] if nn.endswith(suffix) else nn; to = so[name]   # copies keep the game's name since 0.11.1; 0.11.0's carried the suffix
        if 4 not in tn["platforms"]: print(f"NOT ASSESSED {name}: no platform 4 in this bundle"); continue
        ca, cb = containers(blobs4(to)), containers(blobs4(tn))
        if len(ca) != len(cb): print("FAIL", name, "container counts differ"); ok = False; continue
        cnt = collections.Counter()
        for (ka, a), (kb, b) in zip(ca, cb):
            if ka != kb or len(a) != len(b): print("FAIL", name, "entry/size differs"); ok = False; continue
            tot = struct.unpack_from("<I", b, 24)[0]
            cnt["containers"] += 1
            if H.dxbc_hash(b[:tot]) != b[4:20]: print("FAIL", name, "checksum invalid in container", kb); ok = False; cnt["checksum bad"] += 1
            else: cnt["checksum valid"] += 1
            if H.dxbc_hash(a[:struct.unpack_from("<I", a, 24)[0]]) == a[4:20]: cnt["original checksum valid"] += 1
            if a == b: cnt["unchanged"] += 1; continue
            cnt["patched"] += 1
            nch = struct.unpack_from("<I", a, 28)[0]
            spans = []
            for q in range(nch):
                co = struct.unpack_from("<I", a, 32 + 4 * q)[0]; tag = a[co:co + 4]; sz = struct.unpack_from("<I", a, co + 4)[0]
                if tag in (b"SHDR", b"SHEX"): spans.append((co + 8, co + 8 + sz))
            for w in range(0, len(a) - 3, 4):
                x, y = struct.unpack_from("<I", a, w)[0], struct.unpack_from("<I", b, w)[0]
                if x == y: continue
                if 4 <= w < 20: continue      # the checksum
                if any(lo <= w < hi for lo, hi in spans) and allowed.get(x) == y: cnt["literal moved"] += 1; continue
                print("FAIL", name, f"dword at {w}: {x:#x} -> {y:#x} is not an allowed ring change"); ok = False; break
        print(("PASS " if ok else "FAIL ") + f"{name}: {dict(cnt)}")
    print("PASS" if ok else "FAIL", "validate_dxbc")
    return 0 if ok else 1

if __name__ == "__main__": sys.exit(main(*sys.argv[1:4]))
