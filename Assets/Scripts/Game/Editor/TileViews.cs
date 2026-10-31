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

	/// Whether the edges round the player are built
	public static bool Settled()
	{
		Layout.LayoutEdges edges = Object.FindFirstObjectByType<Layout.LayoutEdges>();
		return edges && edges.Settled;
	}
}
