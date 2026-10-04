"""Writes the Geometry Nodes node references outside Unity: the package's nodes in docs/geometry-nodes/reference.md,
Heliopause's (Heliopause.GeometryNodes) in docs/geometry-nodes/reference-heliopause.md.

    python tools/geonodes-reference.py

It compiles the runtime assemblies (as tools/typecheck.py does), then runs the generator,
Assets/Scripts/GeometryNodes/Editor/NodeReference*.cs (the same code as the editor's
Tools > Geometry Nodes > Write Node Reference), against them, with the game's nodes registered as the editor does. Fine while someone plays: nothing in Assets changes.
It prints the node types that have no description yet (a /// comment above the class, or a line in
NodeReference.Descriptions.cs). The EditMode test NodeReferenceCoversEveryNodeType fails when the file is stale.
"""
import importlib.util
import os
import re
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import typecheck  # noqa: E402

ROOT = typecheck.ROOT
BUILD = os.path.join(ROOT, "Temp", "geonodes-reference")
GENERATOR = os.path.join(ROOT, "Assets", "Scripts", "GeometryNodes", "Editor")

PROGRAM = """using System;
using System.Linq;
using GeometryNodes.Editor;

public static class Program
{
	public static int Main(string[] args)
	{
		// The game's nodes, as its module registers them in the editor
		Heliopause.GeometryNodes.HeliopauseNodes.Register();
		var entries = NodeReference.Write(args[0]);
		foreach (var assembly in NodeReference.Assemblies(entries))
			Console.WriteLine($"wrote {NodeReference.OutputFor(assembly)}: {entries.Count(e => e.Assembly == assembly)} node types");
		var broken = entries.FindAll(e => e.Node == null);
		foreach (var e in broken) Console.WriteLine($"  ports unreadable: {e.Key} ({e.Error})");
		var missing = NodeReference.Undescribed(entries);
		Console.WriteLine(missing.Count == 0 ? "every node has a description" : "no description yet: " + string.Join(", ", missing));
		return 0;
	}
}
"""


def harness():
    """tools/geonodes-harness.py as a module (for its Unity and .NET lookups)"""
    spec = importlib.util.spec_from_file_location("geonodes_harness", os.path.join(ROOT, "tools", "geonodes-harness.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def engine_modules():
    """Every UnityEngine module Assembly-CSharp references: the registry loads every node type, and some mention
    physics or terrain types, so all must be found (none of their native code runs)"""
    text = open(os.path.join(ROOT, "Assembly-CSharp.csproj"), encoding="utf-8-sig").read()
    return [p for p in re.findall(r"<HintPath>([^<]+)</HintPath>", text) if os.path.basename(p).startswith("UnityEngine") and os.path.exists(p)]


def main():
    h = harness()
    lib = os.path.join(BUILD, "lib")
    os.makedirs(lib, exist_ok=True)
    built = typecheck.build_all(lib, runtime_only=True)
    if built is None:
        sys.exit("the runtime assemblies don't compile (see above)")
    nodes = [d for d in built if os.path.basename(d) in ("GeometryNodes.dll", "Heliopause.GeometryNodes.dll")]

    app = os.path.join(BUILD, "app")
    shutil.rmtree(app, ignore_errors=True)
    os.makedirs(app)
    for name in os.listdir(GENERATOR):
        if name.startswith("NodeReference") and name.endswith(".cs"):
            shutil.copy(os.path.join(GENERATOR, name), os.path.join(app, name))
    with open(os.path.join(app, "Program.cs"), "w", encoding="utf-8") as f:
        f.write(PROGRAM)
    refs = "".join(f'    <Reference Include="{os.path.splitext(os.path.basename(d))[0]}"><HintPath>{d}</HintPath></Reference>\n' for d in nodes + engine_modules())
    with open(os.path.join(app, "reference.csproj"), "w", encoding="utf-8") as f:
        f.write(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>{h.framework()}</TargetFramework><Nullable>disable</Nullable>
    <LangVersion>latest</LangVersion><ImplicitUsings>disable</ImplicitUsings><NoWarn>CS1701;CS1702;CS8981</NoWarn>
  </PropertyGroup>
  <ItemGroup>
{refs}  </ItemGroup>
</Project>
""")
    result = subprocess.run(["dotnet", "build", "-v", "q", "-nologo", "-clp:NoSummary"], cwd=app, capture_output=True, text=True)
    if result.returncode != 0:
        errors = list(dict.fromkeys(l.strip() for l in result.stdout.splitlines() if ": error " in l))
        print("\n".join(errors[:30]) or result.stdout[-3000:])
        sys.exit("the generator doesn't compile")
    sys.stdout.flush()
    sys.exit(subprocess.run(["dotnet", "run", "--no-build", "--", ROOT], cwd=app, text=True).returncode)


if __name__ == "__main__":
    main()
