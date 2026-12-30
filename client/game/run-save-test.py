#!/usr/bin/env python3
"""Closes the game and opens it again at every awkward moment, and checks that nothing is lost, gained or rolled twice.

    python3 client/game/run-save-test.py [--godot PATH] [--only NAME] [--keep FOLDER]

Build the project and import it once first (see README.md). It takes about ten minutes on four cores, needs no window, and never touches the player's own soul: every run gets a folder of its own.
"""
import argparse
import concurrent.futures
import gzip
import hashlib
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))


class Failed(Exception):
    pass


class Test:
    """One player's folder, and the sittings played in it."""

    def __init__(self, name, room, godot):
        self.name, self.godot, self.folder, self.log = name, godot, os.path.join(room, name), []

    def game(self, *options, killed=False, wait=True, folder=None):
        begun = time.time()
        command = [self.godot, "--headless", "--fixed-fps", "60", "--path", HERE, "--", *([] if folder == "none" else [f"--save={folder or self.folder}"]), *options]
        run = subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8")
        if not wait:
            return run
        try:
            out, _ = run.communicate(timeout=150)
        except subprocess.TimeoutExpired:
            run.kill()
            raise Failed(f"{options} never ended")
        lines = [l for l in out.splitlines() if l and not l.startswith(("Godot Engine", "Bodies not final", "Frames:"))]
        self.log += [f"  > {' '.join(options)}   ({time.time() - begun:.0f} s)"] + [f"    {l}" for l in lines]
        wrong = [l for l in lines if l.startswith("FAIL") or "Exception" in l or l.startswith(("ERROR", "SCRIPT ERROR"))]
        wrong += [l.strip() for i, l in enumerate(lines) if l.lstrip().startswith("at ") and l not in wrong][:12]   # where it happened
        if wrong or not killed and run.returncode != 0:
            raise Failed(f"{options} ended with {run.returncode}: {wrong}")
        return lines

    def must(self, true, what):
        self.log.append(f"    {'ok  ' if true else 'FAIL'} {what}")
        if not true:
            raise Failed(what)

    def same(self, a, b, start, what):
        one, two = (next((l for l in lines if l.startswith(start)), None) for lines in (a, b))
        self.must(one is not None and one == two, f"{what}: {one}" if one == two else f"{what}: {one} | {two}")

    def path(self, name="soul.sav"):
        return os.path.join(self.folder, name)

    def aside(self):
        folder = self.path("earlier")
        return [os.path.join(folder, f) for f in sorted(os.listdir(folder))] if os.path.isdir(folder) else []


def told(lines, start):
    return next(l[len(start):].strip() for l in lines if l.startswith(start))


def whole(name, seconds, leaves, *options, catches=None):
    """A run with saves in the middle ends the same as one without, down to the last bit. At least one of the saves has to say what the test is meant to catch."""
    def test(t):
        one = t.game(f"--play={seconds}", *options, folder=t.folder + "-whole")
        said = [l for n, leave in enumerate(leaves) for l in t.game(f"--play={seconds}", f"--leave={leave}", *options, *(["--continue", "--away=0"] if n else []))]
        if catches:
            t.must(any(catches in l for l in said), f"it was left at least once {catches}")
        two = t.game(f"--play={seconds}", "--continue", "--away=0", *options)
        t.same(one, two, "Played", "in parts it reports the same")
        t.same(one, two, "All of it", "and the soul, the life, the fight, every creature and the dice are the same")
    return name, test


def born(t):
    """Begin with the life the first test left behind."""
    shutil.copytree(os.path.join(os.path.dirname(t.folder), "birth"), t.folder)


def birth(t):
    a = t.game("--saving=deal-crash", killed=True)
    b = t.game("--saving=deal-again")
    t.same(a, b, "Dealt", "killed while the first birthrights were on the screen, the same ones are back")
    t.must(told(t.game("--saving=back", "--away=0"), "Back with") == told(b, "Left with"), "the first life goes on where it was")


def world(t):
    born(t)
    a = t.game("--saving=world")
    b = t.game("--saving=world-again", "--away=0")
    t.same(a, b, "World", "the life comes back to its own world")
    t.must(told(a, "Left with") == told(b, "Back with"), "far out in it, everything is exactly as it was")


