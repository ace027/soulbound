#!/usr/bin/env python3
"""The crash test and the whole-world test of the server load test plan.

  python3 server/run-save-test.py crash --seeds 1-5 --out reports/saving-crash
  python3 server/run-save-test.py world --seeds 1-5 --out reports/saving-world

crash: a full battle in which players evolve. The server is killed in the middle and started again at once. The runs take turns between four crashes:
only the server; the server and PostgreSQL together; the server while every save takes over 100 ms; and PostgreSQL first, the server 7 seconds later.
world: nine region servers and 400 players who walk to and fro over the borders.
The servers and PostgreSQL share processor cores 0 and 1, the bots 2 and 3. Both tests use the stress load of permanent gains.
"""
import argparse, importlib, json, os, random, shutil, statistics, subprocess, sys, tempfile, time

from database import Postgres
base = importlib.import_module("run-test")

REGIONS = 9
CRASHES = ["server", "server and database", "server, slow database", "database, server 7 s later"]


def start_server(a, db, folder, name, *more, seed, cores="0,1"):
    out = os.path.join(folder, name + ".json")
    p = subprocess.Popen(["taskset", "-c", cores, "dotnet", base.dll(base.SERVER, "Soulbound.RegionServer"), "--seed", str(seed), "--port", str(a.port), "--nearby", a.nearby, "--saving", "postgres", "--database", db.where, "--log", os.path.join(folder, name + ".bin"), "--out", out, *more],
                         cwd=base.ROOT, env=base.environment(a.gen0size), stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True)
    return p, out


def start_bots(a, folder, crowd, seed, patience, warmup=0):
    out = os.path.join(folder, "bots.json")
    return subprocess.Popen(["taskset", "-c", "2,3", "dotnet", base.dll(base.BOTS, "Soulbound.Bots"), "--crowd", crowd, "--seed", str(seed), "--port", str(a.port), "--patience", str(patience), "--warmup", str(warmup), "--out", out], cwd=base.ROOT, stdout=subprocess.DEVNULL), out


def until(server, word):
    while (line := server.stdout.readline()) and line != word + "\n":
        pass
    if not line:
        sys.exit(f"a server ended with {server.wait()} before it {word}")


def go_on(server):
    server.stdin.write("\n")
    server.stdin.flush()


def stop(*programs):
    for p in programs:
        if p and p.poll() is None:
            p.kill()


def crash(a, seed, kind):
    folder = tempfile.mkdtemp(prefix="crash-")
    db = Postgres("0,1", 100 if kind == CRASHES[2] else a.disk_ms)
    first = second = bots = None
    crowd = ["--crowd", "battle", "--start", "near-evolution", "--warmup", "0"]
    try:
        first, _ = start_server(a, db, folder, "first", *crowd, "--seconds", "600", seed=seed)
        bots, b_out = start_bots(a, folder, "battle", seed, 90)
        until(first, "started")
        time.sleep(a.seconds + random.Random(seed).random() * 5)   # somewhere in the middle of an update, a save or a wait
        if kind == CRASHES[3]:
            db.kill()
            time.sleep(7)
        killed = time.monotonic()
        first.kill()
        if kind == CRASHES[1]:
            db.kill()
        first.wait()
        if kind in (CRASHES[1], CRASHES[3]):
            db.start()
        recovered = os.path.join(folder, "recovered.json")
        second, s_out = start_server(a, db, folder, "second", *crowd, "--seconds", str(a.seconds), "--recovered", recovered, seed=seed)
        codes = second.wait(a.seconds + 120), bots.wait(120)
        if not (os.path.exists(s_out) and os.path.exists(b_out)):
            sys.exit(f"crash, seed {seed}: no result (server ended with {codes[0]}, bots with {codes[1]})")
        server, b = json.load(open(s_out)), json.load(open(b_out))
        back = {p["id"]: p for p in json.load(open(recovered))}
        before = b["shownBeforeRestart"]
        lost = base.shown_but_not_saved(before, back, exact=False)
        # At the end, everyone must have exactly what came back and what they were shown since: nothing earned twice, skipped or lost.
        known = [{"level": max(s["level"], back[i]["level"]), "stage": max(s["stage"], back[i]["stage"]), "deaths": max(s["deaths"], back[i]["deaths"]), "skills": sorted({*s["skills"], *back[i]["skills"]})} for i, s in enumerate(b["shown"])]
        lost += base.shown_but_not_saved(known, base.show_saved(db, folder), exact=True)
        c = server["correct"]
        return {
            "seed": seed, "killed": kind, "backAfterSeconds": b["restartedAt"] / 1e9 - killed, "playersBack": b["restarted"], "players": server["players"],
            # One more update than any bot had heard of may have been played, and one was perhaps under way.
            "undoneSeconds": (b["lastUpdateBeforeRestart"] + 3 - min(p["played"] for p in back.values())) / 20,
            "shownBefore": {"levels": sum(s["level"] > 0 for s in before), "skills": sum(len(s["skills"]) for s in before), "evolutions": sum(s["stage"] > 1 for s in before), "deaths": sum(s["deaths"] for s in before)},
            "savedButNotYetShown": sum(len(set(back[i]["skills"]) - set(s["skills"])) for i, s in enumerate(before)),
            "lost": len(lost), "firstLost": lost[:5], "correct": c["replayMatches"] and c["recountDifferences"] == 0 and b["problems"] == 0 and b["forgotten"] == 0 and b["unfinished"] == 0,
            "botProblems": b["firstProblems"], "forgotten": b["forgotten"], "processor": server["processor"],
        }
    finally:
        stop(first, second, bots)
        db.close()
        shutil.rmtree(folder, ignore_errors=True)


