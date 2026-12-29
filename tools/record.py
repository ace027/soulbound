#!/usr/bin/env python3
"""Films staged shots of the game for videos and joins them into one MP4.

    python tools/record.py --godot PATH_TO_GODOT valley:4 run:4 fight:8 -o out/clips/sample.mp4
    python tools/record.py --godot PATH_TO_GODOT --shape upright fight:12 -o out/clips/short.mp4

A shot is a name and, if wanted, its length in seconds. The names are in client/game/scripts/Clips.cs.
Every shot is also kept on its own in a folder beside the video, ready for an editor.
Needs ffmpeg. Build and import the game first (client/game/README.md). The game has no sound yet, so neither do the clips.
"""
import argparse, os, re, shutil, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

# Godot takes a movie's size from the project's settings and ignores --resolution. This file overrides them, only while filming.
OVERRIDE = "override.cfg"
MARK = "; Written by tools/record.py and removed when it ends. Safe to delete.\n"


def film(shot, number, args, width, height, raw, folder):
    movie = raw / f"{number}.avi"
    command = [args.godot, "--path", str(args.game), "--position", args.position,
               "--write-movie", str(movie), "--fixed-fps", str(args.fps), "--disable-vsync", "--", f"--clip={shot}", f"--clip-fps={args.fps}"]
    if args.hud:
        command.append("--hud")
    if args.every > 1:
        command.append(f"--clip-every={args.every}")
    if sys.platform.startswith("linux") and not os.environ.get("DISPLAY"):
        command = ["xvfb-run", "-a", "-s", f"-screen 0 {width}x{height}x24", *command]
    ran = subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")
    frames = re.search(r"^CLIP (\d+) (\d+)", ran.stdout, re.M)
    if ran.returncode or not frames:
        raise SystemExit(f"{shot} was not filmed (exit code {ran.returncode}):\n{ran.stdout[-3000:]}")
    first, last = map(int, frames.groups())
    done = folder / f"{number:02}-{shot.split(':')[0]}.mp4"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(movie), "-an",
                    "-vf", f"trim=start_frame={first}:end_frame={last + 1},setpts=PTS-STARTPTS,scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
                    "-c:v", "libx264", "-preset", "medium", "-crf", str(args.crf), "-r", str(args.fps),
                    "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-movflags", "+faststart", str(done)], check=True)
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
    p.add_argument("--every", type=int, default=1, help="draw only every Nth picture: a quick look at the staging where drawing is slow")
    p.add_argument("--jobs", type=int, default=1, help="shots to film at the same time")
    p.add_argument("--position", default="0,0", help="where the window opens; 6000,100 keeps it off most screens")
    args = p.parse_args()
    args.game = args.game.resolve()
    if not shutil.which("ffmpeg"):
        raise SystemExit("ffmpeg is needed.")
    long_side = args.size * 16 // 9 // 2 * 2
    width, height = (long_side, args.size) if args.shape == "wide" else (args.size, long_side)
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
