# Retired code

Code that nothing live reaches any more, moved here on 2026-10-29 for Majeric to review. Nothing was edited: files
keep their sub-path below Assets/Scripts (Retired/Game/World/... was Game/World/...), their GUIDs and their history
(moved with `git mv`). It still compiles, so retired files can use each other and live code. If a live file needs one
again, `git mv` it back to the same path without `Retired/`. Delete this folder after review.

## The old world's streamers (disabled: `Enabled = false`, Majeric 2026-10-26 "the old world's streamers are switched off")
- `Game/World/Build/Countryside/` (CountrysideStreamer, Cell, Library, Recipes, editor views): fields, walls and
  hedges per province, streamed in by CountrysideStreamer (Enabled = false). Replaced by the world layout.
- `Game/World/Build/Sites/` AncientSiteStreamer, WaterStreamer, SiteMap, Editor/SiteViews: ancient sites and water
  streamers (Enabled = false). WorldWater.shader stays (a material references it).
- `Game/World/Build/Editor/WorldGraphsEditor.cs`: editor window for the old streamers' graphs.
- `Game/World/Editor/WorldCheck.cs`, `WorldCheck.Probes.cs`, `PerfSurvey.cs`: the "shared world check" and the
  performance survey. Both drive WorldStreamer / CountrysideStreamer instances, which no longer exist in play, so
  they cannot report on the current world. The layout world needs its own check.
- `Game/World/Kit/Editor/KitSheet.cs`: contact sheet of the old kit (KitCatalogue itself is still held by live code).

## Orphans (no reference anywhere: code, scenes, prefabs, assets, tools, skills)
- `Celestial/CameraUtility.cs`, `Normalizer.cs`, `Shaders/Compute/Other/SteepnessCompute.compute`,
  `Shaders/Includes/SimplexNoise2.cginc`
- `Game/CheatCodes.cs`, `Game/SolarSystemScale.cs`, `Game/Lighting/AmbientLightCaster.cs`
- `Game/Debug/Lines/` (DebugLineDrawer, Lines2.shader), `Game/Test/CustomDebug.cs`, `Game/Test/ShaderMatrix.cs`,
  `Game/Utility/Timer.cs`, `Script Utilities/ShaderHelper.cs`
