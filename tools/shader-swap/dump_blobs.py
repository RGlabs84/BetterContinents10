# SPDX-License-Identifier: MIT
import sys, os, UnityPy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from swaplib import decompress_platform
b, out = sys.argv[1], sys.argv[2]; names = set(sys.argv[3:])
os.makedirs(out, exist_ok=True)
env = UnityPy.load(b)
for o in env.objects:
    if o.type.name != "Shader": continue
    t = o.read_typetree(); n = t["m_ParsedForm"]["m_Name"]
    if n not in names: continue
    for pi, plat in enumerate(t["platforms"]):
        for j, d in enumerate(decompress_platform(t, pi)):
            open(os.path.join(out, "%s__p%d__%d.bin" % (n.replace("/", "_"), plat, j)), "wb").write(d)
    print(n, "dumped", flush=True)
