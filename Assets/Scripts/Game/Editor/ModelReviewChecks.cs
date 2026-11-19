using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GeometryNodes.Editor;
using UnityEngine;
using Object = UnityEngine.Object;

/// The Model Review's two checks of a model (Majeric, 2026-11-18: "test to ensure that it's manifold and that it
/// integrates with the ground"), shown in the window and run by agents from outside with no window and no scene
/// (`python tools/model-review.py check`, which calls Run). Manifold is the house check (ManifoldCheck) on the model as
/// a bake would build it. Ground asks whether the model's base is in the ground all the way round on the sample
/// terrain as the state has it, or on flat ground with the terrain off
public static class ModelReviewChecks
{
	private const string StatePath = ModelReview.Folder + "/state.json";
	/// How far above the model's lowest point a vertex still counts as its base, and the daylight under it allowed (m)
	private const float BaseBand = 0.05f, GapAllowed = 0.01f;
	/// Ground this far above the model's floor line (its y = 0, where its doors stand) is worth a word (m)
	private const float RiseNoted = 0.3f;

	public static string Manifold(IEnumerable<Mesh> meshes, out bool ok)
	{
		ManifoldCheck.Result result = ManifoldCheck.Check(meshes);
		ok = result.Manifold;
		return $"Manifold: {(ok ? "ok" : "FAILS")}, {result}";
	}

	/// The model's points are in its own frame; it stands at the height the state gives it
	public static string Ground(ModelReviewState state, Bounds bounds, IEnumerable<Vector3[]> models, out bool ok)
	{
		float sit = state.lift + (state.terrain ? ModelReviewTerrain.SitHeight(state, bounds) : 0);
		float GroundAt(Vector3 p) => state.terrain ? ModelReviewTerrain.Height(state, p.x, p.z) : 0;
		float floor = float.MaxValue;
		foreach (Vector3[] points in models)
		{
			foreach (Vector3 p in points)
			{
				floor = Mathf.Min(floor, p.y);
			}
		}

		string on = state.terrain ? $"{state.shape} {state.steepness:0.#} degrees, bumps {state.bumps:0.##} m, sits on {state.sit}" : "flat ground";
		if (floor == float.MaxValue)
		{
			ok = false;
			return $"Ground ({on}): no model to check";
		}

		// Its base is every vertex in the lowest few centimetres: where each stands against the ground under it
		float gap = float.MinValue, rise = float.MinValue, needs = float.MinValue;
		Vector3 gapAt = default, riseAt = default;
		foreach (Vector3[] points in models)
		{
			foreach (Vector3 p in points)
			{
				if (p.y > floor + BaseBand)
				{
					continue;
				}

				float ground = GroundAt(p);
				if (sit + p.y - ground > gap)
				{
					gap = sit + p.y - ground;
					gapAt = p;
				}

				if (ground - sit > rise)
				{
					rise = ground - sit;
					riseAt = p;
				}

				needs = Mathf.Max(needs, sit - ground);
			}
		}

		ok = gap <= GapAllowed;
		StringBuilder text = new StringBuilder($"Ground ({on}): ");
		text.Append(ok
			? $"ok, the base is in the ground all round, {-gap:0.##} m deep at the least"
			: $"FAILS, the base hangs {gap:0.##} m above the ground at ({gapAt.x:0.#}, {gapAt.z:0.#})");
		text.Append($". The model reaches {Mathf.Max(0, -floor):0.##} m below its floor line; this ground needs {Mathf.Max(0, needs):0.##} m");
		if (rise > RiseNoted)
		{
			text.Append($". The ground stands {rise:0.##} m above the floor line at ({riseAt.x:0.#}, {riseAt.z:0.#})");
		}

		return text.ToString();
	}

	/// For an agent: the model and the terrain ModelReview/state.json names, built here and checked; both lines, and
	/// the bake's own measure of each object. Changes nothing
	public static string Run()
	{
		ModelReviewState state = File.Exists(StatePath) ? JsonUtility.FromJson<ModelReviewState>(File.ReadAllText(StatePath)) : null;
		if (state == null || string.IsNullOrEmpty(state.model))
		{
			return "no model chosen: python tools/model-review.py show \"<model>\"";
		}

		string path = $"{Ada3DBake.ModelsFolder}/{state.model}.ada3d";
		if (!File.Exists(path))
		{
			return $"no document at {path}";
		}

		string json = File.ReadAllText(path);
		StringBuilder report = new StringBuilder(state.model);
		List<Mesh> meshes = new List<Mesh>();
		List<Vector3[]> points = new List<Vector3[]>();
		Bounds bounds = default;
		try
		{
			foreach (string name in Ada3DBake.ObjectsWithGraphs(json))
			{
				string asset = Ada3DDocumentGraph.ToGraphAsset(json, name, out string why);
				Ada3DBake.Baked baked = asset == null ? null : Ada3DBake.Run(asset);
				if (baked == null || baked.Triangles == 0)
				{
					report.Append($"\n{name}: NOT BUILT, {why ?? baked?.Problem ?? "the graph made no mesh"}");
					continue;
				}

				report.Append($"\n{name}: {Ada3DBake.Describe(baked)}");
				if (baked.Problem != null)
				{
					report.Append($"\n{name}: the graph reported: {baked.Problem}");
				}

				if (meshes.Count == 0)
				{
					bounds = baked.Bounds;
				}
				else
				{
					bounds.Encapsulate(baked.Bounds);
				}

				meshes.Add(baked.ToMesh(name));
				points.Add(baked.Positions.ToArray());
			}

			if (meshes.Count == 0)
			{
				return report.Append("\nnothing built, nothing checked").ToString();
			}

			report.Append('\n').Append(Manifold(meshes, out _));
			report.Append('\n').Append(Ground(state, bounds, points, out _));
			return report.ToString();
		}
		catch (Exception e)
		{
			return report.Append($"\nFAILED: {e.GetType().Name}: {e.Message}").ToString();
		}
		finally
		{
			foreach (Mesh mesh in meshes)
			{
				Object.DestroyImmediate(mesh);
			}
		}
	}
}
