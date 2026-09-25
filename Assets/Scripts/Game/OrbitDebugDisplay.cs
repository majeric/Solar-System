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
		var bodies = FindObjectsOfType<CelestialBody>();
		var virtualBodies = new VirtualBody[bodies.Length];
		var drawPoints = new Vector3[bodies.Length][];
		var referenceFrameIndex = 0;
		var referenceBodyInitialPosition = Vector3.zero;

		// Initialize virtual bodies (don't want to move the actual bodies)
		for (var i = 0; i < virtualBodies.Length; i++)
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
		for (var step = 0; step < numSteps; step++)
		{
			var referenceBodyPosition = relativeToBody ? virtualBodies[referenceFrameIndex].Position : Vector3.zero;
			// Update velocities
			for (var i = 0; i < virtualBodies.Length; i++)
			{
				virtualBodies[i].Velocity += CalculateAcceleration(i, virtualBodies) * timeStep;
			}

			// Update positions
			for (var i = 0; i < virtualBodies.Length; i++)
			{
				var newPos = virtualBodies[i].Position + virtualBodies[i].Velocity * timeStep;
				virtualBodies[i].Position = newPos;
				if (relativeToBody)
				{
					var referenceFrameOffset = referenceBodyPosition - referenceBodyInitialPosition;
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
		for (var bodyIndex = 0; bodyIndex < virtualBodies.Length; bodyIndex++)
		{
			var pathColour = bodies[bodyIndex].gameObject.GetComponentInChildren<MeshRenderer>().sharedMaterial.color; //

			if (useThickLines)
			{
				var lineRenderer = bodies[bodyIndex].gameObject.GetComponentInChildren<LineRenderer>();
				lineRenderer.enabled = true;
				lineRenderer.positionCount = drawPoints[bodyIndex].Length;
				lineRenderer.SetPositions(drawPoints[bodyIndex]);
				lineRenderer.startColor = pathColour;
				lineRenderer.endColor = pathColour;
				lineRenderer.widthMultiplier = width;
			}
			else
			{
				for (var i = 0; i < drawPoints[bodyIndex].Length - 1; i++)
				{
					Debug.DrawLine(drawPoints[bodyIndex][i], drawPoints[bodyIndex][i + 1], pathColour);
				}

				// Hide renderer
				var lineRenderer = bodies[bodyIndex].gameObject.GetComponentInChildren<LineRenderer>();
				if (lineRenderer)
				{
					lineRenderer.enabled = false;
				}
			}
		}
	}

	private Vector3 CalculateAcceleration(int i, VirtualBody[] virtualBodies)
	{
		var acceleration = Vector3.zero;
		for (var j = 0; j < virtualBodies.Length; j++)
		{
			if (i == j)
			{
				continue;
			}

			var forceDir = (virtualBodies[j].Position - virtualBodies[i].Position).normalized;
			var sqrDst = (virtualBodies[j].Position - virtualBodies[i].Position).sqrMagnitude;
			acceleration += forceDir * Universe.gravitationalConstant * virtualBodies[j].Mass / sqrDst;
		}

		return acceleration;
	}

	private void HideOrbits()
	{
		var bodies = FindObjectsOfType<CelestialBody>();

		// Draw paths
		foreach (var t in bodies)
		{
			var lineRenderer = t.gameObject.GetComponentInChildren<LineRenderer>();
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