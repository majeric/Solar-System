using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Stands a building on uneven ground, the way Fair Weather's generator does: samples the ground under the
	/// footprint (its outline, points along its edges and a grid inside), puts the building's base on the highest
	/// point and fills a stone plinth from just below the lowest point up to it. The low point is read under the
	/// plinth's own outline (Margin out from the footprint), so on a slope its outer edge doesn't float either. The ground is a mesh in the graph
	/// (Ground connected), else the evaluation-wide ground (GroundContext) when one is set, else the scene's colliders
	/// (a Unity Terrain, a planet), cast along the graph's own down: the renderer's, which on a planet points at its centre.
	[GeoNode("Building/Foundation")]
	public class FoundationNode : GeoNode
	{
		public static readonly Color Stone = new(0.62f, 0.60f, 0.56f);

		public override void Define()
		{
			InGeometry("Footprint");
			InGeometry("Ground");
			InFloat("Spacing", 2);
			InFloat("Ray Height", 100);
			InInt("Layer Mask", -1);
			InFloat("Margin", 0.4f);
			InFloat("Below", 0.3f);
			InColor("Color", Stone);
			OutGeometry("Mesh");
			Out("Base Height", ValueKind.Float);
			Out("Low", ValueKind.Float);
			Out("Is Hit", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var outlines = BuildingOps.Outlines(ctx.GeometryRead("Footprint"));
			var spacing = Mathf.Max(0.25f, ctx.Float("Spacing"));
			var rayHeight = Mathf.Max(0.1f, ctx.Float("Ray Height"));
			ProximityTree tree = GroundTree(ctx);

			var toWorld = ctx.Evaluator?.LocalToWorld ?? Matrix4x4.identity;
			var toLocal = toWorld.inverse;
			var mask = ctx.Int("Layer Mask");
			var margin = Mathf.Max(0, ctx.Float("Margin"));
			var high = float.MinValue;
			var low = float.MaxValue;
			var hits = 0;
			foreach (var poly in outlines)
			{
				foreach (var p in Samples(poly, spacing))
				{
					if (!Ground(p, rayHeight, tree, toWorld, toLocal, mask, out var y))
					{
						continue;
					}
					hits++;
					high = Mathf.Max(high, y);
					low = Mathf.Min(low, y);
				}

				// The plinth stands Margin out: its outline's ground counts for the low point only
				if (hits == 0 || margin <= 0)
				{
					continue;
				}
				var outer = BuildingOps.Inset(poly, -margin);
				for (var i = 0; i < outer.Count; i++)
				{
					var a = outer[i];
					var b = outer[(i + 1) % outer.Count];
					var steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / spacing));
					for (var k = 0; k < steps; k++)
					{
						if (Ground(Vector2.Lerp(a, b, k / (float)steps), rayHeight, tree, toWorld, toLocal, mask, out var y))
						{
							low = Mathf.Min(low, y);
						}
					}
				}
			}

			var w = new PrismWriter();
			if (hits == 0)
			{
				// No ground found (a model baked on its own, Ada3DBake): stand on the footprint's own height, the plinth reaching Below
				// under it, so wherever the model is later stood it meets falling ground as it would have met the ground read here
				high = low = FootprintHeight(ctx.GeometryRead("Footprint"));
			}

			if (hits > 0 || ctx.Float("Below") > 0)
			{
				var colour = ctx.Color("Color");
				var bottom = low - Mathf.Max(0, ctx.Float("Below"));
				// The plinth's top sits a little above the base, hidden inside the first floor's rim; closed underneath too,
				// so it is a solid (for a Boolean, and for the tests that look down through it)
				foreach (var poly in outlines)
				{
					w.Prism(BuildingOps.Inset(poly, -margin), bottom, high + 0.05f, colour, colour, colour);
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Base Height", high);
			ctx.Set("Low", low);
			ctx.Set("Is Hit", hits > 0);
		}

		/// The context name of the evaluation-wide ground: a Geometry set by a Set Context node of this name, or by the
		/// caller on GraphEvaluator.Context, that every node standing things on the ground reads when its own Ground
		/// input is empty, before falling back to the scene's colliders. A streamed place passes its planned ground this
		/// way, so nothing casts at a planet's coarse collider or needs the main thread.
		public const string GroundContext = "Ground";

		private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MeshData, ProximityTree> SharedTrees = new();

		/// The ground to sample, as a tree: the Ground input when it has faces, else the evaluation-wide ground when one
		/// is set (its tree built once and shared by every node reading it), else null for the scene's colliders
		public static ProximityTree GroundTree(NodeContext ctx, string port = "Ground")
		{
			Geometry ground = ctx.GeometryRead(port);
			if (ground.Mesh != null && ground.Mesh.FaceCount > 0)
			{
				ProximityPrimitives prims = new ProximityPrimitives();
				prims.AddFaces(ground.Mesh);
				return new ProximityTree(prims);
			}

			if (ctx.ReadContext(GroundContext, out bool set) is not Geometry shared || !set || shared.Mesh == null || shared.Mesh.FaceCount == 0)
			{
				return null;
			}
			return SharedTrees.GetValue(shared.Mesh, mesh =>
			{
				ProximityPrimitives prims = new ProximityPrimitives();
				prims.AddFaces(mesh);
				return new ProximityTree(prims);
			});
		}

		/// The outline's points, points every spacing along its edges, and a grid inside it
		public static List<Vector2> Samples(List<Vector2> poly, float spacing)
		{
			var list = new List<Vector2>();
			var min = poly[0];
			var max = poly[0];
			for (var i = 0; i < poly.Count; i++)
			{
				var a = poly[i];
				var b = poly[(i + 1) % poly.Count];
				min = Vector2.Min(min, a);
				max = Vector2.Max(max, a);
				var steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / spacing));
				for (var k = 0; k < steps; k++)
				{
					list.Add(Vector2.Lerp(a, b, k / (float)steps));
				}
			}

			for (var x = min.x + spacing / 2; x < max.x; x += spacing)
			{
				for (var z = min.y + spacing / 2; z < max.y; z += spacing)
				{
					var p = new Vector2(x, z);
					if (RegionOps.Contains(poly, p))
					{
						list.Add(p);
					}
				}
			}

			return list;
		}

		/// The ground's height under p: on the tree when there is one, else the scene's colliders along the graph's down
		public static bool Ground(Vector2 p, float rayHeight, ProximityTree tree, Matrix4x4 toWorld, Matrix4x4 toLocal, int mask, out float y)
		{
			var origin = new Vector3(p.x, rayHeight, p.y);
			y = 0;
			if (tree != null)
			{
				if (!tree.Raycast(origin, Vector3.down, rayHeight * 2, out var hit))
				{
					return false;
				}
				y = hit.Point.y;
				return true;
			}

			// The scene's colliders: on the main thread only (a worker's evaluation runs this node there)
			MainThread.Require();
			var worldOrigin = toWorld.MultiplyPoint3x4(origin);
			var worldRay = toWorld.MultiplyVector(Vector3.down * rayHeight * 2);
			if (!Physics.Raycast(worldOrigin, worldRay.normalized, out var world, worldRay.magnitude, mask, QueryTriggerInteraction.Ignore))
			{
				return false;
			}
			y = toLocal.MultiplyPoint3x4(world.point).y;
			return true;
		}

		private static float FootprintHeight(Geometry footprint)
		{
			var c = footprint.Curves;
			return c != null && c.PointCount > 0 ? c.Positions[0].y : 0;
		}
	}
}
