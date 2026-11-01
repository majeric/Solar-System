using System.Collections.Generic;
using System.IO;
using FairWeather;
using FairWeather.Generation;
using UnityEditor;
using UnityEngine;

/// Heliopause > Start Places: which pad each craft starts on and where the astronaut starts (StartPlaces)
public class StartPlacesWindow : EditorWindow
{
	private string[] _pads;
	private string[] _astronaut;

	[MenuItem("Heliopause/Start Places")]
	private static void Open()
	{
		GetWindow<StartPlacesWindow>("Start Places");
	}

	private void OnEnable()
	{
		List<string> pads = StartPlaces.Pads(Networks.FromJson(File.ReadAllText(NetworkNode.JsonPath)));
		_pads = pads.ToArray();
		List<string> astronaut = new List<string> { StartPlaces.BesideShip, StartPlaces.BesideShuttle };
		astronaut.AddRange(pads);
		astronaut.Add(StartPlaces.AtSite);
		_astronaut = astronaut.ToArray();
	}

	private void OnGUI()
	{
		StartPlaces places = AssetDatabase.LoadAssetAtPath<StartPlaces>(StartPlaces.AssetPath);
		if (!places)
		{
			places = CreateInstance<StartPlaces>();
			AssetDatabase.CreateAsset(places, StartPlaces.AssetPath);
		}

		EditorGUI.BeginChangeCheck();
		bool on = EditorGUILayout.Toggle("Use these places", places.on);
		using (new EditorGUI.DisabledScope(!on))
		{
			string ship = Choose("Ship", places.ship, _pads);
			string shuttle = Choose("Shuttle", places.shuttle, _pads);
			string astronaut = Choose("Astronaut", places.astronaut, _astronaut);
			string site = places.astronautSite;
			if (astronaut == StartPlaces.AtSite)
			{
				site = EditorGUILayout.TextField("Site", site);
			}
			if (EditorGUI.EndChangeCheck())
			{
				places.on = on;
				places.ship = ship;
				places.shuttle = shuttle;
				places.astronaut = astronaut;
				places.astronautSite = site;
				EditorUtility.SetDirty(places);
				AssetDatabase.SaveAssetIfDirty(places);
			}
		}

		if (on && places.ship == places.shuttle)
		{
			EditorGUILayout.HelpBox("On one pad, the shuttle parks beside the ship.", MessageType.Info);
		}
		if (Application.isPlaying)
		{
			EditorGUILayout.HelpBox("Changes apply to the next start.", MessageType.Info);
		}
	}

	private static string Choose(string label, string current, string[] options)
	{
		int chosen = EditorGUILayout.Popup(label, Mathf.Max(0, System.Array.IndexOf(options, current)), options);
		return options[chosen];
	}
}
