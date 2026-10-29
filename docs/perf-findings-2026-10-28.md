# Frame-rate findings, 2026-10-28

Source: `Temp/perf-capture/`, six play sessions of 2026-10-27 (383 dips, all in the Unity editor). Target 60 fps (16.7 ms).
Majeric's captures; analysis by script (read-only).

The captures hold only dips (under 45 fps for 0.5 s, or a frame over 50 ms), at most one every 3 s. Good frames are not
sampled, so every number below describes frames that were already bad. "Floor" means the lightest dips.

## Sessions

The reach of each session is not recorded; it is read from the "round: N fine wanted" lines.

| Session | Fine cells wanted | Dips (less startup) | Note |
|---|---|---|---|
| 23:07, 23:12, 23:28, 23:35 | 9-12 (about 250 m) | 116 (101) | four short flights |
| 23:40 | 558 from the first round | 88 (84) | all 558 built before the first swap (51 s to 105 s) |
| 23:52 | 12, growing 12 a round (3 s) to about 600 | 179 (175) | Batch = 12 cells per round, so the area fills at 4 cells/s |

The first dip of each session (2.3-2.6 s, 229 MB allocated in one frame) is start-up, and is left out.
Different routes were flown, so comparisons below are indicative, not controlled.

## 1. Steady cost when nothing is being built

The lightest dips (under 1,500 draw calls, scripts under 5.5 ms):

| | 250 m | 2000 m |
|---|---|---|
| CPU main / render thread / GPU (ms) | 19.5 / 2.4 / 9.6 | 19.2 / 1.9 / 11.6 |
| PlayerLoop (ms) | 16.6 | 17.6 |
| of which Camera.Render / BehaviourUpdate / Physics | 5.6 / 2.5 / 1.0 | 4.8 / 3.8 / 1.0 |
| not in any listed marker | about 5.4 | about 6-7 |
| Draw calls / SetPass / triangles | 790 / 460 / 4.2M | 530 / 290 / 3.2M |
| Shadow casters | about 140 | about 100 |

- The quiet floor did not change with reach: about 19 ms CPU main, 45-50 fps in the editor. The 5-7 ms "not in any listed marker"
  is mostly the editor (the skill puts it at 8-10 ms); it cannot be split further from these files.
- GPU at the floor is 10-12 ms with only 350-800 draw calls, so a fixed GPU cost (4 shadow cascades, 2x MSAA, two depth passes) sits under everything.
- Reach changes the busy frames, not the floor. Windows with builds in them: BehaviourUpdate 1.8 ms with no builds in
  the 3 s window, 2.6 ms with 1-15 builds, 5.7-6.2 ms with 16-40. At 2000 m nearly every window had 16 or more builds
  (105 of 107 checked), so the builder tax (+3-4 ms a frame) is constant while the area fills.
- Average allocation a frame: 0.57 MB at 250 m, 1.9 MB at 2000 m (about 26 and 85 MB/s at 45 fps). Quiet windows: 0.08 MB.

## 2. What causes the dips

Each dip counted once, in this order (start-up dips removed):

| Cause | 250 m (101) | 2000 m (259) | Typical frame |
|---|---|---|---|
| One-off hitch, GC.Collect in the worst frame | 8 | 11 | worst frame 60-230 ms, 50-120 ms of it GC |
| One-off hitch, builder step, no GC | 1 | 6 | fine cell on the main thread 118-259 ms, or first swap 68-157 ms |
| One-off hitch, other | 9 | 3 | 52-125 ms, nothing logged |
| Heavy view, 4,000+ draw calls | 10 (1 red) | 96 (35 red) | CPU 27.5, GPU 16.5, Camera.Render 25.5, about 9,300 draws |
| Busy view, 1,500-4,000 draws | 7 | 46 | CPU 23, Camera.Render 10.6 |
| Builders and scripts (BehaviourUpdate 5.5 ms or more) | 9 | 48 | CPU 23, 7 ms scripts, about 2 MB/frame allocated |
| Floor | 57 | 49 | CPU 19.2, 45 fps |

- **Reach is the big change.** Heavy views went from 10% of dips to 37%, median draws from 4,170 to 9,282, and reds from 5 to 31 of 259.
- **Draw calls jump past about 250 fine cells** (Humble Abode, altitude under 1 km): up to 100 cells, about 950 draws and Camera.Render 6.4 ms; 101-250 cells, 2,370 and 9.1 ms;
  251-450 cells, 9,373 and 26 ms. In heavy 2000 m views the drawn renderers are about 170 ground tiles (1.7M triangles) and about 146
  "Layout Rivers" (1.0M triangles), 1,990 renderers in all, giving 4.5 draws per renderer.
  The 250 m heavy views are different: 55 coarse tiles but 4,170 draws, so that load is something the hierarchy list does not
  show (probably the instanced wild and trees).
- Heavy views also occur from orbit: at 10.5 km, 815 coarse tiles (6.0M triangles) and 447 river renderers (2.5M) were drawn at 16,460 draws and 38 ms.
  Rivers are still drawn 10 km up; the nearest-first building stops above 1,500 m but nothing hides them.
