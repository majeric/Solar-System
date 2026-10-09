---
name: character-animation
description: Map poses and animations onto Heliopause's astronaut (or any humanoid model) - the avatar's T-pose, retargeting Quaternius's Universal Animation Library, the Spacesuit controller and who drives it, blend speeds that match the feet to the ground, foot IK, seat placement, and contact sheets of clips in edit mode and in play. Use when the astronaut's poses look wrong, when adding a clip or state, or when bringing in a new character.
---

# Character animation

## What's there

- **Model:** `Assets/Graphics/Models/Spacesuit (Humanoid).prefab` (Quaternius's Spacesuit, CC0; its .fbx imports
  Generic). **Avatar:** `Spacesuit Humanoid Avatar.asset` beside it, built in code (below). The Player prefab's
  child "Astronaut" is this prefab; crewmates are copies of it (CrewSync.Make). `Astronaut.fbx`,
  `Astronaut_Humanoid.fbx` and `Astronaut.controller` are old and unused.
- **Clips:** `Assets/CC0Assets/Universal Animation Library by Quaternius/UAL1_Standard.fbx` (CC0, Humanoid, all
  in place). Unused but there: Swim_Idle/Fwd, Sitting_Enter/Exit, Crouch, Jump_Start/Land, Push, PickUp, Interact.
- **Controller:** `Spacesuit.controller`: Speed (float), Grounded (bool), Seat (int: 1 sitting, 2 piloting). Two
  layers: Base, and Hands (synced to Base, masked to the fingers by `Spacesuit Fingers.mask`; see Hands below).
  PlayerController sets Speed and Grounded only (its body is switched off when seated); CrewSync sets all three on
  crewmates from the sent pose. Ladder counts as grounded; swimming and floating play Airborne (Jump_Loop).
- **Speed** is not m/s: `v / walkSpeed / 2` up to walking (0.5 at 6 m/s), `v / runSpeed` above (0.6 at 6, 1 at
  10 m/s). Blend thresholds are in that unit: convert a clip's ground speed before using it as a threshold.

## The reference pose is everything

A humanoid avatar's T-pose is what every retargeted clip calls "all muscles at zero". Whatever is wrong in it is
wrong in every clip: Quaternius's Spacesuit rests in a stance (pelvis turned 27 degrees, left leg turned out 55,
one foot ahead), and an avatar built from that made every walk twist and splay. `HumanoidTPose` (Editor) poses an
instance bone by bone (hips square, legs straight down with toes forward, soles on the floor, arms out with palms
down, fingers straight; spine, head, shoulders and thumbs keep the model's rest) and builds the avatar:

    python tools/unity.py eval "string r; AnimationSheet.AvatarOverride = HumanoidTPose.BuildAstronaut(out r); return r;"   # try it
    python tools/unity.py eval "return HumanoidTPose.SaveAstronaut();"   # write it (not playing, inside the lock)

SaveAstronaut copies over the existing asset, so its GUID (and the prefab's reference) stays. Check the A_TPose clip
on the model from the side: legs straight and together, nothing twisted.

## Hands

- **Map the phalanges, not the palm bone.** Quaternius's Spacesuit has four bones per finger (Index1..4, Index1 from
  the wrist to the knuckle); Unity's automatic mapping took Index1 as the proximal phalanx, so every finger curl
  folded the palm at the wrist into a claw. `HumanoidTPose.ShiftFingers` maps the last three (it does nothing on a
  rig that's already right). A new character: check each finger's Proximal starts at the knuckle, not the wrist.
- **The thumb starts at the wrist's centre** on the suit, so it must point further forward than the mannequin's to
  clear the palm; turning it to the mannequin's direction laid it across the palm. Its rest is kept.
- **The library clenches tight fists** in Idle, Walk, Jog, Sprint and Driving (77 degrees at every finger joint).
  `HandPoses.Build()` (Editor) writes Hands Relaxed and Hands Loose Fist (.anim, finger muscles only) and the Hands
  layer: relaxed when idle or walking slowly, a loose fist from the game's walking speed (the jog clip) up; seats and
  the jump keep their clips' hands. Poses are joint bends in degrees, turned into muscles linearly (straight 0.67 at
  the knuckle and 0.81 elsewhere, about 1/49 and 1/45 of a muscle per degree; negative is curled). Change the
  numbers there and run it again (not playing, in the lock); it replaces the layer.
- **Check hands with close-ups:** `AnimationSheet.Hands = true;` before `Queue` draws each hand from the front, the
  thumb side and the palm (only the skin within 0.2 m, lit from the camera) and reports each finger's curl (degrees
  over the three joints) and its most backward joint (below about -10 is bent back). In play,
  `AstronautPoseShots.ShootHand(label, path, left, offset)`.

