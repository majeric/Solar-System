using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The cities' towers seen from afar (docs/settlement-plan.html, "Performance": "the skyline is what makes a city read from afar"):
	/// each sky tower (CityPlanner) has a stand-in drawn whenever the tower's own cell isn't built (past the edges' reach, about 300 m), so
	/// the skyline shows across the country. A stand-in is the tower put together as CityComposer puts it, every storey and band in its
	/// place, each part made at a low resolution (TowerParts without its windows, TerraceParts for the provinces' own families), the
	/// whole one mesh: so it always has the tower's shape, whichever of the three ways and whichever family it's built. Worked out once
	/// as the layout starts: the towers' cells read and planned, their feet asked of the ground
	public class CitySkyline
	{
		/// The stand-ins' parts' resolution round their plan
		private const int Resolution = 12;

		private readonly List<(int cell, GameObject stand)> towers = new List<(int, GameObject)>();

		/// Each tower part at the stand-ins' resolution, by its kit index, as meshes by material slot
		private static readonly Dictionary<int, List<GeometryNodes.GeometryOutput.MeshPart>> Low = new Dictionary<int, List<GeometryNodes.GeometryOutput.MeshPart>>();

		/// Looks for the towers' cells and plans them; the stand-ins are made once the ground under them is known, drawn in the kit's
		/// materials
		public CitySkyline(CellPack.Reader reader, ILayoutHost host, Transform parent, int layer, Material[] materials)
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
			Material[] drawn = { materials[0] ? materials[0] : GeometryNodes.GeometryOutput.DefaultMaterial, materials[1], materials[2] };
			host.AskHeights(directions, heights =>
			{
				if (heights == null || !parent)
				{
					return;
				}
				host.Edit(directions, heights);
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
					stand.AddComponent<MeshFilter>().sharedMesh = StandIn(tower);
					MeshRenderer renderer = stand.AddComponent<MeshRenderer>();
					renderer.sharedMaterials = drawn;
					renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
					towers.Add((found[i].cell, stand));
				}
			});
		}

		/// A tower's stand-in: its pieces as the composer lays them, the tower parts among them at low resolution, one mesh with a
		/// submesh a material slot
		public static Mesh StandIn(CellFeature tower)
		{
			List<Heliopause.GeometryNodes.TownPiece> pieces = new List<Heliopause.GeometryNodes.TownPiece>();
			Heliopause.GeometryNodes.CityComposer.Compose(Heliopause.GeometryNodes.Provinces.Names[tower.species], Heliopause.GeometryNodes.CityComposer.Form.SkyTower,
				tower.size.x, tower.size.z, tower.seed, tower.warmth, tower.wetness, pieces, tower.scale);
			List<CombineInstance>[] slots = { new List<CombineInstance>(), new List<CombineInstance>(), new List<CombineInstance>() };
			foreach (Heliopause.GeometryNodes.TownPiece piece in pieces)
			{
				foreach (GeometryNodes.GeometryOutput.MeshPart part in LowPart(piece.Part))
				{
					slots[Mathf.Clamp(part.Material, 0, 2)].Add(new CombineInstance { mesh = part.Mesh, transform = piece.Local });
				}
			}
			CombineInstance[] merged = new CombineInstance[3];
			for (int s = 0; s < 3; s++)
			{
				Mesh slot = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
				slot.CombineMeshes(slots[s].ToArray(), true, true);
				merged[s] = new CombineInstance { mesh = slot, transform = Matrix4x4.identity };
			}
			Mesh mesh = new Mesh { name = "Sky Tower Far", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			mesh.CombineMeshes(merged, false, false);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// A kit part at the stand-ins' resolution: a tower part made again with few points and no windows, a terrace part (Carrowmoor's
		/// fins, storeys and vaults, Appleforth's glazed storeys, eaves and hipped roofs, a dome) made as the kit makes it at the same
		/// resolution; nothing for the rest (trees, the entrance, the sunk foundation), which make no skyline. Made again if its meshes
		/// were destroyed (leaving play keeps the cache but not the meshes)
		private static List<GeometryNodes.GeometryOutput.MeshPart> LowPart(int part)
		{
			lock (Low)
			{
				if (!Low.TryGetValue(part, out List<GeometryNodes.GeometryOutput.MeshPart> meshes) || meshes.Exists(made => !made.Mesh))
				{
					string name = Heliopause.GeometryNodes.VillageKit.Names[part];
					meshes = new List<GeometryNodes.GeometryOutput.MeshPart>();
					string earth = null;
					foreach (string each in Heliopause.GeometryNodes.VillageKit.Earths)
					{
						if (name.EndsWith(" " + each))
						{
							earth = each;
						}
					}
					string kindName = earth == null ? name : name.Substring(0, name.Length - earth.Length - 1);
					Color colour = earth == null ? Heliopause.GeometryNodes.VillageKit.Canvas(kindName) : Heliopause.GeometryNodes.VillageKit.EarthColour(earth);
					if (earth != null && Heliopause.GeometryNodes.VillageKit.TowerPart.TryGetValue(kindName, out Heliopause.GeometryNodes.TowerParts.Part tower))
					{
						meshes = GeometryNodes.GeometryOutput.ToMeshes(Heliopause.GeometryNodes.TowerParts.Build(tower, colour, Resolution));
					}
					else if (Heliopause.GeometryNodes.VillageKit.TerracePart.TryGetValue(kindName, out Heliopause.GeometryNodes.TerraceParts.Part terrace))
					{
						meshes = GeometryNodes.GeometryOutput.ToMeshes(Heliopause.GeometryNodes.TerraceParts.Build(terrace, colour, Resolution));
					}
					Low[part] = meshes;
				}
				return meshes;
			}
		}

		/// Each stand-in shown while its tower's cell isn't built and showing, or the tower is past the tiles' reach (the tiles' far
		/// level dissolving out there as the stand-in comes in): a cell is built out to the fine ground's reach and dropped a little past it.
		/// The cell being built over frames (building, or -1) isn't built yet: it is listed from its build's first step, and its stand-in
		/// went then, the tower itself coming only at the last (Majeric, 2026-11-18, snapshot QW37: the towers "showed up initially and
		/// then poppped back in")
		public void Tick(Dictionary<int, GameObject> built, int building, Camera cam)
		{
			const float handOver = (LayoutTiles.FarReach - 10) * (LayoutTiles.FarReach - 10);
			foreach ((int cell, GameObject stand) in towers)
			{
				bool near = cell != building && built.TryGetValue(cell, out GameObject holder) && holder && holder.activeInHierarchy &&
				            (!cam || (stand.transform.position - cam.transform.position).sqrMagnitude < handOver);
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
	}
}
