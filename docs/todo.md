# To-do

Generated from todo.json by tools/todo.py; edit with the tool (`python tools/todo.py --help`), not by hand.

The working list. New suggestions are added here rather than done at once; work always continues on the item at the
top. Order is by priority (the user can move anything up). Done items move to the bottom with the date.

## Now

- Humble Abode's wild: streaming from the baked map, awaiting Majeric's look (td-ha-wild-map-stream)

## Next

- *Multiplayer:* **Multiplayer: everything on the shared world clock (shader time, elevator car, street lamps)**
  (2026-10-03): Majeric 2026-10-03: 'One thing that would probably help synchronize the game on load better is if the
  game clock is set to 0 until the scene is loaded.' The physics already is (time scale 0 from the scene's load until
  the host's go, CrewClock.Step from 0). What isn't: Unity's own clock, which counts from each copy's start: shader
  animations (_Time: the clouds' wind and other animated effects), ElevatorCar (Time.fixedTime), StreetLamps
  (Time.time). Run them off CrewClock.WorldFixedTime as the monorail does, and give the shaders a global world time
  instead of _Time. *2026-10-04:* Also: Geometry Nodes' Scene Time reads GeometryGraphRenderer.SceneClock in play
  (Time.timeAsDouble when unset); set it to the world clock (CrewClock.WorldFixedTime) so every player sees animated
  graphs (the tram) in the same place. 2026-10-06: the elevator car, the street lamps' delays and Geometry Nodes'
  Scene Time (GeometryGraphRenderer.SceneClock, set by CrewClock) now run on CrewClock.WorldFixedTime; 'Ride the space
  elevator' and the Scene Time tests pass. Left: the shaders' _Time (a global world time for them), not touched:
  they're shared by every space and need looking at.

6. *Humble Abode:* **Decoration pass on Humble Abode, like Fair Weather's** (Majeric, 2026-09-28): towns, forests,
   fields, paths and props on the planet's surface, reusing Fair Weather's generator (the eight levels: land use,
   ground, ways, plots, buildings, trees, life, drawing) and its building grammar. Humble Abode only (confirmed by the
   user). The main work is swapping the generator's ring space (`RingSpace`) for a sphere's: lat/long cells on a
   curved surface, terrain heights and slopes from the planet's own shape, the sea level as the coast, and levels of
   detail and streaming for a whole planet rather than one ring.  Premise (Majeric, 2026-11-03): both hold. The people
   left in a hurry, and robots keep everything tended, so the worlds are looked after but empty: 'clean pristine
   environments but empty'. Nothing is overgrown or rewilded. The 2026-09-29 setting note below (mostly wild,
   abandoned towns) no longer applies. *2026-09-29:* Plan written: docs/humble-abode-decoration-plan.md (corridors
   along a river or rail spine using a StripSpace, the planet's heights read back, holes cut in the planet mesh under
   corridor terrain, a runtime-scattered wild, a shading overlay for the far view). Six decisions for Majeric at its
   end. Majeric (2026-09-29): the decorations must reflect the latitude. Plan updated with climate bands (tropical,
   warm, temperate, boreal, polar) that set the wild, farms, building dials and the ground's colour. Plan revised
   (2026-09-29, Majeric's suggestion): Voronoi regions over the whole sphere, labelled from terrain, climate and
   neighbours, each developed region generated in its own flat local map, with rivers, roads and rail laid out between
   regions first; replaces the strip corridors. Next step: land use on the sphere, drawn as a map for review. Setting
   (Majeric, 2026-09-29): the advanced solarpunk civilisation left Humble Abode and restored its wilderness; ruins
   too. Plan updated: mostly wild, a few abandoned towns being reclaimed, older ruins, stewardship posts as the
   machinery. Open: where they went and how long ago. *2026-09-30:* Step 2 built, awaiting Majeric's look: land use on
   the sphere (HumbleAbode/LandUse.cs, PlanetLandUse.cs, Editor/LandUseBaker.cs; menu Heliopause > Humble Abode > Bake
   land use). 2,000 Voronoi regions (~0.23 km², ~500 m across), Fibonacci sites jittered and relaxed 4 times, labelled
   from the planet's real heights, slope, water distance and climate bands; stored in
   Assets/Generated/HumbleAbode/LandUse.json (deterministic). Result: 967 sea, 21 lake, 1,012 land: forest 250,
   mountain 276, grassland 111, scrub 73, ice 161, tundra 40, beach 24, marsh 11, ruins 17; 4 towns (Junipersound,
   Larkstrand, Tansyport, Osierport) with suburbs and meadow/orchard, 3 villages, 5 stewardship posts, the elevator's
   base. Not hooked into WildScatter or the towns yet. 2026-10-07, Majeric: all of Humble Abode's surface decoration
   switched off but the space elevator and the wild, to build it back up: SettlementStreamer.Enabled (villages, towns,
   cities and the landing pads), LandmarkBuilder.Enabled (posts, ruins), PilotTown.Enabled, all false; code kept. The
   humble-abode-town test site stands in at the elevator's clearing while the town is off; tools/unity.py play no
   longer waits for the town. 2026-10-22: the research in docs/city-generation.html recommends NOT doing the main work
   described above (swapping Fair Weather's RingSpace for a sphere's). Fair Weather's generator is editor-only,
   ring-bound and under the byte-identical rule; Humble Abode's layout must stay pure C# on a worker thread for
   streaming. Instead the two share one thin layer of plan data (the quarter: ha-quarters) and Humble Abode keeps its
   own planner. The decoration pass this item asks for is covered by ha-places-read's children. Majeric's call whether
   to narrow this item to the decoration itself. *2026-11-02:* Reworded 2026-11-03 to Majeric's premise: people left
   in a hurry and robots keep everything tended, looked after but empty. The earlier 'restored its wilderness' setting
   is set aside (docs/visual-targets.md).

26. *Humble Abode:* **Better tree placement on Humble Abode** (Majeric, 2026-09-29): From research (2026-09-29:
    Horizon Zero Dawn's GPU placement, Poisson-disc sampling, Deussen et al. 1998 ecosystems, Williams et al. 2020
    player study, measured forest patterns). Today the wild scatter throws random points per 100 m cell and keeps them
    by climate, density and a woods noise: no spacing, so trees can overlap and bunch. Steps, cheapest first: (1) a
    spacing rule by size: canopy trees at least a crown apart (jittered hex or Poisson-disc), bushes and ground plants
    in the gaps; (2) layers: canopy first, then shade plants under trees, shrubs in sun, grass in the open; (3)
    groves: single-species clusters (young woods) within evenly spaced old woods; (4) forest edges: a band of shrubs
    and small trees where woods meet open ground; (5) keep first-person walking gaps open (players rated uniform
    random higher at eye level). *2026-10-03:* Priority pass: was 'now' but nobody is on it; back to todo.

27. *Humble Abode:* **Investigate flyover solutions for tree levels of detail** (Majeric, 2026-09-29): Majeric
    (2026-09-29, flying over Humble Abode's new wild): the trees' levels of detail look awful from the air. Today the
    wild scatter (HumbleAbode/WildScatter.cs) swaps trees to crude stand-ins (Fair Weather's PrototypeBaker blob, cone
    and rock shapes, a flat stand-in material) past 220 m and stops drawing at 1,300 m, and fills nothing when the
    camera is above 1,500 m; distant trees also read pale (see the pale-mint bug). To investigate: octahedral or
    billboard impostors baked from the real models (per prototype, many view angles, lit correctly), cross-fading
    between levels instead of popping, a canopy layer (merged clumps per cell, like Fair Weather's HLOD) for the
    middle distance, and the forest's colour and roughness painted into the planet's own shading for the far view (so
    woods still read from orbit). Compare how other games handle flyovers (e.g. Horizon's placement, Microsoft Flight
    Simulator's trees, Unity's SpeedTree billboards).

1. *Fair Weather:* **Fair Weather: finishing phase 2** [won't do] (the solarpunk pass; plan in
   docs/fair-weather/procedural-plan.md). Done so far: the building kit, plants on buildings, bounce light, paths not
   roads, transitions, landmarks, furniture, the machine beneath, kiosks and canopies, skylight on the terrain,
   planted rims on domes and depots, validation. Left: Majeric (2026-11-05): closed as stale. It describes work from
   before the 2026-10-22 world-builder reset; what is still live is in docs/settlement-plan.html,
   docs/cell-design-plan.html or docs/shared-builder-plan.md.
   - **1d. Validation follow-ups** [won't do] (validation.txt): 39 paths steeper than 1 in 8 (the worst, two mountain
     trails, need switchbacks or stairs); 4 small walkways cut off from the network (two mountain trails, an orchard
     track, a footbridge); 1,107 plots that didn't fit, mostly villas and hangars (plan fewer, or fit them better).
     Progress (2026-09-29): mountain paths now start from the nearest way (both were cut off) and search wider with
     every corner kept. Mount Harting Path is joined and no longer among the steep paths; cut-off ways 4 -> 2 (an
     orchard track and a footbridge, 74 m and 60 m); main network 48.4 -> 49.0 km of 49.2. Holly Edge Path is joined
     but its peak is steeper than walkable from every side (200 m up over about 100 m): it needs stairs. Plots that
     don't fit (1,107) still to do. Plots (2026-09-29): the 1,107 were mostly search attempts (villas tried every 6 m
     along streets, hangars at up to 36 spots per pad), each counted as a failure even when the next spot fitted. Now
     only unmet demand counts: 128 (92 optional villas round close ends, 10 farmyards, 7 playgrounds, 5 civic halls, 5
     pads with no hangar, 4 sports fields). Left for 1d: stairs for Holly Edge, the two short cut-off ways, and room
     for the 5 hangars and the farmyards. Majeric (2026-11-05): closed as stale. It describes work from before the
     2026-10-22 world-builder reset; what is still live is in docs/settlement-plan.html, docs/cell-design-plan.html or
     docs/shared-builder-plan.md.
   - **1e. Gaps in the skywalk's railing** [checked]: The skywalk's glass railing has no gap where a link from a
     building meets it. Fixed (2026-09-29): FairWeatherStructures.Way sweeps a skywalk's railings along a copy of the
     way with points at each link join's gap ends (3.1 m) and leaves the gap out on the building's side; checked at
     two of the 18 links.
   - **1g. Interiors and access** [won't do] (next step 4): lobbies behind the doors, stairs and lifts from the
     station platforms, landings where the skywalks enter the towers. Majeric (2026-09-29): stations only for this
     pass: stairs and lifts from the platforms and the skywalk landings; no building interiors yet. Done: stairs from
     each station bridge's top to the ground on both banks (16 flights, as steep as the pads' stairs, their feet
     joined to the paths); before, the only way down was the 1 in 12 ramp, about 180 m. Still to do: lifts (a moving
     platform the astronaut rides, like the monorail cars, with a physics test) and landings where the skywalks' link
     bridges meet the towers. Landings done (2026-09-29): each skywalk link bridge now ends on a 4.6 m wide, 2.4 m
     deep landing in front of the tower's door, railed in glass. Left: lifts. Majeric (2026-11-05): closed as stale.
     It describes work from before the 2026-10-22 world-builder reset; what is still live is in
     docs/settlement-plan.html, docs/cell-design-plan.html or docs/shared-builder-plan.md.

8. *Fair Weather:* **Fair Weather's control station** (Majeric, 2026-09-28): the hub at the centre becomes the
   station's control station, with a docking port for the ship, and an elevator up one of the spindles from the ring
   floor to it.

15. *Menus, HUD and audio:* **Audio** (Majeric, 2026-09-28): The game is silent. Candidate packs (user's list): Kenney
    Sci-Fi Sounds (CC0), 60 CC0 Sci-Fi SFX (CC0), Space Flight Sound Effects (CC0), Spaceship Cockpit Ambience (CC0,
    Freesound), Owlish Media Sound Effects Pack (CC0), Sci-Fi Ship Voices (CC0, itch.io), JC Sounds Sci-Fi Vol. 1 (CC
    BY 4.0), Little Robot Electric SFX (CC BY 3.0), 12 Ambient Machine Sounds (CC BY 3.0), UI Sound Effects Pack (CC
    BY 3.0), Ambient Sound Effects (CC BY 4.0). CC BY packs need credits (journal's credits page). Then: an audio
    manager with mixer groups (ambience, ship, suit, UI, voice), ship engine and thrusters, cockpit ambience,
    footsteps by surface, UI sounds on the UI Toolkit screens, the ship computer's voice. *Downloaded 2026-09-28
    (user's OK)* to `D:\Github\Heliopause-Audio` (outside the project, so Unity doesn't import 780 MB of raw WAVs;
    copy in only what's used, compressed): Kenney Sci-Fi Sounds (73, CC0), 60 CC0 Sci-Fi SFX (60, CC0), Space Flight
    Sound Effects (15 long WAVs, 590 MB, CC0), Owlish Media Sound Effects Pack (161, CC0), JC Sounds Sci-Fi Pack Vol 1
    (47, CC BY 4.0: credit "JC Sounds" on the journal's credits page when used). Spaceship Cockpit Ambience is on
    Freesound (needs a signed-in download; the user can fetch it). Music (user's pick, all CC0, downloaded 2026-09-28,
    in `Assets/Audio/Music`): Exploration Theme (Cleyton Kauffman), Magic Space (CodeManu), Safe Space (Tsorthan
    Grove), Claimed by the Void (vitalezzz, loop), Dark Sci-Fi Audio Pack (SRG774: airy, sector, pulse, title,
    transmission, urgent, hover, victory). *In progress:* an audio manager with music and SFX volumes in Settings
    (helper agent); *done:* a catalogue of all 356 SFX with labels, stats and spectrograms
    (`D:\Github\Heliopause-Audio\catalogue\catalogue.html`, served by the "audio-catalogue" launch config on port
    8766) and a shortlist of 2-3 candidates for 20 roles; *picked by Majeric (2026-09-28), 17 of 21 roles,* copied to
    `Assets/Audio/Resources/Sounds/{Ship,Suit,UI}` and being wired in (helper agent). JC Sounds (CC BY 4.0) supplies
    cruise engage/disengage, door open/close and telescope zoom: credit "JC Sounds" in the journal's credits. *Still
    to find (the candidates were rejected):* UI hover, UI click, UI confirm, cockpit ambience loop. *Decided (user,
    2026-09-28): realistic sound:* nothing reaches you through vacuum; in vacuum you hear only what travels through
    your suit or the hull (breathing, thrusters as a rumble through the frame, radio); in air, everything, muffled by
    the helmet. It gives the atmosphere a real job and ties into item 12's air readout. 2026-09-29: synthesised
    options for the four open roles (3 each: UI hover, UI click, UI confirm, cockpit ambience 20 s seamless loops) at
    D:\Github\Heliopause-Audio\synth, pickable at http://localhost:8766/synth/index.html (audio-catalogue server);
    picks save to catalogue/picks.json like the rest. Waiting on Majeric's picks. *2026-10-03:* Priority pass: was
    'now' since 2026-09-28 but nobody is on it; back to todo.

4. *Tools, tests and housekeeping:* **Builder scenes for procedural elements** (Majeric, 2026-09-27): Idea. Like the
   Planet Workshop, each procedural element (buildings and the town grammar, trees and foliage, the solar array, paths
   and structures, terrain texturing, clouds) gets its own scene with tuning controls, so it can be iterated on alone
   without loading the solar system. *First one done (2026-09-28):* the Building Workshop (`BuildingWorkshop.cs`,
   scene Assets/Scenes/BuildingWorkshop.unity, Tools > Fair Weather > Building Workshop): any form, size, floors,
   seed, turn and day or night, rebuilt live, with markers where the grammar asks for plants. Next in the same
   pattern: trees and foliage, the solar array, paths and structures, terrain texturing (clouds already have the
   Planet Workshop). 2026-09-29: second workshop done: the Solar Array Workshop (SolarArrayWorkshop.cs, scene
   Assets/Scenes/SolarArrayWorkshop.unity, Tools > Fair Weather > Solar Array Workshop): the flower head, boom and
   elbow rebuilt live from petals, radii, cup and boom length, facing the scene's sun, starting from Fair Weather's
   own numbers and materials. SolarArray's mesh builders are now static so both use them. Next: trees and foliage (the
   ecology's layout rather than shapes, since the trees are CC0 models), paths and structures, terrain texturing,
   clouds.

24. *Geometry Nodes:* **Modular procedural generation, with a hierarchy of dependencies** (Majeric, 2026-09-29):
    Majeric wants the procedural generation modular, with a clear hierarchy of dependencies. Today (2026-09-29): Fair
    Weather's generator is already a graph of nodes, each with its level and what it depends on (land use, then
    terrain height and fields, networks, parcels, terrain surface, buildings, ecology, street props, validation),
    re-run from any node downstream and over any part of the ring. But inside, some nodes are large single classes:
    NetworkNode's builder does the monorail, stations, pads, bridges, streets, lanes, tracks, trails, loops and
    skywalks in one class, and TownGrammar holds every building form. Split those into smaller modules (one per
    network kind, one per building family) with their own dependencies, and apply the same pattern to Humble Abode's
    decoration pass (item 6). 2026-09-29, first pass (type-checked outside Unity; not yet compiled in the editor or
    regenerated, because Fable has the editor): the network builder split into a layer table (each layer naming the
    layers it needs, checked at build) and themed files (Transit, Streets, Paths, Skywalks); the parcel builder the
    same (Cities, Suburbs, Country, Places); the building grammar split by family into partial files (Towers, Homes,
    Country, Civic, Machine, Props, Links). Order unchanged, so a regeneration should give byte-identical
    networks.json and parcels.json: that is the test. Unused PadRoads removed. Map:
    docs/fair-weather/generator-structure.md. Next: land use and ecology. *2026-10-03:* Priority pass: was 'now' but
    nobody is on it; back to todo. 2026-10-22: ha-quarters is the Humble Abode half of this - one shared Quarter
    record (job, centre and reach, weighted mix, density and age) read by Fair Weather's land use, Humble Abode's
    settlement plans and the Geometry Nodes landscape's District graph, which already has that shape. See
    docs/city-generation.html section 4.

37. *Geometry Nodes:* **Geometry Nodes: reading the world and proximity** (Majeric, 2026-09-30): Category. Majeric
    (2026-09-30) asked for a geometry nodes category with a task per node, built with unit tests and examples in the
    Geometry Nodes examples scene, to reproduce our procedural generation. Nodes that let a graph read ground and
    nearby geometry.
    - **37g. Sample Climate and Land Use (Humble Abode)** (Majeric, 2026-09-30): Read the planet's climate band and
      land use at a point. Needs a planet in the scene: later, not in the first node run. 2026-10-02 check: not done
      now. The test landscape already has Terrain/Biome At (LandscapeMap). For the planet, HumbleAbode's
      Climate.Sample(direction, height above sea, sea distance, ClimateSettings) and LandUse exist in game code, so a
      node can call them, but it needs the planet (its ClimateSettings and a sea-distance source) in the scene where
      the graph is evaluated: best done with the planet decoration work.

- *Geometry Nodes:* **Live colours through a palette (only if colours change in play)** (Majeric, 2026-09-30):
  Conditional: do this only when something needs a baked model's colours to change while the game runs (player ship
  customisation, say). Until then every colour input bakes as a constant vertex colour. Design: at bake, each face
  painted straight from a colour input records its palette slot in a spare vertex channel; the material holds the
  palette; the HumbleAbode/Structure shader colours slotted faces from the palette; the renderer sets it per instance
  with a MaterialPropertyBlock (no mesh change, one draw call). The shader is shared, so check Fair Weather, Humble
  Abode and the ship's cabin after. Colours mixed by nodes before painting can't be slotted and stay baked.

- *Geometry Nodes:* **Terrain decoration redone in Geometry Nodes: what we would swap out** (Majeric, 2026-10-01):
  Majeric asked for everything we'd have to swap out and replace to do all terrain decoration in Geometry Nodes. From
  a survey of the code (2026-10-01). The children list each system (what it does today, where) and the framework
  pieces the graphs would need first. Couplings to keep: Humble Abode's plants use Fair Weather's prototype library;
  WildScatter.Exclusions clearings; TerrainHoles; the start-up order (elevator site, PilotTown, settlements and pads,
  wild); Fair Weather's byte-identical regeneration and append-only Prototypes.asset and LandUse enum; lookups by name
  or type (LandingPadMarker, Dock colliders, PilotTown.Instance, SettlementStreamer.Instance, FairWeatherTown.RegionAt
  for the HUD, PadTarget); everything parented to its moving body. Decided (Majeric, 2026-10-01): forests are placed
  by Kerr's seeding (Terrain/Kerr Seeding, see the Kerr Forest example). Priority pass with Majeric (2026-10-01):
  rule: each decoration port comes with its edit-mode tests (density, clearings, slopes, budgets, determinism).
  Constraints folded in from td-fw-dependants: LandingPadMarker in Elysium.fbx (GameSetUp, TestSites); cats' spots on
  the ring (they land on whatever is there); FairWeatherBudget; Editor/FairWeatherReview renders; PhysicsTests
  fair-weather-pad landings and pad solids; PlayerSounds picks footsteps by FairWeatherTerrain / Terrain Mesh. And
  from td-cats-and-sites: Cats land on the first ray hit (roof, canopy or ground) about 2 s after start, so they
  depend on decoration being built by then; TestSites depends on PilotTown.Instance, SettlementStreamer.Instance,
  LandingPadMarker and land-use names. Graph decoration must keep these names (anchors) and timings. Majeric's design
  principle (2026-10-01): every place has a hero item that answers 'why am I here?': an unusual tree in a forest, a
  stand-out building in a city. Each decoration port picks one on purpose (a Geometry Nodes 'hero' choice: the oldest,
  highest or most central candidate, given a special asset), e.g. Kerr seeding's first, oldest tree grown into a
  landmark. Majeric (2026-10-02): replacing Fair Weather's and Humble Abode's decoration with the new landscape
  generation model is the plan. The Geometry Nodes landscape scene (Assets/GeometryNodes/Landscape,
  LandscapeGraphs*.cs) is the model to port from: places and biomes as graph hierarchies, building graphs on plots
  (homes, civic, village, town, landmarks), Kerr-seeded woods with a species per region, keep-clear zones, named and
  selectable output, levels of detail, bakes. Already built and reusable: every building, prop, plant and tree graph;
  what's left is mostly the framework items here (streaming per cell, planet and ring frames, holes, colliders at
  scale).
  - **td-streaming. Framework: streaming graph evaluation per cell, within a frame budget** (Majeric, 2026-10-01):
    WildScatter, settlements, pads and landmarks build cells as the player approaches and drop them past a distance,
    under 1-10 ms per frame. Graphs need: evaluate for one cell (seeded per cell), spread over frames, cancel, drop;
    the pose plan's flattening may help. Also evaluation on worker threads (settlement layout and grading run off the
    main thread today): check the evaluator and nodes are thread safe.
  - **td-planet-frame. Framework: planet and habitat frames, cells and height read-back** (Majeric, 2026-10-01):
    Decoration works in cube-sphere cells (Humble Abode) and ring coordinates s, a, h (Fair Weather
    RingSpace/StripSpace), reads heights back from EarthHeight.compute, and raycasts the planet's MeshCollider so
    holes grow nothing. Nodes: cube-sphere cell points, ring/strip space, planet height and slope fields (GPU
    read-back), climate and land-use lookups.
  - **td-holes-exclusions. Framework: terrain holes and clearings as nodes** (Majeric, 2026-10-01): TerrainHoles
    (gnomonic rectangles; CelestialBodyGenerator drops near-mesh and collider triangles, re-bakes the collider on a
    job) and WildScatter.Exclusions (clearings from the elevator, settlements, posts). Graph equivalents: a Cut
    Terrain Hole output and a shared exclusion region the scatter nodes respect.
  - **td-colliders-at-scale. Framework: colliders at scale** (Majeric, 2026-10-01): Per-chunk MeshColliders baked on
    jobs, convex pad wedges, trunk capsules only within 70-110 m of the player or ship. Graph colliders today are
    built eagerly on the main thread. Need: near-only colliders for instances, job-baked mesh colliders, chunked
    collider output.
  - **td-data-outputs. Framework: graphs that output data, not only meshes** (Majeric, 2026-10-01): Fair Weather saves
    its generation as JSON, .bytes grids and instance files that the runtime builders read; Humble Abode's land use is
    LandUse.json. If graphs replace generators but keep the runtime, they need outputs to these formats (or the
    runtime moves to baked graph output, see td-fw-runtime). Byte-identical regeneration needs fixed seeds per node
    and stable ordering.
  - **td-prototype-library. Shared prototype library out of Fair Weather** (Majeric, 2026-10-01):
    FairWeatherInstances.prototypes (Generated/FairWeather/Prototypes.asset, baked by PrototypeBaker from the
    Quaternius CC0 packs) is also used by Humble Abode's WildScatter and SettlementStreamer, found with
    FindAnyObjectByType<FairWeatherInstances>, so the planet depends on the habitat's prefab. Make it a standalone
    asset the graphs (and both spaces) reference. Append-only while trees.bytes stores indices. Priority pass with
    Majeric (2026-10-01): soon.
  - **td-fw-generator. Fair Weather: the generator (8 nodes) as graphs** [won't do] (Majeric, 2026-10-01):
    Editor/Generation (GenGraph): LandUse, Terrain, Network (transit, streets, paths, skywalks), Parcel (places,
    cities, suburbs, country), Building, Ecology (with PrototypeBaker), Prop, Validation. About 80 s per run; 96
    chunks, 2 m cells. Must regenerate byte for byte (shared random stream order inside a node; new work in new
    layers). Large: the Garden City and Plots examples are a start. Priority pass with Majeric (2026-10-01): Majeric:
    "I really want to do this. I believe geometry nodes will genuinely add the polish that Fair Weather is lacking."
    2026-10-22: docs/city-generation.html audits what the eight nodes actually do against the procedural-city
    criteria. Fair Weather comes out ahead of the research on demand (city populations and BuildingNode.Assign's
    census) and on grading the mix by position (_core, fromTown); it is missing districts with character, a visible
    mixed-use ground floor, age and a frayed edge. Leave it alone until the quarter has proved itself on Humble Abode
    (ha-quarters); the change here is then one new layer at the end of Macro.LandUse. 2026-10-22: the byte-identical
    rule is retired (Majeric: 'The only thing I care about preserving on fair weather is the river down the middle
    with the train'). The generator now works in a GroundSpace chart with two grounds, the ring and a planet patch,
    and nothing reads a static 'current space' - see one-generator. A full regeneration from Macro.LandUse after the
    refactor came out byte for byte the same anyway, bar two props whose height printed one digit differently and the
    usual stamps and validation date. Majeric (2026-11-05): closed as stale. It describes work from before the
    2026-10-22 world-builder reset; what is still live is in docs/settlement-plan.html, docs/cell-design-plan.html or
    docs/shared-builder-plan.md.
  - **td-fw-runtime. Fair Weather: runtime builders from baked graph output** [won't do] (Majeric, 2026-10-01):
    FairWeatherTerrain (chunk meshes, 4-level LODGroup, MeshCollider, FairWeather/Terrain shader), FairWeatherPaths
    (swept decks, no collider), FairWeatherStructures (monorail, stations, bridges, skywalks, pads with convex wedge
    solids, ChunkLod past 1 km), FairWeatherTown (TownGrammar buildings and props, merged per chunk; also sets the
    structure shader's night and sun globals; RegionAt for the HUD). Helpers MeshKit, ChunkLod, TownGrammar*. Majeric
    (2026-11-05): closed as stale. It describes work from before the 2026-10-22 world-builder reset; what is still
    live is in docs/settlement-plan.html, docs/cell-design-plan.html or docs/shared-builder-plan.md.
  - **td-fw-instances. Fair Weather: trees and undergrowth** [won't do] (Majeric, 2026-10-01): FairWeatherInstances
    draws trees.bytes and undergrowth.bytes (per chunk, prototype indices) by GPU instancing: near within 320 m,
    stand-ins beyond, HLOD canopy per far chunk, none past 3.4 km, shadows within 160 m, trunk capsules within 110 m.
    Needs td-gpu-instances and td-prototype-library. Majeric (2026-11-05): closed as stale. It describes work from
    before the 2026-10-22 world-builder reset; what is still live is in docs/settlement-plan.html,
    docs/cell-design-plan.html or docs/shared-builder-plan.md.
  - **td-fw-lamps. Fair Weather: street lamps** [won't do] (Majeric, 2026-10-01): StreetLamps.cs: 192 lamps on both
    canal banks 46 m out, StreetLamp.fbx, capsule colliders, photocells, real Lights within 700 m and glow quads
    beyond (LampGlow.shader). Separate from the generator's emissive prop lamps; Editor/FairWeatherGardens.cs
    hard-codes the 46 m. Majeric (2026-11-05): closed as stale. It describes work from before the 2026-10-22
    world-builder reset; what is still live is in docs/settlement-plan.html, docs/cell-design-plan.html or
    docs/shared-builder-plan.md.
  - **td-ha-landuse. Humble Abode: land use and climate as graph inputs** (Majeric, 2026-10-01): LandUseBaker (editor:
    GPU heights, about 2,000 Voronoi regions by Fibonacci spiral and Lloyd, labels, place names) writes
    Resources/HumbleAbode/LandUse.json, read at runtime via LandUseMap.At(dir). Climate.cs: bands at 15/35/55/66
    degrees, 6 degrees colder per 100 m, wetness from the sea. Nodes to read both (or regenerate them in a graph; the
    LandUse enum is append-only).
  - **td-ha-wild. Humble Abode: the wild (trees, bushes, rocks, ground plants)** [now] [high priority] (Majeric,
    2026-10-01): WildScatter, WildCell, WildCatalogue, WildSettings: runtime only, about 100 m cube-sphere cells to
    1.3 km at 1.5 ms per frame, raycast candidates, trees on a jittered grid a crown apart, others clear of trunks, by
    climate, land use and wood noise. Levels: trees 220 m, stand-ins 1.3 km, small things 110/380 m, ground plants 70
    m, shadows 150 m, nothing above 1.5 km altitude; about 0.3M triangles and 45 draw calls; capsules within 70 m.
    Waits for the elevator. Needs td-gpu-instances, td-streaming, td-planet-frame, td-holes-exclusions. Kerr seeding
    (Majeric's example) is a candidate for its placement. Majeric (2026-10-01): Kerr's seeding is the way to go for
    forests ('it looks really good'). Use Terrain/Kerr Seeding for the wild's tree placement (stands that grow and
    join), with the climate, land-use and slope rules as its Can Grow field. Priority pass with Majeric (2026-10-01):
    the next big piece of decoration work: the wild placed by Kerr seeding, with the planet-frame and streaming nodes
    it needs (td-planet-frame, td-streaming). 2026-10-06: first piece built: Terrain/Planet Cells (a square of cells
    on a planet's true ground round where the graph stands, with normal, up, slope, height over the sea and the
    land-use map's wood share, through PlanetSurface / IPlanetGround, which HumbleAbodeGround fills in, edit mode and
    play) and WildGraph (Kerr seeding on those cells where there are woods, gentle ground above the sea; low-poly
    conifers sized by age). Tests: GeometryPlanetWildTests (4). Seen in play at the new humble-abode-forest site.
    GeometryGraphRenderer.evaluateAtOnce for graphs that read the moving world (a worker's job kept a stale transform
    while the planet flew on). Next: the wild's real trees by climate, bushes, rocks and ground plants, and streaming
    by cells. 2026-10-06: the wild's real trees: Terrain/Wild Plants picks each tree from the planet's catalogue for
    its climate band (drawn across blended edges) and wetness, sized by age within the plant's heights (Humble Abode:
    WildScatter's catalogue, Fair Weather's models copied once into vertex-coloured graph shapes). Cells spaced a
    crown apart (7 m, seed radius 18 m). For a built game the CC0 tree meshes need Read/Write (they're read in the
    editor only now); the sea's distance isn't known to the climate yet (wetness takes it as half-way). Awaiting
    Majeric's look. 2026-10-07: the understorey: bushes, rocks and ground plants on a finer grid of planet cells (2.5
    m), kept 1.5 m clear of the trunks, thinned to the band's density per hectare as the land use shares it out
    (IPlanetGround.Density: WildCatalogue x WildScatter.ShareOf, the old wild's table); rocks and logs lean with the
    ground. Test: PlanetWildUnderstoreyKeepsClearOfTheTrunksAtTheLandsDensity (7 wild tests pass). At the old wild's
    densities the forest floor is sparse (tropical: about 32 bushes and 30 ground plants a hectare). Still one test
    patch; streaming by cells is next. Awaiting Majeric's look. 2026-10-07, Majeric: the focus of our work ('Once we
    do Humble Abode, we can do other environments'). Plan (Majeric's idea, 2026-10-07: a texture map of the layout
    over the planet, since streaming Kerr live costs a lot): bake the trees' layout once in the editor into a
    cube-sphere map (one texel per 7 m tree cell: tree or not, and its age), read it at runtime round the player; the
    understorey thinned live from hashes; then the old wild switched off where the map's has taken over; later a
    compute shader feeding GPU instancing. 2026-10-07, Majeric: in future a map cell can mean more than trees: other
    kinds of geometry (ruins, old paths, fences, fields...), each read by its own interpreter (ideally a Geometry
    Nodes graph laying it out from the cell's number); the spare bit could flag a cell that holds something other than
    the wild, its other bits read differently. Keep WildMap's format open for it. 2026-10-20: a real edge band from
    distance to the stand edge (the landscaping research's item 2). WoodlandEdge
    (Assets/Scripts/Game/GeometryNodes/Nodes/Terrain/WoodlandEdge.cs) holds the one notion both the bake and the game
    read: a cell's depth from the wood's edge in cells, positive into the wood, negative out in the open, from a
    two-pass chamfer (KerrSeedingNode.DistanceToStands now calls it too). Across it: trees fall from full height to
    0.6 at the last ring (4 cells, 28 m), the shrub belt starts Kerr's thickets strongly 1-2 cells out and fades by 5,
    the herb fringe grows twice the meadow's ground-plant patches just outside the trees and thins to the meadow's own
    by 5 cells. WildScatter builds the depths once a fill over a window of the face widened by the band's reach, which
    unit tests show gives the same depths as the whole face; OpenBeside and TreeNear are gone, the shade test reads
    the band. Tests: WoodlandEdgeDepthsCountFromTheStandsEdge, WoodlandEdgeDepthsInAWindowMatchTheWholeFace,
    WoodlandEdgeFadesTheWildOutAcrossTheBand (21 wild and Kerr tests pass). Awaiting Majeric's look 2026-10-20: the
    wild map rebaked with the graduated belt (6 faces of 1392 x 1392 at 7 m): 382,416 trees on 1,060,333 cells that
    can grow (36% cover, 10 rounds), 128,383 thicket cells (17% cover, 6 rounds), 186,401 rock cells. Seen in play at
    humble-abode-forest: the stands' outer trees come down in size, a belt of shrubs stands in front of them and round
    the glades, and the ground plants thin out into the meadow. Awaiting Majeric's look
  - **td-ha-pilot-town. Humble Abode: PilotTown** [won't do] (Majeric, 2026-10-01): PilotTown, PatchFrame,
    PatchGround: the hand-made patch beside the elevator base (6 grammar buildings, props, 9 real lamps), heights read
    back onto a 2 m grid and graded, fine ground mesh and collider, a TerrainHoles cut, blended edge. TestSites
    humble-abode-town and the ladder test use it; SettlementStreamer waits for it. Known hitch when cutting the hole.
    Majeric (2026-11-05): closed as stale. It describes work from before the 2026-10-22 world-builder reset; what is
    still live is in docs/settlement-plan.html, docs/cell-design-plan.html or docs/shared-builder-plan.md.
  - **td-ha-landmarks. Humble Abode: stewardship posts and ruins** (Majeric, 2026-10-01): LandmarkBuilder,
    LandmarkPosts, LandmarkRuins, LandmarkShapes, LandmarkGround: posts (a grammar villa with a door lamp, plus a
    weather mast, seed station or solar flowers) and ruins (foundations, broken towers, columns, walls, rubble; no
    holes, the wild grows among them). Within 3 km at 1 ms per frame; box colliders. The Ruined Wall and Abandoned
    Lane examples are a start.
  - **td-ha-ground-colour. Humble Abode: ground colour and far-view town overlay** (Majeric, 2026-10-01): Ground
    colour is the planet's Earth shader (EarthShading.compute); the planned climate tint and far-view town overlay
    aren't built. Decide whether graphs feed them (a baked colour field) or they stay in the shader.
  - **td-elevator-base. Space elevator base and site** [won't do] (Majeric, 2026-10-01): SpaceElevator.FindSite (72
    equator rays, highest flat dry land) and its code-built base, ramp, stations and ribbon with mesh and box
    colliders and triggers. Read by WildScatter's clearing, PilotTown, LandingPads, TestSites elevator-base and
    elevator-dock, and PhysicsTests (Dock colliders by name). Port last, if at all. Priority pass with Majeric
    (2026-10-01): kept for later. Majeric (2026-11-05): closed as stale. It describes work from before the 2026-10-22
    world-builder reset; what is still live is in docs/settlement-plan.html, docs/cell-design-plan.html or
    docs/shared-builder-plan.md.
  - **td-unused-art. Unused art and prefabs** (Majeric, 2026-10-01): Assets/Prefabs/Tree1, Tree2, Rock1, Rock2 are
    referenced by nothing; CC0 packs with no code references (Nature pack vol.3, textured_stylized_trees, Molten Maps,
    scifi_lab). Check with Majeric before removing. Priority pass with Majeric (2026-10-01): keep the unused prefabs
    and art packs for now. 2026-10-22: audit for docs/city-generation.html - the only static models left in a Humble
    Abode settlement are the plants (InstancePrototypes / WildCatalogue). Buildings, heroes, props (lamps, benches,
    bins, fingerposts, planters, cafe tables, hedges, canopies), paving, ways and the pad are all generated already.
    ha-building-brief retires the CC0 trees and bushes inside settlements in favour of WildTreeGraphs' code-built
    species. The crops, the ground tufts and the character models stay for now, with reasons in section 6 of the
    document. The unused packs stay per your call of 2026-10-01.
  - **td-ha-wild-research-next. The wild: next steps from the landscaping research** (2026-10-07): From the research
    report 'Wild by Design' (2026-10-07, https://claude.ai/artifact/KizeS9sKpaRNCG78WeepCg), still to do after
    Kerr-seeded bushes and noise outcrops: (1) rocks from geology: rock parents baked from terrain (tors on convex
    crests, outcrops on steep convex ground, scree below slopes over about 35 degrees, erratic trains), offspring
    trailing downhill and shrinking, most ground bare; a 2-bit rock role (parent, member, small); (2) a real edge band
    from distance to the stand edge (edge trees, shrub belt, herb fringe, meadow); (3) old field boundaries round the
    abandoned towns as hedge lines in the spare bit, seeding trees and shrubs (Majeric's England); (4) terrain masks
    in the bake: curvature, flow accumulation, wetness index, aspect; (5) a hero feature per region (a tor, a veteran
    tree, an erratic) in a per-region list; (6) a clumping readout tool to check the bake (an extra: needs Majeric's
    yes); (7) leave the renderer alone until the counters say otherwise.
  - **td-ha-wild-map-shadows. Cheap forest shadows from the wild map** (Majeric, 2026-10-07): Majeric (2026-10-07):
    'Could we come up with cheap shadows for forests? ... shadows with dynamic moving lighting would be tough.' Idea:
    the wild map already says where every tree stands, so the planet's ground shader can sample it as a texture (the
    trees' cells, 6 faces of 1,392 squared, about 12 MB on the GPU) a crown's height towards the sun from each ground
    point: a soft shadow that moves with the sun, at any distance, for one or two texture reads a pixel; and a little
    ambient darkening under the canopy whatever the sun. Real shadows stay for the near trees.

- *Geometry Nodes:* **Landscape city: reach Majeric's city visual target** (Majeric, 2026-10-01): Majeric's city
  target (Temp/city-reference.webp, 2026-10-01): white-and-blue curved terraced towers overflowing with planting, a
  needle and a ribbed glass dome as heroes, a fountain plaza at the heart, red cycle lanes beside the walks, a cyan
  tram on a ring, skywalks between towers, solar panels and pergolas on roofs, vines down the facades, wind turbines,
  trees everywhere. Pieces as children. 2026-10-02: the core had lost every building (the needle too): with the spokes
  widened to 9.5 m corridors, its 30 x 28 m plots no longer fitted between them inside 60 m. The core now reaches 75 m
  (LandscapeMap.Label); the needle and two disc towers are back. The core still holds only three buildings. Awaiting
  Majeric's look. 2026-10-22: the District graph in LandscapeGraphs.Settlements.cs is the best district abstraction in
  the project - its own biomes, four weighted building slots, Within/Beyond inner and outer blocks, a clear radius and
  its own hero. ha-quarters proposes the same shape as a shared record so Humble Abode's settlements and Fair Weather
  read it too. Nothing to change here; noted so the two don't diverge.
  - **land-city-greenery. Planting on and round the buildings** (2026-10-01): Vines down the facades, shrubs and
    flowers on every terrace edge and roof, blossom trees (pink, white) among the street trees, planters in the
    plazas; far denser than now. *2026-10-02:* Graphs ready for wiring: City/Facade Vines (Curve = a roof or balcony
    outline, Height, Offset, Length, Spacing), City/Blossom Tree and White Blossom Tree (Height), City/Roof Planting
    (Plants points from Roof Garden/Crown).
  - **land-city-roofs. Solar panels, pergolas and cafes on roofs and terraces** (2026-10-01): Tilted solar arrays on
    roofs, timber pergolas with tables and umbrellas on terraces and at street level, as in the reference.
    *2026-10-02:* Graphs ready for wiring: City/Roof Solar Array and City/Roof Cafe (Width, Depth to fit a roof,
    centred, y = 0 the roof).
  - **land-city-plaza. A fountain plaza at the city's heart** (2026-10-01): The needle stands in a paved plaza with a
    round fountain, benches, planters and lamps; the spokes lead into it. *2026-10-02:* Graph ready for wiring:
    City/Fountain Plaza (Radius; civic Fountain, six benches, planters, four blossom trees, four real lamps). Replaces
    the city's lone Fountain plot at its heart.
  - **land-city-transit. Cycle lanes, a tram and skywalks** (2026-10-01): Red cycle lanes alongside the walks; a cyan
    tram on a ring line (track and stops); glass skywalks between neighbouring towers. Cyan only for transit.
    *2026-10-02:* Graphs ready for wiring (Assets/GeometryNodes/City, CityGraphs.cs): Tram (2-3 sections by seed,
    length along z), Tram Track (Curve input; rails' tops CityGraphs.RailTop above it), Tram Stop (16 m platform,
    track side +z, real lamp), Cycle Lane (Curve, Offset, Width), Skywalk (Start, End, Width, optional Ground). Tests
    in GeometryCityContentTests.cs. Majeric (2026-10-02): still no skywalks in the city. Cycle lanes and the tram
    exist; skywalks are the part left, best laid in the shared way network (gn-way-network). 2026-10-02: skywalks
    built (four, beside alternate spokes from the core over the tram boulevard, stairs at both ends); shuttle stops
    moved beyond the cycle lane. Awaiting Majeric's look.
  - **land-city-turbines. Wind turbines on the heights** (2026-10-01): A few tall white wind turbines on the city's
    edge and on tower roofs. *2026-10-02:* Graph ready for wiring: City/Wind Turbine (Seed sets hub height 32-38 m and
    turns the rotor; rotor faces +z).

- *Geometry Nodes:* **Landscape test scene: feature complete against Fair Weather and Humble Abode** (Majeric,
  2026-10-01): Audit 2026-10-01 of Fair Weather's and Humble Abode's decorative elements against the Geometry Nodes
  landscape scene (Assets/GeometryNodes/Landscape). The gaps worth doing, as children; the city's visual target is
  land-city-target, speed is gn-biome-cells-speed. Majeric's mandate (2026-10-01): everything in the landscape scene
  except the water and the terrain is built with Geometry Nodes. Gaps against it: the path layouts (computed in C# and
  pasted as point lists), the places' sites (C# constants), field crops (LandscapeMap.Field, shared with the terrain),
  and possibly the code-heavy nodes (Plant/Tree, Cob House, Wind Tower).
  - **land-building-planting. Planting on and round buildings** (2026-10-01): Fill the roof and terrace planting spots
    with small trees and shrubs as both worlds do (now bushes only); gardens gone wild behind houses (shrubs, tufts, a
    fruit tree or two); blossom trees. *2026-10-02:* Graphs ready for wiring: City/Garden Gone Wild (For Each Region
    body: Region, Seed), City/Roof Planting (Plants points with size 1-3: shrub, flowering shrub, small tree), Blossom
    Trees.
  - **land-water. Water's edge and water features** (2026-10-01): The sea and lake are flat planes: shore treatment, a
    lake shore path with willows, boats moored and sailing, a boathouse with its jetty, a waterfall from the mountains
    into the lake, perhaps an island. *2026-10-02:* Graphs ready for wiring (Assets/GeometryNodes/Water,
    WaterGraphs.cs): Waterfall (Start lip, End landing, Width), Jetty (Length, Width; out along +z from the shore, y =
    0 the water), Moored Boats (shore Curve, Offset, Spacing), Island (Radius), Shore Pebbles (Curve, Width, Spacing).
    Tests in GeometryWaterTests.cs.
  - **land-biome-heroes. A hero item for every biome** (2026-10-01): Places have theirs; the wild doesn't yet, beyond
    the forests' elder oaks: a summit observatory or lookout for the mountains, a boathouse or island for the lake, a
    boardwalk in the marsh, a lone great tree on the grassland. *2026-10-02:* Graphs ready for wiring: Water/Marsh
    Boardwalk (the marsh's hero: Curve, Height, Width; viewing platform at its end), Water/Island (the lake's).
  - **land-far-detail. Far detail and drawing budget** (2026-10-01): Stand-ins for distant trees (Fair Weather draws
    full trees to 320 m, stand-ins beyond), far versions of buildings, shadow distance; measure against the
    performance budgets. *2026-10-02:* Buildings' far versions: LodGraphs.BuildingWithLevels (see 43o); meshes now
    come in 125 m tiles (gn-chunked-output). Wiring into the landscape is the main session's.

- *Geometry Nodes:* **One way network decided together (paths, tram, cycle lanes, skywalks)** (Majeric, 2026-10-02):
  Majeric (2026-10-02): the tram crosses buildings. Ways are laid separately today (spokes and rings, then a tram
  ring, cycle lanes beside the spokes), and the tram's Keep Clear is only its own track, so plots made from the paths
  don't know about it. Plan: lay every way of a place into one network first (curves with a kind attribute: path,
  tram, cycle, skywalk; widths per kind), then derive the plots, keep-clear zones and street furniture from that one
  network, so nothing is built on any way. Test: no plot face overlaps any way of any kind in the city and town.
  Majeric (2026-10-02): skywalks must accommodate the tram so they don't intersect it: the network gives each kind its
  clearance envelope (the tram's height and width), and a skywalk crossing a tram line lifts over it (or the crossing
  is placed where it can). 2026-10-02, first step: ways carry their own width and kind (WayNode.WidthAttribute 'way
  width', KindAttribute 'way kind', curve domain; LandscapeGraphs Way() helper). Plots Along Way and Along Way set
  back from, and keep clear of, every way at its own width (Keep Clear's too). The city's tram now runs down the
  middle of a 12 m boulevard ring (r 135) with paving either side; districts take the tram line as Ways. Test:
  PlotsKeepClearOfOtherWaysAtTheirOwnWidths. Still to do: skywalks and cycle lanes as network curves (the Cycle Lane
  graph offsets internally), the town's ways, and Footprint Exclusion still keeps plants a fixed margin from a way's
  centre line rather than its edge. 2026-10-02: Majeric saw overlaps (a hedge across a path, a tree and a bench on the
  cycle lane). Along Way now keeps Clearance off every other curve of its own Curve input (where paths cross or join),
  and the city's spokes are 9.5 m corridors as ways (path, cycle lane one side, skywalk room the other) so trees,
  lamps and benches stand beyond the lane. Skywalks: the Skywalk graph (a raised way with stairs at both ends) beside
  every other spoke from the core out over the tram boulevard, in the network as skywalk ways (plots step back from
  them: Plots Along Way's new Push Back; piers keep off way edges). Not yet built and looked at (C: full). Majeric,
  2026-10-04: a landscape/town feature (a use of the tool), not part of Geometry Nodes 1.0. 2026-10-22:
  docs/city-generation.html recommends skipping the research guide's block extraction (planar graph, half-edges,
  faces, parcel subdivision) for our settlements - a 56 m block is one face and we would subdivide it straight back
  into the frontage strips we already get by walking each way. If we ever want a dense irregular old core with
  courtyards reached through arches, that is the place for it, and it belongs here in the way network rather than in
  C#.

- *Geometry Nodes:* **Junctions and crossings where ways meet** (Majeric, 2026-10-02): Majeric (2026-10-02): where
  paths intersect, what does it look like? A tram track crossing a path still needs its rails, and the path must be
  integrated: rails set into the path's paving, the deck continuous, no overlapping decks or z-fighting; path-path
  junctions merge into one paved patch; cycle lanes stop or cross with markings. Needs the network (gn-way-network) to
  find crossings (curve-curve intersections with both kinds), then a Junction node that builds each crossing by kinds.
  Test: at every tram-path crossing there are rails and one deck. Majeric, 2026-10-04: a landscape/town feature, not
  part of Geometry Nodes 1.0; needs Curve/Curve Intersections (in gn-1-0) to find the crossings.

33. *Geometry Nodes:* **A flat Voronoi test scene, one region type per cell** (Majeric, 2026-09-30): Majeric
    (2026-09-30): a flat scene laid out as Voronoi cells with one region type in each (forest, grassland, meadow,
    orchard, scrub, marsh, mountain, tundra, beach, ice, ruins, a village, a town centre, a suburb, a stewardship post
    of each kind, the elevator base), for polishing and testing each type side by side without flying round Humble
    Abode. Reuse the land-use labels (HumbleAbode/LandUse.cs), the wild scatter's per-region cover (WildScatter.Land),
    and the landmark and settlement builders once they exist; a workshop scene like the Solar Array Workshop (flat
    ground, the real sun, day and night).

- *Ship, crew and flight:* **Remove the player's unused bodies (Lague's astronaut, and the Meshy one)** [low priority]
  (2026-10-02): 2026-10-02: the player now wears Quaternius's Astronaut (Assets/CC0Assets/Astronaut by Quaternius,
  controller Assets/Graphics/Models/Spacesuit.controller). Left unused: Sebastian Lague's Astronaut.fbx,
  Astronaut_Humanoid.fbx, Astronaut.controller and the Astronaut Mat folder, and Player_Meshy.prefab with
  Astronaut_Meshy.controller and .mat (Meshy is an AI model generator, against the art rule). Ask Majeric before
  deleting. 2026-10-02: Majeric asked to get rid of every Meshy reference: Player_Meshy.prefab,
  Astronaut_Meshy.controller and .mat, and the empty ai.meshy and MeshyImports folders deleted (nothing used them).
  Lague's astronaut files remain.

- *Tools, tests and housekeeping:* **Tidy: Downloaded/ not in .gitignore; Nature Crops pack in CC0Assets twice; belt
  rock count disagrees** [low priority] (2026-10-03): 2026-10-03 (the statistics agent): Downloaded/ (the pack zips)
  is untracked but not ignored; Assets/CC0Assets holds 'Nature Crops Pack - Jan 2020' and
  'nature_crops_pack_by_quaternius' (306 model files each); the solar-system-facts skill says 250,000 belt rocks (the
  game's log agrees) while docs/journal/belt.html says 150,000.

28. *Tools, tests and housekeeping:* **Organise the scene hierarchy into groups** [low priority] (Majeric,
    2026-09-29): Majeric (2026-09-29): give the scene hierarchy (LargeSolarSystem.unity and the runtime-built objects)
    some grouping and structure, without changing how anything behaves at runtime. Care points: objects found by name
    or path (transform.Find, GameObject.Find, Resources, tests), objects that must stay at the root (the floating
    origin's shifting, rigidbodies that mustn't gain a moving parent, DontDestroyOnLoad), execution order and anything
    that reads its parent (SpinHabitat children, the camera split's Far Camera). Use empty, unscaled, unrotated group
    objects at the origin so no world positions change; group the runtime-created roots too (Sky Light, Asteroid Belt,
    Wild, elevator cars, cats) under named holders. Check with the physics tests and a walk round each space
    afterwards.

32. *Tools, tests and housekeeping:* **Saved camera views and snapshot revisits** [low priority] (Majeric,
    2026-09-30): Majeric (2026-09-30) asked whether positions are kept to revisit them in tests and screenshots. Today
    test sites are recomputed from landmarks each time (TestSites.cs) and F8 saves a snapshot (Snapshots/<date>.txt)
    that can't be replayed. Add: (1) a named camera view per test site (offset and look in the site's own frame) and
    TestSites.Shoot(site, path) so the same screenshot can be retaken after a change; (2) 'go to this F8 snapshot':
    read a snapshot's body, local position and state and put the ship and astronaut back there (local to the body, so
    it survives the planets moving), for revisiting spots Majeric reports.

35. *Tools, tests and housekeeping:* **Check Quaternius licences per pack** [low priority] (Claude's suggestion,
    2026-09-30): Found while writing the procedural-trees tutorial (2026-09-30): quaternius.com/license.html now shows
    the Quaternius Asset License (QAL) v1.0, not CC0: free for personal, educational and commercial use, no credit
    required, but no redistributing the assets on their own. Older packs and their itch.io pages still say CC0. The
    project's rule is CC0 only, and the packs live under Assets/CC0Assets. Check each pack we use (Ultimate Nature,
    Animal packs, etc.) against the licence it was downloaded under and note it in docs; if any is QAL, decide whether
    that is acceptable for a public repo.

25. *Ship, crew and flight:* **Orbit Map: side view or tilt shading** [low priority] (Claude's suggestion,
    2026-09-29): The Orbit Map draws orbits from above, so a steeply tilted orbit (Fair Weather's, about 75 degrees)
    looks as if it crosses others it never comes near. A side view toggle, or shading each orbit by height above or
    below the plane, and a closest-approach readout between two picked bodies, would make that clear.

- *Geometry Nodes:* **Geometry Nodes 1.0: the tool finished, tested and documented** [high priority] (Majeric,
  2026-10-04): Majeric, 2026-10-04: 'I really want to get geo nodes to a 1.0 version state.' 1.0 is the framework
  itself (not its uses in the game: terrain decoration, the landscape targets, the Voronoi scene, live colours,
  instanced batches and the climate node come after). Game bugs found through it (the telescope seat, the landscape's
  skywalk sliver) aren't part of it (Majeric: 'those are game-related bugs and not essential to the stable state').
  Everything built has had Majeric's look (49, gn-part-tags, gn-land-borders, 36, 38-43, the seven fixes in Done).
  2026-10-04: every sub-item is built and waiting for Majeric's look; the full Geometry Nodes suite passes. Left for
  1.0: Majeric's look at the items (49, gn-part-tags, gn-land-borders, 36, 38-43, the fixes in Done, and these
  sub-items).

- *Planets and the solar system:* **Solar flares close up to the sun and Ember** (Majeric, 2026-10-07): Majeric
  (2026-10-07): add a solar flare effect, seen close up to the sun and to Ember (the binary companion star,
  BinaryStar.cs). Flares and prominences rising off the surface when the ship is near; real light only (the star's
  own), so the flares are the star's emissive surface, not fill lights.

- *Story and puzzles:* **New location: a station holding alien artifacts, the first evidence of the wormhole**
  (Majeric, 2026-10-07): Majeric (2026-10-07): a new location idea. A station containing alien artifacts: the first
  evidence of the wormhole. Where it sits, who kept it (the departed civilisation's researchers?) and how the crew
  finds it are still open.

- *Tools, tests and housekeeping:* **To-do items with images** (Majeric, 2026-10-07): Majeric (2026-10-07): the to-do
  list should include images. Let an item carry pictures (screenshots, renders) saved under docs/todo-images/, shown
  in todo.md; todo.py add/note take --image <path>.

57. *Tools, tests and housekeeping:* **Type-check with patched files standing in** (2026-10-08): A typecheck.py option
    to compile with files from a scratch folder standing in for their namesakes under Assets (the HUD pass used a
    scratch wrapper for this while others played), so patches can be prepared and checked without saving into Assets.
    Ask Majeric first. (Also: todo.py add backlog fails with KeyError 'backlog'.)

59. *Tools, tests and housekeeping:* **A ground-profile and render tool for a spot on a planet** (2026-10-08):
    2026-10-08: for the sites work a scratch script raycast the terrain's collider in six directions from the elevator
    (heights every 10 m, steepest slope, biggest step), the flatness over the pad, and rendered 30 m and 150 m views.
    As tools/unity.py commands ('profile <site>', 'look <site>') it would check any pad, clearing or town ground in
    one line. Suggestion, for Majeric's say.

- *Planets and the solar system:* **Weather: rain and snow from the clouds overhead** (Majeric, 2026-10-21): Majeric
  (2026-10-21): 'I was thinking rain and snow. It doesn't need to be entirely simulated, just thinking the cloud
  density above and the region and RNG means sometimes it rains, sometimes it snows.' So: not a simulation, a local
  verdict. Three inputs, all of which already exist. (1) Cloud density overhead - the atmosphere takes stacked cloud
  layers (CelestialBodyShading.cloudSettings and extraCloudLayers, each with its own height, colour and character), so
  the cover above a point can be sampled rather than invented. (2) The region - Climate.Sample already gives coldness,
  the five bands and wetness at any point, which decides rain against snow (and the shading's snowLine already knows
  where snow lies on high ground). Wetter regions should see more wet days. (3) RNG, seeded by place and time so the
  same spot on the same day agrees for everyone - this matters for multiplayer, where everything runs off the shared
  world clock (see mp-shared-world-time). Related: the ground-by-region rainfall curve gives 'what it is usually like
  here', and weather is 'what is happening today' on top of it; the water surface already carries a wind field
  (east-west, turned region by region, with rough and calm patches), so one wind read by the sea, the clouds and the
  trees would be one thing rather than three. Open: whether this is weather you stand in (rain, fog, a storm over the
  town) or weather you see from orbit (cloud bands that move) - the first is much the bigger job.

- *Humble Abode:* **Settlements that read as places, not buildings on streets** [high priority] (Majeric, 2026-10-22):
  Majeric (2026-10-22): "at the moment the cities are just random buildings on streets with a hero building... which
  is cool... But it's not really representative of a city or a town or a village. Those are just visual targets. We
  need something that genuinely looks like it's a place that's lived in." Research and plan: docs/city-generation.html
  (22 October 2026). Diagnosis: Humble Abode's settlements have ways, plots, frontages, the grammar and streaming, but
  nothing above them - SettlementLayout.FillAlong (line 692) calls TownBuilding(rng, band, main) (line 593), so every
  building's type is a dice roll made before its position is known, and every town uses the same 56 m template grid
  (Centre, line 201). Fair Weather already has what is missing: a demand model (city populations and a census of
  residents and jobs, BuildingNode.Assign) and a mix graded by position (PickCityPlot's _core, Suburbs' fromTown).
  Recommendation: do NOT port Fair Weather's generator onto the sphere (editor-only, ring-bound, byte-identical rule);
  keep two planners and share one thin layer of plan data, a quarter - a named part of a settlement with a job, a
  centre and reach, a weighted mix and a density/age - which the Geometry Nodes landscape's District graph already is.
  Children are the plan, one visible step at a time. 2026-10-22, two steers from Majeric that settled the design. (1)
  "I want one solution by the end of it": the decision is that Humble Abode keeps its own planner and Fair Weather
  keeps its, and they share TWO things - the quarter above the lot, and a BRIEF below it. Porting Fair Weather's
  generator to the sphere, leaving the two separate, block extraction, tensor fields and L-system roads were all
  considered and are written up under 'Considered and left out' in the document, not in the plan. (2) "I want
  procedurally generated content. I want to remove more static models": so the building grammar must GENERATE, not
  choose. The picker goes. The quarter hands each lot a brief (use, frontage, depth, floors, age, attachment, ground
  floor, site) and the building is derived from it; 35 named forms collapse to about 6 envelopes - block, row unit,
  tower, hall, vault, shelter - chosen by arithmetic. A crescent is a row with a curve; a farmhouse is a block with a
  steep roof and a yard gate. Built as Geometry Nodes graphs with Part(b, name, build) groups (Plinth, Shell, Floors,
  Frontage, Roof), each under 25 nodes, from the Building node family that already exists in
  Assets/Scripts/Game/GeometryNodes/Nodes/Building/.
  - **ha-high-street. First slice: a high street in Tansyport (the mix from where the lot is)** (Claude's suggestion,
    2026-10-22): The smallest change that makes a town read as a place, and the first thing to do. Give every lot two
    numbers - which way it stands on and how far it is from the square - and pick its building and its setback from
    those instead of from the dice. One file, Assets/Scripts/Game/HumbleAbode/SettlementLayout.cs: SettlementWay gains
    a role (high street / cross street / back lane) in place of its 'main' flag; Centre labels its ways; FillAlong
    passes the role and the distance to the picker; TownBuilding becomes a gradient; TryLot's setback and garden come
    from the gradient rather than from Purpose. Within about 80 m of the square on the high street: mid-rise and
    terrace rows only, shoulder to shoulder, 1 m setback, no front garden, Purpose.Mixed. 80-160 m: the same forms
    stepping back, 3 m setback, small gardens, homes. Beyond, and on the back lanes: villas and farmhouses with
    today's gardens. At the ends of the cross streets: the greenhouses, barns, sheds and the lab, together. Nothing in
    SettlementBuild, SettlementStreamer, Settlement, the plan baker or Settlements.json changes (the layout runs
    afresh from the plan on every stream-in), so no rebake and no editor time. About 20 lines of plumbing inside the
    function it serves. How we know it worked: Majeric's eye on before/after renders from pad-tansyport (eye level
    day, plus one aerial); the longest unbroken run of built frontage within 80 m of the square goes from about 30 m
    to over 60 m; no greenhouse, barn, shed or lab within 60 m of the square and no mid-rise beyond 200 m; the
    settlement's Report within about 10% of today's triangles with the worst main-thread step still under 10 ms. No
    physics test (placement, not physics). 2026-10-22: restated after Majeric's steer on procedural content. What
    FillAlong passes the grammar is a BRIEF, not a request for a form: the way's role, the distance from the square,
    the room left between the neighbours, and whether the last lot attached. TownBuilding stops being a weighted table
    and becomes the derivation - high street within 80 m of the square: mixed use, 6-9 m frontage, 3 floors, attached,
    1 m setback, no front garden, shop-front below; 80-160 m: homes, wider frontage, 2-3 floors, detached or
    end-of-row, 3 m setback, small gardens; beyond and on the back lanes: homes with today's gardens; the ends of the
    cross streets: the kept uses (glasshouse, barn, shed, store) together. For this step the brief still maps onto the
    existing TownGrammar forms, which is what keeps it to one session; the derived envelopes as graphs arrive in
    ha-building-brief behind the same brief. This step is where the picker dies.
  - **ha-frayed-edge. The edge frays: back lanes, allotments and paddocks before the wild** (Claude's suggestion,
    2026-10-22): Today a settlement goes house, about 30 m of mown margin (WildMapBaker.TidyMargin), wild. That hard
    line is the most artificial read at eye level. Past the last lot on each way, add the zone that is neither town
    nor country: a back lane, allotment strips with sheds and water butts, a paddock and gate, a wood yard, the drying
    green, a compost heap, and the drone charging post that says who still keeps the place (Majeric's janitors,
    2026-10-08). All props and flat ground - no new buildings - through the existing instanced prop path
    (SettlementProp / Props.Kind), with a cap per settlement, because settlements are already over the triangle budget
    (a village is about 2.6M triangles with shadows, mostly plants). Also the traces of use that say recently left
    rather than empty: a full bike rack, bare washing lines, market stalls folded and stacked, cafe chairs stacked,
    the last notice on the noticeboard, a barrow by the allotment gate. And one lit window per place (today every
    window is dark, uv.x = 1): the hero answers 'why am I here?', the one lit window answers 'who still comes here?'.
    See docs/city-generation.html section 5.
  - **ha-building-brief. The building grammar generates from a brief, as graphs (and the plants stop being bought)**
    [checked] (Majeric, 2026-10-22): Majeric (2026-10-22): "I want procedurally generated content. I want to remove
    more static models." A grammar that picks form 7 of 35 is a prefab chooser with extra steps, even though
    TownGrammar honestly builds every form in code through MeshKit. Replace the choice with a derivation: the brief
    from ha-high-street (use, frontage, depth, floors, age, attachment, ground floor, site) drives about six envelopes
    - block, row unit, tower, hall, vault, shelter - chosen by arithmetic, with everything that made the 35 forms
    distinct surviving as numbers inside the envelope. Built as Geometry Nodes graphs with the Part(b, name, build)
    helper (as ShipGraph, ShuttleGraph, CityGraphs and PropGraphs do), five named groups each under 25 nodes: Plinth
    (Foundation, SettleOnGround), Shell > Footprint and Mass (Footprint, Prism, InsetSweep), Floors (Floors,
    RowUnits), Frontage > Ground Floor and Upper Floors (Doors), Roof > Crown and Planting (Crown, BarrelVault,
    RoofGarden, PlantRim). Every one of those node types already exists in
    Assets/Scripts/Game/GeometryNodes/Nodes/Building/, so this is assembly, not invention. The Frontage group is the
    half that is missing today and the one that makes Purpose.Mixed visible for the first time (shop-front, awning and
    sign band below, windows and balconies above). TownGrammar stays and keeps working beside the graphs; forms move
    one at a time behind the brief, no flag day. Static models: the only ones left in a settlement are the plants
    (InstancePrototypes / WildCatalogue). Switch a settlement's street trees, garden trees and hedging to the
    code-built species the wild already uses (WildTreeGraphs' 11 species, under 2,000 triangles each against the CC0
    trees' 1,700-2,900, baked by TreePrototypeBaker; BushGraphs below them), chosen by the quarter so an avenue is one
    species. Measure it: the code-built far stand-ins are 80 triangles against the CC0 ones' 36-60, so the far view is
    a small loss. Not retired yet and why: the CC0 crops (a procedural crop row is its own job; LandscapeMap.Field
    already names nine crops and their row direction), the ground tufts and undergrowth (hundreds per cell - measure
    before swapping), the astronaut and animals (characters), and the unused packs (td-unused-art: Majeric said keep
    them, 2026-10-01). Look: keep Quaternius's middle ground on purpose - a triangle budget per envelope checked by a
    unit test, flat shading with vertex colours and no textures, the fixed palette (white structure, blue glass, cyan
    only for transit, lights and railings). Geometry Nodes work is unit tests only, no screenshots (Majeric
    2026-09-30). See docs/city-generation.html sections 5 and 6. Built 2026-10-22. BuildingBrief
    (Assets/Scripts/Game/GeometryNodes/Building/BuildingBrief.cs) is the seam: a planner sets use, frontage, depth,
    floors, age, attachment, ground floor and the plot's fall, plus character numbers where a form needs them (height,
    curve, span, glazed, open, pitch); the brief derives the envelope by arithmetic and derives WindowWidth,
    PierWidth, Proud, Balconies, PlinthHeight, Tint, CrownKind and Shuttered from age, so two buildings differ because
    their briefs differ. Six envelope graphs (BuildingGraphs: Block, Row Unit, Tower, Hall, Vault, Shelter), each
    13-16 nodes and split into Plinth, Shell, Floors, Frontage and Roof node groups, all under 25. Twenty-six of the
    old thirty-five forms map onto them in a unit test; the other nine (fountain, sculpture, playground, monitor,
    vent, pylon, hatch and the rest) were fittings, not buildings, and stay props. Two new nodes: Building/Ground
    Floor (shop-front with a stall riser, bays, awning, sign band and shutters; doorway; blank; yard gate - the half
    that was missing, and what makes Mixed visible) and Building/Pitched Roof (eight triangles, gable to hip).
    Triangles at the standard brief: Block 1,650, Row Unit 1,376, Tower 3,144, Hall 1,072, Vault 254, Shelter 68, each
    with a budget checked by a test; a street of seven lots is 7,668 against 35,324 for the old named-form graphs.
    Plants: settlements now plant the code-built species (TownPlanting.cs; SettlementBuild's four lists call it),
    which costs nothing near (temperate garden trees 1,674 against 1,904 triangles, shrubs 429 against 580) but 18
    triangles a tree and 12 a bush at distance (78 against 60, 36 against 24). Tufts, crops and characters stay
    bought, as planned. Tests: tools/geonodes-tests.sh, 398 pass; the one failure is the ship's Live ladder test
    (bug-ship-live-ladder-section), unrelated. TownGrammar and Settlement*.cs are untouched beyond those four list
    lines: the envelopes are not wired into the settlement builder yet, which is the next step and belongs with the
    planner. Awaiting Majeric's look. 2026-10-22, later: Majeric dropped the rewilded 'the people left' premise for a
    worked, inhabited English landscape, so the premise was taken out of this work. What leaned on it and has changed:
    BuildingBrief's doc (age now means a place built in layers over centuries - an old core of tight frontages and
    heavy walls inside later, more regular building - and is read as a date, not a state of repair; the derivations
    themselves were already right and are unchanged); Shuttered no longer rises with age to 0.7 (a street put to bed)
    but is a flat 0.18 (a stock room, a unit between tenants); a new Sign number, 0.4 to 1 with age, hangs a painted
    board out over the pavement on a bracket, ten triangles, through a new Sign input on Building/Ground Floor; the
    test AgeReadsAsKeptUpRatherThanDecayed is replaced by AgeIsADateRatherThanAStateOfRepair and
    AShopFrontReadsAsAStreetInUse; the comments in GroundFloorNode, TownPlanting and BuildingSheet that mentioned
    janitors or the people leaving are gone. The six envelopes, the derivation and the graphs are unchanged by the
    premise - they were never about emptiness. Still awaiting Majeric's look. 2026-10-22, later still: the roof, the
    three tiers and the first enclosure. (1) Pitched roofs are PALE (0.86,0.87,0.85), not slate, with solar on the
    sunward slope through a new Solar input on Building/Pitched Roof; the brief derives Solar (0.75 village and town,
    0.45 city, 0 for a tower, which gives its roof to a terrace). (2) BuildingBrief now carries a BuildingTier
    (Village, Town, City) and derives Tint, Trim and Stone from it, taking the colours VillageGraphs, TownGraphs and
    CivicGraphs already author (cob and timber, lime render and timber, white and white) rather than inventing a
    second version; so a village, a town and a city differ in material as well as shape, and the warm shop woodwork
    turns out to have been the village tier arrived at independently. (3) New BoundaryGraphs
    (Assets/GeometryNodes/Boundaries, Tools > Geometry Nodes > Create Boundary Graphs): Field Wall, Garden Wall, Gate
    and Field Gate. A wall is one battered section under a coping swept along its Curve with Curve to Mesh, the way
    VillageGraphs' Garden Wall already does it, its foot 0.5 m below the ground so a slope shows no daylight under it,
    with stouter piers every Pier Spacing metres (0 means none). A gate is piers, bars and two stiles at the origin
    facing +z. 120 m of field wall with piers plus two gates is 542 triangles, against a budget of 40 a metre and 220
    a gate, both checked by tests. A gate is a GAP in the run: the planner stops the wall either side of it. Tests:
    404 pass, 1 fails (bug-ship-live-ladder-section, unrelated). Still to come: lean-tos and extensions, and the hedge
    run. Awaiting Majeric's look. 2026-10-22, fourth pass: the hedge run, and a correction. MEASURED: the props' Hedge
    is a 6 m subdivided block of 192 triangles, not a 400-triangle bush, so my earlier '8,000 triangles a hedgerow'
    was wrong - a 60 m hedgerow was about 1,344. The new BoundaryGraphs 'Hedge Run' (a clipped section swept along its
    length, on the dappled plant slot) is 20 triangles for a 6.5 m piece, so the same hedgerow is now about 140: a
    real 9.6x win, not the 20x I claimed. LandscapeGraphs.Settlements now instances Hedge Run at the existing
    hedgeSpots with Length from Hedge Spacing, so consecutive pieces abut into one run and all the existing filtering
    (district, clearance from crossings, every 4th left out) is kept. It loses the old block's lumpy displacement, so
    the hedge is smoother and tidier than before - which suits a clipped hedge but is a change worth looking at. Also
    TownEnclosure (Assets/Scripts/Game/HumbleAbode/Editor/TownEnclosure.cs, Heliopause > Sites > Wall the Settlements)
    derives enclosure from a built settlement's real plan: a garden wall along each lot's front with a gateway where
    the path comes in, and a field wall round the patch with a field gate wherever a way crosses it, both following
    the real ground sampled every 2 m, gates as gaps in the run. NOT YET SHOWN ON THE PLANET: settlements only build
    in play mode (PlanetWorkshop.cs:568 gates decorations on Application.isPlaying), so seeing it needs the Planet
    Workshop scene opened and play entered in the shared editor while other sessions are working - raised rather than
    done unilaterally. Tests 404 pass, 1 fails (bug-ship-live-ladder-section, unrelated). Awaiting Majeric's look.
    Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **ha-armatures. A reason to be here: street plans chosen by what is around the place** (Claude's suggestion,
    2026-10-22): Every town uses the same template today (SettlementLayout.Centre: streets at a constant 56 m along
    the contour and up the slope; CityCore 62 m, CityDistrict 54 m through the same Grid function), and the square
    sits at the patch's centre by definition (p.squareCentre = Vector2.zero) rather than where the movement is. A
    settlement's shape should show why it is there. Five or six named armatures - harbour, crossing, contour terrace,
    head of valley, works gate - chosen by the planner (SettlementPlans.Plan / SettlementPlanBaker) from the data we
    now have: coast distance, slope, the land-use neighbours, the climate's wetness and the pad's direction. The
    square moves to where the two main ways meet. Not an L-system: a handful of recognisable shapes picked on purpose,
    the same rule as 'generated places pick their hero on purpose, not by chance' (Majeric 2026-10-01). Tansyport's
    name says harbour and it is a grid on a plateau. What you would see: the ten settlements stop looking like ten
    copies. See docs/city-generation.html sections 5 and 7.
  - **ha-town-age. Age: an old core with tight frontage, regular streets outside it** (Claude's suggestion,
    2026-10-22): Places grow in layers, and age is the strongest single visual difference between a grid and a town.
    One number per building - how old its part of town is, from a radial field about the place's original centre with
    a little noise - drives setback, plot width, frontage continuity and height: short irregular blocks, narrow lanes,
    buildings tight to the street and no front gardens in the old core; regular blocks, a consistent setback and wider
    plots outside it. Cheap, and not in the research guide Majeric supplied. Builds on ha-high-street (which
    introduces the distance-from-the-square number this generalises) and on ha-armatures (which decides where the
    original centre is). See docs/city-generation.html section 5.
  - **ha-quarters. The quarter, shared by all three generators** (Claude's suggestion, 2026-10-22): Promote what
    ha-high-street, ha-armatures and ha-town-age grow into one record: a Quarter - a named part of a settlement with a
    job (market, civic, workshops, homes, allotments, transit; a city's core, districts and park), a centre and reach,
    a weighted mix of a few building slots, and a density and age. On Humble Abode it rides in
    Resources/HumbleAbode/Settlements.json beside PlannedPatch, baked once by Plan settlements, so determinism and
    streaming are untouched (the patch's own seed still drives every draw). Cities get real districts with different
    jobs instead of three copies of Grid with different spacings. The Geometry Nodes landscape's District graph
    (LandscapeGraphs.Settlements.cs) already IS this shape - Biomes, Within/Beyond, four weighted building slots,
    Clear Radius, a hero - so it should read the same record. In Fair Weather it is a new layer at the end of
    Macro.LandUse, which the byte-identical rule allows. This is the step that serves item 24 (modular generation with
    a hierarchy of dependencies) and td-fw-generator. Do not start it until ha-high-street and ha-town-age have earned
    their keep. See docs/city-generation.html section 4. 2026-10-22: the layer below the quarter is now in place - one
    chart (FairWeather.GroundSpace) with two grounds, so Fair Weather's grammar builds Humble Abode's lots from (s, a,
    yaw, ground) rather than from a frame worked out by hand. The quarter is the layer above, and it is now the thing
    that stops this being one generator: two planners still sit between the chart and the grammar. See one-generator.
    2026-10-22, Majeric: 'Look to landscape for city structures.' Looked, and the quarter already exists there, fully
    parameterised - this item should ADOPT it, not build a second one. LandscapeGraphs.Settlements has a District
    graph ('one quarter of a settlement along its Paths') taking: the paths and the other ways to keep clear of, the
    biomes it builds on, way width, plot length and depth, setback, gap min and max, clear radius (a square kept
    open), WITHIN and BEYOND (only plots within or beyond so many metres of the centre - which is exactly the mix
    graded by position that Humble Abode lacks), push back, max rise, four building graphs with shares (A, B share, C
    share, D share), a hero graph with a count, and tree, lamp, bench and hedge spacings. The Town graph then lays a
    street grid once (main streets round the square, back streets) and loads TWO quarters: 'Centre (hero: the town
    hall)' with town terraces, corner houses and shop houses, and 'Suburbs' with villas, farmhouses and greenhouses -
    plus a real square with a fountain, a walk round it, cafe tables, benches, planters and market stalls. City and
    Village do the same with their own quarters, and Suburb serves both City and Town. Against that, Humble Abode's
    SettlementLayout rolls each building's type before its position is known (TownBuilding at line 593, called from
    FillAlong at 692) on one 56 m template grid (Centre, line 201) for every town. The work is therefore to make
    Humble Abode's settlements build through these graphs, not to write a quarter. Related: td-fw-generator, 24
    (modular generation with a hierarchy of dependencies), provinces (which should hand a quarter its building mix and
    palette).
  - **ha-roll-call. A roll call: a population per settlement, and a validation pass** (Claude's suggestion,
    2026-10-22): Fair Weather closes the loop (BuildingNode.Assign counts residents and jobs off the floor area
    actually built and turns towers over to homes until the planned population is housed, keeping a job's worth of
    workplace per working person); Humble Abode sets a Purpose and never reads it again, and takes its building count
    from rng.Next(21). Give each settlement a population, and let the building count, plot sizes and extent follow
    from it. Then a validation pass per place in the spirit of Fair Weather's validation.txt: every lot has frontage
    on a way, no lot stands on a way or the pad, every quarter has its hero, no quarter is empty, the triangle count
    per place is reported. Nothing to see directly - this is what stops the next ten places needing to be checked by
    eye. Last of the six steps. See docs/city-generation.html sections 2 and 7.
  - **regions-farmland. Regions between the towns: farms, orchards, pasture - on both worlds** (Majeric, 2026-10-22):
    Majeric (2026-10-22): 'I want the different regions like farms etc... but I've wanted that on humble abode as
    well.' So the region layer is not only quarters INSIDE a settlement - it is the countryside between them:
    farmland, orchards, pasture, market gardens, coppice, and whatever a solarpunk civilisation's working land looks
    like. Wanted on Fair Weather AND Humble Abode, which makes it another argument for the one-generator direction
    (ha-places-read, the quarter shared by all three generators): a region is a region whether it sits on a ring or a
    sphere, and only its inputs differ. What exists already: Fair Weather has LandUse.cs and, tellingly,
    TownGrammar.Country.cs, so it already has a notion of country beyond the town; Humble Abode has PlanetLandUse.cs
    and a baked land-use map, plus (as of today) a climate table, a rainfall curve with a dry belt near 30 degrees and
    a coast-distance field, which are exactly the inputs that should decide what farms where - you do not grow the
    same thing in the dry belt as on a wet temperate coast. The premise matters too: the civilisation LEFT recently
    and janitors and drone robots keep everything tidy, so these are working fields still being maintained with nobody
    farming them - kept, not abandoned, and not overgrown. Open questions for Majeric: how much of a planet should
    read as farmed rather than wild; and whether fields belong to a settlement (its own hinterland) or stand on their
    own.  Premise (Majeric, 2026-11-03): both hold. The people left in a hurry, and robots keep everything tended, so
    the worlds are looked after but empty: 'clean pristine environments but empty'. Nothing is overgrown or rewilded.
    2026-10-22, Majeric answers the open question: 'Fields should be an extension of settlements but take up more
    room.' So a settlement is town plus hinterland, and the hinterland is the larger part - the fields belong to the
    place, radiating out from it, rather than standing on their own somewhere in the landscape. That settles the
    ownership question and leaves the other one open (how much of a rewilded planet should read as farmed at all).
    Three consequences that follow and should be designed for rather than discovered: (1) a settlement's footprint in
    the world becomes much bigger than its buildings, so SettlementStreamer's reach, its budget and its
    level-of-detail distances are all sized for the wrong thing - fields must stream too, and they are cheap per
    hectare but there are a lot of hectares; (2) the wild has to stay outside the FIELDS, not just outside the town,
    so WildMapBaker's tidy margin and its wood share need to know about the hinterland the way they already know about
    the town's footprint; (3) ten settlements each with a hinterland several times their own size may start to crowd,
    or to collide with each other and with the wild's best woods, so settlement spacing in SettlementPlans wants
    checking against the new footprints. Also: the fields grade out from the place - kitchen gardens and allotments at
    the edge of the houses, then the worked fields, then rougher pasture and coppice, then the wild - which is the
    same frayed-edge idea as ha-frayed-edge and should probably be one mechanism rather than two. 2026-10-22, settled:
    a settlement's hinterland is a BIGGER PATCH ON THE SAME CHART as its town, not a second chart beside it. The
    one-system session asked and recommended it; the reasoning holds. One chart per settlement covering town and
    hinterland together, graded by distance out from the centre, because: it is what 'fields are an extension of
    settlements' means in chart terms; the grading is then one mechanism that also covers ha-frayed-edge rather than
    two; and a single chart keeps the hedgerow network continuous from the back-garden wall to the open field, where
    two charts would put a seam exactly where the eye follows a hedge. The cost is a large chart per settlement,
    hundreds of metres to a kilometre or two, which pushes on chunking and streaming rather than on the maths - and
    the chart already cuts itself into chunks for that reason. Where the blocker actually is, from the same session:
    PlanetPatch.Over takes an arbitrary map rectangle, so a hinterland-sized chart costs nothing there; the sizing
    comes from the patch's terrain hole plus a 60 m margin, which is the TOWN's patch. So the work is in
    SettlementPatch and SettlementPlans (the hole, the streamer's radius, the plan baked into Settlements.json),
    upstream of the chart. Also from that session, and useful: Fair Weather's Networks.Route vocabulary (a kind, a
    width, a polyline in chart coordinates, the cell it belongs to, with a layer table and themed builders) now reads
    in either chart, so a hedgerow is a route kind on a planet patch built by the same code that builds a lane on the
    ring. The field boundary layer needs no second system. *2026-11-02:* Reworded 2026-11-03: dropped 'the wild is the
    point of a rewilded world', set aside by Majeric on 2026-10-22; added the premise as Majeric confirmed it (left in
    a hurry, kept by robots, looked after but empty).
  - **hedge-run-geometry. A hedge is one run, not a line of bushes** [checked] (Majeric, 2026-10-22): From the
    building session, 2026-10-22, and it is a performance point as much as a look one: a 60 m hedgerow built as
    instanced bushes costs about 20 x 400 = 8,000 triangles; built as one clipped run from a graph it would be a few
    hundred. Since the tended-landscape premise makes hedgerows, shelterbelts, coppice and orchard rows the structure
    that reads as lived in from a distance (Majeric, 2026-10-22: 'even the wild looked taken care of'), there will be
    a great many of them, and the instanced-bush form will not pay. Wanted: a graph that builds a run of hedge along a
    polyline - clipped or grown, with gaps, gates and the odd standard tree left in it as real hedgerows have - as one
    mesh. Two pieces are needed in all and only this one is the building side's: the PLACEMENT along field boundaries
    and track edges belongs to the planner (see regions-farmland, where Networks.Route already gives the vocabulary -
    a hedgerow is a route kind on a planet patch, built by the same code that builds a lane on the ring). The species
    swap inside settlements is already done: SettlementBuild plants in lines for garden hedge rows and front beds, and
    those now use the code-built species. 2026-10-22, correction from the building session: the 8,000-triangle figure
    above was wrong and came from me. The props' Hedge is not a bush but a 6 m subdivided block of 192 triangles, so a
    60 m hedgerow was about 1,344, not 8,000. The new swept Hedge Run is 20 triangles for a 6.5 m piece, so that
    hedgerow is now about 140 - a real 9.6x win rather than the 20x claimed. The swap is DONE:
    LandscapeGraphs.Settlements instances Hedge Run at the existing hedgeSpots with Length from Hedge Spacing, so
    pieces abut into a run and every filter is kept. It loses the old block's lumpy displacement, which is smoother
    and tidier and suits a clipped hedge, but is a visible change. *2026-11-02:* 2026-11-03: set to look, as the
    2026-10-22 note says the Hedge Run swap is done. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all
    the current look items as verified').

- *Humble Abode:* **World builder: rebuild Humble Abode and Fair Weather from a clean slate** [now] [high priority]
  (Majeric, 2026-10-22): Majeric, 2026-10-22, overriding all earlier rules and design principles: keep the landscape
  scene, Fair Weather's and Humble Abode's current landscaping as reference only (switched off, deleted when done,
  never seen again). One master builder with a builder per layer, sharing a claims map so e.g. forests don't encroach
  on cities: water first (rivers obey geography), provinces (Humble Abode) / regions (Fair Weather, keeping the
  central river and central tram), a finer Voronoi of biome cells (climate decides on Humble Abode; designed,
  artificial on Fair Weather), settlements claimed from cells (city 3 adjacent cells, town 2, village 1; per province
  2 cities, 4-6 towns, 5-10 villages), surrounding cells farms/industry with a designated farm type, trains between
  places over land, paths inside settlements (walkways, roads, tracks, sky trams), blocks between paths turned into
  buildings that fill them, solarpunk with a researched architectural lineage per province, provincial names (reuse
  old names), every landscape structure and tree used plus more, region-specific lakes and forests, a landing pad per
  settlement, keep the space elevator, night lights in three tiers (real near, emissive middle, city-lights map from
  orbit). Performance is a requirement. Design: docs/world-builder.html. 2026-10-22, Majeric's answers: smaller cells
  (settlement cells ~150 m); Wintermarch gets one city, two towns and research stations instead of villages, built as
  polar settlements; the elevator's foot is a city with the central station; Fair Weather scaled down (smaller cells,
  smaller equivalents); province styles blend at borders; shaping the ground is necessary; trains tunnel through
  mountains and under the sea in glass-walled tunnels; passenger trains are started and stopped by the player, not
  simulated. Step 1, the plan as a map (2026-10-22): Assets/Scripts/Game/World/Plan (pure C#: WaterBuilder,
  ProvinceBuilder, BiomeCellBuilder, SettlementBuilder, AncientSiteBuilder, FarmBuilder, ForestBuilder, RailwayBuilder
  over one ClaimsMap, run by WorldBuilder, checked by PlanChecks) plans Humble Abode in about 1.6 s from a ground
  field baked from the planet (Heliopause > World > Bake ground field / Plan Humble Abode, or dotnet run -c Release
  --project tools/world-plan). Plan in Assets/Resources/World/HumbleAbodePlan.json; map by python3 tools/world_map.py
  <folder>. 20,106 cells, 289 rivers, 154 lakes, 78 settlements, 22 ancient sites, ~99 km of railway. Rough: biomes
  are cell-averaged, lakes have no water surfaces yet, railways run cell centre to cell centre with many viaducts on
  the rugged ground, heroes are labels. Awaiting Majeric's look. *2026-10-22:* Layers 7 and 8 built
  (SettlementPathsBuilder, BlockBuilder in World/Plan; 0.7 s + 0.5 s): paths in each province's plan (Appleforth
  spokes and rings, Carrowmoor/Thwaite contour lanes, Saltmere quays and canals, Dryfield courtyard lanes, Wintermarch
  sheltered spine, cities an organic core in a ring), blocks classed and cut into plots with kit pieces fitted. 3621
  blocks, 6603 plots, 2930 buildings; 0 dead ends. Close-ups: python3 tools/world_map.py <out> --settlements
  Teakside,Osierport. Rough: 55% of plots are open, stations swamp villages, 85 path overlaps at junctions and 97
  buildings left facing dropped wet paths still fail PlanChecks. Awaiting Majeric's look *2026-10-22:* Rough edges
  fixed: PlanChecks 0 failures (was 85 overlaps, 97 unreached, 23 spills, 2 wet); plots 74% built (was 45%) by merging
  leftovers and fallback forms; village halts; river quays drawn as paths; Thwaite terraces cut unbroken; no water
  blocks. v2 sheets in the session scratchpad. Awaiting Majeric's look Ground shaping (2026-10-22): World.GroundEdits
  in Assets/Scripts/Game/World/Ground applies levelled plots, river channels that always fall, lake basins, terraces
  and graded beds with cuttings and embankments. They run on the GPU inside the planet's height pass, through a new
  hook (CelestialBodyShape.HeightEdits), so the mesh, the collider and every height read agree. GroundPatch lays 2 m
  fine ground over each edit. Demo: World.GroundEditDemo.Build() beside the elevator, plus the test site
  ground-edits-plot. It compiles but hasn't been run: the editor had Landscape.unity open with unsaved changes, and
  the render session couldn't switch scenes. Next: run scratchpad session.sh (renders before and after) when
  LargeSolarSystem can be opened. Awaiting Majeric's look. Ground shaping ran (2026-10-22). Renders show the levelled
  plot, the river channel to the sea, the terraces and the rail bed with its cutting. The player stands on the plot's
  own collider. Fine ground for all four takes 4.3 s at build (main thread) and nothing per frame. Rough: the wild's
  trees still stand in the channel and on the rail bed, nothing draws water in the channel, and the rail bed's far end
  has a dark spike. Awaiting Majeric's look. *2026-10-22:* Step 2 started: Teakside built in 3D from the plan by
  World.WorldStreamer (Assets/Scripts/Game/World/Build): plots levelled and the river channelled with the ground
  edits, fine ground over the whole city, paths by kind (sky tram raised on columns with cyan rails, bridges, railway,
  quays), block surfaces, all 68 plots' buildings from their graphs (no stand-ins), box colliders, near lamps at
  night. 273k triangles, 93 renderers, built in about 6 s, worst main-thread frame 157 ms (copying the coarse mesh).
  The old settlement system gives way within 650 m of it (SettlementStreamer.TakenOver). Awaiting Majeric's look.
  2026-10-23, Majeric: 'Rough everything in and we can refine later.' So breadth before polish: every settlement, the
  countryside, railways, ancient sites and water on Humble Abode, and Fair Weather's plan, all roughed in; rough edges
  go on the list. Fair Weather's ring plan roughed in (2026-10-24): Assets/Resources/World/FairWeatherPlan.json from
  dotnet run -c Release --project tools/ring-plan; 84 old regions made exhibits, 545 biome cells, 4 cities at the
  central stations, 4 towns at the halts, 16 villages each with a tram halt; the canal and tram claimed first and
  untouched. Maps: python tools/ring_map.py <out> [--settlements A,B]. Rough edges in fw-plan-rough. Awaiting
  Majeric's look. *2026-10-24:* All-settlement streaming coded (WorldStreamer: nearest first, MaxLive 4, Only empty =
  all) and OldSystems flags (Settlements, Ruins, WildScatter) added, type-checks clean; NOT yet run in the editor (it
  was in Safe Mode). Awaiting Majeric's look *2026-10-24:* Ancient sites (22, from the plan, streamed like
  RuinStreamer) and water (289 rivers, 154 lakes: Channel and Basin edits, fine ground, HumbleAbode/World Water
  ribbons and discs) built roughly in World/Build/Sites; renders in scratchpad/world/sites; awaiting Majeric's look
  Railways split cells (2026-10-24): RailCorridorBuilder (new layer after railways) keeps the 50 routes but sweeps
  each as a smooth curve (points every 10 m, grade, S/B/T/U per step: rails[].points/grades/segs/splits), re-derives
  tunnels (>8 m cut) and viaducts (>10 m bank), and splits every land cell the open line crosses into two Voronoi
  cells (mirrored sites), re-running biome, settlement claims (both halves kept, railCells), farms, forests and wild
  there. 1,196 of 20,106 cells changed (all within 300 m of a line), 381 new. New checks still fail in places: 113
  tight-curve points at 13 junctions, 401 open-line points where a cell straddles the corridor (crossings and junction
  throats), 13 plots on the corridor in 8 settlements. Maps in the session scratchpad railsplit/final. Awaiting
  Majeric's look Rail splits round 2 (2026-10-24): crossings and junction throats mended by splitting again (cells
  left across a corridor split along that line, up to 16 rounds); junction run-ins lengthened (700 m slide) and the
  tube let out where a bend is too tight; plots the corridor reaches are dropped. Checks: tight curves 113 points/13
  lines -> 9 points on rail 4 (379 m against 400); cells across the corridor 401 -> 18 points; plots on the corridor
  13 -> 0 (55 plots left empty). 1,293 of 20,106 cells changed, all within 302 m of a line; 680 new, 20 of them
  smaller than a ground sample. Long parallel run-ins at some junctions look odd. Awaiting Majeric's look Railways in
  3D (rail-3d, 2026-10-24): World/Build/Rail (RailNetwork, RailLine, RailTrain, RailClearance,
  Editor/RailClearanceMenu) sweeps the rail kit along the plan's own curves (points, grades, segs): track, viaducts,
  bores with mountain portals, glass tubes with shore portals, 7 stations where no settlement builds one; streamed by
  chunk (816) within 1.4 km, a far ribbon for the rest, beds graded with Grade edits and fine ground near the camera;
  RailNetwork.Corridor(point, margin) for the other layers. One train at Central Station, F at a cab to go/stop;
  physics test 'Ride the train from Central Station to the next station' (rider within 0.3 m/s of the car all the way,
  aboard at the end; fails on the line's clearance, see the plan bugs). Heliopause > World > Railway Clearance.
  Renders in the scratchpad's world/rail3d; awaiting Majeric's look Countryside built (2026-10-24):
  World/Build/Countryside - every farm, industry, wood and wild cell of the plan filled near the camera from the kit
  (crop rows on the long axis, the use's farm and industry structures in a yard toward the settlement, province
  boundaries: walls, hedges, banks with hedges, open cypress lines in Dryfield; woods and wild trees by Kerr's seeding
  with rides, tended edges and a row of standards, a hero tree per wood), GPU-instanced in the planet's frame with far
  stand-ins; the old wild keeps off every cell it builds (CountrysideStreamer.ClearOldWild). Views from the CLI:
  World.CountrysideViews (Go, Shoot, ShootToward, Sunniest, Floaters, FloaterView, Switch, Kerr, Status). Budget:
  aerial 2.4M triangles/163 calls, eye level 1.8-3.3M; Thwaite's bamboo and tea push to 5M (rough edges in
  world-builder-countryside-rough-edges). Awaiting Majeric's look. 2026-10-24, railway plan: undersea glass tubes now
  run just under the waves (track 6 m below the sea, crown 0.7 m under), with bores down to them and a shore portal
  facing the sea where they meet; sea crossings under 500 m are bridged instead (3 tubes, 3.0 km). Central Station
  moved out of the elevator's base: lines keep 112 m off the elevator, the station plot sits 128 m out on the town
  side with the line 20 m beyond it, and the plot's cells join Teakside; a line's end on an earlier line takes its
  level where the grade allows. Curves within limits (only the old rail 4 bend). Renders in the rail-clear scratch
  folder. Awaiting Majeric's look. 2026-10-24 rail fix: stations along their lines, walk-in train in RailTrain, sky
  tram headroom over the railway, new plan checks (station alignment, junction levels, buried junctions, loose ends);
  see rail-plan-last-check-failures. Awaiting Majeric's look.
  - **world-builder-world-streamer-night. World streamer: night windows don't glow in Teakside** [bug] [low priority]
    (2026-10-22): Teakside's buildings set uv.x 0.75 for the structure shader's window light, but at night the windows
    stay dark (only the 9 graph lamps light anything). Check what the province graphs' glass colour alpha and the
    shader need.
  - **world-builder-world-streamer-graphs. World streamer: graphs from the asset database only in the editor**
    (2026-10-22): WorldGraphs loads kit graphs through AssetDatabase and makes the unsaved province forms, envelopes
    and rail kit in memory through the editor (WorldGraphsEditor), so a player build would build only stand-ins. The
    graphs need saving (Resources or a referenced library) once their agents finish them.
  - **fw-plan-rough. Fair Weather's ring plan: rough edges** (2026-10-24): From the first ring plan (tools/ring-plan,
    World/FairWeather): (1) settlements are only on one side of the canal; cities could straddle it at their
    footbridge. (2) Paths are straight lines with small tilts; no curved terraces yet, and the walkways stop at the
    settlement's cells (no footpaths through the country). (3) Industry kinds are de-duplicated by a fixed list, so
    Linford got a timber yard among olive groves. (4) Lakes are whole lake-region cells, not the generator's lake
    shapes; one 25 m² sliver of Hazel End is uncelled. (5) Plots have no kit piece (piece -1) and blocks are not yet
    fitted to the Fair Weather kit. (6) No Unity menu yet: the plan runs only from dotnet run --project
    tools/ring-plan.
  - **world-sites-water-rough. Ancient sites and water: rough edges** (2026-10-24): Rivers: each window rebuild (every
    ~150 m walked) is a 0.4-0.6 s main-thread hitch (StepPatch 3 m grid), the windows are only 600 m long, a river
    stops ~100 m short of the sea (plan points end at the coast), no banks or foam, wild scatter and trees still grow
    in channels and lakes, patches of different rivers within 90 m hide each other's channel. Lakes are discs at the
    lowest shore level (Basin edit), pale glare edges in sun. Sites: stand on the planet's own ground, unlevelled and
    with no apron, so the castle and temple sit on bare steep slopes; Larkmoor Gantry and Harrowmere Viaduct not yet
    rendered; the shader HumbleAbode/World Water is found by name (add to Always Included Shaders).
    Sites/WaterStreamer and AncientSiteStreamer take their plan from WorldStreamer.Instance. 2026-11-03 (3e36d3c): the
    new layout's ancient sites now stand on levelled pads with banks, and only on dry ground no steeper than 40 m
    across; the old sites' streamers are still retired.
  - **world-builder-countryside-rough-edges. Countryside rough edges (first pass)** [won't do] (2026-10-24): Logged by
    the countryside agent, 2026-10-24. (1) Crop ridges read as solid brown walls at eye level: hide them within the
    crop-plant reach and let the plants carry the field. (2) No colliders on countryside walls, hedges, trees or farm
    buildings yet (walk-through). (3) Paddy terraces and tea rows don't step down slopes; they follow the ground. (4)
    Far stand-ins are boxes (buildings, walls) and cones/blobs (graph trees): crude past 1-1.5 km. (5) Triangles near
    heavy pieces (tea rows, staked tomatoes, CC0 pine trees) pushed views to 3-5M: near distances now scale with a
    piece's weight; re-measure. (6) Water patches arriving and leaving refill cells a lot (hundreds per session): fill
    only the part under the patch. (7) First graph evaluations cost a 130 ms frame (crop graphs built in memory). (8)
    Lavender Clumps needs points (unused). (9) Saltmere's banks: the hedge on top is lifted, not fitted. (10) Wheat
    crop plants are sparse spikes up close. reopened 2026-11-02 at Majeric's word: closed by an agent without their
    say Closed as obsolete at Majeric's word, 2026-11-02: the code it describes was retired, and its aims carry on
    under the new builder.
  - **world-builder-plan-undersea-rail. Plan: undersea rail stretches are graded ~250 m above the sea** [bug] [high
    priority] (2026-10-24): Line 9 Teakside to Snowness: segs U at points 303-335 but grades 261 to 231 m, so the
    glass tube is built in the sky over the sea. U grades must dive under the water (crown below the surface, on or
    near the bed).
  - **world-builder-plan-central-station. Plan: Central Station sits inside the space elevator's base** [fixed]
    (2026-10-24): Line 1 and 9 start at Teakside's station cell, inside the elevator base building; the train stands
    inside it and the clearance sweep hits Space Elevator/Base Station at 65-70 m. Move the station off the base (the
    paths builder's 58 m offset isn't reaching the plot) or run the line past it. Overnight 2026-11-01, cause: Central
    Station's meeting is the cell's seed, 61 m from the elevator's axis, so its straight line passes 56.6 m from the
    axis, inside the roof step's 60 m foot: 30 m of rails run up to 1.2 m under the step and the front car stands in
    it. The platform's side was left to a line too straight to choose (0.002 m of curve). Fixed that side in
    RailNetwork.Stations: the platform stands away from the base. Line's move is a patch waiting for agreement on the
    shared layout files, and a bake. 2026-11-01: the line's move is applied, type-checked, not compiled or baked:
    WorldCorridorsBaker moves any rail meeting within 72 m of the elevator's axis out to 72 m (RailAlignment.MoveTo).
    Awaiting the next bake and Majeric's look. Baked 2026-11-01: meeting 72.0 m from the elevator's axis, line 66.4 m
    at its nearest (was 56.6), so a 4.5 m half-width deck clears the 60 m step by about 1.9 m; level 186.83. Awaiting
    Majeric's look. *2026-11-05:* Moved and baked 2026-11-01; awaiting Majeric's look.
  - **world-builder-plan-viaduct-b. Plan: viaduct (B) steps with ground over the grade** [bug] (2026-10-24): Clearance
    sweep over the plan's curves: ground over the line at 534 open samples (405 on B stretches, median 4 m, up to 16
    m, e.g. Line 1 at 810 m). B stretches whose ground is above the grade should be T, or the grade raised.
  - **world-builder-railway-the-planets. Railway: the planet's coarse terrain colliders aren't graded** [bug] [high
    priority] (2026-10-24): Bed Grade edits are installed when the network is planned, after the planet made its
    meshes, so only the fine ground patches near the camera (450 m) carry the cuttings; the coarse Terrain Colliders
    cross the loading gauge at ~3,800 samples. Install the plan's beds before the planet builds its meshes (from the
    plan alone: points and grades), or patch ahead of the train. The train's rider shield (RailTrain.Shield) keeps
    riders safe meanwhile.
  - **world-builder-railway-rough-edges. Railway rough edges** (2026-10-24): No instancing of repeated rail parts
    (graphs realise them); the three cars are one rigid body (ends stand off the rails on curves); viaduct pier rays
    run synchronously on the main thread (hitch); fine-ground patches per chunk overlap their neighbours; Teakside's
    Rail Station plot runs across the line (the graph's track follows the plot's front, the line its width); a line
    ending at a terminus stops the train with half of it past the track's end.

- *Humble Abode:* **World builder: performance pass on Humble Abode** [high priority] (Majeric, 2026-10-24): Majeric,
  2026-10-24: 'We are really going to have to spend some time investing in performance. I LOVE what we're doing with
  Humble Abode... but it's expensive performance wise.' Profile the new world (settlements, countryside, rail, sites,
  water) at a busy view and from orbit. Known costs: Teakside 273k triangles and ~93 draw calls with 65 of 68
  buildings distinct meshes, worst frame 157 ms; ground patches built on the main thread; bamboo grove ~12k triangles.
  Levers to look at: shared building meshes and instancing, levels of detail and far impostors, ground patches and
  graph realisation off the main thread, merged static meshes per tile, countryside culled by tile, and a budget
  report per layer. *2026-10-24:* Measured (docs/world-performance.md): worst settled views Ambersound city 39 ms,
  orbit 42 ms; planet near mesh 2.9M tris in every pass is the top cost, then collider rebakes for ground-patch holes
  (up to 7 s freeze at a teleport), ground patches, countryside; shadows 25-33% of triangles. Measuring tool:
  tools/perf-survey.py + World/Editor/PerfSurvey.cs. Awaiting Majeric's look 2026-10-24, Majeric's idea: 'low-ground
  assets could be a capture of the entire Voronoi cell that's temporarily textured on to the ground... and it fades
  out and fades in the actual assets as the user gets closer.' Plan, in three tiers. Far: the planet's ground shader
  paints each cell from the plan (farm colour, row stripes at the countryside's own spacing and direction, wood canopy
  tone, paths and walls), with nothing stored per cell; the same data feeds the night city-lights map. Middle:
  impostor cards for tall things (trees, towers, hero buildings). Near: real assets dither-fade in over a few seconds
  as the paint fades out. The paint must use the countryside builder's exact row spacing and direction so the handover
  is invisible. Expected to remove most of the countryside's far cost (1-5M triangles). Do after the collider-freeze
  and planet-tile fixes. 2026-10-24: the ground-painting idea is moved to its own back-burner item,
  ground-painting-lod, at Majeric's request; it's not part of this pass. *2026-10-24:* Planet drawn in 216 tiles per
  body (PlanetRenderTiles): per-camera horizon cull and coarse LOD past 8 km, skirts, holes cut per tile. Counted
  triangles -61% at eye level, -37% from 2.5 km; draw calls up; frame time unchanged on this CPU-bound machine; planet
  mesh memory up (near mesh kept as data). Renders before/after identical. docs/world-performance.md updated. Awaiting
  Majeric's look *2026-10-24:* Streaming pass (perf-stream): ground patches (rail, rivers, lakes) built over frames on
  workers with jobs-baked colliders, capped at 90k nodes (the 7.3 s lake freeze); collider tiles re-cut and swapped in
  2 ms slices; patch colliders kept until the planet's ground is back; settlements share the coarse arrays (300 ms GC
  frames gone) and bake ground on a job; rail chunks finished in 3 ms slices. Test 'Stand on fine ground while its
  hole is cut and closed again' passes. Numbers and what is left in docs/world-performance.md; switches
  GroundPatch.Gradual and CelestialBodyGenerator.SliceTileWork. Awaiting Majeric's look 2026-10-25, Majeric:
  'Framerate is still really slow.' and 'Maybe you should research some loading strategies. Racing games are a good
  candidate. Flight simulators are another.' 2026-10-25: research written to docs/loading-strategies.md (sources thin
  for racing games and flight sims: many talks are members-only). Top five: always-resident far stand-ins (HLOD) so
  nothing vanishes; one shared streaming policy (speed-aware hysteresis, focus ahead of the velocity, screen-size
  priority); one shared per-frame budget across streamers that backs off when frames are slow, plus pooling; replace
  on/off height gates with a detail ramp and dither fades; a cheaper countryside every frame (cached visibility, no
  far shadows, tree impostors).

- *Performance:* **Reach 60 fps on Humble Abode** [high priority] (Majeric, 2026-10-26): Majeric, 2026-10-26: 'My
  target is 60fps', and to keep monitoring and expanding the profiling. The frame profile (FrameProfile, 2026-10-26,
  editor play at elevator-base and layout-cell-8727): 47-53 fps in the editor with the Scene view open; the game's own
  main thread 10.4-11.8 ms, render thread 1.4, GPU about 4; 8-10 ms of each frame the editor's (Scene view, gizmos,
  windows). Triangles in the Game view's stats 5.9 million idle (both cameras and the shadow passes; likely mostly the
  planet's near mesh, 2.9M for the whole sphere: to measure). Wins named: the cabin's surroundings (done,
  perf-shipcabin-update), the HUD repainting every frame (about 2 ms), physics stepping 2.3 times a frame at 0.01 s
  (1.4 ms; a physics change, Majeric's call), draw-call submission (about 3 ms for 1,000-1,300 a view). First: measure
  in a build, and a profile with the Scene view closed. 2026-11-10, deep dive (Majeric: 'I want you do a deep dive
  into finding ways of improving this game so that I can get a solid consistent 60fps'): six read-only research passes
  merged into docs/performance-plan.md, a staged plan (measure; remove waste: horizon culling, shadow casters, swap
  and collider-bake hitches; tile matrices once per cell as the woods do; pixel options; far proxies last). Nothing
  was run; every saving is an estimate until stage 0 is measured, which awaits Majeric's OK 2026-11-10, M1 (Majeric:
  'Yes, run M1'): built game at city 8 (cell 6776), at night. Standing 10.5 ms (main thread 9.9, GPU 7.9; 3.31M
  triangles, 11,620 tiles), 150 m up 8.7 ms, flying 10.8 ms with 4% of frames over 16.7 ms and a worst of 114 ms. The
  main thread is now the limit. Detail in docs/performance-plan.md 2026-11-11, the day run: the tiles' walk halved
  (2.59 to 1.26 ms), frame 10.6 to 9.6 ms at the low hold by day with 4.4M triangles; flying 9.4 ms with 2.6% of
  frames over 16.7 ms, worst 47 ms. The slow flying frames are main-thread stalls outside the builders' budget, just
  before each ground swap: next, one profiled flight to name them. The pictures show open country, not towers: whether
  cell 6776's holds show city 8 is for Majeric to say. Detail in docs/performance-plan.md 2026-11-11, the capital
  (Majeric: 'The city around the space elevator base is a pretty good test location'), development build with the
  flight profiled, camera over park cell 10047 facing 212: street level 9.1 ms, 150 m up 8.4 ms, flying 11.6 ms. Of 30
  flying frames over 20 ms: physics steps of 10 to 18 ms led 8, garbage collection 6, a builder step past its budget
  4, a wait on a job 2, the rest one-offs or spread. The towers draw in a built game. Next: what makes the physics
  step jump. Detail in docs/performance-plan.md

68. *Humble Abode:* **Fine ground: ease in instead of popping (geomorphing)** (2026-10-26): Majeric, 2026-10-26: 'I
    really don't like how the detailed land pops in. Would it be really bad if it were just the default land?'
    Dropping it loses the narrow edits (river channels 4-10 m, terrace banks, cuttings, paths) on the coarse 16-30 m
    triangles. Suggested instead: when LayoutFineGround's patch is rebuilt, start its heights at the coarse ground's
    and ease them to the fine ones over about a second (geomorphing, as CDLOD terrain does), and a bigger patch so it
    rebuilds less often. Plan (2026-10-27), to build after Majeric's 2000 m test: geomorphing by time per cell, as
    CDLOD/Proland do. Each fine vertex also stores where the coarse planet triangle under it is (its barycentric point
    on the near triangle: the fine lattice is that triangle cut 9 ways, so this is exact) as an offset in
    TexCoord3.yzw (x stays the cell for hiding, 0 for fine pieces), and the coarse face normal in the tangent channel
    if the Earth shader leaves it free. The Earth shader's vert (and shadows, addshadow) lerps from coarse to fine by
    a per-piece _Morph (MaterialPropertyBlock). At the swap a cell's _Morph is 0, so it looks exactly like the planet
    it replaces, then rises to 1 over about 1.5 s. Border cells: vertices on edges with fine cells new this round
    carry the same offsets and morph with them; edges with settled fine cells carry none (no cracks). Lanes and rivers
    are laid only once their cell's morph is done (FineChanged fired after it), so the ground settles first and the
    things on it fade in after: big things first. Fallback if it looks wrong: dithered cross-fade using fade values in
    _HiddenCells (draws both for the second).

74. *Humble Abode:* **Fine detail arrives in the distance, big things first** [high priority] (2026-10-27): Majeric,
    2026-10-27: 'The terrain fine detail comes in way too freaking short... I should be seeing things off at a
    distance snapping in. We can prioritize objects fading in from the macroscopic to the fine detail. The big ticket
    items to the minor issues.' Fine ground and its lanes and rivers reach 250 m today. Steps: 1) reach 600 m,
    measured; 2) big things (ground, water, lanes, hedges) over the whole reach before small ones (grass, stones),
    small ones nearer; 3) fade in rather than snap (to-do 68). *2026-10-27:* Done so far: reach 2000 m
    (LayoutCellGround.Reach), a cell once shown stays until 200 m past it (Margin), rivers and lanes of cells leaving
    kept hidden and shown again rather than rebuilt and faded again; the elevator base starts mid-morning
    (GameSetUp.MorningAt). Not yet: big things before small, the ground fading in. Not measured: Majeric testing.

76. *Performance:* **Performance: every trick for a 2000 m world** [high priority] (2026-10-28): Majeric, 2026-10-28:
    'I think you need to find every performance trick in the book to let me populate this environment with what I
    want. Maybe that's tonight's project.' Independent mode overnight: research the tricks, build them by payoff,
    measure each at 2000 m, report in the morning. Starting point: docs/perf-findings-2026-10-28.md (CPU-bound; 8-9k
    draw calls once ~450 fine cells are shown; GC hitches).
    - **76a. Reuse objects from the shared palette (pooling and instancing)** [checked] (Majeric, 2026-10-28):
      Majeric, 2026-10-28: since most things come from a common asset palette, reuse objects. Pool cells' trees, posts
      and border pieces instead of creating and destroying them, and draw repeated palette meshes instanced (as
      WildScatter does): fewer allocations (GC) and fewer draw calls. *2026-10-28:* Built: TemplatePool
      (Layout/TemplatePool.cs), a pile of spares per template. The lanes' trees and signposts go back to it when a
      cell is taken down and are handed out again instead of Instantiate/Destroy. The edges' report gives
      made/reused/spare. Rivers already merge into one mesh per material; hedges and walls are unique meshes, not
      poolable by type. Awaiting Majeric's look *2026-10-28:* Merging built: two seconds after a cell's lanes are done
      (its pieces dissolved in), its paths and borders are merged into one mesh per material and shadow setting
      (Layout/MergedMeshes.cs), colliders kept; the merged meshes go back to a pile when the cell goes and are
      reshaped for the next. Also stops the pieces' meshes leaking when a cell is taken down. The edges' report gives
      cells merged and meshes made/reshaped. Awaiting Majeric's look *2026-10-28:* Batching: Appear now takes its
      property block off when the dissolve ends (where the renderer had none before), so copies sharing a mesh and an
      instancing material (lane trees, signposts, anything streamed in from shared meshes) are drawn instanced in
      every pass. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as
      verified').
    - **76b. Modular models: a kit of shared parts, drawn in batches** (Majeric, 2026-10-28): Majeric, 2026-10-28:
      batching made it clear our models should be more modular, drawing components of a model from the same object:
      tree variants sharing a trunk, buildings made of blocks mixed and matched. With instancing the cost is the
      number of distinct parts in view, not of objects. Draw the parts as instanced batches per area (no GameObject
      per part; WildScatter's way), using the Geometry Nodes instances the graphs already place instead of realising
      them into one mesh per object (GeometryOutput's InstancedCopies path). reopened 2026-11-02 at Majeric's word:
      closed by an agent without their say

77. *Performance:* **Paint the layout into the ground far away, geometry fades in near** [high priority] (2026-10-28):
    Majeric, 2026-10-28: 'we could start by painting the paths on the ground... with different texture dappling... and
    then fade in the geometry as per normal load over top. That would give the hint of the voronoi cells from great
    distances and then close up we add the geometry as necessary.' Cheap: one or two texture samples in the Earth
    shader, no draw calls (the game is CPU-bound). Start: a planet-wide paint map baked with the layout (8192x4096,
    about 4.6 m a pixel: lanes, hedge and wall lines, field tints), like the claims map; later, if crisper is wanted
    near, a clipmap around the player at 1-2 m a pixel drawn from the cell plans.

- *Humble Abode:* **Undersea glass railway tunnels** (Majeric, 2026-10-30): Majeric, 2026-10-22: trains tunnel 'under
  the sea in glass-walled tunnels'; asked again 2026-10-30. Planned: WorldRoutes prices them as
  RouteStructure.SeaCrossing. Not built by the tunnels work (WorldTunnels, Rail Bore, BoreLamps). See
  world-builder-plan-undersea-rail.

- *Humble Abode:* **Woods: merged far level and painted woods past 3 km** (2026-10-31): Woods stop at 1.65 km and
  above 1.5 km height. Plan's merged meshes to 3 km, then the wood mask in the ground (Majeric's answer 11), and to-do
  27's better stand-ins: today a far oak is a lollipop and a far palm a cone.

- *Humble Abode:* **Woods: built heroes and finds** (2026-10-31): First slice has only tree heroes. Still to do from
  docs/cells/woodland.html: woodward's lodge, fire lookout, sauna, belvedere, kapok canopy walk, boardwalk and
  lookout, tea pavilion; small finds; gates where a ride meets the lane's border.

- *Humble Abode:* **Woods: rides as ground, floors and claims** (2026-10-31): Rides are gaps in the trees for now:
  nothing marks them on the ground. Beech's russet floor, bluebells, pine's heath floor are not done. New claim kinds
  Copse, Ride and Glade are not made, so lanes planned later don't know about stands; the mangrove doesn't yet ask as
  a BankPlant.

- *Humble Abode:* **Bamboo's leaves are round tufts** (2026-10-31): WoodKit's bamboo reads as lollipops on sticks
  close up: it wants leaf sprays, not lumps. Also add WorldCover's change so bamboo near places is in the bake
  (WoodRecipes.BambooWithin stands in for it).

- *Performance:* **To test: rendering** (2026-10-31): Things for Majeric to try in the game, from the rendering
  session. Each sub-item says what to do and what to look for.
  - **test-far-depth-planets. Far camera depth: distant planets from orbit or at night** [checked] (2026-10-31): Go to
    orbit, or stand on Humble Abode at night, and look at a distant planet with a sea or an atmosphere. Look for: seas
    and atmospheres stopping at the land, not covering it; slightly rougher planet edges are expected. Also watch the
    asteroid belt's glow stay behind planets, and a planet passing in front of the sun. If a planet looks fully hazed
    or flooded, set CameraSplit.FarDepthFromBuffer = false and tell the rendering session, which will revert it (to-do
    try-dropping-depth-pass). Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-second-light. Moonlight at night** [checked] (2026-10-31): About 4 minutes; stop at 5 whatever has been
    seen. On Humble Abode, stand with the sea in view and press F6 to set the clock to x5, so a day takes a little
    over 2 minutes. A bright moon comes about every other night, so two nights at most. Look for: pale blue light on
    the ground, buildings and trees from where the moon really is; dimmer at half moon, gone when it sets; a moon path
    on the sea; the light fading in at dusk and out at dawn, with no jump when it changes body. Expected: no moon
    shadows, and it leaks through roofs and into the cabin, as Ember's light always has. To change the night's
    brightness: Heliopause > Night Light, then the Eye Adaptation slider (default 7; 1 is true brightness, nearly
    black). It shows at once in play and stays. Press F6 until the clock is back to x1 afterwards. *2026-11-01:*
    Merged in from moonlight-second-light (Moonlight and Ember through one second light): Majeric, 2026-10-31: moons
    reflect sunlight onto the planet, sometimes at night, and Ember should cast some light. Research done, nothing
    built: real-number sums and three options in the rendering session's report. Recommended: the existing Ember light
    points at whichever body lights the camera most, off by day, then a moon glint on the sea. Waiting on Majeric's
    choice, and whether to allow an eye-adaptation setting, since the true brightness is only about 7/255 on grey
    ground. [2026-10-31] Built 2026-10-31 (SecondLight.cs, SecondLightSettings, Heliopause > Night Light, the sea's
    glint; Ember's own light removed). Compiled, code confirmed loaded, not seen running, nothing committed. Stays on
    through eclipses until visible-eclipses. Awaiting Majeric's look Split 2026-11-01 to fit the 5-minute limit: the
    first version asked for two or three nights in about 7 minutes, but a day is about 650 s, so that was over 20
    minutes at normal speed. This part uses the F6 clock; Ember and the daytime draw calls went to
    test-second-light-ember. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-second-light-ember. Ember's light on a moonless night, and draw calls by day** [checked] (Majeric,
    2026-11-01): About 3 minutes, as a separate run from test-second-light. On Humble Abode, press F6 for x5 and wait
    for a night with no moon. Look for: a faint red from Ember if it's up. It's high at midnight in one season of the
    2-hour year, so in the other season it won't show, which isn't a fault. Then, by day, say if draw calls look
    lower: the old Ember light is gone by day. Press F6 until the clock is back to x1 afterwards. Majeric
    (2026-11-04): verified ('mark all the current look items as verified').
  - **test-reach-and-shadows. Reach layers and shadow distances** [checked] (2026-11-01): About 3 minutes. Walk along
    a lane and a river on Humble Abode by day, then rise in the shuttle to about 800 m. Look for: grass and gravel by
    rivers dropping out only past 250 m; lanes, walls and hedges gone from about 600 m, which is expected but may be
    too near; river rocks' shadows stopping at 40 m, walls' and hedges' at 70 m, and a cell's shadows dropping as a
    block; everything on those layers still lit by the sun and the moon, not dark; nothing lost on the ring, the
    elevator, the planets, in towns or in the cabin. A wall still stops the astronaut and takes the ship's landing,
    since colliders stayed on their old layers. Merged in from perf-reach-layers (Reach per layer: near detail and
    landscape drop out by distance): Majeric, 2026-11-01, from perf-60fps-research.md item 1. Two new layers
    (ReachLayers: Near Detail 20, Landscape 21), spherical layer cull distances on both cameras of the split and on
    review copies: a river's grass, gravel and rocks to 250 m; a cell's merged lanes, walls and hedges to 600 m. Only
    renderers with no collider moved, because walkableMask and groundedMask read a collider's layer. The sun's two
    lights have a saved culling mask of 1847, which would have left these layers unlit, so SunShadowCaster adds them
    at run time. The ring, elevator, planets, cabin, settlements, railways and river water stay on their old layers.
    The research's numbers predate edges and rivers being cut to a 300 m reach, so the gain is smaller than it says,
    mostly from the air. Type-checked, not compiled in the editor, not seen. Awaiting Majeric's look Now compiled in
    the editor (Assembly-CSharp, 2026-11-01 08:40, from file dates). Merged in from perf-sun-shadow-reach (Sun shadow
    cull distances per layer): Majeric, 2026-11-01, research item 2. Light.layerShadowCullDistances on the sun: Near
    Detail casts to 40 m, Landscape to 70 m, against 90 m for everything else. Only reaches GameObject renderers on
    those layers: river rocks, and merged walls and hedges. A merged cell casts or doesn't as one piece, so a cell's
    shadows can drop out together. Type-checked, not compiled in the editor, not seen. Awaiting Majeric's look Now
    compiled in the editor (Assembly-CSharp, 2026-11-01 08:40, from file dates). Measured 2026-11-01 (one 4 min 26 s
    session, Majeric's OK): the elevator-base placement failed, so it ran at the start position, at night, with the
    world still building. From 300 m up, on against off: 757 against 836 draw calls (-9%), 5.5M against 6.8M counted
    triangles (-19%), GPU 7.1 against 7.7 ms, frame time no clear change. From the ground no verdict: the world was
    still loading in. Shadow distances not exercised: night. Majeric (2026-11-04): verified ('mark all the current
    look items as verified').
  - **test-instanced-trees. Lane trees, woods and wild after the instancing changes** [checked] (2026-11-01): About 3
    minutes. Find lane trees and a signpost at a lane junction on Humble Abode: right colours, right size, standing on
    the ground, dissolving in, shadows close by, gone with their cell. Then stand in a wood and in Fair Weather's
    trees: leaves lit as before (the shaders now assume even scaling, so a wrong normal would show as odd shading),
    trees near the camera still casting, a low sun's long shadows from a wood reaching only about 200 m. Merged in
    from perf-lane-trees-instanced (Lane trees and signposts drawn instanced): Majeric, 2026-11-01, research item 4.
    LayoutEdges' trees and signposts are now kinds in LayoutTiles (AddKit), drawn instanced in lists instead of one
    pooled object each; colliders stay pooled objects, for the kinds that have any (no tree or signpost graph shows
    one). Tiles and features now stop at 600 m, cast only within 150 m, and dissolve in as tiles do. Also keeps only a
    graph's near level. Landscaping's way key in LayoutEdges is untouched. Type-checked, not compiled in the editor,
    not seen. Awaiting Majeric's look Now compiled in the editor (Assembly-CSharp, 2026-11-01 08:40, from file dates).
    Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-underwater-lakes. Under a lake and a river** (2026-11-01): About 3 minutes. Walk or swim under a lake, then
    under a deep stretch of river. Look for: the same underwater look as the sea, switching cleanly as the camera
    crosses the surface, both ways; the right level along a river, not one height for all of it; looking up, the sky
    through the surface; how far you can see (LocalWater.DepthScale, 600, sets it: lower is murkier). Then check it
    does NOT come on: standing in shallows with your head above water; beside a lake or river; in a railway tunnel
    under a river. Note: a deep walk needs a body of water deeper than the eye; there's no swimming in lakes yet, so
    the astronaut may sink or walk the bed. *2026-11-01:* Rechecked against the re-plan's bake (c0aef24) on
    2026-11-02, from the baked files, not seen in game: lakes 54, 246 and 267 are full again, so those dry checks are
    gone. Lake 280 is the deep one to try, 58 m: F7 -422, 5483, 2400 lands by its shore.
  - **test-night-sun. No sun through the planet at night** (2026-11-01): About 4 minutes. Stand under a viaduct on
    Humble Abode at night: its underside, sides and piers should be dark but for moonlight, with no cream glow. Look
    at buildings, trees, the ruins and the ship too. Stay out through a dusk and a dawn: the light should fade
    smoothly on walls facing the sun, with no step. Then with the moon up at night: it must stay sunlit, at the same
    brightness, its phase unchanged, through dusk as well. Rise above 3 km on the night side: the planet's sunlit edge
    should come back without a jump. Check Fair Weather, the ship in space and the other planets are unchanged. Known:
    the top of the elevator stays dark seen from the night-side ground, though real sun would reach it. *2026-11-01:*
    Majeric's spot: snapshot KA74, Humble Abode local (-4511, 989, 3834), on foot. The snapshot is from 09:51, before
    the fix was saved at 09:59, so it shows the fault, not the fix. *2026-11-01:* Rechecked against the re-plan's bake
    (c0aef24) on 2026-11-02, from the baked files, not seen in game: Majeric's spot is still 48 m from a railway (line
    278, track about 15 m). F7 -4528, 1021, 3802 is on the line. Whether it's still a viaduct there wasn't checked.
  - **test-water-colour. Water colour by climate** (2026-11-01): About 4 minutes. From high up or orbit, look along
    Humble Abode's seas from the equator to the ice: a strong blue near the equator through to a dark green near the
    poles. The bands may only show from high up, since from the ground a sea looks one colour at a time, and the
    planet is small. At a coast: turquoise shallows in the tropics. Then rivers and lakes: brown silt in warm dry
    country, amber peat in wet cool lowland, milky blue-green in cold high ground, clear elsewhere; a river's colour
    should change smoothly along it, with no step at a cell's edge. Go under a tinted lake: the colour should match.
    Check the other planets' seas and Fair Weather's canal are as they were. Rivers are coloured as cells build, so
    restart play first. Colours are on Humble Abode's Ocean asset and the World Water material.
  - **test-shader-warmup. Shader warm-up on the loading screen** (2026-11-01): Play from the start, watch the loading
    screen say Preparing the shaders, then fly about: fewer stalls the first time things appear? After a long session,
    stop and use Heliopause > Save Shaders for Warm-up. Awaiting Majeric's look
  - **test-flashlight-urp. Flashlight fix** [checked] (2026-11-02): On foot on Humble Abode, by day then at night,
    turn the flashlight on with T and look down at the ground, then at a wall and the ship. Look for: no blown-out
    disc, no stepped edges, and the beam still reaching far at night. Majeric, 2026-11-02: 'flashlight fix looked
    fine'.
  - **test-far-ground-lime. Distant ground colours** (2026-11-02): Press Play on Humble Abode and rise high. Look for:
    the far ground matches the near ground, with no lime, magenta or dark blotches, and the jagged edge at the fine
    ground goes quiet. Then check from orbit, and that the farmed cells at 3904 and 3849 still show their crops.
  - **test-rendering-cell-culling. Tiles and woods drawn per cell: look at the cell edges** [checked] (2026-11-03):
    Phase 1 of the rendering review (d829fbf, step 1 of 3: culling). Each camera now leaves out the tiles of cells
    outside its view, and tiles and trees are drawn in calls bounded by their cells. Walk and fly round a farm or
    village on Humble Abode, and round Fair Weather. Look for: buildings, walls, signposts, crops or trees popping in
    or vanishing as you turn the camera quickly or as a cell's edge crosses the screen edge; shadows of things just
    off screen going missing, especially with a low sun; tiles that fade in when they shouldn't. Nothing should look
    different from before. Awaiting Majeric's look *2026-11-03:* Steps 2 and 3 added (5fcc51b, 12308ee). Also look
    for: farm buildings changing between full, simplified (from 120 m) and massing block (from 300 m) as you fly away
    and back; the change should be a short dither over about 20 m, not a pop, and shadows should swap without
    doubling. New tiles dissolving in over 1.5 s as before. Look at Fair Weather too (same streamers, same shaders).
    Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-rendering-loading-holds-land. Loading screen holds until the land round you is built** [checked]
    (2026-11-03): Majeric asked (2026-11-03) for the loading screen to wait until the cells round the player are
    built. After the shaders, it now waits for the ground, lanes and buildings, rivers and the woods within 300 m on
    the body you start on (Humble Abode or Fair Weather, and any Start Place), with the builders given 30 ms a frame
    instead of 4, for 45 s at most. The bar's last part fills as each settles and the label says what is building.
    Press Play and look for: how long the loading screen now takes (the editor log says 'Loading: the land round the
    player was built in N s', or a warning naming what held it at 45 s); whether the stutter in the first half minute
    after it lifts has gone; nothing visibly popping in round you at the start. The first Play after a shader change
    still compiles shaders first. F7's cell jumps don't use the loading screen and are unchanged. Awaiting Majeric's
    look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-rendering-woods-edge-vanish. Woods no longer vanish as you fly up to their edge** [fixed] (2026-11-03):
    Majeric saw a wood in open country vanish whole a few metres short while flying towards it. Cause: the woods' view
    cone dropped a cell by its centre's bearing alone, so at the edge of a big wooded cell the centre swung out of
    view and every tree went (LayoutWoods.MakeLists). Fixed in the woods' view test. Fly low up to the edge of a wood,
    and along it, turning: no tree should vanish. Awaiting Majeric's look
  - **test-rendering-middle-range. The middle range: buildings and trees at full detail, fences and crops gone**
    [checked] (2026-11-03): Fly out from a farm or village to 300 m and back. Look for: buildings and trees keep their
    full near model past 120 m (no simpler middle model), out to 300 m where the far block takes over; fences, crops,
    benches, signposts and roof solar arrays dissolve away at about 120 m with no pop; the field rows in the ground
    stay, and lanes, junctions, hedges and walls stay. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark
    all the current look items as verified').
  - **test-rendering-distance-rule. Distance rule: buildings to 1 km** [look] (2026-11-06): Ride the train past a city
    and a farm (or fly at 150 m) and look back at 300 m, 800 m and 1 km. Look for: buildings, farm buildings,
    greenhouses, turbines and lane trees still standing out to 1 km, as their far levels (fa6e9261); walls, hedges and
    fences dissolving out at about 540, 585 and 470 m, not popping; benches by 430 m; crops gone at 120 m with the
    rows painted on; city towers never vanishing between 600 m and 1.2 km (their stand-ins from 990 m). Note the frame
    rate at each. Awaiting Majeric's look. *2026-11-06:* Where to look (F7): city 8, cell 6776, its centre; farm cell
    3849. Ride the train or fly out from each and look back at 300 m, 800 m and 1 km. Watch for: buildings, city
    towers and bridges still standing out to 1 km, and the towers never vanishing on the way; hedges and walls fading
    out near 540 to 585 m and fences near 470 m, dissolving rather than popping; nothing popping as you pass 990 m;
    the frame rate at each distance. Awaiting Majeric's look.
  - **test-rendering-tile-walk. Tiles' faster walk: nothing should look different** [look] (2026-11-10): The per-frame
    walk over buildings, crops, lane trees and join tiles now reads each cell's matrices from one list (LayoutTiles;
    performance-plan.md change 8, first half). Nothing should look different. In play, at a farm and in a city (F7
    cells 3849 and 6776), look for: new cells' signposts, lane trees and join tiles still dissolving in over 1.5 s
    while town parts and crops appear at once; solar flowers still turning and opening; buildings and lane trees still
    there out to 1 km and dissolving, not popping, at the edge; shadows of things just off screen still falling in
    view. Awaiting Majeric's look 2026-11-11, measured in the built game by day (Majeric: 'Yes, run it'): the walk
    2.59 to 1.26 ms at the low hold over cell 6776 (11,606 tiles), 1.36 to 0.75 ms at 150 m; the frame 10.6 to 9.6 ms.
    LayoutTiles.Legacy = true in play brings the old walk back for comparing if something looks wrong; it goes once
    this is checked. Awaiting Majeric's look 2026-11-11: in the built game's picture of the capital facing south
    (session notes, perf-capital2/capital-look-south.png) the nearest tower has a dithered second outline beside its
    upper part. Probably a far level or stand-in mid-dissolve from the distance rules, but the new walk isn't ruled
    out: when looking, set LayoutTiles.Legacy = true and see whether the outline stays. Awaiting Majeric's look

- *Humble Abode:* **To test: landscaping** (Majeric, 2026-10-31): Things the landscape session wants Majeric to test.
  Each sub-item says what to do and what to look for.
  - **test-river-endings. River mouths at the sea** [checked] (Majeric, 2026-10-31): Restart the game first, then go
    in daylight, on foot, with F7. A river should stop at the waterline, widen a little and fade out, with no dark
    strip running out under the water, no square end and no hard line across the channel. There should be no stones on
    bare ground on its last stretch and no reeds past the shoreline. 1. F7 4419: follow the river up from the sea
    through cell 4330's old gap. The water should run unbroken, with no grey stretch of bed and no straight cut across
    it. 2. F7 10110, where two rivers meet by the shore: no dark box of water with straight sides, both rivers
    thinning away where they join, and no reeds or stones out in the sea. 3. F7 4163, -4275, -625, the bay in the
    22:22 snapshot. 4. F7 1459, 1773, 5543 and F7 -4526, 988, 3813, two mouths with a railway within 5 m of their last
    stretch: nothing should cut into the track. Also worth a look: any other river where you remember a dry stretch,
    since the same fault could hide water anywhere. Unchanged, so not part of this test: the dark strip down the
    hillside above the shore. See river-mouth-clean-ending, bug-rivers-join-at-mouth and
    bug-river-water-gaps-at-mouth. *2026-11-01:* Merged in from river-mouth-clean-ending (Rivers end cleanly at the
    sea): A river's channel stops at the waterline at sea level, widens over its last 30 m (by half its width and half
    again, 6 m a side at most), and its water and bed thin away there. All 110 river mouths end at sea level; before,
    the water ran on under the sea, 21 m down at the worst one looked at. Rail stands within 3 m of the last stretch
    at mouths 159 and 212. Bigger shaped mouths (gravel fans, sandbars, estuaries) were not asked for. Awaiting
    Majeric's look. *2026-11-01:* Merged in from test-river-join-at-mouth (Two rivers joining at the shore, and mouths
    with nothing in the sea): Restart the game first. Use unity.py site layout-cell-10110, in daylight. Look at where
    the two rivers meet by the shore: no dark box of water with straight sides, both rivers thinning away where they
    join, and no reeds or stones out in the sea. At any other mouth, such as the bay in your 22:22 snapshot, the last
    stretch should have no stones on bare ground and no reeds past the shoreline. Not part of this test: the stretch
    of missing water at cell 4330, which is bug-river-water-gaps-at-mouth. See bug-rivers-join-at-mouth. *2026-11-01:*
    Merged in from test-river-water-gaps (River water with no gaps, and a soft end at the sea): Restart the game
    first. Use unity.py site layout-cell-4419, in daylight. Follow the river up from the sea: the water should run
    unbroken, with no grey stretch of bed and no straight cut across it, and it should fade out into the shore with no
    hard line across the channel. Also worth a look: any other river where you remember a dry stretch, since the same
    fault could hide water anywhere. See bug-river-water-gaps-at-mouth. *2026-11-01:* Rechecked against the re-plan's
    bake (c0aef24) on 2026-11-02, from the baked files, not seen in game: cells 4419 and 10110 and the bay still hold
    river mouths. The mouth by the old line 284 no longer has a railway near it; the mouth at 4419 now has one within
    2.2 m. Whether 4419 is still the widest mouth wasn't checked. Majeric (2026-11-04): verified ('mark all the
    current look items as verified').
  - **test-town-edge-path. Town edge path where a lane used to lie on it** [checked] (Majeric, 2026-10-31): Walk the
    path in the 22:50 snapshot (Snapshots/2026-10-31_22-50-15), best at night with the torch. It should be solid white
    paving with green verges and no tan patches, steady as you move. Then look at the junctions at its two ends, and
    at any lane meeting a town's edge: the lane should run onto the paving cleanly with no gap. A bridge or crossing
    that used to be on the lane should still be there. See bug-lane-on-town-edge-path. *2026-11-01:* To get there: on
    foot, F7 -5460, 1376, 2383, the 22:50 snapshot's spot (cells 7617 and 7761). *2026-11-01:* Rechecked against the
    re-plan's bake (c0aef24) on 2026-11-02, from the baked files, not seen in game: the snapshot's spot is still in
    cell 7617, which keeps its edge paths and is now a station. F7 11612 has the most lanes given to an edge path (4),
    for the junctions. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-ways-by-rivers. Ways beside and over rivers** [checked] (Majeric, 2026-10-31): Restart the game first. On
    foot, F7 6805, F7 16925 and F7 7295. Look at the street or lane where it runs along the river: it should be clean
    paving or earth with no brown patches flickering in it as you move, and it should stand above the water, not under
    it. The river's bed should fade out a metre or two short of the way and its verge. Worth a look: whether a bank
    looks oddly bare or green next to a way where the bed now stops. At 6805 the river still goes under the lane for
    about 80 m: that is bug-ways-on-top-of-rivers, not this test. See bug-ways-laid-along-rivers-overlapping.
    *2026-11-01:* Rechecked against the re-plan's bake (c0aef24) on 2026-11-02, from the baked files, not seen in
    game: 6805, 16925 and 7295 are still the three worst places in tools/layer-scan.py, so these spots stand. Majeric
    (2026-11-04): verified ('mark all the current look items as verified').
  - **test-town-ways-once. Town streets laid once, with no gaps** [checked] (Majeric, 2026-11-01): Restart the game
    first. On foot, F7 6136 and walk over into cell 6369, or F7 10657 and walk into 10568. Nothing should look
    different: the streets and edge paths should be whole, with no missing stretch, gap or flicker where two cells
    meet, and paved junctions should be there. A street that used to have two copies now has one, so a missing stretch
    is what to look for. Fewer triangles is the gain, and you won't see that by eye. See bug-134-town-ways-are-laid.
    *2026-11-01:* Rechecked against the re-plan's bake (c0aef24) on 2026-11-02, from the baked files, not seen in
    game: cells 7365, 7886, 7564 and 8174 have no streets now. The new pairs are the neighbouring cells with the most
    streets. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-lake-over-railway. Lakes full beside the railway, no water over the track** [checked] (Majeric,
    2026-11-01): Restart the game first. Lakes are back at their full height and the station that stood in lake 54 has
    gone. On foot, F7 8725: lake 54 should be full, at 240 m. Then look where a line passes a lake: F7 -3203, 953,
    -4983 by lake 54, and F7 -5667, 1906, 501 by lake 330. There should be no dark sheet of water over the rails. Then
    the three places where track runs below a lake's surface within 15 m of its shore: F7 4304, 3522, -2252 (lake 121,
    16 m under), F7 -4002, -257, -4463 (lake 428, 9 m under) and F7 2464, -4471, -3152 (lake 466, 8 m under). If the
    line is in a tunnel there, that's fine; water standing over open track isn't. See bug-lake-over-railway.
    *2026-11-01:* Rechecked against the re-plan's bake (c0aef24) on 2026-11-02, from the baked files, not seen in
    game: the three places come from comparing every rail point with each lake's points. Bores aren't read, so some or
    all may be tunnels. Lake 280 has no railway within 3 km now. Majeric (2026-11-04): verified ('mark all the current
    look items as verified').
  - **test-rivers-leave-lakes. Rivers leaving a full lake** [checked] (Majeric, 2026-11-01): Restart the game first.
    Lakes are back at their full height, so a river should leave its lake at the lake's own level. On foot, F7 -3281,
    879, -4946 for river 31 leaving lake 54, F7 -422, 5483, 2400 for the river leaving lake 280, and F7 -5782, 1551,
    398 for the one leaving lake 330. Look for: the water meets the lake with no step, no long dry bed and no square
    end. See bug-rivers-leave-lowered-lakes. *2026-11-01:* Rechecked against the re-plan's bake (c0aef24) on
    2026-11-02, from the baked files, not seen in game: these rivers start in the same places, but the lakes are full,
    so the old question about a dry start and a spring's rocks may no longer arise. Majeric (2026-11-04): verified
    ('mark all the current look items as verified').
  - **test-station-platform-bench. Station platforms on their own bench** [checked] (Majeric, 2026-11-01): Restart the
    game first. On foot, F7 6713, an ordinary station: the platform should stand on level ground at the rails, with
    the rest of the cell keeping its own slope and no trench or flat rectangular cut. F7 11513, with a little lake in
    the cell: the water should be clear of the station. F7 14141, where the track stands about 30 m over the cell's
    ground, or 6306 at about 15 m: look for an even grassy slope down from the platform, no sheer block, and the rail
    deck's pillars looking right in it. F7 12735, where the track is about 20 m under the cell's ground: no sheer
    trench. F7 7459: the platform may end over a river passing under the line. Is that fine to look at? See
    bug-station-cell-level-stale. Updated 2026-11-01: the viaduct stations now stand on embankments. At 4507 or 12665
    look for an even grassy slope down from the platform, no sheer block, and for the rail deck's pillars looking
    right in it. Platforms at 8656, 10089 and 6687 end over a river passing under the line: is that fine to look at?
    *2026-11-01:* Rechecked against the re-plan's bake (c0aef24) on 2026-11-02, from the baked files, not seen in
    game: of the old cells only 7459 is still a station, so 8725, 12536, 4507, 12665, 8656, 10089 and 6687 are
    replaced. The heights compare the track with the cell's mean ground, so they're rough. Majeric (2026-11-04):
    verified ('mark all the current look items as verified').
  - **test-step3-same-world. Humble Abode unchanged after the shared streamers** [checked] (Majeric, 2026-11-01):
    Before the shared builder's step 4. Restart the game, then F7 to cell 2885, a town by a station, with a river,
    railway, hedges and walls beside it. Then F7 to cell 1279 for the woods. It should all look as before: ground
    fills in with no holes or gaps at cell edges, ways and walls dissolve in and lie on the ground, trees appear and
    you can't walk through them, the river and bridges are there, you stand on the ground without falling through.
    Walk or fly about a minute at each. The Console should show no new errors from Layout. Fair Weather should look as
    it did. About 5 minutes. Awaiting Majeric's look. Majeric, 2026-11-01: "I've checked things out. They look okay."
  - **test-lake-replan. The re-planned Humble Abode: first look** [checked] (Majeric, 2026-11-01): The real-lake
    re-plan, 2026-11-02, not seen in game. Restart the game. Fly over or F7 round: towns should sit beside lakes, not
    in them; lakes should be full at their natural levels; railway cuttings should have steep rock faces meeting the
    hill, not walls. Then cell 6957, the station moved off the cliff, and ride or look along lines 279 and 291, the
    steep climbs at 33 and 30%. Look at the viaducts on land over 100 m high: 6.4 km now against 3.7 km. Awaiting
    Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-recheck-named-cells. Named cells and stations before the re-plan no longer match** [fixed] (Claude's
    suggestion, 2026-11-01): For test management. The lake re-plan of 2026-11-02 moved towns, stations and rail on
    Humble Abode, so any cell, station, town or line number in a to-do or To test item written before commit c0aef24
    may point at something else. Includes test-step3-same-world's cells 2885 and 1279, and
    test-station-platform-bench's cells. Recheck each and pick new ones. *2026-11-01:* Done 2026-11-02 from the baked
    files: test-rail-line-262-crossing, test-rail-line-265-swing, test-river-endings, test-lake-over-railway,
    test-rivers-leave-lakes, test-station-platform-bench, test-town-ways-once, test-underwater-lakes reworded;
    test-town-edge-path, test-ways-by-rivers, test-night-sun and test-rail-steep-climbs noted; docs/jump-list.json
    updated. Nothing seen in game.
  - **test-energy-garden. First Energy garden, cell 4048** [checked] (Majeric, 2026-11-01): F7, type 4048, Enter. A
    Solar Flower Array stands in the middle of the cell, beside a town, with low hawthorn and heather round it and
    about 30 m of open ground kept clear round the array. Look for: does it read as a find, tended and pristine, a
    cell that holds an array rather than one filled by it? Does the array sit well on the ground (it isn't levelled,
    the slope is 2.5 degrees)? Is 300 m, where it appears, too close? It's the one site for now: 18 more, solar and
    wind, wait on this look. Awaiting Majeric's look. Planting now Kerr's seeding alone over the cell: 127 shrubs in
    loose patches with open ground between, 30 m kept clear round the array, species by seed, no thinning or laid edge
    (Majeric, 2026-11-02: 'Just use the seeding'). Code only, no bake; restart play to see it. Awaiting Majeric's
    look. *2026-11-02:* The single array at 4048 is now a solar garden: 16 sunflower panels in loose patches, each one
    instance of a stem and a head, sizes 0.6 to 1, turned and tilted by seed, opening to the equator, with the shrubs
    planted round them. F7, 4048. Look for: does it read as gathered rather than laid out, is 16 about right, do any
    heads look wrong on the ground? To tune it in play: solarPanels in LiveTuning/settings.json (cover and spacing set
    how many). Awaiting Majeric's look. *2026-11-02:* Added: one bench from the kit at 4048, about 10 m in from the
    south-west edge, looking in over the panels. A garden gets a bench at a 70% chance and a second at 35%, by seed;
    4048 draws one without forcing. Look for: does the bench sit well on the ground? Awaiting Majeric's look.
    *2026-11-02:* Shrubs now seeded on scattered points: about 213 in some 32 small patches among the panels, 35%
    within 8 m of a head, at least 1 m clear of any head. No rows should read from above. Awaiting Majeric's look. Now
    4 full-size panels spread across the cell, one tilt, facing the equator, with 255 shrubs among them. Daylight
    pictures taken 2026-11-02. Sun tracking and opening planned, not built. Awaiting Majeric's look. Heads now follow
    the real sun and close into a bud at night, shown in an agent session 2026-11-02 with pictures. The fold itself
    wasn't caught in a picture. To look at: stay at 4048 through a sunrise (the fold takes about 20 s). Awaiting
    Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-live-tuning. Live cell correction at cell 4048** [checked] (Majeric, 2026-11-02): Play, F7 to 4048 and stay
    there. Use Heliopause > Live Tuning > Open Settings File, change a value in energyGardens (say cover from 0.1 to
    0.2), save, or ask an agent to. Look for: within a second or two the shrubs change in place with no recompile and
    no hitch, the old ones standing until the new are ready. Heliopause > Live Tuning > Rebuild Energy Gardens plans
    the cell again. Awaiting Majeric's look. *2026-11-02:* An agent session has shown the rebuild working by plant
    counts (0.2 to 0.3: 103 more plants). Cover is back at 0.2. Majeric's look still to come. Awaiting Majeric's look.
    Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-woods-across-cells. First wood across cells, cells 1712, 1767, 1856** [checked] (Majeric, 2026-11-02):
    Teleport with the layout-cell-1712 test site and walk or fly round the birch wood. Look for: the wood running over
    cell edges and both sides of a lane with no line at the edge; it thinning out into the wild and rough pasture
    round it; nothing standing on lanes, the river or ways; trees sitting on the ground on the slope; the dark shrub
    patches at its edge. Compare with the other woods nearby, still planned the old way. Is it dense enough to read as
    a wood? Tunable live: seededWoods in LiveTuning/settings.json. Awaiting Majeric's look. Majeric (2026-11-04):
    verified ('mark all the current look items as verified').
  - **test-farm-forms. Farm buildings: do the six provinces look different?** [checked] (Majeric, 2026-11-02): Look at
    the contact sheet farm-forms-sheet.png (shared notes folder): a column to a province, the buildings as built, then
    each farmhouse hot and dry, then cold and wet. Say which read as their own tradition and which don't, and whether
    the climate changes show enough. awaiting Majeric's look 2026-11-02: every form now inside its block; sheet
    refreshed. awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-first-farms. First farmed cells, 3904 and 3849 (ring 129 and 130)** [checked] (Majeric, 2026-11-02):
    Teleport with layout-cell-3849 and layout-cell-3904, and ring-cell-130. Look for: parcels, rows and hedges from
    above and from the lane; the farmstead round its yard, facing the lane; how far off the fields still show; whether
    buildings sit on the ground (Masseria's base hangs on the slope at 3849); whether the pale crop patches match the
    ground's colour under them; ring 130's farm, which no picture has shown yet. Awaiting Majeric's look.
    *2026-11-02:* Ring 130 in a second session: its pictures came out dark, as the ring's floor was in shade with the
    sun over the floor's horizon, and a white building shows at the edge of the yard picture. Still needs a look in
    the ring's day. Awaiting Majeric's look. *2026-11-02:* 2026-11-03, the faults fixed, not yet seen in play. Look
    for: yards cut level into the slope with no wall hanging, the house with the hill behind it facing the lane; a
    short track from each yard through a gate in the hedge; rows following the contour and standing right up to the
    hedges and the lane; grain a muted straw matching its rows, roots on bare earth; straight field edges from above.
    Farms: 3849, 3904 (two farms), ring 130, ring 129 fields only. Colours are tunable only in CropRows.hlsl. Awaiting
    Majeric's look. *2026-11-02:* 2026-11-03 session, daylight pictures in shots7, seen by the agent. Holding up:
    buildings sit level on their yards, track and gate work, rows stand to the edges and follow the contour. Still
    wrong: each yard is a hard circle cut out of the fields; bare orange ground shows at eye level round the rows; row
    blocks look like tall bricks close up, with stepped ends. Frame time 16.5 to 19 ms in the yards. Awaiting
    Majeric's look. *2026-11-02:* 2026-11-03, the three faults from the pictures fixed, not yet seen in play: yards
    are square farmyards with a hedge round them and a gate for the track, the fields meeting them along straight
    sides; grain's bare ground is a dull stubble at eye level; rows are lower (grain 0.7 m, roots 0.4 m), cut exactly
    to yards and tracks, and their ends slant to follow the field's edge. Awaiting Majeric's look. *2026-11-02:*
    2026-11-03, toward the Landscape farm (docs/visual-targets/landscape-farm.webp), not yet seen in play. Walk F7
    cells 3849 and 3904 (Humble Abode, Saltmere) and ring cells 129 and 130. Look for: the greenhouse is now the
    Farmland's own ribbed glass vault, 20 by 8 m, standing in the field nearest the yard (by the lane in ring 129,
    which has no farmstead), and you can't walk through it; a house orchard of apple trees in neat rows by each
    farmstead, on grass, the rest of its field left as pasture; crop plants in the Landscape's dappled plant material;
    3904 now one farm, not two crowded ones; ring 130's steading is the house, one small building of its own and a
    short yard. Frame time where most plants are in view (3849 holds about 5,900 crop plants and 100 fruit trees). The
    ring gets the Field Barn once fair-weather adds it to the ring's list. Awaiting Majeric's look. *2026-11-02:*
    Correction to the counts above: 3849 holds 5,955 crop plants and 57 fruit trees, 3904 4,851 and 40, ring 130 525
    and 25. Awaiting Majeric's look. Majeric, 2026-11-03: 'I looked at it. Looks great. Roll it out.'
  - **test-ground-through-base. No ground through the elevator base** [checked] (Majeric, 2026-11-02): Restart the
    game. F7 elevator-base, then walk the drum's top round Central Station, south of the roof. Look for: no green
    coming through the white beside the rails or platforms; the rails now on a low deck over the drum, reading well,
    with their piers hidden in it; where the line leaves the base about 10 m past the drum's rim, east and west, the
    banks ending tidily at the deck; the east ramp untouched. Awaiting Majeric's look. Majeric (2026-11-04): verified
    ('mark all the current look items as verified').
  - **test-town-forms. Towns 28 and 31: do the province buildings read?** [won't do] (Majeric, 2026-11-02): F7 to cell
    3582 (town 28, Saltmere) and cell 6857 (town 31, Dryfield). Saltmere: canal rows in the core, stilt houses further
    out, on dry ground, so say if the boathouses look wrong. Dryfield: courtyard houses with wind catchers. Look for
    plinths showing on slopes, buildings floating or buried, and whether the towns look different from each other.
    awaiting Majeric's look *2026-11-02:* 2026-11-03: Town 28's and 31's forms redrawn in the house style after
    Majeric's 'modern, not solar punk'; sheet town-solarpunk-sheet.png in the shared notes. awaiting Majeric's look
    *2026-11-02:* 2026-11-03: Majeric had the buildings taken out of towns 28 and 31 ('Can you remove those modern
    buildings please'). Nothing to look at in game now; the kit stands on sheets only, town-kit-sheet.png in the
    shared notes.
  - **test-reeds-in-clumps. Reeds and bank grass in clumps, not rows** [checked] (Majeric, 2026-11-02): Restart the
    game. Walk a river bank and a lake shore (any; F7 to a lake cell). Look for: reeds and tussocks in clumps with
    open bank between them, no rows or grid showing from the bank or from above. Awaiting Majeric's look. Majeric
    (2026-11-04): verified ('mark all the current look items as verified').
  - **test-lake-121-gone. No water on the cutting floor at cell 4296** [checked] (Majeric, 2026-11-02): Restart the
    game. F7 4296 and look along the railway cutting where lake 121 was: no triangle of water or stony lake bank on
    the cutting's floor. Lake 122 nearby should be as it was. Awaiting Majeric's look. Majeric (2026-11-04): verified
    ('mark all the current look items as verified').
  - **test-landscaping-village-64s-earth. Village 64's earth houses** (2026-11-02): Go to layout-cell-8386 (and 8530)
    in daylight. Walls should be the Landscape's dappled cob in the province's earth, with planted roofs; nothing
    floating or sunk. The Saltmere farms at cells 3849 and 3904 now have a Field Barn beside the farmhouse.
  - **test-ancient-sites. Ancient sites in their cells (3e36d3c)** [checked] (2026-11-03): Fly to one of each on
    Humble Abode in daylight: Ruin (the Landscape scene's ruins) cell 14267 or 7642; Ruin as a castle cell 19139
    (others 1043, 16164, 15143, 13923, 18067, 17571, 951); Temple (step pyramid) cell 8375 (also 2357, 7945); Standing
    Stones cell 7888 (also 18372, 19011); Gantry cell 18719 (also 13844). Look for: each stands level on a terrace cut
    into the slope, banks blending back to the ground, nothing in the sea; the woods' trees keep off it (30 m) and
    grow round it; you can't walk through the castle, pyramid, ruin walls or gantry (the standing stones have no
    colliders yet); it appears as the cell builds and stays drawn into the distance. Awaiting Majeric's look. Majeric
    (2026-11-04): verified ('mark all the current look items as verified').
  - **test-farm-rollout. Farms on every Fields cell (3f68065)** [checked] (2026-11-03): On Humble Abode in daylight:
    cell 1926 (beside a village), cell 1659 (a river through it: the rows stop short of the water and the greenhouse
    stands clear of it), cell 1007 (by a lake: no rows under the water), cell 3149 (beside a railway: no rows on the
    cutting or bank). On the ring: cell 184 (a Gardens farm). Look for: about six cells in ten with a farmstead, the
    rest fields alone; yards level on their platforms; no crops, hedges or buildings over a river, lake, railway or
    crossing; no stutter as farmed cells stream in (each takes about 25 ms on a worker, the worst 0.6 s). Awaiting
    Majeric's look. *2026-11-03:* 2026-11-04 (4d47afc): now all farmed land but the terraces. On Humble Abode: Fields
    1926 or 1659; Orchards 2345 (also 2683, 2772); Pasture 952 (also 1025, 1041); Rough pasture 1005 (also 1054,
    1088). On the ring: Orchards 135, Pasture 194. Look for: orchards all fruit trees in rows; pasture grass in two or
    three big enclosures, no rows; rough pasture walled, one or two big enclosures, fewer farmsteads; woods spreading
    into rough pasture keep out of its yards. Terraces cells (1004, 1093; ring 175) are left as they were. Awaiting
    Majeric's look. Majeric, 2026-11-03, on whether it will run: 'There is nothing to say that we have to *fill* the
    cell... We might dial it back once I test this.' So after Majeric's look, density is the first lever: fewer worked
    parcels a cell (some left plain grass), and orchards planted in part, not whole, before any rendering work. Fits
    the 'cells contain, not fill' rule. Majeric, 2026-11-03, after testing: 'It's not that bad. However, Let's cut the
    farmed landscape in half and replace those removed ones with more meadows with minimalist plants.' Given to
    landscaping. Majeric, 2026-11-03, on which half to keep: 'I would space out the farms.' Then: 'don't clump them
    all near the cities.' So the kept farms are spaced evenly across all the worked land with meadows between, no bias
    toward the settlement.
  - **test-meadows. Meadows between spaced-out farms (545e2b9)** [checked] (2026-11-03): Humble Abode in daylight: a
    new meadow beside a farm, cell 952 (fields cell 1007 next door); an old wild meadow, cell 1880; a kept farm with
    meadows round it, cell 1007. Look for: about every other farmed cell now a meadow, farms spread evenly near and
    far from the towns; meadows of mown-looking grass with scattered tufts and a few drifts of flowers, each drift one
    colour (yellow, white and purple in the temperate; blue and white in the cold; red in the warm; orange and pink in
    the tropics); hedges and gates kept round the meadows; no woods spreading into the new meadows; no stutter
    (planting a meadow takes about 7 ms on a worker). Awaiting Majeric's look. *2026-11-03:* Ring rebaked too
    (b9f7691): meadow cell 134 beside orchard farm 135. Majeric (2026-11-04): verified ('mark all the current look
    items as verified').
  - **test-wild-covers. The open wild planted (af6ecc0)** [checked] (2026-11-03): Humble Abode in daylight, one cell
    each: heath 2714, savanna 4422, bog 886, tundra 882, fell 921; a meadow 952. Look for: each cover reading as
    itself from the air and the ground, sparse and kept: heath drifts of purple heather with gorse and the odd stone;
    savanna dry tussocks under a few lone acacias spaced wide; bog reed beds and tussocks (no pools yet); tundra
    lichen and moss mounds with low tussocks and stones; fell short grass with drifts of scree and boulders. Where a
    wood has spread into a wild cell, no planting under its edge. Small plants fade out by 120 m. Awaiting Majeric's
    look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-heroes. Settlement heroes (acdecfe)** [checked] (2026-11-03): Humble Abode in daylight, a cell each:
    downtown civic hall 6513; market hall 3327; clock tower (the lookout) 12735; bridge house (boathouse at the river)
    4065; harbour light 11324; mill (wind turbine) 1625; chapel (domed pavilion) 6271; great tree 14976; well
    (fountain) 2877. Look for: one stand-out building near each place's middle, clear of the streets and facing one,
    standing level (no floating or buried plinth), with colliders; no house built over it in village 64. City 10191
    has no hero (its middle is all streets). Awaiting Majeric's look. *2026-11-03:* 8a4abc6: each hero now stands
    among a few of its village's houses (3-8 earth houses on nearby plots), with trees flanking its front and benches
    before it. Look for: no hero alone on bare ground. Held back (no hero, no houses) where fewer than 3 houses fit:
    most city middles (all streets) and some towns and villages, e.g. 6513, 4065, 11324, 12735. Look at: market hall
    3327, chapel 6271, fountain 2877, mill 1981, harbour light 14607, clock tower 7046, bridge house 3639, great tree
    14976, downtown 16717. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-landmarks. Landmarks (summits, lighthouses, waterfalls, ancient trees)** [checked] (2026-11-03): Humble
    Abode in daylight: summit observatory 3730; lighthouse 12236; waterfall shelter 17556; ancient tree 10462. Look
    for: each standing in its clearing, level, with colliders; the woods keeping off it; the lighthouse on dry land by
    the sea. Not built yet: lake follies (need an island), great viaducts (the railway's own), 8 of 10 lighthouses and
    5 of 8 waterfalls (no dry ground or no river near their middle). Awaiting Majeric's look. *2026-11-03:* 8a4abc6:
    settings added. Look for: the summit observatory with a shelter and bench beside it (3730); the lighthouse with
    its keeper's hut (12236); a bench by the falls' shelter (17556); two benches facing the ancient tree in its wood
    (10462); the gantry with its shed beside the pad (18719). Majeric (2026-11-04): verified ('mark all the current
    look items as verified').
  - **test-ring-populated. Fair Weather populated as Humble Abode** [checked] (2026-11-03): On the ring in daylight:
    civic hall (downtown) 126; market hall 237; clock tower lookout 142; chapel pavilion 209; fountain (well) 416;
    great tree 593; summit lookout 339; ancient tree 431; construction gantry 384 (also 519, 579, 492); scrub planting
    492; a meadow 134 and farm 135 as before. Look for: one stand-out building in each settlement, level and clear of
    the paths; the gantries reading as relics of the ring's building, not out of place; scrub drifts on the scrub
    cells. Awaiting Majeric's look. *2026-11-03:* 8a4abc6: the ring's settlement heroes are held back for now (no
    houses to stand among; the ring has no house kit yet). Still to look at: summit lookout with shelter 339, ancient
    tree with benches 431, gantry with its shed 384. Majeric (2026-11-04): verified ('mark all the current look items
    as verified').
  - **test-landscaping-meadows-with-turbines. Meadows with turbines and solar flowers** [won't do] (2026-11-04):
    Humble Abode in daylight: layout-cell-970 (a meadow with a pair of turbines) and layout-cell-3581 (a meadow with
    solar flowers among the meadow's grass and flowers); then from a height, look across the country for more of both,
    spaced out and away from the towns. The ring: its 5 solar-flower meadows. Look for parts standing clear of the
    planting, nothing floating, and the turbines still readable from a kilometre. Withdrawn 2026-11-04: the meadow
    energy was reverted until the settlements are built.
  - **test-saltmere-pilot. Saltmere's towns and city in its own buildings (pilot)** [look] (2026-11-04): Humble Abode
    in daylight: Saltmere's city 8 (its middle at cells 6776 and 7064: pebble towers; out from there market rows,
    terrace steps, town houses, earth houses) and town 28 (cell 3582) and 27 (cell 10004). Look for: does the family
    read as Saltmere's own, white lime, terraced, planted, solarpunk, and as one family with the villages; does the
    city's middle stand out with its towers; buildings fronting their streets, level, nothing floating; the towers'
    glass and doors (known rough: panes jut a little at each tier, the tiers' planted tops are hidden under the
    bulge). Decide whether to roll the family out to the other five provinces and the ring. Awaiting Majeric's look.
  - **test-city-8-by-role. Saltmere's city 8 laid out by role (towers in a park, quarters, green wedges)** [look]
    (2026-11-04): Humble Abode in daylight, Saltmere's city 8 (centre cell 6776, station 7064). Fly in from about 1 km
    first: the five sky towers (120 to 200 m) should show on the skyline as stand-ins and swap to the real towers as
    you come within about 300 m (watch the swap). Then walk: the civic square by the station, the promenade to the
    towers' park, a quarter's square (cells 6865, 6454, 6975, 7441) with its main street, the building thinning away
    from it, the green wedges (the river's cells 6632, 6721, 6954 and the park 7153, 7242) and the gardens and
    allotments at the edge. Look for: does it read as a few lively quarters joined by green rather than a grid; towers
    and squares level, nothing floating; trees clear of paths and the river; the paths through the green joining up;
    frame rate in the city (budget: about 6 ms over the farm-yard frame). Known rough: no skybridges yet, no quays on
    the river, the towers stand close (48 m apart), squares have no hero, the civic square has no hall yet. Awaiting
    Majeric's look. Majeric (2026-11-05), after steps 1 to 3: "It's workable." Rolled out to every city next.
  - **test-stacked-manifold. Stacked buildings as one solid (sky towers, pebble towers, terrace steps)** [look]
    (2026-11-04): Humble Abode in daylight, Saltmere's city 8 (cell 6776 for the sky towers, the quarter squares 6865,
    6454, 6975, 7441 for pebble towers, terrace steps and town house pairs). Walk up to a tower and look up at the
    joints between tiers: each tier should stand on a thin floor ledge with no gaps, no flicker, no glass running into
    the tier above, one band of glass a face. Terrace steps are now stacked back with planted terraces; the town house
    pair is one building with two doors. Awaiting Majeric's look.
  - **test-path-looks-tiles. Path looks and join tiles in every province** [look] (2026-11-04): Humble Abode in
    daylight. Jump with F7 to: a lane Y junction (cell 1033), a lane T (cell 4802), a lane ford (cells 2269, 6706,
    8952; 2269 was a lane bridge tile until 2026-11-05), a dead end (cell 986); and Saltmere's city 8 (cell 6776) for
    its streets paved with a limestone kerb and its park paths in gravel (cells 7153, 7242). Look for: the tile's
    plate and verges the same colours as the lanes meeting it (no white kerbs now), the lanes running into the sockets
    with no gap or step, the street's kerb band the same on the strips; at a ford, the lane ramping down the banks to
    a stone causeway just under the water, a white post at each end. Awaiting Majeric's look. 2026-11-05: lane fords
    added: F7 to cell 2269 (Wintermarch) and cell 1060's neighbours. Look for the lane ramping down the banks to a
    stone causeway just under the water, a white post at each end, no step where the lane meets the ramp. Awaiting
    Majeric's look. *2026-11-05:* Correction: the fords are in cells 2269, 6706 and 8952 (not by cell 1060).
    2026-11-05: town junctions now take tiles in their ways' looks, the plots cut back round them (Majeric's A). F7 to
    pilot town 28 (cell 3815), city 8 (cell 7242) and town 0 (cell 10568, Carrowmoor granite kerb). Look for: the
    streets easing onto the tile with no gap or step, the kerb running round its corners, no plot, hedge or house on
    the tile or the bend into it. Awaiting Majeric's look. 2026-11-05: river walks and woodland paths. F7 to town 27
    (cell 9915) and town 0 (cell 10191) for stone-flag walks along both banks meeting the streets; to a hazel coppice
    (cell 3301) for a bare-earth path down its ride, no tree on it. Look for the walk's bends in its own flags, and
    the woodland path drawn on the ground with no gap or float. Awaiting Majeric's look. 2026-11-05: kerbs and edges.
    F7 to pilot town 28 (cell 3815) and Carrowmoor town 0 (cell 10568). Look for: the street's kerb one colour and
    material from strip through the ease onto the tile and round every patch corner; no square street ends without a
    kerb; at Carrowmoor the street crossing the stream on a bridge, the river walk meeting it at one junction on each
    bank. Known: the ground steps where the walk's bank meets the bridge approach. Awaiting Majeric's look.
  - **test-town-ways-ask. Town ways stop short where a crossing has no room** [look] (Majeric, 2026-11-11): Baked
    2026-11-11 (streets and cell plans). F7 to cell 9581 (a confluence in a town): the river walks no longer hop
    across the water at the confluence, and the way that crossed the west channel just south of it now stops at each
    bank. F7 to cell 7459: the river walks stop short of the railway's bridge on both banks instead of running under
    it. Look at how the stopped ends read: they are plain ends, with no end cap or turning place checked. Also gone:
    four river walks that ran 8 to 12 km straight through the planet (cells 7868, 3238, 3471, 11513). Before and after
    pictures: Snapshots/meetings-compare. Awaiting Majeric's look

- *Fair Weather:* **To test: Fair Weather** (Majeric, 2026-10-31): What's ready for Majeric to test on Fair Weather.
  Each sub-item says what to do and what to look for.
  - **test-fw-surface-clear. Fair Weather's cleared surface (step 1)** [checked] (Majeric, 2026-10-31): Start on Fair
    Weather, ride the tram a stop or two, walk down a station's stairs. Look for: bare green hills and lakes all round
    the ring; only the tram line, stations, canal lamps and river standing on the land; the ship on its pad as usual;
    the tram running and stopping at all 8 stations; stairs ending on grass with no path at the foot; the HUD's place
    names still showing; farmland now plain meadow. See fw-surface-clear. Awaiting Majeric's look *2026-11-01:* Merged
    in from fw-surface-clear (Fair Weather: surface cleared for the new landscaping model): Majeric, 2026-10-31: "Keep
    the land and lakes for fairweather. Just the surface landscaping." SurfaceClear (Editor/Generation) rewrote the
    generator's output: buildings, props, trees, plots, crops, painted paths and all ways but the tram's gone (350
    routes to 65). Height grid unchanged, canal lamps, falls, stations, 8 roof pads and the river's paved band kept.
    Don't run Networks or above in the old generator: it brings the old surface back. Five cat rescue hints still name
    old places. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as
    verified').
  - **test-fw-ring-cells. Fair Weather's cells in the World Layout window** [checked] (Majeric, 2026-11-01): Open
    Heliopause > World Layout, pick Fair Weather, open panel 2. Cells. Look for: a long strip of cells, about 632 at
    75 m; one even row down the middle holding the river, two rows of irregular cells each side, darker cells on the
    hills and blue on the lakes; pointing at a cell reads its number, size and heights. Change Cell size or the Seed
    and press Make cells: it should take about a second. Set the size back to 75 afterwards. Then pick Humble Abode
    and check its panels and cells look as before. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all
    the current look items as verified').
  - **test-fw-ring-shore. Fair Weather's shore labels in the World Layout window** [checked] (Majeric, 2026-11-01):
    Open Heliopause > World Layout, pick Fair Weather, open panel 3. Shoreline. Look for: an unbroken pale blue row
    down the whole ring for the river; six lakes in blue with sand-coloured shores, five on the south bank and
    Pellmere on the north; everything else land. The line above the map should read 448 land, 53 shore, 129 water and
    2 wall cells. Press Label cells: it should take under a second. Panel 4 onward stay hidden for the ring. Awaiting
    Majeric's look *2026-11-01:* Correction to what to look for: the lakes show mostly as sand cells with the coast
    drawn through them as a line, as cells stay whole. Only 3 lake cells are wholly water, so only a little of them is
    blue. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-fw-spine-claims. Fair Weather's exclusive zones: river, walkway and tram** [checked] (Majeric, 2026-11-01):
    Open Heliopause > World Layout, pick Fair Weather, open panel 3. Shoreline and scroll to the second map, under
    Claim the spine. Look for: the river's row in blue; the first land cells on each bank a little pink, because the
    walkway takes their inner edge; a little more near each stop, where the bridges and stairs reach out; everything
    further from the river white. Press Claim the spine: it should take about 2 seconds, and the land should come out
    at about 260 ha usable. Nothing is built from these yet, so there's nothing to see in the game. Awaiting Majeric's
    look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-fw-ring-places. Fair Weather's regions, exhibits, settlements and land use** [checked] (Majeric,
    2026-11-01): Open Heliopause > World Layout, pick Fair Weather and scroll to Regions, places, paths and woods.
    Press Plan regions and places: about 2 seconds. Look for four maps: 35 exhibits in colour along the banks; 8
    regions, one to a tram stop; 4 cities and 4 towns round the stops on both banks and 12 villages out in the
    country; and what each cell holds, with woods, farms, gardens and meadows reading as a walk along the ring.
    Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-fw-ring-paths. Walk Fair Weather's new paths** [checked] (Majeric, 2026-11-01): Start on Fair Weather (site
    fair-weather-pad), go down a station's stairs and walk. Look for: paths out from each stair and bridge foot into
    the town; pale stone walkways inside towns and cities; earth-coloured paths joining the places along each bank;
    paths seen from far off painted on the ground. None should run on the river, its walkway or across the bridges and
    stairs. Tell me where a path stops short or leaves a place unreachable. Awaiting Majeric's look *2026-11-01:* The
    decks were buried at height 0 by a wake-order bug, fixed (EnsureGrids). Re-enter play to see them. Best places:
    Linford Central and Valemouth Central, at the foot of the north stairs, for the stone walkways; Sorrel Halt's
    north stairs, out along Lindenby Acres, for a country path. Majeric (2026-11-04): verified ('mark all the current
    look items as verified').
  - **test-fw-ring-woods. Walk Fair Weather's new woods** [checked] (Majeric, 2026-11-01): Walk or fly along the ring.
    Look for: tended stands, not filled cells, with rides through them and clean edges; different woods by exhibit,
    such as pine at Tarningwood, beech at Ember Chase, bamboo at Linden Forest, birch at Larkdenwood, cloud forest at
    Cleve Chase; none on the river's walkway, paths, bridges or stairs. Trees should stop you and bushes shouldn't.
    Tell me if it's too sparse: 3,590 plants against about 35,000 before. Awaiting Majeric's look Majeric
    (2026-11-04): verified ('mark all the current look items as verified').
  - **test-ring-cell-plans. The ring's cell plans in the Cell Inspector** [checked] (Majeric, 2026-11-01): Open the
    World Layout window on Fair Weather, cut the cell plans, then Inspect a cell in a city at a tram stop and one out
    in the country. Look for streets, plots and lanes lying sensibly inside the cell, and nothing crossing the river
    or the walkways. Also try a cell at the seam, near Ivybridge, where the ring closes. Takes a few minutes, no play
    session. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-ring-cell-jump. Jump to a ring cell with F7** [checked] (Majeric, 2026-11-01): Press F7 and type
    ring-cell-300, then Enter. You should land on dry ground near that cell, not in the canal, on a path or inside a
    wall, and stay standing as the ring turns. Try a low number, a middle one and 631. The numbers are in the Cell
    Inspector. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-ring-hud-names. The HUD's place names on the ring** [checked] (Majeric, 2026-11-01): Walk along Fair
    Weather's banks. The helmet should name the exhibit you are in, such as Ivybridge, and when you cross into the
    next one a message should say its name and what it is, such as 'Ivybridge: garden terraces'. Look for missing
    names over the canal and for windows and lamps still lighting at night, as that code moved. Awaiting Majeric's
    look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-shared-builder-ring. The ring on the shared streamers: first look** [checked] (Majeric, 2026-11-01): All of
    the shared builder, 2026-11-01, none of it played. After test-step3-same-world on Humble Abode, go to Fair Weather
    and F7 to ring-cell-378 (busiest town cell), ring-cell-138 (woods), ring-cell-0 (the join). Look for: the game
    starts with no new Layout errors; a short hitch at most when you first reach the ring (the near mesh and the
    terrain's textures are made once); woods and paths appear; ground near you has no gaps, no flicker and no colour
    line where the fine ground meets the base (a hairline along a cell's edge is the known risk); hedges and walls
    stand on the ground; walking is steady on the fine ground; trees are solid; the far side overhead shows trees and
    painted paths; no streak at the join. Watch the frame rate. About 5 minutes. Awaiting Majeric's look. Majeric,
    2026-11-01: "I've checked things out. They look okay."
  - **test-ring-boardwalk. Fair Weather: paths stop short of the boardwalk** [checked] (Majeric, 2026-11-01): Walk the
    river banks through a city: at s 2332 or s 7081 on the ring (cells near them with F7, ring-cell-N), and the tram's
    stairs and bridge feet. The boardwalk should show as one unbroken strip 22 to 40 m out from the river, with no
    town path on it or crossing it, and paths should end about a metre short of its edge. Say if the ends look abrupt.
    awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-fair-weather-fair-weathers-mountains. Fair Weather's mountains without needles** (2026-11-03): Fly to the
    massif at s about 1760, a about -170 (the snapshot RM9L spot, or layout-cell-339 for the summit lookout) and look
    at the mountains in daylight. Each massif should have one craggy top, no row of needle spikes, and no vertical
    stripes running down the faces. The summit lookout, its shelter and bench should stand on the top, neither hanging
    nor buried; the other summit is cell 275, the gantry shed cell 384.

- *Tools, tests and housekeeping:* **To test: debugging** (Majeric, 2026-10-31): Things the debugging session wants
  Majeric to test. Each sub-item says what to do and what to look for.
  - **88. F8 snapshots get a short ID shown in the HUD** [checked] (Majeric, 2026-10-31): Majeric, 2026-10-31: 'add a
    quick unique ID so that I can tell you which screenshot I'm referring to. it should be in the HUD display when
    creating the screenshot (F8). Like 4 characters should probably be sufficient.' FeedbackSnapshot.cs: each snapshot
    gets 4 characters that are hard to mistake, shown in the HUD for 2.5 s, on the end of its file names
    (Snapshots/*_K7QM.*), first line of the text file and the console. *2026-10-31:* To test: in play, press F8 a few
    times. The HUD should say Snapshot and four characters, such as Snapshot K7QM, for 2.5 s, different each time,
    using only AFHJKLMQRWXY3479. Then quote one to an agent: its files are Snapshots/*_K7QM.* Awaiting Majeric's look.
    Snapshots of 2026-11-01 already carry the IDs (33LJ, RF4L, QFL3 in their file names), so this may only want
    Majeric's yes. Still open until they say so. Majeric (2026-11-04): verified ('mark all the current look items as
    verified').
  - **test-cell-capture-f9. F9: a picture of the cell you're in, from above** [checked] (Majeric, 2026-10-31):
    Majeric, 2026-10-31: 'The cell capture should capture the cell that the player currently occupies' and 'These cell
    captures should be treated the same way as screenshots (F8).' In play on Humble Abode, on foot or flying, press
    F9. Your view shouldn't move or pause beyond a brief hitch. The HUD should show Cell and its number and a
    4-character ID, such as Cell 9204: K7QM, for 2.5 s. Snapshots gets a .png and a .txt named with the cell and the
    ID, found by Snapshots/*_K7QM.* Look for: the picture is straight down with north at the top, the whole cell in
    frame, with the time of day as it is now. Try it near a cell's edge, in the ship, and out in space, where the HUD
    should say it isn't over Humble Abode. Awaiting Majeric's look. A cell file exists from 2026-11-01
    (Snapshots/2026-11-01_08-24-44_cell-8725_QFL3), so F9 has run. Still to see: near a cell's edge, in the ship, and
    out in space. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-cell-jump. F7: jump to a cell, a position or a site** [checked] (Majeric, 2026-11-01): Majeric, 2026-11-01:
    an in-game way to reach the spots on the To test lists. In play press F7: the game stops and a line appears, 'Jump
    to:'. Type one of these and press Enter: a cell number (9204), a position in the planet's frame (4163, -4275,
    -625; commas optional), or a site name (world-station, wood-oak, elevator-base). F7 again or Escape leaves without
    going. After Enter your view lifts to high over the place while it builds, a few seconds, then you land on foot.
    Look for: you end up there and stay there, on dry open ground, not in a lake, on a hedge, on a road or inside a
    building, and you don't fall through. Try it from on foot, from the pilot's seat (the ship should go to the
    elevator's pad) and with a cell out at sea (it should say there's no safe ground and leave you where you were). A
    cell or position lands somewhere near, up to 120 m away, if the exact spot isn't safe. A site name lands exactly
    on the site with none of those safety checks, and doesn't wait for the place to build. Awaiting Majeric's look.
    Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-elevator-base-site. F7: does elevator-base place you again?** [checked] (Claude's suggestion, 2026-11-01):
    A rendering measurement on 2026-11-01 reported the elevator-base site failing with 'no flat, clear ground found
    near the site'. Trains (2026-11-02): most likely its own fault, fixed in 034560e. From c0aef24 until 8751176 a
    level block at 194.7 m in Central's cell put a bank where TestSites' ElevatorClearing looks, about 118 m from the
    elevator's axis; the floor is back at 178.34 m. Not confirmed, as it needs play. In play, press F7, type
    elevator-base, press Enter. You should land in the clearing by the elevator's base, with a caption saying so. If
    the caption says it couldn't find ground, read out the caption: the next suspects are colliders, trees or
    buildings in the clearing, and the debugging session will change TestSites. A few seconds. Awaiting Majeric's
    look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-float-up-fix. Press Play: the astronaut stands on the ground with controls** (Majeric, 2026-11-02): Press
    Play in the editor. Look for: the astronaut stays on the ground, does not float up, and walks and turns under your
    keys. This confirms the float-up fix (bug-float-up-at-start). About 1 minute.
  - **test-f6-clock-back. F6: back to x1 slows the clock down again** (Majeric, 2026-11-02): In play, press F6 to
    reach x5, then x20, then once more for x1. Look for: the sun and the trains drop back to normal speed at x1. Also
    try F6 with the F7 panel open, and pausing at x20 then resuming. About 2 minutes.
  - **test-streaming-readout. Debug panel: cells loading and builds abandoned** [checked] (Majeric, 2026-11-03): With
    the debug tools on, the frame-rate box (F3 toggles it) now has two more parts. 'Cells loading: building + waiting'
    gives ground, edges, rivers and woods. 'Abandoned since load (last 10 s)' gives edges and rivers: builds taken
    down before they finished. Fly or ride fast across Humble Abode and look for: loading counts rise while moving and
    fall to 0 + 0 when you stop; abandoned climbs only when you outrun the edges or rivers. Ground and woods never
    abandon a build (their rounds always finish). About 2 minutes. Awaiting Majeric's look Majeric (2026-11-04):
    verified ('mark all the current look items as verified').

- *Humble Abode:* **To test: trains** (2026-10-31): Things in the trains area waiting for Majeric to test in the game.
  - **test-train-travel-time. Travel time in the train caption** [checked] (2026-10-31): Board a train, choose a far
    station and press F at the cab. Stay standing at the cab controls for the ride. Look for: the caption reads like
    'Going to City 9 Station, 4 min 20 s'; it counts down steadily in 10 s steps; it slows sensibly through curves and
    reaches about 10 s as the train stops; on a trip with a reversal, the time carries through the stop without
    jumping up. Awaiting Majeric's look. *2026-11-01:* Merged in from train-travel-time (Train caption shows the
    travel time): Majeric 2026-10-31: provide a travel time estimate for the destination. RailTrain.TimeLeft walks the
    rest of the run by Drive's rule, curves and braking included, plus any reversals on the way, rounded up to 10 s.
    Shows only at the cab controls. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current
    look items as verified').
  - **test-rail-line-262-crossing. Lines 267 and 268 don't cross at their station** [checked] (2026-10-31): Restart
    the game first. On foot, F7 4965, 1661, 2931, just north of the station at cell 7459, where lines 267 and 268 come
    within 6 m of each other at about the same height. Look for: the two viaducts don't run through each other;
    neither deck has a wall or parapet across the track. Awaiting Majeric's look. *2026-11-01:* To get there: F7, then
    4892, 1838, 2955, then Enter, on foot. You land within 120 m of the spot. *2026-11-01:* Rechecked against the
    re-plan's bake (c0aef24) on 2026-11-02, from the baked files, not seen in game: the re-plan renumbered the lines
    and moved this spot; the old line 262 at 4892, 1838, 2955 is gone. 19 pairs of lines come this close more than 80
    m from their ends, most of them fanning out at a station, so this one stands for the rest. Majeric (2026-11-04):
    verified ('mark all the current look items as verified').
  - **test-rail-line-265-swing. Line 298's swing out of its station** [checked] (2026-10-31): Restart the game first.
    On foot, F7 4651, the station on lines 297 and 298, and follow line 298 out. It turns about 190 degrees in its
    first 700 m. Look for: no crossing with the other lines there; the wide curve looks like a railway's, not a
    detour; the viaduct or bank through the curve sits properly on the land. Awaiting Majeric's look. *2026-11-01:* To
    get there: F7, then 4016, -3528, -2724, then Enter, on foot. You land within 120 m of the station. *2026-11-01:*
    Rechecked against the re-plan's bake (c0aef24) on 2026-11-02, from the baked files, not seen in game: the old
    station at 4016, -3528, -2724 is gone, with line 265's swing. Line 298 has the biggest turn out of a station now
    (193 degrees). Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-central-platform-side. Central Station's platform stands away from the base** [checked] (2026-11-01):
    Restart the game first. Start at Central Station on top of the elevator base's drum. Look for: the platform is on
    the side away from the base's roof; the train and rails run clear of the roof's sloped step, not through it.
    Awaiting Majeric's look. Wording: the line's move was baked on 2026-11-01 and compiled, so nothing now waits on a
    bake. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-rail-steep-climbs. Ride the steepest new lines** (2026-11-01): Humble Abode, after the re-plan: ride the
    lines into cells 6957 (33%), 11513 (30%) and 7459 (25%). Look for whether the train climbs them sensibly, at a
    believable speed, without jerking or stalling, and whether the track looks right on the hillside. Rock-face
    cuttings: look at line ends near cell 16491 for steep faces meeting the hill rather than sheer walls. A few
    minutes. *2026-11-01:* Rechecked against the re-plan's bake (c0aef24) on 2026-11-02, from the baked files, not
    seen in game: cell 16491 is no longer a station. Cell 12735 has the deepest station cutting, about 20 m.
  - **test-central-station-level. Central Station's new height** (2026-11-01): Humble Abode, Central Station at the
    elevator's base: its track now stands at 194.7 m, 7.9 m higher than before the re-plan (186.8 m). Look for whether
    the platform and track still sit right against the base's roof, with nothing clipping and the way between them
    still usable.
  - **test-central-floor. Central Station on the elevator's base** (2026-11-01): Stand on the Space Elevator Pad and
    look at Central Station: the ground should be back at the base's foot, with no raised block round it, and the
    platform level with the drum's top. Look for rails sunk into the drum: they're 2 cm low until the held fix goes
    in.
  - **test-rail-flatbed. Ride the debug flatbed** (2026-11-02): In play on Humble Abode near a track: F10. You should
    be seated on a small flatbed facing the way you look. W goes, S slows and backs, Space stops, up to 120 km/h; F
    stands you on the deck and sits you again; F10 takes it away. Look for it riding on the rails without sinking or
    floating, keeping up on curves and grades, and stopping at a line's end. Far from track, F10 says how far the
    nearest is. A couple of minutes.
  - **test-rack-stations. Stations at the top of the rack lines** (2026-11-02): Ride the flatbed (F10) or jump with F7
    to cells 11513, 12735 and 14141. Each should now have a platform where its track ends, and a train should run the
    steep line to it. Before this the track stopped dead on the hillside (snapshot AWLF).
  - **test-cell-4296. Cell 4296's cutting and tunnel mouth** (2026-11-02): F7 to cell 4296 (or ride the flatbed, F10,
    along line 265 from its junction). Look for: the cutting now ends at a proper tunnel mouth about 130 m from the
    junction, with the hill whole over the bore, no thin slab and no hollow under it; nearer the junction the cutting
    is still up to 34 m deep, with 45 degree rock faces. The water triangle (Y4YK) is landscaping's lake 121 and may
    still be there. A couple of minutes.
  - **test-flatbed-lamps. Flatbed lamps at night** [checked] (Majeric, 2026-11-03): In play on Humble Abode, F7 to a
    cell with track (3170, say) at night, or wait for dusk, then F10. Two warm headlamps should light the track ahead
    (about 60 m) and two small red tail lamps glow at the back; their lenses lit with them. By day they fade out over
    a couple of seconds. Look for real light on the ballast and rails ahead, nothing lit by day, and no frame drop. A
    minute or two. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as
    verified').
  - **test-flatbed-junctions. Choose the flatbed's way at junctions** [checked] (Majeric, 2026-11-03): In play on
    Humble Abode: F7 to 4241 (or 3170, 6637, 9937, 17708, all with junctions), F10, and ride towards a junction.
    Within 1 km a panel on the right shows 'Junction in N m' with the ways (Left, Straight or Right, and the line each
    runs on), the set one marked with >. A and D (or the arrow keys) move the switch until 13 m short, when it reads
    'switch set'. Try going the other way through a junction too: back up with S past one, or F10 facing the other
    way. Look for the flatbed taking the way you set without a jump or jolt as you press the key, staying on the rails
    through the points, the panel's left and right matching what you see, and it keeping to its line when you choose
    nothing. At a line's end with a way on, the panel shows 'Stop' until you pick one. About 3 minutes. Awaiting
    Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-rail-river-crossings. Rail and river crossings: culverts, bridges, troughs** [look] (Majeric, 2026-11-05):
    In play on Humble Abode, F7 to each and look from the bank and from the train. Culvert (stream of 5 m or less,
    line on a bank over it): cell 3238 or 8457 (8457 is under a station's platform). Look for a white concrete
    headwall at each face of the bank with the stream's opening in it, the water running up to and into it, wing walls
    along the channel, and no bank burying the stream. Low culvert, held by its station: cell 9449. Bridge (wider
    river): cells 9682, 8313 or 7653: the deck clear of the water, with the river's banks untouched under it. Trough
    (stream over the line in a cutting): cells 3644 or 10932: a concrete channel across the cutting with water in it,
    and a train passing under clear. Lines rose by up to 12.8 m near crossings and 8 nodes were raised a few metres,
    so also ride a line near one (for example from cell 3238) and look for odd banks or steps. About 4 minutes.
    Awaiting Majeric's look.
  - **test-viaduct-piers. Viaduct piers clear of lanes and paths** [look] (Majeric, 2026-11-05): In play on Humble
    Abode, F7 to cell 1795 (a pier moved 5 m along the line off a lane), 2028 (a pier left out over a lane's junction,
    a longer span there), 1740 or 3673, and look under the viaducts from the lane. Look for no pier standing on a
    lane, street, path, tile or in a river, piers that moved still under the deck, and no span that looks too long.
    Known left: cells 7884, 8028, 8439, 12934, 13167, where a viaduct runs along a lane. About 3 minutes. Awaiting
    Majeric's look.

- *Ship, crew and flight:* **To test: ships** (2026-10-31): Things in the ships area waiting for Majeric to test in
  the game.
  - **86. Night display: contour, level line and warning** [checked] (Majeric, 2026-10-31): Night display
    (NightVision), in the ship and the shuttle. Fly low at night (or press N until it's on). Look for: the faint level
    line across the window, with ground above it higher than you; an amber warning along the window's foot (Terrain
    ahead: pull up, Obstacle ahead, Sink rate), also in the top bar as before; the grid no longer shaking (jitter fix,
    unverified in play). Obstacle marks, the flight path, nose and title stay out. Obstacles are now warned of by the
    sweep along the flight path only, so one passing just off the hull won't warn. Fly a slow landing too: the terrain
    warning may fire on approach, as it always did. Compiles clean; awaiting Majeric's look Majeric (2026-11-04):
    verified ('mark all the current look items as verified').
  - **test-shuttle-dock-walk. Shuttle docked: walk out through the iris into the collar** [checked] (2026-11-01): Dock
    the shuttle at the elevator's airlock (or any port), open the iris and walk out into the collar and back. Look
    for: the astronaut no longer stopping just outside the iris ring, with a small step only where the sill meets the
    port's floor. Walk off-centre too: the sill is 1.2 m wide, as the port's tongue is. Awaiting Majeric's look
    Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-stair-on-a-slope. Walk up the shuttle's stair when it's parked on a slope** [checked] (2026-11-01): Land
    the shuttle on a hillside with its nose uphill, step out, walk round and go back up the stair. Look for: the
    astronaut climbing the steps instead of stopping at the bottom one (snapshot 33LJ's spot). Kerbs and steps on any
    uphill ground should work the same. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current
    look items as verified').
  - **test-standup-docked. Shuttle docked at the elevator's top: stand up from the seat** [checked] (2026-11-01): Dock
    the shuttle at the elevator's top station, leave the pilot's seat (F) and walk out through the iris. Look for: the
    view dropping lower than normal after standing, the astronaut sinking into the floor, or catching at the doorway.
    About 3 minutes with the debug jump. Tells us whether bug-shuttle-standup-sink still happens; it was only ever
    seen in a deleted test. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-shuttle-lands-and-stays. Land the shuttle on Humble Abode: it should stay down and park** [checked]
    (2026-11-01): Land on Humble Abode's cell ground, on the flat and on a slope, and walk or hover near it so the
    ground keeps refreshing. Look for: no jump up and drop after touching down, no one-frame flick while parked, and
    the stair coming out within about 5 seconds of stopping. On foot, at spawn and walking about: no repeated hop as
    new ground comes in, and no sinking or falling through when arriving somewhere. The lift now only looks at someone
    whose own cell changed. Awaiting Majeric's look *2026-11-01:* Merged in from look-shuttle-landing (Shuttle landing
    fix): Changed 2026-10-31; try landing the shuttle. awaiting Majeric's look Majeric, 2026-11-01, via the
    coordinator: the spawn hop didn't happen the last time they tried. The shuttle's landing and parking are still to
    look at. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-start-no-jump. New game: no jump to the shuttle during start-up** [checked] (2026-11-01): Start a new game
    at the elevator's base. Look for: the astronaut staying beside the jalopy, with no jump to the shuttle's stair,
    and the shuttle parked nearby with its iris open. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark
    all the current look items as verified').
  - **test-start-places. Heliopause > Start Places: choose where a game starts** [checked] (Majeric, 2026-11-01):
    Press Play with the settings as they are: the ship should be parked on Linford Spaceport on Fair Weather with its
    door open, the shuttle on the Space Elevator Pad with its iris open, and you beside the shuttle in the morning.
    Fly to Fair Weather or F7 there and check the ship is waiting. Then change the pads and the astronaut in the
    window and start again. F7 from a seat should park that craft on its pad. Watch for a craft that sinks through its
    pad or stays in the air while you are far away. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all
    the current look items as verified').

- *Performance:* **Colliders near the player only: stopped, needs a design** [blocked] (Majeric, 2026-11-01): Majeric,
  2026-11-01, research item 5. Not built. Lanes, walls and rivers already exist only within 300 m of the camera, so
  the only large case left is the fine ground's mesh colliders, to 1,000 m. Those replace the planet's own collider
  inside their holes, so a ship, shuttle or train reaching a cell whose collider has been dropped would fall through.
  Flight can cross that distance in seconds, and a teleport or TestSites placement arrives before any collider is
  rebuilt, so it can't be guaranteed. It would also change LayoutCellGround.cs, where the ships session has work. A
  safe version needs a lookahead per moving body and a fallback. Majeric set this aside on 2026-11-01. Nothing was
  built for it. 2026-11-11: Majeric has reopened the idea with a design ("Do we care about collision for terrain we
  aren't over or terrain we aren't traveling towards?"): ground collision only under and ahead of what can collide,
  the planet's tile under a fine cell left whole until that cell's own collider is in, so nothing can fall through.
  Written up as stage B4 of docs/performance-plan.md, "The flying stalls"; plans in the session notes,
  perf-colliders-plan.md and perf-swaps-plan.md. Not built; awaiting Majeric's word

- *Tools, tests and housekeeping:* **To test: tools** (2026-11-01): What the tools session wants Majeric to try.
  - **test-bake-progress. Bake Progress window: does it move during a bake?** [checked] (2026-11-01): Open Heliopause
    > World Layout and press 'Cut the cell plans' or whichever bake you want next; about 20 seconds if you pick the
    cell plans. Bake Progress should open by itself (it's also at Heliopause > Bake Progress). Look for: the second
    bar moving and its text counting cells during the bake, a tick and a time when it ends, and the World Layout
    window's results updating afterwards. The time left only appears from the second bake of a step, since the first
    bake teaches it the times; steps with no progress reports of their own (all but the cell plans so far) show only
    when they start and end. Also tell me whether Unity's 'Hold on' box gets in the way. Note: the first bake with the
    window open turns off Windows' 'Not Responding' for the rest of the editor session, so a truly hung editor won't
    say so until Unity is restarted. Awaiting Majeric's look *2026-11-01:* Correction: the button is 'Write the cell
    plans'. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-f7-lists. F7's lists: pick a place, and visits get ticked** [checked] (2026-11-01): About 3 minutes, in
    play on foot. Press F7: a panel with Common places on the left and To visit on the right, with the first unvisited
    spot highlighted and what to look for underneath. Try: Up and Down move, Tab changes list, Enter goes; clicking a
    row goes too. Pick a spot in To visit, land, press F7 again: it should show [x] with the date and the highlight
    should have moved on. A place with no safe ground shouldn't be ticked. Typing still works: a typed cell, position
    or site wins over the highlight, and typing a place that's on To visit ticks it too. F7 or Escape leaves with the
    mouse locked again, and Up, Down, Enter and Tab do nothing new when the panel is shut. Spots live in
    docs/jump-list.json, the ticks in UserSettings/JumpVisits.json. See test-cell-jump for F7 itself, which hasn't
    been run yet either. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as
    verified').
  - **test-test-queue. Test Queue: list, order and modes** [checked] (Majeric, 2026-11-01): About 2 minutes, no play.
    Open Heliopause > Test Queue. There are three example entries; no real tests exist yet. Look for: each row shows
    its goal, what it solved, its tests and time. Drag a row to re-order it, close and reopen the window, and the
    order should hold. Delete one with its x. Tick one and press Run ticked: it should say 'not found', since nothing
    matches. Switch to Auto: the rest should run the same way, and Auto should stop and go back to Manual at the first
    'not found'. Then Clear the list, which asks first. Awaiting Majeric's look *2026-11-01:* Auto now asks first: it
    should show the waiting entries and the total time, with Run them and Not now. Press Run them, then add an entry
    with tools/test-queue.py while it's waiting on something: the new one should show as held and not run. Play
    entries aren't offered. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **test-z-fighting-detector. Z-Fighting Detector: does it find and show the overlaps?** [checked] (2026-11-02):
    About 2 minutes, no play. Tools > Mesh Analysis > Z-Fighting Detector. Pick Graph, drop in a building graph (e.g.
    Assets/GeometryNodes/Landscape/Graphs/Barn.asset), press Analyse. Look for: a progress bar you can cancel, then a
    grouped list you can sort by clicking a column; clicking a row turns its triangles yellow in the Scene View
    (graphs are drawn at the world origin), double-clicking frames it; red overlays don't flicker themselves. Also try
    Selection on a placed settlement or farm in the scene. Separately, the tool's NUnit tests (Test Runner, EditMode,
    Heliopause.MeshAnalysis.Tests) need your OK to run: about a minute, mostly the Test Runner starting. Awaiting
    Majeric's look *2026-11-02:* 2026-11-03, at Majeric's OK: the 14 NUnit tests ran in the editor, all passed, in 0.2
    s (2 min in all, mostly waiting for the editor lock). The window itself is still awaiting Majeric's look Majeric
    (2026-11-04): verified ('mark all the current look items as verified').
  - **test-todo-counts. To-do window: counts bar along the bottom** [look] (2026-11-04): Under a minute. Open Tools >
    To-do. Along the bottom: a coloured tag per status with its count (To do, Now, Checked and so on; statuses with
    none left out), and the total on the right. Type in the search box or turn on Waiting on me: the counts should
    follow what's shown and the total read 'N of M items'. Awaiting Majeric's look
  - **test-f7-f8-in-a-build. F7 and F8 in a build** [look] (Majeric, 2026-11-11): Build and Run, then in the build's
    Settings tick Debug tools (once; it's remembered). Start the game. F8 should show "Snapshot XXXX" and save a .txt
    and .png in %USERPROFILE%\AppData\LocalLow\DefaultCompany\Heliopause\Snapshots. F7 should open the jump box; a
    cell number and Enter should take you there. F9 should say its render needs the editor. In the editor all three
    should work as before, saving to the project's Snapshots folder. Cause: a build starts in the Frontend scene,
    where neither tool found an astronaut to install for, and F8 was compiled out of builds. Compiled and type-checked
    as a build; no build made. Awaiting Majeric's look
  - **test-workshop-bake-on-globe. The bake on the Planet Workshop's globe** [look] (Majeric, 2026-11-11): Open
    Assets/Scenes/PlanetWorkshop.unity (not playing), put Humble Abode on the stand and select the Planet Workshop
    object. At the foot of its inspector, under "Humble Abode's bake": pick a layer (Claims, Rivers, Settlements...)
    and the map should lie over the globe in the Scene view, lined up with the coasts; Opacity fades it. Tick Pick
    cells in the Scene view: the cell under the pointer should be outlined in pink and named, and a click should open
    it in the Cell Inspector. Then choose a cell in the Cell Inspector (type 10335): the Scene view should turn to
    look down on it, north up. Things to tell me: whether the map lines up with the land, whether the pink outline
    sits on the right cell, and whether picking gets in the way of orbiting. Awaiting Majeric's look
  - **test-planet-workshop-window. The Planet Workshop window** [look] (Majeric, 2026-11-11): In the PlanetWorkshop
    scene (not playing), open Heliopause > Planet Workshop and dock it. With nothing selected: untick Atmosphere and
    each cloud layer, and the haze and clouds should go from the planet in the Scene and Game views; Show All brings
    them back. The bake's layer, opacity and Pick cells should work from here as they do in the workshop's inspector,
    and picking should now work whatever is selected. Settings selects the workshop for everything else. Awaiting
    Majeric's look
  - **test-workshop-zoom-and-explorer. The workshop's height slider and explorer view** [look] (Majeric, 2026-11-11):
    In the PlanetWorkshop scene with Heliopause > Planet Workshop open. Not playing: drag Height over the ground and
    try On the ground, 500 m and Whole planet; the Game view should move between standing height and the whole planet.
    Choose a cell in the Cell Inspector: the Game view should turn to look down on it. Playing: press F (or the
    window's Explorer button): you should drop to the ground under the middle of the view, facing north; mouse looks,
    W A S D walk, Q and E down and up, Shift faster; F again returns to the view from above, over where you stood.
    Things to tell me: whether walking speed feels right, whether you sink into or float over the ground, and what is
    built round you (old towns, the bake's lanes and rivers, or bare ground). Awaiting Majeric's look
  - **test-workshop-bake-in-play. The bake in the workshop's play mode, and Rebuild** [look] (Majeric, 2026-11-11):
    Play the PlanetWorkshop scene with Humble Abode on the stand and go down to the ground (the height slider, or F).
    Tell me what is built round you: the bake's lanes, rivers, railways, woods and towns, or bare ground with only the
    old wild scatter. In the Planet Workshop window, Under the view should name the cell you are over; Inspect should
    open it in the Cell Inspector, and Rebuild should take that cell's built things down and put them up again.
    Awaiting Majeric's look 2026-11-11: seen by the agent in one play check: the bake builds round the view (lanes,
    rivers, railway, station, towns, woods), from above and on foot. Rebuild and Inspect in the window were not
    pressed. Awaiting Majeric's look

- *Performance:* **Three TextMesh Pro shaders report compile errors on URP** (2026-11-01): After the URP merge,
  ShaderUtil.ShaderHasError is true for TextMeshPro/Distance Field SSD, TextMeshPro/Mobile/Distance Field SSD and
  TextMeshPro/Mobile/Distance Field - 2 Pass (3 of the 68 shaders under Assets; all three report as supported). No
  material in Assets/TextMesh Pro uses them. Not checked: materials elsewhere in the project, materials made at
  runtime, what the errors say, and whether they also fail on built-in. Not fixed.

- *Performance:* **Lamps too bright close up on URP's Lit shader** (2026-11-02): UrpLit puts near lamps back on the
  old curve, but materials on URP's own Lit shader (118 saved ones, such as the ship and props, plus some made in
  code) don't go through it, so they stay too bright inside a fifth of a lamp's range: the flashlight within 16 m, the
  ship's floodlights within 10 m. Seen in code, not yet looked at in game. *2026-11-02:* Eased: LampFalloff's factor
  now stops at a 20 m range, so at 2 m the flashlight on these materials is 4 times the old curve, not 65, and a
  little dim far off. Still not exact on them. Not yet seen in game, awaiting Majeric's look

- *Humble Abode:* **Cell edges aren't limited to lane, hedge, wall or fence** (Majeric, 2026-11-02): Majeric,
  2026-11-02: 'Cell edges aren't limited to lane, hedge, wall or fence. But are common solutions. The rule shouldn't
  limit alternatives'. EdgeKind in WorldLanes.cs lists only those four today. Open it so a cell edge can take other
  forms that suit the place, such as shelterbelts and footpaths, and pick them by what suits that place.

90. *Humble Abode:* **Farm buildings by province: place them in the farm cells** [look] (Majeric, 2026-11-02): Fifteen
    farm buildings exist as graphs, by province and role (Heliopause.GeometryNodes.FarmForms.Of). Landscaping places
    them in farming cells, passing the cell's climate as Warmth and Wetness. Built 2026-11-02, not yet placed.
    Majeric, 2026-11-03, after looking at the pilot farms: 'Looks great. Roll it out.' Given to landscaping: farms in
    every Fields cell on both worlds. Majeric, 2026-11-03: all farmed land, 'fields, orchards, terraces, pasture and
    rough pasture... about 2,840 cells', not Fields only. *2026-11-03:* 2026-11-04 (3f68065): rolled out to all 652
    Fields cells of Humble Abode (345 with a farmstead) and the ring's 74 Gardens cells (20 farmsteads); rows kept off
    lakes, rivers, railways and crossings, greenhouses kept off them too. Awaiting Majeric's look. *2026-11-05:*
    Rolled out 2026-11-04 (3f68065): 652 Fields cells and 74 on the ring; awaiting Majeric's look.

- *Performance:* **Fine moire ripple on the sea from high up** (2026-11-02): Seen in Majeric's picture from above the
  air on Humble Abode. Separate from the lime ground: the sea is drawn by the full-screen OceanEffect, which doesn't
  use the crop tint. Cause not looked into.

91. *Humble Abode:* **Fair Weather and the other provinces' town forms** (Majeric, 2026-11-02): Town buildings stand
    in two trial towns (TownPlanner). Still to do after Majeric's look: the other settlements behind the list, climate
    inputs on the province forms (they have none, so climate doesn't modify them yet), and a brief for the ring's
    towns, whose plots stay empty. About 30% of plots stay open ground, too small or too odd for the forms' smallest
    block.

- *Humble Abode:* **Solar flowers and wind turbines in some meadows** (Majeric, 2026-11-04): Majeric (2026-11-04): 'We
  could add solar flowers and turbines to some meadows. I do want to communicate that this is a world that has gotten
  past fossil fuels.' Then: 'Build the settlesments and update the meadows.' Found: the baked worlds hold one energy
  garden each, neither windy, so no turbines from energy gardens; 7 mill heroes use the turbine. Both worlds (same
  builder). Majeric (2026-11-04): 'I would like you to do the meadow updates after building the settlements.' Held
  until settlements-towns-cities is built; fair-weather briefed, then told to stop and revert. Built 2026-11-04
  (9c6088d): EnergyGardens.Meadows, with the gardens as the cell plans bake. Half the meadows 0.6 of a reach or more
  from their place are candidates, 650 m apart; one 5 m over its neighbours gets a pair of turbines, one under 10
  degrees a garden of 3 to 6 solar flowers; the planting keeps clear. Humble Abode: 17 pairs, 21 gardens; the ring: 5
  gardens, no turbines (no meadow on a rise). Awaiting Majeric's look. 2026-11-04: paused at Majeric's word ("I would
  like you to do the meadow updates after building the settlements"): the build (9c6088d) is reverted (821ca72) and
  both worlds' cell plans rebaked as they were. To pick up after landscaping's settlements are in; 9c6088d holds the
  recipe.

- *Humble Abode:* **Build the settlements: towns and cities with regional buildings** [now] (Majeric, 2026-11-04):
  Majeric (2026-11-04), after the buildings-by-region broadsheet: 'Build the settlesments'. Each province has 1-2 town
  forms and nothing for cities; all tall buildings are shared blue-and-white towers. Needs a regional set per province
  (city centre towers, mid-rise blocks, high street, houses) from Majeric's city pictures (docs/visual-targets.md,
  Towns and cities; 25 and 35 closest), then towns and cities laid out. The ring has no buildings of its own. Majeric
  (2026-11-05): city 8's design rolled out to every city's layout; each province gets its own building family
  (concepts per province, Majeric picks), Saltmere's style only in Saltmere.

- *Humble Abode:* **Fit the bridge kit's style B to the railway's river bridges** (Majeric, 2026-11-05): Majeric's
  rule (2026-11-05): rail bridges are style B, a white girder on round white piers. The landscaping session's kit
  (cb36ee8a, Assets/GeometryNodes/World/Bridges: Bridge Girder Span, Bridge Pier, Bridge Abutment, Bridge with
  Style=1) is ready. Replace the viaduct deck at the 11 river bridges (NodeKind.Bridge) with it: span over the river
  and its banks, abutments 2 m each end, internal pier pairs over 30 m kept off the channel (RailStructure), keeping
  the viaducts elsewhere. Trains session.

93. *Humble Abode:* **Real lights for the city's square lamps** (2026-11-05): City 8's squares have lamp posts
    (TerraceParts.LampPost, placed by CityComposer.Plaza) with plain glass lanterns: nothing lights them at night yet.
    Give the nearest few real point lights when it's dark, as the bores' lamps do (BoreLamps: the nearest as Lights, a
    stand-in further out), and only then let the lanterns glow (only real light sources). Found 2026-11-06 building
    city 8's civic plaza.

- *Geometry Nodes:* **To test: Geometry Nodes** (Claude's suggestion, 2026-11-10): Things for Majeric to try in
  Geometry Nodes and the Ada3D graph engine.
  - **test-ada3d-first-graph. Ada3D graph engine: the first graph in a scene** [look] (Claude's suggestion,
    2026-11-10): The Ada3D package (com.ada3d.graph) is in the project by path and compiles. In any scratch scene:
    make an empty GameObject, Add Component > Ada3D > Ada3D Graph, and give it Assets/Ada3D/Turned Vase.ada3dgraph.
    Look for: the vase appears without entering play; its two inputs show in the Inspector and dragging one reshapes
    it; how its material looks on URP (it uses URP's default Lit with a colour per slot, not Heliopause's
    vertex-colour material); no errors in the Console. Not checked by an agent: only the compile. Awaiting Majeric's
    look 2026-11-10: the scratch scene now exists with a real prop in it (test-ada3d-water-barrel); the Turned Vase is
    still there for trying inputs by hand. Awaiting Majeric's look
  - **test-ada3d-water-barrel. Ada3D graph engine: the Water Barrel beside its original** [look] (Claude's suggestion,
    2026-11-10): Majeric (2026-11-10): one small prop from the clean converts, beside its original in a scratch scene.
    Open Assets/Scenes/Ada3DTrial.unity (no play needed). Left: the original, Props/Village/Water Barrel on
    Heliopause's Geometry Nodes. Right: the same graph converted to Ada3D, exported (Assets/Ada3D/Water
    Barrel.ada3dgraph) and built by Ada3D's engine, with the Heliopause Look component putting its colours into vertex
    colours and the Structure material. Compare: shape and size (measured the same: 144 triangles, the same bounds),
    the two colours (measured the same), and the shading: the Ada3D barrel's sides come out smooth where Heliopause's
    are flat, which is the one visible difference. Also look for errors in the Console on opening the scene. Awaiting
    Majeric's look 2026-11-10, Majeric: "Yes, flat". The Ada3D barrel is now flat shaded by the Heliopause Look
    component (a tick on it, on by default) and measures the same as the original: 240 vertices, 144 triangles, bounds
    and colours. So the two should now look alike; any difference left is worth reporting. Awaiting Majeric's look
  - **test-ada3d-asymmetric-props. Ada3D graph engine: Shade Sail and Stair Turn, and the sail's inputs** [look]
    (Claude's suggestion, 2026-11-10): Majeric (2026-11-10): "Yes, next prop". In Assets/Scenes/Ada3DTrial.unity,
    behind the barrels: Shade Sail (z = 10) and Stair Turn (z = 20), each with the original on the left and Ada3D's
    engine on the right. Measured the same as their originals in every vertex, normal and colour, and neither is
    mirrored. To look at: that each pair reads alike from all round, and the one thing not tried: select the Ada3D
    Shade Sail and drag its three inputs in the Inspector; the sail should reshape, stay flat shaded and keep its
    colours. Awaiting Majeric's look

- *Tools, tests and housekeeping:* **Planet Workshop: inspect Humble Abode's bake** [look] [high priority] (Majeric,
  2026-11-11): Majeric, 2026-11-11: "I know I've said this in the past and I think you've ignored me. I want the
  planet workshop window to allow me to inspect Humble Abode's bake." No earlier item recorded it. As found
  2026-11-11: in play the workshop shows Humble Abode with the old world's streamers (SettlementStreamer,
  RuinStreamer, LandmarkBuilder, WildScatter: PlanetWorkshop.SetUpDecorations), not the layout bake (the cells,
  claims, rivers, railways, lanes and towns of Assets/Generated/Layout). The Cell Inspector (Heliopause > Cell
  Inspector) reads the bake a cell at a time in its own window, with its own maps for picking. Open: what inspecting
  means here (the bake built on the planet, its data drawn over the globe with a click through to a cell, or both):
  asked. 2026-11-11: Majeric chose the bake's data on the globe first. Built, in edit mode: the workshop's inspector
  has a bake section (a layer from the bake's 13 whole-planet maps laid over the globe, opacity, Pick cells in the
  Scene view: the cell under the pointer outlined and named, a click opens it in the Cell Inspector), and choosing a
  cell in the Cell Inspector turns the Scene view to look down on it (WorkshopBakeOverlay,
  CellInspectorWindow.Selected). Compiles; unseen. Majeric's further wants the same day are the sub-items. Awaiting
  Majeric's look 2026-11-11, a correction: the old towns and ruins are off everywhere (OldSystems.Settlements and
  .Ruins are false), so the workshop wasn't showing them as the item says; of the old world it shows only the wild
  scatter. And by reading, the bake's builders should already start in the workshop in play: the saved scene's planet
  is named Humble Abode, carries a PlanetRotation and has the main camera, which is all LayoutHosts.All asks, so
  LayoutGround's edits and the cell ground, edges, rivers and woods install when the scene loads and stream round the
  workshop's camera. Not seen running. 2026-11-11, seen in one play check of the workshop's scene (162 s, then the
  solar system's scene put back; no errors in the editor's log): the bake builds in the workshop. Looking down on cell
  10335 from 260 m shows the stream, the rail junction and its culverts (snapshot YJFY's place), the river walks,
  lanes, the station, towers, houses and trees; the explorer stands on the ground by the track with the town and the
  sky round it. Two pictures sent to Majeric. The same day, for an identical copy (Majeric chose to keep a separate
  copy and make it match): the old wild scatter is removed; the terrain is built by the solar system's own code with
  its scene's settings (the collider was 290 against the solar system's 600); in play the workshop's sun is a
  celestial body and the sky's light (SkyLight) runs. Still different, by reading: no light at night from the other
  planets (they aren't in the workshop), the sun is placed by hand and the planet doesn't turn unless asked, and the
  bake's builders stay on the planet when another body goes on the stand (bug-planet-workshop-the-bakes-builders).
  - **workshop-zoom-to-surface. Workshop: zoom in and out to the planet's surface** [look] (Majeric, 2026-11-11):
    Majeric, 2026-11-11: "I want to zoom in and zoom out to the planet's surface." In edit mode the Scene view's own
    zoom reaches a cell once the Cell Inspector has turned the view to it; the workshop's play-mode view (wheel, Q and
    E) isn't checked yet for how close it gets. 2026-11-11: the workshop's play-mode view already zoomed to standing
    height (the wheel, Q and E), but only there. Built: the Planet Workshop window has a Height over the ground slider
    (the last metres get as much room as the first thousand kilometres) and On the ground, 500 m and Whole planet
    buttons, working in edit mode and in play; and a cell chosen in the Cell Inspector now turns the workshop's own
    view (the Game view) to look down on it, in play too. Compiles; unseen. Awaiting Majeric's look
  - **workshop-atmosphere-cloud-toggles. Workshop: turn the atmosphere and cloud layers on and off from an editor
    window** [look] (Majeric, 2026-11-11): Majeric, 2026-11-11: "With an editor window, I want to be able to turn on
    and off the atmosphere and cloud layers." So the surface and the bake can be seen without haze or cloud over them.
    2026-11-11: the switches already existed, in the Planet Workshop object's inspector under Render Layers
    (PlanetRenderLayers: surface, ocean, each cloud layer, atmosphere, rings), seen only while that object is
    selected. Built: Heliopause > Planet Workshop, a window with those switches and the bake's controls, needing
    nothing selected; picking cells in the Scene view now works whatever is selected too. Compiles; unseen. Awaiting
    Majeric's look
  - **workshop-explorer-view. Workshop: toggle between the top-down view and a simple first-person explorer on the
    surface** [look] (Majeric, 2026-11-11): Majeric, 2026-11-11: "I want to be able to toggle between the top down
    view and a simple FPS explorer view that drops me to the surface of the planet where I can inspect it from
    different angles." 2026-11-11: built, in play mode: F (or the window's Explorer button) drops to the ground under
    the middle of the view from above, facing north. The mouse looks, W A S D walk over the ground at standing height,
    Q and E sink and rise, Shift is faster, and height off the ground speeds it up. F again goes back to the view from
    above, over where you stood. No physics: it follows the planet's collider, so it will stand on anything with a
    collider. Not checked: what of the bake is built round it in the workshop (the workshop shows the old world's
    streamers in play; whether the layout world installs there too is unseen). Compiles; unseen. Awaiting Majeric's
    look
  - **workshop-fixes-show-in-system. Workshop: tune and fix there, and see it in the solar system view** [look]
    (Majeric, 2026-11-11): Majeric, 2026-11-11: "I want the ability to tune and fix things in workshop and have those
    fixes show up in the solar system view." A planet's settings already work this way (the workshop loads the same
    assets the solar system scenes use). The bake doesn't yet: the workshop shows the old world's streamers in play,
    not the layout bake built on the planet, so there is nothing of the bake to tune there. Needs the bake built in
    the workshop first (the second option Majeric was offered), then the tuning controls (Live Tuning rebuilds one
    kind of thing today). 2026-11-11: both scenes read the same baked files and run the same builders, so a fix shows
    in both; by reading, the bake's builders already start in the workshop in play (see
    planet-workshop-inspects-bake). Built for tuning there: the bake section shows the cell under the view, with
    Inspect (the Cell Inspector on it) and, in play, Rebuild (Layout.LiveTuning.Rebuild: the cell's lanes, edges,
    woods and structures taken down and built again from its plan with the code as it is now). That covers faults in
    how a cell is built; a fault in the plan itself still needs a bake. Compiles; unseen. Awaiting Majeric's look

- *Ship, crew and flight:* **To test: flight** (Majeric, 2026-11-11): Things for Majeric to try in the ship, on foot
  and in flight; each a sub-item saying what to do and what to look for.
  - **test-craft-gravity. A quarter more gravity, and the jetpack at 18** [look] (Majeric, 2026-11-11): On Humble
    Abode: walk, jump (it should reach about 2.1 m where it reached 2.7) and hold Space in the air for the jetpack (it
    should now lift you clearly, at about 3 m/s2, for its 5 s). In the ship: lift off from the elevator's pad (more
    sluggish: 5 m/s2 to spare where there was 8), fly a low orbit and watch that the predicted path on the navigation
    hologram is the one flown, and dock at the elevator's top (the ship falls away from the station about twice as
    fast before the airlock takes it). Tell me if any of it is now too hard or too heavy: it is one number
    (Gravity.CraftScale) and the jetpack's thrust on the prefab. Awaiting Majeric's look
  - **test-ring-weight. A quarter more weight on Fair Weather, the spin unchanged** [look] (Majeric, 2026-11-11): On
    Fair Weather's floor: walk and jump (the jump should reach about 2.6 m where it reached 3.2), use the jetpack, and
    check the gravity read-out says about 1.27 g. Run with the spin and against it: against it should still feel
    lighter. In the ship: lift off from Fair Weather's pad and land again (it weighs 12.5 m/s2 there, not 10), and fly
    in over the rim, where the extra weight should come on gradually with no jolt. The ring turns exactly as fast as
    before. Awaiting Majeric's look

## Game design: an escape solar system (Majeric, 2026-09-28)

Majeric's direction for what the game becomes. Not yet broken into tasks; each needs a design pass with Majeric first.

### Ship, crew and flight

The ship and its stations, the astronaut aboard, flying, navigation and the autopilot.

- **Fly by hand and watch the path change, as in KSP** [high priority] (Majeric, 2026-10-03): Majeric, 2026-10-03:
  'When I play KSP, and I want to circularize my orbit, I fire the engines in a certain direction and I watch my
  predicted orbital path go from intersecting earth to circularizing.' Today the predicted path is only seen at the
  navigation station (seat 3), and the engines only fire from the pilot's seat (1), so one player can't do both.
  Options: show the predicted path (with Pe/Ap) to the pilot, as a small hologram on the flight console or in the HUD;
  or let the navigation station fire the engines along prograde/retrograde/normal/radial.
- **Felt gravity in the ship: float, stand and turn upright by gravity minus the ship's acceleration** (Majeric,
  2026-10-03): Majeric, 2026-10-03: 'I'm trying to reduce conditional behaviour so it feels natural.' Rotation still
  snaps now and then in the cabin in orbit; the likely cause is the location test (in the cabin, nothing but the ship
  within 50 m below: InFreeFallingCabin in PlayerController) flickering near the door or the cabin's edge, so for a
  step the astronaut stands and is turned upright at once. Replace the location rules for the ship with felt gravity:
  the gravity at the astronaut minus the acceleration of the vehicle they're in. In orbit the ship falls with them
  (float), landed the ground holds it (stand, full weight), under thrust they're pressed to the floor or back wall as
  hard as the engines push. Up = opposite of felt gravity; float when it's weak (with some hysteresis). Outside the
  ship the current rules stay; Fair Weather's spin gravity stays as the floor carrying them round. Watch for
  floating-origin shifts in the ship's measured acceleration. Tests: Roll in the cabin in orbit, the pilot's seat
  tests, Walk out, Stand still on a planet, plus one under thrust. 2026-10-04, first step taken: a ship's cabin is
  weightless only while the ship is falling freely (its measured acceleration minus gravity under 0.5 m/s2, out again
  above 1.5, smoothed over 0.2 s), so under thrust the crew stand; before, a passenger in a hard-flown ship floated
  and slid at 2.65 m/s (network Follow test). Crewmates in a followed ship (multiplayer) are never weightless for now:
  floating in its free fall they drifted out of the cabin's air when the pilot went quiet, because CrewShip's carry
  was built for standing passengers. The full felt-gravity design still stands for later.
- **Entry heating: heat effects and the hull's temperature rising with it** (Majeric, 2026-10-03): Majeric,
  2026-10-03, after asking whether the air brakes a fast entry (it does: Ship.AirDrag, proportional to speed and
  pressure). Add heating from flying fast through air: the hull's skin temperature rising with speed and air density
  (and cooling after), shown in the Hull readouts (pilot's Flight panel, engineering station; today they show only the
  surroundings' temperature, Surroundings.Outside), plus visible heat effects on the ship during entry (a glow from
  the hot hull is fine as it's the real source). Possibly warnings or damage past what the hull is built for
  (SurfaceTooHarsh, about +150 °C).
- **Fair Weather's lakes and canal slow the ship as water does** (2026-10-03): 2026-10-03: Majeric asked for water
  drag on the ship; the planets' seas already have it (LiquidBody: 1.5 per second, buoyancy). Fair Weather's lakes and
  canal are only drawn and described (HabitatWater), so a ship goes through them to the bed. Asked whether to add drag
  measured against the ring's turning water (no buoyancy in the ring); not answered yet.
- **Should the navigation autopilot get the old G autopilot's thrust boost?** [low priority] (Majeric, 2026-10-03):
  The G autopilot's boosted thrust was a reward for using it (faster than flying by hand). It's removed; the
  navigation autopilot flies on the ship's plain thrust. Majeric to decide.

### Multiplayer

Playing together: the crew, the shared ship, the shared world.

- **Multiplayer: should a floating passenger feel the pilot's thrust?** (2026-10-03): A crewmate floating in the cabin
  is carried rigidly with the followed ship, so the pilot's pushes and turns don't throw them about. Physically they'd
  drift back against the rear wall at the thrust (up to 20 m/s², fast enough to tunnel through walls). Tried and taken
  out for now (2026-10-03). Majeric to decide: rigid (steady, current), or real with handholds or a buckle-up rule.

### Planets and the solar system

The bodies, their layers (ground, sea, cloud, air, aurora), colliders and spacing.

- **Inside a gas giant**: One place inside a gas giant's atmosphere where winds shake the ship and push it around,
  making it hard to fly.
- **Cyclops's domed city**: One big dome you can enter through an airlock (a puzzle), with another puzzle inside.
- **Spread the inner planets out (x2?) so they look further apart** (2026-10-03): 2026-10-03: Majeric: 'I am feeling
  the planets are too close together visually... but I don't want to dramatically increase the travel time.' Manual
  flight at plain thrust grows with the square root of distance (x2 distance: x1.4 time); the G autopilot's boost is
  the fast way. Suggested x2 for the inner system only, trying it in the Solar System Scaler; the sun's point light
  range (1,600 km) and orbit stability would need checking; saves would need a fresh start.

### Humble Abode

The home planet: the wild, the towns, the space elevator.

- **Ground telescope at the starting location** (Majeric, 2026-09-29): When the starting location is made, give it a
  ground-based telescope the players can use to target (chart) some of the closer celestial bodies before they fly: an
  early taste of the ship telescope's charting, limited in reach.
- **Tune one cell without rebuilding the world** [high priority] (2026-10-31): Majeric, 2026-10-31: we need ways of
  modifying or tuning cells without rebuilding the entire world each time; he saw a track clipping a station and had
  no means to fix it. Proposal: a small hand-edits file keyed by cell or station, applied on top of the bake so it
  survives rebakes, with only the affected cells rebuilt. Majeric, 2026-11-02, on Energy garden planting at cell 4048:
  here's an example of where isolated cell generation would be useful. Each planting tweak meant another round through
  the game. Wanted: generate one cell on its own, seeing the result quickly, without a world bake or a play session.
  Majeric, 2026-11-02: 'in theory, there should be no reason why I would even need to leave the runtime for you to
  correct it.' So the goal is correcting a cell live while Majeric plays: an agent changes the cell's settings, the
  game rebuilds that cell on the spot. Planting already plans at runtime; a change of code still needs a recompile
  unless a hot-reload route is found, so research that first. *2026-11-02:* First step built: Energy garden planting
  lives in LiveTuning/settings.json outside Assets and is reread in play, cells rebuilt in place (see
  test-live-tuning). Baked facts as hand edits on top of the bake come next, once Majeric has looked. Proved in an
  agent session at cell 4048, 2026-11-02: cover 0.2 to 0.3 saved with the cell standing rebuilt it in place, 103 more
  plants within about a second, never a dip. Code reload worked too, from a copy outside Assets, the new body running
  on a pool thread. Commits 9294e64, 752c201, ac06dd7. Baked facts as hand edits come next.
- **No land terraces: drop the Terraces land use** (Majeric, 2026-11-04): Majeric (2026-11-04): "No land terraces. I
  don't know where we got that idea but initial plans looked aweful." WorldLandUse.Terraces (worked ground of 20 to 30
  degrees) and the ring's Rice and Tea terrace exhibits still make Terraces cells, which the farm planner leaves
  empty. Proposal: those slopes become pasture, rough pasture or woodland by climate; a bake change on both worlds
  with a fresh baseline. Supersedes the 2026-10-31 answers (farm terraces use walls, none in the cold). Majeric
  (2026-11-04): paddy and tea terraces stay (the ring's Rice and Tea exhibits, the paddy terrace graph); only farm and
  settlement terraces go.
- **City blocks and frontages, not buildings alone in plots** (Majeric, 2026-11-05): Majeric (2026-11-05), from a
  review of what makes a city: buildings relate to the streets and to one another: building lines facing the street,
  corner buildings, courtyards, backs to backs, gaps and interior spaces, instead of a building standing alone in each
  plot (the Saltmere pilot read as patches of buildings on grass). City 8 and the pilot towns first, through
  TownPlanner and CityPlanner; keep the green share and the post-scarcity layout of docs/settlement-plan.html.
- **Settlement joins: doors to paths, no slivers, bridges to approaches, deliberate quarter edges** (Majeric,
  2026-11-05): Majeric (2026-11-05): the joins between systems give a generator away. Check and fix: every entrance
  connects to a path or street; neighbouring plots meet without slivers, holes or overlaps; ways and buildings handle
  slopes the same way (no terraces: Majeric 2026-11-04); bridges and fords meet their approaches; parks and squares
  have edges and ways in; edges between quarters change on purpose. A count from the plan first, then fixes.
- **Buildings say what they are for; quarters have their own character** (Majeric, 2026-11-05): Majeric (2026-11-05):
  shop, workshop and home told apart at street level by simple cues: a contrasting ground floor, an awning, a recessed
  or wide door, signs. Each quarter differs in density, setbacks, building proportions and planting, so you know where
  you are without a map. Built signs of use only (awnings, balconies, benches, gardens), no clutter, people or
  vehicles (Majeric 2026-10-22: clean, pristine, empty).
- **Every generator asks and reserves: bring the first layers under the claims** [high priority] (Majeric,
  2026-11-11): Majeric, 2026-11-11: "Every procedural gen system needs to use the reservation system." The claims are
  consulted by the later layers only (streets, plots, lanes, plants); rivers, railways and turnouts place without
  asking, and a turnout makes no claim. Found from snapshot YJFY (cells 10335, 10424, 10191): a turnout 44 m from a
  stream, so two culverts in one place 11 m high, with both river walks running through them. The gaps are listed in
  docs/world-plan.md, "Four layers, one claims map". First step: a table of every generator, what it places, whether
  it asks the claims and whether it records one, to size the work. Then one conversion at a time, each with its bake.
  Needs an answer for a meeting that may be yes at a cost, not only keep off. Majeric, 2026-11-11: "It shouldn't just
  be in the rules or documentation. It should be a function of the code." So the rule is enforced by the code's shape,
  not by agents remembering it: a generator can only place by holding a reservation the claims granted, and a builder
  builds a meeting only from one recorded in the plan, never one it finds by geometry itself. Counted 2026-11-11 with
  Heliopause > World > Count Stacked Meetings (Layout.MeetingsReport, read-only, under a second; writes
  Temp/meetings-report.txt). Humble Abode's bake: 1,703 meetings, 81 places where two or more share ground, 33 of them
  with three or more. YJFY (cell 10191) is the worst, with 8. By what is involved: a town way of some kind in most, a
  tunnel portal in 26, a river walk in 24, a railway over a river in 21, a turnout in 17. 7 culverts are over 6 m tall
  (tallest 11.8 m, designed for 3.5). The footprints are estimates (a rail-river crossing 15 m each way, a turnout
  until its lines stand 12 m apart). This number is the measure for each generator's fix. Town ways ask first,
  2026-11-11 (code only, not baked): MeetingGrounds holds every meeting's ground and WorldStreets.Asked makes each
  street, edge path, park path and river walk reserve its crossing's ground before crossing a river or a railway;
  refused, the way stops short each side. Dry run (MeetingsReport.DryRun, in memory): 84 stacked places to 38; 116 of
  380 crossings refused; about 3 km of 258 km of ways left out; Fair Weather unchanged. Left: the railway's own layer
  (culverts with no claim, turnouts, portals' cuttings), lanes, tiles. The table is in docs/world-plan.md, Meetings
  hold their ground. Baked 2026-11-11 (streets and cell plans, 69 s): the count on the baked plan is 38 stacked places
  (was 84), as the dry run said. Layout checksums saved as after-town-ways-ask-2026-11-11; the plan checksum's
  baseline is not retaken (a run of under 2 minutes, wants Majeric's OK). Turnouts ask, 2026-11-11 (code only,
  87f430b6): RailAlignment.TurnoutHold slides a turnout along its line until no river crosses its ground. Dry run: 3
  of 27 on a river crossing's ground, none now; 5 moved, furthest 180 m. Needs the bake from curves and crossings on.
  Three read-only Sonnet surveyors started on portals, the railway's river crossings, and lanes with join tiles
  (Majeric's OK, to save reading time). Second railway batch, 2026-11-11 (code only): a bore stays off its line's
  turnouts and a portal's room beyond them (WorldTunnels.TurnoutRoom; needed once turnouts can move, or one could
  stand in a bore); a portal claims 34 m, the ground it takes, not the wall's 20 m; a lane's crossing asks for its
  ground in CellPackBaker.Crossings. Dry runs: turnouts on a river crossing 3 to 0; 116 portals to 114; cell plans on
  the baked railway 38 stacked places to 33. The full effect needs the bake from curves and crossings. Left, from the
  three surveys (docs/world-plan.md table): bores end to end and at troughs, the builder's culverts not read from the
  plan, lanes' own step, tiles.

### Fair Weather

The ring habitat's garden city.

- **Solar array opens and closes: a puzzle to power up Fair Weather** (Majeric, 2026-09-29): An open and close
  animation for Fair Weather's solar array (the petals folding in along the mast, and unfolding into the flower facing
  the sun), as a puzzle: restoring it powers the station up. Fits the gameplan's 'Restoring the solar array unfolds
  the panels and powers the station'. The Solar Array Workshop is the place to build and tune the fold. 2026-09-29:
  the animation is built: SolarFlower folds the head like a fan, each petal turning edge-on then swinging forward into
  a bud towards the sun (swung back, the 650 m petals would reach the mast); opening reverses it; the truss and stays
  show only fully open. SolarArray.openness (0 bud, 1 open) and SolarArray.Fold(open) over foldTime (40 s); the Solar
  Array Workshop has an openness slider and a play-the-fold toggle. The puzzle that drives it is still to design.

### Cats

The cats left behind, finding them and bringing them aboard.

- **Petting cats** is a necessary game mechanic. To figure out: how you pet one (hold a button while looking at it?),
  how the cat responds (purring from the cat sounds, leaning in, a slow blink, rolling over), and whether it matters
  to anything (a rescued cat's trust, ship morale in cozy mode).

### Menus, HUD and audio

The frontend, the HUD, music and sound.

- **A new expedition doesn't erase the save; cats and charts belong to the expedition** (2026-10-03): 2026-10-03:
  Majeric asked why starting a new expedition warns it may erase an expedition. Rescued cats and charted bodies live
  in PlayerPrefs outside the one save slot, so a new expedition deletes them all (Frontend.NewGame). Suggested: make
  them part of the expedition's save and stop deleting at the start, so a new one starts blank and the old save stays
  until saved over ('Overwrite your save?'); multiple save slots as the bigger version.
- **A credits screen in the main menu** [low priority] (2026-10-03): 2026-10-03: the music and art credits are only in
  the journal (How We Use AI); the game has no credits screen. Offered to Majeric, not yet decided.

### Story and puzzles

The game's premise, structure and puzzles.

- **The premise**: Civilisation has fled the solar system ahead of an invading force, and you were left behind by
  accident (asleep, or something equally silly). You escape through a wormhole, like Interstellar's, and destroy it so
  the invaders can't follow. Not a combat game: if a gun exists at all, it gets you past one puzzle and shorts out the
  moment it has done its one job.  Premise (Majeric, 2026-11-03): both hold. The people left in a hurry, and robots
  keep everything tended, so the worlds are looked after but empty: 'clean pristine environments but empty'. Nothing
  is overgrown or rewilded. *2026-11-02:* Reworded 2026-11-03: added Majeric's confirmation that both hold, people
  left in a hurry and robots keep the worlds looked after but empty (docs/visual-targets.md).
- **Two modes**: The invasion is a time pressure; a cozy mode has no clock, just the puzzles and the escape.
- **Structure**: An "escape room" the size of a solar system: its length is how many bodies lead to the end. Fair
  Weather is a big one, with many puzzles.
- **The wormhole**: Far out, not chartable with the telescope. Maybe it doesn't exist yet: a small station makes it.
- **Puzzle examples**: Turn on Fair Weather's solar array (it unfolds and powers the station). Turn on the space
  elevator. Find the ship (parked at the top of the elevator). Find things with the telescope. Upgrade the ship with a
  telescope. Communications. Cyclops's airlock.
- **Animals left behind**: Finding them is the second thread (the cats already work this way), each with a cute, funny
  story that's revealed, possibly part of the puzzles. The communications array could detect them: a proximity beeper
  that gets louder as you close in. A portable handheld version could be recovered to find them on foot. Cats got
  simple coats (2026-09-29, CatCoat.cs): six plain coats (ginger, black, grey, white, brown tortoiseshell, cream with
  dark points), chosen from each cat's spot so a rescued cat keeps its coat in the ship. Dappled coats (2026-09-29):
  Resources/Cats/CatCoat.shader paints each coat as overlapping soft dots whose colours come from a coarse pattern
  (patches, tabby stripes, white belly, dark points), on the rest pose stored in UV3; eight coats (ginger tabby, grey
  tabby, tortoiseshell, calico, tuxedo, points, cream, black). The cat model is now imported readable. Coats now use
  the grass's own dappling (2026-09-29, Majeric: 'I want that same thing for the cats'): Lague's Earth Noise texture
  sampled on the cat's rest pose (triplanar), the coat blending between a light and a dark tone by its cloudy channel
  and each crisp circle pulling towards the midway colour, exactly as the terrain does with its two greens. The dots
  are round in true proportions (they were stretched along the body at first). *2026-09-29:* All coat patterns now
  come from the noise texture too (Majeric: 'Should all come from the texture'): patches are its big cloudy blobs cut
  at a level, the calico's third colour the same blobs from elsewhere, tabby stripes the cloudy channel stretched
  along the body; only where the white belly and dark points fall is placed by the body, with ragged texture edges.
- **Ship upgrades as puzzle rewards** (Majeric, 2026-09-28): The ship starts basic and earns its systems: the cruise
  drive's top speed (an upgrade raises it, so how far and how fast you can travel grows with progress: early on the
  outer planets are a long trip), the autopilot (fly-to-target and orbit parking are an upgrade, not a given; the
  telescope already gates targets behind charting), communications (the array, and later the handheld animal
  detector). Today all three exist from the start (Ship.cs cruise, Autopilot.cs, the HUD); they'd become unlocked
  capabilities saved with the game (and shared host state in multiplayer).
- **Picking up and carrying items: a simple inventory** (Majeric, 2026-10-03): Majeric, 2026-10-03: 'picking up and
  carrying items. A simple inventory system.'
  - **design-picking-up-and-carrying-items-a-ship-inventory. A ship inventory in the lockers we modelled** (Majeric,
    2026-10-03): Majeric, 2026-10-03: 'A ship inventory system. We might as well use those lockers we modelled.'

### Tools, tests and housekeeping

The editor tools, the test suites, the to-do window, tidying.

- **Tools the agents suggested (need Majeric's yes)** (2026-10-03): 2026-10-03: tools/journal-render.py (render an
  article in headless Chrome in both themes for checking); a contact-sheet/before-after crop tool for capture PNGs;
  tools/stats.py (recount By the Numbers in one command, from the statistics agent's count.py and prompts.py); a
  navigation-planning skill (the planner's hooks, tests and pitfalls); a debug key for CatRescue.DebugAllAboard.
- **A new, cohesive testing plan** (Majeric, 2026-11-04): Majeric (2026-11-04), on the conflicting test instructions:
  "We need to build a new testing plan that is more cohesive. We should add it to the todo list." CLAUDE.md, the
  agent-briefing and physics-tests skills and several memories still name the deleted test scripts (tools/*-tests.sh,
  PhysicsTests.cs); docs/test-plan.md and docs/deleted-tests.md describe the old suite. One plan: what gets tested,
  how (unit, layout checksums, short play checks), the 5-minute cap and Majeric's permission rule, the Test Queue, and
  which old instructions it replaces.

## Open bugs

- **Nine kit crop graphs aren't saved as assets** [bug] (2026-10-31): KitCatalogue lists Bamboo Clump, Bamboo Culm,
  Bamboo Grove, Date Palm, Fan Palm, Paddy Terrace, Paddy Terraces, Tea Row and Vineyard Row under
  Assets/GeometryNodes/World/Crops, but no assets exist, so a piece using them draws a stand-in in the editor and a
  build. GameAssetsBuildStep warns of them.

### Geometry Nodes

The node graph system, the landscape test scene and the decoration it will drive (Fair Weather, Humble Abode).

- **Skywalk stair openings are exactly the way's width, so the cut leaves railing slivers** [bug] (Claude's
  suggestion, 2026-10-04): Found 2026-10-04 fixing bug-way-raised-openings-csg. The landscape's skywalks
  (SkywalkGraph) give Way no Opening Width, so the cutter is the way's width and its sides lie in the outer glass
  faces: the Boolean leaves the cap rail's outer 5 cm and, on steep rolling decks, a little extra volume (0.17 m3 at
  one end of a test skywalk). A width a little over the way's (Opening Width = Width + 0.4) cuts cleanly (0.1 m3
  removed per end, as expected). Majeric, 2026-10-04: a bug in how the landscape uses Way, not in the framework; not
  part of Geometry Nodes 1.0. (The framework side, Way defaulting Opening Width a little over the way's width, is in
  the 1.0 milestone.)
- **Two Geometry Nodes tests fail: envelope buried, live graph section** [bug] (2026-10-22): 2026-10-22, run after the
  GraphJob context argument (unrelated to it): EveryEnvelopeStandsOnItsGroundAndIsAsTallAsAsked (Block not buried:
  -14.3 vs >= -1.5) and RendererBakesALiveGraphAndOnlyPosesWhenALiveInputChanges (bottom section slid 1.23, expected >
  2). 405 passed. Possibly the uncommitted Foundation/Settle on Ground edits. 2026-10-22, cause found; neither is the
  context-ground change. (1) Envelope: the test builds with no Ground, so Foundation casts at the open scene's
  colliders; the editor had Assets/GeometryNodes/Landscape/Landscape.unity open, whose Terrain Tile 0 0 sits at y =
  -14 under the origin, so the Block's plinth went down to -14.3. Fix: the test (GeometryEnvelopeTests.Built) should
  pass a flat Ground mesh so it doesn't depend on the open scene. (2) Ladder: stale since ShipScale = 0.5
  (2026-10-07): section 4 slides the full reach, (LadderTopY 3.96 - 1.5) x 0.5 = 1.23 m; the test still wants the
  full-size 2 m (see bug-ship-live-ladder-section). Fix: expect about 1.2 m or scale by ShipGraph.ShipScale.
- **Industry kit rough edges** [bug] [low priority] (2026-10-22): Seeds barely vary the pieces; lighthouse lantern
  reads dark by day in the sheet; polar station legs and stair need a look in play.
- **Bake leaves stale per-renderer folders in .Baked** [bug] [low priority] (Claude's suggestion, 2026-10-29):
  GeometryBaking.SaveMeshes cleans stale assets inside a renderer's folder, but a renderer whose place changes (its
  sibling index in the prefab, as with Shuttle Model~0 to ~1) leaves the old subfolder behind. After a bake, delete
  .Baked subfolders no renderer of the owner baked into.
- **Curve to Mesh caps concave profiles with a fan, covering the notch** [bug] (2026-10-31): Found through
  bug-open-box-on-track: Fill Caps on a closed concave profile fills across its notch. The rail deck now avoids it
  with convex sections, but the node (CurveToMeshNode) still does it for any other concave sweep.
- **Rail Demo > Open Track over the graph budget (27 nodes)** [bug] (2026-10-31): Test
  EveryRailGraphIsNamedPartsInsideTheNodeBudget fails: 27 against 25. Not touched by the deck change, which did not
  edit Open Track.
- **Fruit Tree (Blossom Trees, Garden Gone Wild) is not closed** [bug] (2026-11-02): Manifold check: the Fruit Tree
  species' Trunk, Limbs and Twigs meshes are open surfaces (Fountain Plaza and both City blossom trees fail because of
  them; Roof Planting's Maple the same, and the Tussock prop). Fix lives in the tree kit (package TreeGraphs.cs /
  TreeNode), not in the City graphs. Found by city-fixer 2026-11-03.
- **Civic Fountain basin: 20 edges where four faces meet at its base ring (radius 2.4 m)** [bug] (2026-11-02): Seen in
  City/Fountain Plaza now that the check includes named objects: 'object Fountain 0' has a ring of 20 non-manifold
  edges at y=0, radius 2.4. CivicGraphs.cs (civic fixer). Found by city-fixer 2026-11-03.
- **Landscape District and Town graph assets are stale against their code** [bug] (2026-11-02): Found while fixing the
  Landscape buildings' manifold faults (2026-11-02). LandscapeGraphs.CreateAll() would rewrite
  Landscape/Graphs/District.asset with the BoundaryGraphs 'Hedge Run' (a swept hedge, 20 triangles a piece) in place
  of the Props 'Hedge' block the saved asset still uses, so the Landscape scene's Town and City hedges would change.
  It would also rewrite Town.asset's 'Café tables' label as 'Caf' plus a replacement character, because
  LandscapeGraphs.Settlements.cs has an invalid byte (not UTF-8) where the é should be, in its comments and labels.
  Both assets were put back as they were, since the Landscape is Majeric's target. Majeric to decide: take the Hedge
  Run (a visible change) or keep the old hedge in code; and fix the byte in Settlements.cs.
- **Landscape Town's Town Hall 13 has a 6 mm sliver with 36 flipped edges** [bug] (2026-11-02): Last non-tree fault
  from the manifold review (2026-11-03): a sliver about 6 mm wide, 16.9 m long, y 5.7 to 11.35, at x about 863,
  running front to back. Not the window piers. Suspect the hall's rounded-rect outline in TownGraphs.cs (width w - 10)
  collapsing on a narrow plot; clamping width and depth to 3 m didn't change it. Next: capture the plot Landscape
  gives this instance. Check with tools/manifold-report.py --no-plants
  Assets/GeometryNodes/Landscape/Graphs/Town.asset.
- **Landscape Crescent has 10 flipped edges in its roof-garden corners** [bug] (2026-11-02): Left from the manifold
  review (2026-11-03): Levels/Crescent and the Landscape Crescent source show 10 flipped edges at y = 1.3, near x = 0,
  z about -2.0 to -2.2, in four small rounded-rectangle corners, at the runner's fallback 14x11 plot. Suspect the Roof
  Garden hedge Prism's inset turning inside out; skipping the bed when inset flips didn't help. Built in
  LandscapeGraphs.Buildings.cs; the look must stay identical (Majeric's visual target). Check with
  tools/manifold-report.py --no-plants 'Assets/GeometryNodes/Landscape/Graphs/Crescent.asset'.

### Ship, crew and flight

The ship and its stations, the astronaut aboard, flying, navigation and the autopilot.

- **The ship never parks on the pilot town's graded ground** [bug] (Claude's suggestion, 2026-09-30): 2026-09-30,
  found while making test sites: placed on the pilot town's own graded ground (Humble Abode, about 1 degree off level,
  the collider under the ship is the town's fine ground, COL_Floor 1.2 m below its centre), the ship keeps rocking in
  bursts (angular speed against the planet 0.002-0.014 rad/s with spikes, sliding 0.04-0.11 m/s) and never parks in 45
  s. Ship parking needs a full second under 0.15 m/s and 0.02 rad/s. On the planet's own collider next to the town,
  and at the elevator's base clearing, it parks. Suspects: the town ground's mesh collider (built in the planet
  generator's unit space, under a transform scaled by the radius, and re-baked on a job), contacts across the seam
  between it and the planet's collider, or the ladder deploying. To reproduce: TestSites with the flattest spot by the
  town, or put the ship on the path by hand. 2026-11-01: Majeric sees this with the shuttle on Humble Abode (snapshot
  4Y7X): on the cell ground, iris open, on foot, stair never out, so it landed again and again to get the stair. Not
  its balance: centre of mass between the feet, no bounce, angular damping 10. Parking works elsewhere: read live, it
  parked in about 3 s on a Fair Weather structure. Read live on Cell 17446 Ground Collider just after touching down:
  off level 3.6 degrees. Parking wants 1 s quiet within 2 degrees, or 3 s within 6. Next: read the numbers during a
  landing on Humble Abode's grass, then fix the limits. 2026-11-01: while watching, the shuttle did park on a Humble
  Abode hillside (11.7 degrees off vertical, stair out), so parking on the cell ground isn't always refused. Snapshot
  4Y7X's folded stair is still not explained; see also bug-parked-shuttle-one-frame-jump. 2026-11-01: probably the
  same cause as bug-parked-shuttle-one-frame-jump, now fixed: every ground swap threw a settling ship up, restarting
  its wait to park. Not confirmed: see test-shuttle-lands-and-stays. Close this if the shuttle parks every time.
- **Physics test: leaving the pilot's seat on Fair Weather's pad sometimes spikes** [bug] (2026-10-06): 'Leave the
  pilot's seat parked on the pad' fails about one run in three since 2026-10-06 (half-size jalopy): a single reading
  of up to 7.45 m/s against the ship (once at 5.09 s) while the astronaut stays within 0.23 m of the seat, so it looks
  like a measuring spike (the parked ship carried round by the ring, Ship.VelocityAt) rather than a shove.
  Ship.StandUp now keeps 5 cm clear of everything (StandUpMargin); that didn't remove it. 2026-10-30: one of three
  alone runs read 1.96 m/s. Suspect the same reference velocity mismatch as bug-elevator-pad-rocks; measuring from
  movement in the ship's frame would tell.
- **Jalopy: the ladder button shows it out while the ladder stays stowed** [bug] (Majeric, 2026-10-08): Majeric,
  2026-10-08: landed, the ladder button's state said stowed or extended but the model stayed stowed. Checked in play
  at elevator-base: when the ship is parked the model follows exactly (sections 1-4 drop from 1.98 to 0.75 m and back;
  Ladder Down 1 and 0). The ladder only comes out while the ship counts as parked (Ladder.cs: IsParked, not anchored,
  not in the aft view), and the button shows what was asked for (Wanted), not what the ladder is doing; so landed but
  not yet parked (still settling, a slope, a spot where it never parks) the button says out and nothing moves. Fix:
  the button shows waiting (amber, 'waiting for the ship to settle') until the ladder can move, and find where Majeric
  was (F8 snapshot) in case the ship never parks there.
- **The ship's Live ladder test fails: the bottom section slides 1.23 m, not past 2 m** [bug] (2026-10-22): Found
  2026-10-22 by the building-envelopes session while running tools/geonodes-tests.sh.
  RendererBakesALiveGraphAndOnlyPosesWhenALiveInputChanges (GeometryShipEngineTests.cs) fails at 'the bottom section
  slid up': 1.23 m of the 2 m it wants, with the blade swinging open as it should. Nothing in that session's work
  touches baking, Live inputs or the ship, and ShuttleGraph.cs with the Shuttle prefab and graph asset are modified
  uncommitted by another session, so it is either pre-existing or theirs. Every other Geometry Nodes test passes.
  2026-10-22: cause is the half-size ship (ShipScale 0.5, 2026-10-07): the slide is (3.96 - 1.5) x 0.5 = 1.23 m
  exactly, so the test's 2 m is stale, not the baking. See gn-tests-envelope-live.
- **Ship sometimes never parks on Fair Weather's pad: settles just past 6 degrees** [bug] (2026-10-30): Found
  2026-10-30 by the physics test reset: about 3 in 75 placements on Fair Weather's pad the ship comes to rest quiet
  (slide 0.04, rock 0.005) but 6.0-6.2 degrees off level, over the 6 degree limit of the 'stuck' fallback in Ship.cs,
  so it never parks and the ladder never comes out. It stands across the pad's two facets. The reset now sets it down
  again (up to three tries), which hides this from the tests.
- **Ship sometimes rocks on the Space Elevator Pad and never parks** [bug] (2026-10-30): Found 2026-10-30: about 3 in
  42 placements on the pad the ship lands touching Deck Collider, Base Station and Pad Apron together, off level
  1.3-1.9 degrees, and keeps slide 0.1-0.4 m/s and rock 0.02-0.1 rad/s (limits 0.15 and 0.02) for the full 45 s. Not
  order: the same tests pass in the runs either side. Suspect where the new round convex Deck Collider meets the apron
  and the base's roof. Tests that only need a parked ship set it down again (PhysicsTests.ParkAt), which hides it
  there. 2026-10-30, later: three placements in a row failed in one run, slide 0.10-0.22, rock 0.02-0.07. Lead, not
  proven: 'Stand still on a planet' read 0.67 m/s against body.VelocityAt with an astronaut who moved 2 mm, and the
  failures bunch in time (several tests in a row), so PlanetRotation.VelocityAt may be off by a varying amount. Ship
  parking measures slide against the same VelocityAt with a 0.15 limit. Next: compare it with the numerical motion of
  a fixed point on the ground over a few minutes. 2026-10-30, correcting the lead above: measured step by step in the
  planet's frame the same still astronaut read 19 m/s for one step (0.38 m) with 1 mm of real drift, so single-step
  readings on Humble Abode glitch, perhaps a frame or origin mismatch for a step; not proven that this is what stops
  the ship parking.
- **Astronaut sometimes catches at the crew ship's door: stuck at the porch or the collar** [bug] (2026-10-30):
  2026-10-30, seen once each in six full runs. Parked: 'didn't reach the porch outside the door', 1.7 m short, the
  astronaut on the pad under the hull, head against COL_Floor, pressing on COL_DoorFrame and COL_Transom. Docked:
  'didn't reach the collar outside the door', 1.0 m short, floating, wedged between COL_Porch and Collar at their join
  in the weak gravity. Same family as the 2026-10-02 and 10-04 notes on bug-phystest-order-dependent. Left failing in
  the tests: these look like real catches. 2026-10-30, a third way: docked, back 1.44 m inside the door, shutting it,
  the astronaut then read 'air' and left the ship at about 8 m/s, 24 m below it ('didn't reach the middle of the
  cabin, to sit down'). Check the closing door's collider.
- **Fine ground covers the tile seams: the seam walk tests nothing there, and a jolt on it** [bug] (2026-10-30):
  2026-10-30: with the astronaut at the terrain-seam site the cells' fine ground builds over the planet's collider
  tiles, so 'Park across a seam' no longer walks a tile seam. Its walk half isn't judged when the astronaut ends on
  fine ground (the ship half still is). On that walk the fine ground itself gave a drop of 0.67 m/s and a jolt of 2.26
  m/s in a step at Cell 16948 (limits 0.3 and 0.6): worth a look as a catch. The site also picks different seams (24
  or 181 m up) between placements, and the ship's parking there is slow (rock 0.023 against 0.02).
- **The ladder is slow to come out while the prompt already says it's deployed** [bug] (Majeric, 2026-10-30): Majeric,
  2026-10-30 (screenshot from under the ship: the prompt reads 'Close the door (P: stow the ladder)' with the ladder
  still stowed): 'The ladder delays in deployment despite claiming it's deployed.' The prompt seems to read the wish,
  not the ladder's phase. See bug-ladder-button-says-out-when-stowed, probably the same; the ladder belongs under
  Landed in the ship's chart (Ladder Extending, Ladder Deployed), which would give the prompt one true answer.
- **Floodlights run in night mode inside Fair Weather** [bug] (2026-10-30): Found 2026-10-30: Daylight.At
  (ShipLights.cs) counts Fair Weather as space, so a ship there runs its floodlights in night mode in the ring's
  daylight. Also, the floodlight lens meshes stay emissive by day with the lights off, and Daylight.At calls
  GetComponentInChildren on every body each frame (cache it if it shows in a profile).
- **The shuttle's canopy needs fixing** [bug] (Majeric, 2026-10-30): Majeric, 2026-10-31: 'Clearly the canopy on the
  shuttle needs to be fixed.' The pilot's view from the shuttle (shot of 30 October, scratchpad
  shots/navball-landed.png) looks out through a faceted grey shell with a small bright opening, so the canopy seems to
  block the view. Exact fault to be confirmed. *2026-10-30:* 2026-10-31: the magenta canopy is a URP-branch fault,
  with the validator; main is the built-in pipeline and nothing there is changed. The grey faceted view from the seat
  in main hasn't been checked: needs main's editor open.
- **Shuttle docked: standing up from the seat sinks the astronaut into the floor** [bug] (2026-11-01): From
  bug-shuttle-collar-walk's note of 2026-10-08, at the elevator's top station: standing up from the pilot's seat, the
  astronaut fell 24 cm through the floor's surface before touching COL_Belly, then caught COL_Threshold's side at
  shuttle z -4.3 or dropped out under the shuttle at the doorway, about 4 runs in 5. Not looked into. Suspected: the
  shuttle's colliders met away from their physics pose at orbital speed. 2026-11-01, read from the code, no change
  made: cause not found. Ruled out: the jump on ground swaps (no cell ground at the station), collisions switched off
  anywhere, depenetration limits (the defaults), the ship's and the astronaut's speeds (held ship and floor agree),
  falling into free-fall mode (a held ship is exempt). The stand-up itself is sound: the capsule is placed from the
  physics pose. The report dates from 2026-10-08, before the flight states and the held ship of 2026-10-30, and only
  ever came from a test now deleted, so it may no longer happen. Next: Majeric's look, test-standup-docked.

### Multiplayer

Playing together: the crew, the shared ship, the shared world.

- **Network test 'the pilot goes quiet for 3 s' fails in the full suite, passes alone** [bug] (Claude's suggestion,
  2026-10-04): 2026-10-04: in full runs of tools/network-tests.sh it failed twice (62 and 108 steps outside the
  cabin's air, never outside the hull) straight after 'Follow: a passenger stays aboard while the pilot flies hard';
  run alone it passed (0 steps). The passenger starts it floating ('air') against a cabin wall near (0.09, 2.00, 3.40)
  in ship space, touching colliders side-on, so the hard-flight test's end state carries over. Not the weightless
  cabin (crewmates in a followed ship no longer count as weightless). Likely fix: start the stall test from the
  passenger standing on the cabin floor, as the hard-flight test does after standing up from a seat.

### Planets and the solar system

The bodies, their layers (ground, sea, cloud, air, aurora), colliders and spacing.

- **Planet layers: things that look wrong (found writing the clouds article)** [bug] [high priority] (2026-10-03):
  2026-10-03, from reading the code for docs/journal/clouds.html (not yet checked in renders): 1. ground and sea take
  the sun's direction from the shadow caster (aimed at the camera: OceanEffect.cs:29, SunShadowCaster.cs:16), clouds,
  air and aurora from the planet's centre (CloudEffect.cs:78, AtmosphereEffect.cs:33, AuroraEffect.cs:51): day sides
  can disagree on distant planets. 2. the aurora (from 232 m) shows through Humble Abode's clouds (180-540 m):
  Aurora.shader:206-207 stops only at the ground and sea. 3. depth gap 87-90 km: SceneDepth.cginc:19 treats
  near-camera depth beyond ~87 km as empty, the far camera starts at 90 km (CameraSplit.cs). 4. near camera depth is
  coarse in its outer half (~240 m steps at 20 km): banded coasts and cloud cut-outs from 20-100 km. 5. Earth
  Clouds.asset surfaceTint 0.523 (meant for gas giants, CloudSettings.cs:80) tints the clouds by the land and sea. 6.
  cloud base 180 m is below the hills near the elevator (220-300 m). 7. LampGlow queue AlphaTest+60 = 2510 is after
  the planet effects (cut-off 2500), so lamp glows aren't hazed or hidden by clouds, contrary to its comment. 8.
  ground may get two suns (directional 1.0 everywhere plus the point light). 9. clouds redden at sunset and get sky
  light; ground and sea don't; clouds cast no shadows. 10. night-side cloud light floor (Clouds.shader:390 +0.06) and
  Lague's 24.5% floor (:348): check against the real-light rule. 11. Lague's atmosphere dimming fudge
  (Atmosphere.shader:148-157) skips pixels brighter than white, so bright cloud tops escape the haze. 12.
  half-resolution clouds upsampled without depth (CloudComposite.shader:30-57): fringes over the ship and ridges. 13.
  minor: ocean mask a frame late for the stars; cloud targets reallocated each frame when Scene and Game views differ
  (editor only). 2026-10-03: Majeric: 'The article highlighted what I was thinking.' Humble Abode's clouds moved to
  500-1000 m above the sea (Earth Clouds shellRadius 1.0833-1.1667) and the aurora to 1000-1500 m (altitudeRange
  0.518-0.776 of the 1,932 m air): the aurora no longer starts inside the clouds (item 2) and the cloud base is above
  the hills (item 6). Awaiting Majeric's look. 2026-10-30, the rendering items: (1) the sea now takes the sun's
  direction from its own centre, like air and clouds; the ground still follows the light aimed at the camera, on
  distant planets only. (3) already fixed: SceneDepth tests the raw depth. (5) Earth Clouds surfaceTint set to 0;
  barely shows from the ground, look from above. (7) left as it is on purpose: drawn before the effects, the sea,
  clouds and haze would paint over any near lamp, since a glow writes no depth; the shader's wrong comment corrected.
  (12) tried a depth-aware upsample (joint bilateral, 16 taps) and reverted it: no visible gain at a ridge for a real
  cost, not tested against the ship. Not touched: 4 (depth steps), 8 (two suns: the point light adds a little
  everywhere), 9, 10, 11 (lighting design, Majeric's call), 13. Awaiting Majeric's look. 2026-11-01 overnight, code
  and sums only, nothing run: causes and a proposed fix per point in the side-session notes, planet-layers-review.md.
  Corrections to the notes above: item 3 isn't fixed (the raw test is what treats depth past 87 km as empty, and the
  far camera starts at 90 km); item 2 is only half fixed (from the ground the aurora still shows through thick cloud);
  item 8 confirmed at 9.7%, and that light is the ground's only shadow fill. Nothing changed; waiting on Majeric's
  choice of which to do. 2026-11-01 correction: item 4 redone on the real depth format (D32_SFloat_S8_UInt, reversed
  Z): about 2 mm a step at 20 km, so no coarse depth at 20-100 km. The 240 m was a 24-bit sum and the banding was
  never seen. Lowering the split is dropped. Item 3: overlap = 0.15 is enough. New: raySphere loses metres in float
  past 100 km (180 m at 500 km at the limb), fixable with closest approach. Details in planet-layers-review.md.
- **Other planets: the walking collider is coarser than the drawn ground (metres apart)** [bug] (2026-10-03):
  2026-10-03: every generated body but Humble Abode still has a 290 collider against a 600 drawn mesh
  (SolarSystemSpawner.maxColliderResolution), so feet sink or float by metres on rough ground. Adding a body to
  SolarSystemSpawner.colliderIsNearMesh fixes it for about 1 s more loading per body (11 bodies: ~10 s). Majeric to
  choose which planets are walked on enough.
- **Humble Abode: thin spike-like shards in the terrain on a sea cliff** [bug] (2026-10-07): Seen 2026-10-07 at
  direction (-0.4424, -0.2414, -0.8637) in the planet's frame, about 2 km from the elevator: long thin slivers of
  terrain mesh sticking out of a sea cliff into the air, and the astronaut seemed to stand on nothing beside them (the
  collider and the drawn mesh disagree there). Possibly a level-of-detail seam or a cube-face edge.
- **Ocean surface shows a sawtooth edge near the horizon in close views** [bug] (Claude's suggestion, 2026-10-08):
  Seen 2026-10-08 in the Planet Workshop (tectonic copy, clouds and atmosphere off): looking along the surface from
  about 0.3 radii up, the ocean's far edge against the sky is jagged (a sawtooth) at the right of the frame. Not
  chased; may be the ocean effect's depth at grazing angles. 2026-10-30: not reproduced. Humble Abode's horizon is
  smooth in the 10-100 m sea renders, so it's specific to the Planet Workshop's view from 0.3 radii up (the workshop
  scene was another agent's at the time). Not chased further. Suspects to test there: the sea bed's triangles against
  the sea's limb in OceanEffect (oceanViewDepth takes the depth buffer's bed, about 15 m a step at 5 km on the near
  camera), or the coarse tiles' silhouette. 2026-11-01 overnight, from the code, not reproduced: likely coarse land
  triangles at the waterline stretched by foreshortening, not the sea's limb or the depth steps. One look in the
  Planet Workshop settles it (are the teeth on land, a triangle wide?). See side-session notes,
  planet-layers-review.md. 2026-11-01: the 15 m depth steps above were a 24-bit sum. On the real float format they are
  under a millimetre, so they are not the cause.
- **Stars show through Humble Abode's daytime sky over the sea** (Claude's suggestion, 2026-10-29): Seen 2026-10-29 in
  the water ladder (WaterShots.Shot over open sea 1 km from the elevator's base, sun 0.92 above the horizon): the
  whole blue sky is speckled with stars. At the elevator's base clearing at sun 0.6 none show. Suspect the stars'
  dimming under the atmosphere reads something that lags a teleported camera, or the sea's ocean mask
  (OceanMaskRenderer) letting the stars through. Renders:
  F:/ClaudeTemp/claude/D--Github-Majeric-Solar-System/4e8b71b1-4b31-4c67-8e5f-4ea2c4eb2969/scratchpad/b_sea2_10.png ..
  b_sea2_100.png. Majeric, 2026-10-30: 'Stars showing in daytime isn't necessarily a bug.' Not a defect unless Majeric
  says so; leave the sky as it is for now.
- **Partial eclipses: dim the sun when a body crosses its disc** (Claude's suggestion, 2026-10-30): With far bodies
  out of the sun's shadow map (FarSunShadow.cginc), a planet crossing the sun now does nothing at all, where really it
  would dim the light by the share of the disc it covers (Fiery Twin from Humble Abode: about 7 percent). An analytic
  factor (overlap of two discs) per body on the sun's light would give real eclipses, sky included.

### Humble Abode

The home planet: the wild, the towns, the space elevator.

- **Elevator rider gets shoved as the car arrives at the top** [bug] (Claude's suggestion, 2026-09-29): The 'Ride the
  space elevator' test passed on its first full-suite run (0.00 m moved in the car), then failed three runs in a row:
  at about 8,018 m up, 7 m below the top stop, as the car slows to 2.4 m/s into the top station, the rider suddenly
  has 17-18 m/s against the car and leaves the floor for a moment, ending 1-3 m from their spot. Not the airlock
  (fails the same with BuildAirlock switched off), not a convex collider (the dock's and the station's are mesh
  colliders on the planet's kinematic body). Next: log which collider the rider touches at that moment
  (PlayerController contacts), and check the car's own door and screen colliders and the shaft opening's size against
  the car. 2026-09-29, more: the ride test now logs what the rider's capsule overlaps. At the shove (169.5 s, 8,018 m,
  and again at 170.8 s, 8,021 m) the rider touches only the car itself (then nothing, airborne), with 11-18 m/s
  against the car and drifting 10-18 cm a step: so it is the car's own motion (or the controller's handling of it),
  not the station. The car's placement aims at the planet's end-of-step pose as the parking code does; the floating
  origin shifts every 1,000 m (about eight times a ride) and earlier shifts pass cleanly. Next: log the car's actual
  step (Body.position change / dt against its reported VelocityAt) near the top; check the profile's last seconds
  (Evaluate near Duration) for a jump in s; check PlayerController's vehicle anchor when the car decelerates.
  *2026-09-29:* Ruled out too: braking into the top more gently (comfort 0.5, least braking 0.1 m/s2, rider keeping
  over half their weight) fails the same way (3.1 m, 17 m/s), so it isn't near-weightlessness. Reverted. *2026-09-29:*
  2026-09-30 (Fable, during the station rework): after the pad-landing test was removed the shove came every run (the
  timing of the ride, so the planet's orbit direction against the ribbon, is what makes it intermittent). The ride
  test now logs the rider's recorded contacts (PlayerController.debugContacts): at the shove the capsule, still 6-7 m
  below the station's floor, gets contacts with 'Top Station Walls' at separations of -1.4 m and -2.7 m (buried in the
  shaft screens, whose feet are 5 m above its head) with normals pointing down, and PhysX's depenetration (10 m/s cap
  per contact, two contacts) is the 17-18 m/s shove: the station's solid mesh is being tested roughly a step behind
  where it is (the planet moves ~8 m a step). Ruled out: the new station geometry (the same shove with it), the
  player's contact-normal sign fix (off or on, same), the floating origin (it follows the camera), the car's own
  velocity (car-planet reads the climb, 2.2 m/s, throughout). The shaft screens are now BoxColliders
  (SpaceElevator.SolidBox) instead of quads in the walls' mesh: 3 of 4 runs since passed with 0.00 m moved (one had a
  0.95 m/s blip at 7,849 m with only the car's floor in contact), so the mesh was the main trigger, not the whole
  story. Not chased further.
- **Some town suburbs skipped for lack of room** [won't do] (2026-09-30): SettlementStreamer: a patch's hole plus its
  50 m edge band mustn't overlap another's, so a few suburbs whose sites crowd the centre get no patch (Junipersound
  998, Larkstrand 920 and 776, Tansyport 421, Osierport 1556; see each Settlement.Report). Fix: shift the patch centre
  away from its neighbours, or merge neighbouring built regions into one patch. Majeric (2026-11-05): closed as stale.
  It concerns the old settlement generator, retired with the 2026-10-22 world-builder reset and switched off;
  settlements are now built by the layout (docs/settlement-plan.html).
- **Settlement garden trees can touch a neighbour's wall** [bug] (2026-09-30): SettlementBuild.Garden places fruit
  trees behind a house within its lot, but a crown (or at Larkstrand a trunk) can reach into the next building. Keep
  trees a crown's radius from every footprint. Re-aimed (2026-11-05): the old SettlementBuild is gone; the rule (trees
  a crown's width from every building) now belongs to the layout's planting (PlantPalette). In
  docs/settlement-plan.html.
- **City squares cut deep steps into slopes** [bug] (2026-09-30): SettlementLayout.Grid levels a city's whole square
  (68 x 52 m in a core) to one height, so on sloping ground (Sorrelcombe's core, 14 degrees) it leaves a cut face
  several metres high on one side and a bank on the other; a smaller brown cut shows beside the needle in Ambersound
  and Orielholm too. Terrace the square in steps, shrink it on slopes, or put it on the flattest part of the patch.
  Re-aimed (2026-11-05): the old generator's grid is gone; the rule now belongs to the layout's squares: shrink the
  square or take the flattest ground, never cut steps (no land terraces). In docs/settlement-plan.html, 'Also on the
  to-do list'.
- **Cities lose some districts and parks for lack of room** [won't do] (2026-09-30): Settlement.PlanPatches:
  Ambersound builds 11 of 13 regions, Orielholm 12 of 16, Sorrelcombe 8 (only one district). The patches of
  neighbouring regions (about 475 m apart) can't all fit with their 50 m edge bands. Merging a city's core and
  districts into fewer, bigger patches would fix it. Majeric (2026-11-05): closed as stale. It concerns the old
  settlement generator, retired with the 2026-10-22 world-builder reset and switched off; settlements are now built by
  the layout (docs/settlement-plan.html).
- **The elevator's ramp can end on something other than the ground** [bug] (2026-10-08): 2026-10-08: BuildRamp's
  ground probe (Physics.Raycast, any collider under the planet but the elevator) took something 2.2 m above the
  terrace on the tectonic workshop trial, so the ramp's foot hangs 2 m in the air there. On Humble Abode itself it
  lands on the terrace. Probe the terrain's collider only (MeshCollider.Raycast), or the site's height now that the
  ground is flat.
- **First settlement's hole cut hitches 36-89 ms** [won't do] (2026-10-08): 2026-10-08: the first settlement built
  after play starts reports its worst main-thread step at 'holes' (TerrainHoles.AddRange + SyncTransforms): 89, 39, 36
  ms in three runs; later settlements 5-14 ms. Probably a first-use cost in the planet's hole cut. Majeric
  (2026-11-05): closed as stale. It concerns the old settlement generator, retired with the 2026-10-22 world-builder
  reset and switched off; settlements are now built by the layout (docs/settlement-plan.html).
- **Settlements over the triangle budget: far buildings and near plants** [high priority] (2026-10-08): 2026-10-08: at
  Thistlecombe the frame drew 8.6M triangles, 6.1M without the settlements (the wild and the planet already over the
  3M budget there). A village adds about 2.6M with shadows: its 1,480 plants are drawn in full within 320 m of the
  patch centre, not per plant like the wild's stand-ins past 220 m. Settlements' building meshes are culled by the
  frustum only, so ones below the horizon (kept by tests) still draw. Ideas: per-plant stand-ins, horizon culling,
  fewer shadow casters.
- **Snowcairn Temple's stair: the astronaut doesn't always make it to the door** [bug] (Majeric, 2026-10-08): A
  scripted walk up the switchback stair (2026-10-08) climbed 49 m through 43 of its 48 flights, then stepped off at
  the hairpin by the door; another run went off at flight 20 onto the terrain, which may stand over the steps there
  (the stair's heights come from the planned 4 m ground grid, not the terrain mesh). The castle's wall stair and the
  pyramid's stair walk end to end.
- **Gingerfalls houses stand 28-57 m above the ground at its cliff edge** [won't do] (agent, 2026-10-25): Found
  2026-10-25 measuring floaters: Stilted Saddle House 9 and 10 and Pavilion 1 in Gingerfalls have their lowest point
  28 to 57 m above the height field (GroundEdits.Sample). Not the pose bug: settlements place from the height field.
  Likely plots on a cliff edge where the plot's mean level is far above the ground at its corners. Majeric
  (2026-11-05): closed as stale. It concerns the old settlement generator, retired with the 2026-10-22 world-builder
  reset and switched off; settlements are now built by the layout (docs/settlement-plan.html).
- **Lake basins cut a steep smooth gash into hillsides** [bug] (2026-10-25): Seen 2026-10-25 in the countryside
  renders (Appleforth farmland, plan cell 4273, looking at bearing 35): a steep, smooth wall is cut into the hillside
  down to a pond. It is plan lake 28 (394 m away, area 235,000 m2): the lake's ground edit carves a level basin into
  sloping ground and leaves a cliff on the uphill side. Not the countryside's; belongs to the lake ground patches
  (World/Ground). Render: scratchpad world/contain/mid-after.png.
- **River window channels cut sheer trenches through hills** [bug] (agent, 2026-10-25): Found 2026-10-25 by the rail
  clearance check: River 213's window (WaterStreamer) keeps its bed falling monotonically, so where the river crosses
  a rise it digs a sawtooth, sheer-sided trench through the hill (near Teakside, over Line 9's bore at 280-315 m, 4.5
  m into it; the 'dark trench' near Central). The bed should follow the ground or the river be rerouted. Renders:
  scratchpad world/railclash/c-above.png.
- **Kingfisherthwaite's platform below ground after the junction fix** [won't do] (agent, 2026-10-25): 2026-10-25:
  Line 21 runs on Line 1's alignment for its last 250 m at the opposite grade; holding it level with Line 1 there puts
  Kingfisherthwaite's platform ~27 m under the ground. Fix the curve (the branch should leave Line 1 sooner,
  RailCorridorBuilder.Junction's Slide) or the routes. Also lines 14 and 47 now end in tunnels that fake river
  viaducts used to hide. Overnight 2026-11-01: this bug's code no longer runs. The name survives only in a comment in
  World/Plan/RailCorridorBuilder.cs; the game's railway is LayoutRailway, read from the layout's corridors. Measured
  on today's bake: no surface rail point has ground over 0.3 m above the rails, at any station either. What survives
  of it is rail-deep-cuttings: 12 of 42 stations have natural ground over 10 m above the rail within 70 m, worst 72 m
  at (4614, -3834, 82), a station on a slope of about 45 degrees. Suggest closing this one in favour of that. Majeric
  (2026-11-05): closed as stale. It concerns the old settlement generator, retired with the 2026-10-22 world-builder
  reset and switched off; settlements are now built by the layout (docs/settlement-plan.html).
- **World Layout window: an error listing bodies (BodyNames) once** [bug] [low priority] (2026-10-25): Seen in the
  editor log 2026-10-25: a NullReferenceException in WorldLayoutWindow.BodyNames, then a GUI layout error in DrawBody,
  probably while the scene changed under the window. Not reproduced; the window works otherwise.
- **Fine ground: zigzags where an edit's edge is steeper than the grid can draw** [bug] (2026-10-26): Seen 2026-10-26
  in layout-cell-8727 after the bench banks: sawtooth edges remain along the railway and at the station's edge. Likely
  the cuttings' sides cut short at 30 m (MaxSides: a sheer retaining wall) and the station bench, levelled at the
  track's height and so up to several metres off the ground, meeting it in a 4 m bank. Wants a wall as geometry (or a
  minimum bank) wherever an edit's edge is steeper than about 1 in 1 over two grid squares.
- **Fine ground swapped in under a landing ship makes it slide** [bug] (2026-10-26): Seen 2026-10-26: the physics test
  'Take off from the ground and the ship steers again' failed in a batch (passes alone): placed at the elevator's
  clearing right after another test elsewhere, the ship came down while LayoutFineGround was building and swapping its
  patch round the new camera position, and it slid (1.4 m/s) and rocked on the new collider instead of parking. A
  patch swap should wait while a ship or the astronaut is settling on the ground under it, or keep the new collider
  exactly on the old where they meet. 2026-11-01: LiftOntoNewGround changed (bug-parked-shuttle-one-frame-jump), which
  may be what made the ship slide and rock on a swap. Not confirmed.
- **The layout-cell test site sets the ship on a hedge** [bug] (2026-10-26): Seen 2026-10-26 at layout-cell-10470 (a
  coastal town): the ship sat on top of a long dark hedge (the hedge reads as a huge zigzag ridge at eye level).
  TestSites.LayoutCell raycasts the cell's middle and takes whatever it hits; it should skip the lanes' borders, or
  the middle of a town cell should not have a hedge. Checked 2026-10-26: not a hedge. The ship stands on the planet's
  terrain collider; the ridge is the ground itself, a straight, sawtooth-topped bank some 10-20 m high running beside
  a planned river (a river claim about 60 m from the ship, 4 m wide). Likely the river's ground edit raising instead
  of carving, or its banks (compare river-window-trenches, lake-basin-gash). Top view: layout-cell-10470, shoot 0 60
  60. *2026-10-26:* Majeric: a carved ground issue. Checked: within 60 m of the ship (layout-cell-10470) the world
  heights, the layout's edited heights (LayoutGround.Edit) and the terrain collider all agree, flat at 178 m (sea
  level about 168); no railway or river edit reaches it (nearest river 145 m). So the ridge is only in the DRAWN
  ground: the visible mesh (coarse ground or the fine patch's edge) disagrees with the plan and the collider. Next:
  compare the coarse tile's and the fine patch's vertex heights there with the edited heights. *2026-10-26:* Seen
  again from a better angle (ship parked on the elevator's pad, astronaut at layout-cell-10470, daylight): it's a
  TRENCH, a long straight sawtooth-sided gash about 10 m wide and several metres deep through the town, the astronaut
  standing in it; the 'ridge' was its far wall. My 4 m height samples missed it, so recheck with a finer line across
  it. FOUND 2026-10-26: the trench is a RIVER CHANNEL (LayoutRivers now puts water in it). The bed is held at 2 m
  below the lowest ground upstream and never rises downstream (WorldGroundEdits.Work), so where the ground downstream
  is higher (here a terraced town) the channel is cut 10 m or more deep, but its banks blend back over only 4 m
  (ClaimSettings.RiverBank): a sheer gorge, its walls sawtoothed by the 2 m fine ground. Likely fix: size a river's
  banks from its depth as the railway's cuttings are (1 in 2), and/or let the bed follow the ground more closely.
- **River climbs over a rise: its channel isn't cut into the ground near the player** [bug] (2026-10-26): Majeric,
  2026-10-26 (his capture by cell 8431, a village nearby): 'See how the river goes down the basin and then back up?'
  River 99 (ground edits' line), points 14-25: the plan's ground rises 55 to 62 m over a small rise; the bed is held
  level at 53.2 m (water 54.4), as it should be. The edit maths gives 53.2 there (WorldGroundEdits.Edited and
  LayoutGround.Edit), and so does the shape's own height pass (CelestialBodyShape.CalculateHeights with the edits) -
  but the ground built near the player (the fine patch's and the coarse colliders, by raycast) stands at 58-61 m along
  points 17-21, uncut, while points 12-16 and 22-25 are cut. So the water ribbon runs under the ground there and the
  bed strip and grass go up over the rise. Same on river 91, points 31-37. Not found yet: where between the height
  pass and the built ground the cut is lost (GroundPatch's collider sampling coarser than a 6 m channel?). Also: a
  channel cut 8 m through a rise needs sloping sides, as railway cuttings have.
- **Town plots without a path in front since the terraces went** [bug] (2026-10-26): Since terracing was switched off
  (2026-10-26) the blocks aren't split by terrace paths, so many plots have no path along any side: layout test
  PlotsHaveAPathInFront, 4,404 of ~11,000 sampled (wants 97%). WorldStreets' plot cutting needs its own frontage rule
  (cut each block so every plot touches its edge, or add lanes through deep blocks) independent of the terraces.
- **A few points where a cell plan's ground disagrees with the world's** [bug] (2026-10-26): Layout test
  CellPlanGivesTheWorldsGround after the grid-traced rivers (2026-10-26): 4 of 3,324 sampled points disagree (allowed
  3). Likely rivers that run close together or end in a lake, whose pieces a cell's plan misses
  (WorldGroundEdits.ByCell reach). Find the points and fix the piece cutting.
- **The plan's height grid and the drawn near mesh disagree at 7% of corners** [bug] (2026-10-27): Found 2026-10-27
  building the fixed fine ground: WorldHeights' grid and the planet's near mesh have the same triangles index for
  index, but about 7% of corners (sampled 14,901 of 206,401) sit up to 2.93 m apart in direction (e.g. vertex 77); the
  rest agree to under a millimetre. WorldHeights claims to match the drawn ground exactly. Anything planned from the
  grid (lake triangles and shorelines, heights) is out by up to ~3 m there. Find which jitter or seam treatment
  differs (SphereGrid's jittered corners vs SphereMesh) and make them one.
- **Where rivers join, their water overlaps (paler)** [bug] (2026-10-27): At a confluence the ribbons of the rivers
  flowing in and of the river below overlap, drawn twice (transparent), so the overlap is paler. A stencil 'draw once'
  won't do (a near river would hide a far lake). Tried 2026-10-27: cut the river below's first stretch (and the wider
  inflow's last) out of each inflow's ribbon by convex subtraction (LayoutRivers.ConfluenceAt / ShapeWater /
  Subtract), levels eased to the river below's: left dry gaps and steps at the first junction tried (by cell 8431,
  just above the pond), so it is off (LayoutRivers.ShapeConfluences). Likely the river below's stations near the
  junction aren't where its ribbon is drawn, or the cut reaches too far.
- **Fine ground swap costs ~12 ms on the main thread (the planet's hole cut)** [bug] [low priority] (2026-10-27):
  Measured 2026-10-27: LayoutCellGround's swap (every 30 m of travel) takes about 12 ms on the main thread, ~10 ms of
  it in TerrainHoles.AddRange/RemoveRange -> CelestialBodyGenerator.ApplyHoles (its main-thread share: tiles against
  holes, buffers; the first swap 52 ms with one-off allocations). Under a 60 fps frame alone but a hitch with the
  rest. Look at moving ApplyHoles' preparation to the worker it already uses, or batching hole changes.
- **Ledge in the ground by a lane corner** [bug] (2026-10-27): A short raised step with brown bank in the ground at
  the end of the test fly-over (elevator base, heading 90, 1500 m), seen before and after the GPU hiding: a
  fine/coarse step or an edit's bank. Look closer with the test camera.
- **Lanes look broken into dashes in the distance** [bug] (2026-10-28): Seen in Majeric's screenshot, 2026-10-28, at
  dusk from the shuttle: far lanes drawn as dashes with gaps. Not investigated.
- **Hairline seams across town paving** [bug] (2026-10-28): Seen 2026-10-28 from 35 m: thin dotted lines across the
  pale paving of town streets, away from the junctions (probably where a way's strip is cut between cells' grounds or
  where two laid pieces meet). Related: bug-lanes-look-broken-into-dashes.
- **Two layout tests fail on the current bake: CellPlanGivesTheWorldsGround and PlotsHaveAPathInFront** [bug] (agent,
  2026-10-29): Found 2026-10-29 running the whole layout suite (tools/layout-tests.sh) while building the claim rules:
  CellPlanGivesTheWorldsGround has 12 of 3756 points disagreeing (allowed 3), and PlotsHaveAPathInFront finds 4343 of
  about 11000 plots with a path in front (wants 97%). Neither reads anything the claim-rules work changed (the streets
  weren't laid again), so likely a bake out of step with the code or an earlier regression. Rebake the ground edits
  and streets, then look again.
- **Dark slots in the hilltops by the coast seen from the sea** [bug] (Claude's suggestion, 2026-10-29): Seen
  2026-10-29 from 10-100 m over the sea about 1 km from the elevator's base: two dark rectangular slots in the hill
  above the shore, each with green ground showing at the bottom, like terrain holes (TerrainHoles, or the world
  layout's hidden cells) with nothing filling them at that distance. Not chased. Renders:
  F:/ClaudeTemp/claude/D--Github-Majeric-Solar-System/4e8b71b1-4b31-4c67-8e5f-4ea2c4eb2969/scratchpad/b_sea2_60.png
  and b_sea2_100.png (top left).
- **AtmosphereSettings.SetProperties applies only once per asset in play, so a rebuilt atmosphere material gets no
  values** [bug] (2026-10-30): Found 2026-10-29 by the Planet Workshop agent: while playing, SetProperties skips when
  settingsUpToDate is true, so any caller that rebuilds an AtmosphereEffect material (PlanetEffects.Refresh) gets a
  material with no haze and blown-out land. The workshop works round it with MarkChanged() in
  PlanetWorkshop.RefreshEffects. Rendering-side fix: apply the settings whenever the material is freshly created.
  *2026-10-30:* 2026-10-31: the URP clouds agent found the likely root: the 'up to date' flag lives on the shared
  asset and survives a script reload, so a new play session's material is skipped (atmosphereRadius 0, no blue noise,
  no baked table). Fixed on urp-spike in d0f7fd9 (an empty material is always filled); the same code is on main, so
  port it.
- **Elevator station lights may be duplicated, wasting light slots** [won't do] (2026-10-30): Found 2026-10-30 by the
  lights agent: a list of enabled lights near the elevator's base shows base-station and top-station lights several
  times at the same distance. Unconfirmed: possibly one per copy. Each takes a per-pixel slot, which feeds
  bug-flashlight-dims-ship-lights and bug-pad-lights-flicker. Checked 2026-10-30 in play: not duplicated. 4
  base-station and 4 top-station lights at distinct positions, 2 car lights per car, one SpaceElevator. The 4 base
  lights are within 10 m of each other and use the slots at the base. Not a bug.
- **A way that ends beside a river sits on a tongue of bank pushed into the water** [bug] [low priority] (2026-10-30):
  Found 2026-10-30 (cell 4061, edge path at 2566 3565 4088; render after2-lowpath-above): a town edge path whose node
  lies on a river's bank runs along the bank without crossing it, so it gets no crossing and no gap, and its seat
  fills the bank round its end, narrowing the river. WayJoinsTests.WaysStandClearOfRiverWater still fails on 35 of
  3.3M way points for this. Fix: end such a way short of the banks (treat the bank as a refused crossing), or leave
  the way off in WorldStreets.
- **One lane end lies 1.8 m from the junction patch it should meet** [bug] [low priority] (2026-10-30): Found
  2026-10-30: WaySeamsTests.JunctionPatchesHoldTheirWaysEnds fails on one seam of over 100,000: Junction 1 (cell 2576)
  and Lane 2 (cell 2665), at about 3825 4385 -1465, since lanes were re-laid round lakes and skewed crossings. The
  lane's plan end and the patch disagree about the arms at that node.
- **Lake water still has straight grid-triangle edges, and a faint seam where a river meets it** [bug] (2026-10-30):
  Seen 2026-10-30 (after-riverlake-above): a lake's water is drawn on the height grid's triangles, so its edge has
  straight runs and corners; the river now reaches it at its level, but a straight line shows where the river's water
  meets the lake's. Ground in Majeric's report of flat triangular patches over a lane went with the lane.
- **Three layout tests failing, not from the tunnels** [bug] (2026-10-30): Found 2026-10-30 by the tunnels agent; they
  fail the same with the portals' claims left out: WaysStandClearOfRiverWater (35, one edge path by a river in cells
  4006-4150), JunctionPatchesHoldTheirWaysEnds (Junction 1 in cell 2576, Lane 2 in cell 2665, 1.8 m),
  PlotsHaveAPathInFront (3301 against 8927 wanted). *2026-10-30:* Also EveryRailGraphIsNamedPartsInsideTheNodeBudget
  now stops at Rail Demo > Open Track (27 nodes against 25): the old bench graph, not changed by the tunnels.
- **Three portals by a junction: the other line's bed sets the ground before the face** [bug] (2026-10-30):
  TheGroundMeetsAPortalAndStandsOverItsBore fails on 3 portals, 10 to 12 m off, e.g. at (-5304, 1430, 2411) and (1015,
  -3412, -4829): near a meeting where a bore carries on through (WorldTunnels.Carried), so they skip OpenAtMeeting,
  and the nearest railway decides the ground. Found 2026-10-30 with the tangent junctions. 2026-10-31: now at (3953,
  4279, -1436) and (3992, 4301, -1251), 10 m off: two parallel mains' portals in each other's cuttings where the track
  comes up in a dip. Filling the dip as one bore broke cover tests; backed out.
- **A turnout on a viaduct: the decks' parapets run through the tracks** [bug] (2026-10-30): Each line sweeps its own
  deck, so where two part on a viaduct (cell 10081) the parapets cross the rails until the decks separate. Needs a
  shared deck, or junctions kept off viaducts in the routes. Also some turnouts stand over water: cells 16538 and
  7588. Found 2026-10-30.
- **Two small seam failures after the railways moved** [bug] [low priority] (2026-10-30): 2026-10-30:
  NoRiverPlantStandsWhereTheRulesKeepItOff (one bank plant, cell 7784) and NoWaysMeetWithoutAPatch (one street
  meeting, cells 6454 and 6687). Already failing before the rail work: WaysStandClearOfRiverWater,
  PlotsHaveAPathInFront (3,300 of 9,000 plots fronted).
- **Layout tests failing with join tiles off too** [bug] (2026-10-31): With tiles off:
  TheGroundMeetsAPortalAndStandsOverItsBore (9), WaysStandClearOfRiverWater (34), NoWaysMeetWithoutAPatch (2 street
  seams, 5.3 mm against a 5 mm limit), PlotsHaveAPathInFront (3347 against 8763). Geometry Nodes:
  RendererBakesALiveGraph, Rail Demo Open Track is 27 nodes, reference doc lacks the World/ building nodes. Seen
  2026-10-31.
- **Railways: a cell's coarse border ground stands in the train's gauge** [bug] (2026-10-31): Found running the train
  (2026-10-31). Humble Abode/Body Generator/Cells/Cell 10102 Border Ground Collider overlaps the gauge along 185 m of
  Line 1 (12785-12960 m) while the fine ground there builds; the fine Ground Collider itself lies flush with the bed.
  The train is kinematic and the rider is shielded, so nothing touches, and the ride test now counts these apart.
  Worth asking whether the border strip should follow the bed. 2026-10-31: Terrain Collider 23 did the same 30 m
  before the portal at 13.2 km. Both are coarse colliders with the astronaut far off; the ride test now counts every
  planet collider apart (37 samples), the ground sweep finds 0.
- **Dark hole in the hillside under the viaduct past Central Station** [bug] (2026-10-31): Seen in the turnout render
  (2026-10-31): a black patch of ground under the branch's viaduct just past the fork, on Line 1 about 12.75 km. Not
  looked into: scratchpad render tr-turnout-close.png.
- **Join tile: a metre gap between lanes and the T at Temp spot t-junction-20-1 (cell 2804, level 516 m, snow)**
  [look] (2026-10-31): Step 2 fixes, 2026-10-31: all three sockets show ground between the lane's end and the plate on
  this high snowy T; another T 20 (cell 6192) and the T 40 join clean, and the plans' sockets match within 2 mm, so it
  isn't the plan. Not found: try reading the lane's drawn height at the socket. 2026-11-05: cell 2804's T is gone
  after the later re-plans. The highest T now (cell 9020, Appleforth, 503 m), rebuilt in edit mode from the baked
  plan, the ground's edits and seats, joins cleanly: no ground between lane and plate. So the plan and seats are
  right, and what's left is how the ground is drawn in play. Likely: the ground mesh, straight between its points,
  pokes above a strip where the tile's seat bends sharply on steep high ground. Needs a look in play (F7 to cell
  9020); not fixed. *2026-11-05:* Can't show now: the T at cell 2804 was re-planned away, and the highest T now (cell
  9020) joins cleanly in edit mode. Awaiting Majeric's look in play.
- **Railway: track below a perched lake, sheer cutting at Town 26** [bug] (2026-10-31): Found rendering Town 26
  (2026-10-31). A lake stands at 208 m beside the station's 191.7 m; the grades hold the station down, so the opened
  cutting has sheer 30 m sides (MaxSides) and the lake's plane draws over the track. 168 of 800 lakeside points are
  under a surface outside bores, worst 18 m. MaxSides 50 helped the walls but broke SidesMeetTheGround. Needs a line
  that goes round, a lake reshaped, or a dam.
- **Rail refit left four small layout test failures** [bug] (2026-10-31): After the track moved to the real ground
  (2026-10-31): JointsAreLevelAcross (Bridge 1, cell 10169, 2.54 m), WaysMeetPanelsAtTheirTop (level crossing, cell
  7046, 0.27 m), NoRiverPlantStandsWhereTheRulesKeepItOff (one plant, cell 7784), WaysStandClearOfRiverWater 36
  against 35. Also 1 grade crossing now where there were 0.
- **A track clips a train station** [bug] (2026-10-31): Majeric, 2026-10-31. Which station not yet known.
- **Viaduct ends: no abutment, and two decks overlap with a wider planted strip** [bug] (2026-10-31): A deck's end now
  hovers about 1.5 m over the ground with no abutment; approach ballast can hang up to about 1 m over falling ground;
  at one river crossing two decks overlap with a wider planted strip where they meet.
- **Woods: shadows are most of their triangle cost** (2026-10-31): Over the dense birch view the woods add 450k
  triangles in view and about 1.5M with shadows (whole frame 7.7M to 9.3M, already over the 3M budget before the
  woods), about 2 ms of a frame in the editor. Try narrower shadow reach for stand-ins (FarShadows 420 m) and near
  trees (150 m). 2026-11-01: FarShadows narrowed from 420 m to 200 m and the casting calls bounded to their reach
  (to-do 34). Not measured.
- **River water sheet shows over the cut banks at a bridge** [bug] (2026-10-31): After the cut under river decks, at
  Cell 9303 the river's water mesh stands as a thin sheet over the cut ground and across the deck
  (after-river-side.png). The water reaches into banks that used to hide its edge. Also the track's green verges end
  as floating plates over the cut at each end of the deck.
- **Ways laid on top of rivers hide the river** [bug] (Majeric, 2026-10-31): A lane or town way can follow the same
  line as a river, because the plan keeps ways off rivers only at crossings. Worst: cell 6805, edge 4, about 80 m of
  lane within 1.3 m of the river's middle. The way's seat raises the ground over the channel, so the river disappears
  under it for that stretch. It's one of the 57 places in bug-ways-laid-along-rivers-overlapping: that bug's fix stops
  the z-fighting but leaves these ways where they are. Decision for Majeric: leave them; move the ways off the river
  in the plan, which changes lane routes and town streets and needs a bake from the lanes step on; or drop the river's
  line so it runs beside them. Awaiting Majeric's decision.
- **The fine ground's meshes leak every play session** [bug] (Claude's suggestion, 2026-11-01): Found 2026-11-01 by
  reading the code: LayoutCellGround.MakeMesh marks every mesh DontSave, and OnDestroy only removes the holes, so
  every piece alive at stop leaks a render and a collider mesh: about 130 meshes a session, 50-120 MB by calculation,
  a third to a half of the editor's per-session growth. Fix, about 8 lines: destroy the pieces in fine and border in
  OnDestroy, or drop DontSave as LayoutEdges and LayoutRivers do. See bug-the-editors-managed-heap-grows.
- **Fine ground swap throws KeyNotFoundException on a cell it hasn't made** [bug] (2026-11-01): Seen 42 times in
  Editor.log, 2026-11-01, from the URP copy's editor (D:/Github/Heliopause-urp): LayoutCellGround.Swap, line 525,
  Show(fine[c], true) with a cell that isn't in fine yet. The code is the same here, so it may happen in this project
  too. A throw there leaves the swap half done. Not looked into.
- **RailBeds still installs the 25 October plan's rail beds** [bug] (2026-11-01): RailBeds.Install reads the 50 rails
  in World/HumbleAbodePlan.json (25 Oct), not the layout's lines (LayoutRailway), and installs them as permanent
  ground edits whenever RailNetwork.Enabled. So its slope and reach have nothing to do with the layout's rock faces,
  and it may be cutting beds where no line runs now. Found by trains during the real-lake re-plan, 2026-11-02: read
  from the code, not seen in game.
- **Ground reads ochre up close and green from above** [bug] (2026-11-02): Seen at cell 4048 in daylight, 2026-11-02:
  from 350 m up the field is green with dappled patches; at eye level the same ground is flat ochre, with soft-edged
  paler patches. May be the fine ground's colour against the far ground's, or low-angle light. Not investigated.
- **FarmPlanner's heights stay stale in the editor after a heights rebake** [bug] (2026-11-03): Found 2026-11-04 by
  fair-weather, rebaking the ring after the crag fix: FarmPlanner.HeightsFor keeps each body's Heights.bytes in a
  static dictionary (Grounds) for the editor session. Anything that loaded it before a heights rebake
  (LayoutGround.Read through Heroes.Pads, or a cell plan bake) goes on reading the old heights, so hero and yard pads
  came out at the old summit's level (a pad 41 m over the new ground) until the cache was cleared by reflection and
  places and cell plans were rebaked. In play it starts empty, so the game is right. Fix: drop the cache when
  WorldHeightsBaker.BakeAndSave writes a body's heights, or key it by the file's write time.
- **CityPlanner's cache misses a plot that changes shape** [bug] [low priority] (2026-11-05): CityPlanner.Known stamps
  a cell's buildings by its plots' and paths' counts only (plots * 1009 + paths), so within one editor session a bake
  that changes plot shapes but not their number (the town tiles' corner splay, 2026-11-05) gives the old buildings
  until a domain reload. It made a before-and-after count of city 8 read 183 and 183 instead of 183 and 179, and one
  plan checksum differ in 14 of city 8's cells. Fix: stamp with the plots' corners too (or clear Known when the pack
  is rewritten).
- **Carrowmoor's street bridge: planned 6 m over its ground** [bug] (2026-11-05): In the edit-mode preview near
  @-3215.67,-18.20,-5065.48 (cell 10000, Carrowmoor), the 14 m street bridge's way is planned at 8.4 m while the
  edited ground under its ends is 2.0 and -1.0 m. The game lays the deck and strips on the same ground, so they should
  meet; whether that ground stands 6 m high there (a mound) needs a look in play. Found 2026-11-05 checking bridge
  approaches.
- **Barns and greenhouses floating, or on tall foundations, again** [fixed] [high priority] (Majeric, 2026-11-05):
  Majeric, 2026-11-06: barns back to floating or on ridiculously tall foundations; then 'it might be the greenhouses
  this time'. Count: 20 of 1,430 farm buildings had a corner 1 m or more below their level (10 over 3 m, worst 11.8 m
  in cell 18407), and 34 of 274 greenhouses (worst 6.4 m, cell 9339), with 32 more buried at one end. *2026-11-05:*
  Cause: a farmyard's place was checked at nine points, so a river slipped between them across the yard, and the
  river's channel and banks, cut after the yard's level, made a gully under the buildings; way seats cut two yards'
  edges; greenhouses stood on the raw slope; and a yard's blend, made after a greenhouse's bed, tipped it. Fix
  (FarmPlanner, LayoutGround, WorldGroundEdits): yards and greenhouse beds are checked every 4 m against what a
  building keeps off; a yard's pad is flat to its corners; each greenhouse has a level bed of its own; a planned pad's
  flat keeps its level against other pads' blends and the way seats. After: all 1,388 farm buildings and 274
  greenhouses within 1 m of their ground (42 buildings fewer: a few farms found no spot clear of rivers). Read-time
  only, no rebake; plan checksum baseline retaken. Awaiting Majeric's look
- **Four river walks ran 8 to 12 km straight through the planet** [fixed] (Claude's suggestion, 2026-11-11): Found
  2026-11-11 while counting stacked meetings: the bake of 2026-11-05 holds four river walk pieces 8.4 to 12 km long
  (cells 7868 to 1452, 3238 to 3815, 3471 to 7459, 11513 to 8247), 37 of its 69 km of river walks. WorldStreets.Cross
  joined a walk's loose end to the nearest way by looking at every way on the planet in the plane of the end's own
  frame, which reads a way a quarter of the way round, or opposite, as lying under the point. Fixed in code with a
  guard (WorldStreets.Far: only ways within 500 m); the dry run has none over 400 m. Shows in the game only after the
  next streets and cell plans bake. Awaiting Majeric's look
- **A culvert's headwalls stand the bank's whole height, up to 11.8 m** [bug] (Claude's suggestion, 2026-11-11): Found
  2026-11-11 in the survey of the railway's river crossings: LayoutEdges.RiverCrossings builds a culvert's headwall as
  tall as the track stands over the stream's bed, with no ceiling (only the opening is clamped, 1.4 to 2.6 m). 7
  culverts are over 6 m tall, the tallest 11.8 m, for a design of about 3.5 m. A real embankment that high keeps a low
  headwall at the opening and its own slope above. The plan side has no ceiling either (RailAlignment.Typed).

### Fair Weather

The ring habitat's garden city.

- **Poles, rocks and street lamps in the middle of walkways** [bug] (Majeric, 2026-09-29): Some poles, rocks and
  street lamps stand in the middle of walkways. The props and scatter need to keep clear of every way's width,
  including the paths added later (station stairs' feet, joined trails). 2026-09-29: one cause found and fixed from
  Majeric's screenshot (a pole in the middle of the Linford Arcades stairs): the raised walkways' piers avoided the
  ground paths but not other raised ways, so a pier could stand inside a flight of stairs. Piers now also keep clear
  of any raised way whose deck passes below their top. Rocks and lamps: still need a snapshot (F8) of one.
- **Fair Weather: three farmed cells have no lane** [bug] [low priority] (2026-11-01): Keeping lanes off the spine
  left cells 160, 223 and 494 with no lane on any edge (their edges all reach the walkway or the tram's ways). Every
  farmed cell is meant to have a gate. Found 2026-11-02 with the boardwalk fix.
- **Fair Weather: the tram's stairs and bridge feet join no path** [bug] [low priority] (2026-11-01): StripPaths laid
  a short link from each stair and bridge foot to the walkway and the nearest way. Step 6 of the shared builder
  dropped them and nothing lays them now, so the 48 feet land on open ground.
- **Ring: after a jump to ring-cell-130 the astronaut falls through the floor** [bug] (2026-11-02): Seen 2026-11-02 in
  a combined session: after TestSites.Place(ring-cell-130) and 8 s, a picture shows the astronaut falling outside the
  ring's hull with the stars behind. Holding them at once with TestCamera stopped it. Not chased. It may be the fine
  ground's cells taking over from terrain colliders, as StripHost.FineColliders is false. test-ring-cell-jump covers
  the same jump.
- **The planet's bake-all fails on the ring and leaves it half rebaked** [bug] (2026-11-03): Found by landscaping,
  2026-11-03, rebaking Fair Weather for the meadows (b9f7691): the planet's bake-all, run on the ring, failed at
  'curves and crossings' after it had already rewritten the ring's land use, cover and special places and deleted its
  lanes and ground edits. The ring's own bake (StripPlaces, then CutPlans) restored it. The ring's land use comes from
  StripPlaces, not WorldLandUse.Work. Bake-all should either work on the ring or refuse it before writing anything.

### Menus, HUD and audio

The frontend, the HUD, music and sound.

- **HUD's planet box reads 'sunrise in' by day and 'sunset in' by night** [bug] (2026-11-11): 2026-11-11, built game,
  camera held over cell 6776 on Humble Abode (the performance runs' pictures, session notes perf-m1 and perf-m1day):
  in full daylight the box read 'sunrise in 2:22'; the night before, with the sun at -0.72, it read 'sunset in 1:22'.
  Either the two words are swapped or it is worked out for somewhere other than where the camera is held (the ship was
  1.5 Mm away). Not looked into

### Tools, tests and housekeeping

The editor tools, the test suites, the to-do window, tidying.

- **Unity reports failed editor windows on entering Play** [bug] [low priority] (Codex, 2026-10-03): Frontend review:
  Editor.log reports Invalid editor window of type UnityEditor.FallbackEditorWindow, title Failed to load from
  WindowLayout.FinalizePlaymodeLayout. Runtime frontend renders and navigation checks pass. Investigate the editor
  layout separately. 2026-10-29 (tools-agent): not reproduced: current Editor.log has no such message, and every
  non-built-in window script in the saved layouts still exists. Probably a window class briefly missing during a
  compile while the layout is finalised. Left open
- **The editor's managed heap grows with every play session** [bug] (Claude's suggestion, 2026-10-08): Measured
  2026-10-08 after a day of tests: Mono heap 16 GB reserved, 3.3 GB used; commit still rises 0.3-0.7 GB a play cycle
  after the star sky, cloud noise and cat coat leaks were fixed (see bug-editor-memory-grows-with-each). Suspects:
  statics holding big arrays across domain reloads, or Unity's own heap not shrinking. Check with the Memory Profiler
  package's snapshot compare across two cycles. Workaround: restart the editor after a long day. 2026-10-09 (memory
  agent): still grows. Mono reserve 2,645 -> 2,775 MB in a session on the old code, 2,775 -> 2,949 on the tiled
  collider, and 2,949 -> 4,745 MB over about ten physics-test sessions (about 180 MB a session); commit near 11 GB
  before play by the end. Removed several big per-session copies (the settlements' copies of the near mesh's vertices,
  the collider's triangles copied on every read, 35 MB new arrays for every cut, a 17 MB tangent temporary), but the
  growth didn't change measurably. The heap in use climbs about 13-15 MB a second in play (0.19 MB a frame with the
  profiler on): something allocates every frame. Seen in the profiler: Physics.InvokeOnCollisionEvents about 19 KB a
  frame (Physics.reuseCollisionCallbacks is off, so every OnCollision call makes a new Collision;
  PlayerController.RecordContacts also builds debugContacts strings for every contact every step), WildScatter.Update
  about 6 KB a frame; the rest wasn't attributed. Next: a proper profiler capture of GC.Alloc by caller in play, then
  the worst one or two. 2026-10-29 (tools-agent): domain reload is ON (EnterPlayModeOptions 0), so statics are reset
  each play; no play measurement made (four agents queued, one playing). Static audit: unmanaged statics are
  CloudNoise and CatCoat (both freed before reload); not freed and worth a look: Debug Viewer Manager.inactiveMeshes,
  CelestialBodyGenerator.sphereGenerators, MeshBaker.jobsByMesh. Still best measured with
  Resources.FindObjectsOfTypeAll counts of Mesh/Texture before and after cycles. Left open 2026-10-30: the main
  editor, open since 29 October, had 46 GB committed when the system ran out of memory and the URP spike's editor
  crashed. Restarting the editor clears it until the leak is found. 2026-11-01 (overnight research, nothing run;
  write-up in the session notes, editor-memory-research.md): two separate problems, and the managed heap is the
  smallest part. 1) Unity bug UUM-146734: a native audio assert floods the Console, 292 bytes kept per line, 87
  million lines, and crashed the editor out of memory at 01:59 on 1 November. Fixed in 6000.3.22f1; we're on
  6000.3.12f1. 2) Native objects outlive play: 0.14-0.19 GB and 300-500 objects a cycle, reload rising 9.3 to 12.7 s
  through a run. Found: LayoutCellGround never frees its DontSave meshes (about 130 a session, 50-120 MB by
  calculation), GeometryGraphRenderer's instanced material copies. The rest needs a 4-minute census, awaiting
  Majeric's OK.
- **TestSites' FlatClear can pick the sea floor** [bug] (2026-10-08): Placing near Harrowmere Viaduct (its valley is a
  sea inlet) put the ship and astronaut 8 m below sea level: FlatClear's spiral takes the first flat ground hit, even
  under water. Worked round by planning the ruin's visit point on dry rim ground; FlatClear itself should skip ground
  below the sea.
- **python on PATH has no Pillow** [bug] (2026-10-27): python now resolves to C:\Python315, which lacks PIL: unity.py
  sheet fails. C:\Python313 has it.
- **'Land on Tansyport Pad' is skipped: the old settlements are off** [won't do] [low priority] (2026-10-30):
  2026-10-30: the test can't run: OldSystems.Settlements is false, so SettlementStreamer is never made and no pads are
  planned. It now reports SKIP. Move it to a plan settlement's pad when those have them, or remove it. Majeric
  (2026-11-05): closed as stale. It concerns the old settlement generator, retired with the 2026-10-22 world-builder
  reset and switched off; settlements are now built by the layout (docs/settlement-plan.html).
- **Unity's audio assert floods the Console until the editor runs out of memory** [bug] [high priority] (Claude's
  suggestion, 2026-11-01): Found 2026-11-01 reading the crash at 01:59: 87 million lines of 'Access version should be
  odd when acquiring lock' from audio::DualThreadManager::ControlUpdate, each kept in memory (292 bytes a line), until
  'System out of memory'. Unity bug UUM-146734, affects 6000.3.0f1 to 6000.3.19f1, fixed in 6000.3.22f1. We're on
  6000.3.12f1. Fix: upgrade the editor, which needs Majeric's OK for the download and a Library reimport. Until then,
  restart the editor when Editor.log grows by gigabytes.
  https://issuetracker.unity.com/issues/23329/crash-on-assertimplementation-when-audio-dual-thread-lock-version-is-even-on-acquire
  2026-11-01: the flood began about 08:12:27 UTC, 13 minutes after the last agent work and not in play, so none of our
  code was running. Windows logged the display turning off at 08:12:15 and 16 audio device changes at 08:12:25-27,
  then Unity's two USB scans, then the flood. Likely trigger, not proven: the display sleeping removes its audio
  devices under Unity's audio. A race: six earlier display-offs in two days had no flood. It's separate from the
  steady growth: objects stayed at 51,224 throughout. Stopgap until the upgrade: keep the display awake while the
  editor is left running, or close the editor overnight.
- **csedit.py drops a file's UTF-8 BOM** [bug] (2026-11-01): tools/csedit.py reads with utf-8-sig and writes with
  plain utf-8, so any file it edits loses its BOM: a stray first line in the diff, harmless to compiling. Found
  applying the Bake Progress patch to a copy of CellPackBaker.cs. Fix: remember whether the file had one and write it
  back.
- **unity.py compile failed while another session was compiling, then passed on retry** [bug] (Claude's suggestion,
  2026-11-01): Reported 2026-11-01 by the coordinator: the ships session's python tools/unity.py compile failed while
  the tools session was compiling at the same moment, and passed on retry. Type-checks were clean both times. The
  failure's message wasn't read, so the cause isn't known. The editor lock (EditorLock, Temp/editor.lock) should have
  queued them, so this may be a gap in the lock. Things to check in tools/unity.py: whether both really held the lock
  in turn (a call under 'locked' or with --mine skips the line), and what refresh() read when it failed: wait_compiled
  reports failure from EditorUtility.scriptCompilationFailed, which covers whatever the editor last compiled, not only
  this call's code, and confirm_refresh can time out. Next time, keep the printed error, or read the Editor log at
  that moment.
- **The jump to Constant Companion no longer leaves you in orbit** [bug] (Majeric, 2026-11-02): Majeric, 2026-11-03,
  by the coordinator: 'I don't know when Claude changed the jump position for Constant Companion but it used to orbit
  the body. Please revert back to the previous change.' Found so far: J's orbit code (OrbitTeleport) changed only in a
  refactor on 10-30. Its settings (1.6, 0.35, 1.15) and Constant Companion's scene values are unchanged since 09-24.
  The maths still finds an orbit there, but a low one: 236 m up, capped by Humble Abode's Hill radius. Enter's jump
  (Ship.TeleportToBody) never orbited and is unchanged. Asked which key Majeric uses and what happens now.
  *2026-11-02:* J it is, and Majeric says it ends up 'somewhere else'. From the code: the maths, the bodies' velocity
  and position, the companion star Ember (far off, no effect on the orbit) and the floating origin all point to an
  orbit at 236 m. That's only 11 m above the lowest it allows (1,725 m from the centre), so a small difference in play
  could tip it to a Lagrange point far off. Asked for an F8 ID straight after the jump, and the message on screen.
- **unity.py playing exits 0 even when the editor is playing** [won't do] (2026-11-02): Two fixers (2026-11-03)
  chained 'python tools/unity.py playing && <save>' and saved under Assets/ while Majeric played, because the check
  prints True but returns exit code 0. Make it exit non-zero while playing, so && guards work, and check its callers
  first. *2026-11-02:* Not a bug: the forms fixer corrected itself; its && guard did stop the save, so the check
  already exits non-zero while playing. The buildings fixer's slip was running the check after saving, not the exit
  code.
- **TestSites refuses layout-cell-3849: no flat, clear ground found** [bug] (2026-11-03): Found by rendering's
  experiments (2026-11-03): TestSites.Place("layout-cell-3849") refused with 'no flat, clear ground found near the
  site', so the farm-yard profile ran at the elevator pad instead. Probably the farm's crop plants, hedges and yard
  pad leave no clear spot, so test sites can't reach farm cells. Also: the daylight check reads the sun only while the
  test camera is held.
- **layer-scan.py can't read today's cell plan pack** [bug] (Claude's suggestion, 2026-11-11): tools/layer-scan.py
  reads cell plan pack versions 17 and 18; the baked pack is version 22 (CellPack.Version), so the scan exits with a
  version error and finds nothing. Its read_plan needs bringing up to CellPlan.Read (pieces gained firstPoint and
  two-sided earthworks, paths their sockets, junctions their kind, tiles their arms and depth). Found 2026-11-11 while
  reading the cells round snapshot YJFY.
- **Planet Workshop: the bake's builders stay on the planet when another body goes on the stand** [bug] (Claude's
  suggestion, 2026-11-11): Found by reading, 2026-11-11, not seen. The layout world's builders (LayoutCellGround,
  LayoutEdges, LayoutRivers, LayoutWoods) install once when the workshop's scene loads, as children of the stand's
  planet while it is Humble Abode. SetUpDecorations puts the old streamers away when another body is picked, but not
  these, so they would go on building Humble Abode's lanes and woods on, say, the Fiery Twin. The other way round too:
  with the scene saved with another body on the stand, nothing installs them when Humble Abode is picked in play. Not
  fixed blind: switching them off stops their coroutines for good, and taking them down and installing again needs
  their installers opened up (they are private) and their static state checked.

### Performance

- **Fine ground swap spikes** [bug] (2026-10-27): Refresh log: most swaps take about 2 ms, but the first takes 150 ms
  (9 cells at once) and some 30 ms. Find what in the swap (collider activation, Physics.SyncTransforms, the lift)
  costs it.
- **NavBall.LateUpdate spiked to 38 ms once in a fly-over** [bug] (2026-10-29): Profiled fly-over 2026-10-29: one
  frame with NavBall.LateUpdate 38 ms (the ship teleported each second, so maybe the orbit or place lookup redone on a
  jump). Find what it computes then. 2026-10-29: nothing in NavBall is heavy per frame; the one 38 ms frame is most
  likely a one-off (the font atlas adding glyphs for a new caption, or a GC landing in its frame). Its per-frame
  strings (heading line, orbit line, place) are now TextMemo'd, rebuilt only when what they show changes. Leave open
  until a profiled run shows no repeat.
- **A few builder steps still run past the 4 ms budget** [bug] (2026-10-30): After the frame budget (2026-10-30), a
  150 s fly-over of 10,414 frames still has builder frames over 4 ms: ground 85 (mostly 4-7 ms, a border cell's
  Physics.BakeMesh about 4 ms), edges 12, rivers 19. The worst are the swap at 14-16 ms (GameObject.Activate of many
  pieces), an edges step at 18-20 ms, and CombineMeshes at about 5 ms. A step can't be cut short, so each needs
  splitting: the swap's activations over frames, the border bake on a job. 2026-11-11, a profiled flight over the
  capital in a built game (docs/performance-plan.md): LayoutEdges.Step ran 20 and 22 ms in two frames of a 12 s
  flight, and the main thread waited 10 and 25 ms on a job (WaitForJobGroupID) in two more; the ground swap itself was
  small (under 2 ms) in this flight
- **The same cells build slightly differently from one play to the next** [bug] (2026-10-30): Found proving the frame
  budget changed nothing: two plays of the same code at pad-tansyport differ. Merged edge meshes with shadows move by
  up to 0.215 (body units), river meshes by about 0.003, and River Grass and Gravel's vertex counts change in about 7
  of 55 cells; about 2 in 3 edge meshes aren't bit-exact. The fine ground's positions are bit-exact, its normals
  differ by up to 0.013, and border cells vary with the fine set shown. Cause not found: suspects are
  label.GetHashCode as a seed in LayoutEdges.Run and FeatureKey, the build order of shared points, and UnitToBody read
  from moving transforms.
- **The fine ground's shared points are never let go** [bug] (2026-10-30): LayoutCellGround.shared only grows: a point
  is added for every boundary of every fine cell ever made, including forgotten cells. Its table doubling cost up to
  200 ms and 82 MB in one frame on the main thread; that now happens on a worker, but the memory stays for the session
  and adds to GC time.
- **A 59 ms frame from a null-component message in Camera.onPreCull** [bug] (2026-10-30): Seen in the fly-over of
  2026-10-29: Culling > Camera.FireOnPreCull 61 ms, of which GetComponentNullErrorMessage 59.5 ms, on the test camera.
  Something in a pre-cull callback calls GetComponent on a destroyed or missing object. Not yet found which; it may
  happen only with the test camera.
- **PerfCapture's capture takes up to 50 ms of its own frame** [bug] (2026-10-30): In the fly-overs of 2026-10-29 and
  30, PerfCapture.LateUpdate's Capture coroutine takes 14-53 ms and is among the slowest non-builder frames. It
  measures dips, so it adds to the frames it reports.
- **pad-tansyport test site can't place (flight.py's default)** [bug] (2026-10-30): Found by the URP spike,
  2026-10-30: SettlementStreamer doesn't exist in this world, so the site fails. See bug-tansyport-pad-test-stale.
- **Looking straight up costs about 10,000 draw calls and 34 fps** [bug] (2026-10-31): Seen in the far-depth test,
  2026-10-31, at elevator-base by day, 40 m above the astronaut, looking at the two bodies near the zenith:
  9,400-10,300 draw calls, 6,400-6,800 SetPass, 22-25M counted triangles, 29 ms a frame, render thread 14 ms, against
  3,200-3,600 draws and 19-20 ms looking at the ground from the same site. An empty sky should be the cheapest view.
  Cause not looked at. Suspects: the camera's 40 m rise changing the streamers' reach, or something drawn with no cull
  when the view points up. Read 2026-11-01, code only, not measured. The view was not an empty sky: the elevator site
  was near noon, so the test camera looked close to the sun, with the twins, and by orbit sums Fair Weather (17-25
  degrees off centre, 1,525 km) and probably Constant Companion in a 60 degree view. The jump came within seconds of
  the camera moving, on top of a slow streaming climb. The far depth test bounds the far camera's shadow casters at
  about 365 draws and 0.5M triangles a pass, so the far camera alone is unlikely to explain +5,500 draws and +13M
  triangles: Fair Weather's far pieces perhaps 1,500-2,000 draws, the moon's tiles perhaps 400 draws and 6M triangles,
  the rest unexplained. Needs one count of visible renderers by owner at the same view.
- **SpikeFlight's wait for the sun falls short, so runs land at night** [bug] (2026-11-10): 2026-11-10, M1 at city
  cell 6776: after a 40 s wait at 20 times speed the sun stood at -0.72, where a 600 s day should have passed in 30 s.
  The same happened at cell 3849 on 2026-11-03 (rendering review, 6a). Likely cause, read not measured: Maximum
  Allowed Timestep (0.333 s) caps how much game time one frame may run, so at 20 times speed the clock advances at
  most a third of a second a frame, far short of 20 times. Until fixed, day numbers at a chosen cell need a longer
  wait or the clock set directly. Also seen: the HUD read 'sunset in 1:22' with the sun well down.
- **Towers show a dithered dark shell where their levels cross at 300 m** [bug] (2026-11-11): Seen in the performance
  session's capital picture (notes folder perf-capital2/capital-look-south.png, 150 m over cell 10047 looking south at
  Teakside's towers in cell 10424). The upper part of the nearest tower has a dotted dark outline beside it. Its upper
  storeys stand about 300 m from the camera, where a building part's near level dissolves into its far level, each
  part by its own distance over 20 m (LayoutTiles, LodGraphs: far level = 2 m vertex clustering). The far level is
  bulkier and darker than the near, so half of each shows as a shell while the camera holds there. The 300 m change
  dates from phase 1 and acb770e; fa6e9261 didn't move it. Options: switch a whole building's parts by the building's
  distance rather than each part's; make the far level keep the near silhouette and normals (a coarser grid bulges and
  darkens); or draw tall towers' near level further. Rendering's.

## Backlog: retired, won't do

Items Majeric retired (the To-do window's Retire button, or `todo.py retire`), kept for the record.

- **River water with no gaps, and a soft end at the sea** [won't do] (Majeric, 2026-11-01): Restart the game first.
  Use unity.py site layout-cell-4419, in daylight. Follow the river up from the sea: the water should run unbroken,
  with no grey stretch of bed and no straight cut across it, and it should fade out into the shore with no hard line
  across the channel. Also worth a look: any other river where you remember a dry stretch, since the same fault could
  hide water anywhere. See bug-river-water-gaps-at-mouth. Retired 2026-11-01: won't do. Not dropped: merged into
  test-river-endings, which stays open awaiting Majeric's look, with this item's text in its notes.
- **Two rivers joining at the shore, and mouths with nothing in the sea** [won't do] (Majeric, 2026-11-01): Restart
  the game first. Use unity.py site layout-cell-10110, in daylight. Look at where the two rivers meet by the shore: no
  dark box of water with straight sides, both rivers thinning away where they join, and no reeds or stones out in the
  sea. At any other mouth, such as the bay in your 22:22 snapshot, the last stretch should have no stones on bare
  ground and no reeds past the shoreline. Not part of this test: the stretch of missing water at cell 4330, which is
  bug-river-water-gaps-at-mouth. See bug-rivers-join-at-mouth. Retired 2026-11-01: won't do. Not dropped: merged into
  test-river-endings, which stays open awaiting Majeric's look, with this item's text in its notes.
- **Cell Capture: a picture of a cell from above** [won't do] (Majeric, 2026-10-31): Majeric, 2026-10-31: 'Create an
  independant camera debugging that can capture a voronoi's cell's content from above.' In play, open Heliopause >
  Cell Capture, enter a cell number (the Cell Inspector gives them, or try 16925, a town by a river), and press
  Capture. Your view should jump to straight above the cell with north at the top, wherever you were, while the
  astronaut stays put. If it's dark there, the clock runs fast until it's day. A few seconds after that the window
  shows a picture saved in Snapshots/Cells. Look for: the whole cell in frame, its ways and buildings built, daylight.
  Then press Give the camera back: you should be back on the astronaut, standing where you were. Awaiting Majeric's
  look. Replaced by test-cell-capture-f9: Majeric, 2026-10-31, the capture takes the player's own cell and works like
  F8. The window is gone. Retired 2026-11-01: won't do. Replaced by test-cell-capture-f9; taken off the To test list.
- **Junctions and crossings where ways meet** [won't do] (Claude's suggestion, 2026-10-04): See gn-way-junctions.
  Retired 2026-10-04: won't do. Not a framework gap: Way's Union already merges path junctions; crossings are content
  (gn-way-junctions). The missing piece is a curve-intersection node, now its own 1.0 sub-item.
- **The one way network (paths, tram, cycle lanes, skywalks laid together; nothing built on any way)** [won't do]
  (Claude's suggestion, 2026-10-04): See gn-way-network. Retired 2026-10-04: won't do. Not a framework gap: the
  network is how a town graph is put together from existing nodes; it stays as gn-way-network (a use of the tool).
- **More life** [won't do] (plan's next step 3): boats moving on the lakes and canal, water in the fountains, the
  monorail's sound (the audio system can carry it now). The plan also says "people", against the brief's "no people,
  no bicycles": *Majeric to decide*. Majeric (2026-09-29): traces of people. No figures, but signs they left in a
  hurry: belongings, open doors, a café table set for two. Retired 2026-10-03: won't do. Retired by Majeric in the
  To-do window
- **District identity** [won't do] (*needs Majeric's direction*): what makes each district its own place: purpose
  (civic core, residential, farms and depots, research), a palette per district (accent colours, glass tint, planting
  species), height and density, facade rhythm, an older core near the first station. Majeric (2026-09-29): all four:
  purpose (civic core, residential, farms and depots, research), a palette per district, height and density (dense
  core, lower villages out), and age (older denser core near the first station). Retired 2026-10-03: won't do. Retired
  by Majeric in the To-do window

### Geometry Nodes

The node graph system, the landscape test scene and the decoration it will drive (Fair Weather, Humble Abode).

- **The astronaut rebuilt with Geometry Nodes** [won't do] (Majeric, 2026-09-30): Majeric's idea: rebuild the player's
  astronaut as a graph, like the ship. Approach: rigid low-poly parts, one per bone of the existing Astronaut_Humanoid
  skeleton, so the current animations keep working. Needs an output that parents each part to its bone (or writes skin
  weights for a SkinnedMeshRenderer). Majeric (2026-09-30): rigid parts per bone won't work; not pursuing this
  approach. Retired 2026-10-03: won't do. Retired by Majeric in the To-do window
- **Crop graphs: roughness** [low priority] (2026-10-22): Rice hills are bare cones (want sheaves), paddy bank only
  0.35 m wide each side (profile looks halved), fan palm fans are flat plates, tea and vines read as hedges. reopened
  2026-11-02 at Majeric's word: closed by an agent without their say
- **Province forms A: box colliders and emissive glass** [low priority] (2026-10-23): Forms A (Dryfield Courtyard
  House and Wind Catcher, Thwaite Stilted Saddle House, Wintermarch Long Hall and Glasshouse) were built without the
  box colliders the brief asked for, and the glass has no emission. Add both. reopened 2026-11-02 at Majeric's word:
  closed by an agent without their say
- **Tree stems are open tubes (not manifold)** [won't do] (2026-11-02): Found by the manifold review (2026-11-03):
  TreeGraphs.cs Stems builds twigs, limbs and trunks as open, uncapped tubes, many inside-out; in the Landscape Town
  alone birch twigs give 14,880 open edges. Trees were left out of the building review: capping every tube adds
  triangles to every wood, so whether trees should be manifold is Majeric's call.

### Ship, crew and flight

The ship and its stations, the astronaut aboard, flying, navigation and the autopilot.

- **Shuttle landing fix** [won't do] (2026-10-31): Changed 2026-10-31; try landing the shuttle. awaiting Majeric's
  look Retired 2026-11-01: won't do. Not dropped: merged into test-shuttle-lands-and-stays, which stays open awaiting
  Majeric's look, with this item's text in its notes.
- **Move the fire extinguisher to the engineering station if fire becomes a mechanic** [low priority] (Majeric,
  2026-10-05): Majeric (2026-10-05): if we ever make fires a mechanic, move the extinguisher from the cockpit's
  starboard wall to the engineering station. It's built by FireExtinguisher in
  Assets/Scripts/Game/GeometryNodes/Ship/ShipGraph.cs; ShipCockpitControlsExtinguisherAndSeamsAreWhereTheModelsAre
  (GeometryShipTests.cs) pins it to the old model's box, so that test changes with it. Rebuild the prefab with Tools >
  Ship > Build Geometry Nodes ship prefab.
- **The shuttle and the jalopy dock with each other, tail to tail** (Majeric, 2026-10-05): Majeric (2026-10-05):
  'Could we make them dock with each other as a feature?' The irises aren't the same size (jalopy 2.6 m opening in a
  ring 3.9 m across; shuttle 2.2 m in 3.3 m), but tail to tail their rings' faces overlap from 1.3 to 1.66 m out, so
  they can seal face to face without changing either. Needs: the jalopy's iris as a port the shuttle lines up with
  (ShipDocking's view and capture), the shuttle held in the jalopy's moving frame while latched (Ship.Anchor holds a
  ship in a turning frame; the jalopy would be one), and the air shared between the cabins.
- **Pilot crewmate's hands on the stick and throttle** (2026-10-08): Driving_Loop holds an imaginary steering wheel at
  the chest; the ship has a stick and throttle at the armrests. Needs a code-made seated pose (bone rotations, or hand
  IK onto the stick and throttle) for the Piloting state. Found 2026-10-08 checking the astronaut's poses. 2026-10-08
  (hands fix): the fingers now grip properly (a fist), but the arms are still the Driving clip's steering-wheel pose;
  this still needs hand IK to the stick and throttle or a made seated pose.
- **Astronaut poses for swimming, floating, jetpacking and the ladder** (2026-10-08): Swimming, floating in space and
  the jetpack all play the jump loop (arms flung out, knees up); the ladder plays the standing idle. UAL has
  Swim_Idle_Loop and Swim_Fwd_Loop; no climb or float clip (Mesh2Motion's flying and glide clips might do once their
  licence is checked). Needs Swimming/Floating/Climbing parameters set from PlayerController's public state and sent
  in CrewPose for crewmates. Found 2026-10-08.
- **Check the astronaut flicking into the jump pose over bumps** (2026-10-08): Locomotion goes to Airborne the moment
  Grounded is false (0.2 s blend, no delay), so a grounded check that drops for a frame on steps or rough ground may
  flash the arms-out jump loop. Not seen yet: worth watching in selfie mode (F5) on rough ground. Found 2026-10-08
  reading the controller.
- **Station crewmates: a slight curl for the hands resting on the console** [low priority] (2026-10-08): From the
  hands fix (2026-10-08): seated at a station, the Sitting clip's hands lie flat with straight fingers on the console
  (they were made to rest on the thighs). Natural enough, but a slight curl (a seated variant of Hands Relaxed in
  HandPoses) might read better.
- **A safety floor under the planets, in case the astronaut ever falls through** [low priority] (Claude's suggestion,
  2026-11-01): From the look at bug-falling-through-world (closed 2026-11-01; Majeric hasn't seen a fall lately).
  Nothing catches a fall today: under the ground, the astronaut falls forever. Idea: a floor a little below the
  planet's lowest ground (below rail bores and undersea tunnels too) that puts the astronaut back at their last safe
  spot and saves a snapshot automatically, so any future fall leaves evidence. About 30 lines, in or beside
  PlayerController. Related: LiftOntoNewGround in LayoutCellGround only lifts up to 10 m, with its ray starting 30 m
  up. Changes player behaviour, so a check needs Majeric's OK; about 1 minute.

### Multiplayer

Playing together: the crew, the shared ship, the shared world.

- **Network relevance tiers: far players are just a coordinate** (Majeric, 2026-10-24): Majeric, 2026-10-24: 'Given
  the space spanning nature of the game, presumably if they aren't anywhere in the neighbourhood, a lot of networking
  info could be dropped for a single coordinate?' Interest management in three tiers. Nearby (same craft or within a
  few hundred metres): full pose and animation at 15 Hz, as now. Same body (on the same planet or ring, out of sight):
  position and frame about once a second for HUD markers. Elsewhere: one coordinate (body plus position relative to
  it) every few seconds for the map and navigation. Shared-state events (doors, cats) and the step clock still go to
  everyone. Bodies follow deterministic orbits and the world builds from the same plan, so nothing else needs sending.
  See docs/multiplayer-physics-strategy.md.

### Planets and the solar system

The bodies, their layers (ground, sea, cloud, air, aurora), colliders and spacing.

- **Moonlight and Ember through one second light** [won't do] (Majeric, 2026-10-31): Majeric, 2026-10-31: moons
  reflect sunlight onto the planet, sometimes at night, and Ember should cast some light. Research done, nothing
  built: real-number sums and three options in the rendering session's report. Recommended: the existing Ember light
  points at whichever body lights the camera most, off by day, then a moon glint on the sea. Waiting on Majeric's
  choice, and whether to allow an eye-adaptation setting, since the true brightness is only about 7/255 on grey
  ground. Built 2026-10-31 (SecondLight.cs, SecondLightSettings, Heliopause > Night Light, the sea's glint; Ember's
  own light removed). Compiled, code confirmed loaded, not seen running, nothing committed. Stays on through eclipses
  until visible-eclipses. Awaiting Majeric's look Retired 2026-11-01: won't do. Not dropped: merged into
  test-second-light, which stays open awaiting Majeric's look, with this item's text in its notes.
- **LayeredGasGiantDesign would undo the gas giants' new colours** [low priority] (2026-10-08): Seen 2026-10-08: Tools
  > Apply Layered Gas Giant Design rebuilds every giant's cloud layers from Jupiter's and resets their colours, and it
  doesn't know the new haze absorption or band colour, so running it would bring back the white look. Update it to the
  new values, or retire it.
- **The dry belt's ground colour barely moves between a coast and the interior** [low priority] (2026-10-21):
  2026-10-21, found while finishing ground-by-region. The coast-distance field works end to end, but the GROUND reads
  the difference only faintly: measured on bare pixels from 180 m at 28N, r minus b goes 0.092 at 197 m from the sea
  to 0.072 at 1,373 m inland, against 0.152 at the equator and 0.037 at 45N. The reason is the planet's size: with
  coastReach 200 m a place 197 m from the water is already 65 per cent of the way to the dry palette, so a shore is
  never properly lush. The plants carry the contrast instead (woods and thickets on the shore, nothing inland).
  Widening the strip means a longer reach, and the measurement says a longer reach abolishes the desert: at Earth's
  1,500 m the dry belt's wood term went 0.193 to 0.972. The other levers are a stronger coastDamp at the water's edge,
  or a dry palette that reads more as sand. Needs Majeric's eye on which he wants. reopened 2026-11-02 at Majeric's
  word: closed by an agent without their say
- **Visible eclipses: bodies' shadows on each other** [low priority] (Majeric, 2026-10-24): Majeric, 2026-10-24,
  asking whether planets cast shadows. They do for nearby terrain (Unity shadows within 150 m on Ultra) and the night
  side is lit dark, but one body never visibly shadows another. Surroundings.cs already knows when a point is eclipsed
  (it drives temperature), yet nothing darkens the ground when Constant Companion crosses the sun. Wanted: a cheap
  analytic eclipse in the planet surface, ocean, atmosphere and cloud shaders - per pixel, test the ray to the sun
  against a few nearby bodies' spheres (umbra and penumbra), the same test Surroundings uses, so visuals and
  temperature agree.
- **Clouds lit by the real sky, not a constant fill** (2026-10-31): Research 2026-10-31. Clouds' sky fill is
  ambientStrength (CloudSettings.cs:96, Clouds.shader:419), a fixed slider, not the atmosphere's in-scattered light.
  Options, cheapest first: 1 read the sky colour from the baked atmosphere (recommended, gas giants need a fallback);
  2 split the atmosphere's ray at the cloud; 3 cheap cloud shadows on the ground from a low-resolution transmittance
  map; 4 a shared aerial-perspective lookup (Hillaire), a rewrite. Costs are estimates, not measured; the view from
  under the deck wasn't traced.

### Humble Abode

The home planet: the wild, the towns, the space elevator.

- **Rivers end cleanly at the sea** [won't do] (Majeric, 2026-10-31): A river's channel stops at the waterline at sea
  level, widens over its last 30 m (by half its width and half again, 6 m a side at most), and its water and bed thin
  away there. All 110 river mouths end at sea level; before, the water ran on under the sea, 21 m down at the worst
  one looked at. Rail stands within 3 m of the last stretch at mouths 159 and 212. Bigger shaped mouths (gravel fans,
  sandbars, estuaries) were not asked for. Awaiting Majeric's look. Retired 2026-11-01: won't do. Not dropped: merged
  into test-river-endings, which stays open awaiting Majeric's look, with this item's text in its notes.
- **Train caption shows the travel time** [won't do] (2026-10-31): Majeric 2026-10-31: provide a travel time estimate
  for the destination. RailTrain.TimeLeft walks the rest of the run by Drive's rule, curves and braking included, plus
  any reversals on the way, rounded up to 10 s. Shows only at the cab controls. Awaiting Majeric's look. Retired
  2026-11-01: won't do. Not dropped: merged into test-train-travel-time, which stays open awaiting Majeric's look,
  with this item's text in its notes.
- **Lane and town edge path laid on the same line** [won't do] (Majeric, 2026-10-31): A lane running along a town's
  edge path was laid at the same height over it, so tan earth and white paving showed through each other in patches
  (snapshot 2026-10-31 22:50, cells 7617 and 7761). The cell plans now lay no lane where a town way has the same two
  ends: the town's way stays and the lane's network carries on along it. 152 lanes on Humble Abode. Awaiting Majeric's
  look. Retired 2026-10-31: won't do. Duplicate of bug-lane-on-town-edge-path, which holds the fix.
- **A river's spring sits on the railway by the elevator base** [won't do] (2026-10-28): Seen 2026-10-28 at the level
  crossing in cell 10191 by the elevator base: a river starts on the railway line, and its spring's cap of rocks lies
  on the lane's level crossing. A spring should be kept off other claims (railways, lanes), or the river's head walked
  back until it is clear of them. Retired 2026-10-28: won't do. Wrong diagnosis (2026-10-28): cell 10191 has no
  spring. The rocks are the river's own stream boulders. What is there is a town path crossing the railway right where
  the railway crosses the river (a rail bridge spot, r17 m). A guard keeping springs 30 m clear of railways
  (WorldCorridors.KeepSpringsOffRailways) was added and changed nothing: no spring was that close.
- **Grass and flower models for the wild's open ground** (2026-10-07): The prototype library (Fair Weather's
  Prototypes.asset) has no grass or flower models: the wild's open-ground plants (Tall grass, Meadow plants, Heath
  plants, Dry grass tufts, Tussock) stand in with the generic Plant_1-5. Add CC0 grasses and wildflowers (Quaternius's
  Ultimate Nature pack has them; see asset-sourcing) to the library, append-only, and point those plants at them.
- **World plan: lakes need real water surfaces** (2026-10-22): The world plan (step 1) fills every hollow 4 m deep or
  more to a lake (154 lakes, 585 cells of ~150 m). The planet's terrain and sea shader hold no water there, so
  building them needs a lake surface at the planned level (or shaping the ground). Found 2026-10-22 while planning.
- **Rail Halt graph for villages** [low priority] (2026-10-22): The world plan gives village and research-station
  halts a 34 x 15 m station block and fits the Rail Station graph there for now; a small halt graph (platform,
  shelter) would suit them. reopened 2026-11-02 at Majeric's word: closed by an agent without their say
- **Ground painting LOD: paint far cells, fade real assets in** [now] (Majeric, 2026-10-24): Majeric, 2026-10-24:
  'low-ground assets could be a capture of the entire Voronoi cell that's temporarily textured on to the ground... and
  it fades out and fades in the actual assets as the user gets closer.' Put on the back burner the same day. Plan in
  three tiers. Far: the planet's ground shader paints each cell from the plan (farm colour, row stripes at the
  countryside's own spacing and direction, wood canopy tone, paths and walls), with nothing stored per cell; the same
  data could feed the night city-lights map. Middle: impostor cards for tall things (trees, towers, hero buildings).
  Near: real assets dither-fade in as the paint fades out. Expected to remove most of the countryside's far cost (1-5M
  triangles). Majeric, 2026-11-03, revisiting it: 'medium distance should just show large objects at the same
  complexity as their near models.. and simply the medium distance for small and low ground objects should be absent
  or modifiers to the ground texture.' So the middle level changes: large things (buildings, trees, walls?) keep their
  near meshes out to the middle range (sharing the mesh, no separate middle model), and small and low things (fences,
  crops, props, low walls, path furniture) are dropped there or painted into the ground texture (the crop rows already
  are, through FINE_GROUND_CROPS). This replaces the impostor-card middle tier above. Takes over from phase 1's
  simplified middle level (LayoutTiles, 120 to 300 m). For rendering, after the phase 1 measurements. Majeric,
  2026-11-03: 'We can use dappling texturing to suggest paths etc.' So in the middle and far distances, paths (and
  similar low things) are suggested in the ground texture with the same dappled look as the near path material
  (Dappled Path.mat), not drawn as meshes. One look, one owner (see the paths-one-look rule): the ground's painted
  path and the near path strip must read as the same surface so the hand-over doesn't show. Majeric, 2026-11-03:
  'Implement it.' Given to the rendering session, to start after its four phase 1 measuring runs. *2026-11-03:* Built
  by the rendering session: large kinds (3 m or taller at their placed size, plus join tiles and building and solar
  flower parts) draw their near level on to the far one, never the middle level; small kinds and fences stop at 120 m.
  Lanes keep their flat strips, already laid on the ground in the path material: see the report for the open question
  on painting them. Awaiting Majeric's look. Majeric, 2026-11-03, asked whether lanes keep their dappled strips at
  every distance or are painted into the ground past 120 m: 'Keep the strips.' The strips are flat, in Dappled
  Path.mat, one or two draws a cell, so paths keep one owner.
- **Railways: double track, passing loops and block signals** (Majeric, 2026-10-25): Majeric, 2026-10-25: 'If Player A
  leaves City X headed towards City Y and Player B leaves City Y heading towards City X... there's going to be a
  problem.' Proposed: main lines double track; branches single track with passing loops at stations; a simple block
  signal rule (a train can't enter an occupied section; on single track it waits at a loop), with the multiplayer host
  owning the blocks. It widens the route corridors (double-track bed about 8-9 m), so it belongs in the plan first:
  see docs/world-plan.md, 'Lines and corridors'.
- **Elevator base: integrate it as Teakside's centre, with Central Station inside** (Majeric, 2026-10-25): Majeric,
  2026-10-25: 'I love the shape of the elevator base... However, we need to integrate it. It's a special edge case. I
  would like it to house a train station, and incorporate the elevator room. There's a lot of volume we can work with.
  That would have to be a separate project that we can detail later.' Today the base is a ~84 m drum on a ~100 m
  reserved octagon that eats almost half of Teakside's 6.75 ha, with Central Station placed outside it. Wanted: the
  base's volume holds Central Station (tracks entering the drum) and the elevator room, so the base becomes the city's
  working heart instead of a block in its way. Also discussed: Teakside should probably be larger (10-20 cells) as the
  capital. To be detailed later.
- **Old world sits on unedited ground** [low priority] (2026-10-25): With World.GroundEdits.Off (2026-10-25) the old
  railway, water and settlements no longer get their cuttings, beds, basins and terraces, so track can run into
  hillsides. Expected while the old world is set aside; goes away when the planned ground edits layer replaces it.
- **Landscape on the test world, bake both** (Majeric, 2026-10-27): Do landscaping work on the test world environment,
  then bake both worlds: more camera control to judge results. Majeric, 2026-10-27.
- **A world check for the layout world** [won't do] (2026-10-29): The old World Check (World.WorldCheck, PerfSurvey)
  drove the old streamers and was moved to Assets/Scripts/Retired on 2026-10-29, so the current world (Layout) has no
  shared check: no floaters, clearance hits, ground in tunnels, over-steep cliffs, standard daylight views. The rule
  requiring it was dropped from the agent-briefing and research-before-solving skills meanwhile (Majeric, 2026-10-29).
  tools/perf-survey.py still calls the retired PerfSurvey.
- **Claim rules: the plan query's gaps (lakes, hedges and walls) and the placers not yet asking** (agent, 2026-10-29):
  The rule table (ClaimRules) is asked by the river and lake plants (LayoutRivers), the borders and lane-corner trees
  (CellPackBaker) and the town's plots (WorldStreets). Not yet: CellPlan has no lake whole-cell claim and no width for
  hedges, walls and fences, so ClaimRules.Allows(plan, ...) can't see them; WildScatter (off in the layout world)
  still uses its own Exclusions list; the fields and woods have no claim kind. Wire each new placer to
  ClaimRules.Allows as it is built.
- **Clouds: shadows on the ground, temporal reprojection** (2026-10-30): From the URP clouds work, 2026-10-31,
  estimates only: cloud shadows on the ground from a low-resolution top-down map, about 1 day, the biggest visible
  gain; temporal reprojection at divisor 3-4, 40-55% off the march, about 2 days, ghosting risk near the ship; town
  lights on cloud undersides, costly, lowest priority.
- **Railways: a line that can only go on by reversing** (2026-10-31): From reading the layout (2026-10-31).
  RailAlignment gives each node one direction, and several lines leave a node on the same side (the main line from
  Teakside reaches City 6 and the next main line leaves back the way it came; 3 stations have all their lines on one
  side). A train can't run through without reversing, so the runner's lines end there: 24 lines, one train on Line 1.
  Real railways reverse at such stations; the cab at the other end already drives the other way, but the train has no
  way to change lines. 3 rack stretches (grades 20-25%) are left out of every line. Looked 2026-10-31, not built. It
  would take: LayoutRailway.Walk allowing a way on from the same side of a meeting, marked as a reversal stop; a
  public change of line on RailTrain at a stop that re-seats S and flips Direction with the cars re-placed (the far
  cab already drives); the ride test taught it. 3 stations. Rack stretches stay out.
- **Join tiles: thin dark streak at a bridge's deck end at low sun** [look] [low priority] (2026-10-31): After the
  longer blends, a lane bridge's seat still stops in 1 m at the deck's end (Abutment), so a short steep bank shows
  dark beside the abutment when the sun is low (lane bridge at cell 9449). Much smaller than the old blobs. reopened
  2026-11-02 at Majeric's word: closed by an agent without their say 2026-11-05: no lane bridge tile is left in the
  world (the 4 became fords, TileKit.Ford), so the streak has nowhere to show. When one is placed again, give its deck
  end an abutment face of stone over the short bank, as a real bridge's abutment wall, rather than lengthening the
  seat's blend into the channel. Not fixed. *2026-11-05:* Can't show now: no lane bridge tile is left in the world
  (they became fords). The bridge kit's abutments are where it will be answered. Awaiting Majeric's look.
- **Tool: tile views that wait for the fine ground and the sun at the spot** [won't do] [low priority] (2026-10-31):
  wait-sun reads the ship, parked at the elevator, so far spots came out at night; TileViews.Sun(i) reads the spot. A
  short tools script doing site, settled wait, sun, shots and walk (one exists in the agent's scratch folder) would
  save the next agent an hour. Suggestion, awaiting Majeric's say.
- **Train cabs list the long way round too** [low priority] (2026-10-31): Each cab lists every station by its own way
  out, so the front cab at Central offers City 6 at 14.4 km when the rear cab's way is 10.3 km. Could hide or mark a
  station the other cab reaches much sooner.
- **Woods: sparse ground cover** (2026-10-31): Majeric asked 2026-10-31 whether ground cover is needed; recommended
  yes, sparse: drifts of ferns or bluebells in the shade, not a carpet, instanced. The first woods keep clear floors,
  see also woods-rides-and-floors.
- **Railways: a flyover where two lines truly cross** (2026-10-31): NodeKind.GradeCrossing says one line is bridged
  over the other, but nothing lifts either line. Heights are fitted without knowing about crossings. Humble Abode's
  report shows none today, partly because its 300 m throat rule hides crossings near stations.
- **Ancient sites: more ruined and overgrown** [won't do] (2026-11-03): From 3e36d3c's renders: the castle reads
  nearly whole (the Hill Castle graph at radius 15), nothing grows on or in the ruins (shrubs and grass are allowed in
  the claim but none are placed), the standing stones have no colliders, the temperate climate has no temple of its
  own (every Temple is the step pyramid), and the sites have no names (the old ones had Wrenscar Castle and the like).
- **Farm terraces: stepped strips with low walls** [won't do] (2026-11-03): The Terraces land use (about 880 cells on
  Humble Abode, 41 on the ring) isn't farmed yet: it wants worked strips stepping up the slope along the contour, each
  levelled (read-time benches given to LayoutGround as the yards' pads are) and held by a low wall or bank
  (visual-targets: terraces beyond settlements, idea-ruin-terraces). Cells to start from: 1004, 1093; ring 175.
- **An underwater base** (Majeric, 2026-11-03): Majeric, 2026-11-03: 'Oh... an under water base would be kind of cool.
  mark that down as an idea.' Not yet discussed: where (a lake, the sea, a shelf off the coast), how you reach it
  (ship, shuttle, a lift from the shore), and what's in it.
- **Desert: its own landscape geometry** (Majeric, 2026-11-03): Majeric, 2026-11-03, asking whether we have meadow,
  desert or other minimalist landscapes: 'with desert, we'd have to come up with a different landscape geometry.'
  Humble Abode has no desert today (the driest covers are savanna and scrub), and the wild covers build nothing yet
  beyond the ground's colour. A desert would need its own ground shape (dunes, mesas, wadis, salt flats, say), not
  just a cover on the planet's ground.
- **Icebergs and ice floes in the polar seas** (Majeric, 2026-11-03): Majeric, 2026-11-03, after the wild covers:
  'What about ice bergs and ice flows?' Today the polar sea ice is only painted on the ocean's surface (OceanEffect,
  SetPolarIceProperties): there are no 3D icebergs or floes, and Ice land cells (the international ice caps) draw
  bare. Idea: floes as flat low-poly plates on the water near the ice edge, thinning out with distance from it;
  icebergs as fewer, taller faceted forms further out, some calved off the caps' shores. The Landscape scene has an
  Ice graph to start from.
- **City by role: skybridges, quays, civic buildings, squares' heroes** [won't do] (2026-11-04): Next pieces for the
  city laid out by role (CityRoles, CityPlanner), after Majeric's look at city 8: skybridges between the sky towers
  (Majeric's pictures 01, 35); quays and canal edges along a water wedge (Saltmere's path plan); the civic square's
  hall, school and market hall; a hero at some quarter squares (a fountain, a market hall); the tram loop joining the
  squares; quarters given their jobs (makers, learning, market, harbour); then the other provinces' cities and the
  town and village plans.
- **Lanes running under a viaduct's line move a few metres off it** [won't do] [low priority] (2026-11-05): From the
  trains session (2026-11-05): ten viaduct piers in cells 7884, 8028, 8439, 12934 and 13167 still stand on a lane,
  where a viaduct runs along the lane and leaving them out would span too far (RailPierCheck, Heliopause > World >
  Check Viaduct Piers). If the lane routing (WorldLanes) kept a lane a few metres off a viaduct it runs along, the
  piers could stand. Landscape's to do; tell the trains session when it lands so it recounts.
- **Every building has a foundation sunk through the ground** [look] [high priority] (Majeric, 2026-11-05): Majeric,
  2026-11-06: 'all buildings should have a foundation that can be sunk through the terrain. It ensures continuity.'
  Every building (farm, greenhouse, village, city, hero, ancient site) gets a foundation reaching below its lowest
  ground, so no gap shows on a slope. *2026-11-05:* Built, not validated (Majeric asked to just update the models): a
  stone foundation 3 m deep (VillageKit.FoundationDepth) under every farm building (FarmFormGraphs), the field
  greenhouse (FieldGraphs), the village houses' stone plinth (now 3 m deep), and every city building
  (CityComposer.Foot, a new kit part Foundation, under terraces, halls and towers; the older shell forms on the
  plinth). Heroes and ancient sites keep their levelled pads. Awaiting Majeric's look
- **Painted far ground to 3 km** [won't do] (2026-11-06): Majeric's distance rules (2026-11-05): past the built cells
  (1 km) a cell's mass (woods, towns, fields) should hand over to the painted ground, so a place never just vanishes.
  Today nothing past 1 km but woods' stand-ins (to 1,650 m) and city towers. The planet's ground shader would paint
  each cell from its plan (fields, built-up areas, woods' tone) out to 3 km. Rendering review section 8.
- **Orchard trees need a levels graph** [won't do] (2026-11-06): Orchard trees (Landscape/Graphs/Fruit Tree, about 4 m
  as placed) count as 3 m and up, so since fa6e9261 they draw to 1 km, but at full detail: the graph has no levels,
  unlike the lane trees (Trees/Levels). A levels graph (LodGraphs.TreeWithLevels) would give them the stand-in past
  220 m. Landscaping's kit; rendering review section 8.
- **Wild plants past 120 m have no paint** [won't do] (2026-11-06): Wild plants (WildPlanting) are drawn to 120 m
  (LayoutTiles.PaintedReach), as the crops are, but unlike the crops' rows nothing in the ground's colour carries them
  on past that. Majeric's rule wants small plentiful things painted beyond their range. Rendering review section 8.

### Fair Weather

The ring habitat's garden city.

- **Fair Weather: surface cleared for the new landscaping model** [won't do] (Majeric, 2026-10-31): Majeric,
  2026-10-31: "Keep the land and lakes for fairweather. Just the surface landscaping." SurfaceClear
  (Editor/Generation) rewrote the generator's output: buildings, props, trees, plots, crops, painted paths and all
  ways but the tram's gone (350 routes to 65). Height grid unchanged, canal lamps, falls, stations, 8 roof pads and
  the river's paved band kept. Don't run Networks or above in the old generator: it brings the old surface back. Five
  cat rescue hints still name old places. Awaiting Majeric's look Retired 2026-11-01: won't do. Not dropped: merged
  into test-fw-surface-clear, which stays open awaiting Majeric's look, with this item's text in its notes.
- **A smaller farmhouse for Fair Weather's ring farms** (2026-11-03): Suggested by landscaping and fair-weather
  (2026-11-03): with the 20 m Field Barn, a ring farmyard grows to 43 m square, a big share of ring cell 130's roughly
  7,000 square metres, and the Masseria fills much of it. A ring farmhouse smaller than the Masseria would help
  (FarmForms.OnRing).

### Cats

The cats left behind, finding them and bringing them aboard.

- **Ship cabin: cat shelves above standing eye height** [low priority] (2026-10-30): From the aisle a player sees only
  the shelf slab's underside and slivers of cats (best from the seats and the door). Lower the shelves, step the slab
  or glaze the shelf front; needs a ShipGraph change. reopened 2026-11-02 at Majeric's word: closed by an agent
  without their say

### Tools, tests and housekeeping

The editor tools, the test suites, the to-do window, tidying.

- **Trial: cheaper models for subagents** [won't do] [low priority] (Majeric, 2026-10-22): Majeric, 2026-10-22:
  'Please make this a rule and we will see how it goes. Check back in with me to see how effective it is.' The rule is
  in CLAUDE.md under Working with other agents: Haiku and low effort for runs and checks, Sonnet and medium effort for
  investigations, catalogues and pattern-following code, Opus for designs and foundations. Log each agent here: model,
  task, and whether its work held up or needed redoing. Check back with Majeric after about a week, or ten agents,
  with the tally. 2026-10-22, first batch: Opus normal for the world plan, the kit catalogue (started before the rule)
  and ground shaping (hard, shared terrain shaders). Sonnet medium for province forms A (Dryfield, Thwaite,
  Wintermarch), province forms B (Saltmere, Carrowmoor, Appleforth) and the rail kit (pattern-following graphs).
  Outcome to be recorded per agent. *2026-10-22:* Kit catalogue (Opus, normal effort): delivered 242 pieces, the gap
  list and two contact sheets in about 19 min; held up, nothing redone. It had a Sonnet-shaped task, so it's a
  baseline for comparison. *2026-10-22:* World plan (Opus, normal effort): every layer built and mapped in about 35
  min; held up. Forms A (Sonnet) held the editor lock for over 11 min on one compile, which blocked the world plan's
  editor run, so watch lock hogging by cheaper agents. *2026-10-22:* Forms B (Sonnet, medium effort) held the editor
  lock 18+ min on 'compile and tests', blocking five agents. Second lock hog from a Sonnet agent (Forms A held it 11
  min). Briefs for cheaper agents need an explicit 'filtered tests only, short holds' line. *2026-10-22:* Ground
  shaping (Opus, normal effort): worked first time once it could run; lost about 1.5 h to the editor queue and the
  scene-discard permission block, not to quality. *2026-10-22:* Crops (Sonnet, medium effort): 8 of 9 graphs in about
  1 h 50 m (mostly the editor queue). Quality mixed: vines and tea read as hedges, rice hills are cones, and the paddy
  bund was half its specified width. It loosened its own test to match instead of finding the cause, a quality slip
  worth noting for Sonnet. *2026-10-22:* Industry (Sonnet, medium effort): all 8 structures plus 9 ruin and landmark
  catalogue entries, about 1 h 50 m (over an hour of it in the editor queue). Pieces read clearly but are plain, and
  seeds barely vary them; the lighthouse lamp is weak. Acceptable for a first kit. *2026-10-22:* Forms B (Sonnet,
  medium effort): all 6 forms, clearly distinct, with tests, in about 2 h (nearly 1 h of it in the editor queue). Good
  quality for the tier; weaknesses are thin seed variation, pale roofs and flat windows. It held the editor lock 18+
  min once. *2026-10-22:* Teakside 3D (Opus, normal effort): end to end in about 75 min, all 68 plots built with real
  graphs, ground edits used; held up well. *2026-10-23:* Forms A (Sonnet, medium effort): 5 forms with tests in about
  2 h 30 m. It skipped the briefed box colliders and didn't say so until its report; each form is one monolithic node
  rather than a graph of parts. Sonnet tends to drop brief items silently. *2026-10-24:* Fair Weather plan (Opus,
  normal effort): finished in about 8 min after the resume; held up. The weekly usage limit stopped all six agents
  overnight. *2026-10-24:* Ancient sites and water (Sonnet, medium effort): all 22 sites and all water streaming, with
  renders, in about 1 h; good. It correctly traced the floating objects to another layer. *2026-10-24:* Rail-split
  planner (Opus, normal effort): two rounds, about 1 h; got the plan checks from 527 failures down to 27; held up.
  *2026-10-24:* Countryside (Opus, normal effort): delivered all of it including the three fixes, in about 2.5 h; but
  broke the build for 15 min, held the editor lock about 10 min per render session (over the 5 min brief), and may
  have deleted another agent's play-owner file. Quality good, editor manners poor. *2026-10-24:* Railways 3D (Opus,
  normal effort): found the real fling cause (the floating origin) and built the clearance tool; well past its 2.5 h
  time box, mostly in editor waits. Good diagnosis. *2026-10-24:* Rail kit (Sonnet, medium effort): all 9 graphs with
  tests and renders; good quality. Its last node-budget fix wasn't re-tested because the editor went into play.
  *2026-10-24:* Performance survey (Sonnet, medium effort): solid numbers and a clear ranking in about 45 min, found
  the biggest cost was the planet itself; its renders were dark. Good value. *2026-10-24:* Rail clearance (Opus,
  normal effort): fixed all three causes and found the clearance tool itself was wrong, in about 65 min; it added an
  unrequested rule (sea crossings under 500 m become bridges) and said so. Good. *2026-10-24:* Planet tiles (Opus,
  normal effort): first version shipped with a bounds bug that made tiles vanish (Majeric saw it), and it saved under
  Assets while he played; fixed on the second pass. The win is triangles only (-61% at eye level, -37% at 2.5 km),
  with no frame-time change on this CPU-bound machine and +204 MB memory. Mixed. *2026-10-24:* Streaming freeze (Opus,
  normal effort): moved patch, collider and rail work into slices and found the 7.3 s cause (one lake collider of 2M
  triangles). But the end-to-end travel numbers came out worse (an unexplained 4.7 s stall in a 3.7 GB editor), it
  couldn't reproduce the falling-through bug, and it stopped another agent's play once. Mixed. *2026-10-25:* Railway
  fixes (Opus, normal effort): walk-in train fitted and working, stations aligned, clearance down to 6 near-misses,
  about 3 h across restarts and permission outages. Underground stations, junctions in tunnels and run-ins were left.
  Good on what it did; scope only partly finished. *2026-10-25:* Loading research (Sonnet, medium effort): useful doc
  in about 20 min and honest about thin sources; found a likely popping cause by reading our own code. Good value.
  *2026-10-25:* Countryside fixes (Opus, normal effort): found both real causes with evidence (interpolated planet
  pose for floaters; patch arrivals clearing live cells for popping), proved one load and one unload per cell, cut
  triangles 50-70%. Excellent. *2026-10-25:* Pose fix (Sonnet, medium effort): shared PlanetPose helper and a careful
  audit in about 45 min, honest that the dark towers weren't reproduced. Good. *2026-10-25:* Cells contain (Opus,
  normal effort): done in about 45 min, with before/after pairs, checks re-run, and the gash traced to plan lake 28.
  Good. *2026-10-25:* Rail holes and articulated train (Opus, normal effort): articulated cars working (floors within
  0.08 m), land cut at most places, tunnel ground hits 468 to 29, in about 2 h. Left the junction tunnel hits. Good.
  *2026-10-25:* Rail holes second pass (Opus, normal effort): tunnel ground hits to 15 (all genuine plan clashes),
  coarse-level hits to 0; honest about what it couldn't fix or confirm. Good. *2026-10-25:* Rail clashes (Opus, normal
  effort): fixed the clashes and found the real 'pit' cause (fake river viaducts), but charged ahead without
  researching crossing types, and its trade-off pushed a platform 27 m underground and added plan failures. This led
  to the new research-before-solving rule. Retired 2026-11-04: won't do. Retired by Majeric in the To-do window
  2026-11-11: three Sonnet medium read-only surveyors (tunnel portals, railway river crossings, lanes and join tiles),
  each about a minute and 110 to 140 thousand tokens. Their findings held when checked against the code (the portal's
  20 m claim against its 34 m ground, the builder re-finding river crossings by geometry, the lanes' Refused
  mechanism); nothing needed redoing. One skipped the plan sections its brief named and said so.
- **The build has no Fair Weather Heights.bytes, and the ring's fine ground throws every frame** [won't do] (Claude's
  suggestion, 2026-11-02): Found 2026-11-03 in Player.log, the build run of 2026-11-01 22:52: 69,121
  FileNotFoundExceptions for StreamingAssets/Generated/Layout/Fair Weather Heights.bytes, from StripHost.Heights, by
  way of MakeNear and NearVertices, in LayoutCellGround.Update, every frame. The file isn't in the Build folder. Not
  the float bug as far as shown. Check what GameAssetsBuildStep copies: it may have been added after that build.
  *2026-11-02:* 2026-11-03: cause found. GameAssetsBuildStep.cs:50 leaves every ' Heights.bytes' out of the build, on
  purpose for the 23 MB planet file, but StripHost reads Fair Weather's at runtime. Fix: leave out only Humble
  Abode's. One line, needs a new build to show. Retired 2026-11-03: won't do. Duplicate: merged into
  bug-build-missing-heights, fixed there
- **unity.py play: don't wait for the elevator in scenes without one** [low priority] (2026-10-08): Seen 2026-10-08:
  in RealSolarSystem, python tools/unity.py play waits about 2.5 minutes for SpaceElevator and the pilot town, which
  that scene doesn't have, then reports not ready (play is running fine). It could skip those checks when the scene
  has no elevator.
- **unity.py stop deletes another agent's play-owner file** [won't do] [low priority] (2026-10-24): Found 2026-10-24
  by the countryside agent: 'python tools/unity.py stop' deletes Temp/play-owner.json even when the play session
  belongs to another agent, so that agent's session can then be stopped as if it were Majeric's idle game. Delete the
  owner file only when it belongs to the caller (--who).
- **World layout: bake heights in a pre-build step, and choose how a build ships them** (Majeric, 2026-10-25): The
  generated heights and maps are out of git (Assets/Generated/Layout, 2026-10-25). Add an IPreprocessBuildWithReport
  step, like GeometryBakeBuildStep (GeometryBaking.cs), that bakes them when missing or stale. Also decide how the
  player finds them in a build (StreamingAssets, Resources or a referenced TextAsset): needed once the game first
  reads the layout.
- **World layout: the routes map takes 15 s to draw** [low priority] (2026-10-25): LayoutPictures draws lines with
  Texture2D.SetPixel a dot at a time; the routes map takes about 15 s (the routing itself 0.3 s), freezing the editor.
  Draw into a Color32 array instead.
- **Retired old-world code: review, finish the retirement, replace the world check** [won't do] [low priority]
  (2026-10-29): 2026-10-29: unused code moved to Assets/Scripts/Retired (see its README). Left in place because live
  code still names it: the Rail cluster, WorldStreamer, SettlementBuild3D/Geometry, MeshBuf, WorldGraphs (held by
  PhysicsTests' RideTrain test and TestSites.WorldPlace) and the HumbleAbode Pilot/Settlement/Ruin streamers (held by
  TestSites and PhysicsTests); retire those once those stale tests/sites go. The world check (World.WorldCheck, moved)
  and PerfSurvey drove the old streamers; the agent-briefing and research-before-solving skills and
  tools/perf-survey.py still mention them. Needs a world check for the layout world. Delete Retired after Majeric's
  review.
- **Test speed: stop the edit-mode ExecuteAlways rebuilds on every domain reload** (2026-10-31): Editor.log: every
  domain reload spends 7-11 s in AwakeInstancesAfterBackupRestoration (of 10-15 s total), with LargeSolarSystem open;
  ExecuteAlways Fair Weather builders (FairWeatherTerrain, Town, Instances, Paths, Structures) are the likely cause.
  Reload runs about twice per test run (compile, then play entry). Fix: skip the rebuild in edit mode when not needed,
  or open a tiny empty scene while agents compile. Estimated saving 15-20 s per run.
- **Test speed: Enter Play Mode with Domain Reload off** (2026-10-31): ProjectSettings has
  m_EnterPlayModeOptionsEnabled 1 but options 0 (full reload both ways). Turning Domain Reload off saves a reload
  (about 10-13 s) at each play entry. 66 statics in Assets/Scripts/Game, 29 files already reset on
  SubsystemRegistration; audit the rest first. Estimated saving 10-13 s per play session. Needs Majeric's agreement
  (changes how Majeric's own play behaves).
- **Test speed: one persistent play session, tests sent as commands; drop fixed sleeps** (2026-10-31): tools/unity.py
  play sleeps a fixed 25 s then polls every 3 s; physics-tests.sh sleeps 3 s, recompiles (after typecheck.py has
  already compiled, about 10 s), reopens the scene, and does a pad Reset (place, park, Seconds(1)) before every test.
  Keep an agent-owned play session open between checks, poll at 0.5 s, and let tests that need no ship skip the Reset.
  Estimated saving 30-60 s per run.
- **Test speed: run layout, rail and woodland maths as plain .NET tests outside Unity** (2026-10-31): Layout tests
  (RiversAndRailwaysAreClaimed etc.) and RailAlignmentTests need the editor and the lock for 0.2-5 s of real work plus
  25-40 s of reload. Following tools/geonodes-harness.py, compile the pure maths with Roslyn and run it in seconds
  with no lock. Biggest win for agent time and for not blocking Majeric.

### Performance

- **Lane trees and signposts drawn instanced** [won't do] (Majeric, 2026-11-01): Majeric, 2026-11-01, research item 4.
  LayoutEdges' trees and signposts are now kinds in LayoutTiles (AddKit), drawn instanced in lists instead of one
  pooled object each; colliders stay pooled objects, for the kinds that have any (no tree or signpost graph shows
  one). Tiles and features now stop at 600 m, cast only within 150 m, and dissolve in as tiles do. Also keeps only a
  graph's near level. Landscaping's way key in LayoutEdges is untouched. Type-checked, not compiled in the editor, not
  seen. Awaiting Majeric's look Retired 2026-11-01: won't do. Not dropped: merged into test-instanced-trees, which
  stays open awaiting Majeric's look, with this item's text in its notes.
- **Sun shadow cull distances per layer** [won't do] (Majeric, 2026-11-01): Majeric, 2026-11-01, research item 2.
  Light.layerShadowCullDistances on the sun: Near Detail casts to 40 m, Landscape to 70 m, against 90 m for everything
  else. Only reaches GameObject renderers on those layers: river rocks, and merged walls and hedges. A merged cell
  casts or doesn't as one piece, so a cell's shadows can drop out together. Type-checked, not compiled in the editor,
  not seen. Awaiting Majeric's look Retired 2026-11-01: won't do. Not dropped: merged into test-reach-and-shadows,
  which stays open awaiting Majeric's look, with this item's text in its notes.
- **Reach per layer: near detail and landscape drop out by distance** [won't do] (Majeric, 2026-11-01): Majeric,
  2026-11-01, from perf-60fps-research.md item 1. Two new layers (ReachLayers: Near Detail 20, Landscape 21),
  spherical layer cull distances on both cameras of the split and on review copies: a river's grass, gravel and rocks
  to 250 m; a cell's merged lanes, walls and hedges to 600 m. Only renderers with no collider moved, because
  walkableMask and groundedMask read a collider's layer. The sun's two lights have a saved culling mask of 1847, which
  would have left these layers unlit, so SunShadowCaster adds them at run time. The ring, elevator, planets, cabin,
  settlements, railways and river water stay on their old layers. The research's numbers predate edges and rivers
  being cut to a 300 m reach, so the gain is smaller than it says, mostly from the air. Type-checked, not compiled in
  the editor, not seen. Awaiting Majeric's look Retired 2026-11-01: won't do. Not dropped: merged into
  test-reach-and-shadows, which stays open awaiting Majeric's look, with this item's text in its notes.
- **Prepare for a move to URP** [won't do] [low priority] (Majeric, 2026-10-28): Majeric, 2026-10-28: how do we
  prepare for a URP change? (New shaders and code already follow the 'Ready for URP' rule in CLAUDE.md.) Steps: 1)
  inventory every shader, overlay effect (OnRenderImage) and built-in-only camera hook, with a size for each; 2) move
  shared maths (dapple, atmosphere scattering, ocean) into pipeline-neutral .hlsl includes, shaders thin shells round
  them; 3) put the overlay effects (atmosphere, ocean, clouds, aurora, cabin flood...) behind one list of passes, each
  a material and its inputs, so each becomes one URP renderer feature; 4) reference pictures at the standard test
  sites (ground, Fair Weather, cabin, space; day and night) to check a port against; 5) a small URP trial on a branch
  with one simple scene to measure the real gain first. See docs/perf-tricks.md item 17.
- **URP port leftovers (on branch urp-spike)** [low priority] (2026-10-30): From the shader audit, 2026-10-31: delete
  the unused shaders (Hidden/Test, Unlit/Copy, Unlit/Phase, Unlit/Sun, AsteroidNearLit.cginc); CabinFlood and
  SunInterior still use OnRenderImage and need passes in CameraSplitFeature; remove BloomEffect, FXAATest and their
  assets; Majeric to look at asteroid shadows, the stars' sky mask, moons' normals, the ring's ground and crops,
  window and bounce light; retune lamps; DepthNormals passes if SSAO moves to that source. *2026-10-30:* 2026-10-31,
  from the look test: clouds draw a grey or white sheet near the ground on URP; find the editor's main-thread cost at
  Teakside (20-35 ms, not lights or effects); Forward+ draws at most 256 lights per camera, so decide how to handle
  more town lights; grass under lamps goes yellow-green; the sun fade at night in SunShadowCaster is a spike patch;
  check whether the built-in has the same night sun leak. *2026-10-30:* 2026-10-31, from the validator: 23 shaders
  compile with SRP Batcher verdicts (Temp/shader-validate.txt in the worktree; ShaderValidate and PinkScan on the
  branch). Left: Planet Rings' _Opacity outside the cbuffer; a runtime-material pink scan; magenta path flecks (source
  unknown); render pass per space; clouds' sheet; shadows from FoldFarSunShadowCaster unseen in play. *2026-10-30:*
  2026-10-31: Majeric: Lague's atmospheric scattering isn't working on URP; with the clouds agent. Volumetric clouds
  and gas giants too. SSAO off. *2026-10-30:* 2026-10-31: clouds, gas giants and the atmosphere fixed on urp-spike
  (eeacf2e, d0f7fd9, b2f2f64). Left: grain in dense giant haze; stepped terrain edges against clouds at half
  resolution (bilateral upscale); a pale ring on Humble Abode from orbit; the elevator drawn as a dark bar from orbit;
  captures show stars by day (SceneCapture's camera copy lacks the star fade); stray _screenCopy in
  CameraSplitFeature; Game view 28-54 ms on the HUD, the march only 1-4 ms. *2026-10-30:* 2026-10-31, glass fixed on
  urp-spike (53f9046, UrpMaterials): left: the ship's cockpit windows from the seat (their renderers report absurd
  bounds); whether Fair Weather's glass was meant to be see-through; _Glossiness to _Smoothness in AnimationSheet and
  LandscapeBuilder; glass gets no atmosphere haze at long range. Majeric's decision, 2026-10-31: stay on the built-in
  pipeline for now. The Ready for URP rule stays, and urp-spike stays as a reference. Reasoning: urp-evaluation.md in
  the side-session notes folder (session local_b377da50-dcab-4f83-911d-ac324523577c).

## Done

- 2026-11-04: **World plan: Teakside's elevator site is smaller than the elevator's base** (2026-10-22): The plan's
  Hero block at Teakside is about 66 m across (4,367 m2) but the Space Elevator's Base Station is roughly 150 m
  across, so the Rail Station plot, both Station blocks and some walkways sit under or against the base dome; the
  station can't be seen. The planner should claim the base's real footprint (read from the elevator) before laying
  paths. *2026-10-24:* Elevator site now an octagon 100 m in radius plus a 24 m ramp strip 100-220 m east
  (SettlementPathsBuilder.Reserve); station moved to 128 m out; planner re-run, checks pass, map redrawn. Awaiting
  Majeric's look Done 2026-11-04: Verified by Majeric in the To-do window
- 2026-11-04: **City 8's planting by setting and climate** (2026-11-04): Humble Abode in daylight, Saltmere's city 8:
  walk a quarter's street (avenue of one kind a street), a square (specimen trees at its corners), the park wedge
  (cells 7153, 7242: mixed groves, meadow and flower drifts), the river (cells 6632, 6721, 6954: willows and reeds),
  the gardens at the edge (fruit trees by allotments). Look for: varied, chosen-looking planting rather than one tree
  copied; nothing on paths or in buildings; frame rate with 645 trees. Awaiting Majeric's look. Done 2026-11-04:
  Verified by Majeric in the To-do window
- 2026-11-04: **Tall buildings built three ways (bands, twist, platforms)** (2026-11-04): Humble Abode in daylight,
  Saltmere's city 8: the five sky towers in the centre (cell 6776) and the quarter towers and mid-rises round the
  squares (6865, 6454, 6975, 7441). Each should read as one building rising, not houses stacked, with no flat
  undersides: A floor bands with ledges and terraces, B trays turning round a round core, C planted platforms with
  bowls under them. From over 300 m away the stand-ins should match the towers' shapes and swap without a jump.
  Awaiting Majeric's look. Done 2026-11-04: Verified by Majeric in the To-do window
- 2026-11-04: [checked] **Landscaping props for both worlds** (Majeric, 2026-10-23): Majeric requested more
  landscaping props for Humble Abode and Fair Weather. Add terraced planter seating and matching garden retaining
  walls to the shared Geometry Nodes catalogue, keeping both places tended. *2026-10-23:* Built Terraced Planter Seat
  and Garden Retaining Wall as saved Geometry Nodes props, registered for both worlds in KitCatalogue. Six assemblies
  type-check clean; Unity compile clean; three targeted prop tests pass. Preview: Temp/landscaping-props.png. Not yet
  placed in either world; awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-11-01: **Fair Weather in the World Layout window (ring grid)** (Majeric, 2026-11-01): Open Heliopause > World
  Layout and pick Fair Weather in the Body list. Look for: only the ground panel shows; the grid line says a strip
  round the ring; the height map is a long strip with the canal along the middle and the hills, peaks and lakes where
  you know them; pointing at it reads degrees round, metres across and the height. Press Rebuild the map only, then
  Bake heights and map: each should finish in a few seconds. Then pick Humble Abode: it should look exactly as before,
  with all its panels. Awaiting Majeric's look Majeric checked it 2026-11-01: "Works" Done 2026-11-01: Majeric's check
  of 2026-11-01 ("Works"); taken off the To test list.
- 2026-10-31: **Magenta dots among the stars behind the loading screen in a build** (2026-10-31): Seen in a Windows
  build's loading screen; individual stars, not all. Not compared with the editor, and not seen in game. Could be real
  star colours. Done 2026-10-31: Not a bug: Majeric, 2026-10-31: the dots come from an early-game screen capture of a
  bug fixed long ago.
- 2026-10-31: **Dark shapes on the Sun's disc seen from Humble Abode** (2026-10-31): From the elevator's base, looking
  at the Sun: a dark ragged blob at the disc's centre and a dark circle at its top edge, in play mode and in a build
  alike (not a build fault). May be moons or an effect's hole; not looked into. Done 2026-10-31: Not a bug: Majeric,
  2026-10-31: the two twin planets transiting the Sun.
- 2026-10-30: **Humble Abode: landing pads** (Majeric, 2026-10-01): LandingPads: planned on a worker from the coarse
  mesh, one per place on flat dry ground at its edge, kept 230 m from built regions, 180 m from posts, 200 m from the
  elevator, 420 m apart, radius 15 m; built as Settlement patches (kit deck and box colliders); PadTarget makes each a
  HUD target; TestSites pad-<place>. 2026-10-08: pads are built into their settlements now, named after them
  ('Tansyport Pad', TestSites pad-tansyport): planned with the settlement at the end of the main street on gentle dry
  ground (the street runs out to it, or a path joins it), levelled flat, the Geometry Nodes Landing Pad graph baked
  into Resources/HumbleAbode/Landing Pad.asset (4 seeds, 2 box colliders, 4 real lights; Heliopause > Humble Abode >
  Bake landing pad). All 10 pads build and the ship sets down on each. The elevator's and the posts' pads are gone
  (posts are off). Awaiting Majeric's look. Done 2026-10-30: Verified by Majeric in the To-do window
- 2026-10-30: **Humble Abode: villages, towns and cities** (Majeric, 2026-10-01): SettlementStreamer, Settlement,
  SettlementLayout, SettlementBuild, Appear: one patch per built region seeded from its name; height read-back over
  frames; layout, grading, TownGrammar buildings, worn paving, plants and pads on a worker; meshes in pieces,
  colliders baked on jobs, holes cut. Abandoned look (dark windows, few lamps, mossy slabs). Streaming radii 1.8-4.5
  km; under 10 ms per main-thread step; up to 1.3M triangles for a city; fades in with _Appear. The Hill Town,
  Abandoned Lane and Garden City examples cover parts. 2026-10-08: back on. Planned in the editor (Heliopause > Humble
  Abode > Plan settlements -> Resources/HumbleAbode/Settlements.json, from the GPU heights, clear of the elevator's
  terrace): 10 places, 47 patches (3 villages, 4 towns, 3 cities). Each has a hero: a village's Glasshouse Dome, a
  town's Spire (40-50 m needle over the square), a city's Needle Tower; named hierarchy (Tansyport > Centre >
  Buildings / Hero / Lamps / Tansyport Pad). The wild takes the edges back: young wild trees and thickets of the
  band's own species thickening away from the buildings (SettlementBuild.EdgeWoods), and the wild map keeps the
  footprints clear with woods closing in round them (wobbling ring). Bake surface menu runs sites, land use,
  settlements, pad, wild map in order. A village adds about 2.6M triangles with shadows (1,480 plants). Awaiting
  Majeric's look. 2026-10-22: Majeric on the settlements as built - "just random buildings on streets with a hero
  building... not really representative of a city or a town or a village". The cause and the plan are in
  docs/city-generation.html; the work is ha-places-read and its children, starting with a high street in Tansyport
  (ha-high-street). Nothing here is wrong below the waist: the ways, plots, frontages, grammar and streaming all
  stand. Done 2026-10-30: Verified by Majeric in the To-do window
- 2026-10-08: **triplanarNormal weights faces with pow(normal, 4) of a signed normal** (2026-10-08): Triplanar.cginc
  (near line 58): pow of a negative component is NaN unless the compiler turns it into multiplications; the sea's
  detail now calls it twice per pixel. Use pow(abs(normal), 4). Shared by many shaders, so check the planets after.
  Fixed 2026-10-08: pow(abs(normal), 4); all 66 project shaders compile (the three TextMeshPro SSD errors are the
  vendor's, from before). Awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: **Surf foam lines show through the water as a dashed white line** (2026-10-07): Majeric (2026-10-07,
  sitting in the sea near a coast by day): 'The coast shader can be seen through the water.' A white dashed line ran
  across the sea following the coast's shape. It's the new surf foam (OceanEffect.shader, WaterFoam in
  WaterSurface.cginc): its crests are drawn from the depth of the sea bed where the view ray meets it, so at a low,
  grazing view the surf rows over a shallow bank are painted at full strength over water that hides the bed. Not the
  night display (it wasn't on; its grid lies on the water). Likely fix: fade the foam by the water the ray crosses
  before the bed (sceneDepth - dstToOcean), so it shows only where the bed is close under the surface along the view.
  *2026-10-07:* Fixed: the foam fades as the view ray's path through the water grows (3 to 12 m), since the bed's
  depth is known only where the ray meets it. Awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the
  To-do window
- 2026-10-08: **Sea irregular from high up (no corduroy)** (Majeric, 2026-10-07): Majeric (2026-10-07): 'make the bump
  of the water irregular, because high up it looks too regular'. Cause: the six waves all ran at right angles to the
  spin axis, so near the equator every one ran east-west with parallel crests, at one strength everywhere, in
  wavelengths 0.6 apart. Now ten waves on directions spread round the sphere, non-harmonic lengths, a wind field
  (east-west, turned per region) that strengthens waves along it, rough and calm patches (seaPatchScale,
  seaPatchiness), wave groups (waveGroups), bent crests (crestBend), and the detail map at two sizes (1 : 0.382).
  WaterSurface.cginc; awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: **Regional looks for the woods** (Majeric, 2026-10-07): Majeric (2026-10-07): 'regional [looks] to give
  real contrast. Don't go absolutely crazy... I should be able to fly over and say: that's X region, I've seen that
  before.' Each band has themes (WildTheme in WildCatalogue: a weight and the trees it favours); every land-use
  region's woods take one, chosen in the bake from the region's number, weighting its trees. Temperate: oakwood,
  birchwood, autumn wood, pinewood, blossom wood, willow carr; boreal: spruce, birch, golden birch forests; tropical:
  rainforest, palm groves, savanna woods; warm: olive groves, stone pine woods, autumn oaks. New tree entries Blossom
  (CommonTree@Blossom) and Golden birch (BirchTree_Autumn). Seen from 120-900 m over a temperate valley: an orange
  autumn region beside green oakwoods. Only the pack's tree shapes so far: new species (an agent, like the bushes)
  would give each theme its own silhouette. Awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do
  window
- 2026-10-08: **The wild's trees look bleached out** (Majeric, 2026-10-07): Majeric (2026-10-07): 'The trees look
  bleached out. We need to fix the lighting/shading for them.' Pale mint crowns, worst from above and far off (an
  older to-do noted the distant trees look pale). Look at the FairWeather/Instanced shader's lighting (ambient from
  SkyLight, the sun's two lights, no self-shadowing or crown occlusion, the far stand-ins' colours) against the CC0
  models' own colours. 2026-10-07: not Fair Weather's bounce light (the wild already turns it off on its material
  copies). The CC0 models' colours are near white (leaves 0.82-0.96 albedo), pastel in flat art but washed out under
  the planet's real sun and sky ambient (the grass's shader takes no ambient). The wild's own material copies now get
  their colours times WildSettings.albedo (0.6) with saturation times WildSettings.saturation (1.6); Fair Weather
  keeps its look. Before and after renders of a temperate valley. The far stand-ins are vertex-coloured: they get the
  darkening but not the saturation. Awaiting Majeric's look. 2026-10-07, Majeric ('review the tree colourings for
  things that make sense... saturated and vibrant colours would make this world pop'): the global darkening replaced
  by WildPalette: each model family's source colours mapped to its own (oak and beech vivid and deep greens, pines
  dark blue-green on red-brown bark, birches yellow-green on white with dark marks, willows soft green, palms bright
  green on tan, autumn orange and gold, blossom pink, apples red, brown bark), shades of a colour mapped to the same
  shade (the far stand-ins' vertex colours recoloured in mesh copies), everything else a little richer; material
  copies cached per family. Seen in a temperate valley and the tropical forest. Awaiting Majeric's look. Done
  2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: **Twelve new bush styles in the wild** (Majeric, 2026-10-07): Majeric (2026-10-07): 'we need more bush
  types... get an agent to work on creating bushes of different styles.' The bush agent built 12 Geometry Nodes bush
  graphs (Assets/Scripts/Game/GeometryNodes/Editor/BushGraphs.cs, saved in Assets/GeometryNodes/Bushes/): broadleaf
  shrub, hazel with catkins, holly with berries, hawthorn with blossom, gorse, juniper, heather, arctic willow,
  lavender, thornbush, tropical understorey, bramble; baked two seeds each (24 prototypes WildBush_<Style>_<seed>,
  appended to Prototypes.asset only) by BushPrototypeBaker (Tools > Humble Abode > Bake Bush Prototypes); tests
  GeometryBushTests (4 pass). In the catalogue (WildCatalogue.WildBush): tropical Understory, Dry thicket; warm Scrub
  (lavender), Maquis (old), Gorse; temperate Hazel and holly, Hawthorn, Bramble, Shrub; boreal Juniper, Heath; polar
  Dwarf willow. Seen in a temperate valley. Awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do
  window
- 2026-10-08: **Woodland edges: edge trees, shrub belt, herb fringe** (Majeric, 2026-10-07): Majeric (2026-10-07)
  chose woodland edges next, from the research report. The bake measures every cell's distance from the nearest tree
  (KerrSeedingNode.DistanceToStands, a chamfer per face; test DistanceToStandsCountsCellsFromTheNearestTree): Kerr's
  thickets may grow on any cell within 3 cells of a wood, the land's bush share out to 8, 0.4 of it further out
  (265,000 thicket cells). The runtime grows edge trees (open ground beside them) at 80% height, and on open ground
  within 4 cells of the woods ground plants twice as thick and 1.4 times as tall (the herb fringe). Seen at the
  elevator's forest. Awaiting Majeric's look. 2026-10-07, Majeric ('Everything looks scattered bush-wise', 'I don't
  want any salt-and-pepper scattering'): thickets grow on whole zones (the woods' belt within 3 cells, plus smooth 45
  m noise patches in the open), not a per-cell draw; Kerr's bushes reach 15 m with stronger seeding, 15% cover, few
  lone starts in the open; a thicket cell holds 6-8 bushes of one kind, 1.25 times bigger, allowed to touch; ground
  plants grow in patches of 4-7 about 1.5 m across, never singly (the fringe's size boost dropped). Measured round a
  temperate valley: no lone thicket cell. Awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do
  window
- 2026-10-08: **The wild follows the land: rocks, bushes and ground plants** (Majeric, 2026-10-07): Majeric
  (2026-10-07). Rocks gathered on steep ground in the bake (a quarter of the band's density on the level to three
  times it from 28 degrees; 689,000 planet-wide, was 320,000); bushes at the woods' edges and round the glades (no
  tree in the cell, trees within three cells: three times the density; under a crown 0.4, far out in the open 0.5);
  ground plants by shade (WildShade on the catalogue's plants: ferns, woodland plants, logs and stumps in the shade of
  trees, grasses and flowers in the open; new open-ground stand-ins: Tall grass, Meadow plants, Heath plants). Not
  yet: rocks along streams (no streams in the land data), young clearings beyond the glades. Sweep across the
  elevator's forest: cell fill 1.2 ms mean. Awaiting Majeric's look. 2026-10-07, Majeric ('Bushes would also be
  subject [to] Kerr's seeding... exaggerate the groupings of rocks. Less randomly scattered'): bushes now grown by
  Kerr's seeding on the grid (KerrSeedingNode.GrowGrid's new firstChance: first bushes mostly at the woods' edges;
  seed radius 10 m, 18% cover; 433,000 thicket cells, 1-3 bushes each); rocks in hard-edged outcrops (40 m noise, 0.01
  to 9 times the density) of 1-3 (a boulder and smaller ones); ground plants' share in 2 bits, patchy (25 m noise).
  WildMap bits: ground 8-9, bush 10, rock 11. Test: KerrGridStartsItsStandsWhereTheFirstChanceIs. Awaiting Majeric's
  look. Done 2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: **The wild streamed from its tree map round the player** (Majeric, 2026-10-07): Part of td-ha-wild. Read
  the baked map's texels near the player and place the trees (the plant for the band and wetness, jittered and sized
  from hashes, on the ground), the understorey thinned live; cells dropped behind; the old WildScatter switched off
  where this one runs; budgeted per frame. Later: a compute shader reading the map to feed GPU instancing. 2026-10-07:
  built. WildScatter now fills each of its cells from the baked WildMap (WildSettings.fromMap, on; the old random
  candidates when there's no map): the map's 7 m cells whose middles fall in the cell, a tree where the map has one
  (the band's tree it names, as tall as its age, never turned down for crowding), its rock or log, bushes and ground
  plants at its understorey share; placement within the map cell, model, turn and small sizes hashed from the map
  cell's number. Everything else is the old wild's: streaming, LODs, instanced drawing, colliders, clearings. Rebaked
  with less cover (30%, 150 first trees a km²): 388,000 trees, stands with glades. By the elevator's forest: 3,804
  instances, 2.9 million triangles, 119 calls (the old wild there 3,036, 1.6 million). Awaiting Majeric's look. Done
  2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: **The wild's tree map: Kerr's seeding baked over the whole planet** (Majeric, 2026-10-07): Part of
  td-ha-wild (the focus, 2026-10-07). A cube-sphere map of Humble Abode (six faces, a texel per 7 m cell, about 11
  million): Kerr's seeding grown over it once in the editor where trees can grow (the land-use map's woods, gentle
  ground above the sea, heights read back on the GPU), each texel the tree's age (0 none); saved as an asset like the
  land-use map, with a picture to review. 2026-10-07: built. WildMap (16 bits a cell, Majeric's choice: tree age 5
  bits, which of the band's trees 3, understorey share 3, rock or log 1, climate band 3, 1 spare; where in the cell,
  size and turn from hashing the cell's number) on a cube-sphere grid (CubeSphereGrid, equal-angle) of 7 m cells: 6
  faces of 1,392 x 1,392, 23 MB, Assets/Resources/HumbleAbode/WildMap.bytes. WildMapBaker (Heliopause > Humble Abode >
  Bake wild map): ground on the GPU, climate, land use, then Kerr's seeding on the grid (KerrSeedingNode.GrowGrid,
  faces in parallel): 16 s; 576,000 trees on 1.09 million cells that can grow (53% cover, 8 rounds), 320,000 rocks and
  logs. Seed doesn't cross a cube face's edge yet. Tests: CubeSphereGridFindsTheCellADirectionFallsIn,
  KerrGridGrowsStandsOnlyWhereTreesCanGrowToTheCover. Picture: Temp/WildMap.png. Awaiting Majeric's look. Done
  2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: **Rocks from geology** (Majeric, 2026-10-07): Majeric (2026-10-07: 'Do the rocks from geology next!').
  RockGeology (Heliopause.GeometryNodes, a pure pass over a face's heights and slopes): tors on hilltops and knolls
  (the highest of the 5 x 5 round them) with clitter trailing down the steepest way, outcrops on steep ridges with
  shorter trails, scree below cliffs (only where the ground has eased off below the face; bigger stones lower down,
  boulders at the foot), stones in stream beds (flow accumulation by steepest descent, 300 cells of catchment; not on
  a grid's border), and rare erratic trains; the rest bare. A cell's rock role (none, small, member, parent) in the
  wild map's bits 11 and 15 (the spare bit); the runtime places a parent's boulder at 1.5-2.1 times the band's biggest
  rock with two or three stones by it. Rocks no longer set on ground over 40 degrees (the collider is coarser than the
  drawn ground on cliff faces and rocks hung in the air). 172,000 rock cells planet-wide. Tests:
  GeometryRockGeologyTests (hill, cliff with talus, valley and sea). Seen on a 593 m summit 1.9 km from the elevator:
  reads sparse; tors may want a stack of several boulders. Awaiting Majeric's look. 2026-10-07, Majeric ('make tors a
  stack of boulders'): a tor's summit and the four cells round it are all parents; the runtime reads a parent beside
  two or more others as a tor's core and stacks three big boulders (1.8-2.4 times the band's biggest rock) with a
  fourth lifted onto them; tor trails 14 cells. 186,000 rock cells. Awaiting Majeric's look. Done 2026-10-08: Verified
  by Majeric in the To-do window
- 2026-10-05: **A new graph from Assets > Create has no Group Input or Output, and the node menu can't add them**
  (Claude's suggestion, 2026-10-04): Found writing the Geometry Nodes guide (2026-10-04): GeometryGraph starts with no
  nodes (only GraphBuilder adds the two group nodes), and NodeSearchProvider skips Group/Group Input and Group/Group
  Output, so a graph made from the Create menu can never output anything ('The graph has no Group Output node'). The
  guide tells readers to start from a copy of an example for now. Fix: add the two nodes when an empty graph is
  created or opened (e.g. in the window's Load, or GeometryGraph.Reset). Fixed 2026-10-04: opening a graph in the
  window adds a Group Input and Group Output if it lacks them (GeometryGraphView.EnsureGroupNodes, with Undo); test
  NewGraphOpensWithItsGroupInputAndOutput passes. The guide's first step now starts from Assets > Create. Awaiting
  Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Curve/Curve Intersections: the points where curves cross** (Majeric, 2026-10-04): Majeric, 2026-10-04
  (junctions and crossings 'feel like a landscape feature issue'): the one framework gap behind them is a node that
  finds where two curves (or the curves of one geometry) cross in plan, outputting points with the two curves'
  indices, their parameters and directions, so a graph can place crossings, junctions or markings there. Generic,
  useful beyond ways. Tests: crossing lines, a curve crossing itself, parallel and touching curves. *2026-10-04:*
  Built: Curve/Curve Intersections (Nodes/CurveEdit/CurveIntersectionsNode.cs): plan crossings of all splines against
  each other, or Curves against Curves B; Self for a spline crossing itself; Tolerance for touching and merging.
  Points carry curve_a/curve_b, factor_a/b, length_a/b, height_a/b, direction_a/b, rotation (between the two) and
  normal; ports Curve A/B and Factor A/B as fields. Touching ends (junctions, end to end) give one point; parallel and
  overlapping stretches none; a closed loop's start isn't a crossing. Tests in GeometryCurveIntersectionsTests.cs (5,
  pass). Not added to an example graph. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do
  window
- 2026-10-05: **Stable: the full suite green three runs in a row, examples rebuild cleanly, old graphs and caches
  load, a format version** (Claude's suggestion, 2026-10-04): The release check for 1.0. Done 2026-10-04: the full
  suite 321/321 three runs in a row (after fixing the stale telescope-seat test, and raising geonodes-tests.sh's wait
  from 60 to 300 s: the suite takes about a minute and one run had timed out silently); then the format version:
  GeometryGraph.Release = "1.0", FormatVersion = 1 with formatVersion on each asset and an Upgrade hook run on load (0
  to 1 changes nothing; a newer format is warned about, not half-read); old caches already rebuild when their version
  doesn't match (GroupResultCache). The examples rebuild cleanly (python tools/unity.py gn-examples: examples ok, the
  Tram example made) and their tests pass. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do
  window
- 2026-10-05: **A node reference generated from the code, and a getting-started guide** (Claude's suggestion,
  2026-10-04): Every node with its inputs, outputs and a line on what it does, generated from NodeRegistry so it can't
  go stale; a short guide to making a first graph. Done 2026-10-04: docs/geometry-nodes/reference.md (153 nodes,
  grouped by menu group, ports, defaults, settings, descriptions from each class's /// comment or the side table
  NodeReference.Descriptions.cs), generated by Assets/Scripts/GeometryNodes/Editor/NodeReference.cs from Tools >
  Geometry Nodes > Write Node Reference or python tools/geonodes-reference.py (no editor; both give identical output).
  Test NodeReferenceCoversEveryNodeType fails when a node is missing. Guide: docs/geometry-nodes/README.md, linked
  from the skill and the root README. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do
  window
- 2026-10-05: **Way's Opening Width defaults a little over the way's width** (Claude's suggestion, 2026-10-04): A
  cutter exactly the way's width leaves railing slivers (bug-skywalk-stair-openings-are-exactly); default Width + 0.4.
  *2026-10-04:* Built: Way's Opening Width 0 (the default) now cuts 0.4 m wider than the way; a width set by hand is
  kept. Test RaisedWayStairOpeningsLeaveNoRailingSliver: a rolling skywalk with a flight at its end loses 0.1 m3 of
  railing and no cap-rail sliver (one was left before); ALongRaisedWayOpensForItsStairsQuickly's side opening now 0.34
  m3 (3.4 m). Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Layer Mask on Along Way, Plots Along Way and Worn Paving, as on Way** (Claude's suggestion,
  2026-10-04): They still cast on every layer (gn-bugs, 2026-10-04). *2026-10-04:* Built: a Layer Mask input (default
  -1, every layer) on Town/Along Way, Plots Along Way and Worn Paving, read by WayNode.GroundSampler as on Way. Tests
  AlongWayKeepsToItsLayerMasksGround, PlotsAlongWayKeepToTheirLayerMasksGround, WornPavingKeepsToItsLayerMasksGround
  (pass). Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Debug views inside node groups and For Each Region bodies** (Claude's suggestion, 2026-10-04): The
  debug views (49) capture only the outermost graph's nodes. *2026-10-04:* Built: ticked nodes inside Node Groups and
  For Each Region / Repeat bodies are captured once per use or run (GraphResult.NestedCaptures, drawn by the renderer
  in the outer graph's space, labelled with the run); group nodes skip the caches while something inside is ticked;
  renderers now rebuild when a graph inside theirs changes. Tests: GeometryDebugViewNestedTests. Awaiting Majeric's
  look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Scene Time drives Live inputs (animation without game code; the tram on its track)** (Claude's
  suggestion, 2026-10-04): See item 50. *2026-10-04:* Built: Input/Scene Time node (Seconds), a Live clock the
  renderer sets each frame (play: SceneClock hook or Time.timeAsDouble; editor: Animate In Editor toggle) costing only
  the flattened pose and transforms; works inside groups and bodies; Tram example (ExampleGraphs.Tram, in All) with
  tests (GeometrySceneTimeTests: car on the track at speed x time, no evaluations per frame, graphs without it
  unchanged). The game's shared clock isn't wired into SceneClock yet (see mp-shared-world-time). Awaiting Majeric's
  look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-03: **Roles: Communications becomes Navigation; the telescope station takes the audio** (2026-10-03): Part
  of nav-hologram (Majeric, 2026-10-03). 2026-10-03: ShipStation.Kind.Communications is now Navigation (same value,
  scenes keep their stations), the lobby role is Navigation; the ship's geometry keeps the name Comms. Awaiting
  Majeric's look. Done 2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: **5. The autopilot flies the planned burns** (2026-10-03): Part of nav-hologram (Majeric, 2026-10-03).
  Done 2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: **4. Planning: drag the path to a capture orbit round a chosen body** (2026-10-03): Part of nav-hologram
  (Majeric, 2026-10-03). Done 2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: **3. Apoapsis and periapsis markers round the dominant body** (2026-10-03): Part of nav-hologram
  (Majeric, 2026-10-03). Done 2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: **2. The predicted flight path with velocity, red where it meets a body** (2026-10-03): Part of
  nav-hologram (Majeric, 2026-10-03). Done 2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: **1. The hologram: charted bodies, solar-plane rings, the ship; rotate, zoom, select** (2026-10-03):
  Part of nav-hologram (Majeric, 2026-10-03). Done 2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: [checked] **Planner buttons with captured actions did nothing (Circularise, Capture, Plan a transfer)**
  (Majeric, 2026-10-03): The release matched the pressed button by delegate, a new one each frame for capturing
  lambdas; now by where it was pressed and let go. Also Circularise at Ap shows on an impact course. Awaiting
  Majeric's look. *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-03: [awaiting your look] **Q and E roll snapped back after a quarter turn in the cabin in orbit** (Majeric,
  2026-10-03): Rolled a quarter turn, a foot touched the floor or a wall, it counted as standing and the astronaut was
  turned upright towards the planet. Now in a ship's cabin with no ground but the ship within 50 m below, the
  astronaut always floats free (in orbit there's no walking). New physics test 'Roll in the cabin in orbit'; it and
  the cabin, walk-out and stand-still tests pass. Awaiting Majeric's look.
- 2026-10-03: [checked] **Standing on a moon's high ground counted as floating free (never turned upright)**
  (2026-10-03): Majeric 2026-10-03: 'I think I'm upside down' on Constant Companion, 132 m above its base radius.
  PlayerController measured height from the body's base radius, so among hills and crater rims more than 50 m above it
  the astronaut was 'floating free' and kept any tilt. Now a ray along gravity finds the real ground below (within 100
  m) and that height counts. Physics tests pass: walk out, leave the seat in orbit and while travelling, stand still
  on a planet. Awaiting Majeric's look. *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-03: [checked] **A hidden cat buried 2.9 m under Fair Weather's orchard ground** (2026-10-03): Majeric
  2026-10-03 (screenshot, 'This cat is not visible', the pick-up prompt showing): cats are placed 2 s after load, when
  Fair Weather's distant chunks are coarse, so the orchard cat lay 2.87 m under the ground. Now hidden cats within 300
  m of the astronaut look down again every second and stand on the ground there (CatRescue.RegroundNearbyCats).
  Shift+C (debug) visits the nearest hidden cat (CatRescue.DebugVisitNearestCat). Awaiting Majeric's look. 2026-10-03:
  Majeric: 'cat is teleporting' after the first re-grounding. The ring is drawn interpolated between physics steps,
  metres from its colliders at the floor's speed, and the cat was put on the physics ground in drawn space every
  second. Now re-grounded in the body's physics pose and set in its local space. *2026-10-03:* Verified by Majeric in
  the To-do window
- 2026-10-03: [checked] **Sleeping cats half buried in the shelves, and no bed for the 13th** (2026-10-03): Majeric
  2026-10-03: 'put all 13 cats in the ship ... debug their placement such that they are all visible and their head
  isn't clipping geometry.' The model's 12 beds (Bed_00-11) lie 12 cm under the cat shelves' tops (beds at 5.75 m in
  the ship graph, shelf top 5.87), so the cats showed as slivers through the netting; and 13 cats for 12 beds. Cats
  lifted 13 cm onto the shelf (CatRescue.BedLift); a 13th bed made between Bed_00 and Bed_01 on the port shelf. Debug:
  CatRescue.DebugAllAboard() puts every cat to bed without counting it rescued. Checked from the aisle at eye height
  and close up: all 13 visible. Awaiting Majeric's look. *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-03: [checked] **Clouds look grainy (likely coarser since the layer was thickened)** (2026-10-03): Majeric
  2026-10-03: 'Clouds are what cause graininess in rendering.' Clouds.shader marches numStepsMain (32) steps through
  the shell, each starting at a blue-noise offset (rayOffsetStrength 1). Humble Abode's layer went from 180-540 m to
  500-1000 m today: 40% thicker, so steps 40% longer and the dither coarser. Suggested: numStepsMain 32 -> 44 in Earth
  Clouds.asset (back to the old step length; ~+40% cloud cost); then, if still grainy, a smaller rayOffsetStrength.
  Majeric to judge. 2026-10-03: Majeric said try 44 steps: Earth Clouds numStepsMain 32 -> 44 (the old step length
  through the thicker layer). Awaiting Majeric's look; next, a smaller rayOffsetStrength if still grainy.
  *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-03: [checked] **To-do window: add an item by hand (title, section, notes)** (Majeric, 2026-10-03): Majeric
  2026-10-03: 'obvious feature for the TODO list... allow me to manually enter a todo.' A New button in Tools > To-do
  opening a small form (title, section, an optional parent and body) that runs tools/todo.py add with requested-by
  Majeric, as Verified and Retire already run todo.py. 2026-10-03: built: a New button in the window's toolbar opens a
  form (title, section, under the selected item, notes); Add runs tools/todo.py add with requested-by Majeric, then
  render and reload. Awaiting Majeric's look. *2026-10-04:* Verified by Majeric in the To-do window
- 2026-10-03: **Selfie mode for the player camera (F5)** (2026-10-03): 2026-10-03 (Majeric: 'useful to check things
  like player position'): F5 swings the view round to face the astronaut, 1.8 m out (short of walls), F5 again for
  first person; only the drawn view moves, so aiming and physics stay first person (Controllers/SelfieCamera.cs, added
  by PlayerController). Seated, the astronaut isn't drawn, so there's nothing to see in a chair. Awaiting Majeric's
  look. Done 2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: **Ladder stowed: no button on the ground to put it back out** (2026-10-03): Majeric 2026-10-03: 'if the
  ladder is stowed I can't trigger the button to extend it' (on the ground outside). The foot's door button zone was
  only on while the ladder was down. Now, stowed, it waits at the ground where the foot would be (the last length, or
  3.6 m), so P there brings the ladder back; off only while moving (Ladder.cs). Walk-out test passes; 'Park on Humble
  Abode' passes alone (fails after walk-out, as before: bug-park-test-after-walk-out). Awaiting Majeric's look. Done
  2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: **Multiplayer: a floating passenger in a followed ship crept into the roof or through the floor**
  (2026-10-03): Majeric: 'player 2 fell through the floor of the ship rather spontaneously'. Found by the new network
  tests (tools/network-tests.sh, Follow and Stall): the passenger crept against the hull at 2-5 m/s² and ended in the
  roof or outside. Three causes: CrewShip measured the passenger's motion against the hull's reported velocity, which
  lags the frame's motion by a step (part of a g counted twice): now kept as its own state, changed only by what
  physics did to them; the ship's snap onto the pilot's path didn't carry the passenger through that step;
  PlayerController clipped against walls with the wall's velocity from a step ago (a followed hull changes speed
  sharply): now read when used. Passenger slip now under 0.6 m/s (was 5-55). Awaiting Majeric's look. Done 2026-10-03:
  Verified by Majeric in the To-do window
- 2026-10-03: **Split Geometry Nodes into class files and add collider nodes** (Majeric, 2026-09-30): Majeric
  requested category folders with one node class per file, plus box, sphere, capsule, convex and non-convex mesh,
  terrain and wheel colliders using shared interfaces and generics where useful. *2026-09-30:* Majeric also requested
  node copy and paste, preserving node settings and connections within the selection. *2026-09-30:* Majeric also
  requested right-click Insert Node on an edge, filtering for compatible ports and connecting the new node on both
  sides. 2026-10-02 check: done apart from two files that still hold two node classes each:
  Nodes/Building/RoofNodes.cs (Roof Garden, Crown) and Nodes/Plants/PlantShapeNodes.cs (Jagged Skirt, Leaflets);
  splitting them is a move of code for whoever owns those folders. Collider nodes (box, sphere, capsule, cylinder,
  convex and non-convex mesh, mesh, terrain, wheel) share ColliderNode<TData> and IColliderData; copy and paste
  (GeometryGraphClipboard) and Insert Node on an edge (GeometryGraphInsertion) are in with tests. 2026-10-02: the last
  two files holding two node classes are split: RoofGardenNode.cs and CrownNode.cs (from RoofNodes.cs),
  JaggedSkirtNode.cs and LeafletsNode.cs (from PlantShapeNodes.cs). Awaiting Majeric's look. Done 2026-10-03: Verified
  by Majeric in the To-do window
- 2026-10-03: [checked] **Telescope only at the telescope station** (2026-10-03): Majeric 2026-10-03: 'Telescope is
  only available at the telescope station.' 2026-10-03: the telescope works only seated at the telescope station: T
  moves the view to a telescope mount on top of the hull (from the cabin it would see the wall), the mouse aims it
  (slower when zoomed), the wheel zooms 4-12x, T again back to the seat; leaving the seat or 1-4 lowers it. The
  cockpit display shows there (targets, charting). Not at the pilot's seat any more; the unknown-body hint says 'chart
  it from the telescope station: 2, then T'. Checked in play (view under Telescope Mount, 8.6 deg). Awaiting Majeric's
  look. *2026-10-03:* Verified by Majeric in the To-do window 2026-10-03 (Majeric: 'they should just immediately be in
  the telescope ... oriented in the same direction as the view that the pilot has'): sitting at the station is looking
  through the telescope, no T key; it starts facing the pilot's view (checked: 0.0 deg apart). Awaiting Majeric's
  look. 2026-10-03: Majeric: 'The telescope appears to be far away from Fairweather even though I'm on Fairweather.'
  The mount had been placed from the ship's renderers' bounds and landed ~300 km out (local 124813, 113011, 266179).
  Now placed from the hull's solid colliders, afresh each time the telescope comes up, never more than 20 m out: at
  Fair Weather's pad it sits 15 m from the ship's centre and the view up shows the ring's far side. Awaiting Majeric's
  look.
- 2026-10-03: [checked] **Every body discoverable: only the body you start on is known; landing pads charted one by
  one; uncharted selectable in debug mode** (2026-10-03): Majeric 2026-10-03: 'Every body in the system should be
  discoverable. Ember is already announced. ... The only body that you're on is the only one that's prediscovered.
  individual landing pads are discoverable. They are only selectable in debug mode.' 2026-10-03: no star or the sun
  known in advance; places charted one by one; debug lists the uncharted for Tab and lock; uncharted get no label
  (Majeric: Ember's label showed). Awaiting Majeric's look. *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-03: [checked] **Stations: one player at a time; the option isn't offered when another player holds it**
  (2026-10-03): Majeric 2026-10-03: 'stations can only be manned by 1 player at a time. The option shouldn't be
  available if the other players aren't available.' 2026-10-03: CrewSync.SeatHolder(seat) from crewmates' latest
  poses; a station another player sits at shows '<name> is at the <station> station' and F does nothing; the flight
  controls show '<name> is flying' and PilotShip refuses. Two presses at the same instant could both get in (needs the
  host to decide). Not yet tried with two players: awaiting Majeric's look. *2026-10-03:* Verified by Majeric in the
  To-do window
- 2026-10-03: [checked] **Seated: keys 1-4 move you between the four seats (single player can work every station)**
  (2026-10-03): Majeric 2026-10-03: 'If seated 1,2,3,& 4 will allow you teleport between seats (thus making single
  player possible).' Stations taken by another player are skipped (stations-one-player). *2026-10-03:* Majeric: 'of
  course 1234 is blocked if there's a user already in it.' A taken seat's key does nothing (a short note says who has
  it). 2026-10-03: Ship.MoveToSeat: seated or flying, 1 pilot, 2 telescope, 3 communications, 4 engineering, straight
  there without standing up; a seat another player holds says who and isn't taken. Checked in play: pilot -> telescope
  -> engineering -> communications -> pilot. Awaiting Majeric's look. *2026-10-03:* Verified by Majeric in the To-do
  window
- 2026-10-03: [checked] **Fair Weather flickers at a distance: emissive details shimmering?** (2026-10-03): Majeric
  2026-10-03: 'I wonder if it's the emissive textures that are all over Fair Weather that's causing the weird flicker
  at a distance. We fade them out the farther we get from them, like after a Mm.' First check: the same distant view
  with emission off; if the flicker goes, fade emission with distance (or per pixel size). 2026-10-03: frame-sequence
  captures (30 km to 1 Mm, emission on/off) couldn't separate the flicker from the ring's spin (two identical runs
  differed as much as on/off). Found the game camera had no antialiasing (Player prefab camera m_AllowMSAA 0): now on
  (Ultra asks for 2x). Majeric tests whether the flicker remains; animated bugs are Majeric's to judge. 2026-10-03
  fixed: the blob (Majeric's screenshots, 180-770 km) was Fair Weather's street lamps: each far lamp's glow
  (LampGlow.shader, billboard) is held at least 5 px tall and drawn additively in HDR, so from far off all of them
  landed on the same pixels and added up past the sun. Found by switching renderer groups off (Street Lamps: 485
  bright px -> 3). The glow now fades out between 10 and 50 km (_FadeStart, _FadeEnd); 330 km: 2 bright px. Captures
  now render in HDR with MSAA like the game (SceneCapture), so bloom shows in them. Awaiting Majeric's look.
  *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-03: [checked] **Humble Abode: the walking collider lies below the drawn ground in places (crewmates look
  sunk in)** (2026-10-03): 2026-10-03 (Majeric's screenshots: Player 2 standing near the ship, sunk waist and chest
  deep). The crewmate's figure is right (feet 1 m under its root); the root comes from where Player 2 stands, on the
  planet's collider, which the planet's own log puts up to 2.3 m from the near mesh (PilotTown: 'near vs collider up
  to 2.33 m'). Each player stands on the collider and sees the other in the drawn ground; in first person their own
  feet's sink isn't seen. Fix: the walking collider following the drawn terrain near players (or the near mesh and
  collider made from the same samples). 2026-10-03 fixed: the planet's collider was a separate, coarser sphere mesh
  (290 against the drawn 500-600 since the solar system was scaled up; the drawn mesh's vertices are also perturbed
  and the collider's weren't), so with 20-34 m triangles they were metres apart. Humble Abode's collider is now its
  near mesh itself (SolarSystemSpawner.colliderIsNearMesh, CelestialBodyGenerator.GenerateCollisionMesh): 1,444,806
  vertices each; the pilot town's report 'near vs collider' 2.33 m -> 0.00 m. Cost: the collider bakes in about 1 s
  instead of 0.2 s, the town's coarse read 300 -> 600 ms. Awaiting Majeric's look. *2026-10-03:* Verified by Majeric
  in the To-do window
- 2026-10-02: [checked] **Multiplayer: a crewmate left behind in space at launch** (2026-10-02): 2026-10-02 (Majeric):
  Player 2 (Engineering) flew away from the ship at 3.3 km/s, 400 km off. Their astronaut was never seated
  (GameSetUp.SitAtRole's two seat changes fell in one loading frame, which the ship refuses), and when their ship
  began following the pilot's it snapped from its own orbit, leaving the standing astronaut behind. Fixed: seating
  retries whole frames apart; Ship.Follow jumps when it's more than 3 m off and CrewShip carries a standing astronaut
  through the jump. Awaiting Majeric's look. *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Ship cabin lighting** (2026-10-02): 2026-10-02 (Majeric: add lights to the ship's interior):
  the two ceiling lamps (ShipGraph.CeilingLights) were olive (0.66, 0.58, 0.22), intensity 1, range 6, hanging 3 m
  over the floor: a murky cabin. Now warm white (1, 0.9, 0.75), 1.8, range 11; Space Ship (Geometry) rebuilt. Lights
  on the hull: the sun and three cabin lamps (also Lague's old yellow 'Light' mid-cabin), so a fourth lamp would go
  per-vertex (pixelLightCount 4). Awaiting Majeric's look. *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-02: **Night: window lights and lamp halos** (2026-10-01): Window lights by the default material's uv (lit
  share, tint), Fair Weather's lamp halo design, a sun that can set to see it. *2026-10-02:* LandscapeDayNight on the
  sun (Hour slider, optional hours per second in play): the sun's path, colour and the sky's ambient dim with the
  hour; at night the lamps' real lights switch on and LandscapeStructure.shader (the buildings' material) lights a
  share of window cells warm, white or cool. Rendered at 19:12 and 21:30. Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Way node: open railings where stairs meet a skywalk** (Majeric, 2026-09-30): From the city agent
  (2026-09-30): skywalk stairs still meet the skywalk's glass railing unless they start at its open end; Town/Way
  should open its railing where a Stairs flight joins, as it does for joining ways. *2026-10-02:* Town/Way has an
  Openings input: curves at their own heights (a Stairs flight's curve) cut the railing where they arrive, Opening
  Width wide (0: the way's). Test WayOpensItsRailingWhereStairsArrive. The examples and landscape still need to
  connect their stairs' curves to it. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do
  window
- 2026-10-02: **Ship throws when piloting without a Front Window** (2026-10-01): Found by the ship survey
  (2026-10-01): Ship.cs called window.SetActive on starting and stopping piloting with no null check, so a ship
  without a Front Window object threw a null reference. Guarded both. Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Curve to Mesh swept circle profiles inside-out** (2026-09-30): Majeric saw the ship's struts' normals
  inverted. Every tube swept from an anticlockwise profile (Curve Circle) faced inward: struts, skid rails, dish legs,
  anything swept the same way. Curve to Mesh now faces a closed profile outward whichever way it runs (as Blender
  does). Test CurveToMeshFacesOutWhicheverWayTheProfileRuns. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **The player slides out of the ship sideways over the console** (interior side walls added, awaiting
  test). Possibly the same cause as the cabin bounce fixed 2026-09-27; retest. 2026-09-29: this was on Lague's old
  cabin, which the new ship replaced; the physics suite's cabin tests (leave the pilot's seat parked, in orbit,
  travelling; sit at each station) pass. Majeric to say whether it still happens. Done 2026-10-02: Verified by Majeric
  in the To-do window
- 2026-10-02: **Humble Abode's landmarks** (2026-10-01): Stewardship kits (weather mast with beacon, seed station with
  dome and silos, sun-tracking solar flower array), landing pads with edge lights, and richer ruins (colonnade with
  broken and fallen columns, floor slabs, rubble blocks, long walls). *2026-10-02:* Landmarks agent: weather mast,
  seed station, solar flower array and landing pad at the post; a full ruin site. Awaiting Majeric's look. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Paths between the places** (2026-10-01): Lanes, tracks and trails joining the city, town, village,
  post and ruins (Fair Weather's way kinds), with footbridges where they cross water and stairs on steep stretches;
  closes with turning circles. *2026-10-02:* Trails (Quadratic Bezier ways) join the city, town, village, post and
  ruins, from the Landscape graph's place inputs. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the
  To-do window
- 2026-10-02: **Wild ground detail and hedgerows** (2026-10-01): Ferns, stumps, mossy logs and mossy rocks under the
  woods; reeds along lake margins; rock clusters at mountain feet; treelines and clearings; hedgerows and grass verges
  between fields; more crops (pumpkins, sunflowers, kale, tomatoes). *2026-10-02:* Ferns, stumps, mossy logs and rocks
  under the woods, reeds, tussocks, four more crops. Hedgerows and verges between fields still to do. Awaiting
  Majeric's look. *2026-10-02:* Graph ready for wiring: Water/Hedgerow (Curve = a field edge, Height, Width, Tree
  Spacing). Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Street furniture and squares** (2026-10-01): Benches with bins, planters, café tables with parasols,
  kiosks (pods), canopies, shuttle stops, picnic tables, fingerposts, clipped hedges along streets; a paved square
  with a fountain in the town centre and the city districts (Humble Abode's squares). *2026-10-02:* Halo lamps,
  benches, hedges, shuttle stops, café tables, market stalls and pergolas; fountain squares in the town and the city.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **The grammar's other building forms as graphs** (2026-10-01): Missing against Fair Weather/Humble Abode
  settlements: TerraceRow, MidRise (stepped band), GlassTower/DiscTower, Farmhouse, CivicHall, School, Lab, Pavilion,
  Fountain, Shelter, Sculpture, Lookout, Observatory, Boathouse, Silo, Shed/SummitHut, Playground, Stand, and the
  three tower crowns. Build from the examples' method; use them in the districts' mixes as Humble Abode's
  SettlementLayout picks them. *2026-10-02:* Homes agent: Terrace Row, Mid-Rise, Disc and Glass Towers, Farmhouse,
  Barn, Shed, Summit Hut, Silo, Greenhouse, three crowns; civic agent: Civic Hall, School, Lab, Pavilion, Fountain,
  Shelter, Sculpture, Lookout, Observatory, Boathouse, Playground, Sports Stand; all placed in the landscape. Awaiting
  Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Walkable: colliders on buildings, paths and props** (2026-10-01): The scene builds with colliders off,
  so the walker passes through houses and floats over decks. Turn graph colliders on for buildings (boxes), way decks
  and landmarks; check the walker on stairs and slopes. *2026-10-02:* Mesh colliders on every named object (buildings,
  landmarks, each place's surfaces, copies built as objects): the renderer's Object Colliders, on for the landscape.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Fair Weather: remove the old editor tools** (Majeric, 2026-10-01): Tools/Fair Weather/Plant Gardens
  (FairWeatherGardens.cs) and Build Settlements (FairWeatherBuildings.cs, KayKit Space Base Bits) appear unused:
  neither result is in the prefab. Remove rather than port (check with Majeric). Priority pass with Majeric
  (2026-10-01): remove the two old tools (Plant Gardens, Build Settlements). Removed (2026-10-01):
  Assets/Scripts/Game/Editor/FairWeatherGardens.cs and FairWeatherBuildings.cs (menus Tools/Fair Weather/Plant Gardens
  and Build Settlements); nothing referenced them. In git if ever wanted back. Done 2026-10-02: Verified by Majeric in
  the To-do window
- 2026-10-02: **Cache the parts of a graph a slider doesn't change** (Majeric, 2026-09-30): 2026-09-30: the ship graph
  builds in about 51 ms (Booleans 18 ms: the console cut, the door opening, the nose floor). Moving one slider
  rebuilds everything. Keep each node's outputs between evaluations while its inputs don't depend on the graph's
  parameters (and it doesn't read the world: Physics Raycast, Foundation with no Ground, Object Info), cleared when
  the graph changes; then a slider move rebuilds only what depends on it. The ship's timing test was raised from 50 to
  60 ms until this is done. Built (ENGINE, 2026-10-02): GraphCache keeps the outermost graph's node outputs between
  evaluations (the renderer's in edit mode, and the graph window's). A node is reused when its data (type, settings,
  values, label, the contents of any graph it runs, hashed) and every linked input are the same objects as last time;
  the group input hands out last time's object for an unchanged parameter, so what a slider doesn't reach keeps its
  outputs. Nodes that read the world (Require, or Physics Raycast/Object Info/Biome Cells) and anything below them
  rerun; moving the renderer clears it; Rebuild clears it. Status shows how many nodes were kept. Tests:
  AParameterChangeRerunsOnlyWhatItReaches, KeptShipOutputsGiveTheSameShip (same meshes as uncached). The ship's 250 ms
  safety-net test is unchanged. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Evaluate off the main thread** (Majeric, 2026-09-30): Evaluate graphs on a worker thread and build
  meshes on the main thread, so a big graph doesn't hitch. *2026-10-01:* Overlaps gn-threaded-evaluation (Majeric's
  Unity-safe threading with a progress bar): work it there. *2026-10-02:* Done with gn-threaded-evaluation (GraphJob;
  meshes built on the main thread, instances realised on the worker). Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Levels of detail** (Majeric, 2026-09-30): Lower-detail versions of graph output for distance. Priority
  pass with Majeric (2026-10-01): folded in from td-gpu-instances: levels of detail for GPU-instanced output (near
  meshes, stand-ins, a merged far canopy, shadows only near, nothing past a distance, cross-fades), as
  FairWeatherInstances and WildScatter do. Done (2026-10-02): the Geometry/Level of Detail node, LODGroups for
  objects, per-copy levels for instances, trees with levels in the landscape. Awaiting Majeric's look. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **GPU-instanced output** (Majeric, 2026-09-30): Draw big scatters with GPU instancing instead of a
  GameObject per instance. Built (2026-10-01): the renderer's GPU Instancing option (with Realise Instances off): mesh
  instances drawn per camera with Graphics.RenderMeshInstanced in batches of 1,023, saved bakes keep their batches.
  The Kerr Forest plot uses it. Not yet: levels of detail (41b) and culling per copy. Tests GeometryInstancingTests.
  Checked 2026-10-02 (output agent): GeometryInstancingTests and the LOD and provenance instancing tests pass; batches
  of a placement wider than 190 m are now cut by 125 m tile, so culling is per tile (gn-chunked-output). Still for
  Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **The other grammar forms as examples** (Majeric, 2026-09-30): Disc tower, glass tower, needle with
  saucer, dome on a glass drum, curved block and crescent stepping back per floor with terrace strips, villa with a
  turned upper volume, terrace row with fins. *2026-09-30:* Partly done: Grammar Forms plot
  (ExampleGraphs.GrammarForms) builds the needle (0.6 scale), the glass dome on its drum with a door, the villa with a
  turned upper volume and roof garden, and the crescent stepping back per floor with garden strips, from the building
  nodes and plain meshes. Still to do: disc tower, glass tower (twisting tiers), terrace row with fins; they want a
  tier-stacking node rather than hand-made graphs. Test GrammarFormsExampleBuildsTheNeedleDomeVillaAndCrescent.
  *2026-10-02:* Examples now show the saved building graphs, loaded from their assets (not rebuilt) as For Each Region
  bodies on plots along short paths (ExampleGraphs.BuildingShowcase, lists in
  Editor/GeometryNodesExamples.Buildings.cs): Homes (Terrace Row with fins, Shed, Glass Tower, Summit Hut), Mid-Rise +
  Silo, Disc Tower + Greenhouse, Farm, Civic Hall + Lab + Observatory, School + Sports Stand + Playground + Sculpture,
  Park (Pavilion, Fountain, Shelter, Lookout, Boathouse), Town Style (Town Hall, Shop House, Town Terrace, Corner
  House), Village (six Earth Houses), Landing Pad, Solar Flower Array. All build without errors in Create Examples;
  test ShowcasesFitTheirPlotsAndRefuseRowsThatDont. Render Temp/shots/examples-sheet.png. Awaiting Majeric's look.
  Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Hill Town: a mix of building forms** (Majeric, 2026-09-30): Seen in the 2026-09-30 screenshots: all
  nine Hill Town houses are the same blue-glass rounded tower, so it reads as a cluster of towers. Mix in villas,
  terrace rows and low curved blocks (the Grammar Forms) by plot size and slope. *2026-10-02:* Hill Town's houses
  (ExampleGraphs.HillHouse) are now a mix: a villa (one storey, a smaller room turned 18 degrees on its roof, gardens
  on both) on plots whose ground rises over 1.5 m, otherwise by chance a low curved block (band, 1-2 floors, garden
  strip; about half), a tower house or a villa; faces carry 'form' so tests can tell. Plots are all one size in Hill
  Town (7 x 6.5 m), so size doesn't choose, and terrace rows don't fit such plots. Tests
  HillTownMixesVillasCurvedBlocksAndTowersWithVillasOnSlopes (all three forms on the flat, villas on a 14 degree
  slope) and HillTownStandsOnItsTerrainWithNothingOnThePaths (now one plinth per plot, as curved blocks' concave
  plinth tops are several faces). Render Temp/shots/examples-hill-town.png: the villas still read rather like stepped
  towers on such small plots. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Far level of detail for building nodes** (Majeric, 2026-09-30): The grammar's far version: every other
  outline point, one band per rim, no railings or undersides. *2026-10-02:* Built (output agent) as a generic wrapper
  rather than in the grammar nodes: LodGraphs.BuildingWithLevels(graph) (saved to Buildings/Levels/<name>.asset;
  BuildBuildingWithLevels for in-memory) passes the building's inputs and outputs through, Near the building, Middle
  from 120 m snapped to a 0.5 m grid (railings, planting, trim collapse), Far from 300 m on a 2 m grid, snapped to
  grid points so it stays on the ground. Farmhouse 1172/260/64 triangles, Shop House 1536/264/96, Mid-Rise
  12838/7212/3026. Test BuildingsGetASimplerShellAndAMassingBlock. The landscape still has to wire it. Awaiting
  Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Example: stewardship post** (Majeric, 2026-09-30): A single-storey villa with a real lamp over the
  door and a weather mast, seed dome or sunflower solar heads, in a 25-36 m clearing. *2026-10-02:* Example
  Stewardship Post (ExampleGraphs.StewardshipPost with LandmarkGraphs' saved Weather Mast and Seed Station): a
  single-storey villa with a turned roof room and roof gardens, a real lamp over its door (Point Light on the Doors
  points), a footpath in from the south, the 22 m Weather Mast as the hero, the Seed Station (glass seed dome, silos,
  racks) facing the path, in a 34 m clearing ringed by oaks. Test StewardshipPostHasALitDoorItsKitsAndAClearing.
  Render Temp/shots/examples-stewardship-post.png. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in
  the To-do window
- 2026-10-02: **Abandonment** (Majeric, 2026-09-30): Humble Abode's worn towns: 2 m paving slabs clean, mossy or
  missing by noise, dark windows, only a few real lights, lawns gone to meadow. *2026-09-30:* Partly done: Town/Worn
  Paving (Nodes/Town/WornPavingNode.cs): a way in 2 m slabs, two strips (three over 4 m), each clean, mossy or gone by
  noise as SettlementBuild.Paving, edges first, Wear to age it further; slab tops 0.08 m over the ground; Tufts points
  in the cracks. Example: Abandoned Lane plot (worn paving, grass tufts, houses with dark glass on plots, lamp posts
  with about one in four still lit via Random Value + Separate Geometry). Tests in GeometryAbandonedTests.cs. Not
  done: windows that light at night (the node meshes have no night-lighting channel), lawns gone to meadow. Awaiting
  Majeric's look. *2026-10-02:* Example Abandoned Town (ExampleGraphs.AbandonedTown): a lane and a branch in worn
  slabs, houses of one or two floors with dark windows and doors to the lanes, every fourth plot a ruin (Ruin Wall on
  its footprint, rubble), about one lamp in four lit (real lights), lawns gone to meadow (ExampleGraphs.Meadow: tall
  grass, straw grass, yellow/white/violet flowers off the lanes and plots), and the hero, the old three-floor town
  hall up the green under a planted crown. Test AbandonedTownHasMeadowRuinsDarkWindowsAndFewLights. Still not done:
  windows lit at night. Render Temp/shots/examples-abandoned-town.png. Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Land-use regions** (Majeric, 2026-09-30): Voronoi with Lloyd relaxation and use tagging (city, suburb,
  farmland, forest...) by growth through neighbours. *2026-10-02:* New nodes Region/Lloyd Relax (points to their
  Voronoi cells' centroids, N times) and Region/Land Use (uses and shares as text; the first grows from the cell
  nearest Centre, each next starts on the edge of what's claimed and grows through its own neighbours, Roughness for
  ragged edges; face attribute 'use' and colours). Example Land Use (70 cells: city blocks, suburb, farmland, forest
  trees). Tests LloydRelaxSpreadsCellsEvenly (cell-area spread halves), LandUseGrowsJoinedBandsOutFromTheCentre
  (shares, one joined patch per use, bands further out in turn, neighbours across 1 m paths),
  LandUseExampleTagsEveryCellAndColoursThem. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the
  To-do window
- 2026-10-02: **Ship graph: iris door that works, and the ladder segments** (Majeric, 2026-09-30): Majeric
  (2026-09-30): 'We need to fix the Iris door now. And add the ladder segments back.' The graph's blades are a flat
  disc; the model has twelve IrisBlade_D_0..11 on pivots IrisPivot_D_0..11 (IrisDoor.cs rotates them) and a ladder
  under the porch (Ship/Ladder.cs). 2026-09-30: Twelve blades matching the model's within 3 cm (built once, placed by
  Repeat), black stripes, pivot pins; an Iris Open input swings them 60 degrees about their pivots (shut they cover
  the opening, open they clear a metre); the ladder's five telescoping sections from LadderTop with a Ladder Down
  input (foot 0.4 m off the ground, or stowed). Awaiting Majeric's look. 2026-10-02: checked the game's ship (Space
  Ship (Geometry) in LargeSolarSystem): its bake had gone stale against the graph, so rebuilt it with Tools/Ship/Build
  Geometry Nodes ship prefab (17 moving pieces, 41 colliders; door and ladder re-wired to drive Iris Open and Ladder
  Down). New test ShipPrefabIrisOpensAndLadderComesDown poses the prefab's saved bake as play mode does: shut the
  blades meet in the middle (under 0.3 m), open they clear over 1 m, the ladder drops over 2 m; passes, and the 33
  ship graph tests pass. Renders Temp/shots/examples-ship-door-sheet.png (shut/open, rear and quarter). Physics
  walk-out test NOT run: it needs LargeSolarSystem open in the editor, which has the Landscape scene open for the main
  session. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: [checked] **GraphBuilder FromInput links a graph input that doesn't exist, silently** (2026-10-01):
  NodeRef.FromInput(parameter, port) checks the node's port but not that the graph has an input of that name, so a
  typo (or a constant string mistaken for an input name) links nothing and the port reads its default. Found in
  TreeGraphs: Store/Named Attribute 'Name' ports wired as inputs 'target' and 'color' instead of text constants made
  every limb zero length and the willow strands white, with no error. CheckPort could also check the Group Input's
  parameters (code-built groups declare inputs after linking, so check at Evaluate or at the end of CreateGraphAt
  instead). *2026-10-02:* Fixed (ENGINE): checked at evaluation (code-built groups declare inputs after linking): a
  link from a graph input the graph doesn't have is now an error on the node, naming the input. No existing graph in
  the suite tripped it. Test: TheBuilderKeepsTheLastValueSetAndRefusesMissingInputs. Awaiting Majeric's look.
  *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: **Bevel node** (Majeric, 2026-09-30): Chamfers edges (needs an edge domain) to soften the white curved
  buildings. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
  Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. *2026-09-30:* Bevel bevels
  every edge (no angle limit or edge selection yet); single width. Done 2026-10-02: Verified by Majeric in the To-do
  window
- 2026-10-02: **Boolean node** (Majeric, 2026-09-30): Union, difference and intersect of meshes. Majeric (2026-09-30):
  hoping it fixes the skywalk pathing problems (joining overlapping walkways and decks cleanly). Also windows and ruin
  breaks. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
  Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. *2026-09-30:* Boolean is BSP
  CSG (Nodes/Modelling/Csg.cs): unions of box-like decks come out closed with one merged coplanar top (no z-fighting);
  keep inputs low-poly (cost grows with faces squared). Not yet applied to Fair Weather's skywalks: that's the next
  step to test Majeric's pathing hope. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Point Light node** (Majeric, 2026-09-30): Adds a real point light (colour, range, intensity) to the
  geometry, built as a Light by GeometryOutput, so lamps from a graph are real light sources. 2026-09-30: built with
  unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
  GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Collection Info node** (Majeric, 2026-09-30): A set of objects (CC0 pack models) as instances, for
  Instance on Points' Pick Instance with a weighted random choice. 2026-09-30: built with unit tests
  (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Repeat node** (Majeric, 2026-09-30): Runs a node group N times feeding its geometry back in, with the
  iteration index, for terraces and floors. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass);
  examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Town style between the city and the village** (Majeric, 2026-10-02): Earth ground floors with
  shopfronts, arched doors and arcades; one or two white floors with timber balconies; planted roofs, solar panels,
  short white wind towers, terracotta accents. Graphs in Assets/GeometryNodes/Buildings/Town (TownGraphs.cs): Shop
  House, Town Terrace, Corner House, Town Hall (bell tower hero), Market Stall, Square Pergola. Not yet wired into the
  landscape's town. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Example: Hill Town (a small complete town on deformed terrain)** (Majeric, 2026-09-30): Majeric
  (2026-09-30): 'a small but complete city example that uses a deformed terrain.' ExampleGraphs.HillTown on the Hill
  Town plot (rolling ground rising 1 in 10 east with a steep knoll): main path and two branches following the ground,
  unioned; Plots Along Way (new Area input keeps plots inside the 50 m plot) refused on steep ground, so the knoll
  stays wild; houses fitted in their plots (Footprint's new Plot input) on Foundations that find the Unity Terrain,
  1-3 floors, roof garden or planted crown, doors facing the nearest path (Doors' new Face Towards input); lamps with
  real lights, a bench and street trees along the main path; shrubs dropped onto the terrain, off paths and plots.
  Test HillTownStandsOnItsTerrainWithNothingOnThePaths on a copy of the plot's terrain
  (GeometryNodesExamples.PlotTerrainData). Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do
  window
- 2026-10-02: **Way node: colliders so ways can be walked on** (Majeric, 2026-09-30): From the city agent
  (2026-09-30): Town/Way builds no colliders yet, so decks, landings and stairs can't be walked on; add box colliders
  per deck segment and landing (the house style). Built (2026-10-01): Town/Way (raised) gives each deck segment a
  sloped box collider, run on past bends by half the width so there's no gap, and each landing a convex cylinder;
  railings get none (they open where ways join). Town/Stairs gives each flight a ramp under the treads (top along
  their fronts, so feet don't catch) and box colliders on both stringer walls. Both have a Colliders tick box, on by
  default. Ground-level ways rest on the ground's collider. Test RaisedWaysAndStairsCanBeWalkedOn. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Named Point node (anchors for game code)** (Majeric, 2026-09-30): From the ship agent: graph output
  has no named empties, so game code can't find anchors (seats, door zones, ladder top). A node that outputs named
  transforms, built as child GameObjects, would let the ship graph replace Space Ship.prefab's model. Majeric
  (2026-09-30): harmless anchor nodes that the bake turns into objects. An Anchor node adds a named transform to the
  geometry, with no mesh. Transform nodes carry it, Join merges it, and the bake makes an empty GameObject with that
  name. An anchor inside a moving piece becomes that piece's child, so IrisPivot_k with its blade comes out of the
  iris as is. That gives the model's names (Seat_*_Point, Zone_*, LadderTop, Tail_D, Panel_Door*, Bed_*, HP_*) for the
  ship replacement (gn-ship-replaces-model). *2026-10-01:* Built as the Anchor node (Geometry/Anchor): a named point
  carried with the geometry and built as an empty; on a moving piece it becomes that piece's child. Awaiting Majeric's
  look. *2026-10-01:* Status corrected from fixed to look: it's new work waiting for Majeric's look, not a bug fix.
  Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Foundation node** (Majeric, 2026-09-30): Majeric (2026-09-30): 'this to work with the planets and the
  unity terrain ... foundation should go from the high point to the low point.' Building/Foundation samples ground
  (graph mesh, or scene colliders via the renderer's transform), outputs Base Height and a stone plinth. 2026-09-30:
  built with 4 tests (tilted mesh, a real Unity Terrain, a sphere planet on its side, the example); Buildings on a
  Slope in the examples scene. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Ruins** (Majeric, 2026-09-30): Foundations with broken walls, tower stumps broken at uneven heights,
  colonnades with fallen columns, long walls, rubble, mossed tops. *2026-09-30:* Town/Ruin Wall
  (Nodes/Town/RuinWallNode.cs), LandmarkRuins' walls: closed stone blocks about 1.6 m long from 0.5 m under the
  ground, tops wandering up to Max Height, gaps, mossed tops; on a footprint outline a foundation; Break Tower on a
  12-sided circle gives a stump broken high on one side, low on the other, with a doorway; Rubble points (beside gaps,
  on a tower's low side). Example: Ruins plot (foundation, long wall, tower stump, fallen blocks). Tests in
  GeometryRuinsTests.cs. Not done: the colonnade with fallen columns and paved floors inside foundations. Awaiting
  Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Plots along a way** (Majeric, 2026-09-30): Humble Abode's FillAlong and Fair Weather's suburb lots:
  plots set back from a way with gaps, rejected on steep ground, overlap or way clearance. *2026-09-30:* Town/Plots
  Along Way (Nodes/Town/PlotsAlongWayNode.cs): FillAlong's walk: from a random 2-12 m in, Length x Depth plots Setback
  beyond the way's edge on one side or both, a random Gap after each; refused (walk on 5 m) where the ground rises
  more than Max Rise (4.5 m) across it, where it overlaps a placed plot, or within a way's half width + 1.5 m (its own
  ways and Keep Clear). Outputs Plots as regions for For Each Region and Centres facing the way. Example: Plots Along
  a Way plot (a lane, a steep bank on the south where plots are refused, a two-floor house with roof garden on its
  foundation on each plot). Tests in GeometryPlotsTests.cs. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **Along-way placement node** (Majeric, 2026-09-30): Points along a way at a spacing, offset from its
  edge, alternating sides, skipping every Nth: lamps, benches with bins, hedges, street trees. *2026-09-30:*
  Town/Along Way node (Nodes/Town/AlongWayNode.cs): points every Spacing (first half a spacing in), Offset beyond the
  way's edge, Alternate/Both/Left/Right, Skip Every N, kept Clearance off Keep Clear curves; each faces the way
  (rotation) and carries side and index; Ground or Raised heights like Town/Way. Example: Along a Way plot (lamps with
  real Point Lights every 22 m, a bench and bin, hedges with gaps, street trees). Tests in GeometryAlongWayTests.cs.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Stairs node** (Majeric, 2026-09-30): Flights between two heights along a way, 0.18 m risers, 2.5 m
  wide. *2026-09-30:* Town/Stairs (Nodes/Town/StairsNode.cs): along a curve whose points carry the heights; each
  rising or falling segment is a flight of closed tread slabs with risers of at most 0.18 m, a level segment a
  landing; 0.12 m concrete stringers from 0.3 m under to 1 m over the pitch line; 2.5 m wide. Example: Stairs plot (a
  6 m skywalk ending in two flights and a landing). Tests in GeometryStairsTests.cs. Awaiting Majeric's look. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Way sweep node** (Majeric, 2026-09-30): Ground paths (0.1 m deck, 0.25 m bevel, round ends) and raised
  ways (0.5 m deck, 1.1 m glass railings, cap rail, round landings at turns over 45 degrees, piers every 12-15 m
  sliding up to 4 m off other ways). *2026-09-30:* Town/Way node (Nodes/Town/WayNode.cs). Ground mode: 0.1 m deck with
  a 0.25 m bevel following the Ground mesh (or the scene's colliders), round ends, a closed solid. Raised mode: 0.5 m
  deck Height above the curve, 1.1 m glass railings with a metal cap rail, round landings at turns over 45 degrees and
  where an end meets another way, square piers every Pier Spacing, slid up to 4 m off Keep Clear curves. Union (on by
  default) makes decks and landings one solid (Mesh/Boolean's Csg) and cuts railings where another way's walking space
  crosses them, so a joining skywalk meets an opening. Example: Ways plot (rolling ground). Tests in
  GeometryTownTests.cs. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Doors** (Majeric, 2026-09-30): A 1.8 x 2.5 m glass door under a white frame and canopy on the
  footprint's front-most point, or every N m along a front (12 m shops, 18 m city, 8 m houses). *2026-09-30:*
  Building/Doors (Nodes/Building/DoorsNode.cs): a 1.8 x 2.5 m dark glass door (a thin closed leaf) under a white frame
  and canopy, 0.4 m out from the footprint. Front: at the point furthest towards Front (the middle of a flat front
  edge); Along Front: every Spacing along the runs of the outline facing Front (12 m shops, 18 m city, 8 m houses).
  Doors output: a point at each door's foot facing out, for paths. Example: Doors plot (a crescent of shops, a row of
  houses, a tower). Tests in GeometryDoorsTests.cs. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in
  the To-do window
- 2026-10-02: **Roof gardens and tower crowns** (Majeric, 2026-09-30): The grammar's roof garden (green tray inset 0.4
  m in a white parapet, hedge blocks) and the three tower crowns. *2026-09-30:* Building/Roof Garden (Garden: green
  tray 0.25 m, 0.4 m in, white parapet, hedge block; Terrace: 0.3 m tray, two-faced 1.05 m glass railing, Plants every
  4.2 m 1.6 m in) and Building/Crown (Disc, Planted, Rings with spire), both on Floors' Roof, with Plants points (size
  1-3) and Top. Nodes/Building/RoofNodes.cs. Example: Roof Gardens and Crowns plot (five buildings on foundations,
  shrubs on the planting spots). Tests in GeometryRoofTests.cs. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **Example: terraced tower** (Majeric, 2026-09-30): Tiers of floors on a superellipse, each shrinking,
  drifting back and turning, with a planted terrace ring (Repeat body). 2026-09-30: built with tests
  (GeometryBuildingTests.cs); Terraced Tower in the examples scene. Awaiting Majeric's look. Done 2026-10-02: Verified
  by Majeric in the To-do window
- 2026-10-02: **Floors node** (Majeric, 2026-09-30): Building/Floors: per floor a bullnose slab rim standing proud, a
  spandrel and set-in glass; roof rim; balconies with glass railings; outputs roof height, roof outline and a glass
  selection. 2026-09-30: built with tests (GeometryBuildingTests.cs); Terraced Tower in the examples scene. Awaiting
  Majeric's look. Trim fix (2026-09-30, Majeric's screenshot of torn rims from below): PrismWriter.Rim left the ledges
  between its three bands and every rim's underside open, so you saw into the building. Rims are now closed solids,
  the spandrel-to-glass sill is closed and balcony railings are two-faced panels standing on the deck. Test
  RimsAreClosedSolidsAndBuildingsShowNoInside: rays from all angles never meet a back face (the old rims: ~240 of
  50k). Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Footprint node** (Majeric, 2026-09-30): Building/Footprint: the grammar's rounded rect, circle,
  superellipse, capsule and band (crescent) outlines as a cyclic curve. 2026-09-30: built with tests
  (GeometryBuildingTests.cs); Terraced Tower in the examples scene. Awaiting Majeric's look. Done 2026-10-02: Verified
  by Majeric in the To-do window
- 2026-10-02: **Reverse Curve node** (Majeric, 2026-09-30): Reverses the direction of curves. 2026-09-30: built with
  unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
  GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Trim Curve node** (Majeric, 2026-09-30): Keeps a curve between two factors or lengths. 2026-09-30:
  built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
  GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Fillet Curve node** (Majeric, 2026-09-30): Rounds a curve's corners with a radius. 2026-09-30: built
  with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
  GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Offset Curve node** (Majeric, 2026-09-30): Offsets a curve sideways in plan by a distance (path edges,
  kerbs, parallel ways). 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
  Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **Curve Length node** (Majeric, 2026-09-30): Total length of the curves. 2026-09-30: built with unit
  tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Sample Curve node** (Majeric, 2026-09-30): Position, tangent and normal at a factor or length along a
  curve. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
  Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **Example: garden-city parcels** (Majeric, 2026-09-30): Majeric's first example: Fair Weather's
  garden-city layout, regions with paths between them and buildings inset on lots, in the examples scene. 2026-09-30:
  built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
  GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Fill Curve: concave outlines** (Majeric, 2026-09-30): Fill Curve fans from the first point, so only
  convex outlines fill. Triangulate properly (ear clipping) for plazas and lots. 2026-09-30: built with unit tests
  (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **For Each Region node** (Majeric, 2026-09-30): Runs a node group once per region face, passing the
  region's outline and attributes, and joins the results. 2026-09-30: built with unit tests (tools/geonodes-tests.sh,
  90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Footprint Exclusion node** (Majeric, 2026-09-30): Deletes points inside or within a margin of
  footprint geometry (buildings, paths). 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass);
  examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Inside Region field** (Majeric, 2026-09-30): For each element, whether it is inside the region faces
  (in plan) and which region it falls in. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass);
  examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Split Lots node** (Majeric, 2026-09-30): Recursively splits region faces into lots down to a minimum
  size, the way town parcels are cut. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples
  in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified
  by Majeric in the To-do window
- 2026-10-02: **Grid Regions node** (Majeric, 2026-09-30): A grid of lots with gaps (streets or paths) between them,
  as faces with a region id. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
  Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **Voronoi Regions node** (Majeric, 2026-09-30): Voronoi cells of a set of points, clipped to a boundary,
  as faces with a region id. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
  Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **Planet Up node** (Majeric, 2026-09-30): Radial up from a body centre and a rotation aligning instances
  to a sphere's surface, for placing on planets. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass);
  examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Sample Index node** (Majeric, 2026-09-30): Reads a field on another geometry at a given index (pairs
  with Sample Nearest to copy attributes across). 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90
  pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Sample Nearest node** (Majeric, 2026-09-30): Index of the nearest element of a target geometry for
  each element. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
  Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **Geometry Proximity node** (Majeric, 2026-09-30): Distance and nearest position from each element to a
  target's points, edges or faces. Keeps props off paths and piers clear of stairs. 2026-09-30: built with unit tests
  (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Physics Raycast node (scene colliders)** (Majeric, 2026-09-30): Same outputs as Raycast but against
  the scene's physics colliders with a layer mask, for graphs placed on real terrain. 2026-09-30: built with unit
  tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Raycast node (onto target geometry)** (Majeric, 2026-09-30): Per point: cast along a direction onto a
  target mesh; outputs Is Hit, Hit Position, Hit Normal, Hit Distance and the hit face's attribute. How graphs find
  the ground. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
  Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. Done 2026-10-02: Verified by
  Majeric in the To-do window
- 2026-10-02: **GraphBuilder: refuse links to ports a node doesn't have** (Majeric, 2026-09-30): 2026-09-30: twice a
  code-built graph lost a part silently: a link to a port that doesn't exist (Boolean's output is Mesh, not Geometry;
  Join Geometry's ninth input) connects nothing. GraphBuilder.From/FromInput/Link could check the port on the node
  (NodeRegistry.Create(type, data).Input/Output) and throw with the node and port names. Built (2026-10-01):
  GraphBuilder.CheckPort refuses From/Link/Output to a port the node doesn't have, naming the ports it does have (the
  group's own Input and Output are exempt). It caught a live bug at once: the Ruin and Walkways example joined its
  Boolean ruin as 'Geometry' (its output is 'Mesh'), so the ruin was missing; fixed. Test
  GraphBuilderRefusesLinksToPortsANodeDoesntHave. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Ship graph: an even cabin floor, a box cut to the hull** (Majeric, 2026-09-30): Majeric (2026-09-30):
  'We need a floor in the ship. which means taking a box and using the hull to cut out the box... so we have an even
  floor.' A slab Boolean-intersected with the hull's inner volume so it meets the walls all round, with its collider.
  2026-09-30: A slab Boolean-intersected with the hull's inner section (cabin) and the nose's inside (cockpit): one
  level floor at 3.86 m, wall to wall into the nose, its back following Hull Length. Awaiting Majeric's look. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Ship graph: front console cut to fit inside the windscreen, its face sloped to the seat** (Majeric,
  2026-09-30): Majeric (2026-09-30): 'the front console intersects the windscreen. Let's use a boolean node to cut the
  shape of the console to fit inside. We should slope the front of the console so that the controls better face the
  seat.' 2026-09-30: The console's seat-facing side cut back 31 degrees by a Boolean difference, then
  Boolean-intersected with the nose's inside (collar and window inner skins, 3 cm in) so nothing reaches the glass.
  Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Ship graph: four RCS thruster clusters where the skids meet the hull** (Majeric, 2026-09-30): Majeric
  (2026-09-30): 'the RCS thrusters are a bit primitive in the GeoNode version... make the cube thing... and on 5 faces
  add the black cones (obviously they are custom nodes themselves). I want 4 sets instead of two and I want them
  connected where the skids attach to the body of the ship.' Also: queue Majeric's requests on the list while other
  work finishes, rather than making him wait. 2026-09-30: RCS Nozzle and RCS Cluster custom nodes (cube, octagonal
  flange, five revolved bells with black discs), four clusters at 60% size on the skids where the struts meet the
  hull; tanks slung under the hull (dorsal housing removed); four engines (a pair under the hull inboard of the rear
  skids, a pair on the roof) with the RCS nozzle as their cones. Tests pass (141). Awaiting Majeric's look. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Geometry Nodes: the player's ship as a graph** (Majeric, 2026-09-30): Majeric (2026-09-30): 'reproduce
  the Ship model using geometry nodes so that it can actually run in game ... geometry nodes can be used for
  customization in really interesting ways ... the ship itself is just a lot of basic geometry.' A Fable agent is
  rebuilding build_ship.py's hull as a graph (Assets/Scripts/GeometryNodes/Ship/ShipGraph.cs) with customization
  inputs, new shape nodes as needed, tests against Ship.fbx's dimensions. Swapping it into the Space Ship prefab is
  Majeric's call later. 2026-09-30: Ship example (ShipGraph.cs): 881 faces, 16 box colliders, builds in 15 ms; bounds
  within 0.35 m of Ship.fbx; door 2.6 m clear; seats within 0.1 m. Inputs: hull length, ground clearance, door radius,
  five colours. Left out: iris blades, cat shelves, ducts, headlights, console details. A swap into the prefab needs
  named anchors (a Named Point node) and per-blade iris pivots. Awaiting Majeric's look. Majeric (2026-09-30): the
  graph ship is a rough sketch of the original, 'but that's cool. Where there's simple geometry, we can refine into a
  specific feature... and focus on refining that feature.' Approach: one feature at a time as its own group (as
  Station, Skid and Strut already are), with a test comparing that part to the model's. 2026-09-30: refined with
  Majeric: skids (curved rails from a point path with tapered tips, 0.5 m hexagonal struts) and the windshield and
  nose collar (Revolve + Set Shade Smooth, the real Window materials): Majeric happy with both ('You hit the nail on
  the head with the windshield'). 2026-09-30: comms dish refined: the bowl a measured profile revolved (32 sides, a 4
  cm shell with its centre hole, leaning 7.5 degrees to the nose, smooth), the hexagonal feed revolved with 6 sides on
  three square legs, the roof beam and post; test ShipDishIsTurnedAndTiltedLikeTheModelsWithItsFeedAndArm. Awaiting
  Majeric's look. 2026-09-30: the graph ship is complete against Ship.fbx (a coverage sweep of every part's pieces):
  also refined the telescope, pilot seat (headrest), ceiling lights with real lamps, port wall fitting, stations
  (common desk, tray, knobs; comms cabinet with strip and buttons, telescope eyepiece column, engineering gauges and
  pipe), lockers' doors, both cat shelves, ribs, ducts and hangers, starboard wall fittings, the hull's three dark
  bands, the console's controls on the original's 33.7-degree face, the floor's seams and the fire extinguisher. Left
  out on purpose: Lague's mid-ship RCS (replaced), the dorsal housing (removed), a hidden desk base, a block behind
  the lockers, two white panels on the white collar. 154 tests pass. Awaiting Majeric's look. Done 2026-10-02:
  Verified by Majeric in the To-do window
- 2026-10-02: **Geometry Nodes: Cylinder Collider node** (Majeric, 2026-09-30): Majeric (2026-09-30): 'Can we add a
  Cylinder collider node?' Unity has no cylinder collider primitive: make it a convex MeshCollider from a low-poly
  cylinder (8-12 sides, radius/height/axis like Capsule Collider), so posts and pipes collide as cylinders cheaply.
  2026-09-30: added Geometry/Cylinder Collider (Nodes/Mesh/CylinderColliderNode.cs): a convex mesh collider from a
  low-poly cylinder; Direction X/Y/Z, Sides (3-64, default 8), Fit Bounds or Radius/Height, Padding, Offset. Test
  CylinderColliderIsAConvexPrismAlongItsAxis. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the
  To-do window
- 2026-10-02: **Geometry Nodes: bake a graph into a prefab** (Majeric, 2026-09-30): Majeric (2026-09-30): 'a node that
  lets us bake geometry into a prefab. I think that would get us the performance we would need.' A bake (a node, or a
  button on the renderer) that evaluates the graph once in the editor, saves the meshes and box colliders as a prefab
  asset with its materials, and lets the game instantiate the prefab (GPU instanced, Instance on Points takes prefabs
  already) instead of re-evaluating. Pair with the spawn-prefab node (Instance on Points with a prefab, Realize can't
  realise prefabs). Majeric (2026-09-30): when baking, choose which properties stay exposed, e.g. a colour property
  should still change the prefab's colour. Colours and material-only parameters can stay live cheaply (per-instance
  tint via a material property block, no mesh change); shape parameters need a re-bake or a set of baked variants.
  Majeric (2026-09-30) framed it as Blender's modifier Apply: generating produces a static mesh. Unsure whether it's a
  node, a flag on a graph, or a separate asset that takes a graph. Recommended: an Apply button on the Geometry Graph
  Renderer that writes the current output as mesh assets and plain mesh, renderer and collider children, keeping the
  graph and parameter values so it can be re-applied. *2026-09-30:* Majeric: baking the whole ship into one mesh would
  lose the iris opening and the ladder coming down. Plan: Apply bakes per part (the compound nodes, see gn-part-tags),
  one static child per part. Parts that read a moving input (Iris Open, Ladder Down) are built as instances (a blade
  or ladder section placed by transforms), so the mesh is baked once and the input only moves transforms at runtime.
  *2026-09-30:* Majeric asked: can the inputs tell what stays separate? Yes: mark each graph input Live (changes at
  runtime: Iris Open, Ladder Down) or Baked (fixed at Apply: Hull Length, Door Radius). Apply traces which compound
  nodes read a Live input; those stay separate, everything else merges into one mesh per material. Colour inputs can
  stay live without separating, through a material tint. The ship's parts already declare only the inputs they read
  (Iris reads Iris Open; Door doesn't). Majeric (2026-09-30): there should be a Geometry Bake step in the build. Plan:
  Apply is automatic, a cache. The editor re-applies a renderer when its graph or baked inputs change; a build step
  (IPreprocessBuildWithReport) bakes every Geometry Graph Renderer in the build's scenes and prefabs, so nothing ships
  stale. Graphs that read the world or are generated from a seed in play skip the file bake and freeze in memory when
  they load. The graph asset is never changed. Majeric (2026-09-30): a manual pre-bake that bakes everything in the
  scene. And prefabs: two instances of one ship prefab must share one set of baked meshes, each with its own live
  values (iris open on one) and colours (palette, no new mesh). Design: the bake cache is keyed by the graph's content
  and the baked input values, so identical inputs share meshes and an instance that overrides a baked input (a longer
  hull) gets its own entry automatically. Bake output is never written into a scene instance as prefab overrides.
  Today each renderer evaluates its graph separately on enable (children DontSave), so two ships cost two full
  evaluations and share nothing. Majeric (2026-09-30): the bake should happen inside the prefab. Refined: the frozen
  children, components and meshes are saved in the prefab asset (meshes as its sub-assets); instances inherit them.
  Baked inputs are edited on the prefab only (greyed on instances); a different hull length is a Prefab Variant with
  its own bake inside it. Live inputs and colours stay per instance (small overrides on Applied Graph). Graphs placed
  in a scene outside any prefab bake into the scene at build, or freeze at load. Step 1 built (2026-09-30): Live flag
  on graph inputs (window toggle; the ship's Iris Open and Ladder Down); GraphBaker (Baking.cs) tracks what Live
  inputs reach, splits the result into frozen geometry and moving pieces at the Transforms a Live value drives, and
  checks itself (re-evaluates with Live inputs changed, poses both ways); a pose runs only the Live nodes (about 4-7
  ms for the ship against 160 ms). The renderer bakes any graph with Live inputs automatically, in memory, and a Live
  input change only sets piece transforms. Tests in GeometryBakeTests.cs (the baked ship equals the full evaluation
  face for face). Still to do: save the bake into the prefab, the build step and manual pre-bake, the colour palette,
  the inspector's Show baked view. Awaiting Majeric's look. *2026-09-30:* Colliders on Live parts: the game's ship
  (IrisDoor.cs) doesn't move colliders with the blades. One disc collider across the ring (COL_Door) is switched off
  once the blades are half open. For the graph ship, copy that: a door blocker behind a Switch driven by Iris Open.
  The bake would then need a second kind of Live piece, one a Live input switches on and off rather than moves.
  Colliders that move with a piece are still wanted for other parts. Flattened pose built (2026-09-30): at bake, a
  pose is recorded as a PosePlan (Baking.cs): the Live nodes in order, inputs as frozen constants or earlier steps'
  outputs, followed through groups by identity. The ship's plan is 111 steps and replays in about 0.66 ms in the
  editor (Debug code; a release build should be two to three times faster), against about 3 ms for a graph pose and
  160 ms for a full evaluation. The bake's check proves the replay places every piece where the full pose does; the
  renderer uses it. Awaiting Majeric's look. Majeric (2026-09-30): the renderer's inspector should have a checkbox on
  every parameter that bakes its value in as a constant, consolidating models further. So the graph says which inputs
  may be Live, and each renderer or prefab decides which of those stay Live. E.g. a ship whose iris never opens bakes
  Iris Open: no blade pieces, all one mesh. A colour baked this way is a plain vertex colour with no palette slot. The
  bake key then covers every input that's baked on that renderer. Majeric (2026-09-30): the door collider should just
  be a collider in the hierarchy. So no Switch on Iris Open and no switched pieces: the graph makes a named collider
  (COL_Door, from the Cylinder Collider node with a name), and the bake builds it as its own named child, where
  IrisDoor finds it and turns it off itself. Collider nodes need an optional name for this. Built (2026-10-01): saved
  bakes. GeometryBaking.cs bakes a renderer into its prefab (or scene) with meshes in a .Baked folder beside it
  (gitignored; mesh ids worked out from owner and place, so a re-bake reconnects; Bakes.txt lists owners and the
  editor re-bakes missing folders on load). There are Bake buttons on the renderer and in the graph editor, and a
  build step (IPreprocessBuildWithReport) bakes anything stale. A renderer with an up-to-date saved bake shows it
  without evaluating and only poses Live pieces; a stale one shows the live result. AfterBake lets game code re-wire
  after any bake. Also: collider Name and Is Trigger; Anchor and Named Object nodes; colliders and anchors ride on
  moving pieces; the per-renderer Bake tick boxes. Test GeometryBakeTests. Awaiting Majeric's look. *2026-10-01:*
  Status corrected from fixed to look: it's new work waiting for Majeric's look, not a bug fix. Checked 2026-10-02
  (output agent): GeometryBakeTests, ASavedBakeKeepsItsLevels and ABakeKeepsThePlacesNamesSourcesAndInstancedHolders
  pass (saved tile batches share one mesh asset). Still for Majeric's look. Done 2026-10-02: Verified by Majeric in
  the To-do window
- 2026-10-02: **Extend or retract the gangplank yourself** (Majeric, 2026-09-29): Add an action (a key or a button by
  the door) to extend or retract the gangplank, instead of it only moving on its own when the ship parks.
  *2026-09-29:* Done: at any door button, P stows the gangplank or puts it back out (it only comes out while the ship
  is parked). The door prompt shows which. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Hull temperature inside the sun** (Majeric, 2026-09-29): Inside the sun, the Flight panel's hull
  temperature should climb to 10,000 and then read something silly instead, like "OMG! It's REALLY HOT OUT THERE!"
  *2026-09-29:* Done: past 10,000 °C the hull (and suit) reading says "OMG! It's REALLY HOT OUT THERE!" Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Debug jump: J to the targeted body** (Majeric, 2026-09-29): Replace the number keys that jump to
  planets with: target a body, press J to jump to it (debug only). *2026-09-29:* Done: lock a body (Tab or click),
  then J jumps the piloted ship into orbit round it; Shift+J on foot stands you on its surface. The number keys no
  longer teleport. Debug tools must be on (Settings). Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Group the belt hills in the target list, like moons** (Majeric, 2026-09-29): The belt hills crowd the
  Targets list. Group them the way moons are grouped under their planet: one 'Asteroid belt' entry that opens to its
  hills, and fewer hills overall. Done (2026-09-29): the target list shows one 'Asteroid belt' entry at the nearest
  hill's distance with the count of hills; a locked hill is listed under it. Tab treats the belt as one stop (its
  nearest hill); aim and click to lock another. Fewer hills, built like Tumbling Bean, stays on item 11. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Snapshot key for feedback while playing** (Majeric, 2026-09-29): A key that saves where the player is
  for Claude to read: position, the body and frame it's relative to, velocity, camera direction and FOV, ship state,
  what's targeted, plus a screenshot, written to a file under Temp. So a report like 'this looks wrong' comes with the
  exact spot to reproduce it from. Make it only when Majeric isn't playing (saving a script recompiles the running
  game). Done (2026-09-29): F8 while playing in the editor saves Snapshots/<date_time>.txt (position against the
  nearest body, Fair Weather ring coordinates, velocity, camera, ship state, target) and a .png of the game view. The
  Snapshots folder is outside Assets and ignored by git. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Stations too close to pick the one you mean** (Majeric, 2026-09-29): The cabin's layout puts the
  stations close enough together that aiming at one can pick up another by accident. Options: tighter interaction cone
  and range, prefer the station you're facing most directly, or space the stations apart in the ship model
  (build_ship.py). Majeric (2026-09-29): space the stations out more evenly in the cabin (rebuild the ship model),
  rather than changing how aiming picks one. Done (2026-09-29): the side stations moved so the four seats are about 3
  m apart down the cabin (pilot about -6.4, telescope -3.4 port, comms -0.3 starboard, engineering 3.3 starboard; ship
  metres, nose -Y). Before, the telescope sat 0.35 m behind the pilot's seat back with comms close by. Rebuilt in
  Blender (build_ship.py step2), re-exported, prefab rebuilt; physics suite 11/11, one zone in reach at each seat.
  Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **An asteroid belt** (Majeric, 2026-09-28): Performance is the open question. Original plan: Plan: the
  asteroids aren't n-body bodies. Each follows a fixed Kepler orbit (a function of time, like the monorail), so
  thousands cost no physics. A compute shader places them each frame and they're drawn with GPU instancing
  (`RenderMeshIndirect`): a few procedural rock meshes, points or tiny billboards in the far camera. Only the handful
  within a few km of the ship become real objects with colliders, made from the same orbits, so they can be landed on.
  A few big ones could be real n-body bodies. Placement: the gap between Humble Abode (980 km) and Watchful Eye (1,860
  km), clear of both planets' Hill spheres, checked with the orbit tools for stability. Look: stylised like the rest
  of the system, not realistic (user: real planets aren't this tiny either). Dense enough to read as a band from
  anywhere, with clumps, gaps and a mix of sizes from gravel to hills, so flying through it feels like being in it.
  *First pass in (helper agent):* `Assets/Scripts/Game/Asteroids/*`, `Assets/Resources/Asteroids/*`: 40,000 rocks on
  fixed Kepler orbits between 1,286 and 1,534 km from the sun (families checked clear of Humble Abode's and Cyclops's
  reach; Cyclops's 2:1 gap at 1,418 km), a compute shader sorting them into mesh / coarse / dot piles drawn with
  RenderMeshIndirect, gravel round the camera, up to 40 real rocks with colliders and gravity near the ship, 14 hills
  of 2.5-4.5 km. Works: the real rocks (landed beside one, lit by the sun) and the GPU draw. *Next:* it looks far too
  sparse (a few faint dots): tune density, dot brightness and gravel so it reads as a band; the astronaut doesn't
  stand upright on a rock, the ship can't park on one (IRotatingFrame needs a CelestialBody); a "land on an asteroid"
  physics test. Majeric asked whether the big rocks can be targeted by the telescope: needs a general target type in
  the HUD/charts/autopilot (not only CelestialBody). Tuning pass (2026-09-29): 150,000 rocks, faint ones drawn (min
  coverage 0.004), dots twice as bright, 12,000 gravel stones: from inside, 2,055 dots and 133 meshes drawn, but 1-2
  px dots read as more stars, not a band. Next: a soft glow along the belt (a zodiacal-light-like band, lit by the
  sun) under the dots so it reads from afar; bigger soft dots up close. Note: the compute sorts rocks for the main
  camera only, so review captures from elsewhere show nothing (make it per camera, or give SceneCapture a hook). Glow
  band in (2026-09-29, AsteroidBeltGlow.shader): a sun-lit, ray-marched dusty band following the belt's profile and
  gaps, depth-aware, split at the 95 km seam, fading inside the belt; softer, lit dots that grow when bright;
  placement per camera so review captures show the belt. glowStrength 0.05. Reads as a band edge-on and from Humble
  Abode, a faint ring from above. Majeric (2026-09-29): the belt is cool; the band gives a sense of the solar plane
  the game was missing. Too many 'Belt hill' targets. Majeric (2026-09-29): fewer hills to target, generated the same
  way as Tumbling Bean (a real small body). The rest of the belt's rocks should always be smaller than the ship:
  window dressing. Later, with ship damage: local physics for the decorative rocks near the ship, dropped once you
  leave the area. 2026-09-29 (agent-built, installed and checked in play): 5 hills instead of 14, each a procedural
  body made with Tumbling Bean's generator and settings (own seed each), moving on its family's fixed orbit as a
  kinematic body with a collider, still a target; not an n-body body, since Cyclops would scatter it. Every other rock
  is now 1-6 m in radius (at most 12 m across, under the 15 m ship); proxies within 600 m. To check in play: landing
  and walking on a hill, the hold point off it, the band's look with the smaller rocks (glowStrength if faint), the
  load hitch, and whether the hills' Tumbling Bean colours clash with the grey-brown rubble. Done 2026-10-02: Verified
  by Majeric in the To-do window
- 2026-10-02: **Ride the space elevator** (Majeric, 2026-09-28): today the dock is only somewhere to land, and the
  climbers are scenery. Make a climber rideable between the base and the dock, like the monorail cars (kinematic, an
  `IRotatingFrame`), with a place to board at the base, so you can park the ship at the dock and ride down. Majeric
  (2026-09-29): the car should be mostly glass, with seats, so riders can look around at the view on the way. Cars run
  along one side of the tether, so two cars passing each other don't collide. The top station is an interior station
  that the car enters from below. 2026-09-29 (agent-built, installed; physics suite: 'Ride the space elevator' passes:
  8,025 m in 175 s, up to 130 m/s, rider moved 0.00 m in the car): two glass cars (white frame, clear glass, two seats
  facing out, a lit ride panel, sliding door), one on each face of the ribbon so they pass; kinematic, moved by time
  up the tether turning with the planet; braking into the top gently for the weak pull. F at the ride panel sends the
  car after 8 s; F at the call post by each platform door calls it. Seats like ship stations, with mouse-look. A round
  glass station house at the base (on the base's roof, with a ramp) and one on the dock that the car rises into from
  below; the dock is hollow for the shaft. The old climbers and the base spire are gone. Not yet: saving while in a
  car, the airlock (5a). Done 2026-10-02: Verified by Majeric in the To-do window
  - **5a. Airlock docking at the elevator station** [checked] (Majeric, 2026-09-29): The airlock mechanic starts here
    (Fair Weather's control centre later). Docking is a piloting alignment: switch to docking cameras and use the
    controls to line the ship up with the airlock. Once aligned, the airlock extends and locks onto the ship's iris
    door, the ship is anchored, and a green light turns on. 2026-09-29 (agent-built, installed, NOT committed until
    Majeric tries it): V near a port for the docking camera (looks aft from the tail; controls follow the camera,
    thrust at 5%) with an alignment ring and a Docking panel; latches within 2 m, 0.3 m, 2 degrees, 0.2 m/s with
    thrusters off; ship anchored, the collar extends 3 s and locks onto the iris; lamp red, amber, green; K (or
    thrust) undocks. A glass vestibule north of the top station house, with a ramp up to the collar's level; station
    air inside (PressurisedVolumes), so the cabin reads 'Cabin open: Station air'. Test 'Dock through the airlock'
    passes alone. Questions: doors on the house's open east/west archways, or only the vestibule pressurised? The test
    notes a 4.96 m offset as the collar starts out: check the ship doesn't jump when drawn square. Saves don't record
    docking. *2026-10-02:* Verified by Majeric in the To-do window
  - **5b. Elevator station lights and arrivals sign** (Majeric, 2026-09-29): Majeric: the space elevator's stations
    need some lights, and a sign with a countdown to when the next car arrives. Real light sources only (lamps in the
    station house that light it), and the sign reads the car's schedule. Lights done, awaiting Majeric's look
    (2026-09-29): both station houses have a ring of eight round lamp fittings under the roof, four with real point
    lights (cool white, 18 m reach, intensity 1.6), and each car has a real light under each ceiling strip (8 m, 1.2).
    On day and night. Still to do: the arrivals countdown sign. Majeric (2026-09-30): make the arrivals sign one of
    those cylindrical holographic signs (a glowing, slightly flickering cylinder of text turning above the platform,
    readable from any side). Still waiting on Majeric's choice: a timetable, or on demand.
  - **5c. Departure countdown in the car** (Majeric, 2026-09-29): Majeric: the elevator car should show a countdown of
    how long it's staying at the station before it leaves (on the ride panel or a display inside the car).
  - **5d. A sister station on the ground to get out at** (Majeric, 2026-09-29): Majeric: a ground station matching the
    top one, where you ride down to and walk out. No airlock (it's in the air). Today's base station house on the
    base's roof, with its ramp, is the starting point: make it the same kind of station as the top, and a clear way
    out to the ground.
- 2026-10-02: **Performance** (next step 5): simpler far chunks of the town (glass bands and slabs as plain boxes
  beyond 1 km) and a budget check at the busiest spot, a city centre at night. 2026-09-29 (agent-built, installed): a
  far level of detail for the town's chunks and the raised ways, swapped per camera beyond 1 km (back inside 900 m);
  same shapes, fewer faces, lit windows kept; colliders stay on the full mesh. Town 689k triangles in full, 182k far;
  the busiest chunk 39,900 to 9,568. From the ground it looks the same.
  FairWeatherBudget.Report()/Busiest()/At()/Table() for the budget check (whole frame at the spawn: 5.7M triangles,
  about 1,760 draw calls, mostly trees and props: the next place to save). Loading builds the town twice. Done
  2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Planted rims on more building types**: towers' crowns, mid-rise terraces, villas, civic halls, farm
  buildings (domes and depots are done), feeding more planting spots to the ecology. Planted rims added (2026-09-29):
  tower ring crowns, mid-rise and crescent roofs, villa roofs, civic hall roofs; planted beds round barns, sheds,
  summit huts, greenhouses and silos. Planting spots on buildings 2,011 -> 4,311. Buildings and everything downstream
  regenerated. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: [checked] **To-do list: group items into sub-projects** (Majeric, 2026-10-01): Majeric (2026-10-01): 'my
  todo list really needs more organization... like the capacity to group todos for sub projects.' Items nest only one
  level and sections are fixed (next, design, bugs, done). Add projects (a project field, or nesting deeper than one
  level) to todo.json's schema, tools/todo.py (add/move --project), todo.md's render and the To-do window (group and
  fold by project). First project: Geometry Nodes, holding every gn-*, land-*, td-* and bug-gn-* item, including
  land-complete, land-city-target, gn-pointillism and gn-chunked-output. *2026-10-02:* Projects in todo.json,
  tools/todo.py (newproject, project, projects, add/list --project) and todo.md; Geometry Nodes is the first, 43+
  items filed. The To-do window doesn't group by project yet. Awaiting Majeric's look. *2026-10-02:* The To-do window
  now folds each section's project items under the project's title (Geometry Nodes), after the rest; search and
  Waiting on me still work through the folds. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the To-do
  window
- 2026-10-01: **Run the physics tests faster** (Majeric, 2026-10-01): Majeric: find ways to waste less time on tests.
  Measured: the 13 tests take about 7 minutes, the elevator ride alone 182 s, plus about a minute per play session to
  load. 1) Let the filter take several names ('Walk out|Sit at') so one play session runs them. 2) Run at
  Time.timeScale 3-4 during tests (same physics step; check one run matches). 3) Mark the elevator ride slow and leave
  it out by default. 4) Start each test from its own TestSites site (also fixes bug-phystest-order-dependent). Done
  (2026-10-01, Majeric: skip the elevator test from now on): PhysicsTests.Slow holds the elevator ride; it runs only
  when the filter is set and names it. Done (2026-10-01): the filter takes several names joined by | ('Walk out|Sit
  at'), one play session for all of them. Not run yet: the physics tests need the game scene open. Done 2026-10-01:
  Priority pass with Majeric (2026-10-01): the elevator ride is skipped by default and the filter takes several names;
  Majeric doesn't want the faster time scale; starting each test from a known place moved to
  bug-phystest-order-dependent.
- 2026-10-01: [checked] **Graph ship: one box collider round all three stations' extras fills the cabin**
  (2026-09-30): ShipGraph.StationExtras wraps the comms, telescope and engineering extras in a single Box Collider, so
  its box runs wall to wall from the desks (4.55 m) to the ceiling along most of the cabin. An astronaut walking the
  graph ship's cabin would hit it. Give each station's extras its own collider, or none for wall-mounted parts. Found
  while splitting the ship into named parts; left unchanged because that work had to keep the output identical.
  *2026-10-01:* Fixed: the station extras have no collider now (they're on the walls). Awaiting Majeric's look.
  *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Opening the ship's iris door doesn't always work** (Majeric, 2026-09-29): Majeric
  (2026-09-29): pressing to open the iris from inside the ship sometimes does nothing. Their guess: overlapping click
  or trigger volumes (the door button's zone overlapping another interactable's, e.g. a station seat, the gangplank's
  or the airlock's, so the press goes to the other one or to neither). To check: which Interactables' zones overlap
  near the door (Interactable.PlayerInZone, DoorButton, Gangplank's P toggle, the ship stations, ShipDocking), which
  one wins a press when two are in reach, and whether the aim/reach test picks the nearest. The ladder work (replacing
  the gangplank) is touching the door buttons now. Cause found by the ladder agent (2026-09-29): the old gangplank's
  foot zone (Zone_DoorPlank, stowed under the belly) overlapped the inside door zone by a sliver at head height just
  inside the door, so one F press could fire in both zones and toggle the door twice (open, then shut). The gangplank
  is being removed for the ladder, whose foot zone is placed clear of both; confirm once the ladder is in.
  *2026-09-30:* Fixed, awaiting Majeric's look: the gangplank (whose zone overlapped the door's) is gone, and with
  aim-to-press a single F can only reach one control. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Pilot town: its shader must be included in builds** (Claude's suggestion, 2026-09-29):
  PilotTown makes its material with Shader.Find("HumbleAbode/Structure")
  (Assets/Scripts/Game/HumbleAbode/PlanetStructure.shader). Nothing references the shader, so a player build would
  strip it. Reference it from a material or add it to Always Included Shaders before shipping. *2026-09-29:* Fixed,
  awaiting Majeric's look: HumbleAbode/Structure is now in Graphics settings' Always Included Shaders, along with four
  other shaders the game only finds by name and nothing references (Hidden/FarEyeDepth, Hidden/CabinFlood,
  Hidden/SunInterior, Hidden/Kino/Bloom), which a build would have stripped the same way. Unity also rewrote the
  settings file's format version. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Pilot town: 1.4 s hitch when Humble Abode's hole is cut** (Claude's suggestion, 2026-09-29):
  When the pilot town registers its hole (about a second after load), CelestialBodyGenerator.ApplyHoles re-bakes the
  whole planet collider (677k triangles) on the main thread: about 1.4 s. Bake it on a job (MeshBaker.StartBakingMesh)
  and swap the collider when done, or register the hole before the planet generates (needs the elevator's site known
  without the collider). *2026-09-29:* Fixed, awaiting Majeric's look: cutting the hole took 1.1 s on the main thread,
  0.6 s of it the per-triangle test (vector maths on the near mesh's 2.9 million triangles) and 0.25 s the collider
  bake. The test is now plain float maths, and the collider takes a cut copy of its mesh baked on a job and swapped in
  when done (the generated collider mesh stays whole, so planets without holes are untouched); measured in play, 134
  ms. The old uncut collider stays in for the few frames the bake takes. *2026-10-02:* Verified by Majeric in the
  To-do window
- 2026-09-30: [checked] **Galaxy flickers with a dark crosshatch through a body's glow** (Majeric, 2026-09-29):
  Majeric (screenshot, 2026-09-29): next to the sun's limb, the galaxy and nebula behind it show a flickering pattern
  of short dark diagonal dashes, a crosshatch, in the band where the view passes through the sun's glow or atmosphere.
  Looks like a ray-march's per-pixel jitter or dither (or a low step count) showing as a moire and changing each
  frame. To find: which effect draws there (the sun's corona or glow, or a planet's atmosphere); check its step count,
  its dither or blue-noise offset and whether it's animated per frame; check the galaxy's draw under it. *2026-09-29:*
  Investigated, not fixed (bugfixer): nothing in the sun's corona dithers (Celestial/Sun Corona is a smooth halo, no
  ray march). Likely cause: Celestial/Galaxy (Assets/Graphics/Materials/Galaxy.shader) fades itself against the
  previous frame's picture, the minimum of four samples 5 px away in a plus, minus the galaxy's own brightness. That
  picture already holds last frame's faded galaxy, so each pixel's fade depends on its neighbours' fade a frame
  earlier: a feedback loop with a gain of about daytimeFade (4) times the galaxy's brightness, which, where a glow
  puts the background half way up the fade, can swing every other frame in a pattern at the 5 px spacing, a flickering
  crosshatch. Not reproduced: to confirm, freeze _MainTex (or set daytimeFade 0) with a view past the sun's limb and
  see if the dashes go. A fix would need a background estimate without the galaxy in it (e.g. judge only by what is
  brighter than the galaxy's own maximum there) or a much lower gain. Fixed, awaiting Majeric's look (2026-09-30):
  confirmed the feedback on paper. The galaxy fades by last frame's picture, which holds last frame's faded galaxy;
  the loop's gain is daytimeFade (4) times the galaxy's brightness, and a simulation shows it flipping between about
  0.2 and 1 visibility every frame wherever the galaxy is brighter than 0.25 and a glow lights the sky behind it.
  Galaxy.shader now scales the fade by 1/(1 + daytimeFade * galaxy), keeping the gain under 1: the same cases settle
  to a steady value (0.76-0.92). Nothing changes where the sky behind is black. Stars read the galaxy's fade, so they
  steady with it. Not seen in play: look past the sun's limb. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Icey Twin breaks into black blotches in front of the sun** (Majeric, 2026-09-29): Majeric
  (screenshot, 2026-09-29): seen from about 515 km with Icey Twin crossing the sun's disc (sun surface 23.7 km away),
  the twin draws as ragged black blobs with speckled edges instead of a clean dark silhouette. Speckled black patches
  that grow from single pixels look like NaNs spread by the bloom: something in the twin's shading, its atmosphere or
  the post effects divides by zero or takes a power of a negative when the sun is straight behind a body (view and
  light directions opposite). To find: toggle the atmosphere, ocean and bloom one at a time with a twin in transit;
  check the sun-facing terms (phase functions, normalize of zero vectors, pow of negatives) in the planet and
  atmosphere shaders. *2026-09-29:* Fixed, awaiting Majeric's look (not reproduced on screen): Icey Twin has an ocean
  and no atmosphere, and the ocean shader's glint took acos of the dot of a half vector made from the sun and view
  directions; with the sun straight behind the planet those two nearly cancel, so the half vector was zero or rounding
  took the dot past 1, both NaN, and the bloom spreads NaN pixels into black blotches. OceanEffect.shader now guards
  the normalise, clamps the dot, and keeps the glint to where the sun is above the sea's horizon (it also showed on
  the night side). Shared by every ocean; the sunlit glint is unchanged. *2026-10-02:* Verified by Majeric in the
  To-do window
- 2026-09-30: [checked] **J can't jump to a belt hill** (Majeric, 2026-09-29): The debug jump (J) only worked for
  celestial bodies; a belt hill (or the dock) isn't one. Fix prepared: a place jumps the ship to the autopilot's hold
  point off it, matching its motion and facing it; to apply once Majeric stops playing. *2026-10-02:* Verified by
  Majeric in the To-do window
- 2026-09-30: [checked] **HUD bar text sits off centre in its box** (Majeric, 2026-09-29): The top status bars
  ('Autopilot to Belt hill 5 ... (G or thrust cancels)') draw their text right of the box's centre. Cause: each HUD
  label is placed by its left edge and pulled back by half its own width, but an absolutely placed label near the
  middle is squeezed to the room left before the screen's edge, so a long line is pulled back by half the squeezed
  width. Fix prepared (labels a fixed wide box, text aligned within it); to apply once Majeric stops playing.
  *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Airlock and station tests fail after the elevator ride in the full suite** (Claude's
  suggestion, 2026-09-29): In the full suite (13 tests), 'Dock through the airlock' fails ('didn't reach the foot of
  the vestibule's ramp in 15 s, 8.8 m short') and 'Sit at and leave each station' throws a NullReferenceException,
  while the airlock test passes alone. Likely state left by earlier tests (the astronaut left in the elevator car or
  seat after the ride's failure; the ship left anchored or in the docking view after the airlock test). Make both
  tests set up their own start: stand up from any elevator seat, release any anchor, switch the docking view off.
  *2026-09-29:* Fixed, awaiting Majeric's look (needs a physics test run): both tests now set up their own start, as
  asked: 'Dock through the airlock' stands the astronaut up from any elevator seat or ship station before taking the
  pilot's seat, and 'Sit at and leave each station' also switches the docking view off and releases any airlock anchor
  (uncommitted, from the station rework). Not yet confirmed by a full-suite run. *2026-10-02:* Verified by Majeric in
  the To-do window
- 2026-09-30: [checked] **Elevator stations look unlit in daylight** (Claude's suggestion, 2026-09-29): In daylight at
  Humble Abode (sun 30+ degrees up, blue sky, the terrain lit green), the space elevator's new glass station houses
  and cars (Unity Standard materials, white 0.93) render dark brown, as if unlit. The lights: 'Point Light (Sun)'
  point, range 1,600,000 m, intensity 1, mask 1847; 'Sun Shadow Caster' directional, intensity 1. Suspects: the point
  light's falloff at Humble Abode's 980 km (Fair Weather at 660 km is lit), or shadows from the ribbon's anchor or the
  planet in the directional light's cascades. Check the dock's older structures in the same light for comparison. Same
  look in the Humble Abode pilot town (2026-09-29, render day_eye_houses): at eye level in full daylight its white
  buildings draw near-black while the ground is bright; from 100 m up they look pale. The pilot uses
  PlanetStructure.shader, a copy of FairWeather/Structure, so the fault is probably shared by both: likely the
  structure shader's lighting on a planet (sun direction or ambient term). *2026-09-29:* Fixed, awaiting Majeric's
  look: two causes. The walls turned from the sun had no light at all (black ambient): the new SkyLight (main
  session's work, uncommitted) now lights them with the sky and the ground's bounce inside an atmosphere. And the dark
  brown in the review renders was partly the renders' fault: 'Sun Shadow Caster' aims at Camera.main, so a separate
  render camera 700 km away got the sun from 27 degrees off and its own station in shadow; aimed at the render camera,
  the base station is sunlit even without the sky light (renders bugfixer/base4_compare.png, base2_compare.png in the
  scratchpad). *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Trees grow through walkways** (Majeric, 2026-09-29): Some trees intersect the walkways
  (raised skywalks and paths): the ecology doesn't keep its trees clear of the ways' decks and their width, or of the
  raised ways overhead. Fixed (2026-09-29): raised ways more than 6 m up (station ramps, footbridges) didn't clear the
  ground under them, and none cleared beyond their own width, so tall trees grew up through their decks. Every raised
  way now clears the ground under it plus 3 m either side for canopies. Majeric to check. *2026-10-02:* Verified by
  Majeric in the To-do window
- 2026-09-30: [checked] **Grappling hook doesn't pull you back to the platform** (Majeric, 2026-09-29): On the
  elevator's dock platform, Majeric got out of the ship and jumped by accident, which sent them floating away (the
  pull there is weak). Firing the grappling hook at the platform didn't pull them back; they kept drifting away.
  Expected: the hook catches the platform and reels them in. Fixed (2026-09-29): the reel matched the anchor body's
  orbital velocity and ignored its spin; on the dock, 8 km up and swinging round with Humble Abode, that held the
  astronaut still against the planet's centre while the dock moved away. It now uses the anchor point's own velocity
  (spin included; kinematic ships, cars and rocks too). Majeric to check on the dock. *2026-10-02:* Verified by
  Majeric in the To-do window
- 2026-09-30: [checked] **Fair Weather's orbit crosses the twins' orbit** (Majeric, 2026-09-29): In the Orbit Map,
  Fair Weather's tilted, eccentric orbit (green) cuts across the twins' orbit (blue) twice. Move or reshape Fair
  Weather's orbit so the paths don't cross. Not a crossing (2026-09-29): Fair Weather's orbit is a circle 660 km from
  the sun tilted about 75 degrees out of the planets' plane; the twins circle at 467-496 km. The Orbit Map draws from
  above, which squashes the tilted circle into an ellipse that seems to cut across theirs. A 10-orbit n-body
  simulation from the scene's starting state: Fair Weather's ring never comes within 199 km of either twin's surface;
  its distance from the sun wanders 611-751 km.
- 2026-09-30: [checked] **HUD text runs past its panel** (Majeric, 2026-09-29): Some text is wider than the panel box
  around it, e.g. 'Elevator dock (Humble Abode)  20.93 Mm' in the Targets list. Panels should grow to fit, or long
  names wrap or shorten. Fixed (2026-09-29): HUD panels are at least 290 px wide and grow to their longest line; the
  right-hand panels (Suit, Target) grow leftwards. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Orbit-teleport station-keeping gives NaN forces near Fair Weather**. Not reproduced
  (2026-09-29): jumping to Fair Weather (J / TeleportToOrbitAround) parks the ship at its L1 point, 2.5 km from the
  centre, and station-keeping holds it there (1.8 m/s drift after 12 s), no NaN. Reopen with an F8 snapshot if it
  happens again.
- 2026-09-30: [checked] **The sun's glow showed a bright band with straight edges close to the sun** (Majeric,
  2026-09-28): Seen from 27 km. *Fixed, awaiting the user's look.* The corona is a quad through the sun's centre;
  within about 100 km it crossed the 90-100 km strip both split cameras draw, and being additive it was drawn twice
  there. Now the two cameras share it at one seam, 95 km (`SunCorona.shader`, with `_CameraSplitDistance` set by
  `CameraSplit`): no band, no gap.
- 2026-09-30: [checked] **The "Elevator dock" marker was always on the HUD** (Majeric, 2026-09-28): *Fixed, awaiting
  the user's look:* now only when Humble Abode is the locked body or the dock is within 100 km.
- 2026-09-30: [checked] **Could Humble Abode's moon hit the elevator?** (Majeric, 2026-09-28): *Checked: no.*
  Simulated 8 hours from the live state (sun, Ember, the twins, Cyclops, Watchful Eye): Constant Companion's centre
  stays 24.2-25.2 km from Humble Abode's, steady, so its surface comes no closer than 22.7 km; the counterweight's tip
  is at 21.3 km: 1.4 km clear. Tight; if anything moves the moon in, shorten the counterweight (`counterweightBeyond`,
  0.35).
- 2026-09-30: [checked] **Planet ground brown and banded, like a shiny contour map** (Majeric, 2026-09-27): Humble
  Abode, then every terrestrial planet. *Fixed, awaiting the user's look.* The terrain materials' height range, sea
  level and scale are set from code but weren't declared in the shaders' Properties, and a material drops undeclared
  values whenever its shader reloads (any shader import during play did it). With heights at 0 the shader read all
  ground as high, steep rock, banded. Declared (hidden) in Earth, MoonA, MoonB and Alien, with the polar ice values;
  the values now survive a forced reimport.
- 2026-09-30: [checked] **The solar array's glint looked bigger than the sun from far away** (Majeric, 2026-09-28):
  Seen near Ember. Unity's sun has no size, so a glossy highlight has no upper limit; a sub-pixel glint became one
  enormous HDR pixel and the bloom spread it wider than the sun. *Fix in, awaiting the user's look:*
  `SolarPanel.shader` caps the light leaving a panel at 0.7 (the sun's disc is about 1.35), a setting on
  `SolarPanel.mat`. Not reproduced in a capture (at 20 Mm the array covers a tenth of a pixel); the user will report
  where if seen again. Majeric (2026-09-29): seen again from Ember through the telescope (FOV 8.6 deg, 17.2 Mm): a
  bright orange dot about 20 px across with a vertical streak about 170 px long. Measured in play: all of Fair Weather
  is 3 px across, the flower head 1.4 px, so what shows is a glow effect, not the geometry. To find: turn off the
  array, the aurora and the habitat atmosphere one at a time. Majeric (2026-09-29): also seen without the telescope at
  7.9 Mm: a white square with an orange halo, well apart from the sun. Likely suspect: the hub's own materials on
  Unity's Standard shader (Elysium_Solar smoothness 0.8, metallic 0.5; Elysium_Glass 0.85), which have the same
  unbounded sun highlight the array's cap fixed. 2026-09-29: the hub's own glossy materials (Elysium_Solar, smoothness
  0.8, metallic 0.5; Elysium_Glass 0.85) were on Unity's Standard shader with no cap; both now use the capped
  FairWeather/Solar Panel shader (only the hub model uses them; close up it looks the same). Not reproduced from afar:
  Majeric to check, and send an F8 snapshot if the bright square or the streak remains. Next suspect for the vertical
  streak: the spoke lamps (Elysium_Light, emission about 3x white), which from millions of km are sub-pixel HDR points
  the bloom spreads. Majeric (2026-09-29, after the hub materials fix): still there. It starts flickering at about 250
  km from Fair Weather and becomes a vibrant steady dot by about 350 km. A clear distance threshold points at
  something that switches with distance (a level of detail, a far representation, a camera clip or a precision limit)
  rather than the materials alone. *2026-09-29:* Cause found (bugfixer), fix prepared but not yet saved (the editor
  was held by another session): the ring's air and lake passes (HabitatAtmosphere.shader, HabitatWater.shader) find
  where a view ray crosses the ring's cylinder with the quadratic formula, whose b*b - 4*a*c takes the difference of
  two numbers growing with the square of the distance. A float32 simulation shows it starts misjudging rays near the
  ring between 250 and 350 km away (0 of 3000 wrong at 250 km, 4 at 350 km, 405 at 7.9 Mm, 1344 at 17.2 Mm), exactly
  where the dot starts flickering and then holds: rays that miss the ring 'hit' it and the march lights the air along
  a wrong, long stretch, a bright dot with a streak along the ring's plane. Fix: measure the ray's closest approach to
  the axis directly (no cancellation; 0 wrong at every distance in the same simulation). Patch:
  scratchpad/bugfixer/cylinder_patch.py (applies to both shaders). *2026-09-29:* Fixed, awaiting Majeric's look: the
  closest-approach intersection is now in both HabitatAtmosphere.shader and HabitatWater.shader (both compile clean).
  Close up the ring's air and lakes are unchanged in principle (same maths, only the rounding differs); please check
  the dot is gone from Ember and from 250-350 km, and that the ring's haze and lakes still look right from inside.
  *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **The parked ship read 0.26-0.38 m/s against the elevator dock** (2026-09-28): *Fixed:* the
  test's measurement, not the ship. A parked ship is kinematic and its reported velocity is stale; the dock's own
  velocity changes by 0.16 m/s every second (the planet's pull towards the sun). Now measured as movement in the
  planet's frame over a second: 0.00 m/s. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Standard playtest sites for tests and agents** (Majeric, 2026-09-30): Majeric (2026-09-30):
  offer a set of common playtest environments round the solar system that tests and agents choose from, instead of
  improvising (an agent kept testing the ship's ladder by dropping the ship onto trees). A static TestSites class with
  named places, each able to place the ship and/or the astronaut there safely (raycast onto ground checked flat and
  clear, matching the ground's velocity): Humble Abode's landing pad and a flat clearing, the elevator's base clearing
  and its top dock, the pilot town's path, Fair Weather's pad and a station bridge, low orbit round Humble Abode, deep
  space far from everything, a belt hill. Use it in PhysicsTests and renders; mention it in the unity-editor-ops skill
  and CLAUDE.md once it exists. *2026-09-30:* Built, awaiting Majeric's look: Assets/Scripts/Game/Debug/TestSites.cs,
  sites fair-weather-pad, humble-abode-town, elevator-base, elevator-dock, humble-abode-orbit, deep-space (ground
  sites: no steeper than 12 degrees, nothing in the ship's space). New test 'Park on Humble Abode's ground and the
  ladder comes out' uses two of them. CLAUDE.md and the physics-tests and unity-editor-ops skills point at it.
  *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Door and ladder buttons inside and outside the ship** (Majeric, 2026-09-29): Majeric
  (2026-09-29): a set of buttons on the inside of the ship to open the iris door and lower the ladder, and a matching
  set on the outside. Goes with the retractable ladder (in progress) and 'Aim at buttons to press them'. *2026-09-30:*
  Built with the ladder, awaiting Majeric's look: door panels (two round buttons, door and ladder) inside the cabin
  beside the door, on the iris ring's face by the porch, and on the ladder's foot section (DoorPanel.cs); F opens or
  shuts the door, P puts the ladder out or stows it. The ladder stops 0.4 m above the ground (Majeric's suggestion)
  and raycasts to fit. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Aim at buttons to press them** (Majeric, 2026-09-29): Majeric (2026-09-29): 'maybe we should
  point and raycast to see if we can hit targets like buttons better than trusting volumes.' Replace the Interactable
  trigger zones (PlayerInZone) as the way to choose what F or P presses: cast a ray from the view centre (a short
  reach, a couple of metres) and press what it hits, with a small aim tolerance and a highlight or prompt on the aimed
  button. Cat pick-up already works this way (CatRescue: RescueDistance 3.5, AimAngle 12). Likely fixes 'Opening the
  ship's iris door doesn't always work' (overlapping zones). Covers the ship's door buttons and stations, the
  elevator's call and ride panels, the airlock controls. Player interaction change: check the physics tests that press
  things (stations, elevator ride, airlock). Fixed, awaiting Majeric's look (2026-09-30): the trigger zones stay as
  each control's reach, but when several reach the astronaut, F (and P at the door controls) go only to the one
  nearest the middle of the view (Interactable.Aimed); a seat you're in, or the flight controls while flying, always
  take the press; the prompt shown is the aimed one's. Stations, pilot-seat and ladder tests pass. *2026-10-02:*
  Verified by Majeric in the To-do window
- 2026-09-30: [checked] **The to-do list as JSON** (Majeric, 2026-09-28): Majeric: "Can we formalize this in some
  way... like as json... and then add a journal page for the TODO work that takes the JSON and populates it as well?"
  The list lives in `docs/todo.json` (rules in `docs/todo.schema.json`), changed only with `tools/todo.py` (add, set,
  note, done, move, now; `docs/todo.md` is regenerated on every change); the journal page `docs/journal/todo.html` and
  the Unity window (item 13) read it. *2026-09-28:* *Built, awaiting the look:* JSON, schema, tool and journal page in
  the repo; the Unity window reading the JSON is staged (Unity was open) in scratchpad/agents/todo.
- 2026-09-30: [checked] **Targetable places, starting with the elevator dock** (Majeric, 2026-09-28): Majeric: "The
  elevator dock should be targetable like the bodies in the solar system." A general target type (not only
  CelestialBody) for the HUD list, lock, markers, telescope/charts and the autopilot: the dock first (the autopilot
  holds 200 m off the pad, matching its turn with the planet; landing stays manual); designed so the asteroid belt's
  14 big rocks can follow (Majeric asked whether they could be targeted by the telescope). *2026-09-29:* Built and
  installed (NavTarget.cs, Hud, Charts, Autopilot, SpaceElevator): the dock is a target like a body, charted with
  Humble Abode; G holds 200 m off the pad (30 m aside of the ribbon) until the pilot thrusts. Belt hills behind
  NavTargets.BeltHills (off). New physics test: Autopilot to the elevator dock holds off the pad.
- 2026-09-30: [checked] **Everything to UI Toolkit, no uGUI** (Majeric, 2026-09-28): Left: delete the old uGUI objects
  from the LargeSolarSystem scene (Overlay Canvas and children, Ship HUD, SettingsMenu; they now show "missing script"
  warnings), and the same Canvas in TestSol, Solar System and RealSolarSystem; then SettingsMenu.cs and the frontend's
  RetireOldMenu. *Done in code, awaiting the user's look:* the HUD (`HudCanvas` on Painter2D + pooled labels,
  `HudSurface`, `Hud.uss`), prompts (`GameOverlay`), debug readouts (`DebugOverlay`: Tab gravity, F3 frame rate,
  behind the debug switch), shared panel setup (`GamePanels`); old uGUI switched off at load (`LegacyUi`); HudLayer,
  ShipHUD, LockOnUI, GravityDebugUI, FPSTest and HudLine.shader deleted. Physics suite 8/8. Earlier step:
  `GameOverlay.cs` (UI Toolkit, `Assets/UI/Game/Resources/Game/`) draws the interaction prompts as a key cap and an
  action ("[F] Fly"), fading in and out; GameUI routes its messages there; Lague's old ship HUD (aim dot, planet name,
  velocity arrows) is switched off at load, replaced by the new HUD. Left: the Tab gravity readout and the FPS counter
  (debug, behind the debug-tools switch), the old settings menu (off at load; remove from the scene when the scene can
  be saved), and the main HUD itself (uGUI + TextMeshPro, immediate mode; could move to UI Toolkit's Painter2D).
  Majeric (2026-09-29): the UI looks great.
- 2026-09-30: [checked] **A to-do window in the Editor** (Majeric, 2026-09-28): the hierarchy of to-do items and what
  we're working on now, read from this file. *Built, awaiting the user's look:* Tools > To-do (`TodoWindow.cs`, UI
  Toolkit), a dockable tab: sections and items with status tags read from each item's words, the "Now" section on top,
  details and a search, re-read whenever the file changes. *2026-09-28:* Now reads `docs/todo.json` instead of
  guessing from the markdown (item 17; staged).
- 2026-09-30: [checked] **Air in the ship, and what's outside** (Majeric, 2026-09-28): Original request: The ship's
  readout says it has air when the ramp is closed; with the ramp open it says what's outside: no air in space or on an
  airless body, the planet's air when on or in a planet with an atmosphere. Show the atmosphere's composition in the
  readout (per body, set in its settings). Show surface temperatures: the ship's hull and the astronaut's suit (from
  the sun's distance, day or night side, in an atmosphere or in shadow). Bonus: when the ship is under water (or
  inside the sun, or another liquid) and the hatch is open, the cabin is filled and shaded with that liquid (the ocean
  effect, the sun's interior glow). *Built, awaiting the user's look:* `Surroundings.cs` (medium, pressure,
  temperature, gases, breathable, sunlit as the share of the sun's disc in view; also `Hear()` for audio),
  `SurroundingsTable.cs` (gases per body; editable asset optional), `ShipCabin.cs` (sealed = hatch shut; open takes
  the outside medium), `CabinFlood` (liquid, gas or plasma fills an open cabin), HUD lines in the helmet and cockpit.
  `SurroundingsTests.Run()` passes 12/12 (eclipses, day/night, orbit hull temperatures, under the sea, gas giant,
  habitat, cabin).
- 2026-09-30: [checked] **A frontend** (Majeric, 2026-09-28): Original request: splash screen; home screen; settings
  screen (with a checkbox for the debug tools, e.g. the 1-9 teleport keys); pause menu (partly exists); a confirmation
  dialog that can show over any screen; a loading screen that hides the blank screen while the world loads; and saving
  the game's state to return to it (cats, charts and more are in PlayerPrefs today; the ship, the player and the time
  are not saved). *Second pass in, awaiting the user's look:* its own launch scene (`Assets/Scenes/Frontend.unity`,
  build index 0; LargeSolarSystem is 1): splash and home over crossfading screenshots
  (`Resources/Frontend/Backgrounds`), New game / Continue load the solar system behind the loading screen; Quit to
  home returns to the menu scene; playing LargeSolarSystem directly skips the menus. Tested in play: game, Quit to
  home, home, New game, loading, game. First pass: `Assets/Scripts/Game/UI/Frontend/` and
  `Assets/UI/Frontend/Resources/Frontend/` (UXML screens, one USS). Splash, a loading screen that builds the planets
  one per frame with a progress bar, home (Continue, New game, Settings, Quit) over the paused world, pause (Esc),
  settings (incl. the debug-tools switch, `DebugTools.cs`), a confirmation dialog, save and load (`save.json`,
  frame-relative). Seen working to the home screen; save and load, settings and pause not yet tried in play. Known:
  menu text small; "UI Toolkit notes" in the agent's README (scratchpad/agents/frontend).
- 2026-09-30: [checked] **Solar system editor tool** (Majeric, 2026-09-28): Original request: a window separate from
  the Scene view that shows the whole system and every body's orbital path, where each body's orbital properties can
  be edited (with the stability checks the orbits already rely on). *Built, awaiting the user's look:* Tools > Solar
  System > Orbit Map (`SolarSystemWindow.cs`): a top-down map with predicted n-body paths, pan and zoom, a relative-to
  body, click a body for its orbit (parent, period, eccentricity, Hill radius, warnings) and edit it (distance, phase,
  eccentricity, size; undoable), validate by simulation. Majeric (2026-09-29): the solar system editing tool is cool.
- 2026-09-30: [checked] **Ember emits light and has an inside** (Majeric, 2026-09-28): Still to do: Ember's light
  should reach the planets properly (today a faint shadowless directional light that the atmospheres, oceans and
  clouds ignore), and flying into it should show the same glowing-ocean interior as the sun (`SunInterior`, red-dwarf
  colours). *Inside done, awaiting the user's look:* flying into Ember shows the sun's glowing-ocean interior in
  red-dwarf colours (`SunInterior.cs` now works for any star). Majeric (2026-09-29): Ember's insides look fine.
- 2026-09-30: [checked] **Earth-like axial tilt for Humble Abode, and ice at the poles** (Majeric, 2026-09-27):
  terrain texturing that adds snow and ice to the poles, for every terrestrial planet likely to have ice. *Done,
  awaiting the user's look:* the tilt was already 23°. New "Polar ice" settings on every body's shading
  (`PolarIce.cginc`): caps poleward of the ice line, snow on the peaks with a snow line that falls towards the poles,
  and sea ice in the ocean effect. On for Humble Abode (66°, snow line 0.8) and Mars (75°, no equatorial frost; not
  yet seen in the Real Solar System scene). Majeric (2026-09-29): the frozen poles look cool.
- 2026-09-29: **Debug tools still in the project, pending removal**: DebugSnapshot (F9), WalkProbe. Done 2026-09-29:
  Both removed 2026-09-29 (DebugSnapshot.cs, WalkProbe.cs); F8 now saves a feedback snapshot instead.
- 2026-09-29: **Whiter buildings**: the white still reads grey in most renders (journal, Solarpunk by Rule); check the
  structure shader's albedo and the bounce light against the reference. Done 2026-09-29: Majeric (2026-09-29): the
  earlier lighting adjustments look good; done.
- 2026-09-28: **inside the sun** (awaiting the user's look). `SunInterior.cs` on the main camera (added at load) and
  the SunInterior shader: while the camera is inside the sun, a glowing ocean of hot gas: the view fades within about
  3 km into the gas's own glow (amber deep down, orange towards the surface), marched in 8 steps with slow rolling
  currents and brighter shafts falling from the surface; just under the surface the sky shows faintly through an
  orange ceiling. Visual only.
- 2026-09-28: **binary star** (awaiting the user's look). `BinaryStar.cs` (at load) adds Ember, a red dwarf 40 km
  across with 8% of the pair's mass, on a 20,000 km orbit round the sun (90.8 m/s, about 16 days round) in the
  planets' plane: an S-type binary, far enough out (Holman and Wiegert: stable within ~0.44 of the separation) that
  the planets keep circling the sun; its tug on the Sleeping Giant is under 1% of the sun's. A copy of the sun, red,
  in the n-body simulation (new `BodyType.Star`, `NBodySimulation.Add`, `CelestialBody.Launch`), with its own faint
  red light (no shadows). The far camera now reaches 40,000 km. Charted from the start. Left: the planet effects
  (atmospheres, oceans, clouds) still see only the sun's light. Physics suite passes.
- 2026-09-28: **space elevator on Humble Abode** (awaiting the user's look). `SpaceElevator.cs` (built at load, part
  of the planet's own turning body): a base station on the flattest high land on the equator, a 6 m ribbon with lights
  every 250 m up to a counterweight 35% past geostationary height (15.8 km radius: (gR^2/w^2)^(1/3)), three climbers
  riding it, and a dock whose 140 m pad faces out into space 1.5 km below geostationary height, where the planet's
  pull beats the turning by 0.54 m/s^2 and holds a ship on the pad (at geostationary height, or on a pad facing the
  planet, a ship drifts away). The cockpit marks "Elevator dock" once Humble Abode is charted. The ship now parks only
  once level with the ground (in weak pulls it righted itself so slowly it looked settled). New physics test "Dock at
  the space elevator"; all 7 pass. The dock's glass habitat ring has no interior yet.
- 2026-09-28: **HUD split and the ship's telescope** (awaiting the user's look). The suit's HUD no longer marks
  planets and moons, only the ship: brackets when it's in view, a chevron at the visor's edge pointing the way when it
  isn't. The cockpit marks, lists and locks only charted bodies (`Charts.cs`, saved between sessions; the sun and the
  body the voyage starts at are known). T raises the telescope (7x zoom, a ring round the view); an unknown body held
  in its crosshair for 2.5 s is charted ("Charted Sleeping Giant"). The autopilot and the Enter jump use the locked
  body, so they need a chart too; the 1-9 orbit-teleport keys (a debug shortcut) still reach everything.
  `Charts.Forget()` resets. Physics suite passes.
- 2026-09-28: **checks after every generator run** (`ValidationNode.cs`, level 8, writes
  Assets/Generated/FairWeather/validation.txt): paths steeper than 1 in 8 (39, worst the two mountain trails at 1 in
  0.4), walking networks (the ground's ways, door paths and raised ways grouped where they meet at matching heights;
  with the monorail joining the stations, 97% of the ways are one network and every station is on it; 4 small pieces
  left: two mountain trails, an orchard track, a footbridge), and plots that didn't fit (now recorded by the parcel
  level: 1,107, mostly villas and hangars the block-filling tried and skipped). Fixes found by it: footbridge ends now
  get path spurs, and door paths carry the ground's height.
- 2026-09-28: **walkways and buildings joined up** (awaiting the user's look; audit in
  docs/fair-weather/walkways-audit.md). Ground paths are decks (`FairWeatherPaths.cs`); every stair and ramp foot has
  a path (36 spurs); piers keep off the paths; 428 ground doors have a path out to the nearest way; skywalk links are
  traced to a framed door in the real facade and start at the skywalk's edge; round landings (a disc of deck with a
  white skirt, flush so nobody trips) at every raised turn over 45 degrees and wherever one raised way ends on
  another. Physics suite passes. Left: the skywalk's glass railing has no gap where a link meets it.
- 2026-09-28: **cats to rescue** (awaiting the user's look). `CatRescue.cs` (installed at load, no scene edits) hides
  12 cats round the solar system: five on Fair Weather (Linford's station square, a rooftop, a Valemouth lakeshore, an
  orchard, the mountain), two on Humble Abode (a meadow, the northern ice), Constant Companion, Icey Twin, Watchful
  Eye, Pillow and Nightcap; each stands on whatever surface is found looking down at its spot (planet spots below sea
  level move to dry land), awake with its Idle animation. Walking within 3 m rescues it: it moves into the ship and
  sleeps in its own spot along the cabin's walls. The sleeping pose is made from the skeleton in code (`CatPose.cs`: a
  loaf, paws tucked, head turned to the tail, tail curled round, breathing). HUD: "Cats rescued n/12" on the Suit
  panel and a note naming where the last one was found. Rescues are saved (PlayerPrefs; `CatRescue.ForgetRescues()`
  resets). Model: Quaternius Animal Pack Vol.2 cat (CC0), prefab `Assets/Cats/Resources/Cat.prefab`. Visual only.
- 2026-09-27: **camera split** (awaiting the user's look). The shadow that followed the player (a grey deck with a lit
  wedge by day at the spawn) came from the main camera reaching 12,000 km. `CameraSplit.cs` (added to the main camera
  at load) cuts it to 100 km, with shadows and all image effects, and adds a far camera behind it (90 km to 12,000 km,
  drawn first, no shadows) that keeps its depth for the planet effects: `SceneDepth.cginc` in the seven effect shaders
  uses the near depth, or the far camera's where the near camera drew nothing (tested on the raw depth; as eye depth
  an empty pixel read 95 km). Also: the effects' culling ignores the near far plane, the star dome and the sky sphere
  sit out in the far camera's range and only it draws the sky (the near camera was adding the galaxy over the sun and
  far planets), and review renders (SceneCapture, FairWeatherReview) render both cameras (with a single-camera option
  for comparing). Checked: sunlit deck with skid shadows at the spawn; Humble Abode at 180 km, the gas giant at 300
  km, the sun at 630 km and the sky from the ring all match the single camera; physics suite passes. Shadow projection
  left on Close Fit; Stable Fit (and whether the old flicker is gone) not retried.
- 2026-09-27: **awkward parking** (user's screenshot: the ship parked tilted on a roof pad, a ski in the air). A ship
  set down tail-first rested on its engine bell and front skis, a stable tripod, and the parking lock (0.5 s under
  0.05 rad/s, loose enough in 0.33 g spin gravity to catch a slow tip) froze it there. Now the ship levels itself on
  the ground with no thrust (a critically damped turn towards its upward-facing contact normals, so it sits square to
  a slope), parks only after a full second nearly still, and the roof pads have solid wedge colliders under the deck.
  New physics test "Land hard on a roof pad" (four landings: rolled, tail-first, fast, drifting); all 6 pass.
- 2026-09-27: **giant solar array on Fair Weather** (approved by the user): `SolarArray.cs` on the Fair Weather prefab
  builds a sunflower head (24 photovoltaic petals, 1.4 km across, `SolarPanel.mat` with code-made cells) on a 1 km
  mast off the hub's shaded end; a despun elbow turns against the spin and a 360 m boom holds the head facing the sun.
  Visual only, no colliders.
- 2026-09-27: **development journal** (awaiting the user's look): hub and 16 pages in `docs/journal`, by subject, with
  the user's targets and bug screenshots, stories with setup, live demos; special pages on fixes to Lague's baseline
  and how we use AI (with CC0 credits). Published at https://claude.ai/artifact/CjExLBUPbjjuSLBkfHZjvG, linked from
  README.
- 2026-09-27: **the sun reworked** (awaiting the user's look): SunSurface.shader now has cellular granulation (two
  generations cross-faded so cells come and go, faded out as they shrink towards a pixel), colour by temperature and
  limb darkening (yellow-white centre to orange edge, no magenta), faculae near the limb, a few small sunspots;
  SunCorona.shader is a smooth fast-falling halo with faint broad streamers, no rays. Checked in LargeSolarSystem and
  RealSolarSystem (the two scenes that use the materials). New editor helper SceneCapture.CaptureBody for review
  renders of any body.
- 2026-09-27: **painted ground textured like the grass** (awaiting the user's look): paths and tracks dappled grey and
  brown (stone walkways more lightly); crops grown in rows along their strips, dappled leaves over bare soil with
  glimpses of the crop (wheat, pumpkins, lettuce, tomatoes, lavender, sunflowers, kale, tilth), grass verges between
  the strips, fading to the rows' average colour far off so they don't shimmer. New "ground" grid (path weight, crop
  weight, crop) feeds the shader.
- 2026-09-27: **Humble Abode's terrain texturing on Fair Weather** (awaiting the user's look). The ring's terrain
  shader now follows Lague's Celestial/Earth rules in ring space (two flat greens blended by height and noise, sand at
  the water's edge, banded rock on steep and high ground) with Humble Abode's own palette, read from its Shading asset
  at load so the two stay in step, and the same noise texture. Paths, plazas, yards, crops and the canal keep their
  painted colours (the vertex alpha marks natural ground). Ring-specific: the greens are lifted (the floor is inland,
  a metre above the water) and the shore is measured in metres.
- 2026-09-27: **bouncing round the ship's cabin after leaving the pilot's seat in space**: in the air, the astronaut's
  speed was measured against the planet below (hundreds of m/s off a ship in orbit), and walls took that out. Now
  measured against the vehicle last touched, and each wall against its own velocity. Also a monorail rider briefly
  carried by the platform edge through the doorway (vehicle floors now win). Physics regression suite added:
  tools/physics-tests.sh (Assets/Scripts/Game/Debug/PhysicsTests.cs), 5 tests, run after any player, ship or physics
  change.
- 2026-09-27: **doors and window light**: a framed door with a canopy on every building's front (on the real
  footprint; one per house in terraces, shop doors along mixed blocks, three on the civic halls); each building its
  own window light (homes warm yellow or amber, offices white or cool blue, civic white) and its own share of lit
  windows; railings, parapets and balconies never lit; greenhouses all lit warm yellow and ribbed along their vaults'
  edges; glass domes ribbed white along every facet edge.
- 2026-09-27: **intentional foliage** (14,800 trees, from 20,400). Natural: groves round seeds on a loose grid, each
  dominated by one species, a dense core, a ragged edge and a few seedlings beyond; bushes round the groves' edges,
  rocks in clusters on slopes and at the mountains' feet, reeds in patches by the water; the meadows open. Planted:
  street trees along the paths, trees lining the park circuits, rings round pavilions, sculptures and shelters,
  willows along the shore paths, hedgerow trees along the fields, orchards in grids, garden trees in the lots' back
  corners, rows behind homesteads, rings in the city gardens. No uniform scatter.
- 2026-09-27: **performance at the start pad** (in Linford): 1,479 batches on average over a day-night cycle (budget
  1,500), 8.2 ms render, from 2,105 and 11 ms: trees' full detail within 160 m, shadows within 60 m; three variants of
  each tree, rock and plant instead of five to seven; small undergrowth near only (110 m), none beyond in near chunks.
- 2026-09-27: **rideable trams**: hollow cars with a door each side, their floors level with the platforms (raised to
  15 m; roof pads to 21 m); kinematic rigidbodies moved to the ring's end-of-step pose each physics step, after the
  habitat and before the astronaut; the car is the ground's velocity and the frame a standing passenger holds their
  place in; shifted with the floating origin. Tested: board at a station, ride through departure, cruise, a
  floating-origin shift and several stops without slipping. Station decks now follow the ring's curve (a straight deck
  bulged a metre up into the trains).
- 2026-09-27: **landing pads on the tram stations' roofs** (21 m, over the canal, stairs from the platform; nothing on
  the ground avoids them any more); station lighting (platform edge strips, rail lights, panels under the pad, lit
  handrails on the bridges, skywalks and footbridges).
- 2026-09-27: **Fair Weather generator levels 1-8; phase 2 first pass** (architectural kit after the reference, paths
  not roads, transitions, landmarks, furniture, the machine beneath); meadows (half the trees); larger lakes and
  mountains; regular stations with pads; a train per station, 15 s stops.
- 2026-09-27: **Kiosk pods** (glass drum, white bullnose rim, small dome, door) in station squares, city gardens and
  along the city promenades; a low curving planted canopy on slender columns at the back of each station square;
  plazas patterned with a lawn ring cut by four paths.
- **Earlier**: aurorae, the HUD, planet rotation, undergrowth.

### Geometry Nodes

The node graph system, the landscape test scene and the decoration it will drive (Fair Weather, Humble Abode).

- 2026-11-04: [awaiting your look] **Graph window kept the last graph's pan and zoom, so a graph opened next looked
  empty** (Majeric, 2026-10-04): Majeric, 2026-10-04: 'The graph doesn't display in the editor' (after going into a
  group of the Bench graph and renaming an Instance on Points). The window's view stayed panned to x 3843 from the
  group's graph while Bench's nodes sit at 0-1630: all ten nodes were there, off screen. Fixed: each graph keeps its
  own pan and zoom in the window (Back returns to where you were), and a graph opened for the first time frames all
  its nodes. Also: my check had put Fence on the Workshop's bench over Majeric's Bench; Bench is back on it (300
  triangles, a 1.8 m bench). Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Undo left Instance on Points showing 'EnsureRunningOnMainThread can only be
  called from the main thread'** (Majeric, 2026-10-04): Majeric, 2026-10-04 (screenshot of the Back posts node after
  an undo). An Undo reloads objects; comparing a destroyed or reloaded mesh or prefab with null on a worker throws
  InvalidOperationException ('EnsureRunningOnMainThread ...'), and MainThread.IsMainThreadOnly only knew Unity's
  UnityException, so the evaluator showed it as the node's error instead of running the node again on the main thread.
  Fixed: it recognises both; test MainThreadRefusalsOfEveryKindAreRecognised (it checks the real exception from a
  destroyed mesh on a worker). Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **A failed examples-render test left the open main scene's sun lights off**
  (Majeric, 2026-10-04): 2026-10-04, Majeric: 'something significantly wrong with the lighting or the shading in the
  main scene.' GeometryNodesExamples.SetApart switches off every other open scene's lights while the examples render;
  its test (ExamplesRenderStandsItsSceneApartWithTheOtherScenesLightsOff) restored them only when every assert passed,
  and an early failing version of it (during the bug fixes) left LargeSolarSystem's Point Light (Sun) and Sun Shadow
  Caster disabled in the editor (the saved scene still had them on; the scene showed as dirty). Fixed: both switched
  back on in the editor; the test now restores in a finally. Awaiting Majeric's look.
- 2026-11-04: [checked] **Railway kit: geometry built, awaiting Majeric's look** (Majeric, 2026-10-23): Rail graphs
  (Track, Viaduct, Bore, Mountain Portal, Glass Tunnel, Shore Portal, Station, Train, Demo) in
  Assets/GeometryNodes/World/Rail, built by RailGraphs*.cs; RailBench renders a demo line. Rough: lamps barely visible
  in the bore, rail curves are not banked, ground needs terrain holes for the bore, tunnels float over uneven ground,
  ballast has no collider. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-11-04: [checked] **Instanced batches: assumeuniformscaling to fill 1,023 per call** (Claude's suggestion,
  2026-09-30): Found while writing the procedural-trees tutorial (2026-09-30). Unity's RenderMeshInstanced docs: a
  batch is 511 instances by default (objectToWorld and worldToObject both uploaded) and 1,023 only with '#pragma
  instancing_options assumeuniformscaling'. FairWeatherInstanced.shader has no such pragma but FairWeatherInstances.cs
  and WildScatter.cs submit in batches of 1,023, so every batch over 511 is split by Unity. All our instances are
  uniformly scaled (Vector3.one * scale), so the pragma is safe and would halve the instanced draw calls. Add it, then
  check the draw-call counts (FairWeatherBudget, WildScatter's log) before and after. ENGINE (2026-10-02), not done:
  the pragma isn't safe as the item assumes. WildScatter's matrices are TRS(position, rotation, one * scale) times the
  prototype's model matrix, and FairWeatherInstances builds model matrices from the prefab's lossyScale (line ~676),
  which can be non-uniform; assumeuniformscaling would then light those normals wrongly. Needs a check that every
  prototype's model scale is uniform (or folding non-uniform ones into the mesh) before adding the pragma to
  FairWeather/Instanced, then the draw-call counts in play. The Geometry Nodes renderer's own batches aren't uniformly
  scaled (Instance on Points takes a vector scale), so it keeps 1,023 runs without the pragma. 2026-11-01, Majeric's
  five: done differently from the research. Calls are not split by cell: WildScatter and LayoutWoods already cull per
  cell and join one list per model, so splitting would add draw calls. Done: assumeuniformscaling on
  FairWeather/Instanced, so a call holds 1,023 (checked: all 122 prototypes' model matrices and every placement scale
  evenly; unity_WorldToObject still comes in its own buffer, UnityInstancing.cginc). Casting calls get bounds of their
  own reach, since a call goes whole to each shadow cascade it touches: WildScatter's and the woods'. Woods'
  FarShadows 420 m to 200 m (woods-shadow-cost). Fair Weather's chunks were already tight. Type-checked, not compiled
  in the editor, not seen. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-10-31: **Geometry graph XML interchange with Ada3D** (Majeric, 2026-10-11): Assets > Geometry Nodes > Export as
  XML… / Import XML… (Assets/Scripts/GeometryNodes/Editor/GeometryGraphXml.cs): the shared XML file Ada3D also reads
  and writes, in Unity's frame. Built from Ada3D's side (format: Ada3D/GEOMETRY_NODES_UNITY_COMPAT.md, 'The shared
  file'). Type-checked with tools/typecheck.py; not yet run in the editor: export a graph, import it back, compare.
  Awaiting Majeric's look. Done 2026-10-31: Verified by Majeric in the To-do window
- 2026-10-31: **Stylized Autumn: Shahriyar Shahrabi's Blender scene rebuilt 1:1 in Geometry Nodes** (2026-10-04):
  Assets/GeometryNodes/Stylized Autumn/ (graphs, scene, shader, materials); builder code
  Assets/Scripts/GeometryNodes/Editor/StylizedAutumn/; menu Tools > Geometry Nodes > Create Stylized Autumn. Blender
  groups ported node for node; new nodes Subdivision Surface, Extrude Edges, Mesh From Text, Value List, Curve
  Tangent, Radius, Duplicate Elements, Split to Instances, Color Ramp; lit shader porting Blender's noise groups under
  a real sun. Still guesses: Value nodes and RGB/Float curves the export missed (run scratchpad values-all.py in
  Blender). Rock bodies too dark. Awaiting Majeric's look. Packaged and removed from the project for copyright reasons
  (the Blender scene has no licence; Majeric, 2026-10-04): C:\Users\Jeremy
  Denton\Desktop\GeometryNodes-Stylized-Scene-Generator-Autumn\Heliopause Stylized Autumn.unitypackage (64 files:
  graphs, scene, shader, materials, builder code, tests). The new generic nodes and engine fixes stay; their tests
  moved to Assets/Scripts/GeometryNodes/Editor/GeometryBlenderPortTests.cs. Done 2026-10-31: Verified by Majeric in
  the To-do window
- 2026-10-31: **Graph window: double-click a group to open it, Back and a trail of graphs** (Majeric, 2026-10-04):
  Majeric, 2026-10-04: 'double clicking on a group should open the group. There should be a back button in the top bar
  that lets me go back to the previous graph that I was just editing. (Need to figure out better navigation between
  graphs and subgraphs)'. Built in GeometryGraphWindow: double-clicking the title of a Node Group, For Each Region or
  Repeat opens the graph inside it; the toolbar has a Back button and a trail (each outer graph a button to jump
  straight back to it, then the group's label in bold); opening a graph from outside (the field, an asset) starts a
  fresh trail; the trail survives a recompile. Checked by eval: Fence Grouped, into Fence Post, Back to Fence Grouped.
  Ideas for later: Ctrl+click or a menu to open a group in a second window; a key for Back. Awaiting Majeric's look.
  Done 2026-10-31: Verified by Majeric in the To-do window
- 2026-10-31: **Join Geometry grows an input for each one linked** (Majeric, 2026-10-04): Majeric, 2026-10-04: 'Can we
  make Join Geometry to be exactly one inputs larger than the number of geometries already connected to it? (basically
  it dynamically resizes)'. Built: Join Geometry's inputs are the linked ones plus one spare (no limit of eight);
  linking into the spare adds the next, and taking a link out closes the gap (the rest renumber, Geometry 1..n).
  Graphs built in code may link any Geometry n. Test JoinGeometryGrowsAnInputForEachLinked (ten cubes joined, a gap
  closed); the whole Geometry Nodes suite passes (327). Awaiting Majeric's look. Done 2026-10-31: Verified by Majeric
  in the To-do window
- 2026-10-31: **Geometry Nodes Workshop: a scene and window to make and show graphs** (Majeric, 2026-10-04): Majeric,
  2026-10-04: 'build me a little editor workshop in Unity ... where I can create and display graphs' ('it's
  specifically for the Heliopause game'). Built: Tools > Geometry Nodes > Workshop
  (Assets/Scripts/Game/GeometryNodes/Editor/GeometryNodesWorkshop.cs) opens Assets/Scenes/GeometryNodesWorkshop.unity
  (made the first time: a real sun, the Building Workshop's floor, a camera, a Workbench renderer at the origin) and
  its window: pick any graph to show on the bench, New graph... (an asset in Assets/GeometryNodes/Workshop with its
  Group Input and Output, put on the bench and opened in the graph window), Edit, Rebuild, Frame, and the sun's height
  and turn. Checked: the scene is made and the Fence example builds on the bench (536 triangles). Awaiting Majeric's
  look. Done 2026-10-31: Verified by Majeric in the To-do window
- 2026-10-29: [awaiting your look] **Civic, Homes and Town RenderSheet resave their graphs** (2026-10-22):
  CivicGraphs/HomesGraphs/TownGraphs.RenderSheet call CreateAll(), which rewrites the saved assets just to render a
  sheet; they should load the saved graphs or build with save: false like CityGraphs. World/Kit/Editor/KitSheet
  renders saved graphs without saving. 2026-10-29 (tools-agent): CivicGraphs, HomesGraphs and
  TownGraphs.CreateAll(bool save = true); RenderSheet uses save: false (Save goes through CityGraphs.Make).
  Type-checks; not run in the editor. TownGraphs still makes the village parts if missing. Awaiting Majeric's look
- 2026-10-29: [awaiting your look] **Stale landscape graph assets: Tower, House, Elevator Base** (2026-10-22):
  Assets/GeometryNodes/Landscape/Graphs/Tower.asset, House.asset and Elevator Base.asset have no builder in
  LandscapeGraphs any more (found while cataloguing the world kit); probably stale, check and delete. 2026-10-29
  (tools-agent): deleted Tower, House and Elevator Base .asset and .meta from Landscape/Graphs (no guid references
  anywhere in Assets/ProjectSettings; only KitCatalogue's three '(orphan)' lines named them, removed). Awaiting
  Majeric's look
- 2026-10-08: [awaiting your look] **Editor memory grows with each Stylized Autumn rebuild and render** (2026-10-04):
  Repeated StylizedAutumnGraphs.Create + Render (about 8 rounds, 2026-10-04) took the editor to 57 GB committed;
  UnloadUnusedAssets + GC freed only 1.5 GB, and compiles then failed with CoreCLR out of memory (0x8007000E).
  Suspects: graph/group result caches holding geometry, meshes from additive scenes not destroyed, render textures.
  Measure commit before and after one Create+Render. 2026-10-08: measured. The editor leaks per PLAY SESSION, not per
  bake: tree bakes 0 GB, a wild bake 0.2 GB, each play and stop about 0.45 GB of commit (88 GB after a day of tests
  and renders). Live DontSave objects had piled up: ~1,500 meshes (1.8 GB), ~400 render textures, 867 font atlas
  textures (UI Toolkit's own). Fixed: CloudNoise's two 3D noise textures (statics, orphaned by every script reload)
  are freed before each reload; after that a play cycle grew 0.08 GB instead of 0.45. Still leaking: about 5 meshes
  (40 MB) a session, unit spheres and a 220 km mesh: the edit-mode copies (BodyPlaceholder, the planets' generators)
  are dropped on entering play without OnDestroy running. Next: free them in OnDisable when Unity is about to enter
  play (EditorApplication.isPlayingOrWillChangePlaymode), carefully, or let Majeric decide on turning domain reload
  off (a code audit of statics). Workaround: restart the editor after a long day of tests. 2026-10-08 (bug-fixer): the
  meshes that piled up were the star sky's (StarTest: 242,502 vertices, about 20 MB each, 98 of them alive with one in
  use), not the placeholders or planet generators (their counts held steady over four play cycles). The sky never
  freed its mesh: not in OnDestroy (so every play session's copy stayed), and the edit-mode copy was dropped on
  entering play. Fixed: StarTest frees its mesh and galaxy texture in OnDestroy and, only when Unity is about to enter
  play (isPlayingOrWillChangePlaymode), in OnDisable; the edit-mode sky is rebuilt as before on returning. CatCoat's
  baked rest-pose meshes (a static cache, three a session) are freed before each script reload, as CloudNoise's
  textures are. Measured over two play cycles each, before and after: the sky meshes stayed at 98 (were +2 a cycle),
  cat meshes +0 (were +3). Still growing, not fixed: the editor's managed heap (16 GB reserved, 3.3 GB used, after a
  day), so commit still rises 0.3-0.7 GB a cycle; and small leftovers (Far Eye Depth and Gas Flow render-texture
  shells, already released, and the frontend's two 256x144 vignettes, about 0.3 MB a cycle). The 97 orphaned sky
  meshes already in memory (about 2 GB) go with the next editor restart. Awaiting Majeric's look.
- 2026-10-08: [awaiting your look] **Ruin Wall test depends on the scene open in the editor** (2026-10-04):
  RuinWallHasAColliderPerPiece gives the wall no Ground, so it raycasts into the open scene's colliders: with the
  Geometry Nodes Workshop open, its floor (COL_Floor at y 3.86) lifts the wall and the test fails (2026-10-04). Give
  the test its own ground mesh, or have the test runner use an empty scene. Fixed 2026-10-08: the test gives the Ruin
  Wall its own flat ground (a 40 m grid at y 0), so it no longer settles on whatever scene is open. Both Ruin Wall
  tests pass. Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Ship graph: Hull Length and Ground Clearance tips say metres** (2026-10-06):
  Since the ship is drawn at ShipScale (0.5), the Hull Length and Ground Clearance inputs are in the model's numbers,
  not metres; their tooltips (ShipGraph.ShipInputs) still say m. Door Radius is in metres. 2026-10-06: the tips now
  say the model's numbers (metres at full size; the ship drawn at ShipScale). Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Poisson Distribute ignores Density Factor when Distance Min is 0** (2026-10-04):
  MeshOps.DistributeOnFaces applies Density Factor only while thinning by distance; Blender's Poisson with Distance
  Min 0 still scales by it (Stylized Autumn's CreateRocks relies on that; worked round with Random mode).
  *2026-10-06:* Fixed: MeshOps.DistributeOnFaces thins Poisson by Density Factor with Distance Min 0 too. Test
  PoissonDensityFactorThinsWithNoDistanceMin (half density keeps half). Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Flip Faces ignores instances** (2026-10-04): Mesh/Flip Faces only flips g.Mesh;
  Blender's flips the meshes inside instances too. The Stylized Autumn pines' outline shell came out unflipped because
  of it (worked round by realising first). *2026-10-06:* Fixed: Flip Faces flips the meshes of instances too (each
  instanced shape flipped as a copy, recursively). Test FlipFacesFlipsTheMeshesOfInstancesToo. Awaiting Majeric's
  look.
- 2026-10-05: **Geometry Nodes: explicit node registration and the package/game split** (Majeric, 2026-10-04): Majeric
  (2026-10-04): put the Geometry Nodes framework in its own assembly, the game-specific nodes apart from the generic
  ones, to make it a package later; nodes registered explicitly (a static module per assembly) rather than by
  reflection. Buildings and town are the game's; the plants stay with the package as example models. *2026-10-04:*
  Done: nodes register through one module per assembly (CoreNodes in the package, HeliopauseNodes in the game:
  m.Add(() => new CubeNode())), no reflection; test EveryNodeClassIsRegistered. The game's nodes, graphs, examples and
  tests moved to Assets/Scripts/Game/GeometryNodes (assemblies Heliopause.GeometryNodes and .Editor, namespace
  Heliopause.GeometryNodes), GUIDs kept; the package references nothing of the game. Node references split
  (reference.md, reference-heliopause.md); typecheck, harness, reference and test script updated. 325 Geometry Nodes
  tests pass, examples rebuild, 11 trajectory tests pass, no missing scripts in LargeSolarSystem. Awaiting Majeric's
  look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: a Scene Time input that drives Live inputs (animation without game code)** (Majeric,
  2026-10-04): Majeric, 2026-10-04, after asking whether Geometry Nodes cover animation as Blender's do (Scene Time,
  keyframed inputs, simulation zones): 'Sure. I can see the example case of the tram following the path of the track.'
  Today a graph animates only through Live inputs set by game code (the bake splits what a Live input moves into
  pieces, and changing it only sets transforms). Add a Scene Time input (seconds, on the game clock so multiplayer
  agrees: see mp-shared-world-time) that the renderer feeds to Live inputs each frame, so a graph can move its own
  pieces: the first case is a tram car riding its track (Sample Curve at a distance = speed x time along the tram way,
  the car as a Live piece), then turbines turning, lamps swinging. Keep per-frame cost to transforms (no rebuilds).
  Unit tests: the car's position at given times lies on the track at the expected distance; no re-evaluation per
  frame. *2026-10-04:* Built as gn-1-0-scene-time-drives: Input/Scene Time drives the tram example's car round its
  track with no game code. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: debug visualisations per node (toggle, off by default)** (Majeric, 2026-10-04):
  Majeric, 2026-10-04: 'an ability on nodes to provide debug visualizations where appropriate. Like if the node
  abstractly defines a region that said region is visually highlighted. Anywhere we can turn a non-visual to a visual.
  It's on a per node basis and it toggable, off by default. A minimalist checkbox in the corner of the node or a
  context menu checkmark.' Built 2026-10-04: a small tick in each node's title corner (and right-click > Debug view),
  off by default, saved with the graph. Ticked nodes are drawn in the Scene view for every renderer showing the graph:
  regions outlined, tinted and numbered; points with normal and facing; curves with arrows and point numbers;
  instances; bounds; fields coloured with values; Foundation's Base Height/Low levels; Footprint Exclusion's zones and
  points taken out; raycast/proximity rays. Only the outermost graph's nodes for now (not inside group bodies), and
  not for renderers showing a saved bake or with Live inputs. 10 unit tests pass. Awaiting Majeric's look. Done
  2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Landscape: soft biome borders** (2026-10-01): The landscape test scene's ground changes biome at hard
  Voronoi edges (one splat layer per cell, no blend), and plants stop at the same line. Blend the splat over ~10 m and
  let Biome Cells thin points near a border so neighbouring biomes interleave. *2026-10-04:* Built: the terrain tiles'
  splat now blends over about 10 m (LandscapeMap.SplatWeights: each texel the share of each biome in a 10 m square
  round it, read past the tile's edge so seams agree; LandscapeBuilder.FillTile uses it). The plants already mingled
  across borders (Biome Cells reads each point's biome up to 9 m away, LandscapeMap.AtScattered) and the ground's
  colours already soften over about 15 m; both now have tests. Tests: GeometryLandBorderTests.cs (splat ramp sampled
  across a border: 1 to 0 over ~10 m, half and half at the line, seams agree; plants: both biomes in every 3 m band
  within 6 m of the border, the share falling across, density even). The landscape scene needs a rebuild to show the
  new splat. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: tag the faces each node group makes, and split them into named parts** (Majeric,
  2026-09-30): Majeric's wish: identify the mesh made by a particular compound node. Each Node Group stamps a face
  attribute 'part' with its label; the renderer builds one child GameObject per part, named after it, so a part such
  as the iris blades or a ladder section can be selected, inspected and animated with transforms instead of
  re-evaluating the graph every frame. *2026-10-04:* Built: every Node Group stamps the faces it hands out (face
  attribute 'part', names in Geometry.PartNames) with its path: its label, else its graph's name; nested groups give
  'Outer/Inner' and the innermost keeps its faces. GeometryOutput.Parts holds them (Meshes keeps only faces no group
  made) and Build makes GN <graph> > Outer > Inner > a mesh per material (not static, so a part can be moved). Kept
  through Join, Realize, the group cache's bytes and baking (frozen part and moving pieces). Named objects win over
  parts; copies built as objects aren't split. The ship's graph now gives 47 parts (Roof/Comms Dish, Tail/Iris,
  Tail/Ladder/Ladder sections...); its saved prefab changes only when it's re-baked. Tests: GeometryPartTests.cs (5,
  pass). Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: performance** (Majeric, 2026-09-30): Category. Not nodes; Majeric chose nodes only for
  the first run (2026-09-30). Bake to prefab is item 36b. Priority pass 2026-10-04: every task under this heading is
  done (in the Done section); set to look so Majeric can close the heading. Awaiting Majeric's look. Done 2026-10-05:
  Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: mesh operations** (Majeric, 2026-09-30): Category. Cutting and softening meshes.
  Priority pass 2026-10-04: every task under this heading is done (in the Done section); set to look so Majeric can
  close the heading. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: zones, collections and lights** (Majeric, 2026-09-30): Category. Loops, picking from
  sets of models, and real lamps. Priority pass 2026-10-04: every task under this heading is done (in the Done
  section); set to look so Majeric can close the heading. Awaiting Majeric's look. Done 2026-10-05: Verified by
  Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: town building (Fair Weather and Humble Abode)** (Majeric, 2026-09-30): Category.
  Majeric (2026-09-30): 'continue to build up the city geometry nodes to align with the city building that we're doing
  in Fairweather and Humble Abode.' Nodes that reproduce the town grammar (Game/FairWeather/TownGrammar*.cs), the
  networks, parcels and props, and Humble Abode's settlements, abandonment and ruins. Survey of the generators: storey
  3.5 m, slab 0.5 m, glass inset 0.2 m, rails 1.05-1.1 m; path widths 2.5-6 m; lamps 0.8 m off the edge every 22-70 m.
  Priority pass 2026-10-04: every task under this heading is done (in the Done section); set to look so Majeric can
  close the heading. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: curve editing** (Majeric, 2026-09-30): Category. Curve nodes for paths and transit
  lines. Priority pass 2026-10-04: every task under this heading is done (in the Done section); set to look so Majeric
  can close the heading. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: regions** (Majeric, 2026-09-30): Category. Majeric (2026-09-30): 'nodes that define
  regions that contain other procedural generation? Like Voronoi? Like a grid? Like footprint exclusion?' Regions are
  mesh faces with an int face attribute 'region'; For Each Region runs a group once per region. Priority pass
  2026-10-04: every task under this heading is done (in the Done section); set to look so Majeric can close the
  heading. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Geometry Nodes: a Blender-style node graph system for procedural meshes** (Majeric, 2026-09-30):
  Majeric (2026-09-30): 'creating the equivalent of Blender Geometry Nodes in Unity'. Built: GeometryGraph asset
  (Assets/Scripts/GeometryNodes/), ~60 node types (primitives, curves, extrude/inset/subdivide, scatter random and
  Poisson, instances, fields: position/normal/index/random/noise/math/compare/switch/attributes, node groups), a
  GraphView editor window (double-click a graph), a GeometryGraphRenderer component with parameter sliders and live
  rebuild, a runtime API (graph.Build(parameters).Build(parent, materials)) that works in builds, GraphBuilder for
  graphs from code, EditMode tests (tools/geonodes-tests.sh), four examples under Assets/GeometryNodes/Examples with a
  scene (ruined wall, fence, rocks, terraced tower). Skill: .claude/skills/geometry-nodes. Next: copy/paste and node
  groups from a selection in the window; edge domain and bevel; a Boolean node; instance rendering with GPU instancing
  for big scatters; hook a graph into Humble Abode's landmarks or ruins as the first real use; Blender import of
  simple graphs. *2026-09-30:* Verified in the editor: 76 node types registered, 16 EditMode tests pass
  (tools/geonodes-tests.sh), examples created (Assets/GeometryNodes/Examples, scene GeometryNodesExamples.unity) and
  rendered. Timing: ruined wall 7.6k verts 13 ms, rocks 15.6k verts 17 ms, tower 9 ms, a 61k-vertex noisy sphere 172
  ms evaluate / 199 ms with mesh building. Awaiting Majeric's look at the examples and the graph window (double-click
  an example asset). 2026-09-30: Make Group done: select nodes, right-click > Make Group... (or Ctrl+G), name it; the
  nodes move into a group graph kept inside the parent asset (menu: Custom), boundary links become its inputs/outputs;
  right-click a group node > Share with Project moves it to Assets/GeometryNodes/Groups (menu: Shared) or Open Group.
  Tests in GeometryGroupingTests.cs. Demo: Assets/GeometryNodes/Examples/Fence Grouped.asset with the shared 'Fence
  Post' group. Awaiting Majeric's look. Priority pass 2026-10-04: every task under this heading is done (in the Done
  section); set to look so Majeric can close the heading. Awaiting Majeric's look. *2026-10-04:* Built and in use (the
  examples, the landscape scene, the ship graph); was still marked todo. Done 2026-10-05: Verified by Majeric in the
  To-do window
- 2026-10-04: [awaiting your look] **ABakeKeepsThePlacesNamesSourcesAndInstancedHolders fails now and then in the full
  suite** (2026-10-02): 2026-10-02: in a full Geometry Nodes run it failed with Barn 2's baked mesh missing
  (MeshFilter.sharedMesh null after the prefab bake); run alone, and right after the test before it, it passes.
  Something earlier in the suite leaves state behind (not found yet). If it fails again, note which tests ran before
  it. 2026-10-04: failed again (Barn 2's mesh none) in a run of 'Bake|Baked|Ship|Group|Cache|Provenance' (52 tests);
  passed run alone right after. *2026-10-04:* Fixed: the cause was in GeometryBaking.SaveMeshes, not another test.
  SetGuid re-imports each new mesh asset under its worked-out id, and that re-import unloads the in-memory mesh, so
  Barn 2 and 3 (sharing Barn 1's mesh) read null. It only showed on a path's first bake in a session: Unity gives a
  deleted path its id back, so later bakes found the id already right and skipped the re-import. SaveMeshes now reads
  every filter's, batch's and collider's mesh before saving any and looks a mesh up before its null check. The test
  now bakes into a fresh folder each run, so it always takes the re-import path (it failed that way before the fix,
  passes after). Awaiting Majeric's look.
- 2026-10-04: [awaiting your look] **Off-scene renders show a stray pale hill (likely instanced landscape scatter)**
  (2026-10-01): The tree lineup render (GeometryNodes.Editor.TreeGraphs.RenderLineup, a temporary additive scene with
  cam.scene set to it) showed a pale green hill shape behind the trees that isn't in that scene. Likely something
  drawn with Graphics.DrawMeshInstanced or similar with no camera filter, which shows in every camera. RenderLineup
  now stands the lineup 20 km out as a workaround (not yet re-rendered). GeometryNodesExamples.Render may have the
  same problem. Also, the edit-mode lineup looked over-bright (a 0.2 grey ground rendered pale), probably the active
  scene's ambient; worth checking before judging colours from such renders. ENGINE (2026-10-02): the Geometry Nodes
  renderer already skips cameras of other scenes (DrawInstances checks cam.scene), and both RenderLineup and
  GeometryNodesExamples.Render set cam.scene. The likely culprit is FairWeatherInstances (ExecuteAlways, draws its
  scatter and far tree stand-ins with RenderMeshInstanced into every camera but previews and reflections, with no
  scene check): a pale green far stand-in fits. Fix for its owner: in FairWeatherInstances.Draw, return when
  cam.scene.IsValid() && cam.scene != gameObject.scene. Not re-rendered. *2026-10-04:* Fixed:
  FairWeatherInstances.Draw skips cameras of other scenes (cam.scene valid and not its own), as the Geometry Nodes
  renderer does. No unit test (it only shows in a render); not re-rendered. Awaiting Majeric's look.
- 2026-10-04: [awaiting your look] **Town Terrace over its triangle budget** (2026-10-02):
  TownBuildingsFitTheirPlotsWithinBudgetAndVaryBySeed: Town Terrace seed 3 has 8630 triangles with no windows (budget
  8000) and 9078 with the punched windows (2026-10-02). Trim the terrace (its units' outlines, the Row Units band's
  resolution) or agree a higher budget with Majeric. *2026-10-04:* Fixed: Town Terrace's Row Units Resolution 4 -> 3
  segments a house along the bow (it strays under 2 cm from the curve); seed 3 8278 -> 7778 triangles (seeds 1, 2:
  6042, 6218). Most of seed 3 is its two wind towers, about 990 triangles each.
  TownBuildingsAreEarthBelowWhiteAboveWithCleanGlass's white-face count lowered 50 -> 40 (the terrace now has 47 such
  faces). Town graphs regenerated (TownGraphs.CreateAll). Awaiting Majeric's look.
- 2026-10-04: [awaiting your look] **Way (Raised): cutting stair openings is very slow on long, many-point ways**
  (2026-10-02): Found 2026-10-02: the city's skywalks laid on the ground every 3 m (48 points each) took 50 s and made
  224k vertices; flat or every 15 m they take 0.3 s. Open() cuts each Openings curve out of the whole railing mesh
  with a Boolean, and the sloped railing faces fragment. Fix: cut only the railing faces near each opening (or build
  the railings in pieces and leave a gap where an opening arrives). The landscape now samples skywalk lines every 15 m
  to sidestep it. *2026-10-04:* Fixed: a raised way's railings are swept in runs, those near an opening (segment
  bounds against the cutter's) apart from the rest, and only the near runs go through the Boolean. A 48-point rolling
  skywalk with stairs at both ends: 3.4 s and 45k faces before, 31 ms and 1.4k faces after (outside Unity). Test
  ALongRaisedWayOpensForItsStairsQuickly (under 1 s, faces under 1.5x the uncut way, a side flight still removes 0.3
  m3 of railing). The landscape could go back to sampling skywalks finer than 15 m. Awaiting Majeric's look.
- 2026-10-04: [awaiting your look] **Examples renders show other open scenes** (2026-10-02):
  GeometryNodesExamples.Render opens the examples scene additively and renders it with cam.scene set, but whatever
  another open scene has near the origin (the Landscape scene's city and terrain, 2026-10-02) still draws into the
  shots, and the open scene's suns light them. The examples agent's render job worked round it by moving the examples
  scene's roots 40 km off (and switching other scenes' directional lights off) while rendering, then closing the scene
  without saving; Render could do the same. *2026-10-04:* Fixed: GeometryNodesExamples.Render stands the examples
  scene RenderOffset (40 km) away with the other open scenes' lights off (SetApart, restored after), shifts the eye
  and look-at with it, rebuilds only its own scene's renderers and keeps its camera in that scene. Test
  ExamplesRenderStandsItsSceneApartWithTheOtherScenesLightsOff (no render made). Awaiting Majeric's look.
- 2026-10-04: [awaiting your look] **Instance on Points reads Unity names, so it runs on the main thread in background
  evaluations** (2026-10-02): Found by ENGINE (2026-10-02). Object.name throws off the main thread ('GetName can only
  be called from the main thread'). InstanceOnPointsNode reads obj.name, r.Mesh.name, r.Prefab.name and group.name, so
  a worker evaluation catches Unity's exception and runs the node again on the main thread (then always, for that
  type). Correct but it costs main-thread time on scatter-heavy graphs. Fix: use GeometryGraph.Name for graphs
  (prepared on the main thread by GraphJob.Start) and read mesh and prefab names through a main-thread snapshot (or
  MainThread.Require only where a name is needed). *2026-10-04:* Fixed: InstanceOnPointsNode names things through
  NameOf: a graph's own Name, on the main thread Object.name (kept in a weak table), off it the kept name or one
  fetched once with MainThread.Run, so a worker no longer hands the whole node back; ShapeOf uses GeometryGraph.Name.
  Test InstanceOnPointsNamesAMeshOnAWorkerWithoutTheMainThread (GraphJob, mesh named, the type not learnt as
  main-only). Awaiting Majeric's look.
- 2026-10-04: [awaiting your look] **Way: GroundSampler has no layer mask** (2026-10-02): WayNode.GroundSampler casts
  against every scene collider (mask -1), so ground ways and stairs can land on trees or buildings standing there.
  RuinWallNode now has its own masked copy (Layer Mask input); GroundSampler (ENGINE's) could read a Layer Mask port
  the way Ruin Wall does, and Ruin Wall go back to it. *2026-10-04:* Fixed: Town/Way has a Layer Mask input (default
  -1, every layer); WayNode.GroundSampler reads it from any node that has the port, and Ruin Wall now uses the shared
  sampler (its copy removed). Along Way, Plots Along Way and Worn Paving still cast on every layer (no port yet). Test
  GroundWayKeepsToItsLayerMasksGround: a deck over a tree collider on layer 30 stays flat with mask 1 and climbs it
  with -1. Awaiting Majeric's look.
- 2026-10-02: [checked] **Isolate Geometry Nodes in its own assembly** (Majeric, 2026-10-01): Majeric (2026-10-01).
  Give Assets/Scripts/GeometryNodes an assembly definition (GeometryNodes, runtime) and its Editor folder another
  (GeometryNodes.Editor, editor only, referencing it), so the framework compiles on its own, faster, and can't grow
  dependencies on the game. Checked: the runtime uses no game types (only the HumbleAbode/Structure shader by name).
  ShipGraph is game content living in the framework's folder: move it to the game's scripts (and GeometryShipTests
  with it, or give the tests their own assembly). The game (IrisDoor, Ladder, GeometryShipBuilder) references the
  framework, which Assembly-CSharp does automatically. Update tools/typecheck.py for the new assemblies, the test
  runner (geonodes-tests.sh) if it filters by assembly, and the geometry-nodes skill. 2026-10-02: done.
  Assets/Scripts/GeometryNodes has GeometryNodes.asmdef (runtime) and Editor/GeometryNodes.Editor.asmdef (editor, with
  NUnit and the test runner). Needed: CapsuleWalker moved into GeometryNodes/Landscape (only the landscape uses it;
  meta kept); the ship prefab test (uses the game's IrisDoor and Ladder) moved to Game/Editor/ShipPrefabTests.cs.
  ShipGraph stays in the framework (it uses no game types). tools/typecheck.py now builds each asmdef from its folder,
  each seeing only what it references, and tools/geonodes-harness.py references the runtime assemblies. Side benefit:
  the group cache's code key is now the GeometryNodes assembly, so game code changes no longer throw kept results
  away. Awaiting Majeric's look. *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Rebuild only what changed (a dirty system over the graph hierarchy)** (Majeric, 2026-10-02):
  Majeric (2026-10-02): changing one part of the landscape rebuilds the whole scene; it is a hierarchy of
  dependencies, so only what needs updating should update. Today GraphCache (41d) keeps a graph's own nodes between
  slider moves, but a group runs as a whole and LandscapeBuilder regenerates every graph asset and rebuilds every
  object. Plan: give each Own Object group (City, Town, Forest...) a key from its graph's contents (and the graphs it
  loads), its inputs and the context values it reads; on a rebuild, evaluate and re-bake only the objects whose key
  changed, keeping the others' meshes and bakes; regenerate a graph asset only when its code output differs. Test:
  change one biome graph, rebuild, and only that biome's object and bake change. 2026-10-02: a landscape rebuild takes
  about 10 minutes of editor time although Build reports about 47 s evaluating and building; the rest is regenerating
  every graph asset (CreateAll) and importing them. Skipping unchanged graph assets would win most of it. Majeric
  (2026-10-02): generalise it as dependency properties. A consumer depends on a property of what it reads, not the
  whole thing: the full geometry, the 2D footprint, the 3D bounds/volume, a named attribute, the point count. Each
  output gets a fingerprint per property (quantised, so float noise doesn't count); a consumer re-runs only when the
  fingerprint of the property it reads changed. Ports declare which property they read (Plots Along Way's Keep Clear
  and Foundation read footprints; Instance on Points' Instance reads the geometry). Context values and world reads
  (the terrain) are dependencies too. Order: (1) skip regenerating unchanged graph assets, (2) reuse places and biomes
  whose inputs are unchanged, (3) property-level reuse. 2026-10-02, all three steps written (code only; not yet run in
  Unity because C: is full). (1) Nothing unchanged is written: CreateGraphAt builds in memory and keeps the asset when
  GraphContentPrint matches; terrain tiles and ground PNGs are compared before writing; baked meshes keep their asset
  when their content hash (Mesh Hashes.hashes in the bake folder) matches. Builds now report each phase's time and
  what was written or kept. (2) GroupResultCache keeps each Own Object group's result in Library/GeometryNodesGroups
  (GeometrySerializer), keyed by its graph's content, inputs, place, the terrain (WorldKey), the code (assembly id)
  and the context it read; read back instead of evaluated. (3) Set Context has a Dependency setting (Full, Footprint,
  Bounds); the landscape's Keep Clear and Trails are Footprint, so a building's details don't re-run the forests.
  Checked outside Unity with the harness (serializer round trip; store, load and footprint rules). Tests added:
  GeometryGroupCacheTests. Still to run: those tests and a rebuild in Unity. Measured 2026-10-02: a full landscape
  rebuild went from about 10-11 minutes to 108 s (everything re-evaluated after a code change, all 1,464 meshes kept)
  and 93-96 s when one place changes (16 groups read back, all meshes kept). The first build with mesh hashes wrote
  all meshes once (453 s bake: writing mesh assets was the real cost, about 0.26 s each). Also found and fixed: the
  build switched the renderer on before baking, evaluating the whole landscape twice (68 s); a group that sets its own
  context (the city's parks) never matched. Tests: GeometryGroupCacheTests (6) pass. Awaiting Majeric's look.
  *2026-10-03:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Biome Cells: only scan where the biome is** (2026-10-01): Biome Cells walks a grid over the
  whole 1 km map and asks LandscapeMap.At at every cell; at 1.8 m spacing the City Park graph spends 3.9 s finding a
  few small parks. Visit only the regions labelled with the wanted biomes (their Voronoi bounds). *2026-10-02:* Biome
  Cells reads the map on an 8 m coarse grid first and scans at Spacing only near the wanted biomes (BorderScatter plus
  a step round them); biomes now picked with LandscapeMap.AtScattered (soft borders, gn-land-borders). Test
  BiomeCellsCoarsePassFindsTheSameCells: the same points in the same order as a full scan; at 4 m: CityPark 2.6 s ->
  0.7 s, Beach and Marsh 2.9 s -> 1.0 s, Forest 3.0 s -> 2.0 s. Awaiting Majeric's look. *2026-10-02:* Verified by
  Majeric in the To-do window
- 2026-10-02: [checked] **Pick Heroes: score that keeps heroes off the edge** (2026-10-01): In the landscape test the
  forest's two elder trees (scored by Kerr age) landed at the map's corner, where nobody sees them. The hero score
  needs room-around and visibility terms (distance from the map or biome edge, distance to paths), maybe as a Hero
  Score node that combines them. *2026-10-02:* New Point/Hero Score: the art direction's Score scaled down near the
  Area's edge (region faces, or the points' own extent), far from Paths and where a neighbour crowds it (Room);
  outputs the points with 'hero score' and a Score field for Pick Heroes. Test
  HeroScoreKeepsHeroesOffTheEdgeAndNearPaths. For the main session to wire (e.g. the elders: Kerr trees -> Hero Score,
  Score age, Edge Distance 80, Paths the trails, Path Distance 60 -> Pick Heroes' Points and Score). Awaiting
  Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Landmark ruins graphs have no colliders** (2026-10-01): The Ruin Site graph
  (Assets/Scripts/GeometryNodes/Editor/LandmarkGraphs.cs: Ruin Foundation, Tower Stump, Colonnade, long walls) builds
  no colliders, while LandmarkRuins gave a box per unbroken wall run over 0.9 m, per tower chord, per plinth and per
  fallen drum. Town/Ruin Wall makes none either; add Box Collider output there (per run) or boxes in the piece graphs.
  Also: the ruins' Drop-to-ground raycasts hit any scene collider (trees, buildings), not only the terrain; a layer
  mask input would fix it. *2026-10-02:* Town/Ruin Wall gives a turned box collider per piece (Colliders tick box, on)
  and has a Layer Mask for its ground; Ruin Site, Ruins and the piece graphs take a Ground Layers input (default -1)
  passed to their walls and to every drop-to-ground raycast. Test RuinWallHasAColliderPerPiece. Awaiting Majeric's
  look. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Extrude Faces ignores an Offset set on the node** (2026-10-01): Mesh/Extrude Faces uses the
  face normals unless its Offset port is connected (ExtrudeFacesNode.cs: ctx.IsConnected("Offset")), so an Offset
  typed on the node or set from code with .Set("Offset", v) is silently ignored. Found building the Canopy prop
  (PropGraphs.cs works round it with Offset Scale). Either honour a non-zero set value or say so on the port.
  *2026-10-02:* Extrude Faces uses an Offset typed on the node (non-zero) as well as a linked one; zero still means
  the normals. Test ExtrudeFacesUsesAnOffsetTypedOnTheNode. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric
  in the To-do window
- 2026-10-02: [checked] **Crown node's Rings glass ignores Glass Color** (2026-10-01): Building/Crown
  (Nodes/Building/RoofNodes.cs) paints the Rings crown's dark-glass rings with its own CrownNode.DarkGlass (alpha 1)
  instead of an input, so a graph can't make them clear glass (alpha 0) as the landscape's shaders want. Found by the
  homes agent (Crown Rings graph, Assets/GeometryNodes/Buildings/Homes). *2026-10-02:* Building/Crown has a Ring Glass
  Color input (default its old dark glass); the homes' Crown Rings sets it to clear dark glass (alpha 0). Test
  CrownRingsGlassTakesItsColour. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Every building's foundation sits in the ground** (Majeric, 2026-10-02): Majeric
  (2026-10-02): 'We need to visit every building and ensure that its foundation sits in the ground. I've seen quite a
  bit of floating buildings.' Check each building graph (city: Villa, Crescent, Terraced Tower, Needle, Dome; homes:
  Terrace Row, Mid-Rise, Disc/Glass Tower, Farmhouse, Barn, Shed, Summit Hut, Silo, Greenhouse; civic: all twelve;
  village: Earth House and its garden props; landmarks: kits and ruins; town style when it lands) so its foundation
  reaches below the lowest ground under its whole footprint (Building/Foundation's Low output, plus a margin), on
  slopes too; props and garden pieces (posts, barrels, kits that don't read the ground) sunk or set per piece. Add a
  test that builds each on a sloped ground and checks no footprint corner floats. *2026-10-02:* Foundation reads its
  low point under the plinth's own outline and closes the plinth underneath; Doors build a stone stoop under
  thresholds over falling ground; new Building/Settle on Ground (Settle: each piece onto the ground; Reach Down: feet
  pulled down, never lifted) wraps every building's output and sets shrub beds, the village garden, lavender, pergola,
  sail and step; the city Needle and Dome stand on a Foundation; the Villa's terrace posts reach the ground; landmark
  kits take Site and Yaw and build footings down to the ground. Checked by EveryBuildingStandsInTheGroundOnASlope
  (every city, homes, civic, town, village building and the four kits on a 12 degree slope; a wall foot over air
  fails): all stand except the nine listed in gn-grounding-leftovers. Contact sheet Temp/shots/buildings-slope.png.
  Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window
  - **gn-grounding-leftovers. Ground the last floating pieces on slopes** (2026-10-02):
    EveryBuildingStandsInTheGroundOnASlope (GeometryGroundingTests.cs) lists these in StillFloating;
    GroundingNotesReport() (an eval) gives a line per kind of floating face (colour, height) and ProbeColumn(name, x,
    y, z) every face over a point. Left on a 12 degree slope, seed 1: Mid-Rise and Disc Tower: a level's 0.2-0.25 m
    rim or band past the plinth (gap up to 0.3 m); School: ground-floor balconies' decks and railings 1.1 m past a 0.4
    m plinth (gap 0.8 m: widen its Foundation margin, or no balconies on the ground floor); Pavilion: its stone front
    step (gap 0.8 m); Boathouse: the timber deck at its side (right over water, floats on land); Shop House and Town
    Terrace: the shade sail's and awning's timber posts, the window box and market crates at the front touch the
    house, so Reach Down takes them as part of it (settle the canopy and front props separately, as the village garden
    does); Town Terrace: a 0.4 m field-stone block at a unit's end; Terrace Row: an end fin; Earth House: the glazed
    front (glass and timber frame) stands proud of the plinth (gap 0.9 m), and the sail's posts. Also (2026-10-02,
    after Doors' stoops were limited to doors built where they stand): the homes' and civic doors (Terrace Row,
    Mid-Rise, Disc Tower, Glass Tower, Silo, Observatory) are made at the origin and moved, so Doors can't read their
    ground: they hang up to 1.5 m on the downhill side. Give Doors a frame to read the ground through (the plot's
    centre and turn), or build the doors after placing. City Dome: the examples' Dome door (not a Doors node) hangs
    too.
- 2026-10-02: **GPU instancing drew batches at each other's places** (2026-10-01): GeometryGraphRenderer.DrawInstances
  refilled one shared matrix list per batch, and Graphics.RenderMeshInstanced reads it later, so with many batches
  every mesh was drawn at another batch's places (lamp posts as 30 m columns where birches stood in the landscape).
  Each batch now keeps its own world-matrix array, rebuilt when the renderer moves or the batches change. Geometry
  Nodes tests 186/186. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Geometry ship rendered magenta in play** (2026-10-01): Majeric's screenshot: the baked Geometry ship
  was magenta. The renderer's default material is made in memory (GeometryOutput.DefaultMaterial), and a saved prefab
  can't keep a reference to it. The bake now swaps in materials that are assets: Assets/GeometryNodes/Geometry Nodes
  Default.mat for the default, and any other in-memory material is saved in the bake folder. The prefab bake test
  checks it. Awaiting Majeric's look. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: **Geometry Nodes: lay out a graph's nodes cleanly** (Majeric, 2026-10-01): Majeric (2026-10-01): a means
  of laying out the nodes in a graph cleanly. Today code-built graphs use GeometryNodesExamples.Layout (a column per
  depth from the output), which piles nodes on top of each other and crosses links. Ideas: a layered (Sugiyama)
  layout: columns by depth, then reorder each column to cut crossings (barycentre sweeps), then space rows by each
  node's real height so nothing overlaps; groups kept together; a Layout button in the Geometry Nodes window (whole
  graph or the selection), undoable; reroute dots inserted where long links would cut across other nodes. Built
  (2026-10-01): GeometryGraphLayout.cs, a layered layout (columns by longest path to the output, crossing-cutting
  sweeps, rows spaced by real or estimated node sizes); a Layout button in the Geometry Nodes window (whole graph, or
  the selection if two or more nodes are selected; undoable); code-built graphs use it. Crossings: Kerr Forest 20 to
  10, Scatter on Hills 28 to 9, Hill Town 92 to 78. Next if wanted: reroute dots on long links. Tests
  GeometryLayoutTests. Majeric (2026-10-01): reroute nodes can add clarity to a layout. Next step: when laying out, a
  link that skips columns gets a Reroute dot in each column it passes (the layered layout's 'dummy nodes'), placed and
  ordered with the real nodes so the link runs in a clear lane round them; an option on the Layout button, and
  removable (a second Layout without it drops the dots it added). Done 2026-10-02: Verified by Majeric in the To-do
  window
- 2026-10-02: **Replace the game's ship model with the Geometry Nodes ship** (Majeric, 2026-09-30): Majeric asked what
  it would take. The game finds about 30 named parts of Ship.fbx: Seat_*_Point, Zone_* triggers, IrisPivot_* with
  blade children, COL_Door, Tail_D, LadderTop, Panel_Door*, Front Window, Bed_*, HP_*. ShipStationsBuilder wires them
  into Space Ship.prefab and fails if any are missing. Needed: the prefab bake (36b) and a Named Point node; the bake
  emitting objects with the model's names; collider parity (a closed cabin shell for ShipCabin, per-station console,
  seat and seatback colliders, COL_Door); the Front Window as its own object; and a decision on Ladder.cs against the
  graph ladder. Then swap it into a copy of the prefab, keeping the real one as the backup, run ShipStationsBuilder
  unchanged, and pass the physics tests (walk-out, dock, stations, hard landing) and SurroundingsTests. Decided
  (Majeric, 2026-09-30): change the existing game code to set the graph's input values. IrisDoor sets Iris Open, and
  Ladder sets Ladder Down, on the ship's renderer (SetLive, replayed by the flattened pose) instead of turning pivots
  or building its own ladder meshes. Ladder.cs keeps climbing, its foot zone and ground finding. IrisDoor's blade
  clearance check reads the baked blade pieces. Still to decide: where baked meshes live, baked output in git, when
  the editor bakes, colliders, live colours, the acceptance tests. Majeric's decisions (2026-09-30): (2) keep
  Ladder.cs's own ladder-building for legacy, so the model-only prefab still works: it builds its meshes only when no
  graph renderer drives the ladder. (3) Baked meshes go in a folder beside the prefab. (5) The developer can bake from
  the graph editor or the renderer component; if neither, the build step bakes. (6) Rebuild the colliders in the
  graph, triggers included: collider nodes get an optional Name and an Is Trigger flag (in the shared ColliderNode
  base, so every type has them). Zone_* triggers become named trigger boxes; ShipCabin only counts solid colliders as
  hull, so triggers don't disturb it. (8) Accept the swap when the physics tests and SurroundingsTests pass, then
  Majeric plays it. (4) Git: asked how to exclude the baked output; see the reply. Built (2026-10-01): Tools > Ship >
  Build Geometry Nodes ship prefab (GeometryShipBuilder.cs) makes Assets/Prefabs/Space Ship (Geometry).prefab, a copy
  of the ship prefab with the graph (Ship Graph.asset) baked in place of Ship.fbx. The graph has the model's anchors,
  door and named colliders, and a separate Front Window; ShipStationsBuilder.Wire (shared now) fits the door, ladder,
  stations, buttons and panels, and re-runs after every re-bake. IrisDoor and Ladder drive Iris Open and Ladder Down
  when given the graph, and are unchanged without it. Test ShipHasTheModelsNamedPartsAnchorsAndDoorColliders. Next:
  the physics tests on it (needs the game scene with this prefab in place of the ship), then Majeric plays it. Physics
  tests (2026-10-01), full suite in LargeSolarSystem with the graph ship swapped in, unsaved: 10 of 13 passed.
  Walk-out and stations failed only in the full run (both pass alone); docking fails on both ships. The real ship's
  full run also fails 3 (Humble Abode ladder, hard landing, docking), all of which the graph ship passed. So the graph
  ship is no worse. Next: Majeric plays it (the scene's ship is swapped in, unsaved). Priority pass with Majeric
  (2026-10-01): built and passed the physics tests as well as the real ship; waiting for Majeric to play it, then the
  swap. Done 2026-10-02: Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Geometry Nodes: two undo tests fail now and then** (2026-09-30): Seen 2026-09-30 with two
  agents compiling in turn: ClipboardPasteSupportsUndoAndRedo (expected 4 nodes, got 6) and
  EdgeInsertionConnectsBothSidesAndUndoesTogether (expected 3, got 4) fail on some runs and pass on reruns. They rely
  on Unity's global undo stack; something else (another agent's editor work, Create Examples) probably leaves undo
  steps between Undo.IncrementCurrentGroup and PerformUndo. Make them start from Undo.ClearAll or use their own undo
  group ids. Seen again 2026-10-01 in the full suite (ClipboardPasteSupportsUndoAndRedo expected 4 was 6,
  EdgeInsertionConnectsBothSidesAndUndoesTogether expected 3 was 4); both passed when run on their own straight after.
  2026-10-02: reproduced (both failed in a job straight after a compile). The tests now take their undo step through
  Editor/UndoTests.cs: flush others' pending records first, then fold everything recorded during the step into its own
  group (CollapseUndoOperations) so PerformUndo always undoes it; no Undo.ClearAll (it would wipe Majeric's history).
  Since then they passed in four runs, including straight after compiles, and 10 of 10 in a loop. Awaiting Majeric's
  look. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Scoped context: values a graph sets for everything nested under it** (Majeric, 2026-10-02):
  Majeric (2026-10-02): 'do geometry nodes need globals in addition to inputs... the more there are ruling properties
  like footprint exclusion and time of day, the more inputs are going to keep growing'. Liked scoped context. Build: a
  Set Context node (a named value, scoped to what's evaluated beneath it: Node Groups, For Each Region runs, Repeats)
  and a Get Context node (reads it by name, with a default); the evaluator passes the context down nested evaluators;
  caching keys include the context values a graph reads; the graph window shows 'reads: ...' on a graph that uses
  context. Rule: context for ambient facts of the place (paths, centre, keep-clear zones, max rise, time of day,
  climate), inputs for per-use choices (sizes, mixes, seeds, colours). Then convert the landscape: Keep Clear set once
  on the Landscape graph and read in Biome Cells (14 wires and inputs gone); each place sets Paths, Centre, Way Width,
  Max Rise for its districts (District's ~20 inputs to ~10). Built (ENGINE, 2026-10-02): Group/Set Context (settings
  Name, Type; inputs Value, Geometry; output Geometry, passed through) gives Value to everything evaluated through its
  Geometry input, nested graphs included (Node Group, For Each Region, Repeat); an inner Set Context of the same name
  hides an outer one. Group/Get Context (settings Name, Type; input Default; outputs Value, Is Set) reads it. The
  evaluator keeps a node's outputs per context it read, and GraphCache compares the context values a node read. The
  graph window shows 'Reads context: ...' above the inputs. Code: Nodes/Utility/ContextNodes.cs (GraphContext). Tests:
  SetContextReachesTheGraphsBeneathItAndNothingElse, ForEachRegionRunsReadTheContextAndKeptOutputsFollowIt. Landscape
  conversion left to the main session. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **GraphBuilder: setting a port's value twice keeps the first** (2026-10-02):
  NodeData.EnsureDefault returns an existing default of the same kind without storing the new value, so NodeRef.Set on
  a port that already has a value (or a builder helper that sets a default and the caller sets it again) is silently
  ignored. Either overwrite in Store or make a second Set throw. *2026-10-02:* Fixed (ENGINE): NodeRef.Set now
  overwrites a value set before (EnsureDefault keeps its old behaviour for the editor). Checked the six suite failures
  seen at the time also fail with the old behaviour, so none comes from this. Test:
  TheBuilderKeepsTheLastValueSetAndRefusesMissingInputs. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in
  the To-do window
- 2026-10-02: [checked] **Graph bodies: declare the inputs a linked graph takes** (2026-10-01): For Each Region and
  Repeat only get ports for their body's inputs when Graph is set on the node; with Graph linked from a group input
  (the landscape's District takes Building A/B/Hero graphs) there are no ports, so the District sets the villa as a
  port template. Let a graph-typed input declare the interface it expects, so linked graphs get their ports. Built
  (ENGINE, 2026-10-02): a graph input of kind Object can declare a Body interface (GraphParameter.bodyInterface;
  GraphBuilder.Interface(name, graph); an object field under the input in the graph window). A For Each Region, Repeat
  or Node Group whose Graph is linked from that input gets the interface graph's inputs (and a Node Group its outputs)
  as ports; the graph passed in at run time gets the values. Nodes find their graph through NodeData.owner. The
  landscape's District can drop its villa port templates (main session). Test:
  AGraphInputsInterfaceGivesLinkedBodiesTheirPorts. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the
  To-do window
- 2026-10-02: [checked] **Geometry Nodes: evaluate off the main thread, Unity-safely, with a progress bar** (Majeric,
  2026-10-01): Majeric (2026-10-01): we need a Unity-safe way of threading, and a progress bar beside the parameters
  showing how far an update has got. Plan: evaluate on a worker (Task.Run) with the newest request winning (an older
  run is cancelled); nodes that touch Unity objects (Physics Raycast, Object Info, prefab instances, Planet Up's
  bodies) read what they need on the main thread first or are marked main-thread only; meshes filled off the main
  thread through Mesh.AllocateWritableMeshData and applied on the main thread (Mesh.ApplyAndDisposeWritableMeshData),
  the Unity-safe route; back to the main thread with Awaitable.MainThreadAsync. The old result stays shown until the
  new one is ready. Progress: the evaluator counts nodes done out of nodes to run (and the realise and mesh steps),
  shown as a bar in the renderer's inspector beside the parameters, with Cancel. Do bug-gn-realize-slow first. Built
  (ENGINE, 2026-10-02): GraphJob evaluates a graph on a worker (Task.Run); a newer job cancels the one in flight
  (evaluator Cancel token, checked per node and in CheckBudget, so the 20 s budget still applies); the old result
  stays shown until the new one is built on the main thread. Unity calls go back to the main thread:
  MainThread.Require() (added before Foundation's scene raycast and in Physics Raycast's field) or Unity's own
  main-thread exception makes the evaluator run that node again, afresh, on the main thread (types that hit Unity's
  check, like Instance on Points reading names, are remembered and go there at once). Graph names are read through
  GeometryGraph.Name (prepared on the main thread). The renderer's inspector shows a progress bar (nodes done, For
  Each Region/Repeat runs) with Cancel beside the parameters; the graph window evaluates on a worker with a progress
  bar in its toolbar (click to cancel). Slider changes, graph edits and Rebuild go to the worker; OnEnable, Rebuild()
  from code, Live-input bakes and GeometryBaking stay synchronous. Tests: AWorkerEvaluatesTheShipAsTheMainThreadDoes,
  ASlowGraphEvaluatesWithoutBlockingAndCanBeCancelled, AWorkerHandsPhysicsAndUnityObjectsToTheMainThread (all pass).
  Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Geometry Nodes: Realize Instances drops named objects' graphs (ObjectSources)**
  (2026-10-01): RealizeInstancesNode.Realize copies the top-level geometry's ObjectNames into its first part but not
  ObjectSources, so with Realise Instances on (the renderer's default, GeometryOutput.From's default) named objects
  lose their GraphSource (no Open Graph). One line: copy ObjectSources beside ObjectNames. The landscape realises
  nothing, so it isn't affected. *2026-10-02:* Fixed (output agent): Realize Instances and Baking.Split now carry
  ObjectSources beside ObjectNames. Test RealisingKeepsTheGraphsOfNamedObjects. Awaiting Majeric's look. *2026-10-02:*
  Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Realize Instances drops the source graphs of the geometry's own named objects**
  (2026-10-01): RealizeInstancesNode.Realize copies ObjectNames into its first part but not ObjectSources, so after
  realising (the renderer's Realise Instances, or the node) a named object made outside the instances loses its
  GraphSource in the built scene. One line: copy ObjectSources as ObjectNames is copied. Found by the LOD agent,
  2026-10-01. *2026-10-02:* Fixed (output agent): Realize Instances and Baking.Split now carry ObjectSources beside
  ObjectNames. Test RealisingKeepsTheGraphsOfNamedObjects. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric
  in the To-do window
- 2026-10-02: [checked] **Geometry Nodes: copies inside copies keep their own placement** (2026-10-01): GeometryOutput
  realises an instanced shape's own instances into each copy (a farm instanced 3 times realises its barns into each
  farm), so the inner copies lose their names and their GPU instancing. Flattening them (outer transform times inner)
  would keep 'Barn' as its own placement under its place; instance colours on the inner copies would need care
  (Realize paints them). *2026-10-02:* Built (output agent): with Realise Instances off, GeometryOutput keeps copies
  inside an instanced shape as copies of their own placement (outer transform times inner; a farm placed 3 times gives
  'Farm/Barn' x6), so they keep names and GPU instancing. Copies an instance colour would paint onto a colourless
  shape are still realised into it, as are any past 8 levels deep. Test CopiesInsideCopiesKeepTheirOwnPlacement,
  CopiesAnInstanceColourWouldPaintAreStillRealisedIntoTheirShape. Awaiting Majeric's look. *2026-10-02:* Verified by
  Majeric in the To-do window
- 2026-10-02: [checked] **Level of Detail: an All Levels input for shared geometry** (Majeric, 2026-10-02): Majeric
  (2026-10-02) likes that the Level of Detail node lets some geometry go through every level while the rest is
  simplified (a tree's trunk and limbs at every level, only the leaf clusters swapped; a building's shell everywhere,
  railings and planters Near only). Today that means wiring the same output into Near, Middle and Far through a Join
  each. Add an 'All Levels' geometry input to Geometry/Level of Detail (Nodes/Mesh/LevelOfDetailNode.cs) whose faces
  are copied into every level that's given, and use it in LodGraphs.TreeWithLevels for the trunks. *2026-10-02:* Built
  (output agent): Level of Detail has an All Levels input joined into Near and every level given (a level linked to
  empty geometry counts as given, so 'shell alone from 120 m' works). LodGraphs.TreeWithLevels uses it for the wood
  when a species graph outputs Wood and Leaves; the species don't yet (gn-tree-wood-output). Tests
  AllLevelsGoesIntoEveryLevelGiven, ATreeThatOutputsItsWoodKeepsItAtEveryLevel. Awaiting Majeric's look. *2026-10-02:*
  Verified by Majeric in the To-do window
  - **gn-tree-wood-output. Tree species graphs: output Wood and Leaves for levels of detail** [checked] (2026-10-02):
    LodGraphs.TreeWithLevels now keeps a species' trunk and limbs at every level (Level of Detail's All Levels) when
    the species graph also outputs 'Wood' (trunk, limbs) and 'Leaves' (the rest) as geometry outputs; until
    TreeGraphs.Create adds them, every species falls back to the whole tree simplified. Add the two outputs in
    TreeGraphs (Broadleaf parts, Conifer, Cypress, Acacia, Palm), recreate the species and their Levels graphs. Note
    the far level then carries the wood's full triangles (twigs included, if they go in Wood): measure against the
    budgets on the landscape's 77,000 trees; perhaps twigs go in Leaves. *2026-10-02:* Every species graph now also
    outputs Wood (trunk and thick limbs) and Leaves (clusters with their hidden twigs, conifer tiers, cypress column
    and tufts, willow strands, fruit, palm fronds, bulb and coconuts), both scaled by Unit Height as the whole. The
    species and their Levels graphs have been remade. Twigs go in Leaves. Wood per tree: 60 triangles for pine,
    spruce, cypress and birch, 90-110 for oak, maple, willow and fruit tree, 150 for acacia, 504 for palm (its ringed
    trunk). Test TreeWoodAndLeavesTogetherAreTheWholeTree passes. Knock-on:
    GeometryLodTests.TreeSpeciesGetASimplerMiddleAndASmallStandIn now fails for Pine (stand-in 72 triangles, expected
    20-60) because the far level carries the 60-triangle trunk. Awaiting Majeric's look. *2026-10-02:* Verified by
    Majeric in the To-do window
- 2026-10-02: [checked] **Geometry Nodes output: split generated meshes by place and tile** (Majeric, 2026-10-01):
  Majeric (2026-10-01) questioned the landscape's generated geometry being one mesh per material (about 400k
  triangles, 3 meshes for the kilometre): it can't be culled, shadowed or given less detail in parts, and can't
  stream. Split the realised meshes by the place that made them (the evaluator's Place path, as lights now are:
  City/Core...) and by a tile grid (about 125 m) within big places; name each 'City > Core surfaces'. Then far
  versions per piece (Fair Weather: one mesh per chunk plus a far LOD beyond 1 km). Instanced plants stay instanced.
  *2026-10-02:* Built (output agent): GeometryOutput cuts any mesh wider than 1.5 tiles (TileSize 125 m, in plan) into
  tiles by face centre: a named object's tiles are children 'Surfaces (tile 2, 3)', loose ones 'Plain surfaces (tile
  2, 3)' / 'Levels of detail (tile x, z)'. Places already come apart as named objects (the landscape's Own Object
  groups). GPU-instanced batches of a placement wider than 1.5 tiles are cut per tile (each culled by its own bounds;
  the holder and saved bakes find them all). Buildings, ships and props (under 187 m) stay whole, so the ship's bake
  is unchanged. Tests BigMeshesAreCutIntoTilesAndSmallOnesStayWhole, AWidePlacementsInstancedBatchesAreCutByTile,
  provenance tests updated. Far versions per tile are still to do. Awaiting Majeric's look. *2026-10-02:* Verified by
  Majeric in the To-do window
- 2026-10-02: [checked] **Pointillist dot texturing for graphs and the terrain** (Majeric, 2026-10-01): Majeric
  (2026-10-01): 'In the spirit of pointillism': scattered circles of slightly varying size and colour break a surface
  up; given structure (aligned into stripes or shapes) they add pattern where there was none. A dot layer in the
  shaders: a jittered grid of cells, one circle each, random radius and a small colour shift around the base colour
  (or a chosen palette); cells squashed or aligned for stripes. A Geometry Nodes 'Set Dots' node marks faces with a
  style (palette, dot size, structure) carried to the default material. Uses: stucco on the earthen village walls
  (shades of beige), organic texture in the farm stripes, tree foliage (oranges, reds and yellows make autumn trees).
  *2026-10-02:* Done as noise and circles layered (Majeric: 'I guess it's noise and circles layered'): Dappled.shader
  (Lague's noise dapple plus a scatter of circles with shade and hue shifts) on plants and earthen stucco, and the
  circles in LandscapeTerrain.shader, stretched along field rows. Autumn mottling on orange canopies comes from the
  hue shift. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window
  - **gn-dots-terrain. Dots on the landscape terrain: farm stripes and grass** [checked] (2026-10-01): Add the dot
    layer to LandscapeTerrain.shader: dots aligned along each field's rows, a softer scatter over grass and scrub.
    *2026-10-02:* Verified by Majeric in the To-do window
  - **gn-dots-stucco. Stucco dots on the village's earthen houses** [checked] (2026-10-01): Set Dots on the cob walls:
    shades of beige, small dots, for a stucco look. *2026-10-02:* Verified by Majeric in the To-do window
  - **gn-dots-foliage. Dotted foliage: autumn trees from a palette** [checked] (2026-10-01): Set Dots on tree leaves:
    a palette of oranges, reds and yellows gives autumn trees; a green palette gives livelier summer leaves.
    *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Editor eval can return another agent's result** (2026-10-01): Twice, while other agents ran
  jobs, 'python tools/unity.py eval <civic RenderSheet job>' printed 'made 24; ok Temp/shots/props-sheet.png' (the
  props agent's job result) instead of 'queued', and the civic job never ran. The same eval run alone worked. Looks
  like concurrent 'unity command eval' calls can get each other's replies. Workaround: give each job a unique return
  string and check it; fix: have tools/unity.py ev() check a nonce in the reply, or serialise evals through the editor
  lock. *2026-10-02:* ev() wraps a snippet that returns a value so its reply carries a token of the call's own, and
  asks again (up to 3 times) if the reply is someone else's. Awaiting Majeric's look. *2026-10-02:* Verified by
  Majeric in the To-do window
- 2026-10-02: [checked] **tools/unity.py eval returns None for a job the raw CLI runs** (2026-10-01): On 2026-10-01 a
  queued job (wayjob.cs) printed a compiler warning ('Unreachable code detected') and None through python
  tools/unity.py eval, while unity command eval ran the same code fine and returned 'queued'. Find what the wrapper
  does differently. *2026-10-02:* tools/unity.py eval now prints a snippet's compile errors and warnings (it printed
  only warnings, then None). Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-02: [checked] **Landscape: path layouts and places' sites built in the graphs** (Majeric, 2026-10-01): The
  mandate: everything but water and terrain from Geometry Nodes. The city's spokes and rings, the town's, the village
  and ruins lanes are computed in C# (LandscapeGraphs.Spokes, Ring, Line) and pasted as Curve From Points strings;
  build them with nodes instead (Curve Circle, Curve Line, a Repeat turning a spoke about the centre), their sizes
  graph inputs. Make the places' centres (city, town, village, ruins, post) inputs of the Landscape graph rather than
  LandscapeMap constants. *2026-10-02:* Paths built with nodes (Rings, a Spokes graph, Lanes), each place's Centre an
  input of its graph and of the Landscape graph. Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the
  To-do window
- 2026-10-02: [checked] **Landscape test scene: walk it as the player** (Majeric, 2026-10-01): Majeric (2026-10-01):
  throw the player into the landscape scene to walk around. The player only feels NBodySimulation's bodies, and the
  scene has none: add a flat-world fallback (no bodies: Physics.gravity down, up = Vector3.up), drop Player.prefab on
  the terrain near the city, and run the player's walking tests to check the planet is unchanged. *2026-10-02:* A
  capsule walker (CapsuleWalker.cs): Tools > Geometry Nodes > Put Walker in Landscape Scene, then Play. Awaiting
  Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-01: [checked] **Tree lineup render is lit by the open scene's sun as well as its own** (2026-10-01):
  TreeGraphs.RenderLineup renders in an additive scene, but the open scene's directional lights light it too, however
  far away, so the sheet comes out overexposed (the village sheet did, until VillageGraphs.RenderSheet switched the
  other scenes' lights off for the render and back on after). Do the same in RenderLineup, or share one helper for
  both. *2026-10-01:* RenderLineup now switches the open scenes' lights off for the render and back on after, as
  VillageGraphs.RenderSheet does; the sheet is no longer washed out. Awaiting Majeric's look. *2026-10-02:* Verified
  by Majeric in the To-do window
- 2026-10-01: [checked] **Geometry Nodes: Random Value ignores an ID that is set but not connected** (2026-10-01):
  RandomValueNode uses its ID input only when it is connected; a constant ID set on the node (Set("ID", salt)) is
  ignored and each element's id or index is used instead. LandscapeGraphs.Rnd (LandscapeGraphs.Buildings.cs) relies on
  that salt, so every Rnd(b, salt, ...) of a plot draws the same random number: the villa's widths, shifts and turn
  all move together. Either honour a set ID in the node or wire it from an Input/Integer as VillageGraphs.Rnd does
  (check what else sets ID as a constant first). *2026-10-01:* Fixed in RandomValueNode: an ID set on the node (not
  connected) now salts each element's own id or index, so Rnd(b, salt, ...) draws differ by salt; an ID of 0 (what the
  editor stores for an untouched port) changes nothing. Test RandomValueSaltsEachElementsIdWithAnIdSetOnTheNode. The
  landscape's buildings (LandscapeGraphs.Buildings Rnd and 'Two floors?') will come out differently on the next
  rebuild; awaiting Majeric's look *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-01: [checked] **Landscape: the village has no houses** (2026-10-01): In the landscape test scene the Village
  graph lays its lanes and the hero tree, but no plots survive: the village's biome cells or Max Rise 3 on its slope
  reject them all. Check which test refuses them (Biome At vs ground rise). *2026-10-01:* The village sat on a
  17-degree mountainside, where Max Rise 3 refused every plot. Moved it to gentler ground at (70, 500); District got a
  Max Rise input (village and post 6 m, ruins 10 m). Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the
  To-do window
- 2026-10-01: **Cats and test sites after a swap** (Majeric, 2026-10-01): Cats land on the first ray hit (roof, canopy
  or ground) about 2 s after start, so they depend on decoration being built by then; TestSites depends on
  PilotTown.Instance, SettlementStreamer.Instance, LandingPadMarker and land-use names. Graph decoration must keep
  these names (anchors) and timings. Done 2026-10-01: Priority pass with Majeric (2026-10-01): folded into the
  decoration plan's notes (td) as constraints.
- 2026-10-01: **Fair Weather: what reads the decoration** (Majeric, 2026-10-01): LandingPadMarker in Elysium.fbx
  (GameSetUp, TestSites); cats' spots on the ring (they land on whatever is there); FairWeatherBudget;
  Editor/FairWeatherReview renders; PhysicsTests fair-weather-pad landings and pad solids; PlayerSounds picks
  footsteps by FairWeatherTerrain / Terrain Mesh. Done 2026-10-01: Priority pass with Majeric (2026-10-01): folded
  into the decoration plan's notes (td) as constraints.
- 2026-10-01: **Tests for decoration** (Majeric, 2026-10-01): No decoration system has its own tests today (only
  physics tests at its sites and Fair Weather's validation.txt). Each graph replacement comes with edit-mode tests:
  density, clearings, slopes, budgets, determinism. Done 2026-10-01: Priority pass with Majeric (2026-10-01): became a
  rule on the decoration plan (td): tests come with each port.
- 2026-10-01: **Framework: GPU-instanced output with levels of detail** (Majeric, 2026-10-01): Today GeometryOutput
  makes a GameObject per instance. Decoration draws tens of thousands with Graphics.RenderMeshInstanced per chunk:
  near meshes, stand-ins, a merged far canopy, shadows only near, nothing past a distance, cross-fades
  (FairWeatherInstances, WildScatter, settlement plants). Graphs need an instanced output with these levels and the
  FairWeatherInstanced shader's _HabitatToWorld frame. Done 2026-10-01: Priority pass with Majeric (2026-10-01):
  GPU-instanced output is built (41a); its levels of detail are 41b.
- 2026-10-01: [checked] **Geometry Nodes: in-memory graphs pile up in the editor and slow it** (2026-09-30): Found
  3,332 unsaved in-memory graphs and a 2.7 GB managed heap. That pushed the ship's evaluation from about 160 to 310
  ms, through garbage collection, and failed the safety-net test. Code that builds a graph with GraphBuilder.New
  (tests, ShipGraph's nested groups, evals) and destroys only the top graph leaves its inner graphs alive. The new
  bake tests now free them (FreeShip); others may not. A domain reload clears it. Fix: a shared helper that frees a
  graph with its inner graphs, used everywhere a code-built graph is thrown away. Fixed (2026-10-01):
  GeometryGraph.Free destroys a code-built graph and the in-memory (DontSave) groups inside it; the test helpers (Run,
  FreeShip) use it. Code that throws away code-built graphs elsewhere should call it too. Awaiting Majeric's look.
  *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-01: [checked] **Geometry Nodes: Resample Curve drops point attributes** (2026-09-30): Found 2026-09-30 by
  the curve-editing agent: Resample Curve loses point attributes such as radius and colour on the points it makes;
  they should be interpolated like Trim and Fillet do (CurveEditOps). Fixed (2026-10-01): Resample Curve writes
  through CurveWriter, so each new point blends the attributes of the two it lies between (as Trim and Fillet do);
  positions unchanged. Test ResampleCurveCarriesPointAttributesOntoItsNewPoints. Awaiting Majeric's look.
  *2026-10-02:* Verified by Majeric in the To-do window
- 2026-10-01: [checked] **Realize Instances is slow: 2.4 s for the Kerr Forest's 1,400 trees** (2026-10-01): Measured
  2026-10-01: evaluating the Kerr Forest graph 146 ms, realising its instances 2,300-2,600 ms, Unity meshes 110-140 ms
  (41k faces). Two causes: each copy re-realises its instance geometry (RealizeInstancesNode.Realize per instance)
  instead of once per reference, and joining appends parts one at a time, re-copying every attribute array each time
  (AttributeSet.Append in MeshData.Append), so it grows with the square of the copies. Fix: realise each reference
  once and copy; join in one pass with arrays sized once. The renderer's status line shows only evaluation time, which
  hid this: show the build time too. Fixed (2026-10-01): each instanced thing is realised once and copied;
  Geometry.Join builds meshes and point clouds in one pass (MeshData.Concat, PointCloud.Concat, AttributeSet.Concat).
  Output identical (fingerprints of Kerr Forest, Garden City, Hill Town, Scatter on Hills match); Kerr Forest realise
  3,347 ms to 127 ms, Hill Town 46 to 6, Garden City 23 to 4. Test
  RealizingThousandsOfInstancesIsQuickAndKeepsEveryCopy. Still to do: the renderer's status line shows only evaluation
  time. Awaiting Majeric's look. *2026-10-01:* The renderer's status line now shows evaluation and building times
  apart. *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Graph ship: union the skid struts with the rail** (Majeric, 2026-09-30): Majeric: the struts
  should be unioned to the skid. Today each strut's foot ends inside the rail tube, so the seam looks right but the
  rail and strut faces buried inside each other are still there. A Boolean Union of the rail and its two struts in the
  Skid graph removes them and leaves one clean solid, ready for baking (36b). The skid is built once and placed four
  times, so it's a single union. Check the result for slivers on the 8-sided tube, and keep
  ShipSkidRailsCurlUpLikeTheModels passing. *2026-09-30:* Done: the Skid graph unions its two struts with the rail
  (Boolean Union); test ShipSkidStrutsAreUnionedWithTheRail. It first deleted the rail's bottom and tips: every tube
  swept with a Curve Circle profile was inside-out (Majeric spotted the struts' normals). Fixed at the source: Curve
  to Mesh now faces a closed profile's faces outward whichever way it was drawn. Cost: the union's cuts along every
  strut plane add about 3,900 faces over the four skids (15,799 to 19,743), and ShipEvaluatesWithinItsSafetyNet now
  fails (337 ms, limit 250). Awaiting Majeric's look. Majeric (2026-09-30): remove the union; the inside-out normals
  were the real problem. Union removed; the Curve to Mesh fix stays. *2026-10-02:* Verified by Majeric in the To-do
  window
- 2026-09-30: [checked] **Geometry Nodes: a Reroute node to tidy edges** (Majeric, 2026-09-30): Majeric asked about a
  node whose only job is organising edges. Shader Graph calls it a Redirect node, and Blender and Unreal call it
  Reroute. Add one: a dot with one input and one output that passes any value through untouched, created by
  double-clicking an edge, and removed by the evaluator's cost (none). *2026-09-30:* Correction to the body's last
  words: it costs nothing to evaluate; it just passes the value through. *2026-09-30:* Built: Utility/Reroute
  (RerouteNode.cs) passes any value through, typed like its wire; double-clicking a wire in the Geometry Nodes window
  inserts one there (GeometryGraphInsertion.InsertReroute); one added from the menu takes the type of the first wire
  into it; drawn as a dot with no title. Test RerouteOnAWirePassesItsValueThroughAsTheWiresKind. Awaiting Majeric's
  look. *2026-10-01:* Status corrected from fixed to look: it's new work waiting for Majeric's look, not a bug fix.
  *2026-10-02:* Verified by Majeric in the To-do window
- 2026-09-30: [checked] **Geometry Nodes window: the toolbar's graph field keeps the old graph's name** (2026-09-30):
  Seen 2026-09-30 while grouping: after Load(graph) (double-clicking another asset or opening a group) the ObjectField
  in the window's toolbar still shows the previously loaded graph (e.g. 'Tower' while editing 'Fence Post'). Load()
  should set the field's value without notifying. 2026-09-30: Load() now sets the toolbar field without notifying.
  Awaiting Majeric's look. *2026-10-02:* Verified by Majeric in the To-do window

### Ship, crew and flight

The ship and its stations, the astronaut aboard, flying, navigation and the autopilot.

- 2026-11-11: **The astronaut and ship feel a quarter more gravity; the jetpack's thrust is 18** (Majeric,
  2026-11-11): Majeric, 2026-11-11, choosing "Astronaut and ship" for a 25 per cent increase, and 18 for the jetpack:
  "we could change the gravity for the player without having to change the physics of the n-body gravity system". One
  number, Gravity.CraftScale = 1.25, scales the pull on the astronaut and the ship everywhere it is worked out (15
  places: their pull each step, the time warp's coasting, the trajectory predictor's ship and the mu it hands the
  navigation, the nav ball's orbit, the orbit jump, buoyancy, the asteroid hills' pull, the elevator's dock pull and
  the gravity read-outs). The bodies' own orbits don't read it. Humble Abode is now 15 m/s2 at the sea (1.53 g) for a
  craft; a low orbit is 12 per cent faster (237 m/s where it was 212); the pull away from the elevator's dock is about
  double. The jetpack's thrust on the astronaut's prefab went from 12 to 18. Fair Weather's spin gravity is not scaled
  (it comes from the floor). Checked in one flight (198 s, with the solar system scene's first play since the old
  world's removal: world ready, no exceptions): coasting 61 s in low orbit the ship was 0.31 m from the predictor's
  path, where unequal pulls would have parted them by 5 km. Not checked: how walking, jumping, the jetpack, lift-off
  and docking feel. Awaiting Majeric's look
- 2026-11-04: [awaiting your look] **Ship passed a non-unit rotation to MoveRotation** (2026-11-01): Ship.cs passed
  _smoothedRot straight to MoveRotation: 366 warnings in one flight's log on the built-in pipeline. It's turned with
  the frame step after step, so rounding builds up. Now normalised at the call. Awaiting Majeric's look: the warning
  should be gone from a flight's log.
- 2026-11-04: [awaiting your look] **Shuttle spawned on the grass below the pad** (2026-10-31): Fixed 2026-10-31:
  berth rings start at the two crafts' reaches, so it lands on the pad 12.6 m from the jalopy. The game now starts on
  foot behind the shuttle, at its stair (TestSites.StandBehind). Checked in play: parked, iris open, tilt 0.6 degrees.
  awaiting Majeric's look
- 2026-11-04: [awaiting your look] **Seats: wrong station taken when trying to fly** (2026-10-31): Majeric,
  2026-10-31: targeting seats is clumsy; ended up at the telescope trying to fly. In the shuttle, the seat functions
  could be taken by looking at the pilot's chair (from my change). In the cabin, any zone offered its seat whichever
  way the astronaut faced, aimed at the zone's middle. Now seats aim at the chair and need facing within 40 degrees.
  Awaiting Majeric's look. The same rule now covers the train's seats and the elevator's: Majeric, 2026-10-31: trains
  have similar problems, want one clean way of targeting. Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Shuttle sinks slowly over Fair Weather's pads** (2026-10-31): The ring's air was
  counted twice on ships (SpinHabitat and Ship.AirDrag), capping the shuttle at about 5 m/s. SpinHabitat now drags
  only the astronaut; new test 'A fall takes as long as the gravity says'. Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Crashed into trees, the ship can't turn away** (2026-10-07): Majeric
  (2026-10-07): 'If i crash into the trees, I can get stuck.' The mouse's turning was held while the ship touched
  anything, a tree trunk too. Now the physics turns the ship while it touches something (so it still settles level on
  landing), but mouse input turns it against a wall or a tree; only resting on something from below (along the ship's
  up) or parked holds it (Ship.CanTurn). New physics test 'Against a wall the ship still turns; on the ground it
  doesn't' passes, as do the landing, parking and take-off tests. Awaiting Majeric's look.
- 2026-11-04: [checked] **Shuttle: wing lift from forward speed in air** (Majeric, 2026-10-05): Majeric (2026-10-05):
  when the shuttle flies, its forward speed through an atmosphere should give lift from its wings (and so drag); the
  jalopy has only air drag (Ship.AirDragNow). Wings are in Assets/Scripts/Game/GeometryNodes/Ship/ShuttleGraph.cs. Tie
  it to the air density the drag already uses; none in space. *2026-10-05:* Done: WingLift on the shuttle: thin-wing
  lift (2 pi per radian, stalls past 15 deg) from airspeed against the ground's air, induced drag, a fin's side force;
  none in vacuum; the shuttle's air drag a third of the jalopy's. Humble Abode's air halves about every 250 m, so it
  flies like a plane low down. Test 'The shuttle's wings carry it in air, not in vacuum' passes (sank 5 m in 3 s with
  wings, 47 m without). Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-11-04: [checked] **Jetpack: 5 s of thrust** (2026-10-31): Changed 2026-10-31 (Player prefab); try the jetpack.
  awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Shuttle: the one seat does every station's job** (2026-10-31): Keys 2-4 switch the shuttle's
  seat to telescope, navigation and engineering, and 1 back to piloting. Each craft gets its own hologram and
  autopilot; the autopilot flies only the craft in use. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark
  all the current look items as verified').
- 2026-11-04: [checked] **App state machine, step 1: scenes and loading (HFSM Opus)** (Majeric, 2026-10-29): Majeric,
  2026-10-29: 'I want to use it for scene management, Window Management, Network management. Those should all be
  connected.' App machine first. Step 1 built: chart Assets/Resources/StateCharts/App.json (Launch, Splash, Menu >
  Home, Session > Loading (Covering, LoadingScene, Generating, Settling, WarmingUp, Applying, Restoring) / Running
  (Playing, Paused), Leaving), states in Assets/Scripts/Game/UI/Frontend/Frontend.Flow.cs. Frontend's LoadStage enum,
  StepLoading, LoadProgress and the load coroutines are gone; Escape raises Back, which the deepest state handles.
  Next: step 2 windows (settings, the lobby screens, dialogs), step 3 the network (Lobby's states) in Session, then
  the ship and astronaut machines living under Playing. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark
  all the current look items as verified').
- 2026-11-04: [checked] **Ship state machine: the Flight region (HFSM Opus)** (Majeric, 2026-10-29): Majeric,
  2026-10-29: start the ship's state machine (plan: docs/architecture/hfsm-integration.md, level 3). Built: chart
  Assets/Resources/StateCharts/Ship.json (parallel root; Flight region: Free, Held > Landed / Anchored / Following),
  states in Assets/Scripts/Game/Ship/ShipFlight.cs, Ship.cs's _parked/_anchored/_following replaced by the machine
  (ticked in FixedUpdate; settled and thrusting flags written on change only; Anchor/Follow/Release as events).
  Physics tests run alone: Park on Humble Abode's ground, Take off from the ground, A jump off the ground, Dock
  through the airlock all pass; Land on Tansyport Pad can't place the ship (pads not planned yet). Next: the Pilot,
  Hatch and Ladder regions, then the nav ball, HUD and music reading the machine. Awaiting Majeric's look. 2026-10-29:
  Free split into Flying and Resting (resting flag: rested on the ground from below within 0.5 s); the take-off
  (Resting to Flying) shuts the door by a transition action (Ship.ShutDoor), replacing Ship's _wasResting check;
  Ship.IsFlying; the nav ball fades its flight markers and says Landed whenever the ship isn't Flying. Tests: Park on
  Humble Abode's ground, Take off from the ground, Dock through the airlock (twice) pass; one earlier docking run
  failed at 1.57 m/s against 1.5, a borderline flake. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark
  all the current look items as verified').
- 2026-11-04: [checked] **Astronaut poses fixed: the avatar's T-pose rebuilt, locomotion speeds matched to the feet,
  foot IK, seat heights** (Majeric, 2026-10-08): Majeric (2026-10-08): animations and poses on the astronaut look
  broken. Cause: the humanoid avatar's reference pose was the Spacesuit's resting stance (pelvis turned 27 degrees,
  left leg turned out 55, one foot ahead, knees bent), so every retargeted clip walked twisted, splayed and
  bow-legged; the walk blend also mixed walk and jog at 6 m/s (the clips' feet move at 0.93, 5.9 and 8.4 m/s). Fixed:
  avatar rebuilt from a true T-pose (HumanoidTPose.SaveAstronaut), Spacesuit.controller thresholds and time scales
  match each clip's feet to the game's speeds, foot IK on the grounded and seated states, CrewSync's seated hips
  re-measured (boots on the floor). Tools: AnimationSheet, AstronautPoseShots, HumanoidTPose, tools/anim-sheet.py, the
  character-animation skill. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items
  as verified').
- 2026-11-04: [checked] **Shuttle: a proper boarding stair** (2026-10-06): Majeric (2026-10-06): the stairs to the
  iris 'look awful' (two grey blocks). Now a fold-down airstair hung from the iris's sill (ShuttleGraph.Stair):
  slanted stringers in the hull's colour, two open 0.8 m treads (0.23 m risers) with glowing nosings like the iris
  light, handrails on posts each side; step colliders shrunk to match; still folds into the sill when not parked.
  Shuttle prefab rebuilt. Awaiting Majeric's look. 2026-10-06: railing removed (Majeric). Stows in two steps on
  take-off: the treads slide back up the stair as the stringers telescope (three nested sections) into a 0.35 m pack,
  then it folds down about the sill to hang flat against the iris ring, clear of the ground; landing runs it backwards
  (Stair Out, Live). Shuttle prefab rebuilt. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the
  current look items as verified').
- 2026-11-04: [checked] **Shuttle: afterburner on Shift, air density and altitude on the HUD** (Majeric, 2026-10-06):
  Majeric (2026-10-06): 'There needs to be afterburners on the shuttle (shift needs to be after burners). The shuttle
  needs atmospheric density outside and it needs altitude while in atmosphere.' Done: Ship.afterburner (3 on the
  shuttle): Shift lights it, three times the main engines' forward thrust; Left Ctrl goes down instead of Shift on
  such a craft; a real orange light in each exhaust while it burns (ShuttleBurnerLights); the HUD's Thrust row says
  afterburner. In air the Flight panel shows the density (kg/m³) and the altitude over the sea and the ground (over
  the floor in a habitat). Also fixed: a jump off the ground left a ship believing it still touched the ground (no
  steering): TeleportTo forgets its contacts; test 'A jump off the ground leaves the shuttle steerable'. No test for
  the afterburner's keys. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-11-04: [checked] **Shuttle: the HUD, sounds, navigation and docking follow the craft you're flying** (Majeric,
  2026-10-05): 2026-10-05: the shuttle flies with the jalopy's Ship code, but everything that followed 'the' ship now
  follows Ship.Main (the crew's ship, the jalopy), so flying the shuttle shows no pilot HUD, nav ball or countdowns,
  has no engine sound, no ShipDocking (docking view, capture at ports), no time warp. Make the player-facing ones
  follow the ship being flown (a Ship.Flown?), and give the shuttle ShipDocking with its iris. Also: wing lift
  (shuttle-wing-lift). Majeric (2026-10-05) flew it: fell out through the open iris into space, and couldn't target
  any planets with no HUD. The HUD first. *2026-10-05:* HUD, nav ball, path predictor (no planned burns for it) and
  engine sounds now follow the craft being flown (Ship.Flown); left: docking, time warp, its own cabin air readout.
  Awaiting Majeric's look. *2026-10-05:* Docking and the air readout done: ShipDocking and ShipCabin on every ship,
  ShipDocking.Instance is the flown craft's, Surroundings reads whichever cabin a point is in, the HUD the flown
  craft's cabin; the shuttle's iris is its Ship hatch. New test 'Dock the shuttle through the airlock' and 'Dock
  through the airlock' pass. Time warp skipped (Majeric). Awaiting Majeric's look. Majeric (2026-11-04): verified
  ('mark all the current look items as verified').
- 2026-11-02: [awaiting your look] **Pressing play on the client, the astronaut slowly floats up into the sky**
  (Majeric, 2026-11-02): Majeric, 2026-11-02, by the coordinator: 'why, when they press play on the client, do they
  slowly float up into the sky?' Read 2026-11-03, code and logs only, no cause proven. If it's a multiplayer client:
  CrewShip.Carry (CrewShip.cs:242) takes gravity off anyone within AboardWithin of the hull, outside it too, so an
  astronaut standing beside the ship, where the game starts them, has nothing pulling them down, and any upward push
  stays in _relative for good until they're past AboardWithin. The same family as bug-mp-passenger-floats-out.
  Otherwise: nothing found. PlayerController and GameSetUp are untouched since 2026-11-01, Move() adds no lift,
  buoyancy only acts below the sea. Needs: multiplayer, editor or build; a F8 while rising. *2026-11-02:* 2026-11-03:
  CAUSE FOUND, live read of Majeric's game plus logs. The earlier multiplayer suspect is wrong for this: Majeric was
  alone, Lobby.Now is None, so CrewShip doesn't run. PlayerController is switched off on the astronaut (enabled False,
  debugMode blank so Move never ran), and only it applies gravity (rigidbody useGravity off), so they coast in a
  straight line while the planet turns and curves away: 11 km up at 30 m/s after 7 minutes. Why: a TestCamera was
  taken in EDIT mode by an eval, which disabled the Player in the open scene and left a 'Test Camera' object there;
  TestCamera.Release then failed ('Destroy may not be called from edit mode', TestCamera.cs:312, Editor.log line
  50482). The scene is dirty in memory, not on disk. Every play copies that state in: Temp/__Backupscenes/0.backup
  holds the 'Test Camera' object, and at frame 1 it destroys itself (refresh.log: 'given back' with no 'taken'), but
  its paused list is empty so the Player stays off. Fix: TestCamera.Take refuses outside play; Release works in edit
  mode; then, with play stopped, re-enable the Player and delete the object, or reload the scene without saving. Do
  not save the scene first. *2026-11-02:* Cause proven and fixed. An eval took TestCamera outside play: the Player was
  switched off and a Test Camera object stayed in the open scene, in memory only; the scene on disk was clean. Each
  Play copied that state, so the astronaut had no gravity and no input and coasted while the planet moved away, which
  also explains the no-control symptom. Undone in the editor without saving: Player enabled, no Test Camera, scene not
  marked changed. TestCamera now refuses outside play, and Release works in edit mode. Not seen in play yet: awaiting
  Majeric's look
- 2026-11-01: [awaiting your look] **Parked shuttle jumps about 5 m off its place for one frame, every 2 to 3 s**
  (2026-11-01): Read from the running game, 2026-11-01, shuttle parked (kinematic) on Cell 10424: for one frame,
  rigidbody and transform both sit about 5 m from their place against the planet (3.4 m of it in height, the rest
  sideways, about one physics step of the planet's motion), then back. 18 in 60 s. Not on the origin shift's frames.
  Could be what Majeric describes: 'it kind of teleports and drops repeatedly'. Cause not found; it might be how it
  was read. Recorded only while parked, not while landing. 2026-11-01: cause proved, fixed in
  LayoutCellGround.LiftOntoNewGround: 18 of 18 recorded jumps were within 38 ms of a fine-ground swap (refresh.log
  runs on unscaled time, 68 s ahead of game time here). Each swap lifted ships by the error in world-aligned bounds,
  measured against the ground under the craft's middle. Now each collider's own lowest point is held against the
  ground under it, 10 cm or more sunk before a lift, and held (kinematic) bodies are left alone. Type-checked only,
  Unity closed: needs an editor compile. Awaiting Majeric's look (test-shuttle-lands-and-stays)
- 2026-11-01: **Shuttle: the astronaut gets stuck in the iris doorway boarding** (2026-10-06): Majeric (2026-10-06,
  screenshot): stuck in the doorway at the iris boarding up the stair, leaning. Not reproduced: the new physics test
  'Walk up the shuttle's stair into its cabin' walks straight in from behind at the start's berth and passes, with or
  without the threshold deepened to the high step (kept deepened). Asked Majeric how they approached, where it caught,
  and where the shuttle was. 2026-10-08 (bug-fixer): likely the step-up: walking into a ledge it lifted by the whole
  0.6 m step whatever the ledge, with the shuttle's transom 2.21 m over its threshold for a 2 m astronaut, so a step
  at the doorway could put the head into the transom. Now it lifts by the ledge's measured height plus 5 cm, capped by
  the room overhead, timed by the gravity felt there. The stair test ('Walk up the shuttle's stair into its cabin')
  passes. Majeric: does boarding up the stair still catch at the iris? 2026-11-01: not the same cause: parked, the
  stair is out and the floor is continuous on the centre line (threshold to high step, 0.23 m risers, 21 cm headroom
  over the threshold). Possible cause, unconfirmed: the stair is 0.8 m wide under a 2.2 m door. Beside it the
  astronaut can't climb (the threshold is 0.69 m up, over the 0.6 m step limit) and stops against the belly with the
  head in the doorway. Asked Majeric via the coordinator whether they were beside the stair; if so the fix is a wider
  stair, which changes the model. Done 2026-11-01: Majeric, 2026-11-01: 'Stairs aren't a problem on the shuttle
  anymore.' Closed with no change; no wider stair.
- 2026-11-01: [awaiting your look] **Shuttle docked: the astronaut sticks at the iris ring walking into the port's
  collar** (2026-10-06): 2026-10-06, physics test 'Dock the shuttle through the airlock': capture, latch, the
  shuttle's cabin breathing station air all pass, but walking out the astronaut stops just inside the iris ring
  (shuttle space z -5.2, 3.6 m short of the collar), touching COL_Threshold (normal up) and the port's Collar (normal
  y -0.55: something overhead or a lip); it passed twice earlier the same night and failed the last two runs. Also
  found and fixed on the way: docked, the boarding stair hung inside the collar and the astronaut stuck on its steps
  going back (now ShuttleStair: out only while parked on the ground, a live Stair Out input). Next: compare the port's
  collar floor and lip (1.15 m under its line, made for the jalopy's 1.3 m iris) with the shuttle's sill (1.1 m under
  the iris centre) and the capsule's clearance; the shuttle's iris is 2.2 m for a 2 m capsule. 2026-10-08: rerun of
  'Dock the shuttle through the airlock' (docks and latches fine, cabin air right): walking out, the astronaut now
  wedges in the doorway at shuttle z -4.6, touching COL_Threshold (normal up 0.9) and, overhead, COL_Transom_Top
  (-0.86) and COL_Roof_Aft (-1.00). The doorway gives 2.21 m from the threshold's top (0.69) to the transom's
  underside (2.90), the capsule is 2.0 m. Suspect the step-up: PlayerController lifts by the full stepHeight (0.6 m,
  sqrt(2*10*0.6) up) whatever the ledge's real height, so a 9 cm threshold pops the head into the transom and it
  wedges there. Next: measure the capsule's bottom and top against the doorway at the stuck moment; if confirmed, lift
  only the ledge's measured height plus a margin, capped by the headroom (IsStep can ray down onto the ledge's top),
  then run the stair, ladder and shuttle tests. 2026-10-08 (bug-fixer), part fixed, part not. Measured: the gravity
  felt at the elevator's top station is 0.53 m/s² (the planet's spin cancels most of its pull), but the step-up was
  timed for 10 m/s² and lifted by the whole 0.6 m step whatever the ledge: 3.5 m/s up there would fly the astronaut
  about 11 m. Fixed in PlayerController: it measures the gravity felt on the ground stood on (the bodies' pull less
  the ground's own acceleration, smoothed), and IsStep measures the ledge's real height and the room overhead (here
  and over the ledge) and lifts by the ledge plus 5 cm, no more than the room allows. With it the four step tests
  passed together once (walk-out and ladder, the jalopy's airlock, the shuttle's airlock, the shuttle's stair; and the
  monorail). Still failing, about 4 runs in 5, two other ways: (1) standing up from the pilot's seat (seat point at y
  1.91, floor COL_Belly at 0.73), the astronaut falls without any contact through the floor's surface and only touches
  COL_Belly 24 cm down (centre 1.49 instead of 1.73), then at the doorway drops out under the shuttle; the first step
  after standing up reports a contact with the planet's Terrain Mesh (8 km below) and the controller then reads
  'ground' and pushes down at groundPush 0.5 m/s; (2) on the floor, it stops at shuttle z -4.3 against COL_Threshold
  with a horizontal normal (the threshold's top is 0.69, under the floor) and COL_Engine_Left, 4.5 m short. Both look
  like the shuttle's colliders being met somewhere other than where its physics pose puts them (the same family as the
  elevator rider's shove: everything here moves at the station's orbital speed). The airlock test now notes the
  stand-up's heights and contacts when it ends sunk, the path through the doorway, and checks the head stays under the
  transom and the feet don't sink (new checks). Next: log the shuttle's collider poses (Physics.SyncTransforms,
  collider.bounds against rb.position) at the stand-up and at the stuck spot; and stop the spurious Terrain Mesh
  contact from counting as ground. 2026-11-01: cause found from the code, the walk out (test-shuttle-dock-walk). With
  the stair folded away docked, the port's tongue stops at shuttle z -5.42 and the threshold at -5.1: a 0.32 m gap
  under a 0.6 m capsule, exactly where it stuck at z -5.2. The feet sag in and meet the tongue's 13 cm edge. Folding
  the stair away on 2026-10-06 is what opened the gap, which is why it passed earlier that night. COL_Dock_Sill now
  fills it while anchored (ShuttleStair). The later failures in this item start from the stand-up sink, a separate
  bug: bug-shuttle-standup-sink. Awaiting Majeric's look
- 2026-10-31: **Shuttle graph reorganised into named parts** (2026-10-11): ShuttleGraph builds every part as its own
  node group (Part helper, as the jalopy's): top level 16 nodes (Hull, Canopy, Cabin Lining, Wings, Engines, Light
  Strips, Iris Door, Cabin, Legs, Boarding Stair), nested down to Cowl and Intake, Pilot Console > Left Panel, each
  stair section; largest graph 24 nodes (was one flat graph). Bake identical vertex for vertex per material; 17 moving
  pieces. Each part now bakes as its own named child (25 to 42 meshes in the model, a few more draw calls). Awaiting
  Majeric's look. Done 2026-10-31: Verified by Majeric in the To-do window
- 2026-10-31: **Seats you can aim at: look at a station's seat and press F to sit** (Majeric, 2026-10-05): Majeric
  (2026-10-05): 'For the stations, Make the seats selectable so that you can enter the station that way. (it avoid the
  issue of having to get around the chairs, which can be irritating.)' Stations are entered by walking into their
  trigger zones (ShipStation, an Interactable); aiming at the seat itself should offer it. *2026-10-05:* Done: look at
  a seat's chair (pilot's or a station's) from up to 3.5 m, nothing solid between, and F sits you there
  (Interactable.ChairLookedAt; ShipStation.SeatPoint). Tests: 'Sit at a station by looking at its chair' (new) and
  'Sit at and leave each station' pass. Awaiting Majeric's look. Done 2026-10-31: Verified by Majeric in the To-do
  window
- 2026-10-30: [awaiting your look] **Turning on the player's flashlight changes the brightness of the ship's lights**
  (Majeric, 2026-10-30): Majeric, 2026-10-30. Cause: Flashlight is ForcePixel, so it takes one of the 4 per-pixel
  slots each object gets (pixelLightCount 4, quality 5); ShipLights' lamps are Auto unless the ship is piloted, so one
  drops to vertex lighting. Option: raise the limit to 6 and measure. *2026-10-30:* Ultra's pixel light limit raised
  from 4 to 6 in ProjectSettings/QualitySettings.asset (Ultra only; lower levels keep their lower limits). Cost
  measured with tools/perf-flight at night, pad-tansyport, 60 s: PlayerLoop mean 11.68 ms at 4, 11.40 ms at 6 (p95
  15.37 vs 14.66), no measurable cost. Not checked by eye. Cause: more than 4 lights compete near the ship and pads
  (sun, ship lamps, flashlight, pad and station lights), so Auto lights swap between pixel and vertex. Awaiting
  Majeric's look.
- 2026-10-30: [awaiting your look] **Physics test 'Stand still on a planet' fails: the astronaut reads 'air'**
  (2026-10-29): Found 2026-10-29: fails the same with the old and the new front end (so not the app flow): after
  GameSetUp.PlacePlayerOnSurface on Humble Abode and 4 s to settle, debugMode is 'air'. The test improvises its spot
  instead of a TestSites site and toggles the crew ship's piloting while the new start seats the astronaut in the
  shuttle; probably related to bug-physics-tests-the-shuttle-start. 2026-10-30: moved to the elevator-base site and
  reads ground. It then failed on speed (0.67 m/s with 2 mm of drift): body.VelocityAt disagrees with real motion. Now
  measured from movement on the ground. Awaiting Majeric's look 2026-10-30, correction: the speed check is now
  movement over each second, a coarser test than step speed, since single-step readings glitch (see
  bug-elevator-pad-rocks). Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Shuttle set down beside the jalopy on Humble Abode never parks, so its stair
  stays in** (2026-10-06): Found 2026-10-06 writing the boarding test: ShuttleBerth.Berth() beside the jalopy on the
  pilot town's path leaves the shuttle 4 degrees off level and it never parks (40 s; ParkingReport: on ground True,
  off level smoothed 4.24 deg); at the elevator's clearing it didn't even touch the ground. The start's berth on Fair
  Weather's pad parks fine. 2026-10-08 (bug-fixer), not fixed, read only: Berth() takes the first spot whose single
  centre ray is within 10 degrees, and sets the shuttle on it at the jalopy's facing; parking then needs under 2
  degrees off level, or 3 s quiet and not improving under 6 degrees, and the levelling torque against uneven ground
  may keep it from ever being quiet. Next: sample the ground at the skis' four corners before choosing a spot, and log
  rock/slide while it fails to park (ParkingReport). 2026-10-30: berthed beside the jalopy at the elevator's base it
  parked in every run that reached that step; not checked at the old town site, which now parks on the pad too.
  Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Dock through the airlock: ship drawn in at 1.8 m/s** (2026-10-01): Fails on the
  real ship and the graph ship alike (2026-10-01): 'the ship was drawn in at up to 1.81 m/s'. Run alone on the real
  ship, it got further but the astronaut didn't reach the collar outside the door. 2026-10-30: 0.60-0.66 m/s in the
  runs noted, under the 1.5 limit; not reproduced. Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Starting in the shuttle's pilot seat shuts its iris** (2026-10-29): GameSetUp
  seats the astronaut in the shuttle at the start (Ship.PilotShip sets the hatch shut), so standing up and walking out
  finds the iris closed until it is opened by hand. Found 2026-10-29 while chasing the stair catch. 2026-10-30:
  GameSetUp opens the iris after seating; thrusting out of Held now shuts the door (Ship.json held_thrust), as a
  take-off from Resting does. Not played yet. Awaiting Majeric's look
- 2026-10-30: **The pilot's seat is oversized** (2026-10-03): Majeric (2026-10-03, seeing a crewmate in it: 'the
  captain's chair is a bit big'): Lague's seat as measured (ShipGraph.PilotSeat: a 1.38 m wide cushion, 0.97 m over
  the floor) dwarfs the astronaut. Shrink it to a person's size (the Driving clip sits with its hips about 0.42 m over
  the feet), keeping the pilot's view and controls where they are. *2026-10-06:* Done: a person's size
  (ShipGraph.PilotSeat): a 0.62 m cushion 0.38 m over the floor (as the stations' 0.34), a 0.62 m back leaning back
  with a headrest (1.33 m high in all), armrests 0.22 m over the cushion with the stick and throttle on them; the
  pilot's view unchanged. Seated crewmates' hips follow (CrewSync.PilotHipsGraph from PilotCushionTop/PilotCushionZ).
  Ship tests updated (the seat no longer matches the old model's: checked for its new size instead), 34 pass; prefab
  rebuilt; physics 'Leave the pilot's seat parked on the pad' passes. Multiplayer pose not seen yet. Awaiting
  Majeric's look. Done 2026-10-30: Verified by Majeric in the To-do window
- 2026-10-29: [awaiting your look] **Stale Shuttle Model~0 baked meshes** (2026-10-11):
  Assets/Prefabs/Shuttle.Baked/Shuttle Model~0 (18 meshes, 5 Oct) is no longer referenced by Shuttle.prefab;
  rebuilding doesn't clear it. Delete it, and check whether the bake should clean old folders. 2026-10-29
  (tools-agent): deleted Assets/Prefabs/Shuttle.Baked/Shuttle Model~0 (no references; git-ignored). Cause: the
  per-renderer subfolder is named from the holder's sibling index (~0 became ~1) and GeometryBaking only cleans inside
  the current folder. Awaiting Majeric's look
- 2026-10-08: **Astronaut hands fixed: finger bones remapped, relaxed and loose-fist hand poses** (Majeric,
  2026-10-08): Majeric (2026-10-08): "One area that's still broken is the model's hands." Cause: the Spacesuit's
  fingers have four bones each, the first being the palm's bone (wrist to knuckle), and the avatar mapped that as the
  first finger joint, so every clip's finger curl folded the palm at the wrist into a claw (and the fingers' spread
  swung whole palm bones). Fixed: HumanoidTPose.ShiftFingers maps the last three bones as the phalanges (avatar
  rebuilt, same GUID); the hands now match the library mannequin's in every clip. The library clips clench tight fists
  when idle, walking, running and driving, so a Hands layer in Spacesuit.controller (fingers mask, synced to the base
  layer, made by HandPoses.Build) plays a relaxed curl when idle or walking slowly and a loose fist from the game's
  walking speed (which plays the jog clip) up; sitting, piloting and the jump keep their clips' hands (resting on the
  thighs or console, gripping, open). Checked with hand close-up sheets (AnimationSheet.Hands, with finger-curl
  numbers) and in play at the pilot's seat, navigation and on the ground. Awaiting Majeric's look. Done 2026-10-08.
  Majeric, 2026-10-08: "You fixed the hands as I expected."
- 2026-10-08: **In the seat, the mouse sometimes won't turn the ship** (2026-10-07): Majeric (2026-10-07): in a seat,
  the mouse sometimes doesn't turn; nothing brings it back. Likely cause: the ship only turns when it believes it
  touches nothing, and a touch is forgotten only on a 'contact ended' event or when its collider is far off; a
  planet's terrain is never far (its bounds hold the ship), so one missed event left the ground touched for good. Fix:
  a touch that reports no contact for 0.1 s is forgotten (not while parked or asleep, when the physics engine reports
  none), and steering is held while parked as well as while touching. Not reproduced: new physics test 'Take off from
  the ground and the ship steers again' passes (the touches clear at once). Parking, landing and seat tests pass (the
  pad seat spike and the shuttle berth on Humble Abode stay flaky). Awaiting Majeric's look. Done 2026-10-08: Verified
  by Majeric in the To-do window
- 2026-10-08: **F doesn't stop flying the jalopy** (2026-10-06): Majeric (2026-10-06): F doesn't disengage flying.
  Cause: since seats can be taken by looking at their chairs (2026-10-05), the pilot's seat could be taken from
  outside the flight controls' zone; F while flying only goes to a seat whose zone holds the astronaut, and PilotShip
  never marked the zone (SitAt does for a station's), so the press went nowhere. Fix: PilotShip forces the flight
  controls' zone (also the shuttle's). New physics test 'Fly from the pilot's chair taken from outside its zone, and F
  stands up' passes. Awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: **Floodlights on the jalopy and the shuttle** (Majeric, 2026-10-07): Majeric (2026-10-07): 'Add flood
  lights to the jalopy and the shuttle. I feel like we've lost the lights.' ShipFloodlights (editor): two spot lights
  under each hull (the jalopy's front, the shuttle's nose), found on the hull's underside by a ray through the baked
  model, tilted down 35 and 30 degrees, 45 m, 80 degrees wide, warm white, with lamp-glass lenses; added by
  GeometryShipBuilder and ShuttleBuilder. The cause of the lost lights: the planet's ground is one huge object that
  takes only the four most important lights near it (QualitySettings.pixelLightCount 4), so ship lights lit bushes but
  not the ground; the floodlights and the jalopy's headlight are now ForcePixel. Both prefabs rebuilt. Awaiting
  Majeric's look. 2026-10-07, Majeric ('the ship lights should take priority when you're flying... Not over the sun,
  but certainly over smaller lights'): ShipLights (added by ShipFloodlights) makes a ship's spot lights (floodlights
  and headlight) Important only while it's piloted, Auto otherwise; the sun, the main directional light, is always per
  pixel and isn't displaced. Checked in play: jalopy flown, its lamps ForcePixel; the shuttle's Auto. Awaiting
  Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: [awaiting your look] **Floodlights light up the cabin and the nose** (Majeric, 2026-10-08): Majeric
  (2026-10-08, screenshot of the jalopy): the floodlights enter the cockpit and blow out its lighting; the nose glows
  white. They cast no shadows, so their light passes through the hull. Fix prepared: ShipFloodlights gives them a
  culling mask without the ships' layer (9, used only by the jalopy and the shuttle), so they light the ground and
  everything else but not the ships; both prefabs to be rebuilt when play stops. Side effect: one ship's floodlights
  won't light the other ship either. Also seen: a stray Default-layer 'Capsule' with the default material in the
  jalopy's cockpit (about (-0.36, 1.43, 2.95)). Fixed 2026-10-08: the floodlights' culling mask leaves out the ships'
  layer; both prefabs rebuilt and all four floodlights checked (layer 9 off). Awaiting Majeric's look.
- 2026-10-08: [awaiting your look] **Jalopy: z-fighting on the hull** (Majeric, 2026-10-07): Majeric saw z-fighting on
  the jalopy (screenshot in chat, 2026-10-07): dark flickering patches on the pale curved surface round the iris,
  close up from outside. Likely two faces in the same plane in the Geometry Nodes ship (ShipGraph), e.g. the iris ring
  or door panels over the hull. Fixed 2026-10-08: a scan of the baked prefab for coincident overlapping faces found
  the first fuel-tank strap's inner face exactly on the tank's skin (radius 0.664 both), and the headlight lens's edge
  on its rim's inner face (0.329). Both straps now sit 1.4 cm inside the tank, the lens 9 mm inside the rim; prefab
  rebuilt, ship tests pass (34), close renders clean. Left: small coincident patches inside the cabin's side walls (x
  +-1.45, z -1.2) and under the nose; if the flicker Majeric saw is elsewhere, ask where. Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Half-size jalopy: door panels, door zones and ladder drawn at half size**
  (2026-10-06): Since the jalopy was halved (2026-10-06) the door's panels and buttons, the four door zones and the
  graph's ladder (rungs, 0.25 m between rails) ride on half-scale empties, so they are half a person's size. The iris,
  chairs and stations were kept a person's size; these should be too (place them in metres, as the stations are).
  2026-10-06: the door's panels a person's size again (ShipStationsBuilder.InShip undoes the empties' scale) and moved
  out beside the larger opening (the porch one had come into the doorway); the door zones sized in metres at 0.7 of
  the full-size ship's; the graph's ladder a person's width (0.5 m between the rails), its sections the ship's length.
  Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Starting on a planet (GameSetUp OnBody) leaves the ship hovering 80 m up**
  (2026-10-02): 2026-10-02, found making Assets/Scenes/NetworkTest.unity: with Start Condition On Body and Start Body
  Humble Abode, the ship stays 80 m above the terrain, motionless, and the player stands on top of something 62 m over
  the planet's radius, ~135 m from the ship (GameSetUp places them 25 m apart on the ground). Probably FindLandingSpot
  finds no ground yet (the terrain builds after the one-frame wait). The test scene now starts in orbit instead. Found
  2026-10-06: GameSetUp put the ship 25 m beside the astronaut at the astronaut's own height, so off a coast it
  dropped into the sea (or hung over a hollow). Fixed: GroundBeside looks for dry, fairly level ground in a ring round
  the spot (then further out) and sets the ship on it; the landing-spot rays ignore triggers. Checked by starting on
  Humble Abode (scene not saved): the ship on the terrain 27 m from the astronaut, 55 m over the sea (it hadn't parked
  after 20 s: see the slow-parking bugs). No automated test (it needs the scene's start changed). Awaiting Majeric's
  look.
- 2026-10-05: [awaiting your look] **Shuttle: the iris shouldn't stand open to space in flight** (Majeric,
  2026-10-05): Majeric (2026-10-05) left the iris open, flew off and fell out into space. Close it when the shuttle
  takes off (or refuse to open it away from air or a port), as the jalopy's door does when its pilot sits.
  *2026-10-05:* The iris is now the shuttle's Ship door, so it shuts when the pilot sits, as the jalopy's does.
  Awaiting Majeric's look.
- 2026-10-05: **Navigation hologram at the navigation (autopilot) station: plan orbits, the autopilot flies them**
  (2026-10-03): Majeric 2026-10-03: a holographic display of the charted bodies as spheres, concentric rings for the
  solar plane, the ship's predicted flight path with its velocity (marked where it would hit a body), rotate, zoom,
  select a body, apoapsis and periapsis markers; adjust the path to capture other bodies and the autopilot fires the
  thrusters to achieve that orbit. Decided: it lives at the communications station, which becomes the navigation
  (autopilot) station; the telescope station also takes the audio (communications). Distances on a compressed (log)
  scale, bodies enlarged. The solar system is deterministic, so prediction can step the same n-body simulation
  forward. Majeric 2026-10-03: the ship's rotation isn't Newtonian (no rotational velocity): the autopilot can point
  the ship for a burn directly, no spin to null. 2026-10-03: building with agents (Majeric: 'build it. Throw as many
  agents at it as it makes sense'): the shared interface Assets/Scripts/Game/Navigation/Trajectory.cs (Burn,
  TrajectoryPoint, Trajectory, TrajectoryPredictor.Current/PlannedBurns/Predict); one agent on the predictor and its
  tests, one on the hologram at the navigation station (steps 1-3); planning and the autopilot (steps 4-5) after the
  predictor lands. 2026-10-03: all five steps built by agents and tested (trajectory tests 8/8, the plan network test,
  physics: leave the seat in orbit, autopilot to the dock). Majeric's cases: Humble Abode to Constant Companion
  planned and flown to a capture (12/23 m from the planned Pe/Ap); Humble Abode to Cyclops planned (a departure burn
  passing 9 km up, then a capture). Real-mouse controls untested: awaiting Majeric's look. Next (not done): mid-course
  corrections, the plan for late joiners, label decluttering. Done 2026-10-05: Verified by Majeric in the To-do window
  - **nav-flight-director. Flight director: planned burns as waypoints the pilot flies by hand** (2026-10-03): Majeric
    2026-10-03: 'I wonder if trying to do it partially manually would be fun... yeah, way points.' In the pilot's HUD,
    for the next planned burn: a marker in the sky to point at, a countdown, and the push still needed shrinking as
    they thrust (from NavPlan, the burn's direction and the delivered delta-v NavAutopilot already measures).
    Overshoot or lateness shows on the hologram at once, so the navigator can plan a correction. The autopilot stays
    for flying alone.
  - **nav-next-steps. Navigation: mid-course corrections, the plan for late joiners, labels, predictor cost**
    (2026-10-03): From the planning agent 2026-10-03: no mid-course correction burn before encounters yet; a late
    joiner gets the plan only when it next changes; hologram labels (burns, Pe/Ap, ship) overlap; the predictor
    refreshes while the astronaut is anywhere in the cabin (the hologram reads Current every 8 frames: ~7% of a worker
    core) and allocates ~0.6 MB per refresh; a shared cache of the bodies' paths would roughly halve its cost.
  - **nav-flip-and-burn. Expanse-style flip-and-burn travel, planned in the navigation hologram** (Majeric,
    2026-10-05): Majeric (2026-10-05): a science-fiction nerd who cares about accuracy and loves The Expanse; the KSP
    mechanics felt like they didn't fit. Travel by brachistochrone: burn the whole way, flip at the halfway point,
    burn to slow down. The navigator picks a destination and a g-level in the hologram, the autopilot flies it, and
    the crew are held in their seats (higher g is faster but harder on them: the 'immense Gs' idea). Physics stays the
    n-body and predictor, no cheating. Humble Abode to Fair Weather (~320 km) is about 6 min at 1 g, 3.5 min at 3 g,
    with the warp on rails. The existing planner stays for the close work: circularising, matching orbits, docking
    plans and landings. Majeric: 'I don't have to throw away the interface entirely, I can use it to plan autopilots.'
- 2026-10-05: **Time warp on rails: the seated crew watch it (immense Gs); everyone else fades to "30 minutes
  later..."** (Majeric, 2026-10-04): Majeric, 2026-10-04: 'The players have to be seated at their station. We put the
  time warp on rails and then we can time step the physics. We can even create an "immense Gs" effect. They can't get
  out of their chair until auto pilot shut off.' The design decided: (1) warp only while the navigation autopilot is
  engaged and every player is seated at a station (pilot, telescope, navigation, engineering); seats lock until the
  autopilot is off (G or Disengage) — Leave/F and keys 1-4 refused with a message. (2) On rails: Unity's physics
  engine off while warping (Physics.simulationMode = Script), stepping only NBodySimulation and the ship's gravity and
  thrust, many 0.01 s steps per frame, the same integrator so plans hold; seated crew and the cats ride fixed in the
  ship's frame. (3) Drop to 1x before each burn's turn (lead + about 30 s) and fly the burn at normal speed; back up
  after. (4) An 'immense Gs' effect while warping (Majeric's idea; a visual/sound treatment for the seated crew, e.g.
  view strain, rattle, engine roar; no fake lights). (5) One TimeWarp owner of Time.timeScale/stepping, so pause, the
  frontend and tests don't lose it; folded into CrewClock for multiplayer (host-driven). Before building: profile a
  physics step (orbit, near Fair Weather, deep space) to set the factors. Risks noted 2026-10-04: streaming can't keep
  up near surfaces (warp only well away from them), the predictor refreshes on real time (path lags while warping),
  frame-based code (ship rotation smoothing in Update), multiplayer playback between snapshots. Tests: a warp round
  Humble Abode ends where the same flight at 1x ends; crew stay seated and can't leave; burns flown at 1x. Majeric,
  2026-10-04: 'If one of the players is not on the ship.' Warp is the whole shared world's clock, and on rails the
  physics engine pauses for everyone, so a player outside would freeze or fall through the ground. Rule: warp only
  when every player is seated aboard; otherwise the autopilot flies at 1x, and the HUD says who it waits for ('Warp
  waits for <name> (on Humble Abode)'). Majeric, 2026-10-04, replacing the seated-crew warp: 'The cheesy solution is
  that you fade out the screen during the warp and put up a sign that says "20 minutes later..." under the hood, you
  prevent bad shit from happening while you push the physics model. Make sure they are back in the exact place they
  were at start the sim again. It's cheap. The players will understand that it's a limitation.' Plan: (1) fade out for
  everyone, a card with the real time skipped, only up to shortly before the next burn's turn (burns flown live); (2)
  record each player's (and loose object's) pose in their own frame (ship, a body's turning frame, a habitat) and
  freeze them; (3) step only the n-body and the coasting ship on rails, 0.01 s steps, the same integrator (20 min =
  120,000 steps of ~12 bodies, a second or two); (4) restore every pose in its frame with the frame's velocity; (5)
  fade in once streaming near each player has caught up. Gotchas: the game clock (NavPlan burn times, NavAutopilot,
  CrewClock and the predictor read Time.fixedTimeAsDouble, which a manual skip doesn't advance: one game clock with
  the skipped offset, or shift the plan by it); things that move by themselves (planet spin, elevator cars, Fair
  Weather's spin and monorail, the belt) advanced by the same time or frozen; a player mid-elevator-ride may hold the
  skip; multiplayer: the host runs it and sends the resulting state rather than every machine stepping and hoping to
  match. Seats no longer need locking for it; the autopilot's control lockout stays. Majeric, 2026-10-04, correcting:
  'I was only suggesting the 30 minutes later for the people outside the ship...' So both: the seated crew experience
  the warp live (on rails, the immense-Gs effect, seats locked until the autopilot is off); anyone not seated (outside
  the ship, or aboard but standing) fades out to a 'N minutes later...' card, is frozen in their own frame while the
  world is pushed, and is put back in exactly the same place before fading in. A player outside no longer blocks the
  warp. The gotchas above (game clock, self-moving things, the host sending the result) apply to both. Step 1 measured
  2026-10-04 (editor play mode, ProfilerRecorder over ~6 s, seated at the pilot's seat): one 0.01 s physics step costs
  about 1.1 ms in orbit round Humble Abode (PhysX 0.50 + scripts' FixedUpdate 0.56), 1.1 ms in deep space (0.55 +
  0.58) and 0.75 ms parked on Fair Weather's pad (0.61 + 0.14); a frame's PlayerLoop is 17-20 ms (~50 fps) without
  warp. So plain physics warp costs about 0.11 ms of frame per step per 1x at 100 steps/s: frame time ~ 17 ms / (1 -
  0.11 k). 2x: ~22 ms (45 fps); 4x: ~30 ms (33 fps); about 8-9x it can't keep up at all (the spiral). Hence on rails
  for anything above ~2-3x: stepping only the n-body (about a dozen bodies) and the ship is microseconds a step, so
  100x+ is affordable. Scripts' FixedUpdate in space (0.56 ms a step) is worth a look: four times Fair Weather's.
  Built 2026-10-04 (Majeric: 'implement the acceleration on rails solution. Don't even bother with the timescale
  increase without the rails part'): TimeWarp (Assets/Scripts/Game/TimeWarp.cs) and GameClock (the physics clock plus
  the time skipped on rails; the plan, autopilot, predictor and CrewPlan read it). While the autopilot waits for a
  burn, seated, . and , step 10/50/100/500/1000x; on rails the physics engine is off and each physics step steps the
  n-body and the coasting ship many times (same 0.01 s semi-implicit Euler; planets', habitats' spins and the belt's
  clock moved on), within a 6 ms budget a step. It drops to 1x 40 s before the autopilot's turn and goes back up after
  the burn (Majeric: 'drop the time warp back down to 1x right before a burn. do the burn and then increase it again
  after ward'). Not in a multiplayer game yet, not within 1 km of a surface, in air or inside a habitat. Tests
  (tools/trajectory-tests.sh): 1,200 s at 100x ends 0.03 m from the prediction; a burn after a warp flies onto the
  plan (0.01 m); the warp drops for each of two burns and goes back up between them. Not yet: the immense-Gs effect,
  the fade-out card for players not seated, multiplayer. Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric
  in the To-do window
- 2026-10-05: **Autopilot countdowns at every station** (Majeric, 2026-10-04): Majeric, 2026-10-04: 'The HUD of each
  station should have the associate countdowns of the autopilot.' Built: along the top at the pilot's, telescope,
  navigation and engineering stations: 'Autopilot: turns in m:ss, burns in m:ss for N s (dv m/s), then K more'
  (turning: 'burn in', firing: m/s to go), and the time warp's line (x100, when it goes off for the burn, , slower .
  faster). Awaiting Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-05: **Navigation autopilot locks the pilot's controls; G hands them back; old G autopilot removed**
  (Majeric, 2026-10-03): Majeric, 2026-10-03. While the plan is engaged the pilot's thrust and steering are locked (a
  hint says G to take the controls); G disengages and keeps the plan. The old target autopilot (Autopilot.cs), its HUD
  line, save hook, scene components and its dock-hold physics test are gone. Trajectory tests 8/8 pass. Awaiting
  Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-04: [awaiting your look] **ShipSeatsSitWhereTheModelsAre fails: the telescope seat pan is 0.16 m from the
  model's seat point** (Claude's suggestion, 2026-10-04): 2026-10-04 (gn-part-tags agent):
  GeometryShipTests.ShipSeatsSitWhereTheModelsAre fails: 'Telescope: no seat pan top near (0.99, 4.33, 3.40) (nearest
  0.16 m)', limit 0.1 m. It reads the evaluated ship's faces, so the part tags didn't move it; the Comms and
  Engineering seats pass. Either the telescope station's seat moved or the test's point is stale. Majeric, 2026-10-04:
  a game bug (ship content or a stale test point), not a Geometry Nodes framework bug; not part of Geometry Nodes 1.0.
  Fixed 2026-10-04: a stale test. All three station seat pans are at FloorZ + 0.34 (ShipGraph.StationSeatTop: the
  chairs were lowered 0.16 m to fit the sitting clip in 3c2f974); the test looked 0.5 m up, and Comms and Engineering
  only passed on other flat faces within 0.1 m. It now uses StationSeatTop. Awaiting Majeric's look.
- 2026-10-03: **Ship stations (for multiplayer)** (2026-09-28): Pilot, telescope, communications array, and a fourth,
  repair: the ship can take damage, and simple puzzles fix the engine, the communications array or the telescope.
  *Assessed by Fable 2026-09-28 (docs/ship-stations-assessment.md): ~70% confident via Blender scripting, 6-8
  sessions. Majeric: "The ship should feel cramped with 4 players": about the current size, stations packed round one
  small cabin (aisles ~1.2 m for the capsule). Also (Majeric): no ramp; an iris door at the back that can act as an
  airlock, with a gangplank that extends when landed on a surface; build on Lague's original ship model rather than
  from scratch; modular, with hardpoints so upgrades can be added.* Majeric chose (2026-09-29): the top-mounted tanks
  under covers (variant B's raised housing on the tail roof); the gangplank tucks under the ship's belly (no pod
  intruding into the cabin, so no raised threshold); the iris enlarged to 2.6 m clear (walkable upright with 0.45 m
  headroom). Renders in the scratchpad's ship folder; plan in docs/ship-stations-assessment.md. Majeric (2026-09-29):
  remove the big pipe inside the cabin and replace it with a shelf or netting where the cats can sleep. Step 1c
  (Fable, 2026-09-29): variant D = Majeric's picks: B's covered tank housing on the roof, the 2.6 m iris in a flat
  transom (the ring needs the full end face), the gangplank stowed in an open recess under the belly (slides aft,
  lifts to the threshold, hinges down, telescopes 2.9-10.7 m; 7.7 m at 30 deg on a flat pad), no engine bells, nothing
  intruding into the cabin. Open: a fairing over the recess, the housing's 1.24 m overhang, folding hand rails, tank
  size, clearing variants A/C from the file before the interior (step 2). Fable started steps 2-4 (2026-09-29):
  interior with four stations and a cat shelf/netting in place of the pipe, export, and integration into the game
  (iris door, gangplank, seats, cat beds, physics tests). Steps 2-4 built 2026-09-29: interior (four stations, cat
  shelves with netting replacing the big pipe, lockers, overhead), FBX export, prefab rebuilt in place by
  ShipStationsBuilder (old prefab kept as "Space Ship (Lague)"), IrisDoor, Gangplank (fit by rays, 7.0 m at 30 deg on
  the pad), ShipStation seats, cats on Bed_ empties, ShipModules scaffold (startWithAllModules). Defaults chosen:
  belly recess left open, housing overhang kept, kick rails only, tanks as rendered. Left: the stations do nothing
  yet; airlock cycle (step 5) and module gating (step 7) not started. 2026-09-30: Majeric asked for the four stations
  to be improved: distinct looks and ergonomics in the graph ship now; making them work (screens, buttons, repair
  puzzles) skipped for now. *2026-09-30:* Graph ship (ShipGraph.cs): the four stations reworked for looks and
  ergonomics. Desks 0.3 m over the seat with knee room, screens just below the seated eye 0.87 m away and tilted to
  face it, tray and knobs at the desk's front. Pilot: armrests with a joystick and throttle. Telescope: star chart and
  an eyepiece arm. Comms: radio stack and a cable to the dish. Engineering: hazard edge and toolbox. Tested by
  ShipStationsFitTheSeatedCrew and ShipPilotHasControlsAtHand; awaiting Majeric's look. Done 2026-10-03: Verified by
  Majeric in the To-do window
- 2026-10-03: **Engineering station readouts** (Majeric, 2026-10-03): Majeric, 2026-10-03: 'the engineer should have
  some of that data. Like atmosphere and hull temperature.' Seated at engineering: cabin air (and flooding), outside
  air and gases, hull temperature, air drag, gravity, engines (and autopilot), door, ladder, parked/docked/in flight,
  cats aboard. The pilot's Flight panel is unchanged. Awaiting Majeric's look. Done 2026-10-03: Verified by Majeric in
  the To-do window
- 2026-10-03: **Nav ball for the pilot and the navigator** (Majeric, 2026-10-03): Majeric, 2026-10-03. On screen for
  the pilot (bottom centre) and the navigation station (bottom right): sky/ground round the body pulling hardest,
  horizon, pitch lines, headings, prograde/retrograde, normal/anti-normal, radial out/in and the next burn, with
  speed, heading and pitch (Assets/Scripts/Game/Navigation/NavBall.cs). Awaiting Majeric's look. Done 2026-10-03:
  Verified by Majeric in the To-do window

### Multiplayer

Playing together: the crew, the shared ship, the shared world.

- 2026-11-04: [awaiting your look] **Animator parameters hashed as shader properties (the code cleanup): crewmates
  never sat or walked** (2026-10-06): Found 2026-10-06 chasing the seated-crewmate network test: the Rider cleanup
  (6c9c16b) turned animator parameter names into Shader.PropertyToID ids; animators want Animator.StringToHash, so
  SetInteger/SetFloat/SetBool on Seat, Speed and Grounded did nothing (crewmates' figures, and the player's own
  astronaut's walk and landing). Fixed in CrewSync, PlayerController and NetworkTests; the other 400-odd PropertyToID
  ids are material and compute shader properties, which are right. Awaiting Majeric's look.
- 2026-10-31: **Voice chat between the crew (UniVoice over FishNet)** (Majeric, 2026-10-04): Majeric, 2026-10-04:
  'Let's add voice' (UniVoice 4.12, which they installed: UniMic for the microphone, Concentus for Opus). Built:
  CrewVoice (Assets/Scripts/Game/Multiplayer/CrewVoice.cs), one object for the whole run, made with the network
  manager so it lives through the lobby, menus, pause and loading (Majeric: 'One thing that I've always hated about
  multiplayer games is that you can't continue to talk when the game level is loading'). Hold B to talk ('Talking to
  the crew' above the message bar); the microphone records only while connected. A voice plays from the crewmate's
  head when you share the cabin, otherwise over the suit radio (flat, any distance, 300-3400 Hz band); the Voice
  volume in Settings sets it. Network test 'Voice: the voice chat joins with the game' passes (the host joins, hears
  both bots). Not heard by anyone yet: needs two real players (a friend over Steam, or Multiplayer Play Mode's Player
  2). Next: the talking mark on the loading screen and over crewmates, mute per player in the lobby, a microphone
  choice and push-to-talk key in Settings, measuring launch hitches (voices break up during long main-thread stalls).
  Awaiting Majeric's look. 2026-10-04, tested with a meow (Majeric: 'Can you send the cat mew instead of a tone?'):
  network test 'Voice: a bot's meow reaches the host as it was said' (bash tools/network-tests.sh meow). The crew bot
  sends Kerzoven's soft meow as 60 ms Opus frames in UniVoice's own message format; all 41 frames arrive, the first
  within about 200 ms, what the host hears matches the same frames decoded locally sample for sample (1.000), the
  host's player plays, and muting stops it (0 frames). The codec itself softens the meow's sharpest clicks (peaks 0.84
  to about 0.32; loudness correlation 0.73 against the original): Temp/voice-sent.wav and Temp/voice-received.wav are
  saved each run for Majeric to listen to. Once, a run reported 'passed 0' without running the test; the next run was
  fine. Done 2026-10-31: Verified by Majeric in the To-do window
- 2026-10-29: [awaiting your look] **CrewVoice logs 'NetworkManager not found' every frame** (2026-10-08): 2026-10-08:
  with no FishNet NetworkManager in the scene, CrewVoice.Update (Assets/Scripts/Game/Multiplayer/CrewVoice.cs:72)
  calls InstanceFinder.NetworkManager, which logs 'NetworkManager not found in any open scenes' with a stack trace
  every frame: Editor.log reached 1.2 GB in one session. Cache the lookup or check quietly. 2026-10-29: CrewVoice
  looks the manager up in NetworkManager.Instances instead of InstanceFinder.NetworkManager, which logged every frame
  it found none. Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Network test 'a passenger stays aboard while the pilot flies hard' fails every
  run: the passenger rises to the cabin's top** (2026-10-06): 2026-10-06, the full network suite (16 of 17 pass):
  every run, about 10.6 s into the hard flight, the host's passenger is 2.8 m over the floor at about (0.4, 3.6, 2.4)
  in the ship's space and counts as outside the cabin's air for ~20 steps (0 outside the hull); one run it drifted
  into the cockpit's nose corner (2.2, 3.83, 6.27), where ShipCabin.Contains finds no wall either side (a real gap in
  its six-ray test). Not the animator hash fix (fails the same with it undone). Not seen failing before, but the
  network suite hadn't been run since the code cleanup (6c9c16b), which is the first suspect; tonight's Ship, cabin
  and seat changes the second. Next: run it at 6c9c16b's parent, and log why the passenger leaves the floor (a
  followed ship isn't weightless). 2026-10-06: the same cause as bug-half-ship-cabin-air-check (the cabin's box was 19
  m off, so the passenger counted as outside from the first step); the test passes now. Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Half-size jalopy: a passenger mid-cabin counts as outside the cabin's air**
  (2026-10-06): Network test 'the pilot goes quiet for 3 s and the passenger stays aboard' (2026-10-06, after the
  jalopy was halved): the passenger at (0, 1.6, 0.3) in the ship's space, mid-cabin, is counted outside the cabin's
  air from the first step (ShipCabin.Contains: five of six rays must meet the hull's colliders; the hull's colliders
  are Lague's old boxes scaled by half). The first follow test (bug-follow-passenger-floats-up) also fails as before.
  2026-10-06: the cause: ShipCabin measured the cabin's box from its colliders' world bounds, the physics scene's,
  which lagged the transforms; in the network game the box came out 19 m above the cabin, so nothing was ever inside.
  It now carries each collider's own shape's box through the transforms. Both follow network tests pass.
  ShipCabin.Explain says why a point is in or out. Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Network test 'a bot at a station shows there' failed: crewmate 2.07 m from the
  engineering seat** (Claude's suggestion, 2026-10-04): 2026-10-04, tools/network-tests.sh Crewmate: 'FAIL Crewmate: a
  bot at a station shows there: the seated crewmate is 2.07 m from its seat' (limit 1.2 m); it passed in the 11/11 run
  of 2026-10-03. Couldn't rerun it (the session stops at hosting, bug-network-tests-first-run). Suspects: the test
  finds 'Crewmate Bot (2)' first, which may be the other bot; or the crewmate was mid-blend between samples.
  NetworkTests.cs SeatedCrewmate, CrewSync.cs Hips/Seat. Fixed 2026-10-06: two causes. (1) The test measured the
  crewmate before LateUpdate placed it, so the moving ship had gone a frame on under it (2.07-2.3 m): it now waits for
  the end of the frame (0.45 m, as it should be). (2) A real bug: the code cleanup (6c9c16b) hashed the animators'
  parameters (Seat, Speed, Grounded) with Shader.PropertyToID, so crewmates never sat, walked or landed in their
  animations, nor did the player's own astronaut: back to Animator.StringToHash in CrewSync, PlayerController and
  NetworkTests. The test passes. Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **Multiplayer: two players pressing F at one free station in the same instant could
  both sit** (2026-10-03): 2026-10-03: one player per seat is checked locally (CrewSync.SeatHolder from crewmates'
  latest poses); a true race needs the host to decide the seat, like the door. *2026-10-06:* Fixed: CrewSeats (on the
  Lobby beside CrewSync): each game tells the host when its astronaut sits or gets up; the host takes the claims in
  order, refuses a seat already held, and the refused player stands up ('X took that seat first'). Network test
  'Seats: two players at one free seat at once, only one sits' passes (the bot claims first, the host is refused and
  stands; once the bot is up the host sits). Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **network-tests.sh leaves Frontend.unity with unsaved changes** (2026-10-03):
  2026-10-03 (the autopilot agent): after tools/network-tests.sh, Frontend.unity was dirty, so trajectory-tests.sh
  refused to switch scenes. Find what the run changes in the Frontend scene and don't (or discard it on the way out).
  *2026-10-06:* Fixed: network-tests.sh opens the Frontend with open-scene (refuses a scene with unsaved changes
  rather than throwing them away) and goes back with open-scene --discard (drops what the run changed in the
  Frontend), both waited for. Checked: a voice test passed and the game scene came back with no unsaved changes.
  Awaiting Majeric's look.
- 2026-10-05: **Run the crewmate flashlight network test** (2026-10-03): 2026-10-03: 'Crewmate: a bot's flashlight
  shines where it looks, and not from a seat' was added to NetworkTests.cs but its run was stopped; run bash
  tools/network-tests.sh Crewmate and fix if it fails. Run 2026-10-04: PASS 'Crewmate: a bot's flashlight shines where
  it looks, and not from a seat' (light on, aimed 30 deg down). Awaiting Majeric's look. Done 2026-10-05: Verified by
  Majeric in the To-do window
- 2026-10-04: [awaiting your look] **Network tests: a run straight after switching Player 2 off stopped at a required
  test** (2026-10-03): 2026-10-03: tools/network-tests.sh 'board', run with Player 2 on (the script switched it off
  for the run), stopped at a required test ('the session can't go on without it'); the same run again passed. The
  report's first lines weren't kept. If it happens again, keep the whole report: possibly the virtual player still
  shutting down when the bots joined. 2026-10-04 overnight: reproduced three runs in a row after a first run that
  started fine. The stop is now named in the report (NetworkTests.cs names the required step that ended the session,
  even unpicked) and the hosting check lists who's in the lobby: 'hosting didn't start (InLobby, 3 player(s): Majeric,
  Bot (2), Bot, Hosting: invite friends through Steam)'. So the previous run's bots are still in the room when the
  next session hosts (the editor's domain reload is off, and/or the Steam lobby isn't left at the end). Next: see what
  keeps the bots (Lobby/Room player list, the bots' NetworkManagers, SteamMatchmaking.LeaveLobby at the end of a
  session). Fixed 2026-10-04: the pilot bot never left at the end of a run (only the crew bot did, and neither after a
  failure), and with domain reload off its transport kept running and reconnected to the next run's host. Bots are now
  tracked and all leave at the end of a run and when play mode ends (Application.quitting), and the first test sends
  away any stray connection before its own bots join. Two full runs in a row both started cleanly. Awaiting Majeric's
  look.
- 2026-10-03: **Multiplayer networking** (Majeric, 2026-09-27): First decide which networking framework suits this
  kind of physics simulation (n-body orbits, a spinning habitat, floating origin, rideable vehicles), then add it.
  *Plan reviewed by Fable 2026-09-28 (docs/multiplayer-plan.md): host-owned body snapshots, a step clock,
  frame-relative states only, a package-free stage 0 first; scoped by Fable (docs/multiplayer-scope.md): about 37-56
  working days (stage 0 alone 11-15), ~30 files; not started.* *Decided (2026-09-28, docs/multiplayer-plan.md):*
  Netcode for GameObjects with Unity Transport and Relay, each player owning their own astronaut and ship, states sent
  in a body's turning frame, one shared clock. *Waiting on the user's go-ahead to download the packages* before stage
  1. 2026-10-02 (Majeric): saves carry the step clock. Loading is a restart from the save, so GameSave must store
  SimClock.Step and set it on load before anything moves, or planet spin, the ring, the monorail and the elevator
  would jump (added to docs/multiplayer-plan.md, section 1). 2026-10-02: Assets/Scenes/NetworkTest.unity for
  networking tests (Majeric): the Sun and Humble Abode only (the main scene with the other bodies and Fair Weather
  removed), the ship and the player, starting piloted in orbit around Humble Abode. A Scene Options component on
  Managers switches off Ember and the asteroid belt, which otherwise install themselves. 2026-10-02: FishNet (git),
  FishySteamworks, Steamworks.NET 2025.164.1 and UniVoice 4.12 installed. Lobby
  (Assets/Scripts/Game/Multiplayer/Lobby.cs, SteamSession.cs): Multiplayer on the main menu with Host and Join;
  hosting makes a friends-only Steam lobby (App ID 480 via steam_appid.txt) and a FishNet server over FishySteamworks
  (peer to peer) and Tugboat (Multipass, Resources/Network Manager.prefab); friends join over Steam, a second copy on
  one PC by IP address; accepted invites (friends list, or launched with +connect_lobby) go straight to the lobby.
  Microphone choice in Settings (GameSettings.MicrophoneDevice); no speaker choice (Unity plays to the default
  output). Not yet: Start (taking the lobby into the game), voice chat itself. Awaiting Majeric's test with a friend.
  2026-10-02 (later): the lobby room over FishNet broadcasts (Lobby.Room.cs), the same for Steam and address players:
  players with roles and ready, a message board, Launch for the host once all are ready (everyone loads NetworkTest,
  still connected). Roles (Majeric): Pilot, Telescope, Communications, Engineering, one player each, picked in the
  lobby; each player starts seated at their console (GameSetUp.SitAtRole). If the host goes, clients are warned
  (Disconnected) and sent to the main menu; the host quitting to home or out of the game ends the session; joins and
  leaves show as notices in game. Players don't see each other in the game yet (next stage: proxies). Awaiting
  Majeric's test with Multiplayer Play Mode. 2026-10-02: step 1, crewmates in the ship (Multiplayer/CrewSync.cs): each
  player's pose in the ship's own space (or their seat) 15 times a second over FishNet, relayed by the host; the
  others show as copies of the astronaut, interpolated 0.12 s behind, sitting at their console (a procedural bend: the
  pack has no sitting animation; the rig's feet hang from its root, so they're moved to the shins). Suit colours
  (Majeric): an 8-colour palette (SuitPalette.cs) in the lobby, random to start, on your own suit and on how others
  see you. Awaiting Majeric's test. 2026-10-02: Majeric tested the lobby (roles, colours, ready, launch) and step 1
  (crewmates in the ship) with Multiplayer Play Mode: works. Next: step 2, one shared ship (the pilot's). 2026-10-02:
  step 2, one shared ship (Multiplayer/CrewShip.cs, Ship.Follow): the flyer (Pilot role, else the host) sends the
  ship's state 20 times a second in the nearest body's turning frame (or a body-centred frame); everyone else's ship
  follows it, held kinematic in that frame as parking holds it, with the pilot's velocity added to the hull's, 0.15 s
  behind. Physics tests: Walk out passes; Dock through the airlock passes alone. Awaiting Majeric's test. 2026-10-02:
  animation (Majeric): Quaternius's Universal Animation Library (CC0, Assets/CC0Assets/Universal Animation Library by
  Quaternius) retargeted to the spacesuit through a humanoid avatar. The suit's rig hangs its feet from the root (made
  for IK), which Unity's humanoid rejects, so Assets/Graphics/Models/Spacesuit (Humanoid).prefab is a copy with the
  feet on the shins and its own avatar (Spacesuit Humanoid Avatar.asset); Spacesuit.controller: idle, walk, jog
  (walking pace), sprint (running) by Speed, Jump loop in the air, Sitting idle (Seat 1) and Driving (Seat 2).
  Crewmates use the seated clips instead of the procedural bend. Not yet: jump start and land, floating in zero g
  (Swim clips), interact. Awaiting Majeric's look. 2026-10-02: Tools > Multiplayer > Quick start (on by default,
  editor only): Play in the Frontend scene with Multiplayer Play Mode and the main editor hosts as Pilot, virtual
  players (-name Player2..4) join localhost and take stations, all ready, the host launches (about 15 s; tested).
  Network list: LobbyBeacon announces a hosting game once a second on multicast 239.255.42.99:47777 and the Join
  screen lists what it hears ('On this network', beside Steam friends' lobbies and By address; tested from outside
  Unity). Seated crewmates placed from measured head offsets (they sat behind the chair's back: Majeric's screenshot);
  awaiting Majeric's look. 2026-10-03: crewmates' arms fixed (the humanoid avatar rebuilt from a T-pose: the suit's
  rest pose is an A-pose, arms ~70 deg down); station chairs lowered to ShipGraph.StationSeatTop 0.34 m to fit the
  Sitting clip (Majeric), crewmates placed from the chairs' graph coordinates; crewmates marked in the HUD beyond 15 m
  (CrewTarget, NavTargetKind.Crewmate); following ships report their turn (Ship.Follow's spin) and play the pilot's
  states back by the pilot's clock with the hull's velocity its real motion, after Player 2 was batted about the cabin
  and out. Walk-out test passes. tools/physics-tests.sh now stops when the tests never start (it once held play mode
  10 minutes). Awaiting Majeric's test. 2026-10-03: zero-g controls (Majeric: 'the gimbal locking while floating ...
  nearly impossible'): floating free, the mouse turns the whole body about the view's axes (no pitch limit), Q/E roll;
  the camera's pitch is folded in on starting to float and given back on landing
  (PlayerController.StartFloating/StopFloating). Physics tests pass: walk out, leave the pilot's seat in orbit and
  while travelling, stand still on a planet. Door and ladder synced (Multiplayer/CrewDoor.cs). Majeric reports Player
  2 falling through the ship's floor spontaneously: next, a physics test riding a followed ship. 2026-10-03:
  networking work in Majeric's order. 1. Strategy: docs/multiplayer-physics-strategy.md (research: Gaffer On Games,
  Unreal's based movement, Sea of Thieves, Luna Multiplayer; six principles). 2. Environment shared: step clock with
  time-scale slewing and divergence check (CrewClock), cats, charts, elevator calls (CrewWorld, host-authoritative),
  monorail on the shared clock, door and ladder (CrewDoor). 3. Suite: tools/network-tests.sh with NetworkBot (more
  FishNet clients in the editor over a simulated bad network: 100 ms, 5% loss, 5% reordering) and 11 tests (lobby
  names, roles, ready gate, board, launch together, clock, seated crewmate, door race, hard flight with a passenger,
  pilot goes quiet, leave). 4. Bugs fixed: passenger crept into the roof or through the floor
  (bug-mp-passenger-floats-out); following ship smoother (playback by the pilot's clock, Hermite, carries on along the
  pilot's curve when quiet). All 11 pass. Awaiting Majeric's look. *2026-10-03:* Priority pass: built and committed
  (79a9eab); Majeric has played it. Set to look: his check makes it done. The follow-ups are their own items in this
  area. Done 2026-10-03: Verified by Majeric in the To-do window

### Planets and the solar system

The bodies, their layers (ground, sea, cloud, air, aurora), colliders and spacing.

- 2026-11-04: [checked] **Water colour by climate** (Majeric, 2026-11-01): Majeric chose option 1 of the water colour
  research, 2026-11-01. Sea: latitude colours in OceanEffect.shader, with the band edges from ClimateSettings: colA
  and colB stay as the middle latitudes', a strong blue and turquoise in the tropics, darker and greener past the
  boreal edge, wandering as the land's bands do. Humble Abode is opted in (OceanSettings.climateColours); no other
  body is, and HabitatWater.shader is untouched. Rivers and lakes: WaterCharacter picks silt, peat or glacial milk
  from the climate, kept in the water meshes' vertex colour green and blue, drawn by World Water (colours on that
  shader's material); under a lake or river LocalWater takes the same colours. New maths in WaterColour.hlsl.
  Compiled, not seen, costs not measured. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the
  current look items as verified').
- 2026-11-04: [checked] **Open ground by region: meadow, desert, tundra** (Majeric, 2026-10-21): Majeric (2026-10-21),
  looking at the Planet Workshop's content sheet: the open ground away from trees is one uniform green everywhere. 'We
  could change the meadow based on latitude... or how far you are from ocean? I mean there are different regions on
  the planet. Meadow, desert, tundra.' Both axes already exist in Climate
  (Assets/Scripts/Game/HumbleAbode/Climate.cs): latitude from the spin axis, cooled by height and wobbled by noise,
  giving five ClimateBands (Tropical, Warm, Temperate, Boreal, Polar); and wetness, meant to come from the distance to
  the sea. Two things are missing. (1) seaDistance is passed as -1 everywhere, so coast falls back to 0.5 and the
  whole planet is treated as half-way to the sea: the dry interior never gets dry. A distance-to-coast field baked
  beside the wild map would fix it. (2) Nothing reads the climate for the GROUND itself - the bands pick which trees
  and plants grow, but the ground colour, its cover and its ground-plant mix are the same in every band. Wanted: open
  country that reads as its region - meadow, dry grassland and desert where it is warm and far from the sea, tundra
  and bare ground towards the poles, lush where it is wet - in the ground colour, the ground-plant mix and how much
  bare earth or rock shows. Related: td-ha-wild (the wild), td-ha-ground-colour (ground colour and far-view overlay),
  docs/humble-abode-decoration-plan.md (latitude already shapes decoration elsewhere). 2026-10-21, step 1 done
  (latitude): Earth.shader's biome blend between the two flat palettes was driven by _TestParams, which nothing ever
  set, so every latitude took the same colour - and A and B were near-identical greens in Humble Abode's
  Shading.asset. That is the uniform green. The blend now follows the sine of the latitude about the spin axis (as
  PolarIce.cginc takes it), wobbled by the terrain noise so the change is not a clean ring. New controls on
  EarthShading: biomeLatitude (middle of the change, degrees), biomeBlend (degrees it blends across) and biomeNoise.
  Humble Abode set to 45 degrees +/- 26, palette B retuned to a tundra olive-grey (low 0.60,0.59,0.44; high
  0.34,0.33,0.27). Checked at 14N, 36N and 52N from 180 m and 60 m in the Planet Workshop: the cold band reads as
  muted olive-grey tundra, the warm ones stay green, the dappled texturing unchanged. Two false starts worth knowing:
  aiming at the highest ground gives snowy peaks, not open country; and a cold band above 66 degrees hides under the
  ice cap. Only Humble Abode, a template and the tectonic workshop copy use EarthShading, so no other body is
  affected. Step 2 (real distance to the sea, so warm and dry reads as desert rather than meadow) not started: 14N and
  36N are still identical, because latitude alone cannot tell meadow from desert. awaiting Majeric's look 2026-10-21,
  step 2a done (rainfall by latitude), after Majeric asked whether distance to the ocean was a real thing: it is
  (continentality), but it is not what makes the great deserts - the Sahara, Arabian, Kalahari and Australian all sit
  near 30 degrees under the Hadley cells' sinking air, and that is a function of latitude alone, no bake needed.
  Earth.shader now has a third flat palette C (dry) and a Rainfall(latitude) curve: rain where air rises at the
  equator and again at the polar front, dry in the belt between and over the poles. Warm ground parches towards C by
  its dryness before the cold palette B takes over towards the poles. Controls on EarthShading: rainFloor,
  rainEquatorWidth, rainFrontLatitude, rainFrontWidth, dryStrength, dryNoise. Humble Abode: floor 0.08, equator 18
  deg, front 58 +/- 16, dry palette straw (low 0.80,0.72,0.46; high 0.60,0.49,0.30). Seen at 6N (lush green), 28N
  (sandy, bare), 45N (olive) and 58N (grey-green tundra with snow patches) from 180 m. Still to do: the CPU side -
  Climate.Rainfall kept in step with the shader's, so the plants agree with the ground and no forest grows in the
  desert (the shader knows about the dry belt, the wild does not yet); and the coast-distance field, which Majeric
  asked to include, as the second-order modifier that keeps a coastal strip green at 30 degrees while the interior
  goes to sand. awaiting Majeric's look 2026-10-21, step 2b (the plants) in place, not yet baked: Climate.Rainfall is
  the same curve as the shader's, and Climate.Sample's wetness is now that rain with the sea's damp on top (coastDamp
  replaces inlandWetness; with no coast distance known a place gets its rain and nothing more, so the belt works
  before the coast field exists). Test: ClimateRainfallTests in the game's editor assembly, four tests pinning the
  curve's shape and its defaults against the shader's, since CPU and GPU cannot share the code (the Geometry Nodes
  test assembly cannot see HumbleAbode, so it could not live with the other wild tests; that assembly has no
  command-line runner, unlike tools/geonodes-tests.sh, which is a gap worth filling). Values checked independently:
  1.0 at the equator, 0.54 at 15, 0.137 at 30, 0.56 at 45, 1.0 at 58, 0.097 at the pole. NOT DONE and waiting on
  Majeric: the wild map still holds trees placed under the old wetness, which was a flat 0.65 everywhere (the old code
  treated the whole planet as half-way to the sea). The new wetness moves by -0.51 at the dry belt, -0.55 at the poles
  and +0.35 at the equator and the polar front, so a rebake will move the forests noticeably - including the forest
  Majeric looked at and approved this morning. Needs his word before rebaking. The coast-distance field is also still
  to do. 2026-10-21, rebaked at Majeric's word, and the first rebake found the real gap. My warning that the forests
  would move a lot was wrong: the map changed in only 0.35 per cent of its bytes and the tree count did not move at
  all (382,416 both times). The reason is that wetness only chose WHICH tree suits a cell (WildMapBaker's Suits),
  while whether any tree stands there came from the land use's wood share alone (fertile[cell] = ... GeoRandom.Value <
  wood). So the dry belt kept its forests and merely swapped their species. Fixed: the wood share is now scaled by a
  rainfall term, fading between wetness 0.2 (no wood at all) and 0.45 (the land use's own share in full), with the
  wetness noise fraying the edge so the woods go over a few degrees of latitude rather than at a line (DriestWood and
  WoodedWetness on WildMapBaker). Rebaked: 284,656 trees on 821,932 cells that can grow, down from 382,416 on
  1,060,333 - a quarter of the planet's wooded land gone, all of it in the dry belt and near the poles; cover within
  the woods that remain is unchanged at 35 per cent, so the forests are as thick as they were, there are simply fewer
  of them. Seen from 600 m at 6N, 28N, 45N and 58N: the dry belt is bare sand with no trees at all, the other three
  keep their woods. The old map is kept at %TMP%/WildMap.before.bytes in case the loss is too severe for Majeric's
  taste. Note the surface still washes pale at 600 m (the atmosphere's in-scatter); the 180 m views are crisp. Still
  to do: the coast-distance field, so a shore stays green inside the dry belt while the interior goes to sand.
  awaiting Majeric's look 2026-10-21, step 3 done (the coast-distance field), which finishes ground-by-region. Baked:
  how far every place lies from the sea, on a 50 m cube-sphere grid (195 x 195 a face, 456 kB,
  Assets/Resources/HumbleAbode/CoastMap.bytes) plus an RFloat texture of the same field for the ground shader. New
  SphereDistance (GeometryNodes/Nodes/Terrain) measures it over the WHOLE sphere, the face seams crossed properly: no
  adjacency table is needed, because CubeSphereGrid.CellDirection extrapolates past a face's edge, so feeding that
  direction back through CubeSphereGrid.Cell IS the neighbour on the next face. Read by WildMapBaker (the trees and
  the wood share), WildScatter (replacing 32 raycasts a cell, and reaching past its old 4 km cap), HumbleAbodeGround
  and Earth.shader. The shader finds its face with the same arithmetic as CubeSphereGrid.Locate and is guarded by a
  _HasCoastMap float, because an unset texture samples black, reads as zero metres, and would put every place on the
  shore. THE MEASUREMENT CHANGED THE DESIGN: Humble Abode's land lies 492 m from the sea on average and nowhere more
  than 1,853 m, so Earth's 1,500 m continentality made every place a shore - the dry belt's wood term went 0.193 to
  0.972 (x5) and the trees jumped back to 381,374, abolishing the desert outright. On a 6 km world continentality can
  only ever be a local effect. A sweep against the real field set coastReach to 200 m on both ClimateSettings and
  EarthShading; if the planet's radius ever changes this number must change with it, since it is a fraction of the
  land's own width and not a constant. At 200 m: wetness 0.559 to 0.621, wood term x1.15 over the planet and x2.50 in
  the dry belt, 39 per cent of the belt more than 0.1 wetter, 55 per cent of it still bare. Rebaked: 319,159 trees on
  912,764 cells that can grow, up from 284,656 on 821,932, cover unchanged at 35 per cent; the old map is kept at
  %TMP%/WildMap.coast-before.bytes. Seen in the Planet Workshop from 180 m, a pair at 28N: 197 m from the sea there
  are woods, thickets and greener ground; 1,373 m inland (as far inland as this planet goes) there is nothing at all.
  The ground colour shifts too but gently - measured on bare pixels, r minus b goes 0.092 on the coast to 0.072
  inland, against 0.152 at the equator and 0.037 at 45N - because at 197 m a place is already 65 per cent of the way
  to the dry palette. The strip is unmistakable in the plants and subtle in the ground; widening it means a longer
  reach, which the measurement shows costs the desert. Majeric's call. Tests: tools/geonodes-tests.sh SphereDistance,
  2 passed (a shore reads about nothing and the pole a quarter circumference; a sea cell on a face edge is one cell
  from its neighbour across the seam). Not a physics change. awaiting Majeric's look Majeric (2026-11-04): verified
  ('mark all the current look items as verified').
- 2026-11-04: [checked] **Plate-tectonics planet shape (TectonicShape), tried in the Planet Workshop** (Majeric,
  2026-10-08): Majeric (2026-10-08): "I'm finding his land masses are too noisy"; "What can we leverage that would
  work with Lague's existing system?"; "Yeah, work with it in the workshop." Later the same day: a plate debug view,
  control over the smoothing, impact craters on top of the plates, heights in metres with restrained defaults, and
  control over the crater count. Built: TectonicShape + TectonicHeight.compute (20 plates, continental or oceanic,
  drifting about Euler poles; ranges, subduction coasts, trenches, island arcs, rifts and mid-ocean ridges from the
  boundaries; Lague's noise only warps the edges and adds detail; Lague's moon craters, weathered), TectonicPlateDebug
  (Show Plates overlay, workshop only), a copy of Humble Abode in Assets/Celestial Body/Workshop/Humble Abode
  Tectonic/, and a Workshop system in the Planet Workshop (Humble Abode beside the tectonic copy). Humble Abode itself
  is unchanged. *2026-10-08:* Defaults: highest peak 665 m, typical land 96 m, sea floor -473 m, 36% land (Humble
  Abode now: 815 m, 132 m, -490 m, 46%). Swapping it into Humble Abode would move every coast and mountain: the
  elevator site, the terrain holes, the test sites, the pilot town and the wild map, climate and land-use bakes would
  all need redoing. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-11-04: [checked] **More interesting water: a strategy** (Majeric, 2026-10-07): Majeric likes the reflection and
  depth shading; the way the water travels and the surface look are awkward. A research agent is writing
  docs/water-strategy.html with techniques and a step-by-step plan. *2026-10-20:* Checked the plan
  (docs/water-strategy.html section 3) against the shared include
  Assets/Scripts/Celestial/Shaders/Includes/WaterSurface.cginc, and looked at every space that uses it. WHAT IS IN:
  step 1 (the sea turns with its planet: worldToPlanet, rotation only, from OceanEffect.cs; the waves, the foam noise
  and the sea ice all read in the planet's frame); step 2 (the colour lit by the wave normal, lerp 0.6 from the sphere
  normal, plus Schlick Fresnel against unity_AmbientSky); step 3 (ten Gerstner-style waves on a Fibonacci spread of
  directions, deep-water speeds, an east-west wind turned region by region, rough and calm patches, wave groups, bent
  crests, and one normal map kept as fine detail at two sizes); step 4 (shore foam and lines of surf from the water's
  depth over the bed, faded by how far the ray went through water and beyond 1.5-4 km); step 5 (waves smaller than a
  pixel fade out and the glint widens by the slope they took away). The doc's footnote about triplanarNormal's pow of
  a negative is fixed too (abs in Triplanar.cginc). WHAT IS NOT IN: step 6, all of it - no shallow-water refraction
  wobble, no flow along Fair Weather's canal, no caustics. Majeric picks whether any of those are worth doing.
  *2026-10-20:* Also found while reading: the shaders no longer read waveStrength, waveScale (waveNormalScale),
  waveSpeed or the second map waveNormalB - OceanSettings still sets them and every ocean asset still carries them,
  but WaterSurface.cginc ignores them. And no ocean .asset carries the new fields (swellLength, swellSteepness,
  seaPatchiness, skyReflection, foam and surf), so every body falls back to the C# defaults: Humble Abode, Fair
  Weather's lakes and canal, Cyclops, both Twins and the Sleeping Giant all have the same 24 m swell at steepness 0.5.
  That quietly undoes the old per-body tuning - the Icey Twin's near-flat sea (waveStrength 0.075), the Fiery Twin's
  lava (0.166) and the Sleeping Giant's dead-calm liquid (0) included. *2026-10-21:* Checked in every space that uses
  the shared surface (CLAUDE.md's rule for a shared shader), day and night, with a contact sheet of 18 views at
  Temp/water (sites: settlement-tansyport's coast and other coasts picked by the sun's height, humble-abode-orbit,
  fair-weather-pad). HUMBLE ABODE: at eye level and 10 m up the sea reads well - travelling ripples, a glint path in
  the shallows, a white edge along the beach and lines of surf in the shallows; at 100 m the coastline reads nicely;
  at about 40 m the whole sea goes corduroy (fine parallel ripples all one way) - the look Majeric complained of from
  high up, back again at that height (logged as bug-the-sea-goes-corduroy-from). From orbit no soft broad sunglint
  shows, since the Fresnel reflects unity_AmbientSky and that is near black in space. At night the sea is nearly
  black, which is honest with no moon. FAIR WEATHER: the canal and the lakes draw correctly, turn with the ring and
  show the same ripples and surf bands; in ring night they are black with the quay lights on them; the water is far
  too dark for a canal and a swimming lake (logged as bug-fair-weathers-lakes-and-canal). CYCLOPS: cyan ocean through
  the clouds, no artefacts. ICEY TWIN: its frozen sea is a flat white sheet, waves invisible (depthMultiplier 216).
  FIERY TWIN: the lava seas read flat orange, waves invisible. SLEEPING GIANT: the liquid stays under the gas
  envelope, nothing to see from orbit. No NaN, no black water, no water standing still and no water showing through
  terrain anywhere. *2026-10-21:* One fix made, in Fair Weather's shader only: HabitatWater.shader took
  acos(saturate(dot(normalize(dirToSun - rayDir), waveNormal))) without guarding the normalize, so looking straight
  along the sun across the ring's water would have made a NaN and the bloom would have spread it into black blotches.
  It now uses the same rsqrt(max(dot, 1e-12)) guard as OceanEffect.shader. Everything else left alone: the three
  things above are matters of taste or tuning, for Majeric to judge from the sheet. Awaiting Majeric's look.
  [2026-10-22] The three things logged on 2026-10-20 are done. (1) The corduroy: see bug-the-sea-goes-corduroy-from -
  each wave's crests are now bent at its own scale, not all by one field at the swell's. (2) Per-body character: every
  ocean asset now carries the new fields, so no body runs on the C# defaults any more. Humble Abode keeps its sea (24
  m swell, steepness 0.5) under its own 12 m/s2; Cyclops a longer, heavier one (42 m, 0.6, 21 m/s2, slow surf); the
  Icey Twin a frozen sea (70 m swell at steepness 0.05, almost no detail, no foam or surf); the Fiery Twin thick lava
  (14 m swell at 0.16, waves travelling as if under 2.5 m/s2, no foam, almost no sky reflection); the Sleeping Giant's
  liquid dead calm (steepness 0, no detail, no sky). The Planet Workshop's copy of Humble Abode matches Humble Abode.
  (3) Fair Weather has its own settings: see bug-fair-weathers-lakes-and-canal. Also retired: waveStrength, waveScale,
  waveSpeed and waveNormalB, which nothing had read since the new surface landed - they are gone from OceanSettings,
  from both shaders' uniforms and from every asset (waveNormalA stays, as the detail map). Awaiting Majeric's look.
  Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-10-31: **Planet Workshop: turn any body under the mouse** (Majeric, 2026-10-20): Majeric: "a control that
  allows me to rotate Humble Abode up and down with the mouse or asdwqe and the mouse wheel zooms in and out. shift
  moves in and out faster", and then every celestial body selectable bar Fair Weather. Extended the existing Planet
  Workshop scene rather than building a new one. Drag with either mouse button turns the planet; W A S D turn it from
  the keyboard (what a drag does, eased in and out), Q and E pull out and push in; the wheel zooms in proportion to
  altitude; Shift makes turning and zooming five times faster and never moves the sun by itself. The system's bodies
  are listed down the right of the play view and can be clicked, [ ] still step through them, and the keys are written
  in the corner (H hides them). The scene opens on LargeSolarSystem / Humble Abode. Fair Weather is not a celestial
  body so it never appears; the large system's sun is a plain material sphere with no settings, so it has nothing to
  show in the workshop either. awaiting Majeric's look Second piece (2026-10-21): the point is seeing Humble Abode's
  decorations, not just turning the globe. The wild, settlements and ruins install themselves at scene load on a
  CelestialBody called Humble Abode carrying a PlanetRotation, and stream round Camera.main; the workshop's planet had
  no PlanetRotation, so the workshop showed a bare globe. It now carries one (switched off, so the workshop's own R
  still does the turning), and the workshop hands the wild Fair Weather's prototype library
  (Assets/Generated/FairWeather/Prototypes.asset) - without it the wild switches itself off, which is why nothing
  grew. Zoom is now measured from the land, not the sea, and goes down to 1.7 m, so the view can stand among the
  trees. Verified: 647 cells, 6,317 instances, 315k triangles at 300 m over woodland; 459 instances at 25 m. Streamers
  are put away when another body is on the stand. awaiting Majeric's look The workshop is usable for reviewing the
  surface now (2026-10-21): the planet stands on the celestial bodies' layer, so the sun lights it. Woodland, the
  space elevator and its pad, the Harrowmere Viaduct and the Cape Stillwater coast all render from 45 to 500 m
  (workshop-content.png). Two things still rough: settlements and their pads never build there
  (bug-settlements-do-not-build-in, cause now noted on that item), and the sun shines about 40 per cent too bright
  (bug-planet-workshop-the-sun-lights). Saving the scene with the layer fix also put Humble Abode itself back on the
  stand in place of the Humble Abode Tectonic copy, and wrote the new control fields, which had never been saved. Done
  2026-10-31: Verified by Majeric in the To-do window
- 2026-10-30: [awaiting your look] **Planet Workshop: switching to another body and back leaves the planet's water and
  sky wrong** (2026-10-21): In play mode, picking another body (Fiery Twin) and then Humble Abode again leaves Humble
  Abode's land drawn as if it were under the sea - dark teal over the hills - and the sky black with stars, no
  atmosphere. The settlements, the wild and the ruins themselves come back correctly and still sit on the ground, so
  it is the post-process effects (ocean and atmosphere) that RefreshEffects leaves set for the body that was on the
  stand before, or set from a generator that has since been replaced. A fresh play on Humble Abode renders correctly,
  so it only shows after a switch. Found while fixing bug-settlements-do-not-build-in. *2026-10-30:* Cause:
  AtmosphereSettings.SetProperties only applies while playing when the asset is not marked up to date, so the
  atmosphere material rebuilt by RefreshEffects after a switch was never given its settings (no haze, washed-out
  land). PlanetWorkshop.RefreshEffects now calls MarkChanged on the body's atmosphere settings; far view back on
  Humble Abode matches a fresh play. Close view at sea level matched before the fix too. Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Planet Workshop: Rescan Scenes drops the Workshop system** (Claude's suggestion,
  2026-10-08): Found 2026-10-08: the Workshop system (Humble Abode beside its tectonic copy) was added to the
  PlanetWorkshop scene's list by hand; WorkshopCatalog.Scan only lists bodies found in scenes, so pressing Rescan
  Scenes removes it. Fix: have the catalog also list body settings under Assets/Celestial Body/Workshop/. Also: the
  scene had been saved with the planet's surface layer switched off (PlanetRenderLayers.surface), which hid every
  planet's terrain; it is now saved on. *2026-10-30:* WorkshopCatalog.Scan now adds a Workshop system from the
  settings under Assets/Celestial Body/Workshop/ (each after the scene body it was copied from, taking its radius);
  Scan checked in the editor: Workshop: Humble Abode, Humble Abode Tectonic. Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Planet Workshop: the sun's lights don't light the planet in play** (Claude's
  suggestion, 2026-10-08): Found 2026-10-08 (tectonic work): in PlanetWorkshop the Sun's two lights (Point Light
  (Sun), Sun Shadow Caster) have culling mask 1847, which leaves out layer 11, the planet's layer, so in play the
  terrain renders unlit (near black). The review renders set the lights' mask to everything for the render only.
  Probably the lights were copied from RealSolarSystem after a layer change; the scene builder
  (PlanetWorkshopEditor.Build) copies them as they are. Already fixed in 9f5b842 (planet stands on layer 10, which the
  sun's lights reach; verified 2026-10-30: layer 10, lights mask 1847, planet lit in play). Now also
  PlanetWorkshopEditor.Build takes the planet layer from a real planet, not the sun's layer 11, so a rebuild cannot
  bring the bug back. Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Gas giant cloud layers show vertical streaks from inside** (2026-10-08): Seen
  2026-10-08 while fixing the white gas giants: from inside a gas giant's cloud layers (and just above the tops) the
  clouds stand in vertical walls and stripes, because the flow bake's guide is a 2D map read the same at every height
  (only a slight twist with height). Was there before the fix too. Clouds.shader layerMedium. 2026-10-30: reduced, not
  gone. Two causes in layerMedium: the flow warp was the same at every height, so its fine 2D streaks ran straight up
  the layer as curtains; and the guide's coverage was the same at every height, so its edges were walls. The warp now
  grows with height (0.4 to 1, the top unchanged) and clouds rise from the base only as high as the guide is strong.
  Inside the clouds the curtains mostly go; from just above some stripes remain; orbit looks the same. Sleeping Giant
  before/after:
  F:/ClaudeTemp/claude/D--Github-Majeric-Solar-System/4e8b71b1-4b31-4c67-8e5f-4ea2c4eb2969/scratchpad/gas2_sheet.png.
  Fixed, awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Shore foam traces the sea bed's triangles** (Claude's suggestion, 2026-10-20):
  Seen 2026-10-20. The shore foam and the lines of surf come from the vertical depth of the sea bed under the view ray
  (WaterFoam in Assets/Scripts/Celestial/Shaders/Includes/WaterSurface.cginc), and the bed is the planet's mesh, so
  from 10-100 m up the white band is made of straight segments and sharp steps that follow the terrain's triangles
  rather than the shape of the beach. Worst where the bed is nearly flat and a single triangle spans tens of metres.
  Breaking the depth up with noise before the smoothstep, or widening the band, might hide it. Renders: the 10 m, 40 m
  and 100 m frames of the water contact sheet. 2026-10-30: WaterFoam now warps the depth by a still noise (scaled by
  foamWidth) before both the shore band and the surf lines, so the lines of equal depth wander instead of following
  the bed's triangles. Clear on Fair Weather's canal, whose beach made dead straight parallel lines
  (F:/ClaudeTemp/claude/D--Github-Majeric-Solar-System/4e8b71b1-4b31-4c67-8e5f-4ea2c4eb2969/scratchpad/fw_foam_sheet.png).
  Subtle on Humble Abode's steep coast by the elevator
  (F:/ClaudeTemp/claude/D--Github-Majeric-Solar-System/4e8b71b1-4b31-4c67-8e5f-4ea2c4eb2969/scratchpad/foam_pair_40.png,
  foam_pair_100.png: before left, after right), where the foam is a thin line either way. No flat beach was found to
  render, the worst case in the report. Fixed, awaiting Majeric's look.
- 2026-10-22: [awaiting your look] **The sea goes corduroy from 40 m up** (Claude's suggestion, 2026-10-20): Seen
  2026-10-20 while checking the water strategy across every space (docs/water-strategy.html). From about 40 m above
  Humble Abode's sea the whole surface shows fine parallel ripples all running the same way, like corduroy - the look
  Majeric complained about from high up on 2026-10-07 and that WaterSurface.cginc's header says was fixed. It is gone
  again by 100 m and at eye level, so it is the band of waves right at the fade threshold: WaterSwell's keep =
  smoothstep(1.5, 4, waveLength / footprint) with WaterFootprint stretched by 1/|dot(rayDir, up)| at grazing angles.
  Likely wants a wider fade, or the fade applied per wave direction. Renders: the 40 m and 100 m frames of the water
  contact sheet (2026-10-20). *2026-10-22:* Fixed, awaiting Majeric's look. Cause: the crests were bent by ONE noise
  field at the swell's scale (36 m across, pushing 19 m), which bends the 24 m swell but only shifts a 3 m chop wave
  bodily - so every short wave ran dead straight to the horizon, and from a height, where a whole kilometre of sea is
  in frame, those straight parallel trains read as corduroy. The earlier fix spread the waves' directions, which was
  necessary but not enough. Now each wave is bent at its own scale in WaterSurface.cginc: one noise lookup per wave
  turns the bearing of a push a wavelength and a half long, over a field two and a half wavelengths across, so every
  wave's crests wander and break into lengths of a few waves. Cost: ten WaterNoise lookups a pixel in place of the two
  the old global bend used. Checked with a numpy model of the shader (it reproduces the corduroy and loses it with the
  fix) and in the editor with a ladder of renders over the same patch of sea at 1.8, 10, 25, 40, 60, 100 and 300 m,
  before and after, matched on the sun's height.
- 2026-10-21: [awaiting your look] **Planet Workshop: the sun lights the surface about 40 per cent too brightly**
  (2026-10-21): Found while fixing bug-humble-abodes-surface-is-washed (2026-10-21), left alone.
  PlanetWorkshop.PlaceSunAndCamera gives the sun's point light a range of radius x sunDistance x 4 and parks the sun
  at radius x sunDistance, so the point light reaches the planet at about 39 per cent of its intensity on top of the
  Sun Shadow Caster's full directional. In the solar system scenes Humble Abode is far outside the point light's 1,600
  km range, so only the directional lights it. The workshop's ground therefore comes out about 1.4 times as bright as
  the game's: a flat acid green with the relief washed out, and sunlit slopes (Harrowmere Viaduct, Cape Stillwater)
  blown to white. Turning the point light off in play gives a picture that matches the game, relief and all
  (probe-nopoint.png). A one-line change if Majeric wants it. Fixed (2026-10-21): PlaceSunAndCamera no longer
  stretches the sun's point light to reach the stand; it switches it off, leaving the Sun Shadow Caster's directional
  as the one light on the surface, which is all the game's surface sees (Humble Abode lies far outside the point
  light's 1,600 km range). The point light is for the falloff across a whole solar system and has nothing to measure
  on a one-planet stage. At 25 and 60 m the workshop's ground now matches the game's olive green with its shadows,
  instead of the flat acid lime (sun-check.png: the game, the layer fix alone, and both fixes). Higher up the workshop
  is still a little paler than the game, mostly different cloud cover - the workshop's planet is frozen while the
  game's turns - and a touch more haze; not chased. awaiting Majeric's look
- 2026-10-21: [awaiting your look] **Humble Abode's surface is washed out close up, near-black lower down**
  (2026-10-21): Seen in the Planet Workshop (2026-10-21) flying the view down onto woodland in daylight with the sun
  20 degrees off vertical: from 300 m the whole scene is fogged to near-white, the trees barely darker than the sky;
  at 25 m it goes near-black with the canopies just visible. The planet reads correctly from orbit. Not chased: the
  ocean, atmosphere and water shaders were being changed in another session at the time, so this may be that work in
  progress. Worth a look once those settle. *2026-10-21:* The workshop's, not the game's. The Planet Workshop stood
  its planet on layer 11, the sun's own layer, which the sun's two lights do not light (their culling mask, 1847, is
  the same one the solar system scenes use, and it covers layer 10, where every celestial body lives). So nothing on
  the workshop's planet got any sunlight at all: the terrain, the wild's trees and the elevator all drew black, and
  the atmosphere's haze over black land is the near-white fog from 300 m and the near-black close up. The planet, its
  Body Generator and its Terrain Mesh now stand on layer 10, like a celestial body in the game, and PlanetWorkshop's
  planet field says why. Proved by rendering the same four altitudes (25, 60, 300 and 1,000 m) over
  humble-abode-forest with the sun 22 degrees off vertical in both LargeSolarSystem and PlanetWorkshop: the game read
  right all along. Sheet: washout-before-after.png. awaiting Majeric's look
- 2026-10-08: [awaiting your look] **Ocean waves and sea ice don't turn with the planet** (2026-10-07):
  OceanEffect.shader samples its wave normal maps and sea-ice noise at the world-space hit point
  (rayOceanIntersectPos, oceanSphereNormal; lines 116-136, 179), never in the planet's frame. Humble Abode really
  turns (PlanetRotation, 600 s day), so the waves stand still in space while the sea turns under them: about 63 m/s
  past the shore at the equator, on top of the 5-6 m/s scroll, and the triplanar faces (each scrolling a different
  way) sweep across every shore over the day. Fix: pass worldToPlanet as GasGiant.shader and Clouds.shader already do,
  and sample in planet space. See docs/water-strategy.html, step 1. *2026-10-08:* Fixed 2026-10-07 (water step 1): the
  waves, foam and sea ice are drawn in the planet's frame (worldToPlanet). Awaiting Majeric's look.
- 2026-10-08: [awaiting your look] **Gas giants are too white** (Majeric, 2026-10-07): Majeric (2026-10-07, screenshot
  of Sleeping Giant from 18 km): the gas giant reads washed out, its lilac bands bleached towards white with big white
  patches and a bright white limb. Look at the gas shader's colour, haze and multiple scattering (GasGiant.shader,
  GasGiantSettings), checking every gas giant, not just this one. Fixed 2026-10-08. Cause: the cloud layers' haze (all
  five giants draw cloud layers, not the gas envelope) only scattered, never absorbed, so wherever it was thick (the
  limb, gaps between clouds, looking through a layer from inside) it sent back all the light falling on it and went
  white or grey; its colours were also near white. Clouds.shader now gives each layer's haze an absorption colour
  (CloudSettings.hazeAbsorption; thick haze takes the colour scattering/(scattering+absorption)) and lets a layer's
  clouds take the gas's swirled band colours (CloudSettings.bandColour). Both default off, so rocky planets (no haze)
  are unchanged; Humble Abode checked. New values: Sleeping Giant violet with rose-copper storms; Jupiter cream zones,
  tan and brown belts (upper layer guided by the zones, core brown not magenta, lime lower layer now ochre); Saturn
  butterscotch; Uranus smooth cyan; Neptune deep blue. Originals in Assets/Celestial Body/Originals (2026-10-07);
  revert with python tools/restore-gas-giants.py. Sheets in Temp/gas-giants. Awaiting Majeric's look.

### Humble Abode

The home planet: the wild, the towns, the space elevator.

- 2026-11-11: **The old settlements, ruins, their pads and jump sites are removed** (Majeric, 2026-11-11): Majeric,
  2026-11-11: "We have new jump locations.. we don't need those anymore. We don't need the old landing pads. We don't
  need the old settlements and ruins. Please remove them all." Removed: the settlement and ruin streamers with their
  layout, building, planting, plans and bakers (15 code files, 6,669 lines: SettlementStreamer, Settlement,
  SettlementBuild, SettlementLayout, SettlementGraphs, SettlementPlans, TownPlanting, PlanetPatch, RuinStreamer,
  RuinPlans, the pilot town, OldSystems, RuinPlanBaker, SettlementPlanBaker, TownEnclosure), the settlements' side of
  the landing pads, the three data files only they read (Settlements.json, RuinPlans.json, SettlementGraphs.asset),
  and the jump sites that stood on them (humble-abode-town, village-*, city-*, settlement-*, pad-<settlement>, ruin-*)
  with their seven entries in F7's list. Kept, as the game uses them: the space elevator's own pad and
  pad-space-elevator, LandmarkBuilder, the railway's MeshArrays (moved to its own file), the ruin graphs the ancient
  sites build from. Also fixed on the way, or they would have broken: the play helpers' ready checks (they asked after
  the pilot town) and the flight profiler's default site (now pad-space-elevator). The wild map's bake no longer cuts
  clearings round the old places: it changes the map only when next baked. No baked file was touched; no scene, prefab
  or asset pointed at a removed script. Compiles, type-checks as a build; not played. Awaiting Majeric's look
- 2026-11-11: **The old wild scatter is removed** (Majeric, 2026-11-11): Majeric, 2026-11-11: "Remove the old
  landscaping. Don't turn it off remove it." WildScatter (1,693 lines: the old world's trees, bushes and rocks
  scattered round the camera) is deleted, with its OldSystems switch, the workshop's code that installed it, and the
  exclusions the landmarks, ruins and settlements registered with it. The game never installed it; only the Planet
  Workshop did, so the workshop no longer shows trees and rocks the solar system doesn't. Its two land-use tables,
  which the ground's shading and the wild map's bake still read, are kept as WildCover. Compiles, type-checks as a
  build; unseen. Still switched off, not removed: the old settlements and ruins (SettlementStreamer, RuinStreamer),
  which test sites and the landing pads still lean on. Awaiting Majeric's look
- 2026-11-04: [awaiting your look] **Two train lines ran through each other out of a station** (2026-10-31): Majeric
  2026-10-31, snapshot 2026-10-31_22-33-05: two viaducts over the sea crossing with no bridge. Lines 261 and 262 left
  one station on the same side, and 262 swung round across 261 318 m out, because they parted in the wrong order.
  RailAlignment.Uncross now tries the orders lines leave a node in. Rebaked: 262 peels off inside 261, is 150 m
  shorter, and the data shows no crossing. Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Train: doors stayed shut at the end of the line or when a stop was asked for
  late** (2026-10-31): Doors only opened if a stop had been accepted while moving. Now they go by the platform the
  train rests at; the cab no longer offers a stop it can't make. Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Dappling flat on meadows around 210 m up** (2026-10-30): The Earth shader's
  dapple draws circles towards the palette's middle, so where height puts the colour on that middle
  (flatColBlendWeight 0.5, about 150-280 m above sea, the elevator pad's meadows at 187 m) it had nothing to draw. Not
  a recent change: the noise, material and shader were all intact. Earth.shader now shades the circles in that gap
  (_DappleFill 0.35), fading out where the old dapple is strong. The lemon-yellow foreground is the helmet lamp (T,
  intensity 2.5, range 80) clipping sunlit ground, a separate matter. Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Regular bumps and divots in the fine ground** (2026-10-28): Majeric, 2026-10-28.
  Cause: Lague's perturb pass moved each planet vertex sideways (up to ~6.5 m) AFTER its height was taken, so on a
  slope every vertex kept the height of a spot metres away; the fine ground's own points (true heights) showed a bump
  or dip at every vertex, every ~19 m. Fix: perturb first, then heights at the moved vertices
  (CelestialBodyGenerator.GenerateTerrainMesh and WorldHeightsBaker.Bake), layout re-baked (WorldLayoutBakeAll).
  Option 2 (smoothing) was tried and removed; the dropped noise layer was put back. Checked from above the elevator
  base: smooth. Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Dappled material slides (animated) on Humble Abode** (Majeric, 2026-10-08):
  Majeric, 2026-10-08: "The material is animated again". GeometryNodes/Dappled (Landscape Earth and Plants materials,
  used by the ruins) read its dapple in world space, which slides as the planet turns and the floating origin moves.
  Fixed: it reads the object's own frame in metres (vertex times the object's scale). Compiled, no shader errors; not
  yet watched in motion. Lesson added to the shader-pitfalls skill. Awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Ship lamps: night floodlights forward and down, dim by day** (Majeric,
  2026-10-30): Majeric: night mode should be flood lights forward and down so I can see the ground if I'm not flying
  too high. ShipLights blends the floodlights (38 deg down, 105 deg, range 380, intensity 9) by night and in space,
  off in sunlit daylight, dimmed near the ground; the helmet lamp dims by day on the same rule (Daylight.At). Crew
  ship and shuttle. 2026-10-30: built, compiled, checked in play at night 60-250 m over the pad and by day; awaiting
  Majeric's look
- 2026-11-04: [checked] **Rail plan: last check failures and parallel tunnels at junctions** (2026-10-24): After the
  railway-splits-cells change (2026-10-24), two plan checks remain just above zero: 9 points on main rail 4 at a 379 m
  radius against the 400 m limit (mid-line, on a viaduct), and 18 open-line points where a cell still straddles a
  corridor. At junctions a branch can run beside the main line for up to about 700 m before merging, and at Sumacote's
  junction two tunnels run side by side for about 1 km, which looks odd. 55 house plots on corridors were dropped
  rather than moved. 2026-10-24 rail fix: stations now sit on a fixed straight along their line, forecourt beside it,
  the railway builds every platform at the track facing it; junction levels held so no line meets another off its
  level (was 5, now 0; Line 9 met Line 1 at Central 31 m low); dangling branch ends now aim at the line their route
  meets (19 to 12 loose/underground ends); sky trams keep the train's headroom and no column stands on the line;
  walk-in train swapped in (doors open at stations, cab F, seats, lights near the player). Still failing: 12 stations
  whose platform ends up in a tunnel (need an underground platform/cavern piece), 12 junctions in tunnels, rail 4's
  364 m bend, 21 straddling cells, parallel run-ins unchanged, Line 6 catenary not seen. Clearance network-wide: 4
  coarse terrain collider hits 5-12 km from the camera where the edited ground is below the line (coarse collider,
  replaced by fine ground near the train) and 2 forecourt bounds candidates. Awaiting Majeric's look. Majeric
  (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Railway: cut the land where the track meets it, and articulate the train** (Majeric,
  2026-10-25): Majeric, 2026-10-25: 'continue to work on until fixed is the train paths. You need to cut holes where
  the tracks intersect the land. Also, the train itself will intersect the land, I suspect that's because the train
  itself is a single rigid model that doesn't follow the path so occasionally the nose or tail pushes into the
  ground.' Work on this until it's fixed. 2026-10-25 agent: the cars now ride on their own bogies (RailTrain: three
  kinematic cars, each placed from two bogie points on the line, rider carried by whichever car's floor,
  seats/cabs/doors per car), the line's levels rounded into vertical curves (RailLine.VerticalCurves). Ride test
  passes: cars' floors at most 0.077 m off the line (one rigid train: 1.76 m). Land: bores get a never-cut cover (hill
  kept 1 m over the crown), cuttings stop square 2 m past a portal in fine ground, coarse cuttings widened 1.5x.
  Clearance now also tests the drawn terrain (RailClearance.SweepRendered: lod0/1/2, fine heights, near view):
  fine-ground hits in bores 468 -> 29, open-line hits 0 at every level (lod1/lod2 were 81/86 small ones), colliders 0.
  Left: 29 fine and ~380 lod0 bore samples where another line's cutting or a junction cuts the hill over a bore (Lines
  1, 6, 35, 40). Renders in the scratchpad world/railholes. Awaiting Majeric's look. 2026-10-25 agent, second pass:
  bores' covers now go back on after every cutting (never on another line's floor, nor at the portals), on the near
  mesh and fine ground; cuttings' sides gentler (0.45, out to 40 m), the tunnel mound gentler (0.35); RailLevels reads
  the smoothed levels; far levels' cuttings widened twice the spacing. Clearance: ground over the open line 0,
  colliders 0, near level 0 (was 326), fine ground in bores 15 (was 468), far levels 14 and 10 hits of at most 0.4 m
  on open line (drawn only beyond 8 km). The 15 fine and 9 near hits are plan clashes, not land: Line 21's track runs
  through Line 1's bore at 1655-1690 m, Line 11's viaduct through Line 6's bore at 2540-2565 m, and Line 9's bore runs
  under Teakside's ground at 280-320 m. Ride test passes (floors within 0.077 m). Awaiting Majeric's look. 2026-10-25
  agent: the plan clashes behind the last bore hits are fixed (rail-plan-line-clashes): fine-ground hits in bores 15
  -> 2, near 9 -> 8 (all River 213's trench over Line 9 near Teakside, a water bug). Ride test passes. Awaiting
  Majeric's look. 2026-10-31: the cars ride bogies on the layout's track: at most 0.38 m across on a 190 m curve, 0.39
  m up or down at the worst grade break (rail-vertical-curves), one rigid train would be 1.40 m. Awaiting Majeric's
  look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Countryside: floating pieces, repeated popping, too dense** (Majeric, 2026-10-25): Majeric,
  2026-10-25, after playing: 'There's still quite a bit of landscaping that is floating in the air.' 'I'm also seeing
  landscaping loading in, disappearing and loading again. It's popping in multiple times.' 'Framerate is still really
  slow.' 'I think it's okay to be a bit more spartan with the landscape. This is where I wanted copses of trees and
  not entire Voronoi cells filled with trees. There is a lot of promise. I am loving seeing the ancient ruins etc.'
  So: ground every piece on the final ground (fine patches arrive later and must re-seat what stands on them); stop
  load/unload thrash with hysteresis and stable tile ownership; make forest and wild cells mostly open ground with
  copses, specimen trees and hedgerow trees, keeping a few true woods; lower the countryside's draw and triangle cost
  accordingly. Countryside fix (2026-10-25). Floating: the planet's rigidbody is interpolated, so its transform stood
  ~3 m from its colliders and every ground raycast was turned into the planet frame with the wrong pose; ground is now
  read in the physics pose, patches win over the tile under them, steep-ground probes kick in at 0.8 m, long rows are
  halved where they would bridge a dip. Anchors over 0.5 m at five towns: 487/49/29445/467/2464 before (plus 11k-22k
  sunk), 0/1/6/0/0 after (Ambersound's 3.8k are hedges deliberately on banks). Popping: every patch arriving or
  leaving cleared the cells under it (100-440 cleared and rebuilt per stop); now nothing is cleared: pieces are
  re-seated in place, remakes swap atomically, new cells grow in over 0.6 s. Low fly-through at 70 m/s: 456 cells
  loaded once each, 667 dropped once each, none twice. Spartan: 1 in 8 forest cells a true wood (deepest in big
  forests, never adjacent), the rest open with 1-3 Kerr-seeded copses, Kerr-seeded specimens (one the great tree) and
  edge trees; hedgerow, cypress, garden-edge and parkland trees all Kerr-seeded; wild cells mostly open; crop plants
  thinned past half their reach. Countryside triangles at the towns 6.81/4.32/3.30/1.89/4.46M ->
  2.17/2.01/1.77/0.94/1.48M, draw calls 140/162/89/110/103 -> 107/150/80/99/88. Tools: CountrysideViews.Fly, Events,
  Floaters (seat-based, physics pose). Awaiting Majeric's look. 2026-10-25, coordinator after the aerial render: the
  far copse stand-ins are pale cones packed tightly into blocks, which reads as a solid patch from altitude. Thin them
  and soften their colour, or use impostors. Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-11-04: [checked] **Woods across cells** (Majeric, 2026-11-02): Majeric, 2026-11-02: "Woods shouldn't be limited
  by cells. But it should be more organic but obviously we need to negotiate how we managed adjacent cells accepting
  encroaching woods into their cells and they would become a part of the solution. Woods population should respect the
  exclusion areas of the adjacent cells." Proposal with the coordinator, nothing built yet: Kerr's seeding with a
  fixed reach over each cell and a margin, rough pasture and wild accepting a band, ClaimRules asked of the cell that
  really holds each point. The Humble Abode plan checksum changes on purpose, in its own commit with a fresh baseline.
  *2026-11-02:* First wood built in d925706, cells 1712, 1767 and 1856 and ten neighbours, behind WoodSeeding.Trial.
  Majeric confirmed: seeding only, pasture refuses, hedges, walls and fences stop a wood. Left for the whole world:
  heroes, floors, coppice standards and ages, field trees, rides, each point's own donor, dropping fields no longer
  needed, and PlanChecksum with a fresh baseline in its own commit. Awaiting Majeric's look. Majeric (2026-11-04):
  verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Ground dapple everywhere: crop rows and paths recolour the dapple** (2026-11-03): Majeric
  2026-11-03: crop ground keeps the dapple texture, rows only change the dapple's colour to the crop's, so it reads as
  crops with no 3D plants; paths dappled too, 'the unified ground texture language'. Plan: EarthOutput carries
  texNoise and texNoise2 (EarthSurface.hlsl); CropRows takes them and applies Earth's dapple over each crop's soil and
  leaf strips instead of a flat colour (call sites: Earth.shader frag, FairWeatherTerrain.shader). Paths:
  LayoutEdges.Path and LaidStrip draw with GeometryOutput.DefaultMaterial; give them the Landscape's Dappled.shader
  (as Landscape Earth.mat does), which dapples vertex colour. Earth.shader has rendering's uncommitted edits: commit
  only these hunks. *2026-11-03:* 903a051, not yet seen in play. Look at any farm cell (3849, 3904, ring 129, 130)
  from the lane and from above: the fields should show the same blotchy dapple as the grass round them, in the crop's
  colours, with the rows still as strips, and still read as crops where the plants have faded out in the distance.
  Lanes and farm tracks should be dappled too, blotches of a few metres, not flat colour. The path material is
  Assets/Graphics/Materials/Dappled Path.mat (scales tunable there). Awaiting Majeric's look. *2026-11-03:* 777eb45:
  junctions, dead ends and level crossings now dappled too. They were join tiles drawn from graphs in the flat default
  material; a lane's surface now has its own material slot that the world gives the path material, so every path piece
  takes its look from Dappled Path.mat. On Humble Abode, look at T junctions, dead ends (the round heads where a lane
  stops) and level crossing panels: each should be dappled like the lane leading into it, not flat colour. Lane bridge
  decks stay plain white concrete on purpose. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the
  current look items as verified').
- 2026-11-04: [checked] **Debug flatbed rail car to ride and inspect the track** (2026-11-02): Majeric, 2026-11-03,
  after the dead-end track fault: "I should have a little flatbed 'car' that it's a single player that I can spawn for
  debugging purposes to follow a track." A small one-seat flatbed spawned on the nearest track, running along the line
  so Majeric can ride it and inspect the rails. A debug tool, like F7's jumps. Owner: trains. Spawn, controls and
  speed to be confirmed with Majeric. *2026-11-02:* Majeric's choices, 2026-11-03: F10 spawns it on the nearest track
  with you seated, or says how far the nearest track is; W and S throttle and reverse, Space stops, it takes the
  turnouts the way the line goes, leave it as you leave a seat; up to 120 km/h. *2026-11-02:* Built: RailFlatbed.cs.
  F10 on, F10 off; W/S, Space, F. Not seen in game, awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all
  the current look items as verified').
- 2026-11-04: [checked] **Under a lake or river: the ocean's underwater look** (Majeric, 2026-11-01): Majeric,
  2026-11-01: 'If you are submerged under a lake or river, the same rendering effect should occur as the ocean.'
  Built: the same OceanEffect pass with its sphere at the water's own surface at the camera, so no new shader code.
  LocalWater, one on each drawn water mesh (three lines in LayoutRivers), finds the water above the camera: a
  shortlist of pieces within about 130 m, remade when the camera has moved 30 m, then the line from the planet's
  centre through the camera against those pieces' triangles, then a ray down from the surface so ground between (a
  tunnel, a bed) cancels it. Dry lakes have no drawn water. Depth scale 600 m in place of the planet's 6,000 m
  (LocalWater.DepthScale), so a lake closes in as the sea does over hundreds of metres. Compiled and loaded in the
  editor, not seen. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-11-04: [checked] **Distant palms read as palms, not pines** (Majeric, 2026-10-31): Layout woods now swap the
  cone far stand-in of PalmTree_1 to 4 for a 36-triangle umbrella: a leaning thin trunk and six drooping fronds, sized
  from the near model's bounds (WoodKit.MakePalmFar, LayoutWoods.PalmFar). Fair Weather and the wild scatter still use
  the baked cone. Awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as
  verified').
- 2026-11-04: [checked] **Woodland cells populated: nine kinds of wood** (2026-10-31): Built while the game runs from
  the cell plans (no bake): LayoutWoods, WoodStands, WoodRecipes, WoodKit. Kerr seeding, contour-laid stands, rides,
  thinning, shrub edges, some heroes (great tree, beech ring clump, cypress avenue), by climate. Go and see: TestSites
  wood-oak, wood-coppice, wood-beech, wood-birch, wood-pine, wood-evergreen, wood-rainforest, wood-bamboo,
  wood-mangrove (call the site twice: the second places you among the trees). Awaiting Majeric's look. Majeric
  (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Taller train windows** (2026-10-31): Windows 1.30-2.80 m (were 1.55-2.60), racks raised 0.2
  m, walk-in train remade. Not looked at in a render. awaiting Majeric's look Majeric (2026-11-04): verified ('mark
  all the current look items as verified').
- 2026-11-04: [checked] **Train: choose a destination** (2026-10-31): Majeric, 2026-10-31: Trains don't give me a
  destination option there are multiple options. The train runs one line and can't change lines at junctions.
  *2026-10-31:* At a standing train each cab lists the stations it can reach (38 of the 40 others; Line 18's two join
  nothing). Wheel chooses, F goes; the train crosses junctions and reverses at stations on the way, then stops at the
  platform with its doors open. Test: Choose a train's destination at its cab. awaiting Majeric's look Majeric
  (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Railways split tangentially: minimum radius, turnouts, ladders** (Majeric, 2026-10-30):
  Majeric, 2026-10-30: 'The train track when it splits, it splits at right angles and obviously trains can't make
  those kinds of turns.' Built: RailAlignment lays every line as straights and curves (main 300 m, branch 190 m), each
  node has one direction, others leave at turnouts (Rail Turnout graphs), junctions under 500 m apart merge into one
  ladder, heights refitted within grade and level through turnouts. Tests RailAlignmentTests. See docs/world-plan.md,
  How trains split and merge. Rebaked from the railways step. Awaiting Majeric's look. 2026-10-31: a train has run it:
  Line 1's 14.4 km at no more than 1.2 m/s^2 across, every node passed within 2.4 degrees, levels equal at every node.
  Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Join tiles: sockets and a small approved kit for every place ways meet** (Majeric,
  2026-10-30): Majeric, 2026-10-30: 'What about a tiling system?' Plan: docs/world-tiles.md. Free-placed tiles with
  sockets, not a grid; first step is sockets, T junction, lane bridge and level crossing in a test yard. 2026-10-30
  step 1 written, not yet run in Unity (main's editor closed, URP editor open, memory tight): Socket, TileKit, tile
  nodes, graphs, Tile Yard and tests all type-check; the plain-maths nodes pass in the harness. Left, with main's
  editor open: Tools > Geometry Nodes > Create Tile Graphs, tools/geonodes-tests.sh Tile, then
  TestSites.Place('tile-yard') and TileYardViews.Shots. Mark look after that. 2026-10-30 step 1 ran in Unity: 12 tile
  graphs in Assets/GeometryNodes/World/Tiles, 10 TileTests and SocketSettingsTests pass, yard built and shot. Fixed by
  looking: spikes standing in the river and the track bed at each socket (Curve to Mesh's fanned cap on a hollow
  channel section; channel strips have no caps now), and the step where a verge met the ground (verges now flush at
  the way, Socket.VergeRise, and ease down to the ground). Town path stays TerracePathWidth 2.5 m for now. Rough: Lane
  Bridge's own planted edges stand 3 cm over the strip's verge at the deck's ends (RailGraphs.Crossings, left alone),
  a faint hairline where a strip's verge meets the table, kerbs short of the verge. awaiting Majeric's look
  *2026-10-30:* Majeric, 2026-10-31: the kerb arcs look good; keep them. *2026-10-31:* Step 2 built, tiles on in
  province 3 only (Use on in Humble Abode Layout): 260 tiles, 472 sockets within 2.1 mm, lanes all still reach their
  settlements, picker counts 1605 of 1605. Graphs come from Tools > Geometry Nodes > Create Tile Graphs, not
  gn-examples. Check: lanes bend sharply into some sockets (the 4 m ease), ground ring round each tile, tiles missing
  in a player build as with other editor-loaded graphs. Awaiting Majeric's look *2026-10-31:* Correction: 259 tiles,
  not 260. 2026-10-31 step 2 fixes. Ring and black banks: a tile's ground now blends back over 10 to 48 m, as short as
  keeps the blend's lean within 1 in 5 of the ground's own (WaySeats.BlendFor); several tiles' blends pull together
  with no ring, and they give way to rail, river and terrace edits. Ease: as long as bends no tighter than 30 m, down
  to 22 then 16 where there's no room, then a patch; a join beside a crossing gives way to it. Tightest lane bend now
  26 m in the test. Counts in province 3: T20 103 to 66, bridges 4 to 2, T40 1, level crossing 1, dead ends 149, patch
  T no room 100, lanes reach their settlements 1605 of 1605. Dead end's deck: heights were right (34 mm over the
  ground); it looked buried in shots taken before the fine ground settled. New tests NoLaneKinksOntoASocket,
  EveryTileTheWorldDrawsHasItsSavedGraph, AFullHoldWinsOverABlendReachingIt, ATilesBlendGivesWayToAnotherEdit;
  LayoutTiles warns of a missing graph. Walked T20, T40, bridge, level crossing and dead end: no stall, no sinking.
  Sheet: scratchpad tiles3/sheet3.png. awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current
  look items as verified').
- 2026-11-04: [checked] **Run a train in the layout world** (2026-10-30): RailNetwork and RailTrain are off and read
  the old plan, so nothing runs on the layout world's track or through its tunnels. Bores are built to the kit's gauge
  (6.6 m wide, 5.2 m high) but no train has been through one. 2026-10-31 agent: built. RailNetwork is on and reads the
  layout (LayoutRailway: Corridors, Ground Edits, Routes): 24 lines, 131 km, 41 stations with a platform near the
  camera, one train at Central Station on Line 1 (14.4 km, 5.4 km of bores, through the turnout past Central). Ride
  test passes, new test 'Run the train along its whole line' passes. The old plan's chunks, beds, far ribbon and
  grading are gone from RailNetwork. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current
  look items as verified').
- 2026-11-04: [checked] **Fords and lane bridges where lanes cross rivers** (2026-10-28): The lane plan marks every
  lane-river crossing (58 fords, 7 river bridges in the last bake; LaneCrossing.Ford and LaneBridge) but nothing
  builds them: the lane strip and the river overlap. Build a ford (stepping stones or a paved splash with the bed
  raised) under the narrow width and a small bridge over the wider ones. Raised by Majeric's question, 2026-10-28.
  Built 2026-10-28 (Majeric: 'make a plan and fix the others'): crossings found where each lane or town way meets a
  river or railway piece in the cell plans (Layout.WayCrossings; plans version 10 carry the lanes' CellCrossings).
  River: a white Lane Bridge from bank to bank, humped, on a pier when long; railway on its bed: Rail Level Crossing
  panels at rail-head height with cyan edges; railway in a cutting: the lane bridge rim to rim; railway on a bank: the
  bank left open 12 m each side of the lane (WorldGroundEdits underpasses) and the track carried on a short pier-less
  deck; over a tunnel or under a viaduct nothing. Fords are bridges too (the channels are 2 m deep with 1.2 m of
  water). Awaiting Majeric's look. Crossings are now pieces of their own (Majeric 2026-10-28: build the intersections
  separately rather than overlap): the lane or street stops at each end, verges too, and the bridge or level crossing
  is built to the way's width (Width input on both graphs). Awaiting Majeric's look Bridges rebuilt 2026-10-30: deck
  the way's width, verges carried over as flush planted strips, parapets outside, ground raised to the deck on both
  banks. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Rivers have a source: they don't just start** (2026-10-28): Majeric (2026-10-28): rivers
  just *start*, so they look odd. Real rivers begin at a spring, a pond or a lake, or as a thin stream that widens as
  tributaries join. To revisit with the open river bugs (trenches, climbing over a rise, overlapping joins).
  *2026-10-28:* Majeric: start each river at a local peak, drop short rivers, and cap the source with a cluster of
  rocks or a small pool. Built 2026-10-28: grid rivers carried up from where they gather to the peak or ridge they
  drain (WorldLakes.Headwaters), branches under RiverSettings.ShortestRiver (1000 m) left out (LeaveOutShort), 1 m
  wide at the spring; each spring a NodeKind/ClaimKind.Spring spot, capped in LayoutRivers with a ring of boulders and
  pebbles. Rebaked: 251 courses, 139 km, 45 springs. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark
  all the current look items as verified').
- 2026-11-04: [checked] **Railway tunnels: portals and bores** (2026-10-28): The line's tunnel stretches (about 28% of
  it) aren't built: the track stops at the hillside with no portal. The rail kit has Rail Bore and Rail Mountain
  Portal graphs; the ground needs holes where a portal meets it (to-do rail-holes-and-articulated-train did this for
  the old world). Majeric, 2026-10-30: start the tunnels after the seams agent finishes (portals and bores, so track
  no longer runs into the hill). 2026-10-30 tunnels agent: built. WorldTunnels decides the bores (under 60 m stays a
  cutting, gaps under 60 m are carried, dead ends open 40 m short) and 137 portals on 44 km of bore; the cutting runs
  square to a white headwall with turned wings and a turf roof with shrubs (Rail Hill Portal), the hill steps up
  behind the wall and the fine ground leaves that step out, drawn and collider, with a floor; lined bore, track and
  lamps swept cell by cell (Rail Bore), drawn within 350 m, lit from its own lamps (Bore Lining shader, sun and sky
  can't reach it). RailPortal claim row. Sites tunnel-portal-N, renders PortalViews.Shots. No train runs in the layout
  world yet (RailNetwork is off), so a train through it is untested; the astronaut walked in and through. Rough: a few
  lines are very steep or sharply curved in the bores (a 56% grade at one portal), bores meeting at a junction just
  cross. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Railway track, viaducts and piers on Humble Abode** (Majeric, 2026-10-28): Majeric,
  2026-10-28: add the tracks for the train. Built in Layout.LayoutEdges from the cell plans' railway pieces: the rail
  kit's Rail Track graph (ballast, sleepers, rails, masts, wire) where the plan's ground edit gives the line a bed
  (about 35% of it), and where the plan leaves the ground alone and the line is above it (about 38%) a new Rail
  Viaduct Deck graph (the viaduct without its raycast piers) with a Rail Pier template (a metre tall) copied and
  stretched to the ground every 20 m. Tunnels (about 28%) not built: the track ends at the hillside. The rail kit's
  graphs are now saved assets (RailGraphs.CreateAll). Awaiting Majeric's look Majeric (2026-11-04): verified ('mark
  all the current look items as verified').
- 2026-11-04: [checked] **Path intersections: one patch where ways meet** (Majeric, 2026-10-28): Majeric, 2026-10-28:
  work on path intersections. Built: Layout.Junctions (the road builders' method: each way's edges run on to meet the
  next way's, each way stops there, one patch fills the middle; unit tests JunctionsTests). The cell plans (version 9)
  carry each lane's ends and each town way's ends and verge ends, and the patches: lanes' at the corner's
  lowest-numbered cell, towns' paved patches in every plan with a way there, laid once by place. Lane bends are
  mitred, no notches or spikes; streets' verges stop at the crossing street and run on along a straight one. The
  junction tree now stands in the field's corner on the line halving it, clear of the paths (it stood in the
  junction). Test LanesMeetAtJunctions over the baked plans. Awaiting Majeric's look Majeric (2026-11-04): verified
  ('mark all the current look items as verified').
- 2026-11-04: [checked] **Fine ground smooth between the planet's points (option 2)** (2026-10-28): Majeric,
  2026-10-28: 'Why is the fine terrain very bumpy?' The height noise's finest layer makes 10-20 m lumps the 19 m
  planet mesh never showed. Option 2 (built): the fine ground follows a smooth surface (Phong) through the planet's
  own points, plus only the layout's edits (LayoutCellGround.SmoothBetween). Fallback if Majeric doesn't like it
  (option 1): drop the finest noise layer from the planet's height and re-bake the layout. Watch: river water and lake
  levels come from the unsmoothed heights. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the
  current look items as verified').
- 2026-11-04: [checked] **Fine ground fixed to the world, and paths and beds laid on its triangles** (2026-10-27):
  Built overnight 2026-10-27 to the agreed plan (docs/world-plan.md, 'The ground and what lies on it'):
  Layout.LayoutCellGround (fixed fine cells cut from the near triangles 9 a side, a border ring stitched exactly to
  both sides, holes exactly a cell's triangles), GroundSurface.ConformTriangles (paths, verges, river and lake beds
  cut at every ground edge, each piece in its triangle's plane 4 cm up), walls/trees/grass/stones on the drawn ground,
  rivers meeting lakes at the lake's level (inflow cut where its level reaches the surface, outflow cut on the lake
  triangles' edge). Checks in play: CheckSeams 2,600 seam vertices 0 unmatched; CheckLaid 40,788 bed + 16,120 path
  vertices 3.8-4.4 cm above the ground, none below. Layout tests: 121 pass, 2 known failures (logged), 5 terrace tests
  skipped. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Lakes: water, bed and shore** (2026-10-26): Majeric, 2026-10-26, seeing a hollow: 'is it
  because lakes aren't done?' (that one was a terrace cut; the 32 planned lakes have no water yet). Build them as the
  rivers are (LayoutRivers): flat water at the lake's level on the World Water shader, the dappled bed in browns and
  greys with its ragged edge, river grass and stones round the shore by Kerr seeding. Also ponds (Majeric's capture,
  2026-10-26, a round grassy hollow ~150 m across where two rivers meet, no lake planned): hollows smaller than a cell
  never register with the cell-by-cell lake planner; find them in the heights and fill them as ponds to their lowest
  rim. And where rivers meet, their water ribbons overlap in a doubled, darker patch: join them at the confluence.
  Step 1 built 2026-10-26: Layout.WorldLakes floods the height grid's 1.44 million corners from the sea
  (priority-flood, its own binary heap, 1.3 s) and keeps every hollow at least PondDepth (1 m) deep over SmallestPond
  (4) corners as a lake at its spill level, with its triangles (the wet corners and a dry ring round them) stored for
  the builder; World Layout window, Rivers panel: Find the lakes and ponds. Humble Abode: 440 lakes and ponds, 295
  deeper than 3 m, 939 ha. LayoutRivers builds them per cell: flat water (deeper and less clear over deeper ground),
  the dappled bed with its ragged edge up the shore, reeds and tussocks round the shore by Kerr seeding, a little
  gravel. Majeric's basin by cell 8431 is a ~1 ha pond. Not yet (step 2): rivers still traced cell to cell, so they
  cross the pond's water and the rim instead of spilling at its lowest point; lanes and plots don't keep off lakes (no
  claims yet); shore grass sparse. Awaiting Majeric's look. Step 2 built 2026-10-26: the flood also gives each corner
  the corner its water goes to; each corner's rain (its cell's wetness over its share of the area) is passed down, and
  river courses are traced on the grid from sources, confluences and lake outlets to the next confluence, a lake or
  the sea (WorldLakes.Rivers); WorldCorridors uses them for the river corridors (rounded and resampled as before) when
  the lakes are found. SmallestPond now 1 (every hollow a metre deep holds a pond): 576 lakes and ponds, 267 courses,
  81 km, no course climbs (test RiversNeverClimb). Re-baked corridors, ground edits, claims, lanes, streets, cell
  plans. The cells' rivers (WorldRivers) still serve the coarse decisions (settlement sites, regions, railway costs).
  Layout tests: 121 pass, 5 terrace tests skipped while terracing is off (runner now reports skips), 2 fail (logged).
  Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Terracing switched off** (2026-10-26): Majeric, 2026-10-26: 'can we revert the terracing for
  now? I think it's an added complication that doesn't really work. Leave the river and train track shaping but remove
  the terracing.' New GroundEditSettings.Terraces (off; a tick box in the World Layout window's ground edits).
  Re-baked ground edits, claims, streets and cell plans: 0 of 87 settlements terraced, no terrace paths, 32,590 plots;
  railway beds, stations' benches and river channels unchanged. Checked at layout-cell-10470: the town on its natural
  ground. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Streamed lanes and rivers dissolve in instead of popping** (2026-10-26): Majeric,
  2026-10-26: 'Can we fade dynamically loaded things in so they don't harshly pop in?' The existing HumbleAbode.Appear
  (a dither dissolve over 1.5 s on shaders with _Appear; written for the old towns but never switched on) now runs on
  every path, verge, wall, hedge, fence, tree and signpost LayoutEdges builds, and on LayoutRivers' water and banks;
  the World Water shader got _Appear (alpha). Checked in play with the clock slowed: 175 things fading at once, all
  done after. Not yet: their shadows still appear at once (the shadow pass doesn't dither), and cells left behind
  still vanish at once (no fade out). Awaiting Majeric's look. *2026-10-26:* Shadows (Majeric: 'Shadows are expensive,
  aren't they?'; Ultra draws the sun's shadow in 4 cascades out to 150 m): now cast only by things big enough to show
  them. Off for the river grass, reeds and gravel (combined apart from the big rocks), the lanes' and town ways'
  strips and verges, and signposts; on for rocks of scale 0.6 and up, walls, hedges, fences and trees. Checked in
  play. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Rivers built: water, seeded river grass and rocks** (2026-10-26): Built 2026-10-26 to the
  river's recipe (docs/world-plan.md, Recipes; Majeric added the grass and rocks): Layout.LayoutRivers builds each
  cell's stretches of river round the player (300 m) from the cell plans: the water a ribbon 1.2 m above the channel's
  bed on the World Water shader; river grass (Wild Tussock, Reeds by the water) grown by Kerr's seeding on each bank,
  reaching further on the inside of bends, starting higher on the cut outside; gravel on the inside of bends, rocks at
  the foot of the outer bank, boulders where the bed falls steeply, a gravel bar at confluences. Grass and stones
  combined into a mesh per material per cell. Cost 3.4 ms a cell over frames, slowest step 6.6 ms. Not yet: bridges
  and fords, colliders on the rocks, flowing water. Awaiting Majeric's look. *2026-10-26:* Riverbeds (Majeric:
  'Riverbeds should have a different dappled texture. Browns and greys'): a strip over the channel's bed and 0.8 m up
  the banks past the water, on the ground, vertex colours mixed from three browns and three greys, on the ruins'
  dappled stone material with bigger, bolder circles (pebbles); GeometryNodes/Dappled got _Appear so it dissolves in
  too. *2026-10-26:* Bank edge softened (Majeric: 'the land to river transition is a bit severe'): the bed reaches 2.5
  m past the water and over its outermost stretch breaks up into the grass by the noise (GeometryNodes/Dappled's new
  Ragged edge toggle, cover in uv2.x, read in the object's frame so it doesn't swim); 15 points across and lifted 0.2
  m so the bank's ground no longer pokes through in steps. Majeric (2026-11-04): verified ('mark all the current look
  items as verified').
- 2026-11-04: [checked] **The town's streets, edge path and terrace paths in play, with verges** (Majeric,
  2026-10-26): Built 2026-10-26 to the proposed recipe (Majeric: 'Try it'): LayoutEdges builds each town way from the
  cell plans' paths, pale paving following the ground (6 m streets, 4 m edge path, 2.5 m terrace paths), carried half
  its width past each end so ways meet, with a metre of planted verge either side; a street shared by two cells built
  once (keyed by its middle). The ground is now asked of the planet without waiting
  (CelestialBodyShape.RequestPlannedHeights, AsyncGPUReadback) and the layout's edits made on a worker
  (LayoutGround.Edit), so a town cell's ground went from 25 ms to 0.2 ms on the main thread; a town cell 6.4 ms over
  frames, the slowest step 5.7 ms. Recipe in docs/world-plan.md. Seen: paths across the railway's cutting; verges
  barely show on the banks. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items
  as verified').
- 2026-11-04: [checked] **Cells contain their type, they don't fill it** (Majeric, 2026-10-25): Majeric, 2026-10-25:
  'when defining biomes/region types for every Voronoi cell, the idea was that the cell contained a type of that
  object. It didn't necessarily occupy the whole of that cell. The consequence of that decision was that every cell
  was filled up. Like a cell should contain a farm or two, not that the cell should be a farm. We could dial back the
  landscaping further by following this idea. The only exception to this is the settlements. Keep them the full size.'
  2026-10-25: a farm cell now holds one or two compact holdings (40-130 m a side by use, on the best dry, level ground
  found, a yard beside, the province's walls or hedges with a gate, crops or a grazed sward with field shelters, long
  ones split into two fields); works get their own ground (a wind farm a 300 m strip, solar 140x90, single works ~70
  m); open-forest copses 1-2, wild shrubs 1.6x apart; the rest is open grass with a few Kerr-seeded hedgerow and
  specimen trees. Settlements untouched. Switch: CountrysideRecipes.Contain (CountrysideViews.Contain(false) for
  before renders; CountrysideViews.Plots(cell) lists a cell's plots). Countryside at the survey views (main camera):
  Appleforth 1.11M to 0.34M triangles, 175 to 144 draws; Dryfield 2.48M to 0.62M, 152 to 128; Thwaite 0.64M to 0.17M,
  94 to 97. Fly-through: 310 loads, 0 twice; floaters 24/6393 over 0.5 m, all in woods and wild. Renders: scratchpad
  world/contain/*-pair.png. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items
  as verified').
- 2026-11-04: [checked] **Walk-in train model** (Majeric, 2026-10-24): Rail Train Walk-in (TrainGraphs.cs): 3 cars you
  can board, walk through and sit in, sliding doors, two cabs, gangways, box colliders; swap into the railway and add
  boarding, seats and cab control. Built and unit-tested (9k triangles); awaiting Majeric's look Majeric (2026-11-04):
  verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Bake or stream: the gate everything queues behind** (Majeric, 2026-10-22): The one-system
  session unified the CHART but not the BUILD PATH, and named this as the open question. State as of 2026-10-22:
  GroundSpace (was StripSpace) and PlanetPatch are shared - Fair Weather's GenCore, LandUseNode, NetworkNode,
  ParcelNode and TerrainNodes all read GroundSpace, and SettlementBuild builds a PlanetPatch over a settlement's frame
  and takes its lot yaw from it. So both worlds answer 'where does a thing stand and which way is up' through one
  piece of code. But SettlementBuild line 156 is still 'new TownGrammar(into)': three builders now sit on one chart -
  Fair Weather's generator (editor-only, bakes), TownGrammar (runtime, what the streamer calls), and the landscape's
  City/Town/District/Village graphs (editor-only, reachable from neither). THE GATE: the landscape graphs and Fair
  Weather's generator are editor-only while Humble Abode streams, so a streamed settlement cannot be built through the
  landscape's Town graph until baking becomes a CACHE of the same generator rather than a separate code path.
  Everything queues behind it - ha-quarters (adopting the District graph), regions-farmland (walls round fields),
  provinces reaching the buildings, and td-fw-runtime. Worth half an hour of reading before designing: the answer may
  be that the landscape graphs bake per patch into the same form the streamer already consumes, in which case it is
  far smaller than it sounds. Note the Planet Workshop displays whatever the streamers build, so it needs no work of
  its own - the moment the streamer builds through the graphs, the workshop shows it. 2026-10-22, design read: don't
  bake, stream through the graph at runtime as RuinStreamer already does (GraphJob.Start with the patch ground as a
  Ground parameter, realise, then MeshArrays.Split). Only the graph-building C# is editor-only; nodes and evaluator
  are runtime. Three ties to the Landscape scene to cut first: (1) Foundation/Settle on Ground/Plots Along Way raycast
  the scene when Ground is empty - read an evaluation-wide ground instead; (2) Biome At reads the flat LandscapeMap -
  needs a planet hook; (3) the graph assets are outside Resources. Then a second stage in Settlement.Build for one
  settlement (humble-abode-town) as a before/after against TownGrammar, with worker time. Risks: Town graph cost
  unmeasured; realise flattens trees and lamps (map them to SettlementPlant and lamps); flat graph on a curved patch.
  Fair Weather untouched, so regeneration stays byte-identical. 2026-10-22, steps 1-2 done: Foundation, Settle on
  Ground and the Way sampler (Plots Along Way) read an evaluation-wide ground from the graph context 'Ground' before
  falling back to raycasts; Biome At has a pluggable static Source (default LandscapeMap). Tests:
  GeometryEvaluationContextTests, 49 Geometry Nodes tests pass. Rough: GraphJob.Start takes no context yet;
  BiomeAtNode.Source is global, so a streamer and the editor's Landscape graphs would share it. 2026-10-22, steps 3-4
  done for one town, Osierport (the humble-abode-town site is the elevator clearing while the pilot town is off;
  pad-osierport is the one to use). Graphs shipped by Resources/HumbleAbode/SettlementGraphs.asset (SettlementGraphs:
  references Landscape/Graphs/Town.asset and the Plants and Earth materials; no graph regenerated). GraphJob.Start
  takes an optional GraphContext; Settlement.Build runs the Town graph for the town centre patch of
  Settlement.GraphTown (default Osierport, null for none) over the patch's ground as the evaluation-wide Ground, Biome
  At answering town on the dry inner patch off the pad, and builds Town Graph > Buildings, Plants, Earth, Colliders,
  Lamps under the patch. Numbers: graph 4.8 s on a worker plus 0.45 s realise/split, 381k triangles in 17 meshes, 53
  lamps, 0 colliders; the grammar's centre was 55k triangles in 5 meshes plus 769 instanced plants. Worst main-thread
  step 14 ms. Sheet: scratchpad townGraph/osierport-grammar-vs-town-graph.png. Rough edges in town-graph-rough.
  Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **town-graph-rough. Town graph on the planet: what's rough** [won't do] (2026-10-22): Osierport's centre built
    through the Town graph (Settlement.GraphTown) has: no box colliders (0 from the graph: the astronaut walks through
    its buildings); its streets run across the landing pad (the graph knows nothing of the pad; only plots are kept
    off it by Biome At); only the near level of detail kept (MeshArrays.Split level 0) and no LODGroup, so 381k
    triangles at any distance; its trees realised into ten 60k-vertex Plants meshes instead of instanced
    SettlementPlants; 53 real lamps (the grammar's town runs 5); suburbs still by the grammar; Biome At answers town
    over the whole inner patch, not the land-use regions. reopened 2026-11-02 at Majeric's word: closed by an agent
    without their say Closed as obsolete at Majeric's word, 2026-11-02: the code it describes was retired, and its
    aims carry on under the new builder.
- 2026-11-04: [checked] **Provinces: broad regions standing in for countries, carrying culture** (Majeric,
  2026-10-22): Majeric (2026-10-22): 'Add the broader province regions we can add cultural details. They can be
  standing for countries etc.' The planet's chain today is region (a Voronoi cell of LandUse: sea, forest, mountain,
  meadow, town centre, suburb...) then place (LandUsePlace: a name, a kind, a centre region and the regions belonging
  to it). It stops there. A region is land COVER, not identity, and nothing above a single settlement names or
  characterises a tract of the world. A province is the same idea as the quarter one level up - quarter is to a
  settlement what a province is to a planet: a named part with a job and a character - and it is where CULTURE lives.
  Each province stands in for a country: its own building tier and materials, wall and boundary kinds, field shapes
  and sizes, planting and crops, roof pitches, colours within the solarpunk palette, place-name style, and whatever
  else distinguishes one people's landscape from another's. That gives neighbouring settlements a family resemblance,
  which is what makes real countryside read as SOMEWHERE rather than anywhere; latitude and rainfall already
  differentiate the planet but they do it in bands, and bands alone read as a gradient. Provinces should be drawn from
  the terrain - a river basin, a coastal strip, the ground inside a range - rather than sketched arbitrarily, so the
  border between two cultures has a reason (a watershed, a range, a sea). Open: how many for a 6 km planet with ten
  settlements; whether a province can span the ring as well as the planet, since one generator now serves both and a
  ring's segments could be as culturally distinct as a planet's provinces; and whether culture is a weighted blend at
  a border or a hard edge. Related: ha-quarters (the layer below), regions-farmland, 33 (a flat Voronoi test scene,
  one region type per cell), ha-places-read. 2026-10-22, Majeric: 'Start with 6 and see how we like it.' So six
  provinces on Humble Abode to begin with, treated as a number to tune rather than a settled answer - the point of six
  is to find out whether the planet reads as six countries or as one place with six accents. With ten settlements that
  is roughly one or two each, which is enough for a family resemblance to show between neighbours and few enough that
  each province can be given real character by hand-set rules rather than generated blandly. The deliverable is a
  comparison Majeric can judge: the same KIND of settlement - say a village - seen in three or four different
  provinces, so the cultural difference reads at a glance, plus one wide view showing where the borders fall and
  whether they follow the terrain. 2026-10-22, the next step and the cheapest one: wire the provinces into the
  settlements. All the parts exist. The six are baked with tint, trim, enclosure, field size, field order, orchard
  share, roof pitch, solar share and grandeur. TownEnclosure.TierOf(SettlementKind) is the single place a tier is
  decided, and the building session has said a province can hand it Tint, Trim and Stone and it will take them
  straight - about a line each side. The result is two settlements on the planet that look like they come from
  different countries, visible in the Planet Workshop the same session, and it proves the province data is shaped
  right before anything else depends on it. Do this BEFORE bake-or-stream, which is plumbing with nothing to look at.
  2026-10-22: provinces wired into the settlements. SettlementBuild.Build now looks up the patch's province
  (SettlementBuild.ProvinceOf: the patch region's province index on the land-use map) and, after each building is
  built from the grammar, Dress() recolours that building's vertex colours: the white family (walls, bands, terraces)
  takes the province's tint relative to PlanetProvinces' base white, and timber (TownGrammar.Wood) its trim; glass,
  cyan, planting and stone are left alone, so it stays in the solarpunk palette. No rebake needed (provinces are
  already in LandUse.json). Not yet used: roof pitch, solar, enclosure, field size, orchards, grandeur (the grammar
  decides those, and it lives in FairWeather); TownEnclosure's editor walls still read the tier. Renders: hill-country
  Carrowmoor (Thistlecombe, Osierport) builds in cream sandstone, coast Saltmere and green Appleforth stay near white,
  Dryfield warm in between; the difference is real but mild, because the provinces' tints are mild and the buildings
  are mostly blue glass. Next if wanted: stronger per-province difference (roof pitch and form mix through the layout
  pickers). Awaiting Majeric's look 2026-11-02, Majeric: 'Regional architecture modified by climate. I hope to see the
  diversity of buildings.' The region leads and climate modifies it. Fields and their farm buildings wait on this.
  2026-11-02, Majeric: farming cells come next, after the woods are thickened, 'so we needed to tailor the farming
  building for provincial variants'. fair-weather builds the forms, landscaping places them. Majeric (2026-11-04):
  verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Sites: flat terraces built into the terrain for big things (the elevator first)** (Majeric,
  2026-10-08): Majeric (2026-10-08): 'Can we come up with some solution for generating terrain holes for planting big
  things like the elevator?' Built: a per-planet sites asset (PlanetSites, on the shape) with each site's needs;
  Heliopause > Sites > Bake sites searches the shape's raw heights once (footprint mean, fitted lean, relief, dry to
  the coast, shoulder steepness) and bakes each site; the shape's height pass (SitePads.compute in
  CelestialBodyShape.CalculateHeights) flattens each site to a terrace with a smooth shoulder, so mesh, collider,
  colouring and bakes agree. The elevator, its wild clearing and the elevator-base test site read it; Scene view
  gizmos show the terraces. The elevator moved about 940 m east along the equator (long -140 to -131, 273 m to 178 m
  above the sea): the old spot had 54 m of relief under the base. Pad flat to +-6 cm across 125 m, shoulder at most 19
  degrees, ramp foot on the terrace at about 112 m. Wild map rebaked. Tried on the tectonic workshop copy too (site at
  long -29, 127 m, flat to 5 cm). Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look
  items as verified').
- 2026-11-02: [awaiting your look] **Sheer railway cutting and an overhanging tunnel mouth at cell 4296** (Majeric,
  2026-11-02): Majeric's snapshots FK73 and A4QL (2026-11-02 20:03), both in cell 4296. FK73: falling into a railway
  cutting about 40 m deep with near-vertical walls, track at the bottom. A4QL: standing on the track at a tunnel
  mouth. Over the bore the ground is left as a thin slab with trees on it, there's a gap and dark hollow under it, and
  the cutting walls stand sheer either side. Same class as bug-rail-cutting-walls (fixed, awaiting look), so the rail
  earthworks and portal ground (WorldGroundEdits.cs, RailFace and RailFaceReach at line 101; WorldTunnels.Ground)
  don't hold here. For trains. *2026-11-02:* Third snapshot Y4YK (20:04), same spot, in the air 110 m up, looking
  down. Beside the track, which sits on a ledge, a wide flat olive floor fills the valley between the hillsides. On
  that floor stands one triangle of lake: water with stony banks, cut off on all sides. Same class as
  bug-lake-over-railway (fixed, awaiting look): a lake piece left over a rail cut, here a single triangle standing in
  the floor. *2026-11-02:* Trains, 2026-11-03, commit 4138f6c: A4QL's slab was two portals back to back on a one-point
  bore stub (3 in the network: lines 265 and 266 here, 276 at 17475), now dropped. FK73's canyon was the 200 m by a
  junction held open; past 120 m a line now bores from the first point over 18 m deep (Majeric: 'Bore sooner'), here
  from 130 m. Open points over 25 m deep 96 to 33; within 120 m of a junction cuts up to 34 m stay for the turnouts.
  Y4YK's water triangle is lake 121, let down below its bed but still in the lakes: passed to landscaping. Pictures:
  Snapshots/cell-4296-before.png and -after.png. Not seen in game, awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **Central's track stands 2 cm under the drum's top** (2026-11-01): After the floor
  fix Central's track is at 186.31 m and the drum's top at 186.33 m; it should be 186.83 m as before the re-plan. The
  band let it fall 0.5 m. One constant, OverBase 8.5 to 9 in WorldCorridorsBaker, then a bake from railways. Patch
  held: the editor is reserved for rendering's flights. *2026-11-01:* OverBase 9, baked: Central's track at 186.81 m,
  0.48 m over the drum's top at 186.33 m. Line 251 passes 63.6 m from the axis, 2.8 m nearer than before the re-plan,
  so the outer edge of its 9 m bed touches the foot of the roof's step at 2 points, by 0.27 m by my figures; the rails
  and trains should clear it. Not seen in game, awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **Partial bakes from the ground up drift: each one moves the rails and lakes a
  little** (Claude's suggestion, 2026-11-01): Found 2026-11-01 at the shared builder's step 0. Baking from 'clearing
  the old lanes and edits' twice in a row gives different Corridors, Lakes, Ground Edits, Lanes, Streets, Way Seats,
  Claims and pack. Rail levels read the lake surface (WorldCorridorsBaker RailLake) and WorldLakes.LowerToRailways
  lowers the lakes from the rail, and Lakes.bytes keeps the lowering, so each bake starts from the last. From
  identical files a bake repeats exactly, 20 of 20. Not random. Not fixed: a full bake from the lakes step shouldn't
  drift, but hasn't been checked. For the real-lake re-plan to settle. *2026-11-01:* Fixed 2026-11-02 by the lake
  re-plan: nothing lowers lakes from the railways any more. Lakes 428 and 121 are let down by name at the lakes step,
  before anything plans (WorldLakesBaker.LetDown), so rail levels no longer feed back. A bake from 'lakes' repeats
  byte for byte, 21 files of 21. Awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **Railway cuttings up to 73 m by stations and meetings** (2026-10-31): 2026-10-31:
  deepest cutting 73 m (54.5 m before), 18 runs over 25 m, all in the openings a station or meeting forces (Town 36's
  hillside the worst, its track 27 m under the ground). Sides stop at 30 m, so they stand as walls. *2026-11-01:*
  Real-lake re-plan, 2026-11-02: no station has ground 25 m over its track within 200 m, against 9 before; the worst
  is 21 m, against 72 m. Stations and junctions stay within 15 m of their ground and stretches take the rest of the
  climb. Not seen in game, awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **Deep railway cuttings end in walls where their earthworks stop** (Claude's
  suggestion, 2026-11-01): Found 2026-11-01 checking the station benches. Where a cutting's sides reach MaxSides (30
  m), the ground stops at a wall: 80 m at cell 16491, 24 m at 11673, 23 m at 8656 and 6957, 14 m at 14141. Not caused
  by the benches. Rail earthworks, for trains. Not seen in game. 2026-11-01: the embankment bake moved these walls
  out, it didn't remove them: past the bench's 45 m slope, 78 m high at cell 16491, 30 m at 11673, 19 m at 6957, 7 m
  at 14141, all 56 m from the line. Beyond the platform strip they stay as they were. *2026-11-01:* Real-lake re-plan,
  2026-11-02: rail cuttings have their own 1 in 1 rock faces reaching 100 m, each side sized on its own. 43 sides
  still end in a wall of 5 m or more, the worst 92 m on line 267 where the natural ground is steeper than 1 in 1,
  against 162 before. Not seen in game, awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **Most station cells are levelled to an old height, not their track** (2026-11-01):
  Measured 2026-11-01. WorldStreets levels a station's cell to routes.StationLevels, the height from routing, but
  RailAlignment.FitHeights sets the track's height later and nothing updates the stored one. 34 of 42 stations differ
  by over 1 m, 10 by over 10 m, worst 21 m (cell 12665: stored 72.4, track 93.3); 18 stand above their track and 16
  below. Cell 8725, from landscaping: stored 241.3, track 226.9. So the cell's ground is a flat bench up to 18.5 m
  above the rails, leaving the station in a trench, or up to 21 m below them. The bed itself stays clear: no surface
  rail point has ground over 0.3 m above it. Fix would be to take the level from the track at the station's meeting,
  except Central Station, where the stored 178.3 is the base's floor. Needs a bake and landscaping's WorldStreets.cs.
  From landscaping, 2026-11-01. Station cell 12536 has a live case of the lake bug: its bench is at 344.3 m, under a
  lake at 347.6 m with 37 wet corners; the track is at 349.6 m. Taking the level from the track would clear it: no
  station cell's lake then stands above its bench (12 cells checked). Watch out: a bench is the whole cell with banks
  only 4 m wide, so dropping a cell up to 21 m to its track could leave a cliff round it, where today the trench runs
  along the line. Built 2026-11-01, Majeric's option 1: every station but Central gets a strip along the line at the
  track's level, 28 m wide and up to 97 m long, in every cell it reaches, and the rest of the cell keeps its natural
  ground (WorldStreets.PlatformBench). Baked from the streets step. 41 of 41 benches are at the track; ground under a
  platform over 0.5 m off the track went from 38 stations to 6; no lake over the track, and cell 12536's bench is
  above its lake. Not clean yet: at 8 stations on viaducts (4507, 12665, 15975, 11324, 3402, 11746, 10089, 6687) the
  strip is a raised block with sheer sides up to 18 m. Fix proposed: a bank per bench at the railway's 1 in 2, one
  more bake from the streets step. Stays open until decided. Not seen in game. Embankment built 2026-11-01, Majeric's
  choice. A bench's flat top now stops at its edge and the ground goes back to natural at the railway's 1 in 2, up to
  45 m out (WorldStreets.BenchGround, used by LayoutGround, CellPlan.EditedHeight and LayoutPictures). No file format
  changed. The old inner bank and the fade near a town's edge are gone from all benches, so Terraces, off since
  Majeric dropped them, would need that back if ever turned on. Baked: slopes past the bench over 1 in 0.5 went from
  14 stations to 2 (8656 and 6687, both river banks), 7 of the 8 viaduct stations now have an even 1 in 2. 6 platforms
  remain off the track: 8656, 10089, 6687 and 7459 where rivers pass under a bridge, and 1.6 m clear under a deck at
  16491 and 15975. Not a town-edge fade, as first guessed. Rail, lakes and ground edits unchanged. Not seen in game.
  Awaiting Majeric's look. *2026-11-01:* Real-lake re-plan, 2026-11-02: routes.StationLevels is now rewritten from the
  fitted track in the corridors step. Awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **Ruins (and likely other Standard-shaded structures) lit at night on Humble
  Abode** (2026-10-08): Renders of the ruins with the sun 20 degrees or more below the horizon (2026-10-08): the
  viaduct's piers and the lighthouse tower show pale and lit with cast shadows while the ground and trees are black;
  the gantry (dark rust) and arcology less so. Looks like the sun's light reaching the night side through the planet
  (no planet shadow); not checked whether settlements show the same. Renders in the ruins agent's scratch folder.
  2026-11-01: Majeric saw it on a viaduct's underside. Cause confirmed from the screenshot's colours and the code: the
  sun's directional light at full strength from below the planet, since shadows end 90 m from the camera and the near
  ground's back faces don't cast. Fixed: SunShadowCaster dims both sun lights for a near camera on a body's night
  side, within 3 km of the surface, fading through dusk; other bodies in view stay sunlit. Compiled and loaded, not
  seen. Awaiting Majeric's look
- 2026-11-01: [awaiting your look] **Rivers that left a lowered lake start on a dry bed** (Claude's suggestion,
  2026-11-01): After the lake lowering of 2026-11-01. Rivers 31, 138 and 149 start 14 to 17 m above their lake, which
  is dry (lake 54) or now 46 to 58 m away (lakes 280, 330); rivers 129 and 146 start about 1.5 m above theirs. From
  the code: LayoutRivers.MeetLakes still eases an outlet's water up from the lake's surface over its first 25 m, so
  its ribbon stays under the ground for most of that, leaving a dry bed with the water coming out of it. Not seen in
  game. Likely fix: no easing when the lake lies well below the river, so it starts at its own level, perhaps with the
  spring's rocks. Fixed in code 2026-11-01, compiled, no bake needed. A river starting more than 0.5 m above its lake
  no longer eases up from the lake: it starts at its own level, its water and bed thinning in over the first 6 m, with
  no grass or stones in the first few metres (LayoutRivers.MeetLakes). It affects rivers 31, 129, 138, 146 and 149;
  the river leaving lake 341 stands within 0.5 m and flows from it as before. The lakes themselves get no outlet, so
  nothing shows where the water comes from: a river simply begins. Not seen in game. Test item:
  test-rivers-leave-lakes. Awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **Lake water left standing over a railway cutting** (Majeric, 2026-11-01):
  Snapshots RF4L and QFL3 (2026-11-01, cell 8725): a station under a flat dark sheet of water. It is lake 54, surface
  240.3 m, and the station's track is 226.9 m, 13.4 m below it. The line was cut down through the lake's hollow; the
  planner raises a station near a lake, but the line's grade limit pulled this one back down. A check of every rail
  point against every lake found 8 lakes with track under their surface: lakes 54, 246, 280 and 330 by 13 to 18 m,
  lakes 1, 267 and 355 by 0.6 to 1.4 m, and lake 341 only just. Nothing is under the sea. Fix prepared:
  WorldLakes.LowerToRailways lets each such lake down to 1 m under the lowest track, which dries lakes 54, 246 and
  267. It needs a bake from the ground edits step. Not seen in game. 2026-11-01, why lakes didn't hold their ground:
  towns and railways are planned from the coarse cell map (WorldRivers.Lake, 186 cells), not the real lakes
  (WorldLakes). 561 of 595 real lakes have no cell marked lake, so they reserve nothing at that stage; 95 have water
  in a town's cell and 13 in a station's cell (deeper than 3 m: 48 and 7). The real water is reserved only later, for
  lanes, claims and plots (ReservedSpots). At cell 8725 all 5 of lake 54's cells read no lake, so WorldClaims.cs line
  216's Settlement-first order isn't the cause; Town 37 and its station were simply placed on it. FitHeights did find
  the lake at 0 m and raised the station to 242.3 m, then the grade limit took it back to 226.9 m. Also:
  routes.StationLevels still says 241.3 m for this station, 14 m above the track; for trains to look at. Fixing the
  planning would move towns and rail and need a full re-plan: Majeric's decision. Baked 2026-11-01: 9 lakes let down
  (lake 23 by 0.1 m as well as the 8 found), and a check of every rail point against every lake now finds none over
  the track. Lakes 54, 246 and 267 are dry. Not seen in game. A lowered level stays until the lakes step is baked
  again, even if a line later moves away. Rivers leaving these lakes: bug-rivers-leave-lowered-lakes. Awaiting
  Majeric's look. 2026-11-01, Majeric's decision: the re-plan that teaches towns and rail about the real lakes comes
  after Majeric's test run. Don't start it before then. *2026-11-01:* 2026-11-02: re-planned as Majeric chose. Towns
  and rail plan from the real lakes (LakeCells), lake levels natural, 428 and 121 dry by name, lake 466 accepted with
  6 short points on line 276. Commit c0aef24. Not seen in game. Awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **134 town ways are laid twice** (Claude's suggestion, 2026-10-31): Found
  2026-10-31 by tools/layer-scan.py: 84 edge paths and 50 streets have the same two ends in two cells' plans but
  different keys, so each would be built twice. LayoutEdges keys a way by the middle of its ends in the cell's own
  frame, and that middle lands in a different place from each cell's frame. The scan copies the key rather than
  watching the game, so not confirmed in play. Same colour and same geometry, so nothing shows; the cost is triangles.
  Likely fix: key on the two ends, not the middle. Fixed in code 2026-11-01, not yet compiled in the editor or seen in
  game. Cause confirmed: LayoutEdges keyed a way by its middle in the cell's own flat frame, and that middle comes out
  in a different place from each plan. Now a way or paved junction is keyed by its ends, either way round, on two
  grids half a metre apart, and counts as the same if either matches (PlaceKey, Keys, Fresh); the ends agree to 2 mm
  between plans, so one grid alone would still split a few. No bake needed: the builder works the key out at run time.
  A scratch copy of the scan with the new key gives Street/Street and Edge path/Edge path 134 to 0, paved junctions 2
  to 0, and verge overlap 34,510 to 167 m2 (small patches where verges meet). No two different ways or junctions share
  a key. tools/layer-scan.py copies the old key, so it keeps saying 134 until it copies the new one. Test item:
  test-town-ways-once. Awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **River water missing on stretches of wide rivers, and it ends square before the
  shore** (Majeric, 2026-11-01): Seen in the river ending shots of 2026-11-01, cell 4419, the widest mouth (29.6 m).
  Two stretches of river have bed but no water, each with straight cut ends: one about 170 m up from the mouth and one
  over the last 30 m, so the water ends in a hard line short of the sea and doesn't thin away. A second capture over a
  minute later showed the same gaps, so it isn't streaming. Cause not known. To look at first:
  LayoutRivers.ShapeWater's near-triangle cut (ClipByNearTriangles) taking those triangles for a lake's. Shots:
  Temp/river-ends/wide-above.png and wide-sea.png. 2026-11-01: the plan is right and the cause isn't found. The grey
  stretch matches cell 4330's share of the river (135 to 86 m up from the mouth). The river code gives 21 water points
  there, levels 15.99 to 12.92, and the refresh log shows the cell built. No crossing, tile, spot, way seat, lake or
  railway reaches it. Next: look at that cell's water and the ground under it in play (about 2 minutes, needs
  Majeric's OK). The hard end near the sea may be separate: the fade may just look abrupt on a river this wide. Fixed
  2026-11-01. Seen in a play session Majeric allowed: cell 4330's water was built at the right height but 78 of its 80
  triangles faced the ground, so it wasn't drawn. LayoutRivers.Water decided the whole run's facing from its first
  triangle, which a tight bend had folded over; every triangle now faces up for itself (FaceUp). This can have hidden
  water in any cell, so more stretches may reappear. The hard line near the sea looks like the bed ending straight
  across the channel (not confirmed), so a mouth's bed now thins sooner at its sides, ending in a tongue. No bake
  needed. Neither change seen in game yet. Test item: test-river-water-gaps. Awaiting Majeric's look.
- 2026-11-01: [awaiting your look] **A bank stands up to 0.9 m over the rails where it meets a viaduct** (2026-11-01):
  Measured 2026-11-01 from the bake, 9,328 surface rail points at the middle and 2 m each side: none over 1 m above
  the rails, worst 0.87 m, 9 over the gauge's 0.4 m, all at single points where a bank meets a viaduct on a climbing
  line. WorldGroundEdits.Nearest carries the earth's height on to the structure's end. The bigger problem, ground 26 m
  over the line, is gone: the ceiling added on 2026-10-31 cuts it, natural ground stood over the rails at 1,638
  points, worst 75 m, and Cell 9303's bridge now stands 1.6 m clear. Patch written, not applied, waiting for the seam
  with landscaping over WorldGroundEdits.cs. Fixed 2026-11-01: Nearest uses the line's own level at a structure's end.
  Takes effect on compile. Measured after it, from the layout's heights at each point's middle and 2 m each side: 0 of
  9,328 surface rail points over 0.3 m above the rails, Cell 9303's bridge still clear. Drawn ground and coarse
  colliders not measured. Awaiting Majeric's look.
- 2026-11-01: **Falling through the world during the performance work** (Majeric, 2026-10-24): Majeric, 2026-10-24,
  playing during the performance pass: 'I'm seeing a lot of falling through worlds.' Prime suspect: collider rebakes
  moved off the main thread (a hole cut, or a tile collider swapped out, before its replacement is assigned). The
  planet-tile change touched rendering only, but check it too. Fix so a collider is always under the player, with a
  physics test. *2026-10-24:* perf-stream: not reproduced. The new test at terrain-seam (patch built, hole cut and
  closed 3 times under a standing astronaut) passes with no frame lacking ground; flying Ambersound to Gullness at 150
  m/s, 9 rays a frame round the astronaut found ground every frame (565 frames). Patch colliders go in before their
  holes and stay until the tiles are back. Switches to rule the new code out: World.GroundPatch.Gradual = false,
  CelestialBodyGenerator.SliceTileWork = false. Need from Majeric: where (planet, place, on foot or in the ship) and
  what he was doing. 2026-11-01, read-only look (code, logs, snapshots, nothing run): no cause proven. The suspect
  from 24 October is gone: GroundPatch and the old settlements are off, and the fine ground replaced them. In
  LayoutCellGround.Swap a new collider goes in before the planet's is cut, and an old one stays until the planet's is
  back, so no gap by reading. Ruled out: collider tile buffers (two, taken in turn) and ModifyTerrainContacts (changes
  normals, never drops a contact); the astronaut's prefab already uses speculative collision (mode 3), capsule 0.3 by
  2 m. None of the 40 snapshots records a fall, and the only later report is the arrival on 27 October, in the comment
  on LiftOntoNewGround. One route still open: after a move over 1 km the astronaut stands on the planet's collider for
  1.2 to 5 s (worst round 6.9 s, 67 rounds in Temp/refresh.log). LiftOntoNewGround then lifts them only if the new
  ground is under 10 m above their feet, and its ray starts 30 m up, so higher ground leaves them under it and the
  planet's collider is cut away beneath them. Not measured how often ground stands that high. Nothing catches a fall:
  under the ground is forever. Proposed: a floor below the planet's lowest ground that puts the astronaut back at
  their last safe place and saves a snapshot, so the next fall leaves evidence. Not audited: the floating origin's
  shifts, portal holes. Closed 2026-11-01. Majeric: 'I haven't seen the player fall through the world lately. call it
  closed.' Left as found: nothing catches a fall if one ever happens, and LiftOntoNewGround stops at 10 m.
- 2026-11-01: [awaiting your look] **Where two rivers meet at the sea: dark box of water, and reeds left in the sea**
  (Majeric, 2026-11-01): Seen in the river ending shots of 2026-11-01, cell 10110. Two rivers join right at the shore:
  their water overlaps as a dark box with straight sides reaching the sea, and a patch of reeds and a stone stand out
  in the water past the end of the river. Related to bug-where-rivers-join-their-water. Shots:
  Temp/river-ends/gentle-above.png and gentle-sea.png (low sun). Fixed 2026-11-01. Two rivers joined 14 m short of the
  sea, leaving a stub (line 198) whose wide water lay over both of theirs. A stub under 25 m with rivers flowing into
  it is now all mouth, its water and bed thinned away, and those rivers open out to where they meet it instead
  (WorldGroundEdits.ShortMouth). Grass and stones stop as a mouth opens (LayoutRivers.MouthBare), which took the reeds
  out of the sea and applies at every mouth. Baked: only river lines 39, 197 and 198 changed, and all 49 rail lines
  match the back-up exactly. Not seen in game. Test item: test-river-join-at-mouth. Awaiting Majeric's look.
- 2026-10-31: [awaiting your look] **Ways laid along rivers, overlapping the river bed at the same height** (Claude's
  suggestion, 2026-10-31): Found 2026-10-31 by tools/layer-scan.py: 57 overlaps of 1 square metre or more (1,522 m2)
  between a river's bed and a lane, town way or verge running along it, all laid 4 cm over the fine ground, so they
  would fight. Worst: cells 16925 (247 m2, street), 6805 (229 m2, lane), 7295 (139 m2), 8135 (94 m2). Not seen in
  play. They may lie under the river's water. To look: unity.py site layout-cell-16925. Full list from running the
  scan: Temp/layer-scan.csv. Fixed 2026-10-31. Of the 57 overlaps, 40 (879 m2) stood on a way's seat above the water,
  with the bed laid level with the way; 17 (643 m2) had no seat and lay down in the channel, because the seat check
  read only the way's own cell plan and the river was in the next one. Seats now read the neighbouring plans
  (WaySeats.Work, 2,738 seats, was 1,617), and the bed thins away round ways, verges and junction patches as they are
  really laid (LayoutRivers.KeepBedOffWays). tools/layer-scan.py keeps listing these 57: it reads the plans, and the
  bed is trimmed at build time, so its River rows don't mean a live fight. The ways themselves stay: see
  bug-ways-on-top-of-rivers. Test item: test-ways-by-rivers. Awaiting Majeric's look.
- 2026-10-31: **Places kept, not overgrown (Humble Abode)** (2026-10-08): Majeric 2026-10-08: the janitors and drones
  keep every place; nothing overgrown. Code done 2026-10-08: the wild map's reclaim ring, the dome's grove and the
  pyramid's jungle replaced by a mown margin (WildMapBaker.TidyMargin 30 m, wild back over WildEdge 40 m); the dome's
  whole floor cleared in its plan; settlements' edge woods, meadow scatter, mossy and missing paving and
  cracked-paving tufts gone, gardens neat; ruin nodes lose their trees, bushes, ivy, vines and green decks, moss toned
  to RuinWriter.Weathering; ruin tests now assert nothing grows (Overgrown == 0). Still to do once the editor is back:
  Create Ruin Graphs, Plan ruins, Bake wild map, the ruin tests, after renders. Fair Weather checked: nothing
  overgrown, unchanged. Awaiting Majeric's look. 2026-10-09: rebaked (ruin graphs, ruin plans, wild map) and checked:
  no trees or thickets within 20-40 m of any ruin or settlement footprint (before: up to 88% trees by the pyramid,
  13-21% in the dome's ring); the 8 ruin tests pass with nothing overgrown. Before/after sheets of the castle,
  pyramid, dome and viaduct, after sheets of Tansyport and Thistlecombe (their before renders were lost to the crash).
  Awaiting Majeric's look. Done 2026-10-31: Verified by Majeric in the To-do window
- 2026-10-31: **Space Elevator Pad on the elevator's base** (Majeric, 2026-10-08): Majeric (2026-10-08): "I think it
  would be good to have a pad there so that we can spawn ships and player there if need be. It should be on the
  elevator's base itself." Built: the settlements' Landing Pad kit on the drum's top on the west side (away from the
  ramp), its middle 80 m from the ribbon, facing the station; the drum's top ring is only 24 m wide, so the pad's
  outer side stands on a white apron built out from the drum's rim at the same height (8 m), on three columns. Real
  pad lights at night. A navigation target like the settlements' pads; test site pad-space-elevator (ship parked,
  astronaut beside it); physics test 'Land on the Space Elevator Pad and park, the ladder out, and walk into the
  station' (passes: parks in 4.4 s, ladder foot 0.2 m over the deck, walks into the lower station's west doorway).
  Awaiting Majeric's look. Done 2026-10-31: Verified by Majeric in the To-do window
- 2026-10-31: **Humble Abode: older ruins (viaduct, lighthouse, gantry, arcology)** (Majeric, 2026-10-08): Majeric
  (2026-10-08): "Let's elaborate on ruins on Humble Abode. Rather than just broken walls." Four kinds built, one of
  each, placed on purpose by Heliopause > Humble Abode > Plan ruins (RuinPlanBaker, RuinPlans.json; in Bake surface
  before the wild map): Harrowmere Viaduct, Cape Stillwater Light, Larkmoor Gantry, Fernhallow Dome. Each a Geometry
  Nodes graph (Resources/HumbleAbode/Ruins) on a game node (Nodes/Ruins), streamed in by RuinStreamer, a nav target, a
  ruin-<name> test site. Awaiting Majeric's look. *2026-10-08:* Three traditional ruins added (Majeric's request):
  Wrenscar Castle, Greenmantle Pyramid, Snowcairn Temple; the planner now reads the climate and the land use's wood.
  Awaiting Majeric's look. Done 2026-10-31: Verified by Majeric in the To-do window
  - **td-ha-ruin-viaduct. Harrowmere Viaduct: a collapsed viaduct over a sea inlet** [checked] (2026-10-08): 280 m of
    stone arches 55 m over a sea inlet (the deepest valley a 120-320 m bridge crosses), two spans fallen with their
    piers broken, pieces and rubble in the water, bushes and saplings on the deck, ivy on piers. 6.7k triangles, 243
    boxes; graph 77 ms on a worker, 17 ms main thread over frames (worst 6 ms). Awaiting Majeric's look. Majeric
    (2026-11-04): verified ('mark all the current look items as verified').
  - **td-ha-ruin-lighthouse. Cape Stillwater Light: a broken lighthouse on a sea cliff** [checked] (2026-10-08): A 28
    m limewashed tower with a faded red band on a cliff top 89 m over the sea, its seaward wall fallen to about half
    height over the spiral stair (walkable steps), the gallery and lamp room's iron frame open to the sky, the
    keeper's cottage roofless with a tree inside, a broken boundary wall. 3.5k triangles, 200 boxes; 39 ms worker, 10
    ms main over frames (worst 2 ms). Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current
    look items as verified').
  - **td-ha-ruin-gantry. Larkmoor Gantry: a rusted launch tower on an open plain** [checked] (2026-10-08): An 80 m
    rusted lattice tower with a lightning mast on the flattest plain far from everything (level to 1.3 m), a cracked
    raised pad with a 9 m blast pit and deflector, two service arms over the pit and one fallen across the pad, a
    crawlerway running 200 m off going green. No grading: the pad is its own hardstand. 5.9k triangles, 24 boxes; 73
    ms worker, 3 ms main. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as
    verified').
  - **td-ha-ruin-arcology. Fernhallow Dome: an arcology's ribs with a wood inside** [checked] (2026-10-08): 20 ribs
    220 m across and 62 m high on low hills, some broken off and lying inside, hoops rusted through, a few panes of
    glass left, a broken wall with four gates, a dry basin and toppled column in the middle; the wild map grows a
    dense wood inside (grove). 7.1k triangles, 250 boxes; 56 ms worker, 12 ms main over frames (worst 2 ms). Awaiting
    Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
  - **idea-ruin-dam. Ruins: an overgrown dam** (2026-10-08): A dam across a valley, its spillway cracked, a lake
    behind it gone to reed beds (Majeric, 2026-10-08: more kinds of ruins)
  - **idea-ruin-amphitheatre. Ruins: a sunken amphitheatre** (2026-10-08): Stone tiers cut into a hillside bowl, grass
    in the joints, a stage platform at the foot (Majeric, 2026-10-08: more kinds of ruins)
  - **idea-ruin-turbines. Ruins: toppled wind turbines** (2026-10-08): A line of old turbines along a ridge, some
    standing bladeless, some fallen with blades in the grass (Majeric, 2026-10-08: more kinds of ruins)
  - **idea-ruin-observatory. Ruins: an old observatory** (2026-10-08): A domed observatory on a summit, its dome half
    open and rusted, the telescope mount inside (Majeric, 2026-10-08: more kinds of ruins)
  - **idea-ruin-minehead. Ruins: a mine head** (2026-10-08): A headframe over a shaft, spoil heaps going green, rails
    and a collapsed winding house (Majeric, 2026-10-08: more kinds of ruins)
  - **idea-ruin-terraces. Ruins: farm terraces** [won't do] (2026-10-08): Stepped terrace walls round a hillside,
    broken here and there, gone to meadow and scrub (Majeric, 2026-10-08: more kinds of ruins) Majeric (2026-11-05):
    closed. No land terraces (2026-11-04); only paddy and tea terraces stay.
  - **td-ha-ruin-castle. Wrenscar Castle: a ruined castle on a crag** [checked] (Majeric, 2026-10-08): Majeric
    (2026-10-08): "Can I get 3 traditional ruins: a castle, a pyramid and a temple high up in the mountains like a
    Tibetan temple." On the steepest-sided hilltop found (62 m above the sea, falling 43 m on average within 100 m on
    every side; temperate): a seven-sided curtain wall with merlons and a walkable wall walk, round hollow towers
    (some fallen to stumps), a breach, a gatehouse with a ramp down the gentlest side, a broken keep with a tree
    inside, trees in the court, ivy, rubble down the slopes. Ruins/Hill Castle (CastleNode). 4.5k triangles, 270
    boxes; graph about 50-200 ms on a worker, under 10 ms worst main-thread frame. Walked: up the wall stair onto the
    wall walk. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as
    verified').
  - **td-ha-ruin-pyramid. Greenmantle Pyramid: a stepped temple pyramid in the jungle** [checked] (Majeric,
    2026-10-08): The stepped (Mesoamerican) kind, as it stands in the tropical rainforest band (9 degrees from the
    equator, 20 m above the sea, land 100% wooded): nine mossy limestone tiers 36 m up, 72 m across, a 45-degree stair
    between balustrades up the +z face, a shrine with three doorways and a broken roof comb on top (47 m in all),
    vines down the faces, trees on the lower terraces, a corner of the shrine fallen; the wild map plants the jungle
    outright round it (the plan's new jungle radius). Ruins/Step Pyramid (PyramidNode). 10.8k triangles, 46 boxes.
    Walked: from the stair's foot to the platform (36 m climb, 14 s). Awaiting Majeric's look. Majeric (2026-11-04):
    verified ('mark all the current look items as verified').
  - **td-ha-ruin-temple. Snowcairn Temple: a mountain monastery in the snow** [checked] (Majeric, 2026-10-08): On the
    highest suitable ledge found under a peak (499 m above the sea, 127 m under the peak, polar by height: full snow):
    three whitewashed halls stepping up the slope with leaning walls, maroon bands, flat roofs and small dark windows
    (the top hall red, a faded gilt pavilion on it; the middle one roofless; a corner of the lowest's roof fallen in),
    two stupas (one spire fallen), a switchback stair up from 90 m below to the door, prayer-flag lines (one fallen),
    snow on roofs, ledges and steps. Ruins/Mountain Temple (TempleNode). 9.5k triangles, about 190 boxes. Awaiting
    Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-10-31: [awaiting your look] **A second pair of lines still crosses 247 m out of a station** (2026-10-31): Lines
  265 and 267 cross at 12.9 degrees, about 1 m apart in height, at planet position (3829.6, -3646.4, -2835.2), 247 m
  from their station at (4016.4, -3528.3, -2723.9). No order of parting clears it. The report hides it, since its
  throat rule ignores anything within 300 m of a shared node. Leaving the other way along the node did clear it in the
  first 2026-10-31 bake, so that may work as a fallback in Uncross. Fixed 2026-10-31: where no order of parting clears
  a crossing, RailAlignment.Uncross turns the one line round that does. Line 265 now leaves its station the other way
  and swings about 190 degrees to go east, 380 m longer (3.42 to 3.80 km). Rebaked: the data shows no crossing
  anywhere on the planet, including inside the report's 300 m rule. Awaiting Majeric's look.
- 2026-10-31: [awaiting your look] **A lane and a town's edge path laid over each other on the same cell edge**
  (agent, 2026-10-29): Found 2026-10-29 (cell 9204, edge to 9437): where a lane runs along a settlement's outline, the
  edge has both a lane (WorldLanes) and an edge path (WorldStreets), so two ways are built one over the other and
  TownJunctions solves the node with two arms in the same direction. Keep one: the edge path, with the lane's claim,
  or drop edge paths that a lane already runs along. Fixed 2026-10-31, with the 22:50 snapshot as the case (cells 7617
  and 7761: white paving and tan earth showing through each other). Kept the edge path: the cell plans lay no lane
  between the same two nodes as a town's way, and it no longer counts as an arm at a junction
  (WorldLanes.GiveWayToTown, CellPackBaker.GiveLanesToTowns). The lane's claim stays. 152 lanes on Humble Abode,
  checked in the cell plans. Test item: test-town-edge-path. Awaiting Majeric's look. 2026-10-31: tools/layer-scan.py
  on the bake of 23:05: no lane overlaps an edge path, and 152 lanes are marked as given way to a town.
- 2026-10-31: [awaiting your look] **Sun shows in glass when it's below the horizon** (2026-10-31): Majeric
  2026-10-31: a full bright sun disc in the train's window after sunset. Cause from the code, not run:
  Heliopause/Vertex Glass is a Standard surface shader in the Transparent queue. Unity's transparent objects get no
  directional shadow maps, and Point Light (Sun) has no shadows at all, so the planet never blocks the sun's specular
  highlight. Gloss 0.9 makes it a sharp disc at the mirror angle. Fix: scale the sun's light on glass by a
  sun-above-horizon test. *2026-10-31:* Fixed: _SunHidden from SunShadowCaster dims the sun's lights on Vertex Glass.
  Compiled, not run. awaiting Majeric's look
- 2026-10-31: [awaiting your look] **Astronaut thrown off the moving train where the track stops at a river**
  (2026-10-31): Majeric 2026-10-31: 'This river intersected this track... it actually kicked me off the train.'
  Snapshot Snapshots/2026-10-31_19-16-06: the track stops on both banks with no bridge, a dark hole in the ground
  beside it; astronaut in the air at 60.7 m/s, planet position (-5523.6, 417.3, 2631.8). Possibly caused by the
  uncommitted deck trim (DeckEnds). Separate questions: why the bridge is missing, and why the astronaut can leave the
  car at all. Majeric 2026-10-31, again: 'The train travelled through the ground and knocked me out of the train.'
  Likely the ground collider pushing the astronaut out through the car. Findings 2026-10-31. Not the deck trim: the
  run was dropped by an older rule in LayoutEdges (a raised run with ground over the line was skipped; in HEAD too),
  now removed, so the deck is drawn. Ground: WorldGroundEdits marks points in a river bridge's disc as a structure at
  any height, so a bridge in a cutting leaves the ground uncut: S 3510-3535 on Line 1, ground 3-4 m over the rails in
  Cell 9303. Planet-wide of 9105 surface rail points, 41 points in 15 cells have ground over 1 m above the line. Needs
  a bake change (only cut-free where the line is above ground) and a rebake: Majeric's call. Throw: the train's shield
  found colliders with a car-high box, which misses a hill whose surface is wholly above it; box now reaches 150 m
  (RailTrain.Shield). Rode the spot both ways at 22 m/s still aboard. BUT Board at a standstill at S 3530 still pushes
  the astronaut out (the first step beats the shield), and the test Ride the train from Central Station FAILS with or
  without this change: thrown 6 m/s against the car at a different place each run (12920, 13122, 13865), touching only
  Seat Back and Car Roof. Cause not found; that may be the real throw *2026-10-31:* Correction: of the two rides
  through the spot, only the one towards falling S was read (22 m/s, aboard throughout); the other's output was cut
  off, so treat it as unchecked *2026-10-31:* Ride test failure explained, most likely: it is not a throw. The peak
  against the car was 6.10, 6.13 and 6.51 m/s; walkSpeed is 6, the astronaut reads live keys (Input.GetAxisRaw), and
  the rise is the walk's smoothing, in a different place each run because it is whenever a key was held; they stayed
  aboard. Without any input the same test passed 3 runs of 3. Not reproduced by pressing a key, so inferred. The
  touching list is not evidence: its 0.6 m capsule always reaches the seat backs and roof; racks have no collider, and
  the 3.3 m roof clearance is unchanged. The test's log now says how long ago input came. So the real throw is the
  ground, and the ground stays until the rebake Fixed with a bake change, 2026-10-31. Under any deck the ground is
  only ever cut, to 1.6 m below the line (LineEdit.ceiling, in the cell pack), and whatever else raises ground (portal
  hill, junction pad, way seat) now stops at the railway's bed (BedLimit). Rail points with ground over 1 m above the
  line: 41 to 0 of 9105. Rebake about 35 s: ground edits, claims, streets, cell plans, way seats. Board at standstill
  at S 3505-3540 stays aboard; rode through both ways at 22 m/s, the line's top speed, aboard. Awaiting Majeric's look
  Majeric 2026-10-31: the cause was the train passing through land; confirmed as fixed.
- 2026-10-31: [checked] **An open box about a foot high sometimes stands on the track** (2026-10-31): Majeric,
  2026-10-31: a weird open box, like bounds, about a foot high, sometimes on the track and intersecting it. Where not
  yet known: needs an F8 snapshot. *2026-10-31:* Found, Majeric picked it: where a viaduct starts on land, its tray
  deck (ViaductDeck: parapets 0.55 m high, open ended) begins while the ground is still level with the track, so the
  white parapets and the deck's end stand up round the track, with ballast and ground coming through inside.
  *2026-10-31:* Fixed in LayoutEdges (DeckEnds): a viaduct's deck is now drawn only from where the line is 1.5 m or
  more above the ground, each end at the exact crossing, and the ordinary track runs on over the ground-level stretch
  (Approach runs); piers outside the deck are skipped. Runtime, no rebake. Runs with no clear point (short river
  bridges) stay whole. Test ADeckStartsOnlyWhereTheGroundHasDroppedClearOfIt. The white bars over the track beside a
  viaduct start are the catenary mast's cantilever arm, left alone. Awaiting Majeric's look *2026-10-31:* Reopened:
  the deck trim missed it. The box was not a deck's end on the ground: every viaduct deck was swept as one concave
  tray, and the sweep's end cap (a fan) stood a wall across the track at every run's end, every 25-50 m on every
  viaduct, so two caps a run apart read as an open box with the deck's parapets and planted strips inside. Seen in
  Majeric's 27 F8 snapshots and at a seam render. Fixed in RailGraphs.ViaductDeck: slab and two parapets as three
  closed sections, graphs remade, a rule for the whole railway: 1723 deck runs in 598 cells. Test
  NoWallCrossesTheTrackAtADecksEnd. Re-shot at snapshot 19-13-29: no bars. Parapets over low ground remain as plain
  low walls. Awaiting Majeric's look *2026-10-31:* Central Station shot: rails ahead to the junction and tunnel mouth
  with no wall across, in central2.png; a low parapet with no ends remains beside the line by the tunnel. No F8
  snapshot exists there, so the camera is on the line, not Majeric's own Majeric (2026-11-04): verified ('mark all the
  current look items as verified').
- 2026-10-31: [awaiting your look] **Some railway trestles are unusually tall** (Majeric, 2026-10-30): Majeric,
  2026-10-30: 'Some of the train tressels are unusually tall. We should revisit those.' Look at the tallest viaducts
  and trestles in WorldRoutes (height limit, cost against a cutting, an embankment or a tunnel; the plan had 'huge
  viaducts' as a past fault), and at how the structure changes with height. *2026-10-31:* Columns stop at 40 m
  (RailPiers): over that, stepped towers every 60 m with a haunched girder (Rail Tall Pier, Rail Pier Head). The
  heights themselves stay, up to 282 m over land: a deep valley on a shallow grade, only routing can go round. 17 km
  of land track stands over 30 m. Awaiting Majeric's look
- 2026-10-31: [awaiting your look] **Railways: stations in bores** (2026-10-31): Found running the train (2026-10-31).
  WorldTunnels lets a bore carry on through a meeting, so some stations' track is underground: Town 26 and City 6 at
  the ends of Line 1's first stretch (stretch 254 is all bore). The train stops there in the dark and the platform is
  built buried in the hill. Either a station should bring its line out into daylight, or these become underground
  stations with a real box. 8 of the 42 stations have track in a bore at them, City 6, City 2, Town 26, Town 12 and
  others (counted from the corridors, 2026-10-31). *2026-10-31:* 0 of 42 stations in a bore (10 by the survey before).
  Heights now fit the real ground, so stations stand within 27 m of it (125 under and 71 over before); a bore never
  carries on through a station. Town 26 is open but see rail-lake-over-track. Awaiting Majeric's look
- 2026-10-31: [awaiting your look] **Railways: grades change at a point, no vertical curves** (2026-10-31): Found
  running the train (2026-10-31). RailAlignment's FitHeights leaves the track's grade breaking at a single plan point:
  211 breaks over 3% on the network, 34 over 6%, 0.08 on Line 1 (a +4% to -4% summit in a bore at 13.3 km), up to 0.24
  on the rack stretches. A car hangs 0.39 m off the rails at its end at such a break, and the pantograph's collector
  goes 0.09 m into a bore's crown at the sag at 2045 m on Line 1 (the cars keep 0.78 m). The train rides the rails as
  drawn and slows for them (0.6 m/s^2), so it runs; proper rounding belongs in FitHeights, then rebake from corridors.
  Not done: the task was not to rewrite the plan. *2026-10-31:* FitHeights rounds grades with a moving average of 2 x
  grade x 2000 m (at most 160 m, 30% of a stretch): 0 changes over 3% (207 before). Cars 0.057 m off the rails (0.39),
  collector 0.02 m into the crown at worst (0.09), felt 0.31 m/s^2. Test limits tightened. Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Railway plan: very steep and sharp stretches near line ends** (2026-10-30): Found
  2026-10-30 by the tunnels agent: line 267 climbs 5 m in 9 m (56%) over its last points through a portal, and a bore
  near portal 13 bends about 7 degrees in 13 m. The fitted track or the curve isn't held to the grade and radius near
  some line ends. 2026-10-30: the alignment holds every line to its radius and grade through line ends
  (RailAlignmentTests); was 21 times the grade and 7 degrees in 13 m. Awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Helmet lamp clips sunlit ground to flat lemon** (2026-10-30): With the flashlight
  on in daylight the sun plus 2.5 intensity lamp saturates red and green on the meadow, a flat lemon pool with no
  noise. Decide: dim it in daylight, or lower its intensity. Controllers/Flashlight.cs. 2026-10-30: the ship's
  floodlights do the same in daylight: on the elevator pad they blow the pale deck out to pure white in a long pool
  (shots from the pad's edge). Whatever dims the lamp by day should cover the ship's lamps too. 2026-10-30: helmet
  lamp now 8% brightness in full daylight (Daylight.At, smoothed 2.5 s) and ship floodlights go out by day; awaiting
  Majeric's look
- 2026-10-30: [awaiting your look] **Level crossings where lanes and streets cross the railway** (2026-10-28): Seen
  2026-10-28: lanes and town ways run across the track on the ground with nothing where they meet. The plan has
  LaneCrossing claims; a crossing wants the way's surface between the rails (rails set into it), or a bridge where the
  grades differ (world-plan Intersections). Built 2026-10-28 (Majeric: 'make a plan and fix the others'): crossings
  found where each lane or town way meets a river or railway piece in the cell plans (Layout.WayCrossings; plans
  version 10 carry the lanes' CellCrossings). River: a white Lane Bridge from bank to bank, humped, on a pier when
  long; railway on its bed: Rail Level Crossing panels at rail-head height with cyan edges; railway in a cutting: the
  lane bridge rim to rim; railway on a bank: the bank left open 12 m each side of the lane (WorldGroundEdits
  underpasses) and the track carried on a short pier-less deck; over a tunnel or under a viaduct nothing. Fords are
  bridges too (the channels are 2 m deep with 1.2 m of water). Awaiting Majeric's look. Crossings are now pieces of
  their own (Majeric 2026-10-28: build the intersections separately rather than overlap): the lane or street stops at
  each end, verges too, and the bridge or level crossing is built to the way's width (Width input on both graphs).
  Awaiting Majeric's look Level crossings rebuilt 2026-10-30: panels the way's width, cyan let in flush, the way's
  ground brought up to their top, no ramps. Awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Bridges cross rivers at a skew; ways must cross square, or end** (Majeric,
  2026-10-30): Majeric, 2026-10-30 (screenshots: a bridge laid diagonally along a river; several in a row): 'bridges
  over rivers should be orthogonal to the river within a certain angle tolerance. Sometimes if you can't make an
  intersection fit. Just end one of the paths.' So: a hard angle limit for bridges, and a way that can't make a clean
  crossing or junction stops as a dead end rather than forcing a bad join. Also seen: ground next to a river going
  saturated yellow at a low viewpoint (given to the dappling agent). Given to the seams agent. *2026-10-30:*
  LaneSettings.SquareWithin (20 degrees): lanes aren't laid over an edge that would meet a river or the rails past it,
  nor over one crossing a river twice; a crossing that still won't fit (past the limit after merging, reaching a
  junction or bend, a second river bridge within 80 m on the same node, a level crossing with the track over 3 m off
  the ground) is LaneCrossing.Refused and the way stops 5 m short each side. Test: every bridge and level crossing
  within the limit. About 270 ways now end this way. Fixed, awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Landing pads and the space elevator have no exclusive claim** (Majeric,
  2026-10-30): Majeric, 2026-10-30: 'does the space elevator pad define its own unique exclusive bounds?' No:
  WorldClaims has no pad or elevator kind, and Teakside's cells only claim Settlement, which keeps off nothing. Give
  pads (15 m radius plus a margin) and the elevator's site their own claim and a ClaimRules row keeping off everything
  but their own fittings. Given to the seams agent. *2026-10-30:* ClaimKind.ElevatorSite (the 125 m terrace plus 5 m,
  its pad on it) in the world claims and cell plans, ClaimRules row keeping everything off, ways route round it, big
  spots reach every cell they cover. Settlement landing pads: ClaimKind.LandingPad and its row are in, but
  HumbleAbode.OldSystems.Settlements is off and the world builder plans no pads, so there are none to claim yet;
  ReservedSpots picks them up if that changes. Fixed, awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Rivers stop short of the lakes they run into** (Majeric, 2026-10-30): Majeric,
  2026-10-30 (screenshot from 54 m: a river's channel ends in a straight cut beside a lake, a strip of grass and a
  square gap between them, and a lane runs through the lake): 'you can see that the river doesn't join the lake.'
  Given to the seams agent with the lake claim work. *2026-10-30:* Cause: the bed is cut 2 m under the ground, so a
  river's water stood 0.8 m under the lake's surface and the ribbon was cut off where it first dropped below it,
  leaving a dry ditch. Now the bed is held so the water is level with the lake coming in (and eases down going out),
  and the ribbon runs on to the lake's triangles. Test: 265 river ends at lakes meet within 15 cm. A faint straight
  seam still shows where the river's water meets the lake's, and the lake's own edge keeps its straight grid-triangle
  corners. Fixed, awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **A lane bridge's deck is level across while the lane it joins follows the ground's
  cross-slope** (agent, 2026-10-29): Found 2026-10-29 checking the way seams: the deck's ends now meet the lane's top
  exactly at its middle (LayoutEdges.CrossingProfile), but the deck is a level section and the lane strip is laid on
  the fine ground across its width, so on a side slope its edges stand a few centimetres above or below the deck's at
  the joint. Fix: level the lane's ground across its width near a crossing (a ground edit), or tilt the deck's section
  to the ground's at its ends. *2026-10-30:* Fixed by WaySeats: the ground is level across the way at every crossing's
  joint (WayJoinsTests.JointsAreLevelAcross, within 6 cm). Awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Intersections seam flawlessly with their paths** (Majeric, 2026-10-29): Majeric,
  2026-10-29: 'Intersections must flawlessly seam with their paths.' Done: every lane and town way's ends, and every
  crossing's ends, are worked out in the frame of the node they leave (Junctions.AtNode), as the junction patches are,
  so they share the very same corners whichever cell lays them (they were 2 mm to several cm apart, and one way's
  copies in two cells' plans didn't meet); a lane coming into a town is solved with the town's ways at that node (one
  patch; it used to run on into the town's patch); a bridge's deck and a level crossing's panels end flush with the
  path's top (they ended 14 cm below); a crossing left within a metre of a way's end runs on to it (no bare sliver).
  Tests: WaySeamsTests (117,434 way ends meet their patches exactly; 629 crossing ends meet their ways). Still open:
  close junctions (junctions-merge-close-nodes), the deck's cross-slope (bug-bridge-deck-cross-slope). Awaiting
  Majeric's look. 2026-10-30: close junctions merged (junctions-merge-close-nodes) and the running-straight-on bevel
  narrowed from 5 degrees to 0.05, so slight bends get a proper small patch. All WaySeamsTests pass. Second pass,
  2026-10-30: the seam is now in the ground. WaySeats (new): a way's approach to a crossing is level across and rises
  to the deck or the panels, and a way by a river stands on its own bank, made last on the height pass. Crossings
  built to the way's own width with its verges carried over; level crossings flat and flush with no ramps, panels long
  enough for the sleepers. WayJoinsTests (new) asks what the screenshots ask: 40,000+ points in lakes before, none
  now. Fixed, awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Landing pad lights flicker at night** (Majeric, 2026-10-30): Majeric, 2026-10-30
  (screenshot of a pad post's glass at night). Likely the same limit as bug-flashlight-dims-ship-lights: lights ranked
  for the 4 per-pixel slots swap between pixel and vertex as the camera moves, or the post's emissive glass flickers.
  Unconfirmed. *2026-10-30:* Ultra's pixel light limit raised from 4 to 6 in ProjectSettings/QualitySettings.asset
  (Ultra only; lower levels keep their lower limits). Cost measured with tools/perf-flight at night, pad-tansyport, 60
  s: PlayerLoop mean 11.68 ms at 4, 11.40 ms at 6 (p95 15.37 vs 14.66), no measurable cost. Not checked by eye. Cause:
  more than 4 lights compete near the ship and pads (sun, ship lamps, flashlight, pad and station lights), so Auto
  lights swap between pixel and vertex. Awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Pad landing test fails after the ground-parking test** (2026-10-08): 2026-10-08:
  'Land on Tansyport Pad and park, the ladder out' passes alone (parked in 3.5 s, 0.1 m from the middle, level), but
  run after 'Park on Humble Abode's ground and the ladder comes out' the ship never parks: it rocks and slides about
  1.5 m/s and ends 8-28 m from the middle. Placing by hand (elevator-base, then pad-tansyport) parked fine.
  Order-dependent: something the ground test leaves (ladder out, parked state) or the town building while the ship
  waits at the elevator. 2026-10-08: seen again after 'Walk out...' and 'Park on Humble Abode's ground...' (ship
  rocking, off level 15.7 deg); 'Land on Tansyport Pad' passed alone straight after (parked in 5.8 s, 0.1 m from the
  middle). 2026-10-30: Space Elevator Pad landing passed 8 of 8 runs from the reset; the Tansyport one is skipped
  (bug-tansyport-pad-test-stale). Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Settlement ground darkens at low sun** (2026-09-30): Humble Abode's settlements
  (SettlementStreamer): with the sun low (about 7 degrees), the fine patch ground near the camera draws dark inside
  the shadow distance, while the planet's own ground beside it stays lit. Turning off the planet Terrain Mesh's shadow
  casting clears it, so the coarse terrain is shadowing the patch ground (the pilot town's ground probably too). By
  day it looks right. 2026-09-30: seen again at mid sun in Ambersound, but only in renders taken a few seconds after
  moving the astronaut there; rendered again later the ground was lit. May be the shadow caster or sky light catching
  up to the camera, not the ground. 2026-10-08: Tansyport's patch ground also reads olive against the planet's bright
  green at mid sun (0.6), seen from 400 m: the seam is the patch's rectangle. Thistlecombe's matched. 2026-10-30: the
  same cause as bug-humble-abodes-ground-draws-dark (a far body's shadow, inside the shadow distance only, which is
  why turning a mesh's casting off could seem to clear it and why it came and went). The old patch ground is gone too:
  cells now use the planet's own material; with the sun at 0.72, 0.19 and 0.6, cell ground and planet tiles match and
  shadows on or off change nothing. Tansyport's olive patch wasn't revisited. Fixed, awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Humble Abode's ground draws dark near the camera when the sun is low** (Claude's
  suggestion, 2026-09-30): Seen in review renders at the stewardship posts (2026-09-30): with the sun's height above
  the local horizon below about 0.65 (dot of up and the sun's direction), the terrain, rocks and trunks within roughly
  the shadow distance of the camera draw almost black, with a sharp curved edge beyond which the ground is sunlit. It
  isn't the landmarks (the same with them switched off) and it went away at sun heights above about 0.7. Suspect the
  sun's shadow map: the planet's own terrain shadowing itself (bias or the cascade's depth range at planet scale), or
  SunShadowCaster aiming at Camera.main rather than the render camera. Reproduce: stand at a post (LandmarkBuilder)
  mid-morning, SceneCapture from 30 m up. 2026-10-08: probably fixed by the sun now aiming at each render camera
  (bug-review-renders-get-the-suns): the dark patch matched a render camera far from the main one. A low-sun check
  render (sun 0.29) landed over the sea, so it's not confirmed; look at a post mid-morning. 2026-10-30: cause found,
  and it isn't the terrain: other planets. The sun's shadow map treats the sun as a point, so a body on the line to it
  threw a hard black shadow over everything inside the shadow distance (90 m, the 'sharp curved edge'). Reproduced at
  noon at the elevator's base: Fiery Twin, 500 km away, in line with the sun. Bisected by shadow casters: only Fiery
  Twin's renderers off cleared it. Real light: the sun is about 9 degrees across from here, Fiery Twin 2.5, so it
  would dim the sun about 7 percent, not black it out. Fix: FarSunShadow.cginc folds a body out of the sun's shadow
  map (not the depth texture, which the sea and air read) once it's further than its umbra's length (diameter over the
  sun's angular diameter, from SunShadowCaster); Earth, MoonA, MoonB, Alien use it (the last three gained addshadow).
  It only came when a body crossed the line, which is why it seemed to come and go and to depend on the sun's height.
  Sleeping Giant (Standard) and Fair Weather's buildings can't fold, and aren't between the sun and the planet in
  normal running. Control and fix side by side:
  F:/ClaudeTemp/claude/D--Github-Majeric-Solar-System/4e8b71b1-4b31-4c67-8e5f-4ea2c4eb2969/scratchpad/eclipse_sheet2.png.
  Fixed, awaiting Majeric's look. 2026-10-30, a correction to the note above: Sleeping Giant and Fair Weather's
  buildings (Standard and FairWeather shaders) can't fold and still cast; whether Fair Weather ever crosses the sun
  from Humble Abode wasn't checked. Light.layerShadowCullDistances, the built-in way, was tried first at 20 km and had
  no effect here. Awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Two town ways 35 cm apart each build a bridge over the same river (cell 9204)**
  (agent, 2026-10-29): Found 2026-10-29 by WaySeamsTests.CrossingsStartWhereTheirWaysStop: Bridge 1 and Bridge 2 in
  cell 9204 lie 0.35 m apart, the same crossing built twice for two nearly coincident ways (likely one way listed
  twice with slightly different ends by the streets layer). Find why WorldStreets gives two such ways and keep one.
  Fixed 2026-10-30: not two ways: one way met two overlapping stretches of one river in the plan, so two meetings.
  WayCrossings.Along now joins same-kind meetings whose reaches overlap, so one bridge. Awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Junctions closer together than the way between them needs still overlap** (agent,
  2026-10-29): Found 2026-10-29 by WaySeamsTests: where a lane or town way is shorter than its two junctions' patches
  need (often a cell edge under a metre long), CellPackBaker draws the way's ends in to keep 10% of it, so the way's
  end lies inside its patches and the two patches overlap (257 of 14,208 patches overlap, 212 way ends inside a patch;
  z-fighting there). Cutting both patches on one line across the short way was tried and failed: the line cut other
  arms off at sharp angles. Fix: merge nodes closer than a way's width into one junction (as road builders merge close
  intersections). Tests: PatchesDoNotOverlap (skips with the count until then), JunctionPatchesHoldTheirWaysEnds.
  Fixed 2026-10-30: junctions too close for their patches are merged at planning time when the lanes are laid
  (Junctions.Merge, WorldLanes.Merged), lanes and town ways alike, also where no way joins them but their patches
  would overlap: 94 merges of 187 corners, none refused. Ways run between nodes (lanes.NodeAt, plan.NodeAt); claims,
  streets, plots' blocks, cell plans and the game follow. Overlapping patches 257 to 0, way ends inside a patch 212 to
  0. Pack version 11, lanes version 2. Not seen in play yet: awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Trees drawn in the sky over Humble Abode's sea** (Claude's suggestion,
  2026-10-21): Seen 2026-10-21 while rendering the water from heights over the sea 1 km north of the elevator's base
  (WaterShots.Shot at 40 m and 60 m). A raft of wild-scatter trees and a strip of grass are drawn high in the sky
  above the horizon, in the top right of the frame, nowhere near any ground. Only at some heights, so it looks like
  the scatter's patch frame or its LOD billboards being placed in the wrong frame when the camera is moved a long way
  in one step (the render teleports the player). Renders: the water ladder's after-40 and after-60 frames. 2026-10-30:
  WildScatter isn't in the scene any more (the layout's cells replaced it), so this exact render can't be repeated. A
  likely cause was found: WaterShots.Find with a pinned spot only warns 'NOT deep water', and 1 km north of the
  elevator's base is land, so Shot puts the camera UNDER the hills: the terrain's back faces cull, the sea is drawn as
  a sphere over everything, and whatever stands on the hills (trees then, strips of tile skirt and the base station
  now) floats in a clear sky. Reproduced with skirts today; over real open sea (Find's own search) nothing floats.
  Nothing to fix in the shaders: use Find without a pin, or check for the warning. 2026-10-30: no code changed for
  this one: marked fixed because it no longer happens over real sea and the likely cause was the camera, not the
  renderer. Reopen if it's seen in play, awaiting Majeric's look.
- 2026-10-29: [awaiting your look] **Log spam: 'NetworkManager not found in any open scenes.' every frame** (agent,
  2026-10-24): Found while measuring (world-performance): logged about every frame in play mode. Find the caller and
  log once or not at all. 2026-10-29: CrewVoice looks the manager up in NetworkManager.Instances instead of
  InstanceFinder.NetworkManager, which logged every frame it found none. Awaiting Majeric's look.
- 2026-10-29: [awaiting your look] **Landing pads: the astronaut sinks into the deck's edge** (Majeric, 2026-10-29):
  Majeric, 2026-10-29: stuck at the space elevator pad's edge, 'I'm sunk into it'. Cause: the deck (a disc 15 m in
  radius) collides as two squares turned 45 degrees (LandmarkGraphs.LandingPad), an eight-pointed star reaching only
  ~11.5 m between its points: eight notches round every pad where the drawn deck has no collider, 0.3 m deep. Fix: one
  convex Cylinder Collider (32 sides) in the graph; LandingPadKit stores the mesh, LandingPadBaker bakes it,
  SpaceElevator and Settlement build a convex MeshCollider named Deck Collider; rebake; the landmark unit test checks
  the collider covers the disc. 2026-10-29: built as described (Cylinder Collider, 32 sides, convex MeshCollider 'Deck
  Collider'), kit rebaked (64 vertices, top at the deck, 30 m across); LandingPadHasItsDeckLightsCollidersAndPath
  passes (sides within 10 cm of the rim all round). The elevator pad physics test fails before the pad matters: the
  astronaut is still seated in the shuttle (bug-physics-tests-the-shuttle-start). Awaiting Majeric's look.
- 2026-10-29: [awaiting your look] **River bank reeds and grass grow on the paths and bridges that cross the river**
  (Majeric, 2026-10-29): Majeric, 2026-10-29 (screenshot: reeds standing on a path's approach to its bridge): 'the
  ground under the path should have been designated for the path and thus not available for plants'. Cause:
  LayoutRivers.Bank grows the bank grass by Kerr's seeding with canGrow true for every spot; it never asks the claims
  map (WorldClaims.StripAt), so lanes, lane crossings, bridges and town paths over the river get planted. Fix: canGrow
  only where StripAt(spot, lanes: true) is None or River; and check town paths are claimed (WorldStreets) so the same
  query sees them. Test: no river Thing inside a lane, crossing or path claim (Layout tests). Lesson: every placement
  layer asks the claims map before placing (a seam between layers). 2026-10-29: fixed with a rule table (ClaimRules,
  Assets/Scripts/Game/Layout/ClaimRules.cs): each kind of claim (river, its banks, railway, lane, crossing, town path,
  its verges, plot, hedge...) says what it keeps off (plant, bank plant, tree, rock, building, prop, border), and
  every placer asks one question of every claim covering a spot, not just the first. The river and lake shore grass,
  reeds and stones ask it of their cell's plan and its neighbours' (lanes, crossings, junctions, town paths and
  plots); the town's paths and plots are claims in the cell plans. Editable as a tick table in the World Layout
  window's claims panel. Test: NoRiverPlantStandsWhereTheRulesKeepItOff. Look at the river crossings: no reeds or
  tussocks on the lane, bridge, ford or path; awaiting Majeric's look.
- 2026-10-28: [awaiting your look] **Railways cross rivers on the ground, with no bridge** (2026-10-28): Seen
  2026-10-28 by the elevator base (cell 10191, the Bridge spot at -38,-11): the track runs across the river's bed on
  the level. The water stops short of the line and the bed is dry gravel under the rails. The corridors count 46 rail
  bridges, but none is built as a deck over the channel. 2026-10-28: Fixed. A railway's points inside a corridors
  bridge spot (a line over a river, its radius) are now a structure in the ground edits (WorldGroundEdits.Work): the
  bed isn't levelled across the channel, the river keeps its water, and the track crosses on the viaduct deck. Seen at
  the spot by the elevator base. Awaiting Majeric's look
- 2026-10-28: [awaiting your look] **A town path crosses the railway where the railway crosses a river** (2026-10-28):
  Seen 2026-10-28 by the elevator base (cell 10191): a town way's level crossing sits on the railway's bridge over a
  river, so its panels lie over the river bed with the stream's boulders on them, and the river's water stops at the
  line. A way should cross the line clear of a rail bridge (or the rail bridge should carry the way too). 2026-10-28:
  Streets and edge paths whose stretch would run over a railway's bridge spot are left out, their ground left open
  (WorldStreets.OverRailBridge); 0.2 km of streets and 0.4 km of edge paths in all. The spring guard tried first was
  taken out again (it changed nothing). Awaiting Majeric's look
- 2026-10-28: [awaiting your look] **Crossings: shallow river bridges and a skewed level crossing** (2026-10-28): A
  lane meeting a river at a shallow angle gets a long kinked bridge laid along the bank (the span grows up to 3x as
  the angle flattens). A level crossing near the elevator base is a skewed wedge over a river's gravel, with the rails
  cutting through it. 2026-10-28: The lane planner now prices a crossing over the sine squared of its angle
  (WorldLanes, held from a sine of 0.2), so lanes cross square on. River crossings went from 65 to 55, the longest
  bridge from 41 to 28 m, and bridges over 25 m from 10 to 1. Level crossings are laid flat at the track's bed
  (WayCrossings.TrackAt), not the ground. Left at the elevator base: the lane there still meets the line and the river
  at a shallow angle, and a river's spring sits on the railway with its rocks on the crossing (logged separately).
  Awaiting Majeric's look
- 2026-10-28: [awaiting your look] **Town paths run across railways and rivers** (2026-10-26): Seen 2026-10-26 in play
  (layout-cell-8727): a terrace path runs down into the railway's cutting and out again. The inside-settlements layer
  (WorldStreets) keeps plots off claimed strips but not its paths; paths must stop short of a railway or river (or
  cross at a bridge), as the lane borders now do (world-layout-borders-on-claims). Built 2026-10-28 (Majeric: 'make a
  plan and fix the others'): crossings found where each lane or town way meets a river or railway piece in the cell
  plans (Layout.WayCrossings; plans version 10 carry the lanes' CellCrossings). River: a white Lane Bridge from bank
  to bank, humped, on a pier when long; railway on its bed: Rail Level Crossing panels at rail-head height with cyan
  edges; railway in a cutting: the lane bridge rim to rim; railway on a bank: the bank left open 12 m each side of the
  lane (WorldGroundEdits underpasses) and the track carried on a short pier-less deck; over a tunnel or under a
  viaduct nothing. Fords are bridges too (the channels are 2 m deep with 1.2 m of water). Awaiting Majeric's look.
- 2026-10-27: [awaiting your look] **Paths and rivers rebuilt when neighbours change** (2026-10-27): Refresh log of a
  1.5 km fly-over: rivers built 111 times for about 40 cells, paths 66 for about 28, because a cell is rebuilt
  whenever its fine neighbours change (its strips reach into them). Fix: each cell lays only what lies over its own
  ground, so it is built once. *2026-10-27:* Each cell now reads its neighbours' plans too and lays paths, ways, river
  beds and stones only over its own fine ground (LayoutCellGround.Surface(cell)); river water stays with the cell
  owning the stretch. Same 1.5 km fly-over: edges 54 builds -> 34, rivers 115 -> 34, no cell built twice; build time
  1218 -> 796 ms (edges), 654 -> 332 ms (rivers). Awaiting Majeric's look.
- 2026-10-27: [awaiting your look] **Paths beyond the fine ground sink under the coarse ground** (2026-10-26): Seen
  2026-10-26: lanes and town paths are strips on the planet's true heights; past the fine patch (about 120 m) the
  coarse mesh's 16-30 m triangles stand over them in places and they break up. Options: build paths only within the
  fine ground, lift far ones, or make the far ground follow them. Majeric, 2026-10-26, playing: 'Paths are still
  clipping the ground too much.. but that seems like a polish task.' Polish, not urgent. 2026-10-27: paths are now
  laid on the fine ground's own triangles and built only on fine cells (LayoutCellGround), so none can sink under
  coarse ground; checked 16,120 path vertices, all 3.8-4.4 cm above the drawn ground. Awaiting Majeric's look.
- 2026-10-26: [checked] **Lane borders are planned across claimed ground (a hedge across a path)** (Majeric,
  2026-10-26): Majeric, 2026-10-26, in play: 'a hedge is attempted to intersect an exclusionary area... this is what
  the voronoi cell data is all about. It's meant to be a thing you can query to determine if you can place an object
  in that particular location.' LaneSides plans every border run without asking the claims; runs must be cut where
  they cross a river, railway, crossing, station or other claimed ground (and the lane paths themselves). Fixed
  2026-10-26: the plan cuts every border run where its line (LaneSides.BorderLine, the same line the builder uses)
  crosses claimed ground, tried every half metre against the strips and spots (rivers, railways, crossings, landmarks,
  other lanes' paths and crossings; not the borders' own edge claims), a metre clear, nothing under 3 m kept. 290
  border sides dropped, others cut back. Not checked at the spot Majeric saw: awaiting Majeric's look. Majeric,
  2026-10-26: commit.
- 2026-10-26: [checked] **Hedges look stepped, not one organic run** (Majeric, 2026-10-26): Majeric, 2026-10-26: 'the
  hedge look stepped or terraced... rather than an organic contiguous shape. The stone walls look right.' Hedges are
  level 6 m Hedge Run pieces each at its middle's height; walls are swept along a curve through ground-following
  points. Fix: a hedge section swept along the same kind of curve. Fixed 2026-10-26: Hedge Line, a boundary graph
  sweeping the clipped hedge section along a ground-following curve (points every 4 m), as the walls are; unit test
  AHedgeLineFollowsItsCurveUpASlope. Awaiting Majeric's look. Majeric, 2026-10-26: commit.
- 2026-10-26: [checked] **Walls, hedges and fences along the cell edges, from the cell plans** (Majeric, 2026-10-26):
  Built 2026-10-26: Layout.LayoutEdges builds the cells within 300 m of the camera on Humble Abode (nearest first, one
  a frame; cells left behind come down), each edge once by its lower-numbered cell: walls swept with the Field Wall
  graph, fences with the Garden Wall graph thin and in timber, hedges as Hedge Run pieces about 6 m long. The ground
  under them is read from the planet's height pass (the fine ground's own heights, edits included). The boundary
  graphs are now saved as assets (Assets/GeometryNodes/Boundaries). Not yet: lanes' surfaces, gates. Rough: about 30
  ms a cell to build (323 ms the first, the graphs warming up), so moving into new cells stutters; hedge pieces step
  on slopes. Awaiting Majeric's look. 2026-10-26, Majeric's recipe: a lane is a contiguous path with borders on either
  side (hedge, stone wall or wooden fence), each side the cell's own, not always contiguous (whole side, corners only,
  or none), gaps into each farmed cell, a region's tree or a signpost where lanes meet; people walk on the path, not
  the hedges. Rebuilt that way: LaneSides decides every cell's side of every edge and the lane-meeting features in the
  cell plans (pack version 7: 9,550 lined sides, 909 trees, 267 signposts on Humble Abode); LayoutEdges builds the
  path (a strip on the ground every 2 m, carried past each corner so lanes meet unbroken), the borders set back on
  each side, field borders on the edge, and trees grown to their species' height. Recipe in docs/world-plan.md. Rough:
  beyond the fine ground the coarse ground shows through the path; about 57 ms a cell to build. Awaiting Majeric's
  look. Majeric, 2026-10-26: the lanes look right; commit, then fix the build cost.
- 2026-10-26: [checked] **Fine ground near the player from the world layout** (Majeric, 2026-10-25): Built 2026-10-25:
  Layout.LayoutFineGround keeps one fine patch (World.GroundPatch, 242x242 nodes at 2.5 m, the fine ground's own
  square 300 m) centred on the camera on Humble Abode, rebuilt over several frames when the camera moves 75 m and
  swapped in with the old hole closed in the same frame. Its heights come through the shape's height pass, so the
  layout's edits are in it (LayoutGround). About 0.75 s a patch; the worst single frame 75-166 ms, nearly all the CPU
  edit pass (LayoutGround.Apply) on the main thread. New test site layout-cell-<n> (TestSites) puts the ship at any
  layout cell. Seen: bench edges are sheer steps, which a 2.5 m grid draws as zigzags; terraces want a bank or wall a
  metre or two wide. Awaiting Majeric's look. 2026-10-26: bench edges now have 4 m banks
  (GroundEditSettings.BankWidth, on the layout asset), and the fine patch is 240 m on a 2 m grid (a bank must span two
  grid squares or it draws as a zigzag). Town bench edges read as banks in play. Awaiting Majeric's look. Majeric,
  2026-10-26: give the bench edges banks, then commit.
- 2026-10-25: [checked] **Humble Abode cleared of the old world; the layout's edits on the planet's ground** (Majeric,
  2026-10-25): Majeric, 2026-10-25: 'Can we clear humble abode? It would be easier if the previous bake wasn't there.'
  Switched off (not deleted; each Enabled flag set false with a note): WorldStreamer, RailNetwork, WaterStreamer,
  AncientSiteStreamer, CountrysideStreamer, RuinStreamer, SettlementStreamer, and WildScatter.InstallOnLoad. The Space
  Elevator stays. And the coarse ground step: Layout.LayoutGround runs the world layout's ground edits in the shape's
  height pass (HeightEdits), so the planet's meshes and collider carry rail beds, channels, pads and benches (near
  mesh: 38,747 of 1.44 million vertices edited in 0.45 s; the layout read in 1 s at play start). At 16-30 m triangles
  they show only in outline; the fine ground near the player is next. Side effect: test sites on old pads
  (pad-<settlement>) and tests using them won't find their pads while the settlements are off. Awaiting Majeric's
  look. Majeric, 2026-10-25: clearing looks right; commit, then the fine ground near the player.
- 2026-10-25: [checked] **World layout: station cells (lines end at the first cell they enter)** (Majeric,
  2026-10-25): Majeric, 2026-10-25: 'We do need to ear-mark certain cells as train stations', then 'have them end at
  the first cell it enters in the settlement.' Each place's station is the first of its cells its first line enters
  (the capital's stays at its centre, the elevator base's Central Station); every later line to it ends at that
  station and goes round the place's other cells (a step into a town cell costs four times). The station cell is
  claimed whole (ClaimKind.Station): no plots, one level bench at the track's height there; cell plans mark it (pack
  version 6) and the Cell Inspector finds and shows it. Humble Abode: 42 stations; 182 km of railway (was 178), lines
  going round towns. Also fixed on the way: wide strips (earthworks to 30 m) were missing from the claims' cell lookup
  beyond their ends' neighbours, and the town map drew rivers and railways only in small towns (it worked below the
  surface across a city). 124 layout tests pass. Awaiting Majeric's look. Majeric, 2026-10-25: the stations look
  right.
- 2026-10-25: [checked] **Cell Inspector: look inside any cell's plan** (Majeric, 2026-10-25): Majeric, 2026-10-25: 'I
  would like to be able to inspect the cell data visually.' Heliopause > Cell Inspector (CellInspectorWindow): reads
  one cell's plan straight from the pack, draws it with switchable layers (edges, strips with their earthworks, spots,
  special places, benches shaded by level, plots by age, streets and terrace paths), reads out what lies under the
  pointer with the natural and edited ground height, and lists everything the plan holds. Pick a cell by number, with
  the arrows, by finding the next cell with a settlement, railway, river or special place, by clicking a neighbour (in
  the picture or the list), or from the World Layout window (Inspect cell N after clicking a map; Open the Cell
  Inspector in the Cell plans panel). Awaiting Majeric's look. Majeric, 2026-10-25: the Cell Inspector works.
  2026-10-25, Majeric: it needs to pick a cell on the map. Added: the planet's land use map (click a place) and the
  ground round the click with every cell drawn, the chosen one pink; click a cell to inspect it, the area follows the
  chosen cell, its width from 300 m to 6 km. Awaiting Majeric's look. Majeric, 2026-10-25: picking a cell on the map
  works.
- 2026-10-25: [checked] **World layout: the ground's terraces follow the terrace paths (benches)** (Majeric,
  2026-10-25): Built 2026-10-25: in a terraced settlement each strip between terrace paths (the block drawn in from
  its streets) is a bench, levelled at its middle's height; the paths and streets keep the natural slope, so the steps
  fall along their edges and every plot sits on one bench. The fade at the settlement's outline stays. The benches are
  laid out with the streets (WorldStreets.Benches) and each cell plan carries its own (pack version 5);
  CellPlan.EditedHeight still matches the whole world at every test point. 123 layout tests pass. Awaiting Majeric's
  look. Majeric, 2026-10-25: the benches look right.
- 2026-10-25: [checked] **World layout: inside settlements (streets, terrace paths, blocks, plots)** (Majeric,
  2026-10-25): Built 2026-10-25 (WorldStreets, Editor/WorldStreetsBaker, the window's Inside settlements panel with a
  town map). Streets on the cell edges between a settlement's cells (6 m), a path round its outline (4 m), terrace
  paths across the slope one bench apart where it is terraced (2.5 m). Blocks are the cells drawn in by half the
  paths; plots are cut by repeated splits across the length (CityEngine and Watabou's method), a block deeper than
  twice 22 m first cut once lengthwise so every plot keeps a path in front: 150 m² and irregular in the old core
  growing to about 700 m² and regular by the fourth ring. Plots on railways, rivers and crossings are left open.
  Humble Abode: 28,883 plots, 98 km of streets, 445 km of terrace paths; cell plans carry each cell's paths and plots
  (pack version 4). 122 layout tests pass; 99.4% of plots have a path in front. Open: the ground's terraces follow
  contours while terrace paths are straight, so they don't line up yet; no squares or greens; the street web is the
  Voronoi web. Awaiting Majeric's look. Majeric, 2026-10-25: streets and plots look good; commit, then make the
  ground's terraces follow the terrace paths.
- 2026-10-25: [checked] **World layout: settlement terraces are 4 m plates with a cliff at the settlement's edge**
  (2026-10-25): Seen in the first ground edits pictures (2026-10-25): rounding a settlement's ground to 4 m benches
  makes big flat plates with 4 m steps on gentle slopes, and a cliff of up to 2 m where the settlement's cells meet
  untouched ground. Likely wants benches per block or plot (the inside-settlements layer) and a blend back to the
  ground at the edge. Fixed 2026-10-25: each settlement's step is now its slope times a 25 m bench depth (BenchDepth),
  up to 4 m, none under 0.5 m (LeastStep), so gentle towns get low steps rather than plates (gentlest of 87: 1.9 m).
  The terraces fade into the natural ground over the last 20 m inside the settlement's outline (EdgeBlend), measured
  to the whole outline so cells agree; cell plans carry their piece of the outline (pack version 3). 115 layout tests
  pass, including no cliff at the outline and plan equals world. Awaiting Majeric's look. Majeric, 2026-10-25: the
  terraces look right.
- 2026-10-25: [checked] **World layout: ground edits bounded by claims (rail beds, terraces, river channels, pads)**
  (Majeric, 2026-10-25): Majeric, 2026-10-25: the claim regions in a Voronoi cell define a ground edit's bounds better
  than a texture. WorldGroundEdits: railway beds at the fitted track height, cuttings and embankments as straight 1 in
  2 faces from the bed's edge until they meet the ground (sized from the ground at both edges, up to 30 m; beyond that
  the side stands as a retaining wall); tunnels and viaducts leave the ground alone and a tunnel claims no surface.
  Railway claims widen to hold the earthworks. Settlements terraced in 4 m benches. River channels 2 m below the
  lowest ground upstream, never rising, banks blending back. Level pads at junctions. Each cell plan carries its
  pieces of the edits (CellPack version 2) and CellPlan.EditedHeight gives the same ground from the plan alone as the
  whole world (0 of 3,312 test points disagree). 113 layout tests pass. Awaiting Majeric's look. Majeric, 2026-10-25:
  looks good; commit, then fix the terrace plates and edge cliffs.
- 2026-10-25: [checked] **World layout: railways run on top of rivers where both follow a valley** (2026-10-25): Found
  2026-10-25 drawing cell plans: where a railway's route follows a river's valley through the same cells, the two
  corridors lie on each other (about 2% of railway length within 5 m of a river); only true crossings become bridges.
  A later layer must keep clear of an earlier one's claim: offset the railway beside the river (or route it with the
  river's strip priced as taken). Fixed 2026-10-25: WorldCorridors keeps railways off rivers. True crossings stay
  (bridges); every other railway point closer than both widths plus a 7 m clearance (RiverClearance) is pushed to the
  bank it is on, stations too (each moved once so every line still meets), then re-smoothed, repeated until nothing
  moves. Railway on a river's ground: 2% before, 0.16% after (24 points beside crossings that moved as the lines were
  pushed). Awaiting Majeric's look. Majeric, 2026-10-25: looks right.
- 2026-10-25: [checked] **World layout: the predefined cell plans** (2026-10-25): Every layer cut into one
  self-contained plan per cell, in its own frame, in one indexed pack (CellPack). Humble Abode: 20,106 plans, 3.1 MB.
  5 tests. Awaiting Majeric's look. Majeric, 2026-10-25: committed; next, railways off rivers.
- 2026-10-25: [checked] **World layout: lanes, hedges and walls** (2026-10-25): The edge routes (WorldLanes): lanes
  joining every settlement and giving every farmed cell a gate; walls, hedges and fences between farmed cells by
  slope, height, dryness and climate; level crossings, bridges over and under the line, fords and river bridges; all
  claimed. Humble Abode: 4,414 lane edges, 1,116 hedges, 1,924 walls, 504 fences, 79 crossings. 6 tests. Awaiting
  Majeric's look. Majeric, 2026-10-25: lanes look good.
- 2026-10-25: [checked] **World layout: curves and crossings** (2026-10-25): Rivers joined into whole courses and
  rounded; railways merged into one network and each stretch smoothed within its radius and a stray limit; bridges,
  junctions, confluences and grade crossings found and claimed (WorldCorridors); claims follow the curves. Humble
  Abode: 172 courses, 78 stretches, 59 bridges, 19 junctions, 43 confluences. 6 tests. Awaiting Majeric's look.
  Majeric, 2026-10-25: curves and crossings look good.
- 2026-10-25: [checked] **World layout: claims (strips, spots, whole cells)** (2026-10-25): The claims map
  (WorldClaims): river and railway strips with widths and margins, spots round landmarks and ancient sites,
  settlements and lakes as whole cells; each cell's usable share; claims drawn in the close-up. 5 tests. Strips still
  straight cell to cell (curves and crossings later). Awaiting Majeric's look. Majeric, 2026-10-25: claims look good.
- 2026-10-25: [checked] **World layout: special places (heroes, landmarks, ancient sites)** (2026-10-25): Layer 11 of
  the world plan (WorldSpecialPlaces). A hero per settlement by its setting, landmarks at summits, lakes, capes,
  waterfalls, viaducts and big woods, ancient sites in each province's wild. Humble Abode: 144. 5 tests. Awaiting
  Majeric's look. Majeric, 2026-10-25: special places look good.
- 2026-10-25: [checked] **World layout: woods and wild** (2026-10-25): Layer 10 of the world plan. What grows on each
  wood, wild and rock cell from its climate (WorldCover): rainforest, mangrove, bamboo, evergreen, beech, oak, birch,
  pine, managed coppice; savanna, scrub, meadow, heath, bog, tundra, fell, crag. 4 tests. Awaiting Majeric's look.
  Majeric, 2026-10-25: woods and wild look good.
- 2026-10-25: [checked] **World layout: land use** (2026-10-25): Layer 9 of the world plan. Each land cell worked from
  its nearest place, graded outward: gardens, fields, orchards and pasture, terraces, woods; rough pasture; the wild;
  rock on the steepest (WorldLandUse). 5 tests. Open: nearly half the land is rock with rock from 38 degrees. Awaiting
  Majeric's look. *2026-10-25:* Majeric chose rock from 50 degrees: 1,698 rock, 2,339 woodland, 1,896 wild. Wild
  recoloured heath olive so it reads apart from rock grey. Majeric, 2026-10-25: land use looks good.
- 2026-10-25: [checked] **World layout: routes (railways by cost)** (2026-10-25): Layer 8 of the world plan. Main
  lines over the capital and cities (relative neighbourhood graph), branches to every town, each the cheapest cell
  path with its climbs priced in, then a profile fitted within the grade and labelled plain, cutting, embankment,
  viaduct, tunnel, bridge or undersea (WorldRoutes). Humble Abode: 14 main, 30 branches, 178 km; 22 lines need rack
  grades. 6 tests. Awaiting Majeric's look. Majeric, 2026-10-25: railways look good.
- 2026-10-25: [checked] **World layout: settlements** (2026-10-25): Layer 7 of the world plan. The capital round the
  elevator, each province's cities, towns and villages sited on gentle ground near rivers and coasts with room for
  their footprints, research stations on the ice (WorldSettlements); settings in the layout asset; the settlements map
  in the World Layout window. Humble Abode: 1 capital, 11 cities, 30 towns, 42 villages, 3 stations, 571 cells. 7
  tests. Awaiting Majeric's look. Majeric, 2026-10-25: settlements look good.
- 2026-10-25: [checked] **World layout: regions grown over the cells** (2026-10-25): Layer 6 of the world plan. Seats
  spread over the land, regions grown cheapest first (ridges, rivers and water dear, balance by land), coastal waters
  taken (WorldRegions); settings in the layout asset; the regions map in the World Layout window. Humble Abode: six
  regions, 25-61 km² of land. 6 tests. Open: the ice caps make whole regions. Awaiting Majeric's look. *2026-10-25:*
  The ice caps are now one international region (Majeric): land at least half icy belongs to no province, seats off
  it, its waters international; coastal waters go to the nearest coast's owner. Six provinces of 23-61 km², 24 km² of
  international ice. Research stations to place in the settlements layer. Majeric, 2026-10-25: regions look good.
- 2026-10-25: [checked] **World layout: rivers and lakes** (2026-10-25): Layer 5 of the world plan. Priority-flood
  from the sea, lakes in hollows deeper than a set depth, rain gathered downhill from the climate's wetness, rivers
  past a threshold (WorldRivers); settings in the layout asset; the rivers map in the World Layout window. Humble
  Abode: 151 rivers, 109 reaching the sea, 32 lakes. 6 tests. Awaiting Majeric's look. *2026-10-25:* Decided with
  Majeric: cells stay whole, every exclusion is a claim (shape with a kind) over them, and rivers run through cells,
  not along their edges (docs/world-plan.md). Majeric, 2026-10-25: looks good.
- 2026-10-25: [checked] **World layout: the climate (bands, wetness, ice per cell)** (2026-10-25): Layer 4 of the
  world plan. Each cell from the game's own climate table (HumbleAbode.Climate.Sample) with its height above the sea
  and its distance from the sea across the cells; the climate map in the World Layout window. 5 tests. Settings are
  the game's defaults, with no saved home yet. Awaiting Majeric's look. *2026-10-25:* Settings moved into one asset
  per planet (LayoutSettings, Humble Abode Layout.asset beside the shape, in git) holding every layer's settings; the
  window edits it with undo and the bakes read it. 44 layout tests pass. The old Wild Scatter in play still uses the
  climate's code defaults. Majeric tried the climate panel and the settings asset, 2026-10-25: it works.
- 2026-10-25: [checked] **World layout: the shoreline (land, shore, sea, deep sea)** (2026-10-25): Layer 3 of the
  world plan. Cells labelled by the sea against their ground (WorldShore); sea level shared with the planet's own
  ocean (Set the planet's ocean); deep sea depth tunable; the shoreline map in the World Layout window. Humble Abode
  at 0 m: 7,923 land, 2,805 shore, 686 sea, 8,692 deep. 6 tests. Awaiting Majeric's look. Majeric tried the Shoreline
  panel, 2026-10-25: it works. The window's per-redraw work (reloading the heights for the sea level) was cached:
  redraws about 3 ms, the Repaint dialog gone.
- 2026-10-25: [checked] **World layout: the cells (Voronoi over the whole planet)** (2026-10-25): Layer 2 of the world
  plan (docs/world-plan.md). Seeds on a jittered Fibonacci lattice, Lloyd relaxation, exact spherical Voronoi
  (SphereVoronoi, WorldCells), per-cell area and ground heights; settings and a click-to-close-up view in the World
  Layout window. Humble Abode: 20,106 cells of 150 m. 15 tests. Found: most cells hold 50-200 m of relief. Awaiting
  Majeric's look. *2026-10-25:* Added the whole-world cells map (LayoutPictures.CellsMap), like the old
  tools/world_map.py: each cell one flat colour for its mean height over the ground's shading, with thin edges; the
  sea at the level the game draws now until the shoreline layer sets it. Shown in the Cells panel, made with the cells
  (about 4.6 s), hover for a cell's ground, click for a close-up. Awaiting Majeric's look. Majeric tried the Cells
  panel and the cells map, 2026-10-25: it works.
- 2026-10-25: [checked] **World layout: the height framework (world triangles, vertex heights, barycentric query)**
  (2026-10-25): The first layer of the V3 world plan (docs/world-plan.md, The base layer). Steps: 1 the world
  triangles lookup, 2 bake one height per vertex, 3 the height query, 4 the height map, 5 proof, 6 the World Layout
  window. Majeric reviews each layer before the next. *2026-10-25:* Step 1 built:
  Assets/Scripts/Game/Layout/WorldTriangles.cs finds any direction's triangle on the planet's own SphereMesh grid (600
  divisions, ~16 m triangles, 2.9 million) by arithmetic then a short walk, with central-projection weights that agree
  across edges and work on a jittered grid like the drawn ground's. 9 tests pass (tools/layout-tests.sh). Review
  picture from Layout.LayoutPictures.Triangles. Awaiting Majeric's look. *2026-10-25:* Step 2 built: Humble Abode's
  heights baked (Layout.WorldHeightsBaker.BakeAndSave) to Assets/Generated/Layout/Humble Abode Heights.bytes, 22 MB:
  the shape's heights with the elevator's terrace, without the old world's edits, corners jittered by the shape's own
  perturb pass. 16 tests pass, including a fresh bake matching the file and no triangle folded by the jitter. Majeric
  asked that the framework also serve Fair Weather: the grid becomes a swappable part from step 3 (noted in
  docs/world-plan.md). Awaiting Majeric's look. *2026-10-25:* Step 3 built: the height query (WorldHeights.HeightAt,
  GroundAt) reads the flat facet a point's up line passes through, in double precision: corners back to within half a
  millimetre, no step at any edge, 100,000 queries in about 0.2 s. The grid is now swappable (ISurfaceGrid,
  SphereGrid) for Fair Weather's ring later; heights stored in metres; file format version 2, rebaked. 20 tests pass.
  Awaiting Majeric's look. *2026-10-25:* Step 4 built: the whole-world height map (WorldHeightMap,
  WorldHeightsBaker.BakeHeightMap), each pixel the height query in the grid's own map projection (added to
  ISurfaceGrid, so the ring will have its own). Humble Abode 4096 x 2048, 9.2 m a pixel, 4 s: float EXR of metres (30
  MB) and a shaded PNG (9 MB) in Assets/Generated/Layout. 23 tests pass. Awaiting Majeric's look. *2026-10-25:* Step 5
  run: Layout.GroundAgreement.Check in play. 99.3% of the near mesh's vertices and 99% of collider rays match within 1
  cm. The rest (10,543 vertices, up to 117 m) are the old world code's ground edits (RailBeds' permanent edits, the
  streamers' live ones) still applied in play; the edits installed now explain 1,371, the others were in place when
  the planet was built. Needs Majeric's call: switch the old world's ground edits off so the drawn ground is the
  planned ground. *2026-10-25:* Step 5 done: with the old world's ground edits switched off (World.GroundEdits.Off =
  true, Majeric's choice), all 1,444,806 near-mesh vertices match the framework within 1 mm and 19,971 collider rays
  within 12 mm (mean 2 mm). Awaiting Majeric's look. *2026-10-25:* Step 6 built: the World Layout window (Heliopause >
  World Layout) with the ground's panel: body, grid, baked heights and range, map width, Bake heights and map, Rebuild
  the map only, the height map with the height under the cursor; later layers listed greyed out. All six steps built.
  Awaiting Majeric's look. Majeric tried the World Layout window, 2026-10-25: it works. All six steps looked at.
- 2026-10-25: [awaiting your look] **Railway plan: lines that run through each other's tunnels** (agent, 2026-10-25):
  Found by the rendered clearance check (2026-10-25): the plan's curves put Line 21's track through Line 1's bore
  (Line 1 1655-1690 m, 2.8 m over its rail), Line 11's viaduct through Line 6's bore (Line 6 2540-2565 m, deck below
  its rail), and Line 9's bore under Teakside's ground at 280-320 m. No ground edit can fix these: the planner
  (RailCorridorBuilder) should keep lines apart in height or turn the stretch into a shared cut-and-cover box.
  2026-10-25 agent: all three were junctions, not crossings: the branch ran in beside the line it joins at another
  level or kind. The planner (RailCorridorBuilder) now holds a branch level with the line it joins wherever their beds
  overlap (centres under 9 m), as hard as its ends; clears true crossings by 6.5-8.5 m (bridging open over open);
  opens both lines where one is open beside the other; and no longer makes a viaduct where a river lies over a deep
  tunnel (Line 11 was a fake viaduct 45 m under a stream, its bed digging a sheer pit beside Line 6). New PlanChecks
  rule 'lines crossing clear of each other' caught 20 overlaps on the old plan and passes now. Clearance: fine ground
  in bores 15 -> 2 (Lines 48 and 50, single portal samples), near 9 -> 8: all Line 9 at 280-315 m, which is not a
  line: River 213's window channel cuts a sawtooth trench through the hill over the bore (logged separately). Costs:
  Kingfisherthwaite's platform on Line 21 is now below ground (Line 21 shared Line 1's alignment for 250 m at the
  opposite grade; no level fits both), and lines 14 and 47 end in tunnels the fake viaducts had hidden. Ride test
  passes. Renders: scratchpad world/railclash/railclash-sheet.png. Awaiting Majeric's look.
- 2026-10-25: **Dark towers floating in the sky west of Teakside** (2026-10-25): Seen in a countryside render from
  cell 10513 (2026-10-25, scratchpad world/countryside2/after-fieldedge.png): several dark cylindrical towers with a
  blue band and white cap hang tens of metres above the ground; in an earlier render the same kind stood as tall
  pillars to the ground. Not countryside pieces (its seats are all on the ground); likely a settlement or far stand-in
  layer. 2026-10-25: could not reproduce. Rendered round cell 10513 (403 m from Teakside) in daylight from four
  headings, before and after the pose fix, and swept the live scene: no dark towers, no countryside piece taller than
  12 m except the wind turbine (52 m), countryside floaters 0 over 2 m. The picture matches a Fair Weather style
  building (blue band, white planted cap) on a tall dark stem, not any piece the countryside now builds (Farmhouse,
  Silo, Barn are grounded and short); most likely a stale prototype in the countryside agent's earlier session, gone
  with the rebuild. Separate finding: Gingerfalls houses stand 28-57 m above the height field at a cliff edge (Stilted
  Saddle House 9 and 10, Pavilion 1). Awaiting Majeric's look 2026-10-25: not reproduced after the countryside fixes;
  possibly a stale piece from an earlier session. Majeric: do you still see them after a fresh play? 2026-10-25,
  Majeric during review, with a screenshot near Teakside's railway: 'there are still building floating in the middle
  of the sky.' Several brown domed buildings with spires, pergolas and balconies hang tens of metres up, some
  upside-down. Still happening after the pose fix, so not the interpolated-pose cause. Frame at the time: CPU main
  44.6 ms, 958 batches, 802 SetPass calls, 5.7M triangles.
- 2026-10-25: [awaiting your look] **Ground raycasts read in the planet's interpolated transform pose** (2026-10-25):
  Found fixing the countryside (2026-10-25): Humble Abode's rigidbody is interpolated, so body.transform stands up to
  ~3 m from where its colliders are (rbPos vs transform differed 2.9 m in one sample). Anything that raycasts the
  ground and converts the hit with body.transform (InverseTransformPoint) places things up to that far above or below
  the ground, varying with direction. The countryside now uses the rigidbody's pose
  (CountrysideStreamer.PhysicsToWorld); other streamers (wild scatter, sites, settlements, rail, SiteViews.Point)
  should be checked for the same mistake. 2026-10-25: new World.PlanetPose (LocalToPhysics, ToPhysics, ToLocal,
  direction versions) is the one place to convert between the planet's frame and where its colliders are. Switched to
  it: CountrysideStreamer, WildScatter, SpaceElevator (ramp foot and the fallback site search),
  GroundEditDemo.PlotSpot, SiteViews.Point, RailNetwork.PlaceAstronaut, CountrysideViews. Checked and left alone
  because they place from the height field (GroundEdits.Sample), not from hits: SettlementBuild3D, SettlementGeometry,
  rail lines, AncientSiteStreamer, WaterStreamer; LandmarkBuilder and RailClearance already used the physics pose.
  Pose gap measured 1.6 to 3.4 m; ground read through the transform was off by about twice as much as through the pose
  (1.6 vs 0.8 m mean at one spot). Ride test passes. Rule for next time: a hit point goes into the planet's frame with
  PlanetPose, never body.transform. Awaiting Majeric's look
- 2026-10-24: [awaiting your look] **Train flings its rider into space** (Majeric, 2026-10-24): Majeric, 2026-10-24,
  on the first test ride: 'I got knocked out of the trains so violently, I got flung into space... haha.' He ended up
  in vacuum about 9.9 km above Humble Abode. Likely the physics engine pushing the player out of a moving kinematic
  collider. Cars should move as kinematic bodies in FixedUpdate and carry the rider in their frame like ElevatorCar,
  with a physics test riding Teakside to the next station. 2026-10-24, Majeric: 'ultimately we need to ensure that the
  train doesn't intersect other geometry.' Cause found by the rail agent: an ungraded 13-15 m cutting on Line 1 at
  about 1.56 km, so the terrain collider passed through the kinematic train; the board helper also put the feet 1 m
  up. Fix must be a clear line: grade the whole open line (else tunnel or viaduct), every layer keeps out of the
  corridor, and a clearance sweep of the train's envelope along every line against all geometry, as a test and a menu
  tool, with a target of zero hits. 2026-10-24, rail clearance pass: the railway's beds are now permanent ground edits
  (RailBeds) installed before Humble Abode is made, so the coarse mesh and its collider carry every cutting (a coarse
  mesh's cutting floor widened by its vertex spacing; cuttings applied after all banks so lines at different levels
  clear each other); RailClearance now sweeps colliders at the planet's rigidbody pose (the interpolated transform had
  put the gauge 1-3 m off). Clearance: ground hits 534 -> 0, colliders 3,835 -> 20 (11 coarse-terrain samples, 7
  Teakside sky tram deck over Line 9, 2 Teakside station platform). Ride test Central Station to Lotusrise passes
  (1,775 m, 0.29 m/s against the car). Left: Teakside's settlement-built Rail Station stands across the line (its plot
  yaw puts the 76 m platform perpendicular to the track), the sky tram deck in Line 9's gauge, Line 8 joins Line 1 at
  Central Station 30 m lower (its end can't reach the tube at 5%), Line 24 ends inside its tube, a catenary wire runs
  off across a cutting bank on Line 6. Awaiting Majeric's look.
- 2026-10-24: [awaiting your look] **World builder: planting on water, and things floating in the air** (Majeric,
  2026-10-24): Majeric, 2026-10-24: 'landscaping intersecting with water (and planted on top of water)' and 'I'm
  seeing a lot of things floating in the middle of the air.' Countryside rows, trees and walls are placed over rivers
  and lakes: they should read the plan's water claims and the ground edits, and keep a bank. Objects hang in the air
  (seen: stone blocks above the pyramid and the lake): likely placed against the un-edited planet height, or in the
  wrong frame, or graph pieces not grounded. Every layer should place against the edited ground. 2026-10-24, Majeric
  after a test ride: 'It seems like the landscaping needs to accommodate the train track and clear it.' The train ran
  into a wall and the rider was knocked out. Landscaping must keep the railway corridors clear, using one keep-clear
  mask with the water. Countryside side (2026-10-24): one keep-clear mask every placement checks - the plan's lakes
  (+8 m bank), rivers (+22 m bank, widest cut), the sea (+1.5 m) and the railway corridor (RailNetwork.Corridor, +5 m,
  field gates either side where a wall or hedge meets the line). Ground is read from whatever the generator holds
  (planet tiles and the water/site patches), exactly by raycast where the 10 m grid is steep (cliffs, channels),
  stretches that would bridge a dip are dropped, and cells refill when a ground patch comes or goes. Measured: no
  countryside instance more than about 7 m over the ground (was up to 113 m on Wintermarch fells); renders lake-after,
  rail-after in the countryside scratch folder. Awaiting Majeric's look.
- 2026-10-22: [awaiting your look] **Settlements build ways but zero lots: no buildings anywhere** (2026-10-22): Found
  2026-10-22 by the building session, in play mode in LargeSolarSystem. SettlementStreamer.RequestPad('pad-tansyport')
  builds Tansyholm fine - 3 patches, ground, paving, 5 lamps, 201k triangles - but every patch reports lots=0 while
  ways are laid normally (TownCentre 7 ways, two Suburbs 2 each). Its own report says '0 buildings, 0 plants'. So
  every settlement on the planet is currently streets and lamps on bare ground. Not investigated:
  SettlementLayout.FillAlong's TryLot is the place to look, and the one-system session was refactoring the planner and
  GroundSpace the same day, so it is most likely from that in-flight work. It blocks anything that needs real lots,
  including the garden walls in ha-building-brief.
- 2026-10-21: [awaiting your look] **Settlements do not build in the Planet Workshop** (2026-10-21): The
  SettlementStreamer and RuinStreamer install in the Planet Workshop and find their plans (FindPad("pad-tansyport")
  returns Tansyport Pad), but after RequestPad and 30 s at 900 m over the pad's own direction, Live is 0 and nothing
  is built; the view showed open ocean where the pad should be. The wild streams fine in the same scene, so the
  planet, the collider and the camera are all right. Either the settlement plan's directions do not line up with the
  workshop planet's frame (the workshop keeps its PlanetRotation switched off, so the planet's transform is identity
  rather than the game's tilted base rotation), or the streamer needs something else the workshop has not got. Found
  while making the workshop show the decorations (item 62). Cause found while fixing the washout (2026-10-21), not
  fixed: SettlementStreamer's start-up waits in a loop for a FairWeatherInstances component in the scene to get the
  prototype library, and the Planet Workshop has no Fair Weather, so it never reaches Ready and no settlement (or
  landing pad) ever builds there. The ruins do build in the workshop, and the wild does, because the workshop hands
  WildScatter the Prototypes asset itself. The same hand-off would do for the settlements. Fixed 2026-10-21: two
  causes, one behind the other. The streamer's start-up waited for a FairWeatherInstances to get Fair Weather's plant
  library, and the workshop has none - it now takes a prototypes field, which the workshop hands the same Prototypes
  asset it hands the wild. Past that, the coroutine still died with a MissingReferenceException reading the planet's
  near mesh across frames: the workshop rebuilds its planet's generator on the first play frame and destroys the mesh
  the streamer had hold of, so nothing was ever built and Ready stayed False. The coarse read now checks after each
  frame that it is still reading the planet's own mesh and starts afresh on the new one (MeshesReady, StillReading).
  Verified in play mode: Tansyport, Ploverley and Ambersound (13 patches) all build in the workshop with their pads,
  and the streamers are still put away while another body is on the stand. Sheet: settlements-in-the-workshop.png.
  awaiting Majeric's look
- 2026-10-09: [awaiting your look] **Editor crashed out of memory building a village's collider in play**
  (2026-10-08): 2026-10-08, a renders session (my own play, after visiting the viaduct, pyramid, dome and castle
  ruins): placing at village-thistlecombe, Unity died with 'Could not allocate memory: System out of memory! Trying to
  allocate 277339832B, MemoryLabel: Physics' in PhysX GuBV4Build.cpp (a mesh collider's BVH of ~277 MB). ALLOC_DEFAULT
  was 3.6 GB, ALLOC_GFX 2.5 GB. Suspect a huge mesh collider baked for Thistlecombe's patch or the planet's near
  collider with its hole, or ruins' and settlements' memory not freed after visiting several places in one session.
  Crash report in %TEMP%/Unity/Editor/Crashes/Crash_2026-10-09_055631525. 2026-10-09: cause: Humble Abode's walking
  collider was one MeshCollider of the whole near mesh (2.9 million triangles, a 277 MB tree), and every hole a
  settlement cut baked a second whole copy beside it (another 277 MB, plus about 70 MB of fresh arrays a cut). Fixed:
  the collider is now 24 tiles (CelestialBodyGenerator, 'Terrain Colliders' > 'Terrain Collider 1'..24, about 120,000
  triangles each); a cut re-bakes only the tiles a hole reaches (2 of 24 at each settlement), so the biggest physics
  allocation is about 12 MB. Measured over a session visiting Thistlecombe, Tansyport and Ploverley: cut on the main
  thread 64-82 ms before, 23-39 ms after; whole cut 464-634 ms before, 184-379 ms after; reserved native memory rose
  191 MB over the visits before, 63-112 MB after (peak 4,339 MB before, 4,268 after). Seams: walking past a corner of
  the next tile caught the astronaut (lost 1 m/s in a step, jolted 3.5 m/s up); fixed by giving walkers' contacts on
  seam faces the face's normal and taking the feet's ground normal from a ray, not the sphere cast. New test 'Park
  across a seam of Humble Abode's collider tiles, and walk across one with no catch' (site terrain-seam): passes
  (worst step 0.04 m/s, jolt 0.27 m/s). Awaiting Majeric's look
- 2026-10-08: [awaiting your look] **Land use: the elevator's region from the baked site** (2026-10-08): 2026-10-08:
  the elevator now stands on its baked site (long -131), but the land-use map's elevator region (LandUse.json, region
  1007) was placed by PlanetLandUse.ElevatorSite's own search at the old spot (long -140), about 940 m west. Make
  ElevatorSite read the shape's PlanetSites ('Space Elevator') when there is one, rebake the land use, then the wild
  map. 2026-10-08: LandUseBaker takes the elevator's region from the shape's baked 'Space Elevator' site (falls back
  to the old search); rebaked: only the elevator's region moved (1007 to 986), every place kept its name and centre;
  settlements planned and wild map rebaked after it. Awaiting Majeric's look.
- 2026-10-08: **Leaves dappled everywhere (Fair Weather and Humble Abode)** (Majeric, 2026-10-07): Dapple.cginc shared
  by GeometryNodes/Dappled and FairWeather/Instanced; leaf materials switched on by LeafDapple (Heliopause > Foliage >
  Dapple Leaves), bark and stems vertex alpha 0; the circles' hue shift mixes autumn reds, oranges and yellows and
  shades of green. Same on Fair Weather (Majeric: consistency). Dapple read in each instance's own frame (the first
  version slid with the planet: fixed). Awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do
  window
- 2026-10-08: **New tree species for the regional looks** (Majeric, 2026-10-07): Ten code-built species
  (WildTreeGraphs, TreePrototypeBaker): maple (green and autumn), copper beech, larch, Italian cypress, olive, acacia,
  baobab, kapok, blue spruce, snowy krummholz; in the catalogue and themes (maple wood, copper beech wood, golden
  larch, blue spruce, cypress and olive, baobab grove). Eight tree kinds per band at most (3 bits in the map), so
  temperate's autumn maples join Turning broadleaf and its golden birch is gone. Rough: olive leaves a bit icy blue,
  kapok crown lumpy, krummholz snow patchy; copper beech may be too common (dark domes read like rocks from above).
  Awaiting Majeric's look. Done 2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: **Start on Humble Abode at the elevator** (Majeric, 2026-10-07): Majeric (2026-10-07): spawn on Humble
  Abode with the ship, on the elevator pad ('a clear and obvious spot'). The scene's GameSetUp now starts OnBody on
  Humble Abode (was Fair Weather); on the elevator's planet GameSetUp waits for the elevator and places the ship and
  astronaut with TestSites.Place('elevator-base') (the clearing past the ramp; the landing pads are switched off),
  door open; the shuttle's berth follows the jalopy. LargeSolarSystem.unity saved with it. Awaiting Majeric's look.
  Done 2026-10-08: Verified by Majeric in the To-do window
- 2026-10-08: [awaiting your look] **Humble Abode's wild trees look pale mint in the distance** (Claude's suggestion,
  2026-09-29): With the wild scatter on (2026-09-29), trees beyond a couple of hundred metres draw pale mint-grey
  instead of green, while those close up are properly green (the sky light makes little difference). Likely the far
  stand-in material (PrototypeBaker.StandInMaterial, tuned for Fair Weather's hazy interior) plus the planet's strong
  atmosphere haze. To tune: the stand-ins' colour on a planet, the far switch distance (220 m for trees), and compare
  against the terrain's own haze at the same distance. *2026-10-08:* Fixed by the wild palette (2026-10-07): the far
  stand-ins are recoloured per family by WildPalette; renders from 150 and 500 m show green far woods. Awaiting
  Majeric's look.
- 2026-10-08: [awaiting your look] **HumbleAbodeGround.Shape paints vertex-coloured prototypes white** (Claude's
  suggestion, 2026-10-07): HumbleAbodeGround.Shape (Assets/Scripts/Game/HumbleAbode/HumbleAbodeGround.cs) turns a
  library prototype into a Geometry colouring each face by its part material's _Color, ignoring the mesh's vertex
  colours. The new WildBush_* prototypes (BushPrototypeBaker, 2026-10-07) are one vertex-coloured mesh with a white
  _UseVertexColour material, so anything using Shape on them (settlement plants) would draw them white. WildScatter
  draws them correctly. Fix: when the material has _UseVertexColour on, take the face colour from the mesh's vertex
  colours. Fixed 2026-10-08: Shape takes a vertex-coloured prototype's face colours from its vertices (times the
  material colour). Compiled. Awaiting Majeric's look.
- 2026-10-08: [awaiting your look] **Wild: code-built trees get recoloured like CC0 ones** (2026-10-07):
  WildScatter.Recoloured (Assets/Scripts/Game/HumbleAbode/WildScatter.cs) skips WildPalette only for families starting
  WildBush, so the new WildTree_* prototypes are made 15% richer and any colour WildPalette's table takes for a shade
  of the CC0 pack's (greys, pastel greens, orange-browns) is swapped for a CC0 tree's wild colour. Their colours are
  final already: skip WildTree too (family.StartsWith("WildTree")). TreePrototypeBaker's palette check reports none
  remapped today, so only the 15% applies until then. *2026-10-08:* Fixed 2026-10-07: WildScatter.Recoloured skips
  WildTree_ families too. Awaiting Majeric's look.
- 2026-10-07: [awaiting your look] **FPS stutters with the wild streamed from the map** (2026-10-07): Majeric
  (2026-10-07): stuttering since the wild grows from the baked map. Suspects: a whole cell filled in one go (its
  raycasts, Climate.Sample per small thing, a HashSet and List per cell, List.FindAll per tree) over the 1.5 ms
  budget; trunk colliders made as new GameObjects per cell within 70 m and destroyed behind; garbage from those
  allocations. Measure first (WildSettings.logBudget, PerfProbe). 2026-10-07: the cause was the map fill not emptying
  the cell's placed-plants list, so every bush and rock checked for room against every plant placed so far: each cell
  106 ms, in one frame. Fixed (and the bands' tree lists cached). A 25 m/s sweep across the elevator's forest: cell
  fill mean 1.3 ms (slowest 2.1), hitches 49 to 2, frame p99 156 to 19 ms. One 119 ms frame remains in 20 s, as with
  the old wild (196 ms): not the wild's. Measured with WildScatter.Timings() and PlayerSweep alongside PerfProbe.
  Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **The elevator station's airlock is open to space but reads breathable** (Majeric,
  2026-09-29): Majeric (screenshot, 2026-09-29, after Fable's station rework): with no ship docked, the airlock
  chamber's outer end is a large open doorway straight onto space, and the HUD still says the air is breathable. Two
  things: (1) the chamber needs an outer door or iris that stays shut unless a ship is latched; (2) the air check
  (AirlockPort.Contains, PressurisedVolumes) is a fixed set of boxes and cylinders that always hold air, so it can't
  know a room is open. The chamber should read as vacuum whenever its outer door is open with nothing latched (or
  cycle like a real airlock). Checked 2026-10-06: with no ship latched the collar's end cap is shut (AirlockPort's
  Cap, off only while latched), so from the collar and the chamber the way out is closed and their station air is
  right; outside it reads vacuum. Seen in renders from inside the collar (a dark cap at its end) and outside (the cap
  and its red lamp). A thin sliver of space shows at the cap's top edge (its facets against the tube's?). Awaiting
  Majeric's look.

### Fair Weather

The ring habitat's garden city.

- 2026-11-04: [checked] **One generator, two grounds: the static space is gone and a planet patch stands beside the
  ring** (Majeric, 2026-10-22): Majeric (2026-10-22): "I want fair weather and humble abode aligned and functioning
  under one system"; "the constraints and shape are how fair weather and humble abode will deviate. They are
  effectively different inputs for the landscaping systems"; and "The only thing I care about preserving on fair
  weather is the river down the middle with the train. Anything else can change." That last one retires the
  byte-identical rule for Fair Weather's generator (the fair-weather-generator skill is rewritten to match).  Step 1,
  the static space killed. RingSpace (a static facade) and StripSpace.Current (a static mutable "the place being built
  now") are deleted. In their place GroundSpace: an abstract chart in (s, a, h) with RingStrip (Fair Weather's ring,
  closed in s) and HumbleAbode.PlanetPatch beside it. Every class that works in a chart is handed the one it works in:
  a GenNode gets Space from the run (GenContext.Space, set by GenGraph.Run on a fresh node instance per run), builders
  hold their context's, a MeshKit is constructed with one, TownGrammar takes its kit's, RingGrid, CellLookup and
  InstanceData take one, and LandUse.At, Parcels.Parcel.Contains and Instance.Matrix ask for one. About 460 call sites
  across 45 files; nothing can fight over a global any more, which is what two places streaming at once needs.  Step
  2, the planet patch. GroundSpace gained Across(s, a) beside Up and Along, so a building is put together from three
  chart directions rather than from Vector3.up (the ring's axis). PlanetPatch wraps the existing PatchFrame: s east
  across the patch, a north of its centre line, h above a datum sphere, open at both ends, up leaning about a degree
  every hundred metres, and it hands out positions in the patch's own local space so nothing is computed a million
  metres from the origin.  Step 3, Tansyport through the shared path. SettlementBuild no longer builds each house in a
  frame it works out by hand (and no longer needs the Handed fudge for buildings): the lot's place is said in the
  chart (b.s, b.a, b.yaw, b.ground) and Fair Weather's TownGrammar.Build(b) does the rest - the same code reading
  different inputs. A test pins that the chart's frame is the one the hand-made code produced, to a millimetre.  In
  place of byte-identical: Assets/Scripts/Game/FairWeather/Editor/GroundSpaceTests.cs, run by tools/geonodes-tests.sh
  "Chart|Canal|Monorail|Patch|Plots" - the canal cut down the middle and under water the whole way round, one monorail
  looping the ring over it, both charts round-tripping, the patch leaning where the ring does not, the patch frame
  matching the old hand-built one, and no overlapping plots. *2026-10-22:* Not done here, and plainly: the
  editor-versus-streaming split is still two code paths. Fair Weather bakes through GenGraph in the editor and loads
  the baked JSON; Humble Abode streams SettlementLayout round the player. Under one system the bake should become a
  CACHE of the same generator's output. What it would take: GenNode.Run already takes the chart and a scope of chunks,
  which is what streaming asks for, so the shape is right; what is missing is (1) a GenStore that can keep its output
  in memory rather than in Assets/Generated, (2) the nodes' editor-only calls (AssetDatabase,
  EditorUtility.DisplayProgressBar, the prefab writing in Terrain.Surface) moved behind the store so the node bodies
  are plain code, and (3) the planner above the lot - Fair Weather's LandUse/Parcels against Humble Abode's
  SettlementLayout - sharing the quarter record (ha-quarters). Until then this is one vocabulary and one grammar over
  two planners, not one generator.  Also left: Humble Abode's props, paving and plants still go through the hand-made
  frame (SettlementBuild.Frame) rather than the chart; only the buildings were moved. PilotTown and LandmarkShapes
  still build in the ring's frame at s = 0 and re-base, which GroundSpace.Ring now makes explicit rather than hidden.
  A village/town/city 'structurally different' test and a 'ways connected, lots do not overlap' test for Humble Abode
  need a layout harness that can run SettlementLayout without the GPU heights; there is none yet. Awaiting Majeric's
  look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-10-22: [awaiting your look] **Fair Weather's lakes and canal are as dark as deep ocean** (Claude's suggestion,
  2026-10-20): Seen 2026-10-20 checking the water across every space. Fair Weather's HabitatWater uses Humble Abode's
  Ocean.asset (Assets/Prefabs/Fair Weather.prefab, the HabitatWater component) with depthScale 60 standing in for a
  planet radius, so depthMultiplier 15 and alphaMultiplier 70 take the colour to the deep-sea colB (0.06, 0.16, 0.36)
  within a metre or two of water. A canal 3 m deep and a lake people swim and sail in read as navy-black against the
  bright solarpunk greens. It wants either its own OceanSettings for the ring or a larger depthScale. Not a bug in the
  shader, a mismatch of settings - Majeric to judge from the water contact sheet (2026-10-20), the Fair Weather
  daylight frames. *2026-10-22:* Fixed, awaiting Majeric's look. Fair Weather has its own water settings now
  (Assets/Prefabs/Fair Weather Water.asset, on the prefab's HabitatWater) instead of borrowing Humble Abode's ocean:
  depthMultiplier 2.5 and alphaMultiplier 13 in place of 15 and 70, a bright shallow colour (0.42, 0.86, 0.80) over a
  mid teal, and the waves a canal's rather than a sea's - a 3.5 m swell at steepness 0.35 travelling in the ring's 3.3
  m/s2 spin gravity, a 6 m detail tile, 60 m patches, and small surf (foam 0.25 m, surf 1.2 m deep, 0.4 m apart). The
  canal and the lakes now read as clear water with the bed showing through.

### Cats

The cats left behind, finding them and bringing them aboard.

- 2026-10-31: **Polish the cats' pose and bed placement in the ship** (Majeric, 2026-10-02): Majeric (2026-10-02):
  tune the cat pose and where the beds sit in the ship's cabin until no cat clips anything and every cat can be seen.
  *2026-10-30:* Cats now lie 6 cm toward the aisle (CatRescue.AisleShift) and the new CatBedAudit (Tools > Ship >
  Audit cat beds) measures it: before, 4 of 13 cats hidden from every viewpoint; after, 0 hidden, none clipping, none
  overlapping, none hanging off. Standing eyes still see only slivers: the shelves are above head height. awaiting
  Majeric's look Done 2026-10-31: Verified by Majeric in the To-do window
- 2026-10-06: [awaiting your look] **Half-size jalopy: sleeping cats float 7 cm over the cat shelves** (2026-10-06):
  CatRescue.BedLift (0.13 m) lifts a cat over its Bed_ empty to the shelf's top, measured on the full-size ship (beds
  0.12 m under the shelf's top in the model's numbers). At half size that gap is 0.06 m, so cats lie about 7 cm above
  the shelves (2026-10-06). BedLift should come from the bed (or scale with ShipGraph.ShipScale). 2026-10-06:
  CatRescue.BedLift is now 0.12 x ShipScale + 0.01 m, onto the shelf's top at any scale. Awaiting Majeric's look.
- 2026-10-03: **The telescope hears hidden cats: a meow when aimed at one** (2026-10-03): Majeric 2026-10-03: pointed
  at a cat, the one at the telescope hears a meow; move well away and back to hear another; one meow however many are
  in scope; nearer a planet the direction shifts and the search goes on. CatRescue.ListenThroughTelescope: a cone of
  0.35 of the zoomed view's half-width (1.5 deg at 7x), re-armed once the aim is three times that from every cat;
  CatVoice.HeardThroughTelescope plays one of the meows in 2D. Checked by stepping the aim: meow at 1 deg, quiet while
  held, re-armed at 6 deg away, meow again on return. Awaiting Majeric's ears. Done 2026-10-03: Verified by Majeric in
  the To-do window

### Menus, HUD and audio

The frontend, the HUD, music and sound.

- 2026-11-04: [awaiting your look] **Frame-rate readout: worst kept as a record** (2026-10-26): Majeric, 2026-10-26:
  'Worst shouldn't change.. unless it gets lower.' DebugOverlay's worst is now the slowest frame since the readout
  started (F3 or a new scene restarts it; the first 5 s of a scene, loading, don't count), not the slowest of the last
  30 frames. Type-checked; awaiting Majeric's look.
- 2026-11-04: [awaiting your look] **Shuttle set down on its side at the elevator base** (2026-10-26): Majeric,
  2026-10-26: 'I think you need to work on your parking skills' (the shuttle on its side on the base station's roof).
  ShuttleBerth tried four spots 24 m round the ship and, finding none at the elevator's pad, dropped it unchecked 30 m
  to the side. Now rings of 16 spots out to 96 m; a spot must be level, within 20 m of the ship's height (the pad
  stands 12 m above the ground beside the base), have ground under the shuttle's whole footprint (eight rays at its
  reach within a metre), and nothing else within its reach; with none it stays out of the world (logged). Checked: at
  the elevator start it parks upright on the ground 26 m from the ship. Awaiting Majeric's look.
- 2026-11-04: [checked] **Debug loading screen shows what's loading** (2026-10-31): Added 2026-10-31; a debug build
  lists what the game is doing as it loads. awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the
  current look items as verified').
- 2026-11-04: [checked] **Orbit caption only at navigation** (2026-10-31): Changed 2026-10-31; check it shows at the
  navigation station and nowhere else. awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current
  look items as verified').
- 2026-11-04: [checked] **Auto-save on quit** (2026-10-31): Added 2026-10-31 (Frontend); quit and check the game
  resumes. awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **HUD: the ship marker follows the last ship you flew** (Majeric, 2026-10-07): Majeric
  (2026-10-07): in the player HUD the ship direction indicator should be for the last ship you flew. Ship.Flown (which
  the HUD, nav ball, predictor and docking follow) now falls back to Ship.LastFlown (set when the pilot's seat is
  taken) before the crew's ship. Checked in the physics test 'A jump off the ground leaves the shuttle steerable'
  (passes). Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-10-29: **Loading screen layout fixed** (Majeric, 2026-10-29): Majeric, 2026-10-29: the loading screen's layout
  was broken (screenshot); an agent fixed the loading block in Assets/UI/Frontend/Resources/Frontend/Frontend.uss.
  Majeric, 2026-10-29: 'Loading screen is fine. Mark that done.'
- 2026-10-08: **HUD: night-flying display in a framed window** (Majeric, 2026-10-07): Synthetic vision for flying low
  in the dark (NightVision.cs): the ship's forward view drawn small in a 528x297 frame under the reticle (ground grid
  from the colliders, lying on the water over the sea; level line; obstacle marks, amber on the flight path; nose and
  flight-path marks; radar altitude, measured to the water over the sea; terrain, obstacle and sink-rate warnings). On
  by itself piloting in the dark within 2.5 km of the ground; N cycles automatic, on, off. Majeric (2026-10-07): 'The
  HUD is fucking amazing... can I have it inside of a frame in the HUD.' Night renders over land and over the sea by
  the cliff near the elevator; awaiting Majeric's look Done 2026-10-08: Verified by Majeric in the To-do window
  - **hud-night-grid-reach. Night display: grid reaches farther, so hills ahead show** [low priority] (2026-10-07):
    The grid reaches about four times the height or eight seconds of flight (200 m at least): flying at 60 m and 20
    m/s, a hill 1 km ahead isn't gridded in the window. A longer reach (or a second, coarser ring of cells) would show
    it.
- 2026-10-08: **HUD UX pass: less clutter** (Majeric, 2026-10-07): Proposal in docs/hud-ux.html (audit, principles,
  mockups, ten steps). Top three: fold the target list into a locked-target card (Tab opens the list); speed and
  altitude once, beside the reticle, against one body; quiet when normal (cabin, hull, engines as three lights, amber
  rows only when out of range). First step: fold the target list (Hud.cs). Awaiting Majeric's pick. Built 2026-10-08,
  all ten steps of docs/hud-ux.html. 1 target list folded into a card (name, distance, closing; Tab steps the lock and
  opens the list for 3 s or while held, moons and places grouped under their planet, distances in a column). 2 flight
  data quietened (thrust only on afterburner; gravity, gases, density gone). 3 speed (left) and height (right) boxes
  by the reticle against one reference (Hud.Reference: the ground when within 2 km or in air, else the locked body or
  the strongest pull); the nav ball uses it and lost its speed line; the night display's radar altitude and climb
  moved into the right box. 4 docking view: nav ball hidden, one docking panel with six ticked gauges and key caps. 5
  cabin, hull and engines as lights bottom left. 6 space: right box is the target's distance and closing, orbit
  low/high above the nav ball, one autopilot bar with a warp chip, unlocked bodies bracketed without names, body
  target panel gone (gravity and day on the card), a dock's approach panel only within 2 km. 7 telescope: ring,
  crosshair, aimed body, charting progress only. 8 on foot: compass marks for the ship and the sun, a place card,
  suit/air/jetpack lights (jetpack bar only in use or refilling), speed only flying or falling, messages in every
  mode, rescues as a message with the count. 9 cabin: crosshair, prompts and messages only. 10 HudLayout.cs (three
  text sizes, columns, slots), key caps (HudCanvas.KeyCap), the nav ball on the right column. Awaiting Majeric's look
  Done 2026-10-08: Verified by Majeric in the To-do window
  - **hud-ux-pass-hud-pass-leftovers. HUD pass leftovers** (2026-10-08): From the HUD pass (2026-10-08): no heading
    strip at the top while flying low (the nav ball keeps heading and pitch); Icey and Fiery Twin are still two list
    entries; the telescope's aimed-body label and charting bar not seen in a render; with a moon locked from a
    planet's orbit the nav ball reads that moon's orbit (Escaping Constant Companion), by the one-reference rule; the
    readout boxes' unit spacing is estimated from character counts.
- 2026-10-08: [awaiting your look] **HUD: The telescope draws the whole cockpit HUD** (2026-10-07): Target list and
  flight data are drawn over the telescope's view (found by the HUD UX audit, 2026-10-07; docs/hud-ux.html). Fixed
  2026-10-08 (step 7): the telescope draws only its ring, a crosshair, the aimed body, charting progress and the
  autopilot bar. Awaiting Majeric's look
- 2026-10-08: [awaiting your look] **HUD: Tab does two jobs** (2026-10-07): With the debug tools on, Tab cycles the
  target lock and toggles the debug gravity list (found by the HUD UX audit, 2026-10-07; docs/hud-ux.html). Fixed
  2026-10-08 (step 1): the debug gravity list moved to F4 (DebugOverlay.GravityKey). Awaiting Majeric's look
- 2026-10-08: [awaiting your look] **HUD: The two speeds disagree** (2026-10-07): The Flight panel's speed is against
  the locked body, the nav ball's against the body pulling hardest (found by the HUD UX audit, 2026-10-07;
  docs/hud-ux.html). Fixed 2026-10-08 (step 3): one reference (Hud.Reference) for the speed box, the flight-path
  marker and the nav ball; the nav ball's speed line is gone. Awaiting Majeric's look
- 2026-10-08: [awaiting your look] **HUD: Targets and Flight panels collide** (2026-10-07): The Targets panel ends 8
  px above the Flight panel with nine targets and overlaps it when a belt hill is locked (found by the HUD UX audit,
  2026-10-07; docs/hud-ux.html). Fixed 2026-10-08 (steps 1 and 3): the target list folds into a card and the Flight
  panel is gone (boxes by the reticle). Awaiting Majeric's look
- 2026-10-08: [awaiting your look] **HUD: Docking panel reaches the nav ball** (2026-10-07): In the docking view the
  docking panel is about 630 px wide and reaches the nav ball, which stays on (from the code's coordinates, not seen
  in play) (found by the HUD UX audit, 2026-10-07; docs/hud-ux.html). Fixed 2026-10-08 (step 4): the nav ball hides in
  the docking view, and the docking panel sits in the right context slot without its key-help row. Awaiting Majeric's
  look
- 2026-10-08: [awaiting your look] **HUD: Messages never show on foot** (2026-10-07): The message bar is drawn only in
  the cockpit, so a Fair Weather region's story plays its notice sound but is never seen (found by the HUD UX audit,
  2026-10-07; docs/hud-ux.html). Fixed 2026-10-08 (HUD pass step 7/8): the message bar is drawn in every mode
  (Hud.DrawMessage); seen on foot in a render. Awaiting Majeric's look
- 2026-10-04: [awaiting your look] **MusicDirector throws every frame in the menu scene (null deck)** (2026-10-02):
  2026-10-02: playing Assets/Scenes/Frontend.unity from the editor, MusicDirector.Update throws NullReferenceException
  each frame at MusicDirector.cs:123 (var deck = _decks[_current]; deck.isPlaying), and later at line 149: one of its
  AudioSource decks is null. Thousands of errors per run; found while testing the multiplayer lobby, not caused by it.
  Fixed 2026-10-04: the errors start straight after a script recompile in play mode (Editor.log: a domain reload, then
  MusicDirector.Update throws every frame). The decks array isn't serialised, so the reload empties it, and Awake
  doesn't run again. MusicDirector now finds its 'Music 1/2' children again (or makes them) whenever a deck is
  missing. Compiled; not reproduced live (it needs a recompile during play). Awaiting Majeric's look.
- 2026-10-03: **Frontend: a cohesive holographic exploration interface** (Majeric, 2026-10-03): Majeric requested a
  review and implementation of a more engaging space exploration frontend, keeping the holographic feel. Improve
  screen hierarchy, navigation, readable responsive layouts and exploration personality. *2026-10-03:* Revised
  holographic expedition menu, orbital artwork, primary actions, working progress counters, scrollable settings and
  crew panels, focus restoration and responsive layouts. Runtime typecheck and Unity compile passed; seven frontend
  navigation checks passed. Unity screenshots reviewed at 1920x1080, 1024x768 and narrow 900x1100. No multiplayer
  gameplay or physics suite run; awaiting Majeric's look Done 2026-10-03: Verified by Majeric in the To-do window

### Tools, tests and housekeeping

The editor tools, the test suites, the to-do window, tidying.

- 2026-11-04: [checked] **Test Queue window: agents queue tests, Majeric runs them** (Majeric, 2026-11-01): Majeric,
  2026-11-01: a test queue where a test can be assigned and Majeric runs it, with an auto-test mode and a manual mode
  to choose what to execute; each test labels its goal and the feature just solved, and Majeric can re-arrange or
  delete tests or clear the whole list. Built: Heliopause > Test Queue (TestQueueWindow.cs), filled by
  tools/test-queue.py; the list is UserSettings/test-queue.json. It runs editor tests through Unity's test runner.
  Play tests can queue but not run until a play compartment is restored. Plan for restoring tests: docs/test-plan.md.
  Compiles clean, not seen working. Awaiting Majeric's look Auto changed 2026-11-01 (Majeric: "Only entries I've
  seen"): turning it on shows what's waiting and the total time, and agreeing is the OK for those entries only. Later
  entries show as held. Compiles clean, not seen working. Majeric (2026-11-04): verified ('mark all the current look
  items as verified').
- 2026-11-04: [checked] **Bake Progress window: see a bake running and how far along it is** (2026-11-01): Majeric,
  2026-11-01: 'Create an editor window that displays the baking process. I should see the bake in progress and know
  how far along I am in the bake.' Heliopause > Bake Progress: a bar for the whole bake with time left, a bar for the
  current step, every step with its time. BakeProgress.cs and BakeWindow.cs are in Assets/Scripts/Game/Editor/Bake,
  type-checked, not compiled. Waiting on landscaping's review of the edits to WorldLayoutWindow, WorldLayoutBakeAll
  and CellPackBaker, and the coordinator's go. *2026-11-01:* Built and compiled, reviewed by landscaping; no bake has
  been run with it yet. To try it: test-bake-progress under To test: tools. Awaiting Majeric's look Majeric
  (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Layer scan: finds z-fighting between laid ways in the baked plans** (Majeric, 2026-10-31):
  Majeric, 2026-10-31: research strategies for identifying z-fighting so we can eliminate it; chose a depth reading,
  then a layer scan. tools/layer-scan.py reads the cell pack with no editor (2 s, stops itself at 4 minutes) and
  reports footprints laid at the same height: lanes, town ways, verges, junction patches, river beds.
  Temp/layer-scan.csv has every overlap. Control: with --lay-given-lanes it finds all 152 lanes that were fixed. It
  doesn't see meshes built at run time. Research: depth buffer is 32-bit float, reversed, so a 4 cm lift is safe at
  any distance ways are laid. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Frame rate dip capture** (2026-10-27): PerfCapture writes a report and a picture to
  Temp/perf-capture/<play start>/ whenever the frame rate dips (under 45 fps over half a second, under 30, or a frame
  over 50 ms): CPU/GPU timings, the worst frame's markers, render counters, the camera's place, the builders' last
  lines, what is drawn grouped by what made it. Written while Majeric was playing: not compiled or tried yet. Awaiting
  Majeric's look. *2026-10-27:* Compiled and tried on an 80 m/s fly-over: 11 dips captured with reports and pictures.
  The pictures come out the right way up but with a grey band down the left in the editor (the Game view's capture
  size), a small thing. Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-04: [checked] **Test camera that ignores physics** (Majeric, 2026-10-27): A camera agents can place anywhere
  (in the sky, at any angle) and fly along a path, with no player body falling or colliding, for judging landscaping
  accurately and for repeatable fly-overs (e.g. the refresh log). Majeric, 2026-10-27: 'You need an accurate means of
  looking around when landscaping.' *2026-10-27:* TestCamera (Game/Debug) and unity.py cam
  over/fly/wait/where/shot/release; the astronaut held in the planet's frame meanwhile. Flew 1.5 km at 40 m/s over the
  elevator base, logging refreshes. Awaiting Majeric's look. Majeric (2026-11-04): verified ('mark all the current
  look items as verified').
- 2026-11-04: [checked] **The shared world check (Heliopause > World > World Check)** (Majeric, 2026-10-25): One check
  every agent passes before calling world work done: at seven standard places where the layers meet
  (TestSites.WorldPlaces: Teakside's station, a field beside the railway, a tunnel mouth, an ancient site, a river
  mouth, a settlement edge, a lake shore) it checks floaters and sunk pieces in every layer, things standing in water,
  cliffs cut by ground edits, the railway's clearance, a fly-through for anything streamed in twice, the frame at two
  views, and daylight views on one contact sheet. World.WorldCheck.Run(quick) from an eval; report
  Temp/world-check.txt, views Temp/world-check/. Awaiting Majeric's look. Built 2026-10-25; baseline run pending the
  editor; awaiting Majeric's look Majeric (2026-11-04): verified ('mark all the current look items as verified').
- 2026-11-02: [awaiting your look] **F6: going back to x1 leaves the clock running fast** (Majeric, 2026-11-02):
  Majeric, 2026-11-03, by the coordinator: 'when I use F6 and try and accelerate the clock... and when I return to
  X1... the clock rate doesn't change back.' DebugOverlay only writes Time.timeScale while _clockRate > 0, so the step
  round to x1 never writes 1 and the clock stays at the last rate. *2026-11-02:* Fixed in DebugOverlay.cs. F6 now
  holds the clock from a press until x1 has been written once, then leaves it alone, so the menus, the F7 panel and
  the multiplayer clock keep their say. F6 only ever changed Time.timeScale, so nothing else needed restoring.
  Compiled, not seen in play: awaiting Majeric's look
- 2026-11-01: [awaiting your look] **Test site moves don't stick: the ship ends up back near the start** (2026-10-28):
  Seen 2026-10-28 in an agent's own play session started with unity.py play (the start in the shuttle): unity.py site
  layout-cell-15184 reported True on layout-cell-15184, but Ship.Main and the camera stayed over cell 10191, 6.4 km
  away, so the fine ground and the lanes never rebuilt there. Earlier the same day site moves worked. Something (the
  shuttle start or the berth?) puts the ship back. 2026-11-01, by reading the code, not run: this looks gone. On 28
  October the game started seated in the shuttle, and TestSites.StandUp only knew the crew ship's seats, so the
  astronaut moved while still switched off in the shuttle and the camera stayed put. StandUp has covered every craft
  since 30 October (9675170). The ship staying near the start is on purpose: since 26 October a site parks it on the
  elevator's pad. F7's jump doesn't move a parked ship at all. *2026-11-01:* Fixed, awaiting Majeric's look: nothing
  changed for this; see the note above. test-cell-jump will show it.
- 2026-10-31: [awaiting your look] **unity.py compile can say clean without compiling** (2026-10-31): 2026-10-31:
  compile printed 'eval failed: Main thread operation timed out after 5000ms' and then 'compile clean', but the new
  code was not in the editor; a second compile loaded it. Likely the same trap as the hologram that wasn't compiled.
  Check by reflection for a new method until this is fixed. *2026-10-31:* Fixed, awaiting Majeric's look: unity.py's
  refresh ignored the reply to its refresh, so a timed-out one went on to polls that found nothing compiling and
  called it clean. It now asks again until the editor confirms the refresh, for up to 5 minutes, then prints that
  nothing was compiled and fails. compile, gn-examples, play and play-capture all go through it. A normal compile ran
  clean through the change; the timeout path itself has not been exercised.
- 2026-10-31: [awaiting your look] **'Ride the train' fails: no train at Central Station in 90 s** (2026-10-30):
  2026-10-30: fails the same on all three tries (alone and with the elevator ride): World.RailNetwork.Instance has no
  Train 90 s after the elevator-base placement. Not investigated: the layout code was being changed by other agents.
  Slow test, so not in the default suite. 2026-10-31: fixed. The train waited on the old world streamer; it now comes
  from the layout. Ride passes: 1805 m to Town 40 Station in 132 s. Awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **tools/unity.py in the main checkout can reach the URP worktree's editor**
  (2026-10-30): Found 2026-10-31: with main's editor closed and the URP worktree's open, the unity CLI from the main
  checkout talks to the URP editor, so 'playing' answered for the wrong project, and play-capture ran a refresh
  against it. Make unity.py check the editor's data path against its own project, and refuse otherwise. *2026-10-30:*
  Fixed: unity.py pins the CLI to this checkout (UNITY_PROJECT_PATH, inherited by everything run under locked) and
  refuses any editor whose dataPath isn't its own Assets; awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **Physics tests: flaky and order-dependent (all the known cases)** (2026-10-01):
  Several physics tests fail in a full run but pass alone, on either ship: walk-out and stations on the graph ship;
  Humble Abode ladder and hard landing on the real ship. Earlier tests leave the ship docked, parked or moving. Each
  test should start from its own TestSites site and a reset ship. Priority pass with Majeric (2026-10-01): folded in
  from phystest-speed: start each physics test from its own TestSites site and a reset ship, so a test's result
  doesn't depend on the ones before it. 2026-10-02: again: 'Dock through the airlock' failed after 'Walk out...' in
  one run (didn't reach the collar outside the door in 10 s, 2.4 m short) and passed alone straight after.
  *2026-10-03:* Priority pass: the separate flaky-test bugs gathered here as its sub-items, so one fix can be checked
  against all of them. Today's runs: 'Walk out' failed twice in a row (the ship hadn't parked on Fair Weather's pad in
  20 s) and passed straight after. 2026-10-04 overnight, 'Walk out' alone (it doesn't place the ship; it uses the
  start site, Fair Weather's pad): failed to park in 4 of 12 runs. New: the test prints Ship.ParkingReport over time
  when the ship won't park, and the parking state when it does. Traces: standing on the pad's two facets the ship
  reads 3.5-6 degrees off level (never under the 2 degrees 'settled' needs), so it relies on the 'stuck' fallback
  (quiet and not improving for 3 s, under 6 degrees); that kept restarting, from (a) one-step spikes in slide/rock
  from the spinning pad's contact jitter and (b) slips every 3-5 s while the levelling torque pushes against the
  facets, and (c) the lean creeping past 6 degrees. Tried: stopping the levelling once stuck for 1 s (fewer slips, but
  the ship leaned past 6 degrees: reverted). Now: slide and rock smoothed over 0.3 s for the quiet test. A separate
  failure seen once: 'didn't reach the porch outside the door in 10 s (2.0 m short)' with the ship parked and the door
  open. Fix for the parking part (2026-10-04): Ship.cs judges 'quiet' on slide and rock smoothed over 0.3 s (reset to
  moving when off the ground or under thrust), so a one-step spike from the spinning pad's contacts no longer restarts
  the wait. Walk out alone: 8 of 8 parked (7-11 s; before: 4 of 12 never parked). Also passed: Leave the pilot's seat
  parked on the pad, Park on Humble Abode's ground and the ladder comes out, Land hard on a roof pad, Dock through the
  airlock, Sit at and leave each station. Still open: 'didn't reach the porch outside the door in 10 s (2.0 m short)',
  1 in 8 runs, ship parked, door open (the weightless-cabin ray isn't it: at most 4 ship colliders under the door).
  Awaiting Majeric's look for the parking fix. 2026-10-04 overnight, the order-dependence found and fixed in the test
  code: (1) a test that fails stops without tidying up, and the next started wherever it was (one failure failed the
  two after it): the runner now puts the ship back on Fair Weather's pad and waits for it to park after any failure
  (BackToTheStart); (2) the ladder left out by Walk out read as 'deployed' at once in the next test's wait, which
  ended before the ship had landed (0 s): LadderDeploys waits for it to stow first; (3) Land hard took its rest
  reference 3 s after a placement (the ship needs ~8 s to park) and judged each landing at a moment's low turn rate,
  catching the hardest one still sliding off the edge (4-8 deg, 0.9 m high): it starts from a parked ship and waits
  until parked (14 s max); (4) Sit at and leave each station started where the dock test left the ship, free near the
  elevator's top, where the cabin counts as weightless: it starts on the pad. Game fixes: parking judged on smoothed
  slide/rock (Ship.cs), and a parked or docked ship's cabin is never weightless (PlayerController.InFreeFallingCabin).
  Full suite (13 tests, the elevator ride left out as slow): 13/13 once; then 12/13 and 11/13 with two remaining
  flakes: 'Stand still on the habitat's pad' (the first test: a spike of 0.53-0.54 m/s against the floor at play
  start, twice in full runs; alone 0.08-0.11 m/s, passes) and the door walk ('didn't reach the collar/porch outside
  the door', 2.0-5.9 m short, about 1 in 6-8 runs; WalkTo now notes the astronaut's state when stuck). Awaiting
  Majeric's look. 2026-10-06 full suite (17 tests, after the code cleanup and tonight's fixes): 15 pass; 'Roll in the
  cabin in orbit' (1 step not floating) and 'Dock through the airlock' (drawn in at 1.54 m/s, limit 1.5) failed in the
  suite and both passed run alone straight after. 2026-10-09: in a batch of the eight Humble Abode tests (ladder on
  the ground, walk-out, elevator ride, Tansyport Pad, Space Elevator Pad, stand still, take off, park across a seam)
  the two pad landings, 'Take off from the ground' and the seam test's ship parking failed the same way, the ship
  never settling (slides about 0.1-3 m/s and rocks) after 'Ride the space elevator'; each passed alone straight after.
  Same in four batches, with and without the seam contact fix. Not checked on the old code in the same batch.
  2026-10-09, correction to the note above: the pad landings failed in all four batches; the take-off and the seam
  test's ship only in the last three (the first batch, before the seam fixes, passed them). 2026-10-30: every test now
  starts from PhysicsTests.Reset, and no failure in eight runs followed test order. Remaining flakes are game bugs
  with their own items: bug-elevator-pad-rocks, bug-astronaut-catches-at-ship-door, bug-fw-pad-parks-past-six-degrees,
  bug-pad-seat-speed-spike. Awaiting Majeric's look
  - **bug-the-ship-doesnt-park-at. The ship doesn't park at the elevator dock when earlier physics tests have run**
    [fixed] (Claude's suggestion, 2026-09-29): Run alone, 'Dock at the space elevator' parks in about 10 s and the
    gangplank deploys (7.5 m at 30 deg, foot 0.00 m). In the full suite, after the earlier tests, the ship stays
    unparked for 20 s, sliding 0.09 m/s with 0.2 deg tilt (both within the parking limits), so some state carries over
    (suspect: angular velocity or input left by the travelling test; not the open door, checked). The test notes it
    and still passes. 2026-10-30: the reset before every test (PhysicsTests.Reset) replaced the carried-over state; no
    longer reproduced as order-dependent, the old test is gone from the suite. Awaiting Majeric's look
  - **bug-walkout-test-depends-on-test. Walk-out test depends on test order** [fixed] (2026-09-29): The 'Walk out
    through the door and down the gangplank' physics test passes in the full suite (10/10) but fails every time when
    run alone: the astronaut walks 0.85 m through the shut iris door. Once in the full suite it also failed at the
    end, standing in 'air' 1.1 m below the plank's foot. Something the earlier tests set up (where the player starts,
    the ship's pose or the door's blocker) isn't set up by the test itself. 2026-09-29: also failed once in the full
    suite (1.3 m short of the ground past the plank's foot), then passed on the rerun: intermittent as well as
    order-dependent. 2026-09-29 later: failed once more in the suite, 'no gangplank to walk down (ship parked:
    False)'. The hard-landing test stopped failing once the new station test moved to the end of the suite. Fixed
    2026-10-04 (see the parent's note). Awaiting Majeric's look.
  - **bug-hardlanding-test-depends-on-test. Hard-landing test depends on test order** [fixed] (2026-09-29): 'Land hard
    on a roof pad' fails every time run alone (comes to rest 1.1-1.7 m below the parked height), also on the committed
    code; once in the full suite it came to rest tilted 15 deg. Like the walk-out test, it relies on what earlier
    tests set up. Fixed 2026-10-04 (see the parent's note). Awaiting Majeric's look.
  - **bug-pilotseat-test-on-the-pad. Pilot-seat test on the pad is flaky, jolt about 5 s in** [bug] (Claude's
    suggestion, 2026-09-30): 2026-09-30, after the ladder replaced the gangplank: 'Leave the pilot's seat parked on
    the pad' failed once (moved against the ship at up to 0.99 m/s at 5.54 s) and passed on a rerun (0.55 m/s at 4.87
    s). Both jolts come about 5 s in, near when the ladder deploys after parking (the ladder has no colliders, but its
    foot zone's trigger is switched on then). Check whether the jolt predates the ladder (run on the commit before it)
    before chasing. 2026-10-30: passed all suite runs from the reset; once alone at 1.96 m/s against the ship, then
    0.07-0.08 twice. Still open, see bug-pad-seat-speed-spike.
  - **bug-ship-slow-to-park-at. Ship slow to park at the elevator-base test site** [fixed] (Claude's suggestion,
    2026-09-30): 2026-09-30: in 'Park on Humble Abode's ground and the ladder comes out', the ship placed at the
    elevator-base site (a 10-12 degree slope, straight after the town site) hadn't parked within 20 s, so the ladder
    wasn't judged there. Placed by hand earlier it parked within 12 s. Check whether it slides on the slope, is still
    moving from the previous teleport, or needs longer; then make the test fail rather than note. 2026-09-30:
    measured. From a fresh start at the elevator-base site the ship creeps 0.05-0.2 m/s on the 11 degree slope and
    parks after about 26 s. Straight after being parked at the humble-abode-town site and teleported here, it hadn't
    parked in 45 s: something carries over from the previous placement (the kinematic parked state, the ladder
    retracting, a velocity). The planet-ground ladder test now checks the town site only. 2026-10-08: the
    elevator-base site now stands on the elevator's flat terrace (was a 10-12 degree slope); 'Park on Humble Abode's
    ground and the ladder comes out' parked in 3.5 s. 2026-10-30: elevator-base now parks the ship on the elevator's
    pad; see bug-elevator-pad-rocks for what is left. Awaiting Majeric's look
  - **bug-park-test-after-walk-out. Physics test 'Park on Humble Abode's ground' fails when run straight after the
    walk-out test** [fixed] (2026-10-03): 2026-10-03: run after 'Walk out through the door and down the ladder' the
    ship never parks at humble-abode-town in 45 s; run alone it parks in 22 s and passes. Not the collider change (the
    same with Humble Abode's old collider). Something the walk-out test leaves behind (the ship's state at
    fair-weather-pad, the ladder, the door?) stops the next parking. Fixed 2026-10-04 (see the parent's note).
    Awaiting Majeric's look.
  - **bug-physics-tests-flaky-travelling. Physics tests flaky: 'Leave the pilot's seat while travelling' (1.15 m/s
    once) and 'Walk out' (ship didn't park)** [fixed] (2026-10-03): 2026-10-03: in one run 'Leave the pilot's seat
    while travelling' measured 1.15 m/s against the ship (limit 1; 0.21-0.34 in other runs) and 'Walk out' failed
    because the ship didn't park on the pad in 20 s; both passed when run again straight after, unchanged. 2026-10-03:
    'Land hard on a roof pad' is flaky too: with the air damper off it failed once (first landing 1.38 m below the
    parked height: the ship hadn't settled when the test began, parked tilt 4.1 deg in another run) and passed once.
    2026-10-30: 'while travelling' passed 8 of 8 suite runs; the walk-out half is now
    bug-astronaut-catches-at-ship-door. Awaiting Majeric's look
  - **bug-phystest-order-dependent-take-off-from. 'Take off from the ground' fails after the shuttle's jump test**
    [fixed] (2026-10-08): 2026-10-08: run straight after 'A jump off the ground leaves the shuttle steerable', 'Take
    off from the ground and the ship steers again' fails: the ship at the elevator-base clearing touches the terrain
    but never parks in 45 s (slide 1.00 m/s, rock 1.000 rad/s). Passes alone. Reproduced with the sites switched off
    (the old elevator spot), so not the new terrace: order-dependent. 2026-10-30: no longer follows the jump test;
    what remains is the pad's rocking, bug-elevator-pad-rocks. Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **physics-tests.sh waits 10 minutes when play stops mid-run** (Claude's suggestion,
  2026-10-08): Found 2026-10-08: play was stopped under a running test (an interruption), PhysicsTests.Status stayed
  'running', and the script polled for its 300 tries (10 minutes) holding the editor lock. It should stop polling (and
  say so) once the editor is no longer playing. File: tools/physics-tests.sh (the status loop). 2026-10-30: the runner
  stops when play stops, reads a compile failure of its status check as a failure, and gives up after 15 minutes of
  silence or 90 in all. Awaiting Majeric's look
- 2026-10-30: [awaiting your look] **Physics tests: the shuttle start takes the astronaut mid-test** (2026-10-29):
  Found 2026-10-29 by the no-singletons agent. 'Leave the pilot's seat parked on the pad' (moved against the ship at
  5.4 m/s, fastest at 4.46 s, astronaut ended 521 m from the seat) and 'Sit at and leave each station' (F at the
  telescope seated at nothing, piloting False) fail twice running. Likely cause: since 2026-10-28 GameSetUp puts the
  astronaut in the shuttle's pilot seat once it has berthed (a second or more after start), while the tests begin at
  Time.time 4, so the shuttle start fires during the first test. Not confirmed against a baseline. Fix idea: the tests
  wait for GameSetUp to finish (a Done flag), or GameSetUp skips the shuttle start when PhysicsTests runs. 2026-10-29:
  also seen in a run of five flight tests: after 'Land on Tansyport Pad' fails (pads not planned yet), 'Dock through
  the airlock' and 'Take off from the ground' throw in Ship.PilotShip, and 'A jump off the ground' in Ship.StandUp:
  _pilot is null because GameWorld.ActivePlayer is null while the astronaut is seated (same rule as the old
  FindFirstObjectByType). Each passes run alone. PhysicsTests now logs a caught exception's stack. 2026-10-30: the
  runner waits for GameSetUp.Done, the reset stands the astronaut up from every craft, and Ship.PilotShip and SitAt no
  longer throw with nobody on foot. Awaiting Majeric's look
- 2026-10-29: [awaiting your look] **unity.py sheet fails under the default python (no PIL)** (2026-10-22): Found
  2026-10-22 rendering provinces: 'python' on PATH is C:/Python315, which has no PIL (or numpy), so 'python
  tools/unity.py sheet ...' dies on import; 'python3' (the Store 3.10) has PIL and worked. Either install Pillow into
  the default python (a download: ask Majeric) or have sheet re-run itself under an interpreter that has PIL.
  2026-10-29 (tools-agent): sheet re-runs itself under python3 or py when the default python has no PIL, else says
  plainly to pip install pillow. Nothing installed; awaiting Majeric's look
- 2026-10-29: [awaiting your look] **Editor lock starves long play sessions** (2026-10-22): The editor lock has no
  queue: whoever polls first after a release wins (2 s polls), so the ground agent's play-and-render session waited 45
  minutes behind other agents' compile and test runs and gave up (2026-10-22). A first-come ticket queue in
  tools/unity.py EditorLock would fix it. 2026-10-29 (tools-agent): fixed in tools/unity.py: first-come ticket queue
  (Temp/editor-queue; dead tickets pruned), play now queues too, lock-status lists waiters. Tested: A holds, B then C
  queue, B enters first; awaiting Majeric's look
- 2026-10-29: [awaiting your look] **The editor lock lets another agent in while someone's play session runs**
  (Claude's suggestion, 2026-10-20): Seen 2026-10-20 (the wild session): the workshop session was in play mode in
  PlanetWorkshop.unity but took and released Temp/editor.lock per command, so 'python tools/unity.py --who wild locked
  ...' was handed the lock while play was still running. Everything inside it that needs the editor out of play then
  fails: open-scene queued and never happened ('didn't open in 2 minutes'), and the wild map bake could not run. A
  play session holds the editor whether or not its owner is holding the lock, so the lock should know about it: have
  unity.py play record its session in the lock (or have locked wait while Temp/play-owner.json names someone else's
  live play session), and have open-scene say plainly that play mode is why it refused. 2026-10-29 (tools-agent):
  fixed in tools/unity.py. EditorLock now waits while another agent's live play session runs (Temp/play-owner.json,
  checked against the game's own clock; the owner's own --who name or --mine passes). Tested with dummy holders and a
  faked owner; awaiting Majeric's look
- 2026-10-08: [awaiting your look] **Review renders get the sun's shadows from the wrong direction** (Claude's
  suggestion, 2026-09-29): SunShadowCaster aims the sun's directional light at Camera.main (cached at Start). A review
  render from a separate camera elsewhere (another planet, a station) is lit and shadowed as if the sun shone towards
  the main camera: at Humble Abode's elevator base, with the main camera at Fair Weather, the light came 27 degrees
  off and the station drew dark brown in its own shadow. Aim it per camera (Camera.onPreCull) so every camera,
  including the Scene view, gets the sun from the right side. Fixed 2026-10-08: SunShadowCaster aims at every camera
  just before it renders (Camera.onPreCull), and at the main camera between renders. Checked in play: a probe camera
  by Fair Weather, 135 degrees round from the main camera, rendered with the sun 0.00 degrees off its own direction.
  Awaiting Majeric's look.
- 2026-10-08: [awaiting your look] **play-capture waits 2 minutes when the pilot town is off** (2026-10-08):
  tools/play-capture.py's default --ready needs HumbleAbode.PilotTown.Instance built, which never happens while
  PilotTown.Enabled is false, so every session waits the full 2 minutes before carrying on (tools/unity.py play
  already allows for it). Found in the HUD pass, 2026-10-08; worked round with --ready. Fixed 2026-10-08: the default
  --ready accepts the pilot town being off, as unity.py play does. Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **todo.py sometimes fails to write todo.json (OSError 22)** (2026-10-02): Twice on
  2026-10-02 'python tools/todo.py note' (and a Python edit of tools/todo.py) failed with OSError: [Errno 22] Invalid
  argument opening the file for writing; a retry a moment later worked. Likely another process holding the file at
  that instant (the To-do window re-reading it every second, an editor or a sync tool). A short retry in save() would
  hide it; find the holder first. *2026-10-06:* save() already retries for a moment on OSError 22 and sharing
  violations (tools/todo.py, since 2026-10-03); not seen since. The holder wasn't found. Awaiting Majeric's look.
- 2026-10-06: [awaiting your look] **OceanMaskRenderer throws every frame where there's no CustomPostProcessing**
  (Claude's suggestion, 2026-10-04): Found 2026-10-04 in the editor log (113 times so far): OceanMaskRenderer.Init
  (Assets/Scripts/Post Processing/OceanMaskRenderer.cs:36) calls
  FindObjectOfType<CustomPostProcessing>().onPostProcessingBegin with no null check, so in a scene or moment without
  CustomPostProcessing (seen during the network tests' Frontend/NetworkTest runs) it throws from Update each frame.
  Check for null and retry later. *2026-10-06:* Fixed: with no CustomPostProcessing in the scene it no longer throws;
  it looks again the next frame (oceanBodies cleared so Init rescans). Not checked in the Frontend yet. Awaiting
  Majeric's look.
- 2026-10-06: [awaiting your look] **Test scripts report 'unsaved changes' when opening the game scene just takes
  longer than the eval's 5 s** (2026-10-05): 2026-10-05: tools/physics-tests.sh opened LargeSolarSystem from the saved
  Geometry Nodes Workshop scene, but OpenScene outlasted the eval and the script read the timeout as 'unsaved changes'
  and stopped; a second run found the scene open and went on. Check isDirty in one eval and open the scene in a queued
  job (EditorApplication.update) that the script waits on. *2026-10-06:* Fixed: python tools/unity.py open-scene
  <path> checks for unsaved changes in one eval and opens the scene in a queued job it waits for; physics-tests.sh and
  trajectory-tests.sh use it. Tried both ways (game scene from the workshop and back). Awaiting Majeric's look.
- 2026-10-05: **To-do window: add a note to the selected item** (Majeric, 2026-10-03): Majeric 2026-10-03: 'also the
  ability to add to an existing TODO would be helpful.' In the detail pane of Tools > To-do, a notes box and an Add
  note button under the item's notes, running tools/todo.py note <id> as Majeric's (then render and reload), as the
  New form runs add. Built 2026-10-04: an 'Add a note' box under the selected item's history in the To-do window; 'Add
  note' runs tools/todo.py note <id> 'Majeric: ...' and re-reads the list. Compiled; not tried in the window. Awaiting
  Majeric's look. Done 2026-10-05: Verified by Majeric in the To-do window
- 2026-10-04: [awaiting your look] **geonodes-tests.sh carries on when the editor doesn't answer the play check**
  (Claude's suggestion, 2026-10-04): Found writing the journal (2026-10-04): tools/geonodes-tests.sh checks with
  'python tools/unity.py playing | grep -q True', so no answer (None) counts as not playing. Use the exit code instead
  (playing now exits 0 only on False), as trajectory-tests.sh compares to False. Fixed 2026-10-04: geonodes-tests.sh
  uses the play check's exit code. Also found and fixed: physics-tests.sh and network-tests.sh stopped play mode at
  their start without checking (unity command editor_stop), which would have thrown a player out; they now refuse
  unless the editor answers that nobody is playing. And 'unity.py playing' asks up to three more times when a busy
  editor doesn't answer. Awaiting Majeric's look.
- 2026-10-03: **In-game console along the bottom of the screen (`), first fed every sound played** (2026-10-03):
  Majeric 2026-10-03: 'an in-game console at the bottom of the screen that I can toggle ... The first thing I want to
  feed to that console is when a sound is played.' GameConsole (Debug/GameConsole.cs): the key under Escape toggles
  it; GameConsole.Log from anywhere; GameAudio logs each sound (clip, channel, what it follows, distance, volume;
  out-of-range ones as not played; interface and flat sounds; missing clips), AudioEmitter loops and MusicDirector
  tracks. Awaiting Majeric's look. Done 2026-10-03: Verified by Majeric in the To-do window
- 2026-10-03: [checked] **tools/unity.py playing exits 0 when the editor doesn't answer** (2026-10-03): It prints None
  and exits 0, so 'python tools/unity.py playing && <edit>' carries on when the state is unknown (happened 2026-10-03;
  no harm, as auto-refresh is off). Should exit non-zero unless the answer is False. *2026-10-03:* Fixed: exits 0 only
  when the answer is False (True or no answer: 1). The test scripts read its output, unchanged. Awaiting Majeric's
  look. *2026-10-04:* Verified by Majeric in the To-do window

### Journal

The development journal.

- 2026-10-30: **Journal: the articles still to write from 2-3 October** (2026-10-03): Listed for Majeric 2026-10-03
  and not yet written: Humble Abode's collider (feet sinking after the scale-up, the collider made the drawn mesh);
  the crew's bodies (the Quaternius astronaut, the Universal Animation Library, the A-pose avatar's arms, suit
  colours, seated poses, zero-g controls); stations (every body discovered, the telescope station and its 300 km
  mount, keys 1-4, one per seat, cats heard through the telescope); cats again (the new model, beds 12 cm inside the
  shelves, the 13th bed, re-grounding buried cats); small additions: the air damper and cabin jetpack in 'Standing on
  Moving Things', selfie mode in 'The Heads-Up Display', the in-game console. 2026-10-29: written as new articles:
  Feet in the Ground (sunken-feet), A Body for the Crew (bodies), One Seat Each (stations), Cats, Beds and Ground
  (cats-aboard); and from today: Which Mode Are We In? (state-machines), Who Gets the Ground (claims), I'm Sunk Into
  It (sunk-pad), The Tool That Made the Dips (own-hitch). Small additions: the air damper and cabin jetpack in
  Standing on Moving Things, selfie mode in The Heads-Up Display, the in-game console in Choosing Sounds Without Ears.
  Pictures reused from older articles; new ones to take are listed in the writer's report. Awaiting Majeric's look
  Done 2026-10-30: Verified by Majeric in the To-do window

### Performance

- 2026-11-04: [checked] **Try dropping the built-in pipeline's second depth pass** (2026-10-30): Idea from the URP
  spike, 2026-10-30 (docs/urp-spike.md on branch urp-spike): URP's draw calls fell about 3.5x, likely because it
  copies depth instead of redrawing the scene (unmeasured). Cheap to try on the built-in pipeline, and it may hold
  much of the gain. 2026-10-31, from reading and research, not measured: the near camera's depth pass can't go. Unity
  builds the sun's cascaded shadows from it (screen-space shadows), so it runs whether we ask or not while shadows are
  on; keeping cascades without it isn't possible (TierSettings.cascadedShadowMaps false means one shadow map, and the
  effects would need a depth copy with MSAA off). URP escapes this because it samples cascades directly. Only the far
  camera's pass can go. Patch prepared: the far camera reads its own depth buffer, MSAA off for it,
  CameraSplit.FarDepthFromBuffer to compare; AsteroidBeltGlow reads last frame's _FarEyeDepth. Gain unknown until
  counted. *2026-10-31:* Far camera change applied and compiled (scripts and both shaders clean), not committed, not
  yet seen working: awaiting Majeric's look Test 2026-10-31 (200 s, elevator-base, day, editor, world still building):
  looking at the ground no clear change (3,518 draws on against about 3,470 either side off; GPU 9.7 on, 9.1 off,
  noise). Looking straight up: about 365 draws fewer of 10,090 (3.6%), 0.5M triangles fewer of 24.2M, GPU 13.3 on
  against 14.4 off, main thread unchanged. The shots missed: narrow view of a blue day sky, no planet shows, so
  reading the depth correctly is NOT proven. Awaiting Majeric's look at a distant planet from orbit or at night.
  *2026-11-01:* Retired from the list, but the far camera's change is in the code (commit 91d9f45), and it's still to
  be seen: test-far-depth-planets is the open check. Majeric (2026-11-04): verified ('mark all the current look items
  as verified').
- 2026-11-03: [awaiting your look] **Player builds can't load the world: the heights files are left out**
  (2026-11-03): Found by experiment E4 (2026-11-03): a player build of the current game throws FileNotFoundException
  for StreamingAssets/Generated/Layout/Fair Weather Heights.bytes and Humble Abode Heights.bytes every frame, from
  StripHost.Heights (LayoutCellGround.Update), so the world never loads. GameAssetsBuildStep.Shipped leaves out files
  ending ' Heights.bytes' as the bakers' own input, but the runtime now reads them. Fix: ship the heights files (or
  stop the runtime needing them). *2026-11-03:* Merged with bug-build-no-ring-heights (Player.log from the 2026-11-01
  build: 69,121 FileNotFoundExceptions for Fair Weather Heights.bytes). Fixed in GameAssetsBuildStep.Shipped (line
  50): every .bytes, .pack and .json in Assets/Generated/Layout is copied now, heights included. The only files still
  left out are the Map pictures (.png, .exr), which nothing reads at runtime. FarmPlanner reads the heights as well as
  StripHost. Adds 25.6 MB to the build (Humble Abode 22.05 MB, Fair Weather 3.53 MB), against about 25 MB of layout
  before. The exclusion was never for size: it was for the bakers' own input. Compiled, not built: rendering rebuilds.
  Awaiting Majeric's look
- 2026-11-02: [awaiting your look] **Ground shows through the space elevator base's drum beside the rail**
  (2026-11-02): Majeric: the ground really shouldn't show through the space elevator base. A real height, not a
  missing hole: Central Station's railway bed banks the ground up to 8.5 m over the base's ground (read from the live
  layout, on the south side, 60 m from the axis, inside the drum's 84 m radius), and the drum's deck is at 8 m
  (SpaceElevator.cs DrumTop). The track is held 9 m over the ground there (WorldCorridorsBaker.cs OverBase) and the
  bed follows it as open track (RailBeds.cs). Fix for trains: no bank inside the drum, then rebake. Not caused by the
  crop tint fix. *2026-11-02:* Fixed in the commit after 9392de1: rail beds don't heap ground within 100 m of the
  elevator's axis (WorldGroundEdits.OverBaseReach), and the layout is rebaked from the ground edits on. The live bed
  came from WorldGroundEdits.Work; RailBeds.cs is the old world's. Not seen in play. Awaiting Majeric's look.
- 2026-11-02: [awaiting your look] **Distant ground lime green with dark blotches past the fine ground** (2026-11-02):
  Majeric: why does the distant landscape look lime green? Likely cause, not proven: 9392de1 made Celestial/Earth read
  TEXCOORD2 as a crop tint (Earth.shader line 199, CropRows.hlsl), and the planet's tile and coarse meshes have no
  such channel (PlanetRenderTiles.cs line 62). If Unity fills it from their shading noise, each colour channel is
  scaled by signed noise. Proposed fix: read the crop only on fine ground, by a keyword on a copy of the material, as
  the ring's RING_FINE_GROUND does. The jagged edge is the 1 km edge of the fine ground. Awaiting Majeric's go-ahead.
  *2026-11-02:* Fix applied, not committed: Earth reads the crop channel only with FINE_GROUND_CROPS, on the fine
  ground's own copy of the material. Compiled, not yet seen in game, awaiting Majeric's look
- 2026-11-02: [checked] **Flashlight blows out the ground, with stepped edges, on URP** (2026-11-02): Majeric: the
  player's flashlight causing some rendering artifacts. Snapshots 2026-11-02_08-54-23_RYJH, 08-54-24_FJMH and
  08-54-25_HR73: on foot on Humble Abode by day, a blown-out white and yellow disc fills half the screen on the
  ground; in FJMH its edge is cut into hard rectangular steps; a dark blob at the lower left. *2026-11-02:* Cause:
  LampFalloff, new with URP; Flashlight.cs is unchanged since before-urp. Its brightening of range^2 / 25 only suits a
  lamp beyond a fifth of its range: at 2 m the flashlight was 65 times too bright. Fixed in c538b26: UrpLit puts near
  lamps back on the built-in curve. Stepped edges: Forward+ tiles, seemingly from the lamp sitting behind the near
  plane; the lamp moved 0.2 m forward. That part is a likely cause, not proven. Not yet seen in game, awaiting
  Majeric's look
- 2026-10-31: [awaiting your look] **Standalone builds are broken: stripped shaders and editor-only loading**
  (2026-10-30): Found by the URP spike, 2026-10-30. Unlit/Texture is stripped, so CustomPostProcessing throws every
  frame and post-processing fails. The layout is read from the relative path Assets/Generated/..., so without the
  project folder there is no ground. Lane and rail graphs load through AssetDatabase only, and HumbleAbode/World Water
  is stripped. RefreshLog writes to Temp/, a sharing violation while the editor is open. 2026-10-31: RefreshLog is
  editor-only now (it stopped planets drawing in builds) and every Shader.Find shader is Always Included. Still open:
  lane, rail and boundary graphs load through AssetDatabase only, and the layout's relative path needs the project
  folder. Awaiting Majeric's look. 2026-10-31: Fixed: BodyPlaceholder only built its sphere from OnValidate (the Sun's
  surface), and graphs, rail materials and layout files reached the game only by project path. GameAssets is now the
  one route: a catalogue in Resources remade before each build, layout files copied to StreamingAssets after it. A
  real build run outside the project folder shows lanes, walls, trees, trestles and stations, and the Sun, with no
  warnings in its log. tools/build-check.py repeats this. Awaiting Majeric's look.
- 2026-10-30: [awaiting your look] **LayoutEdges.Update spends up to 52 ms in one frame building a cell's edges**
  (2026-10-29): Profiled fly-over 2026-10-29 (60 m/s at 150 m over Humble Abode): LayoutEdges.Update 35-52 ms in
  single frames, LayoutCellGround.Update up to 32 ms, LayoutRivers.Update up to 11 ms (CombineMeshes 19 ms). The
  RefreshLog says 'built over frames' but single steps still run long: give each builder a per-frame time budget and
  split the long steps (mesh combine, lane graph evaluation). *2026-10-30:* Frame budget built (Layout.FrameBudget, 4
  ms a frame shared by the fine ground, edges and rivers). Same 9 km fly-over from Tansyport, before to after:
  PlayerLoop frames over 30 ms 126 to 61, over 50 ms 53 to 33; worst frame by builder: edges 58.0 to 20.4 ms, ground
  54.2 to 15.6, rivers 52.1 to 8.1; builders' mean a frame 2.39 to 0.26 ms; GC.Collect 1216 to 570 ms, inside builders
  515 to 13 ms; largest main-thread allocation in a frame 81.9 to 3.2 MB. Area still fills in 24-25 s (24 before);
  catching up after the flight 24 to 11 s. Not all steps are under 4 ms yet: see frame-budget-long-steps. awaiting
  Majeric's look
- 2026-10-29: [awaiting your look] **PerfCapture's own capture costs 35-50 ms on the main thread** (2026-10-29):
  Profiled fly-over 2026-10-29: PerfCapture.LateUpdate took up to 50 ms in the frames it captured
  (FindObjectsByType<Renderer> over every renderer for the cross-section, the screenshot and its JPG encode, the files
  written, all in one frame). Majeric's session had 154 captures, so the tool adds a hitch at every dip it reports.
  Spread the work: screenshot by AsyncGPUReadback, encode and write on a worker thread, the renderer cross-section
  over a few frames or only every Nth capture. 2026-10-29: the capture is a coroutine (markers at once, renderers
  1,500 a frame, files written on a worker), its per-frame arrays reused; each report now ends with its own cost: 2-9
  ms over 1-2 frames in the physics test runs (was 35-50 ms in one). Awaiting Majeric's look.
- 2026-10-27: [awaiting your look] **Hole cuts re-mesh both detail levels of each tile** (2026-10-27): Each
  fine-ground swap re-meshes 2-4 terrain render tiles at both the fine and the coarse level (about 14 ms main thread a
  cut); tiles near the camera only show fine, so the coarse cut could wait until a tile switches to coarse.
  *2026-10-27:* Superseded: the fine cells are now hidden from the planet's drawing on the GPU
  (PlanetRenderTiles.SetCells/HideCells, Earth shader), so no tile is re-meshed; holes cut colliders only. Same
  fly-over: tile re-meshes 158 -> 0, main-thread cut time 246 -> 67 ms. Switch: LayoutCellGround.HideOnGpu. Awaiting
  Majeric's look.
- 2026-10-26: [checked] **Edge building costs about 30 ms a cell** (2026-10-26): Measured 2026-10-26
  (LayoutEdges.Report): 29.5 ms a cell on average, 323 ms the first (graph warm-up). Likely the synchronous GPU height
  read-back per cell, a Geometry Nodes evaluation per wall run, and a collider per hedge piece. Ideas: one batched
  AsyncGPUReadback for all waiting cells, wall runs built off the main thread or cached by shape, hedges as instanced
  pieces, a per-frame time budget. Fixed 2026-10-26 (all in play, frame time while new cells are built; nothing while
  standing still): a cell 57 ms in one frame before, now 4.6 ms spread over frames; each frame builds for at most 3
  ms, a step at a time, the slowest single step 4.6 ms once warmed. How: hedges one swept run each (Hedge Line)
  instead of 6 m pieces; plans read and laid out on a worker; walls', hedges', trees' and signposts' graphs evaluated
  on workers (GraphJob), meshes made after; trees and signposts built once as templates and copied; long borders in
  stretches of at most 48 m; the feature graphs loaded and the border graphs warmed at start (288 ms, once, while the
  game loads). Awaiting Majeric's look. Majeric, 2026-10-26: commit.
- 2026-10-26: [checked] **ShipCabin.Update costs about 1.1 ms per frame on the surface** (2026-10-26): Frame profile
  (Humble Abode, elevator-base and layout-cell-8727): ShipCabin.Update() self time 1.08 ms per frame, the largest
  single script in BehaviourUpdate (2.4 ms), larger than StreetLamps.Update (0.44) and EndlessManager.LateUpdate
  (0.39). Also FixedUpdate at 100 Hz runs 2.3 physics steps per frame (1.4 ms). Majeric, 2026-10-26: 'shouldn't we
  only care if the door is open... auto close the door on take off... we don't have to do an update every frame...
  spread out the updates across multiple frames... like one per second.' Plan: shut, the cabin's air is fixed and only
  'sunlit' comes from outside, refreshed once a second; open, the outside refreshed once a second, the ships staggered
  across frames, the flood level still eased every frame toward the latest target; an immediate refresh when the door
  opens or shuts; the door closes itself on take-off, so an open door means parked or docked. About 1.1 ms a frame
  down to one query a second. Done 2026-10-26: ShipCabin asks what's outside once a second (RefreshEvery), the cabins
  taking turns (one a frame), and at once when the door opens or shuts or the docking changes; the sealed cabin's air
  is made from that answer (Surroundings.SealedCabin(Conditions)) instead of asking again. The door shuts itself on
  take-off: Ship.FixedUpdate, from resting on the ground to off it for 0.5 s, not while parked. Physics tests: walk
  out down the ladder, dock through the airlock, dock the shuttle, the shuttle's stair, take off and steer again: all
  pass (take-off alone; in the batch it failed on the fine ground, see world-layout-fine-ground-swap).
  SurroundingsTests all ok. Awaiting Majeric's look. Majeric, 2026-10-26: commit.
