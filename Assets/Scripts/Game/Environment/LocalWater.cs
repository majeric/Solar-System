using System.Collections.Generic;
using UnityEngine;

/// A piece of drawn water standing above the sea: a stretch of river or a lake (LayoutRivers adds one to each). Rivers fall
/// along their length and every lake has its own level, so there's no one height to test against: the camera is under
/// water when the line from the planet's centre through it meets a piece's own triangles above it, with no ground
/// between. A dry lake has no water to meet, and a tunnel under a river has its roof between. The look is the ocean's
/// (PlanetEffects): the same pass, with its sphere at this water's surface.
[RequireComponent(typeof(MeshFilter))]
public class LocalWater : MonoBehaviour
{
	/// Metres standing in for a planet's radius in the ocean's depth scales, so a lake a few tens of metres across
	/// closes in as the sea does over hundreds. HabitatWater's depthScale does the same for the ring's canal
	public const float DepthScale = 600;

	/// How far from a piece's bounds (m) it's looked at more closely: deeper than any lake
	private const float Margin = 100;

	/// How far the camera moves (m) before the pieces are looked through again
	private const float MoveAgain = 30;

	private static readonly List<LocalWater> All = new List<LocalWater>();
	private static readonly List<LocalWater> Near = new List<LocalWater>();
	private static Vector3 scannedAt;
	private static bool stale = true;

	private static readonly int DeepId = Shader.PropertyToID("_Deep");
	private static readonly int ShallowId = Shader.PropertyToID("_Shallow");
	private static readonly int SiltDeepId = Shader.PropertyToID("_SiltDeep");
	private static readonly int SiltShallowId = Shader.PropertyToID("_SiltShallow");
	private static readonly int PeatDeepId = Shader.PropertyToID("_PeatDeep");
	private static readonly int PeatShallowId = Shader.PropertyToID("_PeatShallow");
	private static readonly int MilkDeepId = Shader.PropertyToID("_MilkDeep");
	private static readonly int MilkShallowId = Shader.PropertyToID("_MilkShallow");

	private Bounds bounds;
	private Vector3[] vertices;
	private int[] triangles;
	private Color[] colours;
	private Material material;
	private Vector2 hitTint;

	private void OnEnable()
	{
		bounds = GetComponent<MeshFilter>().sharedMesh.bounds;
		All.Add(this);
		stale = true;
	}

	private void OnDisable()
	{
		All.Remove(this);
		stale = true;
	}

	/// Whether a point is under water, and that water's surface as a radius from the planet's centre, and its colours.
	/// Far from water this is one distance check a frame
	public static bool Under(Vector3 eye, Vector3 centre, out float surfaceRadius, out Color shallow, out Color deep)
	{
		surfaceRadius = 0;
		shallow = deep = Color.clear;
		if (stale || (eye - scannedAt).sqrMagnitude > MoveAgain * MoveAgain)
		{
			Scan(eye);
		}
		if (Near.Count == 0)
		{
			return false;
		}

		float radius = (eye - centre).magnitude;
		float lowest = float.MaxValue;
		LocalWater over = null;
		foreach (LocalWater piece in Near)
		{
			if (piece.SurfaceRadius(eye, centre, out float height) && height > radius && height < lowest)
			{
				lowest = height;
				over = piece;
			}
		}
		if (!over)
		{
			return false;
		}

		// Ground between: a tunnel under the river, a dry hollow's rim
		Vector3 up = (eye - centre) / radius;
		if (Physics.Raycast(centre + up * lowest, -up, lowest - radius, 1 << over.gameObject.layer, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		surfaceRadius = lowest;
		shallow = over.Tinted(ShallowId, SiltShallowId, PeatShallowId, MilkShallowId);
		deep = over.Tinted(DeepId, SiltDeepId, PeatDeepId, MilkDeepId);
		return true;
	}

	/// The colour World Water draws this water from above (WaterTint in WaterColour.hlsl)
	private Color Tinted(int clear, int silt, int peat, int milk)
	{
		Color thin = Color.Lerp(material.GetColor(clear), material.GetColor(silt), hitTint.x);
		Color stained = Color.Lerp(material.GetColor(peat), material.GetColor(milk), hitTint.x);
		return Color.Lerp(thin, stained, hitTint.y);
	}

	private static void Scan(Vector3 eye)
	{
		scannedAt = eye;
		stale = false;
		Near.Clear();
		foreach (LocalWater piece in All)
		{
			Bounds reach = piece.bounds;
			reach.Expand(2 * (Margin + MoveAgain) / piece.transform.lossyScale.x);
			if (reach.Contains(piece.transform.InverseTransformPoint(eye)))
			{
				if (piece.vertices == null)
				{
					Mesh mesh = piece.GetComponent<MeshFilter>().sharedMesh;
					piece.vertices = mesh.vertices;
					piece.triangles = mesh.triangles;
					piece.colours = mesh.colors;
					piece.material = piece.GetComponent<Renderer>().sharedMaterial;
				}
				Near.Add(piece);
			}
		}
	}

	/// Where the line from the planet's centre through the eye meets this piece, as a radius in metres
	private bool SurfaceRadius(Vector3 eye, Vector3 centre, out float height)
	{
		height = 0;
		Vector3 origin = transform.InverseTransformPoint(centre);
		Vector3 along = (transform.InverseTransformPoint(eye) - origin).normalized;
		for (int i = 0; i + 2 < triangles.Length; i += 3)
		{
			Vector3 a = vertices[triangles[i]];
			Vector3 edge1 = vertices[triangles[i + 1]] - a;
			Vector3 edge2 = vertices[triangles[i + 2]] - a;
			Vector3 cross = Vector3.Cross(along, edge2);
			float determinant = Vector3.Dot(edge1, cross);
			if (Mathf.Abs(determinant) < 1e-12f)
			{
				continue;
			}
			Vector3 toOrigin = origin - a;
			float u = Vector3.Dot(toOrigin, cross) / determinant;
			if (u < 0 || u > 1)
			{
				continue;
			}
			Vector3 second = Vector3.Cross(toOrigin, edge1);
			float v = Vector3.Dot(along, second) / determinant;
			if (v < 0 || u + v > 1)
			{
				continue;
			}
			float t = Vector3.Dot(edge2, second) / determinant;
			if (t > 0)
			{
				height = (transform.TransformPoint(origin + along * t) - centre).magnitude;
				Color corner = colours[triangles[i]];
				hitTint = new Vector2(corner.g, corner.b);
				return true;
			}
		}
		return false;
	}
}
