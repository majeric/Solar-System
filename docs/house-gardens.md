# House yards: twenty types

Majeric, 2026-11-22: "would expect towns and villages would have little gardens associated with them. They might look
like tiny hobby farms. They might have a shed and a small turbine or something." Then: "Not every one. Some might just
have backyard lawns or little gardens." Then: "I want you to define 20 unique yard type with their own style and focus."

A yard is the plot behind a house in a village or town. Each house gets one type, chosen by weight from its
settlement's recipe and its climate. Every yard is enclosed, looked after, and clean and empty at the prop scale: the
structure of use (beds, sheds, frames, gates), never the litter of it. To-do: `house-gardens`. Visual target:
`docs/visual-targets.md`, Villages. Not built; which parts exist in the kits is not yet checked.

## Growing

| # | Yard | Focus | Style | Enclosure | Suits |
|---|---|---|---|---|---|
| 1 | Kitchen plot | Vegetables | Straight rows in raised beds, a small shed at the back | Low fence | Everywhere |
| 2 | Orchard yard | Fruit | Four or five fruit trees on a grid over mown grass | Hedge | Temperate |
| 3 | Berry garden | Soft fruit | Rows of bushes and canes under a light timber frame | Fence | Cool, wet |
| 4 | Vine strip | Grapes | Trellised rows running down the slope | Stone wall | Warm, dry |
| 5 | Herb garden | Herbs | Small geometric beds in gravel, close to the house | Low wall | Everywhere |
| 6 | Glasshouse yard | Tender crops | A small glasshouse and cold frames, a path between | Fence | Cold |
| 7 | Nursery yard | Young trees | Tight rows of saplings by size, a potting shed | Hedge | Near woods |

## Energy and water

| # | Yard | Focus | Style | Enclosure | Suits |
|---|---|---|---|---|---|
| 8 | Turbine yard | Wind | A small turbine on a mast, a battery shed, meadow grass | Fence | Open, windy |
| 9 | Solar yard | Sun | A solar canopy over a paved terrace | Wall | Warm, dry |
| 10 | Rain garden | Water kept | A planted basin and swale, a round cistern by the house | Hedge | Wet |
| 11 | Pond garden | Still water | A small pond with reeds, stepping stones, a willow | Hedge | Wet, low ground |

## Leisure

| # | Yard | Focus | Style | Enclosure | Suits |
|---|---|---|---|---|---|
| 12 | Backyard lawn | Open grass | Plain mown lawn, one tree | Hedge | Everywhere |
| 13 | Flower garden | Colour | Beds in bands of colour round a looping path | Hedge | Temperate |
| 14 | Courtyard | Shade and stone | Paved court, a single tree, a bench | High wall | Hot, towns |
| 15 | Pergola garden | A place to sit | A planted pergola over a seat, beds either side | Wall | Warm |
| 16 | Rock garden | Stone and dry plants | Boulders, gravel and sparse dry-climate planting | Low wall | Arid, alpine |

## Working and wild

| # | Yard | Focus | Style | Enclosure | Suits |
|---|---|---|---|---|---|
| 17 | Workshop yard | Making | A larger shed with a swept gravel yard and a gate to the lane | Wall | Towns |
| 18 | Bee garden | Pollinators | Hives on a stand, a strip of wildflowers, mown paths | Hedge | Temperate |
| 19 | Hen yard | Small livestock | A coop and a fenced run, grass | Fence | Villages |
| 20 | Woodland corner | Trees | Three or four trees with a clear understorey and a path through | Hedge | Cool, wet |

## Mixes to start from

- **Village:** mostly Growing and Working (kitchen plot, orchard, hen yard, bee garden, turbine yard), some lawns.
- **Town:** mostly Leisure (lawn, flower garden, courtyard, pergola), with kitchen plots and workshop yards.
- **By climate:** each type's "Suits" column narrows the list before the weights are drawn.

## Paths between the houses

Majeric, 2026-11-22: "They should have little paths between houses." A narrow footpath runs between neighbouring
houses, from the lane to the backs of the yards, and along the backs where two rows of yards meet, so the yards are
reached on foot and no house is closed in by its neighbours' enclosures. The yards' hedges, walls and fences line the
path on both sides, with a gate into each yard. These are paths in the one shared look (the paths' look, its
junctions and end caps), narrower than the lane; each asks the claims and records its own. Not built.

## Build plan (2026-11-22)

Majeric: "Once you finish planning it. Start working on it." What the code has to work with was read first:

- **Where it is planned:** as the game reads the cell, after `TownPlanner.Lane` has stood a village's houses
  (`Layout/HouseYards.cs`). Nothing is baked again: the plots (22 m fronts, 38 m deep) stay as `WorldStreets` cut them.
- **The definitions are data:** `YardBook.All`, one `YardRecipe` per type (its name, enclosure, weight in a village and
  in a town, and the warmth and wetness it suits). A house's yard is drawn by weight from those its climate suits.
- **A yard's ground:** from 19 m behind the lane (clear of the house and its fruit tree) to the plot's back, drawn in
  from a neighbour's side by the path between them.
- **Enclosures** are the farm's borders (`plan.farm.borders`, as the paddock's fence): hedge, wall or fence, with a
  gate's gap onto the path, or toward the house where there is no path.
- **Paths between houses** are `CellPath`s added at read time (the town path's gravel look, 1.5 m), from the lane to
  the yards' backs between two neighbouring house plots. They follow the ground as it lies: only baked ways are
  seated.
- **Plants in a plot:** the plot's claim keeps plants and trees off, so the yard sets the plots aside for its own
  asking, as `CityPlanner.InGarden` does.

**Stage 1, villages, from parts that exist (11 types):** kitchen plot, orchard yard, berry garden, herb garden,
nursery yard, turbine yard, backyard lawn, flower garden, rock garden, workshop yard, woodland corner.

**Waiting on a part (9 types):** vine strip (the Vineyard Row graph isn't wired to a feature), glasshouse yard (the
field glasshouse is 20 by 8 m and only scales whole), solar yard (a canopy), rain garden (a cistern), pond garden (a
pond and its ground), courtyard (paving), pergola garden (the pergola is a kit part, not a feature), bee garden
(hives), hen yard (a coop). They are defined in the book and left out of the draw until built.

**Known seams:**

- **The yards' ground, built 2026-11-22** (Majeric: "Can you make the ground sometimes textured differently?"): a yard's
  ground is a small field parcel, drawn by the ground as a field's rows are (`FarmPlan.TintAt`, `CropRows.hlsl`).
  Kitchen plots and herb beds have their crop's rows, with the plants standing on them; berry and nursery yards
  tilled soil; lawns, flower gardens and orchards mown lawn; rock gardens and workshop yards swept gravel; turbine
  yards and woodland corners the cell's own ground. Lawn and gravel are two new ground kinds in the shader's tables.
  The ground reads the cell on its own, so `FarmPlanner.Of` plans a village's cell again for it
  (`HouseYards.Ground`, about 5 ms a cell on the ground's worker). The ground's points are 2 m apart, so a bed's
  edge is soft.
- New sizes (a small turbine by scale, a shed at a size no farm uses) are built as the game runs until the next
  count and bake of variants.
- The recipe planners (`RecipeTowns`) have neither the village's lane nor the yards.
- Towns' garden houses (`TownPlanner.Structured`) are stage 2.

## Open

- Which types need a new part (hives, coop, cistern, pond, pergola, small turbine) and which the farm kit already has.
- Whether the hen yard stands empty, as everything else does at the prop scale.
