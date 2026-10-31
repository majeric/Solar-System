using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;
using World;

/// The standard views of the tile yard for review (play mode, after TestSites.Place("tile-yard") and a wait for
/// daylight): a look along the lane at eye level at each tile, and one over the whole table
public static class TileYardViews
{
	private const float Eye = 1.7f, EyeBack = 34, Above = 26, AboveBack = 46, Whole = 150;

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
			Shot(placed.At + new Vector3(-EyeBack, Eye, 0), placed.At + Vector3.up, name + "-eye");
			Shot(placed.At + new Vector3(-AboveBack, Above, -AboveBack), placed.At, name + "-above");
		}
		Shot(new Vector3(0, Whole, -Whole), Vector3.zero, "yard-whole");
		return string.Join("\n", paths);
	}
}
