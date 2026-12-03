using UnityEngine;
using Kit = SpaceElevator.Kit;

namespace FairWeather
{
	/// The hub's spinning parts on the axis: the spoke hub (a drum where the six spokes leave it), the lobby inside it
	/// round the axis with the lifts' platform doors, the axial tube up to the dock's seal, the body round the tube and
	/// the neck down to the solar array's mast. All in the habitat's own space, y along the spin axis
	public partial class FairWeatherHub
	{
		/// The spoke hub's drum: its radius and its ends along the axis
		private const float DrumRadius = 42, DrumY0 = -238, DrumY1 = -222;
		/// The band of the drum's side the spokes' casings pass through
		private const float DrumBandY0 = -236.5f, DrumBandY1 = -227.5f;
		/// Where the solar array's mast leaves the neck (SolarArray.mastStart)
		private const float NeckEnd = -440;
		/// The platform doors' half width and height, the cars' own (ElevatorCar)
		private const float DoorHalf = ElevatorCar.Door / 2, DoorHeight = ElevatorCar.DoorHeight;

		private void BuildStation()
		{
			Drum();
			Lobby();
			Tube();
			HubBody();
			Neck();
		}

		/// The drum: white, closed below, open above into the body; its side cut where each spoke's casing passes through,
		/// with a collar round each casing and a cyan light over it (the lifts are transit)
		private void Drum()
		{
			Part p = new Part(this, "Spoke Hub", _root);
			Kit hull = p.K("Hull", _m.Hull);
			Annulus(hull, DrumY0, 0, DrumRadius, 48, false);
			Shell(hull, DrumY0, DrumBandY0, DrumRadius, DrumRadius, 48);
			Shell(hull, DrumBandY1, DrumY1, DrumRadius, DrumRadius, 48);
			const float gapHalf = CasingHalfU + 0.2f;
			float inset = Mathf.Asin(gapHalf / DrumRadius);
			for (int k = 0; k < SpokeCount; k++)
			{
				float a0 = SpokeAngle(k) + inset;
				float a1 = SpokeAngle(k + 1) - inset;
				const int steps = 8;
				for (int i = 0; i < steps; i++)
				{
					Vector3 d0 = Dir(Mathf.Lerp(a0, a1, (float)i / steps));
					Vector3 d1 = Dir(Mathf.Lerp(a0, a1, (float)(i + 1) / steps));
					hull.Quad(d0 * DrumRadius + Vector3.up * DrumBandY0, d1 * DrumRadius + Vector3.up * DrumBandY0, d1 * DrumRadius + Vector3.up * DrumBandY1,
						d0 * DrumRadius + Vector3.up * DrumBandY1, d0 + d1);
				}

				// The collar round the casing where it leaves the drum
				Vector3 d = Dir(SpokeAngle(k));
				Vector3 t = Tangent(SpokeAngle(k));
				Quaternion turn = Quaternion.LookRotation(d, Vector3.up);
				Kit collar = p.K("Collars", _m.White);
				Vector3 at = d * DrumRadius;
				Bx(collar, at + Vector3.up * ((CasingY1 + DrumBandY1) / 2 + 0.15f), new Vector3(2 * gapHalf + 0.6f, DrumBandY1 - CasingY1 + 0.3f, 3), turn);
				Bx(collar, at + Vector3.up * ((CasingY0 + DrumBandY0) / 2 - 0.15f), new Vector3(2 * gapHalf + 0.6f, CasingY0 - DrumBandY0 + 0.3f, 3), turn);
				foreach (float s in new[] { -1f, 1f })
				{
					Bx(collar, at + t * (s * (CasingHalfU + 0.25f)) + Vector3.up * ((CasingY0 + CasingY1) / 2), new Vector3(0.5f, CasingY1 - CasingY0, 3), turn);
				}
				Bx(p.K("Lights", _m.Cyan), at + d * 1.6f + Vector3.up * (DrumBandY1 + 0.05f), new Vector3(2.4f, 0.12f, 0.3f), turn);
			}
			p.MeshCollider("Hull Collider", hull);
			p.Flush();
		}

