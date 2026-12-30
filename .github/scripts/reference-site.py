#!/usr/bin/env python3
"""Makes the reference site out of the packages: a page for each public type, with pictures of the controls.

    reference-site.py <packages folder> <pictures folder> <work folder>

The pictures are those of the examples (tests/Watchious.Core.Tests/Examples), which the two hosts drew in CI: <control>.png in the
folders watchos and wearos. What a control and a service is on each watch comes from the tables of the README and of
docs/reference/services.md. The site is in <work folder>/site. It fails when a control or a service isn't complete.

Needs .NET, and `dotnet tool restore` in docs/reference (DocFX).
"""
import html
import io
import pathlib
import re
import shutil
import subprocess
import sys
import urllib.request
import zipfile
from xml.etree import ElementTree

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCE = ROOT / "docs" / "reference"
EXAMPLES = ROOT / "tests" / "Watchious.Core.Tests" / "Examples"
REPOSITORY = "https://github.com/Kebechet/Watchious"

# What an app's own code uses. The hosts and the renderer below them have a public API for Watchious itself.
PACKAGES = ["ActivityRecognition", "AppIntents", "Audio", "Authentication", "Bluetooth", "Controls", "Controls.Maps", "Essentials", "FoundationModels", "Garmin", "Glance", "Health", "InAppBilling", "Maps", "Media", "Messaging", "Push", "Testing"]

# The app gives a NativeView a view of its own, a map's streets come from Apple and Google, the watch's media controls show what plays, and Apple draws
# its own button: no picture of Watchious can show them.
WITHOUT_EXAMPLE = {"NativeView": "native-views", "Map": "maps", "Pin": "maps", "Polyline": "maps", "Apple.NowPlayingView": "music-and-podcasts",
                   "AppleSignInButton": "accounts-of-apple-and-google"}

# Their types are in the API of Watchious.Health and Watchious.FoundationModels, and DocFX looks at them.
LIBRARIES = {"Kebechet.Types.Health": "Types.Health.dll", "Microsoft.Extensions.AI.Abstractions": "Microsoft.Extensions.AI.Abstractions.dll"}

WATCHES = {"watchos": ("Apple Watch", "apple", "Apple Watch Series 12, 46 mm"), "wearos": ("Wear OS", "wear", "a round Wear OS watch, 227 dp")}


def unpack(packages, target):
    """The assemblies with their documentation. Returns the packages' version."""
    target.mkdir(parents=True, exist_ok=True)
    version = None
    for name in PACKAGES:
        prefix = f"Kebechet.Watchious.{name}."
        files = [file for file in packages.glob(f"{prefix}*.nupkg") if file.name[len(prefix)].isdigit()]
        if len(files) != 1:
            sys.exit(f"::error::Expected one package {prefix}*.nupkg in {packages}, found {len(files)}.")
        version = files[0].stem[len(prefix):]
        with zipfile.ZipFile(files[0]) as package:
            for extension in ("dll", "xml"):
                (target / f"Watchious.{name}.{extension}").write_bytes(package.read(f"lib/net10.0/Watchious.{name}.{extension}"))
            nuspec = package.read(f"{prefix[:-1]}.nuspec").decode()
        for library, file in LIBRARIES.items():
            reference = re.search(rf'id="{re.escape(library)}" version="([^"]+)"', nuspec)
            if reference:
                url = f"https://api.nuget.org/v3-flatcontainer/{library}/{reference[1]}/{library}.{reference[1]}.nupkg".lower()
                with urllib.request.urlopen(url) as answer, zipfile.ZipFile(io.BytesIO(answer.read())) as package:
                    (target / file).write_bytes(package.read(f"lib/net10.0/{file}"))
    return version