def nose(t):
    """Keen Nose remembers whom it smelled, also creatures that are far away by now."""
    t.game("--saving=deal-crash", killed=True)
    t.game("--saving=deal-again", "--holding=keen_nose")
    a = t.game("--saving=nose")
    b = t.game("--saving=nose-again", "--away=0")
    t.must(told(a, "Left with") == told(b, "Back with"), "with Keen Nose, far from those it smelled, everything is as it was")


def patch(t):
    born(t)
    a = t.game("--saving=fight", "--patch")
    b = t.game("--saving=fight-again")
    t.same(a, b, "In the fight", "a life left before its world was there goes on in the same place")


def fight(t):
    born(t)
    a = t.game("--saving=fight")
    before = open(t.path(), "rb").read()
    b = t.game("--saving=fight-again")
    t.must(told(a, "Left with") == told(b, "Back with"), "closed in a fight, everything is exactly as it was")
    t.same(a, b, "In the fight", "the fight waited")
    open(t.path(), "wb").write(before)
    t.game("--saving=fight-waits")


def talk(t):
    born(t)
    a = t.game("--saving=talk", killed=True)
    b = t.game("--saving=talk-again", "--away=0")
    t.same(a, b, "Posy", "killed as soon as somebody answered, the answer stands")


def work(t):
    born(t)
    a = t.game("--saving=work")
    b = t.game("--saving=work-again")
    t.same(a, b, "At the bench", "closed in the middle of work, it goes on where it was")
    t.same(a, b, "Sworn", "and so are the oaths, with how near they are to being broken")
    a = t.game("--saving=pick")
    b = t.game("--saving=pick-again")
    t.same(a, b, "By the herb", "so does picking an herb")
    t.game("--saving=picked")


def fallen(t):
    born(t)
    left = int(told(t.game("--saving=fall"), "Hour left:"))
    after = int(told(t.game("--saving=fallen-again", "--away=600"), "Hour left:"))
    t.must(595 <= left - after <= 602, f"ten minutes away take ten minutes of the hour: {left} s, then {after} s")
    look = t.game("--saving=look", "--away=0"); t.must(any("Fallen," in l and "left" in l for l in look), "the start screen tells how much is left")
    look = t.game("--saving=look", "--away=8000"); t.must(any("run out" in l for l in look), "and that the hour ran out")
    a = t.game("--saving=drift", "--away=8000")
    b = t.game("--saving=draw", "--away=8000", killed=True)
    t.same(a, b, "In the Drift", "closed in the Drift, the same life ends again, and is counted once")
    c = t.game("--saving=draw-again")
    t.same(b, c, "Drawn", "killed while the wheel turned, the same race and the same birthrights are back")
    d = t.game("--saving=wake")
    t.same(b, d, "Drawn", "and once more")
    t.must(told(t.game("--saving=back", "--away=0"), "Back with") == told(d, "Left with"), "the next life goes on where it was")


def crash(t):
    undone = []
    for at in (7, 23.3, 41, 55.5):
        t.game("--play=100", f"--crash={at}", *(["--continue", "--away=0"] if undone else []), killed=True)
        lines = t.game("--play=0", "--continue", "--away=0")
        undone.append(at - float(re.search(r"Played ([\d.]+) s", next(l for l in lines if l.startswith("Played")))[1]))
    t.must(max(undone) <= 5.6, f"killed four times, it undid at most five seconds: {[round(u, 1) for u in undone]} (rounded to whole seconds played)")


def seal(body):
    return body + hashlib.sha256(body).digest()


class Files:
    """The two files of a soul, as they were and with something wrong."""

    def __init__(self, t):
        born(t); self.t = t; self.good, self.before = (open(t.path(n), "rb").read() for n in ("soul.sav", "soul.before.sav"))
        self.damaged = self.good[:300] + bytes([self.good[300] ^ 1]) + self.good[301:]
        self.newer = seal(self.good[:9] + struct.pack("<H", struct.unpack("<H", self.good[9:11])[0] + 1) + self.good[11:-32])

    def put(self, now, then):
        shutil.rmtree(self.t.path("earlier"), ignore_errors=True)
        for name, content in (("soul.sav", now), ("soul.before.sav", then)):
            with open(self.t.path(name), "wb") as f: f.write(content)

    def aside(self):
        return sorted(open(f, "rb").read() for f in self.t.aside())


