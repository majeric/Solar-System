using UnityEngine;

[ExecuteInEditMode]
public class OrbitDebugDisplay : MonoBehaviour
{
	public int numSteps = 1000;
	public float timeStep = 0.1f;
	public bool usePhysicsTimeStep;

	public bool relativeToBody;
	public CelestialBody centralBody;
	public float width = 100;
	public bool useThickLines;

	public int radiusMultipler = 1;
	
	private void Start()
	{
		if (Application.isPlaying)
		{
			HideOrbits();
		}
	}

	private void Update()
	{
		if (!Application.isPlaying)
		{
			DrawOrbits();
		}
	}

	private void OnValidate()
	{
		if (usePhysicsTimeStep)
		{
			timeStep = Universe.physicsTimeStep;
		}
	}

	private void DrawOrbits()
	{
		CelestialBody[] bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);
		VirtualBody[] virtualBodies = new VirtualBody[bodies.Length];
		Vector3[][] drawPoints = new Vector3[bodies.Length][];
		int referenceFrameIndex = 0;
		Vector3 referenceBodyInitialPosition = Vector3.zero;

		// Initialize virtual bodies (don't want to move the actual bodies)
		for (int i = 0; i < virtualBodies.Length; i++)
		{
			virtualBodies[i] = new VirtualBody(bodies[i]);
			drawPoints[i] = new Vector3[numSteps];

			if (bodies[i] == centralBody && relativeToBody)
			{
				referenceFrameIndex = i;
				referenceBodyInitialPosition = virtualBodies[i].Position;
			}
		}

		// Simulate
		for (int step = 0; step < numSteps; step++)
		{
			Vector3 referenceBodyPosition = relativeToBody ? virtualBodies[referenceFrameIndex].Position : Vector3.zero;
			// Update velocities
			for (int i = 0; i < virtualBodies.Length; i++)
			{
				virtualBodies[i].Velocity += CalculateAcceleration(i, virtualBodies) * timeStep;
			}

			// Update positions
			for (int i = 0; i < virtualBodies.Length; i++)
			{
				Vector3 newPos = virtualBodies[i].Position + virtualBodies[i].Velocity * timeStep;
				virtualBodies[i].Position = newPos;
				if (relativeToBody)
				{
					Vector3 referenceFrameOffset = referenceBodyPosition - referenceBodyInitialPosition;
					newPos -= referenceFrameOffset;
				}

				if (relativeToBody && i == referenceFrameIndex)
				{
					newPos = referenceBodyInitialPosition;
				}

				drawPoints[i][step] = newPos;
			}
		}

		// Draw paths
		for (int bodyIndex = 0; bodyIndex < virtualBodies.Length; bodyIndex++)
		{
			Color pathColour = bodies[bodyIndex].gameObject.GetComponentInChildren<MeshRenderer>().sharedMaterial.color; //

			if (useThickLines)
			{
				LineRenderer lineRenderer = bodies[bodyIndex].gameObject.GetComponentInChildren<LineRenderer>();
				lineRenderer.enabled = true;
				lineRenderer.positionCount = drawPoints[bodyIndex].Length;
				lineRenderer.SetPositions(drawPoints[bodyIndex]);
				lineRenderer.startColor = pathColour;
				lineRenderer.endColor = pathColour;
				lineRenderer.widthMultiplier = width;
			}
			else
			{
				for (int i = 0; i < drawPoints[bodyIndex].Length - 1; i++)
				{
					Debug.DrawLine(drawPoints[bodyIndex][i], drawPoints[bodyIndex][i + 1], pathColour);
				}

				// Hide renderer
				LineRenderer lineRenderer = bodies[bodyIndex].gameObject.GetComponentInChildren<LineRenderer>();
				if (lineRenderer)
				{
					lineRenderer.enabled = false;
				}
			}
		}
	}

	private Vector3 CalculateAcceleration(int i, VirtualBody[] virtualBodies)
	{
		Vector3 acceleration = Vector3.zero;
		for (int j = 0; j < virtualBodies.Length; j++)
		{
			if (i == j)
			{
				continue;
			}

			Vector3 forceDir = (virtualBodies[j].Position - virtualBodies[i].Position).normalized;
			float sqrDst = (virtualBodies[j].Position - virtualBodies[i].Position).sqrMagnitude;
			acceleration += forceDir * Universe.gravitationalConstant * virtualBodies[j].Mass / sqrDst;
		}

		return acceleration;
	}

	private void HideOrbits()
	{
		CelestialBody[] bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);

		// Draw paths
		foreach (CelestialBody t in bodies)
		{
			LineRenderer lineRenderer = t.gameObject.GetComponentInChildren<LineRenderer>();
			lineRenderer.positionCount = 0;
		}
	}

	private class VirtualBody
	{
		public readonly float Mass;
		public Vector3 Position;
		public Vector3 Velocity;

		public VirtualBody(CelestialBody body)
		{
			Position = body.transform.position;
			Velocity = body.initialVelocity;
			Mass = body.Mass;
		}
	}
}