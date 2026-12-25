#!/usr/bin/env python3
"""Playstyle audit (Numbers tab, 'Matching a branch'): which of the six main playstyles can reach
which Stage 2 branch of each race tree, under the top-three rule. Reads data/, changes nothing.
Usage: python3 tools/playstyle_audit.py > reports/playstyle-audit.md

The playstyle -> action mapping below is an ASSUMPTION (the spec names the six playstyles but not
the actions behind them). Tags come from assumed.bots.actionTags, so the audit follows the data."""
import json, glob, sys

cfg = json.load(open('data/config.json'))
bots = cfg['assumed']['bots']
at, ca, da = bots['actionTags'], bots['counterActions'], bots['distinctActions']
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
    'peaceful':    {'actions': ['spare', 'heal', 'meditate', 'tame', 'tend', 'persuade', 'perform', 'brew'], 'extra': set()},
}
def tags(ps):
    t = set(PLAYSTYLES[ps]['extra'])
    acts = PLAYSTYLES[ps]['actions']
    for a in acts: t |= set(at.get(a, []))
    if ps == 'magic': t.discard('melee')
    return t

# race-specific tags a fight earns (Encounters.cs): slimes add 'absorb'; mycelium adds 'decay' against the undead.
RACE_COMBAT_EXTRA = {'slime': {'absorb'}, 'mycelium': {'decay'}}

# Deeds any playstyle can do count for every playstyle (Numbers tab, 'Matching a branch'): gathering is open to all.
ANY_PLAYSTYLE_DEEDS = {'materials', 'rare_materials'}

def clause_ok(c, t, acts):
    if c.get('distinct') in ANY_PLAYSTYLE_DEEDS or c.get('counter') in ANY_PLAYSTYLE_DEEDS: return True
    if 'anyOf' in c: return any(clause_ok(x, t, acts) for x in c['anyOf'])
    if 'topAffinityAny' in c: return bool(t & set(c['topAffinityAny']))
    if 'counter' in c: return ca.get(c['counter']) in acts
    if 'distinct' in c: return da.get(c['distinct']) in acts
    if 'pacifismGte' in c: return 'spare' in acts
    return True

def reach(race, form, ps):
    """yes / no / locked (rule null = needs systems Phase 1 lacks)."""
    rule = form.get('rule')
    if rule is None: return 'locked'
    t = tags(ps)
    if ps in ('combat', 'magic'): t |= RACE_COMBAT_EXTRA.get(race['id'], set())
    return 'yes' if all(clause_ok(c, t, PLAYSTYLES[ps]['actions']) for c in rule) else 'no'

def describe(c):
    if 'anyOf' in c: return ' or '.join(describe(x) for x in c['anyOf'])
    if 'topAffinityAny' in c: return 'top-3: ' + ' or '.join(c['topAffinityAny'])
    if 'counter' in c: return f"{c['counter']} ≥ {c.get('gte', 0)}"
    if 'distinct' in c: return f"distinct {c['distinct']} ≥ {c.get('distinctGte', 0)}"
    return json.dumps(c)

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
        cond = 'locked (needs systems Phase 1 lacks)' if f.get('rule') is None else '; '.join(describe(c) for c in f['rule'])
        cells = []
        for p in PLAYSTYLES:
            v = reach(r, f, p)
            cells.append({'yes': 'yes', 'no': '–', 'locked': 'not testable yet'}[v])
            if v == 'yes': cov[p].append(f['id'])
        print(f"| {f['id']} | {cond} | " + ' | '.join(cells) + ' |')
    miss = [p for p in PLAYSTYLES if not cov[p]]
    gaps[r['id']] = miss
    print(f"\n**Cannot reach any Stage 2 branch:** {', '.join(miss) if miss else 'none'}.\n")
print('## Summary of gaps\n')
print('| Race | Playstyles with no Stage 2 branch |\n|---|---|')
for k, v in gaps.items(): print(f"| {k} | {', '.join(v) if v else 'none'} |")
print('\nNotes. (1) Peaceful covers healing, sparing, taming, tending, meditating, persuading, performing and brewing (Numbers tab). (2) Absorbing plants, ores or objects is a deed any playstyle can do, so Greater Slime counts for all six. (3) Crystal Slime also opens at 100 ore or gems, which the simulator does not have; only its magic-aspect half is in the data. (4) Every kill adds the `combat` tag, so a magic bot also qualifies for combat-keyed branches.\n\nThis audit changes no tree. Any fix is a design decision and is left to the designer.')
