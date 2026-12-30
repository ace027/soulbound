#!/usr/bin/env python3
"""Batch runner and paired comparison (Simulation tab, 'Sample size and comparisons').

  run:     python3 tools/batch.py run --dll <Soulbound.Sim.dll> --data <data dir> --out <dir> [--seeds 1-20] [--bots 1000] [--days 90]
  report:  python3 tools/batch.py report --dir <dir> --label "run 8" --out reports/batch-run8
  parity:  python3 tools/batch.py parity --race human=<dir> --race slime=<dir> ... --out reports/race-parity
           (each <dir> from: run --first-race <race> --first-life-hours 25)
  first:   python3 tools/batch.py first --race wolf=<dir> ... --out reports/first-lives   (the same batches: how far first lives of each race get)
  compare: python3 tools/batch.py compare --old <dir> --new <dir> --old-label "run 7" --new-label "run 8" --out reports/batch-compare

Every metric is the median across seeds with its 90% range (5th to 95th percentile). A comparison runs the same
seeds on both code versions, takes the difference seed by seed, and calls an effect real only when the 90% range
of that difference does not cross zero; otherwise it says "no clear effect". A row for one race or personality
with fewer than 100 lives across the batch is marked "too few lives". Seed 42 is for debugging and determinism
tests only and is not in the default seed list."""
import argparse, json, os, subprocess, sys, math, statistics as st

PERSONALITIES = ['fighter', 'explorer', 'crafter', 'peaceful', 'casual']
RACES = ['human', 'elf', 'dwarf', 'beastfolk', 'wolf', 'hawk', 'serpent', 'bear', 'slime', 'goblin', 'lamia', 'ogre', 'wisp', 'dryad', 'elemental', 'fae', 'mycelium',
         'clay_golem', 'clockwork', 'living_armor', 'homunculus', 'skeleton', 'ghoul', 'revenant', 'banshee', 'wyrmling', 'drake', 'wyvern', 'dragonblood']
CUTOFFS = [5, 10, 20, 40]
MIN_LIVES = 100
PASSED = 'passed into the Drift'   # the player ended the life at a shrine: not a death

def has_died(l): return not l['TurningEnded'] and l['End'] != PASSED

def parse_seeds(s):
    out = []
    for part in s.split(','):
        if '-' in part: a, b = part.split('-'); out += range(int(a), int(b) + 1)
        else: out.append(int(part))
    return out

def pct(v, q):
    v = sorted(v)
    if not v: return None
    k = (len(v) - 1) * q; f = math.floor(k); c = math.ceil(k)
    return v[f] if f == c else v[f] + (v[c] - v[f]) * (k - f)

def run(a):
    os.makedirs(a.out, exist_ok=True)
    for seed in parse_seeds(a.seeds):
        d = os.path.join(a.out, f'seed-{seed}'); f = os.path.join(d, 'report.json')
        if os.path.exists(f): print('have', seed, flush=True); continue
        r = subprocess.run(['dotnet', a.dll, '--seed', str(seed), '--bots', str(a.bots), '--days', str(a.days), '--data', a.data, '--out', d] + (['--first-race', a.first_race] if a.first_race else []) + (['--personality', a.personality] if a.personality else []) + (['--first-life-hours', str(a.first_life_hours)] if a.first_life_hours else []), capture_output=True, text=True)
        if r.returncode != 0 or not os.path.exists(f): print('FAILED', seed, r.stderr[-500:], r.stdout[-300:], flush=True); sys.exit(1)
        md = os.path.join(d, 'report.md')
        if os.path.exists(md): os.remove(md)
        print('done', seed, flush=True)

def load(dirpath):
    out = {}
    for n in sorted(os.listdir(dirpath)):
        if n.startswith('seed-'):
            with open(os.path.join(dirpath, n, 'report.json')) as fh: out[int(n[5:])] = json.load(fh)
    return out

def med(v): return st.median(v) if v else None

