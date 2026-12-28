#!/usr/bin/env python3
"""Runs tests/Watchious.Device.Tests on a Wear OS emulator or in the watchOS simulator, and prints their results.

run-device-tests.py wearos  <logs folder> <apk>
run-device-tests.py watchos <logs folder> <app> [simulator UDID or name]

The app runs its tests by itself, in two starts. The first has every permission that can be given from here, and the second none.
In between the app is stopped, so the second also tests what is left after a restart. It fails when a test does, when the app
ends too early and when it takes too long.

  ANDROID_HOME    the Android SDK
  ANDROID_SERIAL  the emulator to use, if more than one device is connected. ⚠️ An installed test app is removed from it first.
"""

import os
import pathlib
import plistlib
import re
import subprocess
import sys
import time

ROOT = pathlib.Path(__file__).resolve().parents[2]
START_SECONDS = 90
RUN_SECONDS = 600


class Failure(Exception):
    pass


class WearOS:
    PACKAGE = "com.kebechet.watchious.devicetests"
    TAG = "WatchiousTests"
    KEYS = {"dim": "KEYCODE_SLEEP", "wake": "KEYCODE_WAKEUP", "stem1": "KEYCODE_STEM_1", "stem2": "KEYCODE_STEM_2"}
    # The watch's settings that the tests need otherwise: a speech engine, and a rate that isn't the usual one.
    SETTINGS = {"tts_default_synth": PACKAGE, "tts_default_rate": "130"}

    def __init__(self, logs, apk):
        sdk = pathlib.Path(os.environ["ANDROID_HOME"])
        self.adb_path = str(sdk / "platform-tools" / ("adb.exe" if os.name == "nt" else "adb"))
        self.logs = logs
        self.apk = apk
        self.settings = {name: self.shell(f"settings get secure {name}").strip() for name in self.SETTINGS}

    def adb(self, *arguments):
        result = subprocess.run([self.adb_path, *arguments], capture_output=True, timeout=180)
        return result.stdout.decode("utf-8", "replace") + result.stderr.decode("utf-8", "replace")

    def shell(self, command):
        return self.adb("shell", command)

    def start(self, number):
        if number == 1:
            self.shell(f"pm uninstall {self.PACKAGE}")
            self.adb("logcat", "-c")
            # -g gives every permission but the one for exact alarms.
            result = self.adb("install", "-g", self.apk)
            if "Success" not in result:
                raise Failure(f"adb couldn't install the app: {result.strip()}")
            self.shell(f"appops set {self.PACKAGE} SCHEDULE_EXACT_ALARM allow")
            for name, value in self.SETTINGS.items():
                self.shell(f"settings put secure {name} {value}")
        else:
            self.shell(f"am force-stop {self.PACKAGE}")
            self.take_permissions()
        self.number = number
        self.launch()

    def launch(self):
        self.shell(f"input keyevent {self.KEYS['wake']}")
        self.shell(f"monkey -p {self.PACKAGE} -c android.intent.category.LAUNCHER 1")

    def take_permissions(self):
        """As if the user had refused them for good: Android then answers a request without showing anything."""
        permissions = self.shell(f"dumpsys package {self.PACKAGE}").split("runtime permissions:")[-1]
        granted = re.findall(r"^\s+(android\.permission[\w.]+): granted=true", permissions, re.M)
        for permission in granted:
            self.shell(f"pm revoke {self.PACKAGE} {permission}; pm set-permission-flags {self.PACKAGE} {permission} user-set user-fixed")

    def lines(self):
        lines = self.adb("logcat", "-d", "-v", "raw", "-s", f"{self.TAG}:I").splitlines()
        start = next((i for i, line in enumerate(lines) if line.startswith(f"START {self.number} ")), len(lines))
        return lines[start:]

    def answer(self, question):
        self.shell(f"input keyevent {self.KEYS[question]}")

    def is_running(self):
        return self.shell(f"pidof {self.PACKAGE}").strip() != ""

    def save_logs(self):
        for name, value in self.settings.items():
            self.shell(f"settings delete secure {name}" if value == "null" else f"settings put secure {name} {value}")
        (self.logs / "logcat.txt").write_text(self.adb("logcat", "-d"), encoding="utf-8")


