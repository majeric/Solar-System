---
name: asset-sourcing
description: Find, vet and bring in 3D art for Heliopause - CC0 only, Quaternius's style, licence checked per pack, polite fetching from community sites, permission before any download, and making variants in code instead. Use when looking for models, plants, animals, buildings or props, or when Majeric points at an asset site.
---

# Sourcing art

## The lines

- **CC0 only**, checked on each pack's own page (a collection or list titled "CC0" proves nothing). Code-made art
  (procedural meshes, Blender scripts) is fine. **Never AI model generators.**
- **Style:** Quaternius's middle ground: low poly, flat colours, stylised but not toy-like. Majeric rejected textured
  realistic packs (3TD, Yughues) and chunky cartoon kits (Kenney's castle and graveyard, "toon" arenas) as "too
  realistic or too cartoony". Look at the preview before proposing anything.
- **Downloads need permission:** propose a short table (file name, pack page, author, size, why it fits) and wait
  for a yes. Skip anything Majeric turns down.

## Check what's already here first

`Assets/CC0Assets/` holds Quaternius's Ultimate Nature (trees in normal, autumn, snow and dead variants; palms;
cacti; bushes; rocks; plants), Nature pack vol.3, textured stylised trees, the crops pack, three animal packs
(Animals Pack, Animal Pack Vol.2, Farm Animals), KayKit Space Base Bits, Molten Maps sci-fi, a sci-fi lab. Glob
before searching the web.

## Fetching from community sites

- One request at a time, a few seconds apart, only the pages you need. A burst of parallel requests got
  OpenGameArt to answer 502 for everyone, Majeric's browser included.
- Don't disguise scripts as a browser (no fake User-Agent). If a site refuses scripted visits, use the browser
  pane at a human pace or ask Majeric.
- To vet a pack, read: the licence block ("License(s)"), the author, each file and its size, and the first preview
  image (download previews into the scratch folder and make a contact sheet with PIL to judge the style at a
  glance).

## When nothing fits

Make variants in code from what's here (tinted, scaled, stunted, dry or snowy versions of Quaternius models), or build
the thing procedurally in the project's own flat-shaded, vertex-coloured style (the building grammar, SpaceElevator's
Kit, MeshKit). Landmarks such as pyramids, stone circles or ruins are good candidates for code.

## Bringing a pack in

Unzip into `Assets/CC0Assets/<Pack name>/` keeping the author's licence file, credit it in the journal's "How we use
AI" page (the art credits), and for plants add species through the Generation Settings asset and bake them
(see the `fair-weather-generator` skill).
