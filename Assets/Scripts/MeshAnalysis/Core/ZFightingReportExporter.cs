using System.Globalization;
using System.Text;

namespace Heliopause.MeshAnalysis
{
	/// A report as CSV (one line per triangle pair) or JSON (the settings, the totals and every pair), written with invariant
	/// numbers so a comma decimal separator can't break either
	public static class ZFightingReportExporter
	{
		private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

		public static string ToCsv(ZFightingReport report, TriangleSet set)
		{
			StringBuilder csv = new StringBuilder();
			csv.AppendLine("kind,evidence,object_a,mesh_a,submesh_a,triangle_a,object_b,mesh_b,submesh_b,triangle_b,x,y,z,area_m2,separation_m,angle_deg,length_m,opposite_facing");
			foreach (ZFightingConflict c in report.Conflicts)
			{
				TriangleSource a = set.Sources[set.Source(c.TriangleA)], b = set.Sources[set.Source(c.TriangleB)];
				csv.Append(c.Kind).Append(',').Append(c.Evidence).Append(',')
					.Append(Cell(a.ObjectName)).Append(',').Append(Cell(a.MeshName)).Append(',').Append(set.Submesh(c.TriangleA)).Append(',').Append(set.Index(c.TriangleA)).Append(',')
					.Append(Cell(b.ObjectName)).Append(',').Append(Cell(b.MeshName)).Append(',').Append(set.Submesh(c.TriangleB)).Append(',').Append(set.Index(c.TriangleB)).Append(',')
					.Append(Number(c.Position.X)).Append(',').Append(Number(c.Position.Y)).Append(',').Append(Number(c.Position.Z)).Append(',')
					.Append(Number(c.Area)).Append(',').Append(Number(c.Separation)).Append(',').Append(Number(c.AngleDegrees)).Append(',').Append(Number(c.Length)).Append(',')
					.Append(c.OppositeFacing ? "true" : "false").AppendLine();
			}

			return csv.ToString();
		}

		public static string ToJson(ZFightingReport report, TriangleSet set)
		{
			StringBuilder json = new StringBuilder();
			ZFightingSettings s = report.Settings;
			json.Append("{\n  \"triangles\": ").Append(report.Triangles)
				.Append(",\n  \"degenerate\": ").Append(report.Degenerate)
				.Append(",\n  \"candidatePairs\": ").Append(report.CandidatePairs)
				.Append(",\n  \"dropped\": ").Append(report.Dropped)
				.Append(",\n  \"seconds\": ").Append(Number(report.Seconds))
				.Append(",\n  \"settings\": { \"distanceTolerance\": ").Append(Number(s.DistanceTolerance))
				.Append(", \"angleTolerance\": ").Append(Number(s.AngleTolerance))
				.Append(", \"minimumArea\": ").Append(Number(s.MinimumArea))
				.Append(", \"duplicateTolerance\": ").Append(Number(s.DuplicateTolerance))
				.Append(", \"coplanarTolerance\": ").Append(Number(s.CoplanarTolerance))
				.Append(", \"crossMesh\": ").Append(s.CrossMesh ? "true" : "false")
				.Append(", \"intersections\": ").Append(s.Intersections ? "true" : "false")
				.Append(", \"shallowAngle\": ").Append(Number(s.ShallowAngle))
				.Append(", \"ordinaryIntersections\": ").Append(s.OrdinaryIntersections ? "true" : "false")
				.Append(" },\n  \"conflicts\": [");
			for (int i = 0; i < report.Conflicts.Count; i++)
			{
				ZFightingConflict c = report.Conflicts[i];
				json.Append(i == 0 ? "\n" : ",\n")
					.Append("    { \"kind\": \"").Append(c.Kind).Append("\", \"evidence\": \"").Append(c.Evidence)
					.Append("\", \"a\": ").Append(Side(set, c.TriangleA)).Append(", \"b\": ").Append(Side(set, c.TriangleB))
					.Append(", \"position\": [").Append(Number(c.Position.X)).Append(", ").Append(Number(c.Position.Y)).Append(", ").Append(Number(c.Position.Z))
					.Append("], \"area\": ").Append(Number(c.Area)).Append(", \"separation\": ").Append(Number(c.Separation))
					.Append(", \"angle\": ").Append(Number(c.AngleDegrees)).Append(", \"length\": ").Append(Number(c.Length))
					.Append(", \"oppositeFacing\": ").Append(c.OppositeFacing ? "true" : "false").Append(" }");
			}

			json.Append("\n  ]\n}\n");
			return json.ToString();
		}

		private static string Side(TriangleSet set, int triangle)
		{
			TriangleSource source = set.Sources[set.Source(triangle)];
			return $"{{ \"object\": {Quote(source.ObjectName)}, \"mesh\": {Quote(source.MeshName)}, \"submesh\": {set.Submesh(triangle)}, \"triangle\": {set.Index(triangle)} }}";
		}

		private static string Number(double value) => value.ToString("R", Invariant);

		private static string Cell(string text)
		{
			text ??= "";
			return text.IndexOfAny(new[] { ',', '"', '\n' }) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
		}

		private static string Quote(string text)
		{
			StringBuilder quoted = new StringBuilder("\"");
			foreach (char ch in text ?? "")
			{
				switch (ch)
				{
					case '"':
						quoted.Append("\\\"");
						break;
					case '\\':
						quoted.Append("\\\\");
						break;
					case '\n':
						quoted.Append("\\n");
						break;
					default:
						if (ch < ' ')
						{
							quoted.Append("\\u").Append(((int)ch).ToString("x4", Invariant));
						}
						else
						{
							quoted.Append(ch);
						}

						break;
				}
			}

			return quoted.Append('"').ToString();
		}
	}
}
