using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The cities' towers seen from afar (docs/settlement-plan.html, "Performance": "the skyline is what makes a city read from afar"):
	/// each sky tower (CityPlanner) has a stand-in of a few hundred triangles, a tapering column of pebble tiers in the province's white
	/// with a band of glass on each, drawn whenever the tower's own cell isn't built (past the edges' reach, about 300 m), so the skyline
	/// shows across the country. Worked out once as the layout starts: the towers' cells read and planned, their feet asked of the ground
	public class CitySkyline
	{
		/// The stand-in's tiers and sides
		private const int Tiers = 24, Sides = 12;

		/// The lime's white, the glass's blue seen through the haze, and the planting, as the kit paints them near enough at a distance
		private static readonly Color Lime = new Color(0.86f, 0.86f, 0.83f), Glass = new Color(0.36f, 0.44f, 0.54f), Planted = new Color(0.36f, 0.5f, 0.28f);

		private readonly List<(int cell, GameObject stand)> towers = new List<(int, GameObject)>();
		private static Mesh column;

		/// Looks for the towers' cells and plans them; the stand-ins are made once the ground under them is known
		public CitySkyline(CellPack.Reader reader, ILayoutHost host, Transform parent, int layer)
		{
			List<(int cell, CellFeature tower, Vector3 direction, Vector3 ahead)> found = new List<(int, CellFeature, Vector3, Vector3)>();
			foreach (int cell in CityRoles.CellsOf(host.Surface, CellRole.Towers))
			{
				CellPlan plan = reader.Read(cell);
				CityPlanner.Gather(plan);
				foreach (CellFeature feature in plan.features)
				{
					if (feature.kind == CellFeatureKind.VillageBuilding && (int)feature.size.y - 2 == (int)Heliopause.GeometryNodes.CityComposer.Form.SkyTower)
					{
						Vector2 facing = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing));
						found.Add((cell, feature, host.Surface.Foot(plan.ToWorld(feature.at)), plan.ToWorld(feature.at + facing) - plan.ToWorld(feature.at)));
					}
				}
			}
			if (found.Count == 0)
			{
				return;
			}
			Vector3[] directions = new Vector3[found.Count];
			for (int i = 0; i < found.Count; i++)
			{
				directions[i] = found[i].direction;
			}
			host.AskHeights(directions, heights =>
			{
				if (heights == null || !parent)
				{
					return;
				}
				host.Edit(directions, heights);
				column ??= Column();
				for (int i = 0; i < found.Count; i++)
				{
					CellFeature tower = found[i].tower;
					Vector3 at = host.Surface.At(directions[i], heights[i] * host.Scale);
					Vector3 up = host.Surface.Up(at);
					Vector3 forward = Vector3.ProjectOnPlane(found[i].ahead, up);
					GameObject stand = new GameObject($"Sky Tower {i + 1} Far") { layer = layer };
					stand.transform.SetParent(parent, false);
					stand.transform.localPosition = at;
					stand.transform.localRotation = Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(up, Vector3.up), up);
					stand.transform.localScale = new Vector3(tower.size.x - 2, tower.scale + 6, tower.size.z - 2);
					stand.AddComponent<MeshFilter>().sharedMesh = column;
					MeshRenderer renderer = stand.AddComponent<MeshRenderer>();
					renderer.sharedMaterial = GeometryNodes.GeometryOutput.DefaultMaterial;
					renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
					towers.Add((found[i].cell, stand));
				}
			});
		}

		/// Each stand-in shown while its tower's cell isn't built and showing
		public void Tick(Dictionary<int, GameObject> built)
		{
			foreach ((int cell, GameObject stand) in towers)
			{
				bool near = built.TryGetValue(cell, out GameObject holder) && holder && holder.activeInHierarchy;
				if (stand.activeSelf == near)
				{
					stand.SetActive(!near);
				}
			}
		}

		public void Destroy()
		{
			foreach ((int _, GameObject stand) in towers)
			{
				if (stand)
				{
					Object.Destroy(stand);
				}
			}
			towers.Clear();
		}

		/// A metre-high column a metre across: tiers each bulging out at their foot and drawn in at their top, tapering by a quarter to
		/// the top, a dark band of glass round each tier's middle, and a point for the crown. Flat shaded, as the kit is
		private static Mesh Column()
		{
			List<Vector3> vertices = new List<Vector3>();
			List<Color> colours = new List<Color>();
			List<int> triangles = new List<int>();
			// (each tier: foot, glass band's foot and top, drawn-in top; then the next tier's foot)
			List<(float y, float r, Color colour)> rings = new List<(float, float, Color)>();
			float crown = 0.06f, body = 1 - crown;
			for (int t = 0; t < Tiers; t++)
			{
				float y = body * t / Tiers, h = body / Tiers, taper = 0.5f * (1 - 0.25f * t / Tiers);
				// (every fifth tier's foot a planted platform, wider than the tier, as the tower's are)
				if (t % 5 == 4)
				{
					rings.Add((y - h * 0.08f, taper * 1.18f, Planted));
					rings.Add((y, taper * 1.18f, Lime));
				}
				rings.Add((y, taper, Lime));
				rings.Add((y + h * 0.35f, taper * 0.97f, Glass));
				rings.Add((y + h * 0.5f, taper * 0.95f, Lime));
				rings.Add((y + h, taper * 0.86f, Lime));
			}
			for (int i = 0; i < rings.Count - 1; i++)
			{
				(float y0, float r0, Color colour) = rings[i];
				(float y1, float r1, Color _) = rings[i + 1];
				for (int k = 0; k < Sides; k++)
				{
					float a0 = 2 * Mathf.PI * k / Sides, a1 = 2 * Mathf.PI * (k + 1) / Sides;
					int start = vertices.Count;
					vertices.Add(new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0));
					vertices.Add(new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0));
					vertices.Add(new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1));
					vertices.Add(new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1));
					for (int c = 0; c < 4; c++)
					{
						colours.Add(colour);
					}
					triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
				}
			}
			(float yTop, float rTop, Color _) = rings[rings.Count - 1];
			for (int k = 0; k < Sides; k++)
			{
				float a0 = 2 * Mathf.PI * k / Sides, a1 = 2 * Mathf.PI * (k + 1) / Sides;
				int start = vertices.Count;
				vertices.Add(new Vector3(Mathf.Cos(a0) * rTop, yTop, Mathf.Sin(a0) * rTop));
				vertices.Add(new Vector3(Mathf.Cos(a1) * rTop, yTop, Mathf.Sin(a1) * rTop));
				vertices.Add(new Vector3(0, 1, 0));
				for (int c = 0; c < 3; c++)
				{
					colours.Add(Lime);
				}
				triangles.AddRange(new[] { start, start + 2, start + 1 });
			}
			Mesh mesh = new Mesh { name = "Sky Tower Far" };
			mesh.SetVertices(vertices);
			mesh.SetColors(colours);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
