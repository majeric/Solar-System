# Visual targets and goals

Majeric (2026-11-02): "My expectation is that everything that we do is an evolution towards a visual target. I created
that help shape these goals. I expect everything to be recorded and tracked and only until I explicitly abandon an
approach or goal do we set it aside."

**How to use this file.** Before briefing or building in an area, read its entry. Start from its target, reuse what
the target already has, and name the target in the brief. A goal stays **live** until Majeric sets it aside; no agent
drops or replaces one on its own judgement. When Majeric gives a new target, goal or decision, add it here: their words,
the date, the status. When they set one aside, move it to "Set aside by Majeric" with the date and why. Anything that
looks forgotten goes under "Possibly dropped" for Majeric to answer, not decided by an agent. The same holds for the
to-do list: on 2026-11-03 Majeric had every item an agent had closed without their say reopened.

First gathered 2026-11-03 from CLAUDE.md, the coordinator's memory, `docs/world-plan.md`, `docs/shared-builder-plan.md`,
`docs/todo.json`, `docs/city-generation.html`, `docs/world-builder.html`, `docs/landscape-elements.md`, the journal and
the skills. Ids in backticks are to-do items (`python tools/todo.py show <id>`).

## Everywhere

**Target:** the Landscape scene, `Assets/GeometryNodes/Landscape/Landscape.unity`, and its graphs in
`Assets/GeometryNodes/Landscape/Graphs/` (Farmland, Barn, Greenhouse, Orchard, Village, Dome, Villa, Town, City,
District, Crescent, Needle, Terraced Tower, Skywalk, Forest, Meadow, Waters, Beach, Ruins, Stewardship and more).
Majeric's pictures of it: `docs/visual-targets/landscape-farm.webp`, `docs/visual-targets/landscape-village.webp`.

**Distance rules** (Majeric, 2026-11-05, from the train: "I'm just effectively seeing the outline of the voronoi cells"; live):
- **0.3 m and under:** near models only, "like how most video games do grass", otherwise "just paint on the floor".
- **0.3 to 3 m:** each kind has "a measured range distance and then just fade in and out based on that distance".
- **3 m and up:** "would extend out to 1km".
- **Tuned, not fixed** (Majeric, 2026-11-29; live): "LOD and distance should be tuned rather that statically defined." The
  distances above and the hand-overs between a model's levels are to come from tuning (measured cost against what is seen),
  not from constants in code. Plan: `docs/frame-rate-governor-plan.md`, "Tuned, not fixed".

- **Evolve toward the targets.** Quoted above (2026-11-02). Live.
- **Use every Landscape element.** "Every element we made should be used in those locations" (2026-10-08,
  `docs/landscape-elements.md`). Restated 2026-10-22: every landscape-scene structure and tree is reused. Live.
- **Copy over what the builder lacks, keep what we have.** "If there's something in the landscape's graph that you
  don't have, copy it over, however leave that which we already have otherwise" (2026-11-03). Live.
- **Solarpunk house style, ring and planet.** "Don't forget our solarpunk aesthetic for the buildings" (2026-10-22):
  white curved terraces, planting on roofs, blue glass, cyan only for transit. Live.
- **Quaternius's middle ground.** Low poly, flat colours, stylised but not toy-like; packs "too realistic or too
  cartoony" rejected (2026-09-29). Art from code or CC0 only. Live.
- **Dappled organic texturing.** Grass, paths, crops and terrain use Humble Abode's dappled noise (2026-09-27). Live.
- **Looked after, not wild; pristine, not cluttered.** "Let go of the wild concept" and "Items would have been tidied
  away by robots. It would be clean pristine environments but empty" (2026-10-22). Live.
- **Heroes in some cells.** "They all don't have to have hero items. Only some" (2026-10-31). Live.
- **The Voronoi cells are part of the look.** "There's something about Voronoi and low-poly together... you see it all
  subdivided where humans exist" (2026-10-25, `world-plan.md` "Agreed so far" 5). How it shows is still open. Live.
- **Each cell its own ground tint,** a patchwork where people live and work (2026-10-25; confirmed 2026-11-03). Live;
  no builder does it yet.
- **The premise: people left in a hurry, robots keep it tended.** Both hold: the civilisation left in a hurry and the
  players are custodians who slept in (2026-10-06), and the worlds are looked after but empty, "clean pristine
  environments but empty" (2026-10-22). Confirmed 2026-11-03. Live.
- **Precision from the start.** "The only tool you really have in your toolbox is ensuring the precision from the start
  in math and code" (2026-10-27, `world-plan.md` "The ground and what lies on it"). Live.
- **Diversity over polish.** "Stop fixing what is broken, and really innovate" (2026-10-22). Live.
- **Procedural over static models.** "I want procedurally generated content. I want to remove more static models"
  (2026-10-22, `ha-building-brief`). Live.
- **Modular models.** Tree variants on one trunk, buildings from mixed blocks (2026-10-28). Live as a CLAUDE.md rule,
  though its item `76b` was closed.
