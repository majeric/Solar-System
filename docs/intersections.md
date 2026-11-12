# Intersections: every way two things meet, and the one piece built there

Majeric, 2026-11-11: "I need to creat a seperat generator that is responsable for intersections.. that will then inform
the path generators like rivers,paths, walks and train tracks how to populate them. I think This is the best solution."
And: "I can't tell you every permutation of crossing so I need to to enumerate them all and find solutions for each one
of them."

This is that enumeration. Each row is one kind of meeting and gets one designed piece, decided by one owner (the
intersection generator) before the lines are laid; the line generators then arrive at its sockets. The principle and the
count that measures today's mess are in `docs/world-plan.md`, "Meetings hold their ground". Status: **enumerated; the
proposed kit that answers every row is `docs/intersections-kit.md` (40 pieces, 8 existing), with the rule that picks
each place's variant; nothing is built or approved until Majeric says so.**

## What can meet

| Line or thing | Kinds | Fixed or movable when planning |
|---|---|---|
| Water line | stream (5 m or less), river (wider) | Fixed: its course follows the ground |
| Water body | lake, sea | Fixed |
| Railway | main line, branch; on the level, on a bank, in a cutting, on a viaduct, in a bore | Movable along its route; its height is fitted |
| Lane | country lane along a cell edge | Movable only by choosing another edge, or stopping |
| Town way | street, edge path, park path, terrace path | Movable within its settlement |
| Waterside way | river walk, boardwalk | Follows its water |
| Woodland way | path, ride | Movable within its wood |
| Boundary | hedge, wall, fence along a cell edge | Movable only by ending |
| Railway's own places | station, turnout, ladder, junction, tunnel portal | Movable along the line |
| Places | settlement edge, square, landing pad, the elevator's site, landmark, ancient site, farmyard | Fixed |
| The ring only | tram, cycle lane, skywalk | Kit only, not yet in one network |

## What changes the answer

Every row below is asked with these, and a solution says what it does for each:

- **Level:** how far one stands over the other (same level; a little, up to about 3 m; 3 to 15 m; more).
- **Angle:** square, skewed, nearly alongside.
- **Width:** of each (a stream or a river; one track or a ladder; a 2 m path or a 6 m street).
- **Setting:** town, country, wood, shore.
- **Room:** how near the next meeting is, and whether two near ones should be one piece.
- **No room:** what is built when the piece doesn't fit (the plan's rule: a dead end short of the obstacle, which must itself be a designed end, never a bare stub).

## Family 1: water meets water and land

| Id | What meets | Variants to solve | On Humble Abode now | Built today by |
|---|---|---|---|---|
| W1 | Stream or river joins another | by width of each, by angle | 47 confluences | `WorldCorridors` (node), `LayoutRivers` |
| W2 | River enters or leaves a lake | in, out, both ends of one lake | not counted | `LayoutRivers.MeetLakes` |
| W3 | River reaches the sea | beach, cliff, town quay | not counted | `LayoutRivers` |
| W4 | A river begins | spring in country, in a wood, in a town | 45 springs | `WorldCorridors` (node) |
| W5 | Lake shore meets land | open, wooded, town front | not counted | lakes, ground |
| W6 | Sea shore meets land | beach, cliff, town front | not counted | shore, ground |

## Family 2: the railway meets water, and itself

| Id | What meets | Variants to solve | On Humble Abode now | Built today by |
|---|---|---|---|---|
| R1 | Railway over a stream | bank 2 to 4 m, 4 to 15 m, over 15 m | 31 culverts (7 over 6 m tall) | plan types it (`RailAlignment.Typed`), builder re-finds it (`LayoutEdges.RiverCrossings`) |
| R2 | Railway over a river | low (under 15 m), high | 12 bridges | kit girder (`OnRailBridges`), viaduct deck |
| R3 | Railway under water's level | in a cutting (trough over it), in a bore | 0 troughs, 10 tunnels | `LayoutEdges.RiverCrossings`, `WorldTunnels` |
| R4 | Railway alongside water | river, lake shore, sea (causeway) | not counted | ground edits only |
| R5 | Railway crosses a lake or the sea | on a causeway, on a viaduct | not counted | viaduct deck |
| R6 | Line leaves a line | one turnout, a ladder, in a station's throat | 27 turnouts | `RailAlignment.MarkTurnouts`, `LayoutRailway` |
| R7 | Lines part in the country | junction on the level | 6 junctions | `RailAlignment` (node) |
| R8 | Line crosses a line | on the level, one over the other | 0 | none |
| R9 | Line goes underground | portal in a hillside, in a town, beside water | 114 portals | `WorldTunnels`, `LayoutEdges.Portal` |
| R10 | Two of the railway's own places close together | turnout by a river crossing, turnout by a portal, portal by a portal, portal by a river crossing | 0, 6, 12 and 3 pairs | nothing decides it |
| R11 | Railway reaches a station | through station, terminus, by water | 87 settlements' stations | `LayoutRailway` |

