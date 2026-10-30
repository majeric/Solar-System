using System.Collections.Generic;
using System.IO;
using GeometryNodes;
using Heliopause.GeometryNodes.Editor;
using UnityEditor;
using UnityEngine;

namespace HumbleAbode
{
	/// Bakes the Landing Pad graph (LandmarkGraphs) into the kit the game builds every settlement's pad from
	/// (LandingPadKit, Assets/Resources/HumbleAbode/Landing Pad.asset): a deck per seed, the round collider, the lights.
	/// Rebake after changing the graph; the meshes keep their asset ids.
	public static class LandingPadBaker
	{
		public const string Output = "Assets/Resources/" + LandingPadKit.ResourcePath + ".asset";

		/// How many looks (seeds) of the deck the game picks from
		public const int Seeds = 4;

		/// Far from anything in the open scene, so the graph's footings find no ground and add nothing (the game's
		/// pad stands on ground graded flat under it)
		private static readonly Vector3 Away = new(-33000, 50000, -9000);

		[MenuItem("Heliopause/Humble Abode/Bake landing pad")]
		private static void BakeMenu() => Debug.Log(Bake());

		public static string Bake()
		{
			GeometryGraph graph = LandmarkGraphs.Load()["Landing Pad"];
			LandingPadKit kit = AssetDatabase.LoadAssetAtPath<LandingPadKit>(Output);
			if (!kit)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(Output));
				kit = ScriptableObject.CreateInstance<LandingPadKit>();
				AssetDatabase.CreateAsset(kit, Output);
			}

			Mesh[] decks = new Mesh[Seeds];
			int triangles = 0;
			for (int seed = 1; seed <= Seeds; seed++)
			{
				GraphResult result = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = seed }, Matrix4x4.Translate(Away));
				if (!result.Ok)
				{
					return "Landing pad: the graph failed: " + string.Join("; ", result.Errors);
				}
				GeometryOutput output = GeometryOutput.From(result);
				List<CombineInstance> parts = new List<CombineInstance>();
				foreach (GeometryOutput.MeshPart part in output.Meshes)
				{
					parts.Add(new CombineInstance { mesh = part.Mesh, transform = Matrix4x4.identity });
				}
				foreach ((string _, List<GeometryOutput.MeshPart> meshes) in output.Parts)
				{
					foreach (GeometryOutput.MeshPart part in meshes)
					{
						if (part.Level == 0)
						{
							parts.Add(new CombineInstance { mesh = part.Mesh, transform = Matrix4x4.identity });
						}
					}
				}

				Mesh deck = new Mesh { name = $"Landing Pad Deck {seed}" };
				deck.CombineMeshes(parts.ToArray(), true, true);
				// The structure shader's windows: uv.x under a half lights at night, uv.y 0.9 the cool lamp light; only
				// glass (colour alpha 0, the posts' tops) shows it
				Vector2[] uvs = new Vector2[deck.vertexCount];
				for (int k = 0; k < uvs.Length; k++)
				{
					uvs[k] = new Vector2(0, 0.9f);
				}
				deck.uv = uvs;
				deck.RecalculateBounds();
				triangles = deck.triangles.Length / 3;

				Mesh saved = kit.decks != null && kit.decks.Length >= seed ? kit.decks[seed - 1] : null;
				if (saved && AssetDatabase.GetAssetPath(saved) == Output)
				{
					saved.Clear();
					EditorUtility.CopySerialized(deck, saved);
					saved.name = deck.name;
					Object.DestroyImmediate(deck);
				}
				else
				{
					AssetDatabase.AddObjectToAsset(deck, kit);
					saved = deck;
				}
				decks[seed - 1] = saved;

				if (seed == 1)
				{
					kit.boxes.Clear();
					foreach (IColliderData collider in output.Colliders)
					{
						if (collider is MeshColliderData round)
						{
							kit.deckCollider = SaveCollider(kit, round);
						}
						else if (collider is BoxColliderData box)
						{
							kit.boxes.Add(new LandingPadKit.Box
							{
								centre = box.Transform.MultiplyPoint3x4(box.Centre), rotation = box.Transform.rotation * box.Rotation,
								size = Vector3.Scale(box.Size, box.Transform.lossyScale),
							});
						}
					}

					kit.lights.Clear();
					foreach (PointLightData light in output.Lights)
					{
						kit.lights.Add(light.Position);
						kit.lightColour = light.Color;
						kit.lightRange = light.Range;
						kit.lightIntensity = light.Intensity;
					}
				}
			}

			kit.decks = decks;
			EditorUtility.SetDirty(kit);
			AssetDatabase.SaveAssets();
			return $"Landing pad: {Seeds} decks of {triangles} triangles, {(kit.deckCollider ? "a round collider" : kit.boxes.Count + " box colliders")}, {kit.lights.Count} lights -> {Output}";
		}

		/// The round collider's mesh in the pad's frame, saved in the kit (kept under the same asset id when rebaked)
		private static Mesh SaveCollider(LandingPadKit kit, MeshColliderData round)
		{
			Vector3[] points = new Vector3[round.Mesh.PointCount];
			for (int k = 0; k < points.Length; k++)
			{
				points[k] = round.Transform.MultiplyPoint3x4(round.Mesh.Positions[k]);
			}
			List<int> triangles = new List<int>();
			for (int f = 0; f < round.Mesh.FaceCount; f++)
			{
				int first = round.Mesh.FaceStart[f];
				for (int k = 1; k + 1 < round.Mesh.FaceSize[f]; k++)
				{
					triangles.Add(round.Mesh.Corners[first]);
					triangles.Add(round.Mesh.Corners[first + k]);
					triangles.Add(round.Mesh.Corners[first + k + 1]);
				}
			}
			Mesh mesh = kit.deckCollider && AssetDatabase.GetAssetPath(kit.deckCollider) == Output ? kit.deckCollider : null;
			if (mesh)
			{
				mesh.Clear();
			}
			else
			{
				mesh = new Mesh();
				AssetDatabase.AddObjectToAsset(mesh, kit);
			}
			mesh.name = "Landing Pad Deck Collider";
			mesh.vertices = points;
			mesh.triangles = triangles.ToArray();
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
