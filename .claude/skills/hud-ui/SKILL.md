---
name: hud-ui
description: Change Heliopause's helmet HUD and menus - the immediate-mode HudCanvas on UI Toolkit, panels sized to their text, label boxes and alignment, grouping lists, navigation targets and the keys. Use when editing Assets/Scripts/Game/UI/ or adding a readout, panel, prompt or target.
---

# The HUD

## How it draws

`HudCanvas` is immediate mode on a UI Toolkit panel: each frame the HUD calls Begin, draws lines, panels and text in
canvas coordinates (a 1920x1080 reference scaled to the screen's height, origin bottom-left, y up), then End. Lines
and panels are painted in one pass (`HudSurface`, Painter2D); text is a pool of reused Labels. Lines are stroked
three times for a glow of their own, since the HUD draws after post-processing.

## Traps already solved

- **Text off centre:** a label sized to its text and pulled back by a fraction of its width gets squeezed at the
  screen's edge. Labels are a fixed wide box (`LabelBox`, 2,400) placed by their anchor column, with the text aligned
  inside it. Keep that.
- **Text overflowing panels:** panels take their width from their longest line (`TextWidth`, about 0.56 em per
  character); long names wrap or the panel grows.
- **Too many entries:** group like things (the belt's hills are one "Asteroid belt" entry, as moons group under their
  planet), with tab stops for columns.

## Targets

`NavTarget` (`BodyTarget`, `DockTarget`, `RockTarget`) is anything the HUD can lock, mark, chart and fly to; read
everything from the physics pose. `NavTargets.All` lists them; Tab or a click locks one; J jumps to the locked one
(debug); number keys are gone.

## Keys in use

F interact, P ladder at a door control, V docking view, K release from an airlock, J jump (debug), F8 feedback
snapshot, Tab targets. Check `PlayerController`, `Ship`, `Hud` before taking a key.

## Style

Cyan HUD on a dark translucent panel; readouts in plain words ("Cabin sealed 1.00 atm"), numbers with units;
jokes where Majeric asked for them (the hull reads "OMG! It's REALLY HOT OUT THERE!" above 10,000 degrees C).
