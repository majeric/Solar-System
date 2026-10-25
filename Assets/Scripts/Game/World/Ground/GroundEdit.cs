using System.Collections.Generic;
using UnityEngine;

namespace World
{
	/// What a ground edit does to the terrain
	public enum GroundEditKind
	{
		/// Flat at a level inside a polygon or disc, easing back to the ground over the skirt (plots, pads, platforms)
		Level = 0,
		/// A bed cut along a polyline at the points' levels (always descending for a river), rounded across its width
		Channel = 1,
		/// A lake's bed inside a polygon or disc: the shore at the level, deepening inwards
		Basin = 2,
		/// Stepped treads along the contours inside a polygon (paddies, vineyards, hill villages)
		Terraces = 3,
		/// A flat bed along a polyline with cuttings and embankments at a side slope (railway and road beds)
		Grade = 4,
	}

	/// One change to a planet's ground, as the plan's builders emit it and the terrain applies it (GroundEdits.compute).
	/// It lives in its own flat map: metres east and north of a centre direction in the planet's own space (the same
	/// gnomonic map as HumbleAbode.PatchFrame), which keeps millimetres at a 6 km radius and lets a builder work in
	/// metres. Levels are metres above the body's radius (the sea is at the radius on Humble Abode). Keep an edit
	/// within a kilometre or so of its centre: the map stretches by about 1% there.
	[System.Serializable]
	public class GroundEdit
	{
		public string name = "Edit";
		public GroundEditKind kind;
		[Tooltip("The edit's centre: a unit direction in the planet's own space")]
		public Vector3 centre = Vector3.up;
		[Tooltip("The map's east: a unit direction across the centre")]
		public Vector3 east = Vector3.right;
		[Tooltip("Per point: map x and y (m), level (m above the radius), half width or disc radius (m). A polygon or a disc (one point) for Level, Basin and Terraces; a polyline for Channel and Grade")]
		public List<Vector4> points = new();
		[Tooltip("How far the edit eases back to the ground (m); for Grade, how far past the bed its cuttings and embankments may reach")]
		public float skirt = 10;
		[Tooltip("Channel: depth below the banks; Basin: depth at the middle; Terraces: the height of one step (m); Grade: 1 for cuttings only (no embankment), 2 for a cover (embankment only, never cut)")]
		public float depth;
		[Tooltip("Grade: the side slope (rise over run); Terraces: the share of a band taken by its riser (0..1)")]
		public float slope;
		[Tooltip("Grade: the cutting stops square at the line's first or last point in fine ground (a tunnel's portal), not rounding on past it")]
		public bool squareStart, squareEnd;

		/// The map's north
		public Vector3 North => Vector3.Cross(centre.normalized, Vector3.ProjectOnPlane(east, centre).normalized);

		/// The direction from the planet's centre through a map point of this edit
		public Vector3 Direction(float x, float y, float radius)
		{
			Vector3 c = centre.normalized;
			Vector3 e = Vector3.ProjectOnPlane(east, c).normalized;
			return (c + e * (x / radius) + Vector3.Cross(c, e) * (y / radius)).normalized;
		}

		/// How far from the centre (m) anything can change: the farthest point, its width and the skirt
		public float Reach()
		{
			float far = 0;
			foreach (Vector4 p in points)
			{
				far = Mathf.Max(far, new Vector2(p.x, p.y).magnitude + Mathf.Max(0, p.w));
			}
			return far + Mathf.Max(0, skirt) + 1;
		}

		/// The map rectangle the edit can change
		public Rect Bounds()
		{
			Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
			Vector2 max = new Vector2(float.MinValue, float.MinValue);
			foreach (Vector4 p in points)
			{
				float w = Mathf.Max(0, p.w);
				min = Vector2.Min(min, new Vector2(p.x - w, p.y - w));
				max = Vector2.Max(max, new Vector2(p.x + w, p.y + w));
			}
			float s = Mathf.Max(0, skirt) + 1;
			return Rect.MinMaxRect(min.x - s, min.y - s, max.x + s, max.y + s);
		}
	}
}
