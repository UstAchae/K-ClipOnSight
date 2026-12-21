# Writes package/db/top_rails.json: for every vanilla item with rail slots, which of them sit straight on top,
# judged from the slot node positions in the item's prefab: {item: {slot: on top}}. Modded items (and vanilla
# items with slots other mods add) come from the item list of the SPT server running with those mods, and are
# measured from their bundles in the mod folders; without a server they stay as the table has them. Whatever
# still can't be measured falls back to name rules on the server.
# What a slot accepts is decided by the server at load time, after other mods have added their entries:
# handguard slots taking a red dot or a scope mount, and any slot taking the NcStar MPR45 backup rail, whose
# places the user chose as the reference for where a clip-on belongs. Slot names don't say where a rail is
# (the Zenit B-10's mod_tactical is a side rail), and slot nodes all share one rotation, so position is the
# only reliable signal. Modded items fall back to name rules on the server.
import json, collections, ssl, statistics, urllib.request, zlib
from pathlib import Path
from concurrent.futures import ProcessPoolExecutor
import numpy as np
import UnityPy

W = Path(__file__).resolve().parent
ITEMS = Path(r'D:/games/SPT-4.1.6/SPT_Runtime/SPT_Data/database/templates/items.json')
GAME = Path(r'D:/games/SPT-4.1.6/EscapeFromTarkov_Data/StreamingAssets/Windows')
MODS = Path(r'D:/games/SPT-4.1.6/SPT_Runtime/user/mods')
SERVER = 'https://127.0.0.1:6969/client/items'
# Rails that point down although they are the top of their own part: the KRISS Vector's Mk5 rail goes on the
# foregrip slot, the KAC M5 RAS lower is a lower handguard.
DOWN = {'041b41f150f15b4100000000', '68a63ce2e1fb670852024667'}
RAIL_SLOTS = ('mod_scope', 'mod_mount', 'mod_tactical', 'mod_sight')  # same prefixes as PVS22Mod.cs

def rotate(q, v):
    u, w = np.array(q[:3]), q[3]
    return 2 * u.dot(v) * u + (w * w - u.dot(u)) * v + 2 * w * np.cross(u, v)

def slot_positions(bundle, names):
    """Slot node positions in the prefab root's frame (x across, y up, z along the barrel). The root's own place is
    left out: the game puts it at the slot (ContainerCollectionView.InsertItem), and some modded prefabs were
    saved well off their centreline (the HK 417 quad rail by 13 cm), which read as a side rail."""
    pos = {}
    for o in UnityPy.load(str(bundle)).objects:
        if o.type.name != 'Transform': continue
        t = o.read(); name = t.m_GameObject.read().m_Name
        if name not in names or name in pos: continue
        p = np.zeros(3)
        while t.m_Father and t.m_Father.path_id != 0:
            q, lp, s = t.m_LocalRotation, t.m_LocalPosition, t.m_LocalScale
            p = rotate((q.x, q.y, q.z, q.w), p * np.array([s.x, s.y, s.z])) + np.array([lp.x, lp.y, lp.z])
            t = t.m_Father.read()
        pos[name] = p
    return pos

def nodes(job):
    try: return slot_positions(*job)
    except Exception as e: return e

top, rejected = collections.defaultdict(dict), []

WEAPON, HANDGUNS = '5422acb9af1c889c16000029', ('5447b5cf4bdc2d65278b4567', '617f1ef5e8b54b0998387733')

def ancestors(k, items):
    seen = []
    while k in items and k not in seen: seen.append(k); k = items[k].get('_parent')
    return seen

