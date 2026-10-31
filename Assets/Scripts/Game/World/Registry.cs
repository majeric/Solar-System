using System.Collections.Generic;

/// Things of one kind in the world, kept by the things themselves (they join when they wake and leave when destroyed)
public sealed class Registry<T> where T : UnityEngine.Object
{
	private readonly List<T> _items = new List<T>();

	public IReadOnlyList<T> All => _items;

	public void Add(T item)
	{
		if (item && !_items.Contains(item))
		{
			_items.Add(item);
		}
	}

	public void Remove(T item)
	{
		_items.Remove(item);
	}

	/// The first live member that matches (a destroyed one that never left is skipped)
	public T Find(System.Predicate<T> match)
	{
		foreach (T item in _items)
		{
			if (item && match(item))
			{
				return item;
			}
		}
		return null;
	}
}
