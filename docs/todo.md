# To-do

The working list. New suggestions are added here rather than done at once; work always continues on the item at the
top. Order is by priority (the user can move anything up). Done items move to the bottom with the date.

## Next

1. **Bug: a shadow that follows the player and the ship** (user, 2026-09-27), mostly visible by day; it appeared
   after the flickering fix in an earlier session (82f7d26: shadow projection switched to Close Fit, which refits the
   shadow map to the camera every frame: the prime suspect). Not yet caught in captures; *waiting on a screenshot or
   description from the user* (where it falls: round the feet, ahead, on the ship).
2. **Walkways and buildings integrating** (user, 2026-09-27; *to discuss first*): today the geometry overlaps and
   intersects itself (skywalks through buildings, bridges into towers, paths under plinths). Prepare an audit of the
   cases, with options, for the discussion. The user's direction so far (2026-09-27): stairs and paths should all
   join together seamlessly; paths on the ground should be built like the skywalks (a deck, without the rails)
   rather than painted onto the terrain. *Audit and proposal ready for discussion: docs/fair-weather/walkways-audit.md.*
3. **Phase 2 remainder** (plan doc): buildings whiter, less grey (user, 2026-09-27, target `docs/fair-weather/reference-white-structures.jpg`; *second pass done,
   awaiting the user's look*: skylight in the ring's shaders (sky 0.62/0.66/0.74, bounce 0.34/0.38/0.30 on the prefab),
   canopies take 40% of it (they shade themselves), White 0.97, disc-tower rims 1.3-1.7 m. Maybe next: the terrain
   in shade doesn't get skylight yet);
   planted rims on more building types; a look-and-feel pass per district.
4. **Giant solar panels on Fair Weather** (user, 2026-09-27): fancy, giant solar arrays on the station.
5. **Earth-like axial tilt for Humble Abode, and ice at the poles** (user, 2026-09-27): terrain texturing that adds
   snow and ice to the poles, for every terrestrial planet likely to have ice.
6. **Validation after runs**: slopes along paths, every town reachable on foot, plots that failed to fit.
7. **HUD split** (user, 2026-09-27): the astronaut's HUD shows only the ship's location; celestial bodies' markers move
   to the ship's HUD.
8. **Ship's telescope** (user, 2026-09-27; idea): celestial bodies must be found by looking round with a telescope
   and marked before the ship can travel to them.
9. **Space elevator** with a ship dock (earlier backlog).
10. **Binary star system** (earlier backlog; "the sun" becomes "the suns").
11. **Multiplayer networking** (user, 2026-09-27). First decide which networking framework suits this kind of
    physics simulation (n-body orbits, a spinning habitat, floating origin, rideable vehicles), then add it.

## Open bugs

- Orbit-teleport station-keeping gives NaN forces near Fair Weather.
- Debug tools still in the project, pending removal: DebugSnapshot (F9), WalkProbe.
- The player slides out of the ship sideways over the console (interior side walls added, awaiting test). Possibly the
  same cause as the cabin bounce fixed 2026-09-27; retest.
- Humble Abode's ground texture intermittently wrong (user, 2026-09-27: orange-brown blotches seen from orbit, green
  again later). Cause unknown; watch for it.

## Done

