# The world plan

Majeric and Claude, working it out together. Started 2026-10-25. A living document: what we've agreed, what's still
open, and what we haven't talked about yet. Nothing here is built until we agree it.

## Handover: start here in a new session

Written 2026-10-25 at the end of the planning conversation, so a fresh session can pick up the plan without the
noise of the session that made it.

**How we're working now.** Majeric is guiding. The previous approach (many agents, fast rough-ins, each fixing its
own slice) produced competing systems and fixes that broke each other. So now:

- **One thing at a time.** Talk it through before building; don't run ahead of the conversation.
- **Majeric decides; Claude offers an honest view.** Majeric: "I don't know what the right answer is... so don't
  defer to me... let's see if we can find the right answers together."
- **No agents without asking.**
- **Done means Majeric has seen it.**
- **Built in layers, reviewed at each one** (Majeric, 2026-10-25: "I want to build this out in layers so I want to
  review the results at each layer"). Each layer ends with a result Majeric can look at; the next starts after.
- **Research first, solve the seams, step back at checkpoints:** the `research-before-solving` skill and CLAUDE.md.

**The principle.** Plan everything (location and layout, as data), then build what the plan says. The builder never
decides where something goes. Macro to detail.

**Progress (2026-10-25):** the height framework below is built, steps 1 to 6 (see "Built so far" under The base
layer). The next layer is the cells over the whole planet (see "From the height map to the cells").

**The first step.** Build the height framework (see "The base layer" below), as a fresh system in its own folder,
separate from the old world code:

1. **The world triangles:** the planet's existing octahedron sphere grid. A direction from the centre finds its
   triangle by arithmetic: which of the 8 faces, then which cell of the face grid.
2. **One height per vertex,** taken from the planet's own terrain at each vertex direction (reusing the planet's
   shape code), baked to a file.
3. **The query:** any point's height as the barycentric blend of its triangle's three corners.
4. **The output:** a height map of the whole world (an image plus the raw numbers).
5. **Proof:** tests showing the exact vertex heights come back, in-between values are sensible, and it agrees with
   the planet as drawn.
6. **The interface:** a Unity window, "World Layout", with this layer's panel (resolution, bake, the height map
   image). Later layers add panels; the ocean's height comes with the next layer (the shoreline).

Open before starting:

- **Triangle size.** Claude suggests the planet's near-mesh resolution, so the drawn ground and the framework agree
  exactly.
- **Who builds it.** Claude suggests doing it itself, step by step, so Majeric sees each part.

**Where things are in the code:**

