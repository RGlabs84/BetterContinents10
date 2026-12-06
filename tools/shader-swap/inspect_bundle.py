# SPDX-License-Identifier: MIT
import sys, UnityPy
b = sys.argv[1]; names = set(sys.argv[2:])
env = UnityPy.load(b)
sf = list(env.file.files.values())[0]
print("objects", len(sf.objects), "externals", [e.path for e in sf.externals])
import collections
print(collections.Counter(o.type.name for o in sf.objects.values()).most_common(6))
for o in sf.objects.values():
    if o.type.name == "Shader":
        t = o.read_typetree()
        n = t["m_ParsedForm"]["m_Name"]
        if n in names:
            print(n, o.path_id, "size", o.byte_size, "platforms", t["platforms"], "deps", t["m_Dependencies"], "nonmod", len(t["m_NonModifiableTextures"]))
    if o.type.name == "AssetBundle":
        t = o.read_typetree()
        print("AB", t["m_Name"], "preload", len(t["m_PreloadTable"]), "container", len(t["m_Container"]), "deps", t["m_Dependencies"][:5])
