#!/usr/bin/env python3
"""The crash tests and the whole-world test of the server load test plan.

  python3 server/run-save-test.py crash --seeds 1-5 --out reports/saving-crash
  python3 server/run-save-test.py world --seeds 1-5 --out reports/saving-world
  python3 server/run-save-test.py world-crash --seeds 1-4 --out reports/joined-world-crash

crash: a full battle in which players evolve. The server is killed in the middle and started again at once. The runs take turns between four crashes:
only the server; the server and PostgreSQL together; the server while every save takes over 100 ms; and PostgreSQL first, the server 7 seconds later.
world: nine region servers and 400 players who walk to and fro over the borders.
world-crash: the same, but the server of the middle region is killed and started again while the other eight go on. In every second run PostgreSQL is killed with it.
The servers and PostgreSQL share processor cores 0 and 1, the bots 2 and 3. The first two use the stress load of permanent gains.
world-crash uses 10 times the simulator's rate, because the stress load saves nearly everyone all the time, and then a crash undoes few actions.
Players hear what happens around them and change settlements, unless --nearby none and --ground field turn that off.
"""
import argparse, importlib, json, os, random, shutil, statistics, subprocess, sys, tempfile, time

from database import Postgres
base = importlib.import_module("run-test")

REGIONS, MIDDLE = 9, 4
CRASHES = ["server", "server and database", "server, slow database", "database, server 7 s later"]


