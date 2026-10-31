using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;
using World;

/// The standard views of the tile yard for review (play mode, after TestSites.Place("tile-yard") and a wait for
/// daylight): for each tile, at eye level beside it and along the lane from its verge, and from above; then one over
/// the whole table. Beside the lane, not on it: from the middle of a white lane the lane fills the frame and blows out
public static class TileYardViews
{
	private const float Eye = 1.7f, Above = 0.6f, Whole = 150;

	/// Renders into a folder; the paths, a line each
	public static string Shots(string folder)
	{
		if (!TileYard.Ensure())
		{
			return TileYard.Report;
		}
		List<string> paths = new List<string>();
		Vector3 up = TileYard.Up;
		void Shot(Vector3 from, Vector3 to, string name)
		{
			Vector3 at = TileYard.ToPhysics(from);
			string path = $"{folder}/{name}.png";
			SceneCapture.CaptureFrom(at, Quaternion.LookRotation(TileYard.ToPhysics(to) - at, up), path);
			paths.Add(path);
		}

		foreach (TileKit.Placed placed in TileKit.YardTiles)
		{
			string name = placed.Tile.Name.ToLowerInvariant().Replace(' ', '-');
			float size = placed.Tile.Size;
			Shot(placed.At + new Vector3(-size * 0.8f, Eye, -size * 0.6f), placed.At, name + "-eye");
			Shot(placed.At + new Vector3(-size * 0.85f, Eye, Socket.Lane.HalfWidth + 0.5f), placed.At, name + "-lane");
			Shot(placed.At + new Vector3(-size * 0.7f, size * Above, -size * 0.7f), placed.At, name + "-above");
		}
		Shot(new Vector3(0, Whole, -Whole), Vector3.zero, "yard-whole");
		return string.Join("\n", paths);
	}
}
