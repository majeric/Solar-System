#!/usr/bin/env python3
"""The project's to-do list: docs/todo.json is the list, this tool is how it changes.

How the list works
------------------
New suggestions (Majeric's or Claude's) go on the list rather than being done at once; work always continues from the
top of "Next". Items keep their ids for good: the numbered ones ("12", "1a") are what other files and conversations
refer to ("item 12"). Built work is set to status "look" until Majeric has seen it, and nothing is committed until
he has. Finished items move to "Done" with the date, keeping their id.

The JSON is read by three things: this tool, the Unity window (Tools > To-do, TodoWindow.cs) and the journal page
docs/journal/todo.html. docs/todo.md is generated from it (every change re-renders it); don't edit either by hand.
The rules the file must follow are in docs/todo.schema.json; `validate` checks them.

Usage (python tools/todo.py ...)
--------------------------------
  list [--status S] [--section SEC]      the tree: id, status, title
  show ID                                one item in full
  add SECTION --title T --body B [--status S] [--requested-by X] [--parent ID] [--id ID] [--date D] [--project P]
                                         SECTION: next | design | bugs | done. Next items get the next number,
                                         sub-items (--parent 1) the next letter (1i), others a slug id (bug-...)
  set ID [--status S] [--priority P] [--blocked-on T]
                                         change the status or priority (high | normal | low; --blocked-on ""
                                         clears what Majeric is asked)
  note ID TEXT                           append a dated note to the item's history
  edit ID [--title T] [--body B]         reword an item
  done ID [--note T]                     move it to Done with today's date (keeps its id and history)
  project ID P                           file a top-level item (and so its sub-items) under project P ("" clears)
  newproject P --title T [--intro I]     add a project: a sub-project the list groups items under (Geometry Nodes)
  projects                               the projects and how many items each has
  move ID (--top | --before OTHER | --after OTHER | --to SECTION | --under PARENT)
                                         reorder within its list (the order is the priority within a list); --to
                                         moves a top-level item to the end of another section, --under makes it a
                                         sub-item of PARENT (it must have none of its own)
  now TEXT...                            replace the Now list; "[12] text" links a line to item 12
  render                                 regenerate docs/todo.md
  validate                               check the file against the schema's rules

Statuses: todo, now (being worked on), look (built, awaiting Majeric's look), blocked (needs Majeric; say what in
--blocked-on), decided, idea, bug, fixed, checked, done.

Priority (optional, Majeric 2026-10-03): high or low; none is normal. It's the tier at a glance across sections and
areas; the order within a list still says what comes first. Projects are the list's areas (Ship, crew and flight;
Humble Abode; Tools and tests...): every open top-level item belongs to one. Next is one list in priority order, each
item showing its area; the other sections gather by area.

Writing keeps a fixed key order and 2-space indentation so diffs stay readable, and stamps "updated" on the file and
the item. Standard library only.
"""
import argparse
import datetime
import json
import re
import sys
import textwrap
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
JSON_PATH = ROOT / "docs" / "todo.json"
SCHEMA_PATH = ROOT / "docs" / "todo.schema.json"
MD_PATH = ROOT / "docs" / "todo.md"

STATUSES = ["todo", "now", "look", "blocked", "decided", "idea", "bug", "fixed", "checked", "done", "wontdo"]
SECTIONS = ["next", "design", "bugs", "backlog", "done"]
DEFAULT_STATUS = {"next": "todo", "design": "idea", "bugs": "bug", "backlog": "wontdo", "done": "done"}
SLUG_PREFIX = {"design": "design-", "bugs": "bug-", "done": "done-"}

TOP_KEYS = ["updated", "intro", "projects", "now", "sections"]
PROJECT_KEYS = ["id", "title", "intro"]
SECTION_KEYS = ["id", "title", "requestedBy", "date", "intro", "items"]
PRIORITIES = ["high", "low"]   # none: normal
ITEM_KEYS = ["id", "title", "status", "priority", "project", "blockedOn", "requestedBy", "date", "updated", "completed", "body",
             "notes", "files", "links", "children"]
NOTE_KEYS = ["date", "text"]
NOW_KEYS = ["text", "item"]
LINK_KEYS = ["label", "url"]
DATE_RE = re.compile(r"^\d{4}-\d{2}-\d{2}$")


def today():
    return datetime.date.today().isoformat()