def world(a, seed):
    folder = tempfile.mkdtemp(prefix="world-")
    db = Postgres("0,1", a.disk_ms)
    servers, bots = [], None
    try:
        for r in range(REGIONS):
            servers.append(start_server(a, db, folder, f"region{r}", "--crowd", "world", "--region", str(r), "--together", "yes", "--warmup", str(a.warmup), "--seconds", str(a.seconds), seed=seed))
        bots, b_out = start_bots(a, folder, "world", seed, 3, a.warmup)
        for p, _ in servers:
            until(p, "ready")
        for p, _ in servers:
            go_on(p)
        started, watch = time.monotonic(), base.CpuWatch(db)
        for p, _ in servers:
            until(p, "played")
        for p, _ in servers:
            go_on(p)
        for p, _ in servers:
            p.wait(a.warmup + a.seconds + 120)
        bots.wait(60)
        if not all(os.path.exists(o) for _, o in servers) or not os.path.exists(b_out):
            sys.exit(f"world, seed {seed}: no result (servers ended with {[p.returncode for p, _ in servers]})")
        rs, b = [json.load(open(o)) for _, o in servers], json.load(open(b_out))
        saved = base.show_saved(db, folder)
        wrong = base.shown_but_not_saved(b["shown"], saved, exact=True)
        wrong += [f"player {i} crossed {saved[i]['crossings']} borders but was shown {n}" for i, n in enumerate(b["crossings"]) if saved[i]["crossings"] != n]
        here = sum(r["playersHere"] for r in rs)
        if here != len(saved):
            wrong.append(f"{here} players stand in the nine regions, but there are {len(saved)}")
        m = [r["measured"] for r in rs]
        return {
            "seed": seed, "players": len(saved), "crossings": sum(x["crossings"] for x in m), "crossingsOver250Ms": sum(x["crossingsOver250Ms"] for x in m),
            "crossingMs": {"median": statistics.median(x["crossingMs"]["median"] for x in m), "p99": max(x["crossingMs"]["p99"] for x in m), "worst": max(x["crossingMs"]["worst"] for x in m)}, "seenCrossingMs": b["seenCrossingMs"],
            "updateMs": {k: max(x["updateMs"][k] for x in m) for k in ("p99", "worst")}, "answerP99Ms": max(x["answerMs"]["p99"] for x in m),
            "serverCores": sum(x["coresUsed"] for x in m), "databaseCores": watch.cores(a.warmup, a.seconds, started), "workingSetMb": sum(x["workingSetMb"] for x in m), "databaseLogKilobytesPerSecond": rs[0]["saving"]["databaseLogKilobytesPerSecond"],
            "kilobytesPerPlayerPerSecond": sum(x["kilobytesPerSecond"] for x in m) / len(saved), "gains": b["gains"], "othersShare": max(x["othersShare"] for x in m), "seconds": a.seconds,
            "wrong": len(wrong), "firstWrong": wrong[:5], "correct": all(r["correct"]["replayMatches"] and r["correct"]["recountDifferences"] == 0 for r in rs) and b["problems"] == 0 and b["forgotten"] == 0 and b["unfinished"] == 0,
            "botProblems": b["firstProblems"], "forgotten": b["forgotten"], "processor": rs[0]["processor"],
        }
    finally:
        stop(bots, *[p for p, _ in servers])
        db.close()
        shutil.rmtree(folder, ignore_errors=True)


def crash_report(runs, a):
    yes = lambda b: "yes" if b else "NO"
    lines = ["# Killing the server in a full battle", "",
             f"145 players with 1,000 skills, all close to their first evolution, on the stress load. After {a.seconds:g} to {a.seconds + 5:g} seconds the server is killed and started again at once. {a.disk_ms:g} ms is added to every wait for the database's disk, and 100 ms with the slow database. Processor: {runs[0]['processor']}.", "",
             "| Seed | Killed | Back after (limit 60 s) | Players back | Most play undone for anyone (limit 10 s) | Shown before: evolutions, skills, deaths | Shown but lost | Correct afterwards |", "|---|---|---|---|---|---|---|---|"]
    for r in runs:
        s = r["shownBefore"]
        lines.append(f"| {r['seed']} | {r['killed']} | {r['backAfterSeconds']:.1f} s | {r['playersBack']} of {r['players']} | {r['undoneSeconds']:.1f} s | {s['evolutions']}, {s['skills']:,}, {s['deaths']} | {r['lost']} | {yes(r['correct'])} |")
    lines += ["", "Back after is the time from killing the server until every player had an update from the new one. Play undone covers health, Will, place, and XP, affinity and mastery towards the next gain. Shown but lost counts every difference between what the bots had been shown and what the new server loaded, and also checks that at the end everyone has exactly what came back plus what they were shown since. "
              "Correct afterwards means that the new server's log replays and adds up, that nothing was shown twice and that every later action got one result."]
    return "\n".join(lines) + "\n"


