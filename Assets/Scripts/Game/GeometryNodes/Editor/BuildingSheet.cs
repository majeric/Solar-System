using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;
using GeometryNodes.Editor;
using Object = UnityEngine.Object;

namespace Heliopause.GeometryNodes.Editor
{
	/// Shots of the envelopes for Majeric to judge, since what he will look at is a street rather than a node count.
	/// Builds its own scene off to one side with the other scenes' lights switched off (the way the examples render
	/// does), so nothing it does disturbs whatever is open, and nothing enters play mode.
	///
	/// The street is built twice from one list of lots: once from the briefs through the envelopes, and once with the
	/// form picked by a die from the graphs of the old named forms, which is what a street looks like today. The camera
	/// is the same for both, so the pair can be read side by side.
	public static class BuildingSheet
	{
		/// The sun: 38 degrees up and turned off the street's line, lighting the fronts (a footprint's front is +z)
		private static readonly Quaternion Sun = Quaternion.Euler(38, 212, 0);

		private static readonly Color Grass = new(0.46f, 0.60f, 0.33f);
		private static readonly Color Paving = new(0.80f, 0.77f, 0.71f);

		[MenuItem("Tools/Geometry Nodes/Shoot Building Sheet")]
		private static void Menu() => Debug.Log(Shoot(Path.Combine(Path.GetTempPath(), "building-sheet")));

		/// Every shot, into dir. Returns a line naming the files and the triangles each one holds.
		public static string Shoot(string dir)
		{
			Directory.CreateDirectory(dir);
			List<string> said = new List<string>();
			said.Add(Street(Path.Combine(dir, "street-new.png"), true));
			said.Add(Street(Path.Combine(dir, "street-old.png"), false));
			said.Add(Group(Path.Combine(dir, "village-house.png"), VillageHouse(), 26, 15));
			said.Add(Group(Path.Combine(dir, "civic-hall.png"), CivicCorner(), 44, 24));
			said.Add(Group(Path.Combine(dir, "farm.png"), Farmyard(), 74, 34));
			said.Add(ShopFront(Path.Combine(dir, "shop-front.png")));
			said.Add(Tiers(Path.Combine(dir, "tiers.png")));
			said.Add(Boundaries(Path.Combine(dir, "walls-and-gates.png")));
			return string.Join("; ", said);
		}


		/// A shop under flats, close enough to read: the half of the grammar that was missing. A street in use, so the
		/// board is hung out over the pavement and the stall riser and fascia are the town's warm earthen tone.
		private static string ShopFront(string path)
		{
			BuildingBrief shop = new BuildingBrief
			{
				use = BuildingUse.Mixed, frontage = 9.5f, depth = 11, floors = 3, age = 0.85f,
				attachment = BuildingAttachment.EndOfRow, ground = BuildingGroundFloor.ShopFront, seed = 21,
			};
			return Shot(path, new Vector3(-6.5f, 2.6f, 15), new Vector3(0, 3.4f, 0), 52, 1200, 800, 40, 40, root =>
			{
				Build(root, shop, Vector3.zero, "A shop under flats");
				Ground(root, new Vector3(0, 0, 11), 40, 14, Paving);
				Ground(root, new Vector3(0, -0.02f, -6), 40, 40, Grass);
			});
		}


		/// One brief in each of the three authored styles, side by side: a village in cob and timber, a town between,
		/// a city in white and blue. A village, a town and a city should differ in material as well as in shape.
		private static string Tiers(string path)
		{
			return Shot(path, new Vector3(-14, 7.5f, 34), new Vector3(0, 4, -4), 50, 1500, 700, 80, 40, root =>
			{
				float x = -22;
				foreach (BuildingTier tier in new[] { BuildingTier.Village, BuildingTier.Town, BuildingTier.City })
				{
					BuildingBrief brief = new BuildingBrief
					{
						tier = tier, use = BuildingUse.Mixed, frontage = 11, depth = 10, floors = 3, age = 0.7f,
						ground = BuildingGroundFloor.ShopFront, pitch = tier == BuildingTier.Village ? 0.5f : 0, seed = 40,
					};
					Build(root, brief, new Vector3(x, 0, -5 - brief.depth / 2), tier + " shop");
					x += 22;
				}

				Ground(root, new Vector3(0, 0, -12), 90, 60, Grass);
				Ground(root, new Vector3(0, 0.02f, 1.5f), 90, 7, Paving);
			});
		}

