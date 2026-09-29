using System.Collections.Generic;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;

namespace FairWeather
{
	/// Fair Weather's ground paths built as decks rather than painted on: every paved way on the ground (streets,
	/// walkways, lanes, tracks, paths) swept as a low deck a hand's breadth above the terrain and following it, with a
	/// bevelled edge down into the grass and a round end. The decks use the terrain's own material, vertex colours and
	/// ring coordinates, so they carry the same dappled path texturing; and because that texturing is worked out from
	/// where a point is on the ring, not from which deck it belongs to, decks that overlap at a junction or crossing
	/// show one seamless surface. Visual only (the ground's collider is unchanged, and the deck is too low to matter
	/// underfoot); hidden beyond the terrain's detailed levels, where the painted paths below take over.
	[ExecuteAlways]
	[RequireComponent(typeof(FairWeatherTerrain))]
	public class FairWeatherPaths : MonoBehaviour
	{
		public TextAsset networks;
		[Tooltip("The buildings (for the short paths out from their doors)")]
		public TextAsset buildings;
		[Tooltip("How far the deck's top stands above the ground")]
		public float deckHeight = 0.1f;
		[Tooltip("How far the bevelled edge reaches out beyond the deck's width, and down into the ground")]
		public float bevel = 0.25f;
		[Tooltip("Spacing of the deck's cross-sections along a path, so it follows the ground")]
		public float step = 1.5f;

		private FairWeatherTerrain _terrain;
		private readonly List<GameObject> _chunks = new();
		private readonly List<Mesh> _meshes = new();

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

		private class Kit
		{
			public readonly List<Vector3> Vertices = new();
			public readonly List<Vector3> Normals = new();
			public readonly List<Color32> Colours = new();
			public readonly List<Vector3> Ring = new();
			public readonly List<Vector3> Ground = new();
			public readonly List<int> Triangles = new();
		}

