# Writes package/db/items/riser_*.json: the six Picatinny risers (short, medium, long; black, FDE). What may go on top
# of each (the clip-ons, and risers no longer than itself) is filled in by the server mod from "riserLength", once it
# knows which items are in the game.
import copy, json
from pathlib import Path

W = Path(__file__).resolve().parent
DB = Path(r'D:/games/SPT-4.1.6/SPT_Runtime/SPT_Data/database/templates/items.json')
BASE = '55d48a634bdc2d8b2f8b456a'     # a native rail mount with one mod_scope slot
MOUNTS = '5b5f755f86f77447ec5d770e'   # handbook: mounts
PEACEKEEPER, USD = '5935c25fb3acc3127c3d8cd9', '5696686a4bdc2da3298b456a'
ID = '67a0c0de52495345000000'
# name: length in rail slots order, length mm, weight kg (the model's volume in aluminium), width in the grid, roubles, dollars
SIZES = {'short': (1, 79, 0.056, 1, 2000, 15), 'medium': (2, 111, 0.074, 1, 2500, 18), 'long': (3, 143, 0.091, 2, 3000, 22)}
CH = {'short': '短', 'medium': '中', 'long': '长'}

base = json.loads(DB.read_text(encoding='utf-8-sig'))[BASE]
out = W / 'package/db/items'
for c, (suffix, en_colour, ch_colour) in enumerate((('', '', ''), ('_fde', ' FDE', '沙色'))):
    for size, (rank, mm, kg, width, roubles, usd) in SIZES.items():
        n = c * 3 + rank
        key, own = f'riser_{size}{suffix}', f'{ID}{n:02x}'
        t = copy.deepcopy(base)
        t['_id'] = own; t['_name'] = f'ustachae_{key}'; t['_proto'] = BASE
        slot = copy.deepcopy(base['_props']['Slots'][0])
        slot['_id'] = f'{ID}{0x20 + n:02x}'; slot['_parent'] = own; slot['_name'] = 'mod_scope'
        slot['_props'] = {'filters': [{'Filter': [], 'Shift': 0}]}
        short = f'{size.capitalize()} riser{en_colour}'
        t['_props'].update({'Name': short, 'ShortName': short, 'Description': short, 'Prefab': {'path': f'ustachae_risers/{key}.bundle', 'rcid': ''},
                            'Weight': kg, 'Width': width, 'Height': 1, 'Ergonomics': -1, 'RaidModdable': True, 'Slots': [slot]})
        locales = {
            'en': {'name': f'Picatinny riser for clip-on sights ({size}, {mm} mm){en_colour}', 'shortName': short,
                   'description': f'A {mm} mm aluminium rail section that lifts a clip-on sight by 13 mm (0.51 in), to the height of a holographic sight or a red dot. '
                                  'Takes clip-on sights, and further risers of the same length or shorter.'},
            'ch': {'name': f'夹式瞄具导轨增高座（{CH[size]}，{mm} 毫米{"，" + ch_colour if ch_colour else ""}）', 'shortName': f'增高座{CH[size]}{" " + ch_colour if ch_colour else ""}',
                   'description': f'长 {mm} 毫米的铝制导轨座，把夹式瞄具垫高 13 毫米，与全息或红点瞄具对齐。上面可以装夹式瞄具，也可以再叠加同样长度或更短的增高座。'}}
        catalog = {'item': t, 'riserLength': rank, 'locales': locales, 'handbookParentId': MOUNTS, 'price': roubles,
                   'listing': {'traderId': PEACEKEEPER, 'currency': USD, 'price': usd, 'loyalty': 1, 'assortId': f'{ID}{0x10 + n:02x}'}}
        (out / f'{key}.json').write_text(json.dumps(catalog, ensure_ascii=False, indent=1), encoding='utf-8')
        print('wrote', key, own)
