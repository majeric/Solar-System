using UnityEngine;
using Kit = SpaceElevator.Kit;

namespace FairWeather
{
	/// The despun dock's build: the corridor from the seal up to the airlock's wall, white with cyan handrails and lamps;
	/// outside, a white module narrowing to a nose round the airlock, a dark bearing ring at the seal, red and green
	/// navigation lights; and the airlock's port, facing up the axis
	public partial class FairWeatherHub
	{
		private const float DockRadius = 10, DockNoseY = -134;

		/// Built at the world's origin, square, so its colliders' places on its body are exact, then put with the station
		/// (in a preview, a child of the habitat, unturned)
		private void BuildDock()
		{
			GameObject go = new GameObject("Fair Weather Dock") { layer = gameObject.layer };
			if (_preview)
			{
				go.transform.SetParent(transform, false);
			}
			Transform root = go.transform;

			Part p = new Part(this, "Corridor", root);
			float length = PortY - SealY;
			const float span = 2 * DockHalf;
			Wall(p, new Vector3(DockHalf, SealY, -DockHalf - T), Vector3.up, Vector3.forward, Vector3.right, length, span + 2 * T, _m.White);
			Wall(p, new Vector3(-DockHalf, SealY, -DockHalf - T), Vector3.up, Vector3.forward, Vector3.left, length, span + 2 * T, _m.White);
			Wall(p, new Vector3(-DockHalf, SealY, DockHalf), Vector3.up, Vector3.right, Vector3.forward, length, span, _m.White);
			Wall(p, new Vector3(-DockHalf, SealY, -DockHalf), Vector3.up, Vector3.right, Vector3.back, length, span, _m.White);
			Kit cyan = p.K("Handrails", _m.Cyan);
			foreach (float sx in new[] { -1f, 1f })
			{
				foreach (float sz in new[] { -1f, 1f })
				{
					Vector3 c = new Vector3(sx * (DockHalf - 0.25f), 0, sz * (DockHalf - 0.25f));
					Strut(cyan, c + Vector3.up * (SealY + 0.5f), c + Vector3.up * (PortY - 0.5f), 0.03f, Vector3.right);
				}
			}
			for (float y = SealY + 7; y < PortY - 3; y += 14)
			{
				LampWithFitting(p, new Vector3(DockHalf - 0.02f, y, 0), Vector3.left, Vector3.up, 8, 1);
			}

			// The airlock's wall at the corridor's end, with the round opening the collar slides out through
			Vector3 wallCentre = new Vector3(0, PortY, 0);
			Kit white = p.K("Walls", _m.White);
			Kit solid = new Kit();
			SpaceElevator.RoundHoledWall(white, wallCentre, Vector3.right, Vector3.forward, Vector3.up, DockHalf + T, DockHalf + T, DockHalf + T, AirlockPort.OpeningRadius, 0.1f, AirlockPort.FlangeSides);
			SpaceElevator.RoundHoledWall(solid, wallCentre, Vector3.right, Vector3.forward, Vector3.up, DockHalf + T, DockHalf + T, DockHalf + T, AirlockPort.OpeningRadius, 0.1f);
			p.MeshCollider("End Wall Collider", solid);
			p.Flush();

			// Outside: the module, its bearing ring at the seal, the nose round the airlock, its lights
			Part o = new Part(this, "Module", root);
			Kit hull = o.K("Hull", _m.Hull);
			Shell(hull, SealY + 0.05f, DockNoseY, DockRadius, DockRadius, 32);
			Annulus(hull, SealY + 0.05f, DockHalf * 1.45f, DockRadius, 32, false);
			Shell(hull, DockNoseY, PortY - 2, DockRadius, 3.4f, 32);
			Shell(hull, PortY - 2, PortY - 0.06f, 3.4f, 3.4f, 32);
			Annulus(hull, PortY - 0.06f, DockHalf + T + 0.05f, 3.4f, 32, true);
			Kit dark = o.K("Bearing", _m.Dark);
			Shell(dark, SealY + 0.05f, SealY + 1.6f, DockRadius + 0.2f, DockRadius + 0.2f, 32);
			Kit glass = o.K("Windows", _m.BlueGlass);
			Shell(glass, SealY + 4, DockNoseY - 3, DockRadius + 0.02f, DockRadius + 0.02f, 32);
			Bx(o.K("Red Light", _m.Red), new Vector3(DockRadius + 0.1f, DockNoseY - 1, 0), new Vector3(0.3f, 0.6f, 0.6f), Quaternion.identity);
			Bx(o.K("Green Light", _m.Green), new Vector3(-DockRadius - 0.1f, DockNoseY - 1, 0), new Vector3(0.3f, 0.6f, 0.6f), Quaternion.identity);
			// Floodlights on the nose, lighting a ship's tail as it comes in
			foreach (float s in new[] { -1f, 1f })
			{
				Vector3 at = new Vector3(0, PortY - 0.06f, s * 2.8f);
				LampWithFitting(o, at, Vector3.up, Vector3.right, 16, 1.5f);
			}
			o.MeshCollider("Hull Collider", hull);
			o.Flush();

			_dock = go.AddComponent<FairWeatherDock>();
			if (_preview)
			{
				_dock.Setup(this, null, null);
				return;
			}

			GameObject portObject = new GameObject("Airlock Port") { layer = gameObject.layer };
			portObject.transform.SetParent(root, false);
			portObject.transform.localPosition = wallCentre;
			Quaternion portTurn = Quaternion.LookRotation(Vector3.up, Vector3.forward);
			portObject.transform.localRotation = portTurn;
			AirlockPort port = portObject.AddComponent<AirlockPort>();
			port.portName = "Fair Weather's airlock";
			port.Setup(_dock, wallCentre, portTurn, _m.White, _m.Glass, _m.Dark);
			// The corridor's air, and the lobby's and the tube's (round the axis, so the same whichever way they turn)
			port.AddInteriorBox(new Vector3(0, (SealY + PortY) / 2, 0), Quaternion.identity, new Vector3(DockHalf, length / 2, DockHalf));
			port.AddInteriorCylinder(new Vector3(0, LobbyY0, 0), Vector3.up, TopFloor, LobbyY1 - LobbyY0);
			port.AddInteriorCylinder(new Vector3(0, LobbyY1, 0), Vector3.up, TubeRadius, SealY - LobbyY1);

			Rigidbody rb = go.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.useGravity = false;
			rb.interpolation = RigidbodyInterpolation.Interpolate;
			_dock.Setup(this, rb, port);
			EndlessManager endless = FindAnyObjectByType<EndlessManager>();
			if (endless)
			{
				endless.AddPhysicsObject(go.transform);
			}
		}
	}
}
