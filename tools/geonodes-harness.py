"""Runs Geometry Nodes code outside Unity, for quick numbers while the editor is busy or someone is playing.

    python tools/geonodes-harness.py tools/geonodes-harness/example.cs
    python tools/geonodes-harness.py my-check.cs          # any C# file with a static Main (or top-level statements)

It compiles the game's runtime assemblies (the same way tools/typecheck.py does), then builds and runs your C# file
against it with the helpers in tools/geonodes-harness/Harness.cs (run a node by its menu path, mesh volume, area,
closed-mesh check, a box). Output is printed; nothing is written into the project except the Temp/geonodes-harness
build folder.

What works: plain maths - meshes, curves, points, fields, regions, Boolean, bevel, sampling. What doesn't: anything
that calls into Unity's native engine (Quaternion maths, Mesh, GameObject, ScriptableObject, Physics, Light), so no
graphs (GeometryGraph is a ScriptableObject): run nodes directly with Harness.Run. The EditMode tests
(tools/geonodes-tests.sh) stay the real check; this is for iterating between them.
"""
import os
import re
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import typecheck  # noqa: E402

ROOT = typecheck.ROOT
HERE = os.path.join(ROOT, "tools", "geonodes-harness")
BUILD = os.path.join(ROOT, "Temp", "geonodes-harness")


def unity_modules():
    """The engine's module assemblies (CoreModule, PhysicsModule...): referenced so every node type loads, though
    their native calls still fail outside Unity"""
    text = open(os.path.join(ROOT, "Assembly-CSharp.csproj"), encoding="utf-8-sig").read()
    paths = [p for p in re.findall(r"<HintPath>([^<]+)</HintPath>", text)
             if re.search(r"[\\/]UnityEngine[\\/]UnityEngine\.\w+Module\.dll$", p)]
    if not any(p.endswith("UnityEngine.CoreModule.dll") for p in paths):
        sys.exit("UnityEngine.CoreModule.dll isn't referenced by Assembly-CSharp.csproj (open the project in Unity once)")
    return paths


def framework():
    version = subprocess.run(["dotnet", "--version"], capture_output=True, text=True).stdout.strip()
    return "net" + ".".join(version.split(".")[:2])


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    script = os.path.abspath(sys.argv[1])
    if not os.path.exists(script):
        sys.exit(f"no such file: {script}")

    lib = os.path.join(BUILD, "lib")
    os.makedirs(lib, exist_ok=True)
    # The runtime assemblies (GeometryNodes, then the game's), as typecheck.py builds them
    built = typecheck.build_all(lib, runtime_only=True)
    if built is None:
        sys.exit("the runtime assemblies don't compile (see above)")

    app = os.path.join(BUILD, "app")
    shutil.rmtree(app, ignore_errors=True)
    os.makedirs(app)
    shutil.copy(os.path.join(HERE, "Harness.cs"), os.path.join(app, "Harness.cs"))
    shutil.copy(script, os.path.join(app, "Program.cs"))
    with open(os.path.join(app, "harness.csproj"), "w", encoding="utf-8") as f:
        f.write(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>{framework()}</TargetFramework><Nullable>disable</Nullable>
    <LangVersion>latest</LangVersion><ImplicitUsings>disable</ImplicitUsings><NoWarn>CS1701;CS1702;CS8981</NoWarn>
  </PropertyGroup>
  <ItemGroup>
{"".join(f'    <Reference Include="{os.path.splitext(os.path.basename(d))[0]}"><HintPath>{d}</HintPath></Reference>{chr(10)}' for d in built + unity_modules())}  </ItemGroup>
</Project>
""")
    built = subprocess.run(["dotnet", "build", "-v", "q", "-nologo", "-clp:NoSummary"], cwd=app, capture_output=True, text=True)
    errors = list(dict.fromkeys(l.strip() for l in built.stdout.splitlines() if ": error " in l))
    if built.returncode != 0:
        print("\n".join(errors[:30]) or built.stdout[-3000:])
        sys.exit("the harness script doesn't compile")
    sys.stdout.flush()
    run = subprocess.run(["dotnet", "run", "--no-build"], cwd=app, text=True)
    sys.exit(run.returncode)


if __name__ == "__main__":
    main()
