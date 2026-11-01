using System.Collections.Generic;
using System.IO;
using Heliopause.GeometryNodes;
using UnityEngine;
using World;

/// The same views of a tile's real place in the world, before and after (play mode, the player at the spot's cell, its
/// edges settled): from eye level from two sides, beside the way, and from above. A spot is a line of Temp/tile-spots.txt:
/// a name, the planet's cell, and where the tile stands and faces in the planet's frame. Every view is worked out from
/// that alone, so a today shot and a tile shot of a spot match
public static class TileViews
{
	private const string Spots = "Temp/tile-spots.txt";
	private const float Eye = 1.7f;

	public static string[] Line(int index) => File.ReadAllLines(Spots)[index].Split(' ');

	/// Renders one spot's views into a folder, named for the spot and a label; the paths, a line each
	public static string Shots(int index, string folder, string label)
	{
		string[] spot = Line(index);
		Vector3 Read(int first) => new Vector3(float.Parse(spot[first]), float.Parse(spot[first + 1]), float.Parse(spot[first + 2]));
		float size = float.Parse(spot[8]);
		Vector3 at = Read(2), forward = Read(5), up = at.normalized;
		CelestialBody body = System.Array.Find(GameWorld.CurrentOrScene.Bodies, b => b.bodyName == "Humble Abode");
		Vector3 right = Vector3.Cross(up, forward);
		// The tile's level is its ground's, by ray, in the planet's frame
		float Ground(Vector3 local)
		{
			Vector3 from = PlanetPose.ToPhysics(body, local.normalized * (body.radius + 900));
			Vector3 down = -PlanetPose.DirectionToPhysics(body, local.normalized).normalized;
			return Physics.Raycast(from, down, out RaycastHit hit, 1500, ~0, QueryTriggerInteraction.Ignore) ? 900 + body.radius - hit.distance : body.radius;
		}
		float middle = Ground(at);
		List<string> paths = new List<string>();
		void Shot(Vector3 offset, float height, string view, float fov = 60)
		{
			Vector3 local = at + offset;
			Vector3 from = local.normalized * ((height > 10 ? middle : Ground(local)) + height);
			Vector3 eye = PlanetPose.ToPhysics(body, from);
			Vector3 look = PlanetPose.ToPhysics(body, up * (middle + 0.5f));
			string path = $"{folder}/{spot[0]}-{view}-{label}.png";
			SceneCapture.CaptureFrom(eye, Quaternion.LookRotation(look - eye, PlanetPose.DirectionToPhysics(body, up).normalized), path, fov);
			paths.Add(path);
		}

		Shot((forward + right) * (size * 0.75f), Eye, "eye-a");
		Shot((-forward - right) * (size * 0.75f), Eye, "eye-b");
		Shot((forward - right) * (size * 0.75f), Eye, "eye-c");
		Shot((forward * 0.6f + right * 0.8f) * (size * 1.1f), size * 1.5f + 8, "above");
		return string.Join("\n", paths);
	}

	/// Writes the spots from the cell plans: the first few tiles of each kind, named as the shots are
	public static string WriteSpots(int each = 1)
	{
		List<string> lines = new List<string>();
		int[] seen = new int[TileKit.All.Length];
		using Layout.CellPack.Reader reader = new Layout.CellPack.Reader(Layout.CellPackBaker.PathFor("Humble Abode"));
		for (int c = 0; c < reader.Count; c++)
		{
			foreach (Layout.CellTile tile in reader.Read(c).tiles)
			{
				if (tile.own && seen[tile.kind]++ < each)
				{
					TileDefinition kind = TileKit.All[tile.kind];
					string name = $"{kind.Name.Replace("Tile ", "").Replace(' ', '-').ToLowerInvariant()}-{seen[tile.kind]}";
					lines.Add(System.FormattableString.Invariant($"{name} {c} {tile.at.x:R} {tile.at.y:R} {tile.at.z:R} {tile.forward.x:R} {tile.forward.y:R} {tile.forward.z:R} {kind.Size} {tile.level:R}"));
				}
			}
		}
		File.WriteAllLines(Spots, lines);
		return string.Join("\n", lines);
	}

	/// The sun's height at a spot (-1 to 1). The tool's sun is the ship's, parked at the elevator: far from here it can be
	/// noon there and night at the spot, as the first T 20 shot found
	public static float Sun(int index)
	{
		CelestialBody body = Planet(), sun = System.Array.Find(GameWorld.CurrentOrScene.Bodies, b => b && b.bodyName == "Sun");
		Vector3 up = PlanetPose.DirectionToPhysics(body, Number(Line(index), 2).normalized).normalized;
		return Vector3.Dot(up, (sun.Position - body.Position).normalized);
	}

	/// Puts the astronaut on a spot's tile, so its cell's edges are built (play mode, your own session)
	public static string GoTo(int index)
	{
		string[] spot = Line(index);
		CelestialBody body = Planet();
		Vector3 at = Number(spot, 2), up = at.normalized;
		return Put(body, at, up, Number(spot, 5)) ? $"on {spot[0]}" : $"no ground under {spot[0]}";
	}

