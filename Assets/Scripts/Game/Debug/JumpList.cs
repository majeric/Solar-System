using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

/// The two lists on F7's panel (Majeric, 2026-11-01): common places, and the debug spots still to visit. Both live in
/// docs/jump-list.json, so agents add a spot without touching code. A spot is marked visited when the jump really lands,
/// not when it's asked for, reached by either list or by typing its place. The marks go in UserSettings/JumpVisits.json,
/// which git ignores, so that playing doesn't keep changing a tracked file.
public class JumpList
{
	[Serializable]
	private class Spot
	{
		public string name;
		/// What F7 would be typed: a cell, a position or a site
		public string where;
		/// The to-do items this spot checks
		public string item;
		/// What to look for there
		public string look;
		/// When it was reached, or empty: from the visits, never the list's file
		[NonSerialized] public string visited;
	}

	[Serializable]
	private class Lists
	{
		public List<Spot> common = new();
		public List<Spot> visit = new();
	}

	[Serializable]
	private class Visits
	{
		public List<string> places = new();
		public List<string> times = new();
	}

	private class Column
	{
		public ScrollView view;
		public readonly List<Spot> spots = new();
		public readonly List<Label> rows = new();
		public int selected;
	}

	private const float ListHeight = 420;
	private const int FontSize = 16;

	private static readonly Regex Separators = new Regex(@"[,\s]+");
	private static readonly Color Text = new Color(0.78f, 0.95f, 0.92f);
	private static readonly Color Visited = new Color(0.45f, 0.55f, 0.53f);
	private static readonly Color Selected = new Color(0.1f, 0.35f, 0.38f);

	private readonly Column _common = new Column();
	private readonly Column _visit = new Column();
	private readonly Action<string> _go;
	private readonly Label _note;
	private Column _current;

	private static string ListPath => Path.Combine(Application.dataPath, "..", "docs", "jump-list.json");
	private static string VisitsPath => Path.Combine(Application.dataPath, "..", "UserSettings", "JumpVisits.json");

	public JumpList(VisualElement parent, Action<string> go)
	{
		_go = go;
		_current = _visit;
		VisualElement columns = new VisualElement { pickingMode = PickingMode.Ignore };
		columns.style.flexDirection = FlexDirection.Row;
		columns.style.marginTop = 8;
		AddColumn(columns, "Common places", _common);
		AddColumn(columns, "To visit", _visit);
		parent.Add(columns);
		_note = new Label { pickingMode = PickingMode.Ignore };
		_note.style.fontSize = FontSize;
		_note.style.color = Text;
		_note.style.whiteSpace = WhiteSpace.Normal;
		_note.style.marginTop = 8;
		parent.Add(_note);
	}

	/// The place to go to if nothing is typed
	public string Chosen => _current.selected < _current.spots.Count ? _current.spots[_current.selected].where : null;

	/// Reads the file afresh, as agents add to it while the game runs, and starts on the first spot not yet visited
	public void Open()
	{
		Lists lists = LoadLists();
		Visits visits = LoadVisits();
		foreach (Spot spot in lists.visit)
		{
			int visit = visits.places.IndexOf(Normal(spot.where));
			spot.visited = visit >= 0 ? visits.times[visit] : "";
		}
		Fill(_common, lists.common);
		Fill(_visit, lists.visit);
		_visit.selected = Mathf.Max(0, _visit.spots.FindIndex(s => string.IsNullOrEmpty(s.visited)));
		_current = _visit.spots.Count > 0 ? _visit : _common;
		Draw();
	}

	public void Move(int rows)
	{
		if (_current.spots.Count == 0)
		{
			return;
		}
		_current.selected = Mathf.Clamp(_current.selected + rows, 0, _current.spots.Count - 1);
		Draw();
	}

	public void SwitchList()
	{
		_current = _current == _visit ? _common : _visit;
		Draw();
	}