		/// The lobby: a round room about the axis, its floor the inside of a cylinder at the cars' top-stop floor, its -y
		/// end wall holding a platform door to each car with a call panel beside it, the tube's mouth in its +y end
		private void Lobby()
		{
			Part p = new Part(this, "Lobby", _root);
			Kit floor = p.K("Floor", _m.Floor);
			Kit white = p.K("Walls", _m.White);
			Kit solid = new Kit();
			Shell(floor, LobbyY0, LobbyY1, TopFloor, TopFloor, 64, true);
			Shell(solid, LobbyY0, LobbyY1, TopFloor, TopFloor, 64, true);
			Annulus(white, LobbyY1, TubeRadius, TopFloor, 64, false);
			Annulus(solid, LobbyY1, TubeRadius, TopFloor, 64, false);

			// The -y end wall, a face each way (the cars look at its back through their doors): a disc to the doors' tops,
			// and between the doors the band down to the floor, its ends on the doors' edges
			const float doorTop = TopFloor - DoorHeight;
			foreach (float side in new[] { 1f, -1f })
			{
				float y = side > 0 ? PlatformY : PlatformY - 0.05f;
				Annulus(white, y, 0, doorTop, 64, side > 0);
				Annulus(solid, y, 0, doorTop, 64, side > 0);
				for (int k = 0; k < SpokeCount; k++)
				{
					float inner0 = SpokeAngle(k) + Mathf.Asin(DoorHalf / doorTop);
					float inner1 = SpokeAngle(k + 1) - Mathf.Asin(DoorHalf / doorTop);
					float outer0 = SpokeAngle(k) + Mathf.Asin(DoorHalf / TopFloor);
					float outer1 = SpokeAngle(k + 1) - Mathf.Asin(DoorHalf / TopFloor);
					const int steps = 12;
					for (int i = 0; i < steps; i++)
					{
						float f0 = (float)i / steps;
						float f1 = (float)(i + 1) / steps;
						Vector3 a = Dir(Mathf.Lerp(inner0, inner1, f0)) * doorTop + Vector3.up * y;
						Vector3 b = Dir(Mathf.Lerp(outer0, outer1, f0)) * TopFloor + Vector3.up * y;
						Vector3 c = Dir(Mathf.Lerp(outer0, outer1, f1)) * TopFloor + Vector3.up * y;
						Vector3 e = Dir(Mathf.Lerp(inner0, inner1, f1)) * doorTop + Vector3.up * y;
						white.Quad(a, b, c, e, Vector3.up * side);
						solid.Quad(a, b, c, e, Vector3.up * side);
					}
				}
			}
			p.MeshCollider("Walls Collider", solid);

			for (int k = 0; k < SpokeCount; k++)
			{
				Spoke spoke = _spokes[k];
				Vector3 d = spoke.D;
				Vector3 t = spoke.Tn;
				Quaternion upright = Quaternion.LookRotation(Vector3.up, -d);
				// The door's cyan frame (the lifts are transit)
				Kit cyan = p.K("Door Frames", _m.Cyan);
				foreach (float s in new[] { -1f, 1f })
				{
					Bx(cyan, d * (TopFloor - DoorHeight / 2) + t * (s * (DoorHalf + 0.07f)) + Vector3.up * (PlatformY + 0.03f), new Vector3(0.1f, DoorHeight, 0.04f), upright);
				}
				Bx(cyan, d * (doorTop - 0.07f) + Vector3.up * (PlatformY + 0.03f), new Vector3(2 * DoorHalf + 0.24f, 0.1f, 0.04f), upright);
				spoke.Doors[1] = PlatformDoor(p, $"Platform Door {k + 1}", d * TopFloor, d, t, PlatformY + 0.06f);
				spoke.Calls[1] = CallPanel(p, $"Call Panel {k + 1}", d * TopFloor + t * (DoorHalf + 0.9f) + Vector3.up * PlatformY, d, 1);
			}

			// Lamps on the +y end wall, between the spokes, shining down the axis into the room
			for (int k = 0; k < SpokeCount; k++)
			{
				float a = (SpokeAngle(k) + SpokeAngle(k + 1)) / 2;
				LampWithFitting(p, Dir(a) * 10 + Vector3.up * LobbyY1, Vector3.down, Dir(a), 14, 1.2f);
			}
			p.Flush();
		}