- **Models know their ground and their plot.** "There is no consistent solution that anchors any of these models to
  the ground. bushes, stairs, foundations or other visual elements just stop at a plain and don't extend to the
  ground... Models need to be aware of the volume they are allowed to occupy and the shape of the ground in some way"
  (2026-11-19, from reviewing buildings in the Model Review). Majeric's decision the same day: **ground parts fitted on
  placing** - the body stays one baked mesh drawn in batches; the model's definition marks what must meet the ground
  (base outline, each door's stair, planting, posts) and the plot it may fill; on placing, the world fits those parts
  to the real ground; the Model Review feeds the same ground and plot so it is checked there first. Set aside by him:
  building the whole model per place, and levelling a pad under everything. To-do `models-know-ground-and-plot`. Live.
- **Every face of a building is designed.** "the sides and backs of buildings are neglected in their design. No
  windows, doors or other features that would make up a building" (2026-11-19). To start once models know their plot
  (which faces are open, which touch a neighbour): to-do `buildings-sides-and-backs`. Live.
- **60 fps.** "My target is 60fps" (2026-10-26, `perf-60fps`). Live.
- **Past fossil fuels.** "I do want to communicate that this is a world that has gotten past fossil fuels" (2026-11-04):
  clean energy is seen across the country, solar flowers and wind turbines in the meadows as well as the energy gardens
  (`meadow-energy`). **In most meadows, among mixed planting** (2026-11-22): "in the meadows, that we should mix a few
  different types of plants and then scatter wind turbines or solar arrays in most of them." Then, on the count
  (1,523 meadows): "a mix and match of a 1/3 of all meadows dramatically increasing the number of them." Built
  2026-11-22 as the cell is read (`EnergyGardens.Meadow`, `WildPlanting.Companions`), unseen. **No large
  turbine in a village** (2026-11-22, on village 46: "remove the large turbine from the villiage recipe"): a
  village's mill is a fountain now; the small turbines in the houses' yards stay. Live.

## Humble Abode landscape

**Target:** the Landscape scene. Settings: `Assets/Celestial Body/Solar System/Humble Abode/Humble Abode Layout.asset`.

- **Lived in.** "I want to look across the landscape and see that it's lived in" (2026-10-22). Live.
- **Spartan, copses not filled cells.** "I wanted copses of trees and not entire Voronoi cells filled with trees"
  (2026-10-25). A cell's type is what it contains, not what fills it; only settlements fill cells. Live.
- **Keep the planet's shape.** "I think I want to stick to the original" (2026-10-25). Live.
- **Ground by region.** Meadow colour by latitude and distance from the sea (2026-10-21, `ground-by-region`). Live.
- **Regional contrast.** "I should be able to fly over and say: that's X region, I've seen that before" (2026-10-07,
  `td-ha-wild-regional-themes`). Live.
- **Hedges and stone walls.** "I do like the hedges and stone walls etc. that would look cool" (2026-10-22). Live.
- **Fade in, big to small.** "Can we fade dynamically loaded things in so they don't harshly pop in?" (2026-10-26,
  `67`, `74`). Live. Reaffirmed and widened by Majeric, 2026-11-29: "This is still important and should apply to anything
  that dynamically loads." So it binds every loader and every kind of thing, arriving and leaving, not only the tiles.
- **The middle range: large things at their near detail, small things gone.** "medium distance should just show large
  objects at the same complexity as their near models.. and simply the medium distance for small and low ground objects
  should be absent or modifiers to the ground texture"; "We can use dappling texturing to suggest paths etc." (2026-11-03,
  `ground-painting-lod`). Things 3 m or taller, as placed, keep their near model out to their far level; lower ones (fences,
  crops, signposts) stop at 120 m, and the ground's own dappled texture (field rows, lanes laid flat) carries on past
  them. Hedges and walls stay, since boundaries are what read as looked after from afar, and lanes keep their flat strips at
  every distance rather than being painted into the ground (Majeric, 2026-11-03: "Keep the strips"). Live. This is the middle range
  only: near paths are still built, as "Painting is avoiding the problem" (2026-10-27) holds.
- **Ruins.** "I am loving seeing the ancient ruins" (2026-10-25); castle, pyramid and mountain temple (2026-10-08,
  `td-ha-ruin-castle`); ruins by climate (2026-10-31). Live.
- **Weather.** Rain and snow without full simulation (2026-10-21, `weather-rain-and-snow`). Live, idle.

**Detail:** `docs/world-plan.md` (Handover first), the `humble-abode-decoration` skill, `docs/journal/ground.html`.

## Farms

**Target:** the Landscape scene's Farmland, Barn, Greenhouse and Orchard graphs; `docs/visual-targets/landscape-farm.webp`:
single crop plants in rows following the contours on brown earth, a glass greenhouse, a barn. Buildings sized to the
astronaut.

- **Adopt the Landscape farms.** "The farms are terrible. Look at the 'Landscape' scene and adopt the visual target"
  (2026-11-02). Live.
- **A farm or two in a cell.** "A cell should contain a farm or two, not that the cell should be a farm" (2026-10-25,
  `cells-contain-not-fill`). Live.
