using System;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Asteroids
{
	/// The asteroid belt, between Humble Abode and Cyclops. The rocks aren't n-body bodies: each follows a fixed Kepler
	/// orbit round the sun (AsteroidOrbit), a function of time, so tens of thousands of them cost no physics. Every frame
	/// a compute shader (AsteroidBelt.compute) works out where each one is and sorts it by how big it looks: a detailed
	/// mesh, a coarse mesh, or a lit dot far away; the GPU then draws each pile with one indirect instanced draw
	/// (Graphics.RenderMeshIndirect). The placing is done for each camera as it's about to draw (CameraEvents.PreCull): the
	/// game camera and its split far camera (which share one placing), a review copy of the game camera anywhere in the
	/// system, and the Scene view each see the rocks sized and culled for themselves. Behind the rocks, a faint sunlit
	/// glow is ray-marched through the belt's volume (AsteroidBeltGlow.shader), so from afar the belt reads as a band
	/// across the sky, not as more stars. Round the camera, inside the belt, a cube of gravel drifts with the rocks'
	/// local flow. The rocks are window dressing, all smaller than the ship; only the handful near the ship or the
	/// astronaut become real objects with colliders (AsteroidProxies), from the same orbits, so they can be bumped into.
	/// The few hills, one at the heart of each of the first families, are proper small bodies built the way Tumbling
	/// Bean is, carried along their orbits the same way (AsteroidHills): they're what's landed on and flown to.
	///
	/// Everything is worked out relative to the sun's current position, never cached in world space, so the floating
	/// origin (EndlessManager) can move the world under it at any time. The belt isn't a CelestialBody: the HUD and the
	/// charts don't see it. Made at load when the scene has an n-body simulation, like the companion star.
	[DefaultExecutionOrder(1000)]   // physics step after the n-body simulation's, drawing after the cameras have moved
	public class AsteroidBelt : MonoBehaviour
	{
		public AsteroidBeltSettings settings = new();

		public static AsteroidBelt Instance { get; private set; }

		/// The belt's clock: seconds of simulated time since the belt was made, advanced one physics step at a time. It's
		/// the one place the rocks' time comes from, so a step-count clock (for multiplayer) can replace it here alone.
		public static double SimTime { get; private set; }

		/// The time warp passed this much time on rails (TimeWarp): the rocks' clock moves on with it
		public static void Skip(double seconds) => SimTime += seconds;

		/// The time the current frame shows: the rigidbodies are interpolated between their last two physics poses,
		/// so the drawn rocks are placed at the same moment, or they'd shake against the ship by a step's worth of their
		/// orbital speed (3 m at 340 m/s)
		public static double RenderTime { get; private set; }

		public AsteroidOrbit[] Orbits { get; private set; }
		public AsteroidMeshes.Rock[] RockMeshes { get; private set; }
		public AsteroidProxies Proxies { get; private set; }
		public AsteroidHills Hills { get; private set; }
		public CelestialBody Sun => _sun;

		/// Where the gaps are (semi-major axes, m), from the resonances with the planet outside the belt
		public double[] Gaps { get; private set; } = Array.Empty<double>();

		internal static readonly int TintId = Shader.PropertyToID("_Tint");
		private static readonly int SunPositionId = Shader.PropertyToID("_AsteroidSunPosition");
		private static readonly int SunColourId = Shader.PropertyToID("_AsteroidSunColour");
		private static readonly int InstancesId = Shader.PropertyToID("_Instances");
		private static readonly int InstanceOffsetId = Shader.PropertyToID("_InstanceOffset");
		private static readonly int MinPixelsId = Shader.PropertyToID("_MinPixels");
		private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
		private static readonly int DotGrowthId = Shader.PropertyToID("_DotGrowth");
		private static readonly int DotHaloId = Shader.PropertyToID("_DotHalo");
		private static readonly int DotSoftnessId = Shader.PropertyToID("_DotSoftness");
		private static readonly int ResolvePixelsId = Shader.PropertyToID("_ResolvePixels");

		private static readonly int GlowExId = Shader.PropertyToID("_GlowEx");
		private static readonly int GlowEyId = Shader.PropertyToID("_GlowEy");
		private static readonly int GlowNormalId = Shader.PropertyToID("_GlowNormal");
		private static readonly int GlowShapeId = Shader.PropertyToID("_GlowShape");
		private static readonly int GlowBoundsId = Shader.PropertyToID("_GlowBounds");
		private static readonly int GlowGapsId = Shader.PropertyToID("_GlowGaps");
		private static readonly int GlowGapWidthsId = Shader.PropertyToID("_GlowGapWidths");
		private static readonly int GlowGapDepthsId = Shader.PropertyToID("_GlowGapDepths");
		private static readonly int GlowLightId = Shader.PropertyToID("_GlowLight");
		private static readonly int GlowAlbedoId = Shader.PropertyToID("_GlowAlbedo");
		private static readonly int GlowFadeId = Shader.PropertyToID("_GlowFade");
		private static readonly int GlowNoiseId = Shader.PropertyToID("_GlowNoise");

		private static readonly int OrbitsId = Shader.PropertyToID("_Orbits");
		private static readonly int PhasesId = Shader.PropertyToID("_Phases");
		private static readonly int HiddenId = Shader.PropertyToID("_Hidden");
		private static readonly int PlacedId = Shader.PropertyToID("_Placed");
		private static readonly int PileOfId = Shader.PropertyToID("_PileOf");
		private static readonly int PlacedInId = Shader.PropertyToID("_PlacedIn");
		private static readonly int PileOfInId = Shader.PropertyToID("_PileOfIn");
		private static readonly int OutId = Shader.PropertyToID("_Out");
		private static readonly int PileId = Shader.PropertyToID("_Pile");
		private static readonly int RockCountId = Shader.PropertyToID("_RockCount");
		private static readonly int GravelCountId = Shader.PropertyToID("_GravelCount");
		private static readonly int VariantsId = Shader.PropertyToID("_Variants");
		private static readonly int DtId = Shader.PropertyToID("_Dt");
		private static readonly int SunWorldId = Shader.PropertyToID("_SunWorld");
		private static readonly int CameraWorldId = Shader.PropertyToID("_CameraWorld");
		private static readonly int PixelsPerRadianId = Shader.PropertyToID("_PixelsPerRadian");
		private static readonly int DetailPixelsId = Shader.PropertyToID("_DetailPixels");
		private static readonly int ImpostorPixelsId = Shader.PropertyToID("_ImpostorPixels");
		private static readonly int ImpostorMinPixelsId = Shader.PropertyToID("_ImpostorMinPixels");
		private static readonly int MinCoverageId = Shader.PropertyToID("_MinCoverage");
		private static readonly int MaxDistanceId = Shader.PropertyToID("_MaxDistance");
		private static readonly int CullId = Shader.PropertyToID("_Cull");
		private static readonly int PlanesId = Shader.PropertyToID("_Planes");
		private static readonly int GravelCellId = Shader.PropertyToID("_GravelCell");
		private static readonly int GravelDensityId = Shader.PropertyToID("_GravelDensity");
		private static readonly int GravelOffsetId = Shader.PropertyToID("_GravelOffset");
		private static readonly int GravelRadiusId = Shader.PropertyToID("_GravelRadius");
		private static readonly int GravelTimeId = Shader.PropertyToID("_GravelTime");

		/// The angles that grow with time (each rock's place round its orbit and its spin) are rebased this often, in
		/// double precision on the CPU. The GPU only adds the time since: in float, an hour's worth of mean motion would
		/// be out by a couple of metres at the belt's radius
		private const double EpochLength = 20;
		private const int ThreadGroupSize = 64;

		private CelestialBody _sun;
		private Light _sunLight;
		private SunShadowCaster _sunCaster;
		private double _mu;
		private Vector3d _ex, _ey, _normal;   // the belt's plane: two axes in it, and its normal (prograde)

		private ComputeShader _compute;
		private int _rocksKernel, _gravelKernel, _gatherKernel;
		private GraphicsBuffer _orbitBuffer, _phaseBuffer, _hiddenBuffer, _placedBuffer, _pileOfBuffer, _argsBuffer;
		private GraphicsBuffer[] _piles;   // one append buffer per pile, read by its draw
		private GraphicsBuffer.IndirectDrawIndexedArgs[] _args;
		private Vector2[] _phases;
		private uint[] _hidden;
		private int _variants, _meshCapacity, _buckets, _gravelCount;
		private Mesh _quad;
		private Material _rockMaterial, _dotMaterial, _proxyMaterial, _glowMaterial;
		private RenderParams[] _params;
		private RenderParams _glowParams;
		private Color _albedo;

		// This frame's state, shared by every camera's placing (set in LateUpdate)
		private bool _frameReady;
		private Vector3 _sunWorld;
		private float _dt;

		// What the buffers hold now: the last placing's camera, so a second camera in the same place (the split's far
		// camera, drawn first, and then the near one) reuses it
		private double _placedTime = double.NaN;
		private Vector3 _placedPosition;
		private Quaternion _placedRotation;
		private float _placedFov, _placedAspect;
		private int _placedHeight;
		private Mesh[] _bucketMeshes;
		private double _epoch = double.NaN;
		private Vector3d _gravelOrigin;
		private bool _gravelStarted;
		private readonly Plane[] _planes = new Plane[6];
		private readonly Vector4[] _planeVectors = new Vector4[4];
		private bool _ready;

		// What the last placement used, for DebugDump
		private int _placements, _lastPlacedFrame = -1, _framesWithoutCamera;
		private string _lastCamera = "none";
		private Vector3 _lastSunWorld, _lastCameraWorld;
		private float _lastPixelsPerRadian, _lastGravelDensity, _lastDt;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			SceneOptions options = SceneOptions.Current;
			if (options && !options.asteroidBelt)
			{
				return;
			}
			if (FindFirstObjectByType<NBodySimulation>() && !FindFirstObjectByType<AsteroidBelt>())
			{
				new GameObject("Asteroid Belt").AddComponent<AsteroidBelt>();
			}
		}

		private void Start()
		{
			Instance = this;
			SimTime = 0;
			RenderTime = 0;

			foreach (CelestialBody body in NBodySimulation.Bodies)
			{
				if (body.bodyType == CelestialBody.BodyType.Sun)
				{
					_sun = body;
				}
			}

			if (!_sun)
			{
				enabled = false;
				return;
			}

			if (!SystemInfo.supportsComputeShaders || !SystemInfo.supportsIndirectArgumentsBuffer)
			{
				Debug.LogWarning("Asteroid belt: this GPU can't place the rocks (no compute shaders or indirect draws)");
				enabled = false;
				return;
			}

			_compute = Resources.Load<ComputeShader>("Asteroids/AsteroidBelt");
			Shader rockShader = Resources.Load<Shader>("Asteroids/Asteroid");
			if (!rockShader)
			{
				rockShader = Shader.Find("Celestial/Asteroid");
			}
			Shader dotShader = Resources.Load<Shader>("Asteroids/AsteroidImpostor");
			if (!dotShader)
			{
				dotShader = Shader.Find("Celestial/Asteroid Impostor");
			}
			Shader nearShader = Resources.Load<Shader>("Asteroids/AsteroidNear");
			if (!nearShader)
			{
				nearShader = Shader.Find("Celestial/Asteroid Near");
			}
			// The glow is optional: without its shader the belt still draws, just without the band
			Shader glowShader = Resources.Load<Shader>("Asteroids/AsteroidBeltGlow");
			if (!glowShader)
			{
				glowShader = Shader.Find("Celestial/Asteroid Belt Glow");
			}
			if (glowShader && glowShader.isSupported)
			{
				_glowMaterial = new Material(glowShader) { name = "Asteroid belt glow", hideFlags = HideFlags.DontSave };
			}
			else
			{
				Debug.LogWarning("Asteroid belt: the glow's shader is missing or unsupported (Resources/Asteroids/AsteroidBeltGlow)");
			}
			if (!_compute || !rockShader || !dotShader || !nearShader)
			{
				Debug.LogWarning("Asteroid belt: its compute shader or shaders are missing (Resources/Asteroids)");
				enabled = false;
				return;
			}

			SunShadowCaster shadowCaster = _sun.GetComponentInChildren<SunShadowCaster>(true);
			if (shadowCaster)
			{
				_sunLight = shadowCaster.GetComponent<Light>();
				_sunCaster = shadowCaster;
			}
			_mu = Gravity.Mu((double)_sun.Mass);

			FindPlane();
			Gaps = ResonanceGaps();
			Generate();
			CheckClearance();
			BuildMeshes();
			CreateGpuState(rockShader, dotShader, nearShader);
			_albedo = MeanColour();
			Proxies = new AsteroidProxies(this, _proxyMaterial);
			Hills = new AsteroidHills(this);
			_ready = true;
		}

		private void OnEnable()
		{
			CameraEvents.PreCull += OnCameraPreCull;
		}

		private void OnDisable()
		{
			CameraEvents.PreCull -= OnCameraPreCull;
		}

		// ---- the belt's layout

		/// The planets' plane, from the heaviest planet's orbit round the sun (as the companion star finds it)
		private void FindPlane()
		{
			CelestialBody reference = null;
			foreach (CelestialBody body in NBodySimulation.Bodies)
			{
				if (body.bodyType == CelestialBody.BodyType.Planet && (!reference || body.Mass > reference.Mass))
				{
					reference = body;
				}
			}

			Vector3 normal = Vector3.forward;
			if (reference)
			{
				Vector3 h = Vector3.Cross(reference.Position - _sun.Position, reference.Velocity - _sun.Velocity);
				if (h.sqrMagnitude > 0)
				{
					normal = h.normalized;
				}
			}

			Vector3 axis = Mathf.Abs(normal.x) < 0.6f ? Vector3.right : Vector3.up;
			Vector3 ex = Vector3.ProjectOnPlane(axis, normal).normalized;
			_normal = new Vector3d(normal);
			_ex = new Vector3d(ex);
			_ey = new Vector3d(Vector3.Cross(normal, ex));   // so a rock going from ex towards ey goes round the way the planets do
		}

		/// Kirkwood gaps: a rock whose period is a simple fraction of the big planet's gets the same tug at the same place
		/// orbit after orbit, and in the real belt those orbits have been emptied. The rocks here don't feel the planets
		/// (fixed orbits), so the gaps are put in by hand where they'd be: a = a_planet * (q/p)^(2/3) for a p:q resonance.
		private double[] ResonanceGaps()
		{
			CelestialBody planet = null;
			foreach (CelestialBody body in NBodySimulation.Bodies)
			{
				if (body.bodyName == settings.resonanceBody)
				{
					planet = body;
				}
			}

			if (!planet || settings.resonances == null)
			{
				return Array.Empty<double>();
			}
			Vector3d r = (planet.SimPosition - _sun.SimPosition);
			Vector3d v = (planet.SimVelocity - _sun.SimVelocity);
			double mu = Gravity.Mu((double)_sun.Mass + planet.Mass);
			double a = 1 / (2 / Math.Sqrt(r.SqrMagnitude) - v.SqrMagnitude / mu);
			if (a <= 0 || double.IsNaN(a))
			{
				return Array.Empty<double>();
			}

			double[] gaps = new double[settings.resonances.Length];
			for (int k = 0; k < gaps.Length; k++)
			{
				Vector2Int res = settings.resonances[k];
				gaps[k] = res.x > 0 ? a * Math.Pow((double)res.y / res.x, 2.0 / 3.0) : 0;
			}

			return gaps;
		}

		/// How crowded the belt is at a distance from the sun, 0..1: soft edges, and the gaps
		public double Density(double a)
		{
			AsteroidBeltSettings s = settings;
			double d = Smooth((a - (s.innerRadius - s.edgeWidth)) / (2 * s.edgeWidth)) * Smooth((s.outerRadius + s.edgeWidth - a) / (2 * s.edgeWidth));
			foreach (double gap in Gaps)
			{
				double x = (a - gap) / s.gapHalfWidth;
				d *= 1 - s.gapDepth * Math.Exp(-x * x);
			}

			return d;
		}

		private static double Smooth(double x)
		{
			x = Math.Clamp(x, 0, 1);
			return x * x * (3 - 2 * x);
		}

		private struct Clump
		{
			public double a, lambda, radius;
			public (double x, double y) e, i;
			public Color colour;
		}

		/// Lays out every rock's orbit. Two kinds: loose rocks, each on its own orbit, and families (clumps). A family's
		/// rocks all share one semi-major axis, so one period, and differ only in eccentricity, tilt and place: relative
		/// to the family's centre each then circles on a small epicycle once an orbit, so a clump holds together for ever
		/// instead of shearing out along the orbit. The first few families have a hill at their heart: the first rocks
		/// laid out, which AsteroidHills then builds as bodies.
		private void Generate()
		{
			AsteroidBeltSettings s = settings;
			Random random = new Random(s.seed);
			int count = Mathf.Max(1, s.rockCount);
			AsteroidOrbit[] orbits = new AsteroidOrbit[count];
			_variants = Mathf.Clamp(s.meshVariants, 1, 8);

			Clump[] clumps = new Clump[Mathf.Max(0, s.clumpCount)];
			for (int c = 0; c < clumps.Length; c++)
			{
				clumps[c] = new Clump
				{
					a = SampleSemiMajorAxis(random),
					// Kept clear of the cap, so the family's spread round it isn't clipped (which would shift its rocks)
					e = Rayleigh(random, s.eccentricitySpread, s.maxEccentricity * 0.6),
					i = Rayleigh(random, s.inclinationSpread, 0.2),
					lambda = random.NextDouble() * AsteroidOrbit.TwoPi,
					radius = Mathf.Lerp(s.clumpRadius.x, s.clumpRadius.y, (float)random.NextDouble()),
					colour = PickColour(random),
				};
			}

			int index = 0;
			int hills = Mathf.Min(s.hills, clumps.Length, count);
			float[] hillRadii = new float[clumps.Length];
			for (; index < hills; index++)
			{
				Clump c = clumps[index];
				float radius = Mathf.Lerp(s.hillRadius.x, s.hillRadius.y, (float)random.NextDouble());
				hillRadii[index] = radius;
				orbits[index] = MakeRock(index, c.a, c.e, c.i, c.lambda, radius, Jitter(c.colour, random), random);
			}

			for (; index < count; index++)
			{
				if (clumps.Length > 0 && random.NextDouble() < s.clumpShare)
				{
					// Some families are much bigger than others
					int k = (int)(Math.Pow(random.NextDouble(), 1.8) * clumps.Length);
					Clump c = clumps[k];
					double spread = c.radius / c.a;
					(double x, double y) de = Disc(random);
					(double x, double y) di = Disc(random);
					double alongTrack = Gaussian(random) * spread;
					if (hillRadii[k] > 0)
					{
						// Round a hill, the rubble keeps its distance: each rock's epicycle round the hill is an ellipse a*de
						// across and twice that along the orbit, centred on the hill when the rock shares its mean longitude,
						// so its eccentricity offset is kept to at least 1.8 hill radii and it stays nearly level with the hill
						double length = Math.Sqrt(de.x * de.x + de.y * de.y) + 1e-9;
						double offset = 1.8 * hillRadii[k] / c.a + length * spread;
						de = (de.x / length * offset / spread, de.y / length * offset / spread);
						alongTrack *= 0.15;
					}

					(double, double) e = (c.e.x + de.x * spread, c.e.y + de.y * spread);
					(double, double) inc = (c.i.x + di.x * spread * 0.5, c.i.y + di.y * spread * 0.5);
					orbits[index] = MakeRock(index, c.a, e, inc, c.lambda + alongTrack, SampleRadius(random), Jitter(c.colour, random), random);
				}
				else
				{
					orbits[index] = MakeRock(index, SampleSemiMajorAxis(random), Rayleigh(random, s.eccentricitySpread, s.maxEccentricity),
						Rayleigh(random, s.inclinationSpread, 0.2), random.NextDouble() * AsteroidOrbit.TwoPi, SampleRadius(random),
						Jitter(PickColour(random), random), random);
				}
			}

			Orbits = orbits;
		}

		/// Whether the belt keeps clear of the planets: the rocks' actual reach from the sun (periapsis to apoapsis) against
		/// each planet family's. A family is a body orbiting the sun with everything that orbits it (moons, a binary
		/// partner: OrbitHierarchy), taken as one mass at its centre of mass, since a twin's own path round the sun swings
		/// wildly as it circles its partner. Its reach is its orbit round the sun, from where it is and how it moves now,
		/// widened by its Hill sphere (the region its own gravity rules). The orbits aren't circles: the scene's velocities
		/// were set for circles round a fixed sun, and the sun moves. Logged once at the start; a warning if anything overlaps.
		private void CheckClearance()
		{
			double lowest = double.MaxValue, highest = 0;
			foreach (AsteroidOrbit o in Orbits)
			{
				lowest = Math.Min(lowest, o.a * (1 - o.e) - o.radius);
				highest = Math.Max(highest, o.a * (1 + o.e) + o.radius);
			}

			StringBuilder text = new StringBuilder($"Asteroid belt: {Orbits.Length:N0} rocks between {lowest / 1000:N0} and {highest / 1000:N0} km from the sun");
			bool clear = true;

			CelestialBody[] bodies = NBodySimulation.Bodies;
			float[] masses = new float[bodies.Length];
			Vector3[] positions = new Vector3[bodies.Length];
			for (int i = 0; i < bodies.Length; i++)
			{
				masses[i] = bodies[i].Mass;
				positions[i] = bodies[i].SimPosition.ToVector3();
			}

			int[] primaries = OrbitHierarchy.FindPrimaries(masses, positions);
			int sunIndex = Array.IndexOf(bodies, _sun);
			for (int head = 0; head < bodies.Length; head++)
			{
				// Each body directly orbiting the sun heads a family (skipping the companion star)
				if (primaries[head] != sunIndex || bodies[head].bodyType is CelestialBody.BodyType.Sun or CelestialBody.BodyType.Star)
				{
					continue;
				}

				double mass = 0;
				Vector3d r = new Vector3d();
				Vector3d v = new Vector3d();
				StringBuilder members = new StringBuilder();
				for (int i = 0; i < bodies.Length; i++)
				{
					int top = i;
					while (primaries[top] >= 0 && primaries[top] != sunIndex)
					{
						top = primaries[top];
					}
					if (top != head)
					{
						continue;
					}
					mass += bodies[i].Mass;
					r += (bodies[i].SimPosition - _sun.SimPosition) * bodies[i].Mass;
					v += (bodies[i].SimVelocity - _sun.SimVelocity) * bodies[i].Mass;
					if (i != head)
					{
						members.Append(members.Length > 0 ? ", " : " with ").Append(bodies[i].bodyName);
					}
				}

				r /= mass;
				v /= mass;
				double mu = Gravity.Mu(_sun.Mass + mass);
				double distance = Math.Sqrt(r.SqrMagnitude);
				double a = 1 / (2 / distance - v.SqrMagnitude / mu);
				if (a <= 0 || double.IsNaN(a))
				{
					continue;
				}
				double hx = r.y * v.z - r.z * v.y;
				double hy = r.z * v.x - r.x * v.z;
				double hz = r.x * v.y - r.y * v.x;
				double e = Math.Sqrt(Math.Max(0, 1 - (hx * hx + hy * hy + hz * hz) / (mu * a)));
				double near = a * (1 - e);
				double far = a * (1 + e);
				double hill = near * Math.Pow(mass / (3.0 * _sun.Mass), 1.0 / 3.0);
				bool overlaps = far + hill > lowest && near - hill < highest;
				clear &= !overlaps;
				text.Append($"; {bodies[head].bodyName}{members} {near / 1000:N0}-{far / 1000:N0} km, Hill sphere {hill / 1000:N0} km{(overlaps ? " (OVERLAPS THE BELT)" : "")}");
			}

			Clearance = text.ToString();
			if (clear)
			{
				Debug.Log(Clearance);
			}
			else
			{
				Debug.LogWarning(Clearance);
			}
		}

		/// The belt's reach against the planets', worked out at the start (see CheckClearance)
		public string Clearance { get; private set; } = "";

		/// One rock from its orbit in "vector" form (eccentricity and inclination as 2D vectors, which add sensibly for
		/// small values) and its mean longitude
		private AsteroidOrbit MakeRock(int index, double a, (double x, double y) eVector, (double x, double y) iVector, double lambda,
			float radius, Color tint, Random random)
		{
			AsteroidBeltSettings s = settings;
			double e = Math.Min(Math.Sqrt(eVector.x * eVector.x + eVector.y * eVector.y), s.maxEccentricity);
			double periapsisLongitude = Math.Atan2(eVector.y, eVector.x);
			double inclination = Math.Sqrt(iVector.x * iVector.x + iVector.y * iVector.y);
			double node = Math.Atan2(iVector.y, iVector.x);
			double argument = periapsisLongitude - node;

			// The ellipse's axes in the belt's plane (the textbook perifocal frame), then in world space
			double cO = Math.Cos(node), sO = Math.Sin(node), cw = Math.Cos(argument), sw = Math.Sin(argument), ci = Math.Cos(inclination), si = Math.Sin(inclination);
			Vector3d p = _ex * (cO * cw - sO * sw * ci) + _ey * (sO * cw + cO * sw * ci) + _normal * (sw * si);
			Vector3d q = _ex * (-cO * sw - sO * cw * ci) + _ey * (-sO * sw + cO * cw * ci) + _normal * (cw * si);

			float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
			int spinSign = random.NextDouble() < 0.5 ? -1 : 1;
			return new AsteroidOrbit
			{
				a = a,
				e = e,
				n = Math.Sqrt(_mu / (a * a * a)),
				meanAnomaly0 = AsteroidOrbit.Wrap(lambda - periapsisLongitude),
				lambda0 = AsteroidOrbit.Wrap(lambda),
				sinI = si,
				p = p,
				q = q,
				spinAxis = RandomDirection(random),
				// Small rocks tumble, big ones turn slowly: the surface never moves faster than 3 m/s, so one can be landed on
				spinRate = spinSign * Range(0.2f, 1) * Mathf.Min(0.3f, 3 / radius),
				spin0 = random.NextDouble() * AsteroidOrbit.TwoPi,
				baseRotation = RandomRotation(random),
				stretch = new Vector3(1, Range(0.65f, 1), Range(0.5f, 0.95f)),
				radius = radius,
				variant = index % _variants,
				tint = tint,
			};
		}

		private double SampleSemiMajorAxis(Random random)
		{
			AsteroidBeltSettings s = settings;
			float low = s.innerRadius - s.edgeWidth * 2;
			float high = s.outerRadius + s.edgeWidth * 2;
			for (int tries = 0; tries < 1000; tries++)
			{
				double a = low + random.NextDouble() * (high - low);
				if (random.NextDouble() < Density(a))
				{
					return a;
				}
			}

			return (s.innerRadius + s.outerRadius) * 0.5;
		}

		/// Sizes on a power law, many small and few large (N(&gt;r) falls as r^-slope); a few boulders twice the ship's size
		private float SampleRadius(Random random)
		{
			AsteroidBeltSettings s = settings;
			if (random.NextDouble() < s.boulderShare)
			{
				return Mathf.Lerp(s.boulderRadius.x, s.boulderRadius.y, (float)random.NextDouble());
			}

			double ratio = Math.Pow(s.minRadius / s.maxRadius, s.sizeSlope);
			double u = random.NextDouble();
			return (float)(s.minRadius * Math.Pow(1 - u * (1 - ratio), -1 / s.sizeSlope));
		}

		private static (double x, double y) Rayleigh(Random random, double spread, double max)
		{
			double size = Math.Min(spread * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())), max);
			double angle = random.NextDouble() * AsteroidOrbit.TwoPi;
			return (size * Math.Cos(angle), size * Math.Sin(angle));
		}

		private static (double x, double y) Disc(Random random)
		{
			double r = Math.Sqrt(random.NextDouble());
			double angle = random.NextDouble() * AsteroidOrbit.TwoPi;
			return (r * Math.Cos(angle), r * Math.Sin(angle));
		}

		private static double Gaussian(Random random)
		{
			return Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(random.NextDouble() * AsteroidOrbit.TwoPi);
		}

		private static Vector3 RandomDirection(Random random)
		{
			float z = (float)(random.NextDouble() * 2 - 1);
			float angle = (float)(random.NextDouble() * AsteroidOrbit.TwoPi);
			float r = Mathf.Sqrt(1 - z * z);
			return new Vector3(r * Mathf.Cos(angle), r * Mathf.Sin(angle), z);
		}

		/// A uniformly random orientation (Shoemake's method)
		private static Quaternion RandomRotation(Random random)
		{
			float u1 = (float)random.NextDouble();
			float u2 = (float)(random.NextDouble() * AsteroidOrbit.TwoPi);
			float u3 = (float)(random.NextDouble() * AsteroidOrbit.TwoPi);
			float a = Mathf.Sqrt(1 - u1);
			float b = Mathf.Sqrt(u1);
			return new Quaternion(a * Mathf.Sin(u2), a * Mathf.Cos(u2), b * Mathf.Sin(u3), b * Mathf.Cos(u3));
		}

		private Color PickColour(Random random)
		{
			Color[] palette = settings.palette;
			if (palette == null || palette.Length == 0)
			{
				return new Color(0.45f, 0.43f, 0.4f);
			}
			float[] weights = settings.paletteWeights;
			float total = 0f;
			for (int k = 0; k < palette.Length; k++)
			{
				total += weights != null && k < weights.Length ? weights[k] : 1;
			}
			float pick = (float)random.NextDouble() * total;
			for (int k = 0; k < palette.Length; k++)
			{
				pick -= weights != null && k < weights.Length ? weights[k] : 1;
				if (pick <= 0)
				{
					return palette[k];
				}
			}

			return palette[^1];
		}

		/// The belt's average colour, weighted as the rocks are picked: the glow's dust is made of the same stuff
		private Color MeanColour()
		{
			Color[] palette = settings.palette;
			if (palette == null || palette.Length == 0)
			{
				return new Color(0.45f, 0.43f, 0.4f);
			}
			float[] weights = settings.paletteWeights;
			Color sum = Color.clear;
			float total = 0f;
			for (int k = 0; k < palette.Length; k++)
			{
				float w = weights != null && k < weights.Length ? weights[k] : 1;
				sum += palette[k] * w;
				total += w;
			}

			return total > 0 ? sum / total : palette[0];
		}

		private static Color Jitter(Color colour, Random random)
		{
			float brightness = 0.9f + 0.18f * (float)random.NextDouble();
			return new Color(
				colour.r * brightness * (0.97f + 0.06f * (float)random.NextDouble()),
				colour.g * brightness * (0.97f + 0.06f * (float)random.NextDouble()),
				colour.b * brightness * (0.97f + 0.06f * (float)random.NextDouble()), 1);
		}

		private void BuildMeshes()
		{
			RockMeshes = new AsteroidMeshes.Rock[_variants];
			for (int v = 0; v < _variants; v++)
			{
				RockMeshes[v] = AsteroidMeshes.Build(settings.seed * 31 + v * 7919 + 1);
			}
			_quad = AsteroidMeshes.Quad();
		}

		// ---- the GPU's side

		/// The buffers. Every rock and stone is placed into one buffer at its own index with the pile it belongs in; then
		/// each pile (the detailed mesh of each shape, the coarse mesh of each shape, the dots) is gathered into its own
		/// append buffer, whose count is copied into that pile's command in one indirect-arguments buffer.
		private void CreateGpuState(Shader rockShader, Shader dotShader, Shader nearShader)
		{
			int count = Orbits.Length;
			_gravelCount = Mathf.Max(0, settings.gravelCount);
			_meshCapacity = (count + _variants - 1) / _variants + (_gravelCount + _variants - 1) / _variants;
			_buckets = _variants * 2 + 1;

			GpuOrbit[] gpu = new GpuOrbit[count];
			for (int i = 0; i < count; i++)
			{
				ref AsteroidOrbit o = ref Orbits[i];
				gpu[i] = new GpuOrbit
				{
					pA = new Vector4((float)o.p.x, (float)o.p.y, (float)o.p.z, (float)o.a),
					qE = new Vector4((float)o.q.x, (float)o.q.y, (float)o.q.z, (float)o.e),
					spin = new Vector4(o.spinAxis.x, o.spinAxis.y, o.spinAxis.z, (float)o.spinRate),
					shape = new Vector4(o.stretch.x, o.stretch.y, o.stretch.z, o.radius),
					baseRot = new Vector4(o.baseRotation.x, o.baseRotation.y, o.baseRotation.z, o.baseRotation.w),
					tint = new Vector4(o.tint.r, o.tint.g, o.tint.b, 1),
					misc = new Vector4((float)o.n, o.variant, 0, 0),
				};
			}

			_orbitBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, GpuOrbit.Stride);
			_orbitBuffer.SetData(gpu);
			_phases = new Vector2[count];
			_phaseBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, sizeof(float) * 2);
			_hidden = new uint[count];
			_hiddenBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, sizeof(uint));
			_hiddenBuffer.SetData(_hidden);
			_placedBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count + _gravelCount, GpuRock.Stride);
			_pileOfBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count + _gravelCount, sizeof(uint));

			// A pile per mesh (detailed and coarse of each shape) and one for the dots, each an append buffer with room for
			// everything that could land in it, so it can't overflow: a shape's share of the rocks and of the gravel
			// (shapes are dealt out by index), or every rock for the dots
			_piles = new GraphicsBuffer[_buckets];
			for (int b = 0; b < _buckets; b++)
			{
				_piles[b] = new GraphicsBuffer(GraphicsBuffer.Target.Append, b < _variants * 2 ? _meshCapacity : count, GpuRock.Stride);
			}

			// The draw arguments, one command per pile; each frame its instance count is copied from its pile's append
			// counter (CopyCount), the rest never changes
			_bucketMeshes = new Mesh[_buckets];
			_args = new GraphicsBuffer.IndirectDrawIndexedArgs[_buckets];
			for (int b = 0; b < _buckets; b++)
			{
				Mesh mesh = b < _variants ? RockMeshes[b].detailed : b < _variants * 2 ? RockMeshes[b - _variants].coarse : _quad;
				_bucketMeshes[b] = mesh;
				_args[b] = new GraphicsBuffer.IndirectDrawIndexedArgs
				{
					indexCountPerInstance = mesh.GetIndexCount(0),
					instanceCount = 0,
					startIndex = mesh.GetIndexStart(0),
					baseVertexIndex = mesh.GetBaseVertex(0),
					startInstance = 0,
				};
			}

			_argsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, _buckets, GraphicsBuffer.IndirectDrawIndexedArgs.size);
			_argsBuffer.SetData(_args);

			_rockMaterial = new Material(rockShader) { name = "Asteroids", hideFlags = HideFlags.DontSave };
			_dotMaterial = new Material(dotShader) { name = "Asteroid dots", hideFlags = HideFlags.DontSave };
			_proxyMaterial = new Material(nearShader) { name = "Asteroid (near)", hideFlags = HideFlags.DontSave };

			_params = new RenderParams[_buckets];
			for (int b = 0; b < _buckets; b++)
			{
				bool dots = b == _buckets - 1;
				MaterialPropertyBlock block = new MaterialPropertyBlock();
				block.SetBuffer(InstancesId, _piles[b]);
				block.SetInteger(InstanceOffsetId, 0);
				_params[b] = new RenderParams(dots ? _dotMaterial : _rockMaterial)
				{
					matProps = block,
					layer = gameObject.layer,
					// No shadows from the thousands (a shadow pass per cascade would draw them all again); the real rocks
					// near the ship cast theirs as ordinary renderers
					shadowCastingMode = ShadowCastingMode.Off,
					receiveShadows = !dots,
					lightProbeUsage = LightProbeUsage.Off,
					reflectionProbeUsage = ReflectionProbeUsage.Off,
					motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
				};
			}

			if (_glowMaterial)
			{
				_glowParams = new RenderParams(_glowMaterial)
				{
					layer = gameObject.layer,
					shadowCastingMode = ShadowCastingMode.Off,
					receiveShadows = false,
					lightProbeUsage = LightProbeUsage.Off,
					reflectionProbeUsage = ReflectionProbeUsage.Off,
					motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
				};
			}

			_rocksKernel = _compute.FindKernel("PlaceRocks");
			_gravelKernel = _compute.FindKernel("PlaceGravel");
			_gatherKernel = _compute.FindKernel("Gather");
			BindBuffers();
		}

		/// Every buffer each kernel reads or writes. Set again before each frame's dispatches (cheap), so nothing depends
		/// on a binding surviving from start-up
		private void BindBuffers()
		{
			ComputeShader cs = _compute;
			cs.SetBuffer(_rocksKernel, OrbitsId, _orbitBuffer);
			cs.SetBuffer(_rocksKernel, PhasesId, _phaseBuffer);
			cs.SetBuffer(_rocksKernel, HiddenId, _hiddenBuffer);
			cs.SetBuffer(_rocksKernel, PlacedId, _placedBuffer);
			cs.SetBuffer(_rocksKernel, PileOfId, _pileOfBuffer);
			cs.SetBuffer(_gravelKernel, OrbitsId, _orbitBuffer);
			cs.SetBuffer(_gravelKernel, PlacedId, _placedBuffer);
			cs.SetBuffer(_gravelKernel, PileOfId, _pileOfBuffer);
			cs.SetBuffer(_gatherKernel, PlacedInId, _placedBuffer);
			cs.SetBuffer(_gatherKernel, PileOfInId, _pileOfBuffer);
			cs.SetInt(RockCountId, Orbits.Length);
			cs.SetInt(GravelCountId, _gravelCount);
			cs.SetInt(VariantsId, _variants);
		}

		/// Rebases every rock's orbital and spin angles to a new epoch, in double precision
		private void UpdateEpoch(double time)
		{
			double epoch = Math.Floor(time / EpochLength) * EpochLength;
			if (epoch == _epoch)
			{
				return;
			}
			_epoch = epoch;
			AsteroidOrbit[] orbits = Orbits;
			for (int i = 0; i < orbits.Length; i++)
			{
				ref AsteroidOrbit o = ref orbits[i];
				_phases[i] = new Vector2((float)AsteroidOrbit.Wrap(o.meanAnomaly0 + o.n * epoch), (float)AsteroidOrbit.Wrap(o.spin0 + o.spinRate * epoch));
			}

			_phaseBuffer.SetData(_phases);
		}

		/// Hides a rock from the GPU's drawing while it's a real object (it draws itself then)
		internal void SetHidden(int index, bool hidden)
		{
			_hidden[index] = hidden ? 1u : 0u;
			_hiddenBuffer.SetData(_hidden, index, index, 1);
		}

		// ---- every step and frame

		private void FixedUpdate()
		{
			SimTime += Time.fixedDeltaTime;
			if (!_ready || !_sun)
			{
				return;
			}
			// The sun is where the n-body simulation has just put it for the end of this step: the kinematic rocks are
			// moved to where they'll be then too
			Proxies.Step(SimTime, _sun.SimPosition, _sun.SimVelocity);
			Hills.Step(SimTime, _sun.SimPosition, _sun.SimVelocity);
		}

		/// The frame's shared state: the time the frame shows, the sun, the drawing settings and the gravel's drift. The
		/// rocks themselves are placed per camera, as each is about to draw (OnCameraPreCull)
		private void LateUpdate()
		{
			if (!_ready || !_sun)
			{
				return;
			}

			float step = Time.fixedDeltaTime;
			float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / step);
			double previous = RenderTime;
			RenderTime = SimTime - step + alpha * step;
			UpdateEpoch(RenderTime);
			_dt = (float)(RenderTime - _epoch);

			// The sun's drawn position (interpolated like everything else), and its light: each rock is lit from the sun's
			// actual direction from that rock, not the directional light's single direction (aimed at the camera), which
			// would be wrong by tens of degrees across the belt
			_sunWorld = _sun.transform.position;
			Shader.SetGlobalVector(SunPositionId, _sunWorld);
			Shader.SetGlobalColor(SunColourId, SunColour());

			AsteroidBeltSettings s = settings;
			_dotMaterial.SetFloat(MinPixelsId, s.impostorMinPixels);
			_dotMaterial.SetFloat(BrightnessId, s.impostorBrightness);
			_dotMaterial.SetFloat(DotGrowthId, Mathf.Max(0, s.dotGrowth));
			_dotMaterial.SetFloat(DotHaloId, Mathf.Max(0, s.dotHalo));
			_dotMaterial.SetFloat(DotSoftnessId, s.dotSoftness);
			_dotMaterial.SetFloat(ResolvePixelsId, Mathf.Max(s.impostorPixels, s.impostorMinPixels + 0.1f));
			if (_glowMaterial)
			{
				SetGlowParameters();
			}

			// The gravel drifts with the belt's flow where the game camera is (a review copy or the Scene view shares it)
			Camera main = Camera.main;
			if (main)
			{
				DriftGravel(main.transform.position, _sunWorld, RenderTime - previous);
			}
			else
			{
				_framesWithoutCamera++;
			}
			Hills.UpdateDetail(main);
			_frameReady = true;
		}

		/// Which cameras see the belt: the game camera (tagged MainCamera, as are review copies of it), the far camera
		/// of any camera split (a child of the camera with the CameraSplit), and the Scene view. Not previews, reflection
		/// probes or the other helper cameras
		private static bool DrawsFor(Camera cam, out bool gameCamera)
		{
			gameCamera = false;
			if (cam.cameraType == CameraType.SceneView)
			{
				return true;
			}
			if (cam.cameraType != CameraType.Game)
			{
				return false;
			}
			Transform parent = cam.transform.parent;
			gameCamera = cam.CompareTag("MainCamera") || (parent != null && parent.GetComponent<CameraSplit>() != null);
			return gameCamera;
		}

		private void OnCameraPreCull(Camera cam)
		{
			if (!_ready || !_frameReady || cam == null || !DrawsFor(cam, out bool gameCamera))
			{
				return;
			}
			PrepareFor(cam, gameCamera);
		}

		/// Places the rocks for a camera and queues its draws. Called for every camera that sees the belt as it's about
		/// to be culled (CameraEvents.PreCull), including a copy of the game camera rendered by hand (SceneCapture), so
		/// nothing else needs to call it; public for a camera that's rendered some other way. The placing runs on the
		/// GPU in order with the cameras' drawing, so each camera's draws read its own placing.
		public void PrepareFor(Camera cam) => PrepareFor(cam, true);

		private void PrepareFor(Camera cam, bool glow)
		{
			if (!_ready || !_frameReady || cam == null)
			{
				return;
			}
			Vector3 camWorld = cam.transform.position;
			Quaternion camRotation = cam.transform.rotation;
			// The same placing serves a second camera in the same place looking the same way (the split's far camera and
			// then its near one: they share their side planes and differ only in their near and far planes)
			if (!(_placedTime == RenderTime && _placedPosition == camWorld && _placedRotation == camRotation && _placedFov == cam.fieldOfView &&
			      _placedAspect == cam.aspect && _placedHeight == cam.pixelHeight))
			{
				Place(cam, camWorld);
				_placedTime = RenderTime;
				_placedPosition = camWorld;
				_placedRotation = camRotation;
				_placedFov = cam.fieldOfView;
				_placedAspect = cam.aspect;
				_placedHeight = cam.pixelHeight;
			}

			// One draw per pile for this camera. The split's two cameras each draw: opaque rocks in the strip where they
			// overlap simply draw the same pixels twice; the dots and the glow are blended, and share that strip out at a
			// seam (AsteroidImpostor.shader, AsteroidBeltGlow.shader), as the sun's corona does
			float reach = Mathf.Max(CameraSplit.FarDistance, settings.maxDrawDistance);
			Bounds bounds = new Bounds(camWorld, Vector3.one * (2 * reach));
			for (int b = 0; b < _buckets; b++)
			{
				_params[b].camera = cam;
				_params[b].worldBounds = bounds;
				Graphics.RenderMeshIndirect(_params[b], _bucketMeshes[b], _argsBuffer, 1, b);
			}

			// The glow: a quad over the whole screen (the shader puts it there), for the game's cameras only (the Scene
			// view may have no depth texture to stop it at the planets)
			if (glow && settings.glow && _glowMaterial && settings.glowStrength > 0)
			{
				_glowParams.camera = cam;
				_glowParams.worldBounds = bounds;
				Graphics.RenderMesh(_glowParams, _quad, 0, Matrix4x4.identity);
			}
		}

		/// Works out where every rock is and sorts it into its pile, for one camera: its position, its field of view in
		/// pixels, its frustum. Then gathers each pile into its own append buffer and copies its count into its draw's
		/// arguments (the instance count, 4 bytes into each 20-byte command)
		private void Place(Camera cam, Vector3 camWorld)
		{
			ComputeShader cs = _compute;
			BindBuffers();
			float pixelsPerRadian = cam.pixelHeight / (2 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
			cs.SetFloat(DtId, _dt);
			cs.SetVector(SunWorldId, _sunWorld);
			cs.SetVector(CameraWorldId, camWorld);
			cs.SetFloat(PixelsPerRadianId, pixelsPerRadian);
			cs.SetFloat(DetailPixelsId, settings.detailPixels);
			cs.SetFloat(ImpostorPixelsId, settings.impostorPixels);
			cs.SetFloat(ImpostorMinPixelsId, Mathf.Max(0.1f, settings.impostorMinPixels));
			cs.SetFloat(MinCoverageId, settings.minCoverage);
			cs.SetFloat(MaxDistanceId, settings.maxDrawDistance);
			cs.SetFloat(CullId, settings.frustumCulling ? 1 : 0);
			if (settings.frustumCulling)
			{
				// The side planes only: the near and far cameras share them (and differ only in their near and far planes)
				GeometryUtility.CalculateFrustumPlanes(cam, _planes);
				for (int k = 0; k < 4; k++)
				{
					_planeVectors[k] = new Vector4(_planes[k].normal.x, _planes[k].normal.y, _planes[k].normal.z, _planes[k].distance);
				}
				cs.SetVectorArray(PlanesId, _planeVectors);
			}

			float gravelDensity = SetGravelFor(camWorld, _sunWorld);

			cs.Dispatch(_rocksKernel, Groups(Orbits.Length), 1, 1);
			if (_gravelCount > 0)
			{
				cs.Dispatch(_gravelKernel, Groups(_gravelCount), 1, 1);
			}
			int total = Groups(Orbits.Length + _gravelCount);
			for (int b = 0; b < _buckets; b++)
			{
				_piles[b].SetCounterValue(0);
				cs.SetBuffer(_gatherKernel, OutId, _piles[b]);
				cs.SetInt(PileId, b);
				cs.Dispatch(_gatherKernel, total, 1, 1);
				GraphicsBuffer.CopyCount(_piles[b], _argsBuffer, b * GraphicsBuffer.IndirectDrawIndexedArgs.size + sizeof(uint));
			}

			_placements++;
			_lastPlacedFrame = Time.frameCount;
			_lastCamera = cam.name;
			_lastSunWorld = _sunWorld;
			_lastCameraWorld = camWorld;
			_lastPixelsPerRadian = pixelsPerRadian;
			_lastGravelDensity = gravelDensity;
			_lastDt = _dt;
		}

		private static int Groups(int count) => (count + ThreadGroupSize - 1) / ThreadGroupSize;

		/// The glow's view of the belt: its plane, its radial profile (the soft edges and the gaps, as the rocks' actual
		/// distances from the sun spread them: each rock swings in and out by its eccentricity, so a gap in the semi-major
		/// axes is shallower and wider in space), its thickness, and how it scatters the sunlight
		private void SetGlowParameters()
		{
			AsteroidBeltSettings s = settings;
			Material m = _glowMaterial;
			double rMid = 0.5 * (s.innerRadius + s.outerRadius);
			double swing = rMid * s.eccentricitySpread;   // the spread of a rock's distance from the sun about its semi-major axis
			float edge = (float)Math.Sqrt((double)s.edgeWidth * s.edgeWidth + 2 * swing * swing);
			// The dust spreads a little thicker than the rocks
			float incline = Mathf.Max(1e-4f, s.inclinationSpread * Mathf.Max(0.1f, s.glowThickness));
			float rMin = Mathf.Max(0, s.innerRadius - 2.5f * edge);
			float rMax = s.outerRadius + 2.5f * edge;
			m.SetVector(GlowExId, _ex.ToVector3());
			m.SetVector(GlowEyId, _ey.ToVector3());
			m.SetVector(GlowNormalId, _normal.ToVector3());
			m.SetVector(GlowShapeId, new Vector4(s.innerRadius, s.outerRadius, edge, incline));
			m.SetVector(GlowBoundsId, new Vector4(rMin, rMax, 3.5f * rMax * incline, (float)rMid));

			Vector4 gaps = Vector4.zero;
			Vector4 widths = Vector4.zero;
			Vector4 depths = Vector4.zero;
			for (int k = 0; k < Mathf.Min(4, Gaps.Length); k++)
			{
				if (Gaps[k] <= 0)
				{
					continue;
				}
				double width = Math.Sqrt((double)s.gapHalfWidth * s.gapHalfWidth + 2 * swing * swing);
				gaps[k] = (float)Gaps[k];
				widths[k] = (float)width;
				depths[k] = (float)(s.gapDepth * s.gapHalfWidth / width);
			}

			m.SetVector(GlowGapsId, gaps);
			m.SetVector(GlowGapWidthsId, widths);
			m.SetVector(GlowGapDepthsId, depths);

			// Per metre, so that looking straight through the belt's thickness (a Gaussian of rMid x inclinationSpread)
			// at full density adds up to glowStrength
			float perMetre = s.glowStrength / (Mathf.Sqrt(2 * Mathf.PI) * (float)rMid * incline);
			m.SetVector(GlowLightId, new Vector4(perMetre, s.glowForward, -s.glowBack, s.glowForwardShare));
			m.SetVector(GlowAlbedoId, _albedo);   // raw, as the rocks' tints are (SetColor would linearise it)
			m.SetVector(GlowFadeId, new Vector4(Mathf.Max(1, s.glowNearFade), s.glowInside, 0, 0));
			// The dusty streaks turn with the belt (at its middle's rate), so they drift across the sky as the rocks do
			float turn = (float)AsteroidOrbit.Wrap(Math.Sqrt(_mu / (rMid * rMid * rMid)) * RenderTime);
			m.SetVector(GlowNoiseId, new Vector4(s.glowNoise, Mathf.Max(100, s.glowNoiseScale), turn, Mathf.Clamp(s.glowSteps, 4, 96)));
		}

		/// The gravel: a cube of small stones round the camera that wraps as the camera moves (a stone leaving one side
		/// comes back in at the other, faded out at the edges so it's never seen jumping). The cube drifts with the belt's
		/// local flow, a circular orbit at the game camera's distance from the sun, so sitting still among the rocks the
		/// gravel sits still too, and flying through it streams past. Kept relative to the sun, and wrapped in double
		/// precision. The drift is once a frame; each camera then wraps the cube round itself (SetGravelFor).
		private void DriftGravel(Vector3 camWorld, Vector3 sunWorld, double dt)
		{
			float cell = Mathf.Max(10, settings.gravelCell);
			Vector3d relative = new Vector3d(camWorld) - new Vector3d(sunWorld);
			if (!_gravelStarted || dt < 0 || dt > 1)
			{
				_gravelOrigin = new Vector3d();
				_gravelStarted = true;
			}
			else
			{
				_gravelOrigin += FlowVelocity(relative) * dt;
			}

			_gravelOrigin = Mod(_gravelOrigin, cell);
		}

		/// The gravel round one camera. Returns how dense the belt is there (0 outside it: no gravel)
		private float SetGravelFor(Vector3 camWorld, Vector3 sunWorld)
		{
			float cell = Mathf.Max(10, settings.gravelCell);
			Vector3d relative = new Vector3d(camWorld) - new Vector3d(sunWorld);
			double half = cell * 0.5;
			Vector3d offset = Mod(_gravelOrigin - relative + new Vector3d(half, half, half), cell);

			ToBeltPlane(relative, out double r, out double height, out _);
			double thickness = Math.Max(1, r * settings.inclinationSpread);
			float density = (float)(Density(r) * Math.Exp(-0.5 * (height / thickness) * (height / thickness)));

			ComputeShader cs = _compute;
			cs.SetFloat(GravelCellId, cell);
			cs.SetFloat(GravelDensityId, density);
			cs.SetVector(GravelOffsetId, offset.ToVector3());
			cs.SetVector(GravelRadiusId, settings.gravelRadius);
			cs.SetFloat(GravelTimeId, (float)(RenderTime % 3600));
			return density;
		}

		private static Vector3d Mod(Vector3d v, double m)
		{
			return new Vector3d(v.x - m * Math.Floor(v.x / m), v.y - m * Math.Floor(v.y / m), v.z - m * Math.Floor(v.z / m));
		}

		private Color SunColour()
		{
			if (!_sunLight || !_sunCaster.isActiveAndEnabled)
			{
				return Color.black;
			}
			Color colour = QualitySettings.activeColorSpace == ColorSpace.Linear ? _sunLight.color.linear : _sunLight.color;
			return colour * _sunCaster.FullIntensity;
		}

		// ---- the belt's geometry, for the proxies and the gravel

		private static double Dot(Vector3d a, Vector3d b) => a.x * b.x + a.y * b.y + a.z * b.z;

		/// A point relative to the sun in the belt's terms: distance from the sun in the plane, height out of it, and
		/// longitude round it
		public void ToBeltPlane(Vector3d relative, out double r, out double height, out double longitude)
		{
			double x = Dot(relative, _ex);
			double y = Dot(relative, _ey);
			height = Dot(relative, _normal);
			r = Math.Sqrt(x * x + y * y);
			longitude = Math.Atan2(y, x);
		}

		/// The velocity of a circular orbit in the belt's plane at a point (relative to the sun): how the rocks round
		/// there are moving, give or take a few m/s
		public Vector3d FlowVelocity(Vector3d relative)
		{
			double x = Dot(relative, _ex);
			double y = Dot(relative, _ey);
			double r = Math.Sqrt(x * x + y * y);
			if (r < 1)
			{
				return new Vector3d();
			}
			double speed = Math.Sqrt(_mu / r);
			return (_ey * x - _ex * y) * (speed / r);
		}

		/// A rock's position and velocity in world space right now (at the last physics step)
		public void RockState(int index, out Vector3 position, out Vector3 velocity)
		{
			Orbits[index].State(SimTime, out Vector3d p, out Vector3d v);
			position = (_sun.SimPosition + p).ToVector3();
			velocity = (_sun.SimVelocity + v).ToVector3();
		}

		// ---- debugging and tests

		/// Puts the ship beside a rock, on its sunlit side, moving with it (the first rocks are the hills). Pilot the ship
		/// first, or the astronaut is left behind.
		public string TeleportShipToRock(int index = 0, float clearance = 300)
		{
			Ship ship = Ship.Main;
			if (!ship || !_ready)
			{
				return "no ship or belt";
			}
			index = Mathf.Clamp(index, 0, Orbits.Length - 1);
			ref AsteroidOrbit o = ref Orbits[index];
			o.State(SimTime, out Vector3d p, out Vector3d v);
			Vector3 toSun = (p * -1).ToVector3().normalized;
			Vector3d centre = _sun.SimPosition + p;
			Vector3 position = (centre + new Vector3d(toSun) * (o.radius + clearance)).ToVector3();
			Vector3 velocity = (_sun.SimVelocity + v).ToVector3();
			ship.TeleportTo(position, velocity, Quaternion.LookRotation(-toSun, _normal.ToVector3()));
			return $"beside rock {index} (radius {o.radius:N0} m, {o.a / 1000:N0} km from the sun)";
		}

		/// How many rocks landed in each pile in the last placing (the last camera drawn: with the Scene view open that
		/// may be the Scene view's; reads the GPU back, so it stalls: for debugging only)
		public string CountsReport()
		{
			if (!_ready)
			{
				return "not ready";
			}
			GraphicsBuffer.IndirectDrawIndexedArgs[] args = new GraphicsBuffer.IndirectDrawIndexedArgs[_buckets];
			_argsBuffer.GetData(args);
			StringBuilder text = new StringBuilder();
			uint detailed = 0, coarse = 0;
			for (int b = 0; b < _variants; b++)
			{
				detailed += args[b].instanceCount;
			}
			for (int b = _variants; b < _variants * 2; b++)
			{
				coarse += args[b].instanceCount;
			}
			text.Append($"for '{_lastCamera}': rocks {Orbits.Length}, detailed {detailed}, coarse {coarse} (with gravel), dots {args[_buckets - 1].instanceCount}, ");
			text.Append($"real {Proxies.ActiveCount}, hills {Hills.Count}, gaps at {string.Join(", ", Array.ConvertAll(Gaps, g => (g / 1000).ToString("N0")))} km. ");
			text.Append(Clearance);
			return text.ToString();
		}

		/// Temporary, for finding where the drawing stops: what the last placement was given, the draw arguments as the GPU
		/// has them, each pile's append counter, and for the first few rocks where the GPU put them and which pile, beside
		/// where the CPU's double-precision orbit puts them and which pile it expects. Reads the GPU back (stalls).
		public string DebugDump(int count = 8)
		{
			if (!_ready)
			{
				return $"not ready (sun {(_sun ? _sun.bodyName : "none")}, enabled {enabled})";
			}
			StringBuilder text = new StringBuilder();
			text.AppendLine($"frame {Time.frameCount}: placed {_placements} times, last in frame {_lastPlacedFrame}, frames with no main camera {_framesWithoutCamera}");
			text.AppendLine($"camera '{_lastCamera}' at {_lastCameraWorld}, sun at {_lastSunWorld}, sim {SimTime:F2} s, render {RenderTime:F2} s, epoch {_epoch:F0}, dt {_lastDt:F3}");
			text.AppendLine($"pixels per radian {_lastPixelsPerRadian:F0}, detail {settings.detailPixels} px, dot {settings.impostorPixels} px, min dot {settings.impostorMinPixels} px, " +
			                $"min coverage {settings.minCoverage}, max distance {settings.maxDrawDistance:N0} m, culling {settings.frustumCulling}, gravel density {_lastGravelDensity:F3}");

			GraphicsBuffer.IndirectDrawIndexedArgs[] args = new GraphicsBuffer.IndirectDrawIndexedArgs[_buckets];
			_argsBuffer.GetData(args);
			uint[] counter = new uint[5];
			GraphicsBuffer counterBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 5, sizeof(uint));
			text.Append("piles (indices/instances/append counter): ");
			for (int b = 0; b < _buckets; b++)
			{
				GraphicsBuffer.CopyCount(_piles[b], counterBuffer, 0);
				counterBuffer.GetData(counter);
				text.Append($"[{b}] {args[b].indexCountPerInstance}/{args[b].instanceCount}/{counter[0]}  ");
			}

			counterBuffer.Release();
			text.AppendLine();

			count = Mathf.Clamp(count, 1, Orbits.Length);
			uint[] piles = new uint[count];
			GpuRockData[] placed = new GpuRockData[count];
			_pileOfBuffer.GetData(piles, 0, 0, count);
			_placedBuffer.GetData(placed, 0, 0, count);
			GpuOrbit[] gpuOrbit = new GpuOrbit[1];
			_orbitBuffer.GetData(gpuOrbit, 0, 0, 1);
			Vector2[] phases = new Vector2[1];
			_phaseBuffer.GetData(phases, 0, 0, 1);
			text.AppendLine($"GPU orbit 0: a {gpuOrbit[0].pA.w:N0} e {gpuOrbit[0].qE.w:F4} n {gpuOrbit[0].misc.x:E3} radius {gpuOrbit[0].shape.w:N0}; phase 0 {phases[0]}");

			float pixelsPerRadian = _lastPixelsPerRadian;
			for (int i = 0; i < count; i++)
			{
				ref AsteroidOrbit o = ref Orbits[i];
				Vector3 cpu = (new Vector3d(_lastSunWorld) + o.Position(RenderTime)).ToVector3();
				float distance = (cpu - _lastCameraWorld).magnitude;
				float pixels = o.radius / Mathf.Max(distance, 1) * pixelsPerRadian;
				string expected = _hidden[i] != 0 ? "hidden"
					: distance > settings.maxDrawDistance ? "too far"
					: pixels >= settings.detailPixels ? $"detailed {o.variant}"
					: pixels >= settings.impostorPixels ? $"coarse {_variants + o.variant}"
					: Mathf.Pow(Mathf.Clamp01(pixels / settings.impostorMinPixels), 2) >= settings.minCoverage ? $"dot {_buckets - 1}" : "too faint";
				Vector4 gpu = placed[i].positionRadius;
				string pile = piles[i] == uint.MaxValue ? "none" : piles[i].ToString();
				text.AppendLine($"rock {i}: GPU pile {pile} at ({gpu.x:F0}, {gpu.y:F0}, {gpu.z:F0}) r {gpu.w:F0} dist {placed[i].stretch.w:F0}; " +
				                $"CPU at ({cpu.x:F0}, {cpu.y:F0}, {cpu.z:F0}) dist {distance:F0}, {pixels:F2} px, expects {expected}");
			}

			return text.ToString();
		}

		private void OnDestroy()
		{
			if (Instance == this)
			{
				Instance = null;
			}
			Hills?.Dispose();
			_orbitBuffer?.Release();
			_phaseBuffer?.Release();
			_hiddenBuffer?.Release();
			_placedBuffer?.Release();
			_pileOfBuffer?.Release();
			_argsBuffer?.Release();
			if (_piles != null)
			{
				foreach (GraphicsBuffer pile in _piles)
				{
					pile?.Release();
				}
			}

			if (_rockMaterial)
			{
				Destroy(_rockMaterial);
			}
			if (_dotMaterial)
			{
				Destroy(_dotMaterial);
			}
			if (_proxyMaterial)
			{
				Destroy(_proxyMaterial);
			}
			if (_glowMaterial)
			{
				Destroy(_glowMaterial);
			}
			if (_quad)
			{
				Destroy(_quad);
			}
			if (RockMeshes != null)
			{
				foreach (AsteroidMeshes.Rock rock in RockMeshes)
				{
					Destroy(rock.detailed);
					Destroy(rock.coarse);
					Destroy(rock.collider);
				}
			}
		}
	}
}