- 2026-09-27: development journal (awaiting the user's look): hub and 16 pages in `docs/journal`, by subject, with
  the user's targets and bug screenshots, stories with setup, live demos; special pages on fixes to Lague's baseline and
  how we use AI (with CC0 credits). Published at https://claude.ai/artifact/CjExLBUPbjjuSLBkfHZjvG, linked from README.

- 2026-09-27: the sun reworked (awaiting the user's look): SunSurface.shader now has cellular granulation (two
  generations cross-faded so cells come and go, faded out as they shrink towards a pixel), colour by temperature and
  limb darkening (yellow-white centre to orange edge, no magenta), faculae near the limb, a few small sunspots;
  SunCorona.shader is a smooth fast-falling halo with faint broad streamers, no rays. Checked in LargeSolarSystem and
  RealSolarSystem (the two scenes that use the materials). New editor helper SceneCapture.CaptureBody for review renders
  of any body.

- 2026-09-27: painted ground textured like the grass (awaiting the user's look): paths and tracks dappled grey and
  brown (stone walkways more lightly); crops grown in rows along their strips, dappled leaves over bare soil with
  glimpses of the crop (wheat, pumpkins, lettuce, tomatoes, lavender, sunflowers, kale, tilth), grass verges between
  the strips, fading to the rows' average colour far off so they don't shimmer. New "ground" grid (path weight, crop
  weight, crop) feeds the shader.
- 2026-09-27: Humble Abode's terrain texturing on Fair Weather (awaiting the user's look). The ring's terrain shader
  now follows Lague's Celestial/Earth rules in ring space (two flat greens blended by height and noise, sand at the
  water's edge, banded rock on steep and high ground) with Humble Abode's own palette, read from its Shading asset at
  load so the two stay in step, and the same noise texture. Paths, plazas, yards, crops and the canal keep their
  painted colours (the vertex alpha marks natural ground). Ring-specific: the greens are lifted (the floor is inland,
  a metre above the water) and the shore is measured in metres.

- 2026-09-27: bouncing round the ship's cabin after leaving the pilot's seat in space: in the air, the astronaut's
  speed was measured against the planet below (hundreds of m/s off a ship in orbit), and walls took that out. Now
  measured against the vehicle last touched, and each wall against its own velocity. Also a monorail rider briefly
  carried by the platform edge through the doorway (vehicle floors now win). Physics regression suite added:
  tools/physics-tests.sh (Assets/Scripts/Game/Debug/PhysicsTests.cs), 5 tests, run after any player, ship or
  physics change.

- 2026-09-27: doors and window light: a framed door with a canopy on every building's front (on the real footprint;
  one per house in terraces, shop doors along mixed blocks, three on the civic halls); each building its own window
  light (homes warm yellow or amber, offices white or cool blue, civic white) and its own share of lit windows;
  railings, parapets and balconies never lit; greenhouses all lit warm yellow and ribbed along their vaults' edges;
  glass domes ribbed white along every facet edge.
- 2026-09-27: intentional foliage (14,800 trees, from 20,400). Natural: groves round seeds on a loose grid, each
  dominated by one species, a dense core, a ragged edge and a few seedlings beyond; bushes round the groves' edges,
  rocks in clusters on slopes and at the mountains' feet, reeds in patches by the water; the meadows open. Planted:
  street trees along the paths, trees lining the park circuits, rings round pavilions, sculptures and shelters,
  willows along the shore paths, hedgerow trees along the fields, orchards in grids, garden trees in the lots' back
  corners, rows behind homesteads, rings in the city gardens. No uniform scatter.
- 2026-09-27: performance at the start pad (in Linford): 1,479 batches on average over a day-night cycle (budget
  1,500), 8.2 ms render, from 2,105 and 11 ms: trees' full detail within 160 m, shadows within 60 m; three variants of
  each tree, rock and plant instead of five to seven; small undergrowth near only (110 m), none beyond in near chunks.
- 2026-09-27: rideable trams: hollow cars with a door each side, their floors level with the platforms (raised to
  15 m; roof pads to 21 m); kinematic rigidbodies moved to the ring's end-of-step pose each physics step, after the
  habitat and before the astronaut; the car is the ground's velocity and the frame a standing passenger holds their
  place in; shifted with the floating origin. Tested: board at a station, ride through departure, cruise, a
  floating-origin shift and several stops without slipping. Station decks now follow the ring's curve (a straight
  deck bulged a metre up into the trains).
- 2026-09-27: landing pads on the tram stations' roofs (21 m, over the canal, stairs from the platform; nothing on
  the ground avoids them any more); station lighting (platform edge strips, rail lights, panels under the pad, lit
  handrails on the bridges, skywalks and footbridges).
- 2026-09-27: Fair Weather generator levels 1-8; phase 2 first pass (architectural kit after the reference, paths
  not roads, transitions, landmarks, furniture, the machine beneath); meadows (half the trees); larger lakes and
  mountains; regular stations with pads; a train per station, 15 s stops.
- 2026-09-27 Kiosk pods (glass drum, white bullnose rim, small dome, door) in station squares, city gardens and along the
  city promenades; a low curving planted canopy on slender columns at the back of each station square; plazas
  patterned with a lawn ring cut by four paths.
- Earlier: aurorae, the HUD, planet rotation, undergrowth.