def summaries(folder):
    """The first sentence about each type, as text."""
    def text(element):
        parts = [element.text or ""]
        for child in element:
            parts += [child.get("cref", "")[2:].split("(")[0].split(".")[-1], text(child), child.tail or ""]
        return "".join(parts)

    result = {}
    for file in folder.glob("*.xml"):
        for member in ElementTree.parse(file).iter("member"):
            summary = member.find("summary")
            if member.get("name").startswith("T:") and summary is not None:
                words = " ".join(text(summary).split())
                result[member.get("name")[2:]] = re.split(r"(?<=[.!?]) (?=[A-Z])", words)[0]
    return result


def types(api):
    """What DocFX found: the uid of each type with its kind, its declaration and what it implements."""
    result = {}
    for file in sorted(api.glob("*.yml")):
        lines = file.read_text(encoding="utf-8").splitlines()
        if not lines or lines[0] != "### YamlMime:ManagedReference":
            continue
        item = lines[3:next((index for index, line in enumerate(lines) if index > 2 and line.startswith(("- uid:", "references:"))), None)]
        kind = next(line.split(": ")[1] for line in item if line.startswith("  type: "))
        implemented = []
        if "  implements:" in item:
            for line in item[item.index("  implements:") + 1:]:
                if not line.startswith("  - "):
                    break
                implemented.append(line[4:])
        is_abstract = any("public abstract class" in line for line in item)
        result[lines[2].removeprefix("- uid: ").strip("'\"")] = (kind, is_abstract, implemented)
    return result


def tables(markdown):
    """name -> (watchOS, Wear OS) of each table that has these columns. A row can be about several names."""
    result = {}
    for table in re.findall(r"^\|[^\n]*\| watchOS[^\n|]*\| Wear OS[^\n|]*\|\n\|[-|]+\|\n((?:\|[^\n]*\n)+)", markdown, flags=re.MULTILINE):
        for row in table.splitlines():
            first, watchos, wearos = [cell.strip() for cell in row.strip().strip("|").split(" | ")]
            for name in re.findall(r"`([\w.]+)`", first.split(" (")[0]):
                result.setdefault(name, (watchos, wearos))
    return result


def absolute(text, version):
    """Links of the README, for a page elsewhere: to the version, or to main for the packages of a pull request."""
    tree = "main" if version.startswith("0.0.0-") else f"v{version}"
    text = re.sub(r"\]\(#", f"]({REPOSITORY}/blob/{tree}/README.md#", text)
    return re.sub(r"\]\((?![a-z]+:)", f"]({REPOSITORY}/blob/{tree}/", text)


