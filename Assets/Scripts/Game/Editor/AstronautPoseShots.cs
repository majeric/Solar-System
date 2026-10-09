using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// Play-mode stand-ins for checking the astronaut's poses where they're used: copies of the player's own astronaut
/// (as CrewSync makes a crewmate), driven through the same animator parameters, standing on the ground beside the
/// player or sitting in the ship's chairs exactly where CrewSync puts a seated crewmate, and rendered by SceneCapture.
///   AstronautPoseShots.Stand("walk", 2, 4, 90, 0.25f)      a figure 2 m right, 4 m ahead of the player, walking
///   AstronautPoseShots.Sit("pilot", 0)                     a figure in the pilot's seat (1-3: the stations)
///   AstronautPoseShots.Hold("walk", 0.3f), then in a later eval
///   AstronautPoseShots.Shoot("walk", "Temp/x.png", new Vector3(0, 0.5f, 3.5f))   camera in the figure's frame
///   AstronautPoseShots.Clear()
public static class AstronautPoseShots
{
	private static readonly int GroundedId = Animator.StringToHash("Grounded");
	private static readonly int SeatId = Animator.StringToHash("Seat");
	private static readonly int SpeedId = Animator.StringToHash("Speed");

	private static readonly Dictionary<string, Transform> Figures = new Dictionary<string, Transform>();

