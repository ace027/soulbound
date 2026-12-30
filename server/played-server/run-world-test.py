#!/usr/bin/env python3
"""A world that goes on while no server runs it, with real programs: a gate, a region server, PostgreSQL and games.

    dotnet build -c Release server/gate-server; dotnet build -c Release server/played-server; dotnet build client/game
    python3 server/played-server/run-world-test.py --godot godot

Two souls fight, and the region server is killed. The next one has to know how old the world is and which creatures were beaten. Then one of them signs in again and presses nothing, and has to be signed out. At last a second server takes the same world, and the first one has to stop by itself.
It takes about a minute. Everything listens on this machine only, and is gone at the end.
"""
import argparse, os, re, signal, subprocess, sys, tempfile, threading, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "server"))
from database import Postgres

args = argparse.ArgumentParser(); args.add_argument("--godot", default="godot"); args.add_argument("--port", type=int, default=7981); args.add_argument("--keep", help="a folder for the logs"); args = args.parse_args()
logs = Path(args.keep or tempfile.mkdtemp(prefix="soulbound-world-")); logs.mkdir(parents=True, exist_ok=True); failed = []; started = []


def must(fine, what):
    print(("ok   " if fine else "FAIL ") + what, flush=True)
    if not fine: failed.append(what)


db = Postgres("0-3", 0)
env = {**os.environ, "SOULBOUND_DATABASE": db.where, "SOULBOUND_TRIAL_PASSWORD": "green kettle by the pond"}


def start(command, log):
    p = subprocess.Popen(command, env=env, cwd=ROOT, stdout=open(logs / f"{log}.log", "w"), stderr=subprocess.STDOUT); started.append(p); return p


def server(project, name, *options): return start(["dotnet", str(next((ROOT / "server" / project / "bin/Release/net10.0").glob("Soulbound.*Server.dll"))), *options], name)
def region(name, port, *options): return server("played-server", name, "--port", str(port), "--database", db.where, *options)
def game(name, log, *options): return start([args.godot, "--headless", "--path", "client/game", "--", f"--gate=127.0.0.1:{args.port + 1}", f"--certificate={logs}/state/gate.cer", f"--sign-in-trial={name}", "--seed=1", *options], log)
def text(log): return (logs / f"{log}.log").read_text()


def world(log):
    for _ in range(100):
        if m := re.search(r"The world is (\d+) s old, (\d+) creatures are away", text(log)): return int(m[1]), int(m[2])
        time.sleep(0.1)
    return -1, -1


try:
    server("gate-server", "gate", "serve", "--port", str(args.port + 1), "--region", f"127.0.0.1:{args.port}", "--state", f"{logs}/state"); first = region("region-1", args.port); must(world("region-1") == (0, 0), "a new world is 0 s old, and everybody is there"); began = time.time()
    games = [game("Ada", "ada-1", "--play=24", "--race=human"), game("Brom", "brom-1", "--play=24", "--race=elf")]
    for g in games: g.wait(80)
    time.sleep(6); first.kill(); first.wait(); second = region("region-2", args.port, "--idle", "8"); age, away = world("region-2"); passed = time.time() - began
    must(abs(age - passed) < 6, f"the next server knows its age, {age} s"); must(away > 0, f"and that {away} creatures were beaten")
    idle = game("Ada", "ada-2", "--known=1"); idle.wait(40); said = text("ada-2"); must("Signed out, because nothing was pressed for so long" in said and "FAIL" not in said and "Exception" not in said, "whoever presses nothing is signed out")
    third = region("region-3", args.port + 2); again, still = world("region-3"); must(again > age and still > 0, f"a third server takes the world, which is {again} s old")
    try: second.wait(15); must("Another server has taken this world" in text("region-2"), "and the second one stops by itself")
    except subprocess.TimeoutExpired: must(False, "and the second one stops by itself")
    third.send_signal(signal.SIGINT); third.wait(20); must("everything is safe" in text("region-3"), "everything is safe at the end")
finally:
    for p in started:
        if p.poll() is None: p.kill()
    db.close()
print(f"{len(failed)} things failed, see {logs}" if failed else "The world went on"); sys.exit(1 if failed else 0)
