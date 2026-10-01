---
name: safe-file-edits
description: Edit Heliopause's files without breaking them - CRLF line endings, exact tab indentation, patch scripts that assert each match, preparing patches while someone plays, new .meta files, and never hand-editing Unity YAML while the editor is open. Use when changing code with scripts, applying multi-file edits, or creating new Unity files.
---

# Editing files safely

## Line endings and indentation

The C# files are CRLF with tab indentation. A script that reads a file must normalise to LF, match exactly, and
write CRLF back if the file had it. Most failed replacements here were three tabs versus four, or CRLF; check the
exact whitespace (`grep -n ... | cat -A`) before writing a pattern.

## Patch scripts

For several replacements, a Python script with an `edit(path, pairs)` helper that asserts each old string appears
exactly once, replaces, and preserves line endings. Dry-run it (a copy that doesn't write) to confirm every match
before the real run. The Edit tool is fine for single, unique replacements.

Beware backslashes in a Python patch fed through a Bash heredoc: `'\\r'` reached the file as a real carriage
return and broke a C# string. Put the patch script in your scratch folder (Write tool) and run it by path, or build
the escape with `chr(92)`.

## While Majeric plays

Never save into `Assets/` while the editor is playing (it recompiles under them). Write the patch script to your
scratch folder, check play mode, and apply it once play stops. Type-check with `python tools/typecheck.py`, which
can check a patched copy too.

## New files

Every new file under `Assets/` needs a `.meta` with a fresh GUID: copy a neighbour's `.meta` format and put
`uuid.uuid4().hex` in the guid. Keep the file's own conventions (CRLF, tabs).

## Unity YAML

Never hand-edit `.unity`, `.prefab` or `.asset` files while the editor is reachable: change them through the editor
(eval, the settings asset's fields, `EditorUtility.SetDirty` and `AssetDatabase.SaveAssets`). Unity may reserialise
more than you changed; check the diff and explain noise (a settings file saved for the first time in a while).

## Deleting

Look before deleting; delete a script with its `.meta`; check nothing references it (`grep -rn`), then type-check.
