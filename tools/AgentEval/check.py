#!/usr/bin/env python3
"""Checks a game an agent wrote for one task of the agent eval set, with Bolt's own CLI.

    python3 tools/AgentEval/check.py tools/AgentEval/tasks/brick-breaker path/to/game [--bolt PATH] [--out result.json]

Runs, in order: bolt check; the commands the task asks for; a start-up run with shots (no runtime error, pictures not
blank); the program's autotest (its lines, ended by itself in time); quitting with scripted keys; credits when asked.
Every run is unattended (--headless --mute --fixed-time --timeout) and nothing is written into the game's folder but what
the game writes itself. Prints one line per check and a score; exit code 0 when every check passes, 1 otherwise.
Needs only Python 3's standard library.
"""

import argparse
import json
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))


def find_bolt(given):
    if given:
        return [given]
    on_path = shutil.which("bolt")
    if on_path:
        return [on_path]
    for name in ("Bolt.Cli", "Bolt.Cli.exe"):
        built = os.path.join(REPO, "tools", "Bolt.Cli", "bin", "Debug", "net10.0", name)
        if os.path.exists(built):
            return [built]
    sys.exit("check.py: bolt was not found: put it on PATH, build the repository (dotnet build), or pass --bolt")


def bolt_json(bolt, args, timeout, program_words=()):
    """Runs bolt with --json (then the program's own words after --) and returns its report, a dict."""
    command = bolt + args + ["--json"] + (["--"] + list(program_words) if program_words else [])
    try:
        done = subprocess.run(command, stdin=subprocess.DEVNULL, capture_output=True, text=True, timeout=timeout)
    except subprocess.TimeoutExpired:
        return {"exit": None, "result": "check-timeout", "output": "", "log": "bolt did not end in time"}
    try:
        report = json.loads(done.stdout)
    except ValueError:
        return {"exit": done.returncode, "result": "no-json", "output": done.stdout, "log": done.stderr}
    report.setdefault("exit", done.returncode)
    return report


