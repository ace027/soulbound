#!/usr/bin/env python3
"""Lives that a server keeps, with real programs: a gate, a region server, PostgreSQL and two games that play by themselves.

    dotnet build -c Release server/gate-server; dotnet build -c Release server/played-server; dotnet build client/game
    python3 server/played-server/run-life-test.py --godot godot

Two new souls are born on the server and fight. The region server is killed in the middle and started again, then the database falls over for a while. The games go on by themselves each time.
Afterwards both sign in once more and must have the life they left with. It takes about a minute. Everything listens on this machine only, and is gone at the end.
"""
import argparse, os, re, signal, subprocess, sys, tempfile, threading, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "server"))
from database import Postgres

args = argparse.ArgumentParser(); args.add_argument("--godot", default="godot"); args.add_argument("--port", type=int, default=7951); args.add_argument("--keep", help="a folder for the logs"); args = args.parse_args()
logs = Path(args.keep or tempfile.mkdtemp(prefix="soulbound-life-")); logs.mkdir(parents=True, exist_ok=True); failed = []


def must(fine, what):
    print(("ok   " if fine else "FAIL ") + what, flush=True)
    if not fine: failed.append(what)


db = Postgres("0-3", 0)
env = {**os.environ, "SOULBOUND_DATABASE": db.where, "SOULBOUND_TRIAL_PASSWORD": "green kettle by the pond"}
started = []


def server(project, name, *options):
    dll = next((ROOT / "server" / project / "bin/Release/net10.0").glob("Soulbound.*Server.dll"))
    p = subprocess.Popen(["dotnet", str(dll), *options], env=env, cwd=ROOT, stdout=open(logs / f"{name}.log", "w"), stderr=subprocess.STDOUT); started.append(p); return p


def region(name): return server("played-server", name, "--port", str(args.port), "--database", db.where)


def game(name, race, seconds, log, *options):
    p = subprocess.run([args.godot, "--headless", "--path", "client/game", "--", f"--gate=127.0.0.1:{args.port + 1}", f"--certificate={logs}/state/gate.cer", f"--sign-in-trial={name}", f"--race={race}", f"--play={seconds}", "--seed=1", *options],
                       env=env, cwd=ROOT, stdout=open(logs / f"{log}.log", "w"), stderr=subprocess.STDOUT, timeout=seconds + 60)
    return p.returncode


def kept(left, back):
    """A fight that ends because everybody has left still pays, and nobody is there to see it. So a life may have gained, but never lost anything."""
    if not left or not back: return False
    gains = r"(?<=level )\d+|\d+(?= skills)|[\d.]+(?= experience)|\d+(?= coin)"
    return re.sub(gains, "", left) == re.sub(gains, "", back) and all(float(b) >= float(a) for a, b in zip(re.findall(gains, left), re.findall(gains, back)))


def together(tasks):
    codes = {}; threads = [threading.Thread(target=lambda t=t: codes.__setitem__(t[3], game(*t))) for t in tasks]
    for t in threads: t.start()
    return codes, threads


def said(log, what): found = re.search(what, (logs / f"{log}.log").read_text()); return found and found[1]


try:
    server("gate-server", "gate", "serve", "--port", str(args.port + 1), "--region", f"127.0.0.1:{args.port}", "--state", f"{logs}/state"); first = region("region-1"); time.sleep(3)
    codes, threads = together([("Ada", "human", 39, "ada-1"), ("Brom", "elf", 39, "brom-1")])
    time.sleep(17); first.kill(); first.wait(); second = region("region-2"); print("The region server was killed and started again", flush=True)
    time.sleep(9); db.kill(); print("The database fell over", flush=True); time.sleep(11); db.start()   # everybody is written every 5 s, and what then waits for 5 s stops the region
    print("It is back", flush=True)
    for t in threads: t.join()
    time.sleep(1); second.send_signal(signal.SIGINT); second.wait(20); text = (logs / "region-2.log").read_text()
    must("Ada joined" in text and "Brom joined" in text, "both games found the new server by themselves"); must("stood still 1 times" in text, "the region waited for the database once"); must("everything is safe" in text, "everything was written down when the server stopped")
    third = region("region-3"); time.sleep(2); again, threads = together([("Ada", "human", 6, "ada-2", "--known=1"), ("Brom", "elf", 6, "brom-2", "--known=1")])
    for t in threads: t.join()
    third.send_signal(signal.SIGINT); third.wait(20)
    for name, race in (("ada", "human"), ("brom", "elf")):
        left, back = said(f"{name}-1", r"Left with life: (.*?)\. The"), said(f"{name}-2", r"Life: (.*)"); print(f"     {name}: born as {said(f'{name}-1', 'Life: (.*)')}\n     {name}: left as {left}")
        must(codes[f"{name}-1"] == 0 and again[f"{name}-2"] == 0, f"{name}'s games end well"); must(kept(left, back), f"{name} comes back as they left" + ("" if left == back else f", and was paid for the fight they left: {back}" if kept(left, back) else f", but as {back}")); must((left or "").startswith(race), f"{name} is the {race} they chose to be")
        must(not re.search(r"^FAIL|ERROR|Exception", (logs / f"{name}-1.log").read_text() + (logs / f"{name}-2.log").read_text(), re.M), f"{name}'s games don't complain")
finally:
    for p in started:
        if p.poll() is None: p.kill()
    db.close()
print(f"{len(failed)} things failed, see {logs}" if failed else "Every life was kept"); sys.exit(1 if failed else 0)