## Family 3: a way meets the railway or water

"Way" is asked for each of: lane, street, edge path, park path, river walk, woodland path. Where the answer is the same
for several, say so once.

| Id | What meets | Variants to solve | On Humble Abode now | Built today by |
|---|---|---|---|---|
| C1 | Way crosses the railway on the level | square, skewed; one track, a ladder | 5 lane, some of 89 town | `CellPackBaker.Crossings`, tiles, `LayoutEdges` |
| C2 | Way goes over the railway | line in a cutting | 47 lane | lane bridge |
| C3 | Way goes under the railway | line on a bank (an underpass), line on a viaduct (between piers) | 27 lane | underpass, nothing under a viaduct |
| C4 | Way passes over a bore, or by a portal | over the hill, across the cutting's mouth | 9 pairs with a portal | nothing decides it |
| C5 | Way crosses a stream | ford, stepping stones, culvert, footbridge | 42 lane fords, some of 122 town | ford tile, `LayoutEdges` |
| C6 | Way crosses a river | lane bridge, street bridge, footbridge | 10 lane bridges, some of 122 town | `LayoutEdges` bridges |
| C7 | Way meets the railway's crossing of water | the walk or way passes under the same bridge, over the bank, or turns away | 3 places | nothing: this is Majeric's screenshot of 2026-11-11 |
| C8 | Way runs alongside the railway | lane, street, path | not counted | nothing decides it |
| C9 | Way runs alongside water | river walk, boardwalk over wet ground, quay, lake path | 30.6 km of river walks | `WorldStreets.RiverWalks` |
| C10 | Waterside way meets a bridge of another way | walk under the street's bridge, steps up to it, a T on the bank | not counted | `WorldStreets.Cross` |
| C11 | Waterside way meets a confluence or a tributary | one footbridge, a turn inland | 18 pairs before today | nothing decides it |
| C12 | Way reaches a lake or the sea | jetty, slipway, beach end, quay | not counted | nothing |
| C13 | Way meets a turnout or a junction of the railway | keep off, or cross beyond it | 16 pairs before today | `MeetingGrounds` (refuses) |

## Family 4: ways meet ways, boundaries and places

| Id | What meets | Variants to solve | On Humble Abode now | Built today by |
|---|---|---|---|---|
| J1 | Two or more ways of one type meet | bend, T, Y, crossroads, five or more | 1,099 join tiles and patches | `TilePicker`, `Junctions` |
| J2 | Ways of different types meet | every pair of lane, street, edge path, park path, river walk, woodland path; which leads | within the above | tile takes the leading type's look |
| J3 | A way changes width or type along its length | lane becomes street at a town's edge | not counted | tile |
| J4 | A way ends | at nothing (dead end), at an obstacle it was refused, at a view | about 270 dead ends, 116 refused today | dead end tile, or a bare stub |
| J5 | A way arrives at a place | town gate, square, station forecourt, pad apron, farm gate, landmark, ancient site | not counted | arrivals planned, few built |
| J6 | Two junctions close together | merge, or keep apart | 82 merged | `WorldLanes.Merged`, `TilePicker.Separate` |
| J7 | A boundary meets a way | gate, stile, gap, the boundary turning along the way | 1,048 hedges, 1,745 walls, 490 fences | `LaneSides` |
| J8 | A boundary meets water | water gate, the boundary ending at the bank | not counted | nothing decides it |
| J9 | A boundary meets the railway | fence along the line, crossing gate | not counted | nothing decides it |
| J10 | Boundaries meet each other | corner, T, change of kind | not counted | simple corner |
| J11 | A settlement's edge meets the country | where streets become lanes, where plots meet fields | 87 settlements | `WorldStreets`, tiles |

## Compound places (three or more things)

