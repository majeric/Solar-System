using System.Collections.Generic;
using UnityEngine;
using Kit = SpaceElevator.Kit;

namespace FairWeather
{
	/// The six spokes: each a shaft from the hub's drum out along the spokes' plane, just outside the ring's -y wall, to a
	/// terminal at the foot of that wall, its sides glass so the cars are seen riding; a passage cut through the wall from
	/// the terminal opens onto the ring's floor. A car in each (the space elevator's), its top stop at the lobby round the
	/// axis and its bottom stop at the terminal, whose floor is level with the ground just inside the wall there
	public partial class FairWeatherHub
	{
		private const int SpokeCount = 6;
		/// The shaft's casing: half its width across the spoke, and its faces along the axis (the car rides between)
		private const float CasingHalfU = 3.6f;
		private const float CasingY0 = SpokeY - ElevatorCar.Depth / 2 - 0.6f, CasingY1 = PlatformY + 0.25f;
		/// Where the shaft's inside starts at the hub, just past the top of a car at its top stop
		private const float ShaftInner = TopFloor - ElevatorCar.Height - 0.4f;
		/// The terminal at the ring: half its width, its height; the passage through the wall: half its width, its height
		private const float TerminalHalfU = 5, TerminalHeight = 4;
		private const float PassageHalfU = 1.5f, PassageHeight = 3;
		/// The cars' ride: acceleration and cruising speed (m/s², m/s), and how hard they brake against the weight there
		private const float CarAcceleration = 2, CarCruise = 25, CarComfort = 0.5f;

		/// The spokes' angles round the axis (x = cos, z = sin): the old model's six, each turned to the middle of one of
		/// the ring's 96 pieces (Ring_nn), so the terminal's cut in the wall falls inside one piece
		private static float SpokeAngle(int k) => (30 + 60 * k + 1.875f) * Mathf.Deg2Rad;

		private readonly List<Spoke> _spokes = new();

		/// A spoke: its direction out from the axis and along the ring, the floor's radius at its terminal (the ground
		/// just inside the wall), and its platform doors and call panels at the ring (0) and the hub (1)
		private sealed class Spoke
		{
			public float Angle;
			public Vector3 D, Tn;
			public float Floor;
			public readonly PlatformDoor[] Doors = new PlatformDoor[2];
			public readonly ElevatorPanel[] Calls = new ElevatorPanel[2];

			/// Whether a point in the habitat's space is in the spoke's shaft (a car), its terminal or its passage, and the
			/// floor's radius under it there
			public bool Contains(Vector3 local, out float floor)
			{
				float u = Mathf.Abs(Vector3.Dot(local, Tn));
				float r = Vector3.Dot(local, D);
				float y = local.y;
				floor = Floor;
				if (u < CasingHalfU && y > CasingY0 && y < CasingY1 && r > ShaftInner && r < Floor + 0.5f)
				{
					// In a car: its floor is just below the feet, wherever it is
					floor = r + 0.3f;
					return true;
				}
				if (u < TerminalHalfU + 0.2f && y >= CasingY1 - 0.3f && y < WallOuter && r > Floor - TerminalHeight - 0.2f && r < Floor + 0.3f)
				{
					return true;
				}
				return u < PassageHalfU + 0.1f && y >= WallOuter && y < WallInner + 0.5f && r > Floor - PassageHeight - 0.1f && r < Floor + 0.3f;
			}
		}

		/// Each spoke's direction, and the floor's radius at its terminal (before anything is built: the lobby needs them)
		private void PlanSpokes()
		{
			for (int k = 0; k < SpokeCount; k++)
			{
				float a = SpokeAngle(k);
				Spoke spoke = new Spoke { Angle = a, D = Dir(a), Tn = Tangent(a) };
				spoke.Floor = GroundRadius(spoke);
				_spokes.Add(spoke);
			}
		}

		private void BuildSpokes()
		{
			for (int k = 0; k < SpokeCount; k++)
			{
				Shaft(k, _spokes[k]);
				Terminal(k, _spokes[k]);
				CutWall(_spokes[k]);
			}
		}

