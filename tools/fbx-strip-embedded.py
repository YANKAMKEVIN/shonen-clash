#!/usr/bin/env python3
"""Vide les médias incorporés (textures) d'un FBX binaire sans rien changer d'autre.

Usage :
  python3 -I tools/fbx-strip-embedded.py --check  <in.fbx>            # aller-retour, doit être identique
  python3 -I tools/fbx-strip-embedded.py <in.fbx> <out.fbx>            # écrit la version allégée
  python3 -I tools/fbx-strip-embedded.py --in-place <a.fbx> [<b.fbx>]  # remplace les fichiers

Le projet n'importe ni les matériaux ni les textures des modèles Mixamo (voir
Editor/CharacterImportSettings.cs) ; les blobs « Video/Content » sont donc du
poids mort dans le dépôt. Le format binaire FBX 7.5+ (offsets 64 bits) est
réécrit nœud par nœud ; seuls les blobs des nœuds Video (propriété Content de
type R) sont remplacés par des blobs vides.
"""
import struct
import sys
import os

MAGIC = b"Kaydara FBX Binary  \x00\x1a\x00"


class Node:
    __slots__ = ("name", "props", "children", "terminated")

    def __init__(self, name, props, children, terminated):
        self.name = name
        self.props = props          # liste de (code, valeur)
        self.children = children
        self.terminated = terminated  # un enregistrement nul suit les enfants


class Reader:
    def __init__(self, data):
        self.d = data
        self.pos = 0
        self.version = struct.unpack_from("<I", data, 23)[0]
        self.wide = self.version >= 7500
        self.pos = 27

    def u8(self):
        v = self.d[self.pos]; self.pos += 1; return v

    def u32(self):
        v = struct.unpack_from("<I", self.d, self.pos)[0]; self.pos += 4; return v

    def off(self):
        if self.wide:
            v = struct.unpack_from("<Q", self.d, self.pos)[0]; self.pos += 8
        else:
            v = self.u32()
        return v

    def prop(self):
        code = chr(self.u8())
        if code in "YCIFDL":
            size = {"Y": 2, "C": 1, "I": 4, "F": 4, "D": 8, "L": 8}[code]
            raw = self.d[self.pos:self.pos + size]; self.pos += size
            return (code, raw)
        if code in "fdlib":
            n = self.u32(); enc = self.u32(); clen = self.u32()
            if enc == 0:
                clen = n * {"f": 4, "d": 8, "l": 8, "i": 4, "b": 1}[code]
            raw = self.d[self.pos:self.pos + clen]; self.pos += clen
            return (code, (n, enc, raw))
        if code in "SR":
            n = self.u32()
            raw = self.d[self.pos:self.pos + n]; self.pos += n
            return (code, raw)
        raise ValueError(f"type de propriété inconnu {code!r} à {self.pos}")

    def null_size(self):
        return 25 if self.wide else 13

    def node(self):
        start = self.pos
        end = self.off()
        nprops = self.off()
        plen = self.off()
        nlen = self.u8()
        if end == 0:
            # enregistrement nul
            self.pos = start + self.null_size()
            return None
        name = self.d[self.pos:self.pos + nlen]; self.pos += nlen
        pstart = self.pos
        props = [self.prop() for _ in range(nprops)]
        assert self.pos == pstart + plen, (name, self.pos, pstart + plen)
        children = []
        terminated = False
        while self.pos < end:
            child = self.node()
            if child is None:
                terminated = True
                break
            children.append(child)
        assert self.pos == end, (name, self.pos, end)
        return Node(name, props, children, terminated)

    def read(self):
        top = []
        while True:
            n = self.node()
            if n is None:
                break
            top.append(n)
        footer = self.d[self.pos:]
        return top, footer


