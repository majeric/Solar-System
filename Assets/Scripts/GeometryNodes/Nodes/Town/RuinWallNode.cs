using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Humble Abode's ruins (LandmarkRuins) along curves: a broken stone wall in pieces about Piece Length long, each
	/// a closed block from 0.5 m under the ground up to a top that wanders between low and Max Height, a piece
	/// missing now and then (Gap), the tops mossed. On a footprint's outline it is a building's foundation; on a
	/// circle with Tower, a round tower's stump broken off high on one side and low on the other, with a doorway.
	/// Rubble: points for fallen blocks, beside the gaps and on a tower's low side. Colliders: a turned box per piece up
	/// to its lower end's top, as LandmarkRuins had. Layer Mask limits which scene colliders count as the ground (the
	/// terrain's layer, not trees or buildings standing on it).
	[GeoNode("Town/Ruin Wall")]
	public class RuinWallNode : GeoNode
	{
		public static readonly Color StoneLight = new(0.67f, 0.65f, 0.60f);
		public static readonly Color StoneDark = new(0.50f, 0.49f, 0.45f);
		public static readonly Color Moss = new(0.36f, 0.45f, 0.24f);
		public static readonly Color Lichen = new(0.56f, 0.58f, 0.43f);

		public override void Define()
		{
			Setting("Break", "Wandering", "Wandering", "Tower");
			InGeometry("Curve");
			InGeometry("Ground");
			InFloat("Thickness", 0.8f);
			InFloat("Max Height", 2);
			InFloat("Gap", 0.2f);
			InFloat("Piece Length", 1.6f);
			InInt("Seed");
			InInt("Layer Mask", -1);
			InBool("Colliders", true);
			OutGeometry("Mesh");
			OutGeometry("Rubble");
		}

		public override void Run(NodeContext ctx)
		{
			var tower = ctx.Setting("Break") == "Tower";
			var thick = Mathf.Max(0.1f, ctx.Float("Thickness"));
			var hMax = Mathf.Max(0.2f, ctx.Float("Max Height"));
			var gap = Mathf.Clamp01(ctx.Float("Gap"));
			var pieceLength = Mathf.Max(0.3f, ctx.Float("Piece Length"));
			var seed = ctx.Int("Seed");
			var ground = new Sampler(ctx);
			var colliders = ctx.Bool("Colliders") ? new List<IColliderData>() : null;
			var w = new PrismWriter();
			var rubble = new PointCloud();
			var draw = 0;
			float R(float a, float b) => GeoRandom.Range(draw++, seed, a, b, 21);
			var curves = ctx.GeometryRead("Curve").Curves;
			for (var s = 0; curves != null && s < curves.SplineCount; s++)
			{
				var n = curves.SplineSize[s];
				var cyclic = curves.Cyclic[s];
				var pts = new List<Vector3>();
				for (var i = 0; i < n; i++) pts.Add(curves.Point(s, i));
				if (cyclic) pts.Add(pts[0]);
				var stone = Color.Lerp(StoneLight, StoneDark, R(0, 1));

				// A tower breaks towards one side: high there, low opposite, with rubble fallen on the low side
				var centre = Vector2.zero;
				foreach (var p in pts) centre += new Vector2(p.x, p.z);
				centre /= pts.Count;
				var breakAt = R(0, Mathf.PI * 2);
				var breakDir = new Vector2(Mathf.Cos(breakAt), Mathf.Sin(breakAt));
				var door = tower ? Mathf.FloorToInt(R(0, pts.Count - 1)) : -1;

				var h = R(0.3f, 1) * hMax;
				var joined = false;
				var lastTop = 0f;
				var piece = 0;
				for (var i = 0; i + 1 < pts.Count; i++)
				{
					var a = new Vector2(pts[i].x, pts[i].z);
					var b = new Vector2(pts[i + 1].x, pts[i + 1].z);
					var length = (b - a).magnitude;
					if (length < 1e-3f) continue;
					var dir = (b - a) / length;
					var pieces = tower ? 1 : Mathf.Max(1, Mathf.RoundToInt(length / pieceLength));
					// On a tower, chords lengthened a little so neighbouring pieces' corners meet
					var stretch = tower ? thick / 2 * Mathf.Tan(Mathf.PI / Mathf.Max(3, pts.Count - 1)) : 0;
					for (var k = 0; k < pieces; k++, piece++)
					{
						var p0 = a + dir * (length * k / pieces) - (k == 0 ? dir * stretch : Vector2.zero);
						var p1 = a + dir * (length * (k + 1) / pieces) + (k == pieces - 1 ? dir * stretch : Vector2.zero);
						var g0 = ground.Height(p0, pts[i].y);
						var g1 = ground.Height(p1, pts[i + 1].y);
						if (i == door || (!tower && R(0, 1) < gap))
						{
							joined = false;
							if (!tower && R(0, 1) < 0.6f) rubble.Add(Ground(ground, (p0 + p1) / 2 + new Vector2(dir.y, -dir.x) * R(-1.5f, 1.5f), pts[i].y));
							continue;
						}

						float top0, top1;
						if (tower)
						{
							top0 = g0 + TowerHeight(p0 - centre, breakDir, hMax) * R(0.8f, 1.1f);
							top1 = g1 + TowerHeight(p1 - centre, breakDir, hMax) * R(0.8f, 1.1f);
							if (joined) top0 = lastTop;
						}
						else
						{
							top0 = joined ? lastTop : g0 + h;
							h = Mathf.Clamp(h + R(-0.45f, 0.45f) * hMax, 0.15f, hMax);
							top1 = g1 + h;
						}

						Piece(w, p0, p1, thick, Mathf.Min(g0, g1) - 0.5f, top0, top1, Shade(stone, R(0.92f, 1.05f)), Mossed(stone, R(0, 1)));
						colliders?.Add(Box(p0, p1, thick, Mathf.Min(g0, g1) - 0.5f, Mathf.Min(top0, top1)));
						joined = true;
						lastTop = top1;
					}
				}

				if (tower)
				{
					var reach = 0f;
					foreach (var p in pts) reach = Mathf.Max(reach, (new Vector2(p.x, p.z) - centre).magnitude);
					var low = centre - breakDir * (reach + 2);
					var blocks = 4 + Mathf.FloorToInt(R(0, 5));
					for (var k = 0; k < blocks; k++) rubble.Add(Ground(ground, low + new Vector2(R(-3, 3), R(-3, 3)), pts[0].y));
				}
			}

			var mesh = new Geometry { Mesh = w.Finish(null) };
			if (colliders != null) mesh.Colliders.AddRange(colliders);
			ctx.Set("Mesh", mesh);
			ctx.Set("Rubble", new Geometry { Points = rubble });
		}

		/// A tower's height at a point on its ring: 0.4 m on the low side up to hMax on the side it broke towards
		public static float TowerHeight(Vector2 fromCentre, Vector2 breakDir, float hMax)
		{
			var cos = Vector2.Dot(fromCentre.normalized, breakDir);
			return Mathf.Lerp(0.4f, hMax, Mathf.Pow(0.5f + 0.5f * cos, 1.5f));
		}

		private static Vector3 Ground(Sampler ground, Vector2 p, float fallback) => new(p.x, ground.Height(p, fallback), p.y);

		/// A piece's collider: a box turned along it, from its foot to the lower of its ends' tops
		private static BoxColliderData Box(Vector2 p0, Vector2 p1, float thick, float foot, float top)
		{
			var mid = (p0 + p1) / 2;
			var dir = p1 - p0;
			return new BoxColliderData
			{
				Centre = new Vector3(mid.x, (foot + top) / 2, mid.y), Rotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)),
				Size = new Vector3(thick, Mathf.Max(0.1f, top - foot), dir.magnitude),
			};
		}

		/// The ground's height, as Way's GroundSampler reads it (the Ground mesh, else the scene's colliders along the
		/// graph's down, else the curve's own height), but only colliders on Layer Mask's layers
		private sealed class Sampler
		{
			private readonly ProximityTree _tree;
			private readonly bool _scene;
			private readonly Matrix4x4 _toWorld;
			private readonly Matrix4x4 _toLocal;
			private readonly int _mask;
			private readonly GraphEvaluator _evaluator;

			public Sampler(NodeContext ctx)
			{
				_evaluator = ctx.Evaluator;
				_mask = ctx.Int("Layer Mask");
				var ground = ctx.GeometryRead("Ground");
				if (ground.Mesh != null && ground.Mesh.FaceCount > 0)
				{
					var prims = new ProximityPrimitives();
					prims.AddFaces(ground.Mesh);
					_tree = new ProximityTree(prims);
				}

				_scene = _tree == null && !ctx.IsConnected("Ground");
				_toWorld = ctx.Evaluator?.LocalToWorld ?? Matrix4x4.identity;
				_toLocal = _toWorld.inverse;
			}

			public float Height(Vector2 p, float fallback)
			{
				if (_tree == null && !_scene) return fallback;
				_evaluator?.CheckBudget();
				return FoundationNode.Ground(p, 500, _tree, _toWorld, _toLocal, _mask, out var y) ? y : fallback;
			}
		}

		private static Color Shade(Color c, float f) => new(c.r * f, c.g * f, c.b * f);

		private static Color Mossed(Color stone, float r) => r < 0.3f ? Color.Lerp(stone, Lichen, 0.5f) : Color.Lerp(stone, Moss, 0.35f + 0.55f * r);

		/// A closed block from p0 to p1, thick across, from foot up to a top sloping from top0 to top1, mossed on top
		private static void Piece(PrismWriter w, Vector2 p0, Vector2 p1, float thick, float foot, float top0, float top1, Color stone, Color moss)
		{
			var dir = (p1 - p0).normalized;
			var side = new Vector2(dir.y, -dir.x) * thick / 2;
			Vector3 P(Vector2 p, float y) => new(p.x, y, p.y);
			var b = new[] { P(p0 + side, foot), P(p1 + side, foot), P(p1 - side, foot), P(p0 - side, foot) };
			var t = new[] { P(p0 + side, top0), P(p1 + side, top1), P(p1 - side, top1), P(p0 - side, top0) };
			var along = new Vector3(dir.x, 0, dir.y);
			var across = new Vector3(side.x, 0, side.y);
			w.Polygon(b, Vector3.down, stone);
			w.Polygon(t, Vector3.up, moss);
			w.Polygon(new[] { b[0], b[1], t[1], t[0] }, across, stone);
			w.Polygon(new[] { b[2], b[3], t[3], t[2] }, -across, stone);
			w.Polygon(new[] { b[1], b[2], t[2], t[1] }, along, stone);
			w.Polygon(new[] { b[3], b[0], t[0], t[3] }, -along, stone);
		}
	}
}