- **Fields grow out of settlements.** "Fields should be an extension of settlements but take up more room" (2026-10-22,
  `regions-farmland`): gardens, then fields, then pasture and coppice, then wild. Live.
- **Provincial farm buildings.** Farming cells next, "tailor the farming building for provincial variants" (2026-11-02,
  `91`). Live.
- **Provincial forms, plus the Landscape's Barn and Greenhouse everywhere.** Decided 2026-11-03. Live.
- **A garden for every village** (2026-10-31, `docs/journal/cells/ANSWERS.md`). Live. Its "terraces are walls; none in
  cold climates" is dropped: no land terraces at all (2026-11-04, see Set aside).
- **Flat sites for big things** (`sites-flat-terraces`) and ruin terraces (`idea-ruin-terraces`). No preference given,
  2026-11-02; live until Majeric sets them aside. Field (farm) terraces are dropped, 2026-11-04 (see Set aside).
- **Solar gardens.** Tended and pristine, a cell holding an array; "Just use the seeding" (2026-11-01,
  `test-energy-garden`). Live.

**Detail:** `world-plan.md` (land use), `docs/journal/cells/farmed-land.html`.

## Villages

**Target:** the Landscape scene's Village, Dome and Villa graphs; `docs/visual-targets/landscape-village.webp`: earthen
cob homes with wind towers, roof gardens and pergolas around paths and a hero tree.

- **Cob homes and variants.** "use this style of building in villages, along with variants of it" (2026-11-02). Live.
- **Sized to the player.** "make sure that building proportions are aligned with the player's size" (2026-11-02). Live.
- **The cob texture is kept** by giving each part its own material in batching (2026-11-03). Live.
- **Village 64 is the first village** (2026-11-03). Live.
- **Draw on the city reference's building families** (`docs/visual-targets/city/`, earth and hillside homes, pods,
  canopies and the rest), not one style (2026-11-03). Live.
- **One or two cells, a hero by setting** (mill, chapel, well), a garden for every village (`world-plan.md`
  "Settlements"; 2026-10-31). Live.
- **Little gardens with the houses, in towns and villages.** "would expect towns and villages would have little gardens
  associated with them. They might look like tiny hobby farms. They might have a shed and a small turbine or something."
  (2026-11-22, `house-gardens`). Said on seeing that a village cell is six houses, a fruit tree each, a bench and
  little else, with no hedge or wall on any edge. A mix, not one per house: "Not every one. Some might just have
  backyard lawns or little gardens." (2026-11-22). Twenty kinds defined and 11 built behind every village house, with
  the paths between houses (`docs/house-gardens.md`, `Layout/HouseYards`); towns and 9 kinds to come; unseen. Live.
- **Places that read as lived in.** "We need something that genuinely looks like it's a place that's lived in"
  (2026-10-22, `ha-places-read`, `docs/city-generation.html`). Live.

## Towns and cities

**Target:** Majeric's reference set "Research Solarpunk Cities" (2026-11-03,
https://chatgpt.com/share/6ae95fb9-a8c4-83e8-ab8f-903cabf8adb1), replacing the lost city picture of 2026-10-01
(`land-city-target`). Its 35 pictures are saved in `docs/visual-targets/city/`. **Closest to our look: 25 and 35**,
the set's low-poly grids, one building per family, low poly as the game is. **Towns, villages and cities draw on
these families, not on one style.**

| Family | Pictures |
|---|---|
| Round stacked towers, skybridges, solar trees | 01, 06, 08, 31 |
| White curved and terraced forms | 02, 05, 10, 11, 12, 32 |
| Vertical forests | 24 |
| Street life: cafes and planting | 03, 04 |
| Water cities and canals | 02, 09, 10, 33 |
| Earth, hillside and country homes | 07, 14 |
| Domes, biomes and biomorphic shells | 15, 26, 34 |
| Spiral and shell forms | 21, 23 |
| Petal and lotus forms | 22 |
| Art Nouveau | 27 |
| Pods, hexes, stacked boxes and tubes | 16, 18, 19, 20 |
| Retro pod houses | 28, 29, 30 |
| Canopies | 13, 17 |
| Low-poly grids, one per family | 25, 35 |

