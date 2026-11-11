"""Type-checks the game's C# outside Unity, so code can be checked while the editor is busy or someone is playing.

    python tools/typecheck.py              # every assembly: runtime ones first, then the editor ones against them
    python tools/typecheck.py runtime      # just the runtime assemblies
    python tools/typecheck.py keep-going   # carry on past a broken assembly (another agent's work in progress)

It compiles the project's assemblies with the .NET SDK's Roslyn compiler, against the references in Unity's
generated .csproj files: each assembly definition (.asmdef) under Assets/Scripts (GeometryNodes, GeometryNodes.Editor,
Heliopause.GeometryNodes, Heliopause.GeometryNodes.Editor) takes the .cs files in its folder, built after those it references, and the rest go to Assembly-CSharp, or Assembly-CSharp-Editor when in an Editor
folder. New files are picked up even before Unity has seen them. Nothing is written into the project: the output goes
to a temporary folder. It needs the .csproj files (open the project in Unity once) and a .NET SDK (dotnet --list-sdks).
"""
import glob
import json
import os
import re
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPTS = os.path.join(ROOT, "Assets", "Scripts")
NOWARN = "0169,0649,0414,0618,0067,0219,0162,0168"


def csc():
    """The newest SDK's Roslyn compiler"""
    out = subprocess.run(["dotnet", "--list-sdks"], capture_output=True, text=True).stdout
    sdks = re.findall(r"^(\S+) \[(.+)\]$", out, re.M)
    for version, folder in sorted(sdks, key=lambda s: [int(x) if x.isdigit() else 0 for x in re.split(r"[.-]", s[0])], reverse=True):
        path = os.path.join(folder, version, "Roslyn", "bincore", "csc.dll")
        if os.path.exists(path):
            return path
    sys.exit("No .NET SDK with Roslyn found (dotnet --list-sdks)")


def is_editor(path):
    return os.sep + "Editor" + os.sep in path


def asmdefs():
    """The assembly definitions under Assets/Scripts: (name, folder, editor only, the names it references), each after
    the ones it references (the game's Heliopause.GeometryNodes after the package's GeometryNodes)"""
    found = {}
    for path in sorted(glob.glob(os.path.join(SCRIPTS, "**", "*.asmdef"), recursive=True)):
        data = json.load(open(path, encoding="utf-8-sig"))
        found[data["name"]] = (data["name"], os.path.dirname(path), "Editor" in data.get("includePlatforms", []), data.get("references", []))
    ordered = []

    def visit(name, seen=()):
        if name not in found or found[name] in ordered or name in seen:
            return
        for r in found[name][3]:
            visit(r, seen + (name,))
        ordered.append(found[name])

    for name in found:
        visit(name)
    return ordered


def owner(path, defs):
    """The assembly a source file belongs to: the deepest asmdef folder holding it, else Assembly-CSharp(-Editor)"""
    best = None
    for name, folder, _, _ in defs:
        if path.startswith(folder + os.sep) and (best is None or len(folder) > len(best[1])):
            best = (name, folder)
    if best:
        return best[0]
    return "Assembly-CSharp-Editor" if is_editor(path) else "Assembly-CSharp"


