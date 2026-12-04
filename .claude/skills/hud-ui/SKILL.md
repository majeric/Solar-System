---
name: hud-ui
description: Change Heliopause's helmet HUD and menus - the immediate-mode HudCanvas on UI Toolkit, the layout's slots and three text sizes (HudLayout), what shows in each context, key caps, lights, readout boxes, grouping lists, navigation targets and the keys. Use when editing Assets/Scripts/Game/UI/ or adding a readout, panel, prompt or target.
---

# The HUD

## How it draws

`HudCanvas` is immediate mode on a UI Toolkit panel: each frame the HUD calls Begin, draws lines, panels and text in
canvas coordinates (a 1920x1080 reference scaled to the screen's height, origin bottom-left, y up), then End. Lines
and panels are painted in one pass (`HudSurface`, Painter2D); text is a pool of reused Labels. Lines are stroked
three times for a glow of their own, since the HUD draws after post-processing.

## The layout (HudLayout.cs): one home for each thing

Majeric's UX pass (2026-10-07, `docs/hud-ux.html`): the problem was clutter, not the look. Rules:

- **Show by context.** On foot, in the cabin, at a station, flying low (in air or within 2 km of the ground), in
  space, docking (V), the telescope. Each draws its own set (the table in section 4 of docs/hud-ux.html). A readout
  with no home in that table belongs on a station's screen (engineering has the full systems detail), not the HUD.
- **Every number once, against one named reference.** `Hud.Reference(position, out velocity, out overGround)`: the
  ground below when flying low (its turning included), a habitat's floor, else the locked target's body or the one
  pulling hardest, by its centre. The speed box, the flight-path marker and the nav ball all use it.
- **Quiet when normal.** Systems are lights (`DrawLights`): a dot and a name, amber with a reading only when out of
  range. Stations and the cabin show only the amber ones.
- **Summary first, detail on a key.** The target card opens into the list on Tab (3 s, and while held).
- **Three text sizes:** `HudLayout.Big` 28 (the numbers by the reticle), `Title` 16 / `Row` 15 (one tier),
  `Caption` 13 (captions, key caps, labels on the view). Never a literal size.
- **Slots, not free placement.** Two column lines `HudLayout.Column` (130) in from each edge; `PanelWidth` 290.
  Left card: top at `SlotTopY(size)` (the target card in the cockpit, the place card on foot), the list under it.
  Right context slot (`ContextWidth`, top at `SlotTopY`): a dock's approach within 2 km, the docking panel.
  Readout boxes beside the reticle (`DrawReadoutBox`, `BoxGap`/`BoxWidth`): how fast on the left, how high (or, in
  space with a lock, the target's distance and closing) on the right; the night display's radar altitude and climb
  feed the right box (`NightVision.Height`, `Climb`, `Sinking`). Status bars from `BarsFromTop` down, one autopilot
  bar with the warp as a key-cap chip. Lights at `LightsY` bottom left; messages at `MessageY` bottom centre, in
  every mode (`DrawMessage`). The nav ball's right edge is on the right column.
- **Key hints are key caps**, shown only when the key does something now: `HudCanvas.KeyCap(position, key, action,
  colour)` returns its width (`KeyCapWidth` to place one by its right edge); `DrawBar(centre, text, warn, (key,
  action)...)` puts caps at the end of a bar. Never "(V: docking view)" in text.

## Traps already solved

- **Text off centre:** a label sized to its text and pulled back by a fraction of its width gets squeezed at the
  screen's edge. Labels are a fixed wide box (`LabelBox`, 2,400) placed by their anchor column, with the text aligned
  inside it. Keep that.
- **Text overflowing panels:** panels take their width from their longest line (`TextWidth`, about 0.56 em per
  character); keep rows short so they fit the slot's width.
- **Too many entries:** group like things: the list puts moons (by Hill sphere, `HillParent`) and places under their
  planet, the belt's hills are one entry; distances right-aligned in a column. Markers in view are named only when
  locked or aimed (and crewmates); the rest are brackets.

## Targets

`NavTarget` (`BodyTarget`, `DockTarget`, `RockTarget`) is anything the HUD can lock, mark, chart and fly to; read
everything from the physics pose. `NavTargets.All` lists them; Tab steps the lock (nearest first) and opens the list,
a click locks the aimed one; J jumps to the locked one (debug); number keys are gone.

## Keys in use

**Every key is an Input System action in `GameInput` (`Assets/Scripts/Game/Controllers/GameInput.cs`), and the player can
change it** (Settings > Keys; Majeric, 2026-11-21). Never read `Input.GetKey` or a fixed `KeyCode`: add an action there
(`Key(group, name, path)` for one the player may change, `Fixed(...)` for menus and modifiers) and ask it
(`GameInput.Jump.WasPressedThisFrame()`, `.IsPressed()`, `GameInput.Axis(negative, positive)`, `GameInput.Look`,
`GameInput.Wheel`). Never write a key's letter in text either: key caps and messages take `GameInput.KeyName(action)`;
prompts written "Press F to ..." are shown with the interact key's name by `GameOverlay.ShowPrompt`. Groups: On foot and
Ship may share a key, General and Debug are live everywhere. Changed keys are saved in PlayerPrefs under `Settings.Key.`.
`unity.py eval` snippets don't reference the Input System's assembly: reach `GameInput` by reflection there.

The game's own keys: F interact, P ladder at a door control, V docking view, K release from an airlock, G take the
controls from the autopilot, T flashlight, B talk, Tab targets, N night display, H hide the HUD, 1-4 seats (the telescope
is 2), comma and full stop time warp; debug: C cruise, J jump, Enter teleport, O freeze, F3 to F10, the backquote console.
Check the list in `GameInput` before taking a key.

## Checking it

`tools/play-capture.py` with a steps file renders every context in one session (real ScreenCapture, HUD included):
place at `elevator-base` and pilot (flying low), `humble-abode-orbit` (space), `elevator-dock` and
`Ship.Main.SetAftView(true)` (docking), `MoveToSeat(1)` (telescope), `MoveToSeat(3)` then `LeaveSeat()` (cabin), and
`elevator-base` without piloting (on foot). Lock a target from an eval by reflection:
`typeof(Hud).GetProperty("LockedTarget").SetValue(Hud.Instance, NavTargets.Dock)`. Pass
`--ready "SpaceElevator.Instance && SpaceElevator.Instance.Built"` while the pilot town is switched off.

## Style

Cyan HUD on a dark translucent panel; amber for attention; readouts in plain words, numbers with units; jokes where
Majeric asked for them (the hull reads "OMG! It's REALLY HOT OUT THERE!" above 10,000 degrees C).
