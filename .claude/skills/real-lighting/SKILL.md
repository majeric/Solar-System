---
name: real-lighting
description: Light Heliopause scenes the authentic way - only real sources, the sun's two lights, the night's second light (SecondLight), SkyLight under atmospheres, lamps as emissive fittings plus real point lights, night switching, the gamma colour space and URP's lamp falloff and light limit. Use when something renders too dark or too bright, when adding lamps, or when touching lighting, ambient or emission.
---

# Real lighting

Majeric: "the authentic lighting is what makes the simulation interesting." A glow and a fill light once killed Fair
Weather's day and night; they were removed.

## Never

Base emission to make a surface readable, fill lights, ambient boosts, "night lights" that aren't lamps. If something
is too dark, find the real cause (a face turned from the sun, a missing sky term, a shadow from the wrong direction, a
wrong colour space) or add a real lamp that belongs there.

## The lights that exist

- **The sun:** `Sun Shadow Caster`, a directional light that `SunShadowCaster` aims at each camera as it renders, plus
  `Sun Share`, a shadowless directional light it makes at runtime with the old point light's share (intensity /
  (1 + 25 (d / 1,600 km)^2) at the camera). The scene's `Point Light (Sun)` is switched off: URP's point lights are
  inverse-square, so at millions of metres it lit nothing. A near camera on a night side gets no sun; other bodies are
  drawn again for it on rendering layer 2, which the share keeps lighting (a light's culling mask does nothing in Forward+).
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
- Point and spot lights are set as the built-in's were, roughly 1/(1+25(d/r)^2). URP's are inverse-square, so
  `LampFalloff` multiplies every lamp's colour by r^2 / 25, r capped at 20 m, and `UrpLit` turns that into the old curve at
  every distance (the two share the cap). Materials on URP's own Lit shader miss that second step: they're too bright very
  close to a lamp, and a little dim far from a long one. Keep setting intensity and range as before, don't convert them by hand, and read a lamp's colour
  with `LampFalloff.Authored`. A 10 m range lights a floor 4.7 m below at about 15%. Give room lights range about four times
  the ceiling height.
- Forward+ has no limit per object, but at most 256 lights a camera: `WorldStreamer.NearLamps` (200) keeps the nearest
  lamps on and leaves room for the rest.
- **The night's second light** (`Game/Lighting/SecondLight.cs`, settings in `SecondLightSettings`: Heliopause > Night Light):
  one directional light after the sun, off by day, pointing at whichever moon, planet or Ember lights the camera most,
  with brightness worked out from real size, distance and phase. **Eye Adaptation** (`eyeAdaptation`, default 7) is the one
  named setting that brightens it for the screen, for the moon and Ember alike; true brightness is nearly black. Don't add
  moonlight to ambient or `SkyLight`.

## Checking

Render the same view before and after, by day and by night (see `unity-editor-ops` for waiting on Humble Abode's
600 s day), stacked with PIL, and show Majeric.