# ---- reading and writing

def ordered(obj, keys):
    out = {k: obj[k] for k in keys if k in obj and obj[k] not in (None, [], "")}
    for k in obj:   # unknown keys last, so nothing is dropped silently
        if k not in out and k not in keys:
            out[k] = obj[k]
    return out


def normalise_item(it):
    it = ordered(it, ITEM_KEYS)
    if "notes" in it:
        it["notes"] = [ordered(n, NOTE_KEYS) for n in it["notes"]]
    if "links" in it:
        it["links"] = [ordered(l, LINK_KEYS) for l in it["links"]]
    if "children" in it:
        it["children"] = [normalise_item(c) for c in it["children"]]
    return it


def normalise(data):
    data = dict(data)
    data["now"] = [ordered(n, NOW_KEYS) for n in data.get("now", [])]
    if data.get("projects"):
        data["projects"] = [ordered(p, PROJECT_KEYS) for p in data["projects"]]
    secs = []
    for s in data.get("sections", []):
        s = dict(s)
        s["items"] = [normalise_item(i) for i in s.get("items", [])]
        s = ordered(s, SECTION_KEYS)
        s.setdefault("items", [])
        secs.append(s)
    data["sections"] = secs
    out = ordered(data, TOP_KEYS)
    out.setdefault("now", [])
    return out


def load(path=None):
    return json.loads(Path(path or JSON_PATH).read_text(encoding="utf-8"))


def save(data, path=None, touch=True, render_md=True):
    path = path or JSON_PATH
    if touch:
        data["updated"] = today()
    data = normalise(data)
    errors = validate(data)
    if errors:
        raise SystemExit("not saved, the list would be invalid:\n  " + "\n  ".join(errors))
    text = json.dumps(data, indent=2, ensure_ascii=False) + "\n"
    write(path, text)
    if render_md and Path(path) == Path(JSON_PATH):
        write(MD_PATH, render(data))
    return data


def write(path, text):
    """Writes a file, trying again for a moment when Windows refuses it (OSError 22, or a sharing violation: the
    Unity to-do window or a scanner reading it that instant; seen with many writes in a row)"""
    for attempt in range(100):   # up to 10 s: once it was refused for over 3 s (2026-10-04)
        try:
            Path(path).write_text(text, encoding="utf-8", newline="\n")
            return
        except OSError:
            if attempt == 99:
                raise
            time.sleep(0.1)


# ---- finding items

def walk(data):
    """Yields (section, parent item or None, the list holding it, item)"""
    for s in data["sections"]:
        for it in s["items"]:
            yield s, None, s["items"], it
            for c in it.get("children", []):
                yield s, it, it["children"], c


def find(data, iid):
    for s, parent, holder, it in walk(data):
        if it["id"] == iid:
            return s, parent, holder, it
    raise SystemExit(f"no item with id {iid!r} (try: python tools/todo.py list)")


def section(data, sid):
    for s in data["sections"]:
        if s["id"] == sid:
            return s
    raise SystemExit(f"no section {sid!r}; sections: {', '.join(SECTIONS)}")


def slug(text, words=5):
    return "-".join(re.sub(r"[^a-z0-9 ]", "", text.lower()).split()[:words]) or "item"


def all_ids(data):
    return {it["id"] for _, _, _, it in walk(data)}


# ---- validation (the rules in docs/todo.schema.json)

def schema_statuses():
    try:
        schema = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))
        return schema["$defs"]["status"]["enum"]
    except (OSError, KeyError, ValueError):
        return STATUSES


