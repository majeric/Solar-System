using System.Collections.Generic;
using UnityEngine;

/// Something the astronaut presses F at. Its trigger zone is its reach; when several zones reach the astronaut at once
/// (the cabin's stations and door controls overlap), F goes only to the one they're looking at, so one press can't
/// fire two things (the old gangplank's zone overlapping the door's toggled the door twice: open, then shut). A seat
/// (the pilot's, a station's) can also be taken by looking at its chair from a few metres away, without walking round
/// it into the zone (Majeric, 2026-10-05: getting round the chairs was irritating). Every seat follows one rule, by
/// giving its SeatPoint: it's aimed at by its chair, and only offered while the astronaut faces that chair.
public class Interactable : MonoBehaviour
{
	public string interactMessage = "Press F to interact";
	protected bool playerInInteractionZone;
	public UnityEngine.Events.UnityEvent interactEvent;
	[Tooltip("What the astronaut looks at to aim at this (the zone's centre if unset)")]
	public Transform aimPoint;

	private static readonly List<Interactable> Reachable = new();

	/// How far away a seat's chair can be looked at to take it, how near the look must pass its middle, and how far below
	/// the seated eyes (the seat point) that middle is
	private const float SeatReach = 3.5f, ChairRadius = 0.55f, ChairBelowEyes = 0.45f;

	/// A seat's zone only offers it within this many degrees of the middle of the view: the cabin's zones overlap, and
	/// walking through one to the next chair mustn't sit the astronaut there (Majeric, 2026-10-31)
	private const float SeatView = 40;
	private static Interactable _aimed, _shown;
	private static int _aimedFrame = -1;

	/// The one interactable a press goes to this frame: the seat the astronaut is in, or else, of those whose zones
	/// reach them and the seats whose chairs they look at, the one nearest the middle of their view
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
				if (!zone || !zone.isActiveAndEnabled)
				{
					continue;
				}
				if (zone.Holds)
				{
					_aimed = zone;
					break;
				}

				float angle;
				if (zone.playerInInteractionZone)
				{
					angle = camera ? Vector3.Angle(camera.transform.forward, zone.AimPoint - camera.transform.position) : 0;
					if (zone.SeatPoint && angle > SeatView)
					{
						continue;
					}
				}
				else if (!zone.ChairLookedAt(camera, out angle))
				{
					continue;
				}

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

	/// A seat's point (the seated eyes), for seats that can be taken by looking at their chair: the pilot's
	protected virtual Transform SeatPoint => _ship && _ship.flightControls == this ? _ship.pilotSeatPoint : null;

	/// Whether the astronaut looks at this seat's chair from within reach with nothing solid between, and how far off
	/// the middle of their view it is
	private bool ChairLookedAt(Camera camera, out float angle)
	{
		angle = 0;
		Transform seat = SeatPoint;
		if (!seat || !camera)
		{
			return false;
		}
		Transform view = camera.transform;
		Vector3 to = ChairMiddle(seat) - view.position;
		float along = Vector3.Dot(to, view.forward);
		if (along <= 0 || to.sqrMagnitude > SeatReach * SeatReach || (to - view.forward * along).sqrMagnitude > ChairRadius * ChairRadius)
		{
			return false;
		}
		// Not through a wall or a console: nothing solid short of the chair (the astronaut's own capsule, round the
		// camera, isn't hit from inside)
		float distance = to.magnitude;
		if (Physics.Raycast(view.position, to / distance, distance - ChairRadius - 0.25f, ~0, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		angle = Vector3.Angle(view.forward, to);
		return true;
	}

	private static Vector3 ChairMiddle(Transform seat) => seat.position - seat.up * ChairBelowEyes;

	/// The point the astronaut aims at: a seat's is its chair, wherever its zone's middle happens to be
	public Vector3 AimPoint => SeatPoint ? ChairMiddle(SeatPoint) : aimPoint ? aimPoint.position : TryGetComponent(out Collider zone) ? zone.bounds.center : transform.position;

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
		if (Aimed != this)
		{
			// Looked away from a chair taken by sight: its prompt goes (a zone's goes when the astronaut leaves it)
			if (_shown == this && !playerInInteractionZone)
			{
				_shown = null;
				GameUI.CancelInteractionDisplay();
			}
			return;
		}
		// The prompt is the aimed one's, not whichever zone was entered last
		if (_shown != this)
		{
			_shown = this;
			ShowInteractMessage();
		}

		if (GameInput.Interact.WasPressedThisFrame())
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