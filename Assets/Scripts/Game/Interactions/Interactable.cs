using System.Collections.Generic;
using UnityEngine;

/// Something the astronaut presses F at. Its trigger zone is its reach; when several zones reach the astronaut at once
/// (the cabin's stations and door controls overlap), F goes only to the one they're looking at, so one press can't
/// fire two things (the old gangplank's zone overlapping the door's toggled the door twice: open, then shut).
public class Interactable : MonoBehaviour
{
	public string interactMessage = "Press F to interact";
	protected bool playerInInteractionZone;
	public UnityEngine.Events.UnityEvent interactEvent;
	[Tooltip("What the astronaut looks at to aim at this (the zone's centre if unset)")]
	public Transform aimPoint;

	private static readonly List<Interactable> Reachable = new();
	private static Interactable _aimed, _shown;
	private static int _aimedFrame = -1;

	/// The one interactable a press goes to this frame: the seat the astronaut is in, or else, of those whose zones
	/// reach them, the one nearest the middle of their view
	public static Interactable Aimed
	{
		get
		{
			if (_aimedFrame == Time.frameCount)
			{
				return _aimed;
			}
			_aimedFrame = Time.frameCount;
			_aimed = null;
			Camera camera = Camera.main;
			float best = float.MaxValue;
			foreach (Interactable zone in Reachable)
			{
				if (!zone || !zone.isActiveAndEnabled || !zone.playerInInteractionZone)
				{
					continue;
				}
				if (zone.Holds)
				{
					_aimed = zone;
					break;
				}

				float angle = camera ? Vector3.Angle(camera.transform.forward, zone.AimPoint - camera.transform.position) : 0;
				if (angle < best)
				{
					best = angle;
					_aimed = zone;
				}
			}

			return _aimed;
		}
	}

	/// Whether the astronaut is held here (sitting in this seat, or flying at these controls): then every press comes
	/// here, to stand them up
	protected virtual bool Holds => _ship && _ship.IsPiloted && _ship.flightControls == this;

	private Ship _ship;

	/// The point the astronaut aims at
	public Vector3 AimPoint => aimPoint ? aimPoint.position : TryGetComponent(out Collider zone) ? zone.bounds.center : transform.position;

	protected virtual void OnEnable()
	{
		Reachable.Add(this);
		_ship = GetComponentInParent<Ship>();
	}

	protected virtual void OnDisable()
	{
		Reachable.Remove(this);
		if (_shown == this)
		{
			_shown = null;
		}
	}

	protected virtual void Interact()
	{
		if (interactEvent != null)
		{
			interactEvent.Invoke();
		}
	}

	protected virtual void Update()
	{
		if (!playerInInteractionZone || Aimed != this)
		{
			return;
		}
		// The prompt is the aimed one's, not whichever zone was entered last
		if (_shown != this)
		{
			_shown = this;
			ShowInteractMessage();
		}

		if (Input.GetKeyDown(KeyCode.F))
		{
			Press();
		}
	}

	/// What pressing F in the zone does (the tests press it this way)
	public void Press()
	{
		GameUI.CancelInteractionDisplay();
		Interact();
	}

	public bool PlayerInZone => playerInInteractionZone;

	protected virtual void OnTriggerEnter(Collider c)
	{
		if (c.CompareTag("Player"))
		{
			playerInInteractionZone = true;
			_aimedFrame = -1;
		}
	}

	protected virtual void OnTriggerExit(Collider c)
	{
		if (c.CompareTag("Player"))
		{
			playerInInteractionZone = false;
			if (_shown != this)
			{
				return;
			}
			_shown = null;
			GameUI.CancelInteractionDisplay();
		}
	}

	protected virtual void ShowInteractMessage()
	{
		// The flight controls, with another player in the pilot's seat (multiplayer): not offered
		string pilot = _ship && _ship.flightControls == this && !_ship.IsPiloted ? CrewSync.SeatHolder(0) : null;
		GameUI.DisplayInteractionInfo(pilot != null ? $"{pilot} is flying" : interactMessage);
	}

	public void ForcePlayerInInteractionZone()
	{
		playerInInteractionZone = true;
	}

	/// Forgets the astronaut was in the zone. A zone isn't told when the astronaut is switched off (to sit at a seat), so
	/// its flag would stay set; switched back on inside a zone, the physics engine tells it again
	public void ForgetPlayer()
	{
		playerInInteractionZone = false;
	}
}