def measure(k, v, pos, line=()):
    slots = v['_props']['Slots']
    rails = [s['_name'] for s in slots if s['_name'].startswith(RAIL_SLOTS)]
    if k in DOWN: top[k].update(dict.fromkeys(rails, False)); return
    # A gun's own prefab keeps its slots about 13 cm off the root, all in one plane: its centreline is that of the
    # parts that always sit on it (magazine, grip, stock, barrel). Handguns are left alone: their rail is underneath.
    if WEAPON in line and pos and not any(h in line for h in HANDGUNS):
        middle = statistics.median([p[0] for n, p in pos.items() if not n.startswith(RAIL_SLOTS)] or [p[0] for p in pos.values()])
        pos = {n: p - np.array([middle, 0, 0]) for n, p in pos.items()}
    highest = max((p[1] for p in pos.values() if abs(p[0]) < 0.006), default=None)
    for name in rails:
        p = pos.get(name)
        if p is None: continue  # no node for it in this model (a slot another mod added): left to the server's fallback
        # On the centreline and the highest rail level (within 1 cm of the top-most centred slot), and either
        # 2 cm above the lowest other slot (origins differ between items) or on an item whose slots all run
        # along that same top line (gas-tube rails, scout mounts, receiver top rails).
        others = [q for m, q in pos.items() if m != name]
        lowest = min((q[1] for q in others), default=-0.02)
        one_line = p is not None and all(abs(q[0]) < 0.006 and abs(q[1] - p[1]) < 0.01 for q in others)
        if p is not None and abs(p[0]) < 0.006 and p[1] > highest - 0.01 and (p[1] > lowest + 0.02 or one_line):
            top[k][name] = True
        else:
            top[k][name] = False
            rejected.append((v['_name'], name, p.round(3).tolist()))

def has_rails(v):
    return any(s['_name'].startswith(RAIL_SLOTS) for s in v['_props'].get('Slots') or [])

def main():
    items = json.loads(ITEMS.read_text(encoding='utf-8'))
    jobs = []
    for k, v in items.items():
        if v.get('_type') != 'Item' or not has_rails(v): continue
        path = v['_props'].get('Prefab', {}).get('path')
        if path and (GAME / path).exists(): jobs.append((k, v, GAME / path))
    vanilla = len(jobs)

    # Modded items, by the prefab path the server reports: a bundle in some mod's bundles folder, or the
    # game's own when a clone reuses a vanilla model.
    out = W / 'package/db/top_rails.json'
    kept = json.loads(out.read_text(encoding='utf-8')) if out.exists() else {}
    mod_bundles = {}
    for b in MODS.glob('*/**/*.bundle'):
        rel = b.relative_to(MODS).as_posix()
        if '/bundles/' in rel: mod_bundles.setdefault(rel.split('/bundles/', 1)[1].lower(), b)
    missing = []
    try:
        q = urllib.request.Request(SERVER, data=b'{}', headers={'Content-Type': 'application/json', 'responsecompressed': '0', 'requestcompressed': '0'})
        raw = urllib.request.urlopen(q, context=ssl._create_unverified_context(), timeout=50).read()
        live = json.loads(raw if raw[:1] == b'{' else zlib.decompress(raw))['data']
    except OSError as e:
        live = {}; print('NO SERVER, modded items kept as they were:', e)
    for k, v in live.items():
        if v.get('_type') != 'Item' or k.startswith('67a0c0de') or not has_rails(v): continue
        if k in items and [s['_name'] for s in v['_props']['Slots']] == [s['_name'] for s in items[k]['_props'].get('Slots') or []]: continue
        path = (v['_props'].get('Prefab') or {}).get('path') or ''
        bundle = mod_bundles.get(path.lower()) or (GAME / path if path and (GAME / path).exists() else None)
        if bundle is None: missing.append((v.get('_name'), path)); continue
        jobs.append((k, v, bundle))
    with ProcessPoolExecutor(8) as pool:
        found = list(pool.map(nodes, [(b, {s['_name'] for s in v['_props']['Slots']}) for _, v, b in jobs], chunksize=8))
    for (k, v, bundle), pos in zip(jobs, found):
        if isinstance(pos, Exception): missing.append((v.get('_name'), f'{bundle}: {pos}'))
        else: measure(k, v, pos, ancestors(k, live or items))
    for k, v in kept.items(): top[k] = {**v, **top.get(k, {})}

    out.write_text(json.dumps(dict(sorted(top.items())), indent=1), encoding='utf-8')
    for m in missing: print('UNMEASURED', *m)
    print('TOP_RAILS', sum(sum(v.values()) for v in top.values()), 'top slots of', sum(map(len, top.values())), 'rail slots on',
          len(top), 'items', f'({vanilla} vanilla, {len(top) - vanilla} modded; {len(missing)} modded without a bundle) ->', out)

if __name__ == '__main__': main()
