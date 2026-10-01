---
name: real-lighting
description: Light Heliopause scenes the authentic way - only real sources, the sun's two lights, SkyLight under atmospheres, lamps as emissive fittings plus real point lights, night switching, the gamma colour space and pixel light limits. Use when something renders too dark or too bright, when adding lamps, or when touching lighting, ambient or emission.
---

# Real lighting

Majeric: "the authentic lighting is what makes the simulation interesting." A glow and a fill light once killed Fair
Weather's day and night; they were removed.

## Never

Base emission to make a surface readable, fill lights, ambient boosts, "night lights" that aren't lamps. If something
is too dark, find the real cause (a face turned from the sun, a missing sky term, a shadow from the wrong direction, a
wrong colour space) or add a real lamp that belongs there.

## The lights that exist

- **The sun:** a point light (`Point Light (Sun)`, range 1,600 km, no shadows) for distance falloff, plus
  `Sun Shadow Caster`, a directional light that `SunShadowCaster` aims at `Camera.main` each frame (so render
  cameras far from the player are lit from a slightly wrong direction).
- **Sky light** (`Environment/SkyLight.cs`): while the camera is inside a planet's atmosphere, the ambient becomes the
  sky's colour from above and the sunlit ground's bounce from below, scaled by the sun's height and thinning with
  altitude; black in space and at night. The planets' surface shaders (Earth, MoonA, MoonB, Alien) opt out with
  `noambient`, since their ground colours were tuned without it.
- **Fair Weather** has its own ring bounce and sky terms in its shaders (`FairWeatherBounce.cginc`); planet copies
  of its shaders leave them out.
- **Lamps:** an emissive fitting (the visible part) with a real `Light` under it: `SpaceElevator.Lamp`, the pilot
  town's lamps (on when the sun is below the town's horizon), the airlock's lamp, street lamps.

## Numbers that bite

- The project is in **gamma colour space**. Unity treats ambient colours as gamma and linearises them, so a 0.3 sky
  lights as about 0.07. Convert intended linear light with `Color.gamma` when setting ambient.
- Built-in point lights fall off steeply (roughly 1/(1+25(d/r)^2)): a 10 m range lights a floor 4.7 m below at about
  15%. Give room lights range about four times the ceiling height.
- `QualitySettings.pixelLightCount` is 4: beyond four lights on an object the rest are per-vertex and blotchy. Keep
  lamps few and well placed.

## Checking

Render the same view before and after, by day and by night (see `unity-editor-ops` for waiting on Humble Abode's
600 s day), stacked with PIL, and show Majeric.
