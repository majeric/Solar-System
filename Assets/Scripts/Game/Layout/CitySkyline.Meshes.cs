using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The stand-ins' meshes: a sky tower put together from its parts at a low resolution, a hero's or a turbine's baked model,
	/// and a viaduct's deck and piers as boxes
	public partial class CitySkyline
	{
		/// A viaduct's stand-in (m): its deck's half width, how far it stands over the top of the ballast (its parapets) and
		/// under it (LayoutEdges' DeckDepth, RailGraphs' tray), a pier's half width across the line and along it (RailPierSpots'
		/// footprints: a stone pier's, a tower's), and how far a pier stands into the coarse ground, which lies a little off the fine
		private const float DeckHalf = 3, DeckOver = 0.9f, DeckUnder = 1.3f, PierAcross = 3, PierAlong = 0.9f, TowerAcross = 3.7f, TowerAlong = 2.4f, PierSink = 2;

		/// No pier under a deck this near the ground (m)
		private const float LeastPier = 2;

		/// A plot building's baked model is fitted a metre in from its plot's edges, to three quarters at the least (Ada3DBaked)
		private const float PlotRoom = 1, LeastFit = 0.75f;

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
			// (the slots' own meshes are in the one now)
			foreach (CombineInstance slot in merged)
			{
				Object.Destroy(slot.mesh);
			}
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

		/// A hero's or a turbine's stand-in: its baked model as the game draws it near (Ada3DBaked: this variant's own bake, else
		/// its graph's plain one), with the middle to stand it by and the size to draw it at (a civic building is centred on its
		/// plot and fitted to it in plan, as the game fits it; a great tree grown to its height). The bake is an asset, loaded and
		/// not made: no graph is run for a stand-in. Null where a thing has no bake: it then has no stand-in, as nothing else
		/// gives its shape or its colours honestly
		private static Mesh Model(Tall thing, out Vector3 centre, out Vector3 size)
		{
			CellFeature feature = thing.feature;
			centre = Vector3.zero;
			size = Vector3.one * feature.scale;
			string variant = Ada3DBaked.VariantPathFor(thing.graph, thing.key), whole = Ada3DBaked.PathFor(thing.graph);
			Mesh mesh = variant != null ? GameAssets.Load<Mesh>(variant) : null;
			if (!mesh || mesh.vertexCount == 0)
			{
				mesh = whole != null ? GameAssets.Load<Mesh>(whole) : null;
			}
			if (!mesh || mesh.vertexCount == 0)
			{
				return null;
			}
			bool onPlot = feature.kind == CellFeatureKind.Hero && (HeroForm)feature.species <= HeroForm.Sculpture && feature.size.x > 0;
			if (onPlot)
			{
				Bounds bounds = mesh.bounds;
				centre = new Vector3(bounds.center.x, 0, bounds.center.z);
				float fit = Mathf.Clamp(Mathf.Min((feature.size.x - 2 * PlotRoom) / bounds.size.x, (feature.size.z - 2 * PlotRoom) / bounds.size.z), LeastFit, 1);
				size = new Vector3(fit * feature.scale, feature.scale, fit * feature.scale);
			}
			return mesh;
		}

		/// A cell's stretch of a viaduct as one coarse mesh in its stone, about its first point: the deck a box from point to
		/// point, and under each point but the last (the next stretch's first) the pier RailPiers gives its height there, a box
		/// from the coarse ground to the deck's underside. The real piers are moved off ways and rivers (RailPierSpots) and its
		/// low bays are arches: neither shows in a thing this coarse. rail and ground are each point on the track and on the
		/// ground under it, over the track's height over the ground (m), first the first point's number along its line
		private static Mesh Viaduct(Vector3[] rail, Vector3[] ground, float[] over, int first, Color32 stone, ISurface surface)
		{
			int count = rail.Length;
			if (count < 2)
			{
				return null;
			}
			Vector3 origin = rail[0];
			Vector3[][] rings = new Vector3[count][];
			Vector3[] ups = new Vector3[count], sides = new Vector3[count], alongs = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				Vector3 up = surface.Up(rail[i]);
				Vector3 along = Vector3.ProjectOnPlane(rail[Mathf.Min(i + 1, count - 1)] - rail[Mathf.Max(i - 1, 0)], up).normalized;
				Vector3 side = Vector3.Cross(up, along).normalized;
				if (side.sqrMagnitude < 0.5f)
				{
					return null;
				}
				ups[i] = up;
				sides[i] = side;
				alongs[i] = along;
				Vector3 at = rail[i] - origin;
				rings[i] = new[] { at - side * DeckHalf + up * DeckOver, at + side * DeckHalf + up * DeckOver, at + side * DeckHalf - up * DeckUnder, at - side * DeckHalf - up * DeckUnder };
			}
			Shape shape = new Shape();
			for (int i = 0; i + 1 < count; i++)
			{
				shape.Box(rings[i], rings[i + 1], stone, i == 0, i + 2 == count);
			}
			for (int i = 0; i + 1 < count; i++)
			{
				RailPier kind = over[i] > LeastPier ? RailPiers.At(first + i, over[i]) : RailPier.None;
				if (kind == RailPier.None)
				{
					continue;
				}
				Vector3 across = sides[i] * (kind == RailPier.Tower ? TowerAcross : PierAcross), along = alongs[i] * (kind == RailPier.Tower ? TowerAlong : PierAlong);
				Vector3 foot = ground[i] - origin - ups[i] * PierSink, head = rail[i] - origin - ups[i] * DeckUnder;
				shape.Box(new[] { foot - across - along, foot + across - along, foot + across + along, foot - across + along },
					new[] { head - across - along, head + across - along, head + across + along, head - across + along }, stone, true, true);
			}
			return shape.Mesh("Viaduct Far");
		}

		/// A flat-shaded, vertex-coloured mesh put together from boxes
		private sealed class Shape
		{
			private readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
			private readonly List<Color32> colours = new List<Color32>();
			private readonly List<int> triangles = new List<int>();

			/// A box between two rings of four corners, each ring in order round it and the second's corners over the first's:
			/// its four sides, and its ends where asked (left off where the next box carries on from it). Each face is turned
			/// to face out from the box's middle, whichever way its corners were given
			public void Box(Vector3[] a, Vector3[] b, Color32 colour, bool endA, bool endB)
			{
				Vector3 middle = (a[0] + a[1] + a[2] + a[3] + b[0] + b[1] + b[2] + b[3]) / 8;
				for (int k = 0; k < 4; k++)
				{
					int n = (k + 1) % 4;
					Face(a[k], a[n], b[n], b[k], middle, colour);
				}
				if (endA)
				{
					Face(a[0], a[1], a[2], a[3], middle, colour);
				}
				if (endB)
				{
					Face(b[0], b[1], b[2], b[3], middle, colour);
				}
			}

			private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Color32 colour)
			{
				Vector3 normal = Vector3.Cross(b - a, d - a);
				if (normal.sqrMagnitude < 1e-10f)
				{
					return;
				}
				normal.Normalize();
				// (Unity's front faces wind clockwise, their normal the cross of their first two edges)
				if (Vector3.Dot(normal, (a + b + c + d) / 4 - inside) < 0)
				{
					(b, d) = (d, b);
					normal = -normal;
				}
				int at = points.Count;
				points.Add(a);
				points.Add(b);
				points.Add(c);
				points.Add(d);
				for (int k = 0; k < 4; k++)
				{
					normals.Add(normal);
					colours.Add(colour);
				}
				triangles.Add(at);
				triangles.Add(at + 1);
				triangles.Add(at + 2);
				triangles.Add(at);
				triangles.Add(at + 2);
				triangles.Add(at + 3);
			}

			public Mesh Mesh(string name)
			{
				if (triangles.Count == 0)
				{
					return null;
				}
				Mesh mesh = new Mesh { name = name, indexFormat = points.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
				mesh.SetVertices(points);
				mesh.SetNormals(normals);
				mesh.SetColors(colours);
				mesh.SetTriangles(triangles, 0);
				mesh.RecalculateBounds();
				return mesh;
			}
		}
	}
}
