using System.Linq;
using UnityEngine;

/// The ship's iris door at the tail: twelve blades on pivot empties round the ring (built by build_ship.py), each
/// swung about its pivot to open. Open is a hole and closed is solid: a disc collider across the ring is switched
/// off once the blades are half open. Ship.HatchOpen drives it, so the HUD, the saves, GameSetUp and the airlock
/// code keep the hatch's names.
public class IrisDoor : MonoBehaviour
{
	[Tooltip("The blade pivots, in ring order")]
	public Transform[] pivots;
	[Tooltip("How far each blade swings about its pivot from closed to fully open, in degrees")]
	public float openAngle = 60;
	[Tooltip("Seconds from closed to open")]
	public float openTime = 1.5f;
	[Tooltip("The collider that makes the closed door solid")]
	public Collider blocker;
	[Tooltip("The Geometry Nodes ship, if this door is the graph's: its Iris Open input is set instead of turning pivots")]
	public GeometryNodes.GeometryGraphRenderer graph;

	private float _fraction;
	private float _sign = 1;
	private Quaternion[] _closed;
	private Vector3 _axis = Vector3.up;

	/// Whether the door is asked to be open (it takes openTime to get there)
	public bool Open { get; set; }

	/// How far open the blades are, 0 (shut) to 1
	public float Fraction => _fraction;

	/// Fully open: the doorway is clear
	public bool IsOpen => _fraction >= 0.99f;

	/// The centre of the doorway
	public Vector3 Centre => transform.position;

	private void Awake()
	{
		if (pivots == null || pivots.Length == 0)
		{
			pivots = GetComponentsInParent<Transform>(true).SelectMany(t => t.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith("IrisPivot_")).Distinct().OrderBy(t => t.name).ToArray();
		}
		_closed = pivots.Select(p => p.localRotation).ToArray();
		if (!blocker)
		{
			blocker = GetComponentInParent<Rigidbody>().GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.name == "COL_Door");
		}

		// The blades pivot about the door's normal, the pivot empty's own Y in the model (Blender's Y, the ship's
		// aft). Which way round the swing opens depends on how the model's handedness came through the import, so it
		// is found by trying: the sign that carries the first blade furthest from the door's axis is the open one.
		// (The graph's door opens its blades itself.)
		if (!graph && pivots.Length > 0)
		{
			float best = float.MinValue;
			foreach (float sign in new[] { 1f, -1f })
			{
				pivots[0].localRotation = _closed[0] * Quaternion.AngleAxis(sign * openAngle, _axis);
				float clearance = Clearance(pivots[0]);
				if (clearance > best)
				{
					best = clearance;
					_sign = sign;
				}
			}

			pivots[0].localRotation = _closed[0];
		}
	}

	/// The blade's nearest vertex to the door's axis (the line through the centre along the ship's length)
	private float Clearance(Transform pivot)
	{
		MeshFilter filter = pivot.GetComponentInChildren<MeshFilter>();
		if (!filter || !filter.sharedMesh)
		{
			return 0;
		}
		Vector3 axis = transform.forward;   // the door object is placed in the ship's frame; its forward is the ship's
		float nearest = float.MaxValue;
		foreach (Vector3 v in filter.sharedMesh.vertices)
		{
			Vector3 world = filter.transform.TransformPoint(v);
			nearest = Mathf.Min(nearest, Vector3.ProjectOnPlane(world - Centre, axis).magnitude);
		}

		return nearest;
	}

	private void Update()
	{
		int target = Open ? 1 : 0;
		if (Mathf.Approximately(_fraction, target) && blocker && blocker.enabled == _fraction < 0.5f)
		{
			return;
		}
		_fraction = Mathf.MoveTowards(_fraction, target, Time.deltaTime / Mathf.Max(0.01f, openTime));
		if (graph)
		{
			graph.SetLive("Iris Open", _fraction);
		}
		else
		{
			for (int i = 0; i < pivots.Length; i++)
			{
				pivots[i].localRotation = _closed[i] * Quaternion.AngleAxis(_sign * openAngle * _fraction, _axis);
			}
		}

		if (blocker)
		{
			blocker.enabled = _fraction < 0.5f;
		}
	}
}
