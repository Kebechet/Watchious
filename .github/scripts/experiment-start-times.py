"""Starts the apps in <folder>/<name>/*.app in turns, and prints each start's time to the first screen, the processor time that the
app took, and how long a fixed calculation took on this machine right before."""
import json, pathlib, plistlib, re, statistics, subprocess, sys, time

ROUNDS = 12


def simctl(*arguments, check=True):
    return subprocess.run(["xcrun", "simctl", *arguments], check=check, stdout=subprocess.PIPE, text=True).stdout


def calibrate():
    start = time.perf_counter()
    total = 0
    for number in range(3_000_000):
        total += number * number
    return round((time.perf_counter() - start) * 1000)


def first_screen(bundle_id, process):
    marks = {}
    for _ in range(5):
        time.sleep(4)
        for line in simctl("spawn", "booted", "log", "show", "--last", "1m", "--signpost", "--style", "ndjson",
                           "--predicate", f"subsystem == '{bundle_id}'").splitlines():
            entry = json.loads(line)
            if entry.get("processID") != process:
                continue
            if entry.get("signpostName") == "Phase":
                phase, milliseconds = entry["eventMessage"].split()
                marks[f"to{phase}"] = int(milliseconds)
            if entry.get("signpostName") == "First screen":
                marks["wall"] = int(entry["eventMessage"].split()[0])
        if "wall" in marks:
            return marks
    return None


def cpu_ms(process):
    text = subprocess.run(["ps", "-o", "time=", "-p", str(process)], stdout=subprocess.PIPE, text=True).stdout.strip()
    minutes, seconds = text.rsplit(":", 1)
    return round((int(minutes.split(":")[-1]) * 60 + float(seconds)) * 1000)


devices = json.loads(simctl("list", "devices", "available", "-j"))["devices"]
watch = next(d["udid"] for runtime in sorted(devices, reverse=True) if "watchOS" in runtime for d in devices[runtime])
simctl("boot", watch, check=False)
simctl("bootstatus", watch, "-b")
time.sleep(60)
apps = {folder.name: next(folder.glob("*.app")) for folder in sorted(pathlib.Path(sys.argv[1]).iterdir())}
names = list(apps)
results = {name: [] for name in names}
for round_number in range(ROUNDS):
    turn = round_number % len(names)
    for name in names[turn:] + names[:turn]:
        app = apps[name]
        bundle_id = plistlib.loads((app / "Info.plist").read_bytes())["CFBundleIdentifier"]
        simctl("install", "booted", str(app))
        for start in ("first", "second"):
            calculation = calibrate()
            process = int(re.search(r": (\d+)", simctl("launch", "--terminate-running-process", "booted", bundle_id))[1])
            marks = first_screen(bundle_id, process)
            row = dict(round=round_number, app=name, start=start, cpu=cpu_ms(process), calculation=calculation)
            if marks is not None:
                row.update(load=marks["to1"], host=marks["to2"] - marks["to1"], runtime=marks["to3"] - marks["to2"],
                           csharp=marks["to4"] - marks["to3"], drawing=marks["wall"] - marks["to4"], wall=marks["wall"])
                results[name].append(row)
            print(json.dumps(row), flush=True)
for start in ("first", "second"):
    for name in names:
        rows = [row for row in results[name] if row["start"] == start]
        for key in ("load", "host", "runtime", "csharp", "drawing", "wall", "cpu", "calculation"):
            values = sorted(row[key] for row in rows)
            print(f"SUMMARY {start:6} {name} {key:11} n={len(values)} min={values[0]} median={statistics.median(values):.0f} max={values[-1]}")
