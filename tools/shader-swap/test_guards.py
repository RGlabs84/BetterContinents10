#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Guards of make_pole_shaders.py on made-up programs (Added by Wubarrk 2026-11-24): each must raise, or change exactly what it should. Run: ~/upy/bin/python -I test_guards.py"""
import sys, os, collections, struct
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_pole_shaders as m
from make_pole_shaders import patch_glsl, patch_spirv, f32
n = f = 0
def check(ok, what):
    global n, f
    n += 1; f += 0 if ok else 1
    print(("PASS " if ok else "FAIL ") + what)
def raises(fn):
    try: fn(); return False
    except ValueError: return True
RING = "    u_xlat1 = u_xlat1 * 100.0 + 12000.0;\n"
good = "    u_xlat2.w = u_xlat2.z + 4000.0;\n" + RING
st = collections.Counter(); out = patch_glsl(good, 2.0, st)
check(out == "    u_xlat2.w = u_xlat2.z + 8000.0;\n    u_xlat1 = u_xlat1 * 200.0 + 24000.0;\n", "a ring statement and its offset are scaled by 2, same length")
check(patch_glsl("    u_xlat1 = u_xlat1 + 1.0;\n", 2.0, collections.Counter()) == "    u_xlat1 = u_xlat1 + 1.0;\n", "a program with no ring is left alone")
check(raises(lambda: patch_glsl("    u_xlat2.w = u_xlat2.z + 4000.0;\n", 2.0, collections.Counter())) is False, "a 4000 offset with no ring statement in the program is left alone (not a ring program)")
check(raises(lambda: patch_glsl(good + "    u_xlat3 = u_xlat3 * 4000.0 + 1.0;\n", 2.0, collections.Counter())), "an unknown statement with 4000.0 in a ring program is refused")
check(raises(lambda: patch_glsl(good + "    u_xlat3 = u_xlat3 + vec2(4000.0, 4000.0);\n", 2.0, collections.Counter())), "an unknown 4000 form is refused")
check(raises(lambda: patch_glsl(good, 2.5, collections.Counter())), "a stretch whose numbers do not fit the same length (2.5: 10000.0) is refused")
check(raises(lambda: patch_glsl(good + "    u_xlat9 = 12000.0;\n", 2.0, collections.Counter())), "a 12000.0 left over outside the ring maths is refused")
def prog(*modules, hashes=None):
    """a synthetic Vulkan program: a 176-byte header (word 3 = 176, one 16-byte hash per module at byte 80) and SMOL-V-looking modules"""
    h = bytearray(176); struct.pack_into("<I", h, 12, 176); struct.pack_into("<I", h, 76, 1)
    for k in range(len(modules)): h[80 + 16 * k:96 + 16 * k] = (hashes or [bytes([k + 1]) * 16] * len(modules))[k]
    return bytes(h) + b"".join(b"LOMS" + m_ for m_ in modules)
HASH = lambda k: bytes([k + 1]) * 16
orig = prog(b"\x11\x22" + f32(12000.0) + b"\x33" + f32(4000.0) + b"\x44", b"\x55" + f32(1.0))
st = collections.Counter(); r = patch_spirv(orig, 2.0, st)
check(r[176:] == b"LOMS\x11\x22" + f32(24000.0) + b"\x33" + f32(8000.0) + b"\x44" + b"LOMS\x55" + f32(1.0) and len(r) == len(orig), "Vulkan: the two ring constants change, every other byte of the modules stays")
check(r[80:96] == m.retag(HASH(0), 2.0) and r[80:96] != HASH(0) and r[96:112] == m.retag(HASH(1), 2.0) and r[:80] == orig[:80] and r[112:176] == orig[112:176], "Vulkan: EVERY module of a program that changed gets a new derived hash (the vertex module too, although only the fragment module's bytes changed), the rest of the header is untouched")
check(patch_spirv(prog(b"\x01" + f32(100.0) + b"\x02"), 2.0, collections.Counter()) == prog(b"\x01" + f32(100.0) + b"\x02"), "Vulkan: 100.0 alone is not a ring and the program is untouched (its hash too)")
check(raises(lambda: patch_spirv(prog(f32(4000.0)), 2.0, collections.Counter())), "Vulkan: a 4000 constant with no 12000 or 11987.5 is refused")
w1 = patch_spirv(prog(f32(12000.0) + f32(100.0)), 2.0, collections.Counter(), wobble=True); w0 = patch_spirv(prog(f32(12000.0) + f32(100.0)), 2.0, collections.Counter())
check(w1[176 + 4:] == f32(24000.0) + f32(200.0) and w0[176 + 4:] == f32(24000.0) + f32(100.0), "Vulkan: the wobble 100.0 is scaled only where the shader is allowed it")
check(raises(lambda: patch_spirv(prog(f32(12000.0) * 3), 2.0, collections.Counter())), "Vulkan: a constant that occurs three times is refused")
check(raises(lambda: patch_spirv(f32(12000.0) + b"\x00\x00", 2.0, collections.Counter())), "Vulkan: a program without the 176-byte header layout is refused (no hash to give the copy its own)")
bad = bytearray(prog(f32(12000.0))); bad[80:96] = bytes(16)
check(raises(lambda: patch_spirv(bytes(bad), 2.0, collections.Counter())), "Vulkan: a zero module hash is refused (not the layout this knows)")
bad = bytearray(prog(f32(12000.0))); bad[150] = 7
check(raises(lambda: patch_spirv(bytes(bad), 2.0, collections.Counter())), "Vulkan: a header with something after the hashes is refused")
check(m.retag(HASH(0), 2.0) != m.retag(HASH(0), 3.0) and m.retag(HASH(0), 2.0) == m.retag(HASH(0), 2.0) and len(m.retag(HASH(0), 2.0)) == 16, "the derived identity is deterministic, 16 bytes and depends on S")
print(f"test_guards: {n - f} of {n} passed")
sys.exit(1 if f else 0)
