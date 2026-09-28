# Walkways and buildings: audit and proposal

For discussion (to-do item "walkways and buildings integrating"). The user's direction so far: stairs and paths
should all join together seamlessly; paths on the ground should be built like the skywalks (a deck, without the
rails) rather than painted onto the terrain.

## What the generated ring does today (measured 2026-09-27)

| Problem | Count | Why |
|---|---|---|
| Stairs from a skywalk landing on grass, away from any path | 21 of 26 | Stairs are placed along the skywalk, not towards a path |
| Station ramps starting away from any path | 15 of 16 | The ramp's foot is placed by the ramp's length, not joined to anything |
| Piers of raised ways standing in a ground path | 37 of 529 | Piers are spaced evenly with no regard for what is below |
| Sharp corners in raised ways, where the swept deck folds over itself | 18 | The station bridges' 90-degree turns onto the deck, and a few link bends, are swept as mitres |
| Raised ways meeting at clashing heights | 33 places | Skywalk links, ramps and loops cross or join without a shared landing |
| Skywalk links ending short of, or inside, the building | 18 links | The link is aimed at a rectangle's edge; the buildings are round, tiered and turned |
| Ground paths | all | Painted onto the terrain: no edge, no thickness, junctions are just overlapping paint |

Plan-view clashes are rare (one ramp over a crescent, one path through a hut): the plots already keep clear of the
ways. The trouble is in how ways meet each other, the ground and the buildings.

## Proposal: one connected walkway network

1. **A graph, not a set of lines.** Every way (ground and raised) is an edge between nodes; the nodes are the
   junctions: crossings, T-junctions, the foot of each stair and ramp, each station landing, each building door.
   Junctions are generated, not coincidental: two ways that touch share a node.
2. **Ground paths as decks.** Per chunk, the union of all ground paths' footprints is built as one surface a hand's
   breadth above the terrain, following it, with a low rounded edge (the skywalks' deck, without the rails). Because
   it is a union, every junction and crossing is seamless by construction. The paint goes; the terrain keeps its
   grass.
3. **Every end joins something.** A stair's or ramp's foot is placed on a ground path, or a short path is generated
   from it to the nearest node. Piers are placed where nothing walks below (moved along, or doubled up to span a
   path).
4. **Raised junctions are landings.** Where raised ways meet, turn sharply (over 45 degrees) or change height, a
   round landing (a disc deck, in the station pads' language) takes the join, at one height, instead of mitred
   sweeps overlapping. Heights are resolved at the landing: a link climbs or falls to meet the skywalk there.
5. **Buildings have doors.** The grammar reports door slots on the real facade (the tier's actual curve at that
   height); skywalk links and ramps end exactly there, and the glass band gets a framed doorway. Ground doors face
   the nearest path, which gets a short spur to them.

## Choices to make

- **Path surface**: (a) terrain-draped union decks as above (recommended: seamless, and matches the skywalks); or
  (b) keep the paint and add kerbs and junction shapes (cheaper, still flat-looking).
- **Raised joins**: (a) round landings at every junction and sharp turn (recommended: in the station's language, and
  robust); or (b) filleted curves (smoother, but raised ways would need to bend more and can still clash in height).
- **Doors**: (a) framed door panels now, openings later when interiors come (recommended); or (b) real openings
  now.
- **Scope**: all ways at once (the node graph touches levels 3-5 and the structures' builder), or ground paths first
  and raised joins second.
