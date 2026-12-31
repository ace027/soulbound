#!/usr/bin/env python3
"""Things and work on the server, with real programs: a region server and the game itself, whose own pages and buttons are pressed.

    dotnet build -c Release server/played-server; dotnet build client/game
    python3 server/played-server/run-errands-test.py --godot godot

One player buys, sells, wears, lays down, takes up and cooks in the town. Another sets a spell into their weapon at the forge, and one carves a practice rune. Two others go for the same plant in the wild, once a common one and once a rare one. Two walk through the doors of a Threshold, and one comes when a Commander's Voice calls. Two talk to the same person at once, and change what is on their skill bars. One feeds boars until one follows, rides it and lets it go, and another watches. One takes a job from the board and gives it up, and two pay raiders off together and end that quest in ways of their own. Two walk somebody home, and two meet a raid on the town. One follows the leylines from another town of a whole world to Dawnwick and back, and one crosses the water twice while another watches. It takes up to seven minutes. Everything listens on this machine only. One swears an oath at a wayshrine and breaks it.
"""
import argparse, subprocess, sys, tempfile, threading
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
args = argparse.ArgumentParser(); args.add_argument("--godot", default="godot"); args.add_argument("--port", type=int, default=7961); args.add_argument("--games", type=int, default=8, help="so many games run at the same time; more need more memory than most machines have"); args.add_argument("--delay", default="40"); args.add_argument("--keep", help="a folder for the logs"); args.add_argument("--only", help="the names of some errands, with commas"); args = args.parse_args()
logs = Path(args.keep or tempfile.mkdtemp(prefix="soulbound-errands-")); logs.mkdir(parents=True, exist_ok=True); failed = []


room, free = threading.Condition(), args.games


def errand(name, port, at, players, seconds, *options):
    """Waits until there is room for its games. One that breaks off has failed too."""
    global free
    with room:
        room.wait_for(lambda: free >= min(len(players), args.games)); free -= len(players)
    try:
        run(name, port, at, players, seconds, *options)
    except Exception as e:
        print(f"--- {name}\nFAIL it broke off: {type(e).__name__}", flush=True); failed.append(name)
    finally:
        with room:
            free += len(players); room.notify_all()


def run(name, port, at, players, seconds, *options):
    """A server of its own, and players that begin at one place."""
    dll = ROOT / "server/played-server/bin/Release/net10.0/Soulbound.PlayedServer.dll"
    with open(logs / f"{name}-server.log", "w") as out:
        server = subprocess.Popen(["dotnet", str(dll), "--port", str(port), "--at", at, "--seconds", str(seconds + 15), *options], cwd=ROOT, stdout=out, stderr=subprocess.STDOUT)
        games = []
        try:
            games = [subprocess.Popen([args.godot, "--headless", "--path", "client/game", "--", f"--join=127.0.0.1:{port}", f"--name={who}", f"--race={race}", f"--play={seconds}", f"--errands={what}", f"--seed={i + 1}", f"--delay={args.delay}"], cwd=ROOT, stdout=open(logs / f"{name}-{who}.log", "w"), stderr=subprocess.STDOUT)
                     for i, (who, race, what) in enumerate(players)]
            for g in games: g.wait(seconds + 60)
        finally:
            server.kill()
            for g in games: g.kill()
    for who, _, _ in players:
        said = (logs / f"{name}-{who}.log").read_text(); lines = [l for l in said.splitlines() if l.startswith(("ok ", "FAIL", "ERRANDS")) or "Exception" in l]
        print(f"--- {name}, {who}\n" + "\n".join(lines), flush=True)
        if "ERRANDS done, 0 failed" not in said or any(l.startswith("FAIL") or "Exception" in l for l in lines): failed.append(f"{name}, {who}")