def start_server(a, db, folder, name, *more, seed, cores="0,1"):
    out = os.path.join(folder, name + ".json")
    p = subprocess.Popen(["taskset", "-c", cores, "dotnet", base.dll(base.SERVER, "Soulbound.RegionServer"), "--seed", str(seed), "--port", str(a.port), "--nearby", a.nearby, "--ground", a.ground, "--saving", "postgres", "--database", db.where, "--log", os.path.join(folder, name + ".bin"), "--out", out, *more],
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


def world_changes_lost(shown, back):
    """Compares the place each player had been shown before a crash with what the new server loaded. Returns every difference, and how many changes had been shown."""
    wrong, most = [], {}
    for player, s in enumerate(shown):
        if s is None:
            continue
        place = back.get(s["place"], {"first": 0, "trails": [None]})
        at = s["changes"] - place["first"]
        most[s["place"]] = max(most.get(s["place"], 0), s["changes"])
        # Before the first trail only the whole place was saved, so its count alone has to do.
        if at >= len(place["trails"]):
            wrong.append(f"player {player} was shown {s['changes']} changes of place {s['place']}, but only {place['first'] + len(place['trails']) - 1} came back")
        elif s["changes"] and at >= 0 and place["trails"][at] != s["trail"]:
            wrong.append(f"player {player} was shown other changes of place {s['place']} than came back")
    return wrong, sum(most.values())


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
        came_back = json.load(open(recovered))
        back = {p["id"]: p for p in came_back["players"]}
        before = b["shownBeforeRestart"]
        lost = base.shown_but_not_saved(before, back, exact=False)
        # At the end, everyone must have exactly what came back and what they were shown since: nothing earned twice, skipped or lost.
        known = [{"level": max(s["level"], back[i]["level"]), "stage": max(s["stage"], back[i]["stage"]), "deaths": max(s["deaths"], back[i]["deaths"]), "skills": sorted({*s["skills"], *back[i]["skills"]})} for i, s in enumerate(b["shown"])]
        lost += base.shown_but_not_saved(known, base.show_saved(db, folder), exact=True)
        places_lost, changes_shown = world_changes_lost(b["placeBeforeRestart"], {p["place"]: p for p in came_back["places"]})
        differ = base.places_that_differ(b, [server["places"]]) if server["places"] else []
        lost += places_lost + differ
        c = server["correct"]
        return {
            "seed": seed, "killed": kind, "backAfterSeconds": b["restartedAt"] / 1e9 - killed, "playersBack": b["restarted"], "players": server["players"],
            # One more update than any bot had heard of may have been played, and one was perhaps under way.
            "undoneSeconds": (b["lastUpdateBeforeRestart"] + 3 - min(p["played"] for p in back.values())) / 20,
            "shownBefore": {"levels": sum(s["level"] > 0 for s in before), "skills": sum(len(s["skills"]) for s in before), "evolutions": sum(s["stage"] > 1 for s in before), "deaths": sum(s["deaths"] for s in before)},
            "savedButNotYetShown": sum(len(set(back[i]["skills"]) - set(s["skills"])) for i, s in enumerate(before)),
            "worldChangesShownBefore": changes_shown, "placeMs": b["placeMs"],
            "lost": len(lost), "firstLost": lost[:5], "correct": c["savedPlacesMatch"] and c["replayMatches"] and c["recountDifferences"] == 0 and b["problems"] == 0 and b["forgotten"] == 0 and b["unfinished"] == 0,
            "botProblems": b["firstProblems"], "forgotten": b["forgotten"], "firstForgotten": b["firstForgotten"], "processor": server["processor"],
        }
    finally:
        stop(first, second, bots)
        db.close()
        shutil.rmtree(folder, ignore_errors=True)


def world(a, seed, kind=None):
    """kind: how the middle region's server is killed, or None if every server lives."""
    folder = tempfile.mkdtemp(prefix="world-")
    db = Postgres("0,1", a.disk_ms)
    servers, bots, killed = [], None, None
    crowd = ["--crowd", "world", "--together", "yes", "--gains", "simulator10" if kind else "earned"]
    try:
        for r in range(REGIONS):
            servers.append(start_server(a, db, folder, f"region{r}", *crowd, "--region", str(r), "--warmup", str(a.warmup), "--seconds", str(a.seconds), seed=seed))
        bots, b_out = start_bots(a, folder, "world", seed, 90 if kind else 3, a.warmup)
        for p, _ in servers:
            until(p, "ready")
        for p, _ in servers:
            go_on(p)
        started, watch = time.monotonic(), base.CpuWatch(db)
        recovered = os.path.join(folder, "recovered.json")
        if kind:
            time.sleep(a.warmup + a.seconds / 3 + random.Random(seed).random() * 5)
            killed = time.monotonic()
            servers[MIDDLE][0].kill()
            if kind == CRASHES[1]:
                db.kill()
            servers[MIDDLE][0].wait()
            if kind == CRASHES[1]:
                db.start()
            # It ends about a second before the others. Every server closes its borders three seconds before its end, so nobody is left between two regions.
            left = int(started + a.warmup + a.seconds - time.monotonic() - 2)
            servers[MIDDLE] = start_server(a, db, folder, "again", *crowd, "--region", str(MIDDLE), "--warmup", "0", "--seconds", str(left), "--recovered", recovered, seed=seed)
            until(servers[MIDDLE][0], "ready")
            go_on(servers[MIDDLE][0])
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
        after_crash = {}
        if kind:
            came_back = json.load(open(recovered))
            back = {p["id"]: p for p in came_back["players"]}
            # What the killed server had saved but not yet shown is never shown as a gain. The next server sends only new ones.
            shown = [s if i not in back else {"level": max(s["level"], back[i]["level"]), "stage": max(s["stage"], back[i]["stage"]), "deaths": max(s["deaths"], back[i]["deaths"]), "skills": sorted({*s["skills"], *back[i]["skills"]})} for i, s in enumerate(b["shown"])]
            here = {i: s for i, s in enumerate(b["shownBeforeRestart"]) if i in back}
            wrong = base.shown_but_not_saved([here.get(i) for i in range(len(saved))], back, exact=False)
            wrong += base.shown_but_not_saved([s if i in back else None for i, s in enumerate(shown)], saved, exact=True) + base.shown_but_not_saved([None if i in back else s for i, s in enumerate(shown)], saved, exact=False)
            lost, changes_shown = world_changes_lost(b["placeBeforeRestart"], {p["place"]: p for p in came_back["places"]})
            wrong += lost
            others = [r["measured"] for i, r in enumerate(rs) if i != MIDDLE]
            after_crash = {
                "killed": kind, "backAfterSeconds": b["restartedAt"] / 1e9 - killed, "playersBack": b["restarted"], "playersRecovered": len(back), "worldChangesShownBefore": changes_shown,
                "undoneSeconds": (b["lastUpdateBeforeRestart"] + 3 - min(p["played"] for p in back.values())) / 20,
                # Players whose confirmed actions the crash undid, and who went on in the same region or first crossed a border. The next server must know that numbers are missing.
                "wentOnHere": rs[MIDDLE]["measured"]["skipped"], "wentOnAcrossABorder": sum(m["skipped"] for m in others), "crossingsElsewhereOver250Ms": sum(m["crossingsOver250Ms"] for m in others),
            }
        else:
            wrong = base.shown_but_not_saved(b["shown"], saved, exact=True)
        wrong += [f"player {i} crossed {saved[i]['crossings']} borders but was shown {n}" for i, n in enumerate(b["crossings"]) if saved[i]["crossings"] != n]
        if all(r["places"] for r in rs):
            wrong += base.places_that_differ(b, [r["places"] for r in rs])
        here = sum(r["playersHere"] for r in rs)
        if here != len(saved):
            wrong.append(f"{here} players stand in the nine regions, but there are {len(saved)}")
        m = [r["measured"] for r in rs]
        return {
            "seed": seed, "players": len(saved), **after_crash, "crossings": sum(x["crossings"] for x in m), "crossingsOver250Ms": sum(x["crossingsOver250Ms"] for x in m),
            "crossingMs": {"median": statistics.median(x["crossingMs"]["median"] for x in m), "p99": max(x["crossingMs"]["p99"] for x in m), "worst": max(x["crossingMs"]["worst"] for x in m)}, "seenCrossingMs": b["seenCrossingMs"], "placeMs": b["placeMs"],
            "worldChanges": sum(p["changes"] for r in rs for p in r["places"] or []), "worldChangeMs": {k: max(x["worldChangeMs"][k] for x in m) for k in ("p99", "worst")}, "placeMakingMs": {k: max(x["placeMakingMs"][k] for x in m) for k in ("p99", "worst")},
            "updateMs": {k: max(x["updateMs"][k] for x in m) for k in ("p99", "worst")}, "answerP99Ms": max(x["answerMs"]["p99"] for x in m),
            "serverCores": sum(x["coresUsed"] for x in m), "databaseCores": watch.cores(a.warmup, a.seconds, started), "workingSetMb": sum(x["workingSetMb"] for x in m), "databaseLogKilobytesPerSecond": rs[0]["saving"]["databaseLogKilobytesPerSecond"],
            "kilobytesPerPlayerPerSecond": sum(x["kilobytesPerSecond"] for x in m) / len(saved), "gains": b["gains"], "othersShare": max(x["othersShare"] for x in m), "seconds": a.seconds,
            "wrong": len(wrong), "firstWrong": wrong[:5], "correct": all(r["correct"]["savedPlacesMatch"] and r["correct"]["replayMatches"] and r["correct"]["recountDifferences"] == 0 for r in rs) and b["problems"] == 0 and b["forgotten"] == 0 and b["unfinished"] == 0,
            "botProblems": b["firstProblems"], "forgotten": b["forgotten"], "firstForgotten": b["firstForgotten"], "processor": rs[0]["processor"],
        }
    finally:
        stop(bots, *[p for p, _ in servers])
        db.close()
        shutil.rmtree(folder, ignore_errors=True)


def seen(place, what):
    return f"{place[what]:,.0f} ms" if place else "-"


def crash_report(runs, a):
    yes = lambda b: "yes" if b else "NO"
    lines = ["# Killing the server in a full battle", "",
             f"145 players with 1,000 skills, all close to their first evolution, on the stress load. After {a.seconds:g} to {a.seconds + 5:g} seconds the server is killed and started again at once. {a.disk_ms:g} ms is added to every wait for the database's disk, and 100 ms with the slow database. Processor: {runs[0]['processor']}.", "",
             "| Seed | Killed | Back after (limit 60 s) | Players back | Most play undone for anyone (limit 10 s) | Shown before: evolutions, skills, deaths | World changes shown before | Whole place back, for the slowest player | Shown but lost | Correct afterwards |", "|---|---|---|---|---|---|---|---|---|---|"]
    for r in runs:
        s = r["shownBefore"]
        lines.append(f"| {r['seed']} | {r['killed']} | {r['backAfterSeconds']:.1f} s | {r['playersBack']} of {r['players']} | {r['undoneSeconds']:.1f} s | {s['evolutions']}, {s['skills']:,}, {s['deaths']} | {r['worldChangesShownBefore']:,} | {seen(r['placeMs'], 'worst')} | {r['lost']} | {yes(r['correct'])} |")
    lines += ["", "Back after is the time from killing the server until every player had an update from the new one. Play undone covers health, Will, place, and XP, affinity and mastery towards the next gain. Whole place back is the time from a player's first update from the new server until they had been sent their place as it is. Shown but lost counts every difference between what the bots had been shown and what the new server loaded, world changes included, and also checks that at the end everyone has exactly what came back plus what they were shown since. "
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
             *([f"| World changes a minute | {both(lambda r: r['worldChanges'] * 60 / (r['seconds'] + a.warmup), '{:,.0f}')} | |",
                f"| World changes sent, 99% within (slowest region) | {both(lambda r: r['worldChangeMs']['p99'], '{:.0f} ms')} | 100 ms |",
                f"| Whole place sent to who arrives, 99% within | {both(lambda r: r['placeMs']['p99'], '{:.0f} ms')} | |",
                f"| Size of a place, largest | {both(lambda r: r['placeMs']['mostKilobytes'], '{:.0f} kB')} | |",
                f"| Making it, slowest | {both(lambda r: r['placeMakingMs']['worst'], '{:.1f} ms')} | |"] if a.ground != "field" else []),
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


def world_crash_report(runs, a):
    yes = lambda b: "yes" if b else "NO"
    lines = ["# Killing one of nine region servers", "",
             f"400 players who keep crossing borders, with 10 times the simulator's rate of permanent gains, for {a.warmup + a.seconds} seconds. After about a third of the time the middle region's server is killed and started again at once, while the other eight go on. {a.disk_ms:g} ms is added to every wait for the database's disk. Processor: {runs[0]['processor']}.", "",
             "| Seed | Killed | Back after (limit 60 s) | Players back | Most play undone for anyone (limit 10 s) | Went on after undone actions: in the region, across a border | World changes shown before | Crossings between the others over 250 ms | Lost or doubled | Correct |", "|---|---|---|---|---|---|---|---|---|---|"]
    for r in runs:
        lines.append(f"| {r['seed']} | {r['killed']} | {r['backAfterSeconds']:.1f} s | {r['playersBack']} of {r['playersRecovered']} | {r['undoneSeconds']:.1f} s | {r['wentOnHere']}, {r['wentOnAcrossABorder']} | {r['worldChangesShownBefore']:,} | {r['crossingsElsewhereOver250Ms']} | {r['wrong']} | {yes(r['correct'])} |")
    lines += ["", "Players back counts who was in the region when its server stopped and when it came back. Some were on their way there or had just left, so the two numbers can differ. "
              "Correct means that every action after the crash got exactly one result, also from players who crossed a border first, and that each region's log replays and adds up. "
              "Lost or doubled compares everyone's gains, crossings and places with the database and the servers, before and after the crash."]
    return "\n".join(lines) + "\n"


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("test", choices=["crash", "world", "world-crash"])
    p.add_argument("--seeds", default="1-5")
    p.add_argument("--warmup", type=int, default=15, help="not for crash")
    p.add_argument("--seconds", type=int, help="crash: before the kill, and again after it (20). world and world-crash: measured (60)")
    p.add_argument("--gen0size", default="400000")
    p.add_argument("--disk-ms", type=float, default=5)
    p.add_argument("--nearby", default="changes", help="none: players hear only about themselves")
    p.add_argument("--ground", default="settlements", help="field: nothing in the world can change")
    p.add_argument("--port", type=int, default=27100)
    p.add_argument("--out", required=True, help="writes this name with .md and .json")
    a = p.parse_args()
    a.seconds = a.seconds or (20 if a.test == "crash" else 60)
    base.build()
    runs = []
    for i, seed in enumerate(base.numbers(a.seeds)):
        r = crash(a, seed, CRASHES[i % len(CRASHES)]) if a.test == "crash" else world(a, seed, CRASHES[i % 2] if a.test == "world-crash" else None)
        runs.append(r)
        print(json.dumps({k: v for k, v in r.items() if k != "processor"}), flush=True)
        json.dump({"arguments": vars(a), "runs": runs}, open(a.out + ".json", "w"), indent=1)
    open(a.out + ".md", "w").write({"crash": crash_report, "world": world_report, "world-crash": world_crash_report}[a.test](runs, a) + f"\nParts: ground `{a.ground}`, nearby updates `{a.nearby}`, saving `postgres`.\n")
    return 0 if all(r["correct"] and not r.get("lost") and not r.get("wrong") for r in runs) else 2


if __name__ == "__main__":
    sys.exit(main())
