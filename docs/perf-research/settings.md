# Heliopause: frame-cost settings audit (read-only, 2026-10-28)

Target: CPU-bound 60 fps (16.7 ms), 2 km detailed world. Nothing was changed or run; values are read from files.

## 1. QualitySettings.asset

Active level: Standalone default is level 5, "Ultra" (m_CurrentQuality 5). Android and iPhone 2, WebGL 3. The front-end dropdown (GameSettings.Quality, stored in PlayerPrefs) can change it; no code forces a level. Only CameraSplit touches QualitySettings at runtime (sets shadowDistance to 0 around the far camera).

| Setting | Now (Ultra) | Recommended | Expected gain | Visual cost |
|---|---|---|---|---|
| Shadow cascades | 4 (splits 6.7/20/46.7%) | 2 | Biggest shadow CPU win: each cascade re-culls and re-draws every caster, so roughly half the shadow-pass draws | Slightly coarser mid-range shadows |
| Shadow distance | 150 m | 80-100 m | Fewer casters per cascade | Far shadows fade sooner; the far camera has no shadows anyway |
| Shadow type / res | Soft, resolution Very High | Soft, High (or Hard) | Mostly GPU | Slightly harder edges |
| Shadow projection | Stable fit | keep | none | Avoids shimmer |
| Pixel light count | 4 | 2 | Each extra pixel light re-draws every lit object in forward; town lamps (section 4) make this the second big CPU cost | Lamps beyond the two brightest per object fall to per-vertex; still real lights, not fills |
| MSAA | 2x (antiAliasing 2) | 0 and rely on the FXAA effect already in the chain, or keep 2x | GPU and bandwidth, small CPU | FXAA is softer |
| Anisotropic | Force enabled (2) | Per texture (1) | GPU only | negligible |
| LOD bias | 2 | 1.25 | Fewer high LODs drawn; GeometryGraphRenderer's own LOD sort reads lodBias too | Detail pops in closer; Majeric to judge by eye |
| Max LOD level | 0 | 0 | | |
| Soft particles | On | Off | GPU, forces depth use | Hard particle edges at geometry |
| Realtime reflection probes | On | Off | none unless probes exist (none found in LargeSolarSystem.unity) | none |
| vSync | 1 | keep 1 for play, 0 only while profiling | vSync hides headroom in a profile | |
| Async upload | 2 ms slice, 16 MB buffer, persistent | slice 2, buffer 32 MB if cell builds hitch on mesh upload | Keeps uploads off the frame | |
| Streaming mipmaps | Off | leave off unless texture memory is tight | none for CPU | |
| Skin weights | 4 | 2 | small, astronaut and crew only | none visible |

The lower levels are poor presets (Medium has one cascade at 20 m). Better to make a single tuned level ("Heliopause": 2 cascades, 90 m, 2 pixel lights, lodBias 1.25, soft particles off) than to edit Ultra.

## 2. Graphics settings and cameras

- GraphicsSettings: built-in pipeline (no SRP asset), default rendering path Forward.
- The camera is in Assets/Prefabs/Player.prefab (nothing sets Camera.main in the scene itself): rendering path Forward (1), HDR on, MSAA allowed, occlusion culling off, near 0.1, far 150000, no dynamic resolution. No layerCullDistances anywhere in Assets/Scripts.
- CameraSplit adds a second "Far Camera" at runtime (near ~90 km, far 4e7 m, shadows off) and cuts the near camera to 100 km. Cost: a second cull and render every frame, plus two blits in its OnRenderImage (depth into an RFloat target, then a copy).
- Depth textures: both cameras request DepthTextureMode.Depth (CameraSplit lines 49, 55, 91; CabinFlood line 43). In forward that is a separate depth-only draw of everything visible per camera, on top of the shadow pass. It exists for the planet effects (atmosphere, ocean) so it cannot just be removed. Option: request it only while a planet effect is active (atmosphere in view), or cull the near depth pass down to opaque ground and structures. Expected gain: up to one scene draw's worth of draw calls; needs a look before changing.
- Far camera idle case: when nothing beyond 90 km draws except stars, the second camera could be skipped (walking on the surface). Gain: one camera setup, cull and two blits.
- OnRenderImage users: CustomPostProcessing (the player camera, [ImageEffectOpaque], chain of 3 effects: Planet Effects, then two more assets, Bloom and FXAA exist in Assets/Scripts/Post Processing), CameraSplit.FarPass, SunInterior, CabinFlood, DebugLineDrawer, FXAATest (test only). Each enabled one forces an intermediate render target and a full-screen blit. Recommended: make sure SunInterior, CabinFlood and DebugLineDrawer are disabled when idle; run Bloom only when a bright source is in view; with FXAA in the chain, drop MSAA.
- HDR on is needed for bloom and the sun; it costs bandwidth, not CPU. Occlusion culling off is right for open terrain with no baked data.

