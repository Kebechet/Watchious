#!/usr/bin/env python3
"""Records src/Watchious.Sdk/build/Watchious.aotprofile, the methods that a Wear OS app on .NET 10 gets compiled ahead of
time on top of .NET's own profile: those of .NET, Blazor and Watchious that the Counter sample runs from its start on and
on a few of its pages.

    ANDROID_SERIAL=<serial> python3 .github/scripts/record-aot-profile.py <work folder>

Run it on an emulator when the start-up budget in CI fails, or after larger changes of the renderer or the Wear OS host.
It needs an awake watch, and installs the sample there in place of the one it may have.

The format of the file: https://github.com/dotnet/runtime/blob/release/10.0/src/mono/mono/profiler/aot.h. Mono finds the
methods by name, so a profile fits every version of an assembly, and what an app doesn't have is left out.
"""

import json
import re
import socket
import struct
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SAMPLE = ROOT / "samples/Watchious.Samples.Counter.App"
PROFILE = ROOT / "src/Watchious.Sdk/build/Watchious.aotprofile"
PAGES = ["controls", "text", "settings", "history", "images", "cards", "sliders", "dialogs"]
PORT = 9977

# The package with Mono's profiler (https://github.com/jonathanpeppers/Mono.Profiler.Android), only for this build.
PROFILER = """<Project>
  <ItemGroup Condition="'$(MSBuildProjectName)' == 'Watchious.Samples.Counter.App' and '$(TargetFramework)' == 'net10.0-android'">
    <PackageReference Include="Mono.AotProfiler.Android" Version="10.0.0-preview1" PrivateAssets="all" />
  </ItemGroup>
</Project>
"""

MAGIC = b"AOTPROFILE"
VERSION = 0x00010000
END, IMAGE, TYPE, GENERIC, METHOD = range(5)
CLASS = 0x12


def adb(*arguments):
    return subprocess.run(["adb", *arguments], check=True, capture_output=True, text=True, encoding="utf-8").stdout


def shell(command):
    return adb("shell", command)


class Profile:
    """The records of a profile by their id: images (name, mvid), types (image, generic, name), generics (types) and
    methods (type, generic, parameters, name, signature)."""

    def __init__(self, data):
        self.records = {}
        self.data = data
        self.at = len(MAGIC)
        if data[: self.at] != MAGIC or self.int() != VERSION:
            sys.exit("That isn't an AOT profile of version 1.0.")

        while (kind := self.byte()) != END:
            identifier = self.int()
            self.records[identifier] = (kind, self.record(kind))

    def record(self, kind):
        if kind == IMAGE:
            return self.string(), self.string()
        if kind == TYPE:
            if self.byte() != CLASS:
                sys.exit("The profile has a type that isn't a class.")
            return self.int(), self.int(), self.string()
        if kind == GENERIC:
            return tuple(self.int() for _ in range(self.int()))
        if kind == METHOD:
            return self.int(), self.int(), self.int(), self.string(), self.string()
        sys.exit(f"The profile has a record of the unknown type {kind}.")

    def byte(self):
        self.at += 1
        return self.data[self.at - 1]

    def int(self):
        self.at += 4
        return struct.unpack_from("<i", self.data, self.at - 4)[0]

    def string(self):
        length = self.int()
        self.at += length
        return self.data[self.at - length : self.at].decode("utf-8")

    def methods(self):
        return [record for kind, record in self.records.values() if kind == METHOD]

    def images(self, identifier):
        """The names of all assemblies that a type, or the types of a generic, are from."""
        if identifier == -1:
            return set()
        kind, record = self.records[identifier]
        if kind == TYPE:
            return {self.records[record[0]][1][0]} | self.images(record[1])
        return set().union(*(self.images(argument) for argument in record))

    def text(self, identifier):
        """A type, or the types of a generic, as a text that is the same in every profile."""
        if identifier == -1:
            return ""
        kind, record = self.records[identifier]
        if kind == TYPE:
            return f"[{self.records[record[0]][1][0]}]{record[2]}<{self.text(record[1])}>"
        return ",".join(self.text(argument) for argument in record)

    def method_text(self, method):
        type_, generic, parameters, name, signature = method
        return f"{self.text(type_)}.{name}<{self.text(generic)}>({parameters}){signature}"


class Writer:
    """Writes the methods of a profile, sorted, with only the records that they need."""

    def __init__(self, profile):
        self.profile = profile
        self.ids = {}
        self.output = bytearray(MAGIC + struct.pack("<i", VERSION))

    def write(self, methods):
        for method in sorted(methods, key=self.profile.method_text):
            type_, generic, parameters, name, signature = method
            type_, generic = self.add(type_), self.add(generic)
            self.start(METHOD, len(self.ids) + 1, method)
            self.output += struct.pack("<iii", type_, generic, parameters) + self.string(name) + self.string(signature)

        return bytes(self.output) + struct.pack("<Bi", END, 0)

    def start(self, kind, identifier, key):
        self.ids[key] = identifier
        self.output += struct.pack("<Bi", kind, identifier)

    def add(self, identifier):
        if identifier == -1 or identifier in self.ids:
            return self.ids.get(identifier, -1)

        kind, record = self.profile.records[identifier]
        if kind == IMAGE:
            # The module's id changes with every build, and Mono ignores it.
            content = self.string(record[0]) + self.string("")
        elif kind == TYPE:
            image, generic, name = record
            content = struct.pack("<Bii", CLASS, self.add(image), self.add(generic)) + self.string(name)
        else:
            content = struct.pack("<i", len(record)) + b"".join(struct.pack("<i", self.add(argument)) for argument in record)

        self.start(kind, len(self.ids) + 1, identifier)
        self.output += content
        return self.ids[identifier]

    @staticmethod
    def string(text):
        data = text.encode("utf-8")
        return struct.pack("<i", len(data)) + data


