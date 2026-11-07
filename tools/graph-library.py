"""The graph library (Majeric, 2026-11-06: "a journal entry which is a library of all the graph-based models we have. Build a tool
that will catalogue renders of them so you're not wasting tokens. Categorize the models."). Finds every Geometry Nodes graph under
Assets/GeometryNodes, folds variants that differ only by a colour or earth into one entry, sorts the entries into categories by the
rules in tools/graph-library-rules.json, has the editor render the ones whose asset changed (GraphLibrary.cs, in batches, each under
the editor lock), and writes docs/journal/graph-library.json and the library part of docs/journal/graph-library.html. No agent needs
to look at a picture to keep it current.

    python tools/graph-library.py              # render what changed since the last run, then rebuild the page
    python tools/graph-library.py --all        # render every entry again
    python tools/graph-library.py --page-only  # rebuild the manifest's categories and the page, no editor
    python tools/graph-library.py --batch 30   # graphs per locked batch (default 40)

Unity: Tools > Geometry Nodes > Graph Library runs the first. Each batch takes the editor lock, checks for play, renders, and lets go,
so other agents get turns between batches. Manifold status is read from Temp/manifold-report-all.tsv when tools/manifold-report.py
has written it. A graph's thumbnail is redrawn when its asset file changes; a change only to a node group it uses isn't seen
(run --all then).
"""
import argparse
import fnmatch
import hashlib
import html
import json
import os
import re
import subprocess
import sys
import struct
import time

# The use scan walks sets of names, whose order changes with Python's hash seed: a fixed seed gives the same reasons ("named
# in", "used inside") every run, so the manifest only changes when the graphs do
if os.environ.get("PYTHONHASHSEED") != "0":
    os.environ["PYTHONHASHSEED"] = "0"
    sys.exit(subprocess.run([sys.executable] + sys.argv).returncode)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GRAPHS = os.path.join(ROOT, "Assets", "GeometryNodes")
RULES = os.path.join(ROOT, "tools", "graph-library-rules.json")
MANIFEST = os.path.join(ROOT, "docs", "journal", "graph-library.json")
PAGE = os.path.join(ROOT, "docs", "journal", "graph-library.html")
THUMBS = os.path.join(ROOT, "docs", "journal", "img", "graph-library")
WORK = os.path.join(ROOT, "Temp", "graph-library")
MESHES = os.path.join(WORK, "mesh")
MODELS = os.path.join(ROOT, "docs", "journal", "models")
MANIFOLD = os.path.join(ROOT, "Temp", "manifold-report-all.tsv")
GRAPH_SCRIPT = "guid: 78f302366a534e1bae185fee55487c0f"
BEGIN, END = "<!-- library:begin -->", "<!-- library:end -->"
# The audit's filters (Majeric, 2026-11-07: "make this interactive so that I can audit the models"): verdicts kept in the
# published page's store, see the audit script in the page
AUDIT_FILTERS = [("", "Any verdict"), ("none", "Not audited"), ("improve", "Needs work"), ("add", "To add"), ("deprecate", "To deprecate"),
                 ("fine", "Fine"), ("note", "Has a note")]
STATUSES = [("in use", "In use"), ("reference", "Reference"), ("future", "Unused, for the future"), ("deprecated", "Probably deprecated")]


def unity(*args, check=True):
    result = subprocess.run([sys.executable, "tools/unity.py", "--who", "graph-library", *args], cwd=ROOT, capture_output=True, text=True)
    if check and result.returncode != 0:
        sys.exit(f"tools/unity.py {' '.join(args[:1])} failed: {(result.stdout + result.stderr).strip()[-400:]}")
    return result


def is_graph(path):
    with open(path, encoding="utf-8", errors="replace") as f:
        for _ in range(12):
            line = f.readline()
            if not line:
                return False
            if "m_Script:" in line:
                return GRAPH_SCRIPT in line
    return False


def scan(rules):
    """Every graph: (relative path without .asset, file path)"""
    skip = [s.lower() for s in rules["skipFolders"]]
    found = []
    for folder, dirs, files in os.walk(GRAPHS):
        rel_folder = os.path.relpath(folder, GRAPHS).replace("\\", "/").lower()
        dirs[:] = [d for d in dirs if not any(f"{rel_folder}/{d.lower()}".lstrip("./") == s or d.lower() == s for s in skip)]
        for name in files:
            if name.endswith(".asset"):
                path = os.path.join(folder, name)
                if is_graph(path):
                    rel = os.path.relpath(path, GRAPHS).replace("\\", "/")[:-len(".asset")]
                    found.append((rel, path))
    return sorted(found)


def group(graphs, rules):
    """Entries: graphs whose names differ only by a variant word, in the same folder (or an aliased one), become one"""
    words = rules["variantWords"]
    aliases = {k.lower(): v.lower() for k, v in rules["folderAliases"].items()}
    groups = {}
    for rel, path in graphs:
        folder, _, name = rel.rpartition("/")
        key_folder = aliases.get(folder.lower(), folder.lower())
        parts = name.split(" ")
        variant = parts[-1] if len(parts) > 1 and parts[-1] in words else None
        base = " ".join(parts[:-1]) if variant else name
        if folder.lower() in aliases:
            variant = (variant + " " if variant else "") + folder.rpartition("/")[2]
        groups.setdefault((key_folder, base.lower()), []).append({"rel": rel, "path": path, "name": name, "base": base, "variant": variant})
    entries = []
    for members in groups.values():
        order = {w: i for i, w in enumerate(words)}
        members.sort(key=lambda m: (m["variant"] is not None, order.get((m["variant"] or "").split(" ")[0], 99), m["rel"]))
        lead = members[0]
        entries.append({
            "rel": lead["rel"], "path": lead["path"], "name": lead["base"] if len(members) > 1 else lead["name"],
            "variants": [m["variant"] or "plain" for m in members] if len(members) > 1 else [],
            "variantPaths": [os.path.relpath(m["path"], ROOT).replace("\\", "/") for m in members[1:]],
        })
    return sorted(entries, key=lambda e: e["rel"].lower())


