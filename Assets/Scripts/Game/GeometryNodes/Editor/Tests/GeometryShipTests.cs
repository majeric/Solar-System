using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;
using static GeometryNodes.Editor.GeometryNodesTests;
using Object = UnityEngine.Object;

namespace Heliopause.GeometryNodes.Editor
{
	/// Tests of the ship graph (ShipGraph) against the modelled ship (Ship.fbx and build_ship.py's numbers), and
	/// of the shape nodes it brought: Curve From Points, Quadrilateral, Mirror
	public partial class HeliopauseNodesTests
	{
		private const string ShipModelPath = "Assets/Graphics/Models/Ship/Ship.fbx";
		private const float ShipDoorZ = -(ShipGraph.TailY + 0.15f);        // the transom slab's middle
		/// The standard door's radius in the model's numbers (it is a person's size in the half-size ship)
		private const float ShipDoorRadius = ShipGraph.DoorRadius / ShipGraph.ShipScale;
		private const float ShipDoorY = ShipGraph.FloorZ + ShipDoorRadius;

		/// The door at the model's size (its 1.3 m radius: Door Radius in metres at the ship's scale), for the tests that
		/// match it piece by piece
		private static readonly Dictionary<string, object> ShipModelDoor = new() { ["Door Radius"] = ShipGraph.Aperture * ShipGraph.ShipScale };

		/// The anchors the half-size ship moved on purpose (2026-10-06): the stations' seats and zones (compact stations,
		/// in metres), the door's panels (out beside the larger opening, one had come into the doorway) and the cat beds (lifted over the heads with their shelves, and in to the wall: ShipGraph.WallFittings)
		private static bool ShipMovedAnchor(string name) => name.StartsWith("Seat_") || name is "Zone_Comms" or "Zone_Engineering" or "Zone_Telescope" or "Panel_DoorInside" or "Panel_DoorPorch";

		private static Vector3 ShipBedLift(Vector3 model) => model + new Vector3(-Mathf.Sign(model.x) * 0.15f, 1.52f, 0);

		/// Evaluates a fresh ship graph with parameters, then frees the graph and its inner graphs. The ship is drawn at
		/// ShipGraph.ShipScale; the result is in the model's numbers (scaled back by 1/ShipScale) unless inMetres, so the
		/// hull is checked against the model it is scaled from
		private static GraphResult ShipEvaluate(Dictionary<string, object> parameters = null, Action<long> ms = null, bool inMetres = false)
		{
			GraphBuilder b = GraphBuilder.New("Ship");
			ShipGraph.Build(b);
			try
			{
				Stopwatch watch = Stopwatch.StartNew();
				GraphResult r = b.Graph.Evaluate(parameters);
				ms?.Invoke(watch.ElapsedMilliseconds);
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				if (!inMetres)
				{
					r.Geometry.Transform(Matrix4x4.Scale(Vector3.one / ShipGraph.ShipScale));
				}
				return r;
			}
			finally
			{
				HashSet<GeometryGraph> inner = new HashSet<GeometryGraph>();
				ShipInnerGraphs(b.Graph, inner);
				foreach (GeometryGraph g in inner)
				{
					Object.DestroyImmediate(g);
				}
				Object.DestroyImmediate(b.Graph);
			}
		}

		private static void ShipInnerGraphs(GeometryGraph graph, HashSet<GeometryGraph> into)
		{
			foreach (NodeData n in graph.nodes)
			{
				foreach (PortValue d in n.defaults)
			{
				if (d.obj is GeometryGraph g && g != graph && into.Add(g))
				{
					ShipInnerGraphs(g, into);
				}
			}
			}
		}

		/// The modelled ship's bounds in its root's frame (the model's y up, +z nose), skipping the COL_ meshes and
		/// the parts the graph has redesigned
		private static Bounds ShipModelBounds()
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			Assert.IsNotNull(model, "no ship model at " + ShipModelPath);
			bool any = false;
			Bounds bounds = new Bounds();
			foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
			{
				if (mf.name.StartsWith("COL_") || mf.sharedMesh == null)
				{
					continue;
				}
				// Parts Majeric redesigned in the graph (2026-09-30): the RCS thrusters (four smaller clusters on the
				// skids) and the dorsal housing with its tanks (the tanks now hang under the hull)
				if (mf.name.StartsWith("Thruster") || mf.name.StartsWith("Dorsal_") || mf.name.StartsWith("Tank_"))
				{
					continue;
				}
				foreach (Vector3 v in mf.sharedMesh.vertices)
				{
					Vector3 w = mf.transform.TransformPoint(v);
					if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; }
					else
					{
						bounds.Encapsulate(w);
					}
				}
			}

