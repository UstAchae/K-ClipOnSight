# Points each built riser's material at the game's own shader and cubemap, as finalize_clipons.py does for the clip-ons'
# bodies, and writes package/bundles/ustachae_risers. Usage: python finalize_risers.py
from finalize_clipons import W, BODY, UnityPy, env, finalize_material, refs

for path in sorted((W / 'built/ustachae_risers').glob('*.bundle')):
    key = f'ustachae_risers/{path.name}'
    built = env.load_file(path.read_bytes(), name=key)
    done = 0
    for o in refs.objects(built):
        if o.type.name == 'Material':
            finalize_material(o, o.read_typetree(), 'body', BODY); done += 1
    assert done == 1, (key, done)
    out = W / 'package/bundles' / key
    out.parent.mkdir(parents=True, exist_ok=True)
    for name, f in list(built.files.items()):
        if str(name).endswith('.resS'): built.files[name] = refs.Stored(f.bytes, getattr(f, 'flags', 0))
    out.write_bytes(built.save(packer='lz4'))
    check = UnityPy.Environment().load_file(out.read_bytes(), name=key)
    names = set()
    for o in refs.objects(check):
        if o.type.name == 'GameObject': names.add(o.read_typetree()['m_Name'])
        if o.type.name == 'Material':
            t = o.read_typetree()
            assert t['m_Shader']['m_FileID'] and o.assets_file.externals[t['m_Shader']['m_FileID'] - 1].path == refs.SHADERS
    assert {'an_pvs22_LOD0', 'clipon_riser', 'mod_scope'} <= names, names
    print('RISER_FINALIZE_PASS', key, out.stat().st_size)
