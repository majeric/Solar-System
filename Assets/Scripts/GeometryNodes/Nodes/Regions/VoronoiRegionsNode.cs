using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Voronoi cells of the seed points in plan, clipped to a rectangle (or the hull of a Boundary geometry), each
	/// shrunk by half the gap so paths run between them. Region faces: "region" is the seed's index, and the seed's
	/// point attributes are carried onto its face.
	[GeoNode("Region/Voronoi Regions")]
	public class VoronoiRegionsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Points");
			InVector("Boundary Size", new Vector3(20, 0, 20));
			InGeometry("Boundary");
			InFloat("Gap");
			OutGeometry("Regions");
		}

		public override void Run(NodeContext ctx)
		{
			var pts = ctx.GeometryRead("Points");
			var domain = pts.Count(Domain.Point) > 0 ? Domain.Point : Domain.Instance;
			var seeds = pts.Positions(domain);

			var y = 0f;
			List<Vector2> boundary = null;
			var bg = ctx.GeometryRead("Boundary");
			var bp = ctx.IsConnected("Boundary") ? bg.Positions(Domain.Point) : null;
			if (bp != null && bp.Length >= 3)
			{
				var plan = new List<Vector2>(bp.Length);
				foreach (var p in bp)
				{
					plan.Add(new Vector2(p.x, p.z));
					y += p.y;
				}

				y /= bp.Length;
				boundary = RegionOps.Clean(RegionOps.ConvexHull(plan));
			}

			if (boundary == null || boundary.Count < 3)
			{
				y = 0;
				var size = ctx.Vector("Boundary Size");
				var hx = Mathf.Abs(size.x) * 0.5f;
				var hz = Mathf.Abs(size.z) * 0.5f;
				boundary = new List<Vector2> { new(-hx, -hz), new(hx, -hz), new(hx, hz), new(-hx, hz) };
			}

			var m = Cells(seeds, boundary, Mathf.Max(0, ctx.Float("Gap")), y, out var seedOfFace);

			// The seeds' attributes onto their faces, then the region id
			var attrs = pts.Attributes(domain);
			if (attrs != null)
			{
				foreach (var name in new List<string>(attrs.Names))
				{
					var a = attrs.Get(name);
					if (a.Count != seeds.Length)
					{
						continue;
					}
					var f = Attribute.Blank(a.Kind, m.FaceCount);
					for (var i = 0; i < seedOfFace.Count; i++)
					{
						f.Data.SetValue(a.Data.GetValue(seedOfFace[i]), i);
					}
					m.FaceAttrs.Set(name, f);
				}
			}

			m.FaceAttrs.Set(RegionOps.RegionAttribute, seedOfFace.ToArray());
			ctx.Set("Regions", new Geometry { Mesh = m });
		}

		/// Each seed's cell: the boundary clipped by the bisectors with its neighbours, nearest first. Seeds are
		/// bucketed on a grid and visited ring by ring; once the next ring is further than twice the cell's reach,
		/// no seed beyond can cut it. Seeds whose cell is empty (outside the boundary) get no face.
		public static MeshData Cells(IList<Vector3> seeds3, List<Vector2> boundary, float gap, float y, out List<int> seedOfFace)
		{
			var m = new MeshData();
			seedOfFace = new List<int>();
			var n = seeds3.Count;
			if (n == 0)
			{
				return m;
			}
			var s = new Vector2[n];
			var min = new Vector2(float.MaxValue, float.MaxValue);
			var max = new Vector2(float.MinValue, float.MinValue);
			for (var i = 0; i < n; i++)
			{
				s[i] = new Vector2(seeds3[i].x, seeds3[i].z);
				min = Vector2.Min(min, s[i]);
				max = Vector2.Max(max, s[i]);
			}

			var side = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(n)));
			var cell = Mathf.Max(Mathf.Max(max.x - min.x, max.y - min.y) / side, 1e-4f);
			var nx = Mathf.Min(side, Mathf.FloorToInt((max.x - min.x) / cell)) + 1;
			var nz = Mathf.Min(side, Mathf.FloorToInt((max.y - min.y) / cell)) + 1;
			var buckets = new List<int>[nx * nz];
			int Cx(float x) => Mathf.Clamp(Mathf.FloorToInt((x - min.x) / cell), 0, nx - 1);
			int Cz(float z) => Mathf.Clamp(Mathf.FloorToInt((z - min.y) / cell), 0, nz - 1);
			for (var i = 0; i < n; i++)
			{
				(buckets[Cz(s[i].y) * nx + Cx(s[i].x)] ??= new List<int>()).Add(i);
			}

			for (var i = 0; i < n; i++)
			{
				var poly = new List<Vector2>(boundary);
				var reach = Reach(poly, s[i]);
				var cx = Cx(s[i].x);
				var cz = Cz(s[i].y);
				for (var r = 0; r <= Mathf.Max(nx, nz) && poly.Count >= 3; r++)
				{
					if (r > 0 && (r - 1) * cell > 2 * reach)
					{
						break;
					}
					for (var dz = -r; dz <= r && poly.Count >= 3; dz++)
					{
						for (var dx = -r; dx <= r && poly.Count >= 3; dx++)
					{
						if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r)
						{
							continue;
						}
						var x = cx + dx;
						var z = cz + dz;
						if (x < 0 || z < 0 || x >= nx || z >= nz)
						{
							continue;
						}
						var bucket = buckets[z * nx + x];
						if (bucket == null)
						{
							continue;
						}
						foreach (var j in bucket)
						{
							if (j == i)
							{
								continue;
							}
							var d = s[j] - s[i];
							if (d.sqrMagnitude < 1e-12f)
							{
								// Two seeds in one place: the first keeps the cell
								if (j < i)
								{
									poly.Clear();
								}
								if (poly.Count < 3)
								{
									break;
								}
								continue;
							}

							var dir = d.normalized;
							poly = RegionOps.Clip(poly, dir, Vector2.Dot(dir, (s[i] + s[j]) * 0.5f));
							if (poly.Count < 3)
							{
								break;
							}
						}

						if (poly.Count >= 3)
						{
							reach = Reach(poly, s[i]);
						}
					}
					}
				}

				poly = RegionOps.Clean(poly);
				if (poly.Count >= 3 && gap > 0)
				{
					poly = RegionOps.Inset(poly, gap * 0.5f);
				}
				if (poly.Count < 3)
				{
					continue;
				}
				RegionOps.AddFace(m, poly, y);
				seedOfFace.Add(i);
			}

			return m;
		}

		/// How far the cell reaches from its seed
		private static float Reach(List<Vector2> poly, Vector2 seed)
		{
			var r = 0f;
			foreach (var p in poly)
			{
				r = Mathf.Max(r, (p - seed).sqrMagnitude);
			}
			return Mathf.Sqrt(r);
		}
	}
}
