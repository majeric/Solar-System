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
  add SECTION --title T --body B [--status S] [--requested-by X] [--parent ID] [--id ID] [--date D]
                                         SECTION: next | design | bugs | done. Next items get the next number,
                                         sub-items (--parent 1) the next letter (1i), others a slug id (bug-...)
  set ID --status S [--blocked-on T]     change the status (--blocked-on "" clears what Majeric is asked)
  note ID TEXT                           append a dated note to the item's history
  edit ID [--title T] [--body B]         reword an item
  done ID [--note T]                     move it to Done with today's date (keeps its id and history)
  move ID (--top | --before OTHER | --after OTHER)
                                         reorder within its list (priority is the order)
  now TEXT...                            replace the Now list; "[12] text" links a line to item 12
  render                                 regenerate docs/todo.md
  validate                               check the file against the schema's rules

Statuses: todo, now (being worked on), look (built, awaiting Majeric's look), blocked (needs Majeric; say what in
--blocked-on), decided, idea, bug, fixed, checked, done.

Writing keeps a fixed key order and 2-space indentation so diffs stay readable, and stamps "updated" on the file and
the item. Standard library only.
"""
import argparse
import datetime
import json
import re
import sys
import textwrap
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
JSON_PATH = ROOT / "docs" / "todo.json"
SCHEMA_PATH = ROOT / "docs" / "todo.schema.json"
MD_PATH = ROOT / "docs" / "todo.md"

STATUSES = ["todo", "now", "look", "blocked", "decided", "idea", "bug", "fixed", "checked", "done"]
SECTIONS = ["next", "design", "bugs", "done"]
DEFAULT_STATUS = {"next": "todo", "design": "idea", "bugs": "bug", "done": "done"}
SLUG_PREFIX = {"design": "design-", "bugs": "bug-", "done": "done-"}

TOP_KEYS = ["updated", "intro", "now", "sections"]
SECTION_KEYS = ["id", "title", "requestedBy", "date", "intro", "items"]
ITEM_KEYS = ["id", "title", "status", "blockedOn", "requestedBy", "date", "updated", "completed", "body", "notes",
             "files", "links", "children"]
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
    Path(path).write_text(text, encoding="utf-8", newline="\n")
    if render_md and Path(path) == Path(JSON_PATH):
        Path(MD_PATH).write_text(render(data), encoding="utf-8", newline="\n")
    return data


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
    tag = f" [{status}]" if show_status and status not in ("todo", "idea", "done") else ""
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
        for it in s["items"]:
            if s["id"] == "next" and it["id"].isdigit():
                lead = f"{it['id']}. "
                out.append(wrap(item_text(it), lead, " " * len(lead)))
                pad = " " * len(lead)
            elif s["id"] == "done":
                date = it.get("completed") or it.get("date")
                t = item_text(it, show_status=False)
                if date:
                    t = f"{date}: {t}"
                out.append(wrap(t, "- ", "  "))
                pad = "  "
            else:
                out.append(wrap(item_text(it), "- ", "  "))
                pad = "  "
            for c in it.get("children", []):
                out.append(wrap(item_text(c, sub_prefix=c["id"]), pad + "- ", pad + "  "))
            if s["id"] == "next":
                out.append("")
        if s["id"] != "next":
            out.append("")
    return "\n".join(out).rstrip() + "\n"


# ---- printing

def print_tree(data, status=None, sec=None):
    for s in data["sections"]:
        if sec and s["id"] != sec:
            continue
        rows = []
        for it in s["items"]:
            kids = [c for c in it.get("children", []) if not status or c["status"] == status]
            if status and it["status"] != status and not kids:
                continue
            rows.append(f"  {it['id']:<34} {it['status']:<8} {it['title']}")
            for c in kids:
                rows.append(f"    {c['id']:<32} {c['status']:<8} {c['title']}")
        if rows:
            print(f"{s['title']} ({len(s['items'])})")
            print("\n".join(rows))


def print_item(s, parent, it):
    print(f"{it['id']} [{it['status']}] {it['title']}")
    print(f"  section: {s['title']}" + (f", under {parent['id']}" if parent else ""))
    for k in ("blockedOn", "requestedBy", "date", "updated", "completed"):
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
            iid = SLUG_PREFIX[a.section] + (today() + "-" if a.section == "done" else "") + slug(a.title)
    if iid in ids:
        raise SystemExit(f"id {iid!r} is taken; pass --id")
    it = {"id": iid, "title": a.title, "status": status, "requestedBy": a.requested_by, "date": a.date or today(), "body": a.body}
    if a.blocked_on:
        it["blockedOn"] = a.blocked_on
    if a.section == "done":
        it["completed"] = today()
    holder.append(it) if a.section != "done" else holder.insert(0, it)
    print(f"added {iid}")


def touch_item(it):
    it["updated"] = today()


def cmd_set(data, a):
    _, _, _, it = find(data, a.id)
    it["status"] = a.status
    if a.blocked_on is not None:
        it["blockedOn"] = a.blocked_on
    touch_item(it)
    print(f"{a.id}: {a.status}")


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


def cmd_move(data, a):
    _, _, holder, it = find(data, a.id)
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
    q = sub.add_parser("show"); q.add_argument("id")
    q = sub.add_parser("add")
    q.add_argument("section", choices=SECTIONS); q.add_argument("--title", required=True); q.add_argument("--body", required=True)
    q.add_argument("--status", choices=STATUSES); q.add_argument("--requested-by"); q.add_argument("--parent")
    q.add_argument("--id"); q.add_argument("--blocked-on"); q.add_argument("--date", help="first asked for (default today)")
    q = sub.add_parser("set"); q.add_argument("id"); q.add_argument("--status", required=True, choices=STATUSES)
    q.add_argument("--blocked-on")
    q = sub.add_parser("note"); q.add_argument("id"); q.add_argument("text", nargs="+")
    q = sub.add_parser("edit"); q.add_argument("id"); q.add_argument("--title"); q.add_argument("--body")
    q = sub.add_parser("done"); q.add_argument("id"); q.add_argument("--note")
    q = sub.add_parser("move"); q.add_argument("id")
    g = q.add_mutually_exclusive_group(required=True)
    g.add_argument("--top", action="store_true"); g.add_argument("--before"); g.add_argument("--after")
    q = sub.add_parser("now"); q.add_argument("text", nargs="+")
    sub.add_parser("render")
    sub.add_parser("validate")
    a = p.parse_args(argv)

    data = load()
    if a.cmd == "list":
        print_tree(data, a.status, a.section)
    elif a.cmd == "show":
        s, parent, _, it = find(data, a.id)
        print_item(s, parent, it)
    elif a.cmd == "render":
        Path(MD_PATH).write_text(render(normalise(data)), encoding="utf-8", newline="\n")
        print(f"wrote {MD_PATH}")
    elif a.cmd == "validate":
        errors = validate(data)
        if errors:
            print("\n".join(errors))
            return 1
        n = sum(1 for _ in walk(data))
        print(f"ok: {n} items in {len(data['sections'])} sections, {len(data['now'])} now line(s)")
    else:
        {"add": cmd_add, "set": cmd_set, "note": cmd_note, "edit": cmd_edit, "done": cmd_done, "move": cmd_move,
         "now": cmd_now}[a.cmd](data, a)
        save(data)
    return 0


if __name__ == "__main__":
    sys.exit(main())