def seed_metrics(rep):
    """Every metric for one seed, from the per-life records, with the number of lives each statistic is computed from.
    Returns (values, lives_behind_each_value). None = not defined in this seed."""
    L = rep['lives']; m = {}; nn = {}
    n = len(L) or 1
    def put(name, value, k): m[name] = value; nn[name] = k
    def sh(ls, stage, h): return sum(1 for l in ls if l['MaxStage'] >= stage and l['StageHours'][stage] <= h) / max(1, len(ls))
    for s in range(2, 6):
        for h in CUTOFFS: put(f'share_stage{s}_by{h}h', sh(L, s, h), len(L))
    fight = [l['StageHours'][2] for l in L if l['Personality'] == 'fighter' and l['MaxStage'] >= 2]
    fm = med(fight)
    for p in PERSONALITIES:
        ls = [l for l in L if l['Personality'] == p]
        r = [l['StageHours'][2] for l in ls if l['MaxStage'] >= 2]
        put(f'{p}: reached Stage 2', len(r) / len(ls) if ls else None, len(ls))
        put(f'{p}: median h to Stage 2', med(r), len(r))
        if p != 'fighter': put(f'{p}: Stage 2 median vs Fighter', (med(r) / fm) if (r and fm) else None, min(len(r), len(fight)))
        for h in CUTOFFS: put(f'{p}: Stage 2 by {h} h', sh(ls, 2, h) if ls else None, len(ls))
        died = [l for l in ls if has_died(l)]
        put(f'{p}: share of lives that died', len(died) / len(ls) if ls else None, len(ls))
        put(f'{p}: median life h', med([l['PlayHours'] for l in ls]), len(ls))
        put(f'{p}: median life h (died)', med([l['PlayHours'] for l in died]), len(died))
    speeds = {}
    for rc in RACES:
        ls = [l for l in L if l['RaceId'] == rc]
        for s in (2, 3, 4): put(f'{rc}: reached Stage {s}', sum(1 for l in ls if l['MaxStage'] >= s) / len(ls) if ls else None, len(ls))
        r2 = [l['StageHours'][2] for l in ls if l['MaxStage'] >= 2]
        put(f'{rc}: median h to Stage 2', med(r2), len(r2))
        if ls: speeds[rc] = sum(l['LifeLevel'] - 1.0 for l in ls) / max(0.01, sum(l['PlayHours'] for l in ls))
    avg = sum(speeds.values()) / len(speeds) if speeds else None
    for rc in RACES:
        ls = [l for l in L if l['RaceId'] == rc]
        put(f'{rc}: progression vs race average', (speeds[rc] / avg - 1) if rc in speeds and avg else None, len(ls))
    ph = [l['PlayHours'] for l in L]; died = [l for l in L if has_died(l)]
    put('life: median h, all lives', med(ph), len(L))
    put('life: median h, lives that died', med([l['PlayHours'] for l in died]), len(died))
    put('life: share between 6 and 25 h', sum(1 for x in ph if 6 <= x <= 25) / n, len(L))
    put('life: share that died', len(died) / n, len(L))
    put('life: share that passed at a shrine', sum(1 for l in L if l['End'] == PASSED) / n, len(L))
    put('deaths: share of lives, combat', sum(1 for l in died if l['End'] != 'died to hazard') / n, len(L))
    put('deaths: share of lives, hazard', sum(1 for l in died if l['End'] == 'died to hazard') / n, len(L))
    put('where lives end: share in Stages 3 to 5', sum(1 for l in L if 3 <= l['MaxStage'] <= 5) / n, len(L))
    put('skills per life (median)', med([l['CatalogSkills'] + l['RaceSkills'] for l in L]), len(L))
    grew = [l['GrewHours'] for l in L if l.get('GrewHours') is not None]   # reports from before skills were counted this way don't hold it
    put('skills: lives per 10,000 in which one grew', 10000 * len(grew) / n, len(L)); put('skills: h until the first one grew', med(grew), len(grew))
    put('imprints per life (median)', med([l['Imprints'] for l in L]), len(L))
    put('lives per seed', len(L), len(L))
    return m, nn

