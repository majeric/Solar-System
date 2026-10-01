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

## Compare and combine

- Before/after: render the same view with the change off and on, stack them with PIL (top before, bottom after), and
  say which is which.
- Many views: a contact sheet (a grid of thumbnails) so Majeric sees the set at once.
- Toggle a live setting to preview before changing code (lights' range, ambient), then write the tuned values in.

## Look before sending

Read every image yourself first. Check: is the subject in frame, lit, the right way up, not inside a wall or under the
ground? A render that shows the problem you were fixing is a finding, not a result. Then send with SendUserFile and a
one-line caption.
