using System;
using System.Collections.Generic;

namespace Heliopause.MeshAnalysis
{
	public enum ConflictKind
	{
		/// The same triangle twice, whatever its corner order or winding
		Duplicate,
		/// Two triangles in one plane, their areas overlapping
		CoplanarOverlap,
		/// Overlapping and almost parallel, closer than the distance tolerance but not touching
		NearlyCoplanar,
		/// Overlapping in one plane but facing opposite ways: back-face culling shows only one, unless both sides are drawn
		BackToBack,
		/// Crossing at a shallow angle, so the two surfaces stay close along a band either side of the crossing
		ShallowIntersection,
		/// Crossing at a steep angle: an ordinary join, not a Z-fighting risk
		Intersection
	}

	public enum ConflictEvidence
	{
		/// The geometry really overlaps: these fight wherever both are drawn
		ConfirmedOverlap,
		/// Close enough to fight under some cameras, depending on distance and the depth buffer's precision
		PotentialArtifact,
		/// Reported for completeness only
		Ordinary
	}

	/// One pair of triangles that may Z-fight, by their index in the TriangleSet analysed
	public struct ZFightingConflict
	{
		public int TriangleA, TriangleB;
		public ConflictKind Kind;
		/// Where the overlap is (its centre), or the middle of the crossing for an intersection
		public Double3 Position;
		/// The overlap's area (square metres in world space); 0 for an intersection
		public double Area;
		/// The mean gap between the two surfaces over the overlap
		public double Separation;
		/// The angle between the two planes, 0 to 90 degrees
		public double AngleDegrees;
		/// An intersection's length along the crossing
		public double Length;
		/// The two shown faces point opposite ways
		public bool OppositeFacing;

		public ConflictEvidence Evidence => EvidenceOf(Kind);

		public static ConflictEvidence EvidenceOf(ConflictKind kind)
		{
			switch (kind)
			{
				case ConflictKind.Duplicate:
				case ConflictKind.CoplanarOverlap:
					return ConflictEvidence.ConfirmedOverlap;
				case ConflictKind.Intersection:
					return ConflictEvidence.Ordinary;
				default:
					return ConflictEvidence.PotentialArtifact;
			}
		}
	}

	/// Conflicts of one kind between the same two sources, so a doubled wall shows as one line with a count rather than
	/// as hundreds of triangle pairs
	public sealed class ZFightingGroup
	{
		public int SourceA, SourceB;
		public ConflictKind Kind;
		public readonly List<int> Members = new List<int>();
		public double TotalArea, MeanSeparation, MaxAngleDegrees;
		public Double3 Min, Max;

		public ConflictEvidence Evidence => ZFightingConflict.EvidenceOf(Kind);

		public Double3 Centre => (Min + Max) * 0.5;
	}

	public sealed class ZFightingReport
	{
		public readonly List<ZFightingConflict> Conflicts = new List<ZFightingConflict>();
		public readonly List<ZFightingGroup> Groups = new List<ZFightingGroup>();
		public ZFightingSettings Settings;
		public int Triangles, Degenerate, CandidatePairs;
		/// Conflicts found beyond Settings.MaxConflicts and not kept
		public int Dropped;
		public double Seconds;

		public int Count(ConflictEvidence evidence)
		{
			int count = 0;
			foreach (ZFightingConflict conflict in Conflicts)
			{
				if (conflict.Evidence == evidence)
				{
					count++;
				}
			}

			return count;
		}

		/// Gathers the conflicts into groups, largest overlap first within each kind of evidence
		public void Group(TriangleSet set)
		{
			Groups.Clear();
			Dictionary<(int, int, ConflictKind), ZFightingGroup> byKey = new Dictionary<(int, int, ConflictKind), ZFightingGroup>();
			for (int i = 0; i < Conflicts.Count; i++)
			{
				ZFightingConflict conflict = Conflicts[i];
				int a = set.Source(conflict.TriangleA), b = set.Source(conflict.TriangleB);
				(int, int, ConflictKind) key = (Math.Min(a, b), Math.Max(a, b), conflict.Kind);
				if (!byKey.TryGetValue(key, out ZFightingGroup group))
				{
					group = new ZFightingGroup { SourceA = key.Item1, SourceB = key.Item2, Kind = conflict.Kind, Min = conflict.Position, Max = conflict.Position };
					byKey[key] = group;
					Groups.Add(group);
				}

				group.Members.Add(i);
				group.TotalArea += conflict.Area;
				group.MeanSeparation += conflict.Separation;
				group.MaxAngleDegrees = Math.Max(group.MaxAngleDegrees, conflict.AngleDegrees);
				group.Min = Double3.Min(group.Min, conflict.Position);
				group.Max = Double3.Max(group.Max, conflict.Position);
			}

			foreach (ZFightingGroup group in Groups)
			{
				group.MeanSeparation /= group.Members.Count;
			}

			Groups.Sort((x, y) => x.Evidence != y.Evidence ? x.Evidence.CompareTo(y.Evidence) : y.TotalArea.CompareTo(x.TotalArea));
		}
	}
}
