---
name: review-renders
description: Make renders Majeric can judge - choosing the views, eye level and aerial, day and night, before/after pairs and contact sheets with PIL, looking at them yourself first, and sending them. Use when finishing any visible change or showing progress.
---

# Renders for review

Majeric wants screenshots when a visible task is done, and judges the look themselves. A good set answers "what does
it look like where I'd actually be?".

## Choose the views

- **Eye level** (1.7-1.8 m above the ground, looking at the subject from 20-80 m) is what the player sees.
- **From above** (45-100 m up, and top-down for layouts and spacing).
- **Day and night** for anything lit; across a seam for anything joined to something else; close-up for detail.
- Somewhere representative: the thing in its real context, not an empty void or a forest it happens to be in.

## Make them

`SceneCapture.CaptureFrom(position, rotation, path, fov)` in play (see `unity-editor-ops` for placing the camera,
daylight and the sun-direction caveat). Compute the camera from the subject's current position in the same eval.

## What the player sees, from a seat or a site: tools/play-capture.py

One command runs the whole play-mode session under the editor lock: open the scene (put back afterwards), play, wait
for the world, `TestSites.Place`, sit down, evals, screenshots, stop (always, even after an error):

    python tools/play-capture.py --site humble-abode-orbit --seat 2 --wait 2 --shot nav-seat
    python tools/play-capture.py --site fair-weather-pad --eval "return MyChecks.Setup();" --shot before --steps more.txt

`--shot NAME` is `ScreenCapture` into `Temp/NAME.png`: the real camera with bloom, the HUD and overlays, unlike
`SceneCapture`. Steps run in the order given. It refuses if anyone is playing; `--no-compile` skips the refresh when
another agent's files under Assets may be mid-edit (the editor then runs the code it last compiled).

**A seat can't change twice in one frame:** `PilotShip()` then `MoveToSeat(n)` in the same eval silently does nothing.
Take the pilot's seat, let a frame pass, then move (`--seat` does this). Seats: 0 pilot, 1 telescope, 2 navigation,
3 engineering.

## Compare and combine

- Before/after: render the same view with the change off and on, stack them with PIL (top before, bottom after), and
  say which is which.
- Many views: a contact sheet (a grid of thumbnails) so Majeric sees the set at once.
- Toggle a live setting to preview before changing code (lights' range, ambient), then write the tuned values in.

## Look before sending

Read every image yourself first. Check: is the subject in frame, lit, the right way up, not inside a wall or under the
ground? A render that shows the problem you were fixing is a finding, not a result. Then send with SendUserFile and a
one-line caption.