def categorise(rel, rules):
    """What the model is first (a tree is a tree in any folder), then where it lives"""
    low = rel.lower()
    name = low.rpartition("/")[2]
    by_name = not any(fnmatch.fnmatch(low, p) for p in rules.get("kindsSkip", []))
    for kind in rules.get("kinds", []):
        if any(fnmatch.fnmatch(low, p) for p in kind.get("paths", [])) or (by_name and any(fnmatch.fnmatch(name, p) for p in kind.get("names", []))):
            return kind["name"]
    for category in rules["categories"]:
        if any(fnmatch.fnmatch(low, p) for p in category["patterns"]):
            return category["name"]
    return "Uncategorised"


def slug(rel):
    return re.sub(r"[^a-z0-9]+", "-", rel.lower()).strip("-")


def digest(path):
    h = hashlib.md5()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def manifold_status():
    if not os.path.exists(MANIFOLD):
        return {}
    import csv
    with open(MANIFOLD, encoding="utf8") as f:
        return {r["path"]: r["manifold"] for r in csv.DictReader(f, delimiter="\t") if r["mesh"] == "all"}


def render_batch(timeout):
    """Inside the lock: has the editor render the job file's graphs, and waits up to timeout seconds"""
    progress = os.path.join(WORK, "progress.txt")
    if os.path.exists(progress):
        os.remove(progress)
    state = unity("playing", check=False).stdout.strip().splitlines()[-1:] or [""]
    if state[0] != "False":
        sys.exit("the editor is playing (or didn't answer): not rendering")
    unity("eval", "return GraphLibrary.Start();")
    start = time.time()
    while True:
        state = open(progress).read().strip() if os.path.exists(progress) else "starting"
        if state.startswith("done") or state.startswith("stopped"):
            print(state)
            sys.exit(0 if state.startswith("done") else 2)
        if time.time() - start > timeout:
            sys.exit(f"cut short after {timeout:.0f} s at {state}")
        time.sleep(1)


def card(e, notes):
    image = f'<img src="img/graph-library/{e["id"]}.jpg" alt="{html.escape(e["name"])}, rendered from its graph" loading="lazy" width="256" height="256">' \
        if e.get("image") else '<div class="lib-none">no geometry</div>'
    facts = []
    if e.get("triangles"):
        facts.append(f'{e["triangles"]:,} tris')
    if e.get("manifold") in ("yes", "no"):
        facts.append(f'<b class="lib-{"ok" if e["manifold"] == "yes" else "bad"}">{"manifold" if e["manifold"] == "yes" else "not manifold"}</b>')
    if e.get("error"):
        facts.append('<b class="lib-bad">error</b>')
    variants = f'<small>{len(e["variants"])} variants: {html.escape(", ".join(e["variants"]))}</small>' if e["variants"] else ""
    label = dict(STATUSES)[e["status"]]
    badges = f'<span class="lib-badge lib-st-{e["status"].replace(" ", "-")}">{label}</span>' + ('<span class="lib-badge lib-place">Place</span>' if e["place"] else "")
    replaced = f'<small>Superseded by {html.escape(e["supersededBy"])}</small>' if e.get("supersededBy") else ""
    note = notes.get(e["rel"].lower())
    note = f'<small class="lib-note">{html.escape(note)}</small>' if note else ""
    facts.append(f'<span class="lib-src">{html.escape(e["rel"].rpartition("/")[0])}</span>')
    # A card with a model opens the 3D viewer
    model = (f' data-model="{html.escape(e["model"])}" tabindex="0" role="button" '
             f'aria-label="{html.escape(e["name"])}: view in 3D"') if e.get("model") else ""
    view = '<span class="lib-badge lib-3d">3D</span>' if e.get("model") else ""
    return (f'<figure class="lib-card" data-id="{e["id"]}" data-path="{html.escape(e["path"])}" data-tris="{e.get("triangles") or 0}" data-status="{e["status"]}" '
            f'data-name="{html.escape(e["name"].lower())} {html.escape(e["rel"].lower())}"{model} '
            f'title="{html.escape(e["path"])}: {html.escape(e.get("why", ""))}">'
            f'{image}<figcaption>{badges}{view}<strong>{html.escape(e["name"])}</strong>{variants}{replaced}{note}<small>{" &middot; ".join(facts)}</small></figcaption></figure>')


