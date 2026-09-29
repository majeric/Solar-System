using UnityEngine;

/// A control for the iris door: inside by the engineering bench, outside under the tail, and at the foot of the
/// gangplank. Replaces HatchButton (kept for the old ship prefab).
public class DoorButton : Interactable
{
	private Ship _ship;

	private void Awake()
	{
		_ship = GetComponentInParent<Ship>();
	}

	protected override void ShowInteractMessage()
	{
		if (!_ship) _ship = FindFirstObjectByType<Ship>();
		GameUI.DisplayInteractionInfo(_ship.HatchOpen ? "Press F to close the door" : "Press F to open the door");
	}

	protected override void Interact()
	{
		if (!_ship) _ship = FindFirstObjectByType<Ship>();
		_ship.ToggleHatch();
		base.Interact();
		ShowInteractMessage();
	}

	private void OnValidate()
	{
		interactMessage = "#set from script#";
	}
}
