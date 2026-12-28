#!/usr/bin/env python3
"""Runs region servers with their bots and writes the timing report (server load test plan).

  python3 server/run-test.py --crowds normal,battle,dusk --seeds 1-5 --out reports/region-server
  python3 server/run-test.py --crowds dusk --gen0size default,400000 --out reports/region-server-memory
  python3 server/run-test.py --saving postgres --gains simulator10 --out reports/saving

With --saving postgres every run gets a new, empty PostgreSQL on the server's two processor cores.
--gains simulator10 is the load that counts for saving: 10 times the simulator's rate of permanent gains. --gains earned is the stress load.

The memory setting is DOTNET_GCgen0size, how much new memory (hexadecimal bytes) may pile up before a clean-up. 400000 is 4 MB.

The server gets processor cores 0 and 1, the bots 2 and 3, so runs go one after another. A run takes warm-up + measured time + about 20 s.
If other users of the machine took over 1% of the processor time in any run, the crowd's whole set is run again, up to three times. Every attempt is reported.
Arguments this script doesn't know go to the server, such as --nearby, --ground, --squads and --start.
"""
import argparse, json, math, os, shutil, statistics, subprocess, sys, tempfile, threading, time

from database import Postgres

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


def environment(gen0):
    env = dict(os.environ)
    env.pop("DOTNET_GCgen0size", None)
    if gen0 != "default":
        env["DOTNET_GCgen0size"] = gen0
    return env


def build():
    for project in (SERVER, BOTS):
        subprocess.run(["dotnet", "build", "-c", "Release", project, "-v", "q", "--nologo"], cwd=ROOT, check=True, stdout=subprocess.DEVNULL)


def show_saved(db, folder):
    """Every player as the database has them now."""
    out = os.path.join(folder, "saved.json")
    subprocess.run(["dotnet", dll(SERVER, "Soulbound.RegionServer"), "--show-saved", out, "--database", db.where], cwd=ROOT, check=True)
    return {p["id"]: p for p in json.load(open(out))["players"]}


def shown_but_not_saved(shown, saved, exact):
    """Compares what each bot was shown with what is saved, and lists every difference. If not exact, more may be saved than shown."""
    wrong = []
    for player, s in enumerate(shown):
        if s is None:
            continue
        p = saved.get(player)
        if p is None:
            wrong.append(f"player {player} is not saved at all")
            continue
        for what, seen, kept in (("level", s["level"], p["level"]), ("stage", s["stage"], p["stage"]), ("deaths", s["deaths"], p["deaths"])):
            if seen > kept or (exact and seen != kept and not (what == "level" and seen == 0)):   # level 0: none was shown
                wrong.append(f"player {player}: {what} {seen} was shown but {kept} is saved")
        lost, unseen = set(s["skills"]) - set(p["skills"]), set(p["skills"]) - set(s["skills"])
        if lost or (exact and unseen):
            wrong.append(f"player {player}: skills shown but not saved {sorted(lost)}, saved but not shown {sorted(unseen)}")
    return wrong


def places_that_differ(bots, regions):
    """Compares each place as the players know it with the place as its server ended, and lists every difference.

    regions: what each server wrote about its places. Players who are in a region must have all of it. Those who left may lack the newest changes.
    """
    wrong = []
    for player, (known, here) in enumerate(zip(bots["places"], bots["regions"])):
        for k in known:
            real = regions[k["region"]][k["place"]]
            name = f"player {player}, region {k['region']}, place {k['place']}"
            if k["changes"] > real["changes"] or (k["region"] == here and k["changes"] != real["changes"]):
                wrong.append(f"{name}: has {k['changes']} changes of {real['changes']}")
            elif k["changes"] == real["changes"] and (k["trail"] != real["trail"] or k["fingerprint"] not in (None, real["fingerprint"])):
                wrong.append(f"{name}: is not the same as the server's")
    return wrong


class CpuWatch:
    """Notes how much processor time the database has used, once a second."""

    def __init__(self, db):
        self.db, self.notes, self.stop = db, [], threading.Event()
        self.thread = threading.Thread(target=self._run, daemon=True)
        self.thread.start()

    def _run(self):
        while not self.stop.wait(1):
            self.notes.append((time.monotonic(), self.db.cpu_seconds()))

    def cores(self, warmup, seconds, started):
        self.stop.set()
        self.thread.join()
        n = [x for x in self.notes if started + warmup <= x[0] <= started + warmup + seconds]
        return (n[-1][1] - n[0][1]) / (n[-1][0] - n[0][0]) if len(n) > 1 else 0


