#!/usr/bin/env python3
"""The Test Queue: agents add tests here, and Majeric runs them from Heliopause > Test Queue.

An agent only ever adds. Running, re-ordering, deleting and clearing are Majeric's, in the window (the testing rule in
CLAUDE.md). The list is UserSettings/test-queue.json, which isn't in git: it belongs to this machine's editor.

  python tools/test-queue.py add --goal "..." --feature "..." --tests "Layout.RailAlignmentTests" --seconds 20 --area trains --who trains
  python tools/test-queue.py list
  python tools/test-queue.py show t3

--tests is a pattern for the tests' full names. --kind edit (the default) runs in the editor; play is for a play-mode test,
which can queue but not run until a play compartment is restored (docs/test-plan.md).
"""
import argparse
import datetime
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
QUEUE = os.path.join(ROOT, "UserSettings", "test-queue.json")
LIMIT = 300  # the testing rule's 5 minutes
FIELDS = ("id", "goal", "feature", "tests", "kind", "seconds", "area", "by", "added", "status", "result")


def load():
    try:
        with open(QUEUE, encoding="utf-8") as f:
            return json.load(f)
    except FileNotFoundError:
        return {"items": []}


def save(data):
    temporary = QUEUE + ".tmp"
    with open(temporary, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    os.replace(temporary, QUEUE)


def next_id(items):
    numbers = [int(i["id"][1:]) for i in items if i.get("id", "")[1:].isdigit()]
    return f"t{max(numbers, default=0) + 1}"


def add(a):
    if a.seconds > LIMIT:
        sys.exit(f"{a.seconds} s is over the {LIMIT} s limit: split it into compartments")
    if a.seconds <= 0:
        sys.exit("give an honest estimate in seconds")
    data = load()
    item = {"id": next_id(data["items"]), "goal": a.goal, "feature": a.feature, "tests": a.tests, "kind": a.kind,
            "seconds": a.seconds, "area": a.area, "by": a.who, "added": datetime.date.today().isoformat(),
            "status": "waiting", "result": ""}
    data["items"].append(item)
    save(data)
    print(f"{item['id']}: queued, {a.seconds} s. Majeric runs it from Heliopause > Test Queue; don't wait for it")


def show_list(a):
    items = load()["items"]
    if not items:
        print("The queue is empty")
    for i in items:
        print(f"{i['id']:5} {i['status']:10} {i['seconds']:4} s  {i['goal']}")


def show(a):
    for i in load()["items"]:
        if i["id"] == a.id:
            for field in FIELDS:
                print(f"{field}: {i.get(field, '')}")
            return
    sys.exit(f"no {a.id} in the queue")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description="The Test Queue: agents add, Majeric runs.")
    commands = parser.add_subparsers(dest="command", required=True)
    p = commands.add_parser("add")
    p.add_argument("--goal", required=True, help="what the test proves, in plain words")
    p.add_argument("--feature", required=True, help="the feature or fix just solved")
    p.add_argument("--tests", required=True, help="a pattern for the tests' full names")
    p.add_argument("--seconds", type=int, required=True, help="the estimate, setup included")
    p.add_argument("--kind", choices=("edit", "play"), default="edit")
    p.add_argument("--area", default="")
    p.add_argument("--who", default="")
    p.set_defaults(run=add)
    commands.add_parser("list").set_defaults(run=show_list)
    p = commands.add_parser("show")
    p.add_argument("id")
    p.set_defaults(run=show)
    a = parser.parse_args()
    a.run(a)


if __name__ == "__main__":
    main()
