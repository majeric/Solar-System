using UnityEngine;

/// A seat in the ship's cabin other than the pilot's: the telescope (which also handles communications), navigation and
/// engineering stations. (Navigation was the communications station: its geometry keeps the name Comms.) Its
/// trigger zone offers the seat; sitting puts the camera at the seat point (facing the console) and switches the
/// astronaut off, as piloting does; F again stands up behind the seat. What each station does comes later (the
/// upgrades are puzzle rewards); for now they are seats with a view of their consoles.
public class ShipStation : Interactable
{
	// Navigation keeps the communications station's value (1), so scenes and prefabs keep their stations
	public enum Kind { Telescope, Navigation, Engineering }

	public Kind kind;
	[Tooltip("The seated camera's position and facing")]
	public Transform seatPoint;
	public Ship ship;

	public string Name => kind.ToString().ToLower();

	/// One of a single seat's functions (Ship.GiveSeatItsFunctions): reached by the number keys, never by looking at the
	/// chair, which is the pilot's
	[System.NonSerialized] public bool keysOnly;

	private void Awake()
	{
		if (!ship)
		{
			ship = GetComponentInParent<Ship>();
		}
	}

	protected override bool Holds => ship && ship.SeatedAt == this;

	/// Looking at the chair offers the seat too, without walking round it into the zone
	protected override Transform SeatPoint => keysOnly ? null : seatPoint;

	/// Another player sitting here (multiplayer): then the seat isn't offered
	private string Holder => ship.SeatedAt == this ? null : CrewSync.SeatHolder(CrewSync.SeatOf(this));

	protected override void ShowInteractMessage()
	{
		string holder = Holder;
		GameUI.DisplayInteractionInfo(ship.SeatedAt == this ? "Press F to leave the seat"
			: holder != null ? $"{holder} is at the {Name} station" : $"Press F to sit at the {Name} station");
	}

	protected override void Interact()
	{
		base.Interact();
		if (ship.SeatedAt == this)
		{
			ship.LeaveSeat();
		}
		else if (!ship.IsPiloted && !ship.SeatedAt && Holder == null)
		{
			ship.SitAt(this);
		}
	}

	private void OnValidate()
	{
		interactMessage = "#set from script#";
	}
}
