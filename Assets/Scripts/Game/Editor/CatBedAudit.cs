using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// Audits the rescued cats' beds in the crew ship, in edit mode, with no player running: builds the ship and a cat on
/// every bed in a preview scene (the pose the game gives them: CatRescue.PoseOnBed) and measures, for each cat,
/// how deep any of its points sinks into the ship's own meshes (the shelf slab, lip, netting), how many hang off the
/// shelf, which cats overlap each other, and how many pixels of it each viewpoint (the seats, the door, the aisle at
/// standing height) sees looking every way (six 90 degree faces, the cats drawn in flat ID colours). The colliders
/// are no help: a shelf's collider is the whole box over it.
/// Start it from Tools > Ship > Audit cat beds, or with
/// python tools/unity.py eval 'return CatBedAudit.Start("folder for a contact sheet, or empty");'
/// It runs as a job on the editor's update (the 5 s eval limit): read Temp/cat-audit.txt once it no longer says running.
public static class CatBedAudit
{
	private const string ShipPath = "Assets/Prefabs/Space Ship (Geometry).prefab";
	private const string ReportPath = "Temp/cat-audit.txt";
	/// A point deeper than this in a mesh (m) is clipping
	private const float ClipDepth = 0.005f;
	/// A cat with a larger share of its points over nothing is hanging off its shelf
	private const float HangShare = 0.05f;
	/// A cat is seen when some viewpoint has at least this many of its pixels (of six 160 px faces)
	private const int SeenPixels = 50;
	private const int Face = 160;
	private const int SheetWidth = 640, SheetHeight = 360;
	private const int PointCount = 300;

	[MenuItem("Tools/Ship/Audit cat beds")]
	private static void FromMenu()
	{
		Debug.Log(Start(null));
	}

	/// Queues the audit; a contact sheet of what the viewpoints see goes into renderFolder when it is given
	public static string Start(string renderFolder)
	{
		if (EditorApplication.isPlaying)
		{
			return "not while playing";
		}

		File.WriteAllText(ReportPath, "running");
		EditorApplication.CallbackFunction job = null;
		job = () =>
		{
			EditorApplication.update -= job;
			string report;
			try
			{
				report = Run(renderFolder);
			}
			catch (System.Exception e)
			{
				report = "error " + e;
			}

			File.WriteAllText(ReportPath, report);
		};
		EditorApplication.update += job;
		EditorApplication.QueuePlayerLoopUpdate();
		return "queued";
	}

	private struct Tri
	{
		public Vector3 a, e1, e2, min, max;
	}

	private sealed class Measure
	{
		public float depth;
		public float hang;
		public Vector3 min, max;
	}

