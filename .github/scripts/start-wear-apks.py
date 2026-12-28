#!/usr/bin/env python3
"""Starts Release APKs on a Wear OS emulator and uses them, as only the shrunk app shows what R8 or the trimmer removed.

start-wear-apks.py <logs folder> <apk> [<apk> ...]

Each app has the template's "Count: 0" and "+1" on its start page. The script taps "+1", expects "Count: 1", then opens the
page behind every other button there and goes back. It fails when the app crashes, shows an error or logs one of
ERROR_LINES. When the emulator reboots meanwhile, the script tries that app once more. A Release app has no automation hooks, so all of this goes through adb: uiautomator reads the texts that the
app gives to screen readers, and `input` taps.

After that it measures the app's memory, and how long cold starts take. <logs folder>/measured.txt has the numbers for budgets.py.

  ANDROID_HOME    the Android SDK
  ANDROID_SERIAL  the emulator to use, if more than one device is connected. ⚠️ The apps are removed from it first.
"""

import os
import pathlib
import re
import statistics
import subprocess
import sys
import time
import xml.etree.ElementTree as ElementTree

SDK = pathlib.Path(os.environ["ANDROID_HOME"])
SUFFIX = ".exe" if os.name == "nt" else ""
ADB = str(SDK / "platform-tools" / f"adb{SUFFIX}")
TAP = "+1"
ERROR_TEXT = "Something went wrong"
ERROR_LINES = ("Unknown Material icon", "Unhandled exception")
STARTS = 10


class Failure(Exception):
    pass


def adb(*arguments):
    result = subprocess.run([ADB, *arguments], capture_output=True, timeout=120)
    return result.stdout.decode("utf-8", "replace")


def shell(command):
    return adb("shell", command)


def running_system():
    """Another value after a reboot, and after a restart of Android alone, which looks the same to the app."""
    return shell("cat /proc/sys/kernel/random/boot_id; pidof system_server").split()


def wait_for_system(seconds=300):
    end = time.monotonic() + seconds
    while shell("getprop sys.boot_completed").strip() != "1" or "package:" not in shell("pm path android"):
        if time.monotonic() > end:
            sys.exit("::error::The watch rebooted and didn't come back.")
        time.sleep(2)
    # Right after a reboot the emulator's graphics can stand still so long that Android ends the app as not responding.
    time.sleep(45)


def package_of(apk):
    tools = max((SDK / "build-tools").glob(f"*/aapt2{SUFFIX}"), key=lambda tool: [int(n) for n in re.findall(r"\d+", tool.parent.name)])
    output = subprocess.run([str(tools), "dump", "packagename", apk], capture_output=True, check=True).stdout
    return output.decode().strip()


