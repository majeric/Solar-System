namespace GeometryNodes
{
	/// Turns the selected faces inside out (their winding reversed), on the mesh and, as Blender's does, on the meshes
	/// of its instances: each instanced shape is flipped as a copy (instances share their shapes), its faces selected
	/// in its own space
	[GeoNode("Mesh/Flip Faces")]
	public class FlipFacesNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			InSelection();
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			Flip(ctx, g);
			ctx.Set("Mesh", g);
		}

		private static void Flip(NodeContext ctx, Geometry g)
		{
			if (g.Mesh != null)
			{
				var sel = ctx.Field("Selection").Bools(new FieldContext(g, Domain.Face));
				for (var f = 0; f < g.Mesh.FaceCount; f++)
				{
					if (sel[f])
					{
						g.Mesh.Flip(f);
					}
				}
			}

			// Instances: their shapes copied and flipped (Autumn's pines' outline shell came out unflipped without it)
			if (g.Instances == null)
			{
				return;
			}
			var refs = g.Instances.Refs;
			for (var i = 0; i < refs.Count; i++)
			{
				var shape = refs[i].Geometry;
				if (shape == null)
				{
					continue;
				}
				var copy = shape.Clone();
				Flip(ctx, copy);
				var flipped = refs[i].Named(refs[i].Name, refs[i].Source);
				flipped.Geometry = copy;
				refs[i] = flipped;
			}
		}
	}
}
