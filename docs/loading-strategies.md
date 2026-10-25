# Loading strategies: what shipped games do, and what it means for Heliopause

Researched 2026-10-25 for Majeric's report: landscaping "loading in, disappearing and loading again", and a slow frame rate.
Our measured costs are in `docs/world-performance.md`. Plain version of the problem: we are CPU bound (draw calls, main-thread
streaming), our streamers each decide on their own radius, and nothing stands in for a thing before it is built.

**Source quality, honestly.** Most GDC Vault pages are members-only and several developer pages were unreachable, so the
claims below are tagged. **[doc]** = read in an official page. **[title]** = taken from a talk's published abstract or title only.
**[inferred]** = common practice or my reading, not a source I could read. Nothing here is a measurement of our game.

## What our code does today (read from `CountrysideStreamer.cs`)

- Countryside cells fill within 1,700 m and drop beyond 2,100 m (400 m of hysteresis), filled nearest first, 2.5 ms a frame.
- Above 3,200 m camera height the fill reach becomes 0, so crossing that height is an on/off switch for the whole layer.
- Filled by distance only: not by direction of travel or speed. At 150 m/s, 1,700 m is about 11 s of warning; a cell takes longer
  than that to build when the queue is long.
- A cell that is dropped has nothing standing in for it, and ground patches changing make cells refill (`Refilled`).
- The planet is already drawn in culled tiles with a coarse ring beyond 8 km (a good start, and the same idea as the techniques below).

Likely causes of "in, out, in again" (to be confirmed in a capture, not proven): the 3,200 m height gate; a cell dropping at 2,100 m
and refilling when the player turns round or a patch changes; the queue starving far cells at speed; settlements, rail and
patches each with their own radii so a place is half there.

## Techniques

### 1. Hysteresis: load near, unload far, with a gap
Load at radius A, unload only at radius B well beyond A, so a player on the edge does not thrash. Keep the gap larger than the
distance travelled during one build. Unreal's World Partition has separate load and HLOD ranges by cell [doc: [Epic, Streaming and HLODs](https://dev.epicgames.com/documentation/en-us/uefn/streaming-and-hlods-in-unreal-editor-for-fortnite);
the page does not discuss hysteresis itself, so that part is [inferred]].
*Heliopause:* we have 400 m. Make the gap speed-aware (drop distance = fill + speed x build time), and put one shared
policy under all streamers. Fixes: thrash, re-loading.

