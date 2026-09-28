using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;

namespace FairWeather
{
	/// Fair Weather's raised ways, built when the scene loads from the generator's networks (a small JSON file): the
	/// monorail's beam and its arches over the canal, the station decks with their canopies, the station bridges, the
	/// footbridges, and the cities' skywalks with their stairs. One mesh per ring chunk, with a collider, all in one
	/// vertex-coloured material.
	[ExecuteAlways]
	public class FairWeatherStructures : MonoBehaviour
	{
		public TextAsset networks;
		public TextAsset heightGrid;
		public Material material;

		public Color concrete = new(0.93f, 0.92f, 0.89f);
		public Color track = new(0.72f, 0.74f, 0.78f);
		public Color deck = new(0.84f, 0.82f, 0.78f);
		public Color railing = new(0.62f, 0.78f, 0.86f, 0);
		public Color metal = new(0.35f, 0.37f, 0.40f);

		private readonly List<GameObject> _chunks = new();
		private readonly List<Mesh> _meshes = new();
		private RingGrid _height;

		private void OnEnable() => Build();
		private void OnDisable() => Clear();

		private void Clear()
		{
			foreach (var chunk in _chunks)
			{
				if (chunk) DestroyImmediate(chunk);
			}

			foreach (var mesh in _meshes)
			{
				if (mesh) DestroyImmediate(mesh);
			}

			_chunks.Clear();
			_meshes.Clear();
		}

		private float Ground(float s, float a) => _height?.Sample(s, a) ?? 0;

