# SPDX-License-Identifier: MIT
"""Build the BetterWorlds distribution packages for release.

This script packages the contents of hexdist/ into:
1. BetterWorlds-v{version}-hexium.zip (Hexium release)
2. BetterWorlds-v{version}-thunderstore.zip (Standard Thunderstore package)
3. BetterContinents-v{version}-replacement.zip (Direct drop-in replacement package for BC)

Usage: python3 tools/pack_betterworlds.py [v1.0.0]
"""
import json
import pathlib
import subprocess
import sys
import zipfile

REPO = pathlib.Path(__file__).resolve().parent.parent
DIST = REPO / 'hexdist'
BW_DIR = REPO / 'BetterWorlds'
EPOCH = (1980, 1, 1, 0, 0, 0)

version_from_manifest = json.loads((DIST / 'manifest.json').read_text(encoding='utf-8'))['version_number']
tag = sys.argv[1] if len(sys.argv) > 1 else f"v{version_from_manifest}"
version = tag.lstrip('v')

print(f"Packaging BetterWorlds v{version} from {DIST}...")

# 1. Package BetterWorlds source
source_zip_path = DIST / 'BetterWorlds-source.zip'
with zipfile.ZipFile(source_zip_path, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as s_zip:
    for f in BW_DIR.rglob('*'):
        if f.is_file():
            # Exclude build caches and artifacts
            rel = f.relative_to(REPO)
            parts = rel.parts
            if any(p in ('bin', 'obj', '.vs', 'node_modules', '.git') for p in parts):
                continue
            s_zip.write(f, arcname=f"BetterWorlds-{version}/{f.relative_to(BW_DIR)}")

source_buf = source_zip_path.read_bytes()

# 2. Gather base members
members = {name: (DIST / name).read_bytes() for name in (
    'manifest.json', 'README.md', 'CHANGELOG.md', 'LICENSE.md', 'THIRD-PARTY-NOTICES.txt',
    'GUIDE-LICENSE.txt', 'icon.png')}

for dll in (DIST / 'plugins').glob('*.dll'):
    members[f'plugins/{dll.name}'] = dll.read_bytes()

for pdf in DIST.glob('*.pdf'):
    members[pdf.name] = pdf.read_bytes()

if (DIST / 'BetterContinents.gpl').is_file():
    members['BetterContinents.gpl'] = (DIST / 'BetterContinents.gpl').read_bytes()
if (DIST / 'altbiome-palette.png').is_file():
    members['altbiome-palette.png'] = (DIST / 'altbiome-palette.png').read_bytes()

members['BetterWorlds-source.zip'] = source_buf

# 3. Create BetterWorlds packages
out_hexium = DIST / f'BetterWorlds-v{version}-hexium.zip'
out_thunderstore = DIST / f'BetterWorlds-v{version}-thunderstore.zip'

for out_path in (out_hexium, out_thunderstore):
    with zipfile.ZipFile(out_path, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for name, data in members.items():
            info = zipfile.ZipInfo(name, EPOCH)
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, data)
    print(f"Created: {out_path} ({out_path.stat().st_size / 1e6:.2f} MB)")

# 4. Create BetterContinents drop-in replacement package (manifest name = BetterContinents)
bc_manifest = {
    "name": "BetterContinents",
    "version_number": version,
    "website_url": "https://wubarrk.rossgilsonlabs.dev",
    "description": "Next-generation modular overhaul and successor to Better Continents with live multi-layer studio, town builder, weather systems, and world v11-13 import.",
    "dependencies": [
        "denikson-BepInExPack_Valheim-5.4.2350"
    ]
}
bc_members = dict(members)
bc_members['manifest.json'] = json.dumps(bc_manifest, indent=4).encode('utf-8')

out_bc_replacement = DIST / f'BetterContinents-v{version}-betterworlds-replacement.zip'
with zipfile.ZipFile(out_bc_replacement, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for name, data in bc_members.items():
        info = zipfile.ZipInfo(name, EPOCH)
        info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, data)
print(f"Created replacement package: {out_bc_replacement} ({out_bc_replacement.stat().st_size / 1e6:.2f} MB)")

print("All BetterWorlds packages built successfully in hexdist/!")
