#!/usr/bin/env python3
"""Batches of the shared world (Phase 2). Same evidence rules as tools/batch.py: 20 seeds, medians with 90% ranges, paired differences.

  run:     python3 tools/world_batch.py run --dll <Soulbound.Sim.dll> --data data --out <dir> [--off vow] [--set price-rule=banded] [--jobs 4]
  report:  python3 tools/world_batch.py report --dir <dir> --label "run 11" --out reports/world-run11
  compare: python3 tools/world_batch.py compare --old <dir> --new <dir> --old-label "vow off" --new-label "vow on" --out reports/world-vow

Each seed's full report is several MB, so a run keeps only metrics.json per seed. Run it from inside the repo folder."""
import argparse, json, os, shutil, statistics as st, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from batch import MIN_LIVES, has_died, parse_seeds, spread

GRIEFER_TARGET = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'data', 'config.json'), encoding='utf-8'))['spec']['pvp']['maxGrieferDeathShare']
PEOPLE = ['fighter', 'explorer', 'crafter', 'peaceful', 'casual', 'griefer']
KINDS = {'a Humanoid': ('human', 'elf', 'dwarf', 'beastfolk'), 'a Spirit': ('wisp', 'dryad', 'elemental', 'fae', 'mycelium'), 'a Monster': ('slime', 'goblin', 'lamia', 'ogre'), 'an Undead': ('skeleton', 'ghoul', 'revenant', 'banshee')}