		/// Enclosure: a stone field wall with its piers running away with a field gate in it, and a low garden wall
		/// along the near side. The boundaries are what make country read as looked after from a distance.
		private static string Boundaries(string path)
		{
			// A wall stops either side of its gateway: a gate is a gap in the run, not something stood in front of it
			return Shot(path, new Vector3(-9, 3.4f, 15), new Vector3(1, 1.2f, -11), 55, 1500, 700, 90, 70, root =>
			{
				Wall(root, "Field Wall", Run(new Vector3(-30, 0, -20), new Vector3(-2.2f, 0, -20)), "Field wall, west of the gate");
				Wall(root, "Field Wall", Run(new Vector3(2.2f, 0, -20), new Vector3(30, 0, -20)), "Field wall, east of the gate");
				Wall(root, "Field Wall", Run(new Vector3(-30, 0, -20), new Vector3(-30, 0, 4)), "Field wall, the return");
				Gate(root, "Field Gate", new Vector3(0, 0, -20), 0, "The field gate");
				Wall(root, "Garden Wall", Run(new Vector3(-14, 0, 1), new Vector3(-3.9f, 0, 1)), "Garden wall, left of the gate");
				Wall(root, "Garden Wall", Run(new Vector3(-2.1f, 0, 1), new Vector3(9, 0, 1)), "Garden wall, right of the gate");
				Gate(root, "Gate", new Vector3(-3, 0, 1), 0, "The garden gate");
				Ground(root, Vector3.zero, 100, 80, Grass);
			});
		}

		/// A straight run of curve for a wall to follow, as a planner would hand it a field boundary
		private static Geometry Run(Vector3 from, Vector3 to)
		{
			CurveData curves = new CurveData();
			curves.AddSpline(new List<Vector3> { from, to }, false);
			return new Geometry { Curves = curves };
		}

		private static Dictionary<string, GeometryGraph> _boundaries;

		private static void Wall(GameObject root, string name, Geometry run, string label)
		{
			_boundaries ??= BoundaryGraphs.CreateAll(save: false);
			Place(root, _boundaries[name].Build(new Dictionary<string, object> { ["Curve"] = run, ["Seed"] = 4 }), Vector3.zero, label);
		}

		private static void Gate(GameObject root, string name, Vector3 at, float turn, string label)
		{
			_boundaries ??= BoundaryGraphs.CreateAll(save: false);
			GameObject go = new GameObject(label);
			go.transform.SetParent(root.transform, false);
			go.transform.localPosition = at;
			go.transform.localRotation = Quaternion.Euler(0, turn, 0);
			_boundaries[name].Build(new Dictionary<string, object> { ["Seed"] = 4 }).Build(go.transform, null, colliders: false);
		}

		private static void Place(GameObject root, GeometryOutput output, Vector3 at, string label)
		{
			GameObject go = new GameObject(label);
			go.transform.SetParent(root.transform, false);
			go.transform.localPosition = at;
			output.Build(go.transform, null, colliders: false);
		}

		// ------------------------------------------------------------------------------------------------------------
		// The lots