def write_page(manifest):
    entries = manifest["entries"]
    rules = json.load(open(RULES, encoding="utf-8"))
    order = [c["name"] for c in rules["categories"]]
    # Kinds after the places and examples, before the buildings
    kinds = [k["name"] for k in rules.get("kinds", [])]
    order = order[:2] + kinds + [c for c in order[2:] if c not in kinds] + ["Uncategorised"]
    # Two views: the game's models, and the places and references (the Landscape scene, the examples), never mixed
    groups = rules.get("groups", {})
    views = [("models", groups.get("models", "Game models")), ("reference", groups.get("reference", "Places and references"))]
    notes = {k: v for k, v in rules.get("notes", {}).items() if not k.startswith("_")}
    for e in entries:
        e["_group"] = "reference" if e["status"] == "reference" else "models"
    graphs = sum(1 + len(e["variantPaths"]) for e in entries)
    by_status = {s: sum(1 for e in entries if e["status"] == s) for s, _ in STATUSES}
    by_view = {v: sum(1 for e in entries if e["_group"] == v) for v, _ in views}
    places = sum(1 for e in entries if e["place"])
    out = [BEGIN, f'<p class="lib-summary">{len(entries)} entries from {graphs} graphs, rendered by <code>tools/graph-library.py</code> '
                  f'on {html.escape(manifest["updated"])}: ' + ", ".join(f"{by_status[s]} {label.lower()}" for s, label in STATUSES)
                  + f'. {places} build a whole place rather than a model.</p>',
           '<div class="lib-controls"><div class="lib-cats lib-views" role="tablist" aria-label="Views">'
           + "".join(f'<button type="button" role="tab"{" class=\"on\"" if v == "models" else ""} data-view="{v}">{html.escape(label)} <span>{by_view[v]}</span></button>'
                     for v, label in views) + '</div>',
           '<input type="search" id="lib-search" placeholder="Search names" aria-label="Search the library">',
           '<div class="lib-cats lib-statuses" data-view="models" role="group" aria-label="Status">'
           + "".join(f'<button type="button"{" class=\"on\"" if s == "in use" else ""} data-status="{s}">{label} <span>{by_status[s]}</span></button>'
                     for s, label in STATUSES if s != "reference")
           + f'<button type="button" data-status="">Any status <span>{by_view["models"]}</span></button></div>',
           '<div class="lib-cats lib-categories" role="group" aria-label="Categories"><button type="button" class="on" data-cat="">All</button>']
    for v, _ in views:
        for c in order:
            n = sum(1 for e in entries if e["_group"] == v and e["category"] == c)
            if n:
                out.append(f'<button type="button" data-view="{v}" data-cat="{html.escape(c)}">{html.escape(c)} <span>{n}</span></button>')
    out.append("</div>")
    out.append('<div class="lib-cats lib-audits" role="group" aria-label="Audit" hidden>'
               + "".join(f'<button type="button"{" class=\"on\"" if key == "" else ""} data-audit="{key}">{label} <span></span></button>'
                         for key, label in AUDIT_FILTERS)
               + '<small class="lib-audit-progress"></small></div></div>')
    if groups.get("referenceIntro"):
        out.append(f'<p class="lib-intro" data-view="reference">{html.escape(groups["referenceIntro"])}</p>')
    for v, _ in views:
        for c in order:
            members = [e for e in entries if e["_group"] == v and e["category"] == c]
            if not members:
                continue
            out.append(f'<section class="lib-section" data-view="{v}" data-cat="{html.escape(c)}"><h2>{html.escape(c)} <span>{len(members)}</span></h2><div class="lib-grid">')
            for e in members:
                out.append(card(e, notes))
            out.append("</div></section>")
    for e in entries:
        del e["_group"]
    out.append(END)
    text = open(PAGE, encoding="utf-8").read()
    if BEGIN not in text or END not in text:
        sys.exit(f"{PAGE} has no {BEGIN} ... {END} markers")
    head, _, rest = text.partition(BEGIN)
    _, _, tail = rest.partition(END)
    open(PAGE, "w", encoding="utf-8", newline="\n").write(head + "\n".join(out) + tail)


GUID = re.compile(r"guid: ([0-9a-f]{32})")
GRAPH_FOLDERS = os.path.join(ROOT, "Assets", "Scripts", "GeometryNodes", "GraphFolders.cs")


def graph_folders():
    """GraphFolders' two tables (folders, single graphs), read from its C#, so this tool resolves the old folder names code uses
    exactly as the game does"""
    text = open(GRAPH_FOLDERS, encoding="utf-8").read()
    folders_part, _, graphs_part = text.partition("Graphs = new")
    pair = re.compile(r'\{ "([^"]+)", "([^"]+)" \}')
    return dict(pair.findall(folders_part)), dict(pair.findall(graphs_part))


def resolve(rel, tables):
    """A graph's path as code names it (relative to Assets/GeometryNodes, without .asset) to where it is now"""
    folders, graphs = tables
    folder, _, name = rel.rpartition("/")
    if rel in graphs:
        return graphs[rel] + "/" + name
    if folder.endswith("/Levels") and folder[:-7] + "/" + name in graphs:
        return graphs[folder[:-7] + "/" + name] + "/Levels/" + name
    probe = folder
    while probe:
        if probe in folders:
            return folders[probe] + folder[len(probe):] + "/" + name
        probe = probe.rpartition("/")[0]
    return rel


def legacy_folder(rel_folder, name, tables):
    """The folder code knows a graph by: the inverse of resolve"""
    folders, graphs = tables
    for old, new in graphs.items():
        if new == rel_folder and old.rpartition("/")[2] == name:
            return old.rpartition("/")[0]
    for old, new in sorted(folders.items(), key=lambda kv: -len(kv[1])):
        if rel_folder == new or rel_folder.startswith(new + "/"):
            return old + rel_folder[len(new):]
    return rel_folder