def validate(data):
    errors = []
    statuses = schema_statuses()
    if not DATE_RE.match(str(data.get("updated", ""))):
        errors.append("top: 'updated' must be a YYYY-MM-DD date")
    for k in data:
        if k not in TOP_KEYS:
            errors.append(f"top: unknown key {k!r}")
    seen = {}
    projects = set()
    for p in data.get("projects", []):
        if not re.match(r"^[a-z0-9][a-z0-9-]*$", str(p.get("id", ""))):
            errors.append(f"project {p.get('id')!r}: id must be lower-case letters, digits and dashes")
        if not p.get("title"):
            errors.append(f"project {p.get('id')!r}: missing 'title'")
        if p.get("id") in projects:
            errors.append(f"project {p.get('id')!r} appears twice")
        projects.add(p.get("id"))

    def check_item(it, where, depth):
        name = f"{where} > {it.get('id', '?')}"
        for req in ("id", "title", "status", "body"):
            if not isinstance(it.get(req), str) or not it.get(req).strip():
                errors.append(f"{name}: missing '{req}'")
        for k in it:
            if k not in ITEM_KEYS:
                errors.append(f"{name}: unknown key {k!r}")
        iid = it.get("id")
        if iid in seen:
            errors.append(f"{name}: id also used in {seen[iid]}")
        seen[iid] = where
        if iid and not re.match(r"^[a-z0-9][a-z0-9-]*$", iid):
            errors.append(f"{name}: id must be lower-case letters, digits and dashes")
        if "project" in it:
            if depth > 0:
                errors.append(f"{name}: a sub-item belongs to its parent's project; give the project to the parent")
            elif it["project"] not in projects:
                errors.append(f"{name}: unknown project {it['project']!r} (add it with newproject)")
        if "priority" in it and it["priority"] not in PRIORITIES:
            errors.append(f"{name}: priority must be one of {', '.join(PRIORITIES)} (or none, for normal)")
        if it.get("status") not in statuses:
            errors.append(f"{name}: unknown status {it.get('status')!r} (known: {', '.join(statuses)})")
        for k in ("date", "updated", "completed"):
            if k in it and not DATE_RE.match(str(it[k])):
                errors.append(f"{name}: '{k}' must be YYYY-MM-DD")
        for n in it.get("notes", []):
            if not n.get("text"):
                errors.append(f"{name}: a note has no text")
            if "date" in n and not DATE_RE.match(str(n["date"])):
                errors.append(f"{name}: a note's date must be YYYY-MM-DD")
        for l in it.get("links", []):
            if not l.get("url"):
                errors.append(f"{name}: a link has no url")
        if it.get("children"):
            if depth > 0:
                errors.append(f"{name}: sub-items can't have sub-items (one level only)")
            for c in it["children"]:
                check_item(c, name, depth + 1)

    ids = set()
    for s in data.get("sections", []):
        if s.get("id") not in SECTIONS:
            errors.append(f"section {s.get('id')!r}: unknown section id (known: {', '.join(SECTIONS)})")
        if s.get("id") in ids:
            errors.append(f"section {s.get('id')!r} appears twice")
        ids.add(s.get("id"))
        if not s.get("title"):
            errors.append(f"section {s.get('id')!r}: missing 'title'")
        for it in s.get("items", []):
            check_item(it, s.get("id"), 0)
    for n in data.get("now", []):
        if not n.get("text"):
            errors.append("now: a line has no text")
        if n.get("item") and n["item"] not in seen:
            errors.append(f"now: refers to unknown item {n['item']!r}")
    return errors


# ---- rendering docs/todo.md

WIDTH = 118


def wrap(text, first, rest):
    return textwrap.fill(text, WIDTH, initial_indent=first, subsequent_indent=rest,
                         break_long_words=False, break_on_hyphens=False)


def requester_label(who):
    return {"Claude": "Claude's suggestion"}.get(who, who)


def item_text(it, sub_prefix=None, show_status=True):
    title, body = it["title"], it["body"]
    status = it["status"]
    tag = f" [{status}]".replace("wontdo", "won't do") if show_status and status not in ("todo", "idea", "done") else ""
    if it.get("priority") and show_status:
        tag += f" [{it['priority']} priority]"
    shown_title = f"{sub_prefix}. {title}" if sub_prefix else title
    paren = ", ".join(x for x in (requester_label(it["requestedBy"]) if it.get("requestedBy") else None,
                                  it.get("date")) if x)
    if not sub_prefix and body.lower().startswith(title.lower()):
        # The title is the body's own opening words: bold them in place
        text = f"**{body[:len(title)]}**{tag}{body[len(title):]}"
    else:
        sep = " " if body.startswith("(") else ": "
        text = f"**{shown_title}**{tag}" + (f" ({paren})" if paren else "") + (sep + body if body else "")
    for n in it.get("notes", []):
        t = n["text"]
        if n.get("date") and n["date"] not in t:
            t = f"*{n['date']}:* {t}"
        text += " " + t
    said = text.lower()
    if it.get("blockedOn") and not any(w in said for w in ("waiting on", "to decide", "needs majeric", "needs the user")):
        text += f" *Waiting on Majeric:* {it['blockedOn']}"
    return text


