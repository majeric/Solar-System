using System.Collections.Generic;
using UnityEngine;

/// The one routine that fits a model's ground parts to whatever ground it is put on (Majeric, 2026-11-19: "I should be
/// able to place the model on any terrain and have that portion of it dynamically conform"). A model's mesh carries its
/// marks in a UV channel (written by the bake from the labels in the model's graph, Ada3DGroundMarks): for each vertex
/// the anchor, the point of the ground it hangs from (x and z in the model's own frame), and the mode: 0 part of the
/// body, which never moves; 1 rooted, a piece that stands on the ground and moves as one with the ground under its
/// middle; 2 draped, a vertex that lies on the ground under itself. Whoever places the model says what the ground is
/// (a Ground): the Model Review's sample terrain, the colliders of any scene (GroundConform), the world's fine ground.
/// They all come through here, so what the bench shows is what the game does
public static class GroundFit
{
	/// The UV channel the marks are kept in, and the modes
	public const int Channel = 2;
	public const int RootedMode = 1, DrapedMode = 2;

	/// The ground under (or over) a point, looking along up: false where there is none
	public delegate bool Ground(Vector3 point, Vector3 up, out Vector3 onGround);

	/// Whether a mesh carries any ground mark
	public static bool HasMarks(Mesh mesh)
	{
		if (mesh == null)
		{
			return false;
		}

		List<Vector4> marks = new List<Vector4>();
		mesh.GetUVs(Channel, marks);
		foreach (Vector4 mark in marks)
		{
			if (mark.z > 0)
			{
				return true;
			}
		}

		return false;
	}

	/// The model's vertices with its marked ones moved to the ground: each takes, along the model's up, the distance from
	/// its anchor at the model's own level to the ground there. toWorld places the model (its origin standing where the
	/// model stands). Returns how far the farthest moved (m); fitted is the vertices themselves when none is marked
	public static float Fit(Vector3[] vertices, IList<Vector4> marks, Matrix4x4 toWorld, Ground ground, out Vector3[] fitted)
	{
		fitted = vertices;
		if (vertices == null || marks == null || ground == null || marks.Count == 0)
		{
			return 0;
		}

		Vector3 up = ((Vector3)toWorld.GetColumn(1)).normalized;
		float tall = Mathf.Max(1e-6f, ((Vector3)toWorld.GetColumn(1)).magnitude);
		// (a rooted piece's vertices share one anchor: the ground is asked once for each)
		Dictionary<Vector2, float> asked = new Dictionary<Vector2, float>();
		float farthest = 0;
		for (int i = 0; i < vertices.Length && i < marks.Count; i++)
		{
			if (marks[i].z <= 0)
			{
				continue;
			}

			Vector2 anchor = new Vector2(marks[i].x, marks[i].y);
			if (!asked.TryGetValue(anchor, out float rise))
			{
				Vector3 level = toWorld.MultiplyPoint3x4(new Vector3(anchor.x, 0, anchor.y));
				rise = ground(level, up, out Vector3 onGround) ? Vector3.Dot(onGround - level, up) : 0;
				asked[anchor] = rise;
			}

			if (rise == 0)
			{
				continue;
			}

			if (ReferenceEquals(fitted, vertices))
			{
				fitted = (Vector3[])vertices.Clone();
			}

			fitted[i].y += rise / tall;
			farthest = Mathf.Max(farthest, Mathf.Abs(rise));
		}

		return farthest;
	}

	/// How far a whole piece that stands on the ground by itself (a barrel beside a house) is moved along up to stand on
	/// the ground under it, from where its building's level put it: 0 where there is no ground, or the ground is farther
	/// off than most (cut or banked by something else)
	public static float Drop(Vector3 level, Vector3 up, Ground ground, float most)
	{
		if (ground == null || !ground(level, up, out Vector3 onGround))
		{
			return 0;
		}

		float rise = Vector3.Dot(onGround - level, up);
		return Mathf.Abs(rise) <= most ? rise : 0;
	}

	private static readonly RaycastHit[] Hits = new RaycastHit[16];

	/// The ground as the scene's colliders have it: the nearest surface on the layers given under or over the point,
	/// within reach, that is not part of the thing asking (self and its children)
	public static Ground Colliders(LayerMask layers, Transform self, float reach = 500)
	{
		return (Vector3 point, Vector3 up, out Vector3 onGround) =>
		{
			onGround = point;
			int count = Physics.RaycastNonAlloc(point + up * reach, -up, Hits, 2 * reach, layers, QueryTriggerInteraction.Ignore);
			float nearest = float.MaxValue;
			for (int i = 0; i < count; i++)
			{
				if (self != null && Hits[i].transform.IsChildOf(self))
				{
					continue;
				}

				// (the surface nearest the model's own level, not the first under the sky: a bridge overhead is not its ground)
				float off = Mathf.Abs(Hits[i].distance - reach);
				if (off < nearest)
				{
					nearest = off;
					onGround = Hits[i].point;
				}
			}

			return nearest < float.MaxValue;
		};
	}
}
