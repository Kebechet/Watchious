#!/usr/bin/env python3
"""Measures the Counter sample in the watchOS simulator that is open, and prints one number.

measure-watch-app.py start  <Release build of the app>   seconds from the start of the process to its first screen
measure-watch-app.py memory <Debug build of the app>     MB after taps and pages, by the launch arguments that only a Debug build has,
                                                         with the freed memory that the app keeps for reuse

The time is the median of several starts, which the app itself marks in the log (platforms/watchOS/Host/AppStart.swift).
"""

import json
import pathlib
import plistlib
import re
import statistics
import subprocess
import sys
import time

STARTS = 10
# Starts whose first screen the log doesn't show, which a busy machine has now and then.
UNMARKED_STARTS = 2
PAGES = ["/history", "/controls", "/text", "/images", "/cards", "/week", "/gauges", "/sliders", "/tabs", "/settings"]


def simctl(*arguments):
    return subprocess.run(["xcrun", "simctl", *arguments], check=True, stdout=subprocess.PIPE, text=True).stdout


def launch(bundle_id, *arguments):
    output = simctl("launch", "--terminate-running-process", "booted", bundle_id, *arguments)
    return re.search(r": (\d+)", output)[1]


def show_log(*arguments):
    return simctl("spawn", "booted", "log", "show", "--last", "1m", *arguments).splitlines()


def wait_for_first_screen(bundle_id, process):
    for _ in range(5):
        time.sleep(4)
        for line in show_log("--signpost", "--style", "ndjson", "--predicate", f"subsystem == '{bundle_id}'"):
            entry = json.loads(line)
            if entry.get("signpostName") == "First screen" and entry["processID"] == process:
                return int(entry["eventMessage"].split()[0])
    return None


def measure_start(bundle_id):
    times = []
    unmarked = 0
    while len(times) < STARTS:
        process = int(launch(bundle_id))
        milliseconds = wait_for_first_screen(bundle_id, process)
        if milliseconds is not None:
            times.append(milliseconds)
            continue
        unmarked += 1
        print(f"::warning::A start of {bundle_id} didn't mark its first screen within 20 seconds. The end of its log:", file=sys.stderr)
        print("\n".join(show_log("--style", "compact", "--predicate", f"processIdentifier == {process}")[-40:]), file=sys.stderr)
        if unmarked > UNMARKED_STARTS:
            sys.exit(f"{unmarked} starts didn't mark their first screen.")
    print(f"Starts in ms: {times}", file=sys.stderr)
    return f"{statistics.median(times) / 1000:.2f}"


def measure_memory(bundle_id):
    steps = ["%2B1"] * 30
    for page in PAGES:
        steps += [f"%3Copen%3E{page}", "%3Cwait%3E", "%3Cback%3E"]
    process = launch(bundle_id, *(f"--watchious-click={step}" for step in steps))
    # A second for each step, and three more for a wait.
    time.sleep(len(steps) + 3 * len(PAGES) + 15)
    output = subprocess.run(["footprint", "-f", "bytes", process], check=True, stdout=subprocess.PIPE, text=True).stdout
    print(output, file=sys.stderr)
    # What malloc has freed is either still dirty or already marked as reclaimable, and which of them differs from run to run:
    # https://github.com/Kebechet/Watchious/issues/373
    dirty, reclaimable = re.search(r"^\s*(\d+) B\s+\d+ B\s+(\d+) B\s+\d+\s+TOTAL$", output, re.MULTILINE).groups()
    return f"{(int(dirty) + int(reclaimable)) / 1_000_000:.1f}"


def main():
    measures = {"start": measure_start, "memory": measure_memory}
    if len(sys.argv) != 3 or sys.argv[1] not in measures:
        sys.exit(__doc__)

    app = sys.argv[2]
    simctl("install", "booted", app)
    print(measures[sys.argv[1]](plistlib.loads((pathlib.Path(app) / "Info.plist").read_bytes())["CFBundleIdentifier"]))


main()
