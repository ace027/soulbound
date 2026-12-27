#!/usr/bin/env python3
"""Switch single rules off, or trial rules on, and batch each one on the same seeds as the shipped rules.

  python3 tools/rule_tests.py run --dll <Soulbound.Sim.dll> --out <dir> --variant shipped --variant no-top-three [--seeds 1-20] [--bots 1000]
  python3 tools/rule_tests.py report --dir <dir> --base shipped --variant no-top-three [...] --title "..." --out reports/<name>
  python3 tools/rule_tests.py list

A variant is the shipped data folder with a few config values changed; nothing in data/ is touched. Same evidence rules
as tools/batch.py: median across seeds with the 90% range, paired by seed, "no clear effect" when the range of the
difference touches zero, "too few lives" under 100 lives."""
import argparse, json, os, shutil, types
from batch import run, load, spread, med, has_died, PASSED, PERSONALITIES

DATA = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'data')

HAZARD = 'died to hazard'

def no_top_three(c): c['spec']['affinity']['branchTopN'] = 1
def no_peaceful_tier(c): c['spec']['affinity']['peacefulTierByWork'] = False; c['spec']['affinity']['risk']['perTierRegionAboveStage'] = 0
def no_risk_appetite(c):
    for p in c['assumed']['bots']['personalities'].values(): p['riskAppetite'] = 0; p['retreatMistakeChance'] = 0
def pass_after(hours): return lambda c: c['assumed']['bots'].update(passAfterIdleHours=[hours, hours])
def trial(**values): return lambda c: c['assumed']['trials'].update(values)
def hazard_repeats(minutes): return lambda c: c['spec']['environmentalDangers'].update(unpreparedRepeatMinutes=minutes)
def foe_damage(factor):
    def change(c):
        for t in c['assumed']['combat']['creatureTiers'].values(): t['power'] *= factor
    return change
def peaceful_moves_on(chance): return lambda c: c['assumed']['bots']['personalities']['peaceful'].update(roamWhenSteered=chance)

VARIANTS = {
    'shipped': ('the rules as shipped', []),
    # the three run 8 rules, each switched off alone, then all together
    'no-top-three': ('a branch needs the single top affinity, as before run 8', [no_top_three]),
    'no-peaceful-tier': ("peaceful work counts at the region's tier, with no extra risk for harder regions", [no_peaceful_tier]),
    'no-risk-appetite': ('bots never pick a fight or work above their level and never miss a retreat', [no_risk_appetite]),
    'none-of-the-three': ('all three run 8 rules off', [no_top_three, no_peaceful_tier, no_risk_appetite]),
    # life length
    'no-shrine-ending': ('bots never end a life at a shrine, as before run 17', [pass_after(0)]),
    'pass-after-5h': ('bots pass into the Drift at a shrine 5 h after their last evolution', [pass_after(5)]),
    'pass-after-10h': ('bots pass into the Drift at a shrine 10 h after their last evolution', [pass_after(10)]),
    'pass-after-20h': ('bots pass into the Drift at a shrine 20 h after their last evolution', [pass_after(20)]),
    'lethal-hazards': ('every environmental hazard brings the character down', [trial(lethalHazardShare=1)]),
    'lethal-hazards-quarter': ('one environmental hazard in four brings the character down', [trial(lethalHazardShare=0.25)]),
    # ways for a hazard to kill, tested against run 17, where a hazard hit once
    'hazards-hit-once': ('a hazard never hurts again, as before run 19', [hazard_repeats(0)]),
    'press-on-1-in-4': ('a bot hurt enough to rest presses on for an hour of play 1 time in 4; the hazard rules are as written', [hazard_repeats(0), trial(pressOnChance=0.25, pressOnMinutes=60)]),
    'press-on-always': ('a hurt bot never stops to rest for that reason; the hazard rules are as written', [hazard_repeats(0), trial(pressOnChance=1, pressOnMinutes=1000000)]),
    'lethal-tier-4-1-in-10': ('one hazard in ten brings the character down, in danger tiers 4 and 5 only', [hazard_repeats(0), trial(lethalHazardShare=0.1, lethalHazardMinTier=4)]),
    'lethal-tier-4-1-in-4': ('one hazard in four brings the character down, in danger tiers 4 and 5 only', [hazard_repeats(0), trial(lethalHazardShare=0.25, lethalHazardMinTier=4)]),
    'lingering-20-min': ('a hazard that catches a character unprepared hurts again every 20 minutes until they reach a town or Sanctuary; no resting before that', [hazard_repeats(20)]),
    'lingering-10-min': ('a hazard that catches a character unprepared hurts again every 10 minutes until they reach a town or Sanctuary; no resting before that', [hazard_repeats(10)]),
    'foes-hit-25-harder': ('every creature deals 25% more damage', [foe_damage(1.25)]),
    # trials for the peaceful pace
    'work-tier-covers-words': ('persuading, sparing and meditating also take the work tier and the harder-region bonus', [trial(workTierCoversWords=True)]),
    'peaceful-stays': ('Peaceful bots do not go out of their way to change region, as before run 17', [peaceful_moves_on(0)]),
    'peaceful-moves-on': ('Peaceful bots spend 1 steered step in 5 moving to another region', [peaceful_moves_on(0.2)]),
}

