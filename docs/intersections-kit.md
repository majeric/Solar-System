# Intersections: the kit (final, for approval)

**Status: proposed, awaiting Majeric's approval. Nothing here is built.** The enumeration and Majeric's decisions are in
`docs/intersections.md`; this is the kit that answers them, worked out by five solver agents by family, merged by a
reconciler and attacked by a critic (their working files are in `Snapshots/intersections/`, out of git).

Reconciler's second pass, 2026-11-11. Built from the five family files, the first consolidation (`consolidated.md`), the
critic's report (`critique.md`) and every line of "Decided by Majeric" in `docs/intersections.md`. Nothing here is built.
Index entries: `docs/world-plan.md` "Paths and where they meet", "Curves and crossings", "Where railways cross rivers",
"How trains split and merge".

**Words.** **G** = the ground where a structure stands (for a river, its bank top; in a town, the Stone Edge's coping).
**Bed** = G - 2.0. **Water** = G - 0.8 (what the ground edits build; the socket is made to agree). **H** = rail top over
G at the point in question, read from the fitted heights. **w** = the water's width. **Formation** = 9 m main, 6 m branch,
+ 4 m per extra track. **Gauge** = clear height over the track for anything above it: **5.8 m over the ballast** (5.5 m
over the rail top), clearing the contact wire at 5.2 m. Sizes in metres.

---

## 1. What each place will actually get

Every rule below can be counted from the baked plan (fitted rail heights, river widths, settlement cells, station and
turnout positions) before anything is modelled. "Lift allowed" means: the crossing lies outside every station's level
stretch (about 190 m each side of its centre) and every turnout's (`LevelPast`), plus the climb, lift / grade + the curve
window (120 m main, 160 m branch). Stations stay on the ground (decided), so near a station the lift is not allowed.

### 1a. Railway over a stream (R1, C7, X1)

| Test, in order | Variant |
|---|---|
| H at the crossing at least 6.0 | **Viaduct**: the stream and each way under their own spans |
| else rail can stand at bed + 4.5 (now, or lift allowed) | **Bank Face, Stream Arch** (segmental, springing at G) |
| else rail at least bed + 2.4 + span / 5 | **Bank Face, Low Arch** (springing lowered to water + 0.3) |
| else rail at least bed + 2.4 | **Rail Bridge, short span** (stone abutments, slab deck) |
| else | listed as unresolved (as `RiversUnresolved` today) |

Span = w + 1.2 in the country (a 0.6 m dry ledge each side), w in a town (the Stone Edge's walls carried through).

### 1b. A path along the water where the railway crosses it (C7, X1; R2 with a Land Span)

d = structure depth under the rail: 0.9 for an arch or slab, 1.2 for a girder deck.

| Test, in order | Variant |
|---|---|
| H at least 6.0 | walk passes between viaduct piers (nothing built) |
| H at least 2.7 + d | **Passage** (or **Land Span**) with the walk at G, headroom 2.7 |
| H over 0.9 and lift allowed | **line lifted** to G + 2.1 + d (G + 3.0 under an arch) and the walk lowered 0.3; headroom 2.4. This is the usual X1: the stream lift leaves H about 2.5, so the line rises about 0.5 m more |
| H over 0.9, no lift, H at least 2.4 + d - 0.3 | Passage with the walk lowered 0.3 |
| H at most 0.9, or none of the above | **Stone Steps** over the line, a path Level Crossing and wicket gates at the top |
| inside a turnout's keep-off | the walk turns to the nearest crossing by a T; else a **Walk Landing 12, River** |

(Majeric's rule: over about half a person's height the line and walk meet part way; under it, steps. The 0.9 m reading
and "walk lowered" are Claude's reading, to be confirmed: Q1.)

### 1c. Other ways under the railway (C3, C13, X9)

| Way | Passage at G if H at least | With a dip (never by water) if H at least | Otherwise |
|---|---|---|---|
| Woodland, park path | 3.6 | 2.6 (dip 1.0, 1 in 15) | Stone Steps over, or a path Level Crossing if H at most 0.5 |
| Edge path (cycled) | 3.9 | 2.9 | as above |
| Lane, street | 4.9 | 3.4 (dip 1.5, 1 in 12) | Level Crossing if H at most 1.0; else ramp up to 3 m and cross; else Turning Head 20 each side |

H at least 6.0: between piers, nothing built.

### 1d. Ways over the railway (C1, C2, C13)

D = way's ground over the rail top. Deck at rail + 6.4 (gauge 5.5 + 0.9 deck).

| Test, in order | Variant |
|---|---|
| D within 1.0 (lane, street) or 0.5 (path), skew at most 45, outside every keep-off, 30 m from a structure's end | **Level Crossing** (gates in the fence) |
| D at least 6.4 | **Way Bridge** over the cutting, flush |
| D 2.5 to 6.4, and the edge has room for ramps of 12 x (6.4 - D) + 10 each side | Way Bridge on approach banks |
| a path that can't cross on the level | **Rail Footbridge** |
| a lane on flat ground that can't cross on the level | over on approach banks (about 80 m each side) **only if it joins settlements** and the edge has room; otherwise a **Turning Head 20** (gated where farmed) (decided) |
| a town way on a cell edge | cut, then a designed end, then the junction tile loses that arm (only a planned city's ways can be steered) |

### 1e. Ways over water (C5, C6, C11)

| Way | Stream (w to 5 m) | River |
|---|---|---|
| Lane | Ford | Way Bridge, stone arches (skew within 20 degrees, else a designed end each side) |
| Street, edge path | Way Bridge, one stone arch | Way Bridge, stone arches (skew within 53 degrees in town) |
| Park path | Way Bridge, arch at path width | Way Bridge at path width |
| Woodland path | Way Bridge, timber deck | as street |
| Country footpath | Way Bridge, clapper | as street |
| River walk at a tributary | joins the tributary's own walk at a T, which crosses on a path-width Way Bridge outside the Confluence Point's footprint (needs a new hook: a walk may ask to cross a tributary) | - |
| River walk at a street's bridge | **joins the street at a T and crosses on the level** (decided) | same |

### 1f. Railway's own places together (R10, X2, X8, side-by-side portals)

| Test | Variant |
|---|---|
| Two tunnels end to end, open gap under 120 m | **one tunnel**: Covered Way over the gap (decided) |
| gap 120 to 200 m | **Twin Portal Cut** |
| two lines entering bores with centres at most 6 m apart at the face | **Portal, Double**: one opening, one bore, both tracks |
| centres 6 to 20 m apart | **Portal, Twin**: two openings in one wall, one coping |
| over 20 m | two portals of one style |
| two lines over one stream, centres under 20 m | one bank, one barrel (Bank Face for N tracks); 20 to 40 m two faces aligned; over 40 m separate |
| a turnout and any structure, portal or crossing | the turnout's keep-off (section 3, Turnout Bed): the turnout slides; a portal moves out (bore shortened, `TurnoutRoom`) |

### 1g. Ends, junctions, edges

| Place | Variant |
|---|---|
| A way's end within 15 m of a river's or lake's claim | Walk Landing 12, River (path) or Turning Head 20, River (lane), outside the claim + 1 m |
| ground falls 4 m within 30 m beyond the end | Walk Landing 12, View |
| beside a farmed cell | Turning Head 20, gated |
| anything else | Turning Head 20 (lane, street) or Walk Landing 12, Plain (path): **no seat, no tree** (seats only at destinations) |
| a stretch under 30 m (lane) or 15 m (town) ending at a plain end | removed back to its junction (decided), run **last**, after every carry-on piece was tried, with the count of ways lost shown first |
| a junction whose ground passes `LevelOf` | Join tile; else on a plane within 1 in 8 (town) or 1 in 12 (lane): Sloped plate; else patch |
| two junction nodes 4 to 16 m apart on one way | Long Junction 20xL |
| lane meets street | Threshold 20 (decided) |

---

## 2. What the decisions and the critic changed

| Source | Change in this version |
|---|---|
| Viaduct from 6 m (decided) | Every bank piece lives under 6 m, so the tallest headwall is about 3.3 m: no tall wall exists to rebuild. Lowering `ViaductFrom` re-routes the railway: its own commit and a fresh Humble Abode baseline |
| Line lifted to 4.5 m over the bed, segmental arch (decided) | No box culvert, no Stream Slab. One Stream Arch; a Low Arch and a short Rail Bridge span only where a station or turnout holds the line down |
| Bridges in the province's stone (decided) | Way Bridge's white spandrels, white girders and white tied arch go. Stone arches to 14 m spans; longer spans stone piers and abutments, the deck faced in stone. Style C (tied arch) dropped |
| The 0.9 m rule at a walk (decided) | Section 1b |
| Walk joins a street's bridge at a T (decided) | Land Spans only under rail bridges; Bridge Steps dropped |
| Lanes over on banks only if joining settlements; fence and hedge on all open line; Threshold; stubs removed (decided) | Sections 1d, 1g; Lineside Fence one kind everywhere (the town wall variant goes) |
| Stations to be redesigned; no station at the elevator (decided) | Station is a piece to design; only what the kit needs from it is kept (section 3). Station Quay and Station Approach fold into that design. 86 stations, not 87 |
| Accents match their surroundings (decided) | Verges, kerbs, tile plates' edges, ground patches, splays and posts take the surrounding ground's texture and colouring: no stone kerb band on landings, no contrasting band on the Threshold. Structures (walls, arches, piers) stay the province's stone |
| Critic 1, most places take the fallback | Section 1 written as counting rules; the usual X1 is the lifted variant, not a fallback |
| Critic 2, chosen after Align | Rule 2 and 4: rail and water pieces are picked from the fitted line, floors fed back through `RiverCrossing.Floors`, one refit |
| Critic 3, 4 | decided (above) |
| Critic 5, the bank's ground wins | Rule 3: the piece draws only what stands under or in front of the bank; headwalls 2 m thick to hide the height field's step; the stream and walk floors in a barrel are the piece's own geometry |
| Critic 6, stations raised | Stations stay on the ground, so near them the lift is not allowed and the walks take steps (counted in 1b) |
| Critic 7, the walk on the stone edge | X1 resized (section 3, Bank Face) |
| Critic 8 | decided (stone) |
| Critic 9, one gauge | 5.8 m over the ballast for overbridges, footbridges, flyovers and portals; catenary masts kept 10 m off faces, crossings, bridges and portals; the wire carried through bores at the gauge |
| Critic 10, side-by-side portals | Portal Double and Twin (1f) |
| Critic, smaller | dips at water 0.3 m at most; the turnout keep-off from the code's `TurnoutLength(R)`; "ask the railway to cross squarer" and "straight 20 m over a culvert" dropped (no hook; skew priced at route stage, 0 to 45 degrees in 15 degree steps); Water Gate, Circus 40, Cliff Fall, relay cabin dropped; seats only at destinations; one boundary beside the railway |

---

## 3. The kit (40 pieces; 8 exist)

Owner places it; the intersection generator decides every meeting. Materials by role everywhere: the province's stone for
anything holding back earth or water and every bridge, its coping a shade lighter; each line's own surface through and
over it; timber for jetties, boardwalks, woodland decks, gates and the fence; the railway's own for rails, panels and
railings (cyan only there); accents in the surrounding ground's colour; real lamps only.

### A. Water (owner: water)

| # | Piece | Variants | Sizes | Rows |
|---|---|---|---|---|
| 1 | **Grass Bank** (profile) | - | 1 in 2, 4 m across, 0.5 m stone toe | country W, R1-R4, C5, C6 |
| 2 | **Stone Edge** (profile) | Walk Edge (town, decided); Revetment (rail or lane beside water, 1-4 m); Tiered (tiers of 1.6 m at most, planted ledge) | vertical face, 0.4 m coping 0.8 m over the water, 0.6 m across; walk 2.5 m on top, no verge, 1 m planted strip behind | town W, R4, C9, X1, X3, X4, X6 |
| 3 | **Shore Edge** (profile) | Open, Marsh, Wooded, Beach, Cliff Top, Town Front (= Stone Edge, 4 m promenade at a lake, 6 m at the sea) | bands 3 / 10 / 6 / 15 / 8 / 8-12 m | W5, W6, C12 |
| 4 | **Confluence Point** | Country; Town (stone prow, Water Steps at the tip, a small terrace: a hero only where chosen, Q4) | water one surface; footprint 3w(main) below, 2w above, max(2w, 10 m) up the tributary | W1, C11, X4 |
| 5 | **Riffle Step** | Riffle (0.3-1.5 m), Cascade (to 4 m), Waterfall graph (over 4 m; at a cliff, in a 1.5w notch) | set stones | W1-W4 |
| 6 | **Spring Head** | Boulder, Woodland (6 m clearing), Town Basin and Spout (decided) | pool 2-4 m; 8 m (12 m town) | W4 |
| 7 | **Lake Inlet** | Country fan; Town (Stone Edge returns, a path Way Bridge at the neck) | last 25 m widened to 1.5w | W2 |
| 8 | **Lake Sill** (decided) | stepping stones; town timber deck on stone piers; over 12 m: no stones, the path on a Way Bridge below | crest at the lake's surface, 1.2 m thick | W2, C9 |
| 9 | **Sea Mouth** | Beach; Harbour (two Stone Edge piers, Water Steps) | 30 m up the river | W3 |

### B. Railway (owner: railway)

| # | Piece | Variants | Sizes | Rows |
|---|---|---|---|---|
| 10 | **Bank Face** | 1, 2, N tracks; skewed face 0/15/30/45 degrees | a stone headwall at each **toe**, 2 m thick, all openings in it, one coping line (tallest crown + 0.6 ring + 0.3 coping), crowns may differ; short wings at the outer ends only (3 m, 30 degrees, tops falling 1 in 2); the bank's turf above; barrel = formation + 4 x (H - headwall top over G) | R1, C3, C7, C13, X1, X2, X5, X9 |
| 11 | **Stream Arch** (opening) | Standard (springing at G); Low (springing at water + 0.3) | span as 1a, segmental, rise span/5, a 0.6 m stone ring on the face, flat barrel at the crown; pitching apron 3 m out; the stream's bed and water in the barrel are the piece's own | R1, X1, X2 |
| 12 | **Passage** (opening) | by way, below | clear width = way + 0.5 m each side; headroom 2.7 (paths), 3.0 (edge path), 4.0 (lane, street), 2.4 in the lifted variant; floor in the way's own surface, the piece's own geometry; wall lamps (pairs every 8 m at 2.2 m) always in town, in the country if longer than 6 x its height | C3, C7, C13, X1, X5, X9 |
| 13 | **Viaduct** | Stone Arch (spans to 14 m); stone piers with a deck (to 30 m) | from 6 m (decided); one span over the water, a span framing each way; piers 1 m off the channel, 1.5 m off each way's edge (`RailPierSpots`) | R1, R2, R5, C3, X1, X5 |
| 14 | **Rail Bridge** | short span (stone abutments, slab deck); girder deck on stone abutments; Flyover (R8, rail to rail: gauge + 1.5) | skew to 45 degrees | R1 fallback, R2, R8 |
| 15 | **Land Span** (modifier of 13, 14) | stone land arch; set-back abutment | span = way + 1 m each side; headroom as Passage | R2, C7, X5 |
| 16 | **Stream Trough** (exists) | with a railed walkway | stone; streams to 5 m | R3 |
| 17 | **Portal** (exists) | Hill, Shore, Town (a Covered Way's end, roof a planted terrace ways may cross); **Single, Double** (two tracks, one bore), **Twin** (two openings in one wall); a crossable cover (1.1 m parapet, way 3 m behind the face) | opening 4.8 m + 4 m per extra track, crown at the gauge; wall 8 m high, half width 7.5 m + 2 m per extra track; stone arch ring, turf over | R9, R10, C4, X8 |
| 18 | **Covered Way** | 1, 2, N tracks; a stream in a trough on its roof | bore lining carried through; under 7 m of cover the roof is the surface | R3, R9, X8 |
| 19 | **Twin Portal Cut** | - | one retained cutting, matching portals, one coping | X8 |
| 20 | **Causeway** | - | bank faced in pitching, a 10 m stone flood arch every 300 m and at each river line; deeper than 6 m or over 2 km: Viaduct | R5 |
| 21 | **Turnout Bed** | single, Ladder (40 m pitch), Throat, Junction (+120 m open) | widened ballast; one **keep-off** claim others see: 10 m before the toe to `TurnoutLength(R)` past it (67.5 m at R 190, 84.9 m at R 300), + 20 m to any structure's or crossing's ground, + `PortalReach` to a portal. Level crossings stand outside it | R6, R7, R10, C1, C13, X2, X7 |
| 22 | **Station** (to be designed: stepped outer edges, ramps that never hang off a slope, an integrated landing pad, on the ground where possible) | through, terminus | what the kit needs from it: its footprint and level stretch as a claim; a forecourt socket on the town side (way arrivals, the pad's apron); its ramp feet as gaps in edge furniture; a Passage or Rail Footbridge place at a platform end; no crossing of water on the platform, ramps or 1.5 turnouts; its back may stand on a Stone Edge | R11, X6, X9, X10, J5 |

### C. Ways crossing (owner: the way's generator, at the sockets it is given)

| # | Piece | Variants | Sizes | Rows |
|---|---|---|---|---|
| 23 | **Level Crossing** (exists) | lane, street, path arms; 1 or 2 tracks; skew to 45 | panels per track; Field Gate (lane) or Path Gate wicket (path) pair in the fence; 15 m straight each side | C1, C13, X7, J9 |
| 24 | **Stone Steps** | Water Steps (to a landing 0.2 m over the water); Bank Steps (over the line, gates at the top) | rise 0.15, tread 0.4 | W1-W6, C1, C3, C7, C12 |
| 25 | **Rail Footbridge** | - | stone stair towers, deck soffit at the gauge | C1, C2, C13 |
| 26 | **Ford** (exists) | skew ford to 60 for lanes | 20 m tile | C5 |
| 27 | **Way Bridge** | stone arch (to 14 m spans, several for a river); stone piers with a deck (longer); path-only Clapper and Timber; over rail with approach banks | width = way + 0.6 m parapets; over rail, deck at rail + 6.4; straight 20 m (lane), 10 m (path) | C2, C4, C5, C6, C11, X4, X5, W2 |

### D. Ends and arrivals

| # | Piece | Variants | Sizes | Rows |
|---|---|---|---|---|
| 28 | **Turning Head 20** (exists) | plain; gated; River | 20 m octagon, socket side 4 | J4, J5, C2-C6, C13 |
| 29 | **Walk Landing 12** | Plain (no seat); River (low stone wall, timber rail, a seat; at a beach a step-down); View (parapet, a seat) | 12 m octagon in the path's own surface, edge in the ground's colour | J4, J5, J8, C5-C7, C11, C12, W5, W6 |
| 30 | **Slipway** | - | stone ramp 4 m, 1 in 8 | C12, W6 |
| 31 | **Jetty** (exists) | - | timber 2 m, 8-15 m out | C12, W3, W5, W6 |
| 32 | **Arrival Mouth** | square, pad apron (real lamp posts), landmark (steps to 1.5 m, else 1 in 12) | the way's last 6 m splayed 1 m each side, flush, two stone piers | J5 |
| 33 | **Threshold 20** (decided) | with an edge path branch | 20 m octagon, lane socket one end, street the other; the surfaces meet without a band; two planted stone piers | J3, J5, J11 |

### E. Junctions (owner: tile picker)

| # | Piece | Variants | Rows |
|---|---|---|---|
| 34 | **Join tiles** (exist) + **Sloped plate** mode | 20, 40 m; plane to 1 in 8 town, 1 in 12 lane | J1, J2, C10 |
| 35 | **Long Junction 20xL** | L = 20 + gap, nodes 4-16 m apart | J1, J6 |

### F. Boundaries (owner: landscape; the fence: railway)

| # | Piece | Variants | Rows |
|---|---|---|---|
| 36 | **Field Gate** | timber posts; stone piers in a wall | J5, J7, J11, C1 |
| 37 | **Path Gate** | gap (fields); wicket (in the railway's fence only) | J2, J7, C1, C3 |
| 38 | **Boundary End** | wall cheek and pier; hedge rounded end; fence straining post; at the bank top, 1 m back from a river's claim | J7, J8, J9, J10, X10 |
| 39 | **Boundary Corner** | corner, T and change of kind (wall over hedge over fence) butting with an End | J10 |
| 40 | **Lineside Fence** (decided) | timber post and rail 1.4 m with a hedge, along all open line, parapet on viaducts; it is the only boundary beside the railway (a lane lays no border on that side) | J9, C8 |

Rules that are not pieces: the stub rule, the rank fix (J2: river walk 1.5, town path 1, woodland path 0.5), the
`Separate` fix (J6), the gaps list (X10).

**X1, sized from the Stone Edge.** Along the railway: wing; Passage 3.5; pier 1.0 (the edge's 0.6 + 0.4); Stream Arch,
span w; pier 1.0; Passage 3.5; wing. Face between wings w + 10 (15 m on a 5 m stream). The walk's centre in its Passage
is w/2 + 2.75; on the edge outside it is w/2 + 1.85, so it eases out 0.9 m and runs straight for 10 m before each face.
Usual case (the lifted variant): rail at G + 3.0; Passage floors at G - 0.3 on 1 in 15 ramps (4.5 m), headroom 2.4;
Stream Arch crown about G + 1.0; coping about G + 3.0, so the face is about 3 m high and the barrel about 9 to 11 m.
Ground to reserve along the stream before town ways are laid: barrel + ramps + 10 m lead-ins, about 40 m; no junction
within 10 m of a face.

---

## 4. Every row covered

Tranche **1** fixes what Majeric has seen broken; **2** the most common; **3** the rest counted; **4** uncounted or rare.
Variants and fallbacks are the rules of section 1.

| Id | Pieces | Rule | Count | Tranche |
|---|---|---|---|---|
| X1 | Bank Face, Stream Arch, 2 Passages, Stone Edge | 1a, 1b | 3 | 1 |
| X2 | Turnout Bed keep-off; Bank Face for N tracks | 1f | snapshot YJFY; 3 turnouts moved | 1 |
| J4 | Turning Head 20, Walk Landing 12, stub rule | 1g | about 270 ends, 116 refused | 1 |
| R1 | Bank Face + Stream Arch; Viaduct; Rail Bridge short span | 1a | 31 | 1 |
| C7 | as X1; Land Span; Viaduct | 1b | 3 | 1 |
| R10 | Turnout Bed, Portal, Covered Way | 1f | 0, 6, 12, 3 pairs | 1 |
| C13 | Turnout Bed; Passage, Way Bridge, Rail Footbridge | 1c, 1d | 16 pairs | 1 |
| W1 | Confluence Point, Riffle Step | arriving over 112 degrees: point moved down 1w, else a training wall | 47 | 2 |
| W4 | Spring Head | over 1 in 3: a spout head, Cascade out | 45 | 2 |
| C11 | Way Bridge (path); Confluence Point | 1e | 18 pairs | 2 |
| C9 | Stone Edge Walk Edge; Marsh Boardwalk | a stretch it can't hold is walked round on a town way, Ts at both ends | 30.6 km | 2 |
| C5 | Ford, Way Bridge | 1e | 42 lane, part of 122 town | 2 |
| C2 | Way Bridge, Level Crossing | 1d | 47 lane | 2 |
| C3 | Passage; Viaduct span | 1c | 27 lane | 2 |
| C6 | Way Bridge | 1e | 10 lane, part of 122 town | 2 |
| R9 | Portal | restyled in stone, widths | 114 | 2 |
| X8 | Covered Way, Twin Portal Cut, Portal Double / Twin | 1f | 12 pairs (about 8 side by side, to confirm) | 2 |
| J1 | Join tiles, Sloped plate, Long Junction | 1g | 1,099 | 2 |
| J6 | Long Junction; `Separate` fix | 1g | 82 + about 160 | 2 |
| J7 | Field Gate, Path Gate, Boundary End | no room: Ends and no gate | 3,283 sides | 2 |
| R2 | Rail Bridge + Land Span; Viaduct | 1b; skew priced at route stage | 12 | 3 |
| R6, R7 | Turnout Bed | 1f | 27, 6 | 3 |
| R11, X6 | Station (to be designed), Stone Edge | water crossings kept off the platform, ramps and 1.5 turnouts | 86 | 3 |
| X9 | Station forecourt socket, Passage at the platform end | 1c | snapshot 7KAH | 3 |
| X10 | gaps list, Boundary End | the line's edge furniture ends 1 m before each ramp foot | snapshot HYRM | 3 |
| C1, X7 | Level Crossing, gates, Turnout Bed keep-off | 1d | 5 lane, part of 89 town; cell 8617 | 3 |
| C4 | Portal cover; Way Bridge over the cut, 15 m off a portal | over the bore: 3 m of ground over the crown | 9 pairs | 3 |
| C10, X3 | Join tile at the abutment's landward end | T at grade (decided) | common in river towns; cell 9581 | 3 |
| X4 | Confluence Point, Way Bridge (path), street bridge outside the point's footprint + 10 m | a street crossing the tributary within 20 m: no footbridge, Ts | cell 9581 | 3 |
| X5 | Land Span or lane Passage; paired Way Bridge 3 m clear, spans aligned; level crossing 30 m off | lane takes another edge first | cell 12790 | 3 |
| J2 | Join tiles, rank fix, Path Gate | - | within J1 | 3 |
| J3, J11 | Threshold 20 | type change moved up to 40 m to clear ground | 86 settlements | 3 |
| J5 | Arrival Mouth, Threshold 20, Field Gate, Station forecourt, Walk Landing 12 View | the place's end piece | not counted | 3 |
| J9 | Lineside Fence; field boundaries end against it | - | all open line | 3 |
| J10 | Boundary Corner | Ends | every corner | 3 |
| W2 | Lake Inlet, Lake Sill | lake let down: Riffle Step at the old shore | under 576 lakes | 3 |
| R3 | Stream Trough; nothing under a bore with 3 m of cover; else Covered Way | - | 0, 10 tunnels | 4 |
| R4 | Grass Bank clear (`RiverClearance` 7 m already); Stone Edge Revetment | - | not counted | 4 |
| R5 | Causeway, Viaduct, glass tunnel (live visual target) | by depth | not counted | 4 |
| R8 | Rail Bridge Flyover; a level diamond for branches at 30 degrees or squarer | - | 0 | 4 |
| C8 | Lineside Fence; the way's verge outside the margin and earthworks | lane takes another edge or ends | not counted | 4 |
| C12 | Slipway, Water Steps, Jetty, Walk Landing 12 River | cliff: Walk Landing 12 View | not counted | 4 |
| J8 | Boundary End at the bank top | the water is the boundary | not counted | 4 |
| W3 | Sea Mouth; Waterfall in a notch at a cliff | confluence within 25 m: one mouth | about 100 | 4 |
| W5, W6 | Shore Edge | too steep: stone toe or Cliff Top | every lake; 2,805 shore cells | 4 |

---

## 5. The sockets

| Socket | Today (`Socket.cs`) | Pieces assume | Must change |
|---|---|---|---|
| River (Stream to 5, River 5-12, Wide over 12) | one section: 10 m, banks 3, floor -2.2, water -1.2 | w as given; bed G - 2.0, water G - 0.8; Grass Bank (4 m) or Stone Edge (0.6 m); a regular reach max(2w, 10 m) on each arm of a piece | **width a parameter**; levels made to agree with the ground edits (first, before any bridge is built); a Stone Edge bank kind; the claim's 4 m and the socket's 3 m made one; in towns the claim shrinks to about w/2 + 4.1 |
| Railway | 8 m, one track | formation 9 / 6 m; banks 1 in 2, cuttings 1 in 1; gauge 5.8 over ballast; track centres 4 m | a **track count**; the 8 m and the claims' 9 / 6 made one; the bore's crown and `WallTop` raised to the gauge, or the wire lowered in bores (gap 3) |
| Lane, Street, Edge, Park, Town path | 4, 6, 4, 3, 2.5 m; verge 1 | Passage and Way Bridge widths from them | verges and kerbs drawn in the ground's colour (decided) |
| River walk | 2.5 m, verge 1 | laid on the Stone Edge at w/2 + 1.85 | **verge 0** (decided); offset from w/2 + 8.25 to the edge's top, with the plots' set-back (rebake of streets and plots) |
| Woodland path | 2 m, verge 2 | the ride ends at a face or a Path Gate | none |

---

## 6. The rules of composition

### Rule 1: merge, align or keep apart
A meeting's ground = its footprint + each line's straight approach (railway 20 m each side of a structure, 1.5 turnouts
past a turnout; street 3.5 m; lane 10 m; walk 10 m before a Bank Face, 5 m elsewhere; stream its regular reach).
**Merge** into one piece when grounds overlap or stand under 15 m apart in a town, 25 m in the country; **align** (same
stone, opening sizes, lined-up piers) to 40 m; **keep apart** always: a turnout's keep-off against any structure, crossing
or portal; a level crossing 30 m from a structure's end; a junction 10 m from a Bank Face; a bridge or rail crossing
outside any water piece's footprint and regular reach; viaduct piers 1 m off a channel and 1.5 m off a way; a portal
200 m from a junction; catenary masts 10 m off faces, crossings, bridges and portals; any crossing of water off a
station's platform, ramps and 1.5 turnouts. Tunnels, portals and two lines over a stream: 1f.

### Rule 2: precedence and order
1. Fixed: water and places. 2. The railway's coarse route, then `Align` and `FitHeights` (its own places as today:
turnouts sliding, portals asking). 3. **The intersection generator reads each fitted crossing of water** (place, skew, H),
picks the piece by section 1, and feeds back only what has a hook: a floor per crossing (`RiverCrossing.Floors`:
bed + 4.5 at a stream; G + 3.0 or the Land Span's floor at walks) and the crossing's kind; **one refit**; then each
piece is re-picked from the refitted H (an unmet floor drops to the next variant). Skew is priced at the route stage and
accepted to 45 degrees in 15 degree steps; there is no "cross squarer" request. 4. It reserves each piece's ground
(`MeetingGrounds.Reserve`). 5. Lanes, ground edits, streets and cell plans receive their sockets as given.
**Who gives way, cheapest first:** a walk eases; a walk lowers (0.3 m by water, 1.0 m elsewhere); a town way is cut
(steered only in a planned city); a lane takes another edge; a turnout slides; a portal moves; the line is lifted (where
allowed). Water never, except inside a piece's own footprint (up to 15 m each side, to meet the 45 degree limit). No one
stops dead: a way that can't arrive ends at a designed end short of the piece's ground.

### Rule 3: how pieces share
- **The bank's ground wins.** The piece draws only what stands under the ground or in front of it: the headwall at the
  toe (2 m thick, so the height field's slanted step at about 2 m triangles is hidden inside it), the barrel, and the
  stream's bed and water and each walk's floor inside it, all as the piece's own geometry. The channel's ground edit
  stops inside the headwall; the bank is never cut square (drop `WorldGroundEdits.Culverts`' square stop).
- One face per side, one coping line; one material family (above); one rhythm (openings sized as a set, piers equal);
  one owner (the intersection generator, plan to model, and the channel inside its footprint).

### Rule 4: telling the lines
A compound plan per place: pieces, pad, and for each line its sockets in order (position, direction, level or band,
width, socket kind, approach: straight before and after, greatest grade, angle in 45 degree steps). Told in order: water,
railway (floors and kind, through the refit above), lanes, streets, paths, walks; edge furniture last, receiving the
**gaps** (ramp feet, openings, gates, crossings, landings) and ending at each with a Boundary End. Reports: `Arrived`;
`ArrivedOff` (0.1 m level, 0.5 m sideways, 2 degrees); `Refused` with the reason and the nearest socket. Next variant on
refusal, two rounds at most, then the designed end, and the bake lists the place.

### Rule 5: compounds beyond X1 to X10
Family X's table stands, corrected: a lane along the bank at X1 takes a lane Passage (5.0 x 4.0); walks at a portal
pass its wing on a Stone Edge ledge or turn inland; a confluence under the railway is not allowed (cross outside its
footprint, else a Viaduct); a turnout over a walk is not allowed (it slides); a street bridge with a walk beside it: T at
grade; a lake outlet with a railway: Lake Sill, then X1 on the outlet outside the sill's footprint; a woodland ride at the
railway: as a lane, through a Path Gate in the fence; two walks meeting at a face: their T 10 m from it.

---

## 7. Gaps, rebakes and costs

**Gaps:** (1) a walk may not ask to cross a tributary today (`WorldStreets`, river walks never ask at a river): a new
hook, with a walk-kind bridge in `LayoutEdges`. (2) The farm's yard position, for its Field Gate (owner: farms). (3) The
bore's crown (5.2 m) against the gauge and the wire (owner: `WorldTunnels`, also to give the lining section for Covered
Ways and Double portals). (4) The 8 side-by-side portal pairs are the critic's inference: count them in
`MeetingsReport`. (5) X10's "guide rail" is read as edge furniture; HYRM was never opened. (6) Left-over strips between
claims and fields (critic 6.4) and steep-ground junctions (6.3): no piece yet (Q2, Q3).

**Rebakes, batched into one:** the bank's ground over barrels; floors and `OverCulvert` 4.5 with the second fit;
`ViaductFrom` 6 (re-routes: its own commit and a fresh Humble Abode baseline); the Stone Edge, the walk's offset and the
town river claim; new tiles (Long Junction, Threshold, Walk Landing, Sloped plate) as a pack version. Built at run time:
materials, gates, Ends, Corners, the fence.

**Before approval, cost against 60 fps:** the line pieces, not the compounds: the Shore Edge along 2,805 shore cells
and 576 lakes, the fence and hedge along all open line, and about 7,000 Boundary Ends and Corners. All near-only and
batched per area (as `LayoutWoods`). Lamps in passages counted against URP's light limit per area.

---

## 8. Open questions for Majeric

1. **The half-a-person rule, as read:** over 0.9 m the line is lifted to give 2.4 m of headroom with the walk lowered
   0.3 m (the most it can drop above the water); under 0.9 m, steps. Recommend confirming as written. Cost: about 0.5 m
   more lift per town crossing (about 17 m of grade each side plus the curve window).
2. **A viaduct through a town:** recommend streets and walks pass under spans set to the street grid, and the other
   arches stay open and planted (no shops built into them). Cost: piers placed against the grid; plots kept off the
   spans.
3. **Steep town junctions (about 220 refused for slope):** recommend a stair piece and a stepped junction for paths,
   with streets left as patches. Cost: two new tiles.
4. **Which confluences are heroes:** recommend only those in a settlement's core get the town prow and terrace; the
   rest a plain Stone Edge point. Cost: none; it keeps heroes rare.
5. **Left-over strips between claims and fields:** recommend they take the surrounding ground (mown, in its colour) and
   the hedge moves to the claim's edge. Cost: a ground rule, no new part.
