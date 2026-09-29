# A four-station ship built in Blender: assessment

*Written 2026-09-28 by Claude (Fable 5.1) for Majeric, in answer to "how confident are you that you could build a
version of the ship in Blender that accommodates four players at four stations: pilot, telescope, communications,
engineering?" Revised the same day with Majeric's decisions: cramped, an iris door with a gangplank instead of a
ramp, the original model as the foundation, and modular upgrades. Assessment only; nothing was built or changed.
Step 1 (inventory and the three tail variants) was then built the same day: see the last two sections.*

## What is there today

- **Model.** `Assets/Graphics/Models/Spaceship.blend` (Dec 2022, Sebastian Lague's), imported directly as a .blend.
  About 15 m long and 10 m wide over the skids. The prefab `Assets/Prefabs/Space Ship.prefab` carries 18 hand-placed
  primitive colliders under a `Collider` node (hull walls, floor, boxes, legs, hatch button, antenna, window) plus
  four convex mesh colliders for the skids; the model's own meshes carry no colliders. The model is split into named
  parts with their own materials (Hull, Inner Hull, Floor, Skids, Skid Support, Tanks, Straps, Seat, Controls 1-4,
  Headlight, Inside Light...), which is what makes it usable as a foundation: the interior shells can be replaced
  without touching the outer hull.
- **Cabin.** One deck, about 4.8 m wide and 6.5 m long: floor at y = 2 in ship space, hatch at z = 0, steps up to
  the cockpit at z = 6.5, pilot seat at (0, 2.0, 7.475). The astronaut's capsule is 2 m tall, 0.5 m radius, with a
  0.6 m step height and 50 degree slope limit. Twelve cat beds are hard-coded ship-space positions along both walls
  (`CatRescue.Beds`).
- **Ship.cs** (550 lines) needs from the model: `hatch` (a transform it rotates about X by `hatchAngle` -27 every
  `Update`), `camViewPoint`, `pilotSeatPoint`, `window` (a GameObject it hides while piloting), `flightControls` (an
  `Interactable` trigger), and colliders on the `groundedMask` layer whose contact normals it levels on. The
  rigidbody: mass 10000, centre of mass forced to the origin, angular drag 10, continuous speculative collision, a
  physics material with friction 2000 on every collider. Thrust is applied as `ForceMode.Acceleration`, so mass
  changes the ship's collisions and nothing else. Parking waits for the skids to settle level for a second, then the
  body goes kinematic and is carried in the ground's frame.
- **The hatch today.** `HatchButton : Interactable` ("Press F to open/close hatch") calls `Ship.ToggleHatch`;
  `Ship.HatchOpen` is read by the HUD; `GameSetUp` opens it at a ground start; `PilotShip` closes it; the multiplayer
  scope lists "hatch open/closed" as replicated state. Todo item 12 wants the air readout keyed on it.
- **Landing sites.** Fair Weather's roof pads are 28 m radius (56 m across); the space elevator dock pad is 70 m
  radius. The current ship fits either with room to spare; the physics tests land it on both.
- **Precedent.** Fair Weather's hull, ring and hub were built by `build_elysium.py` (539 lines of bpy, run inside
  Blender, exports FBX with `axis_forward='-Z', axis_up='Y'`, units applied). That pipeline is proven in this
  project and passes Majeric's art rule (code-made art). The journal already tells that story.
- **Blender now.** Blender 5.2.2 LTS is running and connected through the MCP tools, on an unsaved default scene
  (Cube, Camera, Light). Recent files list Elysium.blend, Astronaut.blend, Fobs.blend, Cerettos.blend. I can run
  scripts in it, take screenshots and viewport renders, and read object summaries.

## Majeric's decisions (2026-09-28)

1. **Cramped.** "The ship should feel cramped with 4 players." About the current size, one deck, the four stations
   packed round one small cabin.
2. **No ramp.** "An iris door that acts as an optional airlock. If the ship lands on a surface, it extends an
   additional gangplank, but the iris door is at the back."
3. **Foundation.** "It can use the original model as a foundation for the work so it doesn't have to revisit
   everything."
4. **Modular.** "Somewhat modular so that upgrades can be added to the ship." Upgrades are puzzle rewards (todo:
   cruise drive top speed, autopilot, communications array, the handheld animal detector; the telescope and
   engineering also earn their hardware).

What each changes is worked through below; the plan, confidence and estimate at the end are the revised ones.

## 1. Cramped: the layout

Keep the hull at 15-17 m and the one deck. The cabin stays about 4.8 m wide and 6.5 m long, which is enough for four
stations and a passable aisle, as long as the crowding comes from layout and not from geometry that catches the
capsule:

- **Pilot** where it is: central, forward, two steps up under the window (z 6.5-7.5).
- **Telescope** (port) and **communications** (starboard) against the side walls at z 3.5-5.5, seats facing outward
  at their consoles, backs to the aisle. Each console is about 1 m deep, leaving a 2.8 m aisle between them where two
  astronauts pass (the capsule is 1 m wide; 1.2 m is the minimum to pass without snagging, so the real crowding is
  three people in the aisle, which is the feel wanted).
- **Engineering** at the tail (z 0.5-2), a bench and panel beside the iris door, so the engineer is the one who
  works the door and airlock, which is a nice division of labour in multiplayer.
- **Cat shelves** above the side stations at about 1.6 m (twelve beds, six a side), so the cats are overhead and in
  view instead of on the floor where they'd be walked through. `CatRescue.Beds` moves to empties in the model.
- **Standing up.** `StopPilotingShip` searches back from the seat for the first spot the capsule fits; every station
  needs 1.2 m of clear floor behind its seat in the direction it faces away from. Generated with that rule, not by
  eye.
- **Ceiling** at 2.3 m over the aisle, lower (2.0 m) over the stations under the shelves. The capsule is 2 m: any
  lower and it snags.

Cramped is cheaper to build than roomy: less new geometry, and the existing colliders (floor, walls, cockpit step)
mostly stay.

## 2. The iris door, airlock and gangplank

