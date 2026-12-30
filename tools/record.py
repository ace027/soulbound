#!/usr/bin/env python3
"""Films staged shots of the game for videos and joins them into one MP4.

    python tools/record.py --godot PATH_TO_GODOT valley:4 run:4 fight:8 -o out/clips/sample.mp4
    python tools/record.py --godot PATH_TO_GODOT --shape upright fight:12 -o out/clips/short.mp4

A shot is a name and, if wanted, its length in seconds. The names are in client/game/scripts/Clips.cs.
Every shot is also kept on its own in a folder beside the video, ready for an editor.
Needs ffmpeg. Build and import the game first (client/game/README.md). The game hardly has any sound yet, so clips are silent unless --sound is given.
"""
import argparse, os, re, shutil, socket, subprocess, sys, tempfile, time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

# Godot takes a movie's size from the project's settings and ignores --resolution. This file overrides them, only while filming.
OVERRIDE = "override.cfg"
MARK = "; Written by tools/record.py and removed when it ends. Safe to delete.\n"


# Two games of the two-player test, filmed at once and shown next to each other, or one above the other in an upright video.
PAIRS = "two-"
# Of these only the first game is shown, in the whole picture.
WHOLE = {"two-heroes", "two-stand", "two-friends"}
PLAYERS = [["--seat=1", "--name=Ada", "--race=human"], ["--seat=2", "--name=Brom", "--race=elf"]]


def halved(shot):
    name = shot.split(":")[0]
    return name.startswith(PAIRS) and name not in WHOLE