def collect(dirpath):
    per, tot = {}, {}
    for seed, rep in load(dirpath).items():
        m, nn = seed_metrics(rep); per[seed] = m
        for k, v in nn.items(): tot[k] = tot.get(k, 0) + v
    return per, tot

def too_few(metric, totals):
    return metric not in ('lives per seed',) and totals.get(metric, 0) < MIN_LIVES

def absent(metric, *totals):
    """A race nobody played in any of these batches: its rows are left out."""
    race = metric.split(':')[0]
    return race in RACES and not any(t.get(f'{race}: reached Stage 2', 0) for t in totals)

def fmt(x, metric):
    if x is None: return '–'
    if 'share' in metric or 'reached' in metric or ' by ' in metric and 'Stage' in metric: return f'{100 * x:.1f}%'
    if 'vs Fighter' in metric: return f'{x:.2f}×'
    if 'progression vs' in metric: return f'{100 * x:+.1f}%'
    return f'{x:.1f}'

def spread(vals):
    v = [x for x in vals if x is not None]
    return (med(v), pct(v, 0.05), pct(v, 0.95), len(v)) if v else (None, None, None, 0)

def group_order(metrics):
    return metrics

def report_md(per, tot, label, seeds):
    names = list(next(iter(per.values())).keys()); lines = []
    lines += [f'# Batch report: {label}', '', f'{len(seeds)} seeds ({seeds[0]} to {seeds[-1]}), each with the full bot count. Every metric is the median across seeds, with the 90% range (5th to 95th percentile) in brackets.' + ' Each statistic is computed from some number of lives (last column); a row computed from fewer than 100 lives across the batch is marked "too few lives" and not read.', '', '| Metric | Median across seeds | 90% range | Seeds with a value | Lives behind it (batch) |', '|---|---|---|---|---|']
    out = {}
    for mt in names:
        if absent(mt, tot): continue
        if too_few(mt, tot): lines.append(f'| {mt} | too few lives | | | {tot.get(mt, 0)} |'); out[mt] = 'too few lives'; continue
        md, lo, hi, k = spread([per[s][mt] for s in per])
        lines.append(f'| {mt} | {fmt(md, mt)} | {fmt(lo, mt)} to {fmt(hi, mt)} | {k} of {len(per)} | {tot.get(mt, 0)} |'); out[mt] = {'median': md, 'p5': lo, 'p95': hi, 'seeds': k, 'lives': tot.get(mt, 0)}
    lines += ['', '## Stage 2 against the Fighter median', '', 'A personality is within 50% when its median time to Stage 2 is at most 1.5 times the Fighter median in the same seed. "Within" needs the whole 90% range at or below 1.5; "outside" needs the whole range above 1.5; anything else is not clear.', '', '| Personality | Reached Stage 2 | Median time vs Fighter [90% range] | Verdict |', '|---|---|---|---|']
    for p in PERSONALITIES[1:]:
        k = f'{p}: Stage 2 median vs Fighter'
        if too_few(k, tot): lines.append(f'| {p} | too few lives | | too few lives |'); continue
        md, lo, hi, n = spread([per[x][k] for x in per]); rc = spread([per[x][f'{p}: reached Stage 2'] for x in per])[0]
        v = 'undefined' if md is None else 'within 50%' if hi <= 1.5 else 'outside 50%' if lo > 1.5 else 'not clear'
        lines.append(f'| {p} | {100 * rc:.1f}% | {md:.2f}× [{lo:.2f}× to {hi:.2f}×] | {v} |')
    SC = [('Life length: median about 12 h (within 25%)', 'life: median h, all lives', 9, 15), ('Life length: most lives between 6 and 25 h', 'life: share between 6 and 25 h', 0.5, 1), ('Where lives end: most in Stages 3 to 5', 'where lives end: share in Stages 3 to 5', 0.5, 1), ('Skills per life: 10 to 20', 'skills per life (median)', 10, 20), ('Imprints per life: 1 to 2', 'imprints per life (median)', 1, 2)]
    lines += ['', '## Scorecard against the spec targets', '', 'A verdict comes from the 90% range across seeds: pass when the whole range is inside the target, fail when it is entirely outside, otherwise not clear. Stage 6, the apex and branches that need parties, settlements or factions are not testable yet.', '', '| Target | Median [90% range] | Verdict |', '|---|---|---|']
    for name, mt, lo_t, hi_t in SC:
        if too_few(mt, tot): lines.append(f'| {name} | too few lives | too few lives |'); continue
        md, lo, hi, k = spread([per[x][mt] for x in per])
        v = 'pass' if lo >= lo_t and hi <= hi_t else 'fail' if (hi < lo_t or lo > hi_t) else 'not clear'
        lines.append(f'| {name} | {fmt(md, mt)} [{fmt(lo, mt)} to {fmt(hi, mt)}] | {v} |')
    lines += ['', 'Stage 6, the apex and branches that need parties, settlements or factions are not testable yet and are not scored.', '', 'Race parity is scored by `batch.py parity`, from first-life batches. The "progression vs race average" rows above are life levels per play hour, which favours races whose lives are short.']
    return '\n'.join(lines) + '\n', out

