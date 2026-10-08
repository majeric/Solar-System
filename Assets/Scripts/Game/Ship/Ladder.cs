using System.Collections.Generic;
using UnityEngine;

/// The retractable ladder under the ship's iris door: a telescoping stack of rail sections hung from the porch's aft
/// edge (the model's LadderTop empty). When the ship parks it drops until its foot meets the ground below (a ray
/// from the top along the ship's down; the ship may be on a slope, a pad or a habitat's floor), and when the ship
/// unparks (thrust, a teleport, an airlock) it pulls back into the stack. P at a door button stows it or puts it out.
/// The astronaut climbs it by script (PlayerController.ClimbLadder), so it has no colliders: nothing to snag on at
/// the top lip. Art from code: rails and rungs built from boxes and cylinders in the ship's own materials.
public class Ladder : MonoBehaviour
{
	[Tooltip("Where the rails hang from: the porch's aft edge at threshold height (the model's LadderTop empty)")]
	public Transform top;
	[Tooltip("A door button's zone kept at the ladder's foot")]
	public Transform footZone;
	public Material railMaterial, rungMaterial;
	[Tooltip("The telescoping sections, the first fixed at the top")]
	public int sectionCount = 5;
	public float sectionLength = 1.1f;
	[Tooltip("How much of a section stays inside the one above when fully out")]
	public float overlap = 0.25f;
	[Tooltip("Between the rails' centres")]
	public float width = 0.5f;
	public int rungsPerSection = 4;
	public float extendTime = 1.5f, retractTime = 1f;
	[Tooltip("How far below a fully extended foot the ground may be for the ladder still to come out (a short drop at the bottom)")]
	public float dropAllowed = 1.2f;
	[Tooltip("The foot stops this far above the ground: a step up onto the bottom rung, and no scraping into a slope")]
	public float footClearance = 0.4f;
	[Tooltip("The Geometry Nodes ship, if this ladder is the graph's: its Ladder Down input is set and the graph's sections show; the ladder only builds its foot's panel")]
	public GeometryNodes.GeometryGraphRenderer graph;

	private enum Phase { Stowed, Extend, Deployed, Retract }

	/// The ladders in the scene, for the astronaut to find one to climb
	public static readonly List<Ladder> All = new();

	/// Room for every hit a fitting ray could meet, reused so fitting doesn't allocate
	private static readonly RaycastHit[] Hits = new RaycastHit[256];

	private Ship _ship;
	private Rigidbody _rb;
	private Vector3 _topLocal;
	private Transform[] _sections;
	/// The foot's panel, riding with the bottom section, when the graph draws the ladder
	private Transform _foot;
	private float _down = float.NaN;
	private Phase _phase;
	private float _t;
	private float _length;
	// Where the foot button waits while stowed, before the ladder has ever been out (m below the top; it reaches 3.5-4)
	private const float StowedReach = 3.6f;
	private float _extend;
	private float _retractFrom;
	private float _nextFit;

	/// Fully out, its foot a step above the ground
	public bool Deployed => _phase == Phase.Deployed;

	/// Fully in
	public bool Stowed => _phase == Phase.Stowed;

	/// Whether the ladder should come out when the ship parks. P at a door button toggles it: it retracts at once, and
	/// comes back out (if the ship is parked) when it's wanted again
	public bool Wanted { get; private set; } = true;

	public void Toggle() => Wanted = !Wanted;

	/// From the top of the rails to the foot, when out
	public float Length => _length;

	public float MaxLength => sectionLength + (sectionCount - 1) * (sectionLength - overlap);

	// The ladder's frame, from the ship's physics pose (its rendered transform trails by a step, metres on a habitat
	// moving at orbital speed): the ship's axes, with the origin at the top of the rails. Local x is across the
	// rungs, y up the rails and "outward" is aft, away from the ship, where the climber hangs
	public Quaternion Rotation => _rb.rotation;
	public Vector3 Up => _rb.rotation * Vector3.up;
	public Vector3 Outward => _rb.rotation * Vector3.back;
	public Vector3 Top => _rb.position + _rb.rotation * _topLocal;
	public Vector3 Foot => Top - Up * (_length * _extend);

	public void Local(Vector3 world, out float across, out float along, out float outward)
	{
		Vector3 l = Quaternion.Inverse(_rb.rotation) * (world - Top);
		across = l.x;
		along = l.y;
		outward = -l.z;
	}

	public Vector3 Offset(float across, float along, float outward) => _rb.rotation * new Vector3(across, along, -outward);

	/// How the ladder moves through the world at a point on it (the parked ship's, carried by the ground)
	public Vector3 VelocityAt(Vector3 point) => _ship.VelocityAt(point);