		/// The floor's radius at a terminal: the highest of the ground just inside the wall across the passage's width
		/// (a passage floor under the ground would leave a lip), read from the ring's terrain; the floor itself without one
		private float GroundRadius(Spoke spoke)
		{
			float floor = _habitat.floorRadius;
			Transform terrain = transform.Find("Terrain");
			if (!terrain)
			{
				return floor;
			}
			float best = float.MaxValue;
			foreach (float u in new[] { -PassageHalfU, 0, PassageHalfU })
			{
				foreach (float y in new[] { WallInner + 0.6f, WallInner + 2.5f })
				{
					const float start = 1380;
					Vector3 from = transform.TransformPoint(spoke.D * start + spoke.Tn * u + Vector3.up * y);
					Vector3 along = transform.TransformDirection(spoke.D);
					foreach (RaycastHit hit in Physics.RaycastAll(from, along, 200, ~0, QueryTriggerInteraction.Ignore))
					{
						if (hit.collider.transform.IsChildOf(terrain))
						{
							best = Mathf.Min(best, start + hit.distance);
						}
					}
				}
			}
			return best < float.MaxValue ? Mathf.Min(best, floor) : floor;
		}

		/// The shaft: a casing white along the axis and glass across, ribbed every 12 m, a cyan light every 24 m; its
		/// inside faces too (seen from a car), from the hub's lobby to the terminal; and thin walls to stop a ship
		private void Shaft(int k, Spoke spoke)
		{
			Part p = new Part(this, $"Spoke {k + 1}", _root);
			Vector3 d = spoke.D;
			Vector3 t = spoke.Tn;
			Vector3 y0 = Vector3.up * CasingY0;
			Vector3 y1 = Vector3.up * CasingY1;
			float outerFrom = DrumRadius - 1;
			float outerTo = spoke.Floor - TerminalHeight;
			Kit white = p.K("Casing", _m.White);
			Kit glass = p.K("Glass", _m.Glass);

			// Outside: white faces along the axis, glass across
			Vector3 a0 = d * outerFrom - t * CasingHalfU;
			Vector3 a1 = d * outerFrom + t * CasingHalfU;
			Vector3 b0 = d * outerTo - t * CasingHalfU;
			Vector3 b1 = d * outerTo + t * CasingHalfU;
			white.Quad(a0 + y0, a1 + y0, b1 + y0, b0 + y0, Vector3.down);
			white.Quad(a0 + y1, a1 + y1, b1 + y1, b0 + y1, Vector3.up);
			glass.Quad(a0 + y0, b0 + y0, b0 + y1, a0 + y1, -t);
			glass.Quad(a1 + y0, b1 + y0, b1 + y1, a1 + y1, t);

			// Inside, white faces seen from a car: the face towards the car's door from beyond the lobby (inside it, the
			// lobby's end wall), the far face all the way, and the end over the car's roof at the hub
			Vector3 i0 = d * ShaftInner;
			Vector3 i1 = d * outerTo;
			Vector3 lobbyEdge = d * (TopFloor + 0.3f);
			Vector3 inY0 = y0 + Vector3.up * 0.15f;
			Vector3 inY1 = y1 - Vector3.up * 0.15f;
			const float inU = CasingHalfU - 0.15f;
			white.Quad(i0 - t * inU + inY0, i0 + t * inU + inY0, i1 + t * inU + inY0, i1 - t * inU + inY0, Vector3.up);
			white.Quad(lobbyEdge - t * inU + inY1, lobbyEdge + t * inU + inY1, i1 + t * inU + inY1, i1 - t * inU + inY1, Vector3.down);
			white.Quad(i0 - t * inU + inY0, i0 + t * inU + inY0, i0 + t * inU + inY1, i0 - t * inU + inY1, d);
			foreach (float s in new[] { -1f, 1f })
			{
				Vector3 side = t * (s * inU);
				white.Quad(i0 + side + inY0, d * outerFrom + side + inY0, d * outerFrom + side + inY1, i0 + side + inY1, -t * s);
			}

			// Ribs round the casing, and the cyan lights along its +y face
			Kit ribs = p.K("Ribs", _m.Hull);
			Kit cyan = p.K("Lights", _m.Cyan);
			Quaternion turn = Quaternion.LookRotation(d, Vector3.up);
			float mid = (CasingY0 + CasingY1) / 2;
			int n = 0;
			for (float r = DrumRadius + 4; r < outerTo - 2; r += 12, n++)
			{
				Bx(ribs, d * r + Vector3.up * (CasingY1 + 0.15f), new Vector3(2 * CasingHalfU + 0.6f, 0.3f, 0.5f), turn);
				Bx(ribs, d * r + Vector3.up * (CasingY0 - 0.15f), new Vector3(2 * CasingHalfU + 0.6f, 0.3f, 0.5f), turn);
				foreach (float s in new[] { -1f, 1f })
				{
					Bx(ribs, d * r + t * (s * (CasingHalfU + 0.15f)) + Vector3.up * mid, new Vector3(0.3f, CasingY1 - CasingY0, 0.5f), turn);
				}
				if (n % 2 == 1)
				{
					Bx(cyan, d * (r + 6) + Vector3.up * (CasingY1 + 0.05f), new Vector3(0.7f, 0.12f, 0.7f), turn);
				}
			}

			// Thin walls round the casing for a ship to meet (none inside: a car's riders are held by the car)
			float length = outerTo - outerFrom;
			Vector3 middle = d * ((outerFrom + outerTo) / 2);
			p.Collider(middle + Vector3.up * (CasingY0 - 0.1f), new Vector3(2 * CasingHalfU, 0.2f, length), turn);
			p.Collider(middle + Vector3.up * (CasingY1 + 0.1f), new Vector3(2 * CasingHalfU, 0.2f, length), turn);
			foreach (float s in new[] { -1f, 1f })
			{
				p.Collider(middle + t * (s * (CasingHalfU + 0.1f)) + Vector3.up * mid, new Vector3(0.2f, CasingY1 - CasingY0, length), turn);
			}
			p.Flush();
		}

