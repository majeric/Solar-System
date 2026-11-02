using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

/// Contact-sheet frames and measurements of a character's animation clips, in edit mode: the model in a preview scene
/// of its own (the open scene is never touched) on a 1 m chequered floor under one sun-like light, each clip sampled
/// through a PlayableGraph at evenly spaced times and drawn from the front and the side. Each frame is a PNG
/// (combine them with tools/anim-sheet.py); each clip gets a line of numbers: the lowest point of the skinned mesh
/// (below 0 is through the floor), the hips' height, and the stride speed (how fast a planted foot moves back,
/// which is the ground speed an in-place walk or run is drawn for). Hands = true draws close-ups of the hands instead and
/// adds each finger's curl to the numbers; a name "label@Speed=0.5,Seat=1" plays the Spacesuit controller (all its
/// layers, as the game does) instead of one clip.
public static class AnimationSheet
{
	public const string Astronaut = "Assets/Graphics/Models/Spacesuit (Humanoid).prefab";
	private static readonly int GlossinessId = Shader.PropertyToID("_Smoothness");

	private const int HiddenLayer = 31;

	/// The layer of the hand close-ups' cropped meshes, the only thing their camera draws
	private const int HandLayer = 30;

	public const string Library = "Assets/CC0Assets/Universal Animation Library by Quaternius/UAL1_Standard.fbx";

	/// What the game plays: a name "label@Speed=0.5,Seat=1" runs this controller with those parameters (1.5 s to settle,
	/// then 2 s sampled) instead of a clip, layers and all
	public const string Controller = "Assets/Graphics/Models/Spacesuit.controller";

	/// An avatar to try instead of the model's own (an unsaved one, from HumanoidTPose)
	public static Avatar AvatarOverride;

	/// Close-ups of the hands instead of the whole figure: each hand from the front, from the thumb side and from the
	/// palm (views Lfront, Lside, Lpalm, Rfront, Rside, Rpalm), and each clip's finger bends in the report
	public static bool Hands;

	/// A hand's own axes, found in the model's rest pose (so they don't depend on the avatar's mapping), and its fingers
	private class HandFrame
	{
		public string Side;
		public Transform Hand;
		/// From the wrist to the middle finger's knuckle, and across the knuckles from the little finger to the index, in the
		/// hand bone's own space
		public Vector3 LocalAlong, LocalAcross;
		/// Each finger's bones from the hand to the tip; the last three segments are the phalanges
		public List<Transform[]> Fingers = new List<Transform[]>();
		public string[] FingerNames;
		/// Per finger: the least and most curl (the phalanges' bends toward the palm added up) and the most backward
		/// single joint, over the clip
		public float[] CurlLow, CurlHigh, Backward;

		public Vector3 Along => Hand.rotation * LocalAlong;
		public Vector3 Across => Hand.rotation * LocalAcross;

		/// The way the palm faces
		public Vector3 Palm => Vector3.Cross(Along, Across).normalized * (Side == "L" ? -1 : 1);

		public void Reset()
		{
			int n = Fingers.Count;
			CurlLow = new float[n];
			CurlHigh = new float[n];
			Backward = new float[n];
			for (int i = 0; i < n; i++)
			{
				CurlLow[i] = float.MaxValue;
				CurlHigh[i] = float.MinValue;
				Backward[i] = float.MaxValue;
			}
		}

		public void Measure()
		{
			Vector3 axis = Vector3.Cross(Along, Palm);
			for (int f = 0; f < Fingers.Count; f++)
			{
				Transform[] chain = Fingers[f];
				int n = chain.Length;
				Vector3 previous = Along;
				float curl = 0, backward = float.MaxValue;
				for (int s = n - 4; s < n - 1; s++)
				{
					Vector3 segment = chain[s + 1].position - chain[s].position;
					float bend = Vector3.SignedAngle(previous, segment, axis);
					curl += bend;
					backward = Mathf.Min(backward, bend);
					previous = segment;
				}
				CurlLow[f] = Mathf.Min(CurlLow[f], curl);
				CurlHigh[f] = Mathf.Max(CurlHigh[f], curl);
				Backward[f] = Mathf.Min(Backward[f], backward);
			}
		}