		public void Build()
		{
			Clear();
			_terrain = GetComponent<FairWeatherTerrain>();
			var data = networks ? Networks.FromJson(networks.text) : null;
			if (data == null || !_terrain || !_terrain.GroundMaterial) return;

			var kits = new Kit[RingSpace.Chunks];
			var routes = new List<Networks.Route>(data.routes);
			var built = buildings ? Buildings.FromJson(buildings.text) : null;
			if (built?.paths != null) routes.AddRange(built.paths);
			foreach (var route in routes)
			{
				if (route.elevated || !Networks.Paved(route.kind) || route.points.Count < 2) continue;
				var weight = route.kind is Kind.Walkway or Kind.MainStreet or Kind.Street or Kind.Close ? 0.8f : 1f;
				var line = Resample(route.points, route.loop);
				var half = route.width / 2;
				Deck(kits, line, half, weight, route.loop);
				if (!route.loop)
				{
					Cap(kits, line[0], line[0] - line[1], half, weight);
					var end = route.endCircle > 0 ? Mathf.Max(route.endCircle, half) : half;
					Cap(kits, line[^1], line[^1] - line[^2], end, weight, route.endCircle > 0);
				}
			}

			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				var kit = kits[c];
				if (kit == null || kit.Triangles.Count == 0) continue;
				var mesh = new Mesh { name = $"Paths_{c:00}", hideFlags = HideFlags.DontSave };
				mesh.indexFormat = kit.Vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
				mesh.SetVertices(kit.Vertices);
				mesh.SetNormals(kit.Normals);
				mesh.SetColors(kit.Colours);
				mesh.SetUVs(0, kit.Ring);
				mesh.SetUVs(1, kit.Ground);
				mesh.SetTriangles(kit.Triangles, 0);
				mesh.RecalculateBounds();
				_meshes.Add(mesh);

				var chunk = new GameObject($"Paths_{c:00}") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable, layer = gameObject.layer };
				chunk.transform.SetParent(transform, false);
				chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
				var meshRenderer = chunk.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterial = _terrain.GroundMaterial;
				var group = chunk.AddComponent<LODGroup>();
				group.SetLODs(new[] { new LOD(_terrain.DetailHeight, new Renderer[] { meshRenderer }) });
				group.RecalculateBounds();
				_chunks.Add(chunk);
			}
		}

		/// The route's points every step metres or so, in (s, a), with s unwrapped along the way
		private List<Vector2> Resample(List<Vector3> points, bool loop)
		{
			var line = new List<Vector2>();
			var n = loop ? points.Count : points.Count - 1;
			var s = points[0].x;
			for (var k = 0; k < n; k++)
			{
				var p0 = points[k];
				var p1 = points[(k + 1) % points.Count];
				var ds = RingSpace.Delta(p0.x, p1.x);
				var da = p1.y - p0.y;
				var length = Mathf.Sqrt(ds * ds + da * da);
				var count = Mathf.Max(1, Mathf.CeilToInt(length / step));
				for (var i = 0; i < count; i++)
				{
					var t = (float)i / count;
					line.Add(new Vector2(s + ds * t, p0.y + da * t));
				}

				s += ds;
			}

			line.Add(loop ? line[0] + new Vector2(s - points[0].x, 0) : new Vector2(s, points[^1].y));
			return line;
		}

		private Kit KitAt(Kit[] kits, float s) => kits[RingSpace.ChunkOf(s)] ??= new Kit();

		private int Vertex(Kit kit, float s, float a, float lift, Vector3 normalTilt, float weight)
		{
			var ground = _terrain.Height(s, a);
			var colour = _terrain.Colour(s, a);
			colour.a = 0;   // painted ground, not natural
			kit.Vertices.Add(RingSpace.ToLocal(s, a, ground + lift));
			kit.Normals.Add(normalTilt);
			kit.Colours.Add(colour);
			kit.Ring.Add(new Vector3(RingSpace.Wrap(s), a, ground));
			kit.Ground.Add(new Vector3(weight, 0, 0));
			return kit.Vertices.Count - 1;
		}

		/// The deck along a resampled line: at each cross-section the outer bevel, the two top edges and the other
		/// bevel; quads between one section and the next
		private void Deck(Kit[] kits, List<Vector2> line, float half, float weight, bool loop)
		{
			for (var k = 0; k < line.Count - 1; k++)
			{
				var kit = KitAt(kits, line[k].x);
				var first = Section(kit, line, k, half, weight);
				var second = Section(kit, line, k + 1, half, weight);
				for (var e = 0; e < 3; e++)
				{
					// Faces towards the spin axis (clockwise seen from above: across, then along)
					kit.Triangles.AddRange(new[] { first + e, second + e + 1, first + e + 1, first + e, second + e, second + e + 1 });
				}
			}
		}

		private int Section(Kit kit, List<Vector2> line, int k, float half, float weight)
		{
			var p = line[k];
			var prev = line[Mathf.Max(0, k - 1)];
			var next = line[Mathf.Min(line.Count - 1, k + 1)];
			var dir = (next - prev).normalized;
			var side = new Vector2(-dir.y, dir.x);
			var up = RingSpace.Up(p.x);
			var across = Vector3.up;   // +a in station space
			var along = RingSpace.Along(p.x);
			var sideLocal = (along * side.x + across * side.y).normalized;
			var slope = bevel / Mathf.Max(bevel, 0.05f);
			var left = Vertex(kit, p.x - side.x * (half + bevel), p.y - side.y * (half + bevel), -bevel, (up - sideLocal * slope).normalized, weight);
			Vertex(kit, p.x - side.x * half, p.y - side.y * half, deckHeight, up, weight);
			Vertex(kit, p.x + side.x * half, p.y + side.y * half, deckHeight, up, weight);
			Vertex(kit, p.x + side.x * (half + bevel), p.y + side.y * (half + bevel), -bevel, (up + sideLocal * slope).normalized, weight);
			return left;
		}

		/// A round end: a half disc (or a whole one, for a close's turning circle) with its bevel
		private void Cap(Kit[] kits, Vector2 centre, Vector2 outward, float radius, float weight, bool whole = false)
		{
			var kit = KitAt(kits, centre.x);
			outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector2.right;
			var side = new Vector2(-outward.y, outward.x);
			var up = RingSpace.Up(centre.x);
			var middle = Vertex(kit, centre.x, centre.y, deckHeight, up, weight);
			var n = whole ? 24 : 12;
			var span = whole ? 2 * Mathf.PI : Mathf.PI;
			int lastTop = -1, lastEdge = -1;
			for (var k = 0; k <= n; k++)
			{
				var angle = -span / 2 + span * k / n;
				var d = outward * Mathf.Cos(angle) + side * Mathf.Sin(angle);
				var dLocal = (RingSpace.Along(centre.x) * d.x + Vector3.up * d.y).normalized;
				var top = Vertex(kit, centre.x + d.x * radius, centre.y + d.y * radius, deckHeight, up, weight);
				var edge = Vertex(kit, centre.x + d.x * (radius + bevel), centre.y + d.y * (radius + bevel), -bevel, (up + dLocal).normalized, weight);
				if (k > 0)
				{
					kit.Triangles.AddRange(new[] { middle, top, lastTop });
					kit.Triangles.AddRange(new[] { lastTop, top, edge, lastTop, edge, lastEdge });
				}

				lastTop = top;
				lastEdge = edge;
			}
		}
	}
}
