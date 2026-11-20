using System;
using System.Collections.Generic;
using UnityEngine;

/// What the Model Review window shows (ModelReview/state.json): the model, the sample terrain and how the model sits on
/// it. Kept in a file outside Assets so an agent can change it from outside the editor and the window follows
/// (tools/model-review.py). Shape and sit are words, so the file reads plainly
[Serializable]
public class ModelReviewState
{
	/// The document under Assets/Ada3D/Models, without ".ada3d" ("Buildings/Civic/Civic Hall")
	public string model = "";
	public bool terrain;
	/// Flat, Slope, Hillside, Hollow or Ridge
	public string shape = "Slope";
	/// The steepest the shape gets, in degrees
	public float steepness = 12;
	/// Which way the slope climbs, in degrees from north (+z) towards east
	public float turn;
	/// How far the bumps rise and fall (m), and how far apart they are (m)
	public float bumps = 0.3f, bumpSize = 8;
	/// The patch's side (m)
	public float size = 60;
	public int seed = 1;
	/// Origin, Mean, Lowest or Highest
	public string sit = "Origin";
	/// Raised by hand above where it sits (m)
	public float lift;
	/// Where on the patch the model stands (m from its middle): it can be put anywhere on the terrain
	public float atX, atZ;
	/// For a model that follows a curve (a wall, a hedge, a track): whether it is given one here, the curve's length
	/// (m), how far it turns from end to end (degrees) and how far it wanders from side to side (m). The curve lies
	/// on the sample terrain, so the model is seen following the ground
	public bool curve = true;
	public float curveLength = 20, curveBend, curveWiggle;
	/// Whether the model's ground parts (Ada3DGroundMarks: what it marks as rooted in or draped on the ground) are
	/// fitted to the terrain, as the world is to fit them when it places the model
	public bool fit = true;
	/// For a model that takes a plot (a Region: a hero, a farm building): whether it is given one here, the plot's width
	/// and depth (m), and whether the ground is levelled under it, as the world levels a pad under a hero
	public bool plot;
	public float plotWidth = 40, plotDepth = 24;
	public bool pad;
	/// The model's properties given a value other than its author's (ModelReviewBuild); the rest keep their own
	public List<ModelReviewInput> inputs = new List<ModelReviewInput>();
}

/// A value given to one of a model's properties, as words: "3.5", "4", "true", "#rrggbbaa", "x,y,z"
[Serializable]
public class ModelReviewInput
{
	public string name = "", value = "";
}

/// One of Majeric's comments on a model (ModelReview/comments.json)
[Serializable]
public class ModelReviewComment
{
	public int id;
	public string model = "", text = "";
	/// open (Majeric's, unanswered), answered (an agent has acted and replied), closed (Majeric is satisfied)
	public string status = "open";
	public string reply = "";
	/// Whether it is pinned to a spot, what the spot is on ("model" or "ground"), and where, in the model's own frame
	public bool pinned;
	public string on = "";
	public Vector3 point;
	/// The Scene view as it was when the comment was made
	public Vector3 pivot;
	public Quaternion rotation = Quaternion.identity;
	public float viewSize = 10;
	/// A picture of that view with the spot ringed, under ModelReview/pictures
	public string picture = "";
	public string created = "";
	/// What the comment was made on: whether the terrain's settings were kept with it (comments from before they were
	/// kept have none), the settings, and a copy of the model's document as it then was, under ModelReview/snapshots
	public bool kept;
	public ModelReviewState state = new ModelReviewState();
	public string snapshot = "";
}

[Serializable]
public class ModelReviewComments
{
	public List<ModelReviewComment> comments = new List<ModelReviewComment>();
}

/// The Model Review's sample terrain: a square patch of ground from a few numbers, to see how a model sits on ground
/// that isn't flat. A height function and the mesh made from it, nothing of the planet
public static class ModelReviewTerrain
{
	public enum Shape
	{
		Flat,
		Slope,
		Hillside,
		Hollow,
		Ridge
	}

	/// How a model is stood on the ground: its origin on the ground under it (as the settlements' heroes are), on the mean
	/// of the ground under its origin and its footprint's corners (as the farms' glasshouses are), or on the lowest or
	/// the highest of those
	public enum Sit
	{
		Origin,
		Mean,
		Lowest,
		Highest
	}

	public static readonly string[] Shapes = Enum.GetNames(typeof(Shape));
	public static readonly string[] Sits = Enum.GetNames(typeof(Sit));
	private const int Cells = 80;
	private static readonly Color Grass = new Color(0.33f, 0.5f, 0.24f), Earth = new Color(0.45f, 0.38f, 0.27f);

