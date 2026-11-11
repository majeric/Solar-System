using System.Collections.Generic;
using Ada3D.Features.GeometryNodes;
using Ada3D.Models.Document;
using Ada3D.UnityHost;
using UnityEngine;
using UnityEngine.Rendering;
using Color = UnityEngine.Color;
using Material = UnityEngine.Material;
using Mesh = UnityEngine.Mesh;

/// <summary>
///     Gives an Ada3D Graph's mesh Heliopause's look (Majeric, 2026-11-10: "Heliopause's", and "Yes, flat"): the
///     colours the graph painted (Set Color) as vertex colours, every face flat shaded, drawn with the Structure
///     material like every other model. The package's component hands Unity the mesh without its colours or its
///     faces, so until it carries them this runs the graph a second time for those alone. That doubles the build,
///     which is nothing for a prop; drop the second run once the package brings them itself.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Ada3DGraph))]
[AddComponentMenu("Ada3D/Heliopause Look")]
public sealed class Ada3DStructureLook : MonoBehaviour
{
	[SerializeField]
	[Tooltip("The material the mesh is drawn with. None: the Geometry Nodes default, the Structure vertex-colour material.")]
	private Material material;

	[SerializeField]
	[Tooltip("Every face gets its own vertices and one normal, as Heliopause's own models have. Off: the normals Ada3D gave, which smooth round sides.")]
	private bool flatShaded = true;

	/// <summary>Why the look could not be put on, or null when it was.</summary>
	public string Problem { get; private set; }

	// After the graph's own Update, which builds the mesh and clears whatever was on it
	private void LateUpdate()
	{
		Ada3DGraph graph = GetComponent<Ada3DGraph>();
		Mesh mesh = graph.Mesh;
		if (mesh == null || mesh.vertexCount == 0 || mesh.HasVertexAttribute(VertexAttribute.Color))
		{
			return;
		}

		List<MeshPrimitive> runs = SecondRun(graph);
		if (runs == null)
		{
			return;
		}

		// The engine cuts its result into runs of one colour, in the order the component lays the vertices out, so a
		// run's colour is each of its vertices'
		List<Color32> colours = new List<Color32>(mesh.vertexCount);
		foreach (MeshPrimitive run in runs)
		{
			// 0 is a face nobody painted: white, as Heliopause's own graphs leave it
			System.Numerics.Vector4 c = run.Color == 0 ? System.Numerics.Vector4.One : PaintColor.Unpack(run.Color);
			Color32 colour = new Color(c.X, c.Y, c.Z, c.W);
			int count = run.Positions.Count / 3;
			for (int i = 0; i < count; i++)
			{
				colours.Add(colour);
			}
		}

		if (colours.Count != mesh.vertexCount)
		{
			Problem = "The second run made " + colours.Count + " vertices where the mesh has " + mesh.vertexCount + ".";
			return;
		}

		if (flatShaded)
		{
			Flatten(mesh, colours, runs);
		}
		else
		{
			mesh.SetColors(colours);
		}

		Material look = material ? material : GeometryNodes.GeometryOutput.DefaultMaterial;
		Material[] slots = new Material[mesh.subMeshCount];
		for (int s = 0; s < slots.Length; s++)
		{
			slots[s] = look;
		}

		GetComponent<MeshRenderer>().sharedMaterials = slots;
	}

	private void OnValidate()
	{
		// A change made here alone: have the graph build its mesh again, bare, and LateUpdate takes it from there
		Ada3DGraph graph = GetComponent<Ada3DGraph>();
		if (graph != null)
		{
			graph.Graph = graph.Graph;
		}
	}

