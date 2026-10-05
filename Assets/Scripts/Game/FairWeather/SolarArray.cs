using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Fair Weather's giant solar array: a sunflower of photovoltaic petals on a long mast off the hub's shaded end.
	/// The mast spins with the station; at its tip a despun elbow (a platform turning against the spin, as real
	/// spinning spacecraft carry their antennas) holds a boom out towards the sun, and the flower head on the boom's
	/// end always faces the sun. The boom meets the back of the head, so the mast never crosses the petals, and the
	/// head sits beyond the hub's end where its shadow falls away from the ring. Built in code; visual only (no
	/// colliders), so it changes nothing about the station's physics.
	[RequireComponent(typeof(SpinHabitat))]
	public class SolarArray : MonoBehaviour
	{
		[Tooltip("Where the mast leaves the hub, along the spin axis (m, station space)")]
		public float mastStart = -440;
		[Tooltip("The mast's tip, along the spin axis (m, station space)")]
		public float mastTip = -1400;
		public float mastRadius = 9;
		[Tooltip("From the elbow on the mast's tip out to the back of the flower head, towards the sun")]
		public float boomLength = 360;
		public int petals = 24;
		public float innerRadius = 70;
		public float outerRadius = 720;
		[Tooltip("How far the petal tips curl forward, towards the sun, like a sunflower's cup")]
		public float cup = 70;
		[Tooltip("Photovoltaic cells: deep blue glass")]
		public Material panel;
		[Tooltip("The white frames, spines, mast and boom")]
		public Material frame;

		[Tooltip("How far the flower is open: 0 folded shut into a bud, 1 open to the sun. Restoring it is to be a puzzle")]
		[Range(0, 1)] public float openness = 1;
		[Tooltip("How long a full open or close takes, seconds")]
		public float foldTime = 40;

		private SolarFlower _flower;
		private float _target = -1;
		private Transform _sun;
		private Transform _elbow;
		private Transform _head;

		private void Start()
		{
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyType == CelestialBody.BodyType.Sun)
				{
					_sun = body.transform;
				}
			}

			Transform root = new GameObject("Solar Array").transform;
			root.SetParent(transform, false);
			Part("Mast", root, BuildMast(mastStart, mastTip, mastRadius));
			_elbow = Part("Elbow", root, BuildElbow(mastRadius));
			_flower = new SolarFlower(root, "Flower Head", boomLength, petals, innerRadius, outerRadius, cup, frame, panel);
			_head = _flower.Head;
			_flower.SetOpenness(openness);
			LateUpdate();
		}

		private Transform Part(string name, Transform parent, Mesh mesh)
		{
			GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
			go.transform.SetParent(parent, false);
			go.GetComponent<MeshFilter>().sharedMesh = mesh;
			go.GetComponent<MeshRenderer>().sharedMaterials = new[] { frame, panel };
			return go.transform;
		}

		/// Starts the flower opening (true) or closing, over foldTime
		public void Fold(bool open) => _target = open ? 1 : 0;

		/// Turn the elbow against the spin and point the flower head at the sun
		private void LateUpdate()
		{
			if (_flower != null)
			{
				if (_target >= 0)
				{
					openness = Mathf.MoveTowards(openness, _target, Time.deltaTime / Mathf.Max(0.1f, foldTime));
				}
				_flower.SetOpenness(openness);
			}

			if (!_sun || !_head)
			{
				return;
			}
			Vector3 axis = transform.up;
			Vector3 tip = transform.TransformPoint(0, mastTip, 0);
			Vector3 toSun = (_sun.position - tip).normalized;
			Vector3 level = Vector3.ProjectOnPlane(toSun, axis);
			if (level.sqrMagnitude < 1e-6f)
			{
				level = Vector3.ProjectOnPlane(transform.forward, axis);
			}

			// The elbow turns only about the axis: its forward is the sun's bearing round the axis
			_elbow.SetPositionAndRotation(tip, Quaternion.LookRotation(level.normalized, axis));
			// The head faces the sun (its +z), hinged on the elbow's level line so it never rolls
			_head.SetPositionAndRotation(tip + toSun * boomLength, Quaternion.LookRotation(toSun, axis));
		}

		// -------------------------------------------------------------------------------------------------------
		// Meshes. Submesh 0 is the white frame, submesh 1 the photovoltaic glass.

		private class Builder
		{
			private readonly List<Vector3> _v = new();
			private readonly List<Vector3> _n = new();
			private readonly List<Vector2> _uv = new();
			private readonly List<int>[] _t = { new(), new() };

			/// A quad, turned to face outward
			public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int sub, Vector2 uva = default,
				Vector2 uvb = default, Vector2 uvc = default, Vector2 uvd = default)
			{
				Vector3 normal = Vector3.Cross(b - a, c - a);
				if (normal.sqrMagnitude < 1e-12f)
				{
					normal = Vector3.Cross(c - a, d - a);
				}
				normal.Normalize();
				bool flip = Vector3.Dot(normal, outward) < 0;
				if (flip)
				{
					normal = -normal;
				}
				int i = _v.Count;
				_v.AddRange(new[] { a, b, c, d });
				_n.AddRange(new[] { normal, normal, normal, normal });
				_uv.AddRange(new[] { uva, uvb, uvc, uvd });
				_t[sub].AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
			}

			public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int sub)
			{
				Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
				bool flip = Vector3.Dot(normal, outward) < 0;
				if (flip)
				{
					normal = -normal;
				}
				int i = _v.Count;
				_v.AddRange(new[] { a, b, c });
				_n.AddRange(new[] { normal, normal, normal });
				_uv.AddRange(new[] { Vector2.zero, Vector2.zero, Vector2.zero });
				_t[sub].AddRange(flip ? new[] { i, i + 2, i + 1 } : new[] { i, i + 1, i + 2 });
			}

			/// A box from a to b, w wide along side and h thick along up
			public void Beam(Vector3 a, Vector3 b, float w, float h, Vector3 side, int sub = 0)
			{
				Vector3 along = (b - a).normalized;
				side = Vector3.ProjectOnPlane(side, along).normalized;
				Vector3 up = Vector3.Cross(along, side);
				Vector3 s = side * (w / 2);
				Vector3 u = up * (h / 2);
				Vector3[] c0 = { a - s - u, a + s - u, a + s + u, a - s + u };
				Vector3[] c1 = { b - s - u, b + s - u, b + s + u, b - s + u };
				Vector3 centre = (a + b) / 2;
				for (int k = 0; k < 4; k++)
				{
					int n = (k + 1) % 4;
					Quad(c0[k], c0[n], c1[n], c1[k], (c0[k] + c1[n]) / 2 - centre, sub);
				}

				Quad(c0[0], c0[1], c0[2], c0[3], -along, sub);
				Quad(c1[0], c1[1], c1[2], c1[3], along, sub);
			}

			/// A faceted cylinder along axis from basePoint, radius r, length h, capped
			public void Cylinder(Vector3 basePoint, Vector3 axis, float r, float h, int sides, int sub = 0)
			{
				Vector3 t = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
				Vector3 b = Vector3.Cross(axis, t);
				Vector3 top = basePoint + axis * h;
				for (int k = 0; k < sides; k++)
				{
					float a0 = 2 * Mathf.PI * k / sides;
					float a1 = 2 * Mathf.PI * (k + 1) / sides;
					Vector3 d0 = (t * Mathf.Cos(a0) + b * Mathf.Sin(a0)) * r;
					Vector3 d1 = (t * Mathf.Cos(a1) + b * Mathf.Sin(a1)) * r;
					Quad(basePoint + d0, top + d0, top + d1, basePoint + d1, d0 + d1, sub);
					Tri(basePoint, basePoint + d0, basePoint + d1, -axis, sub);
					Tri(top, top + d0, top + d1, axis, sub);
				}
			}

			public Mesh Mesh(string name)
			{
				Mesh mesh = new Mesh { name = name, subMeshCount = 2 };
				mesh.indexFormat = _v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
				mesh.SetVertices(_v);
				mesh.SetNormals(_n);
				mesh.SetUVs(0, _uv);
				mesh.SetTriangles(_t[0], 0);
				mesh.SetTriangles(_t[1], 1);
				mesh.RecalculateBounds();
				return mesh;
			}
		}

		/// The mast, in station space: a spindle down the spin axis with collars along it
		public static Mesh BuildMast(float mastStart, float mastTip, float mastRadius)
		{
			Builder b = new Builder();
			float length = mastStart - mastTip;
			b.Cylinder(new Vector3(0, mastStart + 20, 0), Vector3.down, mastRadius, length - 20, 12);
			b.Cylinder(new Vector3(0, mastStart + 20, 0), Vector3.down, mastRadius * 2.4f, 40, 12);
			for (int k = 1; k <= 6; k++)
			{
				b.Cylinder(new Vector3(0, mastStart - length * k / 7 + 4, 0), Vector3.down, mastRadius * 1.6f, 8, 12);
			}

			return b.Mesh("Solar Mast");
		}

		/// The despun elbow, about the mast's tip: a drum on the mast, and a fork holding the boom's hinge
		public static Mesh BuildElbow(float mastRadius)
		{
			Builder b = new Builder();
			b.Cylinder(new Vector3(0, 30, 0), Vector3.down, mastRadius * 2.6f, 60, 16);
			foreach (float side in new[] { -1f, 1f })
			{
				b.Beam(new Vector3(side * 20, 0, 0), new Vector3(side * 20, 0, 40), 6, 20, Vector3.right);
			}

			return b.Mesh("Solar Elbow");
		}

		/// The petals' curl forward towards the sun, at a distance from the head's centre
		private static float Cup(float r, float innerRadius, float outerRadius, float cup) =>
			cup * Mathf.Pow(Mathf.InverseLerp(innerRadius, outerRadius, r), 2);

		/// The flower head's hub, in its own space: facing +z (the sun), the boom reaching back from its centre to the
		/// elbow, and the drum the petals are hinged on
		public static Mesh BuildHub(float boomLength, float innerRadius)
		{
			Builder b = new Builder();
			b.Beam(new Vector3(0, 0, -30), new Vector3(0, 0, -boomLength + 20), 14, 14, Vector3.right);
			b.Cylinder(new Vector3(0, 0, -30), Vector3.forward, innerRadius * 0.7f, 36, 16);
			return b.Mesh("Solar Hub");
		}

		/// One petal, in its own space: hinged at its root (the origin), reaching out along +x, facing +z. Every petal is
		/// this mesh, placed and turned by SolarFlower, so they can fold
		public static Mesh BuildPetal(int petals, float innerRadius, float outerRadius, float cup)
		{
			Builder b = new Builder();
			const int steps = 10;
			float slice = 2 * Mathf.PI / petals;
			Vector3 dir = Vector3.right;
			Vector3 side = Vector3.up;
			Vector3 root = dir * innerRadius;
			// Half-width along the petal: narrow at the root, widest two-thirds out, a rounded point at the tip
			float Half(float t) => Mathf.Lerp(8, outerRadius * slice * 0.42f, Mathf.Sin(Mathf.Min(1, t * 1.35f) * Mathf.PI / 2))
			                       * (t > 0.8f ? Mathf.Cos((t - 0.8f) / 0.2f * Mathf.PI / 2 * 0.85f) : 1);
			for (int s = 0; s < steps; s++)
			{
				float t0 = (float)s / steps;
				float t1 = (float)(s + 1) / steps;
				float r0 = Mathf.Lerp(innerRadius, outerRadius, t0);
				float r1 = Mathf.Lerp(innerRadius, outerRadius, t1);
				float h0 = Half(t0);
				float h1 = Half(t1);
				Vector3 c0 = dir * r0 + Vector3.forward * Cup(r0, innerRadius, outerRadius, cup) - root;
				Vector3 c1 = dir * r1 + Vector3.forward * Cup(r1, innerRadius, outerRadius, cup) - root;
				// Cells: UVs in metres over 10 m cells, so the texture tiles the same on every panel
				float cells = 1 / 10f;
				Vector3[] front = new[] { c0 - side * h0, c0 + side * h0, c1 + side * h1, c1 - side * h1 };
				b.Quad(front[3], front[2], front[1], front[0], Vector3.forward, 1,
					new Vector2(-h1, r1) * cells, new Vector2(h1, r1) * cells, new Vector2(h0, r0) * cells, new Vector2(-h0, r0) * cells);
				// The white back, a little behind, and the petal's rim
				Vector3 back = Vector3.back * 2.5f;
				b.Quad(front[0] + back, front[1] + back, front[2] + back, front[3] + back, Vector3.back, 0);
				b.Quad(front[0], front[0] + back, front[3] + back, front[3], -side, 0);
				b.Quad(front[2], front[2] + back, front[1] + back, front[1], side, 0);
				// A white spine down the middle of the petal, like a leaf's vein, and a rib across every other step
				b.Beam(c0 + Vector3.forward * 0.8f, c1 + Vector3.forward * 0.8f, 3.5f, 2, side);
				if (s % 2 == 1)
				{
					b.Beam(front[3] + Vector3.forward * 0.6f, front[2] + Vector3.forward * 0.6f, 1.6f, 1.4f, dir);
				}
			}

			return b.Mesh("Solar Petal");
		}

		/// What only holds together with the flower fully open, in the head's space: the ring truss joining the petal tips
		/// and the stays from the boom out to every third petal
		public static Mesh BuildTruss(int petals, float innerRadius, float outerRadius, float cup)
		{
			Builder b = new Builder();
			float slice = 2 * Mathf.PI / petals;
			float mid = Mathf.Lerp(innerRadius, outerRadius, 0.55f);
			for (int p = 0; p < petals; p += 3)
			{
				Vector3 dir = new Vector3(Mathf.Cos(p * slice), Mathf.Sin(p * slice), 0);
				b.Beam(new Vector3(0, 0, -150), dir * mid + Vector3.forward * (Cup(mid, innerRadius, outerRadius, cup) - 3), 2.5f, 2.5f, new Vector3(-dir.y, dir.x, 0));
			}

			const int around = 96;
			for (int k = 0; k < around; k++)
			{
				float a0 = 2 * Mathf.PI * k / around;
				float a1 = 2 * Mathf.PI * (k + 1) / around;
				float r = outerRadius * 0.93f;
				float z = Cup(r, innerRadius, outerRadius, cup) - 1.5f;
				b.Beam(new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, z), new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, z), 3, 3,
					Vector3.forward);
			}

			return b.Mesh("Solar Truss");
		}
	}
}
