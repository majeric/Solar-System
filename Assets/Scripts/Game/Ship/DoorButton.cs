using UnityEngine;

/// A control for the iris door: inside by the engineering bench, outside under the tail, and at the foot of the
/// ladder. Replaces HatchButton (kept for the old ship prefab).
public class DoorButton : Interactable
{
	private const KeyCode LadderKey = KeyCode.P;
	private Ship _ship;
	private Ladder _ladder;

	private void Awake()
	{
		_ship = GetComponentInParent<Ship>();
	}

	protected override void Update()
	{
		base.Update();
		if (!playerInInteractionZone || Aimed != this || !Input.GetKeyDown(LadderKey))
		{
			return;
		}
		if (!_ship)
		{
			_ship = FindFirstObjectByType<Ship>();
		}
		if (!_ladder && _ship)
		{
			_ladder = _ship.GetComponentInChildren<Ladder>();
		}
		if (!_ladder)
		{
			return;
		}
		_ladder.Toggle();
		ShowInteractMessage();
	}

	protected override void ShowInteractMessage()
	{
		if (!_ship)
		{
			_ship = FindFirstObjectByType<Ship>();
		}
		if (!_ladder && _ship)
		{
			_ladder = _ship.GetComponentInChildren<Ladder>();
		}
		var door = _ship.HatchOpen ? "Press F to close the door" : "Press F to open the door";
		var ladder = _ladder ? (_ladder.Wanted ? "  (P: stow the ladder)" : "  (P: put the ladder out)") : "";
		GameUI.DisplayInteractionInfo(door + ladder);
	}

	protected override void Interact()
	{
		if (!_ship)
		{
			_ship = FindFirstObjectByType<Ship>();
		}
		_ship.ToggleHatch();
		base.Interact();
		ShowInteractMessage();
	}

	private void OnValidate()
	{
		interactMessage = "#set from script#";
	}
}
