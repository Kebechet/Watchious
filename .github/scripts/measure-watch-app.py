#!/usr/bin/env python3
"""Measures the Counter sample in the watchOS simulator that is open, and prints one number.

measure-watch-app.py start  <Release build of the app>   seconds from the start of the process to its first screen
measure-watch-app.py memory <Debug build of the app>     MB after taps and pages, by the launch arguments that only a Debug build has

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
PAGES = ["/history", "/controls", "/text", "/images", "/cards", "/week", "/gauges", "/sliders", "/tabs", "/settings"]


def simctl(*arguments):
    return subprocess.run(["xcrun", "simctl", *arguments], check=True, stdout=subprocess.PIPE, text=True).stdout


def launch(bundle_id, *arguments):
    output = simctl("launch", "--terminate-running-process", "booted", bundle_id, *arguments)
    return re.search(r": (\d+)", output)[1]


def measure_start(bundle_id):
    processes = []
    for _ in range(STARTS):
        processes.append(int(launch(bundle_id)))
        time.sleep(4)
    log = simctl("spawn", "booted", "log", "show", "--last", "5m", "--signpost", "--style", "ndjson", "--predicate", f"subsystem == '{bundle_id}'")
    marks = {}
    for line in log.splitlines():
        entry = json.loads(line)
        if entry.get("signpostName") == "First screen":
            marks[entry["processID"]] = int(entry["eventMessage"].split()[0])
    times = [marks[process] for process in processes if process in marks]
    print(f"Starts in ms: {times}", file=sys.stderr)
    if len(times) < STARTS:
        sys.exit(f"Only {len(times)} of {STARTS} starts marked their first screen.")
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
    footprint = int(re.search(r"Footprint: (\d+) B", output)[1])
    return f"{footprint / 1_000_000:.1f}"


def main():
    measures = {"start": measure_start, "memory": measure_memory}
    if len(sys.argv) != 3 or sys.argv[1] not in measures:
        sys.exit(__doc__)

    app = sys.argv[2]
    simctl("install", "booted", app)
    print(measures[sys.argv[1]](plistlib.loads((pathlib.Path(app) / "Info.plist").read_bytes())["CFBundleIdentifier"]))


main()
