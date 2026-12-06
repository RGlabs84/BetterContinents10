# SPDX-License-Identifier: MIT
"""Build the Hexium upload zip for a tagged release.

The zip holds HexiumDist's package files, the built DLL, the five PDFs with their GPL-3.0 text
(the Better Continents Guide, Export & Import, the easy guide, Baked buildings, the easy guide, Water and lakes, the easy guide, and Map-making: a skill for AI agents), the alt-biome colour scheme (the
Krita/GIMP palette and the printable chart from palettes/), and the exact source of the release:
LGPL-2.1 section 4 wants the source to travel with the DLL.

Before running: build the mod, copy the DLL to HexiumDist/plugins/ and dist/patchers/ to HexiumDist/patchers/ (0.11.0: the preloader patcher), put the guide at
HexiumDist/BetterContinents-Guide.pdf, the export guide at HexiumDist/BetterContinents-Export-Guide.pdf, the AI
skill at HexiumDist/BetterContinents-AI-Skill.pdf and the baking guide at HexiumDist/BetterContinents-Baking-Guide.pdf
(or pass their paths), and tag the release commit. The export guide is built by
BetterContinents-Guide/export-guide/build_export_guide.py, the baking guide by
BetterContinents-Guide/baking-guide/build_baking_guide.py (0.10.4), the water guide (0.10.5) at HexiumDist/BetterContinents-Water-Guide.pdf, built by
BetterContinents-Guide/water-guide/build_water_guide.py, the AI skill by
BetterContinents-TestMaps/ai-skill/build_ai_skill_pdf.py.

Usage: python3 tools/pack_hexium.py v0.9.0 [path/to/BetterContinents-Guide.pdf [path/to/BetterContinents-Export-Guide.pdf [path/to/BetterContinents-AI-Skill.pdf [path/to/BetterContinents-Baking-Guide.pdf [path/to/BetterContinents-Water-Guide.pdf]]]]]

A branch or commit works in place of the tag, for a pre-release package to test before tagging.
"""
import json
import pathlib
import subprocess
import sys
import zipfile

REPO = pathlib.Path(__file__).resolve().parent.parent
DIST = REPO / 'HexiumDist'
EPOCH = (1980, 1, 1, 0, 0, 0)

tag = sys.argv[1]
pdf = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else DIST / 'BetterContinents-Guide.pdf'
export_pdf = pathlib.Path(sys.argv[3]) if len(sys.argv) > 3 else DIST / 'BetterContinents-Export-Guide.pdf'
skill_pdf = pathlib.Path(sys.argv[4]) if len(sys.argv) > 4 else DIST / 'BetterContinents-AI-Skill.pdf'
baking_pdf = pathlib.Path(sys.argv[5]) if len(sys.argv) > 5 else DIST / 'BetterContinents-Baking-Guide.pdf'
water_pdf = pathlib.Path(sys.argv[6]) if len(sys.argv) > 6 else DIST / 'BetterContinents-Water-Guide.pdf'
for need in (pdf, export_pdf, skill_pdf, baking_pdf, water_pdf):
    if not need.is_file():
        sys.exit(f'{need} not found: build it and put it there, or pass its path (usage: top of tools/pack_hexium.py)')
version = json.loads((DIST / 'manifest.json').read_text(encoding='utf-8'))['version_number']
is_tag = subprocess.run(['git', '-C', str(REPO), 'rev-parse', '-q', '--verify', f'refs/tags/{tag}'],
                        capture_output=True).returncode == 0
if not is_tag:
    print(f'{tag} is not a tag: building a pre-release package from it')
elif tag.lstrip('v') != version:
    sys.exit(f'tag {tag} does not match manifest version {version}')

# Art sources in misc/ are not part of the build, and HexiumDist is the package itself.
source = subprocess.run(['git', '-C', str(REPO), 'archive', '--format=zip',
                         f'--prefix=BetterContinents-{version}/', tag, '.',
                         ':(exclude)misc', ':(exclude)HexiumDist'],
                        capture_output=True, check=True).stdout

members = {name: (DIST / name).read_bytes() for name in (
    'manifest.json', 'README.md', 'CHANGELOG.md', 'LICENSE.md', 'THIRD-PARTY-NOTICES.txt',
    'GUIDE-LICENSE.txt', 'icon.png')}
members['plugins/BetterContinents.dll'] = (DIST / 'plugins/BetterContinents.dll').read_bytes()
# Every package ships the PDB that matches its DLL (owner, 2026-11-20); check the pair with libs-Tools/pdb_match.py.
members['plugins/BetterContinents.pdb'] = (DIST / 'plugins/BetterContinents.pdb').read_bytes()
# 0.11.0: the preloader patcher (BepInEx/patchers/ in the mod manager): lets mods built for Valheim 1.0.21 run on 1.0.30. Copy dist/patchers/ to HexiumDist/patchers/ before packing.
members['patchers/BetterContinents.Compat.dll'] = (DIST / 'patchers/BetterContinents.Compat.dll').read_bytes()
if (DIST / 'patchers/BetterContinents.Compat.pdb').exists():
    members['patchers/BetterContinents.Compat.pdb'] = (DIST / 'patchers/BetterContinents.Compat.pdb').read_bytes()
members['BetterContinents-Guide.pdf'] = pdf.read_bytes()
members['BetterContinents-Export-Guide.pdf'] = export_pdf.read_bytes()
members['BetterContinents-AI-Skill.pdf'] = skill_pdf.read_bytes()
members['BetterContinents-Baking-Guide.pdf'] = baking_pdf.read_bytes()
members['BetterContinents-Water-Guide.pdf'] = water_pdf.read_bytes()
members['BetterContinents.gpl'] = (REPO / 'palettes/BetterContinents.gpl').read_bytes()
members['altbiome-palette.png'] = (REPO / 'palettes/altbiome-palette.png').read_bytes()
# 0.11.0: the sample map for The Wastes (tools/sample-wastes/make_sample.py): a biome map and its legend, with the biome "wastes" painted in two wedges.
for name in ('biomemap.png', 'biomemap.txt'):
    members['samples/wastes/' + name] = (REPO / 'assets/samples/wastes' / name).read_bytes()
members['BetterContinents-source.zip'] = source

out = DIST / f'BetterContinents-v{version}-hexium.zip'
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for name, data in members.items():
        info = zipfile.ZipInfo(name, EPOCH)
        info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, data)
print(f'{out}: {out.stat().st_size / 1e6:.1f} MB')
