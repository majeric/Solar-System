using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// On the holder of one placement's GPU-instanced copies ("Pine (1,240 copies)"): the copies have no objects of
	/// their own, so this stands for them in the hierarchy, says which graph makes them and where they were placed,
	/// and finds their batches on the renderer (to frame them, outline them, or pick them in the Scene view).
	public class InstancedCopies : MonoBehaviour
	{
		[Tooltip("The graph that makes the copies' shape")]
		public GeometryGraph graph;

		[Tooltip("Where they were placed and what they are: the places and groups that placed them, and the shape")]
		public string place;

		[Tooltip("How many copies the renderer draws for this placement")]
		public int copies;

		[Tooltip("Round all the copies, in the renderer's space")]
		public Bounds bounds;

		/// The most copies outlined when selected (a few thousand boxes are quick to draw; tens of thousands are not)
		private const int MaxOutlined = 4000;

		public void Set(GeometryGraph source, string path, int count, Bounds box)
		{
			graph = source;
			place = path;
			copies = count;
			bounds = box;
		}

		public GeometryGraphRenderer Renderer => GetComponentInParent<GeometryGraphRenderer>(true);

		/// The batches the renderer draws for this placement (the live build's or the saved bake's)
		public IEnumerable<InstancedBatch> Batches()
		{
			var r = Renderer;
			if (r == null || r.DrawnBatches == null)
			{
				yield break;
			}

			foreach (var batch in r.DrawnBatches)
			{
				if (batch.placement == place)
				{
					yield return batch;
				}
			}
		}

		/// The space the copies' matrices are in
		public Matrix4x4 RendererToWorld
		{
			get
			{
				var r = Renderer;
				return r != null ? r.transform.localToWorldMatrix : Matrix4x4.identity;
			}
		}

		public Bounds WorldBounds() => GeometryOutput.TransformBounds(RendererToWorld, bounds);

		/// Outlines each copy (up to MaxOutlined), so a selected placement shows where its copies are
		private void OnDrawGizmosSelected()
		{
			var toWorld = RendererToWorld;
			Gizmos.color = new Color(1f, 0.75f, 0.2f, 0.8f);
			var drawn = 0;
			foreach (var batch in Batches())
			{
				if (!batch.mesh)
				{
					continue;
				}

				var b = batch.mesh.bounds;
				foreach (var m in batch.matrices)
				{
					if (drawn++ >= MaxOutlined)
					{
						break;
					}

					Gizmos.matrix = toWorld * m;
					Gizmos.DrawWireCube(b.center, b.size);
				}
			}

			if (drawn > MaxOutlined || drawn == 0)
			{
				Gizmos.matrix = toWorld;
				Gizmos.DrawWireCube(bounds.center, bounds.size);
			}

			Gizmos.matrix = Matrix4x4.identity;
		}
	}
}