**The door.** An iris at the tail, 1.6 m across (a comfortable margin over the 1 m capsule with a bit of stoop), of
six to eight blades that rotate about pivots on the ring, built by the script as separate blade meshes each with its
own pivot empty, animated in Unity by rotating each blade transform (an `IrisDoor` component with an open fraction;
the same kind of per-`Update` lerp `Ship` does for the hatch today). The aperture's collider is a ring of six boxes
that switch off when open, so the closed door is solid and the open one is a hole. The hatch button and the current
`hatch` transform and `hatchAngle` go; `Ship.ToggleHatch/HatchOpen` become `ToggleDoor/DoorOpen` (or the same names
kept, since the HUD, `GameSetUp` and the multiplayer scope already use them). `HatchButton` becomes `DoorButton`,
one trigger zone inside by the engineering bench, one outside at the foot of the gangplank, message "Press F to open
door" / "Press F to close door" / "Press F to cycle airlock".

**Optional airlock: the whole cabin cycles.** A true two-door lock needs a vestibule 2.5 m long with an inner iris,
which is the space the engineering station wants, in a ship meant to be cramped. Proposal: the cabin *is* the lock.
The door has two ways to open:

- *Open* (the default on a body with air, or if the crew doesn't care): the iris opens at once and the cabin's air
  becomes whatever is outside. In space that is a vent: the air readout drops to nothing, the sound mix switches to
  suit-and-hull only (the realistic-sound decision), and the cabin fill effects from item 12 apply (under water, the
  cabin floods).
- *Cycle* (the airlock): a few seconds of pump-down with the air readout falling and the cabin sound fading, then
  the iris opens; closing and repressurising is the reverse. In multiplayer it is a request to the ship's owner and
  a replicated state, like the hatch today.

Because it's optional, nothing new is *required* of the player; it is the choice that makes the air readout and the
sound model matter. An inner iris (a true vestibule) can be an engineering-bay upgrade module later, if wanted.

**The gangplank.** When the ship is parked (and only then: `_parked` is exactly the "settled level on the skids"
state the door should trust), a plank extends from the door sill down to the ground:

- The sill is at floor height, which on a level pad is about 1.5-2.5 m above the deck depending on the skid
  geometry (the dock test finds the skids 0-1.2 m above the deck; the floor is 2 m above the ship origin).
- On parking, the ship raycasts down and back from the sill at a few lengths (2 m to 6 m) and picks the shortest
  plank whose foot rests on the ground with a slope of 30 degrees or less. A 1.2 m-wide plank with a kick rail on
  each side and a lip of under 0.6 m at the foot, so the capsule steps on and off. Uneven ground: the plank's foot
  has a short hinged toe piece; the sample points along the plank must not be under the ground (a rock in the way
  means try the next length, or a different swing angle within +-20 degrees of straight back).
- Slopes: the ship levels itself square to the mean contact normal, so on a slope the sill is level with the ground
  uphill and high downhill; the raycast chooses. Anything needing more than 35 degrees (a pad rim under the tail,
  parked on a boulder) gets no plank and the "jump down / jetpack" fallback that already works.
- The plank is a child of the ship's rigidbody (a kinematic body while parked, so the astronaut's vehicle detection
  keeps working: `collision.rigidbody.GetComponent<Ship>()`), with a box collider on the ship's layer and material.
  It retracts on `Unpark` before the ship can move.
- Landing on the roof pads and the dock: the pads are flat, the plank is short and straight back. The elevator dock
  drift bug in the todo (0.26-0.38 m/s reading) is unaffected but shares the parking code.

**Physics tests affected.** The dock landing test measures the lowest non-trigger collider against the deck: the
plank must be excluded by name or extend only after that test's measurement (it does extend only when parked, and
the test measures at rest, so the exclusion is needed). `LeavePilotSeatOnPad` and `CabinStays` are unchanged. New
tests: the plank on a roof pad, on the dock, on Humble Abode's terrain at a slope, and "walk from the pad up the
plank through the iris to the engineering bench" (the capsule-walkability test the cabin needs anyway); and "door
closed is solid, door open is a hole" is a cheap check to add.

## 3. The original model as the foundation