def world_report(runs, a):
    yes = lambda b: "yes" if b else "NO"
    both = lambda of, form: f"{form.format(statistics.median(map(of, runs)))} ({form.format(max(map(of, runs)))})"
    lines = ["# Nine regions and 400 players who keep crossing borders", "",
             f"{len(runs)} seeds, {a.warmup} s of warm-up and {a.seconds} s measured. Median run, with the worst run in brackets. The nine servers and PostgreSQL share two processor cores, the bots have two others. {a.disk_ms:g} ms is added to every wait for the database's disk. Processor: {runs[0]['processor']}.", "",
             "| What | Result | Limit |", "|---|---|---|",
             f"| Crossings a minute | {both(lambda r: r['crossings'] * 60 / r['seconds'], '{:,.0f}')} | |",
             f"| A crossing, 99% within (slowest region) | {both(lambda r: r['crossingMs']['p99'], '{:.0f} ms')} | 250 ms |",
             f"| The slowest crossing | {both(lambda r: r['crossingMs']['worst'], '{:.0f} ms')} | 250 ms |",
             f"| Crossings over 250 ms, all runs | {sum(r['crossingsOver250Ms'] for r in runs)} of {sum(r['crossings'] for r in runs):,} | 0 |",
             f"| Gap that players see, 99% within | {both(lambda r: r['seenCrossingMs']['p99'], '{:.0f} ms')} | |",
             f"| 99% of updates within (slowest region) | {both(lambda r: r['updateMs']['p99'], '{:.1f} ms')} | 25 ms |",
             f"| The slowest update | {both(lambda r: r['updateMs']['worst'], '{:.0f} ms')} | 100 ms |",
             f"| Cores used by nine servers | {both(lambda r: r['serverCores'], '{:.2f}')} | |",
             f"| Cores used by the database | {both(lambda r: r['databaseCores'], '{:.2f}')} | |",
             f"| Memory of nine servers | {both(lambda r: r['workingSetMb'], '{:,.0f} MB')} | |",
             f"| Database log a second | {both(lambda r: r['databaseLogKilobytesPerSecond'], '{:,.0f} kB')} | |",
             f"| Lost or doubled, all runs | {sum(r['wrong'] for r in runs)} | 0 |",
             f"| Correct in every run | {yes(all(r['correct'] for r in runs))} | |",
             f"| Most processor time others took | {max(r['othersShare'] for r in runs):.2%} | 1% |", "",
             "A crossing lasts from the end of the update in which a player reaches the border until the new server sends their first update. What a player sees also includes the network, up to 50 ms between two updates, and lost packets.", "",
             "Lost or doubled compares every player's levels, skills, evolutions, deaths and number of crossings in the database with what they were shown, and checks that everyone stands in exactly one region. "
             "Correct means that each region's log replays and adds up, also for everyone who left it, that nothing was shown twice and that every action got exactly one result, whichever region it reached."]
    return "\n".join(lines) + "\n"


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("test", choices=["crash", "world"])
    p.add_argument("--seeds", default="1-5")
    p.add_argument("--warmup", type=int, default=15, help="world only")
    p.add_argument("--seconds", type=int, help="crash: before the kill, and again after it (20). world: measured (60)")
    p.add_argument("--gen0size", default="400000")
    p.add_argument("--disk-ms", type=float, default=5)
    p.add_argument("--nearby", default="none", help="changes: players also hear what happens around them")
    p.add_argument("--port", type=int, default=27100)
    p.add_argument("--out", required=True, help="writes this name with .md and .json")
    a = p.parse_args()
    a.seconds = a.seconds or (20 if a.test == "crash" else 60)
    base.build()
    runs = []
    for i, seed in enumerate(base.numbers(a.seeds)):
        r = crash(a, seed, CRASHES[i % len(CRASHES)]) if a.test == "crash" else world(a, seed)
        runs.append(r)
        print(json.dumps({k: v for k, v in r.items() if k != "processor"}), flush=True)
        json.dump({"arguments": vars(a), "runs": runs}, open(a.out + ".json", "w"), indent=1)
    open(a.out + ".md", "w").write((crash_report if a.test == "crash" else world_report)(runs, a) + (f"\nPlayers were also told what happens around them (`--nearby {a.nearby}`), and every picture was checked.\n" if a.nearby != "none" else ""))
    return 0 if all(r["correct"] and not r.get("lost") and not r.get("wrong") for r in runs) else 2


if __name__ == "__main__":
    sys.exit(main())