	/// The deployed ladder the astronaut (feet at this point) is in front of: a hand's reach either side of the
	/// rails, from just over the porch's edge to a stride out, and from the ground under the foot to a little over the top
	public static Ladder Near(Vector3 feet)
	{
		foreach (Ladder ladder in All)
		{
			if (!ladder.Deployed)
			{
				continue;
			}
			ladder.Local(feet, out float across, out float along, out float outward);
			if (Mathf.Abs(across) <= 0.7f && outward >= -0.35f && outward <= 1.3f && along >= -ladder._length - ladder.footClearance - 0.35f && along <= 0.35f)
			{
				return ladder;
			}
		}

		return null;
	}

	private void Awake()
	{
		_ship = GetComponentInParent<Ship>();
		// From the hierarchy, not Ship.Rigidbody: Ship's own Awake may not have run yet
		_rb = _ship.GetComponent<Rigidbody>();
		// The rig hangs at the top point in the ship's own frame (the model's empty keeps Blender's axes), found up the
		// hierarchy's local transforms: from world positions, which can be millions of metres out before the floating
		// origin moves, single precision put it 20 cm off
		_topLocal = Vector3.zero;
		for (Transform t = top; t && t != _ship.transform; t = t.parent)
		{
			_topLocal = t.localPosition + t.localRotation * Vector3.Scale(_topLocal, t.localScale);
		}
		transform.SetParent(_ship.transform, false);
		transform.localPosition = _topLocal;
		transform.localRotation = Quaternion.identity;
		if (graph)
		{
			BuildFoot();
		}
		else
		{
			Build();
		}
		Pose(0);
	}

	private void OnEnable() => All.Add(this);

	private void OnDisable() => All.Remove(this);

	private void Update()
	{
		// Not through an airlock: anchored to a port's collar, or lining up with one in the docking view, it stays in
		bool parked = _ship.IsParked && Wanted && !_ship.IsAnchored && !_ship.AftView;
		switch (_phase)
		{
			case Phase.Stowed:
				if (parked && Time.time >= _nextFit)
				{
					_nextFit = Time.time + 0.5f;
					if (Fit(out _length))
					{
						_phase = Phase.Extend;
						_t = 0;
					}
				}

				break;
			case Phase.Extend:
				if (!parked)
				{
					Retract();
				}
				else
				{
					_t += Time.deltaTime;
					_extend = Mathf.Clamp01(_t / Mathf.Max(0.01f, extendTime));
					if (_t >= extendTime)
					{
						_phase = Phase.Deployed;
					}
				}

				break;
			case Phase.Deployed:
				if (!parked)
				{
					Retract();
				}
				break;
			case Phase.Retract:
				_t += Time.deltaTime;
				_extend = _retractFrom * (1 - Mathf.Clamp01(_t / Mathf.Max(0.01f, retractTime)));
				if (_t >= retractTime)
				{
					_phase = Phase.Stowed;
					_extend = 0;
				}

				break;
		}

		Pose(_extend);
		// The foot's door button zone rides with the foot, kept aft enough that its box never overlaps the zone under
		// the belly (a press in two zones toggles the door twice, which is no toggle at all). Stowed, it stays where the
		// foot would be, at the ground, so P there puts the ladder back out (its panel hangs out of reach under the
		// porch, and from the ground nothing could bring it down: Majeric, 2026-10-03); moving, it's off
		if (footZone)
		{
			float reach = Deployed ? _length * _extend : _length > 0 ? _length : StowedReach;
			footZone.position = transform.TransformPoint(0, -reach + 0.5f, -1.2f);
			foreach (Collider c in footZone.GetComponents<Collider>())
			{
				c.enabled = Deployed || Stowed;
			}
		}
	}

	private void Retract()
	{
		_retractFrom = _extend;
		_phase = Phase.Retract;
		_t = 0;
	}

	/// The sections' positions for a fraction of the way out: each slides down by its share of the extension
	private void Pose(float extend)
	{
		float per = sectionCount > 1 ? Mathf.Clamp((_length - sectionLength) / (sectionCount - 1), 0, sectionLength - overlap) : 0;
		if (graph)
		{
			// The graph's ladder: its length runs from one section (stowed) down to the reach a full Ladder Down gives,
			// the foot a step above flat ground at the standard clearance (ShipGraph's Ladder group, in the model's numbers:
			// in metres at the ship's scale)
			float clearance = graph.ParameterValues().TryGetValue("Ground Clearance", out object c) && c is float f ? f : Heliopause.GeometryNodes.ShipGraph.Clearance;
			float reach = (clearance + Heliopause.GeometryNodes.ShipGraph.LadderTopY - Heliopause.GeometryNodes.ShipGraph.Clearance - 0.4f - Heliopause.GeometryNodes.ShipGraph.LadderSection) * Heliopause.GeometryNodes.ShipGraph.ShipScale;
			float down = reach > 0 ? (_length - sectionLength) * extend / reach : 0;
			// Only when it moves: a still ladder costs nothing
			if (!Mathf.Approximately(down, _down))
			{
				_down = down;
				graph.SetLive("Ladder Down", down);
			}

			if (_foot)
			{
				_foot.localPosition = new Vector3(0, -per * (sectionCount - 1) * extend, 0);
			}
			return;
		}

		for (int k = 0; k < _sections.Length; k++)
		{
			_sections[k].localPosition = new Vector3(0, -per * k * extend, 0);
		}
	}

