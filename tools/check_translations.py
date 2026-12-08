#!/usr/bin/env python3
# Added by Wubarrk on 2026-12-07 for the studio's 9L localization (0.12.0).
# SPDX-License-Identifier: MIT
"""Check Translations/<Language>/bettercontinents.json against the English compiled into BcLocalization.cs (9L schema; after Njord's and
BlightedHeart's tools/check_translations.py, token prefix bc_).

Every check ends PASS or FAIL with a denominator. A missing key is not an error (English shows), only reported.
  py -3 -X utf8 tools/check_translations.py            check
  py -3 -X utf8 tools/check_translations.py --english  (re)write Translations/English/bettercontinents.json from the code first
"""
import json
import os
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LANGS = ["English", "German", "French", "Spanish", "Portuguese_Brazilian", "Russian", "Polish", "Chinese", "Korean", "Japanese"]
FORBIDDEN = set(" (){}[]+-!?/\\&%,.:-=<>\n")      # Valheim's Localization word ends, for token names
# Folders that are not this mod's source: tools hold separate programs, share/ holds copies of its sources, the dist-* and hexdist/results folders hold builds.
SKIP_DIRS = {"tools", "obj", "bin", "share", "hexdist", "results", "bf013", "nd103", "gates", "patcher", "unity", "assets", "docs", "Translations", ".git", "misc", "palettes"}
FILE = "bettercontinents.json"

src = (ROOT / "BcLocalization.cs").read_text(encoding="utf-8")
block = src[src.index("Dictionary<string, string> English"):]
block = block[:block.index("\n  };")]


def unescape(s):
    return s.encode("utf-8").decode("unicode_escape").encode("latin-1").decode("utf-8") if "\\" in s else s


ENTRY = r'\{\s*"(bc_\w+)",\s*"((?:[^"\\]|\\.)*)"\s*\}'
pairs = re.findall(ENTRY, block)
english = {k: unescape(v) for k, v in pairs}
order = [k for k, _ in pairs]          # the code's order is the English file's order

if "--english" in sys.argv:
    path = ROOT / "Translations" / "English" / FILE
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({k: english[k] for k in order}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"wrote {path.relative_to(ROOT)} ({len(order)} keys)")

checks, fails = 0, []
notes = []


def need(ok, msg):
    global checks
    checks += 1
    if not ok:
        fails.append(msg)


need(len(english) > 0, "no English dictionary found in BcLocalization.cs")
need(len(order) == len(english), "a key appears twice in the English dictionary")
need(block.count('{ "bc_') == len(order), "an entry of the English dictionary is not of the form { \"bc_key\", \"text\" } (the checker cannot read it)")
for key, text in english.items():
    need(not (set(key) & FORBIDDEN), f"token {key} holds a character Valheim's Localization ends a word on")
    need(re.fullmatch(r"bc_[a-z0-9_]+", key) is not None, f"token {key} is not bc_<area>_<name> in lower case")
    need(text != "", f"{key}: the English text is empty")
    holes = sorted(set(re.findall(r"\$(\d)", text)))
    need(holes == [str(i) for i in range(1, len(holes) + 1)], f"{key}: its $ values are not $1, $2 ... in a row ({holes})")
    need(re.search(r"\$(?!\d)", text) is None, f"{key}: the English holds a '$' that is not $1 to $9")

files = []
for dirpath, dirnames, filenames in os.walk(ROOT):
    # Prune before descending: those folders are never opened.
    dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS and not d.startswith("dist")]
    for name in filenames:
        if name.endswith(".cs") and name != "BcLocalization.cs":
            files.append(pathlib.Path(dirpath) / name)
corpus = {p: p.read_text(encoding="utf-8-sig") for p in files}
code = "".join(corpus.values())
used = set()
# BcText.Count("stem", n, ...): the _one and _many keys
stems = set(re.findall(r'BcText\.Count\("(bc_[a-z0-9_]+)"', code))
for stem in stems:
    used |= {stem + "_one", stem + "_many"}
# BcText.L("key") / En("key"), also both arms of a ?: choice: every key literal on a line that calls BcText
for line in code.splitlines():
    if "BcText." in line:
        used |= {k for k in re.findall(r'"(bc_[a-z0-9_]+)"', line) if k not in stems}
# a built prefix such as "bc_x_" is not a token (9L trap 10)
used = {k for k in used if not k.endswith("_")}
for key in sorted(used):
    need(key in english, f"code uses {key} but it has no English text")

# bc_msg_ keys are English the code keeps (compared, logged, sent) and BcText.Shown translates: they are matched by their text, never called by name. Each one's
# English must be found in the code (the fixed pieces between its $ values), or the key can never match anything.
code_text = code.replace('\\"', '"')
msg_keys = [k for k in english if k.startswith("bc_msg_")]
for key in msg_keys:
    pieces = [p for p in re.split(r"\$\d", english[key]) if len(p.strip()) >= 4]
    for piece in pieces:
        # BakedTransfer.Problem puts "Better Continents: " in front of a reason it is given, so the reason alone is in the code.
        bare = piece[len("Better Continents: "):] if piece.startswith("Better Continents: ") else piece
        need(piece in code_text or bare in code_text, f"{key}: its English text \"{piece}\" is not in the code, so Shown can never find it")
unused = sorted(k for k in english if k not in used and not k.startswith("bc_msg_"))
for key in unused:
    need(False, f"{key} has English text but no code uses it")

for lang in LANGS:
    path = ROOT / "Translations" / lang / FILE
    need(path.is_file(), f"{lang}: {path.relative_to(ROOT)} missing")
    if not path.is_file():
        notes.append(f"{lang}: file missing (English shows)")
        continue
    raw = path.read_bytes()
    need(not raw.startswith(b"\xef\xbb\xbf"), f"{lang}: file has a UTF-8 BOM")
    try:
        data = json.loads(raw.decode("utf-8"))
    except Exception as e:      # noqa: BLE001
        need(False, f"{lang}: not valid UTF-8 JSON ({e})")
        continue
    for key, text in data.items():
        need(key in english, f"{lang}: unknown key {key}")
        need(isinstance(text, str), f"{lang}: {key} is not a string")
        if key not in english or not isinstance(text, str):
            continue
        want = sorted(set(re.findall(r"\$\d", english[key])))
        need(sorted(set(re.findall(r"\$\d", text))) == want or not text, f"{lang}: {key} must keep the placeholders {want}")
        need(re.search(r"\$(?!\d)", text) is None, f"{lang}: {key} holds a '$' that is not $1/$2 (Valheim would read it as a token)")
        need("\n" not in text or "\n" in english[key], f"{lang}: {key} holds a line break the English has not")
    if lang == "English":
        need(data == english, "English JSON differs from the English compiled into BcLocalization.cs")
        need(list(data) == order, "English JSON is not in the code's order")
    missing = [k for k in english if not data.get(k)]
    notes.append(f"{lang}: {len(english) - len(missing)} of {len(english)} keys" + (f" (English shows for {len(missing)})" if missing and len(missing) < 8 else ""))

areas = {}
for key in english:
    area = key.split("_")[1]
    areas[area] = areas.get(area, 0) + 1
print(f"  code uses {len(used)} tokens by name, {len(msg_keys)} more are matched by text; English has {len(english)}")
print("  by area: " + ", ".join(f"{a} {n}" for a, n in sorted(areas.items())))
for n in notes:
    print("  " + n)
print(f"check_translations: {len(fails)} failed of {checks} checks -> {'PASS' if not fails else 'FAIL'}")
for f in fails:
    print("  FAIL", f)
sys.exit(1 if fails else 0)
