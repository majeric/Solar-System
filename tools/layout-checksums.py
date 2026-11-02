"""Proves a change left a body's baked layout alone, by checksum. Read only: it looks at the baked files and changes none of them.

    python tools/layout-checksums.py save before                  # the list, as Snapshots/layout-checksums/before.json (Temp would not survive the editor closing)
    python tools/layout-checksums.py compare before after         # two saved lists; exit 1 if any file differs
    python tools/layout-checksums.py compare before               # a saved list against the files as they are now
    python tools/layout-checksums.py save before --body "Fair Weather"

Sees: every baked data file of the body in Assets/Generated/Layout. Not the map pictures, which are made from that data. A world change
on purpose takes a new baseline; a move of code must compare equal (docs/shared-builder-plan.md).

A partial bake repeats exactly only from the same starting files: rail levels read the lakes and the railways lower the lakes, so two
bakes in a row differ. Restore the back-up before each bake you compare.
"""
import argparse
import hashlib
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LAYOUT = os.path.join(ROOT, "Assets", "Generated", "Layout")
SAVED = os.path.join(ROOT, "Snapshots", "layout-checksums")
DATA = (".bytes", ".pack", ".json")


def checksums(body):
    found = {}
    for name in sorted(os.listdir(LAYOUT)):
        if name.startswith(body + " ") and name.endswith(DATA):
            with open(os.path.join(LAYOUT, name), "rb") as f:
                data = f.read()
            found[name] = {"sha256": hashlib.sha256(data).hexdigest(), "bytes": len(data)}
    return found


def load(name):
    with open(os.path.join(SAVED, name + ".json"), encoding="utf-8") as f:
        return json.load(f)


def compare(a, b):
    differ = 0
    for name in sorted(set(a) | set(b)):
        if name not in a or name not in b:
            print(f"ONLY IN ONE  {name}")
            differ += 1
        elif a[name]["sha256"] != b[name]["sha256"]:
            print(f"DIFFERS      {name}  {a[name]['bytes']:,} and {b[name]['bytes']:,} bytes")
            differ += 1
    print(f"{len(set(a) | set(b)) - differ} files the same, {differ} different")
    return differ


def main():
    parser = argparse.ArgumentParser(description="Checksums of a body's baked layout")
    parser.add_argument("action", choices=["save", "compare"])
    parser.add_argument("names", nargs="+", help="the saved list's name; compare takes one or two")
    parser.add_argument("--body", default="Humble Abode")
    args = parser.parse_args()
    if args.action == "save":
        os.makedirs(SAVED, exist_ok=True)
        found = checksums(args.body)
        with open(os.path.join(SAVED, args.names[0] + ".json"), "w", encoding="utf-8") as f:
            json.dump(found, f, indent=1)
        print(f"{len(found)} files saved as {args.names[0]}")
        return 0
    first = load(args.names[0])
    second = load(args.names[1]) if len(args.names) > 1 else checksums(args.body)
    return 1 if compare(first, second) else 0


if __name__ == "__main__":
    sys.exit(main())
