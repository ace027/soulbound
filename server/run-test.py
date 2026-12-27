#!/usr/bin/env python3
"""Runs region servers with their bots and writes the timing report (server load test plan).

  python3 server/run-test.py --crowds normal,battle,dusk --seeds 1-5 --out reports/region-server
  python3 server/run-test.py --crowds dusk --gen0size default,400000 --out reports/region-server-memory

The memory setting is DOTNET_GCgen0size, how much new memory (hexadecimal bytes) may pile up before a clean-up. 400000 is 4 MB.

The server gets processor cores 0 and 1, the bots 2 and 3, so runs go one after another. A run takes warm-up + measured time + about 20 s.
If other users of the machine took over 1% of the processor time in any run, the crowd's whole set is run again, up to three times. Every attempt is reported.
Arguments this script doesn't know go to the server, such as --nearby, --saving, --ground and --squads.
"""
import argparse, json, os, statistics, subprocess, sys, tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SERVER, BOTS = "server/region-server", "server/bots"
MOST_OTHERS, MOST_SETS = 0.01, 3


def numbers(text):
    out = []
    for part in text.split(","):
        a, _, b = part.partition("-")
        out += range(int(a), int(b or a) + 1)
    return out


def dll(project, name):
    return os.path.join(ROOT, project, "bin/Release/net10.0", name + ".dll")


def run(crowd, seed, gen0, a, extra):
    folder = tempfile.mkdtemp(prefix="region-")
    s_out, b_out = os.path.join(folder, "server.json"), os.path.join(folder, "bots.json")
    env = dict(os.environ)
    env.pop("DOTNET_GCgen0size", None)
    if gen0 != "default":
        env["DOTNET_GCgen0size"] = gen0
    same = ["--crowd", crowd, "--players", str(a.players), "--seed", str(seed), "--port", str(a.port)]
    server = subprocess.Popen(["taskset", "-c", "0,1", "dotnet", dll(SERVER, "Soulbound.RegionServer"), *same, "--skills", str(a.skills), "--warmup", str(a.warmup), "--seconds", str(a.seconds), "--out", s_out, *extra], cwd=ROOT, env=env, stdout=subprocess.DEVNULL)
    bots = subprocess.Popen(["taskset", "-c", "2,3", "dotnet", dll(BOTS, "Soulbound.Bots"), *same, "--delay", str(a.delay), "--jitter", str(a.jitter), "--loss", str(a.loss), "--out", b_out], cwd=ROOT, stdout=subprocess.DEVNULL)
    try:
        limit = a.warmup + a.seconds + 300
        codes = server.wait(limit), bots.wait(60)
    finally:
        for p in (server, bots):
            if p.poll() is None:
                p.kill()
    if not (os.path.exists(s_out) and os.path.exists(b_out)):
        sys.exit(f"{crowd}, seed {seed}: no result (server ended with {codes[0]}, bots with {codes[1]})")
    result = json.load(open(s_out))
    result["bots"] = json.load(open(b_out))
    return result


def correct(r):
    c, b = r["correct"], r["bots"]
    return c["replayMatches"] and c["recountDifferences"] == 0 and b["forgotten"] == 0 and b["problems"] == 0 and b["unfinished"] == 0


def med(runs, of):
    return statistics.median(of(r) for r in runs)


def both(runs, of, form):
    return f"{form.format(med(runs, of))} ({form.format(max(of(r) for r in runs))})"


def world_section(kept, name):
    """World changes and the ways squads looked for, when the ground can change (--ground settlements)."""
    if not all(r.get("ground") for s in kept for r in s["runs"]):
        return []
    lines = ["", "## World changes and squad ways", "",
             "The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.", "",
             "| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |", "|---|---|---|---|---|---|---|---|---|---|"]
    for s in kept:
        r = s["runs"]
        rate = lambda k: med(r, lambda x: x["ground"][k] / x["ground"]["updates"] * 20)
        short = med(r, lambda x: x["ground"]["searchesThatStoppedShort"] / max(1, x["ground"]["searches"]))
        lines.append(f"| {name(s)} | {r[0]['ground']['pieces']:,} | {rate('piecesChanged'):.0f} | {rate('groundChanged'):.1f} | {rate('searches'):.2f} | {short:.0%} | {both(r, lambda x: x['ground']['pointsPerSearch'], '{:,.0f}')} | {both(r, lambda x: x['ground']['mostPointsInAnUpdate'], '{:,.0f}')} | {both(r, lambda x: x['ground']['longestWaitUpdates'] * 50, '{:.0f} ms')} |")
    return lines