LITERAL = re.compile(r'"((?:[^"\\\n]|\\.)*)"')


def guid_of(path):
    with open(path + ".meta", encoding="utf-8", errors="replace") as f:
        match = GUID.search(f.read(400))
    return match.group(1) if match else None


def guids_in(path):
    with open(path, encoding="utf-8", errors="replace") as f:
        return set(GUID.findall(f.read()))


def in_use(rules, reference):
    """Which graph files the game places, by three static scans, each found graph with why:
    1. assets: build scenes, every prefab and every non-graph asset under a Resources folder that references a graph's GUID
       (the build's own catalogue, Resources/GameAssets.asset, lists every graph, so it's left out);
    2. code: a graph's path, or its name as a whole string literal (or its name without its variant word), in the game's runtime
       C# (not Editor, example or retired code, and only files whose class other game code names, so dead catalogues don't count).
       A name several folders share counts only for the folders the same file names (a kit's Folder constant), or for all;
    3. graphs: everything an in-use graph references by GUID (its node groups and instanced graphs), followed through.
    Graphs under Assets/Resources (loaded by folder, such as the ruins) count as placed."""
    usage = rules.get("usage", {})
    tables = graph_folders()
    files = {}
    for folder, dirs, names in os.walk(os.path.join(ROOT, "Assets")):
        for name in names:
            if name.endswith(".asset"):
                path = os.path.join(folder, name)
                if (folder.startswith(GRAPHS) or os.sep + "Resources" + os.sep in path + os.sep) and is_graph(path):
                    files[path] = guid_of(path)
    by_guid = {g: p for p, g in files.items() if g}
    found = {}

    def mark(path, why):
        if path not in found:
            found[path] = why

    # 1. Assets
    sources = []
    settings = open(os.path.join(ROOT, "ProjectSettings", "EditorBuildSettings.asset"), encoding="utf-8").read()
    for enabled, scene in re.findall(r"enabled: (\d)\s+path: (\S+)", settings):
        if enabled == "1":
            sources.append(os.path.join(ROOT, scene))
    skip_dirs = {d.lower() for d in usage.get("skipAssetFolders", [])}
    for folder, dirs, names in os.walk(os.path.join(ROOT, "Assets")):
        dirs[:] = [d for d in dirs if d.lower() not in skip_dirs]
        for name in names:
            path = os.path.join(folder, name)
            resources = os.sep + "Resources" + os.sep in path
            if name.endswith(".prefab") or (resources and name.endswith(".asset") and name != "GameAssets.asset" and path not in files):
                sources.append(path)
    for source in sources:
        for g in guids_in(source):
            if g in by_guid:
                mark(by_guid[g], "referenced by " + os.path.relpath(source, ROOT).replace("\\", "/"))
    for path in files:
        if os.sep + "Resources" + os.sep in path:
            mark(path, "loaded from Resources")

    # 2. Code
    code = []
    for folder, dirs, names in os.walk(os.path.join(ROOT, "Assets", "Scripts")):
        low = folder.replace("\\", "/").lower()
        if "/editor" in low or "/examples" in low or "/retired" in low:
            continue
        for name in names:
            if name.endswith(".cs"):
                text = open(os.path.join(folder, name), encoding="utf-8", errors="replace").read()
                code.append((name, set(LITERAL.findall(text)), text))
    # By file name, and by the name with its variant word taken off ("Balcony" for "Balcony Lime"), as kits name a part once
    # and add the earth or colour when loading it
    words = set(rules["variantWords"])
    graphs_by_name = {}
    families = {}
    for path in files:
        if path.startswith(GRAPHS):
            name = os.path.basename(path)[:-len(".asset")]
            graphs_by_name.setdefault(name, []).append(path)
            parts = name.split(" ")
            if len(parts) > 1 and parts[-1] in words:
                families.setdefault((os.path.dirname(path), " ".join(parts[:-1])), []).append(path)
    for (_, base), members in families.items():
        if len(members) > 1:
            graphs_by_name.setdefault(base, []).extend(members)
    # A file no other game code names (its class, by the file's name) is dead or editor-only: its names don't place anything
    # (the old world builder's KitCatalogue and WorldGraphs, for instance). Listed ones in the rules are left out too.
    ignored = {n.lower() for n in usage.get("ignoreCodeFiles", [])}
    live = []
    for name, literals, text in code:
        stem = name[:-3].split(".")[0]
        if name.lower() in ignored or any(fnmatch.fnmatch(name, pattern) for pattern in usage.get("ignoreCodePatterns", [])):
            continue
        word = re.compile(r"\b" + re.escape(stem) + r"\b")
        if any(word.search(other) for other_name, _, other in code if other_name.split(".")[0] != stem):
            live.append((name, literals, text))
    # Paths relative to Assets/GeometryNodes without .asset, as tables of forms write them ("Buildings/Civic/Civic Hall")
    by_rel = {os.path.relpath(p, GRAPHS).replace("\\", "/")[:-len(".asset")].lower(): p for p in files if p.startswith(GRAPHS)}
    for name, literals, text in live:
        for literal in literals:
            if "/" in literal:
                actual = resolve(literal.replace("Assets/GeometryNodes/", "").removesuffix(".asset"), tables).lower()
                if actual in by_rel:
                    mark(by_rel[actual], f"named in {name}")
            candidates = graphs_by_name.get(literal)
            if not candidates:
                continue
            hinted = [p for p in candidates if legacy_folder(os.path.relpath(os.path.dirname(p), GRAPHS).replace("\\", "/"), os.path.basename(p)[:-6], tables).split("/")[-1] in text]
            # A one-word name ("Core", "Door", "Lamp") is too common to trust without its folder named in the same file
            if not hinted and " " not in literal:
                continue
            for p in hinted or candidates:
                mark(p, f'named in {name} ("{literal}")')

    # Loaders that build a graph's name at run time (format strings, enums), listed in the rules
    by_rel_all = {os.path.relpath(p, GRAPHS).replace("\\", "/")[:-len(".asset")].lower(): p for p in files if p.startswith(GRAPHS)}
    for loader in usage.get("loadedByCode", []):
        for rel in loader["paths"]:
            if rel.lower() in by_rel_all:
                mark(by_rel_all[rel.lower()], "loaded by " + loader["by"])
            else:
                print(f"rules: loadedByCode names a graph that isn't there: {rel}")

    # 3. Graphs inside graphs
    # Reference graphs (the Landscape scene, the examples) place nothing in the game, so what they hold isn't followed
    def is_reference(path):
        rel = os.path.relpath(path, GRAPHS).replace("\\", "/")[:-len(".asset")].lower()
        return any(fnmatch.fnmatch(rel, p) for p in reference)
    for path in [p for p in found if is_reference(p)]:
        del found[path]
    queue = list(found)
    while queue:
        path = queue.pop()
        for g in sorted(guids_in(path)):
            inner = by_guid.get(g)
            if inner and inner != path and inner not in found:
                found[inner] = "used inside " + os.path.relpath(path, GRAPHS).replace("\\", "/")[:-len(".asset")]
                queue.append(inner)
    return found


