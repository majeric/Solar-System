using System.Collections.Generic;
using System.IO;
using System.Linq;
using GeometryNodes;
using Heliopause.GeometryNodes.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace World.Editor
{
	/// Renders the kit catalogue's graphs one tile each, for a contact sheet Majeric can read. Loads the saved graphs
	/// (and builds the in-memory wild trees and boundaries) without saving anything, in a temporary scene far out with
	/// its own sun and ground, the open scenes' lights off meanwhile. Tiles are numbered PNGs with an index file of
	/// names; tools compose them. Code-built pieces, CC0 prototypes, envelopes and the streamed ruins are skipped.
	public static class KitSheet
	{
		/// Out of the way of the other sheets (they stand at 20-28 km on the axes)
		private static readonly Vector3 Far = new(-30000, 0, 30000);

		private static Dictionary<string, GeometryGraph> _wildTrees;
		private static Dictionary<string, GeometryGraph> _boundaries;

		/// The pieces a sheet shows: structures, or plants
		public static List<KitItem> Pieces(bool plants)
		{
			KitCategory[] plantKinds = { KitCategory.Tree, KitCategory.Shrub, KitCategory.Crop, KitCategory.GroundCover };
			return KitCatalogue.All.Where(k => plantKinds.Contains(k.Category) == plants)
				.Where(k => k.Category != KitCategory.Part && k.Category != KitCategory.Place)
				.Where(k => k.Source == KitSource.GraphAsset || k.Path.StartsWith("WildTree_") || k.Path.StartsWith("BoundaryGraphs"))
				.Where(k => !k.Path.StartsWith("Assets/Resources/") && !k.Name.Contains("(orphan)"))
				.OrderBy(k => k.Category).ToList();
		}

		/// Renders pieces [start, start + count) of a sheet into dir as NNN.png, appending "NNN|category|name|result"
		/// lines to dir/index.txt. Returns a summary.
		public static string Shoot(string dir, bool plants, int start, int count, int width = 480, int height = 360)
		{
			List<KitItem> pieces = Pieces(plants);
			Directory.CreateDirectory(dir);
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Mesh> meshes = new List<Mesh>();
			List<Light> others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
			List<Material> materials = new List<Material>
			{
				null,
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat"),
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat"),
			};
			List<string> lines = new List<string>();
			int done = 0;
			try
			{
				foreach (Light l in others)
				{
					l.enabled = false;
				}

				GameObject Make(string name)
				{
					GameObject go = new GameObject(name);
					SceneManager.MoveGameObjectToScene(go, scene);
					return go;
				}

				Light sun = Make("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(40, 30, 0);

				Mesh ground = new Mesh { name = "Sheet ground" };
				meshes.Add(ground);
				Color grass = new Color(0.46f, 0.60f, 0.30f);
				const float g = 300;
				ground.vertices = new[] { new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g) };
				ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = Make("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				BoxCollider box = plane.AddComponent<BoxCollider>();
				box.center = new Vector3(0, -0.5f, 0);
				box.size = new Vector3(2 * g, 1, 2 * g);
				Physics.SyncTransforms();

				Camera cam = Make("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 40;
				cam.farClipPlane = 2000;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(width, height, 24);
				cam.targetTexture = rt;
				Texture2D tile = new Texture2D(width, height, TextureFormat.RGB24, false);

				for (int i = start; i < Mathf.Min(pieces.Count, start + count); i++)
				{
					KitItem piece = pieces[i];
					string result = "ok";
					GameObject holder = Make(piece.Name);
					try
					{
						GeometryGraph graph = GraphOf(piece);
						if (graph == null)
						{
							result = "no graph";
						}
						else
						{
							bool onPlot = piece.Inputs == "Region, Seed, Paths";
							GraphResult evaluated = graph.Evaluate(Inputs(piece, onPlot), onPlot ? Matrix4x4.identity : Matrix4x4.Translate(Far));
							GeometryOutput output = GeometryOutput.From(evaluated);
							foreach (GeometryOutput.MeshPart part in output.Meshes)
							{
								meshes.Add(part.Mesh);
							}

							if (!onPlot)
							{
								holder.transform.position = Far;
							}

							if (!onPlot && UnitHeight(piece))
							{
								holder.transform.localScale = Vector3.one * piece.Height;
							}

							output.Build(holder.transform, materials, colliders: false);
						}

						Renderer[] renderers = holder.GetComponentsInChildren<Renderer>();
						Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Far, Vector3.one);
						foreach (Renderer r in renderers)
						{
							bounds.Encapsulate(r.bounds);
						}

						float reach = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 1);
						cam.transform.position = bounds.center + new Vector3(0.5f, 0.45f, -1f).normalized * reach * 1.6f;
						cam.transform.LookAt(bounds.center);
						cam.Render();
						RenderTexture.active = rt;
						tile.ReadPixels(new Rect(0, 0, width, height), 0, 0);
						tile.Apply();
						RenderTexture.active = null;
						File.WriteAllBytes(Path.Combine(dir, $"{i:000}.png"), tile.EncodeToPNG());
						done++;
					}
					catch (System.Exception e)
					{
						result = "error " + e.GetType().Name + ": " + e.Message.Replace('\n', ' ');
					}
					finally
					{
						Object.DestroyImmediate(holder);
					}

					lines.Add($"{i:000}|{piece.Category}|{piece.Name}|{result}");
				}

				Object.DestroyImmediate(tile);
				cam.targetTexture = null;
				Object.DestroyImmediate(rt);
			}
			finally
			{
				foreach (Mesh m in meshes)
				{
					Object.DestroyImmediate(m);
				}

				foreach (Light l in others)
				{
					if (l != null)
					{
						l.enabled = true;
					}
				}

				EditorSceneManager.CloseScene(scene, true);
				File.AppendAllLines(Path.Combine(dir, "index.txt"), lines);
			}

			return $"{done} of {pieces.Count} from {start}";
		}

		/// The graph a piece is drawn from, without saving anything
		private static GeometryGraph GraphOf(KitItem piece)
		{
			if (piece.Source == KitSource.GraphAsset)
			{
				return AssetDatabase.LoadAssetAtPath<GeometryGraph>(piece.Path);
			}

			if (piece.Path.StartsWith("WildTree_"))
			{
				_wildTrees ??= WildTreeGraphs.CreateAll(false);
				string style = piece.Path.Substring("WildTree_".Length).Split('_')[0];
				return _wildTrees.FirstOrDefault(p => p.Key.Replace(" ", "") == style).Value;
			}

			if (piece.Path.StartsWith("BoundaryGraphs: "))
			{
				_boundaries ??= BoundaryGraphs.CreateAll(false);
				return _boundaries.TryGetValue(piece.Path.Substring("BoundaryGraphs: ".Length), out GeometryGraph wall) ? wall : null;
			}

			return null;
		}

		/// Plants and kits drawn at unit height, scaled to their height in the world
		private static bool UnitHeight(KitItem piece) =>
			piece.Inputs.Contains("unit") || piece.Path.StartsWith("WildTree_") || piece.Path.Contains("/Trees/") || piece.Path.Contains("/Bushes/") ||
			piece.Path.Contains("/Wild/") || piece.Inputs.Contains(" kit");

		/// A plot for a For Each Region body (path along its front), else just the seed
		private static Dictionary<string, object> Inputs(KitItem piece, bool onPlot)
		{
			if (!onPlot)
			{
				return new Dictionary<string, object> { ["Seed"] = 1 };
			}

			float w = piece.Footprint.x + 2, d = piece.Footprint.y + 2;
			float pathZ = -d / 2 - 2;
			return new Dictionary<string, object>
			{
				["Region"] = HomesGraphs.Plot(Far, w, d), ["Seed"] = 1,
				["Paths"] = HomesGraphs.PathLine(Far + new Vector3(-60, 0, pathZ), Far + new Vector3(60, 0, pathZ)),
			};
		}
	}
}
