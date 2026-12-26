#!/usr/bin/env python3
"""Prints how many MB of an app a watch downloads from its store.

app-size.py <app.aab | app.ipa>

Of an app bundle for Google Play it is what bundletool says for a 64-bit ARM watch, as Google Play leaves the code for other
processors out. Of an App Store package it is the compressed app without the symbols next to it, which only Apple gets.

  For an .aab: ANDROID_HOME, JAVA_HOME, and DOTNET_ROOT with the android workload, which has bundletool.
"""

import csv
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import zipfile

SUFFIX = ".exe" if os.name == "nt" else ""


def newest(folder, pattern):
    return str(max(pathlib.Path(folder).glob(pattern), key=lambda path: [int(number) for number in re.findall(r"\d+", str(path))]))


def size_of_bundle(bundle):
    java = str(pathlib.Path(os.environ["JAVA_HOME"]) / "bin" / f"java{SUFFIX}")
    bundletool = [java, "-jar", newest(pathlib.Path(os.environ["DOTNET_ROOT"]) / "packs", "Microsoft.Android.Sdk.*/*/tools/bundletool.jar")]
    aapt2 = newest(pathlib.Path(os.environ["ANDROID_HOME"]) / "build-tools", f"*/aapt2{SUFFIX}")
    with tempfile.TemporaryDirectory() as folder:
        apks = str(pathlib.Path(folder) / "app.apks")
        subprocess.run([*bundletool, "build-apks", f"--bundle={bundle}", f"--output={apks}", f"--aapt2={aapt2}"], check=True, stdout=subprocess.DEVNULL)
        sizes = subprocess.run([*bundletool, "get-size", "total", f"--apks={apks}", "--dimensions=ABI"], check=True, stdout=subprocess.PIPE, text=True).stdout
    return max(int(row["MAX"]) for row in csv.DictReader(sizes.splitlines()) if row["ABI"] == "arm64-v8a")


def size_of_package(package):
    with zipfile.ZipFile(package) as archive:
        return sum(entry.compress_size for entry in archive.infolist() if entry.filename.startswith("Payload/"))


def main():
    if len(sys.argv) != 2 or not sys.argv[1].endswith((".aab", ".ipa")):
        sys.exit(__doc__)

    app = sys.argv[1]
    size = size_of_bundle(app) if app.endswith(".aab") else size_of_package(app)
    print(f"{size / 1_000_000:.2f}")


main()
