# To-do

Generated from todo.json by tools/todo.py; edit with the tool (`python tools/todo.py --help`), not by hand.

The working list. New suggestions are added here rather than done at once; work always continues on the item at the
top. Order is by priority (the user can move anything up). Done items move to the bottom with the date.

## Now

- Waiting on the user: a look at tonight's work, then a commit; permission to delete the old uGUI objects from the
  LargeSolarSystem scene; the multiplayer go-ahead (stage 0 needs no downloads).
- Tonight's order (user, 2026-09-28): the list from easy to effortful.

## Next

1. **Fair Weather: finishing phase 2** (the solarpunk pass; plan in docs/fair-weather/procedural-plan.md). Done so
   far: the building kit, plants on buildings, bounce light, paths not roads, transitions, landmarks, furniture, the
   machine beneath, kiosks and canopies, skylight on the terrain, planted rims on domes and depots, validation. Left:
   - **1a. District identity** [decided] (*needs Majeric's direction*): what makes each district its own place:
     purpose (civic core, residential, farms and depots, research), a palette per district (accent colours, glass
     tint, planting species), height and density, facade rhythm, an older core near the first station. Majeric
     (2026-09-29): all four: purpose (civic core, residential, farms and depots, research), a palette per district,
     height and density (dense core, lower villages out), and age (older denser core near the first station).
   - **1b. Planted rims on more building types** [look]: towers' crowns, mid-rise terraces, villas, civic halls, farm
     buildings (domes and depots are done), feeding more planting spots to the ecology. Planted rims added
     (2026-09-29): tower ring crowns, mid-rise and crescent roofs, villa roofs, civic hall roofs; planted beds round
     barns, sheds, summit huts, greenhouses and silos. Planting spots on buildings 2,011 -> 4,311. Buildings and
     everything downstream regenerated.
   - **1d. Validation follow-ups** (validation.txt): 39 paths steeper than 1 in 8 (the worst, two mountain trails,
     need switchbacks or stairs); 4 small walkways cut off from the network (two mountain trails, an orchard track, a
     footbridge); 1,107 plots that didn't fit, mostly villas and hangars (plan fewer, or fit them better). Progress
     (2026-09-29): mountain paths now start from the nearest way (both were cut off) and search wider with every
     corner kept. Mount Harting Path is joined and no longer among the steep paths; cut-off ways 4 -> 2 (an orchard
     track and a footbridge, 74 m and 60 m); main network 48.4 -> 49.0 km of 49.2. Holly Edge Path is joined but its
     peak is steeper than walkable from every side (200 m up over about 100 m): it needs stairs. Plots that don't fit
     (1,107) still to do. Plots (2026-09-29): the 1,107 were mostly search attempts (villas tried every 6 m along
     streets, hangars at up to 36 spots per pad), each counted as a failure even when the next spot fitted. Now only
     unmet demand counts: 128 (92 optional villas round close ends, 10 farmyards, 7 playgrounds, 5 civic halls, 5 pads
     with no hangar, 4 sports fields). Left for 1d: stairs for Holly Edge, the two short cut-off ways, and room for
     the 5 hangars and the farmyards.
   - **1e. Gaps in the skywalk's railing** [checked]: The skywalk's glass railing has no gap where a link from a
     building meets it. Fixed (2026-09-29): FairWeatherStructures.Way sweeps a skywalk's railings along a copy of the
     way with points at each link join's gap ends (3.1 m) and leaves the gap out on the building's side; checked at
     two of the 18 links.
   - **1f. More life** [decided] (plan's next step 3): boats moving on the lakes and canal, water in the fountains,
     the monorail's sound (the audio system can carry it now). The plan also says "people", against the brief's "no
     people, no bicycles": *Majeric to decide*. Majeric (2026-09-29): traces of people. No figures, but signs they
     left in a hurry: belongings, open doors, a café table set for two.
   - **1g. Interiors and access** (next step 4): lobbies behind the doors, stairs and lifts from the station
     platforms, landings where the skywalks enter the towers. Majeric (2026-09-29): stations only for this pass:
     stairs and lifts from the platforms and the skywalk landings; no building interiors yet. Done: stairs from each
     station bridge's top to the ground on both banks (16 flights, as steep as the pads' stairs, their feet joined to
     the paths); before, the only way down was the 1 in 12 ramp, about 180 m. Still to do: lifts (a moving platform
     the astronaut rides, like the monorail cars, with a physics test) and landings where the skywalks' link bridges
     meet the towers. Landings done (2026-09-29): each skywalk link bridge now ends on a 4.6 m wide, 2.4 m deep
     landing in front of the tower's door, railed in glass. Left: lifts.
   - **1h. Performance** [look] (next step 5): simpler far chunks of the town (glass bands and slabs as plain boxes
     beyond 1 km) and a budget check at the busiest spot, a city centre at night. 2026-09-29 (agent-built, installed):
     a far level of detail for the town's chunks and the raised ways, swapped per camera beyond 1 km (back inside 900
     m); same shapes, fewer faces, lit windows kept; colliders stay on the full mesh. Town 689k triangles in full,
     182k far; the busiest chunk 39,900 to 9,568. From the ground it looks the same.
     FairWeatherBudget.Report()/Busiest()/At()/Table() for the budget check (whole frame at the spawn: 5.7M triangles,
     about 1,760 draw calls, mostly trees and props: the next place to save). Loading builds the town twice.

3. **Multiplayer networking** [blocked] (Majeric, 2026-09-27): First decide which networking framework suits this kind
   of physics simulation (n-body orbits, a spinning habitat, floating origin, rideable vehicles), then add it. *Plan
   reviewed by Fable 2026-09-28 (docs/multiplayer-plan.md): host-owned body snapshots, a step clock, frame-relative
   states only, a package-free stage 0 first; scoped by Fable (docs/multiplayer-scope.md): about 37-56 working days
   (stage 0 alone 11-15), ~30 files; not started.* *Decided (2026-09-28, docs/multiplayer-plan.md):* Netcode for
   GameObjects with Unity Transport and Relay, each player owning their own astronaut and ship, states sent in a
   body's turning frame, one shared clock. *Waiting on the user's go-ahead to download the packages* before stage 1.

4. **Builder scenes for procedural elements** (Majeric, 2026-09-27): Idea. Like the Planet Workshop, each procedural
   element (buildings and the town grammar, trees and foliage, the solar array, paths and structures, terrain
   texturing, clouds) gets its own scene with tuning controls, so it can be iterated on alone without loading the
   solar system. *First one done (2026-09-28):* the Building Workshop (`BuildingWorkshop.cs`, scene
   Assets/Scenes/BuildingWorkshop.unity, Tools > Fair Weather > Building Workshop): any form, size, floors, seed, turn
   and day or night, rebuilt live, with markers where the grammar asks for plants. Next in the same pattern: trees and
   foliage, the solar array, paths and structures, terrain texturing (clouds already have the Planet Workshop).
   2026-09-29: second workshop done: the Solar Array Workshop (SolarArrayWorkshop.cs, scene
   Assets/Scenes/SolarArrayWorkshop.unity, Tools > Fair Weather > Solar Array Workshop): the flower head, boom and
   elbow rebuilt live from petals, radii, cup and boom length, facing the scene's sun, starting from Fair Weather's
   own numbers and materials. SolarArray's mesh builders are now static so both use them. Next: trees and foliage (the
   ecology's layout rather than shapes, since the trees are CC0 models), paths and structures, terrain texturing,
   clouds.