def report(sets, a, extra):
    m = lambda r: r["measured"]
    first = sets[0]["runs"][0]
    parts = first["parts"]
    lines = [
        "# Region server timing", "",
        f"One region, updated 20 times a second in real time, with {first['skills']:,} skills. Bots play over a local network connection with {a.delay} ms delay each way, give or take {a.jitter} ms, and {a.loss}% of packets lost each way.",
        f"{len(sets[0]['runs'])} seed{'s' if len(sets[0]['runs']) > 1 else ''} per row, {a.warmup} s of warm-up and {a.seconds} s measured ({a.seconds * 20:,} updates). Numbers are the median run, with the worst run in brackets. Processor: {first['processor']}, two cores for the server and two for the bots.", "",
        f"Parts: ground `{parts['ground']}`, nearby updates `{parts['nearby']}`, saving `{parts['saving']}`." + (" Every squad keeps marching, which is a stress test beyond the plan's crowds." if first.get("squadsMarch") else "") + (" `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet." if "none" in parts.values() or parts["ground"] == "field" else ""), "",
        "## Against the plan's limits", "",
        "| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |",
        "|---|---|---|---|---|---|---|"]
    kept = [s for s in sets if s["kept"]]
    name = lambda s: f"{s['crowd']}, {s['runs'][0]['players']} players | {s['gen0size']}"
    for s in kept:
        r = s["runs"]
        lines.append(f"| {name(s)} | {both(r, lambda x: m(x)['updateMs']['p99'], '{:.1f} ms')} | {both(r, lambda x: m(x)['updateMs']['worst'], '{:.1f} ms')} | {both(r, lambda x: m(x)['answerMs']['p99'], '{:.0f} ms')} | {both(r, lambda x: m(x)['kilobytesPerPlayerPerSecond']['mean'], '{:.1f} kB')} | {'yes' if all(map(correct, r)) else 'NO'} |")
    lines += ["", "Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result.", "",
              "## Processor and memory for one region", "", "| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |", "|---|---|---|---|---|---|---|---|"]
    for s in kept:
        r = s["runs"]
        lines.append(f"| {name(s)} | {both(r, lambda x: m(x)['updateMs']['median'], '{:.1f} ms')} | {both(r, lambda x: m(x)['coresUsed'], '{:.2f}')} | {both(r, lambda x: m(x)['workingSetMb'], '{:.0f} MB')} | {both(r, lambda x: m(x)['memory']['allocatedMbPerSecond'], '{:.2f} MB')} | {', '.join(str(int(med(r, lambda x: m(x)['memory']['collections'][g] - (m(x)['memory']['collections'][g + 1] if g < 2 else 0)))) for g in range(3))} | {both(r, lambda x: m(x)['memory']['pauseMs'], '{:.0f} ms')} |")
    lines += ["", "Medium and full clean-ups are counted once each.", "", "## Where the time goes", "", "99% of updates spend at most this many milliseconds in each part (median run).", "",
              "| Crowd | Memory setting | " + " | ".join(m(first)["stepMs"]) + " |", "|---" * (2 + len(m(first)["stepMs"])) + "|"]
    for s in kept:
        lines.append(f"| {name(s)} | " + " | ".join(f"{med(s['runs'], lambda x: m(x)['stepMs'][k]['p99']):.2f}" for k in m(first)["stepMs"]) + " |")
    lines += ["", "## The slowest update of every run", "", "| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |", "|---|---|---|---|---|---|---|"]
    for s in kept:
        for r in s["runs"]:
            w = m(r)["slowest"][0]
            part = max(w["steps"], key=w["steps"].get)
            lines.append(f"| {name(s)} | {r['seed']} | {w['milliseconds']:.1f} ms | {part}, {w['steps'][part]:.1f} ms | {w['memoryCleanupMs']:.1f} ms | {m(r)['updatesOver25Ms']} |")
    lines += ["", "## The load that was played", "", "Per second, median run, with the plan's number in brackets.", "", "| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |", "|---|---|---|---|---|---|---|---|---|"]
    for s in kept:
        r, p = s["runs"], s["runs"][0]["planned"]
        rate = lambda k: med(r, lambda x: m(x)["perSecond"][k])
        changes = 3 * p["playerHitsPerSecond"] + 2 * (p["squadHitsPerSecond"] + p["creatureHitsPerSecond"])
        lines.append(f"| {name(s)} | {rate('playerHits'):,.0f} ({p['playerHitsPerSecond']:,.0f}) | {rate('squadHits'):.0f} ({p['squadHitsPerSecond']:.0f}) | {rate('creatureHits'):.0f} ({p['creatureHitsPerSecond']:.0f}) | {rate('statChanges'):,.0f} ({changes:,.0f}) | {rate('worldChangeActions'):.0f} ({p['worldChangesPerSecond']}) | {rate('falls'):.0f} | {rate('permanentGains'):.1f} |")
    if all("gainsPerMinute" in m(r) for s in kept for r in s["runs"]):
        lines += ["", "## Permanent gains to save", "", "Per second in the first and in the last measured minute, median run.", "", "| Crowd | Memory setting | " + " | ".join(m(first)["gainsPerMinute"]) + " |", "|---" * (2 + len(m(first)["gainsPerMinute"])) + "|"]
        for s in kept:
            lines.append(f"| {name(s)} | " + " | ".join(" to ".join(f"{med(s['runs'], lambda x: m(x)['gainsPerMinute'][k][i]) / length:.1f}" for i, length in ((0, min(60, a.seconds)), (-1, (a.seconds - 1) % 60 + 1))) for k in m(first)["gainsPerMinute"]) + " |")
    if all(r["bots"].get("view") for s in kept for r in s["runs"]):
        lines += ["", "## What players see around them", "", "A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.", "",
                  "| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |", "|---|---|---|---|---|---|---|"]
        v = lambda r: r["bots"]["view"]
        for s in kept:
            r = s["runs"]
            lines.append(f"| {name(s)} | {med(r, lambda x: v(x)['fightersInView']):.0f} | {med(r, lambda x: v(x)['hitsPerSecond']):.0f} | {med(r, lambda x: v(x)['updatesSeenShare']):.1%} | {min(v(x)['leastUpdatesSeenShare'] for x in r):.1%} | {both(r, lambda x: v(x)['longestStepMs'], '{:.0f} ms')} |")
    lines += world_section(kept, name)
    lines += ["", "## Every attempt", "", "| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |", "|---|---|---|---|---|---|"]
    for s in sets:
        lines.append(f"| {name(s)} | {s['attempt']} | {max(m(r)['othersShare'] for r in s['runs']):.2%} | {max(r['bots']['latestTurnMs'] for r in s['runs']):.0f} ms | {'yes' if s['kept'] else 'no, disturbed'} |")
    lines += ["", "A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too."]
    for s in {(x["crowd"], x["gen0size"]) for x in sets} - {(x["crowd"], x["gen0size"]) for x in kept}:
        lines.append(f"\n**{s[0]} with memory setting {s[1]}: not measured.** All {MOST_SETS} sets were disturbed.")
    return "\n".join(lines) + "\n"


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--crowds", default="normal,battle,dusk")
    p.add_argument("--seeds", default="1-5")
    p.add_argument("--players", type=int, default=0, help="only for dusk: how many players, to look for the limit")
    p.add_argument("--gen0size", default="400000", help="values of DOTNET_GCgen0size to compare, in hexadecimal bytes; \"default\" leaves it to .NET")
    p.add_argument("--skills", type=int, default=1000)
    p.add_argument("--warmup", type=int, default=60)
    p.add_argument("--seconds", type=int, default=300)
    p.add_argument("--delay", type=float, default=40)
    p.add_argument("--jitter", type=float, default=10)
    p.add_argument("--loss", type=float, default=1)
    p.add_argument("--port", type=int, default=47000)
    p.add_argument("--out", required=True, help="writes this name with .md and .json")
    a, extra = p.parse_known_args()
    if os.cpu_count() < 4:
        sys.exit("this needs four processor cores: two for the server and two for the bots")
    for project in (SERVER, BOTS):
        subprocess.run(["dotnet", "build", "-c", "Release", project, "-v", "q", "--nologo"], cwd=ROOT, check=True, stdout=subprocess.DEVNULL)

    sets = []
    for crowd in a.crowds.split(","):
        settings = a.gen0size.split(",")
        for attempt in range(1, MOST_SETS + 1):
            now = {g: [] for g in settings}
            for seed in numbers(a.seeds):
                for g in settings:   # settings take turns, so a slow spell on the machine hits both
                    r = run(crowd, seed, g, a, extra)
                    now[g].append(r)
                    m = r["measured"]
                    print(f"{crowd}, set {attempt}, seed {seed}, gen0size {g}: 99% {m['updateMs']['p99']:.2f} ms, slowest {m['updateMs']['worst']:.2f} ms, results {m['answerMs']['p99']:.0f} ms, {m['coresUsed']:.2f} cores, others {m['othersShare']:.2%}, {'correct' if correct(r) else 'NOT CORRECT'}", flush=True)
            fine = all(r["measured"]["othersShare"] <= MOST_OTHERS for rs in now.values() for r in rs)
            sets += [{"crowd": crowd, "gen0size": g, "attempt": attempt, "kept": fine, "runs": rs} for g, rs in now.items()]
            json.dump({"arguments": vars(a), "sets": sets}, open(a.out + ".json", "w"), indent=1)
            if fine:
                break
    open(a.out + ".md", "w").write(report(sets, a, extra))
    return 0 if all(correct(r) for s in sets for r in s["runs"]) else 2


if __name__ == "__main__":
    sys.exit(main())