def metrics(rep):
    """name -> [value, unit, sample size]. None means not defined in this seed."""
    w = rep['world']; L = rep['lives']; W = w['lives']; A = w['attacks']; m = {}
    def put(name, value, unit, n): m[name] = [value, unit, n]
    def ratio(a, b): return a / b if b else None
    died = [l for l in L if has_died(l)]
    byp = [l for l in died if l['End'].startswith('died to player:')]
    byg = [l for l in byp if l['End'] == 'died to player:griefer']
    for who, ls in (('all', L), ('Peaceful', [l for l in L if l['Personality'] == 'peaceful'])): put(f'{who}: lives ended by a hazard', ratio(sum(l['End'] == 'died to hazard' for l in ls), len(ls)), 'share', len(ls))
    ghours = sum(x['PlayHours'] for x in W if x['Personality'] == 'griefer')
    put('deaths: by a Griefer', ratio(len(byg), len(died)), 'share', len(died))
    put('deaths: by any player', ratio(len(byp), len(died)), 'share', len(died))
    hazards = sum(l['End'] == 'died to hazard' for l in died)
    put('deaths: in a fight with a creature', ratio(len(died) - len(byp) - hazards, len(died)), 'share', len(died))
    hours = sum(l['PlayHours'] for l in L)
    for name, n in (('a Griefer', len(byg)), ('another player', len(byp) - len(byg)), ('a creature', len(died) - len(byp) - hazards), ('a hazard', hazards)): put(f'killed by {name}, per 100 h of play', ratio(100 * n, hours), 'rate', n)
    put('lives ended by a Griefer', ratio(len(byg), len(L)), 'share', len(L)); put('lives that end in a death', ratio(len(died), len(L)), 'share', len(L))
    victims = [l for l in died if l['Personality'] != 'griefer']; put('deaths by a Griefer, among those who are not Griefers', ratio(sum(l['End'] == 'died to player:griefer' for l in victims), len(victims)), 'share', len(victims))
    mine = [x['PlayerKills'] for x in W if x['Personality'] == 'griefer']; put('Griefer lives with a bounty (3 kills or more)', ratio(sum(k >= 3 for k in mine), len(mine)), 'share', len(mine))
    put('Griefer kills per Griefer play hour', ratio(len(byg), ghours), 'rate', len(byg))
    put(f'Griefer kills per play hour that would just meet the {GRIEFER_TARGET:.0%} target', ratio(GRIEFER_TARGET / (1 - GRIEFER_TARGET) * (len(died) - len(byg)), ghours), 'rate', len(died))
    G = [a for a in A if a['Attacker'] == 'griefer']; K = [a for a in G if a['Outcome'] == 'killed']
    put('Griefer attacks that kill', ratio(len(K), len(G)), 'share', len(G))
    if G and 'Stalked' in G[0]:   # reports from before run 34 don't hold these
        put('Griefer kills: looked for a victim, not met by chance', ratio(sum(a['Stalked'] for a in K), len(K)), 'share', len(K))
        put('Griefer kills: the victim was hunting creatures', ratio(sum(a['VictimDoing'] == 'hunt' for a in K), len(K)), 'share', len(K))
        for name, some in (('killed', K), ('attacked', G)): put(f"victim's health when {name} by a Griefer", st.median([a['VictimHp'] for a in some]) if some else None, 'share', len(some))
    put('Griefer attacks the victim gets away from', ratio(sum(a['Outcome'].startswith('escaped') for a in G), len(G)), 'share', len(G))
    put('attacks avoided by seeing them coming', ratio(w['spotted'], w['spotted'] + len(A)), 'share', w['spotted'] + len(A))
    put('Griefer kills: median level gap', st.median([a['AttackerLevel'] - a['VictimLevel'] for a in K]) if K else None, 'num', len(K))
    put('Griefer kills that count as much weaker: 2+ stages below', ratio(sum(a['AttackerStage'] - a['VictimStage'] >= 2 for a in K), len(K)), 'share', len(K))
    put('Griefer kills that count as much weaker: 1+ stage below', ratio(sum(a['AttackerStage'] - a['VictimStage'] >= 1 for a in K), len(K)), 'share', len(K))
    put('Griefer kills that count as much weaker: 10+ levels below (the rule)', ratio(sum(a['AttackerLevel'] - a['VictimLevel'] >= 10 for a in K), len(K)), 'share', len(K))
    put('Griefer kills: victim below level 10 (reborn souls)', ratio(sum(a['VictimLevel'] < 10 for a in K), len(K)), 'share', len(K))
    even = [a['Seconds'] for a in A if a['PowerRatio'] > 0.9 and a['Outcome'] in ('killed', 'downed, revived', 'attacker killed', 'attacker downed, revived')]
    put('even player fight to the death: median seconds', st.median(even) if even else None, 'num', len(even))
    put('player bounties paid', w['bountiesPaid'], 'num', len(byp))
    for p in PEOPLE:
        ls = [l for l in L if l['Personality'] == p]; d = [l for l in ls if has_died(l)]; h = sum(l['PlayHours'] for l in ls)
        put(f'{p}: median life h', st.median([l['PlayHours'] for l in ls]) if ls else None, 'num', len(ls))
        put(f'{p}: killed by a player, per 100 h', ratio(100 * sum(l['End'].startswith('died to player:') for l in ls), h), 'rate', len(ls))
        put(f'{p}: killed by a Griefer, per 100 h', ratio(100 * sum(l['End'] == 'died to player:griefer' for l in ls), h), 'rate', len(ls))
        put(f'{p}: reached Stage 2', ratio(sum(l['MaxStage'] >= 2 for l in ls), len(ls)), 'share', len(ls))
        s2 = [l['StageHours'][2] for l in ls if l['MaxStage'] >= 2]
        put(f'{p}: median h to Stage 2', st.median(s2) if s2 else None, 'num', len(s2))
    ph = [l['PlayHours'] for l in L]
    put('life: median h, all lives', st.median(ph), 'num', len(ph))
    put('life: share between 6 and 25 h', ratio(sum(6 <= x <= 25 for x in ph), len(ph)), 'share', len(ph))
    put('where lives end: share in Stages 3 to 5', ratio(sum(3 <= l['MaxStage'] <= 5 for l in L), len(L)), 'share', len(L))
    grew = [l['GrewHours'] for l in L if l.get('GrewHours') is not None]   # reports from before run 39 don't hold this
    if grew:
        put('skills: lives in which one grew into an Advanced skill', ratio(len(grew), len(L)), 'share', len(L)); put('skills: median h until the first one grew', st.median(grew), 'num', len(grew))
        put('skills: learned in a life, on average', ratio(sum(l['CatalogSkills'] for l in L), len(L)), 'num', len(L))
    if any('Mastery7Hours' in l for l in L):   # since run 39
        for at in (7, 10):
            h = [l[f'Mastery{at}Hours'] for l in L if l.get(f'Mastery{at}Hours') is not None]
            put(f'skills: lives with one at mastery {at}', ratio(len(h), len(L)), 'share', len(L)); put(f'skills: median h until the first one at mastery {at}', st.median(h) if h else None, 'num', len(h))
    # The vow, inside the two personalities where only some take it, so like is compared with like.
    rates = {}
    for vow in (True, False):
        ls = [(l, x) for l, x in zip(L, W) if x['Personality'] in ('crafter', 'casual') and x['Vow'] == vow]; h = sum(l['PlayHours'] for l, _ in ls)
        rates[vow] = ratio(100 * sum(l['End'].startswith('died to player:') for l, _ in ls), h)
        put(f"crafters and casuals {'with' if vow else 'without'} the vow: killed by a player, per 100 h", rates[vow], 'rate', len(ls))
    put('the vow, with minus without', rates[True] - rates[False] if None not in rates.values() else None, 'rate', sum(x['Vow'] for x in W))
    vk = [a for a in A if a['VictimVow'] and a['Outcome'] == 'killed']
    put('vow-keepers killed', len(vk), 'num', len(vk))
    for name, pick in (('Griefers', lambda x: x['Personality'] == 'griefer'), ('everyone else', lambda x: x['Personality'] != 'griefer')):
        ws = [x for x in W if pick(x)]; re = [x for x in ws if not x['First']]
        for key, label in (('MercyPull', 'mercy'), ('CrueltyPull', 'cruelty')):   # reports from before run 13 hold one net number instead
            if ws and key in ws[0]: put(f'{label} pull at the end of a life, {name} (0 to 1)', st.median([x[key] for x in ws]), 'rate', len(ws))
        put(f'reborn as a Monster, {name}', ratio(sum(x['RaceId'] in ('slime', 'goblin', 'lamia', 'ogre') for x in re), len(re)), 'share', len(re))
    # How different souls have become after ten lives, and what karma does to the draw.
    ended = {}
    for x in W: ended.setdefault(x['BotId'], []).append(x)
    old = [ls[9] for ls in ended.values() if len(ls) >= 10]
    if W and 'MercyPull' in W[0]:
        for key, label in (('MercyPull', 'mercy'), ('CrueltyPull', 'cruelty')):
            v = sorted(x[key] for x in old)
            for q, name in ((.1, 'the lowest tenth of souls'), (.5, 'the middle soul'), (.9, 'the highest tenth of souls')): put(f'{label} pull after ten lives, {name}', v[min(len(v) - 1, int(q * len(v)))] if v else None, 'rate', len(v))
            for p in PEOPLE: ps = [x[key] for x in old if x['Personality'] == p]; put(f'{label} pull after ten lives, {p}', st.median(ps) if ps else None, 'rate', len(ps))
    again = [x for x in W if not x['First']]
    for name, races in KINDS.items(): put(f'reborn as {name}', ratio(sum(x['RaceId'] in races for x in again), len(again)), 'share', len(again))
    n = len(W); mint = sum(w['minted'].values())
    put('prices at the end, start = 1', w['index'][-1], 'rate', n)
    put('fastest price rise, per in-game week', w['worstWeeklyInflation'], 'share', n)
    for i, g in enumerate(['weapon', 'potion', 'shard', 'material']): put(f'{g}: end price', w['prices'][-1][i], 'num', n)
    for k in ('creature drops', 'quests', 'sold to NPCs', 'player bounties', 'bounties'): put(f'coin made: {k}', ratio(w['minted'].get(k, 0), mint), 'share', n)
    for k in ('repairs', 'market tax', 'bought from NPCs', 'lost at death', 'lessons'): put(f'coin removed, as a share of coin made: {k}', ratio(w['removed'].get(k, 0), mint), 'share', n)
    bots = rep['summary']['Bots']
    for d in (30, 60, 90): put(f'coin held per player, day {d}', w['coinHeld'][min(d, len(w['coinHeld'])) - 1] / bots, 'num', n)
    C = w['coinByStage']
    for s in range(1, 7):
        h = sum(c['hours'][s] for c in C.values()); put(f'coin per hour, Stage {s}', sum(c['coin'][s] for c in C.values()) / h if h >= 50 else None, 'num', sum(1 for l in L if l['MaxStage'] >= s))
    if 'byStage' in w:   # where each stage's coin comes from, and the same income if every playstyle were as common there as in the design's mix
        B = w['byStage']; share = {'fighter': 25, 'explorer': 15, 'crafter': 15, 'peaceful': 10, 'casual': 15, 'griefer': 5}
        for s in range(1, 6):
            h = {p: sum(v[s] for v in x['minutes'].values()) / 60 for p, x in B.items()}; all_h = sum(h.values()); n = sum(1 for l in L if l['MaxStage'] >= s)
            if all_h < 50: continue
            here = [p for p in h if h[p] >= 10]; put(f"coin per hour, Stage {s}, playstyles as in the design's mix", sum(share[p] * sum(v[s] for v in B[p]['coin'].values()) / h[p] for p in here) / sum(share[p] for p in here), 'num', n)
            put(f'share of the hours that fighters play, Stage {s}', h['fighter'] / all_h, 'share', n); put(f'share of the hours spent hunting, Stage {s}', sum(x['minutes'].get('hunt', [0] * 8)[s] for x in B.values()) / 60 / all_h, 'share', n)
            if h['fighter'] >= 10: put(f'coin per hour, fighters in Stage {s}', sum(v[s] for v in B['fighter']['coin'].values()) / h['fighter'], 'num', n)
            for what in ('elite creatures', 'common creatures', 'lesser creatures', 'materials and crystals', 'gear found', 'quests', 'bounties'): put(f'coin per hour from {what}, Stage {s}', sum(x['coin'].get(what, [0] * 8)[s] for x in B.values()) / all_h, 'num', n)
    for p in PEOPLE:
        if p in C: put(f'coin per hour, {p}', ratio(sum(C[p]['coin']), sum(C[p]['hours'])), 'num', sum(1 for x in W if x['Personality'] == p))
    if C.get('fighter') and C.get('peaceful'): put('coin per hour, fighters over peaceful players', ratio(ratio(sum(C['fighter']['coin']), sum(C['fighter']['hours'])), ratio(sum(C['peaceful']['coin']), sum(C['peaceful']['hours']))), 'rate', sum(x['Personality'] == 'peaceful' for x in W))
    for race in ('clay_golem', 'living_armor', 'goblin'):
        ls = [l for l in L if l['RaceId'] == race]; put(f'{race}: reached Stage 2', ratio(sum(l['MaxStage'] >= 2 for l in ls), len(ls)), 'share', len(ls))
    spirits = KINDS['a Spirit']
    for name, races in [(f'{r}', (r,)) for r in spirits] + [('all five spirit races', spirits), ('the four Humanoid races', KINDS['a Humanoid']), ('the four Beast races', ('wolf', 'hawk', 'serpent', 'bear')), ('the four Dragonkin races', ('wyrmling', 'drake', 'wyvern', 'dragonblood'))]:
        ls = [l for l in L if l['RaceId'] in races]; h = sum(l['PlayHours'] for l in ls); n = len(ls); foes = sum(has_died(l) and l['End'] != 'died to hazard' and not l['End'].startswith('died to player:') for l in ls)
        put(f'{name}, as a race: median life h', st.median([l['PlayHours'] for l in ls]) if ls else None, 'num', n); put(f'{name}, as a race: reached Stage 2', ratio(sum(l['MaxStage'] >= 2 for l in ls), n), 'share', n); put(f'{name}, as a race: reached Stage 3', ratio(sum(l['MaxStage'] >= 3 for l in ls), n), 'share', n)
        put(f'{name}, as a race: killed by a creature, per 100 h', ratio(100 * foes, h), 'rate', n); put(f'{name}, as a race: killed by a player, per 100 h', ratio(100 * sum(l['End'].startswith('died to player:') for l in ls), h), 'rate', n)
        for how, by in (('by a creature', lambda e: e.startswith('died to') and e != 'died to hazard' and not e.startswith('died to player:')), ('by a hazard', lambda e: e == 'died to hazard'), ('by a player', lambda e: e.startswith('died to player:')), ('by anything', lambda e: e.startswith('died to'))):
            put(f'{name}, as a race: lives ended {how}', ratio(sum(by(l['End']) for l in ls), n), 'share', n)
        if 'Dispersed' in W[0]:   # reports from before the Anchor leave these rows out
            gone = [x['Dispersed'] for x in W if x['RaceId'] in races]; put(f'{name}, as a race: lost all Resonance, per 100 h', ratio(100 * sum(gone), h), 'rate', n); put(f'{name}, as a race: came back at the Anchor, of those times', ratio(sum(gone) - sum(has_died(l) for l, x in zip(L, W) if x['RaceId'] in races and x['Dispersed']), sum(gone)), 'share', sum(gone))
        put(f'{name}, as a race: levels gained per hour', ratio(sum(l['LifeLevel'] - 1 for l in ls), h), 'rate', n)
    if w.get('hazards'):   # reports from before hazards had kinds leave this row out
        struck = sum(v for k, v in w['hazards'].items() if k != 'resisted'); put('hazards that a skill made milder', ratio(w['hazards'].get('resisted', 0), struck), 'share', int(struck))
    if w.get('beasts'):   # reports from before companions leave these rows out
        Z = w['beasts']; get = lambda p, k: Z.get(p, {}).get(k, 0)
        for who, some in [('all', PEOPLE)] + [(p, [p]) for p in PEOPLE]:
            n = sum(l['Personality'] in some for l in L); hours = sum(l['PlayHours'] for l in L if l['Personality'] in some)
            put(f'{who}: lives with a companion', ratio(sum(get(p, 'lives with a companion') for p in some), n), 'share', n); put(f'{who}: share of the hours beside a companion', ratio(sum(get(p, 'minutes beside') for p in some) / 60, hours), 'share', n)
        tamed = sum(get(p, 'tamed') for p in PEOPLE); put('companions that fell, for each one tamed', ratio(sum(get(p, 'fell') for p in PEOPLE), tamed), 'rate', int(tamed))
    if w.get('gear'):   # reports without gear leave these rows out
        gear = w['gear']; GL = gear['lives']
        for p in PEOPLE:
            if p in C:
                h = sum(C[p]['hours'])
                for k, v in gear['coinFrom'][p].items(): put(f'coin per hour from {k}, {p}', ratio(v, h), 'num', sum(1 for x in W if x['Personality'] == p))
        long = [l for l in GL if l['PlayHours'] >= 1]
        for who, ls in (('all', long), ('crafter', [l for l in long if l['Personality'] == 'crafter'])):   # lives of an hour or more
            smiths = [l['MasterSmithAt'] for l in ls if l.get('MasterSmithAt', -1) >= 0]; made = [l['MasterworkMadeAtLevel'] for l in ls if l.get('MasterworkMadeAtLevel', -1) >= 0]
            put(f'became a Master Smith, {who}', ratio(len(smiths), len(ls)), 'share', len(ls)); put(f'hours of play until Master Smith, {who}', st.median(smiths) if smiths else None, 'num', len(smiths))
            put(f'made a Masterwork sword, {who}', ratio(len(made), len(ls)), 'share', len(ls)); put(f'made one before life level 25, {who}', ratio(sum(x < 25 for x in made), len(ls)), 'share', len(ls))
        for name, key in (('Fine', 'FineAt'), ('Masterwork', 'MasterworkAt'), ('Legendary', 'LegendaryAt')):
            had = [x[key] for x in GL if x[key] >= 0]; put(f'lives that ever wore a {name} piece', ratio(len(had), len(GL)), 'share', len(GL)); put(f'median h until the first {name} piece', st.median(had) if had else None, 'num', len(had))
        for name, ls in (('all', GL), ('goblin', [x for x in GL if x['RaceId'] == 'goblin'])): put(f'fights with something worn broken, {name}', ratio(sum(x['FightsBroken'] for x in ls), sum(x['Fights'] for x in ls)), 'share', len(ls))
    return m

