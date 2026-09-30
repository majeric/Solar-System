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

2. **Earth-like axial tilt for Humble Abode, and ice at the poles** [checked] (Majeric, 2026-09-27): terrain texturing
   that adds snow and ice to the poles, for every terrestrial planet likely to have ice. *Done, awaiting the user's
   look:* the tilt was already 23°. New "Polar ice" settings on every body's shading (`PolarIce.cginc`): caps poleward
   of the ice line, snow on the peaks with a snow line that falls towards the poles, and sea ice in the ocean effect.
   On for Humble Abode (66°, snow line 0.8) and Mars (75°, no equatorial frost; not yet seen in the Real Solar System
   scene). Majeric (2026-09-29): the frozen poles look cool.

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

6. **Decoration pass on Humble Abode, like Fair Weather's** (Majeric, 2026-09-28): towns, forests, fields, paths and
   props on the planet's surface, reusing Fair Weather's generator (the eight levels: land use, ground, ways, plots,
   buildings, trees, life, drawing) and its building grammar. Humble Abode only (confirmed by the user). The main work
   is swapping the generator's ring space (`RingSpace`) for a sphere's: lat/long cells on a curved surface, terrain
   heights and slopes from the planet's own shape, the sea level as the coast, and levels of detail and streaming for
   a whole planet rather than one ring.

7. **Ember emits light and has an inside** [checked] (Majeric, 2026-09-28): Still to do: Ember's light should reach
   the planets properly (today a faint shadowless directional light that the atmospheres, oceans and clouds ignore),
   and flying into it should show the same glowing-ocean interior as the sun (`SunInterior`, red-dwarf colours).
   *Inside done, awaiting the user's look:* flying into Ember shows the sun's glowing-ocean interior in red-dwarf
   colours (`SunInterior.cs` now works for any star). Majeric (2026-09-29): Ember's insides look fine.

8. **Fair Weather's control station** (Majeric, 2026-09-28): the hub at the centre becomes the station's control
   station, with a docking port for the ship, and an elevator up one of the spindles from the ring floor to it.

9. **Solar system editor tool** [checked] (Majeric, 2026-09-28): Original request: a window separate from the Scene
   view that shows the whole system and every body's orbital path, where each body's orbital properties can be edited
   (with the stability checks the orbits already rely on). *Built, awaiting the user's look:* Tools > Solar System >
   Orbit Map (`SolarSystemWindow.cs`): a top-down map with predicted n-body paths, pan and zoom, a relative-to body,
   click a body for its orbit (parent, period, eccentricity, Hill radius, warnings) and edit it (distance, phase,
   eccentricity, size; undoable), validate by simulation. Majeric (2026-09-29): the solar system editing tool is cool.

10. **A frontend** [checked] (Majeric, 2026-09-28): Original request: splash screen; home screen; settings screen
    (with a checkbox for the debug tools, e.g. the 1-9 teleport keys); pause menu (partly exists); a confirmation
    dialog that can show over any screen; a loading screen that hides the blank screen while the world loads; and
    saving the game's state to return to it (cats, charts and more are in PlayerPrefs today; the ship, the player and
    the time are not saved). *Second pass in, awaiting the user's look:* its own launch scene
    (`Assets/Scenes/Frontend.unity`, build index 0; LargeSolarSystem is 1): splash and home over crossfading
    screenshots (`Resources/Frontend/Backgrounds`), New game / Continue load the solar system behind the loading
    screen; Quit to home returns to the menu scene; playing LargeSolarSystem directly skips the menus. Tested in play:
    game, Quit to home, home, New game, loading, game. First pass: `Assets/Scripts/Game/UI/Frontend/` and
    `Assets/UI/Frontend/Resources/Frontend/` (UXML screens, one USS). Splash, a loading screen that builds the planets
    one per frame with a progress bar, home (Continue, New game, Settings, Quit) over the paused world, pause (Esc),
    settings (incl. the debug-tools switch, `DebugTools.cs`), a confirmation dialog, save and load (`save.json`,
    frame-relative). Seen working to the home screen; save and load, settings and pause not yet tried in play. Known:
    menu text small; "UI Toolkit notes" in the agent's README (scratchpad/agents/frontend).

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

