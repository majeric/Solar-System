# Handoff: Ada3D's engine, for Heliopause

> A copy, made 2026-11-10. The original is `D:\Development\AdaSuite\Ada3D\Unity\HELIOPAUSE_HANDOFF.md`, beside the package it
> describes; if the two differ, the original is the current one. Nothing here has been entered in
> `docs/ARCHITECTURE_INDEX.md`: that is for a Heliopause session to do, under Heliopause's rules.

Written 2026-11-10 from the Ada3D side, for whoever brings this into Heliopause (`D:\Github\Majeric-Solar-System`).
It is the state of things on that date. Heliopause's own rules (`CLAUDE.md`, `docs/ARCHITECTURE_INDEX.md`) govern
any work done there; this document only says what exists, what is proved, and what is undecided.

**Nothing in Heliopause has been changed.** Its package list has no Ada3D entry, and no file in that repository was
written by this work.

## What this is, in one paragraph

Heliopause's node system was ported to Ada3D, and Ada3D's became the definitive one. The goal Majeric set is one
engine, not two kept compatible: Ada3D is the model builder, and the same graph runs in Unity on Ada3D's own engine,
with the graph's input values changed at runtime. As of today that engine runs in the Unity Editor and builds the same
mesh as Ada3D, bit for bit. It has run only in a small proof project, never in Heliopause.

## What exists

| What | Where |
| --- | --- |
| The Unity package | `D:\Development\AdaSuite\Ada3D\Unity\com.ada3d.graph` |
| The component | `D:\Development\AdaSuite\Ada3D\Unity\com.ada3d.graph\Runtime\Ada3DGraph.cs`, under Add Component > Ada3D > Ada3D Graph |
| Its Inspector | `D:\Development\AdaSuite\Ada3D\Unity\com.ada3d.graph\Editor\Ada3DGraphEditor.cs` |
| The importer for `.ada3dgraph` | `D:\Development\AdaSuite\Ada3D\Unity\com.ada3d.graph\Editor\Ada3DGraphImporter.cs` |
| The script that builds the engine into the package | `D:\Development\AdaSuite\Ada3D\Unity\Build-Package.ps1` |
| The proof project | `D:\Development\AdaSuite\Ada3D\Unity\Proof` |
| How it works and why it is exact | `D:\Development\AdaSuite\Ada3D\Unity\README.md` |

The package's `Plugins` folder is empty in git. `Build-Package.ps1` fills it with nine assemblies: Ada3D's geometry
core and engine, Rodinia (the graph library), System.Text.Json and System.Collections.Immutable with their three
dependencies. **Run that script before opening any project that references the package**, and again whenever the
engine changes in Ada3D.

## What is proved, and what is not

Proved, by a headless run in Unity 6000.3.27f2 (the proof project, Editor, Mono):

- All 21 shipped example graphs load and build.
- 30 meshes, 9 of them with an input changed from Unity, are identical to Ada3D's in every number.
- System.Text.Json and System.Collections.Immutable load on Unity's Mono as they are.

Not proved:

- **Anything in Heliopause.** Not the package resolving there, not a build, not a frame drawn.
- **A built player**, IL2CPP or Mono. Only the Editor has run it. IL2CPP strips what is found by reflection;
  `D:\Development\AdaSuite\Ada3D\Unity\com.ada3d.graph\Runtime\link.xml` is written for that and has never been used. The exact match is
  measured in the Editor only.
- **By hand.** Nobody has opened a scene and dragged an input. The proof's demo scene
  (`Unity/Proof/Assets/Demo/Ada3D Demo.unity`) was built and saved by the headless run.
- **How the materials look.** Colours are copied as numbers; nobody has compared them by eye.
- **Other platforms.** Everything was measured on one Windows machine.

## What was checked about Heliopause (read only, 2026-11-10)

- **Unity version:** 6000.3.27f2, the same as the proof project.
- **API level:** .NET Standard 2.1, which is what the engine's assemblies are built for.
- **Scripting backend:** not set for standalone, so Unity's default, Mono: the backend the proof ran on.
- **Render pipeline:** URP 17.3. The component asks the pipeline for its default shader, so materials come out as
  URP Lit. The proof project uses the built-in pipeline, so **URP is untested**.
- **Colour space:** Gamma. The proof project's is whatever Unity gave a new project; not compared.
- **Assembly clashes:** none found. Heliopause has no System.Text.Json or System.Collections.Immutable of its own.
  Burst carries copies of three of the same assemblies in a hidden `.Runtime` folder, which Unity does not load as
  plugins. If Unity reports a duplicate assembly after the package is added, look there first.
- **Names:** Heliopause's own nodes are in the namespace `GeometryNodes` (assembly `GeometryNodes`); the engine's are
  under `Ada3D.` and `Rodinia`. They do not collide. A file that imports both `GeometryNodes` and
  `Ada3D.Features.GeometryNodes` will find some type names in both: import one and alias the other.
- **The working tree** was on `larger-solar-system` with 92 uncommitted changes. This work would add one line to
  `Packages/manifest.json` and one model file.

## Bringing it in

1. In Ada3D: `pwsh D:\Development\AdaSuite\Ada3D\Unity\Build-Package.ps1`. It ends by listing the nine assemblies it
   copied.