## 3. ProjectSettings.asset

| Setting | Now | Recommended |
|---|---|---|
| Color space | Gamma (m_ActiveColorSpace 0) | keep; SkyLight and the real-lighting rules depend on it |
| gcIncremental | 0 (off) | 1 (on): spreads collection over frames, cheap hitch fix while cells build |
| Scripting backend | Mono (only an Android key is set) | IL2CPP for Windows builds: typically faster on math-heavy managed code (layout, seeding, graph evaluation). No effect in the editor |
| Multithreaded rendering | on | keep |
| Graphics jobs | per-platform list empty (off for Standalone) | on for Windows: moves command-buffer writing to workers; a real win when draw calls are the CPU cost. Test for glitches |
| GPU skinning | 0 | 1 (minor: astronaut and crew only) |
| Burst / Jobs | no burst or collections entry in Packages/manifest.json (not checked transitively) | Adding them is a bigger task for the to-do list, not a setting |
| enableFrameTimingStats | 0 | on while profiling |

## 4. Lights

- LargeSolarSystem.unity holds 2 directional lights: one Soft shadows (the sun), one with no shadows. Ask Majeric before touching the second; it may be the companion star.
- Code-made lights, all with LightShadows.None: AirlockPort, StreetLamps (a point light per lamp), PilotTown, LandmarkBuilder, Settlement, SpaceElevator (2), SettlementBuild3D, RailNetwork lamps, BinaryStar. CrewSync's head lamp copies the owner's shadow mode. GeometryOutput builds lights from graph output with `Soft` shadows if a graph asks (check no world graph does). Editor-only tools add Soft sun lights; not relevant at runtime.
- So the realtime shadow casters are only the sun. The cost is the number of point lights in range: in forward each is assigned per object on the CPU, linear in lights times renderers.
- Recommended: pixel light count 2; create lamp lights only within about 60-100 m of the camera (pool them), and beyond that leave the emissive lamp mesh only. That keeps to "only real lights": the fitting is real, distant ones just have no light cast.

## 5. Could a standalone build run the world?

No, not as it stands. Frontend and LargeSolarSystem would load, but Humble Abode's layout would be absent and graphs null.

| What breaks | Where | Smallest fix |
|---|---|---|
| Layout files read with System.IO.File from relative path `Assets/Generated/Layout` (gitignored, never copied into a build) | LayoutGround.cs:16, LayoutEdges.cs:48, LayoutRivers.cs:50, LayoutCellGround.cs:59 (TestSites.cs:422 is debug) | Copy the folder to `Assets/StreamingAssets/Layout` in a pre-build step (or a junction), and make the four `Folder` constants one `LayoutFiles.Folder` using `Application.streamingAssetsPath`. Plain File reads work on Windows, no web request needed |
| Geometry Nodes graphs loaded via AssetDatabase, `#else return null` | LayoutEdges.cs:173-186, LayoutRivers.cs:1363, RailTrain.cs:120, CountrysideLibrary.cs:492, WorldGraphs.cs:32 | A catalogue ScriptableObject in Resources holding the graphs by name (filled by an editor menu); the `#else` branches look up by name. The code comments already say a build "will want them in Resources" |
| Rail kit materials via AssetDatabase fall back to the generic material | RailNetwork.cs:136 | Same catalogue |
| Site pad compute shader found by AssetDatabase in Reset() | PlanetSites.cs:139 | Editor-only, saved into the serialized field; fine if the scene value is set |
| Fair Weather InstanceData and RingGrid read byte files by path | FairWeather/InstanceData.cs:104, RingGrid.cs:81 | Same StreamingAssets move for `Assets/Generated/FairWeather` |
| Shader.Find users (Hidden/FarEyeDepth, Unlit/Texture) are stripped if unreferenced | CameraSplit.cs:57,77, CustomPostProcessing | Add to Always Included Shaders (the list has 6 project entries; confirm Hidden/FarEyeDepth is one) |
| GroupResultCache reads and writes .bin files in a folder | GroupResultCache.cs:99-227 | Point at Application.persistentDataPath or disable in builds |
| Debug tools write beside the exe | FeedbackSnapshot, PerfCapture | Harmless |

After the StreamingAssets copy and the graph catalogue, a Development Build with the Profiler attached removes the editor's own cost (editor loop, inspector and scene repaint), which is often several ms a frame.

## Ranked quick wins

1. Development Build and profile (needs the two build fixes).
2. Cascades 4 to 2, shadow distance 150 to about 90 m.
3. Pixel lights 4 to 2; pool lamp lights by distance.
4. Graphics Jobs on, incremental GC on.
5. Audit OnRenderImage users; FXAA instead of MSAA.
6. Look at the near depth pass and the idle far camera.
7. LOD bias 2 to about 1.25, judged by Majeric.

Not verified: reflection probes in the scene (none found), Burst presence, the exact three post effects, and whether the second directional light is the companion star.
