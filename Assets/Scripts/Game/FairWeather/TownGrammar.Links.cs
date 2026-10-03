using System.Collections.Generic;
using UnityEngine;
using Form = FairWeather.Buildings.Form;

namespace FairWeather
{
	/// Skywalk links: the glass bridge from a skywalk to a door in the building's facade, with its landing, traced against the building's own faces. Part of the building grammar (TownGrammar.cs has the shared shapes and planting)
	public partial class TownGrammar
	{
		/// A glass-sided bridge from the skywalk beside the building across to a door in its real facade: the link is
		/// traced from the skywalk towards the building's axis at door height, against the building's own faces, and
		/// ends where it first meets them (a curved tower's glass, a dome's drum, a tier's edge)
		/// How deep the landing in front of a skywalk link's door is
		private const float LandingDepth = 2.4f;

		private void SkywalkLink(Buildings.Building b)
		{
			var z = b.linkHeight - b.ground;
			var from = RingSpace.ToLocal(b.linkTo.x, b.linkTo.y, b.linkHeight);
			var origin = from + _z * 1.3f;
			var toward = P(0, 0, z + 1.3f) - origin;
			toward -= _z * Vector3.Dot(toward, _z);
			var reach = toward.magnitude;
			var dir = toward / Mathf.Max(reach, 1e-3f);
			var hit = Trace(origin, dir, reach);
			Vector3 end;
			if (hit < reach)
			{
				end = from + dir * hit;
				var local = end - _origin;
				var at = new Vector2(Vector3.Dot(local, _x), Vector3.Dot(local, _y));
				var outward = -new Vector2(Vector3.Dot(dir, _x), Vector3.Dot(dir, _y)).normalized;
				Door(at - outward * 0.1f, outward, z, 1.8f, 2.4f);

				// A landing in front of the door: a deck wider than the bridge, railed in glass at its sides and at the
				// front either side of the bridge, so the way arrives somewhere rather than at a wall. The bridge stops
				// at the landing's front edge
				var side = Vector3.Cross(_z, dir).normalized;
				var deckCentre = end - dir * LandingDepth / 2 - _z * 0.25f;
				_kit.Box(deckCentre, side * 2.3f, _z * 0.25f, dir * (LandingDepth / 2), WarmWhite);
				foreach (var sign in new[] { -1f, 1f })
				{
					var rail = end - dir * LandingDepth / 2 + side * sign * 2.25f + _z * 0.55f;
					_kit.Box(rail, side * 0.05f, _z * 0.55f, dir * (LandingDepth / 2), Glass);
					var front = end - dir * (LandingDepth - 0.05f) + side * sign * 1.9f + _z * 0.55f;
					_kit.Box(front, side * 0.4f, _z * 0.55f, dir * 0.05f, Glass);
				}

				end -= dir * LandingDepth;
			}
			else
			{
				end = RingSpace.ToLocal(b.linkFrom.x, b.linkFrom.y, b.linkHeight);
			}

			var ring = RingSpace.FromLocal(end);
			// From the skywalk's edge, not its middle, so the link's railings don't run across the skywalk
			var start = RingSpace.FromLocal(from + dir * 2.05f);
			var points = new List<Vector3>
			{
				new(start.x, start.y, b.linkHeight),
				new(start.x + RingSpace.Delta(start.x, ring.x), ring.y, b.linkHeight),
			};
			_kit.Sweep(points, -1.5f, 1.5f, -0.5f, 0, WarmWhite, false);
			_kit.Sweep(points, -1.5f, -1.4f, 0, 1.1f, Glass, false);
			_kit.Sweep(points, 1.4f, 1.5f, 0, 1.1f, Glass, false);
		}

		/// Distance along a ray to this building's first face that faces it (Möller-Trumbore), or infinity
		private float Trace(Vector3 origin, Vector3 dir, float maxDistance)
		{
			var best = float.PositiveInfinity;
			var v = _kit.Vertices;
			var t = _kit.Triangles;
			for (var k = _triangleStart; k + 2 < t.Count; k += 3)
			{
				var a = v[t[k]];
				var e1 = v[t[k + 1]] - a;
				var e2 = v[t[k + 2]] - a;
				var normal = Vector3.Cross(e1, e2);
				if (normal.sqrMagnitude < 1e-8f) continue;
				var p = Vector3.Cross(dir, e2);
				var det = Vector3.Dot(e1, p);
				if (Mathf.Abs(det) < 1e-8f) continue;
				var inv = 1 / det;
				var o = origin - a;
				var u = Vector3.Dot(o, p) * inv;
				if (u < 0 || u > 1) continue;
				var q = Vector3.Cross(o, e1);
				var w = Vector3.Dot(dir, q) * inv;
				if (w < 0 || u + w > 1) continue;
				var d = Vector3.Dot(e2, q) * inv;
				if (d > 0.3f && d < best && d < maxDistance) best = d;
			}

			return best;
		}
	}
}