def run_one(a, seed):
    d = os.path.join(a.out, f'seed-{seed}'); f = os.path.join(d, 'metrics.json')
    if os.path.exists(f): return f'have {seed}'
    tmp = os.path.join(d, 'full')
    cmd = ['dotnet', a.dll, '--phase', '2', '--seed', str(seed), '--bots', str(a.bots), '--days', str(a.days), '--data', a.data, '--out', tmp]
    if a.off: cmd += ['--off', a.off]
    if a.set: cmd += ['--set', a.set]
    r = subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, text=True)
    if r.returncode != 0: raise SystemExit(f'seed {seed} failed: {r.stderr[-500:]}')
    with open(os.path.join(tmp, 'report.json')) as fh: m = metrics(json.load(fh))
    with open(f + '.part', 'w') as fh: json.dump(m, fh)
    os.replace(f + '.part', f); shutil.rmtree(tmp)
    return f'done {seed}'

def load(d):
    return {int(n[5:]): json.load(open(os.path.join(d, n, 'metrics.json'))) for n in sorted(os.listdir(d)) if n.startswith('seed-') and os.path.exists(os.path.join(d, n, 'metrics.json'))}

def fmt(x, unit):
    if x is None: return '–'
    return f'{100 * x:.1f}%' if unit == 'share' else f'{x:.2f}' if unit == 'rate' else f'{x:,.1f}'