		/// The terminal at the foot of the wall: the car's bay (open above into the shaft), the glass screen with the
		/// platform door and its call panel, the room before the wall, glazed at the sides, and the passage through the
		/// wall to a white doorway and a step onto the ring's floor
		private void Terminal(int k, Spoke spoke)
		{
			Part p = new Part(this, $"Terminal {k + 1}", _root);
			Vector3 d = spoke.D;
			Vector3 t = spoke.Tn;
			Vector3 up = -d;
			float f = spoke.Floor;
			Vector3 floor = d * f;
			Quaternion upright = Quaternion.LookRotation(Vector3.up, up);
			Kit white = p.K("Walls", _m.White);

			// The car's bay: its sides, its far wall and the pit under the car, open above into the shaft
			float bayTop = f - TerminalHeight;
			float bayBottom = f + 0.45f;
			float bayMid = (bayTop + bayBottom) / 2;
			float bayHeight = bayBottom - bayTop;
			float bayY = (CasingY0 + PlatformY) / 2;
			foreach (float s in new[] { -1f, 1f })
			{
				Solid(p, white, d * bayMid + t * (s * (CasingHalfU - 0.1f)) + Vector3.up * bayY, new Vector3(T, bayHeight, PlatformY - CasingY0), upright);
			}
			Solid(p, white, d * bayMid + Vector3.up * (CasingY0 + T / 2), new Vector3(2 * CasingHalfU, bayHeight, T), upright);
			Solid(p, white, d * (bayBottom + T / 2) + Vector3.up * bayY, new Vector3(2 * CasingHalfU, T, PlatformY - CasingY0), upright);

			// The screen: white, a pane each side of the door to see the car come in
			float width = 2 * TerminalHalfU;
			Vector3 corner = floor - t * TerminalHalfU + Vector3.up * PlatformY;
			Wall(p, corner, t, up, Vector3.up, width, TerminalHeight, _m.White,
				Gap(TerminalHalfU - DoorHalf, TerminalHalfU + DoorHalf, 0, DoorHeight),
				Pane(0.6f, TerminalHalfU - DoorHalf - 0.5f, 0.9f, TerminalHeight - 0.5f),
				Pane(TerminalHalfU + DoorHalf + 0.5f, width - 0.6f, 0.9f, TerminalHeight - 0.5f));
			spoke.Doors[0] = PlatformDoor(p, $"Platform Door {k + 1}", floor, d, t, PlatformY + T + 0.06f);
			spoke.Calls[0] = CallPanel(p, $"Call Panel {k + 1}", floor + t * (DoorHalf + 0.9f) + Vector3.up * (PlatformY + T), d, 0);
			Kit cyan = p.K("Door Frames", _m.Cyan);
			foreach (float s in new[] { -1f, 1f })
			{
				Bx(cyan, floor + up * (DoorHeight / 2) + t * (s * (DoorHalf + 0.07f)) + Vector3.up * (PlatformY + T + 0.02f), new Vector3(0.1f, DoorHeight, 0.04f), upright);
			}
			Bx(cyan, floor + up * (DoorHeight + 0.07f) + Vector3.up * (PlatformY + T + 0.02f), new Vector3(2 * DoorHalf + 0.24f, 0.1f, 0.04f), upright);

			// The room from the screen to the wall: floor, ceiling, and glazed sides (the ring's wall closes its far end)
			float roomFrom = PlatformY + T;
			float depth = WallOuter - roomFrom;
			Wall(p, floor - t * (TerminalHalfU + T) + Vector3.up * roomFrom, t, Vector3.up, d, width + 2 * T, depth, _m.Floor);
			Wall(p, floor + up * TerminalHeight - t * (TerminalHalfU + T) + Vector3.up * roomFrom, t, Vector3.up, up, width + 2 * T, depth, _m.White);
			foreach (float s in new[] { -1f, 1f })
			{
				Wall(p, floor + t * (s * TerminalHalfU) + Vector3.up * roomFrom, Vector3.up, up, t * s, depth, TerminalHeight, _m.White,
					Pane(1, depth - 1, 0.9f, TerminalHeight - 0.5f));
			}
			LampWithFitting(p, floor + up * TerminalHeight + Vector3.up * (roomFrom + depth / 2), d, Vector3.up, 10, 1.2f);

			// The passage through the wall: floor, ceiling and sides, a cyan strip along its ceiling and a lamp
			float passage = WallInner - WallOuter;
			Vector3 passageMid = Vector3.up * ((WallInner + WallOuter) / 2);
			Solid(p, p.K("Floor", _m.Floor), floor + d * 0.125f + passageMid, new Vector3(2 * PassageHalfU + 2 * T, 0.25f, passage), upright);
			Solid(p, white, floor + up * (PassageHeight + 0.125f) + passageMid, new Vector3(2 * PassageHalfU + 2 * T, 0.25f, passage), upright);
			foreach (float s in new[] { -1f, 1f })
			{
				Solid(p, white, floor + up * (PassageHeight / 2) + t * (s * (PassageHalfU + T / 2)) + passageMid, new Vector3(T, PassageHeight, passage), upright);
			}
			Bx(cyan, floor + up * (PassageHeight - 0.02f) + passageMid, new Vector3(0.25f, 0.04f, passage - 1), upright);
			Lamp(p, floor + up * (PassageHeight - 0.4f) + passageMid, 9, 1);

			// The doorway on the ring's side: a white frame with a cyan lintel strip, and a step onto the ground
			Vector3 face = Vector3.up * (WallInner + 0.15f);
			foreach (float s in new[] { -1f, 1f })
			{
				Solid(p, white, floor + up * ((PassageHeight + 0.5f) / 2) + t * (s * (PassageHalfU + 0.3f)) + face, new Vector3(0.6f, PassageHeight + 0.5f, 0.3f), upright);
			}
			Solid(p, white, floor + up * (PassageHeight + 0.25f) + face, new Vector3(2 * PassageHalfU + 1.2f, 0.5f, 0.3f), upright);
			Bx(cyan, floor + up * (PassageHeight + 0.25f) + face + Vector3.up * 0.16f, new Vector3(2 * PassageHalfU, 0.12f, 0.02f), upright);
			Solid(p, p.K("Floor", _m.Floor), floor + d * 0.15f + Vector3.up * (WallInner + 1.8f), new Vector3(2 * PassageHalfU + 2, 0.3f, 3.6f), upright);
			p.Flush();
		}

