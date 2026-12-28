#!/usr/bin/env python3
"""Grows the starter map from 6 to 40 regions (Simulation tab: map growth).

Run from the repo root: python3 tools/grow_map.py
It rewrites data/regions.json, data/creatures.json and the region/creature names in data/strings.en.json.
The six original regions and their creatures are kept; everything it adds is listed below, so the output is
reproducible. Names live only in strings.en.json."""
import json

R = json.load(open('data/regions.json'))
C = json.load(open('data/creatures.json'))
S = json.load(open('data/strings.en.json'))

# ---------------------------------------------------------------- new creatures (lightning, so Static Palm can be earned)
NEW_CREATURES = [
    dict(id='storm_hawk', family='beast', tier='lesser', behavior='skirmisher', power='will', tags=['beast', 'lightning', 'wind'], name='Storm Hawk'),
    dict(id='spark_elemental', family='elemental', tier='common', behavior='caster', power='magic', tags=['lightning'], name='Spark Elemental'),
    dict(id='thunderhorn_stag', family='beast', tier='elite', behavior='bruiser', power='will', tags=['beast', 'lightning'], name='Thunderhorn Stag'),
]

# biome: tier, sunlit, aether, creature pool
B = {
    'meadow': (1, True, {'life': 1.5, 'light': 1.5, 'dark': 0.5}, ['dire_boar', 'goblin_raider', 'forest_wolf', 'wisp_swarm']),
    'forest': (2, False, {'life': 1.5, 'wind': 1.5, 'null': 0.5}, ['forest_wolf', 'dire_boar', 'wisp_swarm', 'fae_trickster']),
    'marsh': (2, False, {'water': 1.5, 'life': 1.5, 'wind': 0.5}, ['slime', 'tide_elemental', 'dire_boar', 'goblin_raider']),
    'storm': (3, False, {'wind': 1.5, 'light': 1.5, 'earth': 0.5}, ['storm_hawk', 'spark_elemental', 'thunderhorn_stag', 'stone_sentinel']),
    'crypt': (3, False, {'dark': 1.5, 'null': 1.5, 'life': 0.5}, ['skeleton', 'ghoul', 'poltergeist', 'wight', 'banshee']),
    'ash': (3, False, {'fire': 1.5, 'earth': 1.5, 'water': 0.5}, ['ember_sprite', 'stone_sentinel', 'goblin_raider']),
    'frost': (3, False, {'null': 1.5, 'water': 1.5, 'fire': 0.5}, ['tide_elemental', 'forest_wolf', 'banshee']),
    'deep': (3, False, {'earth': 1.5, 'dark': 1.5, 'light': 0.5}, ['cave_bear', 'slime', 'goblin_raider', 'stone_sentinel', 'hobgoblin_captain']),
}
# id, name, biome, tier override, town, shrine, sanctuary, sunlit override, extra creatures
NEW = [
    ('goldmeadow', 'Goldmeadow', 'meadow', 1, False, True, False, None, []),
    ('larkspur_vale', 'Larkspur Vale', 'meadow', 1, True, False, True, None, []),
    ('millbrook', 'Millbrook', 'meadow', 1, True, False, True, None, []),
    ('hayfen', 'Hayfen', 'meadow', 1, False, False, False, None, []),
    ('cloverdown', 'Cloverdown', 'meadow', 1, False, False, False, None, []),
    ('bramblewick', 'Bramblewick', 'meadow', 1, False, False, False, None, []),
    ('dewfall_glen', 'Dewfall Glen', 'meadow', 1, False, False, False, None, []),
    ('whisperwood', 'Whisperwood', 'forest', 2, False, True, False, None, []),
    ('mossglen', 'Mossglen', 'forest', 2, False, False, False, None, []),
    ('thornwick', 'Thornwick', 'forest', 2, True, False, True, None, []),
    ('elderbough', 'Elderbough', 'forest', 2, False, True, False, None, []),
    ('fernhollow', 'Fernhollow', 'forest', 2, False, False, False, None, []),
    ('mirewater', 'Mirewater', 'marsh', 2, False, True, False, None, []),
    ('reedhollow', 'Reedhollow', 'marsh', 2, False, False, False, None, []),
    ('gloamfen', 'Gloamfen', 'marsh', 2, False, False, False, None, ['ghoul']),
    ('bogmoor', 'Bogmoor', 'marsh', 2, False, False, False, None, []),
    ('saltmarsh', 'Saltmarsh', 'marsh', 2, True, False, False, True, []),
    ('galecrest', 'Galecrest', 'storm', 3, True, False, False, None, []),
    ('stormspire', 'Stormspire', 'storm', 3, False, True, False, None, []),
    ('thunderpeak', 'Thunderpeak', 'storm', 3, False, False, False, None, []),
    ('voltaic_steppe', 'Voltaic Steppe', 'storm', 3, False, False, False, True, []),
    ('gravemoor', 'Gravemoor', 'crypt', 3, False, True, False, None, []),
    ('boneyard_rise', 'Boneyard Rise', 'crypt', 3, False, False, False, None, []),
    ('ossuary_deep', 'Ossuary Deep', 'crypt', 4, False, False, False, None, ['death_knight']),
    ('cinderwaste', 'Cinderwaste', 'ash', 3, False, True, False, None, []),
    ('slagfield', 'Slagfield', 'ash', 3, False, False, False, None, []),
    ('magma_rift', 'Magma Rift', 'ash', 4, False, False, False, None, ['magma_titan']),
    ('rimehold', 'Rimehold', 'frost', 3, True, True, False, None, []),
    ('glacier_gate', 'Glacier Gate', 'frost', 3, False, False, False, None, []),
    ('whiteout_expanse', 'Whiteout Expanse', 'frost', 4, False, False, False, None, ['winter_fae_knight']),
    ('gloamcaverns', 'Gloamcaverns', 'deep', 3, False, True, False, None, ['shadow_panther']),
    ('crystal_warren', 'Crystal Warren', 'deep', 3, True, False, False, None, []),
    ('abyssal_hollow', 'Abyssal Hollow', 'deep', 4, False, False, False, None, ['shadow_panther']),
    ('blackroot_depths', 'Blackroot Depths', 'deep', 4, False, False, False, None, ['shadow_panther']),
]
EDGES = [
    ('sunfields', 'goldmeadow'), ('sunfields', 'millbrook'), ('goldmeadow', 'larkspur_vale'), ('goldmeadow', 'millbrook'),
    ('millbrook', 'hayfen'), ('hayfen', 'cloverdown'), ('cloverdown', 'bramblewick'), ('larkspur_vale', 'dewfall_glen'), ('bramblewick', 'dewfall_glen'),
    ('verdant_deep', 'whisperwood'), ('whisperwood', 'mossglen'), ('mossglen', 'thornwick'), ('thornwick', 'elderbough'), ('elderbough', 'fernhollow'),
    ('fernhollow', 'whisperwood'), ('dewfall_glen', 'mossglen'),
    ('hayfen', 'mirewater'), ('mirewater', 'reedhollow'), ('reedhollow', 'gloamfen'), ('gloamfen', 'bogmoor'), ('bogmoor', 'saltmarsh'), ('saltmarsh', 'fernhollow'),
    ('hollow_barrows', 'gravemoor'), ('gravemoor', 'boneyard_rise'), ('boneyard_rise', 'ossuary_deep'), ('gloamfen', 'gravemoor'),
    ('elderbough', 'galecrest'), ('galecrest', 'stormspire'), ('stormspire', 'thunderpeak'), ('thunderpeak', 'voltaic_steppe'), ('voltaic_steppe', 'slagfield'),
    ('ashlands', 'cinderwaste'), ('cinderwaste', 'slagfield'), ('slagfield', 'magma_rift'), ('ashlands', 'magma_rift'),
    ('frostreach', 'rimehold'), ('rimehold', 'glacier_gate'), ('glacier_gate', 'whiteout_expanse'), ('rimehold', 'bramblewick'),
    ('underdeep', 'gloamcaverns'), ('gloamcaverns', 'crystal_warren'), ('crystal_warren', 'abyssal_hollow'), ('abyssal_hollow', 'blackroot_depths'),
    ('underdeep', 'blackroot_depths'), ('crystal_warren', 'cinderwaste'), ('ossuary_deep', 'blackroot_depths'),
]