def assign_status(entries, rules):
    """In use, reference, unused for the future, or unused and probably deprecated (with what superseded it); and whether an
    entry builds a whole place"""
    status = rules.get("status", {})
    found = in_use(rules, status.get("reference", []))
    by_path = {os.path.join(ROOT, e["path"].replace("/", os.sep)): e for e in entries}
    for e in entries:
        members = [e["path"]] + e["variantPaths"]
        whys = [found[os.path.join(ROOT, p.replace("/", os.sep))] for p in members if os.path.join(ROOT, p.replace("/", os.sep)) in found]
        low = e["rel"].lower()
        e.pop("supersededBy", None)
        if any(fnmatch.fnmatch(low, p) for p in status.get("reference", [])):
            e["status"], e["why"] = "reference", "kept as a reference: " + e["category"]
        elif whys:
            e["status"], e["why"] = "in use", whys[0]
        else:
            e["status"], e["why"] = "future", "not placed; nothing replaces it"
        size = e.get("size") or [0, 0, 0]
        places = status.get("places", {})
        e["place"] = bool(any(fnmatch.fnmatch(low, p) for p in places.get("patterns", []))
                          or max(size[0], size[2]) >= places.get("minSize", 1e9))
    # An unused entry named like an in-use one of the same category is taken as its older version
    in_use_names = {}
    for e in entries:
        if e["status"] == "in use":
            in_use_names.setdefault((e["category"], e["name"].lower()), e["rel"])
    for e in entries:
        if e["status"] != "future":
            continue
        low = e["rel"].lower()
        for rule in status.get("superseded", []):
            if any(fnmatch.fnmatch(low, p) for p in rule["patterns"]) and not any(fnmatch.fnmatch(low, p) for p in rule.get("except", [])):
                e["status"], e["supersededBy"] = "deprecated", rule["by"]
                break
        else:
            twin = in_use_names.get((e["category"], e["name"].lower()))
            if twin and twin != e["rel"]:
                e["status"], e["supersededBy"] = "deprecated", twin
        if e["status"] == "deprecated":
            e["why"] = "not placed; superseded by " + e["supersededBy"]
        elif any(fnmatch.fnmatch(low, p) for p in status.get("future", [])):
            e["why"] = "not placed; kept for later"


def read_mesh(path):
    """A model the editor exported (GraphLibrary.Export): positions (n, 3) float32, colours (n, 4) uint8, triangles (m, 3)"""
    import numpy as np
    data = open(path, "rb").read()
    if data[:4] != b"GLM1":
        raise ValueError(f"{path} is not a GLM1 mesh")
    n, i = struct.unpack_from("<ii", data, 4)
    at = 12
    positions = np.frombuffer(data, "<f4", n * 3, at).reshape(n, 3)
    at += n * 12
    colours = np.frombuffer(data, "u1", n * 4, at).reshape(n, 4)
    at += n * 4
    triangles = np.frombuffer(data, "<i4", i, at).reshape(-1, 3)
    return positions, colours, triangles