	/// How far past the plot's corners a pad stays level (m), and how far its bank runs out to the land after that
	private const float PadMargin = 1, PadBank = 8;

	/// The ground's height (m) at a place on the patch, the patch's middle at the origin: the shape's own, or, with a
	/// pad under the plot, level across the plot at the mean of nine heights round it (as Heroes.Pads levels a hero's)
	/// and banked out to the shape's own
	public static float Height(ModelReviewState state, float x, float z)
	{
		float land = Land(state, x, z);
		if (!state.pad || !state.plot)
		{
			return land;
		}

		float flat = new Vector2(state.plotWidth, state.plotDepth).magnitude / 2 + PadMargin;
		float level = Land(state, state.atX, state.atZ);
		for (int k = 0; k < 8; k++)
		{
			level += Land(state, state.atX + Mathf.Cos(k * Mathf.PI / 4) * flat, state.atZ + Mathf.Sin(k * Mathf.PI / 4) * flat);
		}

		float out0 = Mathf.Sqrt((x - state.atX) * (x - state.atX) + (z - state.atZ) * (z - state.atZ)) - flat;
		return Mathf.Lerp(level / 9, land, Mathf.SmoothStep(0, 1, out0 / PadBank));
	}

	/// The ground under a place in the model's own frame: the model stands at atX, atZ on the patch
	public static float Under(ModelReviewState state, float x, float z) => Height(state, x + state.atX, z + state.atZ);

	/// The patch as the ground GroundFit asks of: the height function itself, so no collider is needed
	public static GroundFit.Ground Ground(ModelReviewState state)
	{
		return (Vector3 point, Vector3 up, out Vector3 onGround) =>
		{
			onGround = new Vector3(point.x, Height(state, point.x, point.z), point.z);
			return true;
		};
	}

	/// A model's vertices with its ground parts moved to the ground, by the one routine the world uses too (GroundFit):
	/// the model stands at atX, atZ at the height standsAt (the raise by hand not counted). The points themselves when
	/// there is nothing to fit
	public static Vector3[] Fit(ModelReviewState state, float standsAt, Vector3[] points, Vector4[] ground)
	{
		if (ground == null || !state.fit || !state.terrain)
		{
			return points;
		}

		GroundFit.Fit(points, ground, Matrix4x4.Translate(new Vector3(state.atX, standsAt, state.atZ)), Ground(state), out Vector3[] fitted);
		return fitted;
	}

	/// The plot a plot-taking model is given: a rectangle round the origin facing +z, as Heroes.Inputs gives a hero
	public static List<Vector3> Plot(ModelReviewState state)
	{
		float w = Mathf.Max(2, state.plotWidth) / 2, d = Mathf.Max(2, state.plotDepth) / 2;
		return new List<Vector3> { new Vector3(-w, 0, -d), new Vector3(w, 0, -d), new Vector3(w, 0, d), new Vector3(-w, 0, d) };
	}

	/// The shape's own height, before any pad
	private static float Land(ModelReviewState state, float x, float z)
	{
		if (!Enum.TryParse(state.shape, true, out Shape shape))
		{
			shape = Shape.Flat;
		}

		float rise = Mathf.Tan(Mathf.Clamp(state.steepness, 0, 60) * Mathf.Deg2Rad);
		float turn = state.turn * Mathf.Deg2Rad;
		float along = x * Mathf.Sin(turn) + z * Mathf.Cos(turn);
		float across = x * Mathf.Cos(turn) - z * Mathf.Sin(turn);
		float size = Mathf.Max(4, state.size);
		float height = 0;
		switch (shape)
		{
			case Shape.Slope:
				height = along * rise;
				break;
			case Shape.Hillside:
				// Level at the foot and the top, at its steepest in the middle
				float reach = size / 4;
				height = rise * reach * (float)Math.Tanh(along / reach);
				break;
			case Shape.Hollow:
				// A bowl, at its steepest at the patch's edge
				height = rise * (x * x + z * z) / size;
				break;
			case Shape.Ridge:
				height = -rise * across * across / size;
				break;
		}

		if (state.bumps > 0)
		{
			float apart = Mathf.Max(0.5f, state.bumpSize);
			height += state.bumps * (Mathf.PerlinNoise(x / apart + 1000 + state.seed * 17.31f, z / apart + 1000 + state.seed * 7.77f) * 2 - 1);
		}

		return height;
	}

