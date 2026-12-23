"""Writes a watch app's PrivacyInfo.xcprivacy: the app's own, if any, with the reasons that every watch app needs added.

merge-privacy-manifest.py <default manifest> <output> [<the app's manifest>]
"""

import plistlib
import sys

TYPES = "NSPrivacyAccessedAPITypes"
TYPE = "NSPrivacyAccessedAPIType"
REASONS = "NSPrivacyAccessedAPITypeReasons"


def read(path):
    with open(path, "rb") as file:
        return plistlib.load(file)


def merge(manifest, defaults):
    types = manifest.setdefault(TYPES, [])
    for default in defaults[TYPES]:
        own = next((item for item in types if item.get(TYPE) == default[TYPE]), None)
        if own is None:
            types.append(default)
            continue

        reasons = own.setdefault(REASONS, [])
        reasons.extend(reason for reason in default[REASONS] if reason not in reasons)
    return manifest


def main():
    defaults_path, output_path, *app_paths = sys.argv[1:]
    manifest = merge(read(app_paths[0]) if app_paths else {}, read(defaults_path))
    with open(output_path, "wb") as file:
        plistlib.dump(manifest, file)


if __name__ == "__main__":
    main()
