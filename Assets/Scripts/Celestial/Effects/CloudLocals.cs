using System.Collections.Generic;
using UnityEngine;

/// Things in a planet's cloud layers that the cloud march has to know about, registered by whatever makes them:
/// - lamps whose light scatters in the clouds and haze round them, so a lamp shining into a cloud shows its beam
///   (Dreamcatcher's flood lights; Majeric, 2026-11-30: "when it's on the night side, there should be flood lights that
///   show the atmosphere"). On a gas giant's night side the clouds were drawn only where the sun lit them; a lamp's light
///   now counts too;
/// - rooms whose air isn't the cloud's (a station's pressurised rooms inside a cloud layer): the march starts where the
///   view leaves them, so no cloud or haze is drawn in a room the camera stands in.
/// CloudEffect hands each planet's cloud material the ones near that planet, every frame.
public static class CloudLocals
{
	public const int MaxLamps = 8;
	public const int MaxRooms = 16;

	public class Lamp
	{
		public Light Light;
		/// How far its light reaches into the cloud (m): further than its Light's range, which is for the solid things it lights
		public float Reach;
		/// How bright its light is in the cloud, against sunlight's 1
		public float Strength;
		/// The light's own intensity when fully on (LampFade brings it up from nothing)
		public float Full;
	}

	/// A box of air in a frame (a station's transform), centre and half size in the frame's own space
	public class Room
	{
		public Transform Frame;
		public Vector3 Centre;
		public Quaternion Rotation;
		public Vector3 Half;
	}

	public static readonly List<Lamp> Lamps = new();
	public static readonly List<Room> Rooms = new();

	private static readonly int NumLampsId = Shader.PropertyToID("numLamps");
	private static readonly int LampPosId = Shader.PropertyToID("lampPos");
	private static readonly int LampDirId = Shader.PropertyToID("lampDir");
	private static readonly int LampColourId = Shader.PropertyToID("lampColour");
	private static readonly int NumRoomsId = Shader.PropertyToID("numRooms");
	private static readonly int RoomCentreId = Shader.PropertyToID("roomCentre");
	private static readonly int RoomXId = Shader.PropertyToID("roomX");
	private static readonly int RoomYId = Shader.PropertyToID("roomY");
	private static readonly int RoomZId = Shader.PropertyToID("roomZ");

	private static readonly Vector4[] LampPos = new Vector4[MaxLamps];
	private static readonly Vector4[] LampDir = new Vector4[MaxLamps];
	private static readonly Vector4[] LampColour = new Vector4[MaxLamps];
	private static readonly Vector4[] RoomCentre = new Vector4[MaxRooms];
	private static readonly Vector4[] RoomX = new Vector4[MaxRooms];
	private static readonly Vector4[] RoomY = new Vector4[MaxRooms];
	private static readonly Vector4[] RoomZ = new Vector4[MaxRooms];

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Lamps.Clear();
		Rooms.Clear();
	}

	/// Fills a planet's cloud material with the lamps and rooms within two radii of it, in the planet's own space and
	/// in cloud units (unitsPerMetre)
	public static void Apply(Material material, Transform planet, float unitsPerMetre)
	{
		float near = 2 * 200 / unitsPerMetre;   // two planet radii, in metres (200 cloud units to a radius)
		int lamps = 0;
		foreach (Lamp lamp in Lamps)
		{
			if (lamps >= MaxLamps || lamp.Light == null || !lamp.Light.enabled || !lamp.Light.gameObject.activeInHierarchy)
			{
				continue;
			}
			Transform t = lamp.Light.transform;
			Vector3 local = planet.InverseTransformPoint(t.position);
			if (local.magnitude > near)
			{
				continue;
			}
			float level = lamp.Full > 0 ? Mathf.Clamp01(lamp.Light.intensity / lamp.Full) : 1;
			Color colour = LampFalloff.Authored(lamp.Light) * (lamp.Strength * level);
			float outer = lamp.Light.type == LightType.Spot ? Mathf.Cos(lamp.Light.spotAngle * 0.5f * Mathf.Deg2Rad) : -1;
			LampPos[lamps] = new Vector4(local.x * unitsPerMetre, local.y * unitsPerMetre, local.z * unitsPerMetre, lamp.Reach * unitsPerMetre);
			Vector3 dir = planet.InverseTransformDirection(t.forward).normalized;
			LampDir[lamps] = new Vector4(dir.x, dir.y, dir.z, outer);
			LampColour[lamps] = new Vector4(colour.r, colour.g, colour.b, 0);
			lamps++;
		}

		int rooms = 0;
		foreach (Room room in Rooms)
		{
			if (rooms >= MaxRooms || room.Frame == null || !room.Frame.gameObject.activeInHierarchy)
			{
				continue;
			}
			Vector3 centre = planet.InverseTransformPoint(room.Frame.TransformPoint(room.Centre));
			if (centre.magnitude > near)
			{
				continue;
			}
			Quaternion rotation = Quaternion.Inverse(planet.rotation) * room.Frame.rotation * room.Rotation;
			Vector3 x = rotation * Vector3.right;
			Vector3 y = rotation * Vector3.up;
			Vector3 z = rotation * Vector3.forward;
			RoomCentre[rooms] = centre * unitsPerMetre;
			RoomX[rooms] = new Vector4(x.x, x.y, x.z, room.Half.x * unitsPerMetre);
			RoomY[rooms] = new Vector4(y.x, y.y, y.z, room.Half.y * unitsPerMetre);
			RoomZ[rooms] = new Vector4(z.x, z.y, z.z, room.Half.z * unitsPerMetre);
			rooms++;
		}

		material.SetInt(NumLampsId, lamps);
		material.SetVectorArray(LampPosId, LampPos);
		material.SetVectorArray(LampDirId, LampDir);
		material.SetVectorArray(LampColourId, LampColour);
		material.SetInt(NumRoomsId, rooms);
		material.SetVectorArray(RoomCentreId, RoomCentre);
		material.SetVectorArray(RoomXId, RoomX);
		material.SetVectorArray(RoomYId, RoomY);
		material.SetVectorArray(RoomZId, RoomZ);
	}
}
