using System.Collections.Generic;
using UnityEngine;

[ExecuteInEditMode]
[ImageEffectAllowedInSceneView]
public class DebugLineDrawer : MonoBehaviour
{
	private static readonly int ColourId = Shader.PropertyToID("colour");
	private static readonly int NumPointsId = Shader.PropertyToID("numPoints");
	private static readonly int ParamsId = Shader.PropertyToID("params");
	private static readonly int PointsId = Shader.PropertyToID("points");
	private static readonly int ThicknessId = Shader.PropertyToID("thickness");

	public Shader shader;
	public float thickness = 1;
	public Vector3 testParams;
	private Material material;
	private Material defaultMat;
	private int lastFrame;

	[SerializeField] [HideInInspector] private List<Path> paths;

	[System.Serializable]
	public class Path
	{
		public Vector3[] points;
		public Color colour;
	}

	private void Init()
	{
		if (paths == null || Time.frameCount != lastFrame)
		{
			lastFrame = Time.frameCount;
			paths = new List<Path>();
		}
	}

	public void DrawPath(Vector3[] points, Color colour)
	{
		Init();
		Path polyLine = new Path() { points = points, colour = colour };
		paths.Add(polyLine);
	}

	private void DrawDefault(RenderTexture src, RenderTexture dest)
	{
		if (defaultMat == null)
		{
			defaultMat = new Material(Shader.Find("Unlit/Texture"));
		}

		Graphics.Blit(src, dest, defaultMat);
	}

	private void OnRenderImage(RenderTexture src, RenderTexture dest)
	{
		if (paths == null || paths.Count == 0)
		{
			DrawDefault(src, dest);
			return;
		}

		if (material == null || material.shader != shader)
		{
			material = new Material(shader);
		}

		Camera cam = Camera.current;

		List<RenderTexture> tempTextures = new List<RenderTexture>();

		for (int pathIndex = 0; pathIndex < paths.Count; pathIndex++)
		{
			Path path = paths[pathIndex];
			Vector2[] points2D = new Vector2[path.points.Length];

			for (int i = 0; i < points2D.Length; i++)
			{
				points2D[i] = cam.WorldToViewportPoint(path.points[i]);
			}

			ComputeBuffer buffer = new ComputeBuffer(points2D.Length, sizeof(float) * 2);
			buffer.SetData(points2D);
			material.SetBuffer(PointsId, buffer);
			material.SetInt(NumPointsId, points2D.Length);
			material.SetFloat(ThicknessId, thickness / 1000f);
			material.SetVector(ParamsId, testParams);
			material.SetColor(ColourId, path.colour);

			bool isFinalPass = pathIndex == paths.Count - 1;

			RenderTexture currentDest = dest;
			if (!isFinalPass)
			{
				currentDest = RenderTexture.GetTemporary(src.width, src.height);
				currentDest.name = "Temp texture " + pathIndex;
				tempTextures.Add(currentDest);
			}

			Graphics.Blit(src, currentDest, material);
			src = currentDest;
			buffer.Release();
		}

		foreach (RenderTexture temp in tempTextures)
		{
			temp.Release();
		}
	}
}