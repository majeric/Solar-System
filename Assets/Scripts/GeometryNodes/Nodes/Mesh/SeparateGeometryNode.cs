using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Separate Geometry")]
	public class SeparateGeometryNode : GeoNode
	{
		public override void Define()
		{
			SettingDomain();
			InGeometry();
			InSelection();
			OutGeometry("Selection");
			OutGeometry("Inverted");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead();
			var domain = ctx.SettingDomain();
			var sel = ctx.Field("Selection");
			ctx.Set("Selection", Keep(g.Clone(), domain, sel, false));
			ctx.Set("Inverted", Keep(g.Clone(), domain, sel, true));
		}

		/// The geometry with the selected elements kept (or removed when invert)
		public static Geometry Keep(Geometry g, Domain domain, Field selection, bool invert)
		{
			bool[] Selected(int count, Domain d)
			{
				var s = selection.Bools(new FieldContext(g, d, count));
				if (invert)
				{
					for (var i = 0; i < s.Length; i++)
					{
						s[i] = !s[i];
					}
				}

				return s;
			}

			switch (domain)
			{
				case Domain.Face when g.Mesh != null:
					g.Mesh = g.Mesh.KeepFaces(Selected(g.Mesh.FaceCount, Domain.Face));
					break;
				case Domain.Point:
					if (g.Mesh != null && g.Mesh.PointCount > 0)
					{
						var keepPoint = Selected(g.Mesh.PointCount, Domain.Point);
						var keepFace = new bool[g.Mesh.FaceCount];
						for (var f = 0; f < keepFace.Length; f++)
						{
							keepFace[f] = true;
							for (var i = 0; i < g.Mesh.FaceSize[f]; i++)
							{
								if (!keepPoint[g.Mesh.Corner(f, i)])
								{
									keepFace[f] = false;
								}
							}
						}

						g.Mesh = g.Mesh.KeepFaces(keepFace);
					}
					else if (g.Points != null && g.Points.Count > 0)
					{
						var keep = Selected(g.Points.Count, Domain.Point);
						var kept = new List<int>();
						for (var i = 0; i < keep.Length; i++)
						{
							if (keep[i])
							{
								kept.Add(i);
							}
						}

						var cloud = new PointCloud();
						foreach (var i in kept)
						{
							cloud.Positions.Add(g.Points.Positions[i]);
						}

						cloud.Attrs.CopyFrom(g.Points.Attrs, kept);
						g.Points = cloud;
					}
					else if (g.Curves != null && g.Curves.PointCount > 0)
					{
						var keep = Selected(g.Curves.PointCount, Domain.Point);
						var c = new CurveData();
						var kept = new List<int>();
						for (var s = 0; s < g.Curves.SplineCount; s++)
						{
							var pts = new List<Vector3>();
							for (var i = 0; i < g.Curves.SplineSize[s]; i++)
							{
								var k = g.Curves.SplineStart[s] + i;
								if (!keep[k])
								{
									continue;
								}

								pts.Add(g.Curves.Positions[k]);
								kept.Add(k);
							}

							if (pts.Count > 0)
							{
								c.AddSpline(pts, g.Curves.Cyclic[s]);
							}
						}

						c.PointAttrs.CopyFrom(g.Curves.PointAttrs, kept);
						g.Curves = c;
					}

					break;
				case Domain.Curve when g.Curves != null:
				{
					var keep = Selected(g.Curves.SplineCount, Domain.Curve);
					var c = new CurveData();
					var keptPoints = new List<int>();
					var keptSplines = new List<int>();
					for (var s = 0; s < g.Curves.SplineCount; s++)
					{
						if (!keep[s])
						{
							continue;
						}

						var pts = new List<Vector3>();
						for (var i = 0; i < g.Curves.SplineSize[s]; i++)
						{
							pts.Add(g.Curves.Point(s, i));
							keptPoints.Add(g.Curves.SplineStart[s] + i);
						}

						c.AddSpline(pts, g.Curves.Cyclic[s]);
						keptSplines.Add(s);
					}

					c.PointAttrs.CopyFrom(g.Curves.PointAttrs, keptPoints);
					c.SplineAttrs.CopyFrom(g.Curves.SplineAttrs, keptSplines);
					g.Curves = c;
					break;
				}
				case Domain.Instance when g.Instances != null:
				{
					var keep = Selected(g.Instances.Count, Domain.Instance);
					var d = new InstanceData();
					var kept = new List<int>();
					for (var i = 0; i < keep.Length; i++)
					{
						if (!keep[i])
						{
							continue;
						}

						d.RefIndex.Add(d.AddRef(g.Instances.Refs[g.Instances.RefIndex[i]]));
						d.Transforms.Add(g.Instances.Transforms[i]);
						kept.Add(i);
					}

					d.Attrs.CopyFrom(g.Instances.Attrs, kept);
					g.Instances = d;
					break;
				}
			}

			return g;
		}
	}
}