tasks = [("town", args.port, "31.2,249.5", [("Ada", "human", "town")], 150, "--also", "iron,carrot,wild_onion", "--coin", "60"),
         ("field", args.port + 1, "-74,101", [("Brom", "elf", "field"), ("Cleo", "dwarf", "field")], 45),
         ("forge", args.port + 12, "22.5,234.8", [("Uma", "human", "forge")], 215, "--also", "held:frost_bolt,ember_bolt,shard,ready:power_strike"),
         ("beasts", args.port + 2, "2,14", [("Dara", "human", "beasts"), ("Ewan", "elf", "watch")], 420, "--also", "beast_friend,animal_taming,beast_master,boar_meat,bandage"),
         ("board", args.port + 3, "13,250.2", [("Fenn", "human", "board")], 40),
         ("band", args.port + 4, "-203,102", [("Gwen", "human", "band"), ("Hale", "elf", "beside")], 75, "--also", "her_name", "--coin", "40"),
         ("talk", args.port + 5, "20,238", [("Dana", "human", "talk"), ("Egon", "elf", "talk")], 60, "--also", "ember_bolt,power_strike,iron"),
         ("road", args.port + 6, "6,152", [("Ida", "human", "road"), ("Jon", "dwarf", "along")], 200, "--also", "whole_road"),
         ("raid", args.port + 7, "26,190", [("Kara", "human", "raid"), ("Lorn", "elf", "mends")], 420, "--also", "bandage", "--raid", "75"),
         ("hunt", args.port + 8, "-60,60", [("Mira", "human", "hunted"), ("Nils", "elf", "friend")], 200, "--hunted", "Mira"),
         ("strike", args.port + 9, "21,229.6", [("Orla", "human", "bold"), ("Pim", "elf", "sees")], 300, "--coin", "2000", "--frail", "0.5"),
         ("steal", args.port + 10, "29.2,189.5", [("Quin", "human", "thief"), ("Rosa", "elf", "watch_out")], 120, "--also", "phantom_thief"),
         ("delve", args.port + 11, "-214,66", [("Sven", "human", "delve"), ("Tara", "elf", "delves")], 560, "--tended", "1"),
         ("ways", args.port + 13, "town", [("Vera", "human", "ways")], 170, "--world", "7"),
         ("ferry", args.port + 14, "jetty", [("Wanda", "human", "ferry"), ("Xeno", "elf", "shore")], 215, "--world", "7", "--coin", "40"),
         ("den", args.port + 15, "den:the_old_ruin", [("Yrsa", "human", "den"), ("Zeno", "elf", "dens")], 560, "--world", "7", "--tended", "1"),
         ("mouth", args.port + 16, "den:cave_mouth.1", [("Alva", "human", "mouth")], 200, "--world", "7", "--tended", "1"),
         ("great", args.port + 17, "lair:cloudbreaker", [("Bela", "human", "great"), ("Cato", "elf", "great")], 200, "--world", "7", "--tended", "1", "--level", "45", "--soft", "40"),
         ("regent", args.port + 18, "lair:bone_regent", [("Dora", "human", "great"), ("Emil", "elf", "great")], 200, "--world", "10", "--tended", "1", "--level", "45", "--soft", "40"),
         ("runes", args.port + 20, "15,228", [("Runa", "human", "runes")], 205, "--also", "took:runesmith,oak,shard"),
         ("doors", args.port + 30, "-74,101", [("Dora", "human", "opens"), ("Finn", "elf", "follows")], 60, "--also", "threshold"),
         ("orders", args.port + 31, "-74,101", [("Cora", "human", "calls"), ("Gil", "elf", "comes")], 45, "--also", "commanders_voice"),
         ("oaths", args.port + 32, "0,3.2", [("Oona", "human", "swears")], 40, "--also", "ember_bolt"),
         ("golem", args.port + 25, "15,228", [("Gus", "human", "golem")], 75, "--also", "smithing,enchanting,begun:golem:oak,oak,shard,crystal,repair_kit")]
threads = [threading.Thread(target=errand, args=t) for t in sorted(tasks, key=lambda t: -t[4]) if not args.only or t[0] in args.only.split(",")]
for t in threads: t.start()
for t in threads: t.join()
print("Every errand went well" if not failed else f"FAILED: {', '.join(failed)}"); sys.exit(1 if failed else 0)