- 01: round planted towers with wind turbines, glass skybridges, solar-panel canopy trees, turf-roofed domes, a canal.
- 02: white curved terraced towers with trees on every floor, on islands in turquoise canals with footbridges.
- 03: a green street of cafes, painted timber houses with planted roofs and balconies.
- 04: a tropical street of timber houses with balconies, umbrellas and a solar-roofed building.
- 05: flowing white wave terraces with glass between and planting along every edge.
- 06: glass petal towers on timber lattice stems, stacked round planted platforms, a glass dome, a pond.
- 07: timber houses with solar roofs and fenced gardens in a mountain valley, a town of white towers beyond.
- 08: glass-roofed timber skywalks over a river valley, round turf-roofed houses, small turbines.
- 09: a water city round a tree-crowned fountain island, stacked round planted platforms, boardwalks.
- 10: ornate white towers over a turquoise lagoon, curved cafe pavilions on rocks.
- 11: a tapered tower in a white ribbed frame, planted balconies behind.
- 12: a twisting tower of rotating, planted floors round a glass core.
- 13: a stepped building of columns crowned with trees, by a river.
- 14: earth homes dug into a terraced hillside: round white openings, stone walls, planted roofs.
- 15: Eden-style biomes of hexagon panels in a quarry.
- 16: white barrel-vault pod houses round planted courts, with outside stairs.
- 17: a raised waterside deck under fluted mushroom columns whose caps are planted with trees.
- 18: stacked timber hexagon homes with planting in them.
- 19: stacked concrete box housing with roof gardens.
- 20: a facade of round timber-lined tubes, each a planted bay.
- 21: a spiral timber building round a planted court, a water channel on its roof, faced with solar glass.
- 22: a white lotus temple of petal shells.
- 23: a nautilus harbour building, white fins round a glass spiral.
- 24: vertical forest towers with planted balconies.
- 25: the ten-building low-poly grid: arched solar block with a waterwheel, spiral glass tower, geodesic dome, hex
  timber cells, mushroom platforms with skywalks, ring building with turbines, A-frame timber houses, sphere pods on
  stilts, brick factory with glass roofs, lotus pavilion.
- 26: glass pebble towers.
- 27: an Art Nouveau promenade with green ironwork and domes.
- 28: yellow and white pod houses.
- 29: an orange and white round tower house with outside stairs.
- 30: a patchwork house of pipes, tubes and balconies.
- 31: a domed round tower with balconies in a forest.
- 32: white sweeping towers clad in planting.
- 33: a canyon city with towers over a green canal.
- 34: an island of biomorphic white lattice towers and glass domes.
- 35: the twelve-building low-poly grid: stacked round tower with stairs, white sweeping towers, a twisted glass tower
  with a skybridge, a canyon canal, a lattice tower island with domes, stacked disc towers, planted blocks, supertree
  canopies, an Art Nouveau domed bridge, a yellow pod house, an orange round tower with balconies, a modular pipe house.

The parts to build them from in code: cylindrical cores, stacked platforms, curved facade segments, skybridges, modular
balconies and points where planting attaches. Also the Landscape scene's City, District, Town, Needle and Terraced
Tower graphs.

- **Diversity.** "I am seeing a lot of repetition of the same cities... I would like to see more diversity"
  (2026-10-22). Live.
- **Regional architecture modified by climate.** "I hope to see the diversity of buildings" (2026-11-02). Live.
- **Solarpunk, not modern.** "modern, not solar punk" and "Can you remove those modern buildings please" (2026-11-02,
  `test-town-forms`). Live; the forms were redrawn and await their look.
- **Layered cities.** A downtown of "ridiculously tall" towers, then inner city, suburbs, outskirts, farms
  (`world-plan.md` "Settlements"). Towns built in layers over time. Live.
- **The elevator base.** "I love the shape of the elevator base... I would like it to house a train station, and
  incorporate the elevator room" (2026-10-25, `elevator-base-station`). **Set aside by Majeric** (2026-11-11: "Remove
  the station off the Space elevator... I'm kind of over it now"): the base keeps its shape; Central Station is an
  ordinary station in the capital.
- **Six provinces.** "Start with 6 and see how we like it" (2026-10-22, `provinces`). Live.
- **Provinces keep their names and path plans** alongside their architecture: Dryfield, Saltmere, Thwaite, Carrowmoor,
  Appleforth and Wintermarch, with radial or quayside plans (`docs/world-builder.html`). Confirmed 2026-11-03. Live.
- **The city-generation plan.** Quarters, a reason to exist for each place, a brief per lot, a high street, frayed
  edges (`docs/city-generation.html`; items `ha-high-street`, `ha-frayed-edge`, `ha-armatures`, `ha-town-age`,
  `ha-quarters`, `ha-roll-call`). Confirmed 2026-11-03. Live; it belongs in `world-plan.md`, which doesn't carry it yet.
- **Settlements have a coherent structure.** "At the moment, the settlements are just a grid of buildings. They need a
  coherent structure" (2026-11-21, snapshot 3HJH). Towns take `settlement-plan.html`'s "The town" (a square where two
  ways meet with the hero on it, an old core, later rows in gardens, one green, a station, allotments at the edge),
  town 14 first, then all 30 towns (2026-11-22, "Roll out"; `test-landscaping-town-14-laid`); villages take "The village" (one lane, houses either side with gardens behind, a green with the hero, allotments at
  one end and a paddock at the other; all 42, 2026-11-22, `test-landscaping-villages-by-role`). Live.
- **Cycle lanes and canals inside settlements** (`docs/world-builder.html`). Confirmed 2026-11-03. Live.
- **Tall buildings as one building, not stacked houses.** On the stacked village shells: "It still looks like houses
  stacked on top of each other", the fault being the stacked shape and "The flat bottoms" (2026-11-04). Reference:
  Kurokawa's Nakagin Capsule Tower (https://a.storyblok.com/f/324448/607x850/2f2d1d3390/1.jpg), crisp capsules finished
  on every side, plugged onto a core that reads as the whole. Of four concepts Majeric chose "A,B,C" (floor bands,
  twisting terraces, planted platforms), mixed across the city; not D, the capsule tower (2026-11-04). Live; being built.

