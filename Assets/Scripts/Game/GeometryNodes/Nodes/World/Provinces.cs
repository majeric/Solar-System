using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// Which province a place on Humble Abode is in: the one owner of that answer. A province is a culture, with its own building
	/// forms; a layout region is a division of the land, and they aren't the same count of farms: region 3 alone holds 346 of the
	/// 652 fields cells, so a province to a region gave Dryfield 53% of the farms (Majeric, 2026-11-03: reassign, so no province
	/// dominates). So region 3 is cut along three meridians, none through a town and the first along its central hills, and
	/// the small regions pair with a neighbour they share a long border with. Fields cells: Wintermarch 137, Saltmere 133, Appleforth
	/// 120, Thwaite 101, Dryfield 83, Carrowmoor 78. The cuts hold for the regions as baked: growing them again means reading them again
	public static class Provinces
	{
		/// Region 3's cuts: west of the first is Thwaite (tropical and wet), then Dryfield, Saltmere and Appleforth (degrees of longitude)
		private const float ThwaiteTo = 35, DryfieldTo = 66, SaltmereTo = 90;

		/// The six, in a fixed order, for storing a province as a number
		public static readonly string[] Names = { "Dryfield", "Saltmere", "Thwaite", "Carrowmoor", "Appleforth", "Wintermarch" };

		/// Fair Weather's regions' provinces, a region to a tram stop in the order round the ring (Ivybridge, Sedgegate, Valemouth,
		/// Sorrel, Linford, Langfield, Wrenstead, Falfield). The ring's builders chose its country to be representative, and its
		/// building likewise: each region is built in one of the planet's provinces' families, the four cities in those whose cities
		/// have a family of their own, no two neighbours alike (Majeric, 2026-12-03: the ring landscaped by Humble Abode's system)
		public static readonly string[] Ring = { "Saltmere", "Wintermarch", "Appleforth", "Dryfield", "Carrowmoor", "Thwaite", "Appleforth", "Carrowmoor" };

		/// A place on the ring's province from its region; null for the river's row and the caps
		public static string OfRing(int region) => region >= 0 && region < Ring.Length ? Ring[region] : null;

		/// A place's province from its region and its direction from the planet's centre (a cell plan's seed); null for the ice caps
		/// and the open sea
		public static string Of(int region, Vector3 direction)
		{
			switch (region)
			{
				case 0:
					return "Wintermarch";
				case 1:
				case 2:
					return "Appleforth";
				case 3:
					float longitude = Mathf.Atan2(direction.z, direction.x) * Mathf.Rad2Deg;
					return longitude < ThwaiteTo ? "Thwaite" : longitude < DryfieldTo ? "Dryfield" : longitude < SaltmereTo ? "Saltmere" : "Appleforth";
				case 4:
				case 5:
					return "Carrowmoor";
				default:
					return null;
			}
		}
	}
}
