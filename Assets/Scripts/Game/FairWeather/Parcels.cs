using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Level 4 of Fair Weather's generation, as data: the plots the buildings and places stand on. Each is an oriented
	/// rectangle (or a round plot) in ring space with a kind that says what it is for. Written by the Parcels.Plots
	/// node; read by the buildings, the ecology and the surface.
	[Serializable]
	public class Parcels
	{
		public enum Kind
		{
			// City
			StationSquare,
			NeedleTower,
			Dome,
			TerracedTower,
			GlassTower,
			MidRise,
			CityGarden,
			// Suburb
			Villa,
			Terrace,
			Crescent,
			// Country
			Homestead,
			Farmyard,
			// Recreation
			Pavilion,
			Playground,
			Boathouse,
			SummitHut,
			PicnicShelter,
			// Spaceports
			Hangar,
			Depot,
			Terminal,
			// Landmarks
			Civic,
			School,
			SportsField,
			Sculpture,
			GreenhouseComplex,
			Lookout,
			Observatory,
			// The machine beneath
			Hatch,
			Processor,
			Vent,
			TransitEntrance,
			Pylon,
			Monitor,
		}

		[Serializable]
		public class Parcel
		{
			public int id;
			public Kind kind;
			[Tooltip("Centre in ring space")]
			public float s, a;
			[Tooltip("Half its length along its front, and half its depth")]
			public float halfLength, halfDepth;
			[Tooltip("Degrees its front turns from facing along the ring (increasing s); its front faces +depth")]
			public float yaw;
			public bool round;
			public int cell = -1;
			[Tooltip("Units in a row (a terrace's houses)")]
			public int units = 1;
			[Tooltip("A skywalk passes beside it: the building gets a bridge to it at this point (s, a), or none")]
			public bool skywalk;
			public Vector2 skywalkAt;
			public string name;

			public Vector2 Along => new(Mathf.Cos(yaw * Mathf.Deg2Rad), Mathf.Sin(yaw * Mathf.Deg2Rad));
			public Vector2 Front => new(-Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));

			/// A point on the plot from local coordinates (x along its front, y towards its front), in ring space
			public Vector2 Point(GroundSpace space, float x, float y)
			{
				Vector2 p = Along * x + Front * y;
				return new Vector2(space.Wrap(s + p.x), a + p.y);
			}

			/// Whether a ring-space point lies on the plot, with a margin
			public bool Contains(GroundSpace space, float ps, float pa, float margin = 0)
			{
				Vector2 d = new Vector2(space.Delta(s, ps), pa - a);
				if (round)
				{
					return d.magnitude <= halfLength + margin;
				}
				float x = Vector2.Dot(d, Along);
				float y = Vector2.Dot(d, Front);
				return Mathf.Abs(x) <= halfLength + margin && Mathf.Abs(y) <= halfDepth + margin;
			}
		}

		public List<Parcel> parcels = new();

		/// Plots the generator wanted but couldn't fit (no free, level spot): x = s, y = a, z = the kind (as a number)
		public List<Vector3> failed = new();

		public static Parcels FromJson(string json) => string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Parcels>(json);
		public string ToJson() => JsonUtility.ToJson(this);
	}
}