def render(data):
    out = ["# To-do", "",
           "Generated from todo.json by tools/todo.py; edit with the tool (`python tools/todo.py --help`), not by hand.",
           ""]
    if data.get("intro"):
        out += [wrap(data["intro"], "", ""), ""]
    out += ["## Now", ""]
    for n in data["now"]:
        t = n["text"] + (f" (item {n['item']})" if n.get("item") else "")
        out.append(wrap(t, "- ", "  "))
    out.append("")
    for s in data["sections"]:
        head = s["title"]
        paren = ", ".join(x for x in (s.get("requestedBy"), s.get("date")) if x)
        out += [f"## {head}" + (f" ({paren})" if paren else ""), ""]
        if s.get("intro"):
            out += [wrap(s["intro"], "", ""), ""]
        # Next is one list in priority order (each item says its area); the others gather by area
        if s["id"] == "next":
            groups = [(None, s["items"])]
        else:
            groups = [(None, [it for it in s["items"] if not it.get("project")])]
            groups += [(p, [it for it in s["items"] if it.get("project") == p["id"]]) for p in data.get("projects", [])]
        for project, items in groups:
            if not items:
                continue
            if project:
                if s["id"] != "next" and out[-1] != "":
                    out.append("")
                out += [f"### {project['title']}", ""]
                if project.get("intro"):
                    out += [wrap(project["intro"], "", ""), ""]
            render_items(out, s, items, {p["id"]: p["title"] for p in data.get("projects", [])})
        if s["id"] != "next":
            out.append("")
    return "\n".join(out).rstrip() + "\n"


def render_items(out, s, items, areas=None):
        for it in items:
            area = f"*{areas[it['project']]}:* " if s["id"] == "next" and areas and it.get("project") in areas else ""
            if s["id"] == "next" and it["id"].isdigit():
                lead = f"{it['id']}. "
                out.append(wrap(area + item_text(it), lead, " " * len(lead)))
                pad = " " * len(lead)
            elif s["id"] == "done":
                date = it.get("completed") or it.get("date")
                t = item_text(it, show_status=False)
                # Fixed work is finished but still waits for Majeric's look; checked has had it
                mark = {"fixed": "awaiting your look", "checked": "checked"}.get(it.get("status"))
                if mark:
                    t = f"[{mark}] {t}"
                if date:
                    t = f"{date}: {t}"
                out.append(wrap(t, "- ", "  "))
                pad = "  "
            else:
                out.append(wrap(area + item_text(it), "- ", "  "))
                pad = "  "
            for c in it.get("children", []):
                out.append(wrap(item_text(c, sub_prefix=c["id"]), pad + "- ", pad + "  "))
            if s["id"] == "next":
                out.append("")


# ---- printing

def print_tree(data, status=None, sec=None, project=None):
    for s in data["sections"]:
        if sec and s["id"] != sec:
            continue
        rows = []
        for it in s["items"]:
            if project is not None and it.get("project", "") != project:
                continue
            kids = [c for c in it.get("children", []) if not status or c["status"] == status]
            if status and it["status"] != status and not kids:
                continue
            mark = {"high": "!", "low": "."}.get(it.get("priority"), " ")
            rows.append(f" {mark}{it['id']:<34} {it['status']:<8} {it['title']}")
            for c in kids:
                rows.append(f"    {c['id']:<32} {c['status']:<8} {c['title']}")
        if rows:
            print(f"{s['title']} ({len(s['items'])})")
            print("\n".join(rows))


def print_item(s, parent, it):
    print(f"{it['id']} [{it['status']}] {it['title']}")
    print(f"  section: {s['title']}" + (f", under {parent['id']}" if parent else ""))
    for k in ("priority", "project", "blockedOn", "requestedBy", "date", "updated", "completed"):
        if it.get(k):
            print(f"  {k}: {it[k]}")
    print()
    print(textwrap.fill(it["body"], 100, initial_indent="  ", subsequent_indent="  "))
    for n in it.get("notes", []):
        print()
        print(textwrap.fill((f"[{n['date']}] " if n.get("date") else "") + n["text"], 100,
                            initial_indent="  - ", subsequent_indent="    "))
    for f in it.get("files", []):
        print(f"  file: {f}")
    for l in it.get("links", []):
        print(f"  link: {l['label']} <{l['url']}>")
    for c in it.get("children", []):
        print(f"  child: {c['id']} [{c['status']}] {c['title']}")


