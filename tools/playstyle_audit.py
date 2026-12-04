#!/usr/bin/env python3
"""Playstyle audit (Numbers tab, 'Matching a branch'): which of the six main playstyles can reach
which Stage 2 branch of each race tree, under the top-three rule. Reads data/, changes nothing.
Usage: python3 tools/playstyle_audit.py > reports/playstyle-audit.md

The playstyle -> action mapping below is an ASSUMPTION (the spec names the six playstyles but not
the actions behind them). Tags come from assumed.bots.actionTags, so the audit follows the data."""
import json, glob, sys

cfg = json.load(open('data/config.json'))
bots = cfg['assumed']['bots']
at, ca = bots['actionTags'], bots['counterActions']
races = json.load(open('data/races.json'))['races']

magic_skill_tags = set()
for f in glob.glob('data/skills.magic.json'):
    for s in json.load(open(f)).get('skills', []):
        magic_skill_tags |= set(s.get('tags', []))

PLAYSTYLES = {   # ASSUMED
    'combat':      {'actions': ['hunt'], 'extra': {'ranged'}},
    'magic':       {'actions': ['hunt'], 'extra': {'magic'} | magic_skill_tags},   # hunting with magic skills
    'crafting':    {'actions': ['craft', 'gather', 'brew', 'tend', 'trade'], 'extra': set()},
    'social':      {'actions': ['persuade', 'trade', 'perform'], 'extra': set()},
    'exploration': {'actions': ['explore', 'travel', 'scout'], 'extra': set()},
    'peaceful':    {'actions': ['spare', 'heal', 'meditate', 'tame', 'tend'], 'extra': set()},
}
# Actions the Simulation tab lists for Peaceful ('heal, persuade, spare, build') that may or may not count: a cell that is
# reachable only through them is marked yes*.
BROAD = {'peaceful': ['persuade', 'brew']}
def tags(ps, broad=False):
    t = set(PLAYSTYLES[ps]['extra'])
    acts = PLAYSTYLES[ps]['actions'] + (BROAD.get(ps, []) if broad else [])
    for a in acts: t |= set(at.get(a, []))
    if ps == 'magic': t.discard('melee')
    return t

# race-specific tags a fight earns (Encounters.cs): slimes add 'absorb'; mycelium adds 'decay' against the undead.
RACE_COMBAT_EXTRA = {'slime': {'absorb'}, 'mycelium': {'decay'}}

def reach(race, form, ps, broad=False):
    """yes / no / locked (rule null = needs systems Phase 1 lacks)."""
    rule = form.get('rule')
    if rule is None: return 'locked'
    t = tags(ps, broad)
    if ps in ('combat', 'magic'): t |= RACE_COMBAT_EXTRA.get(race['id'], set())
    for c in rule:
        if 'topAffinityAny' in c:
            if not (t & set(c['topAffinityAny'])): return 'no'
        elif 'counter' in c:
            if ca.get(c['counter']) not in PLAYSTYLES[ps]['actions']: return 'no'
        elif 'pacifismGte' in c:
            if 'spare' not in PLAYSTYLES[ps]['actions']: return 'no'
    return 'yes'

print('# Playstyle audit: Stage 2 branches under the top-three rule\n')
print('Numbers tab: every race tree must let each main playstyle reach at least one Stage 2 branch. This audit reads the data and changes nothing. The playstyle-to-action mapping is assumed (see `tools/playstyle_audit.py`); a tag counts as reachable when some action of that playstyle earns it, so "yes" means possible, not likely.\n')
print('Playstyle tags used: ' + '; '.join(f"**{p}**: {', '.join(sorted(tags(p)))}" for p in PLAYSTYLES) + '.\n')
gaps = {}
for r in races:
    forms = [f for f in r['forms'] if f['stage'] == 2]
    print(f"## {r['id']}\n")
    print('| Stage 2 branch | Condition | ' + ' | '.join(PLAYSTYLES) + ' |')
    print('|---|---|' + '---|' * len(PLAYSTYLES))
    cov = {p: [] for p in PLAYSTYLES}
    for f in forms:
        cond = 'locked (needs systems Phase 1 lacks)' if f.get('rule') is None else '; '.join(
            ('top-3: ' + ' or '.join(c['topAffinityAny'])) if 'topAffinityAny' in c else
            (f"{c['counter']} ≥ {c.get('gte', 0)}") if 'counter' in c else json.dumps(c) for c in f['rule'])
        cells = []
        for p in PLAYSTYLES:
            v = reach(r, f, p)
            if v == 'no' and reach(r, f, p, True) == 'yes': cells.append('yes*'); cov[p].append(f['id'] + '*'); continue
            cells.append({'yes': 'yes', 'no': '–', 'locked': 'not testable yet'}[v])
            if v == 'yes': cov[p].append(f['id'])
        print(f"| {f['id']} | {cond} | " + ' | '.join(cells) + ' |')
    miss = [p for p in PLAYSTYLES if not [x for x in cov[p] if not x.endswith('*')]]
    gaps[r['id']] = miss
    print(f"\n**Cannot reach any Stage 2 branch:** {', '.join(miss) if miss else 'none'}.\n")
print('## Summary of gaps\n')
print('| Race | Playstyles with no Stage 2 branch |\n|---|---|')
for k, v in gaps.items(): print(f"| {k} | {', '.join(v) if v else 'none'} |")
print('\n`yes*` = reachable only if Peaceful play includes persuading or brewing (the Simulation tab lists persuade for Peaceful; whether brewing fits "never kill" is a call for the designer). A playstyle whose only branches are starred is listed as a gap in the strict reading.\n')
print('Notes. (1) Every kill adds the `combat` tag, so a magic bot qualifies for a combat-keyed branch (Human hero, Slime greater_slime, Mycelium rotweaver) without any branch asking for magic: no Stage 2 branch in any race is keyed on magic or an aspect, so magic has no branch of its own. (2) Human has no branch for exploration, Slime has none for social, exploration or peaceful play, Mycelium none for social. (3) Crystal Slime has no rule yet, so it is not testable.\n\nAny fix (a new branch, a changed condition) is a design decision and is left to the designer. No tree was changed.')