		/// The lots of one street, as briefs. They differ in frontage, storeys, age and what the street sees at eye
		/// level, and in nothing else: no die is rolled anywhere in this list.
		private static List<(BuildingBrief Brief, string WasCalled)> Lots()
		{
			List<(BuildingBrief, string)> lots = new List<(BuildingBrief, string)>();
			// Walking out from the old core: the frontage widens, the storeys fall and the age falls with them
			float[] frontages = { 7.4f, 6.8f, 8.2f, 7.6f, 9.6f, 13.5f, 16.5f };
			int[] floors = { 3, 3, 3, 2, 2, 2, 2 };
			float[] ages = { 0.95f, 0.9f, 0.85f, 0.7f, 0.45f, 0.25f, 0.1f };
			BuildingAttachment[] joins =
			{
				BuildingAttachment.EndOfRow, BuildingAttachment.MidRow, BuildingAttachment.MidRow, BuildingAttachment.MidRow,
				BuildingAttachment.EndOfRow, BuildingAttachment.Detached, BuildingAttachment.Detached,
			};
			BuildingGroundFloor[] eyeLevel =
			{
				BuildingGroundFloor.ShopFront, BuildingGroundFloor.ShopFront, BuildingGroundFloor.ShopFront, BuildingGroundFloor.Door,
				BuildingGroundFloor.Door, BuildingGroundFloor.Door, BuildingGroundFloor.YardGate,
			};
			string[] were = { "TerraceRow", "TerraceRow", "MidRise", "TerraceRow", "Villa", "Villa", "Farmhouse" };
			for (int k = 0; k < frontages.Length; k++)
			{
				lots.Add((new BuildingBrief
				{
					use = eyeLevel[k] == BuildingGroundFloor.ShopFront ? BuildingUse.Mixed : BuildingUse.Homes,
					frontage = frontages[k],
					depth = 10.5f + k * 0.4f,
					floors = floors[k],
					age = ages[k],
					attachment = joins[k],
					tier = BuildingTier.Town,
					ground = eyeLevel[k],
					pitch = k == 6 ? 0.55f : 0,
					seed = 31 + k * 17,
				}, were[k]));
			}

			return lots;
		}

		/// A village house: a block with a steep roof and a shed behind it
		private static List<(BuildingBrief, Vector3)> VillageHouse() => new List<(BuildingBrief, Vector3)>
		{
			(new BuildingBrief { tier = BuildingTier.Village, use = BuildingUse.Homes, frontage = 12, depth = 9, floors = 2, age = 0.8f, pitch = 0.55f, ground = BuildingGroundFloor.Door, seed = 5 }, new Vector3(-3, 0, 2)),
			(new BuildingBrief { tier = BuildingTier.Village, use = BuildingUse.Kept, frontage = 5.5f, depth = 3.6f, floors = 1, height = 2.6f, pitch = 0.5f, ground = BuildingGroundFloor.Door, seed = 9 }, new Vector3(8, 0, -6)),
		};

		/// A civic hall on its corner, with a shuttered row of shops facing it
		private static List<(BuildingBrief, Vector3)> CivicCorner() => new List<(BuildingBrief, Vector3)>
		{
			(new BuildingBrief { use = BuildingUse.Work, frontage = 26, depth = 15, floors = 2, age = 0.75f, ground = BuildingGroundFloor.Door, seed = 2 }, new Vector3(-8, 0, 6)),
			(new BuildingBrief { use = BuildingUse.Mixed, frontage = 9, depth = 11, floors = 3, age = 0.9f, attachment = BuildingAttachment.EndOfRow, ground = BuildingGroundFloor.ShopFront, seed = 4 }, new Vector3(16, 0, -9)),
		};

		/// A farmyard: a barn, a glasshouse and a field shelter, which is the shelter and vault envelopes doing the
		/// work the farm regions will want
		private static List<(BuildingBrief, Vector3)> Farmyard() => new List<(BuildingBrief, Vector3)>
		{
			(new BuildingBrief { use = BuildingUse.Work, frontage = 17, depth = 10, floors = 1, span = 10, height = 7, age = 0.6f, ground = BuildingGroundFloor.YardGate, seed = 11, tier = BuildingTier.Village }, new Vector3(-14, 0, 3)),
			(new BuildingBrief { use = BuildingUse.Work, frontage = 15, depth = 7.5f, floors = 1, span = 7.5f, height = 4.6f, glazed = 1, seed = 12, tier = BuildingTier.Village }, new Vector3(6, 0, 4)),
			(new BuildingBrief { use = BuildingUse.Kept, frontage = 6, depth = 4.5f, floors = 1, height = 3, open = 0.75f, pitch = 0.5f, ground = BuildingGroundFloor.Blank, seed = 13, tier = BuildingTier.Village }, new Vector3(20, 0, 0)),
		};

