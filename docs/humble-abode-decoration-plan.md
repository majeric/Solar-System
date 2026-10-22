# Decorating Humble Abode: plan

To-do 6: towns, forests, fields, paths and props on Humble Abode's surface, reusing Fair Weather's generator and its
building grammar. This is the plan: what's in the way, the approach, the order of work, what's built, and the
decisions that are Majeric's.

Revised 2026-09-29 at Majeric's suggestion: the land is divided into **Voronoi regions over the whole sphere**, each
generated in its own local map, instead of into long strips ("corridors") that copied the shape of Fair Weather's
ring. Strips came from reusing the ring's code, not from what suits a planet.

## The setting

Majeric (2026-09-29): the civilisation has left Humble Abode. It was advanced and solarpunk; it built Fair Weather for
an expanding civilisation, and it restored the planet's wilderness before it went. Ruins, too. So:

- **Mostly wild, by design.** Nearly every region is restored forest, grassland, marsh, coast, mountain; the climate
  bands carry the variety.
- **Towns left standing.** A few regions hold the old solarpunk towns, still standing but empty and being taken back:
  roof gardens grown into trees, paths cracked and grassed over, climbers on the walls, fountains dry or turned to
  ponds. The same building grammar with an "abandoned for N years" dial.
- **Ruins, the older layer.** What was taken down for the rewilding: foundations, broken plinths, the stumps of
  towers, an old line showing as a straight ridge through a forest. Scattered through the wild as landmarks (and
  places for cats to hide).
- **What still works.** The space elevator, and a few stewardship posts keeping the rewilding going (solar arrays,
  weather masts, seed stations): the planet's version of Fair Weather's machine beneath.
- **From orbit,** almost no lights at night: the elevator and a few faint posts.

How long ago (Majeric): not long. The players were asleep when everyone left. So the towns are intact and only
lightly overgrown (lawns gone to meadow, gardens run wild, paths grassing over, nothing fallen), and the ruins are the
older, deliberate layer from the rewilding, not decay. Open: where the people went.

## What we're working with

**The planet** (`LargeSolarSystem.unity`): radius 6,000 m, surface gravity 12 m/s², a 600 s day. Its surface is
452 km² (the equator is 37.7 km round), about 120 times Fair Weather's floor. The sea sits at exactly r = 6,000 m.
Relief comes from a GPU compute kernel (`EarthHeight.compute`). The mesh is one whole-planet octahedron sphere swapped
by LOD: triangle edges about 31 m near, 94 m and 185 m further out; the collider's edges are about 47 m. Heights can be
read for any set of directions on the CPU by running the shape's compute (`CelestialBodyShape.CalculateHeights`) and
reading it back.

A small planet has a close horizon: about 155 m standing up, 1.1 km from 100 m up. Most of the planet is out of
sight from the ground, which makes streaming easy; from orbit a whole hemisphere shows, which makes the far view the
hard part.

**Fair Weather's generator** (see `fair-weather/generator-structure.md`): eight nodes, their layers, the building
grammar. Its top level is already a Voronoi (land-use cells labelled city, suburb, farmland, forest, lake, mountain,
parkland). Everything below it assumes the ring's strip: the canal down the middle, the monorail over it, streets
along the banks and across to the walls, plots facing the canal. The graph itself, PathFinder (a local grid A*),
parcel geometry, MeshKit, ChunkLod and the building grammar are free of the ring.

## The approach: regions

**Land use over the whole sphere.** Sites are scattered over the planet (evenly, then relaxed so the cells are
roughly equal) and the sphere is divided into their Voronoi cells, a few hundred metres to a couple of kilometres
across. Each region is labelled from what's there: its height and slope, its distance to the sea, its latitude band
(see Latitude), and its neighbours, with the same community story as Fair Weather (people work in the city, live in
the suburb, are fed by the farmland, and play in the forest, by the lake and on the mountain):

- **Wild:** forest, grassland, scrub, marsh, mountain, beach, tundra, ice.
- **Worked:** farmland, orchards, pasture.
- **Left behind:** an abandoned town's centre and suburbs, a village, ruins; the elevator's base and the stewardship
  posts, still working.

