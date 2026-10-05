using System.Collections.Generic;
using UnityEngine;

namespace Visualization.MeshGeneration
{
	public static class ArrowMesh3D
	{
		private const int resolution = 30;

		public static void GenerateMesh(Mesh mesh, float length, float lineRadius, float headRadius)
		{
			float headLength = Mathf.Min(length / 2, headRadius * 2.5f);

			List<Vector3> bottomVerts = new List<Vector3>();
			List<int> bottomTris = new List<int>();
			List<Vector3> topVerts = new List<Vector3>();

			List<Vector3> sideVerts = new List<Vector3>();
			List<int> sideTris = new List<int>();

			List<Vector3> headBaseVerts = new List<Vector3>();
			List<int> headBaseTris = new List<int>();
			List<Vector3> headConeVerts = new List<Vector3>();
			List<int> headConeTris = new List<int>();

			// Top/bottom face
			Vector3 bottomCentre = Vector3.zero;
			Vector3 topCentre = Vector3.up * (length - headLength);

			for (int i = 0; i < resolution; i++)
			{
				float angle = i / (float)resolution * Mathf.PI * 2;
				Vector3 offsetDir = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
				bottomVerts.Add(bottomCentre + offsetDir * lineRadius);
				bottomTris.AddRange(new[] { resolution, (i + 1) % resolution, i % resolution });
				topVerts.Add(topCentre + offsetDir * lineRadius);

				// Create circle as base for arrow head cone
				headBaseVerts.Add(topCentre + offsetDir * headRadius);
				headBaseTris.AddRange(new[] { 0, (i + 1) % resolution, i % resolution });

				headConeVerts.Add(topCentre + offsetDir * headRadius);
				headConeTris.AddRange(new[] { resolution, i, (i + 1) % resolution });
			}

			headConeVerts.Add(Vector3.up * length);
			headBaseVerts.Add(topCentre);
			sideVerts.AddRange(bottomVerts);
			sideVerts.AddRange(topVerts);
			bottomVerts.Add(bottomCentre);

			// Sides
			for (int i = 0; i < resolution; i++)
			{
				sideTris.Add(i);
				sideTris.Add((i + 1) % resolution + resolution);
				sideTris.Add(i + resolution);

				sideTris.Add(i);
				sideTris.Add((i + 1) % resolution);
				sideTris.Add((i + 1) % resolution + resolution);
			}

			List<Vector3>[] allVertLists = new[] { bottomVerts, sideVerts, headBaseVerts, headConeVerts };
			List<int>[] allTriLists = new[] { bottomTris, sideTris, headBaseTris, headConeTris };
			MeshUtility.MeshFromMultipleSources(mesh, allVertLists, allTriLists);
		}
	}
}