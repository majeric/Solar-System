using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Level 1 of Fair Weather's generation: the land-use plan, the one part written by hand. Regions round the ring
	/// say what kind of land lies where; anchors are the named points the lower levels build around (mountain peaks,
	/// lakes, town centres, monorail stations, landmarks). Angles are degrees round the ring (the landing pad is at
	/// 180), axial offsets metres from the canal's centre line (+ north bank, - south bank).
	[CreateAssetMenu(menuName = "Fair Weather/Land-use plan")]
	public class FairWeatherPlan : ScriptableObject
	{
		public enum RegionType
		{
			Parkland,
			Town,
			Forest,
			Mountain,
			LakeDistrict,
			Farmland,
		}

		public enum Bank
		{
			Both,
			North,
			South,
		}

		public enum AnchorKind
		{
			Peak,
			Lake,
			TownCentre,
			Station,
			Landmark,
		}

		[Serializable]
		public class Region
		{
			public string name;
			public RegionType type;
			public Bank bank;
			[Tooltip("Degrees round the ring where the region starts and ends (it may wrap past 360)")]
			public float fromDegrees, toDegrees;
			[Tooltip("How strongly the lawns roll here, 0 (flat) to 1 (the full rolling hills)")]
			[Range(0, 2)] public float hills = 1;

			public bool Contains(float degrees, float axial)
			{
				var span = Mathf.Repeat(toDegrees - fromDegrees, 360);
				var into = Mathf.Repeat(degrees - fromDegrees, 360);
				if (into > span)
				{
					return false;
				}

				return bank == Bank.Both || (bank == Bank.North ? axial >= 0 : axial <= 0);
			}
		}

		[Serializable]
		public class Anchor
		{
			public string name;
			public AnchorKind kind;
			public float degrees;
			[Tooltip("Metres from the canal's centre line (+ north, - south)")]
			public float axial;
			[Tooltip("Size: a peak's footprint radius, a lake's radius, a town terrace's radius (metres)")]
			public float radius = 50;
			[Tooltip("A peak's height, or a lake's depth (metres)")]
			public float height = 50;

			public float S => RingSpace.SFromDegrees(degrees);
		}

		public int seed = 1;
		public List<Region> regions = new();
		public List<Anchor> anchors = new();

		public Region RegionAt(float s, float a)
		{
			var degrees = RingSpace.Theta(RingSpace.Wrap(s)) * Mathf.Rad2Deg;
			foreach (var region in regions)
			{
				if (region.Contains(degrees, a))
				{
					return region;
				}
			}

			return null;
		}

		public int RegionIndexAt(float s, float a)
		{
			var region = RegionAt(s, a);
			return region == null ? -1 : regions.IndexOf(region);
		}

		public IEnumerable<Anchor> Anchors(AnchorKind kind)
		{
			foreach (var anchor in anchors)
			{
				if (anchor.kind == kind)
				{
					yield return anchor;
				}
			}
		}

		/// The first draft of the loop, from the plan document
		public void FillDefault()
		{
			seed = 1;
			regions = new List<Region>
			{
				R("Port City", RegionType.Town, 165, 215, 0.3f),
				R("The Big Wood", RegionType.Forest, 215, 250, 1),
				R("The Mountain", RegionType.Mountain, 250, 285, 1),
				R("Lakeside", RegionType.Town, 285, 330, 0.4f),
				R("Farmland", RegionType.Farmland, 330, 20, 0.6f),
				R("The Lakes", RegionType.LakeDistrict, 20, 60, 0.8f),
				R("Second Mountain", RegionType.Mountain, 60, 100, 1),
				R("Garden Town", RegionType.Town, 100, 150, 0.4f),
				R("The Park", RegionType.Parkland, 150, 165, 0.8f),
			};
			anchors = new List<Anchor>
			{
				A("The Mountain", AnchorKind.Peak, 267, 150, 110, 75),
				A("Mountain Lake", AnchorKind.Lake, 262, -110, 55, 7),
				A("Second Mountain", AnchorKind.Peak, 80, -150, 90, 50),
				A("Lakeside Lake", AnchorKind.Lake, 305, 100, 60, 6),
				A("Upper Lake", AnchorKind.Lake, 30, 110, 45, 5),
				A("Reed Lake", AnchorKind.Lake, 44, -95, 40, 4),
				A("Willow Pond", AnchorKind.Lake, 52, 135, 28, 3),
				A("Port City", AnchorKind.TownCentre, 190, 0, 330, 0),
				A("Lakeside", AnchorKind.TownCentre, 312, 0, 260, 0),
				A("Garden Town", AnchorKind.TownCentre, 125, 0, 280, 0),
				A("Port Station", AnchorKind.Station, 192, 0, 0, 14),
				A("Big Wood Halt", AnchorKind.Station, 232, 0, 0, 14),
				A("Mountain Station", AnchorKind.Station, 262, 0, 0, 14),
				A("Lakeside Station", AnchorKind.Station, 310, 0, 0, 14),
				A("Farm Halt", AnchorKind.Station, 355, 0, 0, 14),
				A("Lakes Station", AnchorKind.Station, 40, 0, 0, 14),
				A("Garden Town Station", AnchorKind.Station, 125, 0, 0, 14),
				A("Park Halt", AnchorKind.Station, 157, 0, 0, 14),
				A("Needle Tower", AnchorKind.Landmark, 197, 80, 20, 120),
			};
		}

		private static Region R(string name, RegionType type, float from, float to, float hills) =>
			new() { name = name, type = type, bank = Bank.Both, fromDegrees = from, toDegrees = to, hills = hills };

		private static Anchor A(string name, AnchorKind kind, float degrees, float axial, float radius, float height) =>
			new() { name = name, kind = kind, degrees = degrees, axial = axial, radius = radius, height = height };
	}
}
