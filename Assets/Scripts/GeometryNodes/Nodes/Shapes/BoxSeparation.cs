using UnityEngine;

namespace GeometryNodes
{
	/// The rule that keeps a kit's boxes from fighting (Majeric, 2026-11-15: "capture fixes that can be encapsulated as
	/// procedural fixes that can be applied universally across models"). Where a face of one box lies in a face of an earlier
	/// box, facing the same way and overlapping it, the two are drawn in one plane and flicker; the later box's face is
	/// pulled inside by Inset, so the earlier one is the face seen and both stay closed solids. Boxes drawn alike (one look)
	/// are left flush, as nothing can show between them. A kit hands over its boxes in the order it made them, the
	/// structure before what is fixed to it, all in one frame
	public static class BoxSeparation
	{
		/// How far a face is pulled inside (m): over the 1 cm inside which two faces still count as nearly in one plane
		public const float Inset = 0.012f;
		/// Faces overlapping by less than this either way are left alone: boxes laid edge to edge, or grown a hair to be solid
		public const float LeastOverlap = 0.005f;
		/// Planes this close are one plane
		private const float Same = 1e-4f;

		/// A box's face in the faces bit mask: the one at its max (or its min) along an axis (0 x, 1 y, 2 z)
		public static int FaceBit(int axis, bool atMax) => 1 << (axis * 2 + (atMax ? 0 : 1));

		/// min and max are each box's corners in the shared frame, changed in place; look says how each box is drawn (0: not
		/// known, never taken as alike); faces, when given, says which faces each box draws (FaceBit), and a face not
		/// drawn can't lie in another; the first settled boxes are already drawn and are never changed, only yielded to;
		/// sunk, when given, says which of a box's faces stand against something it is fixed to (its back on a wall):
		/// such a face is pushed out by the inset, into what it stands against, where pulling it in would leave a slit
		/// behind the box. Returns which boxes were changed
		public static bool[] Apply(Vector3[] min, Vector3[] max, int[] look, float inset = Inset, int[] faces = null, int settled = 0, int[] sunk = null)
		{
			int count = min.Length;
			bool[] moved = new bool[count];
			// A face pulled in can land in a third box's face: a few passes settle it
			for (int pass = 0; pass < 4; pass++)
			{
				bool any = false;
				for (int later = Mathf.Max(1, settled); later < count; later++)
				{
					for (int earlier = 0; earlier < later; earlier++)
					{
						if (look != null && look[later] != 0 && look[later] == look[earlier])
						{
							continue;
						}

						for (int axis = 0; axis < 3; axis++)
						{
							int a = (axis + 1) % 3, b = (axis + 2) % 3;
							if (Mathf.Min(max[earlier][a], max[later][a]) - Mathf.Max(min[earlier][a], min[later][a]) < LeastOverlap
								|| Mathf.Min(max[earlier][b], max[later][b]) - Mathf.Max(min[earlier][b], min[later][b]) < LeastOverlap)
							{
								continue;
							}

							int sinks = sunk == null ? 0 : sunk[later];
							bool thick = max[later][axis] - min[later][axis] >= 3 * inset;

							int atMax = FaceBit(axis, true), atMin = FaceBit(axis, false);
							int both = faces == null ? atMax | atMin : faces[earlier] & faces[later];
							if ((both & atMax) != 0 && Mathf.Abs(max[earlier][axis] - max[later][axis]) < Same && ((sinks & atMax) != 0 || thick))
							{
								max[later][axis] += (sinks & atMax) != 0 ? inset : -inset;
								moved[later] = any = true;
							}

							if ((both & atMin) != 0 && Mathf.Abs(min[earlier][axis] - min[later][axis]) < Same && ((sinks & atMin) != 0 || thick))
							{
								min[later][axis] += (sinks & atMin) != 0 ? -inset : inset;
								moved[later] = any = true;
							}
						}
					}
				}

				if (!any)
				{
					break;
				}
			}

			return moved;
		}
	}
}
