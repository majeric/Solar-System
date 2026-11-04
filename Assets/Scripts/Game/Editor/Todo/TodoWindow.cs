using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// The project's to-do list (docs/todo.json) as a tree in the Editor: the "Now" lines on top, then each section with
/// its items and their sub-items, each tagged with the item's status. Select an item for its full text, what Majeric
/// is asked (if anything) and its history; it re-reads the file whenever it changes on disk. The list is changed with
/// tools/todo.py (Claude) and read here, by the journal page docs/journal/todo.html, and rendered to docs/todo.md.
/// "Waiting on me" shows only what's built or fixed and waiting for Majeric's look; Verified marks the selected one
/// (through tools/todo.py: a fix becomes checked, a built item done) and moves on to the next.
/// Each row also shows its priority (High, Low; none is normal) and, in Next, its area (the project it's filed under),
/// since Next is one list in priority order while the other sections gather by area (Majeric, 2026-10-03: "convey
/// more information"). Written in UI Toolkit (layout in code, styling in TodoWindow.uss).
public class TodoWindow : EditorWindow
{
	private const string StylePath = "Assets/Scripts/Game/Editor/Todo/TodoWindow.uss";

	// ---- the file's shape (docs/todo.schema.json); JsonUtility needs plain [Serializable] classes and lists

	[Serializable]
	public class TodoFile
	{
		public string updated;
		public string intro;
		public List<Project> projects = new();
		public List<NowLine> now = new();
		public List<Section> sections = new();
	}

	[Serializable]
	public class Project
	{
		public string id;
		public string title;
		public string intro;
	}

	[Serializable]
	public class NowLine
	{
		public string text;
		public string item;
	}

	[Serializable]
	public class Section
	{
		public string id;
		public string title;
		public string requestedBy;
		public string date;
		public string intro;
		public List<Item> items = new();
	}

	[Serializable]
	public class Note
	{
		public string date;
		public string text;
	}

	[Serializable]
	public class Link
	{
		public string label;
		public string url;
	}

	/// An item's own fields; sub-items are just these (one level deep, so the type isn't recursive)
	[Serializable]
	public class ItemFields
	{
		public string id;
		public string title;
		public string status;
		public string priority;
		public string project;
		public string blockedOn;
		public string requestedBy;
		public string date;
		public string updated;
		public string completed;
		public string body;
		public List<Note> notes = new();
		public List<string> files = new();
		public List<Link> links = new();
	}

	[Serializable]
	public class Item : ItemFields
	{
		public List<ItemFields> children = new();
	}

	// ---- the tree's rows

	private class Entry
	{
		public string id;       // item id, or null for sections and Now lines
		public string title;
		public string status;   // todo, now, look... (also the tag's style class), or null
		public ItemFields item; // the item itself, for the detail pane
		public string text;     // for sections and Now lines: their text
		public string refId;    // a Now line's item
		public string search;   // everything searchable, lower case
		public bool isSection;
		public bool inDone;     // in the Done section (a fix waiting for its check sits there)
		public bool retired;    // in the Backlog section (won't do)
		public string area;     // the area's title, shown on the row where items aren't gathered by area (Next)
		public int count;       // for sections: items inside
		public readonly List<Entry> children = new();
	}

	private static readonly Dictionary<string, string> Labels = new()
	{
		{ "todo", "To do" }, { "now", "Now" }, { "look", "Look" }, { "blocked", "Blocked" }, { "decided", "Decided" },
		{ "idea", "Idea" }, { "bug", "Bug" }, { "fixed", "Fixed" }, { "checked", "Checked" }, { "done", "Done" }, { "wontdo", "Won't Do" },
	};

	/// The statuses in the order the counts bar shows them (the schema's order)
	private static readonly string[] StatusOrder = { "todo", "now", "look", "blocked", "decided", "idea", "bug", "fixed", "checked", "done", "wontdo" };