def build(name, project, sources, extra_refs, out_dll):
    """Compiles sources as name, with the engine references and defines of Unity's project (a .csproj)"""
    text = open(os.path.join(ROOT, project), encoding="utf-8-sig").read()
    refs = re.findall(r"<HintPath>([^<]+)</HintPath>", text)
    # Unity's builds of our own assemblies are stale: we build them here
    ours = {"Assembly-CSharp.dll", "Assembly-CSharp-Editor.dll"} | {d[0] + ".dll" for d in asmdefs()}
    refs = [r for r in refs if os.path.basename(r) not in ours]
    for dll in ["Assembly-CSharp-firstpass.dll", "Assembly-CSharp-Editor-firstpass.dll"]:
        path = os.path.join(ROOT, "Library", "ScriptAssemblies", dll)
        if os.path.exists(path):
            refs.append(path)
    # A package kept as sources (one referenced by path, like Ada3D's) is a project to Unity, not a dll: take Unity's
    # build of it, since nothing here compiles packages
    for other in re.findall(r'<ProjectReference Include="([^"]+)\.csproj"', text):
        path = os.path.join(ROOT, "Library", "ScriptAssemblies", other + ".dll")
        if other + ".dll" not in ours and os.path.exists(path):
            refs.append(path)
    refs += extra_refs
    defines = re.search(r"<DefineConstants>([^<]+)</DefineConstants>", text).group(1)
    if PLAYER:
        # As a build compiles it: nothing inside #if UNITY_EDITOR, so code that only the editor has shows as an error
        defines = ";".join(d for d in defines.split(";") if not d.startswith("UNITY_EDITOR"))
    rsp = out_dll.replace(".dll", ".rsp")
    with open(rsp, "w", encoding="utf-8") as f:
        f.write(f"-nologo -noconfig -nostdlib -target:library -langversion:9.0 -nowarn:{NOWARN}\n")
        f.write(f'"-out:{out_dll}"\n"-define:{defines}"\n')
        f.writelines(f'"-r:{r}"\n' for r in refs)
        f.writelines(f'"{s}"\n' for s in sources)
    res = subprocess.run(["dotnet", "exec", csc(), "@" + rsp], capture_output=True, text=True)
    errors = [l for l in (res.stdout + res.stderr).splitlines() if "error CS" in l]
    print(f"{name}: {len(sources)} sources, {len(errors)} errors")
    for line in errors[:40]:
        print("  " + line.replace(ROOT + os.sep, ""))
    return not errors


def build_all(temp, runtime_only=False, keep_going=False):
    """Builds the assemblies into temp, runtime asmdefs first (they can't see Assembly-CSharp), then Assembly-CSharp,
    editor asmdefs, then Assembly-CSharp-Editor, each against everything built before it. The built dlls, or None
    when one doesn't compile. With keep_going, a broken assembly is reported and the rest are still built (useful
    when another agent's files are mid-edit); the result is still None, so an && chain still stops."""
    defs = asmdefs()
    # Every source, by assembly (the .csproj's own list too, for anything outside Assets/Scripts)
    sources = {}
    listed = []
    for project in ["Assembly-CSharp.csproj", "Assembly-CSharp-Editor.csproj"]:
        text = open(os.path.join(ROOT, project), encoding="utf-8-sig").read()
        listed += [os.path.join(ROOT, s) for s in re.findall(r'<Compile Include="([^"]+)"', text)]
    seen = set()
    for s in listed + glob.glob(os.path.join(SCRIPTS, "**", "*.cs"), recursive=True):
        s = os.path.abspath(s)
        key = os.path.normcase(s)
        if key in seen or not os.path.exists(s):
            continue
        seen.add(key)
        sources.setdefault(owner(s, defs), []).append(s)

    order = [d for d in defs if not d[2]] + [("Assembly-CSharp", None, False, None)] + [d for d in defs if d[2]] + [("Assembly-CSharp-Editor", None, True, None)]
    built = {}
    broken = False
    for name, _, editor, references in order:
        if editor and runtime_only:
            break
        if not sources.get(name):
            continue
        out = os.path.join(temp, name + ".dll")
        project = "Assembly-CSharp-Editor.csproj" if editor else "Assembly-CSharp.csproj"
        # An asmdef sees only what it references (never Assembly-CSharp); Assembly-CSharp(-Editor) sees everything
        refs = list(built.values()) if references is None else [built[r] for r in references if r in built]
        if not build(name, project, sources[name], refs, out):
            if not keep_going:
                return None
            broken = True
            continue
        built[name] = out
    return None if broken else list(built.values())


PLAYER = False


def main():
    global PLAYER
    args = sys.argv[1:]
    # player: the runtime assemblies without the editor's defines, as a build has them (python tools/typecheck.py player)
    PLAYER = "player" in args
    built = build_all(tempfile.mkdtemp(prefix="typecheck-"), "runtime" in args or PLAYER, "keep-going" in args)
    sys.exit(0 if built is not None else 1)


if __name__ == "__main__":
    main()