def cell(v, unit): md, lo, hi, _ = spread(v); return f'{fmt(md, unit)} [{fmt(lo, unit)} to {fmt(hi, unit)}]' if md is not None else '–'

def total(runs, k): return sum(r[k][2] for r in runs.values())

GRIEFER_NOTE = 'The share of deaths rises when other dangers get milder, even if Griefers kill no more people. It also rests on how often Griefers go looking for a victim, which is assumed (`stalkChance`): in run 34 the share was 22.8%, and 7.6% when none of them did.'

def griefers(R):
    """The three measures the review thread asked for in every report. Only the first has a target."""
    first = 'deaths: by a Griefer'; md = spread([r[first][0] for r in R.values()])[0]
    rows = [(first, '–' if md is None else f'under {GRIEFER_TARGET:.0%}: ' + ('met' if md < GRIEFER_TARGET else 'missed')), ('lives ended by a Griefer', 'none')]
    rows += [(f'{p}: killed by a Griefer, per 100 h', 'none') for p in PEOPLE]
    lines = ['## Griefers', '', '| Measure | Median [90% range] | Target |', '|---|---|---|']
    for k, target in rows:
        if all(k in r for r in R.values()): lines.append(f'| {k} | {cell([r[k][0] for r in R.values()], R[min(R)][k][1]) if total(R, k) >= MIN_LIVES else "too few"} | {target} |')
    return lines + ['', GRIEFER_NOTE, '']

