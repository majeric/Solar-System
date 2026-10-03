using System.Collections.Generic;
using UnityEngine;

/// Each cat's coat, painted in overlapping dapples by the Cat Coat shader (Resources/Cats/CatCoat.shader): a few
/// classic coats (ginger tabby, grey tabby, tortoiseshell, calico, tuxedo, Siamese-like points...), chosen from the
/// cat's spot so the same cat keeps its coat when it's rescued and moves into the ship. The model's three materials
/// NewCat's grey fur and tail get the dappled shader; its white paws, eyes, whiskers and pink details keep the
/// artist's materials. The pattern needs the cat's rest pose in the mesh's third UV channel.
public static class CatCoat
{
	private struct Coat
	{
		public string name;
		public Color a, b, c;
		public float patch, third, stripes, belly, points, patchScale;
	}

	private static readonly Color White = new(0.95f, 0.94f, 0.91f);

	private static readonly Coat[] Coats =
	{
		new() { name = "ginger tabby", a = new Color(0.90f, 0.55f, 0.24f), b = new Color(0.62f, 0.30f, 0.10f), stripes = 1, belly = 0.6f, patchScale = 2.2f },
		new() { name = "grey tabby", a = new Color(0.58f, 0.58f, 0.60f), b = new Color(0.24f, 0.24f, 0.26f), stripes = 1, belly = 0.4f, patchScale = 2.2f },
		new() { name = "tortoiseshell", a = new Color(0.14f, 0.11f, 0.10f), b = new Color(0.78f, 0.45f, 0.18f), patch = 0.45f, patchScale = 4.5f },
		new() { name = "calico", a = White, b = new Color(0.86f, 0.52f, 0.22f), c = new Color(0.12f, 0.11f, 0.11f), patch = 0.35f, third = 0.3f, patchScale = 1.8f },
		new() { name = "tuxedo", a = new Color(0.10f, 0.10f, 0.11f), b = new Color(0.10f, 0.10f, 0.11f), belly = 1, patchScale = 2 },
		new() { name = "points", a = new Color(0.93f, 0.86f, 0.70f), b = new Color(0.34f, 0.24f, 0.18f), points = 1, patchScale = 2 },
		new() { name = "cream", a = new Color(0.94f, 0.84f, 0.64f), b = new Color(0.80f, 0.62f, 0.40f), stripes = 0.6f, belly = 0.5f, patchScale = 2 },
		new() { name = "black", a = new Color(0.09f, 0.09f, 0.10f), b = new Color(0.16f, 0.15f, 0.15f), patch = 0.3f, patchScale = 3 },
	};

	private static readonly Color Nose = new(0.92f, 0.62f, 0.66f);
	private static readonly Dictionary<Mesh, Mesh> Baked = new();
	private static Shader _shader;

	public static string CoatName(string id) => Coats[Index(id)].name;

	public static void Apply(GameObject cat, string id)
	{
		if (!_shader) _shader = Shader.Find("Heliopause/Cat Coat");
		var coat = Coats[Index(id)];
		foreach (var renderer in cat.GetComponentsInChildren<Renderer>())
		{
			Bounds bounds = default;
			if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh)
			{
				var rest = RestPose(skinned.sharedMesh);
				if (rest != skinned.sharedMesh)
				{
					skinned.sharedMesh = rest;
					bounds = rest.bounds;
				}
			}

			var materials = renderer.materials;   // this cat's own copies
			for (var i = 0; i < materials.Length; i++)
			{
				var m = materials[i];
				var fur = m.name.StartsWith("Material.001") || m.name.StartsWith("Default-Material") ||
				          m.name.StartsWith("Grey") || m.name.StartsWith("White");
				if (!fur) continue;
				if (!_shader || bounds.size == Vector3.zero)
				{
					m.color = m.name.StartsWith("Grey") ? coat.b : coat.a;
					continue;
				}

				var dappled = new Material(_shader) { name = "Cat Coat (" + coat.name + ")" };
				dappled.SetColor("_ColourA", coat.a);
				dappled.SetColor("_ColourB", coat.b);
				dappled.SetColor("_ColourC", coat.c);
				dappled.SetColor("_White", White);
				dappled.SetVector("_Centre", bounds.center);
				dappled.SetVector("_Extents", bounds.extents);
				dappled.SetFloat("_PatchAmount", coat.patch);
				dappled.SetFloat("_ThirdAmount", coat.third);
				dappled.SetFloat("_Stripes", coat.stripes);
				dappled.SetFloat("_Belly", coat.belly);
				dappled.SetFloat("_Points", coat.points);
				dappled.SetFloat("_PatchScale", coat.patchScale);
				dappled.SetFloat("_Seed", Mathf.Abs(Stable(id)) % 997 * 0.137f);
				Object.Destroy(m);
				materials[i] = dappled;
			}

			renderer.materials = materials;
		}
	}

	/// A copy of the mesh with its rest-pose positions in the third UV channel (the pattern is painted on those, so it
	/// doesn't slide over the body as the cat moves). Made once per mesh; the model must be imported readable
	private static Mesh RestPose(Mesh mesh)
	{
		if (Baked.TryGetValue(mesh, out var baked)) return baked;
		if (!mesh.isReadable)
		{
			Debug.LogWarning($"Cat coat: the mesh {mesh.name} isn't readable (turn on Read/Write in its import settings); coats will be plain");
			Baked[mesh] = mesh;
			return mesh;
		}

		baked = Object.Instantiate(mesh);
		baked.name = mesh.name + " (rest pose)";
		baked.hideFlags = HideFlags.DontSave;
		baked.SetUVs(2, new List<Vector3>(mesh.vertices));
		Baked[mesh] = baked;
		return baked;
	}

	private static int Index(string id) => Mathf.Abs(Stable(id)) % Coats.Length;

	/// A hash that's the same every run (string.GetHashCode isn't guaranteed to be)
	private static int Stable(string text)
	{
		unchecked
		{
			var h = 17;
			foreach (var c in text ?? "") h = h * 31 + c;
			return h;
		}
	}
}
