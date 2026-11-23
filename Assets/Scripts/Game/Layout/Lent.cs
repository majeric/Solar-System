using System.Collections.Generic;

namespace Layout
{
	/// Lists and arrays lent to a builder's worker and given back, rather than made afresh each time
	/// (docs/gc-recycling-study.md, option C). Safe from any thread. The rules, as for the ground's scratch: a list comes
	/// empty; an array holds whatever its last user left, so read it only as far as you wrote, never to its length; give
	/// back only what nobody else holds, and only once (a list given twice is lent to two at once). What is never given
	/// back is simply lost to the collector, which is safe
	public static class Lent<T>
	{
		private static readonly Stack<List<T>> Lists = new Stack<List<T>>();
		private static readonly List<T[]> Arrays = new List<T[]>();

		/// How many of each are kept between uses, and the longest kept (a rare huge one is let go)
		private const int Kept = 24, LongestKept = 1 << 20;

		public static List<T> List()
		{
			lock (Lists)
			{
				if (Lists.Count > 0)
				{
					return Lists.Pop();
				}
			}
			return new List<T>();
		}

		public static void Give(List<T> list)
		{
			if (list == null)
			{
				return;
			}
			list.Clear();
			if (list.Capacity > LongestKept)
			{
				return;
			}
			lock (Lists)
			{
				if (Lists.Count < Kept)
				{
					Lists.Push(list);
				}
			}
		}

		/// An array at least this long
		public static T[] Array(int count)
		{
			lock (Arrays)
			{
				for (int i = Arrays.Count - 1; i >= 0; i--)
				{
					if (Arrays[i].Length >= count)
					{
						T[] found = Arrays[i];
						Arrays.RemoveAt(i);
						return found;
					}
				}
			}
			int size = 64;
			while (size < count)
			{
				size *= 2;
			}
			return new T[size];
		}

		public static void Give(T[] array)
		{
			if (array == null || array.Length > LongestKept)
			{
				return;
			}
			lock (Arrays)
			{
				if (Arrays.Count < Kept)
				{
					Arrays.Add(array);
				}
			}
		}
	}
}
