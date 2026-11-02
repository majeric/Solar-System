using UnityEngine;

namespace FairWeather
{
	/// Holds the plant library on Fair Weather's prefab, which keeps it in the build, and finds it for whatever draws plants
	/// on any body (LayoutWoods, WildScatter, the settlements)
	public class PlantLibrary : MonoBehaviour
	{
		public InstancePrototypes prototypes;

		/// The library, or null if Fair Weather isn't in the scene
		public static InstancePrototypes Find()
		{
			PlantLibrary library = FindAnyObjectByType<PlantLibrary>(FindObjectsInactive.Include);
			return library ? library.prototypes : null;
		}
	}
}
