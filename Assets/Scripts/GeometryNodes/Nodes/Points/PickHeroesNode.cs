using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A place's hero item (Majeric, 2026-10-01: "what's the hero item? Why am I here?"): from the incoming points, the
	/// Count with the highest Score, each at least Spacing from the others. Score is the art direction, a field
	/// weighing what makes a point stand out (age, height above its neighbours, room around it, how many paths see it).
	/// Heroes out one side, the rest the other, so the heroes get their special asset and the rest stay as they were.
	[GeoNode("Point/Pick Heroes")]
	public class PickHeroesNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Points");
			InFloat("Score");
			InInt("Count", 1);
			InFloat("Spacing", 50);
			OutGeometry("Heroes");
			OutGeometry("Rest");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Points");
			var cloud = g.Points;
			if (cloud == null || cloud.Count == 0)
			{
				ctx.Set("Heroes", Geometry.Empty);
				ctx.Set("Rest", g.Clone());
				return;
			}

			var score = ctx.Field("Score").Floats(new FieldContext(g, Domain.Point, cloud.Count));
			var order = new List<int>();
			for (var i = 0; i < cloud.Count; i++)
			{
				order.Add(i);
			}
			// Highest score first; ties by index, so the pick is the same every time
			order.Sort((a, b) => score[b] != score[a] ? score[b].CompareTo(score[a]) : a.CompareTo(b));
			var count = Mathf.Max(0, ctx.Int("Count"));
			var spacing = Mathf.Max(0, ctx.Float("Spacing"));
			var heroes = new List<int>();
			foreach (var i in order)
			{
				if (heroes.Count >= count)
				{
					break;
				}
				var clear = true;
				foreach (var h in heroes)
				{
					if ((cloud.Positions[h] - cloud.Positions[i]).sqrMagnitude < spacing * spacing)
					{
						clear = false;
					}
				}
				if (clear)
				{
					heroes.Add(i);
				}
			}

			var isHero = new bool[cloud.Count];
			foreach (var h in heroes)
			{
				isHero[h] = true;
			}
			var rest = new List<int>();
			for (var i = 0; i < cloud.Count; i++)
			{
				if (!isHero[i])
				{
					rest.Add(i);
				}
			}
			heroes.Sort();
			ctx.Set("Heroes", new Geometry { Points = Subset(cloud, heroes) });
			ctx.Set("Rest", new Geometry { Points = Subset(cloud, rest) });
		}

		private static PointCloud Subset(PointCloud c, List<int> keep)
		{
			var r = new PointCloud();
			foreach (var i in keep)
			{
				r.Positions.Add(c.Positions[i]);
			}
			r.Attrs.CopyFrom(c.Attrs, keep);
			return r;
		}
	}
}