- **An arcology in place of the sky towers.** "I think I want to replace the towers with an arcology. Build one"
  (2026-11-25). Target: `docs/visual-targets/arcology.png`, a tall tapered glass spire in white ribbed blades with four
  lesser spires round it, sweeping white arches and skybridges between them, planted terraces at every level, all on a
  low glass-domed podium with grand arched entrances, a railway running in on a viaduct. The model is
  `LandmarkGraphs.Arcology` (`Assets/GeometryNodes/Landmarks/Arcology.asset`). On the first model: "More organic. Art
  neuveau?" (2026-11-25): whiplash curves, twisting blades rooted across the plinth, budded spires, green ironwork. "I like the idea of it fitting
  the cell size and shape, and so the generated building is unique to the cell" (2026-11-25): its plinth is the cell's
  outline and `ArcologyShape.Lay` puts a lesser spire in each corner with room. Live; standing in the capital's cell
  10013 (the towers' own cell has a river, the main line and the elevator's site through it), the capital's towers gone.
  "The arches are way too much" (2026-11-26): the loops between spires removed, buttresses lowered. "This is really not
  the source image at all" (2026-11-26), then Majeric's detailed brief, `docs/visual-targets/arcology-brief.md`, which
  now leads: five towers (a central one ending in two narrow fins, two flanking at about 80%, two smaller behind) grown
  from one habitable, undulating podium (levels, sloping green roofs, arched entrances, glass atriums, solar arrays, roof
  terraces, ribs); a white exoskeleton of broad sweeping ribbons over blue glass, branching like limbs, with arches of
  rounded triangular openings and planted skybridges; generous space between towers; its palette of seven colours;
  low poly with clean surfaces. The brief's scale (central tower 800-1,000 m, foundation 800-1,200 m across) is its
  own "proposed" figure and is open against the one-cell fit (a cell is about 240 m).

**Detail:** `world-plan.md` "Settlements", `docs/city-generation.html`, `docs/world-builder.html`.

## Woods

**Target:** the Landscape scene's Forest graph and the Kerr Forest example; `Assets/Scripts/Game/Layout/WoodRecipes.cs`.

- **Kerr's seeding.** "Kerr's seeding model is totally the way to go with forests etc. it looks really good"
  (2026-10-01). Live.
- **Planted trees are placed by design, not seeded** (Majeric, 2026-11-06): "in man-made setting trees are also
  placed uniformly. Like in an orchard in rows or along a lane in a city or at a junction etc." Seeding is for woods and
  wild ground; orchards in rows, avenues along lanes and streets, specimens at junctions and squares are laid out on
  purpose. Live.
- **Managed woods.** Tended edges, thinned stands, clear understorey, rides (2026-10-22). Live.
- **Woods cross cells.** "Woods shouldn't be limited by cells. But it should be more organic" (2026-11-02,
  `woods-across-cells`). Live.
- **No salt and pepper; grouped rocks** (2026-10-07, `td-ha-wild-edges`). **Vibrant, not bleached** (2026-10-07). Live.
- **Bamboo in tropical woods; far woods painted past 3 km; 30-50% trees deep in a wood** (2026-10-31). Live.
- **Woods that read from the air.** The levels of detail "look awful from the air" (2026-09-29, `27`). Live, idle.

## Water and shores

**Target:** `Assets/GeometryNodes/Landscape/Water.mat`; `docs/water-strategy.html`; the planets' ocean effect.

- **Keep the reflection and depth.** "I like the light reflection. I like the depth shading. However, the way the water
  travels and the way the surface looks is awkward" (2026-10-07, `water-strategy`). Live.
- **Irregular waves** (2026-10-07). **River beds dappled browns and greys** (2026-10-26, `66`). Live.
- **Rivers have a source.** Rocks or a pool; they don't just start (2026-10-28, `82`). Live.
- **Rivers join lakes and the sea; bridges square to the river** (2026-10-30). Live.
- **Under lakes and rivers like the ocean** (2026-11-01, `underwater-lakes-rivers`). **Water colour by climate**,
  option 1 (2026-11-01). Live.
- **Shore cells are opportunities** for unique models (2026-10-25). **Harbour boats moored, lighthouses lit**
  (2026-10-31). Live.
- **Lighthouses only at the ocean's edge** (2026-11-21: "the procedural generation for light houses should be that they
  are spawned in cells that are at the edge of an ocean"). A settlement gets a harbour light only where one of its own cells
  has sea beside it, and it stands in that cell (`WorldSpecialPlaces.HarbourCell`); the cape lighthouses already did. Today no
  settlement of Humble Abode has such a cell, so there are none: the thirty that stood inland are other heroes now. Live.

## Fair Weather ring

