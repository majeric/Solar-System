using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Fair Weather's ways swept along curves (FairWeatherPaths and FairWeatherStructures' numbers). Ground: a low
	/// deck following the ground, 0.1 m proud with a bevel down into it and round ends. Raised: a 0.5 m deck Height
	/// above the curve, glass railings with a cap rail, round landings where it turns sharply or where an end meets
	/// another of its ways, and piers down to the ground every Pier Spacing, slid up to 4 m to keep Clearance off
	/// Keep Clear's ways (off their edges, where they carry a width: WidthAttribute). Union makes the decks and landings one solid and opens the railings wherever another way's walking
	/// space crosses them, so a way joining from the side meets an opening, not a wall of glass. Openings: curves at
	/// their own heights (a Stairs flight's curve, whose top meets the deck) that open the railings where they arrive,
	/// Opening Width wide (0: 0.4 m wider than the way, so the cutter's sides aren't in the railing's outer glass and
	/// leave no sliver of cap rail). Layer Mask limits which scene colliders count as the ground (the
	/// terrain's layer, so a deck doesn't climb over the trees or buildings standing on it).
	[GeoNode("Town/Way")]
	public class WayNode : GeoNode
	{
		public static readonly Color Paving = new(0.84f, 0.82f, 0.78f);
		public static readonly Color Concrete = new(0.93f, 0.92f, 0.89f);
		public static readonly Color Railing = new(0.62f, 0.78f, 0.86f);
		public static readonly Color Metal = new(0.35f, 0.37f, 0.40f);

		/// Glass panel thickness and the cap rail's overhang, as the structures build them
		private const float Glass = 0.08f;
		private const float CapRail = 0.08f;

		public override void Define()
		{
			Setting("Mode", "Ground", "Ground", "Raised");
			SettingToggle("Union", true);
			InGeometry("Curve");
			InGeometry("Ground");
			InGeometry("Keep Clear");
			InFloat("Width", 3);
			InFloat("Height", 8);
			InFloat("Deck Depth", 0.5f);
			InFloat("Deck Height", 0.1f);
			InFloat("Bevel", 0.25f);
			InFloat("Step", 1.5f);
			InFloat("Railing Height", 1.1f);
			InFloat("Landing Angle", 45);
			InFloat("Pier Spacing", 15);
			InFloat("Pier Size", 0.7f);
			InFloat("Clearance", 2);
			InColor("Deck Color", Paving);
			InColor("Railing Color", Railing);
			InColor("Structure Color", Concrete);
			InBool("Colliders", true);
			InGeometry("Openings");
			InFloat("Opening Width", 0);
			InInt("Layer Mask", -1);
			OutGeometry("Mesh");
		}

		private sealed class Line
		{
			public List<Vector3> Points;
			public bool Loop;
			public Vector2[] Right;
			public float[] Scale;
		}

		public override void Run(NodeContext ctx)
		{
			var raised = ctx.Setting("Mode") == "Raised";
			var union = ctx.SettingBool("Union");
			var half = Mathf.Max(0.1f, ctx.Float("Width") / 2);
			var height = ctx.Float("Height");
			var depth = Mathf.Max(0.05f, ctx.Float("Deck Depth"));
			var deckHeight = ctx.Float("Deck Height");
			var bevel = Mathf.Max(0, ctx.Float("Bevel"));
			var step = Mathf.Max(0.25f, ctx.Float("Step"));
			var railHeight = Mathf.Max(0.1f, ctx.Float("Railing Height"));
			var deckColour = ctx.Color("Deck Color");
			var railColour = ctx.Color("Railing Color");
			var structure = ctx.Color("Structure Color");
			var ground = new GroundSampler(ctx);
			var colliders = new List<IColliderData>();
			var withColliders = ctx.Bool("Colliders");

			var lines = new List<Line>();
			var curves = ctx.GeometryRead("Curve").Curves;
			if (curves != null)
			{
				for (var s = 0; s < curves.SplineCount; s++)
				{
					var pts = new List<Vector3>();
					for (var i = 0; i < curves.SplineSize[s]; i++)
					{
						var p = curves.Point(s, i);
						if (pts.Count == 0 || Plan(pts[pts.Count - 1] - p).sqrMagnitude > 1e-6f) pts.Add(p);
					}

					var loop = curves.Cyclic[s];
					if (loop && pts.Count > 2 && Plan(pts[0] - pts[pts.Count - 1]).sqrMagnitude < 1e-6f) pts.RemoveAt(pts.Count - 1);
					if (pts.Count < 2) continue;
					lines.Add(Frame(raised ? pts : Resample(pts, loop, step), loop));
				}
			}

			// A writer per way for decks and walking spaces: the Boolean takes touching solids for one part, and two
			// ways resampled onto a shared point would not be unioned
			var decks = new List<PrismWriter>();
			var cutters = new List<PrismWriter>();
			var rails = new PrismWriter();
			var piers = new PrismWriter();
			// The railings near an opening are swept apart from the rest and only they go through the Boolean: cut out
			// of a long way's whole railing, the sloped faces fragmented (a 48-point skywalk took 50 s)
			var openings = raised ? OpeningCutters(ctx, half, railHeight) : new List<MeshData>();
			var openingBounds = openings.ConvertAll(MeshBounds);
			var nearRails = new PrismWriter();
			foreach (var line in lines)
			{
				var deckWriter = new PrismWriter();
				decks.Add(deckWriter);
				if (!raised)
				{
					// The ground deck: a trapezoid over the ground, bevel out and down into it, round at the ends
					var profile = new[] { new Vector2(0, -bevel), new Vector2(half + bevel, -bevel), new Vector2(half, deckHeight), new Vector2(0, deckHeight) };
					Sweep(deckWriter, line, Mirror(profile), (k, p) => ground.Height(p, line.Points[k].y), deckColour, false);
					if (!line.Loop)
					{
						RoundEnd(deckWriter, line, 0, profile, p => ground.Height(p, line.Points[0].y), deckColour);
						RoundEnd(deckWriter, line, line.Points.Count - 1, profile, p => ground.Height(p, line.Points[line.Points.Count - 1].y), deckColour);
					}

					continue;
				}

				float Deck(int k, Vector2 p) => line.Points[k].y + height;
				Sweep(deckWriter, line, Rect(-half, half, -depth, 0), Deck, deckColour, true);
				foreach (var (run, near) in Runs(line, NearOpenings(line, half, height, railHeight + CapRail, openingBounds)))
				{
					var target = near ? nearRails : rails;
					float RunDeck(int k, Vector2 p) => run.Points[k].y + height;
					foreach (var side in new[] { -1, 1 })
					{
						Sweep(target, run, Rect(side < 0 ? -half : half - Glass, side < 0 ? -half + Glass : half, 0, railHeight), RunDeck, railColour, true);
						Sweep(target, run, Rect(side < 0 ? -half - 0.05f : half - 0.1f, side < 0 ? -half + 0.1f : half + 0.05f, railHeight, railHeight + CapRail), RunDeck, Metal, true);
					}
				}

				// The walking space, for opening other ways' railings where it crosses them
				var cutter = new PrismWriter();
				cutters.Add(cutter);
				Sweep(cutter, line, Rect(-half + 0.1f, half - 0.1f, -0.1f, railHeight + 1), Deck, Color.white, true);
				Landings(deckWriter, line, lines, half, height, depth, ctx.Float("Landing Angle"), union, deckColour, structure, withColliders ? colliders : null);
				if (withColliders) DeckColliders(line, half, height, depth, colliders);
				Piers(piers, line, height, depth, ctx, ground, structure);
			}

			var mesh = new MeshData();
			foreach (var d in decks)
			{
				var part = d.Finish(null);
				if (part.FaceCount == 0) continue;
				// Each union is a Boolean on everything so far, so a city's paths grow slow fast: check the budget
				if (union) ctx.CheckBudget();
				mesh = union ? Csg.Apply(mesh.FaceCount > 0 ? mesh : null, part, Csg.Operation.Union) : Append(mesh, part);
			}

			var railMesh = rails.Finish(null);
			var nearMesh = nearRails.Finish(null);
			if (union && lines.Count > 1)
			{
				foreach (var c in cutters)
				{
					var solid = c.Finish(null);
					if (railMesh.FaceCount > 0) railMesh = Csg.Apply(railMesh, solid, Csg.Operation.Difference);
					if (nearMesh.FaceCount > 0) nearMesh = Csg.Apply(nearMesh, solid, Csg.Operation.Difference);
				}
			}

			foreach (var solid in openings)
			{
				if (nearMesh.FaceCount > 0) nearMesh = Csg.Apply(nearMesh, solid, Csg.Operation.Difference);
			}

			mesh.Append(railMesh);
			mesh.Append(nearMesh);
			mesh.Append(piers.Finish(null));
			var result = new Geometry { Mesh = mesh };
			result.Colliders.AddRange(colliders);
			ctx.Set("Mesh", result);
		}

		private static Vector2 Plan(Vector3 v) => new(v.x, v.z);

		/// What cuts the railings wherever an Openings curve arrives: its walking space swept along it at its own
		/// heights, run on half a metre past both ends so it passes right through the glass
		private static List<MeshData> OpeningCutters(NodeContext ctx, float half, float railHeight)
		{
			var cutters = new List<MeshData>();
			var openings = ctx.GeometryRead("Openings").Curves;
			if (openings == null) return cutters;
			var width = ctx.Float("Opening Width");
			var openHalf = width > 0 ? width / 2 : half + 0.2f;
			for (var s = 0; s < openings.SplineCount; s++)
			{
				var pts = new List<Vector3>();
				for (var i = 0; i < openings.SplineSize[s]; i++)
				{
					var p = openings.Point(s, i);
					if (pts.Count == 0 || Plan(pts[pts.Count - 1] - p).sqrMagnitude > 1e-6f) pts.Add(p);
				}

				if (pts.Count < 2) continue;
				var first = Plan(pts[0] - pts[1]).normalized * 0.5f;
				var last = Plan(pts[pts.Count - 1] - pts[pts.Count - 2]).normalized * 0.5f;
				pts[0] += new Vector3(first.x, 0, first.y);
				pts[pts.Count - 1] += new Vector3(last.x, 0, last.y);
				var line = Frame(pts, false);
				var cutter = new PrismWriter();
				Sweep(cutter, line, Rect(-openHalf, openHalf, -0.1f, railHeight + 1), (k, p) => line.Points[k].y, Color.white, true);
				var solid = cutter.Finish(null);
				if (solid.FaceCount > 0) cutters.Add(solid);
			}

			return cutters;
		}

		private static Bounds MeshBounds(MeshData m)
		{
			var b = new Bounds(m.Positions[0], Vector3.zero);
			foreach (var p in m.Positions) b.Encapsulate(p);
			return b;
		}

		/// For each segment of a raised line, whether its railings (top metres over the deck) come near an opening
		private static bool[] NearOpenings(Line line, float half, float height, float top, List<Bounds> openings)
		{
			var n = line.Points.Count;
			var near = new bool[line.Loop ? n : n - 1];
			if (openings.Count == 0) return near;
			for (var k = 0; k < near.Length; k++)
			{
				var a = line.Points[k];
				var b = line.Points[(k + 1) % n];
				var reach = half * Mathf.Max(line.Scale[k], line.Scale[(k + 1) % n]) + 0.5f;
				var box = new Bounds();
				box.SetMinMax(new Vector3(Mathf.Min(a.x, b.x) - reach, Mathf.Min(a.y, b.y) + height - 1, Mathf.Min(a.z, b.z) - reach),
					new Vector3(Mathf.Max(a.x, b.x) + reach, Mathf.Max(a.y, b.y) + height + top + 1, Mathf.Max(a.z, b.z) + reach));
				foreach (var o in openings)
				{
					if (!o.Intersects(box)) continue;
					near[k] = true;
					break;
				}
			}

			return near;
		}

		/// The line cut into runs of segments all near an opening or all not, each a line of its own (keeping the
		/// line's mitres, so the runs meet exactly); the whole line when they are all alike
		private static List<(Line Run, bool Near)> Runs(Line line, bool[] near)
		{
			var runs = new List<(Line, bool)>();
			var segments = near.Length;
			var start = 0;
			if (line.Loop)
			{
				while (start < segments && near[start] == near[(start - 1 + segments) % segments]) start++;
			}
			else
			{
				start = 1;
				while (start < segments && near[start] == near[0]) start++;
			}

			if (start == segments)
			{
				runs.Add((line, segments > 0 && near[0]));
				return runs;
			}

			if (!line.Loop) start = 0;
			var n = line.Points.Count;
			for (var a = 0; a < segments;)
			{
				var flag = near[(start + a) % segments];
				var b = a;
				while (b + 1 < segments && near[(start + b + 1) % segments] == flag) b++;
				var count = b - a + 2;
				var run = new Line { Points = new List<Vector3>(count), Loop = false, Right = new Vector2[count], Scale = new float[count] };
				for (var i = 0; i < count; i++)
				{
					var k = (start + a + i) % n;
					run.Points.Add(line.Points[k]);
					run.Right[i] = line.Right[k];
					run.Scale[i] = line.Scale[k];
				}

				runs.Add((run, flag));
				a = b + 1;
			}

			return runs;
		}

		private static MeshData Append(MeshData a, MeshData b)
		{
			a.Append(b);
			return a;
		}

		/// Points every step or so along the line (straight segments kept straight), so a ground deck follows the ground
		private static List<Vector3> Resample(List<Vector3> pts, bool loop, float step)
		{
			var result = new List<Vector3>();
			var n = loop ? pts.Count : pts.Count - 1;
			for (var k = 0; k < n; k++)
			{
				var a = pts[k];
				var b = pts[(k + 1) % pts.Count];
				var count = Mathf.Max(1, Mathf.CeilToInt(Plan(b - a).magnitude / step));
				for (var i = 0; i < count; i++) result.Add(Vector3.Lerp(a, b, i / (float)count));
			}

			if (!loop) result.Add(pts[pts.Count - 1]);
			return result;
		}

		/// Each point's right (in plan) and mitre scale, widening the section where the line turns
		private static Line Frame(List<Vector3> pts, bool loop)
		{
			var n = pts.Count;
			var line = new Line { Points = pts, Loop = loop, Right = new Vector2[n], Scale = new float[n] };
			for (var k = 0; k < n; k++)
			{
				var prev = loop ? pts[(k - 1 + n) % n] : pts[Mathf.Max(0, k - 1)];
				var next = loop ? pts[(k + 1) % n] : pts[Mathf.Min(n - 1, k + 1)];
				// The corner's bisector: the two segments' directions averaged, however long each is
				var d0 = Plan(pts[k] - prev);
				var d1 = Plan(next - pts[k]);
				d0 = d0.sqrMagnitude > 1e-8f ? d0.normalized : Vector2.zero;
				d1 = d1.sqrMagnitude > 1e-8f ? d1.normalized : Vector2.zero;
				var tangent = (d0 + d1).sqrMagnitude > 1e-8f ? (d0 + d1).normalized : d1.sqrMagnitude > 0 ? d1 : new Vector2(1, 0);
				var seg = d1.sqrMagnitude > 0 ? d1 : tangent;
				line.Right[k] = new Vector2(tangent.y, -tangent.x);
				line.Scale[k] = 1 / Mathf.Max(0.5f, Vector2.Dot(tangent, seg));
			}

			return line;
		}

		private static Vector2[] Rect(float x0, float x1, float y0, float y1) => new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

		/// A symmetric profile from its right half (bottom middle round to top middle, counter-clockwise)
		private static Vector2[] Mirror(Vector2[] right)
		{
			var list = new List<Vector2>(right);
			for (var i = right.Length - 2; i >= 1; i--) list.Add(new Vector2(-right[i].x, right[i].y));
			return list.ToArray();
		}

		/// A closed profile (counter-clockwise in the plane across the way: x right, y up) swept along the line, its
		/// heights from base, with flat ends when asked (a loop has none)
		private static void Sweep(PrismWriter w, Line line, Vector2[] profile, System.Func<int, Vector2, float> baseHeight, Color colour, bool flatEnds)
		{
			var n = line.Points.Count;
			var m = profile.Length;
			var sections = new Vector3[n][];
			for (var k = 0; k < n; k++)
			{
				sections[k] = new Vector3[m];
				for (var i = 0; i < m; i++)
				{
					var p = Plan(line.Points[k]) + line.Right[k] * profile[i].x * line.Scale[k];
					sections[k][i] = new Vector3(p.x, baseHeight(k, p) + profile[i].y, p.y);
				}
			}

			var last = line.Loop ? n : n - 1;
			for (var k = 0; k < last; k++)
			{
				var a = sections[k];
				var b = sections[(k + 1) % n];
				var right = line.Right[k] + line.Right[(k + 1) % n];
				right = right.sqrMagnitude > 1e-6f ? right.normalized : line.Right[k];
				for (var i = 0; i < m; i++)
				{
					var j = (i + 1) % m;
					var e = profile[j] - profile[i];
					var facing = new Vector3(right.x, 0, right.y) * e.y + Vector3.down * e.x;
					w.Polygon(new[] { a[i], a[j], b[j], b[i] }, facing, colour);
				}
			}

			if (line.Loop || !flatEnds) return;
			var t0 = Plan(line.Points[1] - line.Points[0]).normalized;
			var t1 = Plan(line.Points[n - 1] - line.Points[n - 2]).normalized;
			w.Polygon(sections[0], -new Vector3(t0.x, 0, t0.y), colour);
			w.Polygon(sections[n - 1], new Vector3(t1.x, 0, t1.y), colour);
		}

		/// A round end: the profile's right half turned half a circle about the end, meeting the sweep's end section
		private static void RoundEnd(PrismWriter w, Line line, int k, Vector2[] right, System.Func<Vector2, float> baseHeight, Color colour)
		{
			const int segments = 12;
			var n = line.Points.Count;
			var end = Plan(line.Points[k]);
			var outward = k == 0 ? Plan(line.Points[0] - line.Points[1]).normalized : Plan(line.Points[n - 1] - line.Points[n - 2]).normalized;
			var side = new Vector2(outward.y, -outward.x);
			Vector2 Dir(float angle) => side * Mathf.Cos(angle) + outward * Mathf.Sin(angle);
			Vector3 At(int i, float angle)
			{
				var p = end + Dir(angle) * right[i].x;
				return new Vector3(p.x, baseHeight(p) + right[i].y, p.y);
			}

			for (var s = 0; s < segments; s++)
			{
				var a0 = Mathf.PI * s / segments;
				var a1 = Mathf.PI * (s + 1) / segments;
				var mid = Dir((a0 + a1) / 2);
				for (var i = 0; i + 1 < right.Length; i++)
				{
					var e = right[i + 1] - right[i];
					var facing = new Vector3(mid.x, 0, mid.y) * e.y + Vector3.down * e.x;
					w.Polygon(new[] { At(i, a0), At(i + 1, a0), At(i + 1, a1), At(i, a1) }, facing, colour);
				}
			}
		}

		/// Round landings where the way turns more than the angle, and where an open end meets another of the ways
		/// A raised deck's colliders (Majeric's house style: box colliders on what's walked on): a box along each segment,
		/// sloped with it, run on past interior points by half the width so bends leave no gap. Railings get none: ways
		/// open their railings where they join, and a solid rail would close those openings.
		private static void DeckColliders(Line line, float half, float height, float depth, List<IColliderData> into)
		{
			var pts = line.Points;
			var n = pts.Count;
			var segments = line.Loop ? n : n - 1;
			for (var k = 0; k < segments; k++)
			{
				var a = pts[k] + Vector3.up * height;
				var b = pts[(k + 1) % n] + Vector3.up * height;
				var along = b - a;
				var length = along.magnitude;
				if (length < 1e-3f) continue;
				var dir = along / length;
				var before = line.Loop || k > 0 ? half : 0;
				var after = line.Loop || k < segments - 1 ? half : 0;
				var rotation = Quaternion.LookRotation(dir, Vector3.up);
				var middle = (a + b) / 2 + dir * ((after - before) / 2) + rotation * new Vector3(0, -depth / 2, 0);
				into.Add(new BoxColliderData { Centre = middle, Rotation = rotation, Size = new Vector3(half * 2, depth, length + before + after) });
			}
		}

		private static void Landings(PrismWriter w, Line line, List<Line> all, float half, float height, float depth, float angle, bool union, Color top, Color structure,
			List<IColliderData> colliders)
		{
			var pts = line.Points;
			var n = pts.Count;
			var lift = union ? 0 : 0.01f;
			void Landing(Vector3 c, float r)
			{
				var disc = BuildingOps.Superellipse(r, r, 2, 20);
				for (var i = 0; i < disc.Count; i++) disc[i] += new Vector2(c.x, c.z);
				var y = c.y + height;
				w.Prism(disc, y - depth, y + lift, structure, top, structure);
				if (colliders == null) return;
				// A round landing: a convex cylinder, its top level with the deck
				var cylinder = ConeNode.Build(16, r, r, depth, true);
				cylinder.Transform(Matrix4x4.Translate(new Vector3(c.x, y - depth / 2, c.z)));
				colliders.Add(new MeshColliderData { Mesh = cylinder, Convex = true });
			}

			for (var k = line.Loop ? 0 : 1; k < (line.Loop ? n : n - 1); k++)
			{
				var d0 = Plan(pts[k] - pts[(k - 1 + n) % n]);
				var d1 = Plan(pts[(k + 1) % n] - pts[k]);
				if (d0.sqrMagnitude > 1e-4f && d1.sqrMagnitude > 1e-4f && Vector2.Angle(d0, d1) > angle) Landing(pts[k], half * 2 * 0.8f + 0.25f);
			}

			if (line.Loop) return;
			foreach (var end in new[] { pts[0], pts[n - 1] })
			{
				foreach (var other in all)
				{
					if (other == line) continue;
					if (!Near(other, end, half + 1)) continue;
					Landing(end, half * 2 * 0.85f + 0.25f);
					break;
				}
			}
		}

		/// Whether p is within distance of the line in plan and within 1.5 m of its height there
		private static bool Near(Line line, Vector3 p, float distance)
		{
			var pts = line.Points;
			var count = line.Loop ? pts.Count : pts.Count - 1;
			for (var k = 0; k < count; k++)
			{
				var a = pts[k];
				var b = pts[(k + 1) % pts.Count];
				var seg = Plan(b - a);
				var t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(Plan(p - a), seg) / seg.sqrMagnitude) : 0;
				if ((Plan(p - a) - seg * t).magnitude < distance && Mathf.Abs(Mathf.Lerp(a.y, b.y, t) - p.y) < 1.5f) return true;
			}

			return false;
		}

		/// Square piers every spacing (the first half a spacing in) where the deck stands more than 2 m clear of the
		/// ground, slid along the way up to 4 m to keep Clearance off Keep Clear's curves, or left out
		private static void Piers(PrismWriter w, Line line, float height, float depth, NodeContext ctx, GroundSampler ground, Color colour)
		{
			var spacing = Mathf.Max(1, ctx.Float("Pier Spacing"));
			var size = Mathf.Max(0.1f, ctx.Float("Pier Size"));
			var clearance = ctx.Float("Clearance");
			var clear = ctx.GeometryRead("Keep Clear").Curves;
			var pts = line.Points;
			var travelled = spacing / 2;
			var count = line.Loop ? pts.Count : pts.Count - 1;
			for (var k = 0; k < count; k++)
			{
				var a = pts[k];
				var b = pts[(k + 1) % pts.Count];
				var length = Plan(b - a).magnitude;
				var dir = length > 1e-4f ? Plan(b - a) / length : Vector2.right;
				while (travelled < length)
				{
					foreach (var shift in new[] { 0f, 2f, -2f, 4f, -4f })
					{
						var t = Mathf.Clamp01((travelled + shift) / length);
						var at = Vector3.Lerp(a, b, t);
						var p = Plan(at);
						var deck = at.y + height - depth;
						var floor = ground.Height(p, at.y);
						if (deck - floor < 2 - depth) break;
						if (clear != null && EdgeDistance(clear, p) < clearance) continue;
						var side = new Vector2(dir.y, -dir.x) * size / 2;
						var along = dir * size / 2;
						var square = new List<Vector2> { p + along + side, p + along - side, p - along - side, p - along + side };
						if (BuildingOps.SignedArea(square) < 0) square.Reverse();
						// Its top a little inside the deck, so no face lies on the deck's underside
						w.Prism(square, floor - 0.5f, deck + 0.05f, colour, colour);
						break;
					}

					travelled += spacing;
				}

				travelled -= length;
			}
		}

		/// A place's way network: every way (paths, tram lines, cycle lanes, skywalks) as curves, each carrying its
		/// own width (a Curve-domain float, Store Named Attribute) and kind, so what's placed beside them (plots,
		/// trees, lamps) keeps clear of all of them at their own widths
		public const string WidthAttribute = "way width", KindAttribute = "way kind";

		/// The way kinds (the KindAttribute's values)
		public const int PathKind = 0, TramKind = 1, CycleKind = 2, SkywalkKind = 3;

		/// Each curve's own width (WidthAttribute), or fallback where it has none (or 0)
		public static float[] Widths(CurveData c, float fallback)
		{
			var widths = new float[c?.SplineCount ?? 0];
			var given = c?.SplineAttrs.Get(WidthAttribute)?.Floats();
			for (var s = 0; s < widths.Length; s++) widths[s] = given != null && s < given.Length && given[s] > 0 ? given[s] : fallback;
			return widths;
		}

		/// The distance in plan from p to the nearest way's edge: its centre line less half its own width (fallback
		/// where the curves carry none: 0 measures to the centre line). except: a curve to leave out (the one p was
		/// placed along)
		public static float EdgeDistance(CurveData c, Vector2 p, float fallback = 0, int except = -1)
		{
			var best = float.MaxValue;
			var widths = Widths(c, fallback);
			for (var s = 0; s < c.SplineCount; s++)
			{
				if (s == except) continue;
				var n = c.SplineSize[s];
				var count = c.Cyclic[s] ? n : n - 1;
				for (var k = 0; k < count; k++)
				{
					var a = Plan(c.Point(s, k));
					var seg = Plan(c.Point(s, (k + 1) % n)) - a;
					var t = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, seg) / seg.sqrMagnitude) : 0;
					best = Mathf.Min(best, (p - a - seg * t).magnitude - widths[s] / 2);
				}
			}

			return best;
		}

		/// The distance in plan from p to the nearest segment of the curves
		public static float Distance(CurveData c, Vector2 p)
		{
			var best = float.MaxValue;
			for (var s = 0; s < c.SplineCount; s++)
			{
				var n = c.SplineSize[s];
				var count = c.Cyclic[s] ? n : n - 1;
				for (var k = 0; k < count; k++)
				{
					var a = Plan(c.Point(s, k));
					var seg = Plan(c.Point(s, (k + 1) % n)) - a;
					var t = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, seg) / seg.sqrMagnitude) : 0;
					best = Mathf.Min(best, (p - a - seg * t).magnitude);
				}
			}

			return best;
		}

		/// The ground's height: on the Ground mesh when connected, else the scene's colliders along the graph's down
		/// (as Foundation does; only those on the node's Layer Mask layers, when it has that port), else the curve's
		/// own height
		public sealed class GroundSampler
		{
			private readonly ProximityTree _tree;
			private readonly bool _scene;
			private readonly Matrix4x4 _toWorld;
			private readonly Matrix4x4 _toLocal;
			private readonly int _mask;
			private readonly GraphEvaluator _evaluator;

			public GroundSampler(NodeContext ctx)
			{
				_evaluator = ctx.Evaluator;
				_mask = ctx.Node.Input("Layer Mask") != null ? ctx.Int("Layer Mask") : -1;
				var ground = ctx.GeometryRead("Ground");
				if (ground.Mesh != null && ground.Mesh.FaceCount > 0)
				{
					var prims = new ProximityPrimitives();
					prims.AddFaces(ground.Mesh);
					_tree = new ProximityTree(prims);
				}

				_scene = _tree == null && !ctx.IsConnected("Ground");
				_toWorld = ctx.Evaluator?.LocalToWorld ?? Matrix4x4.identity;
				_toLocal = _scene ? _toWorld.inverse : Matrix4x4.identity;
			}

			public float Height(Vector2 p, float fallback)
			{
				if (_tree != null) return _tree.Raycast(new Vector3(p.x, 500, p.y), Vector3.down, 1000, out var hit) ? hit.Point.y : fallback;
				if (!_scene) return fallback;
				// A scene ray per sample can be slow (a city's paths cast thousands): the budget is checked on each
				_evaluator?.CheckBudget();
				return FoundationNode.Ground(p, 500, _tree, _toWorld, _toLocal, _mask, out var y) ? y : fallback;
			}
		}
	}
}