def main():
    packages, pictures, work = [pathlib.Path(argument).resolve() for argument in sys.argv[1:4]]
    if work.exists() and any(work.iterdir()):
        sys.exit(f"::error::{work} isn't empty.")
    shutil.copytree(SOURCE, work, dirs_exist_ok=True)
    version = unpack(packages, work / "packages")
    (work / "images").mkdir()
    shutil.copy(ROOT / "icon.png", work / "images" / "icon.png")

    def docfx(*arguments):
        # From the folder with the manifest of the tool.
        subprocess.run(["dotnet", "docfx", *arguments], cwd=work, check=True)

    docfx("metadata", "docfx.json", "--warningsAsErrors")

    found = types(work / "api")
    about = summaries(work / "packages")
    readme = (ROOT / "README.md").read_text(encoding="utf-8")
    services_page = (work / "services.md").read_text(encoding="utf-8")
    native = {name: tuple(absolute(cell, version) for cell in cells) for name, cells in (tables(readme) | tables(services_page)).items()}
    problems = []
    overwrites = work / "overwrite"
    overwrites.mkdir()

    def add_to_page(uid, name, text):
        (overwrites / f"{uid.replace('`', '-')}.md").write_text(f"---\nuid: {uid}\nconceptual: *content\n---\n\n{text}", encoding="utf-8", newline="\n")

    def on_each_watch(name):
        watchos, wearos = native[name]
        return f"| On an Apple Watch | On Wear OS |\n|---|---|\n| {watchos} | {wearos} |\n"

    controls = {}
    for uid, (kind, is_abstract, implemented) in found.items():
        name = uid.split("`")[0].removeprefix("Watchious.Controls.").removeprefix("Watchious.Authentication.").removeprefix("Shapes.").removeprefix("Charts.").removeprefix("Maps.")
        if kind == "Class" and "Microsoft.AspNetCore.Components.IComponent" in implemented and (not is_abstract or name in WITHOUT_EXAMPLE):
            controls[name] = uid
    # In the order of the README, which has related ones together.
    order = {name: index for index, name in enumerate(native)}
    gallery = []
    for name, uid in sorted(controls.items(), key=lambda control: order.get(control[0], len(order))):
        if name not in native:
            problems.append(f"The table of the controls in the README has no `{name}`.")
            continue
        text = on_each_watch(name)
        file = name.replace(".", "")
        shown = ""
        if name in WITHOUT_EXAMPLE:
            text += f"\n[More about it]({absolute('](#' + WITHOUT_EXAMPLE[name] + ')', version)[2:-1]})\n"
        else:
            figures = ""
            for watch, (title, shape, description) in WATCHES.items():
                picture = pictures / watch / f"{file}.png"
                if not picture.is_file():
                    problems.append(f"{name} has no picture on {title}: {picture}")
                    continue
                target = work / "images" / watch / picture.name
                target.parent.mkdir(exist_ok=True)
                shutil.copy(picture, target)
                width, height = [int.from_bytes(picture.read_bytes()[start:start + 4], "big") // 2 for start in (16, 20)]
                size = f'width="{width}" height="{height}"'
                figures += (f'<figure><img class="watch {shape}" src="../images/{watch}/{picture.name}" {size} alt="The example on {description}">'
                            f"<figcaption>{title}</figcaption></figure>\n")
                shown += f'<img class="watch {shape}" src="images/{watch}/{picture.name}" alt="{name} on {description}" loading="lazy">'
            code = (EXAMPLES / f"{file}Example.razor").read_text(encoding="utf-8").strip()
            text = f'<div class="watches">\n{figures}</div>\n\n```html\n{code}\n```\n\n' + text
        add_to_page(uid, name, text)
        gallery.append(f'<a href="xref:{html.escape(uid)}"><div class="pictures">{shown}</div>'
                       f"<strong>{name}</strong><br>{html.escape(about.get(uid, ''))}</a>")

    for uid, (kind, _, _) in found.items():
        name = uid.split(".")[-1]
        if kind != "Interface":
            continue
        if name in native:
            add_to_page(uid, name, on_each_watch(name))
        elif not re.search(rf"^- `{name}`", services_page, flags=re.MULTILINE):
            problems.append(f"{uid} is neither in the services' table of the README nor in docs/reference/services.md.")

    if problems:
        sys.exit("\n".join(f"::error::{problem}" for problem in problems))

    def link(match):
        uid = next((uid for uid in found if uid.split("`")[0].split(".")[-1] == match[1]), None)
        return f"[`{match[1]}`](xref:{uid})" if uid else match[0]

    services = re.search(r"^\| Service \| watchOS \| Wear OS \|\n(?:\|[^\n]*\n)+", readme, flags=re.MULTILINE)[0]
    services_page = services_page.replace("{services}", absolute(services, version))
    services_page = re.sub(r"(?<!\[)`(I[A-Z]\w+)`", link, services_page)
    (work / "services.md").write_text(services_page, encoding="utf-8", newline="\n")
    for page, name, value in (("controls.md", "{controls}", '<div class="controls">\n' + "\n".join(gallery) + "\n</div>"), ("index.md", "{version}", version)):
        path = work / page
        path.write_text(path.read_text(encoding="utf-8").replace(name, value), encoding="utf-8", newline="\n")

    docfx("build", "docfx.json", "--warningsAsErrors")
    print(f"{len(controls)} controls, {len(found)} types: {work / 'site' / 'index.html'}")


if __name__ == "__main__":
    main()
