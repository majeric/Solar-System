---
name: code-built-geometry
description: Build meshes in code in Heliopause's style - the Kit and MeshKit helpers, vertex-coloured flat shading, one mesh per part and material, colliders as boxes rather than mesh pieces, lamps, and where built things are parented. Use when making structures, props, landmarks or ruins procedurally (the elevator, stations, towns, ladders).
---

# Geometry from code

Art from code is welcome (it isn't AI-generated). The house style is low poly, flat-shaded, vertex-coloured or in a
few shared materials: white structure, blue glass, cyan only for transit, lights and railings.

## Helpers

- `SpaceElevator.Kit`: boxes (`Box(centre, halfX, halfY, halfZ)`), frustums, rings, holed discs, rectangular tubes;
  `Part(name, kit, material, collide, parent)` turns a kit into a child mesh.
- `MeshKit` (Fair Weather): vertex-coloured meshes, used by the building grammar and structures, one mesh per chunk.
- `TownGrammar`: every Fair Weather building, in its own frame (x along the front, y towards it, z up), with footprint
  shapes (rounded rectangles, circles, superellipses, capsules).

## Rules

- **One mesh per part and material,** merged; never thousands of GameObjects.
- **Closed and manifold** (CLAUDE.md, Majeric 2026-11-06): every solid part has no open edges, flipped faces or
  self-crossing faces, and parts that meet share edges instead of overlapping; check with `tools/manifold-report.py`
  before committing. Trees and plants are exempt.
- **Colliders as boxes** (`SolidBox`) for anything something fast passes near: a triangle-mesh wall beside the
  elevator's shaft gave PhysX bogus contacts that shoved a rider at 18 m/s. Keep walkable floors one piece with one
  top face (a buried rim face once read as a wall and stopped the astronaut).
- **Lamps are real:** an emissive fitting plus a `Light` (see `real-lighting`).
- **Parent to what it belongs to** (the planet's body, the habitat, the ship), in that frame's coordinates (see
  `frames-and-origin`).
- Keep dimensions as named constants with a comment on why (the door fits a 2 m capsule; the shaft clears the car).
- Levels of detail for anything seen from far off (`ChunkLod`), and count triangles against the budgets.