- The photos of two heavy dips (night, 390 s, and inside the shuttle cabin, 493 s) are black or show the cabin only: 10-13k draws for
  nothing the player can see.
- **GC is the hitch cause.** Of 38 frames at 60 ms or worse, 19 had a GC.Collect of 30-120 ms (8 of 18 at 250 m, 11 of 20 at 2000 m).
  `ProjectSettings` has `gcIncremental: 0`, so each collection stops the game. Five single fine-cell builds took 118-259 ms of main thread with 83-175 MB
  allocated in that one frame. The first swap of a session takes 68-157 ms, and two more were seen at 114-116 ms.
- Builders in the quiet case are small per step: a fine cell is 0.5 ms (p90 0.7); an edges cell is median 0.3 ms, p90 21 ms, max 172 ms over frames; a rivers cell is
  p90 6-7 ms, max 56 ms. The cost is the number of cells, and the GC they feed, not any one step.

## 3. CPU or GPU

CPU-bound. CPU main exceeded GPU in 213 of 217 dips at 2000 m (98%) and exceeded 16.7 ms in 98%. GPU passed 16.7 ms in 57 of 217 (26%),
only in heavy views (median GPU 16.5, up to 22 with all 558 cells built). At 250 m, CPU was over budget in 68 of 83 and GPU in 5.
In heavy views the main thread is draw submission (Camera.Render 25-32 ms of a 27-35 ms PlayerLoop, 5-6k SetPass calls, render thread 10-14 ms),
and the GPU is close behind it. Fix the CPU first, or the GPU becomes the next wall.

Three changes, by expected gain:

1. **Stop drawing the 2000 m disc in detail.** Rivers and edges build for every fine cell once the ground is fixed (`LayoutRivers.GatherFine`, line 397;
   `LayoutEdges.GatherFine`, line 363), so `LayoutCellGround.Reach = 2000` (line 38) gives hundreds of per-cell renderers; `LayoutRivers.Reach = 300` no longer limits them.
   Evidence: draws 950 to 2,400 to 9,400 across 100, 250, 450 fine cells. Options: cap rivers, edges and fine ground near 800-1,000 m while keeping the
   coarse planet beyond; hide or merge cells beyond about 400 m into one mesh per ring; hide river meshes when the camera is above a few hundred metres.
   Gain: 8-15 ms in heavy views (Camera.Render from 25 ms to about 9-10 ms, as at 100-250 cells); the floor is unaffected. Try
   Reach = 1000 first: it is one number and is settable in play.
2. **Cut the fixed per-pass cost.** The editor runs the Ultra quality level (`QualitySettings.asset`: 4 shadow cascades to 150 m, 4 pixel lights, 2x MSAA), and
   `CameraSplit` asks both cameras for a depth texture (line about 51), which makes the built-in pipeline draw every opaque renderer again. Draws are
   4.5-6.5 per drawn renderer, and the GPU floor is 10-12 ms with 350-800 draws. Test: 2 cascades and a shorter shadow distance, and the Frame Debugger to count the
   passes. Gain: guess of 3-5 ms GPU and a third of the draw calls; needs measuring before it is promised.
3. **Take GC out of the frame.** Turn on Incremental GC (`gcIncremental`), and stop the builders allocating (about 1.9 MB a frame during builds; one-frame
   allocations of 83-175 MB at the long fine-cell builds, and the 156 ms first swap). Gain: removes about half the 60 ms-plus hitches (19 of 38); the average
   changes little (GC.Collect averages 1-2 ms a frame in the windows that have one).

Smaller: BehaviourUpdate is +3-4 ms while cells are building. `LayoutCellGround.Batch` and the 3 ms budget spread it; a smaller Batch lowers the spike but lengthens the fill.

## 4. What the capture does not measure

- Good frames: only dips are sampled, so there is no frame-time distribution and no share of time under 60 fps. A 1 Hz sample of every frame would give it.
- The editor's share: 5-7 ms of PlayerLoop is in no listed marker, and EditorLoop reads 0. A development build, or `FrameProfile.profile = false` with the Scene view closed, would settle it.
- What the 4.5-6.5 draws per renderer are made of (main pass, depth pass, near and far camera, shadow cascades): the Frame Debugger or the Profiler's render thread lanes.
- The render thread's own lanes and GPU per pass: only totals are kept. GPU reads 0.0 in 18 of 101 dips at 250 m and 42 of 259 at 2000 m.
- The wild and tree instancing at 250 m (4,000 draws with 55 listed renderers) is not in the renderer list.
- Reach, fine-cell count, quality level and time of day are not written to `events.tsv`; Reach was inferred here from the logs. Adding them (and the managed heap size) to `PerfCapture.cs` would make comparisons exact.
- Routes differed between sessions, so the 250 m and 2000 m rows should be confirmed on one standard site at both reaches
  (`tools/unity.py site ...`, standing still, then a fixed fly-over).
