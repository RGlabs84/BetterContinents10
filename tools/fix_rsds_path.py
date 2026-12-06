#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""fix_rsds_path.py <dll> - rewrites the PDB path in the DLL's CodeView (RSDS) debug entry to the file's own name (BetterContinents.pdb).

ILRepack writes the merged DLL's debug entry with the full path of the temporary folder it worked in, which holds the builder's home folder
(pdb_match.py: "LOCAL PATH in the build"). The GUID and age that pair the DLL with its PDB are left as they are; the path is replaced in place and
padded with zeros, so the entry keeps its size. Added by Wubarrk on 2026-11-24 (0.11.0). Standard library only.
"""
import os
import struct
import sys


def main(path):
    data = bytearray(open(path, "rb").read())
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    magic = struct.unpack_from("<H", data, pe + 24)[0]
    dd = pe + 24 + (96 if magic == 0x10B else 112)
    dbg_rva, dbg_size = struct.unpack_from("<II", data, dd + 6 * 8)
    if dbg_rva == 0:
        print("no debug directory")
        return 1
    n = struct.unpack_from("<H", data, pe + 6)[0]
    opt = struct.unpack_from("<H", data, pe + 20)[0]
    base = pe + 24 + opt
    off = None
    for i in range(n):
        vsize, rva, rawsize, raw = struct.unpack_from("<IIII", data, base + i * 40 + 8)
        if rva <= dbg_rva < rva + max(vsize, rawsize):
            off = raw + (dbg_rva - rva)
    for i in range(dbg_size // 28):
        _, _, _, _, typ, size, _, ptr = struct.unpack_from("<IIHHIIII", data, off + i * 28)
        if typ == 2 and data[ptr:ptr + 4] == b"RSDS":
            name = (os.path.splitext(os.path.basename(path))[0] + ".pdb").encode()
            room = size - 24
            if len(name) + 1 > room:
                print("the PDB name does not fit the entry")
                return 1
            data[ptr + 24:ptr + size] = name + b"\0" * (room - len(name))
            open(path, "wb").write(data)
            print("CodeView path now", name.decode())
            return 0
    print("no CodeView entry")
    return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
