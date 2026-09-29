using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Level 5 of Fair Weather's generation, as data: every building as a handful of numbers (its form, place, size,
	/// floors, a seed). Written by the Buildings.Shapes node; the meshes are made from it by the grammar in
	/// TownGrammar when the scene loads.
	[Serializable]
	public class Buildings
	{
		public enum Form
		{
			TerracedTower,
			GlassTower,
			Needle,
			Dome,
			MidRise,
			Villa,
			TerraceRow,
			Crescent,
			Farmhouse,
			Barn,
			Silo,
			Greenhouse,
			Shed,
			Hangar,
			Depot,
			Terminal,
			Boathouse,
			Pavilion,
			SummitHut,
			Shelter,
			Fountain,
			CivicHall,
			School,
			Stand,
			Sculpture,
			Lookout,
			Observatory,
			Lab,
			Hatch,
			Processor,
			Vent,
			TransitEntrance,
			Pylon,
			Monitor,
			Playground,
		}

		/// What a building is for: its floors are workplaces, homes, or both (shops and offices below, flats above)
		public enum Purpose
		{
			None,
			Work,
			Homes,
			Mixed,
		}

		[Serializable]
		public class Building
		{
			public Purpose purpose;
			public Form form;
			public int parcel = -1;
			[Tooltip("Centre in ring space, and the turn of its front from facing along the ring (degrees)")]
			public float s, a, yaw;
			[Tooltip("Footprint: length along its front, depth front to back (a round one: its diameter)")]
			public float length, depth;
			public int floors = 1;
			[Tooltip("Total height above its ground (towers, needles, silos)")]
			public float height;
			[Tooltip("The floor it stands on (the highest ground under it), and the lowest ground under it (its plinth reaches down to there)")]
			public float ground, plinth;
			public int seed;
			[Tooltip("How far a curved block bows (metres; its sagitta), or 0")]
			public float curve;
			public int units = 1;
			[Tooltip("A bridge from the building across to a skywalk: from, to (ring space), at a height")]
			public bool link;
			public Vector2 linkFrom, linkTo;
			public float linkHeight;
			[Tooltip("A boathouse's jetty length")]
			public float jetty;

			/// Gross floor area (square metres), roughly: the footprint by the floors (towers step back as they rise)
			public float FloorArea => form switch
			{
				Form.TerracedTower => length * depth * 0.8f * floors,
				Form.GlassTower => length * depth * 0.92f * floors,
				Form.Dome => Mathf.PI * length * length / 4 * Mathf.Max(1, floors),
				Form.Villa => length * depth * 0.9f * floors,
				Form.MidRise or Form.TerraceRow or Form.Crescent => length * depth * floors,
				Form.Farmhouse => length * depth * 2,
				_ => length * depth,
			};
		}

		/// Each town's people and jobs, as built: homes' floor area over the space a person lives in, workplaces'
		/// over the space a job takes
		[Serializable]
		public class Census
		{
			public string town;
			public float planned, residents, jobs;
		}

		public List<Census> census = new();

		/// Where plants belong on the buildings (terrace edges, roofs, courtyards): x = s, y = a, z = h in ring
		/// space, w = size (1 a shrub, 2 a small tree, 3 a tree). Reported by the grammar; planted by the ecology.
		public List<Vector4> plantings = new();

		public List<Building> buildings = new();

		/// Short paths from the buildings' ground doors to the nearest ground way, built as decks like the other paths
		public List<Networks.Route> paths = new();

		public static Buildings FromJson(string json) => string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Buildings>(json);
		public string ToJson() => JsonUtility.ToJson(this);

		public const float FloorHeight = 3.5f;
	}
}
