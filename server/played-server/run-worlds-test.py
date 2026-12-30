#!/usr/bin/env python3
"""Three worlds beside each other, with real programs: a gate, a server for each world, PostgreSQL and three games that play by themselves.

    dotnet build -c Release server/gate-server; dotnet build -c Release server/played-server; dotnet build client/game
    python3 server/played-server/run-worlds-test.py --godot godot

The worlds grow old so fast that the third one ends about two minutes after the start. Ada is born there and plays until it ends, Cyd is born there and leaves before that, and Bram is born in the first one.
Ada has to live on in another world, Cyd has to find the Drift when they come back, and Bram the life they left. It takes about four minutes. Everything listens on this machine only, and is gone at the end.
"""
import argparse, os, re, signal, subprocess, sys, tempfile, threading, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "server"))
from database import Postgres

FASTER = 20000   # ninety days in six and a half minutes

args = argparse.ArgumentParser(); args.add_argument("--godot", default="godot"); args.add_argument("--port", type=int, default=7971); args.add_argument("--keep", help="a folder for the logs"); args = args.parse_args()
logs = Path(args.keep or tempfile.mkdtemp(prefix="soulbound-worlds-")); logs.mkdir(parents=True, exist_ok=True); failed = []


def must(fine, what):
    print(("ok   " if fine else "FAIL ") + what, flush=True)
    if not fine: failed.append(what)


db = Postgres("0-3", 0)
env = {**os.environ, "SOULBOUND_DATABASE": db.where, "SOULBOUND_TRIAL_PASSWORD": "green kettle by the pond"}
started = []


def server(project, name, *options):
    dll = next((ROOT / "server" / project / "bin/Release/net10.0").glob("Soulbound.*Server.dll"))
    p = subprocess.Popen(["dotnet", str(dll), *options], env=env, cwd=ROOT, stdout=open(logs / f"{name}.log", "w"), stderr=subprocess.STDOUT); started.append(p); return p


def region(place): return server("played-server", f"place-{place}", "--place", str(place), "--port", str(args.port + place), "--database", db.where, "--faster", str(FASTER), "--players", "32")


def game(name, race, seconds, log, *options):
    p = subprocess.run([args.godot, "--headless", "--path", "client/game", "--", f"--gate=127.0.0.1:{args.port}", f"--certificate={logs}/state/gate.cer", f"--sign-in-trial={name}", f"--race={race}", f"--play={seconds}", "--seed=1", *options],
                       env=env, cwd=ROOT, stdout=open(logs / f"{log}.log", "w"), stderr=subprocess.STDOUT, timeout=seconds + 120)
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


def text(log): return (logs / f"{log}.log").read_text()


def until(what, seconds=90):
    end = time.time() + seconds
    while time.time() < end:
        if what(): return True
        time.sleep(0.2)
    return False


try:
    server("gate-server", "gate", "serve", "--port", str(args.port), "--state", f"{logs}/state"); begun = time.time(); places = []
    for p in (1, 2, 3): places.append(region(p)); until(lambda: "This is world" in text(f"place-{p}"))   # one after another, so that each world has the number of its place
    must(all(f"This is world {p}," in text(f"place-{p}") for p in (1, 2, 3)), "three worlds are there"); print(f"     after {time.time() - begun:.0f} s: " + "; ".join(said(f"place-{p}", r"(This is world .*)") or "?" for p in (1, 2, 3)), flush=True)
    early, first = together([("Ada", "human", 125, "ada-1", "--into=3"), ("Cyd", "elf", 25, "cyd-1", "--into=3")]); first[1].join(); print(f"     after {time.time() - begun:.0f} s Cyd has left", flush=True)
    then, second = together([("Bram", "human", 45, "bram-1", "--into=1")]); second[0].join(); must(until(lambda: "World 3 has ended" in text("place-3")), "the third world has ended"); print(f"     after {time.time() - begun:.0f} s Bram has left", flush=True)
    must(until(lambda: "This is world 4" in text("place-3")), "and the fourth begins in its place"); late, third = together([("Cyd", "elf", 45, "cyd-2", "--known=1"), ("Bram", "human", 10, "bram-2", "--known=1")])
    for t in first + third: t.join()
    for name in ("ada-1", "cyd-1", "bram-1", "cyd-2", "bram-2"):
        must({**early, **then, **late}[name] == 0 and not re.search(r"^FAIL|ERROR|Exception", text(name), re.M), f"the game {name} ends well and doesn't complain")
        for line in re.findall(r"^(?:Worlds:|Joined as|This world ends|In the Drift|On to|Life \d+:|Left with).*", text(name), re.M): print(f"     {name}: {line[:230]}")
    must(re.search(r"Worlds: 1 (?:Dawn|Age).*; 2 Age.*; 3 Age", text("ada-1")), "the first page shows three worlds"); must("This world ends in" in text("ada-1"), "Ada hears that their world ends"); must(len(re.findall("In the Drift after", text("ada-1"))) >= 1 and "Life 2:" in text("ada-1"), "Ada lives on in another world")
    must("In the Drift after" in text("cyd-2") and "Life 2:" in text("cyd-2") and kept(said("cyd-1", r"Left with life: (.*?)\. The"), said("cyd-2", r"In the Drift after (.*)")), "Cyd finds the Drift, with the life they had")
    must(kept(said("bram-1", r"Left with life: (.*?)\. The"), said("bram-2", r"Life: (.*)")) or "Life 2:" in text("bram-1"), "Bram comes back as they left")
    for p in places: p.send_signal(signal.SIGINT)
    for p in places: p.wait(30)
    for p in (1, 2, 3): must("**the last changes are not safe**" not in text(f"place-{p}") and "Exception" not in text(f"place-{p}"), f"place {p} stops well"); print("\n".join("     " + l for l in re.findall(r"^\| (?:99%|The slowest|Sent).*", text(f"place-{p}"), re.M)))
finally:
    for p in started:
        if p.poll() is None: p.kill()
    db.close()
print(f"{len(failed)} things failed, see {logs}" if failed else "Every soul went on"); sys.exit(1 if failed else 0)
