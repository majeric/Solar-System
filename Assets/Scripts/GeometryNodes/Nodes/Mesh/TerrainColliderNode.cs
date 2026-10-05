using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Terrain Collider")]
	public class TerrainColliderNode : ColliderNode<TerrainColliderData>
	{
		protected override void DefineCollider()
		{
			InObject("Terrain Data");
			InVector("Position");
		}
		protected override TerrainColliderData CreateCollider(NodeContext ctx, Geometry geometry)
		{
			var terrain = ctx.Object("Terrain Data") as TerrainData;
			if (terrain == null)
			{
				throw new System.InvalidOperationException("Terrain Collider needs a TerrainData asset");
			}
			return new TerrainColliderData { Terrain = terrain, Transform = Matrix4x4.Translate(ctx.Vector("Position")) };
		}
	}
}