	/// Walks the astronaut across a spot's tile from past one socket to past the other (a dead end's from past its socket to
	/// over its far kerb), and writes what happened to Temp/tile-walk-NAME.txt when it's done: how far off the ground's
	/// plane they stood, what they stood on, and where they stuck. Play mode, your own session, the cell's edges settled
	public static string Walk(int index)
	{
		string[] spot = Line(index);
		CelestialBody body = Planet();
		float apothem = float.Parse(spot[8]) / 2, level = float.Parse(spot[9]), radius = body.radius;
		Vector3 at = Number(spot, 2), forward = Number(spot, 5), up = at.normalized, right = Vector3.Cross(up, forward);
		bool deadEnd = spot[0].StartsWith("dead-end"), crossing = spot[0].StartsWith("lane-bridge") || spot[0].StartsWith("level-crossing");
		Vector3 axis = deadEnd || crossing ? forward : right;
		Vector3 from = at - axis * (apothem + 6), to = at + axis * (deadEnd ? apothem - 1 : apothem + 6);
		if (!Put(body, from, up, axis))
		{
			return $"no ground under {spot[0]}'s start";
		}
		PlayerController player = Object.FindFirstObjectByType<PlayerController>();
		Rigidbody rigidbody = player.Rigidbody;
		System.Text.StringBuilder log = new System.Text.StringBuilder();
		HashSet<string> stoodOn = new HashSet<string>();
		float start = Time.time, lastMoved = Time.time, lastNote = 0, highest = float.MinValue, lowest = float.MaxValue, walked = 0;
		Vector3 lastPlace = PlanetPose.ToLocal(body, rigidbody.position);
		int stuck = 0;
		UnityEditor.EditorApplication.CallbackFunction step = null;
		void Finish(string how)
		{
			UnityEditor.EditorApplication.update -= step;
			player.scriptedWalk = Vector3.zero;
			log.Insert(0, $"{spot[0]}: {how} in {Time.time - start:F1} s, {walked:F1} m walked, {stuck} stalls; feet {lowest:F2} to {highest:F2} m off the tile's level; on {string.Join(", ", stoodOn)}\n");
			File.WriteAllText($"Temp/tile-walk-{spot[0]}.txt", log.ToString());
		}
		step = () =>
		{
			if (!UnityEditor.EditorApplication.isPlaying || !player)
			{
				UnityEditor.EditorApplication.update -= step;
				return;
			}
			Vector3 here = PlanetPose.ToLocal(body, rigidbody.position);
			Vector3 toGo = Vector3.ProjectOnPlane(to - here, here.normalized);
			if (toGo.magnitude < 0.8f)
			{
				Finish("reached the far side");
				return;
			}
			if (Time.time - start > 70)
			{
				Finish($"gave up {toGo.magnitude:F1} m short");
				return;
			}
			player.scriptedWalk = PlanetPose.DirectionToPhysics(body, toGo.normalized).normalized;
			// The capsule's foot over the tile's plane
			CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
			float fromMiddle = (here.normalized * at.magnitude - at).magnitude;
			float across = fromMiddle * fromMiddle / (2 * radius);
			float foot = here.magnitude - capsule.height / 2 - radius - level - across;
			float moved = (here - lastPlace).magnitude;
			if (moved > 0.05f)
			{
				walked += moved;
				lastPlace = here;
				lastMoved = Time.time;
			}
			else if (Time.time - lastMoved > 1.5f)
			{
				stuck++;
				lastMoved = Time.time;
				log.AppendLine($"stalled {fromMiddle:F1} m from the middle, {player.debugMode} on {player.debugGround}");
			}
			if (fromMiddle < apothem)
			{
				highest = Mathf.Max(highest, foot);
				lowest = Mathf.Min(lowest, foot);
			}
			stoodOn.Add(player.debugGround);
			if (Time.time - lastNote > 0.5f)
			{
				lastNote = Time.time;
				log.AppendLine($"{fromMiddle:F1} m from the middle: foot {foot:F2}, {player.debugMode} on {player.debugGround}");
			}
		};
		UnityEditor.EditorApplication.update += step;
		return "walking";
	}

	private static CelestialBody Planet() => System.Array.Find(GameWorld.CurrentOrScene.Bodies, b => b.bodyName == "Humble Abode");

	private static Vector3 Number(string[] spot, int first) => new Vector3(float.Parse(spot[first]), float.Parse(spot[first + 1]), float.Parse(spot[first + 2]));

	/// The astronaut standing on the ground over a point in the planet's frame, facing along forward
	private static bool Put(CelestialBody body, Vector3 local, Vector3 up, Vector3 forward)
	{
		Vector3 top = PlanetPose.ToPhysics(body, local.normalized * (body.radius + 900));
		Vector3 worldUp = PlanetPose.DirectionToPhysics(body, up).normalized;
		if (!Physics.Raycast(top, -worldUp, out RaycastHit hit, 1500, ~0, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		PlayerController player = Object.FindFirstObjectByType<PlayerController>();
		Vector3 point = hit.point + worldUp * 1.1f;
		Quaternion facing = Quaternion.LookRotation(PlanetPose.DirectionToPhysics(body, forward).normalized, worldUp);
		player.transform.SetPositionAndRotation(point, facing);
		player.Rigidbody.position = point;
		player.Rigidbody.rotation = facing;
		IRotatingFrame frame = RotatingFrame.Of(body);
		player.SetVelocity(frame != null ? frame.VelocityAt(point) : body.VelocityAt(point));
		Physics.SyncTransforms();
		return true;
	}

	/// Whether the edges round the player are built
	public static bool Settled()
	{
		Layout.LayoutEdges edges = Object.FindFirstObjectByType<Layout.LayoutEdges>();
		return edges && edges.Settled;
	}
}