**Target:** `docs/journal/img/ai/concept_target.jpg` (the ChatGPT concept), `docs/fair-weather/reference-solarpunk-buildings.webp`
(stacked white discs, blue glass, foliage crowns, ribbed domes), `docs/fair-weather/reference-white-structures.jpg`. Their white terraced towers, needle and domes, the skywalks and
cyan railings were set aside on 2026-11-03.

- **Brief.** "a hard-SF megastructure containing a soft, optimistic solarpunk civilization" (2026-09-27). Live.
- **Keep the river and train.** "The only thing I care about preserving on fair weather is the river down the middle
  with the train. Anything else can change" (2026-10-22). Live.
- **Monorail over the canal.** "the monorail should be above the river... for the entire loop" (2026-09-27,
  `docs/journal/monorail.html`). Live.
- **Same builder, same streamers.** "One of my goals from the beginning... they were to run under the same builder",
  "and the same streamers" (2026-11-01, `docs/shared-builder-plan.md`). Live.
- **Surface only.** "Keep the land and lakes for fairweather. Just the surface landscaping" (2026-10-31). Live.
- **Layout.** 8 regions, one per tram stop; settlements of 16, 6 and 2 cells; no new tram halts; the river, its walk and
  the tram are exclusive zones (2026-10-31 to 11-01). Live.
- **Landscaped by Humble Abode's system, every cell populated.** "do the landscaping for Fairweather using the same system", "All
  the cells populated" (2026-12-03). Live, awaiting Majeric's audit. Claude's choices, for that audit: each region built in a
  province's family (Ivybridge Saltmere, Sedgegate Wintermarch, Valemouth Appleforth, Sorrel Dryfield, Linford Carrowmoor,
  Langfield Thwaite, Wrenstead Appleforth, Falfield Carrowmoor; the cities in the three families that have city buildings);
  the garden terraces, rice terraces and tea hills worked as fields (the planner lays out neither gardens nor terraces yet);
  the massifs' crags planted as alpine gardens; a city's towers half the planet's height.
- **Varied land.** "Cities should be separated by forests and lakes and maybe even a mountain or two" (2026-09-27). Live.
- **No roads**, paths only; keep the lamp posts' layout (2026-09-27). Live.
- **Land made by dual contouring, its texturing renewed.** "The texturing of the land was legacy and doesn't make sense. It needs
  updating. We can use dual contouring to create and shape the land contained within fair weather" (2026-12-03). In the dual
  contouring scenes only; the ground and its look from the plan as one piece (`docs/dual-contouring-plan.md`). Live.

**Detail:** `docs/shared-builder-plan.md`, `docs/fair-weather/procedural-plan.md`, the `fair-weather-generator` skill.

## Buildings and architecture