- **The planet's mesh:** `Assets/Scripts/Celestial/SphereMesh.cs` (octahedron, subdivided per face).
  `Assets/Scripts/Celestial/CelestialBodyGenerator.cs` builds the LOD meshes (`resolutionSettings`, `GetLODResolution`)
  and the collider. The terrain height comes from the body's shape compute (`Assets/Scripts/Celestial/Shape/
  CelestialBodyShape.cs`, which also has the `HeightEdits` hook used by the ground edits).
- **The old world code, set aside but mined as needed:** `Assets/Scripts/Game/World/` (Plan, Build, Ground, Kit,
  FairWeather), plus `docs/world-builder.html`, `docs/world-kit.md`, `docs/world-performance.md` and
  `docs/loading-strategies.md`.
- **Worth keeping:**
  - `World.PlanetPose` (convert between the planet's frame and physics using the rigidbody pose, never
    `body.transform`);
  - the kit catalogue (`World/Kit`) and the building graphs;
  - the railway clearance check;
  - the performance survey (`tools/perf-survey.py`, `World/Editor/PerfSurvey.cs`);
  - `CountrysideViews` render helpers;
  - the coloured frame-rate readout (F3) and F8 snapshots.

**Lessons from the session that made this plan:**

- **Floating objects:** the planet's rigidbody is interpolated, so its transform sits up to ~3 m from its colliders.
  Things placed through `body.transform` floated or sank. Some floating buildings near Teakside are still
  unexplained (to-do `floating-dark-towers-teakside`).
- **Popping:** ground patches arriving or leaving cleared and rebuilt the cells under them. Never clear live
  content to rebuild it.
- **Railway structures were derived after the route was chosen** (deep cutting became a tunnel, high bank a
  viaduct), giving accidental tunnels under rivers, huge viaducts and lines through each other. Route by cost
  instead (see "How routing should work").
- **Several sources of ground height disagreed** (coarse mesh, baked samples, fine patches, raycasts). Hence one
  height authority.
- **Cells were filled instead of containing things;** settlements shrank by accident when the cells did.
- **Agents working in separate slices broke each other's work;** a fix passing its own check isn't done.

## Where we are

2026-10-25: the layout plan is enough to build a foundation layer. Decided:

- **The first thing to build is the height framework:** the world triangles, one height per vertex, barycentric
  interpolation for any point, and a height map of the whole world back out of it.
- **The existing world-building code is set aside.** We build a new, unified system and pull in and adapt the old
  code as each layer needs it.
- **Every layer is tunable by a person.** Majeric: "If I want 7 regions instead of 6, I'd like to be able to open an
  interface that gave me that kind of control. The height of the ocean." Each layer's settings live in one Unity
  window, layer by layer, and changing them re-plans from that layer down.

## Why this document

There are a lot of competing ideas, from the broad to the specific, and several systems built on different
assumptions. Fitting them together has been the hard part. This page irons them out from the macroscopic to the
detail.

## Agreed so far

1. **Plan first, then build.** Everything is planned (where it goes and how it's laid out) before anything is built.
   "One needs to plan where everything goes before one can build the thing that actually goes there."
2. **Two separate jobs.**
   - **Planning** decides location and layout. It's map data only (points, outlines, lines, heights, labels), cheap,
     deterministic, and covers the whole planet.
   - **Building** turns the plan into geometry near the player. It makes no location decisions: it only reads the
     plan.
3. **The builder never decides where something goes.** If it needs to, that decision belongs in the plan.
4. **A cell's type is what it contains, not what fills it** (a farm or two, a copse). Only settlements fill their
   cells.
5. **The Voronoi cells are part of the look.** "There's something about Voronoi and low-poly together... when you
   fly over real landscapes, you see it all subdivided where humans exist." So the cells stay visible as a
   patchwork where people live and work (each cell its own tint, some edges marked by hedges, walls, tracks or tree
   lines), and fade where they don't (woods and wild land blur together). How exactly is still open.

## Open questions

- **How detailed is the plan?** Claude's view: the plan holds anything another layer must avoid (outlines and lines:
  field boundaries, copse outlines, track corridors, plots), and the builder fills them (individual trees, crop plants,
  wall pieces). Not yet agreed.
- **The order of the planning layers** (below): is it right?
- **Ground shaping:** planned as edits by each layer and cut once, together, by the builder?

## The base layer: the world triangles

Agreed 2026-10-25.

- **A definitive layout.** Laying things out on a planet's surface needs one definitive layout that everything
  reads, with heights included.
- **The base world is a fixed set of triangles over the whole planet** (a regularly subdivided sphere, so each
  vertex's place on the sphere follows from its index).
- **One height per vertex,** stored in a texture or array indexed by the vertex. Triangles share vertices, so
  nothing is stored twice and there are no cracks.
- **The height anywhere** is found by locating the triangle a point falls in and blending its three corner heights
  (barycentric interpolation): exact on a flat facet, and in keeping with the low-poly look.
- **This is the one source for the ground's height.** Everything else reads it.

Open:

- **How big the base triangles are,** which sets the planet's own shape detail.

How detail is added on top of the world triangles is a separate conversation.

**It must serve Fair Weather too** (Majeric, 2026-10-25: "I want to make sure that this solution is modularised
enough that we can apply it to Fairweather as well"). Only the grid is shape-specific: a planet's is the octahedron
sphere, the ring's will be a strip round the inside of a cylinder. Each grid answers the same questions (its corners,
its triangles, which triangle a point is in and with what weights, which way is up), and everything above it (the
heights, the query, the height map, the window, every later layer) reads only those answers. Heights are measured up
from the grid's base surface, which on the ring points inward, toward the axis.

Built so far (`Assets/Scripts/Game/Layout/`, tests `tools/layout-tests.sh`):

1. **The world triangles** (`WorldTriangles`): the planet's own grid; a direction finds its triangle by arithmetic and
   a step or two of walking, weights by central projection. Reviewed 2026-10-25.
2. **The vertex heights** (`WorldHeights`, `Editor/WorldHeightsBaker`): Humble Abode baked at 600 divisions, 1.44
   million corners, -490 to +820 m, 22 MB in `Assets/Generated/Layout/`. Heights from the shape with the sites'
   terraces, without the old world's edits; the corners jittered by the shape's own perturb pass, as drawn.
   Reviewed 2026-10-25.
3. **The height query** (`WorldHeights.HeightAt`, `GroundAt`): the height where a point's up line meets its
   triangle's flat facet, worked in double precision, so it is the drawn ground itself (a plain blend of the corner
   heights is up to about 0.4 m off on steep ground). The grid is behind `ISurfaceGrid` (`SphereGrid` for planets),
   so Fair Weather's ring can plug in its own. Heights are stored in metres above the base surface. 100,000 queries
   take about 0.2 s.
   Reviewed 2026-10-25.
4. **The height map** (`WorldHeightMap`, `WorldHeightsBaker.BakeHeightMap`): every pixel the query at its centre, in
   the grid's own map projection (a planet's is longitude by latitude, longitude 0 at +z, 90 east at +x, north at
   the top). Humble Abode at 4096 x 2048, 9.2 m a pixel at the equator, built in about 4 s: a float EXR of metres
   (30 MB, for Blender or GIMP) and a shaded PNG (9 MB), both in `Assets/Generated/Layout/`.
5. **The proof** (`Editor/GroundAgreement.Check`, run in play): 99.3% of the near mesh's 1.44 million vertices and
   99% of 20,000 rays dropped on the collider match the framework to within a centimetre. The rest (10,543 vertices,
   up to 117 m out, in clusters) is the old world code still editing the ground in play: its rail beds install
   permanent edits before the planet is made, and its streamers install live ones. The edits in place now account for
   1,371 of them; the rest were in place when the planet was built. Majeric chose to switch them off
   (`World.GroundEdits.Off`, true for now): then every one of the 1.44 million vertices matches within 1 mm, and the
   collider within 12 mm (mean 2 mm, physics rounding). The framework is the ground as drawn and walked on.
6. **The World Layout window** (Heliopause > World Layout, `Editor/WorldLayoutWindow`): pick a body; the ground's
   panel shows the grid, the baked heights and their range, the map's width, "Bake heights and map" and "Rebuild the
   map only", and the height map with the height under the cursor. The layers to come are listed below it, greyed
   out, each to get its own panel.

## From the height map to the cells

Talked through 2026-10-25, the order revised the same day. Once the height map is fixed, the world can be decided
from it in order:

1. **The Voronoi cells over the whole planet,** land and sea alike, all about one size (~150 m, roughly 20,000
   cells on Humble Abode).
2. **The shoreline:** sea level against the height map labels each cell by what it contains: land, shore, sea or
   deep sea. **Cells stay whole** (Majeric): the coast runs through the shore cells rather than cutting them.
3. **Climate:** from latitude, height and distance from the sea; nothing new to invent.
4. **Natural lines (rivers):** water follows the height map downhill; hollows fill to lakes.
5. **Regions, grown over the cells:** each region is a group of whole cells, grown out from seed cells, with
   crossing a ridge or river made costly so borders settle along the cell edges nearest them. Regions can take in
   their coastal waters.
6. **Settlements.**
7. **Human lines (railways, lanes, roads).**

Why cells before regions (Majeric, 2026-10-25: "I think we got the region and voronoi subdivision backwards"):
borders then fall on cell edges with nothing cut, which is how Azgaar's Fantasy Map Generator and Paradox's
provinces work; and changing the number of regions only regroups the cells, leaving everything under them in place.
Why the whole planet (Majeric: "We can just label the ocean more for sea and deep sea"): one structure everywhere,
the cells near the shore already carry jetties, moorings and lighthouses, open sea costs almost nothing, and Fair
Weather (all land) works the same way.

**Decided 2026-10-25: cells stay whole; every exclusion is a claim** (Majeric: "Regardless if the rivers cut the cells
or not, they have to be exclusionary areas... it entirely depends on how we manage exclusionary areas within a cell",
then "Keep the cell whole"). A claim is a shape with a kind: a line with a width (river, railway, lane, hedge) or an
outline (lake, junction, cliff, plot). Each layer adds its claims in plan order, and a later layer never takes ground
an earlier one claimed (the shared claims map). A cell's usable ground is the cell less the claims on it; a cell
crossed by a river has two usable parts, one each side. The per-cell images' claims channel is drawn from the claim
shapes, which stay the truth. Cell topology never changes, so regions, lanes and streaming keep their cells whatever
a later layer claims. A river's width grows with the square root of its flow (Leopold and Maddock's hydraulic
geometry), so its claim widens downstream; banks (towpaths, reeds) are a margin per kind, to settle with the other
corridor widths.

Decided the same day: **rivers run through the cells**, not along their edges (Majeric: "running along the cell edges
might be weird. The geometry might not work as nicely"). A river crossing a cell claims its strip, leaving a usable
part on each bank.

**Regions, built 2026-10-25** (`WorldRegions`, `Editor/WorldRegionsBaker`, the window's Regions panel): seats spread as
far apart as they can be over the land (only on landmasses with a fair share of it), then each region grown over the
cells cheapest first: distance, plus climbing either way (borders settle on ridges), plus crossing rivers (dearer as
they widen), plus going over water; a region with more than its share of land grows more slowly (balance). Each takes
the sea two cells out from its coast; the open sea is nobody's. Humble Abode with six: 61, 43, 32, 49, 31 and 25 km² of
land. First look: the two ice caps each made a whole region, and regions reach across straits to islands.

**The ice caps are one international region** (Majeric, 2026-10-25: "They can be an 'international region' with
research stations"): land at least half icy (the climate's ice) belongs to no province; seats stay off it, provinces
don't grow over it, and its coastal waters are international too (coastal waters go to whoever holds the nearest
coast). Research stations go there in the settlements layer. Humble Abode now: six provinces of 23 to 61 km² of land,
and 24 km² of international ice.

**Settlements, built 2026-10-25** (`WorldSettlements`, `Editor/WorldSettlementsBaker`, the window's Settlements panel):
each land cell scored for founding a place (gentle ground most, then a river, the coast, a kind climate; never ice),
the planet's capital (Teakside) round the elevator's site, then each province's cities, towns and villages, biggest
first, each at the best free cell that keeps its distance from places already there and has room for its whole
footprint; research stations spread over the international ice. Each place grows from its centre over its gentlest
neighbours in its province and records each cell's ring out from the centre (for core, inner, suburbs, outskirts).
Humble Abode: the capital (40 cells), 11 cities (24), 30 towns (6), 42 villages (2) and 3 research stations, 571
cells. Names to come.

**Routes (railways), built 2026-10-25** (`WorldRoutes`, `Editor/WorldRoutesBaker`, the window's Routes panel): main lines
join the capital and the cities as a relative neighbourhood graph (two are joined unless a third is nearer both);
branches join each town, nearest first, to the nearest place already on the network; villages wait for the lanes.
Each line is the cheapest path over the cells with each step's climb priced in: beyond the grade (3% main, 4%
branch), the cheaper of the earthworks it would need or a tunnel or viaduct, plus bridges, lakes and undersea
crossings. Then the track's profile is fitted within the grade and each stretch labelled from its height over the
ground. A first try searched the track's height too, so the search itself chose each structure; on ground this steep
it made lines spiral back over their own cells to change height, and took 35 to 60 seconds, so Majeric chose this way
(it takes a quarter of a second). Humble Abode: 14 main lines and 30 branches, 178 km, of which 66 km viaducts and
50 km tunnels; 22 lines join places too far apart in height for their grade and climb steeper (rack sections).

**Land use, built 2026-10-25** (`WorldLandUse`, `Editor/WorldLandUseBaker`, the window's Land use panel). Land use
says what each whole cell is for; a cell crossed by a river or a railway can still be a farm, and the claims inside it
come later, when cells are laid out (Majeric: "you could have a farm claim a cell with a river, it would just need to
accommodate the river"). Each land cell is worked from its nearest place over the ground (climbing makes it further),
in multiples of that place's reach (a village's 400 m, larger places by the square root of their size): gardens and
allotments nearest, then fields on gentle ground (under 10 degrees), pasture and orchards on the gentler slopes,
woods on the steeper ground (a Terraces land use, for slopes to 30 degrees, was planned and is dropped: Majeric,
2026-11-04, "No land terraces. I don't know where we got that idea but initial plans looked aweful."); then rough pasture and managed woods out to 2.2 reaches; then the wild;
bare rock wherever the ground is steeper than the rock slope. Humble Abode with rock from 38 degrees: 571 settlement,
181 gardens, 673 fields, 272 orchards, 665 terraces (a land use since dropped), 578 pasture, 651 rough pasture, 1,300 woodland, 1,069 wild,
3,564 rock cells: nearly half the land is bare rock. **Decided: rock from 50 degrees** (Majeric: "steep slopes become
woods and wild instead"): 1,698 rock, 2,339 woodland, 1,896 wild; what kind of wood or wild each is comes with the
next layer.

**Woods and wild, built 2026-10-25** (`WorldCover`, `Editor/WorldCoverBaker`, the window's Woods and wild panel): what
grows on each wood, wild and rock cell, from its climate band and wetness. Woods: rainforest, mangrove on wet tropical
shores, bamboo where the tropics are dry, evergreen in the warm band, beech (wet) and oak in the temperate, birch (wet)
and pine in the boreal; woods within 1.5 reaches of a place are managed coppice. Wild: savanna and scrub where dry and
warm, meadow (wet) and heath in the temperate, bog and heath in the boreal, tundra in the cold, fell on high ground
beside the rock; the rock itself crag. Humble Abode: 1,425 coppice, 326 rainforest, 202 mangrove, 172 evergreen, 165
oak, 174 birch, 69 beech, 23 pine; 394 savanna, 323 heath, 245 bog, 203 meadow, 182 tundra, 326 fell, 1,698 crag.

**Special places, built 2026-10-25** (`WorldSpecialPlaces`, `Editor/WorldSpecialPlacesBaker`, the window's Special places
panel), as Majeric agreed: every settlement's hero at its centre, chosen by its setting (cities their downtown; towns a
bridge house by a river, a harbour light on the coast, a clock tower on high ground, else a market hall; villages a
mill, a harbour light, a chapel, a great tree among woods, else a well); landmarks at the planet's notable features
(the highest local summits, island follies in the largest lakes, lighthouses on the sharpest capes, waterfalls where
rivers drop furthest, the highest viaducts, ancient trees in the biggest natural woods); and ancient sites (ruins,
temples, standing stones, old gantries on the coast) in each province's woods, wild and rock, far from its places,
never on farmland. Landmarks and sites keep 700 m apart and stand outside settlements; each will claim its spot when
cells are laid out. Humble Abode: 144 special places, 84 of them heroes. Names to come.

**Claims, built 2026-10-25** (`WorldClaims`, `Editor/WorldClaimsBaker`, the window's Claims panel): the ground the layers
have taken. Strips for each river stretch (its width, growing downstream, plus 4 m banks each side) and each railway
(9 m main, 4.5 m branch, plus 3 m margins); spots round landmarks (20 m) and ancient sites (30 m); whole cells for
settlements and lakes. Each cell's usable share is measured by sampling it every 5 m. Humble Abode: 470 river
stretches, 44 railway lines and 60 spots; 754 whole cells; 1,423 cells partly claimed, 262 ha of them. The strips are
straight from cell centre to cell centre for now, so they bend sharply at each centre; smoothing them into curves (and
the bridges where they cross) belongs to the corridors and intersections still to come.

**Curves and crossings, built 2026-10-25** (`WorldCorridors`, `Editor/WorldCorridorsBaker`, the window's Curves and
crossings panel; the claims now follow them). The long lines' final shapes, decided whole before they are cut into the
cells. Rivers are joined from their stretches into whole courses (source or confluence to mouth or confluence) and
rounded by corner cutting. Railways sharing cells share one corridor: the lines are merged into one network over the
cells, and each stretch between stations and junctions is smoothed once, then laid out as straights and curves (see
How trains split and merge, below); the track's height is carried along. Then the crossings are found and typed: a bridge where a railway crosses
a river, a junction where lines part out in the country, a confluence where rivers join, a grade crossing where two
railways truly cross (none on Humble Abode: crossings beside a shared station or junction belong to it). Each claims
its ground. Humble Abode: 172 river courses, 78 railway stretches, 59 bridges, 19 junctions, 43 confluences; 15
stretches keep a curve tighter than their kind allows where the stray limit holds them near their path.

**Where railways cross rivers, decided 2026-11-04** (Majeric: "the river needs some sort of diversion pipe or
something"; chose "C: A, else B"). Every crossing had been the same 32-48 m gap, and where a line ran in a cutting at
the river's level the "bridge" was a pit with the river at rail level. Now the track fitting gives each crossing a
floor and a ceiling: a line rises over the river where its own grade lets it (a culvert for a stream of 5 m or less,
the bank continuous over it and stopped square at its headwalls in the channel; a bridge for a wider river, its banks
untouched under the deck), else passes under, the stream carried over the cutting in a trough (as at Roade Cutting,
1838); deep enough, it is in a tunnel already. A crossing inside a node's level stretch raises the node a few metres,
as a lake's rim does. Humble Abode: 31 culverts, 11 bridges, 2 troughs, 8 tunnels (`RailAlignment.RiverCrossings`,
`NodeKind.Culvert` and `Aqueduct`, `LayoutEdges.RiverCrossings`).

**How trains split and merge, built 2026-10-30** (`RailAlignment`; Majeric: "it splits at right angles and obviously
trains can't make those kinds of turns"). Real railways: a line only ever leaves another along its direction, through a
turnout, and then curves away; the frog is 1 in N (1:9 about 40 km/h on the diverging road, 1:12 about 60, 1:15 about
80, each about 32, 38 and 47 m long; rule of thumb, twice the frog number in mph); a curve's speed comes from
r = G v^2 / (g (cant + deficiency)), so 160 mm cant and 100 mm deficiency give about 120 km/h at 630 m; a 100 km/h line
wants 40 to 80 m of transition; level junctions cross on the flat under signals, flying ones lift a line over; a station
keeps a straight for its platform with a ladder of turnouts (the throat) beyond. Games: OpenTTD can forbid 90 degree
turns outright; Transport Fever's tracks are curves with a speed that falls with radius, and a switch forms where a
new track leaves another at a tangent (from memory: the searches found no primary source for either).

The numbers we use, in the Curves and crossings panel (`CorridorSettings`, kept beside the smoothing they replace, not
moved to `RouteSettings`): main line 300 m (about 80 km/h with cant); branch 190 m, the curve of a 1:9 turnout, so a
branch leaves and carries on at one radius; turnout 40 m, the ladder's pitch; station straight 50 m each way (the
platform is 76 m); junctions under 500 m apart merge into one ladder (two sets of turnouts plus their curves need that).
Lines stay level one and a half turnouts past their last turnout, and bores keep 200 m off a meeting
(`WorldTunnels.OpenAtMeeting`).

How it's laid out: each node takes one direction, from the straightest pair of lines, main lines first; those run
through and the others leave at turnouts, widest first; a line that would have to loop leaves the other way along the
node. Each end is joined to the routed path 3 to 6 radii out by the shortest curve, straight and curve (a Dubins path);
between those the path's corners become circular curves at the tangent points a surveyor would use, corners too close
to turn being merged or dropped. Heights are fitted afterwards over the network, so the grade holds. Humble Abode: 66
stretches became 49 (17 short links merged), 27 turnouts, 0 stretches under their radius (16 before, tightest 11% of
it), the worst angle at a node 2.4 degrees over the first 10 m (89.7 before), and no point over its line's grade (21
times it before). Not modelled: transition curves and cant (the curve starts abruptly; the train is kinematic) and double
track (a line is one centreline). 14 lines are still marked as rack lines by `Route.grade`, up to 25%, because
their stations stand further apart in height than a grade can climb: routing's question, not this one's.

**Heights over the real ground, built 2026-10-31** (`RailAlignment.FitHeights`, found running the train). The heights
were the cells' means carried along, so they knew nothing of the ground between seeds: stations stood 125 m under or
71 m over their towns, and grades changed at a point. Now the track is fitted to `WorldHeights` itself along the laid
line (the sea's level, a lake's surface and a little). Stations
take the level of their ground and give way a tenth as readily as a junction. **Vertical curves:** real lines use
parabolas of 2000 m and more (about 0.35 V^2 at V km/h); here a moving average over 2 x grade x radius, which provably
keeps both limits (the mean of grades can't exceed them, and changes by at most 2g over the window), 160 m at most, so
steep lines run about 800 m. A grade can rise to reach a station: 6% on a plain line, 12% on one already steep, 45% on
a rack line no train runs (a funicular's, for cliff towns). **Stations are never in a bore:** a bore can't carry on
through one, and a line alone on its side opens only past its platform and turnouts. **Trestles** (`RailPiers`): real
ones stop at about 40 m. Over that, stepped towers every 60 m with a haunched girder; heights themselves are the
terrain's (a deep valley on a 3% line), and only routing can go round: still up to 282 m over land.

**Lanes, hedges and walls, built 2026-10-25** (`WorldLanes`, `Editor/WorldLanesBaker`, the window's Lanes panel; the
claims take them in). Every cell edge stored once (its two corners, the two cells it parts, what runs along it). Lanes
join every settlement on each landmass along the cheapest edges (climbing, rivers and railways dear), then every farmed
cell gets a lane along one of its edges, its gate. The other edges between farmed cells are boundaries: dry-stone
walls on steep (18 degrees), high (250 m) or dry ground, fences in the tropics, hedges elsewhere; edges among woods and
wild are left open. Where a lane meets a railway it crosses on the level, or over or under a bridge where the track is
in a cutting or up on a bank; a narrow river is forded, a wider one bridged. Humble Abode: 4,414 lane edges, 1,116
hedges, 1,924 walls, 504 fences; 79 lane crossings (4 level, 23 over the line, 29 under it, 16 fords, 7 river
bridges); laid in 1.6 seconds.

How the layers are stored so far: one whole-planet file of shapes per layer (curves as points every 10 m with widths
and track heights; crossings as kind, centre and radius; cell edges as two corner numbers, two cells and a kind; claims
as strips, spots and whole cells), about 4 MB above the heights. Next: cutting them into the predefined per-cell files.

**The cell plans, built 2026-10-25** (`CellPack`, `CellPlan`, `Editor/CellPackBaker`, the window's Cell plans panel):
every layer cut into the predefined per-cell plans. Each plan stands alone in its own frame (metres east and north of
its seed on the plane touching the planet there, taken along the line from the centre so it goes back exactly): its
outline, its neighbours and what runs along each edge; its use, cover, shore kind, climate, usable share, region,
settlement and ring; its pieces of every river and railway that it or their width reaches (points every 10 m, widths,
track heights); its crossings, landmarks and lane crossings; its special places. Heights are not copied: the world
heights answer any point. One pack file with an index, so the streamer opens it once and reads any cell straight
off. Humble Abode: 20,106 plans, 3.1 MB, 0.16 KB a cell on average, 1.3 KB the largest; cut and written in 1.5
seconds. Drawing cells from their plans alone showed railways lying on rivers where both follow a valley (to-do
world-layout-rail-on-river). Fixed the same day: railways keep off rivers. True crossings stay as bridges; every other
railway point closer to a river than both widths and a 7 m clearance is pushed to the bank it is on, stations too
(each moved once, so every line meeting there still meets), then the line is drawn smooth again, until nothing moves.
Railway on a river's ground went from 2% to 0.16% (a few points beside crossings that shifted as lines moved).

**The ground edits, built 2026-10-25** (`WorldGroundEdits`, `Editor/WorldGroundEditsBaker`, the window's Ground edits
panel). Majeric: "the claim regions in a voronoi cell is going to better define the bounds of a ground edit than
mapping it on a texture." So the edits are shapes bounded by claims, not a height texture. Railway beds sit at the
fitted track height; a cutting's face rises at 1 in 2 from the bed's edge until it meets the ground, an embankment's
falls the same way, sized from the ground at both outer edges (side-hills) up to 30 m, beyond which the side stands as
a retaining wall. Tunnels and viaducts leave the ground alone, and a tunnel claims no surface. The railway claims widen
to hold their earthworks. Settlements were once terraced in 4 m benches (removed, never built into the world; see below); river channels run 2 m below the lowest ground
upstream, never rising downstream, the banks blending back; junctions get level pads. Where lines meet, rivers cut
first (the lowest wins), then the nearest railway sets its bed over the ground as already edited. Pipeline order:
curves, ground edits, lanes, claims, cell plans. Each cell plan carries its pieces of the edits (CellPack version 2),
and `CellPlan.EditedHeight` gives a point's edited ground from the plan alone, the same as the whole world's edits.
Humble Abode: 78 railway beds, 172 river channels, 19 pads; worked out in about a second. The first terraces made big plates with 4 m steps on gentle ground and a cliff at the settlement's edge;
fixed the same day. Each settlement's step is its slope times a 25 m bench depth, up to 4 m and none under 0.5 m, so
every bench is about as deep whatever the hill (the gentlest of 87 towns steps 1.9 m). The terraces fade into the
natural ground over the last 20 m inside the settlement's outline, measured to the whole outline so neighbouring cells
agree; each settled cell's plan carries its piece of the outline.

**Amended by Majeric, 2026-11-11: "Can we amend the no terraces rule to be 'minimize the use of terraces'." So terraced ground is no longer forbidden, only kept to the least: a smooth slope carrying a built stepped feature (stairs, stepped stone courses) comes first, and a terrace is for where that can't serve.** Nothing below is switched back on by that: settlements stay unterraced until a place needs one.

**Settlement terraces: removed, not built.** Majeric (2026-11-04): "No land terraces. I don't know where we got that idea but
initial plans looked aweful." Switched off on 2026-10-26; the 4 m benches, their fade, the terrace paths and the
benches that follow the paths, described in this and the next paragraphs, are a removed design, not the world as built.

**Inside settlements, built 2026-10-25** (`WorldStreets`, `Editor/WorldStreetsBaker`, the window's Inside settlements
panel with a town map). Streets run on the cell edges between a settlement's cells (6 m), a path round its outline
(4 m), and terrace paths across the slope one bench apart where the settlement is terraced (2.5 m; removed with the terraces). A block is its
cell (Voronoi cells are convex) drawn in by half the path along each edge, split into strips by the terrace paths;
each strip is cut in two across its length again and again until the plots are the size aimed at, as CityEngine and
Watabou's city generator cut lots. A block deeper than twice the plot depth (22 m) is first cut once lengthwise, so
every plot keeps a path in front. Plots aim at 150 m² with irregular cuts in the old core and grow to about 700 m²,
regular, by the fourth ring (towns built in layers over time). Plots that would lie on a railway, river or crossing
are left open. Humble Abode: 28,883 plots, 98 km of streets; every cell plan carries its paths and plots. Open: the
street web is the cells' web. Squares are encouraged (Majeric, 2026-11-04: "Squares are encouraged.").

**The terraces follow the paths, 2026-10-25 (removed, not built).** In a terraced settlement each strip between terrace paths is now a
bench, levelled at the ground's height at its middle; the paths and streets keep the natural slope, so the steps
fall along their edges and every plot sits on one bench. This replaces the contour terraces. The benches are laid
out with the streets, so the pipeline is ground edits (railways, rivers, pads, each settlement's step), claims,
streets and benches, cell plans; a cell's plan carries its benches.

**Stations, 2026-10-25.** Majeric: "We do need to ear-mark certain cells as train stations", then "have them end at
the first cell it enters in the settlement." Each place's station is the first of its cells its first line enters;
the capital's too (Central Station; it stood in the elevator base until Majeric, 2026-11-11: "Remove the station off
the Space elevator"). Every later line to a place ends at that
station and goes round the place's other cells (a step into a town cell costs four times as much). The station cell
is claimed whole: no plots, one level bench at the track's height. Humble Abode: 42 stations.

**The ground in play, 2026-10-26.** The old world's streamers are switched off on Humble Abode (Majeric: "It would be
easier if the previous bake wasn't there"); the Space Elevator stays. `LayoutGround` runs the layout's edits in the
shape's height pass, so the planet's meshes and collider carry them (in outline at their 16-30 m triangles), and
`LayoutFineGround` keeps one fine patch round the camera (World.GroundPatch: 240 m of its own on a 2 m grid, rebuilt
when the camera moves 60 m), where they come out sharp. Bench edges ease into 4 m banks: a sheer step on a 2 m grid
draws as a zigzag, so a bank must span at least two grid squares. Open: steeper edges (capped cutting sides, the
station's bench) still zigzag; the edit pass runs on the main thread (a 75-166 ms frame when a patch is built).

**The cells, built 2026-10-25** (`SphereVoronoi`, `WorldCells`, the World Layout window's Cells panel): a Fibonacci
lattice of seeds, as many as the cell size asks for, each nudged at random (irregularity), relaxed toward its cell's
centre (Lloyd's), then exact spherical Voronoi cells, each corner shared by three cells. Settings in the window: size,
irregularity, relaxation, random seed. Humble Abode at 150 m: 20,106 cells, 2.25 ha on average (1.06 to 3.65), made
in under a second; each cell records its area and its ground's lowest, mean and highest height. Clicking the height map
draws a close-up with the cells over the ground.

**Found: the ground is steep at cell scale.** Humble Abode's hills are a kilometre or two across and hundreds of
metres high, so most cells hold a lot of relief: under 10 m in 783 cells, 10-25 m in 2,101, 25-50 m in 3,524, 50-100 m
in 5,813, 100-200 m in 6,224 and over 200 m in 1,661. Only about one cell in seven is gentle enough for an ordinary
field. To talk through: pasture on the slopes (terraces are dropped, 2026-11-04), smoother ground, or a gentler shape.

**Decided 2026-10-25: keep the planet's shape as it is** (Majeric: "I think I want to stick to the original"). Trials
on copies of the shape (`Editor/SlopeSurvey`, which never touches the asset) showed the steepness comes from how high
and how widespread the mountains are, not their fine layers. Of the land now, 17% is under 10 degrees and 38% under
20 (46% of the planet is land). Fewer mountains with flatter bases (mask shift -0.6, ridge power 4) gave 54% and 82%,
but cost a third of the land and most of the ranges; lowering the sea only uncovers the steep coasts. So the slopes
stay, and the layers above deal with them: land use follows the slope (fields on the gentle ground, pasture on the
hillsides, woods and rock above), and the ground-edits layer was to terrace where settlements meet slopes (terraces
dropped, Majeric, 2026-11-04: "No land terraces").

**The shoreline, built 2026-10-25** (`WorldShore`, `Editor/WorldShoreBaker`, the window's Shoreline panel): each cell
labelled land (wholly above the sea), shore (the coast runs through it), sea, or deep sea (its mean ground more than a
set depth under the sea, 100 m by default). The sea level has one owner, the planet's own ocean: the panel reads it,
and "Set the planet's ocean" writes it back (the shading's ocean level, from the lowest ground at 0 to the radius at
1), so the planned sea and the drawn sea agree. Humble Abode with the sea at 0 m: 7,923 land, 2,805 shore, 686 sea and
8,692 deep sea cells: little shallow sea, since the coasts drop steeply. A land cell never borders a sea cell (they
share corners). A few small hollows inland dip below the sea and show as shore cells; in the game the ocean fills them.

**The climate, built 2026-10-25** (`WorldClimate`, `Editor/WorldClimateBaker`, the window's Climate panel): each cell
from the game's one climate table (`HumbleAbode.Climate.Sample`, which the wild planting and the ground's colouring
read too), with its height above the sea and its distance from the sea measured across the cells from the shore inward.
Each cell keeps its band, wetness, ice and distance to the sea. Humble Abode's land and shore cells: 1,389 tropical,
3,082 warm, 3,019 temperate, 1,265 boreal, 1,973 polar. The settings are the game's own defaults (Wild Scatter is
made in play with them).

**Every layer's settings in one asset per planet** (Majeric, 2026-10-25), in git beside the planet's shape:
`Assets/Celestial Body/Solar System/Humble Abode/Humble Abode Layout.asset` (`LayoutSettings`): the height map's width,
the cells' size, irregularity, relaxation and seed, the shoreline's sea level and deep-sea depth, and the climate
table's settings. The World Layout window edits it (with undo) and every bake reads it, so the plan is the same on
every machine. One seam left open: the old wild planting (Wild Scatter, made in play) still uses the climate's code
defaults, so tuning the climate here changes the plan but not that old planting until a builder reads the plan.

**Rivers and lakes, built 2026-10-25** (`WorldRivers`, `Editor/WorldRiversBaker`, the window's Rivers panel): every
hollow filled from the sea inward (priority-flood), so each land cell drains to one neighbour on its way to the sea;
hollows filled deeper than a set depth (3 m) are lakes at the level they spill over; each cell's rain (its area times
its wetness from the climate) is passed downhill and added up, and where it passes a threshold there is a river, wider
as its flow grows. Humble Abode at 15 wet hectares: 151 rivers rising, 109 reaching the sea, 470 river cells, 32 lakes
over 183 cells. The land drains through almost 2,000 short streams, since on a small planet the sea is never far, so
the threshold is low. The rivers are a network from cell to cell; their courses as corridors come later.

**Lakes, ponds and rivers on the height grid, 2026-10-26** (`WorldLakes`, `Editor/WorldLakesBaker`, the Rivers panel's
"Find the lakes and ponds"). Cell to cell, a river ran straight across a hollow about a cell wide, down into it and
back up the far side (Majeric: "See how the river goes down the basin and then back up?"), and cutting a channel
through the rim was the wrong answer: water fills a hollow to its lowest rim and spills on from there. So the same
priority-flood runs on the height grid's 1.44 million corners (about 18 m apart): every hollow a metre deep or more is a
lake or pond at its spill level, and each corner's rain is passed to the corner its water goes to, so rivers traced on
the grid run into a lake and out at its outlet, never over a rim. Those courses are the river corridors; the cells'
rivers still serve the coarse decisions (settlement sites, regions, railway costs). Humble Abode: 576 lakes and ponds
(304 deeper than 3 m, 946 ha), 267 river courses, 81 km. The builder (`LayoutRivers`) gives a lake flat water, the
riverbeds' dappled bed thinning out up the shore, and reeds and tussocks round it.

## Lines and corridors

Talked through 2026-10-25.

- **A line is a corridor:** a centreline plus a width, which can change along its length (a river widens downstream;
  a railway widens at stations and junctions). It claims its own strip of land; cells end at its edges and nothing
  else is placed on it.
- **Rivers and railways are the same kind of thing in the layout:** lines across the land that connect places and
  split the cells they cross. The difference is what decides them: the ground decides rivers, people decide
  railways.
- **Cell edges have a width too** (Majeric: "I keep wondering if the lines that define Voronoi cells should also have
  a width"). So the land is cells separated by corridors of different widths, from about zero in wild land, to a
  few metres for a hedge or wall, a lane's width, a railway's, and a river's. Each cell owns its interior and each
  corridor owns its strip; nothing placed in a cell may cross into a corridor.
- **The cell edges are the countryside's lanes.** Majeric: "I've wanted to add lanes between farms... maybe a stone
  wall... or a fence or a hedge, or some combination of all three... with the idea that vehicles can travel along
  those paths. We have roads in cities from Point A to Point B... but once the city ends, the roads end and it
  never really quite made sense to me." The edges form a connected network, so a chosen connected subset of them
  are lanes (settlement to settlement, to farms' gates and to stations), with walls, fences or hedges by province,
  and town roads carry on into them. The other edges are just boundaries.
- **Railways need double track where trains can meet.** Majeric: "If Player A leaves City X headed towards City Y
  and Player B leaves City Y heading towards City X... there's going to be a problem." Proposed: main lines double
  track; branches single track with passing loops at stations; a simple block signal rule everywhere, with the
  multiplayer host owning the blocks. This matters to the layout because it sets how wide the route corridors
  are (a double-track bed is about 8-9 m against 4.5 m for single).

## Natural and artificial division

Majeric, 2026-10-25: "There's how the world is divided up naturally... and then there's how the world is divided
up artificially."

- **Natural division** (decided by the ground and climate): height, the coast and sea, climate, rivers and lakes, and
  natural regions such as valleys, ridges, plains and forests. These follow the ground, with organic edges.
- **Artificial division** (decided by people): provinces, settlements and their rings, trunk routes, the Voronoi
  cells as property boundaries (fields, hedges, walls, lanes), and plots and inner routes.
- **The general rule.** Majeric: "Artificial regions dictate what artificial models populate that region. The
  natural world regions define what natural landscape like vegetation, rocks etc. populate that area."
- **How they meet.** Majeric: "Humans carve out spaces. They'll cut down trees or move rocks. They will follow the
  contour of the landscape... you can't just cut off the river, so you have to build a bridge over it." The natural
  world has two kinds:
  - **Natural structure** (ground, water, cliffs, ridges) can't be removed, so the artificial layer adapts to it
    (follows contours, bridges rivers, terraces slopes, reroutes or tunnels). Natural structure always wins.
  - **Natural cover** (trees, shrubs, rocks, ground cover) is cleared where people build, often leaving a trace (a
    hedgerow, a lone tree, a cleared edge).
- **Each meeting has a human solution,** mostly centuries old, so each type is researched, not invented. The
  catalogue, to fill in together one type at a time:

| Artificial meets natural | The usual human answer |
|---|---|
| Road or rail and river | bridge, ford, culvert |
| Road or rail and slope | follow the contour, switchbacks, cutting, embankment, tunnel |
| Field and slope | pasture instead of crops on steep ground (field terraces dropped, 2026-11-04) |
| Field and wood | clearing, with a hedge or tree line left at the edge |
| Settlement and slope | stepped streets, retaining walls (settlement terraces dropped, 2026-11-04) |
| Settlement and river | quays, embankments, bridges, a mill |
| Settlement and coast | harbour, seawall, promenade |
| Anything and rock outcrop | built round, or quarried |

- **Water's edge.** Majeric's ideas: the edge between land and water is a beach (its kind depends on the water,
  slope and climate: sand, shingle, dunes, cliff, reeds, mangrove, salt marsh, a grassy river bank). Since cells stay
  whole, the beach lies inside the shore cells along the coastline, not on a cell edge. **Shore cells are a kind of
  their own, with their own models** (Majeric, 2026-10-25: "The shore cells represent opportunities to populate them
  with unique models"): what they hold follows the beach's kind and what's next to them, for example a lido on sand,
  a lighthouse on a cliff, a boardwalk over salt marsh, a harbour beside a settlement, a lone boathouse on a wild
  cove. And the cells extend into the water, populated only near the shore ("one's near the beach, we could have
  fun with"): jetties, moorings, fish farms, kelp lines, a lido, a lighthouse on a rock. Open water cells stay
  empty and cost nothing.

Open:

- **Are the Voronoi cells purely the human layer,** laid over a natural map with its own shapes? If so, biomes come
  from the natural map, not from cells, and the patchwork fades over wild land.

## Paths and where they meet

One plan for every way people and trains travel and every place they meet, on both worlds. It folds together the four
path layers (2026-10-25), the intersections (2026-10-25) and the join tiles (2026-10-30; once `docs/world-tiles.md`).
Majeric, 2026-11-04: "Join tiles need to be a part of the pathing plan. They need to align with the style of the
paths. They need to apply to all types of paths."

### Four layers, one claims map

Majeric, 2026-10-25: "It seems we have three different path layers here... they all need dedicated allocations...
they all inform exclusive regions where they shouldn't overlap," then "conceptually we could separate them". Four
layers, each decided by something different, each claiming its strip in turn and working round the ones before it:

1. **Rivers,** decided by the ground.
2. **Trunk routes** (railways, main roads), decided by the settlements they connect; laid across the land, they cut
   new cell edges.
3. **Edge routes** (lanes, hedges, walls, fences), decided by the cells; along the cell edges left after the trunk
   routes have cut them.
4. **Inner routes** (streets, park paths, farm tracks, footpaths), decided by what's inside a cell; they join the edge
   routes at nodes.

One shared claims map: a later layer never takes a place from an earlier one, and every meeting between two layers is a
join tile (below). "Settlements" means villages, towns and cities.

**Every generator asks and reserves** (Majeric, 2026-11-11: "Every procedural gen system needs to use the reservation
system"; "the train track planner would ask if they can put a split at location x.y and the land manager would say
'There's a river there, no' find a different location", and whether placing it "required compensation"). So the rule
is wider than later-yields-to-earlier: anything a generator places asks the claims first, reserves its own space so
others can see it, and a meeting of two things is decided once by one owner, with an answer that may be yes, no, or
yes at a cost (a bridge, a way under a deck).

Where the code doesn't do this yet, found from snapshot YJFY (cells 10335, 10424, 10191; to-do
`reservation-everywhere`):

- The first layers place without asking. A turnout is set by distance from its station (`RailAlignment.MarkTurnouts`)
  and makes no claim (`WorldClaims`: "a turnout stands on its lines' own strips"). At YJFY one stands 44 m from a
  stream, so two lines cross it 5.7 m apart.
- A railway's meeting with a river is found afterwards and built per pair of rail piece and river
  (`LayoutEdges.RiverCrossings`): two lines give two culverts in one place, at whatever height the track is (11 m
  there, for a design of 3.5 m).
- A way is cut only by claims that keep ways off, and the railways' rows don't (`ClaimRules.DefaultRows`,
  `WorldClaims.WayPieces`). Streets have their own check (`WorldStreets.OverRailBridge`); river walks don't call it,
  and a river walk meets every rail crossing of its river.
- A claim answers keep off or not; there is no answer with a cost.

**Decided 2026-11-11: a separate intersection generator.** Majeric, having looked at the result of the rules below
in the game ("Honestly, it's not an improvement. Would it make sense for the river walks to stop there?"; and of a
railway over a stream with walks on both banks, "different colours and textures.. and a culvert that looks completely
busted"): "I need to creat a seperat generator that is responsable for intersections.. that will then inform the path
generators like rivers,paths, walks and train tracks how to populate them. I think This is the best solution." And: "I
can't tell you every permutation of crossing so I need to to enumerate them all and find solutions for each one of
them." His own example: "this solution should be a clean culvert thatt directs the river... and two pathway tunnels
under the bridge." So the order turns round: one owner decides every meeting first, as one designed piece with a socket
for each line, and the line generators lay their lines to arrive at those sockets. A line carries on through the piece;
it does not stop short of it. The enumeration of every kind of meeting, and the solution for each as it is agreed, is
`docs/intersections.md`. What follows in this section (the three rules, `MeetingGrounds`, the count) was the day's
first attempt: each generator taught to keep off the others. It cut the count of overlaps from 84 to 20 and did not make
the places look better, because the look is in the piece and not in the spacing. The ground-holding and the count stay
useful to the new generator; "refused, so it stops short" does not, and goes when the generator replaces it.

**Meetings hold their ground** (Majeric, 2026-11-11: "How do we create a better system where we don't get messy
intersections?"). Three rules, in the code rather than in a list of things to remember:

1. Every meeting (a bridge, culvert, turnout, junction, portal, confluence, a way's crossing) reserves its own ground,
   with its approaches, when it is planned.
2. Two that would overlap are moved apart or made one structure with one owner.
3. A builder builds only the meetings the plan recorded; a combination with no approved tile is listed by the bake and
   nothing is built there.

`MeetingGrounds` (`Layout/MeetingGrounds.cs`) is the ground held: `Reserve` is the one way to get a crossing, so two
can't stack, and one refused stops short of what it would have crossed (the dead end of "How it runs" below). The
measure is **Heliopause > World > Count Stacked Meetings** (`MeetingsReport`): it reads the baked plans and lists every
place where two meetings' grounds overlap, by cell. `MeetingsReport.DryRun` lays the streets and cuts the plans in
memory (about 35 s, nothing saved), so a change to the layer is counted before it is baked.

After the railway's bake of 2026-11-11 the count stands at **20 stacked places** (84 before any of this, 38 after the town ways): 12 pairs of portals, 6 of a turnout and a portal, 3 of a portal at a stream's trough, 3 of a river walk by an unclaimed culvert, and a handful of others.

**Rebaked from the railways step on 2026-11-12** with Majeric's railway decisions (the station off the space elevator, a viaduct from 6 m, the line 4.5 m over a stream's bed, bores joined under 120 m; 2.1 minutes): **18 stacked places**. The capital's station moved from cell 10191, the elevator's site, to cell 10136. Half the railway's length now stands on a deck (50%, from 44%). By `MeetingsReport.Variants` (the kit's rules 1a and 1b) the 54 crossings of water come out as 30 viaducts, 11 in tunnels, 6 river bridges, 6 stream arches with the line already high enough and 1 unresolved; of 22 riverside walks beside them 9 pass between piers, 7 through passages and 6 lie inside a turnout's keep-off. Still stacked: 11 pairs of portals (112 portals, from 114: joining under 120 m took out few, so most are side by side, the kit's Double and Twin portals) and 6 of a turnout and a portal.

| Layer | State |
|---|---|
| Town ways (streets, edge paths, park paths, river walks) | Ask before crossing a river or a railway (`WorldStreets.Asked`), 2026-11-11. A river walk never crosses a river. Dry run on Humble Abode: 84 stacked places to 38, 116 of 380 crossings refused, about 3 km of 258 km of ways left out. Baked 2026-11-11: 38 on the baked plan; Majeric's look pending (`test-town-ways-ask`) |
| Railway over river | Not yet. The plan types each crossing (`RailAlignment.Typed`) but the builder finds them again by geometry and ignores the plan's kind (`LayoutEdges.RiverCrossings`): its own thresholds, no ceiling on a culvert's height (7 over 6 m, the tallest 11.8 m), a culvert for each line of a pair. The cell plan's spot carries no kind or heights, so building only what was recorded needs them added and the pack's version raised. A river walk still meets the line beside two unclaimed culverts (cells 8457, 9992) |
| Turnouts | Ask before they are set, 2026-11-11 (`RailAlignment.TurnoutHold`): one whose ground a river crosses stands further along its line. Dry run (`MeetingsReport.DryRunRailway`): 3 of 27 stood on a river crossing's ground, none now; 5 moved, the furthest 180 m. Baked 2026-11-11 (from clearing the old lanes and edits, 1.9 minutes, in the solar system's scene: the claims read the planet's shape from it): snapshot YJFY's cells, 10191 and 10335, are off the list. They still make no claim of their own; the town ways read them from the corridors |
| Tunnel portals | A portal claims the ground it takes (34 m, was the wall's 20 m: `ReservedSpots`), and a bore stays off its line's turnouts and the room a portal takes beyond them (`WorldTunnels.TurnoutRoom`), 2026-11-11, baked. Not yet: two bores end to end with a short open cut between (4 pairs), and a bore ending at a stream carried over in a trough (3); both are `WorldTunnels.BorePoints`, worked out afresh in three places |
| Lanes | A lane's crossing asks for its ground where the cell plans are cut (`CellPackBaker.Crossings`), 2026-11-11, baked: refused, the lane stops short each side as one not square enough does. Not yet: the lanes' own step (`WorldLanes.Lay`) prices an edge by its angle alone, and can't see the town ways' crossings, which are laid later |
| Join tiles | Ask the claims (`TilePicker.Clear`) but hold no ground others see; `Separate` compares the tiles' own radii, not what they keep clear (one overlapping pair, cell 8958) |

### The path types

Each type has one **socket**: its cross-section (way width, verges, surface height, how the ground meets it) and its
**look** (surface material and colour, profile, edges). The socket is the one shared place the look comes from (memory
"paths have one look"): the strips, the tiles' plates and arms, the verges, the end caps and dead ends all read it, so a
street's T-junction looks like the street and a woodland path's like the path.

| Type | Where | Way and verges | Look | State |
|---|---|---|---|---|
| Lane | between cells in the country | 4 m, 1 m verges | the dappled path, rolled earth (`PathMaterial`, slot 6) | built; tiles in every province, fords |
| Town street | between built cells (settlement-plan: streets only between built cells) | 6 m | paved stone, a kerb of the province's stone (decided) | built; junctions take tiles where they fit |
| Edge path | a settlement's outline, and where green meets built | 4 m | the street's paving, narrower, grass verges | built; junctions take tiles where they fit |
| Park path | through green wedges, cell middle to cell middle (`CityRoles`) | 3 m | fine gravel, grass verges | built; its ends take dead-end tiles |
| Terrace path | only along paddy and tea terraces: no land terraces otherwise (Majeric, 2026-11-04) | 2.5 m (the `TownPath` socket) | as the park path | socket only |
| River walk and boardwalk | along rivers in water wedges and towns; over wet ground (Thwaite) | 2.5 m | stone at the water's edge; timber decking on piers | walk built (`WorldStreets.RiverWalks`), boardwalk planned |
| Woodland path and ride | through woods (managed woods have rides) | 2 m path, 6 m ride | bare earth, leaf litter; a ride grassed | path built down each ride (`WoodStands.WoodlandPath`) |
| Cycle lane | beside a city's main ways | its own lane, kerbed off the street | the street's paving, a cyan edge line (transit's colour) | kit only, not in one network yet (`gn-way-network`) |
| Tram | a city's tram routes, in the one claims network with the other ways, so it never crosses a building (Majeric's complaint) | the track's bed and its stop platforms | cyan only for transit | kit only (`gn-way-network`); where its rails and a cycle lane meet a path: `gn-way-junctions` |
| Skywalk | raised ways between towers and over the tram, with stairs | the deck's width, its stairs at each end | white, glass roof where roofed | kit only; if it becomes a path type, its stair openings first (`bug-skywalk-stair-openings-are-exactly`) |
| Railway | trunk routes | the track's bed | the railway's own (trains session) | built |
| The ring's ways | Fair Weather, through the same builder at 75 m cells | the same types | the same looks, the ring's palette | lanes and streets built |

### Where paths meet: join tiles

Every junction, bridge and crossing was worked out from scratch at its site, so ground, way, patch and deck each had to
agree, thousands of times; tests passed while the picture was wrong (29-30 October: bridges under water, skewed
crossings, sleepers through panels). So seams are right by construction, not negotiated: a small kit of tiles, each
approved once, is the only way ways meet anything. It's how road-building games work: Cities: Skylines and Transport
Fever keep road segments between fixed node shapes; Townscaper and Dorfromantik match tile edges (Wave Function
Collapse's sockets).

- **Tile:** an octagon (Majeric, 2026-10-31), 20 or 40 m across its flats, with up to 8 sockets 45 degrees apart: right
  angles for T junctions and crossroads, 45 degrees for Y junctions. It has its own ground patch, plate, verges and a
  socket on each open side, made by a small named Geometry Nodes graph from shared parts, and turns to any angle.
  Octagons don't cover a plane, and free-placed tiles don't need to: plain ground lies between them.
- **Strip:** a way between two sockets, always its socket's exact cross-section.
- **Style:** a tile's arms take the type of the way each joins; its plate takes the **leading type** of those meeting,
  in the order street, lane, edge path, park path, footpath. A street meeting a lane at a town's edge is a street tile
  with a lane arm; a park path meeting a street is a street tile with a park-path arm.

**What meets, and the tile it takes** (the old intersections table, now the kit):

| What meets | Tile | Room it needs | Owner |
|---|---|---|---|
| A way and a way of any type | bend, T, Y, crossroads, width change | the widest way's width, plus the corners | landscape |
| A way's end | dead end, or an arrival: town gate, pad apron, station forecourt, farm gate | the way's width | landscape |
| A lane or street and a river | lane bridge (spans by river width) over a larger river; a ford over a small stream (decided) | abutments and approaches | landscape |
| A path and a river | footbridge, stepping stones or ford | short approaches | landscape |
| A lane or street and the railway | level crossing (square, small skew); road over rail or rail over road where the grades differ | ramps for any height difference | landscape |
| A path and the railway | footbridge, or an underpass where the line is banked | stairs or ramps | landscape |
| The railway and a river | bridge or culvert | abutments | trains |
| The railway and the railway | junction with points (a few hundred metres); bridge or tunnel to cross | long and narrow | trains |
| A river into a lake, out of a lake, or into another | confluence and mouth tiles | the wider channel | water |
| Cell corners where hedges or walls meet | a simple corner | almost nothing | landscape |

The seam between the landscape and the trains: the railway and its own crossings are the trains session's, every lane,
street and path crossing of rivers and rails is the landscape's. Both take the river's bed and banks from the one
**River** socket (width, bank slope, bed and water heights), and the level crossing's panels and deck from the
**Railway** socket, so a river looks the same under a lane bridge as under a rail bridge. The trains session's open faults
on this seam: a turnout on a viaduct (`rail-turnout-on-viaduct`), viaduct ends with no abutment, which the bridge kit's
abutments answer (`bug-viaduct-end-abutments`), portals by a junction (`rail-portal-bed-at-meetings`), a track clipping a
station (`bug-track-clips-station`) and track under a perched lake (`rail-lake-over-track`).

Space also depends on angle and grade: a shallow meeting needs a longer tile, and a height difference stretches it along
the line with ramps. Some tiles can become places: a level crossing with a lodge, a bridge with a mill, a crossroads
with a chapel.

### How it runs

1. The plan is unchanged: rivers, routes, lanes, streets, lakes, settlements, claims.
2. At every node where ways meet, of every type, in every province and on both worlds, the **picker** reads what arrives
   (the ways, their types and angles, a river or rail) and chooses a tile, turning it to line up.
3. The last few metres of each way ease round to arrive square on its socket.
4. The tile's footprint is claimed (`ClaimRules`), and the ground under it set to its patch, blending outward. Every placer
   asks the same claims; the ones not asking yet, and the plan query's gaps: `claim-rules-more-placers`.
5. No tile fits (angle, room, another tile in the way): a **dead end** tile goes in, short of the obstacle.

Planning stays at plan time, so everything is baked and nothing is solved in play. Tiles draw as instanced parts per
area, so they stay cheap. They replace `Junctions.Solve`'s patches, the town ways' paved patches, the separate crossing
graphs and `WaySeats` at joins; cells, rivers, routes, lanes' routing, lakes, `ClaimRules`, tunnels, the frame budget
and `Junctions.Merge` stay.

### Steps (each ends with something Majeric can look at)

Done: sockets for lanes, rivers, the railway and terrace paths; the T junction (20 and 40 m), lane bridge, level crossing
and dead end, approved in the test yard (`TestSites.Place("tile-yard")`); the picker across province 3 (commit
`ac3d25c2`).

1. **A socket and a look for every type:** street, edge path, park path, footpath, each with its material, colour,
   profile and verges, read by strips, plates, verges and end caps alike. The tile graphs take the leading type's style
   and each arm's type. The metre gap at T 20 (`bug-join-tile-a-metre-gap`) and the dark streak at a bridge's deck end
   (`join-tiles-thin-dark-streak`) can't show now: the T was re-planned away and its successor joins cleanly in edit mode,
   and no lane bridge tile is left (they became fords). Both wait for Majeric's look in play.
2. **All ways, all provinces:** the picker at town ways' nodes as well as lanes', across Humble Abode; renders of a
   junction of each type: a street, a lane, a park path, a lane bridge, a level crossing.
3. **The ring:** the same picker through the shared builder; the tram's 48 stair and bridge feet join no path there
   (`bug-fair-weather-the-trams-stairs`).
4. **The rest of the kit,** a group at a time, each added to the yard: fords and footbridges, arrivals, river walks and
   boardwalks, woodland paths and rides.

### Checks

Every tile gets a unit test (sockets on its edges, width, height, footprint), run only with Majeric's OK. The picker's
counts after each bake: every way ends at a socket, every join is a tile or a dead end, sockets match to the
millimetre. The test yard is the visual reference: any change shows as a before and after.

### Risks

- **Bends into joins** may look stiff. Variety comes from mixing looks, and from easing over a longer stretch.
- **Steep ground:** tiles want a flat patch, so a slope needs a cut or bank round it, or the way ends.
- **Sphere curvature** is small at 40 m, so tiles stay flat. Bridges and long crossings already span it.
- **More dead ends:** about 270 today. If lanes stop connecting places, loosen the kit, not the rule.
- **The world check** (to-do `a-world-check-for-the`) was retired on 2026-10-29, so the tiles are the only guard against
  dead ends and mismatched joins.
- **Streets meet at short spacing** inside settlements (blocks of 30 to 60 m), so 40 m tiles may crowd: town nodes take
  20 m tiles, and a 20 m tile's side (8.3 m) still fits a 6 m street.

Known faults, on the to-do list, each for this plan to cure:

- Lanes look broken into dashes in the distance (`bug-lanes-look-broken-into-dashes`).
- Hairline seams across town paving (`bug-hairline-seams-across-town-paving`).
- A way ending beside a river sits on a tongue of bank pushed into the water (`bug-way-ends-in-river-bank`).
- One lane end lies 1.8 m from the junction patch it should meet (`bug-junction-2576-lane-end`).
- A ledge in the ground by a lane corner (`bug-ledge-in-the-ground-by`).
- Town plots without a path in front (`bug-town-plots-without-a-path`): it blames the terraces, but the cure is the streets
  and join tiles.

### Decided, and still open

Decided (Majeric, 2026-11-04):

1. **Streets are paved, with a stone kerb** ("Paved, stone kerb"): paved stone, the kerb in the province's own stone.
2. **Fords for footpaths and lanes** ("Footpaths and lanes"): lanes ford small streams too; bridges are for larger rivers.

Still open, the simpler default taken meanwhile:

1. **A street meeting a lane** at a town's edge: a plain T in the street's style (not a town gate tile).
2. **Tile sizes:** fixed at 20 and 40 m, unless a join doesn't fit. The ford is the first fitted one, 20 m (2026-11-05):
   most streams cross a lane within 30 m of a junction, and a 40 m ford had room at 7 of 36.

Fords as built (2026-11-05): `TileKit.Ford`, a stream up to the lanes' ford width (5 m) whose banks stand no more than
1.25 m over its water + 0.15 m; deeper is a bridge. The lane ramps down the banks (1 in 5 at most) to a stone causeway
6 m long, 0.15 m under the water, with a white depth post at each end; the tile's ground seats (`WaySeats.FordSeats`)
raise the bed to the causeway. Its depth is kept on the tile (`CellTile.depth`, pack version 20). 8 lane fords so far;
the other 28 small streams cross within about 25 m of a junction and stay today's small bridges. Footpath fords wait for
town ways in the picker.

Decided (Majeric, 2026-11-05: "A"): **town junctions take tiles, and the plots give way with a corner splay.** Plots
reached the paving at 757 of 798 town junctions, so only 38 had room for a 20 m tile. As real towns keep a junction's
corners open, each plot the tile's octagon reaches is cut back along the octagon's side that leaves most of it, and one left
too small goes. Corner plots shrink or go; buildings follow the plots. (Not chosen: B, town joins staying styled patches;
C, a plate-only town tile where the ways already meet square.)

Town tiles as built (2026-11-05): the picker gathers the towns' ways with the lanes, and a town junction takes a 20 m T, Y
or crossroads, or a dead end, its arms in each way's look (`Socket.PackArms`) and its plate in the leading way's. A town way
eases onto its socket over as little as 2 m (`CellPath.hasA`, its socket and facing, cell pack version 21) and its paved
patch goes. Plots are cut back off the octagon and off each way's ease, which bends the way up to a couple of metres off
its old line (`TilePicker.Splay`). Humble Abode: 405 town junctions (400 Y, 5 T, 4 crossroads) and 45 town dead ends;
1,157 plots cut back, 14 gone. The pilots keep their buildings: city 8 179 (183), town 27 157 (161), town 28 146
(147), village 64 47 (50); none stands within a tile's reach. About half the town junctions are still patches: about
160 stand too close to the next one for two tiles, 86 have another way too near, 84 a river or the railway, and about 220
are too steep for a flat tile (a slope is the plan's risk "steep ground"). `TilePicker.Towns = false` leaves them as
patches, for comparing.

River walks and woodland paths as built (2026-11-05):

- **River walk:** along each bank of a river where both ends of a stretch are a settlement's, 2.5 m of stone flags just
  outside the river's claim, kept a point where the river turns 12 degrees or runs 40 m, in pieces clear of what keeps ways
  off (`WorldStreets.RiverWalks`). Where it crosses a town's other way both are split, so they meet at a node and its
  junction (`WorldStreets.Cross`). Plots it reaches are cut back to the side away from the river (`SetBack`). On the planet
  only for now: the ring's canal has its own walkways. Humble Abode: 31.7 km. A town bend's or junction's paved patch now
  takes the leading way's look (`LayoutEdges.LeadingWay`), so a walk's bends are flags, not street paving.
- **Woodland path:** 2 m of bare earth under leaf litter down the middle of each managed wood's ride, out through the gaps
  in its tended edge, planned with the wood (`WoodStands.WoodlandPath`) and drawn by `LayoutWoods` as a strip in the paths'
  material on the ground's own heights; no plant stands within 2.5 m of it.
- **Edges run unbroken (2026-11-05,** after Majeric's "These granite curbs are interesting but do they align with the roads
  that match to them?"): a town tile's kerbs and verges are drawn in the paths' material, as the strips' are
  (`TileKit.EdgeSlot`, `LayoutEdges.TownSlots`); a kerb is kept 0.22 darker than its paving (`PathStyle.Kerb`; Saltmere's
  limestone was lost on the strips); a town patch carries its leading way's look and fills each corner where two ways'
  edges meet outside it with their edge (`CellJunction.kind`, `edge`, pack version 22; `CellPackBaker.EdgeCorner`); a patch
  is cut into triangles by ear clipping, not fanned from its node, which left holes at skewed meetings
  (`LayoutEdges.Ears`); a way's lone end is closed across by its edge (`EndCap`); a tile removes the corners of the patch it
  replaces.
- **Street, river walk and water:** a town way crossing a river within about 53 degrees of square keeps going and takes a
  skew bridge, its deck straight along the way and cut back to the junctions at the banks (`WorldStreets.Bridged`,
  `LayoutEdges.BridgeRun`); river walks stand 3 m back from the river's claim; a walk meeting a street, or a cut-back
  street's end within 5 m of a walk, makes one node there, moved onto the walk's own bend within 4 m, and a stub of street
  between the walk and the water goes. Fixed 2026-11-05: a walk's or a junction's seat lying on a crossing's approach takes
  the approach's level there (`WaySeats.OnApproaches`), so the walk's raised bank ramps with the approach instead of stepping;
  a walk the other way's claim cut back, ending within that claim's reach of the way (its half, both verges, the walk's half
  and a metre), is carried on to it and joined at a node, a T (`WorldStreets.Cross`, its third pass); and a town bridge keeps
  3.5 m of straight way onto it from a junction where the banks give room (`LayoutEdges.BridgeClear`), clear of its
  abutment's wing walls, else the least 1.2 m. A bridge's deck meets its approach at the path's own level by construction:
  its ends take the laid ground the strips lie on (`tops`). At the longest stone bridge (edge path, cell 10144) a walk had
  stopped at the bridge's end post; it now meets the path 3.5 m short of the bridge. 297 cells' edges changed, baselines retaken
  (layout checksums baseline-walkjoins, plan checksum baseline).
- **Bridges (2026-11-05, Majeric: "I think we need bridge models"):** a bridge is a join tile like the rest: one kit of
  shared parts, mixed, scaled and turned, for every crossing of water. The parts: abutments in the province's stone that
  meet the bank and the approach with no step, a deck in the joining way's look (its socket: paving and kerb, flags, lane
  earth), a parapet or railing (planted where it suits), piers off the river's channel by the claim rules (RailStructure
  occupant), and an arch or girder chosen by span as real bridges are (research: segmental arches rise a quarter to a fifth
  of their span; girders run about span/20 deep; parapets 1.15 m for walkers, 1.4 m where cyclists ride; piers every 18 to
  66 m, Transport Fever's own default; games build bridges from repeated deck, railing and pier pieces). Landscape owns the kit
  and every path bridge; the trains session fits rail bridges to its line with the kit's parts. Three concepts sent for
  Majeric's choice (landscape-bridge-concepts.png): A, stone arches with white spandrels and planted parapets; B, a slim white
  girder on round piers; C, a white tied arch over the deck. Majeric's choice (2026-11-05): "All 3 based on usage and size.
  A stone bridge over a creek would n a park is cool. A white girder bridge is useful for rail." So the style follows what
  crosses and how far:

  | What crosses | Span (bank to bank) | Style |
  |---|---|---|
  | A footpath (park path, river walk, edge path, woodland path) or a lane | up to 24 m | A, stone arch: one arch to 14 m, more on cutwater piers beyond |
  | A footpath or a lane | over 24 m | B, white girder on round piers |
  | A town street | up to 14 m | A, stone arch, the street's paving and kerb on its deck |
  | A town street | 14 to 40 m | C, white tied arch: the town's landmark crossing |
  | A town street | over 40 m | B, white girder on piers |
  | The railway | any | B, white girder; the trains session fits the kit's spans, piers and abutments to its line |

  Built (2026-11-05): `BridgeKit` (node World/Bridge, graphs in `Assets/GeometryNodes/World/Bridges`: the whole bridge, and
  its Girder Span, Pier and Abutment parts for rail), laid by `LayoutEdges` over every lane and town way crossing water
  (`LayoutEdges.BridgeStyle` holds the table). Today's spans: lanes and footpaths to 16 m, town streets to 16 m, so the
  world shows A and C; B appears on rail. Unseen in play.

  **Bridges follow the way** (Majeric, 2026-11-05: "Bridge should be able to follow a path and curve"). A bridge is not a straight
  piece dropped at a crossing: its deck follows the way's own centreline from its socket, curves and grade included, as the strips
  do, and its parapets, planters and railings follow the deck. The kit builds each bridge straight and lays it along the way
  (`BridgeKit.Bend`): every point goes to the way's point as far along, out across by its offset, its height kept.

  | Style | On a curve |
  |---|---|
  | A, stone arches | Curved on plan as real multi-arch bridges are: each arch on its own short straight between its piers, the straights on the curve's chords, kinked at the piers |
  | B, white girder | A curved deck on piers, following the curve throughout (knots a metre apart); the railway's spans on curves the same |
  | C, white tied arch | The arch stays in its plane over a straight middle stretch; the abutments' ends follow the way. If that straight would turn more than 8 degrees from the way at its ends (`BridgeKit.TiedArchTurn`), the crossing curves too tightly for C and takes B |

  Colliders go whole, turned with the way at their centres. Piers keep off the river's channel by the claims, as a viaduct's do
  (2026-11-05): `LayoutEdges.Channel` reads where the river's claim lies along the deck (`RailPierSpots.Under`, the rule a
  viaduct's piers keep to), and the kit puts one span over it with its piers a metre off, sharing the rest out either side (a
  side under 3 m joins the span over the water); stone arches whose arch over the water would pass 14 m take a girder. The
  railway's spans set `Longest` to their whole span and stand their own piers (RailPierSpots). In the world today all 143 path
  crossings are cut straight across their rivers and none passes 23 m, so the curve and the girder show only in the test scene.

  **Under a bridge the river is untouched** (Majeric, 2026-11-05: "Why is there green grass under the bridge where the water
  should be?"), as under a viaduct: between its abutments' faces, as wide as the deck and any seat's blend beside it, no way's
  seat holds the ground (`WaySeat.open`), so the bed, banks and water pass under as the river made them. The ways' bank seats
  had reached 5 m past their strips' ends under every one of the 152 bridges; four had no approaches or opening at all, a
  stretch of way having taken the bridge's key (`WaySeats.Work` keeps crossings' keys apart now): the 10144 stone bridge and
  Carrowmoor's street bridge among them.
- **A seam found on the way:** the same town way read back from two cells' frames could round to different centimetre
  keys, so the picker took it for two ways and set dead ends where ways met (a planter on a park path). Keys a centimetre
  apart are now one node (`TilePicker.KeyOf`); Y tiles rose from 624 to 693, dead ends fell from 414 to 391.

The trains session's choice where the railway meets a river (2026-11-04, option C): the line rises over it on a culvert or
bridge where it can, and carries the river over in a trough aqueduct where it can't.

## Settlements

- **Settlements are measured in cells; their sizes go up.** One cell is about 2.25 ha (about 150 m across). The
  old 3/2/1 (city/town/village) dates from when cells were ~475 m; when the cells shrank to 150 m the places
  shrank with them, which was a miscommunication. The ranges first proposed (village 1-2, town 5-8, city 20-30) are
  replaced by the sizes decided below.

  **Decided (Majeric, 2026-11-04: "Humble Abode 24/6/2 (capital 40), ring 16/6/2."):** on Humble Abode a city is 24
  cells, a town 6, a village 2 and the capital, Teakside, 40; on the Fair Weather ring a city is 16, a town 6 and a
  village 2.

| Settlement | Cells (Humble Abode) | Cells (ring) |
|---|---|---|
| Village | 2 | 2 |
| Town | 6 | 6 |
| City | 24 | 16 |
| Teakside (capital, with the elevator) | 40 | none |

  With six provinces of 2 cities, 5 towns and 7 villages each, that's about 6% of the land.
- **Cities are layered,** densest at the centre, by rings of cells from the centre cell:
  1. **Downtown core** (2-4 cells): "ridiculously tall" towers; the city's hero, seen from far away (needs far
     stand-ins from the start).
  2. **Inner city:** mid-rise in the province's style, with the squares, the station and the civic buildings.
  3. **Suburbs:** town buildings.
  4. **Outskirts:** village buildings and gardens.
  5. **Farms surround it all,** grading out into the countryside.

  Towns and villages reuse their own kits inside cities, so a city only adds the core and inner ring.
- **The elevator base is a special case.** Majeric: "I love the shape of the elevator base... However, we need to
  integrate it... I would like it to house a train station, and incorporate the elevator room. There's a lot of
  volume we can work with." **Set aside by Majeric, 2026-11-11:** "Remove the station off the Space elevator.
  Originally I wanted you to redesign the space elevator base so that it had integrated paths... but I'm kind of over
  it now." The base stays Teakside's centre (its Landmark cell); Central Station is an ordinary station in the
  capital, found as a city's is, and the railway keeps off the base.

## How routing should work

Talked through 2026-10-25. Majeric likes the viaducts, trestles and tunnels, and asked when to tunnel, bridge, or go
round water rather than through it.

- **Today:** routes are drawn cell centre to cell centre, smoothed, and only then labelled from the ground profile
  (cutting deeper than 8 m becomes a tunnel, bank higher than 10 m a viaduct). Nothing ever asks whether going round
  would be better.
- **Proposed: route by cost,** as real engineers and transport games do. Each way of crossing the land has a price
  per metre:
  - plain track on gentle ground: cheap;
  - cuttings and embankments: grow with depth and height;
  - a tunnel: expensive, but a flat price per metre;
  - a viaduct or trestle: expensive, growing with height;
  - a bridge: grows with its span;
  - a sea or lake crossing: very expensive;
  - going round: cheap per metre, but longer.

  The router finds the cheapest path, so tunnel, bridge or detour is one consistent decision.
- **Bias the costs for the look we want:** price viaducts and tunnels a little below real life so they appear more
  often, but always where they make sense.

## Corridor questions still open

- **Corridor widths by kind:** wild edge, hedge, wall, fence, field lane, main lane, single and double track,
  river by size.
- **Earthworks:** do a cutting's or embankment's sides count as part of the corridor, or must neighbouring cells
  allow for them?

## Accuracy inside cells: per-cell images

Majeric, 2026-10-25: "I still want to be careful about height placement... I worry about placement within a v-cell
as being accurate and the accuracy of routes that cross cells as being accurate. I wonder if we could have an
image-per-vcell that defined placement," and "those individual images could be used by the streamer to stream each
v-cell."

- **Three parts to the layout:**
  - **World triangles** give height (above).
  - **Shapes give routes and outlines:** lines with widths for corridors, polygons for nodes, plots, fields and
    copses. These are the truth.
  - **Per-cell images are drawn from both,** and used for placement.
- **A cell's image:** a small high-resolution map in a local frame laid on the planet at the cell's centre (for
  example 256 x 256 over about 200 m, under a metre a pixel). Its channels:
  - **Fine height:** the world triangles plus that cell's planned edits.
  - **A claims mask:** corridor, node, plot, field or open ground.
  - **Perhaps ground cover:** for the tint and patchwork.

  Placing anything reads one pixel.
- **Derived, not the source of truth.** Routes and outlines live as shapes; each cell's image is drawn from them.
  A route crossing two cells therefore lines up exactly at the seam, because both cells draw the same line and read
  the same heights.
- **The cell is the unit of streaming.** When a cell comes into range its image is drawn (or loaded) and its
  contents placed from it; when it leaves it is dropped whole: one load and one unload per cell.
- **Levels of detail fall out of the image's smaller versions:**
  - **Near cells:** full resolution, everything placed.
  - **Middle:** a smaller copy, only the tall things.
  - **Far:** the smallest copy, painted on the ground as the cell's patchwork colour, fields and edges. This is
    the back-burnered ground-painting idea, now part of the design.
- **Multiplayer:** each machine streams the cells round its own camera from the same layout.

- **What belongs near, middle or far.** Majeric: "How do we evaluate that?" By how big a thing looks on screen (its
  size over its distance), as Unity, flight simulators and most open-world games do, not by what kind of thing it
  is. Each object is drawn while it would cover more than a few pixels, so each has its own visible distance in
  proportion to its size:

| Object | Size | Worth drawing out to (roughly) |
|---|---|---|
| Downtown tower | 100 m | many kilometres, always |
| Space elevator | huge | always |
| Large tree, barn | 10-15 m | 1-2 km |
| House | 6-8 m | ~1 km |
| Hedge, wall | 1-2 m high but long | a few hundred metres |
| Crop plant, bench, lamp | under 1 m | 50-100 m |

  The bands are distances from the camera, not object categories:
  - **Near:** everything is placed.
  - **Middle:** only what's big enough to still show.
  - **Far:** only what stands out on the skyline, plus the cell's image painted on the ground.

  Two refinements:
  - **Colour or silhouette:** things that matter as colour (crops, fields, ground cover) go into the painted image;
    things that matter as shape against the sky (towers, ridge-top trees, heroes) get cheap stand-ins and keep
    their outline.
  - **Importance:** heroes and landmarks get extra distance on purpose, so they never pop.

  So each kit object records its size and its role (colour or silhouette), and its bands follow by rule.
- ~~Store them; don't draw them at run time.~~ Superseded below. (Majeric had said: "Definitely store them. Hard drive
  space is cheap, per-frame CPU cost is expensive.")
- **Decided 2026-10-25: store shapes per cell, not images** (Majeric: "Instead of using images, we had a file that
  defined each item in the cell... Essentially vector data"). Measured on Humble Abode: the largest cell is 278 m
  across its bounding square (median 201 m); images at 1 m a pixel for the 11,414 land, shore and shallow cells would
  be 1.9 GB raw, 2.5 GB with smaller copies (under 1 GB compressed). The same content as shapes in each cell's local
  frame (about 1 KB a countryside cell, 5-10 KB a settlement cell) is about 20 MB, plus the 22 MB of world heights,
  which already answer any point's height. So each cell's file holds its shapes: outlines (fields, copses, plots,
  claimed strips), lines (hedges, walls, lanes) and placed items (gates, barns, buildings, landmarks), as the truth.
  When a cell streams in, its image (fine height, claims, cover) is drawn from its shapes on a worker thread, a few
  milliseconds once per cell, never per frame, and placement reads that cache. Only the far distance's painted
  ground may want small stored copies (about 64 x 64 a cell, some 180 MB), or those too are drawn at load.
  **Every cell is predefined** (Majeric: "I want all the cells predefined"): the shapes for every cell on the planet
  are planned and saved ahead of time; nothing about what a cell holds is decided while the game runs. The image
  drawn at load is only a drawing of shapes already decided, the same every time.

## The planning layers, macro to detail

A first draft of the order. Each needs talking through: what it decides, what it reads from the layers above, and
what it hands down.

1. The ground
2. The landscape grain (cells over the whole planet, labelled land, shore, sea, deep sea)
3. Climate
4. Water
5. Regions (provinces), grown over the cells
6. Settlements
7. Routes between places
8. Land use around settlements
9. Woods and wild
10. Special places (ruins, heroes)
11. Ground edits (what the ground must become)
12. Inside settlements (paths, blocks, plots)

## The building layers

To be talked through after the plan.

### Recipes

Majeric, 2026-10-26: "I imagine each thing we build is going to have a 'recipe' that we'll have to discuss." Every
thing the builders make gets its recipe agreed here first: what it is, its parts, where and how they go, what varies
by region. The plan decides; the builder only reads it.

**The lane** (agreed 2026-10-26; built: `LaneSides`, `LayoutEdges`). Majeric: "A lane isn't intersecting hedges. It's
a path between hedges on either side and the path is contiguous... people don't walk on hedges."

- **The path** is the lane: about 4 m wide down the middle of a cell edge, and it runs on unbroken, through every
  corner where lanes meet. People walk on the path.
- **The borders** line the path on each side, and each side belongs to the cell there: a hedge, a dry stone wall or
  a wooden fence (the cell's own: walls on steep, high or dry ground, fences in the tropics, hedges otherwise), set
  back from the path. A border need not be contiguous: it runs the whole side, or lines only the cell's corners, or
  is left out.
- **Gaps:** every farmed cell has a gap in its border onto a lane, so a traveller can get in.
- **Where lanes meet:** now and then a single tree of the region's own kind (by climate band; willows on wet
  ground), or a wooden signpost where three or more meet.
- **Between two fields with no lane:** a border on the edge itself, now and then with a gap.

Open: the path is a mesh over the ground, so beyond the fine ground the coarse ground shows through it in places;
no gates yet (the gaps are open); building a cell costs too much (to-do world-layout-edges-cost).

**Where ways meet** (built 2026-10-28, Majeric: "work on path intersections"; `Layout.Junctions`, in the cell plans
version 9). The road builders' method: at each node every way's edge runs on until it meets the next way's edge round
the node, each way stops there, and one patch fills the middle (a mitre round the outside of a bend, a bevel where a
way runs straight on). Lanes' patches sit in the plan of the corner's lowest-numbered cell; a town's paved patches in
the plan of every cell with a way there, laid once by place. A way's verge stops where its own side leaves the patch,
so it stops at a crossing street and runs on along a straight one. The tree where lanes meet stands in a field's corner
on the line halving it, clear of the paths.

**The railway** (built 2026-10-28, Majeric: "add the tracks for the train"; in `LayoutEdges` from the cell plans'
railway pieces). On its bed (the plan's ground edit sets its height): the rail kit's track (ballast, sleepers, rails,
masts and wire). Where the plan leaves the ground alone and the line is above it: the viaduct's deck carrying the track
(Rail Viaduct Deck) and a pier every 20 m, one template a metre tall stretched to the ground. Open: tunnels (the
track stops at the hillside; Rail Bore and Rail Mountain Portal exist), level crossings, stations.

**The town's ways** (proposed 2026-10-26, Majeric: "Try it"; built in `LayoutEdges` from the cell plans' paths).

- **Streets:** 6 m, on the cell edges between a town's cells, in pale stone paving (paths, not roads), running on
  unbroken and meeting the lanes where they leave the town.
- **The edge path:** 4 m round the town's outline, the same paving; the lanes join it.
- **Terrace paths:** 2.5 m between the benches, keeping the natural slope, the benches' banks either side. Off with the terraces, removed for good (Majeric, 2026-10-26: "revert the terracing for now... an added complication that doesn't really work"; GroundEditSettings.Terraces).
- **Verges:** a metre of low planting either side of every way (the house style's planting everywhere): flat
  strips for now, nothing on the paths.
- **Not yet:** lamps, steps, railings, cyan transit marks; what stands on the plots.

Open: town paths run across railways and rivers (to-do world-layout-town-paths-cross-claims); the verges mostly sit
on the benches' banks and barely show.

**The river** (proposed 2026-10-26; Majeric added the grass and the rocks).

- **The water:** a ribbon following the course, a little below the banks, the plan's width (growing downstream);
  lakes flat at their level.
- **The bed and banks:** the channel the ground edits already carve; the banks' look by climate (grass, reeds, stone
  through towns).
- **River grass in seeded clumps** along the banks (Majeric: "river grass along the bank in seed clumps"): grown by
  Kerr seeding from a few parents, so it gathers in clumps rather than an even strip; thickest on the inside of
  bends and on slow, wide stretches, thinner where the bank is steep.
- **Rocks where rivers leave them** (Majeric: "rocks in places where they would gather at turns"), by how real
  rivers sort their load: gravel and pebble bars on the inside of bends, where the water slows; bigger rocks at the
  foot of the cut bank on the outside, where it is fastest; boulders in the stream on steep stretches (rapids); a
  gravel bar below a confluence.
- **Crossings:** bridges where the plan has them, fords where narrow lanes cross.
- **Not yet:** flowing water, waterfalls, mills.

### The ground and what lies on it (decided 2026-10-27)

Majeric, after paths clipped the ground and rivers didn't meet their lakes: "I'm frustrated that we can't seem to
achieve the level of polish that this project deserves... The only tool you really have in your toolbox is ensuring
the precision from the start in math and code." Screenshots can't find every seam, and anything that only shows in
motion is out of their reach; precision has to be built in.

Why it clipped: the ground and everything laid on it were separate surfaces of flat triangles through their own points
(the ground's vertices 2 m or 30 m apart, a path's every 2 m), each a guess at the same curved ground, agreeing only
where they shared points; the carving only moved Lague's fixed vertices up or down, so a feature's edges fell
between them (sawtooth banks, or a narrow channel not cut at all); and the fine patch followed the player, laid out
from wherever they stood, so the same spot got different triangles at every rebuild. Painting paths into the ground
was rejected ("Painting is avoiding the problem").

The rule (Majeric): wherever two ground triangles meet along an edge and a path runs over it, the path has an edge
right above that one. So every piece of what lies on the ground sits over one ground triangle, parallel to it, a fixed
lift above, and the two can never cross. Not the same vertices: parallel facets.

1. **Fine ground fixed to the world:** each cell near the player has its own fine mesh, always laid out the same way
   from the cell and stitched to its neighbours'; loaded and unloaded, never changed. (Replaces the patch that
   follows the player.)
2. **Everything flat is cut to the ground's triangles:** paths, verges, riverbeds, lake beds and lanes split at every
   ground edge they cross, each piece's corners on that triangle's plane plus the lift; cut once, against the cell's
   fixed triangles.
3. **Beyond the fine cells, Lague's near mesh:** its triangles are fixed too, so what is drawn there is cut against them
   the same way; at the coarser levels paths are too small to draw.
4. **Water meets water by numbers:** a river's level pinned to a lake's surface where it enters and leaves it, its
   ribbon ending on the lake's shoreline; a layout test checks every river and lake.
5. **Objects stand on the same triangles:** walls, trees and rocks take their heights from the triangle under them.

First step when work starts: the fixed fine ground per cell.

**Built 2026-10-27 (overnight), awaiting Majeric's look:**

- **Fixed fine ground** (`Layout.LayoutCellGround`, replacing `LayoutFineGround`'s moving patch): a cell's fine ground
  is the planet's near triangles whose centres lie in it (the generator's own hole test, so they agree triangle for
  triangle), each cut 9 a side (about 2 m), always the same way from its corners in the order of their numbers, so a
  point two cells share is the same to the last bit. Corners are the near mesh's own vertices; normals are shared
  with whichever neighbour is built later. Cells whose seeds are within 250 m are fine; round them a border ring is
  cut out too and drawn with the near mesh's own triangles, split only along edges that touch a fine cell, so it meets
  both the fine cells and the planet's untouched triangles exactly. Colliders go in at once (a cell's collider hole is
  exactly its triangles, `TerrainHoles.Hole.Only`); anyone standing where a cell turns fine is lifted onto it (a near
  triangle's chord lies a metre or two under the true ground). About 2 ms of main thread a fine cell.
- **Hiding the planet's drawn triangles on the GPU** (2026-10-27, replacing cutting them out of the render tiles): each
  fine tile vertex carries its layout cell (+1) in TexCoord3 and the Earth shader's vertex stage reads a small R8
  texture, `_HiddenCells`, collapsing the triangles of hidden cells (`addshadow`, so shadows match). The holes are now
  `CollidersOnly`, so only collider tiles are re-baked; `TerrainHoles.Replace` adds and removes in one change.
  `LayoutCellGround.HideOnGpu` (default true) switches it back to cutting. It recentres every 80 m (was 30) and waits
  for the planet's cut before a new round. On a 1.5 km fly-over: render-tile re-meshes 350 to 0, main-thread cut time
  548 to 67 ms.
- **The ground dissolves in** (2026-11-11, awaiting Majeric's look). Majeric: "Instead of the land changes popping in.
  Can we cross fade them too?" Asked which way, they chose the dissolve the buildings and trees already use over a
  geometric morph (the morph leaves colours and crops switching in a frame, does nothing on the ring, whose fine ground
  has the terrain's own shape, and moves the ground under lanes laid meanwhile). Everything that draws ground holds two
  times on one clock: when it began to appear and when it began to go (`GroundFade`, `Assets/Rendering/URP/GroundFade.hlsl`).
  A swap gives what comes and what goes the same time, and both shaders (Celestial/Earth, FairWeather/Terrain) keep or drop
  each pixel by the same dither, so a pixel shows the old ground or the new, never both and never neither; an earlier
  swap is always further on than a later one, so overlapping swaps sort out pixel by pixel too, and every seam stays
  between pieces of the same moment. The planet's own triangles have their times per cell in `_HiddenCells` (two floats a
  cell now, was a byte), the ring's in `_RingHidden`; a fine or border piece has its in a property block, taken off when
  it is whole (so it is batched again). An old piece is drawn 1.5 s longer, then put away or destroyed. Colliders change
  at once, as before. Shadows change over at the middle of the dissolve (a dither would hole the shadow map; they
  reach 90 m, the ground arrives at up to 1 km). Cost: nothing per round; per frame the clock and a look down the list
  of dissolving pieces; per swap a block on each piece that changed and the cells' texture (about 160 KB on Humble
  Abode) uploaded; on the GPU the changing cells drawn twice for 1.5 s. `GroundFade.Enabled = false` brings the old
  swap back for comparing. Cut as holes instead (`HideOnGpu` false) the ground still changes at once.
- **Laid on the ground, never through it:** `LayoutCellGround.GroundSurface.ConformTriangles` cuts flat things at every
  edge of the fine ground they cross; each piece lies in its small triangle's plane, lifted 4 cm straight up (not along
  the normal: that leaned into the next triangle where the ground folds), pieces welded. The lanes, town ways, verges
  (`LayoutEdges`) and the river and lake beds (`LayoutRivers`) are laid this way; walls, hedges, fences, trees, grass and
  stones stand on the ground as drawn (`GroundAt`). They are built only on fine cells.
- **Each cell is built once** (2026-10-27): a cell reads its neighbours' plans too, but lays its paths, ways, verges,
  river beds and river stones only over its own fine ground (`LayoutCellGround.Surface(int cell)`); river water stays
  with the stretch's owning cell. Nothing is rebuilt when a neighbour turns fine or goes. Fly-over: edge builds 54 to
  34, river builds 115 to 34.
- **Finding redundant refreshes:** `Temp/refresh.log` (`RefreshLog`: time, frame, metres moved, who, what; reset each
  play) is written by the fine ground, edges, rivers, generator and tiles. Fly the test camera over a stretch
  (`tools/unity.py --mine cam fly ...`) and look for the same cell built twice with little movement between.
- **Water meets water by numbers:** a river flowing into a lake ends where its level comes down to the lake's surface,
  its last cross-section at exactly that level; a river flowing out is cut along the near triangles' edges where the
  lake's triangles end (`ClipByNearTriangles`), its level eased from the surface. Lake water and beds use the near
  mesh's own vertices (the lakes file now carries each point's corner number).
- **Checks to run** (in play, as a queued job): `LayoutCellGround.CheckSeams()` (every vertex on a fine cell's open
  edge matches a neighbour's, normal included) and `CheckLaid(root, names)` (every laid vertex measured straight down
  to the drawn ground). Overnight: 2,600 seam vertices, 0 unmatched; 40,788 bed and 16,120 path vertices all 3.8 to
  4.4 cm above the ground, none below.
- **Rivers meet the sea by numbers** (2026-10-31, awaiting Majeric's look): as with lakes, a river's water now comes to the
  sea's level. The ground edit stops at the waterline (`WorldGroundEdits.MeetSea`, a copy of the course cut short, so the
  corridors and railways are untouched), the bed is held at the sea's depth, and the channel opens out over its last 30 m.
  The builder reads that widening (`MouthShare`) to thin the water and bed away. Rivers here are small and arrive on steep
  coasts (median 4 m wide, 1 in 2.5 over the last 100 m), so shaped mouths would need ground built out, such as gravel fans.
- **A town's way takes over a lane on the same line** (2026-10-31): the cell plans lay no lane between the same two nodes
  as a town's way (`WorldLanes.GiveWayToTown`), so the two no longer fight; its `laneEnds` are NaN and it joins no junction.
- **Ways by rivers** (2026-10-31, awaiting Majeric's look): a way's seat now reads the neighbouring cells' plans too, so a way
  on a cell's edge stands clear of a river that is only in the next plan, and a river's bed thins away round ways, verges and
  junction patches as really laid (`LayoutRivers.KeepBedOffWays`). `tools/layer-scan.py` reads the plans, so it still lists
  these overlaps. Ways can still follow a river's line and hide it (to-do `bug-ways-on-top-of-rivers`).
- **Not yet:** where rivers join, their water still overlaps (a first try at cutting it is switched off:
  `LayoutRivers.ShapeConfluences`); paths and beds end at the fine cells' edge (about 250 m).

## What exists today, and what to do with it

To be filled in once the plan is agreed: each existing system, which idea it serves, and whether it stays, changes or
goes.
