using System.Collections;
using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace HumbleAbode
{
	/// The ruins: the older, deliberate layer, what was taken down for the rewilding. Over part of a ruins region, laid
	/// square to one old plan: foundations (low broken walls round a floor of paving with gaps for the grass), the stumps
	/// of round towers broken off higher on one side, a line of plinths with broken columns and a fallen column or two,
	/// stretches of long wall, and rubble. Stone-coloured, weathered, mossed on the tops, partly sunk; the wild grows
	/// among them (they cut nothing out of it). Built in the ruin's own frame (y up) on its read ground.
	internal static class LandmarkRuins
	{
		/// How far from the spot the ruins spread (m)
		private const float Reach = 50;

		public static IEnumerator Build(LandmarkBuilder b, Landmark l)
		{
			var g = l.Ground;
			var rng = new System.Random(l.Region * 104729 + 3);
			var kit = new MeshKit(GroundSpace.Ring);
			var taken = new List<Vector3>();

			var foundations = 3 + rng.Next(3);
			for (var k = 0; k < foundations; k++)
			{
				var hx = Range(rng, 4, 9);
				var hz = Range(rng, 3, 6);
				if (Find(g, rng, taken, new Vector2(hx, hz), 2.5f, out var c))
				{
					Foundation(b, l, kit, rng, c, hx, hz);
				}
				yield return "foundation";
			}

			var towers = 1 + rng.Next(2);
			for (var k = 0; k < towers; k++)
			{
				var r = Range(rng, 2.6f, 4.2f);
				if (Find(g, rng, taken, new Vector2(r + 2, r + 2), 2.5f, out var c))
				{
					Tower(b, l, kit, rng, c, r);
				}
				yield return "tower";
			}

			var columns = 4 + rng.Next(4);
			var along = rng.NextDouble() < 0.5;
			var half = (columns - 1) * 3.2f / 2 + 1.5f;
			if (Find(g, rng, taken, along ? new Vector2(half, 5) : new Vector2(5, half), 2, out var line))
			{
				Colonnade(b, l, kit, rng, line, columns, along);
			}

			yield return "colonnade";

			var walls = rng.Next(3);
			for (var k = 0; k < walls; k++)
			{
				var length = Range(rng, 10, 24);
				var alongX = rng.NextDouble() < 0.5;
				var size = alongX ? new Vector2(length / 2, 1) : new Vector2(1, length / 2);
				if (Find(g, rng, taken, size, 4, out var c))
				{
					var d = alongX ? Vector2.right : Vector2.up;
					Wall(b, l, kit, rng, c - d * length / 2, c + d * length / 2, 0.8f, Range(rng, 1.2f, 2.8f), 0.2f, Stone(rng));
				}

				yield return "wall";
			}

			var rubble = 12 + rng.Next(10);
			for (var k = 0; k < rubble; k++)
			{
				var p = Random(rng) * Reach;
				Rubble(kit, g, rng, p, Stone(rng));
			}

			yield return "rubble";
			b.Finish(l, kit);
		}

		// ------------------------------------------------------------------------------------------------------------

		private static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

		/// A point in the unit disc, evenly
		private static Vector2 Random(System.Random rng)
		{
			var a = (float)rng.NextDouble() * Mathf.PI * 2;
			return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Sqrt((float)rng.NextDouble());
		}

		private static Color Stone(System.Random rng) => LandmarkShapes.Stone(rng);

		/// A face's own shade of a piece's stone
		private static Color Vary(Color c, System.Random rng)
		{
			var f = Range(rng, 0.92f, 1.05f);
			return new Color(c.r * f, c.g * f, c.b * f, 1);
		}

		/// A place for a piece of a size: inside the ruins' reach, clear of the others, on dry ground rising no more than
		/// maxRise across it
		private static bool Find(LandmarkGround g, System.Random rng, List<Vector3> taken, Vector2 half, float maxRise, out Vector2 centre)
		{
			var r = half.magnitude;
			for (var tries = 0; tries < 16; tries++)
			{
				centre = Random(rng) * Mathf.Max(1, Reach - r);
				var clear = true;
				foreach (var t in taken)
				{
					if ((new Vector2(t.x, t.y) - centre).magnitude < r + t.z + 2)
					{
						clear = false;
					}
				}

				if (!clear)
				{
					continue;
				}
				// Strict at first; on steep ground, later tries take what slope there is (the walls follow the ground)
				var rise = tries < 8 ? maxRise : maxRise * 2.5f;
				if (!g.Span(centre, half, 0, out var low, out var high) || high - low > rise)
				{
					continue;
				}
				taken.Add(new Vector3(centre.x, centre.y, r));
				return true;
			}

			centre = Vector2.zero;
			return false;
		}

		/// A broken wall from a to b (points of the frame's ground plan): pieces about 1.6 m long, its top wandering
		/// between low and hMax above the ground, a gap now and then; a box collider for each unbroken run
		private static void Wall(LandmarkBuilder b, Landmark l, MeshKit kit, System.Random rng, Vector2 a, Vector2 to, float thick, float hMax,
			float gap, Color stone)
		{
			var g = l.Ground;
			var length = (to - a).magnitude;
			if (length < 0.5f)
			{
				return;
			}
			var dir = (to - a) / length;
			var n = Mathf.Max(1, Mathf.RoundToInt(length / 1.6f));
			var h = Range(rng, 0.3f, 1) * hMax;
			var joined = false;
			float lastTop = 0, runBase = 0, runTop = 0;
			var runStart = a;
			var runEnd = a;

			void Close()
			{
				if (!joined)
				{
					return;
				}
				joined = false;
				var len = (runEnd - runStart).magnitude;
				var height = runTop - runBase;
				if (len < 0.5f || height < 0.9f)
				{
					return;
				}
				var mid = (runStart + runEnd) / 2;
				b.Box(l, new Vector3(mid.x, runBase + height / 2, mid.y), Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)),
					new Vector3(thick, height, len));
			}

			for (var i = 0; i < n; i++)
			{
				var p0 = a + dir * (length * i / n);
				var p1 = a + dir * (length * (i + 1) / n);
				var g0 = g.Height(p0);
				var g1 = g.Height(p1);
				if (float.IsNaN(g0) || float.IsNaN(g1) || rng.NextDouble() < gap)
				{
					Close();
					continue;
				}

				var foot = Mathf.Min(g0, g1) - 0.5f;
				var top0 = joined ? lastTop : g0 + h;
				h = Mathf.Clamp(h + Range(rng, -0.45f, 0.45f) * hMax, 0.15f, hMax);
				var top1 = g1 + h;
				LandmarkShapes.WallPiece(kit, new Vector3(p0.x, foot, p0.y), new Vector3(p1.x, foot, p1.y), thick, top0, top1, Vary(stone, rng),
					LandmarkShapes.Mossed(stone, rng));
				if (!joined)
				{
					joined = true;
					runStart = p0;
					runBase = foot;
					runTop = Mathf.Min(top0, top1);
				}

				runEnd = p1;
				runBase = Mathf.Min(runBase, foot);
				runTop = Mathf.Min(runTop, Mathf.Min(top0, top1));
				lastTop = top1;
			}

			Close();
		}

		/// A building's foundation: four low broken walls (one with its doorway), perhaps a cross wall, and a floor of
		/// paving slabs, many gone
		private static void Foundation(LandmarkBuilder b, Landmark l, MeshKit kit, System.Random rng, Vector2 c, float hx, float hz)
		{
			var g = l.Ground;
			var stone = Stone(rng);
			var hMax = Range(rng, 0.8f, 2.4f);
			var corners = new[] { c + new Vector2(-hx, -hz), c + new Vector2(hx, -hz), c + new Vector2(hx, hz), c + new Vector2(-hx, hz) };
			var door = rng.Next(4);
			for (var k = 0; k < 4; k++)
			{
				var p = corners[k];
				var q = corners[(k + 1) % 4];
				if (k == door)
				{
					// A doorway in the middle
					var mid = (p + q) / 2;
					var d = (q - p).normalized;
					Wall(b, l, kit, rng, p, mid - d * 0.9f, 0.6f, hMax, 0.15f, stone);
					Wall(b, l, kit, rng, mid + d * 0.9f, q, 0.6f, hMax, 0.15f, stone);
				}
				else
				{
					Wall(b, l, kit, rng, p, q, 0.6f, hMax, 0.25f, stone);
				}
			}

			if (rng.NextDouble() < 0.5)
			{
				var x = c.x + Range(rng, -0.3f, 0.3f) * hx;
				Wall(b, l, kit, rng, new Vector2(x, c.y - hz + 0.3f), new Vector2(x, c.y + hz - 0.3f), 0.45f, hMax * 0.6f, 0.35f, stone);
			}

			// The floor, slab by slab, each following the ground and a little askew
			var floor = Color.Lerp(stone, LandmarkShapes.StoneLight, 0.4f);
			for (var x = -hx + 1.2f; x < hx - 0.8f; x += 1.8f)
			{
				for (var z = -hz + 1.2f; z < hz - 0.8f; z += 1.8f)
				{
					if (rng.NextDouble() < 0.45)
					{
						continue;
					}
					var p = c + new Vector2(x, z);
					var h = g.Height(p);
					if (float.IsNaN(h))
					{
						continue;
					}
					var tilt = Quaternion.Euler(Range(rng, -2.5f, 2.5f), Range(rng, -4, 4), Range(rng, -2.5f, 2.5f));
					LandmarkShapes.Block(kit, new Vector3(p.x, h - 0.1f, p.y), tilt * Vector3.right * 0.84f, tilt * Vector3.up * 0.14f,
						tilt * Vector3.forward * 0.84f, Vary(floor, rng), rng.NextDouble() < 0.5 ? Vary(floor, rng) : LandmarkShapes.Mossed(floor, rng));
				}
			}
		}

		/// A round tower's stump: a ring of wall broken off high on one side and low on the other, a doorway, and rubble
		/// fallen on the low side
		private static void Tower(LandmarkBuilder b, Landmark l, MeshKit kit, System.Random rng, Vector2 c, float radius)
		{
			var g = l.Ground;
			const int n = 12;
			const float thick = 0.9f;
			var stone = Stone(rng);
			var high = Range(rng, 3.5f, 9);
			var breakAt = Range(rng, 0, Mathf.PI * 2);
			var door = rng.Next(n);
			var points = new Vector2[n];
			var tops = new float[n];
			var foot = float.MaxValue;
			for (var k = 0; k < n; k++)
			{
				var a = 2 * Mathf.PI * k / n;
				points[k] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
				var gh = g.Height(points[k]);
				if (float.IsNaN(gh))
				{
					gh = g.Height(c);
				}
				foot = Mathf.Min(foot, gh);
				var share = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(a - breakAt), 1.5f);
				tops[k] = gh + Mathf.Lerp(0.4f, high, share) * Range(rng, 0.8f, 1.1f);
			}

			foot -= 0.6f;
			// Chords lengthened a little so the corners of neighbouring pieces meet
			var stretch = thick / 2 * Mathf.Tan(Mathf.PI / n);
			for (var k = 0; k < n; k++)
			{
				if (k == door)
				{
					continue;
				}
				var m = (k + 1) % n;
				var d = (points[m] - points[k]).normalized * stretch;
				var p0 = points[k] - d;
				var p1 = points[m] + d;
				LandmarkShapes.WallPiece(kit, new Vector3(p0.x, foot, p0.y), new Vector3(p1.x, foot, p1.y), thick, tops[k], tops[m], Vary(stone, rng),
					LandmarkShapes.Mossed(stone, rng));
				var top = Mathf.Min(tops[k], tops[m]);
				if (top - foot < 0.9f)
				{
					continue;
				}
				var mid = (points[k] + points[m]) / 2;
				var along = points[m] - points[k];
				b.Box(l, new Vector3(mid.x, (foot + top) / 2, mid.y), Quaternion.LookRotation(new Vector3(along.x, 0, along.y)),
					new Vector3(thick, top - foot, along.magnitude));
			}

			// Fallen blocks on the low side
			var low = c - new Vector2(Mathf.Cos(breakAt), Mathf.Sin(breakAt)) * (radius + 2);
			var blocks = 4 + rng.Next(5);
			for (var k = 0; k < blocks; k++)
			{
				Rubble(kit, g, rng, low + Random(rng) * 3, stone);
			}
		}

		/// A line of plinths, some carrying broken columns, some bare or gone, and a fallen column or two beside it
		private static void Colonnade(LandmarkBuilder b, Landmark l, MeshKit kit, System.Random rng, Vector2 c, int count, bool alongX)
		{
			var g = l.Ground;
			var stone = Color.Lerp(Stone(rng), LandmarkShapes.StoneLight, 0.5f);
			var dir = alongX ? Vector2.right : Vector2.up;
			var side = alongX ? Vector2.up : Vector2.right;
			const float spacing = 3.2f, columnRadius = 0.42f;
			for (var k = 0; k < count; k++)
			{
				if (rng.NextDouble() < 0.2)
				{
					continue;
				}
				var p = c + dir * ((k - (count - 1) / 2f) * spacing);
				var h = g.Height(p);
				if (float.IsNaN(h))
				{
					continue;
				}
				var w = Range(rng, 0.75f, 0.95f);
				var up = Range(rng, 0.5f, 1.1f);
				var tilt = Quaternion.Euler(Range(rng, -3, 3), 0, Range(rng, -3, 3));
				var foot = h - 0.6f;
				var centre = new Vector3(p.x, (foot + h + up) / 2, p.y);
				var half = (h + up - foot) / 2;
				LandmarkShapes.Block(kit, centre, tilt * Vector3.right * w, tilt * Vector3.up * half, tilt * Vector3.forward * w, Vary(stone, rng),
					LandmarkShapes.Mossed(stone, rng));
				b.Box(l, centre, tilt, new Vector3(2 * w, 2 * half, 2 * w));
				if (rng.NextDouble() < 0.7)
				{
					var height = Range(rng, 0.5f, 3.6f);
					var top = centre + tilt * Vector3.up * half;
					LandmarkShapes.BrokenColumn(kit, top, columnRadius, height, 10, rng, Vary(stone, rng), LandmarkShapes.Mossed(stone, rng));
					if (height > 1)
					{
						b.Box(l, top + Vector3.up * height / 2, Quaternion.identity, new Vector3(0.8f, height, 0.8f));
					}
				}
			}

			// Fallen columns, in drums, half sunk beside the line
			var fallen = 1 + rng.Next(2);
			for (var f = 0; f < fallen; f++)
			{
				var start = c + dir * Range(rng, -spacing, spacing) * (count / 2f) * 0.6f + side * (f == 0 ? 1 : -1) * Range(rng, 2.5f, 4);
				var angle = Range(rng, 0, 360);
				var drums = 2 + rng.Next(2);
				var p = start;
				for (var d = 0; d < drums; d++)
				{
					var turn = Quaternion.AngleAxis(angle + Range(rng, -8, 8), Vector3.up) * Vector3.forward;
					var len = Range(rng, 1.4f, 2.4f);
					var q = p + new Vector2(turn.x, turn.z) * len;
					var h0 = g.Height(p);
					var h1 = g.Height(q);
					if (float.IsNaN(h0) || float.IsNaN(h1))
					{
						break;
					}
					var y0 = h0 + columnRadius * 0.3f;
					var y1 = h1 + columnRadius * 0.3f;
					LandmarkShapes.LyingColumn(kit, new Vector3(p.x, y0, p.y), new Vector3(q.x, y1, q.y), columnRadius, 10, Vary(stone, rng),
						LandmarkShapes.Mossed(stone, rng));
					var mid = new Vector3((p.x + q.x) / 2, (y0 + y1) / 2, (p.y + q.y) / 2);
					b.Box(l, mid, Quaternion.LookRotation(new Vector3(q.x - p.x, y1 - y0, q.y - p.y)), new Vector3(0.75f, 0.75f, len));
					p = q + new Vector2(turn.x, turn.z) * 0.2f;
				}
			}
		}

		/// A fallen block, askew and half sunk
		private static void Rubble(MeshKit kit, LandmarkGround g, System.Random rng, Vector2 p, Color stone)
		{
			var h = g.Height(p);
			if (float.IsNaN(h) || !g.Dry(p.x, p.y))
			{
				return;
			}
			var size = Range(rng, 0.2f, 0.6f);
			var turn = Quaternion.Euler(Range(rng, -25, 25), Range(rng, 0, 360), Range(rng, -25, 25));
			LandmarkShapes.Block(kit, new Vector3(p.x, h + size * 0.2f, p.y), turn * Vector3.right * size * Range(rng, 0.8f, 1.6f),
				turn * Vector3.up * size * Range(rng, 0.5f, 0.9f), turn * Vector3.forward * size, Vary(stone, rng), LandmarkShapes.Mossed(stone, rng));
		}
	}
}