12. **Air in the ship, and what's outside** [checked] (Majeric, 2026-09-28): Original request: The ship's readout says
    it has air when the ramp is closed; with the ramp open it says what's outside: no air in space or on an airless
    body, the planet's air when on or in a planet with an atmosphere. Show the atmosphere's composition in the readout
    (per body, set in its settings). Show surface temperatures: the ship's hull and the astronaut's suit (from the
    sun's distance, day or night side, in an atmosphere or in shadow). Bonus: when the ship is under water (or inside
    the sun, or another liquid) and the hatch is open, the cabin is filled and shaded with that liquid (the ocean
    effect, the sun's interior glow). *Built, awaiting the user's look:* `Surroundings.cs` (medium, pressure,
    temperature, gases, breathable, sunlit as the share of the sun's disc in view; also `Hear()` for audio),
    `SurroundingsTable.cs` (gases per body; editable asset optional), `ShipCabin.cs` (sealed = hatch shut; open takes
    the outside medium), `CabinFlood` (liquid, gas or plasma fills an open cabin), HUD lines in the helmet and
    cockpit. `SurroundingsTests.Run()` passes 12/12 (eclipses, day/night, orbit hull temperatures, under the sea, gas
    giant, habitat, cabin).

13. **A to-do window in the Editor** [checked] (Majeric, 2026-09-28): the hierarchy of to-do items and what we're
    working on now, read from this file. *Built, awaiting the user's look:* Tools > To-do (`TodoWindow.cs`, UI
    Toolkit), a dockable tab: sections and items with status tags read from each item's words, the "Now" section on
    top, details and a search, re-read whenever the file changes. *2026-09-28:* Now reads `docs/todo.json` instead of
    guessing from the markdown (item 17; staged).

14. **Everything to UI Toolkit, no uGUI** [checked] (Majeric, 2026-09-28): Left: delete the old uGUI objects from the
    LargeSolarSystem scene (Overlay Canvas and children, Ship HUD, SettingsMenu; they now show "missing script"
    warnings), and the same Canvas in TestSol, Solar System and RealSolarSystem; then SettingsMenu.cs and the
    frontend's RetireOldMenu. *Done in code, awaiting the user's look:* the HUD (`HudCanvas` on Painter2D + pooled
    labels, `HudSurface`, `Hud.uss`), prompts (`GameOverlay`), debug readouts (`DebugOverlay`: Tab gravity, F3 frame
    rate, behind the debug switch), shared panel setup (`GamePanels`); old uGUI switched off at load (`LegacyUi`);
    HudLayer, ShipHUD, LockOnUI, GravityDebugUI, FPSTest and HudLine.shader deleted. Physics suite 8/8. Earlier step:
    `GameOverlay.cs` (UI Toolkit, `Assets/UI/Game/Resources/Game/`) draws the interaction prompts as a key cap and an
    action ("[F] Fly"), fading in and out; GameUI routes its messages there; Lague's old ship HUD (aim dot, planet
    name, velocity arrows) is switched off at load, replaced by the new HUD. Left: the Tab gravity readout and the FPS
    counter (debug, behind the debug-tools switch), the old settings menu (off at load; remove from the scene when the
    scene can be saved), and the main HUD itself (uGUI + TextMeshPro, immediate mode; could move to UI Toolkit's
    Painter2D). Majeric (2026-09-29): the UI looks great.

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

16. **Targetable places, starting with the elevator dock** [checked] (Majeric, 2026-09-28): Majeric: "The elevator
    dock should be targetable like the bodies in the solar system." A general target type (not only CelestialBody) for
    the HUD list, lock, markers, telescope/charts and the autopilot: the dock first (the autopilot holds 200 m off the
    pad, matching its turn with the planet; landing stays manual); designed so the asteroid belt's 14 big rocks can
    follow (Majeric asked whether they could be targeted by the telescope). *2026-09-29:* Built and installed
    (NavTarget.cs, Hud, Charts, Autopilot, SpaceElevator): the dock is a target like a body, charted with Humble
    Abode; G holds 200 m off the pad (30 m aside of the ribbon) until the pilot thrusts. Belt hills behind
    NavTargets.BeltHills (off). New physics test: Autopilot to the elevator dock holds off the pad.