def make_data(name, out):
    d = os.path.join(out, name, 'data'); shutil.rmtree(d, ignore_errors=True); shutil.copytree(DATA, d)
    path = os.path.join(d, 'config.json')
    with open(path) as fh: config = json.load(fh)
    for change in VARIANTS[name][1]: change(config)
    with open(path, 'w') as fh: json.dump(config, fh, indent=2)
    return d

def seed_metrics(rep):
    """{metric: (value, lives behind it)} for one seed."""
    lives = rep['lives']; m = {}
    def put(name, value, n): m[name] = (value, n)
    def share(name, ls, test): put(name, sum(1 for l in ls if test(l)) / len(ls) if ls else None, len(ls))
    def length(who, ls):
        put(f'{who}: median life h', med([l['PlayHours'] for l in ls]), len(ls))
        share(f'{who}: share of lives between 6 and 25 h', ls, lambda l: 6 <= l['PlayHours'] <= 25)
        share(f'{who}: share that died', ls, has_died)
        share(f'{who}: share killed by a hazard', ls, lambda l: l['End'] == HAZARD)
        share(f'{who}: share killed in combat', ls, lambda l: has_died(l) and l['End'] != HAZARD)
        share(f'{who}: share that passed at a shrine', ls, lambda l: l['End'] == PASSED)
        share(f'{who}: share alive when the turning ended', ls, lambda l: l['TurningEnded'])
    length('all', lives)
    for p in PERSONALITIES: length(p, [l for l in lives if l['Personality'] == p])
    hours2 = lambda ls: [l['StageHours'][2] for l in ls if l['MaxStage'] >= 2]
    fighter = med(hours2([l for l in lives if l['Personality'] == 'fighter']))
    for p in PERSONALITIES:
        ls = [l for l in lives if l['Personality'] == p]; h = hours2(ls)
        share(f'{p}: reached Stage 2', ls, lambda l: l['MaxStage'] >= 2)
        share(f'{p}: reached Stage 4', ls, lambda l: l['MaxStage'] >= 4)
        put(f'{p}: median h to Stage 2', med(h), len(h))
        if p != 'fighter': put(f'{p}: Stage 2 time as a multiple of Fighter', med(h) / fighter if h and fighter else None, len(h))
        for b in ('enlightened', 'noble'):
            aimed = hours2([l for l in ls if l['TargetBranch'] == b])
            if p != 'fighter': put(f'{p} aiming for {b}: median h to Stage 2', med(aimed), len(aimed))
    share('all: share of lives ending in Stages 3 to 5', lives, lambda l: 3 <= l['MaxStage'] <= 5)
    for s in (2, 3, 4, 5): share(f'all: reached Stage {s}', lives, lambda l: l['MaxStage'] >= s)
    put('all: median imprints per life', med([l['Imprints'] for l in lives]), len(lives))
    put('all: median skills per life', med([l['CatalogSkills'] + l['RaceSkills'] for l in lives]), len(lives))
    put('lives per seed', len(lives), len(lives))
    return m