		// ------------------------------------------------------------------------------------------------------------
		// The shots

		/// A street of lots, set along a paved way, from the briefs or from the old named forms
		private static string Street(string path, bool briefs)
		{
			List<(BuildingBrief Brief, string WasCalled)> lots = Lots();
			return Shot(path, new Vector3(-16, 11, 52), new Vector3(6, 5, -9), 58, 1600, 900, 110, 40, root =>
			{
				float x = -34;
				int seed = 0;
				foreach ((BuildingBrief Brief, string WasCalled) lot in lots)
				{
					Vector3 at = new Vector3(x + lot.Brief.frontage / 2, 0, -7 - lot.Brief.depth / 2);
					if (briefs)
					{
						Build(root, lot.Brief, at, lot.WasCalled);
					}
					else
					{
						OldForm(root, lot.WasCalled, at, lot.Brief, ++seed);
					}

					// Row units stand shoulder to shoulder; anything detached keeps its gap
					x += lot.Brief.frontage + (lot.Brief.attachment == BuildingAttachment.MidRow ? 0.1f : 3.5f);
				}

				Ground(root, new Vector3(0, 0, -12), 150, 90, Grass);
				Ground(root, new Vector3(0, 0.02f, -2.5f), 150, 7, Paving);
			});
		}

		/// A handful of buildings together, seen from a corner at eye level
		private static string Group(string path, List<(BuildingBrief Brief, Vector3 At)> all, float width, float depth)
		{
			return Shot(path, new Vector3(-width * 0.7f, 6.5f, depth * 1.25f), new Vector3(0, 3.5f, 0), 50, 1200, 800, width + 40, depth + 40, root =>
			{
				foreach ((BuildingBrief Brief, Vector3 At) one in all)
				{
					Build(root, one.Brief, one.At, one.Brief.EnvelopeName);
				}

				Ground(root, Vector3.zero, width + 36, depth + 36, Grass);
			});
		}

		/// Makes a scene off to one side, lets build fill it, renders it and closes it again. Returns the file and how
		/// many triangles stood in front of the camera, which is the number the budget is about.
		private static string Shot(string path, Vector3 eye, Vector3 lookAt, float fov, int width, int height,
			float groundX, float groundZ, Action<GameObject> build)
		{
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			GameObject root = new GameObject("Buildings");
			SceneManager.MoveGameObjectToScene(root, scene);
			GameObject sun = new GameObject("Sun");
			SceneManager.MoveGameObjectToScene(sun, scene);
			Light light = sun.AddComponent<Light>();
			light.type = LightType.Directional;
			light.intensity = 1.1f;
			light.color = new Color(1f, 0.97f, 0.9f);
			light.shadows = LightShadows.Soft;
			sun.transform.rotation = Sun;
			build(root);
			Action restore = GeometryNodesExamples.SetApart(scene, GeometryNodesExamples.RenderOffset);
			int triangles = Triangles(root);
			try
			{
				GameObject go = new GameObject("Render Camera");
				SceneManager.MoveGameObjectToScene(go, scene);
				Camera cam = go.AddComponent<Camera>();
				cam.transform.position = eye + GeometryNodesExamples.RenderOffset;
				cam.transform.LookAt(lookAt + GeometryNodesExamples.RenderOffset);
				cam.fieldOfView = fov;
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(width, height, 24);
				cam.targetTexture = rt;
				cam.Render();
				RenderTexture.active = rt;
				Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
				tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
				tex.Apply();
				RenderTexture.active = null;
				File.WriteAllBytes(path, tex.EncodeToPNG());
				Object.DestroyImmediate(tex);
				Object.DestroyImmediate(rt);
			}
			finally
			{
				restore();
				EditorSceneManager.CloseScene(scene, true);
			}

			return $"{Path.GetFileName(path)} {triangles} tris";
		}

