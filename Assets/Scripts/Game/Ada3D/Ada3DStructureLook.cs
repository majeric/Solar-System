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
///     Gives an Ada3D Graph's mesh Heliopause's look (Majeric, 2026-11-10: "Heliopause's"): the colours the graph
///     painted (Set Color) as vertex colours, drawn with the Structure material like every other model. The package's
///     component hands Unity the mesh without its colours, so until it carries them this runs the graph a second time
///     for the colours alone. That doubles the build, which is nothing for a prop; drop the second run once the
///     package brings the colours itself.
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

	/// <summary>Why the colours could not be put on, or null when they were.</summary>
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

		Color32[] colours = Colours(graph, mesh.vertexCount);
		if (colours == null)
		{
			return;
		}

		mesh.colors32 = colours;
		Material look = material ? material : GeometryNodes.GeometryOutput.DefaultMaterial;
		Material[] slots = new Material[mesh.subMeshCount];
		for (int s = 0; s < slots.Length; s++)
		{
			slots[s] = look;
		}

		GetComponent<MeshRenderer>().sharedMaterials = slots;
	}

	/// <summary>
	///     A colour for each vertex of the mesh the component built, from a second run of the same graph with the
	///     same inputs. The engine cuts its result into runs of one colour, in the order the component lays the
	///     vertices out, so a run's colour is each of its vertices'. Null, with <see cref="Problem" /> set, when the
	///     second run does not match the first.
	/// </summary>
	private Color32[] Colours(Ada3DGraph graph, int vertexCount)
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
			Problem = "The colours' run failed: " + e.Message;
			return null;
		}

		if (made == null)
		{
			Problem = "The colours' run made no mesh.";
			return null;
		}

		List<Color32> colours = new List<Color32>(vertexCount);
		foreach (MeshPrimitive primitive in Ada3D.Models.Document.MeshTopology.Triangulate(made))
		{
			// 0 is a face nobody painted: white, as Heliopause's own graphs leave it
			System.Numerics.Vector4 c = primitive.Color == 0 ? System.Numerics.Vector4.One : PaintColor.Unpack(primitive.Color);
			Color32 colour = new Color(c.X, c.Y, c.Z, c.W);
			int count = primitive.Positions.Count / 3;
			for (int i = 0; i < count; i++)
			{
				colours.Add(colour);
			}
		}

		if (colours.Count != vertexCount)
		{
			Problem = "The colours' run made " + colours.Count + " vertices where the mesh has " + vertexCount + ".";
			return null;
		}

		return colours.ToArray();
	}
}