class App:
    def __init__(self, apk, logs):
        self.apk = apk
        self.package = package_of(apk)
        self.logs = logs / self.package
        self.logs.mkdir(parents=True, exist_ok=True)
        size = re.findall(r"(\d+)x(\d+)", shell("wm size"))[-1]
        self.width, self.height = int(size[0]), int(size[1])

    def nodes(self):
        """The nodes on the screen with a text or a click, or none while the screen can't be read (it moves)."""
        output = adb("exec-out", "uiautomator dump /dev/tty")
        start, end = output.find("<?xml"), output.rfind("</hierarchy>")
        if start < 0 or end < 0:
            return []

        nodes = []
        for node in ElementTree.fromstring(output[start:end + len("</hierarchy>")]).iter("node"):
            if node.get("package") == self.package:
                left, top, right, bottom = (int(n) for n in re.findall(r"-?\d+", node.get("bounds")))
                texts = [text for text in (node.get("text"), node.get("content-desc")) if text]
                nodes.append((texts, (left + right) // 2, (top + bottom) // 2, node))
        return nodes

    def texts(self):
        return [text for texts, _, _, _ in self.nodes() for text in texts]

    def wait(self, what, condition, seconds=30):
        end = time.monotonic() + seconds
        while True:
            texts = self.texts()
            self.check(texts)
            if texts and condition(texts):
                return texts
            if time.monotonic() > end:
                raise Failure(f"{what} (the screen shows {texts})")
            time.sleep(0.5)

    def check(self, texts=()):
        if self.process() != self.started_process:
            raise Failure("the app crashed")
        if ERROR_TEXT in texts:
            raise Failure(f"the app shows an error: {texts}")

    def process(self):
        return shell(f"pidof {self.package}").strip()

    def buttons(self):
        """The labels and centers of the start page's buttons other than "+1" that are on the screen and not under its round
        edge, and all texts there. A switch is no button."""
        buttons = []
        nodes = self.nodes()
        for _, x, y, node in nodes:
            if node.get("clickable") == "true" and node.get("checkable") != "true" and self.is_reachable(y):
                texts = (part.get("text") or part.get("content-desc") for part in node.iter("node"))
                label = next((text for text in texts if text), TAP)
                if label != TAP:
                    buttons.append((label, x, y))
        return buttons, {text for texts, _, _, _ in nodes for text in texts}

    def is_reachable(self, y):
        return self.height * 0.15 < y < self.height * 0.87

    def scroll(self):
        """Scrolls down by less than a screen. False at the end of the page."""
        before = self.resting_texts()
        x, distance = self.width // 2, self.height // 5
        shell(f"input swipe {x} {self.height // 2 + distance} {x} {self.height // 2 - distance} 400")
        time.sleep(1)
        return self.resting_texts() != before

    def resting_texts(self, seconds=60):
        """The texts and their places once two reads in a row agree: a slow emulator still scrolls a while after the swipe.
        Without the clock, which has no text here and comes back some time later."""
        end = time.monotonic() + seconds
        last = None
        while time.monotonic() < end:
            places = [(texts, y) for texts, _, y, _ in self.nodes() if texts]
            if places and places == last:
                return places
            last = places
        raise Failure("the start page doesn't come to rest")

    def tap(self, label):
        while True:
            for texts, x, y, _ in self.nodes():
                if label in texts and self.is_reachable(y):
                    shell(f"input tap {x} {y}")
                    return
            if not self.scroll():
                raise Failure(f"no '{label}' on the start page")

    def install_and_start(self):
        shell(f"pm uninstall {self.package}")
        adb("logcat", "-c")
        # -g: a permission dialog would cover the app.
        result = adb("install", "-g", self.apk)
        if "Success" not in result:
            raise Failure(f"adb couldn't install it: {result.strip()}")
        self.activity = shell(f"cmd package resolve-activity --brief -c android.intent.category.LAUNCHER {self.package}").split()[-1]
        print(self.start(), flush=True)
        self.started_process = self.process()
        if not self.started_process:
            raise Failure("the app crashed at start-up")

    def start(self):
        """Starts it as the launcher does, which brings a running app back to the front."""
        return shell(f"am start -W -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -n {self.activity}").strip()

    def wait_for_start_page(self):
        """An emulator that has just booted shows its charging screen over the app, and then the watch face."""
        end = time.monotonic() + 90
        while True:
            texts = self.texts()
            self.check(texts)
            if "Count: 0" in texts:
                return
            if time.monotonic() > end:
                raise Failure(f"the start page never showed 'Count: 0' (the screen shows {texts})")
            if not texts:
                self.start()
            time.sleep(0.5)

    def use(self):
        self.install_and_start()
        self.wait_for_start_page()
        self.tap(TAP)
        self.wait("after a tap on '+1' the page doesn't show 'Count: 1'", lambda texts: "Count: 1" in texts)
        print(f"== {self.package}: started, and a tap changed the counter", flush=True)

        opened = set()
        while True:
            buttons, start_page = self.buttons()
            for label, x, y in buttons:
                if label not in opened:
                    opened.add(label)
                    self.open_and_leave(label, x, y, start_page - {label})
            if not self.scroll():
                break

        errors = [line for line in adb("logcat", "-d").splitlines() if any(error in line for error in ERROR_LINES)]
        if errors:
            raise Failure("the app logged errors:\n" + "\n".join(errors[:10]))

    def measure(self):
        """The MB of memory after all of the pages above, and the median of the seconds from a cold start to the first page."""
        # A watch compiles an app as it installs it. One that can't needs more memory and starts slower than any real watch.
        if "status=run-from-apk" in shell(f"dumpsys package dexopt | grep -F -A 2 '[{self.package}]'"):
            raise Failure("the watch couldn't compile it (see dex2oat in the log), so its memory and its start say nothing.")
        memory = int(re.search(r"TOTAL PSS:\s+(\d+)", shell(f"dumpsys meminfo {self.package}"))[1]) * 1024 / 1_000_000
        starts = [self.start_cold() for _ in range(STARTS)]
        print(f"== {self.package}: {memory:.1f} MB, cold starts in s: {[round(start, 2) for start in starts]}", flush=True)
        return {"memory": f"{memory:.1f}", "start": f"{statistics.median(starts):.2f}"}

    def start_cold(self):
        """What Android logs once the app has called reportFullyDrawn (ComposeHost.kt), such as "+1s234ms"."""
        shell(f"am force-stop {self.package}")
        time.sleep(2)
        adb("logcat", "-c")
        self.start()
        end = time.monotonic() + 60
        while time.monotonic() < end:
            drawn = re.search(rf"Fully drawn {re.escape(self.package)}/\S+ \+(?:(\d+)s)?(\d+)ms", adb("logcat", "-d", "-s", "ActivityTaskManager"))
            if drawn:
                return int(drawn[1] or 0) + int(drawn[2]) / 1000
            time.sleep(0.5)
        raise Failure("a cold start never got to the first page")

    def open_and_leave(self, label, x, y, others):
        shell(f"input tap {x} {y}")
        # With the time for what a page does once it is shown, such as reading a sensor.
        time.sleep(2)
        self.wait(f"the button '{label}' opened no page", lambda texts: not others.issubset(texts))
        shell("input keyevent KEYCODE_BACK")
        self.wait(f"Back didn't leave the page '{label}'", others.issubset)
        print(f"== {self.package}: page '{label}'", flush=True)

    def save_logs(self):
        (self.logs / "logcat.txt").write_text(adb("logcat", "-d"), encoding="utf-8")
        screenshot = subprocess.run([ADB, "exec-out", "screencap", "-p"], capture_output=True, timeout=120).stdout
        (self.logs / "screen.png").write_bytes(screenshot)


def try_app(app):
    """What went wrong, or None. The second value tells whether the watch rebooted meanwhile."""
    system = running_system()
    try:
        app.use()
        app.measured = app.measure()
        return None, False
    except Failure as failure:
        return str(failure), running_system() != system
    finally:
        app.save_logs()


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)

    sys.stdout.reconfigure(encoding="utf-8")
    failed = False
    level = shell("getprop ro.build.version.sdk").strip()
    measured = []
    for apk in sys.argv[2:]:
        app = App(apk, pathlib.Path(sys.argv[1]))
        print(f"== {apk}: {app.package}", flush=True)
        failure, has_rebooted = try_app(app)
        if has_rebooted:
            print(f"::warning::{app.package}: the watch rebooted ({failure}). Trying once more.", flush=True)
            wait_for_system()
            failure, has_rebooted = try_app(app)
            if has_rebooted:
                failure = f"the watch rebooted again ({failure})"
                wait_for_system()
        if failure:
            failed = True
            print(f"::error::{app.package}: {failure}. The log and a screenshot are in {app.logs}.", flush=True)
        else:
            measured += [f"wearos-{level}/{pathlib.Path(apk).stem}/{name}={value}" for name, value in app.measured.items()]
    (pathlib.Path(sys.argv[1]) / "measured.txt").write_text("\n".join(measured) + "\n", encoding="utf-8")
    sys.exit(1 if failed else 0)


main()
