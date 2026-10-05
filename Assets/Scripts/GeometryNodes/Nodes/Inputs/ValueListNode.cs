using System.Collections.Generic;
using System.Globalization;

namespace GeometryNodes
{
	/// A list of numbers typed as text ("0.5 1 0.25 ..."; spaces, commas or semicolons) as a field: each element takes
	/// the number at its index on the domain it is read on, and Default past the end. For data made elsewhere (a
	/// painted mask, a material per face) to go with a mesh from Mesh From Text.
	[GeoNode("Input/Value List")]
	public class ValueListNode : GeoNode
	{
		public override void Define()
		{
			InString("Values", "0 1");
			InFloat("Default");
			Out("Value", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var values = Parse(ctx.String("Values"));
			var fallback = ctx.Float("Default");
			ctx.Set("Value", Field.Of(c =>
			{
				var r = new float[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = i < values.Count ? values[i] : fallback;
				}

				return r;
			}));
		}

		public static List<float> Parse(string text)
		{
			var r = new List<float>();
			foreach (var part in (text ?? "").Split(' ', ',', ';', '\n', '\t'))
			{
				if (part.Length > 0 && float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
				{
					r.Add(f);
				}
			}

			return r;
		}
	}
}