	/// How high a model with that footprint (its bounds, in its own frame) stands on the patch
	public static float SitHeight(ModelReviewState state, Bounds footprint)
	{
		if (!Enum.TryParse(state.sit, true, out Sit sit))
		{
			sit = Sit.Origin;
		}

		float origin = Under(state, 0, 0);
		if (sit == Sit.Origin)
		{
			return origin;
		}

		float sum = origin, lowest = origin, highest = origin;
		foreach (float x in new[] { footprint.min.x, footprint.max.x })
		{
			foreach (float z in new[] { footprint.min.z, footprint.max.z })
			{
				float here = Under(state, x, z);
				sum += here;
				lowest = Mathf.Min(lowest, here);
				highest = Mathf.Max(highest, here);
			}
		}

		return sit == Sit.Mean ? sum / 5 : sit == Sit.Lowest ? lowest : highest;
	}

	/// How high a model stands: by the chosen rule, or, following a curve laid on the ground, with its origin on the
	/// ground under it, which is where the curve's own middle lies
	public static float SitHeight(ModelReviewState state, Bounds footprint, bool followsCurve)
	{
		if (!state.terrain)
		{
			return state.lift;
		}

		return state.lift + (followsCurve ? Under(state, 0, 0) : SitHeight(state, footprint));
	}

	/// The curve a curve-following model is given, in the model's own frame: a point every two metres along x through
	/// the origin, turned and wandering as the state says, each at the ground's height there
	public static List<Vector3> Curve(ModelReviewState state)
	{
		float length = Mathf.Clamp(state.curveLength, 2, 400);
		int steps = Mathf.Clamp(Mathf.CeilToInt(length / 2), 2, 120);
		float turn = state.curveBend * Mathf.Deg2Rad;
		float middle = state.terrain ? Under(state, 0, 0) : 0;
		List<Vector3> points = new List<Vector3>();
		for (int i = 0; i <= steps; i++)
		{
			float along = (i / (float)steps - 0.5f) * length;
			float x = along, z = 0;
			if (Mathf.Abs(turn) > 0.001f)
			{
				// An arc of that length through the origin, bending towards +z
				float radius = length / turn;
				x = radius * Mathf.Sin(along / radius);
				z = radius * (1 - Mathf.Cos(along / radius));
			}

			z += state.curveWiggle * Mathf.Sin(along * Mathf.PI * 2 / 14);
			float y = state.terrain ? Under(state, x, z) - middle : 0;
			points.Add(new Vector3(x, y, z));
		}

		return points;
	}

	/// The patch as a mesh, flat shaded, grass that turns to earth where it is steep; written into the mesh given
	public static void Build(ModelReviewState state, Mesh mesh)
	{
		float size = Mathf.Max(4, state.size), cell = size / Cells, half = size / 2;
		float[,] heights = new float[Cells + 1, Cells + 1];
		for (int i = 0; i <= Cells; i++)
		{
			for (int j = 0; j <= Cells; j++)
			{
				heights[i, j] = Height(state, i * cell - half, j * cell - half);
			}
		}

		Vector3 At(int i, int j) => new Vector3(i * cell - half, heights[i, j], j * cell - half);
		List<Vector3> positions = new List<Vector3>(Cells * Cells * 6);
		List<Vector3> normals = new List<Vector3>(Cells * Cells * 6);
		List<Color> colours = new List<Color>(Cells * Cells * 6);
		List<int> triangles = new List<int>(Cells * Cells * 6);
		void Face(Vector3 a, Vector3 b, Vector3 c)
		{
			Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
			Color colour = Color.Lerp(Grass, Earth, Mathf.Clamp01((1 - normal.y - 0.12f) * 5));
			foreach (Vector3 corner in new[] { a, b, c })
			{
				triangles.Add(positions.Count);
				positions.Add(corner);
				normals.Add(normal);
				colours.Add(colour);
			}
		}

		for (int i = 0; i < Cells; i++)
		{
			for (int j = 0; j < Cells; j++)
			{
				Face(At(i, j), At(i, j + 1), At(i + 1, j + 1));
				Face(At(i, j), At(i + 1, j + 1), At(i + 1, j));
			}
		}

		mesh.Clear();
		mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
		mesh.SetVertices(positions);
		mesh.SetNormals(normals);
		mesh.SetColors(colours);
		mesh.SetTriangles(triangles, 0);
		mesh.RecalculateBounds();
	}
}