# ---- commands

def cmd_add(data, a):
    s = section(data, a.section)
    status = a.status or DEFAULT_STATUS[a.section]
    ids = all_ids(data)
    if a.parent:
        ps, parent, _, pit = find(data, a.parent)
        if parent is not None:
            raise SystemExit("sub-items go one level deep: give a top-level item as --parent")
        holder = pit.setdefault("children", [])
        iid = a.id
        if not iid:
            letters = [c["id"][len(pit["id"]):] for c in holder if c["id"].startswith(pit["id"])]
            nxt = max((l for l in letters if len(l) == 1 and l.isalpha()), default="`")
            iid = pit["id"] + chr(ord(nxt) + 1) if pit["id"].isdigit() else f"{pit['id']}-{slug(a.title, 3)}"
    else:
        holder = s["items"]
        iid = a.id
        if not iid and a.section == "next":
            iid = str(max((int(i) for i in ids if i.isdigit()), default=0) + 1)
        elif not iid:
            iid = SLUG_PREFIX.get(a.section, "") + (today() + "-" if a.section == "done" else "") + slug(a.title)
    if iid in ids:
        raise SystemExit(f"id {iid!r} is taken; pass --id")
    it = {"id": iid, "title": a.title, "status": status, "requestedBy": a.requested_by, "date": a.date or today(), "body": a.body}
    if a.priority and a.priority != "normal":
        it["priority"] = a.priority
    if a.project and not a.parent:
        if a.project not in [p["id"] for p in data.get("projects", [])]:
            raise SystemExit(f"no project {a.project!r}: add it with newproject")
        it["project"] = a.project
    if a.blocked_on:
        it["blockedOn"] = a.blocked_on
    if a.section == "done":
        it["completed"] = today()
    holder.append(it) if a.section != "done" else holder.insert(0, it)
    print(f"added {iid}")


def touch_item(it):
    it["updated"] = today()


# Finished work (fixed, awaiting Majeric's look; checked by Majeric) lives in the Done section with its status shown
FINISHED = ("fixed", "checked", "done")


def to_done(data, s, parent, holder, it):
    """Moves a finished top-level item into the Done section, keeping its status (a sub-item stays with its parent)"""
    if s["id"] == "done" or parent is not None:
        return False
    holder.remove(it)
    it.setdefault("completed", today())
    section(data, "done")["items"].insert(0, it)
    data["now"] = [n for n in data["now"] if n.get("item") != it["id"]]
    return True


def cmd_set(data, a):
    s, parent, holder, it = find(data, a.id)
    if a.status is None and a.priority is None and a.blocked_on is None:
        raise SystemExit("nothing to change: give --status, --priority and/or --blocked-on")
    if a.status:
        it["status"] = a.status
    if a.priority == "normal":
        it.pop("priority", None)
    elif a.priority:
        it["priority"] = a.priority
    if a.blocked_on is not None:
        it["blockedOn"] = a.blocked_on
    touch_item(it)
    moved = a.status in FINISHED and to_done(data, s, parent, holder, it)
    print(f"{a.id}: {it['status']}" + (f", {a.priority} priority" if a.priority else "") + (" (moved to Done)" if moved else ""))


def cmd_tidy(data, a):
    """Moves every finished (fixed or checked) top-level item into the Done section"""
    moved = [it["id"] for s, parent, holder, it in list(walk(data)) if it.get("status") in FINISHED and to_done(data, s, parent, holder, it)]
    print(f"moved {len(moved)} to Done" + (": " + ", ".join(moved) if moved else ""))


def cmd_note(data, a):
    _, _, _, it = find(data, a.id)
    it.setdefault("notes", []).append({"date": today(), "text": " ".join(a.text)})
    touch_item(it)
    print(f"{a.id}: note added")


def cmd_edit(data, a):
    _, _, _, it = find(data, a.id)
    if a.title is None and a.body is None:
        raise SystemExit("nothing to change: give --title and/or --body")
    if a.title is not None:
        it["title"] = a.title
    if a.body is not None:
        it["body"] = a.body
    touch_item(it)
    print(f"{a.id}: edited")


