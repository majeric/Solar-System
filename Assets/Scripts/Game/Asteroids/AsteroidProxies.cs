using System;
using UnityEngine;

namespace Asteroids
{
	/// The handful of rocks near the ship and the astronaut, made real. Every few tenths of a second it looks for rocks
	/// whose surface has come within range, cheaply: a rock can only be near if its distance from the sun, its height
	/// out of the plane and its place round the orbit could all put it there, and those three tests throw out almost all
	/// of the 40,000 before any orbit is worked out. Each rock found takes a body from a small pool: a kinematic
	/// rigidbody with a convex collider and the rock's detailed mesh, moved every physics step to where its orbit puts it
	/// at the end of the step (the same double-precision orbit the GPU draws in float, so the handover doesn't show), and
	/// hidden from the GPU's drawing while it's real. The hills aren't among them: they're bodies all the time
	/// (AsteroidHills). Every rock and hill pulls gently on the ship and the astronaut, with the gravity of a rock as
	/// dense as Humble Abode, so a ship set down on a hill stays down.
	public class AsteroidProxies
	{
		private readonly AsteroidBelt _belt;
		private readonly AsteroidProxy[] _pool;
		private readonly int[] _proxyOf;   // for each rock, its slot in the pool, or -1
		private readonly int[] _candidates;
		private readonly float[] _candidateDistances;
		private int _candidateCount;
		private double _nextScan;

		private readonly Rigidbody[] _focus = new Rigidbody[2];
		private int _focusCount;
		private Ship _ship;
		private PlayerController _player;

		public AsteroidProxies(AsteroidBelt belt, Material material)
		{
			_belt = belt;
			var settings = belt.settings;
			_pool = new AsteroidProxy[settings.maxProxies];
			_proxyOf = new int[belt.Orbits.Length];
			for (var i = 0; i < _proxyOf.Length; i++)
			{
				_proxyOf[i] = -1;
			}
			_candidates = new int[settings.maxProxies * 4];
			_candidateDistances = new float[_candidates.Length];

			var endless = UnityEngine.Object.FindFirstObjectByType<EndlessManager>();
			for (var k = 0; k < _pool.Length; k++)
			{
				var go = new GameObject("Asteroid");
				go.SetActive(false);
				go.transform.SetParent(belt.transform, false);
				var proxy = go.AddComponent<AsteroidProxy>();
				proxy.Filter = go.AddComponent<MeshFilter>();
				proxy.Renderer = go.AddComponent<MeshRenderer>();
				proxy.Renderer.sharedMaterial = material;
				proxy.Collider = go.AddComponent<MeshCollider>();
				proxy.Collider.convex = true;
				proxy.Rigidbody = go.AddComponent<Rigidbody>();
				proxy.Rigidbody.isKinematic = true;
				proxy.Rigidbody.useGravity = false;
				proxy.Rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
				proxy.Rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
				proxy.Block = new MaterialPropertyBlock();
				_pool[k] = proxy;

				// Moved with the floating origin like every other body (its interpolation would otherwise streak across the shift)
				if (endless)
				{
					endless.AddPhysicsObject(go.transform);
				}
			}
		}

		public int ActiveCount { get; private set; }

		/// One physics step: runs after the n-body simulation has moved the sun to where it is at the end of this step
		public void Step(double time, Vector3d sunPosition, Vector3d sunVelocity)
		{
			FindFocus();
			if (time >= _nextScan)
			{
				_nextScan = time + _belt.settings.scanInterval;
				Scan(time, sunPosition);
			}

			var orbits = _belt.Orbits;
			foreach (var proxy in _pool)
			{
				if (proxy.Index < 0)
				{
					continue;
				}
				ref var orbit = ref orbits[proxy.Index];
				orbit.State(time, out var position, out var velocity);
				var world = (sunPosition + position).ToVector3();
				proxy.Rigidbody.MovePosition(world);
				proxy.Rigidbody.MoveRotation(orbit.Rotation(time));
				proxy.Velocity = (sunVelocity + velocity).ToVector3();
				proxy.AngularVelocity = orbit.AngularVelocity;
				Pull(world, proxy.MeanRadius);
			}
		}

