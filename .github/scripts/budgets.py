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
import sys

FILE = pathlib.Path(__file__).resolve().parents[2] / "tests" / "budgets.json"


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

    table = "\n".join(rows) + "\n"
    print(table)
    if "GITHUB_STEP_SUMMARY" in os.environ:
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as summary:
            summary.write(table + "\n")
    for error in errors:
        print(f"::error::{error}")
    sys.exit(1 if errors else 0)


main()