def quantise(positions, colours, triangles):
    """Positions as 16-bit integers across the model's bounds (KHR_mesh_quantization; the node's translation and scale undo
    it), then vertices with the same place and colour welded: the viewer shades flat from the faces, so no normals are kept"""
    import numpy as np
    # A few graphs leave vertices that aren't numbers (the rail's glass): they and their triangles are left out
    finite = np.isfinite(positions).all(1)
    if not finite.all():
        triangles = triangles[finite[triangles].all(1)]
        positions = np.where(finite[:, None], positions, 0)
    lo, hi = positions[finite].min(0), positions[finite].max(0)
    centre = (lo + hi) / 2
    half = np.maximum((hi - lo) / 2, 1e-4)
    q = np.round((positions - centre) / half * 32767).astype(np.int32)
    keys = np.concatenate([q, colours.astype(np.int32)], 1)
    unique, inverse = np.unique(keys, axis=0, return_inverse=True)
    tris = inverse.reshape(-1)[triangles]
    tris = tris[(tris[:, 0] != tris[:, 1]) & (tris[:, 1] != tris[:, 2]) & (tris[:, 0] != tris[:, 2])]
    return unique[:, :3].astype(np.int16), unique[:, 3:].astype(np.uint8), tris, centre, half


def write_glb(path, models):
    """One glTF binary holding several models, a node each named by its entry's id, colours in vertex colours (sRGB values,
    as the game's gamma colour space uses them)"""
    import numpy as np
    blob = bytearray()
    views, accessors, meshes, nodes = [], [], [], []

    def view(data, target, stride=None):
        while len(blob) % 4:
            blob.append(0)
        v = {"buffer": 0, "byteOffset": len(blob), "byteLength": len(data), "target": target}
        if stride:
            v["byteStride"] = stride
        blob.extend(data)
        views.append(v)
        return len(views) - 1

    for name, (q, colours, tris, centre, half) in models:
        padded = np.zeros((len(q), 4), np.int16)
        padded[:, :3] = q
        position = len(accessors)
        accessors.append({"bufferView": view(padded.tobytes(), 34962, 8), "componentType": 5122, "normalized": True, "count": len(q), "type": "VEC3",
                          "min": q.min(0).tolist(), "max": q.max(0).tolist()})
        colour = len(accessors)
        accessors.append({"bufferView": view(colours.tobytes(), 34962), "componentType": 5121, "normalized": True, "count": len(q), "type": "VEC4"})
        small = len(q) < 65536
        index = len(accessors)
        accessors.append({"bufferView": view(tris.astype(np.uint16 if small else np.uint32).tobytes(), 34963),
                          "componentType": 5123 if small else 5125, "count": tris.size, "type": "SCALAR"})
        meshes.append({"name": name, "primitives": [{"attributes": {"POSITION": position, "COLOR_0": colour}, "indices": index, "material": 0}]})
        nodes.append({"name": name, "mesh": len(meshes) - 1, "translation": [round(float(x), 5) for x in centre],
                      "scale": [round(float(x), 6) for x in half]})
    while len(blob) % 4:
        blob.append(0)
    gltf = {"asset": {"version": "2.0", "generator": "tools/graph-library.py", "extras": {"colours": "sRGB, as the game's gamma colour space uses them"}},
            "extensionsUsed": ["KHR_mesh_quantization"], "extensionsRequired": ["KHR_mesh_quantization"],
            "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}], "nodes": nodes, "meshes": meshes,
            "materials": [{"name": "Vertex colours", "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": 1}, "doubleSided": True}],
            "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(blob)}]}
    text = json.dumps(gltf, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(text) + 8 + len(blob)))
        f.write(struct.pack("<II", len(text), 0x4E4F534A) + text)
        f.write(struct.pack("<II", len(blob), 0x004E4942) + bytes(blob))


def bundle(entries, rules):
    """The 3D viewer's models: every entry exported at level 0 and small enough, bundled per category into a few GLB files
    (the published page may hold 511 files, and the thumbnails take most), each split when it passes bundleBytes"""
    viewer = rules.get("viewer", {})
    cap = viewer.get("maxTriangles", 100000)
    limit = viewer.get("bundleBytes", 4000000)
    os.makedirs(MODELS, exist_ok=True)
    written = set()
    by_category = {}
    for e in entries:
        e.pop("model", None)
        e.pop("modelSkipped", None)
        mesh = os.path.join(MESHES, e["id"] + ".bin")
        if not e.get("image"):
            e["modelSkipped"] = "no geometry"
        elif (e.get("triangles") or 0) > cap:
            e["modelSkipped"] = f"over {cap:,} triangles: thumbnail only"
        elif not os.path.exists(mesh) or e.get("meshHash") != e["hash"]:
            e["modelSkipped"] = "not exported"
        else:
            by_category.setdefault(e["category"], []).append(e)
    for category, members in by_category.items():
        stem = slug(category)[:40].strip("-")
        part, models, size = 1, [], 0

        def flush():
            name = f"{stem}.glb" if part == 1 else f"{stem}-{part}.glb"
            write_glb(os.path.join(MODELS, name), models)
            written.add(name)
            return name
        pending = []
        for e in members:
            model = quantise(*read_mesh(os.path.join(MESHES, e["id"] + ".bin")))
            cost = len(model[0]) * 12 + model[2].size * (2 if len(model[0]) < 65536 else 4)
            if models and size + cost > limit:
                name = flush()
                for p in pending:
                    p["model"] = "models/" + name
                part, models, size, pending = part + 1, [], 0, []
            models.append((e["id"], model))
            pending.append(e)
            size += cost
        if models:
            name = flush()
            for p in pending:
                p["model"] = "models/" + name
    for name in os.listdir(MODELS):
        if name.endswith(".glb") and name not in written:
            os.remove(os.path.join(MODELS, name))
    return sum(os.path.getsize(os.path.join(MODELS, n)) for n in written), len(written)


