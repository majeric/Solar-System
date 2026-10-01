using UnityEngine;

namespace GeometryNodes
{
	/// Unity has no cylinder collider, so this is a convex mesh collider shaped as a low-poly cylinder: posts and
	/// pipes collide as round things without a capsule's domed ends.
	[GeoNode("Geometry/Cylinder Collider")]
	public class CylinderColliderNode : ColliderNode<MeshColliderData>
	{
		protected override void DefineCollider()
		{
			Setting("Direction", "Y", "X", "Y", "Z");
			InInt("Sides", 8);
			InBool("Fit Bounds", true);
			InFloat("Radius", 0.5f);
			InFloat("Height", 2);
			InFloat("Padding");
			InVector("Offset");
		}

		protected override MeshColliderData CreateCollider(NodeContext ctx, Geometry geometry)
		{
			var bounds = geometry.Bounds();
			var axis = ctx.Setting("Direction") == "X" ? 0 : ctx.Setting("Direction") == "Z" ? 2 : 1;
			var radial = bounds.extents;
			radial[axis] = 0;
			var fit = ctx.Bool("Fit Bounds");
			var padding = ctx.Float("Padding");
			var radius = Mathf.Max(0.001f, (fit ? radial.magnitude : ctx.Float("Radius")) + padding);
			var height = Mathf.Max(0.001f, (fit ? bounds.size[axis] : ctx.Float("Height")) + padding * 2);
			var sides = Mathf.Clamp(ctx.Int("Sides"), 3, 64);
			var mesh = ConeNode.Build(sides, radius, radius, height, true);
			var rotation = axis == 0 ? Quaternion.Euler(0, 0, -90) : axis == 2 ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
			mesh.Transform(Matrix4x4.TRS(bounds.center + ctx.Vector("Offset"), rotation, Vector3.one));
			return new MeshColliderData { Mesh = mesh, Convex = true };
		}
	}
}