def unreadable(t):
    f = Files(t)
    for bad, word in ((f.damaged, "damaged"), (f.newer, "newer version")):
        f.put(bad, f.before)
        look = t.game("--saving=look"); t.must(any(word in l for l in look) and any("good copy" in l for l in look), f"a save that is {word} is told, and the copy before it offered")
        t.must(open(t.path(), "rb").read() == bad and not t.aside(), "only looking changes nothing")
        t.game("--saving=back"); t.must(f.aside() == [bad], "after going on from the copy, the bad file is kept as it was")
    f.put(f.damaged, f.newer); look = t.game("--saving=look"); t.must("Buttons: new close" in look, "with both files unreadable, only a new soul is offered")
    t.game("--saving=new-deal"); t.must(f.aside() == sorted([f.damaged, f.newer]), "and both are kept")


def anew(t):
    f = Files(t)
    t.game("--saving=new"); t.must(open(t.path(), "rb").read() == f.good and not t.aside(), "a new soul that was never born replaces nothing")
    t.game("--saving=new-deal"); t.must(f.aside() == sorted([f.good, f.before]), "one that was sets the old soul aside")
    f.put(f.good, f.before); t.game("--saving=full")


def before_things(t):
    """A soul saved in the middle of a fight by the game as it was before a life carried anything (dev 2663fd2)."""
    os.makedirs(t.folder); shutil.copy(os.path.join(HERE, "../../tests/Soulbound.Rules.Tests/saves/played-before-things.sav"), t.path()); old = open(t.path(), "rb").read()
    t.game("--saving=old-asked", "--away=0"); t.must(open(t.path(), "rb").read() == old, "closed without an answer, nothing has changed")
    a = t.game("--saving=old-armed", "--away=0")
    t.must(any(l.startswith("Kept: human, 60.000 HP, skills ember_bolt power_strike tactical_retreat, at ") for l in a), "and it has the health and skills it had")
    t.must(told(a, "Holds a") == "warhammer", "with the weapon it picked")
    t.must(told(t.game("--saving=back", "--away=0"), "Back with") == told(a, "Left with"), "it isn't asked again")


def windows(t):
    born(t); other = t.game("--play=1000000", "--continue", wait=False)
    try:
        for line in other.stdout:
            if line.startswith("Back as"): break
        look = t.game("--saving=look"); t.must("Buttons: again close" in look, "a second window won't touch the soul while the first is open")
    finally:
        other.kill(); other.wait()
    t.game("--saving=again")


def server_map(t):
    """The two-player server only has a copy of the land, the creatures and the player's numbers. It must be the one this game would write."""
    os.makedirs(t.folder, exist_ok=True); now = t.path("sunfields.json"); t.game(f"--map={now}", folder="none")   # with a soul the land stays empty until the birth
    kept = os.path.join(HERE, "..", "..", "server", "played", "sunfields.json")
    with open(now, encoding="utf-8") as a, open(kept, encoding="utf-8") as b: t.must(a.read().replace("\r\n", "\n") == b.read().replace("\r\n", "\n"), "server/played/sunfields.json is what this game would write (if not, write it again with --map=FILE)")
    mine, theirs = solid(t.path("sunfields.solid")), solid(kept.replace(".json", ".solid")); t.must(mine[0] == theirs[0], "server/played/sunfields.solid has the same shapes in the same order as this game would write")
    off = max((abs(a - b) for a, b in zip(mine[1], theirs[1])), default=0); steps = max((abs(a - b) for a, b in zip(mine[2], theirs[2])), default=0)
    t.must(len(mine[1]) == len(theirs[1]) and len(mine[2]) == len(theirs[2]) and off <= 1e-5 and steps <= 1, f"and every number in it is the same to a hundredth of a millimeter (off by {off * 1000:.4f} mm and {steps} steps)")   # another machine rounds the last digit differently