	/// <summary>
	///     The same graph with the same inputs, run again for what the component leaves out: each run of triangles'
	///     colour and the face each triangle was cut from. Null, with <see cref="Problem" /> set, when it fails.
	/// </summary>
	private List<MeshPrimitive> SecondRun(Ada3DGraph graph)
	{
		Problem = null;
		if (graph.Graph == null)
		{
			return null;
		}

		EditableMesh made;
		try
		{
			GraphAsset asset = GraphAsset.Read(graph.Graph.text);
			GraphRunner runner = asset.Runner();
			runner.HostFrame = GraphFrame.Unity;
			foreach (GraphInput input in graph.Inputs)
			{
				runner.Set(input.Name, input.Value);
			}

			GraphHost host = asset.Host();
			using (Work.Under(System.Threading.CancellationToken.None))
			using (FaceMaker.As(0))
			{
				made = GeometryNodeGraphs.Run(runner.Graph, asset.Input ?? new EditableMesh(), host, out _, out _, runner.Groups, runner.Frame);
			}
		}
		catch (System.Exception e)
		{
			Problem = "The second run failed: " + e.Message;
			return null;
		}

		if (made == null)
		{
			Problem = "The second run made no mesh.";
			return null;
		}

		return Ada3D.Models.Document.MeshTopology.Triangulate(made);
	}

	/// <summary>
	///     The mesh again with every face on its own vertices and one normal across it, which is how Heliopause's own
	///     models are shaded. A face's triangles keep sharing its corners, so a quad stays four vertices.
	/// </summary>
	private static void Flatten(Mesh mesh, List<Color32> colours, List<MeshPrimitive> runs)
	{
		// The face of each triangle, slot by slot in the order the component filed them into submeshes
		int slots = mesh.subMeshCount;
		List<int>[] faces = new List<int>[slots];
		for (int s = 0; s < slots; s++)
		{
			faces[s] = new List<int>();
		}

		foreach (MeshPrimitive run in runs)
		{
			int slot = Mathf.Clamp(run.MaterialSlot, 0, slots - 1);
			faces[slot].AddRange(run.TriangleFaces);
		}

		Vector3[] oldPositions = mesh.vertices;
		Vector2[] oldUvs = mesh.uv;
		bool hasUvs = oldUvs.Length == oldPositions.Length;
		List<Vector3> positions = new List<Vector3>();
		List<Vector2> uvs = new List<Vector2>();
		List<Color32> flatColours = new List<Color32>();
		List<int> faceOf = new List<int>();
		Dictionary<(int Face, int Vertex), int> corners = new Dictionary<(int Face, int Vertex), int>();
		Dictionary<int, Vector3> normalOf = new Dictionary<int, Vector3>();
		int[][] triangles = new int[slots][];
		for (int s = 0; s < slots; s++)
		{
			int[] old = mesh.GetTriangles(s);
			if (faces[s].Count != old.Length / 3)
			{
				// Not the mesh the second run made: leave it as the component built it, with its colours
				mesh.SetColors(colours);
				return;
			}

			int[] flat = new int[old.Length];
			for (int t = 0; t < old.Length; t += 3)
			{
				int face = faces[s][t / 3];
				Vector3 a = oldPositions[old[t]], b = oldPositions[old[t + 1]], c = oldPositions[old[t + 2]];
				normalOf.TryGetValue(face, out Vector3 sum);
				normalOf[face] = sum + Vector3.Cross(b - a, c - a);
				for (int k = 0; k < 3; k++)
				{
					int vertex = old[t + k];
					if (!corners.TryGetValue((face, vertex), out int index))
					{
						index = positions.Count;
						corners[(face, vertex)] = index;
						positions.Add(oldPositions[vertex]);
						flatColours.Add(colours[vertex]);
						faceOf.Add(face);
						if (hasUvs)
						{
							uvs.Add(oldUvs[vertex]);
						}
					}

					flat[t + k] = index;
				}
			}

			triangles[s] = flat;
		}

		List<Vector3> normals = new List<Vector3>(positions.Count);
		foreach (int face in faceOf)
		{
			normals.Add(normalOf[face].normalized);
		}

		mesh.Clear();
		mesh.indexFormat = positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
		mesh.SetVertices(positions);
		mesh.SetNormals(normals);
		mesh.SetColors(flatColours);
		if (hasUvs)
		{
			mesh.SetUVs(0, uvs);
		}

		mesh.subMeshCount = slots;
		for (int s = 0; s < slots; s++)
		{
			mesh.SetTriangles(triangles[s], s, false);
		}

		mesh.RecalculateBounds();
	}
}