def cmd_done(data, a):
    s, parent, holder, it = find(data, a.id)
    if s["id"] == "done":
        raise SystemExit(f"{a.id} is already done")
    holder.remove(it)
    if parent is not None and not parent["children"]:
        del parent["children"]
    it["status"] = "done"
    it["completed"] = today()
    it.pop("blockedOn", None)
    note = f"Done {today()}" + (f": {a.note}" if a.note else ".")
    it.setdefault("notes", []).append({"date": today(), "text": note})
    touch_item(it)
    section(data, "done")["items"].insert(0, it)
    data["now"] = [n for n in data["now"] if n.get("item") != a.id]
    print(f"{a.id}: done")


def backlog(data):
    """The Backlog section (retired items, won't do), made before Done the first time it's needed"""
    for s in data["sections"]:
        if s["id"] == "backlog":
            return s
    s = {"id": "backlog", "title": "Backlog: retired, won't do",
         "intro": "Items Majeric retired (the To-do window's Retire button, or `todo.py retire`), kept for the record.",
         "items": []}
    at = next((i for i, x in enumerate(data["sections"]) if x["id"] == "done"), len(data["sections"]))
    data["sections"].insert(at, s)
    return s


def cmd_retire(data, a):
    """Retires an active item: status wontdo, moved (with its sub-items) to the Backlog section"""
    s, parent, holder, it = find(data, a.id)
    if s["id"] in ("done", "backlog"):
        raise SystemExit(f"{a.id} is already {'retired' if s['id'] == 'backlog' else 'done'}")
    holder.remove(it)
    if parent is not None and not parent["children"]:
        del parent["children"]
    it["status"] = "wontdo"
    it.pop("blockedOn", None)
    note = f"Retired {today()}: won't do" + (f". {a.note}" if a.note else ".")
    it.setdefault("notes", []).append({"date": today(), "text": note})
    touch_item(it)
    backlog(data)["items"].insert(0, it)
    data["now"] = [n for n in data["now"] if n.get("item") != a.id]
    print(f"{a.id}: retired (won't do)")


def cmd_project(data, a):
    _, parent, _, it = find(data, a.id)
    if parent is not None:
        raise SystemExit(f"{a.id} is a sub-item: it belongs to {parent['id']}'s project; file {parent['id']} instead")
    if a.project and a.project not in [p["id"] for p in data.get("projects", [])]:
        raise SystemExit(f"no project {a.project!r}: add it with newproject")
    if a.project:
        it["project"] = a.project
    else:
        it.pop("project", None)
    touch_item(it)
    print(f"{a.id}: project {a.project or '(none)'}")


def cmd_newproject(data, a):
    projects = data.setdefault("projects", [])
    if any(p["id"] == a.id for p in projects):
        raise SystemExit(f"project {a.id!r} already exists")
    projects.append({"id": a.id, "title": a.title, "intro": a.intro})
    print(f"project {a.id}: added")


def cmd_projects(data, a):
    counts = {}
    for _, parent, _, it in walk(data):
        if parent is None and it.get("project"):
            counts[it["project"]] = counts.get(it["project"], 0) + 1
    for p in data.get("projects", []):
        print(f"  {p['id']:<24} {counts.get(p['id'], 0):>4} items  {p['title']}")


def cmd_move(data, a):
    s, parent, holder, it = find(data, a.id)
    if a.to:
        if parent is not None:
            raise SystemExit(f"{a.id} is a sub-item: move {parent['id']} instead")
        holder.remove(it)
        section(data, a.to)["items"].append(it)
        touch_item(it)
        print(f"{a.id}: moved to {a.to}")
        return
    if a.under:
        _, pparent, _, pit = find(data, a.under)
        if pparent is not None:
            raise SystemExit("sub-items go one level deep: give a top-level item to go under")
        if it.get("children"):
            raise SystemExit(f"{a.id} has sub-items of its own; it can't become one")
        if pit is it:
            raise SystemExit("an item can't go under itself")
        holder.remove(it)
        if parent is not None and not parent["children"]:
            del parent["children"]
        it.pop("project", None)   # a sub-item goes with its parent's area
        pit.setdefault("children", []).append(it)
        touch_item(it)
        print(f"{a.id}: now under {a.under}")
        return
    holder.remove(it)
    if a.top:
        holder.insert(0, it)
    else:
        other = a.before or a.after
        idx = next((i for i, x in enumerate(holder) if x["id"] == other), None)
        if idx is None:
            holder.append(it)
            raise SystemExit(f"{other!r} isn't in the same list as {a.id}")
        holder.insert(idx if a.before else idx + 1, it)
    print(f"{a.id}: moved")