# ASSUMED reading of the World tab's "Vast caverns": every discovery site in these five regions is a cave. The spec gives no counts.
CAVES = {'underdeep': 18, 'gloamcaverns': 18, 'crystal_warren': 18, 'abyssal_hollow': 18, 'blackroot_depths': 18}

regions = [r for r in R['regions'] if r['id'] in {'sunfields', 'verdant_deep', 'ashlands', 'frostreach', 'hollow_barrows', 'underdeep'}]
regions = [dict(r) for r in regions]
nbr = {r['id']: list(r['neighbors']) for r in regions}
number = len(regions)
creatures = {c['id']: c for c in C['creatures'] if c['id'] not in {n['id'] for n in NEW_CREATURES}}
for n in NEW_CREATURES:
    c = {k: v for k, v in n.items() if k != 'name'}
    c.update(number=len(creatures) + 1, regions=[], terror=False, humanoid=False)
    creatures[c['id']] = c
    S['strings'][f"creature.{c['id']}.name"] = n['name']

for rid, name, biome, tier, town, shrine, sanct, sun, extra in NEW:
    number += 1
    _, sunlit, aether, pool = B[biome]
    regions.append(dict(id=rid, number=number, dangerTier=tier, aether=dict(aether), neighbors=[],
                        sunlit=sunlit if sun is None else sun, hasShrine=shrine, hasTown=town, sanctuary=sanct))
    nbr[rid] = []
    S['strings'][f'region.{rid}.name'] = name
    for cid in pool + extra:
        if rid not in creatures[cid]['regions']: creatures[cid]['regions'].append(rid)
for a, b in EDGES:
    for x, y in ((a, b), (b, a)):
        if y not in nbr[x]: nbr[x].append(y)
for r in regions: r['neighbors'] = nbr[r['id']]
for r in regions:
    if r['id'] in CAVES: r['caves'] = CAVES[r['id']]
R['regions'] = regions
C['creatures'] = sorted(creatures.values(), key=lambda c: c['number'])
S['strings'] = dict(sorted(S['strings'].items()))
for p, d in (('data/regions.json', R), ('data/creatures.json', C), ('data/strings.en.json', S)):
    json.dump(d, open(p, 'w'), indent=2, ensure_ascii=False); open(p, 'a').write('\n')
print(len(regions), 'regions,', len(creatures), 'creatures')
