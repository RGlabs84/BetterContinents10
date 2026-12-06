#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""compare_bundles.py <reference bundle> <other bundle>: are two pole-shader bundles the same CONTENT (Added by Wubarrk 2026-11-24)?
The Python tool (make_pole_shaders.py) is the reference; the C# patcher's output cannot be byte-identical (another bundle writer, another LZ4 encoder), so this compares what Unity reads:
the archive's file names, the serialized file's objects (class and path id), every field of every Shader object except the compressed blob and its offsets/lengths, the DECOMPRESSED
platform blobs byte for byte, every field of the AssetBundle object, and the externals. Prints PASS or FAIL lines; exit status 0 only when nothing differs."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import UnityPy
from swaplib import decompress_platform

def load(path):
    env = UnityPy.load(path)
    files = list(env.file.files.items())
    sers = [(n, f) for n, f in files if hasattr(f, "objects")]
    return env, files, sers

def main(ref, other, skip=()):
    ok = True
    er, fr, sr = load(ref); eo, fo, so = load(other)
    def fail(msg):
        nonlocal ok; ok = False; print("FAIL", msg)
    if [n for n, _ in fr] != [n for n, _ in fo]: fail(f"archive entries differ: {[n for n, _ in fr]} vs {[n for n, _ in fo]}")
    else: print("PASS archive entries", [n for n, _ in fr])
    if len(sr) != 1 or len(so) != 1: fail("not one serialized file each"); return 1
    (nr, a), (no, b) = sr[0], so[0]
    if [e.path for e in a.externals] != [e.path for e in b.externals]: fail(f"externals differ: {[e.path for e in a.externals]} vs {[e.path for e in b.externals]}")
    else: print("PASS externals", len(a.externals))
    ka = {pid: o.type.name for pid, o in a.objects.items()}; kb = {pid: o.type.name for pid, o in b.objects.items()}
    if ka != kb: fail(f"objects differ: {ka} vs {kb}")
    else: print("PASS objects", ka)
    shaders = 0; blobs_bytes = 0
    for pid, oa in a.objects.items():
        ob = b.objects.get(pid)
        if ob is None or oa.type.name != ob.type.name: continue
        ta, tb = oa.read_typetree(), ob.read_typetree()
        if oa.type.name == "Shader":
            shaders += 1
            name = ta["m_ParsedForm"]["m_Name"]
            for k in ta:
                if k in ("compressedBlob", "offsets", "compressedLengths"): continue
                if ta[k] != tb[k]: fail(f"{name}: field {k} differs")
            if ta["platforms"] != tb["platforms"]: continue
            for pi, plat in enumerate(ta["platforms"]):
                if plat in skip: print(f"NOT ASSESSED {name}: platform {plat} skipped by request"); continue
                da = decompress_platform(ta, pi); db = decompress_platform(tb, pi)
                if len(da) != len(db): fail(f"{name}: platform {plat}: {len(da)} vs {len(db)} blobs"); continue
                for j, (x, y) in enumerate(zip(da, db)):
                    blobs_bytes += len(x)
                    if x != y:
                        d = next(i for i in range(min(len(x), len(y))) if x[i] != y[i]) if len(x) == len(y) else -1
                        fail(f"{name}: platform {plat} blob {j} differs (first at byte {d}, lengths {len(x)} / {len(y)})")
            print(("PASS" if ok else "....") + f" {name}: fields and {len(ta['platforms'])} platform blob sets compared")
        else:
            if ta != tb: fail(f"{oa.type.name} object differs: " + ", ".join(k for k in ta if ta[k] != tb.get(k)))
            else: print("PASS", oa.type.name, "object identical (every field)")
    print(("PASS" if ok else "FAIL"), f"compare_bundles: {shaders} shader(s), {blobs_bytes} decompressed blob bytes compared")
    return 0 if ok else 1

if __name__ == "__main__":
    skip = {int(x) for x in sys.argv[3].split(",")} if len(sys.argv) > 3 else set()   # e.g. 4: the Python tool leaves Direct3D programs alone
    sys.exit(main(sys.argv[1], sys.argv[2], skip))
