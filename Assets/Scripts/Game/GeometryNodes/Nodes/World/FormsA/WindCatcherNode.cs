using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Dryfield's wind catcher (the Yazd badgir): a square earth tower whose upper chamber is open on all four faces
	/// behind tall vanes, with a stepped flat cap, to pull cool air down into the house. Stands in a Width by Width
	/// square on y = 0 and rises to Height, so it can stand on its own or on a corner of a courtyard house.
	[GeoNode("World/Wind Catcher")]
	public class WindCatcherNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Width", 2.4f);
			InFloat("Height", 8);
			InInt("Seed");
			InColor("Color", FormKit.Lime);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			float width = Mathf.Max(1.2f, ctx.Float("Width"));
			float height = Mathf.Max(width * 2, ctx.Float("Height"));
			PrismWriter w = new PrismWriter();
			float top = Build(w, width, height, ctx.Int("Seed"), ctx.Color("Color"));
			w.CloseHoles();
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Top", top);
		}

		/// Builds the tower and returns its top
		public static float Build(PrismWriter w, float width, float height, int seed, Color wall)
		{
			float shaft = width * 0.86f;
			float chamber = width * 0.94f;
			float chamberBottom = height * 0.64f;
			float chamberTop = height - 0.55f;
			// The solid shaft, a ledge, the chamber core (dark: the openings between the vanes)
			FormKit.Box(w, new Vector3(-shaft / 2, 0, -shaft / 2), new Vector3(shaft / 2, chamberBottom, shaft / 2), wall);
			FormKit.Box(w, new Vector3(-width / 2, chamberBottom - 0.2f, -width / 2), new Vector3(width / 2, chamberBottom, width / 2), wall);
			FormKit.Box(w, new Vector3(-chamber / 2 + 0.1f, chamberBottom, -chamber / 2 + 0.1f), new Vector3(chamber / 2 - 0.1f, chamberTop, chamber / 2 - 0.1f), FormKit.Opening);

			// Four corner posts and the vanes between them on each face
			float half = chamber / 2;
			float post = 0.22f;
			foreach (float sx in new[] { -1f, 1f })
			{
				foreach (float sz in new[] { -1f, 1f })
				{
					FormKit.Box(w, new Vector3(sx * half - (sx > 0 ? post : 0), chamberBottom, sz * half - (sz > 0 ? post : 0)),
						new Vector3(sx * half + (sx > 0 ? 0 : post), chamberTop, sz * half + (sz > 0 ? 0 : post)), wall);
				}
			}

			int vanes = Mathf.Clamp(Mathf.RoundToInt(width / 0.6f) + (seed & 1), 2, 5);
			Vector3[] faces = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
			foreach (Vector3 outward in faces)
			{
				Vector3 right = Vector3.Cross(Vector3.up, outward);
				for (int k = 1; k < vanes; k++)
				{
					float t = (k / (float)vanes - 0.5f) * (chamber - 2 * post);
					Vector3 at = outward * (half - 0.1f) + right * t;
					FormKit.WallBox(w, at, outward, 0.1f, chamberTop - chamberBottom, 0.12f, wall, chamberBottom);
				}
			}

			// A flat cap, one step above it, and a small ventilation knob
			FormKit.Box(w, new Vector3(-width / 2, chamberTop, -width / 2), new Vector3(width / 2, chamberTop + 0.28f, width / 2), wall);
			float step = width * 0.6f;
			FormKit.Box(w, new Vector3(-step / 2, chamberTop + 0.28f, -step / 2), new Vector3(step / 2, height, step / 2), wall);
			return height;
		}
	}
}
