using UnityEngine;

/// A control for the iris door: inside by the engineering bench, outside under the tail, and at the foot of the
/// gangplank. Replaces HatchButton (kept for the old ship prefab).
public class DoorButton : Interactable
{
	private const KeyCode PlankKey = KeyCode.P;
	private Ship _ship;
	private Gangplank _plank;

	private void Awake()
	{
		_ship = GetComponentInParent<Ship>();
	}

	protected override void Update()
	{
		base.Update();
		if (!playerInInteractionZone || !Input.GetKeyDown(PlankKey)) return;
		if (!_ship) _ship = FindFirstObjectByType<Ship>();
		if (!_plank && _ship) _plank = _ship.GetComponentInChildren<Gangplank>();
		if (!_plank) return;
		_plank.Toggle();
		ShowInteractMessage();
	}

	protected override void ShowInteractMessage()
	{
		if (!_ship) _ship = FindFirstObjectByType<Ship>();
		if (!_plank && _ship) _plank = _ship.GetComponentInChildren<Gangplank>();
		var door = _ship.HatchOpen ? "Press F to close the door" : "Press F to open the door";
		var plank = _plank ? (_plank.Wanted ? "  (P: stow the gangplank)" : "  (P: put the gangplank out)") : "";
		GameUI.DisplayInteractionInfo(door + plank);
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
