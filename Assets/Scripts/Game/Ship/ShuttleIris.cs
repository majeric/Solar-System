using GeometryNodes;
using UnityEngine;

/// The shuttle's iris door: F in its zone, which reaches both sides of the door, opens or shuts it. It is the ship's
/// door (Ship.ToggleHatch, HatchOpen; its hatch is the iris's centre), so the cabin's air, docking and the door's sounds
/// follow it, and it shuts when the pilot sits, as the jalopy's does. It turns the graph's live Iris Open input over a
/// second or so (only the baked blades move), and the door's collider fills the opening while the iris is shut.
public class ShuttleIris : Interactable
{
	[Tooltip("The shuttle's graph renderer, whose live Iris Open input this turns")]
	public GeometryGraphRenderer model;
	[Tooltip("Or the iris baked as frames (the Solarpunk Shuttle's), shown at the iris's opening")]
	public ModelFrames frames;
	[Tooltip("Fills the opening while the iris is shut")]
	public Collider doorCollider;
	[Tooltip("How long the iris takes to open or shut (s)")]
	public float seconds = 1.2f;

	private Ship _owner;
	private float _amount;

	private bool IsOpen => _owner && _owner.HatchOpen;

	/// How far open the iris is, 0..1
	public float Amount => _amount;

	private void Awake()
	{
		_owner = GetComponentInParent<Ship>();
	}

	protected override void Interact()
	{
		base.Interact();
		if (_owner)
		{
			_owner.ToggleHatch();
		}
		ShowInteractMessage();
	}

	protected override void ShowInteractMessage()
	{
		GameUI.DisplayInteractionInfo(IsOpen ? "Press F to close the iris" : "Press F to open the iris");
	}

	protected override void Update()
	{
		base.Update();
		float target = IsOpen ? 1 : 0;
		if (Mathf.Approximately(_amount, target))
		{
			return;
		}
		_amount = Mathf.MoveTowards(_amount, target, Time.deltaTime / seconds);
		if (model)
		{
			model.SetLive("Iris Open", Mathf.SmoothStep(0, 1, _amount));
		}
		if (frames)
		{
			frames.Show(Mathf.SmoothStep(0, 1, _amount));
		}
		if (doorCollider)
		{
			doorCollider.enabled = _amount < 0.5f;
		}
	}
}