Settled regions cluster: a town is a centre region with suburbs round it and farmland beyond, in a valley, on a
coast or round a lake, where the land is flat enough and there's water. Most of the planet stays wild.

**Detail inside each region, in its own flat map.** A developed region gets a local map on the sphere (a flat
projection round its centre, like the pilot town's `PatchFrame`), and the lower nodes run in it: terrain read from the
planet and graded, streets and paths, plots, buildings, gardens, props. A region's map is a few hundred metres to a
couple of kilometres across, so the flat projection stretches distances by well under 1%.

**Between regions.** Roads, paths, a rail line and rivers cross region borders, so they're laid out first, at the
planet scale: rivers run downhill from the hills to the sea; roads and rail join the towns, the elevator base and the
villages, taking the gentlest line (PathFinder on the planet's heights). Each region then finds these ways already
crossing it and builds its streets from them, as Fair Weather's streets start from the canal and the stations. A
`GroundSpace` chart that is open rather than closed (as `PlanetPatch` is) is the natural frame for a river or a rail
line with its banks and verges.

**The wild** fills every region that isn't built on, and the gaps inside the ones that are, at runtime near the camera
(`WildScatter`): nothing stored per tree, the same every visit from a seed per cell.

### What changes in the generator

| Fair Weather | Humble Abode |
|---|---|
| Land-use Voronoi on the ring's strip, with the ring's rules (cities evenly round the loop, touching the canal) | Voronoi on the sphere, with the planet's rules (towns where it's flat, near water, clustered) |
| The canal and the monorail are every street's starting point | The ways that cross the region (river, road, rail) and its borders are the starting points |
| Streets run along the banks and across to the walls | Streets follow the region's own shape: a spine through the centre, then blocks off it, closes at the edges |
| Plots face the canal | Plots face the nearest street |
| Walls at ±200 m, foothills against them | Open edges that meet the neighbouring region (or fade into the wild) |
| Terrain made by the generator | Terrain read from the planet, then graded |
| Everything built at load | Regions near the camera built, far ones as an overlay (see Far view) |

The land-use node is rewritten for the sphere. The streets and plots layers are the other big change: they need a
mode where the layout comes from the region's shape and the ways crossing it, not from a canal. The building grammar,
plants and props carry over (with the climate dials, below).

### Terrain

In a developed region the ground is **read** from the planet (heights on a 2 m grid, one compute dispatch, read back),
then shaped the way people would: river beds carved, paths graded, plots and squares levelled. It's built as chunk
meshes at 2 m with LODs and skirts. The planet's own mesh and collider are cut away under it (`TerrainHoles`, built
for the pilot town), and the edge blends back to the planet's own heights so the seam is a line of matching heights.
The ground shares the planet's Earth shader, so it looks the same.

### Water

The sea is the planet's ocean shell at r = 6,000 m. A river isn't level: it falls towards the sea, drawn as reaches of
water on the ocean shader, each flat at its own level, stepping down at weirs and falls (Fair Weather already has
falls). Lakes are flat patches at their own radius, and make a good centre for a town.

### Latitude

Majeric (2026-09-29): the decorations must reflect the latitude. Latitude is measured from the planet's spin axis
(tilted 15°, so the sun stands overhead within 15° of the equator), and it's an input to every layer, through one
shared table of **climate bands**, blended across their edges with noise so no line shows (`Climate.cs`, built):

| Band | Latitude | The wild | Farms | Towns |
|---|---|---|---|---|
| Tropical | 0-15° | rainforest, palms, mangroves at the coast | terraced paddies, orchards | open and shaded: deep overhangs, courtyards, louvres, planted roofs |
| Warm | 15-35° | dry woods, scrub, grassland | vineyards, olive groves | pale and thick-walled, small windows on the sun side, pergolas |
| Temperate | 35-55° | broadleaf and mixed forest, meadows | fields and hedgerows | Fair Weather's balance of glass, terraces and gardens |
| Boreal | 55-66° | conifers, birch, bog | greenhouses, hardy crops | compact and low, big glazing to the sun, sheltered walks |
| Polar | 66°+ | tundra, bare rock, then the ice cap | none | outposts only, if any |

