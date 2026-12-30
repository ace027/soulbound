#!/usr/bin/env python3
"""Whole lives on a server that is killed again and again, with real programs: a gate, a region server, PostgreSQL and two games that play by themselves.

    dotnet build -c Release server/gate-server; dotnet build -c Release server/played-server; dotnet build client/game
    python3 server/played-server/run-rebirth-test.py --godot godot

Two new souls are born, fall, let go, choose in the Drift and are born again, while the region server is killed 20 times, at any moment of all this.
Every life must be counted once, whatever was drawn must stay, and at the end both must come back where they left. It takes about four minutes. Everything listens on this machine only, and is gone at the end.
"""
import argparse, os, random, re, subprocess, sys, tempfile, threading, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "server"))
from database import Postgres

args = argparse.ArgumentParser(); args.add_argument("--godot", default="godot"); args.add_argument("--port", type=int, default=7961); args.add_argument("--kills", type=int, default=20); args.add_argument("--seed", type=int, default=1); args.add_argument("--keep", help="a folder for the logs"); args = args.parse_args()
logs = Path(args.keep or tempfile.mkdtemp(prefix="soulbound-rebirth-")); logs.mkdir(parents=True, exist_ok=True); failed = []; luck = random.Random(args.seed)


def must(fine, what):
    print(("ok   " if fine else "FAIL ") + what, flush=True)
    if not fine: failed.append(what)


db = Postgres("0-3", 0)
env = {**os.environ, "SOULBOUND_DATABASE": db.where, "SOULBOUND_TRIAL_PASSWORD": "green kettle by the pond"}
started = []


def server(project, name, *options):
    dll = next((ROOT / "server" / project / "bin/Release/net10.0").glob("Soulbound.*Server.dll"))
    p = subprocess.Popen(["dotnet", str(dll), *options], env=env, cwd=ROOT, stdout=open(logs / f"{name}.log", "w"), stderr=subprocess.STDOUT); started.append(p); return p


def region(name, *more): return server("played-server", name, "--port", str(args.port), "--database", db.where, *more)


def game(name, race, seconds, log, *options):
    p = subprocess.Popen([args.godot, "--headless", "--path", "client/game", "--", f"--gate=127.0.0.1:{args.port + 1}", f"--certificate={logs}/state/gate.cer", f"--sign-in-trial={name}", f"--race={race}", f"--play={seconds}", "--delay=40", *options],
                         env=env, cwd=ROOT, stdout=open(logs / f"{log}.log", "w"), stderr=subprocess.STDOUT); started.append(p); return p


def text(log): return (logs / f"{log}.log").read_text()


PLAYERS = {"Ada": "human", "Brom": "elf"}


def begun(log): return [int(n) for n in re.findall(r"^Life (\d+):", text(log), re.M)]


try:
    server("gate-server", "gate", "serve", "--port", str(args.port + 1), "--region", f"127.0.0.1:{args.port}", "--state", f"{logs}/state"); now = region("region-0", "--fell", "1.5"); time.sleep(3)
    long = args.kills * 9 + 25; games = {n: game(n, r, long, f"{n}-1", "--lets-go=0.5") for n, r in PLAYERS.items()}; time.sleep(10); at = []
    for i in range(1, args.kills + 1):
        time.sleep(luck.uniform(3, 14)); now.kill(); now.wait()
        for n in PLAYERS: at.append("in the Drift" if text(f"{n}-1").count("In the Drift") > len(begun(f"{n}-1")) else "with a body")
        now = region(f"region-{i}", "--fell", "1.5")
    codes = {n: g.wait(long + 60) for n, g in games.items()}; now.kill(); now.wait(); print("     The server was killed while a game was " + ", ".join(f"{at.count(w)} times {w}" for w in sorted(set(at))), flush=True)
    must(at.count("in the Drift") >= args.kills // 4, "often enough that was in the Drift"); must(sum(len(begun(f"{n}-1")) for n in PLAYERS) >= args.kills // 2, "there were many lives")
    now = region("region-last"); time.sleep(2); back = {n: game(n, r, 12, f"{n}-2", "--known=1", "--lets-go=1") for n, r in PLAYERS.items()}
    for n in PLAYERS:
        lives, last = begun(f"{n}-1"), back[n].wait(90); then = begun(f"{n}-2"); print(f"     {n}'s lives: {lives}, and came back {'to life ' + str(then[0]) + ' over the Drift' if then else 'alive'}", flush=True)
        must(codes[n] == 0 and last == 0, f"{n}'s games end well"); must(all(b - a in (0, 1) for a, b in zip(lives, lives[1:])), "every life counts once"); must(not then or then[0] - lives[-1] in (0, 1), "and goes on where it was")
        must(not re.search(r"^FAIL|ERROR|Exception", text(f"{n}-1") + text(f"{n}-2"), re.M), "the games don't complain")
    must(not any("can't be read" in text(p.stem) or "Unhandled" in text(p.stem) for p in logs.glob("region-*.log")), "nor do the servers")
finally:
    for p in started:
        if p.poll() is None: p.kill()
    db.close()
print(f"{len(failed)} things failed, see {logs}" if failed else "Every life was counted once"); sys.exit(1 if failed else 0)
