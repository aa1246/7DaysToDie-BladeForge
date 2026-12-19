"""Repair split triangle corners. The authored positions, winding and 8 material groups stay intact."""
import math
from pathlib import Path
import struct
import sys


def audit(path, repair):
    raw = bytearray(path.read_bytes())
    magic,n,ng = struct.unpack_from('<4sii',raw)
    assert magic == b'MSE1' and ng == 8 and 8000 <= n <= 24000
    verts = [struct.unpack_from('<8f',raw,12+32*i) for i in range(n)]
    off = 12+n*32
    seams = normals = 0
    seen = set()
    for slot in range(ng):
        size, = struct.unpack_from('<i',raw,off+11)
        off += 15
        assert size % 3 == 0 and size >= 3
        for _ in range(size//3):
            ids = struct.unpack_from('<3H',raw,off)
            off += 6
            assert len(set(ids)) == 3 and not seen.intersection(ids)
            seen.update(ids)
            a,b,c = t = [verts[i] for i in ids]
            v = [p[7] for p in t]
            if max(v)-min(v) > .85:
                assert slot in (5,6,7) and min(v) == 0 and max(v) < 1
                seams += 1
                for i,w in zip(ids,v):
                    if w == 0: struct.pack_into('<f',raw,12+32*i+28,1.)
            elif not repair:
                assert max(v)-min(v) < .1
                assert abs((b[6]-a[6])*(c[7]-a[7])-(b[7]-a[7])*(c[6]-a[6])) > 1e-12
            u = [b[j]-a[j] for j in range(3)]
            w = [c[j]-a[j] for j in range(3)]
            face = [u[j]*w[k]-u[k]*w[j] for j,k in ((1,2),(2,0),(0,1))]
            length = math.hypot(*face)
            assert length > 1e-15
            if sum(face[j]*p[j+3] for p in t for j in range(3)) < 0:
                normals += 1
                for i in ids: struct.pack_into('<3f',raw,12+32*i+12,*(x/length for x in face))
    assert off == len(raw) and len(seen) == n
    bottom = min(p[1] for p in verts)
    anchor = max((p for p in verts if abs(p[1]-bottom-.017) < .005),key=lambda p:p[2])
    assert .02 < anchor[2] < .05 and abs(anchor[0]) < .02
    if repair:
        assert seams in (0,48) and normals <= 30
        path.write_bytes(raw)
        audit(path,False)
    else:
        assert seams == normals == 0, path
    return seams,normals

if __name__ == '__main__':
    models = sorted((Path(__file__).resolve().parents[1]/'BladeForge/Resources').glob('*.mse'))
    assert len(models) == 9
    counts = [audit(p,'--repair' in sys.argv) for p in models]
    print('Nine blade meshes verified. Repaired seam faces and local normal faces:',tuple(map(sum,zip(*counts))))