class MemoryMap:
    """Every ten seconds, adds up the server's memory by what the system says each part is. Writes a line each time, so that a run that is cut off still leaves its notes."""

    def __init__(self, pid, path):
        self.pid, self.path, self.stop = pid, path, threading.Event()
        self.began = time.monotonic()
        self.thread = threading.Thread(target=self._run, daemon=True)
        self.thread.start()

    def _run(self):
        os.sched_setaffinity(0, {2, 3})   # only this thread: away from the server's cores
        with open(self.path, "w") as f:
            while not self.stop.wait(10):
                try:
                    f.write(json.dumps({"second": round(time.monotonic() - self.began, 1), **self.parts()}) + "\n")
                    f.flush()
                except (FileNotFoundError, ProcessLookupError):
                    return

    def parts(self):
        """In MB. .NET reserves one long stretch of addresses for its objects, by far the longest, so that is how it is told from other nameless memory."""
        maps, rows = [], open(f"/proc/{self.pid}/smaps").read().splitlines()
        for line in rows:
            head = line.split(None, 5)
            if "-" in head[0] and not head[0].endswith(":"):
                a, b = (int(x, 16) for x in head[0].split("-"))
                maps.append([a, b, head[5] if len(head) > 5 else "", 0])
            elif line.startswith("Rss:"):
                maps[-1][3] = int(head[1]) / 1024
        stretches = []
        for m in maps:
            if not m[2] and stretches and stretches[-1][-1][1] == m[0] and not stretches[-1][-1][2]:
                stretches[-1].append(m)
            else:
                stretches.append([m])
        objects = max((s for s in stretches if not s[0][2]), key=lambda s: s[-1][1] - s[0][0])
        out = {"objects": sum(m[3] for m in objects), "arenas": 0, "otherNameless": 0, "heap": 0, "compiledCode": 0, "stack": 0, "files": 0}
        for s in stretches:
            if s is objects:
                continue
            arena = not s[0][2] and s[0][0] % (64 << 20) == 0 and s[-1][1] - s[0][0] == 64 << 20   # how the C library sets memory aside for a thread
            for m in s:
                kind = ("arenas" if arena else "otherNameless") if not m[2] else "heap" if m[2] == "[heap]" else "compiledCode" if "doublemapper" in m[2] else "stack" if m[2].startswith("[stack") else "files"
                out[kind] += m[3]
        others = sorted(([round((s[-1][1] - s[0][0]) / 1048576, 1), round(sum(m[3] for m in s), 1), hex(s[0][0])] for s in stretches if s is not objects and not s[0][2]), key=lambda x: -x[1])
        return {**out, "largestNameless": others[:6]}   # length and use in MB, and where, to follow one stretch through the run

    def end(self):
        self.stop.set()
        self.thread.join()


def minutes_of(path, before):
    """The average of each whole minute of the run. before: the second of the run at which the notes began."""
    minutes = {}
    for v in map(json.loads, open(path)):
        minutes.setdefault(math.ceil((v["second"] + before) / 60), []).append(v)
    return [{"minute": n, **{k: round(statistics.fmean(v[k] for v in vs), 3) for k, x in vs[0].items() if k != "second" and isinstance(x, (int, float))}} for n, vs in sorted(minutes.items()) if len(vs) >= 5]


def keep(sets, out):
    """Everything but the memory notes goes into one file. Those get their own, with a line for each minute."""
    json.dump({"arguments": sets["arguments"], "sets": [{**s, "runs": [{k: v for k, v in r.items() if k != "memoryKinds"} for r in s["runs"]]} for s in sets["sets"]]}, open(out + ".json", "w"), indent=1)
    notes = [json.dumps({"set": s["attempt"], "seed": r["seed"], "gen0size": s["gen0size"], "from": kind, **row}) for s in sets["sets"] for r in s["runs"] if "memoryKinds" in r for kind, rows in r["memoryKinds"].items() for row in rows]
    if notes:
        open(out + ".memory.jsonl", "w").write("\n".join(notes) + "\n")


