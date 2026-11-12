using UnityEngine;

/// Tells the buildings' structure shader where night is (StructureWindows.hlsl's globals), for the body each camera is on:
/// the world kit's buildings are drawn with one shared material on Humble Abode and Fair Weather alike
/// (GeometryOutput.DefaultMaterial), so night can't be a property of that material, as it is of the landmarks' own. The
/// body is whichever surface the camera is nearest, a planet's or a ring's floor: buildings are only drawn near it.
public static class StructureNight
{
	private static readonly int CentreId = Shader.PropertyToID("_StructureCentre");
	private static readonly int AxisId = Shader.PropertyToID("_StructureAxis");
	private static readonly int ToSunId = Shader.PropertyToID("_StructureToSun");
	private static readonly int WorldToBodyId = Shader.PropertyToID("_StructureWorldToBody");

	private static GameWorld world;
	private static CelestialBody sun;
	private static CelestialBody[] bodies;
	private static SpinHabitat[] habitats;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Hook()
	{
		world = null;
		CameraEvents.PreCull -= Set;
		CameraEvents.PreCull += Set;
	}

	private static void Set(Camera cam)
	{
		GameWorld current = GameWorld.Current;
		if (current == null || current.Bodies == null)
		{
			return;
		}
		if (current != world)
		{
			Gather(current);
		}
		if (!sun)
		{
			return;
		}

		Vector3 eye = cam.transform.position;
		CelestialBody nearest = null;
		SpinHabitat ring = null;
		float best = float.PositiveInfinity;
		for (int i = 0; i < bodies.Length; i++)
		{
			CelestialBody body = bodies[i];
			if (!body || body == sun)
			{
				continue;
			}
			float distance;
			if (habitats[i])
			{
				// From a ring's floor: out of its radius, or past its rims along the axis
				Vector3 fromCentre = eye - body.transform.position;
				float axial = Vector3.Dot(fromCentre, habitats[i].Axis);
				float radial = (fromCentre - habitats[i].Axis * axial).magnitude;
				distance = Mathf.Max(Mathf.Abs(radial - habitats[i].floorRadius), Mathf.Abs(axial) - habitats[i].halfWidth);
			}
			else
			{
				distance = Vector3.Distance(eye, body.transform.position) - body.radius;
			}
			if (distance < best)
			{
				best = distance;
				nearest = body;
				ring = habitats[i];
			}
		}
		if (!nearest)
		{
			return;
		}

		Transform frame = nearest.transform;
		Vector3 centre = frame.position;
		Shader.SetGlobalVector(CentreId, new Vector4(centre.x, centre.y, centre.z, 1));
		Vector3 axis = ring ? ring.Axis : Vector3.zero;
		Shader.SetGlobalVector(AxisId, new Vector4(axis.x, axis.y, axis.z, ring ? 1 : 0));
		Shader.SetGlobalVector(ToSunId, (sun.transform.position - centre).normalized);
		Shader.SetGlobalMatrix(WorldToBodyId, Matrix4x4.TRS(centre, frame.rotation, Vector3.one).inverse);
	}

	private static void Gather(GameWorld current)
	{
		world = current;
		bodies = current.Bodies;
		habitats = new SpinHabitat[bodies.Length];
		sun = null;
		for (int i = 0; i < bodies.Length; i++)
		{
			if (!bodies[i])
			{
				continue;
			}
			if (bodies[i].bodyType == CelestialBody.BodyType.Sun)
			{
				sun = bodies[i];
			}
			habitats[i] = bodies[i].GetComponent<SpinHabitat>();
		}
	}
}
