#!/usr/bin/env python3
"""Prints what this Mac can sign a watch app with, one key=JSON line each: its signing certificates, the installed
provisioning profiles, the watch's UDID and the entitlements that the app and its extensions ask for. Watchious.Doctor chooses
among them, for a build and for the doctor.

    describe-signing.py [--profile <.mobileprovision>]... [--watch <UDID or name>] [--entitlements <plist>]..."""
import argparse
import base64
import glob
import hashlib
import json
import os
import plistlib
import re
import subprocess
import sys
import tempfile

# Where Xcode 16 and later keep them, and where earlier versions did.
FOLDERS = ("~/Library/Developer/Xcode/UserData/Provisioning Profiles", "~/Library/MobileDevice/Provisioning Profiles")
UDID = re.compile(r"[0-9A-Fa-f]{8}-[0-9A-Fa-f]{16}|[0-9A-Fa-f]{40}")


def emit(key, value):
    print(f"{key}={json.dumps(value)}")


def run(*command):
    return subprocess.run(command, capture_output=True, stdin=subprocess.DEVNULL).stdout


def read_profile(path):
    # A property list inside a signed message, in one piece. Reading it there takes no process for each of the hundreds of
    # profiles that a Mac can have.
    with open(path, "rb") as file:
        content = file.read()
    start, end = content.find(b"<?xml"), content.rfind(b"</plist>")
    try:
        return plistlib.loads(content[start:end + len(b"</plist>")])
    except Exception:
        return plistlib.loads(run("security", "cms", "-D", "-i", path))


def describe_profile(path):
    profile = read_profile(path)
    entitlements = profile["Entitlements"]
    return {
        "path": path,
        "uuid": profile.get("UUID", ""),
        "name": profile.get("Name", ""),
        "applicationIdentifier": entitlements["application-identifier"],
        "prefix": profile.get("ApplicationIdentifierPrefix", profile.get("TeamIdentifier", [""]))[0],
        "created": profile["CreationDate"].isoformat() + "Z" if "CreationDate" in profile else None,
        "expires": profile["ExpirationDate"].isoformat() + "Z" if "ExpirationDate" in profile else None,
        "allowsDebugging": entitlements.get("get-task-allow", False),
        "allowsEveryDevice": profile.get("ProvisionsAllDevices", False),
        "devices": profile.get("ProvisionedDevices", []),
        "certificates": [hashlib.sha1(certificate).hexdigest().upper() for certificate in profile.get("DeveloperCertificates", [])],
        "entitlements": sorted(entitlements),
    }


def profiles(named):
    paths = [path for folder in FOLDERS for path in sorted(glob.glob(os.path.join(os.path.expanduser(folder), "*.mobileprovision")))]
    for path in named + paths:
        try:
            yield describe_profile(path)
        except Exception as error:
            if path in named:
                print(f"{path} can't be read: {error!r}", file=sys.stderr)


def identities():
    # The team is in the certificate, which find-identity doesn't show.
    listing = run("security", "find-certificate", "-a", "-Z", "-p").decode("utf-8", "replace")
    certificates = {}
    for fingerprint, body in re.findall(r"SHA-1 hash: ([0-9A-F]{40}).*?-----BEGIN CERTIFICATE-----(.*?)-----END", listing, re.DOTALL):
        certificates[fingerprint] = "".join(body.split())
    listing = run("security", "find-identity", "-v", "-p", "codesigning").decode("utf-8", "replace")
    for fingerprint, name in re.findall(r'^ *\d+\) ([0-9A-F]{40}) "(.*)"$', listing, re.MULTILINE):
        yield {"fingerprint": fingerprint, "name": name, "certificate": certificates.get(fingerprint)}


def udid_of(watch):
    if UDID.fullmatch(watch):
        return watch
    with tempfile.NamedTemporaryFile(suffix=".json") as output:
        run("xcrun", "devicectl", "list", "devices", "--json-output", output.name)
        try:
            devices = json.load(output)["result"]["devices"]
        except (ValueError, KeyError):
            return None
    for device in devices:
        if watch in (device.get("identifier"), device.get("deviceProperties", {}).get("name")):
            return device.get("hardwareProperties", {}).get("udid")
    return None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--profile", action="append", default=[])
    parser.add_argument("--watch", default="")
    parser.add_argument("--entitlements", action="append", default=[])
    options = parser.parse_args()
    for identity in identities():
        emit("identity", identity)
    for profile in profiles(options.profile):
        emit("profile", profile)
    if options.watch:
        emit("watch", udid_of(options.watch))
    for path in options.entitlements:
        with open(path, "rb") as file:
            emit("entitlements", {"path": path, "keys": sorted(plistlib.load(file))})


main()