	private TreeView _tree;
	private Label _detailTitle;
	private Label _detailTag;
	private Label _detailMeta;
	private Label _detailBlocked;
	private Label _detailText;
	private VisualElement _detailNotes;
	private Label _detailFiles;
	private Button _openButton;
	private Button _verifyButton;
	private Button _retireButton;
	private ToolbarToggle _waiting;
	private readonly Dictionary<string, int> _treeIds = new();
	private readonly List<Entry> _shown = new();
	private ToolbarSearchField _search;
	private Label _status;
	// A new item by hand (Majeric, 2026-10-03): a small form under the toolbar, added through tools/todo.py
	private VisualElement _newForm;
	private TextField _newTitle, _newNotes;
	private DropdownField _newSection;
	private Toggle _newUnder;
	// A note on the selected item (Majeric, 2026-10-03: "the ability to add to an existing TODO"), through tools/todo.py
	private VisualElement _noteBox;
	private TextField _noteText;
	private Entry _selected;
	private DateTime _lastWrite;
	private string[] _jsonLines = Array.Empty<string>();
	private readonly List<Entry> _sections = new();
	// The counts along the bottom (Majeric, 2026-11-04), and how many items the file holds in all
	private VisualElement _counts;
	private int _allItems;

	private static string TodoPath => Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "docs", "todo.json");

	/// Opens as a tab beside the Scene view (drag the tab anywhere to dock it elsewhere)
	[MenuItem("Tools/To-do")]
	private static void Open()
	{
		TodoWindow window = GetWindow<TodoWindow>("To-do", true, typeof(SceneView));
		window.titleContent = new GUIContent("To-do");
	}

	private void CreateGUI()
	{
		VisualElement root = rootVisualElement;
		StyleSheet style = AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath);
		if (style)
		{
			root.styleSheets.Add(style);
		}
		root.AddToClassList("todo");

		Toolbar toolbar = new Toolbar();
		_search = new ToolbarSearchField();
		_search.AddToClassList("todo-search");
		_search.RegisterValueChangedCallback(_ => Rebuild());
		toolbar.Add(_search);
		// Only what's waiting for Majeric's look (built, or fixed), to go through with Verified
		_waiting = new ToolbarToggle { text = "Waiting on me", tooltip = "Show only items built or fixed and waiting for your look; go through them with Verified" };
		_waiting.RegisterValueChangedCallback(_ => Rebuild());
		toolbar.Add(_waiting);
		toolbar.Add(new ToolbarSpacer { flex = true });
		_status = new Label();
		_status.AddToClassList("todo-status");
		toolbar.Add(_status);
		toolbar.Add(new ToolbarButton(ToggleNewForm) { text = "New", tooltip = "Add an item by hand" });
		toolbar.Add(new ToolbarButton(() => OpenFile(1)) { text = "Open file" });
		root.Add(toolbar);

		_newForm = new VisualElement();
		_newForm.AddToClassList("todo-new");
		_newForm.style.display = DisplayStyle.None;
		_newTitle = new TextField("Title");
		_newForm.Add(_newTitle);
		_newSection = new DropdownField("Section", new List<string> { "Next", "Design", "Bugs", "Backlog" }, 0);
		_newForm.Add(_newSection);
		_newUnder = new Toggle("Under the selected item") { tooltip = "A sub-item of the item selected in the list" };
		_newForm.Add(_newUnder);
		_newNotes = new TextField("Notes") { multiline = true };
		_newNotes.AddToClassList("todo-new-notes");
		_newForm.Add(_newNotes);
		VisualElement buttons = new VisualElement();
		buttons.AddToClassList("todo-new-buttons");
		buttons.Add(new Button(AddItem) { text = "Add" });
		buttons.Add(new Button(ToggleNewForm) { text = "Cancel" });
		_newForm.Add(buttons);
		root.Add(_newForm);

		// The list on the left, the chosen item on the right (a plain row: a TwoPaneSplitView kept the tiny width it
		// was first laid out at when the window opened small)
		VisualElement split = new VisualElement();
		split.AddToClassList("todo-split");
		root.Add(split);

		_tree = new TreeView { fixedItemHeight = 22, selectionType = SelectionType.Single };
		_tree.AddToClassList("todo-tree");
		_tree.style.minWidth = 220;
		_tree.makeItem = MakeRow;
		_tree.bindItem = (element, index) => BindRow(element, _tree.GetItemDataForIndex<Entry>(index));
		_tree.selectionChanged += selection =>
		{
			foreach (object item in selection)
			{
				ShowDetail(item as Entry);
				return;
			}

			ShowDetail(null);
		};
		split.Add(_tree);

		ScrollView detail = new ScrollView();
		detail.AddToClassList("todo-detail");
		VisualElement header = new VisualElement();
		header.AddToClassList("todo-detail-header");
		_detailTag = new Label();
		_detailTag.AddToClassList("tag");
		header.Add(_detailTag);
		_detailTitle = new Label();
		_detailTitle.AddToClassList("todo-detail-title");
		header.Add(_detailTitle);
		detail.Add(header);
		_verifyButton = new Button(Verify) { text = "Verified", tooltip = "You've looked and it's right: a fix becomes checked, a built item done, with a note. Then on to the next waiting item." };
		_verifyButton.AddToClassList("todo-verify");
		detail.Add(_verifyButton);
		_retireButton = new Button(Retire) { text = "Retire", tooltip = "Won't do: moves the item (with its sub-items) to the Backlog as Won't Do, with a note" };
		_retireButton.AddToClassList("todo-retire");
		detail.Add(_retireButton);
		_detailMeta = new Label();
		_detailMeta.AddToClassList("todo-detail-meta");
		detail.Add(_detailMeta);
		_detailBlocked = new Label();
		_detailBlocked.AddToClassList("todo-detail-blocked");
		detail.Add(_detailBlocked);
		_detailText = new Label();
		_detailText.AddToClassList("todo-detail-text");
		detail.Add(_detailText);
		_detailNotes = new VisualElement();
		_detailNotes.AddToClassList("todo-detail-notes");
		detail.Add(_detailNotes);
		_detailFiles = new Label();
		_detailFiles.AddToClassList("todo-detail-files");
		detail.Add(_detailFiles);
		_noteBox = new VisualElement();
		_noteBox.AddToClassList("todo-note-box");
		_noteText = new TextField("Add a note") { multiline = true };
		_noteText.AddToClassList("todo-new-notes");
		_noteBox.Add(_noteText);
		_noteBox.Add(new Button(AddNote) { text = "Add note", tooltip = "Appends a dated note to this item's history (tools/todo.py note)" });
		detail.Add(_noteBox);
		_openButton = new Button(() => OpenFile(LineOf(_selected?.id ?? _selected?.refId))) { text = "Open at this item" };
		_openButton.AddToClassList("todo-open");
		detail.Add(_openButton);
		split.Add(detail);

		_counts = new VisualElement();
		_counts.AddToClassList("todo-counts");
		root.Add(_counts);

		Load();
		ShowDetail(null);
		// Re-read when the file changes (tools/todo.py writes it outside Unity)
		root.schedule.Execute(() =>
		{
			if (File.Exists(TodoPath) && File.GetLastWriteTimeUtc(TodoPath) != _lastWrite)
			{
				Load();
			}
		}).Every(1000);
	}

	private static VisualElement MakeRow()
	{
		VisualElement row = new VisualElement();
		row.AddToClassList("todo-row");
		Label tag = new Label { name = "tag" };
		tag.AddToClassList("tag");
		row.Add(tag);
		Label id = new Label { name = "id" };
		id.AddToClassList("todo-id");
		row.Add(id);
		Label title = new Label { name = "title" };
		title.AddToClassList("todo-title");
		row.Add(title);
		Label area = new Label { name = "area" };
		area.AddToClassList("todo-area");
		row.Add(area);
		Label priority = new Label { name = "priority" };
		priority.AddToClassList("todo-priority");
		row.Add(priority);
		Label date = new Label { name = "date" };
		date.AddToClassList("todo-date");
		row.Add(date);
		Label count = new Label { name = "count" };
		count.AddToClassList("todo-count");
		row.Add(count);
		return row;
	}

	private static void BindRow(VisualElement row, Entry entry)
	{
		row.EnableInClassList("todo-row--section", entry.isSection);
		row.EnableInClassList("todo-row--now", entry.status == "now");
		SetTag(row.Q<Label>("tag"), entry.status);
		// Numbered items show their number ("12", "1a"); slug ids stay out of the way
		Label id = row.Q<Label>("id");
		id.text = entry.id != null && char.IsDigit(entry.id[0]) ? entry.id : "";
		id.style.display = id.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
		row.Q<Label>("title").text = entry.title;
		row.Q<Label>("count").text = entry.isSection ? entry.count.ToString() : "";
		Label area = row.Q<Label>("area");
		area.text = entry.area ?? "";
		area.style.display = string.IsNullOrEmpty(entry.area) ? DisplayStyle.None : DisplayStyle.Flex;
		Label priority = row.Q<Label>("priority");
		string level = entry.item?.priority;
		priority.text = level == "high" ? "High" : level == "low" ? "Low" : "";
		priority.style.display = priority.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
		priority.EnableInClassList("todo-priority--high", level == "high");
		priority.EnableInClassList("todo-priority--low", level == "low");
		// When it was asked for (month-day); done items show when they were finished
		string when = entry.inDone ? entry.item?.completed ?? entry.item?.date : entry.item?.date;
		Label date = row.Q<Label>("date");
		date.text = when is { Length: 10 } ? when.Substring(5) : "";
		date.style.display = date.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
	}

	private static void SetTag(Label tag, string status)
	{
		foreach (string name in new List<string>(tag.GetClasses()))
		{
			if (name.StartsWith("tag--"))
			{
				tag.RemoveFromClassList(name);
			}
		}

		bool has = !string.IsNullOrEmpty(status);
		tag.text = has ? (Labels.TryGetValue(status, out string label) ? label : status) : "";
		tag.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
		if (has)
		{
			tag.AddToClassList("tag--" + status);
		}
	}

	private void ShowDetail(Entry entry)
	{
		_selected = entry;
		_detailNotes.Clear();
		Show(_detailMeta, null);
		Show(_detailBlocked, null);
		Show(_detailFiles, null);
		_noteBox.style.display = entry?.item != null ? DisplayStyle.Flex : DisplayStyle.None;
		if (entry == null)
		{
			SetTag(_detailTag, null);
			_verifyButton.style.display = DisplayStyle.None;
			_retireButton.style.display = DisplayStyle.None;
			_detailTitle.text = "Select an item";
			_detailText.text = "";
			_openButton.SetEnabled(false);
			return;
		}

		SetTag(_detailTag, entry.status);
		_verifyButton.style.display = Waiting(entry) ? DisplayStyle.Flex : DisplayStyle.None;
		_retireButton.style.display = Active(entry) ? DisplayStyle.Flex : DisplayStyle.None;
		_detailTitle.text = entry.item != null && char.IsDigit(entry.item.id[0]) ? $"{entry.item.id}. {entry.title}" : entry.title;
		_openButton.SetEnabled(entry.id != null || entry.refId != null);
		ItemFields it = entry.item;
		if (it == null)
		{
			_detailText.text = Rich(entry.text ?? "");
			if (entry.refId != null)
			{
				Show(_detailMeta, $"About item {entry.refId}");
			}
			return;
		}

		List<string> meta = new List<string> { it.id };
		if (!string.IsNullOrEmpty(it.requestedBy))
		{
			meta.Add(it.requestedBy == "Claude" ? "Claude's suggestion" : "asked by " + it.requestedBy);
		}
		if (!string.IsNullOrEmpty(it.date))
		{
			meta.Add(it.date);
		}
		if (!string.IsNullOrEmpty(it.completed))
		{
			meta.Add("done " + it.completed);
		}
		else if (!string.IsNullOrEmpty(it.updated) && it.updated != it.date)
		{
			meta.Add("updated " + it.updated);
		}
		Show(_detailMeta, string.Join("  ·  ", meta));
		Show(_detailBlocked, string.IsNullOrEmpty(it.blockedOn) ? null : "<b>Waiting on Majeric:</b> " + Rich(it.blockedOn));
		_detailText.text = Rich(it.body ?? "");
		if (it.notes is { Count: > 0 })
		{
			Label head = new Label($"History ({it.notes.Count})");
			head.AddToClassList("todo-notes-head");
			_detailNotes.Add(head);
			foreach (Note note in it.notes)
			{
				Label label = new Label((string.IsNullOrEmpty(note.date) ? "" : $"<b>{note.date}</b>  ") + Rich(note.text));
				label.AddToClassList("todo-note");
				_detailNotes.Add(label);
			}
		}

		List<string> files = new List<string>();
		if (it.files != null)
		{
			files.AddRange(it.files);
		}
		if (it.links != null)
		{
			foreach (Link link in it.links)
			{
				files.Add(link.url);
			}
		}
		Show(_detailFiles, files.Count > 0 ? string.Join("\n", files) : null);
	}

	/// Built or fixed, and waiting for Majeric's look
	private static bool Waiting(Entry e) => e?.item != null && (e.status == "look" || e.status == "fixed");

	/// Marks the selected item verified through tools/todo.py (the list's only writer), then selects the next one
	/// waiting
	private void Verify()
	{
		Entry entry = _selected;
		if (!Waiting(entry))
		{
			return;
		}
		int at = _shown.IndexOf(entry);
		Entry next = null;
		for (int i = at + 1; i < _shown.Count && next == null; i++)
		{
			if (Waiting(_shown[i]))
			{
				next = _shown[i];
			}
		}
		string note = "Verified by Majeric in the To-do window";
		// A fix already sits in Done (as "fixed"): it becomes checked. A built item moves to Done.
		bool ok = entry.inDone
			? RunTodo("set", entry.id, "--status", "checked") && RunTodo("note", entry.id, note)
			: RunTodo("done", entry.id, "--note", note);
		if (!ok)
		{
			return;
		}
		RunTodo("render");
		Load();
		if (next != null && _treeIds.TryGetValue(next.id, out int treeId))
		{
			_tree.SetSelectionById(treeId);
		}
	}

	/// Still to be done: not finished, not waiting for a look, not retired
	private static bool Active(Entry e) => e?.item != null && !e.inDone && !e.retired && e.status is not ("fixed" or "checked" or "done" or "wontdo");

	/// Retires the selected item through tools/todo.py: Won't Do, in the Backlog section. Then selects the next item.
	private void Retire()
	{
		Entry entry = _selected;
		if (!Active(entry))
		{
			return;
		}
		if (!EditorUtility.DisplayDialog("Retire", $"Retire \"{entry.title}\"? It moves to the Backlog as Won't Do.", "Retire", "Cancel"))
		{
			return;
		}
		int at = _shown.IndexOf(entry);
		Entry next = null;
		for (int i = at + 1; i < _shown.Count && next == null; i++)
		{
			if (Active(_shown[i]) && !entry.children.Contains(_shown[i]))
			{
				next = _shown[i];
			}
		}
		if (!RunTodo("retire", entry.id, "--note", "Retired by Majeric in the To-do window"))
		{
			return;
		}
		RunTodo("render");
		Load();
		if (next != null && _treeIds.TryGetValue(next.id, out int treeId))
		{
			_tree.SetSelectionById(treeId);
		}
	}

	/// Appends the note box's text to the selected item's history, as Majeric's
	private void AddNote()
	{
		string text = _noteText.value?.Trim();
		if (_selected?.id == null || string.IsNullOrEmpty(text))
		{
			return;
		}
		if (!RunTodo("note", _selected.id, "Majeric: " + text))
		{
			return;
		}
		_noteText.value = "";
		Load();
		_status.text = "Note added to " + _selected.id;
	}

	private void ToggleNewForm()
	{
		bool shown = _newForm.style.display == DisplayStyle.Flex;
		_newForm.style.display = shown ? DisplayStyle.None : DisplayStyle.Flex;
		if (!shown)
		{
			_newTitle.Focus();
		}
	}

	/// Adds the form's item through tools/todo.py, as Majeric's: a bug in Bugs, an idea in Design, else to do
	private void AddItem()
	{
		string title = _newTitle.value?.Trim();
		if (string.IsNullOrEmpty(title))
		{
			_status.text = "A new item needs a title";
			return;
		}

		string section = _newSection.value.ToLowerInvariant();
		string status = section == "bugs" ? "bug" : section == "design" ? "idea" : "todo";
		string notes = string.IsNullOrWhiteSpace(_newNotes.value) ? title : _newNotes.value.Trim();
		List<string> args = new List<string> { "add", section, "--title", title, "--body", notes, "--status", status, "--requested-by", "Majeric" };
		if (_newUnder.value && _selected?.id != null)
		{
			args.Add("--parent");
			args.Add(_selected.id);
		}

		if (!RunTodo(args.ToArray()))
		{
			return;
		}
		RunTodo("render");
		_newTitle.value = "";
		_newNotes.value = "";
		_newForm.style.display = DisplayStyle.None;
		Load();
		_status.text = "Added: " + title;
	}

	/// Runs python tools/todo.py with the arguments; false (and the error in the status bar) if it fails
	private bool RunTodo(params string[] args)
	{
		string root = Directory.GetParent(Application.dataPath)!.FullName;
		ProcessStartInfo info = new ProcessStartInfo("python") { WorkingDirectory = root, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
		info.ArgumentList.Add(Path.Combine("tools", "todo.py"));
		foreach (string a in args)
		{
			info.ArgumentList.Add(a);
		}
		try
		{
			using Process process = Process.Start(info);
			string error = process!.StandardError.ReadToEnd();
			process.StandardOutput.ReadToEnd();
			process.WaitForExit(15000);
			if (process.ExitCode == 0)
			{
				return true;
			}
			_status.text = "todo.py failed: " + error.Trim();
		}
		catch (Exception e)
		{
			_status.text = "couldn't run python tools/todo.py: " + e.Message;
		}

		return false;
	}

	private static void Show(Label label, string text)
	{
		label.text = text ?? "";
		label.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
	}

	/// The list's small markdown as Unity rich text: **bold**, *italic*, `code` (marks dropped)
	private static string Rich(string text)
	{
		text = text.Replace("<", "<noparse><</noparse>");
		text = Regex.Replace(text, @"\*\*(.+?)\*\*", "<b>$1</b>");
		text = Regex.Replace(text, @"(?<!\*)\*(?!\*)([^*]+?)\*(?!\*)", "<i>$1</i>");
		text = Regex.Replace(text, @"\[([^\]]+)\]\(([^)]+)\)", "$1 ($2)");
		return text.Replace("`", "");
	}

	private static string Plain(string text) => text == null ? "" : text.Replace("*", "").Replace("`", "");

	/// The 1-based line of an item's "id" in todo.json, for opening the file there
	private int LineOf(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return 1;
		}
		string needle = $"\"id\": \"{id}\"";
		for (int i = 0; i < _jsonLines.Length; i++)
		{
			if (_jsonLines[i].Contains(needle))
			{
				return i + 1;
			}
		}

		return 1;
	}

	private static void OpenFile(int line)
	{
		UnityEditorInternal.InternalEditorUtility.OpenFileAtLineExternal(TodoPath, line);
	}

	// ---- reading the file

	private void Load()
	{
		if (!File.Exists(TodoPath))
		{
			_sections.Clear();
			_status.text = "docs/todo.json not found";
			Rebuild();
			return;
		}

		DateTime stamp = File.GetLastWriteTimeUtc(TodoPath);
		TodoFile file;
		try
		{
			string json = File.ReadAllText(TodoPath);
			_jsonLines = json.Split('\n');
			file = JsonUtility.FromJson<TodoFile>(json);
		}
		catch (Exception e)
		{
			// Mid-write, or hand-edited into bad JSON: keep what's shown and say so
			_status.text = "can't read todo.json: " + e.Message;
			return;
		}

		_lastWrite = stamp;   // only once read, so a half-written file is tried again next second
		_sections.Clear();
		_allItems = 0;

		if (file == null)
		{
			_status.text = "todo.json is empty";
			Rebuild();
			return;
		}

		if (file.now is { Count: > 0 })
		{
			Entry now = new Entry { title = "Now", status = "now", isSection = true, text = "What's happening now, and what's waiting on Majeric." };
			foreach (NowLine line in file.now)
			{
				now.children.Add(new Entry { title = Plain(line.text), text = line.text, refId = string.IsNullOrEmpty(line.item) ? null : line.item, status = null, search = (line.text ?? "").ToLowerInvariant() });
			}

			now.count = now.children.Count;
			_sections.Add(now);
		}

		foreach (Section section in file.sections)
		{
			Entry entry = new Entry { title = section.title, isSection = true, text = section.intro, count = section.items.Count };
			bool inDone = section.id == "done";
			bool retired = section.id == "backlog";
			// Items filed under a project (tools/todo.py project) gather in a fold of their own, after the rest; except in
			// Next, one list in priority order, where each row names its area instead
			Dictionary<string, Entry> folds = new Dictionary<string, Entry>();
			bool byArea = section.id != "next";
			foreach (Item item in section.items)
			{
				Entry holder = entry;
				if (!string.IsNullOrEmpty(item.project) && byArea)
				{
					if (!folds.TryGetValue(item.project, out holder))
					{
						Project project = file.projects?.Find(x => x.id == item.project);
						holder = new Entry { title = project?.title ?? item.project, isSection = true, text = project?.intro };
						folds[item.project] = holder;
					}

					holder.count++;
				}

				Entry e = EntryFor(item);
				e.inDone = inDone;
				e.retired = retired;
				_allItems += 1 + (item.children?.Count ?? 0);
				if (!byArea && !string.IsNullOrEmpty(item.project))
				{
					e.area = file.projects?.Find(x => x.id == item.project)?.title ?? item.project;
				}
				if (item.children != null)
				{
					foreach (ItemFields child in item.children)
					{
						Entry c = EntryFor(child);
						c.inDone = inDone;
						c.retired = retired;
						e.children.Add(c);
					}
				}

				holder.children.Add(e);
			}

			entry.children.AddRange(folds.Values);
			_sections.Add(entry);
		}

		_status.text = $"read {DateTime.Now:HH:mm:ss}" + (string.IsNullOrEmpty(file.updated) ? "" : $" · changed {file.updated}");
		Rebuild();
		// Keep the detail pane on the same item after a re-read
		if (_selected?.id != null)
		{
			ShowDetail(Find(_selected.id));
		}
	}

	private static Entry EntryFor(ItemFields item)
	{
		StringBuilder search = new StringBuilder();
		search.Append(item.id).Append(' ').Append(item.title).Append(' ').Append(item.body).Append(' ').Append(item.blockedOn);
		if (item.notes != null)
		{
			foreach (Note n in item.notes)
			{
				search.Append(' ').Append(n.text);
			}
		}
		return new Entry { id = item.id, title = Plain(item.title), status = item.status, item = item, search = search.ToString().ToLowerInvariant() };
	}

	private Entry Find(string id)
	{
		Entry Search(List<Entry> list)
		{
			foreach (Entry e in list)
			{
				if (e.id == id)
				{
					return e;
				}
				Entry found = Search(e.children);
				if (found != null)
				{
					return found;
				}
			}

			return null;
		}

		return Search(_sections);
	}

	/// One line along the bottom: a tag per status with how many items have it, statuses with none left out, and the
	/// total. While searching or showing only what's waiting, the counts are of what's shown
	private void ShowCounts(Dictionary<string, int> counts, bool filtered)
	{
		if (_counts == null)
		{
			return;
		}

		_counts.Clear();
		int shown = 0;
		List<string> order = new List<string>(StatusOrder);
		foreach (string status in counts.Keys)
		{
			if (!order.Contains(status))
			{
				order.Add(status);
			}
		}

		foreach (string status in order)
		{
			if (!counts.TryGetValue(status, out int n) || n == 0)
			{
				continue;
			}

			shown += n;
			Label tag = new Label($"{(Labels.TryGetValue(status, out string label) ? label : status)} {n}");
			tag.AddToClassList("tag");
			tag.AddToClassList("tag--" + status);
			tag.AddToClassList("todo-counts-tag");
			_counts.Add(tag);
		}

		Label total = new Label(filtered ? $"{shown} of {_allItems} items" : $"{_allItems} items");
		total.AddToClassList("todo-counts-total");
		_counts.Add(total);
	}

	private void Rebuild()
	{
		if (_tree == null)
		{
			return;
		}
		string filter = _search != null ? _search.value.Trim().ToLowerInvariant() : "";
		bool waitingOnly = _waiting != null && _waiting.value;
		bool Matches(Entry e) => (string.IsNullOrEmpty(filter) || (e.search ?? "").Contains(filter)) && (!waitingOnly || Waiting(e));
		_treeIds.Clear();
		_shown.Clear();
		// Items counted by status as the filter leaves them; a parent shown only for a matching sub-item isn't counted
		Dictionary<string, int> counts = new Dictionary<string, int>();
		List<TreeViewItemData<Entry>> roots = new List<TreeViewItemData<Entry>>();
		int id = 0;

		// An entry and what's shown under it, or nothing if neither it nor anything under it matches. Folds (sections
		// and projects) show when anything in them does.
		TreeViewItemData<Entry>? Build(Entry e)
		{
			int mine = ++id;
			int at = _shown.Count;
			List<TreeViewItemData<Entry>> kids = new List<TreeViewItemData<Entry>>();
			foreach (Entry c in e.children)
			{
				TreeViewItemData<Entry>? built = Build(c);
				if (built.HasValue)
				{
					kids.Add(built.Value);
				}
			}

			if (e.isSection)
			{
				if ((!string.IsNullOrEmpty(filter) || waitingOnly) && kids.Count == 0)
				{
					return null;
				}
				return new TreeViewItemData<Entry>(-mine, e, kids);
			}

			if (!Matches(e) && kids.Count == 0)
			{
				return null;
			}
			if (e.item != null && Matches(e))
			{
				string status = string.IsNullOrEmpty(e.status) ? "todo" : e.status;
				counts.TryGetValue(status, out int n);
				counts[status] = n + 1;
			}
			if (e.id != null)
			{
				_treeIds[e.id] = mine;
			}
			_shown.Insert(at, e);
			return new TreeViewItemData<Entry>(mine, e, kids);
		}

		foreach (Entry section in _sections)
		{
			TreeViewItemData<Entry>? built = Build(section);
			if (built.HasValue)
			{
				roots.Add(built.Value);
			}
		}

		_tree.SetRootItems(roots);
		_tree.Rebuild();
		_tree.ExpandAll();
		ShowCounts(counts, !string.IsNullOrEmpty(filter) || waitingOnly);
		// The done list is long: keep it folded unless searching (or going through what's waiting, which is mostly there)
		if (string.IsNullOrEmpty(filter) && !waitingOnly)
		{
			foreach (TreeViewItemData<Entry> root in roots)
			{
				if (root.data.title.StartsWith("Done"))
				{
					_tree.CollapseItem(root.id);
				}
			}
		}
	}
}
