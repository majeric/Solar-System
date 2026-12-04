---
name: solar-system-facts
description: Quick reference numbers for Heliopause's solar system (LargeSolarSystem.unity) - bodies' radii and distances, moons, gravity, day lengths, the asteroid belt, the space elevator, Fair Weather's ring, the ship. Use when answering Majeric's questions about sizes, distances or scale, or sanity-checking a number.
---

# Solar system facts

Measured in play on 2026-09-29 (centre to centre; orbits aren't perfect circles, so distances drift). The orbits were spread out on 2026-11-22 (Majeric: more evenly spaced); the distances below are the starting ones set then, not measured in play. Check live with
eval if precision matters.

## Bodies (radius; distance from the sun)

| Body | Radius | From the sun |
|---|---|---|
| Sun | 45 km | 0 |
| Icey Twin, Fiery Twin (orbit each other) | 9 km each | 468 km, 496 km |
| Fair Weather (ring habitat) | 1.54 km | 850 km (was 660) |
| Humble Abode (home) | 6 km | 1,600 km, out to about 1,904 (was 979) |
| Cyclops | 15 km | 3,300 km, out to about 4,158 (was 1,992) |
| Sleeping Giant | 30 km | 8,000 km (was 6,502) |
| Ember | 40 km | 20,001 km |

Moons: Constant Companion (1.5 km) 38 km from Humble Abode (moved out from 25 km on 2026-11-22 to clear the elevator; month about 37 min); Tumbling Bean (1.2 km) 66 km and Watchful Eye (2.7 km)
136 km from Cyclops; Lullaby (2.4 km) 90 km, Nightcap (3.4 km) 160 km, Pillow (1.6 km) 280 km from Sleeping Giant.

From Humble Abode the sun is about 3.2 degrees across (5.3 before the orbits were spread), Constant Companion 3.4 (measured at 25 km; smaller by about a third at 38 km), Cyclops about 1.0 at its closest: the system is
compact for its sizes.

## Humble Abode

Sea at exactly 6,000 m; ground near the elevator 6,220-6,302 m; gravity 12 m/s² between bodies, 15 m/s² as the astronaut and ship feel it (see below); day 1200 s (halved from 600 on 2026-11-22; geostationary height 25.1 km, the elevator's counterweight tip 33.9 km, under Constant Companion); axial tilt 23° (LargeSolarSystem.unity; the `PlanetRotation` script's default of 15 is not used here); ice caps from
66°; surface 452 km²; horizon 155 m standing, 1.1 km from 100 m up.

## Fair Weather

Ring radius 1,500 m, floor 400 m wide (canal 44 m, banks to the walls), 96 chunks of about 98 m, circumference
9.4 km, spin gravity.

**Craft gravity** (Majeric, 2026-11-11): the astronaut and the ship are pulled a quarter harder than the bodies pull each other
(`Gravity.CraftScale` = 1.25), the n-body system left alone. So a surface gravity of g m/s² in a body's settings is felt as 1.25 g,
a craft's circular speed is 12% faster than `sqrt(G M / r)`, and the jetpack's thrust is 18 m/s² (the astronaut's prefab). Spin
gravity (Fair Weather) comes from the floor, not from a pull, and the spin is left as it is: a craft's extra quarter there is an
outward push worked out from how fast it is going round (`SpinHabitat.CraftPush`), so the floor's 10 m/s² is felt as 12.5. Use `Gravity.CraftMu` and
`NBodySimulation.CraftAcceleration` for anything a craft feels or flies.

## The asteroid belt

2.2-2.45 Mm from the sun (was 1.33-1.48), 250,000 rocks (1-9 m, 2% boulders 15-20 m), 75% in 300 clumps, 5 hills built like Tumbling
Bean, gravel round the camera.

## The space elevator

On Humble Abode's equator; the cars ride about 17.3 km (the ride was 8 km in about 175 s at up to 130 m/s with the 600 s day; not timed since); two glass cars on opposite faces of the
ribbon; stations at the base (on the base's roof, reached by a 109 m ramp) and at the top dock just below
geostationary height, with an airlock.

## The ship

About 12 x 15 x 19 m; four stations (pilot, telescope, comms, engineering); a 2.6 m iris door; the ladder reaches
about 3.5-4 m.

## Physics

n-body step 0.01 s (Universe.physicsTimeStep), semi-implicit Euler; speeding the game up by more steps keeps orbits
stable but costs CPU; bigger steps destabilise the tightest moons first.
