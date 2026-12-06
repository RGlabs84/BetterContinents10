#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""verify_swap.py <original bundle> <patched bundle> <S>: every byte that differs between the decompressed platform blobs is part of an allowed literal change; nothing else differs.
Prints PASS/FAIL lines and the count of changed literals per kind (Added by Wubarrk 2026-11-24)."""
import sys, re, struct, collections
sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
import UnityPy, lz4.block
from swaplib import decompress_platform
import make_pole_shaders as mk

def shader_tree(path):
    env = UnityPy.load(path)
    return {o.read_typetree()["m_ParsedForm"]["m_Name"]: o.read_typetree() for o in env.objects if o.type.name == "Shader"}, env

def main(orig, new, S):
    S = float(S)
    to, eo = shader_tree(orig); tn, en = shader_tree(new)
    ok = True
    suffix = " (pole x%g)" % S
    # every shader of the copy is checked against its original; the copy holds only the shaders that were asked for
    for nn in sorted(tn):
        # since 0.11.1 a copy keeps the game's own name: a renamed one (0.11.0's "<name> (pole xS)") is a failure, as other mods do not recognise it
        if nn.endswith(suffix): print("FAIL the copy is renamed (it must keep the game's name):", nn); ok = False; continue
        no = nn
        if no not in to: print("FAIL no original for", nn); ok = False; continue
        a, b = to[no], tn[nn]
        kinds0 = collections.Counter()
        for k in a:
            if k in ("compressedBlob", "offsets", "compressedLengths", "m_ParsedForm"): continue
            if k == "m_Dependencies":
                # the file ids are renumbered (the copy keeps only the externals it uses); the shaders they name are the same
                if [d["m_PathID"] for d in a[k]] != [d["m_PathID"] for d in b[k]]: print("FAIL dependencies differ"); ok = False
            elif k == "m_AssetGUID":
                old16 = struct.pack("<4I", *[a[k]["data[%d]" % q] & 0xffffffff for q in range(4)]); new16 = struct.pack("<4I", *[b[k]["data[%d]" % q] & 0xffffffff for q in range(4)])
                if new16 != mk.retag(old16, S): print("FAIL m_AssetGUID is not the derived identity of the original's"); ok = False
                else: kinds0["shader identity (m_AssetGUID)"] += 1
            elif a[k] != b[k]: print("FAIL field differs", k); ok = False
        pa = {k: v for k, v in a["m_ParsedForm"].items() if k != "m_Name"}; pb = {k: v for k, v in b["m_ParsedForm"].items() if k != "m_Name"}
        if pa != pb: print("FAIL m_ParsedForm differs beyond its name"); ok = False
        kinds = collections.Counter(kinds0)
        for pi, plat in enumerate(a["platforms"]):
            da = decompress_platform(a, pi); db = decompress_platform(b, pi)
            for j, (x, y) in enumerate(zip(da, db)):
                if len(x) != len(y): print("FAIL length differs"); ok = False; continue
                if plat == 18 and j == 0:
                    # the module hashes in the Vulkan program headers: each must be absent-changed or exactly the derived identity of the old one; then they are set aside for the byte diff
                    y = bytearray(y)
                    for eoff, eln, seg in mk.entries(x):
                        if seg != 0: continue
                        raw = x[eoff:eoff + eln]; span = mk.code_span(raw, 18)
                        if not span: continue
                        cs = eoff + span[0]; n = len(re.findall(b"LOMS", raw[span[0]:span[0] + span[1]]))
                        for q in range(n):
                            at = cs + mk.HDR_HASH_AT + 16 * q
                            if bytes(y[at:at + 16]) != bytes(x[at:at + 16]):
                                if bytes(y[at:at + 16]) == mk.retag(bytes(x[at:at + 16]), S): kinds["vk module hash"] += 1; y[at:at + 16] = x[at:at + 16]
                                else: print("FAIL a module hash changed to something that is not the derived identity"); ok = False
                i = 0
                while i < len(x):
                    if x[i] == y[i]: i += 1; continue
                    j2 = i
                    while j2 < len(x) and x[j2] != y[j2]: j2 += 1
                    if plat == 15:
                        # widen to the literal's characters
                        lo = i
                        while lo > 0 and chr(x[lo - 1]) in "0123456789.-": lo -= 1
                        hi = j2
                        while hi < len(x) and chr(x[hi]) in "0123456789.": hi += 1
                        ox, oy = x[lo:hi].decode(), y[lo:hi].decode()
                        want = {"12000.0": 12000 * S, "11987.5": 11987.5 * S, "4000.0": 4000 * S, "-4000.0": -4000 * S, "4000.5": 4000 * S + .5, "3999.5": 4000 * S - .5, "100.0": 100 * S}
                        if ox in want and abs(float(oy) - want[ox]) < 1e-3: kinds["gl " + ox] += 1
                        else: print("FAIL gl change", repr(ox), "->", repr(oy)); ok = False
                    else:
                        lo = i - (i % 1); fx = None
                        # a 4-byte float: find the 4-byte window that covers the run
                        for start in range(max(0, j2 - 4), i + 1):
                            ox = struct.unpack_from("<f", x, start)[0]; oy = struct.unpack_from("<f", y, start)[0]
                            want = {12000.0: 12000 * S, 11987.5: 11987.5 * S, 4000.0: 4000 * S, -4000.0: -4000 * S, 4000.5: 4000 * S + .5, 3999.5: 4000 * S - .5, 100.0: 100 * S}
                            if start + 4 >= j2 and ox in want and abs(oy - want[ox]) < 1e-3: fx = (ox, oy); break
                        if fx: kinds["vk %g" % fx[0]] += 1
                        else: print("FAIL vulkan change at", i); ok = False
                    i = j2
        print(nn, dict(kinds))
    if not tn: print("FAIL the copy holds no shader"); ok = False
    print("PASS" if ok else "FAIL", "verify_swap")
    return 0 if ok else 1

if __name__ == "__main__": sys.exit(main(*sys.argv[1:4]))