def export_artifact(folder):
    """The page ready to publish as a claude.ai artifact, which serves no .glb: the page, its stylesheet and script, the
    thumbnails, and each bundle as glTF JSON with its buffer embedded (models/<name>.gltf.json), the page pointed at those"""
    import base64
    import shutil
    folder = os.path.abspath(folder)
    for sub in ("models", os.path.join("img", "graph-library")):
        os.makedirs(os.path.join(folder, sub), exist_ok=True)
    journal = os.path.dirname(PAGE)
    page = open(PAGE, encoding="utf-8").read()
    page = re.sub(r'data-model="models/([^"]+)\.glb"', r'data-model="models/\1.gltf.json"', page)
    open(os.path.join(folder, "graph-library.html"), "w", encoding="utf-8", newline="\n").write(page)
    for name in ("journal.css", "journal.js"):
        shutil.copyfile(os.path.join(journal, name), os.path.join(folder, name))
    for name in os.listdir(THUMBS):
        if name.endswith(".jpg"):
            shutil.copyfile(os.path.join(THUMBS, name), os.path.join(folder, "img", "graph-library", name))
    total = 0
    for name in sorted(os.listdir(MODELS)):
        if not name.endswith(".glb"):
            continue
        data = open(os.path.join(MODELS, name), "rb").read()
        size, = struct.unpack_from("<I", data, 12)
        gltf = json.loads(data[20:20 + size])
        at = 20 + size
        length, = struct.unpack_from("<I", data, at)
        gltf["buffers"][0]["uri"] = "data:application/octet-stream;base64," + base64.b64encode(data[at + 8:at + 8 + length]).decode()
        out = os.path.join(folder, "models", name[:-4] + ".gltf.json")
        with open(out, "w", encoding="utf-8", newline="\n") as f:
            json.dump(gltf, f, separators=(",", ":"))
        total += os.path.getsize(out)
    files = sum(len(fs) for _, _, fs in os.walk(folder))
    print(f"artifact: {folder}, {files} files, models {total / 1e6:.1f} MB as glTF JSON")


