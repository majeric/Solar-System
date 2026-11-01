---
name: ship-model
description: Change the player's ship - the Blender build script for the hull, iris door and stations, re-exporting Ship.fbx, rebuilding the four-station prefab, and the ship's door, ladder, buttons and stations in code. Use when editing the ship's shape, door, ladder, stations, cabin or its prefab.
---

# The ship

## The model

The hull is Lague's ship with a four-station cabin and an iris door, built by a Blender script:
`Assets/Graphics/Models/Ship/Editor~/build_ship.py` (the `Editor~` folder is hidden from Unity). It sets the door's
sizes (a 2.6 m clear opening for the 2 m astronaut capsule), the station positions (`STATIONS`) and empties the code
hangs things from (e.g. `LadderTop`). Run it through the Blender MCP tools with the scene
`Editor~/ShipStations.blend` open, then export `Assets/Graphics/Models/Ship/Ship.fbx`.

## The prefab

`Tools > Ship > Build four-station ship prefab` (`Assets/Scripts/Game/Editor/ShipStationsBuilder.cs`) rebuilds
`Assets/Prefabs/Space Ship.prefab` from the model: seats, station screens, zones, cat beds. It prints each seat's
position; check them. Rebuild after every model change; don't edit the prefab by hand.

## In code

- `Ship.cs`: piloting, parking (the ship settles and matches the ground's motion), seats and stations, the hatch,
  anchoring at an airlock.
- `Ship/Ladder.cs`: the retractable ladder under the door. It raycasts the ground and stops its foot 0.4 m above it;
  climbing is scripted (`PlayerController.ClimbLadder`), so it has no colliders.
- `Ship/DoorButton.cs`, `Ship/DoorPanel.cs`: the door and ladder controls (P toggles the ladder).
- `ShipDocking.cs`, `AirlockPort.cs`: docking view and the airlock.
- `Environment/ShipCabin.cs`: the cabin's air.

## Known traps

- Overlapping interactable zones fire two actions from one press: the old gangplank's zone overlapping the inside
  door zone toggled the door twice. Keep zones apart; aiming at buttons (a to-do item) would end this.
- The ship's physics tests are gone (deleted 2026-10-31). Put what to try (walk-out/ladder, hard landing, pilot seat on
  the pad, stations) under `test-ships` on the to-do list for Majeric; no test is made or run without his permission.