def compare_md(po, to, pn, tn, ol, nl, seeds):
    names = [k for k in next(iter(pn.values())).keys()]
    lines = [f'# Paired comparison: {ol} to {nl}', '', f'The same {len(seeds)} seeds ({seeds[0]} to {seeds[-1]}) were run on both code versions. For each metric the difference ({nl} minus {ol}) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric\'s pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.', '', f'| Metric | {ol} median [90% range] | {nl} median [90% range] | Difference, {nl} minus {ol} [90% range] | Pairs | Lives behind it ({ol} / {nl}) | Verdict |', '|---|---|---|---|---|---|---|']
    out = {}
    for mt in names:
        if absent(mt, to, tn): continue
        if too_few(mt, to) or too_few(mt, tn): lines.append(f'| {mt} | too few lives | | | | {to.get(mt, 0)} / {tn.get(mt, 0)} | too few lives |'); out[mt] = 'too few lives'; continue
        a = spread([po[s][mt] for s in po]); b = spread([pn[s][mt] for s in pn])
        d = [pn[s][mt] - po[s][mt] for s in pn if s in po and pn[s][mt] is not None and po[s][mt] is not None]
        md, lo, hi, k = spread(d)
        if k < 10: verdict = 'too few paired seeds' if k else 'undefined'
        elif lo > 0: verdict = 'real increase'
        elif hi < 0: verdict = 'real decrease'
        else: verdict = 'no clear effect'
        def cell(x): return f'{fmt(x[0], mt)} [{fmt(x[1], mt)} to {fmt(x[2], mt)}]' if x[0] is not None else '–'
        dd = '–' if md is None else f'{md:+.3f} [{lo:+.3f} to {hi:+.3f}]' if ('share' in mt or 'reached' in mt or ' by ' in mt or 'vs Fighter' in mt or 'progression vs' in mt) else ('–' if md is None else f'{md:+.1f} [{lo:+.1f} to {hi:+.1f}]')
        lines.append(f'| {mt} | {cell(a)} | {cell(b)} | {dd} | {k} | {to.get(mt, 0)} / {tn.get(mt, 0)} | {verdict} |'); out[mt] = {'old': a, 'new': b, 'diff': {'median': md, 'p5': lo, 'p95': hi, 'pairs': k}, 'verdict': verdict}
    lines += ['', 'Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.']
    return '\n'.join(lines) + '\n', out

HOUR_MARKS = [6, 12, 25]   # Simulator.XpHourMarks