class Writer:
    def __init__(self, version):
        self.version = version
        self.wide = version >= 7500
        self.out = bytearray()

    def off(self, v):
        self.out += struct.pack("<Q" if self.wide else "<I", v)

    def prop(self, p):
        code, val = p
        self.out += code.encode()
        if code in "YCIFDL":
            self.out += val
        elif code in "fdlib":
            n, enc, raw = val
            self.out += struct.pack("<III", n, enc, len(raw) if enc else len(raw))
            self.out += raw
        else:
            self.out += struct.pack("<I", len(val)) + val

    def node(self, n):
        start = len(self.out)
        self.off(0); self.off(len(n.props)); self.off(0)
        self.out.append(len(n.name)); self.out += n.name
        pstart = len(self.out)
        for p in n.props:
            self.prop(p)
        plen = len(self.out) - pstart
        for c in n.children:
            self.node(c)
        if n.terminated:
            self.out += b"\0" * (25 if self.wide else 13)
        end = len(self.out)
        fmt = "<Q" if self.wide else "<I"
        w = 8 if self.wide else 4
        struct.pack_into(fmt, self.out, start, end)
        struct.pack_into(fmt, self.out, start + 2 * w, plen)

    def write(self, top, footer):
        self.out += MAGIC + struct.pack("<I", self.version)
        for n in top:
            self.node(n)
        self.out += b"\0" * (25 if self.wide else 13)
        # Pied : 16 octets d'identifiant, 4 zéros, bourrage à 16, version, 120 zéros, 16 octets finaux.
        # Le SDK FBX place le numéro de version à 4 modulo 16, de sorte que les 120 zéros
        # et les 16 octets finaux terminent le fichier sur un multiple de 16.
        self.out += footer[:16]
        self.out += b"\0" * 4
        pad = (4 - len(self.out)) % 16
        if pad == 0:
            pad = 16
        self.out += b"\0" * pad
        self.out += struct.pack("<I", self.version)
        self.out += b"\0" * 120
        self.out += footer[-16:]
        return bytes(self.out)


def strip(top):
    """Vide Content dans les nœuds Video ; renvoie (nb vidés, octets gagnés)."""
    count = 0
    saved = 0
    def visit(n):
        nonlocal count, saved
        if n.name == b"Video":
            for c in n.children:
                if c.name == b"Content" and c.props and c.props[0][0] == "R" and c.props[0][1]:
                    saved += len(c.props[0][1])
                    c.props[0] = ("R", b"")
                    count += 1
        for c in n.children:
            visit(c)
    for n in top:
        visit(n)
    return count, saved


def load(path):
    data = open(path, "rb").read()
    if not data.startswith(MAGIC):
        raise SystemExit(f"{path} : pas un FBX binaire")
    r = Reader(data)
    top, footer = r.read()
    return data, r.version, top, footer


def main(argv):
    if not argv:
        print(__doc__); return 2
    if argv[0] == "--check":
        for p in argv[1:]:
            data, ver, top, footer = load(p)
            out = Writer(ver).write(top, footer)
            same = out == data
            print(f"{'OK ' if same else 'DIFF'} {p} ({len(data)} octets, v{ver})")
            if not same:
                i = next((k for k in range(min(len(out), len(data))) if out[k] != data[k]), min(len(out), len(data)))
                print(f"   première différence à {i} ; tailles {len(data)} -> {len(out)}")
                return 1
        return 0
    if argv[0] == "--in-place":
        pairs = [(p, p) for p in argv[1:]]
    else:
        if len(argv) != 2:
            print(__doc__); return 2
        pairs = [(argv[0], argv[1])]
    for src, dst in pairs:
        data, ver, top, footer = load(src)
        n, saved = strip(top)
        out = Writer(ver).write(top, footer)
        tmp = dst + ".tmp"
        with open(tmp, "wb") as f:
            f.write(out)
        os.replace(tmp, dst)
        print(f"{src}: {n} média(s) vidé(s), {len(data)/1e6:.1f} Mo -> {len(out)/1e6:.1f} Mo")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
