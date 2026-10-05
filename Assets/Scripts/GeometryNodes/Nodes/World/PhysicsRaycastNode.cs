using UnityEngine;

namespace GeometryNodes
{
	/// Raycast against the scene's colliders instead of a mesh in the graph, for placing things on whatever is
	/// already built (terrain, a ship, a planet's collider). Fields like Raycast's, cast when a geometry node reads
	/// them; triggers are ignored. The scene must have synced its transforms (Physics.SyncTransforms) for colliders
	/// moved this frame. Positions and directions are in the graph's space; the evaluator's LocalToWorld (the
	/// renderer's transform) places them in the world, and hits come back in the graph's space.
	[GeoNode("Sample/Physics Raycast")]
	public class PhysicsRaycastNode : GeoNode
	{
		private sealed class Hits
		{
			public bool[] IsHit;
			public Vector3[] Position, Normal;
			public float[] Distance;
		}

		public override void Define()
		{
			InVector("Source Position");
			InVector("Ray Direction", Vector3.down);
			InFloat("Ray Length", 100);
			InInt("Layer Mask", -1);
			Out("Is Hit", ValueKind.Bool);
			Out("Hit Position", ValueKind.Vector);
			Out("Hit Normal", ValueKind.Vector);
			Out("Hit Distance", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var srcConnected = ctx.IsConnected("Source Position");
			var src = ctx.Field("Source Position");
			var dir = ctx.Field("Ray Direction");
			var len = ctx.Field("Ray Length");
			var mask = ctx.Int("Layer Mask");
			var toWorld = ctx.Evaluator?.LocalToWorld ?? Matrix4x4.identity;
			var toLocal = toWorld.inverse;
			var memo = new WorldFields.Memo<Hits>(c =>
			{
				// Physics on the main thread only: off it, the node reading this field runs again there
				MainThread.Require();
				var o = WorldFields.Positions(c, src, srcConnected);
				var d = dir.Vectors(c);
				var l = len.Floats(c);
				var h = new Hits { IsHit = new bool[c.Count], Position = new Vector3[c.Count], Normal = new Vector3[c.Count], Distance = new float[c.Count] };
				for (var i = 0; i < c.Count; i++)
				{
					if (d[i].sqrMagnitude < 1e-12f || l[i] <= 0)
					{
						continue;
					}
					var origin = toWorld.MultiplyPoint3x4(o[i]);
					var ray = toWorld.MultiplyVector(d[i].normalized * l[i]);
					if (!Physics.Raycast(origin, ray.normalized, out var hit, ray.magnitude, mask, QueryTriggerInteraction.Ignore))
					{
						continue;
					}
					h.IsHit[i] = true;
					h.Position[i] = toLocal.MultiplyPoint3x4(hit.point);
					h.Normal[i] = toLocal.MultiplyVector(hit.normal).normalized;
					h.Distance[i] = (h.Position[i] - o[i]).magnitude;
				}

				return h;
			});

			ctx.Set("Is Hit", Field.Of(c => memo.Get(c).IsHit));
			ctx.Set("Hit Position", Field.Of(c => memo.Get(c).Position));
			ctx.Set("Hit Normal", Field.Of(c => memo.Get(c).Normal));
			ctx.Set("Hit Distance", Field.Of(c => memo.Get(c).Distance));
		}
	}
}