		/// What the rocks are made real round: the ship, and the astronaut when out of it
		private void FindFocus()
		{
			if (!_ship)
			{
				_ship = UnityEngine.Object.FindFirstObjectByType<Ship>();
			}
			if (!_player)
			{
				_player = UnityEngine.Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
			}
			_focusCount = 0;
			if (_ship && _ship.Rigidbody)
			{
				_focus[_focusCount++] = _ship.Rigidbody;
			}
			if (_player && _player.isActiveAndEnabled && _player.Rigidbody)
			{
				_focus[_focusCount++] = _player.Rigidbody;
			}
		}

		private void Scan(double time, Vector3d sunPosition)
		{
			var settings = _belt.settings;
			var orbits = _belt.Orbits;
			// The hills made as bodies (the first rocks) are real all the time, so they're never looked for
			var first = _belt.Hills?.Count ?? 0;
			// The largest rock looked for: an ordinary rock, or a hill that stayed a rock (no template to build it from)
			var rocks = settings.boulderShare > 0 ? Mathf.Max(settings.maxRadius, settings.boulderRadius.y) : settings.maxRadius;
			var largest = first > 0 || settings.hills <= 0 ? rocks : Mathf.Max(rocks, settings.hillRadius.y);
			_candidateCount = 0;

			for (var f = 0; f < _focusCount; f++)
			{
				var focus = _focus[f].position;
				var relative = new Vector3d(focus) - sunPosition;
				_belt.ToBeltPlane(relative, out var r, out var height, out var longitude);
				// Nowhere near the belt: nothing to look for (the outermost rock's orbit reaches a*(1+e))
				var outer = settings.outerRadius * (1 + settings.maxEccentricity) + settings.edgeWidth * 2 + largest + settings.proxyRange;
				var inner = settings.innerRadius * (1 - settings.maxEccentricity) - settings.edgeWidth * 2 - largest - settings.proxyRange;
				if (r > outer || r < inner)
				{
					continue;
				}
				// Moving fast (cruise), look further, so a rock can't slip in between two scans
				var speed = (_focus[f].linearVelocity - _belt.FlowVelocity(relative).ToVector3()).magnitude;
				var range = settings.proxyRange + speed * settings.scanInterval * 2;

				for (var i = first; i < orbits.Length; i++)
				{
					ref var o = ref orbits[i];
					var reach = range + o.radius;
					if (Math.Abs(r - o.a) > o.a * o.e + reach)
					{
						continue;
					}
					if (Math.Abs(height) > o.a * o.sinI + reach)
					{
						continue;
					}
					// Round the orbit: the rock's true longitude is within 2e (plus a sliver for its tilt) of its mean longitude
					var gap = AsteroidOrbit.Wrap(o.lambda0 + o.n * time - longitude + Math.PI) - Math.PI;
					if (Math.Abs(gap) > 2 * o.e + o.sinI * o.sinI + reach / r + 1e-4)
					{
						continue;
					}

					var position = (sunPosition + o.Position(time)).ToVector3();
					var surface = (position - focus).magnitude - o.radius;
					if (surface < range)
					{
						AddCandidate(i, surface);
					}
				}
			}

			// Let go of the rocks now well out of range of everything (a margin, so one at the edge doesn't flicker)
			foreach (var proxy in _pool)
			{
				if (proxy.Index < 0)
				{
					continue;
				}
				var nearest = float.MaxValue;
				for (var f = 0; f < _focusCount; f++)
				{
					nearest = Mathf.Min(nearest, (proxy.Rigidbody.position - _focus[f].position).magnitude - orbits[proxy.Index].radius);
				}

				if (nearest > settings.proxyRange * 1.3f)
				{
					Release(proxy);
				}
			}

			// Make the nearest candidates real while there are bodies free
			for (var c = 0; c < _candidateCount; c++)
			{
				var index = _candidates[c];
				if (_proxyOf[index] >= 0)
				{
					continue;
				}
				// Already well inside it (flown in faster than the scan could catch): a collider appearing round the ship
				// would fling it out, so that rock stays a picture until the ship has left it. (Just inside its largest
				// extent is fine: the rock is lumpy and stretched, so that's usually still outside its surface.)
				if (_candidateDistances[c] < -0.35f * orbits[index].radius)
				{
					continue;
				}
				var slot = FreeSlot();
				if (slot < 0)
				{
					break;
				}
				Take(slot, index, time, sunPosition);
			}
		}