def parity_md(dirs, hours):
    """Race progression at equal age: the same bots start their first life once as each race, and the score is
    XP earned per hour played, counting only each life's hours up to a set play hour. Early deaths do not raise or lower
    the speed much, so the share that had not died is shown beside it."""
    races = list(dirs); mark = HOUR_MARKS.index(hours); score = {}; lives = {}; alive = {}
    for rc in races:
        for seed, rep in load(dirs[rc]).items():
            L = rep['lives']
            if any(l['RaceId'] != rc or l['LifeIndex'] != 1 for l in L): sys.exit(f'{dirs[rc]} is not a first-life batch of {rc}')
            for g in ['all'] + PERSONALITIES:
                ls = [l for l in L if g in ('all', l['Personality'])]
                if not ls: continue
                score[g, rc, seed] = sum(l['XpAtHours'][mark] for l in ls) / max(0.01, sum(min(l['PlayHours'], hours) for l in ls))
                alive[g, rc, seed] = sum(1 for l in ls if not has_died(l) or l['PlayHours'] >= hours) / len(ls)
                lives[g, rc] = lives.get((g, rc), 0) + len(ls)
    seeds = sorted(set.intersection(*[{s for g, r, s in score if g == 'all' and r == rc} for rc in races])); out = {}
    if not seeds: sys.exit('the batches share no seed')
    lines = [f'# Race progression over the first {hours} play hours', '', f'{len(seeds)} seeds ({seeds[0]} to {seeds[-1]}). The same bots start their first life once as each race. The score is XP earned per hour played, counting only the first {hours} hours of each life. Deaths are shown on their own, in the "no death" column; a life its player ended at a shrine is not a death. Each race is compared with the average of the races in the same seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). "Behind" needs the whole range below -25%, "within" the whole range at or above it.', '', f'| Players | Race | Against the race average [90% range] | Verdict | No death by {hours} h | Lives |', '|---|---|---|---|---|---|']
    for g in ['all'] + PERSONALITIES:
        for rc in races:
            n = lives.get((g, rc), 0)
            if n < MIN_LIVES: lines.append(f'| {g} | {rc} | too few lives | too few lives | | {n} |'); out[f'{g}: {rc}'] = 'too few lives'; continue
            ok = [s for s in seeds if all((g, r, s) in score for r in races)]
            md, lo, hi, _ = spread([score[g, rc, s] / st.mean(score[g, r, s] for r in races) - 1 for s in ok])
            al = med([alive[g, rc, s] for s in ok]); v = 'behind' if hi < -0.25 else 'within' if lo >= -0.25 else 'not clear'
            lines.append(f'| {g} | {rc} | {100 * md:+.1f}% [{100 * lo:+.1f}% to {100 * hi:+.1f}%] | {v} | {100 * al:.1f}% | {n} |')
            out[f'{g}: {rc}'] = {'median': md, 'p5': lo, 'p95': hi, 'alive': al, 'lives': n, 'verdict': v}
    return '\n'.join(lines) + '\n', {'hours': hours, 'seeds': seeds, 'rows': out}

def first_md(dirs):
    """How far the first lives of each race get within their first 25 play hours: which stage, by whom, how fast and how many die."""
    def share(ls, ok): return sum(map(ok, ls)) / len(ls) if ls else None
    cols = [(f'Stage {s}', lambda ls, s=s: share(ls, lambda l: l['MaxStage'] >= s), 'share') for s in (2, 3, 4)]
    cols += [('Median h to Stage 2', lambda ls: med([l['StageHours'][2] for l in ls if l['MaxStage'] >= 2]), 'h'), ('Died', lambda ls: share(ls, has_died), 'share')]
    cols += [(f'Stage 2: {p}', lambda ls, p=p: share([l for l in ls if l['Personality'] == p], lambda l: l['MaxStage'] >= 2), 'share') for p in PERSONALITIES]
    lines = ['# First lives, race by race', '', 'The same bots start their first life once as each race and stop when it ends or after 25 play hours. Median across seeds with its 90% range (5th to 95th percentile). "Died" is the share of lives that ended in a death within those hours.', '', '| Race | Seeds | Lives | ' + ' | '.join(c[0] for c in cols) + ' |', '|---' * (len(cols) + 3) + '|']; out = {}
    for rc, d in dirs.items():
        runs = {k: r['lives'] for k, r in load(d).items()}; n = sum(map(len, runs.values()))
        if any(l['RaceId'] != rc or l['LifeIndex'] != 1 for ls in runs.values() for l in ls): sys.exit(f'{d} is not a first-life batch of {rc}')
        cells = []; out[rc] = {'seeds': len(runs), 'lives': n}
        for name, f, unit in cols:
            who = name.split(': ')[1] if ': ' in name else None
            behind = sum(sum(1 for l in ls if (who is None or l['Personality'] == who) and (unit != 'h' or l['MaxStage'] >= 2)) for ls in runs.values())
            if behind < MIN_LIVES: cells.append(f'too few lives ({behind})'); out[rc][name] = 'too few lives'; continue
            md, lo, hi, _ = spread([f(ls) for ls in runs.values()]); show = (lambda x: f'{100 * x:.1f}%') if unit == 'share' else (lambda x: f'{x:.1f}')
            cells.append(f'{show(md)} [{show(lo)} to {show(hi)}]'); out[rc][name] = {'median': md, 'p5': lo, 'p95': hi}
        lines.append(f'| {rc} | {len(runs)} | {n} | ' + ' | '.join(cells) + ' |')
    return '\n'.join(lines) + '\n', out

