namespace GeometryNodes
{
	/// The index of the target's nearest point or face to each element being evaluated, for Sample Index to read
	/// the target's attributes there (a colour from the nearest seed point, a region id from the nearest face)
	[GeoNode("Sample/Sample Nearest")]
	public class SampleNearestNode : GeoNode
	{
		public override void Define()
		{
			Setting("Domain", "Point", "Point", "Face");
			InGeometry();
			InVector("Sample Position");
			Out("Index", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var target = ctx.GeometryRead();
			var faces = ctx.Setting("Domain") == "Face";
			var srcConnected = ctx.IsConnected("Sample Position");
			var src = ctx.Field("Sample Position");
			ProximityTree tree = null;
			var memo = new WorldFields.Memo<int[]>(c =>
			{
				if (tree == null)
				{
					var p = new ProximityPrimitives();
					if (faces && target.Mesh != null)
					{
						p.AddFaces(target.Mesh);
					}
					else if (!faces)
					{
						p.AddPoints(target.Positions(Domain.Point));
					}
					tree = new ProximityTree(p);
				}

				var o = WorldFields.Positions(c, src, srcConnected);
				var r = new int[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = tree.Nearest(o[i], out var hit) ? hit.Owner : 0;
				}
				return r;
			});
			ctx.Set("Index", Field.Of(c => memo.Get(c)));
		}
	}
}