Start from `Spaceship.blend`: the script opens or appends Lague's file, keeps the outer hull, skids and struts,
tanks, headlights and the cockpit glazing, and *replaces* the interior shells (Inner Hull, Floor, Seat, Controls) and
the tail. The tail needs one real cut, for the iris ring; on an unknown mesh a boolean can leave a mess, so the plan
is to cap the hull with a new tail section (a lofted collar carrying the iris ring, engine housing and the
engineering bay's outer skin) and hide the original tail faces behind it, rather than cutting. Everything else is
additive.

This changes the assessment in two ways:

- **Look risk drops a lot.** The silhouette already fits the game and Majeric already likes it; the additions are a
  collar at the tail and hardware on hardpoints. The "three exterior variants" become three *tail and hardpoint*
  arrangements on the same ship (iris in a flat transom with the engine pods either side; iris under a raised
  dorsal engine housing; iris in a tapered cone with the pods above), rendered from behind and from the quarter.
- **Some new risk in editing an unknown mesh.** I don't know Lague's topology, normals, or whether the parts are
  separate objects or one mesh with material slots (the `Ship Mat` folder and the prefab's per-part material overrides
  suggest separate objects, which is the good case). The first session's first job is an object-level inventory in
  Blender (names, bounds, face counts, whether the interior is separable), and that decides between "replace the
  interior" and "rebuild the interior over the original as a template".
- **Colliders stay.** The 18 primitives were placed for this hull; the ones for the hull walls and skids survive,
  the floor/step/interior ones get regenerated with the stations, the hatch button and window ones go.

## 4. Modular upgrades: hardpoints

Keep it data-driven and small:

- **Hardpoints** are empties in the model, named `HP_<name>`, exported as transforms: `HP_Dish` (dorsal aft: the
  communications array), `HP_Telescope` (dorsal forward: the turret), `HP_Pod_L` / `HP_Pod_R` (the cruise drive's
  tiers: bigger pods for higher top speed), `HP_Tail` (engine housing, engineering-related), and cabin points
  `HP_Console_Comms`, `HP_Console_Telescope`, `HP_Console_Autopilot` (the console faces that gain screens and
  hardware when unlocked; a locked station shows a blanked panel). Hardpoints cost nothing until filled.
- **Modules** are prefabs (their meshes from the same Blender script, exported as separate root objects) with their
  own convex colliders on the ship's layer and material, plus a `ShipModule` ScriptableObject: id, hardpoint name,
  prefab, mass, tier, and what it grants (a `Capability` enum: CruiseSpeed with a value, Autopilot, Comms,
  Telescope, AnimalDetector...).
- **`ShipModules`** on the ship holds the unlocked set, instantiates each module at its hardpoint on load or unlock,
  removes the previous tier at the same hardpoint, then sums module mass onto the base 10000, calls
  `Rigidbody.ResetInertiaTensor()` so the new colliders count, and leaves `centerOfMass` at the origin as `Ship.cs`
  forces today (thrust is acceleration-mode and torque-free by design; a shifted centre of mass would make thrust
  turn the ship, which is realism the flying model doesn't want). Mass only affects collisions.
- **Gates.** `Ship.CruiseMaxSpeed`, `Autopilot.enabled`, the HUD's charting and the comms beeper each read
  `ShipModules.Has(capability)`. Today all exist from the start; a `startWithAllModules` debug flag keeps the physics
  tests and the current game working until the puzzles exist.
- **Saving and multiplayer.** The unlocked ids go into `GameSave.SaveData` (a string list, like the charts and the
  cats today) and become a host-owned NetworkList in stage 3 of the multiplayer plan, where the ship's other state
  already lives.
- **Stations and modules.** A station exists in the hull whether or not its module is unlocked: the telescope seat
  without the turret shows "no telescope fitted"; that is also what the engineering "repair" puzzles can damage and
  restore later (a module has a `working` flag, which is the whole damage model to start with).

## 5. Confidence (revised)

**Overall: medium-high, about 75%** (was 70%). The foundation model takes most of the look risk away; the iris,
airlock and gangplank add a new mechanic with its own physics cases; modularity adds scope but is plumbing.

| Part | Before | Now | Why |
|---|---|---|---|
| (a) Blender modelling: interior, stations, iris, tail collar, hardpoints and modules | 80% | **80%** | Less exterior to invent, but an unknown mesh to work on and an iris (blades and pivots) to build. The inventory in session 1 settles the unknown. |
| (b) Export to Unity | 90% | **90%** | Same pipeline; more root objects (modules, blades, empties). Colliders generated as `COL_*` meshes and attached by name in Unity, as before. |
| (c) Integration: `Ship.cs`, door, gangplank, parking, cats, HUD, tests | 75% | **70%** | The gangplank on uneven ground is the new risk (a raycast fitting problem next to the parking logic, which has been the touchiest code in the project). Everything else is easier than before: same hull, same skids, most colliders kept. |
| (d) Station and module design | 65% | **75%** | The decisions answer most of the design questions: the door is the engineer's, the airlock is optional, modules are what stations wait for. Remaining unknown: what the comms station does in single player before puzzles exist (proposal: the animal beeper plus the "unknown body" chart requests). |
| (e) Look vs the rest of the game | 55% | **75%** | The silhouette is Lague's and already belongs. The parts I add (tail collar, iris, dish, turret, pods) are hardware, which scripts do well. Remaining risk: the interior reads as boxes; mitigated with the existing part materials and the cat shelves. |

## 6. What I cannot judge from code

- **Proportions and feel** of the packed cabin: whether four consoles in 4.8 x 6.5 m reads as cosy or as a
  cupboard. Renders each session; a Unity walk-through with four seats to sit in at the end of the interior session.
- **Walkability**: steps, console undercuts, the iris sill, the plank's foot lip. A walking test covers the
  measurable part; the feel is Majeric's.
- **The iris animation** looks right or looks like a camera shutter; only a render or the game will say.
- **Gangplank edge cases** on real terrain (Humble Abode's slopes, the pads' rims): tests catch the physics, not
  whether it looks silly at 35 degrees.
- **Lague's mesh** internals until Blender opens it: whether the interior is separable decides half of session 1.
- **Blender 5.2's FBX exporter** against the 4.x-era script; one export tells.

## 7. Plan (revised)

Decided already: size (current), one deck, layout (above, for approval), telescope as a dorsal turret module, the
door (iris, tail, optional whole-cabin airlock, gangplank), style (keep Lague's parts and materials; new hardware in
the same palette). Still to confirm: the layout drawing above, the whole-cabin airlock rather than a vestibule, the
hardpoint list, and whether modules start all-unlocked until the puzzles exist.

| Step | Sessions | Output |
|---|---|---|
| 1. `build_ship.py`: load Lague's model, inventory it, add the tail collar with the iris ring and blades, hardpoint empties, three tail/hardpoint variants; export beside the old ship | 1 | Renders of the three tails from behind and the quarter; export confirmed on Blender 5.2 |
| 2. Interior: replace the inner shells with the four stations, shelves, engineering bench, ceiling; `COL_*` meshes; seat/camera/bed/door empties; first module meshes (dish, turret, pods) | 1-2 | Interior renders; a Unity walk-through with the seats |
| 3. Unity integration: new prefab from the FBX, collider attach by name, `IrisDoor` and `DoorButton`, `Ship` refs, `CatRescue.Beds` from empties, `GameSetUp`, existing tests green, plus door-solid and walk-the-cabin tests | 1 | Old ship swapped out |
| 4. Gangplank: fit-and-extend on park, retract on unpark, tests on a roof pad, the dock and a slope | 1 | Landed ship you can walk out of |
| 5. Airlock and air: cycle vs open, air readout (item 12) and the sound switch hooked to the door state | 0.5-1 | The optional airlock working solo |
| 6. Stations solo: `Station` component (pilot becomes station 0), T at the telescope seat, comms beeper, engineering panel; HUD per station | 1.5-2 | Four usable seats |
| 7. Modules: `ShipModule` assets, `ShipModules` component, hardpoint spawning, mass/inertia, capability gates, save | 1 | Data-driven upgrades, all unlocked by default |
| 8. Polish: levelling/thrust retune for the new inertia, interior detail from Majeric's notes | 0.5-1 | Done |

Total: **8-10 sessions** (was 6-8): the door, gangplank, airlock and modules are new scope; the model itself is
cheaper (2-3 sessions, and the exterior is one). Steps 5 and 7 can trail the rest and still leave a usable ship.

**Risks (revised):**

- **Gangplank fitting** on rough ground next to the parking code: keep it a pure function of the parked pose and
  a few raycasts, tested on three surfaces, and give it the jump-down fallback from day one.
- **Lague's mesh** is one object with material slots rather than separate parts: then the interior can't be
  replaced cleanly and gets rebuilt over the original as a template (adds about a session).
- **Interior snags** in a cramped space: every edge is a wall (over 50 degrees and 0.6 m), a step (under 0.6 m) or
  flush; consoles have kick-plates; the shelves start above 2 m over the aisle line.
- **Parking regressions**: the tail collar and modules change the inertia; expect a `levelStiffness` retune and
  several runs of the hard-landing test.
- **Two ships in the scene** during the swap: every `FindObjectOfType<Ship>` site assumes one; swap in one step.
- **Blender 5.2 API drift** from the 4.x-era script: cheap to find on the first run.

## 8. Before multiplayer, and Fable or the default model

**Before multiplayer: yes, more so than before.** The multiplayer plan wants seats for "riders under thrust", lists
stations as its last stage and the hatch as replicated state; the iris door, the airlock cycle and the module set are
all "ship state the host owns" that stage 3 already plans for, so building them solo now is building the shared
ship's state model early. Single-player gains on their own: a walkable cramped cabin (the open "slides out over the
console" bug is a geometry bug), the airlock giving the air readout and the sound model their job, upgrades as
puzzle rewards with visible hardware, cats on shelves.

**Fable vs the default model.** Less of this is silhouette taste now and more of it is physics next to the parking
logic (the gangplank, the door colliders, the inertia changes) and design calls (layout, airlock, hardpoints). That
is still where the stronger model earns its keep: steps 1-4 and the design decisions in 6-7. The mechanical parts
(module assets and spawning, save fields, collider attach script, the HUD per station) suit the default model once
the shapes and rules are settled.

**What I would do first, if told to start:** open Lague's model in Blender by script, inventory its parts, and add
the three tail variants with the iris ring on the same hull; render each from behind and from the rear quarter and
let Majeric pick the tail before any interior exists.

## Inventory of Lague's ship (step 1, 2026-09-28)

Read by `Assets/Graphics/Models/Ship/Editor~/build_ship.py`, which appends every object of `Spaceship.blend` into a
fresh file (`ShipStations.blend` in the same `Editor~` folder; the original is never written). Blender 5.2 opens the
2022 file without complaint.

- **Axes and size.** Lague built it with the nose at **-Y**, tail at +Y, +Z up, metres, origin between the skids at
  ground level (Unity's import turns that into the +Z-forward prefab). Nose glass at y -9.18, transom plate at
  y 6.63, skid tips at y 8.25: **15.8 m window to tail, 17.4 m over the skids**. Hull 6.8 m wide (x +-3.41), skids
  10.9 m, and **12.4 m over the RCS nozzles**, which stick out further than the skids. Hull top at z 9.4, dish top
  at 11.8. The cabin floor is at z 3.64-3.83, so **the sill is 3.7 m above the ground**: the gangplank is real.
- **Structure: 60 objects, all separate, under one `Ship` empty** (the good case; nothing is one mesh with material
  slots). About 9,500 faces before modifiers; most parts carry a Mirror modifier (only the +x half is modelled) and
  the hull skins a Solidify. 24 materials, matching the `Ship Mat` folder (plus the typo "xtinguisher red").
- **Hull:** `Hull` (Circle.004): a heptagonal tube y -5.47..6.36, 26 faces, Hull outside / Inner Hull inside.
  `Hull.001`: the tail transom, **a solid 0.53 m plate with no door opening**, 12 verts. `Hull.002`: the dark
  bands and ribs. `Hull.004`: a bulkhead ring mid-ship (y -0.8..1.9). `Hull.003`: the inside light strip.
  `Hull.005`/`.006` and `Circle.003`/`.004`: small greebles on the transom and the starboard side. `Belly`: the dark
  underside. `Player Height.001`/`.002` are misnamed: they are the conduits along both flanks (Hull Support).
- **Nose:** `Front Cover`, `Front Cover Inner`, `Front Cover.001` (the white collar), `Ring`, `Ring.001` (dark rings),
  `Front Window` (glazing with an inside material), `Cube` + `Circle.002` (headlight case and lamp).
- **Floor and hatch:** `Floor` is only the front part (y -8.2..-1.4). `Hatch` is **the rear 8.4 m of floor**
  (y -1.6..6.86, origin on its hinge line at y -1.6): `Ship.cs`'s -27 degree rotation tilts the whole rear floor down
  as a ramp, and it pokes 0.23 m out behind the transom even when closed. Replacing the hatch with the iris means
  giving the cabin a fixed rear floor.
- **Interior:** `Terminal` (the cockpit console) with 21 child objects of buttons, dials and levers; `Cube.013` the
  seat; `Cube.012` a port-side wall panel with the `Fire extinguisher`. That is the whole interior: the four
  stations are new geometry, not replacements.
- **Skids:** `Skids.001` (front) and `Skids.002` (rear), z 0-4.38, Skids + Skid Support materials.
- **Tanks:** `Cylinder` (Tanks) and `Cylinder.001` (Straps): two vertical tanks r 1.0 at x +-1.2 **mounted on the
  transom** (y 5.67-7.56, z 4.0-8.6), straddling the plate, exactly where the iris wants to be. Every variant
  relocates them.
- **RCS:** `Thruster Holder` (a bar across the hull at y -0.65..1.73) with `Thruster.001-.005`: the quad nozzles
  on each flank. There is no main engine on the model.
- **Dish:** `Circle` (the white dish, 225 faces, y 0.84-6.14 on the roof), `Circle.001` (its inner face), `Cube.001`
  (mast). It already sits where `HP_Dish` was planned.
- **Not the ship:** `Player Height`, a 2.07 m reference cylinder standing beside the tail, and `Collider Lander`,
  an unlit collider mesh under the nose. The prefab deactivates six imported objects by fileID (probably these two,
  the transom plate and inner shells); worth resolving in step 3.
- **Pivots:** nearly every part shares the Ship's pivot at (0, -2.29, 0.03), so parts can't be moved by origin;
  the script re-centres the tank copies itself. The Hatch is the exception (pivot on the hinge).

## Step 1 results (2026-09-28)

Built by `build_ship.py` (run inside Blender through the MCP; ~600 lines of bpy/bmesh, code-made only), saved as
`Assets/Graphics/Models/Ship/Editor~/ShipStations.blend`, renders in the session scratchpad
(`.../scratchpad/ship/variant_{A,B,C}_{rear,quarter}.png`, plus `variant_C_side.png` and `variant_C_rear_open.png`).
Common to all three: Lague's hull, skids, RCS, dish and nose untouched; the transom plate and tanks hidden and
replaced; the **iris door** (1.6 m aperture at z 5.0, 8 blades on `IrisPivot_*` empties, rotation_euler.y from 0 to
60 degrees closed-to-open, housing ring 2.9 m across); the **stowed gangplank housing** under the sill; hardpoint
empties `HP_Tail`, `HP_Pod_L/R` (flank pods at x +-3.9, below the conduits), `HP_Telescope` (dorsal forward, a
placeholder turret) and `HP_Dish` (Lague's dish), with placeholder module blocks. Lague's palette throughout; the
Fair Weather white/blue-glass treatment wasn't needed for the choice.

- **A, transom:** the flat heptagonal tail kept; iris low centre; the two tanks stand either side above it, 30%
  smaller; one engine bell top centre. Closest to today's silhouette.
- **B, dorsal housing:** flat transom with the iris; the tanks lie inside a raised hexagonal shroud on the tail
  roof (open at the back, so the domes show); two bells flank the door; the dish moves 2.3 m forward to clear the
  shroud. Rendered half-open. Bulkiest, and it costs the dish its place.
- **C, cone:** a tapered collar 1.9 m long (still inside the skids' length, so the ship is not longer over all)
  carrying the iris in its end face; the tanks lie along its flanks, emerging from the hull's end as the cone tapers
  away; one bell above the door. Rendered closed, plus a side view and a fully open rear view.

**Recommendation: C.** The taper gives the door a proper airlock end instead of a porthole in a wall, and the
collar's inside is a 1.9 m vestibule the cabin doesn't pay for: the optional airlock can become a real two-door
lock later (inner iris at the old transom line) without touching the engineering bay, which is the compromise
section 2 had to make. Its gangplank also swings from a narrower face, which is easier to fit past the skid tips.
A is the safe fallback if the silhouette must not change at all; B I'd drop.

**Open questions for Majeric:**

1. Which tail? (And whether the flank tanks in C should be smaller, or dropped: the ship has only RCS today, so the
   engine bells are pure hardpoint theatre until the cruise drive exists.)
2. The sill: the iris centre is 1.17 m above the floor, so the bottom of the aperture is a 0.37 m step (within the
   0.6 m step height). Lower would push the 2.9 m housing ring below the hull's bottom edge. Accept the step, or a
   smaller ring with 7 wider blades (needs 3.1 m) or a fixed internal step-plate?
3. The iris ring at 2.9 m across on a 6.8 m tail: right size, or should the aperture drop to 1.4 m (1 m capsule with
   a stoop) to shrink it to 2.6 m?
4. Pod hardpoints on the flanks at x +-3.9 (below the conduits, above the skid struts): fine, or should the pods
   replace the RCS quads' position?
5. C's vestibule: reserve it for the two-door airlock upgrade, or spend it on the engineering bay now?

Fixed in-session after looking at the renders: 7 blades left the rim between blades uncovered when closed (a
numerical coverage check in the script now proves closed = covered, open = clear); the blade stack read as a blank
disc until each blade got a black leading-edge lip; C's first tanks sat on the cone's shoulders and floated off the
taper; the plank housing hung under the hull with a slit above it. Not fixed: EEVEE's soft shadow smears on the
flat transom, which are the renderer, not the model.

## Step 1b: door and gangplank (2026-09-28)

Majeric's feedback on the sheet: the 1.6 m iris cannot pass the astronaut (a 2 m tall, 0.5 m radius capsule that
cannot crouch); make it comfortably walkable, and model the gangplank extended. Built on variant C (no tail pick yet;
A and B are still in the file, updated to the new door but their renders are the step 1 ones with the small door).

**The door, as built.**

- **Clear opening 2.6 m** (radius 1.3), a circle whose lowest point sits at floor level (z 3.83), centre 1.3 m up.
  A **flat threshold** fills the bottom of the circle at floor + 0.15 m: **1.23 m wide, a 0.15 m step** (the ideal
  was 0.3 or less). Above the threshold the clear height is **2.45 m** (0.45 m over the capsule); at the capsule's
  head height the circle is still 1.97 m wide, so it can stand 0.4 m off-centre and pass. The scale render
  (`variant_C_door_figure.png`) has the capsule standing on the threshold.
- **Housing ring 3.92 m across, 12 blades** (pivots on a 1.45 m radius; blade plates 0.12 m inside and 0.45 m
  outside the pivot circle; 60 degrees pivot rotation closed-to-open; 0.46 m deep). This is the smallest ring the
  coverage check passes for a 2.6 m opening: the ring-to-aperture ratio fell from 1.83 (8 blades) to 1.51. The
  ring's bottom hangs 0.44 m below the hull's bottom edge and doubles as the chin the plank pod runs through. A 2.4 m
  opening would give a 3.6 m ring and only 0.25 m of headroom; 2.6 m is the comfortable size.
- **The cone had to open up** to carry it: the end face is now 0.75 of the hull's width and 0.85 of its height
  (5.1 x 4.9 m), still 1.9 m long, so the taper is milder than the step 1 sheet showed but the 1.9 m vestibule for a
  future inner door is unchanged. The flank tanks moved outboard and up (x +-2.85, z 6.5) to clear the ring; the bell
  above the door sits at z 8.0.
- **Blade sweep vs the sill:** the blades sweep the whole disc, including the segment under the threshold, so the
  threshold pod stops 1 cm inside the door plane and the porch starts 1 cm outside the ring: with the door open there
  is a 0.5 m slot at floor level in the doorway, too narrow to trouble a 1 m capsule (it needs a collider cap).

**The gangplank, as built.**

- **Telescoping, four sections of 2.9 m, 1.2 m wide** the whole way (the sections stack 8 cm under each other
  rather than narrowing, so every joint is an 8 cm lip and the foot is as wide as the root), 8 cm thick, with 12 cm
  kick rails along both edges and a 0.4 m toe plate on the last section. Extended length **2.9 to 10.7 m**
  (0.3 m overlap per joint). It hinges at the rear edge of a 0.5 m porch outside the ring (`PlankPivot_C`, hinge
  axis along X; the root's tread is 4 cm below the threshold), and stows nested in the pod under the threshold: a
  box 1.5 m wide, 0.48 m tall and 3.0 m long from the door plane forward, 1.9 m of it inside the cone and 1.1 m over
  the cabin floor as a raised threshold box (the 0.15 m step) where the engineering bay will be.
- **Fitting rule** (`plank_fit`): the shortest extension whose foot rests on the ground (within 0.12 m) at 30
  degrees or less; failing that, the full 10.7 m steepened until the foot is down (the controller allows 50
  degrees); failing that, any angle that leaves the foot within the 0.6 m step height.
- **Flat pad:** 7.7 m at 30 degrees, foot on the ground 6.7 m behind the hinge (about 8 m behind the skid tips):
  a landing site needs that much clear ground behind the ship. Fair Weather's roof pads (56 m) and the dock pad
  (140 m) have it.
- **Ground dropping 10 degrees behind the rear skids (ship level):** the full 10.7 m at **31.7 degrees**, foot down.
  30 degrees holds up to about an 8 degree drop (10.55 m at 8, 10.1 m at 7). Ground rising 10 degrees: 5.65 m at
  30 degrees.

Renders (`.../scratchpad/ship/`): `variant_C_plank_quarter_flat.png`, `variant_C_plank_side_flat.png` (door open,
plank out on the flat pad), `variant_C_plank_side_slope.png` (the 10 degree drop), `variant_C_door_figure.png` (the
capsule in the open doorway), `variant_C_rear_stowed.png` (closed, stowed), plus the re-rendered
`variant_C_rear/quarter/side/rear_open.png` with the new door.

**Changes to the plan.** Section 2's numbers change: the door is 2.6 m not 1.6 m, the sill is 0.15 m not "a bit
of stoop", and the plank is a 4-section telescope up to 10.7 m long rather than a 2-6 m hinged plank; the raycast
fitting in step 4 becomes "find the shortest extension at 30 degrees or less whose foot lands, else steepen up to
50, else no plank", exactly what `plank_fit` does in Blender now, so the Unity code has a reference to test against.
`IrisDoor` animates 12 pivots instead of 6-8. The engineering bay gets a raised threshold box along its rear 1.1 m.

**For Majeric to decide:**

1. The 2.6 m door and its 3.9 m ring (or 2.4 m and 3.6 m, tighter headroom, milder chin).
2. Plank policy past 30 degrees: steepen to keep the foot down (up to the 50 degree slope limit), or refuse and use
   the jump-down fallback. The renders show the steepening.
3. Same-width stacked sections with 8 cm lips at each joint, or narrowing nested sections (1.2 down to 0.96 m).
4. Kick rails only, or hand rails too (they would have to fold for the stow).
5. The raised threshold (0.15 m, 1.1 m into the cabin) at the engineering bay, or lower the pod into a cut floor.
6. Whether the tanks and bells stay on the tail now that the ring takes most of the end face.

## Step 1c: Majeric's picks (2026-09-29)

Majeric: the top-mounted tanks with the covers (variant B's dorsal housing), the 2.6 m iris with its clearances,
and the gangplank must tuck under the ship, not into the cabin. Built as **variant D** (`Variant_D` in the file;
renders `variant_D_*`).

**Tail: B's flat transom, not C's cone.** The 3.9 m ring needs the hull's full end face, and under the housing's
overhang the cone's smaller end face gains nothing: the door plane sits 1.6 m further forward on the transom, which
also shortens the plank on every slope. The housing (hexagonal shroud on the tail roof, y 3.6-7.9, open at the back
with the two tank domes showing) overhangs the transom by 1.24 m and canopies the door; its underside clears the
ring's top by 1.1 m. The dish moves 2.3 m forward (y -1.7 to 3.6), 1 m clear of the telescope turret. **No engine
bells:** between the ring's rim and the housing's corners they crowded the tail; `HP_Tail` stays as an empty on the
transom under the housing for whatever the cruise drive turns out to be. Door as in step 1b: 2.6 m clear, 2.45 m
over a 0.15 m threshold chord that is the only plate inside the door (it fills the circle segment under the chord,
0.28 m deep; nothing else enters the cabin).

**Gangplank under the belly.** The ring's lower quarter is a solid chin 0.44 m below the hull (the open blades live
in it), so the plank cannot slide out at the threshold height. Instead:

- **Stowed** in an open-bottomed recess under the tail, forward of the door: two cheeks 3.3 m long from the transom
  line forward, 1.76 m apart outside, 0.93 m deep (z 2.68-3.61), between the rear skid struts (they attach at
  |x| >= 2.67 m; nothing else is under the tail). The nested stack rides with its tread at z 3.05, 0.56 m below the
  hull, and shows from below (`variant_D_below_stowed.png`). The lowest point of the ship stays the skids by
  2.7 m, on any pad.
- **Deploy:** the stack slides aft 0.95 m through the recess's open end and under the chin (0.1 m clearance to the
  chin's underside), clear of the ship; a cradle then lifts its root 0.89 m on two rails at the chin's back
  (x +-0.78, z 2.9-4.05, crossbar on top) to the threshold, where a 0.16 m porch lip meets it; then it hinges down
  and telescopes. Three motions for Unity (slide, lift, hinge plus the telescope), all straight lerps;
  `PlankPivot_D` carries `dep` and `stow` locations as custom properties and `PlankCradle_D` follows it.
- Sections as in 1b: four of 2.9 m, 1.2 m wide, stacked 8 cm under each other (same width throughout stows best in
  a flat recess; narrowing would gain nothing), kick rails, toe plate; 2.9-10.7 m extended.
- **Fits** (`plank_fit`, hinge at y 7.56, tread 3.94): flat pad **7.7 m at 30 degrees**, foot down, reaching 6.7 m
  behind the hinge (5 m behind the skid tips); ground dropping 10 degrees behind the skids: **the full 10.7 m at
  30.1 degrees**, foot down (7 degrees: 9.55 m, 8 degrees: 9.9 m, all at 30); ground rising 10 degrees: 6.1 m.
  Past a 10 degree drop the plank steepens with the foot down, up to the controller's 50 degree limit.

**Open points, defaults chosen:** steepen past 30 degrees up to 50 rather than fall back to the jump (it is walkable
to 50; the 30 degree target now holds to a 10 degree drop); same-width stacked sections; kick rails only (hand rails
would have to fold for the recess); no bells.

Renders (`.../scratchpad/ship/`): `variant_D_plank_quarter_flat.png`, `variant_D_plank_side_flat.png` (door open,
plank down, flat pad), `variant_D_plank_side_slope.png` (10 degree drop), `variant_D_side_stowed.png` and
`variant_D_below_stowed.png` (stowed under the belly), `variant_D_rear_stowed.png` (closed), `variant_D_door_figure.png`
(the 2 m capsule in the doorway), plus `variant_D_rear/quarter/side/rear_open.png`.

**Remaining questions:** whether the recess should get a belly fairing (doors or a skin) instead of showing the
stack from below; whether the housing's 1.24 m overhang should be trimmed to the transom line (it shades the door
nicely but is the tallest thing behind the dish); and the three unanswered ones from 1b: hand rails, the tanks'
size, and which of A/C's leftovers to delete from the file before step 2.

## Step 2: the interior (2026-09-29)

Built by `step2()` in `build_ship.py` on variant D, saved in `ShipStations.blend` (collection `Interior`), renders
`.../scratchpad/ship/step2_int_*.png` (door looking forward, pilot's seat looking aft, the engineering corner, the
side stations, the starboard cat shelf, the comms desk). Lague's frame throughout (nose -Y, floor top 3.83). Unity
gets the mirror image in x, as it did from the old `.blend` (the same import mapping), so port and starboard below
are the pilot's.

- **Layout.** Pilot forward in Lague's seat at his terminal, as today. **Telescope** (starboard, y -6.2..-4.2) and
  **communications** (port, y -4.3..-2.3) are desks 0.86 m deep against the side walls just behind the pilot, each
  with a seat facing its console (pan 0.5 m up, backrest towards the aisle), a sloped screen, keyboard and switches;
  the telescope has an eyepiece column and a feed conduit up the wall, comms a radio rack with dials, a grille and a
  headset hook. **Engineering** (port aft, y 2.3..4.3) is the same desk with a manifold on the wall behind it: three
  risers with valve wheels and gauges and a header pipe, 1.5 m from the door, so the engineer works the door.
  **Lockers** run along the starboard wall aft (y 0.6..5.4, 1.92 m tall, four doors) with the second cat shelf on
  top. The aisle between the side seats' backs is **1.28 m**; the pilot stands up into it. A fixed rear floor plate
  replaces the hatch (Lague's rotating rear floor); the front floor is Lague's.
- **The big pipe** (`Player Height.001`, the conduit with the clamps along the starboard wall at 1.5-2.6 m) is gone;
  in its place a **cat shelf** 0.5 m deep at 1.92 m, mounted on the sloping wall so it overhangs no floor, with a lip,
  a lattice of thin bars as netting (0.3 m tall, so a sleeping cat can't roll off) and brackets, and six beds along it;
  six more on the shelf over the lockers opposite. **Twelve `Bed_00..11` empties**; `CatRescue.Beds` now reads them.
- **Overhead.** Two ducts along the roof at x +-1.55 with hangers, and three frame ribs following the inner skin, so
  the 5 m tube reads as packed rather than empty. The light strip stays.
- **Colliders.** 42 `COL_*` meshes (boxes, one 16-gon disc), each a convex hull: floor, terminal, pilot's seat and
  back, each station's desk/seat/backrest, lockers, both shelves, the transom in four plates round the aperture plus
  eight boxes tangent to the circle (so the doorway is round), the door disc, threshold, porch, recess cheeks and
  cap, the lift rails, the dorsal housing, and one per plank section (riding with it). The doorway's clear circle is
  2.6 m; the capsule (1 m wide, 2 m tall) passes it standing up to 0.4 m off centre.
- **Empties for Unity:** `Seat_<Station>_Point` (camera position, 1.17 m over the floor, facing the console),
  `Zone_<Station>`, `Zone_DoorInside/Outside/Plank` (interaction triggers), `PlankDep`/`PlankStow` (the hinge's two
  positions), `HP_*` as before. Model empties keep Blender's axes (local Z up, -Y the way they face); the Unity side
  turns them.

## Step 3: export and the prefab (2026-09-29)

`export_fbx()` writes `Assets/Graphics/Models/Ship/Ship.fbx` (Lague's visible parts, Variant_D, Interior; modifiers
applied; 173 objects). Blender 5.2's exporter works with the same settings as Elysium's. Unity's import: root node
`Ship` rotated -90 about X, children in Blender coordinates with x negated; the builder keeps that root rotation
(losing it put the door 7 m up). Materials remap by name to `Ship Mat` (two new: `Screen`, `Netting`, made from
`Hull.mat`).

`ShipStationsBuilder.Build()` (Assets/Scripts/Game/Editor, menu Tools/Ship) edits `Space Ship.prefab` **in place**, so
the scene's instance and its references survive untouched; the old prefab is copied first to
`Assets/Prefabs/Space Ship (Lague).prefab` (swap the scene's instance to it to get the old ship back). It removes the
old model instance and the colliders shaped for its interior (Floor, Floor (1), the tanks' Box, Seat, Hatch button,
Hatch control), moves the Antenna collider with the dish, instantiates the FBX at (0, -3, 0), makes every `COL_`
mesh a convex `MeshCollider` on the ship's layer and physics material with its renderer off, and adds: `IrisDoor`
(on a child at the ring's centre), `Gangplank`, three `ShipStation` triggers on the zone empties (seat points as
children turned to Unity's convention), three `DoorButton` triggers, `ShipModules` on the root; and points
`Ship.door` and `Ship.window` at the new parts. The hull wall, leg, skid, RCS and windscreen colliders of the old
prefab stay.

## Step 4: integration (2026-09-29)

- **Door.** `IrisDoor`: 12 pivots swung 60 degrees about their own Y (the door normal); the swing's sign is found at
  Awake by trying both and keeping the one that carries the first blade clear of the axis (the handedness of the
  import decides it). Open in 1.5 s; the `COL_Door` disc switches off at half open. `Ship.ToggleHatch/HatchOpen` keep
  their names and drive it (`Ship.door`; the old `hatch` field is null-safe), so the HUD, saves, `GameSetUp`,
  `PlanetTest` and the multiplayer scope are untouched; `ShipCabin.HatchPoint` and `ShipSounds`' door sounds use
  `Ship.DoorTransform`. `HatchButton` stays for the old prefab; `DoorButton` is the new control ("Press F to open/close
  the door"), inside by the engineering bench, outside under the tail, and at the plank's foot (riding with it).
- **Gangplank.** `Gangplank` on the ship watches `Ship.IsParked`. Parked: fit, then slide aft 0.95 m (1 s), lift
  0.89 m to the threshold (1 s), hinge down and telescope (2.5 s), then its four section colliders switch on. Unparked
  (thrust or a teleport): colliders off at once and the three motions reverse in 1.5 s. The fit is `plank_fit` in
  rays: from the deployed hinge along the plank's centre line at 30 degrees, then shallower to 5 (ground rising), then
  steeper to 50 (ground dropping); the first ray that meets ground between 2.9 and 11.1 m, with nothing along the
  plank under the ground, wins, at 0.35 m short of the hit; no fit means no plank. The hinge's swing sign is found
  by trying, like the door's. **On Fair Weather's pad: 7.0 m at 30 degrees**, foot on the pad (Blender said 7.7 m;
  the hinge sits a little lower on the parked ship). Screenshots `step4_door_plank.png`, `step4_plank_side.png`,
  `step4_outside_quarter.png`, `step4_cabin_fwd.png`, `step4_cabin_aft.png`.
- **Seats.** `ShipStation : Interactable` on each zone: F sits (camera to the seat point facing the console, astronaut
  off, like piloting), F stands up behind the seat: `Ship.SitAt/LeaveSeat/SeatedAt`, and `StopPilotingShip` became
  `StandUp(seat, alongSeat)`, the pilot's path unchanged. The stations do nothing yet.
- **Cats** sleep on the shelves (`CatRescue` finds `Bed_*`, falls back to the old list for the old ship).
- **Modules scaffold.** `ShipModules` on the ship: `Capability` enum, module list (id, capability, hardpoint name,
  prefab, value, mass), `Has()`, `Unlock()` (instantiates at the `HP_` empty, replaces the earlier tier, adds mass
  and resets the inertia tensor). `startWithAllModules = true`: nothing is gated yet.
- **Parking fix.** The new ship would not park on the pad: Fair Weather's roof pad is two facets meeting in a crease
  under the ship (each 1.9 degrees off level, following the ring); the ship stands square on four skids across both,
  but the contact normals PhysX reports for three skids are edge contacts (nearly horizontal, filtered out), so
  `_offLevel` read one facet's 2 degrees and the "settled" test (< 2 degrees for 1 s) never passed. The old ship got
  luckier normals. `Ship` now also parks when quiet for 3 s with the reading under 6 degrees and not improving
  (standing on geometry, not righting).
- **Tests.** `PhysicsTests` gains "Walk out through the door and down the gangplank" (waits for the plank; walks
  aft with the door shut and must stop inside the door plane; opens it, walks out onto the porch and down the plank
  onto the pad, ending on the ground within 1.5 m of the foot's height) and plank checks after the last hard landing
  and the dock landing (deployed, foot within 0.5 m of the ground). The dock test's lowest-collider measure skips
  `COL_Plank*`. `PlayerController.scriptedWalk` is the test hook (a world direction used instead of the keys).
  Editor-only helpers: `ShipSnapshots` (renders from ship space, state line), `ContactProbe` (what a body touches).

**Test results (2026-09-29, `bash tools/physics-tests.sh`): all 10 pass** (the 9 originals plus the walk-out).
Gangplank 7.1 m at 30 degrees on Fair Weather's pad and 7.2 m on the roof pad after the hard landings, foot 0.00 m
above the ground; the shut door stops the astronaut 0.62 m inside its plane; opened, they walk out and down onto
the pad. Hard landings: tilt 0.1-1.3 degrees, within 0.11 m of the parked height, settled in 6-7 s. The dock: skids
0.01 m above the deck, tilt 0.1, 0.07 m/s against the dock, but the ship does not park there within 20 s (it didn't
with the old ship either: the todo's dock-drift item), so the plank check there is skipped with a note until parking
at the dock is solved. Three suite runs on the way found: the fit rays and the plank's foot had to use the physics
pose, not the interpolated transform (a 3 m plank ending 2 m in the air); test targets cached in world space broke
when the floating origin shifted mid-walk (now ship-space, re-derived each step); the stuck-parking rule needed a
smoothed reading (the raw one flickers a few tenths of a degree and reset the window, so the first park took 20-40 s).

**Defaults chosen** where Majeric hadn't decided: the belly recess stays open (the stack shows from below), the
housing's 1.24 m overhang stays as the door's canopy, kick rails only, tanks as rendered.

**Left for later:** the stations are seats with a view and no function (step 6); the airlock cycle, air readout and
sound switch (step 5); module gating and save (step 7: `ShipModules` exists, `startWithAllModules` on); cabin
lighting is still Lague's single strip, so the consoles read dark in game; the ship's inertia tensor is now Unity's
from 42 colliders (an explicit tensor would make landings independent of collider changes); the old ship's `Legs`,
`Hull` and `Window` box colliders are kept as they were.