def run(crowd, seed, gen0, a, extra):
    folder = tempfile.mkdtemp(prefix="region-")
    s_out, b_out = os.path.join(folder, "server.json"), os.path.join(folder, "bots.json")
    db = Postgres("0,1", a.disk_ms) if a.saving == "postgres" else None
    extra = [*extra, "--saving", a.saving, "--gains", a.gains] + (["--database", db.where] if db else [])
    try:
        return run_with(crowd, seed, gen0, a, extra, db, folder, s_out, b_out)
    finally:
        if db:
            db.close()
        shutil.rmtree(folder, ignore_errors=True)


def run_with(crowd, seed, gen0, a, extra, db, folder, s_out, b_out):
    env = environment(gen0)
    net_log, map_log = a.out + ".memory-net.jsonl", a.out + ".memory-map.jsonl"
    if a.memory:
        extra = [*extra, "--memory-log", os.path.abspath(net_log)]
    same = ["--crowd", crowd, "--players", str(a.players), "--seed", str(seed), "--port", str(a.port)]
    server = subprocess.Popen(["taskset", "-c", "0,1", "dotnet", dll(SERVER, "Soulbound.RegionServer"), *same, "--skills", str(a.skills), "--warmup", str(a.warmup), "--seconds", str(a.seconds), "--out", s_out, *extra], cwd=ROOT, env=env, stdout=subprocess.PIPE, text=True)
    bots = subprocess.Popen(["taskset", "-c", "2,3", "dotnet", dll(BOTS, "Soulbound.Bots"), *same, "--delay", str(a.delay), "--jitter", str(a.jitter), "--loss", str(a.loss), "--out", b_out], cwd=ROOT, stdout=subprocess.DEVNULL)
    try:
        while (line := server.stdout.readline()) and line != "started\n":
            pass
        started, watch = time.monotonic(), CpuWatch(db) if db else None
        memory = MemoryMap(server.pid, map_log) if a.memory else None
        limit = a.warmup + 1.5 * a.seconds + 300   # the check after a run plays it again
        while not server.stdout.closed and server.poll() is None and time.monotonic() < started + a.warmup + a.seconds:
            time.sleep(0.2)
        if memory:
            memory.end()   # the check after the run needs memory of its own
        codes = server.wait(limit), bots.wait(60)
    finally:
        for p in (server, bots):
            if p.poll() is None:
                p.kill()
    if not (os.path.exists(s_out) and os.path.exists(b_out)):
        sys.exit(f"{crowd}, seed {seed}: no result (server ended with {codes[0]}, bots with {codes[1]})")
    result = json.load(open(s_out))
    result["bots"] = json.load(open(b_out))
    if a.memory:
        result["memoryKinds"] = {"net": minutes_of(net_log, a.warmup), "map": minutes_of(map_log, 0)}
        os.remove(net_log), os.remove(map_log)
    if db:
        result["databaseCores"] = watch.cores(a.warmup, a.seconds, started)
        result["diskMs"] = a.disk_ms
        wrong = shown_but_not_saved(result["bots"]["shown"], show_saved(db, folder), exact=True)
        result["shownButNotSaved"] = {"count": len(wrong), "first": wrong[:5]}
    if result["places"]:
        wrong = places_that_differ(result["bots"], [result["places"]])
        result["placesThatDiffer"] = {"count": len(wrong), "first": wrong[:5]}
    for long in ("shown", "shownBeforeRestart", "crossings", "places", "placeBeforeRestart", "regions"):
        del result["bots"][long]
    return result


def correct(r):
    c, b = r["correct"], r["bots"]
    return c["replayMatches"] and c["recountDifferences"] == 0 and b["forgotten"] == 0 and b["problems"] == 0 and b["unfinished"] == 0 and all(r.get(k, {"count": 0})["count"] == 0 for k in ("shownButNotSaved", "placesThatDiffer")) and c["savedPlacesMatch"]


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
    lines += ["", "## World changes that players see", "", "Every change is " + ("saved and then " if kept[0]["runs"][0].get("saving") else "") + "sent to everyone in its place. The time starts when the first action of the update reaches the server.", "",
              "| Crowd | Memory setting | 99% of changes sent within (limit 100 ms) | Slowest | Whole places saved | Time to make one | Size of one |", "|---|---|---|---|---|---|---|"]
    for s in kept:
        r = s["runs"]
        w = lambda x: x["measured"]["worldChangeMs"]
        saved = lambda k, form: both(r, lambda x: x["saving"][k], form) if r[0].get("saving") else "-"
        lines.append(f"| {name(s)} | {both(r, lambda x: w(x)['p99'], '{:.0f} ms')} | {both(r, lambda x: w(x)['worst'], '{:.0f} ms')} | {saved('states', '{:.0f}')} | {both(r, lambda x: x['saving']['stateMs']['worst'], '{:.1f} ms') if r[0].get('saving') else '-'} | {saved('stateKilobytes', '{:.0f} kB')} |")
    return lines


