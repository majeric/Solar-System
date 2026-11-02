---
name: shader-pitfalls
description: Write and debug Heliopause's shaders - float precision at solar-system distances, NaN guards, the near/far camera split and its depth, shared shaders used by several spaces, keeping shaders in builds, and how to find which effect draws a glitch. Use when editing .shader/.cginc/.compute files or chasing a visual glitch (flicker, black blotches, bright dots, crosshatching).
---

# Shader pitfalls

## The Universal pipeline

Surface shaders and `ForwardBase` passes don't draw: they're pink. Lit shaders are vertex/fragment passes tagged
`UniversalForward`, lit through `UrpLit` (`Assets/Rendering/URP/`), with `ShadowCaster` and `DepthOnly` passes; copy Earth or
Dappled. Keep material properties inside `UnityPerMaterial`, or the SRP Batcher drops the shader (`ShaderValidate` says which).
`OnRenderImage`, `OnPreRender`, `OnPostRender` and `Camera.onPreCull` never run: use `CameraEvents` and a pass in
`CameraSplitFeature`. Anything that draws for a pass must do it in the render function, never while recording, or it reads the
last camera's depth and matrices.

## Distances break float32

The solar system is millions of metres across. Formulas that subtract nearly equal large numbers lose everything:
the ring habitat's air and lake passes solved a ray-cylinder quadratic, and from beyond about 250 km its rounding made
rays that miss the ring "hit" it (Fair Weather's flickering, then steady, bright dot). Prefer forms that measure the
small quantity directly (the ray's closest approach to an axis), work relative to the object, and simulate the maths
in float32 (numpy) across distances before trusting it.

## Patterns slide in world space

Anything sampled by position (noise, a dapple, waves, triplanar textures) must be read in the frame of the thing it's
on, never world space: planets turn and the floating origin moves the world, so a world-space pattern slides over
the surface. It happened three times on 2026-10-07/08: the ocean's waves (fixed with a worldToPlanet matrix), the
instanced leaves' dapple (read the position before the vertex is carried into the world), and GeometryNodes/Dappled
on the ruins (object space, times the object's scale). Stills look fine; it only shows in motion, so check by moving.

## NaNs spread

A NaN pixel is black, and the bloom smears it into blotches (Icey Twin in front of the sun). Guard `normalize` of
possibly zero vectors, `pow` of negatives, `sqrt` of negatives, divisions by near-zero, and terms where the view and
light directions are opposite.

## The camera split

The main camera draws out to 100 km with shadows and post effects; a far camera, drawn first into a texture, draws
everything beyond (`CameraSplit.cs`, `CameraSplitFeature.cs`). Planet effects read depth through `SceneDepth.cginc`
(`_FarEyeDepth` for the far camera's). A glow
drawn by both cameras must not double in the overlap (`_CameraSplitDistance`). Something that changes at a fixed
distance is often this, a level of detail, or float precision.

## Shared shaders

Earth, the moons' surfaces, OceanEffect, the atmosphere and the Fair Weather shaders are used in many places. After
changing one, look at every space that uses it (grep the materials and the code that finds it by name), not just
the one you're fixing.

## In builds

A shader only found by name (`Shader.Find`) is stripped from a build unless a material references it or it's in
Graphics settings' Always Included Shaders. Add new by-name shaders there.

## Finding which effect draws a glitch

Toggle the suspects one at a time in play (the atmosphere, ocean, clouds, aurora, bloom, the galaxy, the corona) and
render the same view each time. Look for per-frame feedback: an effect that fades against the previous frame (the
galaxy shader) can flicker in a fine pattern. Dithered ray marches show as crosshatching if the dither moves each
frame.