	private static string Run(string renderFolder)
	{
		GameObject shipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShipPath);
		GameObject catPrefab = Resources.Load<GameObject>("Cat");
		PreviewRenderUtility rig = new PreviewRenderUtility();
		try
		{
			GameObject ship = (GameObject)PrefabUtility.InstantiatePrefab(shipPrefab);
			rig.AddSingleGO(ship);
			ship.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			Physics.SyncTransforms();
			Transform[] beds = ship.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Bed_")).OrderBy(t => t.name).ToArray();
			if (beds.Length >= 2)
			{
				beds = beds.Append(CatRescue.ExtraBed(beds[0], beds[1])).ToArray();
			}

			List<Tri> tris = ShipTriangles(ship);
			List<(string name, Vector3 eye)> views = Viewpoints(ship);
			Vector3 up = ship.transform.up;

			// Which way the meshes' triangles face: a point 6 cm under the first shelf's top must read as inside
			Tri[] probeTris = Near(tris, beds[0].position, 0.8f);
			bool flip = !Inside(probeTris, beds[0].position, up, false) && Inside(probeTris, beds[0].position, up, true);
			StringBuilder report = new StringBuilder();

			List<GameObject> cats = new List<GameObject>();
			foreach (Transform bed in beds)
			{
				GameObject cat = (GameObject)PrefabUtility.InstantiatePrefab(catPrefab, bed);
				cat.name = "Cat on " + bed.name;
				CatCoat.Apply(cat, bed.name);
				cats.Add(cat);
			}

			AnimationClip sleep = cats[0].GetComponentInChildren<Animator>().runtimeAnimatorController.animationClips.First(c => c.name.EndsWith("Sleep"));
			float[] phases = { 0, 0.5f, 1f, 1.5f };
			float[] lifts = { -0.03f, -0.01f, 0, 0.01f, 0.02f, 0.03f };
			int[] clipping = new int[lifts.Length];
			float[] worstDepth = new float[lifts.Length];
						for (int l = 0; l < lifts.Length; l++)
			{
				Measure[] worst = cats.Select(_ => new Measure()).ToArray();
				foreach (float phase in phases)
				{
					for (int i = 0; i < cats.Count; i++)
					{
						CatRescue.PoseOnBed(cats[i].transform, beds[i], ship.transform, 0);
						cats[i].transform.position += up * lifts[l];
						sleep.SampleAnimation(PoseRoot(cats[i]), phase);
						Measure m = MeasureCat(cats[i], tris, up, flip, out Vector3[] _);
						worst[i].depth = Mathf.Max(worst[i].depth, m.depth);
						worst[i].hang = Mathf.Max(worst[i].hang, m.hang);
						worst[i].min = m.min;
						worst[i].max = m.max;
					}
				}

				clipping[l] = worst.Count(m => m.depth > ClipDepth);
				worstDepth[l] = worst.Max(m => m.depth);
			}

			// The aisle shift (how far each cat lies toward the cabin from its bed's middle): its default, and some others
			float defaultShift = CatRescue.AisleShift;
			float[] shifts = defaultShift > 0.001f ? new[] { 0, 0.04f, 0.08f, defaultShift } : new[] { 0, 0.04f, 0.08f };
			AnimationClip idle = cats[0].GetComponentInChildren<Animator>().runtimeAnimatorController.animationClips.First(c => c.name.EndsWith("Idle"));
			string summary = "";
			string detail = "";
			int headClipping = 0;
			foreach (AnimationClip pose in new[] { sleep, idle })
			foreach (float shift in shifts)
			{
				CatRescue.AisleShift = shift;
				Measure[] worst = cats.Select(_ => new Measure()).ToArray();
				foreach (float phase in phases)
				{
					for (int i = 0; i < cats.Count; i++)
					{
						CatRescue.PoseOnBed(cats[i].transform, beds[i], ship.transform, 0);
						pose.SampleAnimation(PoseRoot(cats[i]), phase);
						Measure m = MeasureCat(cats[i], tris, up, flip, out Vector3[] _);
						worst[i].depth = Mathf.Max(worst[i].depth, m.depth);
						worst[i].hang = Mathf.Max(worst[i].hang, m.hang);
						if (phase == 0)
						{
							worst[i].min = m.min;
							worst[i].max = m.max;
						}
					}
				}

				int touching = 0;
				StringBuilder overlaps = new StringBuilder();
				for (int i = 0; i < cats.Count; i++)
				{
					for (int j = i + 1; j < cats.Count; j++)
					{
						Vector3 overlap = Vector3.Min(worst[i].max, worst[j].max) - Vector3.Max(worst[i].min, worst[j].min);
						if (overlap.x > 0.02f && overlap.y > 0.02f && overlap.z > 0.02f)
						{
							touching++;
							overlaps.AppendLine($"  {cats[i].name} overlaps {cats[j].name} by {overlap.x * 100:F0} x {overlap.y * 100:F0} x {overlap.z * 100:F0} cm");
						}
					}
				}

				for (int i = 0; i < cats.Count; i++)
				{
					CatRescue.PoseOnBed(cats[i].transform, beds[i], ship.transform, 0);
					pose.SampleAnimation(PoseRoot(cats[i]), 0);
				}

				int[,] pixels = IdPixels(rig, cats, views);
				int hidden = 0, hanging = 0, notStanding = 0, standingPixels = 0;
				StringBuilder lines = new StringBuilder();
				for (int i = 0; i < cats.Count; i++)
				{
					int best = 0, bestView = 0, standing = 0;
					for (int v = 0; v < views.Count; v++)
					{
						if (pixels[v, i] > best)
						{
							best = pixels[v, i];
							bestView = v;
						}

						if (views[v].name.StartsWith("Door") || views[v].name.StartsWith("Aisle"))
						{
							standing = Mathf.Max(standing, pixels[v, i]);
						}
					}

					hidden += best >= SeenPixels ? 0 : 1;
					notStanding += standing >= SeenPixels ? 0 : 1;
					standingPixels += standing;
					hanging += worst[i].hang > HangShare ? 1 : 0;
					lines.AppendLine($"  {cats[i].name}: depth {worst[i].depth * 100:F1} cm, hanging {worst[i].hang:P0}, aisle edge {AisleExtent(cats[i], beds[i], ship.transform) * 100:F1} cm out from the bed (netting at about 11), best view {views[bestView].name} {best} px, standing {standing} px, seen from {Enumerable.Range(0, views.Count).Count(v => pixels[v, i] >= SeenPixels)} of {views.Count} viewpoints");
				}

				int clip = worst.Count(m => m.depth > ClipDepth);
				summary += $"{(pose == sleep ? "sleep" : "idle")}, shift {shift * 100:F0} cm: clipping {clip}, hanging off the shelf {hanging}, overlapping {touching}, hidden {hidden}, not seen standing {notStanding}, standing pixels {standingPixels}\n";
				if (pose == sleep && Mathf.Approximately(shift, defaultShift))
				{
					detail = overlaps + lines.ToString();
					headClipping = clip;
				}
			}

			report.Append(detail);
			report.Insert(0, $"cats {cats.Count}: at the default shift {defaultShift * 100:F0} cm clipping {headClipping}; {tris.Count} ship triangles, triangles flipped {flip}, eyes at {views[views.Count - 1].eye.y:F2}\n"
				+ "extra lift (cm) -> cats clipping, worst depth (cm): " + string.Join(", ", lifts.Select((x, k) => $"{x * 100:F0} -> {clipping[k]}, {worstDepth[k] * 100:F1}")) + "\n" + summary);
			CatRescue.AisleShift = defaultShift;
			for (int i = 0; i < cats.Count; i++)
			{
				CatRescue.PoseOnBed(cats[i].transform, beds[i], ship.transform, 0);
				sleep.SampleAnimation(PoseRoot(cats[i]), 0);
			}

			if (!string.IsNullOrEmpty(renderFolder))
			{
				Directory.CreateDirectory(renderFolder);
				Sheet(rig, ship, cats, views, Path.Combine(renderFolder, "cat-views.png"));
			}

			Object.DestroyImmediate(ship);
			return report.ToString();
		}
		finally
		{
			rig.Cleanup();
		}
	}

	/// How deep the cat's points sink into the meshes, and the share with nothing under them
	private static Measure MeasureCat(GameObject cat, List<Tri> tris, Vector3 up, bool flip, out Vector3[] points)
	{
		Vector3[] all = CatVertices(cat);
		Vector3 min = all[0], max = all[0];
		foreach (Vector3 p in all)
		{
			min = Vector3.Min(min, p);
			max = Vector3.Max(max, p);
		}

		int step = Mathf.Max(1, all.Length / PointCount);
		points = all.Where((_, i) => i % step == 0).ToArray();
		Tri[] near = Near(tris, (min + max) / 2, (max - min).magnitude / 2 + 0.7f);
		float deepest = 0;
		int hanging = 0;
		foreach (Vector3 p in points)
		{
			float upHit = First(near, p, up, flip, out bool upBack);
			float downHit = First(near, p, -up, flip, out bool downBack);
			if (upBack && downBack)
			{
				deepest = Mathf.Max(deepest, Mathf.Min(upHit, downHit));
			}

			if (downHit > 0.5f)
			{
				hanging++;
			}
		}

		return new Measure { depth = deepest, hang = (float)hanging / points.Length, min = min, max = max };
	}

	/// The cat's skinned meshes as the animation has them now, in world space
	private static Vector3[] CatVertices(GameObject cat)
	{
		List<Vector3> all = new List<Vector3>();
		foreach (SkinnedMeshRenderer r in cat.GetComponentsInChildren<SkinnedMeshRenderer>())
		{
			Mesh baked = new Mesh();
			r.BakeMesh(baked, true);
			Matrix4x4 toWorld = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
			all.AddRange(baked.vertices.Select(v => toWorld.MultiplyPoint3x4(v)));
			Object.DestroyImmediate(baked);
		}

		return all.ToArray();
	}

	private static List<Tri> ShipTriangles(GameObject ship)
	{
		List<Tri> tris = new List<Tri>();
		foreach (MeshRenderer r in ship.GetComponentsInChildren<MeshRenderer>())
		{
			MeshFilter f = r.GetComponent<MeshFilter>();
			if (!r.enabled || !f || !f.sharedMesh || r.sharedMaterials.Any(m => m && m.name.Contains("Window")))
			{
				continue;
			}

			Vector3[] v = f.sharedMesh.vertices.Select(p => r.transform.TransformPoint(p)).ToArray();
			int[] t = f.sharedMesh.triangles;
			for (int k = 0; k + 2 < t.Length; k += 3)
			{
				Vector3 a = v[t[k]], b = v[t[k + 1]], c = v[t[k + 2]];
				tris.Add(new Tri { a = a, e1 = b - a, e2 = c - a, min = Vector3.Min(a, Vector3.Min(b, c)), max = Vector3.Max(a, Vector3.Max(b, c)) });
			}
		}

		return tris;
	}

	private static Tri[] Near(List<Tri> tris, Vector3 centre, float radius)
	{
		Vector3 lo = centre - Vector3.one * radius, hi = centre + Vector3.one * radius;
		return tris.Where(t => t.max.x >= lo.x && t.min.x <= hi.x && t.max.y >= lo.y && t.min.y <= hi.y && t.max.z >= lo.z && t.min.z <= hi.z).ToArray();
	}

	private static bool Inside(Tri[] tris, Vector3 p, Vector3 up, bool flip)
	{
		float upHit = First(tris, p, up, flip, out bool upBack);
		float downHit = First(tris, p, -up, flip, out bool downBack);
		return upBack && downBack && upHit < float.MaxValue && downHit < float.MaxValue;
	}

	/// Distance to the first triangle along the ray (both faces; float.MaxValue for none), and whether it was met from
	/// behind (the point is inside a solid)
	private static float First(Tri[] tris, Vector3 origin, Vector3 d, bool flip, out bool fromBehind)
	{
		float best = float.MaxValue;
		fromBehind = false;
		foreach (Tri tri in tris)
		{
			Vector3 h = Vector3.Cross(d, tri.e2);
			float det = Vector3.Dot(tri.e1, h);
			if (Mathf.Abs(det) < 1e-9f)
			{
				continue;
			}

			float inv = 1 / det;
			Vector3 s = origin - tri.a;
			float u = Vector3.Dot(s, h) * inv;
			if (u < 0 || u > 1)
			{
				continue;
			}

			Vector3 q = Vector3.Cross(s, tri.e1);
			float v = Vector3.Dot(d, q) * inv;
			if (v < 0 || u + v > 1)
			{
				continue;
			}

			float t = Vector3.Dot(tri.e2, q) * inv;
			if (t > 1e-4f && t < best)
			{
				best = t;
				float facing = Vector3.Dot(Vector3.Cross(tri.e1, tri.e2), d);
				fromBehind = flip ? facing < 0 : facing > 0;
			}
		}

		return best;
	}

	/// Where a player's eyes are: each seat, the door, and a walk down the aisle at standing height
	private static List<(string name, Vector3 eye)> Viewpoints(GameObject ship)
	{
		List<(string, Vector3)> views = new List<(string, Vector3)>();
		Transform[] all = ship.GetComponentsInChildren<Transform>(true);
		Collider[] colliders = ship.GetComponentsInChildren<Collider>();
		foreach (Transform t in all.Where(t => t.name.StartsWith("Seat_") && t.name.EndsWith("_Point")))
		{
			views.Add((t.name.Replace("_Point", ""), t.position));
		}

		Collider pilot = colliders.FirstOrDefault(c => c.name == "COL_PilotSeat");
		if (pilot)
		{
			views.Add(("Seat_Pilot", pilot.bounds.center + Vector3.up * 0.6f));
		}

		Collider floor = colliders.First(c => c.name == "COL_Floor");
		Transform door = all.First(t => t.name == "Zone_DoorInside");
		float eye = floor.bounds.max.y + 1.7f;
		views.Add(("Door", new Vector3(door.position.x, eye, door.position.z)));
		float z0 = door.position.z, z1 = floor.bounds.max.z;
		for (int k = 1; k <= 5; k++)
		{
			views.Add(("Aisle " + k, new Vector3(floor.bounds.center.x, eye, Mathf.Lerp(z0, z1, k / 6f))));
		}

		return views;
	}

	/// The clips' curves are named from the Animator's object, which is not the prefab's root
	private static GameObject PoseRoot(GameObject cat)
	{
		return cat.GetComponentInChildren<Animator>().gameObject;
	}

	/// How far the cat's farthest point toward the aisle is from its bed's middle (m)
	private static float AisleExtent(GameObject cat, Transform bed, Transform ship)
	{
		Vector3 toAisle = -ship.right * Mathf.Sign(ship.InverseTransformPoint(bed.position).x);
		return CatVertices(cat).Max(p => Vector3.Dot(p - bed.position, toAisle));
	}

	/// Pixels each cat shows from each viewpoint, looking all six ways, with the cats flat-coloured and unlit
	private static int[,] IdPixels(PreviewRenderUtility rig, List<GameObject> cats, List<(string name, Vector3 eye)> views)
	{
		Shader flat = Shader.Find("Unlit/Color");
		Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();
		for (int i = 0; i < cats.Count; i++)
		{
			Material id = new Material(flat) { color = IdColour(i) };
			foreach (Renderer r in cats[i].GetComponentsInChildren<Renderer>())
			{
				originals[r] = r.sharedMaterials;
				r.sharedMaterials = Enumerable.Repeat(id, r.sharedMaterials.Length).ToArray();
			}
		}

		Camera cam = rig.camera;
		cam.clearFlags = CameraClearFlags.SolidColor;
		cam.backgroundColor = Color.black;
		cam.nearClipPlane = 0.03f;
		cam.farClipPlane = 60;
		cam.fieldOfView = 90;
		int[,] result = new int[views.Count, cats.Count];
		Vector3[] looks = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down };
		for (int v = 0; v < views.Count; v++)
		{
			foreach (Vector3 look in looks)
			{
				cam.transform.position = views[v].eye;
				cam.transform.rotation = Quaternion.LookRotation(look, look.y != 0 ? Vector3.forward : Vector3.up);
				Texture2D image = Grab(rig, Face, Face);
				foreach (Color32 c in image.GetPixels32())
				{
					int id = IdOf(c);
					if (id >= 0 && id < cats.Count)
					{
						result[v, id]++;
					}
				}

				Object.DestroyImmediate(image);
			}
		}

		foreach (KeyValuePair<Renderer, Material[]> pair in originals)
		{
			pair.Key.sharedMaterials = pair.Value;
		}

		cam.clearFlags = CameraClearFlags.Skybox;
		return result;
	}

	private static Color IdColour(int i)
	{
		return new Color32((byte)(10 + 19 * i), 255, 200, 255);
	}

	private static int IdOf(Color32 c)
	{
		if (Mathf.Abs(c.g - 255) > 3 || Mathf.Abs(c.b - 200) > 3)
		{
			return -1;
		}

		int i = Mathf.RoundToInt((c.r - 10) / 19f);
		return Mathf.Abs(c.r - (10 + 19 * i)) <= 3 ? i : -1;
	}

	private static Texture2D Grab(PreviewRenderUtility rig, int width, int height)
	{
		rig.camera.aspect = (float)width / height;
		rig.BeginPreview(new Rect(0, 0, width, height), GUIStyle.none);
		rig.camera.Render();
		Texture result = rig.EndPreview();
		RenderTexture previous = RenderTexture.active;
		RenderTexture copy = RenderTexture.GetTemporary(width, height, 24);
		Graphics.Blit(result, copy);
		RenderTexture.active = copy;
		Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
		image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
		image.Apply();
		RenderTexture.active = previous;
		RenderTexture.ReleaseTemporary(copy);
		return image;
	}

	/// A contact sheet for people: from each viewpoint, looking at the port shelf and at the starboard one
	private static void Sheet(PreviewRenderUtility rig, GameObject ship, List<GameObject> cats, List<(string name, Vector3 eye)> views, string path)
	{
		Camera cam = rig.camera;
		cam.nearClipPlane = 0.05f;
		cam.fieldOfView = 80;
		Light lamp = rig.lights[0];
		lamp.type = LightType.Point;
		lamp.range = 12;
		lamp.intensity = 1.5f;
		List<Texture2D> shots = new List<Texture2D>();
		foreach ((string name, Vector3 eye) in views.Where(v => v.name != "Aisle 1" && v.name != "Aisle 5"))
		{
			foreach (float side in new[] { -1f, 1f })
			{
				List<GameObject> row = cats.Where(c => c.transform.position.x * side > 0).ToList();
				Vector3 at = row.Aggregate(Vector3.zero, (sum, c) => sum + c.transform.position) / Mathf.Max(1, row.Count);
				cam.transform.position = eye;
				cam.transform.rotation = Quaternion.LookRotation((at - eye).normalized);
				lamp.transform.position = eye;
				shots.Add(Grab(rig, SheetWidth, SheetHeight));
			}
		}

		int columns = 4, rows = Mathf.CeilToInt(shots.Count / (float)columns);
		Texture2D sheet = new Texture2D(SheetWidth * columns, SheetHeight * rows, TextureFormat.RGB24, false);
		for (int k = 0; k < shots.Count; k++)
		{
			sheet.SetPixels((k % columns) * SheetWidth, (rows - 1 - k / columns) * SheetHeight, SheetWidth, SheetHeight, shots[k].GetPixels());
			Object.DestroyImmediate(shots[k]);
		}

		File.WriteAllBytes(path, sheet.EncodeToPNG());
		Object.DestroyImmediate(sheet);
	}
}