COIN_LINE = {s: 100 + 300 * (s - 1) / 6 for s in range(1, 6)}   # Items tab: 100 coin an hour at Stage 1 to 400 at the last one

def coin(R):
    """Income against the design's line. The review thread's reading: the design's "typical player" is its own mix of playstyles."""
    mix = lambda s: f"coin per hour, Stage {s}, playstyles as in the design's mix"
    if not all(mix(s) in r for r in R.values() for s in COIN_LINE): return []
    lines = ['## Coin per hour', '', "| Stage | The design's line | With the design's mix of playstyles | Against the line | All hours played |", '|---|---|---|---|---|']; off = []
    for s, line in COIN_LINE.items():
        v = [r[mix(s)][0] for r in R.values()]; md = spread(v)[0]; off.append(md / line - 1)
        lines.append(f"| {s} | {line:.0f} | {cell(v, 'num')} | {off[-1]:+.0%} | {cell([r[f'coin per hour, Stage {s}'][0] for r in R.values()], 'num')} |")
    return lines + ['', f"The target counts for a typical player, so it is judged with the design's mix. Average distance from the line: {sum(map(abs, off)) / len(off):.0%}.", '']

def report(a):
    R = load(a.dir); names = list(next(iter(R.values()))); out = {}
    lines = [f'# Shared world batch: {a.label}', '', f'{len(R)} seeds, median across seeds with the 90% range (5th to 95th percentile). "Sample" is the number of lives, attacks or deaths behind the row across the batch; fewer than {MIN_LIVES} is marked too few.', '', *griefers(R), *coin(R), '## Everything measured', '', '| Metric | Median [90% range] | Sample |', '|---|---|---|']
    for k in names:
        u = R[min(R)][k][1]; v = [r[k][0] for r in R.values()]; n = total(R, k)
        lines.append(f'| {k} | {cell(v, u) if n >= MIN_LIVES else "too few"} | {n:,} |'); out[k] = dict(zip(('median', 'p5', 'p95', 'seeds'), spread(v)), sample=n)
    open(a.out + '.md', 'w').write('\n'.join(lines) + '\n'); json.dump({'label': a.label, 'seeds': sorted(R), 'metrics': out}, open(a.out + '.json', 'w'), indent=1)

