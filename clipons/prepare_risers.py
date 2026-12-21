# The Picatinny risers that lift a clip-on to a holographic sight's height: three lengths, black and FDE, from
# Akinaro's free "Picatinny Rail Deck" (same CGTrader author as the AN/PVS-27 and UTC XII). Writes what
# RiserBuilder.cs reads: Assets/RiserSource/<key>/{mesh.bin,info.json,albedo.png,normal.png,spec.png}.
# Usage: python prepare_risers.py
#
# The source is in inches, +X along the rail, +Y up. Its rail contact is at y 0.119 and its top at 0.784, which lifts
# by 16.9 mm: too high for a UTC XII (axis 32 mm) before an EXPS3 (43.4 mm). The plain neck between the clamp blocks
# (top at 0.329) and the rail's underside (0.544) carries no vertices, so everything above it comes down as one:
# 13.0 mm of lift, and a clamp on top still just clears the blocks below, so risers stack.
import json, struct
from pathlib import Path
import numpy as np
import prepare
from prepare import read_obj, face_normal, triangulate, prepare_textures

SRC = Path(__file__).resolve().parent / 'src/riser'
UNITY = prepare.UNITY.parent / 'RiserSource'
INCH = 0.0254
CONTACT, TOP, CENTRE_Z = 0.1190, 0.7841, 0.0451
NECK = (0.331, 0.542)
LIFT = 0.0130
RISERS = {'s': 'short', 'm': 'medium', 'l': 'long'}


def mesh(size, key, out):
    V, VT, faces = read_obj(SRC / f'picatinny_deck_{size}.obj')
    assert not ((V[:, 1] > NECK[0]) & (V[:, 1] < NECK[1])).any(), 'the neck has vertices'
    V = V.copy()
    V[V[:, 1] > NECK[1], 1] -= (TOP - CONTACT) - LIFT / INCH
    FN = np.array([face_normal(V[[c[0] for c in f]]) for _, f in faces])
    around = [[] for _ in V]
    for fi, (_, f) in enumerate(faces):
        p = V[[c[0] for c in f]]
        for k, c in enumerate(f):
            a, b = p[k - 1] - p[k], p[(k + 1) % len(p)] - p[k]
            around[c[0]].append((fi, np.arccos(np.clip(a @ b / (np.linalg.norm(a) * np.linalg.norm(b) + 1e-12), -1, 1))))
    # OBJ (right-handed) -> EFT mod frame (left-handed): along the barrel +Z, across +X, up +Y; det -1.
    M = np.array([[0, 0, 1.0], [0, 1, 0], [1, 0, 0]])
    middle = (V[:, 0].min() + V[:, 0].max()) / 2
    P = (V - [middle, CONTACT, CENTRE_Z]) @ M.T * INCH
    limit = np.cos(np.radians(prepare.SMOOTH_DEG))
    verts, index, tris = [], {}, []
    for fi, (_, f) in enumerate(faces):
        ids = []
        for v, vt in f:
            n = sum(FN[g] * w for g, w in around[v] if FN[g] @ FN[fi] > limit)
            n = tuple(np.round(M @ (n / np.linalg.norm(n)), 5))
            k = (v, vt, n)
            if k not in index:
                index[k] = len(verts); verts.append((P[v], n, VT[vt]))
            ids.append(index[k])
        facing = M @ FN[fi]
        for a, b, c in triangulate(V[[c_[0] for c_ in f]], FN[fi]):
            if np.cross(P[f[b][0]] - P[f[a][0]], P[f[c][0]] - P[f[a][0]]) @ facing < 0: b, c = c, b
            tris += [ids[a], ids[b], ids[c]]
    pos, nor, uv = (np.array([v[i] for v in verts], '<f4') for i in range(3))
    with open(out / 'mesh.bin', 'wb') as h:
        h.write(struct.pack('<iii', len(pos), 1 | 2 | 8, 1))
        h.write(pos.tobytes()); h.write(nor.tobytes()); h.write(uv.tobytes())
        h.write(struct.pack('<i', len(tris))); h.write(np.array(tris, '<i4').tobytes())
    lo, hi = pos.min(0), pos.max(0)
    # outward windings: the mesh's signed volume (Unity's left-handed cross) must be positive
    T = pos[np.array(tris).reshape(-1, 3)]
    volume = np.einsum('ij,ij->i', T[:, 0], np.cross(T[:, 1], T[:, 2])).sum() / 6
    info = {'key': key, 'boundsMin': lo.tolist(), 'boundsMax': hi.tolist(), 'lift': LIFT}
    (out / 'info.json').write_text(json.dumps(info, indent=1))
    print('RISER', key, 'mm', (lo * 1000).round(1), (hi * 1000).round(1), 'tris', len(tris) // 3, 'volume cm3 %.1f, %.0f g of aluminium' % (volume * 1e6, volume * 2.7e6))


if __name__ == '__main__':
    prepare.TEX_SIZE = 1024
    for colour, folder in (('', SRC / 'textures'), ('_fde', SRC / 'textures/FDE')):
        t = {k: str(d / f'picatinny_deck_{n}.png') for k, d, n in (('base', folder, 'BaseColor'), ('rough', folder, 'Roughness'), ('metal', folder, 'Metallic'),
             ('normal', SRC / 'textures', 'Normal'), ('ao', SRC / 'textures', 'ambient_occlusion'))}
        cfg = {'textures': {'body': {**t, 'normal_dx': False}}}
        if not colour: cfg.update(albedo_target=0.03, sheen=0.6)   # as the black AN/PVS-27
        for i, (size, name) in enumerate(RISERS.items()):
            key = f'riser_{name}{colour}'
            out = UNITY / key
            out.mkdir(parents=True, exist_ok=True)
            mesh(size, key, out)
            if i == 0: prepare_textures(cfg, out); first = out
            else:
                for n in ('albedo', 'normal', 'spec'): (out / f'{n}.png').write_bytes((first / f'{n}.png').read_bytes())