**Target:** `docs/journal/img/ai/solarpunk_reference.jpg` ("This is the visual language I want from buildings. Clean,
solarpunk, integrated foliage. Curved shapes", `docs/journal/buildings.html`), the Fair Weather reference pair above,
and the Landscape scene's building graphs.

- **White, curved, planted, blue glass, cyan only for transit; no pitched roofs** (2026-09-27). Live.
- **Grounded.** "I've seen quite a bit of floating buildings" (2026-10-02, `gn-foundations-grounded`). Live. And
  (2026-11-18, Model Review): "the building doesn't sit flush on the ground with a foundation that makes the building look
  like it's actually standing on the ground. Also doors and window aren't flush with the building". Live: a stone base
  below the floor line, steps that reach falling ground, doors set into their walls (`ada3d-building-kits-plan.md`,
  "Majeric's review").
- **Whiter buildings** (2026-09-29, `1c`). Live.
- **What a building is made of** is an open question (CLAUDE.md). Its "see the roof below" points at nothing.
- **Solarpunk revision** (2026-11-21, Majeric: "identify which buildings do not fit the solar punk asthetic and mark them for
  upgrading and revision"). Every placed building judged against the references: `docs/solarpunk-building-review.md`, to-do
  `solarpunk-revision`. Live. Majeric's call the same day: **no pitched roofs at all**, the provinces' traditional forms
  included; their character carries in the rest of the form.

## Trains and stations

**Target:** the monorail (`docs/journal/monorail.html`); the walk-in train graph (Tools > Geometry Nodes > Create
Walk-in Train).

- **Viaducts, trestles and tunnels.** Majeric likes them (2026-10-25, `world-plan.md` "How routing should work"). Live.
- **Glass tunnels under the sea.** Asked 2026-10-22 and again 2026-10-30 (`rail-undersea-glass-tunnels`). Live, not built.
- **Real junctions.** "it splits at right angles and obviously trains can't make those kinds of turns" (2026-10-30). Live.
- **Holes where track meets land; an articulated train** (2026-10-25, `rail-holes-and-articulated-train`). Live.
- **The train doesn't pass through things; no unusually tall trestles** (2026-10-24, 10-30). Live.
- **Double track and signalling.** Majeric raised trains meeting on one line (2026-10-25,
  `rail-signalling-double-track`); confirmed 2026-11-03. Live; `world-plan.md` doesn't model it yet.
- **Trains are the player's.** Started and stopped by the player, no timetable (2026-10-22). Live.

## Ship and shuttle

**Target:** the Geometry Nodes graph ship is the one we build on (Majeric, 2026-11-03):
`Assets/Scripts/Game/GeometryNodes/Ship/ShipGraph.cs`, built by Tools > Ship > Build Geometry Nodes ship prefab. The
Blender model (`Assets/Graphics/Models/Ship/Ship.fbx`, Lague's ship, and the `ship-model` skill) is the older source.
The shuttle: `Assets/Prefabs/Shuttle.prefab`, built from a solarpunk picture of Majeric's, `docs/visual-targets/shuttle-reference.webp` (given 2026-10-05)
(`docs/journal/shuttle.html`).

- **Cramped for four.** "The ship should feel cramped with 4 players"; iris door, tucked gangplank, a cats' shelf in
  place of the big pipe (2026-09-28, `design-ship-stations`). Live.
- **Floodlights.** "I feel like we've lost the lights" (2026-10-07); at night "forward and down so I can see the
  ground" (2026-10-30). Live.
- **Fix what looks wrong.** The shuttle's stairs "look awful" (2026-10-06, `shuttle-airstair`); "the canopy on the
  shuttle needs to be fixed" (2026-10-30, `bug-shuttle-canopy`). Live.
- **The small shuttle built the large shuttle's way, at its own size.** "Create a version of the smaller shuttle that
  looks more like the larger shuttle by using some of the same geometry strategies ... I want it to remain the same
  size and scale as the smaller 1 man ship" (2026-11-30; its faults were back faces, a canopy through the cockpit and
  gaps at the seams). Built in Ada3D as the large one is (Majeric chose Ada3D over new Unity nodes):
  `Assets/Ada3D/Small Shuttle.ada3d` from `tools/small-shuttle-ada3d.py`, baked by Tools > Small Shuttle
  (`small-shuttle-lofted`). Live, awaiting Majeric's look.

**Detail:** the `ship-model` skill, `docs/journal/ship.html`, `docs/journal/shuttle.html`.

## Lighting and night

- **Only real light.** "the authentic lighting is what makes the simulation interesting". Live.
- **Night in three tiers.** Real lamps near, emissive further out, a city-lights map seen from orbit (2026-10-22,
  `docs/world-builder.html`). The city lights from orbit confirmed 2026-11-03. Live.
- **Moons and Ember light the night.** "moons reflect sunlight onto the planet, sometimes at night, and Ember should
  cast some light" (2026-10-31, `test-second-light`). Live.
- **Stars in daytime** aren't necessarily a bug (2026-10-30). Open.

**Detail:** the `real-lighting` skill.

## HUD and UI

**Target:** `docs/hud-ux.html` and the HUD as it stands. "The HUD is fucking amazing" (2026-10-07).

- **Clutter, not the look, was the problem.** Show by context, each number once (the `hud-ui` skill). Live.
- **Cyan on a dark translucent panel, amber for attention.** Live.
- **A holographic frontend** (2026-10-03, `45`). Live.

## Planets, sky and space

- **A caricature, not a model.** Exaggerated scale and colour welcome. Jupiter is stacked scattering-haze cloud layers
  over a murky core, "what I envisioned" (2026-09-25). Live.
- **The belt shows the solar plane.** "the belt is cool; the band gives a sense of the solar plane" (2026-09-29). Live.
- **Gas giants not washed out** (2026-10-07). Careful: the Layered Gas Giant Design tool brings the white back
  (`layered-gas-giant-design-stale`).
- **Planets feel too close** without longer travel (2026-10-03, `solar-system-spacing`). Live, idle.
- **Flares on the sun and Ember** (2026-10-07, `stars-solar-flares`). Live, idle.

- **The wormhole: Interstellar's lensing sphere, orbiting Ember** (Majeric, 2026-12-01: "Create a wormhole portal that
  orbits ember"; chose the lensing sphere, a look only first, and a close orbit, 200 km over Ember). The game plan's
  way out ("the strange, spherical passage of *Interstellar*", not chartable with the telescope). Built as
  `Game/Wormhole/Wormhole.cs` and `Resources/Wormhole`: the sky bent round a 1 km throat out to 4 km, another sky
  through it, no light of its own; a 96 min orbit. Live, awaiting the look. Open: what flying in does, and where to.

**Detail:** the journal's sun, galaxy, clouds, aurora and gas-giant articles; the `solar-system-facts` skill.

## Dreamcatcher (Sleeping Giant's station)

**Target:** Majeric's request (2026-11-30): "an enclosed space station that I can explore that floats in the upper
atmosphere of Sleeping Giant. I should be able to dock with it the same way that I dock with the space elevator ...
multiple rooms with balloon like structures to keep it aloft and ... at least one observatory room with glass walls
that you can look out over the atmosphere. I want to be able to see the visible layers. Make it look cool and
interesting to explore." Built as Dreamcatcher (`Game/Dreamcatcher`, `dreamcatcher-station`); edit-mode pictures with
`DreamcatcherPictures.Take`.

- **In a clear gap between the cloud layers** (Majeric, 2026-12-01: "Change the radius of the ocean but leave the two gas decks the same thickness to provide the gap"): the ocean and the lower layer moved down 0.04 R (ocean 0.76 R, lower layer 0.76 to 0.86, upper unchanged at 0.9 to 1.0), and the station sits at 0.88 R, 600 m under the upper layer and 600 m over the lower. Live, awaiting the look.
- **Two levels:** "an upper layer that's the solarpunk style housing and then a lower layer that's industrial." Live.
- **Flood lights that show the atmosphere at night; it starts on the daylight side** (2026-11-30). Live.
- **Docking hold made general:** "hold the pull if you apply it as a general solution for other situations." Live.

## The Ark (abandoned world-ship)

**Target:** Majeric's request (2026-12-01): "Create an abandoned 'arc' ship that is in its own orbit past Humble abode ...
It should be explorable." Majeric's answers: about 600 m long, a long spine of modules (not a drum), gravity from a ring
of pods on spokes spinning round the spine (Interstellar's Endurance, scaled up), every pod explorable, orbit 2,400 km
from the sun. Built as `Game/Ark`; edit-mode pictures with `ArkPictures.Take`.

- **A body of its own on its orbit,** 25 degrees ahead of Humble Abode at the start, the spine along its way; docks at
  the bow. Live, awaiting the look.
- **Float in the spine, walk in the ring:** six pods 80 m out, 10 m/s² at 3.4 turns a minute; the turning air lets you
  settle down a spoke. Live, awaiting the look.
- **Four rings turning in turn** (Majeric, 2026-12-02: "create 3 more rings on the ark that alternate their spin"): at
  180, 150, 120 and 90 m along the spine, each the other way from the one before; each has one pod of every kind. Live,
  awaiting the look.
- **Ladders up the spokes, into the pods** (Majeric, 2026-12-02: "make the ladders climable and they should extend into
  the ring itself"): climbed like the ship's, from the pod's floor to the hub. Live, awaiting the look.
- **The Ark's target is its dock** (Majeric, 2026-12-02): the body itself is no longer a target. Live, awaiting the look.
- **Pods:** the garden under glass (the hero, an old tree by the windows), sleepers' hall, commons, cabins, infirmary,
  seed vault; tidy and empty. Live, awaiting the look.

## Characters and cats

**Target:** `Assets/Graphics/Models/Spacesuit (Humanoid).prefab` (Quaternius); `docs/journal/cats.html`.

- **Cats with the grass's dappling.** "I want that same thing for the cats" (2026-09-29, `design-animals`). Live.
- **Petting cats** "is a necessary game mechanic" (2026-09-29). Live.
- **No animals or robots in the fields, for now** (2026-10-31). Live.

## Set aside by Majeric

| What | When | Majeric's words or reason |
|---|---|---|
| Fair Weather's white terraced towers, needle and domes, its skywalks and cyan railings | 2026-11-03 | "Set them aside" |
| Sky trams inside settlements | 2026-11-03 | Not picked when cycle lanes and canals were kept |
| The "rewilded, the people left" premise for Humble Abode | 2026-10-22 | "Let go of the wild concept" |
| TownGrammar towns, the old land use, wild scatter and streamers | 2026-10-22, 10-26 | Clean slate: "I don't want to see them again" |
| Settlement terraces in the layout bake | 2026-10-26 | "can we revert the terracing for now?... Leave the river and train track shaping" |
| Land terraces: settlement benches, farm terraces, a Terraces land use (paddy and tea terraces stay, Majeric 2026-11-04) | 2026-11-04 | "No land terraces. I don't know where we got that idea but initial plans looked aweful." Amended 2026-11-11: "Can we amend the no terraces rule to be 'minimize the use of terraces'." So no longer forbidden, only kept to the least: a smooth slope carrying a built stepped feature (stairs, stepped stone courses) comes first ("Instead of stepped terrain. Can you create a sloped terrain that has a stepped feature? Like stairs?") |
| A hero item in every cell | 2026-10-31 | "They all don't have to have hero items. Only some" |
| Modern town buildings | 2026-11-02 | "Can you remove those modern buildings please" |
| Separate builders for the ring | 2026-11-01 | Same builder and streamers as Humble Abode |
| A new, tectonic planet shape | 2026-10-25 | "I think I want to stick to the original" |
| Painting paths into the ground | 2026-10-27 | "Painting is avoiding the problem" |
| Traces of people and "more life" on the ring | 2026-10-03 | Retired in the To-do window (`1f`) |
| The astronaut from Geometry Nodes rigid parts | 2026-10-03 | Retired (`geonodes-astronaut`) |
| A gas envelope or painted textures for Jupiter | 2026-09-25 | Layers are "what I envisioned" |
| AI-generated models (the Meshy astronaut) | 2026-09-26 | Static art from CC0 packs |
| OpenGameArt packs too realistic or cartoony | 2026-09-29 | "too realistic or too cartoony" |
| The built-in render pipeline | 2026-11-01 | "DO the URP conversion" |

## Possibly dropped, to confirm with Majeric

None open. Items found on 2026-11-03 were all answered by Majeric the same day and moved into the areas above.