		public string Report()
		{
			StringBuilder s = new StringBuilder($"  {Side} hand curl");
			for (int f = 0; f < Fingers.Count; f++)
			{
				s.Append($" {FingerNames[f]} {CurlLow[f]:F0}..{CurlHigh[f]:F0} (joint {Backward[f]:F0})");
			}
			return s.ToString();
		}
	}

	/// Renders every named clip of clipAsset (an .fbx or .anim; "bind" draws the model unanimated) on the model at
	/// modelPath into outDir, as a job (longer than an eval may run): the summary goes to Temp/animation-sheet.txt
	public static string Queue(string modelPath, string clipAsset, string[] clipNames, string outDir, int frames = 6,
		bool footIK = false)
	{
		string resultPath = Path.Combine("Temp", "animation-sheet.txt");
		File.Delete(resultPath);
		EditorApplication.CallbackFunction job = null;
		job = () =>
		{
			EditorApplication.update -= job;
			string result;
			try
			{
				result = Render(modelPath, clipAsset, clipNames, outDir, frames, footIK);
			}
			catch (System.Exception e)
			{
				result = "error " + e;
			}
			File.WriteAllText(resultPath, result);
		};
		EditorApplication.update += job;
		EditorApplication.QueuePlayerLoopUpdate();
		return "queued";
	}

	public static string Render(string modelPath, string clipAsset, string[] clipNames, string outDir, int frames = 6,
		bool footIK = false)
	{
		Directory.CreateDirectory(outDir);
		Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
		foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(clipAsset))
		{
			if (o is AnimationClip c && !c.name.StartsWith("__preview"))
			{
				clips[c.name] = c;
			}
		}

