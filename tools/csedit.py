#!/usr/bin/env python3
"""Exact edits to the project's source files, from a JSON edit list.

The files under Assets are tab-indented and mixed CRLF and LF (file by file), and a sed that
half-matches leaves a file that does not build. This applies a list of edits where each one must
match exactly as many times as it says, or nothing is written at all, and each pattern takes the
line endings the file it is applied to already uses.

	python tools/csedit.py edits.json

edits.json is a list of {"file": path, "edits": [{"old": text, "new": text, "count": 1}]}, where
"old" and "new" are written with plain newlines (converted to match the file) and "count" is how
many times "old" must appear (default 1; "all" for one or more). An edit with no "old" appends
"new" to the file. Use "regex" instead of "old" for a pattern (re.sub).
"""
import json
import re
import sys

LF = chr(10)
CR = chr(13)
CRLF = CR + LF


def endings(text):
	"""The line ending the file mostly uses, so a pattern is matched the way the file is written."""
	return CRLF if text.count(CRLF) * 2 > text.count(LF) else LF


def apply(job):
	with open(job["file"], encoding="utf-8-sig", newline="") as handle:
		text = handle.read()
	original = text
	eol = endings(text)

	def like(pattern):
		return pattern.replace(CRLF, LF).replace(LF, eol)

	for edit in job["edits"]:
		new = like(edit.get("new", ""))
		what = edit.get("old", edit.get("regex", ""))[:80]
		if "regex" in edit:
			text, found = re.subn(like(edit["regex"]), new, text)
			wanted = edit.get("count", "all")
		elif "old" not in edit:
			text += new
			found = wanted = 1
		else:
			old = like(edit["old"])
			found = text.count(old)
			wanted = edit.get("count", 1)
			text = text.replace(old, new)
		if wanted == "all":
			if found < 1:
				raise SystemExit(f"{job['file']}: no match for {what!r}")
		elif found != wanted:
			raise SystemExit(f"{job['file']}: {found} matches, wanted {wanted}, for {what!r}")

	if text == original:
		return False
	with open(job["file"], "w", encoding="utf-8", newline="") as handle:
		handle.write(text)
	return True


def main(path):
	with open(path, encoding="utf-8") as handle:
		jobs = json.load(handle)
	if isinstance(jobs, dict):
		jobs = [jobs]
	for job in jobs:
		if apply(job):
			print("edited", job["file"])


if __name__ == "__main__":
	if len(sys.argv) != 2:
		raise SystemExit(__doc__)
	main(sys.argv[1])
