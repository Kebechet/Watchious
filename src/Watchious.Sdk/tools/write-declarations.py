"""Writes a watch app's Info.plist and Entitlements.plist: the app's own, with what the project declares added.

write-declarations.py <declarations> <project> <Info.plist> <Entitlements.plist> <own Info.plist> <own Entitlements.plist> <translations>

Watchious.Sdk.Declarations.targets writes the declarations, one per line, with tabs between the fields. An own file that the
app doesn't have is an empty argument. A key in it wins over the project's. The folder of the translations gets an
InfoPlist.strings for each language, with the app's name and the usage descriptions
(https://developer.apple.com/documentation/bundleresources/localizing-the-contents-of-an-information-property-list).
"""

import os
import plistlib
import shutil
import sys

# https://developer.apple.com/documentation/bundleresources/information-property-list/wkbackgroundmodes. The others are
# https://developer.apple.com/documentation/bundleresources/information-property-list/uibackgroundmodes.
WATCH_BACKGROUND_MODES = {"workout-processing", "self-care", "mindfulness", "physical-therapy", "alarm", "underwater-depth"}

# complete-watch-app.sh replaces the environment with the provisioning profile's.
DEFAULT_VALUES = {"aps-environment": "development", "com.apple.developer.applesignin": ["Default"]}


def read(path):
    if not path:
        return {}

    with open(path, "rb") as file:
        return plistlib.load(file)


def write_if_changed(path, content):
    data = plistlib.dumps(content)
    if os.path.exists(path):
        with open(path, "rb") as file:
            if file.read() == data:
                return

    with open(path, "wb") as file:
        file.write(data)


def entitlement_value(key, text):
    return {"": DEFAULT_VALUES.get(key, True), "true": True, "false": False}.get(text.lower(), text)


def write_translations(folder, translations):
    os.makedirs(folder, exist_ok=True)
    for name in os.listdir(folder):
        if name.removesuffix(".lproj") not in translations:
            shutil.rmtree(os.path.join(folder, name))
    for language, texts in translations.items():
        os.makedirs(os.path.join(folder, f"{language}.lproj"), exist_ok=True)
        write_if_changed(os.path.join(folder, f"{language}.lproj", "InfoPlist.strings"), texts)


def main():
    declarations_path, project, info_path, entitlements_path, own_info_path, own_entitlements_path, translations_path = sys.argv[1:]
    info = read(own_info_path)
    entitlements = read(own_entitlements_path)
    usage_keys = {}
    entitlement_keys = {}
    missing = {}
    neutral_language = "en"
    translations = {}
    with open(declarations_path, encoding="utf-8") as file:
        # Only a usage description has a fourth field, its language.
        declarations = [(line.rstrip("\r\n").split("\t") + [""])[:4] for line in file if line.strip()]

    # The names come first in the file.
    for kind, name, value, language in declarations:
        if kind == "usage-key":
            usage_keys[name] = value
        elif kind == "entitlement-key":
            entitlement_keys[name] = value
        elif kind == "neutral-language":
            neutral_language = name
        elif kind == "translation":
            translations.setdefault(name, {})
        # watchOS names the app by CFBundleName in some of its questions, such as the one before a sign-in page. .NET for iOS would
        # take the project's name for it.
        elif kind == "title" and name:
            translations.setdefault(name, {}).update({"CFBundleDisplayName": value, "CFBundleName": value})
        elif kind == "title" and value:
            info.setdefault("CFBundleName", value)
        elif kind == "usage" and language:
            translations.setdefault(language, {})[usage_keys.get(name, name)] = value
        elif kind == "usage":
            info.setdefault(usage_keys.get(name, name), value)
        elif kind == "entitlement":
            key = entitlement_keys.get(name, name)
            entitlements.setdefault(key, entitlement_value(key, value))
        elif kind == "background-mode":
            key = "WKBackgroundModes" if name in WATCH_BACKGROUND_MODES else "UIBackgroundModes"
            modes = info.setdefault(key, [])
            if name not in modes:
                modes.append(name)
        elif kind == "app-group":
            groups = entitlements.setdefault("com.apple.security.application-groups", [])
            if name not in groups:
                groups.append(name)
        # An empty list is for all of the iPhone app's Live Activities:
        # https://developer.apple.com/documentation/bundleresources/information-property-list/wksupportsliveactivitylaunchattributetypes
        elif kind == "live-activity-route":
            info.setdefault("WKSupportsLiveActivityLaunchAttributeTypes", [])
            info.setdefault("WatchiousLiveActivityRoute", name)
        elif kind == "live-activity":
            types = info.setdefault("WKSupportsLiveActivityLaunchAttributeTypes", [])
            if name not in types:
                types.append(name)
        elif kind == "required-usage" and usage_keys.get(name, name) not in info:
            missing.setdefault(value, []).append(f'<WatchiousUsageDescription Include="{name}" Text="..." />')
        elif kind == "required-entitlement" and entitlement_keys.get(name, name) not in entitlements:
            missing.setdefault(value, []).append(f'<WatchiousEntitlement Include="{name}" />')

    for package, items in missing.items():
        print(f"{project} : error WATCHIOUS012: Watchious: {package} needs {' '.join(items)} in the watchOS app's project. The "
              "text tells the user what the app does with the data. For a real watch, an entitlement also needs its capability "
              "on the App ID on developer.apple.com.")
    if missing:
        sys.exit(1)

    info.setdefault("CFBundleDevelopmentRegion", neutral_language)
    if translations:
        info.setdefault("CFBundleLocalizations", list(dict.fromkeys([neutral_language, *translations])))

    write_translations(translations_path, translations)
    write_if_changed(info_path, info)
    write_if_changed(entitlements_path, entitlements)


if __name__ == "__main__":
    main()
