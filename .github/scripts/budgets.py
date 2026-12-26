#!/usr/bin/env python3
"""Compares what CI measured of an app with tests/budgets.json, and lists it in the run's summary.

budgets.py <name>=<value> [<name>=<value> ...]

It fails when a value is over its limit. A change that is worth it raises the limit in the same pull request, with the reason
next to it.

  GITHUB_STEP_SUMMARY   the file of the run's summary, if there is one
"""

import json
import os
import pathlib
import platform
import re
import subprocess
import sys

FILE = pathlib.Path(__file__).resolve().parents[2] / "tests" / "budgets.json"


def processor():
    """The processor's name, as CI's machines differ in how fast they start an app."""
    cpuinfo = pathlib.Path("/proc/cpuinfo")
    if cpuinfo.exists():
        name = re.search(r"^model name\s*:\s*(.+)$", cpuinfo.read_text(encoding="utf-8"), re.MULTILINE)
        if name is not None:
            return name.group(1)
    if platform.system() == "Darwin":
        return subprocess.run(["sysctl", "-n", "machdep.cpu.brand_string"], capture_output=True, text=True).stdout.strip()
    return platform.processor()


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)

    sys.stdout.reconfigure(encoding="utf-8")
    budgets = json.loads(FILE.read_text(encoding="utf-8"))
    rows = ["| Measured | Value | Limit |", "| --- | ---: | ---: |"]
    errors = []
    for argument in sys.argv[1:]:
        name, value = argument.rsplit("=", 1)
        budget = budgets.get(name)
        if budget is None:
            errors.append(f"{FILE.name} has no budget for {name} ({value}).")
            continue
        is_over = float(value) > budget["limit"]
        rows.append(f"| {'❌ ' if is_over else ''}{budget['what']} | {value} {budget['unit']} | {budget['limit']} {budget['unit']} |")
        if is_over:
            errors.append(
                f"{budget['what']}: {value} {budget['unit']} instead of at most {budget['limit']} {budget['unit']}. If the change is worth it, "
                f"raise the limit of {name} in tests/{FILE.name} and say why there.")

    table = "\n".join(rows) + f"\n\nMeasured on: {processor()}, {os.cpu_count()} cores\n"
    print(table)
    if "GITHUB_STEP_SUMMARY" in os.environ:
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as summary:
            summary.write(table + "\n")
    for error in errors:
        print(f"::error::{error}")
    sys.exit(1 if errors else 0)


main()