def text(name, x, sign=''):
    if x is None: return '–'
    return f'{100 * x:{sign}.1f}' + ('' if sign else '%') if 'share' in name or 'reached' in name else f'{x:{sign}.2f}' if 'multiple' in name else f'{x:{sign}.1f}'

def cell(name, s, sign=''): return '–' if s[3] == 0 else f'{text(name, s[0], sign)} [{text(name, s[1], sign)} to {text(name, s[2], sign)}]'

def compare(base, new):
    """{metric: result} for two {seed: seed_metrics} batches, paired by seed."""
    seeds = sorted(set(base) & set(new)); out = {}
    for k in base[seeds[0]]:
        lives = [sum(b[s][k][1] for s in seeds) for b in (base, new)]
        if min(lives) < 100: out[k] = {'lives': lives, 'verdict': 'too few lives'}; continue
        diff = spread([new[s][k][0] - base[s][k][0] for s in seeds if new[s][k][0] is not None and base[s][k][0] is not None])
        verdict = 'too few paired seeds' if diff[3] < 10 else 'real increase' if diff[1] > 0 else 'real decrease' if diff[2] < 0 else 'no clear effect'
        out[k] = {'lives': lives, 'old': spread([base[s][k][0] for s in seeds]), 'new': spread([new[s][k][0] for s in seeds]), 'diff': diff, 'verdict': verdict}
    return out

def report(a):
    read = lambda v: {s: seed_metrics(r) for s, r in load(os.path.join(a.dir, v)).items()}
    base = read(a.base); seeds = sorted(base); out = {}
    md = [f'# {a.title}', '', f'Each table compares one variant with "{a.base}" ({VARIANTS[a.base][0]}) on the same {len(seeds)} seeds ({seeds[0]} to {seeds[-1]}). Values are medians across seeds with the 90% range (5th to 95th percentile). An effect is called real only when the 90% range of the seed-by-seed difference does not cross zero. Differences in shares are in percentage points. The configs are the variants in `tools/rule_tests.py`.', '']
    for v in a.variant:
        res = compare(base, read(v)); out[v] = res
        md += [f'## {v}', '', f'Change: {VARIANTS[v][0]}.', '', f'| Metric | {a.base} | {v} | Difference | Lives ({a.base} / {v}) | Verdict |', '|---|---|---|---|---|---|']
        for k, r in res.items():
            n = f"{r['lives'][0]} / {r['lives'][1]}"
            if 'diff' not in r: md.append(f"| {k} | | | | {n} | {r['verdict']} |"); continue
            md.append(f"| {k} | {cell(k, r['old'])} | {cell(k, r['new'])} | {cell(k, r['diff'], '+')} | {n} | {r['verdict']} |")
        md.append('')
    with open(a.out + '.md', 'w') as fh: fh.write('\n'.join(md))
    with open(a.out + '.json', 'w') as fh: json.dump({'base': a.base, 'seeds': seeds, 'variants': out}, fh, indent=1)

def main():
    ap = argparse.ArgumentParser(); sp = ap.add_subparsers(dest='cmd', required=True)
    r = sp.add_parser('run'); r.add_argument('--dll', required=True); r.add_argument('--out', required=True); r.add_argument('--variant', action='append', choices=VARIANTS, required=True); r.add_argument('--seeds', default='1-20'); r.add_argument('--bots', type=int, default=1000); r.add_argument('--days', type=int, default=90); r.add_argument('--personality', help='diagnostic: every bot has this personality')
    p = sp.add_parser('report'); p.add_argument('--dir', required=True); p.add_argument('--base', default='shipped'); p.add_argument('--variant', action='append', choices=VARIANTS, required=True); p.add_argument('--title', required=True); p.add_argument('--out', required=True)
    sp.add_parser('list')
    a = ap.parse_args()
    if a.cmd == 'list':
        for k, (what, _) in VARIANTS.items(): print(f'{k}: {what}')
    elif a.cmd == 'report': report(a)
    else:
        for v in a.variant:
            print(v, flush=True)
            run(types.SimpleNamespace(dll=a.dll, data=make_data(v, a.out), out=os.path.join(a.out, v), seeds=a.seeds, bots=a.bots, days=a.days, first_race=None, first_life_hours=None, personality=a.personality))
if __name__ == '__main__': main()