def compare(a):
    O, N = load(a.old), load(a.new); seeds = sorted(set(O) & set(N)); out = {}
    lines = [f'# Paired comparison: {a.old_label} to {a.new_label}', '', f'The same {len(seeds)} seeds on both sides. The difference is taken seed by seed; it is real only when its 90% range does not cross zero.', '', f'| Metric | {a.old_label} | {a.new_label} | Difference | Verdict |', '|---|---|---|---|---|']
    for k in (k for k in N[seeds[0]] if k in O[seeds[0]]):
        u = N[seeds[0]][k][1]; o = [O[s][k][0] for s in seeds]; n = [N[s][k][0] for s in seeds]
        if min(total(O, k), total(N, k)) < MIN_LIVES: lines.append(f'| {k} | too few | | | too few |'); continue
        d = [y - x for x, y in zip(o, n) if x is not None and y is not None]
        md, lo, hi, c = spread(d); v = 'too few pairs' if c < 10 else 'real increase' if lo > 0 else 'real decrease' if hi < 0 else 'no clear effect'
        f = (lambda x: f'{100 * x:+.1f} pts') if u == 'share' else (lambda x: f'{x:+.2f}') if u == 'rate' else (lambda x: f'{x:+,.1f}')
        lines.append(f'| {k} | {cell(o, u)} | {cell(n, u)} | {"–" if md is None else f"{f(md)} [{f(lo)} to {f(hi)}]"} | {v} |'); out[k] = {'median': md, 'p5': lo, 'p95': hi, 'pairs': c, 'verdict': v}
    open(a.out + '.md', 'w').write('\n'.join(lines) + '\n'); json.dump({'old': a.old_label, 'new': a.new_label, 'seeds': seeds, 'metrics': out}, open(a.out + '.json', 'w'), indent=1)

def main():
    ap = argparse.ArgumentParser(); sp = ap.add_subparsers(dest='cmd', required=True)
    r = sp.add_parser('run'); r.add_argument('--dll', required=True); r.add_argument('--data', required=True); r.add_argument('--out', required=True)
    r.add_argument('--seeds', default='1-20'); r.add_argument('--bots', type=int, default=1000); r.add_argument('--days', type=int, default=90)
    r.add_argument('--off'); r.add_argument('--set'); r.add_argument('--jobs', type=int, default=os.cpu_count())
    p = sp.add_parser('report'); p.add_argument('--dir', required=True); p.add_argument('--label', required=True); p.add_argument('--out', required=True)
    c = sp.add_parser('compare')
    for n in ('old', 'new', 'old-label', 'new-label', 'out'): c.add_argument('--' + n, required=True)
    a = ap.parse_args()
    if a.cmd == 'run':
        os.makedirs(a.out, exist_ok=True)
        with ThreadPoolExecutor(a.jobs) as ex:
            for line in ex.map(lambda s: run_one(a, s), parse_seeds(a.seeds)): print(line, flush=True)
    else: (report if a.cmd == 'report' else compare)(a)

if __name__ == '__main__': main()