def is_for_every_app(assembly):
    return not assembly.startswith("Watchious.Samples.") and (
        assembly.startswith(("System.", "Microsoft.", "Mono.", "Watchious.")) or assembly == "Java.Interop"
    )


def build(work):
    targets = work / "profiler.targets"
    targets.write_text(PROFILER, encoding="utf-8")
    abi = shell("getprop ro.product.cpu.abi").strip()
    runtime = {"x86_64": "android-x64", "arm64-v8a": "android-arm64", "armeabi-v7a": "android-arm"}[abi]
    # Without ahead-of-time compilation, as the profiler only sees what the runtime compiles.
    subprocess.run(
        [
            "dotnet", "build", str(SAMPLE), "-f", "net10.0-android", "-c", "Release", "-r", runtime, "-nologo", "-v:q", "-tl:off",
            "-p:RunAOTCompilation=false", "-p:AndroidEmbedProfilers=aot", f"-p:CustomAfterMicrosoftCommonTargets={targets}",
        ],
        check=True,
    )
    return SAMPLE / f"bin/Release/net10.0-android/{runtime}/com.kebechet.watchious.counter-Signed.apk"


def record(apk):
    package = "com.kebechet.watchious.counter"
    adb("install", "-r", "-g", str(apk))
    shell(f"am force-stop {package}; setprop debug.mono.profile aot:port={PORT}")
    try:
        launcher = shell(f"cmd package resolve-activity --brief {package}").split()[-1]
        shell(f"am start -W -n {launcher}")
        time.sleep(8)
        for page in PAGES:
            shell(f"am start -n {launcher} -a android.intent.action.VIEW -d watchious:///{page}")
            time.sleep(4)
            shell("input swipe 380 330 380 130 300; sleep 1; input swipe 380 330 380 130 300; sleep 1; input keyevent 4; sleep 1")

        shell("uiautomator dump /sdcard/profile.xml")
        plus = re.search(r'text="\+1"[^>]*bounds="\[(\d+),(\d+)\]\[(\d+),(\d+)\]"', shell("cat /sdcard/profile.xml"))
        if plus is None:
            sys.exit("The sample's first page isn't on the display after its other pages. Is the watch awake?")
        left, top, right, bottom = map(int, plus.groups())
        shell(f"input tap {(left + right) // 2} {(top + bottom) // 2}; sleep 2")
        return save()
    finally:
        shell(f"setprop debug.mono.profile ''; am force-stop {package}")


def save():
    adb("forward", f"tcp:{PORT}", f"tcp:{PORT}")
    try:
        with socket.create_connection(("127.0.0.1", PORT), timeout=60) as connection:
            connection.sendall(b"save\n")
            return b"".join(iter(lambda: connection.recv(65536), b""))
    finally:
        adb("forward", "--remove", f"tcp:{PORT}")


def default_profile():
    """The profile that .NET for Android always uses, from the version that the sample is built with."""
    properties = subprocess.run(
        [
            "dotnet", "msbuild", str(SAMPLE), "-nologo", "-p:TargetFramework=net10.0-android",
            "-getProperty:NetCoreTargetingPackRoot,XamarinAndroidVersion",
        ],
        check=True, capture_output=True, text=True, encoding="utf-8",
    ).stdout
    properties = json.loads(properties)["Properties"]
    pattern = f"Microsoft.Android.Sdk.*/{properties['XamarinAndroidVersion']}/targets/dotnet.aotprofile"
    return Profile(next(Path(properties["NetCoreTargetingPackRoot"]).glob(pattern)).read_bytes())


def write(recorded):
    """Leaves out what the default profile has, and what only the sample needs."""
    profile, default = Profile(recorded), default_profile()
    known = {default.method_text(method) for method in default.methods()}
    methods = {
        profile.method_text(method): method
        for method in profile.methods()
        if all(map(is_for_every_app, profile.images(method[0]) | profile.images(method[1])))
    }
    added = [method for text, method in methods.items() if text not in known]
    PROFILE.write_bytes(Writer(profile).write(added))
    print(f"{PROFILE.name}: {len(added)} methods, {PROFILE.stat().st_size // 1000} KB ({len(profile.methods())} recorded, "
          f"{len(methods) - len(added)} of them in .NET's own profile).")


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)

    work = Path(sys.argv[1])
    work.mkdir(parents=True, exist_ok=True)
    recorded = record(build(work))
    (work / "recorded.aotprofile").write_bytes(recorded)
    write(recorded)


if __name__ == "__main__":
    main()
