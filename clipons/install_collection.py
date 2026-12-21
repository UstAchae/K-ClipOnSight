# Puts this mod's current server build, items and bundles into the author's Justachae Collection (one server mod that
# holds all of theirs), leaving the other packs alone. Usage: python install_collection.py [<collection folder>]
# Without an argument: the live install, refused while the SPT server or the game is running.
import json, shutil, subprocess, sys
from pathlib import Path

W = Path(__file__).resolve().parent
sys.path.insert(0, str(W.parent))
from mods import MODS, TOP_RAILS, server_files, manifest

ROOT = Path(r'D:/games/SPT-4.1.6')
TOOLS = W.parent.parent / 'justachae-collection'
LIVE = ROOT / 'SPT_Runtime/user/mods/Justachae-Collection'
target = Path(sys.argv[1]) if len(sys.argv) > 1 else LIVE
PACKS = {'all': 'cliponsight', 'pvs22': 'cliponsight-pvs22'}


def closed():
    # by threads, not by name: a crashed server can stay in the list as an empty shell (no threads) until a restart
    query = "Get-CimInstance Win32_Process | ForEach-Object { $_.Name + '|' + $_.ThreadCount }"
    lines = subprocess.run(['powershell', '-NoProfile', '-Command', query], capture_output=True, text=True, errors='replace').stdout.split('\n')
    running = [l.strip().rsplit('|', 1) for l in lines if '|' in l]
    if len(running) < 20: raise SystemExit('the process list came back empty; not installing')
    for name, threads in running:
        if name in ('SPT.Server.exe', 'EscapeFromTarkov.exe') and threads != '0': raise SystemExit(f'{name} is running; NOT INSTALLED')


assert (target / 'UstAchae.Collection.dll').is_file(), target
made = {}
for key, pack in PACKS.items():
    dll = f"{MODS[key]['assembly']}.dll"
    out = TOOLS / '_out' / dll
    subprocess.run([str(TOOLS / 'PackRedirect/bin/out/PackRedirect.exe'), str(server_files(key)[dll]), str(out), str(ROOT / 'SPT_Runtime'),
                    pack, 'db', f"--quiet={TOOLS / 'ServerSource/bin/Release/UstAchae.Collection.dll'}"], check=True)
    made[target / dll] = out
    for src, name in MODS[key]['items'].items(): made[target / 'packs' / pack / 'db/items' / name] = src
    made[target / 'packs' / pack / 'db/top_rails.json'] = TOP_RAILS
    for bundle, (src, _) in MODS[key]['bundles'].items(): made[target / 'bundles' / bundle] = src
if target == LIVE: closed()
for dst, src in made.items():
    if dst.is_file() and dst.read_bytes() == src.read_bytes(): continue
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    assert dst.read_bytes() == src.read_bytes()
    print('installed', dst.relative_to(target))
own = [e for key in PACKS for e in manifest(key)['manifest']]
path = target / 'bundles.json'
entries = json.loads(path.read_text(encoding='utf-8-sig'))['manifest']
rest = [e for e in entries if e['key'] not in {o['key'] for o in own}]
path.write_text(json.dumps({'manifest': own + rest}, indent=2), encoding='utf-8')
print('INSTALLED', target, len(own + rest), 'bundles')