	/// The foot's control panel alone, when the graph draws the ladder: on an outrigger off the bottom section's right
	/// rail, moved with it
	private void BuildFoot()
	{
		_foot = new GameObject("Foot") { layer = gameObject.layer }.transform;
		_foot.SetParent(transform, false);
		BuildPanel(_foot);
	}

	/// The length that brings the foot to a step above the ground below: the nearest solid thing (not the ship or the
	/// astronaut) straight down from the top, within the ladder's reach plus the drop allowed
	public bool Fit(out float length)
	{
		length = 0;
		Vector3 up = Up;
		float distance = float.MaxValue;
		int count = Physics.RaycastNonAlloc(Top + up * 0.05f, -up, Hits, MaxLength + dropAllowed + 0.05f, ~0, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < count; i++)
		{
			RaycastHit hit = Hits[i];
			if (hit.rigidbody == _rb || hit.collider.transform.IsChildOf(_ship.transform) || (hit.rigidbody && hit.rigidbody.GetComponent<PlayerController>()))
			{
				continue;
			}
			distance = Mathf.Min(distance, hit.distance - 0.05f);
		}

		if (distance == float.MaxValue)
		{
			return false;
		}
		length = Mathf.Clamp(distance - footClearance, sectionLength, MaxLength);
		return true;
	}

	/// The sections: two rails and their rungs each, every section a little slimmer than the one above so they nest;
	/// brackets on the first reaching forward to the porch, a foot bar on the last
	private void Build()
	{
		_sections = new Transform[sectionCount];
		for (int k = 0; k < sectionCount; k++)
		{
			GameObject section = new GameObject("Section " + k) { layer = gameObject.layer };
			section.transform.SetParent(transform, false);
			_sections[k] = section.transform;
			SpaceElevator.Kit rails = new SpaceElevator.Kit();
			SpaceElevator.Kit rungs = new SpaceElevator.Kit();
			float tx = 0.035f - 0.004f * k;
			float tz = 0.03f - 0.003f * k;
			foreach (float side in new[] { -1f, 1f })
			{
				rails.Box(new Vector3(side * width / 2, -sectionLength / 2, 0), Vector3.right * tx, Vector3.up * (sectionLength / 2), Vector3.forward * tz);
				if (k == 0)
				{
					rails.Box(new Vector3(side * width / 2, -0.06f, 0.08f), Vector3.right * 0.02f, Vector3.up * 0.06f, Vector3.forward * 0.08f);
				}
			}

			if (k == sectionCount - 1)
			{
				rails.Box(new Vector3(0, -sectionLength - 0.02f, 0), Vector3.right * (width / 2 + 0.06f), Vector3.up * 0.02f, Vector3.forward * 0.04f);
			}
			float r = 0.02f - 0.0015f * k;
			for (int j = 0; j < rungsPerSection; j++)
			{
				// Stowed, the sections' rungs stack tight under one another
				float along = -(sectionLength / rungsPerSection * (j + 0.5f)) - 0.03f * k;
				rungs.Frustum(new Vector3(-width / 2 + tx, along, 0), new Vector3(width / 2 - tx, along, 0), r, r, 8, Vector3.up, false);
			}

			Part(section.transform, "Rails", rails, railMaterial);
			Part(section.transform, "Rungs", rungs, rungMaterial);
		}

		BuildPanel(_sections[sectionCount - 1]);
	}

	/// The foot's control panel, on an outrigger off the last section's right rail, facing the climber's side
	private void BuildPanel(Transform last)
	{
		SpaceElevator.Kit arm = new SpaceElevator.Kit();
		arm.Box(new Vector3(width / 2 + 0.09f, -0.4f, 0), Vector3.right * 0.09f, Vector3.up * 0.015f, Vector3.forward * 0.015f);
		Part(last, "Panel Arm", arm, railMaterial);
		GameObject panel = new GameObject("Door Panel") { layer = gameObject.layer };
		panel.transform.SetParent(last, false);
		panel.transform.localPosition = new Vector3(width / 2 + 0.19f, -0.4f, 0);
		panel.transform.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
		DoorPanel controls = panel.AddComponent<DoorPanel>();
		controls.plateMaterial = rungMaterial;
		controls.buttonMaterial = railMaterial;
	}

	private void Part(Transform parent, string name, SpaceElevator.Kit kit, Material material)
	{
		GameObject go = new GameObject(name) { layer = gameObject.layer };
		go.transform.SetParent(parent, false);
		go.AddComponent<MeshFilter>().sharedMesh = kit.Mesh("Ladder " + name);
		go.AddComponent<MeshRenderer>().sharedMaterial = material;
	}
}