The reviewer's family: each must come out as one piece, or as pieces whose sockets agree.

| Id | What meets | Seen |
|---|---|---|
| X1 | Railway over a stream in a town, river walks on both banks | Majeric's screenshot, 2026-11-11: "different colours and textures.. and a culvert that looks completely busted". **Majeric's solution, the model for the rest:** "this solution should be a clean culvert thatt directs the river... and two pathway tunnels under the bridge": one piece, the stream through a clean culvert and each bank's walk through its own tunnel in the same bank |
| X2 | Turnout beside a stream: two lines over one stream | Snapshot YJFY, cell 10335 |
| X3 | Street bridge over a river with walks on both banks | cell 9581 |
| X4 | Confluence in a town with walks and a bridge | cell 9581 |
| X5 | Railway, a lane and a river within one crossing's length | cell 12790 |
| X6 | Station beside a river | cell 7459 |
| X7 | A way's level crossing beside a turnout | cell 8617 |
| X8 | Two tunnels end to end with a short open cut | cells 4165, 11884, 18526 |
| X9 | A lane ending at a railway bank where a path ran up a hill into a station ramp | Snapshot 7KAH |
| X10 | A railway's guide rail through a station ramp | Snapshot HYRM |

## Decided by Majeric

- **Four choices, 2026-11-12** (asked with the question tool):
  - **Stations off the land: level first, arches where not.** The railway's level at a station is set to the land
    under the station's whole footprint, the line climbing steeper to reach it; only where the line can't reach the
    land does the station stand raised, on stone arches from the viaduct's kit, with no mound. (16 of 42 stood more
    than 3 m off the land; cell 7459 14.4 m up.)
  - **The stream arch's face stands at the track's shoulder** where the bank is under about 6 m: it rises straight to
    the track's edge with a stone parapet and no turf strip, reading as a small bridge. Taller banks keep a turf slope
    above a taller face.
  - **Twin portals reach up to 32 m apart** (it was 20 m): one wide stone face with two bores. The pairs further apart
    still need their own answer (a covered way).
  - **Terraces and mid-rises: fix the snapping** of their far level (each part snapped to a grid that divides its own
    storey), not the full model to 1 km that the sky towers got.
- **Every prop meets its ground by a strategy, 2026-11-12:** "all props need to be build with a strategy that connects
  them to the ground." "Most buildings can have a foundation base that intersects with the ground." To-do
  `props-connect-to-the-ground`; the inventory is `docs/props-ground-strategies.md`.
- **Fixed real cells are the test places, 2026-11-12** (chosen over a made-up test body, which would cost about a
  day): while a piece is being finished, nobody changes where stations stand (`WorldCorridorsBaker.StationSpot`) or
  rebakes from before "ground edits", so the railway stays put and the same crossings are judged each time. The
  stream arch's places: cells **6513** (line 5.4 m over the bed, two walks), **3005** (5.2 m) and **8457** (7.5 m, a
  tall bank). Look with `python tools/workshop-photos.py <out> crossing:<cell>:35:12`, about 90 s a look. The first
  two rebakes of 2026-11-12 moved the stations and the crossings with them, and fixes could not be told from the
  reshuffle.
