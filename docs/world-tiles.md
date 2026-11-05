# Join tiles: a plan

Majeric, 2026-10-30, on landscaping that doesn't line up: "What about a tiling system?" This is the plan for the
free-placed version. It isn't a grid: tiles go wherever the layout needs a join.

## The problem

Every junction, bridge and crossing is worked out from scratch at its site, so ground, way, patch and deck each
have to agree, thousands of times. Tests passed while the picture was wrong (29-30 October: bridges under water, skewed
crossings, sleepers through panels).

## The idea

Seams are right by construction, not negotiated. A small kit of tiles, each approved once, is the only way ways can
meet anything. It's how road-building games work: Cities: Skylines and Transport Fever keep road segments between
fixed node shapes; Townscaper and Dorfromantik match tile edges (Wave Function Collapse's sockets).

- **Socket:** one fixed cross-section: way width, verge widths, surface height, and how the ground meets it. A lane has
  one socket type, a town path another, a street another, the track its own.
- **Tile:** a footprint with its own ground patch, surface, verges and a socket on each open edge, made by a small named
  Geometry Nodes graph from shared parts.
- **Strip:** a way between two sockets, always the socket's exact cross-section.
- **Shape:** an octagon (Majeric, 2026-10-31), so a tile has up to 8 sockets, 45 degrees apart: right angles for T
  junctions and crossroads, 45 degrees for Y junctions. Each tile uses only the sides it needs, and turns to any angle in
  the world. Octagons don't cover a plane, and free-placed tiles don't need to: plain ground lies between them.

## How it runs

1. The plan is unchanged: rivers, routes, lanes, lakes, settlements, claims.
2. At each meeting point, a **picker** reads what arrives (ways, their kinds and angles, a river or rail) and chooses a
   tile, turning it to line up.
3. The last few metres of each way ease round to arrive square on its socket.
4. The tile's footprint is claimed (`ClaimRules`), and the ground under it is set to its patch, blending outward
   (replacing `WaySeats` there).
5. No tile fits (angle, room, another tile in the way): a **dead end** tile goes in, short of the obstacle.

Planning stays at plan time, so everything is baked and nothing is solved in play. Tiles draw as instanced parts per
area, so they stay cheap.

## The kit

| Group | Tiles |
|---|---|
| Ways | bend (15, 30, 45, 90 degrees), T, Y, crossroads, width change, dead end |
| Crossings | lane bridge (spans by river width), ford, footbridge, level crossing (square, small skew), road over rail, rail over road |
| Arrivals | town gate, pad apron, station forecourt, farm gate |
| Water | river into lake, river out of lake, confluence |
| Rail | tunnel portal (already one template), station throat, junction |

About 20 shapes, each with a few looks by climate and province.

## Steps (each ends with something Majeric can look at)

1. **Sockets and three tiles:** T junction, lane bridge, level crossing, and the strip that joins them. Laid out in a
   **test yard** (a flat stretch of world with every tile side by side, `TestSites.Place("tile-yard")`). Majeric approves
   the shapes.
2. **One region:** use the picker across one province, with today's joins elsewhere. Count how many joins it fits, how
   many ways end, and compare side by side with today.
3. **The rest of the kit,** a group at a time, each added to the yard.
4. **The whole planet,** then retire the code it replaces.
5. **Other kinds,** if they earn it: squares and small places in settlements.

## What it replaces, and what stays

- Replaces: `Junctions.Solve`'s patches, the separate crossing graphs, `WaySeats` at joins, and most of `WaySeamsTests`.
- Stays: cells, rivers, routes, lanes' routing, lakes, `ClaimRules`, tunnels, the frame budget, `Junctions.Merge`.

## Checks

Every tile gets a unit test (sockets on its edges, width, height, footprint). The picker gets world tests: every way
ends at a socket, every join is a tile or a dead end, sockets match to the millimetre. The test yard is the visual
reference: any change shows as a before and after, and agents can't call a tile done until they've looked at it.

## Risks

- **Bends into joins** may look stiff. Variety comes from mixing looks, and from easing over a longer stretch.
- **Steep ground:** tiles want a flat patch, so a slope needs a cut or bank round it, or the way ends.
- **Sphere curvature** is small at 40 m, so tiles stay flat. Bridges and long crossings already span it.
- **More dead ends:** about 270 today, possibly more. If lanes stop connecting places, loosen the kit, not the rule.
- **The world check** (to-do `a-world-check-for-the`) was retired on 2026-10-29, so the tiles are the only guard against
  dead ends and mismatched joins.

## Questions for Majeric

1. Is the first tile set right: T junction, lane bridge, level crossing?
2. Should tile sizes be fixed (say 20 and 40 m), or fitted to each join?
3. ~~Build this before or after the world check?~~ Moot: the world check was retired on 2026-10-29.
