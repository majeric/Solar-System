using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A low-poly tree of one of eight species, about Height tall, standing on y = 0: flat-shaded facets, vertex
	/// colours (two or three greens so the leaf clusters read apart, warm bark). Seed grows a different individual.
	/// Each species is shaped by hand-picked numbers rather than a general recursion, since the look (an oak's broad
	/// dome on a forking trunk, an acacia's flat umbrella) matters more here than botanical generality.
	[GeoNode("Plant/Tree")]
	public class TreeNode : GeoNode
	{
		public static readonly string[] Species = { "Pine", "Spruce", "Oak", "Maple", "Birch", "Willow", "Cypress", "Acacia", "Palm", "Fruit Tree",
			"Poplar", "Umbrella Pine", "Beech", "Jacaranda", "Larch" };

		/// The fruit tree's default fruit: apple red (the landscape recolours it for oranges, lemons, plums)
		public static readonly Color AppleRed = new(0.78f, 0.13f, 0.10f);

		/// The jacaranda's default blossom: lilac purple
		public static readonly Color JacarandaPurple = new(0.58f, 0.42f, 0.80f);

		/// Each species' usual leaf colour, the default of its graph's Colour input
		public static Color DefaultColour(string species) => species switch
		{
			"Pine" => new Color(0.22f, 0.38f, 0.20f),
			"Spruce" => new Color(0.19f, 0.36f, 0.22f),
			"Oak" => new Color(0.40f, 0.58f, 0.18f),
			"Maple" => new Color(0.44f, 0.62f, 0.20f),
			"Birch" => new Color(0.50f, 0.70f, 0.24f),
			"Willow" => new Color(0.52f, 0.66f, 0.20f),
			"Cypress" => new Color(0.22f, 0.40f, 0.22f),
			"Acacia" => new Color(0.62f, 0.64f, 0.22f),
			"Palm" => new Color(0.36f, 0.56f, 0.20f),
			"Fruit Tree" => new Color(0.38f, 0.58f, 0.22f),
			"Poplar" => new Color(0.50f, 0.68f, 0.26f),
			"Umbrella Pine" => new Color(0.24f, 0.40f, 0.20f),
			"Beech" => new Color(0.42f, 0.60f, 0.20f),
			"Jacaranda" => new Color(0.40f, 0.56f, 0.22f),
			"Larch" => new Color(0.80f, 0.62f, 0.20f),
			_ => new Color(0.40f, 0.58f, 0.18f),
		};

		private static Color Bark(string species) => species switch
		{
			"Birch" => new Color(0.88f, 0.86f, 0.80f),
			"Acacia" => new Color(0.52f, 0.34f, 0.20f),
			"Oak" => new Color(0.46f, 0.31f, 0.19f),
			"Willow" => new Color(0.44f, 0.29f, 0.18f),
			"Palm" => new Color(0.52f, 0.45f, 0.36f),
			_ => new Color(0.40f, 0.27f, 0.17f),
		};

		public override void Define()
		{
			Setting("Species", "Oak", Species);
			InInt("Seed");
			InColor("Colour", DefaultColour("Oak"));
			InColor("Fruit Colour", AppleRed);
			InFloat("Height", 1);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var species = ctx.Setting("Species");
			var mesh = Grow(species, ctx.Int("Seed"), ctx.Color("Colour"), Mathf.Max(0.01f, ctx.Float("Height")), ctx.Color("Fruit Colour"));
			ctx.Set("Mesh", new Geometry { Mesh = mesh });
		}

		/// The tree as a mesh; public so tests and the harness can grow one without a graph
		public static MeshData Grow(string species, int seed, Color leaves, float height, Color? fruit = null)
		{
			var index = System.Array.IndexOf(Species, species);
			var w = new TreeWriter(unchecked((int)GeoRandom.Hash(seed, index + 17)));
			var bark = Bark(species);
			switch (species)
			{
				case "Pine": Conifer(w, leaves, bark, 8 + w.Int(2), 0.26f, 0.05f, 0.3f, 0.6f, 12, 0.2f); break;
				case "Spruce": Conifer(w, leaves, bark, 5 + w.Int(2), 0.36f, 0.08f, 0.42f, 0.5f, 14, 0.26f); break;
				case "Maple": Maple(w, leaves, bark); break;
				case "Birch": Birch(w, leaves, bark); break;
				case "Willow": Willow(w, leaves, bark); break;
				case "Cypress": Cypress(w, leaves, bark); break;
				case "Acacia": Acacia(w, leaves, bark); break;
				case "Palm": Palm(w, leaves, bark); break;
				case "Fruit Tree": FruitTree(w, leaves, bark, fruit ?? AppleRed); break;
				default: Oak(w, leaves, bark); break;
			}

			return w.Finish(height);
		}

		/// Three greens from the main colour: shade, the colour, and a sunnier yellow-green
		private static Color[] Tones(Color c) => new[]
		{
			new Color(c.r * 0.78f, c.g * 0.80f, c.b * 0.82f, 1),
			c,
			Color.Lerp(c, new Color(0.86f, 0.92f, 0.42f), 0.25f),
		};

		/// A cluster's green: higher clusters tend to the sunny tone, lower to the shade, with chance mixing them
		private static Color Tone(TreeWriter w, Color[] tones, float up)
		{
			var t = up * 0.5f + 0.5f + w.Range(-0.4f, 0.4f);
			return tones[t < 0.38f ? 0 : t < 0.72f ? 1 : 2];
		}

		/// A horizontal unit vector at an angle (degrees)
		private static Vector3 Heading(float degrees) => new(Mathf.Cos(degrees * Mathf.Deg2Rad), 0, Mathf.Sin(degrees * Mathf.Deg2Rad));

		/// Points on the upper part of an ellipsoid's shell, spread by the golden angle from the top down to lowest
		/// (-1 is the bottom); each with its direction from the centre
		private static List<(Vector3 At, Vector3 Dir)> Shell(TreeWriter w, Vector3 centre, Vector3 radii, int count, float lowest, float depth)
		{
			var list = new List<(Vector3, Vector3)>();
			var spin = w.Range(0, 360);
			for (var i = 0; i < count; i++)
			{
				var y = Mathf.Clamp(Mathf.Lerp(1, lowest, (i + 0.5f) / count) + w.Range(-0.1f, 0.1f), -1, 1);
				var dir = Heading(spin + i * 137.5f + w.Range(-20, 20)) * Mathf.Sqrt(1 - y * y) + Vector3.up * y;
				list.Add((centre + Vector3.Scale(dir * w.Range(1 - depth, 1), radii), dir));
			}

			return list;
		}

		/// The trunk from the ground to top, bowed and lobed at the root
		private static void Trunk(TreeWriter w, Vector3 top, float r0, float r1, int sides, Color bark, float flare, float bow)
		{
			var path = w.Path(new Vector3(0, -0.01f, 0), top, 3, Heading(w.Range(0, 360)) * bow, 0.008f);
			w.Limb(path, TreeWriter.Taper(path.Count, r0, r1), sides, bark, flare);
		}

		/// A twig from the nearest point of any limb to inside a cluster, hidden at its far end
		private static void Twig(TreeWriter w, List<List<Vector3>> limbs, Vector3 to, float radius, Color bark)
		{
			var from = limbs[0][0];
			var best = float.MaxValue;
			foreach (var limb in limbs)
			{
				for (var k = 1; k < limb.Count; k++)
				{
					var d = (limb[k] - to).sqrMagnitude;
					if (d < best)
					{
						best = d;
						from = limb[k];
					}
				}
			}

			if (best < radius * radius * 16)
			{
				return;
			}

			var end = Vector3.Lerp(from, to, 0.8f);
			w.Limb(new[] { from, end }, new[] { radius, radius * 0.45f }, 4, bark);
		}

		/// Pines and spruces: a short trunk under a stack of drooping star-shaped skirts, wide at the bottom
		private static void Conifer(TreeWriter w, Color leaves, Color bark, int tiers, float bottomRadius, float topRadius,
			float droop, float notch, int points, float tierHeight)
		{
			Trunk(w, new Vector3(0, 0.45f, 0), 0.034f, 0.018f, 6, bark, 0.3f, 0.005f);
			var lean = Heading(w.Range(0, 360)) * w.Range(0, 0.025f);
			var tones = Tones(leaves);
			// The lowest skirt's tips droop to just above the ground, leaving a little trunk showing
			var firstBase = 0.06f + droop * bottomRadius * 1.2f;
			for (var i = 0; i < tiers; i++)
			{
				var t = (float)i / (tiers - 1);
				var baseY = firstBase + t * (0.98f - tierHeight * 0.9f - firstBase) + w.Range(-0.01f, 0.01f);
				var height = i == tiers - 1 ? 1 - baseY : tierHeight * Mathf.Lerp(1, 0.85f, t);
				var radius = Mathf.Lerp(bottomRadius, topRadius, Mathf.Pow(t, 0.9f)) * w.Range(0.92f, 1.08f);
				var colour = i % 2 == 0 ? tones[1] : Color.Lerp(tones[1], tones[0], 0.35f);
				w.Skirt(baseY, height, radius, Mathf.Max(6, points - i / 3), droop, notch, colour, lean * t);
			}
		}

		/// Limbs from the fork out to points round the crown, bowed upward
		private static List<List<Vector3>> Limbs(TreeWriter w, Vector3 fork, int count, Vector3 centre, Vector3 reach, float rise,
			float r0, float r1, Color bark, bool leader)
		{
			var limbs = new List<List<Vector3>>();
			var spin = w.Range(0, 360);
			for (var j = 0; j < count; j++)
			{
				var heading = Heading(spin + j * 360f / count + w.Range(-25, 25));
				var end = centre + Vector3.Scale(heading * w.Range(0.8f, 1.05f), reach) + Vector3.up * (rise + w.Range(-0.04f, 0.04f));
				var path = w.Path(fork, end, 3, Vector3.up * 0.05f - heading * 0.03f, 0.015f);
				w.Limb(path, TreeWriter.Taper(path.Count, r0, r1), 5, bark);
				limbs.Add(path);
			}

			if (leader)
			{
				var path = w.Path(fork, centre + Vector3.up * reach.y * 0.6f, 2, Vector3.zero, 0.02f);
				w.Limb(path, TreeWriter.Taper(path.Count, r0 * 0.9f, r1), 5, bark);
				limbs.Add(path);
			}

			return limbs;
		}

		/// Leaf clusters round a crown's shell, each with a twig to the nearest limb
		private static void Crown(TreeWriter w, List<List<Vector3>> limbs, List<(Vector3 At, Vector3 Dir)> shell, float size,
			Vector3 squash, float lumpiness, Color leaves, Color bark, float twig, List<(Vector3, Vector3, float)> placed = null, int level = 1)
		{
			var tones = Tones(leaves);
			foreach (var (at, dir) in shell)
			{
				var r = size * w.Range(0.8f, 1.15f);
				Twig(w, limbs, at, twig, bark);
				w.Cluster(at, squash * r, level, lumpiness, Tone(w, tones, dir.y));
				placed?.Add((at, dir, r));
			}
		}

		/// Oak: a thick, short trunk forking into four spreading limbs under a broad, irregular dome
		private static void Oak(TreeWriter w, Color leaves, Color bark)
		{
			var fork = new Vector3(0, w.Range(0.27f, 0.33f), 0) + Heading(w.Range(0, 360)) * 0.03f;
			Trunk(w, fork, 0.075f, 0.058f, 7, bark, 0.5f, 0.02f);
			var centre = new Vector3(0, 0.62f, 0);
			var radii = new Vector3(0.6f, 0.32f, 0.6f) * w.Range(0.93f, 1.07f);
			var limbs = Limbs(w, fork, 4, centre, new Vector3(0.36f, 0.32f, 0.36f), -0.06f, 0.045f, 0.016f, bark, true);
			Crown(w, limbs, Shell(w, centre, radii, 13, -0.4f, 0.2f), 0.19f, new Vector3(1, 0.86f, 1), 0.13f, leaves, bark, 0.013f);
		}

		/// Maple: a straighter trunk and three upright limbs under a rounded crown
		private static void Maple(TreeWriter w, Color leaves, Color bark)
		{
			var fork = new Vector3(0, w.Range(0.32f, 0.38f), 0) + Heading(w.Range(0, 360)) * 0.015f;
			Trunk(w, fork, 0.052f, 0.04f, 6, bark, 0.35f, 0.01f);
			var centre = new Vector3(0, 0.64f, 0);
			var radii = new Vector3(0.40f, 0.35f, 0.40f) * w.Range(0.94f, 1.06f);
			var limbs = Limbs(w, fork, 3, centre, new Vector3(0.2f, 0.3f, 0.2f), 0.04f, 0.032f, 0.012f, bark, true);
			Crown(w, limbs, Shell(w, centre, radii, 14, -0.55f, 0.15f), 0.155f, new Vector3(1, 0.92f, 1), 0.12f, leaves, bark, 0.01f);
		}

		/// Birch: one slender white trunk to the top with dark marks; small light clusters on short upward twigs
		private static void Birch(TreeWriter w, Color leaves, Color bark)
		{
			var top = new Vector3(0, 0.9f, 0) + Heading(w.Range(0, 360)) * 0.02f;
			var path = w.Path(new Vector3(0, -0.01f, 0), top, 6, Heading(w.Range(0, 360)) * 0.012f, 0.006f);
			w.Limb(path, TreeWriter.Taper(path.Count, 0.03f, 0.006f), 6, bark, 0.25f, new Color(0.16f, 0.15f, 0.14f), 0.3f);
			var tones = Tones(leaves);
			var centre = new Vector3(0, 0.6f, 0);
			var radii = new Vector3(0.21f, 0.37f, 0.21f) * w.Range(0.92f, 1.08f);
			foreach (var (at, dir) in Shell(w, centre, radii, 14, -0.8f, 0.25f))
			{
				// The twig leaves the trunk below the cluster and climbs to it, as a birch's branches do
				var flat = new Vector2(at.x, at.z).magnitude;
				var k = Mathf.Clamp((at.y - flat * 0.9f - 0.0f) / 0.9f, 0.3f, 0.95f);
				var from = Vector3.Lerp(path[0], path[path.Count - 1], k);
				var dark = new Color(0.30f, 0.26f, 0.22f);
				w.Limb(new[] { from, Vector3.Lerp(from, at, 0.8f) }, new[] { 0.009f, 0.004f }, 3, dark);
				var r = 0.105f * w.Range(0.8f, 1.15f);
				w.Cluster(at, new Vector3(1, 1.1f, 1) * r, 1, 0.14f, Tone(w, tones, dir.y));
			}
		}

		/// Willow: a leaning trunk forking into arching limbs, a wide low dome, and strands hanging from its rim
		private static void Willow(TreeWriter w, Color leaves, Color bark)
		{
			var fork = new Vector3(0, w.Range(0.3f, 0.36f), 0) + Heading(w.Range(0, 360)) * 0.07f;
			Trunk(w, fork, 0.06f, 0.045f, 6, bark, 0.45f, 0.04f);
			var centre = new Vector3(0, 0.68f, 0);
			var radii = new Vector3(0.52f, 0.25f, 0.52f) * w.Range(0.94f, 1.06f);
			var limbs = Limbs(w, fork, 4, centre, new Vector3(0.32f, 0.3f, 0.32f), 0.02f, 0.036f, 0.012f, bark, false);
			var placed = new List<(Vector3 At, Vector3 Dir, float R)>();
			// Coarse clusters on top: the strands are where the triangles go
			Crown(w, limbs, Shell(w, centre, radii, 10, -0.2f, 0.15f), 0.2f, new Vector3(1, 0.72f, 1), 0.2f, leaves, bark, 0.011f, placed, 0);
			var tones = Tones(leaves);
			foreach (var (at, dir, r) in placed)
			{
				if (dir.y > 0.9f)
				{
					continue;
				}

				var out0 = new Vector3(dir.x, 0, dir.z).normalized;
				for (var s = 0; s < 7; s++)
				{
					var heading = TreeWriter.Rotate(out0, Vector3.up, -90 + 30 * s + w.Range(-10, 10));
					var top = at + heading * r * w.Range(0.55f, 0.8f) + Vector3.up * r * w.Range(-0.1f, 0.2f);
					var length = Mathf.Min(w.Range(0.22f, 0.5f), top.y - 0.12f);
					if (length < 0.08f)
					{
						continue;
					}

					w.Strand(top, heading, length, 0.05f, Tone(w, tones, w.Range(-0.4f, 0.6f)));
				}
			}
		}

		/// Cypress: a tall, narrow flame of foliage on a stub of trunk, tufted with smaller flames
		private static void Cypress(TreeWriter w, Color leaves, Color bark)
		{
			Trunk(w, new Vector3(0, 0.14f, 0), 0.026f, 0.02f, 6, bark, 0.3f, 0.004f);
			var tones = Tones(leaves);
			const int rings = 10, sides = 8;
			const float bottom = 0.07f;
			var widest = 0.12f * w.Range(0.9f, 1.1f);
			var lean = Heading(w.Range(0, 360)) * w.Range(0, 0.02f);
			float Profile(float t) => t < 0.22f ? Mathf.Lerp(0.55f, 1, t / 0.22f) : Mathf.Pow(1 - (t - 0.22f) / 0.78f, 0.75f);
			var ring = new Vector3[rings + 1][];
			var centres = new Vector3[rings + 1];
			for (var k = 0; k <= rings; k++)
			{
				var t = (float)k / rings;
				centres[k] = new Vector3(0, Mathf.Lerp(bottom, 1, t), 0) + lean * t * t;
				ring[k] = new Vector3[sides];
				for (var s = 0; s < sides; s++)
				{
					var r = widest * Profile(t) * (k == rings ? 0 : w.Range(0.82f, 1.15f));
					ring[k][s] = centres[k] + Heading((s + 0.5f * (k % 2)) * 360f / sides) * r + Vector3.up * w.Range(-0.012f, 0.012f);
				}
			}

			for (var k = 0; k < rings; k++)
			{
				for (var s = 0; s < sides; s++)
				{
					var s1 = (s + 1) % sides;
					var axis = (centres[k] + centres[k + 1]) * 0.5f;
					var c = Vary(w, tones[k % 3 == 2 ? 0 : 1]);
					if (k == rings - 1)
					{
						w.Face(c, (ring[k][s] + ring[k][s1]) * 0.5f - centres[k], ring[k][s], ring[k][s1], centres[k + 1]);
						continue;
					}

					// Two triangles per quad, so the jittered points make facets rather than bent quads
					var a = ring[k][s];
					var b = ring[k][s1];
					var d = ring[k + 1][s];
					var e = ring[k + 1][s1];
					w.Face(c, (a + b + d) / 3 - axis, a, b, d);
					w.Face(Vary(w, tones[1]), (b + e + d) / 3 - axis, b, e, d);
				}
			}

			var root = centres[0] - Vector3.up * 0.02f;
			for (var s = 0; s < sides; s++)
			{
				w.Face(tones[0] * 0.8f, Vector3.down, ring[0][s], ring[0][(s + 1) % sides], root);
			}

			// Tufts: small flames standing out of the column, so it reads as foliage rather than a spindle
			var spin = w.Range(0, 360);
			for (var i = 0; i < 9; i++)
			{
				var t = Mathf.Lerp(0.12f, 0.78f, (i + w.Range(0.2f, 0.8f)) / 9);
				var r = widest * Profile(t);
				var at = new Vector3(0, Mathf.Lerp(bottom, 1, t), 0) + lean * t * t + Heading(spin + i * 137.5f) * r * 0.8f;
				w.Cluster(at, new Vector3(r * 0.45f, r * 1.3f, r * 0.45f), 0, 0.12f, Tone(w, tones, w.Range(-0.5f, 0.8f)));
			}
		}

		private static Color Vary(TreeWriter w, Color c) => w.Vary(c, 0.06f);

		/// Acacia: a trunk forking low into wide limbs that fork again, under a flat, layered umbrella
		private static void Acacia(TreeWriter w, Color leaves, Color bark)
		{
			var fork = new Vector3(0, w.Range(0.28f, 0.34f), 0) + Heading(w.Range(0, 360)) * 0.04f;
			Trunk(w, fork, 0.048f, 0.04f, 6, bark, 0.4f, 0.03f);
			var limbs = new List<List<Vector3>>();
			var count = 2 + w.Int(2);
			var spin = w.Range(0, 360);
			const float canopy = 0.8f;
			for (var j = 0; j < count; j++)
			{
				var a = spin + j * 360f / count + w.Range(-20, 20);
				var end = Heading(a) * w.Range(0.24f, 0.32f) + Vector3.up * w.Range(0.58f, 0.64f);
				var limb = w.Path(fork, end, 2, Vector3.up * 0.02f, 0.01f);
				w.Limb(limb, TreeWriter.Taper(limb.Count, 0.032f, 0.022f), 5, bark);
				limbs.Add(limb);
				for (var k = -1; k <= 1; k += 2)
				{
					var tip = Heading(a + k * w.Range(20, 35)) * w.Range(0.38f, 0.5f) + Vector3.up * (canopy - 0.04f);
					var sub = w.Path(end, tip, 2, Vector3.up * 0.015f, 0.01f);
					w.Limb(sub, TreeWriter.Taper(sub.Count, 0.02f, 0.008f), 4, bark);
					limbs.Add(sub);
				}
			}

			// The umbrella: flat clusters over a disc, the outer ones a little lower, and a smaller layer on top
			var tones = Tones(leaves);
			var turn = w.Range(0, 360);
			const int lower = 11;
			for (var i = 0; i < lower; i++)
			{
				var r = Mathf.Sqrt((i + 0.5f) / lower) * 0.55f;
				var at = Heading(turn + i * 137.5f) * r + Vector3.up * (canopy - r * r * 0.18f + w.Range(-0.015f, 0.015f));
				Twig(w, limbs, at, 0.008f, bark);
				var size = w.Range(0.19f, 0.24f);
				w.Cluster(at, new Vector3(size, size * 0.45f, size), 1, 0.12f, Tone(w, tones, r < 0.3f ? 0.3f : -0.2f));
			}

			for (var i = 0; i < 5; i++)
			{
				var r = Mathf.Sqrt((i + 0.5f) / 5) * 0.3f;
				var at = Heading(turn + 60 + i * 137.5f) * r + Vector3.up * (canopy + 0.06f);
				var size = w.Range(0.15f, 0.2f);
				w.Cluster(at, new Vector3(size, size * 0.4f, size), 0, 0.1f, Tone(w, tones, 0.8f));
			}
		}

		/// Palm: a tall, ringed trunk curving as it leans, a crown of long arching fronds with jagged leaflets, and a
		/// bunch of coconuts under them
		private static void Palm(TreeWriter w, Color leaves, Color bark)
		{
			// The trunk bends more towards the top, as a palm leaning out to the light does
			var lean = Heading(w.Range(0, 360)) * w.Range(0.06f, 0.17f);
			var tall = w.Range(0.74f, 0.82f);
			const int rings = 9;
			var path = new List<Vector3>();
			var radii = new List<float>();
			var bands = new List<Color>();
			Vector3 Spine(float t) => new Vector3(0, tall * t, 0) + lean * t * t;
			for (var k = 0; k < rings; k++)
			{
				// Each ring is a ledge: wide at its foot, stepping in just above, then tapering to the next ring
				var t = (float)k / rings;
				var r = Mathf.Lerp(0.034f, 0.024f, t);
				path.Add(Spine(t) - (k == 0 ? Vector3.up * 0.01f : Vector3.zero));
				radii.Add(r * 1.18f);
				path.Add(Spine(t + 0.012f));
				radii.Add(r);
				bands.Add(bark * 0.8f);
				bands.Add(bark);
			}

			path.Add(Spine(1));
			radii.Add(0.022f);
			w.Limb(path, radii, 7, bark, 0.25f, bands: bands);

			var top = Spine(1);
			var tones = Tones(leaves);
			w.Cluster(top + Vector3.up * 0.01f, new Vector3(0.045f, 0.035f, 0.045f), 0, 0.1f, Color.Lerp(bark, tones[0], 0.5f));

			// Coconuts: a bunch under the crown, round the top of the trunk
			var nuts = 3 + w.Int(6);
			var nut = new Color(0.40f, 0.38f, 0.16f);
			var spin = w.Range(0, 360);
			for (var i = 0; i < nuts; i++)
			{
				var at = top + Heading(spin + i * 137.5f) * w.Range(0.034f, 0.05f) - Vector3.up * w.Range(0.025f, 0.055f);
				w.Cluster(at, Vector3.one * w.Range(0.024f, 0.03f), 0, 0.06f, w.Vary(nut, 0.08f));
			}

			// Fronds: spread round the crown, the upper ones rising before they arch over, the lower ones drooping
			var fronds = 7 + w.Int(4);
			var turn = w.Range(0, 360);
			for (var i = 0; i < fronds; i++)
			{
				var heading = Heading(turn + i * 360f / fronds + w.Range(-12, 12));
				var rise = i % 2 == 0 ? w.Range(35, 55) : w.Range(5, 25);
				Frond(w, top + Vector3.up * 0.01f, heading, rise, w.Range(0.48f, 0.6f), Tone(w, tones, w.Range(-0.3f, 0.8f)));
			}
		}

		/// A pinnate frond: a rachis rising at rise degrees and bending down under its weight, with a leaflet
		/// either side of each step as a jagged saw-tooth strip hanging into a shallow V. Both faces are drawn
		/// (a frond is seen from below as well as above), the under one darker.
		private static void Frond(TreeWriter w, Vector3 from, Vector3 heading, float rise, float length, Color colour)
		{
			const int steps = 10;
			var side = Vector3.Cross(Vector3.up, heading);
			var e = rise * Mathf.Deg2Rad;
			var spine = new Vector3[steps + 1];
			for (var k = 0; k <= steps; k++)
			{
				var s = (float)k / steps * length;
				spine[k] = from + heading * (s * Mathf.Cos(e)) + Vector3.up * (s * Mathf.Sin(e) - 1.6f * s * s);
			}

			var under = colour * 0.62f;
			under.a = 1;
			for (var k = 0; k < steps; k++)
			{
				var t = (k + 1f) / steps;
				var width = 0.12f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 0.96f, t)), 0.7f) * w.Range(0.85f, 1.1f);
				var along = spine[k + 1] - spine[k];
				var up = Vector3.Cross(along, side).normalized;
				if (Vector3.Dot(up, Vector3.up) < 0)
				{
					up = -up;
				}

				for (var lr = -1; lr <= 1; lr += 2)
				{
					// The leaflet's tip points forward along the frond and hangs below the rachis
					var tip = spine[k + 1] + along * 0.35f + side * (lr * width) - Vector3.up * width * 0.45f;
					w.Face(w.Vary(colour, 0.07f), up, spine[k], spine[k + 1], tip);
					w.Face(w.Vary(under, 0.05f), -up, spine[k], spine[k + 1], tip);
				}
			}
		}

		/// Fruit tree: an orchard tree, a short trunk under a few big rounded clusters, with fruit hanging in and
		/// below the leaves in its own colour
		private static void FruitTree(TreeWriter w, Color leaves, Color bark, Color fruit)
		{
			var fork = new Vector3(0, w.Range(0.27f, 0.33f), 0) + Heading(w.Range(0, 360)) * 0.02f;
			Trunk(w, fork, 0.05f, 0.038f, 6, bark, 0.35f, 0.015f);
			var centre = new Vector3(0, 0.6f, 0);
			var radii = new Vector3(0.42f, 0.3f, 0.42f) * w.Range(0.92f, 1.08f);
			var limbs = Limbs(w, fork, 3 + w.Int(2), centre, new Vector3(0.24f, 0.28f, 0.24f), -0.02f, 0.03f, 0.012f, bark, false);
			var placed = new List<(Vector3 At, Vector3 Dir, float R)>();
			var squash = new Vector3(1, 0.88f, 1);
			Crown(w, limbs, Shell(w, centre, radii, 9 + w.Int(2), -0.45f, 0.15f), 0.19f, squash, 0.12f, leaves, bark, 0.01f, placed);

			// Fruit sits half sunk in the clusters' lower sides, where it hangs and shows
			var count = 8 + w.Int(11);
			for (var i = 0; i < count; i++)
			{
				var (at, _, r) = placed[w.Int(placed.Count)];
				var y = w.Range(-0.95f, 0.15f);
				var dir = Heading(w.Range(0, 360)) * Mathf.Sqrt(1 - y * y) + Vector3.up * y;
				// Big enough to read from a path (a little larger than life), and standing out of the leaves
				var size = w.Range(0.034f, 0.042f);
				w.Cluster(at + Vector3.Scale(dir * (r * 0.98f + size * 0.4f), squash), Vector3.one * size, 0, 0.06f, w.Vary(fruit, 0.08f));
			}
		}
	}
}
