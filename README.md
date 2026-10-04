# Solar System

Development branch of my little solar system experiment. Inspired by Outer Wilds.

Notes: If you're looking for the code from a specific episode, you can find it in the branches. You may need to have Blender installed to view some of the 3D models.

[Watch episode 01: Solar System](https://www.youtube.com/watch?v=7axImc1sxa0)

[Watch episode 02: Procedural Moons and Planets](https://youtu.be/lctXaT9pxA0)

[Watch episode 03: Atmospheres](https://youtu.be/DxfEbulyFcY)

## Additions in this version

Tutorials for features added on top of Sebastian Lague's project:

- **[Development journal](docs/journal/index.html)**: everything we've added since Lague's baseline, told by subject (spin gravity, the procedural landscape, the physics of moving ground, graphics glitches, the monorail and more), with the targets we aimed at, the failures along the way and live demos. Written for the same audience as Lague's videos. Open it in a browser (download the `docs/journal` folder, or serve `docs` with GitHub Pages), since GitHub shows HTML as source. It includes [Fixes to Lague's Baseline](docs/journal/lague-fixes.html), twelve fixes that work in the original project on their own, and [How We Use AI](docs/journal/how-we-use-ai.html).

[![Fair Weather in the journal](docs/journal/img/hub/hero.jpg)](docs/journal/index.html)

- **[Painting the Milky Way](docs/galaxy/README.md)**: how the procedural galaxy on the starscape is generated with a compute shader and wrapped around the sky, step by step, for C# developers new to shaders.

[![The Milky Way in the game](docs/galaxy/img/sky_core.jpg)](docs/galaxy/README.md)

- **[Growing a Forest](docs/procedural-trees/README.md)**: how to grow low-poly trees from a dozen numbers, place them the way a forest or a gardener would, and draw ten thousand of them with instancing and levels of detail, for Unity developers who have built a mesh before. Comes with drop-in C# and an [interactive version](docs/procedural-trees/procedural-trees-tutorial.html) with live demos.

[![Groves and meadows on Fair Weather](docs/procedural-trees/img/hero.jpg)](docs/procedural-trees/README.md)

- **[Geometry Nodes](docs/geometry-nodes/README.md)**: the Blender-style node graphs that build Heliopause's fences, ruins and towns, from a first graph to fields, regions, baking and testing, for C# developers who know Unity basics. Every node is in the [node reference](docs/geometry-nodes/reference.md), generated from the code.

![Atmosphere](https://raw.githubusercontent.com/SebLague/Images/master/Atmosphere.png)

![Procedural Moons and Planets](https://raw.githubusercontent.com/SebLague/Images/master/Procedural%20moons%20and%20planets.png)

![SolarSystem](https://github.com/SebLague/Images/blob/master/Solar%20System.png?raw=true)
