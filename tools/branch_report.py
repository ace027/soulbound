#!/usr/bin/env python3
"""Paired branch report: what a change to one race's evolution conditions did to that race's own lives.

  python3 tools/branch_report.py --data <data dir> --arm "label=race=<old dir>=<new dir>" [--arm ...] --out reports/<name>

Each arm is a pair of batches made by tools/batch.py on the same seeds. For the named race it compares, seed by seed,
which Stage 2 branch lives took and how far each personality got. Same rules as tools/batch.py: median across seeds,
90% range, "no clear effect" when the range of the difference touches zero, "too few lives" under 100 lives."""
import argparse, json, os
from batch import load, spread, med, PERSONALITIES, MIN_LIVES

def stage2_branches(data):
    """form id -> the Stage 2 form its line passed through (None where lines have merged)."""
    out = {}
    for race in json.load(open(os.path.join(data, 'races.json')))['races']:
        line = {}
        for f in sorted(race['forms'], key=lambda f: f['stage']):
            ids = {f['id']} if f['stage'] == 2 else {line.get(p) for p in f['from']}
            line[f['id']] = ids.pop() if len(ids) == 1 else None
        out[race['id']] = line
    return out

def metrics(rep, race, line):
    lives = [l for l in rep['lives'] if l['RaceId'] == race]; m = {}
    def share(name, ls, test): m[name] = (sum(1 for l in ls if test(l)) / len(ls) if ls else None, len(ls))
    for s in (2, 3, 4): share(f'reached Stage {s}', lives, lambda l: l['MaxStage'] >= s)
    for b in dict.fromkeys(v for v in line.values() if v): share(f'took {b}', lives, lambda l: line.get(l['FinalForm']) == b)
    aimed = [l for l in lives if l['TargetBranch']]
    for b in dict.fromkeys(l for l in line.values() if l):
        share(f'aimed for {b} at birth and took it', [l for l in aimed if l['TargetBranch'] == b], lambda l: line.get(l['FinalForm']) == b)
    for p in PERSONALITIES + ['social']:
        ls = [l for l in lives if l['Personality'] == p]
        for s in (2, 3, 4): share(f'{p}: reached Stage {s}', ls, lambda l: l['MaxStage'] >= s)
        hours = [l['StageHours'][2] for l in ls if l['MaxStage'] >= 2]
        m[f'{p}: median h to Stage 2'] = (med(hours), len(hours))
    return m

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--data', required=True); ap.add_argument('--arm', action='append', required=True); ap.add_argument('--out', required=True)
    a = ap.parse_args(); lines = stage2_branches(a.data); out = {}
    md = ['# Branch effects, one change at a time', '', 'Each table changes only the condition named in its heading and compares the same seeds with and without it. Values are medians across seeds with the 90% range (5th to 95th percentile). A share is a share of lives of that race. An effect is called real only when the 90% range of the seed-by-seed difference does not cross zero.', '']
    for arm in a.arm:
        label, race, od, nd = arm.split('='); old, new = load(od), load(nd); seeds = sorted(set(old) & set(new)); out[label] = {}
        mo = {s: metrics(old[s], race, lines[race]) for s in seeds}; mn = {s: metrics(new[s], race, lines[race]) for s in seeds}
        md += [f'## {label}', '', f'{race.capitalize()} lives only, {len(seeds)} seeds.', '', '| Metric | Before | After | Difference | Lives (before / after) | Verdict |', '|---|---|---|---|---|---|']
        for k in mo[seeds[0]]:
            no, nn = sum(mo[s][k][1] for s in seeds), sum(mn[s][k][1] for s in seeds)
            if no == nn == 0: continue
            if min(no, nn) < MIN_LIVES: md.append(f'| {k} | | | | {no} / {nn} | too few lives |'); out[label][k] = 'too few lives'; continue
            hours = ' h ' in k
            f = (lambda x: f'{x:.1f}') if hours else (lambda x: f'{100 * x:.1f}%')
            g = (lambda x: f'{x:+.1f}') if hours else (lambda x: f'{100 * x:+.1f}')
            b, c = spread([mo[s][k][0] for s in seeds]), spread([mn[s][k][0] for s in seeds])
            diff = spread([mn[s][k][0] - mo[s][k][0] for s in seeds if mo[s][k][0] is not None and mn[s][k][0] is not None])
            v = 'too few paired seeds' if diff[3] < 10 else 'real increase' if diff[1] > 0 else 'real decrease' if diff[2] < 0 else 'no clear effect'
            cell = lambda x, f: f'{f(x[0])} [{f(x[1])} to {f(x[2])}]' if x[3] else '–'
            md.append(f'| {k} | {cell(b, f)} | {cell(c, f)} | {cell(diff, g)} | {no} / {nn} | {v} |'); out[label][k] = {'old': b, 'new': c, 'diff': diff, 'verdict': v}
        md.append('')
    md.append('Differences in shares are in percentage points; differences in hours are in hours.')
    open(a.out + '.md', 'w').write('\n'.join(md) + '\n'); json.dump(out, open(a.out + '.json', 'w'), indent=1)
if __name__ == "__main__": main()