17. **The to-do list as JSON** [checked] (Majeric, 2026-09-28): Majeric: "Can we formalize this in some way... like as
    json... and then add a journal page for the TODO work that takes the JSON and populates it as well?" The list
    lives in `docs/todo.json` (rules in `docs/todo.schema.json`), changed only with `tools/todo.py` (add, set, note,
    done, move, now; `docs/todo.md` is regenerated on every change); the journal page `docs/journal/todo.html` and the
    Unity window (item 13) read it. *2026-09-28:* *Built, awaiting the look:* JSON, schema, tool and journal page in
    the repo; the Unity window reading the JSON is staged (Unity was open) in scratchpad/agents/todo.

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

24. **Modular procedural generation, with a hierarchy of dependencies** (Majeric, 2026-09-29): Majeric wants the
    procedural generation modular, with a clear hierarchy of dependencies. Today (2026-09-29): Fair Weather's
    generator is already a graph of nodes, each with its level and what it depends on (land use, then terrain height
    and fields, networks, parcels, terrain surface, buildings, ecology, street props, validation), re-run from any
    node downstream and over any part of the ring. But inside, some nodes are large single classes: NetworkNode's
    builder does the monorail, stations, pads, bridges, streets, lanes, tracks, trails, loops and skywalks in one
    class, and TownGrammar holds every building form. Split those into smaller modules (one per network kind, one per
    building family) with their own dependencies, and apply the same pattern to Humble Abode's decoration pass (item
    6).