		/// Keeps the candidates sorted, nearest first, dropping the furthest when full
		private void AddCandidate(int index, float distance)
		{
			for (var c = 0; c < _candidateCount; c++)
			{
				if (_candidates[c] == index)
				{
					return; // found round both the ship and the astronaut
				}
			}

			var at = _candidateCount;
			while (at > 0 && _candidateDistances[at - 1] > distance)
			{
				at--;
			}
			if (at >= _candidates.Length)
			{
				return;
			}
			var last = Mathf.Min(_candidateCount, _candidates.Length - 1);
			for (var c = last; c > at; c--)
			{
				_candidates[c] = _candidates[c - 1];
				_candidateDistances[c] = _candidateDistances[c - 1];
			}

			_candidates[at] = index;
			_candidateDistances[at] = distance;
			_candidateCount = Mathf.Min(_candidateCount + 1, _candidates.Length);
		}

		private int FreeSlot()
		{
			for (var k = 0; k < _pool.Length; k++)
			{
				if (_pool[k].Index < 0)
				{
					return k;
				}
			}

			return -1;
		}

		private void Take(int slot, int index, double time, Vector3d sunPosition)
		{
			var proxy = _pool[slot];
			ref var orbit = ref _belt.Orbits[index];
			var rock = _belt.RockMeshes[orbit.variant];
			proxy.Index = index;
			proxy.name = "Asteroid " + index;
			proxy.MeanRadius = orbit.MeanRadius;
			proxy.Filter.sharedMesh = rock.detailed;
			proxy.Collider.sharedMesh = rock.collider;
			proxy.Block.SetColor(AsteroidBelt.TintId, orbit.tint);
			proxy.Renderer.SetPropertyBlock(proxy.Block);

			// Placed while inactive, so its body starts where the rock is rather than sliding in from where it was last
			var t = proxy.transform;
			t.localScale = orbit.stretch * orbit.radius;
			t.SetPositionAndRotation((sunPosition + orbit.Position(time)).ToVector3(), orbit.Rotation(time));
			proxy.gameObject.SetActive(true);
			_proxyOf[index] = slot;
			_belt.SetHidden(index, true);
			ActiveCount++;
		}

		private void Release(AsteroidProxy proxy)
		{
			_belt.SetHidden(proxy.Index, false);
			_proxyOf[proxy.Index] = -1;
			proxy.Index = -1;
			proxy.gameObject.SetActive(false);
			ActiveCount--;
		}

		/// A rock's or a hill's own gravity on the ship and the astronaut (a body that's parked, so kinematic, is left
		/// alone), from its centre and mean radius. Only the rock pulls: the rocks don't feel the planets, and the ship
		/// does, but in the belt the planets' pull differs from the sun's by a hundredth of a m/s² or so, which a hill
		/// outweighs hundreds of times over. (A small rock's pull is about as slight, but nothing lands on those.)
		internal void Pull(Vector3 centre, float radius)
		{
			var settings = _belt.settings;
			var surfaceGravity = settings.gravityPerMetre * radius;
			for (var f = 0; f < _focusCount; f++)
			{
				var body = _focus[f];
				if (body.isKinematic)
				{
					continue;
				}
				var offset = centre - body.position;
				var distance = offset.magnitude;
				if (distance > radius * settings.pullReach || distance < 1e-3f)
				{
					continue;
				}
				var falloff = radius * radius / Mathf.Max(distance * distance, radius * radius);
				body.AddForce(offset / distance * (surfaceGravity * falloff), ForceMode.Acceleration);
			}
		}

		/// The rock nearest a point, among those made real (for the HUD or tests), or null
		public AsteroidProxy Nearest(Vector3 point)
		{
			AsteroidProxy best = null;
			var bestDistance = float.MaxValue;
			foreach (var proxy in _pool)
			{
				if (proxy.Index < 0)
				{
					continue;
				}
				var d = (proxy.Rigidbody.position - point).magnitude - proxy.MeanRadius;
				if (d < bestDistance)
				{
					bestDistance = d;
					best = proxy;
				}
			}

			return best;
		}

		public void ReleaseAll()
		{
			foreach (var proxy in _pool)
			{
				if (proxy && proxy.Index >= 0)
				{
					Release(proxy);
				}
			}
		}
	}
}
