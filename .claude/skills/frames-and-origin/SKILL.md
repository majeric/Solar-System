---
name: frames-and-origin
description: Place and move things correctly in Heliopause's moving world - the floating origin, rotating frames (planets, Fair Weather's spin, elevator cars), physics pose versus transform, matching velocities, parenting to a body. Use when placing objects on a planet or habitat, teleporting the ship or player, or writing anything that moves with a body.
---

# Frames and the floating origin

Nothing stands still: planets orbit the sun and turn (Humble Abode's day is 600 s), Fair Weather spins, the
elevator's cars ride a turning planet, and the floating origin (`EndlessManager`) shifts the whole world when the
player gets far from the origin.

## Rules

- **Store positions in the body's own frame**, never in world space: an object on a planet is a direction and height
  in the planet's space, turned into world space when needed (`NavTarget` reads everything from the physics pose for
  this reason).
- **Parent to the body's transform** things that belong to it (the space elevator, the pilot town, the wild): they
  turn with it and the origin shift moves them for free.
- **Physics pose versus transform:** a rigidbody's `position`/`rotation` is where physics has it; the transform may lag
  a step. Raycasts and placing use the physics pose; drawing uses the transform. Kinematic things placed each step
  (elevator cars) aim at the body's *end-of-step* pose (see `ElevatorCar.Place`, Ship's parking).
- **Matching velocity:** anything teleported onto a moving surface gets that surface's velocity at the point
  (`frame.VelocityAt(p)`, `body.VelocityAt(p)`, `rigidbody.GetPointVelocity(p)`), or the turning world flings it.
- **IRotatingFrame** (`PlanetRotation`, `SpinHabitat`, `ElevatorCar`): `ToLocal`, `ToWorld`, `PhysicsRotation`,
  `VelocityAt`, `AngularVelocity`; `RotatingFrame.Of(body)` finds a body's.
- **Directions go stale:** a direction saved a minute ago points somewhere else now. Compute and use in the same step.

## Placing on the ground

Raycast down from well above along the local up (1 km above the planet's radius on Humble Abode, whose ground stands
200-300 m above its 6 km sea); never place at a fixed radius. Check what you hit (the planet's terrain, a town's
ground, not a tree or the ship), then set position and velocity together.

## Precision

Single precision fails at solar-system distances: resolve positions up the hierarchy in local space (the ladder's
top was 20 cm off from world positions millions of metres out) and keep maths relative to the nearby body.
