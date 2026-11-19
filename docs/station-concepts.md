# Stations: what is wrong today, and three concepts to choose from

Majeric, 2026-11-11: "Stations need a design because the ramps att the end often just hang off cliff etc...All external
edges should be stepped. They can be raised if needed but favour stations that stay on the ground." "Also redesign the
stations so that they have integrated landing pads. I think that would be a good double use of them." "Instead of
stepped terrain. Can you create a sloped terrain that has a stepped feature? Like stairs?" And the terraces rule, amended
the same day: "minimize the use of terraces".

**Decided by Majeric, 2026-11-11: Concept 2, the Pad Bridge** (chosen over the agent's recommendation of Concept 3): the
landing pad on a round deck over the track, a glass hall beneath, its stairs doubling as the footbridge, the station
itself on the ground. Nothing built yet. Drawings (plan and side, with
the ground at 0, 10 and 25 per cent): `Snapshots/intersections/stations/concept-N-plan.svg` and `-side.svg`, with
`draw_stations.py` to redraw them. The station is one piece of the intersections' kit (`docs/intersections-kit.md`).

**Changed by Majeric, 2026-11-15, from snapshots of the built station** (built 2026-11-18, world rebaked from clearing
the old lanes, 2.0 minutes; awaiting Majeric's look):

- **No forecourt** (YMR3: "This square connect to the train station and pad doesn't really work. We should jsut remove
  it from the design entirely."). The street's flight comes down the back to the land and its foot is the street's
  socket (`StationMeasures.StreetSocket`, `StationSite.StreetFoot`); no forecourt bench is levelled, and the station
  holds the flight's strip as its ground. Where this page says forecourt below, read the street flight's foot.
- **No turnouts in a station** (R9HK: "Rail splits while in station. We can't do that."). `StationStraight` is 70 m
  (was 50, 4 m past the plinth's end): the platform's half, the plinth's end and its courses at 47 m, a flight and 10 m.
  All 27 turnouts stand 70 m or more from their station's centre. Humble Abode's layout asset only; Fair Weather's is
  still 50.
- **Handrail posts reach their rail** (QKHR: "railings need to connect."): a post stands from its tread to the rail's
  underside where it is, not to the rail's height over its own tread.
- **The deck's rail is open at its two stairs** (M4L4: "There' needs to be a gap where the landing pad meets the
  railing."): two swept arcs in place of a whole ring.

## Stations today (read from the code)

- **The model** is one straight graph that knows nothing of the ground (`GeometryNodes/Editor/World/RailGraphs.Stations.cs`):
  a platform slab 76 m long and 6.6 m wide, 0.95 m over the rail; a ramp at each end, a 7 m box tilted 8.5 degrees whose
  foot is at rail level 45 m from the middle, with bare sides up to 1 m high; posts, a 72 m solar canopy, benches,
  planters, signs, five real lamps.
- **Placing** (`World/Build/Rail/RailNetwork.cs` 200-234): at the stop, on the outside of the curve, built once by the
  first line through the node. A through station stops at the node; a terminus 34 m inside the line's end.
- **The track** is level on a 50 m straight each way; the node may stand up to 15 m over or under its ground.
- **The spot** (`WorldCorridorsBaker.StationSpot`): the cell's seed, unless the ground changes by more than 12 m at
  100 m out on average; then the best of 16 spots within 45 m.
- **Its ground** (`WorldStreets` `PlatformBench`): a strip 10 m each side of each line, at the track's level, from 10 m
  behind the node to 79 m along; beyond it the ground returns at 1 in 2 for up to 45 m, and past that any height left is
  a sheer step.

## Why ramps hang off slopes

1. The ramps belong to the rails, not the ground: their foot is at rail level wherever the land is, and nothing carries
   a walker from there to the town.
2. The station's ground is a 20 m strip at track level with raw earth banks up to 22 m high. A path from the side meets
   a bank or the ramp's side (snapshot 7KAH).
3. A level straight on a slope: ground falling 10 per cent along the line puts one end 4.5 m into a cut and the other on
   4.5 m of fill; at 25 per cent, 11 m.
4. A terminus overruns its ground: the platform reaches 4 m past the rail end and its ramp 11 m, where there is no bed;
   at the inner end it runs 29 m past the straight, onto the curve.
5. The throat starts 5 m past a through station's ramp foot, so turnout legs and guide rails run through the ramp
   (snapshot HYRM).
6. Only the first line gets a platform; a second line can run through it.
7. No sockets: a layout station's forecourt is empty, so streets and paths don't know where to arrive.
8. `StationSpot` scores a fall along the line the same as one across it; along is the bad case.
9. From a distance the strip is smaller than one triangle of the far ground, so the low end seems to float.

**To fix whichever concept is chosen:** the station's own edges sized from the real ground in place of the ramps and
the strip; one levelled pad of ground owned by one generator; a straight as long as the platform's half, its end works
and 10 m, measured from the buffer at a terminus; one station per node for all its lines, a platform face per track;
the forecourt and path sockets filled; `StationSpot` scoring the fall along the line.

## Common to all three concepts

**The edge.** Every outer edge of the platform, forecourt and pad: a stepped stone edge (up to three courses 0.3 m high
with 0.45 m treads, the province's stone, planted on top in towns), then a smooth graded slope of mown grass (1 in 3,
steepened to 1 in 2 where that would run past 20 m), with flights of stairs laid on the slope at every socket (2.4 m
wide, a landing every 12 risers, a 1 in 12 ramp beside the street's flight). A terrace only as the last resort, one per
concept, where the slope would run more than 20 m into the hill. An end goes up on stone piers only where it would
stand on more than 6 m of fill.

**Level.** The station asks the railway for a level balanced over its whole footprint, not the node's own ground, which
halves the edge heights.

**The pad.** A 15 m disc 0.3 m proud inside a 3 m apron (36 m across); nothing above the deck inside the apron; a clear
approach sector kept off the contact wire (5.2 m over the rail) and the canopy; a ring of real bollard lamps at the
apron's edge.

**Materials by role.** Edges, steps, piers and walls: the province's stone. Canopy, hall and posts: white. Glazing:
blue glass. Platform edge, signs and handrails: cyan. Pad deck: grey with white markings. Benches and fence: timber.

**Scaling.** The platform stays 76 m. A village halt has one face, one 12 m shelter, a small forecourt and one pad; a
town is as drawn; a city has two or three tracks with an island platform and two pads; the capital is city size with
the concept's hero feature enlarged.

## Concept 1: Garden Plinth

One low stone plinth at platform level holds the platform, the forecourt (34 x 24 m) and the pad side by side on the
town side, with a garden behind the forecourt. A pilot walks 20 m on the level to the platform; no level changes inside
the station. Footprint 96 x 50 m plus the graded slope. On a 25 per cent slope across the line the uphill side needs
the one terrace, a 4 m stepped wall. **Weak point:** the widest earthwork of the three.

## Concept 2: Pad Bridge

A 36 m round deck over the track at mid-platform, its top 6.8 m over the rail, carries the pad; a glass drum hall
stands under it, and its stairs double as the footbridge, as Fair Weather's monorail stations already do. The forecourt
is at the town's ground. Footprint: a 92 x 16 m plinth, the least ground of the three, and no terrace at 25 per cent
across. **Weak point:** the pad is raised (about 45 steps from the platform), against "favour stations that stay on the
ground"; the heaviest structure; the ship lands over the train.

## Concept 3: Station Steps (the agent's recommendation)

A narrow platform plinth (84 x 12 m) ends at the town end in broad stone seat steps, 24 m wide, built on the graded
slope, taking up to 6 m of fall. At their foot are the forecourt (32 x 20 m) and the pad on its own low plinth, both at
the town's level, so a pilot steps off the pad into what is also the town's square and climbs the steps to the train.
The steps are the station's hero item. Footprint: an L about 130 x 66 m. **Weak point:** a 40 m walk from pad to
platform; turnouts limited at the town end; where the ground falls steeply along the line the pad's head goes up on
piers and the high end takes the one terrace.

## The question

Where the ship's pad sits: at the town's level beside the forecourt (3), at the platform's level beside the track (1),
or on a deck over the track (2).