Height moves a place colder (6° of latitude per 100 m), and distance to the sea wetter or drier. What changes by band:
the wild's plants and densities (built); the land-use labels (no towns on the ice, paddies in the tropics); farm
layouts and crops; the building grammar's climate dials (overhang depth, glazing share, wall thickness, roof planting,
courtyard or compact forms: one grammar, not five); and the ground's colour, which the Earth shader should take from
the bands (a shared-shader change, so the other planets need a look after it).

### Far view and streaming

Standing in a town, the next one is below the horizon, so only regions within about 2 km of the camera are built.
From orbit, towns are too small to model: developed regions paint a **colour and night-lights overlay** into the
planet's shading (a cube map the Earth shader samples), so towns show as pale patches by day and lights at night. The
600 s day means night comes every five minutes; the town lights are real lights near the camera (no fake glow) and
emissive windows beyond. Everything built is parented to the planet's transform, so it turns with the planet and the
floating origin moves it for free.

## What's built (2026-09-29, not yet committed)

- **The pilot town** (`HumbleAbode/PilotTown.cs`, `PatchFrame.cs`, `PatchGround.cs`, `PlanetStructure.shader`;
  `Celestial/TerrainHoles.cs` and an opt-in hole cut in `CelestialBodyGenerator.cs`): six buildings, props and lamps
  beside the elevator's base on the planet's real heights, the planet's triangles cut out under it, no visible seam.
  Known: a 1.4 s hitch cutting the hole; the new shader needs including in builds.
- **Sky light** (`Environment/SkyLight.cs`): under a planet's sky, faces turned from the sun are lit by the sky and
  the sunlit ground (they drew black before); the planets' own surface shaders leave it out.
- **GroundSpace** (was StripSpace): Fair Weather's ring coordinates generalised into a chart with two grounds,
  the ring and `PlanetPatch` (2026-10-22); the static "current space" is gone, so two places can build at once.
- **Climate bands and the wild** (`HumbleAbode/Climate*.cs`, `Wild*.cs`): the band table, and trees, bushes, rocks
  and ground plants scattered near the camera by band, with a spacing rule (trees on a jittered grid a crown apart,
  the rest clear of trunks) and a clearing round the elevator's base. Palms and cacti are in the plant library.
  Known: distant trees look pale (to tune).

## Order of work

1. ~~A pilot town, by hand~~ (built).
2. **Land use on the sphere:** sites, relaxation, the Voronoi on the sphere, labels from terrain, climate and
   neighbours; drawn as a map for review before anything is built on it. Also sets where the wild grows (forest
   regions dense, grassland open) in place of today's noise.
3. **Ways between regions:** rivers downhill to the sea, roads and rail between the settled regions and the
   elevator base.
4. **One generated town:** the region with the elevator's base and its neighbours, with the streets and plots layers
   working from the region's shape and the ways crossing it; terrain read and graded; holes cut.
5. **Water:** river reaches and falls, lakes.
6. **Climate in the towns:** the grammar's dials, crops by band, the ground's colour by band.
7. **Far view and streaming:** the overlay in the Earth shader; regions built by distance.
8. **Better tree placement** (to-do 26): layers, groves, forest edges, walking gaps.

Each step has a look for Majeric before the next. Steps that touch shared code (the generator, the planet's generator,
the Earth shader) need Fair Weather's regeneration check and a look at the other planets.

## Decisions for Majeric

Settled by the setting (2026-09-29): mostly wild; a few abandoned solarpunk towns in Fair Weather's vernacular;
ruins; the stewardship posts are the machinery. Still open:

1. **Where the people went.**
2. **Where the first abandoned town is:** round the elevator's base, or on the nearest coast or lake with the
   elevator's base as a station outside it?
3. **The ways that remain:** old paths and a disused line between the towns, overgrown?
