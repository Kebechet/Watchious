#!/usr/bin/env python3
"""Prints a version's section of CHANGELOG.md for the page of its GitHub release, and fails when there is none.

    changelog.py <version> [<changelog>]

A release page shows every line break and has no folder that a link could start from. So each paragraph becomes one line, and
links to files of the repository lead to the version's tag.
"""
import pathlib
import re
import sys

REPOSITORY = "https://github.com/Kebechet/Watchious"


def unwrap(text):
    lines = []
    is_code = False
    for line in text.splitlines():
        is_fence = line.lstrip().startswith("```")
        starts_anew = re.match(r"\s*([-*] |\d+\. |[|#>])", line) or is_fence or is_code
        if line.strip() and not starts_anew and lines and lines[-1].strip() and not lines[-1].lstrip().startswith(("|", "#", "```")):
            lines[-1] += " " + line.strip()
        else:
            lines.append(line)
        is_code ^= is_fence
    return "\n".join(lines)


def main():
    version = sys.argv[1]
    changelog = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else pathlib.Path(__file__).parents[2] / "CHANGELOG.md"
    sections = re.split(r"^## (.+)$", changelog.read_text(encoding="utf-8"), flags=re.MULTILINE)
    texts = dict(zip((heading.split()[0] for heading in sections[1::2]), sections[2::2]))
    text = texts.get(version, "").strip()
    if not text:
        sys.exit(f"::error::CHANGELOG.md has no section '## {version}'. Give 'Unreleased' that name, with the update steps first.")
    sys.stdout.reconfigure(encoding="utf-8", newline="\n")
    print(re.sub(r"\]\((?![a-z]+:|#)", f"]({REPOSITORY}/blob/v{version}/", unwrap(text)))


if __name__ == "__main__":
    main()
