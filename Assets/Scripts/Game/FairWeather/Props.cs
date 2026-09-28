using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Level 7 of Fair Weather's generation, as data: the small things of daily life (lamps, benches, bins,
	/// fingerposts, moored boats) and the falls' water. Written by the Props.Street node; made into meshes, with the
	/// buildings, by the grammar when the scene loads.
	[Serializable]
	public class Props
	{
		public enum Kind
		{
			Lamp,
			Bench,
			Bin,
			Fingerpost,
			Rowboat,
			Sailboat,
			Planter,
			CafeTable,
			ShuttleStop,
			PicnicTable,
			Hedge,
			Pod,
			Canopy,
		}

		[Serializable]
		public class Prop
		{
			public Kind kind;
			public float s, a, h, yaw;
			public int seed;
		}

		/// Water falling down a mountain's gully: a ribbon over the ground from top to bottom
		[Serializable]
		public class Fall
		{
			public string name;
			public List<Vector3> points = new();
			public float width = 4;
		}

		public List<Prop> props = new();
		public List<Fall> falls = new();

		public static Props FromJson(string json) => string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Props>(json);
		public string ToJson() => JsonUtility.ToJson(this);
	}
}