def main():
    parser = argparse.ArgumentParser(description="Render the graph library and rebuild its journal page")
    parser.add_argument("--all", action="store_true", help="render every entry, not only changed ones")
    parser.add_argument("--page-only", action="store_true", help="no editor: categories and page from the manifest as it is")
    parser.add_argument("--batch", type=int, default=40, help="most graphs per locked batch")
    parser.add_argument("--seconds", type=float, default=90, help="expected seconds of rendering per locked batch (from last run's times)")
    parser.add_argument("--render-batch", type=float, default=0, help=argparse.SUPPRESS)
    parser.add_argument("--artifact", metavar="FOLDER", help="also write the page ready to publish as a claude.ai artifact into FOLDER "
                                                             "(bundles as .gltf.json, which artifacts serve; .glb they refuse)")
    args = parser.parse_args()
    if args.render_batch:
        render_batch(args.render_batch)

    started = time.time()
    rules = json.load(open(RULES, encoding="utf-8"))
    old = {e["path"]: e for e in json.load(open(MANIFEST, encoding="utf-8"))["entries"]} if os.path.exists(MANIFEST) else {}
    old_by_hash = {e["hash"]: e for e in old.values() if e.get("hash")}
    entries = group(scan(rules), rules)
    manifold = manifold_status()
    os.makedirs(THUMBS, exist_ok=True)
    os.makedirs(WORK, exist_ok=True)
    os.makedirs(MESHES, exist_ok=True)
    cap = rules.get("viewer", {}).get("maxTriangles", 100000)
    todo = []
    for e in entries:
        e["path"] = os.path.relpath(e.pop("path"), ROOT).replace("\\", "/")
        e["id"] = slug(e["rel"])
        e["category"] = categorise(e["rel"], rules)
        e["hash"] = digest(os.path.join(ROOT, e["path"]))
        before = old.get(e["path"]) or old_by_hash.get(e["hash"]) or {}
        # A graph that only moved keeps its numbers and its thumbnail, renamed for its new place
        if before and before.get("path") != e["path"] and before.get("hash") == e["hash"]:
            moved_from = os.path.join(THUMBS, before["id"] + ".jpg")
            moved_to = os.path.join(THUMBS, e["id"] + ".jpg")
            if os.path.exists(moved_from) and not os.path.exists(moved_to):
                os.replace(moved_from, moved_to)
            moved_from = os.path.join(MESHES, before["id"] + ".bin")
            moved_to = os.path.join(MESHES, e["id"] + ".bin")
            if os.path.exists(moved_from) and not os.path.exists(moved_to):
                os.replace(moved_from, moved_to)
            before = dict(before, path=e["path"])
        for k in ("triangles", "parts", "objects", "instances", "size", "input", "image", "error", "manifold", "meshHash", "model", "modelSkipped"):
            if k in before:
                e[k] = before[k]
        e["renderSeconds"] = before.get("renderSeconds")
        if manifold.get(e["path"]):
            e["manifold"] = manifold[e["path"]]
        thumb = os.path.join(THUMBS, e["id"] + ".jpg")
        e["_thumb"] = args.all or before.get("hash") != e["hash"] or (before.get("image") and not os.path.exists(thumb)) or "triangles" not in before
        # The 3D viewer's mesh: wanted unless the graph is known to be too big; exported again when the graph changed
        e["_mesh"] = (e.get("triangles") or 0) <= cap and bool(e["_thumb"] or (e.get("image") and (e.get("meshHash") != e["hash"]
                     or not os.path.exists(os.path.join(MESHES, e["id"] + ".bin")))))
        if e["_thumb"] or e["_mesh"]:
            todo.append(e)

    if not args.page_only and todo:
        # Batches by count and by last run's render times, so a batch of heavy Landscape graphs holds the lock no longer than
        # a batch of kit parts; each batch waits as long as its graphs should take, with room to spare
        by_path = {e["path"]: e for e in entries}
        batches, current, expected = [], [], 0.0
        for e in todo:
            cost = e.get("renderSeconds") or 1.0
            if current and (len(current) >= args.batch or expected + cost > args.seconds):
                batches.append((current, expected))
                current, expected = [], 0.0
            current.append(e)
            expected += cost
        if current:
            batches.append((current, expected))
        records = os.path.join(WORK, "records.jsonl")
        progress = os.path.join(WORK, "progress.txt")
        done = 0
        for batch, expected in batches:
            done += len(batch)
            with open(os.path.join(WORK, "job.txt"), "w", encoding="utf-8") as f:
                for e in batch:
                    thumb = os.path.join(THUMBS, e["id"] + ".jpg") if e["_thumb"] else ""
                    mesh = os.path.join(MESHES, e["id"] + ".bin") if e["_mesh"] else ""
                    f.write(e["path"] + "\t" + thumb + "\t" + mesh + "\n")
            label = f"graph library {done}/{len(todo)}"
            wait = max(280.0, expected * 4 + 60)
            result = subprocess.run([sys.executable, "tools/unity.py", "--who", "graph-library", "locked", label, "--",
                                     sys.executable, "tools/graph-library.py", "--render-batch", str(wait)], cwd=ROOT, capture_output=True, text=True)
            if result.returncode != 0:
                # Cut short or refused: let a job still running in the editor finish before reading what it wrote
                for _ in range(600):
                    state = open(progress).read() if os.path.exists(progress) else ""
                    if state.startswith("done") or state.startswith("stopped") or "playing" in result.stdout + result.stderr:
                        break
                    time.sleep(1)
            if os.path.exists(records):
                for line in open(records, encoding="utf-8"):
                    if line.strip():
                        r = json.loads(line)
                        e = by_path.get(r["path"])
                        if e:
                            e.update({k: r.get(k) for k in ("triangles", "parts", "objects", "instances", "size", "input", "image", "error")})
                            e["renderSeconds"] = r.get("seconds")
                            if r.get("mesh"):
                                e["meshHash"] = e["hash"]
            print(f"{label}: {(result.stdout + result.stderr).strip()[-160:]}", flush=True)
            if "playing" in result.stdout + result.stderr:
                print("stopped: the editor is playing; run again later to finish")
                break

    # Thumbnails of graphs that are gone
    live = {e["id"] for e in entries}
    for name in os.listdir(THUMBS):
        if name.endswith(".jpg") and name[:-4] not in live:
            os.remove(os.path.join(THUMBS, name))

    for e in entries:
        e.pop("_thumb", None)
        e.pop("_mesh", None)
    models = bundle(entries, rules) if not args.page_only else None
    assign_status(entries, rules)
    manifest = {"updated": time.strftime("%Y-%m-%d %H:%M"), "entries": entries}
    with open(MANIFEST, "w", encoding="utf-8", newline="\n") as f:
        json.dump(manifest, f, indent=1)
    write_page(manifest)

    counts = {}
    for e in entries:
        counts[e["category"]] = counts.get(e["category"], 0) + 1
    size = sum(os.path.getsize(os.path.join(THUMBS, n)) for n in os.listdir(THUMBS))
    print(f"{len(entries)} entries ({sum(1 + len(e['variantPaths']) for e in entries)} graphs), {len(todo)} rendered or due, "
          f"thumbnails {size / 1e6:.1f} MB, {time.time() - started:.0f} s")
    if models:
        skipped = [e for e in entries if e.get("modelSkipped") and e["modelSkipped"] != "no geometry"]
        print(f"3D models: {sum(1 for e in entries if e.get('model'))} in {models[1]} bundles, {models[0] / 1e6:.1f} MB; "
              f"{len(skipped)} without (besides those with no geometry): " + ", ".join(f"{e['rel']} ({e['modelSkipped']})" for e in skipped))
    for c, n in sorted(counts.items(), key=lambda kv: -kv[1]):
        print(f"  {n:4} {c}")
    statuses = {}
    for e in entries:
        statuses[e["status"]] = statuses.get(e["status"], 0) + 1
    print("Status: " + ", ".join(f"{n} {s}" for s, n in sorted(statuses.items(), key=lambda kv: -kv[1]))
          + f"; {sum(1 for e in entries if e['place'])} whole places")
    for e in entries:
        if e["status"] == "deprecated":
            print(f"  probably deprecated: {e['rel']} (superseded by {e['supersededBy']})")
    loose = [e["rel"] for e in entries if e["category"] == "Uncategorised"]
    if loose:
        print("Uncategorised (add patterns to tools/graph-library-rules.json):")
        for rel in loose:
            print("  " + rel)
    if args.artifact:
        export_artifact(args.artifact)
    failed = [e["rel"] for e in entries if e.get("error")]
    if failed:
        print(f"{len(failed)} graphs failed to build: " + ", ".join(failed[:12]))


main()