		/// A platform door in a wall square to the axis at y: a glass leaf with white stiles over the doorway (floor at
		/// floorPoint, up towards the axis), sliding along the tangent; its collider shuts the doorway while it's closed
		private PlatformDoor PlatformDoor(Part p, string name, Vector3 floorPoint, Vector3 d, Vector3 t, float y)
		{
			Quaternion upright = Quaternion.LookRotation(Vector3.up, -d);
			Vector3 centre = floorPoint - d * (DoorHeight / 2) + Vector3.up * (y - floorPoint.y);
			GameObject leaf = new GameObject(name) { layer = p.Root.gameObject.layer };
			leaf.transform.SetParent(p.Root, false);
			Part leafPart = new Part(this, "Leaf", leaf.transform);
			Bx(leafPart.K("Glass", _m.Glass), centre, new Vector3(2 * DoorHalf - 0.06f, DoorHeight - 0.04f, 0.03f), upright);
			Kit stiles = leafPart.K("Frame", _m.White);
			foreach (float s in new[] { -1f, 1f })
			{
				Bx(stiles, centre + t * (s * (DoorHalf - 0.03f)), new Vector3(0.06f, DoorHeight, 0.06f), upright);
			}
			Bx(stiles, centre - d * (DoorHeight / 2 - 0.04f), new Vector3(2 * DoorHalf - 0.12f, 0.08f, 0.06f), upright);
			leafPart.Flush();

			GameObject shut = new GameObject($"{name} (shut)") { layer = p.Root.gameObject.layer };
			shut.transform.SetParent(p.Root, false);
			shut.transform.localPosition = centre;
			shut.transform.localRotation = upright;
			BoxCollider box = shut.AddComponent<BoxCollider>();
			box.size = new Vector3(2 * DoorHalf, DoorHeight, 0.1f);
			return new PlatformDoor(box, leaf.transform, t * (2 * DoorHalf));
		}

		/// A call panel standing on the floor beside a platform door (floorPoint on the wall's face, up towards the axis),
		/// and its zone; its car is set once the cars are built
		private ElevatorPanel CallPanel(Part p, string name, Vector3 floorPoint, Vector3 d, int stop)
		{
			Quaternion upright = Quaternion.LookRotation(Vector3.up, -d);
			Bx(p.K("Panels", _m.White), floorPoint - d * 0.55f + Vector3.up * 0.25f, new Vector3(0.5f, 1.1f, 0.3f), upright);
			Bx(p.K("Screens", _m.Cyan), floorPoint - d * 0.95f + Vector3.up * 0.41f, new Vector3(0.36f, 0.2f, 0.02f), upright);
			GameObject zone = new GameObject(name) { layer = p.Root.gameObject.layer };
			zone.transform.SetParent(p.Root, false);
			zone.transform.localPosition = floorPoint - d * 1 + Vector3.up * 0.8f;
			zone.transform.localRotation = upright;
			BoxCollider box = zone.AddComponent<BoxCollider>();
			box.isTrigger = true;
			box.size = new Vector3(1.2f, 2, 1.4f);
			ElevatorPanel panel = zone.AddComponent<ElevatorPanel>();
			panel.stop = stop;
			return panel;
		}