		// ------------------------------------------------------------------------------------------------------------
		// Building

		private static Dictionary<string, GeometryGraph> _envelopes;
		private static Dictionary<string, GeometryGraph> _forms;

		/// One building from its brief, named for what it is so the hierarchy reads
		private static void Build(GameObject root, BuildingBrief brief, Vector3 at, string label)
		{
			_envelopes ??= BuildingGraphs.CreateAll(save: false);
			GeometryOutput output = _envelopes[brief.EnvelopeName].Build(brief.Parameters());
			GameObject go = new GameObject($"{label} ({brief.EnvelopeName}, {brief.frontage:0.0} m, {brief.floors} floors)");
			go.transform.SetParent(root.transform, false);
			go.transform.localPosition = at;
			output.Build(go.transform, null, colliders: false);
		}

		/// The same lot the way the grammar builds it today: the named form as its own graph, with the form's own plot
		/// and a seed, which is the "before" half of the pair
		private static void OldForm(GameObject root, string wasCalled, Vector3 at, BuildingBrief brief, int seed)
		{
			_forms ??= HomesGraphs.CreateAll();
			string name = wasCalled switch
			{
				"TerraceRow" => "Terrace Row",
				"MidRise" => "Mid-Rise",
				"Farmhouse" => "Farmhouse",
				_ => "Farmhouse",
			};
			// Villa has no graph of its own in the old family; the farmhouse is the nearest it has
			GeometryGraph graph = HomesGraphs.Load(name) ?? _forms[name];
			Vector2 plot = HomesGraphs.PlotSizes[name];
			float width = Mathf.Max(plot.x, brief.frontage + 2);
			GeometryOutput output = graph.Build(new Dictionary<string, object>
			{
				["Region"] = HomesGraphs.Plot(Vector3.zero, width, plot.y),
				["Seed"] = seed,
				["Paths"] = HomesGraphs.PathLine(new Vector3(-80, 0, -plot.y / 2 - 2), new Vector3(80, 0, -plot.y / 2 - 2)),
			});
			GameObject go = new GameObject($"{name} (seed {seed})");
			go.transform.SetParent(root.transform, false);
			go.transform.localPosition = at;
			output.Build(go.transform, null, colliders: false);
		}

		/// A flat painted slab of ground under it all, so the buildings are not standing in the sky
		private static void Ground(GameObject root, Vector3 at, float x, float z, Color colour)
		{
			MeshData mesh = new MeshData();
			int a = mesh.AddPoint(new Vector3(-x / 2, 0, -z / 2));
			int b = mesh.AddPoint(new Vector3(x / 2, 0, -z / 2));
			int c = mesh.AddPoint(new Vector3(x / 2, 0, z / 2));
			int d = mesh.AddPoint(new Vector3(-x / 2, 0, z / 2));
			mesh.AddFace(d, c, b, a);
			mesh.FaceAttrs.Set("color", new[] { colour });
			GeometryOutput output = GeometryOutput.From(new GraphResult { Geometry = new Geometry { Mesh = mesh } });
			GameObject go = new GameObject("Ground");
			go.transform.SetParent(root.transform, false);
			go.transform.localPosition = at;
			output.Build(go.transform, null, colliders: false);
		}

		private static int Triangles(GameObject root)
		{
			int n = 0;
			foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>())
			{
				if (f.sharedMesh != null)
				{
					n += f.sharedMesh.triangles.Length / 3;
				}
			}

			return n;
		}
	}
}
