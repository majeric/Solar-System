using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Level 3 of Fair Weather's generation, as data: every way through the ring (the monorail and its stations, the
	/// bridges, streets, lanes, tracks and paths) as polylines in ring space with a width and a kind. Written by the
	/// Networks.Routes node; the structures (monorail, decks, bridges) are built from it when the scene loads, and the
	/// ground's paving is painted from it.
	[Serializable]
	public class Networks
	{
		public enum Kind
		{
			Monorail,
			StationDeck,
			StationBridge,
			Footbridge,
			Skywalk,
			Walkway,
			MainStreet,
			Street,
			Close,
			Lane,
			Track,
			Path,
			PadRoad,
			PadDeck,
		}

		[Serializable]
		public class Route
		{
			public string name;
			public Kind kind;
			public float width;
			[Tooltip("Carried on a structure above the ground (its h is its deck), not laid on it")]
			public bool elevated;
			public bool loop;
			[Tooltip("A turning circle at the end (a close's), radius in metres")]
			public float endCircle;
			[Tooltip("A flight of stairs (skywalk to ground) rather than a ramp")]
			public bool stairs;
			[Tooltip("Points in ring space: x = s (may run past the circumference; wrap when used), y = a, z = h")]
			public List<Vector3> points = new();
			[Tooltip("The land-use cell it serves, or -1")]
			public int cell = -1;
		}

		public List<Route> routes = new();
		[Tooltip("Where the monorail's arches span the canal (s)")]
		public List<float> arches = new();

		public static Networks FromJson(string json) => string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Networks>(json);
		public string ToJson() => JsonUtility.ToJson(this);

		public static bool Paved(Kind kind) => kind is Kind.Walkway or Kind.MainStreet or Kind.Street or Kind.Close or Kind.Lane or Kind.Track or Kind.Path or Kind.PadRoad;

		/// The monorail's deck height above the floor, and a station platform's
		public const float MonorailHeight = 14;
		/// Level with the monorail cars' floors, which ride on top of the beam
		public const float PlatformHeight = 15;
		/// The landing pad on a station's roof
		public const float PadHeight = 21;
		/// Overhead walkways in the cities: the curving raised paths between the towers and domes
		public const float SkywalkHeight = 8;
	}
}
