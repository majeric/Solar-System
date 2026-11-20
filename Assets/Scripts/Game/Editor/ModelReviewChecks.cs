using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GeometryNodes.Editor;
using UnityEditor;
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

	/// Where the audit of every model writes: progress.txt ("12/265", then "done 265") and report.tsv
	public const string AuditFolder = "Temp/model-review-audit";

	private static Queue<string> auditWaiting;
	private static StringBuilder auditRows;
	private static int auditTotal;

	/// Every model's manifold check (Majeric, 2026-11-20: "None of them should have open models. They should all be
	/// composed of manifold models and not have any planes or open model"): each document built as the bench builds it
	/// (a curve-follower along a 20 m curve) and each object's mesh put to the house check, a document a frame so the
	/// editor stays answering. A row an object in report.tsv. tools/model-review.py audit starts it, waits and sums up
	public static string StartAudit()
	{
		Directory.CreateDirectory(AuditFolder);
		List<string> documents = new List<string>(Directory.GetFiles(Ada3DBake.ModelsFolder, "*.ada3d", SearchOption.AllDirectories));
		documents.Sort(StringComparer.OrdinalIgnoreCase);
		auditWaiting = new Queue<string>(documents);
		auditTotal = documents.Count;
		auditRows = new StringBuilder("model\tobject\ttriangles\tshells\topen\tnon-manifold\tflipped\tzero-area\tstray\tinside-out\tmanifold\tproblem\n");
		File.WriteAllText($"{AuditFolder}/progress.txt", $"0/{auditTotal}");
		EditorApplication.update -= AuditStep;
		EditorApplication.update += AuditStep;
		return $"queued {auditTotal}";
	}

	private static void AuditStep()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode || auditWaiting == null || auditWaiting.Count == 0)
		{
			EditorApplication.update -= AuditStep;
			bool finished = auditWaiting != null && auditWaiting.Count == 0;
			File.WriteAllText($"{AuditFolder}/report.tsv", auditRows?.ToString() ?? "");
			File.WriteAllText($"{AuditFolder}/progress.txt", finished ? $"done {auditTotal}" : $"stopped for play at {auditTotal - (auditWaiting?.Count ?? 0)}/{auditTotal}");
			return;
		}

		string document = auditWaiting.Dequeue().Replace('\\', '/');
		string model = document.Substring(Ada3DBake.ModelsFolder.Length + 1, document.Length - Ada3DBake.ModelsFolder.Length - 1 - ".ada3d".Length);
		try
		{
			// (a plot-taker on a plot 14 by 11 m, as tools/manifold-report.py gives one, so it is built at all)
			ModelReviewBuild.Result result = ModelReviewBuild.Build(document, new ModelReviewState { plot = true, plotWidth = 14, plotDepth = 11 });
			foreach ((string name, Ada3DBake.Baked baked) in result.Built)
			{
				Mesh mesh = baked.ToMesh(name);
				ManifoldCheck.Result check = ManifoldCheck.Check(new[] { mesh });
				Object.DestroyImmediate(mesh);
				auditRows.Append($"{model}\t{name}\t{check.Triangles}\t{check.Shells}\t{check.OpenEdges}\t{check.NonManifoldEdges}\t{check.FlippedEdges}\t{check.ZeroArea}\t{check.Stray}\t{check.InsideOut}\t{(check.Manifold ? "yes" : "no")}\t\n");
			}

			if (result.Built.Count == 0)
			{
				auditRows.Append($"{model}\t\t0\t0\t0\t0\t0\t0\t0\t0\tempty\t{Flat(result.Problems)}\n");
			}
		}
		catch (Exception e)
		{
			auditRows.Append($"{model}\t\t0\t0\t0\t0\t0\t0\t0\t0\tfailed\t{e.GetType().Name}: {Flat(e.Message)}\n");
		}

		File.WriteAllText($"{AuditFolder}/progress.txt", $"{auditTotal - auditWaiting.Count}/{auditTotal}");
	}

	private static string Flat(string text) => (text ?? "").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');

	public static string Manifold(IEnumerable<Mesh> meshes, out bool ok)
	{
		ManifoldCheck.Result result = ManifoldCheck.Check(meshes);
		ok = result.Manifold;
		return $"Manifold: {(ok ? "ok" : "FAILS")}, {result}";
	}

	/// The model's points are in its own frame; it stands at the height the state gives it. A model that follows a
	/// curve has no one base: it is asked instead whether it meets the ground in every metre square it stands over
	public static string Ground(ModelReviewState state, Bounds bounds, List<(Vector3[] Points, int[] Triangles)> models, bool followsCurve, out bool ok)
	{
		float sit = ModelReviewTerrain.SitHeight(state, bounds, followsCurve);
		float GroundAt(Vector3 p) => state.terrain ? ModelReviewTerrain.Under(state, p.x, p.z) : 0;
		if (followsCurve)
		{
			return Along(state, sit, models, GroundAt, out ok);
		}

		float floor = float.MaxValue;
		foreach ((Vector3[] points, int[] _) in models)
		{
			foreach (Vector3 p in points)
			{
				floor = Mathf.Min(floor, p.y);
			}
		}

		string on = state.terrain ? $"{state.shape} {state.steepness:0.#} degrees, bumps {state.bumps:0.##} m, sits on {state.sit}" : "flat ground";
		if (state.terrain && state.plot)
		{
			on += $", a plot {state.plotWidth:0.#} x {state.plotDepth:0.#} m{(state.pad ? " on a levelled pad" : "")}";
		}

		if (floor == float.MaxValue)
		{
			ok = false;
			return $"Ground ({on}): no model to check";
		}

		// Its base is every vertex in the lowest few centimetres: where each stands against the ground under it
		float gap = float.MinValue, rise = float.MinValue, needs = float.MinValue;
		Vector3 gapAt = default, riseAt = default;
		foreach ((Vector3[] points, int[] _) in models)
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

	/// How far a rooted piece's foot may stand above the ground under its middle, how far it may be sunk in it (a
	/// plant's foot starts a little under), and how far a draped vertex may be above or below the ground under itself (m)
	private const float RootedOff = 0.05f, RootedSunk = 0.5f, DrapedAbove = 0.3f, DrapedSunk = 1;

	/// Whether the model's ground parts (Ada3DGroundMarks) are on the ground as they stand: each rooted piece's foot at
	/// the ground under its middle, each draped vertex on the ground under itself. The points are the model's as shown
	/// (fitted, or not, as the state says), each with its marks; "" for a model that marks none
	public static string Parts(ModelReviewState state, float sit, List<(Vector3[] Points, Vector4[] Marks)> models, out bool ok)
	{
		float GroundAt(float x, float z) => state.terrain ? ModelReviewTerrain.Under(state, x, z) : 0;
		Dictionary<(int, int), float> feet = new Dictionary<(int, int), float>();
		// A draped part may stand up from the ground it follows (a ruin's wall, a kerb): it is its foot that must be on
		// the ground, so the lowest draped vertex over each half-metre square is what is measured
		Dictionary<(int, int), float> drapedFeet = new Dictionary<(int, int), float>();
		float above = float.MinValue, below = float.MaxValue;
		int draped = 0;
		foreach ((Vector3[] points, Vector4[] marks) in models)
		{
			for (int i = 0; marks != null && i < points.Length && i < marks.Length; i++)
			{
				if (marks[i].z == Ada3DGroundMarks.RootedMode)
				{
					// A piece is its anchor; its foot is its lowest vertex
					(int, int) piece = (Mathf.RoundToInt(marks[i].x * 1000), Mathf.RoundToInt(marks[i].y * 1000));
					float off = sit + points[i].y - GroundAt(marks[i].x, marks[i].y);
					feet[piece] = feet.TryGetValue(piece, out float lowest) ? Mathf.Min(lowest, off) : off;
				}
				else if (marks[i].z == Ada3DGroundMarks.DrapedMode)
				{
					float off = sit + points[i].y - GroundAt(points[i].x, points[i].z);
					(int, int) square = (Mathf.FloorToInt(points[i].x * 2), Mathf.FloorToInt(points[i].z * 2));
					drapedFeet[square] = drapedFeet.TryGetValue(square, out float foot) ? Mathf.Min(foot, off) : off;
					draped++;
				}
			}
		}

		ok = true;
		if (feet.Count == 0 && draped == 0)
		{
			return "";
		}

		List<string> said = new List<string>();
		if (feet.Count > 0)
		{
			float highest = float.MinValue, deepest = float.MaxValue;
			foreach (float off in feet.Values)
			{
				highest = Mathf.Max(highest, off);
				deepest = Mathf.Min(deepest, off);
			}

			bool good = highest <= RootedOff && deepest >= -RootedSunk;
			ok &= good;
			said.Add($"{feet.Count} rooted piece{(feet.Count == 1 ? "" : "s")}, " + (good ? $"each foot in the ground under it ({-highest:0.##} to {-deepest:0.##} m deep)"
				: highest > RootedOff ? $"one's foot {highest:0.##} m above the ground under it" : $"one's foot {-deepest:0.##} m under the ground"));
		}

		if (draped > 0)
		{
			// (a square is judged with its neighbours: a leaning or stepped piece's upper corner overhangs its foot by less than one)
			foreach (KeyValuePair<(int, int), float> square in drapedFeet)
			{
				float foot = square.Value;
				for (int dx = -1; dx <= 1; dx++)
				{
					for (int dz = -1; dz <= 1; dz++)
					{
						if (drapedFeet.TryGetValue((square.Key.Item1 + dx, square.Key.Item2 + dz), out float beside))
						{
							foot = Mathf.Min(foot, beside);
						}
					}
				}

				above = Mathf.Max(above, foot);
				below = Mathf.Min(below, foot);
			}

			bool good = above <= DrapedAbove && below >= -DrapedSunk;
			ok &= good;
			said.Add($"{draped} draped vertices, " + (good ? $"their foot on the ground everywhere ({-above:0.##} to {-below:0.##} m into it)" : above > DrapedAbove ? $"their foot up to {above:0.##} m over the ground" : $"their foot up to {-below:0.##} m under the ground"));
		}

		return $"Ground parts ({(state.fit && state.terrain ? "fitted" : "not fitted")}): {(ok ? "ok" : "FAILS")}, {string.Join("; ", said)}";
	}

	/// Whether a composed building's pieces that stand on the ground by themselves do: each one's foot against the
	/// ground under its own place. points are each piece's vertices in the building's frame as placed
	public static string Pieces(ModelReviewState state, float sit, List<(ModelReviewBuild.Piece Piece, Vector3[] Points)> pieces, out bool ok)
	{
		int standing = 0;
		float highest = float.MinValue, deepest = float.MaxValue;
		string highestName = "", deepestName = "";
		foreach ((ModelReviewBuild.Piece piece, Vector3[] points) in pieces)
		{
			if (!piece.Stands || points.Length == 0)
			{
				continue;
			}

			standing++;
			float foot = float.MaxValue;
			foreach (Vector3 p in points)
			{
				foot = Mathf.Min(foot, p.y);
			}

			float off = sit + foot - (state.terrain ? ModelReviewTerrain.Under(state, piece.Local.m03, piece.Local.m23) : 0);
			if (off > highest)
			{
				highest = off;
				highestName = piece.Name;
			}

			if (off < deepest)
			{
				deepest = off;
				deepestName = piece.Name;
			}
		}

		ok = true;
		if (standing == 0)
		{
			return "Ground pieces: this building has no piece standing on the ground by itself";
		}

		ok = highest <= RootedOff && deepest >= -RootedSunk;
		string fitted = state.fit && state.terrain ? "set on their ground" : "not set on their ground";
		return $"Ground pieces ({fitted}): {(ok ? "ok" : "FAILS")}, {standing} piece{(standing == 1 ? "" : "s")} standing by the house, "
			+ (ok ? $"each foot on or in the ground under it ({-highest:0.##} to {-deepest:0.##} m deep)"
				: highest > RootedOff ? $"a {highestName}'s foot {highest:0.##} m above the ground under it" : $"a {deepestName}'s foot {-deepest:0.##} m under the ground");
	}

	/// A composed building as the checks read it: each piece's vertices in the building's frame as placed, and all of
	/// them with their triangles for the ground check
	public static void Read(List<ModelReviewBuild.Piece> pieces, List<(ModelReviewBuild.Piece Piece, Vector3[] Points)> placed, List<(Vector3[] Points, int[] Triangles)> all, out Bounds bounds)
	{
		bounds = default;
		bool any = false;
		foreach (ModelReviewBuild.Piece piece in pieces)
		{
			Vector3[] points = piece.Mesh.vertices;
			Matrix4x4 at = piece.Placed;
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = at.MultiplyPoint3x4(points[i]);
				if (any)
				{
					bounds.Encapsulate(points[i]);
				}
				else
				{
					bounds = new Bounds(points[i], Vector3.zero);
					any = true;
				}
			}

			placed.Add((piece, points));
			all.Add((points, piece.Mesh.triangles));
		}
	}

	private static string Composed(ModelReviewState state)
	{
		List<ModelReviewBuild.Piece> pieces = ModelReviewBuild.Compose(state, out string problems);
		StringBuilder report = new StringBuilder(state.model);
		foreach (ModelReviewBuild.Input input in ModelReviewBuild.ComposedInputs())
		{
			ModelReviewInput set = state.inputs.Find(g => g.name == input.Name);
			report.Append($"\nproperty {input.Name} ({input.Type} [{input.Min:0.###}..{input.Max:0.###}]): {(set != null ? set.value + ", its own " : "")}{ModelReviewBuild.Text(input.Default)}");
		}

		if (problems.Length > 0)
		{
			report.Append("\nPROBLEMS:\n").Append(problems);
		}

		if (pieces.Count == 0)
		{
			return report.Append("\nnothing built, nothing checked").ToString();
		}

		// Stood twice: the building's height comes from its footprint, and its footprint from its pieces as first placed
		List<(ModelReviewBuild.Piece, Vector3[])> placed = new List<(ModelReviewBuild.Piece, Vector3[])>();
		List<(Vector3[], int[])> all = new List<(Vector3[], int[])>();
		Read(pieces, placed, all, out Bounds bounds);
		float sit = ModelReviewTerrain.SitHeight(state, bounds, false);
		ModelReviewBuild.Stand(pieces, state, sit - state.lift);
		placed.Clear();
		all.Clear();
		Read(pieces, placed, all, out bounds);
		report.Append($"\n{pieces.Count} kit pieces, size {bounds.size.x:0.##} x {bounds.size.y:0.##} x {bounds.size.z:0.##} m");
		report.Append('\n').Append(Ground(state, bounds, all, false, out _));
		report.Append('\n').Append(Pieces(state, sit, placed, out _));
		return report.ToString();
	}

	private static string Along(ModelReviewState state, float sit, List<(Vector3[] Points, int[] Triangles)> models, Func<Vector3, float> groundAt, out bool ok)
	{
		// The lowest the model comes to the ground in each metre square, read along every edge of it a step at a time:
		// its vertices alone are metres apart along a wall, and would leave squares holding nothing but its top
		const float Step = 0.25f;
		Dictionary<(int, int), (float Gap, Vector3 At)> lowestIn = new Dictionary<(int, int), (float, Vector3)>();
		foreach ((Vector3[] points, int[] triangles) in models)
		{
			for (int t = 0; t + 2 < triangles.Length; t += 3)
			{
				for (int k = 0; k < 3; k++)
				{
					Vector3 from = points[triangles[t + k]], to = points[triangles[t + (k + 1) % 3]];
					int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, to) / Step), 1, 400);
					for (int i = 0; i < steps; i++)
					{
						Vector3 p = Vector3.Lerp(from, to, i / (float)steps);
						(int, int) square = (Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
						float gap = sit + p.y - groundAt(p);
						if (!lowestIn.TryGetValue(square, out (float Gap, Vector3 At) lowest) || gap < lowest.Gap)
						{
							lowestIn[square] = (gap, p);
						}
					}
				}
			}
		}

		// A square is judged with its neighbours: a wall swept up a slope leans, and its top overhangs its foot by less
		// than a square. So a gap under a metre or two wide is not seen here
		Dictionary<(int, int), (float Gap, Vector3 At)> squares = new Dictionary<(int, int), (float, Vector3)>();
		foreach (KeyValuePair<(int, int), (float Gap, Vector3 At)> square in lowestIn)
		{
			float gap = square.Value.Gap;
			for (int dx = -1; dx <= 1; dx++)
			{
				for (int dz = -1; dz <= 1; dz++)
				{
					if (lowestIn.TryGetValue((square.Key.Item1 + dx, square.Key.Item2 + dz), out (float Gap, Vector3 At) beside))
					{
						gap = Mathf.Min(gap, beside.Gap);
					}
				}
			}

			squares[square.Key] = (gap, square.Value.At);
		}

		float worst = float.MinValue, deepest = float.MaxValue;
		Vector3 worstAt = default;
		foreach ((float Gap, Vector3 At) lowest in squares.Values)
		{
			deepest = Mathf.Min(deepest, lowest.Gap);
			if (lowest.Gap > worst)
			{
				worst = lowest.Gap;
				worstAt = lowest.At;
			}
		}

		string on = state.terrain ? $"{state.shape} {state.steepness:0.#} degrees, bumps {state.bumps:0.##} m" : "flat ground";
		string curve = $"a curve {state.curveLength:0.#} m long, turning {state.curveBend:0.#} degrees, wandering {state.curveWiggle:0.##} m";
		if (squares.Count == 0)
		{
			ok = false;
			return $"Ground ({on}; {curve}): no model to check";
		}

		ok = worst <= GapAllowed;
		return $"Ground ({on}; {curve}): " + (ok
			? $"ok, it meets the ground in every metre square it stands over ({squares.Count}), {-worst:0.##} m into it at the least and {-deepest:0.##} m at the most"
			: $"FAILS, it stands {worst:0.##} m clear of the ground at ({worstAt.x:0.#}, {worstAt.z:0.#}); a span meant to cross open air fails here by design");
	}

	/// For an agent: a model built here and checked on a terrain; both lines, its properties, and the bake's own
	/// measure of each object. Given a state as JSON (a file's path), that model on that terrain; given none, what
	/// ModelReview/state.json names, which is what Majeric has on the bench. Changes nothing, the bench included
	public static string Run(string stateFile = null)
	{
		string from = string.IsNullOrEmpty(stateFile) ? StatePath : stateFile;
		ModelReviewState state = File.Exists(from) ? JsonUtility.FromJson<ModelReviewState>(File.ReadAllText(from)) : null;
		if (state == null || string.IsNullOrEmpty(state.model))
		{
			return "no model chosen: python tools/model-review.py show \"<model>\"";
		}

		if (ModelReviewBuild.IsComposed(state.model))
		{
			return Composed(state);
		}

		string path = $"{Ada3DBake.ModelsFolder}/{state.model}.ada3d";
		if (!File.Exists(path))
		{
			return $"no document at {path}";
		}

		List<Mesh> meshes = new List<Mesh>();
		try
		{
			ModelReviewBuild.Result result = ModelReviewBuild.Build(path, state);
			StringBuilder report = new StringBuilder(state.model);
			foreach (ModelReviewBuild.Input input in result.Inputs)
			{
				ModelReviewInput set = state.inputs.Find(g => g.name == input.Name);
				string range = input.Min.HasValue && input.Max.HasValue ? $" [{input.Min:0.###}..{input.Max:0.###}]" : "";
				report.Append($"\nproperty {input.Name} ({input.Type}{range}): {(set != null ? set.value + ", its own " : "")}{ModelReviewBuild.Text(input.Default)}");
			}

			if (result.Geometry.Count > 0)
			{
				report.Append($"\ntakes from the game, and is built here without: {string.Join(", ", result.Geometry)}");
			}

			if (result.Report.Length > 0)
			{
				report.Append('\n').Append(result.Report);
			}

			if (result.Problems.Length > 0)
			{
				report.Append("\nPROBLEMS:\n").Append(result.Problems);
			}

			if (result.Built.Count == 0)
			{
				return report.Append("\nnothing built, nothing checked").ToString();
			}

			List<(Vector3[] Points, int[] Triangles)> points = new List<(Vector3[], int[])>();
			Bounds bounds = result.Built[0].Baked.Bounds;
			foreach ((string name, Ada3DBake.Baked baked) in result.Built)
			{
				bounds.Encapsulate(baked.Bounds);
				meshes.Add(baked.ToMesh(name));
				List<int> triangles = new List<int>();
				foreach (List<int> submesh in baked.Submeshes)
				{
					triangles.AddRange(submesh);
				}

				points.Add((baked.Positions.ToArray(), triangles.ToArray()));
			}

			// Its ground parts fitted to the terrain, as the window shows them
			float stands = ModelReviewTerrain.SitHeight(state, bounds, result.FollowsCurve) - state.lift;
			List<(Vector3[] Points, Vector4[] Marks)> marked = new List<(Vector3[], Vector4[])>();
			for (int i = 0; i < points.Count; i++)
			{
				Ada3DBake.Baked baked = result.Built[i].Baked;
				if (baked.GroundVertices > 0)
				{
					points[i] = (ModelReviewTerrain.Fit(state, stands, points[i].Points, baked.Ground.ToArray()), points[i].Triangles);
					marked.Add((points[i].Points, baked.Ground.ToArray()));
				}
			}

			string parts = Parts(state, stands + state.lift, marked, out _);

			report.Append('\n').Append(Manifold(meshes, out _));
			report.Append('\n').Append(Ground(state, bounds, points, result.FollowsCurve, out _));
			if (parts.Length > 0)
			{
				report.Append('\n').Append(parts);
			}

			return report.ToString();
		}
		catch (Exception e)
		{
			return $"{state.model}\nFAILED: {e.GetType().Name}: {e.Message}";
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
