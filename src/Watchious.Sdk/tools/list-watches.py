#!/usr/bin/env python3
"""Lists what a watch app can run on, for dotnet run's choice of a device (Watchious.Sdk.watchOS.Run.targets):
one line per watch simulator and Apple Watch with id|description|type|status|runtime identifier.

    list-watches.py <minimum watchOS version> [runtime identifier]

With a runtime identifier it lists only the watches that a build for it runs on."""
import json
import subprocess
import sys
import tempfile

SIMULATOR = "iossimulator-arm64"
DEVICE = "ios-arm64"


def version_of(text):
    return [int(part) for part in text.split(".") if part.isdigit()]


def simulators(minimum):
    result = subprocess.run(["xcrun", "simctl", "list", "--json", "devices", "available"], capture_output=True, text=True)
    if result.returncode != 0:
        print(result.stderr.strip(), file=sys.stderr)
        return
    for runtime, devices in json.loads(result.stdout)["devices"].items():
        name, _, version = runtime.rpartition(".")[2].partition("-")
        version = version.replace("-", ".")
        if name != "watchOS" or version_of(version) < version_of(minimum):
            continue
        for device in devices:
            description = device["name"] if version in device["name"] else f"{device['name']}, watchOS {version}"
            yield 1 if device["state"] == "Booted" else 2, device["udid"], description, "Simulator", device["state"], SIMULATOR


def watches():
    with tempfile.NamedTemporaryFile(suffix=".json") as output:
        # A Mac without a paired device is no reason to list no simulators.
        subprocess.run(["xcrun", "devicectl", "list", "devices", "--json-output", output.name], capture_output=True)
        try:
            devices = json.load(output)["result"]["devices"]
        except (ValueError, KeyError):
            return
    for device in devices:
        hardware = device.get("hardwareProperties", {})
        # Newer Xcodes list simulators here too.
        if hardware.get("platform") != "watchOS" or hardware.get("reality") == "simulated":
            continue
        properties = device.get("deviceProperties", {})
        # A watch that dozes is "unavailable" too, and run-watch-app.sh reaches it once it wakes up.
        state = device.get("connectionProperties", {}).get("tunnelState", "unavailable")
        parts = [properties.get("name"), hardware.get("marketingName"), f"watchOS {properties.get('osVersionNumber', '?')}"]
        yield (3 if state == "unavailable" else 0, hardware.get("udid", device["identifier"]),
               ", ".join(part for part in parts if part), "Device", state, DEVICE)


def main():
    minimum = sys.argv[1]
    runtime_identifier = sys.argv[2] if len(sys.argv) > 2 else ""
    found = []
    if runtime_identifier != DEVICE:
        found += simulators(minimum)
        if not found:
            found.append((2, "Watchious Watch", "a new simulator", "Simulator", "", SIMULATOR))
    if runtime_identifier in ("", DEVICE):
        found += watches()
    for _, *fields in sorted(found, key=lambda watch: (watch[0], watch[2])):
        print("|".join(field.replace("|", " ") for field in fields))


main()
