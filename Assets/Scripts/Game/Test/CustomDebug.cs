using UnityEngine;

public static class CustomDebug
{
	public static void DrawSphere(Vector3 centre, float radius, Color col)
	{
		int resolution = 4;
		SphereMesh sphereMesh = new SphereMesh(resolution);

		for (int i = 0; i < sphereMesh.Triangles.Length; i += 3)
		{
			Vector3 v1 = centre + sphereMesh.Vertices[sphereMesh.Triangles[i]] * radius;
			Vector3 v2 = centre + sphereMesh.Vertices[sphereMesh.Triangles[i + 1]] * radius;
			Vector3 v3 = centre + sphereMesh.Vertices[sphereMesh.Triangles[i + 2]] * radius;
			Debug.DrawLine(v1, v2, col);
			Debug.DrawLine(v2, v3, col);
			Debug.DrawLine(v3, v1, col);
		}
	}
}