2. In Heliopause's `Packages/manifest.json`, add to `dependencies`:
   `"com.ada3d.graph": "file:D:/Development/AdaSuite/Ada3D/Unity/com.ada3d.graph"`.
   If the Editor has the project open it will resolve the package and recompile at once.
3. In Ada3D, select an object and choose **Object > Export Graph for Unity…**. Put the `.ada3dgraph` file anywhere
   under Heliopause's `Assets`.
4. Add an **Ada3D Graph** component to a GameObject and give it the file. A MeshFilter and MeshRenderer are added
   with it. The mesh appears in the Editor without entering Play mode.
5. Code in an assembly definition (Heliopause's `GeometryNodes.asmdef`, for one) must add `Ada3D.Graph` to its
   references before it can name the component. Code with no assembly definition sees it already.

## Using it

- **Inputs** are whatever the graph's author put on its Group Input in Ada3D (right-click a node's value, Expose as
  Input). They are listed in the Inspector, with a slider where the author gave a range, and a Reset beside any that
  was changed here.
- **From script** (`using Ada3D.UnityHost;`): `Set(name, value)` takes a float, int, bool, `Vector3`, `Color` or
  string and returns false, with `Problem` saying why, when the graph refuses it. `ResetInput(name)` gives an input
  back to the graph's own value. `Inputs` lists them with types and ranges. `Rebuild()` builds now; otherwise the
  mesh is built on the next `Update` after a change. `Problem` and `Messages` hold what the graph reported.
- **Frame:** the mesh arrives in Unity's frame. A `Vector3` input is in Unity's numbers too: a point or a direction
  is turned as the mesh is, a size is not.
- **Materials:** one submesh for each material slot, and a material for each made from the exported colour, metallic
  and roughness. Untick "Assign Materials" to keep the renderer's own.
- **The mesh is not saved with the scene.** It is built when the component is enabled.

## Limits to know before relying on it

- **Every change builds the whole graph again, on the main thread.** A vase is instant. The Cherry Blossom example
  takes about 6 seconds in Unity and would hold the frame that long. Ada3D's incremental build is not used here yet,
  and nothing runs in the background.
- **Only an object whose modifier stack is its one graph exports.** Others are refused with the reason. The
  document's scene graph does not export.
- **What the graph read in Ada3D is baked in.** An Edit Mesh node's mesh, and another object read by Object Info or
  Boolean, are saved into the file. The game cannot swap in a different mesh at runtime.
- **Textures are not carried.**
- **A re-exported file does not refresh a component** until Rebuild is pressed on it, or the scene reloads.
- **No colliders, no LODs, no instancing to the GPU:** the component makes one mesh. Heliopause's
  `GeometryGraphRenderer`, `InstancedCopies` and its colliders have no counterpart here yet.

## How it relates to Heliopause's own nodes

- Heliopause's 171 node kinds (`Assets/Scripts/GeometryNodes`) are untouched and keep working. The two systems can
  sit side by side: they share no code and no type names in the same namespace.
- Heliopause registers its nodes explicitly, with no reflection, so a build strips none of them. Ada3D's engine finds
  its node kinds by reflection, which is why the package carries a `link.xml` and why a built player is the first
  thing to test.
- A graph does not move between them by itself. Ada3D's **Export Unity XML (Old Format)…** still writes a graph in
  Heliopause's old format for the kinds both have; it is kept working and is not being extended.
- Ada3D's noise and random numbers were copied from Heliopause's `Noise.cs` number for number, so a ported graph
  gives the same pattern.
- **Retiring Heliopause's nodes, or moving them onto this engine, has not been started and is not decided in any
  detail.** `docs/geometry-nodes/porting.md` and the architecture index are Heliopause's authorities on its own
  system; this handoff changes neither.

## Decisions waiting on Majeric

1. **Reference the package by path, or copy it into Heliopause?** By path (step 2 above) keeps one source and ties
   the project to this machine's folder layout. A copy under Heliopause's `Packages` is self-contained and must be
   refreshed by hand, with the nine assemblies committed there. The Ada3D side would reference by path while the
   engine is still changing.
2. **Which model goes first.** One real Heliopause model, exported from Ada3D, is the first true test.
3. **Whether a build must be exact, or only the Editor.** That decides how soon a player build is tested.
4. **What happens to the existing 171 nodes**, and to the content already built on them.
5. **Whether rebuilding on the main thread is acceptable** for what Heliopause would use this for. If inputs change
   during play on anything heavy, the incremental build comes first.

## If something goes wrong

- **The component says the file could not be read:** it names the reason. A file from a newer Ada3D than the
  package's engine says so; run `Build-Package.ps1` again.
- **Unity reports compile errors in the package:** the `Plugins` folder is empty or stale. Run `Build-Package.ps1`.
- **A mesh differs from Ada3D's:** run the proof (`D:\Development\AdaSuite\Ada3D\Unity\README.md`, "Running the proof"). It compares every shipped
  example and names the first that differs. It is the only check that runs on Unity's runtime; Ada3D's own `verify`
  does not.
- **Changing the engine** happens in Ada3D, under Ada3D's rules (`D:\Development\AdaSuite\Ada3D\CLAUDE.md`), not by
  editing the package's assemblies. The package's own scripts are plain C# 9 compiled by Unity.