		/// Opens the ring's -y wall at a terminal: in the ring piece the spoke stands in the middle of, the wall's two faces
		/// (inside, towards the floor, and outside, towards the terminal) are each made again with a hole the passage's
		/// size in them, in a copy of that piece's mesh, for its drawing and its collider
		private void CutWall(Spoke spoke)
		{
			Transform model = transform.Find("Model");
			if (!model)
			{
				return;
			}
			foreach (Transform piece in model)
			{
				if (!piece.name.StartsWith("Ring_") || !piece.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh)
				{
					continue;
				}
				Mesh mesh = filter.sharedMesh;
				Vector3 centre = mesh.bounds.center;
				float angle = Mathf.Atan2(centre.z, centre.x);
				if (Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, spoke.Angle * Mathf.Rad2Deg)) > 1.5f)
				{
					continue;
				}
				Mesh cut = Object.Instantiate(mesh);
				cut.name = $"{mesh.name} (cut for Terminal)";
				float top = spoke.Floor - PassageHeight;
				bool opened = CutFace(cut, WallInner, spoke, top, spoke.Floor + 0.6f);
				opened |= CutFace(cut, WallOuter, spoke, top, spoke.Floor);
				if (!opened)
				{
					Object.DestroyImmediate(cut);
					return;
				}
				_cutMeshes.Add(cut);
				MeshCollider collider = piece.GetComponent<MeshCollider>();
				_cut.Add((filter, collider, mesh));
				filter.sharedMesh = cut;
				if (collider)
				{
					collider.sharedMesh = null;
					collider.sharedMesh = cut;
				}
				return;
			}
		}

		/// Takes out the triangles lying in the plane y and puts back that face with a hole: its four corners kept, the
		/// hole's (across the passage, from radius top to bottom), joined by four quads
		private static bool CutFace(Mesh mesh, float y, Spoke spoke, float top, float bottom)
		{
			Vector3[] vertices = mesh.vertices;
			Vector3[] normals = mesh.normals;
			Vector2[] uvs = mesh.uv;
			Color[] colours = mesh.colors;
			Vector4[] tangents = mesh.tangents;
			for (int sub = 0; sub < mesh.subMeshCount; sub++)
			{
				int[] triangles = mesh.GetTriangles(sub);
				List<int> kept = new List<int>();
				List<int> removed = new List<int>();
				for (int i = 0; i < triangles.Length; i += 3)
				{
					bool inPlane = true;
					for (int j = 0; j < 3; j++)
					{
						inPlane &= Mathf.Abs(vertices[triangles[i + j]].y - y) < 0.05f;
					}
					(inPlane ? removed : kept).AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
				}
				if (removed.Count == 0)
				{
					continue;
				}

				// The face's corners: nearest and furthest from the axis at each end along the ring
				List<Vector3> corners = new List<Vector3>();
				foreach (int index in removed)
				{
					if (!corners.Exists(c => (c - vertices[index]).sqrMagnitude < 1e-4f))
					{
						corners.Add(vertices[index]);
					}
				}
				if (corners.Count != 4)
				{
					return false;
				}
				corners.Sort((a, b) => Vector3.Dot(a, spoke.Tn).CompareTo(Vector3.Dot(b, spoke.Tn)));
				Vector3 lowIn = Vector3.Dot(corners[0], spoke.D) < Vector3.Dot(corners[1], spoke.D) ? corners[0] : corners[1];
				Vector3 lowOut = lowIn == corners[0] ? corners[1] : corners[0];
				Vector3 highIn = Vector3.Dot(corners[2], spoke.D) < Vector3.Dot(corners[3], spoke.D) ? corners[2] : corners[3];
				Vector3 highOut = highIn == corners[2] ? corners[3] : corners[2];
				Vector3 normal = normals.Length > removed[0] ? normals[removed[0]] : Vector3.up;

				Vector3 Hole(float u, float r) => spoke.D * r + spoke.Tn * u + Vector3.up * y;
				Vector3 h0 = Hole(-PassageHalfU, top);
				Vector3 h1 = Hole(PassageHalfU, top);
				Vector3 h2 = Hole(PassageHalfU, bottom);
				Vector3 h3 = Hole(-PassageHalfU, bottom);
				List<Vector3> v = new List<Vector3>(vertices);
				List<Vector3> nrm = new List<Vector3>(normals);
				List<Vector2> uv = new List<Vector2>(uvs);
				List<Color> col = new List<Color>(colours);
				List<Vector4> tan = new List<Vector4>(tangents);
				int template = removed[0];
				void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e)
				{
					int i = v.Count;
					v.AddRange(new[] { a, b, c, e });
					for (int j = 0; j < 4; j++)
					{
						nrm.Add(normal);
						if (uvs.Length > 0)
						{
							uv.Add(uvs[template]);
						}
						if (colours.Length > 0)
						{
							col.Add(colours[template]);
						}
						if (tangents.Length > 0)
						{
							tan.Add(tangents[template]);
						}
					}
					bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0;
					kept.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
				}
				Quad(lowIn, highIn, h1, h0);
				Quad(highIn, highOut, h2, h1);
				Quad(highOut, lowOut, h3, h2);
				Quad(lowOut, lowIn, h0, h3);

				mesh.SetVertices(v);
				mesh.SetNormals(nrm);
				if (uvs.Length > 0)
				{
					mesh.SetUVs(0, uv);
				}
				if (colours.Length > 0)
				{
					mesh.SetColors(col);
				}
				if (tangents.Length > 0)
				{
					mesh.SetTangents(tan);
				}
				mesh.SetTriangles(kept, sub);
				return true;
			}
			return false;
		}

		/// A car in each spoke, from the shared car kit, riding the habitat's spin between the terminal (stop 0) and the
		/// hub (stop 1): set off gently near the axis, where a rider weighs next to nothing, braking hard into the ring
		private void BuildCars()
		{
			EndlessManager endless = _preview ? null : FindAnyObjectByType<EndlessManager>();
			float w2 = Omega * Omega;
			for (int k = 0; k < _spokes.Count; k++)
			{
				Spoke spoke = _spokes[k];
				float bottom = spoke.Floor - ElevatorCar.Lift;
				float topStop = TopFloor - ElevatorCar.Lift;
				Vector3 foot = spoke.D * bottom + Vector3.up * SpokeY;
				Vector3 up = -spoke.D;
				Quaternion turn = Quaternion.LookRotation(Vector3.up, up);
				float length = bottom - topStop;
				ElevatorProfile profile = new ElevatorProfile(length, s => w2 * (bottom - s), CarAcceleration, CarCruise, CarComfort);
				ElevatorCar car = ElevatorCarKit.Build($"Fair Weather Lift {k + 1}", gameObject.layer, _m.CarLook);
				car.NameStops("the ring", "the hub");
				int start = k % 2;
				if (_preview)
				{
					car.transform.SetParent(transform, false);
					car.transform.localPosition = foot + up * (start == 0 ? 0 : length);
					car.transform.localRotation = turn;
					spoke.Doors[start].Show(1);
				}
				else
				{
					car.Setup(_body, _habitat, foot, up, turn, profile, start, spoke.Doors);
					if (endless)
					{
						endless.AddPhysicsObject(car.transform);
					}
				}
				spoke.Calls[0].car = car;
				spoke.Calls[1].car = car;
				_cars.Add(car);
			}
		}
	}
}