def png_colours(path, limit=64):
    """The number of distinct colours in a PNG Bolt saved (8-bit RGB or RGBA, not interlaced), up to limit."""
    with open(path, "rb") as f:
        data = f.read()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        return 0
    pos, idat, width, height, kind = 8, b"", 0, 0, 2
    while pos < len(data):
        length, tag = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + length]
        if tag == b"IHDR":
            width, height, depth, kind = struct.unpack(">IIBB", body[:10])
            if depth != 8 or kind not in (2, 6):
                return limit  # not a format this reads: do not fail the game for it
        elif tag == b"IDAT":
            idat += body
        pos += 12 + length
    raw = zlib.decompress(idat)
    bpp = 3 if kind == 2 else 4
    stride = width * bpp
    previous = bytearray(stride)
    colours = set()
    for y in range(height):
        row = bytearray(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
        filt = raw[y * (stride + 1)]
        for i in range(stride):
            a = row[i - bpp] if i >= bpp else 0
            b = previous[i]
            c = previous[i - bpp] if i >= bpp else 0
            if filt == 1:
                row[i] = (row[i] + a) & 255
            elif filt == 2:
                row[i] = (row[i] + b) & 255
            elif filt == 3:
                row[i] = (row[i] + (a + b) // 2) & 255
            elif filt == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                row[i] = (row[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        for x in range(0, stride, bpp * 4):  # every fourth pixel is enough
            colours.add(bytes(row[x:x + 3]))
            if len(colours) >= limit:
                return limit
        previous = row
    return len(colours)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("task", help="the task folder (with task.json)")
    parser.add_argument("game", help="the folder with the game's main.bb")
    parser.add_argument("--bolt", help="the bolt command (default: bolt on PATH, else the repository's build)")
    parser.add_argument("--out", help="also write the results as JSON to this file")
    options = parser.parse_args()

    with open(os.path.join(options.task, "task.json"), encoding="utf-8") as f:
        task = json.load(f)
    bolt = find_bolt(options.bolt)
    main_bb = os.path.abspath(os.path.join(options.game, "main.bb"))
    checks = []

    def record(name, ok, detail=""):
        checks.append({"check": name, "pass": bool(ok), "detail": detail})
        print(("PASS " if ok else "FAIL ") + name + (": " + detail if detail else ""))

    if not os.path.exists(main_bb):
        record("main.bb exists", False, main_bb)
        return finish(task, options, checks)

    # 1. It compiles. Warnings are counted, not failed.
    report = bolt_json(bolt, ["check", main_bb], 120)
    errors = report.get("errors") or []
    record("compiles", report.get("exit") == 0,
           f"{len(report.get('warnings') or [])} warnings" if report.get("exit") == 0 else
           "; ".join(e.get("message", "") for e in errors)[:300] or report.get("log", "")[:300])
    if report.get("exit") != 0:
        return finish(task, options, checks)
    missing = report.get("missing") or []
    if missing:
        record("uses only implemented commands", False, ", ".join(missing))

    # 2. The commands the task asks for appear in the source.
    source = ""
    for root, _, files in os.walk(options.game):
        for name in files:
            if name.lower().endswith(".bb"):
                with open(os.path.join(root, name), encoding="utf-8", errors="replace") as f:
                    source += f.read() + "\n"
    absent = [c for c in task.get("commands", []) if not re.search(r"\b" + re.escape(c) + r"\b", source, re.I)]
    record("uses the commands the task asks for", not absent, "missing " + ", ".join(absent) if absent else "")

    shots = tempfile.mkdtemp(prefix="bolt-eval-")
    try:
        # 3. It starts, runs 300 frames without a runtime error, and draws something.
        report = bolt_json(bolt, ["run", main_bb, "--headless", "--mute", "--fixed-time", "--frames", "300",
                                  "--shot", "60,300", "--shot-dir", shots, "--timeout", "120"], 180)
        record("starts and runs 300 frames", report.get("result") in ("frame-limit", "ended") and report.get("exit") == 0,
               describe(report))
        pictures = sorted(os.path.join(shots, n) for n in os.listdir(shots) if n.endswith(".png"))
        blank = [os.path.basename(p) for p in pictures if png_colours(p) < 2]
        record("draws something", pictures and not blank,
               f"{len(pictures)} shots in {shots}" + (", blank: " + ", ".join(blank) if blank else ""))

        # 4. Its autotest plays to the end by itself and prints the lines the task asks for.
        auto = task["autotest"]
        report = bolt_json(bolt, ["run", main_bb, "--headless", "--mute", "--fixed-time", "--frames", str(auto["frames"]),
                                  "--timeout", "300"], 400, ["autotest"])
        output = report.get("output", "")
        record("autotest ends by itself", report.get("result") == "ended" and report.get("exit") == 0, describe(report))
        for pattern in auto.get("expect", []):
            record(f"autotest prints /{pattern}/", re.search(pattern, output) is not None)

        # 5. Esc (as the task describes it) ends the program.
        quit_check = task.get("quit")
        if quit_check:
            script = os.path.join(shots, "quit.txt")
            with open(script, "w", encoding="utf-8") as f:
                f.write(quit_check["input"])
            report = bolt_json(bolt, ["run", main_bb, "--headless", "--mute", "--fixed-time", "--frames",
                                      str(quit_check["frames"]), "--input", script, "--timeout", "120"], 180)
            record("quits with the keys the task names", report.get("result") == "ended" and report.get("exit") == 0,
                   describe(report))
    finally:
        if os.path.exists(os.path.join(shots, "quit.txt")):
            os.remove(os.path.join(shots, "quit.txt"))
        print(f"shots kept in {shots}")

    # 6. Credits: CREDITS.md, and LICENSE.txt and AUTHOR.txt beside each downloaded work.
    if task.get("credits"):
        record("CREDITS.md exists", os.path.exists(os.path.join(options.game, "CREDITS.md")))
        media = os.path.join(options.game, "media")
        if os.path.isdir(media):
            works = [w for w in os.listdir(media) if os.path.isdir(os.path.join(media, w))]
            bad = [w for w in works if not all(os.path.exists(os.path.join(media, w, n)) for n in ("LICENSE.txt", "AUTHOR.txt"))]
            record("each media/<work> has LICENSE.txt and AUTHOR.txt", not bad, ", ".join(bad))

    return finish(task, options, checks)


def describe(report):
    text = f"exit {report.get('exit')}, {report.get('result')}"
    if report.get("frames") is not None:
        text += f", {report.get('frames')} frames"
    errors = report.get("errors") or []
    if errors:
        e = errors[0]
        text += f"; {os.path.basename(e.get('file') or '')}({e.get('line')}): {e.get('message')}"
    return text


def finish(task, options, checks):
    passed = sum(1 for c in checks if c["pass"])
    print(f"{task.get('title', options.task)}: {passed}/{len(checks)} checks pass")
    if options.out:
        with open(options.out, "w", encoding="utf-8") as f:
            json.dump({"task": os.path.basename(os.path.normpath(options.task)), "game": os.path.abspath(options.game),
                       "passed": passed, "total": len(checks), "checks": checks}, f, indent=2)
    return 0 if checks and passed == len(checks) else 1


if __name__ == "__main__":
    sys.exit(main())