25. **Orbit Map: side view or tilt shading** (Claude's suggestion, 2026-09-29): The Orbit Map draws orbits from above,
    so a steeply tilted orbit (Fair Weather's, about 75 degrees) looks as if it crosses others it never comes near. A
    side view toggle, or shading each orbit by height above or below the plane, and a closest-approach readout between
    two picked bodies, would make that clear.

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

- **The parked ship read 0.26-0.38 m/s against the elevator dock** [fixed] (2026-09-28): *Fixed:* the test's
  measurement, not the ship. A parked ship is kinematic and its reported velocity is stale; the dock's own velocity
  changes by 0.16 m/s every second (the planet's pull towards the sun). Now measured as movement in the planet's frame
  over a second: 0.00 m/s.
- **The solar array's glint looked bigger than the sun from far away** [fixed] (Majeric, 2026-09-28): Seen near Ember.
  Unity's sun has no size, so a glossy highlight has no upper limit; a sub-pixel glint became one enormous HDR pixel
  and the bloom spread it wider than the sun. *Fix in, awaiting the user's look:* `SolarPanel.shader` caps the light
  leaving a panel at 0.7 (the sun's disc is about 1.35), a setting on `SolarPanel.mat`. Not reproduced in a capture
  (at 20 Mm the array covers a tenth of a pixel); the user will report where if seen again. Majeric (2026-09-29): seen
  again from Ember through the telescope (FOV 8.6 deg, 17.2 Mm): a bright orange dot about 20 px across with a
  vertical streak about 170 px long. Measured in play: all of Fair Weather is 3 px across, the flower head 1.4 px, so
  what shows is a glow effect, not the geometry. To find: turn off the array, the aurora and the habitat atmosphere
  one at a time. Majeric (2026-09-29): also seen without the telescope at 7.9 Mm: a white square with an orange halo,
  well apart from the sun. Likely suspect: the hub's own materials on Unity's Standard shader (Elysium_Solar
  smoothness 0.8, metallic 0.5; Elysium_Glass 0.85), which have the same unbounded sun highlight the array's cap
  fixed. 2026-09-29: the hub's own glossy materials (Elysium_Solar, smoothness 0.8, metallic 0.5; Elysium_Glass 0.85)
  were on Unity's Standard shader with no cap; both now use the capped FairWeather/Solar Panel shader (only the hub
  model uses them; close up it looks the same). Not reproduced from afar: Majeric to check, and send an F8 snapshot if
  the bright square or the streak remains. Next suspect for the vertical streak: the spoke lamps (Elysium_Light,
  emission about 3x white), which from millions of km are sub-pixel HDR points the bloom spreads.
- **Planet ground brown and banded, like a shiny contour map** [checked] (Majeric, 2026-09-27): Humble Abode, then
  every terrestrial planet. *Fixed, awaiting the user's look.* The terrain materials' height range, sea level and
  scale are set from code but weren't declared in the shaders' Properties, and a material drops undeclared values
  whenever its shader reloads (any shader import during play did it). With heights at 0 the shader read all ground as
  high, steep rock, banded. Declared (hidden) in Earth, MoonA, MoonB and Alien, with the polar ice values; the values
  now survive a forced reimport.
- **Could Humble Abode's moon hit the elevator?** [checked] (Majeric, 2026-09-28): *Checked: no.* Simulated 8 hours
  from the live state (sun, Ember, the twins, Cyclops, Watchful Eye): Constant Companion's centre stays 24.2-25.2 km
  from Humble Abode's, steady, so its surface comes no closer than 22.7 km; the counterweight's tip is at 21.3 km: 1.4
  km clear. Tight; if anything moves the moon in, shorten the counterweight (`counterweightBeyond`, 0.35).
- **The "Elevator dock" marker was always on the HUD** [checked] (Majeric, 2026-09-28): *Fixed, awaiting the user's
  look:* now only when Humble Abode is the locked body or the dock is within 100 km.
- **The sun's glow showed a bright band with straight edges close to the sun** [checked] (Majeric, 2026-09-28): Seen
  from 27 km. *Fixed, awaiting the user's look.* The corona is a quad through the sun's centre; within about 100 km it
  crossed the 90-100 km strip both split cameras draw, and being additive it was drawn twice there. Now the two
  cameras share it at one seam, 95 km (`SunCorona.shader`, with `_CameraSplitDistance` set by `CameraSplit`): no band,
  no gap.
- **Orbit-teleport station-keeping gives NaN forces near Fair Weather** [checked]. Not reproduced (2026-09-29):
  jumping to Fair Weather (J / TeleportToOrbitAround) parks the ship at its L1 point, 2.5 km from the centre, and
  station-keeping holds it there (1.8 m/s drift after 12 s), no NaN. Reopen with an F8 snapshot if it happens again.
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
- **HUD text runs past its panel** [fixed] (Majeric, 2026-09-29): Some text is wider than the panel box around it,
  e.g. 'Elevator dock (Humble Abode)  20.93 Mm' in the Targets list. Panels should grow to fit, or long names wrap or
  shorten. Fixed (2026-09-29): HUD panels are at least 290 px wide and grow to their longest line; the right-hand
  panels (Suit, Target) grow leftwards.
- **Hard-landing test depends on test order** [bug] (2026-09-29): 'Land hard on a roof pad' fails every time run alone
  (comes to rest 1.1-1.7 m below the parked height), also on the committed code; once in the full suite it came to
  rest tilted 15 deg. Like the walk-out test, it relies on what earlier tests set up.
- **Fair Weather's orbit crosses the twins' orbit** [checked] (Majeric, 2026-09-29): In the Orbit Map, Fair Weather's
  tilted, eccentric orbit (green) cuts across the twins' orbit (blue) twice. Move or reshape Fair Weather's orbit so
  the paths don't cross. Not a crossing (2026-09-29): Fair Weather's orbit is a circle 660 km from the sun tilted
  about 75 degrees out of the planets' plane; the twins circle at 467-496 km. The Orbit Map draws from above, which
  squashes the tilted circle into an ellipse that seems to cut across theirs. A 10-orbit n-body simulation from the
  scene's starting state: Fair Weather's ring never comes within 199 km of either twin's surface; its distance from
  the sun wanders 611-751 km.
- **Grappling hook doesn't pull you back to the platform** [fixed] (Majeric, 2026-09-29): On the elevator's dock
  platform, Majeric got out of the ship and jumped by accident, which sent them floating away (the pull there is
  weak). Firing the grappling hook at the platform didn't pull them back; they kept drifting away. Expected: the hook
  catches the platform and reels them in. Fixed (2026-09-29): the reel matched the anchor body's orbital velocity and
  ignored its spin; on the dock, 8 km up and swinging round with Humble Abode, that held the astronaut still against
  the planet's centre while the dock moved away. It now uses the anchor point's own velocity (spin included; kinematic
  ships, cars and rocks too). Majeric to check on the dock.
- **Trees grow through walkways** [fixed] (Majeric, 2026-09-29): Some trees intersect the walkways (raised skywalks
  and paths): the ecology doesn't keep its trees clear of the ways' decks and their width, or of the raised ways
  overhead. Fixed (2026-09-29): raised ways more than 6 m up (station ramps, footbridges) didn't clear the ground
  under them, and none cleared beyond their own width, so tall trees grew up through their decks. Every raised way now
  clears the ground under it plus 3 m either side for canopies. Majeric to check.
- **Poles, rocks and street lamps in the middle of walkways** [bug] (Majeric, 2026-09-29): Some poles, rocks and
  street lamps stand in the middle of walkways. The props and scatter need to keep clear of every way's width,
  including the paths added later (station stairs' feet, joined trails). 2026-09-29: one cause found and fixed from
  Majeric's screenshot (a pole in the middle of the Linford Arcades stairs): the raised walkways' piers avoided the
  ground paths but not other raised ways, so a pier could stand inside a flight of stairs. Piers now also keep clear
  of any raised way whose deck passes below their top. Rocks and lamps: still need a snapshot (F8) of one.
- **Elevator stations look unlit in daylight** [bug] (Claude's suggestion, 2026-09-29): In daylight at Humble Abode
  (sun 30+ degrees up, blue sky, the terrain lit green), the space elevator's new glass station houses and cars (Unity
  Standard materials, white 0.93) render dark brown, as if unlit. The lights: 'Point Light (Sun)' point, range
  1,600,000 m, intensity 1, mask 1847; 'Sun Shadow Caster' directional, intensity 1. Suspects: the point light's
  falloff at Humble Abode's 980 km (Fair Weather at 660 km is lit), or shadows from the ribbon's anchor or the planet
  in the directional light's cascades. Check the dock's older structures in the same light for comparison.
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
  over half their weight) fails the same way (3.1 m, 17 m/s), so it isn't near-weightlessness. Reverted.
- **Airlock and station tests fail after the elevator ride in the full suite** [bug] (Claude's suggestion,
  2026-09-29): In the full suite (13 tests), 'Dock through the airlock' fails ('didn't reach the foot of the
  vestibule's ramp in 15 s, 8.8 m short') and 'Sit at and leave each station' throws a NullReferenceException, while
  the airlock test passes alone. Likely state left by earlier tests (the astronaut left in the elevator car or seat
  after the ride's failure; the ship left anchored or in the docking view after the airlock test). Make both tests set
  up their own start: stand up from any elevator seat, release any anchor, switch the docking view off.
- **HUD bar text sits off centre in its box** [fixed] (Majeric, 2026-09-29): The top status bars ('Autopilot to Belt
  hill 5 ... (G or thrust cancels)') draw their text right of the box's centre. Cause: each HUD label is placed by its
  left edge and pulled back by half its own width, but an absolutely placed label near the middle is squeezed to the
  room left before the screen's edge, so a long line is pulled back by half the squeezed width. Fix prepared (labels a
  fixed wide box, text aligned within it); to apply once Majeric stops playing.
- **J can't jump to a belt hill** [fixed] (Majeric, 2026-09-29): The debug jump (J) only worked for celestial bodies;
  a belt hill (or the dock) isn't one. Fix prepared: a place jumps the ship to the autopilot's hold point off it,
  matching its motion and facing it; to apply once Majeric stops playing.

## Done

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
