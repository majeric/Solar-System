using System.Collections.Generic;
using UnityEngine;

[ExecuteInEditMode]
public class OceanMaskRenderer : MonoBehaviour
{
	private static readonly int NumSpheresId = Shader.PropertyToID("numSpheres");
	private static readonly int SpheresId = Shader.PropertyToID("spheres");

	public Shader oceanMaskShader;

	[HideInInspector] public RenderTexture oceanMaskTexture;

	private CelestialBodyGenerator[] oceanBodies;
	private RenderTexture prev;
	private Material maskMaterial;
	private float _nextScan;

	private void Update()
	{
		Init();
	}

	private void Init()
	{
		// Rescan in edit mode, and in play mode if a body was destroyed (e.g. the Planet Workshop swapping planets)
		if (!Application.isPlaying || oceanBodies == null || System.Array.Exists(oceanBodies, b => !b))
		{
			// Without post-processing the scan used to run, two scene searches, every frame: half a second between will do
			if (Application.isPlaying && Time.unscaledTime < _nextScan)
			{
				return;
			}
			CelestialBodyGenerator[] allBodies = FindObjectsByType<CelestialBodyGenerator>(FindObjectsSortMode.None);
			var oceanBodiesList = new List<CelestialBodyGenerator>();
			for (var i = 0; i < allBodies.Length; i++)
			{
				if (allBodies[i].body.shading.hasOcean && allBodies[i].body.shading.oceanSettings != null)
				{
					oceanBodiesList.Add(allBodies[i]);
				}
			}

			oceanBodies = oceanBodiesList.ToArray();
			// Not every scene (or moment) has the post-processing to hook: the Frontend, a test scene. Without one it
			// threw every frame; it's looked for again next frame instead
			CustomPostProcessing post = FindFirstObjectByType<CustomPostProcessing>();
			if (!post)
			{
				_nextScan = Time.unscaledTime + 0.5f;
				oceanBodies = null;
				return;
			}
			post.onPostProcessingBegin -= RenderOceanMask;
			post.onPostProcessingBegin += RenderOceanMask;
		}
	}

	private void RenderOceanMask(RenderTexture screenTex)
	{
		Init();

		if (prev != null)
		{
			prev.Release();
			DestroyImmediate(prev);
			prev = null;
		}

		if (oceanMaskTexture == null || oceanMaskTexture.width != screenTex.width || oceanMaskTexture.height != screenTex.height)
		{
			if (oceanMaskTexture != null)
			{
				prev = oceanMaskTexture;
			}

			oceanMaskTexture = new RenderTexture(screenTex);
		}

		oceanMaskTexture.Create();
		if (oceanBodies != null && oceanBodies.Length > 0)
		{
			// Reuse one material: creating one per frame leaked a Material object every frame
			if (maskMaterial == null || maskMaterial.shader != oceanMaskShader)
			{
				maskMaterial = new Material(oceanMaskShader) { hideFlags = HideFlags.DontSave };
			}

			var mat = maskMaterial;

			var oceanSpheres = new Vector4[oceanBodies.Length];
			for (var i = 0; i < oceanBodies.Length; i++)
			{
				var pos = oceanBodies[i].transform.position;
				var oceanRadius = oceanBodies[i].GetOceanRadius();
				oceanSpheres[i] = new Vector4(pos.x, pos.y, pos.z, oceanRadius);
			}

			mat.SetInt(NumSpheresId, oceanSpheres.Length);
			mat.SetVectorArray(SpheresId, oceanSpheres);
			//ComputeHelper.Run (oceanMaskCompute, width, height);

			Graphics.Blit(screenTex, oceanMaskTexture, mat);
		}
	}

	private void OnDestroy()
	{
		if (oceanMaskTexture != null)
		{
			oceanMaskTexture.Release();
			DestroyImmediate(oceanMaskTexture);
		}

		if (maskMaterial != null)
		{
			DestroyImmediate(maskMaterial);
		}
	}
}