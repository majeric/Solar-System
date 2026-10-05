using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GeometryNodes
{
	/// A mesh typed as text, for a hand-made cage or a shape measured elsewhere: Points "x,y,z; x,y,z; ..." and Faces
	/// "0 1 2 3; 3 2 4; ..." (point indices, spaces or commas, wound so the first edges' cross product points out).
	/// Faces naming a missing point, or with fewer than three, are skipped.
	[GeoNode("Mesh/Mesh From Text")]
	public class MeshFromTextNode : GeoNode
	{
		public override void Define()
		{
			InString("Points", "0,0,0; 0,0,1; 1,0,1; 1,0,0");
			InString("Faces", "0 1 2 3");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", new Geometry { Mesh = Parse(ctx.String("Points"), ctx.String("Faces")) });
		}

		public static MeshData Parse(string points, string faces)
		{
			var m = new MeshData();
			foreach (var token in (points ?? "").Split(';', '\n'))
			{
				var v = new float[3];
				var n = 0;
				foreach (var part in token.Split(','))
				{
					var s = part.Trim();
					if (s.Length > 0 && n < 3 && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
					{
						v[n++] = f;
					}
				}

				if (n >= 2)
				{
					m.AddPoint(new Vector3(v[0], v[1], n > 2 ? v[2] : 0));
				}
			}

			foreach (var token in (faces ?? "").Split(';', '\n'))
			{
				var corners = new List<int>();
				var valid = true;
				foreach (var part in token.Split(' ', ',', '\t'))
				{
					var s = part.Trim();
					if (s.Length == 0)
					{
						continue;
					}
					if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) || i < 0 || i >= m.PointCount)
					{
						valid = false;
					}
					corners.Add(i);
				}

				if (valid && corners.Count >= 3)
				{
					m.AddFace(corners);
				}
			}

			return m;
		}

		/// The text for Points and Faces from arrays, the other way round (for builders and tests)
		public static (string points, string faces) Format(IList<Vector3> points, IList<int[]> faces)
		{
			var p = new List<string>();
			foreach (var v in points)
			{
				p.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", v.x, v.y, v.z));
			}
			var f = new List<string>();
			foreach (var face in faces)
			{
				f.Add(string.Join(" ", face));
			}
			return (string.Join("; ", p), string.Join("; ", f));
		}
	}
}