def film(shot, number, args, width, height, raw, folder):
    name = shot.split(":")[0]
    pair = name.startswith(PAIRS)
    games = []
    if pair:
        with socket.socket() as free:
            free.bind(("127.0.0.1", 0))
            port = free.getsockname()[1]
    for seat in range(2 if pair else 1):
        movie = raw / f"{number}-{seat}.avi"
        hidden = seat == 1 and name in WHOLE
        shown = ["--headless"] if hidden else ["--position", args.position, "--write-movie", str(movie), "--disable-vsync"]
        command = [args.godot, "--path", str(args.game), *shown, "--fixed-fps", str(args.fps), "--", f"--clip={shot}", f"--clip-fps={args.fps}"]
        if args.hud:
            command.append("--hud")
        if args.every > 1:
            command.append(f"--clip-every={args.every}")
        if pair:
            command += [*PLAYERS[seat], f"--seat-port={port}"]
        if sys.platform.startswith("linux") and not os.environ.get("DISPLAY") and not hidden:
            command = ["xvfb-run", "-a", "-s", f"-screen 0 {width}x{height}x24", *command]
        log = open(raw / f"{number}-{seat}.log", "w+", encoding="utf-8", errors="replace")
        games.append((subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT), log, None if hidden else movie))
    # If one of two games ends early, the other one would wait for it.
    while any(g.poll() is None for g, _, _ in games):
        if any(g.poll() for g, _, _ in games):
            for g, _, _ in games:
                g.kill()
        time.sleep(0.2)
    seen, cuts = [], []
    for game, log, movie in games:
        log.seek(0)
        said = log.read()
        log.close()
        frames = re.search(r"^CLIP (\d+) (\d+)", said, re.M)
        if game.returncode or not frames:
            raise SystemExit(f"{shot} was not filmed (exit code {game.returncode}):\n{said[-3000:]}")
        first, last = map(int, frames.groups())
        if movie:
            seen.append(movie)
            cuts.append(f"trim=start_frame={first}:end_frame={last + 1},setpts=PTS-STARTPTS")
    done = folder / f"{number:02}-{name}.mp4"
    last_step = "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p"
    if len(seen) == 2:
        side = "hstack" if args.shape == "wide" else "vstack"
        line = "x=iw/2-2:y=0:w=4:h=ih" if args.shape == "wide" else "x=0:y=ih/2-2:w=iw:h=4"
        picture = ["-filter_complex", f"[0:v]{cuts[0]}[a];[1:v]{cuts[1]}[b];[a][b]{side}=inputs=2:shortest=1,drawbox={line}:color=black:t=fill,{last_step}"]
    else:
        picture = ["-vf", f"{cuts[0]},{last_step}"]
    sound = ["-af", f"atrim=start={first / args.fps}:end={(last + 1) / args.fps},asetpts=PTS-STARTPTS", "-c:a", "aac", "-b:a", "192k"] if args.sound and len(seen) == 1 else ["-an"]
    subprocess.run(["ffmpeg", "-v", "error", "-y", *(x for m in seen for x in ("-i", str(m))), *sound, *picture,
                    "-c:v", "libx264", "-preset", "medium", "-crf", str(args.crf), "-r", str(args.fps),
                    "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-movflags", "+faststart", str(done)], check=True)
    for movie in seen:
        movie.unlink()
    print(f"{shot}: {(last + 1 - first) / args.fps:.1f} s", flush=True)
    return done


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("shots", nargs="+", metavar="NAME[:SECONDS]")
    p.add_argument("-o", "--out", type=Path, required=True)
    p.add_argument("--godot", default=os.environ.get("GODOT", "godot"))
    p.add_argument("--game", type=Path, default=Path(__file__).resolve().parent.parent / "client" / "game", help="another copy of the game, for example an older version")
    p.add_argument("--shape", choices=["wide", "upright"], default="wide", help="upright is for YouTube Shorts")
    p.add_argument("--size", type=int, default=1080, help="the shorter side in pixels")
    p.add_argument("--fps", type=int, default=60)
    p.add_argument("--crf", type=int, default=16, help="lower is better and larger")
    p.add_argument("--hud", action="store_true", help="keep the on-screen display")
    p.add_argument("--sound", action="store_true", help="keep the sound of the game; not for two games side by side")
    p.add_argument("--every", type=int, default=1, help="draw only every Nth picture: a quick look at the staging where drawing is slow")
    p.add_argument("--jobs", type=int, default=1, help="shots to film at the same time")
    p.add_argument("--position", default="0,0", help="where the window opens; 6000,100 keeps it off most screens")
    args = p.parse_args()
    args.game = args.game.resolve()
    if not shutil.which("ffmpeg"):
        raise SystemExit("ffmpeg is needed.")
    long_side = args.size * 16 // 9 // 2 * 2
    width, height = (long_side, args.size) if args.shape == "wide" else (args.size, long_side)
    if any(map(halved, args.shots)):
        if not all(map(halved, args.shots)):
            raise SystemExit("Shots of two games side by side need a run of their own, because their pictures are half as large.")
        width, height = (width // 2, height) if args.shape == "wide" else (width, height // 2)
    override = args.game / OVERRIDE
    if override.exists() and not override.read_text(encoding="utf-8").startswith(MARK):
        raise SystemExit(f"{override} is already there and isn't from this tool. Move it away first.")
    args.out = args.out.resolve()
    folder = args.out.with_suffix("")
    folder.mkdir(parents=True, exist_ok=True)
    override.write_text(f"{MARK}[display]\nwindow/size/window_width_override={width}\nwindow/size/window_height_override={height}\nwindow/size/borderless=true\n", encoding="utf-8")
    try:
        with tempfile.TemporaryDirectory() as raw, ThreadPoolExecutor(args.jobs) as pool:
            clips = list(pool.map(lambda s: film(s[1], s[0], args, width, height, Path(raw), folder), enumerate(args.shots, 1)))
            order = Path(raw) / "order.txt"
            order.write_text("".join(f"file '{c.as_posix()}'\n" for c in clips), encoding="utf-8")
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "concat", "-safe", "0", "-i", str(order), "-c", "copy", "-movflags", "+faststart", str(args.out)], check=True)
    finally:
        override.unlink(missing_ok=True)
    print(args.out)


if __name__ == "__main__":
    main()
