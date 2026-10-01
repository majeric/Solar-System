// An example harness script: python tools/geonodes-harness.py tools/geonodes-harness/example.cs
// Copy it to your scratch folder and change it; Harness.cs has the helpers.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using GeometryNodes;
using UnityEngine;

public static class Program
{
	public static void Main()
	{
		// Two overlapping boxes unioned: one closed solid of volume 1.5
		var watch = Stopwatch.StartNew();
		var union = Harness.Geo("Mesh/Boolean", new Dictionary<string, object>
		{
			["Mesh A"] = Harness.Mesh(Harness.Box(Vector3.one, Vector3.zero, Color.white)),
			["Mesh B"] = Harness.Mesh(Harness.Box(Vector3.one, new Vector3(0.5f, 0, 0), Color.white)),
		}, new Dictionary<string, string> { ["Operation"] = "Union" });
		Harness.Print($"union ({watch.ElapsedMilliseconds} ms)", union);

		// A 4 x 3 grid of lots with 1 m streets, then each cut into lots no longer than 3 m
		var grid = Harness.Geo("Region/Grid Regions", new Dictionary<string, object> { ["Size X"] = 20f, ["Size Z"] = 12f, ["Lots X"] = 4, ["Lots Z"] = 3, ["Gap"] = 1f });
		Harness.Print("grid regions", grid);
		var lots = Harness.Geo("Region/Split Lots", new Dictionary<string, object> { ["Regions"] = grid, ["Min Size"] = 3f });
		Harness.Print("split lots", lots);
	}
}
