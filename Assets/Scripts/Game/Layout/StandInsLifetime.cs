using UnityEngine;

namespace Layout
{
	/// On the stand-ins' own object (CitySkyline's "Stand-ins"): when that goes, with the edges it hangs under or the scene,
	/// the stand-ins' meshes go and their work is taken back from the loader. CitySkyline is no component and nothing else
	/// tells it
	public class StandInsLifetime : MonoBehaviour
	{
		public CitySkyline Skyline;

		private void OnDestroy()
		{
			Skyline?.Destroy();
		}
	}
}