	private static PlayerController Player => Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);

	/// A figure on the ground at right, ahead metres from the player (in the player's frame), turned yaw degrees from the
	/// player's facing, with the animator's Speed (0 idle, 0.5 walking at walk speed, 1 running) and Grounded
	public static string Stand(string label, float right, float ahead, float yaw, float speed, bool grounded = true,
		Avatar avatar = null, RuntimeAnimatorController controller = null)
	{
		PlayerController player = Player;
		Transform root = Make(label, player, avatar, controller);
		Transform p = player.transform;
		Vector3 up = p.up;
		Vector3 above = p.position + p.right * right + p.forward * ahead + up * 20;
		if (!Physics.Raycast(above, -up, out RaycastHit hit, 60, ~0, QueryTriggerInteraction.Ignore))
		{
			Clear();
			return $"{label}: no ground under it";
		}
		// The root is the capsule's centre: the model's feet are the model's local height below it. Carried by the
		// ground it stands on, or the turning planet leaves it in the air
		float feet = -root.Find("Astronaut").localPosition.y;
		root.SetPositionAndRotation(hit.point + up * feet, Quaternion.AngleAxis(yaw, up) * p.rotation);
		root.SetParent(hit.collider.transform, true);
		Animator animator = root.GetComponentInChildren<Animator>();
		animator.SetFloat(SpeedId, speed);
		animator.SetBool(GroundedId, grounded);
		animator.SetInteger(SeatId, 0);
		return $"{label}: standing at {hit.point}";
	}

	/// A figure seated as CrewSync seats a crewmate: 0 the pilot's seat (driving), 1-3 the stations (sitting). An
	/// avatar, controller and CrewSync's hips numbers can be given to compare others with what the game has now
	public static string Sit(string label, int seat, Avatar avatar = null, RuntimeAnimatorController controller = null,
		Vector3? hipsFromRoot = null, float? hipsOverCushionGiven = null)
	{
		PlayerController player = Player;
		Ship ship = Ship.Main;
		Transform root = Make(label, player, avatar, controller);
		System.Type crew = typeof(CrewSync);
		const BindingFlags Statics = BindingFlags.NonPublic | BindingFlags.Static;
		Vector3 stationHips = (Vector3)crew.GetField("StationHips", Statics).GetValue(null);
		Vector3 drivingHips = (Vector3)crew.GetField("DrivingHips", Statics).GetValue(null);
		Vector3 pilotHipsGraph = (Vector3)crew.GetField("PilotHipsGraph", Statics).GetValue(null);
		float hipsOverCushion = hipsOverCushionGiven ?? (float)crew.GetField("HipsOverCushion", Statics).GetValue(null);
		if (hipsOverCushionGiven.HasValue)
		{
			// The pilot's hips point is built with CrewSync's own height over the cushion
			pilotHipsGraph += Vector3.up * (hipsOverCushion - (float)crew.GetField("HipsOverCushion", Statics).GetValue(null));
		}
		float hipsBack = (float)crew.GetField("StationHipsBack", Statics).GetValue(null);

		Transform graph = ship.transform.Find("Ship Model/Baked Ship Graph");
		Vector3 up = ship.transform.up;
		Vector3 hips;
		Quaternion facing;
		if (seat == 0)
		{
			facing = ship.transform.rotation;
			hips = graph.TransformPoint(pilotHipsGraph);
		}
		else
		{
			ShipStation station = null;
			foreach (ShipStation s in ship.GetComponentsInChildren<ShipStation>(true))
			{
				if ((int)s.kind + 1 == seat)
				{
					station = s;
				}
			}
			Transform point = station.seatPoint;
			facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(point.forward, up), up);
			Vector3 local = graph.InverseTransformPoint(point.position);
			local.y = Heliopause.GeometryNodes.ShipGraph.FloorTopMetres + Heliopause.GeometryNodes.ShipGraph.CushionOverFloor + hipsOverCushion;
			hips = graph.TransformPoint(local) - facing * Vector3.forward * hipsBack;
		}
		root.SetParent(ship.transform, true);
		root.SetPositionAndRotation(hips - facing * (hipsFromRoot ?? (seat == 0 ? drivingHips : stationHips)), facing);
		Animator animator = root.GetComponentInChildren<Animator>();
		animator.SetFloat(SpeedId, 0);
		animator.SetBool(GroundedId, true);
		animator.SetInteger(SeatId, seat == 0 ? 2 : 1);
		return $"{label}: seated at {seat}";
	}

	/// Holds the figure's current state at normalizedTime of its cycle (0..1), for a still; a negative time lets it run
	/// again. Shoot in a later eval: the skin is redrawn for the new pose only when the frame is
	public static string Hold(string label, float normalizedTime)
	{
		Animator animator = Figures[label].GetComponentInChildren<Animator>();
		if (normalizedTime < 0)
		{
			animator.speed = 1;
			return $"{label}: running";
		}
		animator.Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, normalizedTime);
		animator.speed = 0;
		return $"{label}: held at {normalizedTime:F2}";
	}

	/// Renders the figure from offset (metres in its own frame: x right, y up, z ahead), looking lookHeight above its
	/// root (the capsule's centre, about the belt)
	public static string Shoot(string label, string path, Vector3 offset, float fov = 50, float lookHeight = 0.2f)
	{
		Transform root = Figures[label];
		Vector3 from = root.TransformPoint(offset);
		Vector3 at = root.position + root.up * lookHeight;
		return SceneCapture.CaptureFrom(from, Quaternion.LookRotation(at - from, root.up), path, fov, 900, 900);
	}

	/// A close-up of one of the figure's hands, from offset metres away from it (in the figure's frame: x right, y up,
	/// z ahead), e.g. ShootHand("pilot", "Temp/h.png", false, new Vector3(0.3f, 0.3f, 0.3f))
	public static string ShootHand(string label, string path, bool left, Vector3 offset, float fov = 35)
	{
		Transform root = Figures[label];
		Animator animator = root.GetComponentInChildren<Animator>();
		Vector3 at = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal).position;
		Vector3 from = at + root.TransformDirection(offset);
		return SceneCapture.CaptureFrom(from, Quaternion.LookRotation(at - from, root.up), path, fov, 900, 900);
	}

	public static string State(string label)
	{
		Animator animator = Figures[label].GetComponentInChildren<Animator>();
		AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
		string playing = "";
		foreach (AnimatorClipInfo c in clips)
		{
			playing += $"{c.clip.name} {c.weight:F2} ";
		}
		return $"{label}: {playing}";
	}

	public static void Clear()
	{
		foreach (Transform t in Figures.Values)
		{
			if (t)
			{
				Object.Destroy(t.gameObject);
			}
		}
		Figures.Clear();
	}

	private static Transform Make(string label, PlayerController player, Avatar avatar, RuntimeAnimatorController controller)
	{
		if (Figures.TryGetValue(label, out Transform old) && old)
		{
			Object.Destroy(old.gameObject);
		}
		Transform model = player.transform.Find("Astronaut");
		Transform root = new GameObject($"Pose Figure {label}").transform;
		Transform body = Object.Instantiate(model.gameObject, root).transform;
		body.name = "Astronaut";
		body.localPosition = model.localPosition;
		body.localRotation = model.localRotation;
		body.localScale = model.localScale;
		body.gameObject.SetActive(true);
		Animator animator = body.GetComponent<Animator>();
		if (avatar)
		{
			animator.avatar = avatar;
		}
		if (controller)
		{
			animator.runtimeAnimatorController = controller;
		}
		Figures[label] = root;
		return root;
	}
}
