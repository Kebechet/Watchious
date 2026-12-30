"""Opens the sign-in page in each app of <folder>, with pictures in <pictures>, and prints what C# got."""
import os, pathlib, plistlib, subprocess, sys, time


def simctl(*arguments, check=True, **environment):
    return subprocess.run(["xcrun", "simctl", *arguments], check=check, stdout=subprocess.PIPE, text=True, env=os.environ | environment).stdout


pictures = pathlib.Path(sys.argv[2])
pictures.mkdir(parents=True, exist_ok=True)
for folder in sorted(pathlib.Path(sys.argv[1]).iterdir()):
    app = next(folder.glob("*.app"))
    bundle_id = plistlib.loads((app / "Info.plist").read_bytes())["CFBundleIdentifier"]
    simctl("install", "booted", str(app))
    data = pathlib.Path(simctl("get_app_container", "booted", bundle_id, "data").strip())
    result = data / "Documents/sign-in.txt"
    result.parent.mkdir(parents=True, exist_ok=True)
    result.write_text("")
    log = pictures / f"{folder.name}-dyld.txt"
    simctl("launch", "--terminate-running-process", f"--stderr={log}", "booted", bundle_id,
           SIMCTL_CHILD_EXPERIMENT_SIGN_IN="1", SIMCTL_CHILD_DYLD_PRINT_LIBRARIES="1")
    time.sleep(15)
    simctl("io", "booted", "screenshot", str(pictures / f"{folder.name}.png"), check=False)
    time.sleep(45)
    simctl("io", "booted", "screenshot", str(pictures / f"{folder.name}-after.png"), check=False)
    for line in result.read_text().splitlines() or ["nothing"]:
        print(f"SIGNIN {folder.name} {line}", flush=True)
    for line in log.read_text(errors="replace").splitlines() if log.exists() else []:
        if "AuthenticationServices" in line or "delayed" in line:
            print(f"DYLD {folder.name} {line[:300]}", flush=True)
    running = bundle_id in simctl("spawn", "booted", "launchctl", "list", check=False)
    print(f"RUNNING {folder.name} {running}", flush=True)
for report in pathlib.Path.home().glob("Library/Logs/DiagnosticReports/Minimal*"):
    print("CRASH", report.name)
