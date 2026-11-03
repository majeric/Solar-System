using System;

namespace Heliopause.MeshAnalysis
{
	/// What counts as Z-fighting. Distances in metres, angles in degrees
	[Serializable]
	public sealed class ZFightingSettings
	{
		/// Surfaces closer than this over an overlap are reported
		public double DistanceTolerance = 0.01;
		/// Planes within this angle of each other count as parallel
		public double AngleTolerance = 1;
		/// Overlaps smaller than this (square metres) are left out, so slivers along shared edges never count
		public double MinimumArea = 1e-4;
		/// Corners this close are the same point: two triangles with all three matching are duplicates, and triangles that
		/// share a corner don't count as crossing
		public double DuplicateTolerance = 1e-4;
		/// A gap under this is no gap: the overlap is coplanar rather than nearly so
		public double CoplanarTolerance = 1e-4;
		/// Compare triangles of different sources (renderers), not only within one
		public bool CrossMesh = true;
		/// Look for crossing triangles at all
		public bool Intersections = true;
		/// Crossings shallower than this are a risk; steeper ones are ordinary joins
		public double ShallowAngle = 5;
		/// Report the ordinary, steep crossings too
		public bool OrdinaryIntersections;
		/// The most conflicts kept; the rest are counted, not stored
		public int MaxConflicts = 100000;

		public ZFightingSettings Copy() => (ZFightingSettings)MemberwiseClone();
	}

	/// How far an analysis has got, read by the editor while a worker thread writes it
	public sealed class ZFightingProgress
	{
		public volatile string Phase = "";
		public int Done;
		public volatile int Total;

		public float Fraction => Total > 0 ? Math.Min(1f, (float)Done / Total) : 0;
	}
}