	/// Marks this place visited if it's on the list to visit, and says whether it was
	public static bool Arrived(string where)
	{
		string place = Normal(where);
		if (!LoadLists().visit.Exists(spot => Normal(spot.where) == place))
		{
			return false;
		}
		Visits visits = LoadVisits();
		string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
		int visit = visits.places.IndexOf(place);
		if (visit >= 0)
		{
			visits.times[visit] = now;
		}
		else
		{
			visits.places.Add(place);
			visits.times.Add(now);
		}
		SaveVisits(visits);
		return true;
	}

	private static string Normal(string where)
	{
		return Separators.Replace(where ?? "", " ").Trim().ToLowerInvariant();
	}

	private static Lists LoadLists()
	{
		return Load<Lists>(ListPath);
	}

	private static Visits LoadVisits()
	{
		return Load<Visits>(VisitsPath);
	}

	private static T Load<T>(string path) where T : new()
	{
		try
		{
			if (File.Exists(path))
			{
				T loaded = JsonUtility.FromJson<T>(File.ReadAllText(path));
				return loaded != null ? loaded : new T();
			}
		}
		catch (Exception e)
		{
			Debug.LogWarning($"F7's lists: couldn't read {path}: {e.Message}");
		}
		return new T();
	}

	private static void SaveVisits(Visits visits)
	{
		try
		{
			File.WriteAllText(VisitsPath, JsonUtility.ToJson(visits, true));
		}
		catch (IOException e)
		{
			Debug.LogWarning("F7's lists: couldn't record the visit: " + e.Message);
		}
	}

	private static void AddColumn(VisualElement parent, string title, Column column)
	{
		VisualElement box = new VisualElement { pickingMode = PickingMode.Ignore };
		box.style.flexGrow = 1;
		box.style.flexBasis = 0;
		box.style.marginRight = 8;
		Label heading = new Label(title) { pickingMode = PickingMode.Ignore };
		heading.style.fontSize = FontSize;
		heading.style.color = Text;
		heading.style.unityFontStyleAndWeight = FontStyle.Bold;
		box.Add(heading);
		column.view = new ScrollView();
		column.view.style.height = ListHeight;
		box.Add(column.view);
		parent.Add(box);
	}

	private void Fill(Column column, List<Spot> spots)
	{
		column.spots.Clear();
		column.spots.AddRange(spots);
		column.rows.Clear();
		column.view.Clear();
		column.selected = Mathf.Clamp(column.selected, 0, Mathf.Max(0, spots.Count - 1));
		foreach (Spot spot in spots)
		{
			Label row = new Label();
			row.style.fontSize = FontSize;
			row.style.whiteSpace = WhiteSpace.NoWrap;
			row.RegisterCallback<ClickEvent>(_ => _go(spot.where));
			column.rows.Add(row);
			column.view.Add(row);
		}
	}

	private void Draw()
	{
		DrawColumn(_common);
		DrawColumn(_visit);
		_note.text = Note();
	}

	private void DrawColumn(Column column)
	{
		for (int i = 0; i < column.rows.Count; i++)
		{
			Spot spot = column.spots[i];
			bool done = !string.IsNullOrEmpty(spot.visited);
			Label row = column.rows[i];
			bool chosen = column == _current && i == column.selected;
			row.text = column == _visit ? $"[{(done ? "x" : " ")}] {spot.name}" : spot.name;
			row.style.color = done ? Visited : Text;
			row.style.backgroundColor = chosen ? Selected : Color.clear;
			if (chosen)
			{
				column.view.ScrollTo(row);
			}
		}
	}

	private string Note()
	{
		if (_current.selected >= _current.spots.Count)
		{
			return "This list is empty: spots go in docs/jump-list.json";
		}
		Spot spot = _current.spots[_current.selected];
		string note = spot.where;
		if (!string.IsNullOrEmpty(spot.visited))
		{
			note += $", visited {spot.visited}";
		}
		if (!string.IsNullOrEmpty(spot.look))
		{
			note += "\n" + spot.look;
		}
		return note;
	}
}
