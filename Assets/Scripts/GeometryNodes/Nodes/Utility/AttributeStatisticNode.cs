using UnityEngine;

namespace GeometryNodes
{
	/// Min, max, mean and sum of a field over a geometry's domain, as single values
	[GeoNode("Utility/Attribute Statistic")]
	public class AttributeStatisticNode : GeoNode
	{
		public override void Define()
		{
			SettingDomain();
			InGeometry();
			InSelection();
			InFloat("Attribute");
			Out("Mean", ValueKind.Float);
			Out("Min", ValueKind.Float);
			Out("Max", ValueKind.Float);
			Out("Sum", ValueKind.Float);
			Out("Range", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead();
			var fc = new FieldContext(g, ctx.SettingDomain());
			var sel = ctx.Field("Selection").Bools(fc);
			var v = ctx.Field("Attribute").Floats(fc);
			var min = float.MaxValue;
			var max = float.MinValue;
			var sum = 0f;
			var n = 0;
			for (var i = 0; i < v.Length; i++)
			{
				if (!sel[i])
				{
					continue;
				}
				min = Mathf.Min(min, v[i]);
				max = Mathf.Max(max, v[i]);
				sum += v[i];
				n++;
			}

			if (n == 0)
			{
				min = max = 0;
			}
			ctx.Set("Mean", n > 0 ? sum / n : 0);
			ctx.Set("Min", min);
			ctx.Set("Max", max);
			ctx.Set("Sum", sum);
			ctx.Set("Range", max - min);
		}
	}
}
