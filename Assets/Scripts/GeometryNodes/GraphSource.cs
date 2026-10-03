using UnityEngine;

namespace GeometryNodes
{
	/// On an object a Geometry Nodes graph built: which graph made it and where it sits in the place ("City/Core/Villa
	/// 12"), so a generated scene can be traced back to the graph to change (Majeric, 2026-10-01). The inspector has an
	/// Open Graph button.
	public class GraphSource : MonoBehaviour
	{
		[Tooltip("The graph that made this object")]
		public GeometryGraph graph;

		[Tooltip("Where it sits in what was generated: the places and groups it was made in")]
		public string place;

		public void Set(GeometryGraph source, string path)
		{
			graph = source;
			place = path;
		}
	}
}
