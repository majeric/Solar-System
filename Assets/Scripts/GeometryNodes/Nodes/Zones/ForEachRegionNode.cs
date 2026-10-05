using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Runs the Graph once per region and joins what the runs make. A region is a mesh face lying in plan (XZ,
	/// facing +Y) with an int face attribute "region". The body gets, when it declares them: "Region" (the face as
	/// a mesh and its outline as a cyclic curve, both keeping the face's attributes), "Region Index", "Region ID"
	/// ("region", else the index), "Centre", "Area" and "Seed" (hashed from the id, so each region varies).
	[GeoNode("Group/For Each Region")]
	public class ForEachRegionNode : GraphBodyNode
	{
		private static readonly string[] ReservedNames = { "Region", "Region Index", "Region ID", "Centre", "Area", "Seed" };
		protected override string[] Reserved => ReservedNames;

		public override void Define()
		{
			// Each run's mesh its own object ("City/Core/Villa 12"), found and traced in the scene (GraphSource)
			SettingToggle("Name Each Run", true);
			InGeometry("Regions");
			InObject("Graph");
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var graph = ctx.Object("Graph") as GeometryGraph;
			var mesh = ctx.GeometryRead("Regions").Mesh;
			if (graph == null || mesh == null || mesh.FaceCount == 0)
			{
				ctx.Set("Geometry", Geometry.Empty);
				return;
			}

			var shared = PassThrough(ctx, graph);
			var wantsRegion = graph.Input("Region") != null;
			var ids = mesh.FaceAttrs.Get("region")?.Ints();
			var parts = new List<Geometry>(mesh.FaceCount);
			var naming = ctx.SettingBool("Name Each Run");
			var place = ctx.Evaluator?.Place;
			for (var f = 0; f < mesh.FaceCount; f++)
			{
				ctx.CheckBudget();
				var id = ids != null ? ids[f] : f;
				var parameters = new Dictionary<string, object>(shared)
				{
					["Region Index"] = f,
					["Region ID"] = id,
					["Centre"] = mesh.FaceCentre(f),
					["Area"] = mesh.FaceArea(f),
					["Seed"] = Seed(id),
				};
				if (wantsRegion)
				{
					parameters["Region"] = Region(mesh, f);
				}
				var run = RunBody(ctx, graph, parameters, $"Region {f}");
				if (naming)
				{
					// A body that hands back a shared input would otherwise name the caller's (perhaps kept) geometry
					foreach (var v in shared.Values)
					{
						if (ReferenceEquals(v, run))
						{
							run = run.Clone();
						}
					}
					run.NameUnnamedFaces((string.IsNullOrEmpty(place) ? "" : place + "/") + graph.Name + " " + id, graph);
				}

				parts.Add(run);
				ctx.ReportProgress((f + 1f) / mesh.FaceCount);
			}

			ctx.Set("Geometry", Geometry.Join(parts));
		}

		public static int Seed(int regionId) => (int)(GeoRandom.Hash(regionId, 0x2545F491) & 0x7FFFFFFF);

		/// One face of mesh as its own geometry: the face, and its outline as a cyclic curve in the same order
		public static Geometry Region(MeshData mesh, int f)
		{
			var n = mesh.FaceSize[f];
			var start = mesh.FaceStart[f];
			var points = new int[n];
			var corners = new int[n];
			var positions = new Vector3[n];
			var face = new MeshData();
			for (var i = 0; i < n; i++)
			{
				corners[i] = start + i;
				points[i] = mesh.Corners[start + i];
				positions[i] = mesh.Positions[points[i]];
				face.Positions.Add(positions[i]);
				face.Corners.Add(i);
			}

			face.FaceStart.Add(0);
			face.FaceSize.Add(n);
			var faceIndex = new[] { f };
			face.PointAttrs.CopyFrom(mesh.PointAttrs, points);
			face.FaceAttrs.CopyFrom(mesh.FaceAttrs, faceIndex);
			face.CornerAttrs.CopyFrom(mesh.CornerAttrs, corners);

			var outline = new CurveData();
			outline.AddSpline(positions, true);
			outline.PointAttrs.CopyFrom(mesh.PointAttrs, points);
			outline.SplineAttrs.CopyFrom(mesh.FaceAttrs, faceIndex);
			return new Geometry { Mesh = face, Curves = outline };
		}
	}
}