		public void Build()
		{
			Clear();
			var data = networks ? Networks.FromJson(networks.text) : null;
			if (data == null || !material) return;
			_height = heightGrid ? RingGrid.Load(heightGrid.bytes) : null;

			var kits = new MeshKit[RingSpace.Chunks];
			MeshKit Kit(float s) => kits[RingSpace.ChunkOf(s)] ??= new MeshKit();

			foreach (var route in data.routes.Where(r => r.elevated))
			{
				switch (route.kind)
				{
					case Kind.Monorail:
						Pieces(route, Kit, (kit, from, to) => kit.Sweep(route.points, -0.8f, 0.8f, -1.8f, 0, track, route.loop, false, null, from, to));
						break;
					case Kind.StationDeck:
						StationDeck(route, Kit(route.points[0].x));
						break;
					case Kind.PadDeck:
						PadDeck(route, Kit(route.points[0].x));
						break;
					case Kind.Skywalk when route.stairs:
						Stairs(route, Kit(route.points[0].x));
						break;
					default:
						Way(route, Kit);
						break;
				}
			}

			foreach (var s in data.arches) Arch(s, Kit(s));

			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				if (kits[c] == null || kits[c].Count == 0) continue;
				var mesh = kits[c].ToMesh($"Structures_{c:00}");
				_meshes.Add(mesh);
				var chunk = new GameObject($"Structures_{c:00}") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable, layer = gameObject.layer };
				chunk.transform.SetParent(transform, false);
				chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
				chunk.AddComponent<MeshRenderer>().sharedMaterial = material;
				chunk.AddComponent<MeshCollider>().sharedMesh = mesh;
				_chunks.Add(chunk);
			}
		}

		/// Splits a route's segments among the chunks they start in
		private static void Pieces(Networks.Route route, System.Func<float, MeshKit> kit, System.Action<MeshKit, int, int> sweep)
		{
			var n = route.loop ? route.points.Count : route.points.Count - 1;
			var start = 0;
			var chunk = RingSpace.ChunkOf(route.points[0].x);
			for (var k = 1; k <= n; k++)
			{
				var c = k < n ? RingSpace.ChunkOf(route.points[k].x) : -1;
				if (c == chunk) continue;
				sweep(kit(route.points[start].x), start, k);
				start = k;
				chunk = c;
			}
		}

		/// A walkway, ramp or footbridge: its deck, glass railings along both sides, and piers down to the ground
		private void Way(Networks.Route route, System.Func<float, MeshKit> kit)
		{
			var half = route.width / 2;
			Pieces(route, kit, (k, from, to) =>
			{
				k.Sweep(route.points, -half, half, -0.5f, 0, deck, route.loop, true, null, from, to);
				k.Sweep(route.points, -half, -half + 0.08f, 0, 1.1f, railing, route.loop, true, null, from, to);
				k.Sweep(route.points, half - 0.08f, half, 0, 1.1f, railing, route.loop, true, null, from, to);
				k.Sweep(route.points, -half - 0.05f, -half + 0.1f, 1.1f, 1.18f, metal, route.loop, true, null, from, to);
				k.Sweep(route.points, half - 0.1f, half + 0.05f, 1.1f, 1.18f, metal, route.loop, true, null, from, to);
				if (route.kind is Kind.StationBridge or Kind.Skywalk or Kind.Footbridge)
				{
					k.Sweep(route.points, -half + 0.1f, -half + 0.16f, 1.02f, 1.1f, TownGrammar.Lantern, route.loop, true, null, from, to, 0);
					k.Sweep(route.points, half - 0.16f, half - 0.1f, 1.02f, 1.1f, TownGrammar.Lantern, route.loop, true, null, from, to, 0);
				}
			});

			if (route.kind == Kind.Footbridge) return;

			// Piers every dozen metres or so, where the deck stands clear of the ground (not over the canal)
			var spacing = route.kind == Kind.Skywalk ? 15f : 12f;
			var travelled = spacing / 2;
			var count = route.loop ? route.points.Count : route.points.Count - 1;
			for (var k = 0; k < count; k++)
			{
				var p0 = route.points[k];
				var p1 = route.points[(k + 1) % route.points.Count];
				var length = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y).magnitude;
				while (travelled < length)
				{
					var t = travelled / length;
					var s = p0.x + RingSpace.Delta(p0.x, p1.x) * t;
					var a = Mathf.Lerp(p0.y, p1.y, t);
					var h = Mathf.Lerp(p0.z, p1.z, t);
					var ground = Ground(s, a);
					if (h - ground > 2 && Mathf.Abs(a) > RingSpace.CanalHalfWidth + 1)
					{
						kit(s).Post(s, a, ground - 0.5f, h - 0.5f, route.kind == Kind.Skywalk ? 0.7f : 0.8f, concrete);
					}

					travelled += spacing;
				}

				travelled -= length;
			}
		}

		/// A station over the canal: the platform deck round the monorail, glass screens at its edges, columns up to
		/// the landing pad that is its roof. Lit: strips along the platform's edges and under the screens' rails,
		/// glowing at night
		private void StationDeck(Networks.Route route, MeshKit kit)
		{
			var half = route.width / 2;
			var points = route.points;
			kit.Sweep(points, -half, half, -0.8f, 0, deck, false);
			kit.Sweep(points, -half, -half + 0.1f, 0, 1.2f, railing, false);
			kit.Sweep(points, half - 0.1f, half, 0, 1.2f, railing, false);
			kit.Sweep(points, -half + 0.1f, -half + 0.35f, 0, 0.06f, TownGrammar.Lantern, false, true, null, 0, -1, 0);
			kit.Sweep(points, half - 0.35f, half - 0.1f, 0, 0.06f, TownGrammar.Lantern, false, true, null, 0, -1, 0);
			kit.Sweep(points, -half - 0.05f, -half + 0.15f, 1.1f, 1.2f, TownGrammar.Lantern, false, true, null, 0, -1, 0);
			kit.Sweep(points, half - 0.15f, half + 0.05f, 1.1f, 1.2f, TownGrammar.Lantern, false, true, null, 0, -1, 0);
			var top = Networks.PadHeight - 1.2f;
			var s0 = points[0].x;
			var length = RingSpace.Delta(s0, points[^1].x);
			for (var d = 6f; d < length - 4; d += 12)
			{
				foreach (var a in new[] { -half + 2.5f, half - 2.5f })
				{
					kit.Post(s0 + d, a, points[0].z, top, 0.5f, concrete);
				}
			}
		}

		/// A landing pad on a station's roof: a round white deck with a raised rim, a cyan landing ring, lights round
		/// its edge and panels under it that glow at night; columns down to the platform (over the canal) or the
		/// ground
		private void PadDeck(Networks.Route route, MeshKit kit)
		{
			var c = route.points[0];
			var r = route.width / 2;
			const int n = 32;
			var ring = new List<Vector3>();
			var mark = new List<Vector3>();
			for (var k = 0; k < n; k++)
			{
				var angle = 2 * Mathf.PI * k / n;
				ring.Add(new Vector3(c.x + Mathf.Cos(angle) * r, c.y + Mathf.Sin(angle) * r, c.z));
				mark.Add(new Vector3(c.x + Mathf.Cos(angle) * r * 0.62f, c.y + Mathf.Sin(angle) * r * 0.62f, c.z));
			}

			var centre = RingSpace.ToLocal(c.x, c.y, c.z);
			var below = RingSpace.ToLocal(c.x, c.y, c.z - 1.2f);
			var up = RingSpace.Up(c.x);
			for (var k = 0; k < n; k++)
			{
				var p0 = ring[k];
				var p1 = ring[(k + 1) % n];
				kit.Triangle(centre, RingSpace.ToLocal(p0.x, p0.y, p0.z), RingSpace.ToLocal(p1.x, p1.y, p1.z), up, deck);
				kit.Triangle(below, RingSpace.ToLocal(p0.x, p0.y, p0.z - 1.2f), RingSpace.ToLocal(p1.x, p1.y, p1.z - 1.2f), -up, concrete);
				// Light panels under the deck, lighting the platform below
				if (k % 2 == 0)
				{
					var q0 = Vector3.Lerp(new Vector3(c.x, c.y, c.z), p0, 0.35f);
					var q1 = Vector3.Lerp(new Vector3(c.x, c.y, c.z), p1, 0.35f);
					var q2 = Vector3.Lerp(new Vector3(c.x, c.y, c.z), p1, 0.55f);
					var q3 = Vector3.Lerp(new Vector3(c.x, c.y, c.z), p0, 0.55f);
					kit.Quad(RingSpace.ToLocal(q0.x, q0.y, q0.z - 1.25f), RingSpace.ToLocal(q1.x, q1.y, q1.z - 1.25f),
						RingSpace.ToLocal(q2.x, q2.y, q2.z - 1.25f), RingSpace.ToLocal(q3.x, q3.y, q3.z - 1.25f), -up, TownGrammar.Lantern, 0);
				}
			}

			kit.Sweep(ring, -0.1f, 1.2f, -1.2f, 0.5f, concrete, true);
			kit.Sweep(mark, -0.6f, 0.6f, 0, 0.03f, TownGrammar.Accent, true);
			for (var k = 0; k < n; k += 4)
			{
				var p = ring[k];
				kit.Post(p.x, p.y, p.z + 0.5f, p.z + 0.8f, 0.5f, TownGrammar.Lantern, 0);
			}

			// On a station's roof the platform's columns carry it; a pad on the ground stands on its own
			if (c.z > 6) return;
			for (var k = 0; k <= 6; k++)
			{
				var angle = 2 * Mathf.PI * k / 6;
				var rr = k == 6 ? 0 : r * 0.6f;
				var s = c.x + Mathf.Cos(angle) * rr;
				var a = c.y + Mathf.Sin(angle) * rr;
				kit.Post(s, a, Ground(s, a) - 0.5f, c.z - 1.2f, 1.4f, concrete);
			}
		}

		/// Stairs from a skywalk down to the ground: steps between two stringers
		private void Stairs(Networks.Route route, MeshKit kit)
		{
			var top = route.points[0];
			var foot = route.points[^1];
			var rise = top.z - foot.z;
			var steps = Mathf.Max(2, Mathf.CeilToInt(rise / 0.18f));
			var half = route.width / 2;
			for (var k = 0; k < steps; k++)
			{
				var t0 = (float)k / steps;
				var t1 = (float)(k + 1) / steps;
				var h = Mathf.Lerp(top.z, foot.z, t1);
				var line = new List<Vector3>
				{
					new(top.x + RingSpace.Delta(top.x, foot.x) * t0, Mathf.Lerp(top.y, foot.y, t0), h),
					new(top.x + RingSpace.Delta(top.x, foot.x) * t1, Mathf.Lerp(top.y, foot.y, t1), h),
				};
				kit.Sweep(line, -half, half, -0.12f, 0.06f, deck, false);
			}

			kit.Sweep(route.points, -half - 0.12f, -half, -0.3f, 1.0f, concrete, false);
			kit.Sweep(route.points, half, half + 0.12f, -0.3f, 1.0f, concrete, false);
		}

		/// An arch over the canal from quay to quay, carrying the monorail's beam at its crown
		private void Arch(float s, MeshKit kit)
		{
			const float span = RingSpace.CanalHalfWidth + 1.5f;
			var crown = Networks.MonorailHeight - 1.8f;
			var points = new List<Vector3>();
			for (var k = 0; k <= 20; k++)
			{
				var theta = Mathf.PI * k / 20;
				points.Add(new Vector3(s, -span * Mathf.Cos(theta), crown * Mathf.Pow(Mathf.Max(0, Mathf.Sin(theta)), 0.6f)));
			}

			kit.Sweep(points, -0.6f, 0.6f, -1.0f, 0, concrete, false, true, RingSpace.Along(s));
		}
	}
}