class WatchOS:
    def __init__(self, logs, app, simulator=""):
        self.logs = logs
        self.app = app
        info = plistlib.loads((pathlib.Path(app) / "Info.plist").read_bytes())
        self.bundle_id = info["CFBundleIdentifier"]
        self.executable = info["CFBundleExecutable"]
        self.simulator = simulator
        self.results = logs / "results.txt"
        self.udid = None

    def start(self, number):
        if number == 2:
            subprocess.run(["xcrun", "simctl", "terminate", self.udid, self.bundle_id], check=True)
            subprocess.run(["xcrun", "simctl", "privacy", self.udid, "revoke", "location", self.bundle_id], check=True)
            self.launch("xcrun", "simctl", "launch", self.udid, self.bundle_id)
            return

        self.install_and_launch()
        if self.wait_for_line().startswith("START 2"):
            # An earlier run stopped half-way.
            subprocess.run(["xcrun", "simctl", "uninstall", self.udid, self.bundle_id], check=True)
            self.install_and_launch()

    def install_and_launch(self):
        output = self.launch("bash", str(ROOT / "src/Watchious.Sdk/tools/run-watch-app.sh"), "simulator", self.app, self.bundle_id, self.simulator)
        self.udid = re.search(r"\(([0-9A-F-]{36})\)\s*$", output)[1]

    def launch(self, *command):
        self.results.write_text("", encoding="utf-8")
        result = subprocess.run(command, env={**os.environ, "SIMCTL_CHILD_WATCHIOUS_TEST_RESULTS": str(self.results)}, stdout=subprocess.PIPE)
        output = result.stdout.decode()
        if result.returncode != 0:
            raise Failure("the simulator couldn't start the app")
        self.process = int(re.search(rf"{re.escape(self.bundle_id)}: (\d+)", output)[1])
        return output

    def wait_for_line(self):
        end = time.monotonic() + START_SECONDS
        while time.monotonic() < end and not self.lines():
            time.sleep(0.5)
        return (self.lines() or [""])[0]

    def lines(self):
        # Without a line that the app hasn't finished yet.
        return self.results.read_text(encoding="utf-8").split("\n")[:-1]

    def answer(self, question):
        raise Failure(f"the simulator can't do '{question}'")

    def is_running(self):
        try:
            os.kill(self.process, 0)
            return True
        except ProcessLookupError:
            return False

    def save_logs(self):
        if self.udid is None:
            return
        # By the process, not by the app's subsystem: a line of Console.WriteLine has none.
        predicate = f"process == '{self.executable}' AND NOT subsystem BEGINSWITH 'com.apple.'"
        log = subprocess.run(
            ["xcrun", "simctl", "spawn", self.udid, "log", "show", "--last", "15m", "--style", "compact", "--predicate", predicate],
            capture_output=True).stdout
        (self.logs / "log.txt").write_bytes(log)
        subprocess.run(["xcrun", "simctl", "uninstall", self.udid, self.bundle_id])


def run(watch, number):
    """Prints the results of one start as they come, and returns how many tests failed."""
    if number > 1:
        # Both watches write preferences to the disk only a moment after an app sets them.
        time.sleep(2)
    watch.start(number)
    started = time.monotonic()
    printed = 0
    failed = 0
    while True:
        is_running = watch.is_running()
        lines = watch.lines()
        for line in lines[printed:]:
            if line.startswith("ASK "):
                watch.answer(line.removeprefix("ASK "))
                continue
            if line.startswith("FAIL "):
                failed += 1
                line = f"::error::{line}"
            print(line, flush=True)
            if line.startswith(f"END {number}:"):
                return failed
        printed = len(lines)

        seconds = time.monotonic() - started
        if not is_running and seconds > 5:
            raise Failure("the app ended before its tests did")
        if not lines and seconds > START_SECONDS:
            raise Failure("the app didn't start its tests")
        if seconds > RUN_SECONDS:
            raise Failure("the tests take too long")
        time.sleep(0.3)


def main():
    platforms = {"wearos": WearOS, "watchos": WatchOS}
    if len(sys.argv) < 4 or sys.argv[1] not in platforms:
        sys.exit(__doc__)

    sys.stdout.reconfigure(encoding="utf-8")
    logs = pathlib.Path(sys.argv[2]).resolve()
    logs.mkdir(parents=True, exist_ok=True)
    watch = platforms[sys.argv[1]](logs, *sys.argv[3:])
    failed = 0
    try:
        for number in (1, 2):
            failed += run(watch, number)
    except Failure as failure:
        failed += 1
        print(f"::error::{failure}", flush=True)
    finally:
        watch.save_logs()
    if failed:
        sys.exit(f"The logs are in {logs}.")


main()