### 2. Predictive prefetch (velocity-based streaming source)
Treat the camera as a point moving forward: load a cone or ellipse ahead of it, not a circle. Unreal's player controller is the
default streaming source and extra sources can be added [doc: [Epic, World Partition](https://dev.epicgames.com/documentation/unreal-engine/world-partition-in-unreal-engine)].
Predicting from velocity is community advice for it, not documented behaviour [inferred]. Racing and flight sims stream along the road or track
because the path is known [inferred; I could not reach a Forza, Burnout or Gran Turismo talk on this].
*Heliopause:* add a second focus point `camera + velocity x 8 s` (clamped) that the queue also measures distance from; weight cells
inside the travel cone. Fixes: pop-in at speed, empty ground ahead of the ship. Cheap.

### 3. Priority queue by screen size, not distance
Build what will be big on screen first: (cell size / distance) x direction weighting, and cancel or reorder jobs the camera has
turned away from. [inferred; standard practice]
*Heliopause:* `_queue` is sorted by distance only. A hedge cell 300 m behind outranks a village 600 m ahead. Fixes: pop-in order, wasted builds.

### 4. Time-sliced builds with per-frame budgets, shared across streamers
Cap main-thread streaming work per frame (a few ms) and split a build into steps. Every shipped open world does this [inferred].
We already do per layer (countryside 2.5 ms, patches 2-7 ms steps, rail 3 ms) [measured, `world-performance.md`].
*Heliopause:* the budgets are per streamer, so together they can sum to 10 ms+. Add one frame budget that all streamers draw from,
with a rule that nothing runs when the last frame was already over 25 ms. Fixes: hitches, frame rate while moving.

### 5. HLOD: merge a far cluster into one cheap stand-in
Nearby actors are replaced by one simplified mesh beyond a range; without it, distant things simply vanish. Epic's own table:
streaming without HLODs has the lowest memory but "distant assets vanish" [doc: [Epic UEFN, Streaming and HLODs](https://dev.epicgames.com/documentation/en-us/uefn/streaming-and-hlods-in-unreal-editor-for-fortnite)].
HLODs are built from each asset's lowest LOD, so assets with no LODs make costly HLODs [doc, same page].
*Heliopause:* this is the direct fix for "disappearing". A countryside cell's far stand-in: one baked mesh per cell, or even simpler,
the cell's field colours painted into the planet tile's vertex colours and trees/walls dropped. Built once per cell from the plan (cheap, deterministic), kept resident for the whole planet (78 settlements, a few hundred cells: small). Settlements need the same: one merged mesh per settlement for beyond ~1.5 km, with the 200-400 renderers only near. Fixes: popping, disappearing, draw calls. Biggest single win.

### 6. Keep the far levels always resident
Coarse data is small, so never stream it out. Microsoft Flight Simulator's offline mode ships real-world roads, buildings and landclass
with the install, with finer detail streamed over it [doc: [FSElite overview](https://fselite.net/content/an-overview-of-the-technical-details-for-the-new-microsoft-flight-simulator/)].
X-Plane keeps a low-resolution whole-planet render under its detailed local tiles (3x2 one-degree tiles, optionally 4x3) [doc: [X-Plane developer blog](https://developer.x-plane.com/?p=4913)].
Kerbal Space Program's scaled-space planet is always rendered, with the detailed terrain fading in by altitude [community reports; no official page reached].
*Heliopause:* the planet tiles already do this. Extend it: the lowest level (stand-in from #5) never unloads. Fixes: nothing ever fully disappears.

### 7. Detail by altitude and speed, with a smooth ramp
Autogen distance in X-Plane is a setting that controls when autogen buildings disappear, with ground textures still underneath [doc: [X-Plane dev blog, rendering settings](https://developer.x-plane.com/2012/12/beta-9-and-how-the-rendering-settings-now-work/)].
Flight sims scale radius with height above ground [inferred].
*Heliopause:* replace the hard 3,200 m gate with a ramp: reach shrinks smoothly from 1,700 m at 500 m height to the stand-in only at 3,000 m, and
tiles you fade out are the finest-detail ones first (small props, then trees, then walls). At speed, shrink the *detail* band, not the
*existence* band. Fixes: on/off switch at altitude, frame rate from orbit (42 ms measured at 2.5 km).

### 8. Cross-fade or dither transitions
Unity's LODGroup can cross-fade two levels, but built-in has no blending shader: you supply it with `unity_LODFade` [doc: [Unity LODGroup](https://docs.unity3d.com/6000.0/Documentation/Manual/class-LODGroup.html)]. Screen-door dithered fades are the usual
cheap way [inferred].
*Heliopause:* our instanced countryside shader can clip by a per-cell fade value (hash dither) over about 0.5 s. Hides the pop of both stand-in swaps and
fill-in. Does not reduce cost. Small if the shaders are ours.

### 9. Deterministic regeneration, GPU placement
Guerrilla's Horizon Zero Dawn builds the dressing around the player on the GPU as they walk, from artist rules, "fully data driven, deterministic and locally stable"
[doc: [Guerrilla, GPU-Based Procedural Placement](https://www.guerrilla-games.com/read/gpu-based-procedural-placement-in-horizon-zero-dawn); the PDF was too large to read here]. No Man's Sky generates planets continuously in real time from a seed
[title: [GDC Vault, Continuous World Generation in No Man's Sky](https://www.gdcvault.com/play/1024265/Continuous-World-Generation-in-No)]. Far Cry 5 runs terrain LOD, culling and stitching in a GPU compute pipeline [title: [GDC Vault, Terrain Rendering in Far Cry 5](https://gdcvault.com/play/1025261/Terrain-Rendering-in-Far-Cry)]. Ghost of Tsushima describes millions of vegetation instances
handled by GPU-run placement rules, and grass blades generated on the GPU [title: [GDC Vault, Samurai Landscapes](https://gdcvault.com/play/1027352/Samurai-Landscapes-Building-and-Rendering), [Procedural Grass](https://gdcvault.com/play/1027214/Advanced-Graphics-Summit-Procedural-Grass)].
KSP2 builds planet mesh data in compute shaders and never reads it back to the CPU [community summary of the official dev diary; the page itself was gone].
Microsoft Flight Simulator places trees and buildings procedurally (about 1.5 trillion trees quoted pre-launch) and generates grass and ground detail on the local machine [doc: FSElite above].
*Heliopause:* our placement is deterministic from the plan already, which is why nothing needs storing. The GPU part is the large move:
today a graph builds each cell's instance arrays on the CPU. Moving placement into a compute shader plus indirect draw (`DrawMeshInstancedIndirect`) removes
the per-cell fill cost and the per-frame CPU cull. Fixes: the +8 ms a frame, fill hitches. Large, and risky in built-in pipeline; do #1-#5 first.

### 10. GPU instancing, indirect draw, per-tile cached visibility
Already used. The cost we measured is sorting and culling every cell per camera per frame (`world-performance.md`, item 4).
*Heliopause:* cache each cell's visibility result and recompute only when the camera has moved a few metres or turned; skip shadow cameras for
cells beyond the near shadow band. Fixes: frame rate. Small-medium.

### 11. Impostors / billboards for trees
Beyond a few hundred metres a tree is a textured quad (octahedral impostor: a set of pre-rendered views blended by view angle) [inferred; Unity's SpeedTree billboard LOD is documented
in the same LODGroup page above]. Our trees are heavy (Fruit Tree 160k triangles in one cell).
*Heliopause:* generate the impostor atlas once from our code-built trees. Fixes: triangles, draw time, and the far look of forests. Medium.

### 12. Memory pools, no garbage
Reuse instance arrays, lists and meshes instead of allocating per cell. Settlements already share arrays after the 300 ms GC fix (`world-performance.md`).
*Heliopause:* audit the countryside fill and patch builders for per-cell allocations; pool cell objects on drop and reuse on fill. Fixes: hitches. Small.

### 13. Racing games: streaming along the track
Racing games know the road ahead, so they load along it and keep a long thin strip. Burnout Paradise, Forza Horizon and The Crew have no
public talk I could find on this [inferred; searches returned no sources]. The principle carries over to flight sims and to us: we know the flight path
from the trajectory predictor and the railways are lines in the plan.
*Heliopause:* when the ship is under power or on a rail, feed the predictor's path points (the next 10-20 s) to the queue as extra focus points. Medium; free once #2 exists.

### 14. Multiplayer
Each client streams around its own camera. Stand-ins (#5) and a shared budget (#4) matter more here: the host should never build
for a remote player's view, only for its own.

## Ranked recommendation: the five changes that would most improve what Majeric saw

1. **Always-resident far stand-ins (HLOD) for countryside cells and settlements** (#5, #6). Removes the "disappearing" altogether; cuts draw calls and triangles at distance; also makes #7 safe. *Large.* Start with the countryside (colour into the planet tile, plus a low merged hedge/wall/tree mesh per cell), then settlements.
2. **One streaming policy for every streamer: speed-aware hysteresis, a velocity-ahead focus, and a screen-size priority queue** (#1, #2, #3, #13). Fixes thrash and the late fill at speed; one small class that the countryside, settlements, rail, sites and patches all ask. *Medium.*
3. **A shared per-frame streaming budget, with back-off when the frame is already slow** (#4, #12). Stops the layers summing to hitches and gives the frame rate room when you arrive somewhere. *Small.*
4. **Replace the 3,200 m on/off gate with a detail ramp by altitude and speed** (#7), plus a dither fade on fill and swap (#8). Fixes the altitude pop and the visible popping; helps the 42 ms orbit frames. *Small to medium.*
5. **Cheaper countryside every frame: cached per-cell visibility, no shadow cameras beyond the near band, and impostors for trees** (#10, #11). Attacks the steady +8 ms and the 15-30 ms while moving. *Medium.* (GPU placement and indirect draw, #9, comes after, *large*.)

Before any of it, take one profiler capture of the flight in which Majeric saw the popping, and log fill/drop events with the camera
height and speed: it settles whether the 3,200 m gate, the 2,100 m drop or the refills cause the "in, out, in" (my guess is the first two).

## Sources

- Epic: [World Partition](https://dev.epicgames.com/documentation/unreal-engine/world-partition-in-unreal-engine), [Streaming and HLODs](https://dev.epicgames.com/documentation/en-us/uefn/streaming-and-hlods-in-unreal-editor-for-fortnite)
- Unity: [LODGroup](https://docs.unity3d.com/6000.0/Documentation/Manual/class-LODGroup.html)
- Guerrilla Games: [GPU-Based Procedural Placement in Horizon Zero Dawn](https://www.guerrilla-games.com/read/gpu-based-procedural-placement-in-horizon-zero-dawn) (GDC 2017, [slides](https://www.guerrilla-games.com/media/News/Files/GDC2017_VanMuijden_GPUBasedProceduralPlacementInHorizonZeroDawn.pdf))
- X-Plane developer blog: [local scenery region](https://developer.x-plane.com/?p=4913), [rendering settings](https://developer.x-plane.com/2012/12/beta-9-and-how-the-rendering-settings-now-work/)
- Microsoft Flight Simulator pre-launch overview: [FSElite](https://fselite.net/content/an-overview-of-the-technical-details-for-the-new-microsoft-flight-simulator/)
- GDC Vault abstracts (members-only): [No Man's Sky](https://www.gdcvault.com/play/1024265/Continuous-World-Generation-in-No), [Far Cry 5 terrain](https://gdcvault.com/play/1025261/Terrain-Rendering-in-Far-Cry), [Samurai Landscapes](https://gdcvault.com/play/1027352/Samurai-Landscapes-Building-and-Rendering), [Procedural Grass](https://gdcvault.com/play/1027214/Advanced-Graphics-Summit-Procedural-Grass)
- Not found (no readable primary source): Forza Horizon, Burnout Paradise, Gran Turismo, The Crew, DCS, IL-2, Star Citizen, Elite Dangerous Odyssey, Outerra internals. Worth a later pass with GDC Vault access.