		StringBuilder report = new StringBuilder();
		Scene scene = EditorSceneManager.NewPreviewScene();
		List<Object> made = new List<Object>();
		try
		{
			GameObject model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
			SceneManager.MoveGameObjectToScene(model, scene);
			model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			Animator animator = model.GetComponentInChildren<Animator>();
			animator.runtimeAnimatorController = null;
			if (AvatarOverride)
			{
				animator.avatar = AvatarOverride;
			}
			animator.applyRootMotion = false;
			// The skins are hidden behind their stand-ins, and an animator culled with them wouldn't pose its bones
			animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			List<(SkinnedMeshRenderer skin, Transform standIn, Mesh mesh)> skins = StandIns(model, scene, made);
			List<HandFrame> hands = new List<HandFrame>();
			if (Hands)
			{
				foreach (string side in new[] { "L", "R" })
				{
					HandFrame hand = FindHand(animator, side);
					if (hand != null)
					{
						hands.Add(hand);
					}
				}
			}
			Floor(scene, made);
			Light sun = Sun(scene);
			Camera camera = new GameObject("Sheet Camera").AddComponent<Camera>();
			SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
			camera.scene = scene;
			camera.clearFlags = CameraClearFlags.SolidColor;
			camera.backgroundColor = new Color(0.55f, 0.62f, 0.7f);
			camera.fieldOfView = 30;
			camera.cullingMask = ~(1 << HiddenLayer);
			camera.nearClipPlane = 0.05f;
			RenderTexture target = new RenderTexture(512, Hands ? 512 : 640, 24) { antiAliasing = 4 };
			made.Add(target);
			camera.targetTexture = target;

			foreach (string entry in clipNames)
			{
				AnimationClip clip = null;
				bool controlled = entry.Contains("@");
				string name = controlled ? entry.Substring(0, entry.IndexOf('@')) : entry;
				if (!controlled && name != "bind" && !clips.TryGetValue(name, out clip))
				{
					report.AppendLine($"{name}: no such clip");
					continue;
				}
				PlayableGraph graph = PlayableGraph.Create("Animation Sheet");
				graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
				AnimationClipPlayable playable = default;
				if (clip)
				{
					AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Sheet", animator);
					playable = AnimationClipPlayable.Create(graph, clip);
					playable.SetApplyFootIK(footIK);
					output.SetSourcePlayable(playable);
				}
				else if (controlled)
				{
					Play(graph, animator, entry.Substring(entry.IndexOf('@') + 1));
				}
				float length = clip ? clip.length : controlled ? 2 : 0;
				float last = 0;
				void At(float t)
				{
					if (controlled)
					{
						// The controller only runs forward: from the last time, or from a new start
						graph.Evaluate(t >= last ? t - last : t);
						last = t;
						return;
					}
					Pose(graph, playable, clip, t);
				}

				// Measurements over the whole clip, finely
				float lowest = float.MaxValue, highest = float.MinValue, hipsLow = float.MaxValue, hipsHigh = float.MinValue;
				const int Steps = 120;
				foreach (HandFrame hand in hands)
				{
					hand.Reset();
				}
				Vector3[] left = new Vector3[Steps + 1], right = new Vector3[Steps + 1];
				for (int i = 0; i <= Steps; i++)
				{
					float t = length * i / Steps;
					At(t);
					float sole = HumanoidTPose.Lowest(model);
					lowest = Mathf.Min(lowest, sole);
					highest = Mathf.Max(highest, sole);
					Transform hips = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
					if (hips)
					{
						hipsLow = Mathf.Min(hipsLow, hips.position.y);
						hipsHigh = Mathf.Max(hipsHigh, hips.position.y);
						left[i] = Toe(animator, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
						right[i] = Toe(animator, HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
					}
					foreach (HandFrame hand in hands)
					{
						hand.Measure();
					}
				}
				// A toe is planted while within 3 cm of its lowest (the ankle lifts while a running foot is still down); how fast planted feet move back is the ground speed
				// the in-place clip is drawn for
				float back = 0, planted = 0;
				foreach (Vector3[] foot in new[] { left, right })
				{
					float floor = float.MaxValue;
					foreach (Vector3 p in foot)
					{
						floor = Mathf.Min(floor, p.y);
					}
					for (int i = 1; i <= Steps; i++)
					{
						if (foot[i].y < floor + 0.03f && foot[i - 1].y < floor + 0.03f)
						{
							back += foot[i - 1].z - foot[i].z;
							planted += length / Steps;
						}
					}
				}
				float stride = planted > 0 ? back / planted : 0;
				At(0);
				Transform hipsBone = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
				string hipsAt = hipsBone ? $", hips at {hipsBone.position:F3} at the start" : "";
				report.AppendLine($"{entry}: length {length:F2} s, loop {(clip && clip.isLooping) || controlled}, lowest point {lowest:F3}..{highest:F3} m, hips {hipsLow:F2}..{hipsHigh:F2} m, stride speed {stride:F2} m/s{hipsAt}");
				foreach (HandFrame hand in hands)
				{
					report.AppendLine(hand.Report());
				}

				// The frames: front and side
				int count = clip || controlled ? frames : 1;
				for (int i = 0; i < count; i++)
				{
					float t = (clip && clip.isLooping) || controlled ? length * i / count : count > 1 ? length * i / (count - 1) : 0;
					At(t);
					Bake(skins);
					if (Hands)
					{
						ShootHands(camera, target, sun, skins, hands, outDir, name, i);
						continue;
					}
					Shoot(camera, target, new Vector3(0, 1.0f, 4.6f), Path.Combine(outDir, $"{name}_{i}_front.png"));
					Shoot(camera, target, new Vector3(4.6f, 1.0f, 0), Path.Combine(outDir, $"{name}_{i}_side.png"));
				}
				graph.Destroy();
			}
		}
		finally
		{
			EditorSceneManager.ClosePreviewScene(scene);
			foreach (Object o in made)
			{
				Object.DestroyImmediate(o);
			}
		}

		return report.ToString();
	}

	/// The hand's axes and fingers, from the model's rest pose (call it before anything has posed the model). Fingers are
	/// found by name under the hand bone, so a finger mapped wrongly in the avatar still shows as it is
	private static HandFrame FindHand(Animator animator, string side)
	{
		Transform hand = animator.GetBoneTransform(side == "L" ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
		if (!hand)
		{
			return null;
		}
		HandFrame frame = new HandFrame { Side = side, Hand = hand };
		List<string> names = new List<string>();
		foreach ((string finger, string match) in new[] { ("index", "index"), ("middle", "middle"), ("ring", "ring"), ("little", "pinky|little") })
		{
			Transform tip = null;
			int depth = -1;
			foreach (Transform t in hand.GetComponentsInChildren<Transform>())
			{
				if (t.childCount > 0 || !System.Text.RegularExpressions.Regex.IsMatch(t.name.ToLowerInvariant(), match))
				{
					continue;
				}
				int d = 0;
				for (Transform p = t; p != hand; p = p.parent)
				{
					d++;
				}
				if (d > depth)
				{
					depth = d;
					tip = t;
				}
			}
			if (!tip || depth < 4)
			{
				continue;
			}
			List<Transform> chain = new List<Transform>();
			for (Transform p = tip; p != hand; p = p.parent)
			{
				chain.Insert(0, p);
			}
			chain.Insert(0, hand);
			frame.Fingers.Add(chain.ToArray());
			names.Add(finger);
		}
		frame.FingerNames = names.ToArray();
		if (frame.Fingers.Count < 3)
		{
			return null;
		}
		Transform[] index = frame.Fingers[0], middle = frame.Fingers[1], little = frame.Fingers[frame.Fingers.Count - 1];
		Vector3 along = (middle[middle.Length - 4].position - hand.position).normalized;
		Vector3 across = index[index.Length - 1].position - little[little.Length - 1].position;
		across = Vector3.ProjectOnPlane(across, along).normalized;
		frame.LocalAlong = Quaternion.Inverse(hand.rotation) * along;
		frame.LocalAcross = Quaternion.Inverse(hand.rotation) * across;
		frame.Reset();
		return frame;
	}

	/// Each hand from the character's front, from the thumb side and from the palm, close up. Only the skin within
	/// 0.2 m of the hand is drawn (a thigh or chest between the camera and the palm would hide it), lit from the camera
	private static void ShootHands(Camera camera, RenderTexture target, Light sun,
		List<(SkinnedMeshRenderer skin, Transform standIn, Mesh mesh)> skins, List<HandFrame> hands, string outDir,
		string name, int i)
	{
		const float Distance = 0.7f;
		int mask = camera.cullingMask;
		camera.cullingMask = 1 << HandLayer;
		sun.shadows = LightShadows.None;
		foreach (HandFrame hand in hands)
		{
			Vector3 along = hand.Along, palm = hand.Palm, across = hand.Across;
			Vector3 centre = hand.Hand.position + along * 0.12f;
			List<GameObject> crops = Crop(skins, centre, 0.2f);
			(string view, Vector3 from, Vector3 up)[] views =
			{
				("front", Vector3.forward, Vector3.up),
				("side", across, along),
				("palm", palm, along),
			};
			foreach ((string view, Vector3 from, Vector3 up) in views)
			{
				sun.transform.rotation = Quaternion.LookRotation(-from, up) * Quaternion.Euler(25, 25, 0);
				Shoot(camera, target, centre + from * Distance, centre, up, Path.Combine(outDir, $"{name}_{i}_{hand.Side}{view}.png"));
			}
			foreach (GameObject crop in crops)
			{
				Object.DestroyImmediate(crop.GetComponent<MeshFilter>().sharedMesh);
				Object.DestroyImmediate(crop);
			}
		}
		camera.nearClipPlane = 0.05f;
		camera.cullingMask = mask;
		sun.shadows = LightShadows.Soft;
		sun.transform.rotation = SunRotation;
	}

	/// Copies of the baked stand-ins holding only the triangles within radius of centre, on the hand layer
	private static List<GameObject> Crop(List<(SkinnedMeshRenderer skin, Transform standIn, Mesh mesh)> skins,
		Vector3 centre, float radius)
	{
		List<GameObject> crops = new List<GameObject>();
		foreach ((SkinnedMeshRenderer _, Transform standIn, Mesh mesh) in skins)
		{
			Vector3[] vertices = mesh.vertices;
			bool[] near = new bool[vertices.Length];
			for (int v = 0; v < vertices.Length; v++)
			{
				near[v] = (standIn.TransformPoint(vertices[v]) - centre).sqrMagnitude < radius * radius;
			}
			Mesh crop = Object.Instantiate(mesh);
			for (int sub = 0; sub < mesh.subMeshCount; sub++)
			{
				int[] triangles = mesh.GetTriangles(sub);
				List<int> kept = new List<int>();
				for (int t = 0; t < triangles.Length; t += 3)
				{
					if (near[triangles[t]] && near[triangles[t + 1]] && near[triangles[t + 2]])
					{
						kept.Add(triangles[t]);
						kept.Add(triangles[t + 1]);
						kept.Add(triangles[t + 2]);
					}
				}
				crop.SetTriangles(kept, sub);
			}
			GameObject go = new GameObject("Hand Crop");
			SceneManager.MoveGameObjectToScene(go, standIn.gameObject.scene);
			go.layer = HandLayer;
			go.transform.SetPositionAndRotation(standIn.position, standIn.rotation);
			go.AddComponent<MeshFilter>().sharedMesh = crop;
			MeshRenderer source = standIn.GetComponent<MeshRenderer>(), renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterials = source.sharedMaterials;
			MaterialPropertyBlock block = new MaterialPropertyBlock();
			source.GetPropertyBlock(block);
			renderer.SetPropertyBlock(block);
			crops.Add(go);
		}
		return crops;
	}

	/// Plays the Spacesuit controller on animator with parameters ("Speed=0.5,Grounded=1,Seat=0") and lets its
	/// transitions settle
	private static void Play(PlayableGraph graph, Animator animator, string parameters)
	{
		AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Sheet", animator);
		AnimatorControllerPlayable states = AnimatorControllerPlayable.Create(graph, AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller));
		output.SetSourcePlayable(states);
		graph.Evaluate(0);
		foreach (string pair in parameters.Split(','))
		{
			string[] kv = pair.Split('=');
			float value = float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
			for (int p = 0; p < states.GetParameterCount(); p++)
			{
				AnimatorControllerParameter parameter = states.GetParameter(p);
				if (parameter.name != kv[0])
				{
					continue;
				}
				if (parameter.type == AnimatorControllerParameterType.Float)
				{
					states.SetFloat(kv[0], value);
				}
				else if (parameter.type == AnimatorControllerParameterType.Int)
				{
					states.SetInteger(kv[0], (int)value);
				}
				else if (parameter.type == AnimatorControllerParameterType.Bool)
				{
					states.SetBool(kv[0], value != 0);
				}
			}
		}
		for (int i = 0; i < 30; i++)
		{
			graph.Evaluate(0.05f);
		}
	}

	/// The toe's position: the toes bone, or the end of the foot where none is mapped
	private static Vector3 Toe(Animator animator, HumanBodyBones foot, HumanBodyBones toes)
	{
		Transform t = animator.GetBoneTransform(toes);
		if (!t)
		{
			t = animator.GetBoneTransform(foot);
			t = t.childCount > 0 ? t.GetChild(0) : t;
		}
		return t.position;
	}

	private static void Pose(PlayableGraph graph, AnimationClipPlayable playable, AnimationClip clip, float t)
	{
		if (!clip)
		{
			return;
		}
		playable.SetTime(t);
		graph.Evaluate();
	}

	/// Skinned meshes aren't re-skinned for a camera rendered by hand in edit mode, so each is drawn by a plain mesh of
	/// its pose, baked before every shot
	private static List<(SkinnedMeshRenderer skin, Transform standIn, Mesh mesh)> StandIns(GameObject model, Scene scene,
		List<Object> made)
	{
		List<(SkinnedMeshRenderer, Transform, Mesh)> list = new List<(SkinnedMeshRenderer, Transform, Mesh)>();
		foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
		{
			GameObject standIn = new GameObject("Baked " + skin.name);
			SceneManager.MoveGameObjectToScene(standIn, scene);
			Mesh mesh = new Mesh();
			made.Add(mesh);
			standIn.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = standIn.AddComponent<MeshRenderer>();
			renderer.sharedMaterials = skin.sharedMaterials;
			MaterialPropertyBlock block = new MaterialPropertyBlock();
			skin.GetPropertyBlock(block);
			renderer.SetPropertyBlock(block);
			// Hidden from the sheet's camera, not switched off: a switched-off skin bakes nothing
			skin.gameObject.layer = HiddenLayer;
			list.Add((skin, standIn.transform, mesh));
		}
		return list;
	}

	private static void Bake(List<(SkinnedMeshRenderer skin, Transform standIn, Mesh mesh)> skins)
	{
		foreach ((SkinnedMeshRenderer skin, Transform standIn, Mesh mesh) in skins)
		{
			skin.BakeMesh(mesh, false);
			mesh.RecalculateBounds();
			standIn.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
		}
	}

	private static void Shoot(Camera camera, RenderTexture target, Vector3 from, string path)
	{
		Shoot(camera, target, from, new Vector3(0, 0.9f, 0), Vector3.up, path);
	}

	private static void Shoot(Camera camera, RenderTexture target, Vector3 from, Vector3 at, Vector3 up, string path)
	{
		camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, up));
		camera.Render();
		RenderTexture previous = RenderTexture.active;
		RenderTexture.active = target;
		Texture2D image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
		image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
		RenderTexture.active = previous;
		File.WriteAllBytes(path, image.EncodeToPNG());
		Object.DestroyImmediate(image);
	}

	/// 1 m chequers, so a sliding foot and the floor's height read at a glance
	private static void Floor(Scene scene, List<Object> made)
	{
		GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
		floor.name = "Floor";
		SceneManager.MoveGameObjectToScene(floor, scene);
		floor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(90, 0, 0));
		floor.transform.localScale = new Vector3(12, 12, 1);
		Texture2D chequers = new Texture2D(2, 2) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
		chequers.SetPixels(new[] { new Color(0.62f, 0.62f, 0.6f), new Color(0.48f, 0.48f, 0.47f), new Color(0.48f, 0.48f, 0.47f), new Color(0.62f, 0.62f, 0.6f) });
		chequers.Apply();
		Material material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { mainTexture = chequers, mainTextureScale = new Vector2(6, 6) };
		material.SetFloat(GlossinessId, 0.1f);
		floor.GetComponent<MeshRenderer>().sharedMaterial = material;
		Object.DestroyImmediate(floor.GetComponent<Collider>());
		made.Add(chequers);
		made.Add(material);
	}

	private static readonly Quaternion SunRotation = Quaternion.Euler(40, 225, 0);

	private static Light Sun(Scene scene)
	{
		Light sun = new GameObject("Sun").AddComponent<Light>();
		SceneManager.MoveGameObjectToScene(sun.gameObject, scene);
		sun.type = LightType.Directional;
		sun.intensity = 1.3f;
		sun.shadows = LightShadows.Soft;
		sun.transform.rotation = SunRotation;
		return sun;
	}
}
