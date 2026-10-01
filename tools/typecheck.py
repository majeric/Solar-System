"""Type-checks the game's C# outside Unity, so code can be checked while the editor is busy or someone is playing.

    python tools/typecheck.py            # the runtime assembly, then the editor assembly against it
    python tools/typecheck.py runtime    # just the runtime assembly

It compiles Assembly-CSharp (every .cs under Assets/Scripts outside an Editor folder, plus anything the .csproj
lists) and then Assembly-CSharp-Editor (every .cs in an Editor folder) with the .NET SDK's Roslyn compiler, against
the references in Unity's generated .csproj files. New files are picked up even before Unity has seen them. Nothing
is written into the project: the output goes to a temporary folder. It needs the .csproj files (open the project in
Unity once) and a .NET SDK (dotnet --list-sdks).
"""
import glob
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


def build(project, want_editor, extra_refs, out_dll):
    text = open(os.path.join(ROOT, project), encoding="utf-8-sig").read()
    refs = re.findall(r"<HintPath>([^<]+)</HintPath>", text)
    refs = [r for r in refs if not r.endswith(("Assembly-CSharp.dll", "Assembly-CSharp-Editor.dll"))]
    for dll in ["Assembly-CSharp-firstpass.dll", "Assembly-CSharp-Editor-firstpass.dll"]:
        path = os.path.join(ROOT, "Library", "ScriptAssemblies", dll)
        if os.path.exists(path):
            refs.append(path)
    refs += extra_refs
    defines = re.search(r"<DefineConstants>([^<]+)</DefineConstants>", text).group(1)
    listed = [os.path.join(ROOT, s) for s in re.findall(r'<Compile Include="([^"]+)"', text)]
    found = [f for f in glob.glob(os.path.join(SCRIPTS, "**", "*.cs"), recursive=True) if is_editor(f) == want_editor]
    seen, sources = set(), []
    for s in listed + found:
        key = os.path.normcase(os.path.abspath(s))
        if key not in seen and os.path.exists(s):
            seen.add(key)
            sources.append(s)

    rsp = out_dll.replace(".dll", ".rsp")
    with open(rsp, "w", encoding="utf-8") as f:
        f.write(f"-nologo -noconfig -nostdlib -target:library -langversion:9.0 -nowarn:{NOWARN}\n")
        f.write(f'"-out:{out_dll}"\n"-define:{defines}"\n')
        f.writelines(f'"-r:{r}"\n' for r in refs)
        f.writelines(f'"{s}"\n' for s in sources)
    res = subprocess.run(["dotnet", "exec", csc(), "@" + rsp], capture_output=True, text=True)
    errors = [l for l in (res.stdout + res.stderr).splitlines() if "error CS" in l]
    print(f"{project}: {len(sources)} sources, {len(errors)} errors")
    for line in errors[:40]:
        print("  " + line.replace(ROOT + os.sep, ""))
    return not errors


def main():
    temp = tempfile.mkdtemp(prefix="typecheck-")
    runtime = os.path.join(temp, "Assembly-CSharp.dll")
    ok = build("Assembly-CSharp.csproj", False, [], runtime)
    if ok and (len(sys.argv) < 2 or sys.argv[1] != "runtime"):
        ok = build("Assembly-CSharp-Editor.csproj", True, [runtime], os.path.join(temp, "Assembly-CSharp-Editor.dll"))
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