5. **Ride the space elevator** [look] (Majeric, 2026-09-28): today the dock is only somewhere to land, and the
   climbers are scenery. Make a climber rideable between the base and the dock, like the monorail cars (kinematic, an
   `IRotatingFrame`), with a place to board at the base, so you can park the ship at the dock and ride down. Majeric
   (2026-09-29): the car should be mostly glass, with seats, so riders can look around at the view on the way. Cars
   run along one side of the tether, so two cars passing each other don't collide. The top station is an interior
   station that the car enters from below. 2026-09-29 (agent-built, installed; physics suite: 'Ride the space
   elevator' passes: 8,025 m in 175 s, up to 130 m/s, rider moved 0.00 m in the car): two glass cars (white frame,
   clear glass, two seats facing out, a lit ride panel, sliding door), one on each face of the ribbon so they pass;
   kinematic, moved by time up the tether turning with the planet; braking into the top gently for the weak pull. F at
   the ride panel sends the car after 8 s; F at the call post by each platform door calls it. Seats like ship
   stations, with mouse-look. A round glass station house at the base (on the base's roof, with a ramp) and one on the
   dock that the car rises into from below; the dock is hollow for the shaft. The old climbers and the base spire are
   gone. Not yet: saving while in a car, the airlock (5a).
   - **5a. Airlock docking at the elevator station** [look] (Majeric, 2026-09-29): The airlock mechanic starts here
     (Fair Weather's control centre later). Docking is a piloting alignment: switch to docking cameras and use the
     controls to line the ship up with the airlock. Once aligned, the airlock extends and locks onto the ship's iris
     door, the ship is anchored, and a green light turns on. 2026-09-29 (agent-built, installed, NOT committed until
     Majeric tries it): V near a port for the docking camera (looks aft from the tail; controls follow the camera,
     thrust at 5%) with an alignment ring and a Docking panel; latches within 2 m, 0.3 m, 2 degrees, 0.2 m/s with
     thrusters off; ship anchored, the collar extends 3 s and locks onto the iris; lamp red, amber, green; K (or
     thrust) undocks. A glass vestibule north of the top station house, with a ramp up to the collar's level; station
     air inside (PressurisedVolumes), so the cabin reads 'Cabin open: Station air'. Test 'Dock through the airlock'
     passes alone. Questions: doors on the house's open east/west archways, or only the vestibule pressurised? The
     test notes a 4.96 m offset as the collar starts out: check the ship doesn't jump when drawn square. Saves don't
     record docking.
   - **5b. Elevator station lights and arrivals sign** (Majeric, 2026-09-29): Majeric: the space elevator's stations
     need some lights, and a sign with a countdown to when the next car arrives. Real light sources only (lamps in the
     station house that light it), and the sign reads the car's schedule. Lights done, awaiting Majeric's look
     (2026-09-29): both station houses have a ring of eight round lamp fittings under the roof, four with real point
     lights (cool white, 18 m reach, intensity 1.6), and each car has a real light under each ceiling strip (8 m,
     1.2). On day and night. Still to do: the arrivals countdown sign. Majeric (2026-09-30): make the arrivals sign
     one of those cylindrical holographic signs (a glowing, slightly flickering cylinder of text turning above the
     platform, readable from any side). Still waiting on Majeric's choice: a timetable, or on demand.
   - **5c. Departure countdown in the car** (Majeric, 2026-09-29): Majeric: the elevator car should show a countdown
     of how long it's staying at the station before it leaves (on the ride panel or a display inside the car).
   - **5d. A sister station on the ground to get out at** (Majeric, 2026-09-29): Majeric: a ground station matching
     the top one, where you ride down to and walk out. No airlock (it's in the air). Today's base station house on the
     base's roof, with its ramp, is the starting point: make it the same kind of station as the top, and a clear way
     out to the ground.

6. **Decoration pass on Humble Abode, like Fair Weather's** (Majeric, 2026-09-28): towns, forests, fields, paths and
   props on the planet's surface, reusing Fair Weather's generator (the eight levels: land use, ground, ways, plots,
   buildings, trees, life, drawing) and its building grammar. Humble Abode only (confirmed by the user). The main work
   is swapping the generator's ring space (`RingSpace`) for a sphere's: lat/long cells on a curved surface, terrain
   heights and slopes from the planet's own shape, the sea level as the coast, and levels of detail and streaming for
   a whole planet rather than one ring. *2026-09-29:* Plan written: docs/humble-abode-decoration-plan.md (corridors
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
   base. Not hooked into WildScatter or the towns yet.

8. **Fair Weather's control station** (Majeric, 2026-09-28): the hub at the centre becomes the station's control
   station, with a docking port for the ship, and an elevator up one of the spindles from the ring floor to it.

11. **An asteroid belt** [look] (Majeric, 2026-09-28): Performance is the open question. Original plan: Plan: the
    asteroids aren't n-body bodies. Each follows a fixed Kepler orbit (a function of time, like the monorail), so
    thousands cost no physics. A compute shader places them each frame and they're drawn with GPU instancing
    (`RenderMeshIndirect`): a few procedural rock meshes, points or tiny billboards in the far camera. Only the
    handful within a few km of the ship become real objects with colliders, made from the same orbits, so they can be
    landed on. A few big ones could be real n-body bodies. Placement: the gap between Humble Abode (980 km) and
    Watchful Eye (1,860 km), clear of both planets' Hill spheres, checked with the orbit tools for stability. Look:
    stylised like the rest of the system, not realistic (user: real planets aren't this tiny either). Dense enough to
    read as a band from anywhere, with clumps, gaps and a mix of sizes from gravel to hills, so flying through it
    feels like being in it. *First pass in (helper agent):* `Assets/Scripts/Game/Asteroids/*`,
    `Assets/Resources/Asteroids/*`: 40,000 rocks on fixed Kepler orbits between 1,286 and 1,534 km from the sun
    (families checked clear of Humble Abode's and Cyclops's reach; Cyclops's 2:1 gap at 1,418 km), a compute shader
    sorting them into mesh / coarse / dot piles drawn with RenderMeshIndirect, gravel round the camera, up to 40 real
    rocks with colliders and gravity near the ship, 14 hills of 2.5-4.5 km. Works: the real rocks (landed beside one,
    lit by the sun) and the GPU draw. *Next:* it looks far too sparse (a few faint dots): tune density, dot brightness
    and gravel so it reads as a band; the astronaut doesn't stand upright on a rock, the ship can't park on one
    (IRotatingFrame needs a CelestialBody); a "land on an asteroid" physics test. Majeric asked whether the big rocks
    can be targeted by the telescope: needs a general target type in the HUD/charts/autopilot (not only
    CelestialBody). Tuning pass (2026-09-29): 150,000 rocks, faint ones drawn (min coverage 0.004), dots twice as
    bright, 12,000 gravel stones: from inside, 2,055 dots and 133 meshes drawn, but 1-2 px dots read as more stars,
    not a band. Next: a soft glow along the belt (a zodiacal-light-like band, lit by the sun) under the dots so it
    reads from afar; bigger soft dots up close. Note: the compute sorts rocks for the main camera only, so review
    captures from elsewhere show nothing (make it per camera, or give SceneCapture a hook). Glow band in (2026-09-29,
    AsteroidBeltGlow.shader): a sun-lit, ray-marched dusty band following the belt's profile and gaps, depth-aware,
    split at the 95 km seam, fading inside the belt; softer, lit dots that grow when bright; placement per camera so
    review captures show the belt. glowStrength 0.05. Reads as a band edge-on and from Humble Abode, a faint ring from
    above. Majeric (2026-09-29): the belt is cool; the band gives a sense of the solar plane the game was missing. Too
    many 'Belt hill' targets. Majeric (2026-09-29): fewer hills to target, generated the same way as Tumbling Bean (a
    real small body). The rest of the belt's rocks should always be smaller than the ship: window dressing. Later,
    with ship damage: local physics for the decorative rocks near the ship, dropped once you leave the area.
    2026-09-29 (agent-built, installed and checked in play): 5 hills instead of 14, each a procedural body made with
    Tumbling Bean's generator and settings (own seed each), moving on its family's fixed orbit as a kinematic body
    with a collider, still a target; not an n-body body, since Cyclops would scatter it. Every other rock is now 1-6 m
    in radius (at most 12 m across, under the 15 m ship); proxies within 600 m. To check in play: landing and walking
    on a hill, the hold point off it, the band's look with the smaller rocks (glowStrength if faint), the load hitch,
    and whether the hills' Tumbling Bean colours clash with the grey-brown rubble.

15. **Audio** [now] (Majeric, 2026-09-28): The game is silent. Candidate packs (user's list): Kenney Sci-Fi Sounds
    (CC0), 60 CC0 Sci-Fi SFX (CC0), Space Flight Sound Effects (CC0), Spaceship Cockpit Ambience (CC0, Freesound),
    Owlish Media Sound Effects Pack (CC0), Sci-Fi Ship Voices (CC0, itch.io), JC Sounds Sci-Fi Vol. 1 (CC BY 4.0),
    Little Robot Electric SFX (CC BY 3.0), 12 Ambient Machine Sounds (CC BY 3.0), UI Sound Effects Pack (CC BY 3.0),
    Ambient Sound Effects (CC BY 4.0). CC BY packs need credits (journal's credits page). Then: an audio manager with
    mixer groups (ambience, ship, suit, UI, voice), ship engine and thrusters, cockpit ambience, footsteps by surface,
    UI sounds on the UI Toolkit screens, the ship computer's voice. *Downloaded 2026-09-28 (user's OK)* to
    `D:\Github\Heliopause-Audio` (outside the project, so Unity doesn't import 780 MB of raw WAVs; copy in only what's
    used, compressed): Kenney Sci-Fi Sounds (73, CC0), 60 CC0 Sci-Fi SFX (60, CC0), Space Flight Sound Effects (15
    long WAVs, 590 MB, CC0), Owlish Media Sound Effects Pack (161, CC0), JC Sounds Sci-Fi Pack Vol 1 (47, CC BY 4.0:
    credit "JC Sounds" on the journal's credits page when used). Spaceship Cockpit Ambience is on Freesound (needs a
    signed-in download; the user can fetch it). Music (user's pick, all CC0, downloaded 2026-09-28, in
    `Assets/Audio/Music`): Exploration Theme (Cleyton Kauffman), Magic Space (CodeManu), Safe Space (Tsorthan Grove),
    Claimed by the Void (vitalezzz, loop), Dark Sci-Fi Audio Pack (SRG774: airy, sector, pulse, title, transmission,
    urgent, hover, victory). *In progress:* an audio manager with music and SFX volumes in Settings (helper agent);
    *done:* a catalogue of all 356 SFX with labels, stats and spectrograms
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
    picks save to catalogue/picks.json like the rest. Waiting on Majeric's picks.

18. **Stations too close to pick the one you mean** [look] (Majeric, 2026-09-29): The cabin's layout puts the stations
    close enough together that aiming at one can pick up another by accident. Options: tighter interaction cone and
    range, prefer the station you're facing most directly, or space the stations apart in the ship model
    (build_ship.py). Majeric (2026-09-29): space the stations out more evenly in the cabin (rebuild the ship model),
    rather than changing how aiming picks one. Done (2026-09-29): the side stations moved so the four seats are about
    3 m apart down the cabin (pilot about -6.4, telescope -3.4 port, comms -0.3 starboard, engineering 3.3 starboard;
    ship metres, nose -Y). Before, the telescope sat 0.35 m behind the pilot's seat back with comms close by. Rebuilt
    in Blender (build_ship.py step2), re-exported, prefab rebuilt; physics suite 11/11, one zone in reach at each
    seat.

19. **Snapshot key for feedback while playing** [look] (Majeric, 2026-09-29): A key that saves where the player is for
    Claude to read: position, the body and frame it's relative to, velocity, camera direction and FOV, ship state,
    what's targeted, plus a screenshot, written to a file under Temp. So a report like 'this looks wrong' comes with
    the exact spot to reproduce it from. Make it only when Majeric isn't playing (saving a script recompiles the
    running game). Done (2026-09-29): F8 while playing in the editor saves Snapshots/<date_time>.txt (position against
    the nearest body, Fair Weather ring coordinates, velocity, camera, ship state, target) and a .png of the game
    view. The Snapshots folder is outside Assets and ignored by git.

20. **Group the belt hills in the target list, like moons** [look] (Majeric, 2026-09-29): The belt hills crowd the
    Targets list. Group them the way moons are grouped under their planet: one 'Asteroid belt' entry that opens to its
    hills, and fewer hills overall. Done (2026-09-29): the target list shows one 'Asteroid belt' entry at the nearest
    hill's distance with the count of hills; a locked hill is listed under it. Tab treats the belt as one stop (its
    nearest hill); aim and click to lock another. Fewer hills, built like Tumbling Bean, stays on item 11.

21. **Debug jump: J to the targeted body** [look] (Majeric, 2026-09-29): Replace the number keys that jump to planets
    with: target a body, press J to jump to it (debug only). *2026-09-29:* Done: lock a body (Tab or click), then J
    jumps the piloted ship into orbit round it; Shift+J on foot stands you on its surface. The number keys no longer
    teleport. Debug tools must be on (Settings).

22. **Hull temperature inside the sun** [look] (Majeric, 2026-09-29): Inside the sun, the Flight panel's hull
    temperature should climb to 10,000 and then read something silly instead, like "OMG! It's REALLY HOT OUT THERE!"
    *2026-09-29:* Done: past 10,000 °C the hull (and suit) reading says "OMG! It's REALLY HOT OUT THERE!"

23. **Extend or retract the gangplank yourself** [look] (Majeric, 2026-09-29): Add an action (a key or a button by the
    door) to extend or retract the gangplank, instead of it only moving on its own when the ship parks. *2026-09-29:*
    Done: at any door button, P stows the gangplank or puts it back out (it only comes out while the ship is parked).
    The door prompt shows which.

24. **Modular procedural generation, with a hierarchy of dependencies** [now] (Majeric, 2026-09-29): Majeric wants the
    procedural generation modular, with a clear hierarchy of dependencies. Today (2026-09-29): Fair Weather's
    generator is already a graph of nodes, each with its level and what it depends on (land use, then terrain height
    and fields, networks, parcels, terrain surface, buildings, ecology, street props, validation), re-run from any
    node downstream and over any part of the ring. But inside, some nodes are large single classes: NetworkNode's
    builder does the monorail, stations, pads, bridges, streets, lanes, tracks, trails, loops and skywalks in one
    class, and TownGrammar holds every building form. Split those into smaller modules (one per network kind, one per
    building family) with their own dependencies, and apply the same pattern to Humble Abode's decoration pass (item
    6). 2026-09-29, first pass (type-checked outside Unity; not yet compiled in the editor or regenerated, because
    Fable has the editor): the network builder split into a layer table (each layer naming the layers it needs,
    checked at build) and themed files (Transit, Streets, Paths, Skywalks); the parcel builder the same (Cities,
    Suburbs, Country, Places); the building grammar split by family into partial files (Towers, Homes, Country, Civic,
    Machine, Props, Links). Order unchanged, so a regeneration should give byte-identical networks.json and
    parcels.json: that is the test. Unused PadRoads removed. Map: docs/fair-weather/generator-structure.md. Next: land
    use and ecology.

25. **Orbit Map: side view or tilt shading** (Claude's suggestion, 2026-09-29): The Orbit Map draws orbits from above,
    so a steeply tilted orbit (Fair Weather's, about 75 degrees) looks as if it crosses others it never comes near. A
    side view toggle, or shading each orbit by height above or below the plane, and a closest-approach readout between
    two picked bodies, would make that clear.

26. **Better tree placement on Humble Abode** [now] (Majeric, 2026-09-29): From research (2026-09-29: Horizon Zero
    Dawn's GPU placement, Poisson-disc sampling, Deussen et al. 1998 ecosystems, Williams et al. 2020 player study,
    measured forest patterns). Today the wild scatter throws random points per 100 m cell and keeps them by climate,
    density and a woods noise: no spacing, so trees can overlap and bunch. Steps, cheapest first: (1) a spacing rule
    by size: canopy trees at least a crown apart (jittered hex or Poisson-disc), bushes and ground plants in the gaps;
    (2) layers: canopy first, then shade plants under trees, shrubs in sun, grass in the open; (3) groves:
    single-species clusters (young woods) within evenly spaced old woods; (4) forest edges: a band of shrubs and small
    trees where woods meet open ground; (5) keep first-person walking gaps open (players rated uniform random higher
    at eye level).

27. **Investigate flyover solutions for tree levels of detail** (Majeric, 2026-09-29): Majeric (2026-09-29, flying
    over Humble Abode's new wild): the trees' levels of detail look awful from the air. Today the wild scatter
    (HumbleAbode/WildScatter.cs) swaps trees to crude stand-ins (Fair Weather's PrototypeBaker blob, cone and rock
    shapes, a flat stand-in material) past 220 m and stops drawing at 1,300 m, and fills nothing when the camera is
    above 1,500 m; distant trees also read pale (see the pale-mint bug). To investigate: octahedral or billboard
    impostors baked from the real models (per prototype, many view angles, lit correctly), cross-fading between levels
    instead of popping, a canopy layer (merged clumps per cell, like Fair Weather's HLOD) for the middle distance, and
    the forest's colour and roughness painted into the planet's own shading for the far view (so woods still read from
    orbit). Compare how other games handle flyovers (e.g. Horizon's placement, Microsoft Flight Simulator's trees,
    Unity's SpeedTree billboards).

28. **Organise the scene hierarchy into groups** (Majeric, 2026-09-29): Majeric (2026-09-29): give the scene hierarchy
    (LargeSolarSystem.unity and the runtime-built objects) some grouping and structure, without changing how anything
    behaves at runtime. Care points: objects found by name or path (transform.Find, GameObject.Find, Resources,
    tests), objects that must stay at the root (the floating origin's shifting, rigidbodies that mustn't gain a moving
    parent, DontDestroyOnLoad), execution order and anything that reads its parent (SpinHabitat children, the camera
    split's Far Camera). Use empty, unscaled, unrotated group objects at the origin so no world positions change;
    group the runtime-created roots too (Sky Light, Asteroid Belt, Wild, elevator cars, cats) under named holders.
    Check with the physics tests and a walk round each space afterwards.

32. **Saved camera views and snapshot revisits** (Majeric, 2026-09-30): Majeric (2026-09-30) asked whether positions
    are kept to revisit them in tests and screenshots. Today test sites are recomputed from landmarks each time
    (TestSites.cs) and F8 saves a snapshot (Snapshots/<date>.txt) that can't be replayed. Add: (1) a named camera view
    per test site (offset and look in the site's own frame) and TestSites.Shoot(site, path) so the same screenshot can
    be retaken after a change; (2) 'go to this F8 snapshot': read a snapshot's body, local position and state and put
    the ship and astronaut back there (local to the body, so it survives the planets moving), for revisiting spots
    Majeric reports.

33. **A flat Voronoi test scene, one region type per cell** (Majeric, 2026-09-30): Majeric (2026-09-30): a flat scene
    laid out as Voronoi cells with one region type in each (forest, grassland, meadow, orchard, scrub, marsh,
    mountain, tundra, beach, ice, ruins, a village, a town centre, a suburb, a stewardship post of each kind, the
    elevator base), for polishing and testing each type side by side without flying round Humble Abode. Reuse the
    land-use labels (HumbleAbode/LandUse.cs), the wild scatter's per-region cover (WildScatter.Land), and the landmark
    and settlement builders once they exist; a workshop scene like the Solar Array Workshop (flat ground, the real
    sun, day and night).

34. **Instanced batches: assumeuniformscaling to fill 1,023 per call** (Claude's suggestion, 2026-09-30): Found while
    writing the procedural-trees tutorial (2026-09-30). Unity's RenderMeshInstanced docs: a batch is 511 instances by
    default (objectToWorld and worldToObject both uploaded) and 1,023 only with '#pragma instancing_options
    assumeuniformscaling'. FairWeatherInstanced.shader has no such pragma but FairWeatherInstances.cs and
    WildScatter.cs submit in batches of 1,023, so every batch over 511 is split by Unity. All our instances are
    uniformly scaled (Vector3.one * scale), so the pragma is safe and would halve the instanced draw calls. Add it,
    then check the draw-call counts (FairWeatherBudget, WildScatter's log) before and after.

35. **Check Quaternius licences per pack** (Claude's suggestion, 2026-09-30): Found while writing the procedural-trees
    tutorial (2026-09-30): quaternius.com/license.html now shows the Quaternius Asset License (QAL) v1.0, not CC0:
    free for personal, educational and commercial use, no credit required, but no redistributing the assets on their
    own. Older packs and their itch.io pages still say CC0. The project's rule is CC0 only, and the packs live under
    Assets/CC0Assets. Check each pack we use (Ultimate Nature, Animal packs, etc.) against the licence it was
    downloaded under and note it in docs; if any is QAL, decide whether that is acceptable for a public repo.

36. **Geometry Nodes: a Blender-style node graph system for procedural meshes** (Majeric, 2026-09-30): Majeric
    (2026-09-30): 'creating the equivalent of Blender Geometry Nodes in Unity'. Built: GeometryGraph asset
    (Assets/Scripts/GeometryNodes/), ~60 node types (primitives, curves, extrude/inset/subdivide, scatter random and
    Poisson, instances, fields: position/normal/index/random/noise/math/compare/switch/attributes, node groups), a
    GraphView editor window (double-click a graph), a GeometryGraphRenderer component with parameter sliders and live
    rebuild, a runtime API (graph.Build(parameters).Build(parent, materials)) that works in builds, GraphBuilder for
    graphs from code, EditMode tests (tools/geonodes-tests.sh), four examples under Assets/GeometryNodes/Examples with
    a scene (ruined wall, fence, rocks, terraced tower). Skill: .claude/skills/geometry-nodes. Next: copy/paste and
    node groups from a selection in the window; edge domain and bevel; a Boolean node; instance rendering with GPU
    instancing for big scatters; hook a graph into Humble Abode's landmarks or ruins as the first real use; Blender
    import of simple graphs. *2026-09-30:* Verified in the editor: 76 node types registered, 16 EditMode tests pass
    (tools/geonodes-tests.sh), examples created (Assets/GeometryNodes/Examples, scene GeometryNodesExamples.unity) and
    rendered. Timing: ruined wall 7.6k verts 13 ms, rocks 15.6k verts 17 ms, tower 9 ms, a 61k-vertex noisy sphere 172
    ms evaluate / 199 ms with mesh building. Awaiting Majeric's look at the examples and the graph window
    (double-click an example asset). 2026-09-30: Make Group done: select nodes, right-click > Make Group... (or
    Ctrl+G), name it; the nodes move into a group graph kept inside the parent asset (menu: Custom), boundary links
    become its inputs/outputs; right-click a group node > Share with Project moves it to Assets/GeometryNodes/Groups
    (menu: Shared) or Open Group. Tests in GeometryGroupingTests.cs. Demo: Assets/GeometryNodes/Examples/Fence
    Grouped.asset with the shared 'Fence Post' group. Awaiting Majeric's look.
    - **36a. Split Geometry Nodes into class files and add collider nodes** [now] (Majeric, 2026-09-30): Majeric
      requested category folders with one node class per file, plus box, sphere, capsule, convex and non-convex mesh,
      terrain and wheel colliders using shared interfaces and generics where useful. *2026-09-30:* Majeric also
      requested node copy and paste, preserving node settings and connections within the selection. *2026-09-30:*
      Majeric also requested right-click Insert Node on an edge, filtering for compatible ports and connecting the new
      node on both sides.
    - **36b. Geometry Nodes: bake a graph into a prefab** (Majeric, 2026-09-30): Majeric (2026-09-30): 'a node that
      lets us bake geometry into a prefab. I think that would get us the performance we would need.' A bake (a node,
      or a button on the renderer) that evaluates the graph once in the editor, saves the meshes and box colliders as
      a prefab asset with its materials, and lets the game instantiate the prefab (GPU instanced, Instance on Points
      takes prefabs already) instead of re-evaluating. Pair with the spawn-prefab node (Instance on Points with a
      prefab, Realize can't realise prefabs). Majeric (2026-09-30): when baking, choose which properties stay exposed,
      e.g. a colour property should still change the prefab's colour. Colours and material-only parameters can stay
      live cheaply (per-instance tint via a material property block, no mesh change); shape parameters need a re-bake
      or a set of baked variants.
    - **36c. Geometry Nodes: Cylinder Collider node** [fixed] (Majeric, 2026-09-30): Majeric (2026-09-30): 'Can we add
      a Cylinder collider node?' Unity has no cylinder collider primitive: make it a convex MeshCollider from a
      low-poly cylinder (8-12 sides, radius/height/axis like Capsule Collider), so posts and pipes collide as
      cylinders cheaply. 2026-09-30: added Geometry/Cylinder Collider (Nodes/Mesh/CylinderColliderNode.cs): a convex
      mesh collider from a low-poly cylinder; Direction X/Y/Z, Sides (3-64, default 8), Fit Bounds or Radius/Height,
      Padding, Offset. Test CylinderColliderIsAConvexPrismAlongItsAxis. Awaiting Majeric's look.
    - **36d. Geometry Nodes: the player's ship as a graph** [fixed] (Majeric, 2026-09-30): Majeric (2026-09-30):
      'reproduce the Ship model using geometry nodes so that it can actually run in game ... geometry nodes can be
      used for customization in really interesting ways ... the ship itself is just a lot of basic geometry.' A Fable
      agent is rebuilding build_ship.py's hull as a graph (Assets/Scripts/GeometryNodes/Ship/ShipGraph.cs) with
      customization inputs, new shape nodes as needed, tests against Ship.fbx's dimensions. Swapping it into the Space
      Ship prefab is Majeric's call later. 2026-09-30: Ship example (ShipGraph.cs): 881 faces, 16 box colliders,
      builds in 15 ms; bounds within 0.35 m of Ship.fbx; door 2.6 m clear; seats within 0.1 m. Inputs: hull length,
      ground clearance, door radius, five colours. Left out: iris blades, cat shelves, ducts, headlights, console
      details. A swap into the prefab needs named anchors (a Named Point node) and per-blade iris pivots. Awaiting
      Majeric's look. Majeric (2026-09-30): the graph ship is a rough sketch of the original, 'but that's cool. Where
      there's simple geometry, we can refine into a specific feature... and focus on refining that feature.' Approach:
      one feature at a time as its own group (as Station, Skid and Strut already are), with a test comparing that part
      to the model's. 2026-09-30: refined with Majeric: skids (curved rails from a point path with tapered tips, 0.5 m
      hexagonal struts) and the windshield and nose collar (Revolve + Set Shade Smooth, the real Window materials):
      Majeric happy with both ('You hit the nail on the head with the windshield'). 2026-09-30: comms dish refined:
      the bowl a measured profile revolved (32 sides, a 4 cm shell with its centre hole, leaning 7.5 degrees to the
      nose, smooth), the hexagonal feed revolved with 6 sides on three square legs, the roof beam and post; test
      ShipDishIsTurnedAndTiltedLikeTheModelsWithItsFeedAndArm. Awaiting Majeric's look. 2026-09-30: the graph ship is
      complete against Ship.fbx (a coverage sweep of every part's pieces): also refined the telescope, pilot seat
      (headrest), ceiling lights with real lamps, port wall fitting, stations (common desk, tray, knobs; comms cabinet
      with strip and buttons, telescope eyepiece column, engineering gauges and pipe), lockers' doors, both cat
      shelves, ribs, ducts and hangers, starboard wall fittings, the hull's three dark bands, the console's controls
      on the original's 33.7-degree face, the floor's seams and the fire extinguisher. Left out on purpose: Lague's
      mid-ship RCS (replaced), the dorsal housing (removed), a hidden desk base, a block behind the lockers, two white
      panels on the white collar. 154 tests pass. Awaiting Majeric's look.
    - **36e. Ship graph: four RCS thruster clusters where the skids meet the hull** [fixed] (Majeric, 2026-09-30):
      Majeric (2026-09-30): 'the RCS thrusters are a bit primitive in the GeoNode version... make the cube thing...
      and on 5 faces add the black cones (obviously they are custom nodes themselves). I want 4 sets instead of two
      and I want them connected where the skids attach to the body of the ship.' Also: queue Majeric's requests on the
      list while other work finishes, rather than making him wait. 2026-09-30: RCS Nozzle and RCS Cluster custom nodes
      (cube, octagonal flange, five revolved bells with black discs), four clusters at 60% size on the skids where the
      struts meet the hull; tanks slung under the hull (dorsal housing removed); four engines (a pair under the hull
      inboard of the rear skids, a pair on the roof) with the RCS nozzle as their cones. Tests pass (141). Awaiting
      Majeric's look.
    - **36f. Ship graph: iris door that works, and the ladder segments** (Majeric, 2026-09-30): Majeric (2026-09-30):
      'We need to fix the Iris door now. And add the ladder segments back.' The graph's blades are a flat disc; the
      model has twelve IrisBlade_D_0..11 on pivots IrisPivot_D_0..11 (IrisDoor.cs rotates them) and a ladder under the
      porch (Ship/Ladder.cs). 2026-09-30: Twelve blades matching the model's within 3 cm (built once, placed by
      Repeat), black stripes, pivot pins; an Iris Open input swings them 60 degrees about their pivots (shut they
      cover the opening, open they clear a metre); the ladder's five telescoping sections from LadderTop with a Ladder
      Down input (foot 0.4 m off the ground, or stowed). Awaiting Majeric's look.
    - **36g. Ship graph: front console cut to fit inside the windscreen, its face sloped to the seat** [fixed]
      (Majeric, 2026-09-30): Majeric (2026-09-30): 'the front console intersects the windscreen. Let's use a boolean
      node to cut the shape of the console to fit inside. We should slope the front of the console so that the
      controls better face the seat.' 2026-09-30: The console's seat-facing side cut back 31 degrees by a Boolean
      difference, then Boolean-intersected with the nose's inside (collar and window inner skins, 3 cm in) so nothing
      reaches the glass. Awaiting Majeric's look.
    - **36h. Ship graph: an even cabin floor, a box cut to the hull** [fixed] (Majeric, 2026-09-30): Majeric
      (2026-09-30): 'We need a floor in the ship. which means taking a box and using the hull to cut out the box... so
      we have an even floor.' A slab Boolean-intersected with the hull's inner volume so it meets the walls all round,
      with its collider. 2026-09-30: A slab Boolean-intersected with the hull's inner section (cabin) and the nose's
      inside (cockpit): one level floor at 3.86 m, wall to wall into the nose, its back following Hull Length.
      Awaiting Majeric's look.
    - **36i. GraphBuilder: refuse links to ports a node doesn't have** (Majeric, 2026-09-30): 2026-09-30: twice a
      code-built graph lost a part silently: a link to a port that doesn't exist (Boolean's output is Mesh, not
      Geometry; Join Geometry's ninth input) connects nothing. GraphBuilder.From/FromInput/Link could check the port
      on the node (NodeRegistry.Create(type, data).Input/Output) and throw with the node and port names.

37. **Geometry Nodes: reading the world and proximity** (Majeric, 2026-09-30): Category. Majeric (2026-09-30) asked
    for a geometry nodes category with a task per node, built with unit tests and examples in the Geometry Nodes
    examples scene, to reproduce our procedural generation. Nodes that let a graph read ground and nearby geometry.
    - **37a. Raycast node (onto target geometry)** [fixed] (Majeric, 2026-09-30): Per point: cast along a direction
      onto a target mesh; outputs Is Hit, Hit Position, Hit Normal, Hit Distance and the hit face's attribute. How
      graphs find the ground. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
      Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **37b. Physics Raycast node (scene colliders)** [fixed] (Majeric, 2026-09-30): Same outputs as Raycast but
      against the scene's physics colliders with a layer mask, for graphs placed on real terrain. 2026-09-30: built
      with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
      GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **37c. Geometry Proximity node** [fixed] (Majeric, 2026-09-30): Distance and nearest position from each element
      to a target's points, edges or faces. Keeps props off paths and piers clear of stairs. 2026-09-30: built with
      unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
      GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **37d. Sample Nearest node** [fixed] (Majeric, 2026-09-30): Index of the nearest element of a target geometry
      for each element. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
      Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **37e. Sample Index node** [fixed] (Majeric, 2026-09-30): Reads a field on another geometry at a given index
      (pairs with Sample Nearest to copy attributes across). 2026-09-30: built with unit tests
      (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
      Awaiting Majeric's look.
    - **37f. Planet Up node** [fixed] (Majeric, 2026-09-30): Radial up from a body centre and a rotation aligning
      instances to a sphere's surface, for placing on planets. 2026-09-30: built with unit tests
      (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
      Awaiting Majeric's look.
    - **37g. Sample Climate and Land Use (Humble Abode)** (Majeric, 2026-09-30): Read the planet's climate band and
      land use at a point. Needs a planet in the scene: later, not in the first node run.

38. **Geometry Nodes: regions** (Majeric, 2026-09-30): Category. Majeric (2026-09-30): 'nodes that define regions that
    contain other procedural generation? Like Voronoi? Like a grid? Like footprint exclusion?' Regions are mesh faces
    with an int face attribute 'region'; For Each Region runs a group once per region.
    - **38a. Voronoi Regions node** [fixed] (Majeric, 2026-09-30): Voronoi cells of a set of points, clipped to a
      boundary, as faces with a region id. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass);
      examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **38b. Grid Regions node** [fixed] (Majeric, 2026-09-30): A grid of lots with gaps (streets or paths) between
      them, as faces with a region id. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples
      in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **38c. Split Lots node** [fixed] (Majeric, 2026-09-30): Recursively splits region faces into lots down to a
      minimum size, the way town parcels are cut. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90
      pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **38d. Inside Region field** [fixed] (Majeric, 2026-09-30): For each element, whether it is inside the region
      faces (in plan) and which region it falls in. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90
      pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **38e. Footprint Exclusion node** [fixed] (Majeric, 2026-09-30): Deletes points inside or within a margin of
      footprint geometry (buildings, paths). 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass);
      examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **38f. For Each Region node** [fixed] (Majeric, 2026-09-30): Runs a node group once per region face, passing the
      region's outline and attributes, and joins the results. 2026-09-30: built with unit tests
      (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
      Awaiting Majeric's look.
    - **38g. Fill Curve: concave outlines** [fixed] (Majeric, 2026-09-30): Fill Curve fans from the first point, so
      only convex outlines fill. Triangulate properly (ear clipping) for plazas and lots. 2026-09-30: built with unit
      tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
      GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **38h. Example: garden-city parcels** [fixed] (Majeric, 2026-09-30): Majeric's first example: Fair Weather's
      garden-city layout, regions with paths between them and buildings inset on lots, in the examples scene.
      2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples
      and GeometryNodesExamples.unity. Awaiting Majeric's look.

42. **Geometry Nodes: curve editing** (Majeric, 2026-09-30): Category. Curve nodes for paths and transit lines.
    - **42a. Sample Curve node** [fixed] (Majeric, 2026-09-30): Position, tangent and normal at a factor or length
      along a curve. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
      Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **42b. Curve Length node** [fixed] (Majeric, 2026-09-30): Total length of the curves. 2026-09-30: built with
      unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
      GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **42c. Offset Curve node** [fixed] (Majeric, 2026-09-30): Offsets a curve sideways in plan by a distance (path
      edges, kerbs, parallel ways). 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
      Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **42d. Fillet Curve node** [fixed] (Majeric, 2026-09-30): Rounds a curve's corners with a radius. 2026-09-30:
      built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
      GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **42e. Trim Curve node** [fixed] (Majeric, 2026-09-30): Keeps a curve between two factors or lengths.
      2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples
      and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **42f. Reverse Curve node** [fixed] (Majeric, 2026-09-30): Reverses the direction of curves. 2026-09-30: built
      with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
      GeometryNodesExamples.unity. Awaiting Majeric's look.

43. **Geometry Nodes: town building (Fair Weather and Humble Abode)** (Majeric, 2026-09-30): Category. Majeric
    (2026-09-30): 'continue to build up the city geometry nodes to align with the city building that we're doing in
    Fairweather and Humble Abode.' Nodes that reproduce the town grammar (Game/FairWeather/TownGrammar*.cs), the
    networks, parcels and props, and Humble Abode's settlements, abandonment and ruins. Survey of the generators:
    storey 3.5 m, slab 0.5 m, glass inset 0.2 m, rails 1.05-1.1 m; path widths 2.5-6 m; lamps 0.8 m off the edge every
    22-70 m.
    - **43a. Footprint node** [fixed] (Majeric, 2026-09-30): Building/Footprint: the grammar's rounded rect, circle,
      superellipse, capsule and band (crescent) outlines as a cyclic curve. 2026-09-30: built with tests
      (GeometryBuildingTests.cs); Terraced Tower in the examples scene. Awaiting Majeric's look.
    - **43b. Floors node** [fixed] (Majeric, 2026-09-30): Building/Floors: per floor a bullnose slab rim standing
      proud, a spandrel and set-in glass; roof rim; balconies with glass railings; outputs roof height, roof outline
      and a glass selection. 2026-09-30: built with tests (GeometryBuildingTests.cs); Terraced Tower in the examples
      scene. Awaiting Majeric's look. Trim fix (2026-09-30, Majeric's screenshot of torn rims from below):
      PrismWriter.Rim left the ledges between its three bands and every rim's underside open, so you saw into the
      building. Rims are now closed solids, the spandrel-to-glass sill is closed and balcony railings are two-faced
      panels standing on the deck. Test RimsAreClosedSolidsAndBuildingsShowNoInside: rays from all angles never meet a
      back face (the old rims: ~240 of 50k). Awaiting Majeric's look.
    - **43c. Example: terraced tower** [fixed] (Majeric, 2026-09-30): Tiers of floors on a superellipse, each
      shrinking, drifting back and turning, with a planted terrace ring (Repeat body). 2026-09-30: built with tests
      (GeometryBuildingTests.cs); Terraced Tower in the examples scene. Awaiting Majeric's look.
    - **43d. Roof gardens and tower crowns** [fixed] (Majeric, 2026-09-30): The grammar's roof garden (green tray
      inset 0.4 m in a white parapet, hedge blocks) and the three tower crowns. *2026-09-30:* Building/Roof Garden
      (Garden: green tray 0.25 m, 0.4 m in, white parapet, hedge block; Terrace: 0.3 m tray, two-faced 1.05 m glass
      railing, Plants every 4.2 m 1.6 m in) and Building/Crown (Disc, Planted, Rings with spire), both on Floors'
      Roof, with Plants points (size 1-3) and Top. Nodes/Building/RoofNodes.cs. Example: Roof Gardens and Crowns plot
      (five buildings on foundations, shrubs on the planting spots). Tests in GeometryRoofTests.cs. Awaiting Majeric's
      look.
    - **43e. Doors** [fixed] (Majeric, 2026-09-30): A 1.8 x 2.5 m glass door under a white frame and canopy on the
      footprint's front-most point, or every N m along a front (12 m shops, 18 m city, 8 m houses). *2026-09-30:*
      Building/Doors (Nodes/Building/DoorsNode.cs): a 1.8 x 2.5 m dark glass door (a thin closed leaf) under a white
      frame and canopy, 0.4 m out from the footprint. Front: at the point furthest towards Front (the middle of a flat
      front edge); Along Front: every Spacing along the runs of the outline facing Front (12 m shops, 18 m city, 8 m
      houses). Doors output: a point at each door's foot facing out, for paths. Example: Doors plot (a crescent of
      shops, a row of houses, a tower). Tests in GeometryDoorsTests.cs. Awaiting Majeric's look.
    - **43f. The other grammar forms as examples** (Majeric, 2026-09-30): Disc tower, glass tower, needle with saucer,
      dome on a glass drum, curved block and crescent stepping back per floor with terrace strips, villa with a turned
      upper volume, terrace row with fins. *2026-09-30:* Partly done: Grammar Forms plot (ExampleGraphs.GrammarForms)
      builds the needle (0.6 scale), the glass dome on its drum with a door, the villa with a turned upper volume and
      roof garden, and the crescent stepping back per floor with garden strips, from the building nodes and plain
      meshes. Still to do: disc tower, glass tower (twisting tiers), terrace row with fins; they want a tier-stacking
      node rather than hand-made graphs. Test GrammarFormsExampleBuildsTheNeedleDomeVillaAndCrescent.
    - **43g. Way sweep node** [fixed] (Majeric, 2026-09-30): Ground paths (0.1 m deck, 0.25 m bevel, round ends) and
      raised ways (0.5 m deck, 1.1 m glass railings, cap rail, round landings at turns over 45 degrees, piers every
      12-15 m sliding up to 4 m off other ways). *2026-09-30:* Town/Way node (Nodes/Town/WayNode.cs). Ground mode: 0.1
      m deck with a 0.25 m bevel following the Ground mesh (or the scene's colliders), round ends, a closed solid.
      Raised mode: 0.5 m deck Height above the curve, 1.1 m glass railings with a metal cap rail, round landings at
      turns over 45 degrees and where an end meets another way, square piers every Pier Spacing, slid up to 4 m off
      Keep Clear curves. Union (on by default) makes decks and landings one solid (Mesh/Boolean's Csg) and cuts
      railings where another way's walking space crosses them, so a joining skywalk meets an opening. Example: Ways
      plot (rolling ground). Tests in GeometryTownTests.cs. Awaiting Majeric's look.
    - **43h. Stairs node** [fixed] (Majeric, 2026-09-30): Flights between two heights along a way, 0.18 m risers, 2.5
      m wide. *2026-09-30:* Town/Stairs (Nodes/Town/StairsNode.cs): along a curve whose points carry the heights; each
      rising or falling segment is a flight of closed tread slabs with risers of at most 0.18 m, a level segment a
      landing; 0.12 m concrete stringers from 0.3 m under to 1 m over the pitch line; 2.5 m wide. Example: Stairs plot
      (a 6 m skywalk ending in two flights and a landing). Tests in GeometryStairsTests.cs. Awaiting Majeric's look.
    - **43i. Along-way placement node** [fixed] (Majeric, 2026-09-30): Points along a way at a spacing, offset from
      its edge, alternating sides, skipping every Nth: lamps, benches with bins, hedges, street trees. *2026-09-30:*
      Town/Along Way node (Nodes/Town/AlongWayNode.cs): points every Spacing (first half a spacing in), Offset beyond
      the way's edge, Alternate/Both/Left/Right, Skip Every N, kept Clearance off Keep Clear curves; each faces the
      way (rotation) and carries side and index; Ground or Raised heights like Town/Way. Example: Along a Way plot
      (lamps with real Point Lights every 22 m, a bench and bin, hedges with gaps, street trees). Tests in
      GeometryAlongWayTests.cs. Awaiting Majeric's look.
    - **43j. Plots along a way** [fixed] (Majeric, 2026-09-30): Humble Abode's FillAlong and Fair Weather's suburb
      lots: plots set back from a way with gaps, rejected on steep ground, overlap or way clearance. *2026-09-30:*
      Town/Plots Along Way (Nodes/Town/PlotsAlongWayNode.cs): FillAlong's walk: from a random 2-12 m in, Length x
      Depth plots Setback beyond the way's edge on one side or both, a random Gap after each; refused (walk on 5 m)
      where the ground rises more than Max Rise (4.5 m) across it, where it overlaps a placed plot, or within a way's
      half width + 1.5 m (its own ways and Keep Clear). Outputs Plots as regions for For Each Region and Centres
      facing the way. Example: Plots Along a Way plot (a lane, a steep bank on the south where plots are refused, a
      two-floor house with roof garden on its foundation on each plot). Tests in GeometryPlotsTests.cs. Awaiting
      Majeric's look.
    - **43k. Land-use regions** (Majeric, 2026-09-30): Voronoi with Lloyd relaxation and use tagging (city, suburb,
      farmland, forest...) by growth through neighbours.
    - **43l. Abandonment** (Majeric, 2026-09-30): Humble Abode's worn towns: 2 m paving slabs clean, mossy or missing
      by noise, dark windows, only a few real lights, lawns gone to meadow. *2026-09-30:* Partly done: Town/Worn
      Paving (Nodes/Town/WornPavingNode.cs): a way in 2 m slabs, two strips (three over 4 m), each clean, mossy or
      gone by noise as SettlementBuild.Paving, edges first, Wear to age it further; slab tops 0.08 m over the ground;
      Tufts points in the cracks. Example: Abandoned Lane plot (worn paving, grass tufts, houses with dark glass on
      plots, lamp posts with about one in four still lit via Random Value + Separate Geometry). Tests in
      GeometryAbandonedTests.cs. Not done: windows that light at night (the node meshes have no night-lighting
      channel), lawns gone to meadow. Awaiting Majeric's look.
    - **43m. Ruins** [fixed] (Majeric, 2026-09-30): Foundations with broken walls, tower stumps broken at uneven
      heights, colonnades with fallen columns, long walls, rubble, mossed tops. *2026-09-30:* Town/Ruin Wall
      (Nodes/Town/RuinWallNode.cs), LandmarkRuins' walls: closed stone blocks about 1.6 m long from 0.5 m under the
      ground, tops wandering up to Max Height, gaps, mossed tops; on a footprint outline a foundation; Break Tower on
      a 12-sided circle gives a stump broken high on one side, low on the other, with a doorway; Rubble points (beside
      gaps, on a tower's low side). Example: Ruins plot (foundation, long wall, tower stump, fallen blocks). Tests in
      GeometryRuinsTests.cs. Not done: the colonnade with fallen columns and paved floors inside foundations. Awaiting
      Majeric's look.
    - **43n. Example: stewardship post** (Majeric, 2026-09-30): A single-storey villa with a real lamp over the door
      and a weather mast, seed dome or sunflower solar heads, in a 25-36 m clearing.
    - **43o. Far level of detail for building nodes** (Majeric, 2026-09-30): The grammar's far version: every other
      outline point, one band per rim, no railings or undersides.
    - **43p. Foundation node** [fixed] (Majeric, 2026-09-30): Majeric (2026-09-30): 'this to work with the planets and
      the unity terrain ... foundation should go from the high point to the low point.' Building/Foundation samples
      ground (graph mesh, or scene colliders via the renderer's transform), outputs Base Height and a stone plinth.
      2026-09-30: built with 4 tests (tilted mesh, a real Unity Terrain, a sphere planet on its side, the example);
      Buildings on a Slope in the examples scene. Awaiting Majeric's look.
    - **43q. Named Point node (anchors for game code)** (Majeric, 2026-09-30): From the ship agent: graph output has
      no named empties, so game code can't find anchors (seats, door zones, ladder top). A node that outputs named
      transforms, built as child GameObjects, would let the ship graph replace Space Ship.prefab's model.
    - **43r. Way node: open railings where stairs meet a skywalk** (Majeric, 2026-09-30): From the city agent
      (2026-09-30): skywalk stairs still meet the skywalk's glass railing unless they start at its open end; Town/Way
      should open its railing where a Stairs flight joins, as it does for joining ways.
    - **43s. Way node: colliders so ways can be walked on** (Majeric, 2026-09-30): From the city agent (2026-09-30):
      Town/Way builds no colliders yet, so decks, landings and stairs can't be walked on; add box colliders per deck
      segment and landing (the house style).
    - **43t. Example: Hill Town (a small complete town on deformed terrain)** [fixed] (Majeric, 2026-09-30): Majeric
      (2026-09-30): 'a small but complete city example that uses a deformed terrain.' ExampleGraphs.HillTown on the
      Hill Town plot (rolling ground rising 1 in 10 east with a steep knoll): main path and two branches following the
      ground, unioned; Plots Along Way (new Area input keeps plots inside the 50 m plot) refused on steep ground, so
      the knoll stays wild; houses fitted in their plots (Footprint's new Plot input) on Foundations that find the
      Unity Terrain, 1-3 floors, roof garden or planted crown, doors facing the nearest path (Doors' new Face Towards
      input); lamps with real lights, a bench and street trees along the main path; shrubs dropped onto the terrain,
      off paths and plots. Test HillTownStandsOnItsTerrainWithNothingOnThePaths on a copy of the plot's terrain
      (GeometryNodesExamples.PlotTerrainData). Awaiting Majeric's look.
    - **43u. Hill Town: a mix of building forms** (Majeric, 2026-09-30): Seen in the 2026-09-30 screenshots: all nine
      Hill Town houses are the same blue-glass rounded tower, so it reads as a cluster of towers. Mix in villas,
      terrace rows and low curved blocks (the Grammar Forms) by plot size and slope.

39. **Geometry Nodes: zones, collections and lights** (Majeric, 2026-09-30): Category. Loops, picking from sets of
    models, and real lamps.
    - **39a. Repeat node** [fixed] (Majeric, 2026-09-30): Runs a node group N times feeding its geometry back in, with
      the iteration index, for terraces and floors. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90
      pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look.
    - **39b. Collection Info node** [fixed] (Majeric, 2026-09-30): A set of objects (CC0 pack models) as instances,
      for Instance on Points' Pick Instance with a weighted random choice. 2026-09-30: built with unit tests
      (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and GeometryNodesExamples.unity.
      Awaiting Majeric's look.
    - **39c. Point Light node** [fixed] (Majeric, 2026-09-30): Adds a real point light (colour, range, intensity) to
      the geometry, built as a Light by GeometryOutput, so lamps from a graph are real light sources. 2026-09-30:
      built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in Assets/GeometryNodes/Examples and
      GeometryNodesExamples.unity. Awaiting Majeric's look.

40. **Geometry Nodes: mesh operations** (Majeric, 2026-09-30): Category. Cutting and softening meshes.
    - **40a. Boolean node** [fixed] (Majeric, 2026-09-30): Union, difference and intersect of meshes. Majeric
      (2026-09-30): hoping it fixes the skywalk pathing problems (joining overlapping walkways and decks cleanly).
      Also windows and ruin breaks. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
      Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. *2026-09-30:* Boolean is
      BSP CSG (Nodes/Modelling/Csg.cs): unions of box-like decks come out closed with one merged coplanar top (no
      z-fighting); keep inputs low-poly (cost grows with faces squared). Not yet applied to Fair Weather's skywalks:
      that's the next step to test Majeric's pathing hope.
    - **40b. Bevel node** [fixed] (Majeric, 2026-09-30): Chamfers edges (needs an edge domain) to soften the white
      curved buildings. 2026-09-30: built with unit tests (tools/geonodes-tests.sh, 90 pass); examples in
      Assets/GeometryNodes/Examples and GeometryNodesExamples.unity. Awaiting Majeric's look. *2026-09-30:* Bevel
      bevels every edge (no angle limit or edge selection yet); single width.

41. **Geometry Nodes: performance** (Majeric, 2026-09-30): Category. Not nodes; Majeric chose nodes only for the first
    run (2026-09-30). Bake to prefab is item 36b.
    - **41a. GPU-instanced output** (Majeric, 2026-09-30): Draw big scatters with GPU instancing instead of a
      GameObject per instance.
    - **41b. Levels of detail** (Majeric, 2026-09-30): Lower-detail versions of graph output for distance.
    - **41c. Evaluate off the main thread** (Majeric, 2026-09-30): Evaluate graphs on a worker thread and build meshes
      on the main thread, so a big graph doesn't hitch.
    - **41d. Cache the parts of a graph a slider doesn't change** (Majeric, 2026-09-30): 2026-09-30: the ship graph
      builds in about 51 ms (Booleans 18 ms: the console cut, the door opening, the nose floor). Moving one slider
      rebuilds everything. Keep each node's outputs between evaluations while its inputs don't depend on the graph's
      parameters (and it doesn't read the world: Physics Raycast, Foundation with no Ground, Object Info), cleared
      when the graph changes; then a slider move rebuilds only what depends on it. The ship's timing test was raised
      from 50 to 60 ms until this is done.

## Game design: an escape solar system (Majeric, 2026-09-28)

Majeric's direction for what the game becomes. Not yet broken into tasks; each needs a design pass with Majeric first.

- **The premise**: Civilisation has fled the solar system ahead of an invading force, and you were left behind by
  accident (asleep, or something equally silly). You escape through a wormhole, like Interstellar's, and destroy it so
  the invaders can't follow. Not a combat game: if a gun exists at all, it gets you past one puzzle and shorts out the
  moment it has done its one job.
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
- **Ship stations (for multiplayer)** [now] (2026-09-28): Pilot, telescope, communications array, and a fourth,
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
  yet; airlock cycle (step 5) and module gating (step 7) not started.
- **Ship upgrades as puzzle rewards** (Majeric, 2026-09-28): The ship starts basic and earns its systems: the cruise
  drive's top speed (an upgrade raises it, so how far and how fast you can travel grows with progress: early on the
  outer planets are a long trip), the autopilot (fly-to-target and orbit parking are an upgrade, not a given; the
  telescope already gates targets behind charting), communications (the array, and later the handheld animal
  detector). Today all three exist from the start (Ship.cs cruise, Autopilot.cs, the HUD); they'd become unlocked
  capabilities saved with the game (and shared host state in multiplayer).
- **Inside a gas giant**: One place inside a gas giant's atmosphere where winds shake the ship and push it around,
  making it hard to fly.
- **Cyclops's domed city**: One big dome you can enter through an airlock (a puzzle), with another puzzle inside.
- **Ground telescope at the starting location** (Majeric, 2026-09-29): When the starting location is made, give it a
  ground-based telescope the players can use to target (chart) some of the closer celestial bodies before they fly: an
  early taste of the ship telescope's charting, limited in reach.
- **Petting cats** is a necessary game mechanic. To figure out: how you pet one (hold a button while looking at it?),
  how the cat responds (purring from the cat sounds, leaning in, a slow blink, rolling over), and whether it matters
  to anything (a rescued cat's trust, ship morale in cozy mode).
- **Solar array opens and closes: a puzzle to power up Fair Weather** (Majeric, 2026-09-29): An open and close
  animation for Fair Weather's solar array (the petals folding in along the mast, and unfolding into the flower facing
  the sun), as a puzzle: restoring it powers the station up. Fits the gameplan's 'Restoring the solar array unfolds
  the panels and powers the station'. The Solar Array Workshop is the place to build and tune the fold. 2026-09-29:
  the animation is built: SolarFlower folds the head like a fan, each petal turning edge-on then swinging forward into
  a bud towards the sun (swung back, the 650 m petals would reach the mast); opening reverses it; the truss and stays
  show only fully open. SolarArray.openness (0 bud, 1 open) and SolarArray.Fold(open) over foldTime (40 s); the Solar
  Array Workshop has an openness slider and a play-the-fold toggle. The puzzle that drives it is still to design.

## Open bugs

- **The player slides out of the ship sideways over the console** [look] (interior side walls added, awaiting test).
  Possibly the same cause as the cabin bounce fixed 2026-09-27; retest. 2026-09-29: this was on Lague's old cabin,
  which the new ship replaced; the physics suite's cabin tests (leave the pilot's seat parked, in orbit, travelling;
  sit at each station) pass. Majeric to say whether it still happens.
- **The ship doesn't park at the elevator dock when earlier physics tests have run** [bug] (Claude's suggestion,
  2026-09-29): Run alone, 'Dock at the space elevator' parks in about 10 s and the gangplank deploys (7.5 m at 30 deg,
  foot 0.00 m). In the full suite, after the earlier tests, the ship stays unparked for 20 s, sliding 0.09 m/s with
  0.2 deg tilt (both within the parking limits), so some state carries over (suspect: angular velocity or input left
  by the travelling test; not the open door, checked). The test notes it and still passes.
- **Walk-out test depends on test order** [bug] (2026-09-29): The 'Walk out through the door and down the gangplank'
  physics test passes in the full suite (10/10) but fails every time when run alone: the astronaut walks 0.85 m
  through the shut iris door. Once in the full suite it also failed at the end, standing in 'air' 1.1 m below the
  plank's foot. Something the earlier tests set up (where the player starts, the ship's pose or the door's blocker)
  isn't set up by the test itself. 2026-09-29: also failed once in the full suite (1.3 m short of the ground past the
  plank's foot), then passed on the rerun: intermittent as well as order-dependent. 2026-09-29 later: failed once more
  in the suite, 'no gangplank to walk down (ship parked: False)'. The hard-landing test stopped failing once the new
  station test moved to the end of the suite.
- **Hard-landing test depends on test order** [bug] (2026-09-29): 'Land hard on a roof pad' fails every time run alone
  (comes to rest 1.1-1.7 m below the parked height), also on the committed code; once in the full suite it came to
  rest tilted 15 deg. Like the walk-out test, it relies on what earlier tests set up.
- **Poles, rocks and street lamps in the middle of walkways** [bug] (Majeric, 2026-09-29): Some poles, rocks and
  street lamps stand in the middle of walkways. The props and scatter need to keep clear of every way's width,
  including the paths added later (station stairs' feet, joined trails). 2026-09-29: one cause found and fixed from
  Majeric's screenshot (a pole in the middle of the Linford Arcades stairs): the raised walkways' piers avoided the
  ground paths but not other raised ways, so a pier could stand inside a flight of stairs. Piers now also keep clear
  of any raised way whose deck passes below their top. Rocks and lamps: still need a snapshot (F8) of one.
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
- **The elevator station's airlock is open to space but reads breathable** [bug] (Majeric, 2026-09-29): Majeric
  (screenshot, 2026-09-29, after Fable's station rework): with no ship docked, the airlock chamber's outer end is a
  large open doorway straight onto space, and the HUD still says the air is breathable. Two things: (1) the chamber
  needs an outer door or iris that stays shut unless a ship is latched; (2) the air check (AirlockPort.Contains,
  PressurisedVolumes) is a fixed set of boxes and cylinders that always hold air, so it can't know a room is open. The
  chamber should read as vacuum whenever its outer door is open with nothing latched (or cycle like a real airlock).
- **Humble Abode's wild trees look pale mint in the distance** [bug] (Claude's suggestion, 2026-09-29): With the wild
  scatter on (2026-09-29), trees beyond a couple of hundred metres draw pale mint-grey instead of green, while those
  close up are properly green (the sky light makes little difference). Likely the far stand-in material
  (PrototypeBaker.StandInMaterial, tuned for Fair Weather's hazy interior) plus the planet's strong atmosphere haze.
  To tune: the stand-ins' colour on a planet, the far switch distance (220 m for trees), and compare against the
  terrain's own haze at the same distance.
- **Review renders get the sun's shadows from the wrong direction** [bug] (Claude's suggestion, 2026-09-29):
  SunShadowCaster aims the sun's directional light at Camera.main (cached at Start). A review render from a separate
  camera elsewhere (another planet, a station) is lit and shadowed as if the sun shone towards the main camera: at
  Humble Abode's elevator base, with the main camera at Fair Weather, the light came 27 degrees off and the station
  drew dark brown in its own shadow. Aim it per camera (Camera.onPreCull) so every camera, including the Scene view,
  gets the sun from the right side.
- **Pilot-seat test on the pad is flaky, jolt about 5 s in** [bug] (Claude's suggestion, 2026-09-30): 2026-09-30,
  after the ladder replaced the gangplank: 'Leave the pilot's seat parked on the pad' failed once (moved against the
  ship at up to 0.99 m/s at 5.54 s) and passed on a rerun (0.55 m/s at 4.87 s). Both jolts come about 5 s in, near
  when the ladder deploys after parking (the ladder has no colliders, but its foot zone's trigger is switched on
  then). Check whether the jolt predates the ladder (run on the commit before it) before chasing.
- **Ship slow to park at the elevator-base test site** [bug] (Claude's suggestion, 2026-09-30): 2026-09-30: in 'Park
  on Humble Abode's ground and the ladder comes out', the ship placed at the elevator-base site (a 10-12 degree slope,
  straight after the town site) hadn't parked within 20 s, so the ladder wasn't judged there. Placed by hand earlier
  it parked within 12 s. Check whether it slides on the slope, is still moving from the previous teleport, or needs
  longer; then make the test fail rather than note. 2026-09-30: measured. From a fresh start at the elevator-base site
  the ship creeps 0.05-0.2 m/s on the 11 degree slope and parks after about 26 s. Straight after being parked at the
  humble-abode-town site and teleported here, it hadn't parked in 45 s: something carries over from the previous
  placement (the kinematic parked state, the ladder retracting, a velocity). The planet-ground ladder test now checks
  the town site only.
- **The ship never parks on the pilot town's graded ground** [bug] (Claude's suggestion, 2026-09-30): 2026-09-30,
  found while making test sites: placed on the pilot town's own graded ground (Humble Abode, about 1 degree off level,
  the collider under the ship is the town's fine ground, COL_Floor 1.2 m below its centre), the ship keeps rocking in
  bursts (angular speed against the planet 0.002-0.014 rad/s with spikes, sliding 0.04-0.11 m/s) and never parks in 45
  s. Ship parking needs a full second under 0.15 m/s and 0.02 rad/s. On the planet's own collider next to the town,
  and at the elevator's base clearing, it parks. Suspects: the town ground's mesh collider (built in the planet
  generator's unit space, under a transform scaled by the radius, and re-baked on a job), contacts across the seam
  between it and the planet's collider, or the ladder deploying. To reproduce: TestSites with the flattest spot by the
  town, or put the ship on the path by hand.
- **Humble Abode's ground draws dark near the camera when the sun is low** [bug] (Claude's suggestion, 2026-09-30):
  Seen in review renders at the stewardship posts (2026-09-30): with the sun's height above the local horizon below
  about 0.65 (dot of up and the sun's direction), the terrain, rocks and trunks within roughly the shadow distance of
  the camera draw almost black, with a sharp curved edge beyond which the ground is sunlit. It isn't the landmarks
  (the same with them switched off) and it went away at sun heights above about 0.7. Suspect the sun's shadow map: the
  planet's own terrain shadowing itself (bias or the cascade's depth range at planet scale), or SunShadowCaster aiming
  at Camera.main rather than the render camera. Reproduce: stand at a post (LandmarkBuilder) mid-morning, SceneCapture
  from 30 m up.
- **Settlement ground darkens at low sun** [bug] (2026-09-30): Humble Abode's settlements (SettlementStreamer): with
  the sun low (about 7 degrees), the fine patch ground near the camera draws dark inside the shadow distance, while
  the planet's own ground beside it stays lit. Turning off the planet Terrain Mesh's shadow casting clears it, so the
  coarse terrain is shadowing the patch ground (the pilot town's ground probably too). By day it looks right.
  2026-09-30: seen again at mid sun in Ambersound, but only in renders taken a few seconds after moving the astronaut
  there; rendered again later the ground was lit. May be the shadow caster or sky light catching up to the camera, not
  the ground.
- **Some town suburbs skipped for lack of room** [bug] (2026-09-30): SettlementStreamer: a patch's hole plus its 50 m
  edge band mustn't overlap another's, so a few suburbs whose sites crowd the centre get no patch (Junipersound 998,
  Larkstrand 920 and 776, Tansyport 421, Osierport 1556; see each Settlement.Report). Fix: shift the patch centre away
  from its neighbours, or merge neighbouring built regions into one patch.
- **Settlement garden trees can touch a neighbour's wall** [bug] (2026-09-30): SettlementBuild.Garden places fruit
  trees behind a house within its lot, but a crown (or at Larkstrand a trunk) can reach into the next building. Keep
  trees a crown's radius from every footprint.
- **City squares cut deep steps into slopes** [bug] (2026-09-30): SettlementLayout.Grid levels a city's whole square
  (68 x 52 m in a core) to one height, so on sloping ground (Sorrelcombe's core, 14 degrees) it leaves a cut face
  several metres high on one side and a bank on the other; a smaller brown cut shows beside the needle in Ambersound
  and Orielholm too. Terrace the square in steps, shrink it on slopes, or put it on the flattest part of the patch.
- **Cities lose some districts and parks for lack of room** [bug] (2026-09-30): Settlement.PlanPatches: Ambersound
  builds 11 of 13 regions, Orielholm 12 of 16, Sorrelcombe 8 (only one district). The patches of neighbouring regions
  (about 475 m apart) can't all fit with their 50 m edge bands. Merging a city's core and districts into fewer, bigger
  patches would fix it.
- **Geometry Nodes: Resample Curve drops point attributes** [bug] (2026-09-30): Found 2026-09-30 by the curve-editing
  agent: Resample Curve loses point attributes such as radius and colour on the points it makes; they should be
  interpolated like Trim and Fillet do (CurveEditOps).
- **Geometry Nodes: two undo tests fail now and then** [bug] (2026-09-30): Seen 2026-09-30 with two agents compiling
  in turn: ClipboardPasteSupportsUndoAndRedo (expected 4 nodes, got 6) and
  EdgeInsertionConnectsBothSidesAndUndoesTogether (expected 3, got 4) fail on some runs and pass on reruns. They rely
  on Unity's global undo stack; something else (another agent's editor work, Create Examples) probably leaves undo
  steps between Undo.IncrementCurrentGroup and PerformUndo. Make them start from Undo.ClearAll or use their own undo
  group ids.

## Done

- 2026-09-30: [awaiting your look] **Geometry Nodes window: the toolbar's graph field keeps the old graph's name**
  (2026-09-30): Seen 2026-09-30 while grouping: after Load(graph) (double-clicking another asset or opening a group)
  the ObjectField in the window's toolbar still shows the previously loaded graph (e.g. 'Tower' while editing 'Fence
  Post'). Load() should set the field's value without notifying. 2026-09-30: Load() now sets the toolbar field without
  notifying. Awaiting Majeric's look.
- 2026-09-30: [awaiting your look] **Opening the ship's iris door doesn't always work** (Majeric, 2026-09-29): Majeric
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
  aim-to-press a single F can only reach one control.
- 2026-09-30: [awaiting your look] **Pilot town: its shader must be included in builds** (Claude's suggestion,
  2026-09-29): PilotTown makes its material with Shader.Find("HumbleAbode/Structure")
  (Assets/Scripts/Game/HumbleAbode/PlanetStructure.shader). Nothing references the shader, so a player build would
  strip it. Reference it from a material or add it to Always Included Shaders before shipping. *2026-09-29:* Fixed,
  awaiting Majeric's look: HumbleAbode/Structure is now in Graphics settings' Always Included Shaders, along with four
  other shaders the game only finds by name and nothing references (Hidden/FarEyeDepth, Hidden/CabinFlood,
  Hidden/SunInterior, Hidden/Kino/Bloom), which a build would have stripped the same way. Unity also rewrote the
  settings file's format version.
- 2026-09-30: [awaiting your look] **Pilot town: 1.4 s hitch when Humble Abode's hole is cut** (Claude's suggestion,
  2026-09-29): When the pilot town registers its hole (about a second after load), CelestialBodyGenerator.ApplyHoles
  re-bakes the whole planet collider (677k triangles) on the main thread: about 1.4 s. Bake it on a job
  (MeshBaker.StartBakingMesh) and swap the collider when done, or register the hole before the planet generates (needs
  the elevator's site known without the collider). *2026-09-29:* Fixed, awaiting Majeric's look: cutting the hole took
  1.1 s on the main thread, 0.6 s of it the per-triangle test (vector maths on the near mesh's 2.9 million triangles)
  and 0.25 s the collider bake. The test is now plain float maths, and the collider takes a cut copy of its mesh baked
  on a job and swapped in when done (the generated collider mesh stays whole, so planets without holes are untouched);
  measured in play, 134 ms. The old uncut collider stays in for the few frames the bake takes.
- 2026-09-30: [awaiting your look] **Galaxy flickers with a dark crosshatch through a body's glow** (Majeric,
  2026-09-29): Majeric (screenshot, 2026-09-29): next to the sun's limb, the galaxy and nebula behind it show a
  flickering pattern of short dark diagonal dashes, a crosshatch, in the band where the view passes through the sun's
  glow or atmosphere. Looks like a ray-march's per-pixel jitter or dither (or a low step count) showing as a moire and
  changing each frame. To find: which effect draws there (the sun's corona or glow, or a planet's atmosphere); check
  its step count, its dither or blue-noise offset and whether it's animated per frame; check the galaxy's draw under
  it. *2026-09-29:* Investigated, not fixed (bugfixer): nothing in the sun's corona dithers (Celestial/Sun Corona is a
  smooth halo, no ray march). Likely cause: Celestial/Galaxy (Assets/Graphics/Materials/Galaxy.shader) fades itself
  against the previous frame's picture, the minimum of four samples 5 px away in a plus, minus the galaxy's own
  brightness. That picture already holds last frame's faded galaxy, so each pixel's fade depends on its neighbours'
  fade a frame earlier: a feedback loop with a gain of about daytimeFade (4) times the galaxy's brightness, which,
  where a glow puts the background half way up the fade, can swing every other frame in a pattern at the 5 px spacing,
  a flickering crosshatch. Not reproduced: to confirm, freeze _MainTex (or set daytimeFade 0) with a view past the
  sun's limb and see if the dashes go. A fix would need a background estimate without the galaxy in it (e.g. judge
  only by what is brighter than the galaxy's own maximum there) or a much lower gain. Fixed, awaiting Majeric's look
  (2026-09-30): confirmed the feedback on paper. The galaxy fades by last frame's picture, which holds last frame's
  faded galaxy; the loop's gain is daytimeFade (4) times the galaxy's brightness, and a simulation shows it flipping
  between about 0.2 and 1 visibility every frame wherever the galaxy is brighter than 0.25 and a glow lights the sky
  behind it. Galaxy.shader now scales the fade by 1/(1 + daytimeFade * galaxy), keeping the gain under 1: the same
  cases settle to a steady value (0.76-0.92). Nothing changes where the sky behind is black. Stars read the galaxy's
  fade, so they steady with it. Not seen in play: look past the sun's limb.
- 2026-09-30: [awaiting your look] **Icey Twin breaks into black blotches in front of the sun** (Majeric, 2026-09-29):
  Majeric (screenshot, 2026-09-29): seen from about 515 km with Icey Twin crossing the sun's disc (sun surface 23.7 km
  away), the twin draws as ragged black blobs with speckled edges instead of a clean dark silhouette. Speckled black
  patches that grow from single pixels look like NaNs spread by the bloom: something in the twin's shading, its
  atmosphere or the post effects divides by zero or takes a power of a negative when the sun is straight behind a body
  (view and light directions opposite). To find: toggle the atmosphere, ocean and bloom one at a time with a twin in
  transit; check the sun-facing terms (phase functions, normalize of zero vectors, pow of negatives) in the planet and
  atmosphere shaders. *2026-09-29:* Fixed, awaiting Majeric's look (not reproduced on screen): Icey Twin has an ocean
  and no atmosphere, and the ocean shader's glint took acos of the dot of a half vector made from the sun and view
  directions; with the sun straight behind the planet those two nearly cancel, so the half vector was zero or rounding
  took the dot past 1, both NaN, and the bloom spreads NaN pixels into black blotches. OceanEffect.shader now guards
  the normalise, clamps the dot, and keeps the glint to where the sun is above the sea's horizon (it also showed on
  the night side). Shared by every ocean; the sunlit glint is unchanged.
- 2026-09-30: [awaiting your look] **J can't jump to a belt hill** (Majeric, 2026-09-29): The debug jump (J) only
  worked for celestial bodies; a belt hill (or the dock) isn't one. Fix prepared: a place jumps the ship to the
  autopilot's hold point off it, matching its motion and facing it; to apply once Majeric stops playing.
- 2026-09-30: [awaiting your look] **HUD bar text sits off centre in its box** (Majeric, 2026-09-29): The top status
  bars ('Autopilot to Belt hill 5 ... (G or thrust cancels)') draw their text right of the box's centre. Cause: each
  HUD label is placed by its left edge and pulled back by half its own width, but an absolutely placed label near the
  middle is squeezed to the room left before the screen's edge, so a long line is pulled back by half the squeezed
  width. Fix prepared (labels a fixed wide box, text aligned within it); to apply once Majeric stops playing.
- 2026-09-30: [awaiting your look] **Airlock and station tests fail after the elevator ride in the full suite**
  (Claude's suggestion, 2026-09-29): In the full suite (13 tests), 'Dock through the airlock' fails ('didn't reach the
  foot of the vestibule's ramp in 15 s, 8.8 m short') and 'Sit at and leave each station' throws a
  NullReferenceException, while the airlock test passes alone. Likely state left by earlier tests (the astronaut left
  in the elevator car or seat after the ride's failure; the ship left anchored or in the docking view after the
  airlock test). Make both tests set up their own start: stand up from any elevator seat, release any anchor, switch
  the docking view off. *2026-09-29:* Fixed, awaiting Majeric's look (needs a physics test run): both tests now set up
  their own start, as asked: 'Dock through the airlock' stands the astronaut up from any elevator seat or ship station
  before taking the pilot's seat, and 'Sit at and leave each station' also switches the docking view off and releases
  any airlock anchor (uncommitted, from the station rework). Not yet confirmed by a full-suite run.
- 2026-09-30: [awaiting your look] **Elevator stations look unlit in daylight** (Claude's suggestion, 2026-09-29): In
  daylight at Humble Abode (sun 30+ degrees up, blue sky, the terrain lit green), the space elevator's new glass
  station houses and cars (Unity Standard materials, white 0.93) render dark brown, as if unlit. The lights: 'Point
  Light (Sun)' point, range 1,600,000 m, intensity 1, mask 1847; 'Sun Shadow Caster' directional, intensity 1.
  Suspects: the point light's falloff at Humble Abode's 980 km (Fair Weather at 660 km is lit), or shadows from the
  ribbon's anchor or the planet in the directional light's cascades. Check the dock's older structures in the same
  light for comparison. Same look in the Humble Abode pilot town (2026-09-29, render day_eye_houses): at eye level in
  full daylight its white buildings draw near-black while the ground is bright; from 100 m up they look pale. The
  pilot uses PlanetStructure.shader, a copy of FairWeather/Structure, so the fault is probably shared by both: likely
  the structure shader's lighting on a planet (sun direction or ambient term). *2026-09-29:* Fixed, awaiting Majeric's
  look: two causes. The walls turned from the sun had no light at all (black ambient): the new SkyLight (main
  session's work, uncommitted) now lights them with the sky and the ground's bounce inside an atmosphere. And the dark
  brown in the review renders was partly the renders' fault: 'Sun Shadow Caster' aims at Camera.main, so a separate
  render camera 700 km away got the sun from 27 degrees off and its own station in shadow; aimed at the render camera,
  the base station is sunlit even without the sky light (renders bugfixer/base4_compare.png, base2_compare.png in the
  scratchpad).
- 2026-09-30: [awaiting your look] **Trees grow through walkways** (Majeric, 2026-09-29): Some trees intersect the
  walkways (raised skywalks and paths): the ecology doesn't keep its trees clear of the ways' decks and their width,
  or of the raised ways overhead. Fixed (2026-09-29): raised ways more than 6 m up (station ramps, footbridges) didn't
  clear the ground under them, and none cleared beyond their own width, so tall trees grew up through their decks.
  Every raised way now clears the ground under it plus 3 m either side for canopies. Majeric to check.
- 2026-09-30: [awaiting your look] **Grappling hook doesn't pull you back to the platform** (Majeric, 2026-09-29): On
  the elevator's dock platform, Majeric got out of the ship and jumped by accident, which sent them floating away (the
  pull there is weak). Firing the grappling hook at the platform didn't pull them back; they kept drifting away.
  Expected: the hook catches the platform and reels them in. Fixed (2026-09-29): the reel matched the anchor body's
  orbital velocity and ignored its spin; on the dock, 8 km up and swinging round with Humble Abode, that held the
  astronaut still against the planet's centre while the dock moved away. It now uses the anchor point's own velocity
  (spin included; kinematic ships, cars and rocks too). Majeric to check on the dock.
- 2026-09-30: [checked] **Fair Weather's orbit crosses the twins' orbit** (Majeric, 2026-09-29): In the Orbit Map,
  Fair Weather's tilted, eccentric orbit (green) cuts across the twins' orbit (blue) twice. Move or reshape Fair
  Weather's orbit so the paths don't cross. Not a crossing (2026-09-29): Fair Weather's orbit is a circle 660 km from
  the sun tilted about 75 degrees out of the planets' plane; the twins circle at 467-496 km. The Orbit Map draws from
  above, which squashes the tilted circle into an ellipse that seems to cut across theirs. A 10-orbit n-body
  simulation from the scene's starting state: Fair Weather's ring never comes within 199 km of either twin's surface;
  its distance from the sun wanders 611-751 km.
- 2026-09-30: [awaiting your look] **HUD text runs past its panel** (Majeric, 2026-09-29): Some text is wider than the
  panel box around it, e.g. 'Elevator dock (Humble Abode)  20.93 Mm' in the Targets list. Panels should grow to fit,
  or long names wrap or shorten. Fixed (2026-09-29): HUD panels are at least 290 px wide and grow to their longest
  line; the right-hand panels (Suit, Target) grow leftwards.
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
- 2026-09-30: [awaiting your look] **The solar array's glint looked bigger than the sun from far away** (Majeric,
  2026-09-28): Seen near Ember. Unity's sun has no size, so a glossy highlight has no upper limit; a sub-pixel glint
  became one enormous HDR pixel and the bloom spread it wider than the sun. *Fix in, awaiting the user's look:*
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
- 2026-09-30: [awaiting your look] **The parked ship read 0.26-0.38 m/s against the elevator dock** (2026-09-28):
  *Fixed:* the test's measurement, not the ship. A parked ship is kinematic and its reported velocity is stale; the
  dock's own velocity changes by 0.16 m/s every second (the planet's pull towards the sun). Now measured as movement
  in the planet's frame over a second: 0.00 m/s.
- 2026-09-30: [awaiting your look] **Standard playtest sites for tests and agents** (Majeric, 2026-09-30): Majeric
  (2026-09-30): offer a set of common playtest environments round the solar system that tests and agents choose from,
  instead of improvising (an agent kept testing the ship's ladder by dropping the ship onto trees). A static TestSites
  class with named places, each able to place the ship and/or the astronaut there safely (raycast onto ground checked
  flat and clear, matching the ground's velocity): Humble Abode's landing pad and a flat clearing, the elevator's base
  clearing and its top dock, the pilot town's path, Fair Weather's pad and a station bridge, low orbit round Humble
  Abode, deep space far from everything, a belt hill. Use it in PhysicsTests and renders; mention it in the
  unity-editor-ops skill and CLAUDE.md once it exists. *2026-09-30:* Built, awaiting Majeric's look:
  Assets/Scripts/Game/Debug/TestSites.cs, sites fair-weather-pad, humble-abode-town, elevator-base, elevator-dock,
  humble-abode-orbit, deep-space (ground sites: no steeper than 12 degrees, nothing in the ship's space). New test
  'Park on Humble Abode's ground and the ladder comes out' uses two of them. CLAUDE.md and the physics-tests and
  unity-editor-ops skills point at it.
- 2026-09-30: [awaiting your look] **Door and ladder buttons inside and outside the ship** (Majeric, 2026-09-29):
  Majeric (2026-09-29): a set of buttons on the inside of the ship to open the iris door and lower the ladder, and a
  matching set on the outside. Goes with the retractable ladder (in progress) and 'Aim at buttons to press them'.
  *2026-09-30:* Built with the ladder, awaiting Majeric's look: door panels (two round buttons, door and ladder)
  inside the cabin beside the door, on the iris ring's face by the porch, and on the ladder's foot section
  (DoorPanel.cs); F opens or shuts the door, P puts the ladder out or stows it. The ladder stops 0.4 m above the
  ground (Majeric's suggestion) and raycasts to fit.
- 2026-09-30: [awaiting your look] **Aim at buttons to press them** (Majeric, 2026-09-29): Majeric (2026-09-29):
  'maybe we should point and raycast to see if we can hit targets like buttons better than trusting volumes.' Replace
  the Interactable trigger zones (PlayerInZone) as the way to choose what F or P presses: cast a ray from the view
  centre (a short reach, a couple of metres) and press what it hits, with a small aim tolerance and a highlight or
  prompt on the aimed button. Cat pick-up already works this way (CatRescue: RescueDistance 3.5, AimAngle 12). Likely
  fixes 'Opening the ship's iris door doesn't always work' (overlapping zones). Covers the ship's door buttons and
  stations, the elevator's call and ride panels, the airlock controls. Player interaction change: check the physics
  tests that press things (stations, elevator ride, airlock). Fixed, awaiting Majeric's look (2026-09-30): the trigger
  zones stay as each control's reach, but when several reach the astronaut, F (and P at the door controls) go only to
  the one nearest the middle of the view (Interactable.Aimed); a seat you're in, or the flight controls while flying,
  always take the press; the prompt shown is the aimed one's. Stations, pilot-seat and ladder tests pass.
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
