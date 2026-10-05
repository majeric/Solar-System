using System;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		private static void WithCollider(string path, Action<Collider, GeometryOutput> check,
			Action<GraphBuilder.NodeRef> configure = null, bool rigidbody = false)
		{
			var builder = GraphBuilder.New();
			var root = new GameObject("Geometry collider test");
			GeometryOutput output = null;
			try
			{
				if (rigidbody)
				{
					root.AddComponent<Rigidbody>().useGravity = false;
				}
				var cube = builder.Node("Mesh/Cube").Set("Size", new Vector3(2, 4, 6));
				var node = builder.Node(path).From(cube, "Mesh", "Geometry");
				configure?.Invoke(node);
				builder.Output(node);
				var result = builder.Graph.Evaluate();
				Assert.IsTrue(result.Ok, string.Join("; ", result.Errors));
				output = GeometryOutput.From(result);
				output.Build(root.transform, null);
				Physics.SyncTransforms();
				var colliders = root.GetComponentsInChildren<Collider>();
				Assert.AreEqual(1, colliders.Length);
				check(colliders[0], output);
			}
			finally
			{
				Object.DestroyImmediate(root);
				if (output != null)
				{
					foreach (var part in output.Meshes)
					{
						Object.DestroyImmediate(part.Mesh);
					}
				}
				Object.DestroyImmediate(builder.Graph);
			}
		}

		[Test]
		public void ColliderNodesBuildTheirDeclaredComponents()
		{
			WithCollider("Geometry/Box Collider", (c, _) =>
			{
				Assert.IsInstanceOf<BoxCollider>(c);
				Assert.AreEqual(new Vector3(4, 6, 8), ((BoxCollider)c).size);
			}, n => n.Set("Padding", Vector3.one));
			WithCollider("Geometry/Sphere Collider", (c, _) =>
			{
				Assert.IsInstanceOf<SphereCollider>(c);
				Assert.AreEqual(Mathf.Sqrt(14), ((SphereCollider)c).radius, 0.0001f);
			});
			WithCollider("Geometry/Capsule Collider", (c, _) =>
			{
				var capsule = c as CapsuleCollider;
				Assert.IsNotNull(capsule);
				Assert.AreEqual(2, capsule.direction);
				Assert.AreEqual(Mathf.Sqrt(5), capsule.radius, 0.0001f);
				Assert.AreEqual(6 + 2 * Mathf.Sqrt(5), capsule.height, 0.0001f);
			}, n => n.Setting("Direction", "Z"));
		}

		[Test]
		public void CylinderColliderIsAConvexPrismAlongItsAxis()
		{
			// The cube is 2 x 4 x 6; along Z the radial extents are (1, 2), so a fitted cylinder has radius sqrt(5)
			WithCollider("Geometry/Cylinder Collider", (c, _) =>
			{
				var mesh = c as MeshCollider;
				Assert.IsNotNull(mesh);
				Assert.IsTrue(mesh.convex);
				var b = mesh.sharedMesh.bounds;
				Assert.AreEqual(6, b.size.z, 0.001f);
				Assert.AreEqual(Mathf.Sqrt(5) * 2, b.size.x, 0.01f);
				// 8 side quads and two 8-gon caps, fanned: 16 + 12 triangles
				Assert.AreEqual(28 * 3, mesh.sharedMesh.triangles.Length);
				Assert.IsTrue(mesh.Raycast(new Ray(new Vector3(0, 0, 10), Vector3.back), out var hit, 20));
				Assert.AreEqual(3, hit.point.z, 0.001f);
			}, n => n.Setting("Direction", "Z"));
			WithCollider("Geometry/Cylinder Collider", (c, _) =>
			{
				var b = ((MeshCollider)c).sharedMesh.bounds;
				Assert.AreEqual(3, b.size.y, 0.001f);
				Assert.AreEqual(2, b.size.x, 0.01f);
				Assert.AreEqual(new Vector3(0, 1, 0), b.center);
			}, n => n.Set("Fit Bounds", false).Set("Radius", 1f).Set("Height", 3f).Set("Offset", Vector3.up));
		}

		[Test]
		public void ColliderDimensionsStayPositive()
		{
			WithCollider("Geometry/Box Collider", (c, _) => Assert.Greater(((BoxCollider)c).size.x, 0),
				n => n.Set("Padding", Vector3.one * -100));
			WithCollider("Geometry/Capsule Collider", (c, _) =>
			{
				var capsule = (CapsuleCollider)c;
				Assert.Greater(capsule.radius, 0);
				Assert.GreaterOrEqual(capsule.height, 2 * capsule.radius);
			}, n => n.Set("Fit Bounds", false).Set("Radius", -1f).Set("Height", -4f));
		}

		[Test]
		public void MeshColliderUsesMeshAndReleasesOwnedMesh()
		{
			Mesh owned = null;
			WithCollider("Geometry/Mesh Collider", (c, _) =>
			{
				Assert.IsInstanceOf<MeshCollider>(c);
				var mesh = (MeshCollider)c;
				Assert.IsFalse(mesh.convex);
				owned = mesh.sharedMesh;
				Assert.AreEqual(36, owned.triangles.Length);
				Assert.IsTrue(mesh.Raycast(new Ray(Vector3.up * 10, Vector3.down), out var hit, 20));
				Assert.AreEqual(2, hit.point.y, 0.001f);
			});
			Assert.IsTrue(owned == null, "The generated collider mesh leaked after its child was destroyed");
			WithCollider("Geometry/Mesh Collider", (c, _) => Assert.IsTrue(((MeshCollider)c).convex),
				n => n.Set("Convex", true), true);
		}

		[Test]
		public void NonConvexPreservesGapWhereConvexEnclosesIt()
		{
			foreach (var convex in new[] { false, true })
			{
				var builder = GraphBuilder.New();
				var root = new GameObject("Concavity test");
				GeometryOutput output = null;
				try
				{
					var cube = builder.Node("Mesh/Cube");
					var left = builder.Node("Geometry/Transform").From(cube, "Mesh", "Geometry").Set("Translation", Vector3.left * 2);
					var right = builder.Node("Geometry/Transform").From(cube, "Mesh", "Geometry").Set("Translation", Vector3.right * 2);
					var joined = builder.Node("Geometry/Join Geometry").From(left, "Geometry", "Geometry 1").From(right, "Geometry", "Geometry 2");
					builder.Output(builder.Node(convex ? "Geometry/Convex Mesh Collider" : "Geometry/Non-convex Mesh Collider").From(joined, "Geometry", "Geometry"));
					output = builder.Graph.Build();
					output.Build(root.transform, null);
					Physics.SyncTransforms();
					var collider = root.GetComponentInChildren<MeshCollider>();
					Assert.AreEqual(convex, collider.convex);
					Assert.AreEqual(convex, collider.Raycast(new Ray(Vector3.up * 10, Vector3.down), out _, 20));
					Assert.IsTrue(collider.Raycast(new Ray(new Vector3(2, 10, 0), Vector3.down), out _, 20));
				}
				finally
				{
					Object.DestroyImmediate(root);
					if (output != null)
					{
						foreach (var part in output.Meshes)
						{
							Object.DestroyImmediate(part.Mesh);
						}
					}
					Object.DestroyImmediate(builder.Graph);
				}
			}
		}

		[Test]
		public void ColliderTransformDoesNotMutateOtherBranches()
		{
			var original = new Geometry();
			original.Colliders.Add(new SphereColliderData { Centre = Vector3.right, Radius = 0.5f });
			var copy = original.Clone();
			var matrix = Matrix4x4.TRS(new Vector3(3, 4, 5), Quaternion.Euler(0, 90, 0), Vector3.one * 2);
			copy.Transform(matrix);
			var a = new GameObject("Original collider");
			var b = new GameObject("Moved collider");
			try
			{
				var ca = (SphereCollider)original.Colliders[0].Build(a);
				var cb = (SphereCollider)copy.Colliders[0].Build(b);
				Assert.Less(Vector3.Distance(Vector3.right, ca.transform.TransformPoint(ca.center)), 0.0001f);
				Assert.Less(Vector3.Distance(matrix.MultiplyPoint3x4(Vector3.right), cb.transform.TransformPoint(cb.center)), 0.0001f);
				Assert.Less(Vector3.Distance(Vector3.one * 2, cb.transform.localScale), 0.0001f);
			}
			finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
		}

		[Test]
		public void MeshColliderSnapshotsGeometryBeforeLaterChanges()
		{
			var result = Run(b =>
			{
				var cube = b.Node("Mesh/Cube");
				var collider = b.Node("Geometry/Mesh Collider").From(cube, "Mesh", "Geometry");
				b.Output(b.Node("Geometry/Set Position").From(collider, "Geometry", "Geometry").Set("Offset", Vector3.up * 10));
			});
			Assert.AreEqual(10, result.Geometry.Bounds().center.y, 0.0001f);
			var snapshot = (MeshColliderData)result.Geometry.Colliders[0];
			Assert.AreEqual(0, new Geometry { Mesh = snapshot.Mesh }.Bounds().center.y, 0.0001f);
		}

		[Test]
		public void TerrainColliderUsesHeightmapAndReportsMissingData()
		{
			var builder = GraphBuilder.New();
			builder.Output(builder.Node("Geometry/Terrain Collider"));
			Assert.IsFalse(builder.Graph.Evaluate().Ok);
			Object.DestroyImmediate(builder.Graph);
			var terrain = new TerrainData { heightmapResolution = 33, size = new Vector3(8, 4, 8) };
			var heights = new float[33, 33];
			for (var z = 0; z < 33; z++)
			{
				for (var x = 0; x < 33; x++)
				{
					heights[z, x] = 0.25f;
				}
			}
			terrain.SetHeights(0, 0, heights);
			try
			{
				WithCollider("Geometry/Terrain Collider", (c, _) =>
				{
					Assert.AreSame(terrain, ((TerrainCollider)c).terrainData);
					Assert.IsTrue(c.Raycast(new Ray(new Vector3(14, 10, 4), Vector3.down), out var hit, 20));
					Assert.AreEqual(1, hit.point.y, 0.001f);
				}, n => n.Set("Terrain Data", terrain).Set("Position", Vector3.right * 10));
			}
			finally { Object.DestroyImmediate(terrain); }
		}

		[Test]
		public void WheelColliderTransfersSuspensionFrictionAndControls()
		{
			WithCollider("Geometry/Wheel Collider", (c, _) =>
			{
				var wheel = c as WheelCollider;
				Assert.IsNotNull(wheel);
				Assert.AreEqual(0.75f, wheel.radius);
				Assert.AreEqual(40000, wheel.suspensionSpring.spring);
				Assert.AreEqual(0.6f, wheel.suspensionSpring.targetPosition);
				Assert.AreEqual(1.5f, wheel.forwardFriction.stiffness);
				Assert.AreEqual(0.7f, wheel.sidewaysFriction.asymptoteSlip);
				Assert.AreEqual(100, wheel.motorTorque);
				Assert.AreEqual(12, wheel.steerAngle, 0.0001f);
			}, n => n.Set("Radius", 0.75f).Set("Spring", 40000f).Set("Target Position", 0.6f)
				.Set("Forward Stiffness", 1.5f).Set("Sideways Asymptote Slip", 0.7f).Set("Motor Torque", 100f).Set("Steer Angle", 12f), true);
		}

		[Test]
		public void InstancedCollidersSurviveBothOutputModes()
		{
			foreach (var realise in new[] { false, true })
			{
				var geometry = new Geometry();
				geometry.Colliders.Add(new SphereColliderData { Radius = 0.5f });
				var instances = new InstanceData();
				var reference = instances.AddRef(new InstanceRef { Geometry = geometry });
				instances.Add(reference, Matrix4x4.Translate(Vector3.right * 3));
				instances.Add(reference, Matrix4x4.Translate(Vector3.left * 3));
				var output = GeometryOutput.From(new GraphResult { Geometry = new Geometry { Instances = instances } }, realise);
				Assert.AreEqual(2, output.Colliders.Count);
				var root = new GameObject("Instanced colliders test");
				try
				{
					output.Build(root.transform, null);
					var colliders = root.GetComponentsInChildren<SphereCollider>();
					Assert.AreEqual(2, colliders.Length);
					Assert.AreEqual(3, colliders[0].transform.position.x, 0.0001f);
					Assert.AreEqual(-3, colliders[1].transform.position.x, 0.0001f);
				}
				finally { Object.DestroyImmediate(root); }
			}
		}

		[Test]
		public void CollidersCanBeDisabledAtBuild()
		{
			var root = new GameObject("Disabled colliders test");
			try
			{
				var output = new GeometryOutput();
				output.Colliders.Add(new SphereColliderData { Radius = 1 });
				output.Build(root.transform, null, false);
				Assert.AreEqual(0, root.GetComponentsInChildren<Collider>().Length);
			}
			finally { Object.DestroyImmediate(root); }
		}
	}
}
