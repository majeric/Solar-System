using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// The switch between the first planners and the recipe planners (RecipePlanners), kept between sessions on this machine. Not
	/// while playing: cells already built would keep the other planners' work
	public static class RecipePlannersMenu
	{
		private const string Item = "Heliopause/World/Recipe Planners";
		private const string Key = "Heliopause.RecipePlanners";

		[InitializeOnLoadMethod]
		private static void Restore()
		{
			RecipePlanners.On = EditorPrefs.GetBool(Key, false);
		}

		[MenuItem(Item)]
		private static void Toggle()
		{
			RecipePlanners.On = !RecipePlanners.On;
			EditorPrefs.SetBool(Key, RecipePlanners.On);
			Debug.Log(RecipePlanners.On
				? "Recipe planners on: settlements and farms are laid out from the recipe book (RecipeTowns, RecipeCities, RecipeFarms)"
				: "Recipe planners off: settlements and farms are laid out by TownPlanner, CityPlanner and FarmPlanner");
		}

		[MenuItem(Item, true)]
		private static bool CanToggle()
		{
			Menu.SetChecked(Item, RecipePlanners.On);
			return !Application.isPlaying;
		}
	}
}
