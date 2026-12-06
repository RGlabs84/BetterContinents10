#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""test_tamper.py: the guards on a TAMPERED copy of the game's real Water shader (Added by Wubarrk 2026-11-24). Needs the game's own eb7a4308 on this machine (NOT ASSESSED otherwise, which fails).
The shader's GLCore blob is changed by one same-length edit that makes a ring statement unknown; patch_shader must refuse it, and must accept the untouched shader."""
import sys, os, collections, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import UnityPy, lz4.block
import make_pole_shaders as m
B = os.environ.get("VALHEIM_BUNDLES") or os.path.expanduser("~/.local/share/Steam/steamapps/common/Valheim/valheim_Data/StreamingAssets/SoftRef/Bundles")
path = os.path.join(B, "eb7a4308")
n = f = 0
def check(ok, what):
    global n, f
    n += 1; f += 0 if ok else 1
    print(("PASS " if ok else "FAIL ") + what)
if not os.path.exists(path):
    print("FAIL NOT ASSESSED: the game's eb7a4308 is not at", path); sys.exit(1)
def tree():
    env = UnityPy.load(path)
    o = [o for o in env.objects if o.type.name == "Shader"][0]
    return o.read_typetree()
def tampered(old: bytes, new: bytes, plat=15):
    t = tree()
    assert len(old) == len(new)
    pi = t["platforms"].index(plat)
    blob = bytes(t["compressedBlob"]); off, cl, dl = t["offsets"][pi][0], t["compressedLengths"][pi][0], t["decompressedLengths"][pi][0]
    d = lz4.block.decompress(blob[off:off + cl], uncompressed_size=dl)
    assert old in d, "the game's shader no longer holds the statement this test edits"
    d = d.replace(old, new, 1)
    c = lz4.block.compress(d, mode="high_compression", compression=9, store_size=False)
    # put the edited blob back (the other platform's stays)
    parts = []
    for p in range(len(t["platforms"])):
        o2, c2 = t["offsets"][p][0], t["compressedLengths"][p][0]
        parts.append(c if p == pi else blob[o2:o2 + c2])
    t["compressedBlob"] = b"".join(parts)
    pos = 0
    for p in range(len(parts)):
        t["offsets"][p][0] = pos; t["compressedLengths"][p][0] = len(parts[p]); pos += len(parts[p])
    return t
st = collections.Counter(); m.patch_shader(tree(), 2.0, st, "Custom/Water")
check(st["ring-end"] == 196 and st["offset"] == 196 and st["spv-12000"] == 100, f"the untouched Water shader: {st['ring-end']} ring statements, {st['offset']} offsets, {st['spv-12000']} Vulkan ring constants (196 / 196 / 100)")
def refuses(old, new, what, plat=15):
    try: m.patch_shader(tampered(old, new, plat), 2.0, collections.Counter(), "Custom/Water"); check(False, what + ": NOT refused")
    except ValueError as e: check(True, what + ": refused (" + str(e)[:70] + ")")
refuses(b"= u_xlat2.z + 4000.0;", b"= u_xlat2.z * 4000.0;", "an offset statement changed to a form the patcher does not know")
refuses(b"vec3(4000.0, 0.5, 0.0);", b"vec3(4000.0, 0.7, 0.0);", "a known offset form with another constant")
print(f"test_tamper: {n - f} of {n} passed"); sys.exit(1 if f else 0)