		/// The axial tube from the lobby up to the seal with the despun dock: white, cyan handrails, lamps along it
		private void Tube()
		{
			Part p = new Part(this, "Axial Tube", _root);
			Kit white = p.K("Walls", _m.White);
			Kit solid = new Kit();
			Shell(white, LobbyY1, SealY, TubeRadius, TubeRadius, 20, true);
			Shell(solid, LobbyY1, SealY, TubeRadius, TubeRadius, 20, true);
			p.MeshCollider("Walls Collider", solid);
			Kit cyan = p.K("Handrails", _m.Cyan);
			for (int k = 0; k < 4; k++)
			{
				Vector3 d = Dir(Mathf.PI / 4 + k * Mathf.PI / 2);
				Strut(cyan, d * (TubeRadius - 0.3f) + Vector3.up * LobbyY1, d * (TubeRadius - 0.3f) + Vector3.up * SealY, 0.03f, d);
				for (float y = LobbyY1 + 4; y < SealY; y += 8)
				{
					Strut(p.K("Brackets", _m.White), d * (TubeRadius - 0.32f) + Vector3.up * y, d * TubeRadius + Vector3.up * y, 0.03f, Vector3.up);
				}
			}
			for (float y = LobbyY1 + 12; y < SealY - 4; y += 20)
			{
				LampWithFitting(p, Dir(0) * (TubeRadius - 0.02f) + Vector3.up * y, -Dir(0), Vector3.up, 9, 1);
			}
			// The seal's plate at the tube's top, round the dock's corridor
			Kit dark = p.K("Seal", _m.Dark);
			Annulus(dark, SealY, DockHalf * 1.45f, TubeRadius + 0.3f, 20, true);
			Annulus(dark, SealY - 0.02f, DockHalf * 1.45f, TubeRadius + 0.3f, 20, false);
			p.Flush();
		}

		/// The body round the tube, from the drum up to the seal: a white hull narrowing to a collar, with a band of blue
		/// glass and white mullions
		private void HubBody()
		{
			Part p = new Part(this, "Body", _root);
			Kit hull = p.K("Hull", _m.Hull);
			Shell(hull, DrumY1, -205, DrumRadius, 30, 48);
			Shell(hull, -205, -168, 30, 30, 48);
			Shell(hull, -168, -154, 30, 8, 48);
			Annulus(hull, -154, 4.6f, 8, 24, true);
			Kit dark = p.K("Collar", _m.Dark);
			Shell(dark, -154, SealY - 0.05f, 4.6f, 4.6f, 24);
			Annulus(dark, SealY - 0.05f, TubeRadius + 0.3f, 4.6f, 24, true);
			Kit glass = p.K("Windows", _m.BlueGlass);
			Shell(glass, -199, -174, 30.04f, 30.04f, 48);
			Kit white = p.K("Mullions", _m.White);
			for (int k = 0; k < 48; k += 2)
			{
				Vector3 d = Dir(2 * Mathf.PI * k / 48);
				Bx(white, d * 30.2f + Vector3.up * -186.5f, new Vector3(0.5f, 25, 0.4f), Quaternion.LookRotation(d, Vector3.up));
			}
			Shell(white, -200, -199, 30.25f, 30.25f, 48);
			Shell(white, -174, -173, 30.25f, 30.25f, 48);
			p.MeshCollider("Hull Collider", hull);
			p.Flush();
		}

		/// The neck from the drum down the axis to the solar array's mast, with collars along it
		private void Neck()
		{
			Part p = new Part(this, "Neck", _root);
			Kit hull = p.K("Hull", _m.Hull);
			Shell(hull, -252, DrumY0, 12, 22, 24);
			Shell(hull, NeckEnd, -252, 12, 12, 24);
			Annulus(hull, NeckEnd, 0, 12, 24, false);
			Kit white = p.K("Collars", _m.White);
			for (float y = -270; y > NeckEnd + 10; y -= 38)
			{
				Shell(white, y - 1, y + 1, 13.5f, 13.5f, 24);
				Annulus(white, y + 1, 12, 13.5f, 24, true);
				Annulus(white, y - 1, 12, 13.5f, 24, false);
			}
			p.MeshCollider("Hull Collider", hull);
			p.Flush();
		}

		// ---- directions in the habitat's space

		/// Outwards from the axis at an angle round it (x = cos, z = sin)
		private static Vector3 Dir(float angle) => new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));

		/// Along the ring at an angle, the way the angle grows
		private static Vector3 Tangent(float angle) => new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle));
	}
}