## Look before guessing: contact sheets

`AnimationSheet` (Editor) renders clips in a preview scene of its own (the open scene is untouched) and measures them:

    python tools/unity.py eval "return AnimationSheet.Queue(AnimationSheet.Astronaut, AnimationSheet.Library, new[]{\"A_TPose\",\"Walk_Loop\"}, \"<dir>\", 6, true);"
    # poll Temp/animation-sheet.txt, then: python tools/anim-sheet.py <dir> [--overview out.png | --pair <before dir>]

- **What the game plays:** a name `"idle@Speed=0,Grounded=1,Seat=0"` runs the Spacesuit controller (layers and all)
  with those parameters instead of one clip; the label before `@` names the frames.
- **Render the same clips on the library's own mannequin** (`AnimationSheet.Library` as the model). Where the two
  differ, the fault is the retargeting (avatar), not the clip.
- The numbers per clip: **lowest point** (below 0: through the floor), **hips height** and position (for seats),
  **stride speed** (how fast a planted toe moves back: the ground speed an in-place clip is drawn for).
- In play, `AstronautPoseShots` puts copies of the player's astronaut on the ground or in the ship's chairs (exactly
  where CrewSync seats a crewmate), `Hold`s a phase and `Shoot`s with SceneCapture. Hold in one eval, shoot in the
  next: the skin redraws only with the frame. Standing figures are parented to the ground they hit, or the turning
  planet leaves them in the air.

## Fitting clips to the game

- **Feet match the ground:** each locomotion clip's threshold is its stride speed (in Speed's unit) and its blend
  timeScale is game speed / stride speed (now: walk 0.93 m/s, jog 5.9, sprint 8.4; the game walks at 6 and runs at
  10). A clip appears twice either side of a jump in Speed (0.5 to 0.6 at walking speed) so the jump doesn't pop.
- **Foot IK** on the grounded and seated states keeps the soles on the floor despite the suit's proportions.
- **Seats:** CrewSync places a seated crewmate by its hips bone (StationHips, DrivingHips, HipsOverCushion). After
  any avatar or clip change, re-measure the Sitting/Driving hips (AnimationSheet's "hips at", model space; root =
  model offset (0, -0.999, -0.281) at scale 0.993) and set HipsOverCushion = clip hips height - cushion height
  (0.35 m), so the boots reach the floor.
- Edit controllers through `UnityEditor.Animations.AnimatorController` (states, BlendTree.children), never the YAML.

## Pitfalls

- Edit-mode `Camera.Render` doesn't re-skin SkinnedMeshRenderers: draw baked stand-ins (AnimationSheet does), keep
  the skins enabled (a disabled skin bakes nothing) on a layer the camera skips, and set the animator to
  AlwaysAnimate (a culled one doesn't pose).
- Quaternius skins sit at scale 100 with tiny vertices: `BakeMesh(mesh, false)` gives full-size vertices; place them
  by position and rotation only.
- In an eval, Playables extension methods need their static form
  (`UnityEngine.Playables.PlayableExtensions.SetTime(p, t)`) and `Object` must be `UnityEngine.Object`.
- Animation sources: CC0 only, licence checked in the pack (UAL's License.txt says CC0). `mesh2motion-assets-main/`
  at the repo root has no licence file: check before using it.