			Assert.IsTrue(any, "the ship model has no meshes");
			return bounds;
		}

		private static Vector3 ShipModelPoint(string name)
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
			{
				if (t.name == name)
				{
					return t.position;
				}
			}
			Assert.Fail("no " + name + " in the ship model");
			return Vector3.zero;
		}

		/// Faces in the transom's slab (a thin band of z), by the distance of their centre from the door's centre;
		/// the threshold step under the door (which fills the circle's bottom segment, as in the model) is left out
		private static List<float> ShipTransomRadii(MeshData m, float doorZ, float doorY)
		{
			List<float> radii = new List<float>();
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				if (Mathf.Abs(c.z - doorZ) > 0.12f)
				{
					continue;
				}
				if (c.y < ShipGraph.ThreshZ + 0.02f && Mathf.Abs(c.x) < 0.7f)
				{
					continue;
				}
				radii.Add(new Vector2(c.x, c.y - doorY).magnitude);
			}

			return radii;
		}

		/// The bounds of the points low on one side (x &gt; 4.2, y &lt; 1.7: a skid rail, its strut feet and its curled ends)
		/// within a band of z, in the ship's frame
		private static Bounds ShipRailBounds(IEnumerable<Vector3> points, float zMin, float zMax)
		{
			bool any = false;
			Bounds bounds = new Bounds();
			foreach (Vector3 p in points)
			{
				if (p.x < 4.2f || p.y > 1.7f || p.z < zMin || p.z > zMax)
				{
					continue;
				}
				if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
				else
				{
					bounds.Encapsulate(p);
				}
			}

			Assert.IsTrue(any, "no skid rail points");
			return bounds;
		}

		[Test]
		public void ShipHasTheModelsNamedPartsAnchorsAndDoorColliders()
		{
			// The game finds the ship's parts by name: every empty it uses is an anchor where the model has it (the door at
			// the model's size), turned the same way, but those the half-size ship moved on purpose; the cat beds where
			// their shelves went; the windscreen is its own object
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			Dictionary<string, Transform> real = model.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name);
			GraphResult result = ShipEvaluate(ShipModelDoor);
			GeometryOutput output = GeometryOutput.From(result);
			Dictionary<string, AnchorData> anchors = output.Anchors.ToDictionary(a => a.Name);
			foreach ((string name, Vector3 _, Quaternion _) in ShipGraph.CabinAnchors.Concat(ShipGraph.TailAnchors))
			{
				Assert.IsTrue(anchors.ContainsKey(name), "no anchor " + name);
				Assert.IsTrue(real.ContainsKey(name), name + " isn't in the model");
				if (ShipMovedAnchor(name))
				{
					continue;
				}
				Matrix4x4 a = anchors[name].Matrix;
				Vector3 want = name.StartsWith("Bed_") ? ShipBedLift(real[name].position) : real[name].position;
				Assert.Less(((Vector3)a.GetColumn(3) - want).magnitude, 0.002f, name + " position");
				Assert.Less(Quaternion.Angle(a.rotation, real[name].rotation), 0.1f, name + " rotation");
			}

			Assert.AreEqual("Front Window", output.Objects.Single().Name);
			GameObject parent = new GameObject("Ship colliders");
			try
			{
				output.Build(parent.transform, null);
				Physics.SyncTransforms();
				Dictionary<string, Collider> built = parent.GetComponentsInChildren<Collider>().Where(c => c.name.StartsWith("COL_")).ToDictionary(c => c.name);
				// The door's colliders are for the standard door (a person's size), checked by ShipDoorwayLetsTheAstronautThrough
				foreach (string name in new[] { "COL_Door", "COL_Transom_L", "COL_Transom_R", "COL_Transom_T", "COL_Transom_B" }.Concat(Enumerable.Range(0, 8).Select(k => "COL_DoorFrame_" + k)))
				{
					Assert.IsTrue(built.ContainsKey(name), "no collider " + name);
				}

				foreach (string name in new[] { "COL_Floor", "COL_Terminal", "COL_PilotSeat", "COL_PilotSeatBack", "COL_Cubbies", "COL_Threshold", "COL_Porch", "COL_CatShelf_P", "COL_CatShelf_S", "COL_TelescopeSeat", "COL_CommsSeat", "COL_EngineeringSeat" })
				{
					Assert.IsTrue(built.ContainsKey(name), "no collider " + name);
				}
				Assert.IsTrue(built["COL_Door"] is MeshCollider { convex: true });
			}
			finally { Object.DestroyImmediate(parent); }
		}

		[Test]
		public void ShipSkidRailsCurlUpLikeTheModels()
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			List<Vector3> graph = ShipEvaluate().Geometry.Mesh.Positions;
			foreach ((string part, float zMin, float zMax) in new[] { ("Skids.001", 0f, 12f), ("Skids.002", -12f, 0f) })
			{
				List<Vector3> points = new List<Vector3>();
				foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
				{
					if (mf.name != part)
					{
						continue;
					}
					foreach (Vector3 v in mf.sharedMesh.vertices)
					{
						points.Add(mf.transform.TransformPoint(v));
					}
				}

				Bounds real = ShipRailBounds(points, zMin, zMax);
				Bounds built = ShipRailBounds(graph, zMin, zMax);
				// Length, the rail's width, how high the front curls and where it tucks in: within 15 cm of the model
				for (int axis = 0; axis < 3; axis++)
				{
					Assert.AreEqual(real.min[axis], built.min[axis], 0.15f, $"{part} min {"xyz"[axis]}");
					Assert.AreEqual(real.max[axis], built.max[axis], 0.15f, $"{part} max {"xyz"[axis]}");
				}
			}

			// The front curls up to about 1.6 m over its last metre; the back end lifts less, to about 0.8 m
			Bounds front = ShipRailBounds(graph, 8.3f, 12f);
			Bounds back = ShipRailBounds(graph, 2.5f, 2.9f);
			// The flat run is one long segment: sample its end ring, 2 m behind the front skid's middle
			Bounds middle = ShipRailBounds(graph, 3.6f, 4.1f);
			Assert.Greater(front.max.y, 1.45f);
			Assert.AreEqual(0.68f, middle.max.y, 0.05f, "the flat run is 0.68 m tall");
			Assert.AreEqual(0f, middle.min.y, 0.03f, "and sits on the ground");
			Assert.Greater(back.min.y, 0.25f, "the back tip lifts off the ground (the model's: 0.37 to 0.56 m up)");
			Assert.Less(back.max.y, front.max.y - 0.5f, "less than the front");
			// The tips taper: the front's last 0.4 m and the back's last 0.3 m are thinner than the 0.74 m run
			Bounds tip = ShipRailBounds(graph, 8.75f, 12f);
			Assert.Less(tip.size.x, 0.6f, "the front tip narrows");
			Bounds tail = ShipRailBounds(graph, 2.5f, 2.75f);
			Assert.Less(tail.size.y, 0.45f, "the back tip narrows");
		}

		private static double RevolveVolume(MeshData m)
		{
			double v = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 p0 = m.Positions[m.Corner(f, 0)];
				for (int i = 1; i + 1 < m.FaceSize[f]; i++)
				{
					v += Vector3.Dot(p0, Vector3.Cross(m.Positions[m.Corner(f, i)], m.Positions[m.Corner(f, i + 1)])) / 6.0;
				}
			}

			return v;
		}

		[Test]
		public void RevolveTurnsAProfileIntoClosedOutwardSolids()
		{
			// A closed rectangle 1 m out and 2 m along z: a 32-sided tube wall... drawn either way round
			foreach (string points in new[] { "1,0,0; 1,0,2; 0.5,0,2; 0.5,0,0", "0.5,0,0; 0.5,0,2; 1,0,2; 1,0,0" })
			{
				GraphResult r = Run(b => b.Output(b.Node("Mesh/Revolve").From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", points), "Curve", "Profile"), "Mesh"));
				MeshData m = r.Geometry.Mesh;
				float ring = 32 / 2f * Mathf.Sin(2 * Mathf.PI / 32);
				Assert.AreEqual(ring * (1 - 0.25f) * 2, RevolveVolume(m), 1e-3, "a tube wall, facing out");
				Assert.AreEqual(4 * 32, m.FaceCount);
				Assert.AreEqual(4 * 32, m.PointCount, "points shared round the seam");
			}

			// An open profile ending on the axis: a closed dome of fans at the pole, facing away from the axis
			GraphResult dome = Run(b => b.Output(b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 16)
				.From(b.Node("Curve/Curve From Points").Set("Points", "0,0,0; 1,0,0; 1,1,0; 0,1.5,0"), "Curve", "Profile"), "Mesh"));
			MeshData d = dome.Geometry.Mesh;
			Assert.AreEqual(16 * 3, d.FaceCount);
			Assert.AreEqual(2 + 16 * 2, d.PointCount, "one point at each pole");
			Assert.Greater(RevolveVolume(d), 0, "closed at both poles and facing out");
			for (int f = 0; f < d.FaceCount; f++)
			{
				Assert.GreaterOrEqual(d.FaceSize[f], 3);
			}

			// Half a turn is open at its ends
			GraphResult half = Run(b => b.Output(b.Node("Mesh/Revolve").Set("Angle", 180f).Set("Segments", 8)
				.From(b.Node("Curve/Curve From Points").Set("Points", "1,0,0; 1,0,1"), "Curve", "Profile"), "Mesh"));
			Assert.AreEqual(9 * 2, half.Geometry.Mesh.PointCount);
			Assert.AreEqual(0f, half.Geometry.Bounds().min.y, 1e-4f, "half a turn from +x round to -x");
		}

		[Test]
		public void SetShadeSmoothRoundsCurvesAndKeepsEdges()
		{
			// A capped cylinder: its side smooth all round, its caps and their edges still sharp at 90 degrees
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef profile = b.Node("Curve/Curve From Points").Set("Points", "0,0,0; 1,0,0; 1,0,2; 0,0,2");
				GraphBuilder.NodeRef tube = b.Node("Mesh/Revolve").Set("Segments", 24).From(profile, "Curve", "Profile");
				b.Output(b.Node("Mesh/Set Shade Smooth").From(tube, "Mesh", "Geometry"));
			});
			List<GeometryOutput.MeshPart> parts = GeometryOutput.ToMeshes(r.Geometry.Mesh);
			try
			{
				Mesh mesh = parts[0].Mesh;
				Vector3[] verts = mesh.vertices;
				Vector3[] normals = mesh.normals;
				int side = 0;
				for (int i = 0; i < verts.Length; i++)
				{
					Vector3 radial = new Vector3(verts[i].x, verts[i].y, 0);
					if (Mathf.Abs(normals[i].z) > 0.99f)
					{
						continue;
					}
					side++;
					// A smooth side's normal points straight out from the axis at every corner, not at its face's middle
					Assert.Greater(Vector3.Dot(normals[i], radial.normalized), 0.9999f);
				}

				Assert.AreEqual(24 * 4, side, "every side corner smooth");
				GraphResult flat = Run(b => b.Output(b.Node("Mesh/Revolve").Set("Segments", 24)
					.From(b.Node("Curve/Curve From Points").Set("Points", "0,0,0; 1,0,0; 1,0,2; 0,0,2"), "Curve", "Profile"), "Mesh"));
				Assert.IsNull(GeometryOutput.SmoothNormals(flat.Geometry.Mesh), "unmarked faces stay flat");
			}
			finally
			{
				foreach (GeometryOutput.MeshPart part in parts)
				{
					Object.DestroyImmediate(part.Mesh);
				}
			}
		}

		[Test]
		public void ShipWindowAndCoverAreTurnedLikeTheModelsAndTheGlassIsSeparate()
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			GraphResult r = ShipEvaluate();
			MeshData m = r.Geometry.Mesh;
			int[] materials = m.FaceAttrs.Get("material").Ints();
			bool[] smooth = m.FaceAttrs.Get(SetShadeSmoothNode.Smooth).Bools();
			int outer = 0;
			int inner = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (materials[f] == ShipGraph.WindowMaterial)
				{
					outer++;
				}
				if (materials[f] == ShipGraph.WindowInsideMaterial)
				{
					inner++;
				}
				if (materials[f] != 0)
				{
					Assert.IsTrue(smooth[f], "the glass is shaded smooth");
				}
			}

			Assert.AreEqual(9 * 32, outer, "the window's outer skin in the Window slot");
			Assert.AreEqual(7 * 32, inner, "its inner skin in the Window Inside slot");

			// Each full ring of the model's window and cover (32 points at one z) has the graph's radius at that z, on
			// average (the window's front third is a little oval, 9-13 cm taller than wide; the graph's round profile
			// takes each ring's mean), within 3 cm
			foreach (string part in new[] { "Front Window", "Front Cover" })
			{
				MeshFilter mf = Array.Find(model.GetComponentsInChildren<MeshFilter>(true), x => x.name == part);
				float squash = part == "Front Cover" ? 1.022f : 1;
				float Radius(Vector3 q) => new Vector2(q.x, (q.y - ShipGraph.NoseAxisY) / squash).magnitude;
				List<Vector2> graphRadii = new List<Vector2>();
				for (int p = 0; p < m.PointCount; p++)
				{
					Vector3 q = m.Positions[p];
					if (q.z > 5.4f && q.y > 1)
					{
						graphRadii.Add(new Vector2(q.z, Radius(q)));
					}
				}

				int checkedRings = 0;
				Dictionary<int, List<Vector3>> rings = new Dictionary<int, List<Vector3>>();
				foreach (Vector3 v in mf.sharedMesh.vertices)
				{
					Vector3 w = mf.transform.TransformPoint(v);
					int key = Mathf.RoundToInt(w.z * 1000);
					if (!rings.TryGetValue(key, out List<Vector3> list))
					{
						rings[key] = list = new List<Vector3>();
					}
					list.Add(w);
				}

				foreach (List<Vector3> ring in rings.Values)
				{
					if (ring.Count != 32)
					{
						continue;
					}
					float z = ring[0].z;
					float mean = 0f;
					foreach (Vector3 q in ring)
					{
						mean += Radius(q) / ring.Count;
					}
					float best = float.MaxValue;
					foreach (Vector2 g in graphRadii)
					{
						if (Mathf.Abs(g.x - z) < 0.002f)
						{
							best = Mathf.Min(best, Mathf.Abs(g.y - mean));
						}
					}
					if (best == float.MaxValue)
					{
						continue;
					}
					Assert.Less(best, 0.03f, $"{part} ring at z {z:0.000}, mean radius {mean:0.000}");
					checkedRings++;
				}

				Assert.Greater(checkedRings, 5, part + ": enough rings compared");
			}
		}

		[Test]
		public void ShipDishIsTurnedAndTiltedLikeTheModelsWithItsFeedAndArm()
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			MeshData m = ShipEvaluate().Geometry.Mesh;
			Vector3 axis = Quaternion.Euler(ShipGraph.DishTilt, 0, 0) * Vector3.up;
			Vector2 InDish(Vector3 q)
			{
				Vector3 d = q - ShipGraph.DishCentre;
				float h = Vector3.Dot(d, axis);
				return new Vector2(h, (d - h * axis).magnitude);
			}

			List<Vector2> graph = new List<Vector2>();
			foreach (Vector3 q in m.Positions)
			{
				Vector2 hr = InDish(q);
				if (Mathf.Abs(hr.x) < 0.35f && hr.y > 0.25f && hr.y < 2.7f)
				{
					graph.Add(hr);
				}
			}

			// Every 32-point ring of the model's bowl sits on the graph's bowl: same height along the tilted axis
			// (within 4 mm), same radius (within 2 cm)
			MeshFilter Part(string name) => Array.Find(model.GetComponentsInChildren<MeshFilter>(true), x => x.name == name);
			MeshFilter bowl = Part("Circle");
			Dictionary<int, List<Vector2>> rings = new Dictionary<int, List<Vector2>>();
			foreach (Vector3 v in bowl.sharedMesh.vertices)
			{
				Vector2 hr = InDish(bowl.transform.TransformPoint(v));
				int key = Mathf.RoundToInt(hr.x * 200);
				if (!rings.TryGetValue(key, out List<Vector2> list))
				{
					rings[key] = list = new List<Vector2>();
				}
				list.Add(hr);
			}

			int compared = 0;
			foreach (List<Vector2> ring in rings.Values)
			{
				if (ring.Count != 32)
				{
					continue;
				}
				float h = 0f;
				float r = 0f;
				foreach (Vector2 hr in ring) { h += hr.x / 32; r += hr.y / 32; }
				Assert.Less(Mathf.Abs(ring[0].y - ring[31].y), 0.005f, "the model's ring is round about the tilted axis");
				float best = float.MaxValue;
				foreach (Vector2 g in graph)
				{
					if (Mathf.Abs(g.x - h) < 0.004f)
					{
						best = Mathf.Min(best, Mathf.Abs(g.y - r));
					}
				}
				Assert.Less(best, 0.02f, $"bowl ring at h {h:0.000}, r {r:0.000}");
				compared++;
			}

			Assert.AreEqual(16, compared, "all of the bowl's rings");

			// The feed's head and the arm's beam reach where the model's do (the feed within 3 cm, the beam's ends
			// within 5 cm)
			Bounds Of(MeshFilter mf)
			{
				Bounds b = new Bounds(mf.transform.TransformPoint(mf.sharedMesh.vertices[0]), Vector3.zero);
				foreach (Vector3 v in mf.sharedMesh.vertices)
				{
					b.Encapsulate(mf.transform.TransformPoint(v));
				}
				return b;
			}

			Bounds feed = Of(Part("Circle.001"));
			float top = float.MinValue;
			foreach (Vector3 q in m.Positions)
			{
				if (Mathf.Abs(q.x) < 0.4f && Mathf.Abs(q.z - feed.center.z) < 0.6f)
				{
					top = Mathf.Max(top, q.y);
				}
			}
			Assert.AreEqual(feed.max.y, top, 0.03f, "the feed's head");
			Bounds arm = Of(Part("Cube.001"));
			float front = float.MinValue;
			float back = float.MaxValue;
			foreach (Vector3 q in m.Positions)
			{
				// The beam's own sides, 0.243 m either side of the middle (the hull's roof and the collar share its height)
				if (Mathf.Abs(Mathf.Abs(q.x) - 0.243f) > 0.002f || q.y < 9.2f || q.y > 9.5f)
				{
					continue;
				}
				front = Mathf.Max(front, q.z);
				back = Mathf.Min(back, q.z);
			}

			Assert.AreEqual(arm.max.z, front, 0.05f, "the beam's front end");
			Assert.AreEqual(arm.min.z, back, 0.05f, "the beam's back end");
		}

		[Test]
		public void ShipTanksHangUnderTheHullBetweenTheSkids()
		{
			GraphResult r = ShipEvaluate();
			MeshData m = r.Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			Bounds tank = new Bounds();
			int straps = 0;
			bool any = false;
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (colours[f] == ShipGraph.Straps && m.FaceCentre(f).y < 3.7f)
				{
					straps++; // the tanks' (the cat shelves' share the colour)
				}
				if (colours[f] != ShipGraph.Tanks)
				{
					continue;
				}
				for (int i = 0; i < m.FaceSize[f]; i++)
				{
					Vector3 q = m.Positions[m.Corner(f, i)];
					if (!any) { tank = new Bounds(q, Vector3.zero); any = true; }
					else
					{
						tank.Encapsulate(q);
					}
				}
			}

			Assert.IsTrue(any, "orange tank faces");
			Assert.AreEqual(2 * 2 * 4 * 32, straps, "two straps on each tank, each a closed band of 4 sides x 32");
			// Lague's tank, 3.24 m long, 0.66 m in radius; two side by side, 0.95 m either side of the middle
			Assert.AreEqual(3.24f, tank.size.z, 0.01f);
			Assert.AreEqual(0.95f + 0.664f, tank.max.x, 0.01f);
			Assert.AreEqual(-(0.95f + 0.664f), tank.min.x, 0.01f);
			// Hung against the hull's flat bottom (the straps touch it), clear of the skid struts (from x 2.87) and
			// between the front skids (from z 2.65) and the rear ones (to z -2.0)
			Assert.LessOrEqual(tank.max.y, ShipGraph.Clearance - 0.04f + 1e-3f, "the tank itself stays under the straps");
			Assert.Greater(tank.min.y, 2f, "well off the ground");
			Assert.Less(tank.max.x, 2.8f);
			Assert.Greater(tank.min.z, -2f);
			Assert.Less(tank.max.z, 2.65f);
			Assert.Less(tank.max.z, 1.6f, "and short of the belly");

			// The hexagonal housing on the tail is gone: nothing stands above the hull's roof (9.4 m) aft of the dish
			// but the two upper engines
			Vector3 engine = ShipGraph.PodCentres[1];
			foreach (Vector3 q in m.Positions)
			{
				if (q.z > -4f || q.z < -8.5f)
				{
					continue;
				}
				bool inEngine = new Vector2(Mathf.Abs(q.x) - engine.x, q.y - engine.y).magnitude < ShipGraph.PodRadius + 0.01f;
				if (!inEngine)
				{
					Assert.Less(q.y, 9.5f, $"something above the tail at {q}"); // the rear hull band's top is 9.48 (the housing reached 10.4)
				}
			}
		}

		[Test]
		public void ShipHasFourRcsClustersWhereTheSkidsMeetTheHull()
		{
			MeshData m = ShipEvaluate().Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			// The clusters' blocks (cube and flange), by quarter of the ship
			Dictionary<int, Bounds> blocks = new Dictionary<int, Bounds>();
			int discs = 0;
			bool nozzleNearMiddle = false;
			float discRadius = 0.31f * ShipGraph.RcsScale;
			float discArea = 16 / 2f * Mathf.Sin(2 * Mathf.PI / 16) * discRadius * discRadius;   // 16-sided at this size
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (colours[f] == ShipGraph.Black && Mathf.Abs(m.FaceArea(f) - discArea) < 0.002f)
				{
					discs++;
				}
				if (colours[f] == ShipGraph.Thruster && Mathf.Abs(m.FaceCentre(f).z) < 2f)
				{
					nozzleNearMiddle = true;
				}
				if (colours[f] != ShipGraph.ThrusterHolder)
				{
					continue;
				}
				Vector3 c = m.FaceCentre(f);
				int key = (c.x > 0 ? 1 : 0) + (c.z > 0 ? 2 : 0);
				for (int i = 0; i < m.FaceSize[f]; i++)
				{
					Vector3 q = m.Positions[m.Corner(f, i)];
					if (blocks.TryGetValue(key, out Bounds b)) { b.Encapsulate(q); blocks[key] = b; }
					else
					{
						blocks[key] = new Bounds(q, Vector3.zero);
					}
				}
			}

			// The rear clusters, nozzles included, stay clear of all four engines (each pod's box: 0.55 m round its
			// axis, from its tail cone to its nose)
			Bounds rcs = new Bounds();
			bool anyRcs = false;
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				// The rear clusters only: more than 2.9 m out (the engines' nozzles and the cabin's black pedestals are inboard)
				if (c.z > -2.5f || Mathf.Abs(c.x) < 2.9f)
				{
					continue;
				}
				if (colours[f] != ShipGraph.Thruster && colours[f] != ShipGraph.ThrusterHolder && colours[f] != ShipGraph.Black)
				{
					continue;
				}
				for (int i = 0; i < m.FaceSize[f]; i++)
				{
					Vector3 q = m.Positions[m.Corner(f, i)];
					q.x = Mathf.Abs(q.x);
					if (anyRcs)
					{
						rcs.Encapsulate(q);
					}
					else { rcs = new Bounds(q, Vector3.zero); anyRcs = true; }
				}
			}

			Assert.IsTrue(anyRcs);
			// Each engine sits 2 cm into the hull: the lower one against its flat bottom (the clearance), under it
			// (not beyond its 2.35 m half width); the upper one on the roof's slope (8.84 m up at x 1.6)
			Vector3 lower = ShipGraph.PodCentres[0];
			Vector3 upper = ShipGraph.PodCentres[1];
			Assert.AreEqual(ShipGraph.Clearance + 0.02f, lower.y + ShipGraph.PodRadius, 1e-4f);
			Assert.Less(lower.x, 2.35f, "under the flat bottom");
			Assert.AreEqual(8.844f - 0.02f, upper.y - ShipGraph.PodRadius, 1e-4f);
			foreach (Vector3 centre in ShipGraph.PodCentres)
			{
				Bounds pod = new Bounds(centre + new Vector3(0, 0, 0.3f), new Vector3(2 * ShipGraph.PodRadius, 2 * ShipGraph.PodRadius, 3.9f));
				Assert.IsFalse(pod.Intersects(rcs), $"the engine at {centre} clear of the rear RCS cluster");
			}

			Assert.AreEqual(4, blocks.Count, "a cluster at each corner, one per skid");
			Assert.AreEqual(4 * 5, discs, "five nozzles on each, each with its black disc");
			Assert.IsFalse(nozzleNearMiddle, "Lague's mid-ship pair are gone");
			foreach (KeyValuePair<int, Bounds> kv in blocks)
			{
				int side = (kv.Key & 1) == 1 ? 1 : -1;
				float skidZ = (kv.Key & 2) == 2 ? 5.85f : -5.05f;
				Bounds b = kv.Value;
				// At 60% of Lague's: the cube 0.96 m, the flange 1.43 m across its flats and 0.18 m deep, on the hull at x 3.0
				float k = ShipGraph.RcsScale;
				Assert.AreEqual(ShipGraph.RcsX * side, b.center.x + side * 0.15f * k, 0.02f, "cluster " + kv.Key + ": cube centred RcsX out, the flange inboard of it");
				Assert.AreEqual(2.38f * k, b.size.z, 0.02f, "flange across its flats");
				Assert.AreEqual(3.0f, Mathf.Abs(side > 0 ? b.min.x : b.max.x), 0.01f, "the flange against the hull");
				// Standing on its skid's struts: both strut tops (2.87 m out, 0.55 m above the clearance) touch it
				foreach (float dz in new[] { 0.22f, -0.75f })
				{
					Vector3 top = new Vector3(2.87f * side, ShipGraph.Clearance + 0.55f, skidZ + dz);
					Assert.Less(Mathf.Sqrt(b.SqrDistance(top)), 0.2f, $"cluster {kv.Key} meets the strut at {top}");
				}
			}
		}

		[Test]
		public void ShipJointStrapClosesTheGapBetweenCollarAndHull()
		{
			MeshData m = ShipEvaluate().Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			// The strap's outer skin: dark faces round the joint, facing away from the nose's axis
			float inner = float.MaxValue;
			float zMin = float.MaxValue;
			float zMax = float.MinValue;
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				if (colours[f] != ShipGraph.Dark || c.z < 4.6f || c.z > 5.6f)
				{
					continue;
				}
				Vector3 radial = new Vector3(c.x, c.y - ShipGraph.NoseAxisY, 0);
				if (radial.magnitude < 3.4f || Vector3.Dot(m.FaceNormal(f), radial.normalized) < 0.9f)
				{
					continue;
				}
				inner = Mathf.Min(inner, radial.magnitude);
				for (int i = 0; i < m.FaceSize[f]; i++)
				{
					float z = m.Positions[m.Corner(f, i)].z;
					zMin = Mathf.Min(zMin, z);
					zMax = Mathf.Max(zMax, z);
				}
			}

			Assert.Less(inner, float.MaxValue, "the strap's outer skin");
			// Every corner of the hull's section, and the collar's back edge, lies inside the strap's skin: no gap
			string[] corners = ShipGraph.HullSection.Split(';');
			foreach (string corner in corners)
			{
				string[] xy = corner.Split(',');
				float r = new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture),
					float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture) + ShipGraph.SectionCentre - ShipGraph.NoseAxisY).magnitude;
				Assert.Less(r, inner, $"hull corner {corner.Trim()} inside the strap");
			}

			Assert.Less(3.453f * 1.022f, inner + 0.01f, "the collar's back edge inside the strap");
			// And it spans the joint (the hull starts and the collar ends at z 5.43)
			Assert.Less(zMin, 5.43f);
			Assert.Greater(zMax, 5.43f);
		}

		/// The iris blades' faces (dark or black, within the ring's depth, facing along the ship) projected onto the
		/// door's plane, about the door's centre
		private static List<Vector2[]> ShipBladeTriangles(MeshData m, float doorHeight)
		{
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			List<Vector2[]> tris = new List<Vector2[]>();
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				// Within 2 m of the door's centre (the lower engines' nozzles sit at this depth further out)
				if (c.z > -ShipGraph.DoorY + 0.001f || c.z < -ShipGraph.DoorY - 0.4f || new Vector2(c.x, c.y - doorHeight).magnitude > 2f)
				{
					continue;
				}
				if (colours[f] != ShipGraph.Dark && colours[f] != ShipGraph.Black)
				{
					continue;
				}
				if (Mathf.Abs(m.FaceNormal(f).z) < 0.99f)
				{
					continue;
				}
				Vector2 P(int i) { Vector3 q = m.Positions[m.Corner(f, i)]; return new Vector2(q.x, q.y - doorHeight); }
				for (int i = 1; i + 1 < m.FaceSize[f]; i++)
				{
					tris.Add(new[] { P(0), P(i), P(i + 1) });
				}
			}

			return tris;
		}

		private static bool ShipInTriangle(Vector2 p, Vector2[] t)
		{
			float S(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
			float d1 = S(t[0], t[1], p);
			float d2 = S(t[1], t[2], p);
			float d3 = S(t[2], t[0], p);
			return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
		}

		[Test]
		public void ShipIrisBladesMatchTheModelsCoverTheDoorAndOpen()
		{
			// (the door at the model's size; the standard door is the same iris scaled: ShipDoorwayLetsTheAstronautThrough)
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			MeshData m = ShipEvaluate(ShipModelDoor).Geometry.Mesh;
			float doorHeight = ShipGraph.FloorZ + ShipGraph.Aperture;
			// Each model blade (at its pivot's depth) has the graph's blade over it: the same bounds within 3 cm
			for (int i = 0; i < 12; i++)
			{
				MeshFilter mf = Array.Find(model.GetComponentsInChildren<MeshFilter>(true), x => x.name == "IrisBlade_D_" + i);
				Bounds real = new Bounds(mf.transform.TransformPoint(mf.sharedMesh.vertices[0]), Vector3.zero);
				foreach (Vector3 v in mf.sharedMesh.vertices)
				{
					real.Encapsulate(mf.transform.TransformPoint(v));
				}
				Bounds built = new Bounds();
				bool any = false;
				foreach (Vector3 q in m.Positions)
				{
					if (q.z > real.max.z + 0.002f || q.z < real.min.z - 0.002f || new Vector2(q.x, q.y - doorHeight).magnitude > 2f)
					{
						continue;
					}
					if (!any) { built = new Bounds(q, Vector3.zero); any = true; }
					else
					{
						built.Encapsulate(q);
					}
				}

				Assert.IsTrue(any, "blade " + i);
				for (int axis = 0; axis < 2; axis++)
				{
					Assert.AreEqual(real.min[axis], built.min[axis], 0.03f, $"blade {i} min {"xy"[axis]}");
					Assert.AreEqual(real.max[axis], built.max[axis], 0.03f, $"blade {i} max {"xy"[axis]}");
				}
			}

			// Shut, the blades cover the whole opening (every point within 1.25 m of the centre)
			List<Vector2[]> shut = ShipBladeTriangles(m, doorHeight);
			for (float x = -1.25f; x <= 1.25f; x += 0.1f)
			{
				for (float y = -1.25f; y <= 1.25f; y += 0.1f)
			{
				Vector2 p = new Vector2(x, y);
				if (p.magnitude > 1.25f)
				{
					continue;
				}
				Assert.IsTrue(shut.Exists(t => ShipInTriangle(p, t)), $"the shut iris covers {p}");
			}
			}

			// Open, they swing clear of the opening: nothing within a metre of the centre
			List<Vector2[]> open = ShipBladeTriangles(ShipEvaluate(new Dictionary<string, object>(ShipModelDoor) { ["Iris Open"] = 1f }).Geometry.Mesh, doorHeight);
			for (int a = 0; a < 360; a += 10)
			{
				for (float r = 0f; r <= 1f; r += 0.1f)
			{
				Vector2 p = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * r;
				Assert.IsFalse(open.Exists(t => ShipInTriangle(p, t)), $"the open iris clears {p}");
			}
			}
		}

		[Test]
		public void ShipLadderReachesTheGroundOrStows()
		{
			float Foot(float down)
			{
				MeshData m = ShipEvaluate(new Dictionary<string, object> { ["Ladder Down"] = down }).Geometry.Mesh;
				float low = float.MaxValue;
				foreach (Vector3 q in m.Positions)
				{
					// (the ladder is a person's width in the half-size ship: its foot bar 0.62 either side in the model's numbers)
					if (Mathf.Abs(q.x) < 0.7f && Mathf.Abs(q.z - ShipGraph.LadderTopZ) < 0.12f && q.y < ShipGraph.LadderTopY)
					{
						low = Mathf.Min(low, q.y);
					}
				}
				return low;
			}

			// Down: its foot bar stops about 0.4 m off the ground (the game's foot clearance); up: one section long
			Assert.AreEqual(0.36f, Foot(1), 0.03f);
			Assert.AreEqual(ShipGraph.LadderTopY - ShipGraph.LadderSection - 0.04f, Foot(0), 0.03f);
		}

		[Test]
		public void ShipConsoleFitsInsideTheWindscreenAndFacesTheSeat()
		{
			MeshData m = ShipEvaluate().Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			// The window's inner skin: its radius from the nose's axis at each z (the profile, linearly between points)
			List<Vector2> profile = new List<Vector2>();
			foreach (string point in ShipGraph.WindowInner.Split(';'))
			{
				string[] v = point.Split(',');
				profile.Add(new Vector2(float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture)));
			}

			float GlassRadius(float z)
			{
				if (z <= profile[0].x)
				{
					return 99;
				}
				for (int i = 0; i + 1 < profile.Count; i++)
				{
					if (z < profile[i].x || z > profile[i + 1].x)
					{
						continue;
					}
					return Mathf.Lerp(profile[i].y, profile[i + 1].y, (z - profile[i].x) / Mathf.Max(1e-5f, profile[i + 1].x - profile[i].x));
				}

				return 0;
			}

			int consoleFaces = 0;
			float slopeArea = 0f;
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (colours[f] != ShipGraph.Terminal)
				{
					continue;
				}
				Vector3 c = m.FaceCentre(f);
				if (c.z < 7.5f)
				{
					continue; // the front console, not the stations'
				}
				consoleFaces++;
				for (int i = 0; i < m.FaceSize[f]; i++)
				{
					Vector3 q = m.Positions[m.Corner(f, i)];
					float r = new Vector2(q.x, q.y - ShipGraph.NoseAxisY).magnitude;
					Assert.Less(r, GlassRadius(q.z) - 0.01f, $"console point {q} inside the glass");
				}

				// The face towards the seat leans back to face the pilot's eyes (up and aft)
				Vector3 n = m.FaceNormal(f);
				if (n.y > 0.75f && n.z < -0.45f)
				{
					slopeArea += m.FaceArea(f); // the original's face: 33.7 degrees from level, towards the seat
				}
			}

			Assert.Greater(consoleFaces, 5);
			Assert.Greater(slopeArea, 2.5f, "a sloped face across most of the console's width");
		}

		[Test]
		public void ShipFloorIsEvenAndMeetsTheWallsAllTheWay()
		{
			MeshData m = ShipEvaluate().Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			// The floor's top faces, projected onto the floor (x, z)
			List<Vector2[]> tops = new List<Vector2[]>();
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (colours[f] != ShipGraph.Floor || m.FaceNormal(f).y < 0.99f)
				{
					continue;
				}
				Assert.AreEqual(ShipGraph.FloorTop, m.FaceCentre(f).y, 1e-3f, "one level floor");
				Vector2 P(int i) { Vector3 q = m.Positions[m.Corner(f, i)]; return new Vector2(q.x, q.z); }
				for (int i = 1; i + 1 < m.FaceSize[f]; i++)
				{
					tops.Add(new[] { P(0), P(i), P(i + 1) });
				}
			}

			// The width of the inside at floor height: the hull's inner section aft of the nose, the nose's inside
			// (the collar's and window's inner skins, 3 cm in) forward of it
			float dy = ShipGraph.NoseAxisY - ShipGraph.FloorTop;
			float NoseHalfWidth(float z, float radiusFactor = 1)
			{
				string[] points = ShipGraph.CabinNoseProfile.Split(';');
				for (int i = 1; i + 1 < points.Length; i++)
				{
					float V(string p, int k) => float.Parse(p.Split(',')[k], System.Globalization.CultureInfo.InvariantCulture);
					float z0 = V(points[i], 2), z1 = V(points[i + 1], 2);
					if (z < z0 || z > z1 || z1 <= z0)
					{
						continue;
					}
					float r = Mathf.Lerp(V(points[i], 0), V(points[i + 1], 0), (z - z0) / (z1 - z0)) * radiusFactor;
					return r > dy ? Mathf.Sqrt(r * r - dy * dy) : 0;
				}

				return 0;
			}

			// Wall to wall: points 6 cm in from the walls, all along the cabin and into the nose, are on the floor
			int covered = 0;
			for (float z = -6.2f; z < 8.6f; z += 0.25f)
			{
				// (the nose's solid has 16 flat sides, each up to 2% inside the round profile)
				float half = z < ShipGraph.NoseFloorStart ? 2.2f : NoseHalfWidth(z, Mathf.Cos(Mathf.PI / 16)) - 0.06f;
				if (half < 0.3f)
				{
					continue;
				}
				foreach (float x in new[] { -half, 0, half })
				{
					Vector2 p = new Vector2(x, z);
					Assert.IsTrue(tops.Exists(t => ShipInTriangle(p, t)), $"floor under {p}");
					covered++;
				}
			}

			Assert.Greater(covered, 150);
			// And none of it pokes out through the nose's walls
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (colours[f] != ShipGraph.Floor)
				{
					continue;
				}
				for (int i = 0; i < m.FaceSize[f]; i++)
				{
					Vector3 q = m.Positions[m.Corner(f, i)];
					if (q.z > ShipGraph.NoseFloorStart + 0.2f)
					{
						Assert.LessOrEqual(Mathf.Abs(q.x), NoseHalfWidth(q.z) + 0.02f, $"floor point {q} inside the nose");
					}
				}
			}
		}

		[Test]
		public void ShipBellyAndHeadlightMatchTheModels()
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			MeshData m = ShipEvaluate().Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			Bounds Model(string name)
			{
				MeshFilter mf = Array.Find(model.GetComponentsInChildren<MeshFilter>(true), x => x.name == name);
				Bounds b = new Bounds(mf.transform.TransformPoint(mf.sharedMesh.vertices[0]), Vector3.zero);
				foreach (Vector3 v in mf.sharedMesh.vertices)
				{
					b.Encapsulate(mf.transform.TransformPoint(v));
				}
				return b;
			}

			Bounds Graph(Func<Color, Vector3, bool> which)
			{
				bool any = false;
				Bounds b = new Bounds();
				// Point by point: a face of another part can reach into the region from outside it
				for (int f = 0; f < m.FaceCount; f++)
				{
					for (int i = 0; i < m.FaceSize[f]; i++)
					{
						Vector3 q = m.Positions[m.Corner(f, i)];
						if (!which(colours[f], q))
						{
							continue;
						}
						if (!any) { b = new Bounds(q, Vector3.zero); any = true; }
						else
						{
							b.Encapsulate(q);
						}
					}
				}

				Assert.IsTrue(any);
				return b;
			}

			void Same(Bounds real, Bounds built, float tolerance, string what)
			{
				for (int axis = 0; axis < 3; axis++)
				{
					Assert.AreEqual(real.min[axis], built.min[axis], tolerance, $"{what} min {"xyz"[axis]}");
					Assert.AreEqual(real.max[axis], built.max[axis], tolerance, $"{what} max {"xyz"[axis]}");
				}
			}

			Same(Model("Belly"), Graph((c, p) => c == ShipGraph.Dark && p.z > 1.55f && p.z < 4.745f && p.y < 3.95f && Mathf.Abs(p.x) < 2.7f && p.y > 2.4f), 0.03f, "belly");
			Same(Model("Cube"), Graph((c, _) => c == ShipGraph.HeadlightCase), 0.03f, "headlight case");
			Same(Model("Circle.002"), Graph((c, _) => c == ShipGraph.HeadlightRim || c == ShipGraph.HeadlightLens), 0.03f, "headlight rim and lens");
			// The belly's underside slopes up at its back: 3.0 m up at z 1.65, 2.5 m from z 3.3 forward
			Bounds aft = Graph((c, p) => c == ShipGraph.Dark && p.z > 1.55f && p.z < 1.7f && Mathf.Abs(p.x) < 2.7f && p.y > 2.4f && p.y < 3.95f);
			Assert.AreEqual(3.009f, aft.min.y, 0.03f);
		}

		[Test]
		public void ShipCeilingLightsMatchTheModels()
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			GraphResult r = ShipEvaluate();
			MeshData m = r.Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			Bounds Model(string name)
			{
				MeshFilter mf = Array.Find(model.GetComponentsInChildren<MeshFilter>(true), x => x.name == name);
				Bounds b = new Bounds(mf.transform.TransformPoint(mf.sharedMesh.vertices[0]), Vector3.zero);
				foreach (Vector3 v in mf.sharedMesh.vertices)
				{
					b.Encapsulate(mf.transform.TransformPoint(v));
				}
				return b;
			}

			Bounds Of(Func<Color, Vector3, bool> which)
			{
				bool any = false;
				Bounds b = new Bounds();
				for (int f = 0; f < m.FaceCount; f++)
				{
					for (int i = 0; i < m.FaceSize[f]; i++)
				{
					Vector3 q = m.Positions[m.Corner(f, i)];
					if (!which(colours[f], q))
					{
						continue;
					}
					if (!any) { b = new Bounds(q, Vector3.zero); any = true; }
					else
					{
						b.Encapsulate(q);
					}
				}
				}

				Assert.IsTrue(any);
				return b;
			}

			// The panels span the model's light strip (within 5 cm), and every run has a real lamp under it
			Bounds strip = Model("Hull.003");
			Bounds panels = Of((c, _) => c == ShipGraph.CeilingPanel);
			for (int axis = 0; axis < 3; axis++)
			{
				Assert.AreEqual(strip.min[axis], panels.min[axis], 0.05f, "ceiling panels min " + "xyz"[axis]);
				Assert.AreEqual(strip.max[axis], panels.max[axis], 0.05f, "ceiling panels max " + "xyz"[axis]);
			}

			List<PointLightData> lamps = GeometryOutput.From(r).Lights.FindAll(l => l.Position.y > 8f && l.Position.y < 9f);
			Assert.AreEqual(ShipGraph.CeilingRuns.Length, lamps.Count, "a real lamp under each run of panels");
		}

		[Test]
		public void ShipInteriorPiecesAreWhereTheModelsAre()
		{
			MeshData m = ShipEvaluate().Geometry.Mesh;
			// Every piece of the model's cat shelves, ducts and hangers has graph geometry filling the same box (within 3
			// cm): the graph's points inside the piece's box, grown 2 cm, span it. The shelves where they were lifted to
			// (ShipBedLift); the lockers became cubbyholes (ShipCubbyholesAndShelvesFitTheHalfSizeCabin)
			int checkedPieces = 0;
			foreach (string part in new[] { "CatShelf_P", "CatShelf_S", "Overhead" })
			{
				foreach (ModelPieces.Piece piece in ModelPieces.Split(ShipModelPath, part))
				{
					// The ribs are swept round the inner skin rather than copied plate by plate (checked below)
					if (part == "Overhead" && piece.Bounds.size.z > 0.1f && piece.Bounds.size.z < 0.2f)
					{
						continue;
					}
					Bounds want = piece.Bounds;
					if (part.StartsWith("CatShelf"))
					{
						want.center = ShipBedLift(want.center);
					}
					Bounds grown = want;
					grown.Expand(0.04f);
					bool any = false;
					Bounds built = new Bounds();
					foreach (Vector3 q in m.Positions)
					{
						if (!grown.Contains(q))
						{
							continue;
						}
						if (!any) { built = new Bounds(q, Vector3.zero); any = true; }
						else
						{
							built.Encapsulate(q);
						}
					}

					Assert.IsTrue(any, $"{part} piece at {want.center} ({piece.Material})");
					for (int axis = 0; axis < 3; axis++)
					{
						Assert.AreEqual(want.min[axis], built.min[axis], 0.03f, $"{part} piece at {want.center} min {"xyz"[axis]}");
						Assert.AreEqual(want.max[axis], built.max[axis], 0.03f, $"{part} piece at {want.center} max {"xyz"[axis]}");
					}

					checkedPieces++;
				}
			}

			// Starboard shelf 38, port shelf 63, overhead 8 (its 18 rib plates aside); not the model's starboard fittings
			// (Cube.012), the old ramp button's panel, taken out (Majeric, 2026-10-04)
			Assert.AreEqual(109, checkedPieces);
			// The ribs: dark frames at each of the model's rib positions, reaching right round the cabin
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			foreach (float z in ShipGraph.RibZ)
			{
				Bounds rib = new Bounds();
				bool any = false;
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (colours[f] != ShipGraph.Dark)
					{
						continue;
					}
					for (int i = 0; i < m.FaceSize[f]; i++)
					{
						Vector3 q = m.Positions[m.Corner(f, i)];
						if (Mathf.Abs(q.z - z) > 0.08f || Mathf.Abs(q.x) > 3.4f)
						{
							continue;
						}
						if (!any) { rib = new Bounds(q, Vector3.zero); any = true; }
						else
						{
							rib.Encapsulate(q);
						}
					}
				}

				Assert.IsTrue(any, "rib at " + z);
				Assert.Greater(rib.size.x, 5.5f, "the rib reaches both walls");
				// but stops at the floor, as the original's do: nothing of it across the aisle
				for (int f = 0; f < m.FaceCount; f++)
				{
					Vector3 c = m.FaceCentre(f);
					if (colours[f] == ShipGraph.Dark && Mathf.Abs(c.z - z) < 0.08f && Mathf.Abs(c.x) < 2f && c.y > ShipGraph.FloorTop + 0.02f && c.y < ShipGraph.FloorTop + 0.5f)
					{
						Assert.Fail($"rib at {z} crosses the floor at {c:F2}");
					}
				}
				Assert.Greater(rib.max.y, 8.9f, "and over the ceiling");
			}
		}

		[Test]
		public void ShipHullBandsAreWhereTheModelsAre()
		{
			MeshData m = ShipEvaluate().Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			Bounds? Built(Bounds within, Color colour)
			{
				within.Expand(0.04f);
				Bounds? b = null;
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (colours[f] != colour)
					{
						continue;
					}
					for (int i = 0; i < m.FaceSize[f]; i++)
					{
						Vector3 q = m.Positions[m.Corner(f, i)];
						if (!within.Contains(q))
						{
							continue;
						}
						if (b == null)
						{
							b = new Bounds(q, Vector3.zero);
						}
						else { Bounds g = b.Value; g.Encapsulate(q); b = g; }
					}
				}

				return b;
			}

			// The three bands round the hull: each piece of the model's Hull.002 and Hull.004 has a band filling it
			int bands = 0;
			foreach (string part in new[] { "Hull.002", "Hull.004" })
			{
				foreach (ModelPieces.Piece piece in ModelPieces.Split(ShipModelPath, part))
			{
				Bounds? built = Built(piece.Bounds, ShipGraph.HullSupport);
				Assert.IsTrue(built.HasValue, $"a band at z {piece.Bounds.center.z:0.00}");
				for (int axis = 0; axis < 3; axis++)
				{
					Assert.AreEqual(piece.Bounds.min[axis], built.Value.min[axis], 0.05f, $"band at z {piece.Bounds.center.z:0.00} min {"xyz"[axis]}");
					Assert.AreEqual(piece.Bounds.max[axis], built.Value.max[axis], 0.05f, $"band at z {piece.Bounds.center.z:0.00} max {"xyz"[axis]}");
				}

				bands++;
			}
			}

			Assert.AreEqual(3, bands);
		}

		/// The anchors of the ship in metres, by name
		private static Dictionary<string, Vector3> ShipAnchorsInMetres(GraphResult result) => GeometryOutput.From(result).Anchors.ToDictionary(x => x.Name, x => (Vector3)x.Matrix.GetColumn(3));

		[Test]
		public void ShipStationsFitTheSeatedCrew()
		{
			// The compact stations in the half-size cabin (2026-10-06), in metres from each station's seated eye (its
			// Seat_*_Point, 1.17 m over the floor): the screen just below the eye, 0.5 to 1 m away and turned to face it;
			// knee room under the desk; the desk 0.2 to 0.4 m over the cushion; knobs in reach; the whole station inside
			// the cabin's walls; and the chair's back clear of the aisle's middle, for an astronaut 0.3 m round
			GraphResult result = ShipEvaluate(inMetres: true);
			MeshData m = result.Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			Dictionary<string, Vector3> anchors = ShipAnchorsInMetres(result);
			float floor = ShipGraph.FloorTopMetres;
			float cushionTop = floor + ShipGraph.CushionOverFloor;
			foreach (string name in new[] { "Telescope", "Comms", "Engineering" })
			{
				Vector3 eye = anchors["Seat_" + name + "_Point"];
				Assert.AreEqual(floor + 1.17f, eye.y, 0.01f, name + ": the seated eye's height");
				float side = Mathf.Sign(eye.x);
				float screenArea = 0f;
				Vector3 screenCentre = Vector3.zero;
				Vector3 screenNormal = Vector3.zero;
				float deskTop = float.MinValue;
				float deskFront = float.MaxValue;
				float knob = float.MaxValue;
				// Knees: from the cushion's front edge (under the desk) to 0.12 m past it, up to just under the desk; the hull's
				// frames at the wall are further out
				float cushionFront = Mathf.Abs(eye.x) + 0.3f;
				Bounds knees = new Bounds(new Vector3(side * (cushionFront + 0.08f), (floor + 0.1f + floor + 0.58f) / 2, eye.z), new Vector3(0.12f, 0.48f, 0.5f));
				for (int f = 0; f < m.FaceCount; f++)
				{
					Vector3 c = m.FaceCentre(f);
					Vector3 n = m.FaceNormal(f);
					if (Mathf.Abs(c.z - eye.z) > 0.55f || c.x * side < Mathf.Abs(eye.x) + 0.2f || c.y < floor + 0.01f || c.y > floor + 1.45f)
					{
						continue;
					}
					if (colours[f] == ShipGraph.Screen && Vector3.Dot(n, eye - c) > 0)
					{
						float area = m.FaceArea(f);
						screenArea += area;
						screenCentre += c * area;
						screenNormal += n * area;
					}

					if (colours[f] == ShipGraph.Terminal && n.y > 0.99f)
					{
						deskTop = Mathf.Max(deskTop, c.y);
						for (int i = 0; i < m.FaceSize[f]; i++)
						{
							deskFront = Mathf.Min(deskFront, m.Positions[m.Corner(f, i)].x * side);
						}
					}

					if ((colours[f] == ShipGraph.White || colours[f] == ShipGraph.Black) && c.y < cushionTop + 0.4f)
					{
						knob = Mathf.Min(knob, (c - eye).magnitude);
					}
					// (a corner or the middle of a face in it: the hull's big wall faces' boxes reach in, though they don't)
					// (the hull's frames, in the support grey, slant through at the wall)
					bool inKnees = colours[f] != ShipGraph.HullSupport && knees.Contains(c);
					for (int i = 0; i < m.FaceSize[f] && colours[f] != ShipGraph.HullSupport; i++)
					{
						inKnees |= knees.Contains(m.Positions[m.Corner(f, i)]);
					}
					Assert.IsFalse(inKnees, $"{name}: something at {c:F2} in the knee room");
					// Inside the wall (the hull's inner skin at that height, 1 cm slack; the pedestals' feet go into the floor):
					// the desk, cabinet, screen and chair (the hull's own frames are about here too)
					bool own = colours[f] == ShipGraph.Terminal || colours[f] == ShipGraph.Screen || colours[f] == ShipGraph.Seat;
					for (int i = 0; i < m.FaceSize[f] && own; i++)
					{
						Vector3 q = m.Positions[m.Corner(f, i)];
						if (q.y < floor)
						{
							continue;
						}
						Assert.LessOrEqual(Mathf.Abs(q.x), ShipGraph.WallAt(q.y - floor) + 0.01f, $"{name}: {q:F2} is through the wall");
					}
				}

				Assert.Greater(screenArea, 0.15f, name + ": a screen");
				screenCentre /= screenArea;
				Vector3 toEye = eye - screenCentre;
				Assert.That(toEye.magnitude, Is.InRange(0.5f, 1f), $"{name}: the screen's distance from the eye");
				Assert.That(screenCentre.y - eye.y, Is.InRange(-0.3f, 0.05f), $"{name}: the screen just below the eye");
				Assert.Less(Vector3.Angle(screenNormal, toEye), 20f, $"{name}: the screen faces the eye");
				Assert.That(deskTop - cushionTop, Is.InRange(0.2f, 0.4f), $"{name}: the desk over the seat");
				Assert.Less(deskFront - Mathf.Abs(eye.x), 0.5f, $"{name}: the desk's front edge within reach");
				Assert.Less(knob, 0.8f, $"{name}: knobs within reach");
				Bounds chair = new Bounds();
				bool anyChair = false;
				for (int f = 0; f < m.FaceCount; f++)
				{
					Vector3 c = m.FaceCentre(f);
					if (colours[f] != ShipGraph.Seat || Mathf.Abs(c.z - eye.z) > 0.6f || c.x * side < 0)
					{
						continue;
					}
					if (!anyChair) { chair = new Bounds(c, Vector3.zero); anyChair = true; }
					else
					{
						chair.Encapsulate(c);
					}
				}
				Assert.IsTrue(anyChair, name + ": a chair");
				Assert.Greater(side > 0 ? chair.min.x : -chair.max.x, 0.3f, $"{name}: the chair's back clear of the aisle's middle");
			}
		}

		[Test]
		public void ShipCubbyholesAndShelvesFitTheHalfSizeCabin()
		{
			// The half-size cabin's wall things (2026-10-06), in metres: cubbyholes at chest height against the starboard
			// wall and inside it; the cat shelves over the astronaut's head (1.93 m); the extinguisher its own size, its
			// back to the wall where the model's was
			GraphResult result = ShipEvaluate(inMetres: true);
			MeshData m = result.Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			float floor = ShipGraph.FloorTopMetres;
			float k = ShipGraph.ShipScale;
			Bounds Find(Func<Color, Vector3, bool> which)
			{
				bool any = false;
				Bounds b = new Bounds();
				for (int f = 0; f < m.FaceCount; f++)
				{
					for (int i = 0; i < m.FaceSize[f]; i++)
					{
						Vector3 q = m.Positions[m.Corner(f, i)];
						if (!which(colours[f], q))
						{
							continue;
						}
						if (!any) { b = new Bounds(q, Vector3.zero); any = true; }
						else
						{
							b.Encapsulate(q);
						}
					}
				}
				Assert.IsTrue(any);
				return b;
			}

			Bounds cubbies = Find((c, q) => c == ShipGraph.Hull && q.x > 0.9f && q.z > -2.2f && q.z < -0.8f && q.y > floor + 0.7f && q.y < floor + 1.6f);
			Assert.AreEqual(1.2f, cubbies.size.z, 0.03f, "the cubbyholes' length");
			Assert.That(cubbies.min.y - floor, Is.InRange(0.8f, 0.9f), "at chest height");
			Assert.LessOrEqual(cubbies.max.x, ShipGraph.WallAt(cubbies.max.y - floor) + 0.01f, "inside the wall");
			Assert.GreaterOrEqual(cubbies.max.x, ShipGraph.WallAt(cubbies.center.y - floor) - 0.05f, "against the wall");
			// The shelves (their colliders: shelf, brackets and netting) over the screens and shoulders, at the wall
			GameObject parent = new GameObject("Ship colliders");
			try
			{
				GeometryOutput.From(result).Build(parent.transform, null);
				Physics.SyncTransforms();
				foreach (string name in new[] { "COL_CatShelf_P", "COL_CatShelf_S" })
				{
					Bounds shelf = parent.GetComponentsInChildren<Collider>().Single(c => c.name == name).bounds;
					Assert.Greater(shelf.min.y - floor, 1.4f, name + " over the screens");
					Assert.Greater(Mathf.Min(Mathf.Abs(shelf.min.x), Mathf.Abs(shelf.max.x)), 1f, name + " at the wall, clear of the aisle");
				}
			}
			finally { Object.DestroyImmediate(parent); }
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			MeshFilter mf = Array.Find(model.GetComponentsInChildren<MeshFilter>(true), x => x.name == "Fire extinguisher");
			Bounds real = new Bounds(mf.transform.TransformPoint(mf.sharedMesh.vertices[0]), Vector3.zero);
			foreach (Vector3 v in mf.sharedMesh.vertices)
			{
				real.Encapsulate(mf.transform.TransformPoint(v));
			}
			// Its own size, its back (+x) and foot where the model's are in the half-size ship
			Bounds want = new Bounds(new Vector3(real.max.x * k - real.size.x / 2, real.min.y * k + real.size.y / 2, real.center.z * k), real.size);
			Bounds grown = want;
			grown.Expand(0.06f);
			Bounds built = Find((_, q) => grown.Contains(q));
			for (int axis = 0; axis < 3; axis++)
			{
				Assert.AreEqual(want.min[axis], built.min[axis], 0.06f, $"extinguisher min {"xyz"[axis]}");
				Assert.AreEqual(want.max[axis], built.max[axis], 0.06f, $"extinguisher max {"xyz"[axis]}");
			}
		}

		[Test]
		public void ShipDoorwayLetsTheAstronautThrough()
		{
			// The standard door, in metres: a standing astronaut's capsule (0.3 m round, 1.93 m tall) on the threshold
			// fits through the doorway's colliders, the shut door's disc aside; and the iris's middle (its pivots', where
			// the game's door stands) is the opening's middle
			GraphResult result = ShipEvaluate(inMetres: true);
			Dictionary<string, Vector3> anchors = ShipAnchorsInMetres(result);
			Vector3 pivots = Enumerable.Range(0, 12).Aggregate(Vector3.zero, (a, i) => a + anchors["IrisPivot_D_" + i]) / 12;
			float doorCentre = (ShipGraph.FloorZ + ShipDoorRadius) * ShipGraph.ShipScale;
			Assert.AreEqual(doorCentre, pivots.y, 0.01f, "the iris's middle at the door's");
			GameObject parent = new GameObject("Ship colliders");
			try
			{
				GeometryOutput.From(result).Build(parent.transform, null);
				foreach (Collider c in parent.GetComponentsInChildren<Collider>())
				{
					c.enabled = c.name != "COL_Door" && !c.isTrigger;
				}
				Physics.SyncTransforms();
				float threshold = ShipGraph.ThreshZ * ShipGraph.ShipScale;
				for (float z = pivots.z - 0.4f; z <= pivots.z + 0.4f; z += 0.1f)
				{
					Vector3 foot = new Vector3(0, threshold + 0.02f + 0.3f, z), head = new Vector3(0, threshold + 1.93f - 0.3f, z);
					Assert.IsFalse(Physics.CheckCapsule(foot, head, 0.3f, ~0, QueryTriggerInteraction.Ignore), $"the astronaut fits through the doorway at z {z:F2}");
				}
			}
			finally { Object.DestroyImmediate(parent); }
		}

		[Test]
		public void ShipPilotHasControlsAtHand()
		{
			// The pilot's chair, a person's size in metres (it was the model's 1.38 m cushion nearly a metre up: Majeric,
			// "the captain's chair is a bit big"): a joystick (right) and throttle (left) on the armrests, whose tops are
			// 0.15 to 0.3 m over the cushion; the cushion at a chair's height and width, the whole chair under 0.9 m across
			// and 1.4 m high (a car seat's), and its back leaning back
			MeshData m = ShipEvaluate(inMetres: true).Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			Vector3 At(float x, float y, float z) => ShipGraph.PilotChairAt(new Vector3(x, y, z));
			float cushionTop = At(0, ShipGraph.PilotCushionTop, 0).y;
			float floor = ShipGraph.FloorTopMetres;
			Bounds Graph(Func<Color, Vector3, bool> which)
			{
				bool any = false;
				Bounds b = new Bounds();
				for (int f = 0; f < m.FaceCount; f++)
				{
					for (int i = 0; i < m.FaceSize[f]; i++)
					{
						Vector3 q = m.Positions[m.Corner(f, i)];
						if (!which(colours[f], q))
						{
							continue;
						}
						if (!any) { b = new Bounds(q, Vector3.zero); any = true; }
						else
						{
							b.Encapsulate(q);
						}
					}
				}
				Assert.IsTrue(any);
				return b;
			}
			Vector3 middle = At(ShipGraph.PilotSeatX, 0, ShipGraph.PilotCushionZ);
			Bounds seat = Graph((c, p) => c == ShipGraph.Seat && Mathf.Abs(p.z - middle.z) < 0.95f && Mathf.Abs(p.x - middle.x) < 0.8f && p.y > floor - 0.05f);
			Assert.Less(seat.size.x, 0.9f, "the pilot seat's width, armrests and all");
			Assert.Less(seat.max.y - floor, 1.4f, "the pilot seat's height, headrest and all");
			// (measured from the seat's own middle, inside its armrests)
			Bounds cushion = Graph((c, p) => c == ShipGraph.Seat && Mathf.Abs(p.z - middle.z) < 0.32f && Mathf.Abs(p.x - middle.x) < 0.3f && Mathf.Abs(p.y - cushionTop) < 0.02f);
			Assert.AreEqual(0.59f, cushion.size.x, 0.05f, "the cushion's top: 0.62 m wide less its softened edges");
			Assert.AreEqual(floor + ShipGraph.CushionOverFloor, cushion.max.y, 0.02f, "the cushion's top over the floor");
			// (behind the cushion, not as far as the stations' chairs)
			Bounds backTop = Graph((c, p) => c == ShipGraph.Seat && p.z < middle.z - 0.25f && p.z > middle.z - 0.8f && Mathf.Abs(p.x - middle.x) < 0.3f && p.y > cushionTop + 0.7f);
			Bounds backFoot = Graph((c, p) => c == ShipGraph.Seat && p.z < middle.z - 0.25f && p.z > middle.z - 0.8f && Mathf.Abs(p.x - middle.x) < 0.3f && p.y < cushionTop + 0.05f && p.y > cushionTop - 0.05f);
			Assert.Less(backTop.min.z, backFoot.min.z, "the back leans back");
			foreach (float side in new[] { -1f, 1f })
			{
				float x = At(ShipGraph.PilotSeatX + side * ShipGraph.PilotArmOffset, 0, 0).x;
				float zMin = At(0, 0, 6f).z, zMax = At(0, 0, 6.95f).z, yMax = At(0, 5.5f, 0).y;
				float armTop = float.MinValue;
				float control = float.MinValue;
				for (int f = 0; f < m.FaceCount; f++)
				{
					Vector3 c = m.FaceCentre(f);
					if (Mathf.Abs(c.x - x) > 0.08f || c.z < zMin || c.z > zMax || c.y > yMax)
					{
						continue;
					}
					if (colours[f] == ShipGraph.Black && c.y > cushionTop + 0.25f)
					{
						control = Mathf.Max(control, c.y);
					}
					else if (colours[f] != ShipGraph.Black && colours[f] != ShipGraph.Dark && m.FaceNormal(f).y > 0.99f && c.y > cushionTop)
					{
						armTop = Mathf.Max(armTop, c.y);
					}
				}

				Assert.That(armTop - cushionTop, Is.InRange(0.15f, 0.3f), $"armrest {side}");
				Assert.That(control - armTop, Is.InRange(0.1f, 0.4f), $"a grip over armrest {side}");
			}
		}

		[Test]
		public void ShipCockpitControlsExtinguisherAndSeamsAreWhereTheModelsAre()
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipModelPath);
			MeshData m = ShipEvaluate().Geometry.Mesh;
			// Each control on the pilot's console and the floor's seams: graph geometry filling the model's box for each
			// (within 6 cm: dials and balls are approximated). The extinguisher is a person's size:
			// ShipCubbyholesAndShelvesFitTheHalfSizeCabin
			List<string> parts = new List<string> { "Cube.002", "Cube.003", "Cube.004", "Cube.005", "Cube.006", "Cube.007", "Cube.008", "Cube.009", "Cube.010", "Cube.011",
				"Cylinder.002", "Cylinder.003", "Cylinder.004", "Cylinder.005", "Cylinder.006", "Icosphere", "Sphere.002", "Sphere.003" };
			List<(string, Bounds)> boxes = new List<(string, Bounds)>();
			foreach (string part in parts)
			{
				MeshFilter mf = Array.Find(model.GetComponentsInChildren<MeshFilter>(true), x => x.name == part);
				Bounds b = new Bounds(mf.transform.TransformPoint(mf.sharedMesh.vertices[0]), Vector3.zero);
				foreach (Vector3 v in mf.sharedMesh.vertices)
				{
					b.Encapsulate(mf.transform.TransformPoint(v));
				}
				boxes.Add((part, b));
			}

			foreach (ModelPieces.Piece piece in ModelPieces.Split(ShipModelPath, "CabinFloor"))
			{
				if (piece.Material == "Dark")
				{
					boxes.Add(("floor seam", piece.Bounds));
				}
			}
			Assert.AreEqual(parts.Count + 9, boxes.Count, "nine floor seams");
			foreach ((string name, Bounds box) in boxes)
			{
				Bounds grown = box;
				grown.Expand(0.06f);
				bool any = false;
				Bounds built = new Bounds();
				foreach (Vector3 q in m.Positions)
				{
					if (!grown.Contains(q))
					{
						continue;
					}
					if (!any) { built = new Bounds(q, Vector3.zero); any = true; }
					else
					{
						built.Encapsulate(q);
					}
				}

				Assert.IsTrue(any, $"{name} at {box.center}");
				for (int axis = 0; axis < 3; axis++)
				{
					Assert.AreEqual(box.min[axis], built.min[axis], 0.06f, $"{name} min {"xyz"[axis]}");
					Assert.AreEqual(box.max[axis], built.max[axis], 0.06f, $"{name} max {"xyz"[axis]}");
				}
			}
		}

		[Test]
		public void ShipPlatesAndProfilesAreSolidFromBothSides()
		{
			MeshData m = ShipEvaluate().Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			// The shut iris has faces towards the cabin too (it once showed the outside through it from within), and the
			// belly has both its side faces (a side profile is filled, thickened, and closed on its first side)
			int bladeInward = 0;
			int bellyPort = 0;
			int bellyStarboard = 0;
			float doorHeight = ShipGraph.FloorZ + ShipGraph.Aperture;
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				Vector3 n = m.FaceNormal(f);
				if (colours[f] == ShipGraph.Dark && c.z < -ShipGraph.DoorY && c.z > -ShipGraph.DoorY - 0.4f && new Vector2(c.x, c.y - doorHeight).magnitude < 1.5f && n.z > 0.99f)
				{
					bladeInward++;
				}
				if (colours[f] == ShipGraph.Dark && c.z > 1.7f && c.z < 4.7f && c.y > 2.6f && c.y < 3.8f)
				{
					if (n.x < -0.99f && c.x < -2.5f)
					{
						bellyPort++;
					}
					if (n.x > 0.99f && c.x > 2.5f)
					{
						bellyStarboard++;
					}
				}
			}

			Assert.GreaterOrEqual(bladeInward, 12, "each blade has a face towards the cabin");
			Assert.Greater(bellyPort, 0, "the belly's port side");
			Assert.Greater(bellyStarboard, 0, "the belly's starboard side");
		}

		[Test]
		public void ShipMatchesTheModelsBounds()
		{
			// The graph's ship should fill the same box as Ship.fbx: skids to dish, nose to tail, thruster to thruster
			Bounds model = ShipModelBounds();
			Bounds ship = ShipEvaluate().Geometry.Bounds();
			const float tolerance = 0.35f;
			string report = $"model {model.min:F2} {model.max:F2}, graph {ship.min:F2} {ship.max:F2}";
			for (int axis = 0; axis < 3; axis++)
			{
				Assert.AreEqual(model.min[axis], ship.min[axis], tolerance, "min " + axis + ": " + report);
				Assert.AreEqual(model.max[axis], ship.max[axis], tolerance, "max " + axis + ": " + report);
			}
		}

		[Test]
		public void ShipDoorOpeningIsClearFor2_2Metres()
		{
			// Nothing of the transom inside the standard door's 1.1 m radius, and the opening's wall right on it (in the
			// model's numbers: ShipDoorRadius)
			MeshData m = ShipEvaluate().Geometry.Mesh;
			List<float> radii = ShipTransomRadii(m, ShipDoorZ, ShipDoorY);
			Assert.Greater(radii.Count, 20, "faces in the transom band");
			int wall = 0;
			foreach (float r in radii)
			{
				Assert.Greater(r, ShipDoorRadius - 0.05f, "a transom face intrudes into the door opening");
				if (r < ShipDoorRadius + 0.05f)
				{
					wall++;
				}
			}

			Assert.GreaterOrEqual(wall, 12, "the opening's wall (a 24-gon cylinder cut) is missing");
		}

		[Test]
		public void ShipDoorRadiusInputResizesTheOpening()
		{
			// 0.9 m, 1.8 in the model's numbers
			MeshData m = ShipEvaluate(new Dictionary<string, object> { ["Door Radius"] = 0.9f }).Geometry.Mesh;
			List<float> radii = ShipTransomRadii(m, ShipDoorZ, ShipGraph.FloorZ + 1.8f);
			int wall = 0;
			foreach (float r in radii)
			{
				Assert.Greater(r, 1.75f, "a transom face intrudes into the smaller opening");
				if (r < 1.85f)
				{
					wall++;
				}
			}

			Assert.GreaterOrEqual(wall, 12, "the smaller opening's wall is missing");
		}

		[Test]
		public void ShipHullLengthInputStretchesTheTail()
		{
			Bounds standard = ShipEvaluate().Geometry.Bounds();
			Geometry longer = ShipEvaluate(new Dictionary<string, object> { ["Hull Length"] = ShipGraph.HullLength + 2.17f }).Geometry;
			Bounds bounds = longer.Bounds();
			Assert.AreEqual(standard.max.z, bounds.max.z, 0.01f, "the nose stays put");
			Assert.AreEqual(standard.min.z - 2.17f, bounds.min.z, 0.05f, "the rear skids move back with the tail");
			// The door opening moved back with the transom: its wall is at the new plane and gone from the old
			int Wall(float z)
			{
				int n = 0;
				foreach (float r in ShipTransomRadii(longer.Mesh, z, ShipDoorY))
				{
					if (Mathf.Abs(r - ShipDoorRadius) < 0.05f)
					{
						n++;
					}
				}
				return n;
			}

			Assert.GreaterOrEqual(Wall(ShipDoorZ - 2.17f), 12, "the door opening is at the new tail");
			Assert.AreEqual(0, Wall(ShipDoorZ), "no door opening left at the old transom plane");
		}

		[Test]
		public void ShipGroundClearanceInputLiftsTheBodyOnItsLegs()
		{
			Bounds standard = ShipEvaluate().Geometry.Bounds();
			Bounds lifted = ShipEvaluate(new Dictionary<string, object> { ["Ground Clearance"] = ShipGraph.Clearance + 1.4f }).Geometry.Bounds();
			Assert.AreEqual(standard.min.y, lifted.min.y, 0.01f, "the skids stay on the ground");
			Assert.AreEqual(standard.max.y + 1.4f, lifted.max.y, 0.01f, "the body rises by the extra clearance");
		}

		[Test]
		public void ShipSeatsSitWhereTheModelsAre()
		{
			// Each station's chair (the pilot's without its controls) has its cushion's top under its Seat_*_Point (the
			// seated eye, 1.17 m over the floor), in metres
			GraphResult result = ShipEvaluate(inMetres: true);
			MeshData m = result.Geometry.Mesh;
			Dictionary<string, Vector3> anchors = ShipAnchorsInMetres(result);
			foreach (string name in new[] { "Telescope", "Comms", "Engineering" })
			{
				Vector3 eye = anchors["Seat_" + name + "_Point"];
				Vector3 want = new Vector3(eye.x, ShipGraph.FloorTopMetres + ShipGraph.CushionOverFloor, eye.z);
				float best = float.MaxValue;
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (m.FaceNormal(f).y < 0.99f)
					{
						continue;
					}
					best = Mathf.Min(best, (m.FaceCentre(f) - want).magnitude);
				}

				Assert.Less(best, 0.1f, $"{name}: no seat pan top near {want:F2} (nearest {best:F2} m)");
			}
		}

		[Test]
		public void ShipEvaluatesWithinItsSafetyNet()
		{
			// Majeric (2026-09-30): "don't worry about build time... we'll optimize later". Until the caching item is
			// done this is only a safety net against something going badly wrong (it was 50, then 60 ms; the ship
			// builds in about 70 ms now)
			long best = long.MaxValue;
			int faces = 0;
			for (int i = 0; i < 3; i++)
			{
				faces = ShipEvaluate(null, ms => best = Math.Min(best, ms)).Geometry.Mesh.FaceCount;
			}
			Assert.Less(best, 250, $"ship evaluation took {best} ms for {faces} faces");
		}

		[Test]
		public void ShipHullTubeAndNoseAreClosedAndFaceOut()
		{
			// The nose loft (per-point radii along a Curve From Points spine, capped) is a closed solid facing out
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef section = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", ShipGraph.HullSection);
				GraphBuilder.NodeRef spine = b.Node("Curve/Curve From Points").Set("Points", "0,6.5,5.43,1; 0,6.5,5.6,1.08; 0,6.5,8.2,0.95; 0,6.5,8.9,0.72; 0,6.5,9.18,0.35");
				b.Output(b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(spine, "Curve", "Curve").From(section, "Curve", "Profile Curve"), "Mesh");
			});
			MeshData m = r.Geometry.Mesh;
			ModellingAssertClosed(m);
			Assert.Greater(ModellingVolume(m), 100, "the nose has volume");
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				Vector3 axis = new Vector3(0, ShipGraph.SectionCentre, Mathf.Clamp(c.z, 5.5f, 9.1f));
				Assert.Greater(Vector3.Dot(m.FaceNormal(f), c - axis), 0, "face " + f + " at " + c + " points in");
			}
		}

		[Test]
		public void CurveFromPointsReadsPointsAndRadii()
		{
			GraphResult r = Run(b => b.Output(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "0,0; 2,0,0; 2,1,0,0.5;\n 0,1,0"), "Curve"));
			CurveData c = r.Geometry.Curves;
			Assert.AreEqual(1, c.SplineCount);
			Assert.AreEqual(4, c.PointCount);
			Assert.IsTrue(c.Cyclic[0]);
			Assert.AreEqual(new Vector3(2, 1, 0), c.Point(0, 2));
			float[] radius = c.PointAttrs.Get("radius").Floats();
			Assert.AreEqual(1f, radius[0], "points without a radius get 1");
			Assert.AreEqual(0.5f, radius[2]);
		}

		[Test]
		public void QuadrilateralSweptRoundACircleMakesARingFacingOut()
		{
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef circle = b.Node("Curve/Curve Circle").Set("Resolution", 16).Set("Radius", 2f);
				GraphBuilder.NodeRef profile = b.Node("Curve/Quadrilateral").Set("Width", 0.5f).Set("Height", 0.3f);
				b.Output(b.Node("Curve/Curve to Mesh").From(circle, "Curve", "Curve").From(profile, "Curve", "Profile Curve"), "Mesh");
			});
			MeshData m = r.Geometry.Mesh;
			Assert.AreEqual(64, m.FaceCount);
			ModellingAssertClosed(m);
			Bounds bounds = r.Geometry.Bounds();
			Assert.AreEqual(2.25f, bounds.max.x, 1e-4f, "outer radius");
			Assert.AreEqual(0.15f, bounds.max.y, 1e-4f, "half the section height");
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				Vector3 ring = new Vector3(c.x, 0, c.z).normalized * 2;
				Assert.Greater(Vector3.Dot(m.FaceNormal(f), c - ring), 0, "face " + f + " at " + c + " points into the ring's tube");
			}
		}

		[Test]
		public void MirrorKeepsBothSidesFacingOutAndMovesColliders()
		{
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef box = ModellingBox(b, Vector3.one, new Vector3(2, 0, 0), Color.white);
				GraphBuilder.NodeRef collider = b.Node("Geometry/Box Collider").From(box, "Geometry", "Geometry");
				b.Output(b.Node("Mesh/Mirror").From(collider, "Geometry", "Geometry"));
			});
			MeshData m = r.Geometry.Mesh;
			Assert.AreEqual(12, m.FaceCount);
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				Vector3 centre = new Vector3(c.x > 0 ? 2 : -2, 0, 0);
				Assert.Greater(Vector3.Dot(m.FaceNormal(f), c - centre), 0, "face " + f + " at " + c + " points in");
			}

			Assert.AreEqual(2, r.Geometry.Colliders.Count);
			List<float> xs = new List<float>();
			foreach (IColliderData c in r.Geometry.Colliders)
			{
				BoxColliderData box = (BoxColliderData)c;
				xs.Add(box.Transform.MultiplyPoint3x4(box.Centre).x);
			}

			xs.Sort();
			Assert.AreEqual(-2f, xs[0], 1e-4f);
			Assert.AreEqual(2f, xs[1], 1e-4f);
		}
	}
}