- **Water, 2026-11-11** ("I'm fine with all 3 recommendations", on family 1's questions):
  - A town's water front is a **low stone edge** (about 0.8 m over the water, the walk on top), not planted terraces,
    which would take 6 to 8 m more ground each side.
  - A spring in a town is a **built basin and spout**, not a natural pool.
  - A lake's outlet is a **stone sill**, which is also where the shore path crosses.

- **The railway, 2026-11-11** (answers to family 2's questions):
  - The culvert's opening is a **stone arch**: a low stone headwall at the foot of the bank, the bank's grass slope
    above it.
  - "**Favour viaducts over banks.** Never put the viaducts's leg in the path intersecting path though." So a viaduct is
    the first choice wherever a bank would otherwise cross a valley, not only over 15 m, and no pier stands in a way
    that passes under it.
  - Two tunnels with under 120 m of open track between them are **joined into one** (was 60 m). "Tunnels and tunnel
    entrances should be flexible enough to house more than one track": a bore and its portal come in widths for one
    track and for more.
- **River walks, 2026-11-11:** no verge is drawn along a river walk ("the river walk borders look aweful").
- **Ways at the railway and at bridges, 2026-11-11** (answers to families 3, 4 and X):
  - A riverside walk at a railway too low for a path tunnel: "IF the threshold is over half the height of a person,
    then partially raise the railway *and* the walk a little. If the threshold less than half, create steps over the
    line." Read as: where the line stands more than about 0.9 m over the walk, the two meet part way (the line lifted
    some, the walk's level changed a little) so the walk passes under; where it stands less, the walk crosses over the
    line by steps. (Claude's reading of "threshold" and of which way the walk moves; to be confirmed with Majeric.)
  - A riverside walk at a street's bridge **joins the street at a T**, crosses it on the level and carries on.
  - A lane that can't have a level crossing on flat ground goes **over on approach banks only if it joins
    settlements**; any other ends in a designed turning place.
  - Every open stretch of railway has a **timber post-and-rail fence with a hedge**, with gates at crossings.
  - Where a lane's earth meets a town street's paving there is a **threshold piece** (20 m), which is also the town's
    gate, in place of a plain T.
  - **Short stubs are removed** (under 30 m for a lane, 15 m in a town: back to their junction), and every way that
    must still end gets a designed end. To be dry-run first, with the count of ways lost shown to Majeric before a bake.

- **After the reviewers, 2026-11-11** (answers to the critic's four questions, and what Majeric added):
  - A railway bank becomes a **viaduct from 6 m**.
  - At a stream the line is **lifted to about 4.5 m over the bed and the arch is a flatter (segmental) one**, so every
    culvert is an arch.
  - **Bridges are in the province's stone**, like the culverts, walls and tunnels beside them. White stays for
    buildings.
  - **Stations need a design:** "the ramps att the end often just hang off cliff etc...All external edges should be
    stepped. They can be raised if needed but favour stations that stay on the ground."
  - **Stations get integrated landing pads:** "redesign the stations so that they have integrated landing pads. I
    think that would be a good double use of them."
  - **The station comes off the space elevator:** "Remove the station off the Space elevator. Originally I wanted you
    to redesign the space elevator base so that it had integrated paths... but I'm kind of over it now." (The redesign of
    the elevator's base with integrated paths is set aside by Majeric.)
  - **Accents match their surroundings:** "accents on paths and intersections should really match the surrounding
    texture and colouring."

- **On the kit's five open questions, 2026-11-11:**
  - The half-a-person rule is **as read**: where the line stands more than about 0.9 m over the walk, the line is lifted
    part of the way and the walk lowered about 0.3 m, so the walk passes under with 2.4 m of headroom; under 0.9 m,
    steps over the line.
  - Under a viaduct in a town: **shops in the arches** (Majeric chose this over leaving them open and planted). Streets
    and walks still pass under spans set to the street grid, and no pier stands in a way.
  - A steep town junction gets **a stair piece and a stepped junction for paths**; streets on a slope stay patches.
  - The confluence's stone prow and terrace appear **only in a settlement's core**, so they stay rare.
  - A left-over strip between a claim and a field is **mown ground in the surrounding colour, with the hedge or wall
    moved to the claim's edge**.

- **Stepped means built steps on a slope, 2026-11-11:** "Instead of stepped terrain. Can you create a sloped terrain
  that has a stepped feature? Like stairs?" The ground round a station or a junction stays a smooth, graded slope, and the stepping is a built feature laid on it
  (flights of stairs, stepped stone courses, a stepped edge). Terraced ground is the last resort: the same day Majeric
  amended "No land terraces" to "minimize the use of terraces". This is what "All external edges should be stepped" means
  for stations, and it governs the stair piece for steep junctions too.

- **The station and the accents, 2026-11-11:**
  - The station is **Concept 2, the Pad Bridge** (`docs/station-concepts.md`): the landing pad on a round deck over the
    track at mid-platform, a glass drum hall under it, its stairs also the footbridge; the forecourt at the town's
    ground; every outer edge a stepped stone edge on a smooth graded slope.
  - Accents: **no verges are drawn** on paths or tiles; the ground's own texture runs up to the paving. A street's
    stone kerb stays.

## What a solution must say

For each row: when it applies (level, angle, width, setting); what is built, as one piece; its footprint; where each
line arrives (a socket: point, direction, level, width) and what the line must do to get there (how long an approach,
how straight, how level); what happens when it doesn't fit; what real railways, roads and games do; what the kit already
has; and how common it is, so the common ones are built first.