def solid(file):
    """What Solids.Write in src/Soulbound.World puts into a file: its counts and corners, its lengths, and the points as steps of their shape's size."""
    with gzip.open(file) as f: data = f.read()
    at, whole, lengths, steps = 0, [], [], []

    def take(kind, n=1):
        nonlocal at
        got = struct.unpack_from(f"<{n}{kind}", data, at); at += struct.calcsize(f"<{n}{kind}"); return got

    def count(): whole.append(take("i")[0]); return whole[-1]
    count()
    for _ in range(count()):
        lengths.extend(take("f", 6)); steps.extend(take("H", 3 * count()))
        for _ in range(count()):
            corner = shift = 0
            while True:
                byte = data[at]; at += 1; corner |= (byte & 127) << shift; shift += 7
                if byte < 128: break
            whole.append(corner)
    for _ in range(count()): count(); lengths.extend(take("f", 12))
    for _ in range(count()): lengths.extend(take("f", 5))
    for _ in range(count()): lengths.extend(take("f", 4))
    if at != len(data): raise ValueError(f"{file} has {len(data) - at} bytes too many")
    return whole, lengths, steps


# No run leaves in the Drift: it begins anew on coming back, on purpose, so the bot's times would differ. When a change to fights moves the falls,
# "rebirths" may need new moments: some while fallen (now 24 s) and none in the Drift after it (now about 27 to 34 s and 84 to 89 s). A part that prints no "Left with" ended in the Drift. SavingTrials leaves in the Drift itself.
TESTS = [
    ("server_map", server_map),
    whole("fights", 100, [13.5, 33, 61.2, 80]), whole("skills", 80, [7.7, 20, 31, 44.4, 60], "--spells"), whole("rebirths", 100, [14, 18, 24, 38, 50, 58, 80, 94], "--careless"),
    whole("rescues", 90, [10, 21, 40, 55], "--careless", "--rescue"), whole("rewind", 50, [6, 21, 33], "--gift=rewind", "--race=elf", "--spells"), whole("slime", 50, [9, 25, 38], "--gift=borrowed_time", "--race=slime", "--careless"),
    whole("bow", 60, [8.3, 20, 37.7], "--weapon=bow"), whole("heavies", 40, [9, 11.4, 13.8, 16.2, 18.6, 21], "--heavies=full", catches="while charging a heavy attack"), ("before_things", before_things),
    ("world", world), ("nose", nose), ("patch", patch), ("fight", fight), ("talk", talk), ("work", work), ("fallen", fallen), ("crash", crash), ("unreadable", unreadable), ("anew", anew), ("windows", windows),
]


def main():
    ask = argparse.ArgumentParser(); ask.add_argument("--godot", default=os.environ.get("GODOT", "godot")); ask.add_argument("--only"); ask.add_argument("--keep"); ask.add_argument("--quiet", action="store_true"); asked = ask.parse_args()
    room = asked.keep or tempfile.mkdtemp(prefix="soulbound-saves-"); os.makedirs(room, exist_ok=True); begun = time.time(); failed = []

    def play(item):
        t = Test(item[0], room, asked.godot)
        try:
            item[1](t); return t, None
        except Exception as e:
            return t, f"{type(e).__name__}: {e}"

    with concurrent.futures.ThreadPoolExecutor(max(2, min(6, os.cpu_count() or 2))) as pool:
        # The other hand-played tests begin with the life this one leaves.
        first = pool.submit(play, ("birth", birth)); rest = [i for i in TESTS if asked.only is None or i[0] in asked.only.split(",")]
        bots = [pool.submit(play, i) for i in rest if i[1].__name__ == "test" or i[0] == "crash"]; first.result(); hands = [pool.submit(play, i) for i in rest if i[1].__name__ != "test" and i[0] != "crash"]
        for t, wrong in (done.result() for done in [first, *bots, *hands]):
            print(f"{'FAIL' if wrong else 'ok  '} {t.name}{': ' + wrong if wrong else ''}")
            if wrong or not asked.quiet: print("\n".join(t.log))
            if wrong: failed.append(t.name)
    if not asked.keep: shutil.rmtree(room, ignore_errors=True)
    print(f"{'Failed: ' + ', '.join(failed) if failed else 'Everything came back.'} {time.time() - begun:.0f} s"); return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
