using UnityEngine;

namespace GeometryNodes
{
	/// Ground from fractal noise: a grid of Size, Vertices across, each point lifted by the noise (Blender's Noise
	/// Texture: Scale per metre, Detail octaves, Roughness) to between 0 and Height. Seed shifts where in the noise it
	/// reads, so each seed is different ground. The heights are kept as the point attribute "height" (0 to 1).
	[GeoNode("Terrain/Heightfield")]
	public class HeightfieldNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Size X", 40);
			InFloat("Size Y", 40);
			InInt("Vertices X", 41);
			InInt("Vertices Y", 41);
			InFloat("Height", 6);
			InFloat("Scale", 0.06f);
			InFloat("Detail", 3);
			InFloat("Roughness", 0.5f);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var sx = ctx.Float("Size X");
			var sy = ctx.Float("Size Y");
			var nx = Mathf.Clamp(ctx.Int("Vertices X"), 2, 1000);
			var ny = Mathf.Clamp(ctx.Int("Vertices Y"), 2, 1000);
			var height = ctx.Float("Height");
			var scale = ctx.Float("Scale");
			var detail = ctx.Float("Detail");
			var roughness = ctx.Float("Roughness");
			var seed = ctx.Int("Seed");
			var shift = new Vector3(GeoRandom.Range(1, seed, -500, 500), GeoRandom.Range(2, seed, -500, 500), GeoRandom.Range(3, seed, -500, 500));
			var m = new MeshData();
			var heights = new float[nx * ny];
			for (var j = 0; j < ny; j++)
			{
				for (var i = 0; i < nx; i++)
			{
				var x = (i / (float)(nx - 1) - 0.5f) * sx;
				var z = (j / (float)(ny - 1) - 0.5f) * sy;
				var h = Noise.Fractal(new Vector3(x, 0, z) * scale + shift, detail, roughness);
				heights[m.AddPoint(new Vector3(x, h * height, z))] = h;
			}
			}

			// Faces wound so their normals point up (the first edges' cross product points out)
			for (var j = 0; j + 1 < ny; j++)
			{
				for (var i = 0; i + 1 < nx; i++)
			{
				var a = j * nx + i;
				m.AddFace(a, a + nx, a + nx + 1, a + 1);
			}
			}

			m.PointAttrs.Set("height", heights);
			ctx.Set("Mesh", new Geometry { Mesh = m });
		}
	}
}
