"""Puts the gas giants' look back to how it was before the 2026-10-07 "too white" pass, in one step.

    python tools/restore-gas-giants.py            # copy the originals' values back over the live assets
    python tools/restore-gas-giants.py --check    # only report which live assets differ from the originals
    python tools/restore-gas-giants.py --backup   # (done once, 2026-10-07) copy the live assets into the originals folder

The originals live in "Assets/Celestial Body/Originals (2026-10-07)/<body>/": copies of each giant's Gas, Shading,
Liquid and cloud layer assets, each with its own .meta and a fresh GUID, so nothing in the game references them.
Restoring copies each original's serialized values (the .asset file) over its live asset; the live asset's .meta,
and so its GUID and every reference to it, is kept. A ScriptableObject's .asset holds no GUID of its own, so the file
copy is an exact restore.

If the editor is open (and nobody is playing) the restored assets are reimported and each gas giant's flow bake is
marked stale, so the editor shows the old look straight away. With the editor closed, it picks them up on opening.
Don't run this while you have unsaved changes to these assets in the editor: a later save would write them back.
"""
import filecmp
import os
import shutil
import subprocess
import sys
import uuid

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BODIES = "Assets/Celestial Body"
ORIGINALS = BODIES + "/Originals (2026-10-07)"
RSS = BODIES + "/Real Solar System"
SG = BODIES + "/Solar System/Sleeping Giant"

# (body, live asset) for every asset the pass may change; the original is ORIGINALS/<body>/<file name>
ASSETS = [
	("Sleeping Giant", SG + "/Gas.asset"),
	("Sleeping Giant", SG + "/Shading.asset"),
	("Sleeping Giant", SG + "/Liquid.asset"),
	("Sleeping Giant", SG + "/Sleeping Giant Upper Clouds.asset"),
	("Sleeping Giant", SG + "/Sleeping Giant Lower Clouds.asset"),
	("Jupiter", RSS + "/Jupiter/Gas.asset"),
	("Jupiter", RSS + "/Jupiter/Shading.asset"),
	("Jupiter", RSS + "/Jupiter/Liquid.asset"),
	("Jupiter", BODIES + "/Clouds/Jupiter Clouds.asset"),
	("Jupiter", BODIES + "/Clouds/Jupiter Lime Layer.asset"),
]
for planet in ("Saturn", "Uranus", "Neptune"):
	ASSETS += [
		(planet, f"{RSS}/{planet}/Gas.asset"),
		(planet, f"{RSS}/{planet}/Shading.asset"),
		(planet, f"{RSS}/{planet}/Liquid.asset"),
		(planet, f"{RSS}/{planet}/{planet} Upper Clouds.asset"),
		(planet, f"{RSS}/{planet}/{planet} Lower Clouds.asset"),
	]


def original_of(body, live):
	return f"{ORIGINALS}/{body}/{os.path.basename(live)}"


def path(p):
	return os.path.join(ROOT, p)


def backup():
	"""Copies each live asset into the originals folder with a .meta of its own (a fresh GUID). Refuses to overwrite."""
	for body, live in ASSETS:
		target = original_of(body, live)
		if os.path.exists(path(target)):
			sys.exit(f"{target} already exists: the originals are only taken once")
	folders = {ORIGINALS} | {f"{ORIGINALS}/{body}" for body, _ in ASSETS}
	for folder in sorted(folders):
		if not os.path.isdir(path(folder)):
			os.makedirs(path(folder))
			with open(path(folder) + ".meta", "w", newline="\n") as f:
				f.write(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nfolderAsset: yes\nDefaultImporter:\n"
						"  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
	for body, live in ASSETS:
		target = original_of(body, live)
		shutil.copyfile(path(live), path(target))
		meta = open(path(live) + ".meta", encoding="utf-8", newline="").read()
		lines = meta.split("\n")
		lines = [f"guid: {uuid.uuid4().hex}" + ("\r" if l.endswith("\r") else "") if l.startswith("guid:") else l for l in lines]
		with open(path(target) + ".meta", "w", encoding="utf-8", newline="") as f:
			f.write("\n".join(lines))
		print("backed up", live)


def differing():
	return [(body, live) for body, live in ASSETS if not filecmp.cmp(path(live), path(original_of(body, live)), shallow=False)]


def editor_reimport(paths):
	"""Reimports the restored assets in the open editor (unless someone is playing), and marks the flow bakes stale"""
	unity = [sys.executable, os.path.join(ROOT, "tools", "unity.py")]
	if subprocess.run(unity + ["playing"], cwd=ROOT, capture_output=True, text=True).returncode != 0:
		print("the editor is playing or not answering: it will pick the files up on its next refresh")
		return
	imports = " ".join(f'UnityEditor.AssetDatabase.ImportAsset("{p}", UnityEditor.ImportAssetOptions.ForceUpdate);' for p in paths)
	code = (imports + ' var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;'
			' foreach (var g in UnityEditor.AssetDatabase.FindAssets("t:GasGiantSettings")) {'
			' var s = UnityEditor.AssetDatabase.LoadAssetAtPath<GasGiantSettings>(UnityEditor.AssetDatabase.GUIDToAssetPath(g));'
			' typeof(GasGiantSettings).GetMethod("OnValidate", flags).Invoke(s, null); }'
			' return "reimported";')
	r = subprocess.run(unity + ["eval", code], cwd=ROOT, capture_output=True, text=True)
	print(r.stdout.strip())


def main():
	args = sys.argv[1:]
	if "--backup" in args:
		backup()
		return 0
	changed = differing()
	if "--check" in args:
		for body, live in changed:
			print("differs from the original:", live)
		print(f"{len(changed)} of {len(ASSETS)} live assets differ from the originals")
		return 0
	for body, live in changed:
		shutil.copyfile(path(original_of(body, live)), path(live))
		print("restored", live)
	if changed:
		editor_reimport([live for _, live in changed])
	print(f"{len(changed)} assets restored; all {len(ASSETS)} now match the originals" if not differing() else "some assets still differ")
	return 0


if __name__ == "__main__":
	sys.exit(main())