def cmd_now(data, a):
    lines = []
    for t in a.text:
        m = re.match(r"^\[([a-z0-9-]+)\]\s*(.*)$", t)
        if m:
            find(data, m.group(1))
            lines.append({"text": m.group(2), "item": m.group(1)})
        else:
            lines.append({"text": t})
    data["now"] = lines
    print(f"now: {len(lines)} line(s)")


def main(argv=None):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    p = argparse.ArgumentParser(prog="todo.py", description=__doc__.split("\n")[0],
                                formatter_class=argparse.RawDescriptionHelpFormatter,
                                epilog="See the top of tools/todo.py for the workflow.")
    sub = p.add_subparsers(dest="cmd", required=True)
    q = sub.add_parser("list"); q.add_argument("--status", choices=STATUSES); q.add_argument("--section", choices=SECTIONS)
    q.add_argument("--project", help="only this project's items (\"\" for those in none)")
    q = sub.add_parser("show"); q.add_argument("id")
    q = sub.add_parser("add")
    q.add_argument("section", choices=SECTIONS); q.add_argument("--title", required=True); q.add_argument("--body", required=True)
    q.add_argument("--status", choices=STATUSES); q.add_argument("--requested-by"); q.add_argument("--parent")
    q.add_argument("--id"); q.add_argument("--blocked-on"); q.add_argument("--date", help="first asked for (default today)")
    q.add_argument("--project", help="file it under this project (top-level items; sub-items go with their parent)")
    q.add_argument("--priority", choices=["high", "normal", "low"])
    q = sub.add_parser("set"); q.add_argument("id"); q.add_argument("--status", choices=STATUSES)
    q.add_argument("--priority", choices=["high", "normal", "low"]); q.add_argument("--blocked-on")
    q = sub.add_parser("note"); q.add_argument("id"); q.add_argument("text", nargs="+")
    q = sub.add_parser("edit"); q.add_argument("id"); q.add_argument("--title"); q.add_argument("--body")
    q = sub.add_parser("done"); q.add_argument("id"); q.add_argument("--note")
    q = sub.add_parser("retire"); q.add_argument("id"); q.add_argument("--note")
    sub.add_parser("tidy")
    q = sub.add_parser("project"); q.add_argument("id"); q.add_argument("project")
    q = sub.add_parser("newproject"); q.add_argument("id"); q.add_argument("--title", required=True); q.add_argument("--intro")
    q = sub.add_parser("projects")
    q = sub.add_parser("move"); q.add_argument("id")
    g = q.add_mutually_exclusive_group(required=True)
    g.add_argument("--top", action="store_true"); g.add_argument("--before"); g.add_argument("--after")
    g.add_argument("--to", choices=SECTIONS); g.add_argument("--under")
    q = sub.add_parser("now"); q.add_argument("text", nargs="+")
    sub.add_parser("render")
    sub.add_parser("validate")
    a = p.parse_args(argv)

    data = load()
    if a.cmd == "list":
        print_tree(data, a.status, a.section, a.project)
    elif a.cmd == "show":
        s, parent, _, it = find(data, a.id)
        print_item(s, parent, it)
    elif a.cmd == "render":
        write(MD_PATH, render(normalise(data)))
        print(f"wrote {MD_PATH}")
    elif a.cmd == "validate":
        errors = validate(data)
        if errors:
            print("\n".join(errors))
            return 1
        n = sum(1 for _ in walk(data))
        print(f"ok: {n} items in {len(data['sections'])} sections, {len(data['now'])} now line(s)")
    else:
        {"project": cmd_project, "newproject": cmd_newproject, "projects": cmd_projects,
         "add": cmd_add, "set": cmd_set, "note": cmd_note, "edit": cmd_edit, "done": cmd_done, "retire": cmd_retire, "tidy": cmd_tidy, "move": cmd_move,
         "now": cmd_now}[a.cmd](data, a)
        save(data)
    return 0


if __name__ == "__main__":
    sys.exit(main())
