#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""make_pole_shaders.py: copy the game's own shader bundle(s) and move the compiled-in Deep North / Ashlands rings to the loaded world's stretch S.
Prototype of the pole shader swap (BC 0.11.0 stage 1; Added by Wubarrk 2026-11-24). Runs on THIS machine against the player's own game files; nothing of Iron Gate's is shipped.

    python -I make_pole_shaders.py --bundle <SoftRef/Bundles/eb7a4308> --shader Custom/Water --stretch 2 --out <dir> [--tag pole2]

What it changes (counted, and printed): in the GLCore text programs (platform 15), exact whitelisted statements of the ring maths
    U = U * 100.0 + 12000.0;   U = U * 100.0 + 11987.5;   U = U * vec2(100.0, 100.0) + vec2(12000.0, 12000.0);
    + 4000.0 / vec3(4000.0, 0.5, 0.0) / vec2(4000.0, 4000.5) / vec2(-4000.0, -4000.0) / vec4(-29.0, -4000.0, 0.0, -4000.0)   (only within reach of such a ring statement)
and in the Vulkan programs (platform 18, Unity's SMOL-V stream: the float constants are stored raw) the raw constants 12000.0, 11987.5, 4000.0, -4000.0, 4000.5.
The numbers are multiplied by S (12000 -> 12000 S, 4000 -> 4000 S, 11987.5 -> 11987.5 S, the wobble 100 -> 100 S in GLCore). The widths (200 m, 25 m) are left as they are.
Vulkan: the wobble constant 100.0 is shared with other maths and is NOT scaled until the SMOL-V stream is decoded (stage 2): the ring's wobble stays +-100 m there.
Every replacement is the same length, so the programs, the sub-program table and the lengths keep their layout; only LZ4's compressed sizes change.
"""
import argparse, os, re, struct, sys, hashlib, json, collections
import lz4.block, UnityPy

def align4(n): return (n + 3) & ~3
def f32(v): return struct.pack("<f", v)

def fmt_same_len(orig: str, value: float) -> str:
    """The text of `value` with the same number of characters as `orig` (a GLSL float literal like 12000.0); raises if it cannot."""
    for digits in (1, 2, 3):
        s = ("%.*f" % (digits, value))
        if s.endswith(".0") or digits > 1 or True:
            pass
    s = repr(float(value))
    if s.endswith(".0") is False and "e" in s: raise ValueError(s)
    if len(s) != len(orig):
        # try dropping/adding a trailing digit
        if value == int(value) and len("%d.0" % int(value)) == len(orig): s = "%d.0" % int(value)
        else: raise ValueError(f"{value} does not fit {len(orig)} characters (S makes the number longer)")
    return s

def entries(d):
    n = struct.unpack_from("<I", d, 0)[0]
    return [struct.unpack_from("<III", d, 4 + 12 * i) for i in range(n)]

def code_span(raw, plat):
    """(start, length) of the program code inside an entry, or None when the entry is a parameter blob."""
    if len(raw) < 28: return None
    ver, pt = struct.unpack_from("<ii", raw, 0)
    # the type numbers of parameter blobs overlap the program types between platforms (Vulkan blobs of type 6 are parameters): the program types are per platform
    if not ((plat == 15 and pt in (6, 7, 8)) or (plat == 18 and pt == 25)): return None
    p = 24
    kc = struct.unpack_from("<I", raw, p)[0]; p += 4
    for _ in range(kc):
        l = struct.unpack_from("<I", raw, p)[0]; p += 4 + align4(l)
    cl = struct.unpack_from("<I", raw, p)[0]
    return p + 4, cl, pt

CANARY_MODE = os.environ.get("SWAP_CANARY", "")   # "1": Vulkan only; "2": GLCore and Vulkan (the same constant, -1000, in the GL text)
CANARY = CANARY_MODE in ("1", "2", "3")   # "3": POISON: every ring program of the Vulkan copy gets an invalid SMOL-V magic ("SMOX"): if Vulkan runs the copy it must fail loudly (log errors, pink or no objects)   # a diagnostic copy: ONLY the 12000 radius constant of the Vulkan programs becomes -1000 (snow everywhere if the copy runs); nothing else changes, GL stays as it is
SCAN = os.environ.get("SWAP_SCAN") == "1"          # list every unknown statement instead of stopping at the first
UNKNOWN = collections.Counter()
def unknown(msg, line):
    if SCAN:
        UNKNOWN[re.sub(r"u_xlat\d+", "U", re.sub(r"(?:vs|ds|in)_TEXCOORD\d", "T", line.strip()))] += 1
        return
    raise ValueError(f"{msg}: {line.strip()}")

RING_END = re.compile(r"\* (?:100\.0 \+ (?:12000\.0|11987\.5)|vec2\(100\.0, 100\.0\) \+ vec2\(12000\.0, 12000\.0\));")

def canary_glsl(text, stats):
    """the canary's GL text: ONLY the radius of the ring statement  * 100.0 + 12000.0  becomes -1000.0 (the same width); mode 1 leaves the GL text alone"""
    if CANARY_MODE != "2": return text
    n = text.count("* 100.0 + 12000.0;")
    if n: stats["gl-canary-12000"] += n
    return text.replace("* 100.0 + 12000.0;", "* 100.0 + -1000.0;").replace("* vec2(100.0, 100.0) + vec2(12000.0, 12000.0);", "* vec2(100.0, 100.0) + vec2(-1000.0, -1000.0);")

def patch_glsl(text, S, stats):
    lines = text.split("\n")
    ends = [i for i, l in enumerate(lines) if RING_END.search(l)]
    if not ends:
        if "12000.0" in text or "11987.5" in text: raise ValueError("a ring literal in a program that has no ring statement the patcher knows")
        return text
    def near(i):  # a ring statement within reach of line i (the offsets are computed just before it, or in the fragment stage well before)
        return any(-70 <= e - i <= 70 for e in ends)
    out = []
    for i, l in enumerate(lines):
        o = l
        m = re.fullmatch(r"(\s*\S+(?:\.\w+)? = \S+(?:\.\w+)? \* )100\.0( \+ )(12000\.0|11987\.5);", l)
        m2 = re.fullmatch(r"(\s*\S+(?:\.\w+)? = \S+(?:\.\w+)? \* vec2\()100\.0, 100\.0(\) \+ vec2\()12000\.0, 12000\.0(\);)", l)
        if m:
            o = m.group(1) + fmt_same_len("100.0", 100 * S) + m.group(2) + fmt_same_len(m.group(3), float(m.group(3)) * S) + ";"
            stats["ring-end"] += 1
        elif m2:
            a, b = fmt_same_len("100.0", 100 * S), fmt_same_len("12000.0", 12000 * S)
            o = m2.group(1) + f"{a}, {a}" + m2.group(2) + f"{b}, {b}" + m2.group(3)
            stats["ring-end-vec2"] += 1
        elif re.search(r"(?<![\d.])-?(?:4000\.[05]|3999\.5)(?!\d)", l):
            if not near(i):
                unknown("a 4000 literal outside any ring statement", l); out.append(l); continue
            ok = re.fullmatch(r"\s*\S+ = \S+ \+ (?:-?4000\.0|vec3\(4000\.0, 0\.5, 0\.0\)|vec2\(4000\.0, 4000\.5\)|vec2\(-4000\.0, -4000\.0\)|vec2\(-4000\.0, 4000\.0\)|vec2\(0\.0, -4000\.0\)|vec3\(-90\.0, 0\.0, 4000\.0\)|vec3\(-4000\.0, 0\.0, 4000\.0\)|vec4\(-29\.0, -4000\.0, 0\.0, -4000\.0\)|vec4\(-90\.0, -4000\.0, 0\.0, 4000\.0\)|vec3\(-0\.0, -0\.5, 3999\.5\));", l)
            if not ok:
                unknown("a 4000 literal in a statement the patcher does not know", l); out.append(l); continue
            def sub(mm):
                v = float(mm.group(0))
                return fmt_same_len(mm.group(0), 4000 * S + (v - 4000 if v > 0 else 0) if v > 0 else -4000 * S) if True else ""
            o = re.sub(r"(?<![\d.])-?(?:4000\.[05]|3999\.5)(?![\d])", lambda mm: fmt_same_len(mm.group(0), {"4000.5": 4000 * S + 0.5, "4000.0": 4000 * S, "3999.5": 4000 * S - 0.5}.get(mm.group(0), -4000 * S)), l)
            stats["offset"] += 1
        out.append(o)
    res = "\n".join(out)
    for lit in ("12000.0", "11987.5"):
        if lit in res and S != 1: raise ValueError(f"{lit} left over after patching")
    return res

SPV = {k: f32(v) for k, v in (("12000", 12000.0), ("11987.5", 11987.5), ("4000", 4000.0), ("-4000", -4000.0), ("4000.5", 4000.5), ("3999.5", 3999.5), ("100", 100.0))}
# The wobble constant 100.0 is shared with other maths in the programs of every shader but Water (GLCore: other statements use * 100.0 in the Vegetation, StaticRock, Piece and
# Heightmap programs; none in Water's). In those it is scaled only once the SMOL-V stream is decoded (stage 2); in Water's it is the ring's alone.
WOBBLE_RING_ONLY = {"Custom/Water"}

def retag(old16: bytes, S) -> bytes:
    """A new 16-byte identity derived from an old one and S (deterministic): the copy's modules must not look like the game's own to Unity."""
    return hashlib.md5(old16 + b"|pole|%g" % S + (b"|canary" if CANARY else b"")).digest()

# A Vulkan program's code starts with a 176-byte header: word 0 flags, words 1..18 sizes and offsets (some zero), word 19 = 1 or 15, then one 16-byte HASH per SMOL-V module (words 20..), the rest zero.
# Unity's Vulkan backend keys its GPU programs / shader modules by that hash: a copy that keeps the game's hashes is mapped to the programs the game already created from the
# ORIGINAL constants (found by the lab: GL changed, Vulkan did not). Every module whose bytes changed gets a new hash.
HDR_HASH_AT = 80
def retag_vulkan_modules(orig: bytes, new: bytes, S, stats) -> bytes:
    b = bytearray(new)
    starts = []; i = orig.find(b"LOMS")
    while i >= 0:
        starts.append(i); i = orig.find(b"LOMS", i + 4)
    n = len(starts)
    if n == 0 or starts[0] != struct.unpack_from("<I", orig, 12)[0] or HDR_HASH_AT + 16 * n > starts[0]:
        raise ValueError("Vulkan program header is not the layout this knows (the first module is not where the header says, or the hashes do not fit)")
    if any(orig[HDR_HASH_AT + 16 * n:starts[0]]): raise ValueError("Vulkan program header: bytes after the hashes are not zero")
    ends = starts[1:] + [len(orig)]
    for k in range(n):
        if orig[HDR_HASH_AT + 16 * k:HDR_HASH_AT + 16 * k + 16] == bytes(16): raise ValueError("Vulkan program header: a module hash is zero")
    changed = any(orig[starts[k]:ends[k]] != bytes(b[starts[k]:ends[k]]) for k in range(n))
    # EVERY module of a program that changed gets a new hash, not only the module whose bytes changed: the lab's canary showed that a program whose first (vertex) module kept the game's
    # hash is mapped to the game's own pipeline although its fragment module is new (Water and Heightmap, whose vertex/domain modules hold the ring too, did change; Vegetation,
    # StaticRock and Piece, whose ring is in the fragment module only, did not): Unity keys the program by its modules' hashes together.
    if changed:
        for k in range(n):
            old = bytes(orig[HDR_HASH_AT + 16 * k:HDR_HASH_AT + 16 * k + 16])
            b[HDR_HASH_AT + 16 * k:HDR_HASH_AT + 16 * k + 16] = retag(old, S); stats["spv-module-hash"] += 1
    return bytes(b)

def patch_spirv(code, S, stats, wobble=False):
    b = bytearray(code)
    new = {"12000": 12000 * S, "11987.5": 11987.5 * S, "4000": 4000 * S, "-4000": -4000 * S, "4000.5": 4000 * S + 0.5, "3999.5": 4000 * S - 0.5, "100": 100 * S}
    if CANARY_MODE == "3": new = {"12000": 12000.0, "11987.5": 11987.5, "4000": 4000.0, "-4000": -4000.0, "4000.5": 4000.5, "3999.5": 3999.5, "100": 100.0}
    elif CANARY: new = {"12000": -1000.0, "11987.5": 11987.5, "4000": 4000.0, "-4000": -4000.0, "4000.5": 4000.5, "3999.5": 3999.5, "100": 100.0}
    found = {k: [i for i in range(len(b) - 3) if b[i:i + 4] == pat] for k, pat in SPV.items()}
    if not found["12000"] and not found["11987.5"]:
        if any(found[k] for k in found if k != "100"): raise ValueError("Vulkan program with 4000 constants but no 12000/11987.5: not the ring")
        return bytes(b)
    for k, pos in found.items():
        if len(pos) > 2: raise ValueError(f"Vulkan constant {k} occurs {len(pos)} times in one program (a vertex module and a fragment module: 2 at most)")
    for k, pos in found.items():
        if k == "100" and not wobble: continue
        for i in pos:
            b[i:i + 4] = f32(new[k]); stats["spv-" + k] += 1
    if CANARY_MODE == "3":
        b = bytearray(bytes(b).replace(b"LOMS", b"LOMX")); stats["poisoned"] += 1
    return retag_vulkan_modules(code, bytes(b), S, stats) if S != 1 else bytes(b)

def patch_shader(tree, S, stats, shader_name=""):
    blob = bytes(tree["compressedBlob"])
    newblob = b""; offs = []; cls = []
    for pi, plat in enumerate(tree["platforms"]):
        offs.append([]); cls.append([])
        blobs = []
        for j in range(len(tree["offsets"][pi])):
            off, cl, dl = tree["offsets"][pi][j], tree["compressedLengths"][pi][j], tree["decompressedLengths"][pi][j]
            blobs.append(bytearray(lz4.block.decompress(blob[off:off + cl], uncompressed_size=dl)))
        if plat in (15, 18):
            # the table (offset, length, blob index) is at the start of blob 0; a shader with several blobs keeps its programs in the others
            for (eoff, eln, seg) in entries(blobs[0]):
                d = blobs[seg]
                raw = bytes(d[eoff:eoff + eln]); span = code_span(raw, plat)
                if not span: continue
                s_, l, pt = span
                code = raw[s_:s_ + l]
                st = collections.Counter()
                if plat == 15:
                    txt = code.decode("utf-8"); new = canary_glsl(txt, st).encode("utf-8") if CANARY else patch_glsl(txt, S, st).encode("utf-8")
                    assert len(new) == len(code), "text length changed"
                else:
                    new = patch_spirv(code, S, st, wobble=shader_name in WOBBLE_RING_ONLY)
                if new != code:
                    d[eoff + s_:eoff + s_ + l] = new
                stats.update(st); stats["programs-patched" if new != code else "programs-unchanged"] += 1
        for d in blobs:
            c = lz4.block.compress(bytes(d), mode="high_compression", compression=9, store_size=False)
            offs[-1].append(len(newblob)); cls[-1].append(len(c)); newblob += c
    tree["compressedBlob"] = list(newblob) if isinstance(tree["compressedBlob"], list) else newblob
    tree["offsets"] = offs; tree["compressedLengths"] = cls
    return tree

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--bundle", required=True); ap.add_argument("--shader", action="append", required=True)
    ap.add_argument("--stretch", type=float, required=True); ap.add_argument("--out", required=True); ap.add_argument("--tag", default=None)
    a = ap.parse_args()
    S = a.stretch
    env = UnityPy.load(a.bundle)
    report = {"bundle": os.path.basename(a.bundle), "bundle_md5": hashlib.md5(open(a.bundle, "rb").read()).hexdigest(), "stretch": S, "shaders": {}}
    sf = list(env.file.files.values())[0]
    kept = []     # (object reader, patched typetree)
    ab_obj = None
    for o in sf.objects.values():
        if o.type.name == "AssetBundle": ab_obj = o
        if o.type.name != "Shader": continue
        t = o.read_typetree()
        name = t["m_ParsedForm"]["m_Name"]
        if name not in a.shader: continue
        stats = collections.Counter()
        t = patch_shader(t, S, stats, name)
        # the copy keeps the game's own name (0.11.1; 0.11.0 renamed it "<name> (pole xS)", and mods that recognise the game's materials by their shader's name stopped seeing them)
        t["m_ParsedForm"]["m_Name"] = name
        # the shader's own identity (a Hash128 the game keys its shader objects by) is the copy's own too
        g = t["m_AssetGUID"]; new16 = retag(struct.pack("<4I", *[g["data[%d]" % q] & 0xffffffff for q in range(4)]), S)
        for q, v in enumerate(struct.unpack("<4I", new16)): g["data[%d]" % q] = v
        kept.append((o, t, name))
        report["shaders"][name] = dict(stats)
        print(name, dict(stats), flush=True)
    if SCAN:
        print("UNKNOWN statements:", len(UNKNOWN))
        for k, v in UNKNOWN.most_common(): print(v, k)
        sys.exit(1 if UNKNOWN else 0)
    if not kept: sys.exit("no such shader in the bundle")
    ab_old = ab_obj.read_typetree()
    # MINIMAL bundle: only the patched shaders and an AssetBundle object. The shaders' dependencies (other shaders of the game, by PPtr into this file's externals) are kept by
    # keeping the externals they use, renumbered.
    used = sorted({d["m_FileID"] for _, t, _n in kept for d in t["m_Dependencies"] if d["m_FileID"] > 0})
    remap = {old: i + 1 for i, old in enumerate(used)}
    for _, t, _n in kept:
        if any(d["m_FileID"] == 0 for d in t["m_Dependencies"]): sys.exit("a dependency inside the same bundle: not handled (stage 1b)")
        t["m_Dependencies"] = [{"m_FileID": remap[d["m_FileID"]], "m_PathID": d["m_PathID"]} for d in t["m_Dependencies"]]
    newext = [sf.externals[old - 1] for old in used]
    keep_ids = {o.path_id for o, _, _ in kept} | {ab_obj.path_id}
    for pid in list(sf.objects):
        if pid not in keep_ids: del sf.objects[pid]
    sf.externals[:] = newext
    for o, t, _n in kept: o.save_typetree(t)
    cabs = [re.sub(r"^archive:/(CAB-[0-9a-f]+)/.*$", r"\1", e.path).lower() for e in newext]
    preload = []; container = []
    for o, t, n in kept:
        idx = len(preload)
        preload += list(t["m_Dependencies"]) + [{"m_FileID": 0, "m_PathID": o.path_id}]
        container.append(("Assets/Shaders/%s_pole.shader" % n.replace("/", "_"), {"preloadIndex": idx, "preloadSize": len(preload) - idx, "asset": {"m_FileID": 0, "m_PathID": o.path_id}}))
    ab = dict(ab_old); ab["m_PreloadTable"] = preload; ab["m_Container"] = container; ab["m_Dependencies"] = cabs
    ab["m_Name"] = os.path.basename(a.bundle) + "_" + (a.tag or ("pole%g" % S)); ab["m_AssetBundleName"] = ab["m_Name"]
    ab_obj.save_typetree(ab)
    report["kept_objects"] = len(sf.objects); report["externals"] = [e.path for e in newext]
    # a fresh CAB name so that it never meets the game's own copy
    tag = a.tag or ("pole%g" % S)
    f = env.file
    # Unity refuses a second archive of the same name, and the game has the original loaded: the copy gets its own CAB name (32 hex digits, derived from the original's and S),
    # and its AssetBundle object its own name and container paths. The externals (the shaders' dependencies) stay as they are.
    # (a bundle also holds .resS / .resource streams for its meshes and textures: the shaders use none, so they stay out of the copy)
    from UnityPy.files import SerializedFile
    for oldname in list(f.files):
        sf_ = f.files[oldname]
        if not isinstance(sf_, SerializedFile):
            del f.files[oldname]; continue
        h = hashlib.md5((oldname + "|pole|%g" % S + ("|canary" if CANARY else "")).encode()).hexdigest()
        newcab = "CAB-" + h
        sf_ = f.files.pop(oldname)
        try: sf_.name = newcab
        except Exception: pass
        f.files[newcab] = sf_
    data = f.save(packer="lz4")
    os.makedirs(a.out, exist_ok=True)
    path = os.path.join(a.out, "%s_%s" % (os.path.basename(a.bundle), tag))
    open(path, "wb").write(data)
    report["out"] = path; report["out_md5"] = hashlib.md5(data).hexdigest()
    json.dump(report, open(path + ".json", "w"), indent=1)
    print("wrote", path, len(data), report["out_md5"])

if __name__ == "__main__":
    main()
