using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Copies of templates handed out and taken back, one pile of spares per template (object type): a cell's trees and
	/// signposts go back to the pile when it is taken down and come out again for the next cell, moved instead of
	/// destroyed and copied again (fewer allocations for the garbage collector, no Instantiate hitch). Spares wait
	/// inactive under their holder
	public class TemplatePool
	{
		private readonly Transform spares;
		private readonly Dictionary<GameObject, Stack<GameObject>> piles = new Dictionary<GameObject, Stack<GameObject>>();
		private readonly Dictionary<GameObject, GameObject> templateOf = new Dictionary<GameObject, GameObject>();

		/// Copies made, and copies handed out again from a pile, for the report
		public int Made { get; private set; }
		public int Reused { get; private set; }
		public int Spare { get; private set; }

		/// The spares are kept under a new inactive holder in parent
		public TemplatePool(Transform parent, string name)
		{
			GameObject holder = new GameObject(name);
			holder.transform.SetParent(parent, false);
			holder.SetActive(false);
			spares = holder.transform;
		}

		/// Whether t is a copy this pool handed out
		public bool Holds(Transform t)
		{
			return templateOf.ContainsKey(t.gameObject);
		}

		/// A copy of template under parent: a spare if there is one, otherwise a new copy
		public GameObject Get(GameObject template, Transform parent)
		{
			if (piles.TryGetValue(template, out Stack<GameObject> pile))
			{
				while (pile.Count > 0)
				{
					GameObject spare = pile.Pop();
					Spare--;
					if (!spare)
					{
						continue;
					}
					spare.transform.SetParent(parent, false);
					Reused++;
					return spare;
				}
			}
			GameObject copy = Object.Instantiate(template, parent, false);
			templateOf[copy] = template;
			Made++;
			return copy;
		}

		/// Takes back every copy directly under root, before root is destroyed
		public void TakeBack(Transform root)
		{
			for (int i = root.childCount - 1; i >= 0; i--)
			{
				GameObject child = root.GetChild(i).gameObject;
				if (!templateOf.TryGetValue(child, out GameObject template))
				{
					continue;
				}
				if (!piles.TryGetValue(template, out Stack<GameObject> pile))
				{
					pile = new Stack<GameObject>();
					piles[template] = pile;
				}
				child.transform.SetParent(spares, false);
				pile.Push(child);
				Spare++;
			}
		}
	}
}