def memory_section(kept, name, a):
    """Whether memory keeps growing, for a run of at least 15 minutes. Compares the last whole minute with the 10th minute of the run, warm-up included."""
    at = max(0, 10 - a.warmup // 60 - 1)
    if a.seconds < 900:
        return kinds_section(kept, name, a) if a.memory else []
    lines = ["", "## Memory over a long run", "", "Each number is the average of one minute. The test's own notes are left out, because the game's server would not have them.", "",
             "| Crowd | Memory setting | Seed | What | 10th minute | Highest after it | Last minute | Growth from the 10th to the last (limit 5%) |", "|---|---|---|---|---|---|---|---|"]
    for s in kept:
        for r in s["runs"]:
            for k, what in (("workingSetMb", "All memory"), ("dataMb", "The game's data in .NET")):
                v = r["measured"]["memoryPerMinute"][k]
                lines.append(f"| {name(s)} | {r['seed']} | {what} | {v[at]:.1f} MB | {max(v[at + 1:]):.1f} MB | {v[-1]:.1f} MB | {v[-1] / v[at] - 1:+.1%} |")
    return lines + (kinds_section(kept, name, a) if a.memory else [])


NET = {"workingSet": "All memory", "committed": ".NET: memory it holds", "inUseAfterFull": ".NET: still in use after the newest full clean-up", "gapsAfterFull": ".NET: gaps after the newest full clean-up"}
MAP = {"objects": "System: .NET's objects", "compiledCode": "System: compiled code", "files": "System: program files", "heap": "System: heap of other libraries", "arenas": "System: the same, set aside per thread", "otherNameless": "System: other nameless memory", "stack": "System: main stack"}


def hours(a):
    """The third and the fifth hour of the run, in minutes with the warm-up included. Shorter runs compare the same shares of their length."""
    end = (a.warmup + a.seconds) // 60
    return (end * 2 // 5, end * 3 // 5), (end * 4 // 5, end)


def kinds_section(kept, name, a):
    """What kind of memory grows. The two stretches of time were fixed before the first long run."""
    early, late = hours(a)
    lines = ["", "## What kind of memory grows", "", f"Averages of minutes {early[0] + 1} to {early[1]} and {late[0] + 1} to {late[1]}, warm-up included. For all memory, under 2% means that it levels off, and 2% or more that it keeps climbing.", "",
             "The .NET lines come from the server itself, the system lines from the map that Linux keeps of its memory. The test's own notes are left out of both. The two ways of counting overlap and are not meant to add up.", "",
             f"| Crowd | Memory setting | Seed | What | Minutes {early[0] + 1} to {early[1]} | Minutes {late[0] + 1} to {late[1]} | Change | Share of the first |", "|---|---|---|---|---|---|---|---|"]
    for s in kept:
        for r in s["runs"]:
            net, maps = r["memoryKinds"]["net"], r["memoryKinds"]["map"]
            notes = {v["minute"]: v["notes"] for v in net}
            for rows, names in ((net, NET), (maps, MAP)):
                for k, what in names.items():
                    x, y = (statistics.fmean(v[k] - (notes[v["minute"]] if k == "objects" else 0) for v in rows if t[0] < v["minute"] <= t[1] and v["minute"] in notes) for t in (early, late))
                    lines.append(f"| {name(s)} | {r['seed']} | {what} | {x:.1f} MB | {y:.1f} MB | {y - x:+.1f} MB | {f'{y / x - 1:+.1%}' if x > 0.05 else '-'} |")
    lines += ["", "The room that the test's own notes take: " + ", ".join(f"{min(n):.2f} to {max(n):.2f} MB (seed {r['seed']})" for s in kept for r in s["runs"] for n in [[v["notes"] for v in r["memoryKinds"]["net"]]]) + ". It must not change during a run, or it would look like the server's own memory."]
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
    lines += ["", "Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result." + (" With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown." if first.get("saving") else "") + (" With settlements, every player also ended with the same place as the server" + (", and so did the database." if first.get("saving") else ".") if first.get("ground") else ""), "",
              "## Processor and memory for one region", "", "| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |", "|---|---|---|---|---|---|---|---|"]
    for s in kept:
        r = s["runs"]
        lines.append(f"| {name(s)} | {both(r, lambda x: m(x)['updateMs']['median'], '{:.1f} ms')} | {both(r, lambda x: m(x)['coresUsed'], '{:.2f}')} | {both(r, lambda x: m(x)['workingSetMb'], '{:.0f} MB')} | {both(r, lambda x: m(x)['memory']['allocatedMbPerSecond'], '{:.2f} MB')} | {', '.join(str(int(med(r, lambda x: m(x)['memory']['collections'][g] - (m(x)['memory']['collections'][g + 1] if g < 2 else 0)))) for g in range(3))} | {both(r, lambda x: m(x)['memory']['pauseMs'], '{:.0f} ms')} |")
    lines += ["", "Medium and full clean-ups are counted once each.", "", "## Where the time goes", "", "99% of updates spend at most this many milliseconds in each part (median run).", "",
              "| Crowd | Memory setting | " + " | ".join(m(first)["stepMs"]) + " |", "|---" * (2 + len(m(first)["stepMs"])) + "|"]
    for s in kept:
        lines.append(f"| {name(s)} | " + " | ".join(f"{med(s['runs'], lambda x: m(x)['stepMs'][k]['p99']):.2f}" for k in m(first)["stepMs"]) + " |")
    if all(r.get("saving") for s in kept for r in s["runs"]):
        lines += ["", "## Saving", "", f"PostgreSQL on this machine, on the server's two cores, with {first['diskMs']:g} ms added to every wait for the disk. " + ("The load is 10 times the simulator's rate of permanent gains, which is the one that counts." if a.gains == "simulator10" else "The load is the stress test: every gain the copied skills give."), "",
                  "| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |", "|---|---|---|---|---|---|---|---|---|---|"]
        for s in kept:
            r, v = s["runs"], lambda x: x["saving"]
            lines.append(f"| {name(s)} | {both(r, lambda x: m(x)['gainAnswerMs']['p99'], '{:.0f} ms')} | {both(r, lambda x: m(x)['gainAnswerMs']['worst'], '{:.0f} ms')} | {both(r, lambda x: v(x)['waitMs']['p99'], '{:.1f} ms')} | {both(r, lambda x: v(x)['waitMs']['worst'], '{:.0f} ms')} | {both(r, lambda x: v(x)['savedKilobytesPerSecond'], '{:.0f} kB')} | {both(r, lambda x: v(x)['databaseLogKilobytesPerSecond'], '{:.0f} kB')} | {both(r, lambda x: v(x)['recordKilobytes'], '{:.1f} kB')} | {both(r, lambda x: x['databaseCores'], '{:.2f}')} |")
        lines += ["", "A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update."]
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
    lines += memory_section(kept, name, a)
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
    p.add_argument("--saving", default="none", choices=["none", "postgres"])
    p.add_argument("--gains", default="earned", choices=["earned", "simulator10"])
    p.add_argument("--disk-ms", type=float, default=5, help="milliseconds added to every wait for the database's disk")
    p.add_argument("--memory", action="store_true", help="note every ten seconds what the server's memory is made of, to compare the third fifth of the run with the last")
    p.add_argument("--port", type=int, default=27000, help="below 32768, because the system gives the bots ports from there up")
    p.add_argument("--out", required=True, help="writes this name with .md and .json")
    a, extra = p.parse_known_args()
    if os.cpu_count() < 4:
        sys.exit("this needs four processor cores: two for the server and two for the bots")
    if a.memory and a.warmup + a.seconds < 300:
        sys.exit("--memory compares parts of the run, so it needs at least five minutes")
    build()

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
            keep({"arguments": vars(a), "sets": sets}, a.out)
            if fine:
                break
    open(a.out + ".md", "w").write(report(sets, a, extra))
    return 0 if all(correct(r) for s in sets for r in s["runs"]) else 2


if __name__ == "__main__":
    sys.exit(main())