def main():
    ap = argparse.ArgumentParser(); sp = ap.add_subparsers(dest='cmd', required=True)
    r = sp.add_parser('run'); r.add_argument('--dll', required=True); r.add_argument('--data', required=True); r.add_argument('--out', required=True); r.add_argument('--seeds', default='1-20'); r.add_argument('--bots', type=int, default=1000); r.add_argument('--days', type=int, default=90); r.add_argument('--first-race', help="diagnostic: every soul's first life is this race"); r.add_argument('--personality', help='diagnostic: every bot has this personality'); r.add_argument('--first-life-hours', type=float, help='diagnostic: stop each bot when its first life ends or reaches this many play hours')
    q = sp.add_parser('parity'); q.add_argument('--race', action='append', required=True, help='race=<first-life batch dir>, once per race'); q.add_argument('--hours', type=int, default=12, choices=HOUR_MARKS); q.add_argument('--out', required=True)
    f = sp.add_parser('first'); f.add_argument('--race', action='append', required=True, help='race=<first-life batch dir>, once per race'); f.add_argument('--out', required=True)
    p = sp.add_parser('report'); p.add_argument('--dir', required=True); p.add_argument('--label', required=True); p.add_argument('--out', required=True)
    c = sp.add_parser('compare'); c.add_argument('--old', required=True); c.add_argument('--new', required=True); c.add_argument('--old-label', required=True); c.add_argument('--new-label', required=True); c.add_argument('--out', required=True)
    a = ap.parse_args()
    if a.cmd == 'run': run(a)
    elif a.cmd == 'parity':
        md, js = parity_md(dict(x.split('=', 1) for x in a.race), a.hours); open(a.out + '.md', 'w').write(md); json.dump(js, open(a.out + '.json', 'w'), indent=1)
    elif a.cmd == 'first':
        md, js = first_md(dict(x.split('=', 1) for x in a.race)); open(a.out + '.md', 'w').write(md); json.dump(js, open(a.out + '.json', 'w'), indent=1)
    elif a.cmd == 'report':
        per, tot = collect(a.dir); seeds = sorted(per)
        md, js = report_md(per, tot, a.label, seeds); open(a.out + '.md', 'w').write(md); json.dump({'label': a.label, 'seeds': seeds, 'lives': tot, 'metrics': js}, open(a.out + '.json', 'w'), indent=1)
    else:
        po, to = collect(a.old); pn, tn = collect(a.new); seeds = sorted(set(po) & set(pn))
        po = {s: po[s] for s in seeds}; pn = {s: pn[s] for s in seeds}
        md, js = compare_md(po, to, pn, tn, a.old_label, a.new_label, seeds); open(a.out + '.md', 'w').write(md); json.dump({'old': a.old_label, 'new': a.new_label, 'seeds': seeds, 'metrics': js}, open(a.out + '.json', 'w'), indent=1)
if __name__ == "__main__": main()
